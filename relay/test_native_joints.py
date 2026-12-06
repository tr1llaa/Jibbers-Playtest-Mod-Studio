import asyncio,base64,hashlib,struct,unittest
from community_auth import CommunityAuth
from room import Room,Client,pose,receive,send
A='a'*64;B='b'*64;Q=[0,0,0,1]
def packet(sport=1,ids=range(1,47)):
    ids=list(ids)
    data=b''.join(struct.pack('<I7h',i,0,1,2,0,0,0,32767) for i in ids)
    return dict(type='pose',position=[1,2,3],rotation=Q,native_sport=sport,
        native_layout=hashlib.sha256(','.join(map(str,sorted(ids))).encode('ascii')).hexdigest(),
        native_rig=base64.b64encode(data).decode('ascii'))
class Validation(unittest.TestCase):
    def test_valid(self): self.assertEqual(pose(packet())['native_rig'],packet()['native_rig'])
    def test_ski(self): self.assertEqual(pose(packet(0))['native_sport'],0)
    def test_duplicate(self):
        with self.assertRaises(ValueError):pose(packet(ids=[1]*46))
    def test_unknown_sport(self):
        with self.assertRaises(ValueError):pose(packet(2))
    def test_bad_layout(self):
        with self.assertRaises(ValueError):pose(dict(packet(),native_layout='0'*64))
    def test_bad_base64(self):
        with self.assertRaises(ValueError):pose(dict(packet(),native_rig='!'))
    def test_oversize(self):
        with self.assertRaises(ValueError):pose(packet(ids=range(129)))
    def test_bad_quaternion(self):
        p=packet();raw=bytearray(base64.b64decode(p['native_rig']));raw[16:18]=b'\0\0';p['native_rig']=base64.b64encode(raw).decode()
        with self.assertRaises(ValueError):pose(p)
    def test_far_joint(self):
        p=packet();raw=bytearray(base64.b64decode(p['native_rig']));struct.pack_into('<h',raw,4,1001);p['native_rig']=base64.b64encode(raw).decode()
        with self.assertRaises(ValueError):pose(p)
class Rooms(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.auth=CommunityAuth();self.room=Room(community_auth=self.auth)
        self.host,self.port=await self.room.start();self.clients=[]
    async def asyncTearDown(self):
        for c in self.clients:await c.close()
        self.room.server.close();await self.room.server.wait_closed()
        await asyncio.sleep(.05)
    async def join(self,name,room):
        token=self.auth.exchange(self.auth.invite(name))['token']
        c=Client();self.clients.append(c);await c.connect(self.host,self.port,token,room,name);return c
    async def update(self,c,msg):
        await send(c.writer,msg);return await receive(c.reader)
    async def test_native_joint_roundtrip_and_room_isolation(self):
        a=await self.join('RiderA',A);b=await self.join('RiderB',A);other=await self.join('OtherMap',B)
        self.assertEqual((await self.update(a,packet()))['players'],[])
        peers=(await self.update(b,packet(0)))['players']
        self.assertEqual(len(peers),1);self.assertEqual(peers[0]['pose']['native_rig'],packet()['native_rig'])
        self.assertEqual((await self.update(other,packet()))['players'],[])
        await asyncio.sleep(.06)
        self.assertEqual((await self.update(a,packet()))['players'][0]['pose']['native_sport'],0)
if __name__=='__main__':unittest.main()
