# B29 — StardewUI editor localization

## Implementation

- All ten shipped view files (three hubs and seven retained legacy views) use StardewUI translation bindings for literal visible labels. Named-token C# messages resolve through each consuming mod's live B27 translation helper.
- All referenced new editor keys have nonempty default and pt-BR entries with identical named-token sets. PT-BR translations cover the markup labels, common actions, choices and many dynamic summaries/errors; remaining English-equivalent entries are deliberately tracked for B30.
- Display formatters separate enum/filter/item/pack/animal selection identity from visible labels. Provider IDs, config enum names, item IDs and source category values are not translated when stored.
- The decimal editor parser accepts either dot or comma, rejects mixed separators, invalid numbers and non-finite values. Validation and numeric writeback use the same parser; configs still store numeric values.
- Open hubs notify computed display bindings on locale changes using menu-owned screen-bound subscriptions (LMH extends its existing preview owner). Dirty numeric text and draft instances are preserved. Cached status, provider/list metadata and prior preview messages may update on their next normal refresh rather than immediately; the in-game binding refresh behavior still requires qualification.

## Evidence

Five source contracts check every shipped view, runtime key/fallback and token parity, dropdown value/display separation, locale notification ownership, and consistent numeric parsing. All 294 Python source tests passed locally. Two new production-linked portable C# cases cover actual live locale/number-token rendering and decimal parsing; the LMH execution floor is 190.

The workspace has no .NET SDK. Hosted portable C# and game-dependent compilation, live StardewUI rendering, locale switches with dirty drafts and visual layout checks remain unverified. Do not claim game or release qualification. B30 extends the Brazilian Portuguese catalog and audits remaining display coverage.
