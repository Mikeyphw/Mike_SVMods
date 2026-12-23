using System;
using System.Diagnostics;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Lifecycle observers must never interrupt upstream view disposal or sibling cleanup.</summary>
internal static class StardewUiCleanup
{
    internal static void Run(Action? action)
    {
        if (action is null)
            return;
        try { action(); }
        catch (Exception ex) { Trace.TraceError("StardewUI lifecycle: {0}", ex); }
    }
}
