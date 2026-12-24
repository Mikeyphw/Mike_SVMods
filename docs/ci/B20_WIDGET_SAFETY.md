# B20 — Widget safety and dynamic paragraphs

Predecessor PR #9: `6ed24e514e024c71ba1bf7dd61b4b756614990db`.
B19 CI, DN03-FINAL, B07, DN03-R5 and DN03-R7 succeeded; M02 pending at B20 implementation.

## Behavior

- The pinned GMCM Options 2.1 implementation (upstream `4c9f3aab`) derives unsigned bounds, dimensions and draw-time entries from the simplified array callback and clamps its index. NestCore instead registers the indexed API with a validated session snapshot. Bounds and dimensions are cached; invalid regions, disposed or missing borrowed textures never draw. Labels identify unavailable previews. Empty and unknown selections have a safe keep-current lane. Saving unchanged or clamped values does not persist them; changed IDs are checked against the live catalog and concurrent value changes before setting. No image texture is owned or disposed by this adapter.
- Stable semantic IDs survive reorders. The backwards-compatible positional tuple API refuses detectable changes in count, texture reference or region; it cannot distinguish reordered identical tuples. Use the semantic API for mutable catalogs. Native text controls are used when the indexed capability or all real previews are absent. A menu rebuild/reopen may be necessary if available choices or preview capability change. Array-choice labels are intentionally retained even if callers request hidden labels, so missing previews remain identifiable.
- RoosterControl egg sources carry semantic IDs with optional real source textures; no artificial one-pixel previews. Rooster provider selection remains the B21 stable native selector until real provider previews (B31). Staged provider selection and validation/persistence are preserved.
- Typed color flags and arrow/label positions coexist with raw compatibility overloads. Invalid positions and color bits are normalized. Separator width is finite and bounded; height/padding are bounded, and callers can set alignment and colors. The legacy separator field ID is decorative only and not persisted.
- Independently bind the Options 2.1 swatch factory; on absence or factory failure use the local checkerboard and premultiplied foreground, without changing SpriteBatch state. Custom background/foreground delegates are supported and guarded; delegates themselves must not change batch state. Real alpha compositing and blend/scale appearance still require game verification.
- Dynamic styled fragments accept only bold and validated color markup; unsupported elements unwrap, malformed input remains literal, DTD processing is prohibited, and input/depth/wrapping are bounded. Options 2.1 styled text has its upstream single-line limitation. With modern GMCM capability (audited upstream `c1f7c3f8` complex-widget height and half-column layout), use a native plain dynamic paragraph with font/text/width-sensitive wrap and height. Older capability sets use plain static paragraphs plus a localized reopen hint. No private change-notification reflection is required for writes or editor actions. No new dependency or dependency version increase.

## Verification

17 added portable test cases (16 image/geometry/color/markup cases and independent swatch binding); LMH test minimum 133 → 150, coverage aggregate 192 → 209. Three new source-contract tests. Local source suite 277/277. Hosted portable compile/test and game-reference compilation pending; no .NET SDK installed locally. Portable tests cannot certify the actual GMCM/Options renderer.

Live acceptance: empty/reordered/removed/unknown choices, corrupt crops, lost textures, changed catalog/reopen, stale and concurrent selection writes, B21 All/single/keep selection, opacity and custom swatch callbacks, localized plain/styled status on supported and legacy GMCM, UI scaling and font/language change, save/cancel/reset/reopen, presence/absence of optional add-ons. No release qualification claimed.

Next: B25 — shared crop/source/tint pipeline and preview/gameplay parity.
