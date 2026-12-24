using System;
using Mikew.NestCore.Helpers.UI;
using System.Threading;
using System.Threading.Tasks;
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
        Api.Context.ActiveScreens.Clear();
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
            .OwnResources((_, _) => owner)
            .ConfigureController((c, _) => c.CanClose = () => ++guard > 1)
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
            .OwnResources((_, _) => owner).ConfigureController((_, _) => throw new InvalidOperationException())));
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
            layout.Menu("first", b => b.View("first").ConfigureController((c, _) =>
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
            .OwnResources((_, _) => owner).ConfigureController((_, _) => Game.activeClickableMenu = unrelated)));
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
            .ConfigureController((_, _) => host.DisposeAll())));
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Assert.Null(Game.activeClickableMenu);
        Assert.True(_host.Integration.Controllers[0].ViewDisposed);
    }

    [Fact]
    public void ClosingOwnedRootWithUnrelatedChildIsRefused()
    {
        int guard = 0;
        _host.RebuildLayout(layout => layout.Menu("menu", b => b.View("menu")
            .ConfigureController((c, _) => c.CanClose = () => { guard++; return true; })));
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
            .OwnResources((_, _) => owner).OnClosed(() => callbacks++)));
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
        Assert.Equal(2, _helper.Events.SessionObservers); // host-level session fencing remains until host disposal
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

    [Fact]
    public void IndependentScreensKeepRequestsAndCloseOnlyOwnMenu()
    {
        var requests = new List<object?>();
        _host.RebuildLayout(l => l.Menu("menu", b => b.View("menu").Context(launch =>
        {
            requests.Add(launch.Request);
            return launch.Request;
        })));
        using var host = _host.CreateMenuHost();
        var first = host.OpenAsActiveMenu("menu", "host")!;
        Api.Context.ScreenId = 1;
        Game.activeClickableMenu = null; // switch game viewport's active menu
        var second = host.OpenAsActiveMenu("menu", "client")!;
        Assert.NotSame(first, second);
        Assert.Equal(new object?[] { "host", "client" }, requests);
        _helper.Events.Title();
        Assert.True(second.IsDisposed);
        Assert.False(first.IsDisposed);
        Api.Context.ScreenId = 0;
        Game.activeClickableMenu = first.Menu;
        Assert.Same(first, host.Get("menu"));
        host.DisposeCurrentScreen();
        Assert.True(first.IsDisposed);
    }

    [Fact]
    public void HudSessionEventsAndInactiveScreenSweepAreIndependent()
    {
        _host.RebuildLayout(l => l.Hud("hud", b => b.View("hud")));
        using var host = _host.CreateHudHost();
        var first = host.Show("hud", () => new(1, 1))!;
        Api.Context.ScreenId = 1;
        var second = host.Show("hud", () => new(2, 2))!;
        _helper.Events.Render();
        first.Draw(new());
        Assert.Equal(0, _host.Integration.Drawables[0].DrawCount);
        _helper.Events.Title();
        Assert.True(second.IsDisposed);
        Assert.False(first.IsDisposed);
        var replacement = host.Show("hud", () => new(3, 3))!;
        Api.Context.ScreenId = 0;
        Api.Context.ActiveScreens.Remove(1);
        _helper.Events.Tick();
        Assert.True(replacement.IsDisposed);
        Assert.False(first.IsDisposed);
        _helper.Events.Render();
        Assert.Equal(1, _host.Integration.Drawables[0].DrawCount);
    }

    [Fact]
    public void SessionChangedDuringContextConstructionRefusesInstall()
    {
        _host.RebuildLayout(l => l.Menu("menu", b => b.View("menu").Context(_ =>
        {
            _helper.Events.Load();
            return new object();
        })));
        using var host = _host.CreateMenuHost();
        Assert.Null(host.OpenAsActiveMenu("menu"));
        Assert.Empty(_host.Integration.Controllers);
    }

    [Fact]
    public void CommandNotificationsAndApplyRunOnlyOnOwnerTick()
    {
        using var session = new UiDispatchSession(_helper.Events.GameLoop);
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var notifications = new List<int>();
        string? applied = null;
        var owner = Environment.CurrentManagedThreadId;
        var command = new AsyncRelayCommand<object?, string>(session, (_, _) => result.Task, value =>
        {
            Assert.Equal(owner, Environment.CurrentManagedThreadId);
            applied = value;
        });
        command.PropertyChanged += (_, _) => notifications.Add(Environment.CurrentManagedThreadId);
        command.Execute(null);
        command.Execute(null);
        Assert.True(command.IsExecuting);
        Api.Context.ScreenId = 1;
        result.SetResult("done");
        _helper.Events.Tick();
        Assert.Null(applied);
        Assert.False(command.CanExecute(null));
        Api.Context.ScreenId = 0;
        Assert.True(SpinWait.SpinUntil(() => { _helper.Events.Tick(); return !command.IsExecuting; }, 5000));
        Assert.Equal("done", applied);
        Assert.All(notifications, n => Assert.Equal(owner, n));
    }

    [Fact]
    public void AsyncFailureIsReportedAndBusyClearedOnlyOnOwner()
    {
        using var session = new UiDispatchSession(_helper.Events.GameLoop);
        var owner = Environment.CurrentManagedThreadId;
        Exception? error = null;
        var command = new AsyncRelayCommand<object?, string>(session,
            (_, _) => Task.FromException<string>(new InvalidOperationException("failure")),
            _ => throw new Exception("must not apply"),
            onError: ex => { Assert.Equal(owner, Environment.CurrentManagedThreadId); error = ex; });
        command.Execute(null);
        Assert.True(SpinWait.SpinUntil(() => { _helper.Events.Tick(); return !command.IsExecuting; }, 5000));
        Assert.Same(error, command.LastError);
        Assert.IsType<InvalidOperationException>(error);
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void ClosingMenuCancelsWorkAndLateCompletionCannotReachReopen()
    {
        UiDispatchSession? session = null;
        _host.RebuildLayout(l => l.Menu("menu", b => b.View("menu").Context(launch => session = launch.Session)));
        using var host = _host.CreateMenuHost();
        var first = host.OpenAsActiveMenu("menu")!;
        var previous = session!;
        var worker = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var started = new ManualResetEventSlim();
        int applied = 0;
        var command = new AsyncRelayCommand<object?, string>(previous,
            (_, _) => { started.Set(); return worker.Task; }, _ => applied++);
        command.Execute(null);
        Assert.True(started.Wait(5000));
        first.Close();
        Assert.True(previous.Token.IsCancellationRequested);
        Assert.False(previous.TryPost(() => applied++));
        var second = host.OpenAsActiveMenu("menu")!;
        Assert.NotSame(first, second);
        Assert.NotSame(previous, session);
        worker.SetResult("late");
        for (int i = 0; i < 10; i++) _helper.Events.Tick();
        Assert.Equal(0, applied);
        Assert.False(command.CanExecute(null));
    }

    [Fact]
    public void CancelledWorkClearsBusyAndExposesCancellation()
    {
        using var session = new UiDispatchSession(_helper.Events.GameLoop);
        var command = new AsyncRelayCommand<object?, string>(session,
            (_, _) => Task.FromCanceled<string>(new CancellationToken(true)),
            _ => throw new Exception("must not apply"));
        command.Execute(null);
        Assert.True(SpinWait.SpinUntil(() => { _helper.Events.Tick(); return !command.IsExecuting; }, 5000));
        Assert.True(command.WasCancelled);
        Assert.Null(command.LastError);
    }

    [Fact]
    public void LauncherRefusesForeignParentThenProtectsDraftOnReopen()
    {
        var gesture = new Mikew.NestCore.Integrations.Gmcm.GmcmActionGesture();
        bool dirty = true;
        int guards = 0;
        _host.RebuildLayout(l => l.Menu("editor", b => b.View("editor")
            .ConfigureController((c, _) => c.CanClose = () => { guards++; return !dirty; })));
        using var host = _host.CreateMenuHost();
        var parent = new StardewValley.Menus.IClickableMenu();
        Game.activeClickableMenu = parent;
        gesture.Press(1, true);
        gesture.Release(1, true);
        Assert.False(gesture.TakePending(host.CanOpenAsActiveMenu("editor")));
        Assert.Same(parent, Game.activeClickableMenu);
        Assert.Empty(_host.Integration.Controllers);
        Game.activeClickableMenu = null;
        gesture.Press(1, true);
        gesture.Press(1, true);
        gesture.Release(1, true);
        Assert.True(gesture.TakePending(host.CanOpenAsActiveMenu("editor")));
        var first = host.OpenAsActiveMenu("editor")!;
        Assert.False(gesture.TakePending(true));
        host.CloseActiveIfOwned();
        Assert.Equal(1, guards);
        Assert.Same(first.Menu, Game.activeClickableMenu);
        dirty = false;
        host.CloseActiveIfOwned();
        Assert.Equal(2, guards);
        Assert.True(first.IsDisposed);
        Assert.NotSame(first, host.OpenAsActiveMenu("editor"));
    }
}
