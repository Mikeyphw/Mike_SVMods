using static LetMeHatch.Integrations.StardewUi.EditorStrings;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using LetMeHatch.Core.Cloning;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace LetMeHatch.Integrations.StardewUi.Colors;

public sealed class LmhColorsEditorViewModel : INotifyPropertyChanged, IDisposable
{
    internal void RefreshEditorLocale()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(SourceEggsTabText));
        OnPropertyChanged(nameof(ClonedEggsTabText));
        OnPropertyChanged(nameof(PreviewLabel));
        OnPropertyChanged(nameof(PreviewStatusText));
        OnPropertyChanged(nameof(SelectedEggSummaryText));
        OnPropertyChanged(nameof(SelectedPaletteGroupSummaryText));
        OnPropertyChanged(nameof(SelectedColorPreviewText));
        OnPropertyChanged(nameof(EnabledPaletteGroupsText));
    }

    private readonly LmhColorsEditorService _service;
    private readonly Func<LmhColorsEditorCatalog> _loadCatalog;
    private readonly Action<LmhColorsEditorDraft> _saveDraft;
    private readonly Func<string, Tuple<Texture2D, Rectangle>?>? _loadPreviewSprite;
    private readonly Func<string, Tuple<Texture2D, Rectangle>?>? _loadTilePreviewSprite;
    private readonly Func<string, Color, Texture2D?, (Tuple<Texture2D, Rectangle>? Sprite, Texture2D? Buffer, string Status)>? _loadDraftClonePreview;
    private Texture2D? _ownedPreviewBuffer;
    private string _renderStatus = UiText("ui.label.source-preview-untinted", "Source preview (untinted)");
    private bool _disposed;
    private Texture2D? _observedSwatchTexture;

    private LmhColorsEditorCatalog _catalog = new(Array.Empty<LmhColorPaletteGroupRecord>(), Array.Empty<LmhColorOverrideRecord>(), Array.Empty<LmhColorOverrideRecord>());
    private LmhColorsEditorDraft _draft = new(
        new Dictionary<string, Dictionary<string, bool>>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase));
    private string? _selectedPaletteGroupKey;
    private string? _selectedSourceEggId;
    private string? _selectedClonedEggId;
    private string _selectedOverrideColorText = string.Empty;
    private Color _selectedOverrideColor = Color.Transparent;
    private Tuple<Texture2D, Rectangle>? _previewSprite;
    private bool _isBrowsing = true;
    private bool _isSourceEggMode = true;
    private IReadOnlyList<LmhColorOverrideItemViewModel> _overrideRows = Array.Empty<LmhColorOverrideItemViewModel>();

    public event PropertyChangedEventHandler? PropertyChanged;

    public LmhColorsEditorViewModel(
        LmhColorsEditorService service,
        Func<LmhColorsEditorCatalog> loadCatalog,
        Action<LmhColorsEditorDraft> saveDraft,
        Func<string, Tuple<Texture2D, Rectangle>?>? loadPreviewSprite = null,
        Func<string, Tuple<Texture2D, Rectangle>?>? loadTilePreviewSprite = null,
        Func<string, Color, Texture2D?, (Tuple<Texture2D, Rectangle>? Sprite, Texture2D? Buffer, string Status)>? loadDraftClonePreview = null)
    {
        _service = service;
        _loadCatalog = loadCatalog;
        _saveDraft = saveDraft;
        _loadPreviewSprite = loadPreviewSprite;
        _loadTilePreviewSprite = loadTilePreviewSprite;
        _loadDraftClonePreview = loadDraftClonePreview;
        Reload();
    }

    public string Title => UiText("ui.label.colors-editor", "Colors Editor");
    public string SourceEggsTabText => UiText("ui.label.source-eggs", "Source Eggs");
    public string ClonedEggsTabText => UiText("ui.label.cloned-eggs", "Cloned Eggs");
    public bool IsSourceEggMode => _isSourceEggMode;
    public bool IsClonedEggMode => !_isSourceEggMode;
    public string SelectedPaletteGroup => SelectedPaletteGroupRecord?.DisplayName ?? string.Empty;
    public string SelectedEggId => SelectedOverrideRecord?.EggId ?? string.Empty;
    public bool IsBrowsing => _isBrowsing;
    public bool IsShowingDetail => !_isBrowsing && SelectedOverrideRecord is not null;
    public string PreviewLabel => SelectedOverrideRecord?.Label ?? UiText("ui.label.select-an-egg", "Select an egg");
    public string PreviewStatusText
    {
        get
        {
            if (HasValidationErrors)
                return UiText("ui.label.enter-a-valid-six-digit-hex-color-or-clear-the-override", "Enter a valid six-digit hex color or clear the override.");
            if (SelectedOverrideRecord is null)
                return UiText("ui.message.eggs", "Eggs: {{overrideRowsCount}}", ("overrideRowsCount", OverrideRows.Count));

            if (IsSourceEggMode)
            {
                var selectedGroups = GetPaletteMap(SelectedOverrideRecord.EggId)
                    .Where(x => x.Value)
                    .Select(x => x.Key)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
                var groupsText = string.Join(", ", selectedGroups);
                return UiText("ui.message.automatic-palette-groups", "Automatic palette groups: {{groupsText}}", ("groupsText", groupsText));
            }

            var colorText = _selectedOverrideColor == Color.Transparent ? UiText("ui.label.none", "none") : LmhColorsEditorService.FormatColor(_selectedOverrideColor);
            return UiText("ui.message.manual-override-color", "Manual override color: {{colorText}}", ("colorText", colorText));
        }
    }

    public string SelectedEggSummaryText
        => SelectedOverrideRecord is null
            ? (IsSourceEggMode
                ? UiText("ui.label.select-a-source-egg-to-edit-the-palette-groups-used-for-automatic-clone-coloring", "Select a source egg to edit the palette groups used for automatic clone coloring.")
                : UiText("ui.label.select-a-cloned-egg-to-edit-its-explicit-manual-color-override", "Select a cloned egg to edit its explicit manual color override."))
            : UiText("ui.message.egg-egg-id", "Egg: {{previewLabel}} | Egg Id: {{selectedEggId}}", ("previewLabel", PreviewLabel), ("selectedEggId", SelectedEggId));

    public string SelectedPaletteGroupSummaryText => UiText("ui.message.selected-group", "Selected group: {{selectedPaletteGroup}}", ("selectedPaletteGroup", SelectedPaletteGroup));

    public string SelectedColorPreviewText
        => _selectedOverrideColor == Color.Transparent
            ? UiText("ui.label.preview-color-none", "Preview color: none")
            : UiText("ui.message.preview-color", "Preview color: {{value}}", ("value", LmhColorsEditorService.FormatColor(_selectedOverrideColor)));

    public Tuple<Texture2D, Rectangle>? PreviewSprite
    {
        get => _previewSprite is { Item1.IsDisposed: false } ? _previewSprite : null;
        private set => SetPreviewSprite(value);
    }

    // Both source and rendered clone pixels are already final; never tint again in the view.
    public Color PreviewTint => Color.White;
    public string RenderStatus => _renderStatus;
    public bool HasPreviewSprite => PreviewSprite is not null;
    public bool MissingPreviewSprite => !HasPreviewSprite;

    public string EnabledPaletteGroupsText
    {
        get
        {
            if (SelectedOverrideRecord is null || IsClonedEggMode)
                return string.Empty;

            var groups = GetPaletteMap(SelectedOverrideRecord.EggId)
                .Where(x => x.Value)
                .Select(x => x.Key)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var text = groups.Count == 0 ? UiText("ui.label.none.552e4230", "(none)") : string.Join(", ", groups);
            return UiText("ui.message.enabled-groups", "Enabled groups: {{text}}", ("text", text));
        }
    }

    public IReadOnlyList<LmhColorPaletteGroupItemViewModel> PaletteGroups { get; private set; } = Array.Empty<LmhColorPaletteGroupItemViewModel>();
    public IReadOnlyList<LmhColorOverrideItemViewModel> OverrideRows
    {
        get => _overrideRows;
        private set
        {
            if (ReferenceEquals(_overrideRows, value))
                return;

            _overrideRows = value;
            OnPropertyChanged(nameof(OverrideRows));
        }
    }
    public IReadOnlyList<Color> PresetColors => _catalog.PaletteGroups.Select(x => x.RepresentativeColor).Where(x => x != Color.Transparent).ToList();
    public bool CanSave => !HasValidationErrors && HasChanges;
    public bool CanDiscard => HasValidationErrors || HasChanges;
    public bool CanOpenPreviousEgg => GetSelectedOverrideIndex() > 0;
    public bool CanOpenNextEgg => GetSelectedOverrideIndex() >= 0 && GetSelectedOverrideIndex() < OverrideRows.Count - 1;

    public Color SelectedOverrideColor
    {
        get => _selectedOverrideColor;
        set
        {
            if (_selectedOverrideColor == value && !HasValidationErrors)
                return;
            _selectedOverrideColor = value;
            _selectedOverrideColorText = LmhColorsEditorService.FormatColor(value);
            StageSelectedColor();
            RefreshPreviewSprite();
            NotifyAll();
        }
    }

    public string SelectedOverrideColorText
    {
        get => _selectedOverrideColorText;
        set
        {
            if (_selectedOverrideColorText == value)
                return;
            _selectedOverrideColorText = value;
            if (LmhColorsEditorService.TryParseColor(value, out var color))
            {
                _selectedOverrideColor = color;
                StageSelectedColor();
                RefreshPreviewSprite();
            }
            NotifyAll();
        }
    }

    private void StageSelectedColor()
    {
        if (!IsClonedEggMode || SelectedOverrideRecord is null)
            return;
        var colors = new Dictionary<string, Color>(_draft.OverrideColors, StringComparer.OrdinalIgnoreCase)
            { [SelectedOverrideRecord.EggId] = _selectedOverrideColor };
        _draft = _draft with { OverrideColors = colors };
    }

    private LmhColorPaletteGroupRecord? SelectedPaletteGroupRecord => _catalog.PaletteGroups.FirstOrDefault(x => x.Key == _selectedPaletteGroupKey);
    private IReadOnlyList<LmhColorOverrideRecord> ActiveRecords => IsSourceEggMode ? _catalog.SourceEggs : _catalog.ClonedEggs;
    private string? SelectedRecordEggId => IsSourceEggMode ? _selectedSourceEggId : _selectedClonedEggId;
    private LmhColorOverrideRecord? SelectedOverrideRecord => ActiveRecords.FirstOrDefault(x => x.EggId == SelectedRecordEggId);

    private bool HasValidationErrors => IsClonedEggMode && SelectedOverrideRecord is not null && !LmhColorsEditorService.TryParseColor(SelectedOverrideColorText, out _);

    private bool HasChanges
    {
        get
        {
            foreach (var record in _catalog.SourceEggs)
            {
                var originalMap = record.EnabledPaletteGroups;
                var currentMap = GetPaletteMap(record.EggId);
                if (originalMap.Count != currentMap.Count)
                    return true;

                foreach (var entry in originalMap)
                {
                    if (!currentMap.TryGetValue(entry.Key, out var current) || current != entry.Value)
                        return true;
                }
            }

            foreach (var record in _catalog.ClonedEggs)
            {
                var originalColor = record.OverrideColor;
                var currentColor = _draft.OverrideColors.TryGetValue(record.EggId, out var configured) ? configured : Color.Transparent;
                if (originalColor != currentColor)
                    return true;
            }

            return false;
        }
    }

    public void Save()
    {
        if (!CanSave)
            return;

        _saveDraft(_draft);
        Reload();
    }

    public void Discard() => Reload();

    public void BackToBrowser()
    {
        if (_isBrowsing || HasValidationErrors)
            return;

        _isBrowsing = true;
        NotifyAll();
    }

    public void OpenPreviousEgg() => OpenAdjacentEgg(-1);
    public void OpenNextEgg() => OpenAdjacentEgg(1);

    public void Reload()
    {
        if (_disposed)
            return;
        _catalog = _loadCatalog();
        _draft = _service.CreateDraft(_catalog);
        _selectedPaletteGroupKey ??= _catalog.PaletteGroups.FirstOrDefault()?.Key;
        _selectedSourceEggId = null;
        _selectedClonedEggId = null;
        _isBrowsing = true;
        SyncSelectedOverrideColorText();
        RebuildLists();
        NotifyAll();
    }

    public void ShowSourceEggs()
    {
        if (_isSourceEggMode || HasValidationErrors)
            return;

        _isSourceEggMode = true;
        _isBrowsing = true;
        SyncSelectedOverrideColorText();
        RebuildLists();
        NotifyAll();
    }

    public void ShowClonedEggs()
    {
        if (!_isSourceEggMode || HasValidationErrors)
            return;

        _isSourceEggMode = false;
        _isBrowsing = true;
        SyncSelectedOverrideColorText();
        RebuildLists();
        NotifyAll();
    }

    public void ToggleSelectedPaletteGroup()
    {
        if (SelectedOverrideRecord is null || SelectedPaletteGroupRecord is null || IsClonedEggMode)
            return;

        var map = new Dictionary<string, bool>(GetPaletteMap(SelectedOverrideRecord.EggId), StringComparer.OrdinalIgnoreCase);
        map[SelectedPaletteGroupRecord.Key] = !map.TryGetValue(SelectedPaletteGroupRecord.Key, out var enabled) || !enabled;

        var selection = new Dictionary<string, Dictionary<string, bool>>(_draft.PaletteSelections, StringComparer.OrdinalIgnoreCase)
        {
            [SelectedOverrideRecord.EggId] = map
        };
        _draft = _draft with { PaletteSelections = selection };
        RebuildLists();
        NotifyAll();
    }

    public void ResetOverride()
    {
        if (SelectedOverrideRecord is null)
            return;

        var selection = new Dictionary<string, Dictionary<string, bool>>(_draft.PaletteSelections, StringComparer.OrdinalIgnoreCase);
        if (!SelectedOverrideRecord.IsClonedEgg)
        {
            selection[SelectedOverrideRecord.EggId] = new Dictionary<string, bool>(SelectedOverrideRecord.EnabledPaletteGroups, StringComparer.OrdinalIgnoreCase);
        }

        var colors = new Dictionary<string, Color>(_draft.OverrideColors, StringComparer.OrdinalIgnoreCase);
        if (SelectedOverrideRecord.IsClonedEgg)
            colors[SelectedOverrideRecord.EggId] = SelectedOverrideRecord.OverrideColor;

        _draft = _draft with { PaletteSelections = selection, OverrideColors = colors };
        SyncSelectedOverrideColorText();
        RebuildLists();
        NotifyAll();
    }

    private Dictionary<string, bool> GetPaletteMap(string eggId)
        => _draft.PaletteSelections.TryGetValue(eggId, out var map)
            ? map
            : new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    private void SyncSelectedOverrideColorText()
    {
        _selectedOverrideColor = SelectedOverrideRecord is { IsClonedEgg: true } record
            && _draft.OverrideColors.TryGetValue(record.EggId, out var selectedColor)
            ? selectedColor : Color.Transparent;
        _selectedOverrideColorText = LmhColorsEditorService.FormatColor(_selectedOverrideColor);
        RefreshPreviewSprite();
    }

    private void RefreshPreviewSprite()
    {
        if (_disposed || _loadPreviewSprite is null || SelectedOverrideRecord is null)
        {
            PreviewSprite = null;
            _renderStatus = "";
            OnPropertyChanged(nameof(RenderStatus));
            return;
        }

        if (IsClonedEggMode && _loadDraftClonePreview is not null)
        {
            var result = _loadDraftClonePreview(SelectedOverrideRecord.EggId, _selectedOverrideColor, _ownedPreviewBuffer);
            _ownedPreviewBuffer = result.Buffer;
            _renderStatus = result.Status;
            PreviewSprite = result.Sprite;
        }
        else
        {
            _renderStatus = IsClonedEggMode ? UiText("ui.label.committed-clone-preview", "Committed clone preview") : UiText("ui.label.source-preview-untinted", "Source preview (untinted)");
            PreviewSprite = _loadPreviewSprite(SelectedOverrideRecord.EggId);
        }
        OnPropertyChanged(nameof(RenderStatus));
    }

    private void RebuildLists()
    {
        if (_disposed)
            return;
        _observedSwatchTexture = CurrentSwatchTexture;
        PaletteGroups = _catalog.PaletteGroups
            .Select(group => new LmhColorPaletteGroupItemViewModel(
                group.Key,
                group.DisplayName,
                UiText("ui.message.eggs-enabled", "{{value}} eggs enabled", ("value", _catalog.SourceEggs.Count(x => GetPaletteMap(x.EggId).TryGetValue(group.Key, out var enabled) && enabled))),
                group.RepresentativeColor,
                () =>
                {
                    _selectedPaletteGroupKey = group.Key;
                    NotifyAll();
                }))
            .ToList();

        OverrideRows = ActiveRecords
            .Select(row => new LmhColorOverrideItemViewModel(
                row.EggId,
                row.Label,
                BuildRowDescription(row),
                _loadTilePreviewSprite?.Invoke(row.EggId),
                () =>
                {
                    if (HasValidationErrors)
                        return;
                    if (row.IsClonedEgg)
                        _selectedClonedEggId = row.EggId;
                    else
                        _selectedSourceEggId = row.EggId;
                    _isBrowsing = false;
                    SyncSelectedOverrideColorText();
                    NotifyAll();
                },
                ResetOverride))
            .ToList();
    }

    private string BuildRowDescription(LmhColorOverrideRecord row)
    {
        if (row.IsClonedEgg)
        {
            var color = _draft.OverrideColors.TryGetValue(row.EggId, out var overrideColor) ? LmhColorsEditorService.FormatColor(overrideColor) : string.Empty;
            return string.IsNullOrWhiteSpace(color)
                ? UiText("ui.label.manual-override-none", "Manual override: none")
                : UiText("ui.message.manual-override", "Manual override: {{color}}", ("color", color));
        }

        var groupCount = GetPaletteMap(row.EggId).Count(x => x.Value);
        return UiText("ui.message.palette-groups-enabled", "{{groupCount}} palette groups enabled", ("groupCount", groupCount));
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(SourceEggsTabText));
        OnPropertyChanged(nameof(ClonedEggsTabText));
        OnPropertyChanged(nameof(IsSourceEggMode));
        OnPropertyChanged(nameof(IsClonedEggMode));
        OnPropertyChanged(nameof(SelectedPaletteGroup));
        OnPropertyChanged(nameof(SelectedEggId));
        OnPropertyChanged(nameof(IsBrowsing));
        OnPropertyChanged(nameof(IsShowingDetail));
        OnPropertyChanged(nameof(SelectedEggSummaryText));
        OnPropertyChanged(nameof(SelectedPaletteGroupSummaryText));
        OnPropertyChanged(nameof(SelectedColorPreviewText));
        OnPropertyChanged(nameof(PreviewTint));
        OnPropertyChanged(nameof(HasPreviewSprite));
        OnPropertyChanged(nameof(MissingPreviewSprite));
        OnPropertyChanged(nameof(EnabledPaletteGroupsText));
        OnPropertyChanged(nameof(PreviewLabel));
        OnPropertyChanged(nameof(PreviewStatusText));
        OnPropertyChanged(nameof(PaletteGroups));
        OnPropertyChanged(nameof(OverrideRows));
        OnPropertyChanged(nameof(PresetColors));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(CanDiscard));
        OnPropertyChanged(nameof(CanOpenPreviousEgg));
        OnPropertyChanged(nameof(CanOpenNextEgg));
        OnPropertyChanged(nameof(SelectedOverrideColor));
        OnPropertyChanged(nameof(SelectedOverrideColorText));
    }

    private int GetSelectedOverrideIndex()
    {
        if (SelectedOverrideRecord is null)
            return -1;

        for (var i = 0; i < OverrideRows.Count; i++)
        {
            if (string.Equals(OverrideRows[i].EggId, SelectedOverrideRecord.EggId, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private void OpenAdjacentEgg(int delta)
    {
        if (HasValidationErrors)
            return;
        var currentIndex = GetSelectedOverrideIndex();
        if (currentIndex < 0 || OverrideRows.Count == 0)
            return;

        var nextIndex = currentIndex + delta;
        if (nextIndex < 0)
            nextIndex = OverrideRows.Count - 1;
        else if (nextIndex >= OverrideRows.Count)
            nextIndex = 0;

        if (IsClonedEggMode)
            _selectedClonedEggId = OverrideRows[nextIndex].EggId;
        else
            _selectedSourceEggId = OverrideRows[nextIndex].EggId;

        _isBrowsing = false;
        SyncSelectedOverrideColorText();
        NotifyAll();
    }

    private bool SetPreviewSprite(Tuple<Texture2D, Rectangle>? value)
    {
        if (Equals(_previewSprite, value))
            return false;

        _previewSprite = value;
        OnPropertyChanged(nameof(PreviewSprite));
        OnPropertyChanged(nameof(HasPreviewSprite));
        OnPropertyChanged(nameof(MissingPreviewSprite));
        return true;
    }

    internal static Texture2D? CurrentSwatchTexture
        => Game1.staminaRect is { IsDisposed: false, Width: > 0, Height: > 0 } pixel ? pixel : null;

    // Called before updates on the owning game screen. Rebind only if a borrowed
    // resource was disposed or the game's white pixel changed (e.g. device reset).
    // Do not reload the catalog/draft or evict an atlas that another view uses.
    internal void RefreshLocaleLabels()
    {
        if (_disposed) return;
        var fresh = _loadCatalog();
        static IReadOnlyList<LmhColorOverrideRecord> Relabel(IReadOnlyList<LmhColorOverrideRecord> existing,
            IReadOnlyList<LmhColorOverrideRecord> latest)
        {
            var labels = latest.ToDictionary(row => row.EggId, row => row.Label, StringComparer.OrdinalIgnoreCase);
            return existing.Select(row => labels.TryGetValue(row.EggId, out var label)
                ? row with { Label = label } : row).ToList();
        }
        _catalog = _catalog with
        {
            SourceEggs = Relabel(_catalog.SourceEggs, fresh.SourceEggs),
            ClonedEggs = Relabel(_catalog.ClonedEggs, fresh.ClonedEggs)
        };
        RebuildLists();
        OnPropertyChanged(nameof(PreviewLabel));
    }

    internal void RefreshStalePreviews()
    {
        if (_disposed) return;
        RefreshPreviewSprite();
        RebuildLists();
        OnPropertyChanged(nameof(PaletteGroups));
    }

    internal void RefreshInvalidBorrowedSprites()
    {
        if (_disposed)
            return;
        if (_previewSprite is { Item1.IsDisposed: true })
            RefreshPreviewSprite();
        if (!ReferenceEquals(_observedSwatchTexture, CurrentSwatchTexture)
            || OverrideRows.Any(row => row.IsBorrowedSpriteDisposed))
        {
            RebuildLists();
            OnPropertyChanged(nameof(PaletteGroups));
        }
    }

    // B15 disposes the view first. Only release the single exclusive preview buffer.
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _previewSprite = null;
        _ownedPreviewBuffer?.Dispose();
        _ownedPreviewBuffer = null;
        _observedSwatchTexture = null;
        _overrideRows = Array.Empty<LmhColorOverrideItemViewModel>();
        PaletteGroups = Array.Empty<LmhColorPaletteGroupItemViewModel>();
        PropertyChanged = null;
    }

    private void OnPropertyChanged(string propertyName)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class LmhColorPaletteGroupItemViewModel
{
    private readonly Action _open;

    public LmhColorPaletteGroupItemViewModel(string key, string buttonText, string metaText, Color swatchColor, Action open)
    {
        Key = key;
        ButtonText = buttonText;
        MetaText = metaText;
        SwatchTint = swatchColor;
        _open = open;
    }

    public string Key { get; }
    public string ButtonText { get; }
    public string MetaText { get; }
    public Color SwatchTint { get; }
    // The game already owns a solid white pixel used to draw colored rectangles.
    // Resolve it on access; never cache a disposed texture or generate one per color.
    public Tuple<Texture2D, Rectangle>? SwatchSprite
        => SwatchTint != Color.Transparent && LmhColorsEditorViewModel.CurrentSwatchTexture is { } pixel
            ? Tuple.Create(pixel, new Rectangle(0, 0, 1, 1)) : null;
    public bool HasSwatchSprite => SwatchSprite is not null;
    public bool MissingSwatchSprite => !HasSwatchSprite;

    public void OpenPaletteGroup() => _open();
}

public sealed class LmhColorOverrideItemViewModel
{
    private readonly Action _select;
    private readonly Action _reset;

    public LmhColorOverrideItemViewModel(
        string eggId,
        string buttonText,
        string descriptionText,
        Tuple<Texture2D, Rectangle>? previewSprite,
        Action select,
        Action reset)
    {
        EggId = eggId;
        ButtonText = buttonText;
        DescriptionText = descriptionText;
        _previewSprite = previewSprite;
        _select = select;
        _reset = reset;
    }

    public string EggId { get; }
    public string ButtonText { get; }
    public string DescriptionText { get; }
    private readonly Tuple<Texture2D, Rectangle>? _previewSprite;
    public Tuple<Texture2D, Rectangle>? PreviewSprite => _previewSprite is { Item1.IsDisposed: false } ? _previewSprite : null;
    internal bool IsBorrowedSpriteDisposed => _previewSprite is { Item1.IsDisposed: true };
    public bool HasPreviewSprite => PreviewSprite is not null;
    public bool MissingPreviewSprite => !HasPreviewSprite;
    public string TooltipText => $"{ButtonText}\n{DescriptionText}";

    public void SelectOverrideRow() => _select();
    public void ResetOverride() => _reset();
}
