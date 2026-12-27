using System;
using System.Text.RegularExpressions;
using LetMeHatch.Config;
using LetMeHatch.Framework;
using Mikew.NestCore.Framework;
using LetMeHatch.Helpers;
using LetMeHatch.Integrations;
using LetMeHatch.Models;
using LetMeHatch.Infrastructure.Smapi;
using LetMeHatch.Infrastructure.Breeding;
using LetMeHatch.Core.Random;
using LetMeHatch.Core.Breeding;
using LetMeHatch.Core.Cloning;
using Mikew.NestCore.Helpers;
using Mikew.NestCore.Framework.Random;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.FarmAnimals;
using static LetMeHatch.EnumsAndStrings.Enums;
using static Mikew.NestCore.EnumsAndStrings.Strings;
using static Mikew.NestCore.EnumsAndStrings.Strings.ItemIds;
using Object = StardewValley.Object;

using static LetMeHatch.ModEntry;

namespace LetMeHatch.Breeding
{
    public class BreedingDataLoader
    {
        private readonly SavedItemsData _savedItemsData;
        private readonly CloningHelper _cloningHelper;
        private readonly Dictionary<
            string,
            Dictionary<string, BreedingDataFemale>
        > _loadedFemaleBreedingData;
        private readonly List<IContentPack> _loadedContentPacks;
        private readonly List<ClonedAnimalInfo> _clonedAnimalsInfoList;
        private readonly HashSet<string> WildEggsIDs;
        private readonly IRoosterControlApi? _roosterControlApi;

        public class ContentPackConfig
        {
            public Dictionary<
                string,
                Dictionary<string, BreedingConfig>
            > BreedingConfigsByPack { get; set; }

            public ContentPackConfig()
            {
                BreedingConfigsByPack = new();
            }
        }

        public BreedingDataLoader(
            IWildEggsApi? wildEggsApi,
            IRoosterControlApi? roosterControlApi,
            Dictionary<string, Dictionary<string, BreedingDataFemale>> loadedFemaleBreedingData,
            List<IContentPack> loadedContentPacks,
            List<ClonedAnimalInfo> clonedAnimalsInfoList,
            SavedItemsData savedItemsData
        )
        {
            WildEggsIDs = wildEggsApi != null ? wildEggsApi.WildEggsIDs : new();
            _roosterControlApi = roosterControlApi;
            _loadedFemaleBreedingData = loadedFemaleBreedingData;
            _loadedContentPacks = loadedContentPacks;
            _clonedAnimalsInfoList = clonedAnimalsInfoList;
            _savedItemsData = savedItemsData;
            _cloningHelper = new CloningHelper(_savedItemsData, new());
        }

        internal void LoadBreedingData()
        {
            _loadedContentPacks.Clear();
            _loadedFemaleBreedingData.Clear();
            foreach (var owned in ModEntry.HelperInstance.ContentPacks.GetOwned())
            {
                // Built-in integration IDs are stable and reserved. Avoid ambiguous file ownership.
                if (string.Equals(owned.Manifest.UniqueID, "Vanilla", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(owned.Manifest.UniqueID, "Mikew.roostersaddon.smapi", StringComparison.OrdinalIgnoreCase))
                {
                    LoggerHelper.VerboseLog($"Ignoring content pack with reserved integration ID '{owned.Manifest.UniqueID}'.", LogLevel.Warn);
                    continue;
                }
                _loadedContentPacks.Add(owned);
            }
            var roosterIntegration = CreateIntegration(
                "Mikew.roostersaddon.smapi",
                "Roosters Hatching and Control Addon",
                IntegrationName.RoosterControlAddon
            );
            var vanillaIntegration = CreateIntegration(
                "Vanilla",
                "Vanilla Game",
                IntegrationName.VanillaGame
            );
            _loadedContentPacks.Add(roosterIntegration);
            _loadedContentPacks.Add(vanillaIntegration);
            foreach (IContentPack contentPack in _loadedContentPacks)
            {
                LoggerHelper.VerboseLog(
                    $"Reading content pack: {contentPack.Manifest.Name} {contentPack.Manifest.Version} from {contentPack.DirectoryPath}"
                );
                if (!contentPack.HasFile("content.json"))
                {
                    LoggerHelper.VerboseLog($"Missing content.json file in content pack", LogLevel.Warn);
                    continue;
                }
                LoadBreedingDataFromContentPack(contentPack);
            }
            ApplyRoosterControlOverrides();
            FilterOutDuplicateClones();
        }

        private IContentPack CreateIntegration(
            string contentPackID,
            string contentPackName,
            IntegrationName integrationName
        )
        {
            var integration = new Integration(integrationName);
            LoggerHelper.VerboseLog($"Creating CP for {integrationName} Integration.");
            return ModEntry.HelperInstance.ContentPacks.CreateTemporary(
                directoryPath: EnsureIntegrationDirectory(contentPackName),
                id: contentPackID,
                name: contentPackName,
                description: "...",
                author: "...",
                version: new SemanticVersion(1, 0, 0)
            );
        }

        private static string EnsureIntegrationDirectory(string contentPackName)
        {
#if LMH_DEV
            return Path.Combine(ModEntry.HelperInstance.DirectoryPath, $"data/Integrations/{contentPackName}");
#else
            // Release doesn't copy data/. Materialize the complete exact built-in pack
            // from embedded JSON and PNG resources beneath a content-addressed cache.
            var prefix = $"data/Integrations/{contentPackName}/";
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var (path, json) in LetMeHatch.Generated.EmbeddedTextFiles.Files)
                if (path.StartsWith(prefix, StringComparison.Ordinal))
                    files.Add(path.Substring(prefix.Length), System.Text.Encoding.UTF8.GetBytes(json));

            var assembly = typeof(BreedingDataLoader).Assembly;
            var resourcePrefix = $"LMH.Integration/{contentPackName}/";
            foreach (var resource in assembly.GetManifestResourceNames())
            {
                var normalized = resource.Replace('\\', '/');
                if (!normalized.StartsWith(resourcePrefix, StringComparison.Ordinal))
                    continue;
                using var stream = assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Missing integration resource '{resource}'.");
                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                files.Add(normalized.Substring(resourcePrefix.Length), buffer.ToArray());
            }

            return IntegrationPackMaterializer.Publish(
                Path.Combine(ModEntry.HelperInstance.DirectoryPath, ".lmh-integration-cache-b23"),
                files);
#endif
        }

        private void LoadBreedingDataFromContentPack(IContentPack contentPack)
        {
            var breedingDataDic = contentPack.ReadJsonFile<Dictionary<string, BreedingDataFemale>>(
                "content.json"
            )!;

            // Filter out breeding data with invalid females
            var allExpectedAbsent = FilterFemales(breedingDataDic, contentPack.Manifest.UniqueID);
            if (breedingDataDic.Count == 0 && allExpectedAbsent)
            {
                LoggerHelper.VerboseLog($"No active breeding entries for optional integration '{contentPack.Manifest.UniqueID}'.", LogLevel.Debug);
                return;
            }
            _loadedFemaleBreedingData[contentPack.Manifest.UniqueID] = breedingDataDic;
        }

        private bool FilterFemales(
            Dictionary<string, BreedingDataFemale> femalesData,
            string contentPackID
        )
        {
            var femalesToRemove = new List<string>();
            var expectedRemovals = 0;
            var originalCount = femalesData.Count;

            foreach (var femaleData in femalesData)
            {
                if (Game1.farmAnimalData.ContainsKey(femaleData.Key))
                {
                    var emptyGeneratedRow = femaleData.Value.Males.Count == 0
                        && BreedingProviderAvailability.IsExpectedEmptyGeneratedFemale(contentPackID, femaleData.Key, IsProviderInstalled);
                    var allMalesExpectedAbsent = FilterMales(femaleData.Value.Males, femaleData.Key, contentPackID);
                    if (femaleData.Value.Males.Count <= 0)
                    {
                        femalesToRemove.Add(femaleData.Key);
                        var expected = emptyGeneratedRow || allMalesExpectedAbsent;
                        if (expected) expectedRemovals++;
                        LoggerHelper.VerboseLog(
                            $"Removing female '{femaleData.Key}' because it has no valid males.",
                            expected ? LogLevel.Debug : LogLevel.Warn
                        );
                    }
                }
                else
                {
                    femalesToRemove.Add(femaleData.Key);
                    var expected = BreedingProviderAvailability.IsExpectedMissingAnimal(contentPackID, femaleData.Key, IsProviderInstalled);
                    if (expected) expectedRemovals++;
                    LoggerHelper.VerboseLog(
                        $"Removing female '{femaleData.Key}' because it's not found in the game data.",
                        expected ? LogLevel.Debug : LogLevel.Warn
                    );
                }
            }
            foreach (var key in femalesToRemove)
            {
                femalesData.Remove(key);
            }
            return originalCount > 0 && expectedRemovals == originalCount;
        }

        private static bool IsProviderInstalled(string id) => HelperInstance.ModRegistry.IsLoaded(id);

        private bool FilterMales(
            Dictionary<string, BreedingDataMale> males,
            string femaleKey,
            string contentPackID = ""
        )
        {
            var malesToRemove = new List<string>();
            var originalCount = males.Count;
            var expectedRemovals = 0;
            var malesToAdd = new List<KeyValuePair<string, BreedingDataMale>>();
            foreach (var male in males)
            {
                // LoggerHelper.VerboseLog($"Processing {male.Key}...");
                if (Game1.farmAnimalData.ContainsKey(male.Key) || male.Key == femaleKey)
                {
                    UpdateMissingEggs(male, femaleKey);
                    if (male.Key == femaleKey)
                    {
                        // LoggerHelper.VerboseLog($"{male.Key}={femaleKey}");
                        var oldData = male.Value;
                        var newMaleKey = CloningHelper.GetClonedAnimalID(contentPackID, femaleKey);
                        var newMaleBreedingData = new BreedingDataMale()
                        {
                            AdjustableMaleChances = oldData.AdjustableMaleChances,
                            BoostByMale = oldData.BoostByMale,
                            MaleChance = oldData.MaleChance,
                            EggsIDs = oldData.CloneConfiguredEggs(),
                            Enabled = oldData.Enabled
                        };
                        newMaleBreedingData.SetEggIDs(oldData.GetEggIDs());
                        var newMale = new KeyValuePair<string, BreedingDataMale>(
                            newMaleKey,
                            newMaleBreedingData
                        );
                        malesToAdd.Add(newMale);
                        malesToRemove.Add(male.Key);
                    }
                }
                else
                {
                    malesToRemove.Add(male.Key);
                    var expected = BreedingProviderAvailability.IsExpectedMissingAnimal(contentPackID, male.Key, IsProviderInstalled);
                    if (expected) expectedRemovals++;
                    LoggerHelper.VerboseLog(
                        $"Removing male '{male.Key}' from female '{femaleKey}' because it's not found in the game data.",
                        expected ? LogLevel.Debug : LogLevel.Warn
                    );
                }
            }
            foreach (var key in malesToRemove)
            {
                //  LoggerHelper.VerboseLog($"Removing {key}...");
                males.Remove(key);
            }
            foreach (var (key, value) in malesToAdd)
            {
                // LoggerHelper.VerboseLog($"Adding {key}...");
                males.Add(key, value);
            }
            return originalCount > 0 && expectedRemovals == originalCount;
        }

        private void FilterOutDuplicateClones()
        {
            _clonedAnimalsInfoList.Clear();
            var femaleBredingData = _loadedFemaleBreedingData.SelectMany(x => x.Value.Values);
            var maleClones = _loadedFemaleBreedingData.SelectMany(kvp =>
                kvp.Value.Select(innerKvp =>
                    innerKvp
                        .Value.Males.Where(m => m.Key.EndsWith("Male"))
                        .Select(m => new
                        {
                            ContentPackID = kvp.Key,
                            FemaleKey = innerKvp.Key,
                            Male = m.Key
                        })
                )
            );
            var groupedMales = maleClones.SelectMany(x => x).GroupBy(x => x.FemaleKey);

            foreach (var group in groupedMales)
            {
                var femaleKey = group.Key;
                var chosenMale = group.FirstOrDefault(
                    g => g.ContentPackID == "Vanilla",
                    group.First()
                );
                var cloneInfo = _loadedFemaleBreedingData[chosenMale.ContentPackID][
                    chosenMale.FemaleKey
                ].CloneConfig;
                cloneInfo.ContentPackID = chosenMale.ContentPackID;
                cloneInfo.FemaleKey = chosenMale.FemaleKey;
                cloneInfo.MaleKey = chosenMale.Male;
                LoggerHelper.VerboseLog(
                    $"Found cloned male from {chosenMale.Male} from content pack {chosenMale.ContentPackID}"
                );
                if (!_clonedAnimalsInfoList.Contains(cloneInfo))
                {
                    _clonedAnimalsInfoList.Add(cloneInfo);
                }

                // Remove duplicates
                foreach (var male in group)
                {
                    if (cloneInfo.MaleKey.Equals(male.Male))
                    {
                        continue;
                    }
                    // Remove the duplicate male from the data
                    foreach (var fd in _loadedFemaleBreedingData.Values)
                    {
                        foreach (var bd in fd.Values.ToList())
                        {
                            if (bd.Males.ContainsKey(male.Male))
                            {
                                bd.Males.Remove(male.Male);
                                LoggerHelper.VerboseLog($"Removing duplicate '{male.Male}'.", LogLevel.Warn);
                            }
                        }
                    }
                }
            }

            FilterOutEmptyFemaleBreedingData(_loadedFemaleBreedingData);
        }

        private void ApplyRoosterControlOverrides()
        {
            if (_roosterControlApi is null || _roosterControlApi.ApiVersion < 3)
                return;

            if (!_loadedFemaleBreedingData.TryGetValue("Mikew.roostersaddon.smapi", out var roosterControlData))
                return;

            var eggIds = _roosterControlApi.GetResolvedEggItemIds();

            foreach (var (femaleKey, femaleData) in roosterControlData)
            {
                foreach (var (maleKey, maleData) in femaleData.Males)
                {
                    var eggs = ResolveEggIdsForMaleKey(maleKey, eggIds);
                    if (string.IsNullOrWhiteSpace(eggs.NormalEggId) && string.IsNullOrWhiteSpace(eggs.LargeEggId))
                        continue;

                    maleData.EggsIDs[ItemType.Normal] = eggs.NormalEggId ?? string.Empty;
                    maleData.EggsIDs[ItemType.Large] = eggs.LargeEggId ?? string.Empty;
                    maleData.EggsIDs[ItemType.FertilizedEgg] = string.Empty;

                    var finalEggs = new Dictionary<ItemType, string?>
                    {
                        [ItemType.Normal] = eggs.NormalEggId,
                        [ItemType.Large] = eggs.LargeEggId,
                        [ItemType.FertilizedEgg] = ResolveFertilizedEggIdForOverride(femaleKey, maleKey, eggs.NormalEggId, eggs.LargeEggId)
                    };

                    maleData.SetEggIDs(finalEggs);
                }
            }
        }

        private static (string? NormalEggId, string? LargeEggId) ResolveEggIdsForMaleKey(
            string maleKey,
            IReadOnlyDictionary<string, string> eggIds)
        {
            return maleKey.Trim() switch
            {
                "cockwhite" or "White Rooster" => (
                    GetEggId(eggIds, "WhiteEgg"),
                    GetEggId(eggIds, "LargeWhiteEgg")
                ),
                "cockbrown" or "Rooster" => (
                    GetEggId(eggIds, "BrownEgg"),
                    GetEggId(eggIds, "LargeBrownEgg")
                ),
                "cockblue" or "Blue Rooster" => (
                    GetEggId(eggIds, "BlueEgg"),
                    GetEggId(eggIds, "LargeBlueEgg")
                ),
                "cockvoid" or "Cockatrice" => (
                    GetEggId(eggIds, "VoidEgg"),
                    GetEggId(eggIds, "LargeVoidEgg")
                ),
                "cockgold" => (
                    GetEggId(eggIds, "GoldEgg"),
                    GetEggId(eggIds, "LargeGoldEgg")
                ),
                _ => (null, null),
            };
        }

        private string? ResolveFertilizedEggIdForOverride(
            string femaleKey,
            string maleKey,
            string? normalEggId,
            string? largeEggId)
        {
            var originalEgg = !string.IsNullOrWhiteSpace(largeEggId) ? largeEggId : normalEggId;
            if (string.IsNullOrWhiteSpace(originalEgg))
                return null;

            if (ShouldUseNativeMearaFertilizedEgg(maleKey, normalEggId, largeEggId))
                return GetMearaFertilizedEggID(femaleKey, maleKey);

            return _cloningHelper.GetFertilizedClonedEggID(femaleKey, originalEgg);
        }

        private static bool ShouldUseNativeMearaFertilizedEgg(string maleKey, string? normalEggId, string? largeEggId)
        {
            if (!ModIdEvaluator.Evaluate("Meara.Roosters", HelperInstance.ModRegistry))
                return false;

            return maleKey switch
            {
                "cockwhite" => string.Equals(normalEggId, AnimalProducts.WhiteEgg, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(largeEggId, AnimalProducts.LargeWhiteEgg, StringComparison.OrdinalIgnoreCase),
                "cockbrown" => string.Equals(normalEggId, AnimalProducts.BrownEgg, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(largeEggId, AnimalProducts.LargeBrownEgg, StringComparison.OrdinalIgnoreCase),
                "cockblue" => string.Equals(normalEggId, CustomItems.MearaBlueEgg, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(largeEggId, CustomItems.MearaLargeBlueEgg, StringComparison.OrdinalIgnoreCase),
                "cockvoid" => string.Equals(normalEggId, AnimalProducts.VoidEgg, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(largeEggId, CustomItems.MearaLargeVoidEgg, StringComparison.OrdinalIgnoreCase),
                "cockgold" => string.Equals(normalEggId, AnimalProducts.GoldenEgg, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(largeEggId, CustomItems.MearaLargeGoldEgg, StringComparison.OrdinalIgnoreCase),
                _ => false,
            };
        }

        private static string? GetEggId(IReadOnlyDictionary<string, string> eggIds, string eggKind)
            => eggIds.TryGetValue(eggKind, out var eggId) && !string.IsNullOrWhiteSpace(eggId)
                ? eggId
                : null;

        private void FilterOutEmptyFemaleBreedingData(
            Dictionary<string, Dictionary<string, BreedingDataFemale>> loadedBreedingData
        )
        {
            // Create a copy of the keys to avoid modifying the collection while iterating
            var keysToRemove = loadedBreedingData
                .Where(x => !x.Value.Any(y => y.Value.Males.Any()))
                .Select(x => x.Key)
                .ToList();

            // Remove the items that don't have any males
            foreach (var key in keysToRemove)
            {
                loadedBreedingData.Remove(key);
                LoggerHelper.VerboseLog(
                        $"Removing breeding content pack '{key}' because it has no valid male entries.",
                        LogLevel.Warn
                    );
            }

            // Filter out the inner items that don't have any males
            foreach (var kvp in loadedBreedingData.ToList())
            {
                var innerKeysToRemove = kvp
                    .Value.Where(y => !y.Value.Males.Any())
                    .Select(y => y.Key)
                    .ToList();

                foreach (var innerKey in innerKeysToRemove)
                {
                    kvp.Value.Remove(innerKey);
                    LoggerHelper.VerboseLog(
                        $"Removing '{innerKey}' because it has no males.",
                        LogLevel.Warn
                    );
                }
            }
        }

        private void UpdateMissingEggs(
            KeyValuePair<string, BreedingDataMale> male,
            string femaleKey
        )
        {
                var eggs = male.Value.EggsIDs;
                var foundEggs = FindEgg(femaleKey, Game1.farmAnimalData[femaleKey]);
                foreach (var eggType in eggs.Keys.Where(e => e != ItemType.FertilizedEgg))
                {
                var configuredEgg = eggs[eggType].Primary;
                var foundEgg = string.IsNullOrWhiteSpace(configuredEgg)
                    ? foundEggs[eggType]
                    : configuredEgg;
                male.Value.SetEggID(eggType, foundEgg);
                }
            var finalEggs = male.Value.GetEggIDs();
            var originalEgg = finalEggs[ItemType.Large] ?? finalEggs[ItemType.Normal];
            originalEgg ??= AnimalProducts.WhiteEgg;
            bool isFertilizedEggEmpty = eggs[ItemType.FertilizedEgg].IsEmptyOrWhitespace();
            string? fertilizedEggID;

            if (isFertilizedEggEmpty)
            {
                if (ShouldUseMearasFertilizedEggs(male.Key, femaleKey))
                {
                    fertilizedEggID = GetMearaFertilizedEggID(femaleKey, male.Key);
                }
                else
                {
                    // LoggerHelper.VerboseLog(
                    //     $"Found Eggs for {femaleKey}:\nNormal: {finalEggs[ItemOrEggType.Normal]}\nLarge: {finalEggs[ItemOrEggType.Large]}"
                    // );
                    fertilizedEggID = _cloningHelper.GetFertilizedClonedEggID(
                        femaleKey,
                        originalEgg
                    );
                }
            }
            else
            {
                fertilizedEggID = eggs[ItemType.FertilizedEgg].Primary;
            }
            var fertilizedEgg = fertilizedEggID;
            male.Value.SetEggID(ItemType.FertilizedEgg, fertilizedEgg);
        }

        public static bool ShouldUseMearasFertilizedEggs(string roosterKey, string femaleKey)
        {
            var hasMearaRoostersMod = ModIdEvaluator.Evaluate("Meara.Roosters", HelperInstance.ModRegistry);

            var malesForMearaMod = new string[]
            {
                "cockwhite",
                "cockbrown",
                "cockblue",
                "cockvoid",
                "cockgold"
            };

            bool isMaleForMearaMod = malesForMearaMod.Contains(roosterKey);
            bool result = hasMearaRoostersMod && isMaleForMearaMod;
            return result;
        }

        private string GetMearaFertilizedEggID(string femaleKey, string maleKey)
        {
            var chickenTypes = new Dictionary<string, string>
            {
                { VanillaAnimals.WhiteChicken, CustomItems.FertilizedWhiteEgg },
                { VanillaAnimals.BrownChicken, CustomItems.FertilizedBrownEgg },
                { VanillaAnimals.BlueChicken, CustomItems.FertilizedBlueEgg },
                { VanillaAnimals.VoidChicken, CustomItems.FertilizedVoidEgg },
                { VanillaAnimals.GoldenChicken, CustomItems.FertilizedGoldEgg },
            };

            if (chickenTypes.TryGetValue(femaleKey, out var fertilizedEggId))
            {
                return fertilizedEggId;
            }

            var cockTypes = new Dictionary<string, string>
            {
                { "cockwhite", CustomItems.FertilizedWhiteEgg },
                { "cockbrown", CustomItems.FertilizedBrownEgg },
                { "cockblue", CustomItems.FertilizedBlueEgg },
                { "cockgold", CustomItems.FertilizedVoidEgg },
                { "cockvoid", CustomItems.FertilizedGoldEgg },
            };

            if (cockTypes.TryGetValue(maleKey, out fertilizedEggId))
            {
                return fertilizedEggId;
            }

            return "";
        }


        private static DateOnly ToDateOnly(int year, Season season, int dayOfMonth)
        {
            var month = season switch
            {
                Season.Spring => 3,
                Season.Summer => 6,
                Season.Fall => 9,
                Season.Winter => 12,
                _ => 1
            };

            var safeYear = year <= 0 ? 1 : year;
            var safeDay = Math.Clamp(dayOfMonth, 1, 28);

            return new DateOnly(safeYear, month, safeDay);
        }

        private Dictionary<ItemType, string?> FindEgg(string femaleKey, FarmAnimalData animalData)
        {
            var foundEggs = GetVanillaEggsID(femaleKey);
            if (foundEggs.Any(e => e.Value == null))
            {
                if (
                    _savedItemsData.AnimalItemRelation.ContainsKey(femaleKey)
                    && _savedItemsData.AnimalItemRelation[femaleKey][CloneItemType.Egg] != null
                )
                {
                    ProcessModData(femaleKey, foundEggs);
                }
                else
                {
                    ProcessGameData(animalData, foundEggs);
                }
                if (
                    string.IsNullOrEmpty(foundEggs[ItemType.Normal])
                    && string.IsNullOrEmpty(foundEggs[ItemType.Large])
                )
                {
                    foundEggs[ItemType.Normal] = AnimalProducts.WhiteEgg;
                    _savedItemsData.AnimalItemRelation.TryAdd(femaleKey, new());
                    _savedItemsData.AnimalItemRelation[femaleKey].TryAdd(CloneItemType.Egg, new());
                    _savedItemsData.AnimalItemRelation[femaleKey][CloneItemType.Egg] ??= new();
                    _savedItemsData.AnimalItemRelation[femaleKey][CloneItemType.Egg]![
                        ItemType.Normal
                    ] = AnimalProducts.WhiteEgg;
                    _savedItemsData.AnimalItemRelation[femaleKey][CloneItemType.Egg]![
                        ItemType.Large
                    ] = string.Empty;
                }
            }
            return foundEggs;
        }

        private void ProcessModData(string femaleKey, Dictionary<ItemType, string?> foundEggs)
        {
            var animalEggRelation = _savedItemsData.AnimalItemRelation[femaleKey][
                CloneItemType.Egg
            ]!;
            var normalEggId = animalEggRelation[ItemType.Normal];
            var largeEggId = animalEggRelation[ItemType.Large];
            foundEggs[ItemType.Normal] = !string.IsNullOrEmpty(normalEggId)
                ? _cloningHelper.GetClonedItemID(
                    femaleKey,
                    normalEggId,
                    CloneItemType.Egg,
                    ItemType.Normal
                )
                : null;
            foundEggs[ItemType.Large] = !string.IsNullOrEmpty(largeEggId)
                ? _cloningHelper.GetClonedItemID(
                    femaleKey,
                    largeEggId,
                    CloneItemType.Egg,
                    ItemType.Large
                )
                : null;
        }

        private void ProcessGameData(
            FarmAnimalData animalData,
            Dictionary<ItemType, string?> foundEggs
        )
        {
            var eggsList = animalData.EggItemIds;
            var produceItemIds = FarmAnimalProduceReader.All(animalData).Distinct();
            var allEggIds = GetEggIdsFromGameData(eggsList, produceItemIds);
            var largeEggs = allEggIds.Where(e => IsLargeEgg(e)).ToList();
            var normalEggs = allEggIds.Except(largeEggs).ToList();
            foundEggs[ItemType.Normal] ??= normalEggs.FirstOrDefault();
            foundEggs[ItemType.Large] ??= largeEggs.FirstOrDefault();
        }

        private List<string> GetEggIdsFromGameData(
            List<string> eggsList,
            IEnumerable<FarmAnimalProduce> produceItemIds
        )
        {
            var eggIds = new List<string>();
            if (eggsList != null)
            {
                eggIds.AddRange(eggsList.Where(e => IsEgg(e)));
            }
            eggIds.AddRange(produceItemIds.Select(p => p.ItemId).Where(p => IsEgg(p)));
            return eggIds.Distinct().ToList();
        }

        private bool IsEgg(string itemId)
        {
            return !string.IsNullOrWhiteSpace(itemId)
                && Game1.objectData.TryGetValue(itemId, out var item)
                && (item.Category == Object.EggCategory
                    || Regex.IsMatch(itemId, @"\b(egg)\b", RegexOptions.IgnoreCase));
        }

        private bool IsLargeEgg(string eggId)
        {
            var VanillaLargeEggs = new string[]
            {
                AnimalProducts.LargeBrownEgg,
                AnimalProducts.LargeWhiteEgg
            };
            return Regex.IsMatch(eggId, @"(large|giant|big)", RegexOptions.IgnoreCase)
                || (
                    CloningHelper.IsClonedEgg(eggId)
                    && VanillaLargeEggs.Contains(
                        _cloningHelper.GetOriginalItemAndAnimalID(eggId).OriginalItemID
                    )
                );
        }

        private Dictionary<ItemType, string?> GetVanillaEggsID(string animalKey)
        {
            (string? NormalEgg, string? NormalLargeEgg) eggs = (null, null);
            if (VanillaAnimals.AnimalKeys.Contains(animalKey))
            {
                eggs = animalKey switch
                {
                    VanillaAnimals.WhiteChicken
                        => (AnimalProducts.WhiteEgg, AnimalProducts.LargeWhiteEgg),
                    VanillaAnimals.BrownChicken
                        => (AnimalProducts.BrownEgg, AnimalProducts.LargeBrownEgg),
                    VanillaAnimals.VoidChicken => (AnimalProducts.VoidEgg, null),
                    VanillaAnimals.GoldenChicken => (AnimalProducts.GoldenEgg, null),
                    VanillaAnimals.Duck => (AnimalProducts.DuckEgg, null),
                    VanillaAnimals.Ostrich => (AnimalProducts.OstrichEgg, null),
                    VanillaAnimals.Dinosaur => (AnimalProducts.DinoEgg, null),
                    _ => eggs
                };
            }
            return new()
            {
                [ItemType.Normal] = eggs.NormalEgg,
                [ItemType.Large] = eggs.NormalLargeEgg,
            };
        }

        public void RunHatchingSystem(
            IDictionary<string, FarmAnimalData> farmAnimalsData,
            ModConfig config,
            Dictionary<string, Dictionary<string, BreedingConfig>> breedingConfigsByPack
        )
        {
            var validBreedingData = GetBreedingDataGroupedByFemale();
            var scopeKeys = BuildBreedingScopeKeys(validBreedingData);
            var coopIndex = SmapiCoopBreedingIndexFactory.Build(Game1.getFarm());
            var planner = new DefaultBreedingPlanner();
            var executor = new BreedingPlanExecutor(WildEggsIDs);
            var validator = new BreedingPlanValidator();

            var sharedRng = config.DeterministicBreedingRng ? null : new GameRandomProvider();
            foreach (var (femaleKey, breedingDataList) in validBreedingData)
            {
                IRandomProvider rng;
                int seed;
                if (config.DeterministicBreedingRng)
                {
                    seed = DeterministicSeed.For(
                        Game1.uniqueIDForThisGame,
                        Game1.Date.Year,
                        Game1.Date.Season,
                        Game1.Date.DayOfMonth,
                        femaleKey,
                        "hatching"
                    );
                    rng = new SeededRandomProvider(seed);
                }
                else
                {
                    seed = 0;
                    rng = sharedRng!;
                }

                foreach (var male in breedingDataList.SelectMany(x => x.BreedingData.Males))
                {
                    var qty = coopIndex.GetMaleQuantityForFemale(male.Key, femaleKey);
                    male.Value.SetQuantity(qty);
                }

                var plan = planner.BuildPlan(
                    new BreedingPlanInput(
                        InGameDate: ToDateOnly(Game1.Date.Year, Game1.Date.Season, Game1.Date.DayOfMonth),
                        Seed: seed,
                        Rng: rng,
                        OnlyFertilizedEggs: config.OnlyFertilizedEggs,
                        DailyLuckBonus: config.DailyLuckBonus,
                        ScopeAnimalKeys: scopeKeys,
                        FemaleKey: femaleKey,
                        Candidates: breedingDataList.ToList(),
                        BreedingConfigsByPack: breedingConfigsByPack
                    )
                );

                validator.ValidateOrThrow(plan);

                executor.Apply(farmAnimalsData, plan);
            }
        }


        public IReadOnlyList<BreedingPlan> BuildPlansForToday(
            IDictionary<string, FarmAnimalData> farmAnimalsData,
            ModConfig config,
            Dictionary<string, Dictionary<string, BreedingConfig>> breedingConfigsByPack,
            string? femaleKeyFilter = null
        )
        {
            var validBreedingData = GetBreedingDataGroupedByFemale();
            if (!string.IsNullOrWhiteSpace(femaleKeyFilter))
            {
                validBreedingData = validBreedingData
                    .Where(kvp => string.Equals(kvp.Key, femaleKeyFilter, StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
            }

            var scopeKeys = BuildBreedingScopeKeys(validBreedingData);
            var coopIndex = SmapiCoopBreedingIndexFactory.Build(Game1.getFarm());
            var planner = new DefaultBreedingPlanner();

            var sharedRng = config.DeterministicBreedingRng ? null : new GameRandomProvider();
            var plans = new List<BreedingPlan>();

            foreach (var (femaleKey, breedingDataList) in validBreedingData)
            {
                IRandomProvider rng;
                int seed;

                if (config.DeterministicBreedingRng)
                {
                    seed = DeterministicSeed.For(
                        Game1.uniqueIDForThisGame,
                        Game1.Date.Year,
                        Game1.Date.Season,
                        Game1.Date.DayOfMonth,
                        femaleKey,
                        "hatching"
                    );
                    rng = new SeededRandomProvider(seed);
                }
                else
                {
                    seed = 0;
                    rng = sharedRng!;
                }

                foreach (var male in breedingDataList.SelectMany(x => x.BreedingData.Males))
                {
                    var qty = coopIndex.GetMaleQuantityForFemale(male.Key, femaleKey);
                    male.Value.SetQuantity(qty);
                }

                var plan = planner.BuildPlan(
                    new BreedingPlanInput(
                        InGameDate: ToDateOnly(Game1.Date.Year, Game1.Date.Season, Game1.Date.DayOfMonth),
                        Seed: seed,
                        Rng: rng,
                        OnlyFertilizedEggs: config.OnlyFertilizedEggs,
                        DailyLuckBonus: config.DailyLuckBonus,
                        ScopeAnimalKeys: scopeKeys,
                        FemaleKey: femaleKey,
                        Candidates: breedingDataList.ToList(),
                        BreedingConfigsByPack: breedingConfigsByPack
                    )
                );

                plans.Add(plan);
            }

            return plans;
        }


        private static IReadOnlyCollection<string> BuildBreedingScopeKeys(
            IReadOnlyDictionary<string, IEnumerable<(string ContentPackID, BreedingDataFemale BreedingData)>> byFemale
        )
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (femaleKey, list) in byFemale)
            {
                if (!string.IsNullOrWhiteSpace(femaleKey))
                {
                    keys.Add(femaleKey);
                }

                foreach (var (_, breedingData) in list)
                {
                    if (breedingData?.Males is null)
                    {
                        continue;
                    }

                    foreach (var maleKey in breedingData.Males.Keys)
                    {
                        if (!string.IsNullOrWhiteSpace(maleKey))
                        {
                            keys.Add(maleKey);
                        }
                    }
                }
            }

            return keys;
        }



        private Dictionary<
            string,
            IEnumerable<(string ContentPackID, BreedingDataFemale BreedingData)>
        > GetBreedingDataGroupedByFemale()
        {
            return _loadedFemaleBreedingData
                .SelectMany(x => x.Value.Select(y => (x.Key, BreedingData: y)))
                .GroupBy(x => x.BreedingData.Key)
                .ToDictionary(x => x.Key, x => x.Select(y => (y.Key, y.BreedingData.Value)));
        }
    }
}
