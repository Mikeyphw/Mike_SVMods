# B24 — Preview texture ownership and swatch lifetime

Baseline PR #9: `f6e75d0e3916300ef1eb578df99cd590465ecc6d`; all six hosted workflows passed.

## Ownership inventory

| API or path | Ownership |
|---|---|
| Game1.content / SMAPI GameContent / ModContent / pack ModContent.Load / ItemRegistry.GetTexture | Borrowed, not manually disposed by these mods |
| LMH breeding/mappings/egg previews, RoosterControl StardewUI and GMCM previews, EggsInWild wild-animal sprites | Borrowed texture + region |
| Game1.staminaRect (white pixel) | Borrowed; no per-color allocation |
| EggsInWild projectile texture and tracker overlay | Borrowed game or SMAPI mod content |
| DynamicCloneObjectTextureLoader and MaleCloneTextureLoader asset load factory | Newly allocated resource, transfers to content manager after successful factory return |
| Colors CropTexture, CloneTexture, ConvertToGrayscale | Distinct caller-owned result; source borrowed |
| Colors.ColorImageWithOwnership | Explicit result: distinct owned texture or borrowed input alias on failure |
| Colors.ColorImage legacy wrapper | Same alias behavior for compatibility; callers must not dispose an alias |
| Colors.PatchTexture | Mutates/returns existing target; ownership unchanged |

## Changes

- Egg thumbnails and selected preview use actual borrowed atlas regions, not CPU-cropped or cloned textures. The region calculation preserves previous tile size for narrow custom atlases, rejects negative/out-of-range/overflowing source indices rather than selecting an unrelated sprite, and rejects disposed textures. Three fixed diagnostic rate limiters distinguish intentionally missing records (Trace), invalid crops (Warn) and load exceptions (Warn), each at most once per 30 seconds under normal wall-clock progression.
- StardewUI pinned source `7357664646a4d93bad533d92f66c859d2b94c2ac` Core/Widgets/Image.cs exposes Tint and multiplies draw color; bind opaque RGB for selected override, white for transparent/no override, preserving source alpha. Swatches bind the representative color using the game-owned white pixel (staminaRect) and a 1x1 source region. Removed the unbounded static GPU color cache: **zero editor-owned generated preview or swatch textures**. Thus no eviction, generated texture leases or intermediate crop disposal are necessary in the editor. UI geometry and IDs remain unchanged. Render parity across installed StardewUI versions and sampling modes is B25/live qualification.
- The B15 owner contract transfers the disposable LMH hub; screen-scoped UpdateTicking refreshes invalid borrowed references while the colors tab is active, without reloading drafts or catalogs. It detects disposed atlas references and changed/invalid white pixel, rebinds as needed, and removes the subscription after view teardown. No worker-thread GPU allocation or disposal. The view model drops its borrowed preview/row references, never disposing a shared asset. Missing-source recovery and dependency-aware invalidation beyond disposed references remain B26.
- Central allocation helper transfers ownership only after upload succeeds, releases a partially initialized new resource if upload throws, and preserves the original exception if cleanup fails. Legacy ColorImage uses explicit alias classification; allocation helper also used by grayscale/crop/clone and both generated clone asset factories. No gameplay tint or source resolution changes intended here.

## Verification

12 source-linked portable xUnit cases cover transfer, initialization failure, disposal failure, alias classification, valid/narrow crops, overflow/negative/out-of-bounds indices, and constant-state diagnostic throttling. LMH portable minimum 86→98 per host; B07 aggregate 145→157. Three source admission tests verify zero editor texture allocation, draw-time tint, owner subscription and factory ownership. Two game-reference hub tests cover no-override/opaque tint and idempotent disposal. No NuGet graph or lock changes.

Local source contracts: 261 passed. R1 and R2 source gates and manifests passed. SDK absent on implementation host; hosted portable compilation and game-reference build/runtime are separate gates.

## Live acceptance

Switch/recolor dozens of eggs, refresh palette lists, close/reopen in the same and different saves, and inspect GPU allocation counts. Confirm original atlas remains usable by other mods and actual game white pixel/tint appear visually equivalent; check device reset, disposed atlas refresh timing, rapid navigation and absence of ObjectDisposedException. The source change removes all explicit editor GPU allocation sites, but no live GPU memory or visual measurements are claimed.

Hosted B24 head `684910326393ce2c0eb11561c8f86a8d92e25ac4`: CI 51352770547, B07 51352770623, DN03-FINAL 51352770534, DN03-R5 51352770555, DN03-R7 51352770537 passed. M02 51352770704 was still in progress at the B14 checkpoint.

Next: B14 (implemented separately).
