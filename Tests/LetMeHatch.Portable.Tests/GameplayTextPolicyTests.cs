using Mikew.NestCore.Helpers.Localization;
using Xunit;

public sealed class GameplayTextPolicyTests
{
    [Fact]
    public void FullGameStringIsPassedToParserIncludingEmbeddedToken()
    {
        const string source = "Male [LocalizedText Strings\\Animals:Chicken]";
        string? seen = null;
        var name = DisplayTextPolicy.ResolveName(text => { seen = text; return "Galo"; }, "Animal", source);
        Assert.Equal(source, seen);
        Assert.Equal("Galo", name);
    }

    [Fact]
    public void MissingOrBrokenGameTokenUsesAlternateNameOrGenericFallback()
    {
        var name = DisplayTextPolicy.ResolveName(text => text, "Animal", "[LocalizedText Missing:Key]", "Pato");
        Assert.Equal("Pato", name);
        Assert.Equal("Animal", DisplayTextPolicy.ResolveName(_ => throw new InvalidOperationException(),
            "Animal", "[LocalizedText Missing:Key]", null, ""));
    }

    [Fact]
    public void UnresolvedContentPatcherTokenNeverReachesGameParser()
    {
        var calls = 0;
        var name = DisplayTextPolicy.ResolveName(text => { calls++; return text; },
            "Item", "{{ItemName:SomeMod.Item}}", "Ovo");
        Assert.Equal("Ovo", name);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void PackI18nTagsResolveAllPartsAndPreserveNativeGameTokens()
    {
        var translated = DisplayTextPolicy.ResolvePackText("{{i18n:prefix}} [LocalizedText Key] {{i18n: name}}",
            "Original", key => key == "prefix" ? "Male" : "Chicken");
        Assert.Equal("Male [LocalizedText Key] Chicken", translated.Text);
        Assert.False(translated.UsedOriginal);
        Assert.Equal("name", DisplayTextPolicy.ResolvePackText("{{i18n:name}}", "Original", key => key).Text);
    }

    [Fact]
    public void MissingOrUnsupportedPackTokensFailClosedWithoutRecursiveExpansion()
    {
        var missing = DisplayTextPolicy.ResolvePackText("{{i18n:missing}}", "Native", _ => null);
        Assert.True(missing.UsedOriginal);
        Assert.Equal("Native", missing.Text);
        Assert.Equal("Native", DisplayTextPolicy.ResolvePackText("{{i18n:key}}", "Native", _ => "{{i18n:other}}").Text);
        Assert.Equal("Native", DisplayTextPolicy.ResolvePackText("{{i18n:key}} {{PlayerName}}", "Native", _ => "Text").Text);
        Assert.Equal("Native", DisplayTextPolicy.ResolvePackText("{{i18n:key}}", "Native", _ => throw new InvalidOperationException()).Text);
        Assert.Null(DisplayTextPolicy.ResolvePackText("{{PlayerName}}", "{{Unsupported}}", _ => "Text").Text);
        Assert.Equal("", DisplayTextPolicy.ResolvePackText("", "Native", _ => "Text").Text);
    }
}
