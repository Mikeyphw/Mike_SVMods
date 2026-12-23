// FILE: NestCore/Examples/StardewUi/HudOverlayViewModelExample.cs
#if NEST_DEV
using System;
using System.Threading.Tasks;
using System.Threading;
using Mikew.NestCore.Helpers.UI;

namespace Mikew.NestCore.Examples.StardewUi;

/// <summary>
/// Copy/paste example for using ObservableObject + AsyncRelayCommand in a StardewUI HUD overlay.
/// </summary>
public sealed class HudOverlayViewModelExample : ObservableObject
{
    private string _message = "NEST_DEV HUD example";

    public string Message
    {
        get => _message;
        set => SetProperty(ref _message, value);
    }

    public AsyncRelayCommand<object?, string> Refresh { get; }

    public HudOverlayViewModelExample(UiDispatchSession session)
    {
        Refresh = new AsyncRelayCommand<object?, string>(session,
            work: (_, token) => RefreshAsync(token),
            apply: message => Message = message,
            onError: ex => Message = $"Error: {ex.Message}"
        );
    }

    private static async Task<string> RefreshAsync(CancellationToken token)
    {
        await Task.Delay(200, token).ConfigureAwait(false);
        return $"Updated at {DateTime.Now:T}";
    }
}
#endif
