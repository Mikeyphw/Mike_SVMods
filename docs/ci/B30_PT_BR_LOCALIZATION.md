# B30 — Brazilian Portuguese catalog completion

## Coverage

Reviewed all five shipped default/pt-BR catalog pairs, including NestCore and the LetMeHatch vanilla-game integration pack. Translated or corrected 1,500 existing Brazilian Portuguese entries (164 LetMeHatch, 817 RoosterControl, 519 EggsInWild). Added 28 default/PT-BR keys for active rooster produce choices, compatibility egg kinds and validation messages.

| Catalog | Keys per locale | Reviewed identical strings |
|---|---:|---:|
| NestCore | 43 | 0 |
| LetMeHatch | 340 | 11 |
| LetMeHatch vanilla-game integration pack | 40 | 0 |
| RoosterControl | 1,050 | 8 |
| EggsInWild | 712 | 14 |
| Total | 2,185 | 33 |

Identical values are explicitly reviewed cognates, technical labels, names, or format-only templates. No missing, extra, blank, case-duplicate, or unreviewed English-equivalent entries remain in these catalog pairs. Both named and legacy positional placeholder multisets are preserved, including repeated placeholders.

## Caller migration

- RoosterControl produce option labels in GMCM, the consolidated StardewUI editor and the retained white-rooster view resolve by the stable choice key. Config writeback still receives the original choice value.
- Compatibility egg names and validation messages resolve their own catalog keys; provider IDs, item IDs, and egg enum values remain unchanged. Rooster produce rows and compatibility group/egg names notify their display properties on locale changes while preserving the draft.
- Console command documentation translates prose only. Command names, flags, literal examples, syntax and machine-readable progression output remain intact.
- No change to config schemas, gameplay mechanics, content-pack identities, or optional integration registration.

## Evidence and limits

All 300 Python source tests passed locally, including six B30 contracts verifying complete catalog rosters, tokens, reviewed equal values, command syntax, dynamic choice/egg-kind keys and display-only formatters. Hosted C# execution, game-dependent compilation, native game item-name terminology, and actual pt-BR layout/locale-switch behavior remain to be qualified. The workspace has no .NET SDK. Third-party text and previously rendered status messages may still follow the provider or update on their next normal refresh. This overlay completes the owned catalogs; it does not qualify every in-game string or layout.
