using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Manages independently fenced menu slots for each local screen.</summary>
public sealed class StardewUiMenuHost : IDisposable
{
    private sealed class Slot : IDisposable
    {
        public readonly Dictionary<string, StardewUiMenuHandle> Handles = new(StringComparer.Ordinal);
        public bool Opening, Clearing;
        public long Generation;
        public void Dispose()
        {
            if (Clearing) return;
            Clearing = true;
            Generation++;
            var snapshot = Handles.Values.ToArray();
            Handles.Clear();
            try { foreach (var handle in snapshot) StardewUiCleanup.Run(handle.Dispose); }
            finally { Clearing = false; }
        }
    }
    private readonly StardewUiHost _host;
    private readonly IGameLoopEvents _events;
    private readonly ScreenUiSlots<Slot> _slots = new(() => new());
    private bool _disposed, _clearing;

    internal StardewUiMenuHost(StardewUiHost host, IGameLoopEvents events)
    {
        _host = host;
        _events = events;
        events.UpdateTicked += OnTick;
        events.SaveLoaded += OnLoad;
        events.ReturnedToTitle += OnTitle;
    }

    public bool CanOpenAsActiveMenu(string menuId)
        => !_disposed && !_clearing && !_slots.Current.Clearing && !_slots.Current.Opening &&
            Admission(menuId) != StardewUiMenuAdmission.Refuse;

    private StardewUiMenuAdmission Admission(string menuId)
        => StardewUiMenuAdmissionPolicy.Decide(Context.IsWorldReady, Context.IsPlayerFree,
            Game1.activeClickableMenu, Get(menuId)?.Menu);

    public StardewUiMenuHandle? OpenAsActiveMenu(string menuId, object? request = null)
    {
        ArgumentNullException.ThrowIfNull(menuId);
        if (_disposed) throw new ObjectDisposedException(nameof(StardewUiMenuHost));
        var slot = _slots.Current;
        if (_clearing || slot.Clearing || slot.Opening) return null;
        var screen = Context.ScreenId;
        var admission = Admission(menuId);
        if (admission == StardewUiMenuAdmission.Reuse)
            return Get(menuId);
        if (admission != StardewUiMenuAdmission.OpenNew) return null;

        slot.Opening = true;
        var generation = slot.Generation;
        bool CanInstall() => !_disposed && !_clearing && !slot.Clearing &&
            generation == slot.Generation && Context.ScreenId == screen &&
            ReferenceEquals(_slots.Current, slot) && Admission(menuId) == StardewUiMenuAdmission.OpenNew;
        try
        {
            if (slot.Handles.TryGetValue(menuId, out var existing)) existing.Dispose();
            if (!CanInstall()) return null;

            var handle = _host.CreateManagedMenu(menuId, removed =>
            {
                if (slot.Handles.TryGetValue(menuId, out var current) && ReferenceEquals(current, removed))
                    slot.Handles.Remove(menuId);
            }, request);
            if (handle is null) return null;
            if (!CanInstall()) { handle.Dispose(); return null; }

            slot.Handles.Add(menuId, handle);
            try
            {
                Game1.activeClickableMenu = handle.Menu;
                if (!handle.IsDisposed && ReferenceEquals(Game1.activeClickableMenu, handle.Menu)) return handle;
                handle.Dispose();
                return null;
            }
            catch { handle.Dispose(); throw; }
        }
        finally { slot.Opening = false; }
    }

    public void CloseActiveIfOwned()
    {
        if (_disposed || _clearing) return;
        foreach (var handle in _slots.Current.Handles.Values.ToArray())
            if (ReferenceEquals(handle.Menu, Game1.activeClickableMenu)) { handle.Close(); return; }
    }

    public StardewUiMenuHandle? Get(string menuId)
        => !_disposed && !_clearing && _slots.Current.Handles.TryGetValue(menuId, out var handle) ? handle : null;
    public bool IsOpen(string menuId) => Get(menuId) is not null;

    public void DisposeCurrentScreen()
    {
        if (!_disposed && !_clearing) _slots.Current.Dispose();
    }

    private void OnLoad(object? sender, SaveLoadedEventArgs e) => DisposeCurrentScreen();
    private void OnTitle(object? sender, ReturnedToTitleEventArgs e) => DisposeCurrentScreen();

    private void OnTick(object? sender, UpdateTickedEventArgs e)
    {
        if (!_disposed && !_clearing) _slots.SweepInactive();
    }

    public void DisposeAll()
    {
        if (_clearing) return;
        _clearing = true;
        try { _slots.ClearAll(); }
        finally { _clearing = false; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _events.SaveLoaded -= OnLoad;
        _events.ReturnedToTitle -= OnTitle;
        _events.UpdateTicked -= OnTick;
        DisposeAll();
    }
}
