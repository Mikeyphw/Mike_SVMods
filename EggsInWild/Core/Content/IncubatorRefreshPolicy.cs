namespace EggsInWild.Core.Content;

/// <summary>Only changes to the effective fern requirement or progression eligibility affect
/// the incubator sprite; a new save forces reconciliation with the base asset.</summary>
public sealed class IncubatorRefreshPolicy
{
    private (bool Eligible, bool NeedsFern)? _previous;

    public bool Observe(bool eligible, bool needsFern, bool force = false)
    {
        var current = (eligible, needsFern);
        if (!force && _previous == current) return false;
        _previous = current;
        return true;
    }

    public void Reset() => _previous = null;

    public static string TextureName(string modId) => $"Mods/{modId}/bigcraftables/wildeggincubator";

    public static IEnumerable<string> Targets(string modId, bool includeRules)
    {
        yield return TextureName(modId);
        yield return "Data/BigCraftables";
        if (includeRules)
        {
            yield return "Data/CraftingRecipes";
            yield return "Data/Machines";
        }
    }
}
