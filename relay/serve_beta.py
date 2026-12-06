"""Owner-approved open Playtest relay, isolated from demo service."""
import asyncio,ssl
from pathlib import Path
from room import Room
ROOT=Path(__file__).resolve().parent
async def main():
    tls=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER);tls.minimum_version=ssl.TLSVersion.TLSv1_2
    tls.load_cert_chain(ROOT/'server.crt',ROOT/'server.key')
    room=Room(allow_anonymous=True)
    await room.start('0.0.0.0',47650,tls)
    print('Open Playtest beta relay ready on 47650',flush=True)
    async with room.server:await room.server.serve_forever()
if __name__=='__main__':asyncio.run(main())
