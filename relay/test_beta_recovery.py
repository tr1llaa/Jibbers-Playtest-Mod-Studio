import asyncio, unittest
from room import Room,send,receive
class Recovery(unittest.IsolatedAsyncioTestCase):
    async def test_push_recovers_from_burst_and_bad_pose(self):
        room=Room(allow_anonymous=True);host,port=await room.start()
        r,w=await asyncio.open_connection(host,port)
        try:
            await send(w,dict(type='join',version=1,token='',name='QA',map='a'*64,visual=2,push=1))
            ident=(await receive(r))['id']
            good=dict(type='pose',position=[1,2,3],rotation=[0,0,0,1])
            for i in range(25):await send(w,good)
            await asyncio.sleep(.4)
            await send(w,dict(good,rotation=[0,0,0,0]))
            await asyncio.sleep(.1)
            await send(w,dict(good,position=[5,6,7]))
            await asyncio.sleep(.1)
            self.assertEqual(room.players[ident]['pose']['position'],[5,6,7])
            for i in range(4):self.assertEqual((await receive(r))['type'],'snapshot')
        finally:
            w.close();await w.wait_closed();room.server.close();await room.server.wait_closed()
            await asyncio.sleep(.05)
