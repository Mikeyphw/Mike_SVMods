using System.Text.RegularExpressions;
using LetMeHatch.Cloning;
using LetMeHatch.Core.Cloning;
using LetMeHatch.Helpers;
using LetMeHatch.Models;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley.GameData.Objects;
using static LetMeHatch.EnumsAndStrings.Enums;
using static LetMeHatch.ModEntry;

namespace LetMeHatch.GameAssetManagement
{
    /// <summary>Records object clone mappings for machines and assigns per-clone texture assets.</summary>
    public class TextureManager
    {
        private readonly Dictionary<string, Dictionary<TextureInfoType, ItemTextureInfo>> _clonedItemsTextureInfo;

        public TextureManager(
            SavedColors savedColors,
            CloningHelper cloningHelper,
            Dictionary<string, Dictionary<TextureInfoType, ItemTextureInfo>> clonedItemsTextureInfo)
        {
            _clonedItemsTextureInfo = clonedItemsTextureInfo;
        }

        public void SetTextureAndSpriteIndex(
            ObjectData clonedData,
            ObjectData originalData,
            string animalKey,
            string originalID,
            string clonedID,
            CloneItemType cloneItemType,
            bool isFertilized = false)
        {
            var texture = CloneObjectTexturePolicy.AssetName(ModManifestInstance.UniqueID, clonedID);
            var isColored = CloneObjectTexturePolicy.ShouldTint(ModEntry.Config.UseDynamicCloneTextures,
                ModEntry.Config.DynamicCloneTintMode, ModEntry.Config.ColorClonedMilk,
                cloneItemType == CloneItemType.Milk ? "Milk" : "");

            // Always write independent records. Fertilization must not mutate the source clone's
            // mapping (machine triggers also consume this index).
            _clonedItemsTextureInfo[clonedID] = new()
            {
                [TextureInfoType.Original] = new(originalID, originalData.SpriteIndex, cloneItemType, originalData.Texture, isColored),
                [TextureInfoType.Cloned] = new(clonedID, 0, cloneItemType, texture, isColored)
            };
            clonedData.Texture = texture;
            clonedData.SpriteIndex = 0;
        }

        public void LoadTextureFromContentPack(
            string assetName,
            List<ClonedAnimalInfo> clonedAnimalsInfoList,
            List<IContentPack> loadedContentPacks,
            AssetRequestedEventArgs e,
            AssetLoadPriority priority
        )
        {
            foreach (var info in clonedAnimalsInfoList)
            {
                foreach (var (textureType, texture) in info.Textures)
                {
                    if (string.Equals(texture, assetName, StringComparison.OrdinalIgnoreCase))
                    {
                        var contentPack = loadedContentPacks.Find(cp =>
                            cp.Manifest.UniqueID == info.ContentPackID
                        );

                        if (contentPack != null)
                        {
                            string pattern = @"^Animals/MaleClones/([^/]+)/([^/]+)/([^/]+)$";
                            Match match = Regex.Match(assetName, pattern, RegexOptions.IgnoreCase);
                            if (match.Success)
                            {
                                string result =
                                    $"textures/{info.FemaleKey}/{match.Groups[3].Value}.png";

                                try
                                {
                                    var texturePath = contentPack.ModContent.Load<Texture2D>(
                                        result
                                    );
                                    e.LoadFrom(() => texturePath, priority);
                                }
                                catch (Exception ex)
                                {
                                    LoggerHelper.VerboseLog($"Error loading texture: {ex.Message}");
                                }
                            }
                        }
                    }
                }
            }
        }

    }
}
