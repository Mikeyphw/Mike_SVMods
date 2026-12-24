"""Trusted workflow and reference integrity/diagnostic regression tests."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import qualify_hosted_game_build as hosted


class HostedGameTests(unittest.TestCase):
    def fixture(self, root):
        subprocess.run(["git", "init", "-q", str(root)], check=True)
        files = {}
        for platform in hosted.PLATFORMS:
            for name in hosted.GAME_REFS:
                path = root / platform / "game" / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(b"fixture not an actual game DLL")
                files[path.relative_to(root).as_posix()] = hashlib.sha256(path.read_bytes()).hexdigest()
        (root / "SHA256SUMS").write_text("".join(f"{digest}  {name}\n" for name, digest in sorted(files.items())))
        subprocess.run(["git", "-C", str(root), "add", "--all"], check=True)
        subprocess.run(["git", "-C", str(root), "-c", "user.name=Fixture", "-c",
                        "user.email=fixture@example.invalid", "-c", "commit.gpgsign=false",
                        "commit", "-qm", "fixture"], check=True)
        head, tree = hosted.git(root, "rev-parse", "HEAD", "HEAD^{tree}").splitlines()
        return {"REFERENCE_COMMIT": head, "REFERENCE_TREE": tree, "REFERENCE_FILES": len(files)+1}

    def test_reference_inventory_both_platforms_and_tamper_rejection(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp) / "refs"
            root.mkdir()
            with patch.multiple(hosted, **self.fixture(root)):
                for platform in hosted.PLATFORMS:
                    game, info = hosted.verify_reference(root, platform)
                    self.assertEqual(platform, game.parent.name)
                    self.assertEqual(len(hosted.GAME_REFS)*2+1, info["verified_files"])
                extra = root / "extra.dll"
                extra.write_bytes(b"not tracked")
                with self.assertRaises(ValueError):
                    hosted.verify_reference(root, "linux-x64")
                extra.unlink()
                (root / "linux-x64/game" / hosted.GAME_REFS[0]).write_bytes(b"tampered")
                with self.assertRaises(ValueError):
                    hosted.verify_reference(root, "linux-x64")

    def test_reference_wrong_pin_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self.fixture(root)
            with self.assertRaisesRegex(ValueError, "commit mismatch"):
                hosted.verify_reference(root, "linux-x64")

    def test_diagnostic_receipt_is_bounded_and_omits_raw_log(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "Release-NestCore.log").write_text(
                "PRIVATE RAW TEXT\n"
                "x.cs(10,1): error CS0012: reference to Steamworks.NET.dll [/private/source.csproj]\n"
                "x.cs(11,1): error CS1029: PRIVATE RAW TEXT\n"
                "warning MSB3245: missing GalaxyCSharp.dll\n")
            report = hosted.diagnostics(root)
            serialized = json.dumps(report)
            self.assertNotIn("PRIVATE RAW TEXT", serialized)
            self.assertNotIn("/private/", serialized)
            self.assertIn("Steamworks.NET.dll", serialized)
            self.assertIn("CS0012", serialized)
            self.assertIn("GalaxyCSharp.dll", serialized)

    def test_linked_tests_own_copy_local_references(self):
        names = {"EggsInWild.Phase7.Tests", "EggsInWild.Tests", "LetMeHatch.Core.Tests",
                 "LetMeHatch.Tests", "RoosterControl.Descriptors.Tests", "RoosterControl.Tests"}
        actual = set()
        for project in (ROOT / "Tests").glob("*/*.csproj"):
            tree = ET.parse(project)
            if tree.findtext(".//MikeGameLinkedTest") == "true":
                actual.add(project.stem)
                self.assertEqual("true", tree.findtext(".//IsTestProject"))
                self.assertFalse(tree.findall(".//Reference"))
        self.assertEqual(names, actual)
        tree = ET.parse(ROOT / "Directory.Build.targets")
        group = next(g for g in tree.findall("ItemGroup") if "MikeGameLinkedTest" in g.get("Condition", ""))
        references = {r.get("Include"): r for r in group.findall("Reference") if r.get("Include")}
        for name in ("Stardew Valley", "StardewValley.GameData", "MonoGame.Framework", "xTile",
                     "StardewModdingAPI", "Lidgren.Network", "BmFont", "SMAPI.Toolkit",
                     "SMAPI.Toolkit.CoreInterfaces"):
            self.assertEqual("true", references[name].get("Private"))
            self.assertTrue(references[name].get("HintPath").endswith(name + ".dll"))
        self.assertNotIn("CopyGameRuntimeAssembliesForTests", (ROOT / "Directory.Build.targets").read_text())

    def test_failed_trx_and_aborted_host_diagnostics_disclose_no_raw_data(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            target = "EggsInWild.Tests"
            (root / (target + ".trx")).write_text(
                '<TestRun xmlns="urn:test"><ResultSummary outcome="Failed">'
                '<Counters executed="3" passed="2" failed="1"/></ResultSummary>'
                '<Results><UnitTestResult testName="EggsInWild.Tests.Example(arg: SECRET)" outcome="Failed">'
                '<Output><ErrorInfo><Message>System.IO.FileNotFoundException: Could not load file or assembly '
                "'Stardew Valley, Version=1.0.0.0'. /private/SECRET"
                '</Message></ErrorInfo></Output></UnitTestResult></Results></TestRun>')
            (root / (target + ".log")).write_text(
                "Testhost process exited with error: SECRET\nTest run aborted.\n"
                "System.IO.FileNotFoundException: Could not load file or assembly 'Lidgren.Network, Version=1.0.0.0'\n")
            (root / "build-receipt.json").write_text(json.dumps({
                "head": "head", "tree": "tree", "status": "PENDING_OR_FAILED",
                "builds": {}, "game_linked_tests": {},
                "failures": {target: {"phase": "linked-test", "code": "COMMAND_FAILED"}}}))
            report = hosted.summarize_build(root, "head", "tree")
            detail = report["failures"][target]["test_evidence"]
            self.assertEqual(1, detail["failure_count"])
            self.assertEqual(1, detail["counts"]["failed"])
            self.assertEqual(["Stardew Valley"], detail["failures"][0]["missing_assemblies"])
            self.assertEqual("EggsInWild.Tests.Example", detail["failures"][0]["test"])
            runtime = hosted.diagnostics(root)[target + ".log"]["runtime"]
            self.assertIn("test_run_aborted", runtime["markers"])
            self.assertEqual(["Lidgren.Network"], runtime["missing_assemblies"])
            self.assertNotIn("SECRET", json.dumps([report, runtime]))
            self.assertNotIn("/private/", json.dumps([report, runtime]))
            self.assertEqual({"state": "missing"}, hosted.failure_trx(root / "missing.trx"))

    def test_passing_receipt_requires_all_builds_and_linked_test(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            data = {"head":"head", "tree":"tree", "status":"BUILD_PACKAGE_AND_LINKED_TESTS_PASS",
                    "builds": {}, "game_linked_tests": {}}
            (root/"build-receipt.json").write_text(json.dumps(data))
            with self.assertRaisesRegex(ValueError, "Incomplete"):
                hosted.summarize_build(root, "head", "tree")

    def test_package_failure_evidence_is_preserved_and_never_passes(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            failure = {"phase": "package", "code": "EMBEDDED_TEXTURES",
                       "exception_type": "QualificationFailure", "details": {"changed": ["LMH.Integration/example.png"]}}
            data = {"head": "head", "tree": "tree", "status": "PENDING_OR_FAILED",
                    "builds": {}, "game_linked_tests": {}, "failures": {"Debug-LetMeHatch": failure},
                    "error": "arbitrary private raw exception"}
            (root/"build-receipt.json").write_text(json.dumps(data))
            report = hosted.summarize_build(root, "head", "tree")
            self.assertEqual("BUILD_NOT_PASSED", report["status"])
            self.assertEqual(failure, report["failures"]["Debug-LetMeHatch"])
            self.assertNotIn("arbitrary", json.dumps(report))

    def test_workflow_secret_scope_and_exact_upload(self):
        text = (ROOT/".github/workflows/b32-hosted-game-qualification.yml").read_text()
        trigger = text.split("permissions:", 1)[0].split("on:", 1)[1]
        self.assertNotIn("pull_request:", trigger)
        self.assertNotIn("pull_request_target:", trigger)
        self.assertIn("github.repository == 'Mikeyphw/Mike_SVMods'", text)
        self.assertIn(f"ref: {hosted.REFERENCE_COMMIT}", text)
        self.assertIn("ssh-strict: true", text)
        self.assertEqual(2, text.count("persist-credentials: false"))
        self.assertIn("path: ${{ runner.temp }}/b32-hosted-receipt.json", text)
        self.assertEqual(2, text.count("uses: actions/upload-artifact"))
        self.assertIn("path: ${{ runner.temp }}/b33-candidates/", text)
        self.assertIn("feature/b33-hosted-distribution-20261224", trigger)
        self.assertNotIn("uses: actions/cache", text)
        self.assertIn("matrix.platform", text)


if __name__ == "__main__":
    unittest.main()
