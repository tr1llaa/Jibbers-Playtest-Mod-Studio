"""Wire-level compatibility checks; real sockets, loopback only."""
import asyncio
import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "relay"))
from room import Room, send, receive

MAP = "a" * 64
OTHER = "b" * 64
Q = [0, 0, 0, 1]
OUTFIT = json.dumps({"v": 1, "items": [{"gear": "Skis", "setup": "Default",
    "skin": "Cat", "hue": 0, "bag": 0.25}], "mods": []})


class WireContract(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.room = Room(allow_anonymous=True)
        self.host, self.port = await self.room.start("127.0.0.1", 0)
        self.writers = []

    async def asyncTearDown(self):
        for writer in self.writers:
            writer.close()
        await asyncio.gather(*(w.wait_closed() for w in self.writers),
                             return_exceptions=True)
        self.room.server.close()
        await self.room.server.wait_closed()
        await self.eventually(lambda: self.room.pending == 0)

    async def eventually(self, condition):
        for _ in range(100):
            if condition():
                return
            await asyncio.sleep(0.02)
        self.fail("condition did not become true within 2 seconds")

    async def request(self, **msg):
        r, w = await asyncio.open_connection(self.host, self.port, limit=65536)
        self.writers.append(w)
        await send(w, {"version": 1, "token": "", **msg})
        return r, w, await asyncio.wait_for(receive(r, 49152), 3)

    async def join(self, name, digest=MAP, **options):
        return await self.request(type="join", name=name, map=digest,
                                  map_id="stock", map_name="QA", **options)

    async def pose(self, client, x):
        r, w, hello = client
        await send(w, {"type": "pose", "position": [x, 2, 3], "rotation": Q,
                       "future_optional": {"v": 99}})
        msg = await asyncio.wait_for(receive(r, 49152), 3)
        self.assertEqual(msg["type"], "snapshot")
        return msg["players"]

    async def test_two_to_eight_and_capacity(self):
        clients = []
        for i in range(8):
            client = await self.join(f"QA{i}", id="forged", future_optional=1)
            self.assertEqual(client[2]["type"], "welcome")
            self.assertNotEqual(client[2]["id"], "forged")
            clients.append(client)
            rows = await self.pose(client, i)
            self.assertEqual(len(rows), i)
        ids = {c[2]["id"] for c in clients}
        self.assertEqual(len(ids), 8)
        await asyncio.sleep(0.06)
        rows = await self.pose(clients[0], 100)
        self.assertEqual({r["id"] for r in rows}, ids - {clients[0][2]["id"]})
        self.assertEqual({r["pose"]["position"][0] for r in rows}, set(range(1, 8)))
        rejected = await self.join("Extra")
        self.assertEqual(rejected[2]["type"], "error")
        self.assertIn(rejected[2]["message"], ("room full", "source player limit"))
        _, _, listing = await self.request(type="sessions")
        self.assertEqual([(r["players"], r["capacity"]) for r in listing["rooms"]], [(8, 8)])

    async def test_room_isolation_disconnect_and_rejoin(self):
        a = await self.join("QA_A")
        b = await self.join("QA_B", OTHER)
        self.assertEqual(await self.pose(a, 1), [])
        self.assertEqual(await self.pose(b, 2), [])
        c = await self.join("QA_C")
        self.assertEqual([p["id"] for p in await self.pose(c, 3)], [a[2]["id"]])
        c[1].transport.abort()
        await self.eventually(lambda: c[2]["id"] not in self.room.players)
        replacement = await self.join("QA_C", OTHER)
        self.assertNotEqual(c[2]["id"], replacement[2]["id"])
        self.assertEqual([p["id"] for p in await self.pose(replacement, 4)], [b[2]["id"]])
        await asyncio.sleep(0.06)
        self.assertEqual(await self.pose(a, 5), [])

    async def test_old_and_negotiated_clients(self):
        legacy = await self.join("Legacy", native_outfit=OUTFIT)
        self.assertEqual(legacy[2]["visual"], 1)
        self.assertEqual(await self.pose(legacy, 1), [])
        modern = await self.join("Modern", visual=2, push=1, independent=1, manifest_cache=1)
        self.assertEqual(modern[2]["manifest_cache"], 1)
        r, w, hello = modern
        first = await asyncio.wait_for(receive(r, 49152), 3)
        self.assertEqual(json.loads(first["players"][0]["manifest"]["native_outfit"]), json.loads(OUTFIT))
        second = await asyncio.wait_for(receive(r, 49152), 3)
        self.assertNotIn("manifest", second["players"][0])
        await send(w, {"type": "pose", "position": [9, 2, 3], "rotation": Q})
        await self.eventually(lambda: self.room.players[hello["id"]]["pose"] is not None)
        await asyncio.sleep(0.06)
        rows = await self.pose(legacy, 2)
        self.assertEqual(rows[0]["pose"]["position"], [9, 2, 3])
        self.assertNotIn("manifest", rows[0])

    async def test_reject_oversize_and_recover(self):
        bad = await self.join("Oversize")
        bad[1].write(b"x" * 9000 + b"\n")
        await bad[1].drain()
        error = await asyncio.wait_for(receive(bad[0]), 3)
        self.assertEqual(error["type"], "error")
        await self.eventually(lambda: bad[2]["id"] not in self.room.players)
        good = await self.join("Recovery")
        self.assertEqual(await self.pose(good, 1), [])


if __name__ == "__main__":
    unittest.main(verbosity=2)
