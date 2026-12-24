# B21 — RoosterControl compatibility selection transaction

Baseline: PR #9, `e5d203998d684c74ef43ba76e18e0a4faa0a18fd`.
All six PR workflows at the baseline succeeded.

## Implementation

- Replace the conflicting all-mode toggle and single-provider selector with one
  stable-ID selection in both the optional visual picker and standard dropdown.
  Keep the existing `compat.sources.roosters` field ID; retire only the conflicting
  `compat.sources.roosters.useAll` UI field. The old translation keys remain.
  Select all, a specific provider, or keep the current selection (including a
  custom subset or unavailable provider). Tokens are UI-only; IDs are prefixed
  in the widget so a real provider named `__ALL__` cannot collide. Save schema unchanged.
- GMCM's cached setters stage only differences from the layout baseline. Both
  picker styles use the same mapping; invalid indices are rejected rather than
  silently selecting index zero. Stable catalog ordering is independent of labels.
  Save consumes the draft once; title/load/reset/rebuild invalidate old drafts.
  Explicit armed resets override only their own staged domain; ordinary save
  does not reset providers. Other config saves retain their prior semantics.
- StardewUI shares candidate validation and commit, displays custom/unknown
  selections accurately, and stages egg dropdown edits. Discard does not write.
  A changed catalog or stale selection baseline refuses the draft. The editor
  retains an invalid draft for correction; GMCM logs refusal and queues rebuild.
- Validate the detached candidate before writing; compare semantic state and
  skip identical writes. Commit writes once through RC's save store, publishes
  fields only after successful write, then applies runtime refresh once.
  SMAPI controls eventual on-disk save timing; this is not a filesystem
  transaction guarantee. Runtime refresh failure is logged after accepted write.
- Separate config fingerprint avoids unnecessary normal config saves/invalidation
  on unchanged GMCM Save if serialization succeeds; if fingerprinting fails,
  preserve normal config save behavior. Existing config reset is distinct from
  per-save compatibility reset; simultaneous config and compat updates share refresh.

## Qualification

Local: Python contract suite, R1, R2 (8/8), manifests, ownership, job contracts,
SDK/lock policy, R06/R06b, Devtool and DN03 source gates passed.
Portable suite adds ten linked xUnit cases for all/single/keep, ordering,
catalog removal/empty, token collisions, write failure, staged discard, unrelated
egg edits and idempotence. RC portable minimum 17→27 per host; B07 aggregate
minimum 107→117. Hosted results pending publication. No SDK available locally;
full game-reference compile and interactive acceptance remain unverified.

## Runtime acceptance required

- GMCM with and without Options: all→Save unchanged, all→single→Save, single→all,
  subset→Save, unrelated egg/config edits, cancel, reset, repeated Save;
  validate real cached setter order, single write and runtime refresh counts.
- StardewUI: same transitions plus dirty discard, dropdown, invalid catalog,
  save failure, host versus farmhand, and return to title/reopen.
- Exercise real catalog updates and provider resolution after day start.
  The existing startup catalog repair policy remains unchanged (not a new
  persistent none mode). B31 owns actual visual provider previews.
- B23 is next after hosted checks. No release qualification implied.

## Hosted follow-up

B21 commit `5e24de0f0f2d006ccdb7ae73d557371c729504a6` passed all six PR workflow runs (CI 51336980075, B07 51336980017, DN03-FINAL 51336980085, DN03-R7 51336980150, DN03-R5 51336980222, M02 51336980055). Game compile/runtime qualification remains open.
