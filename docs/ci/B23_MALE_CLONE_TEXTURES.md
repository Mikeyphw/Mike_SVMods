# B23 — Male clone texture loader and Release integration materialization

Baseline: PR #9, `5e24de0f0f2d006ccdb7ae73d557371c729504a6`; six hosted workflows passed.

## Runtime changes

- Separate typed handler for exact `Animals/MaleClones/<pack>/<female>/<Adult|Baby|Harvested|Shop>` routes. Stable clone IDs, virtual asset paths and content pack IDs remain unchanged. New clone placeholders seed configured visual fields, retaining preexisting entries and explicit external texture names; original sprite dimensions and shop bounds supply defaults. Runtime bookkeeping rebuilds route/fallback records and accepts repeat processing of the same canonical route. The object loader and machine mapping remain independent.
- Exact manifest and female key matching against runtime-recorded metadata; numeric/unknown types, extra path segments, traversal, Windows device names, links and ambiguous case matches are rejected. Disk lookup preserves actual casing (including bundled lowercase `shop.png`); third-party packs are not hardcoded. Built-in integration identities are reserved against duplicate owned packs.
- Lazy SMAPI pack-content load; validate animation frame grid (at least four columns and four rows) or complete shop source rectangle. On missing/invalid file, try only the corresponding explicit original texture if it fits. No recursive male clone fallback. If absent or unsuitable, log a visible magenta diagnostic texture rather than showing an unrelated species. Missing harvested assets only enter the loader if explicitly configured as CP. Copies are returned rather than aliasing or disposing borrowed textures; SMAPI owns the returned asset. Track loaded names for invalidation on full refresh, breeding-data reload, save load and return to title.
- Legacy adapter and public TextureManager compatibility entry point delegate to the same typed handler; only the pipeline registers an active handler. Explicit external texture values retain existing behavior.

## Pack materialization

Dev keeps existing editable `data/Integrations` directories. Non-Dev builds embed only the tracked integration PNGs with their relative paths in logical resource names, in addition to existing generated JSON. The loader materializes `content.json`, optional manifest, all locale JSON and exact existing PNG bytes into an isolated `.lmh-integration-cache-b23/<content digest>` under the mod. The source inventory is allowlisted; paths are checked before writes. Staging uses a unique sibling dir and atomic rename; interrupted staging is never consumed. Verified cache entries are reused; corrupted entries are left untouched and a fresh versioned directory is written. User-owned packs and previous temp packs are not overwritten. Old content-addressed/staging dirs may be removed manually when the game is closed; no automatic deletion of external packs. No game DLLs or new game assets added.

## Verification

- Source inventory: eight Vanilla Game animals × adult/baby/shop = 24 exact case-sensitive PNG references. Rooster addon integration has no CP texture references. All 24 existing PNG headers and source bounds pass. Existing locale JSON retained; future locale files included by the same enumeration.
- 21 source-linked portable xUnit cases cover route/type/identity, unsafe paths, case-preserving lookup, explicit original/external paths, dimensions, no-op/modified cache recovery, path rejection and the **actual shared MSBuild PNG resource declaration**. The portable fixture reads both pack JSON inventories and materializes all 24 embedded PNGs, checking bytes and filenames. LMH portable minimum rises 58→79 per host (B07 aggregate 117→138); no package graph or locked dependency changed.
- Local source contracts: 258 tests passed. R1/R2 and policy gates checked separately.
- Full Debug/Dev/Release game-reference compile and actual runtime are pending: local SDK unavailable. The portable build proves the shared resource declaration when hosted tests pass, not the complete mod DLL or installed release.

## Runtime matrix still required

- Verify actual rendered adult/baby/shop for all eight bundled animals in Dev and Release, and harvested if configured. Check original fallback and diagnostic placeholder on broken third-party packs and malformed dimensions.
- Verify external texture names and overrides, mixed-case filenames, content refresh, returning to title and loading a second save. Test SMAPI cache invalidation without disposing borrowed textures. Full animation frame layout compatibility beyond the conservative grid check remains a live-game gate.
- Inspect real Release DLL/zip and runtime temporary pack files including every locale; ensure no editable source data, game assemblies or extra assets were published. B25/B26 retain broader preview/gameplay parity and dependency-aware invalidation.

Hosted on B23 head `fb9b6904f57558de35834af13eab6b2c512a1012`: CI 51343392178, B07 51343392258, DN03-FINAL 51343392130, DN03-R5 51343392280 and DN03-R7 51343392223 passed. M02 51343392237 was still in progress at the B15 implementation checkpoint.

Next: B15 (implemented separately). No release qualification implied.
