using static EggsInWild.Infrastructure.Integrations.StardewUi.EditorStrings;
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Helpers.UI;

namespace EggsInWild.Infrastructure.Integrations.StardewUi.WildAnimals;

public sealed class WildAnimalDraftViewModel : ObservableObject
{
    internal void RefreshEditorLocale()
    {
        OnPropertyChanged(nameof(ProgressionDefaultText));
        OnPropertyChanged(nameof(ProgressionCurrentText));
        OnPropertyChanged(nameof(ProgressionEffectiveText));
        OnPropertyChanged(nameof(ProgressionSectionLabel));
        OnPropertyChanged(nameof(ProgressionSummaryText));
        OnPropertyChanged(nameof(WarningSummary));
        OnPropertyChanged(nameof(ScalarSummary));
        OnPropertyChanged(nameof(EnabledText));
        OnPropertyChanged(nameof(LargeEggText));
        OnPropertyChanged(nameof(MagicText));
        OnPropertyChanged(nameof(EnabledComparison));
        OnPropertyChanged(nameof(LargeEggComparison));
        OnPropertyChanged(nameof(MagicComparison));
        OnPropertyChanged(nameof(PriceComparison));
        OnPropertyChanged(nameof(ScalarSectionLabel));
        OnPropertyChanged(nameof(LocationTypesSectionLabel));
        OnPropertyChanged(nameof(ModGroupsSectionLabel));
        OnPropertyChanged(nameof(DirtySummary));
        foreach (var location in LocationTypes) location.RefreshEditorLocale();
        foreach (var group in ModGroups) group.RefreshEditorLocale();
    }

    private readonly WildAnimalsEditorService _service;
    private readonly string? _progressionAnimalKey;
    private readonly bool _progressionDefaultEnabled;
    private readonly bool? _baseProgressionConfigured;

    private bool _enabled;
    private bool _largeEgg;
    private bool _isMagic;
    private bool? _progressionConfiguredEnabled;
    private string _priceText;
    private string _newModGroupId = "";
    private string _priceError = "";
    private string _headerStatus = UiText("ui.label.ready", "Ready");
    private Tuple<Texture2D, Rectangle>? _previewSprite;
    private string _previewStatus = "";
    private string _warningSummary = "";
    private bool _hasWarnings;
    private IReadOnlyList<WildAnimalLocationTypeEditorViewModel> _locationTypes = Array.Empty<WildAnimalLocationTypeEditorViewModel>();
    private IReadOnlyList<WildAnimalModGroupEditorViewModel> _modGroups = Array.Empty<WildAnimalModGroupEditorViewModel>();

    public WildAnimalDraftViewModel(
        WildAnimalsEditorService service,
        WildAnimalDraft draft,
        string? progressionAnimalKey,
        bool progressionDefaultEnabled,
        bool? progressionConfiguredEnabled)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        Draft = draft ?? throw new ArgumentNullException(nameof(draft));
        _progressionAnimalKey = progressionAnimalKey;
        _progressionDefaultEnabled = progressionDefaultEnabled;
        _baseProgressionConfigured = progressionConfiguredEnabled;
        _enabled = draft.Enabled;
        _largeEgg = draft.LargeEgg;
        _isMagic = draft.IsMagic;
        _progressionConfiguredEnabled = progressionConfiguredEnabled;
        _priceText = draft.Price.ToString();

        _locationTypes = draft.LocationTypes
            .Select(location => new WildAnimalLocationTypeEditorViewModel(location.Key, location.BaseAllowed, location.Allowed, RefreshState))
            .ToList();

        _modGroups = draft.ModGroups
            .Select(group => new WildAnimalModGroupEditorViewModel(group.ModId, group.BaseKeys, group.Keys, RefreshState, RemoveModGroup))
            .ToList();

        AddModGroupCommand = new RelayCommand(AddModGroupCore, CanAddModGroup);
        ResetEnabledCommand = new RelayCommand(() => Enabled = Draft.BaseEnabled, () => Enabled != Draft.BaseEnabled);
        ResetLargeEggCommand = new RelayCommand(() => LargeEgg = Draft.BaseLargeEgg, () => LargeEgg != Draft.BaseLargeEgg);
        ResetIsMagicCommand = new RelayCommand(() => IsMagic = Draft.BaseIsMagic, () => IsMagic != Draft.BaseIsMagic);
        ResetPriceCommand = new RelayCommand(() => PriceText = Draft.BasePrice.ToString(), () => PriceText != Draft.BasePrice.ToString());
        UseDefaultProgressionCommand = new RelayCommand(UseDefaultProgressionCore, () => HasProgressionSettings && ProgressionConfiguredEnabled is not null);
        ForceProgressionEnabledCommand = new RelayCommand(ForceProgressionEnabledCore, () => HasProgressionSettings && ProgressionConfiguredEnabled != true);
        ForceProgressionDisabledCommand = new RelayCommand(ForceProgressionDisabledCore, () => HasProgressionSettings && ProgressionConfiguredEnabled != false);
        RefreshState();
    }

    public WildAnimalDraft Draft { get; }
    public string Key => Draft.Key;
    public IReadOnlyList<WildAnimalLocationTypeEditorViewModel> LocationTypes
    {
        get => _locationTypes;
        private set => SetProperty(ref _locationTypes, value);
    }

    public IReadOnlyList<WildAnimalModGroupEditorViewModel> ModGroups
    {
        get => _modGroups;
        private set => SetProperty(ref _modGroups, value);
    }

    public RelayCommand AddModGroupCommand { get; }
    public RelayCommand ResetEnabledCommand { get; }
    public RelayCommand ResetLargeEggCommand { get; }
    public RelayCommand ResetIsMagicCommand { get; }
    public RelayCommand ResetPriceCommand { get; }
    public RelayCommand UseDefaultProgressionCommand { get; }
    public RelayCommand ForceProgressionEnabledCommand { get; }
    public RelayCommand ForceProgressionDisabledCommand { get; }

    public void AddModGroup() => AddModGroupCommand.Execute(null);
    public void ResetEnabled() => ResetEnabledCommand.Execute(null);
    public void ResetLargeEgg() => ResetLargeEggCommand.Execute(null);
    public void ResetIsMagic() => ResetIsMagicCommand.Execute(null);
    public void ResetPrice() => ResetPriceCommand.Execute(null);
    public void UseDefaultProgression() => UseDefaultProgressionCommand.Execute(null);
    public void ForceProgressionEnabled() => ForceProgressionEnabledCommand.Execute(null);
    public void ForceProgressionDisabled() => ForceProgressionDisabledCommand.Execute(null);

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (!SetProperty(ref _enabled, value))
                return;

            RefreshState();
        }
    }

    public bool LargeEgg
    {
        get => _largeEgg;
        set
        {
            if (!SetProperty(ref _largeEgg, value))
                return;

            RefreshState();
        }
    }

    public bool IsMagic
    {
        get => _isMagic;
        set
        {
            if (!SetProperty(ref _isMagic, value))
                return;

            RefreshState();
        }
    }

    public string PriceText
    {
        get => _priceText;
        set
        {
            if (!SetProperty(ref _priceText, value))
                return;

            RefreshState();
        }
    }

    public string NewModGroupId
    {
        get => _newModGroupId;
        set
        {
            if (!SetProperty(ref _newModGroupId, value))
                return;

            AddModGroupCommand.NotifyCanExecuteChanged();
        }
    }

    public string PriceError
    {
        get => _priceError;
        private set => SetProperty(ref _priceError, value);
    }

    public bool HasValidationErrors => !string.IsNullOrWhiteSpace(PriceError);
    public bool HasWarnings
    {
        get => _hasWarnings;
        private set => SetProperty(ref _hasWarnings, value);
    }

    public string HeaderStatus
    {
        get => _headerStatus;
        private set => SetProperty(ref _headerStatus, value);
    }

    public string PreviewStatus
    {
        get => _previewStatus;
        private set => SetProperty(ref _previewStatus, value);
    }

    public Tuple<Texture2D, Rectangle>? PreviewSprite
    {
        get => _previewSprite;
        private set => SetProperty(ref _previewSprite, value);
    }

    public bool HasPreviewSprite => PreviewSprite is not null;
    public bool MissingPreviewSprite => !HasPreviewSprite;

    public bool HasProgressionSettings => !string.IsNullOrWhiteSpace(_progressionAnimalKey);
    public string ProgressionAnimalKey => _progressionAnimalKey ?? "";
    public bool? ProgressionConfiguredEnabled => _progressionConfiguredEnabled;
    public bool ProgressionEffectiveEnabled => _progressionConfiguredEnabled ?? _progressionDefaultEnabled;
    public string ProgressionDefaultText => _progressionDefaultEnabled ? UiText("ui.label.enabled", "Enabled") : UiText("ui.label.disabled", "Disabled");
    public string ProgressionCurrentText => _progressionConfiguredEnabled is null
        ? UiText("ui.message.default", "Default ({{progressionDefaultText}})", ("progressionDefaultText", ProgressionDefaultText))
        : (_progressionConfiguredEnabled.Value ? UiText("ui.label.force-enabled", "Force enabled") : UiText("ui.label.force-disabled", "Force disabled"));
    public string ProgressionEffectiveText => ProgressionEffectiveEnabled ? UiText("ui.label.enabled", "Enabled") : UiText("ui.label.disabled", "Disabled");
    public bool ProgressionDirty => _progressionConfiguredEnabled != _baseProgressionConfigured;
    public string ProgressionSectionLabel => ProgressionDirty ? UiText("ui.label.progression", "Progression *") : UiText("ui.label.progression.f193d07c", "Progression");
    public string ProgressionSummaryText => !HasProgressionSettings
        ? UiText("ui.label.no-linked-farm-animal-progression-target-was-resolved-for-this-wild-animal", "No linked farm-animal progression target was resolved for this wild animal.")
        : UiText("ui.message.farm-animal-current-effective", "Farm animal: {{progressionAnimalKey}} | Current: {{progressionCurrentText}} | Effective: {{progressionEffectiveText}}", ("progressionAnimalKey", ProgressionAnimalKey), ("progressionCurrentText", ProgressionCurrentText), ("progressionEffectiveText", ProgressionEffectiveText));

    public string WarningSummary
    {
        get => _warningSummary;
        private set => SetProperty(ref _warningSummary, value);
    }

    public string ScalarSummary => UiText("ui.message.enabled-large-egg-magic-price", "Enabled {{enabledText}} | Large Egg {{largeEggText}} | Magic {{magicText}} | Price {{priceText}}", ("enabledText", EnabledText), ("largeEggText", LargeEggText), ("magicText", MagicText), ("priceText", PriceText));
    public string EnabledText => Enabled ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off");
    public string LargeEggText => LargeEgg ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off");
    public string MagicText => IsMagic ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off");
    public string EnabledComparison => UiText("ui.message.base-current", "Base {{state}} | Current {{enabledText}}", ("state", (Draft.BaseEnabled ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))), ("enabledText", EnabledText));
    public string LargeEggComparison => UiText("ui.message.base-current.36084354", "Base {{state}} | Current {{largeEggText}}", ("state", (Draft.BaseLargeEgg ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))), ("largeEggText", LargeEggText));
    public string MagicComparison => UiText("ui.message.base-current.d085a09c", "Base {{state}} | Current {{magicText}}", ("state", (Draft.BaseIsMagic ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))), ("magicText", MagicText));
    public string PriceComparison => UiText("ui.message.base-current.fba5a0a6", "Base {{basePrice}} | Current {{priceText}}", ("basePrice", Draft.BasePrice), ("priceText", PriceText));

    public bool IsDirty => Enabled != Draft.Enabled
        || LargeEgg != Draft.LargeEgg
        || IsMagic != Draft.IsMagic
        || ProgressionDirty
        || PriceText != Draft.Price.ToString()
        || LocationTypes.Any(location => location.IsDirty)
        || ModGroups.Any(group => group.IsDirty)
        || HasNewCustomGroupText;

    public bool HasNewCustomGroupText => !string.IsNullOrWhiteSpace(NewModGroupId);
    public bool ScalarsDirty => Enabled != Draft.Enabled || LargeEgg != Draft.LargeEgg || IsMagic != Draft.IsMagic || PriceText != Draft.Price.ToString();
    public bool LocationTypesDirty => LocationTypes.Any(location => location.IsDirty);
    public bool ModGroupsDirty => ModGroups.Any(group => group.IsDirty) || HasNewCustomGroupText;
    public string ScalarSectionLabel => ScalarsDirty ? UiText("ui.label.scalars", "Scalars *") : UiText("ui.label.scalars.3a9fc84e", "Scalars");
    public string LocationTypesSectionLabel => LocationTypesDirty ? UiText("ui.label.location-types", "Location Types *") : UiText("ui.label.location-types.f9077a4c", "Location Types");
    public string ModGroupsSectionLabel => ModGroupsDirty ? UiText("ui.label.extra-mod-animal-keys", "Extra Mod Animal Keys *") : UiText("ui.label.extra-mod-animal-keys.88b740b2", "Extra Mod Animal Keys");
    public string DirtySummary => IsDirty ? UiText("ui.label.unsaved-changes", "Unsaved changes") : UiText("ui.label.matches-saved-state", "Matches saved state");

    public bool TryBuildDraft(out WildAnimalDraft draft, out string error)
    {
        if (!int.TryParse(PriceText, out var parsedPrice))
        {
            draft = Draft;
            error = UiText("ui.message.price-for-must-be-a-whole-number", "Price for {{key}} must be a whole number.", ("key", Key));
            return false;
        }

        draft = BuildDraft(parsedPrice);
        error = "";
        return true;
    }

    public WildAnimalProgressionOverride? BuildProgressionOverride()
    {
        if (!HasProgressionSettings)
            return null;

        return new WildAnimalProgressionOverride(_progressionAnimalKey!, _progressionConfiguredEnabled);
    }

    private void AddModGroupCore()
    {
        var modId = NewModGroupId.Trim();
        if (modId.Length == 0 || ModGroups.Any(group => string.Equals(group.ModId, modId, StringComparison.OrdinalIgnoreCase)))
            return;

        ModGroups = ModGroups
            .Concat(new[] { new WildAnimalModGroupEditorViewModel(modId, Array.Empty<string>(), Array.Empty<string>(), RefreshState, RemoveModGroup) })
            .ToList();
        NewModGroupId = "";
        RefreshState();
    }

    private bool CanAddModGroup()
    {
        var modId = NewModGroupId.Trim();
        return modId.Length > 0 && ModGroups.All(group => !string.Equals(group.ModId, modId, StringComparison.OrdinalIgnoreCase));
    }

    private void RemoveModGroup(WildAnimalModGroupEditorViewModel group)
    {
        if (!ModGroups.Contains(group))
            return;

        ModGroups = ModGroups.Where(existing => !ReferenceEquals(existing, group)).ToList();
        RefreshState();
    }

    private void RefreshState()
    {
        PriceError = int.TryParse(PriceText, out var parsedPrice) ? "" : UiText("ui.message.price-for-must-be-a-whole-number", "Price for {{key}} must be a whole number.", ("key", Key));
        var draft = BuildDraft(int.TryParse(PriceText, out var validPrice) ? validPrice : Draft.Price);
        var visual = _service.DescribeDraft(draft);
        PreviewStatus = visual.Preview.StatusText;
        PreviewSprite = _service.TryLoadPreviewSprite(visual.Preview);
        WarningSummary = visual.WarningMessages.Count == 0 ? UiText("ui.label.no-warnings", "No warnings.") : string.Join(Environment.NewLine, visual.WarningMessages);
        HasWarnings = visual.HasWarnings || HasValidationErrors;
        HeaderStatus = HasValidationErrors
            ? PriceError
            : IsDirty
                ? UiText("ui.label.unsaved-changes", "Unsaved changes")
                : UiText("ui.label.all-changes-saved", "All changes saved");

        foreach (var group in ModGroups)
            group.RefreshVisualState(visual.ModGroups.FirstOrDefault(item => string.Equals(item.ModId, group.ModId, StringComparison.OrdinalIgnoreCase)));

        foreach (var location in LocationTypes)
            location.Refresh();

        OnPropertyChanged(nameof(HasValidationErrors));
        OnPropertyChanged(nameof(ScalarSummary));
        OnPropertyChanged(nameof(EnabledText));
        OnPropertyChanged(nameof(LargeEggText));
        OnPropertyChanged(nameof(MagicText));
        OnPropertyChanged(nameof(EnabledComparison));
        OnPropertyChanged(nameof(LargeEggComparison));
        OnPropertyChanged(nameof(MagicComparison));
        OnPropertyChanged(nameof(PriceComparison));
        OnPropertyChanged(nameof(HasProgressionSettings));
        OnPropertyChanged(nameof(ProgressionAnimalKey));
        OnPropertyChanged(nameof(ProgressionConfiguredEnabled));
        OnPropertyChanged(nameof(ProgressionDefaultText));
        OnPropertyChanged(nameof(ProgressionCurrentText));
        OnPropertyChanged(nameof(ProgressionEffectiveText));
        OnPropertyChanged(nameof(ProgressionDirty));
        OnPropertyChanged(nameof(ProgressionSectionLabel));
        OnPropertyChanged(nameof(ProgressionSummaryText));
        OnPropertyChanged(nameof(HasPreviewSprite));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(ScalarsDirty));
        OnPropertyChanged(nameof(LocationTypesDirty));
        OnPropertyChanged(nameof(ModGroupsDirty));
        OnPropertyChanged(nameof(ScalarSectionLabel));
        OnPropertyChanged(nameof(LocationTypesSectionLabel));
        OnPropertyChanged(nameof(ModGroupsSectionLabel));
        OnPropertyChanged(nameof(DirtySummary));

        AddModGroupCommand.NotifyCanExecuteChanged();
        ResetEnabledCommand.NotifyCanExecuteChanged();
        ResetLargeEggCommand.NotifyCanExecuteChanged();
        ResetIsMagicCommand.NotifyCanExecuteChanged();
        ResetPriceCommand.NotifyCanExecuteChanged();
        UseDefaultProgressionCommand.NotifyCanExecuteChanged();
        ForceProgressionEnabledCommand.NotifyCanExecuteChanged();
        ForceProgressionDisabledCommand.NotifyCanExecuteChanged();
    }

    private WildAnimalDraft BuildDraft(int parsedPrice)
    {
        return new WildAnimalDraft(
            Draft.Key,
            Draft.BaseEnabled,
            Enabled,
            Draft.BaseLargeEgg,
            LargeEgg,
            Draft.BasePrice,
            parsedPrice,
            Draft.BaseIsMagic,
            IsMagic,
            LocationTypes.Select(location => new WildAnimalDraftLocationType(location.Key, location.BaseAllowed, location.Allowed)).ToList(),
            ModGroups
                .Where(group => !string.IsNullOrWhiteSpace(group.ModId))
                .Select(group => new WildAnimalDraftModGroup(
                    group.ModId,
                    group.BaseKeys.ToList(),
                    WildAnimalsEditorHelpers.ParseCsvKeyList(group.KeysText).ToList()))
                .ToList());
    }

    private void UseDefaultProgressionCore()
    {
        if (!HasProgressionSettings)
            return;

        _progressionConfiguredEnabled = null;
        RefreshState();
    }

    private void ForceProgressionEnabledCore()
    {
        if (!HasProgressionSettings)
            return;

        _progressionConfiguredEnabled = true;
        RefreshState();
    }

    private void ForceProgressionDisabledCore()
    {
        if (!HasProgressionSettings)
            return;

        _progressionConfiguredEnabled = false;
        RefreshState();
    }
}

public sealed record WildAnimalProgressionOverride(
    string FarmAnimalKey,
    bool? ConfiguredEnabled);

public sealed class WildAnimalLocationTypeEditorViewModel : ObservableObject
{
    internal void RefreshEditorLocale()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(ComparisonText));
    }

    private readonly Action _notifyChanged;
    private bool _allowed;

    public WildAnimalLocationTypeEditorViewModel(string key, bool baseAllowed, bool allowed, Action notifyChanged)
    {
        Key = key;
        BaseAllowed = baseAllowed;
        _allowed = allowed;
        _notifyChanged = notifyChanged;
    }

    public string Key { get; }
    public bool BaseAllowed { get; }
    public string Label => UiText("ui.message.base-effective", "{{key}} | Base {{state}} | Effective {{state2}}", ("key", Key), ("state", (BaseAllowed ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))), ("state2", (Allowed ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))));
    public string ComparisonText => UiText("ui.message.base-current.a5da34e8", "Base: {{state}}\nCurrent: {{state2}}", ("state", (BaseAllowed ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))), ("state2", (Allowed ? UiText("ui.label.on", "On") : UiText("ui.label.off", "Off"))));
    public bool IsDirty => Allowed != BaseAllowed;

    public bool Allowed
    {
        get => _allowed;
        set
        {
            if (!SetProperty(ref _allowed, value))
                return;

            Refresh();
            _notifyChanged();
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(ComparisonText));
        OnPropertyChanged(nameof(IsDirty));
    }
}

public sealed class WildAnimalModGroupEditorViewModel : ObservableObject
{
    internal void RefreshEditorLocale()
    {
        OnPropertyChanged(nameof(BaseKeysText));
        OnPropertyChanged(nameof(BaseSummary));
        OnPropertyChanged(nameof(EffectiveSummary));
        OnPropertyChanged(nameof(EffectiveLabel));
        OnPropertyChanged(nameof(WarningText));
    }

    private readonly Action _notifyChanged;
    private readonly Action<WildAnimalModGroupEditorViewModel> _removeGroup;
    private string _keysText;
    private string _warningText = UiText("ui.label.no-warnings", "No warnings.");

    public WildAnimalModGroupEditorViewModel(
        string modId,
        IReadOnlyList<string> baseKeys,
        IReadOnlyList<string> keys,
        Action notifyChanged,
        Action<WildAnimalModGroupEditorViewModel> removeGroup)
    {
        ModId = modId;
        BaseKeys = baseKeys.ToList();
        _keysText = string.Join(", ", keys);
        _notifyChanged = notifyChanged;
        _removeGroup = removeGroup;
        ResetCommand = new RelayCommand(Reset, () => IsDirty);
        ClearCommand = new RelayCommand(Clear, () => !string.IsNullOrWhiteSpace(KeysText));
        RemoveCommand = new RelayCommand(() => _removeGroup(this));
    }

    public string ModId { get; }
    public IReadOnlyList<string> BaseKeys { get; }
    public string BaseKeysText => BaseKeys.Count == 0 ? UiText("ui.label.none", "(none)") : string.Join(", ", BaseKeys);
    public string BaseSummary => UiText("ui.message.base", "Base: {{baseKeysText}}", ("baseKeysText", BaseKeysText));
    public bool IsDirty => !WildAnimalsEditorHelpers.SequenceEqualIgnoreCase(BaseKeys, WildAnimalsEditorHelpers.ParseCsvKeyList(KeysText));
    public string EffectiveSummary => string.IsNullOrWhiteSpace(KeysText) ? UiText("ui.label.none", "(none)") : string.Join(", ", WildAnimalsEditorHelpers.ParseCsvKeyList(KeysText));
    public string EffectiveLabel => UiText("ui.message.effective", "Effective: {{effectiveSummary}}", ("effectiveSummary", EffectiveSummary));
    public string WarningText
    {
        get => _warningText;
        private set => SetProperty(ref _warningText, value);
    }

    public RelayCommand ResetCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand RemoveCommand { get; }

    public void ResetToBase() => ResetCommand.Execute(null);
    public void ClearOverride() => ClearCommand.Execute(null);
    public void RemoveGroup() => RemoveCommand.Execute(null);

    public string KeysText
    {
        get => _keysText;
        set
        {
            if (!SetProperty(ref _keysText, value))
                return;

            RefreshDerivedState();
            _notifyChanged();
        }
    }

    public void RefreshVisualState(WildAnimalDraftModGroupVisualState? state)
    {
        WarningText = state is null || state.UnknownKeys.Count == 0
            ? UiText("ui.label.no-warnings", "No warnings.")
            : UiText("ui.message.unknown-farm-animal-keys.db6720f6", "Unknown farm animal keys: {{value}}", ("value", string.Join(", ", state.UnknownKeys)));
    }

    private void Reset()
    {
        KeysText = string.Join(", ", BaseKeys);
    }

    private void Clear()
    {
        KeysText = "";
    }

    private void RefreshDerivedState()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(BaseSummary));
        OnPropertyChanged(nameof(EffectiveSummary));
        OnPropertyChanged(nameof(EffectiveLabel));
        ResetCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }
}
