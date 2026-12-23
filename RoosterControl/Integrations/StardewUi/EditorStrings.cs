using System;
using System.Globalization;
using Mikew.NestCore.Helpers;
using Mikew.NestCore.Helpers.Localization;

namespace RoosterControl.Integrations.StardewUi;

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
    // Keys are derived from stable item choices and enum names, never from translated text.
    internal static string UiProduceChoice(string value, string? fallback = null)
        => UiText($"config.value.{value}", fallback ?? value);
    internal static string UiEggKind(string value)
        => UiText($"ui.egg-kind.{value}", value);
    internal static string UiChoice(string value) => value switch
    {
        "OnDayStart" => UiText("ui.choice.ondaystart", "At day start"),
        "OnLocationChange" => UiText("ui.choice.onlocationchange", "On location change"),
        "DigUp" => UiText("ui.choice.digup", "Dig up"),
        "DropOvernight" => UiText("ui.choice.dropovernight", "Drop overnight"),
        "Coop" => UiText("ui.choice.coop", "Coop"),
        "BigCoop" => UiText("ui.choice.bigcoop", "Big coop"),
        "DeluxeCoop" => UiText("ui.choice.deluxecoop", "Deluxe coop"),
        "White" => UiText("ui.choice.white", "White"),
        "Brown" => UiText("ui.choice.brown", "Brown"),
        "Blue" => UiText("ui.choice.blue", "Blue"),
        "Gold" => UiText("ui.choice.gold", "Gold"),
        "Void" => UiText("ui.choice.void", "Void"),
        "LyellBrownRooster" => UiText("ui.choice.lyellbrownrooster", "Lyell brown rooster"),
        "LyellWhiteRooster" => UiText("ui.choice.lyellwhiterooster", "Lyell white rooster"),
        "LyellBlueRooster" => UiText("ui.choice.lyellbluerooster", "Lyell blue rooster"),
        "LyellTransRooster" => UiText("ui.choice.lyelltransrooster", "Lyell trans rooster"),
        "KeepOriginalProduce" => UiText("ui.choice.keeporiginalproduce", "Keep original produce"),
        "CustomizeBelow" => UiText("ui.choice.customizebelow", "Customize below"),
        "Off" => UiText("ui.choice.off", "Off"),
        "Custom" => UiText("ui.choice.custom", "Custom"),
        _ => value
    };
}
