# B14 — Safe GMCM ↔ StardewUI navigation

Baseline PR #9: `684910326393ce2c0eb11561c8f86a8d92e25ac4`. Five B24 hosted workflows passed including CI, portable matrix and coverage; M02 remained in progress at the checkpoint.

## Capability decision

Pinned GMCM c1f7c3f8d8ce6e4d79425ab97ac011008883553d SpecificModConfigMenu.cs:781–855 saves all cached option values and runs menu-close hooks through its own callbacks. Its public TryGetCurrentMenu provides manifest/page identity, not a dirty-state query, cached-value rebase or arbitrary parent-resume API. OpenModMenuAsChildMenu opens GMCM, not a StardewUI child. Even keeping the parent instance can permit stale cached GMCM setters to overwrite newer editor saves. The pinned StardewUI ViewMenu constructor also changes Game1.displayHUD before installation, making speculative replacement of an existing live menu unsafe.

Therefore this batch implements the plan's explicit **capability-limited rejection fallback**, not an unsupported round trip. No GMCM instance is silently saved, discarded, replaced, suspended, or recreated. GMCM launcher controls retain their option/field IDs but cannot open another menu while GMCM is active; their visible status and default tooltip explain how to configure the corresponding keybind, use GMCM's own Save or Cancel, close all menus and activate the editor in a loaded save. Shared instructions are localized via NestCore default and pt-br resources. Title-screen fallback directs the player to load a save. No deferred automatic launch or restore into an obsolete parent is queued.

## Implementation

- Core standalone admission requires loaded world, free player and empty active menu slot. Exact same owned menu/ID/screen returns the existing instance without recreating the view. Different IDs and unrelated menus (including nested GMCM) are refused before side-effectful construction. Explicitly close the current editor with its own save/discard contract before opening another. Recheck world, screen, generation and empty slot after callbacks, dispose any rejected candidate, never replace a newly arrived menu. A failed request does not close the previous menu. Graceful managed close requires current world, original screen, exact active menu and no child; delegates once to StardewUI. Forced teardown retains B15's no-restore behavior, preserves an unrelated active menu's HUD flag where upstream disposal would reset it.
- GMCM action control captures actual root/leaf plus public manifest/page and screen (separate title-submenu handling), fails closed on unsupported or changing context, and never invokes private GMCM methods or its save callback for a handoff.
- EIW/LMH/RC launcher admission occurs before setting requested tab or initializing view/config state. Repeated request for the current editor is inert, keeping its current draft, tab and selection. Retain existing keybinds, registered fields and save services.
- EIW's explicit discard confirmation invokes the existing discard operation, instead of permanently arming a dirty-close bypass. Cancel leaves the draft unchanged; actual clean close still uses controller behavior. LMH/RC keep existing dirty guard based on all child drafts, independent of save validity.

## Verification

Six additional source-linked portable xUnit tests cover unrelated/nested active menu, title/blocked player, reentrant configuration including foreign HUD ownership, generation reset, child close refusal, and cross-screen refusal. Existing close test now verifies explicit close and exactly one guard evaluation per close; same-ID reuse is preserved. LMH portable minimum 98→104 per host, combined B07 minimum 157→163. Four additional source contracts cover admission, all three launchers and localized instructions, explicit discard, and public read-only context. Local source suite 265/265; R1, R2 and manifests pass. SDK absent locally; hosted portable compile and full game-reference compilation are separate.

## Live acceptance still required

Check native GMCM Save and Cancel on direct, nested and title menus; pending values remain untouched on refused launch. Configure and use each existing keybind after closing all menus; verify repeated same-editor request preserves draft and selection, dirty/invalid close is refused, EIW explicit discard and cancel behave as labeled, external menus remain active, and session transitions leave no orphan. Direct GMCM child/parent restoration is intentionally unsupported absent an API that protects cached values; it must not be reported as qualified. B16 handles transactional rebuild/registration; B18 broader split-screen focus.

Next: B16 after B14 hosted portable checks.
