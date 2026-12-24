using System;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewUI.Framework;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Owns a drawable; a disposed handle cannot be repositioned or rendered.</summary>
public sealed class StardewUiHudHandle : IDisposable
{
    private Action<StardewUiHudHandle>? _onDisposed;
    private Func<Vector2> _getPosition;
    private readonly int _screen = Context.ScreenId;
    public bool IsDisposed { get; private set; }
    public IViewDrawable Drawable { get; }
    public Func<Vector2> GetPosition => _getPosition;

    internal StardewUiHudHandle(IViewDrawable drawable, Func<Vector2> getPosition,
        Action<StardewUiHudHandle>? onDisposed = null)
    {
        Drawable = drawable ?? throw new ArgumentNullException(nameof(drawable));
        _getPosition = getPosition ?? throw new ArgumentNullException(nameof(getPosition));
        _onDisposed = onDisposed;
    }

    public void SetPosition(Func<Vector2> getPosition)
    {
        ArgumentNullException.ThrowIfNull(getPosition);
        if (IsDisposed)
            throw new ObjectDisposedException(nameof(StardewUiHudHandle));
        if (Context.ScreenId != _screen) throw new InvalidOperationException("HUD belongs to another screen.");
        _getPosition = getPosition;
    }

    public void Draw(Microsoft.Xna.Framework.Graphics.SpriteBatch b)
    {
        if (!IsDisposed && Context.ScreenId == _screen)
        {
            var position = _getPosition();
            if (!IsDisposed && Context.ScreenId == _screen)
                Drawable.Draw(b, position);
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        _getPosition = static () => Vector2.Zero;
        var remove = _onDisposed;
        _onDisposed = null;
        try { remove?.Invoke(this); }
        finally { Drawable.Dispose(); }
    }
}
