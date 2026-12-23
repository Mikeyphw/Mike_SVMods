# B27 — Live locale translation service

Source implementation, pending hosted compilation and game qualification.

- Live SMAPI lookup, using HasValue rather than key-equality heuristics. No string cache or GMCM-driven cache clear.
- Single named-token lookup, explicit fallback, consistent scoped prefixes and shared case-insensitive observations.
- Removed obsolete Get/params/batch/debug/indexer/cache APIs. Updated consumers and GMCM host factories directly; NestCore API version 3 requires a caller-provided translation service.
- Named token migration for GMCM page labels, animal progression tooltips, eggs, mail and quests. The command dispatcher deliberately opts into validated legacy composite formatting; malformed templates fall back safely. Remaining unused/preexisting locale entries are not asserted reachable.
- Read-only default and exact-locale audit; duplicate property names include case variants and non-string entries.
- Locale events request localized data refresh for all three gameplay mods independently of optional integrations. GMCM safe rebuild remains unchanged. Open LMH color and mapping editors relabel existing catalog rows without replacing their drafts; full editor localization (including remaining cached editor labels) belongs to B29.

## Acceptance

Six source-linked portable tests exercise live round trip across independent helpers, fallback, key-equal strings, scopes, single-pass named tokens/deduplication, legacy refusal, and read-only audit. The LMH portable floor increases to 181. The game-free doubles are not substitutes for SMAPI runtime evidence.

Pending: hosted compilation/tests, real locale changes at title and in-save, provider-present/absent combinations, open editor label and edit preservation, and real SMAPI locale-chain behavior. No release claim.
