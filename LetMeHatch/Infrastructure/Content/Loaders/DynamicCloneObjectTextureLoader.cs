using System;
using System.Collections.Generic;
using LetMeHatch.Core.ClonePipeline;
using LetMeHatch.Infrastructure.ClonePipeline;
using LetMeHatch.Core.Cloning;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using Mikew.NestCore.Helpers.Content;
using LetMeHatch.Infrastructure.Content;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Infrastructure.Content.Loaders;

/// <summary>
/// Dynamically generates per-clone 16x16 textures under <c>Mods/&lt;UniqueId&gt;/Objects/Clones/&lt;cloneId&gt;</c>.
/// </summary>
public sealed class DynamicCloneObjectTextureLoader : IAssetRequestHandler<ContentContext>, IContentHandlerDebugInfo
{
    private readonly string _prefixLower;
    private readonly int _prefixLen;

    // SMAPI owns the returned textures; keep only names for explicit invalidation.
    private static readonly CloneTextureInvalidationTracker LoadedAssets = new();

    public DynamicCloneObjectTextureLoader(string modUniqueId)
    {
        if (string.IsNullOrWhiteSpace(modUniqueId))
            throw new ArgumentException("Mod unique id must be non-empty.", nameof(modUniqueId));

        _prefixLower = CloneObjectTexturePolicy.AssetPrefix(modUniqueId).ToLowerInvariant();
        _prefixLen = _prefixLower.Length;
    }

    
    public int Order => (int)AssetLoadPriority.Exclusive;

    public bool StopAfterHandle => false;

    public bool IsMatch(AssetRequestedEventArgs e)
    {
        var nameLower = e.NameWithoutLocale.BaseName.ToLowerInvariant();
        return CanLoad(nameLower, e);
    }

    public bool ShouldApply(ContentContext context, AssetRequestedEventArgs e) => true;

    public void Handle(AssetRequestedEventArgs e, ContentContext context)
    {
        var nameLower = e.NameWithoutLocale.BaseName.ToLowerInvariant();
        Load(nameLower, e);
    }

    public string DebugHandles => "Mods/<UniqueId>/Objects/Clones/<cloneId>";

    public string DebugGates => "assetNameLower starts with mods/<uniqueid>/objects/clones/.";

    private bool CanLoad(string assetNameLower, AssetRequestedEventArgs e)
        => assetNameLower.Length > _prefixLen && assetNameLower.StartsWith(_prefixLower, StringComparison.Ordinal);

    private void Load(string assetNameLower, AssetRequestedEventArgs e)
    {
        var fullName = e.NameWithoutLocale.BaseName;
        if (fullName.Length <= _prefixLen)
            return;

        var cloneId = fullName.Substring(_prefixLen);

        e.LoadFrom(
            () =>
            {
                var texture = BuildTexture(cloneId);
                LoadedAssets.Track(fullName);
                return texture;
            },
            AssetLoadPriority.Exclusive
        );
    }

    public static void ClearCache()
        => LoadedAssets.Invalidate(
            name => ModEntry.HelperInstance.GameContent.InvalidateCache(name),
            (name, ex) => LogWarn($"Could not invalidate clone texture '{name}': {ex.Message}"));

    public static int CacheCount => LoadedAssets.Count;

    public static string[] GetCacheKeys(int maxKeys)
    {
        if (maxKeys <= 0) return Array.Empty<string>();
        var keys = LoadedAssets.GetNames();
        var count = Math.Min(maxKeys, keys.Length);
        var prefix = CloneObjectTexturePolicy.AssetPrefix(ModEntry.ModManifestInstance.UniqueID);
        var result = new string[count];
        for (var i = 0; i < count; i++)
            result[i] = keys[i][prefix.Length..];
        return result;
    }

    private static Texture2D BuildTexture(string cloneId)
    {
        if (Game1.objectData is null)
            return CreateTransparentTexture();
        Game1.objectData.TryGetValue(cloneId, out var cloneData);

        if (!CloneIdService.TryParseCloneId(cloneId, out var animalKey, out var originalItemId, out var suffix))
        {
            LogWarn($"Not a recognized clone id: {cloneId}. Using transparent fallback texture.");
            return CreateTransparentTexture();
        }

        if (!Game1.objectData.TryGetValue(originalItemId, out var originalData) || originalData is null)
        {
            LogWarn($"Original object not found: {originalItemId} (from clone {cloneId}). Using transparent fallback texture.");
            return CreateTransparentTexture();
        }

        var sourceTexture = LoadOriginalTextureWithFallback(originalData.Texture, cloneId, originalItemId);
        if (sourceTexture.Texture is null)
            return CreateTransparentTexture();
        var pixels = CropSprite(sourceTexture.Texture, originalData.SpriteIndex, cloneId, originalItemId);

        var mode = ModEntry.Config.DynamicCloneTintMode;
        if (!CloneObjectTexturePolicy.ShouldTint(ModEntry.Config.UseDynamicCloneTextures, mode,
            ModEntry.Config.ColorClonedMilk, suffix))
            return ToTexture(pixels);

        var tint = ResolveTint(cloneId, animalKey, originalItemId, cloneData, originalData);
        ApplyTintInPlace(pixels, tint, mode);
        return ToTexture(pixels);
    }

    private static (Texture2D? Texture, string Name) LoadOriginalTextureWithFallback(string? textureName, string cloneId, string originalItemId)
    {
        foreach (var candidate in CloneObjectTexturePolicy.TextureCandidates(textureName))
        {
            try
            {
                var texture = Game1.content.Load<Texture2D>(candidate);
                if (texture is not null)
                    return (texture, candidate);
            }
            catch (Exception ex)
            {
                LogTrace($"Failed loading texture candidate '{candidate}' for clone '{cloneId}' (original {originalItemId}): {ex.Message}");
            }
        }

        LogWarn(
            $"Failed to load texture '{textureName ?? "<null>"}' for clone '{cloneId}' (original {originalItemId}). " +
            "Falling back to transparent texture."
        );
        return (null, "<transparent fallback>");
    }

    internal static (string TextureName, string Crop) DescribeSource(ObjectData original, string cloneId, string originalItemId)
    {
        var source = LoadOriginalTextureWithFallback(original.Texture, cloneId, originalItemId);
        var crop = source.Texture is null ? null
            : CloneObjectTexturePolicy.Crop(source.Texture.Width, source.Texture.Height, original.SpriteIndex);
        return (source.Name, crop is { } rect ? $"{rect.X},{rect.Y},16,16 (index={rect.Index})" : "<none>");
    }

    private static Texture2D ToTexture(Color[] pixels)
    {
        // The initialized result transfers to the content manager when the factory returns.
        return TextureOwnership.Create(
            () => new Texture2D(Game1.graphics.GraphicsDevice, 16, 16),
            tex => tex.SetData(pixels));
    }

    private static Texture2D CreateTransparentTexture()
    {
        var pixels = new Color[16 * 16];
        return ToTexture(pixels);
    }

    private static Color ResolveTint(
        string cloneId,
        string animalKey,
        string originalItemId,
        ObjectData? cloneData,
        ObjectData originalData)
        => ResolveTintWithSource(cloneId, animalKey, originalItemId, cloneData, originalData).Tint;

    internal static (Color Tint, string Source) ResolveTintWithSource(
        string cloneId,
        string animalKey,
        string originalItemId,
        ObjectData? cloneData,
        ObjectData originalData)
    {
        Color? configColor = ModEntry.Config.EggColors_ColorObject.TryGetValue(originalItemId, out var cfgColor)
            && cfgColor != Color.Transparent ? cfgColor : null;
        var saved = ModEntry.CurrentAssetManager?.SavedColors;
        Color? savedColor = saved?.ItemColors is not null && saved.ItemColors.TryGetValue(animalKey, out var savedHex)
            ? ParseColor(savedHex) : null;
        return CloneObjectTexturePolicy.ResolveTint(configColor, savedColor, ParseColor(TryGetCloneHexColor(cloneData)),
            () => new ColorResolver().Resolve(new ColorResolutionContext(Key: cloneId, SeedKey: cloneId,
                ContextTags: cloneData?.ContextTags ?? originalData.ContextTags)));
    }

    private static string TryGetCloneHexColor(ObjectData? cloneData)
    {
        if (cloneData?.CustomFields is null)
            return string.Empty;

        return cloneData.CustomFields.TryGetValue("ClonedColor", out var v) ? (v ?? string.Empty) : string.Empty;
    }

    private static Color? ParseColor(string? hex)
        => CloneObjectTexturePolicy.ParseHex(hex) is { } rgb ? new Color(rgb.R, rgb.G, rgb.B) : null;

    private static Color[] CropSprite(Texture2D texture, int spriteIndex, string cloneId, string originalItemId)
    {
        const int tileSize = CloneObjectTexturePolicy.TileSize;
        var data = new Color[tileSize * tileSize];
        var crop = CloneObjectTexturePolicy.Crop(texture.Width, texture.Height, spriteIndex);
        if (crop is not { } rect)
        {
            LogWarn($"Source texture is too small for clone '{cloneId}' (original {originalItemId}).");
            return data;
        }

        if (rect.Index != spriteIndex)
            LogTrace($"Sprite index {spriteIndex} out of range for clone '{cloneId}' (original {originalItemId}); clamped to {rect.Index}.");

        texture.GetData(0, new Rectangle(rect.X, rect.Y, tileSize, tileSize), data, 0, data.Length);
        return data;
    }

    private static void LogWarn(string message)
    {
        ModEntry.MonitorInstance.Log($"[DynamicCloneObjectTextureLoader] {message}", LogLevel.Warn);
    }

    private static void LogTrace(string message)
    {
        ModEntry.MonitorInstance.Log($"[DynamicCloneObjectTextureLoader] {message}", LogLevel.Trace);
    }

    private static void ApplyTintInPlace(Color[] pixels, Color tint, DynamicCloneTintMode mode)
    {
        switch (mode)
        {
            case DynamicCloneTintMode.Grayscale:
                ApplyGrayscaleTintInPlace(pixels, tint);
                return;

            case DynamicCloneTintMode.Multiply:
                ApplyMultiplyTintInPlace(pixels, tint);
                return;

            case DynamicCloneTintMode.None:
            default:
                return;
        }
    }

    private static void ApplyGrayscaleTintInPlace(Color[] pixels, Color tint)
    {
        var tr = tint.R / 255f;
        var tg = tint.G / 255f;
        var tb = tint.B / 255f;

        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            if (p.A == 0)
                continue;

            var lum = (0.299f * p.R + 0.587f * p.G + 0.114f * p.B) / 255f;

            pixels[i] = new Color(
                (byte)(lum * tr * 255f),
                (byte)(lum * tg * 255f),
                (byte)(lum * tb * 255f),
                p.A
            );
        }
    }

    private static void ApplyMultiplyTintInPlace(Color[] pixels, Color tint)
    {
        var tr = tint.R / 255f;
        var tg = tint.G / 255f;
        var tb = tint.B / 255f;

        for (var i = 0; i < pixels.Length; i++)
        {
            var p = pixels[i];
            if (p.A == 0)
                continue;

            pixels[i] = new Color(
                (byte)Math.Clamp(p.R * tr, 0f, 255f),
                (byte)Math.Clamp(p.G * tg, 0f, 255f),
                (byte)Math.Clamp(p.B * tb, 0f, 255f),
                p.A
            );
        }
    }
}
