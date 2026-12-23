# Final roadmap

**Snapshot date:** 2026-12-23. **Baseline:** PR #9, head `4e01cae21f3faccf1feb50f9539d3a4f19bfe0c7`.

The identifiers below preserve the numbering established during the audits; **run order is deliberately different from numerical order**. B12 reconciles the documentation and records baseline evidence; B13 has an action-control implementation pending game qualification; B21 has a transactional provider implementation pending game qualification; B23 is portable-qualified (game qualification pending); B15 is portable-qualified (game qualification pending); B24 is portable-qualified (game qualification pending); B14 implements capability-limited safe navigation (portable-qualified; game qualification pending); B16 safe rebuild and registration is portable-qualified (game qualification pending); B17 capability-aware adapters portable-qualified (game qualification pending); B19 native fallback controls portable checks passed (M02 and game qualification pending); B20 widget safety all six hosted workflows passed (game qualification pending); B25 shared object sprite pipeline portable checks passed (M02 and game qualification pending at B26 implementation); B26 dependency-aware invalidation and incubator refresh source implemented (hosted and game qualification pending); later batches are planned. B01–B11 and the debug-page recovery are present in the PR but not merged at this snapshot.

## Baseline / completed overlays

| Batch | Delivered at baseline | Commit (short) | Remaining gate |
|---|---|---|---|
| B01 | Hosted 12-node M02 native .NET DAG, independent node receipts and TRX handoffs | d6275533a747 | Preserve 12-node gate; scope is portable, non-release |
| B02 | R2 type/method ownership verification | ac9b791f24fc | Keep verifier green and declare future file moves |
| B03 | EggsInWild AnimalNotesOrchestrator partial split; all four placement gates | d4c5a31756af | Full game build |
| B04 | LetMeHatch ItemManager Eggs/Items partial split, 44 methods preserved | e5878ce8ba74 | Full game build |
| B05 | RoosterControl RoosterHelper debug partial split | 1e24d2bb75ee | Full Dev/Release build |
| B06 | Expanded portable coverage across Linux and Windows | 3c1aa0b21739 | Maintain test coverage |
| B07 | Portable production coverage with byte-identical attachment deduplication | 714e5a4dae8e, 35b96e336b8f | Preserve measured baseline and receipts |
| B08 | RoosterControl compatibility catalog and fertilized mapping hardening | e9add9e24941 | In-game compatibility/mapping QA |
| B09 | Dynamic clone object texture migration | 956cf94b5c46 | Game-dependent build, actual rendered textures; male animal routes not migrated |
| B10 | Consolidated editor lifecycle and draft handling | e2ba045a8ca6 | Live editor navigation, errors, dirty guards, repeated opens |
| B11 | NestCore helpers and GMCM localization | d52fb7f319a4 | Runtime localization, async dispatch and Dev/Release builds |
| EIW debug recovery | Restored five historical Dev debug page definitions (hub + four child pages); maintained guards and typed registrations | 4e01cae21f3f | Full Dev build/runtime, Release absence |

All six PR-triggered runs at the recorded head completed successfully (see [B12 qualification ledger](ci/B12_BASELINE.md)). This is **not** proof that game-dependent code compiles/runs or a release is safe. Check the latest head again.

## Ordered implementation queue

**Next implementation:** B32, after B22 hosted checks. Game/runtime qualification remains open; do not treat the queue as release qualification.

| Order | Batch | Deliverable | Priority | Prerequisites |
|---:|---|---|---|---|
| 1 | B12 | Status reconciliation, baseline tests and qualification ledger — delivered, outstanding qualification tracked in ledger | High | Baseline |
| 2 | B13 | Real GMCM action controls; source implemented, [runtime qualification pending](ci/B13_GMCM_ACTIONS.md) | Critical | B12 |
| 3 | B21 | RoosterControl single provider/all-provider selection and transactional saving — portable qualified, [game qualification pending](ci/B21_PROVIDER_SELECTION.md) | Critical | B13 (queue priority; domain tests independent) |
| 4 | B23 | Male clone asset loader + Release integration texture/locales materialization — portable-qualified, [game qualification pending](ci/B23_MALE_CLONE_TEXTURES.md) | Critical | B12 |
| 5 | B15 | StardewUI controller/HUD lifecycle and resource-release contracts — portable-qualified, [game qualification pending](ci/B15_STARDEWUI_LIFECYCLE.md) | High | B12 |
| 6 | B24 | LMH generated texture ownership and bounded/unified preview/swatch lifetime — portable-qualified, [game qualification pending](ci/B24_PREVIEW_OWNERSHIP.md) | High | B15 |
| 7 | B14 | GMCM ↔ StardewUI handoff and draft preservation — fail-closed fallback implemented, [qualification pending](ci/B14_SAFE_MENU_HANDOFF.md) | High | B13, B15 |
| 8 | B16 | Transactional layouts and safe rebuild/asset registration — [portable-qualified](ci/B16_SAFE_REBUILD.md) | High | B14, B15 |
| 9 | B17 | Capability-aware GMCM / GMCM Options / StardewUI API adapters — [portable-qualified](ci/B17_OPTIONAL_API_CAPABILITIES.md) | Medium | B13, B16 |
| 10 | B19 | Automatic optional GMCM Options fallbacks — [portable checks passed; M02 pending](ci/B19_NATIVE_GMCM_FALLBACK.md) | High | B17 |
| 11 | B20 | Harden image/color controls, dynamic paragraphs and styling — [portable checks passed; remaining hosted gates pending](ci/B20_WIDGET_SAFETY.md) | High | B19, B21 |
| 12 | B25 | Shared crop/source/tint pipeline; preview/gameplay parity — [portable checks passed; M02 pending](ci/B25_SHARED_SPRITE_PIPELINE.md) | High | B23, B24 |
| 13 | B26 | Dependency-aware invalidation and EggsInWild incubator refresh — [source implemented; hosted pending](ci/B26_ASSET_REFRESH.md) | High | B25 |
| 14 | B27 | Locale-aware translation service; direct caller migration — [source implemented; hosted pending](ci/B27_LOCALE_TRANSLATION.md) | High | B16 |
| 15 | B28 | Gameplay/pack translations and game display names — [source implemented; hosted pending](ci/B28_GAMEPLAY_LOCALIZATION.md) | High | B27 |
| 16 | B29 | Consolidated StardewUI editor localization — [source implemented; hosted and live UI qualification pending](ci/B29_EDITOR_LOCALIZATION.md) | High | B14, B27, B28 |
| 17 | B30 | Brazilian Portuguese catalog completion — [source implemented; hosted and in-game qualification pending](ci/B30_PT_BR_LOCALIZATION.md) | Medium | B28, B29 |
| 18 | B31 | Asset registration/path safety and real provider previews — [source implemented; hosted and in-game qualification pending](ci/B31_ASSET_REGISTRY.md) | Medium | B20, B23, B25, B26 |
| 19 | B18 | Per-screen UI ownership, accessibility, focus, async game-thread dispatch — [source implemented; hosted and game qualification pending](ci/B18_SCREEN_SESSION.md) | Medium | B14, B15, B29 |
| 20 | B22 | UI/GMCM Options integration regression suite and smoke matrix — [source implemented; hosted and game qualification pending](ci/B22_UI_REGRESSION.md) | High | B13–B21 that affect UI, B18 |
| 21 | B32 | Combined qualification, packaging, localization & texture matrix | High | B22, B23–B31 |

Dependencies are hard only where they constrain safe architecture; independent tasks can be moved earlier when the user requests. B13 and B21 fix active gameplay/UI behavior first; B23 should not be deferred behind cosmetic UI work. B15 precedes B24 so owned resources have a reliable disposal path. B18 is later because localization and menu navigation contracts are established first. B22/B32 are final acceptance batches, not permission to postpone adding tests in individual changes.

## Milestones and exit criteria

| Milestone | Batches | Exit criteria |
|---|---|---|
| M0 — trustworthy baseline | B12 | Current head verified; source/portable gates, remaining build checks explicit; stale docs reconciled without undoing prior work |
| M1 — blockers resolved | B13, B21, B23, B15, B24 | Launchers respond once, all-provider state survives saving, male textures resolve in Dev/Release staging, controls/preview resources release correctly |
| M2 — UI parity and safety | B14, B16, B17, B19, B20 | Editor/GMCM round trip preserves unsaved state; safe rebuilds; dependency absence falls back without losing functional controls |
| M3 — texture correctness | B25, B26, B31 | Shared visual pipeline, targeted invalidation, validated asset registry and preview bounds, no stale/borrowed-disposed textures |
| M4 — localization | B27–B30 | Locale changes work independently of optional mods, all human-facing texts and dynamic keys resolve, meaningful PT-BR coverage and layout checks |
| M5 — final acceptance | B18, B22, B32 | Per-screen/input accessibility, regression matrix, actual Dev/Release builds and gameplay smoke, packaged assets and no regressions in required CI |

## Status bookkeeping

- Source admission, portable unit/coverage execution, game-reference compile, and interactive runtime acceptance are separate states.
- Never mark a milestone passed merely because its source checks pass. The supplied DLL archives improve the prospects of a compile gate but do not supply a full SDK/runtime/game installation.
- Record exact commit + run attempt, configuration, tool versions, installed mod combination, and any blocked tests before promotion.
- No estimate of calendar time or guarantee of successful release is implied. Keep a batch open if a real invariant cannot be validated.

Detailed specifications: [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md). Evidence: [B12 qualification ledger](ci/B12_BASELINE.md). Qualification: [BUILD_AND_QA.md](BUILD_AND_QA.md).
