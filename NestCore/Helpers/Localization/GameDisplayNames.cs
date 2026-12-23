using StardewValley;
using StardewValley.GameData.FarmAnimals;
using StardewValley.GameData.Objects;
using StardewValley.TokenizableStrings;

namespace Mikew.NestCore.Helpers.Localization;

/// <summary>Safe game name lookup using Stardew's own token parser, not Content Patcher.</summary>
public static class GameDisplayNames
{
    public static string Animal(FarmAnimalData? data, string fallback)
        => DisplayTextPolicy.ResolveName(text => TokenParser.ParseText(text), fallback, data?.DisplayName, data?.ShopDisplayName);

    public static string Animal(string animalKey, string fallback)
        => Animal(!string.IsNullOrWhiteSpace(animalKey) && Game1.farmAnimalData is not null && Game1.farmAnimalData.TryGetValue(animalKey, out var data) ? data : null, fallback);

    public static string Object(ObjectData? data, string fallback)
        => DisplayTextPolicy.ResolveName(text => TokenParser.ParseText(text), fallback, data?.DisplayName);

    public static string Object(string itemId, string fallback)
        => Object(!string.IsNullOrWhiteSpace(itemId) && Game1.objectData is not null && Game1.objectData.TryGetValue(itemId, out var data) ? data : null, fallback);

    public static string Text(string? value, string fallback)
        => DisplayTextPolicy.ResolveName(text => TokenParser.ParseText(text), fallback, value);
}
