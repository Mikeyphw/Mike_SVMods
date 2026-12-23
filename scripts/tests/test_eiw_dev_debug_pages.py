"""Regression contract for the Dev-only GMCM source lost in phase 18C.

Checks compile inputs, config member paths, stable page/field IDs and wiring.
These source tests don't substitute for building or launching the game mod.
"""
import json
from pathlib import Path
import re
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
MOD = ROOT / "EggsInWild"
GMCM = MOD / "Infrastructure/Integrations/Gmcm"
DEBUG = GMCM / "Pages/Debug/DebugPages.cs"
PAGES = {"debug", "debug.desertTomb", "debug.spawning", "debug.weighting", "debug.monsters"}


class DebugPagesContract(unittest.TestCase):
    def setUp(self):
        self.source = DEBUG.read_text(encoding="utf-8")

    def test_dev_only_source_is_in_actual_project_and_wired(self):
        self.assertTrue(self.source.startswith("#if WEGG_DEV\n"))
        self.assertTrue(self.source.rstrip().endswith("#endif"))
        self.assertIn("namespace EggsInWild.Infrastructure.Integrations.Gmcm.Pages.Debug;", self.source)
        self.assertIn("internal static class DebugPages", self.source)
        project = ET.parse(MOD / "EggsInWild.csproj").getroot()
        self.assertIn("Infrastructure/**/*.cs", {e.get("Include") for e in project.iter("Compile")})
        groups = [g for g in project.findall("PropertyGroup") if g.find("DefineConstants") is not None]
        self.assertEqual([g.get("Condition") for g in groups if "WEGG_DEV" in g.findtext("DefineConstants")],
                         ["'$(Configuration)'=='Dev'"])
        menu = (GMCM / "EiwGmcmMenu.cs").read_text()
        self.assertIn("#if WEGG_DEV\nusing EggsInWild.Infrastructure.Integrations.Gmcm.Pages.Debug;\n#endif", menu)
        self.assertIn("DebugPages.Define(layout, i18n, _ctx.DevJsonTuning, _ctx.DevMonsterDefinitions, _ctx.MutateDevMonsterDefinitions, _ctx.NormalizeDevJsonKey);", menu)
        entry = (MOD / "ModEntry.Gmcm.cs").read_text()
        for name in ("DevJsonTuning", "DevMonsterDefinitions", "MutateDevMonsterDefinitions", "NormalizeDevJsonKey"):
            self.assertRegex(entry, rf"ctx\.{name}\s*=")

    def test_five_historical_pages_and_debug_hub_links(self):
        self.assertCountEqual(re.findall(r'layout\.Page\("([^"]+)"', self.source), PAGES)
        hub = self.source.split('layout.Page("debug", page =>', 1)[1]
        self.assertCountEqual(re.findall(r'page\.Link\("([^"]+)"', hub), PAGES - {"debug"})
        self.assertIn("devJsonTuning.BuildSpawnChanceModifiersPage(page);", self.source)
        self.assertIn("devJsonTuning.BuildSpawnParametersPage(page);", self.source)

    def test_bound_controls_resolve_to_current_typed_config_properties(self):
        config = MOD / "Infrastructure/Config"
        types = {}
        for f in [config / "ModConfig.cs", *sorted((config / "DebugKnobs").glob("*.cs"))]:
            source = f.read_text()
            name = re.search(r"class (\w+)", source)[1]
            types[name] = {prop: prop_type for prop_type, prop in
                           re.findall(r"public\s+([\w<>?]+)\s+(\w+)\s*\{\s*get;\s*set;", source)}
        bindings = re.findall(r"page\.(Int|Float|Bool)\(cfg\s*=>\s*cfg\.([\w.]+)", self.source)
        # 82 unique historical bindings, with force flags also on the hub.
        self.assertEqual(len(set(bindings)), 82)
        for control, expression in bindings:
            with self.subTest(expression=expression):
                current = "ModConfig"
                for prop in expression.split("."):
                    self.assertIn(current, types)
                    self.assertIn(prop, types[current])
                    current = types[current][prop]
                self.assertEqual(current, {"Int": "int", "Float": "float", "Bool": "bool"}[control])
        self.assertIn(("Int", "DebugKnobs.Monsters.Hurricane.SpinAnimIntervalMs"), bindings)
        self.assertIn(("Int", "DebugKnobs.Monsters.Hurricane.SuckLoopIntervalMs"), bindings)
        self.assertNotIn("Hurricane.SwirlSegmentMs", self.source)
        self.assertNotIn("Hurricane.ChargeMs", self.source)

    def test_monster_json_controls_keep_existing_field_ids_and_mutation_callback(self):
        expected_fields = {"difficultyAdd", "speedAdd", "maxHealthMultiplier", "maxHealthAdd",
                           "damageToFarmer", "resilienceAdd", "isBoss", "hostAuthoritative"}
        self.assertCountEqual(re.findall(r'fieldId: \$"json_monsters_\{fieldKey\}_(\w+)"', self.source), expected_fields)
        self.assertIn("var fieldKey = normalizeDevJsonKey(monsterKey);", self.source)
        self.assertIn("if (devMonsterDefinitions is null || mutateDevMonsterDefinitions is null || normalizeDevJsonKey is null)", self.source)
        self.assertIn("if (devJsonTuning is null)", self.source)
        self.assertIn("=> mutateDevMonsterDefinitions(() =>", self.source)
        self.assertEqual(self.source.count("setValue: v => EditDefinition("), len(expected_fields))
        self.assertNotIn("WriteJsonFile", self.source)
        self.assertIn("devMonsterDefinitions.TryGetValue(monsterKey, out var definition)", self.source)

    def test_debug_pages_and_spawn_editor_static_keys_exist(self):
        locale = json.loads((MOD / "i18n/default.json").read_text())
        service = (MOD / "Infrastructure/Config/DevJsonTuningService.cs").read_text()
        source = self.source + service
        keys = set(re.findall(r'"(config\.[\w.-]+)"', source))
        for option in re.findall(r'optionId:\s*"([^"]+)"', source):
            keys.update((f"config.{option}.name", f"config.{option}.description"))
        for page in PAGES:
            keys.update((f"config.page.{page}.name", f"config.page.{page}.description"))
        self.assertFalse({key for key in keys if not locale.get(key)}, sorted(keys - locale.keys()))


if __name__ == "__main__":
    unittest.main()
