"""B16 source wiring contracts; game-provider behavior remains runtime qualified."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]

def source(path):
    return (ROOT / path).read_text()

class SafeRebuildContracts(unittest.TestCase):
    def test_gmcm_prepares_before_mutation_and_replays(self):
        integration = source("NestCore/Integrations/Gmcm/GmcmIntegration.cs")
        self.assertLess(integration.index("request.Prepare()"), integration.index("_registration.Replace("))
        extension = source("NestCore/Integrations/Gmcm/GmcmIntegrationExtensions.cs")
        self.assertIn("layout.Prepare()", extension)
        layout = source("NestCore/Integrations/Gmcm/GmcmMenuLayout.cs")
        self.assertIn("operations.ToArray()", layout)
        builder = source("NestCore/Integrations/Gmcm/GmcmPageBuilder.cs")
        self.assertIn("Emit(() => _menu.AddActionOption(", builder)
        self.assertIn("RequireLiveApi()", builder)

    def test_gmcm_defer_cancel_and_expire(self):
        integration = source("NestCore/Integrations/Gmcm/GmcmIntegration.cs")
        self.assertIn("TitleMenu.subMenu is null", integration)
        self.assertIn("!Context.IsSplitScreen", integration)
        self.assertIn("++_waitTicks < MenuWaitLimit", integration)
        self.assertIn("++_readyTicks < request.ReadyTicks", integration)
        self.assertIn("if (_pending is null && _lastRequest is not null", integration)
        self.assertIn("UpdateTicked -= OnTick", integration)
        self.assertIn("SaveLoaded -= OnSessionChanged", integration)
        host = source("NestCore/Integrations/Gmcm/GmcmConfigHost.cs")
        self.assertIn("ScheduleLastGood(ready, maxTicks)", host)
        self.assertIn("_gmcm.Dispose()", host)

    def test_stardew_ui_commits_only_valid_candidate(self):
        host = source("NestCore/Integrations/StardewUI/Dsl/StardewUiHost.cs")
        body = host.split("public void RebuildLayout(", 1)[1]
        self.assertLess(body.index("candidate.ValidateAndFreeze()"), body.index("RegisterAssets("))
        self.assertLess(body.index("RegisterAssets("), body.index("_layout = candidate"))
        self.assertNotIn("_layout.Clear()", body)
        integration = source("NestCore/Integrations/StardewUI/StardewUiIntegration.cs")
        self.assertIn("CanonicalDirectory", integration)
        self.assertIn("_ledger.Register(mappings", integration)
        self.assertIn("_ledger.PreloadModels", integration)
