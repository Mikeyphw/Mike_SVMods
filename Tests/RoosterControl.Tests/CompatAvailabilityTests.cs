using Mikew.NestCore.Helpers.Logging;
using NSubstitute;
using RoosterControl.Application.Compat;
using StardewModdingAPI;
using StardewValley.GameData.FarmAnimals;
using StardewValley.GameData.Objects;
using Xunit;

namespace RoosterControl.Tests;

public sealed class CompatAvailabilityTests
{
    private static (CompatSelectionService Service, CompatSelectionState State) Create(
        bool mearaInstalled = false, EggSourceDef? custom = null)
    {
        var helper = Substitute.For<IModHelper>();
        var content = Substitute.For<IGameContentHelper>();
        var registry = Substitute.For<IModRegistry>();
        var manifest = Substitute.For<IManifest>();
        manifest.UniqueID.Returns("Test.RC");
        helper.GameContent.Returns(content);
        helper.ModRegistry.Returns(registry);
        registry.IsLoaded("Meara.Roosters").Returns(mearaInstalled);
        content.Load<EggSourcesCatalog>("Mods/Test.RC/compat/egg_sources")
            .Returns(new EggSourcesCatalog { Sources = custom is null ? new() : new() { custom } });
        content.Load<RoosterSourcesCatalog>("Mods/Test.RC/compat/rooster_sources").Returns(new RoosterSourcesCatalog());
        content.Load<Dictionary<string, ObjectData>>("Data/Objects").Returns(new Dictionary<string, ObjectData>());
        var service = new CompatSelectionService(helper, manifest, Substitute.For<ILog>());
        var state = new CompatSelectionState();
        service.InitializeOrRepair(state, out _);
        state.SelectedEggSources.Clear();
        return (service, state);
    }

    private static Dictionary<string, FarmAnimalData> VanillaAnimals() => new()
    {
        ["White Chicken"] = new() { EggItemIds = new() { "176", "174" } },
        ["Brown Chicken"] = new() { EggItemIds = new() { "180", "182" } },
        ["Blue Chicken"] = new() { EggItemIds = null },
        ["Void Chicken"] = new() { EggItemIds = new() { "305" } },
        ["Golden Chicken"] = new() { EggItemIds = new() { "928" } },
    };

    [Fact]
    public void ReportedNineFindingsAreUnavailableNotErrorsOnVanillaData()
    {
        var (service, state) = Create();
        foreach (var kind in new[] { EggKind.WhiteEgg, EggKind.LargeWhiteEgg, EggKind.BrownEgg,
            EggKind.LargeBrownEgg, EggKind.VoidEgg, EggKind.GoldEgg })
            state.SelectedEggSources[kind] = Assert.Single(service.EggCatalog.Sources.Where(s => s.EggKind == kind)).SourceId;

        var health = CompatSelectionService.ManagedEggKinds.Select(kind => service.InspectEggKind(state, kind, VanillaAnimals())).ToList();
        Assert.Equal(5, health.Count(h => h.Unavailable));
        Assert.Equal(4, health.SelectMany(h => h.Sources).Count(s => s.Unavailable));
        Assert.All(health, h => Assert.Null(h.Error));
        Assert.DoesNotContain(health.SelectMany(h => h.Sources), s => !s.Unavailable && s.Error is not null);
        Assert.False(service.HasAvailableRoosterProviderDeclarations);
    }

    [Fact]
    public void InstalledProviderMissingObjectIsReportedEvenWithoutSelection()
    {
        var (service, state) = Create(mearaInstalled: true);
        var health = service.InspectEggKind(state, EggKind.BlueEgg, VanillaAnimals());
        Assert.False(health.Unavailable);
        Assert.NotNull(health.Error);
        Assert.Contains(health.Sources, s => s.Source.ModId == "Meara.Roosters" && !s.Unavailable && s.Error is not null);
        Assert.True(service.HasAvailableRoosterProviderDeclarations);
    }

    [Fact]
    public void MissingCustomReferenceAndExplicitUnavailableSelectionRemainErrors()
    {
        var custom = new EggSourceDef { SourceId = "custom", EggKind = EggKind.BlueEgg,
            FarmAnimalRef = new("Blue Chicken", EggSourceRefList.EggItemIds, 5) };
        var (service, state) = Create(custom: custom);
        var health = service.InspectEggKind(state, EggKind.BlueEgg, VanillaAnimals());
        Assert.False(health.Unavailable);
        Assert.Contains(health.Sources, s => s.Source.SourceId == "custom" && !s.Unavailable && s.Error is not null);

        state.SelectedEggSources[EggKind.BlueEgg] = "farmanimal:blue-chicken:egg0";
        health = service.InspectEggKind(state, EggKind.BlueEgg, VanillaAnimals());
        Assert.NotNull(health.Error);
        Assert.False(health.Unavailable);
    }

    [Fact]
    public void MissingOrMalformedVanillaAnimalIsNotOptional()
    {
        var (service, state) = Create();
        var animals = VanillaAnimals();
        animals.Remove("Blue Chicken");
        Assert.NotNull(service.InspectEggKind(state, EggKind.BlueEgg, animals).Error);
        animals["Blue Chicken"] = new() { EggItemIds = new() { "" } };
        Assert.NotNull(service.InspectEggKind(state, EggKind.BlueEgg, animals).Error);
    }
}
