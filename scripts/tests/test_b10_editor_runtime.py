"""Source admission checks; game-dependent behavior is separately smoke tested."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class EditorRuntimeContract(unittest.TestCase):
    def read(self, name):
        return (ROOT / name).read_text(encoding="utf-8")

    def test_all_active_hubs_bind_close_guard_and_managed_host(self):
        for path in (
            "LetMeHatch/Application/Coordination/LmhCoordinator.StardewUi.cs",
            "RoosterControl/Application/RoosterCoordinator.StardewUi.cs",
            "EggsInWild/ModEntry.StardewUi.cs",
        ):
            with self.subTest(path=path):
                source = self.read(path)
                for required in ("controller.CanClose =", "CanCloseMenu()", "CreateMenuHost()", "OpenAsActiveMenu(", "Context.IsWorldReady"):
                    self.assertIn(required, source)
                self.assertNotIn("Game1.activeClickableMenu = controller.Menu", source)

    def test_title_teardown_and_closed_event(self):
        for path, call in (
            ("LetMeHatch/Application/Coordination/LmhCoordinator.cs", "DisposeStardewUiEditor()"),
            ("RoosterControl/Application/RoosterCoordinator.cs", "DisposeStardewUiEditor()"),
            ("EggsInWild/ModEntry.cs", "DisposeWildAnimalsEditor()"),
        ):
            with self.subTest(path=path):
                source = self.read(path)
                self.assertIn("ReturnedToTitle", source)
                self.assertIn(call, source)
        self.assertIn("ReturnedToTitle += coordinator.OnReturnedToTitle", self.read("LetMeHatch/ModEntry.cs"))
        handle = self.read("NestCore/Integrations/StardewUI/Dsl/StardewUiMenuHandle.cs")
        self.assertIn("Controller.Closed += OnClosed", handle)
        self.assertIn("Controller.Closed -= OnClosed", handle)
        self.assertNotIn("Controller.CanClose?.Invoke()", handle)
        self.assertIn("Controller.Close();", handle)
        host = self.read("NestCore/Integrations/StardewUI/Dsl/StardewUiMenuHost.cs")
        self.assertIn("_events.UpdateTicked -= OnTick;\n        DisposeAll();", host)
        self.assertIn("if (admission == StardewUiMenuAdmission.Reuse)\n            return Get(menuId);", host)

    def test_dirty_independent_of_save_validation(self):
        for mod, name in (("LetMeHatch", "Lmh"), ("RoosterControl", "Rooster")):
            hub = self.read(f"{mod}/Integrations/StardewUi/{name}EditorHubViewModel.cs")
            self.assertIn("CanCloseMenu() => !HasPendingChanges", hub)
            dirty = next(line for line in hub.splitlines() if "bool HasPendingChanges" in line)
            self.assertIn(".CanDiscard", dirty)
            self.assertNotIn(".CanSave", dirty)
            self.assertIn("*if={HasPendingChanges}", self.read(f"{mod}/assets/views/{name}EditorHub.sml"))

    def test_current_hubs_have_views(self):
        for path, tabs in (
            ("LetMeHatch/assets/views/LmhEditorHub.sml", ("Breeding", "Colors", "Mappings", "Settings", "Debug")),
            ("RoosterControl/assets/views/RoosterEditorHub.sml", ("Compat", "Produce", "Settings", "Debug")),
            
        ):
            source = self.read(path)
            for tab in tabs:
                self.assertIn(f"Is{tab}Tab", source)
        self.assertIn("*context={:WildAnimals}", self.read("EggsInWild/assets/views/editorHub/editor.sml"))


if __name__ == "__main__":
    unittest.main()
