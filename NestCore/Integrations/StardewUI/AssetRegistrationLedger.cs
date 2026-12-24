using System;
using System.Collections.Generic;
using System.Linq;

namespace Mikew.NestCore.Integrations.StardewUI;

/// <summary>Process-lifetime ledger for an append-only provider. Failed registrations
/// are fenced because a throwing provider may already have appended a mapping.</summary>
internal sealed class AssetRegistrationLedger
{
    internal sealed record Mapping(string Kind, string Prefix, string Directory);
    private readonly Dictionary<string, (Mapping Mapping, bool Confirmed)> _entries = new();
    private readonly HashSet<Type> _models = new();
    private bool _assetsAttempted;
    private bool _assetsConfirmed;
    private static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public string RegisteredPrefix(string kind, string fallback)
        => _entries.TryGetValue(kind, out var entry) && entry.Confirmed ? entry.Mapping.Prefix : fallback;

    public void Register(IEnumerable<Mapping> mappings, Action<Mapping> register)
    {
        var batch = mappings.ToArray();
        var kinds = new HashSet<string>();
        foreach (var mapping in batch)
        {
            if (!kinds.Add(mapping.Kind))
                throw new InvalidOperationException($"Duplicate StardewUI asset kind: {mapping.Kind}");
            if (batch.Any(other => other.Kind != mapping.Kind &&
                    StringComparer.OrdinalIgnoreCase.Equals(other.Prefix, mapping.Prefix)) ||
                _entries.Values.Any(other => other.Mapping.Kind != mapping.Kind &&
                    StringComparer.OrdinalIgnoreCase.Equals(other.Mapping.Prefix, mapping.Prefix)))
                throw new InvalidOperationException($"Conflicting StardewUI asset prefix: {mapping.Prefix}");
            if (_entries.TryGetValue(mapping.Kind, out var existing) &&
                (!existing.Confirmed || !Paths.Equals(existing.Mapping.Directory, mapping.Directory) ||
                 !StringComparer.OrdinalIgnoreCase.Equals(existing.Mapping.Prefix, mapping.Prefix)))
                throw new InvalidOperationException($"Conflicting or uncertain StardewUI {mapping.Kind} mapping; restart required.");
        }
        foreach (var mapping in batch)
        {
            if (_entries.ContainsKey(mapping.Kind)) continue;
            _entries.Add(mapping.Kind, (mapping, false));
            register(mapping);
            _entries[mapping.Kind] = (mapping, true);
        }
    }

    public void PreloadAssets(Action preload)
    {
        if (_assetsConfirmed) return;
        if (_assetsAttempted)
            throw new InvalidOperationException("StardewUI asset preload state is uncertain; restart required.");
        _assetsAttempted = true;
        preload();
        _assetsConfirmed = true;
    }

    public void PreloadModels(IEnumerable<Type> models, Action<Type[]> preload)
    {
        var fresh = models.Distinct().Where(t => !_models.Contains(t)).ToArray();
        if (fresh.Length == 0) return;
        preload(fresh);
        _models.UnionWith(fresh);
    }
}
