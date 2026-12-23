using System.Reflection;
using Mikew.NestCore.Framework;
using Mikew.NestCore.Integrations.Gmcm;
using Xunit;
using Xna = Microsoft.Xna.Framework;
using Graphics = Microsoft.Xna.Framework.Graphics;
using Api = StardewModdingAPI;

public sealed class NativeGmcmFallbackTests
{
    private readonly IGmcmCoreApi _api = DispatchProxy.Create<IGmcmCoreApi, OptionalApiTests.Recorder>();
    private readonly List<string> _warnings = new();
    private OptionalApiTests.Recorder Recorder => (OptionalApiTests.Recorder)(object)_api;
    private NativeGmcmFallback Fallback => new(_api, new Api.FakeHelper(), (_, fallback, _) => fallback, _warnings.Add);
    private object?[] Args => Recorder.LastArguments!;
    private Func<string> Read => (Func<string>)Args[1]!;
    private Action<string> Write => (Action<string>)Args[2]!;
    private string[] Allowed => (string[])Args[5]!;
    private Func<string, string> Label => (Func<string, string>)Args[6]!;

    [Fact]
    public void ColorRgbValidAndHiddenAlphaPreserved()
    {
        var value = new Xna.Color(1, 2, 3, 47);
        Fallback.Color(new(() => value, next => value = next, false), () => "Color", null, false, "color.id");
        Assert.Equal("#010203", Read());
        Write("#a1b2c3");
        Assert.Equal(new Xna.Color(161, 178, 195, 47), value);
        Assert.Equal("color.id", Args[^1]);
        Assert.Single(Recorder.Calls);
    }

    [Fact]
    public void ColorRgbaValidAndExplicitAlpha()
    {
        var value = new Xna.Color(1, 2, 3, 4);
        Fallback.Color(new(() => value, next => value = next, true), () => "Color", null, true, "rgba");
        Assert.Equal("#01020304", Read());
        Write("FF001980");
        Assert.Equal(new Xna.Color(255, 0, 25, 128), value);
    }

    [Theory]
    [InlineData("#FFF")]
    [InlineData("#ABCDEG")]
    [InlineData("#11223344")]
    [InlineData("")]
    public void InvalidOrHiddenAlphaInputDoesNotWrite(string text)
    {
        int writes = 0;
        Fallback.Color(new(() => new Xna.Color(1, 2, 3, 4), _ => writes++, false), () => "Color", null, false, "color");
        Read();
        Write(text);
        Assert.Equal(0, writes);
        Assert.Single(_warnings);
    }

    [Fact]
    public void UnchangedColorCannotUndoEarlierCheckbox()
    {
        var value = new Xna.Color(17, 34, 51, 255);
        int writes = 0;
        Fallback.Color(new(() => value, next => { value = next; writes++; }, false), () => "Color", null, false, "color");
        var shown = Read();
        value = new Xna.Color(255, 255, 255, 255); // earlier checkbox/save changed domain state
        Write(shown);
        Assert.Equal(0, writes);
    }

    [Fact]
    public void NativeStableChoicePreservesUnknownAndUsesSemanticIds()
    {
        var value = "removed";
        int writes = 0;
        Fallback.StableChoice(() => value, next => { value = next; writes++; }, () => "Provider", null,
            new[] { "provider-a", "provider-b" }, _ => "Same friendly name", "provider");
        var keep = Read();
        Assert.Contains(keep, Allowed);
        Assert.Contains("removed", Label(keep));
        Write(keep);
        Write("Same friendly name");
        Assert.Equal(0, writes);
        Write("provider-b");
        Assert.Equal("provider-b", value);
        Assert.Equal(1, writes);
    }

    [Fact]
    public void NativeChoiceEmptyCatalogRegistersOnlyParagraph()
    {
        Fallback.StableChoice(() => "unknown", _ => throw new InvalidOperationException(), () => "Provider", null,
            Array.Empty<string>(), id => id, "provider");
        Assert.Equal("AddParagraph", Assert.Single(Recorder.Calls).Name);
        Assert.Contains("No choices", ((Func<string>)Args[1]!)());
    }

    [Fact]
    public void NativeImageChoiceRetainsUnknownIndexAndRejectsChangedCatalog()
    {
        uint value = 42;
        var first = new Graphics.Texture2D();
        var second = new Graphics.Texture2D();
        (Func<string?> label, Graphics.Texture2D sheet, Xna.Rectangle? sourceRect)[] choices =
            { (() => "one", first, null), (() => "two", second, null) };
        Fallback.Choices(() => value, next => value = next, () => "Image", null, () => choices, "image");
        var keep = Read();
        Write(keep);
        Assert.Equal(42u, value);
        Assert.Contains("two", Label("1"));
        Array.Reverse(choices);
        Write("1");
        Assert.Equal(42u, value);
        Assert.Single(_warnings);
        Array.Reverse(choices);
        Write("1");
        Assert.Equal(1u, value);
    }

    [Fact]
    public void NativeUnsignedIndexValidatesCurrentBoundsWithoutClamping()
    {
        uint value = uint.MaxValue;
        uint max = 4;
        Fallback.Index(() => value, next => value = next, () => "Index", null, () => max, null, "idx");
        var shown = Read();
        Assert.Equal("4294967295", shown);
        Write(shown);
        Write("5");
        Write("-1");
        Assert.Equal(uint.MaxValue, value);
        max = 1;
        Write("2");
        Assert.Equal(uint.MaxValue, value);
        Write("1");
        Assert.Equal(1u, value);
    }

    [Fact]
    public void ArbitraryEmptyIndexHasNoSetterAndZeroMaximumIsOneChoice()
    {
        Fallback.Index(() => 7, _ => throw new InvalidOperationException(), () => "Index", null,
            () => 0, null, "idx", () => false);
        Assert.Equal("AddParagraph", Assert.Single(Recorder.Calls).Name);
        uint value = 7;
        Fallback.Index(() => value, next => value = next, () => "Index", null, () => 0, null, "idx");
        Assert.Equal("7", Read());
        Write("0");
        Assert.Equal(0u, value);
    }

    [Fact]
    public void VisualAutoClampAndUnchangedSaveDoNotWrite()
    {
        uint value = 5;
        var edit = new NativeGmcmFallback.VisualIndexEdit(() => value, next => value = next, next => next <= 1);
        Assert.Equal(5u, edit.Read());
        edit.Write(0);
        Assert.Equal(5u, value);
        value = 1;
        Assert.Equal(1u, edit.Read());
        edit.Write(1);
        Assert.Equal(1u, value);
        edit.Write(0);
        Assert.Equal(0u, value);
    }

    [Fact]
    public void VisualAndNativeChoicesAgreeAcrossCatalogReorderAndRemoval()
    {
        string visual = "a", native = "a";
        var ids = new[] { "a", "b", "c" };
        var session = new GmcmImageChoiceSession(
            () => ids.Select(id => new GmcmImageChoice(id, () => "Same label", null, null)).ToArray(),
            () => visual, id => visual = id, StringComparer.Ordinal, false, (_, fallback) => fallback, _ => { });
        Fallback.StableChoice(() => native, id => native = id, () => "Provider", null,
            ids, _ => "Same label", "provider", stillValid: id => ids.Contains(id));
        Assert.Equal(0u, session.Read());
        Assert.Equal("a", Read());
        ids = new[] { "c", "a" };
        session.Write(1);
        Write("b");
        Assert.Equal("a", visual);
        Assert.Equal(visual, native);
        session.Write(2);
        Write("c");
        Assert.Equal("c", visual);
        Assert.Equal(visual, native);
    }

    [Fact]
    public void NativeFallbackCannotOverwriteAnExternallyChangedDraft()
    {
        string value = "a";
        Fallback.StableChoice(() => value, id => value = id, () => "Provider", null,
            new[] { "a", "b", "c" }, id => id, "provider");
        Assert.Equal("a", Read());
        value = "c";
        Write("b");
        Assert.Equal("c", value);
        Assert.Equal("c", Read());
        Write("b");
        Assert.Equal("b", value);
    }
}
