// using LetMeHatch.Config;
// using LetMeHatch.Framework;
// using LetMeHatch.Helpers;
// using StardewModdingAPI;
// using StardewValley;
// using StardewValley.GameData.FarmAnimals;
// using static LetMeHatch.EnumsAndStrings.Enums;
// using static Mikew.NestCore.EnumsAndStrings.Strings;
// using static Mikew.NestCore.EnumsAndStrings.Strings.ItemIds;

// using static LetMeHatch.ModEntry;

// namespace LetMeHatch.AssetManagement
// {
//     public class BirthTextEditor
//     {
//         private readonly IMonitor Monitor;
//         private readonly ModConfig Config;
//         private readonly CloningHelper CloningHelper;
//         private readonly IWildEggsApi WildEggs = null!;

//         public BirthTextEditor(
//             IMonitor monitor,
//             ModConfig config,
//             CloningHelper cloningHelper,
//             IWildEggsApi wildEggsApi
//         )
//         {
//             Monitor = monitor;
//             Config = config;
//             CloningHelper = cloningHelper;
//             WildEggs = wildEggsApi;
//         }

//         public void EditBirthText(IDictionary<string, FarmAnimalData> data)
//         {
//             var exclusions = Config
//                 .EditedAnimals[EditType.BirthText]
//                 .Where(a => !a.Value)
//                 .Select(a => a.Key)
//                 .Union(VanillaAnimals.AnimalKeys)
//                 .ToList();
//             Config.EditedAnimals[EditType.BirthText] = new();
//             EditBirthTextDefault(data, exclusions);
//             if (WildEggs != null)
//             {
//                 if (WildEggs.BirthTextMode == "Mysterious")
//                 {
//                     EditBirthTextMysterious(data, exclusions);
//                 }
//                 else
//                 {
//                     EditBirthTextDefault(data, exclusions, true);
//                 }
//             }
//         }

//         private void EditBirthTextDefault(
//             IDictionary<string, FarmAnimalData> data,
//             List<string> exclusions,
//             bool _wildEggs = false
//         )
//         {
//             foreach (var (key, animal) in data.Where(x => GetBirthTextCondition(x, _wildEggs)))
//             {
//                 if (!exclusions.Contains(key))
//                 {
//                     animal.BirthText = Config!.AlternateBirthText
//                         ? $"{ModEntry.HelperInstance?.Translation.Get("message.fullbirthtext")}: {animal.DisplayName}!"
//                         : $"{ModEntry.HelperInstance?.Translation.Get("message.new")} {animal.DisplayName} {ModEntry.HelperInstance?.Translation.Get("message.hatched")}!";
//                     Config.EditedAnimals[EditType.BirthText].TryAdd(key, !exclusions.Contains(key));
//                 }
//             }
//         }

//         private void EditBirthTextMysterious(
//             IDictionary<string, FarmAnimalData> data,
//             List<string> exclusions
//         )
//         {
//             foreach (var (key, animal) in data.Where(x => GetBirthTextCondition(x, true)))
//             {
//                 if (!exclusions.Contains(key))
//                 {
//                     animal.BirthText = null;
//                     Config.EditedAnimals[EditType.BirthText].TryAdd(key, !exclusions.Contains(key));
//                 }
//             }
//         }

//         private bool GetBirthTextCondition(
//             KeyValuePair<string, FarmAnimalData> animal,
//             bool _wildEggs = false
//         )
//         {
//             if (_wildEggs)
//             {
//                 return WildEggs.ValidAnimals.Contains(animal.Key);
//             }
//             else
//             {
//                 return animal.Value.BirthText == null
//                     && CheckIfProduceEgg(
//                         animal
//                             .Value.ProduceItemIds.Concat(animal.Value.DeluxeProduceItemIds)
//                             .ToList()
//                     );
//             }
//         }

//         public bool CheckIfProduceEgg(List<FarmAnimalProduce> animalProduces)
//         {
//             if (animalProduces != null)
//             {
//                 if (
//                     animalProduces.Exists(x =>
//                         x.ItemId.ToLower().Contains("egg")
//                         || (
//                             Config!.CloneVanillaEggs
//                             && AnimalProducts.VanillaEggs.Contains(x.ItemId)
//                         )
//                     )
//                 )
//                 {
//                     return true;
//                 }
//                 else
//                 {
//                     var produceEggCategory = animalProduces.Select(x => x.ItemId);

//                     foreach ((var key, var objectID) in Game1.objectData)
//                     {
//                         if (
//                             objectID.Category == StardewValley.Object.EggCategory
//                             && produceEggCategory.Contains(key, StringComparer.OrdinalIgnoreCase)
//                         )
//                         {
//                             return true;
//                         }
//                     }
//                     return false;
//                 }
//             }
//             else
//             {
//                 return false;
//             }
//         }
//     }
// }
using LetMeHatch.Config;
using LetMeHatch.Framework;
using Mikew.NestCore.Framework;
using LetMeHatch.Helpers;
using StardewModdingAPI;
using Mikew.NestCore.Helpers.Localization;
using StardewValley;
using StardewValley.GameData.FarmAnimals;
using static LetMeHatch.EnumsAndStrings.Enums;
using static Mikew.NestCore.EnumsAndStrings.Strings;
using static Mikew.NestCore.EnumsAndStrings.Strings.ItemIds;

using static LetMeHatch.ModEntry;

namespace LetMeHatch.GameAssetManagement
{
    public class BirthTextEditor
    {
        private readonly IWildEggsApi _wildEggs;

        public BirthTextEditor(IWildEggsApi wildEggsApi)
        {
            _wildEggs = wildEggsApi;
        }

        public void EditBirthText(IDictionary<string, FarmAnimalData> data)
        {
            if (!ModEntry.Config.EditBirthText)
                return;
            var exclusions = GetExclusions();
            ModEntry.Config.EditedAnimals[EditType.BirthText] = new();
            EditBirthTextDefault(data, exclusions);
            if (_wildEggs != null)
            {
                if (_wildEggs.BirthTextMode == "Mysterious")
                {
                    EditBirthTextMysterious(data, exclusions);
                }
                else
                {
                    EditBirthTextDefault(data, exclusions, true);
                }
            }
        }

        private List<string> GetExclusions()
        {
            return ModEntry
                .Config.EditedAnimals[EditType.BirthText]
                .Where(a => !a.Value)
                .Select(a => a.Key)
                .Union(VanillaAnimals.AnimalKeys)
                .ToList();
        }

        private void EditBirthTextDefault(
            IDictionary<string, FarmAnimalData> data,
            List<string> exclusions,
            bool isWildEggs = false
        )
        {
            foreach (var (key, animal) in data.Where(x => GetBirthTextCondition(x, isWildEggs)))
            {
                if (!exclusions.Contains(key))
                {
                    animal.BirthText = GetBirthText(animal);
                    ModEntry
                        .Config.EditedAnimals[EditType.BirthText]
                        .TryAdd(key, !exclusions.Contains(key));
                }
            }
        }

        private void EditBirthTextMysterious(
            IDictionary<string, FarmAnimalData> data,
            List<string> exclusions
        )
        {
            foreach (var (key, animal) in data.Where(x => GetBirthTextCondition(x, true)))
            {
                if (!exclusions.Contains(key))
                {
                    animal.BirthText = null;
                    ModEntry
                        .Config.EditedAnimals[EditType.BirthText]
                        .TryAdd(key, !exclusions.Contains(key));
                }
            }
        }

        private string GetBirthText(FarmAnimalData animal)
        {
            var animalName = GameDisplayNames.Animal(animal, TranslationHelper.GetPlayerText("gameplay.fallback.animal", "Animal"));
            return ModEntry.Config.AlternateBirthText
                ? TranslationHelper.GetPlayerText("message.birth.alternate", "An egg has hatched: {{animalName}}!", new { animalName })
                : TranslationHelper.GetPlayerText("message.birth.normal", "A baby {{animalName}} has hatched!", new { animalName });
        }

        private bool GetBirthTextCondition(
            KeyValuePair<string, FarmAnimalData> animal,
            bool isWildEggs = false
        )
        {
            if (isWildEggs)
            {
                return _wildEggs.ValidAnimals.Contains(animal.Key);
            }
            else
            {
                return animal.Value.BirthText == null
                    && CheckIfProduceEgg(
                        FarmAnimalProduceReader.All(animal.Value).ToList()
                    );
            }
        }

        public bool CheckIfProduceEgg(List<FarmAnimalProduce> animalProduces)
        {
            animalProduces = FarmAnimalProduceReader.Valid(animalProduces).ToList();
            if (animalProduces.Count > 0)
            {
                if (
                    animalProduces.Exists(x =>
                        x.ItemId.ToLower().Contains("egg")
                        || (
                            ModEntry.Config.CloneVanillaEggs
                            && AnimalProducts.VanillaEggs.Contains(x.ItemId)
                        )
                    )
                )
                {
                    return true;
                }
                else
                {
                    var produceEggCategory = animalProduces.Select(x => x.ItemId);

                    foreach ((var key, var objectID) in Game1.objectData)
                    {
                        if (
                            objectID.Category == StardewValley.Object.EggCategory
                            && produceEggCategory.Contains(key, StringComparer.OrdinalIgnoreCase)
                        )
                        {
                            return true;
                        }
                    }
                    return false;
                }
            }
            else
            {
                return false;
            }
        }
    }
}
