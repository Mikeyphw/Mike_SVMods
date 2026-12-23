# B31 — Shared asset registry and real provider previews

Source implemented, hosted and game qualification pending. Cumulative successor to B30.

- ModAssetHandler now registers whole normalized locale-free virtual names using ordinal case-insensitive identity, resolves unique actual on-disk spelling under the mod root, and replaces a validated registry as a batch. Duplicate names/aliases, traversal, unsupported extensions, missing files and ambiguous case are rejected. Explicit full-name aliases are supported by the registry; none are needed by the migrated callers. Missing requested assets are not served from an unrelated error-item path.
- Shared path rules also serve male clone pack resolution and StardewUI directory registration. Atlas-region validation is shared with LMH, EIW and GMCM; borrowed preview references are not disposed or manufactured.
- RC provider choices resolve an exact live provider catalog entry and try its male keys before both-role keys in catalog order. Unknown/unavailable previews remain semantic text; the original keep/all sentinel IDs and provider IDs remain stable. Eggs and produce item previews use ItemRegistry rather than manually indexing the wrong atlas or supplying an error-item sprite.
- The StardewUI provider rows retain borrowed textures, refresh via menu-owned coalesced invalidation on the next screen update, and preserve the draft. The GMCM image-choice snapshot retains its existing menu lifecycle and checks disposed/invalid crops at draw; updated assets are resolved on normal choice refresh/reopen. The preview refresh watches all invalidations (not only provider-specific ones).

## Evidence

- 305 local Python source-contract tests passed, including five B31 tests.
- Inventory: 69 PNG headers, 33 enum registrations, 15 local TMX sheet or integration shop crop references validated. Image count is an observation, not a required fixture count. No game asset files are copied.
- Portable test roster gains eight registry/region cases and three provider-policy cases. Linux and Windows execution and actual game/SMAPI compilation remain pending; no .NET SDK is installed in this workspace.
- Existing Dev/Release packaging declarations and portable LMH Release-resource tests are preserved; actual game-dependent package contents are not yet qualified.

## Live acceptance (B22/B32)

Exercise EIW maps and custom objects, LMH male clone paths, RC provider selection with and without GMCM Options, duplicate labels, missing provider texture, day transitions and asset replacement, both menu variants, and confirm no disposed borrowed texture is drawn. Verify Dev/Release packages and Linux/Windows filesystem behavior.
