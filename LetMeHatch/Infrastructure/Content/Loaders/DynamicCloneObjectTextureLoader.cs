using System;
using System.Collections.Generic;
using LetMeHatch.Core.ClonePipeline;
using LetMeHatch.Infrastructure.ClonePipeline;
using LetMeHatch.Core.Cloning;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;
using Mikew.NestCore.Helpers.Content;
using LetMeHatch.Infrastructure.Content;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Infrastructure.Content.Loaders;

/// <summary>
/// Dynamically generates per-clone 16x16 textures under <c>Mods/&lt;UniqueId&gt;/Objects/Clones/&lt;cloneId&gt;</c>.
/// </summary>
public sealed class DynamicCloneObjectTextureLoader : IAssetRequestHandler<ContentContext>, IContentHandlerDebugInfo
{
    private readonly string _prefixLower;
    private readonly int _prefixLen;

    // SMAPI owns the returned textures; keep only names for explicit invalidation.
    private static readonly CloneTextureInvalidationTracker LoadedAssets = new();

    public DynamicCloneObjectTextureLoader(string modUniqueId)
    {
        if (string.IsNullOrWhiteSpace(modUniqueId))
            throw new ArgumentException("Mod unique id must be non-empty.", nameof(modUniqueId));

        _prefixLower = CloneObjectTexturePolicy.AssetPrefix(modUniqueId).ToLowerInvariant();
        _prefixLen = _prefixLower.Length;
    }

    
    public int Order => (int)AssetLoadPriority.Exclusive;

    public bool StopAfterHandle => false;

    public bool IsMatch(AssetRequestedEventArgs e)
    {
        var nameLower = e.NameWithoutLocale.BaseName.ToLowerInvariant();
        return CanLoad(nameLower, e);
    }

    public bool ShouldApply(ContentContext context, AssetRequestedEventArgs e) => true;

    public void Handle(AssetRequestedEventArgs e, ContentContext context)
    {
        var nameLower = e.NameWithoutLocale.BaseName.ToLowerInvariant();
        Load(nameLower, e);
    }

    public string DebugHandles => "Mods/<UniqueId>/Objects/Clones/<cloneId>";

    public string DebugGates => "assetNameLower starts with mods/<uniqueid>/objects/clones/.";

    private bool CanLoad(string assetNameLower, AssetRequestedEventArgs e)
        => assetNameLower.Length > _prefixLen && assetNameLower.StartsWith(_prefixLower, StringComparison.Ordinal);

    private void Load(string assetNameLower, AssetRequestedEventArgs e)
    {
        var fullName = e.NameWithoutLocale.BaseName;
        if (fullName.Length <= _prefixLen)
            return;

        var cloneId = fullName.Substring(_prefixLen);

        e.LoadFrom(
            () =>
            {
                var dependencies = new HashSet<string>(AssetNameIdentity.Comparer) { "Data/Objects", "Data/FarmAnimals" };
                var texture = BuildTexture(cloneId, dependencies);
                LoadedAssets.Track(fullName, dependencies);
                return texture;
            },
            AssetLoadPriority.Exclusive
        );
    }

    public static void ClearCache()
        => LoadedAssets.Invalidate(
            name => ModEntry.HelperInstance.GameContent.InvalidateCache(name),
            (name, ex) => LogWarn($"Could not invalidate clone texture '{name}': {ex.Message}"));

    internal static bool QueueDependencies(IEnumerable<string> names) => LoadedAssets.QueueDependents(names);
    internal static void QueueAll() => LoadedAssets.QueueAll();
    internal static void QueueOverrideChanges(IReadOnlySet<string> ids)
        => LoadedAssets.QueueMatching(name => CloneIdService.TryParseCloneId(name[CloneObjectTexturePolicy.AssetPrefix(ModEntry.ModManifestInstance.UniqueID).Length..],
            out _, out var original, out _) && (ids.Contains(original) || ids.Contains(name[CloneObjectTexturePolicy.AssetPrefix(ModEntry.ModManifestInstance.UniqueID).Length..])));
    internal static bool FlushQueued() => LoadedAssets.FlushPending(
        name => ModEntry.HelperInstance.GameContent.InvalidateCache(name),
        (name, ex) => LogWarn($"Could not invalidate clone texture '{name}': {ex.Message}"));
    internal static bool HasQueued => LoadedAssets.HasPending;
    internal static void ResetSession() => LoadedAssets.ResetSession(retainNamesForRetry: true);

    public static int CacheCount => LoadedAssets.Count;

    public static string[] GetCacheKeys(int maxKeys)
    {
        if (maxKeys <= 0) return Array.Empty<string>();
        var keys = LoadedAssets.GetNames();
        var count = Math.Min(maxKeys, keys.Length);
        var prefix = CloneObjectTexturePolicy.AssetPrefix(ModEntry.ModManifestInstance.UniqueID);
        var result = new string[count];
        for (var i = 0; i < count; i++)
            result[i] = keys[i][prefix.Length..];
        return result;
    }

    internal sealed record RenderInputs(CloneObjectSpriteSource Source, DynamicCloneTintMode Mode, Color Tint)
    {
        public Color[] Pixels()
        {
            var pixels = Source.ReadPixels();
            CloneObjectSpriteSource.TintPixels(pixels, Tint, Mode);
            return pixels;
        }
    }

    // Draft override null means use committed config; Transparent explicitly removes the clone override.
    internal static RenderInputs? ResolveRenderInputs(string cloneId, Color? draftOverride = null, ISet<string>? dependencies = null)
    {
        if (Game1.objectData is null ||
            !CloneIdService.TryParseCloneId(cloneId, out var animalKey, out var originalItemId, out var suffix) ||
            !Game1.objectData.TryGetValue(originalItemId, out var originalData) || originalData is null)
        {
            LogTrace($"No original object for clone '{cloneId}'.");
            return null;
        }
        if (dependencies is not null)
            foreach (var candidate in CloneObjectTexturePolicy.TextureCandidates(originalData.Texture))
                dependencies.Add(candidate);
        // Never re-enter our own dynamic object loader while resolving an original atlas.
        if (originalData.Texture?.Replace('\\', '/').StartsWith(
                CloneObjectTexturePolicy.AssetPrefix(ModEntry.ModManifestInstance.UniqueID), StringComparison.OrdinalIgnoreCase) == true || MaleCloneTexturePolicy.IsVirtual(originalData.Texture))
        {
            LogWarn($"Recursive clone texture source for '{cloneId}' refused.");
            return null;
        }
        Game1.objectData.TryGetValue(cloneId, out var cloneData);
        var source = CloneObjectSpriteSource.Resolve(originalData, clamp: true, LogTrace);
        if (source is null) return null;

        var mode = ModEntry.Config.DynamicCloneTintMode;
        if (!CloneObjectTexturePolicy.ShouldTint(ModEntry.Config.UseDynamicCloneTextures, mode,
            ModEntry.Config.ColorClonedMilk, suffix))
            return new(source, DynamicCloneTintMode.None, Color.White);

        var tint = ResolveTintWithSource(cloneId, animalKey, originalItemId, cloneData, originalData, draftOverride).Tint;
        return new(source, mode, tint);
    }

    private static Texture2D BuildTexture(string cloneId, ISet<string> dependencies)
    {
        try
        {
            var inputs = ResolveRenderInputs(cloneId, dependencies: dependencies);
            if (inputs is not null) return CloneObjectSpriteSource.Upload(inputs.Pixels());
        }
        catch (Exception ex) { LogWarn($"Clone '{cloneId}' texture generation failed: {ex.Message}"); }
        // The initialized result transfers to the content manager when the factory returns.
        return CloneObjectSpriteSource.Upload(new Color[16 * 16]);
    }

    internal static (string TextureName, string Crop) DescribeSource(ObjectData original, string cloneId, string originalItemId)
    {
        var source = CloneObjectSpriteSource.Resolve(original, clamp: true, LogTrace);
        return source is null ? ("<transparent fallback>", "<none>")
            : (source.Name, $"{source.Region.X},{source.Region.Y},16,16 (index={source.Index})");
    }

    internal static (Color Tint, string Source) ResolveTintWithSource(
        string cloneId, string animalKey, string originalItemId, ObjectData? cloneData,
        ObjectData originalData, Color? draftOverride = null)
    {
        Color? OverrideFor(string id) => ModEntry.Config.EggColors_ColorObject.TryGetValue(id, out var color)
            && color != Color.Transparent ? color : null;
        Color? exact = draftOverride.HasValue
            ? (draftOverride.Value == Color.Transparent ? null : draftOverride.Value)
            : OverrideFor(cloneId);
        var configColor = CloneObjectTexturePolicy.SelectOverride(exact, OverrideFor(originalItemId));
        var saved = ModEntry.CurrentAssetManager?.SavedColors;
        Color? savedColor = saved?.ItemColors is not null && saved.ItemColors.TryGetValue(animalKey, out var savedHex)
            ? ParseColor(savedHex) : null;
        return CloneObjectTexturePolicy.ResolveTint(configColor, savedColor, ParseColor(TryGetCloneHexColor(cloneData)),
            () => new ColorResolver().Resolve(new ColorResolutionContext(Key: cloneId, SeedKey: cloneId,
                ContextTags: cloneData?.ContextTags ?? originalData.ContextTags)));
    }

    private static string TryGetCloneHexColor(ObjectData? cloneData)
    {
        if (cloneData?.CustomFields is null)
            return string.Empty;

        return cloneData.CustomFields.TryGetValue("ClonedColor", out var v) ? (v ?? string.Empty) : string.Empty;
    }

    private static Color? ParseColor(string? hex)
        => CloneObjectTexturePolicy.ParseHex(hex) is { } rgb ? new Color(rgb.R, rgb.G, rgb.B) : null;

    private static void LogWarn(string message)
    {
        ModEntry.MonitorInstance.Log($"[DynamicCloneObjectTextureLoader] {message}", LogLevel.Warn);
    }

    private static void LogTrace(string message)
    {
        ModEntry.MonitorInstance.Log($"[DynamicCloneObjectTextureLoader] {message}", LogLevel.Trace);
    }

}
