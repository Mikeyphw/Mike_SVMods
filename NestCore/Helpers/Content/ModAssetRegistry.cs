using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Mikew.NestCore.Helpers.Content;

public sealed record ModAssetSpec(string GamePath, string RelativePath, IReadOnlyList<string>? Aliases = null);
public sealed record RegisteredModAsset(string GamePath, string RelativePath, string Extension);

/// <summary>Immutable batch of exact, locale-free asset identities. Basenames are never request keys.</summary>
public sealed class ModAssetRegistry
{
    private readonly string _root;
    private readonly Dictionary<string, RegisteredModAsset> _byName = new(AssetNameIdentity.Comparer);
    public IReadOnlyList<string> GamePaths => _byName.Keys.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();

    public ModAssetRegistry(string root, IEnumerable<ModAssetSpec> specs)
    {
        _root = Path.GetFullPath(root);
        foreach (var spec in specs)
        {
            if (!AssetPathPolicy.TryNormalize(spec.GamePath, out var name) ||
                !AssetPathPolicy.TryNormalize(spec.RelativePath, out var relative))
                throw new ArgumentException($"Invalid asset registration: {spec.GamePath} / {spec.RelativePath}");
            var ext = Path.GetExtension(relative).ToLowerInvariant();
            if (ext is not (".png" or ".tmx"))
                throw new NotSupportedException($"Unsupported asset extension: {relative}");
            var actual = AssetPathPolicy.ResolveExisting(_root, relative);
            if (actual is null)
                throw new FileNotFoundException($"Missing, unsafe or ambiguous mod asset: {relative}");
            var entry = new RegisteredModAsset(name, actual, ext);
            Add(name, entry);
            foreach (var alias in spec.Aliases ?? Array.Empty<string>())
            {
                if (!AssetPathPolicy.TryNormalize(alias, out var normalized))
                    throw new ArgumentException($"Invalid asset alias: {alias}");
                Add(normalized, entry);
            }
        }
    }

    private void Add(string name, RegisteredModAsset entry)
    {
        if (!_byName.TryAdd(name, entry))
            throw new InvalidOperationException($"Duplicate mod asset name or alias: {name}");
    }

    public bool TryGet(string gamePath, out RegisteredModAsset? asset)
    {
        asset = null;
        return AssetPathPolicy.TryNormalize(gamePath, out var name) && _byName.TryGetValue(name, out asset);
    }

    /// <summary>Recheck the packaged file before registering the load; no error-item substitution.</summary>
    public bool TryGetAvailable(string gamePath, out RegisteredModAsset? asset)
    {
        if (!TryGet(gamePath, out asset) || asset is null) return false;
        var path = AssetPathPolicy.ResolveExisting(_root, asset.RelativePath);
        if (string.Equals(path, asset.RelativePath, StringComparison.Ordinal)) return true;
        asset = null;
        return false;
    }
}
