"""Source wiring: no content reads during notification, deferred refresh and exact incubator routing."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class AssetRefreshContract(unittest.TestCase):
    def read(self, path):
        return (ROOT / path).read_text(encoding="utf-8")

    def test_session_fence_and_deferred_refresh(self):
        source = self.read("LetMeHatch/Infrastructure/Content/CloneTextureRefresh.cs")
        self.assertIn("AssetsInvalidated += OnAssetsInvalidated", source)
        self.assertIn("AssetsInvalidated -= OnAssetsInvalidated", source)
        self.assertIn("UpdateTicked -= OnTick", source)
        handler = source.split("private void OnAssetsInvalidated", 1)[1].split("private void OnTick", 1)[0]
        self.assertIn("NamesWithoutLocale", handler)
        self.assertIn("QueueDependencies", handler)
        self.assertNotIn("InvalidateCache(", handler)
        self.assertNotIn(".Load<", handler)
        self.assertIn("FlushQueued()", source)
        self.assertIn("ResetSession()", source)
        coordinator = self.read("LetMeHatch/Application/Coordination/LmhCoordinator.cs")
        self.assertIn("_textureRefresh.Attach()", coordinator)
        self.assertIn("_textureRefresh.Detach()", coordinator)
        self.assertIn("ResetPendingInvalidations()", coordinator)

    def test_targeted_overrides_and_draft_safe_preview_refresh(self):
        loader = self.read("LetMeHatch/Infrastructure/Content/Loaders/DynamicCloneObjectTextureLoader.cs")
        self.assertIn("LoadedAssets.Track(fullName, dependencies)", loader)
        self.assertIn('"Data/Objects", "Data/FarmAnimals"', loader)
        self.assertIn("TextureCandidates(originalData.Texture)", loader)
        self.assertIn("QueueOverrideChanges", loader)
        source = self.read("LetMeHatch/Infrastructure/Content/CloneTextureRefresh.cs")
        self.assertIn("changed.RemoveWhere", source)
        self.assertIn("else if (changed.Count != 0)", source)
        coordinator = self.read("LetMeHatch/Application/Coordination/LmhCoordinator.cs")
        self.assertIn("if (!_contentConfigDirty) return;", coordinator)
        hub = self.read("LetMeHatch/Integrations/StardewUi/LmhEditorHubViewModel.cs")
        self.assertIn("Colors.RefreshStalePreviews()", hub)
        self.assertIn("Breeding.RefreshStalePreviews()", hub)
        self.assertIn("Mappings.RefreshStalePreviews()", hub)
        self.assertNotIn(".Reload()", hub)

    def test_fresh_incubator_routes_and_rule_refresh(self):
        content = self.read("EggsInWild/ModEntry.Content.cs")
        self.assertIn("IncubatorRefreshPolicy.Targets(Constants.ModId, includeRules)", content)
        self.assertIn("RefreshIncubatorAssets(includeRules: false)", content)
        entry = self.read("EggsInWild/ModEntry.cs")
        self.assertIn("RefreshIncubatorAssets(force: true)", entry)
        self.assertIn("_incubatorRefresh.Reset()", entry)
        for editor in ("WildEggIncubatorTextureEditor", "BigCraftablesEditor"):
            self.assertIn("IncubatorRefreshPolicy.TextureName(Constants.ModId)",
                          self.read(f"EggsInWild/Infrastructure/Content/Editors/{editor}.cs"))
        texture = self.read("EggsInWild/Infrastructure/Content/Editors/WildEggIncubatorTextureEditor.cs")
        self.assertIn("if (context.Config.NeedsFern)", texture)
        self.assertIn("ModContent.Load<IRawTextureData>", texture)

    def test_shared_batcher_fences_and_retries(self):
        batcher = self.read("NestCore/Helpers/Content/AssetInvalidationBatcher.cs")
        for token in ("AssetNameIdentity.Normalize", "_active.Contains", "epoch != _epoch", "ticket != _ticket",
                      "attempts < 2", "ResetPending()", "if (_ownsScheduler)"):
            self.assertIn(token, batcher)
