namespace LetMeHatch.Core.Breeding;

/// <summary>Only shipped integration keys with known absent owners are expected omissions.</summary>
public static class BreedingProviderAvailability
{
    private const string RoosterPack = "Mikew.roostersaddon.smapi";

    public static bool IsExpectedMissingAnimal(string packId, string animalKey, Func<string, bool> isInstalled)
    {
        if (!string.Equals(packId, RoosterPack, StringComparison.OrdinalIgnoreCase))
            return false;

        var provider = animalKey switch
        {
            "cockwhite" or "cockbrown" or "cockblue" or "cockvoid" or "cockgold" => "Meara.Roosters",
            "White Rooster" or "Rooster" or "Blue Rooster" or "Cockatrice" or "Trans Rooster"
                or "Desert Rooster" => "Blaklyte.CP.Rooster",
            _ => null
        };
        return provider is not null && !isInstalled(provider);
    }

    // The Dev generator can create the built-in chicken rows with zero males
    // when neither provider is installed, rather than the full shipped rows.
    public static bool IsExpectedEmptyGeneratedFemale(string packId, string femaleKey, Func<string, bool> isInstalled)
        => string.Equals(packId, RoosterPack, StringComparison.OrdinalIgnoreCase)
            && femaleKey is ("White Chicken" or "Brown Chicken" or "Blue Chicken" or "Void Chicken" or "Golden Chicken")
            && !isInstalled("Meara.Roosters") && !isInstalled("Blaklyte.CP.Rooster");
}
