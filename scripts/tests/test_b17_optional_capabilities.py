"""Wire independent capability proxies to consumers; behavior is tested by linked C# proxies."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]

class OptionalCapabilitiesContract(unittest.TestCase):
    def read(self, name):
        return (ROOT / name).read_text()

    def test_discover_core_without_optional_full_api(self):
        gmcm = self.read("NestCore/Framework/GmcmApiBindings.cs")
        self.assertLess(gmcm.index("GetApi<IGmcmCoreApi>"), gmcm.index("GetApi<IGenericModConfigMenuApi>"))
        self.assertIn("if (core is null) return new();", gmcm)
        for capability in ("IGmcmGamepadActionApi", "IGmcmLegacyComplexApi", "IGmcmCurrentMenuApi", "IGmcmChildMenuApi"):
            self.assertIn(f"GetApi<{capability}>", gmcm)
        self.assertIn("Current = null;", gmcm)

    def test_options_select_verified_signatures_independently(self):
        source = self.read("NestCore/Framework/GmcmOptionsCapabilities.cs")
        modern = source.split("interface IGmcmOptionsColorApi", 1)[1].split("public interface", 1)[0]
        legacy = source.split("interface IGmcmOptionsLegacyColorApi", 1)[1]
        self.assertIn("Action<SpriteBatch, int, int, Color>? drawSample = null", modern)
        self.assertNotIn("drawSample", legacy)
        bindings = self.read("NestCore/Framework/GmcmOptionsBindings.cs")
        self.assertIn("color is null ? discovery.Get", bindings)
        helper = self.read("NestCore/Helpers/IGMCMOptionsHelper.cs")
        self.assertIn("_options.LegacyColor(_manifest", helper)
        self.assertIn("GetApi<IGmcmOptionsImageChoicesApi>", bindings)
        self.assertIn("_options.ImageIndex(_manifest, session.Read", helper)
        self.assertIn("_options.ImageIndex(", helper)
        self.assertIn("_options.Paragraph is not null", helper)
        rc = self.read("RoosterControl/Application/RoosterCoordinator.Gmcm.cs")
        self.assertIn("b.SupportsImageChoices", rc)
        self.assertNotIn("b.SupportsExtraOptions", rc)

    def test_optional_stardew_runtime_features_do_not_gate_core(self):
        integration = self.read("NestCore/Integrations/StardewUI/StardewUiIntegration.cs")
        self.assertIn("GetApi<IStardewUiCoreApi>", integration)
        self.assertIn("if (_assetPreload is not null)", integration)
        self.assertIn("if (_modelPreload is not null)", integration)
        self.assertIn("_hotReload?.EnableHotReloading", integration)
        self.assertIn("_customData is null && mappings.Any", integration)
        mirror = self.read("NestCore/Integrations/StardewUI/Framework/IViewEngine.cs")
        self.assertIn("fc756e52ffb09f52e3ddd652d78952632e5a6109", mirror)
        self.assertNotIn("refs/heads/dev", mirror)
