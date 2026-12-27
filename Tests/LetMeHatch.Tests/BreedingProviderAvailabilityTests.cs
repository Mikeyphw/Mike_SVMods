using LetMeHatch.Core.Breeding;
using Xunit;

namespace LetMeHatch.Tests;

public sealed class BreedingProviderAvailabilityTests
{
    [Theory]
    [InlineData("cockwhite", "Meara.Roosters")]
    [InlineData("cockgold", "Meara.Roosters")]
    [InlineData("White Rooster", "Blaklyte.CP.Rooster")]
    [InlineData("Trans Rooster", "Blaklyte.CP.Rooster")]
    public void ExpectedMissingKeysDependOnTheirActualProvider(string key, string provider)
    {
        Assert.True(BreedingProviderAvailability.IsExpectedMissingAnimal("Mikew.roostersaddon.smapi", key, _ => false));
        Assert.False(BreedingProviderAvailability.IsExpectedMissingAnimal("Mikew.roostersaddon.smapi", key, id => id == provider));
        Assert.False(BreedingProviderAvailability.IsExpectedMissingAnimal("Custom.Pack", key, _ => false));
        Assert.False(BreedingProviderAvailability.IsExpectedMissingAnimal("Vanilla", key, _ => false));
    }

    [Fact]
    public void UnknownKeysAndMissingVanillaFemalesRemainUnexpected()
    {
        Assert.False(BreedingProviderAvailability.IsExpectedMissingAnimal("Mikew.roostersaddon.smapi", "typo", _ => false));
        Assert.False(BreedingProviderAvailability.IsExpectedMissingAnimal("Mikew.roostersaddon.smapi", "White Chicken", _ => false));
    }

    [Fact]
    public void GeneratedEmptyDefaultRowRequiresBothProvidersAbsent()
    {
        const string pack = "Mikew.roostersaddon.smapi";
        Assert.True(BreedingProviderAvailability.IsExpectedEmptyGeneratedFemale(pack, "White Chicken", _ => false));
        Assert.False(BreedingProviderAvailability.IsExpectedEmptyGeneratedFemale(pack, "White Chicken", id => id == "Meara.Roosters"));
        Assert.False(BreedingProviderAvailability.IsExpectedEmptyGeneratedFemale(pack, "White Chicken", id => id == "Blaklyte.CP.Rooster"));
        Assert.False(BreedingProviderAvailability.IsExpectedEmptyGeneratedFemale(pack, "custom", _ => false));
    }
}
