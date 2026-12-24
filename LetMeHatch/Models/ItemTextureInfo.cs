using Microsoft.Xna.Framework;
using LetMeHatch.Core.Cloning;
using static LetMeHatch.EnumsAndStrings.Enums;
using static Mikew.NestCore.EnumsAndStrings.Strings;

using static LetMeHatch.ModEntry;

namespace LetMeHatch.Models
{
    public class ItemTextureInfo
    {
        public string TextureName { get; set; }
        public string ID { get; set; }
        public int SpriteIndex { get; set; }
        public CloneItemType ItemType { get; set; }
        public bool IsColored { get; set; }

        public ItemTextureInfo(
            string id,
            int spriteIndex,
            CloneItemType cloneItemType,
            string? textureName = null,
            bool isColored = true
        )
        {
            ID = id;
            SpriteIndex = spriteIndex;
            TextureName = textureName ?? AssetNames.SpringObjects;
            ItemType = cloneItemType;
            IsColored = isColored;
            //  Options = _options[id];
        }

        public ItemTextureInfo(string id, string? textureName = AssetNames.SpringObjects)
        {
            ID = id;
            SpriteIndex = int.TryParse(id, out var index) ? index : -1;
            TextureName = textureName ?? AssetNames.SpringObjects;
            //  Options = _options[id];
        }

        /// <summary>Legacy square-atlas overload. Pass both dimensions for actual texture bounds.</summary>
        [Obsolete("Use GetCropRectangle(width, height) with real texture dimensions.")]
        public Rectangle GetCropRectangle(int imageWidth) => GetCropRectangle(imageWidth, imageWidth);

        public Rectangle GetCropRectangle(int imageWidth, int imageHeight)
            => CloneObjectTexturePolicy.Crop(imageWidth, imageHeight, SpriteIndex, clamp: false) is { } crop
                ? new Rectangle(crop.X, crop.Y, 16, 16)
                : Rectangle.Empty;
    }
}
