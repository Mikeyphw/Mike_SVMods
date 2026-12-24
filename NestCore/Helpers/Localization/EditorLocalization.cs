using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Mikew.NestCore.Helpers;

namespace Mikew.NestCore.Helpers.Localization;

/// <summary>One live locale service per consumer mod. Never stores translated strings or localized config values.</summary>
public sealed class EditorLocalization
{
    private I18TranslationHelper? _translation;
    private Func<string>? _locale;

    public void Bind(I18TranslationHelper translation, Func<string> locale)
        => (_translation, _locale) = (translation, locale);

    public CultureInfo Culture
    {
        get
        {
            try { return CultureInfo.GetCultureInfo(_locale?.Invoke() ?? "en"); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
        }
    }

    public string Text(string key, string fallback, params (string Name, object? Value)[] tokens)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in tokens)
            values[name] = value is IFormattable number ? number.ToString(null, Culture) : value?.ToString();
        if (_translation is { } translation)
            return translation.GetPlayerText(key, fallback, values);
        return Regex.Replace(fallback, @"\{\{([A-Za-z0-9_]+)\}\}",
            match => values.TryGetValue(match.Groups[1].Value, out var value) ? value ?? "" : match.Value);
    }

    /// <summary>Decimal comma or point, never grouping; old dirty text remains valid after changing locale.</summary>
    public bool TryFloat(string? text, out float value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text) || (text.Contains(',') && text.Contains('.'))) return false;
        var normalized = text.Replace(',', '.');
        return float.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && float.IsFinite(value);
    }
}
