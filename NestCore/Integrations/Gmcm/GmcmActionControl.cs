using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Draws an action widget and listens only while its own page is visible.
/// GMCM does not expose custom-option click events; use SMAPI input edges and
/// defer callbacks until the current game update has finished.</summary>
internal sealed class GmcmActionControl : IDisposable
{
    private const int Height = 52;
    private readonly IModHelper _helper;
    private readonly IManifest _manifest;
    private readonly IGenericModConfigMenuApi _gmcm;
    private readonly string _page;
    private readonly string _field;
    private readonly Func<string> _label;
    private readonly Func<bool>? _enabled;
    private readonly Action _activate;
    private readonly GmcmActionGesture _gesture = new();
    private readonly ClickableComponent _snap = new(Rectangle.Empty, "NestCoreAction")
    {
        myID = ClickableComponent.ID_ignore,
        upNeighborID = ClickableComponent.SNAP_AUTOMATIC,
        downNeighborID = ClickableComponent.SNAP_AUTOMATIC,
        leftNeighborID = ClickableComponent.SNAP_AUTOMATIC,
        rightNeighborID = ClickableComponent.SNAP_AUTOMATIC,
        visible = false
    };
    private IClickableMenu? _menu;
    private IClickableMenu? _root;
    private Rectangle _bounds;
    private int _screen;
    private int _ticksSinceDraw;
    private bool _attached;
    private bool _disposed;
    private bool _modern;
    private bool _snapDirty;
    private SButton? _releasedButton;

    public GmcmActionControl(IModHelper helper, IManifest manifest, IGenericModConfigMenuApi gmcm,
        string page, string field, Func<string> label, Func<bool>? enabled, Action activate)
    {
        _helper = helper;
        _manifest = manifest;
        _gmcm = gmcm;
        _page = page;
        _field = field;
        _label = label;
        _enabled = enabled;
        _activate = activate;
    }

    public void Register(IGmcmGamepadActionApi? modern, Func<string>? tooltip)
    {
        if (modern is not null)
        {
            try
            {
                modern.AddComplexOptionWithGamepadSupport(_manifest, _label, Draw, tooltip,
                    beforeMenuOpened: Detach, beforeSave: Cancel, beforeReset: Cancel,
                    beforeMenuClosed: Detach, snapRegionsOverride: SnapRegions,
                    snapRegionsNeedRefreshing: SnapRegionsNeedRefreshing,
                    height: () => Height, fieldId: _field);
                _modern = true;
                return;
            }
            catch (Exception ex) when (ex is MissingMethodException or NotImplementedException or NotSupportedException)
            {
                ModEntry.MonitorInstance?.Log($"GMCM gamepad action capability unavailable: {ex.Message}", LogLevel.Debug);
            }
        }

        _gmcm.AddComplexOption(_manifest, _label, Draw, tooltip,
            beforeMenuOpened: Detach, beforeSave: Cancel, beforeReset: Cancel,
            beforeMenuClosed: Detach, height: () => Height, fieldId: _field);
    }

    private static IClickableMenu? ActiveLeaf()
    {
        var menu = Game1.activeClickableMenu;
        if (menu is TitleMenu)
            menu = TitleMenu.subMenu;
        while (menu?.GetChildMenu() is IClickableMenu child)
            menu = child;
        return menu;
    }

    private bool OwnsPage()
    {
        if (!_gmcm.TryGetCurrentMenu(out var mod, out var page) || mod?.UniqueID != _manifest.UniqueID)
            return false;
        return string.Equals(page ?? "", _page, StringComparison.Ordinal);
    }

    private bool IsEnabled()
    {
        try { return _enabled?.Invoke() != false; }
        catch (Exception ex)
        {
            ModEntry.MonitorInstance?.Log($"GMCM action {_field} availability failed: {ex}", LogLevel.Error);
            return false;
        }
    }

    private bool Current()
        => !_disposed && _attached && Context.ScreenId == _screen
            && ReferenceEquals(Game1.activeClickableMenu, _root)
            && ReferenceEquals(ActiveLeaf(), _menu) && OwnsPage();

    private bool Eligible(SButton button)
    {
        if (!Current() || _ticksSinceDraw > 2 || _bounds.IsEmpty || !IsEnabled()
            || !Game1.game1.IsActive || Game1.keyboardDispatcher.Subscriber is not null
            || _menu!.overrideSnappyMenuCursorMovementBan())
            return false;

        if (_helper.Input.IsSuppressed(button))
            return false;

        // Explicit UI-scale conversion even outside of a draw callback (SMAPI input events).
        if (button == SButton.MouseLeft)
            return _bounds.Contains(Game1.getMouseX(true), Game1.getMouseY(true));

        return button == SButton.ControllerA && _modern && _snap.visible && Game1.options.gamepadControls
            && ReferenceEquals(_menu.getCurrentlySnappedComponent(), _snap);
    }

    private void Draw(SpriteBatch batch, Vector2 position)
    {
        if (_disposed || !OwnsPage())
            return;

        var menu = ActiveLeaf();
        if (menu is null)
            return;

        if (_attached && (!ReferenceEquals(menu, _menu) || Context.ScreenId != _screen))
            Detach();

        // GMCM draws custom options in the right half of a scissored table with
        // an untransformed SpriteBatch. Intersect in the same UI pixel space.
        var clip = batch.GraphicsDevice.ScissorRectangle;
        var width = Math.Max(0, Math.Min(280, clip.Right - (int)position.X - 8));
        var full = new Rectangle((int)position.X, (int)position.Y + 2, width, Height - 8);
        var visible = Rectangle.Intersect(full, clip);
        if (visible.Width <= 0 || visible.Height <= 0)
        {
            Cancel();
            SetBounds(Rectangle.Empty);
            return;
        }

        if (!_attached)
        {
            _root = Game1.activeClickableMenu;
            _menu = menu;
            _screen = Context.ScreenId;
            _attached = true;
            _helper.Events.Input.ButtonPressed += OnPressed;
            _helper.Events.Input.ButtonReleased += OnReleased;
            _helper.Events.Input.MouseWheelScrolled += OnScrolled;
            _helper.Events.GameLoop.UpdateTicked += OnUpdate;
            _helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        }

        if (_bounds != visible)
            Cancel(); // scrolling or resizing invalidates any in-flight gesture
        _ticksSinceDraw = 0;
        SetBounds(visible);

        var enabled = IsEnabled();
        var hover = enabled && (Eligible(SButton.MouseLeft) || (_modern
            && ReferenceEquals(menu.getCurrentlySnappedComponent(), _snap)));
        IClickableMenu.drawTextureBox(batch, full.X, full.Y, full.Width, full.Height,
            enabled ? (hover ? Color.Wheat : Color.White) : Color.Gray);
        var text = ModEntry.Context?.Translation.GetOrDefault("gmcm.action.activate", "Activate") ?? "Activate";
        var size = Game1.smallFont.MeasureString(text);
        var scale = Math.Min(1f, Math.Max(0f, (full.Width - 16f) / Math.Max(1f, size.X)));
        if (scale > 0)
            batch.DrawString(Game1.smallFont, text, new Vector2(full.Center.X, full.Center.Y),
                enabled ? Game1.textColor : Color.DimGray, 0f, size / 2f, scale, SpriteEffects.None, 1f);

        var snapVisible = enabled && visible == full;
        if (_snap.visible != snapVisible)
            _snapDirty = true;
        _snap.visible = snapVisible;
    }

    private void SetBounds(Rectangle bounds)
    {
        if (_bounds != bounds)
            _snapDirty = true;
        _bounds = bounds;
        _snap.bounds = bounds;
        if (bounds.IsEmpty)
            _snap.visible = false;
    }

    private IEnumerable<ClickableComponent> SnapRegions()
        => new[] { _snap }; // stable identity even before the first draw

    private bool SnapRegionsNeedRefreshing()
    {
        var dirty = _snapDirty;
        _snapDirty = false;
        return dirty;
    }

    private void OnPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (Context.ScreenId != _screen)
            return;
        if (e.Button is SButton.MouseLeft or SButton.ControllerA)
            _gesture.Press((int)e.Button, Eligible(e.Button));
        else
            Cancel();
    }

    private void OnReleased(object? sender, ButtonReleasedEventArgs e)
    {
        if (Context.ScreenId != _screen || e.Button is not (SButton.MouseLeft or SButton.ControllerA))
            return;
        if (_gesture.Release((int)e.Button, Eligible(e.Button)))
            _releasedButton = e.Button;
    }

    private void OnScrolled(object? sender, MouseWheelScrolledEventArgs e)
    {
        if (Context.ScreenId == _screen)
            Cancel();
    }

    private void OnUpdate(object? sender, UpdateTickedEventArgs e)
    {
        if (Context.ScreenId != _screen)
            return;
        if (!Current() || ++_ticksSinceDraw > 2)
        {
            Detach();
            return;
        }

        if (!Game1.game1.IsActive || !IsEnabled() || Game1.keyboardDispatcher.Subscriber is not null
            || _menu!.overrideSnappyMenuCursorMovementBan()
            || (_gesture.PressedButton is int held && !Eligible((SButton)held)))
            Cancel();

        var button = _releasedButton;
        _releasedButton = null;
        if (button is null || !_gesture.TakePending(Eligible(button.Value)))
            return;

        try { _activate(); }
        catch (Exception ex)
        {
            ModEntry.MonitorInstance?.Log($"GMCM action {_field} failed: {ex}", LogLevel.Error);
        }
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e) => Detach();

    private void Cancel()
    {
        _gesture.Cancel();
        _releasedButton = null;
    }

    private void Detach()
    {
        Cancel();
        if (_attached)
        {
            _helper.Events.Input.ButtonPressed -= OnPressed;
            _helper.Events.Input.ButtonReleased -= OnReleased;
            _helper.Events.Input.MouseWheelScrolled -= OnScrolled;
            _helper.Events.GameLoop.UpdateTicked -= OnUpdate;
            _helper.Events.GameLoop.ReturnedToTitle -= OnReturnedToTitle;
            _attached = false;
        }
        _menu = null;
        _root = null;
        SetBounds(Rectangle.Empty);
    }

    public void Dispose()
    {
        Detach();
        _disposed = true;
    }
}
