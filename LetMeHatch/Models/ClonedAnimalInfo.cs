using StardewValley.GameData.FarmAnimals;
using static LetMeHatch.EnumsAndStrings.Enums;

using static LetMeHatch.ModEntry;

namespace LetMeHatch.Models
{
    public class ClonedAnimalInfo
    {
        public string ContentPackID;
        public string FemaleKey;
        public string MaleKey;
        public Dictionary<TextureType, string> Textures;
        // Runtime-only metadata: not part of the content pack's JSON contract.
        internal Dictionary<TextureType, string?> TextureFallbacks { get; } = new();
        internal LetMeHatch.Core.Cloning.MaleCloneTexturePolicy.Layout? TextureLayout { get; set; }
        public FarmAnimalData AnimalData;
        public bool AddAsAlternatePurchase;

        public ClonedAnimalInfo()
        {
            ContentPackID = string.Empty;
            FemaleKey = string.Empty;
            MaleKey = string.Empty;
            AnimalData = new();
            Textures = new();
            AddAsAlternatePurchase = true;
        }
    }

}