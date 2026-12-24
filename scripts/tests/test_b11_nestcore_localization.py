"""Check shipped locale files and statically resolvable GMCM labels.

Dynamic catalog labels and actual SMAPI rendering require a runtime smoke test.
"""
from collections import Counter
import json
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
MODS = ("NestCore", "LetMeHatch", "EggsInWild", "RoosterControl")
TOKEN = re.compile(r"\{\{\s*([\w.-]+)\s*\}\}|(?<!\{)\{(\d+(?::[^}]+)?)\}(?!\})")
OPTION = re.compile(r'optionId\s*:\s*"([^"]+)"|\.Action\(\s*"([^"]+)"')
ELEMENT = re.compile(r'\.(Page|Link|Section|SubHeader|Paragraph)\(\s*"([^"]+)"')
LITERAL = re.compile(r'"(config\.[a-zA-Z0-9._-]+)"')


def read_locale(path):
    def pairs(values):
        result = {}
        seen = set()
        for key, value in values:
            if key.casefold() in seen:
                raise ValueError(f"{path}: duplicate key {key}")
            if not isinstance(value, str) or not value.strip():
                raise ValueError(f"{path}: invalid or empty value for {key}")
            seen.add(key.casefold())
            result[key] = value
        return result
    result = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=pairs)
    if not isinstance(result, dict) or not result:
        raise ValueError(f"{path}: expected nonempty object")
    return result


def placeholders(text):
    return Counter(TOKEN.findall(text))


def static_keys(source):
    # Remove comments, keeping ordinary/interpolated string tokens intact.
    source = re.sub(r'//[^\n]*|/\*[\s\S]*?\*/|"(?:\\.|[^"\\])*"',
                    lambda match: match[0] if match[0].startswith('"') else "", source)
    keys = set(LITERAL.findall(source))
    for match in OPTION.finditer(source):
        option = match[1] or match[2]
        keys.update((f"config.{option}.name", f"config.{option}.description"))
    for method, name in ELEMENT.findall(source):
        kind = "page" if method in ("Page", "Link") else method.lower()
        suffix = "name" if kind == "page" else "text"
        keys.add(f"config.{kind}.{name}.{suffix}")
    # Batched static links (arrays of dynamically generated IDs are a separate
    # runtime contract).
    for match in re.finditer(r'\.Links\(([^;]*)\);', source):
        for name in re.findall(r'"([^"]+)"', match[1]):
            keys.add(f"config.page.{name}.name")
    return keys


class B11Localization(unittest.TestCase):
    def test_shipped_locales_are_complete_and_preserve_placeholders(self):
        for mod in MODS:
            folder = ROOT / mod / "i18n"
            base = read_locale(folder / "default.json")
            for path in sorted(folder.glob("*.json")):
                with self.subTest(mod=mod, locale=path.name):
                    actual = read_locale(path)
                    self.assertEqual(set(base), set(actual))
                    for key, text in actual.items():
                        self.assertEqual(placeholders(base[key]), placeholders(text), f"{path}: {key}")

    def test_gmcm_static_references_have_default_values(self):
        for mod in MODS:
            base = read_locale(ROOT / mod / "i18n/default.json")
            paths = ([ROOT / mod / "ModEntry.cs"] if mod == "NestCore" else
                     [p for p in (ROOT / mod).rglob("*.cs")
                      if "gmcm" in p.relative_to(ROOT / mod).as_posix().lower()])
            self.assertTrue(paths, mod)
            for path in paths:
                with self.subTest(source=path.relative_to(ROOT)):
                    keys = static_keys(path.read_text(encoding="utf-8-sig"))
                    self.assertFalse(keys - base.keys(), sorted(keys - base.keys()))

    def test_static_extractor_covers_options_actions_sections_and_links(self):
        example = '''
            // page.Link("unused");
            page.Bool(cfg => cfg.Enabled, optionId: "general.enabled");
            page.Action("general.reset", onAction: Reset);
            page.Section("general");
            root.Links(tooltip: true, "one", "two");
            layout.Page("debug", Build);
            page.Paragraph("help");
            page.SubHeader("subtitle");
            '''
        self.assertEqual(static_keys(example), {
            "config.general.enabled.name", "config.general.enabled.description",
            "config.general.reset.name", "config.general.reset.description",
            "config.section.general.text", "config.page.one.name", "config.page.two.name",
            "config.page.debug.name", "config.paragraph.help.text", "config.subheader.subtitle.text",
        })

    def test_nestcore_logging_is_behind_debug_page_and_localized(self):
        source = (ROOT / "NestCore/ModEntry.cs").read_text()
        self.assertIn('layout.Root(root => root.Link("debug", tooltip: true))', source)
        debug = source.split('layout.Page("debug", page =>', 1)[1].split("});", 1)[0]
        for page in ("nestcore", "roostercontrol", "we", "lthte"):
            self.assertIn(f'page.Link("logging.{page}"', debug)
        base = read_locale(ROOT / "NestCore/i18n/default.json")
        for level in ("all", "trace", "debug", "info", "warn", "error", "none"):
            self.assertIn(f"config.logging.level.{level}", base)

    def test_observed_key_audit_cannot_rewrite_locale(self):
        source = (ROOT / "NestCore/Helpers/I18TranslationHelper.cs").read_text()
        method = source.split("public void Checki18nKeys(", 1)[1].split("#endregion", 1)[0]
        self.assertNotIn("WriteJson", method)
        self.assertNotIn("Remove(", method)
        self.assertIn("read-only", method)
        lookup = source.split("public bool TryGet(", 1)[1].split("#endregion", 1)[0]
        self.assertNotIn("_cache[key] = string.Empty", lookup)
        self.assertIn("translation.HasValue()", source)
        self.assertNotIn("_cache", source)

    def test_consumer_example_uses_real_asset_and_tick_scheduler(self):
        example = ROOT / "examples/StardewUiConsumer"
        manifest = json.loads((example / "manifest.json.example").read_text())
        self.assertIn("Mikew.nestcore", [d["UniqueID"] for d in manifest["Dependencies"]])
        source = (example / "ModEntry.cs").read_text()
        view = (example / "assets/views/example.sml").read_text()
        for value in ('menu.View("example")', "launch.Session", "ReturnedToTitle", "CreateMenuHost"):
            self.assertIn(value, source)
        self.assertIn("click=|Refresh()|", view)


if __name__ == "__main__":
    unittest.main()
