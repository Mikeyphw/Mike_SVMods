#nullable enable

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace Mikew.NestCore.Framework;

/// <summary>Stable config registration and options. Optional APIs bind separately.</summary>
public interface IGmcmCoreApi
{
    /****
    ** Must be called first
    ****/

    /// <summary>Register a mod whose config can be edited through the UI.</summary>
    /// <param name="mod">The mod's manifest.</param>
    /// <param name="reset">Reset the mod's config to its default values.</param>
    /// <param name="save">Save the mod's current config to the <c>config.json</c> file.</param>
    /// <param name="titleScreenOnly">Whether the options can only be edited from the title screen.</param>
    /// <remarks>Each mod can only be registered once, unless it's deleted via <see cref="Unregister"/> before calling this again.</remarks>
    void Register(IManifest mod, Action reset, Action save, bool titleScreenOnly = false);

    /****
    ** Basic options
    ****/

    /// <summary>Add a section title at the current position in the form.</summary>
    void AddSectionTitle(IManifest mod, Func<string> text, Func<string>? tooltip = null);

    /// <summary>Add a paragraph of text at the current position in the form.</summary>
    void AddParagraph(IManifest mod, Func<string> text);

    /// <summary>Add an image at the current position in the form.</summary>
    void AddImage(IManifest mod, Func<Texture2D> texture, Rectangle? texturePixelArea = null, int scale = Game1.pixelZoom);

    /// <summary>Add a boolean option at the current position in the form.</summary>
    void AddBoolOption(IManifest mod, Func<bool> getValue, Action<bool> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);

    /// <summary>Add an integer option at the current position in the form.</summary>
    void AddNumberOption(IManifest mod, Func<int> getValue, Action<int> setValue, Func<string> name, Func<string>? tooltip = null, int? min = null, int? max = null, int? interval = null, Func<int, string>? formatValue = null, string? fieldId = null);

    /// <summary>Add a float option at the current position in the form.</summary>
    void AddNumberOption(IManifest mod, Func<float> getValue, Action<float> setValue, Func<string> name, Func<string>? tooltip = null, float? min = null, float? max = null, float? interval = null, Func<float, string>? formatValue = null, string? fieldId = null);

    /// <summary>Add a string option at the current position in the form.</summary>
    void AddTextOption(IManifest mod, Func<string> getValue, Action<string> setValue, Func<string> name, Func<string>? tooltip = null, string[]? allowedValues = null, Func<string, string>? formatAllowedValue = null, string? fieldId = null);

    /// <summary>Add a keybind at the current position in the form.</summary>
    void AddKeybind(IManifest mod, Func<SButton> getValue, Action<SButton> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);

    /// <summary>Add a keybind list at the current position in the form.</summary>
    void AddKeybindList(IManifest mod, Func<KeybindList> getValue, Action<KeybindList> setValue, Func<string> name, Func<string>? tooltip = null, string? fieldId = null);

    /****
    ** Multi-page management
    ****/

    /// <summary>Start a new page in the mod's config UI, or switch to that page if it already exists.</summary>
    void AddPage(IManifest mod, string pageId, Func<string>? pageTitle = null);

    /// <summary>Add a link to a page added via <see cref="AddPage"/> at the current position in the form.</summary>
    void AddPageLink(IManifest mod, string pageId, Func<string> text, Func<string>? tooltip = null);

    /// <summary>Remove a mod from the config UI and delete all its options and pages.</summary>
    void Unregister(IManifest mod);
}

public interface IGmcmLegacyComplexApi
{
    /// <summary>Add an option at the current position in the form using custom rendering logic.</summary>
    void AddComplexOption(
        IManifest mod,
        Func<string> name,
        Action<SpriteBatch, Vector2> draw,
        Func<string>? tooltip = null,
        Action? beforeMenuOpened = null,
        Action? beforeSave = null,
        Action? afterSave = null,
        Action? beforeReset = null,
        Action? afterReset = null,
        Action? beforeMenuClosed = null,
        Func<int>? height = null,
        string? fieldId = null);
}

public interface IGmcmOpenMenuApi
{
    /// <summary>Open the config UI for a specific mod.</summary>
    void OpenModMenu(IManifest mod);
}

public interface IGmcmChildMenuApi
{
    /// <summary>Open the config UI for a specific mod, as a child menu if there is an existing menu.</summary>
    void OpenModMenuAsChildMenu(IManifest mod);
}

public interface IGmcmCurrentMenuApi
{
    /// <summary>Get the currently-displayed mod config menu, if any.</summary>
    bool TryGetCurrentMenu(out IManifest? mod, out string? page);
}

public interface IGmcmSubHeaderApi
{
    /// <summary>Add a subheader at the current position in the form.</summary>
    /// <remarks>Larger than paragraph, smaller than title.</remarks>
    void AddSubHeader(IManifest mod, Func<string> text);
}

public interface IGmcmFieldChangedApi
{
    /// <summary>Register a method to notify when any option registered by this mod is edited through the config UI.</summary>
    void OnFieldChanged(IManifest mod, Action<string, object> onChange);
}

public interface IGmcmTitleScopeApi
{
    /// <summary>Set whether the options registered after this point can only be edited from the title screen.</summary>
    void SetTitleScreenOnlyForNextOptions(IManifest mod, bool titleScreenOnly);
}
