// FILE: NestCore/Integrations/StardewUI/StardewUiIntegration.cs
using Mikew.NestCore.Helpers.Content;
using System;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Mikew.NestCore.Integrations.Compatibility;
using StardewModdingAPI;
using StardewUI.Framework;
using StardewValley.Menus;

namespace Mikew.NestCore.Integrations.StardewUI;

/// <summary>
/// Facade over StardewUI's <see cref="IViewEngine"/>:
/// - safe API discovery;
/// - convention-based asset registration (views/sprites/custom data);
/// - convenience helpers for creating menus/HUD drawables by short view name.
/// </summary>
public sealed class StardewUiIntegration
{
    public const string DefaultStardewUiModId = "focustense.StardewUI";

    private readonly IManifest _manifest;
    private readonly IStardewUiCoreApi _core;
    private readonly IStardewUiMarkupApi? _markup;
    private readonly IStardewUiCustomDataApi? _customData;
    private readonly IStardewUiAssetPreloadApi? _assetPreload;
    private readonly IStardewUiModelPreloadApi? _modelPreload;
#if NEST_DEV
    private readonly IStardewUiHotReloadApi? _hotReload;
#endif
    private readonly string _modDirectory;
    private readonly AssetRegistrationLedger _ledger;
    private static readonly Dictionary<(string Mod, string Directory, string Provider), AssetRegistrationLedger> Ledgers = new();

    private StardewUiIntegration(IManifest manifest, IStardewUiCoreApi core, IModRegistry registry,
        OptionalApiDiscovery discovery, string directory, string provider)
    {
        _manifest = manifest;
        _core = core;
        Engine = discovery.Get(() => registry.GetApi<IViewEngine>(provider));
        _markup = discovery.Get(() => registry.GetApi<IStardewUiMarkupApi>(provider));
        _customData = discovery.Get(() => registry.GetApi<IStardewUiCustomDataApi>(provider));
        _assetPreload = discovery.Get(() => registry.GetApi<IStardewUiAssetPreloadApi>(provider));
        _modelPreload = discovery.Get(() => registry.GetApi<IStardewUiModelPreloadApi>(provider));
#if NEST_DEV
        _hotReload = discovery.Get(() => registry.GetApi<IStardewUiHotReloadApi>(provider));
#endif
        _modDirectory = CanonicalDirectory(directory);
        var key = (manifest.UniqueID.ToUpperInvariant(),
            OperatingSystem.IsWindows() ? _modDirectory.ToUpperInvariant() : _modDirectory,
            provider.ToUpperInvariant());
        if (!Ledgers.TryGetValue(key, out var ledger))
            Ledgers.Add(key, ledger = new AssetRegistrationLedger());
        _ledger = ledger;

        ViewsPrefix = $"Mods/{manifest.UniqueID}/Views";
        SpritesPrefix = $"Mods/{manifest.UniqueID}/Sprites";
        CustomDataPrefix = $"Mods/{manifest.UniqueID}";
    }

    /// <summary>Full compatibility API, when all of its methods are available.</summary>
    public IViewEngine? Engine { get; }
    public bool SupportsMarkup => _markup is not null;
    public bool SupportsCustomData => _customData is not null;
    public bool SupportsAssetPreload => _assetPreload is not null;
    public bool SupportsModelPreload => _modelPreload is not null;
#if NEST_DEV
    public bool SupportsHotReload => _hotReload is not null;
#endif

    /// <summary>Resolved view asset-name prefix, e.g. Mods/MyMod/Views.</summary>
    public string ViewsPrefix { get; private set; }

    /// <summary>Resolved sprite asset-name prefix, e.g. Mods/MyMod/Sprites.</summary>
    public string SpritesPrefix { get; private set; }

    /// <summary>Resolved custom data asset-name prefix, e.g. Mods/MyMod.</summary>
    public string CustomDataPrefix { get; private set; }

    /// <summary>
    /// Try to create a StardewUI integration for this mod. Returns null if StardewUI isn't installed.
    /// </summary>
    public static StardewUiIntegration? TryCreate(
        IModHelper helper,
        IManifest manifest,
        string stardewUiModId = DefaultStardewUiModId)
    {
        var discovery = new OptionalApiDiscovery($"{manifest.UniqueID}/{stardewUiModId}",
            message => ModEntry.MonitorInstance?.Log(message, LogLevel.Debug));
        var core = discovery.Get(() => helper.ModRegistry.GetApi<IStardewUiCoreApi>(stardewUiModId));
        return core is null ? null : new StardewUiIntegration(manifest, core, helper.ModRegistry,
            discovery, helper.DirectoryPath, stardewUiModId);
    }

    /// <summary>
    /// Registers view/sprite/custom-data directories using conventions.
    /// Repeated identical mappings are no-ops; conflicting mappings require restart.
    /// </summary>
    public void RegisterAssets(StardewUiAssetsOptions? options = null)
    {
        options ??= new StardewUiAssetsOptions();

        string views = Prefix(options.ViewsPrefix ?? $"Mods/{_manifest.UniqueID}/Views");
        string sprites = Prefix(options.SpritesPrefix ?? $"Mods/{_manifest.UniqueID}/Sprites");
        string custom = Prefix(options.CustomDataPrefix ?? $"Mods/{_manifest.UniqueID}");
        var mappings = new List<AssetRegistrationLedger.Mapping>();
        Add("views", views, options.ViewsDir, required: true);
        Add("sprites", sprites, options.SpritesDir, required: false);
        Add("data", custom, options.CustomDataDir, required: false);
        if (_customData is null && mappings.Any(mapping => mapping.Kind == "data"))
            throw new NotSupportedException("This StardewUI version does not support custom data registration.");
        try
        {
            _ledger.Register(mappings, mapping =>
            {
                var relative = Path.GetRelativePath(_modDirectory, mapping.Directory);
                switch (mapping.Kind)
                {
                    case "views": _core.RegisterViews(mapping.Prefix, relative); break;
                    case "sprites": _core.RegisterSprites(mapping.Prefix, relative); break;
                    case "data": _customData!.RegisterCustomData(mapping.Prefix, relative); break;
                }
            });
        }
        catch (Exception ex)
        {
            ModEntry.MonitorInstance?.Log($"StardewUI asset registration refused: {ex.Message}", LogLevel.Warn);
            throw;
        }
        ViewsPrefix = _ledger.RegisteredPrefix("views", views);
        SpritesPrefix = _ledger.RegisteredPrefix("sprites", sprites);
        CustomDataPrefix = _ledger.RegisteredPrefix("data", custom);

        void Add(string kind, string prefix, string? directory, bool required)
        {
            if (string.IsNullOrWhiteSpace(directory) && !required) return;
            if (!AssetPathPolicy.TryNormalize(directory, out var relative))
                throw new ArgumentException($"Invalid mod-relative StardewUI {kind} directory.");
            var resolved = AssetPathPolicy.ResolveExisting(_modDirectory, relative, directory: true);
            if (resolved is null)
            {
                // An explicit existing but unsafe/ambiguous directory must not be silently accepted.
                if (required || Directory.Exists(Path.Combine(_modDirectory, relative)) ||
                    File.Exists(Path.Combine(_modDirectory, relative)))
                    throw new DirectoryNotFoundException($"Missing, unsafe or ambiguous StardewUI {kind} directory: {directory}");
                return;
            }
            var path = Path.GetFullPath(Path.Combine(_modDirectory, resolved));
            mappings.Add(new(kind, prefix, path));
        }
    }

    private static string Prefix(string prefix)
    {
        if (!AssetPathPolicy.TryNormalize(prefix, out var value))
            throw new ArgumentException("Invalid StardewUI asset prefix.");
        return value;
    }

    private static string CanonicalDirectory(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        var current = root;
        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            var next = new DirectoryInfo(Path.Combine(current, part));
            current = next.Exists && next.LinkTarget is not null
                ? next.ResolveLinkTarget(true)!.FullName : next.FullName;
        }
        return Path.TrimEndingDirectorySeparator(current);
    }

#if NEST_DEV
    /// <summary>
    /// Enables StardewUI hot reloading. Dev-only: do not ship in Release builds.
    /// </summary>
    public void EnableHotReloading(string? sourceDirectory = null)
        => _hotReload?.EnableHotReloading(sourceDirectory);

    /// <summary>
    /// Dev-only convenience wrapper that attempts to auto-detect a project directory for source-sync hot reload.
    /// </summary>
    public void EnableHotReloadingWithSourceSync([CallerFilePath] string? callerFilePath = null)
        => _hotReload?.EnableHotReloading(FindProjectDirectory(callerFilePath));

    private static string? FindProjectDirectory(string? sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath))
            return null;

        for (var dir = Directory.GetParent(sourceFilePath); dir is not null; dir = dir.Parent)
        {
            foreach (var _ in dir.EnumerateFiles("*.csproj"))
                return dir.FullName;
        }

        return null;
    }
#endif

    /// <summary>
    /// Begins preloading assets in the background.
    /// Must not be called more than once per mod.
    /// </summary>
    public void PreloadAssetsOnce()
    {
        if (_assetPreload is not null) _ledger.PreloadAssets(_assetPreload.PreloadAssets);
    }

    /// <summary>Preloads only new reflection model types.</summary>
    public void PreloadModels(params Type[] types)
        {
        if (_modelPreload is not null) _ledger.PreloadModels(types, _modelPreload.PreloadModels);
    }

    /// <summary>Builds a fully-qualified view asset name from a short view name.</summary>
    public string GetViewAssetName(string viewName)
        => QualifyAsset(ViewsPrefix, viewName, ".sml");

    /// <summary>Creates a Stardew menu from a registered view asset (short view name).</summary>
    public IClickableMenu CreateMenu(string viewName, object? context = null)
        => _core.CreateMenuFromAsset(GetViewAssetName(viewName), context);

    /// <summary>Creates a menu controller from a registered view asset (short view name).</summary>
    public IMenuController CreateMenuController(string viewName, object? context = null)
        => _core.CreateMenuControllerFromAsset(GetViewAssetName(viewName), context);

    /// <summary>
    /// Creates a HUD drawable from a registered view asset (short view name).
    /// Caller owns disposal.
    /// </summary>
    public IViewDrawable CreateHudDrawable(string viewName, object? context = null, Vector2? maxSize = null)
    {
        var drawable = _core.CreateDrawableFromAsset(GetViewAssetName(viewName));
        try
        {
            drawable.Context = context;
            drawable.MaxSize = maxSize;
            return drawable;
        }
        catch
        {
            Dsl.StardewUiCleanup.Run(drawable.Dispose);
            throw;
        }
    }

    /// <summary>
    /// Creates a menu from inline StarML markup.
    /// </summary>
    /// <param name="markup">The StarML markup.</param>
    /// <param name="context">Optional binding context.</param>
    /// <returns>The created menu.</returns>
    public IClickableMenu CreateMenuFromMarkup(string markup, object? context = null)
        => (_markup ?? throw new NotSupportedException("StardewUI markup API unavailable.")).CreateMenuFromMarkup(markup, context);

    /// <summary>
    /// Creates a menu controller from inline StarML markup.
    /// </summary>
    /// <param name="markup">The StarML markup.</param>
    /// <param name="context">Optional binding context.</param>
    /// <returns>The created controller.</returns>
    public IMenuController CreateMenuControllerFromMarkup(string markup, object? context = null)
        => (_markup ?? throw new NotSupportedException("StardewUI markup API unavailable.")).CreateMenuControllerFromMarkup(markup, context);

    /// <summary>
    /// Creates a HUD drawable from inline StarML markup.
    /// </summary>
    /// <param name="markup">The StarML markup.</param>
    /// <param name="context">Optional binding context.</param>
    /// <param name="maxSize">Optional maximum size constraint.</param>
    /// <returns>The created drawable.</returns>
    public IViewDrawable CreateHudDrawableFromMarkup(string markup, object? context = null, Vector2? maxSize = null)
    {
        var drawable = (_markup ?? throw new NotSupportedException("StardewUI markup API unavailable.")).CreateDrawableFromMarkup(markup);
        try
        {
            drawable.Context = context;
            drawable.MaxSize = maxSize;
            return drawable;
        }
        catch
        {
            Dsl.StardewUiCleanup.Run(drawable.Dispose);
            throw;
        }
    }

    private static string QualifyAsset(string prefix, string name, string stripExtension)
    {
        if (!AssetPathPolicy.TryNormalize(name, out var normalized))
            throw new ArgumentException("Invalid StardewUI view asset name.", nameof(name));
        if (normalized.EndsWith(stripExtension, StringComparison.OrdinalIgnoreCase))
            normalized = normalized[..^stripExtension.Length];

        if (!AssetPathPolicy.TryNormalize(normalized, out var stripped))
            throw new ArgumentException("Invalid StardewUI view asset name.", nameof(name));
        normalized = stripped;
        return normalized.StartsWith("Mods/", StringComparison.OrdinalIgnoreCase)
            ? normalized
            : $"{prefix}/{normalized}";
    }
}
