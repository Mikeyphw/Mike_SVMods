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
using LetMeHatch.Utilities;

namespace LetMeHatch.Cloning
{
    public partial class ItemManager
    {
        // Dependencies
        private readonly Dictionary<
            string,
            Dictionary<string, BreedingDataFemale>
        > _loadedFemaleBreedingData;
        private readonly SavedItemsData _savedItemsData;
        private readonly SavedColors _savedColors;
        private readonly CloningHelper _cloningHelper;
        private readonly TextureManager _textureManager;
        private readonly Dictionary<
            string,
            Dictionary<CloneItemType, Dictionary<string, ObjectData>>
        > _itemsToAdd;
        private readonly List<OutputItemCloneInfo> _outpuItemsToClone;
        private readonly Dictionary<string, ObjectData> _fertilizedEggsToAdd;

        // Public Properties

        internal List<string> GameColorTags { get; set; } = new();

        public ItemManager(
            TextureManager textureManager,
            SavedItemsData savedItemsData,
            SavedColors savedColors,
            CloningHelper cloningHelper,
            Dictionary<string, Dictionary<string, BreedingDataFemale>> loadedFemaleBreedingData,
            Dictionary<
                string,
                Dictionary<CloneItemType, Dictionary<string, ObjectData>>
            > itemsToAdd,
            List<OutputItemCloneInfo> outpuItemsToClone,
            Dictionary<string, ObjectData> fertilizedEggsToAdd
        )
        {
            _textureManager = textureManager;
            _savedItemsData = savedItemsData;
            _savedColors = savedColors;
            _cloningHelper = cloningHelper;
            _loadedFemaleBreedingData = loadedFemaleBreedingData;
            _itemsToAdd = itemsToAdd;
            _fertilizedEggsToAdd = fertilizedEggsToAdd;
            _outpuItemsToClone = outpuItemsToClone;
        }
    }
}
