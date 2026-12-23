# Compat templates & content pack examples

This doc provides **ready-to-copy templates** for RoosterControl’s CP‑patchable compat catalogs, plus a **illustrative Content Patcher pack** you can use as a starting point.

RoosterControl exposes two JSON assets which **Content Patcher can `Load`**:

- Egg sources: `Mods/<RoosterControlId>/compat/egg_sources`
- Rooster providers: `Mods/<RoosterControlId>/compat/rooster_sources`

For this repo build, `<RoosterControlId>` is:

- `Mikew.roostersaddon.smapi`

## Quick start (recommended)

1) Copy the example content pack under:

- `examples/contentpacks/RoosterControl.ExampleCompatSources/`

2) Edit the JSON under `assets/` to add your sources/providers.

3) Run in-game:

- `ra_compat validate`
- `ra_compat status`

## Schema notes

These assets deserialize into:

- `Application/Compat/CompatCatalogModels.cs`

### EggSourcesCatalog

```json
{
  "SchemaVersion": 2,
  "Sources": [
    {
      "SourceId": "string",
      "DisplayName": "string",
      "EggKind": "BrownEgg | LargeBrownEgg | ... | RoosterEgg",
      "ModId": "Optional mod dependency ID",
      "FarmAnimalRef": {
        "FarmAnimalKey": "Data/FarmAnimals key",
        "List": "EggItemIds | ProduceItemIds | DeluxeProduceItemIds",
        "Index": 0
      }
    }
  ]
}
```

Rules:
- Exactly **one** of `ItemId` **or** `FarmAnimalRef` should be set.
- Use a stable `SourceId` per egg kind. Matching is case-insensitive; built-in defaults win duplicate IDs, then flat sources, then grouped sources.
- `EggKind` is the logical role (what the UI selects), not necessarily the vanilla item. Fertilized roles are not selectable.

### RoosterSourcesCatalog

```json
{
  "SchemaVersion": 2,
  "Sources": [
    {
      "SourceId": "string",
      "DisplayName": "string",
      "ModId": "Optional mod dependency ID",
      "FarmAnimalKeys": [
        {
          "Key": "Data/FarmAnimals key",
          "BreedingRole": "Male | Female | Both | None",
          "EggLayerRole": "InheritFromFarmAnimalData | LaysEggs | NoEggs"
        }
      ]
    }
  ]
}
```

Rules:
- `FarmAnimalKeys[].Key` should exist in `Data/FarmAnimals` after all packs load.
- Missing keys are reported by `ra_compat validate`.

## Content Patcher example

The included example pack uses `Load` for both catalogs:

- `Action: Load`
- `Target: Mods/Mikew.roostersaddon.smapi/compat/egg_sources`
- `Target: Mods/Mikew.roostersaddon.smapi/compat/rooster_sources`

This replaces the full catalog content for that asset. Start from RoosterControl’s reference copies:

- `data/compat/egg_sources.json`
- `data/compat/rooster_sources.json`

## Reference patterns and gating

- For an exact object, specify `"ItemId": "Example.BlueEggs_BlueEgg"` and optionally `"ModId": "Example.BlueEggs"`. The object ID must match `Data/Objects`. Use your pack's real ID, not this placeholder.
- To follow a farm animal's current produce, use `"FarmAnimalRef": { "FarmAnimalKey": "Example Hen", "List": "EggItemIds", "Index": 0 }`. The key is exact and index zero-based; supported lists are `EggItemIds`, `ProduceItemIds`, and `DeluxeProduceItemIds`.
- Catalog keys are **not regex or prefix expressions**. If generating mappings from a prefix or pattern, expand it into specific keys in your pack. Do not write `Example.*` as a key.
- `ModId` gates the entry on SMAPI's installed/loaded-mod registry. For Content Patcher-specific conditional routing, generate or edit the catalog under the appropriate CP token conditions. A blank dependency is unconditional.
- Use grouped `Eggs` (as in `data/compat/egg_sources.json`) or the flat `Sources` form; both are supported. Invalid references, null entries and empty providers are ignored; valid sources remain available.
- The example uses `Load`, which replaces the asset, **not** the built-in defaults; multiple content packs should prefer additive edits where possible to avoid replacing each other's contributions.

See [compat matrix and smoke tests](COMPAT_MATRIX.md), [egg template](templates/compat/egg_sources.example.json), and [provider template](templates/compat/rooster_sources.example.json). The example placeholder dependencies must be replaced with real installed mod IDs for the sources to appear.
