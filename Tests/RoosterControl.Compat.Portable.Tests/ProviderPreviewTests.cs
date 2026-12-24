using RoosterControl.Application.Compat;
using Xunit;

namespace RoosterControl.Compat.Portable.Tests;

public sealed class ProviderPreviewTests
{
    private static RoosterSourceDef Provider(string id, params (string Key, BreedingRole Role)[] keys)
        => new() { SourceId = id, FarmAnimalKeys = keys.Select(k => new RoosterFarmAnimalKeyDef {
            Key = k.Key, BreedingRole = k.Role }).ToList() };

    [Fact]
    public void RealMaleWinsOverBothAndFemale()
    {
        var sources = new[] { Provider("A", ("female", BreedingRole.Female), ("both", BreedingRole.Both),
            ("male", BreedingRole.Male)) };
        Assert.Equal("male", ProviderPreviewPolicy.Find(sources, "a", key => key));
    }

    [Fact]
    public void MissingCandidatesFallThroughOnlyWithinProvider()
    {
        var sources = new[] { Provider("A", ("missing", BreedingRole.Male), ("missing", BreedingRole.Male),
            ("both", BreedingRole.Both)), Provider("B", ("other", BreedingRole.Male)) };
        var attempts = new List<string>();
        Assert.Equal("both", ProviderPreviewPolicy.Find(sources, "A", key => {
            attempts.Add(key); return key == "both" ? key : null;
        }));
        Assert.Equal(new[] { "missing", "both" }, attempts);
        Assert.Null(ProviderPreviewPolicy.Find<string>(sources, "A", key => key == "other" ? key : null));
    }

    [Fact]
    public void MissingOrAmbiguousProviderHasNoPreview()
    {
        var sources = new[] { Provider("A", ("first", BreedingRole.Male)), Provider("a", ("second", BreedingRole.Male)) };
        Assert.Null(ProviderPreviewPolicy.Find(sources, "A", key => key));
        Assert.Null(ProviderPreviewPolicy.Find(sources, "B", key => key));
    }
}
