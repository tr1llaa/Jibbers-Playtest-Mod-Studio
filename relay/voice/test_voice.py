import asyncio
import struct
import time
import unittest
from voice.service import VoiceService, read_frame, write_frame

IDS = [f"{i:012x}" for i in range(1, 10)]

class VoiceTests(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.service = VoiceService()
        self.port = await self.service.start()
        self.clients = []

    async def asyncTearDown(self):
        for r, w in self.clients:
            w.close()
            await w.wait_closed()
        await self.service.close()

    async def join(self, ident, room="a", pos=(0, 0, 0)):
        ticket = self.service.grant(ident, room)
        self.service.update(ident, pos)
        r, w = await asyncio.open_connection("127.0.0.1", self.port)
        self.clients.append((r, w))
        await write_frame(w, b"J" + ticket.encode())
        self.assertEqual(await read_frame(r), b"K" + bytes.fromhex(ident))
        return r, w

    async def send(self, client, data):
        await write_frame(client[1], data)
        await asyncio.sleep(.03)

    async def audio(self, client, seq=1, payload=b"fake-opus"):
        await self.send(client, b"A" + struct.pack("!I", seq) + payload)

    async def silence(self, client):
        with self.assertRaises(TimeoutError):
            await asyncio.wait_for(read_frame(client[0]), .09)

    async def test_ptt_range_room_and_mute(self):
        a = await self.join(IDS[0])
        b = await self.join(IDS[1], pos=(20, 0, 0))
        c = await self.join(IDS[2], room="other")
        await self.audio(a)
        await self.silence(b)
        await self.send(a, b"T1")
        await self.audio(a, 2)
        packet = await read_frame(b[0])
        self.assertEqual(packet[:7], b"A" + bytes.fromhex(IDS[0]))
        self.assertEqual(packet[7], 64)
        self.assertEqual(packet[12:], b"fake-opus")
        await self.silence(c)
        self.service.update(IDS[1], (40, 0, 0))
        await self.audio(a, 3)
        await self.silence(b)
        self.service.update(IDS[1], (0, 0, 0))
        await self.send(b, b"M" + bytes.fromhex(IDS[0]))
        await self.audio(a, 4)
        await self.silence(b)
        await self.send(b, b"U" + bytes.fromhex(IDS[0]))
        await self.send(b, b"D1")
        await self.audio(a, 5)
        await self.silence(b)
        await self.send(b, b"D0")
        await self.audio(a, 6)
        self.assertEqual((await read_frame(b[0]))[7], 255)
        await self.send(a, b"T0")
        await self.audio(a, 7)
        await self.silence(b)

    async def test_position_authority_and_expiry(self):
        a = await self.join(IDS[0])
        b = await self.join(IDS[1], pos=(50, 0, 0))
        await self.send(a, b"T1")
        await self.audio(a)
        await self.silence(b)
        await self.send(b, b"R" + bytes([60]))
        await self.audio(a, 2)
        self.assertEqual((await read_frame(b[0]))[7], 7)
        self.service.peers[bytes.fromhex(IDS[0])].updated -= 3
        await self.audio(a, 3)
        await self.silence(b)
        self.service.update(IDS[0], None)
        await self.audio(a, 4)
        await self.silence(b)

    async def test_ticket_one_use_and_disconnect(self):
        ident = IDS[0]
        ticket = self.service.grant(ident, "room")
        r, w = await asyncio.open_connection("127.0.0.1", self.port)
        self.clients.append((r,w))
        await write_frame(w, b"J" + ticket.encode())
        self.assertEqual((await read_frame(r))[0:1], b"K")
        r2, w2 = await asyncio.open_connection("127.0.0.1", self.port)
        self.clients.append((r2,w2))
        await write_frame(w2, b"J" + ticket.encode())
        self.assertEqual(await asyncio.wait_for(r2.read(1), 1), b"")
        self.service.revoke(ident)
        self.assertEqual(await asyncio.wait_for(r.read(1), 1), b"")
        self.assertNotIn(bytes.fromhex(ident), self.service.peers)

    async def test_expired_ticket_and_replay(self):
        ticket = self.service.grant(IDS[0], "a")
        self.service.peers[bytes.fromhex(IDS[0])].granted -= 31
        r,w = await asyncio.open_connection("127.0.0.1", self.port)
        self.clients.append((r,w))
        await write_frame(w,b"J"+ticket.encode())
        self.assertEqual(await asyncio.wait_for(r.read(1),1), b"")
        a = await self.join(IDS[0])
        b = await self.join(IDS[1])
        await self.send(a,b"T1")
        await self.audio(a,1)
        await read_frame(b[0])
        await self.audio(a,1)
        await self.silence(b)

    async def test_unknown_ticket_and_bad_size(self):
        for msg in [b"J" + b"0"*64, b"J", b"J" + b"x"*300]:
            r,w = await asyncio.open_connection("127.0.0.1", self.port)
            self.clients.append((r,w))
            await write_frame(w,msg)
            self.assertEqual(await asyncio.wait_for(r.read(1),1), b"")

    async def test_abuse_and_capacity(self):
        for ident in IDS[:8]:
            self.service.grant(ident, "a")
        with self.assertRaises(ValueError):
            self.service.grant(IDS[8], "a")
        for ident in IDS[:8]:
            self.service.revoke(ident)
        a = await self.join(IDS[0])
        for i in range(30):
            a[1].write(b"\x00\x01H")
        await a[1].drain()
        self.assertEqual(await asyncio.wait_for(a[0].read(1), 1), b"")

    async def test_eight_player_payload_and_latency(self):
        clients = [await self.join(ident) for ident in IDS[:8]]
        await self.send(clients[0], b"T1")
        latencies = []
        for seq in range(1, 26):
            start = time.perf_counter()
            await write_frame(clients[0][1], b"A" + struct.pack("!I", seq) + b"x"*60)
            packets = await asyncio.gather(*(read_frame(c[0]) for c in clients[1:]))
            latencies.append((time.perf_counter()-start)*1000)
            self.assertTrue(all(len(p) == 72 for p in packets))
            await asyncio.sleep(.021)
        self.assertEqual(self.service.forwarded_bytes, 25*7*74)
        print(f"8-peer loopback: median {sorted(latencies)[12]:.2f} ms, max {max(latencies):.2f} ms; "
              f"simulated 50fps one talker 29.6 kbit/s per listener (app frames only)")
        await self.silence(clients[0])

if __name__ == "__main__":
    unittest.main()
