using Microsoft.Xna.Framework;
using static Mikew.NestCore.Framework.IGMCMOptionsAPI;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Validate raw compatibility arguments before invoking extension widgets.</summary>
internal static class GmcmWidgetOptions
{
    public static int Position(int value, int fallback) => value is >= -1 and <= 1 ? value : fallback;
    public static uint ColorStyle(uint value)
    {
        var styles = value & 0xff;
        styles = styles == (uint)ColorPickerStyle.AllStyles ? styles : styles & 7u;
        var chooser = value & (3u << 8);
        return styles | (chooser == (3u << 8) ? 0 : chooser);
    }

    public static Color LocalSwatchColor(Color value)
        => new((byte)(value.R * value.A / 255), (byte)(value.G * value.A / 255),
            (byte)(value.B * value.A / 255), value.A);

    public static double WidthFraction(double value) => double.IsFinite(value) ? Math.Clamp(value, 0d, 1d) : 0.85;
    public static int Height(int value) => Math.Clamp(value, 1, 128);
    public static int Padding(int value) => Math.Clamp(value, 0, 128);
}
