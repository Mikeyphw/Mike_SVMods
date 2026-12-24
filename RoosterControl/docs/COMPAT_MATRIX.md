# Compat matrix

This doc is a **living test matrix** for RoosterControl’s compat catalogs. It’s meant to answer:

- *What sources/providers exist today?*
- *What do they depend on?*
- *What should we see in `ra_compat status/validate`?*

See also:
- `docs/PLAN.md` (phases)
- `docs/CHECKLIST.md` (completion tracking)
- `docs/TODO.md` (next work)
- `docs/COMPAT_TEMPLATES.md` (schemas + content-pack templates)
- `examples/contentpacks/RoosterControl.ExampleCompatSources/` (known-good pack)

## How compat works (high level)

RoosterControl loads two CP-patchable catalogs:

- **Egg sources**: `Mods/<RoosterControlId>/compat/egg_sources`
- **Rooster providers**: `Mods/<RoosterControlId>/compat/rooster_sources`

The mod also has built-in defaults (see `Application/Compat/CompatSelectionService.cs`) which are retained when content packs replace or extend the catalogs.

**Selections are per-save**. If a selected entry becomes invalid (missing item / missing `Data/FarmAnimals` key / bad index), RoosterControl will:
- **WARN** in `ra_compat validate` and `ra_compat status`
- deterministically repair selections (or disable the affected feature when catalogs are empty)

## Commands for QA

- `ra_compat status` — single-block health + selections summary
- `ra_compat validate [EggKind]` — deeper validation (missing deps are **WARN**)
- `ra_compat list` — prints catalogs + current per-save selections
- Reset:
  - `ra_compat reset-all`
  - `ra_compat reset-eggs <EggKind|all>`
  - `ra_compat reset-roosters`

## Egg sources catalog (defaults)

| EggKind | SourceId | DisplayName | Type | Ref | Requirements |
|---|---|---|---|---|---|
| BrownEgg | `farmanimal:brown-chicken:egg0` | Brown Chicken (EggItemIds[0]) | FarmAnimalRef | `Brown Chicken` → `EggItemIds[0]` | Requires `Data/FarmAnimals` key `Brown Chicken` with `EggItemIds[0]`. |
| LargeBrownEgg | `farmanimal:brown-chicken:egg1` | Brown Chicken (EggItemIds[1]) | FarmAnimalRef | `Brown Chicken` → `EggItemIds[1]` | Requires `Data/FarmAnimals` key `Brown Chicken` with `EggItemIds[1]`. |
| WhiteEgg | `farmanimal:white-chicken:egg0` | White Chicken (EggItemIds[0]) | FarmAnimalRef | `White Chicken` → `EggItemIds[0]` | Requires `Data/FarmAnimals` key `White Chicken` with `EggItemIds[0]`. |
| LargeWhiteEgg | `farmanimal:white-chicken:egg1` | White Chicken (EggItemIds[1]) | FarmAnimalRef | `White Chicken` → `EggItemIds[1]` | Requires `Data/FarmAnimals` key `White Chicken` with `EggItemIds[1]`. |
| BlueEgg | `farmanimal:blue-chicken:egg0` | Blue Chicken (EggItemIds[0]) | FarmAnimalRef | `Blue Chicken` → `EggItemIds[0]` | Requires `Data/FarmAnimals` key `Blue Chicken` with `EggItemIds[0]`. |
| BlueEgg | `meara.roosters:meara.roostersblueegg` | Meara Roosters: Blue Egg | ItemId | `Meara.RoostersBlueEgg` | Requires item `Meara.RoostersBlueEgg` (likely `Meara` pack/mod). |
| BlueEgg | `6480.blueegg:6480.blueegg_blueegg` | 6480's Blue Egg | ItemId | `6480.blueegg_BlueEgg` | Requires mod `6480.blueegg` and its object. |
| LargeBlueEgg | `farmanimal:blue-chicken:egg1` | Blue Chicken (EggItemIds[1]) | FarmAnimalRef | `Blue Chicken` → `EggItemIds[1]` | Requires `Data/FarmAnimals` key `Blue Chicken` with `EggItemIds[1]`. |
| LargeBlueEgg | `meara.roosters:meara.roosterslargeblueegg` | Meara Roosters: Large Blue Egg | ItemId | `Meara.RoostersLargeBlueEgg` | Requires item `Meara.RoostersLargeBlueEgg` (likely `Meara` pack/mod). |
| VoidEgg | `farmanimal:void-chicken:egg0` | Void Chicken (EggItemIds[0]) | FarmAnimalRef | `Void Chicken` → `EggItemIds[0]` | Requires `Data/FarmAnimals` key `Void Chicken` with `EggItemIds[0]`. |
| LargeVoidEgg | `farmanimal:void-chicken:egg1` | Void Chicken (EggItemIds[1]) | FarmAnimalRef | `Void Chicken` → `EggItemIds[1]` | Requires `Data/FarmAnimals` key `Void Chicken` with `EggItemIds[1]`. |
| LargeVoidEgg | `meara.roosters:meara.roosterslargevoidegg` | Meara Roosters: Large Void Egg | ItemId | `Meara.RoostersLargevoidEgg` | Requires item `Meara.RoostersLargevoidEgg` (likely `Meara` pack/mod). |
| GoldEgg | `farmanimal:golden-chicken:egg0` | Golden Chicken (EggItemIds[0]) | FarmAnimalRef | `Golden Chicken` → `EggItemIds[0]` | Requires `Data/FarmAnimals` key `Golden Chicken` with `EggItemIds[0]`. |
| LargeGoldEgg | `farmanimal:golden-chicken:egg1` | Golden Chicken (EggItemIds[1]) | FarmAnimalRef | `Golden Chicken` → `EggItemIds[1]` | Requires `Data/FarmAnimals` key `Golden Chicken` with `EggItemIds[1]`. |
| LargeGoldEgg | `meara.roosters:meara.roosterslargegoldegg` | Meara Roosters: Large Gold Egg | ItemId | `Meara.RoostersLargegoldEgg` | Requires item `Meara.RoostersLargegoldEgg` (likely `Meara` pack/mod). |
| RoosterEgg | `blaklyte.cp.rooster:blaklyte.cp.rooster_rooster_egg` | Blaklyte Roosters: Rooster Egg | ItemId | `Blaklyte.CP.Rooster_rooster_egg` | Requires item `Blaklyte.CP.Rooster_rooster_egg` (likely `Blaklyte` pack/mod). |


Explicit `Fertilized*Egg` kinds are not selectable catalog roles. The runtime keeps an existing fertilized mapping if its object is present; otherwise, when synthesis is enabled, it prefers the available large base, then normal base, and uses the stable `<base>_Fertilized` ID.

## Rooster providers catalog (defaults)

> If **no rooster providers** are available, RoosterControl will warn and disable provider-based rooster roles until a pack provides sources.

| ProviderId | DisplayName | RoosterEggItemId | FarmAnimal keys | Requirements |
|---|---|---|---|---|
| `Meara.Roosters` | Meara Roosters | — | `cockbrown`, `cockwhite`, `cockblue`, `cockvoid`, `cockgold` | Requires `Data/FarmAnimals` keys: `cockbrown`, `cockwhite`, `cockblue`, `cockvoid`, `cockgold` |
| `Blaklyte.CP.Rooster` | Blaklyte Roosters | `Blaklyte.CP.Rooster_rooster_egg` | `Rooster`, `White Rooster`, `Blue Rooster`, `Desert Rooster`, `Trans Rooster`, `Cockatrice` | Requires `Data/FarmAnimals` keys: `Rooster`, `White Rooster`, `Blue Rooster`, `Desert Rooster`, `Trans Rooster`, `Cockatrice` |


## Scenario matrix (expected outcomes)

| Scenario | Expected `ra_compat status` | Expected `ra_compat validate` | Notes |
|---|---|---|---|
| No rooster packs installed | WARN: rooster sources catalog empty | WARN: provider deps missing / empty catalogs | Rooster-provider features disabled until providers exist. |
| Only Meara installed | Providers include `Meara.Roosters` | No WARN for `cock*` keys; egg item IDs present | Blue and large blue/void/gold items come from Meara item IDs where selected. Native fertilized mappings are independent of catalog selections. |
| Only Blaklyte installed | Providers include `Blaklyte.CP.Rooster` | No WARN for Blaklyte farm animal keys; RoosterEgg item present | Rooster egg source available as `blaklyte.cp.rooster:blaklyte.cp.rooster_rooster_egg`. |
| Both installed | Providers include `Meara.Roosters`, `Blaklyte.CP.Rooster` | No WARN for either provider | Union mode should include both; single-provider mode cycles deterministically. |

## Adding a new compat entry

1) Add sources/providers via a Content Patcher pack targeting:
   - `Mods/<RoosterControlId>/compat/egg_sources`
   - `Mods/<RoosterControlId>/compat/rooster_sources`
2) Keep `SourceId` stable and unique.
3) Prefer `FarmAnimalRef` when you want “whatever `Data/FarmAnimals` currently says”.
4) Prefer `ItemId` when you want a specific item (be explicit about the dependency).


## B08 smoke-test checklist (manual; not yet run)

Use a disposable save, a supported Stardew/SMAPI installation and Content Patcher.
- [ ] Load a save without optional packs; inspect `ra compat status` and `ra compat validate`.
- [ ] Repeat with Meara, Blaklyte, 6480 Blue Egg, and both rooster providers together. Check exact provider and item IDs, day start, and expected breeding/egg-layer roles.
- [ ] Install a custom pack using `FarmAnimalRef` (each supported list) and a direct object ID; select its source through GMCM, save, exit and reload.
- [ ] Remove the selected mod or change its reference index to an invalid index; reload and confirm the first valid source is selected, or the selection is removed if none exists. Repeat reload and check no new repair is needed.
- [ ] With synthesis enabled, confirm a native fertilized object is preserved, a missing large object falls back to an existing normal egg, and another day/reload does not duplicate the synthesized item or mark the normal egg fertilized.
- [ ] With synthesis disabled, confirm no synthesized objects are added. Confirm invalid/missing provider IDs are repaired to remaining valid providers.
- [ ] Exercise `ra compat list`, `ra compat validate`, reset, and GMCM/StardewUI selections; inspect SMAPI logs for warnings and errors.

The portable regression project runs normalization, dependency gating, selection repair and mapping policy on Linux and Windows without game files. Actual content-patcher load order, game assets, and menu behavior still require this manual run.
