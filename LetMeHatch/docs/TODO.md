# LetMeHatch TODO

**B12 current status:** B04 source split verified (2/2). B09 dynamic **object** textures delivered; B23 implements male content-pack texture loading and Release materialization; [game qualification pending](../../docs/ci/B23_MALE_CLONE_TEXTURES.md). B10 active menu is `lmh.editorHub` (breeding, colors, mappings, settings, Dev debug); independent-editor phases below are history. B24–B26 track texture ownership/parity/invalidation; B28–B30 track localization. Full game builds and rendered texture checks remain open. See [roadmap](../../docs/ROADMAP.md), [qualification ledger](../../docs/ci/B12_BASELINE.md) and [QA matrix](../../docs/BUILD_AND_QA.md). Historical checkmarks do not qualify the current commit.

- [x] Phase 8: finalize dynamic textures migration (B09 implementation)
- [x] Phase 9: legacy cleanup + tint parity + cache invalidation (B09 implementation)
- [ ] Phase 8–9: game-dependent build and in-game qualification ([B09 audit](TEXTURE_MIGRATION.md))
- [x] Gate LetMeHatch dev-only code behind `LMH_DEV` (built via `dotnet build -c Dev`).
- [x] Phase 10: tint modes + clone texture diagnostics
- [x] Phase 11: no-behavior-change cleanup + NestCore-first loader refactor
- [x] Phase 12: breeding correctness + invariants (male clone never lays, RNG unification)
- [x] Phase 13: introduce BreedingPlan (planner + executor split)
- [x] Add Core records: BreedingPlan, BreedingPairPlan, BreedingMutation.
- [x] Add contracts: IBreedingPlanner, IBreedingPlanExecutor.
- [x] Implement planner reproducing current selection (no behavior drift).
- [x] Implement executor applying canonical egg-domain rebuild (destructive by design).
- [x] Wire breeding pipeline: inputs → plan → apply (flag optional).


## Phase 14
- [x] Egg-domain-only destructive rebuild (preserve non-egg produce)
- [x] Track LMH-managed egg ids (CustomFields) and only clear LMH state
- [x] Coop-scoped male counts
- [x] Add diagnostics + perf index

## Phase 15
- [x] Add tests: validator, executor invariants, coop index.
- [x] Add breeding debug console commands (plan dump, coop index dump, validate).
- [x] Add BreedingPlanValidator and wire validation before apply.


## Phase 16
- [x] Stable BreedingPlan dump DTOs + serializer (no DateOnly in JSON)
- [x] More invariants tests: fertilized path + LMH-managed egg tracking
- [x] Keep managed egg tracking consistent with EggItemIds

## Phase 18B
- [x] Standardize LetMeHatch GMCM DSL usage (bound options for direct config members).
- [x] Keep dynamic/dictionary GMCM controls on manual/unbound APIs only.
- [x] Use GMCM page batching helpers where safe for repeated page registration.
- [ ] Run full build gate after GMCM DSL standardization.

## Phase 18D
- [x] Mark LetMeHatch docs aligned with repo-wide GMCM convention.

## Phase 18E
- [x] Final GMCM validation pass completed (no fake-bool action controls; no inline `ModEntry` GMCM layout body).

## Duplicate StardewUI shells
- [x] Phase SUI-SML-1: add inert `LmhBreedingEditor.sml`
- [x] Phase SUI-SML-2: add inert `LmhColorsEditor.sml`
- [x] Phase SUI-SML-3: add inert `LmhAdvancedMappingsEditor.sml`
- [x] Shared editors wired into consolidated B10 hub; individual menu registration is superseded.

## StardewUI breeding migration
- [x] Phase SUI-1: extract shared breeding editor service/catalog and route GMCM breeding snapshots through it
- [x] Verify Phase SUI-1 build gates
- [x] Phase SUI-2: register duplicate StardewUI breeding editor and GMCM launcher
- [x] Verify Phase SUI-2 build gates
- [x] Phase SUI-3: register duplicate StardewUI colors editor and GMCM launcher
- [x] Verify Phase SUI-3 build gates
- [x] Phase SUI-4: register duplicate StardewUI advanced item mappings editor and GMCM launcher
- [x] Verify Phase SUI-4 build gates

## R2 — Monolithic file splits

B04: both LetMeHatch source-placement phases pass. All 17 Eggs and 27 Items methods were moved unchanged; the existing base fields, property and constructor remain in `ItemManager.cs`. Full game-dependent build qualification remains pending.

### Phase LMH-R2-1 — Move #region Eggs into partial file
- [x] Convert `ItemManager` to `partial class`
- [x] Create `ItemManager.Eggs.cs`
- [x] Move `#region Eggs` block to new file
- [x] Pass strengthened R2 source-placement gate
- [ ] Run full build gate
- [x] Source split included in combined B04 commit

### Phase LMH-R2-2 — Move #region Items into partial file
- [x] Create `ItemManager.Items.cs`
- [x] Move `#region Items` block to new file
- [x] Pass strengthened R2 source-placement gate
- [ ] Run full build gate
- [x] Source split included in combined B04 commit
