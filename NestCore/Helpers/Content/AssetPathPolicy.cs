using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Mikew.NestCore.Helpers.Content;

/// <summary>Platform-independent asset paths and case-preserving, root-relative disk resolution.</summary>
public static class AssetPathPolicy
{
    public static bool SafeSegment(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value is "." or ".." ||
            value.StartsWith(" ", StringComparison.Ordinal) || value.EndsWith(" ", StringComparison.Ordinal) ||
            value.EndsWith(".", StringComparison.Ordinal) ||
            value.Any(c => char.IsControl(c) || "/\\:*?\"<>|".Contains(c)))
            return false;
        var stem = value.Split('.')[0].ToUpperInvariant();
        return stem is not ("CON" or "PRN" or "AUX" or "NUL") &&
            !(stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                stem.StartsWith("LPT", StringComparison.Ordinal)) && stem[3] is >= '1' and <= '9');
    }

    public static bool TryNormalize(string? path, out string normalized)
    {
        normalized = path?.Replace('\\', '/') ?? string.Empty;
        if (normalized.Split('/').All(SafeSegment)) return true;
        normalized = string.Empty;
        return false;
    }

    /// <summary>Find exactly one matching spelling per path segment. Never follow child links.</summary>
    public static string? ResolveExisting(string root, string relativePath, bool directory = false)
    {
        if (!TryNormalize(relativePath, out var relative)) return null;
        try
        {
            var current = Path.GetFullPath(root);
            if (!Directory.Exists(current) || IsLink(current)) return null;
            var actual = new List<string>();
            foreach (var segment in relative.Split('/'))
            {
                if (!Directory.Exists(current)) return null;
                var matches = Directory.EnumerateFileSystemEntries(current)
                    .Where(p => StringComparer.OrdinalIgnoreCase.Equals(Path.GetFileName(p), segment))
                    .Take(2).ToArray();
                if (matches.Length != 1 || IsLink(matches[0])) return null;
                current = matches[0];
                actual.Add(Path.GetFileName(current));
            }
            return (directory ? Directory.Exists(current) : File.Exists(current))
                ? string.Join("/", actual) : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (ArgumentException) { return null; }
    }

    private static bool IsLink(string path)
        => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    public static bool IsPrefixOf(string prefix, string name)
        => TryNormalize(prefix, out var p) && TryNormalize(name, out var n) &&
            (StringComparer.OrdinalIgnoreCase.Equals(p, n) ||
                n.StartsWith(p + "/", StringComparison.OrdinalIgnoreCase));
}
