"""Localization contracts for editor markup, display values and numeric drafts."""
import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MODS = ("LetMeHatch", "RoosterControl", "EggsInWild")
TOKEN = re.compile(r"\{\{(\w+)\}\}")

class EditorLocalizationTests(unittest.TestCase):
    def locales(self, mod):
        return [json.loads((ROOT / mod / "i18n" / f"{locale}.json").read_text(encoding="utf-8"))
                for locale in ("default", "pt-br")]

    def test_all_shipped_views_have_no_hardcoded_visible_labels(self):
        count = 0
        for mod in MODS:
            default, portuguese = self.locales(mod)
            for path in (ROOT / mod / "assets/views").rglob("*.sml"):
                count += 1
                markup = path.read_text()
                for value in re.findall(r'\b(?:text|label-text|placeholder-text|tooltip|title)="([^"]*)"', markup):
                    self.assertFalse(re.search(r"[A-Za-z]", value), (path, value))
                for key in re.findall(r"\{#([^}]+)\}", markup):
                    self.assertTrue(default.get(key), (path, key))
                    self.assertTrue(portuguese.get(key), (path, key))
        self.assertEqual(10, count)

    def test_dynamic_calls_have_exact_default_fallback_and_named_token_parity(self):
        for mod in MODS:
            default, portuguese = self.locales(mod)
            for path in (ROOT / mod).rglob("*.cs"):
                for key, quoted in re.findall(r'UiText\("([^"]+)",\s*("(?:\\.|[^"\\])*")', path.read_text()):
                    self.assertEqual(json.loads(quoted), default.get(key), (path, key))
                    self.assertTrue(portuguese.get(key), (path, key))
                    self.assertEqual(set(TOKEN.findall(default[key])), set(TOKEN.findall(portuguese[key])), key)

    def test_dropdown_labels_do_not_replace_options(self):
        expected = {
            "LetMeHatch": ["PackFormat", "AnimalFormat", "TintModeFormat"],
            "RoosterControl": ["ProduceModeFormat", "DeluxeModeFormat", "ChoiceFormat", "UpdateRateFormat",
                               "HarvestTypeFormat", "RoosterTypeFormat", "RequiredBuildingFormat"],
            "EggsInWild": ["MagicFilterFormat", "SizeFilterFormat"],
        }
        for mod, formatters in expected.items():
            views = "\n".join(p.read_text() for p in (ROOT / mod / "assets/views").rglob("*.sml"))
            source = "\n".join(p.read_text() for p in (ROOT / mod).rglob("*.cs"))
            for formatter in formatters:
                self.assertIn("option-format={" + formatter + "}", views)
                self.assertIn("Func<string, string> " + formatter, source)
        rooster = (ROOT / "RoosterControl/Integrations/StardewUi/Produce/RoosterProduceEditorService.cs").read_text()
        self.assertIn('return "Animal Product";', rooster)
        self.assertIn('return "Random Group";', rooster)
        wild = (ROOT / "EggsInWild/Infrastructure/Integrations/StardewUi/WildAnimals/WildAnimalsEditorService.cs").read_text()
        self.assertIn('return "Vanilla";', wild)

    def test_locale_watch_is_screen_bound_and_menu_owned(self):
        watch = (ROOT / "NestCore/Helpers/Localization/EditorLocaleWatch.cs").read_text()
        self.assertIn("Context.ScreenId != _screen", watch)
        self.assertIn("_events.UpdateTicking += OnTick", watch)
        self.assertIn("_events.UpdateTicking -= OnTick", watch)
        for path in ("EggsInWild/ModEntry.StardewUi.cs", "RoosterControl/Application/RoosterCoordinator.StardewUi.cs"):
            source = (ROOT / path).read_text()
            self.assertIn("menu.OwnResources", source)
            self.assertIn("hub.RefreshEditorLocale", source)
        for mod in MODS:
            for path in (ROOT / mod).rglob("*ViewModel.cs"):
                for body in re.findall(r"internal void RefreshEditorLocale\(\)\s*\{([^}]*)\}", path.read_text()):
                    self.assertNotRegex(body, r"\b(?:Reload|Save|Discard)\(")

    def test_numeric_editors_share_validation_and_persistence_parser(self):
        for mod in ("LetMeHatch", "RoosterControl"):
            for path in (ROOT / mod).rglob("*EditorViewModel.cs"):
                source = path.read_text()
                self.assertNotRegex(source, r"\bfloat\.(?:TryParse|Parse)\(")
        common = (ROOT / "NestCore/Helpers/Localization/EditorLocalization.cs").read_text()
        self.assertIn("CultureInfo.InvariantCulture", common)
        self.assertIn("float.IsFinite(value)", common)
        self.assertIn("text.Contains(',') && text.Contains('.')", common)
