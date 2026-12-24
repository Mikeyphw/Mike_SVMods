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
    public record struct Rectangle(int X, int Y, int Width, int Height);
    public record struct Color(byte R, byte G, byte B, byte A = 255)
    {
        public static Color White => new(255, 255, 255);
        public static Color Red => new(255, 0, 0);
    }
}
namespace Microsoft.Xna.Framework.Graphics
{
    public class SpriteBatch
    {
        public int ImageDraws { get; private set; }
        public void Draw(Texture2D texture, Microsoft.Xna.Framework.Vector2 position,
            Microsoft.Xna.Framework.Rectangle? region, Microsoft.Xna.Framework.Color color)
        {
            if (texture.IsDisposed) throw new ObjectDisposedException(nameof(texture));
            ImageDraws++;
        }
        public void DrawString(SpriteFont font, string text, Microsoft.Xna.Framework.Vector2 position,
            Microsoft.Xna.Framework.Color color) { }
    }
    public enum SurfaceFormat { Color, Bgra5551 }
    public class GraphicsDevice { }
    public class Texture2D : IDisposable
    {
        public Texture2D() { }
        public Texture2D(GraphicsDevice device, int width, int height) => (Width, Height) = (width, height);
        public SurfaceFormat Format { get; set; }
        public Microsoft.Xna.Framework.Color[] Pixels { get; set; } = Array.Empty<Microsoft.Xna.Framework.Color>();
        public int Reads { get; private set; }
        public int Uploads { get; private set; }
        public void SetData(Microsoft.Xna.Framework.Color[] data) { Uploads++; Pixels = data.ToArray(); }
        public void GetData(int level, Microsoft.Xna.Framework.Rectangle region, Microsoft.Xna.Framework.Color[] data, int start, int count)
        {
            Reads++;
            for (int y = 0; y < region.Height; y++)
                Array.Copy(Pixels, (region.Y + y) * Width + region.X, data, start + y * region.Width, region.Width);
        }
        public void Dispose() => IsDisposed = true;
        public int Width { get; set; } = 32;
        public int Height { get; set; } = 32;
        public bool IsDisposed { get; set; }
    }
    public class SpriteFont
    {
        public int LineSpacing => 20;
        public Microsoft.Xna.Framework.Vector2 MeasureString(string text) => new(text.Length * 8, 20);
    }
}
namespace StardewValley.Menus
{
    public class ClickableComponent { }
    public class IClickableMenu
    {
        public IClickableMenu? Child { get; set; }
        public IClickableMenu? GetChildMenu() => Child;
    }
}
namespace StardewValley
{
    public sealed class FakeContent
    {
        public readonly Dictionary<string, object> Assets = new(StringComparer.Ordinal);
        public readonly List<string> Requests = new();
        public T Load<T>(string name) { Requests.Add(name); return (T)Assets[name]; }
    }
    public static class Game1
    {
        public static FakeContent content = new();
        public static (Microsoft.Xna.Framework.Graphics.GraphicsDevice GraphicsDevice, int Unused) graphics = (new(), 0);
        public const int pixelZoom = 4;
        public static Microsoft.Xna.Framework.Graphics.SpriteFont smallFont = new();
        public static Microsoft.Xna.Framework.Color textColor = new(0, 0, 0);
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
    public enum SButton { None }
    public enum LogLevel { Trace, Debug, Info, Warn, Error }
    public interface IMonitor { void Log(string message, LogLevel level); }
    public interface IModRegistry { object? GetApi(string modId); T? GetApi<T>(string modId) where T : class; }
    public interface IModHelper
    {
        Events.FakeEvents Events { get; }
        ITranslationHelper Translation => throw new NotSupportedException();
        string DirectoryPath => throw new NotSupportedException();
    }
    public static class Context
    {
        private static int _screen;
        public static HashSet<int> ActiveScreens { get; } = new() { 0 };
        public static int ScreenId { get => _screen; set { _screen = value; ActiveScreens.Add(value); } }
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
    public sealed class FakeDrawable : IViewDrawable
    {
        public Microsoft.Xna.Framework.Vector2 ActualSize { get; set; } = new(100, 50);
        public object? Context { get; set; }
        public Microsoft.Xna.Framework.Vector2? MaxSize { get; set; }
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
        public Microsoft.Xna.Framework.Vector2 CloseButtonOffset { get; set; }
        public bool CloseOnOutsideClick { get; set; }
        public string? CloseSound { get; set; }
        public float DimmingAmount { get; set; }
        public void ClearCursorAttachment() { }
        public void EnableCloseButton(Microsoft.Xna.Framework.Graphics.Texture2D? texture = null,
            Microsoft.Xna.Framework.Rectangle? sourceRect = null, float scale = 4f) { }
        public void SetCursorAttachment(Microsoft.Xna.Framework.Graphics.Texture2D texture,
            Microsoft.Xna.Framework.Rectangle? sourceRect = null, Microsoft.Xna.Framework.Point? size = null,
            Microsoft.Xna.Framework.Point? offset = null, Microsoft.Xna.Framework.Color? tint = null) { }
        public void SetGutters(int left, int top, int right = -1, int bottom = -1) { }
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

namespace StardewModdingAPI.Utilities
{
    public class KeybindList { }
    public sealed class PerScreen<T>
    {
        private readonly Func<T> _create;
        private readonly Dictionary<int, T> _values = new();
        public PerScreen(Func<T> create) => _create = create;
        public T Value
        {
            get
            {
                if (!_values.TryGetValue(StardewModdingAPI.Context.ScreenId, out var value))
                    _values.Add(StardewModdingAPI.Context.ScreenId, value = _create());
                return value;
            }
        }
        public IEnumerable<KeyValuePair<int, T>> GetActiveValues()
            => _values.Where(p => StardewModdingAPI.Context.ActiveScreens.Contains(p.Key));
        public void ResetAllScreens() => _values.Clear();
    }
}
namespace Mikew.NestCore
{
    internal static class ModEntry
    {
        public static FakeMonitor? MonitorInstance => null;
        public sealed class FakeMonitor
        {
            public void Log(string message, StardewModdingAPI.LogLevel level) { }
        }
    }
}

namespace StardewValley.GameData.Objects
{
    public class ObjectData { public string? Texture { get; set; } public int SpriteIndex { get; set; } }
}
