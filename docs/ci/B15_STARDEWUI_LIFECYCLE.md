# B15 — StardewUI lifecycle and controller/HUD correctness

Baseline PR #9: `fb9b6904f57558de35834af13eab6b2c512a1012`.

## Implementation contract

- HUD IDs are scoped to the current SMAPI screen. Repeated Show updates position without creating another drawable. SetPosition rejects null and disposed handles; Draw is a no-op after disposal. Direct disposal removes the exact registration. Render and teardown use snapshots; HideAll drains every screen, including when one drawable throws. Session transitions clear HUDs; final disposal removes display and session event subscriptions. ShowAnchored uses current UI viewport and measured drawable size (first frame may precede layout). No second StardewUI update loop is introduced.
- Plain CreateMenu and public CreateMenuController share the managed controller pipeline, including builder configuration, callbacks, failed-configuration cleanup, and optional explicit resource ownership. Configuration is per creation; EggsInWild no longer stores globally captured editor view models. All three current editor hosts are disposed on save load and title return.
- Close delegates once to upstream; a declined or custom close that leaves the original menu open does not authorize replacement. A managed menu transition requires the actual Closed event and active-menu ownership to change. Forced teardown detaches DSL observers, removes the exact host registration and clears session-capturing guard/custom-position delegates before disposing. It avoids resetting an unrelated active menu. Reentrant opening during managed transition or teardown is refused; snapshot cleanup continues across failures.
- Use builder.OwnResources(context => owner) to transfer an explicitly owned per-menu IDisposable (e.g., a generated texture cache or disposable view model). Do not transfer shared/game-loaded textures. On forced teardown, detach callbacks, dispose the controller/view, clear its active menu if still owned, then dispose the owner. On natural close, upstream ViewMenu.Dispose raises Closed before disposing the view (pinned upstream 7357664646a4d93bad533d92f66c859d2b94c2ac, Core/ViewMenu.cs:266–276); release the owner on a one-shot UpdateTicked after the view disposal unwinds. DSL callbacks are invoked at most once and exceptions are traced without interrupting upstream disposal. Forced teardown suppresses DSL closing/closed callbacks; explicit owner disposal is the resource cleanup mechanism. Arbitrary event handlers directly added by external controller configuration remain the caller's responsibility.
- B18 retains broader split-screen/session/focus qualification; no editor IDs, views, or generated texture algorithms changed.

## Evidence

Seven portable xUnit cases source-link the production DSL files using minimal SMAPI/XNA/StardewUI doubles. They cover repeated HUD show/hide, mutable positioning, direct disposal, screen isolation and measured anchors, throwing disposal, save transition, plain menu configuration/guard/callbacks, deferred resource release, failed configuration, custom/declined close, and forced session teardown with unrelated active menu. LMH portable minimum 79→86 per host; combined minimum 138→145. No package or lock changes.

Local Python source contracts and R1/R2 checks run separately. Actual .NET SDK and game runtime are unavailable on the implementation host; hosted portable tests and full game-reference compilation are separate gates.

## Live acceptance still required

Repeated editor open/close across all three mods; dirty guards and actual StardewUI custom transitions; direct game closure, save switch/title transitions, multiple local screens and resizing; confirm HUD drawables do not leak subscriptions or render after disposal. Verify the actual StardewUI version's event ordering and next-tick texture owner release with B24 generated previews. Full game build and in-game execution are not asserted by portable tests.

Hosted B15 head `f6e75d0e3916300ef1eb578df99cd590465ecc6d`: all six workflows passed (CI 51344985776, B07 51344985729, DN03-FINAL 51344985745, DN03-R5 51344985844, DN03-R7 51344985884, M02 51344985734).

Next: B24 (implemented separately).
