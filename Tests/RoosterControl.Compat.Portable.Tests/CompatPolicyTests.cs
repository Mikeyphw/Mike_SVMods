using RoosterControl.Application.Compat;
using RoosterControl.Application.FertilizedEggs;
using Xunit;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RoosterControl.Compat.Portable.Tests;

public sealed class CompatPolicyTests
{
    private static EggSourceDef Source(string id, string? mod = null) =>
        new() { SourceId = id, ItemId = id, EggKind = EggKind.BlueEgg, ModId = mod };

    private static RoosterSourceDef Provider(string id, string? mod = null) =>
        new() { SourceId = id, ModId = mod, FarmAnimalKeys = new() { new() { Key = "Hen" } } };

    [Theory]
    [InlineData(EggKind.BlueEgg, "farmanimal:blue-chicken:egg0", "Blue Chicken", 0)]
    [InlineData(EggKind.LargeBlueEgg, "farmanimal:blue-chicken:egg1", "Blue Chicken", 1)]
    [InlineData(EggKind.LargeVoidEgg, "farmanimal:void-chicken:egg1", "Void Chicken", 1)]
    [InlineData(EggKind.LargeGoldEgg, "farmanimal:golden-chicken:egg1", "Golden Chicken", 1)]
    public void OptionalVanillaFallbackOnlyAllowsAbsentExpectedSlot(EggKind kind, string id, string animal, int index)
    {
        var source = new EggSourceDef { EggKind = kind, SourceId = id, FarmAnimalRef = new(animal, EggSourceRefList.EggItemIds, index) };
        Assert.True(CompatCatalogPolicy.IsExpectedUnavailableFallback(source, true, true));
        Assert.False(CompatCatalogPolicy.IsExpectedUnavailableFallback(source, false, true));
        Assert.False(CompatCatalogPolicy.IsExpectedUnavailableFallback(source, true, false));
        Assert.False(CompatCatalogPolicy.IsExpectedUnavailableFallback(source with { SourceId = "custom" }, true, true));
        Assert.False(CompatCatalogPolicy.IsExpectedUnavailableFallback(source with { ModId = "Installed.Mod" }, true, true));
        Assert.False(CompatCatalogPolicy.IsExpectedUnavailableFallback(source with { FarmAnimalRef = new(animal, EggSourceRefList.EggItemIds, index + 1) }, true, true));
    }

    [Fact]
    public void OptionalSelectionRequiresNoSelectedIdAndNoActiveBrokenOrUsableSources()
    {
        var defaults = new EggSourceDef { EggKind = EggKind.BlueEgg, SourceId = "fallback" };
        var provider = new EggSourceDef { EggKind = EggKind.BlueEgg, SourceId = "provider", ModId = "installed" };
        Assert.True(CompatCatalogPolicy.IsUnavailableOptionalSelection(EggKind.BlueEgg, null, new[] { defaults }, _ => true));
        Assert.True(CompatCatalogPolicy.IsUnavailableOptionalSelection(EggKind.RoosterEgg, null, Array.Empty<EggSourceDef>(), _ => false));
        Assert.False(CompatCatalogPolicy.IsUnavailableOptionalSelection(EggKind.WhiteEgg, null, Array.Empty<EggSourceDef>(), _ => true));
        Assert.False(CompatCatalogPolicy.IsUnavailableOptionalSelection(EggKind.BlueEgg, "stale", new[] { defaults }, _ => true));
        Assert.False(CompatCatalogPolicy.IsUnavailableOptionalSelection(EggKind.BlueEgg, null, new[] { defaults, provider }, source => source == defaults));
    }

    [Fact]
    public void ShippedCatalogs_DeserializeAndGateRealModIds()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new JsonStringEnumConverter());
        var eggs = JsonSerializer.Deserialize<EggSourcesCatalog>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "egg_sources.json")), options);
        var roosters = JsonSerializer.Deserialize<RoosterSourcesCatalog>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "rooster_sources.json")), options);
        Assert.NotNull(eggs);
        Assert.NotNull(roosters);
        var normalizedEggs = CompatCatalogPolicy.NormalizeEggCatalog(eggs, Array.Empty<EggSourceDef>(),
            mod => mod == "6480.blueegg");
        Assert.Equal("6480.blueegg:6480.blueegg_blueegg", Assert.Single(normalizedEggs.Sources).SourceId);
        var normalizedRoosters = CompatCatalogPolicy.NormalizeRoosterCatalog(roosters, Array.Empty<RoosterSourceDef>(),
            mod => mod == "Blaklyte.CP.Rooster");
        var provider = Assert.Single(normalizedRoosters.Sources);
        Assert.Equal("Blaklyte.CP.Rooster", provider.SourceId);
        Assert.Equal(6, provider.FarmAnimalKeys.Count);
        Assert.Empty(CompatCatalogPolicy.NormalizeEggCatalog(eggs, Array.Empty<EggSourceDef>(), _ => false).Sources);
    }

    [Fact]
    public void Catalog_MergesDefaultsFlatAndGrouped_GatesModsAndDeduplicates()
    {
        var catalog = new EggSourcesCatalog
        {
            SchemaVersion = 1,
            Sources = new() { Source("a"), Source("DEFAULT"), Source("missing", "absent"), null! },
            Eggs = new()
            {
                null!,
                new() { EggKind = EggKind.BlueEgg, Eggs = new() { null!, new() { ItemId = "Blue.Mod_Egg", ModId = "Blue.Mod" } } },
                new() { EggKind = EggKind.BlueEgg, Eggs = null! }
            }
        };
        var result = CompatCatalogPolicy.NormalizeEggCatalog(catalog, new[] { Source("default") },
            mod => mod is null || mod == "Blue.Mod");
        Assert.Equal(2, result.SchemaVersion);
        Assert.Equal(new[] { "a", "blue.mod:blue.mod_egg", "default" }, result.Sources.Select(s => s.SourceId));
        Assert.Equal("default", result.Sources.Last().ItemId);
    }

    [Fact]
    public void Catalog_RejectsMalformedReferencesAndUnmanagedKinds()
    {
        var sources = new List<EggSourceDef>
        {
            new() { EggKind = EggKind.BlueEgg, FarmAnimalRef = new("Blue Chicken", EggSourceRefList.EggItemIds, 0) },
            new() { EggKind = EggKind.BlueEgg, FarmAnimalRef = new(null!, EggSourceRefList.EggItemIds, 0) },
            new() { EggKind = EggKind.BlueEgg, FarmAnimalRef = new("Hen", EggSourceRefList.EggItemIds, -1) },
            new() { EggKind = EggKind.BlueEgg, ItemId = "egg", FarmAnimalRef = new("Hen", EggSourceRefList.EggItemIds, 0) },
            new() { EggKind = EggKind.BlueEgg, FarmAnimalRef = new("Hen", (EggSourceRefList)99, 0) },
            new() { EggKind = EggKind.FertilizedBlueEgg, ItemId = "fert" },
            new() { EggKind = EggKind.BlueEgg }
        };
        var result = CompatCatalogPolicy.NormalizeEggCatalog(new() { Sources = sources }, Array.Empty<EggSourceDef>(), _ => true);
        Assert.Equal("farmanimal:blue-chicken:egg0", Assert.Single(result.Sources).SourceId);
    }

    [Fact]
    public void NullCatalog_RetainsDefaults()
    {
        Assert.Single(CompatCatalogPolicy.NormalizeEggCatalog(null, new[] { Source("egg") }, _ => true).Sources);
        Assert.Single(CompatCatalogPolicy.NormalizeRoosterCatalog(null, new[] { Provider("provider") }, _ => true).Sources);
    }

    [Fact]
    public void EggRepair_ChoosesFirstValidIdAndIsIdempotent()
    {
        var catalog = new EggSourcesCatalog { Sources = new() { Source("Z"), Source("a"), Source("B") } };
        var state = new CompatSelectionState { SelectedEggSources = new() { [EggKind.BlueEgg] = "removed", [EggKind.WhiteEgg] = "" } };
        Assert.True(CompatCatalogPolicy.RepairEggSelections(state, catalog, s => s.SourceId != "a", null));
        Assert.Equal("B", state.SelectedEggSources[EggKind.BlueEgg]);
        Assert.False(state.SelectedEggSources.ContainsKey(EggKind.WhiteEgg));
        Assert.False(CompatCatalogPolicy.RepairEggSelections(state, catalog, s => s.SourceId != "a", null));
    }

    [Fact]
    public void EggRepair_PreservesValidChoiceAndCanonicalizesId()
    {
        var catalog = new EggSourcesCatalog { Sources = new() { Source("a"), Source("Z") } };
        var state = new CompatSelectionState { SelectedEggSources = new() { [EggKind.BlueEgg] = " z " } };
        Assert.True(CompatCatalogPolicy.RepairEggSelections(state, catalog, _ => true, null));
        Assert.Equal("Z", state.SelectedEggSources[EggKind.BlueEgg]);
        Assert.False(CompatCatalogPolicy.RepairEggSelections(state, catalog, _ => true, null));
    }

    [Fact]
    public void Providers_FilterMalformedKeysAndUnavailableMods()
    {
        var valid = Provider("A") with { FarmAnimalKeys = new() { null!, new() { Key = " Hen " }, new() { Key = "" } } };
        var catalog = new RoosterSourcesCatalog { Sources = new() { null!, valid, Provider("unavailable", "absent"), new() { SourceId = "empty", FarmAnimalKeys = null! } } };
        var result = CompatCatalogPolicy.NormalizeRoosterCatalog(catalog, Array.Empty<RoosterSourceDef>(), mod => mod is null);
        Assert.Equal("Hen", Assert.Single(Assert.Single(result.Sources).FarmAnimalKeys).Key);
    }

    [Fact]
    public void ProviderRepair_CanonicalizesAndPreservesSubsetThenDefaultsToAll()
    {
        var catalog = new RoosterSourcesCatalog { Sources = new() { Provider("Z"), Provider("A") } };
        var state = new CompatSelectionState { EnabledRoosterSources = new() { " z ", "Z", "removed" } };
        Assert.True(CompatCatalogPolicy.RepairRoosterSelections(state, catalog, null));
        Assert.Equal(new[] { "Z" }, state.EnabledRoosterSources);
        Assert.False(CompatCatalogPolicy.RepairRoosterSelections(state, catalog, null));
        state.EnabledRoosterSources = new() { "removed" };
        Assert.True(CompatCatalogPolicy.RepairRoosterSelections(state, catalog, null));
        Assert.Equal(new[] { "A", "Z" }, state.EnabledRoosterSources);
        Assert.False(CompatCatalogPolicy.RepairRoosterSelections(state, catalog, null));
    }

    [Fact]
    public void StateNormalization_RemovesUnsupportedSelectionsAndRepairsNulls()
    {
        var state = new CompatSelectionState { EnabledRoosterSources = null!, SelectedEggSources = new() { [EggKind.FertilizedBlueEgg] = "x" } };
        Assert.True(CompatCatalogPolicy.NormalizeState(state));
        Assert.Empty(state.SelectedEggSources);
        Assert.Empty(state.EnabledRoosterSources);
        Assert.False(CompatCatalogPolicy.NormalizeState(state));
    }

    [Theory]
    [InlineData("native", "large", "normal", "native,large,normal", "native", null)]
    [InlineData("missing", "large", "normal", "large,normal", "large_Fertilized", "large")]
    [InlineData("missing", "missing-large", "normal", "normal", "normal_Fertilized", "normal")]
    [InlineData(null, null, "Mod_176", "Mod_176,Mod_174", "Mod_174_Fertilized", "Mod_174")]
    [InlineData(null, null, "Mod_180", "Mod_180", "Mod_180_Fertilized", "Mod_180")]
    [InlineData(null, "large", "normal", "large,large_Fertilized", "large_Fertilized", null)]
    [InlineData(null, null, "ready_Fertilized", "ready_Fertilized", "ready_Fertilized", null)]
    [InlineData("missing", "missing-large", "missing-normal", "", null, null)]
    public void FertilizedMapping_PrefersNativeThenAvailableBase(
        string? existing, string? large, string? normal, string objects, string? expected, string? baseId)
    {
        var available = objects.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var actual = FertilizedEggMappingPolicy.Resolve(existing, large, normal, available.Contains);
        Assert.Equal(expected, actual?.FertilizedId);
        Assert.Equal(baseId, actual?.BaseEggId);
    }
}
