"""Baseline script smoke tests using only disposable fake Steam files."""
import hashlib
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PS = shutil.which("powershell.exe")


@unittest.skipUnless(PS, "Windows PowerShell required")
class BetaScriptSmoke(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="jibbers-qa-")
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.game = self.root / "steamapps" / "common" / "QA Fake Playtest"
        self.game.mkdir(parents=True)
        (self.game / "Jibbers.exe").write_bytes(b"not an executable")
        self.manifest = self.game.parent.parent / "appmanifest_4397910.acf"
        self.manifest.write_text('"appid" "4397910"\n"buildid" "26701377"')
        self.release = self.root / "release"
        self.release.mkdir()
        for name in ("Install-Beta.ps1", "Update-Beta.ps1"):
            shutil.copy2(ROOT / "release" / name, self.release / name)

    def run_script(self, name, *extra):
        return subprocess.run([PS, "-NoProfile", "-NonInteractive",
            "-ExecutionPolicy", "Bypass", "-File", str(self.release / name),
            "-GamePath", str(self.game), *extra], capture_output=True,
            text=True, timeout=30)

    def snapshot(self):
        return {str(p.relative_to(self.game)): hashlib.sha256(p.read_bytes()).hexdigest()
                for p in self.game.rglob("*") if p.is_file()}

    def test_wrong_build_is_non_destructive(self):
        self.manifest.write_text('"appid" "4397910"\n"buildid" "1"')
        before = self.snapshot()
        for script, args in (("Install-Beta.ps1", ("-PlayerName", "QA")),
                             ("Update-Beta.ps1", ())):
            result = self.run_script(script, *args)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("26701377", result.stderr + result.stdout)
            self.assertEqual(before, self.snapshot())

    def test_update_preserves_and_backs_up(self):
        core = self.game / "BepInEx" / "core"
        plugins = self.game / "BepInEx" / "plugins"
        config = self.game / "BepInEx" / "config"
        for d in (core, plugins, config):
            d.mkdir(parents=True)
        (core / "BepInEx.Unity.IL2CPP.dll").write_bytes(b"fake loader")
        (plugins / "Unrelated.dll").write_bytes(b"other mod")
        (config / "settings.json").write_bytes(b'{"name":"QA"}')
        dll = plugins / "JibbersPlaytestDemoPort.dll"
        dll.write_bytes(b"old plugin")
        (self.release / dll.name).write_bytes(b"new plugin")
        before = self.snapshot()
        result = self.run_script("Update-Beta.ps1")
        if result.returncode and "Close Jibbers completely" in result.stderr:
            self.skipTest("Shared game running; no restart requested")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual(dll.read_bytes(), b"new plugin")
        backup = list(self.game.glob("JibbersBetaBackup-v023-*"))
        self.assertEqual(len(backup), 1)
        self.assertEqual((backup[0] / dll.name).read_bytes(), b"old plugin")
        after = self.snapshot()
        for path, digest in before.items():
            if path != str(dll.relative_to(self.game)):
                self.assertEqual(after[path], digest)
        # Manual rollback exercise, fixture only.
        shutil.copy2(backup[0] / dll.name, dll)
        self.assertEqual(dll.read_bytes(), b"old plugin")


if __name__ == "__main__":
    unittest.main(verbosity=2)
