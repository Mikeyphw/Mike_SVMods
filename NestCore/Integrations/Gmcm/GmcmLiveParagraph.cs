using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Plain dynamic text for the verified GMCM complex-widget height API.
/// Uses only its allocated right-hand column; never touches SpriteBatch state.</summary>
internal sealed class GmcmLiveParagraph
{
    private readonly Func<string> _text;
    private string? _lastText;
    private string _wrapped = "";
    private SpriteFont? _font;
    private int _width;
    private int _lineSpacing;
    private int _height = 1;

    public GmcmLiveParagraph(Func<string> text) => _text = text;

    private void Refresh()
    {
        var text = _text();
        var font = Game1.smallFont;
        var width = Math.Max(1, Math.Min(1200, Game1.uiViewport.Width - 200) / 2 - 24);
        var spacing = font.LineSpacing;
        if (text == _lastText && ReferenceEquals(font, _font) && width == _width && spacing == _lineSpacing)
            return;
        _lastText = text;
        _font = font;
        _width = width;
        _lineSpacing = spacing;
        _wrapped = GmcmParagraphText.Wrap(text, width, line => font.MeasureString(line).X);
        _height = string.IsNullOrWhiteSpace(_wrapped) ? 1 : Math.Max(1, (1 + _wrapped.Count(c => c == '\n')) * spacing + 8);
    }

    public int Height() { Refresh(); return _height; }
    public void Draw(SpriteBatch batch, Vector2 position)
    {
        Refresh();
        if (_font is not null && !string.IsNullOrWhiteSpace(_wrapped))
            batch.DrawString(_font, _wrapped, position, Game1.textColor);
    }
}
