using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Integrations.Compatibility;
using StardewModdingAPI;
using StardewValley.Menus;

namespace Mikew.NestCore.Framework;

internal sealed class GmcmApiBindings
{
    public IGmcmCoreApi? Core { get; init; }
    public IGenericModConfigMenuApi? Raw { get; init; }
    public IGenericModConfigMenuApiWithObsoleteMethods? Legacy { get; init; }
    public IGmcmGamepadActionApi? Gamepad { get; init; }
    public IGmcmLegacyComplexApi? ReleasedComplex { get; init; }
    public IGmcmCurrentMenuApi? Current { get; private set; }
    public IGmcmOpenMenuApi? Open { get; init; }
    public IGmcmChildMenuApi? Child { get; init; }
    public IGmcmSubHeaderApi? SubHeader { get; init; }
    public IGmcmTitleScopeApi? TitleScope { get; init; }
    public IGmcmFieldChangedApi? FieldChanged { get; init; }
    private OptionalApiDiscovery? Diagnostics { get; init; }
    public bool HasComplex => Gamepad is not null || ReleasedComplex is not null;

    public static GmcmApiBindings FromFull(IGenericModConfigMenuApi? api) => new()
    {
        Core = api, Raw = api, Legacy = api, ReleasedComplex = api, Current = api,
        Gamepad = api as IGmcmGamepadActionApi,
        Open = api, Child = api, SubHeader = api, TitleScope = api, FieldChanged = api,
        Diagnostics = new OptionalApiDiscovery("GMCM supplied API", message =>
            ModEntry.MonitorInstance?.Log(message, LogLevel.Debug))
    };

    public static GmcmApiBindings Discover(IModRegistry registry, string modId, OptionalApiDiscovery discovery)
    {
        var core = discovery.Get(() => registry.GetApi<IGmcmCoreApi>(modId));
        if (core is null) return new();
        return new()
        {
            Core = core,
            Raw = discovery.Get(() => registry.GetApi<IGenericModConfigMenuApi>(modId)),
            Legacy = discovery.Get(() => registry.GetApi<IGenericModConfigMenuApiWithObsoleteMethods>(modId)),
            Gamepad = discovery.Get(() => SupportsGamepadAction(registry.GetApi(modId))
                ? registry.GetApi<IGmcmGamepadActionApi>(modId)
                : null),
            ReleasedComplex = discovery.Get(() => registry.GetApi<IGmcmLegacyComplexApi>(modId)),
            Current = discovery.Get(() => registry.GetApi<IGmcmCurrentMenuApi>(modId)),
            Open = discovery.Get(() => registry.GetApi<IGmcmOpenMenuApi>(modId)),
            Child = discovery.Get(() => registry.GetApi<IGmcmChildMenuApi>(modId)),
            SubHeader = discovery.Get(() => registry.GetApi<IGmcmSubHeaderApi>(modId)),
            TitleScope = discovery.Get(() => registry.GetApi<IGmcmTitleScopeApi>(modId)),
            FieldChanged = discovery.Get(() => registry.GetApi<IGmcmFieldChangedApi>(modId)),
            Diagnostics = discovery
        };
    }

    // SMAPI logs proxy construction failures before returning/throwing. Check the
    // actual provider first so released GMCM builds never get an unsupported proxy request.
    private static bool SupportsGamepadAction(object? api)
    {
        if (api is null) return false;
        var contract = typeof(IGmcmGamepadActionApi).GetMethod(
            nameof(IGmcmGamepadActionApi.AddComplexOptionWithGamepadSupport))!;
        var parameters = contract.GetParameters().Select(p => p.ParameterType);
        return api.GetType().GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)
            .Any(method => method.Name == contract.Name
                && !method.ContainsGenericParameters
                && method.ReturnType == contract.ReturnType
                && method.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters));
    }

    public bool TryGetCurrentMenu(out IManifest mod, out string page)
    {
        mod = null!;
        page = null!;
        if (Current is null) return false;
        try
        {
            if (!Current.TryGetCurrentMenu(out var current, out var currentPage) || current is null)
                return false;
            mod = current;
            page = currentPage ?? "";
            return true;
        }
        catch (Exception ex)
        {
            Diagnostics?.ReportOnce(nameof(IGmcmCurrentMenuApi), $"query failed: {ex.Message}");
            Current = null; // read-only capability is now untrusted; avoid repeated draws throwing
            mod = null!;
            page = null!;
            return false;
        }
    }

    public void OpenMenu(IManifest manifest, bool child)
    {
        try
        {
            if (child) Child?.OpenModMenuAsChildMenu(manifest);
            else Open?.OpenModMenu(manifest);
        }
        catch (Exception ex)
        {
            Diagnostics?.ReportOnce(child ? nameof(IGmcmChildMenuApi) : nameof(IGmcmOpenMenuApi), $"navigation failed: {ex.Message}");
            // Never substitute a top-level open for a failed child open.
        }
    }

    /// <returns>True when the gamepad-aware API was selected.</returns>
    public bool RegisterComplex(IManifest manifest, Func<string> name, Action<SpriteBatch, Vector2> draw,
        Func<string>? tooltip = null, Action? beforeMenuOpened = null, Action? beforeSave = null,
        Action? afterSave = null, Action? beforeReset = null, Action? afterReset = null,
        Action? beforeMenuClosed = null, Func<IEnumerable<ClickableComponent>>? snapRegionsOverride = null,
        Func<bool>? snapRegionsNeedRefreshing = null, Func<int>? height = null, string? fieldId = null)
    {
        // Choose before invoking either provider. Never append a fallback after a possibly partial write.
        if (Gamepad is not null)
        {
            Gamepad.AddComplexOptionWithGamepadSupport(manifest, name, draw, tooltip, beforeMenuOpened,
                beforeSave, afterSave, beforeReset, afterReset, beforeMenuClosed, snapRegionsOverride,
                snapRegionsNeedRefreshing, usingGamepadMovement: null, height: height, fieldId: fieldId);
            return true;
        }
        ReleasedComplex?.AddComplexOption(manifest, name, draw, tooltip, beforeMenuOpened, beforeSave,
            afterSave, beforeReset, afterReset, beforeMenuClosed, height, fieldId);
        return false;
    }
}
