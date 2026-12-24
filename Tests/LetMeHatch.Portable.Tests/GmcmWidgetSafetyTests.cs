using Mikew.NestCore.Framework;
using Mikew.NestCore.Integrations.Gmcm;
using Xunit;
using Xna = Microsoft.Xna.Framework;
using Graphics = Microsoft.Xna.Framework.Graphics;

public sealed class GmcmWidgetSafetyTests
{
    private static GmcmImageChoice Choice(string id, Graphics.Texture2D? texture = null, Xna.Rectangle? rect = null)
        => new(id, () => id, texture, rect);
    private static GmcmImageChoiceSession Session(Func<IReadOnlyList<GmcmImageChoice>> choices,
        Func<string> get, Action<string> set, bool positional = false)
        => new(choices, get, set, StringComparer.Ordinal, positional, (_, fallback) => fallback, _ => { });

    [Fact]
    public void EmptyCatalogIsNonemptySafeKeepLane()
    {
        var session = Session(() => Array.Empty<GmcmImageChoice>(), () => "unknown", _ => throw new InvalidOperationException());
        Assert.Equal(0u, session.Read());
        Assert.Equal(0u, session.Max);
        Assert.Equal(1, session.Width);
        Assert.Contains("No image choices", session.Label(0));
        session.Write(0);
        session.Draw(uint.MaxValue, new Graphics.SpriteBatch(), default);
    }

    [Fact]
    public void SnapshotCachesDimensionsAndDrawNeverReenumerates()
    {
        int reads = 0;
        var texture = new Graphics.Texture2D { Width = 64, Height = 48 };
        var session = Session(() => { reads++; return new[] { Choice("a", texture), Choice("b", texture, new(0, 0, 16, 12)) }; },
            () => "a", _ => { });
        Assert.Equal(0u, session.Read());
        Assert.Equal(64, session.Width);
        Assert.Equal(48, session.Height);
        Assert.Equal(1u, session.Max);
        var batch = new Graphics.SpriteBatch();
        session.Draw(1, batch, default);
        session.Draw(0, batch, default);
        session.Label(1);
        Assert.Equal(2, batch.ImageDraws);
        Assert.Equal(1, reads);
    }

    [Fact]
    public void SemanticReorderPersistsSelectedIdNotPosition()
    {
        string value = "a";
        var catalog = new[] { Choice("a"), Choice("b"), Choice("c") };
        var session = Session(() => catalog, () => value, id => value = id);
        session.Read();
        Array.Reverse(catalog);
        session.Write(2);
        Assert.Equal("c", value);
    }

    [Fact]
    public void RemovedOriginalShowsKeepAndRemovedTargetNeverWrites()
    {
        string value = "gone";
        var catalog = new[] { Choice("a"), Choice("b") };
        var session = Session(() => catalog, () => value, id => value = id);
        Assert.Equal(0u, session.Read());
        Assert.Contains("gone", session.Label(0));
        session.Write(0);
        catalog = new[] { Choice("b") };
        session.Write(1); // a was removed
        Assert.Equal("gone", value);
        session.Write(2); // b still valid
        Assert.Equal("b", value);
    }

    [Fact]
    public void DuplicateCatalogAndSupplierFailureFailClosed()
    {
        var session = Session(() => new[] { Choice("a"), Choice("a") }, () => "a", _ => throw new InvalidOperationException());
        Assert.Equal(0u, session.Read());
        Assert.Equal(0u, session.Max);
        session.Write(0);
        var failed = Session(() => throw new InvalidOperationException(), () => "a", _ => throw new InvalidOperationException());
        Assert.Equal(0u, failed.Read());
        Assert.Equal(0u, failed.Max);
    }

    [Fact]
    public void PositionalReorderWithDifferentTexturesRefusesWrite()
    {
        string value = "0";
        var a = new Graphics.Texture2D();
        var b = new Graphics.Texture2D();
        var catalog = new[] { Choice("0", a), Choice("1", b) };
        var session = Session(() => catalog, () => value, id => value = id, positional: true);
        session.Read();
        catalog = new[] { Choice("0", b), Choice("1", a) };
        session.Write(1);
        Assert.Equal("0", value);
    }

    [Theory]
    [InlineData(-1, 0, 2, 2)]
    [InlineData(0, 0, 0, 2)]
    [InlineData(31, 0, 2, 2)]
    [InlineData(int.MaxValue, 0, int.MaxValue, 2)]
    public void InvalidSpriteRegionsAreNeverDrawn(int x, int y, int w, int h)
    {
        var texture = new Graphics.Texture2D();
        var session = Session(() => new[] { Choice("a", texture, new(x, y, w, h)) }, () => "a", _ => { });
        session.Read();
        var batch = new Graphics.SpriteBatch();
        session.Draw(0, batch, default);
        Assert.Equal(0, batch.ImageDraws);
        Assert.Contains("Preview unavailable", session.Label(0));
    }

    [Fact]
    public void DisposalAfterSnapshotDoesNotDrawOrDisposeBorrowedTexture()
    {
        var texture = new Graphics.Texture2D();
        var session = Session(() => new[] { Choice("a", texture) }, () => "a", _ => { });
        session.Read();
        texture.IsDisposed = true;
        var batch = new Graphics.SpriteBatch();
        session.Draw(0, batch, default);
        Assert.Equal(0, batch.ImageDraws);
        Assert.Contains("Preview unavailable", session.Label(0));
    }

    [Fact]
    public void TypedWidgetOptionsClampInvalidRawArguments()
    {
        Assert.Equal(1, GmcmWidgetOptions.Position(99, 1));
        Assert.Equal(0.85, GmcmWidgetOptions.WidthFraction(double.NaN));
        Assert.Equal(1d, GmcmWidgetOptions.WidthFraction(3));
        Assert.Equal(1, GmcmWidgetOptions.Height(-4));
        Assert.Equal(128, GmcmWidgetOptions.Padding(int.MaxValue));
        Assert.Equal(7u, GmcmWidgetOptions.ColorStyle(0xffff0007u));
        Assert.Equal(0x201u, GmcmWidgetOptions.ColorStyle(0x201));
    }

    [Fact]
    public void LocalSwatchPremultipliesAlphaWithoutChangingOpacity()
    {
        Assert.Equal(new Xna.Color(100, 50, 25, 128), GmcmWidgetOptions.LocalSwatchColor(new(200, 100, 50, 128)));
        Assert.Equal(new Xna.Color(0, 0, 0, 0), GmcmWidgetOptions.LocalSwatchColor(new(200, 100, 50, 0)));
        Assert.Equal(new Xna.Color(200, 100, 50, 255), GmcmWidgetOptions.LocalSwatchColor(new(200, 100, 50, 255)));
    }

    [Fact]
    public void StyledFragmentsKeepOnlyAllowedTagsAndDecodePlainEntities()
    {
        var text = "<b>A &amp; B</b><color r=\"255\" g=\"999\">C</color><unknown>D</unknown>";
        Assert.Equal("A & BCD", GmcmParagraphText.Format(text, true, false));
        var styled = GmcmParagraphText.Format(text, true, true);
        Assert.Contains("<b>A &amp; B</b>", styled);
        Assert.Contains("<color r=\"255\" g=\"0\" b=\"0\">C</color>", styled);
        Assert.DoesNotContain("unknown", styled);
    }

    [Fact]
    public void MalformedStyledTextRemainsLiteralAndXmlSafe()
    {
        Assert.Equal("a < b & c", GmcmParagraphText.Format("a < b & c", true, false));
        Assert.Equal("a &lt; b &amp; c", GmcmParagraphText.Format("a < b & c", true, true));
        Assert.Equal("<b>x</b>", GmcmParagraphText.Format("<b>x</b>", false, true));
        Assert.DoesNotContain("<!DOCTYPE", GmcmParagraphText.Format("<!DOCTYPE a [<!ENTITY x SYSTEM 'file:///nope'>]>&x;", true, true));
    }

    [Fact]
    public void WrapRespondsToWidthAndLongWordsAndExplicitNewlines()
    {
        Assert.Equal("ab cd\nef", GmcmParagraphText.Wrap("ab cd ef", 5, x => x.Length));
        Assert.Equal("ab\ncd\nef", GmcmParagraphText.Wrap("ab cd ef", 2, x => x.Length));
        Assert.Equal("abc\ndef\nx", GmcmParagraphText.Wrap("abcdef\nx", 3, x => x.Length));
        string status = "short";
        var live = new GmcmLiveParagraph(() => status);
        var shortHeight = live.Height();
        status = "one\ntwo\nthree";
        Assert.True(live.Height() > shortHeight);
        live.Draw(new Graphics.SpriteBatch(), default);
    }
}
