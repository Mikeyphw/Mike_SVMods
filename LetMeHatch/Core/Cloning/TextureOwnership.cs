using System;
using System.Diagnostics;

namespace LetMeHatch.Core.Cloning;

/// <summary>Centralize transfer of newly allocated resources; borrowed inputs never enter cleanup.</summary>
public static class TextureOwnership
{
    /// <summary>The result is caller-owned only after initialization succeeds.</summary>
    public static T Create<T>(Func<T> allocate, Action<T> initialize) where T : class, IDisposable
    {
        ArgumentNullException.ThrowIfNull(allocate);
        ArgumentNullException.ThrowIfNull(initialize);
        var resource = allocate();
        try
        {
            initialize(resource);
            return resource;
        }
        catch
        {
            try { resource.Dispose(); }
            catch (Exception ex) { Trace.TraceError("Texture allocation cleanup: {0}", ex); }
            throw;
        }
    }

    /// <summary>Legacy transforms can return their input. The result explicitly identifies that alias.</summary>
    public static TextureTransformResult<T> Classify<T>(T borrowedInput, T output) where T : class, IDisposable
        => new(output, !ReferenceEquals(borrowedInput, output));
}

/// <summary>Owned means the caller must dispose or transfer the distinct result; Borrowed means never dispose it.</summary>
public readonly record struct TextureTransformResult<T>(T Texture, bool Owned) where T : class, IDisposable;

/// <summary>No allocation and no disposal rights: a borrowed atlas plus a bounded region.</summary>
public static class BorrowedPreviewPolicy
{
    public static bool IsRegionValid(int width, int height, int x, int y, int regionWidth, int regionHeight)
        => width > 0 && height > 0 && x >= 0 && y >= 0 && regionWidth > 0 && regionHeight > 0
            && (long)x + regionWidth <= width && (long)y + regionHeight <= height;

    // Preserve the existing preview's 16px tile width, including narrow custom textures,
    // but reject invalid indices rather than wrapping/clamping to an unrelated item.
    public static (int X, int Y, int Size)? EggRegion(int width, int height, int index)
    {
        if (width <= 0 || height <= 0 || index < 0)
            return null;
        var size = Math.Min(width, 16);
        var columns = width / size;
        var y = (long)(index / columns) * size;
        var x = index % columns * size;
        return y <= int.MaxValue && IsRegionValid(width, height, x, (int)y, size, size)
            ? (x, (int)y, size) : null;
    }

    /// <summary>Rate limiter per category; no key cache growing with item count.</summary>
    public sealed class DiagnosticThrottle
    {
        private readonly TimeSpan _interval;
        private DateTimeOffset? _last;
        public DiagnosticThrottle(TimeSpan interval)
            => _interval = interval > TimeSpan.Zero ? interval : throw new ArgumentOutOfRangeException(nameof(interval));
        public bool ShouldReport(DateTimeOffset now)
        {
            if (_last is { } last && now >= last && now - last < _interval)
                return false;
            _last = now;
            return true;
        }
    }
}
