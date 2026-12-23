// Minimal game/API doubles for source-linked DSL lifecycle tests. Not production assemblies.
using System;
using System.Collections.Generic;

namespace Microsoft.Xna.Framework
{
    public record struct Vector2(float X, float Y)
    {
        public static Vector2 Zero => new(0, 0);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new(a.X + b.X, a.Y + b.Y);
    }
    public record struct Point(int X, int Y);
}
namespace Microsoft.Xna.Framework.Graphics { public class SpriteBatch { } }
namespace StardewValley.Menus
{
    public class IClickableMenu
    {
        public IClickableMenu? Child { get; set; }
        public IClickableMenu? GetChildMenu() => Child;
    }
}
namespace StardewValley
{
    public static class Game1
    {
        public static Menus.IClickableMenu? activeClickableMenu;
        public static bool displayHUD = true;
        public static (int Width, int Height) uiViewport = (800, 600);
    }
}
namespace StardewModdingAPI.Events
{
    public sealed class RenderedHudEventArgs : EventArgs
    {
        public Microsoft.Xna.Framework.Graphics.SpriteBatch SpriteBatch { get; } = new();
    }
    public sealed class SaveLoadedEventArgs : EventArgs { }
    public sealed class ReturnedToTitleEventArgs : EventArgs { }
    public sealed class UpdateTickedEventArgs : EventArgs { }
    public interface IGameLoopEvents
    {
        event EventHandler<SaveLoadedEventArgs>? SaveLoaded;
        event EventHandler<ReturnedToTitleEventArgs>? ReturnedToTitle;
        event EventHandler<UpdateTickedEventArgs>? UpdateTicked;
    }
    public sealed class FakeEvents : IGameLoopEvents
    {
        public FakeEvents Display => this;
        public IGameLoopEvents GameLoop => this;
        public event EventHandler<RenderedHudEventArgs>? RenderedHud;
        public event EventHandler<SaveLoadedEventArgs>? SaveLoaded;
        public event EventHandler<ReturnedToTitleEventArgs>? ReturnedToTitle;
        public event EventHandler<UpdateTickedEventArgs>? UpdateTicked;
        public int HudObservers => RenderedHud?.GetInvocationList().Length ?? 0;
        public int SessionObservers => (ReturnedToTitle?.GetInvocationList().Length ?? 0)
            + (SaveLoaded?.GetInvocationList().Length ?? 0);
        public int TickObservers => UpdateTicked?.GetInvocationList().Length ?? 0;
        public void Render() => RenderedHud?.Invoke(this, new());
        public void Title() => ReturnedToTitle?.Invoke(this, new());
        public void Load() => SaveLoaded?.Invoke(this, new());
        public void Tick() => UpdateTicked?.Invoke(this, new());
    }
}
namespace StardewModdingAPI
{
    public interface IManifest { }
    public interface IModHelper { Events.FakeEvents Events { get; } }
    public static class Context
    {
        public static int ScreenId { get; set; }
        public static bool IsWorldReady { get; set; } = true;
        public static bool IsPlayerFree { get; set; } = true;
    }
    public sealed class FakeHelper : IModHelper, IManifest
    {
        public Events.FakeEvents Events { get; } = new();
    }
}
namespace StardewUI.Framework
{
    public interface IViewDrawable : IDisposable
    {
        Microsoft.Xna.Framework.Vector2 ActualSize { get; }
        void Draw(Microsoft.Xna.Framework.Graphics.SpriteBatch batch, Microsoft.Xna.Framework.Vector2 position);
    }
    public interface IMenuController : IDisposable
    {
        event Action? Closing;
        event Action? Closed;
        Func<bool>? CanClose { get; set; }
        Action? CloseAction { get; set; }
        Func<Microsoft.Xna.Framework.Point>? PositionSelector { get; set; }
        StardewValley.Menus.IClickableMenu Menu { get; }
        void Close();
    }
    public sealed class FakeDrawable : IViewDrawable
    {
        public Microsoft.Xna.Framework.Vector2 ActualSize { get; set; } = new(100, 50);
        public Microsoft.Xna.Framework.Vector2 LastPosition;
        public int DrawCount, DisposeCount;
        public Action? OnDispose;
        public void Draw(Microsoft.Xna.Framework.Graphics.SpriteBatch batch, Microsoft.Xna.Framework.Vector2 position)
        { DrawCount++; LastPosition = position; }
        public void Dispose() { DisposeCount++; OnDispose?.Invoke(); }
    }
    public sealed class FakeController : IMenuController
    {
        public event Action? Closing;
        public event Action? Closed;
        public Func<bool>? CanClose { get; set; }
        public Action? CloseAction { get; set; }
        public Func<Microsoft.Xna.Framework.Point>? PositionSelector { get; set; }
        public StardewValley.Menus.IClickableMenu Menu { get; } = new();
        private readonly bool _hudBefore = StardewValley.Game1.displayHUD;
        public FakeController() => StardewValley.Game1.displayHUD = false;
        public int Disposals;
        public bool ViewDisposed;
        public int Observers => (Closing?.GetInvocationList().Length ?? 0) + (Closed?.GetInvocationList().Length ?? 0);
        public void Close()
        {
            if (CanClose?.Invoke() == false) return;
            if (CloseAction is not null) { CloseAction(); return; }
            Closing?.Invoke();
            if (ReferenceEquals(StardewValley.Game1.activeClickableMenu, Menu))
                StardewValley.Game1.activeClickableMenu = null;
            Dispose();
        }
        public void Dispose()
        {
            if (Disposals != 0) return;
            Disposals++;
            StardewValley.Game1.displayHUD = _hudBefore;
            Closed?.Invoke(); // matches upstream: view is still alive here
            ViewDisposed = true;
        }
    }
}
namespace Mikew.NestCore.Integrations.StardewUI
{
    public sealed class StardewUiAssetsOptions { }
    public sealed class StardewUiIntegration
    {
        public const string DefaultStardewUiModId = "test";
        public static StardewUiIntegration? TryCreate(StardewModdingAPI.IModHelper helper,
            StardewModdingAPI.IManifest manifest, string id) => new();
        public List<global::StardewUI.Framework.FakeController> Controllers { get; } = new();
        public List<global::StardewUI.Framework.FakeDrawable> Drawables { get; } = new();
        public bool FailRegistration { get; set; }
        public void RegisterAssets(StardewUiAssetsOptions? options)
        {
            if (FailRegistration) throw new InvalidOperationException("Registration failed");
        }
        public void PreloadAssetsOnce() { }
        public void PreloadModels(Type[] types) { }
        public global::StardewUI.Framework.IMenuController CreateMenuController(string name, object? context)
        {
            var controller = new global::StardewUI.Framework.FakeController();
            Controllers.Add(controller);
            return controller;
        }
        public global::StardewUI.Framework.IViewDrawable CreateHudDrawable(string name, object? context,
            Microsoft.Xna.Framework.Vector2? max)
        {
            var drawable = new global::StardewUI.Framework.FakeDrawable();
            Drawables.Add(drawable);
            return drawable;
        }
    }
}
