using Mikew.NestCore.Framework;
using Mikew.NestCore.Helpers;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>
/// Facade over Generic Mod Config Menu (GMCM) and optional GMCMOptions:
/// - safe API discovery;
/// - central register/unregister/rebuild;
/// - optional auto-refresh on locale change (clears cached translations).
/// </summary>
public sealed class GmcmIntegration : IDisposable
{
    private readonly IModHelper _helper;
    private readonly IManifest _manifest;
    private readonly I18TranslationHelper _i18n;

    private sealed record Definition(Action Reset, Action Save, Action<IGMCMOptionsHelper> Build, bool TitleOnly);
    private sealed record Request(Func<Definition> Prepare, bool Force, bool Locale, Func<bool>? Ready, int ReadyTicks);
    private readonly GmcmRegistration<Definition> _registration = new();
    private bool _registered => _registration.Current is not null && !_registration.IsUncertain;
    private bool _localeHandlerAttached;
    private bool _disposed;
    private bool _mutating;
    private Request? _lastRequest;
    private Request? _pending;
    private int _waitTicks;
    private int _readyTicks;
    private const int MenuWaitLimit = 3600;

    /// <summary>The unified menu helper (GMCM + optional GMCMOptions).</summary>
    public IGMCMOptionsHelper Menu { get; }

    /// <summary>Stable field-id prefix for this mod.</summary>
    public string FieldIdPrefix => _manifest.UniqueID;

    /// <summary>Whether GMCM is installed and API was found.</summary>
    public bool IsAvailable => !_disposed && !_registration.IsUncertain;

    private GmcmIntegration(
        IModHelper helper,
        IManifest manifest,
        I18TranslationHelper i18n,
        IGenericModConfigMenuApi gmcmApi,
        IGMCMOptionsAPI? gmcmOptionsApi,
        IGmcmGamepadActionApi? gamepadActions)
    {
        _helper = helper;
        _manifest = manifest;
        _i18n = i18n;

        _helper.Events.GameLoop.SaveLoaded += OnSessionChanged;
        _helper.Events.GameLoop.ReturnedToTitle += OnSessionChanged;
        Menu = new IGMCMOptionsHelper(
            extraOptionsAPI: gmcmOptionsApi,
            configMenuAPI: gmcmApi,
            translationHelper: i18n,
            manifest: manifest,
            actionHelper: helper,
            gamepadActions: gamepadActions
        );
    }

    /// <summary>
    /// Try to create a GMCM integration for this mod. Returns null if GMCM isn't installed.
    /// </summary>
    public static GmcmIntegration? TryCreate(
        IModHelper helper,
        IManifest manifest,
        I18TranslationHelper? translation = null,
        string gmcmModId = "spacechase0.GenericModConfigMenu",
        string gmcmOptionsModId = "jltaylor-us.GMCMOptions")
    {
        var gmcm = helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(gmcmModId);
        if (gmcm is null)
            return null;

        var extra = helper.ModRegistry.GetApi<IGMCMOptionsAPI>(gmcmOptionsModId);
        var i18n = translation ?? new I18TranslationHelper(helper);

        IGmcmGamepadActionApi? gamepadActions = null;
        try { gamepadActions = helper.ModRegistry.GetApi<IGmcmGamepadActionApi>(gmcmModId); }
        catch (Exception ex)
        {
            ModEntry.MonitorInstance?.Log($"Optional GMCM gamepad API unavailable: {ex.Message}", LogLevel.Debug);
        }

        return new GmcmIntegration(helper, manifest, i18n, gmcm, extra, gamepadActions);
    }

    /// <summary>Read-only capture of the publicly reported GMCM page and actual root/leaf.
    /// The captured objects are identity tokens, never used to restore or replace a menu.</summary>
    internal sealed record PageContext(int Screen, IClickableMenu Root, IClickableMenu Leaf,
        string ManifestId, string Page, bool TitleScreen);

    internal static IClickableMenu? ActiveLeaf()
    {
        var menu = Game1.activeClickableMenu;
        if (menu is TitleMenu)
            menu = TitleMenu.subMenu;
        // Bound traversal so malformed third-party parent chains fail closed.
        for (var depth = 0; menu is not null && depth < 32; depth++)
        {
            var child = menu.GetChildMenu();
            if (child is null)
                return menu;
            if (ReferenceEquals(child, menu))
                return null;
            menu = child;
        }
        return null;
    }

    internal static bool TryCapturePage(IGenericModConfigMenuApi api, out PageContext? context)
    {
        context = null;
        var root = Game1.activeClickableMenu;
        var leaf = ActiveLeaf();
        if (root is null || leaf is null)
            return false;
        try
        {
            if (!api.TryGetCurrentMenu(out var mod, out var page) || mod is null)
                return false;
            if (!ReferenceEquals(root, Game1.activeClickableMenu) || !ReferenceEquals(leaf, ActiveLeaf()))
                return false;
            context = new(Context.ScreenId, root, leaf, mod.UniqueID, page ?? "", root is TitleMenu);
            return true;
        }
        catch (Exception)
        {
            // Installed API may not implement this optional context query.
            return false;
        }
    }

    /// <summary>
    /// (Re)register the config menu and rebuild all options.
    /// </summary>
    public void Rebuild(
        Action reset, Action save, Action<IGMCMOptionsHelper> build,
        bool titleScreenOnly = false, bool force = true, bool attachLocaleHandler = true)
        => RebuildPrepared(reset, save, () => build, titleScreenOnly, force, attachLocaleHandler);

    internal void RebuildPrepared(
        Action reset, Action save, Func<Action<IGMCMOptionsHelper>> prepare,
        bool titleScreenOnly, bool force, bool attachLocaleHandler,
        Func<bool>? ready = null, int readyTicks = 1, bool nextTick = false)
    {
        if (_disposed || _registration.IsUncertain)
        {
            Report("GMCM rebuild refused: integration disposed or registration uncertain.");
            return;
        }
        if (_registered && !force)
            return;
        if (_mutating)
            throw new InvalidOperationException("GMCM rebuild is already in progress.");
        var request = new Request(() => new Definition(reset, save, prepare(), titleScreenOnly),
            force, attachLocaleHandler, ready, Math.Max(1, readyTicks));
        CancelPending();
        if (nextTick || ready is not null || !CanReplace())
        {
            Schedule(request);
            return;
        }
        Apply(request);
    }

    // Without a complete cross-screen GMCM edit-state API, defer on any open menu
    // (including title submenus) and during split-screen play.
    private static bool CanReplace()
        => Context.ScreenId == 0 && !Context.IsSplitScreen &&
            (Game1.activeClickableMenu is null ||
             Game1.activeClickableMenu is TitleMenu title && TitleMenu.subMenu is null && title.GetChildMenu() is null);

    private static void Report(string message) => ModEntry.MonitorInstance?.Log(message, LogLevel.Warn);

    private void Apply(Request request)
    {
        _mutating = true;
        try
        {
            var candidate = request.Prepare(); // define pages before touching the old registration
            if (!CanReplace())
            {
                Schedule(request);
                return;
            }
            _registration.Replace(candidate, d => Menu.Register(d.Reset, d.Save, d.TitleOnly),
                d => d.Build(Menu), () => Menu.Unregister(_manifest), Report);
            _lastRequest = request with { Ready = null };
            if (request.Locale)
                AttachLocaleChangedHandler();
            else if (_localeHandlerAttached)
            {
                _helper.Events.Content.LocaleChanged -= OnLocaleChanged;
                _localeHandlerAttached = false;
            }
        }
        catch (Exception ex)
        {
            Report($"GMCM layout update refused or failed: {ex.Message}");
        }
        finally { _mutating = false; }
    }

    private void Schedule(Request request)
    {
        CancelPending();
        _pending = request;
        _waitTicks = _readyTicks = 0;
        _helper.Events.GameLoop.UpdateTicked += OnTick;
    }

    private void OnTick(object? sender, UpdateTickedEventArgs e)
    {
        if (Context.ScreenId != 0)
            return;
        var request = _pending;
        if (request is null) { CancelPending(); return; }
        var keep = false;
        try
        {
            if (!CanReplace())
            {
                keep = ++_waitTicks < MenuWaitLimit;
                if (!keep) Report("GMCM rebuild expired while menus or split-screen were active; keeping previous layout.");
                return;
            }
            if (request.Ready is not null && !request.Ready())
            {
                keep = ++_readyTicks < request.ReadyTicks;
                if (!keep) Report("GMCM rebuild readiness expired; keeping previous layout.");
                return;
            }
            CancelPending();
            Apply(request);
        }
        catch (Exception ex) { Report($"GMCM scheduled rebuild failed: {ex.Message}"); }
        finally { if (!keep && ReferenceEquals(_pending, request)) CancelPending(); }
    }

    internal void CancelPending()
    {
        if (_pending is not null)
            _helper.Events.GameLoop.UpdateTicked -= OnTick;
        _pending = null;
    }

    internal bool ScheduleLastGood(Func<bool>? ready, int maxTicks)
    {
        if (_disposed || _registration.IsUncertain || _lastRequest is null)
            return false;
        Schedule(_lastRequest with { Force = true, Ready = ready, ReadyTicks = Math.Max(1, maxTicks) });
        return true;
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (Context.ScreenId == 0)
            CancelPending();
    }

    public void AttachLocaleChangedHandler()
    {
        if (_disposed || _localeHandlerAttached)
            return;
        _helper.Events.Content.LocaleChanged += OnLocaleChanged;
        _localeHandlerAttached = true;
    }

    private void OnLocaleChanged(object? sender, LocaleChangedEventArgs e)
    {
        _i18n.ClearCache();
        // A queued session-specific rebuild already uses the new locale.
        if (_pending is null && _lastRequest is not null && !_registration.IsUncertain)
            Schedule(_lastRequest with { Force = true });
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CancelPending();
        _helper.Events.GameLoop.SaveLoaded -= OnSessionChanged;
        _helper.Events.GameLoop.ReturnedToTitle -= OnSessionChanged;
        if (_localeHandlerAttached)
            _helper.Events.Content.LocaleChanged -= OnLocaleChanged;
        _localeHandlerAttached = false;
        _lastRequest = null;
        if (_registered && !CanReplace())
        {
            Report("GMCM integration disposed during an active menu; registration retained until restart.");
            return;
        }
        try { _registration.Remove(() => Menu.Unregister(_manifest)); }
        catch (Exception ex) { Report($"GMCM unregister failed: {ex.Message}"); }
    }
}
