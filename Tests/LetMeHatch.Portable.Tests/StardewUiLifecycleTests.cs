using System;
using Mikew.NestCore.Integrations.StardewUI.Dsl;
using Xunit;
using Api = StardewModdingAPI;
using Game = StardewValley.Game1;
using Vec = Microsoft.Xna.Framework.Vector2;

public sealed class StardewUiLifecycleTests
{
    private readonly Api.FakeHelper _helper = new();
    private readonly StardewUiHost _host;
    public StardewUiLifecycleTests()
    {
        Api.Context.ScreenId = 0;
        Api.Context.IsWorldReady = true;
        Api.Context.IsPlayerFree = true;
        Game.activeClickableMenu = null;
        Game.displayHUD = true;
        Game.uiViewport = (800, 600);
        _host = StardewUiHost.TryCreate(_helper, _helper)!;
    }

    private sealed class Owner : IDisposable
    {
        public int Count;
        public Action? BeforeDispose;
        public void Dispose() { BeforeDispose?.Invoke(); Count++; }
    }

    [Fact]
    public void HudReuseRepositionAndDirectDisposal()
    {
        _host.RebuildLayout(layout => layout.Hud("hud", b => b.View("hud")));
        using var host = _host.CreateHudHost();
        var handle = host.Show("hud", () => new(1, 2))!;
        Assert.Same(handle, host.Show("hud", () => new(3, 4)));
        _helper.Events.Render();
        var drawable = _host.Integration.Drawables[0];
        Assert.Equal(new Vec(3, 4), drawable.LastPosition);
        handle.SetPosition(() => new(9, 8));
        _helper.Events.Render();
        Assert.Equal(new Vec(9, 8), drawable.LastPosition);
        handle.Dispose();
        Assert.False(host.IsShown("hud"));
        Assert.Throws<ObjectDisposedException>(() => handle.SetPosition(() => new()));
        Assert.NotSame(handle, host.Show("hud", () => new()));
        host.Hide("hud");
        host.Hide("hud");
        Assert.Equal(1, drawable.DisposeCount);
    }

    [Fact]
    public void HudScreenAnchorsAndThrowingTeardown()
    {
        _host.RebuildLayout(layout => layout.Hud("hud", b => b.View("hud")));
        var host = _host.CreateHudHost();
        var a = host.ShowAnchored("hud", new(1, 1), new(-5, -5));
        Api.Context.ScreenId = 1;
        var b = host.ShowAnchored("hud", new(1, 1), new());
        Assert.NotSame(a, b);
        _helper.Events.Render();
        Assert.Equal(0, _host.Integration.Drawables[0].DrawCount);
        Assert.Equal(new Vec(700, 550), _host.Integration.Drawables[1].LastPosition);
        Game.uiViewport = (1000, 700);
        _helper.Events.Render();
        Assert.Equal(new Vec(900, 650), _host.Integration.Drawables[1].LastPosition);
        _host.Integration.Drawables[0].OnDispose = () => throw new InvalidOperationException();
        host.Dispose();
        host.Dispose();
        Assert.All(_host.Integration.Drawables, d => Assert.Equal(1, d.DisposeCount));
        Assert.Equal(0, _helper.Events.HudObservers);
        Assert.Equal(0, _helper.Events.SessionObservers);
        Assert.Null(host.Get("hud"));
    }

    [Fact]
    public void PlainMenuUsesConfigAndGuardOnceAndReleasesAfterView()
    {
        var owner = new Owner();
        int guard = 0, closing = 0, closed = 0;
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .OwnResources(_ => owner)
            .ConfigureController(c => c.CanClose = () => ++guard > 1)
            .OnClosing(() => { closing++; throw new InvalidOperationException(); })
            .OnClosed(() => { closed++; throw new InvalidOperationException(); })));
        var menu = _host.CreateMenu("menu");
        var controller = _host.Integration.Controllers[0];
        Assert.Same(menu, controller.Menu);
        controller.Close();
        Assert.Equal(1, guard);
        Assert.False(controller.ViewDisposed);
        controller.Close();
        Assert.Equal(2, guard);
        Assert.Equal(1, closing);
        Assert.Equal(1, closed);
        Assert.True(controller.ViewDisposed);
        Assert.Equal(0, controller.Observers);
        Assert.Equal(0, owner.Count);
        owner.BeforeDispose = () => Assert.True(controller.ViewDisposed);
        _helper.Events.Tick();
        _helper.Events.Tick();
        Assert.Equal(1, owner.Count);
        Assert.Equal(0, _helper.Events.TickObservers);
        Assert.Equal(0, _helper.Events.SessionObservers);
    }

    [Fact]
    public void ConfigurationFailureDisposesControllerAndOwner()
    {
        var owner = new Owner();
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .OwnResources(_ => owner).ConfigureController(_ => throw new InvalidOperationException())));
        Assert.Throws<InvalidOperationException>(() => _host.CreateMenuController("menu"));
        Assert.Equal(1, owner.Count);
        Assert.True(_host.Integration.Controllers[0].ViewDisposed);
        Assert.Equal(0, _host.Integration.Controllers[0].Observers);
    }

    [Fact]
    public void ManagedDeclinedAndCustomCloseDoNotReplaceActive()
    {
        int guard = 0, custom = 0;
        _host.RebuildLayout(layout =>
        {
            layout.Menu("first", b => b.View("first").ConfigureController(c =>
            {
                c.CanClose = () => ++guard > 1;
                c.CloseAction = () => custom++;
            }));
            layout.Menu("second", b => b.View("second"));
        });
        using var host = _host.CreateMenuHost();
        var first = host.OpenAsActiveMenu("first")!;
        Assert.Same(first, host.OpenAsActiveMenu("first"));
        // A different requested ID is not permission to close a draft.
        Assert.Null(host.OpenAsActiveMenu("second"));
        Assert.Equal(0, guard);
        Assert.Single(_host.Integration.Controllers);
        host.CloseActiveIfOwned();
        Assert.Equal(1, guard);
        host.CloseActiveIfOwned();
        Assert.Equal(2, guard);
        Assert.Equal(1, custom);
        Assert.Same(first.Menu, Game.activeClickableMenu);
        first.Controller.CloseAction = null;
        host.CloseActiveIfOwned();
        Assert.Null(Game.activeClickableMenu);
        Assert.NotNull(host.OpenAsActiveMenu("second"));
        Assert.False(host.IsOpen("first"));
    }

    [Fact]
    public void UnrelatedActiveMenuIsNotReplacedOrConfigured()
    {
        int builds = 0;
        _host.RebuildLayout(layout => layout.Menu("menu", b => { builds++; b.View("menu"); }));
        using var host = _host.CreateMenuHost();
        var parent = new StardewValley.Menus.IClickableMenu();
        var leaf = new StardewValley.Menus.IClickableMenu();
        parent.Child = leaf;
        Game.activeClickableMenu = parent;
        Assert.False(host.CanOpenAsActiveMenu("menu"));
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Assert.Equal(1, builds); // preflight only; no new builder during refused open
        Assert.Same(parent, Game.activeClickableMenu);
        Assert.Same(leaf, parent.Child);
        Assert.Empty(_host.Integration.Controllers);
    }

    [Fact]
    public void TitleAndBlockedPlayerCannotOpenStandalone()
    {
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")));
        using var host = _host.CreateMenuHost();
        Api.Context.IsWorldReady = false;
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Api.Context.IsWorldReady = true;
        Api.Context.IsPlayerFree = false;
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Assert.Empty(_host.Integration.Controllers);
        Api.Context.IsPlayerFree = true;
        Assert.NotNull(host.OpenAsActiveMenu("menu"));
    }

    [Fact]
    public void ReentrantConfigurationCannotOverwriteNewActiveMenu()
    {
        var unrelated = new StardewValley.Menus.IClickableMenu();
        var owner = new Owner();
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .OwnResources(_ => owner).ConfigureController(_ => Game.activeClickableMenu = unrelated)));
        using var host = _host.CreateMenuHost();
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Assert.Same(unrelated, Game.activeClickableMenu);
        Assert.False(Game.displayHUD); // candidate cleanup must not undo the new menu's HUD state
        Assert.Equal(1, owner.Count);
        Assert.True(_host.Integration.Controllers[0].ViewDisposed);
        Assert.False(host.IsOpen("menu"));
    }

    [Fact]
    public void ReentrantHostResetCancelsInstallation()
    {
        using var host = _host.CreateMenuHost();
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .ConfigureController(_ => host.DisposeAll())));
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Assert.Null(Game.activeClickableMenu);
        Assert.True(_host.Integration.Controllers[0].ViewDisposed);
    }

    [Fact]
    public void ClosingOwnedRootWithUnrelatedChildIsRefused()
    {
        int guard = 0;
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .ConfigureController(c => c.CanClose = () => { guard++; return true; })));
        using var host = _host.CreateMenuHost();
        var menu = host.OpenAsActiveMenu("menu")!;
        var child = new StardewValley.Menus.IClickableMenu();
        menu.Menu.Child = child;
        host.CloseActiveIfOwned();
        Assert.Equal(0, guard);
        Assert.Same(child, menu.Menu.Child);
        Assert.False(menu.IsDisposed);
        menu.Menu.Child = null;
        host.CloseActiveIfOwned();
        Assert.Equal(1, guard);
        Assert.True(menu.IsDisposed);
    }

    [Fact]
    public void OtherScreenCannotReuseOrCloseOriginal()
    {
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")));
        using var host = _host.CreateMenuHost();
        var menu = host.OpenAsActiveMenu("menu")!;
        Api.Context.ScreenId = 1;
        Assert.Null(host.OpenAsActiveMenu("menu"));
        menu.Close();
        Assert.False(menu.IsDisposed);
        Api.Context.ScreenId = 0;
        Assert.Same(menu, host.OpenAsActiveMenu("menu"));
        menu.Close();
        Assert.True(menu.IsDisposed);
    }

    [Fact]
    public void ForcedSessionCleanupSuppressesReopenAndPreservesUnrelatedMenu()
    {
        var owner = new Owner();
        int callbacks = 0;
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .OwnResources(_ => owner).OnClosed(() => callbacks++)));
        using var host = _host.CreateMenuHost();
        var h = host.OpenAsActiveMenu("menu")!;
        var unrelated = new StardewValley.Menus.IClickableMenu();
        Game.activeClickableMenu = unrelated;
        _helper.Events.Title();
        Assert.True(h.IsDisposed);
        Assert.Same(unrelated, Game.activeClickableMenu);
        Assert.Equal(0, callbacks);
        Assert.Equal(1, owner.Count);
        Assert.Null(host.Get("menu"));
        Assert.Equal(0, _helper.Events.SessionObservers);
    }

    [Fact]
    public void HudSessionTeardownAllowsFreshShow()
    {
        _host.RebuildLayout(layout => layout.Hud("hud", b => b.View("hud")));
        using var host = _host.CreateHudHost();
        var first = host.Show("hud", () => new());
        _helper.Events.Load();
        Assert.True(first!.IsDisposed);
        Assert.NotSame(first, host.Show("hud", () => new()));
    }
    [Fact]
    public void LayoutRejectsMissingViewAndDuplicateCrossKindId()
    {
        var helper = new StardewModdingAPI.FakeHelper();
        var host = StardewUiHost.TryCreate(helper, helper)!;
        host.RebuildLayout(l => l.Hud("good", b => b.View("good")));
        Assert.Throws<InvalidOperationException>(() => host.RebuildLayout(l => l.Menu("bad", _ => { })));
        Assert.Throws<ArgumentException>(() => host.RebuildLayout(l =>
        {
            l.Menu("dup", b => b.View("one"));
            l.Hud("dup", b => b.View("two"));
        }));
        Assert.Equal(1L, host.LayoutGeneration);
        Assert.NotNull(host.CreateHud("good"));
    }

    [Fact]
    public void LayoutRegistrationFailureRetainsLiveHandleAndOldDefinitions()
    {
        var helper = new StardewModdingAPI.FakeHelper();
        var host = StardewUiHost.TryCreate(helper, helper)!;
        host.RebuildLayout(l => l.Hud("good", b => b.View("good")));
        using var hud = host.CreateHudHost();
        var live = hud.Show("good", () => new())!;
        host.Integration.FailRegistration = true;
        Assert.Throws<InvalidOperationException>(() => host.RebuildLayout(l => l.Hud("new", b => b.View("new"))));
        Assert.Equal(1L, host.LayoutGeneration);
        Assert.False(live.IsDisposed);
        Assert.Null(host.CreateHud("new"));
        host.Integration.FailRegistration = false;
        host.RebuildLayout(l => l.Hud("new", b => b.View("new")));
        Assert.Equal(2L, host.LayoutGeneration);
        Assert.False(live.IsDisposed);
        Assert.Null(host.CreateHud("good"));
        Assert.NotNull(host.CreateHud("new"));
    }
}
