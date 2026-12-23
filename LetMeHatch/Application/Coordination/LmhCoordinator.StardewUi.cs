using static LetMeHatch.Integrations.StardewUi.EditorStrings;
using System;
using System.Collections.Generic;
using LetMeHatch.GameAssetManagement;
using LetMeHatch.Core.Cloning;
using LetMeHatch.Helpers;
using LetMeHatch.Infrastructure.Content.Loaders;
using static LetMeHatch.EnumsAndStrings.Enums;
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
                        menu.OwnResources(context => (context as LmhEditorHubViewModel)?.AttachPreviewRefresh(_core.Helper.Events.GameLoop, () => _textureRefresh.Revision, () => _core.Helper.Translation.Locale));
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
            ? UiText("ui.message.editor-available", "StardewUI editor hub is available and can open the {{tab}} tab.", ("tab", UiText("ui.label.breeding", "Breeding")))
            : UiText("ui.label.editor-unavailable", "StardewUI editor hub requires StardewUI.");

    public string GetColorsEditorAvailabilityText()
        => HasStardewUiAvailable()
            ? UiText("ui.message.editor-available", "StardewUI editor hub is available and can open the {{tab}} tab.", ("tab", UiText("ui.label.colors", "Colors")))
            : UiText("ui.label.editor-unavailable", "StardewUI editor hub requires StardewUI.");

    public string GetAdvancedMappingsEditorAvailabilityText()
        => HasStardewUiAvailable()
            ? UiText("ui.message.editor-available", "StardewUI editor hub is available and can open the {{tab}} tab.", ("tab", UiText("ui.label.mappings", "Mappings")))
            : UiText("ui.label.editor-unavailable", "StardewUI editor hub requires StardewUI.");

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
                TryLoadBorrowedEggPreviewSprite,
                TryLoadDraftClonePreviewSprite),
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
        // Absent/default-all palettes are semantically equivalent. Only changed disabled
        // groups require rebuilding object/animal metadata; RGB overrides use the targeted queue.
        static HashSet<string> Disabled(IEnumerable<KeyValuePair<string, Dictionary<string, bool>>> map)
            => new(map.SelectMany(entry => entry.Value.Where(group => !group.Value)
                .Select(group => entry.Key + "\0" + group.Key)), StringComparer.OrdinalIgnoreCase);
        var changedPalette = !Disabled(_config.Get().EggColors).SetEquals(Disabled(draft.PaletteSelections));
        _config.Update(cfg => new LmhColorsEditorService().ApplyDraft(cfg, draft), save: true);
        if (changedPalette)
        {
            InvalidateAllContent();
            InvalidateGameContentCache();
        }
    }

    private readonly BorrowedPreviewPolicy.DiagnosticThrottle _missingEggPreview = new(TimeSpan.FromSeconds(30));
    private readonly BorrowedPreviewPolicy.DiagnosticThrottle _invalidEggPreview = new(TimeSpan.FromSeconds(30));
    private readonly BorrowedPreviewPolicy.DiagnosticThrottle _failedEggPreview = new(TimeSpan.FromSeconds(30));

    // Browsing uses borrowed committed object data; detail clones render the original with draft inputs.
    private Tuple<Texture2D, Rectangle>? TryLoadBorrowedEggPreviewSprite(string eggId)
    {
        try
        {
            if (Game1.objectData is null || !Game1.objectData.TryGetValue(eggId, out var data) || data is null)
            {
                if (_missingEggPreview.ShouldReport(DateTimeOffset.UtcNow))
                    _log.Log($"Egg preview unavailable: '{eggId}' has no object data.", LogLevel.Trace);
                return null;
            }
            _textureRefresh.TrackPreviewSources(CloneObjectTexturePolicy.TextureCandidates(data.Texture));
            var source = CloneObjectSpriteSource.Resolve(data, clamp: false, message =>
            {
                if (_invalidEggPreview.ShouldReport(DateTimeOffset.UtcNow)) _log.Log(message, LogLevel.Trace);
            });
            return source is null ? null : Tuple.Create(source.Texture, source.Region);
        }
        catch (Exception ex)
        {
            if (_failedEggPreview.ShouldReport(DateTimeOffset.UtcNow))
                _log.Log($"Egg preview load failed for '{eggId}': {ex.Message}", LogLevel.Warn);
            return null;
        }
    }

    // The single reusable buffer belongs exclusively to the editor VM. Never update a borrowed atlas.
    private (Tuple<Texture2D, Rectangle>? Sprite, Texture2D? Buffer, string Status) TryLoadDraftClonePreviewSprite(
        string cloneId, Color draftOverride, Texture2D? buffer)
    {
        try
        {
            var dependencies = new HashSet<string>();
            var inputs = DynamicCloneObjectTextureLoader.ResolveRenderInputs(cloneId, draftOverride, dependencies);
            _textureRefresh.TrackPreviewSources(dependencies);
            if (inputs is null) return (null, buffer, UiText("ui.label.clone-source-unavailable", "Clone source unavailable (transparent in game)."));
            if (inputs.Mode == DynamicCloneTintMode.None)
                return (Tuple.Create(inputs.Source.Texture, inputs.Source.Region), buffer, UiText("ui.label.clone-tint-disabled", "Clone preview: tint disabled"));
            var pixels = inputs.Pixels();
            if (buffer is { IsDisposed: false })
                buffer.SetData(pixels);
            else
                buffer = CloneObjectSpriteSource.Upload(pixels);
            return (Tuple.Create(buffer, new Rectangle(0, 0, 16, 16)), buffer,
                UiText("ui.message.clone-preview", "Clone preview: {{mode}} — {{color}}", ("mode", UiChoice(inputs.Mode.ToString())), ("color", $"#{inputs.Tint.R:X2}{inputs.Tint.G:X2}{inputs.Tint.B:X2}")));
        }
        catch (Exception ex)
        {
            if (_failedEggPreview.ShouldReport(DateTimeOffset.UtcNow))
                _log.Log($"Draft clone preview failed for '{cloneId}': {ex.Message}", LogLevel.Warn);
            return (null, buffer, UiText("ui.label.clone-preview-unavailable", "Clone preview unavailable."));
        }
    }

    // Borrowed game-content and ItemRegistry textures: callers must never dispose them.
    private Tuple<Texture2D, Rectangle>? TryLoadFarmAnimalPreviewSprite(string animalKey)
    {
        try
        {
            if (!Game1.farmAnimalData.TryGetValue(animalKey, out var data))
                return null;

            if (data.SpriteWidth <= 0 || data.SpriteHeight <= 0)
                return null;

            var name = (string.IsNullOrWhiteSpace(data.Texture) ? $"Animals/{animalKey}" : data.Texture).Replace('\\', '/');
            if (!CloneObjectTexturePolicy.IsValidTextureName(name)) return null;
            _textureRefresh.TrackPreviewSources(new[] { name });
            var texture = Game1.content.Load<Texture2D>(name);
            var rect = new Rectangle(0, 0, data.SpriteWidth, data.SpriteHeight);
            return !texture.IsDisposed && BorrowedPreviewPolicy.IsRegionValid(texture.Width, texture.Height, rect.X, rect.Y, rect.Width, rect.Height)
                ? Tuple.Create(texture, rect) : null;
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
            if (Game1.objectData is not null && Game1.objectData.TryGetValue(itemId.StartsWith("(O)", StringComparison.Ordinal) ? itemId[3..] : itemId, out var obj) && obj is not null)
                _textureRefresh.TrackPreviewSources(CloneObjectTexturePolicy.TextureCandidates(obj.Texture));
            var itemData = ItemRegistry.GetData(itemId);
            if (itemData is null) return null;
            var texture = itemData.GetTexture();
            var rect = itemData.GetSourceRect();
            return !texture.IsDisposed && BorrowedPreviewPolicy.IsRegionValid(texture.Width, texture.Height, rect.X, rect.Y, rect.Width, rect.Height)
                ? Tuple.Create(texture, rect) : null;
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
