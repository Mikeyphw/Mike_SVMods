using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Mikew.NestCore.Helpers.Content;

/// <summary>Non-owning texture-region validation. Never allocates, modifies or disposes a texture.</summary>
public static class BorrowedSpritePreview
{
    public static Tuple<Texture2D, Rectangle>? Create(Texture2D? texture, Rectangle region)
    {
        if (texture is null || texture.IsDisposed) return null;
        try
        {
            return SpriteRegionPolicy.IsRegionValid(texture.Width, texture.Height,
                region.X, region.Y, region.Width, region.Height) &&
                region.Width <= 4096 && region.Height <= 4096
                ? Tuple.Create(texture, region) : null;
        }
        catch (ObjectDisposedException) { return null; }
    }
}
