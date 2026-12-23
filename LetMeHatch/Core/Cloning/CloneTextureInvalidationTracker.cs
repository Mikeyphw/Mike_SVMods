using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace LetMeHatch.Core.Cloning;

/// <summary>Tracks generated asset names without owning GPU textures.</summary>
public sealed class CloneTextureInvalidationTracker
{
    private readonly ConcurrentDictionary<string, byte> _loaded = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _loaded.Count;

    public void Track(string assetName) => _loaded.TryAdd(assetName, 0);

    public string[] GetNames()
    {
        var keys = new List<string>(_loaded.Keys);
        keys.Sort(StringComparer.OrdinalIgnoreCase);
        return keys.ToArray();
    }

    public void Invalidate(Action<string> invalidate, Action<string, Exception> onError)
    {
        foreach (var name in _loaded.Keys)
        {
            if (!_loaded.TryRemove(name, out _))
                continue;
            try
            {
                invalidate(name);
            }
            catch (Exception ex)
            {
                // Retain failures for the next explicit invalidation.
                Track(name);
                onError(name, ex);
            }
        }
    }
}
