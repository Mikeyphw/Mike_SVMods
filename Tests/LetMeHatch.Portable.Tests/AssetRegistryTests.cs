using System.Globalization;
using Mikew.NestCore.Helpers.Content;
using Xunit;

namespace LetMeHatch.Portable.Tests;

public sealed class AssetRegistryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "asset-registry-" + Guid.NewGuid().ToString("N"));
    public AssetRegistryTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, recursive: true);
    private void FileAt(string path)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "fixture");
    }

    [Fact]
    public void FullNamesAndActualSpellingAreIndependent()
    {
        FileAt("First/Icon.PNG"); FileAt("Second/icon.png");
        var r = new ModAssetRegistry(_root, new ModAssetSpec[] {
            new("Mods/First/Icon", "first/icon.png"), new("Mods/Second/Icon", "second/ICON.PNG") });
        Assert.True(r.TryGetAvailable("mods\\FIRST\\icon", out var a));
        Assert.Equal("First/Icon.PNG", a!.RelativePath);
        Assert.True(r.TryGet("Mods/Second/Icon", out var b));
        Assert.Equal("Second/icon.png", b!.RelativePath);
        Assert.False(r.TryGet("Icon", out _));
    }

    [Fact]
    public void OrdinalIdentityUnderTurkishCulture()
    {
        FileAt("Icon.png");
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var r = new ModAssetRegistry(_root, new[] { new ModAssetSpec("Mods/ID/Icon", "icon.PNG") });
            Assert.True(r.TryGetAvailable("mods/id/icon", out _));
        }
        finally { CultureInfo.CurrentCulture = original; }
    }

    [Fact]
    public void ExplicitAliasesAndConflicts()
    {
        FileAt("a.png");
        var spec = new ModAssetSpec("Mods/A/Icon", "a.png", new[] { "Mods/Legacy/Icon" });
        var r = new ModAssetRegistry(_root, new[] { spec });
        Assert.True(r.TryGet("mods/legacy/icon", out var entry));
        Assert.Equal(spec.GamePath, entry!.GamePath);
        Assert.Throws<InvalidOperationException>(() => new ModAssetRegistry(_root,
            new[] { spec, new ModAssetSpec("mods/legacy/icon", "a.png") }));
    }

    [Fact]
    public void RejectUnsafeAndUnsupportedOrMissingAssets()
    {
        foreach (var s in new[] { "../x", "/x", "C:/x", "a//x", "a/./x", "aux.png", "x. " })
            Assert.False(AssetPathPolicy.TryNormalize(s, out _));
        Assert.Throws<ArgumentException>(() => new ModAssetRegistry(_root,
            new[] { new ModAssetSpec("Mods/A", "../a.png") }));
        Assert.Throws<NotSupportedException>(() => new ModAssetRegistry(_root,
            new[] { new ModAssetSpec("Mods/A", "a.jpg") }));
        Assert.Throws<FileNotFoundException>(() => new ModAssetRegistry(_root,
            new[] { new ModAssetSpec("Mods/A", "missing.png") }));
        Assert.False(AssetPathPolicy.IsPrefixOf("Mods/A", "Mods/AB/Icon"));
        Assert.True(AssetPathPolicy.IsPrefixOf("Mods/A", "mods/a/Icon"));
    }

    [Fact]
    public void MissingAfterRegistrationIsNotServed()
    {
        FileAt("a.png");
        var r = new ModAssetRegistry(_root, new[] { new ModAssetSpec("Mods/A", "a.png") });
        File.Delete(Path.Combine(_root, "a.png"));
        Assert.False(r.TryGetAvailable("Mods/A", out _));
    }

    [Fact]
    public void CaseCollisionsOnCaseSensitiveDiskAreRejected()
    {
        FileAt("A.png"); FileAt("a.png");
        if (Directory.GetFiles(_root).Length == 2)
            Assert.Null(AssetPathPolicy.ResolveExisting(_root, "A.png"));
    }

    [Fact]
    public void SymlinkIsNotServed()
    {
        if (OperatingSystem.IsWindows()) return;
        FileAt("a.png");
        File.CreateSymbolicLink(Path.Combine(_root, "link.png"), Path.Combine(_root, "a.png"));
        Assert.Null(AssetPathPolicy.ResolveExisting(_root, "link.png"));
    }

    [Fact]
    public void AtlasBoundsRejectOverflowAndPartialTiles()
    {
        Assert.True(SpriteRegionPolicy.IsRegionValid(32, 16, 16, 0, 16, 16));
        Assert.False(SpriteRegionPolicy.IsRegionValid(int.MaxValue, 16, int.MaxValue, 0, 16, 16));
        Assert.False(SpriteRegionPolicy.IsRegionValid(32, 16, -1, 0, 16, 16));
        Assert.Equal((16, 0, 16), SpriteRegionPolicy.TileRegion(33, 17, 1, 16)!.Value);
        Assert.Null(SpriteRegionPolicy.TileRegion(33, 17, 2, 16));
        Assert.Null(SpriteRegionPolicy.TileRegion(32, 16, int.MaxValue, 16));
    }
}
