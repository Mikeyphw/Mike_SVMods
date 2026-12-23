using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using static Mikew.NestCore.Framework.IGMCMOptionsAPI;

namespace Mikew.NestCore.Framework;

internal sealed class GmcmOptionsBindings
{
    internal delegate void ColorCall(
            IManifest mod,
            Func<Color> getValue,
            Action<Color> setValue,
            Func<string> name,
            Func<string>? tooltip = null,
            bool showAlpha = true,
            uint colorPickerStyle = 0,
            string? fieldId = null,
            Action<SpriteBatch, int, int, Color>? drawSample = null);
    public ColorCall? Color { get; init; }
    internal delegate Action<SpriteBatch, int, int, Color> SwatchCall(
        Action<SpriteBatch, Rectangle>? drawBackground = null,
        Action<SpriteBatch, Rectangle, Color>? drawForeground = null);
    public SwatchCall? Swatch { get; init; }

    internal delegate void ImageIndexCall(IManifest mod,
                            Func<uint> getValue,
                            Action<uint> setValue,
                            Func<string> name,
                            Func<uint> getMaxValue,
                            Func<int> maxImageHeight,
                            Func<int> maxImageWidth,
                            Action<uint, SpriteBatch, Vector2> drawImage,
                            Func<string>? tooltip = null,
                            Func<uint, String?>? label = null,
                            Func<uint, String?>? imageTooltipTitle = null,
                            Func<uint, String?>? imageTooltipText = null,
                            int arrowLocation = (int)ImageOptionArrowLocation.Top,
                            int labelLocation = (int)ImageOptionLabelLocation.Top,
                            string? fieldId = null);
    public ImageIndexCall? ImageIndex { get; init; }

    internal delegate void ImageChoicesCall(IManifest mod,
                            Func<uint> getValue,
                            Action<uint> setValue,
                            Func<string> name,
                            Func<(Func<String?> label, Texture2D sheet, Rectangle? sourceRect)[]> choices,
                            Func<string>? tooltip = null,
                            Func<uint, String?>? imageTooltipTitle = null,
                            Func<uint, String?>? imageTooltipText = null,
                            int arrowLocation = (int)ImageOptionArrowLocation.Top,
                            int labelLocation = (int)ImageOptionLabelLocation.Top,
                            string? fieldId = null);
    public ImageChoicesCall? ImageChoices { get; init; }

    internal delegate void HorizontalCall(IManifest mod,
                                    Func<double>? getWidthFraction = null,
                                    int height = 3,
                                    int padAbove = 0,
                                    int padBelow = 0,
                                    int alignment = (int)HorizontalAlignment.Center,
                                    Func<Color>? getColor = null,
                                    Func<Color>? getShadowColor = null);
    public HorizontalCall? Horizontal { get; init; }

    internal delegate void SimpleCall(IManifest mod,
                                          double widthFraction = 0.85,
                                          int height = 3,
                                          int padAbove = 0,
                                          int padBelow = 0,
                                          int alignment = (int)HorizontalAlignment.Center,
                                          Color? color = null,
                                          Color? shadowColor = null);
    public SimpleCall? Simple { get; init; }

    internal delegate void ParagraphCall(IManifest mod,
                                 string logName,
                                 Func<string> text,
                                 bool isStyledText);
    public ParagraphCall? Paragraph { get; init; }

    internal delegate void LegacyColorCall(
            IManifest mod,
            Func<Color> getValue,
            Action<Color> setValue,
            Func<string> name,
            Func<string>? tooltip = null,
            bool showAlpha = true,
            uint colorPickerStyle = 0,
            string? fieldId = null);
    public LegacyColorCall? LegacyColor { get; init; }

    public bool HasAny => Color is not null || LegacyColor is not null || ImageIndex is not null ||
        ImageChoices is not null || Horizontal is not null || Simple is not null || Paragraph is not null;

    public static GmcmOptionsBindings FromFull(IGMCMOptionsAPI? api) => api is null ? new() : new()
    {
        Color = api.AddColorOption,
        Swatch = api.MakeColorSwatchDrawer,
        ImageIndex = api.AddImageOption,
        ImageChoices = api.AddImageOption,
        Horizontal = api.AddHorizontalSeparator,
        Simple = api.AddSimpleHorizontalSeparator,
        Paragraph = api.AddDynamicParagraph
    };

    public static GmcmOptionsBindings Discover(IModRegistry registry, string modId,
        Integrations.Compatibility.OptionalApiDiscovery discovery)
    {
        var color = discovery.Get(() => registry.GetApi<IGmcmOptionsColorApi>(modId));
        var swatch = discovery.Get(() => registry.GetApi<IGmcmOptionsSwatchApi>(modId));
        var imageindex = discovery.Get(() => registry.GetApi<IGmcmOptionsImageIndexApi>(modId));
        var imagechoices = discovery.Get(() => registry.GetApi<IGmcmOptionsImageChoicesApi>(modId));
        var horizontal = discovery.Get(() => registry.GetApi<IGmcmOptionsHorizontalApi>(modId));
        var simple = discovery.Get(() => registry.GetApi<IGmcmOptionsSimpleApi>(modId));
        var paragraph = discovery.Get(() => registry.GetApi<IGmcmOptionsParagraphApi>(modId));
        var legacycolor = color is null ? discovery.Get(() => registry.GetApi<IGmcmOptionsLegacyColorApi>(modId)) : null;
        return new()
        {
            Color = color is null ? null : color.AddColorOption,
            Swatch = swatch is null ? null : swatch.MakeColorSwatchDrawer,
            ImageIndex = imageindex is null ? null : imageindex.AddImageOption,
            ImageChoices = imagechoices is null ? null : imagechoices.AddImageOption,
            Horizontal = horizontal is null ? null : horizontal.AddHorizontalSeparator,
            Simple = simple is null ? null : simple.AddSimpleHorizontalSeparator,
            Paragraph = paragraph is null ? null : paragraph.AddDynamicParagraph,
            LegacyColor = legacycolor is null ? null : legacycolor.AddColorOption,
        };
    }
}
