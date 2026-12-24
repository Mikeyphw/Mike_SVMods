# CHECKLIST — Repository

**Current status (B12):** [ordered roadmap](ROADMAP.md) · [detailed implementation plan](IMPLEMENTATION_PLAN.md) · [qualification ledger](ci/B12_BASELINE.md) · [build and runtime QA](BUILD_AND_QA.md). B01–B11 and Dev debug recovery exist in PR #9; B13 action control source implemented; B21 is next after portable qualification. The original LMH-specific phases below are historical. R1 normalization source changes exist, but the legacy R1 verifier was reconciled in B13 and passes; full game builds remain pending.

## Repo Phase R1 — GMCM id/i18n Normalization

See [Refactor/R1 Documentation](refactor/Repo-wide_GMCM_ID_i18n_Normalization_R1E.md) for full checklist.

## Repo Phase R2 — Monolithic File Splits

### EggsInWild

All four source-placement checks pass (B03). Fresh full build qualification remains pending.

| Phase | Status |
|-------|--------|
| EIW-R2-1: Split DebugKnobs config types | Source placement passed |
| EIW-R2-2: Split WeggVerifier helper types | Source placement passed |
| EIW-R2-3: Extract Dump* models | Source placement passed |
| EIW-R2-4: Split AnimalNotesOrchestrator | Source placement passed |

### LetMeHatch

Both source-placement checks pass (B04). Fresh full build qualification remains pending.

| Phase | Status |
|-------|--------|
| LMH-R2-1: Move #region Eggs | Source placement passed |
| LMH-R2-2: Move #region Items | Source placement passed |

### RoosterControl

Both source-placement checks pass (B05). Fresh full build qualification remains pending.

| Phase | Status |
|-------|--------|
| RC-R2-1: Extract debug record models | Source placement passed |
| RC-R2-2: Split debug methods | Source placement passed |

**Reference**: [Repo-wide R2 Documentation](refactor/Repo-wide_R2_Monolithic_File_Splits.md)

## Scope
## Phase 0 — Keep docs in sync
- [ ] Update `docs/PLAN.md`, `docs/CHECKLIST.md`, `docs/TODO.md` as phases/steps complete.
- [x] Group debug controls under the debug hub (including Dev-only child pages); live validation pending.
- [x] Keep option IDs stable forever (translation keys and field IDs depend on this).
## Phase 3 — Baseline GMCM menu via NestCore host + DSL
- [x] Remove/retire legacy GMCM UI plumbing in favor of NestCore host + DSL.
- [x] Wire `GmcmConfigHost` in `GameLaunched`; if GMCM missing, return.
- [x] Build pages: `root`, `cloning`, `colors`, `breeding`, `advanced`, `debug`.
- [x] Bind scalar options with stable `optionId`s; put all logging/show-debug toggles on `debug`.
- [x] Add i18n keys under `config.*`; use `onSaved` only if cache refresh is needed.
## Phase 7A — Dynamic per-pack/per-animal toggles (low risk)
- [x] Add page `edits` populated from LMH’s known sources (packs/animal keys).
- [x] Render one toggle per entry with custom label funcs (friendly name fallback to key).
- [x] Use default-vs-override dictionary storage (remove key when equals default).
- [x] Rebuild on `SaveLoaded` so dynamic sources are available.
- [x] Keep option IDs stable using NestCore dynamic ID helper.
## Phase 7B — Egg color controls (medium risk)
- [x] Keep scalar toggles on `colors` page (`ChangeEggColors`, `LinkAnimalColorToEgg`).
- [x] Add page `eggPalette` to control allowed color families per egg item (`EggColors`).
- [x] Add page `eggColorOverrides` to force a fixed color per egg item (`EggColors_ColorObject`) with GMCM Options when available (fallback to native GMCM).
- [x] Keep UI bounded; enumerate eggs from `Data/FarmAnimals` + `Data/Objects` with config fallback.
- [x] Use stable element IDs derived from eggId + color key via `GmcmDynamicIds`.


## Phase 7C — ItemToClone editor (highest risk; bounded UI)
- [x] Add index page `itemMappings` with sub-pages per clone type.
- [x] Populate animal list from `AnimalVanillaItemRelationOrder` when available (fallback to non-vanilla animals).
- [x] Use curated dropdowns for known choices + a “Custom…” fallback text entry.
- [x] Normalize IDs (strip qualifiers like `(O)`) and apply overrides at runtime.
- [x] Keep config clean: remove overrides when equal to computed defaults.

### Phase 6 — Dynamic per-clone texture loader (flagged)
- [x] Add `DynamicCloneObjectTextureLoader` (B09 object-texture source).
- [x] Register loader in content pipeline (B09).
- [ ] Qualify full game-dependent builds; male pack texture routing remains B23.
