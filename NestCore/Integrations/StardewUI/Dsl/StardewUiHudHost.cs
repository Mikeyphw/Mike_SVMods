using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Owns one drawable per logical ID and local screen.</summary>
public sealed class StardewUiHudHost : IDisposable
{
    private readonly IModHelper _helper;
    private readonly StardewUiHost _host;
    private readonly Dictionary<(int Screen, string Id), StardewUiHudHandle> _handles = new();
    private readonly HashSet<(int Screen, string Id)> _creating = new();
    private bool _disposed;
    private bool _clearing;
    private int _generation;

    public StardewUiHudHost(IModHelper helper, StardewUiHost host)
    {
        _helper = helper ?? throw new ArgumentNullException(nameof(helper));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _helper.Events.Display.RenderedHud += OnRenderedHud;
        _helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        _helper.Events.GameLoop.SaveLoaded += OnSaveLoaded;
    }

    /// <summary>Repeated Show replaces the position provider, not the drawable.</summary>
    public StardewUiHudHandle? Show(string hudId, Func<Vector2> getPosition)
    {
        ArgumentNullException.ThrowIfNull(getPosition);
        return ShowCore(hudId, _ => getPosition());
    }

    /// <summary>Uses measured size and the current UI viewport at render time.
    /// The first draw may occur before StardewUI has measured the drawable.</summary>
    public StardewUiHudHandle? ShowAnchored(string hudId, Vector2 anchor, Vector2 offset)
        => ShowCore(hudId, handle =>
        {
            var size = handle.Drawable.ActualSize;
            var viewport = Game1.uiViewport;
            return new Vector2((viewport.Width - size.X) * anchor.X,
                (viewport.Height - size.Y) * anchor.Y) + offset;
        });

    private StardewUiHudHandle? ShowCore(string hudId, Func<StardewUiHudHandle, Vector2> position)
    {
        ArgumentNullException.ThrowIfNull(hudId);
        if (_disposed)
            throw new ObjectDisposedException(nameof(StardewUiHudHost));
        if (_clearing)
            return null;
        var key = (Context.ScreenId, hudId);
        if (_handles.TryGetValue(key, out var existing))
        {
            existing.SetPosition(() => position(existing));
            return existing;
        }
        if (!_creating.Add(key))
            return null;
        var generation = _generation;
        global::StardewUI.Framework.IViewDrawable? drawable;
        try { drawable = _host.CreateHud(hudId); }
        finally { _creating.Remove(key); }
        if (drawable is null)
            return null;
        if (_disposed || _clearing || generation != _generation || _handles.ContainsKey(key))
        {
            drawable.Dispose();
            return Get(hudId);
        }
        StardewUiHudHandle? handle = null;
        handle = new StardewUiHudHandle(drawable, () => position(handle!), removed =>
        {
            if (_handles.TryGetValue(key, out var current) && ReferenceEquals(current, removed))
                _handles.Remove(key);
        });
        _handles.Add(key, handle);
        return handle;
    }

    public StardewUiHudHandle? Get(string hudId)
        => _handles.TryGetValue((Context.ScreenId, hudId), out var handle) ? handle : null;
    public bool IsShown(string hudId) => Get(hudId) is not null;
    public void Hide(string hudId) => Get(hudId)?.Dispose();

    /// <summary>Clears every screen, even when individual disposals fail.</summary>
    public void HideAll()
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

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e) => HideAll();
    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e) => HideAll();

    private void OnRenderedHud(object? sender, RenderedHudEventArgs e)
    {
        if (_disposed)
            return;
        foreach (var pair in _handles.ToArray())
            if (pair.Key.Screen == Context.ScreenId)
                StardewUiCleanup.Run(() => pair.Value.Draw(e.SpriteBatch));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        try
        {
            _helper.Events.Display.RenderedHud -= OnRenderedHud;
            _helper.Events.GameLoop.ReturnedToTitle -= OnReturnedToTitle;
            _helper.Events.GameLoop.SaveLoaded -= OnSaveLoaded;
        }
        finally { HideAll(); }
    }
}
