# B34-HF01 — First Android runtime hotfix

Addresses the supplied SMAPI 4.5.2.5 / Stardew Valley 1.6.15 log, not a
completed runtime acceptance matrix.

- GMCM 1.16.0: inspect the raw API for the exact optional gamepad-complex
  method signature before asking SMAPI to build that proxy. Released
  AddComplexOption remains the fallback; modern providers can still bind.
- RoosterControl: the five built-in Meara.Roosters keys are optional when
  that provider is absent. Other validation and missing explicit custom keys
  remain fatal; an installed Meara provider must supply its expected keys.
- LetMeHatch: SMAPI's Newtonsoft.Json reader/writer and the embedded
  System.Text.Json reader preserve scalar, ordered-array and empty egg-ID
  data. The normal SMAPI content pack loader is retained, including its
  clone configuration field handling. Regression tests also read both
  real bundled content files.
- The base game asset error for Animals/BabyGoat is outside the mods'
  scope. Repair the matching Android game installation if that error persists.

The existing B32/B33 hosted candidate gate is reused, with its feature branch
allowlist replaced by the exact HF01 branch. After both builds pass, use a
fresh, complete same-configuration set of all four mod ZIPs. Repeat the
save-load test with GMCM 1.16.0 and no Meara provider, then with a supported
rooster provider if available. Verify LetMeHatch loads both built-in packs,
opens its settings, and advances a day. Collect a fresh SMAPI log. Continue
the full combined acceptance matrix; a passing build is not a device
runtime pass.
