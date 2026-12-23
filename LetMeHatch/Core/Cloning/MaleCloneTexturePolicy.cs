using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Core.Cloning;

/// <summary>Exact virtual route and case-preserving pack file lookup; no game or GPU dependency.</summary>
public static class MaleCloneTexturePolicy
{
    public const string Prefix = "Animals/MaleClones/";
    public sealed record Route(string PackId, string FemaleKey, TextureType Type);
    public sealed record Layout(int FrameWidth, int FrameHeight, int ShopX, int ShopY, int ShopWidth, int ShopHeight);

    public static bool SafeSegment(string value) =>
        !string.IsNullOrWhiteSpace(value) && value != "." && value != ".."
        && !value.StartsWith(" ", StringComparison.Ordinal) && !IsDeviceName(value)
        && !value.EndsWith(".", StringComparison.Ordinal) && !value.EndsWith(" ", StringComparison.Ordinal)
        && !value.Any(c => char.IsControl(c) || "/\\:*?\"<>|".Contains(c));

    private static bool IsDeviceName(string value)
    {
        var stem = value.Split('.')[0].ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL"
            || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal)
                || stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] is >= '1' and <= '9');
    }

    public static bool TryParse(string asset, out Route? route)
    {
        route = null;
        if (!asset.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            return false;
        var parts = asset.Substring(Prefix.Length).Split('/');
        if (parts.Length != 3 || !parts.All(SafeSegment))
            return false;
        foreach (var type in Enum.GetValues<TextureType>())
        {
            if (!string.Equals(parts[2], type.ToString(), StringComparison.OrdinalIgnoreCase))
                continue;
            route = new(parts[0], parts[1], type);
            return true;
        }
        return false;
    }

    public static bool Matches(Route route, string pack, string female, TextureType type) =>
        type == route.Type && string.Equals(route.PackId, pack, StringComparison.OrdinalIgnoreCase)
        && string.Equals(route.FemaleKey, female, StringComparison.OrdinalIgnoreCase);

    public static bool IsVirtual(string? name) =>
        name?.Replace('\\', '/').StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) == true;

    public static string FileName(TextureType type) => type switch
    {
        TextureType.Adult => "Adult.png",
        TextureType.Baby => "Baby.png",
        TextureType.Harvested => "Harvested.png",
        TextureType.Shop => "shop.png",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    /// <summary>Find a unique case-insensitive match per component, retaining actual disk spelling.
    /// Reject links and ambiguity rather than choosing a different animal or escaping the pack.</summary>
    public static string? FindPackFile(string root, string femaleKey, TextureType type)
    {
        if (!SafeSegment(femaleKey))
            return null;
        var parts = new[] { "textures", femaleKey, FileName(type) };
        var actual = new List<string>();
        var current = Path.GetFullPath(root);
        if (!Directory.Exists(current) || IsLink(current))
            return null;
        foreach (var part in parts)
        {
            if (!Directory.Exists(current))
                return null;
            var matches = Directory.EnumerateFileSystemEntries(current)
                .Where(p => string.Equals(Path.GetFileName(p), part, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            if (matches.Length != 1 || IsLink(matches[0]))
                return null;
            current = matches[0];
            actual.Add(Path.GetFileName(current));
        }
        return File.Exists(current) ? string.Join("/", actual) : null;
    }

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    public static bool Fits(TextureType type, Layout layout, int width, int height)
    {
        if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
            return false;
        if (type == TextureType.Shop)
            return layout.ShopX >= 0 && layout.ShopY >= 0 && layout.ShopWidth > 0 && layout.ShopHeight > 0
                && (long)layout.ShopX + layout.ShopWidth <= width && (long)layout.ShopY + layout.ShopHeight <= height;
        return layout.FrameWidth > 0 && layout.FrameHeight > 0
            && width >= 4L * layout.FrameWidth && height >= 4L * layout.FrameHeight
            && width % layout.FrameWidth == 0 && height % layout.FrameHeight == 0;
    }

    public static (int Width, int Height) PlaceholderSize(TextureType type, Layout layout)
    {
        // Keep the fallback visible and large enough for common animal animation and shop regions.
        static int Bound(long n, int min) => (int)Math.Clamp(n, min, 1024);
        return type == TextureType.Shop
            ? (Bound((long)layout.ShopX + layout.ShopWidth, 32), Bound((long)layout.ShopY + layout.ShopHeight, 16))
            : (Bound(4L * layout.FrameWidth, 64), Bound(16L * layout.FrameHeight, 256));
    }
}
