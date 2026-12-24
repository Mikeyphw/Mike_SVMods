using System.Text.Json;
using System.Text.Json.Serialization;
using LetMeHatch.Models;
using Newtonsoft.Json;
using Xunit;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Tests;

public sealed class EggIdCandidatesSerializationTests
{
    private static readonly JsonSerializerOptions EmbeddedOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Theory]
    [InlineData("\"176\"", "176")]
    [InlineData("[\"176\", \"174\"]", "176,174")]
    [InlineData("null", "")]
    [InlineData("[]", "")]
    [InlineData("[null, \" 176 \", \"\"]", "176")]
    public void BothSerializersPreserveOrderedCandidates(string json, string expected)
    {
        var smapi = JsonConvert.DeserializeObject<EggIdCandidates>(json)!;
        var embedded = System.Text.Json.JsonSerializer.Deserialize<EggIdCandidates>(json, EmbeddedOptions)!;
        Assert.Equal(expected, string.Join(",", smapi.Values));
        Assert.Equal(smapi.Values, embedded.Values);
        Assert.Equal(smapi.Values, JsonConvert.DeserializeObject<EggIdCandidates>(
            System.Text.Json.JsonSerializer.Serialize(embedded, EmbeddedOptions))!.Values);
        Assert.Equal(embedded.Values, System.Text.Json.JsonSerializer.Deserialize<EggIdCandidates>(
            JsonConvert.SerializeObject(smapi), EmbeddedOptions)!.Values);
    }

    [Fact]
    public void SmapiReadsBundledIntegrationShapeAndPreservesCloneConfiguration()
    {
        const string json = """
            {
              "White Chicken": {
                "Males": {
                  "cockwhite": {
                    "EggsIDs": {
                      "Normal": ["176", "174"],
                      "Large": null,
                      "FertilizedEgg": "Meara.Roosters_FertEggWhite"
                    }
                  }
                },
                "CloneConfig": { "AddAsAlternatePurchase": false, "AnimalData": { "Texture": "cp" } }
              }
            }
            """;
        var female = JsonConvert.DeserializeObject<Dictionary<string, BreedingDataFemale>>(json)!["White Chicken"];
        var male = female.Males["cockwhite"];
        Assert.Equal(new[] { "176", "174" }, male.EggsIDs[ItemType.Normal].Values);
        Assert.Empty(male.EggsIDs[ItemType.Large].Values);
        Assert.Equal("Meara.Roosters_FertEggWhite", male.EggsIDs[ItemType.FertilizedEgg].Primary);
        Assert.False(female.CloneConfig.AddAsAlternatePurchase);
        Assert.Equal("cp", female.CloneConfig.AnimalData.Texture);
        var roundTrip = JsonConvert.DeserializeObject<BreedingDataFemale>(JsonConvert.SerializeObject(female))!;
        Assert.Equal(male.EggsIDs[ItemType.Normal].Values, roundTrip.Males["cockwhite"].EggsIDs[ItemType.Normal].Values);
    }

    [Theory]
    [InlineData("roosters-content.json")]
    [InlineData("vanilla-content.json")]
    public void ActualBundledContentIsReadableByBothSerializers(string fixture)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture));
        var smapi = JsonConvert.DeserializeObject<Dictionary<string, BreedingDataFemale>>(json)!;
        var embedded = System.Text.Json.JsonSerializer
            .Deserialize<Dictionary<string, BreedingDataFemale>>(json, EmbeddedOptions)!;
        Assert.NotEmpty(smapi);
        Assert.Equal(smapi.Keys, embedded.Keys);
        foreach (var (femaleKey, female) in smapi)
        {
            Assert.Equal(female.Males.Keys, embedded[femaleKey].Males.Keys);
            foreach (var (maleKey, male) in female.Males)
                foreach (var (itemType, candidates) in male.EggsIDs)
                    Assert.Equal(candidates.Values, embedded[femaleKey].Males[maleKey].EggsIDs[itemType].Values);
        }
    }

    [Theory]
    [InlineData("42")]
    [InlineData("[\"176\", 42]")]
    public void InvalidCandidateTokensAreRejected(string json)
    {
        Assert.ThrowsAny<Newtonsoft.Json.JsonException>(() => JsonConvert.DeserializeObject<EggIdCandidates>(json));
        Assert.ThrowsAny<System.Text.Json.JsonException>(() =>
            System.Text.Json.JsonSerializer.Deserialize<EggIdCandidates>(json, EmbeddedOptions));
    }
}
