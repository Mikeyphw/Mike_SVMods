using RoosterControl.Application.Assets;
using RoosterControl.Application.Objects;
using RoosterControl.Application.Compat;
using Mikew.NestCore.Helpers.Content;
using Mikew.NestCore.Helpers.Localization;
using StardewValley.GameData.Objects;
using Mikew.NestCore.Helpers;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using System.Text.Json;
#if !RCTRL_DEV
using RoosterControl.Generated;
#endif

namespace RoosterControl.Application;

internal sealed partial class RoosterCoordinator
{
    private const string CompatEggSourcesAssetSuffix = "compat/egg_sources";
    private const string CompatRoosterSourcesAssetSuffix = "compat/rooster_sources";

    private FarmAnimalsAssetEditor? _farmAnimalsEditor;
    private ObjectsAssetEditor? _objectsEditor;
    private FertilizedEggsAssetEditor? _fertilizedEggsEditor;

    private BetterTrufflesContextTagService? _betterTrufflesTags;

    private string GetCompatAssetName(string suffix)
        => $"Mods/{ModManifest.UniqueID}/{suffix}";

    private string FormatFertilizedName(ObjectData baseEgg)
    {
        var eggName = GameDisplayNames.Object(baseEgg, _i18n.GetPlayerText("gameplay.fallback.egg", "Egg"));
        return _i18n.GetPlayerText("egg.fertilized.name", "{{eggName}} (Fertilized)", new { eggName });
    }


    private void InitializeAssetPipeline()
    {
        _assetPipeline = new AssetPipelineHost<RoosterCoordinator>(Helper, Monitor, () => this);
        _assetPipeline.RegisterModAssets(AssetHandler, order: -100);

        // Compat catalogs (CP-patchable). These load from built-in defaults; Content Patcher can override them.
        _assetPipeline.RegisterHandler(
            AssetRequestRegistration<RoosterCoordinator>.FromHandler(
                debugName: "CompatEggSourcesCatalog",
                order: -50,
                isMatch: e => e.NameWithoutLocale.BaseName.Equals(GetCompatAssetName(CompatEggSourcesAssetSuffix), System.StringComparison.OrdinalIgnoreCase),
                shouldApply: (_, _) => true,
                handle: (ctx, e) =>
                {
                    e.LoadFrom(
                        () => LoadCompatJsonAsset<EggSourcesCatalog>("data/compat/egg_sources.json"),
                        AssetLoadPriority.Exclusive
                    );
                })
        );

        _assetPipeline.RegisterHandler(
            AssetRequestRegistration<RoosterCoordinator>.FromHandler(
                debugName: "CompatRoosterSourcesCatalog",
                order: -49,
                isMatch: e => e.NameWithoutLocale.BaseName.Equals(GetCompatAssetName(CompatRoosterSourcesAssetSuffix), System.StringComparison.OrdinalIgnoreCase),
                shouldApply: (_, _) => true,
                handle: (ctx, e) =>
                {
                    e.LoadFrom(
                        () => LoadCompatJsonAsset<RoosterSourcesCatalog>("data/compat/rooster_sources.json"),
                        AssetLoadPriority.Exclusive
                    );
                })
        );


        _assetPipeline.RegisterHandler(
            AssetRequestRegistration<RoosterCoordinator>.FromHandler(
                debugName: nameof(FarmAnimalsAssetEditor),
                order: 10,
                isMatch: e => e.NameWithoutLocale.BaseName.Equals(FarmAnimalsAssetName, System.StringComparison.OrdinalIgnoreCase),
                shouldApply: (ctx, _) => ctx.HasDayStarted,
                handle: (ctx, e) =>
                {
                    ctx._farmAnimalsEditor ??= new FarmAnimalsAssetEditor(ctx.RoosterHelper, ctx.SetRoosterData, ctx.TryApplyDailyFarmAnimalsEdits);
                    ctx._farmAnimalsEditor.Edit(e);
                })
        );

        _assetPipeline.RegisterHandler(
            AssetRequestRegistration<RoosterCoordinator>.FromHandler(
                debugName: nameof(ObjectsAssetEditor),
                order: 20,
                isMatch: e => e.NameWithoutLocale.BaseName.Equals(ObjectsAssetName, System.StringComparison.OrdinalIgnoreCase),
                shouldApply: (ctx, _) => ctx.HasDayStarted,
                handle: (ctx, e) =>
                {
                    ctx._fertilizedEggsEditor ??= new FertilizedEggsAssetEditor(
                        roosterHelper: ctx.RoosterHelper,
                        formatFertilizedName: ctx.FormatFertilizedName,
                        getFertilizedDescription: () => ctx._i18n.GetPlayerText("egg.fertilized.description", "A fertilized egg ready to hatch."),
                        cloneEggsEnabled: ctx.GetHatchApiCloneEggsOption
                    );
                    ctx._fertilizedEggsEditor.Edit(e);

                    ctx._betterTrufflesTags ??= new BetterTrufflesContextTagService();
                    ctx._objectsEditor ??= new ObjectsAssetEditor(ctx.RoosterHelper, ctx._betterTrufflesTags);
                    ctx._objectsEditor.Edit(e);
                })
        );

        _assetPipeline.Attach();
    }

    private static readonly JsonSerializerOptions CompatJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private T LoadCompatJsonAsset<T>(string relativePath)
        where T : class, new()
    {
#if RCTRL_DEV
        return Helper.Data.ReadJsonFile<T>(relativePath) ?? new T();
#else
        var json = EmbeddedTextStore.GetOrThrow(EmbeddedTextFiles.Files, relativePath, context: "RoosterControl compat");
        return JsonSerializer.Deserialize<T>(json, CompatJsonOptions) ?? new T();
#endif
    }
}
