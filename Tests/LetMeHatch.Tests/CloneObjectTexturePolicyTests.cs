using System;
using System.Collections.Generic;
using System.Linq;
using LetMeHatch.Core.Cloning;
using static LetMeHatch.EnumsAndStrings.Enums;
using Xunit;

namespace LetMeHatch.Tests;

public sealed class CloneObjectTexturePolicyTests
{
    [Theory]
    [InlineData("176")]
    [InlineData("Example.Pack_Custom_Egg")]
    public void FertilizationKeepsOriginalIdAndOwnDynamicAsset(string source)
    {
        var clone = CloneIdService.GetClonedItemId("LMH", "Hen", source, CloneItemType.Egg);
        var fert = CloneIdService.GetFertilizedClonedEggId("LMH", "Hen", clone);
        Assert.True(CloneIdService.IsClonedEgg(clone));
        Assert.True(CloneIdService.TryParseCloneId(fert, out var animal, out var original, out var suffix));
        Assert.Equal(("Hen", source, "ClonedFertilizedEgg"), (animal, original, suffix));
        Assert.Equal(CloneIdService.GetFertilizedClonedEggId("LMH", "Hen", source), fert);
        Assert.NotEqual(CloneObjectTexturePolicy.AssetName("LMH", clone), CloneObjectTexturePolicy.AssetName("LMH", fert));
        Assert.Equal($"Mods/LMH/Objects/Clones/{fert}", CloneObjectTexturePolicy.AssetName("LMH", fert));
    }

    [Theory]
    [InlineData(true, DynamicCloneTintMode.Grayscale, false, "ClonedNormalEgg", true)]
    [InlineData(true, DynamicCloneTintMode.Multiply, false, "ClonedNormalMilk", false)]
    [InlineData(true, DynamicCloneTintMode.Multiply, true, "ClonedNormalMilk", true)]
    [InlineData(false, DynamicCloneTintMode.Grayscale, true, "ClonedNormalEgg", false)]
    [InlineData(true, DynamicCloneTintMode.None, true, "ClonedFertilizedEgg", false)]
    public void TintHonorsSettings(bool enabled, DynamicCloneTintMode mode, bool milk, string suffix, bool expected)
        => Assert.Equal(expected, CloneObjectTexturePolicy.ShouldTint(enabled, mode, milk, suffix));

    [Theory]
    [InlineData(1, 2, 3, 1, "config.override")]
    [InlineData(null, 2, 3, 2, "save.per_animal")]
    [InlineData(null, null, 3, 3, "clone.custom_field")]
    [InlineData(null, null, null, 4, "context_tags")]
    public void TintPrecedence(int? config, int? saved, int? custom, int expected, string source)
    {
        var fallbackCalls = 0;
        var actual = CloneObjectTexturePolicy.ResolveTint(config, saved, custom, () => { fallbackCalls++; return 4; });
        Assert.Equal((expected, source), actual);
        Assert.Equal(expected == 4 ? 1 : 0, fallbackCalls);
    }

    [Fact]
    public void HexParsingRejectsInvalidAndPreservesRgb()
    {
        Assert.Equal(((byte)0x12, (byte)0xAB, (byte)0xEF), CloneObjectTexturePolicy.ParseHex(" #12aBeF ")!.Value);
        Assert.Null(CloneObjectTexturePolicy.ParseHex("invalid"));
        Assert.Null(CloneObjectTexturePolicy.ParseHex("12345678"));
    }

    [Theory]
    [InlineData(32, 32, 3, 16, 16, 3)]
    [InlineData(32, 32, 99, 16, 16, 3)]
    [InlineData(32, 32, -1, 0, 0, 0)]
    [InlineData(31, 31, 6, 0, 0, 0)]
    public void CropNeverExceedsCompleteTiles(int width, int height, int index, int x, int y, int clamped)
        => Assert.Equal((x, y, clamped), CloneObjectTexturePolicy.Crop(width, height, index)!.Value);

    [Fact]
    public void UndersizedSourceHasNoCropAndMissingCustomTextureDoesNotRouteToVanilla()
    {
        Assert.Null(CloneObjectTexturePolicy.Crop(8, 16, 0));
        Assert.Null(CloneObjectTexturePolicy.Crop(16, 8, 0));
        Assert.Equal(new[] { "maps/custom", "Maps/custom" }, CloneObjectTexturePolicy.TextureCandidates("maps/custom"));
        Assert.Equal(new[] { "Maps/springobjects", "Maps/SpringObjects" }, CloneObjectTexturePolicy.TextureCandidates(null));
    }

    [Fact]
    public void InvalidationDeduplicatesNamesAndRetriesOnlyFailures()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("Mods/LMH/Objects/Clones/a");
        tracker.Track("mods/lmh/objects/clones/A");
        tracker.Track("Mods/LMH/Objects/Clones/b");
        var requested = new List<string>();
        tracker.Invalidate(name =>
        {
            requested.Add(name);
            if (name.EndsWith("/b")) throw new InvalidOperationException();
        }, (_, _) => { });
        Assert.Equal(2, requested.Count);
        Assert.Equal("Mods/LMH/Objects/Clones/b", Assert.Single(tracker.GetNames()));
        tracker.Invalidate(requested.Add, (_, _) => throw new Exception("Unexpected failure"));
        Assert.Equal(0, tracker.Count);
        Assert.Equal(3, requested.Count);
    }

    [Fact]
    public void SynchronousReloadDuringInvalidationRemainsTracked()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("clone");
        tracker.Invalidate(tracker.Track, (_, _) => throw new Exception("Unexpected failure"));
        Assert.Equal("clone", Assert.Single(tracker.GetNames()));
    }
}
