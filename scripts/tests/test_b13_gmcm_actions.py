"""Source boundaries only; gesture behavior is exercised by the linked xUnit suite."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class ActionContract(unittest.TestCase):
    def test_real_action_not_a_config_notification(self):
        helper = (ROOT / "NestCore/Helpers/IGMCMOptionsHelper.cs").read_text()
        action = helper.split("public void AddActionOption(", 1)[1].split("public void SetTitleScreenOnlyForNextOptions", 1)[0]
        self.assertIn("new GmcmActionControl", action)
        self.assertNotIn("OnFieldChanged", action)
        self.assertNotIn("AddBoolOption", action)
        widget = (ROOT / "NestCore/Integrations/Gmcm/GmcmActionControl.cs").read_text()
        draw = widget.split("private void Draw(", 1)[1].split("private void SetBounds(", 1)[0]
        self.assertNotIn("_activate()", draw)
        self.assertIn("Rectangle.Intersect(full, clip)", draw)
        self.assertIn("beforeSave: Cancel, beforeReset: Cancel", widget)
        self.assertIn("beforeMenuClosed: Detach", widget)
        self.assertIn("ReferenceEquals(ActiveLeaf(), _menu) && OwnsPage()", widget)
        self.assertIn("_gesture.TakePending(Eligible(button.Value))", widget)
        self.assertIn("try { _activate(); }", widget)
        for event in ("ButtonPressed", "ButtonReleased", "MouseWheelScrolled", "UpdateTicked", "ReturnedToTitle"):
            self.assertIn(event + " +=", widget)
            self.assertIn(event + " -=", widget)

    def test_mod_launchers_and_optional_api(self):
        for file in ("EggsInWild/Infrastructure/Integrations/Gmcm/EiwGmcmMenu.cs",
                     "LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs",
                     "RoosterControl/Integrations/Gmcm/Pages/RoosterRootPage.cs"):
            source = (ROOT / file).read_text()
            self.assertEqual(source.count(".Action("), source.count("GmcmEditorLaunchPolicy.CanLaunchStandalone()"))
        integration = (ROOT / "NestCore/Integrations/Gmcm/GmcmIntegration.cs").read_text()
        bindings = (ROOT / "NestCore/Framework/GmcmApiBindings.cs").read_text()
        self.assertIn("GetApi<IGmcmGamepadActionApi>", bindings)
        self.assertIn("GetApi<IGmcmCoreApi>", bindings)
        self.assertIn("GmcmApiBindings.Discover", integration)
        self.assertIn("if (_registered && !force)", integration)
