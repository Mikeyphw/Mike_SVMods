using Mikew.NestCore.Helpers.Content;
using System;
using LetMeHatch.Core.Cloning;
using Xunit;

public sealed class TextureOwnershipTests
{
    private sealed class Resource : IDisposable
    {
        public int Disposals;
        public bool Ready;
        public bool ThrowOnDispose;
        public void Dispose()
        {
            Disposals++;
            if (ThrowOnDispose) throw new InvalidOperationException("cleanup");
        }
    }

    [Fact]
    public void SuccessfulAllocationTransfersOnceWithoutDisposing()
    {
        var texture = new Resource();
        var result = TextureOwnership.Create(() => texture, t => t.Ready = true);
        Assert.Same(texture, result);
        Assert.True(result.Ready);
        Assert.Equal(0, texture.Disposals);
        result.Dispose();
        Assert.Equal(1, texture.Disposals);
    }

    [Fact]
    public void FailedInitializationReleasesOnlyTheNewResource()
    {
        var source = new Resource();
        var output = new Resource();
        Assert.Throws<InvalidOperationException>(() => TextureOwnership.Create(() => output,
            _ => throw new InvalidOperationException("upload")));
        Assert.Equal(1, output.Disposals);
        Assert.Equal(0, source.Disposals);
    }

    [Fact]
    public void CleanupFailurePreservesOriginalException()
    {
        var output = new Resource { ThrowOnDispose = true };
        var ex = Assert.Throws<ArgumentException>(() => TextureOwnership.Create(() => output,
            _ => throw new ArgumentException("upload")));
        Assert.Equal("upload", ex.Message);
        Assert.Equal(1, output.Disposals);
    }

    [Fact]
    public void DistinctOutputIsOwnedButFailureAliasIsBorrowed()
    {
        var source = new Resource();
        var alias = TextureOwnership.Classify(source, source);
        Assert.Same(source, alias.Texture);
        Assert.False(alias.Owned);
        var output = new Resource();
        var transformed = TextureOwnership.Classify(source, output);
        Assert.True(transformed.Owned);
        transformed.Texture.Dispose();
        Assert.Equal(0, source.Disposals);
        Assert.Equal(1, output.Disposals);
    }

    [Fact]
    public void RegionCalculationPreservesExactAtlasCoordinateAndNarrowSources()
    {
        Assert.Equal((32, 16, 16), BorrowedPreviewPolicy.EggRegion(48, 32, 5)!.Value);
        Assert.Equal((0, 8, 8), BorrowedPreviewPolicy.EggRegion(8, 16, 1)!.Value);
    }

    [Theory]
    [InlineData(16, 16, -1)]
    [InlineData(16, 16, 1)]
    [InlineData(0, 16, 0)]
    [InlineData(15, 14, 0)]
    [InlineData(16, int.MaxValue, int.MaxValue)]
    public void InvalidRegionsRefuseInsteadOfSelectingUnrelatedSprite(int w, int h, int index)
        => Assert.Null(BorrowedPreviewPolicy.EggRegion(w, h, index));

    [Fact]
    public void RegionBoundsCannotOverflow()
    {
        Assert.False(SpriteRegionPolicy.IsRegionValid(int.MaxValue, 32, int.MaxValue - 1, 0, 16, 16));
        Assert.False(SpriteRegionPolicy.IsRegionValid(32, 32, -1, 0, 16, 16));
        Assert.True(SpriteRegionPolicy.IsRegionValid(32, 32, 16, 16, 16, 16));
    }

    [Fact]
    public void DiagnosticThrottleHasBoundedStateAndAllowsLaterRecovery()
    {
        var throttle = new BorrowedPreviewPolicy.DiagnosticThrottle(TimeSpan.FromSeconds(30));
        var now = DateTimeOffset.UnixEpoch;
        Assert.True(throttle.ShouldReport(now));
        for (int i = 0; i < 1000; i++)
            Assert.False(throttle.ShouldReport(now.AddSeconds(1)));
        Assert.True(throttle.ShouldReport(now.AddSeconds(30)));
        Assert.True(throttle.ShouldReport(now)); // wall-clock rollback must not silence diagnostics
    }
}
