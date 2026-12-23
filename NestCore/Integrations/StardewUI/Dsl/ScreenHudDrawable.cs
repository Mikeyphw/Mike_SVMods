using System;
using Mikew.NestCore.Helpers.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewUI.Framework;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

internal sealed class ScreenHudDrawable : IViewDrawable
{
    private readonly IViewDrawable _inner;
    private readonly UiDispatchSession _session;
    private bool _disposed;
    public ScreenHudDrawable(IViewDrawable inner, UiDispatchSession session) => (_inner, _session) = (inner, session);
    public Vector2 ActualSize => _session.IsOwner ? _inner.ActualSize : Vector2.Zero;
    public object? Context { get => _session.IsOwner ? _inner.Context : null; set { if (_session.IsOwner) _inner.Context = value; } }
    public Vector2? MaxSize { get => _session.IsOwner ? _inner.MaxSize : null; set { if (_session.IsOwner) _inner.MaxSize = value; } }
    public void Draw(SpriteBatch b, Vector2 position)
    {
        if (_session.IsOwner) _inner.Draw(b, position);
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _session.Dispose();
        _inner.Dispose();
    }
}
