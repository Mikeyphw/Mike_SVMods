using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Owns one drawable per logical ID, screen and save session.</summary>
public sealed class StardewUiHudHost : IDisposable
{
    private sealed class Slot : IDisposable
    {
        public readonly Dictionary<string, StardewUiHudHandle> Handles = new(StringComparer.Ordinal);
        public readonly HashSet<string> Creating = new(StringComparer.Ordinal);
        public long Generation;
        public bool Clearing;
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
    private readonly IModHelper _helper;
    private readonly StardewUiHost _host;
    private readonly ScreenUiSlots<Slot> _slots = new(() => new());
    private bool _disposed, _clearing;

    public StardewUiHudHost(IModHelper helper, StardewUiHost host)
    {
        _helper = helper;
        _host = host;
        helper.Events.Display.RenderedHud += OnRenderedHud;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
        helper.Events.GameLoop.UpdateTicked += OnTick;
    }

    public StardewUiHudHandle? Show(string hudId, Func<Vector2> getPosition, object? request = null)
    {
        ArgumentNullException.ThrowIfNull(getPosition);
        return ShowCore(hudId, _ => getPosition(), request);
    }

    public StardewUiHudHandle? ShowAnchored(string hudId, Vector2 anchor, Vector2 offset, object? request = null)
        => ShowCore(hudId, handle =>
        {
            var size = handle.Drawable.ActualSize;
            var viewport = Game1.uiViewport;
            return new Vector2((viewport.Width - size.X) * anchor.X,
                (viewport.Height - size.Y) * anchor.Y) + offset;
        }, request);

    private StardewUiHudHandle? ShowCore(string hudId, Func<StardewUiHudHandle, Vector2> position, object? request)
    {
        ArgumentNullException.ThrowIfNull(hudId);
        if (_disposed) throw new ObjectDisposedException(nameof(StardewUiHudHost));
        if (_clearing || !Context.IsWorldReady) return null;
        var slot = _slots.Current;
        if (slot.Clearing) return null;
        if (slot.Handles.TryGetValue(hudId, out var existing))
        {
            existing.SetPosition(() => position(existing));
            return existing;
        }
        if (!slot.Creating.Add(hudId)) return null;
        var generation = slot.Generation;
        var screen = Context.ScreenId;
        global::StardewUI.Framework.IViewDrawable? drawable;
        try { drawable = _host.CreateHud(hudId, request); }
        finally { slot.Creating.Remove(hudId); }
        if (drawable is null) return null;
        if (_disposed || _clearing || slot.Clearing || generation != slot.Generation ||
            Context.ScreenId != screen || !Context.IsWorldReady || !ReferenceEquals(_slots.Current, slot) ||
            slot.Handles.ContainsKey(hudId))
        {
            drawable.Dispose();
            return null;
        }
        StardewUiHudHandle? handle = null;
        handle = new StardewUiHudHandle(drawable, () => position(handle!), removed =>
        {
            if (slot.Handles.TryGetValue(hudId, out var current) && ReferenceEquals(current, removed))
                slot.Handles.Remove(hudId);
        });
        slot.Handles.Add(hudId, handle);
        return handle;
    }

    public StardewUiHudHandle? Get(string hudId)
        => !_disposed && !_clearing && _slots.Current.Handles.TryGetValue(hudId, out var handle) ? handle : null;
    public bool IsShown(string hudId) => Get(hudId) is not null;
    public void Hide(string hudId) => Get(hudId)?.Dispose();

    public void HideCurrentScreen()
    {
        if (!_disposed && !_clearing) _slots.Current.Dispose();
    }

    public void HideAll()
    {
        if (_clearing) return;
        _clearing = true;
        try { _slots.ClearAll(); }
        finally { _clearing = false; }
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e) => HideCurrentScreen();
    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e) => HideCurrentScreen();
    private void OnTick(object? sender, UpdateTickedEventArgs e)
    {
        if (!_disposed && !_clearing) _slots.SweepInactive();
    }
    private void OnRenderedHud(object? sender, RenderedHudEventArgs e)
    {
        if (_disposed || _clearing || !Context.IsWorldReady) return;
        foreach (var handle in _slots.Current.Handles.Values.ToArray())
            StardewUiCleanup.Run(() => handle.Draw(e.SpriteBatch));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _helper.Events.Display.RenderedHud -= OnRenderedHud;
        _helper.Events.GameLoop.ReturnedToTitle -= OnReturnedToTitle;
        _helper.Events.GameLoop.SaveLoaded -= OnSaveLoaded;
        _helper.Events.GameLoop.UpdateTicked -= OnTick;
        HideAll();
    }
}
