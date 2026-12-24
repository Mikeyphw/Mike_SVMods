"""Synthetic packaging fixtures; these do not qualify actual game binaries."""
import hashlib
import json
import os
from pathlib import Path
import stat
import sys
import tempfile
import unittest
from unittest.mock import patch
import warnings
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import qualify_game_build as game
import qualify_hosted_game_build as hosted
import stage_hosted_candidates as candidates


class CandidateTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.folder = Path(self.temp.name)
        self.refs = self.folder / "refs"
        self.private = self.folder / "private"
        self.receipt = self.folder / "hosted.json"
        self.dest = self.folder / "public"
        self.refs.mkdir()
        self.private.mkdir()
        self.reference = {"commit": "fixture-reference", "tree": "fixture-tree"}
        self.private_hash = hashlib.sha256(b"private reference fixture").hexdigest()
        (self.refs / "SHA256SUMS").write_text(self.private_hash + "  private.dll\n")
        self.raw = {"head": "head", "tree": "tree", "status": candidates.PASS,
                    "builds": {}, "game_linked_tests": {}, "failures": {}}
        for config in game.CONFIGS:
            for mod in game.MODS:
                expected = game.inventory(ROOT, mod, config)
                payload = f"{config}/{mod} synthetic assembly".encode()
                dd = hashlib.sha256(payload).hexdigest()
                meta = {"Name": mod, "Sha256": dd, "EmbeddedText": expected["embedded"],
                        "Resources": expected["resources"],
                        "Types": list(game.DEV_TYPES.get(mod, ())) if config == "Dev" else [],
                        "Methods": list(game.DEV_METHODS.get(mod, ())) if config == "Dev" else []}
                key = f"{config}-{mod}"
                path = self.private / (key + ".zip")
                with zipfile.ZipFile(path, "w") as z:
                    for name in expected["shipped"]:
                        z.writestr(f"{mod}/{name}", (ROOT / mod / name).read_bytes())
                    z.writestr(f"{mod}/{mod}.dll", payload)
                self.raw["builds"][key] = {"archive": path.name, "sha256": game.sha(path),
                    "entries": {**expected["shipped"], mod + ".dll": dd},
                    "metadata": meta, "log_sha256": "a" * 64}
        for project in (ROOT / "Tests").glob("*/*.csproj"):
            name = project.stem
            if ".Portable." in name or name in ("RoosterControl.PureTests", "EggsInWild.AnimalNotes.Tests"):
                continue
            trx = self.private / (name + ".trx")
            trx.write_text('<TestRun><ResultSummary outcome="Completed"><Counters total="1" executed="1" passed="1" failed="0" error="0" timeout="0" aborted="0" inconclusive="0" notExecuted="0"/></ResultSummary><Results><UnitTestResult outcome="Passed"/></Results></TestRun>')
            self.raw["game_linked_tests"][name] = {**hosted.inspect_trx(trx), "trx_sha256": game.sha(trx),
                                                   "log_sha256": "b" * 64}
        self.refresh_receipt()
        self.env = patch.dict(os.environ, {"B32_SOURCE_COMMIT": "head", "B32_RUN_ID": "10", "B32_RUN_ATTEMPT": "2"})
        self.env.start()
        self.addCleanup(self.env.stop)
        self.git = patch.object(candidates, "git", side_effect=lambda root, *args: "" if args[0] == "status" else "head\ntree")
        self.git.start()
        self.addCleanup(self.git.stop)
        self.verify = patch.object(candidates, "verify_reference", return_value=(self.refs, self.reference))
        self.verify.start()
        self.addCleanup(self.verify.stop)

    def refresh_receipt(self):
        (self.private / "build-receipt.json").write_text(json.dumps(self.raw))
        self.hosted = {"status": "PASS", "stage": "complete", "head": "head", "tree": "tree",
                       "platform": "linux-x64", "run_id": "10", "run_attempt": "2",
                       "game_runtime": "NOT_RUN", "release_qualified": False,
                       "reference": self.reference, "build": hosted.summarize_build(self.private, "head", "tree")}
        self.receipt.write_text(json.dumps(self.hosted))

    def stage(self):
        return candidates.stage(self.refs, self.private, self.receipt, self.dest, "linux-x64")

    def test_whole_roster_and_b34_receipt(self):
        (self.private / "private.log").write_text("must not expose")
        (self.private / "unwanted.dll").write_bytes(b"private reference fixture")
        result = self.stage()
        self.assertEqual(candidates.TARGETS, set(result["builds"]))
        self.assertEqual({"SHA256SUMS", "build-receipt.json"} |
                         {key + ".zip" for key in candidates.TARGETS},
                         {p.name for p in self.dest.iterdir()})
        self.assertFalse(result["release_qualified"])
        self.assertEqual("NOT_RUN", result["game_runtime"])
        self.assertEqual("10", result["run_id"])
        for line in (self.dest / "SHA256SUMS").read_text().splitlines():
            digest, name = line.split("  ", 1)
            self.assertEqual(digest, game.sha(self.dest / name))
        for key, row in result["builds"].items():
            self.assertEqual(key + ".zip", row["archive"])
            self.assertEqual(row["sha256"], game.sha(self.dest / row["archive"]))

    def test_stale_attempt_refused(self):
        self.hosted["run_attempt"] = "1"
        self.receipt.write_text(json.dumps(self.hosted))
        with self.assertRaisesRegex(ValueError, "stale"):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_failed_qualification_refused(self):
        self.hosted["status"] = "FAILED"
        self.receipt.write_text(json.dumps(self.hosted))
        with self.assertRaises(ValueError):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_missing_archive_never_exposes_partial_set(self):
        (self.private / "Dev-RoosterControl.zip").unlink()
        with self.assertRaises(ValueError):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_tampered_archive_rejected(self):
        with (self.private / "Release-NestCore.zip").open("ab") as stream:
            stream.write(b"tamper")
        with self.assertRaisesRegex(ValueError, "digest mismatch"):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_extra_dll_even_with_rehashed_receipts_refused(self):
        key = "Release-NestCore"
        path = self.private / (key + ".zip")
        with zipfile.ZipFile(path, "a") as z:
            z.writestr("NestCore/StardewModdingAPI.dll", b"private reference fixture")
        self.raw["builds"][key]["sha256"] = game.sha(path)
        self.refresh_receipt()
        with self.assertRaisesRegex(ValueError, "archive member"):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_duplicate_member_rejected_even_with_rehashed_receipts(self):
        key = "Release-NestCore"
        path = self.private / (key + ".zip")
        with warnings.catch_warnings():
            warnings.simplefilter("ignore", UserWarning)
            with zipfile.ZipFile(path, "a") as z:
                z.writestr("NestCore/manifest.json", b"duplicate")
        self.raw["builds"][key]["sha256"] = game.sha(path)
        self.refresh_receipt()
        with self.assertRaisesRegex(ValueError, "archive member"):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_private_dll_renamed_entry_rejected(self):
        key = "Release-NestCore"
        path = self.private / (key + ".zip")
        row = self.raw["builds"][key]
        row["entries"]["NestCore.dll"] = self.private_hash
        row["metadata"]["Sha256"] = self.private_hash
        row["sha256"] = game.sha(path)
        self.refresh_receipt()
        with self.assertRaisesRegex(ValueError, "private reference bytes"):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_unsafe_zip_symlink_rejected(self):
        key = "Release-NestCore"
        path = self.private / (key + ".zip")
        with zipfile.ZipFile(path) as z:
            members = {name: z.read(name) for name in z.namelist()}
        with zipfile.ZipFile(path, "w") as z:
            for name, content in members.items():
                info = zipfile.ZipInfo(name)
                if name == "NestCore/NestCore.dll":
                    info.create_system = 3
                    info.external_attr = (stat.S_IFLNK | 0o777) << 16
                z.writestr(info, content)
        self.raw["builds"][key]["sha256"] = game.sha(path)
        self.refresh_receipt()
        with self.assertRaisesRegex(ValueError, "Unsafe archive member"):
            self.stage()
        self.assertFalse(self.dest.exists())

    def test_overlapping_output_refused(self):
        self.dest = self.private / "public"
        with self.assertRaisesRegex(ValueError, "disjoint"):
            self.stage()
        self.assertFalse(self.dest.exists())


if __name__ == "__main__":
    unittest.main()
