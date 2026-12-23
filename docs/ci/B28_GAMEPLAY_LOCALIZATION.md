# B28 — Gameplay and content-pack localization

Source implementation, pending hosted and real-game qualification.

- Birth messages now use complete translated sentences with a game-resolved animal name; disabled birth edits preserve the native data. Mysterious EggsInWild mode is retained.
- Clone and fertilized egg names use a shared guarded Stardew TokenParser adapter. Missing or unsupported names fall back to localized generic labels, never a dictionary exception or a raw identifier. IDs, mappings, prices and recipe keys are unchanged.
- Player-facing translation requests explicitly select the complete-text policy: incomplete named or positional placeholders fall back to the caller's safe template. The remaining B27 retired lookup callers in EggsInWild were migrated directly.
- Content pack string evaluation resolves SMAPI i18n tags, including mixed literal text and multiple tags, with HasValue and original field fallback. Native game tokens remain valid; arbitrary Content Patcher tokens are not executed or exposed from unsupported overrides. The built-in vanilla integration ships all 40 PT-BR translations.
- EggsInWild object, note, mail, quest, special order, shop, recipe and HUD text uses live localized labels. Corrected missing seed/fruit objectives and misleading jelly/dinosaur objective text. Locale invalidation includes recipe, big craftable and special order data.
- EggsInWild PT-BR has complete key parity, with 71 gameplay entries differing from English; as in the other mods, remaining untranslated configuration and editor text is explicitly deferred to B29/B30. Key parity is not language-completion evidence.

## Acceptance

Seven new portable cases exercise game-independent name and pack policy and the real helper's strict player-text mode. The LMH portable execution floor increases to 188. Five Python source contracts verify active gameplay keys and dynamic families, named-token parity, actual default/PT-BR text templates, pack coverage, old API removal and stable identity fields.

Pending: hosted source-linked C# execution and actual game compilation, title/in-save locale changes with third-party packs and optional integrations, real TokenParser behavior, game data loading and save compatibility. No release qualification claim.
