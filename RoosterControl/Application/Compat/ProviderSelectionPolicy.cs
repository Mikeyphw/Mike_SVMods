using System;
using System.Collections.Generic;
using System.Linq;

namespace RoosterControl.Application.Compat;

/// <summary>UI-only tokens; persisted provider IDs are never rewritten or reserved.</summary>
internal static class ProviderSelectionPolicy
{
    public const string All = "__ALL__";
    public const string Keep = "__KEEP__";
    private const string Prefix = "provider:";
    private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

    public static string Single(string id) => Prefix + id;
    public static string? ProviderId(string value) =>
        value.StartsWith(Prefix, StringComparison.Ordinal) ? value.Substring(Prefix.Length) : null;

    public static string[] Catalog(IEnumerable<string> ids) =>
        ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(Comparer).OrderBy(id => id, Comparer).ToArray();

    public static bool Same(IEnumerable<string> left, IEnumerable<string> right) =>
        new HashSet<string>(left, Comparer).SetEquals(right);

    public static string Current(IEnumerable<string> enabled, IEnumerable<string> catalog)
    {
        var ids = Catalog(enabled);
        var known = Catalog(catalog);
        if (known.Length > 0 && Same(ids, known))
            return All;
        if (ids.Length == 1 && known.Contains(ids[0], Comparer))
            return Single(known.First(id => Comparer.Equals(id, ids[0])));
        return Keep;
    }

    public static bool TryResolve(string? value, IEnumerable<string> offered, IEnumerable<string> currentCatalog,
        IEnumerable<string> enabled, out string[] selection)
    {
        selection = enabled.ToArray();
        if (value is null || value == Keep)
            return true;
        var known = Catalog(currentCatalog);
        // Reject a stale selection, including all-mode against a changed catalog.
        if (known.Length == 0 || !Same(offered, known))
            return false;
        if (value == All)
        {
            selection = known;
            return true;
        }
        var id = ProviderId(value);
        var canonical = known.FirstOrDefault(k => Comparer.Equals(k, id));
        if (canonical is null)
            return false;
        selection = new[] { canonical };
        return true;
    }

    public static CompatSelectionState Copy(CompatSelectionState state) => new()
    {
        SchemaVersion = state.SchemaVersion,
        SelectedEggSources = new Dictionary<EggKind, string>(state.SelectedEggSources ?? new()),
        EnabledRoosterSources = new List<string>(state.EnabledRoosterSources ?? new())
    };

    // Persist the candidate once, then publish the new fields to the existing live object.
    // If the writer rejects or throws, the owner remains untouched.
    public static bool Commit(CompatSelectionState owner, CompatSelectionState candidate, Action<CompatSelectionState> write)
    {
        if (SameState(owner, candidate))
            return false;
        write(candidate);
        owner.SelectedEggSources = candidate.SelectedEggSources;
        owner.EnabledRoosterSources = candidate.EnabledRoosterSources;
        return true;
    }

    public static bool SameState(CompatSelectionState a, CompatSelectionState b) =>
        Same(a.EnabledRoosterSources, b.EnabledRoosterSources)
        && a.SelectedEggSources.Count == b.SelectedEggSources.Count
        && a.SelectedEggSources.All(pair => b.SelectedEggSources.TryGetValue(pair.Key, out var id)
            && Comparer.Equals(pair.Value, id));
}
