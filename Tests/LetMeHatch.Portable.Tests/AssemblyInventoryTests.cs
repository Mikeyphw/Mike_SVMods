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
        Assert.Equal(24, result.Resources.Count(p => p.Key.StartsWith("LMH.Integration/", StringComparison.Ordinal)));
        Assert.All(result.Resources.Values, hash => Assert.Equal(64, hash.Length));
    }
}
