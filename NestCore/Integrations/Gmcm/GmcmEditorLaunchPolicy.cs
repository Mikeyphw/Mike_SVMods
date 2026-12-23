using StardewModdingAPI;
using StardewValley;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>GMCM's public API cannot rebase cached edits after an independent editor saves.
/// Refuse handoff rather than replace the active menu, save, discard or reopen it implicitly.</summary>
public static class GmcmEditorLaunchPolicy
{
    public static bool CanLaunchStandalone()
        => Context.IsWorldReady && Context.IsPlayerFree && Game1.activeClickableMenu is null;

    /// <summary>Visible even when the GMCM action is disabled. Use native GMCM save/cancel first.</summary>
    public static string Instruction
        => ModEntry.Context?.Translation.GetOrDefault("gmcm.editor.closeFirst",
            "Set the editor keybind, save or cancel your GMCM changes, close all menus, then press the keybind in a loaded save.")
            ?? "Set the editor keybind, save or cancel your GMCM changes, close all menus, then press the keybind in a loaded save.";
}
