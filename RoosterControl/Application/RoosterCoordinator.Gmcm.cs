using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Integrations.Gmcm;
using RoosterControl.Application.Compat;
using RoosterControl.Application.Hatching;
using RoosterControl.Constants;
using RoosterControl.Enums;
using RoosterControl.Framework.Config;
using RoosterControl.Integrations.StardewUi.Compat;
using RoosterControl.Integrations.Gmcm;
using RoosterControl.Integrations.Gmcm.Pages;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.FarmAnimals;
using StardewValley.ItemTypeDefinitions;
using Mikew.NestCore.Helpers.Logging;

using ILetMeHatchApi = Mikew.NestCore.Framework.ILetMeHatchApi;
using IWildEggsApi = Mikew.NestCore.Framework.IWildEggsApi;
using static Mikew.NestCore.Helpers.Logging.ScopedLogCatalog;

namespace RoosterControl.Application;

internal sealed partial class RoosterCoordinator
{
    private GmcmConfigHost<RoosterControlConfig>? _gmcmHost;
    private RoosterControlGmcmMenu? _gmcmMenu;
    private bool _gmcmRebuildQueued;
    private string _compatSourcesSummary = string.Empty;
    private string _compatValidationSummary = string.Empty;
    private DateTimeOffset? _compatValidationLastRunAt;
    private int _compatValidationWarnings;
    private int _compatValidationErrors;
    private string _compatValidationLastReason = string.Empty;
    private bool _gmcmResetAllArmed;
    private bool _gmcmResetEggSourcesArmed;
    private bool _gmcmResetRoosterProvidersArmed;
    private RoosterCompatEditorService? _compatEditorService;
    private RoosterCompatEditorDraft _gmcmCompatDraft = new();
    private CompatSelectionState? _gmcmCompatOwner;
    private CompatSelectionState? _gmcmCompatBaseline;
    private string? _gmcmConfigBaseline;
    private bool _gmcmConfigResetPending;

    private string? ConfigFingerprint()
    {
        try
        {
            return System.Text.Json.JsonSerializer.Serialize(Config,
                new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        }
        catch (Exception ex)
        {
            Monitor.Log($"Cannot compare GMCM config snapshots; preserving normal save behavior: {ex.Message}", LogLevel.Trace);
            return null;
        }
    }

    private void ClearGmcmCompatDraft()
    {
        _gmcmCompatDraft = new();
        _gmcmCompatOwner = null;
        _gmcmCompatBaseline = null;
        _gmcmResetAllArmed = _gmcmResetEggSourcesArmed = _gmcmResetRoosterProvidersArmed = false;
    }

    public void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        HatchApi =
            Helper.ModRegistry.GetApi<ILetMeHatchApi>("Mikew.lmh")
            ?? Helper.ModRegistry.GetApi<ILetMeHatchApi>("Mikew.letmehatch.smapi");
        WildEggsApi = Helper.ModRegistry.GetApi<IWildEggsApi>("Mikew.eggsinwild");

        if (!Helper.ModRegistry.IsLoaded("Mikew.nestcore"))
            throw new InvalidOperationException("NestCore is required but was not found.");

        _gmcmHost = GmcmConfigHost<RoosterControlConfig>.TryCreate(
            helper: Helper,
            manifest: ModManifest,
            getConfig: () => Config,
            reset: ResetConfig,
            save: SaveConfig
        );

        if (_gmcmHost is null)
            return;

        _gmcmMenu = new RoosterControlGmcmMenu(this, BuildCompatPage);

        _gmcmHost.RebuildLayout(
            define: _gmcmMenu.DefineLayout,
            fieldIdPrefix: ModManifest.UniqueID,
            titleScreenOnly: false,
            force: true,
            attachLocaleHandler: true
        );
    }

    public void OnLocaleChanged(object? sender, LocaleChangedEventArgs e)
    {
        // GMCM rebuild is handled by NestCore when attachLocaleHandler=true.
        RequestInvalidate(FarmAnimalsAssetName);
        RequestInvalidate(ObjectsAssetName);
    }

    private void ResetConfig()
    {
        ClearGmcmCompatDraft();
        _gmcmConfigResetPending = true;
        Config = RoosterControlConfig.CreateDefault();

        // Treat a GMCM reset as "new config" for catalog seeding.
        _catalogs = _catalogManager.LoadOrCreateAll(Helper, Monitor);
        var changed = _catalogManager.ApplyToConfig(Config, _catalogs, isNewConfig: true, Config.General.CatalogApplyMode, Monitor);
        if (changed)
            ConfigManager.Save(Helper, Config);

        if (Context.IsWorldReady && TryLoadFarmAnimals(out var farmAnimals, out _))
            EnsureCompatValidationState(farmAnimals, reason: "gmcm save", log: true, category: ModRoosterControlCategory.Gmcm);

        InvalidateDailyPlanCache("config reset");
        _needsRoosterSetup = true;
        RequestInvalidate(FarmAnimalsAssetName);
        RequestInvalidate(ObjectsAssetName);

        RequestGmcmRebuild();
    }

    private void SaveConfig()
    {
        var fingerprint = ConfigFingerprint();
        var configChanged = _gmcmConfigResetPending || fingerprint is null || fingerprint != _gmcmConfigBaseline;
        if (configChanged)
        {
            ConfigManager.Save(Helper, Config);
            _gmcmConfigBaseline = ConfigFingerprint();
            _gmcmConfigResetPending = false;
        }

        var compatChanged = TryApplyGmcmCompatOnSave();
        if (!configChanged || compatChanged)
            return;

        if (Context.IsWorldReady && TryLoadFarmAnimals(out var farmAnimals, out _))
            EnsureCompatValidationState(farmAnimals, reason: "gmcm save", log: true, category: ModRoosterControlCategory.Gmcm);

        InvalidateDailyPlanCache("config saved");
        _needsRoosterSetup = true;
        RequestInvalidate(FarmAnimalsAssetName);
        RequestInvalidate(ObjectsAssetName);
    }

private void BuildCompatPage(GmcmPageBuilder<RoosterControlConfig> b)
{
    ClearGmcmCompatDraft();
    _gmcmConfigBaseline = ConfigFingerprint();
    b.Section("compat.settings");
    b.Bool(cfg => cfg.General.BetterTrufflesCompat, optionId: "compat.betterTrufflesCompat", tooltip: true);
    b.Bool(cfg => cfg.General.EnableStuckInside, optionId: "compat.enableStuckInside", tooltip: true);

    b.Separator(simple: true);

    b.Section("compat.sources");

    if (!Context.IsWorldReady)
    {
        b.Paragraph("compat.sources.not_ready");
        return;
    }

    EnsureCompatInitialized();
    EnsureRoostersSetup();
    var compatEditor = GetCompatEditorService();

    _invalidations.Flush();

    Dictionary<string, FarmAnimalData> data;
    try
    {
        data = Helper.GameContent.Load<Dictionary<string, FarmAnimalData>>(FarmAnimalsAssetName);
    }
    catch (Exception ex)
    {
        LogScopedHelper.Log(_log, ModRoosterControlCategory.Gmcm, $"Failed to load {FarmAnimalsAssetName} for GMCM compat sources page: {ex}", LogLevel.Error);
        b.Paragraph("compat.sources.error");
        return;
    }

    b.Paragraph("compat.sources.help");

    b.ParagraphGmcmOptionsStatus();
    if (!b.SupportsImageChoices)
    {
        b.Paragraph("compat.sources.fallback_help");
        b.Separator(id: "compat_sources_fallback_sep", simple: true);
    }

    var compatSnapshot = compatEditor.LoadSnapshot(_saveState.Compat, data);
    var owner = _saveState.Compat;
    var baseline = ProviderSelectionPolicy.Copy(owner);
    _gmcmCompatOwner = owner;
    _gmcmCompatBaseline = baseline;
    _compatSourcesSummary = compatEditor.BuildSummaryText(_saveState.Compat, data);


    b.Separator(simple: true);

    b.Section("compat.validation");
    b.Paragraph("compat.validation.help");
    EnsureCompatValidationState(data, reason: "gmcm page", log: false, category: ModRoosterControlCategory.Gmcm);
    b.ParagraphDynamic(() => _compatValidationSummary, styled: true, id: "compat_validation_summary");


    b.Separator(simple: true);

    b.Section("compat.reset");
    b.Paragraph("compat.reset.help");

    b.Bool(
        "compat.reset.resetAll",
        () => false,
        v => { if (ReferenceEquals(baseline, _gmcmCompatBaseline)) _gmcmResetAllArmed = v; },
        tooltip: true,
        fieldId: $"{ModManifest.UniqueID}.compat.reset.all"
    );

    b.Bool(
        "compat.reset.resetEggSources",
        () => false,
        v => { if (ReferenceEquals(baseline, _gmcmCompatBaseline)) _gmcmResetEggSourcesArmed = v; },
        tooltip: true,
        fieldId: $"{ModManifest.UniqueID}.compat.reset.eggs"
    );

    b.Bool(
        "compat.reset.resetRoosterProviders",
        () => false,
        v => { if (ReferenceEquals(baseline, _gmcmCompatBaseline)) _gmcmResetRoosterProvidersArmed = v; },
        tooltip: true,
        fieldId: $"{ModManifest.UniqueID}.compat.reset.roosters"
    );
    b.ParagraphDynamic(() => _compatSourcesSummary, styled: true, id: "compat_sources_summary");

    b.Separator("compat_sources_sep_eggs", simple: true);
    b.Section("compat.sources.eggs");

    var totalKinds = compatSnapshot.EggGroups.Sum(g => g.Kinds.Count);
    var kindIndex = 0;

    void AddEggKindPicker(RoosterCompatEggKindRecord kindRecord, bool addSeparatorAfter)
    {
        var kind = kindRecord.Kind;
        var allowed = kindRecord.AvailableSources.ToArray();

        var displayNames = _compatSelection.EggCatalog.Sources
            .Where(s => s.EggKind == kind && !string.IsNullOrWhiteSpace(s.SourceId))
            .GroupBy(s => s.SourceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().DisplayName ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        allowed = allowed
            .OrderBy(id => displayNames.TryGetValue(id, out var name) && !string.IsNullOrWhiteSpace(name) ? name : id, StringComparer.OrdinalIgnoreCase)
            .ThenBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (allowed.Length == 0)
        {
            b.ParagraphDynamic(() => _i18n.GetString("config.compatSources.egg.noValidSourcesFound", new { eggKind = kind }));
            if (addSeparatorAfter)
                b.Separator(id: $"compat_egg_sep_{kind}", simple: true);
            return;
        }

        var original = GetSelectedEggSourceId(kind, allowed[0]);
        var originalIndex = Array.FindIndex(allowed, v => string.Equals(v, original, StringComparison.OrdinalIgnoreCase));
        void StageEgg(string value)
        {
            if (!ReferenceEquals(baseline, _gmcmCompatBaseline))
                return;
            if (!allowed.Contains(value, StringComparer.OrdinalIgnoreCase))
                return;
            if (string.Equals(value, original, StringComparison.OrdinalIgnoreCase))
                _gmcmCompatDraft.EggSelections?.Remove(kind);
            else
                (_gmcmCompatDraft.EggSelections ??= new())[kind] = value;
        }

        if (b.SupportsImageChoices && originalIndex >= 0 && TryBuildEggSourceChoices(kind, allowed, data, out var eggChoices))
        {
            b.ImagePicker(
                elementId: $"compat_sources_egg_{kind}",
                name: () => _i18n.GetString($"config.compatSources.egg.{kind}.name"),
                tooltip: () => _i18n.GetString($"config.compatSources.egg.{kind}.description"),
                getValue: () => (uint)originalIndex,
                setValue: v => StageEgg(v < (uint)allowed.Length ? allowed[(int)v] : ""),
                choices: () => eggChoices,
                fieldId: $"{ModManifest.UniqueID}.compat.sources.egg.{kind}"
            );
        }
        else
        {
            b.StableChoice(
                elementId: $"compat_sources_egg_{kind}",
                name: () => _i18n.GetString($"config.compatSources.egg.{kind}.name"),
                tooltip: () => _i18n.GetString($"config.compatSources.egg.{kind}.description"),
                getValue: () => original,
                setValue: StageEgg,
                ids: allowed,
                formatValue: FormatEggSourceValue,
                fieldId: $"{ModManifest.UniqueID}.compat.sources.egg.{kind}",
                comparer: StringComparer.OrdinalIgnoreCase
            );
        }

        b.ParagraphDynamic(
            text: () => BuildEggSelectionValidationNote(kind, data),
            styled: true,
            id: $"compat_egg_note_{kind}"
        );

        if (addSeparatorAfter)
            b.Separator(id: $"compat_egg_sep_{kind}", simple: true);
    }

    foreach (var group in compatSnapshot.EggGroups)
    {
        b.Section(group.Section);

        foreach (var kind in group.Kinds)
        {
            kindIndex++;
            AddEggKindPicker(kind, addSeparatorAfter: kindIndex < totalKinds);
        }

        if (kindIndex < totalKinds)
            b.Separator(id: $"compat_egg_group_sep_{group.Section}", simple: true);
    }

    b.Separator("compat_sources_sep_roosters", simple: true);
    b.Section("compat.sources.roosters");

    var roosterProviderIds = ProviderSelectionPolicy.Catalog(compatSnapshot.ProviderRecords.Select(s => s.ProviderId));
    if (roosterProviderIds.Length == 0)
    {
        b.Paragraph("compat.sources.roosters.noProvidersFound");
    }
    else
    {
        var original = ProviderSelectionPolicy.Current(baseline.EnabledRoosterSources, roosterProviderIds);
        var roosterAllowedArray = new[] { ProviderSelectionPolicy.Keep, ProviderSelectionPolicy.All }
            .Concat(roosterProviderIds.Select(ProviderSelectionPolicy.Single)).ToArray();

        void StageProvider(string value)
        {
            if (!ReferenceEquals(baseline, _gmcmCompatBaseline))
                return;
            if (!roosterAllowedArray.Contains(value, StringComparer.Ordinal)) return;
            _gmcmCompatDraft.OfferedProviderIds = roosterProviderIds;
            _gmcmCompatDraft.ProviderChoice = value == original ? null : value;
        }

        if (b.SupportsImageChoices && TryBuildRoosterProviderChoices(roosterAllowedArray, out var roosterChoices))
        {
            b.ImagePicker(
                elementId: "compat_sources_roosters",
                name: () => _i18n.GetString("config.compatSources.roosters.name"),
                tooltip: () => _i18n.GetString("config.compatSources.roosters.description"),
                getValue: () => (uint)Array.IndexOf(roosterAllowedArray, original),
                setValue: v => StageProvider(v < (uint)roosterAllowedArray.Length ? roosterAllowedArray[(int)v] : ""),
                choices: () => roosterChoices,
                fieldId: $"{ModManifest.UniqueID}.compat.sources.roosters"
            );
        }
        else
        {
            b.StableChoice(
                elementId: "compat_sources_roosters",
                name: () => _i18n.GetString("config.compatSources.roosters.name"),
                tooltip: () => _i18n.GetString("config.compatSources.roosters.description"),
                getValue: () => original,
                setValue: StageProvider,
                ids: roosterAllowedArray,
                formatValue: FormatRoosterProviderValue,
                fieldId: $"{ModManifest.UniqueID}.compat.sources.roosters"
            );
        }
    }

    b.ParagraphDynamic(
        text: () => BuildRoosterProvidersValidationNote(data),
        styled: true,
        id: "compat_rooster_note"
    );
}

private RoosterCompatEditorService GetCompatEditorService()
{
    EnsureCompatInitialized();
    return _compatEditorService ??= new RoosterCompatEditorService(_compatSelection);
}



private string BuildCompatSourcesSummary(IDictionary<string, FarmAnimalData> data)
{
    return GetCompatEditorService().BuildSummaryText(_saveState.Compat, data);
}


private string BuildEggSelectionValidationNote(EggKind kind, IDictionary<string, FarmAnimalData> data)
{
    return GetCompatEditorService().BuildEggSelectionValidationNote(_saveState.Compat, kind, data);
}

private string BuildRoosterProvidersValidationNote(IDictionary<string, FarmAnimalData> data)
{
    return GetCompatEditorService().BuildRoosterProvidersValidationNote(_saveState.Compat, data);
}

private bool TryBuildEggSourceChoices(
    EggKind kind,
    string[] allowed,
    IDictionary<string, FarmAnimalData> data,
    out (Func<string?> label, Texture2D sheet, Rectangle? sourceRect)[] choices)
{
    var list = new List<(Func<string?> label, Texture2D sheet, Rectangle? sourceRect)>();

    foreach (var sid in allowed)
    {
        var src = _compatSelection.EggCatalog.Sources
            .FirstOrDefault(s => s.EggKind == kind && s.SourceId.Equals(sid, StringComparison.OrdinalIgnoreCase));

        if (src is null || !_compatSelection.TryResolveEggSourceItemId(src, data, out var itemId, out _))
        {
            list.Add((() => FormatEggSourceValue(sid), Game1.mouseCursors, new Rectangle(0, 0, 1, 1)));
            continue;
        }

        try
        {
            var itemData = ItemRegistry.GetDataOrErrorItem(itemId);
            list.Add((() => FormatEggSourceValue(sid), itemData.GetTexture(), itemData.GetSourceRect()));
        }
        catch
        {
            list.Add((() => FormatEggSourceValue(sid), Game1.mouseCursors, new Rectangle(0, 0, 1, 1)));
        }
    }

    choices = list.ToArray();
    return choices.Length > 0;
}

private string GetSelectedEggSourceId(EggKind kind, string fallback)
    => _saveState.Compat.SelectedEggSources.TryGetValue(kind, out var sid) && !string.IsNullOrWhiteSpace(sid)
        ? sid
        : fallback;

private string FormatEggSourceValue(string sourceId)
{
    var src = _compatSelection.EggCatalog.Sources
        .FirstOrDefault(s => s.SourceId.Equals(sourceId, StringComparison.OrdinalIgnoreCase));

    if (src is null)
        return sourceId;

    // Keep labels short for the common case; include IDs only when the display name is ambiguous.
    var isAmbiguous = _compatSelection.EggCatalog.Sources.Any(s =>
        !s.SourceId.Equals(src.SourceId, StringComparison.OrdinalIgnoreCase)
        && string.Equals(s.DisplayName, src.DisplayName, StringComparison.OrdinalIgnoreCase));

    return isAmbiguous ? $"{src.DisplayName} ({src.SourceId})" : src.DisplayName;
}


private bool TryBuildRoosterProviderChoices(
    string[] allowed,
    out (Func<string?> label, Texture2D sheet, Rectangle? sourceRect)[] choices)
{
    var list = new List<(Func<string?> label, Texture2D sheet, Rectangle? sourceRect)>();

    foreach (var value in allowed)
    { 
        var captured = value;
        list.Add((() => FormatRoosterProviderValue(captured), Game1.mouseCursors, new Rectangle(0, 0, 1, 1)));
    }

    choices = list.ToArray();
    return choices.Length > 0;
}

private string FormatRoosterProviderValue(string value)
{
    if (value == ProviderSelectionPolicy.All)
        return _i18n.GetString("config.compatSources.roosters.allowed.all");

    if (value == ProviderSelectionPolicy.Keep)
        return _i18n.GetString("config.compatSources.roosters.allowed.keep");

    var providerId = ProviderSelectionPolicy.ProviderId(value);
    var src = _compatSelection.RoosterCatalog.Sources
        .FirstOrDefault(s => s.SourceId.Equals(providerId, StringComparison.OrdinalIgnoreCase));

    if (src is null)
        return value;

    var isAmbiguous = _compatSelection.RoosterCatalog.Sources.Any(s =>
        !s.SourceId.Equals(src.SourceId, StringComparison.OrdinalIgnoreCase)
        && string.Equals(s.DisplayName, src.DisplayName, StringComparison.OrdinalIgnoreCase));

    return isAmbiguous ? $"{src.DisplayName} ({src.SourceId})" : src.DisplayName;
}


private bool TryApplyGmcmCompatOnSave()
{
    var draft = _gmcmCompatDraft;
    var owner = _gmcmCompatOwner;
    var baseline = _gmcmCompatBaseline;
    var resetEggs = _gmcmResetAllArmed || _gmcmResetEggSourcesArmed;
    var resetRoosters = _gmcmResetAllArmed || _gmcmResetRoosterProvidersArmed;

    // Consume staged setters once, not during save/reset of individual controls.
    _gmcmCompatDraft = new();
    _gmcmResetAllArmed = _gmcmResetEggSourcesArmed = _gmcmResetRoosterProvidersArmed = false;
    if (draft.ProviderChoice is null && (draft.EggSelections?.Count ?? 0) == 0 && !resetEggs && !resetRoosters)
        return false;

    if (!Context.IsWorldReady || !Context.IsMainPlayer || owner is null || baseline is null
        || !ReferenceEquals(owner, _saveState.Compat) || !ProviderSelectionPolicy.SameState(owner, baseline))
    {
        Monitor.Log("GMCM compatibility selection was not saved: save or selection changed. Reopen GMCM.", LogLevel.Warn);
        RequestGmcmRebuild();
        return false;
    }

    // Explicit reset wins for its own domain, never for an unrelated domain.
    if (resetEggs)
        draft.EggSelections = null;
    if (resetRoosters)
        draft.ProviderChoice = null;
    if (!GetCompatEditorService().TryPrepareDraft(owner, draft, out var candidate, out var error))
    {
        Monitor.Log(error ?? "Invalid GMCM compatibility selection.", LogLevel.Warn);
        RequestGmcmRebuild();
        return false;
    }

    if (resetEggs || resetRoosters)
    {
        var defaults = ProviderSelectionPolicy.Copy(candidate);
        if (resetEggs)
            defaults.SelectedEggSources.Clear();
        if (resetRoosters)
            defaults.EnabledRoosterSources.Clear();
        _compatSelection.InitializeOrRepair(defaults, out _);
        if (resetEggs)
            candidate.SelectedEggSources = defaults.SelectedEggSources;
        if (resetRoosters)
            candidate.EnabledRoosterSources = defaults.EnabledRoosterSources;
    }

    if (ProviderSelectionPolicy.SameState(owner, candidate))
        return false;
    return CommitCompatDraft(owner, candidate, "gmcm compatibility selection saved");
}

private bool CommitCompatDraft(CompatSelectionState owner, CompatSelectionState candidate, string reason)
{
    if (!Context.IsWorldReady || !Context.IsMainPlayer || !ReferenceEquals(owner, _saveState.Compat))
        return false;
    if (ProviderSelectionPolicy.SameState(owner, candidate))
        return true;

    // SMAPI write throws on failure in RC's own save store. Keep live state unchanged
    // until accepted, and retain its identity for existing editor references.
    try
    {
        ProviderSelectionPolicy.Commit(owner, candidate, value =>
        {
            _saveState.Compat = value;
            try { _saveData.Write(SaveStateKey, _saveState); }
            finally { _saveState.Compat = owner; }
        });
    }
    catch (Exception ex)
    {
        Monitor.Log($"Compatibility save failed: {ex}", LogLevel.Error);
        return false;
    }

    try
    {
        ApplyPersistedCompatChange(reason);
    }
    catch (Exception ex)
    {
        Monitor.Log($"Compatibility selection saved but runtime refresh failed: {ex}", LogLevel.Error);
        RequestGmcmRebuild();
    }
    return true;
}

private bool TryResetCompatSelections(bool resetEggSources, bool resetRoosterProviders, string reason, out string? summary)
{
    summary = null;

    if (!Context.IsWorldReady)
    {
        summary = "Reset skipped: no save loaded.";
        return false;
    }

    EnsureCompatInitialized();

    if (resetEggSources)
        _saveState.Compat.SelectedEggSources.Clear();

    if (resetRoosterProviders)
        _saveState.Compat.EnabledRoosterSources.Clear();

    // Re-run deterministic repair to seed defaults.
    _compatSelection.InitializeOrRepair(_saveState.Compat, out summary);

    PersistAndApplyCompatChange(reason);
    return true;
}

private bool TryResetCompatEggKind(EggKind kind, string reason, out string? summary)
{
    summary = null;

    if (!Context.IsWorldReady)
    {
        summary = "Reset skipped: no save loaded.";
        return false;
    }

    EnsureCompatInitialized();

    _saveState.Compat.SelectedEggSources.Remove(kind);

    _compatSelection.InitializeOrRepair(_saveState.Compat, out summary);

    PersistAndApplyCompatChange(reason);
    return true;
}



private void PersistAndApplyCompatChange(string reason)
{
    _saveData.Write(SaveStateKey, _saveState);
    ApplyPersistedCompatChange(reason);
}

private void ApplyPersistedCompatChange(string reason)
{
    InvalidateDailyPlanCache(reason);
    _needsRoosterSetup = true;

    EnsureRoostersSetup();

    RequestInvalidate(FarmAnimalsAssetName);
    if (RoosterHelper.FemaleEggs.Count > 0)
        RequestInvalidate(ObjectsAssetName);

    _invalidations.Flush();
    try
    {
        var data = Helper.GameContent.Load<Dictionary<string, FarmAnimalData>>(FarmAnimalsAssetName);
        ApplyCompatSelectionsToRuntime(data);
        _compatSourcesSummary = BuildCompatSourcesSummary(data);
    }
    catch (Exception ex)
    {
        LogScopedHelper.Log(_log, ModRoosterControlCategory.Gmcm, $"GMCM: failed to apply compat selections after change: {ex}", LogLevel.Error);
    }

    RequestGmcmRebuild();
}
    private void RequestGmcmRebuild()
    {
        if (_gmcmHost is null)
            return;

        if (_gmcmRebuildQueued)
            return;

        _gmcmRebuildQueued = true;
        _nextTick.Enqueue(() =>
        {
            _gmcmRebuildQueued = false;
            _gmcmHost?.RebuildLayout(
                define: _gmcmMenu!.DefineLayout,
                fieldIdPrefix: ModManifest.UniqueID,
                titleScreenOnly: false,
                force: true,
                attachLocaleHandler: true
            );
        });
    }
}
