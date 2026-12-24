using Mikew.NestCore.Helpers.Content;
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
    // Preserve the existing preview's 16px tile width, including narrow custom textures,
    // but reject invalid indices rather than wrapping/clamping to an unrelated item.
    public static (int X, int Y, int Size)? EggRegion(int width, int height, int index)
    {
        if (width <= 0 || height <= 0 || index < 0)
            return null;
        return SpriteRegionPolicy.TileRegion(width, height, index, Math.Min(width, 16));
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
