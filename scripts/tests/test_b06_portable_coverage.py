"""B06: check source links, lock graph and the additive hosted test matrix."""
import re
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "Tests/EggsInWild.AnimalNotes.Tests"
PROJECTS = {
    "LetMeHatch.Portable.Tests": {
        "Tests/LetMeHatch.Tests/BreedingPlanValidatorTests.cs",
        "Tests/LetMeHatch.Tests/CoopBreedingIndexTests.cs",
        "Tests/LetMeHatch.Tests/BreedingDumpDtosTests.cs",
        "Tests/LetMeHatch.Tests/CloneIdServiceTests.cs",
        "Tests/LetMeHatch.Tests/CloneObjectTexturePolicyTests.cs",
        "Tests/LetMeHatch.Portable.Tests/MaleCloneTexturePolicyTests.cs",
        "Tests/LetMeHatch.Portable.Tests/StardewUiLifecycleTests.cs",
        "Tests/LetMeHatch.Portable.Tests/TextureOwnershipTests.cs",
        "Tests/LetMeHatch.Portable.Tests/AssetRegistryTests.cs",
        "Tests/LetMeHatch.Portable.Tests/AssemblyInventoryTests.cs",
        "Tests/LetMeHatch.Portable.Tests/SafeRebuildTests.cs",
        "Tests/LetMeHatch.Portable.Tests/OptionalApiTests.cs",
        "Tests/LetMeHatch.Portable.Tests/NativeGmcmFallbackTests.cs",
        "Tests/LetMeHatch.Portable.Tests/GmcmWidgetSafetyTests.cs",
        "Tests/LetMeHatch.Portable.Tests/CloneSpriteParityTests.cs",
        "Tests/LetMeHatch.Portable.Tests/AssetDependencyTests.cs",
        "Tests/LetMeHatch.Portable.Tests/TranslationServiceTests.cs",
        "Tests/LetMeHatch.Portable.Tests/GameplayTextPolicyTests.cs",
        "Tests/LetMeHatch.Portable.Tests/StardewUiLifecycleDoubles.cs",
        "Tests/LetMeHatch.Tests/CloneIdUseCaseTests.cs",
        "Tests/LetMeHatch.Core.Tests/ClonePlanBuilderTests.cs",
        "Tests/NestCore.Tests/GmcmFieldIdsTests.cs",
        "Tests/NestCore.Tests/NextTickQueueTests.cs",
        "Tests/NestCore.Tests/GmcmActionGestureTests.cs",
    },
    "RoosterControl.Compat.Portable.Tests": {
        "Tests/RoosterControl.Compat.Portable.Tests/CompatPolicyTests.cs",
        "Tests/RoosterControl.Compat.Portable.Tests/ProviderSelectionPolicyTests.cs",
        "Tests/RoosterControl.Compat.Portable.Tests/ProviderPreviewTests.cs",
    },
    "EggsInWild.Portable.Tests": {
        "Tests/EggsInWild.Tests/TileSearchHistogramTests.cs",
        "Tests/EggsInWild.Portable.Tests/IncubatorRefreshTests.cs",
    },
}
MIN_EXECUTED = {"LetMeHatch.Portable.Tests": 210, "EggsInWild.Portable.Tests": 6, "RoosterControl.Compat.Portable.Tests": 31}


def packages(root):
    return {e.attrib["Include"]: e.attrib["Version"] for e in root.iter("PackageReference")}


class PortableCoverageContract(unittest.TestCase):
    def test_linked_original_tests_and_qualified_package_graph(self):
        baseline = ET.parse(BASE / (BASE.name + ".csproj")).getroot()
        lock = (BASE / "packages.lock.json").read_bytes()
        for name, tests in PROJECTS.items():
            with self.subTest(project=name):
                folder = ROOT / "Tests" / name
                project = ET.parse(folder / (name + ".csproj")).getroot()
                self.assertEqual(project.findtext(".//TargetFramework"), "net6.0")
                self.assertEqual(project.findtext(".//IsTestProject"), "true")
                self.assertEqual(project.findtext(".//EnableDefaultCompileItems"), "false")
                self.assertFalse(list(project.iter("ProjectReference")))
                self.assertFalse(list(project.iter("Reference")))
                self.assertEqual(packages(project), packages(baseline))
                self.assertEqual((folder / "packages.lock.json").read_bytes(), lock)
                linked_tests = set()
                cases = 0
                for item in project.iter("Compile"):
                    target = (folder / item.attrib["Include"]).resolve()
                    relative = target.relative_to(ROOT).as_posix()
                    self.assertTrue(target.is_file(), relative)
                    self.assertEqual(item.attrib["Link"], relative)
                    self.assertNotIn("*", relative)
                    source = target.read_text(encoding="utf-8-sig")
                    if relative not in {
                        "LetMeHatch/Infrastructure/Content/Loaders/CloneObjectSpriteSource.cs",
                        "Tests/LetMeHatch.Portable.Tests/CloneSpriteParityTests.cs",
                        "NestCore/Integrations/Gmcm/GmcmImageChoiceSession.cs",
                        "NestCore/Helpers/UI/UiDispatchSession.cs",
                        "NestCore/Integrations/StardewUI/Dsl/ScreenUiSlots.cs",
                        "NestCore/Integrations/StardewUI/Dsl/ScreenHudDrawable.cs",
                        "NestCore/Integrations/Gmcm/GmcmWidgetOptions.cs",
                        "NestCore/Integrations/Gmcm/GmcmParagraphText.cs",
                        "NestCore/Integrations/Gmcm/GmcmLiveParagraph.cs",
                        "NestCore/Integrations/Gmcm/NativeGmcmFallback.cs",
                        "NestCore/Helpers/I18TranslationHelper.cs",
                        "NestCore/Helpers/Logging/ILog.cs",
                        "Tests/LetMeHatch.Portable.Tests/TranslationServiceTests.cs",
                        "NestCore/Framework/GmcmApiBindings.cs",
                        "NestCore/Framework/GmcmCapabilities.cs",
                        "NestCore/Framework/GmcmOptionsBindings.cs",
                        "NestCore/Framework/GmcmOptionsCapabilities.cs",
                        "NestCore/Framework/IGMCMOptionsAPI.cs",
                        "NestCore/Framework/IGenericModConfigMenuApi.cs",
                        "NestCore/Framework/IGmcmGamepadActionApi.cs",
                        "NestCore/Integrations/Compatibility/OptionalApiDiscovery.cs",
                        "NestCore/Integrations/StardewUI/Framework/IViewEngine.cs",
                    } | {
                        f"NestCore/Integrations/StardewUI/Dsl/StardewUi{name}.cs"
                        for name in ("Host", "HudHost", "HudHandle", "HudBuilder", "MenuHost",
                                     "MenuHandle", "MenuBuilder", "Layout", "Cleanup")
                    }:
                        self.assertNotRegex(source, r"(?m)^\s*using\s+(?:static\s+)?(?:StardewValley|StardewModdingAPI|Microsoft\.Xna)\b")
                    if relative.startswith("Tests/"):
                        linked_tests.add(relative)
                        cases += len(re.findall(r"\[Fact\]|\[InlineData\(", source))
                self.assertEqual(linked_tests, tests)
                self.assertGreaterEqual(cases, MIN_EXECUTED[name])

    def test_matrix_preserves_baseline_and_checks_evidence(self):
        ci = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        for job in ("pure-tests", "animalnotes-locked", "source-contracts", "portable-expanded"):
            self.assertRegex(ci, r"(?m)^  " + job + r":$")
        expanded = ci.split("\n  portable-expanded:\n", 1)[1]
        self.assertIn("host: [ubuntu-24.04, windows-2022]", expanded)
        for name, count in MIN_EXECUTED.items():
            self.assertIn(f"name: {name}\n            min_executed: {count}", expanded)
        for value in ("--locked-mode --no-http-cache", "-c Release --no-restore",
                      "verify_dotnet_trx.py", "--min-executed $env:MIN_EXECUTED",
                      "permissions:\n      contents: read"):
            self.assertIn(value, expanded)
        self.assertNotIn("continue-on-error:", expanded)
        self.assertNotIn("--force-evaluate", expanded)


if __name__ == "__main__":
    unittest.main()
