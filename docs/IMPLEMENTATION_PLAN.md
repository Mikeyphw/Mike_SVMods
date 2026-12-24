# Detailed implementation plan — Mike_SVMods

**Scope:** finish the outstanding baseline/refactor verification and address the three source audits (GMCM, GMCM Options, StardewUI; repository-wide i18n and textures). The [ordered roadmap](ROADMAP.md) is the queue. The sections below are grouped by the original batch identifiers; dependencies and acceptance gates are explicit.

## Architectural contract

Prefer small, independently reviewable improvements, backed by regression tests. Do not rewrite gameplay systems to improve a shared UI layer. NestCore is responsible for reusable integration adapters, layout and ownership lifecycles, asset identity/crop/preview helpers and translation semantics; the mods own game-data edits, persistence and business rules. Keep content pipeline edits field-scoped and public asset names backward compatible.

### Desired end state

1. **Configuration UI:** functional GMCM controls regardless of optional add-ons, plus consolidated StardewUI editor hubs with predictable navigation, saved/unsaved transitions, and no overwritten settings.
2. **Assets:** separate borrowed SMAPI assets from owned GPU resources; use one checked source/region/tint policy for rendered clone objects and previews; support actual content-pack animal textures in every supported build configuration.
3. **Localization:** stable IDs, upstream SMAPI fallback semantics, no stale locale cache, named tokens and fully localized player-facing GMCM, StarML and gameplay messages. Meaningful PT-BR translations, not merely matching JSON keys.
4. **Qualification:** preserve existing hosted/portable gates, add targeted behavior tests and validate actual game-reference builds and runtime transitions before describing the work as fully complete.

## B12 — Baseline reconciliation and acceptance ledger

**Target:** repo-wide `docs/PLAN.md`, `docs/TODO.md`, `docs/CHECKLIST.md`, per-mod equivalents and historical migration documents; no gameplay changes.

- Compare latest PR head with [baseline record](ci/B12_BASELINE.md). Verify existing B01–B11 and EIW debug recovery, using commit history rather than stale checklist marks.
- Reconcile R1/R2 source completion, B09 dynamic **object** texture migration (not male pack loader), B10 consolidated hubs and B11 i18n source work. Repair broken reference links; label duplicate-editor checklist historical. Do not resurrect replaced independent menus or delete functional legacy pages until parity is tested.
- Link the remaining roadmap and record pending full builds, Dev debug runtime, and actual smoke tasks. Keep source coverage distinct from runtime.
- Preserve existing tests and workflow definitions, SDK/runtime policy and locks; use current CI run evidence. Record any missing game reference assemblies and SDK.
- **Acceptance:** all original source gates pass (or document exact existing failure); docs match code and PR, all planned batches remain open, no new gameplay behavior and no phantom runtime qualification.

## B13 — Functional GMCM action controls

**Source implementation:** see [B13 qualification and limitations](ci/B13_GMCM_ACTIONS.md). Runtime acceptance remains open.

**Finding:** `NestCore/Helpers/IGMCMOptionsHelper.cs::AddActionOption` currently registers an empty `AddComplexOption` draw callback and expects `OnFieldChanged` to activate it. Plain GMCM complex options do not emit those events. GMCM Options manually forwards events using reflection; that does not make this control work.

**Targets:** the helper, `NestCore/Integrations/Gmcm/GmcmPageBuilder.cs::Action`, GMCM API adapter and current EIW/LMH/RC action launch consumers.

- Design a real non-persistent button widget with usable label, bounds, disabled/hover/focus states and consistent spacing. Use the actual GMCM complex draw/input model and SMAPI input events; keep draw side effects limited to render bookkeeping. Activate only on a real press/release or controller activation (single edge), not on every draw, save, reset, field notification or held press. Suppress interaction outside the option/page, when off-screen, when disabled, or when unrelated menu/focus owns input. Convert game UI coordinates correctly at non-100% UI scale.
- Schedule menu-changing actions safely on the game thread after the current GMCM interaction; revalidate active menu/page, ownership and enabled state at dispatch. Catch and log action exceptions without corrupting the menu. Unsubscribe on page/menu close, rebuild/title, and repeated registrations; no callback accumulation.
- Where supported, expose modern `AddComplexOptionWithGamepadSupport` with actual snap regions, refresh and movement behavior. Detect capability by independently resolving a narrow interface/known version contract; keep compatible older `AddComplexOption` behavior, not a hard global dependency on development GMCM. If old API lacks custom gamepad support, offer a valid alternate control/launcher rather than claiming controller parity.
- Preserve existing DSL calls, action IDs, labels and world-ready gating. Do not use a fake config value or install reflection hooks into GMCM on behalf of the button. B14 handles correct parent navigation; until that exists, never bypass active-menu safety just to show a launch worked.
- **Acceptance:** targeted pure/input-state regression for single activation, repeated held input, disabled, focus loss, reopen, scrolling, unrelated menu, cancellation; in-game mouse + controller tests for every consolidated launcher, title vs save gating, custom scale, optional add-on absent. Test save/reset without presses never calls action. Review modern and fallback proxy behavior against released GMCM.

## B14 — Safe GMCM ↔ StardewUI navigation

**Targets:** `StardewUiMenuHost`, `StardewUiMenuHandle`, `GmcmIntegration`, mod launcher methods in EIW/LMH/RC.

- Replace implicit `Game1.activeClickableMenu = controller.Menu` for unrelated menus with an explicit ownership-aware handoff. Default standalone opens only into a permitted context; reject unrelated active menus. Capture current GMCM manifest/page and parent identity via supported context when available. Use documented game/GMCM child-menu behavior where safe; `OpenModMenuAsChildMenu` opens GMCM as a child, not an API for opening arbitrary menus, so do not misuse it. Handle in-world active menu and title submenu separately.
- Keep GMCM's cached values and unsaved edits; do not assume that a new GMCM instance preserves them. If the installed API cannot safely attach/resume parent, present a save/discard/cancel choice or reject with a clear localized instruction. Never silently save/discard pending values, call internal GMCM save by reflection, or replace unrelated menus.
- Preserve same menu instance/idempotent open, parent/page restoration only if the parent still exists and original screen/session/ownership match, avoid recursion in custom close callbacks. On world/title transition, forced shutdown disposes child without restoration into obsolete parent.
- Route editor save/discard through its existing draft/service contract, not GMCM option setter side effects. User-facing dirty state protects button-close, outside click, escape, keybind and host-initiated close. Handle false CanClose once and preserve state; handle failures creating replacement before disturbing original.
- **Acceptance:** unsaved GMCM controls remain unchanged on editor cancel, child save affects intended data only, return to original page when supported; denied close retains editor and parent; open same/different menu, external menu active, missing dependency, save unload, title transitions. No orphan child or double close. Document capability-limited fallback.

## B15 — StardewUI lifecycle and HUD/controller correctness

**Targets:** `NestCore/Integrations/StardewUI/Dsl/StardewUi{Host,HudHost,HudHandle,MenuHost,MenuHandle,MenuBuilder}.cs`.

- Fix `HudHost.Dispose`: unsubscribe once and dispose/clear all HUD handles even though disposed state is being set. Ensure one handle per logical ID/screen; direct handle disposal removes it from host or host no longer reports/returns disposed handles. Iterate snapshots or otherwise avoid reentrant mutation exceptions. Make repeated Dispose/Hide/Show predictable; cleanup must run even if one drawable throws.
- Implement `HudHandle.SetPosition` using a real mutable position provider, null guard, documented post-dispose behavior; repeated Show with same ID updates position only if documented, or requires SetPosition explicitly. Use actual drawable size and current UI viewport for anchors; don't manually call update in parallel with StardewUI's own update loop.
- Route `CreateMenu` through the same controller configuration/event pipeline as `CreateMenuController`. Ensure local controller is disposed if builder configuration/event hookup throws. Distinguish graceful close from forced disposal. Upstream `Close()` evaluates `CanClose` internally: remove duplicate evaluation from handle code, and do not bypass custom close behavior. Use actual Closed event/ownership to decide whether a transition succeeded. Ensure callbacks are invoked at most once and detached even when exceptions occur.
- Make cleanup reliable on return to title, save switch and failed initialization; avoid disposing a borrowed game texture or resetting unrelated active menu/HUD. Protect against active menu controller disposing during iteration and user callbacks mutating host. On forced teardown, suppress reopening and clear captured session references.
- Add optional disposable view-model/resource owner to menu creation; explicitly document ownership and disposal order (detach callbacks, remove view, release owned resources after use). B24 consumes it.
- **Acceptance:** fake controller/drawable tests with counts and throwing observers, repeated show/hide/dispose, position provider changes, plain CreateMenu applies guard/config/callbacks, declined close guard called once, closed cleanup handles. In-game repeated open/close and title transitions; no stale rendering/event subscriptions.

## B16 — Safe rebuild and asset registration

**Targets:** `GmcmIntegration`, `GmcmConfigHost`, `StardewUiHost`, `StardewUiIntegration`, `StardewUiLayout`.

- Correct GMCM non-forced rebuild: if already registered and not forcing, do not append duplicate options/handlers. Explicitly define no-op vs replacement; register just once, unregister only own current registration, track actual success. Preserve last known good layout/reset/save/title behavior on construction failure where possible. Prepare pure definitions before unregistering; upstream API is not transactional, so log and roll back/re-register known-good definition or clearly mark unavailable if rollback fails.
- Do not unregister/rebuild while current edited GMCM page is active or has pending edits. Coalesce scheduled save-load/locale/content rebuilds; cancel/fence stale callbacks when session changes; recheck readiness, timeout policy and active menu; no repeat polling forever. Clear scheduled subscriptions in finally; dispose integration and unsubscribe once.
- StardewUI upstream appends registrations; deduplicate canonical physical directory + asset prefix + type per host/mod, detect conflicting mappings and reject/log rather than silently replacing upstream state. Register existing optional directory only where appropriate. Separate preload once-per-registration from layout rebuild; deduplicate model types and permit new models/views to be preloaded after prior initial preload.
- Construct a temporary layout and validate unique menu/HUD IDs and required view names before publishing it. Keep working layout when definition throws; no half-cleared state. Do not dispose live handles solely because a layout is rebuilt; document generation and stale ID handling.
- **Acceptance:** repeated rebuild with force true/false, exception in definition or register, locale change during active GMCM edit, repeated save load/title, duplicate/conflicting view assets, added model preload, fresh layout only after success; use fakes and real optional-dependency smoke.

## B17 — Capability-aware upstream compatibility

**Targets:** NestCore API interfaces/wrappers, optional dependency detection, docs and tests.

- Compare against released versions actually installed and the pinned audited upstream references. Preserve existing stable API calls and optional dependencies; prefer small feature-specific adapter contracts instead of a required full development API mirror. Introduce independently detected capabilities (modern complex option gamepad support, GMCM current/child menu support, GMCM Options 2.1 swatch/custom delegate, etc.). Match signatures including parameter order, generic/nullable semantics and overloads; use fail-safe proxy discovery and log once when a capability is absent.
- GMCM development API marks legacy complex overload obsolete; support modern when present while retaining released fallback; no version pin to a dev branch. GMCM Options mirrored 2.1.0 API matches upstream (namespace/format only); do not rewrite it unnecessarily or remove license notices. For older compatible releases, discover a narrow API with old signature if supported; avoid making unsupported method presence break the whole base integration.
- StardewUI core signatures matched in audit; focus on lifecycle and optional runtime features, update provenance comment/version references to a pinned known source rather than guessing new behavior. Do not assume future release APIs exist in user binaries.
- **Acceptance:** compile/proxy tests or genuine runtime discovery for no GMCM, GMCM only, GMCM+older/latest GMCM Options, StardewUI absent/present, modern/legacy complex option support. Failures are nonfatal with functional alternatives, no new required manifests except explicitly justified and approved.

## B18 — Per-screen UI ownership, accessibility and game-thread dispatch

**Targets:** NestCore menu/HUD hosts, NextTick queue/async command, all editor hubs and overlays.

- Scope active handles, captured contexts and state to SMAPI screen + session identity (use supported per-screen APIs); avoid global active handle dictionary leaking between split-screen clients. Domain persistence still obeys host/client authority. Render/update only current screen owner; close/return-to-title releases correct session.
- Marshal asynchronous result/property changes and UI mutations back to game thread using existing scheduling helpers; cancel/fence pending requests on close/title/reopen, suppress stale completion, expose exceptions and busy state. Avoid blocking game-thread rendering; do not access SMAPI/game graphics APIs on background workers.
- Verify focus visibility and controller navigation, activation, escape/back, tab order, text input and scrolling at supported UI scales; localize disabled reasons/status. Avoid blocking gameplay when optional UI unavailable. Use actual StarML binding/layout features rather than visual proxies with inert controls.
- **Acceptance:** split-screen host and client menus/HUDs independently opened, save title transitions, close while background refresh in flight, reopen, failure/cancel, render during busy states; no worker-thread notifications, no cross-screen state updates. Mouse/controller/supported locale and long-label accessibility check.

## B19 — Optional GMCM Options fallback controls

**Targets:** `IGMCMOptionsHelper`, `GmcmPageBuilder`; caller-specific source pickers and color/mapping views.

- Preserve functionality without GMCM Options. Both color overloads and all image/index picker overloads must have explicit fallback rather than silent return. Use validated GMCM text input for hex RGB/RGBA or a typed RGB(A) option group; retain alpha when `showAlpha=false`; validate before persistence, do not replace user state on invalid input. Do not use mutable label as identity.
- Use stable choice IDs with friendly localized labels (or bounded numeric selector for arbitrary index API). Preserve unknown but existing configured values without silently coercing to choice zero; handle no choices with localized notice and no state write. Existing RC fallback should consume reusable machinery without removing its persistence semantics.
- Separator fallback can be a native visual spacer/section or no-op explicitly documented as decorative; do not fake a persistent field ID. Dynamic paragraph fallback must be genuinely dynamic where possible or explicitly label refresh/reopen requirement when base GMCM cannot recompute native height; B20 handles dynamic rendering.
- Keep available editing paths without StardewUI and without GMCM Options. No hard dependency and no duplicate controls.
- **Acceptance:** tests for both overload families, empty/missing optional API, valid/invalid hex, hidden alpha, selected unknown ID and empty catalog. Smoke standard GMCM renders and edits the same configuration with/without extension.

## B20 — Safe image/color widgets and dynamic text

**Targets:** NestCore GMCM Options wrappers and DSL, RC compat UI, future texture/swatch helpers.

- Upstream array image picker uses `(uint)choices().Length - 1`, unguarded Max and indexing. Snapshot nonempty validated choices (including stable IDs and texture regions) consistently for a single menu session. Map selection by ID (retain current unknown on remove); validate at save, handle empty/changed data by safe re-open/rebuild or notice; no unsigned underflow or out-of-range texture read. Cache calculations instead of allocating arrays per draw; do not persist selection on automatic clamp without explicit decision. Handle unavailable/disposed textures with localized text fallback or owned placeholder.
- Use enum overloads/strong types for arrow/label positions and color picker flags, retaining raw API compatibility; expose separator width/height/padding/alignment/color while avoiding invalid values. Either remove unused separator field-ID concept in a backwards-compatible way or document it has no upstream persistent field.
- Delegate swatch creation to upstream 2.1 API when available (correct transparency compositing and size); maintain simple compatible local fallback without introducing unsafe SpriteBatch state changes. Test color alpha on real rendering and custom foreground/background.
- Native GMCM paragraphs are materialized at page construction; use a safe custom dynamic paragraph when GMCM Options unavailable if runtime supports dynamic heights; otherwise clearly document refresh behavior. Prefer style-aware rendering or a robust safe markup-to-text fallback; recalc for width, language and text changes. Avoid blindly trusting key strings as markup.
- Do not depend on GMCM Options' private reflection-based change notifications for critical saves/editor launches. Explicitly separate transient preview updates from committed domain changes; callbacks may fire during reset/open, so no persistent side effects there.
- **Acceptance:** empty/dynamic/reordered choices, stale selected ID, invalid sprite region, alpha tests, styled and plain live status, UI scales, optional add-on absent/present, no callbacks on save triggering action. Verify provider selection regression B21.

## B21 — RoosterControl provider/all mode save consistency

**Finding:** GMCM registers a use-all toggle followed by a separate single-provider selector; base GMCM and GMCM Options save their cached values even when unchanged, so the provider setter can override all mode. Both visual and dropdown paths are affected. Existing `__ALL__` sentinel is defined but not selectable.

**Targets:** `RoosterControl/Application/RoosterCoordinator.Gmcm.cs`, compat service/draft/canonical selection policy and StardewUI consumers.

- Inspect current semantics of enabled provider list (all, exactly one, none, custom subset) and historical save IDs; preserve existing intentional/custom state. Offer a single explicit selection for all vs provider stable ID, using existing sentinel if it cannot collide with a real ID. If a custom subset is legitimate, represent/preserve it rather than coercing it to all or a single default.
- Use per-menu staged draft; setters update draft and one validated application/persistence call executes after GMCM option collection. Avoid persistence, expensive asset invalidation, runtime setup or queued rebuild per unchanged option. Atomic apply only when valid & changed; preserve previous save on invalid/removed catalog selection; don't overwrite other domain fields. GMCM and StardewUI use the same canonical policy/service. Maintain old IDs/aliases where external field consumers exist; document one-time UI compatibility mapping without changing persisted schema unless necessary.
- Keep ordering stable independent of translated labels; mapping uses source IDs, not array positions. Image picker fallback must produce same saved state as text dropdown. Do not trigger resets as a side effect of ordinary save.
- **Acceptance:** all→save untouched, all→single, single→all, single→same unchanged, existing subset, unknown/empty catalog, reorder, cancel, reset and save unrelated page. Assert persistence/invalidation count 0 on unchanged/cancel, 1 on actual valid transaction. Portable test around selection/application policy plus actual GMCM + GMCM Options and StardewUI smoke.

## B22 — Integrated UI regression suite

- Consolidate per-batch tests into explicit source-linked portable tests for pure menu/action/draft/lifecycle/option policies, with fake APIs for non-game operations where possible. Avoid fake XNA resource tests as proof of real rendering.
- Add source admission tests for optional API guard and stable IDs, Dev-only editor pages, translated StarML bindings and duplicate registration conditions. Existing B10/B11 tests are anchors, not a complete suite.
- Run cross-product in [BUILD_AND_QA.md](BUILD_AND_QA.md). Preserve native DAG and locked restore; extend test counts and coverage inventory deliberately, record receipts/versions; no weakened gates.
- **Acceptance:** test evidence for B13–B21 UI paths, both hosts, actual game-dependent compile, logged manual smoke in every required combination. If unavailable, retain honest pending status.

## B23 — Male animal texture loader and Release pack materialization

**Finding:** B09 migrated per-clone object sprites only. Male clone resolver emits `Animals/MaleClones/<packId>/<femaleKey>/<textureType>` for `cp` values. AssetLoadsAdapter hook is no-op; old TextureManager loader has no active caller; current content pipeline registers only dynamic clone object loader. Built-in vanilla integration's 24 `cp` entries correspond to eight animals × adult/baby/shop. Release temporary content packs materialize content.json and default translation only, not textures or further locales.

**Targets:** `LetMeHatch/Core/Cloning/CloneTextureResolver.cs`, `Infrastructure/Cloning/CloneTextureBookkeeper.cs`, `Managers/TextureManager.cs`, `Infrastructure/ApplicationAdapters/AssetLoadsAdapter.cs`, `Infrastructure/Content/LetMeHatchContentPipeline.cs`, `Breeding/BreedingDataLoader.cs`, project/package/embedding targets.

- Preserve existing animal and clone IDs, content pack IDs and emitted virtual paths. Register a dedicated typed handler matching the exact male clone namespace independent of object handler. Resolve existing pack/clone metadata and known texture type, validate canonical path and dimensions for expected sprite or shop use, preserve explicit external texture names and original fallback. No traversal or uncontrolled prefix loading; do not map invalid keys to unrelated animal. Prefer supported SMAPI content-pack content helper with lazy load inside `e.LoadFrom`; avoid loading a derived asset recursively. Route fallback in an explicit predictable way (original animal corresponding sprite where safe, or documented diagnostic placeholder rather than silent wrong species).
- Make adult/baby/harvested/shop variants explicit (including case-preserving physical filenames, spaces and platform separators), optional missing harvested assets handled according to actual clone data and fallback contract. Discover filenames with full canonical mapping, not fragile regex segments; support third-party pack data without hardcoded vanilla IDs. Verify strict match of the eight bundled vanilla packs and rooster integration behavior—do not assume every integration supplies every type.
- Inspect actual Release packaging target before deciding on materialization. If binary PNGs ship as files, point temporary pack to canonical read-only texture paths or safely copy them into an isolated controlled pack directory; if embedded, extract exact allowed PNG resources. Materialize all locale JSON files and required content metadata, preserving relative layout. No extraction outside selected folder; atomic staging or cleanup/versioned cache on interrupted startup; avoid overwriting a user's external content pack. Dev and Release must resolve same intended asset; do not merely fix Dev lookup.
- Keep object loader B09 intact and machine mapping records independent. Do not ship game-owned binaries or assets not authorized by repo; preserve existing package rules. Remove or route dead adapter/legacy loader after caller audit (not blindly delete).
- **Acceptance:** source-backed pure path/type/lookup tests; packaged-file inventory proves expected 24 bundled references reachable in Dev and Release; missing/invalid pack file yields safe original/fallback and useful log; actual compile and in-game adult/baby/shop previews and harvested texture if configured, external pack, content replacement and save reload. No changed clone or animal persisted IDs. Case-sensitive Linux check and Windows check.

## B24 — Owned previews and swatch lifetime

**Targets:** `LetMeHatch/Application/Coordination/LmhCoordinator.StardewUi.cs::TryLoadEggPreviewSprite`, `LmhColorsEditorViewModel.cs`, `Helpers/Colors.cs`, B15 owner contract.

- Inventory all texture-returning APIs and tag ownership explicitly: game/SMAPI/ItemRegistry/content pack loads are borrowed; returned texture from asset load factory is content-manager-owned once successfully supplied; temporary generated textures owned by caller; editor-owned previews released when no references remain. Do not manually dispose SMAPI-owned source textures.
- Stop leaking intermediate crops and per-update preview textures. Prefer borrowed atlas + source rectangle + draw-time tint for unchanged previews; create CPU-transformed preview only if the required tint shader/path cannot render equivalent. Use ownership-aware result/lease explicitly; old ColorImage may return original input on failure, so do not blindly dispose both references. Use try/finally and transfer ownership only once when new GPU object succeeds. Delay release until view no longer draws its old reference; detach/close view before releasing its borrowed leases.
- Replace static unbounded per-color GPU swatch cache with shared white pixel + render tint or small bounded reference-counted cache with explicit owner, eviction and per-session disposal. Handle repeated selections, redraws, reopen and device reset without caching disposed objects. Ensure no full image copies per tile list refresh when a region is sufficient.
- Dispose all owned previews after menu closes, failure to initialize or world/title transition through B15. Schedule allocation/disposal on game thread. Provide rate-limited diagnostics for missing preview rather than swallowing every exception; distinguish intentionally unavailable asset and corrupt crop.
- **Acceptance:** pure owner/lease tests disposal once, alias/failure/replacement, cache max and eviction; in actual game rapidly switch and recolor dozens of eggs, close/reopen many times and monitor bounded allocations/resource counts; same borrowed source still usable by other mods, no ObjectDisposedException, no invalid render. Color preview parity itself is B25.

## B25 — Shared crop/source/tint policy

**Targets:** B09 `CloneObjectTexturePolicy`, `DynamicCloneObjectTextureLoader`, `ItemTextureInfo.GetCropRectangle`, `Helpers/Colors`, common preview helpers.

- Use one validated source region resolver with both width and height, complete 16×16 tiles, bounds-safe row/column computations, explicit unsupported format handling (Color vs Bgra5551/etc.), and documented clamping/transparent fallback rules. Preserve B09: vanilla sheet only when original texture unspecified, missing explicit custom texture must not silently substitute unrelated sprite; invalid sprite index policy preserved for runtime compatibility.
- Extract or reuse pure pixel transformation for None/Multiply/Grayscale; honor alpha/premultiplied-alpha semantics and milk gate, override/saved/cloned tag/palette priority from B09. Do not mutate the source texture. Preserve determinism, context tags, original species/large/fertilized variants and existing saved color provenance. Use CPU buffers and a single upload where generated preview required; reuse unchanged source regions when possible. Validate texture name and crop before readback; dispose failed allocations.
- Use exact same rendering inputs and tint algorithm for actual clone object sprite and Colors preview, not hardcoded multiply irrespective of settings. Make preview of unsaved draft reflect draft settings and clearly separate source vs clone mode; tests should compare named modes and expected pixels including transparency; no save or invalidation merely to preview.
- Prefer ItemRegistry or game metadata where appropriate for object previews (custom texture and sprite indices honored); animal previews validated separately (different dimensions/frames, fallback to correct animal data).
- Remove old unused crop/color/clone helper variants only after full caller audit and build; maintain public signature compatibility where consumers exist.
- **Acceptance:** pure pixels for none, grayscale/multiply, alpha, invalid rect, original fallback, modded string IDs, milk gate, regular/large/fertilized; B09 regression unchanged. Real in-game comparison editor vs actual sprite with same config/tint/source at various scales; source unchanged. Document any format unsupported.

## B26 — Dependency-aware asset invalidation and incubator refresh

**Targets:** NestCore asset pipeline / name identity / invalidation batcher; LMH clone invalidation tracker and preview cache; EIW `InvalidateGameAssets` / incubator editor.

- Subscribe once to supported SMAPI content invalidation/readiness events when appropriate. Track generated asset to normalized source texture(s), object/farm animal data and generation key/version. On source or data invalidation, invalidate only dependent clone textures, mark editor views/cache stale and refresh after asset is ready or next safe tick; never load or recursively invalidate same asset inside its request loop. Use reentrancy guard, deduplication, queued game-thread work, cycle detection, failure retry and session fence. Clear/unsubscribe on lifecycle teardown; do not corrupt source asset owned by another mod.
- Retain B09 name-only tracking (SMAPI owns generated runtime textures); implement targeted dependency tracker without creating a second unbounded texture cache. Avoid broad global invalidation every preview or unchanged setter. Explicit config changes, day start, Dev clear and full content invalidation remain correct. Refresh localized data independent of texture when language needs it.
- EIW `NeedsFern` controls a `PatchImage` against `Mods/<UniqueId>/bigcraftables/wildeggincubator`; `InvalidateGameAssets` omits texture and Data/BigCraftables. Include actual normalized texture name and Data/BigCraftables/recipe/machine data as applicable, only when required. Restore base asset on toggle both directions (patching no-fern on top of cached no-fern not sufficient). Preserve wild progression/machine ownership.
- **Acceptance:** source→derived mapping, repeated invalidation, dependency removal/rename, nested/cycle, refresh timing and failure retry tests. Game: Content Patcher or affected source replacement, config tint edit/day start/title, incubator fern toggle both directions while visible and after reload, other mods' assets remain intact, no active GLS/device or disposed errors.

## B27 — Robust locale-aware NestCore translation service

**Targets:** `NestCore/Helpers/I18TranslationHelper.cs`, independent helper instances in all mods, integration rebuilds and content pipeline events.

- Rely on SMAPI's `ITranslationHelper`, `Translation.HasValue()`, built-in locale chain and named tokens (no placeholder string heuristics). Prefer removing redundant string cache; if performance measurement warrants it, key by mod identity + active locale + translation generation and invalidate reliably even without GMCM. Use case-insensitive key comparisons in diagnostics consistent with SMAPI; do not conflate actual nonmissing key-equal translations. Optional empty string behavior explicit; allow default fallback; don't expose missing placeholder to player when explicit safe fallback exists.
- Migrate callers to the new API directly; remove obsolete signatures instead of adding compatibility wrappers. Make `WithPrefix` consistently apply prefix across lookups or introduce explicit scoped facade and deprecate ambiguous overloads; share diagnostics/lifecycle across scopes and avoid duplicate cache. Check overload resolution (notably `Get(string key)` vs prefix default overload, bool/params/named object). Test nested prefix semantics.
- Standardize named SMAPI tokens; validate token presence and formatting, safely handle missing/extra named tokens and legacy positional formats with diagnostics, no unhandled FormatException. Do not blindly use string.Format on SMAPI double braces. Replace English-suffix plural helper with translator-owned singular/plural keys and count token; do not implement incomplete universal plural grammar; retire old unused methods after API audit.
- Keep i18n key diagnostics read-only (B11); distinguish unused vs unobserved, missing current locale vs default fallback, empty vs missing. Report duplicates (including case) without destructive rewrite. Rebuild/refresh only relevant localized assets and view-model labels on LocaleChanged independent of optional integrations; coordinate B16/B14 to not refresh over dirty GMCM/menu sessions.
- **Acceptance:** default/fallback, key-equal translation, empty/missing, shared prefix, locale changes with several instances and no GMCM, token count/type and escaping, round trip locale, read-only diagnostic test. Actual title/in-save locale transition, no stale translations or lost edits.

## B28 — Repair gameplay and content-pack localized strings

**Targets:** LMH `BirthTextEditor`, clone display name builders, `GameDisplayNames`, pack evaluator, EIW content editor/services and RC game-facing text.

- Active LMH birth text references absent `message.fullbirthtext`, `message.new`, `message.hatched`. Use two full sentences with `{{animalName}}` for normal/alternate mode (or preserve old keys as compatibility aliases only where consumers exist). Resolve display name with actual game localization tokens before interpolation; preserve vanilla/native birth text when user option disabled. Translate default and PT-BR; avoid concatenated English grammatical fragments and placeholders.
- Replace raw animal IDs in user-facing fertilized egg names with safe resolved names (use game TokenParser to parse complete tokenized names, correct fallback for missing object/animal data, don't throw dictionary lookup). Use localized templates for cloned-object names, game-safe token handling and unique identifiers unchanged.
- Review active player-facing messages/notifications, generated data display names/descriptions, letters/quests/progression/shop/birth/validation text across EIW/LMH/RC, including dynamic key families. Keep logging/debug diagnostics and technical IDs as such. Honor mod's domain and existing token policies; LMH content pack evaluator intentionally does not execute arbitrary Content Patcher tokens, don't enable CP reflection; use safe fallback for missing pack translation. Check pack locales materialized by B23.
- **Acceptance:** static key-to-source scan (exclude comments, include dynamic-key allowlist), named token parity and actual default/PT-BR birth and cloned/fertilized custom names, game TokenParser examples, missing/third-party pack data; no raw unknown placeholder to user, same save IDs.

## B29 — Localize consolidated StardewUI editors

**Targets:** all active hub StarML files and bound C# view models, tooltips/errors/tab/status, old active fallback views.

- Inventory reachable views and templates (audit measured ~334 literal text-attribute occurrences including legacy views; additional view model strings). Identify actual active hubs, support legacy reachable views, label obsolete views and remove only with verified no callers and user direction. Use StardewUI native translation binding e.g. `text={#ui.actions.save}`; check syntax in actual installed release. Define per-mod locale keys and dependency-safe fallback, do not assume cross-mod translations can directly bind via NestCore without API.
- Use shared consistent semantics for Save/Discard/Reload/Close/validation etc. via stable per-mod keys or view-model service. Localize dynamic counts, statuses, option labels, tooltips, accessibility/focus labels, errors and launch availability; maintain pure technical IDs, property names and stable choice values. Expose labels separate from config values. Preserve controller callbacks, draft save guard, selection and tab state.
- Locale change refresh localized property notifications/re-render or rebuild when safe (do not lose dirty state). Use current SMAPI locale for display numeric values, explicit invariant parse for persisted config, validate supported decimal separators for editable UI. Ensure long text wraps, scrolls and keyboard/controller focus remains, no clipped controls.
- **Acceptance:** StarML static bindings resolve per mod; lint literal user-facing text with documented exceptions; actual default and PT-BR on each hub tab/tooltip/error, switch language while safe or dirty, no layout overflow; legacy GMCM remains present and working. B30 completes PT-BR after keys settled.

## B30 — Brazilian Portuguese translation completion

**Targets:** all mod `i18n/default.json` and `pt-br.json`; built-in LMH vanilla temporary pack locales and new StarML keys.

- Add missing EggsInWild PT-BR file and bundled LMH pack PT-BR translation; reconcile unchanged English sentences in LMH (152/173) and RC (803/881) baseline; NestCore 26/26 had different values. Correct pack default typo or misleading message where appropriate. Preserve existing meaningful translations, lore, technical names and tokens; avoid machine translating IDs or blanket forcing all values to differ (proper nouns and technical terms can be identical).
- Establish consistent SDV/PT-BR terminology for animals, items, breeding, compatibility, probability, settings, and validation. Use full named-token sentences. Verify token multisets (including repeated tokens), escaped markup, newline semantics, encoding, duplicate normalized keys, empty/null values, default and locale key sets. Report missing vs copied-English candidate separately; human review of sensitive/ambiguous terms. No unsafe auto-writing or pruning based on runtime usage.
- Ensure all locale files travel through Release package (including temporary pack extraction) and SMAPI locale fallback from pt-BR/pt/default behaves as intended. Preserve all other locales supplied by future packs; user config not translated.
- **Acceptance:** deterministic lint passes, no unexplained missing/extra/duplicate keys or token mismatch, documented untranslated exceptions, meaningful Portuguese review and screenshot/test of all gameplay/hub/config menus including long strings and pack content.

## B31 — Shared asset registry and provider previews

**Targets:** `NestCore/Helpers/ModAssetHandler.cs`, `Helpers/Content/AssetNameMatchers.cs`, applicable pack paths and RC preview/GMCM source choices.

- Existing ModAssetHandler indexes basename, lowercases physical paths and uses culture-dependent strings. Use full normalized virt asset name via SMAPI asset identity APIs (case-insensitive ordinal dictionary); preserve disk path casing and path roots. Validate duplicates and aliases, choose stable existing virtual names and migrate callers to full names rather than maintaining the old basename API. Explicit aliases are allowed only as separately validated full names. Handle missing asset/extension and prevent path traversal; explicitly choose safe placeholder vs no match. Do not treat case issue as universal current failure—SMAPI may resolve case; test on Linux/Windows and unusual locale.
- Check packaged asset existence/dimensions, texture type and crop references from static data/manifests (PNG header inventory can be pure host-side); verify name collisions, source/target rects, sprite sheet index, Dev vs Release packaging. No external game asset copying. Test 69 repo image inventory baseline as observation, not fixed count to enforce.
- RC rooster provider choice currently uses 1×1 mouse cursor placeholder; use validated actual representative animal texture from selected provider if known, stable text/neutral icon if not. Do not choose an arbitrary species or index; preserve all sentinel icon/text and selection IDs, item icons through ItemRegistry for egg sources when available. Use leased/borrowed previews from B24/B25; no persistent texture per draw.
- **Acceptance:** asset inventory and full-name mapping tests, two same basenames different folders, culture Turkish-i, physical-case paths, unsupported extension/missing path, aliases, invalid atlas bounds; in-game EIW/Rooster/LMH content, real or meaningful fallback provider previews, no broken texture on day transition or content replacement.

## B32 — Final combined qualification and documentation

- Run all current repository gates and B22 regression suite against exact final head; compare portable test inventory/locks and measured source coverage. Capture all emitted reports including node receipts; verify run attempt and repository head. Never fabricate local report or use unrelated commit evidence.
- Build each mod in Debug, Release and Dev with supported game and SMAPI references and .NET SDK; resolve actual project dependences and generated embed targets. Verify shipping archives contain expected StarML, locale files, pack textures/data and no Dev debug/hot reload or reference DLLs; check eight male integration animal textures and real clone object pixels through runtime.
- Execute [QA matrix](BUILD_AND_QA.md) with disposable saves, including all mods together, individually/optional combinations as allowed, save/return/title, SMAPI/Content Patcher updates, dirty editor workflows, locale switch/default and PT-BR, controller/split-screen, image/texture invalidation and repeated preview allocation. Review logs for missing translations/disposed resources/unhandled errors or duplicate menu entries.
- Reconcile all docs and status, keep unresolved checks explicitly pending. For runtime unavailable, record precise blockers and provide reproducible acceptance instructions; do not call that a pass. No automatic release/merge.
- **Acceptance:** all relevant source/portable/compiler/game gates have recorded success on current head and packaging inventory, domain ownership and save migration fixtures pass; remaining limitation explicitly approved/acceptance deferred by user rather than silently removed.
