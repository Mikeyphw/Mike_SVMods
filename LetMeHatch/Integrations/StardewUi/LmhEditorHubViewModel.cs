using static LetMeHatch.Integrations.StardewUi.EditorStrings;
using System;
using Mikew.NestCore.Helpers.UI;
using System.ComponentModel;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using LetMeHatch.Integrations.StardewUi.Advanced;
using LetMeHatch.Integrations.StardewUi.Breeding;
using LetMeHatch.Integrations.StardewUi.Colors;

namespace LetMeHatch.Integrations.StardewUi;

public sealed class LmhEditorHubViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly LmhEditorHubTab _initialTab;
    private LmhEditorHubTab _selectedTab;
    private bool _disposed;
    private IGameLoopEvents? _previewEvents;
    private UiDispatchSession? _previewSession;
    private Func<long>? _previewRevision;
    private long _observedRevision;

    public event PropertyChangedEventHandler? PropertyChanged;

    public LmhEditorHubViewModel(
        LmhBreedingEditorViewModel breeding,
        LmhColorsEditorViewModel colors,
        LmhItemMappingsEditorViewModel mappings,
        LmhSettingsEditorViewModel settings,
        LmhDebugEditorViewModel debug,
        LmhEditorHubTab initialTab)
    {
        Breeding = breeding ?? throw new ArgumentNullException(nameof(breeding));
        Colors = colors ?? throw new ArgumentNullException(nameof(colors));
        Mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        Debug = debug ?? throw new ArgumentNullException(nameof(debug));
        _initialTab = initialTab;
        _selectedTab = initialTab;
        Breeding.PropertyChanged += OnChildPropertyChanged;
        Colors.PropertyChanged += OnChildPropertyChanged;
        Mappings.PropertyChanged += OnChildPropertyChanged;
        Settings.PropertyChanged += OnChildPropertyChanged;
        Debug.PropertyChanged += OnChildPropertyChanged;
    }

    public string Title => UiText("ui.label.letmehatch-editor", "LetMeHatch Editor");

    public LmhBreedingEditorViewModel Breeding { get; }

    public LmhColorsEditorViewModel Colors { get; }

    public LmhItemMappingsEditorViewModel Mappings { get; }

    public LmhSettingsEditorViewModel Settings { get; }

    public LmhDebugEditorViewModel Debug { get; }

    public bool IsBreedingTab => _selectedTab == LmhEditorHubTab.Breeding;

    public bool IsColorsTab => _selectedTab == LmhEditorHubTab.Colors;

    public bool IsMappingsTab => _selectedTab == LmhEditorHubTab.Mappings;

    public bool IsSettingsTab => _selectedTab == LmhEditorHubTab.Settings;

    public bool IsDebugTab => _selectedTab == LmhEditorHubTab.Debug;

    public string BreedingTabText => FormatTabText(UiText("ui.label.breeding", "Breeding"), IsBreedingTab, Breeding.CanDiscard);

    public string ColorsTabText => FormatTabText(UiText("ui.label.colors", "Colors"), IsColorsTab, Colors.CanDiscard);

    public string MappingsTabText => FormatTabText(UiText("ui.label.mappings", "Mappings"), IsMappingsTab, Mappings.CanDiscard);

    public string SettingsTabText => FormatTabText(UiText("ui.label.settings", "Settings"), IsSettingsTab, Settings.CanDiscard);

    public string DebugTabText => FormatTabText(UiText("ui.label.debug", "Debug"), IsDebugTab, Debug.CanDiscard);

    public void ShowBreedingTab() => SetTab(LmhEditorHubTab.Breeding);

    public void ShowColorsTab() => SetTab(LmhEditorHubTab.Colors);

    public void ShowMappingsTab() => SetTab(LmhEditorHubTab.Mappings);

    public void ShowSettingsTab() => SetTab(LmhEditorHubTab.Settings);

    public void ShowDebugTab() => SetTab(LmhEditorHubTab.Debug);

    public bool HasPendingChanges => Breeding.CanDiscard || Colors.CanDiscard || Mappings.CanDiscard || Settings.CanDiscard || Debug.CanDiscard;

    public bool CanCloseMenu() => !HasPendingChanges;

    internal LmhEditorHubViewModel AttachPreviewRefresh(IGameLoopEvents events, UiDispatchSession session, Func<long>? revision = null, Func<string>? locale = null)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(LmhEditorHubViewModel));
        if (_previewEvents is not null)
            return this;
        _previewSession = session;
        _previewEvents = events;
        _previewRevision = revision;
        _observedRevision = revision?.Invoke() ?? 0;
        _locale = locale;
        _observedLocale = locale?.Invoke();
        try { events.UpdateTicking += OnPreviewTick; }
        catch { Dispose(); throw; }
        return this;
    }

    private Func<string>? _locale;
    private string? _observedLocale;

    private void OnPreviewTick(object? sender, UpdateTickingEventArgs e)
    {
        if (_disposed || _previewSession?.IsOwner != true) return;
        var locale = _locale?.Invoke();
        if (!string.Equals(locale, _observedLocale, StringComparison.OrdinalIgnoreCase))
        {
            _observedLocale = locale;
            Colors.RefreshLocaleLabels();
            Mappings.RefreshLocaleLabels();
            Breeding.RefreshEditorLocale();
            Colors.RefreshEditorLocale();
            Mappings.RefreshEditorLocale();
            Settings.RefreshEditorLocale();
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(BreedingTabText));
            OnPropertyChanged(nameof(ColorsTabText));
            OnPropertyChanged(nameof(MappingsTabText));
            OnPropertyChanged(nameof(SettingsTabText));
            OnPropertyChanged(nameof(DebugTabText));
        }
        var current = _previewRevision?.Invoke() ?? 0;
        if (current != _observedRevision)
        {
            _observedRevision = current;
            Colors.RefreshStalePreviews();
            Breeding.RefreshStalePreviews();
            Mappings.RefreshStalePreviews();
        }
        if (IsColorsTab) Colors.RefreshInvalidBorrowedSprites();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_previewEvents is { } events)
        {
            _previewEvents = null;
            events.UpdateTicking -= OnPreviewTick;
        }
        _previewSession = null;
        Breeding.PropertyChanged -= OnChildPropertyChanged;
        Colors.PropertyChanged -= OnChildPropertyChanged;
        Mappings.PropertyChanged -= OnChildPropertyChanged;
        Settings.PropertyChanged -= OnChildPropertyChanged;
        Debug.PropertyChanged -= OnChildPropertyChanged;
        Colors.Dispose();
        PropertyChanged = null;
    }

    private void SetTab(LmhEditorHubTab tab)
    {
        if (_selectedTab == tab)
            return;

        _selectedTab = tab;
        OnPropertyChanged(nameof(IsBreedingTab));
        OnPropertyChanged(nameof(IsColorsTab));
        OnPropertyChanged(nameof(IsMappingsTab));
        OnPropertyChanged(nameof(IsSettingsTab));
        OnPropertyChanged(nameof(IsDebugTab));
        OnPropertyChanged(nameof(BreedingTabText));
        OnPropertyChanged(nameof(ColorsTabText));
        OnPropertyChanged(nameof(MappingsTabText));
        OnPropertyChanged(nameof(SettingsTabText));
        OnPropertyChanged(nameof(DebugTabText));
    }

    private void OnChildPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != "CanDiscard" && e.PropertyName != "CanSave")
            return;

        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(BreedingTabText));
        OnPropertyChanged(nameof(ColorsTabText));
        OnPropertyChanged(nameof(MappingsTabText));
        OnPropertyChanged(nameof(SettingsTabText));
        OnPropertyChanged(nameof(DebugTabText));
    }

    private static string FormatTabText(string label, bool isSelected, bool hasChanges)
    {
        var text = hasChanges ? $"{label} *" : label;
        return isSelected ? $"[{text}]" : text;
    }

    private void OnPropertyChanged(string propertyName)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public enum LmhEditorHubTab
{
    Breeding,
    Colors,
    Mappings,
    Settings,
    Debug,
}
