namespace Mikew.NestCore.Helpers.Content;

/// <summary>Shared overflow-safe validation for borrowed atlas regions.</summary>
public static class SpriteRegionPolicy
{
    public static bool IsRegionValid(int width, int height, int x, int y, int regionWidth, int regionHeight)
        => width > 0 && height > 0 && x >= 0 && y >= 0 && regionWidth > 0 && regionHeight > 0
            && (long)x + regionWidth <= width && (long)y + regionHeight <= height;

    public static (int X, int Y, int Size)? TileRegion(int width, int height, int index, int size)
    {
        if (size <= 0 || width < size || height < size || index < 0) return null;
        var columns = width / size;
        var y = (long)(index / columns) * size;
        var x = index % columns * size;
        return y <= int.MaxValue && IsRegionValid(width, height, x, (int)y, size, size)
            ? (x, (int)y, size) : null;
    }
}
