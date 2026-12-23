"""B09 runtime source wiring contract; does not claim game execution."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class TextureMigrationContract(unittest.TestCase):
    def read(self, path):
        return (ROOT / "LetMeHatch" / path).read_text(encoding="utf-8")

    def test_no_legacy_object_sheet_and_independent_mapping(self):
        manager = self.read("Managers/TextureManager.cs")
        self.assertNotIn("GrayTextures", manager)
        self.assertNotIn("TextureInfonew.json", manager)
        self.assertNotIn("CloneTextureInfo(", manager)
        self.assertIn("_clonedItemsTextureInfo[clonedID] = new()", manager)
        self.assertIn("clonedData.SpriteIndex = 0", manager)
        coordinator = self.read("Application/Coordination/LmhCoordinator.cs")
        self.assertNotIn("TextureManager.SetUpModAssets", coordinator)
        self.assertNotIn("_invalidation.Request(AssetNames.SpringObjects)", coordinator)

    def test_recaches_through_smapi_and_config_event(self):
        loader = self.read("Infrastructure/Content/Loaders/DynamicCloneObjectTextureLoader.cs")
        self.assertIn("GameContent.InvalidateCache(name)", loader)
        self.assertNotIn("ConcurrentDictionary<string, Texture2D>", loader)
        self.assertIn("LoadedAssets.Track(fullName)", loader)
        entry = self.read("ModEntry.cs")
        self.assertIn("ConfigUpdated +=", entry)
        self.assertIn("DynamicCloneObjectTextureLoader.ClearCache()", entry)
        gmcm = self.read("Integrations/Gmcm/LmhGmcmMenu.cs")
        self.assertIn("save: () => configProvider.Update(_ => { }, save: true)", gmcm)


if __name__ == "__main__":
    unittest.main()
