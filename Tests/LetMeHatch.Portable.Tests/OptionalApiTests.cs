using System.Reflection;
using Mikew.NestCore.Framework;
using Mikew.NestCore.Integrations.Compatibility;
using Xunit;
using Api = StardewModdingAPI;
using Xna = Microsoft.Xna.Framework;
using Ui = StardewUI.Framework;

public sealed class OptionalApiTests
{
    public class Recorder : DispatchProxy
    {
        public List<MethodInfo> Calls { get; } = new();
        public object?[]? LastArguments { get; private set; }
        public bool Fail { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Calls.Add(targetMethod!);
            LastArguments = args;
            if (Fail) throw new InvalidOperationException("provider failed");
            return targetMethod!.ReturnType == typeof(bool) ? false : null;
        }
    }

    private sealed class Registry : Api.IModRegistry
    {
        private readonly Dictionary<Type, object> _apis = new();
        public HashSet<Type> FailBindings { get; } = new();
        public List<Type> Probes { get; } = new();
        public object? RawApi { get; set; }
        public object? GetApi(string modId) => RawApi;

        public Recorder Add<T>() where T : class
        {
            var proxy = DispatchProxy.Create<T, Recorder>();
            _apis.Add(typeof(T), proxy);
            return (Recorder)(object)proxy;
        }

        public T? GetApi<T>(string modId) where T : class
        {
            Probes.Add(typeof(T));
            if (FailBindings.Contains(typeof(T))) throw new InvalidOperationException("proxy incompatible");
            return _apis.TryGetValue(typeof(T), out var api) ? (T)api : null;
        }
    }

    private static OptionalApiDiscovery Discovery(List<string>? logs = null)
        => new(Guid.NewGuid().ToString(), message => logs?.Add(message));

    [Fact]
    public void MissingCoreDoesNotProbeOptionalGmcm()
    {
        var registry = new Registry();
        Assert.Null(GmcmApiBindings.Discover(registry, "gmcm", Discovery()).Core);
        Assert.Equal(new[] { typeof(IGmcmCoreApi) }, registry.Probes);
    }

    [Fact]
    public void GmcmCoreSurvivesFullMirrorAndOptionalFailures()
    {
        var registry = new Registry();
        registry.Add<IGmcmCoreApi>();
        registry.FailBindings.Add(typeof(IGenericModConfigMenuApi));
        registry.FailBindings.Add(typeof(IGmcmChildMenuApi));
        var bindings = GmcmApiBindings.Discover(registry, "gmcm", Discovery());
        Assert.NotNull(bindings.Core);
        Assert.Null(bindings.Raw);
        Assert.Null(bindings.Child);
        Assert.False(bindings.HasComplex);
        Assert.False(bindings.TryGetCurrentMenu(out _, out _));
    }

    [Fact]
    public void ModernComplexPreferredAndFailureDoesNotAppendFallback()
    {
        var registry = new Registry();
        registry.Add<IGmcmCoreApi>();
        var modern = registry.Add<IGmcmGamepadActionApi>();
        registry.RawApi = modern;
        var released = registry.Add<IGmcmLegacyComplexApi>();
        var bindings = GmcmApiBindings.Discover(registry, "gmcm", Discovery());
        var manifest = new Api.FakeHelper();
        Assert.True(bindings.RegisterComplex(manifest, () => "test", (_, _) => { }, fieldId: "stable"));
        Assert.Equal("stable", modern.LastArguments![^1]);
        modern.Fail = true;
        Assert.Throws<InvalidOperationException>(() => bindings.RegisterComplex(manifest, () => "test", (_, _) => { }));
        Assert.Empty(released.Calls);
    }

    [Fact]
    public void ReleasedComplexPreservesCallbacksAndFieldIdentity()
    {
        var registry = new Registry();
        registry.Add<IGmcmCoreApi>();
        var released = registry.Add<IGmcmLegacyComplexApi>();
        registry.RawApi = released;
        registry.FailBindings.Add(typeof(IGmcmGamepadActionApi));
        var bindings = GmcmApiBindings.Discover(registry, "gmcm", Discovery());
        Assert.DoesNotContain(typeof(IGmcmGamepadActionApi), registry.Probes);
        Action close = () => { };
        Assert.False(bindings.RegisterComplex(new Api.FakeHelper(), () => "test", (_, _) => { }, beforeMenuClosed: close, fieldId: "stable"));
        Assert.Same(close, released.LastArguments![9]);
        Assert.Equal("stable", released.LastArguments[^1]);
    }

    private sealed class WrongSignatureProvider
    {
        public void AddComplexOptionWithGamepadSupport() { }
    }

    [Fact]
    public void GamepadMethodNameAloneDoesNotPermitProxyBinding()
    {
        var registry = new Registry { RawApi = new WrongSignatureProvider() };
        registry.Add<IGmcmCoreApi>();
        registry.FailBindings.Add(typeof(IGmcmGamepadActionApi));
        Assert.Null(GmcmApiBindings.Discover(registry, "gmcm", Discovery()).Gamepad);
        Assert.DoesNotContain(typeof(IGmcmGamepadActionApi), registry.Probes);
    }

    [Fact]
    public void ReadFailureFencesCapabilityAndChildNeverSubstitutesTopLevel()
    {
        var registry = new Registry();
        registry.Add<IGmcmCoreApi>();
        var current = registry.Add<IGmcmCurrentMenuApi>();
        current.Fail = true;
        var top = registry.Add<IGmcmOpenMenuApi>();
        var bindings = GmcmApiBindings.Discover(registry, "gmcm", Discovery());
        Assert.False(bindings.TryGetCurrentMenu(out _, out _));
        Assert.False(bindings.TryGetCurrentMenu(out _, out _));
        Assert.Single(current.Calls);
        bindings.OpenMenu(new Api.FakeHelper(), child: true);
        Assert.Empty(top.Calls);
    }

    [Fact]
    public void OlderOptionsColorStillWorksWithIndependentImageApi()
    {
        var registry = new Registry();
        var legacy = registry.Add<IGmcmOptionsLegacyColorApi>();
        registry.Add<IGmcmOptionsImageChoicesApi>();
        var options = GmcmOptionsBindings.Discover(registry, "options", Discovery());
        Assert.True(options.HasAny);
        Assert.Null(options.Color);
        Assert.NotNull(options.ImageChoices);
        Assert.Null(options.ImageIndex);
        options.LegacyColor!(new Api.FakeHelper(), () => new Xna.Color(1, 2, 3), _ => { },
            () => "color", showAlpha: false, fieldId: "color-field");
        Assert.False((bool)legacy.LastArguments![5]!);
        Assert.Equal("color-field", legacy.LastArguments[^1]);
    }

    [Fact]
    public void ModernOptionsColorReceivesSwatchAndNeverBindsLegacyColor()
    {
        var registry = new Registry();
        var modern = registry.Add<IGmcmOptionsColorApi>();
        var options = GmcmOptionsBindings.Discover(registry, "options", Discovery());
        Action<Microsoft.Xna.Framework.Graphics.SpriteBatch, int, int, Xna.Color> swatch = (_, _, _, _) => { };
        options.Color!(new Api.FakeHelper(), () => default, _ => { }, () => "color", drawSample: swatch);
        Assert.Same(swatch, modern.LastArguments![^1]);
        Assert.DoesNotContain(typeof(IGmcmOptionsLegacyColorApi), registry.Probes);
    }

    [Fact]
    public void DiscoveryLogsOnceAndStardewCoreDoesNotRequirePreload()
    {
        var registry = new Registry();
        var core = registry.Add<Ui.IStardewUiCoreApi>();
        var logs = new List<string>();
        var discovery = Discovery(logs);
        Assert.Null(discovery.Get(() => registry.GetApi<Ui.IStardewUiAssetPreloadApi>("ui")));
        Assert.Null(discovery.Get(() => registry.GetApi<Ui.IStardewUiAssetPreloadApi>("ui")));
        Assert.Single(logs);
        discovery.Get(() => registry.GetApi<Ui.IStardewUiCoreApi>("ui"))!.RegisterViews("Mods/Test/Views", "assets/views");
        Assert.Single(core.Calls);
    }

    [Fact]
    public void SwatchFactoryBindsIndependentlyAndReceivesCustomDelegates()
    {
        var registry = new Registry();
        var swatch = registry.Add<IGmcmOptionsSwatchApi>();
        var bindings = GmcmOptionsBindings.Discover(registry, "options", Discovery());
        Assert.Null(bindings.Color);
        Assert.NotNull(bindings.Swatch);
        Action<Microsoft.Xna.Framework.Graphics.SpriteBatch, Xna.Rectangle> background = (_, _) => { };
        Action<Microsoft.Xna.Framework.Graphics.SpriteBatch, Xna.Rectangle, Xna.Color> foreground = (_, _, _) => { };
        // This proxy records the calls (does not render or supply an actual drawer).
        bindings.Swatch!(background, foreground);
        Assert.Same(background, swatch.LastArguments![0]);
        Assert.Same(foreground, swatch.LastArguments[1]);
    }
}
