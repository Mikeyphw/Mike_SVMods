# B10 — Consolidated StardewUI editors

## Source and automated qualification

All three active hubs use NestCore's managed controller host, a per-menu close guard,
and return-to-title teardown. A repeated open of the same active menu preserves
its draft. LetMeHatch tracks numeric-only, invalid, color and item-mapping changes;
valid color/mapping changes survive navigation; breeding changes require save or
discard before changing female/pack. RoosterControl and LetMeHatch mark dirty tabs
independently of validation. EggsInWild requires explicit discard confirmation
before a subsequent close attempt.

The ordinary CI source-contract suite discovers `test_b10_editor_runtime.py`.
Game-dependent editor regression tests are in the existing LetMeHatch and
EggsInWild test projects. Source checks and viewmodel tests are not proof that
StardewUI renders or that controller callbacks behave correctly in the game.

## In-game acceptance (pending)

Run with a disposable save, compatible SMAPI/StardewUI, and the three mods plus
NestCore. Record exact mod/game versions, build SHA, test results and SMAPI log.

- Each mod: launch without optional StardewUI; game loads without a new error,
  launchers are unavailable or report the missing dependency cleanly.
- Each mod: with StardewUI present, enter a save and open via configured keybind
  and GMCM launcher. Switch every visible tab, including debug in Dev builds.
  Close via Escape, outside click and close button; reopen repeatedly.
- LetMeHatch: test each editor (breeding, colors, mappings, settings, debug);
  edit text alone, invalid numeric/hex input, male/egg/mapping navigation,
  save/discard, and restart to verify persistence. Invalid/dirty tabs must
  prevent accidental close; save/discard restores clean close.
- RoosterControl: compat, produce, settings, debug; edit, switch tabs, save/discard,
  and verify persisted settings/asset refresh. Invalid dirty settings block close.
- EggsInWild: wild animals, progression, selection and authoring; dirty close
  cannot be confirmed by repeated close attempts alone. Confirm explicitly then
  close, or cancel and continue editing. Verify save, discard, and reload.
- Each mod: return to title after opening a hub, load another save, reopen, verify
  no stale menu/controller or previous-save draft. Check logs for binding failures,
  disposed objects, asset lookup failures, and unexpected exceptions.

B10 runtime acceptance remains pending until the recorded smoke matrix passes.
