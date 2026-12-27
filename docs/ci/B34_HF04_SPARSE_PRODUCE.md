# B34-HF04 — Sparse farm-animal produce

The Android SMAPI 4.5.2.5 / Stardew Valley 1.6.15 log from December 27
reported six exceptions each in EggListEditor.SetUpEggList and
BirthTextEditor.GetBirthTextCondition. Both concatenated nullable farm-animal
produce lists before their downstream null checks.

- Read normal and deluxe lists independently, in the original order, ignoring
  absent collections, null entries and blank item IDs without changing the
  asset's collections. Apply the same reader to breeding and cloning paths.
- Preserve the original reference-based union semantics where used, and
  initialize collections only where an intentional write requires them.
- Avoid indexing missing objects while discovering breeding eggs.
- Game-linked tests cover all four normal/deluxe availability combinations,
  malformed entries, subsequent animals, and non-mutating reads.
- B34-HF03 optional-provider diagnostics remain unchanged. Lyete's Roosters
  is a separate missing dependency, not an alias for RoosterControl.
- RoosterControl daily summaries can include choices for absent providers,
  but farm-animal produce edits guard against absent target animals. The log
  does not establish that those choices were applied.
- EggsInWild filters the four missing Mizu Quail animal keys against actual
  available game data. The correct replacement keys require provider data;
  no guessed mappings or suppressed diagnostics are introduced.

Run both trusted hosted matrix jobs and install the matching four-mod Dev
candidate. Load the same save and reproduce asset invalidation and hatching
configuration changes; verify zero Let Me Hatch asset-edit exceptions and
check that valid normal and deluxe egg-producing animals remain editable.
Live Android runtime qualification is separate from hosted compilation.
