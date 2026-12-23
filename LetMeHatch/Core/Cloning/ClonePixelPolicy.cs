using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Core.Cloning;

/// <summary>CPU-only tint math for premultiplied Color surfaces. Alpha of the tint is deliberately ignored,
/// matching the historical clone renderer. Source alpha is conserved; None returns exact source bytes.</summary>
public static class ClonePixelPolicy
{
    public static (byte R, byte G, byte B, byte A) Transform(byte r, byte g, byte b, byte a,
        byte tr, byte tg, byte tb, DynamicCloneTintMode mode)
    {
        if (mode is not (DynamicCloneTintMode.Grayscale or DynamicCloneTintMode.Multiply))
            return (r, g, b, a);
        if (a == 0) return (0, 0, 0, 0);
        // Valid premultiplied RGB never exceeds alpha. Clamp malformed input in tinted modes.
        float red = Math.Min(r, a), green = Math.Min(g, a), blue = Math.Min(b, a);
        if (mode == DynamicCloneTintMode.Grayscale)
            red = green = blue = 0.299f * red + 0.587f * green + 0.114f * blue;
        return ((byte)(red * (tr / 255f)), (byte)(green * (tg / 255f)),
            (byte)(blue * (tb / 255f)), a);
    }
}
