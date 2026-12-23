using Mikew.NestCore.Helpers.UI;

namespace Mikew.NestCore.Integrations.StardewUI.Dsl;

/// <summary>Immutable request plus the newly created, screen-bound view lifetime.</summary>
public sealed record StardewUiLaunch(object? Request, UiDispatchSession Session);
