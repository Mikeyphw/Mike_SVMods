from pathlib import Path
import json
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
DSL = "NestCore/Integrations/StardewUI/Dsl/"


class ScreenSessionContract(unittest.TestCase):
    def read(self, path):
        return (ROOT / path).read_text(encoding="utf-8")

    def test_screen_slots_and_lifecycle_are_isolated(self):
        slots = self.read(DSL + "ScreenUiSlots.cs")
        self.assertIn("PerScreen<T>", slots)
        self.assertIn("_current.GetActiveValues()", slots)
        for host in ("StardewUiMenuHost.cs", "StardewUiHudHost.cs"):
            value = self.read(DSL + host)
            self.assertIn("ScreenUiSlots<Slot>", value)
            self.assertIn("slot.Generation", value)
            self.assertIn("Context.ScreenId == screen" if "Menu" in host else "Context.ScreenId != screen", value)
            self.assertIn("_slots.SweepInactive()", value)
        self.assertIn("=> HideCurrentScreen();", self.read(DSL + "StardewUiHudHost.cs"))
        self.assertIn("=> DisposeCurrentScreen();", self.read(DSL + "StardewUiMenuHost.cs"))

    def test_editor_launch_context_is_not_shared_mutable_state(self):
        for path in ("LetMeHatch/Application/Coordination/LmhCoordinator.StardewUi.cs",
                     "RoosterControl/Application/RoosterCoordinator.StardewUi.cs",
                     "EggsInWild/ModEntry.StardewUi.cs"):
            source = self.read(path)
            self.assertIn("DisposeCurrentScreen()", source)
            self.assertNotIn("_requestedHubTab", source)
            self.assertNotIn("_pendingEditorsHubTab", source)
            self.assertIn("launch.Session", source)
            self.assertIn("controller.SetGutters(8, 8)", source)
        self.assertIn("EditorRequest(tab, produceRoosterType, produceSection)", self.read("RoosterControl/Application/RoosterCoordinator.StardewUi.cs"))

    def test_async_worker_posts_results_not_notifications(self):
        command = self.read("NestCore/Helpers/UI/RelayCommand.cs")
        worker = command.split("private async Task RunAsync", 1)[1].split("private void Complete", 1)[0]
        self.assertIn("Task.Run(", worker)
        self.assertIn("_session.TryPost", worker)
        self.assertNotIn("OnPropertyChanged", worker)
        self.assertNotIn("_apply(", worker)
        session = self.read("NestCore/Helpers/UI/UiDispatchSession.cs")
        self.assertIn("Environment.CurrentManagedThreadId == _thread && Context.ScreenId == _screen", session)
        self.assertIn("if (IsOwner) _queue.Drain", session)
        self.assertIn("_queue.Dispose()", session)
        self.assertIn("_cancellation.Cancel()", session)
        handle = self.read(DSL + "StardewUiMenuHandle.cs")
        self.assertLess(handle.index("_dispatch.Dispose()"), handle.index("Detach();", handle.index("private IDisposable? Finish")))
        self.assertIn("!_session.IsOwner", self.read("NestCore/Helpers/Localization/EditorLocaleWatch.cs"))

    def test_native_named_actions_survive_without_preview(self):
        views = {
            "EggsInWild/assets/views/editorHub/editor.sml": ["OpenAnimal", "ToggleSelection"],
            "LetMeHatch/assets/views/LmhEditorHub.sml": ["OpenFemale", "OpenMapping", "SelectOverrideRow", "OpenPaletteGroup"],
            "RoosterControl/assets/views/RoosterEditorHub.sml": ["Pick"],
        }
        for path, actions in views.items():
            source = self.read(path)
            self.assertTrue(source.startswith('<frame layout="stretch stretch"'))
            for action in actions:
                buttons = re.findall(r'<button\b[^>]*?click=\|' + action + r'\(\)\|[^>]*?/>', source)
                self.assertEqual(len(buttons), 1, (path, action))
                self.assertRegex(buttons[0], r'text=\{:\w+\}')
                self.assertNotRegex(buttons[0], r'\*if=\{:Missing')

    def test_host_authority_and_localized_reason(self):
        source = self.read("RoosterControl/Integrations/StardewUi/Compat/RoosterCompatEditorViewModel.cs")
        self.assertIn("CanSave => HasChanges && _canCommit", source)
        self.assertIn("CanDiscard => HasChanges", source)
        coordinator = self.read("RoosterControl/Application/RoosterCoordinator.StardewUi.cs")
        self.assertIn("Context.IsMainPlayer", coordinator)
        for lang in ("default", "pt-br"):
            self.assertTrue(json.loads(self.read(f"RoosterControl/i18n/{lang}.json"))["ui.label.host-only-compat"])


if __name__ == "__main__":
    unittest.main()
