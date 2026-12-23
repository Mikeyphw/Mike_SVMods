using System;
using System.Collections.Generic;
using System.Linq;

namespace RoosterControl.Application.Compat;

/// <summary>Resolve a representative of the exact provider, never another provider's animal.</summary>
public static class ProviderPreviewPolicy
{
    public static RoosterSourceDef? FindProvider(IEnumerable<RoosterSourceDef> sources, string providerId)
    {
        var matches = sources.Where(s => string.Equals(s.SourceId, providerId,
            StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    public static T? Find<T>(IEnumerable<RoosterSourceDef> sources, string providerId,
        Func<string, T?> resolve) where T : class
    {
        var provider = FindProvider(sources, providerId);
        if (provider is null) return null;
        foreach (var key in provider.FarmAnimalKeys
            .Where(k => k.BreedingRole is BreedingRole.Male or BreedingRole.Both)
            .OrderBy(k => k.BreedingRole == BreedingRole.Male ? 0 : 1)
            .Select(k => k.Key).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct(StringComparer.Ordinal))
        {
            var preview = resolve(key);
            if (preview is not null) return preview;
        }
        return null;
    }
}
