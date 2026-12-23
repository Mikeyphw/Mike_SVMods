using System;
using LetMeHatch.Application.UseCases;
using LetMeHatch.GameAssetManagement;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace LetMeHatch.Infrastructure.ApplicationAdapters;

/// <summary>Infrastructure adapter that forwards asset-load hooks to the existing asset manager.</summary>
public sealed class AssetLoadsAdapter : IAssetLoads
{
    private readonly GameAssetManager _assets;

    public AssetLoadsAdapter(GameAssetManager assets)
    {
        _assets = assets ?? throw new ArgumentNullException(nameof(assets));
    }

    public void OnMaleClonesTextureRequested(AssetRequestedEventArgs e)
    {
        LetMeHatch.Infrastructure.Content.Loaders.MaleCloneTextureLoader.Register(e,
            _assets.ClonedAnimalsInfoList, _assets.LoadedContentPacks, AssetLoadPriority.Medium);
    }

    public void OnNestCoreGamePathsRequested(AssetRequestedEventArgs e)
    {
        // Intentionally no-op until NestCore game paths asset wiring is finalized.
    }
}
