# TODO — Repository

**Current status (B12):** [ordered roadmap](ROADMAP.md) · [detailed implementation plan](IMPLEMENTATION_PLAN.md) · [qualification ledger](ci/B12_BASELINE.md) · [build and runtime QA](BUILD_AND_QA.md). B01–B11 and Dev debug recovery exist in PR #9; B13 action control source implemented; B21 selection transaction portable qualified; B23 male clone loading and Release materialization portable qualified; B15 lifecycle portable qualified; B24 preview ownership portable qualified; B14 capability-limited safe navigation implemented; B16 safe rebuild/registration portable qualified; B17 capability adapters portable qualified; B19 native fallback portable checks passed (M02 pending); B20 widget safety all six hosted workflows passed; B25 shared object sprite pipeline portable checks passed (M02 pending); B26 dependency-aware invalidation and incubator refresh source implemented; B27 is next after B26 portable qualification. The original LMH-specific phases below are historical. R1 normalization source changes exist, but the legacy R1 verifier was reconciled in B13 and passes; full game builds remain pending.

## Repo Phase R1 — GMCM id/i18n Normalization

- [x] Phase R1A: Define repo GMCM id and i18n normalization rules in docs
- [x] Phase R1B: Normalize LetMeHatch GMCM ids and i18n keys
- [x] Phase R1C: Prune RoosterControl legacy GMCM i18n aliases
- [x] Phase R1D: Verify EggsInWild GMCM ids already normalized
- [x] Phase R1E: Finalize repo GMCM id/i18n normalization

See [Refactor/R1 Documentation](refactor/Repo-wide_GMCM_ID_i18n_Normalization_R1E.md) for full details.

---

## Repo Phase R2 — Monolithic File Splits

### EggsInWild

All four source-placement checks pass (B03). Fresh full build qualification remains pending.

- [x] EIW-R2-1: Split DebugKnobs config types into files
- [x] EIW-R2-2: Split WeggVerifier helper types into files
- [x] EIW-R2-3: Extract Dump* models from AnimalNotesOrchestrator
- [x] EIW-R2-4: Split AnimalNotesOrchestrator into partial files

### LetMeHatch

Both source-placement checks pass (B04). Fresh full build qualification remains pending.

- [x] LMH-R2-1: Move #region Eggs into partial file
- [x] LMH-R2-2: Move #region Items into partial file

### RoosterControl

Both source-placement checks pass (B05). Fresh full build qualification remains pending.

- [x] RC-R2-1: Extract debug record models into file
- [x] RC-R2-2: Split debug methods into partial file

**Reference**: [Repo-wide R2 Documentation](refactor/Repo-wide_R2_Monolithic_File_Splits.md)
