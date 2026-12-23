import tempfile
from pathlib import Path
import struct
import unittest
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts"))
from verify_asset_inventory import verify, png_size, check_rect


class AssetInventoryContract(unittest.TestCase):
    def test_shipped_assets_and_static_references(self):
        inventory = verify(ROOT)
        self.assertGreater(inventory["images"], 0)
        self.assertEqual(inventory["registrations"], 33)
        self.assertGreater(inventory["static_crop_or_sheet_checks"], 0)

    def test_png_header_and_bounds_refuse_bad_data(self):
        with tempfile.TemporaryDirectory() as directory:
            p = Path(directory, "asset.png")
            p.write_bytes(b"invalid")
            with self.assertRaises(ValueError):
                png_size(p)
            signature = b"\x89PNG\r\n\x1a\n\x00\x00\x00\x0dIHDR"
            p.write_bytes(signature + struct.pack(">II", 0, 16) + b"\0" * 9)
            with self.assertRaises(ValueError):
                png_size(p)
        self.assertFalse(check_rect((32, 16), dict(X=16, Y=0, Width=17, Height=16)))

    def test_registration_routes_full_identity(self):
        handler = (ROOT / "NestCore/Helpers/ModAssetHandler.cs").read_text()
        self.assertIn("e.NameWithoutLocale.BaseName", handler)
        self.assertIn("asset.RelativePath", handler)
        self.assertNotIn("Path.GetFileName", handler)
        self.assertNotIn("erroritem", handler)
        router = (ROOT / "NestCore/Helpers/Content/ModAssetRequestRouter.cs").read_text()
        self.assertIn("return _handler.LoadModAssets(e)", router)

    def test_provider_previews_and_selection_share_live_ids(self):
        gmcm = (ROOT / "RoosterControl/Application/RoosterCoordinator.Gmcm.cs").read_text()
        ui = (ROOT / "RoosterControl/Application/RoosterCoordinator.StardewUi.cs").read_text()
        self.assertIn("BuildRoosterProviderChoices(roosterAllowedArray", gmcm)
        self.assertIn("ProviderSelectionPolicy.Keep, ProviderSelectionPolicy.All", gmcm)
        self.assertNotIn("GetDataOrErrorItem", gmcm)
        self.assertIn("ProviderPreviewPolicy.Find(", ui)
        self.assertIn("TryLoadExactFarmAnimalPreview(key, data)", ui)
        self.assertIn("ItemRegistry.GetData(itemId)", ui)
        self.assertIn("hub.Compat.RefreshProviderPreviews", ui)
        self.assertNotIn("new Texture2D", ui)
        for name in ("RoosterEditorHub.sml", "RoosterCompatEditor.sml"):
            view = (ROOT / "RoosterControl/assets/views" / name).read_text()
            self.assertIn("sprite={:PreviewSprite}", view.split("ProviderOptions}", 1)[1])

    def test_release_resource_and_dev_packaging_contract(self):
        targets = (ROOT / "Directory.Build.targets").read_text()
        lmh = (ROOT / "LetMeHatch/LetMeHatch.csproj").read_text()
        eiw = (ROOT / "EggsInWild/EggsInWild.csproj").read_text()
        self.assertIn('EmbeddedResource Include="$(_LmhIntegrationRoot)/**/*.png"', targets)
        self.assertIn('None Include="data/**/*" CopyToOutputDirectory="PreserveNewest"', lmh)
        self.assertIn('None Include="assets/**/*" CopyToOutputDirectory="PreserveNewest"', eiw)


if __name__ == "__main__":
    unittest.main()
