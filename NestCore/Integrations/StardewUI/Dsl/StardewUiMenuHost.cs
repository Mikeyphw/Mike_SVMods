using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Manages menus by logical ID and local screen.</summary>
public sealed class StardewUiMenuHost : IDisposable
{
    private readonly StardewUiHost _host;
    private readonly Dictionary<(int Screen, string Id), StardewUiMenuHandle> _handles = new();
    private bool _disposed;
    private bool _clearing;
    private bool _opening;
    private int _generation;

    public StardewUiMenuHost(StardewUiHost host)
        => _host = host ?? throw new ArgumentNullException(nameof(host));

    public StardewUiMenuHandle? OpenAsActiveMenu(string menuId)
    {
        ArgumentNullException.ThrowIfNull(menuId);
        if (_disposed)
            throw new ObjectDisposedException(nameof(StardewUiMenuHost));
        if (_clearing || _opening)
            return null;
        var key = (Screen: Context.ScreenId, Id: menuId);
        if (_handles.TryGetValue(key, out var active) && ReferenceEquals(active.Menu, Game1.activeClickableMenu))
            return active;

        _opening = true;
        var generation = _generation;
        try
        {
            var previous = Game1.activeClickableMenu;
            var owned = _handles.Where(pair => pair.Key.Screen == key.Screen)
                .Select(pair => pair.Value).FirstOrDefault(handle => ReferenceEquals(handle.Menu, previous));
            if (owned is not null)
            {
                owned.Close();
                // A declined or custom close is not a successful transition.
                if (!owned.IsDisposed || Game1.activeClickableMenu is not null)
                    return null;
            }
            if (_disposed || _clearing || generation != _generation)
                return null;
            if (_handles.TryGetValue(key, out var existing))
                existing.Dispose();

            var handle = _host.CreateManagedMenu(menuId, removed =>
            {
                if (_handles.TryGetValue(key, out var current) && ReferenceEquals(current, removed))
                    _handles.Remove(key);
            });
            if (handle is null)
                return null;
            if (_disposed || _clearing || generation != _generation || (Game1.activeClickableMenu is not null &&
                !ReferenceEquals(Game1.activeClickableMenu, previous)))
            {
                handle.Dispose();
                return null;
            }
            _handles.Add(key, handle);
            try
            {
                Game1.activeClickableMenu = handle.Menu;
                return handle.IsDisposed ? null : handle;
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }
        finally { _opening = false; }
    }

    public void CloseActiveIfOwned()
    {
        if (_disposed || _clearing)
            return;
        foreach (var pair in _handles.ToArray())
            if (pair.Key.Screen == Context.ScreenId && ReferenceEquals(pair.Value.Menu, Game1.activeClickableMenu))
            {
                pair.Value.Close();
                return;
            }
    }

    public StardewUiMenuHandle? Get(string menuId)
        => _handles.TryGetValue((Context.ScreenId, menuId), out var handle) ? handle : null;
    public bool IsOpen(string menuId) => Get(menuId) is not null;

    public void DisposeAll()
    {
        if (_clearing)
            return;
        _clearing = true;
        _generation++;
        var snapshot = _handles.Values.ToArray();
        _handles.Clear();
        try
        {
            foreach (var handle in snapshot)
                StardewUiCleanup.Run(handle.Dispose);
        }
        finally { _clearing = false; }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        DisposeAll();
    }
}
