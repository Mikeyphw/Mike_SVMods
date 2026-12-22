"""B02 regression fixtures for source ownership (stdlib, no game SDK)."""
import contextlib
import io
import pathlib
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
import verify_r2 as r2


class PlacementTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = pathlib.Path(self.tmp.name)
        self.base = r2.LMH / "ItemManager.cs"
        self.eggs = r2.LMH / "ItemManager.Eggs.cs"
        self.items = r2.LMH / "ItemManager.Items.cs"

    def put(self, rel, code):
        p = self.root / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(code, encoding="utf-8")

    def partial(self, rel, code, ns="LetMeHatch.Cloning", cls="ItemManager"):
        self.put(rel, f"namespace {ns};\npublic partial class {cls}\n{{\n{code}\n}}\n")

    @staticmethod
    def methods(names):
        return "\n".join(f"    public void {name}() {{ }}" for name in names.split())

    def good_lmh(self):
        self.partial(self.base, "    public ItemManager() {}")
        self.partial(self.eggs, self.methods(r2.EGGS))
        self.partial(self.items, self.methods(r2.ITEMS))

    def test_complete_letmehatch_passes_both_phases_without_region_markers(self):
        self.good_lmh()
        r2.verify(self.root, "LMH-R2-1")
        r2.verify(self.root, "LMH-R2-2")

    def test_empty_region_shell_rejected(self):
        self.good_lmh()
        self.partial(self.base, self.methods(r2.EGGS))
        self.partial(self.eggs, "#region Eggs\n#endregion")
        with self.assertRaisesRegex(r2.VerificationError, "SetFertilizedEggs"):
            r2.verify(self.root, "LMH-R2-1")

    def test_missing_member_rejected_even_with_many_correct_methods(self):
        self.good_lmh()
        self.partial(self.eggs, self.methods(" ".join(r2.EGGS.split()[1:])))
        with self.assertRaisesRegex(r2.VerificationError, "SetFertilizedEggs"):
            r2.verify(self.root, "LMH-R2-1")

    def test_duplicate_in_base_or_other_partial_rejected(self):
        for path in (self.base, r2.LMH / "ItemManager.Other.cs"):
            with self.subTest(path=path):
                self.good_lmh()
                self.partial(path, "public void SetFertilizedEggs() {}")
                with self.assertRaisesRegex(r2.VerificationError, "SetFertilizedEggs"):
                    r2.verify(self.root, "LMH-R2-1")
                if path != self.base:
                    (self.root/path).unlink()

    def test_prototype_alone_or_duplicate_declaration_rejected(self):
        self.good_lmh()
        self.partial(self.base, "public partial void SetFertilizedEggs();")
        with self.assertRaisesRegex(r2.VerificationError, "declaration only"):
            r2.verify(self.root, "LMH-R2-1")
        self.good_lmh()
        self.partial(self.eggs, self.methods(" ".join(r2.EGGS.split()[1:])) +
                     "\npublic partial void SetFertilizedEggs();")
        with self.assertRaisesRegex(r2.VerificationError, "declaration only"):
            r2.verify(self.root, "LMH-R2-1")

    def test_wrong_class_namespace_or_missing_file_rejected(self):
        self.good_lmh()
        for ns, cls in (("Wrong.Namespace", "ItemManager"), ("LetMeHatch.Cloning", "WrongClass")):
            self.partial(self.eggs, self.methods(r2.EGGS), ns, cls)
            with self.assertRaisesRegex(r2.VerificationError, "expected LetMeHatch.Cloning.ItemManager"):
                r2.verify(self.root, "LMH-R2-1")
        (self.root / self.eggs).unlink()
        with self.assertRaisesRegex(r2.VerificationError, "missing source file"):
            r2.verify(self.root, "LMH-R2-1")

    def test_comment_string_nested_class_invocation_and_dead_code_not_evidence(self):
        self.good_lmh()
        rest = self.methods(" ".join(r2.EGGS.split()[1:]))
        for fake in (
            "// public void SetFertilizedEggs() {}",
            "/* public void SetFertilizedEggs() {} */",
            'private string text = @"public void SetFertilizedEggs() {}";',
            'private string text = """public void SetFertilizedEggs() {}""";',
            "private class Nested {\npublic void SetFertilizedEggs() {}\n}",
            "private void Caller() {\nSetFertilizedEggs();\n}",
            "#if false\npublic void SetFertilizedEggs() {}\n#endif",
        ):
            with self.subTest(fake=fake):
                self.partial(self.eggs, rest + "\n" + fake)
                with self.assertRaisesRegex(r2.VerificationError, "SetFertilizedEggs"):
                    r2.verify(self.root, "LMH-R2-1")

    def test_tuple_multiline_expression_bodies_and_interpolation(self):
        self.good_lmh()
        rest = self.methods(" ".join(r2.EGGS.split()[1:]))
        self.partial(self.eggs, rest + '\nprivate static (string first, int second)\n'
                     'SetFertilizedEggs(\nint count\n) => ($"{count.ToString("D")}", count);')
        r2.verify(self.root, "LMH-R2-1")

    def test_rooster_dev_declaration_is_preserved(self):
        self.put(r2.RC / "RoosterControl.cs",
                 "namespace RoosterControl.Helpers;\npublic sealed partial class RoosterHelper {}")
        self.put(r2.RC / "RoosterHelper.Debug.cs",
                 "namespace RoosterControl.Helpers;\npublic sealed partial class RoosterHelper {\n"
                 "#if RCTRL_DEV\n" + self.methods(r2.ROOSTER) + "\n#endif\n}")
        r2.verify(self.root, "RC-R2-2")

    def test_animal_wrong_partial_rejected_then_correct_passes(self):
        ns = "namespace EggsInWild.Application.AnimalNotes;\npublic sealed partial class AnimalNotesOrchestrator {\n"
        self.put(r2.AN / "AnimalNotesOrchestrator.cs", ns + "}")
        for suffix, names in r2.ANIMAL.items():
            self.put(r2.AN / f"AnimalNotesOrchestrator.{suffix}.cs", ns + self.methods(names) + "\n}")
        r2.verify(self.root, "EIW-R2-4")
        self.put(r2.AN / "AnimalNotesOrchestrator.Api.cs", ns + self.methods(r2.ANIMAL["Reconcile"]) + "\n}")
        with self.assertRaisesRegex(r2.VerificationError, "DumpState"):
            r2.verify(self.root, "EIW-R2-4")

    def test_type_split_exact_file_not_aggregate_count(self):
        ns = "namespace EggsInWild.Infrastructure.Config;\n"
        self.put(r2.CFG / "DebugKnobs.cs", ns + "internal static class DebugKnobs {}")
        for n in r2.CONFIG:
            self.put(r2.CFG / "DebugKnobs" / f"{n}.cs", ns + f"public class {n} {{}}")
        r2.verify(self.root, "EIW-R2-1")
        self.put(r2.CFG / "DebugKnobs" / f"{r2.CONFIG[0]}.cs", ns + f"public class {r2.CONFIG[1]} {{}}")
        with self.assertRaisesRegex(r2.VerificationError, r2.CONFIG[0]):
            r2.verify(self.root, "EIW-R2-1")

    def test_all_reports_failures_without_invoking_build(self):
        with patch.object(r2.subprocess, "run") as build, contextlib.redirect_stdout(io.StringIO()), \
             contextlib.redirect_stderr(io.StringIO()):
            self.assertEqual(r2.main([str(self.root), "--build"]), 1)
            build.assert_not_called()


class ExistingCompletedPhases(unittest.TestCase):
    def test_real_completed_source_placement(self):
        # CI must not gate on incomplete phases; these seven are already
        # structurally complete. Future refactoring can extend this list.
        for phase in ("EIW-R2-1", "EIW-R2-2", "EIW-R2-3", "EIW-R2-4",
                      "LMH-R2-1", "LMH-R2-2", "RC-R2-1"):
            with self.subTest(phase=phase):
                r2.verify(ROOT, phase)


if __name__ == "__main__":
    unittest.main()
