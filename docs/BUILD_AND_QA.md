# Build, tests, and acceptance matrix

This document is a reproducible validation procedure. The user's current reference archives improve compile verification, but no actual full game-dependent build or in-game test was executed during the audits. The B12 execution host has no dotnet SDK. SMAPI, game and multiple MonoGame reference variants are available privately; their assembly compatibility is not yet verified. See [B12 qualification ledger](ci/B12_BASELINE.md).

## 0. Record environment

Record `git rev-parse HEAD`, tree, branch, clean/dirty state, date, OS/arch, SDK selection (including current directory and global.json), installed .NET runtime, SMAPI and game versions, optional mod files/versions and private reference archive hashes. Record the solution/project configuration and build command. Pin evidence to the actual tested head, not the older audit snapshot.

Use disposable save(s); backup before world edits; test the host with allowed mod combinations independently of the client. Use natural save-load/game/title transitions. Do not change users' saves or install untrusted dependencies to force a result.

## 1. Source contracts (no game DLLs required)

From full repository root, read live workflow first. Examples matching CI:

```sh
python3 scripts/validate_mod_manifests.py
python3 -m unittest discover -s scripts/tests -p 'test_*.py'
python3 scripts/devtool_target_ownership.py --json
python3 scripts/devtool_target_jobs.py --json
python3 scripts/check_hosted_dotnet_policy.py
python3 scripts/check_nuget_candidate_policy.py
python3 scripts/check_committed_nuget_locks.py
python3 scripts/check_r06_source_contract.py
python3 scripts/check_r06b_source_contract.py
python3 scripts/devtool_actions_contract.py
python3 scripts/dn03_final_source_contract.py
```

Focused baseline tests (actually passed 2+6+5 cases locally during audit): `test_b09_texture_migration.py`, `test_b11_nestcore_localization.py`, `test_eiw_dev_debug_pages.py`. Existing R2 type/ownership checks remain required. B22 source tests lint StarML structure and translation references, stable launcher IDs, and named source links alongside existing Dev-only page, optional-capability and asset contracts; pure policy tests should demonstrate behavioral failures rather than only matching strings. Source contract success does not qualify runtime.

## 2. Portable .NET tests and code coverage

Preserve repository global.json, isolated SDK policy and lock provenance. Read exact current workflow before running; the baseline B07/expanded job uses .NET 10.0.100 plus net6 runtime via SDK 6.0.428 on Ubuntu 24.04 and Windows 2022 with `working-directory: .github/r05-sdk10`. M02 independently uses native 12-node graph; do not substitute a generic dotnet command for the hosted receipt validation.

| Suite | Minimum executed per B22 host |
|---|---:|
| RoosterControl.PureTests | 21 |
| EggsInWild.AnimalNotes.Tests | 8 |
| LetMeHatch.Portable.Tests | 209 |
| RoosterControl.Compat.Portable.Tests | 31 |
| EggsInWild.Portable.Tests | 6 |
| Total minimum per host | 275 |

For each suite, from approved policy directory, run locked restore and no-restore test:

```sh
cd .github/r05-sdk10
dotnet --version
dotnet --list-runtimes
dotnet restore ../../Tests/LetMeHatch.Portable.Tests/LetMeHatch.Portable.Tests.csproj --locked-mode --no-http-cache
dotnet test ../../Tests/LetMeHatch.Portable.Tests/LetMeHatch.Portable.Tests.csproj -c Release --no-restore --logger 'trx;LogFileName=tests.trx' --results-directory /PRIVATE/RESULTS/LetMeHatch.Portable.Tests
python3 ../../scripts/verify_dotnet_trx.py --file /PRIVATE/RESULTS/LetMeHatch.Portable.Tests/tests.trx --min-executed 209
```

Replace /PRIVATE paths and suite/count appropriately; all five packages use committed locks. CI workflow records actual host/run identity. Coverage workflow uses Microsoft.CodeCoverage 17.10.0, `--settings .github/coverage/portable.runsettings`, `--collect 'Code Coverage;Format=Cobertura'` and `scripts/verify_portable_coverage.py --repo <root> --results <results> --host <host> --source <actual SHA>` per current workflow. Keep production linked-file evidence anchors; distinguish instrumented line coverage from global code/test completeness. No arbitrary percentage threshold or claimed branch coverage. Extend test counts when adding tests; never decrease to make a failure green.

M02: 12 independent nodes, verified predecessors and artifacts bound to run/attempt/head/host/graph, 4 TRX reports with 21+8 test executions per host = 58 total for that graph. Use reviewed workflow and full rerun on failure, not retry selected jobs with stale attempt artifacts. Preserve existing DN03 source and cross-platform/required checks. Reference baseline docs in [ci/](ci/).

## 3. Full compiler gate (blocked until prerequisites)

B32 supplies an isolated private build/package runner: see [B32 final qualification](ci/B32_FINAL_QUALIFICATION.md). It requires a compatible installation, checks actual PE metadata and package bytes, and never deploys, launches or publishes. The combined smoke matrix now covers 112 scenarios; B22's original 80 UI rows remain independently available.

Obtain the compatible SDKs, NuGet restore dependencies, actual same-version Stardew Valley/SMAPI assemblies, MonoGame.Framework.dll and any other references required by the live MSBuild targets. Do not substitute arbitrary unrelated framework DLLs, rebuild game libraries, or use stubs to claim successful full builds. Inspect Directory.Build.props/targets, `global.json`, and mod project settings including Pathoschild.Stardew.ModBuildConfig 4.4.0 as present at baseline. BuildTool references normally resolve via a verified game directory; if using supplied extracted reference folders, only supported properties/config/root layout and private paths, and confirm target actually compiles references rather than skipping projects.

Compile **NestCore, EggsInWild, LetMeHatch, RoosterControl** in Debug, Release, Dev. Build the game-dependent test projects and optional consumer example where supported. Commands should be set after checking project paths and actual BuildConfig game discovery, e.g.:

```sh
# From the real checkout with SDK and game path configured by the supported BuildConfig mechanism:
dotnet build NestCore/NestCore.csproj -c Release
dotnet build EggsInWild/EggsInWild.csproj -c Release
dotnet build LetMeHatch/LetMeHatch.csproj -c Release
dotnet build RoosterControl/RoosterControl.csproj -c Release
# Repeat in Debug and Dev; record per-project results.
```

Use `--locked-mode` for projects with committed lockfiles; do not generate/commit new lockfiles to bypass failures. Disable automatic deployment/launch when supported/needed for private compile; verify target settings instead of assuming a property. Store logs and binlogs privately; redact machine paths and secrets in any public snippets. Do not upload reference binaries or packages that accidentally contain them. Use package staging with actual build target and verify contents; compile-only DLL staging is not a complete runnable game.

### Build/output acceptance

- All four project outputs built (not just portable projects); list configuration, actual references and compiler results. Dev distributed separately only when intended.
- EIW five debug page definitions/hub + four child registrations and active Dev-only debug controls present only under WEGG_DEV; other mod Dev flags verified. No Dev-only hot reload or debug command in Release; retain legitimate regular logging.
- Generated embedded text/JSON data present as designed; no missing assets due to Release file stripping. Temporary built-in LMH content pack created with all intended locales and expected texture references, same as Dev. StarML/views/sprites/manifest and translations packaged; static asset existence/casing/region inventory. No external game/SMAPI/Harmony/MonoGame DLLs in output/repository changes (verify even indirect copy-local).
- Run relevant pure/game-linked test assemblies and optional consumer example where prerequisites include actual game APIs; never equate compilation to actual launched-game success.

## 4. Runtime dependency scenarios

Choose supported released versions, capture exact versions and logs. Install only compatible optional mods in disposable test environments. Some combinations require NestCore and/or cross-mod dependencies as specified in manifests; don't force unsupported combinations.

| Scenario | Purpose |
|---|---|
| Required dependencies only (no GMCM, no StardewUI, no GMCM Options) | Gameplay/config data remain usable, no discovery crash; no phantom launcher |
| GMCM only | All supported ordinary options editable, correct fallback, worlds/title, save/cancel/reset |
| GMCM + GMCM Options, no StardewUI | Visual vs fallback parity, provider save consistency, color/image/paragraph states. Prefer GMCM Options 2.1.0 for custom swatches; also test the verified older 1.6/2.0 signature on compatible releases. Record actual provider versions and capability results. |
| StardewUI without GMCM | Editors via available keybinds/commands, hardcoded translations resolved even with GMCM absent |
| GMCM + StardewUI, no GMCM Options | Launcher and valid parent/child or explicit fallback; preserve both draft sets |
| GMCM + GMCM Options + StardewUI | Complete hub paths, per-tab save, texture previews, navigation with all integrations |
| Older supported optional API vs current supported release | Narrow proxy discovery; valid alternatives if modern capability absent |
| Content Patcher/custom content pack + supported mods | Source texture/data invalidation; custom item/animal IDs; field ownership |
| Supported splitscreen host/client & multiplayer authority | Screen-specific UI only, no unauthorized writes or leaked session state |

## 5. Manual, game-dependent acceptance checklist

Use [B22 regression and smoke instructions](ci/B22_UI_REGRESSION.md) to generate the 80-row UI matrix and validate logged evidence. This supplements the checklist below; it does not replace game-dependent compilation, actual gameplay/texture checks or B32 release qualification.

Mark PASS/FAIL/BLOCKED/NOT RUN individually with version, configuration, save, actual output, relevant commit and evidence. Do not mark general pass from one scenario.

### UI + save correctness (B13–B22)

- [ ] All three consolidated editor launchers trigger exactly once using mouse; focus/controller path and old API fallback; disabled/world-not-ready not triggered. Open from root/subpage/title/in-save as supported; check at multiple UI scale/resolutions, scrolling, held input, close before dispatch.
- [ ] GMCM unmodified save/reset/cancel cannot trigger action. Editing values in GMCM then opening a StardewUI child and back retains draft or offers explicit safe fallback. Verify parent/page/active unrelated menu identity; no accidental auto-save. Editor Save/Discard/Reload correct; dirty warning on close/outside/escape/keybind; denied close retains state. Controller guard evaluated once, no repeated callbacks. Close while async refresh pending, reopen/new save, no cross-thread view property updates or stale callbacks. Multiple open/close/title cycles count handles/disposal.
- [ ] All-provider save fixture: all→unrelated/unchanged save remains all; all→single and single→all exactly one persisted update; valid subset/removed provider/empty catalogs controlled; reset/cancel unchanged. Repeat visual, fallback, GMCM and StardewUI. Existing save data unchanged without intended edit; repeated Save idempotent. Check runtime selected providers after day start.
- [ ] No GMCM Options: color/choice edit valid and invalid input, selected stale ID retained, zero image choices gracefully safe, plain/dynamic status and styling. Extension installed: image tooltip, label/arrow positions, alpha/swatch, disabled state, keyboard/controller alternatives. Change catalog while menu open; no wrong persisted choice.
- [ ] Repeated save-load, locale, menu and layout rebuilds: no duplicate pages, option IDs, action callbacks, asset prefixes or preload loops; failed definition leaves prior usable layout. HUD Show/Hide/SetPosition/Dispose tested, no leaked drawable or event. Split-screen ownership, busy/error states, focus and long labels.

### Texture / gameplay (B23–B26, B31, B32)

- [ ] Dev and Release built-in 8 male animals: resolve expected adult/baby/shop textures, correct species and dimensions, harvested variant if defined. External pack with explicit texture, cp asset, missing/invalid file gracefully; test asset names with spaces, path casing on Linux/Windows. Pack locale loading in both. Save/read new and old clone IDs unchanged.
- [ ] B09 runtime object sprites: regular, large, fertilized vanilla and custom-string IDs each private dynamic asset/sprite index 0; original object intact; native Meara fertilized bypass retained; machine triggers and object spawning behavior remain.
- [ ] None/Grayscale/Multiply: verify same editor preview vs actual pixels for config override, saved color, cloned color/tag and deterministic fallback; fully/partly transparent pixels, milk gate, invalid/undersized atlas and explicit missing custom sheet. No mutation or disposal of source atlas. Color override remove/save/reset reflects runtime and preview.
- [ ] Stress preview allocation: rapidly switch eggs/modify colors/list modes repeatedly, open/close 20+ times, return/title; monitor tracked allocated/disposed counts (instrumentation Dev-only) and memory trend; ensure no growth in owned handles for closed menu and no ObjectDisposed/graphics-device errors. Validate same texture drawn by other consumer remains valid.
- [ ] CP/content source replacement and invalidation: dependent clones/preview refresh once, no asset recursion; unchanged asset not unnecessarily invalidated. Day start/re-load, Dev texture debug preview/health/stats/clear, failed invalidation retry. Test overlapping game-data edits across EIW/LMH/RC and preserve intended ownership.
- [ ] EggsInWild fern incubator: switch both directions with existing placed incubator, preview, recipe and machine behavior; check FarmAnimals/Object/BigCraftables data and exact texture refresh.
- [ ] RC visual choice real texture/validated fallback for provider, all selection and egg sources; no arbitrary 1×1 preview where meaningful icon possible. No source/case ambiguity; correct shop/animal previews.

### Localization (B27–B30, B32)

- [ ] Parse all locale JSON, compare normalized duplicate keys, null/empty entries, named token multisets incl repeated tokens, locale parity and translated exceptions. Verify static GMCM keys, dynamic constructed key families, StarML native bindings and active C# strings; include external/built-in pack translations, no destructive cleanup of unobserved keys. Use pseudo-localization or long labels to check overflow.
- [ ] English default, PT-BR, missing locale fallback. Change language on title/in-game when supported, GMCM absent/present, no stale cached values or duplicate layout; preserve pending draft and UI state, explicit reopen if framework cannot update live safely. Translator-owned complete sentences and locale numbers; ID strings identical across languages.
- [ ] LMH normal/alternate birth text uses proper animal display name and no raw missing key, cloned/fertilized custom and vanilla names good. Verify animal shop text and all built-in pack locales, EIW mail/quest and RC compatibility labels. Named token replacement correct in all applicable modes.
- [ ] All active consolidated hub tabs/labels/tooltips/validation/save status and GMCM pages localized, Portuguese reviewed by fluent speaker with terminology consistency; no clipped/overflowing labels at supported scales. Confirm technical IDs and logs remain stable, no translation of config values.
- [ ] EIW historical Dev debug pages exposed in Dev only, save config range change and JSON tuning edit on disposable copy; only intended field changes, no initialization on read, Release guards hold.

## 6. Evidence and exit criteria

For each gate record exact current head, run link and result, executed/skipped/failed test counts, compiler configuration and reference hashes, actual runtime versions/mod combination, relevant log excerpts, screenshots for rendering and localization, timestamp and expected/observed behavior. Separate blocked and not-run from fail and pass. If game-dependent tests cannot be run in the agent environment, provide a clear QA checklist for actual game tester and request missing prerequisites only when needed; do not invent results. Compare to prior evidence and do not publish or merge on behalf of user without instruction.
