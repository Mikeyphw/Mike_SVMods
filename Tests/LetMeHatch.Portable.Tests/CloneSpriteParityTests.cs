using LetMeHatch.Core.Cloning;
using LetMeHatch.Infrastructure.Content.Loaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.GameData.Objects;
using static LetMeHatch.EnumsAndStrings.Enums;
using Xunit;

public sealed class CloneSpriteParityTests
{
    [Theory]
    [InlineData(DynamicCloneTintMode.None, 100, 50, 25)]
    [InlineData(DynamicCloneTintMode.Multiply, 50, 12, 25)]
    [InlineData(DynamicCloneTintMode.Grayscale, 31, 15, 62)]
    public void NamedModesPreserveAlpha(DynamicCloneTintMode mode, byte r, byte g, byte b)
        => Assert.Equal((r, g, b, (byte)128), ClonePixelPolicy.Transform(100, 50, 25, 128, 128, 64, 255, mode));

    [Theory]
    [InlineData(DynamicCloneTintMode.Multiply)]
    [InlineData(DynamicCloneTintMode.Grayscale)]
    public void TransparentAndMalformedPremultipliedPixelsAreSafe(DynamicCloneTintMode mode)
    {
        Assert.Equal(((byte)0, (byte)0, (byte)0, (byte)0), ClonePixelPolicy.Transform(255, 1, 1, 0, 255, 255, 255, mode));
        var pixel = ClonePixelPolicy.Transform(255, 255, 255, 20, 255, 255, 255, mode);
        Assert.Equal((byte)20, pixel.A);
        Assert.True(pixel.R <= pixel.A && pixel.G <= pixel.A && pixel.B <= pixel.A);
    }

    [Theory]
    [InlineData(15, 32, 0)]
    [InlineData(32, 15, 0)]
    [InlineData(31, 32, 2)]
    [InlineData(32, 32, -1)]
    [InlineData(16, int.MaxValue, int.MaxValue)]
    public void StrictCropNeverUsesPartialOrInvalidTile(int w, int h, int i)
        => Assert.Null(CloneObjectTexturePolicy.Crop(w, h, i, clamp: false));

    [Fact]
    public void LegacyClampIsPreservedForClonePreviewAndGameplay()
    {
        Assert.Equal((16, 32, 5), CloneObjectTexturePolicy.Crop(33, 49, int.MaxValue)!.Value);
        Assert.Equal((0, 0, 0), CloneObjectTexturePolicy.Crop(33, 49, int.MinValue)!.Value);
    }

    [Fact]
    public void ExplicitInvalidAssetCannotFallBackToVanilla()
    {
        Assert.Empty(CloneObjectTexturePolicy.TextureCandidates("../maps/custom"));
        Assert.Empty(CloneObjectTexturePolicy.TextureCandidates("/maps/custom"));
        Assert.Empty(CloneObjectTexturePolicy.TextureCandidates("C:/maps/custom"));
        Assert.Equal(new[] { "maps/custom", "Maps/custom" }, CloneObjectTexturePolicy.TextureCandidates("maps\\custom"));
    }

    [Fact]
    public void CloneOverridesWinAndClearingRetainsLegacyFallback()
    {
        Assert.Equal<int?>(9, CloneObjectTexturePolicy.SelectOverride<int>(9, 2));
        Assert.Equal<int?>(2, CloneObjectTexturePolicy.SelectOverride<int>(null, 2));
        Assert.Null(CloneObjectTexturePolicy.SelectOverride<int>(null, null));
    }

    [Fact]
    public void RealSourceAdapterCropsCustomAtlasAndTransformsWithoutSourceMutation()
    {
        var left = new Color(1, 2, 3);
        var right = new Color(100, 50, 25, 128);
        var texture = new Texture2D { Width = 32, Height = 16,
            Pixels = Enumerable.Range(0, 512).Select(i => i % 32 < 16 ? left : right).ToArray() };
        Game1.content = new();
        Game1.content.Assets["Mods/Pack/Eggs"] = texture;
        var source = CloneObjectSpriteSource.Resolve(new ObjectData { Texture = "Mods/Pack/Eggs", SpriteIndex = 1 }, true, _ => { });
        Assert.NotNull(source);
        Assert.Equal(new Rectangle(16, 0, 16, 16), source!.Region);
        Assert.Equal(0, texture.Reads);
        var pixels = source.ReadPixels();
        Assert.All(pixels, p => Assert.Equal(right, p));
        CloneObjectSpriteSource.TintPixels(pixels, new Color(128, 64, 255), DynamicCloneTintMode.Multiply);
        Assert.All(pixels, p => Assert.Equal(new Color(50, 12, 25, 128), p));
        using var output = CloneObjectSpriteSource.Upload(pixels);
        Assert.Equal(1, output.Uploads);
        Assert.Equal(0, texture.Uploads);
        Assert.Equal(right, texture.Pixels[16]);
        Assert.False(texture.IsDisposed);
    }

    [Fact]
    public void UnsupportedDisposedAndMissingExplicitSourcesNeverReadOrUseVanilla()
    {
        var unsupported = new Texture2D { Format = SurfaceFormat.Bgra5551 };
        Game1.content = new();
        Game1.content.Assets["Mods/Pack/Eggs"] = unsupported;
        Game1.content.Assets["Maps/springobjects"] = new Texture2D();
        var data = new ObjectData { Texture = "Mods/Pack/Eggs" };
        Assert.Null(CloneObjectSpriteSource.Resolve(data, true, _ => { }));
        unsupported.Format = SurfaceFormat.Color;
        unsupported.Dispose();
        Assert.Null(CloneObjectSpriteSource.Resolve(data, true, _ => { }));
        Game1.content.Assets.Remove("Mods/Pack/Eggs");
        Assert.Null(CloneObjectSpriteSource.Resolve(data, true, _ => { }));
        Assert.DoesNotContain("Maps/springobjects", Game1.content.Requests);
        Assert.Equal(0, unsupported.Reads);
    }

    [Fact]
    public void VanillaFallbackOnlyForUnspecifiedTexture()
    {
        Game1.content = new();
        Game1.content.Assets["Maps/SpringObjects"] = new Texture2D();
        Assert.Equal("Maps/SpringObjects", CloneObjectSpriteSource.Resolve(new ObjectData(), true, _ => { })!.Name);
        Assert.Equal(new[] { "Maps/springobjects", "Maps/SpringObjects" }, Game1.content.Requests);
    }
}
