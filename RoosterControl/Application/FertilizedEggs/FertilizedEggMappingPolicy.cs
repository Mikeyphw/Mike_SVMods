using System;
using System.Text.RegularExpressions;

namespace RoosterControl.Application.FertilizedEggs;

/// <summary>Resolve an existing native mapping before selecting an available base for synthesis.</summary>
internal static class FertilizedEggMappingPolicy
{
    private static readonly Regex TrailingNumberRegex = new(@"^(.*?)(\d+)$", RegexOptions.Compiled);

    public static string GetSynthesizedFertilizedId(string baseEggId)
    {
        if (string.IsNullOrWhiteSpace(baseEggId))
            throw new ArgumentException("Base egg ID is required.", nameof(baseEggId));

        return baseEggId.EndsWith("_Fertilized", StringComparison.OrdinalIgnoreCase)
            ? baseEggId
            : $"{baseEggId}_Fertilized";
    }

    // A null BaseEggId means the existing object should be reused without cloning.
    public static (string FertilizedId, string? BaseEggId)? Resolve(
        string? existing, string? large, string? normal, Func<string, bool> exists)
    {
        if (!string.IsNullOrWhiteSpace(existing) && exists(existing))
            return (existing, null);

        foreach (var candidate in new[] { large, normal })
        {
            if (string.IsNullOrWhiteSpace(candidate))
                continue;

            var baseId = ResolveLargeEggIfNeeded(candidate, exists);
            if (!exists(baseId))
                continue;

            var fertId = GetSynthesizedFertilizedId(baseId);
            return (fertId, exists(fertId) ? null : baseId);
        }

        return null;
    }

    private static string ResolveLargeEggIfNeeded(string eggId, Func<string, bool> exists)
    {
        var match = TrailingNumberRegex.Match(eggId);
        if (!match.Success)
            return eggId;

        var id = match.Groups[2].Value;
        if (id is not ("176" or "180"))
            return eggId;

        var largeEggId = match.Groups[1].Value + (id == "176" ? "174" : "182");
        return exists(largeEggId) ? largeEggId : eggId;
    }
}
