using System.Globalization;
using Mikew.NestCore.Integrations.Gmcm;
using Xunit;

namespace NestCore.Tests;

public sealed class GmcmFieldIdsTests
{
    [Theory]
    [InlineData("  White Chicken  ", "White_Chicken")]
    [InlineData("pack:/item.id_1-2", "pack:/item.id_1-2")]
    [InlineData("A__  B#C", "A_B_C")]
    [InlineData("İş", "_")]
    public void Normalize_PreservesExistingContract(string input, string expected)
        => Assert.Equal(expected, GmcmFieldIds.Normalize(input));

    [Fact]
    public void Build_UsesStablePageAndElementIds()
    {
        Assert.Equal("Mike.gmcm.debug.log_Level", GmcmFieldIds.Build("Mike", "debug", "log Level"));
        Assert.Equal("animals.White_Chicken", GmcmDynamicIds.ElementId("animals", "White Chicken"));
        Assert.Equal("White_Chicken", GmcmDynamicIds.ElementId("", "White Chicken"));
    }

    [Fact]
    public void Build_LongIds_AreBoundedAndSuffixSensitive()
    {
        var prefix = new string('x', 200);
        var first = GmcmFieldIds.Build(prefix, "page", "first");
        Assert.Equal(160, first.Length);
        Assert.Matches(@"\.[0-9a-f]{40}$", first);
        Assert.Equal(first, GmcmFieldIds.Build(prefix, "page", "first"));
        Assert.NotEqual(first, GmcmFieldIds.Build(prefix, "page", "second"));
    }

    [Fact]
    public void Normalize_IsIndependentOfCurrentCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var turkish = GmcmFieldIds.Build(new string('I', 200), "debug", "Item");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal(turkish, GmcmFieldIds.Build(new string('I', 200), "debug", "Item"));
        }
        finally { CultureInfo.CurrentCulture = original; }
    }
}
