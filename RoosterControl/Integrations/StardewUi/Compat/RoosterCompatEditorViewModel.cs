using static RoosterControl.Integrations.StardewUi.EditorStrings;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Helpers.Content;
using RoosterControl.Application.Compat;
using RoosterControl.Enums;
using StardewValley.GameData.FarmAnimals;

namespace RoosterControl.Integrations.StardewUi.Compat;

/// <summary>
/// View model for the StardewUI compat editor.
/// </summary>
internal sealed class RoosterCompatEditorViewModel : INotifyPropertyChanged
{
    internal void RefreshEditorLocale()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(ReadOnlyReason));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(SelectedEggGroupName));
        OnPropertyChanged(nameof(SelectedProviderName));
        foreach (var group in EggGroups) group.RefreshEditorLocale();
    }

    private readonly RoosterCompatEditorService _service;
    private readonly CompatSelectionState _state;
    private readonly Func<IDictionary<string, FarmAnimalData>> _getAnimalData;
    private readonly Func<CompatSelectionState, bool> _saveChanges;
    private readonly bool _canCommit;
    private readonly Func<string, Tuple<Texture2D, Rectangle>?> _loadProviderPreview;
    private RoosterCompatEditorDraft _draft;
    private RoosterCompatEditorSnapshot? _snapshot;
    private CompatSelectionState _baseline;

    public event PropertyChangedEventHandler? PropertyChanged;

    public RoosterCompatEditorViewModel(
        RoosterCompatEditorService service,
        CompatSelectionState state,
        Func<IDictionary<string, FarmAnimalData>> getAnimalData,
        Func<string, Tuple<Texture2D, Rectangle>?> loadProviderPreview,
        Func<CompatSelectionState, bool> saveChanges, bool canCommit)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _getAnimalData = getAnimalData ?? throw new ArgumentNullException(nameof(getAnimalData));
        _loadProviderPreview = loadProviderPreview ?? throw new ArgumentNullException(nameof(loadProviderPreview));
        _canCommit = canCommit;
        _saveChanges = saveChanges ?? throw new ArgumentNullException(nameof(saveChanges));
        _draft = new RoosterCompatEditorDraft();
        _baseline = ProviderSelectionPolicy.Copy(_state);

        RefreshSnapshot();
    }

    public string Title => UiText("ui.label.compat-editor", "Compat Editor");

    public string SummaryText => _snapshot is not null
        ? _service.BuildSummaryText(_state, _getAnimalData())
        : UiText("ui.label.loading", "Loading...");

    public string ValidationText { get; private set; } = string.Empty;

    public bool HasValidation => !string.IsNullOrWhiteSpace(ValidationText);

    public IReadOnlyList<RoosterCompatEggGroupViewModel> EggGroups { get; private set; } = Array.Empty<RoosterCompatEggGroupViewModel>();

    public RoosterCompatEggGroupViewModel? SelectedEggGroup { get; private set; }
    public bool HasSelectedEggGroup => SelectedEggGroup is not null;
    public string SelectedEggGroupName => SelectedEggGroup?.ButtonText ?? UiText("ui.label.none", "(none)");

    public IReadOnlyList<RoosterCompatProviderViewModel> ProviderOptions { get; private set; } = Array.Empty<RoosterCompatProviderViewModel>();

    public RoosterCompatProviderViewModel? SelectedProvider { get; private set; }
    public string SelectedProviderName => SelectedProvider?.DisplayName
        ?? ((_draft.ProviderChoice ?? ProviderSelectionPolicy.Current(_state.EnabledRoosterSources,
            ProviderOptions.Select(p => p.ProviderId))) == ProviderSelectionPolicy.All
            ? UiText("ui.label.all-providers", "All providers") : UiText("ui.label.current-provider-selection-custom-or-unavailable", "Current provider selection (custom or unavailable)"));

    public bool CanSave => HasChanges && _canCommit;
    public bool IsReadOnly => !_canCommit;
    public string ReadOnlyReason => UiText("ui.label.host-only-compat", "Only the host can save compatibility changes.");

    public bool CanDiscard => HasChanges;

    public bool HasChanges { get; private set; }

    public void RefreshSnapshot()
    {
        _baseline = ProviderSelectionPolicy.Copy(_state);
        var animalData = _getAnimalData();
        _snapshot = _service.LoadSnapshot(_state, animalData);

        // Build egg groups
        var eggGroupVMs = new List<RoosterCompatEggGroupViewModel>();
        foreach (var group in _snapshot.EggGroups)
        {
            var vm = new RoosterCompatEggGroupViewModel(group, SelectEggGroup, SetEggSource);
            eggGroupVMs.Add(vm);
        }
        EggGroups = eggGroupVMs;

        // Build provider options
        var providerVMs = new List<RoosterCompatProviderViewModel>();
        foreach (var provider in _snapshot.ProviderRecords)
        {
            var vm = new RoosterCompatProviderViewModel(provider, SelectProvider, _loadProviderPreview);
            providerVMs.Add(vm);
        }
        ProviderOptions = providerVMs;
        _draft.OfferedProviderIds = ProviderSelectionPolicy.Catalog(providerVMs.Select(p => p.ProviderId));

        // Determine selected state
        UpdateSelectedState();
        ValidationText = BuildValidationText(animalData);

        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(ValidationText));
        OnPropertyChanged(nameof(HasValidation));
        OnPropertyChanged(nameof(EggGroups));
        OnPropertyChanged(nameof(ProviderOptions));
    }

    internal void RefreshProviderPreviews()
    {
        foreach (var provider in ProviderOptions) provider.RefreshProviderPreview();
    }

    private void UpdateSelectedState()
    {
        // Find first egg group with selections
        SelectedEggGroup = EggGroups.FirstOrDefault(g => g.Kinds.Any(k => k.IsSelected));

        // Find selected provider
        var enabledProviders = _state.EnabledRoosterSources ?? new List<string>();
        if (ProviderSelectionPolicy.Current(enabledProviders, ProviderOptions.Select(p => p.ProviderId)) != ProviderSelectionPolicy.All && enabledProviders.Count == 1)
        {
            SelectedProvider = ProviderOptions.FirstOrDefault(p => 
                p.ProviderId.Equals(enabledProviders[0], StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            SelectedProvider = null;
        }

        OnPropertyChanged(nameof(SelectedEggGroup));
        OnPropertyChanged(nameof(HasSelectedEggGroup));
        OnPropertyChanged(nameof(SelectedProvider));
        OnPropertyChanged(nameof(SelectedEggGroupName));
        OnPropertyChanged(nameof(SelectedProviderName));
    }

    public void SelectEggGroup(RoosterCompatEggGroupViewModel group)
    {
        SelectedEggGroup = group;
        OnPropertyChanged(nameof(SelectedEggGroup));
        OnPropertyChanged(nameof(HasSelectedEggGroup));
        OnPropertyChanged(nameof(SelectedEggGroupName));
    }

    public void SelectProvider(RoosterCompatProviderViewModel provider)
    {
        SelectedProvider = provider;
        _draft.ProviderChoice = ProviderSelectionPolicy.Single(provider.ProviderId);
        HasChanges = true;
        OnPropertyChanged(nameof(SelectedProvider));
        OnPropertyChanged(nameof(SelectedProviderName));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
    }

    public void SetEggSource(EggKind kind, string? sourceId)
    {
        if (string.IsNullOrWhiteSpace(sourceId))
            return;

        _draft.EggSelections ??= new Dictionary<EggKind, string>();
        if (_baseline.SelectedEggSources.TryGetValue(kind, out var original)
            && string.Equals(original, sourceId, StringComparison.OrdinalIgnoreCase))
            _draft.EggSelections.Remove(kind);
        else
            _draft.EggSelections[kind] = sourceId;
        HasChanges = true;
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
    }

    public void SetUseAllProviders(bool useAll)
    {
        if (!useAll)
            return;
        _draft.ProviderChoice = ProviderSelectionPolicy.All;
        SelectedProvider = null;
        OnPropertyChanged(nameof(SelectedProvider));
        OnPropertyChanged(nameof(SelectedProviderName));
        HasChanges = true;
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
    }

    public void UseAllProviders()
    {
        SetUseAllProviders(true);
    }

    public void Save()
    {
        if (!HasChanges)
            return;
        if (!_canCommit)
        {
            ValidationText = ReadOnlyReason;
            OnPropertyChanged(nameof(ValidationText));
            OnPropertyChanged(nameof(HasValidation));
            return;
        }

        if (!ProviderSelectionPolicy.SameState(_state, _baseline))
        {
            ValidationText = UiText("ui.label.compatibility-state-changed-discard-and-reopen-the-editor", "Compatibility state changed. Discard and reopen the editor.");
            OnPropertyChanged(nameof(ValidationText));
            OnPropertyChanged(nameof(HasValidation));
            return;
        }
        if (!_service.TryPrepareDraft(_state, _draft, out var candidate, out var error))
        {
            ValidationText = error ?? UiText("ui.label.invalid-compatibility-selection", "Invalid compatibility selection.");
            OnPropertyChanged(nameof(ValidationText));
            OnPropertyChanged(nameof(HasValidation));
            return;
        }
        if (!ProviderSelectionPolicy.SameState(_state, candidate) && !_saveChanges(candidate))
        {
            ValidationText = UiText("ui.label.compatibility-selection-could-not-be-saved", "Compatibility selection could not be saved.");
            OnPropertyChanged(nameof(ValidationText));
            OnPropertyChanged(nameof(HasValidation));
            return;
        }
        _draft = new RoosterCompatEditorDraft();
        HasChanges = false;

        RefreshSnapshot();
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
    }

    public void Discard()
    {
        _draft = new RoosterCompatEditorDraft();
        HasChanges = false;

        RefreshSnapshot();
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
    }

    public void Reload()
    {
        Discard();
    }

    public void ResetSelection()
    {
        _draft.EggSelections = new Dictionary<EggKind, string>();
        _draft.ProviderChoice = ProviderSelectionPolicy.All;

        foreach (var group in EggGroups)
        {
            foreach (var kind in group.Kinds)
            {
                kind.ResetToDefault();
                if (kind.SelectedSourceId is not null)
                    _draft.EggSelections[kind.Kind] = kind.SelectedSourceId;
            }
        }

        SelectedProvider = null;
        HasChanges = true;
        OnPropertyChanged(nameof(SelectedProvider));
        OnPropertyChanged(nameof(SelectedProviderName));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
    }

    private string BuildValidationText(IDictionary<string, FarmAnimalData> animalData)
    {
        if (_snapshot is null)
            return string.Empty;

        var lines = new List<string>();
        foreach (var group in _snapshot.EggGroups)
        {
            foreach (var kind in group.Kinds)
            {
                if (!string.IsNullOrWhiteSpace(kind.ValidationNote))
                    lines.Add(kind.ValidationNote);
            }
        }

        lines.Add(_service.BuildRoosterProvidersValidationNote(_state, animalData));
        return string.Join("\n", lines);
    }

    private void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

internal sealed class RoosterCompatEggGroupViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    internal void RefreshEditorLocale()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ButtonText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MetaText)));
        foreach (var kind in Kinds) kind.RefreshEditorLocale();
    }
    private readonly Action<RoosterCompatEggGroupViewModel> _onSelect;

    public RoosterCompatEggGroupViewModel(RoosterCompatEggGroupRecord record, Action<RoosterCompatEggGroupViewModel> onSelect,
        Action<EggKind, string?> onSourceChanged)
    {
        _onSelect = onSelect;
        Category = record.Category;
        Section = record.Section;

        var kindVMs = new List<RoosterCompatEggKindViewModel>();
        foreach (var kind in record.Kinds)
        {
            kindVMs.Add(new RoosterCompatEggKindViewModel(kind, onSourceChanged));
        }
        Kinds = kindVMs;
    }

    public string Category { get; }
    public string Section { get; }
    public string ButtonText => Category switch
    {
        "Standard Eggs" => UiText("ui.label.standard-eggs", "Standard Eggs"),
        "Large Eggs" => UiText("ui.label.large-eggs", "Large Eggs"),
        "Special Eggs" => UiText("ui.label.special-eggs", "Special Eggs"),
        _ => Category
    };
    public string MetaText => UiText("ui.message.kinds", "{{kindsCount}} kinds", ("kindsCount", Kinds.Count));

    public IReadOnlyList<RoosterCompatEggKindViewModel> Kinds { get; }

    public bool IsSelected => Kinds.Any(k => k.IsSelected);

    public void SelectEggGroup() => _onSelect(this);
}

internal sealed class RoosterCompatEggKindViewModel : INotifyPropertyChanged
{
    private string? _selectedSourceId;
    private readonly string? _defaultSourceId;
    private readonly Action<EggKind, string?> _onSourceChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    public RoosterCompatEggKindViewModel(RoosterCompatEggKindRecord record, Action<EggKind, string?> onSourceChanged)
    {
        _onSourceChanged = onSourceChanged;
        Kind = record.Kind;
        AvailableSources = record.AvailableSources?.ToList() ?? new List<string>();
        _selectedSourceId = record.SelectedSourceId;
        _defaultSourceId = AvailableSources.FirstOrDefault();
        ValidationNote = record.ValidationNote ?? string.Empty;
    }

    public EggKind Kind { get; }
    public string DisplayName => UiEggKind(Kind.ToString());
    internal void RefreshEditorLocale()
        => OnPropertyChanged(nameof(DisplayName));
    public IReadOnlyList<string> AvailableSources { get; }
    public string ValidationNote { get; }

    public string? SelectedSourceId
    {
        get => _selectedSourceId;
        set
        {
            if (_selectedSourceId == value)
                return;
            _selectedSourceId = value;
            _onSourceChanged(Kind, value);
            OnPropertyChanged(nameof(SelectedSourceId));
            OnPropertyChanged(nameof(IsSelected));
        }
    }

    public bool IsSelected => !string.IsNullOrWhiteSpace(_selectedSourceId);

    public void ResetToDefault()
    {
        SelectedSourceId = _defaultSourceId;
    }

    private void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

internal sealed class RoosterCompatProviderViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private readonly Func<string, Tuple<Texture2D, Rectangle>?> _loadPreview;
    private Tuple<Texture2D, Rectangle>? _preview;
    private readonly Action<RoosterCompatProviderViewModel> _onSelect;

    public RoosterCompatProviderViewModel(RoosterCompatProviderRecord record, Action<RoosterCompatProviderViewModel> onSelect,
        Func<string, Tuple<Texture2D, Rectangle>?> loadPreview)
    {
        _onSelect = onSelect;
        ProviderId = record.ProviderId;
        DisplayName = record.DisplayName;
        IsEnabled = record.IsEnabled;
        _loadPreview = loadPreview;
        RefreshProviderPreview();
    }

    public Tuple<Texture2D, Rectangle>? PreviewSprite => _preview is { } p
        ? BorrowedSpritePreview.Create(p.Item1, p.Item2) : null;
    public bool HasPreviewSprite => PreviewSprite is not null;

    internal void RefreshProviderPreview()
    {
        _preview = _loadPreview(ProviderId);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PreviewSprite)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasPreviewSprite)));
    }

    public string ProviderId { get; }
    public string DisplayName { get; }
    public bool IsEnabled { get; }

    public string ButtonText => DisplayName;
    public string DescriptionText => IsEnabled ? UiText("ui.label.enabled", "Enabled") : UiText("ui.label.disabled", "Disabled");

    public void SelectProvider() => _onSelect(this);
}
