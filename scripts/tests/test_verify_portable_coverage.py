"""Source-only tests for the B07 evidence verifier and collector contract."""
import json
from pathlib import Path
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from verify_portable_coverage import (COLLECTOR, SUITES, CoverageError,
                                      inspect_coverage, map_filename, select_report, verify_suite)

ANCHOR = "LetMeHatch/Core/Cloning/CloneIdService.cs"
OTHER = "LetMeHatch/Core/Cloning/CloneIdParts.cs"


def report(classes):
    return '<coverage line-rate="1"><sources><source>C:/repo</source></sources><packages><package><classes>' + classes + '</classes></package></packages></coverage>'


def cls(filename, lines):
    rows = "".join(f'<line number="{n}" hits="{h}"/>' for n, h in lines)
    return f'<class filename="{filename}"><lines>{rows}</lines></class>'


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.path = Path(self.tmp.name) / "report.cobertura.xml"

    def inspect(self, body):
        self.path.write_text(body, encoding="utf-8")
        return inspect_coverage(self.path, {ANCHOR, OTHER}, ANCHOR)

    def test_dedup_and_exclude_test_lines(self):
        result = self.inspect(report(cls("C:/repo/" + ANCHOR, [(1, 1), (2, 0)])
            + cls(ANCHOR, [(1, 4), (2, 0)])
            + cls("Tests/LetMeHatch.Tests/CloneIdServiceTests.cs", [(1, 999)])))
        self.assertEqual((result["covered"], result["valid"], result["percent"]), (1, 2, 50.0))
        self.assertEqual(result["unreported_sources"], [OTHER])

    def test_relative_and_windows_source_roots(self):
        self.assertEqual(map_filename("CloneIdService.cs", [r"C:\repo\LetMeHatch\Core\Cloning"], {ANCHOR}), ANCHOR)
        self.assertIsNone(map_filename("CloneIdService.cs", [], {ANCHOR}))
        self.assertIsNone(map_filename("Tests/CloneIdService.cs", [], {ANCHOR}))

    def test_reject_test_only_and_zero_hits(self):
        for body in (cls("Tests/CloneIdServiceTests.cs", [(1, 1)]), cls(ANCHOR, [(1, 0)])):
            with self.subTest(body=body), self.assertRaises(CoverageError):
                self.inspect(report(body))

    def test_reject_bad_line_and_wrong_report(self):
        with self.assertRaises(CoverageError):
            self.inspect(report(cls(ANCHOR, [(0, 1)])))
        with self.assertRaises(CoverageError):
            self.inspect("<TestRun>" + " " * 32 + "</TestRun>")

    def test_identical_attachment_copies_are_one_report(self):
        root = Path(self.tmp.name)
        a = root / "a.cobertura.xml"
        b = root / "b.cobertura.xml"
        a.write_text(report(cls(ANCHOR, [(1, 1)])))
        b.write_bytes(a.read_bytes())
        self.assertEqual(select_report(root), a)

    def test_reject_conflicting_coverage_reports(self):
        repo = Path(self.tmp.name)
        suite = "LetMeHatch.Portable.Tests"
        folder = repo / "Tests" / suite
        folder.mkdir(parents=True)
        (folder / "packages.lock.json").write_text(json.dumps({"dependencies":{"net6.0":{"Microsoft.CodeCoverage":{"resolved":COLLECTOR,"contentHash":"hash"}}}}))
        results = repo / "results" / suite
        results.mkdir(parents=True)
        for i, f in enumerate(("a", "b"), 1):
            (results / (f + ".cobertura.xml")).write_text(report(cls(ANCHOR, [(1, i)])))
        with self.assertRaisesRegex(CoverageError, "Conflicting"):
            verify_suite(repo, results.parent, suite)


class WorkflowContract(unittest.TestCase):
    def test_existing_locks_supply_collector(self):
        for suite in SUITES:
            with self.subTest(suite=suite):
                lock = json.loads((ROOT / "Tests" / suite / "packages.lock.json").read_text())
                package = lock["dependencies"]["net6.0"]["Microsoft.CodeCoverage"]
                self.assertEqual(package["resolved"], COLLECTOR)
                self.assertTrue(package["contentHash"])

    def test_coverage_workflow_is_additive_and_locked(self):
        workflow = (ROOT / ".github/workflows/portable-code-coverage.yml").read_text()
        self.assertIn("host: [ubuntu-24.04, windows-2022]", workflow)
        for suite in SUITES:
            self.assertIn("'" + suite + "'", workflow)
        for marker in ("--locked-mode --no-http-cache", "--no-restore",
                       "Code Coverage;Format=Cobertura", "verify_portable_coverage.py",
                       "coverage-summary.json", "contents: read"):
            self.assertIn(marker, workflow)
        self.assertNotIn("continue-on-error", workflow)
        self.assertNotIn("--force-evaluate", workflow)
        settings = ET.parse(ROOT / ".github/coverage/portable.runsettings")
        self.assertEqual(settings.findtext(".//EnableStaticNativeInstrumentation"), "False")
        self.assertEqual(settings.findtext(".//EnableDynamicNativeInstrumentation"), "False")


if __name__ == "__main__":
    unittest.main()
