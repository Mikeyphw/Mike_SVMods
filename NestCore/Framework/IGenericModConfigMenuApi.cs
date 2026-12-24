#nullable enable

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace Mikew.NestCore.Framework;

/// <summary>
/// The API which lets other mods add a config UI through Generic Mod Config Menu.
/// Mirrored from the upstream interface so NestCore can consume the full GMCM surface.
/// </summary>
/// <remarks>
/// Source of truth:
/// https://github.com/spacechase0/StardewValleyMods/blob/c1f7c3f8d8ce6e4d79425ab97ac011008883553d/framework/GenericModConfigMenu/IGenericModConfigMenuApi.cs
/// </remarks>
public interface IGenericModConfigMenuApi : IGenericModConfigMenuApiWithObsoleteMethods,
    IGmcmCoreApi, IGmcmLegacyComplexApi, IGmcmOpenMenuApi, IGmcmChildMenuApi, IGmcmCurrentMenuApi, IGmcmSubHeaderApi, IGmcmFieldChangedApi, IGmcmTitleScopeApi
{
}

/// <summary>
/// Back-compat alias used across this repo. Prefer <see cref="IGenericModConfigMenuApi"/> in new code.
/// </summary>
[Obsolete("Use IGenericModConfigMenuApi instead.")]
public interface IGenericModConfigMenuAPI : IGenericModConfigMenuApi
{
}

/// <summary>
/// The upstream obsolete methods surface, mirrored for compatibility.
/// </summary>
/// <remarks>
/// Source of truth:
/// https://github.com/spacechase0/StardewValleyMods/blob/c1f7c3f8d8ce6e4d79425ab97ac011008883553d/framework/GenericModConfigMenu/Framework/IGenericModConfigMenuApiWithObsoleteMethods.cs
/// </remarks>
public interface IGenericModConfigMenuApiWithObsoleteMethods
{
    // Obsolete since 1.8.0
    [Obsolete("Use " + nameof(IGmcmLegacyComplexApi.AddComplexOption) + " with more callback arguments instead.")]
    void AddComplexOption(
        IManifest mod,
        Func<string> name,
        Func<string> tooltip,
        Action<SpriteBatch, Vector2> draw,
        Action saveChanges,
        Func<int>? height = null,
        string? fieldId = null);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " with the formatValue callback instead.")]
    void AddNumberOption(
        IManifest mod,
        Func<int> getValue,
        Action<int> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        int? min = null,
        int? max = null,
        int? interval = null,
        string? fieldId = null);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " with the formatValue callback instead.")]
    void AddNumberOption(
        IManifest mod,
        Func<float> getValue,
        Action<float> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        float? min = null,
        float? max = null,
        float? interval = null,
        string? fieldId = null);

    // Obsolete since 1.7.0
    [Obsolete("Use " + nameof(IGmcmLegacyComplexApi.AddComplexOption) + " with more callback arguments instead.")]
    void AddComplexOption(
        IManifest mod,
        Func<string> name,
        Action<SpriteBatch, Vector2> draw,
        Func<string>? tooltip = null,
        Action? beforeSave = null,
        Action? afterSave = null,
        Action? beforeReset = null,
        Action? afterReset = null,
        Func<int>? height = null,
        string? fieldId = null);

    // obsolete since 1.6.0
    [Obsolete("Use " + nameof(IGmcmCoreApi.AddTextOption) + " with the formatAllowedValue argument instead.")]
    void AddTextOption(
        IManifest mod,
        Func<string> getValue,
        Action<string> setValue,
        Func<string> name,
        Func<string>? tooltip = null,
        string[]? allowedValues = null,
        string? fieldId = null);

    // obsolete since 1.5.0
    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.Register) + " instead.")]
    void RegisterModConfig(IManifest mod, Action revertToDefault, Action saveToFile);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.Unregister) + " instead.")]
    void UnregisterModConfig(IManifest mod);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.Register) + " or " + nameof(IGmcmTitleScopeApi.SetTitleScreenOnlyForNextOptions) + " instead.")]
    void SetDefaultIngameOptinValue(IManifest mod, bool optedIn);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddPage) + " instead.")]
    void StartNewPage(IManifest mod, string pageName);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddPage) + " instead.")]
    void OverridePageDisplayName(IManifest mod, string pageName, string displayName);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddSectionTitle) + " instead.")]
    void RegisterLabel(IManifest mod, string labelName, string labelDesc);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddParagraph) + " instead.")]
    void RegisterParagraph(IManifest mod, string paragraph);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddPageLink) + " instead.")]
    void RegisterPageLabel(IManifest mod, string labelName, string labelDesc, string newPage);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddImage) + " instead.")]
    void RegisterImage(IManifest mod, string texPath, Rectangle? texRect = null, int scale = 4);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddBoolOption) + " instead.")]
    void RegisterSimpleOption(IManifest mod, string optionName, string optionDesc, Func<bool> optionGet, Action<bool> optionSet);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " instead.")]
    void RegisterSimpleOption(IManifest mod, string optionName, string optionDesc, Func<int> optionGet, Action<int> optionSet);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " instead.")]
    void RegisterSimpleOption(IManifest mod, string optionName, string optionDesc, Func<float> optionGet, Action<float> optionSet);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddTextOption) + " instead.")]
    void RegisterSimpleOption(IManifest mod, string optionName, string optionDesc, Func<string> optionGet, Action<string> optionSet);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddKeybind) + " instead.")]
    void RegisterSimpleOption(IManifest mod, string optionName, string optionDesc, Func<SButton> optionGet, Action<SButton> optionSet);

    [Obsolete("Use " + nameof(IGenericModConfigMenuApi.AddKeybindList) + " instead.")]
    void RegisterSimpleOption(IManifest mod, string optionName, string optionDesc, Func<KeybindList> optionGet, Action<KeybindList> optionSet);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " instead.")]
    void RegisterClampedOption(IManifest mod, string optionName, string optionDesc, Func<int> optionGet, Action<int> optionSet, int min, int max);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " instead.")]
    void RegisterClampedOption(IManifest mod, string optionName, string optionDesc, Func<float> optionGet, Action<float> optionSet, float min, float max);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " instead.")]
    void RegisterClampedOption(IManifest mod, string optionName, string optionDesc, Func<int> optionGet, Action<int> optionSet, int min, int max, int interval);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddNumberOption) + " instead.")]
    void RegisterClampedOption(IManifest mod, string optionName, string optionDesc, Func<float> optionGet, Action<float> optionSet, float min, float max, float interval);

    [Obsolete("Use " + nameof(IGmcmCoreApi.AddTextOption) + " instead.")]
    void RegisterChoiceOption(IManifest mod, string optionName, string optionDesc, Func<string> optionGet, Action<string> optionSet, string[] choices);

    [Obsolete("Use " + nameof(IGmcmLegacyComplexApi.AddComplexOption) + " instead.")]
    void RegisterComplexOption(
        IManifest mod,
        string optionName,
        string optionDesc,
        Func<Vector2, object, object> widgetUpdate,
        Func<SpriteBatch, Vector2, object, object> widgetDraw,
        Action<object> onSave);

    [Obsolete("Use " + nameof(IGmcmFieldChangedApi.OnFieldChanged) + " instead.")]
    void SubscribeToChange(IManifest mod, Action<string, bool> changeHandler);

    [Obsolete("Use " + nameof(IGmcmFieldChangedApi.OnFieldChanged) + " instead.")]
    void SubscribeToChange(IManifest mod, Action<string, int> changeHandler);

    [Obsolete("Use " + nameof(IGmcmFieldChangedApi.OnFieldChanged) + " instead.")]
    void SubscribeToChange(IManifest mod, Action<string, float> changeHandler);

    [Obsolete("Use " + nameof(IGmcmFieldChangedApi.OnFieldChanged) + " instead.")]
    void SubscribeToChange(IManifest mod, Action<string, string> changeHandler);
}
