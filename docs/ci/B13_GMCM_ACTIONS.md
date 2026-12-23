# B13 — GMCM action controls and R1 reconciliation

Baseline: PR #9, `b35f948905c81995bb9b2f198c46c9a715638e22`.
All six B12 workflows completed successfully before this change.

## R1 verifier

The obsolete pre-consolidation occurrence counts were replaced by an explicit
multiset of normal option IDs, three action sites, six normal pages, eight
normal/root links (including the guarded Dev link), and the five restored Dev
pages plus four child links. The EIW Dev guard and invocation are checked, and
the existing Dev binding and locale tests remain intact. R1B/C and earlier
R1D normalization checks continue to run; R1E is now reached. New EIW locales
are permitted and validated by B11 locale parity, rather than forbidden by R1.
Missing rg/search errors are failures, not empty success. Mutation tests reject
renamed actions, misplaced actions, renamed options/links and missing Dev guards.

## Action-control implementation

- Each existing DSL action uses a real visible button rather than an empty
  complex option and an unrelated field-change callback. IDs, names, callbacks,
  options, persistence schemas and optional dependencies are unchanged.
- An input gesture requires press and release while the current, visible,
  enabled control on the exact manifest/page/menu is eligible. Coordinates
  use the game's UI-scale mouse query and scissored drawing bounds. Draw
  records visibility and snap geometry; it never executes the action.
- Dispatch occurs at UpdateTicked, with eligibility checked again. Save/reset,
  scroll/resize, focus loss, closure, title transition, unregister and stale
  visibility cancel pending work. Input handlers detach when the page ceases
  to be current; unregister disposes controls. Nonforced registration of an
  already registered layout is a no-op to avoid duplicate action subscriptions.
- Independently discover the modern GMCM custom snap API (signature checked
  against upstream develop `c1f7c3f8d8ce6e4d79425ab97ac011008883553d`).
  Stable snap component/refresh delegates and controller A activation are
  provided when available. No new required version or add-on; the legacy
  complex option uses mouse input. Existing configurable editor keybinds
  remain the controller fallback. Neither path uses GMCM Options notifications.
- Editor launchers require a loaded save and discovered StardewUI. Until B14
  implement safe parent/child and dirty-state handoff, refuse a nested GMCM
  parent context (current host would replace the root). Tooltips instruct the
  player to save or discard cached edits before launching, or close GMCM and
  use the configured keybind. The direct GMCM path still uses the existing
  standalone editor opening behavior; preserving unsaved GMCM drafts is NOT
  qualified and remains B14. No automatic save/reset is invoked by the button.

## Qualification

Local Linux: R1 complete through R1E; R2 8/8 placement checks; all 255 Python
tests pass; manifest, target ownership/jobs, hosted SDK, NuGet policy/locks,
R06/R06b, Devtool actions, DN03 final and DN03 R5 source checks pass.

Eight source-linked xUnit gesture tests cover press/release, holds, disabled,
outside/release, mismatched buttons, cancellation, stale dispatch and reopen.
The portable LMH suite minimum rises 50→58 per host; the complete B07 minimum
rises 99→107 per host. Existing other suite minima, M02 native graph and locks
remain unchanged. Hosted execution pending at publication. No local dotnet
SDK (command not found); no game compile or runtime test performed.

## Runtime acceptance still required

- Real GMCM with and without GMCM Options and supported modern/legacy APIs;
  verify each launcher, mouse press/hold/release, controller A snap/focus,
  disabled state on title/no StardewUI, configured keybind fallback,
  repeated open/scroll and scaled UI. The legacy GMCM API provides no explicit
  dropdown/overlay focus contract; public menu/focus/visibility guards are
  used, but overlay interception and upstream snap-region refresh behavior
  require runtime validation before claiming controller or input parity.
- Save/reset without pressing never activates. Close, page change, focus loss,
  scroll, resize, locale/rebuild and return to title invalidate queued input.
- Test all three editor families and separate root/child cases. Verify no
  unrelated parent replacement and no stale handler invocation. B14 owns
  preserving parent/page/cached GMCM data; B18 owns multi-screen parity.
- Full Debug/Release/Dev game-dependent compile and smoke remain unqualified.
  Do not publish a release based on portable evidence.

Next recommended implementation: B21 (provider selection and transactional save).
