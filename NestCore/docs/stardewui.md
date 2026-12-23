# StardewUI integration (NestCore)

> **Recommendation**: For new mods, use the **StardewUI DSL** (Host pattern) for a GMCM-like experience. See [`STARDEWUI_BUILDER.md`](STARDEWUI_BUILDER.md) for the complete guide.

NestCore provides two ways to use StardewUI:
1. **DSL Host** (Recommended) - GMCM-like experience with layout definitions
2. **Direct Integration** - Lower-level API access

---

## Quick Start: DSL Host (Recommended)

```csharp
private StardewUiHost? _uiHost;

private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
{
    var nest = Helper.ModRegistry.GetApi<INestCoreApi>("Mikew.NestCore");
    _uiHost = nest?.TryCreateStardewUiHost(Helper, ModManifest);

    if (_uiHost is null)
        return; // StardewUI not installed

    // Define layout once
    _uiHost.RebuildLayout(define: layout =>
    {
        layout.Menu("config", menu => menu
            .View("config")
            .Context(launch => new ConfigViewModel(launch.Session)));
    });
}

// Open a menu
private void OpenConfig()
{
    var controller = _uiHost?.CreateMenuController("config");
    if (controller is not null)
        Game1.activeClickableMenu = controller.Menu;
}
```

For detailed DSL documentation, see [`STARDEWUI_BUILDER.md`](STARDEWUI_BUILDER.md).

---

## Direct Integration (Legacy)

The following sections describe the lower-level integration API.

- Discover StardewUI safely (`null` when not installed)
- Register view/sprite/custom-data directories by convention
- Create menus and HUD drawables from StarML views

## Quick start (consumer mod)

```csharp
private StardewUiIntegration? _ui;

private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
{
    var nest = Helper.ModRegistry.GetApi<INestCoreApi>("Mikew.NestCore");
    _ui = nest?.TryCreateStardewUiIntegration(Helper, ModManifest);

    if (_ui is null)
        return;

    _ui.RegisterAssets(); // defaults to assets/views + assets/sprites
    _ui.PreloadAssetsOnce(); // optional
}
```

### View conventions

With default `RegisterAssets()`:

- views: `assets/views/*.sml` => `Mods/{YourUniqueId}/Views/{Name}`
- sprites: `assets/sprites/*` => `Mods/{YourUniqueId}/Sprites/{Name}`

Example: `assets/views/config.sml` can be opened via:

```csharp
Game1.activeClickableMenu = _ui.CreateMenu("config", new ConfigViewModel());
```

## Viewmodels: ObservableObject + AsyncRelayCommand

Use `ObservableObject` for automatic binding updates.

```csharp
internal sealed class ConfigViewModel : ObservableObject
{
    private string _message = "Hello";

    public string Message
    {
        get => _message;
        set => SetProperty(ref _message, value);
    }

    public AsyncRelayCommand<object?, string> Refresh { get; }

    public ConfigViewModel(UiDispatchSession session)
    {
        Refresh = new(session, async (_, token) =>
        {
            await Task.Delay(250, token);
            return $"Updated at {DateTime.Now:T}";
        }, result => Message = result, onError: ex => Message = ex.Message);
    }
}
```

### Minimal StarML snippet

```xml
<lane orientation="vertical" padding="16" item-spacing="8">
  <label text={Message} />
  <button text="Refresh"
          enabled={!Refresh.IsExecuting}
          click=|Refresh.Execute()| />
</lane>
```

## HUD overlay example (create/draw/dispose)

```csharp
// Declare this in the host's layout:
layout.Hud("status", hud => hud.View("hud_overlay")
    .Context(launch => new HudOverlayViewModel(launch.Session)));

// Keep one host for all local screens. Calls affect only the current screen.
_hudHost = _uiHost.CreateHudHost();
_hudHost.Show("status", () => new Vector2(16, 16));
_hudHost.Hide("status"); // explicit per-screen hide
// Dispose the host only when shutting down the integration.
```

## Dev-only: hot reload gating (WEGG_DEV)

NestCore gates hot reload helpers behind `WEGG_DEV`, matching the pattern in EggsInWild.

- Build **NestCore** (and your mod) with configuration **Dev** to enable:
  - `StardewUiIntegration.EnableHotReloading(...)`
  - `StardewUiIntegration.EnableHotReloadingWithSourceSync(...)`

In Release builds those methods are not available.

## Updating bound properties after background work

Use the view's `StardewUiLaunch.Session` for UI work. The session drains
the shared next-tick queue primitive only on the owning screen and game
thread, cancels when closed or when the save changes, and drops stale posts.
`AsyncRelayCommand<TParameter, TResult>` executes pure background work,
then applies returned data and reports errors on that session's game tick.
Never access game objects or mutate bound properties from the worker.
`NextTickScheduler` remains available for non-UI shared runtime jobs.

See the opt-in [consumer mod example](../../examples/StardewUiConsumer/README.md)
with a real StarML asset, managed menu, and return-to-title cleanup.
