# B34-HF03 — Provider-aware diagnostics

The second Android log (SMAPI 4.5.2.5, Stardew Valley 1.6.15) reached playing
mode and contained no SMAPI error-level lines. It exposed nine misleading
compatibility findings when no rooster providers were installed.

- Classify the four exact built-in optional vanilla egg slots as unavailable
  only when the animal exists and the slot is absent. Missing vanilla animals,
  blank entries, wrong references and explicitly selected unavailable sources
  remain errors. Empty optional egg roles are informational only if every
  active candidate is an expected absent slot (or none exists).
- Inspect installed-provider object IDs and retain invalid active sources as
  errors. Startup, GMCM and the detailed console report use the same assessment.
  Empty provider catalogs are expected only if no provider declaration applies;
  catalog load errors and malformed active catalogs remain visible.
- LetMeHatch logs known absent Meara/Blaklyte keys at debug level only inside its
  built-in rooster integration. Third-party and vanilla data, unknown keys,
  and absent animals from installed providers still produce warnings. Filtering
  does not fabricate animals, enable breeding, or change the available catalog.
- Regression coverage includes the exact five unavailable roles/four absent
  slots from the log, custom and malformed references, explicit selections,
  and missing objects from installed providers. Portable RC minimum rises to 36.
- The hosted job retains the pinned private reference checkout and B33
  candidate admission. No changes to the game content or third-party mods.

After both hosted builds pass, install a matching four-mod Dev set and repeat
save-load with no rooster providers. Expect 5 unavailable egg roles and 4 source
slots, with no compatibility errors on the same vanilla data. Test with each
optional provider present, open all settings editors, exercise breeding/hatching
and sleep through the next day. The log is not yet a full runtime matrix.
