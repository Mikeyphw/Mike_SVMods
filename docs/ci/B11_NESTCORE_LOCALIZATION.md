# B11 — NestCore helpers and localization

## Scope and validation

- Existing GMCM ID normalization is intentionally unchanged. It is deterministic,
  bounded at 160 characters for field IDs, and not an injective encoding of
  arbitrary dynamic keys (e.g. space and underscore can normalize alike).
  Consumers must avoid colliding element IDs.
- Seven GMCM ID cases and five next-tick queue cases are explicitly linked
  into the existing locked LetMeHatch portable test project. The required
  count increases from 38 to 50 on each host; native 29-test gates and package
  locks remain unchanged.
- NextTickScheduler accepts posts from workers and drains a snapshot per
  update tick; reentrant posts wait for the next tick. Create/dispose on the
  game thread. TryEnqueue returns false after disposal; Enqueue throws.
  The opt-in example is under `examples/StardewUiConsumer`.
- NestCore translation lookups no longer cache missing results, fallback text
  or debug markers. `lmh debug i18n-check` reports observed missing/empty keys
  without deleting unobserved keys or rewriting locale files.
- Shipped locale JSON is checked for duplicate/empty/non-string values, key
  parity and placeholder parity. Static GMCM source checks cover explicit
  option IDs, actions, page links, sections, subheaders, paragraphs and literal
  config keys. The checks discover through ordinary source-contract CI.
  EggsInWild intentionally has only a default locale; the check does not
  fabricate a language file or claim translation quality. Dynamic catalog
  labels, translated text quality and rendered UI remain runtime concerns.
- Fixed missing LetMeHatch tooltip, two canonical RoosterControl paragraph
  keys (legacy keys retained), and one missing RoosterControl pt-BR value.
  NestCore logging titles, format, level labels and guidance are localized
  in English and Brazilian Portuguese; category identifiers remain technical IDs.

## Debug placement audit

NestCore now links from root to `debug`, then to the existing
`logging.nestcore`, `logging.roostercontrol`, `logging.we`, and
`logging.lthte` pages; field/page IDs are preserved. LetMeHatch's GMCM
debug options are registered by BuildDebugPage. RoosterControl has a separate
RoosterDebugPage. EggsInWild's root only links to the debug page in WEGG_DEV.
The missing DebugPages implementation was recovered from
`ba790dee09866785b5e3f9fcc7896aa9374d6f6b` (the parent of the Phase 18C
deletion). All five debug pages are registered again under
`Infrastructure/Integrations/Gmcm/Pages/Debug/DebugPages.cs`.

The restored class consumes the existing injected dev tuning service,
monster dictionary, immediate-write callback and key normalizer. Eighty
historical unique config registrations retain their IDs and ranges;
two retired Hurricane knobs (SwirlSegmentMs and ChargeMs) are replaced by
the current SpinAnimIntervalMs and SuckLoopIntervalMs controls, with new
localized IDs. The eight dynamic monster JSON controls retain their field
IDs and immediate persistence contract. Registration and getters do not
initialize or rewrite missing stats/flags; writes occur through the injected
callback. Missing optional dev dependencies produce a localized notice.

The regression tests in `scripts/tests/test_eiw_dev_debug_pages.py` check the
Dev compilation guard, source inclusion, dependency wiring, all five pages,
typed config property paths, stable JSON field IDs and static locale coverage.
A Dev build and runtime check remain pending.

## Game acceptance (pending)

- Build NestCore and each downstream mod in Release and Dev against game
  assemblies; verify no missing source or references.
- Launch GMCM in English and Brazilian Portuguese, navigate all debug/logging
  pages, confirm technical IDs and effective level selections persist and
  titles/tooltips render. Verify no untranslated keys in active static options.
- Verify missing keys return caller fallback consistently on repeated lookups;
  run `lmh debug i18n-check` and confirm locale file hashes are unchanged.
- In EggsInWild Dev, open all four debug subpages from the hub; save a config edit and check persistence. On a disposable copy, edit a monster JSON field and confirm only the intended value changes. Reopen the menu, check defaults for missing Stats/Flags, and verify the Release configuration does not expose dev controls.
- Build/run the optional consumer example, start refresh, close/reopen, return
  to title during background work, enter a new save, and verify no worker-thread
  UI updates or stale callbacks.
- Capture logs, exact versions and commit SHA. Do not treat source admission
  or portable tests as an in-game smoke result.
