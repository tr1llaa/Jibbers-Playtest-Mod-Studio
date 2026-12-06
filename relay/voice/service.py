"""Loopback-only, opt-in voice prototype. Trusted game relay calls grant/update/revoke.
No audio or tokens are persisted or logged. All methods run on one asyncio loop.
"""
import asyncio
import math
import secrets
import struct
import time
from dataclasses import dataclass, field

MAX_PACKET = 240  # 20 ms mono Opus; hard ceiling 96 kbit/s payload
MAX_FRAME = 256
MAX_PEERS = 64
MAX_ROOM = 8
MAX_CONNECTIONS = 80
MAX_RANGE = 60
POSE_TTL = 2.0
TICKET_TTL = 30.0

@dataclass
class Peer:
    ident: bytes
    room: str
    ticket: str
    pos: tuple | None = None
    updated: float = 0
    writer: object = None
    queue: asyncio.Queue = field(default_factory=lambda: asyncio.Queue(3))
    ptt: bool = False
    deaf: bool = False
    muted: set = field(default_factory=set)
    distance: int = 40
    credit: float = 5
    clock: float = field(default_factory=time.monotonic)
    sequence: int = -1
    granted: float = field(default_factory=time.monotonic)

async def read_frame(reader):
    size, = struct.unpack("!H", await reader.readexactly(2))
    if not 1 <= size <= MAX_FRAME:
        raise ValueError("bad frame")
    return await reader.readexactly(size)

async def write_frame(writer, data):
    writer.write(struct.pack("!H", len(data)) + data)
    await asyncio.wait_for(writer.drain(), 0.25)

class VoiceService:
    def __init__(self):
        self.peers = {}
        self.tickets = {}
        self.server = None
        self.connections = 0
        self.writers = set()
        self.forwarded_bytes = 0
        self.dropped = 0

    def grant(self, ident, room):
        # Only trusted game relay may call. ident is its 12-character hex player ID.
        key = bytes.fromhex(ident)
        if len(key) != 6 or not room or len(room) > 128:
            raise ValueError("identity")
        self.revoke(ident)
        if len(self.peers) >= MAX_PEERS or sum(p.room == room for p in self.peers.values()) >= MAX_ROOM:
            raise ValueError("capacity")
        ticket = secrets.token_hex(32)
        self.peers[key] = Peer(key, room, ticket)
        self.tickets[ticket] = key
        return ticket

    def update(self, ident, position):
        p = self.peers.get(bytes.fromhex(ident))
        if p is None:
            return
        if position is None:
            p.pos = None
            return
        if len(position) != 3 or any(not math.isfinite(x) or abs(x) > 100000 for x in position):
            raise ValueError("position")
        p.pos = tuple(position)
        p.updated = time.monotonic()

    def revoke(self, ident):
        p = self.peers.pop(bytes.fromhex(ident), None)
        if p:
            self.tickets.pop(p.ticket, None)
            if p.writer:
                p.writer.close()
            for other in self.peers.values():
                other.muted.discard(p.ident)

    async def start(self, port=0):
        self.server = await asyncio.start_server(self.handle, "127.0.0.1", port, limit=1024)
        return self.server.sockets[0].getsockname()[1]

    async def close(self):
        if self.server:
            self.server.close()
            await self.server.wait_closed()
        for ident in list(self.peers):
            self.revoke(ident.hex())
        for writer in list(self.writers):
            writer.close()
        await asyncio.gather(*(w.wait_closed() for w in list(self.writers)), return_exceptions=True)

    @staticmethod
    def gain(source, dest, now):
        if source.pos is None or dest.pos is None or now - min(source.updated, dest.updated) > POSE_TTL:
            return 0
        d = math.dist(source.pos, dest.pos)
        return round(255 * max(0, 1 - d / dest.distance) ** 2)

    def route(self, source, data, now):
        if self.peers.get(source.ident) is not source or not source.ptt or source.deaf or len(data) < 6 or len(data) > 5 + MAX_PACKET:
            return
        seq, = struct.unpack_from("!I", data, 1)
        if seq <= source.sequence:
            return
        source.sequence = seq
        for dest in self.peers.values():
            if dest is source or dest.room != source.room or not dest.writer or dest.deaf or source.ident in dest.muted:
                continue
            gain = self.gain(source, dest, now)
            if not gain:
                continue
            packet = b"A" + source.ident + bytes([gain]) + data[1:]
            if dest.queue.full():
                dest.queue.get_nowait()
                self.dropped += 1
            dest.queue.put_nowait(packet)

    async def send_loop(self, p):
        while True:
            data = await p.queue.get()
            source = self.peers.get(data[1:7])
            if source and source.room == p.room and not p.deaf and data[1:7] not in p.muted:
                await write_frame(p.writer, data)
                self.forwarded_bytes += len(data) + 2

    async def handle(self, reader, writer):
        if self.connections >= MAX_CONNECTIONS:
            writer.close()
            return
        self.connections += 1
        self.writers.add(writer)
        p = None
        sender = None
        try:
            hello = await asyncio.wait_for(read_frame(reader), 3)
            if len(hello) != 65 or hello[:1] != b"J":
                raise ValueError("join")
            ticket = hello[1:].decode("ascii")
            key = self.tickets.pop(ticket, None)
            if key is None:
                raise ValueError("ticket")
            p = self.peers[key]
            if time.monotonic() - p.granted > TICKET_TTL:
                raise ValueError("expired ticket")
            p.writer = writer
            writer.transport.set_write_buffer_limits(high=1024, low=256)
            await write_frame(writer, b"K" + p.ident)
            sender = asyncio.create_task(self.send_loop(p))
            sender.add_done_callback(lambda t: writer.close() if not t.cancelled() else None)
            while True:
                msg = await asyncio.wait_for(read_frame(reader), 15)
                now = time.monotonic()
                p.credit = min(5, p.credit + (now - p.clock) * 55)
                p.clock = now
                if p.credit < 1:
                    raise ValueError("rate exceeded")
                p.credit -= 1
                if msg in (b"T0", b"T1"):
                    p.ptt = msg == b"T1" and not p.deaf
                elif msg in (b"D0", b"D1"):
                    p.deaf = msg == b"D1"
                    if p.deaf:
                        p.ptt = False
                        while not p.queue.empty():
                            p.queue.get_nowait()
                elif len(msg) == 7 and msg[:1] in (b"M", b"U"):
                    target = self.peers.get(msg[1:])
                    if target and target.room == p.room:
                        (p.muted.add if msg[:1] == b"M" else p.muted.discard)(target.ident)
                elif len(msg) == 2 and msg[:1] == b"R" and 5 <= msg[1] <= MAX_RANGE:
                    p.distance = msg[1]
                elif msg == b"H":
                    pass  # heartbeat, no audio
                elif msg[:1] == b"A" and 6 <= len(msg) <= 5 + MAX_PACKET:
                    self.route(p, msg, now)
                else:
                    raise ValueError("command")
        except (ValueError, UnicodeError, ConnectionError, asyncio.IncompleteReadError, TimeoutError):
            pass
        finally:
            if sender:
                sender.cancel()
                await asyncio.gather(sender, return_exceptions=True)
            if p and self.peers.get(p.ident) is p:
                self.revoke(p.ident.hex())
            self.connections -= 1
            self.writers.discard(writer)
            writer.close()
            try:
                await writer.wait_closed()
            except ConnectionError:
                pass
