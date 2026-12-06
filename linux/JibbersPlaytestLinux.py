#!/usr/bin/env python3
"""Jibbers Playtest Linux/Proton updater. Python 3.11+, OpenSSL 3, Linux x86_64."""
import argparse
import contextlib
import fcntl
import hashlib
import json
import os
import platform
import re
import shutil
import ssl
import subprocess
import sys
import tempfile
import urllib.parse
import urllib.request
import uuid
import zipfile
from pathlib import Path

APP = "4397910"
BUILD = "26701377"
CHANNEL = "beta"
BASE = "https://github.com/tr1llaa/Jibbers-Playtest-Mod-Studio/releases/download/beta/"
LOADER_URL = "https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip"
LOADER_HASH = "5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4"
# Substituted from launcher/ReleasePublicKey.txt at packaging time.
KEY = """-----BEGIN PUBLIC KEY-----
MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEAsdKOeATQnbvWkEwwxhgg
f+unBSwXn8kra0nErRicCj2IqMFq8IHpMyoqy7EDB3EAdcPFpyMUHJ0M/YKTkXHK
sL7k9DZc8KbjfYpPflUkl5vwazffAQfzBOu7rqCgcOCT6uPb2lRZBmPhJ5rDgq0q
SD6irwsxjPEInei7IGl/wVh5ReUb6VP2Us6RImR7T+QYCi3OMl4bhQt474O4JUoT
cToOMHCBtOW83MjyVzoc9Ez8KJTkHXl4cq8xn4GwVCWJTDuHxTkyLvvHujHv6B1o
LGyK7UQTfQ8PCKxglW6k+lQyc/cf54A40lKvietKEfL03uVsWOMwJqaxzh4pqTmz
YHAvutcl4s4RI/1VROQJijHTr5F5RkftyyW/pbr4zf/7UhueOTjpf2qGLYQlC8qc
Zkb21Ip8uVKsx+jwirHT59VcarkX5Z95su+focMmU/jDLkyp5WcfDFgwLVopGSqN
r3+HHj/2NFC1+MB/CNz2TsmDCJBq8LWPfk8oVp3ZrgiRAgMBAAE=
-----END PUBLIC KEY-----"""
PLUGINS = ("BepInEx/plugins/JibbersPlaytestDemoPort.dll",
           "BepInEx/plugins/JibbersPlaytestSkybox.dll")
OVERRIDES = {
    "BepInEx/core/Il2CppInterop.HarmonySupport.dll": "62F8E9449AC0DA6F6A05EFB3168EC605FEA37746B157DE587CDDC82FA6B73CFE",
    "BepInEx/core/Il2CppInterop.Runtime.dll": "085372739E94CF78DBB2D885143FC6DA2C9A19E8E9A499E4176A7E25DF3CBE4F",
    "BepInEx/core/Il2CppInterop.Common.dll": "1C7AA949854337CFA984553BC29D2A0A42BF11C40B35E80DA95A88E7C4B9ABB1",
}
HOSTS = {"github.com", "release-assets.githubusercontent.com",
         "objects.githubusercontent.com", "builds.bepinex.dev"}
STORE = ".jibbers-playtest-linux"
CFG = "BepInEx/config/JibbersDemoPort.browser.json"
HEX = re.compile(r"[0-9a-fA-F]{64}\Z")
TXID = re.compile(r"[0-9a-f]{32}\Z")
LAUNCH_OPTION = 'WINEDLLOVERRIDES="winhttp=n,b" %command%'


class Error(Exception):
    pass


def demand(condition, message):
    if not condition:
        raise Error(message)


def unique_pairs(pairs):
    result = {}
    for key, value in pairs:
        demand(key not in result, "Duplicate JSON key")
        result[key] = value
    return result


def parse_json(data):
    return json.loads(data, object_pairs_hook=unique_pairs,
                      parse_constant=lambda _: (_ for _ in ()).throw(Error("Invalid JSON constant")))


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest().upper()


def safe(root, relative):
    demand(isinstance(relative, str) and not any(x in relative for x in ("\\", ":", "\x00")),
           "Unsafe path")
    parts = relative.split("/")
    demand(all(p not in ("", ".", "..") for p in parts), "Unsafe path")
    result = root
    for part in parts:
        result = result / part
        demand(not result.is_symlink(), "Refusing symbolic link: " + relative)
    return result


def digest(root, rel):
    path = safe(root, rel)
    if path.exists():
        demand(path.is_file(), "Not a regular file: " + rel)
        return sha(path)
    return None


def sync_dir(path):
    fd = os.open(path, os.O_RDONLY | os.O_DIRECTORY)
    try:
        os.fsync(fd)
    finally:
        os.close(fd)


def atomic(dst, data=None, source=None):
    dst.parent.mkdir(parents=True, exist_ok=True)
    demand(not dst.is_symlink(), "Destination is a symbolic link")
    fd, name = tempfile.mkstemp(prefix=".jps-", dir=dst.parent)
    try:
        with os.fdopen(fd, "wb") as stream:
            if source is not None:
                with source.open("rb") as inp:
                    shutil.copyfileobj(inp, stream)
            else:
                stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
        os.replace(name, dst)
        sync_dir(dst.parent)
    finally:
        if os.path.exists(name):
            os.unlink(name)


def json_write(path, obj):
    atomic(path, json.dumps(obj, sort_keys=True, indent=2).encode())


def json_read(path):
    demand(path.is_file() and not path.is_symlink() and path.stat().st_size <= 262144,
           "Missing or oversized metadata")
    return parse_json(path.read_bytes())


def delete(path):
    path.unlink(missing_ok=True)
    sync_dir(path.parent)


def steam_fields(path):
    demand(path.is_file() and path.stat().st_size <= 2097152, "Steam manifest missing")
    text = path.read_text(encoding="utf-8-sig")
    result = {}
    for field in ("appid", "buildid", "installdir"):
        matches = re.findall(r'"' + field + r'"\s+"([^"]+)"', text, re.I)
        demand(len(matches) == 1, "Invalid Steam manifest field: " + field)
        result[field] = matches[0]
    return result


def validate_game(path):
    root = Path(path).expanduser().resolve(strict=True)
    demand(root.parent.name == "common" and root.parent.parent.name == "steamapps",
           "Select the Playtest directory under steamapps/common")
    fields = steam_fields(root.parent.parent / ("appmanifest_" + APP + ".acf"))
    demand(fields["appid"] == APP and fields["buildid"] == BUILD and fields["installdir"] == root.name,
           "Wrong app/build. Required Steam Playtest " + APP + ", build " + BUILD)
    demand(safe(root, "Jibbers.exe").is_file(), "Windows Playtest executable missing; force Proton")
    return root


def detect_games(home=None):
    home = Path.home() if home is None else home
    steam_roots = [home / ".local/share/Steam", home / ".steam/steam",
                   home / ".steam/root", home / ".var/app/com.valvesoftware.Steam/.local/share/Steam"]
    if os.environ.get("XDG_DATA_HOME"):
        steam_roots.append(Path(os.environ["XDG_DATA_HOME"]) / "Steam")
    libraries = set()
    for root in steam_roots:
        if root.is_dir():
            libraries.add(root.resolve())
            vdf = root / "steamapps/libraryfolders.vdf"
            if vdf.is_file() and vdf.stat().st_size < 2097152:
                for value in re.findall(r'"path"\s+"((?:\\.|[^"\\])*)"', vdf.read_text(encoding="utf-8", errors="replace")):
                    libraries.add(Path(value.replace("\\\\", "\\").replace('\\"', '"')).expanduser().resolve())
    result = set()
    for library in libraries:
        try:
            apps = library / "steamapps"
            fields = steam_fields(apps / ("appmanifest_" + APP + ".acf"))
            name = fields["installdir"]
            demand(name not in (".", "..") and "/" not in name and "\\" not in name, "Unsafe install directory")
            result.add(validate_game(apps / "common" / name))
        except (Error, OSError, UnicodeError):
            pass
    return sorted(result)


def idle():
    # Steam may spawn a Proton helper before Jibbers.exe appears.
    for proc in Path("/proc").iterdir():
        if not proc.name.isdecimal() or int(proc.name) == os.getpid():
            continue
        try:
            if proc.stat().st_uid != os.getuid():
                continue
            comm = (proc / "comm").read_bytes().strip().lower()
            args = (proc / "cmdline").read_bytes().lower().split(b"\0")
            env = (proc / "environ").read_bytes().split(b"\0")
            if (comm in (b"jibbers", b"jibbers.exe") or
                any(a.replace(b"\\", b"/").rsplit(b"/", 1)[-1] == b"jibbers.exe" for a in args) or
                b"SteamAppId=4397910" in env or b"SteamGameId=4397910" in env or
                b"STEAM_COMPAT_APP_ID=4397910" in env):
                raise Error("Close Jibbers Playtest in Steam before updating or rolling back")
        except (FileNotFoundError, ProcessLookupError, PermissionError):
            continue


def allowed_url(url):
    p = urllib.parse.urlsplit(url)
    return p.scheme == "https" and p.hostname in HOSTS and p.port in (None, 443) and not p.username and not p.password


class Redirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        demand(allowed_url(newurl), "Unapproved download redirect")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def download(url, dest, maximum):
    demand(allowed_url(url), "Unapproved download host")
    opener = urllib.request.build_opener(Redirect(), urllib.request.HTTPSHandler(context=ssl.create_default_context()))
    request = urllib.request.Request(url, headers={"User-Agent": "JibbersPlaytestLinux/0.3.0"})
    print("Downloading " + dest.name, flush=True)
    with opener.open(request, timeout=45) as response, dest.open("xb") as output:
        demand(allowed_url(response.geturl()), "Unapproved download endpoint")
        length = response.headers.get("Content-Length")
        if length is not None:
            demand(0 <= int(length) <= maximum, "Download exceeds size limit")
        total = 0
        while chunk := response.read(65536):
            total += len(chunk)
            demand(total <= maximum, "Download exceeds size limit")
            output.write(chunk)
        if length is not None:
            demand(total == int(length), "Truncated download")


def verify_manifest(directory, key=KEY):
    raw = directory / "manifest.json"
    sig = directory / "manifest.sig"
    demand(raw.stat().st_size <= 65536 and sig.stat().st_size == 384, "Invalid manifest/signature size")
    openssl = shutil.which("openssl")
    demand(openssl, "OpenSSL is required (Arch: sudo pacman -S --needed openssl)")
    with tempfile.TemporaryDirectory() as tmp:
        pub = Path(tmp) / "public.pem"
        pub.write_text(key, encoding="ascii")
        check = subprocess.run([openssl, "dgst", "-sha256", "-verify", str(pub), "-signature", str(sig),
                                "-sigopt", "rsa_padding_mode:pss", "-sigopt", "rsa_pss_saltlen:32",
                                "-sigopt", "rsa_mgf1_md:sha256", str(raw)],
                               capture_output=True, timeout=15)
    demand(check.returncode == 0, "Release signature invalid")
    m = json_read(raw)
    demand(type(m) is dict and type(m.get("schema")) is int and m["schema"] == 1 and
           m.get("channel") == CHANNEL and m.get("appId") == APP and m.get("buildId") == BUILD,
           "Wrong release channel or game build")
    version = m.get("version")
    demand(isinstance(version, str) and re.fullmatch(r"\d{1,8}\.\d{1,8}\.\d{1,8}(?:\.\d{1,8})?", version)
           and tuple(map(int, version.split("."))) >= (0, 2, 3), "Invalid release version")
    demand(type(m.get("sequence")) is int and 1 <= m["sequence"] <= 2**63-1, "Invalid release sequence")
    demand(type(m.get("allowBaselineInterop")) is bool and type(m.get("allowFreshBootstrap")) is bool,
           "Invalid loader flags")
    demand(m.get("loaderSha256", "").upper() == LOADER_HASH, "Unapproved loader")
    plugins = m.get("plugins")
    demand(type(plugins) is dict and set(plugins) == set(PLUGINS) and
           all(isinstance(v, str) and HEX.fullmatch(v) for v in plugins.values()), "Unexpected plugin paths/hashes")
    return m


def verify_bundle(directory, key=KEY):
    m = verify_manifest(directory, key)
    for rel, expected in m["plugins"].items():
        path = directory / Path(rel).name
        demand(path.is_file() and path.stat().st_size <= 100000000 and sha(path) == expected.upper(),
               "Plugin hash mismatch: " + Path(rel).name)
    return m


def audit_loader(root, archive, allow_baseline):
    demand(sha(archive) == LOADER_HASH, "Loader archive hash mismatch")
    baseline = allow_baseline and all(digest(root, n) == h for n, h in OVERRIDES.items())
    names = set()
    total = 0
    with zipfile.ZipFile(archive) as z:
        demand(len(z.infolist()) <= 5000, "Unexpected loader archive")
        for entry in z.infolist():
            name = entry.filename.rstrip("/")
            safe(root, name)
            demand((entry.external_attr >> 16) & 0o170000 != 0o120000, "Archive symbolic link")
            if entry.is_dir():
                continue
            demand(name not in names, "Duplicate archive entry")
            names.add(name)
            if name in ("changelog.txt", "README.md", "LICENSE", "LICENSE.txt", "doorstop_config.ini"):
                continue
            demand(name in ("winhttp.dll", ".doorstop_version") or
                   name.startswith(("BepInEx/core/", "dotnet/")), "Unexpected archive entry")
            total += entry.file_size
            demand(total <= 500000000, "Oversized loader archive")
            with z.open(entry) as stream:
                expected = hashlib.file_digest(stream, "sha256").hexdigest().upper()
            if baseline and name in OVERRIDES:
                expected = OVERRIDES[name]
            demand(digest(root, name) == expected,
                   "Existing loader incompatible/missing: " + name + ". Fresh bootstrap is not supported.")
    demand({"winhttp.dll", ".doorstop_version", "doorstop_config.ini",
            "BepInEx/core/BepInEx.Unity.IL2CPP.dll", "BepInEx/core/Il2CppInterop.Runtime.dll"} <= names,
           "Incomplete official archive")
    config = safe(root, "doorstop_config.ini").read_text(encoding="utf-8-sig")
    demand(re.search(r"^\s*enabled\s*=\s*true\s*$", config, re.I | re.M) and
           re.search(r"^\s*target_assembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx\.Unity\.IL2CPP\.dll\s*$",
                     config, re.I | re.M), "Loader disabled or wrong target")
    demand(safe(root, "BepInEx/interop/Assembly-CSharp.dll").is_file(),
           "Run a compatible loader under Proton to generate local interop first. Do not copy Windows game interop.")
    demand(not safe(root, "BepInEx/plugins/JibbersPlaytestCommunity.dll").exists(), "Old experimental plugin present")
    return "existing beta profile" if baseline else "official loader profile"


class Transaction:
    def __init__(self, root, idle_check=idle):
        self.root = root
        self.idle = idle_check
        self.store = safe(root, STORE)
        self.store.mkdir(exist_ok=True)

    @contextlib.contextmanager
    def lock(self):
        lock = safe(self.store, "lock")
        with lock.open("a+b") as f:
            try:
                fcntl.flock(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
            except BlockingIOError as ex:
                raise Error("Another Linux launcher is running") from ex
            self.idle()
            self.recover()
            yield self

    def state(self):
        p = safe(self.store, "state.json")
        if not p.exists():
            return {"current": None, "sequence": 0, "fingerprint": "", "paused": False}
        s = json_read(p)
        demand(type(s) is dict and (s.get("current") is None or
               isinstance(s["current"], str) and TXID.fullmatch(s["current"])) and
               type(s.get("sequence")) is int and s["sequence"] >= 0 and
               isinstance(s.get("fingerprint"), str) and
               (s["fingerprint"] == "" or HEX.fullmatch(s["fingerprint"])) and
               type(s.get("paused")) is bool, "Invalid launcher state")
        return s

    def journal(self, ident):
        demand(isinstance(ident, str) and TXID.fullmatch(ident), "Invalid transaction ID")
        j = json_read(safe(self.store, ident + "/journal.json"))
        demand(j.get("id") == ident and
               (j.get("previous") is None or isinstance(j["previous"], str) and TXID.fullmatch(j["previous"])) and
               type(j.get("files")) is dict and set(j["files"]) == set(PLUGINS), "Invalid journal")
        for entry in j["files"].values():
            demand(type(entry) is dict and (entry.get("before") is None or
                   isinstance(entry["before"], str) and HEX.fullmatch(entry["before"])) and
                   isinstance(entry.get("after"), str) and HEX.fullmatch(entry["after"]), "Invalid journal hashes")
        return j

    def restore(self, j):
        self.idle()
        for rel, info in j["files"].items():
            demand(digest(self.root, rel) in (info["before"], info["after"]),
                   "Plugin changed externally; preserved: " + rel)
            if info["before"] is not None:
                demand(digest(self.store, j["id"] + "/before/" + rel) == info["before"], "Backup hash mismatch")
        for rel, info in j["files"].items():
            self.idle()
            dest = safe(self.root, rel)
            if digest(self.root, rel) == info["before"]:
                continue
            if info["before"] is None:
                delete(dest)
            else:
                atomic(dest, source=safe(self.store, j["id"] + "/before/" + rel))
            demand(digest(self.root, rel) == info["before"], "Rollback verification failed")

    def recover(self):
        pending = safe(self.store, "pending.json")
        if not pending.exists():
            return
        p = json_read(pending)
        j = self.journal(p["id"])
        s = self.state()
        if p["op"] == "install":
            if s["current"] != j["id"]:
                self.restore(j)
        elif p["op"] == "rollback":
            self.restore(j)
            s["current"] = j["previous"]
            s["paused"] = True
            json_write(safe(self.store, "state.json"), s)
        else:
            raise Error("Invalid recovery operation")
        delete(pending)

    def install(self, m, bundle, fault=None):
        self.idle()
        state = self.state()
        fingerprint = hashlib.sha256(json.dumps(m, sort_keys=True, separators=(",", ":")).encode()).hexdigest().upper()
        demand(m["sequence"] >= state["sequence"], "Replay: older release rejected")
        demand(m["sequence"] != state["sequence"] or fingerprint == state["fingerprint"],
               "Conflicting signed release sequence")
        if state["current"]:
            current = self.journal(state["current"])
            for rel, info in current["files"].items():
                demand(digest(self.root, rel) == info["after"], "Plugin changed externally; preserve and inspect: " + rel)
        desired = {n: m["plugins"][n].upper() for n in PLUGINS}
        if state["current"] and all(digest(self.root, n) == h for n, h in desired.items()):
            state.update(sequence=m["sequence"], fingerprint=fingerprint, paused=False)
            json_write(safe(self.store, "state.json"), state)
            return False
        ident = uuid.uuid4().hex
        files = {}
        for rel, after in desired.items():
            self.idle()
            src = bundle / Path(rel).name
            demand(sha(src) == after, "Payload changed after verification")
            before = digest(self.root, rel)
            files[rel] = {"before": before, "after": after}
            if before is not None:
                backup = safe(self.store, ident + "/before/" + rel)
                atomic(backup, source=safe(self.root, rel))
                demand(sha(backup) == before, "Backup verification failed")
        j = {"id": ident, "previous": state["current"], "version": m["version"], "files": files}
        json_write(safe(self.store, ident + "/journal.json"), j)
        pending = safe(self.store, "pending.json")
        json_write(pending, {"op": "install", "id": ident})
        try:
            for i, rel in enumerate(PLUGINS):
                self.idle()
                demand(digest(self.root, rel) == files[rel]["before"], "Plugin changed during installation")
                atomic(safe(self.root, rel), source=bundle / Path(rel).name)
                demand(digest(self.root, rel) == desired[rel], "Installed hash mismatch")
                if fault:
                    fault(i)
            self.idle()
            state.update(current=ident, sequence=m["sequence"], fingerprint=fingerprint, paused=False)
            json_write(safe(self.store, "state.json"), state)
            delete(pending)
        except BaseException:
            self.recover()
            raise
        return True

    def rollback(self):
        self.idle()
        s = self.state()
        demand(s["current"] is not None, "No managed installation to roll back")
        j = self.journal(s["current"])
        for rel, info in j["files"].items():
            demand(digest(self.root, rel) == info["after"], "Plugin changed externally; rollback refused")
        json_write(safe(self.store, "pending.json"), {"op": "rollback", "id": j["id"]})
        self.recover()


def init_player(root, name):
    dest = safe(root, CFG)
    if dest.exists():
        return
    demand(re.fullmatch(r"[A-Za-z0-9 _-]{1,24}", name) and name.strip(), "Invalid player name")
    dest.parent.mkdir(parents=True, exist_ok=True)
    data = json.dumps({"host": "45.151.153.75", "port": 47650,
                       "pin_sha256": "917346D193FF2F5C755389DFC5ABCAA2148A8FAE07E744FDA6ED91A5A15D116A",
                       "name": name, "seconds": 3600}).encode()
    # Do not replace a config that another process created.
    fd, temp = tempfile.mkstemp(prefix=".jps-config-", dir=dest.parent)
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
        try:
            os.link(temp, dest)
            sync_dir(dest.parent)
        except FileExistsError:
            pass
    finally:
        os.unlink(temp)


def get_bundle(directory):
    download(BASE + "manifest.json", directory / "manifest.json", 65536)
    download(BASE + "manifest.sig", directory / "manifest.sig", 1024)
    m = verify_manifest(directory)
    for rel in PLUGINS:
        name = Path(rel).name
        download(BASE + name, directory / name, 100000000)
    return verify_bundle(directory)


def loader_cache():
    # Cache only the publicly downloaded pinned upstream archive, not any game files.
    cache = Path(os.environ.get("XDG_CACHE_HOME", Path.home() / ".cache")).expanduser() / "jibbers-playtest-linux"
    cache.mkdir(parents=True, exist_ok=True)
    cache = cache.resolve()
    path = safe(cache, "bepinex-793.zip")
    if path.is_file() and sha(path) == LOADER_HASH:
        return path
    with tempfile.TemporaryDirectory(dir=cache) as tmp:
        src = Path(tmp) / "loader.zip"
        download(LOADER_URL, src, 200000000)
        demand(sha(src) == LOADER_HASH, "Official archive hash mismatch")
        atomic(path, source=src)
    return path


def update(root, name, explicit=True):
    idle()
    demand(safe(root, "BepInEx/core/BepInEx.Unity.IL2CPP.dll").is_file() and
           safe(root, "BepInEx/interop/Assembly-CSharp.dll").is_file(),
           "Fresh installations are not supported. Existing compatible loader and locally generated interop required.")
    if not safe(root, CFG).exists():
        demand(re.fullmatch(r"[A-Za-z0-9 _-]{1,24}", name) and name.strip(), "Invalid player name")
    # Do not mix this independent journal with a Windows-launcher-managed installation.
    demand(not safe(root, ".jibbers-playtest-studio/current").exists() and
           not safe(root, ".jibbers-playtest-studio/pending").exists() and
           not safe(root, ".jibbers-playtest-studio/rollback").exists(), "Windows updater journal present; use its rollback first")
    with Transaction(root).lock() as tx:
        if not explicit:
            demand(tx.state()["current"] and not tx.state()["paused"],
                   "Automatic update paused/not adopted; run update explicitly")
        with tempfile.TemporaryDirectory() as tmp:
            directory = Path(tmp)
            m = get_bundle(directory)
            profile = audit_loader(root, loader_cache(), m["allowBaselineInterop"])
            print("Verified " + profile + "; no loader files will be modified.")
            validate_game(root)
            idle()
            changed = tx.install(m, directory)
            init_player(root, name)
            print(("Installed " if changed else "Already current: ") + m["version"])


def status(root):
    print("Steam Playtest " + APP + " / build " + BUILD)
    print("Game folder: " + str(root))
    print("Loader: " + ("present" if safe(root, "BepInEx/core/BepInEx.Unity.IL2CPP.dll").is_file() else "missing"))
    print("Local interop: " + ("present" if safe(root, "BepInEx/interop/Assembly-CSharp.dll").is_file() else "missing"))
    store = safe(root, STORE)
    if store.is_dir():
        tx = Transaction(root)
        s = tx.state()
        print("Managed version: " + (tx.journal(s["current"])["version"] if s["current"] else "none"))
        print("Auto-update: " + ("paused" if s["paused"] else "enabled" if s["current"] else "not adopted"))
        if safe(store, "pending.json").exists():
            print("Recovery required: close game and run recover")
    print("Steam launch option (set manually, preserve any existing options): " + LAUNCH_OPTION)


def play(root, name):
    idle()
    store = safe(root, STORE)
    demand(store.is_dir(), "Run update explicitly to adopt the beta first")
    with Transaction(root).lock() as tx:
        s = tx.state()
        demand(s["current"], "No managed install; run update first")
        j = tx.journal(s["current"])
        for rel, info in j["files"].items():
            demand(digest(root, rel) == info["after"], "Plugin changed externally")
    if not s["paused"]:
        update(root, name, explicit=False)
    else:
        print("Auto-update paused; launching rolled-back managed installation.")
    validate_game(root)
    idle()
    demand(not safe(store, "pending.json").exists(), "Pending recovery; cannot launch")
    tool = shutil.which("xdg-open")
    demand(tool, "xdg-open not found. Start the Playtest through Steam instead.")
    subprocess.Popen([tool, "steam://rungameid/" + APP], start_new_session=True,
                     stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    print("Steam launch requested. Load a mountain, then F7/F8.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", nargs="?", choices=("menu", "status", "update", "play", "rollback", "recover", "verify"), default="menu")
    parser.add_argument("--game", type=Path, help="Steam Playtest installation directory")
    parser.add_argument("--name", default="Friend", help="New player name (existing configuration retained)")
    parser.add_argument("--bundle", type=Path, help="For verify only: local signed release asset directory")
    args = parser.parse_args()
    demand(sys.platform.startswith("linux") and platform.machine().lower() in ("x86_64", "amd64"),
           "This port requires x86-64 Linux with Steam Proton")
    demand(os.geteuid() != 0, "Run as your normal Steam user, not root")
    if args.command == "verify":
        if args.bundle:
            m = verify_bundle(args.bundle.resolve(strict=True))
        else:
            with tempfile.TemporaryDirectory() as tmp:
                m = get_bundle(Path(tmp))
        print("Verified signed beta " + m["version"])
        return
    if args.game:
        root = validate_game(args.game)
    else:
        roots = detect_games()
        demand(len(roots) == 1, "No unique compatible Steam library detected; specify --game /path/to/steamapps/common/Jibbers\\ Playtest")
        root = roots[0]
    command = args.command
    if command == "menu":
        status(root)
        print("\n1  Install/update    2  Update & play    3  Rollback    4  Recover    5  Exit")
        choice = input("Select: ").strip()
        if choice == "5":
            return
        demand(choice in ("1", "2", "3", "4"), "Invalid option")
        command = {"1": "update", "2": "play", "3": "rollback", "4": "recover"}[choice]
        if command == "update" and not safe(root, CFG).exists():
            args.name = input("Player name [Friend]: ").strip() or "Friend"
    if command == "status":
        status(root)
    elif command == "update":
        update(root, args.name)
    elif command == "play":
        play(root, args.name)
    else:
        with Transaction(root).lock() as tx:
            if command == "rollback":
                tx.rollback()
                print("Previous plugin files restored; auto-updates paused.")
            else:
                print("Recovery complete.")


if __name__ == "__main__":
    try:
        main()
    except (Error, OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError, zipfile.BadZipFile) as exc:
        print("Jibbers Linux: " + str(exc), file=sys.stderr)
        sys.exit(1)
    except (KeyboardInterrupt, EOFError):
        print("\nCancelled", file=sys.stderr)
        sys.exit(130)
