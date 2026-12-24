using System;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Standalone menus never take over another menu or implicitly close a draft.</summary>
internal enum StardewUiMenuAdmission { Refuse, OpenNew, Reuse }

internal static class StardewUiMenuAdmissionPolicy
{
    internal static StardewUiMenuAdmission Decide(bool worldReady, bool playerFree,
        object? activeMenu, object? requestedOwnedMenu)
    {
        if (!worldReady)
            return StardewUiMenuAdmission.Refuse;
        if (activeMenu is not null)
            return ReferenceEquals(activeMenu, requestedOwnedMenu)
                ? StardewUiMenuAdmission.Reuse : StardewUiMenuAdmission.Refuse;
        return playerFree ? StardewUiMenuAdmission.OpenNew : StardewUiMenuAdmission.Refuse;
    }
}
