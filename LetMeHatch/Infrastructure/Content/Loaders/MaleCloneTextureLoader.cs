using System;
using System.Collections.Generic;
using System.Linq;
using LetMeHatch.Core.Cloning;
using LetMeHatch.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Helpers.Content;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using static LetMeHatch.EnumsAndStrings.Enums;

namespace LetMeHatch.Infrastructure.Content.Loaders;

/// <summary>Loads only recorded CP male clone routes, independently of object texture generation.</summary>
public sealed class MaleCloneTextureLoader : IAssetRequestHandler<ContentContext>, IContentHandlerDebugInfo
{
    private static readonly CloneTextureInvalidationTracker LoadedAssets = new();

    public static void ClearCache() => LoadedAssets.Invalidate(
        name => ModEntry.HelperInstance.GameContent.InvalidateCache(name),
        (name, ex) => Warn(name, $"Could not invalidate: {ex.Message}"));

    internal static bool QueueDependencies(IEnumerable<string> names) => LoadedAssets.QueueDependents(names);
    internal static bool HasQueued => LoadedAssets.HasPending;
    internal static bool FlushQueued() => LoadedAssets.FlushPending(
        name => ModEntry.HelperInstance.GameContent.InvalidateCache(name),
        (name, ex) => Warn(name, $"Could not invalidate: {ex.Message}"));
    internal static void ResetSession() => LoadedAssets.ResetSession(retainNamesForRetry: true);

    public int Order => (int)AssetLoadPriority.Medium;
    public bool StopAfterHandle => false;
    public string DebugHandles => "Animals/MaleClones/<pack>/<female>/<type>";
    public string DebugGates => "Exact registered clone and texture type.";

    public bool IsMatch(AssetRequestedEventArgs e) => MaleCloneTexturePolicy.TryParse(e.NameWithoutLocale.BaseName, out _);
    public bool ShouldApply(ContentContext context, AssetRequestedEventArgs e) => true;

    public void Handle(AssetRequestedEventArgs e, ContentContext context) =>
        Register(e, context.Assets.ClonedAnimalsInfoList, context.Assets.LoadedContentPacks, AssetLoadPriority.Medium);

    internal static void Register(AssetRequestedEventArgs e, IEnumerable<ClonedAnimalInfo> clones,
        IEnumerable<IContentPack> packs, AssetLoadPriority priority)
    {
        var name = e.NameWithoutLocale.BaseName;
        if (!MaleCloneTexturePolicy.TryParse(name, out var route) || route is null)
            return;

        var matches = clones.Where(c => MaleCloneTexturePolicy.Matches(route, c.ContentPackID, c.FemaleKey, route.Type)
            && c.TextureLayout is not null
            && c.Textures.TryGetValue(route.Type, out var recorded)
            && string.Equals(recorded, name, StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if (matches.Length != 1)
            return;
        var clone = matches[0];
        var matchingPacks = packs.Where(p => string.Equals(p.Manifest.UniqueID, clone.ContentPackID,
            StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        var pack = matchingPacks.Length == 1 ? matchingPacks[0] : null;
        var layout = clone.TextureLayout ?? new MaleCloneTexturePolicy.Layout(16, 16, 0, 0, 32, 16);
        clone.TextureFallbacks.TryGetValue(route.Type, out var fallback);

        // All actual texture reads and GPU allocation happen inside SMAPI's load callback.
        e.LoadFrom(() =>
        {
            var texture = Load(name, route.Type, clone.FemaleKey, pack, fallback, layout);
            LoadedAssets.Track(name, string.IsNullOrWhiteSpace(fallback) || MaleCloneTexturePolicy.IsVirtual(fallback)
                ? new[] { "Data/FarmAnimals" } : new[] { "Data/FarmAnimals", fallback });
            return texture;
        }, priority);
    }

    private static Texture2D Load(string name, TextureType type, string female, IContentPack? pack,
        string? fallback, MaleCloneTexturePolicy.Layout layout)
    {
        try
        {
            var path = pack is null ? null : MaleCloneTexturePolicy.FindPackFile(pack.DirectoryPath, female, type);
            if (path is not null && pack!.HasFile(path))
            {
                var source = pack.ModContent.Load<Texture2D>(path);
                if (MaleCloneTexturePolicy.Fits(type, layout, source.Width, source.Height))
                    return Copy(source);
                Warn(name, $"Invalid dimensions {source.Width}x{source.Height} in {path}.");
            }
            else
                Warn(name, "Content pack or unique texture file missing.");
        }
        catch (Exception ex)
        {
            Warn(name, $"Pack texture load failed: {ex.Message}");
        }

        // Never recursively request a male clone route, even when another clone was specified as fallback.
        if (!string.IsNullOrWhiteSpace(fallback) && !MaleCloneTexturePolicy.IsVirtual(fallback)
            && !AssetNameIdentity.Normalize(fallback).StartsWith(CloneObjectTexturePolicy.AssetPrefix(ModEntry.ModManifestInstance.UniqueID), StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                var source = ModEntry.HelperInstance.GameContent.Load<Texture2D>(fallback);
                if (MaleCloneTexturePolicy.Fits(type, layout, source.Width, source.Height))
                    return Copy(source);
                Warn(name, $"Original texture '{fallback}' does not fit the clone layout.");
            }
            catch (Exception ex)
            {
                Warn(name, $"Original texture '{fallback}' unavailable: {ex.Message}");
            }
        }

        Warn(name, "Using diagnostic magenta texture (no suitable original).");
        var (width, height) = MaleCloneTexturePolicy.PlaceholderSize(type, layout);
        var data = new Color[width * height];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                data[y * width + x] = ((x / 4 + y / 4) & 1) == 0 ? Color.Magenta : Color.Black;
        return Create(width, height, data);
    }

    // SMAPI owns both caches; do not alias or dispose the borrowed pack/game source texture.
    private static Texture2D Copy(Texture2D source)
    {
        var data = new Color[source.Width * source.Height];
        source.GetData(data);
        return Create(source.Width, source.Height, data);
    }

    private static Texture2D Create(int width, int height, Color[] data)
    {
        return TextureOwnership.Create(
            () => new Texture2D(Game1.graphics.GraphicsDevice, width, height),
            texture => texture.SetData(data));
    }

    private static void Warn(string name, string message) =>
        ModEntry.MonitorInstance.Log($"[MaleCloneTextureLoader] {name}: {message}", LogLevel.Warn);
}
