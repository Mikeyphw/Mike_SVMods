# TODO — NestCore

**B12 current status:** B11 shipped static GMCM localization, read-only observed-key diagnostics and next-tick dispatch; hosted portable regressions passed at the baseline. R3 DSL exists in source, not full runtime parity: B13 action activation, B15 controller/HUD disposal, B14 handoff, B16 rebuild, B17/B19/B20 optional capabilities, B27 locale service and B18 screen ownership remain open. Full game and consumer-example builds remain pending. See [roadmap](../../docs/ROADMAP.md), [qualification ledger](../../docs/ci/B12_BASELINE.md) and [QA matrix](../../docs/BUILD_AND_QA.md). Historical checkmarks do not qualify the current commit.

- [x] Ensure GMCM option IDs are stable and documented.
- [x] NestCore logging controls are grouped under `debug` (B11); downstream runtime audit remains pending.
- [x] Verify shipped locale parity, placeholders and static GMCM keys (B11 source admission; dynamic runtime labels pending).
- [x] Add docs/examples for dynamic dictionary editors with default-vs-override removal.
- [x] Add portable unit tests for ID normalization and determinism (B11; hosted baseline execution passed).

- [x] Add GMCM Options section to GMCM_BUILDER.md (Color/Image/Separator/DynamicParagraph).

- [x] Add OverrideDictionaries helper for default+overrides configs.

- [x] (Optional) Add `ObservableObject` (INotifyPropertyChanged) helper for viewmodels.
- [ ] Verify `NestCore` builds (net6.0) locally/CI after adding `ObservableObject`.

- [x] Add StardewUI consumer doc (`docs/stardewui.md`).
- [x] Add `RelayCommand` helper for UI viewmodels.

- [x] Decide whether to expand `StardewUI.Framework.IMenuController` vendored surface (currently minimal).

- [x] Phase 8: Add `GmcmPageBuilder<TConfig>.Links(...)` overloads for batched page-link registration.
- [x] Phase 8: Add `GmcmMenuLayout<TConfig>.Pages(...)` overloads for batched page registration.
- [x] Phase 8: Document batched GMCM page/link helpers in `GMCM_BUILDER.md`.

- [x] Phase 18A: add `GmcmPageBuilder<TConfig>.Action(...)` for one-shot commands (no fake bool toggle pattern).
- [x] Phase 18A: document `Action(...)` in `GMCM_BUILDER.md` with simple + reset/remove/apply examples.
- [x] Phase 18A: run full repo build gate after NestCore action integration.

- [x] Phase 18D: establish repo GMCM convention rules in `GMCM_BUILDER.md`.
- [x] Phase 18D: align NestCore/LetMeHatch/EggsInWild docs to the shared GMCM convention.
- [x] Phase 18D: run full repo build gate after docs alignment.

- [x] Phase 18E: final grep/review for fake-bool action patterns and inline GMCM bodies.
- [x] Phase 18E: final build gate and doc finalization for repo-wide GMCM standardization.

- [x] Add an opt-in consumer example outside NestCore with a real `assets/views/*.sml` view (B11).
- [x] Extend NextTickScheduler for safe background posts and game-thread dispatch (B11).

---

# R3 — StardewUI DSL (source implemented; runtime qualification pending)

## Phase NC-SUI-R3-1 — Sync vendored StardewUI framework API (full surface)
- [x] Replace minimal vendored `IViewEngine.cs` with full StardewUI framework API surface
- [x] Ensure `IMenuController` includes all required members (Closed/Closing events, all properties, all methods)
- [x] Include `ViewEngineExtensions.EnableHotReloadingWithSourceSync(...)` helper
- [x] Update PLAN.md, CHECKLIST.md, TODO.md for R3
- [x] Build gate: verify NestCore and solution builds

## Phase NC-SUI-R3-2 — Add StardewUI DSL core (Host + Layout + Builders)
- [x] Create folder `NestCore/Integrations/StardewUI/Dsl/`
- [x] Create `StardewUiHost.cs` with TryCreate, Integration, RebuildLayout, CreateMenu, CreateMenuController, CreateHud
- [x] Create `StardewUiLayout.cs` with Menu/Hud definition methods
- [x] Create `StardewUiMenuBuilder.cs` with View, Context, ConfigureController, OnClosing, OnClosed
- [x] Create `StardewUiHudBuilder.cs` with View, Context, MaxSize
- [x] Update `StardewUiIntegration.cs` with CreateMenuFromMarkup, CreateMenuControllerFromMarkup, CreateHudDrawableFromMarkup
- [x] Update docs for R3
- [x] Build gate: verify NestCore and solution builds

## Phase NC-SUI-R3-3 — Add HUD runtime host (draw + dispose)
- [x] Create `StardewUiHudHandle.cs` with IDisposable, stores Drawable/subscriptions/position provider
- [x] Create `StardewUiHudHost.cs` with Show/Hide/HideAll methods and event wiring
- [x] Add `CreateHudHost()` to `StardewUiHost`
- [x] Update docs
- [x] Build gate: verify NestCore and solution builds

## Phase NC-SUI-R3-4 — Add Menu runtime host (controller customization + lifecycle)
- [x] Create `StardewUiMenuHandle.cs` with IDisposable, owns IMenuController
- [x] Create `StardewUiMenuHost.cs` with OpenAsActiveMenu/CloseActiveIfOwned/DisposeAll
- [x] Wire controller events (Closing/Closed callbacks)
- [x] Add `CreateMenuHost()` to `StardewUiHost`
- [x] Update docs
- [x] Build gate: verify NestCore and solution builds

## Phase NC-SUI-R3-5 — Expose StardewUI DSL via NestCore public API
- [x] Add `TryCreateStardewUiHost(...)` to `INestCoreApi`
- [x] Implement in `NestCoreApi.cs`
- [x] Update docs
- [x] Build gate: verify NestCore and solution builds

## Phase NC-SUI-R3-6 — Documentation + "full-feature parity checklist"
- [x] Create `NestCore/STARDEWUI_BUILDER.md` with Quick start, Asset registration, Menus vs Controllers, HUD drawables, Hot reload
- [x] Update `docs/stardewui.md` to prefer DSL host usage
- [x] Add explicit "Parity checklist" bullet list
- [x] Update PLAN/CHECKLIST/TODO marking R3 complete
- [x] Build gate: verify NestCore and solution builds

## B13 — GMCM action activation
- [x] Real non-persistent action button, scoped input, deferred activation and optional snap capability.
- [x] Source-linked gesture tests; existing legacy GMCM fallback.
- [ ] Actual game-reference compile and optional GMCM/controller runtime matrix.
- [ ] B14 parent-menu and draft-preserving handoff.

## Phase NC-SUI-R3-7 — Deterministic host rebuild/open behavior
- [x] Add `StardewUiLayout.Clear()` and clear definitions in `RebuildLayout(...)`.
- [x] Make `StardewUiMenuHost.OpenAsActiveMenu(...)` replace owned instances deterministically.
- [x] Document the replace-only rebuild/open guarantees.
- [x] Build `NestCore` and `EggsInWild`.
