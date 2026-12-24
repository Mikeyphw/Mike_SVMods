using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LetMeHatch.Core.Cloning;
using Xunit;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Tests;

public sealed class MaleCloneTexturePolicyTests
{
    [Theory]
    [InlineData("Adult", TextureType.Adult)]
    [InlineData("Baby", TextureType.Baby)]
    [InlineData("Harvested", TextureType.Harvested)]
    [InlineData("Shop", TextureType.Shop)]
    public void CanonicalRouteRoundTrips(string suffix, TextureType type)
    {
        var value = CloneTextureResolver.Resolve("cp", "original", "My.Pack", "White Chicken", type);
        Assert.Equal("Animals/MaleClones/My.Pack/White Chicken/" + suffix, value.Value);
        Assert.True(value.IsContentPackAsset);
        Assert.True(MaleCloneTexturePolicy.TryParse(value.Value.ToLowerInvariant(), out var route));
        Assert.True(MaleCloneTexturePolicy.Matches(route!, "My.Pack", "White Chicken", type));
        Assert.False(MaleCloneTexturePolicy.Matches(route!, "My.Pack", "Brown Chicken", type));
        Assert.True(CloneTextureResolver.Resolve(value.Value, "original", "My.Pack", "White Chicken", type).IsContentPackAsset);
    }

    [Theory]
    [InlineData("Animals/MaleClones/P/../Adult")]
    [InlineData("Animals/MaleClones/P/Chicken/Adult/extra")]
    [InlineData("Animals/MaleClones/P/Chicken/0")]
    [InlineData("Animals/MaleClones/P/Chicken/Foo")]
    [InlineData("Animals/MaleClones/P/C:evil/Adult")]
    [InlineData("Animals/MaleClones/P/CON/Adult")]
    [InlineData("Animals/MaleClones/P/Chicken\\Duck/Adult")]
    [InlineData("Animals/Other/P/Chicken/Adult")]
    public void RejectsInvalidRoute(string name) => Assert.False(MaleCloneTexturePolicy.TryParse(name, out _));

    [Fact]
    public void InvalidCpAndExternalAssetKeepOriginalContracts()
    {
        Assert.Equal("original", CloneTextureResolver.Resolve("cp", "original", "Pack", "../Bad", TextureType.Adult).Value);
        Assert.Equal("Mods/External/Animal", CloneTextureResolver.Resolve("Mods/External/Animal", "original", "Pack", "Chicken", TextureType.Adult).Value);
        Assert.Equal("original", CloneTextureResolver.Resolve(null, "original", "Pack", "Chicken", TextureType.Adult).Value);
        Assert.True(MaleCloneTexturePolicy.IsVirtual("animals\\maleclones\\Pack\\Chicken\\Adult"));
    }

    [Fact]
    public void DimensionsEnforceFrameGridAndShopBounds()
    {
        var layout = new MaleCloneTexturePolicy.Layout(16, 16, 8, 4, 32, 16);
        Assert.True(MaleCloneTexturePolicy.Fits(TextureType.Adult, layout, 64, 112));
        Assert.False(MaleCloneTexturePolicy.Fits(TextureType.Baby, layout, 16, 16));
        Assert.False(MaleCloneTexturePolicy.Fits(TextureType.Harvested, layout, 65, 112));
        Assert.False(MaleCloneTexturePolicy.Fits(TextureType.Shop, layout, 32, 16));
        Assert.True(MaleCloneTexturePolicy.Fits(TextureType.Shop, layout, 40, 20));
        Assert.Equal((40, 20), MaleCloneTexturePolicy.PlaceholderSize(TextureType.Shop, layout));
    }

    [Fact]
    public void FileLookupRetainsActualCaseAndRefusesMissingOrTraversal()
    {
        WithTemp(root =>
        {
            var path = Path.Combine(root, "Textures", "White Chicken");
            Directory.CreateDirectory(path);
            File.WriteAllBytes(Path.Combine(path, "sHoP.PNG"), new byte[] { 1 });
            Assert.Equal("Textures/White Chicken/sHoP.PNG", MaleCloneTexturePolicy.FindPackFile(root, "white chicken", TextureType.Shop));
            Assert.Null(MaleCloneTexturePolicy.FindPackFile(root, "white chicken", TextureType.Harvested));
            Assert.Null(MaleCloneTexturePolicy.FindPackFile(root, "../White Chicken", TextureType.Shop));
        });
    }

    [Fact]
    public void MaterializerReusesVerifiedBytesAndNeverOverwritesModifiedCache()
    {
        WithTemp(root =>
        {
            var files = new Dictionary<string, byte[]> { ["content.json"] = new byte[] { 1 }, ["i18n/pt-br.json"] = new byte[] { 2 } };
            var first = IntegrationPackMaterializer.Publish(root, files);
            Assert.Equal(first, IntegrationPackMaterializer.Publish(root, files));
            File.WriteAllBytes(Path.Combine(first, "content.json"), new byte[] { 9 });
            var repaired = IntegrationPackMaterializer.Publish(root, files);
            Assert.NotEqual(first, repaired);
            Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(Path.Combine(first, "content.json")));
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(repaired, "i18n", "pt-br.json")));
            files["i18n/pt-br.json"] = new byte[] { 3 };
            Assert.NotEqual(repaired, IntegrationPackMaterializer.Publish(root, files));
            Assert.Empty(Directory.GetDirectories(root, ".stage-*"));
        });
    }

    [Theory]
    [InlineData("../content.json")]
    [InlineData("textures/../Adult.png")]
    [InlineData("textures/Duck/not-allowed.png")]
    [InlineData("i18n/sub/pt-br.json")]
    public void MaterializerRejectsUnexpectedPaths(string path)
    {
        WithTemp(root =>
        {
            var files = new Dictionary<string, byte[]> { ["content.json"] = new byte[] { 1 }, [path] = new byte[] { 2 } };
            Assert.Throws<InvalidDataException>(() => IntegrationPackMaterializer.Publish(root, files));
            Assert.Empty(Directory.GetFileSystemEntries(root));
        });
    }

    // This runs the real Release PNG resource declaration on both hosted operating systems.
    [Fact]
    public void BundledResourceInventoryAll24ReferencesAndLocalesMaterialize()
    {
        var assembly = typeof(MaleCloneTexturePolicyTests).Assembly;
        var resources = assembly.GetManifestResourceNames().Where(n => n.StartsWith("LMH.Integration/", StringComparison.Ordinal)).ToArray();
        Assert.Equal(24, resources.Length);
        WithTemp(root =>
        {
            var references = 0;
            foreach (var pack in new[] { "Vanilla Game", "Roosters Hatching and Control Addon" })
            {
                var fixture = Path.Combine(AppContext.BaseDirectory, "IntegrationFixtures", pack);
                var files = Directory.GetFiles(fixture, "*.json", SearchOption.AllDirectories)
                    .ToDictionary(p => Path.GetRelativePath(fixture, p).Replace('\\', '/'), File.ReadAllBytes, StringComparer.Ordinal);
                var prefix = $"LMH.Integration/{pack}/";
                foreach (var resource in resources)
                {
                    var normalized = resource.Replace('\\', '/');
                    if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
                        continue;
                    using var stream = assembly.GetManifestResourceStream(resource)!;
                    using var buffer = new MemoryStream();
                    stream.CopyTo(buffer);
                    files.Add(normalized.Substring(prefix.Length), buffer.ToArray());
                }

                var materialized = IntegrationPackMaterializer.Publish(root, files);
                using var content = JsonDocument.Parse(files["content.json"]);
                foreach (var animal in content.RootElement.EnumerateObject())
                {
                    if (!animal.Value.GetProperty("CloneConfig").TryGetProperty("AnimalData", out var data))
                        continue;
                    foreach (var (field, type) in new[] { ("Texture", TextureType.Adult), ("BabyTexture", TextureType.Baby),
                        ("HarvestedTexture", TextureType.Harvested), ("ShopTexture", TextureType.Shop) })
                    {
                        if (!data.TryGetProperty(field, out var value) || value.GetString() != "cp")
                            continue;
                        var file = MaleCloneTexturePolicy.FindPackFile(materialized, animal.Name, type);
                        Assert.NotNull(file);
                        Assert.Equal($"textures/{animal.Name}/{MaleCloneTexturePolicy.FileName(type)}", file);
                        var bytes = File.ReadAllBytes(Path.Combine(materialized, file!));
                        Assert.Equal(files[file!], bytes);
                        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
                        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
                        var frame = animal.Name == "Ostrich" ? 32 : 16;
                        Assert.True(MaleCloneTexturePolicy.Fits(type, new(frame, frame, 0, 0, 32, 16), width, height));
                        references++;
                    }
                }
                foreach (var locale in files.Keys.Where(p => p.StartsWith("i18n/", StringComparison.Ordinal)))
                    Assert.Equal(files[locale], File.ReadAllBytes(Path.Combine(materialized, locale)));
            }
            Assert.Equal(24, references);
        });
    }

    private static void WithTemp(Action<string> action)
    {
        var root = Path.Combine(Path.GetTempPath(), "lmh-b23-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { action(root); }
        finally { Directory.Delete(root, recursive: true); }
    }
}
