# B18 — Screen-bound UI sessions and game-thread dispatch

Source implemented. Hosted C# and in-game qualification pending.

## Changes

- NestCore menu/HUD hosts use SMAPI PerScreen slots, per-slot installation generations and explicit current-screen session cleanup. Inactive screen slots are swept on the primary tick; explicit host disposal still releases every tracked slot. An unrelated screen's menu/HUD is not reused or proactively closed by a local save/title event.
- Immutable launch payloads replace shared requested-tab fields in LMH and RC; EIW's fixed tab no longer needs mutable launch state. Controller configuration and resource ownership receive the actual per-view binding context.
- A view-owned UiDispatchSession uses the NextTickQueue primitive, captures the game-thread and screen identity, and cancels/drops pending work on close/save/title changes. AsyncRelayCommand takes a worker returning data and a game-thread apply callback, exposes busy/error/cancel states, and suppresses stale results. Existing example callers are migrated directly. No background task may access game/SMAPI graphics state.
- Menu dispatch is cancelled immediately at teardown even when resource disposal must wait for upstream view disposal. Locale/preview observers check the same session before refreshing. Shared runtime NextTickScheduler remains for non-UI runtime jobs.
- All three primary editor hubs use viewport-constrained stretch layout with gutters, and formerly icon-only pickers use actual labeled native StardewUI buttons with optional decorative previews. The visually dense tile grids were changed to scrolling lists to give long labels space and provide stable focus targets. Empty preview no longer removes the action. RC compatibility exposes a localized host-only save reason, prevents client writes and retains draft discard.
- Secondary local-screen save/title events tear down their own editor rather than resetting shared gameplay state. RC save persistence retains host authority; local mod configuration remains shared on the same machine, not a newly introduced per-player configuration system.

## Evidence

- Local Python source-contract suite: 310 tests, including five new B18 contracts.
- Seven new portable C# lifecycle/dispatch cases are linked into the existing Linux/Windows test project; the execution floor is increased from 198 to 205. A separate game-dependent RC viewmodel test checks the farmhand save guard.
- Verified the SMAPI PerScreen constructor, Value, GetActiveValues and ResetAllScreens API against the upstream source and supplied SMAPI assembly's method names. Local .NET SDK is unavailable.
- Actual controller focus behavior, Back/Escape, text input, scrolling and the effective split-screen layout must be exercised in game. The list layout intentionally trades compactness for labeled controls. Very narrow viewports and long translated labels may still need adjustments; visual/runtime qualification is not asserted.
- Live save/session transitions, disconnected split-screen player cleanup, graphics disposal, GMCM coexistence and host/client configuration writes need the B22/B32 integration matrix. No changes to global config conflict semantics or unrelated gameplay persistence are implied.

## Next

B22: UI integration regression suite and smoke matrix. B32: combined final qualification and packaging.
