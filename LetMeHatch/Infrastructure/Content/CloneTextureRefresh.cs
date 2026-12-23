using LetMeHatch.Config;
using LetMeHatch.Infrastructure.Content.Loaders;
using Mikew.NestCore.Helpers.Content;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Infrastructure.Content;

/// <summary>Session-scoped content notifications, game-thread invalidations and editor revision.
/// No content loads run in an AssetsInvalidated event.</summary>
internal sealed class CloneTextureRefresh
{
    private readonly IModHelper _helper;
    private readonly HashSet<string> _previewSources = new(AssetNameIdentity.Comparer);
    private readonly object _gate = new();
    private bool _attached;
    private bool _previewDirty;
    private uint _retryAfter;
    private (bool Enabled, DynamicCloneTintMode Mode, bool Milk) _settings;
    private Dictionary<string, Color> _overrides;
    public long Revision { get; private set; }

    public CloneTextureRefresh(IModHelper helper, ModConfig config)
    {
        _helper = helper;
        _settings = Settings(config);
        _overrides = CopyOverrides(config);
    }

    private static (bool, DynamicCloneTintMode, bool) Settings(ModConfig config)
        => (config.UseDynamicCloneTextures, config.DynamicCloneTintMode, config.ColorClonedMilk);
    private static Dictionary<string, Color> CopyOverrides(ModConfig config)
    {
        var copy = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, color) in config.EggColors_ColorObject) copy[id] = color;
        return copy;
    }

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _helper.Events.Content.AssetsInvalidated += OnAssetsInvalidated;
        _helper.Events.GameLoop.UpdateTicked += OnTick;
    }

    public void Detach()
    {
        if (_attached)
        {
            _helper.Events.Content.AssetsInvalidated -= OnAssetsInvalidated;
            _helper.Events.GameLoop.UpdateTicked -= OnTick;
            _attached = false;
        }
        // Invalidate retained generated content before clearing the name-only session fence.
        DynamicCloneObjectTextureLoader.ClearCache();
        MaleCloneTextureLoader.ClearCache();
        DynamicCloneObjectTextureLoader.ResetSession();
        MaleCloneTextureLoader.ResetSession();
        lock (_gate)
        {
            _previewSources.Clear();
            _previewDirty = false;
        }
        _retryAfter = 0;
        Revision++;
    }

    public void TrackPreviewSources(IEnumerable<string> names)
    {
        lock (_gate)
            foreach (var name in names.Where(x => !string.IsNullOrWhiteSpace(x)))
                _previewSources.Add(AssetNameIdentity.Normalize(name));
    }

    public void ConfigChanged(ModConfig config)
    {
        var next = Settings(config);
        var overrides = CopyOverrides(config);
        var changed = new HashSet<string>(_overrides.Keys.Concat(overrides.Keys), StringComparer.OrdinalIgnoreCase);
        changed.RemoveWhere(id => _overrides.TryGetValue(id, out var oldColor) == overrides.TryGetValue(id, out var newColor)
            && oldColor == newColor);
        if (next != _settings)
            DynamicCloneObjectTextureLoader.QueueAll();
        else if (changed.Count != 0)
            DynamicCloneObjectTextureLoader.QueueOverrideChanges(changed);
        if (next != _settings || changed.Count != 0)
            lock (_gate) _previewDirty = true;
        _settings = next;
        _overrides = overrides;
    }

    private void OnAssetsInvalidated(object? sender, AssetsInvalidatedEventArgs e)
    {
        var names = e.NamesWithoutLocale.Select(x => AssetNameIdentity.Normalize(x.BaseName)).ToArray();
        // Both trackers queue transitive dependents and suppress their active batch.
        var cloneAffected = DynamicCloneObjectTextureLoader.QueueDependencies(names);
        var maleAffected = MaleCloneTextureLoader.QueueDependencies(names);
        lock (_gate)
            if (cloneAffected || maleAffected || names.Any(name => _previewSources.Contains(name)
                || AssetNameIdentity.Comparer.Equals(name, "Data/Objects")
                || AssetNameIdentity.Comparer.Equals(name, "Data/FarmAnimals")))
                _previewDirty = true;
    }

    private void OnTick(object? sender, UpdateTickedEventArgs e)
    {
        if (!_attached) return;
        if (_retryAfter != 0 && unchecked((int)(e.Ticks - _retryAfter)) < 0) return;
        var work = DynamicCloneObjectTextureLoader.HasQueued || MaleCloneTextureLoader.HasQueued;
        var cloneOk = DynamicCloneObjectTextureLoader.FlushQueued();
        var maleOk = MaleCloneTextureLoader.FlushQueued();
        _retryAfter = cloneOk && maleOk ? 0 : unchecked(e.Ticks + 60);
        lock (_gate)
        {
            if (work || _previewDirty) Revision++;
            _previewDirty = false;
        }
    }
}
