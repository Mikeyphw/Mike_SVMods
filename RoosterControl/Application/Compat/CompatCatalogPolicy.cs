using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RoosterControl.Application.Compat;

/// <summary>Game-independent catalog normalization and per-save selection repair.</summary>
internal static class CompatCatalogPolicy
{
    public static readonly IReadOnlyList<EggKind> ManagedEggKinds = new[]
    {
        EggKind.BrownEgg,
        EggKind.LargeBrownEgg,
        EggKind.WhiteEgg,
        EggKind.LargeWhiteEgg,
        EggKind.VoidEgg,
        EggKind.GoldEgg,
        EggKind.LargeVoidEgg,
        EggKind.LargeGoldEgg,
        EggKind.BlueEgg,
        EggKind.LargeBlueEgg,
        EggKind.RoosterEgg,
    };

    // These four vanilla reference slots are optional extensions, not mandatory
    // game data. Match the exact built-in identity, never an arbitrary custom ref.
    public static bool IsExpectedUnavailableFallback(EggSourceDef source, bool animalExists, bool slotAbsent)
    {
        if (!animalExists || !slotAbsent || !string.IsNullOrWhiteSpace(source.ModId)
            || !string.IsNullOrWhiteSpace(source.ItemId)
            || source.FarmAnimalRef is not { List: EggSourceRefList.EggItemIds } reference)
            return false;

        return (source.EggKind, source.SourceId, reference.FarmAnimalKey, reference.Index) switch
        {
            (EggKind.BlueEgg, "farmanimal:blue-chicken:egg0", "Blue Chicken", 0) => true,
            (EggKind.LargeBlueEgg, "farmanimal:blue-chicken:egg1", "Blue Chicken", 1) => true,
            (EggKind.LargeVoidEgg, "farmanimal:void-chicken:egg1", "Void Chicken", 1) => true,
            (EggKind.LargeGoldEgg, "farmanimal:golden-chicken:egg1", "Golden Chicken", 1) => true,
            _ => false
        };
    }

    public static bool IsUnavailableOptionalSelection(EggKind kind, string? selectedId,
        IEnumerable<EggSourceDef> activeSources, Func<EggSourceDef, bool> expectedUnavailable)
        => string.IsNullOrWhiteSpace(selectedId)
            && kind is (EggKind.BlueEgg or EggKind.LargeBlueEgg or EggKind.LargeVoidEgg
                or EggKind.LargeGoldEgg or EggKind.RoosterEgg)
            && activeSources.All(expectedUnavailable);

    public static bool NormalizeState(CompatSelectionState state)
    {
        var changed = false;

        if (state.SelectedEggSources is null)
        {
            state.SelectedEggSources = new Dictionary<EggKind, string>();
            changed = true;
        }
        else
        {
            foreach (var unsupported in state.SelectedEggSources.Keys.Except(ManagedEggKinds).ToList())
            {
                state.SelectedEggSources.Remove(unsupported);
                changed = true;
            }
        }

        if (state.EnabledRoosterSources is null)
        {
            state.EnabledRoosterSources = new List<string>();
            changed = true;
        }

        return changed;
    }


    public static EggSourcesCatalog NormalizeEggCatalog(EggSourcesCatalog? catalog, IEnumerable<EggSourceDef> defaults, Func<string?, bool> isModInstalled)
    {
        catalog ??= new EggSourcesCatalog();

        var sources = defaults.ToList();

        if (catalog.Sources is not null)
            sources.AddRange(catalog.Sources);

        if (catalog.Eggs is not null)
        {
            foreach (var group in catalog.Eggs)
            {
                if (group is null)
                    continue;
                foreach (var egg in group.Eggs ?? new List<EggSourceOptionDef>())
                {
                    if (egg is null)
                        continue;
                    sources.Add(new EggSourceDef
                    {
                        SourceId = egg.SourceId,
                        ModId = egg.ModId,
                        DisplayName = egg.DisplayName,
                        EggKind = group.EggKind,
                        ItemId = egg.ItemId,
                        FarmAnimalRef = egg.FarmAnimalRef
                    });
                }
            }
        }

        var normalized = sources
            .Where(s => s is not null && ManagedEggKinds.Contains(s.EggKind) && HasValidReference(s))
            .Where(s => isModInstalled(s.ModId))
            .Select(NormalizeEggSource)
            .Where(s => !string.IsNullOrWhiteSpace(s.SourceId))
            .GroupBy(s => $"{s.EggKind}|{s.SourceId}", StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(s => s.EggKind)
            .ThenBy(s => s.SourceId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new EggSourcesCatalog
        {
            SchemaVersion = Math.Max(catalog.SchemaVersion, 2),
            Sources = normalized
        };
    }

    public static RoosterSourcesCatalog NormalizeRoosterCatalog(RoosterSourcesCatalog? catalog, IEnumerable<RoosterSourceDef> defaults, Func<string?, bool> isModInstalled)
    {
        catalog ??= new RoosterSourcesCatalog();

        var sources = defaults.ToList();
        if (catalog.Sources is not null)
            sources.AddRange(catalog.Sources);

        var normalized = sources
            .Where(s => s is not null && isModInstalled(s.ModId))
            .Select(NormalizeRoosterSource)
            .Where(s => s.FarmAnimalKeys.Count > 0)
            .Where(s => !string.IsNullOrWhiteSpace(s.SourceId))
            .GroupBy(s => s.SourceId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(s => s.SourceId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new RoosterSourcesCatalog
        {
            SchemaVersion = Math.Max(catalog.SchemaVersion, 2),
            Sources = normalized
        };
    }

    private static bool HasValidReference(EggSourceDef source)
    {
        var hasItem = !string.IsNullOrWhiteSpace(source.ItemId);
        var reference = source.FarmAnimalRef;
        return hasItem
            ? reference is null
            : reference is not null && !string.IsNullOrWhiteSpace(reference.FarmAnimalKey)
                && reference.Index >= 0 && Enum.IsDefined(typeof(EggSourceRefList), reference.List);
    }

    private static EggSourceDef NormalizeEggSource(EggSourceDef source)
        => source with
        {
            SourceId = NormalizeEggSourceId(source),
            DisplayName = NormalizeDisplayName(source.DisplayName, source.ModId, source.ItemId, source.FarmAnimalRef)
        };

    private static RoosterSourceDef NormalizeRoosterSource(RoosterSourceDef source)
        => source with
        {
            SourceId = NormalizeRoosterSourceId(source),
            DisplayName = NormalizeDisplayName(source.DisplayName, source.ModId, null, null),
            FarmAnimalKeys = (source.FarmAnimalKeys ?? new List<RoosterFarmAnimalKeyDef>())
                .Where(k => k is not null && !string.IsNullOrWhiteSpace(k.Key)
                    && Enum.IsDefined(typeof(BreedingRole), k.BreedingRole)
                    && Enum.IsDefined(typeof(EggLayerRole), k.EggLayerRole))
                .Select(k => k with { Key = k.Key.Trim() }).ToList()
        };

    private static string NormalizeDisplayName(string? displayName, string? modId, string? itemId, FarmAnimalEggRef? farmAnimalRef)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
            return displayName.Trim();

        if (!string.IsNullOrWhiteSpace(itemId))
            return itemId.Trim();

        if (farmAnimalRef is not null)
            return $"{farmAnimalRef.FarmAnimalKey} ({farmAnimalRef.List}[{farmAnimalRef.Index}])";

        if (!string.IsNullOrWhiteSpace(modId))
            return modId.Trim();

        return "Unknown";
    }

    private static string NormalizeEggSourceId(EggSourceDef source)
    {
        if (!string.IsNullOrWhiteSpace(source.SourceId))
            return source.SourceId.Trim();

        if (source.FarmAnimalRef is not null)
        {
            var listAlias = source.FarmAnimalRef.List switch
            {
                EggSourceRefList.EggItemIds => $"egg{source.FarmAnimalRef.Index}",
                EggSourceRefList.ProduceItemIds => $"produce{source.FarmAnimalRef.Index}",
                EggSourceRefList.DeluxeProduceItemIds => $"deluxe{source.FarmAnimalRef.Index}",
                _ => $"{source.FarmAnimalRef.List}:{source.FarmAnimalRef.Index}"
            };

            return $"farmanimal:{Slugify(source.FarmAnimalRef.FarmAnimalKey)}:{listAlias}";
        }

        var modSegment = !string.IsNullOrWhiteSpace(source.ModId)
            ? Slugify(source.ModId)
            : "vanilla";
        var itemSegment = !string.IsNullOrWhiteSpace(source.ItemId)
            ? Slugify(source.ItemId)
            : "unknown";

        return $"{modSegment}:{itemSegment}";
    }

    private static string NormalizeRoosterSourceId(RoosterSourceDef source)
    {
        if (!string.IsNullOrWhiteSpace(source.SourceId))
            return source.SourceId.Trim();

        if (!string.IsNullOrWhiteSpace(source.ModId))
            return source.ModId.Trim();

        if (!string.IsNullOrWhiteSpace(source.DisplayName))
            return Slugify(source.DisplayName);

        return "provider";
    }

    private static string Slugify(string value)
    {
        var slug = Regex.Replace(value.Trim().ToLowerInvariant(), @"[^a-z0-9._-]+", "-");
        return slug.Trim('-');
    }

    public static bool RepairEggSelections(CompatSelectionState state, EggSourcesCatalog catalog, Func<EggSourceDef, bool> isValid, ICollection<string>? notes)
    {
        var changed = false;

        foreach (var kind in ManagedEggKinds)
        {
            var options = catalog.Sources
                .Where(s => s.EggKind == kind && !string.IsNullOrWhiteSpace(s.SourceId) && isValid(s))
                .OrderBy(s => s.SourceId, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (options.Count == 0)
            {
                if (state.SelectedEggSources.TryGetValue(kind, out var existing))
                {
                    state.SelectedEggSources.Remove(kind);
                    notes?.Add($"EggKind {kind}: '{existing}' removed (no valid sources available)");
                    changed = true;
                }

                continue;
            }

            if (!state.SelectedEggSources.TryGetValue(kind, out var selected) || string.IsNullOrWhiteSpace(selected))
            {
                state.SelectedEggSources[kind] = options[0].SourceId;
                notes?.Add($"EggKind {kind}: (unset) -> '{options[0].SourceId}'");
                changed = true;
                continue;
            }

            var match = options.FirstOrDefault(o => o.SourceId.Equals(selected.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                state.SelectedEggSources[kind] = options[0].SourceId;
                notes?.Add($"EggKind {kind}: '{selected}' invalid -> '{options[0].SourceId}'");
                changed = true;
            }
            else if (!string.Equals(selected, match.SourceId, StringComparison.Ordinal))
            {
                state.SelectedEggSources[kind] = match.SourceId;
                changed = true;
            }
        }

        return changed;
    }


    public static bool RepairRoosterSelections(CompatSelectionState state, RoosterSourcesCatalog catalog, ICollection<string>? notes)
    {
        var changed = false;

        var allSourceIds = catalog.Sources
            .Select(s => s.SourceId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Default behavior: enable all providers so multiple rooster mods can coexist.
        if (state.EnabledRoosterSources is null)
        {
            state.EnabledRoosterSources = allSourceIds.ToList();
            notes?.Add(allSourceIds.Count == 0
                ? "Rooster providers: (unset) -> (none available)"
                : $"Rooster providers: (unset) -> all ({allSourceIds.Count})");
            return true;
        }

        if (state.EnabledRoosterSources.Count == 0)
        {
            if (allSourceIds.Count == 0)
                return false; // nothing to enable

            state.EnabledRoosterSources = allSourceIds.ToList();
            notes?.Add($"Rooster providers: empty -> all ({allSourceIds.Count})");
            return true;
        }

        var before = state.EnabledRoosterSources
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var cleaned = allSourceIds
            .Where(id => before.Contains(id, StringComparer.OrdinalIgnoreCase))
            .ToList();

        var removed = before.Except(cleaned, StringComparer.OrdinalIgnoreCase).ToList();

        if (removed.Count > 0)
        {
            notes?.Add($"Rooster providers: removed invalid ids [{string.Join(", ", removed)}]");
            changed = true;
        }

        if (!cleaned.SequenceEqual(state.EnabledRoosterSources, StringComparer.Ordinal))
        {
            state.EnabledRoosterSources = cleaned;
            changed = true;
        }

        // Ensure at least one enabled provider if any exist.
        if (state.EnabledRoosterSources.Count == 0 && allSourceIds.Count > 0)
        {
            state.EnabledRoosterSources = allSourceIds.ToList();
            notes?.Add($"Rooster providers: empty -> all ({allSourceIds.Count})");
            changed = true;
        }

        return changed;
    }


}
