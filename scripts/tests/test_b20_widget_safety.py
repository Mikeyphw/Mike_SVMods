"""Source wiring for B20; actual widget primitives are linked into portable xUnit."""
from pathlib import Path
import json
import unittest

ROOT = Path(__file__).resolve().parents[2]

class WidgetSafetyContract(unittest.TestCase):
    def read(self, rel):
        return (ROOT / rel).read_text()

    def test_array_registration_never_calls_unsafe_provider_array_overload(self):
        helper = self.read("NestCore/Helpers/IGMCMOptionsHelper.cs")
        self.assertNotIn("_options.ImageChoices(", helper)
        self.assertIn("_options.ImageIndex(_manifest, session.Read, session.Write", helper)
        self.assertIn("session.MatchesPosition(offered, id)", helper)
        session = self.read("NestCore/Integrations/Gmcm/GmcmImageChoiceSession.cs")
        draw = session.split("public void Draw(", 1)[1]
        self.assertNotIn("_choices()", draw)
        self.assertIn("TryRegion(entry.Texture, entry.Region", draw)
        self.assertIn("long)candidate.X + candidate.Width", session)
        self.assertIn("texture.IsDisposed", session)
        self.assertIn("IsCurrentId(id)", session)
        rc = self.read("RoosterControl/Application/RoosterCoordinator.Gmcm.cs")
        self.assertIn("b.ImageChoicesById(", rc)
        self.assertNotIn("Game1.mouseCursors, new Rectangle(0, 0, 1, 1)", rc)

    def test_typed_parameters_and_swatch_fallback_are_wired(self):
        helper = self.read("NestCore/Helpers/IGMCMOptionsHelper.cs")
        self.assertIn("_options.Swatch!(safeBackground, safeForeground)", helper)
        self.assertIn("GmcmWidgetOptions.LocalSwatchColor(color)", helper)
        self.assertIn("GmcmWidgetOptions.ColorStyle(colorPickerStyle)", helper)
        self.assertIn("GmcmWidgetOptions.WidthFraction", helper)
        swatch = helper.split("MakeColorSwatchDrawer(", 1)[1].split("public void AddImageOption(", 1)[0]
        self.assertNotIn("spriteBatch.End(", swatch)
        self.assertNotIn("spriteBatch.Begin(", swatch)
        binding = self.read("NestCore/Framework/GmcmOptionsBindings.cs")
        self.assertIn("GetApi<IGmcmOptionsSwatchApi>", binding)

    def test_dynamic_text_safe_modern_path_and_old_refresh_hint(self):
        helper = self.read("NestCore/Helpers/IGMCMOptionsHelper.cs")
        self.assertIn("GmcmParagraphText.Format", helper)
        self.assertNotIn("Regex.Replace(text", helper)
        self.assertIn("new GmcmLiveParagraph", helper)
        self.assertIn("height: paragraph.Height", helper)
        self.assertIn("_fallbackRefreshPages.Add(_actionPage)", helper)
        paragraph = self.read("NestCore/Integrations/Gmcm/GmcmLiveParagraph.cs")
        self.assertIn("Game1.uiViewport.Width", paragraph)
        self.assertIn("text == _lastText", paragraph)
        for lang in ("default", "pt-br"):
            locale = json.loads(self.read(f"NestCore/i18n/{lang}.json"))
            for key in ("catalogUnavailable", "empty", "keep", "stale", "previewUnavailable", "textUnavailable"):
                self.assertTrue(locale[f"gmcm.widget.{key}"])
