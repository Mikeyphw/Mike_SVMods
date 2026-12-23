using Mikew.NestCore.Helpers.Content;
using LetMeHatch.Core.Cloning;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.GameData.Objects;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Infrastructure.Content.Loaders;

/// <summary>Borrowed Color atlas and validated region. No source ownership transfers.</summary>
internal sealed record CloneObjectSpriteSource(Texture2D Texture, Rectangle Region, string Name, int Index)
{
    public static CloneObjectSpriteSource? Resolve(ObjectData data, bool clamp, Action<string> report)
    {
        foreach (var name in CloneObjectTexturePolicy.TextureCandidates(data.Texture))
        {
            try
            {
                var texture = Game1.content.Load<Texture2D>(name);
                if (texture is null || texture.IsDisposed || texture.Format != SurfaceFormat.Color)
                {
                    report($"Texture '{name}' unavailable or not a Color surface.");
                    continue;
                }
                var crop = CloneObjectTexturePolicy.Crop(texture.Width, texture.Height, data.SpriteIndex, clamp);
                if (crop is not { } rect)
                {
                    report($"Texture '{name}' has no valid complete tile for index {data.SpriteIndex}.");
                    continue;
                }
                if (rect.Index != data.SpriteIndex)
                    report($"Sprite index {data.SpriteIndex} clamped to {rect.Index} in '{name}'.");
                return new(texture, new Rectangle(rect.X, rect.Y, 16, 16), name, rect.Index);
            }
            catch (Exception ex) { report($"Texture '{name}' could not load: {ex.Message}"); }
        }
        report($"No valid object sprite for '{data.Texture ?? "<vanilla>"}' at index {data.SpriteIndex}.");
        return null;
    }

    public Color[] ReadPixels()
    {
        if (Texture.IsDisposed || Texture.Format != SurfaceFormat.Color ||
            !SpriteRegionPolicy.IsRegionValid(Texture.Width, Texture.Height, Region.X, Region.Y, Region.Width, Region.Height))
            throw new InvalidOperationException("Object sprite source is no longer valid.");
        var pixels = new Color[16 * 16];
        Texture.GetData(0, Region, pixels, 0, pixels.Length);
        return pixels;
    }

    public static void TintPixels(Color[] pixels, Color tint, DynamicCloneTintMode mode)
    {
        if (mode == DynamicCloneTintMode.None) return;
        for (int i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            var result = ClonePixelPolicy.Transform(p.R, p.G, p.B, p.A, tint.R, tint.G, tint.B, mode);
            pixels[i] = new Color(result.R, result.G, result.B, result.A);
        }
    }

    public static Texture2D Upload(Color[] pixels)
        => TextureOwnership.Create(() => new Texture2D(Game1.graphics.GraphicsDevice, 16, 16), texture => texture.SetData(pixels));
}
