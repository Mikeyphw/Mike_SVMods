"""B25 production wiring; portable tests exercise the actual crop, readback and tint policy."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class CloneSpriteParityContract(unittest.TestCase):
    def read(self, name):
        return (ROOT / "LetMeHatch" / name).read_text(encoding="utf-8")

    def test_game_and_draft_use_one_render_plan_and_no_second_tint(self):
        loader = self.read("Infrastructure/Content/Loaders/DynamicCloneObjectTextureLoader.cs")
        coordinator = self.read("Application/Coordination/LmhCoordinator.StardewUi.cs")
        vm = self.read("Integrations/StardewUi/Colors/LmhColorsEditorViewModel.cs")
        self.assertIn("ResolveRenderInputs(cloneId, dependencies: dependencies)", loader)
        self.assertIn("ResolveRenderInputs(cloneId, draftOverride, dependencies)", coordinator)
        self.assertIn("inputs.Pixels()", loader)
        self.assertIn("inputs.Pixels()", coordinator)
        self.assertIn("PreviewTint => Color.White", vm)
        self.assertIn("_selectedOverrideColor, _ownedPreviewBuffer", vm)
        self.assertIn("CloneObjectTexturePolicy.ShouldTint", loader)
        preview = coordinator.split("private (Tuple<Texture2D, Rectangle>? Sprite", 1)[1].split("// Borrowed game-content", 1)[0]
        self.assertNotIn("Invalidate", preview)
        self.assertNotIn("Save", preview)

    def test_drawn_source_is_validated_and_borrowed(self):
        source = self.read("Infrastructure/Content/Loaders/CloneObjectSpriteSource.cs")
        self.assertIn("CloneObjectTexturePolicy.Crop", source)
        self.assertIn("texture.Format != SurfaceFormat.Color", source)
        self.assertIn("BorrowedPreviewPolicy.IsRegionValid", source)
        self.assertIn("ClonePixelPolicy.Transform", source)
        self.assertNotIn("Texture.SetData", source)
        self.assertIn("TextureOwnership.Create", source)
        self.assertIn("CloneObjectTexturePolicy.Crop(imageWidth, imageHeight", self.read("Models/ItemTextureInfo.cs"))

    def test_override_keys_and_legacy_provenance(self):
        loader = self.read("Infrastructure/Content/Loaders/DynamicCloneObjectTextureLoader.cs")
        service = self.read("Integrations/StardewUi/Colors/LmhColorsEditorService.cs")
        self.assertIn("OverrideFor(cloneId)", loader)
        self.assertIn("SelectOverride(exact, OverrideFor(originalItemId))", loader)
        self.assertIn("draftOverride.Value == Color.Transparent", loader)
        self.assertIn("saved?.ItemColors", loader)
        self.assertIn("TryGetCloneHexColor(cloneData)", loader)
        self.assertIn("!CloneIdService.IsClonedEgg(x.Key)", service)
        self.assertIn("Concat(draft.OverrideColors", service)
        self.assertIn("foreach (var (id, obj) in objects)", service)


if __name__ == "__main__":
    unittest.main()
