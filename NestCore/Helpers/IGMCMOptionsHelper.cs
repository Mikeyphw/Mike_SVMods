using System;
using System.Linq;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Framework;
using Mikew.NestCore.Integrations.Gmcm;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;
using static Mikew.NestCore.Framework.IGMCMOptionsAPI;

namespace Mikew.NestCore.Helpers;

/// <summary>
/// Thin convenience wrapper around GMCM (and GMCM Options) which:
/// - standardizes i18n keys under <c>config.*</c>
/// - returns translated strings (not raw keys)
/// - provides small ergonomic overloads used across mods.
/// </summary>
public sealed class IGMCMOptionsHelper
{
    private static readonly Color SwatchCheckerLight = new(214, 214, 214);
    private static readonly Color SwatchCheckerDark = new(164, 164, 164);
    private const int SwatchCellSize = 6;

    private readonly GmcmOptionsBindings _options;
    private bool _swatchFactoryFailed;
    private static string WidgetText(string key, string fallback)
        => ModEntry.Context?.Translation.GetOrDefault(key, fallback) ?? fallback;
    private static void WidgetWarning(string message) => ModEntry.MonitorInstance?.Log(message, LogLevel.Warn);
    private NativeGmcmFallback? NativeFallback => _gmcm is null ? null : new(_gmcm, _manifest,
        (key, fallback) => ModEntry.Context?.Translation.GetOrDefault(key, fallback) ?? fallback,
        message => ModEntry.MonitorInstance?.Log(message, LogLevel.Warn));
    private readonly IGmcmCoreApi? _gmcm;
    private readonly GmcmApiBindings _apis;
    private readonly I18TranslationHelper _i18n;
    private readonly IManifest _manifest;
    private readonly IModHelper? _actionHelper;
    private readonly List<GmcmActionControl> _actions = new();
    private string _actionPage = "";
    private readonly HashSet<string> _fallbackRefreshPages = new(StringComparer.Ordinal);



    public IGMCMOptionsHelper(
        IGMCMOptionsAPI? extraOptionsAPI,
        IGenericModConfigMenuApi? configMenuAPI,
        I18TranslationHelper translationHelper,
        IManifest manifest)
        : this(GmcmOptionsBindings.FromFull(extraOptionsAPI), GmcmApiBindings.FromFull(configMenuAPI), translationHelper, manifest, ModEntry.HelperInstance)
    {
    }

    internal IGMCMOptionsHelper(GmcmOptionsBindings extraOptionsAPI,
        GmcmApiBindings configMenuAPI, I18TranslationHelper translationHelper,
        IManifest manifest, IModHelper? actionHelper)
    {
        _actionHelper = actionHelper;
        _options = extraOptionsAPI;
        _apis = configMenuAPI;
        _gmcm = configMenuAPI.Core;
        _i18n = translationHelper;
        _manifest = manifest;

        Legacy = new GmcmLegacyFacade(_apis.Legacy, _manifest);
    }


    public bool SupportsExtraOptions => _options.HasAny;
    public bool SupportsImageChoices => _options.ImageIndex is not null; // safe indexed adapter backs image lists
    public bool SupportsImageIndex => _options.ImageIndex is not null;
    public bool SupportsColorPicker => _options.Color is not null || _options.LegacyColor is not null;
    public bool SupportsCustomColorSwatch => _options.Color is not null;
    public bool SupportsProviderSwatchFactory => _options.Swatch is not null && !_swatchFactoryFailed;
    public bool SupportsGamepadComplex => _apis.Gamepad is not null;
    public bool SupportsCurrentMenu => _apis.Current is not null;
    public bool SupportsChildMenu => _apis.Child is not null;

    /// <summary>Direct access to GMCM's full upstream API surface, if GMCM is installed.</summary>
    public IGenericModConfigMenuApi? Raw => _apis.Raw;

    /// <summary>
    /// Manifest-bound wrappers for GMCM's obsolete API surface.
    /// Keeps all legacy methods reachable without having to pass <see cref="IManifest"/>.
    /// </summary>
    public GmcmLegacyFacade Legacy { get; }

    /// <summary>Direct access to the raw obsolete GMCM interface (you must pass <see cref="IManifest"/> yourself).</summary>
    public IGenericModConfigMenuApiWithObsoleteMethods? LegacyRaw => _apis.Legacy;


    private static string Key(params string?[] parts)
        => string.Join(".", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private string TranslateOrFallback(string key, string fallback)
        => _i18n.TryGet(key, out var t) ? t : fallback;

    private string TranslateIfKey(string keyOrText)
        => _i18n.TryGet(keyOrText, out var t) ? t : keyOrText;

    

private Func<string> GetName(string optionName)
        => () => TranslateOrFallback(Key("config", optionName, "name"), optionName);

    private Func<string> GetPageTitle(string pageId)
        => () =>
        {
            var pageKey = Key("config", "page", pageId, "name");
            if (_i18n.TryGet(pageKey, out var pageTitle) && !string.IsNullOrWhiteSpace(pageTitle))
                return pageTitle;

            // Back-compat: older menus used config.pagelink.<id>.name for link labels.
            var linkKey = Key("config", "pagelink", pageId, "name");
            if (_i18n.TryGet(linkKey, out var linkTitle) && !string.IsNullOrWhiteSpace(linkTitle))
                return linkTitle;

            return pageId;
        };

    private Func<string>? GetPageLinkTooltip(string pageId)
    {
        var linkDescKey = Key("config", "pagelink", pageId, "description");
        if (_i18n.TryGet(linkDescKey, out var linkDesc) && !string.IsNullOrWhiteSpace(linkDesc))
            return () => _i18n.GetString(linkDescKey);

        var pageDescKey = Key("config", "page", pageId, "description");
        if (_i18n.TryGet(pageDescKey, out var pageDesc) && !string.IsNullOrWhiteSpace(pageDesc))
            return () => _i18n.GetString(pageDescKey);

        return null;
    }


    private Func<string> GetText(string optionName, string? type = null)
        => () => _i18n.GetString(Key("config", type, optionName, "text"));

    private Func<string>? GetDescription(string? optionName)
        => optionName is null ? null : () => _i18n.GetString(Key("config", optionName, "description"));

    private Func<string>? GetDescription(string? optionName, string? type = null)
        => optionName is null ? null : () => _i18n.GetString(Key("config", type, optionName, "description"));

    public void Register(Action reset, Action save, bool titleScreenOnly = false)
    {
        _gmcm?.Register(_manifest, reset, save, titleScreenOnly);
        _actionPage = "";
        _fallbackRefreshPages.Clear();
    }

    public void RegisterImage(string texPath, Rectangle? texRect = null, int scale = 4)
    {
#pragma warning disable CS0618 // Back-compat wrapper intentionally uses GMCM obsolete API.
        _apis.Legacy?.RegisterImage(_manifest, texPath, texRect, scale);
#pragma warning restore CS0618
    }

    public void AddBoolOption(
        Func<bool> getValue,
        Action<bool> setValue,
        string optionName,
        bool tooltip = false,
        string? fieldId = null)
    {
        _gmcm?.AddBoolOption(
            _manifest,
            getValue,
            setValue,
            name: GetName(optionName),
            tooltip: tooltip ? GetDescription(optionName) : null,
            fieldId
        );
    }

    public void AddBoolOption(
        Func<bool> getValue,
        Action<bool> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        string? fieldId = null)
    {
        _gmcm?.AddBoolOption(
            _manifest,
            getValue,
            setValue,
            name: name,
            tooltip: tooltip,
            fieldId
        );
    }

    public void AddFloatNumberOption(
        Func<float> getValue,
        Action<float> setValue,
        string optionName,
        bool tooltip = false,
        float? min = null,
        float? max = null,
        float? interval = null,
        Func<float, string>? formatValue = null,
        string? fieldId = null)
    {
        _gmcm?.AddNumberOption(
            _manifest,
            getValue,
            setValue,
            name: GetName(optionName),
            tooltip: tooltip ? GetDescription(optionName) : null,
            min,
            max,
            interval,
            formatValue,
            fieldId
        );
    }

    public void AddFloatNumberOption(
        Func<float> getValue,
        Action<float> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        float? min = null,
        float? max = null,
        float? interval = null,
        Func<float, string>? formatValue = null,
        string? fieldId = null)
    {
        _gmcm?.AddNumberOption(
            _manifest,
            getValue,
            setValue,
            name: name,
            tooltip: tooltip,
            min,
            max,
            interval,
            formatValue,
            fieldId
        );
    }

    public void AddIntNumberOption(
        Func<int> getValue,
        Action<int> setValue,
        string optionName,
        bool tooltip = false,
        int? min = null,
        int? max = null,
        int? interval = null,
        Func<int, string>? formatValue = null,
        string? fieldId = null)
    {
        _gmcm?.AddNumberOption(
            _manifest,
            getValue,
            setValue,
            name: GetName(optionName),
            tooltip: tooltip ? GetDescription(optionName) : null,
            min,
            max,
            interval,
            formatValue,
            fieldId
        );
    }

    public void AddIntNumberOption(
        Func<int> getValue,
        Action<int> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        int? min = null,
        int? max = null,
        int? interval = null,
        Func<int, string>? formatValue = null,
        string? fieldId = null)
    {
        _gmcm?.AddNumberOption(
            _manifest,
            getValue,
            setValue,
            name: name,
            tooltip: tooltip,
            min,
            max,
            interval,
            formatValue,
            fieldId
        );
    }

    public void AddTextOption(
        Func<string> getValue,
        Action<string> setValue,
        string optionName,
        bool tooltip = false,
        string[]? allowedValues = null,
        bool formatAllowedValue = false,
        string? fieldId = null)
    {
        _gmcm?.AddTextOption(
            _manifest,
            getValue,
            setValue,
            name: GetName(optionName),
            tooltip: tooltip ? GetDescription(optionName) : null,
            allowedValues,
            formatAllowedValue
                ? v => TranslateOrFallback(Key("config", optionName, "allowed", v), v)
                : null,
            fieldId
        );
    }

    public void AddTextOption(
        Func<string> getValue,
        Action<string> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        string[]? allowedValues = null,
        bool formatAllowedValue = false,
        string? fieldId = null)
    {
        _gmcm?.AddTextOption(
            _manifest,
            getValue,
            setValue,
            name: name,
            tooltip: tooltip,
            allowedValues,
            formatAllowedValue ? TranslateIfKey : null,
            fieldId
        );
    }

    public void AddTextOption(
        Func<string> getValue,
        Action<string> setValue,
        Func<string> name,
        string[]? allowedValues,
        Func<string, string>? formatValue,
        Func<string>? tooltip = null,
        string? fieldId = null)
    {
        _gmcm?.AddTextOption(
            _manifest,
            getValue,
            setValue,
            name: name,
            tooltip: tooltip,
            allowedValues,
            formatValue,
            fieldId
        );
    }

    
    // -----------------------------
    // GMCM advanced / full API surface
    // -----------------------------

    public void AddKeybindOption(
        Func<SButton> getValue,
        Action<SButton> setValue,
        string optionName,
        bool tooltip = false,
        string? fieldId = null)
    {
        _gmcm?.AddKeybind(
            _manifest,
            getValue,
            setValue,
            name: GetName(optionName),
            tooltip: tooltip ? GetDescription(optionName) : null,
            fieldId
        );
    }

    public void AddKeybindOption(
        Func<SButton> getValue,
        Action<SButton> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        string? fieldId = null)
        => _gmcm?.AddKeybind(_manifest, getValue, setValue, name, tooltip, fieldId);

    public void AddKeybindListOption(
        Func<KeybindList> getValue,
        Action<KeybindList> setValue,
        string optionName,
        bool tooltip = false,
        string? fieldId = null)
    {
        _gmcm?.AddKeybindList(
            _manifest,
            getValue,
            setValue,
            name: GetName(optionName),
            tooltip: tooltip ? GetDescription(optionName) : null,
            fieldId
        );
    }

    public void AddKeybindListOption(
        Func<KeybindList> getValue,
        Action<KeybindList> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        string? fieldId = null)
        => _gmcm?.AddKeybindList(_manifest, getValue, setValue, name, tooltip, fieldId);

    public void AddComplexOption(
        string elementId,
        Func<string> name,
        Action<SpriteBatch, Vector2> draw,
        Func<string>? tooltip = null,
        Action? beforeMenuOpened = null,
        Action? beforeSave = null,
        Action? afterSave = null,
        Action? beforeReset = null,
        Action? afterReset = null,
        Action? beforeMenuClosed = null,
        Func<int>? height = null,
        string? fieldId = null)
    {
        if (!_apis.HasComplex)
        {
            _gmcm?.AddParagraph(_manifest, name);
            return;
        }
        _apis.RegisterComplex(
            _manifest,
            name: name,
            draw: draw,
            tooltip: tooltip,
            beforeMenuOpened: beforeMenuOpened,
            beforeSave: beforeSave,
            afterSave: afterSave,
            beforeReset: beforeReset,
            afterReset: afterReset,
            beforeMenuClosed: beforeMenuClosed,
            height: height,
            fieldId: fieldId ?? elementId
        );
    }

    /// <summary>
    /// Add a one-shot action control (button-like) that invokes <paramref name="onAction"/> when activated.
    /// This is non-persistent and does not map to a config value.
    /// </summary>
    public void AddActionOption(
        string optionName,
        Action onAction,
        bool tooltip = false,
        Func<bool>? isEnabled = null,
        string? fieldId = null)
    {
        if (_gmcm is null)
            return;

        if (_actionHelper is null)
        {
            ModEntry.MonitorInstance?.Log($"Cannot register GMCM action {optionName} without SMAPI input services.", LogLevel.Warn);
            return;
        }

        if (!_apis.HasComplex || !SupportsCurrentMenu)
        {
            _gmcm.AddParagraph(_manifest, () => $"{GetName(optionName)()} — {(ModEntry.HelperInstance?.Translation.Get("gmcm.action.unavailable").ToString() ?? "Action unavailable with this GMCM version.")}");
            return;
        }
        var control = new GmcmActionControl(_actionHelper, _manifest, _apis, _actionPage,
            fieldId ?? optionName, GetName(optionName), isEnabled, onAction);
        _actions.Add(control);
        control.Register(tooltip ? GetDescription(optionName) : null);
    }

    public void SetTitleScreenOnlyForNextOptions(bool titleScreenOnly)
    {
        if (_apis.TitleScope is null)
        {
            if (titleScreenOnly) throw new NotSupportedException("GMCM title-only scope API is unavailable.");
            return;
        }
        _apis.TitleScope.SetTitleScreenOnlyForNextOptions(_manifest, titleScreenOnly);
    }

    public void OnFieldChanged(Action<string, object> onChange)
        => _apis.FieldChanged?.OnFieldChanged(_manifest, onChange);

    public void OpenModMenu()
        => _apis.OpenMenu(_manifest, child: false);

    public void OpenModMenuAsChildMenu()
        => _apis.OpenMenu(_manifest, child: true);

    public bool TryGetCurrentMenu(out IManifest mod, out string page)
    {
        if (_gmcm is null)
        {
            mod = null!;
            page = null!;
            return false;
        }

        return _apis.TryGetCurrentMenu(out mod, out page);
    }

public void AddSectionTitle(string sectionName, bool tooltip = false)
    {
        _gmcm?.AddSectionTitle(
            _manifest,
            text: GetText(sectionName, "section"),
            tooltip: tooltip ? GetDescription(sectionName, "section") : null
        );
    }

    public void AddSectionTitle(Func<string> text, Func<string>? tooltip = null)
        => _gmcm?.AddSectionTitle(_manifest, text, tooltip);

    public void AddSubHeader(string subHeaderName)
        => AddSubHeader(GetText(subHeaderName, "subheader"));

    public void AddSubHeader(Func<string> text)
        {
        if (_apis.SubHeader is not null) _apis.SubHeader.AddSubHeader(_manifest, text);
        else _gmcm?.AddSectionTitle(_manifest, text);
    }


    public void AddParagraph(string paragraphName)
        => _gmcm?.AddParagraph(_manifest, GetText(paragraphName, "paragraph"));

    public void AddParagraph(Func<string> text)
        => _gmcm?.AddParagraph(_manifest, text);

    public void AddPage(string pageTitle, bool printID = false)
    {
        _gmcm?.AddPage(_manifest, pageTitle, GetPageTitle(pageTitle));
        _actionPage = pageTitle;
        if (printID)
            _gmcm?.AddParagraph(_manifest, () => string.Format(_i18n.GetString("config.paragraph.page_id.text"), pageTitle));
    }

    public void AddPage(string pageId, Func<string>? pageTitle = null, bool printID = false)
    {
        _gmcm?.AddPage(_manifest, pageId, pageTitle ?? GetPageTitle(pageId));
        _actionPage = pageId;
        if (printID)
            _gmcm?.AddParagraph(_manifest, () => $"Page ID: {pageId}");
    }

    public void AddPageLink(string pageName, bool tooltip = false)
    {
        _gmcm?.AddPageLink(
            _manifest,
            pageName,
            GetPageTitle(pageName),
            tooltip ? GetPageLinkTooltip(pageName) : null
        );
    }

    public void AddPageLink(string pageId, Func<string> text, Func<string>? tooltip = null)
        => _gmcm?.AddPageLink(_manifest, pageId, text, tooltip);

    public void AddImage(Func<Texture2D> texture, Rectangle? texturePixelArea = null, int scale = Game1.pixelZoom)
        => _gmcm?.AddImage(_manifest, texture, texturePixelArea, scale);

    public void AddImageOption(
        Func<uint> getValue,
        Action<uint> setValue,
        Func<string> name,
        Func<(Func<string?> label, Texture2D sheet, Rectangle? sourceRect)[]> choices,
        Func<string>? tooltip = null,
        Func<uint, string?>? imageTooltipTitle = null,
        Func<uint, string?>? imageTooltipText = null,
        int arrowLocation = (int)ImageOptionArrowLocation.Top,
        int labelLocation = (int)ImageOptionLabelLocation.Bottom,
        string? fieldId = null)
    {
        AddImageChoicesById(
            () => getValue().ToString(CultureInfo.InvariantCulture),
            id => setValue(uint.Parse(id, CultureInfo.InvariantCulture)), name, tooltip,
            () => choices().Select((choice, index) => new GmcmImageChoice(
                index.ToString(CultureInfo.InvariantCulture), choice.label, choice.sheet, choice.sourceRect)).ToArray(),
            imageTooltipTitle is null ? null : id => imageTooltipTitle(uint.Parse(id, CultureInfo.InvariantCulture)),
            imageTooltipText is null ? null : id => imageTooltipText(uint.Parse(id, CultureInfo.InvariantCulture)),
            arrowLocation, labelLocation, fieldId, StringComparer.Ordinal, positional: true);
    }

    /// <summary>Stable IDs survive reordered or changed previews. The provider's unsafe array
    /// overload is deliberately not used; the indexed adapter draws validated borrowed regions.</summary>
    public void AddImageChoicesById(Func<string> getValue, Action<string> setValue, Func<string> name,
        Func<string>? tooltip, Func<IReadOnlyList<GmcmImageChoice>> choices,
        Func<string, string?>? imageTooltipTitle = null, Func<string, string?>? imageTooltipText = null,
        int arrowLocation = (int)ImageOptionArrowLocation.Top, int labelLocation = (int)ImageOptionLabelLocation.Bottom,
        string? fieldId = null, StringComparer? comparer = null, bool positional = false)
    {
        if (_gmcm is null) return;
        var session = new GmcmImageChoiceSession(choices, getValue, setValue, comparer ?? StringComparer.Ordinal,
            positional, WidgetText, WidgetWarning);
        session.TryCatalog(out var offered);
        if (_options.ImageIndex is null || !offered.Any(c => GmcmImageChoiceSession.TryRegion(c.Texture, c.Region, out _)))
        {
            NativeFallback?.StableChoice(getValue, setValue, name, tooltip, offered.Select(c => c.Id),
                id => session.LabelFor(offered.First(c => (comparer ?? StringComparer.Ordinal).Equals(c.Id, id))),
                fieldId, comparer, id => positional ? session.MatchesPosition(offered, id) : session.IsCurrentId(id));
            return;
        }

        string? SafeTooltip(uint index, Func<string, string?>? callback)
        {
            if (callback is null || session.IdAt(index) is not string id) return null;
            try { return callback(id); }
            catch (Exception) { return null; }
        }

        // Always show a label, so unavailable or disposed previews remain identifiable.
        var labels = GmcmWidgetOptions.Position(labelLocation, (int)ImageOptionLabelLocation.Bottom);
        if (labels == (int)ImageOptionLabelLocation.None) labels = (int)ImageOptionLabelLocation.Bottom;
        _options.ImageIndex(_manifest, session.Read, session.Write, name,
            () => session.Max, () => session.Height, () => session.Width, session.Draw, tooltip,
            session.Label, index => SafeTooltip(index, imageTooltipTitle), index => SafeTooltip(index, imageTooltipText),
            GmcmWidgetOptions.Position(arrowLocation, (int)ImageOptionArrowLocation.Top), labels, fieldId);
    }

    public void Unregister(IManifest mod)
    {
        if (mod.UniqueID == _manifest.UniqueID)
        {
            foreach (var control in _actions)
                control.Dispose();
            _actions.Clear();
            _actionPage = "";
            _fallbackRefreshPages.Clear();
        }
        _gmcm?.Unregister(mod);
    }

    public void AddEnumOption<TEnum>(string optionName, Func<TEnum> getValue, Action<TEnum> setValue, bool tooltip = false)
        where TEnum : Enum
    {
        var allowedValues = Enum.GetNames(typeof(TEnum));

        AddTextOption(
            getValue: () => getValue().ToString(),
            setValue: v => setValue((TEnum)Enum.Parse(typeof(TEnum), v)),
            optionName: optionName,
            tooltip: tooltip,
            allowedValues: allowedValues,
            formatAllowedValue: true
        );
    }

    public void AddEnumOption<TEnum>(Func<string> name, Func<TEnum> getValue, Action<TEnum> setValue, Func<string>? tooltip = null)
        where TEnum : Enum
    {
        var allowedValues = Enum.GetNames(typeof(TEnum));

        AddTextOption(
            getValue: () => getValue().ToString(),
            setValue: v => setValue((TEnum)Enum.Parse(typeof(TEnum), v)),
            name: name,
            tooltip: tooltip,
            allowedValues: allowedValues,
            formatAllowedValue: true
        );
    }

    public void AddColorOption(
        Func<Color> getValue,
        Action<Color> setValue,
        string optionName,
        bool tooltip = false,
        bool showAlpha = true,
        uint colorPickerStyle = 0,
        string? fieldId = null,
        Action<SpriteBatch, int, int, Color>? drawSample = null)
    {
        AddColorOption(getValue, setValue, GetName(optionName),
            tooltip ? GetDescription(optionName) : null, showAlpha, colorPickerStyle, fieldId, drawSample);
    }


public void AddColorOption(
        Func<Color> getValue,
        Action<Color> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        bool showAlpha = true,
        uint colorPickerStyle = 0,
        string? fieldId = null,
        Action<SpriteBatch, int, int, Color>? drawSample = null)
    {
        var edit = new NativeGmcmFallback.ColorEdit(getValue, setValue, showAlpha);
        colorPickerStyle = GmcmWidgetOptions.ColorStyle(colorPickerStyle);
        if (_options.Color is not null)
            _options.Color(_manifest, edit.Read, edit.Write, name, tooltip, showAlpha, colorPickerStyle, fieldId, drawSample);
        else if (_options.LegacyColor is not null)
            _options.LegacyColor(_manifest, edit.Read, edit.Write, name, tooltip, showAlpha, colorPickerStyle, fieldId);
        else
            NativeFallback?.Color(edit, name, tooltip, showAlpha, fieldId);
    }



    /// <summary>
    /// Create a draw function suitable for the <c>drawSample</c> parameter of <see cref="AddColorOption"/>.
    /// Prefers the GMCM Options swatch factory, with a premultiplied local fallback.
    /// </summary>
    public Action<SpriteBatch, int, int, Color>? MakeColorSwatchDrawer(
        Action<SpriteBatch, Rectangle>? drawBackground = null,
        Action<SpriteBatch, Rectangle, Color>? drawForeground = null)
    {
        bool warned = false;
        void Warn(Exception ex)
        {
            if (warned) return;
            warned = true;
            WidgetWarning($"GMCM custom swatch drawing failed: {ex.Message}");
        }
        // Caller drawing delegates must not alter batch state. Catch a failed delegate so the
        // provider can finish its own blend-state restoration instead of appending another draw.
        Action<SpriteBatch, Rectangle>? safeBackground = drawBackground is null ? null : (batch, bounds) =>
        {
            try { drawBackground(batch, bounds); }
            catch (Exception ex) { Warn(ex); }
        };
        Action<SpriteBatch, Rectangle, Color>? safeForeground = drawForeground is null ? null : (batch, bounds, color) =>
        {
            try { drawForeground(batch, bounds, color); }
            catch (Exception ex) { Warn(ex); }
        };
        if (SupportsProviderSwatchFactory)
        {
            try
            {
                var drawer = _options.Swatch!(safeBackground, safeForeground);
                if (drawer is not null) return drawer;
                _swatchFactoryFailed = true;
                WidgetWarning("GMCM Options returned no swatch drawer; using local fallback.");
            }
            catch (Exception ex)
            {
                _swatchFactoryFailed = true;
                WidgetWarning($"GMCM Options swatch factory failed; using local fallback: {ex.Message}");
            }
        }
        return (spriteBatch, x, y, color) =>
        {
            var bounds = new Rectangle(x, y, 24, 24);
            (safeBackground ?? DrawDefaultSwatchBackground)(spriteBatch, bounds);
            (safeForeground ?? DrawDefaultSwatchForeground)(spriteBatch, bounds, color);
        };
    }

    private static void DrawDefaultSwatchBackground(SpriteBatch spriteBatch, Rectangle bounds)
    {
        for (var row = 0; row < bounds.Height; row += SwatchCellSize)
        {
            for (var col = 0; col < bounds.Width; col += SwatchCellSize)
            {
                var tileColor = ((row / SwatchCellSize) + (col / SwatchCellSize)) % 2 == 0
                    ? SwatchCheckerLight
                    : SwatchCheckerDark;

                spriteBatch.Draw(
                    Game1.staminaRect,
                    new Rectangle(bounds.X + col, bounds.Y + row, SwatchCellSize, SwatchCellSize),
                    tileColor
                );
            }
        }
    }

    private static void DrawDefaultSwatchForeground(SpriteBatch spriteBatch, Rectangle bounds, Color color)
    {
        const int padding = 2;
        spriteBatch.Draw(
            Game1.staminaRect,
            new Rectangle(bounds.X + padding, bounds.Y + padding, bounds.Width - (padding * 2), bounds.Height - (padding * 2)),
            GmcmWidgetOptions.LocalSwatchColor(color)
        );
    }

    public void AddImageOption(
        Func<uint> getValue,
        Action<uint> setValue,
        string optionName,
        Func<uint> getMaxValue,
        Func<int> maxImageHeight,
        Func<int> maxImageWidth,
        Action<uint, SpriteBatch, Vector2> drawImage,
        bool tooltip = false,
        Func<uint, string?>? label = null,
        Func<uint, string?>? imageTooltipTitle = null,
        Func<uint, string?>? imageTooltipText = null,
        int arrowLocation = (int)ImageOptionArrowLocation.Top,
        int labelLocation = (int)ImageOptionLabelLocation.Top,
        string? fieldId = null,
        Func<bool>? hasChoices = null)
    {
        AddImageOption(getValue, setValue, GetName(optionName), tooltip ? GetDescription(optionName) : null,
            getMaxValue, maxImageHeight, maxImageWidth, drawImage, label, imageTooltipTitle,
            imageTooltipText, arrowLocation, labelLocation, fieldId, hasChoices);

    }

    public void AddImageOption(
        Func<uint> getValue,
        Action<uint> setValue,
        Func<string> name,
        Func<string>? tooltip,
        Func<uint> getMaxValue,
        Func<int> maxImageHeight,
        Func<int> maxImageWidth,
        Action<uint, SpriteBatch, Vector2> drawImage,
        Func<uint, string?>? label = null,
        Func<uint, string?>? imageTooltipTitle = null,
        Func<uint, string?>? imageTooltipText = null,
        int arrowLocation = (int)ImageOptionArrowLocation.Top,
        int labelLocation = (int)ImageOptionLabelLocation.Top,
        string? fieldId = null,
        Func<bool>? hasChoices = null)
    {
        if (_gmcm is null) return;
        bool Valid(uint value) => hasChoices?.Invoke() != false && value <= getMaxValue();
        if (_options.ImageIndex is null || !Valid(getValue()))
        {
            NativeFallback?.Index(getValue, setValue, name, tooltip, getMaxValue, label, fieldId, hasChoices);
            return;
        }
        uint max = 0;
        int width = 1, height = 1;
        var available = false;
        bool warned = false;
        void Warn(Exception ex)
        {
            if (warned) return;
            warned = true;
            WidgetWarning($"GMCM index preview unavailable: {ex.Message}");
        }
        bool LiveValid(uint index)
        {
            try { return Valid(index); }
            catch (Exception ex) { Warn(ex); return false; }
        }
        bool SameBound(uint index)
        {
            try { return available && index <= max && hasChoices?.Invoke() != false && getMaxValue() == max; }
            catch (Exception ex) { Warn(ex); return false; }
        }
        var edit = new NativeGmcmFallback.VisualIndexEdit(getValue, setValue, SameBound);
        uint Read()
        {
            try
            {
                available = hasChoices?.Invoke() != false;
                max = available ? getMaxValue() : 0;
                width = available ? Math.Clamp(maxImageWidth(), 1, 4096) : 1;
                height = available ? Math.Clamp(maxImageHeight(), 1, 4096) : 1;
            }
            catch (Exception ex) { available = false; max = 0; width = height = 1; Warn(ex); }
            return edit.Read();
        }
        string? TextFor(uint index, Func<uint, string?>? callback)
        {
            if (!available || index > max || !LiveValid(index)) return WidgetText("gmcm.widget.previewUnavailable", "Preview unavailable.");
            try { return callback?.Invoke(index); }
            catch (Exception ex) { Warn(ex); return null; }
        }
        _options.ImageIndex(_manifest, Read, edit.Write, name,
            () => max, () => height, () => width,
            (index, batch, position) =>
            {
                if (!available || index > max || !LiveValid(index)) return;
                try { drawImage(index, batch, position); }
                catch (Exception ex) { Warn(ex); }
            }, tooltip, index => TextFor(index, label),
            index => TextFor(index, imageTooltipTitle), index => TextFor(index, imageTooltipText),
            GmcmWidgetOptions.Position(arrowLocation, (int)ImageOptionArrowLocation.Top),
            GmcmWidgetOptions.Position(labelLocation, (int)ImageOptionLabelLocation.Bottom), fieldId);
    }

    public void AddImageChoicesById(Func<string> getValue, Action<string> setValue, Func<string> name,
        Func<string>? tooltip, Func<IReadOnlyList<GmcmImageChoice>> choices,
        ImageOptionArrowLocation arrowLocation, ImageOptionLabelLocation labelLocation = ImageOptionLabelLocation.Bottom,
        string? fieldId = null, StringComparer? comparer = null)
        => AddImageChoicesById(getValue, setValue, name, tooltip, choices, arrowLocation: (int)arrowLocation,
            labelLocation: (int)labelLocation, fieldId: fieldId, comparer: comparer);

    public void AddColorOption(Func<Color> getValue, Action<Color> setValue, Func<string> name,
        ColorPickerStyle style, Func<string>? tooltip = null, bool showAlpha = true, string? fieldId = null,
        Action<SpriteBatch, int, int, Color>? drawSample = null)
        => AddColorOption(getValue, setValue, name, tooltip, showAlpha, (uint)style, fieldId, drawSample);

    /// <summary>Native text selection keyed by semantic IDs, with a keep-current option for stale IDs.</summary>
    public void AddStableChoice(Func<string> getValue, Action<string> setValue, Func<string> name,
        Func<string>? tooltip, IEnumerable<string> ids, Func<string, string> label, string? fieldId = null,
        StringComparer? comparer = null, Func<string, bool>? stillValid = null)
        => NativeFallback?.StableChoice(getValue, setValue, name, tooltip, ids, label, fieldId, comparer, stillValid);

    // Decorative only: without the extension, omit separators rather than creating a persistent field.
    public void AddHorizontalSeparator(string? fieldId = null)
        => AddHorizontalSeparator(() => 0.85);

    public void AddSimpleHorizontalSeparator(string? fieldId = null)
        => AddSimpleHorizontalSeparator(0.85);

    public void AddHorizontalSeparator(Func<double> getWidthFraction, int height = 3, int padAbove = 0,
        int padBelow = 0, HorizontalAlignment alignment = HorizontalAlignment.Center,
        Func<Color>? getColor = null, Func<Color>? getShadowColor = null)
        => _options.Horizontal?.Invoke(_manifest, () => GmcmWidgetOptions.WidthFraction(getWidthFraction()),
            GmcmWidgetOptions.Height(height), GmcmWidgetOptions.Padding(padAbove), GmcmWidgetOptions.Padding(padBelow),
            GmcmWidgetOptions.Position((int)alignment, 0), getColor, getShadowColor);

    public void AddSimpleHorizontalSeparator(double widthFraction, int height = 3, int padAbove = 0,
        int padBelow = 0, HorizontalAlignment alignment = HorizontalAlignment.Center,
        Color? color = null, Color? shadowColor = null)
        => _options.Simple?.Invoke(_manifest, GmcmWidgetOptions.WidthFraction(widthFraction),
            GmcmWidgetOptions.Height(height), GmcmWidgetOptions.Padding(padAbove), GmcmWidgetOptions.Padding(padBelow),
            GmcmWidgetOptions.Position((int)alignment, 0), color, shadowColor);

    public void AddDynamicParagraph(string logName, string textOrKey, bool isStyledText)
        => AddDynamicParagraph(logName, () => textOrKey, isStyledText);

    public void AddDynamicParagraph(string logName, Func<string> text, bool isStyledText)
    {
        bool warned = false;
        string Read(bool providerStyle)
        {
            try { return GmcmParagraphText.Format(TranslateIfKey(text()), isStyledText, providerStyle); }
            catch (Exception ex)
            {
                if (!warned) { warned = true; WidgetWarning($"GMCM paragraph {logName} unavailable: {ex.Message}"); }
                return WidgetText("gmcm.widget.textUnavailable", "Text unavailable; reopen the menu.");
            }
        }
        if (_options.Paragraph is not null)
        {
            _options.Paragraph(_manifest, logName, () => Read(true), isStyledText);
            return;
        }

        // Only the independently detected modern GMCM complex API has the audited
        // dynamic-height behavior. Older releases retain the explicit reopen hint.
        if (_apis.Gamepad is not null)
        {
            var paragraph = new GmcmLiveParagraph(() => Read(false));
            _apis.RegisterComplex(_manifest, () => "", paragraph.Draw, height: paragraph.Height,
                fieldId: logName);
            return;
        }
        _gmcm?.AddParagraph(_manifest, () => Read(false));
        if (_gmcm is not null && _fallbackRefreshPages.Add(_actionPage))
            _gmcm.AddParagraph(_manifest, () => WidgetText("gmcm.fallback.refresh",
                "Reopen this menu to refresh the text and layout."));
    }

    /// <summary>Manifest-bound wrappers for GMCM's obsolete API surface.</summary>
    public sealed class GmcmLegacyFacade
    {
        private readonly IGenericModConfigMenuApiWithObsoleteMethods? _legacy;
        private readonly IManifest _manifest;

        internal GmcmLegacyFacade(IGenericModConfigMenuApiWithObsoleteMethods? legacy, IManifest manifest)
        {
            _legacy = legacy;
            _manifest = manifest;
        }

        [Obsolete("Use IGenericModConfigMenuApi.AddComplexOption with more callback arguments instead.")]
        public void AddComplexOption(Func<string> name, Func<string> tooltip, Action<SpriteBatch, Vector2> draw, Action saveChanges, Func<int>? height = null, string? fieldId = null)
            => _legacy?.AddComplexOption(_manifest, name, tooltip, draw, saveChanges, height, fieldId);

        [Obsolete("Use IGenericModConfigMenuApi.AddComplexOption with more callback arguments instead.")]
        public void AddComplexOption(Func<string> name, Action<SpriteBatch, Vector2> draw, Func<string>? tooltip = null, Action? beforeSave = null, Action? afterSave = null, Action? beforeReset = null, Action? afterReset = null, Func<int>? height = null, string? fieldId = null)
            => _legacy?.AddComplexOption(_manifest, name, draw, tooltip, beforeSave, afterSave, beforeReset, afterReset, height, fieldId);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption with the formatValue callback instead.")]
        public void AddNumberOption(Func<int> getValue, Action<int> setValue, Func<string> name, Func<string>? tooltip = null, int? min = null, int? max = null, int? interval = null, string? fieldId = null)
            => _legacy?.AddNumberOption(_manifest, getValue, setValue, name, tooltip, min, max, interval, fieldId);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption with the formatValue callback instead.")]
        public void AddNumberOption(Func<float> getValue, Action<float> setValue, Func<string> name, Func<string>? tooltip = null, float? min = null, float? max = null, float? interval = null, string? fieldId = null)
            => _legacy?.AddNumberOption(_manifest, getValue, setValue, name, tooltip, min, max, interval, fieldId);

        [Obsolete("Use IGenericModConfigMenuApi.AddTextOption with the formatAllowedValue argument instead.")]
        public void AddTextOption(Func<string> getValue, Action<string> setValue, Func<string> name, Func<string>? tooltip = null, string[]? allowedValues = null, string? fieldId = null)
            => _legacy?.AddTextOption(_manifest, getValue, setValue, name, tooltip, allowedValues, fieldId);

        [Obsolete("Use IGenericModConfigMenuApi.Register instead.")]
        public void RegisterModConfig(Action revertToDefault, Action saveToFile)
            => _legacy?.RegisterModConfig(_manifest, revertToDefault, saveToFile);

        [Obsolete("Use IGenericModConfigMenuApi.Unregister instead.")]
        public void UnregisterModConfig()
            => _legacy?.UnregisterModConfig(_manifest);

        [Obsolete("Use IGenericModConfigMenuApi.Register or SetTitleScreenOnlyForNextOptions instead.")]
        public void SetDefaultIngameOptinValue(bool optedIn)
            => _legacy?.SetDefaultIngameOptinValue(_manifest, optedIn);

        [Obsolete("Use IGenericModConfigMenuApi.AddPage instead.")]
        public void StartNewPage(string pageName)
            => _legacy?.StartNewPage(_manifest, pageName);

        [Obsolete("Use IGenericModConfigMenuApi.AddPage instead.")]
        public void OverridePageDisplayName(string pageName, string displayName)
            => _legacy?.OverridePageDisplayName(_manifest, pageName, displayName);

        [Obsolete("Use IGenericModConfigMenuApi.AddSectionTitle instead.")]
        public void RegisterLabel(string labelName, string labelDesc)
            => _legacy?.RegisterLabel(_manifest, labelName, labelDesc);

        [Obsolete("Use IGenericModConfigMenuApi.AddParagraph instead.")]
        public void RegisterParagraph(string paragraph)
            => _legacy?.RegisterParagraph(_manifest, paragraph);

        [Obsolete("Use IGenericModConfigMenuApi.AddPageLink instead.")]
        public void RegisterPageLabel(string labelName, string labelDesc, string newPage)
            => _legacy?.RegisterPageLabel(_manifest, labelName, labelDesc, newPage);

        [Obsolete("Use IGenericModConfigMenuApi.AddImage instead.")]
        public void RegisterImage(string texPath, Rectangle? texRect = null, int scale = 4)
            => _legacy?.RegisterImage(_manifest, texPath, texRect, scale);

        [Obsolete("Use IGenericModConfigMenuApi.AddBoolOption instead.")]
        public void RegisterSimpleOption(string optionName, string optionDesc, Func<bool> optionGet, Action<bool> optionSet)
            => _legacy?.RegisterSimpleOption(_manifest, optionName, optionDesc, optionGet, optionSet);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption instead.")]
        public void RegisterSimpleOption(string optionName, string optionDesc, Func<int> optionGet, Action<int> optionSet)
            => _legacy?.RegisterSimpleOption(_manifest, optionName, optionDesc, optionGet, optionSet);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption instead.")]
        public void RegisterSimpleOption(string optionName, string optionDesc, Func<float> optionGet, Action<float> optionSet)
            => _legacy?.RegisterSimpleOption(_manifest, optionName, optionDesc, optionGet, optionSet);

        [Obsolete("Use IGenericModConfigMenuApi.AddTextOption instead.")]
        public void RegisterSimpleOption(string optionName, string optionDesc, Func<string> optionGet, Action<string> optionSet)
            => _legacy?.RegisterSimpleOption(_manifest, optionName, optionDesc, optionGet, optionSet);

        [Obsolete("Use IGenericModConfigMenuApi.AddKeybind instead.")]
        public void RegisterSimpleOption(string optionName, string optionDesc, Func<SButton> optionGet, Action<SButton> optionSet)
            => _legacy?.RegisterSimpleOption(_manifest, optionName, optionDesc, optionGet, optionSet);

        [Obsolete("Use IGenericModConfigMenuApi.AddKeybindList instead.")]
        public void RegisterSimpleOption(string optionName, string optionDesc, Func<KeybindList> optionGet, Action<KeybindList> optionSet)
            => _legacy?.RegisterSimpleOption(_manifest, optionName, optionDesc, optionGet, optionSet);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption instead.")]
        public void RegisterClampedOption(string optionName, string optionDesc, Func<int> optionGet, Action<int> optionSet, int min, int max)
            => _legacy?.RegisterClampedOption(_manifest, optionName, optionDesc, optionGet, optionSet, min, max);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption instead.")]
        public void RegisterClampedOption(string optionName, string optionDesc, Func<float> optionGet, Action<float> optionSet, float min, float max)
            => _legacy?.RegisterClampedOption(_manifest, optionName, optionDesc, optionGet, optionSet, min, max);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption instead.")]
        public void RegisterClampedOption(string optionName, string optionDesc, Func<int> optionGet, Action<int> optionSet, int min, int max, int interval)
            => _legacy?.RegisterClampedOption(_manifest, optionName, optionDesc, optionGet, optionSet, min, max, interval);

        [Obsolete("Use IGenericModConfigMenuApi.AddNumberOption instead.")]
        public void RegisterClampedOption(string optionName, string optionDesc, Func<float> optionGet, Action<float> optionSet, float min, float max, float interval)
            => _legacy?.RegisterClampedOption(_manifest, optionName, optionDesc, optionGet, optionSet, min, max, interval);

        [Obsolete("Use IGenericModConfigMenuApi.AddTextOption instead.")]
        public void RegisterChoiceOption(string optionName, string optionDesc, Func<string> optionGet, Action<string> optionSet, string[] choices)
            => _legacy?.RegisterChoiceOption(_manifest, optionName, optionDesc, optionGet, optionSet, choices);

        [Obsolete("Use IGenericModConfigMenuApi.AddComplexOption instead.")]
        public void RegisterComplexOption(string optionName, string optionDesc, Func<Vector2, object, object> widgetUpdate, Func<SpriteBatch, Vector2, object, object> widgetDraw, Action<object> onSave)
            => _legacy?.RegisterComplexOption(_manifest, optionName, optionDesc, widgetUpdate, widgetDraw, onSave);

        [Obsolete("Use IGenericModConfigMenuApi.OnFieldChanged instead.")]
        public void SubscribeToChange(Action<string, bool> changeHandler)
            => _legacy?.SubscribeToChange(_manifest, changeHandler);

        [Obsolete("Use IGenericModConfigMenuApi.OnFieldChanged instead.")]
        public void SubscribeToChange(Action<string, int> changeHandler)
            => _legacy?.SubscribeToChange(_manifest, changeHandler);

        [Obsolete("Use IGenericModConfigMenuApi.OnFieldChanged instead.")]
        public void SubscribeToChange(Action<string, float> changeHandler)
            => _legacy?.SubscribeToChange(_manifest, changeHandler);

        [Obsolete("Use IGenericModConfigMenuApi.OnFieldChanged instead.")]
        public void SubscribeToChange(Action<string, string> changeHandler)
            => _legacy?.SubscribeToChange(_manifest, changeHandler);
    }

}
