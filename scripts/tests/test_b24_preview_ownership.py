"""B24 production wiring contracts; rendering and graphics device tests require the game."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class PreviewOwnershipContract(unittest.TestCase):
    def read(self, name):
        return (ROOT / name).read_text(encoding="utf-8")

    def test_egg_preview_and_swatch_use_no_generated_texture(self):
        source = self.read("LetMeHatch/Application/Coordination/LmhCoordinator.StardewUi.cs")
        loader = source.split("private Tuple<Texture2D, Rectangle>? TryLoadBorrowedEggPreviewSprite", 1)[1].split("private Tuple<Texture2D, Rectangle>? TryLoadFarmAnimalPreviewSprite", 1)[0]
        self.assertIn("BorrowedPreviewPolicy.EggRegion", loader)
        self.assertIn("Tuple.Create(texture, new Rectangle", loader)
        for forbidden in ("new Texture2D", "CropTexture(", "CloneTexture(", "ColorImage(", ".Dispose()"):
            self.assertNotIn(forbidden, loader)
        vm = self.read("LetMeHatch/Integrations/StardewUi/Colors/LmhColorsEditorViewModel.cs")
        self.assertNotIn("SwatchCache", vm)
        self.assertNotIn("new Texture2D", vm)
        self.assertIn("Game1.staminaRect", vm)
        self.assertIn("Color.White : new Color", vm)
        view = self.read("LetMeHatch/assets/views/LmhEditorHub.sml")
        self.assertIn("sprite={PreviewSprite} tint={PreviewTint}", view)
        self.assertIn("tint={:SwatchTint}", view)

    def test_menu_owns_refresh_subscription_and_releases_after_view(self):
        coordinator = self.read("LetMeHatch/Application/Coordination/LmhCoordinator.StardewUi.cs")
        self.assertIn("menu.OwnResources", coordinator)
        hub = self.read("LetMeHatch/Integrations/StardewUi/LmhEditorHubViewModel.cs")
        self.assertIn("events.UpdateTicking += OnPreviewTick", hub)
        self.assertIn("events.UpdateTicking -= OnPreviewTick", hub)
        self.assertIn("Colors.Dispose()", hub)
        vm = self.read("LetMeHatch/Integrations/StardewUi/Colors/LmhColorsEditorViewModel.cs")
        self.assertIn("RefreshInvalidBorrowedSprites()", vm)
        self.assertIn("IsBorrowedSpriteDisposed", vm)
        cleanup = vm.split("public void Dispose()", 1)[1].split("private void OnPropertyChanged", 1)[0]
        self.assertNotIn(".Dispose()", cleanup)
        self.assertIn("_previewSprite = null", cleanup)

    def test_owned_factory_initialization_and_legacy_alias_are_explicit(self):
        for name in (
            "LetMeHatch/Helpers/Colors.cs",
            "LetMeHatch/Infrastructure/Content/Loaders/DynamicCloneObjectTextureLoader.cs",
            "LetMeHatch/Infrastructure/Content/Loaders/MaleCloneTextureLoader.cs",
        ):
            self.assertIn("TextureOwnership.Create(", self.read(name))
        colors = self.read("LetMeHatch/Helpers/Colors.cs")
        self.assertIn("TextureOwnership.Classify(texture, texture)", colors)
        self.assertIn("TextureOwnership.Classify(texture, result)", colors)


if __name__ == "__main__":
    unittest.main()
