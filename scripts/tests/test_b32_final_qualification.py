"""B32 source inventory and negative packaging/receipt fixtures; no game claims."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
import zipfile
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import qualify_game_build as game_build
from qualify_game_build import inventory, check_metadata, package, sha, MODS, CONFIGS, QualificationFailure, failure_record
from ui_smoke_matrix import plan, audit
from collect_final_hosted import WORKFLOWS, select_runs, select_artifacts


class BuildContractTests(unittest.TestCase):
    def test_exact_ship_and_embed_inventory(self):
        for mod in MODS:
            for config in CONFIGS:
                data = inventory(ROOT, mod, config)
                self.assertIn("manifest.json", data["shipped"])
                self.assertIn("i18n/default.json", data["shipped"])
                self.assertIn("i18n/pt-br.json", data["shipped"])
                if mod != "NestCore":
                    self.assertTrue(any(k.endswith(".sml") for k in data["shipped"]))
                if config == "Dev":
                    self.assertEqual({}, data["embedded"])
                    self.assertEqual({}, data["resources"])
                elif mod != "NestCore":
                    self.assertTrue(data["embedded"])
                    self.assertFalse(set(data["embedded"]) & set(data["shipped"]))
        lmh = inventory(ROOT, "LetMeHatch", "Release")
        self.assertEqual(24, len(lmh["resources"]))
        self.assertIn("data/Integrations/Vanilla Game/i18n/pt-br.json", lmh["embedded"])

    def test_private_package_uses_verified_output_not_source_or_copy_local_dependencies(self):
        # Synthetic metadata/output for verifying the ZIP policy only; never a real compiler receipt.
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            output = folder / "bin"
            output.mkdir()
            expected = inventory(ROOT, "NestCore", "Release")
            for name in expected["shipped"]:
                target = output / name
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes((ROOT / "NestCore" / name).read_bytes())
            dll = output / "NestCore.dll"
            dll.write_bytes(b"synthetic test fixture")
            (output / "StardewModdingAPI.dll").write_bytes(b"must not ship")
            meta = {"Name": "NestCore", "Sha256": sha(dll), "EmbeddedText": {},
                    "Resources": {}, "Types": [], "Methods": []}
            archive = folder / "candidate.zip"
            package(ROOT, "NestCore", "Release", output, archive, meta)
            with zipfile.ZipFile(archive) as z:
                self.assertNotIn("NestCore/StardewModdingAPI.dll", z.namelist())
                self.assertIn("NestCore/i18n/pt-br.json", z.namelist())
            (output / "i18n/pt-br.json").write_text("changed")
            with self.assertRaises(ValueError):
                package(ROOT, "NestCore", "Release", output, folder / "bad.zip", meta)

    def test_metadata_rejects_missing_embed_and_release_dev_symbol(self):
        with tempfile.TemporaryDirectory() as tmp:
            dll = Path(tmp) / "fixture.dll"
            dll.write_bytes(b"fixture")
            expected = inventory(ROOT, "LetMeHatch", "Release")
            meta = {"Name": "LetMeHatch", "Sha256": sha(dll), "EmbeddedText": {},
                    "Resources": expected["resources"], "Types": [], "Methods": []}
            with self.assertRaises(ValueError):
                check_metadata(meta, dll, "LetMeHatch", "Release", expected)
            meta["EmbeddedText"] = expected["embedded"]
            meta["Methods"] = ["LetMeHatch.Infrastructure.Commands.LmhConsoleCommands::HandleDebug"]
            with self.assertRaises(ValueError):
                check_metadata(meta, dll, "LetMeHatch", "Release", expected)
            meta["Methods"] = []
            check_metadata(meta, dll, "LetMeHatch", "Release", expected)

    def test_windows_resource_paths_match_runtime_canonical_identity(self):
        with tempfile.TemporaryDirectory() as tmp:
            dll = Path(tmp) / "fixture.dll"
            dll.write_bytes(b"fixture")
            expected = inventory(ROOT, "LetMeHatch", "Release")
            windows = {name.replace("/", "\\"): value for name, value in expected["resources"].items()}
            meta = {"Name": "LetMeHatch", "Sha256": sha(dll), "EmbeddedText": expected["embedded"],
                    "Resources": windows, "Types": [], "Methods": []}
            check_metadata(meta, dll, "LetMeHatch", "Release", expected)
            # Canonical aliases must not mask duplicate/missing/wrong bytes.
            name = next(iter(expected["resources"]))
            meta["Resources"][name] = expected["resources"][name]
            with self.assertRaises(QualificationFailure) as caught:
                check_metadata(meta, dll, "LetMeHatch", "Release", expected)
            self.assertEqual("RESOURCE_CANONICAL_COLLISION", caught.exception.code)
            del meta["Resources"][name]
            meta["Resources"][name.replace("/", "\\")] = "0" * 64
            with self.assertRaises(QualificationFailure) as caught:
                check_metadata(meta, dll, "LetMeHatch", "Release", expected)
            record = failure_record("package", caught.exception)
            self.assertEqual("EMBEDDED_TEXTURES", record["code"])
            self.assertEqual([name], record["details"]["changed"])

    def test_fertilized_formatter_is_in_compiled_partial(self):
        active = (ROOT / "RoosterControl/Application/RoosterCoordinator.Assets.cs").read_text()
        obsolete = (ROOT / "RoosterControl/Application/RoosterCoordinator.FertilizedEggs.cs").read_text()
        project = (ROOT / "RoosterControl/RoosterControl.csproj").read_text()
        self.assertIn('Compile Remove="Application/RoosterCoordinator.FertilizedEggs.cs"', project)
        self.assertIn("formatFertilizedName: ctx.FormatFertilizedName", active)
        self.assertIn("private string FormatFertilizedName(ObjectData baseEgg)", active)
        self.assertIn("GameDisplayNames.Object(baseEgg", active)
        self.assertNotIn("private string FormatFertilizedName", obsolete)

    def test_failed_target_does_not_hide_remaining_builds_and_linked_tests(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "evidence"
            game = Path(tmp) / "game"
            def git_fixture(root, *args):
                if args[0] == "status":
                    return ""
                return "tree" if args[-1].endswith("tree}") else "head"
            def git_worktree(command, **kwargs):
                if "add" in command:
                    source = Path(command[-2])
                    project = source / "Tests/Linked/Linked.csproj"
                    project.parent.mkdir(parents=True)
                    project.write_text("<Project/>")
                return None
            def log_fixture(command, cwd, log):
                log.write_text("fixture")
                if log.name == "Debug-NestCore.log":
                    raise QualificationFailure("COMMAND_FAILED", "fixture compiler failure", exit_code=1)
                if log.name == "Linked.log":
                    (folder / "Linked.trx").write_text("fixture")
            preflight = {"blockers": [], "references": {}}
            with patch.object(game_build, "git", side_effect=git_fixture), \
                 patch.object(game_build, "preflight", return_value=preflight), \
                 patch.object(game_build.shutil, "which", return_value="dotnet"), \
                 patch.object(game_build.subprocess, "run", side_effect=git_worktree), \
                 patch.object(game_build.subprocess, "check_output", return_value=b"{}"), \
                 patch.object(game_build, "verify_assets"), \
                 patch.object(game_build, "run_logged", side_effect=log_fixture), \
                 patch.object(game_build, "package", return_value={"sha256": "a" * 64}), \
                 patch.object(game_build, "inspect_trx", return_value={"passed": 1}):
                with self.assertRaises(QualificationFailure) as caught:
                    game_build.build(game, folder)
            self.assertEqual("TARGET_FAILURES", caught.exception.code)
            report = json.loads((folder / "build-receipt.json").read_text())
            self.assertEqual("PENDING_OR_FAILED", report["status"])
            self.assertEqual(11, len(report["builds"]))
            self.assertEqual({"Linked"}, set(report["game_linked_tests"]))
            self.assertEqual("compile", report["failures"]["Debug-NestCore"]["phase"])

    def test_combined_runtime_matrix_covers_isolated_mods_and_package_identity(self):
        data = plan("head", "tree", combined=True)
        self.assertEqual(112, len(data["rows"]))
        rows = {row["profile"]: row for row in data["rows"]}
        self.assertEqual(["NestCore", "LetMeHatch"], rows["letmehatch-only"]["mods"])
        self.assertIn("clone-object-pixel-and-tint-parity", rows["all-current"]["checks"])
        self.assertNotIn("fern-incubator-refresh", rows["letmehatch-only"]["checks"])
        with tempfile.TemporaryDirectory() as temp:
            folder = Path(temp)
            self.assertEqual(112, audit(data, "head", "tree", folder, True)["NOT_RUN"])
            with self.assertRaises(ValueError):
                audit(data, "head", "tree", folder)
            data.update(game="v", smapi="v", sdk="v", host="v")
            row = data["rows"][0]
            row["status"] = "PASS"
            with self.assertRaisesRegex(ValueError, "build archives"):
                audit(data, "head", "tree", folder, True)

    def test_hosted_receipts_reject_stale_success_and_wrong_attempt(self):
        runs = [{"head_sha": "head", "event": "pull_request", "path": ".github/workflows/" + name,
                 "id": i + 10, "run_attempt": 2, "status": "completed", "conclusion": "success"}
                for i, name in enumerate(WORKFLOWS)]
        selected = select_runs(runs, "head")
        self.assertEqual(set(WORKFLOWS), set(selected))
        with self.assertRaises(ValueError):
            select_runs(runs, "different")
        workflow = "ci.yml"
        run = selected[workflow]
        with self.assertRaises(ValueError):
            select_artifacts(run, workflow, [{"name": f"{prefix}-{run['id']}-1", "expired": False}
                                             for prefix in WORKFLOWS[workflow]])
        current = [{"name": f"{prefix}-{run['id']}-2", "expired": False} for prefix in WORKFLOWS[workflow]]
        self.assertEqual(len(WORKFLOWS[workflow]), len(select_artifacts(run, workflow, current)))
        runs.append({**run, "id": 100, "status": "in_progress", "conclusion": None})
        with self.assertRaises(ValueError):
            select_runs(runs, "head")

    def test_dev_and_release_copy_rules_are_explicit(self):
        for mod in MODS:
            source = (ROOT / mod / f"{mod}.csproj").read_text()
            self.assertIn('CopyToOutputDirectory="PreserveNewest"', source)
            self.assertIn("manifest.json", source)
        self.assertIn('$(IntermediateOutputPath)Generated/', (ROOT / "Directory.Build.targets").read_text())
