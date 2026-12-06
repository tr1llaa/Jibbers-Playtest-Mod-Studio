import asyncio
import unittest
from chat import Chat,HISTORY,PAGE
from room import Room,Client,send,receive

A="a"*64
B="b"*64

class ChatStateTests(unittest.TestCase):
    def test_limits_history_and_dedup(self):
        now=[0.]
        chat=Chat(lambda:now[0])
        chat.join(A,"a","Alice")
        chat.join(A,"a","Alice")
        chat.join(A,"b","Bob")
        def post(seq,text="hello"):
            return chat.request("a",dict(type="chat-send",message_id=seq,text=text))
        for text in ("","\n","\u202ehi","x"*241):
            with self.assertRaises(ValueError):post(1,text)
        self.assertEqual(post(1,"<b>&")["type"],"chat-ack")
        self.assertTrue(post(1,"different")["duplicate"])
        self.assertEqual(post(2)["type"],"chat-ack")
        self.assertEqual(post(3)["type"],"chat-ack")
        self.assertEqual(post(4)["type"],"chat-wait")
        first=chat.request("b",dict(type="chat-poll",after=0))
        self.assertEqual([e["kind"] for e in first["events"]],
                         ["joined","joined","message","message","message"])
        self.assertEqual(first["events"][2]["text"],"&lt;b&gt;&amp;")
        self.assertEqual(chat.request("b",dict(type="chat-poll",after=0))["type"],"chat-wait")
        for n in range(4,80):
            now[0]+=2
            self.assertEqual(post(n)["type"],"chat-ack")
        result=chat.request("b",dict(type="chat-poll",after=0))
        self.assertTrue(result["gap"])
        self.assertEqual(len(result["events"]),PAGE)
        self.assertEqual(len(chat.rooms[A][1]),HISTORY)
        chat.leave("a")
        chat.leave("a")
        self.assertEqual(sum(e["kind"]=="left" for e in chat.rooms[A][1]),1)
        chat.leave("b")
        self.assertNotIn(A,chat.rooms)

class WireTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.room=Room(token="test",enable_chat=True)
        self.host,self.port=await self.room.start()
        self.writers=[]
    async def asyncTearDown(self):
        for w in self.writers:
            w.close()
            await w.wait_closed()
        self.room.server.close()
        await self.room.server.wait_closed()
        for _ in range(100):
            if not self.room.pending:break
            await asyncio.sleep(.01)
        self.assertEqual(self.room.pending,0)
    async def join(self,name,digest,token='test'):
        r,w=await asyncio.open_connection(self.host,self.port)
        self.writers.append(w)
        await send(w,dict(type="join",version=1,token=token,map=digest,name=name,
                          visual=2,push=1,independent=1,appearance=1))
        reply=await receive(r)
        self.assertEqual(reply["type"],"welcome")
        return w,reply
    async def side(self,identity,kind,**kwargs):
        r,w=await asyncio.open_connection(self.host,self.port)
        try:
            msg=dict(type=kind,version=1,token="test",id=identity["id"],
                     asset_key=identity["asset_key"])
            msg.update(kwargs)
            await send(w,msg)
            return await receive(r,49152)
        finally:
            w.close()
            await w.wait_closed()
    async def test_room_chat_legacy_and_abrupt_disconnect(self):
        wa,a=await self.join("Alice",A)
        wb,b=await self.join("Bob",A)
        wc,c=await self.join("Carol",B)
        old=Client()
        await old.connect(self.host,self.port,"test",A,"Legacy")
        self.writers.append(old.writer)
        await old.update([1,2,3],[0,0,0,1])
        await asyncio.sleep(.06)
        self.assertEqual((await old.update([2,2,3],[0,0,0,1])),[])
        self.assertEqual(self.room.players[old.id]['pose']['position'],[2,2,3])
        result=await self.side(a,"chat-send",message_id=1,text="Hi <b>",name="Fake",map=B)
        self.assertEqual(result["type"],"chat-ack")
        self.assertTrue((await self.side(a,"chat-send",message_id=1,text="Hi"))["duplicate"])
        self.assertEqual((await self.side(a,"chat-send",message_id=2,text="x",token="wrong"))["type"],"error")
        self.assertEqual((await self.side(a,"chat-poll",asset_key="bad"))["type"],"error")
        rows=(await self.side(b,"chat-poll",after=0))["events"]
        self.assertEqual([e["kind"] for e in rows],["joined"]*3+["message"])
        self.assertEqual(rows[-1]["name"],"Alice")
        self.assertEqual(rows[-1]["text"],"Hi &lt;b&gt;")
        self.assertEqual([e["name"] for e in (await self.side(c,"chat-poll"))["events"]],["Carol"])
        wa.transport.abort()
        for _ in range(100):
            if a["id"] not in self.room.players:break
            await asyncio.sleep(.01)
        self.assertEqual((await self.side(a,"chat-poll"))["type"],"error")
        await asyncio.sleep(.36)
        tail=(await self.side(b,"chat-poll",after=rows[-1]["id"]))["events"]
        self.assertEqual([(e["kind"],e["name"]) for e in tail],[("left","Alice")])
        await old.close()

    async def test_anonymous_and_disabled(self):
        self.room.allow_anonymous=True
        _,a=await self.join("OpenRider",A,token="")
        self.assertEqual((await self.side(a,"chat-poll",token=""))["type"],"chat-events")
        self.assertEqual((await self.side(a,"chat-send",token="",message_id=1,text="😀"*240))["type"],"chat-ack")
        self.room.chat=None
        self.assertEqual((await self.side(a,"chat-poll",token=""))["type"],"error")

    async def test_community_token_binding_revocation(self):
        from community_auth import CommunityAuth
        auth=self.room.community_auth=CommunityAuth()
        token=auth.exchange(auth.invite("Rider"))["token"]
        other=auth.exchange(auth.invite("Rider"))["token"]
        _,a=await self.join("Rider",A,token=token)
        self.assertEqual((await self.side(a,"chat-poll",token=token))["type"],"chat-events")
        self.assertEqual((await self.side(a,"chat-poll",token=other))["type"],"error")
        auth.revoke(token)
        self.assertEqual((await self.side(a,"chat-send",token=token,message_id=1,text="no"))["type"],"error")

if __name__=="__main__":unittest.main()
