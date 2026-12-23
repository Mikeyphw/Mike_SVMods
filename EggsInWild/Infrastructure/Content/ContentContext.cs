using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.FarmAnimals;
using Mikew.NestCore.Helpers.Localization;
using Mikew.NestCore.Helpers;
using Mikew.NestCore.Helpers.Logging;
using EggsInWild.Core.Enums;
using EggsInWild.Infrastructure.Config;
using EggsInWild.Infrastructure.ModData;

namespace EggsInWild.Infrastructure.Content;

public sealed class ContentContext
{
    public ContentContext(
        IModHelper helper,
        ILog log,
        I18TranslationHelper i18n,
        ModConfig config,
        ProgressionStep step,
        ModDataSnapshot modData)
    {
        Helper = helper;
        Logger = log;
        I18n = i18n;
        Config = config;
        Step = step;
        ModData = modData;
    }

    public IModHelper Helper { get; }
    public ILog Logger { get; }
    public I18TranslationHelper I18n { get; }
    public ModConfig Config { get; }
    public ProgressionStep Step { get; }
    public ModDataSnapshot ModData { get; }

    public string AnimalDisplayName(string animalId)
    {
        var fallback = I18n.GetPlayerText("gameplay.fallback.animal", "Animal");
        if (Game1.farmAnimalData is not null && Game1.farmAnimalData.TryGetValue(animalId, out var animal))
            return GameDisplayNames.Animal(animal, fallback);
        try
        {
            var data = Helper.GameContent.Load<Dictionary<string, FarmAnimalData>>("Data/FarmAnimals");
            if (data.TryGetValue(animalId, out animal))
                return GameDisplayNames.Animal(animal, fallback);
        }
        catch (Exception)
        {
            // Asset loading can be unavailable or recursive while editing another asset.
        }
        return fallback;
    }

    public void Log(string message, LogLevel level = LogLevel.Trace)
        => Logger.Log(message, level);
}
