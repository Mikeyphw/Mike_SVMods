// FILE: NestCore/Integrations/StardewUI/Dsl/StardewUiLayout.cs
// DSL for defining StardewUI menus and HUD drawables.

using System;
using System.Collections.Generic;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>
/// Defines a StardewUI layout with menu and HUD definitions.
/// </summary>
public sealed class StardewUiLayout
{
    private readonly Dictionary<string, Action<StardewUiMenuBuilder>> _menuDefinitions = new();
    private readonly Dictionary<string, Action<StardewUiHudBuilder>> _hudDefinitions = new();

    private bool _frozen;
    private void CheckMutable()
    {
        if (_frozen) throw new InvalidOperationException("Published StardewUI layouts are immutable.");
    }

    internal void ValidateAndFreeze()
    {
        foreach (var (id, define) in _menuDefinitions)
        {
            var builder = new StardewUiMenuBuilder();
            define(builder);
            if (string.IsNullOrWhiteSpace(builder.ViewName))
                throw new InvalidOperationException($"Menu '{id}' must have a view specified.");
        }
        foreach (var (id, define) in _hudDefinitions)
        {
            var builder = new StardewUiHudBuilder();
            define(builder);
            if (string.IsNullOrWhiteSpace(builder.ViewName))
                throw new InvalidOperationException($"HUD '{id}' must have a view specified.");
        }
        _frozen = true;
    }

    /// <summary>
    /// Clears all registered menu and HUD definitions so a rebuild replaces prior layout state.
    /// </summary>
    public void Clear()
    {
        CheckMutable();
        _menuDefinitions.Clear();
        _hudDefinitions.Clear();
    }

    /// <summary>
    /// Defines a menu with the given ID.
    /// </summary>
    /// <param name="menuId">Unique identifier for the menu.</param>
    /// <param name="define">Builder action to configure the menu.</param>
    public void Menu(string menuId, Action<StardewUiMenuBuilder> define)
    {
        if (string.IsNullOrWhiteSpace(menuId))
            throw new ArgumentException("Menu ID cannot be null or empty.", nameof(menuId));
        
        CheckMutable();
        if (_hudDefinitions.ContainsKey(menuId) || !_menuDefinitions.TryAdd(menuId, define ?? throw new ArgumentNullException(nameof(define))))
            throw new ArgumentException($"Duplicate layout ID '{menuId}'.");
    }

    /// <summary>
    /// Defines a HUD drawable with the given ID.
    /// </summary>
    /// <param name="hudId">Unique identifier for the HUD.</param>
    /// <param name="define">Builder action to configure the HUD.</param>
    public void Hud(string hudId, Action<StardewUiHudBuilder> define)
    {
        if (string.IsNullOrWhiteSpace(hudId))
            throw new ArgumentException("HUD ID cannot be null or empty.", nameof(hudId));
        
        CheckMutable();
        if (_menuDefinitions.ContainsKey(hudId) || !_hudDefinitions.TryAdd(hudId, define ?? throw new ArgumentNullException(nameof(define))))
            throw new ArgumentException($"Duplicate layout ID '{hudId}'.");
    }

    /// <summary>
    /// Tries to get a menu definition by ID.
    /// </summary>
    internal bool TryGetMenu(string menuId, out Action<StardewUiMenuBuilder>? builder)
        => _menuDefinitions.TryGetValue(menuId, out builder);

    /// <summary>
    /// Tries to get a HUD definition by ID.
    /// </summary>
    internal bool TryGetHud(string hudId, out Action<StardewUiHudBuilder>? builder)
        => _hudDefinitions.TryGetValue(hudId, out builder);
}
