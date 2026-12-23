using System;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace Mikew.NestCore.Helpers.Localization;

/// <summary>Menu-owned, screen-bound locale notification. Never recreates the editor or its draft.</summary>
public sealed class EditorLocaleWatch : IDisposable
{
    private readonly IGameLoopEvents _events;
    private readonly Func<string> _locale;
    private readonly Action _refresh;
    private readonly int _screen;
    private string _observed;
    private bool _disposed;
    private readonly IContentEvents? _content;
    private readonly Action? _refreshAssets;
    private bool _assetsPending;

    public EditorLocaleWatch(IGameLoopEvents events, Func<string> locale, Action refresh,
        IContentEvents? content = null, Action? refreshAssets = null)
    {
        _events = events;
        _locale = locale;
        _refresh = refresh;
        _screen = Context.ScreenId;
        _observed = locale();
        _events.UpdateTicking += OnTick;
        _content = content;
        _refreshAssets = refreshAssets;
        if (_content is not null) _content.AssetsInvalidated += OnAssetsInvalidated;
    }

    private void OnAssetsInvalidated(object? sender, AssetsInvalidatedEventArgs e)
    {
        if (!_disposed) _assetsPending = true;
    }

    private void OnTick(object? sender, UpdateTickingEventArgs e)
    {
        if (_disposed || Context.ScreenId != _screen) return;
        if (_assetsPending)
        {
            _assetsPending = false;
            _refreshAssets?.Invoke();
        }
        var locale = _locale();
        if (string.Equals(locale, _observed, StringComparison.OrdinalIgnoreCase)) return;
        _observed = locale;
        _refresh();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _events.UpdateTicking -= OnTick;
        if (_content is not null) _content.AssetsInvalidated -= OnAssetsInvalidated;
    }
}
