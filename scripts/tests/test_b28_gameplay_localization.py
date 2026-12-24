"""B28 shipped gameplay keys, native data identity and direct caller migration."""
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
SOURCES = {
    "EggsInWild": ("Infrastructure/Content", "Application/AnimalNotes"),
    "LetMeHatch": ("Cloning", "Managers/GameAssetManagement"),
    "RoosterControl": ("Application/FarmAnimals", "Application/FertilizedEggs",
                       "Application/RoosterCoordinator.Assets.cs", "Application/RoosterCoordinator.FertilizedEggs.cs"),
}
GAMEPLAY = re.compile(r'"((?:gameplay|message\.birth|fertilizedEgg|egg\.fertilized|shop|mail|quest|object|region|specialOrder|ui\.hud)\.[A-Za-z0-9_.]+)"')
NAMED = re.compile(r"\{\{([A-Za-z][A-Za-z0-9_]*)\}\}")


def source(path):
    return re.sub(r"(?m)^\s*//.*$|/\*[\s\S]*?\*/", "", path.read_text())


def locale(mod, name="default"):
    return json.loads((ROOT / mod / "i18n" / (name + ".json")).read_text())


def render(template, **tokens):
    return NAMED.sub(lambda match: tokens[match[1]], template)


class GameplayLocalizationContract(unittest.TestCase):
    def test_active_gameplay_literals_and_dynamic_families_resolve_in_both_locales(self):
        for mod, paths in SOURCES.items():
            keys = set()
            for path in paths:
                target = ROOT / mod / path
                for file in ([target] if target.is_file() else target.rglob("*.cs")):
                    keys.update(GAMEPLAY.findall(source(file)))
            if mod == "EggsInWild":
                # Dynamic families: mail variants, reaction variants, known region tokens
                # and base-game shop descriptions. Unknown third-party identifiers use safe fallbacks.
                keys.update(f"mail.animalAvailable.body.{i}" for i in range(4))
                keys.update(f"quest.NoteDelivery.reactionText.{i}" for i in range(4))
                keys.update(f"region.{name}.name" for name in (
                    "Backwoods", "Beach", "Desert", "Forest", "GingerIsland", "Island",
                    "IslandBeach", "Mountain", "Quarry", "Railroad", "Town", "Unknown"))
                keys.update(f"shop.description.{name}" for name in ("Dinosaur", "Ostrich", "VoidChicken"))
            base, br = locale(mod), locale(mod, "pt-br")
            for key in keys:
                with self.subTest(mod=mod, key=key):
                    self.assertTrue(base[key].strip())
                    self.assertTrue(br[key].strip())
                    self.assertEqual(set(NAMED.findall(base[key])), set(NAMED.findall(br[key])))

    def test_actual_birth_clone_and_fertilized_templates(self):
        en, br = locale("LetMeHatch"), locale("LetMeHatch", "pt-br")
        self.assertEqual(render(en["message.birth.normal"], animalName="Duck"), "A baby Duck has hatched!")
        self.assertEqual(render(br["message.birth.normal"], animalName="Pato"), "Nasceu um filhote: Pato!")
        self.assertEqual(render(en["message.birth.alternate"], animalName="Duck"), "An egg has hatched: Duck!")
        self.assertEqual(render(br["message.birth.alternate"], animalName="Pato"), "Um ovo chocou: Pato!")
        self.assertEqual(render(br["gameplay.clone.name"], itemName="Ovo", animalName="Pato"), "Ovo: Pato")
        self.assertEqual(render(br["fertilizedEgg.name"], animalName="Pato"), "Ovo fertilizado: Pato")
        self.assertEqual(render(locale("RoosterControl", "pt-br")["egg.fertilized.name"], eggName="Ovo"), "Ovo (fertilizado)")

    def test_built_in_pack_materializes_all_referenced_locales(self):
        pack = ROOT / "LetMeHatch/data/Integrations/Vanilla Game"
        data = (pack / "content.json").read_text()
        keys = set(re.findall(r"\{\{i18n:\s*([^{}]+?)\s*\}\}", data))
        en = json.loads((pack / "i18n/default.json").read_text())
        br = json.loads((pack / "i18n/pt-br.json").read_text())
        self.assertTrue(keys)
        self.assertEqual(keys, set(en))
        self.assertEqual(keys, set(br))
        for key in keys:
            self.assertTrue(br[key].strip())
            self.assertNotIn("{{", br[key])

    def test_direct_caller_migration_and_disabled_birth_gate(self):
        for mod in SOURCES:
            for file in (ROOT / mod).rglob("*.cs"):
                self.assertNotRegex(source(file), r"\b(?:I18n|_i18n|TranslationHelper|i18n)\.Get\(")
        birth = source(ROOT / "LetMeHatch/Managers/GameAssetManagement/BirthTextEditor.cs")
        self.assertIn("if (!ModEntry.Config.EditBirthText)", birth)
        self.assertNotIn("message.fullbirthtext", birth)
        self.assertNotIn("message.hatched", birth)
        egg = source(ROOT / "LetMeHatch/Cloning/ItemManager.Eggs.cs")
        self.assertIn("Name = fertilizedEggID", egg)
        self.assertIn("GetFertilizedClonedEggID(animalKey, originalEggID)", egg)
        self.assertIn("GameDisplayNames.Animal", egg)
        recipe = source(ROOT / "EggsInWild/Infrastructure/Content/Editors/CraftingRecipesEditor.cs")
        self.assertIn('ElixirRecipeKey = "Elixir Of Revitalized Essence"', recipe)
        self.assertIn('IncubatorRecipeKey = "Wild Egg Incubator"', recipe)
        self.assertIn("displayName.Replace", recipe)

    def test_special_order_text_matches_gameplay_objectives(self):
        for name in ("default", "pt-br"):
            data = locale("EggsInWild", name)
            for suffix in ("message_seed", "message_fruit", "text_seed", "text_fruit"):
                self.assertTrue(data["specialOrder.WildEggIncubatorII.objective.0." + suffix])
        en = locale("EggsInWild")
        self.assertIn("jelly", en["specialOrder.WildEggIncubatorII.objective.1.text"])
        self.assertIn("dinosaur egg", en["specialOrder.WildEggIncubatorII.objective.2.text"])


if __name__ == "__main__":
    unittest.main()
