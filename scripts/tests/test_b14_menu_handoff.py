"""B14 source contracts; linked lifecycle xUnit cases exercise host behavior."""
from pathlib import Path
import json
import unittest

ROOT = Path(__file__).resolve().parents[2]


class MenuHandoffContract(unittest.TestCase):
    def read(self, path):
        return (ROOT / path).read_text(encoding="utf-8")

    def test_standalone_refuses_unowned_menus_before_constructing(self):
        host = self.read("NestCore/Integrations/StardewUI/Dsl/StardewUiMenuHost.cs")
        open_body = host.split("public StardewUiMenuHandle? OpenAsActiveMenu", 1)[1].split("public void CloseActiveIfOwned", 1)[0]
        self.assertLess(open_body.index("admission != StardewUiMenuAdmission.OpenNew"), open_body.index("CreateManagedMenu"))
        self.assertNotIn(".Close()", open_body)
        self.assertIn("Admission(menuId) == StardewUiMenuAdmission.OpenNew", open_body)
        self.assertIn("Context.ScreenId == screen", open_body)
        policy = self.read("NestCore/Integrations/Gmcm/GmcmEditorLaunchPolicy.cs")
        self.assertIn("Context.IsWorldReady && Context.IsPlayerFree && Game1.activeClickableMenu is null", policy)

    def test_all_launchers_check_admission_before_initialization_and_expose_instruction(self):
        files = (
            ("EggsInWild/ModEntry.StardewUi.cs", "private void OpenWildAnimalsEditor", "_wildAnimalsMenuHost ??=",
             "EggsInWild/Infrastructure/Integrations/Gmcm/EiwGmcmMenu.cs"),
            ("LetMeHatch/Application/Coordination/LmhCoordinator.StardewUi.cs", "private void OpenEditorHub", "_editorHubMenuHost ??=",
             "LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs"),
            ("RoosterControl/Application/RoosterCoordinator.StardewUi.cs", "private void TryOpenEditorHub", "EnsureCompatInitialized()",
             "RoosterControl/Integrations/Gmcm/Pages/RoosterRootPage.cs"),
        )
        for source, marker, mutation, page in files:
            launch = self.read(source).split(marker, 1)[1]
            self.assertLess(launch.index("GmcmEditorLaunchPolicy.CanLaunchStandalone()"), launch.index(mutation))
            self.assertIn("GmcmEditorLaunchPolicy.Instruction", self.read(page))
        for locale in ("default", "pt-br"):
            data = json.loads(self.read(f"NestCore/i18n/{locale}.json"))
            self.assertTrue(data["gmcm.editor.closeFirst"])

    def test_explicit_discard_does_not_arm_a_bypass(self):
        source = self.read("EggsInWild/Infrastructure/Integrations/StardewUi/WildAnimals/WildAnimalsEditorViewModel.cs")
        self.assertNotIn("_closeConfirmed", source)
        confirm = source.split("private void ConfirmCloseCore()", 1)[1].split("private void CancelCloseCore()", 1)[0]
        self.assertIn("DiscardSelectedAnimal()", confirm)

    def test_gmcm_context_is_read_only_and_title_aware(self):
        source = self.read("NestCore/Integrations/Gmcm/GmcmIntegration.cs")
        capture = source.split("internal static bool TryCapturePage", 1)[1].split("/// <summary>", 1)[0]
        self.assertIn("api.TryGetCurrentMenu", capture)
        self.assertIn("root is TitleMenu", capture)
        self.assertNotIn("OpenModMenuAsChildMenu", capture)
        self.assertNotIn("activeClickableMenu =", capture)


if __name__ == "__main__":
    unittest.main()
