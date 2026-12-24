using System.Security.Cryptography;
using System.Text;
using B32AssemblyAudit;
using Xunit;

namespace B32Fixture.Generated
{
    // Compiled fixture uses the actual generated text initializer pattern.
    internal static class EmbeddedTextFiles
    {
        internal static readonly IReadOnlyDictionary<string, string> Files =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["data/test.json"] = @"{""title"":""olá""}",
                ["data/second.json"] = @"{}",
            };
    }
}

public sealed class AssemblyInventoryTests
{
    [Fact]
    public void InspectsRealManagedImageAndExactEmbeddedTextWithoutLoadingDependencies()
    {
        var file = typeof(AssemblyInventoryTests).Assembly.Location;
        var result = AssemblyInventory.Read(file);
        Assert.Equal("LetMeHatch.Portable.Tests", result.Name);
        Assert.Contains("B32Fixture.Generated.EmbeddedTextFiles", result.Types);
        Assert.Contains("B32Fixture.Generated.EmbeddedTextFiles::.cctor", result.Methods);
        Assert.Equal(2, result.EmbeddedText.Count);
        foreach (var pair in B32Fixture.Generated.EmbeddedTextFiles.Files)
            Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pair.Value))).ToLowerInvariant(),
                result.EmbeddedText[pair.Key]);
        // Verify the same canonical resource identity as the actual integration
        // loader, including all texture paths on Windows and Unix.
        var names = result.Resources.Keys.Select(name => name.Replace('\\', '/'))
            .Where(name => name.StartsWith("LMH.Integration/", StringComparison.Ordinal)).ToArray();
        var animals = new[] { "Blue Chicken", "Brown Chicken", "Dinosaur", "Duck",
            "Golden Chicken", "Ostrich", "Void Chicken", "White Chicken" };
        var textures = new[] { "Adult.png", "Baby.png", "shop.png" };
        var expected = animals.SelectMany(animal => textures.Select(texture =>
            $"LMH.Integration/Vanilla Game/textures/{animal}/{texture}")).OrderBy(name => name, StringComparer.Ordinal);
        Assert.Equal(expected, names.OrderBy(name => name, StringComparer.Ordinal));
        Assert.All(result.Resources.Values, hash => Assert.Equal(64, hash.Length));
    }
}
