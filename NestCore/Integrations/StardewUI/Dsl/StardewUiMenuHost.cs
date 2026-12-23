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

    /// <summary>Opening is permitted in free gameplay, or to reuse the exact active owned menu.
    /// Different menus require an explicit close first. GMCM/title/unrelated parents are never replaced.</summary>
    public bool CanOpenAsActiveMenu(string menuId)
        => !_disposed && !_clearing && !_opening && Admission(menuId) != StardewUiMenuAdmission.Refuse;

    private StardewUiMenuAdmission Admission(string menuId)
        => StardewUiMenuAdmissionPolicy.Decide(Context.IsWorldReady, Context.IsPlayerFree,
            Game1.activeClickableMenu, Get(menuId)?.Menu);

    public StardewUiMenuHandle? OpenAsActiveMenu(string menuId)
    {
        ArgumentNullException.ThrowIfNull(menuId);
        if (_disposed)
            throw new ObjectDisposedException(nameof(StardewUiMenuHost));
        if (_clearing || _opening)
            return null;

        var key = (Screen: Context.ScreenId, Id: menuId);
        var admission = Admission(menuId);
        if (admission == StardewUiMenuAdmission.Reuse)
            return Get(menuId);
        if (admission != StardewUiMenuAdmission.OpenNew)
            return null;

        _opening = true;
        var generation = _generation;
        try
        {
            // A stale detached handle is never reused. Dispose only that exact owned handle.
            if (_handles.TryGetValue(key, out var existing))
                existing.Dispose();
            if (_disposed || _clearing || generation != _generation || Context.ScreenId != key.Screen
                || Admission(menuId) != StardewUiMenuAdmission.OpenNew)
                return null;

            var handle = _host.CreateManagedMenu(menuId, removed =>
            {
                if (_handles.TryGetValue(key, out var current) && ReferenceEquals(current, removed))
                    _handles.Remove(key);
            });
            if (handle is null)
                return null;

            // Creation/configuration may run arbitrary callbacks. Recheck the world,
            // screen, host generation and active slot before installing anything.
            if (_disposed || _clearing || generation != _generation || Context.ScreenId != key.Screen
                || Admission(menuId) != StardewUiMenuAdmission.OpenNew)
            {
                handle.Dispose();
                return null;
            }
            _handles.Add(key, handle);
            try
            {
                Game1.activeClickableMenu = handle.Menu;
                if (!handle.IsDisposed && ReferenceEquals(Game1.activeClickableMenu, handle.Menu))
                    return handle;
                handle.Dispose();
                return null;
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
