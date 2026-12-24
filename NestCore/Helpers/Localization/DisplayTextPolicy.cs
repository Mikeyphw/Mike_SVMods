using System;
using System.Text.RegularExpressions;

namespace Mikew.NestCore.Helpers.Localization;

/// <summary>Game-independent guard for strings rendered immediately to players.</summary>
public static class DisplayTextPolicy
{
    private static readonly Regex UnresolvedGameToken = new(@"\[[A-Za-z][A-Za-z0-9_]*(?:\s+[^\]]*)?\]", RegexOptions.Compiled);
    private static readonly Regex PackTag = new(@"\{\{\s*i18n\s*:\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool HasPackToken(string? text)
        => text?.Contains("{{", StringComparison.Ordinal) == true;

    public static bool IsDisplayable(string? text)
        => !string.IsNullOrWhiteSpace(text) && !HasPackToken(text)
           && !UnresolvedGameToken.IsMatch(text)
           && !text.StartsWith("(no translation:", StringComparison.OrdinalIgnoreCase)
           && !text.StartsWith("[MISSING:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Parse the whole game string, including embedded tokens. Try alternate names before a safe label.</summary>
    public static string ResolveName(Func<string, string> parse, string fallback, params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate) || HasPackToken(candidate))
                continue;
            try
            {
                var resolved = candidate.Contains('[') ? parse(candidate) : candidate;
                if (IsDisplayable(resolved)) return resolved;
            }
            catch (Exception)
            {
                // Third-party data or a game content lookup may be unavailable during asset edits.
            }
        }
        return fallback;
    }

    /// <summary>Only resolve content pack i18n tags. Never execute arbitrary CP tokens or recurse into translations.</summary>
    public readonly record struct PackTextResolution(string? Text, bool UsedOriginal);

    public static PackTextResolution ResolvePackText(string? value, string? fallback, Func<string, string?> lookup)
    {
        if (!HasPackToken(value)) return new(value, false);
        var safeFallback = HasPackToken(fallback) ? null : fallback;
        var failed = false;
        var result = PackTag.Replace(value!, match =>
        {
            var key = match.Groups[1].Value.Trim();
            string? translated;
            try { translated = lookup(key); }
            catch (Exception) { translated = null; }
            if (string.IsNullOrWhiteSpace(translated) || HasPackToken(translated))
            {
                failed = true;
                return string.Empty;
            }
            return translated;
        });
        return failed || HasPackToken(result) || string.IsNullOrWhiteSpace(result)
            ? new(safeFallback, true) : new(result, false);
    }
}
