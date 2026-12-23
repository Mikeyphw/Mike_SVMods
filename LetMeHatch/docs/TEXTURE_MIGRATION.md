# B09 — Dynamic clone texture migration audit

## Runtime contract

- The existing NestCore content pipeline registers one dynamic object texture loader. Normal, large and fertilized clones use `Mods/<UniqueId>/Objects/Clones/<cloneId>` with sprite index 0 regardless of the tint setting.
- The legacy shared object sheet, gray texture cache, and repeated `TextureInfonew.json` writes are removed. No legacy sheet PNG was tracked on the audited branch; animal content-pack textures and machine item-mapping records are retained.
- The original clone and fertilized variant have independent texture mapping records. Modded string object IDs are parsed as well as vanilla numeric IDs; their existing unfertilized clone IDs retain their original object and animal segments. Native Meara fertilized eggs still use the existing bypass.
- Egg source selection remains unchanged. Fertilized variants retain their color metadata and fertilized tag without modifying the original object's fields.
- Original texture: use the vanilla sheet only when the source has no texture name. A missing explicit custom texture yields a transparent fallback rather than an unrelated vanilla sprite. Invalid sprite indices clamp to complete 16×16 tiles; undersized images yield transparent pixels.
- Tint order: explicit nontransparent original-object config override → valid saved per-animal color → valid `ClonedColor` → tag or deterministic fallback palette. Newly generated saved colors no longer store transient explicit overrides. Previously saved colors are retained (their provenance is unavailable). Disabled dynamic tint or `None` returns the original pixels; milk also respects `ColorClonedMilk`.
- SMAPI owns returned GPU textures; the loader tracks asset names, not a second texture cache. Clear/rebuild invalidates tracked assets via SMAPI, deduplicates names, and retains failed invalidations for retry. Config updates, GMCM save/reset, StardewUI saves, day start, full content invalidation and the existing dev clear-cache command use this path. Preview logs report the actual texture candidate and crop.
- External animal texture routing and old save IDs are not redesigned in this overlay. [B23](../../docs/ci/B23_MALE_CLONE_TEXTURES.md) separately implements male clone texture loading and Release materialization; live verification remains pending.

## Verification

19 new source-linked xUnit cases run in the existing locked LetMeHatch portable project on Linux and Windows (minimum 38 total cases at B09; B11 raises the suite minimum to 50). They exercise modded and vanilla IDs, asset routing, tint settings/order, hex parsing, crop bounds, texture fallback candidates and invalidation retry/reload behavior. The coverage workflow includes the same linked production files. These tests do not instantiate XNA textures or a live SMAPI game.

## Manual game QA (pending)

Use a disposable save with Stardew Valley, SMAPI and the required mods installed. Record game/mod versions, logs and screenshots.
- [ ] Build Debug, Release and Dev with the game's references present.
- [ ] Check regular, large and fertilized vanilla and custom-ID eggs; each clone reports its own dynamic asset with SpriteIndex 0, and normal eggs remain unfertilized.
- [ ] Test native Meara fertilized eggs and verify that existing missing-source diagnostics remain intact.
- [ ] Verify original sprite colors with tint disabled and None, and compare Grayscale and Multiply with explicit config, saved color, custom field and tag-derived colors.
- [ ] Toggle milk coloring independently; check an existing cow/goat milk clone as well as a newly generated one.
- [ ] Change/remove an explicit object override through GMCM and the StardewUI Colors editor; check already-visible and newly loaded clone sprites after refresh and day start.
- [ ] In Dev, use `lmh debug clone-texture preview <cloneId>`, healthcheck, stats and clear cache; verify source texture, crop and refreshed sprite, with no disposed-texture or out-of-bounds exceptions.
- [ ] Verify machine rules for normal and fertilized clones after a day transition, and verify male animal content-pack textures are unchanged.
- [ ] Test missing/undersized custom texture assets: transparent fallback and useful diagnostics, never unrelated vanilla icons.

Do not mark the game-dependent build/runtime gates passed until this matrix has been executed.
