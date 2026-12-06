"""Sign the exact manifest bytes with a per-user DPAPI-protected RSA key.

Run only on the authorized Windows release coordinator. The private key never
leaves the user's LocalAppData directory in plaintext or enters Git.
"""
import argparse
import ctypes as c
import hashlib
import os
import sys
from pathlib import Path
from ctypes import wintypes as w
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import padding, rsa

class Blob(c.Structure):
    _fields_ = [("cbData", w.DWORD), ("pbData", c.POINTER(c.c_ubyte))]

def dpapi(data, decrypt=False):
    src = (c.c_ubyte * len(data)).from_buffer_copy(data)
    inp = Blob(len(data), c.cast(src, c.POINTER(c.c_ubyte)))
    out = Blob()
    crypt = c.WinDLL("crypt32", use_last_error=True)
    kernel = c.WinDLL("kernel32", use_last_error=True)
    kernel.LocalFree.argtypes = [c.c_void_p]
    kernel.LocalFree.restype = c.c_void_p
    f = crypt.CryptUnprotectData if decrypt else crypt.CryptProtectData
    f.argtypes = [c.POINTER(Blob), c.c_void_p, c.c_void_p, c.c_void_p,
                  c.c_void_p, w.DWORD, c.POINTER(Blob)]
    f.restype = w.BOOL
    if not f(c.byref(inp), None, None, None, None, 1, c.byref(out)):
        raise c.WinError(c.get_last_error())
    try:
        return c.string_at(out.pbData, out.cbData)
    finally:
        kernel.LocalFree(c.cast(out.pbData, c.c_void_p))

def key_for(root):
    key_dir = Path(os.environ["LOCALAPPDATA"]) / "JibbersPlaytestReleaseSigning"
    key_dir.mkdir(exist_ok=True)
    path = key_dir / "rsa3072.dpapi"
    public_path = root / "launcher" / "ReleasePublicKey.txt"
    expected = public_path.read_bytes().replace(b"\r\n", b"\n").strip()
    if path.exists():
        key = serialization.load_der_private_key(dpapi(path.read_bytes(), True), password=None)
    else:
        if expected != b"UNCONFIGURED":
            raise RuntimeError("Trust root already set; refusing to rotate release key")
        key = rsa.generate_private_key(public_exponent=65537, key_size=3072)
        der = key.private_bytes(serialization.Encoding.DER, serialization.PrivateFormat.PKCS8, serialization.NoEncryption())
        with path.open("xb") as dest:
            dest.write(dpapi(der))
    public = key.public_key().public_bytes(serialization.Encoding.PEM, serialization.PublicFormat.SubjectPublicKeyInfo)
    if expected not in (b"UNCONFIGURED", public.strip()):
        raise RuntimeError("Release signing key does not match the existing public key")
    public_path.write_bytes(public)
    print("Release public key fingerprint SHA256=" + hashlib.sha256(public).hexdigest().upper())
    return key

def main():
    p = argparse.ArgumentParser()
    p.add_argument("root", type=Path)
    p.add_argument("--manifest", type=Path)
    args = p.parse_args()
    root = args.root.resolve()
    key = key_for(root)
    if args.manifest:
        raw = args.manifest.read_bytes()
        if len(raw)>65536:
            raise ValueError("Manifest oversized")
        pad = padding.PSS(mgf=padding.MGF1(hashes.SHA256()), salt_length=32)
        sig = key.sign(raw, pad, hashes.SHA256())
        key.public_key().verify(sig, raw, pad, hashes.SHA256())
        args.manifest.with_name("manifest.sig").write_bytes(sig)
        print("RSA-PSS SHA256 detached manifest signature verified")
if __name__ == "__main__":
    main()
