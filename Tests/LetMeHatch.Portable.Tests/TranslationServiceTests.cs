using System.Text.RegularExpressions;
using Mikew.NestCore.Helpers;
using Mikew.NestCore.Helpers.Localization;
using Mikew.NestCore.Helpers.Logging;
using StardewModdingAPI;
using Xunit;

// Only the provider is faked. All lookup, token validation, audit and scope code is production-linked.
namespace StardewModdingAPI
{
    public interface ITranslationHelper
    {
        string Locale { get; }
        Translation Get(string key);
    }

    public sealed class Translation
    {
        private readonly string? value;
        private readonly string key;
        public Translation(string? value, string key) => (this.value, this.key) = (value, key);
        private IDictionary<string, string?>? _tokens;
        public bool HasValue() => !string.IsNullOrEmpty(value);
        public Translation Tokens(object? tokens)
        {
            _tokens = (IDictionary<string, string?>?)tokens;
            return this;
        }
        public override string ToString()
            => _tokens is null ? value ?? $"(no translation: {key})"
                : Regex.Replace(value ?? $"(no translation: {key})", @"\{\{([ \w.\-]+)\}\}",
                    m => _tokens.TryGetValue(m.Groups[1].Value.Trim(), out var v) ? v ?? "" : m.Value);
    }
}

public sealed class TranslationServiceTests
{
    private sealed class Provider : ITranslationHelper
    {
        public string Locale { get; set; } = "en";
        public Dictionary<string, string> Default { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Portuguese { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Translation Get(string key) => new(
            Locale == "pt-BR" && Portuguese.TryGetValue(key, out var v) && v.Length > 0 ? v : Default.GetValueOrDefault(key), key);
    }

    private sealed class Host : IModHelper
    {
        private readonly Provider provider;
        private readonly string path;
        public Host(Provider provider, string path = "") => (this.provider, this.path) = (provider, path);
        public StardewModdingAPI.Events.FakeEvents Events { get; } = new();
        public ITranslationHelper Translation => provider;
        public string DirectoryPath => path;
    }

    private sealed class TestLog : IMonitor, ILog
    {
        public List<string> Messages { get; } = new();
        public void Log(string message, LogLevel level) => Messages.Add(message);
        void ILog.Log(string message, LogLevel level, bool enabled) { if (enabled) Messages.Add(message); }
        public void VerboseLog(string message, LogLevel level, bool enabled) { }
        public void TestingLog(string message, LogLevel level, bool enabled) { }
        public void LogException(Exception exception, string message, LogLevel level, bool enabled) { }
    }

    [Fact]
    public void EditorLocalizerReevaluatesLocaleAndFormatsNumericTokens()
    {
        var provider = new Provider();
        provider.Default["ui.chance"] = "Chance: {{value}}";
        provider.Portuguese["ui.chance"] = "Probabilidade: {{value}}";
        var editor = new EditorLocalization();
        editor.Bind(new I18TranslationHelper(new Host(provider), new TestLog()), () => provider.Locale);
        Assert.Equal("Chance: 0.5", editor.Text("ui.chance", "Chance: {{value}}", ("value", 0.5f)));
        provider.Locale = "pt-BR";
        Assert.Equal("Probabilidade: 0,5", editor.Text("ui.chance", "Chance: {{value}}", ("value", 0.5f)));
        Assert.Equal("Fallback 3", editor.Text("missing", "Fallback {{count}}", ("count", 3)));
    }

    [Fact]
    public void EditorNumericDraftsAcceptBothDecimalMarksButRejectGroupingAndNonFiniteValues()
    {
        var editor = new EditorLocalization();
        Assert.True(editor.TryFloat("0.5", out var dot));
        Assert.True(editor.TryFloat("0,5", out var comma));
        Assert.Equal(dot, comma);
        Assert.Equal(0.5f, comma);
        foreach (var invalid in new[] { "1,234.5", "1.234,5", "1,2,3", "NaN", "Infinity", "1e999", "" })
            Assert.False(editor.TryFloat(invalid, out _));
    }

    [Fact]
    public void ActiveLocaleIsLiveAcrossInstancesAndFallbackChain()
    {
        var provider = new Provider();
        provider.Default["label"] = "English";
        provider.Default["fallback"] = "Default";
        provider.Portuguese["label"] = "Português";
        var host = new Host(provider);
        var log = new TestLog();
        var first = new I18TranslationHelper(host, log);
        var second = new I18TranslationHelper(host, log);
        Assert.Equal("English", first.GetString("label"));
        provider.Locale = "pt-BR";
        Assert.Equal("Português", first.GetString("label"));
        Assert.Equal("Português", second.GetString("LABEL"));
        Assert.Equal("Default", second.GetString("fallback"));
        provider.Locale = "en";
        Assert.Equal("English", second.GetString("label"));
    }

    [Fact]
    public void KeyEqualValueIsNotMissingAndEmptyHasSafeFallback()
    {
        var provider = new Provider();
        provider.Default["same"] = "same";
        provider.Default["blank"] = "   ";
        var t = new I18TranslationHelper(new Host(provider), new TestLog());
        Assert.True(t.TryGet("same", out var value));
        Assert.Equal("same", value);
        Assert.False(t.TryGet("missing", out _));
        Assert.Equal("", t.GetOrDefault("blank", ""));
        Assert.Equal("Safe X", t.GetOrDefault("missing", "Safe {{name}}", new { name = "X" }));
    }

    [Fact]
    public void NestedScopeSharesCaseInsensitiveObservations()
    {
        var provider = new Provider();
        provider.Default["menu.child.label"] = "Hello {{name}}";
        var host = new Host(provider);
        var log = new TestLog();
        var root = new I18TranslationHelper(host, log);
        var scope = root.WithPrefix("menu.").WithPrefix("child.");
        Assert.Equal("Hello A", scope.GetString("label", new { Name = "A" }));
        Assert.Equal("Hello B", root.GetString("MENU.CHILD.LABEL", new { name = "B" }));
        Assert.Single(root.GetUsedKeys());
        Assert.Single(new I18TranslationHelper(host, log).GetUsedKeys());
    }

    [Fact]
    public void NamedTokensAreSinglePassAndDiagnosticsAreShared()
    {
        var provider = new Provider();
        provider.Default["label"] = "{{name}} {{missing}}";
        var log = new TestLog();
        var host = new Host(provider);
        var t = new I18TranslationHelper(host, log);
        var values = new Dictionary<string, string> { ["NAME"] = "{0}", ["extra"] = "X" };
        Assert.Equal("{0} {{missing}}", t.GetString("label", values));
        Assert.Equal("{0} {{missing}}", new I18TranslationHelper(host, log).GetString("LABEL", values));
        Assert.Equal(2, log.Messages.Count);
        provider.Locale = "pt-BR";
        t.GetString("label", values);
        Assert.Equal(4, log.Messages.Count);
    }

    [Fact]
    public void LegacyFormattingIsExplicitAndRejectsBrokenOrNamedFormats()
    {
        var provider = new Provider();
        provider.Default["valid"] = "{1}: {0}";
        provider.Default["bad"] = "{9}";
        provider.Default["named"] = "{{name}}";
        var t = new I18TranslationHelper(new Host(provider), new TestLog());
        Assert.Equal("B: A", t.GetLegacyOrDefault("valid", "{0} {1}", "A", "B"));
        Assert.Equal("safe A", t.GetLegacyOrDefault("bad", "safe {0}", "A"));
        Assert.Equal("safe A", t.GetLegacyOrDefault("named", "safe {0}", "A"));
        Assert.False(I18TranslationHelper.TryFormatLegacy("{", Array.Empty<object>(), out _));
        Assert.False(I18TranslationHelper.TryFormatLegacy("{0}", new object[] { 1, 2 }, out _));
    }

    [Fact]
    public void PlayerTextRefusesMalformedLocalizedTemplateOrOmittedRequiredName()
    {
        var provider = new Provider();
        provider.Default["birth"] = "{{unknown}} was born";
        provider.Portuguese["birth"] = "Nasceu!";
        var t = new I18TranslationHelper(new Host(provider), new TestLog());
        Assert.Equal("Born: Duck!", t.GetPlayerText("birth", "Born: {{animalName}}!", new { animalName = "Duck" }));
        provider.Locale = "pt-BR";
        Assert.Equal("Born: Pato!", t.GetPlayerText("birth", "Born: {{animalName}}!", new { animalName = "Pato" }));
    }

    [Fact]
    public void PlayerTextUsesCurrentLocaleAndPreservesNamedValueOrdering()
    {
        var provider = new Provider();
        provider.Default["clone"] = "{{itemName}}: {{animalName}}";
        provider.Portuguese["clone"] = "{{animalName}} — {{itemName}}";
        var t = new I18TranslationHelper(new Host(provider), new TestLog());
        Assert.Equal("Egg: Duck", t.GetPlayerText("clone", "{{itemName}}: {{animalName}}", new { itemName = "Egg", animalName = "Duck" }));
        provider.Locale = "pt-BR";
        Assert.Equal("Pato — Ovo", t.GetPlayerText("clone", "{{itemName}}: {{animalName}}", new { itemName = "Ovo", animalName = "Pato" }));
    }

    [Fact]
    public void AuditIsReadOnlyAndDetectsCaseInsensitiveDuplicateNonStrings()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "i18n"));
        var path = Path.Combine(root, "i18n", "default.json");
        const string original = """{"duplicate":null,"DUPLICATE":"value"}""";
        File.WriteAllText(path, original);
        try
        {
            var log = new TestLog();
            var t = new I18TranslationHelper(new Host(new Provider(), root), log);
            t.GetString("missing");
            t.Checki18nKeys(log);
            Assert.Contains(log.Messages, m => m.Contains("duplicate key", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(log.Messages, m => m.Contains("missing or empty observed", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
