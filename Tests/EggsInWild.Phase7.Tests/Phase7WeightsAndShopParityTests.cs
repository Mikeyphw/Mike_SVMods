using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley.GameData.FarmAnimals;
using StardewValley.GameData.Objects;
using EggsInWild.Application.AnimalNotes;
using EggsInWild.Core.ShopAnchors;
using EggsInWild.Core.ShopProgression;
using EggsInWild.Core.Weighting;
using EggsInWild.Infrastructure.Config;
using Xunit;

namespace EggsInWild.Phase7.Tests;

public sealed class Phase7WeightsAndShopParityTests
{
    [Fact]
    public void ShopAnchorIndex_BuildsAnchorListingPriceFromParentPurchasePrice()
    {
        var farmAnimals = new Dictionary<string, FarmAnimalData>(StringComparer.OrdinalIgnoreCase)
        {
            ["Parent"] = new FarmAnimalData { PurchasePrice = 100 },
            ["Child"] = new FarmAnimalData { PurchasePrice = -1 },
        };

        SetAlternatePurchaseChildIds(farmAnimals["Parent"], new[] { "Child" });

        var anchors = ShopAnchorIndex.Build(farmAnimals);

        Assert.True(anchors.TryGetAnchorListingPrice("Child", out var listing));
        Assert.Equal(200, listing);
    }

    [Fact]
    public void EconomyWeights_DecreaseAsEffectiveValueIncreases()
    {
        var farmAnimals = new Dictionary<string, FarmAnimalData>(StringComparer.OrdinalIgnoreCase)
        {
            ["Low"] = new FarmAnimalData { PurchasePrice = 100 },
            ["High"] = new FarmAnimalData { PurchasePrice = 5000 },
        };

        var anchors = ShopAnchorIndex.Empty;
        var objects = new Dictionary<string, ObjectData>(StringComparer.OrdinalIgnoreCase);

        var calc = new WeggEconomyWeightCalculator(farmAnimals, anchors, objects, _ => false);
        var weights = calc.ComputeWeights(new[] { "Low", "High" });

        Assert.True(weights["High"] < weights["Low"]);
    }

    [Fact]
    public void EffectiveValue_UsesProduceEstimate_WhenNotPurchasableAndNoAnchor()
    {
        var farmAnimals = new Dictionary<string, FarmAnimalData>(StringComparer.OrdinalIgnoreCase)
        {
            ["Producer"] = new FarmAnimalData { PurchasePrice = -1, SellPrice = 0 },
        };

        farmAnimals["Producer"].DaysToMature = 2;
        farmAnimals["Producer"].DaysToProduce = 1;
        farmAnimals["Producer"].ProduceItemIds = new() { new() { Id = "1000", ItemId = "1000" } };
        farmAnimals["Producer"].DeluxeProduceItemIds = new();

        var obj = new ObjectData { Price = 100 };
        var objects = new Dictionary<string, ObjectData>(StringComparer.OrdinalIgnoreCase)
        {
            ["1000"] = obj,
        };

        var calc = new EffectiveValueCalculator(farmAnimals, ShopAnchorIndex.Empty, objects);
        Assert.True(calc.TryComputeEffectiveValue("Producer", out var v));

        // horizon=7, daysToMature=2 => productiveDays=5, daysToProduce=1 => cycles=5, price=100 => 500
        Assert.Equal(500, (int)Math.Round(v));
    }

    [Fact]
    public void Weights_AreClampedToMedianBounds()
    {
        var farmAnimals = new Dictionary<string, FarmAnimalData>(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = new FarmAnimalData { PurchasePrice = 100 },
            ["B"] = new FarmAnimalData { PurchasePrice = 100 },
            ["Outlier"] = new FarmAnimalData { PurchasePrice = 1_000_000 },
        };

        var calc = new WeggEconomyWeightCalculator(farmAnimals, ShopAnchorIndex.Empty, new Dictionary<string, ObjectData>(StringComparer.OrdinalIgnoreCase), _ => false);
        var weights = calc.ComputeWeights(farmAnimals.Keys);

        // Median raw weight is for PurchasePrice=100 => effectiveValue=200.
        var medianRaw = RawWeightFromValue(effectiveValue: 200.0);
        var minClamp = medianRaw / WeggWeightingDefaults.CapLow;

        Assert.True(weights["Outlier"] >= minClamp);
    }

    [Fact]
    public void UnlockedPenalty_ReducesWeight()
    {
        var farmAnimals = new Dictionary<string, FarmAnimalData>(StringComparer.OrdinalIgnoreCase)
        {
            ["Locked"] = new FarmAnimalData { PurchasePrice = 1000 },
            ["Unlocked"] = new FarmAnimalData { PurchasePrice = 1000 },
        };

        var calc = new WeggEconomyWeightCalculator(farmAnimals, ShopAnchorIndex.Empty, new Dictionary<string, ObjectData>(StringComparer.OrdinalIgnoreCase), id => id == "Unlocked");
        var weights = calc.ComputeWeights(farmAnimals.Keys);

        Assert.True(weights["Unlocked"] < weights["Locked"]);
        Assert.Equal(weights["Locked"] * WeggWeightingDefaults.UnlockedFactor, weights["Unlocked"], precision: 10);
    }

    [Fact]
    public void ApplyLockedEdits_SetsPurchasePriceMinusOne_AndRemovesFromAlternatePurchaseTypes()
    {
        var config = new ModConfig { ProgressionMode = true };

        var parent = new FarmAnimalData { PurchasePrice = 100 };
        var variant = new FarmAnimalData { PurchasePrice = 50 };

        SetAlternatePurchaseChildIds(parent, new[] { "Variant" });

        var farmAnimals = new Dictionary<string, FarmAnimalData>(StringComparer.OrdinalIgnoreCase)
        {
            ["Parent"] = parent,
            ["Variant"] = variant,
        };

        var anchors = ShopAnchorIndex.Build(farmAnimals);
        Assert.True(AlternatePurchaseTypesAccessor.ContainsAnimalId(parent, "Variant"));

        FarmAnimalShopProgressionEdits.ApplyLockedEdits(
            config: config,
            managedAnimalIds: new[] { "Variant" },
            farmAnimals: farmAnimals,
            anchors: anchors);

        Assert.Equal(-1, farmAnimals["Variant"].PurchasePrice);
        Assert.False(AlternatePurchaseTypesAccessor.ContainsAnimalId(parent, "Variant"));
    }

    [Fact]
    public void LockedThenUnlockedEdits_RestoreVariantAndPreserveUnlockConditions()
    {
        var parent = new FarmAnimalData { PurchasePrice = 100 };
        var variant = new FarmAnimalData { PurchasePrice = 50, UnlockCondition = "PLAYER_LEVEL Current Farming 2" };
        SetAlternatePurchaseChildIds(parent, new[] { "Variant" });
        parent.AlternatePurchaseTypes[0].Condition = "PLAYER_LEVEL Current Farming 3";
        var animals = new Dictionary<string, FarmAnimalData> { ["Parent"] = parent, ["Variant"] = variant };
        var config = new ModConfig { ProgressionMode = true };
        var anchors = ShopAnchorIndex.Build(animals);
        var original = FarmAnimalShopProgressionEdits.Capture(animals);

        FarmAnimalShopProgressionEdits.ApplyLockedEdits(config, new[] { "Variant" }, animals, anchors);
        Assert.False(AlternatePurchaseTypesAccessor.ContainsAnimalId(parent, "Variant"));
        FarmAnimalShopProgressionEdits.ApplyUnlockedEdits(config, new[] { "Variant" }, animals, anchors, original);

        Assert.True(AlternatePurchaseTypesAccessor.ContainsAnimalId(parent, "Variant"));
        Assert.Equal(50, variant.PurchasePrice);
        Assert.Contains("PLAYER_LEVEL Current Farming 2", variant.UnlockCondition);
        Assert.Contains("PLAYER_LEVEL Current Farming 3", variant.UnlockCondition);
        Assert.Contains(AnimalNoteIds.NoteMailId("Variant"), variant.UnlockCondition);
    }

    private static double RawWeightFromValue(double effectiveValue)
    {
        var v = Math.Max(0.0, effectiveValue);
        var denom = Math.Pow(v + WeggWeightingDefaults.K, WeggWeightingDefaults.Alpha);
        return denom <= 0 || !double.IsFinite(denom) ? 0 : 1.0 / denom;
    }

    private static void SetAlternatePurchaseChildIds(FarmAnimalData parent, IReadOnlyList<string> childIds)
        => parent.AlternatePurchaseTypes = new()
        {
            new() { Id = "Phase7_Test_Alt", Condition = "", AnimalIds = childIds.ToList() },
        };

    [Fact]
    public void AlternateEdits_UpdateLiveFieldsAndPreserveOtherEntries()
    {
        var parent = new FarmAnimalData();
        SetAlternatePurchaseChildIds(parent, new[] { "A", "B" });
        var original = Assert.Single(AlternatePurchaseTypesAccessor.Read(parent));
        AlternatePurchaseTypesAccessor.SetCondition(original, "condition-a");
        AlternatePurchaseTypesAccessor.SetId(original, "original");
        Assert.True(AlternatePurchaseTypesAccessor.TryInsertAfter(parent, original, new[] { "C" }, "new", "condition-c"));
        AlternatePurchaseTypesAccessor.RemoveAnimalIds(parent, new HashSet<string> { "A" });

        var entries = AlternatePurchaseTypesAccessor.Read(parent);
        Assert.Equal(new[] { "original", "new" }, entries.Select(entry => entry.Id));
        Assert.Equal("condition-a", entries[0].Condition);
        Assert.Equal("B", Assert.Single(entries[0].AnimalIds));
        Assert.Equal("condition-c", entries[1].Condition);
        Assert.Equal("C", Assert.Single(entries[1].AnimalIds));
        Assert.True(AlternatePurchaseTypesAccessor.TryRemoveAlternate(parent, entries[0]));
        Assert.Equal("new", Assert.Single(AlternatePurchaseTypesAccessor.Read(parent)).Id);
    }
}
