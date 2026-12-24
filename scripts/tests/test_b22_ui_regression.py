"""Integrated UI source admission and synthetic negative verifier fixtures."""
import hashlib
import json
from pathlib import Path
import re
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from verify_ui_regression import source_cases, verify_named, TrxError
from ui_smoke_matrix import audit, plan
from verify_portable_coverage import UI_ANCHORS, require_ui_coverage, CoverageError

# StarML uses non-XML bindings such as text={<>Draft} and click=|Save()|.
TAG = re.compile(r'<!--.*?-->|<(/?)([A-Za-z][\w-]*)((?:"[^"]*"|\{[^}]*\}|\|[^|]*\||[^>"{|])*)>', re.S)
ATTR = re.compile(r'\s+([\w*:-]+)\s*=\s*("[^"]*"|\{[^}]*\}|\|[^|]*\|)')


def validate_markup(markup, locales):
    stack = []
    offset = 0
    roots = 0
    for match in TAG.finditer(markup):
        if markup[offset:match.start()].strip():
            raise ValueError("Unexpected text or invalid StarML tag")
        offset = match.end()
        closing, tag, attrs = match.groups()
        if tag is None:  # comment
            continue
        attrs = attrs.rstrip()
        if closing:
            if attrs or not stack or stack.pop() != tag:
                raise ValueError("Unbalanced StarML tag")
            continue
        if not stack:
            roots += 1
        self_closing = attrs.endswith("/")
        if self_closing:
            attrs = attrs[:-1]
        seen = set()
        end = 0
        for attr in ATTR.finditer(attrs):
            if attrs[end:attr.start()].strip():
                raise ValueError("Malformed StarML attribute")
            key, value = attr.groups()
            if key in seen:
                raise ValueError("Duplicate StarML attribute")
            seen.add(key)
            end = attr.end()
            if key == "click" and (not value.startswith("|") or not value[1:-1].strip()):
                raise ValueError("Missing click binding")
            if value.startswith("{#"):
                translation = value[2:-1]
                if not all(locale.get(translation) for locale in locales):
                    raise ValueError(f"Missing translation: {translation}")
        if attrs[end:].strip():
            raise ValueError("Malformed StarML attribute")
        if not self_closing:
            stack.append(tag)
    if markup[offset:].strip() or stack or roots != 1:
        raise ValueError("Incomplete StarML document")


class UiRegressionTests(unittest.TestCase):
    def test_named_source_linked_roster(self):
        self.assertEqual(80, len(source_cases(ROOT, "LetMeHatch.Portable.Tests")))
        self.assertEqual(14, len(source_cases(ROOT, "RoosterControl.Compat.Portable.Tests")))
        workflow = (ROOT / ".github/workflows/ci.yml").read_text()
        self.assertIn("verify_ui_regression.py --project", workflow)
        self.assertIn("/b22.json", workflow)
        self.assertNotIn("continue-on-error:", workflow)

    def test_measured_ui_coverage_requires_each_anchor(self):
        for suite, anchors in UI_ANCHORS.items():
            coverage = {"files": {anchor: {"covered": 1} for anchor in anchors}}
            require_ui_coverage(coverage, suite)
            coverage["files"][anchors[0]]["covered"] = 0
            with self.assertRaises(CoverageError):
                require_ui_coverage(coverage, suite)

    def test_stable_launcher_roster(self):
        expected = {
            "EggsInWild/Infrastructure/Integrations/Gmcm/EiwGmcmMenu.cs":
                ["animalProgression.openEditor", "wildAnimals.openEditor", "animalProgression.openEditor"],
            "LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs":
                ["breeding.openStardewUi", "colors.openStardewUi", "breeding.openStardewUi", "advanced.itemMappings.openStardewUi"],
            "RoosterControl/Integrations/Gmcm/Pages/RoosterRootPage.cs":
                ["compat.openStardewUi", "whiteProduce.openStardewUi"],
        }
        for path, ids in expected.items():
            text = (ROOT / path).read_text()
            self.assertEqual(ids, re.findall(r'\.Action\(\s*(?:optionId:\s*)?"([^"]+)"', text))
            self.assertEqual(len(ids), text.count("GmcmEditorLaunchPolicy.CanLaunchStandalone()"))
        builder = (ROOT / "NestCore/Integrations/Gmcm/GmcmPageBuilder.cs").read_text()
        self.assertIn("GmcmFieldIds.Build(_fieldIdPrefix, _pageId, elementId)", builder)

    def test_starml_all_shipped_views(self):
        count = 0
        for mod in ("EggsInWild", "LetMeHatch", "RoosterControl"):
            locales = [json.loads((ROOT / mod / "i18n" / f"{locale}.json").read_text(encoding="utf-8"))
                       for locale in ("default", "pt-br")]
            for path in (ROOT / mod / "assets/views").rglob("*.sml"):
                with self.subTest(path=path):
                    validate_markup(path.read_text(encoding="utf-8"), locales)
                count += 1
        self.assertEqual(10, count)

    def test_starml_bad_structure_attributes_and_translation_rejected(self):
        for markup in ('<lane><button /></frame>', '<button text="a" text="b" />',
                       '<button click=|| />', '<label text={#missing} />', '<lane><label /></lane><lane />'):
            with self.subTest(markup=markup), self.assertRaises(ValueError):
                validate_markup(markup, [{}, {}])

    def test_named_trx_refuses_replacement_duplicate_and_failed_case(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "fixture.trx"
            def write(methods, outcome="Passed"):
                root = ET.Element("TestRun")
                summary = ET.SubElement(root, "ResultSummary", outcome="Completed")
                ET.SubElement(summary, "Counters", total=str(len(methods)), executed=str(len(methods)),
                              passed=str(len(methods)), failed="0", error="0", timeout="0",
                              aborted="0", inconclusive="0", notExecuted="0")
                defs = ET.SubElement(root, "TestDefinitions")
                results = ET.SubElement(root, "Results")
                for i, method in enumerate(methods):
                    unit = ET.SubElement(defs, "UnitTest", id=str(i))
                    ET.SubElement(unit, "TestMethod", className="Editor", name=method)
                    ET.SubElement(results, "UnitTestResult", testId=str(i), executionId=str(i),
                                  testName="Editor." + method, outcome=outcome)
                ET.ElementTree(root).write(path)
            wanted = {("Editor", "Open"), ("Editor", "Close")}
            write(["Open", "Close"])
            self.assertEqual(2, len(verify_named(path, wanted)["named_passed"]))
            for methods, outcome in ((["Open", "Other"], "Passed"), (["Open", "Open"], "Passed"),
                                     (["Open", "Close"], "Failed")):
                write(methods, outcome)
                with self.assertRaises(TrxError):
                    verify_named(path, wanted)

    def test_manual_matrix_never_promotes_unexecuted_or_unbound_rows(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            data = plan("head", "tree")
            self.assertEqual(80, len(data["rows"]))
            self.assertEqual(80, audit(data, "head", "tree", folder)["NOT_RUN"])
            with self.assertRaises(ValueError):
                audit(data, "other", "tree", folder)
            data.update(game="version", smapi="version", sdk="version", host="host")
            row = data["rows"][0]
            row.update(status="PASS", observations={key: {"status": "PASS", "observed": "fixture"}
                                                   for key in row["checks"]})
            with self.assertRaises(ValueError):
                audit(data, "head", "tree", folder)
            log = folder / "fixture.log"
            log.write_text("synthetic verifier fixture")
            row["evidence"] = [{"path": log.name, "sha256": hashlib.sha256(log.read_bytes()).hexdigest()}]
            self.assertEqual("PENDING_OR_FAILED", audit(data, "head", "tree", folder)["status"])
            data["rows"].append(row)
            with self.assertRaises(ValueError):
                audit(data, "head", "tree", folder)
