// FILE: NestCore/Integrations/StardewUI/Dsl/StardewUiMenuHandle.cs
// Handle for a managed StardewUI menu controller.

using System;
using StardewUI.Framework;
using StardewValley.Menus;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>
/// Handle for a managed menu controller with deterministic lifecycle.
/// </summary>
public sealed class StardewUiMenuHandle : IDisposable
{
    private bool _disposed;
    private readonly Action<StardewUiMenuHandle>? _onDisposed;

    /// <summary>
    /// Creates a new menu handle.
    /// </summary>
    /// <param name="controller">The underlying menu controller.</param>
    internal StardewUiMenuHandle(IMenuController controller, Action<StardewUiMenuHandle>? onDisposed = null)
    {
        Controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _onDisposed = onDisposed;
        Menu = controller.Menu;
        Controller.Closed += OnClosed;
    }

    /// <summary>
    /// Gets the underlying menu controller.
    /// </summary>
    public IMenuController Controller { get; }

    /// <summary>
    /// Gets the underlying clickable menu.
    /// </summary>
    public IClickableMenu Menu { get; }

    /// <summary>
    /// Closes the menu.
    /// </summary>
    public void Close()
    {
        if (!_disposed && Controller.CanClose?.Invoke() != false)
            Controller.Close();
    }

    private void OnClosed()
    {
        if (_disposed)
            return;
        _disposed = true;
        Controller.Closed -= OnClosed;
        _onDisposed?.Invoke(this);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Controller.Closed -= OnClosed;
        try { Controller.Dispose(); }
        finally { _onDisposed?.Invoke(this); }
    }
}
