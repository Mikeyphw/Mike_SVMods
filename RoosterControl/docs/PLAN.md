# RoosterControl Plan

**B12 current status:** B05 source split verified (2/2); B08 compatibility catalog and fertilized mapping source/portable qualification delivered. B10 active menu is `rooster.editorHub` (compat, produce, settings, Dev debug); independent-editor phases below are history. Preserve current GMCM fallback; B21 implements a single provider selection and transactional saving; [qualification pending](../../docs/ci/B21_PROVIDER_SELECTION.md). B20/B31 visual controls and B28–B30 localization remain open. Full game build and runtime compat matrix remain open. See [roadmap](../../docs/ROADMAP.md), [qualification ledger](../../docs/ci/B12_BASELINE.md) and [QA matrix](../../docs/BUILD_AND_QA.md). Historical checkmarks do not qualify the current commit.

This document is the authoritative phased plan for RoosterControl.  
Rules:
- Each phase is 3–7 concrete steps.
- `CHECKLIST.md` tracks completion.
- `TODO.md` tracks upcoming work items and decisions.


## Status

- Current: **Phase 15 — manual in-game QA and hosted test qualification**
- Last completed: **Phase 15 — Steps 3–7 implemented (B08; see [COMPAT_MATRIX.md](COMPAT_MATRIX.md))**

## Goals

1) **Deterministic daily hatching/produce** decisions (stable across reloads).
2) **Compat catalogs** that allow multiple mods to contribute:
   - **Egg sources** per logical `EggKind` (including fertilized + rooster eggs).
   - **Rooster sources** (provider-owned `Data/FarmAnimals` keys + breeding/egg-layer roles).
3) **User choice** for conflicts:
   - Mods that change vanilla eggs (blue eggs, large eggs, fertilized variants, etc) often conflict due to load order.
   - RoosterControl provides **per-save selection** and **cycling** so users can pick the active source and switch when desired.
4) **Expandable**: CP packs can add new sources without requiring code updates.

## Key assets (CP-patchable)

RoosterControl exposes two assets which Content Patcher can edit/replace:

- `Mods/<UniqueID>/compat/egg_sources`
- `Mods/<UniqueID>/compat/rooster_sources`

The built-in defaults are generated in code:
- `Application/Compat/CompatDefaults.cs`

Models:
- `Application/Compat/CompatCatalogModels.cs`

## Phase status summary

- Phase 16A–16D: in progress (GMCM standardization slice)
- Phases 0–7: complete (GMCM foundations + deterministic produce/hatching pipeline).
- Phase 8: complete (compat catalogs + CP-patchable assets).
- Phase 9A: complete (per-save selection state + catalog loading + list command).
- Phase 9B: complete (cycling + apply selections to runtime).
- Phase 10: DONE (late apply + validation/diagnostics).
- Phase 11: DONE (fertilized egg synthesis + tests).
- Phase 12: DONE (GMCM compat selection UI).

---

## Phase 8 — Compat catalogs + CP-patchable assets (DONE)

Steps:
1) Define compat catalog models for egg sources + rooster sources.
2) Provide in-code defaults.
3) Expose CP-patchable mod assets:
   - `Mods/<UniqueID>/compat/egg_sources`
   - `Mods/<UniqueID>/compat/rooster_sources`
4) Ship JSON reference copies under `data/compat/`.

Acceptance:
- Assets exist and can be patched by CP packs.

---

## Phase 9A — Selections + catalog loading (read-only) (DELIVERED)

Goal: Load catalogs, maintain a per-save selection state, validate/repair it, and provide visibility via commands.  
No runtime behavior changes yet.

Steps:
1) Add per-save compat selection payload:
   - selected egg source per `EggKind`
   - enabled rooster providers (union)
2) Load catalogs from mod assets:
   - `Mods/<UniqueID>/compat/egg_sources`
   - `Mods/<UniqueID>/compat/rooster_sources`
3) Repair invalid/missing selections deterministically.
4) Add a read-only command:
   - `ra_compat list`
5) Update docs (`PLAN.md`, `CHECKLIST.md`, `TODO.md`).

Code:
- `Application/Compat/CompatSelectionState.cs`
- `Application/Compat/CompatSelectionService.cs`
- `Application/RoosterCoordinator.CompatCommands.cs`
- `Application/State/RoosterControlSaveState.cs`
- `Application/RoosterCoordinator.cs`

Acceptance:
- No gameplay changes.
- `ra_compat list` shows catalogs + current per-save selections.
- Selections persist in save data.

---

## Phase 9B — Cycling + apply selections to runtime (DONE)

Goal: Make selections affect gameplay and allow cycling (user choice).

Steps:
1) Add cycling commands:
   - `ra_compat cycle-egg <EggKind> [prev]`
   - `ra_compat cycle-rooster [prev]` (single-provider mode cycling)
   - `ra_compat enable-all-roosters` (union mode; enable all providers)
2) Persist changes immediately to save data.
3) Apply selections to runtime:
   - Apply selected egg IDs to in-memory rooster egg entries (Normal/Large/Fertilized) so planning + asset edits use them.
   - Apply enabled rooster provider keys to coop rooster scanning (remove hardcoded rooster key list).
4) Ensure day-start ordering sets DailyLuck before rooster setup.
5) Update PLAN/CHECKLIST/TODO to mark 9B done and outline Phase 10+.

Code touchpoints (expected):
- `Helpers/RoosterControl.cs` (rooster scanning + egg resolution hooks)
- `Application/RoosterCoordinator.Hatching.cs` (setup order + data loads)
- `Application/Assets/*` (egg/farm-animal edits based on selected IDs)

Acceptance:
- Cycling changes observable egg/rooster behavior without needing mod load-order changes.
- Works with one compat mod or multiple simultaneously.

---

## Phase 10 — Apply selections late (conflict-minimizing) (DONE)

Goal: resolve `FarmAnimalRef` sources after all CP edits and RoosterControl asset edits run at a safe late priority.

Steps:
1) Late apply resolution (DONE):
   - Always resolve `FarmAnimalRef` egg sources against the *post-edit* `Data/FarmAnimals` snapshot.
   - Only apply compat selections to runtime after `DayStarted` so RoosterControl's late `Data/FarmAnimals` editor has run.
   - Ensure refresh paths (plan/daily systems/location refresh) re-apply selections using the same loaded `Data/FarmAnimals`.
2) Diagnostics (DONE): explain what resolved value was used and why.
3) Optional validate (DONE): add `ra_compat validate` (read-only) FarmAnimalRef report with summary output.

---

## Phase 11 — Fertilized egg strategy

Goal: If a provider doesn’t ship fertilized eggs, RoosterControl creates them.

Steps:
1) Prefer native fertilized eggs if available.
2) Otherwise clone a fertilized variant into `Data/Objects`.
3) Wire selection so fertilized mapping follows chosen egg sources.

Code:
- `Application/FertilizedEggs/*`
- `Application/Assets/FertilizedEggsAssetEditor.cs`

---

## Phase 12 — GMCM UI for compat selections (DONE)

Goal: expose selections/cycling via GMCM with validation.

Steps:
1) GMCM “Compat” page lists egg kinds and rooster providers.
2) When GMCMOptions is installed, egg sources use an arrow-cycle picker (fallback to drop-down).
3) Show validation summary + inline per-selection notes.

---

## Phase 13 — Release hardening

Goal: stabilize behavior and error handling for a clean release.

Steps:
1) Audit fail-fast checks (NestCore presence, required integrations) and ensure errors are actionable.
2) Harden selection repair + persistence paths (no silent fallbacks; clear logs for repairs/no-ops).
3) Performance pass: avoid redundant invalidations/edits; ensure batching is used consistently.
   - Use NestCore invalidation batching + refresh coalescing on location change (avoid per-warp invalidation spam).
   - Avoid invalidating Data/Objects on compat changes unless fertilized egg edits are active (FemaleEggs present).
4) Add “safe defaults” for edge cases (empty catalogs, missing providers, missing assets) with clear logging.
   - Ensure coop rooster scan overrides are always set/cleared from enabled providers (avoid stale overrides).
5) Verify build/test workflow (solution build + unit tests); fix any lingering warnings that hide real errors.
   - Add `RoosterControl/scripts/verify.sh` for Linux: restore + build + tests with minimal output.
   - Add `ra_compat status` for a single-block health + selection dump.
   - Localize GMCM "no valid sources found" messaging.
6) Update docs: upgrade notes + release checklist.

---

## Phase 14 — UX polish (non-optional)

Goal: make GMCM compat UX clearer and more discoverable without adding new core mechanics.

Steps:
1) Reorganize GMCM “Compat” page layout (grouping, headings, spacing).
2) Improve picker affordances (icons/labels) and ensure consistent fallback when GMCMOptions is absent.
3) Add reset affordances (reset all compat selections; reset per-egg-kind; reset rooster providers).
4) Make validation messaging more actionable (what changed, what to do next), while keeping it non-spammy.
5) Add small quality-of-life toggles where they reduce friction (e.g., “All providers” as a dedicated toggle instead of a cycle entry).

---

## Phase 15 — Compat test matrix + content-pack examples

Goal: document and regression-test compat behaviors, and provide “known-good” templates for contributors.

Steps:
1) Write a compat matrix doc listing known egg/rooster-related mods and expected integration outcomes.
2) Add example content packs/templates for egg sources + rooster providers (JSON templates + schema notes).
3) Add reference examples for common patterns (exact match, prefix/regex routing, gating predicates).
4) Add unit tests for catalog loading + deterministic selection repair (no game runtime required).
5) Add tests for fertilized mapping determinism across chosen egg sources (incl. “native vs synthesized”).
6) Add smoke-test notes + manual QA checklist (save load, day start, GMCM edits, command usage).
7) Update docs to point mod authors to the templates and the compat matrix.

---

## Phase 16A — Adopt NestCore GMCM batching helpers

Goal: use tiny NestCore DSL improvements to reduce repeated GMCM layout/link code before extracting pages.

Steps:
1. Consume NestCore `Links(...)` helper from the RoosterControl root GMCM page.
2. Keep all existing page ids, option ids, and i18n keys unchanged.
3. Do not change compat/females/rooster runtime behavior.

## Phase SUI-SML-1 — Duplicate compat editor shell

Goal: add an inert StardewUI compat editor `.sml` shell and lock the future viewmodel contract without wiring code yet.

Steps:
1. Add `assets/views/RoosterCompatEditor.sml`.
2. Keep the shell inert: no host/menu/GMCM wiring in this phase.
3. Use only the safe StardewUI markup subset already proven in repo runtime.
4. Record that code wiring is deferred.

## Phase SUI-SML-2 — Duplicate females editor shell

Goal: add an inert StardewUI females editor `.sml` shell and lock the future viewmodel contract without wiring code yet.

Steps:
1. Add `assets/views/RoosterFemalesEditor.sml`.
2. Keep the shell inert: no host/menu/GMCM wiring in this phase.
3. Reuse the same safe markup subset as the existing shipped RoosterControl and EggsInWild views.
4. Record that code wiring is deferred.

## Phase SUI-1 — Shared compat editor extraction

Goal: extract shared compat editor snapshot, summary, validation, and apply logic for GMCM and future StardewUI reuse without changing current GMCM page IDs or behavior.

Steps:
1. Add `Integrations/StardewUi/Compat/RoosterCompatEditorService.cs`.
2. Add `Integrations/StardewUi/Compat/RoosterCompatEditorCatalog.cs` with immutable snapshot/draft records.
3. Route GMCM compat summary and per-selection validation reads through the shared service.
4. Add service tests covering snapshot load, summary generation, and draft apply behavior.
5. Mark GMCM compat as retained; StardewUI wiring remains a later phase.

## Phase SUI-2 — Duplicate compat editor wiring

Goal: register the duplicate StardewUI compat editor on the existing host and add a GMCM launcher action without removing the GMCM compat page.

Steps:
1. Register menu id `rooster.compat.editor` alongside the existing White rooster StardewUI editor.
2. Back the menu with `RoosterCompatEditorViewModel` and persist changes through the existing compat save/apply path.
3. Add a root GMCM action `compat.openStardewUi` plus availability/status text.

## Phase SUI-3 — Duplicate females editor wiring

Goal: register the duplicate StardewUI females editor on the existing host and add a GMCM launcher action without removing the GMCM females page.

Steps:
1. Add `Integrations/StardewUi/Females/RoosterFemalesEditorService.cs` and `RoosterFemalesEditorViewModel.cs`.
2. Register menu id `rooster.females.editor` alongside the existing White rooster and compat StardewUI editors.
3. Back the menu with the shared females editor service and persist changes through the existing female-assignment planning path.
4. Add a root GMCM action `females.openStardewUi` plus availability/status text.
5. Keep the GMCM females page intact; mark removal as deferred.
4. Keep the GMCM compat page and all current IDs unchanged.
4. Update `docs/CHECKLIST.md` and `docs/TODO.md`.
5. Verify `RoosterControl` and solution builds cleanly.

Acceptance:
* Root page link registration uses batched helper(s).
* No GMCM ids or config behavior changes.
* Build passes.

## Phase 16B — Extract static GMCM pages

Goal: move root/probabilities/debug page definitions out of `RoosterCoordinator.Gmcm.cs` into dedicated GMCM page helper classes.

Steps:
1. Add `Integrations/Gmcm/Pages/RoosterRootPage.cs`.
2. Add `Integrations/Gmcm/Pages/RoosterProbabilitiesPage.cs`.
3. Add `Integrations/Gmcm/Pages/RoosterDebugPage.cs`.
4. Update `DefineGmcmLayout(...)` to delegate to those page helper classes.
5. Keep `compat` and `females` pages in the coordinator for now.
6. Update docs and verify build.

Acceptance:
* `RoosterCoordinator.Gmcm.cs` no longer contains inline root/probabilities/debug page bodies.
* All page ids and option ids are unchanged.
* Build passes.

## Phase 16C — Extract rooster-type GMCM pages

Goal: move rooster subpage registration and rooster-page content into a dedicated helper.

Steps:
1. Add `Integrations/Gmcm/Pages/RoosterTypePages.cs`.
2. Move rooster-page registration and editor logic into that helper.
3. Add minimal coordinator access needed for translation/config access only.
4. Keep `compat` and `females` pages in the coordinator.
5. Update docs and verify build.

Acceptance:
* `RoosterCoordinator.Gmcm.cs` no longer owns rooster page registration or rooster-page content.
* Rooster page ids and option ids are unchanged.
* Build passes.

## Phase 16D — Add RoosterControl GMCM orchestrator

Goal: introduce a dedicated GMCM layout orchestrator so the coordinator stops owning menu composition.

Steps:
1. Add `Integrations/Gmcm/RoosterControlGmcmMenu.cs`.
2. Move overall layout composition into that class.
3. Keep coordinator ownership only for host setup, rebuild/save/reset, and the still-coupled `compat`/`females` page delegates.
4. Replace direct `DefineGmcmLayout(...)` usage with the orchestrator.
5. Update docs and verify build.

Acceptance:
* `RoosterControlGmcmMenu` becomes the single GMCM layout orchestrator.
* `compat` and `females` remain on the coordinator.
* No GMCM ids change.
* Build passes.

---

## Deferred after Phase 16D

* Decide whether `compat` should remain in the coordinator due world/runtime coupling.
* Decide whether `females` should remain in the coordinator due plan/runtime coupling.
* Consider a NestCore-first action/button DSL primitive before attempting repo-wide GMCM action standardization.

## Phase 17 — GMCM page ownership decision

Goal: determine whether `compat` and `females` should be extracted into `Integrations/Gmcm/Pages/*` or intentionally remain coordinator-owned.

Decision rule:
* Extract only if page logic is config/i18n/pure-helper only.
* Keep coordinator-owned if page logic depends on runtime state, compat discovery, orchestration, rebuild flow, or multiple coordinator internals.

Expected default:
* Keep coordinator-owned unless extraction is clearly safe.

### Decision: Phase 17A classification

**compat**: **intentionally coordinator-owned**

Rationale: Kept coordinator-owned because the page depends on runtime/compat/orchestration state beyond config+i18n.

* Uses `Context.IsWorldReady` - runtime state
* Uses `Helper.GameContent.Load<Dictionary<string, FarmAnimalData>>` - game assets
* Accesses `_compatSelection`, `_saveState`, `_invalidations` - coordinator state
* Calls `EnsureCompatInitialized()`, `EnsureRoostersSetup()` - coordinator methods
* Calls `PersistAndApplyCompatChange`, `ApplyCompatSelectionsToRuntime` - runtime mutation
* Accesses `RoosterHelper.Roosters` - runtime state

**females**: **intentionally coordinator-owned**

Rationale: Kept coordinator-owned because the page depends on runtime/compat/orchestration state beyond config+i18n.

* Uses `Context.IsWorldReady` - runtime state
* Uses `Helper.GameContent.Load<Dictionary<string, FarmAnimalData>>` - game assets
* Accesses `_animalExclusions`, `_femaleAssignmentsDirty` - coordinator state
* Calls `EnsureRoostersSetup()`, `ApplyCompatSelectionsToRuntime` - coordinator methods
* Accesses `RoosterHelper.Roosters` - runtime state
* Calls `FemaleAssignmentService.ComputeFemaleAssignmentsPlan` - depends on runtime
* Mutates `Config.FemalesOptions` - config mutation

No further extraction planned unless runtime coupling is removed in a future refactor.

---

## R2 — Monolithic file splits

B05: both RoosterControl source-placement phases pass. The four planned debug methods were moved unchanged, preserving the original `RCTRL_DEV` guards and non-Dev logging availability. Full game-dependent build qualification remains pending.

This section documents the R2 refactoring effort to split monolithic files into smaller, more maintainable files.

### Phase RC-R2-1 — Extract debug record models

- [x] Create `RoosterControl/Helpers/RoosterDebugModels.cs`
- [x] Move 5 debug record types to new file
- [x] Pass strengthened R2 source-placement gate
- [ ] Run full build gate
- [x] Debug record extraction implemented before B05 (source placement verified)

### Phase RC-R2-2 — Split debug methods into partial file

- [x] Convert `RoosterHelper` to `partial class`
- [x] Create `RoosterHelper.Debug.cs`
- [x] Move 4 debug methods to new file
- [x] Pass strengthened R2 source-placement gate
- [ ] Run full build gate
- [x] Commit: `r2-rc-02: split RoosterHelper debug methods into partial file`

**Reference**: [Repo-wide R2 Documentation](../../docs/refactor/Repo-wide_R2_Monolithic_File_Splits.md)


## R5 — StardewUI White Rooster Produce Editor

Goal: add a StardewUI-based editor for White rooster produce entries, opened via a keybind.

Steps:
1. Add config keybind `General.OpenWhiteRoosterProduceEditorKey`.
2. Hook SMAPI input event routing to coordinator.
3. Add StardewUI view + view model for editing 4 produce slots.
4. Open the menu controller on keybind and persist config on close.
