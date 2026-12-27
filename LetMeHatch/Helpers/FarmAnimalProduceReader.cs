using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.FarmAnimals;

namespace LetMeHatch.Helpers;

/// <summary>Read sparse farm-animal produce without modifying the source asset.</summary>
public static class FarmAnimalProduceReader
{
    public static IEnumerable<FarmAnimalProduce> Valid(IEnumerable<FarmAnimalProduce>? entries)
        => (entries ?? Enumerable.Empty<FarmAnimalProduce>())
            .Where(entry => entry is not null && !string.IsNullOrWhiteSpace(entry.ItemId));

    public static IEnumerable<FarmAnimalProduce> All(FarmAnimalData animal)
        => Valid(animal.ProduceItemIds).Concat(Valid(animal.DeluxeProduceItemIds));
}
