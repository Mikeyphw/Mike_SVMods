using System;
using System.Collections.Generic;
using LetMeHatch.GameAssetManagement;
using LetMeHatch.Core.Cloning;
using LetMeHatch.Helpers;
using LetMeHatch.Integrations.StardewUi;
using LetMeHatch.Integrations.StardewUi.Advanced;
using LetMeHatch.Integrations.StardewUi.Breeding;
using LetMeHatch.Integrations.StardewUi.Colors;
using LetMeHatch.Models;
using Mikew.NestCore.Integrations.Gmcm;
using Mikew.NestCore.Integrations.StardewUI;
using Mikew.NestCore.Integrations.StardewUI.Dsl;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Objects;

namespace LetMeHatch.Application.Coordination;

public sealed partial class LmhCoordinator
{
    private const string EditorHubMenuId = "lmh.editorHub";
    private const string EditorHubViewFile = "LmhEditorHub";

    private StardewUiHost? _stardewUiHost;
    private StardewUiMenuHost? _editorHubMenuHost;
    private bool _stardewUiLayoutReady;
    private LmhEditorHubTab _requestedHubTab = LmhEditorHubTab.Breeding;

    public void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady || Game1.activeClickableMenu is not null)
            return;

        var cfg = _config.Get();

        if (cfg.OpenBreedingEditorKey.JustPressed())
        {
            OpenBreedingEditor();
            return;
        }

        if (cfg.OpenColorsEditorKey.JustPressed())
        {
            OpenColorsEditor();
            return;
        }

        if (cfg.OpenAdvancedMappingsEditorKey.JustPressed())
            OpenAdvancedMappingsEditor();
    }

    private void InitializeStardewUi()
    {
        _stardewUiHost ??= StardewUiHost.TryCreate(_core.Helper, _core.Manifest);
        RebuildStardewUiLayout();
    }

    private void RebuildStardewUiLayout()
    {
        if (_stardewUiHost is null)
        {
            _stardewUiLayoutReady = false;
            return;
        }

        _stardewUiHost.RebuildLayout(
            define: layout =>
            {
                layout.Menu(
                    EditorHubMenuId,
                    menu =>
                    {
                        menu.View(EditorHubViewFile);
                        LmhEditorHubViewModel? viewModel = null;
                        menu.Context(() => viewModel = CreateEditorHubViewModel());
                        menu.OwnResources(context => (context as LmhEditorHubViewModel)?.AttachPreviewRefresh(_core.Helper.Events.GameLoop));
                        menu.ConfigureController(controller =>
                        {
                            controller.DimmingAmount = 0.45f;
                            controller.CloseOnOutsideClick = true;
                            controller.EnableCloseButton();
                            controller.CanClose = () => viewModel?.CanCloseMenu() ?? true;
                        });
                    });
            },
            assets: new StardewUiAssetsOptions(ViewsDir: "assets/views", SpritesDir: "assets/sprites"),
            preloadAssetsOnce: true,
            preloadModels: new[]
            {
                typeof(LmhEditorHubViewModel),
                typeof(LmhBreedingEditorViewModel),
                typeof(LmhColorsEditorViewModel),
                typeof(LmhItemMappingsEditorViewModel),
                typeof(LmhSettingsEditorViewModel),
                typeof(LmhDebugEditorViewModel),
            });

        _stardewUiLayoutReady = true;
    }

    public bool HasStardewUiAvailable()
        => StardewUiHost.TryCreate(_core.Helper, _core.Manifest) is not null;

    public string GetBreedingEditorAvailabilityText()
        => HasStardewUiAvailable()
            ? "StardewUI editor hub is available and can open the Breeding tab."
            : "StardewUI editor hub requires StardewUI.";

    public string GetColorsEditorAvailabilityText()
        => HasStardewUiAvailable()
            ? "StardewUI editor hub is available and can open the Colors tab."
            : "StardewUI editor hub requires StardewUI.";

    public string GetAdvancedMappingsEditorAvailabilityText()
        => HasStardewUiAvailable()
            ? "StardewUI editor hub is available and can open the Mappings tab."
            : "StardewUI editor hub requires StardewUI.";

    public void OpenBreedingEditor()
        => OpenEditorHub(LmhEditorHubTab.Breeding);

    public void OpenColorsEditor()
        => OpenEditorHub(LmhEditorHubTab.Colors);

    public void OpenAdvancedMappingsEditor()
        => OpenEditorHub(LmhEditorHubTab.Mappings);

    private void OpenEditorHub(LmhEditorHubTab tab)
    {
        if (!Context.IsWorldReady || ModEntry.CurrentAssetManager is null)
            return;

        // Never initialize/reconfigure a view or change its requested tab while another menu owns input.
        if (_editorHubMenuHost?.Get(EditorHubMenuId) is { } current && ReferenceEquals(current.Menu, Game1.activeClickableMenu))
            return;
        if (!GmcmEditorLaunchPolicy.CanLaunchStandalone())
        {
            _log.Log(GmcmEditorLaunchPolicy.Instruction, LogLevel.Warn);
            return;
        }

        _stardewUiHost ??= StardewUiHost.TryCreate(_core.Helper, _core.Manifest);
        if (_stardewUiHost is null)
        {
            _log.Log("StardewUI isn't installed; breeding editor unavailable.", LogLevel.Warn);
            return;
        }

        if (!_stardewUiLayoutReady)
            RebuildStardewUiLayout();

        _requestedHubTab = tab;
        _editorHubMenuHost ??= _stardewUiHost.CreateMenuHost();
        try
        {
            if (_editorHubMenuHost.OpenAsActiveMenu(EditorHubMenuId) is null)
                _log.Log("Failed to open LetMeHatch StardewUI editor hub.", LogLevel.Error);
        }
        catch (Exception ex)
        {
            _log.Log($"Failed to open LetMeHatch StardewUI editor hub: {ex}", LogLevel.Error);
        }
    }

    internal void DisposeStardewUiEditor()
    {
        _editorHubMenuHost?.Dispose();
        _editorHubMenuHost = null;
    }

    private LmhEditorHubViewModel CreateEditorHubViewModel()
        => new(
            new LmhBreedingEditorViewModel(
                new LmhBreedingEditorService(),
                LoadBreedingPacksSnapshot,
                TryLoadBreedingFemaleRecord,
                SaveBreedingDraft,
                TryLoadFarmAnimalPreviewSprite),
            new LmhColorsEditorViewModel(
                new LmhColorsEditorService(),
                LoadColorsCatalog,
                SaveColorsDraft,
                TryLoadBorrowedEggPreviewSprite,
                TryLoadBorrowedEggPreviewSprite),
            new LmhItemMappingsEditorViewModel(
                new LmhItemMappingsEditorService(),
                LoadItemMappingsCatalog,
                SaveItemMappingsDraft,
                TryLoadFarmAnimalPreviewSprite,
                TryLoadObjectPreviewSprite),
            new LmhSettingsEditorViewModel(
                _config.Get,
                SaveSettingsDraft,
                LoadSettingsAnimals,
                GetBreedingEditorAvailabilityText,
                GetColorsEditorAvailabilityText,
                GetAdvancedMappingsEditorAvailabilityText),
            new LmhDebugEditorViewModel(
                _config.Get,
                SaveDebugDraft),
            _requestedHubTab);

    private IReadOnlyList<LmhBreedingPackRecord> LoadBreedingPacksSnapshot()
    {
        var manager = ModEntry.CurrentAssetManager;
        if (manager is null)
            return Array.Empty<LmhBreedingPackRecord>();

        return new LmhBreedingEditorService().LoadPacksSnapshot(manager.LoadedFemaleBreedingData, manager.LoadedContentPacks);
    }

    private LmhBreedingFemaleRecord? TryLoadBreedingFemaleRecord(string contentPackId, string femaleKey)
    {
        var manager = ModEntry.CurrentAssetManager;
        if (manager is null)
            return null;

        return new LmhBreedingEditorService().TryLoadFemaleRecord(
            manager.LoadedFemaleBreedingData,
            manager.BreedingConfigsByPack,
            contentPackId,
            femaleKey,
            out var record)
            ? record
            : null;
    }

    private void SaveBreedingDraft(string contentPackId, string femaleKey, LmhBreedingDraft draft)
    {
        var manager = ModEntry.CurrentAssetManager;
        if (manager is null)
            return;

        if (!manager.LoadedFemaleBreedingData.TryGetValue(contentPackId, out var byFemaleData)
            || !byFemaleData.TryGetValue(femaleKey, out var femaleData)
            || !manager.BreedingConfigsByPack.TryGetValue(contentPackId, out var byFemaleConfig)
            || !byFemaleConfig.TryGetValue(femaleKey, out var femaleConfig))
        {
            return;
        }

        new LmhBreedingEditorService().ApplyDraft(femaleData, femaleConfig, draft);
        GameAssetManager.SaveData(manager.BreedingConfigsByPack, "BreedingConfigsByPack");
        InvalidateAllContent();
        InvalidateGameContentCache();
    }

    private LmhColorsEditorCatalog LoadColorsCatalog()
        => new LmhColorsEditorService().LoadCatalog(_core.Helper, _config.Get());

    private void SaveColorsDraft(LmhColorsEditorDraft draft)
    {
        _config.Update(cfg => new LmhColorsEditorService().ApplyDraft(cfg, draft), save: true);
        InvalidateAllContent();
        InvalidateGameContentCache();
    }

    private readonly BorrowedPreviewPolicy.DiagnosticThrottle _missingEggPreview = new(TimeSpan.FromSeconds(30));
    private readonly BorrowedPreviewPolicy.DiagnosticThrottle _invalidEggPreview = new(TimeSpan.FromSeconds(30));
    private readonly BorrowedPreviewPolicy.DiagnosticThrottle _failedEggPreview = new(TimeSpan.FromSeconds(30));

    // Game/SMAPI-owned texture; only a source rectangle is returned.
    // StardewUI performs the RGB tint at draw time, so no CPU crop or GPU copy is needed.
    private Tuple<Texture2D, Rectangle>? TryLoadBorrowedEggPreviewSprite(string eggId)
    {
        try
        {
            var objects = _core.Helper.GameContent.Load<Dictionary<string, ObjectData>>(Mikew.NestCore.EnumsAndStrings.Strings.AssetNames.Objects);
            if (!objects.TryGetValue(eggId, out var data))
            {
                if (_missingEggPreview.ShouldReport(DateTimeOffset.UtcNow))
                    _log.Log($"Egg preview unavailable: '{eggId}' has no object data.", LogLevel.Trace);
                return null;
            }

            var textureName = string.IsNullOrWhiteSpace(data.Texture) ? Mikew.NestCore.EnumsAndStrings.Strings.AssetNames.SpringObjects : data.Texture;
            var texture = Game1.content.Load<Texture2D>(textureName);
            var region = texture.IsDisposed ? null : BorrowedPreviewPolicy.EggRegion(texture.Width, texture.Height, data.SpriteIndex);
            if (region is not { } crop)
            {
                if (_invalidEggPreview.ShouldReport(DateTimeOffset.UtcNow))
                    _log.Log($"Egg preview rejected: '{eggId}', texture '{textureName}', sprite {data.SpriteIndex} is disposed or out of bounds.", LogLevel.Warn);
                return null;
            }
            return Tuple.Create(texture, new Rectangle(crop.X, crop.Y, crop.Size, crop.Size));
        }
        catch (Exception ex)
        {
            if (_failedEggPreview.ShouldReport(DateTimeOffset.UtcNow))
                _log.Log($"Egg preview load failed for '{eggId}': {ex.Message}", LogLevel.Warn);
            return null;
        }
    }

    // Borrowed game-content and ItemRegistry textures: callers must never dispose them.
    private Tuple<Texture2D, Rectangle>? TryLoadFarmAnimalPreviewSprite(string animalKey)
    {
        try
        {
            if (!Game1.farmAnimalData.TryGetValue(animalKey, out var data))
                return null;

            if (string.IsNullOrWhiteSpace(data.Texture) || data.SpriteWidth <= 0 || data.SpriteHeight <= 0)
                return null;

            var texture = Game1.content.Load<Texture2D>(data.Texture);
            var rect = new Rectangle(0, 0, data.SpriteWidth, data.SpriteHeight);
            return Tuple.Create(texture, rect);
        }
        catch
        {
            return null;
        }
    }

    private Tuple<Texture2D, Rectangle>? TryLoadObjectPreviewSprite(string itemId)
    {
        try
        {
            var itemData = ItemRegistry.GetDataOrErrorItem(itemId);
            return Tuple.Create(itemData.GetTexture(), itemData.GetSourceRect());
        }
        catch
        {
            return null;
        }
    }

    private LmhItemMappingsEditorCatalog LoadItemMappingsCatalog()
    {
        var manager = ModEntry.CurrentAssetManager;
        return manager is null
            ? new LmhItemMappingsEditorCatalog(Array.Empty<LmhItemMappingsGroupRecord>())
            : new LmhItemMappingsEditorService().LoadCatalog(manager.SavedItemsData, _config.Get());
    }

    private void SaveItemMappingsDraft(LmhItemMappingsEditorDraft draft)
    {
        var manager = ModEntry.CurrentAssetManager;
        if (manager is null)
            return;

        _config.Update(cfg => new LmhItemMappingsEditorService().ApplyDraft(cfg, manager.SavedItemsData, draft), save: true);
        GameAssetManager.SaveData(manager.SavedItemsData);
        InvalidateAllContent();
        InvalidateGameContentCache();
    }

    private IReadOnlyList<LmhSettingsAnimalOption> LoadSettingsAnimals()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void Add(string key, string label)
        {
            if (string.IsNullOrWhiteSpace(key))
                return;
            map.TryAdd(key, string.IsNullOrWhiteSpace(label) ? key : label);
        }

        try
        {
            var data = _core.Helper.GameContent.Load<Dictionary<string, StardewValley.GameData.FarmAnimals.FarmAnimalData>>(Mikew.NestCore.EnumsAndStrings.Strings.AssetNames.FarmAnimals);
            foreach (var (key, animal) in data)
                Add(key, animal?.DisplayName ?? key);
        }
        catch
        {
        }

        var cfg = _config.Get();
        foreach (var key in cfg.EditedEggListsOptions.Keys)
            Add(key, key);
        foreach (var key in cfg.EditedBirthTextOptions.Keys)
            Add(key, key);
        foreach (var key in cfg.ClonedVanillaEggsOptions.Keys)
            Add(key, key);

        return map
            .Select(kvp => new LmhSettingsAnimalOption(kvp.Key, kvp.Value))
            .OrderBy(option => option.Label, StringComparer.OrdinalIgnoreCase)
            .ThenBy(option => option.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private void SaveSettingsDraft(LmhSettingsDraft draft)
    {
        _config.Update(cfg =>
        {
            cfg.EditEggListByName = draft.EditEggListByName;
            cfg.EditBirthText = draft.EditBirthText;
            cfg.AlternateBirthText = draft.AlternateBirthText;
            cfg.CloneVanillaEggs = draft.CloneVanillaEggs;
            cfg.DinoEggAsArtifact = draft.DinoEggAsArtifact;
            cfg.CloneMachineRules = draft.CloneMachineRules;
            cfg.UseDynamicCloneTextures = draft.UseDynamicCloneTextures;
            cfg.DynamicCloneTintMode = draft.DynamicCloneTintMode;
            cfg.OnlyFertilizedEggs = draft.OnlyFertilizedEggs;
            cfg.ColorClonedMilk = draft.ColorClonedMilk;
            cfg.ExclusiveRabbitWool = draft.ExclusiveRabbitWool;
            cfg.BreedingSystemEnabled = draft.BreedingSystemEnabled;
            cfg.DeterministicBreedingRng = draft.DeterministicBreedingRng;
            cfg.DailyLuckBonus = float.Parse(draft.DailyLuckBonusText, System.Globalization.CultureInfo.InvariantCulture);
            cfg.EggChances[LetMeHatch.EnumsAndStrings.Enums.ItemType.Normal] = float.Parse(draft.NormalEggChanceText, System.Globalization.CultureInfo.InvariantCulture);
            cfg.EggChances[LetMeHatch.EnumsAndStrings.Enums.ItemType.Large] = float.Parse(draft.LargeEggChanceText, System.Globalization.CultureInfo.InvariantCulture);
            cfg.EggChances[LetMeHatch.EnumsAndStrings.Enums.ItemType.FertilizedEgg] = float.Parse(draft.FertilizedEggChanceText, System.Globalization.CultureInfo.InvariantCulture);
            cfg.EditedEggListsOptions = new Dictionary<string, bool>(draft.EditedEggListsOptions, StringComparer.OrdinalIgnoreCase);
            cfg.EditedBirthTextOptions = new Dictionary<string, bool>(draft.EditedBirthTextOptions, StringComparer.OrdinalIgnoreCase);
            cfg.ClonedVanillaEggsOptions = new Dictionary<string, bool>(draft.ClonedVanillaEggsOptions, StringComparer.OrdinalIgnoreCase);
        }, save: true);

        InvalidateAllContent();
        InvalidateGameContentCache();
    }

    private void SaveDebugDraft(LmhDebugDraft draft)
    {
        _config.Update(cfg =>
        {
            cfg.ShowEdits = draft.ShowEdits;
            cfg.ShowAnimalKeys = draft.ShowAnimalKeys;
            cfg.VerboseLogging = draft.VerboseLogging;
            cfg.TestingLogging = draft.TestingLogging;
        }, save: true);
    }
}
