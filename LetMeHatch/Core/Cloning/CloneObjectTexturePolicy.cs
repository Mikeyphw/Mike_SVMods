using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Core.Cloning;

/// <summary>Pure routing, crop and tint rules shared by the dynamic loader and its diagnostics.</summary>
public static class CloneObjectTexturePolicy
{
    public const int TileSize = 16;

    public static string AssetPrefix(string modId) => $"Mods/{modId}/Objects/Clones/";

    public static string AssetName(string modId, string cloneId) => AssetPrefix(modId) + cloneId;

    public static bool ShouldTint(bool enabled, DynamicCloneTintMode mode, bool colorMilk, string suffix)
        => enabled && (mode is DynamicCloneTintMode.Grayscale or DynamicCloneTintMode.Multiply)
            && (colorMilk || !suffix.EndsWith("Milk", StringComparison.OrdinalIgnoreCase));

    public static (T Tint, string Source) ResolveTint<T>(T? config, T? saved, T? custom, Func<T> fallback)
        where T : struct
        => config.HasValue ? (config.Value, "config.override")
            : saved.HasValue ? (saved.Value, "save.per_animal")
            : custom.HasValue ? (custom.Value, "clone.custom_field")
            : (fallback(), "context_tags");

    public static (byte R, byte G, byte B)? ParseHex(string? hex)
    {
        var value = hex?.Trim();
        if (value?.StartsWith("#", StringComparison.Ordinal) == true)
            value = value[1..];
        if (value is null || value.Length != 6 ||
            !uint.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            return null;
        return ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
    }

    public static IEnumerable<string> TextureCandidates(string? textureName)
    {
        if (string.IsNullOrWhiteSpace(textureName))
        {
            yield return "Maps/springobjects";
            yield return "Maps/SpringObjects";
            yield break;
        }

        // Game asset names, not filesystem paths. Never substitute vanilla for an invalid explicit name.
        textureName = textureName.Replace('\\', '/');
        if (!IsValidTextureName(textureName))
            yield break;
        yield return textureName;
        if (textureName.IndexOf('/') > 0 && !char.IsUpper(textureName[0]))
            yield return char.ToUpperInvariant(textureName[0]) + textureName[1..];
    }

    public static bool IsValidTextureName(string name)
        => !string.IsNullOrWhiteSpace(name) && !name.Any(c => char.IsControl(c) || c is ':' or '\\' or '*' or '?' or '"' or '<' or '>' or '|')
            && name.Split('/').All(segment => !string.IsNullOrWhiteSpace(segment) && segment != "." && segment != "..");

    // Clone-specific overrides are authoritative; old source-ID overrides remain compatible.
    public static T? SelectOverride<T>(T? clone, T? legacy) where T : struct => clone ?? legacy;

    public static (int X, int Y, int Index)? Crop(int width, int height, int index)
        => Crop(width, height, index, clamp: true);

    public static (int X, int Y, int Index)? Crop(int width, int height, int index, bool clamp)
    {
        var columns = width / TileSize;
        var rows = height / TileSize;
        if (columns <= 0 || rows <= 0)
            return null;

        if (!clamp && (index < 0 || (long)index >= (long)columns * rows)) return null;
        var clamped = (int)Math.Clamp((long)index, 0L, (long)columns * rows - 1);
        return (clamped % columns * TileSize, clamped / columns * TileSize, clamped);
    }
}
