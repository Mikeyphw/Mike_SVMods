using StardewModdingAPI;
using StardewValley;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Interim launcher guard until B14 supplies parent/draft-preserving navigation.
/// The existing StardewUI host replaces the active menu, so only a direct
/// GMCM menu can be used; a nested GMCM must be closed before using the keybind.
/// The action control separately verifies exact GMCM manifest/page identity.</summary>
public static class GmcmEditorLaunchPolicy
{
    public static bool CanLaunchStandalone()
        => Context.IsWorldReady && Game1.activeClickableMenu is { } menu
            && menu.GetChildMenu() is null && menu.GetParentMenu() is null;
}
