# B16 — Safe rebuild and asset registration

Baseline PR #9: `1009574f704d6ccac9f519e75d8cb2ebb8861a84` (B14).
At implementation checkpoint: B14 CI, DN03-FINAL, DN03-R5 and B07 passed; DN03-R7 and M02 were still running.

## GMCM

- A non-forced request against a confirmed registration is a no-op, including definition execution. Declarative root/page bodies are prepared before any unregister, with duplicate/invalid page IDs rejected. The page builder records registration calls, keeping per-page identity stable, and replays the same known-good calls and reset/save/title policy if a replacement's option registration fails. Raw/legacy API access and menu navigation during preparation are rejected rather than permitted to bypass staging.
- The public raw-helper Rebuild overload remains supported, but its arbitrary helper callback cannot be staged; rollback invokes its previous callback. Declarative callbacks must not perform unrelated game/config mutations as those cannot be undone by the provider.
- Register/unregister operations may throw after side effects; unknown ownership is fenced until process restart. The integration never unregisters an unconfirmed registration. Confirmed partial option registration is removed before rollback. Failed rollback is logged; no false successful state or blind repeated registration.
- Any active menu (including title submenus) or split-screen play defers global replacement. One bounded primary-screen tick subscription coalesces requests, rechecks menu and readiness, and expires after 3600 blocked menu ticks or the caller's readiness limit; expiration retains prior layout instead of running on an unsafe state. Locale changes coalesce with a pending save-aware request. Save/title changes clear older pending requests; save-aware host schedules a fresh last-good definition and rechecks readiness. A later request/event can retry expired work. Dispose detaches event subscriptions once; if a menu is active, it deliberately leaves the registration intact until restart rather than disrupting edits.
- These guards rely on game-thread event dispatch. Other-screen-specific registration or dirty-state inspection is not provided by the upstream public API; B18 remains open.

## StardewUI

- A shared process-lifetime ledger keyed by mod identity, canonical mod root, and provider ID validates all requested mappings before appending. Directory aliases are resolved, traversal outside the mod is refused, required view directory must exist, and optional missing sprite/custom-data directories are skipped. Identical mappings are no-ops; conflicting or uncertain mappings require restart. Exact prefix collisions across kinds are refused; nested custom-data prefixes remain supported.
- Asset preload is once per mod registration lifetime, as required by upstream. Additional optional directories can be registered later and are loaded lazily; metadata preload accepts new distinct model types after initial preload. A provider throwing during registration can leave prior appended mappings; those are retained and the uncertain mapping is fenced because no upstream unregister exists.
- Build a candidate layout, validate unique IDs across menu/HUD and nonempty required view names by running builder definitions without invoking context/resource/controller providers, then register/preload and publish. Published definitions are immutable. Builders run again at instance creation for per-instance closures. Definition, validation, registration or preload failure retains the previous layout and generation. Live handles are not closed on rebuild; a removed ID remains usable through its previously owned handle until explicit close/hide/session teardown, but cannot create new instances.
- View names are validated for presence, not actual asset loading: provider resolution still occurs at instance creation.

## Qualification

Eight new source-linked portable xUnit cases cover known-good restoration, uncertain register/unregister, mapping conflict/deduplication/failure fencing, incremental preloading, invalid layout, and generation-safe replacement with live HUD. LMH portable floor 104 → 112; B07 aggregate floor 163 → 171. Three source contracts cover staging, scheduler guard/cancellation/expiry and atomic layout publication. Local source suite 268/268, R1 and R2 verifiers, four manifests and hosted policy/source contracts pass. No SDK installed in the local workspace; hosted portable compilation and game-reference compilation/runtime are not inferred.

Live acceptance still required: repeated forced/non-forced registration with GMCM and GMCM Options, locale while editing (title/in-world), registration failure and rollback, save/title readiness and expiry, dispose, repeated asset registration and preload with StardewUI, and layout generation changes while menu/HUD live. Test actual optional dependencies and missing-dependency paths. Next implementation B17 after hosted portable qualification.
