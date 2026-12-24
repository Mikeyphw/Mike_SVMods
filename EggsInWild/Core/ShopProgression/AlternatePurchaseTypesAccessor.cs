using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.FarmAnimals;

namespace EggsInWild.Core.ShopProgression;

/// <summary>Read and edit the live alternate-purchase entries in the game data.</summary>
public static class AlternatePurchaseTypesAccessor
{
    public sealed record AltEntry(AlternatePurchaseAnimals AltObject, IList<string> AnimalIds, string? Id, string? Condition);

    public static IReadOnlyList<AltEntry> Read(FarmAnimalData parent)
    {
        var result = new List<AltEntry>();
        if (parent?.AlternatePurchaseTypes is null)
            return result;

        foreach (var alt in parent.AlternatePurchaseTypes)
        {
            if (alt?.AnimalIds is null)
                continue;
            result.Add(new AltEntry(alt, alt.AnimalIds, alt.Id, alt.Condition));
        }
        return result;
    }

    public static void RemoveAnimalIds(FarmAnimalData parent, ISet<string> idsToRemove)
    {
        if (idsToRemove is null || idsToRemove.Count == 0)
            return;

        foreach (var entry in Read(parent))
            for (var i = entry.AnimalIds.Count - 1; i >= 0; i--)
                if (entry.AnimalIds[i] is string id && idsToRemove.Contains(id))
                    entry.AnimalIds.RemoveAt(i);
    }

    public static bool ContainsAnimalId(FarmAnimalData parent, string childId)
        => !string.IsNullOrWhiteSpace(childId)
            && Read(parent).Any(entry => entry.AnimalIds.Any(id => string.Equals(id, childId, StringComparison.OrdinalIgnoreCase)));

    public static void SetCondition(AltEntry entry, string? condition)
    {
        if (entry is not null)
            entry.AltObject.Condition = condition;
    }

    public static void SetId(AltEntry entry, string? id)
    {
        if (entry is not null)
            entry.AltObject.Id = id;
    }

    public static bool TryInsertAfter(FarmAnimalData parent, AltEntry existing,
        IEnumerable<string> animalIds, string? id, string? condition)
    {
        if (parent?.AlternatePurchaseTypes is not { } list || existing is null)
            return false;

        var created = new AlternatePurchaseAnimals
        {
            AnimalIds = animalIds.Where(value => !string.IsNullOrWhiteSpace(value)).ToList(),
            Id = id,
            Condition = condition,
        };
        var index = list.FindIndex(item => ReferenceEquals(item, existing.AltObject));
        if (index < 0)
            list.Add(created);
        else
            list.Insert(index + 1, created);
        return true;
    }

    public static bool TryRemoveAlternate(FarmAnimalData parent, AltEntry entry)
    {
        if (parent?.AlternatePurchaseTypes is not { } list || entry is null)
            return false;

        var index = list.FindIndex(item => ReferenceEquals(item, entry.AltObject));
        if (index < 0)
            return false;
        list.RemoveAt(index);
        return true;
    }
}
