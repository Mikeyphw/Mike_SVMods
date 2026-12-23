using System;
using Mikew.NestCore.Helpers.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewUI.Framework;
using StardewValley;
using StardewValley.Menus;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Owns a menu controller and optional resources; Close respects upstream policy,
/// Dispose forces teardown without invoking DSL close callbacks.</summary>
public sealed class StardewUiMenuHandle : IDisposable
{
    private Action<StardewUiMenuHandle>? _onDisposed;
    private Action? _onClosing;
    private Action? _onClosed;
    private IDisposable? _owner;
    private readonly Action<Action> _afterViewDisposed;
    private IGameLoopEvents? _session;
    private readonly UiDispatchSession _dispatch;
    private readonly int _screen = Context.ScreenId;
    private bool _closing;
    private bool _closingNotified;

    public bool IsDisposed { get; private set; }
    public IMenuController Controller { get; }
    public IClickableMenu Menu { get; }

    internal StardewUiMenuHandle(IMenuController controller, Action? onClosing,
        Action? onClosed, IDisposable? owner, UiDispatchSession dispatch, Action<Action> afterViewDisposed,
        Action<StardewUiMenuHandle>? onDisposed = null)
    {
        Controller = controller ?? throw new ArgumentNullException(nameof(controller));
        Menu = controller.Menu;
        _onClosing = onClosing;
        _onClosed = onClosed;
        _owner = owner;
        _dispatch = dispatch;
        _afterViewDisposed = afterViewDisposed;
        _onDisposed = onDisposed;
        try
        {
            Controller.Closing += OnClosing;
            Controller.Closed += OnClosed;
        }
        catch
        {
            Detach();
            throw;
        }
    }

    internal void BindSession(IGameLoopEvents events)
    {
        _session = events;
        events.ReturnedToTitle += OnReturnedToTitle;
        events.SaveLoaded += OnSaveLoaded;
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        if (Context.ScreenId == _screen)
            Dispose();
    }
    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        if (Context.ScreenId == _screen)
            Dispose();
    }

    public void Close()
    {
        if (IsDisposed || _closing || !Context.IsWorldReady || Context.ScreenId != _screen
            || !ReferenceEquals(Game1.activeClickableMenu, Menu) || Menu.GetChildMenu() is not null)
            return;
        _closing = true;
        try { Controller.Close(); } // upstream evaluates CanClose and CloseAction
        finally { _closing = false; }
    }

    private void OnClosing()
    {
        if (IsDisposed || _closingNotified || !_dispatch.IsOwner)
            return;
        _closingNotified = true;
        StardewUiCleanup.Run(_onClosing);
    }

    private void Detach()
    {
        StardewUiCleanup.Run(() => Controller.Closing -= OnClosing);
        StardewUiCleanup.Run(() => Controller.Closed -= OnClosed);
        if (_session is { } session)
        {
            StardewUiCleanup.Run(() => session.ReturnedToTitle -= OnReturnedToTitle);
            StardewUiCleanup.Run(() => session.SaveLoaded -= OnSaveLoaded);
            _session = null;
        }
    }

    private IDisposable? Finish()
    {
        IsDisposed = true;
        _dispatch.Dispose();
        Detach();
        // These may capture the session's view model; do not leave them on a retained controller.
        StardewUiCleanup.Run(() => Controller.CanClose = null);
        StardewUiCleanup.Run(() => Controller.CloseAction = null);
        StardewUiCleanup.Run(() => Controller.PositionSelector = null);
        var remove = _onDisposed;
        _onDisposed = null;
        _onClosing = null;
        _onClosed = null;
        var owner = _owner;
        _owner = null;
        StardewUiCleanup.Run(() => remove?.Invoke(this));
        return owner;
    }

    private void OnClosed()
    {
        if (IsDisposed)
            return;
        var closed = _dispatch.IsOwner ? _onClosed : null;
        var owner = Finish();
        if (owner is not null)
            StardewUiCleanup.Run(() => _afterViewDisposed(owner.Dispose));
        StardewUiCleanup.Run(closed);
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        var owner = Finish(); // detach before force-dispose, suppress reopening callbacks
        // StardewUI ViewMenu.Dispose restores the HUD flag captured by its constructor.
        // If another menu/screen now owns the slot, preserve that owner's current flag.
        var screen = Context.ScreenId;
        var active = Game1.activeClickableMenu;
        var preserveHud = screen != _screen || (active is not null && !ReferenceEquals(active, Menu));
        var displayHud = Game1.displayHUD;
        try
        {
            StardewUiCleanup.Run(Controller.Dispose);
            if (preserveHud && Context.ScreenId == screen && ReferenceEquals(Game1.activeClickableMenu, active))
                Game1.displayHUD = displayHud;
            if (Context.ScreenId == _screen && ReferenceEquals(Game1.activeClickableMenu, Menu))
                StardewUiCleanup.Run(() => Game1.activeClickableMenu = null);
        }
        finally { StardewUiCleanup.Run(() => owner?.Dispose()); }
    }
}
