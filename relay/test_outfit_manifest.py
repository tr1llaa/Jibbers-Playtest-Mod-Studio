import asyncio,json,unittest
from outfit_manifest import outfit
from community_auth import CommunityAuth
from room import Room,send,receive
MAP='c'*64
def item(gear='Cloth/aaebf323-598f-4f68-927a-3e69c6040107',skin='Mod/978a964d-9697-4240-b4d6-36a55f6b9def'):
    return dict(gear=gear,setup='Default',skin=skin,hue=0,bag=.25)
def manifest(items=None,mods=None):
    return json.dumps(dict(v=1,items=items if items is not None else [item()],mods=mods if mods is not None else []))
class Validation(unittest.TestCase):
    def test_valid(self):self.assertEqual(json.loads(outfit(manifest()))['items'],[item()])
    def test_url(self):
        with self.assertRaises(ValueError):outfit(manifest([item('https://example.com/a')]))
    def test_path(self):
        with self.assertRaises(ValueError):outfit(manifest([item('../a')]))
    def test_duplicate(self):
        with self.assertRaises(ValueError):outfit(manifest([item(),item()]))
    def test_bad_hue(self):
        with self.assertRaises(ValueError):outfit(manifest([dict(item(),hue=2)]))
    def test_bad_mod(self):
        with self.assertRaises(ValueError):outfit(manifest(mods=[-1]))
class Relay(unittest.IsolatedAsyncioTestCase):
    async def test_immutable_join_outfit(self):
        auth=CommunityAuth();room=Room(community_auth=auth)
        host,port=await room.start();writers=[]
        async def join(name,raw,cache=False):
            r,w=await asyncio.open_connection(host,port);writers.append(w)
            token=auth.exchange(auth.invite(name))['token']
            await send(w,dict(type='join',version=1,token=token,map=MAP,name=name,native_outfit=raw,visual=2,push=1,independent=1,manifest_cache=1) if cache else dict(type='join',version=1,token=token,map=MAP,name=name,native_outfit=raw))
            self.assertEqual((await receive(r))['type'],'welcome')
            return r,w
        def pose(**kw):return dict(type='pose',position=[1,2,3],rotation=[0,0,0,1],**kw)
        try:
            a,aw=await join('Alice',manifest())
            await send(aw,pose(native_outfit=manifest([item('Board','Cat')])))
            await receive(a)
            b,bw=await join('Bob',manifest([item('Skis','Cat')]),True)
            msg=await receive(b)
            self.assertEqual(json.loads(msg['players'][0]['manifest']['native_outfit'])['items'],[item()])
            msg=await receive(b)
            self.assertNotIn('manifest',msg['players'][0])
        finally:
            for w in writers:w.close();await w.wait_closed()
            room.server.close();await room.server.wait_closed()
            await asyncio.sleep(.05)
if __name__=='__main__':unittest.main()
