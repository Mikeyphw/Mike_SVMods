using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley.Menus;

namespace Mikew.NestCore.Framework;

/// <summary>Optional, independently discovered GMCM capability (develop c1f7c3f).</summary>
public interface IGmcmGamepadActionApi
{
    void AddComplexOptionWithGamepadSupport(
        IManifest mod, Func<string> name, Action<SpriteBatch, Vector2> draw,
        Func<string>? tooltip = null, Action? beforeMenuOpened = null,
        Action? beforeSave = null, Action? afterSave = null,
        Action? beforeReset = null, Action? afterReset = null, Action? beforeMenuClosed = null,
        Func<IEnumerable<ClickableComponent>>? snapRegionsOverride = null,
        Func<bool>? snapRegionsNeedRefreshing = null, Func<bool?>? usingGamepadMovement = null,
        Func<int>? height = null, string? fieldId = null);
}
