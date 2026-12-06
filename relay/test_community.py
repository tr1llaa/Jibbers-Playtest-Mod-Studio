import asyncio,unittest
from community_auth import CommunityAuth
from room import Room,Client,send,receive,VERSION
MAP='c'*64
class Tests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.now=1000
        self.auth=CommunityAuth(ttl=60,clock=lambda:self.now)
        self.room=Room(MAP,community_auth=self.auth)
        self.host,self.port=await self.room.start()
        self.clients=[]
    async def asyncTearDown(self):
        for c in self.clients: await c.close()
        self.room.server.close();await self.room.server.wait_closed()
        await asyncio.sleep(.05)
    async def request(self,obj):
        r,w=await asyncio.open_connection(self.host,self.port)
        try:
            await send(w,{'version':VERSION,**obj})
            return await receive(r)
        finally:
            w.close();await w.wait_closed()
    async def enroll(self,name):
        invite=self.auth.invite(name)
        result=await self.request({'type':'community-enroll','invite':invite})
        self.assertEqual(result['type'],'community-session')
        self.assertEqual(result['name'],name)
        return invite,result['token']
    async def join(self,name,token):
        c=Client();self.clients.append(c)
        await c.connect(self.host,self.port,token,MAP,name)
        return c
    async def test_two_authenticated_players(self):
        _,a=await self.enroll('RiderA');_,b=await self.enroll('RiderB')
        x=await self.join('RiderA',a);y=await self.join('RiderB',b)
        self.assertNotEqual(x.id,y.id)
        self.assertEqual(await x.update([1,2,3],[0,0,0,1]),[])
        peers=await y.update([3,4,5],[0,0,0,1])
        self.assertEqual(peers[0]['pose']['position'],[1,2,3])
    async def test_invite_single_use(self):
        invite,_=await self.enroll('Rider')
        self.assertEqual((await self.request({'type':'community-enroll','invite':invite}))['type'],'error')
    async def test_reject_invalid_token(self):
        with self.assertRaisesRegex(ValueError,'join rejected'):await self.join('Rider','invalid')
    async def test_reject_original_relay_token(self):
        with self.assertRaisesRegex(ValueError,'join rejected'):await self.join('Rider',self.room.token)
    async def test_reject_wrong_name(self):
        _,token=await self.enroll('Rider')
        with self.assertRaisesRegex(ValueError,'join rejected'):await self.join('Other',token)
    async def test_expiration(self):
        _,token=await self.enroll('Rider')
        self.now+=61
        with self.assertRaisesRegex(ValueError,'join rejected'):await self.join('Rider',token)
    async def test_revocation(self):
        _,token=await self.enroll('Rider');self.auth.revoke(token)
        with self.assertRaisesRegex(ValueError,'join rejected'):await self.join('Rider',token)
    async def test_discovery_requires_auth(self):
        self.assertEqual((await self.request({'type':'sessions'}))['type'],'error')
        _,token=await self.enroll('Rider')
        self.assertEqual((await self.request({'type':'sessions','token':token}))['type'],'sessions')
if __name__=='__main__':unittest.main(verbosity=2)
