"""R1D identity inventory for current EIW normal and Dev GMCM pages."""
from collections import Counter
from pathlib import Path
import re
import sys

NORMAL = "EggsInWild/Infrastructure/Integrations/Gmcm/EiwGmcmMenu.cs"
DEBUG = "EggsInWild/Infrastructure/Integrations/Gmcm/Pages/Debug/DebugPages.cs"
PAGES = {"desertTomb", "hatching", "items", "prices", "animalNotes", "animalProgression"}
DEBUG_PAGES = {"debug", "debug.desertTomb", "debug.spawning", "debug.weighting", "debug.monsters"}
OPTIONS = """
general.progressionMode animalProgression.openEditorKeybind
animalProgression.openEditor wildAnimals.openEditorKeybind wildAnimals.openEditor
desertTomb.enabled desertTomb.keepMineLevel desertTomb.tombChance desertTomb.tombDifficulty
hatching.hatchDinoEggs hatching.dinoExclusiveHatch general.birthText
items.alternatePotionSprite items.incubatorNeedsFern items.fruitInsteadOfSeed
prices.dino prices.voidChicken prices.ostrich animalNotes.warnAfterDays
animalNotes.placementRadius animalNotes.hostOnlyQuestMail animalNotes.allowClientDiscoveries
animalProgression.openEditor
""".split()


def check(normal: str, debug: str) -> list[str]:
    errors = []
    def compare(label, found, expected):
        actual, required = Counter(found), Counter(expected)
        if actual != required:
            errors.append(f"{label}: missing {dict(required-actual)}, unexpected {dict(actual-required)}")
    # Explicitly check both registration sites for the progression action.
    compare("normal pages", re.findall(r'layout\.Page\(\s*"([^"]+)"', normal), PAGES)
    compare("normal links", re.findall(r'(?:root|page)\.Link\(\s*"([^"]+)"', normal),
            [*PAGES, "animalProgression", "debug"])
    compare("normal options", re.findall(r'optionId:\s*"([^"]+)"', normal), OPTIONS)
    compare("action placement", re.findall(r'(root|page)\.Action\(\s*(?:optionId:\s*)?"([^"]+)"', normal),
            [("root", "animalProgression.openEditor"), ("root", "wildAnimals.openEditor"),
             ("page", "animalProgression.openEditor")])
    compare("Dev pages", re.findall(r'layout\.Page\(\s*"([^"]+)"', debug), DEBUG_PAGES)
    compare("Dev hub links", re.findall(r'page\.Link\(\s*"([^"]+)"', debug), DEBUG_PAGES - {"debug"})
    if not debug.startswith("#if WEGG_DEV\n") or not debug.rstrip().endswith("#endif"):
        errors.append("Dev page file guard missing")
    for guarded in (r'root\.Link\("debug"[^;]*;', r'DefineDebugPages\(layout, i18n\);'):
        if not re.search(r'#if WEGG_DEV\s*' + guarded + r'\s*#endif', normal):
            errors.append(f"Missing Dev-only guard: {guarded}")
    return errors


def main(root: Path) -> int:
    errors = check((root / NORMAL).read_text(), (root / DEBUG).read_text())
    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 1
    print("R1D named normal options, action sites, normal/Dev pages, links and guards passed")
    return 0


if __name__ == "__main__":
    sys.exit(main(Path(sys.argv[1] if len(sys.argv) > 1 else ".")))
