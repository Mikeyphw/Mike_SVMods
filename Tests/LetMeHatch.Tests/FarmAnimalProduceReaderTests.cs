using LetMeHatch.Helpers;
using LetMeHatch.GameAssetManagement;
using StardewValley.GameData.FarmAnimals;
using Xunit;

namespace LetMeHatch.Tests;

public sealed class FarmAnimalProduceReaderTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void SparseAnimalsKeepAvailableProduceWithoutMutatingAsset(bool noNormal, bool noDeluxe)
    {
        var normal = new FarmAnimalProduce { ItemId = "176", Id = "normal" };
        var deluxe = new FarmAnimalProduce { ItemId = "174", Id = "deluxe" };
        var animal = new FarmAnimalData
        {
            ProduceItemIds = noNormal ? null : new() { normal },
            DeluxeProduceItemIds = noDeluxe ? null : new() { deluxe }
        };
        var beforeNormal = animal.ProduceItemIds;
        var beforeDeluxe = animal.DeluxeProduceItemIds;
        var expected = new List<FarmAnimalProduce>();
        if (!noNormal) expected.Add(normal);
        if (!noDeluxe) expected.Add(deluxe);

        Assert.Equal(expected, FarmAnimalProduceReader.All(animal).ToList());
        Assert.Same(beforeNormal, animal.ProduceItemIds);
        Assert.Same(beforeDeluxe, animal.DeluxeProduceItemIds);
    }

    [Fact]
    public void EditorScansDoNotThrowForMissingOrMalformedProduce()
    {
        var eggList = new EggListEditor(null!);
        var birthText = new BirthTextEditor(null!);
        var malformed = new List<FarmAnimalProduce>
        {
            null!, new() { ItemId = null! }, new() { ItemId = " " }
        };

        Assert.Empty(eggList.SearchProduces(null!));
        Assert.Empty(eggList.SearchProduces(malformed));
        Assert.False(birthText.CheckIfProduceEgg(null!));
        Assert.False(birthText.CheckIfProduceEgg(malformed));
    }

    [Fact]
    public void NullAndBlankEntriesDoNotPreventLaterAnimalsOrDeluxeItemsBeingRead()
    {
        var valid = new FarmAnimalProduce { ItemId = "174", Id = "valid" };
        var animals = new[]
        {
            new FarmAnimalData { ProduceItemIds = null, DeluxeProduceItemIds = null },
            new FarmAnimalData
            {
                ProduceItemIds = new() { null!, new() { ItemId = null! }, new() { ItemId = " " } },
                DeluxeProduceItemIds = new() { valid }
            }
        };

        Assert.Same(valid, Assert.Single(animals.SelectMany(FarmAnimalProduceReader.All)));
        Assert.Equal(3, animals[1].ProduceItemIds.Count);
        Assert.Same(valid, animals[1].DeluxeProduceItemIds[0]);
    }
}
