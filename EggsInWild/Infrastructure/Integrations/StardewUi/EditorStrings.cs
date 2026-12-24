using System;
using System.Globalization;
using Mikew.NestCore.Helpers;
using Mikew.NestCore.Helpers.Localization;

namespace EggsInWild.Infrastructure.Integrations.StardewUi;

internal static class EditorStrings
{
    private static readonly EditorLocalization Localizer = new();
    internal static void Bind(I18TranslationHelper translation, Func<string> locale) => Localizer.Bind(translation, locale);
    internal static string UiText(string key, string fallback, params (string Name, object? Value)[] tokens)
        => Localizer.Text(key, fallback, tokens);
    internal static CultureInfo UiCulture => Localizer.Culture;
    internal static bool UiTryFloat(string? text, out float value) => Localizer.TryFloat(text, out value);
    internal static float UiParseFloat(string text) => UiTryFloat(text, out var value)
        ? value : throw new FormatException("Invalid editor number.");
    internal static string UiChoice(string value) => value switch
    {
        "Any" => UiText("ui.choice.any", "Any"),
        "Magic" => UiText("ui.choice.magic", "Magic"),
        "No magic" => UiText("ui.choice.no-magic", "No magic"),
        "Large" => UiText("ui.choice.large", "Large"),
        "Normal" => UiText("ui.choice.normal", "Normal"),
        _ => value
    };
}
