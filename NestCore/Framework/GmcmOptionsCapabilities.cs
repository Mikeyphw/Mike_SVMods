using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using static Mikew.NestCore.Framework.IGMCMOptionsAPI;

namespace Mikew.NestCore.Framework;

// Narrow signatures checked against GMCM Options v1.6.0/v2.0.0 and v2.1.0.
// The licensed full API mirror remains unchanged.
public interface IGmcmOptionsColorApi
{
    void AddColorOption(
            IManifest mod,
            Func<Color> getValue,
            Action<Color> setValue,
            Func<string> name,
            Func<string>? tooltip = null,
            bool showAlpha = true,
            uint colorPickerStyle = 0,
            string? fieldId = null,
            Action<SpriteBatch, int, int, Color>? drawSample = null);
}

public interface IGmcmOptionsImageIndexApi
{
    void AddImageOption(IManifest mod,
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
}

public interface IGmcmOptionsImageChoicesApi
{
    void AddImageOption(IManifest mod,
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
}

public interface IGmcmOptionsHorizontalApi
{
    void AddHorizontalSeparator(IManifest mod,
                                    Func<double>? getWidthFraction = null,
                                    int height = 3,
                                    int padAbove = 0,
                                    int padBelow = 0,
                                    int alignment = (int)HorizontalAlignment.Center,
                                    Func<Color>? getColor = null,
                                    Func<Color>? getShadowColor = null);
}

public interface IGmcmOptionsSimpleApi
{
    void AddSimpleHorizontalSeparator(IManifest mod,
                                          double widthFraction = 0.85,
                                          int height = 3,
                                          int padAbove = 0,
                                          int padBelow = 0,
                                          int alignment = (int)HorizontalAlignment.Center,
                                          Color? color = null,
                                          Color? shadowColor = null);
}

public interface IGmcmOptionsParagraphApi
{
    void AddDynamicParagraph(IManifest mod,
                                 string logName,
                                 Func<string> text,
                                 bool isStyledText);
}

public interface IGmcmOptionsLegacyColorApi
{
    void AddColorOption(
            IManifest mod,
            Func<Color> getValue,
            Action<Color> setValue,
            Func<string> name,
            Func<string>? tooltip = null,
            bool showAlpha = true,
            uint colorPickerStyle = 0,
            string? fieldId = null);
}

public interface IGmcmOptionsSwatchApi
{
    Action<SpriteBatch, int, int, Color> MakeColorSwatchDrawer(
        Action<SpriteBatch, Rectangle>? drawBackground = null,
        Action<SpriteBatch, Rectangle, Color>? drawForeground = null);
}
