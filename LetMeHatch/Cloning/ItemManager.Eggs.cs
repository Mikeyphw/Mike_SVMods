using System;
using System.Text.RegularExpressions;
using LetMeHatch.GameAssetManagement;
using LetMeHatch.Breeding;
using LetMeHatch.Config;
using LetMeHatch.Framework;
using LetMeHatch.Helpers;
using LetMeHatch.Models;
using LetMeHatch.Core.ClonePipeline;
using StardewModdingAPI;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData.FarmAnimals;
using StardewValley.GameData.Objects;
using static LetMeHatch.EnumsAndStrings.Enums;
using static LetMeHatch.EnumsAndStrings.Strings;
using static Mikew.NestCore.EnumsAndStrings.Strings;
using static Mikew.NestCore.EnumsAndStrings.Strings.ItemIds;
using Object = StardewValley.Object;
using Mikew.NestCore.Helpers;

using static LetMeHatch.ModEntry;
using Mikew.NestCore.Helpers.Localization;

namespace LetMeHatch.Cloning
{
    public partial class ItemManager
    {
        #region Eggs
        public void SetFertilizedEggs(IDictionary<string, ObjectData> objectData)
        {
            foreach (var breedingDataGroup in _loadedFemaleBreedingData.SelectMany(x => x.Value))
            {
                var femaleKey = breedingDataGroup.Key;
                foreach (var male in breedingDataGroup.Value.Males)
                {
                    if (BreedingDataLoader.ShouldUseMearasFertilizedEggs(male.Key, femaleKey))
                    {
                        continue;
                    }
                    var eggs = male.Value.GetEggIDs();
                    var originalEgg = eggs[ItemType.Large] ?? eggs[ItemType.Normal];
                    if (originalEgg != null)
                    {
                        if (!objectData.ContainsKey(originalEgg))
                        {
                            var level = CloningHelper.IsClonedEgg(originalEgg) ? LogLevel.Trace : LogLevel.Error;
                            LoggerHelper.VerboseLog(
                                $"Couldn't create fertilized egg for female '{femaleKey}' with male '{male.Key}': " +
                                $"source egg '{originalEgg}' was not found in Data/Objects. " +
                                $"ClonedSource={CloningHelper.IsClonedEgg(originalEgg)}",
                                level
                            );
                            continue;
                        }
                        var (ClonedEggID, ClonedEggData) = GetFertilizedEgg(
                            objectData[originalEgg],
                            femaleKey,
                            originalEgg
                        );
                        _fertilizedEggsToAdd[ClonedEggID] = ClonedEggData;
                    }
                }
            }
        }

        public (string ClonedEggID, ObjectData ClonedEggData) GetFertilizedEgg(
            ObjectData originalEggData,
            string animalKey,
            string originalEggID
        )
        {
            var clonedEggID = _cloningHelper.GetFertilizedClonedEggID(animalKey, originalEggID);
            var clonedEggData = CreateEggData(originalEggData, animalKey, originalEggID);
            HandleContextTags(clonedEggData, originalEggData, originalEggID);
            if (CloningHelper.IsClonedEgg(originalEggID))
            {
                var sourceAnimal = clonedEggData.CustomFields.TryGetValue("animal", out var existingAnimal)
                    && !string.IsNullOrWhiteSpace(existingAnimal) ? existingAnimal : animalKey;
                Core.Cloning.CloneIdService.TryParseCloneId(originalEggID, out _, out var sourceId, out _);
                var color = clonedEggData.CustomFields.TryGetValue(CustomFieldColorKey, out var existingColor)
                    && Core.Cloning.CloneObjectTexturePolicy.ParseHex(existingColor) is not null ? existingColor
                    : GetColorFromTags(originalEggData.ContextTags) ?? FindColor(clonedEggData, sourceAnimal, sourceId);
                SetCustomFields(clonedEggData, sourceAnimal, originalEggID, color);
            }
            else
            {
                HandleNonClonedEgg(originalEggData, clonedEggData, animalKey, originalEggID);
            }

            return (clonedEggID, clonedEggData);
        }

        private void HandleContextTags(
            ObjectData clonedEggData,
            ObjectData originalEggData,
            string originalEggID
        )
        {
            clonedEggData.ContextTags =
                originalEggData.ContextTags != null ? new(originalEggData.ContextTags) : new();
            clonedEggData.ContextTags.Remove("cloned_egg");
            if (!clonedEggData.ContextTags.Contains("fertilized_egg"))
                clonedEggData.ContextTags.Add("fertilized_egg");
            clonedEggData.CustomFields =
                originalEggData.CustomFields != null ? new(originalEggData.CustomFields) : new();
            clonedEggData.CustomFields["originalEgg"] = originalEggID;
        }

        private void HandleNonClonedEgg(
            ObjectData originalEggData,
            ObjectData clonedEggData,
            string animalKey,
            string originalEggID
        )
        {
            clonedEggData.ContextTags ??= new();

            var color = GetColorFromTags(originalEggData.ContextTags);
            clonedEggData.ContextTags =
                originalEggData.ContextTags == null
                    ? new()
                    : originalEggData.ContextTags.Where(s => !s.StartsWith("color_") && s != "cloned_egg").ToList();
            if (!clonedEggData.ContextTags.Contains("fertilized_egg"))
                clonedEggData.ContextTags.Add("fertilized_egg");
            clonedEggData.CustomFields = new()
            {
                ["animal"] = animalKey,
                ["originalEgg"] = originalEggID
            };
            color ??= FindColor(clonedEggData, animalKey, originalEggID);
            clonedEggData.CustomFields[CustomFieldColorKey] = color;

            clonedEggData.CustomFields["JollyLlama.PrismaticValleyFramework/Color"] =
                "Custom Palette";
            clonedEggData.CustomFields["JollyLlama.PrismaticValleyFramework/Palette"] =
                Colors.GenerateGlowingColorGradient(color, 3);
        }

        private string FindColor(ObjectData clonedEggData, string animalKey, string originalEggID)
        {
            var stringToExtractFrom =
                $"{Game1.farmAnimalData[animalKey].ShopDescription ?? string.Empty} {Game1.farmAnimalData[animalKey].DisplayName} {animalKey}";
            ColorTheItem(_savedColors, ModEntry.Config, stringToExtractFrom, animalKey, originalEggID);
            var color = _savedColors.ItemColors[animalKey];

            var colorTag = GetColorTag(color);
            if (colorTag != null)
            {
                clonedEggData.ContextTags.Add(colorTag);
            }
            return color;
        }

        private string? GetColorTag(string color)
        {
            bool containsColor = _savedColors
                ._colorDictionary.SelectMany(kvp => kvp.Value)
                .Any(innerKvp => innerKvp.Value == color);

            if (containsColor)
            {
                var (colorName, colorHue) = GetKeysByValue(color);
                var colorNameTag = $"color_{colorName.ToLowerInvariant()}";
                var colorHueTag = $"color_{colorHue.ToLowerInvariant()}";
                return GameColorTags.Contains(colorHueTag) ? colorHueTag : colorNameTag;
            }
            return null;
        }

        private void SetCustomFields(
            ObjectData eggData,
            string animalKey,
            string eggID,
            string color
        )
        {
            eggData.CustomFields = new()
            {
                ["animal"] = animalKey,
                ["originalEgg"] = eggID,
                [CustomFieldColorKey] = color,
                ["JollyLlama.PrismaticValleyFramework/Color"] = "Custom Palette",
                ["JollyLlama.PrismaticValleyFramework/Palette"] =
                    Colors.GenerateGlowingColorGradient(color, 3)
            };
        }

        private string? GetColorFromTags(List<string>? contextTags)
        {
            if (contextTags == null)
            {
                return null;
            }
            var color = contextTags.Count <= 0 ? null : Colors.GetColorFromTags(contextTags);

            return color;
        }

        private ObjectData CreateEggData(
            ObjectData originalEggData,
            string animalKey,
            string originalEggID
        )
        {
            var fertilizedEggID = _cloningHelper.GetFertilizedClonedEggID(animalKey, originalEggID);
            var animalName = GameDisplayNames.Animal(animalKey, TranslationHelper.GetPlayerText("gameplay.fallback.animal", "Animal"));
            var clonedEggData = new ObjectData
            {
                Name = fertilizedEggID,
                DisplayName = TranslationHelper.GetPlayerText("fertilizedEgg.name", "Fertilized Egg: {{animalName}}", new { animalName }),
                Description = TranslationHelper.GetPlayerText("fertilizedEgg.description", "It's a fertilized egg."),
                Type = "BasicType",
                Category = StardewValley.Object.EggCategory,
                Price = originalEggData.Price * FertilizedPriceMultiplier,
                Edibility = originalEggData.Edibility + FertilizedEdibilityIncrement,
                CanBeGivenAsGift = originalEggData.CanBeGivenAsGift,
                CanBeTrashed = originalEggData.CanBeTrashed,
                ExcludeFromShippingCollection = originalEggData.ExcludeFromShippingCollection,
                ContextTags = new(),
                CustomFields = new()
            };

            _textureManager.SetTextureAndSpriteIndex(
                clonedEggData,
                originalEggData,
                animalKey,
                originalEggID,
                fertilizedEggID,
                CloneItemType.Egg,
                true
            );

            return clonedEggData;
        }

        public void ReplaceOriginalItemForClone(
            IDictionary<string, FarmAnimalData> gameFarmAnimaldata,
            CloneItemType cloneItemType
        )
        {
            foreach (
                var (animalKey, itemsToAdd) in _itemsToAdd
                    .Where(i => i.Value.ContainsKey(cloneItemType))
                    .Select(i => (i.Key, i.Value[cloneItemType]))
            )
            {
                var animal = gameFarmAnimaldata[animalKey];
                var animalProducts = _savedItemsData.FoundItems[cloneItemType];
                foreach (var (itemID, _) in itemsToAdd)
                {
                    var originalKey = _cloningHelper
                        .GetOriginalItemAndAnimalID(itemID)
                        .OriginalItemID;

                    if (cloneItemType == CloneItemType.Egg && animal.EggItemIds != null)
                    {
                        animal.EggItemIds.RemoveAll(e =>
                            e.ToLower() == originalKey.ToLower() || animalProducts.Contains(e)
                        );
                        animal.EggItemIds.Add(itemID);
                    }
                    foreach (
                        var produceItemId in FarmAnimalProduceReader.Valid(animal.ProduceItemIds).Where(p =>
                            p.ItemId != null
                            && (
                                p.ItemId.ToLower() == originalKey.ToLower()
                                || animalProducts.Contains(p.ItemId)
                            )
                        )
                    )
                    {
                        produceItemId.ItemId = itemID;
                    }
                    foreach (
                        var deluxeProduceItemId in FarmAnimalProduceReader.Valid(animal.DeluxeProduceItemIds).Where(p =>
                            p.ItemId != null
                            && (
                                p.ItemId.ToLower() == originalKey.ToLower()
                                || animalProducts.Contains(p.ItemId)
                            )
                        )
                    )
                    {
                        deluxeProduceItemId.ItemId = itemID;
                    }
                }
            }
        }

        private void SyncEggColors(IDictionary<string, ObjectData> objectData)
        {
            string pattern = @"^Mikew\.letmehatch\.smapi\.(.*)_(\d+)$";
            string patternEgg = @"(^.*_)(\d+)$";
            var normalEggs = new List<string> { AnimalProducts.WhiteEgg, AnimalProducts.BrownEgg };
            foreach (
                var normalEgg in objectData
                    .Keys.Where(obj => Regex.Match(obj, pattern).Success)
                    .Where(o => normalEggs.Contains(Regex.Replace(o, patternEgg, "$2")))
            )
            {
                var largeEgg = Regex.Replace(normalEgg, patternEgg, "$2") switch
                {
                    AnimalProducts.WhiteEgg => AnimalProducts.LargeWhiteEgg,
                    _ => AnimalProducts.LargeBrownEgg
                };
                var largeEggID = Regex.Replace(normalEgg, patternEgg, "$1") + largeEgg;
                if (objectData.ContainsKey(largeEggID))
                {
                    objectData[largeEggID].CustomFields[CustomFieldColorKey] = objectData[
                        normalEgg
                    ].CustomFields[CustomFieldColorKey];
                    objectData[largeEggID].ContextTags = objectData[largeEggID]
                        .ContextTags.Where(s => !s.StartsWith("color_"))
                        .ToList();
                    objectData[largeEggID]
                        .ContextTags.AddRange(
                            objectData[normalEgg].ContextTags.Where(s => s.StartsWith("color_"))
                        );
                }
            }
        }

        public void AddFertilizedEggs(IDictionary<string, ObjectData> data)
        {
            foreach (var (eggID, eggData) in _fertilizedEggsToAdd)
            {
                data[eggID] = eggData;
            }
        }

        public void EditFancyChickensEggs(IDictionary<string, FarmAnimalData> data)
        {
            var fancyChickensKeys = new List<string>
            {
                "Cuckoo Bluebar",
                "Cream Legbar",
                "Lavender Americauna",
                "Dark Olive Egger",
                "Olive Egger",
                "Light Olive Egger",
                "Asil",
                "Buff Orpington",
                "Light Sussex",
                "Salmon Faverolle",
                "Light Easter Egger",
                "Dark Easter Egger",
                "Easter Egger"
            };

            data["Cuckoo Bluebar"].PurchasePrice = 2500;

            foreach (var (_, animalData) in data.Where(a => fancyChickensKeys.Contains(a.Key)))
            {
                UpdateAnimalData(animalData);
            }
        }

        private void UpdateAnimalData(FarmAnimalData animalData)
        {
            animalData.EggItemIds ??= new List<string>();
            animalData.EggItemIds.Clear();
            animalData.ProduceItemIds ??= new();
            animalData.ProduceItemIds.Clear();
            animalData.ProduceItemIds.Add(new FarmAnimalProduce() { Id = "176", ItemId = "176" });
            animalData.DeluxeProduceItemIds ??= new();
            animalData.DeluxeProduceItemIds.Clear();
            animalData.DeluxeProduceItemIds.Add(
                new FarmAnimalProduce() { Id = "174", ItemId = "174" }
            );
        }

        public void RemoveFancyChickensEggs(IDictionary<string, ObjectData> data)
        {
            var fancyChickensEggs = new List<string>
            {
                "cantabilechaos.BFAVChickens_LightBlueEgg",
                "cantabilechaos.BFAVChickens_LargeLightBlueEgg",
                "cantabilechaos.BFAVChickens_OliveEgg",
                "cantabilechaos.BFAVChickens_LargeOliveEgg",
                "cantabilechaos.BFAVChickens_PinkEgg",
                "cantabilechaos.BFAVChickens_LargePinkEgg"
            };

            foreach (var objectKey in data.Keys.Where(o => fancyChickensEggs.Contains(o)).ToList())
            {
                data.Remove(objectKey);
            }
        }

        public void EditNewClonedEggs(IDictionary<string, ObjectData> data)
        {
            AddClonedItems(data);
        }

        public void EditNewFertilizedEggs(IDictionary<string, ObjectData> data)
        {
            if (_fertilizedEggsToAdd.Count < 1)
            {
                SetFertilizedEggs(data);
            }
            AddFertilizedEggs(data);
        }
        #endregion
    }
}
