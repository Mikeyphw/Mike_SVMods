using System;
using LetMeHatch.Core.Cloning;
using LetMeHatch.Models;
using StardewValley.GameData.FarmAnimals;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Infrastructure.Cloning;

/// <summary>
/// Resolves clone texture fields and records any content-pack texture paths onto clone metadata.
/// </summary>
public sealed class CloneTextureBookkeeper : ICloneTextureBookkeeper
{
    public void ApplyTextures(
        string contentPackId,
        ClonedAnimalInfo cloneInfo,
        FarmAnimalData cloneData,
        FarmAnimalData originalData,
        FarmAnimalData placeholderData
    )
    {
        if (string.IsNullOrWhiteSpace(contentPackId))
        {
            throw new ArgumentException("Content pack id must be provided.", nameof(contentPackId));
        }

        if (cloneInfo is null)
        {
            throw new ArgumentNullException(nameof(cloneInfo));
        }

        if (cloneData is null)
        {
            throw new ArgumentNullException(nameof(cloneData));
        }

        if (originalData is null)
        {
            throw new ArgumentNullException(nameof(originalData));
        }

        if (placeholderData is null)
        {
            throw new ArgumentNullException(nameof(placeholderData));
        }

        // Rebuild records from the current asset generation, not serialized pack claims.
        cloneInfo.Textures ??= new();
        cloneInfo.Textures.Clear();
        cloneInfo.TextureFallbacks.Clear();

        cloneData.BabyTexture = ResolveAndRecord(
            currentValue: cloneData.BabyTexture,
            originalValue: originalData.BabyTexture ?? placeholderData.BabyTexture,
            contentPackId: contentPackId,
            femaleKey: cloneInfo.FemaleKey,
            cloneInfo: cloneInfo,
            textureType: TextureType.Baby
        );

        cloneData.Texture = ResolveAndRecord(
            currentValue: cloneData.Texture,
            originalValue: originalData.Texture ?? placeholderData.Texture,
            contentPackId: contentPackId,
            femaleKey: cloneInfo.FemaleKey,
            cloneInfo: cloneInfo,
            textureType: TextureType.Adult
        );

        cloneData.HarvestedTexture = ResolveAndRecord(
            currentValue: cloneData.HarvestedTexture,
            originalValue: originalData.HarvestedTexture ?? placeholderData.HarvestedTexture,
            contentPackId: contentPackId,
            femaleKey: cloneInfo.FemaleKey,
            cloneInfo: cloneInfo,
            textureType: TextureType.Harvested
        );

        cloneData.ShopTexture = ResolveAndRecord(
            currentValue: cloneData.ShopTexture,
            originalValue: originalData.ShopTexture ?? placeholderData.ShopTexture,
            contentPackId: contentPackId,
            femaleKey: cloneInfo.FemaleKey,
            cloneInfo: cloneInfo,
            textureType: TextureType.Shop
        );

        var shop = cloneData.ShopSourceRect is Microsoft.Xna.Framework.Rectangle rect
            ? rect : new Microsoft.Xna.Framework.Rectangle(0, 0, 32, 16);
        cloneInfo.TextureLayout = new MaleCloneTexturePolicy.Layout(
            cloneData.SpriteWidth, cloneData.SpriteHeight, shop.X, shop.Y, shop.Width, shop.Height);
    }

    private static string ResolveAndRecord(
        string? currentValue,
        string? originalValue,
        string contentPackId,
        string femaleKey,
        ClonedAnimalInfo cloneInfo,
        TextureType textureType
    )
    {
        var result = CloneTextureResolver.Resolve(
            currentValue: currentValue,
            originalValue: originalValue,
            contentPackId: contentPackId,
            femaleKey: femaleKey,
            textureType: textureType
        );

        if (result.IsContentPackAsset)
        {
            cloneInfo.Textures[textureType] = result.Value;
            cloneInfo.TextureFallbacks[textureType] = originalValue;
        }

        if (string.Equals(currentValue, "cp", StringComparison.OrdinalIgnoreCase) && !result.IsContentPackAsset)
            ModEntry.MonitorInstance?.Log($"Invalid male clone texture route for {contentPackId}/{femaleKey}/{textureType}; using original texture.", StardewModdingAPI.LogLevel.Warn);
        return result.Value;
    }
}
