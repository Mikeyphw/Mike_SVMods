// FILE: NestCore/Integrations/StardewUI/Dsl/StardewUiHost.cs
// Main entry point for StardewUI DSL - provides GMCM-like experience for StardewUI.

using System;
using System.IO;
using Mikew.NestCore.Helpers.UI;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewUI.Framework;
using StardewValley.Menus;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>
/// Host for StardewUI DSL providing GMCM-like experience.
/// </summary>
public sealed class StardewUiHost
{
    private readonly IModHelper _helper;
    private readonly StardewUiIntegration _integration;
    private StardewUiLayout _layout = new();
    private bool _rebuilding;
    /// <summary>Increments only after a complete layout is published. Existing handles retain their original generation.</summary>
    public long LayoutGeneration { get; private set; }

    private StardewUiHost(IModHelper helper, StardewUiIntegration integration)
    {
        _helper = helper ?? throw new ArgumentNullException(nameof(helper));
        _integration = integration ?? throw new ArgumentNullException(nameof(integration));
    }

    /// <summary>
    /// The underlying StardewUI integration.
    /// </summary>
    public StardewUiIntegration Integration => _integration;

    /// <summary>
    /// Tries to create a StardewUI host for the given mod.
    /// Returns null if StardewUI isn't installed.
    /// </summary>
    public static StardewUiHost? TryCreate(
        IModHelper helper,
        IManifest manifest,
        string stardewUiModId = StardewUiIntegration.DefaultStardewUiModId)
    {
        var integration = StardewUiIntegration.TryCreate(helper, manifest, stardewUiModId);
        return integration is null ? null : new StardewUiHost(helper, integration);
    }

    /// <summary>
    /// Registers assets and optionally preloads them.
    /// </summary>
    /// <param name="options">Asset registration options.</param>
    /// <param name="preloadAssetsOnce">Whether to preload assets after registration.</param>
    /// <param name="preloadModels">Model types to preload for reflection.</param>
    public void RegisterAssets(StardewUiAssetsOptions? options = null, bool preloadAssetsOnce = false, params Type[] preloadModels)
    {
        _integration.RegisterAssets(options);

        if (preloadAssetsOnce)
        {
            _integration.PreloadAssetsOnce();
        }

        if (preloadModels.Length > 0)
        {
            _integration.PreloadModels(preloadModels);
        }
    }

    /// <summary>
    /// Rebuilds the layout with the given definition.
    /// </summary>
    /// <param name="define">Action to define the layout.</param>
    /// <param name="assets">Optional asset options.</param>
    /// <param name="preloadAssetsOnce">Whether to preload assets.</param>
    /// <param name="preloadModels">Models to preload.</param>
    public void RebuildLayout(
        Action<StardewUiLayout> define,
        StardewUiAssetsOptions? assets = null,
        bool preloadAssetsOnce = false,
        params Type[] preloadModels)
    {
        if (_rebuilding) throw new InvalidOperationException("StardewUI layout rebuild is already in progress.");
        _rebuilding = true;
        try
        {
            var candidate = new StardewUiLayout();
            define(candidate);
            candidate.ValidateAndFreeze();
            RegisterAssets(assets, preloadAssetsOnce, preloadModels);
            _layout = candidate;
            LayoutGeneration++;
        }
        finally { _rebuilding = false; }
    }

    /// <summary>
    /// Creates a menu from a registered view.
    /// </summary>
    /// <param name="menuId">The menu ID as defined in the layout.</param>
    /// <returns>The created menu, or null if not found.</returns>
    public IClickableMenu? CreateMenu(string menuId)
        => CreateMenuController(menuId)?.Menu;

    /// <summary>Creates the same configured controller used by managed and plain menus.</summary>
    public IMenuController? CreateMenuController(string menuId)
        => CreateManagedMenu(menuId)?.Controller;

    internal StardewUiMenuHandle? CreateManagedMenu(string menuId,
        Action<StardewUiMenuHandle>? onDisposed = null, object? request = null)
    {
        if (!_layout.TryGetMenu(menuId, out var builderAction) || builderAction is null)
            return null;

        var builder = new StardewUiMenuBuilder();
        builderAction(builder);
        if (builder.ViewName is null)
            throw new InvalidOperationException($"Menu '{menuId}' must have a view specified.");

        IDisposable? owner = null;
        IMenuController? controller = null;
        StardewUiMenuHandle? handle = null;
        var session = new UiDispatchSession(_helper.Events.GameLoop);
        try
        {
            var launch = new StardewUiLaunch(request, session);
            var context = builder.ContextProvider?.Invoke(launch);
            if (!session.IsOwner) { session.Dispose(); return null; }
            owner = builder.ResourceOwner?.Invoke(launch, context);
            if (!session.IsOwner) { session.Dispose(); StardewUiCleanup.Run(() => owner?.Dispose()); return null; }
            controller = _integration.CreateMenuController(builder.ViewName, context);
            handle = new StardewUiMenuHandle(controller, builder.OnClosingCallback,
                builder.OnClosedCallback, owner, session, AfterViewDisposed, onDisposed);
            owner = null; // ownership transferred to handle
            handle.BindSession(_helper.Events.GameLoop);
            if (session.IsOwner)
            {
                builder.ControllerConfig?.Invoke(controller, context);
                var canClose = controller.CanClose;
                controller.CanClose = () => session.IsOwner && (canClose?.Invoke() ?? true);
            }
            if (!session.IsOwner) handle.Dispose();
            return handle.IsDisposed ? null : handle;
        }
        catch
        {
            if (handle is not null)
                StardewUiCleanup.Run(handle.Dispose);
            else
            {
                session.Dispose();
                StardewUiCleanup.Run(() => controller?.Dispose());
                StardewUiCleanup.Run(() => owner?.Dispose());
            }
            throw;
        }
    }

    // Upstream ViewMenu.Dispose raises Closed BEFORE releasing the view.
    // A one-shot next-tick release keeps resources alive until that call unwinds.
    private void AfterViewDisposed(Action release)
    {
        void OnTick(object? sender, UpdateTickedEventArgs e)
        {
            _helper.Events.GameLoop.UpdateTicked -= OnTick;
            StardewUiCleanup.Run(release);
        }
        _helper.Events.GameLoop.UpdateTicked += OnTick;
    }

    /// <summary>
    /// Creates a HUD drawable from a registered view.
    /// </summary>
    /// <param name="hudId">The HUD ID as defined in the layout.</param>
    /// <returns>The created drawable, or null if not found.</returns>
    public IViewDrawable? CreateHud(string hudId, object? request = null)
    {
        if (!_layout.TryGetHud(hudId, out var builderAction))
            return null;
        if (builderAction is null)
            return null;

        var builder = new StardewUiHudBuilder();
        builderAction(builder);

        if (builder.ViewName is null)
            throw new InvalidOperationException($"HUD '{hudId}' must have a view specified.");

        var session = new UiDispatchSession(_helper.Events.GameLoop);
        IViewDrawable? drawable = null;
        try
        {
            var context = builder.ContextProvider?.Invoke(new(request, session));
            if (!session.IsOwner) { session.Dispose(); return null; }
            drawable = _integration.CreateHudDrawable(builder.ViewName, context, builder.MaxSizeProvider?.Invoke());
            if (!session.IsOwner) { session.Dispose(); drawable.Dispose(); return null; }
            return new ScreenHudDrawable(drawable, session);
        }
        catch
        {
            session.Dispose();
            StardewUiCleanup.Run(() => drawable?.Dispose());
            throw;
        }
    }

    /// <summary>
    /// Creates a HUD host for managing HUD drawables with event wiring.
    /// </summary>
    /// <returns>A new HUD host instance.</returns>
    /// <remarks>
    /// The caller is responsible for disposing the returned host when no longer needed.
    /// </remarks>
    public StardewUiHudHost CreateHudHost()
    {
        return new StardewUiHudHost(_helper, this);
    }

    /// <summary>
    /// Creates a HUD host for managing HUD drawables with event wiring.
    /// </summary>
    /// <param name="helper">SMAPI helper for event wiring.</param>
    /// <returns>A new HUD host instance.</returns>
    /// <remarks>
    /// The caller is responsible for disposing the returned host when no longer needed.
    /// </remarks>
    public StardewUiHudHost CreateHudHost(IModHelper helper)
    {
        return new StardewUiHudHost(helper, this);
    }

    /// <summary>
    /// Creates a menu host for managing menu controllers with lifecycle management.
    /// </summary>
    /// <returns>A new menu host instance.</returns>
    /// <remarks>
    /// The caller is responsible for disposing the returned host when no longer needed.
    /// </remarks>
    public StardewUiMenuHost CreateMenuHost()
    {
        return new StardewUiMenuHost(this, _helper.Events.GameLoop);
    }

#if NEST_DEV
    /// <summary>
    /// Enables hot reloading. Dev-only: do not ship in Release builds.
    /// </summary>
    public void EnableHotReloading(string? sourceDirectory = null)
        => _integration.EnableHotReloading(sourceDirectory);

    /// <summary>
    /// Dev-only convenience wrapper that attempts to auto-detect a project directory for source-sync hot reload.
    /// </summary>
    public void EnableHotReloadingWithSourceSync([CallerFilePath] string? callerFilePath = null)
        => _integration.EnableHotReloadingWithSourceSync(callerFilePath);
#endif
}
