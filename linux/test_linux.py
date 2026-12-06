"""Linux-only synthetic tests; no real Steam files are changed."""
import json
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
import JibbersPlaytestLinux as port

class Tests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.base = Path(tmp.name)
        self.root = self.base / "Steam/steamapps/common/Jibbers Playtest"
        self.root.mkdir(parents=True)
        (self.root / "Jibbers.exe").write_bytes(b"synthetic")
        self.acf = self.root.parent.parent / "appmanifest_4397910.acf"
        self.acf.write_text('"appid" "4397910" "buildid" "26701377" "installdir" "Jibbers Playtest"')
        self.bundle = self.base / "bundle"
        self.bundle.mkdir()
        self.tx = port.Transaction(self.root, lambda: None)

    def manifest(self, sequence=1, content=b"new"):
        hashes = {}
        for rel in port.PLUGINS:
            p = self.bundle / Path(rel).name
            p.write_bytes(content + Path(rel).name.encode())
            hashes[rel] = port.sha(p)
        return {"schema":1,"channel":"beta","appId":port.APP,"buildId":port.BUILD,
                "version":"0.3.0","sequence":sequence,"allowBaselineInterop":False,
                "allowFreshBootstrap":False,"loaderSha256":port.LOADER_HASH,"plugins":hashes}

    def old(self):
        for rel in port.PLUGINS:
            p = self.root / rel
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(b"old")
        other = self.root / "BepInEx/plugins/unrelated.dll"
        other.write_bytes(b"keep")
        return other

    def test_detect_and_build(self):
        self.assertEqual(port.validate_game(self.root), self.root)
        home = self.base / "home"
        steam = home / ".local/share/Steam/steamapps"
        steam.mkdir(parents=True)
        (steam / "libraryfolders.vdf").write_text('"path" "' + str(self.base / "Steam") + '"')
        self.assertEqual(port.detect_games(home), [self.root])
        self.acf.write_text(self.acf.read_text().replace(port.BUILD, "999"))
        with self.assertRaises(port.Error):
            port.validate_game(self.root)

    def test_paths_and_hosts(self):
        for rel in ("../x","x/../y","/x","C:/x","x//y"):
            with self.assertRaises(port.Error):
                port.safe(self.root, rel)
        (self.root / "link").symlink_to(self.base, target_is_directory=True)
        with self.assertRaises(port.Error):
            port.safe(self.root, "link/x")
        for url in ("http://github.com/x","https://evil.com/x","https://github.com.evil.com/x","https://x@github.com/x","https://github.com:8443/x"):
            self.assertFalse(port.allowed_url(url))
        self.assertTrue(port.allowed_url(port.BASE))

    def test_signed_manifest_tamper(self):
        key = self.base / "private.pem"
        pub = self.base / "public.pem"
        openssl = shutil.which("openssl")
        self.assertIsNotNone(openssl)
        subprocess.run([openssl,"genpkey","-algorithm","RSA","-pkeyopt","rsa_keygen_bits:3072","-out",str(key)],check=True,capture_output=True)
        subprocess.run([openssl,"pkey","-in",str(key),"-pubout","-out",str(pub)],check=True,capture_output=True)
        m = self.manifest()
        raw = self.bundle / "manifest.json"
        sig = self.bundle / "manifest.sig"
        def sign(obj):
            raw.write_text(json.dumps(obj))
            subprocess.run([openssl,"dgst","-sha256","-sign",str(key),"-sigopt","rsa_padding_mode:pss","-sigopt","rsa_pss_saltlen:32","-sigopt","rsa_mgf1_md:sha256","-out",str(sig),str(raw)],check=True,capture_output=True)
        sign(m)
        self.assertEqual(port.verify_bundle(self.bundle,pub.read_text()),m)
        with self.assertRaises(port.Error):
            port.verify_bundle(self.bundle)
        raw.write_bytes(raw.read_bytes()+b" ")
        with self.assertRaises(port.Error):
            port.verify_bundle(self.bundle,pub.read_text())
        sign(dict(m,buildId="wrong"))
        with self.assertRaises(port.Error):
            port.verify_bundle(self.bundle,pub.read_text())
        sign(m)
        (self.bundle/Path(port.PLUGINS[0]).name).write_bytes(b"tamper")
        with self.assertRaises(port.Error):
            port.verify_bundle(self.bundle,pub.read_text())

    def test_install_rollback_and_replay(self):
        other = self.old()
        m1 = self.manifest()
        with self.tx.lock():
            self.assertTrue(self.tx.install(m1,self.bundle))
            self.assertFalse(self.tx.install(m1,self.bundle))
        m2 = self.manifest(2,b"next")
        with self.tx.lock():
            self.tx.install(m2,self.bundle)
            self.tx.rollback()
            self.assertTrue(self.tx.state()["paused"])
            self.assertEqual(self.tx.state()["sequence"],2)
            for rel in port.PLUGINS:
                self.assertEqual(port.digest(self.root,rel),m1["plugins"][rel])
            with self.assertRaises(port.Error):
                self.tx.install(m1,self.bundle)
            self.tx.install(m2,self.bundle)
        self.assertEqual(other.read_bytes(),b"keep")

    def test_failure_recovery_and_external_change(self):
        self.old()
        m = self.manifest()
        def fail(i):
            if i == 0:
                raise RuntimeError("simulated failure")
        with self.tx.lock():
            with self.assertRaises(RuntimeError):
                self.tx.install(m,self.bundle,fail)
            for rel in port.PLUGINS:
                self.assertEqual((self.root/rel).read_bytes(),b"old")
            self.assertFalse((self.tx.store/"pending.json").exists())
            self.tx.install(m,self.bundle)
            p = self.root/port.PLUGINS[0]
            p.write_bytes(b"external")
            with self.assertRaises(port.Error):
                self.tx.rollback()
            self.assertEqual(p.read_bytes(),b"external")

    def test_exclusive_lock(self):
        with self.tx.lock():
            with self.assertRaises(port.Error):
                with port.Transaction(self.root,lambda:None).lock():
                    pass

    def test_first_rollback_and_config(self):
        m = self.manifest()
        port.init_player(self.root,"Arch Friend")
        port.init_player(self.root,"Different")
        self.assertEqual(json.loads((self.root/port.CFG).read_text())["name"],"Arch Friend")
        with self.tx.lock():
            self.tx.install(m,self.bundle)
            self.tx.rollback()
            for rel in port.PLUGINS:
                self.assertFalse((self.root/rel).exists())
        self.assertTrue((self.root/port.CFG).is_file())

    def test_fresh_install_refused(self):
        with patch.object(port,"idle"),patch.object(port,"get_bundle") as download:
            with self.assertRaisesRegex(port.Error,"Fresh installations are not supported"):
                port.update(self.root,"Friend")
            download.assert_not_called()

if __name__ == "__main__":
    unittest.main()
