"""Brazilian Portuguese catalog parity and identity-sensitive display contracts."""
import collections
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
CATALOGS = (
    "NestCore/i18n",
    "LetMeHatch/i18n",
    "LetMeHatch/data/Integrations/Vanilla Game/i18n",
    "RoosterControl/i18n",
    "EggsInWild/i18n",
)
# True cognates, formatting-only templates, proper names and technical fields.
# A new English-equivalent value is a regression unless explicitly reviewed here.
EQUAL_KEYS = {
    "NestCore/i18n": set(),
    "LetMeHatch/data/Integrations/Vanilla Game/i18n": set(),
    "LetMeHatch/i18n": {
        "config.itemMappings.itemType.normal.name",
        "config.paragraph.breeding_openStardewUi_status.text",
        "config.paragraph.colors_openStardewUi_status.text",
        "config.paragraph.advanced_itemMappings_openStardewUi_status.text",
        "config.palette.pastel.name", "gameplay.clone.name",
        "gameplay.fallback.animal", "gameplay.fallback.item", "ui.label.normal",
        "ui.label.animal", "ui.message.chance",
    },
    "RoosterControl/i18n": {
        "config.females.dynamic.label", "config.general.hatchingMode.allowed.Original",
        "config.gmcm.slotNumber.format", "config.paragraph.compat_openStardewUi_status.text",
        "config.paragraph.females_openStardewUi_status.text", "config.value.Jade",
        "config.value.original", "ui.message.compat-egg-ok",
    },
    "EggsInWild/i18n": {
        "command.wegg.step.get", "config.section.debug.monsters.jsonMonsterDefinitions.label",
        "mod.name", "object.JunimoNote.displayName", "quest.NoteDelivery.detailsWithAnimal",
        "quest.NoteDelivery.hintWithAnimal", "quest.NoteDelivery.titleWithAnimal",
        "config.wildAnimals.index.group.af.name", "config.wildAnimals.index.group.gl.name",
        "config.wildAnimals.index.group.mr.name", "config.wildAnimals.index.group.sz.name",
        "gameplay.fallback.animal", "ui.message.base", "ui.choice.normal",
    },
}
TOKEN = re.compile(r"\{\{[^{}]+\}\}|(?<!\{)\{[^{}]+\}(?!\})")


def read_catalog(path):
    def unique(pairs):
        found = {}
        folded = set()
        for key, value in pairs:
            if key.casefold() in folded:
                raise ValueError(f"Duplicate locale key: {key}")
            folded.add(key.casefold())
            found[key] = value
        return found
    return json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=unique)


def pair(folder):
    return tuple(read_catalog(ROOT / folder / name) for name in ("default.json", "pt-br.json"))


class PortugueseCatalogTests(unittest.TestCase):
    def test_every_shipped_catalog_is_nonempty_and_matches_default_keys(self):
        self.assertEqual(set(CATALOGS), {
            str(path.parent.relative_to(ROOT)) for path in ROOT.glob("**/i18n/default.json")
        })
        for folder in CATALOGS:
            default, pt = pair(folder)
            self.assertEqual(default.keys(), pt.keys(), folder)
            for key, value in pt.items():
                self.assertIsInstance(value, str, (folder, key))
                self.assertTrue(value.strip(), (folder, key))

    def test_named_and_legacy_tokens_preserved_including_repeated_tokens(self):
        for folder in CATALOGS:
            default, pt = pair(folder)
            for key in default:
                self.assertEqual(collections.Counter(TOKEN.findall(default[key])),
                                 collections.Counter(TOKEN.findall(pt[key])), (folder, key))

    def test_only_reviewed_cognates_and_technical_literals_match_english(self):
        for folder in CATALOGS:
            default, pt = pair(folder)
            self.assertEqual(EQUAL_KEYS[folder],
                             {key for key in default if default[key] == pt[key]}, folder)

    def test_command_syntax_is_preserved(self):
        default, pt = pair("EggsInWild/i18n")
        for key, value in default.items():
            if not key.startswith("command."):
                continue
            if value.startswith("Usage:"):
                self.assertEqual(value.removeprefix("Usage:"), pt[key].removeprefix("Uso:"), key)
            self.assertEqual(re.findall(r"`([^`]+)`", value), re.findall(r"`([^`]+)`", pt[key]), key)
            self.assertEqual(re.findall(r"^\s+(we .+)$", value, re.M),
                             re.findall(r"^\s+(we .+)$", pt[key], re.M), key)

    def test_produce_and_egg_kind_dynamic_keys_cover_actual_source_values(self):
        default, pt = pair("RoosterControl/i18n")
        keys = {key.casefold() for key in pt}
        constants = (ROOT / "RoosterControl/Constants.cs").read_text()
        for cls in ("CustomItems", "AnimalProducts"):
            body = re.search(r"public static class " + cls + r"\s*\{([^}]+)\}", constants)[1]
            for value in re.findall(r'const string \w+ = "([^"]+)";', body):
                self.assertIn(("config.value." + value).casefold(), keys, value)
        kinds = (ROOT / "RoosterControl/Application/Compat/CompatCatalogModels.cs").read_text()
        body = re.search(r"public enum EggKind\s*\{([^}]+)\}", kinds)[1]
        for value in re.findall(r"\b\w+\b", body):
            self.assertIn("ui.egg-kind." + value, default)
            self.assertIn("ui.egg-kind." + value, pt)

    def test_formatters_are_display_only_and_not_used_in_saving(self):
        gmcm = (ROOT / "RoosterControl/Integrations/Gmcm/Pages/RoosterTypePages.cs").read_text()
        self.assertIn("setValue: v => entry.Choice = v,", gmcm)
        self.assertIn('formatValue: value => i18n.GetPlayerText($"config.value.{value}", value)', gmcm)
        vm = (ROOT / "RoosterControl/Integrations/StardewUi/Produce/RoosterProduceEditorViewModel.cs").read_text()
        self.assertIn("ChoiceFormat => value => UiProduceChoice(value,", vm)
        self.assertIn("DisplayLabel => UiProduceChoice(_draft.Choice,", vm)
        self.assertIn("_draft.Choice = next", vm)
        self.assertIn("var next = string.IsNullOrWhiteSpace(value) ? ItemIds.CustomItems.Custom : value.Trim()", vm)
        compat = (ROOT / "RoosterControl/Integrations/StardewUi/Compat/RoosterCompatEditorViewModel.cs").read_text()
        self.assertIn("DisplayName => UiEggKind(Kind.ToString())", compat)
        self.assertIn("_onSourceChanged(Kind, value)", compat)
