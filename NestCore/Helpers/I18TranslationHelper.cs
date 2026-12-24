using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using StardewModdingAPI;
using Mikew.NestCore.Helpers.Logging;

namespace Mikew.NestCore.Helpers
{
    /// <summary>Live SMAPI translations with explicit named tokens and read-only diagnostics.</summary>
    public sealed class I18TranslationHelper
    {
        public sealed record MissingValueEntry(string Key, string Issue);
        public sealed record ModI18nMissingValueReport(string ModName, string UniqueId, string ModDirectory,
            IReadOnlyList<MissingValueEntry> MissingValues);

        private sealed class Observations
        {
            internal readonly ConcurrentDictionary<string, byte> Keys = new(StringComparer.OrdinalIgnoreCase);
            internal readonly HashSet<string> Warnings = new(StringComparer.OrdinalIgnoreCase);
            internal string? Locale;
        }

        private static readonly ConditionalWeakTable<IModHelper, Observations> States = new();
        private static readonly Regex NamedToken = new(@"\{\{([ \w.\-]+)\}\}", RegexOptions.Compiled);
        private static readonly Regex PositionalToken = new(@"(?<!\{)\{\d+(?:[, :][^{}]*)?\}(?!\})", RegexOptions.Compiled);
        private readonly IModHelper _helper;
        private readonly IMonitor _monitor;
        private readonly Observations _state;
        private readonly string _prefix;

        // Regexes for static GMCM ids in code (cross-mod i18n scan).
        private static readonly Regex GmcmOptionIdPattern = new(@"optionId\s*:\s*""([^""]+)""|\.Action\(\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly Regex GmcmElementPattern = new(@"\.(Page|Link|Section|SubHeader|Paragraph)\(\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly Regex GmcmLiteralKeyPattern = new(@"""(config\.[A-Za-z0-9._-]+)""", RegexOptions.Compiled);
        private static readonly Regex GmcmLinksPattern = new(@"\.Links\(([^;]*)\);", RegexOptions.Compiled);
        private static readonly Regex QuotedIdPattern = new(@"""([^""]+)""", RegexOptions.Compiled);
        private static readonly Regex CommentOrStringPattern = new(@"//[^\n]*|/\*[\s\S]*?\*/|""(?:\\.|[^""\\])*""", RegexOptions.Compiled);

        public I18TranslationHelper(IModHelper helper, IMonitor monitor)
            : this(helper, monitor, string.Empty) { }

        private I18TranslationHelper(IModHelper helper, IMonitor monitor, string prefix)
        {
            _helper = helper ?? throw new ArgumentNullException(nameof(helper));
            _monitor = monitor ?? throw new ArgumentNullException(nameof(monitor));
            _state = States.GetValue(helper, _ => new Observations());
            _prefix = prefix;
        }

        public I18TranslationHelper WithPrefix(string prefix)
            => new(_helper, _monitor, _prefix + prefix);

        #region Core Methods

        public string GetString(string key, object? tokens = null)
            => Resolve(key, null, tokens, warnMissing: true, out _);

        public string GetOrDefault(string key, string fallback, object? tokens = null)
            => Resolve(key, fallback, tokens, warnMissing: false, out _);

        /// <summary>Player-facing text must not expose incomplete named or legacy placeholders.</summary>
        public string GetPlayerText(string key, string fallback, object? tokens = null)
            => Resolve(key, fallback, tokens, warnMissing: false, out _, requireComplete: true);

        public bool TryGet(string key, out string result, object? tokens = null)
        {
            result = Resolve(key, string.Empty, tokens, warnMissing: false, out var found);
            return found;
        }

        /// <summary>Explicit two-form selection only; callers choose translator-owned keys.</summary>
        public string GetPlural(string singularKey, string pluralKey, int count)
            => GetString(count == 1 ? singularKey : pluralKey, new { count });

        private string Resolve(string key, string? fallback, object? tokens, bool warnMissing, out bool found, bool requireComplete = false)
        {
            found = false;
            if (string.IsNullOrWhiteSpace(key))
                return fallback ?? string.Empty;
            key = _prefix + key;
            _state.Keys.TryAdd(key, 0);
            var translation = _helper.Translation.Get(key);
            var raw = translation.ToString();
            found = translation.HasValue() && !string.IsNullOrWhiteSpace(raw);
            if (!found && warnMissing)
                Warn(key, "missing or empty translation");
            var template = found ? raw : fallback ?? raw;
            var values = NormalizeTokens(tokens, key);
            var expected = NamedToken.Matches(template).Cast<Match>()
                .Select(m => m.Groups[1].Value.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var name in expected)
                if (!values.ContainsKey(name)) Warn(key, $"missing named token '{name}'");
            foreach (var name in values.Keys)
                if (!expected.Contains(name)) Warn(key, $"extra named token '{name}'");
            if (PositionalToken.IsMatch(template))
                Warn(key, "legacy positional format; use GetLegacyOrDefault or migrate the translation to named tokens");
            // SMAPI owns locale resolution and substitution for actual translations.
            string Render(string text, bool omitMissing = false) => NamedToken.Replace(text,
                m => values.TryGetValue(m.Groups[1].Value.Trim(), out var value)
                    ? value ?? string.Empty : omitMissing ? string.Empty : m.Value);
            var rendered = found ? translation.Tokens(values).ToString() : Render(template);
            if (!requireComplete) return rendered;
            var fallbackTemplate = fallback ?? string.Empty;
            var required = NamedToken.Matches(fallbackTemplate).Cast<Match>()
                .Select(m => m.Groups[1].Value.Trim());
            if ((!string.IsNullOrWhiteSpace(fallbackTemplate) && string.IsNullOrWhiteSpace(rendered))
                || rendered.Contains("{{", StringComparison.Ordinal) || PositionalToken.IsMatch(rendered)
                || (found && required.Any(name => !expected.Contains(name))))
            {
                Warn(key, "incomplete player-facing text; using explicit fallback");
                rendered = Render(fallbackTemplate, omitMissing: true);
            }
            // A malformed fallback or token value is never displayed as a raw placeholder.
            return PositionalToken.Replace(Regex.Replace(rendered, @"\{\{[^{}]*\}\}", string.Empty), string.Empty)
                .Replace("{{", string.Empty).Replace("}}", string.Empty);
        }

        private Dictionary<string, string?> NormalizeTokens(object? tokens, string key)
        {
            var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            void Add(string name, object? value)
            {
                name = name.Trim();
                if (name.Length == 0 || !values.TryAdd(name, value?.ToString()))
                    Warn(key, $"invalid or duplicate named token '{name}'");
            }

            try
            {
                if (tokens is IDictionary dictionary)
                {
                    foreach (DictionaryEntry pair in dictionary)
                        if (pair.Key is string name) Add(name, pair.Value);
                        else Warn(key, "named token dictionary requires string keys");
                }
                else if (tokens is not null)
                {
                    var type = tokens.GetType();
                    if (type.IsPrimitive || type.IsEnum || tokens is string || tokens is IEnumerable)
                        Warn(key, "named tokens require an object with public members or a dictionary");
                    else
                    {
                        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
                            if (property.CanRead && property.GetIndexParameters().Length == 0)
                                Add(property.Name, property.GetValue(tokens));
                        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                            Add(field.Name, field.GetValue(tokens));
                    }
                }
            }
            catch (Exception ex)
            {
                Warn(key, $"could not read named tokens ({ex.GetType().Name})");
            }
            return values;
        }

        /// <summary>Explicit legacy composite formatting; never interpret named SMAPI tokens as composite braces.</summary>
        public string GetLegacyOrDefault(string key, string fallback, params object[] arguments)
        {
            key = _prefix + key;
            _state.Keys.TryAdd(key, 0);
            var translation = _helper.Translation.Get(key);
            var raw = translation.ToString();
            if (translation.HasValue() && !string.IsNullOrWhiteSpace(raw)
                && TryFormatLegacy(raw, arguments, out var formatted))
                return formatted;
            if (translation.HasValue()) Warn(key, "invalid legacy positional format or argument count");
            if (TryFormatLegacy(fallback, arguments, out var safe)) return safe;
            Warn(key, "invalid legacy fallback format or argument count");
            return fallback;
        }

        public static bool TryFormatLegacy(string template, object[] arguments, out string result)
        {
            result = template;
            if (NamedToken.IsMatch(template)) return false;
            try
            {
                var indices = PositionalToken.Matches(template).Cast<Match>()
                    .Select(m => Regex.Match(m.Value, @"\d+").Value)
                    .Select(int.Parse).ToHashSet();
                if (indices.Count != arguments.Length || indices.Any(i => i >= arguments.Length)) return false;
                result = string.Format(CultureInfo.CurrentCulture, template, arguments);
                return true;
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
            {
                return false;
            }
        }

        private void Warn(string key, string issue)
        {
            var locale = _helper.Translation.Locale;
            lock (_state.Warnings)
            {
                if (!string.Equals(_state.Locale, locale, StringComparison.OrdinalIgnoreCase))
                {
                    _state.Locale = locale;
                    _state.Warnings.Clear();
                }
                if (_state.Warnings.Count >= 512 || !_state.Warnings.Add(key + "\n" + issue))
                    return;
            }
            _monitor.Log($"i18n [{locale}] {key}: {issue}", LogLevel.Warn);
        }

        public IReadOnlyList<string> GetUsedKeys() => _state.Keys.Keys.ToList();

        #endregion

        #region i18n File Management

        /// <summary>Read-only audit; an unobserved key is not necessarily unused.</summary>
        public void Checki18nKeys(ILog log, bool verbose = false)
        {
            var directory = Path.Combine(_helper.DirectoryPath, "i18n");
            var defaultPath = Path.Combine(directory, "default.json");
            var defaults = TryReadI18nMap(defaultPath, out var issues);
            if (!File.Exists(defaultPath))
                log.Log("Missing default locale file.", LogLevel.Warn);
            foreach (var issue in issues)
                log.Log($"{issue.Key}: {issue.Issue}", LogLevel.Warn);
            var locale = _helper.Translation.Locale;
            var localePath = Path.Combine(directory, locale + ".json");
            var local = TryReadI18nMap(localePath, out var localIssues);
            foreach (var issue in localIssues)
                log.Log($"{issue.Key}: {issue.Issue}", LogLevel.Warn);
            var missing = 0;
            foreach (var key in _state.Keys.Keys.OrderBy(key => key, StringComparer.OrdinalIgnoreCase))
            {
                if (!defaults.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                {
                    missing++;
                    log.Log($"Missing or empty observed i18n key in default.json: {key}", LogLevel.Warn);
                }
                if (!string.Equals(locale, "en", StringComparison.OrdinalIgnoreCase)
                    && (!local.TryGetValue(key, out var localized) || string.IsNullOrWhiteSpace(localized)))
                    log.Log($"Missing or empty in exact locale '{locale}': {key}; SMAPI locale-chain value available: {_helper.Translation.Get(key).HasValue()}", LogLevel.Debug);
            }
            if (verbose)
                log.Log($"Observed {_state.Keys.Count} translation keys; {defaults.Count} default keys present.", LogLevel.Info);
            log.Log($"i18n audit: {missing} missing or empty observed keys (read-only).", LogLevel.Info);
        }

        #endregion

        #region Cross-Mod Missing-Value Scan

        /// <summary>
        /// Scans sibling mod folders for NestCore-dependent mods and reports i18n keys
        /// that are missing or have empty/non-string values.
        /// </summary>
        public static IReadOnlyList<ModI18nMissingValueReport> ScanNestCoreDependentModsForMissingValues(string nestCoreDirectoryPath)
        {
            var reports = new List<ModI18nMissingValueReport>();
            if (string.IsNullOrWhiteSpace(nestCoreDirectoryPath) || !Directory.Exists(nestCoreDirectoryPath))
                return reports;

            var modsRoot = Directory.GetParent(nestCoreDirectoryPath)?.FullName;
            if (string.IsNullOrWhiteSpace(modsRoot) || !Directory.Exists(modsRoot))
                return reports;

            foreach (var modDir in Directory.EnumerateDirectories(modsRoot))
            {
                var manifestPath = Path.Combine(modDir, "manifest.json");
                if (!File.Exists(manifestPath))
                    continue;

                if (!TryReadManifest(manifestPath, out var modName, out var uniqueId, out var usesNestCore))
                    continue;
                if (!usesNestCore)
                    continue;

                var missing = FindMissingValuesForMod(modDir);
                reports.Add(new ModI18nMissingValueReport(modName, uniqueId, modDir, missing));
            }

            return reports
                .OrderBy(r => r.ModName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static bool TryReadManifest(
            string manifestPath,
            out string modName,
            out string uniqueId,
            out bool usesNestCore)
        {
            modName = Path.GetFileName(Path.GetDirectoryName(manifestPath) ?? manifestPath);
            uniqueId = string.Empty;
            usesNestCore = false;

            try
            {
                using var stream = File.OpenRead(manifestPath);
                using var doc = JsonDocument.Parse(stream);
                var root = doc.RootElement;

                if (root.TryGetProperty("Name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
                    modName = nameProp.GetString() ?? modName;

                if (root.TryGetProperty("UniqueID", out var uniqueIdProp) && uniqueIdProp.ValueKind == JsonValueKind.String)
                    uniqueId = uniqueIdProp.GetString() ?? string.Empty;

                if (string.Equals(uniqueId, "Mikew.nestcore", StringComparison.OrdinalIgnoreCase))
                    usesNestCore = true;

                if (!usesNestCore
                    && root.TryGetProperty("Dependencies", out var depsProp)
                    && depsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var dep in depsProp.EnumerateArray())
                    {
                        if (dep.ValueKind != JsonValueKind.Object)
                            continue;
                        if (!dep.TryGetProperty("UniqueID", out var depIdProp) || depIdProp.ValueKind != JsonValueKind.String)
                            continue;

                        var depId = depIdProp.GetString() ?? string.Empty;
                        if (string.Equals(depId, "Mikew.nestcore", StringComparison.OrdinalIgnoreCase))
                        {
                            usesNestCore = true;
                            break;
                        }
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static IReadOnlyList<MissingValueEntry> FindMissingValuesForMod(string modDir)
        {
            var issues = new List<MissingValueEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var i18nDir = Path.Combine(modDir, "i18n");

            if (!Directory.Exists(i18nDir))
            {
                AddIssue(issues, seen, "<i18n>", "missing i18n folder");
                return issues;
            }

            var defaultPath = Path.Combine(i18nDir, "default.json");
            var defaultMap = TryReadI18nMap(defaultPath, out var defaultIssues);
            foreach (var issue in defaultIssues)
                AddIssue(issues, seen, issue.Key, issue.Issue);

            if (!File.Exists(defaultPath))
                AddIssue(issues, seen, "<default.json>", "missing default locale file");

            var defaultKeys = defaultMap.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var referencedKey in CollectReferencedGmcmI18nKeys(modDir))
            {
                if (!defaultKeys.Contains(referencedKey))
                    AddIssue(issues, seen, referencedKey, "missing key in default.json (referenced by GMCM code)");
            }

            foreach (var filePath in Directory.EnumerateFiles(i18nDir, "*.json"))
            {
                var fileName = Path.GetFileName(filePath);
                var map = TryReadI18nMap(filePath, out var fileIssues);
                foreach (var issue in fileIssues)
                    AddIssue(issues, seen, issue.Key, issue.Issue);

                if (string.Equals(fileName, "default.json", StringComparison.OrdinalIgnoreCase))
                    continue;

                foreach (var key in defaultKeys)
                {
                    if (!map.ContainsKey(key))
                        AddIssue(issues, seen, key, $"missing key in {fileName}");
                }
            }

            return issues
                .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Issue, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Dictionary<string, string> TryReadI18nMap(string filePath, out List<MissingValueEntry> issues)
        {
            issues = new List<MissingValueEntry>();
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var fileName = Path.GetFileName(filePath);

            if (!File.Exists(filePath))
                return map;

            try
            {
                using var stream = File.OpenRead(filePath);
                using var doc = JsonDocument.Parse(stream);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    issues.Add(new MissingValueEntry($"<{fileName}>", $"invalid JSON root (expected object) in {fileName}"));
                    return map;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (!seen.Add(prop.Name))
                        issues.Add(new MissingValueEntry(prop.Name, $"duplicate key in {fileName}"));

                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        var value = prop.Value.GetString() ?? string.Empty;
                        map[prop.Name] = value;

                        if (string.IsNullOrWhiteSpace(value))
                            issues.Add(new MissingValueEntry(prop.Name, $"empty value in {fileName}"));
                    }
                    else if (prop.Value.ValueKind == JsonValueKind.Null)
                    {
                        issues.Add(new MissingValueEntry(prop.Name, $"null value in {fileName}"));
                    }
                    else
                    {
                        issues.Add(new MissingValueEntry(prop.Name, $"non-string value in {fileName}"));
                    }
                }
            }
            catch
            {
                issues.Add(new MissingValueEntry($"<{fileName}>", $"invalid JSON in {fileName}"));
            }

            return map;
        }

        private static void AddIssue(
            List<MissingValueEntry> issues,
            HashSet<string> seen,
            string key,
            string issue)
        {
            var dedupeKey = $"{key}\n{issue}";
            if (!seen.Add(dedupeKey))
                return;

            issues.Add(new MissingValueEntry(key, issue));
        }

        private static IReadOnlyCollection<string> CollectReferencedGmcmI18nKeys(string modDir)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IEnumerable<string> files;

            try
            {
                files = Directory.EnumerateFiles(modDir, "*.cs", SearchOption.AllDirectories);
            }
            catch
            {
                return keys;
            }

            foreach (var file in files)
            {
                string text;
                try
                {
                    text = File.ReadAllText(file);
                }
                catch
                {
                    continue;
                }

                // Inspect consumer GMCM files and NestCore's own registration entry.
                // Do not interpret shared DSL code or comments as consumer references.
                var relative = Path.GetRelativePath(modDir, file);
                if (!relative.Contains("gmcm", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(relative, "ModEntry.cs", StringComparison.OrdinalIgnoreCase))
                    continue;

                text = CommentOrStringPattern.Replace(text, match => match.Value.StartsWith('"') ? match.Value : string.Empty);

                foreach (Match match in GmcmOptionIdPattern.Matches(text))
                {
                    var id = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                    keys.Add($"config.{id}.name");
                    keys.Add($"config.{id}.description");
                }

                foreach (Match match in GmcmElementPattern.Matches(text))
                {
                    var method = match.Groups[1].Value;
                    var id = match.Groups[2].Value;
                    var kind = method is "Page" or "Link" ? "page" : method.ToLowerInvariant();
                    var suffix = kind == "page" ? "name" : "text";
                    keys.Add($"config.{kind}.{id}.{suffix}");
                }

                foreach (Match match in GmcmLiteralKeyPattern.Matches(text))
                    keys.Add(match.Groups[1].Value);

                foreach (Match batch in GmcmLinksPattern.Matches(text))
                    foreach (Match match in QuotedIdPattern.Matches(batch.Groups[1].Value))
                        keys.Add($"config.page.{match.Groups[1].Value}.name");
            }

            return keys;
        }

        #endregion
    }
}
