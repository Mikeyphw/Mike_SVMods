"""B19 wiring contracts; primitive behavior runs in portable source-linked C# tests."""
from pathlib import Path
import json
import unittest

ROOT = Path(__file__).resolve().parents[2]

class NativeFallbackContracts(unittest.TestCase):
    def read(self, rel):
        return (ROOT / rel).read_text()

    def test_all_helper_overloads_route_to_native_fallback(self):
        helper = self.read("NestCore/Helpers/IGMCMOptionsHelper.cs")
        self.assertIn("AddColorOption(getValue, setValue, GetName(optionName)", helper)
        self.assertIn("NativeFallback?.Color(edit, name, tooltip, showAlpha, fieldId)", helper)
        self.assertIn("NativeFallback?.StableChoice(getValue, setValue, name, tooltip, offered.Select", helper)
        self.assertIn("AddImageOption(getValue, setValue, GetName(optionName)", helper)
        self.assertIn("NativeFallback?.Index(getValue, setValue, name, tooltip, getMaxValue, label, fieldId, hasChoices)", helper)
        builder = self.read("NestCore/Integrations/Gmcm/GmcmPageBuilder.cs")
        self.assertNotIn("if (!_menu.SupportsImageChoices)", builder)
        self.assertIn("hasChoices));", builder)

    def test_consumer_preserves_original_and_domain_transaction(self):
        rc = self.read("RoosterControl/Application/RoosterCoordinator.Gmcm.cs")
        self.assertEqual(rc.count("b.ImageChoicesById("), 2)
        self.assertIn("b.ImageChoicesById(", rc)
        self.assertIn("getValue: () => original", rc)
        self.assertNotIn("original = allowed[0]", rc)
        self.assertIn("ReferenceEquals(baseline, _gmcmCompatBaseline)", rc)
        self.assertIn("TryPrepareDraft(owner, draft, out var candidate", rc)
        lmh = self.read("LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs")
        setter = lmh.split("private static void SetEggColorOverride(ModConfig", 1)[1].split("private static", 1)[0]
        self.assertIn("if (!IsEggColorOverrideEnabled(cfg, eggId))", setter)

    def test_fallback_tokens_and_decorative_refresh(self):
        helper = self.read("NestCore/Helpers/IGMCMOptionsHelper.cs")
        self.assertIn("_fallbackRefreshPages.Add(_actionPage)", helper)
        self.assertIn("_fallbackRefreshPages.Clear()", helper)
        self.assertIn("Decorative only", helper)
        for lang in ("default", "pt-br"):
            values = json.loads(self.read(f"NestCore/i18n/{lang}.json"))
            for key in ("empty", "invalidColor", "rgba", "rgb", "invalidChoice", "keep", "index", "refresh"):
                self.assertTrue(values[f"gmcm.fallback.{key}"])
            self.assertIn("{{maxIndex}}", values["gmcm.fallback.index"])
