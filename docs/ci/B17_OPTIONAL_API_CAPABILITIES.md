# B17 — Capability-aware optional APIs

Baseline PR #9: `360ef9d3c011b49801e5893a233b05e4065af5e2`.
B16: CI, B07 coverage, DN03-FINAL, DN03-R5 and DN03-R7 passed; M02 in progress at checkpoint.

## Dependency versions and provenance

Prefer the latest released GMCM compatible with the installed game/SMAPI, and **GMCM Options 2.1.0** for custom swatch support. No minimum version is imposed by manifests and no dependency is made required. User permits a version increase when necessary; retaining the verified older API costs little and preserves existing installations. No optional dependency binaries were supplied, so the actual installed versions and runtime binding behavior remain to be verified.

| API | Checked source |
|---|---|
| GMCM | `c1f7c3f8d8ce6e4d79425ab97ac011008883553d`: core and gamepad complex option; obsolete interface retains released complex overload with all lifecycle callbacks. Development source is a signature reference, not an installation pin. |
| GMCM Options 1.6.0 / 2.0.0 | `e249b899b9843be86085d75d3ede6e4ad8880bc0` / `70ebd790c22def88219a75f42d35eeba285b6758`: same API blob `c8d8242c2ec3480705a39b67ef7c356ded6d5e6e`; color has no drawSample parameter, image/separator/paragraph signatures match. |
| GMCM Options 2.1.0 | `4c9f3aabf666fa42b9eabaa8ce9efef0013c907b`: color accepts drawSample; full mirror unchanged, including licensing notice. |
| StardewUI 0.6.1 | `fc756e52ffb09f52e3ddd652d78952632e5a6109`: IViewEngine source blob `9eb3ef14d0f54455420ba5d8deb25f49362e59da` identical to audited `7357664646a4d93bad533d92f66c859d2b94c2ac`. |

## Implementation

- GMCM registration and ordinary options bind through stable core only. Full raw mirror and obsolete helpers remain optional compatibility surfaces. Independently bind gamepad-aware complex option, released complex option, current page, top/child menu navigation, subheader, field changed and title scope. Proxy failures/null are nonfatal to sibling capabilities and logged once per mod/provider/capability. Optional subheader falls back to section title; missing title scope cannot expose a requested title-only field in-game.
- Both custom and action controls prefer modern complex registration when the proxy exists, otherwise use released lifecycle-rich overload. Do not call a second registration after a throwing provider (a partial append is possible); B16 owns rollback. Absent complex capability gives a noninteractive label, absent current-page access refuses action activation, and editor keybinds remain the alternative. Current-menu query failures fence the read capability, and failed/missing child navigation never implicitly opens a top-level menu. Prior B14 handoff policy remains in force.
- GMCM Options discovers independent legacy/modern color, array/index images, simplified choice images, separators and styled paragraphs; older color API receives original delegates/identity without unsupported custom drawing, 2.1.0 receives custom draw delegate. Existing local swatch renderer stays available, no reliance on reflection of GMCM internal fields. RoosterControl uses actual image-choice presence for its existing text-selection fallback, not broad extension presence. B19 supplies missing color and generic image edit fallbacks.
- StardewUI stable asset creation and directory-registration core binds apart from the complete engine, markup, custom-data registration, asset/model preload, Dev hot reload. Absent optional preload/hot reload is a no-op (normal lazy loading); explicit unsupported markup/custom-data request fails clear before append or view creation. Source reference pinned to released v0.6.1. Full `Engine` can be null while core is usable; use integration methods and exposed Supports flags instead.

## Evidence

Eight new portable xUnit cases compile actual GMCM and Options API declarations, capability binding classes and StardewUI interface declarations against minimal type doubles; DispatchProxy tests exercise no GMCM, GMCM only, partial/full proxy binding failure, modern-vs-released complex, no retry after mutating failure, current context failure, child no substitution, old/new Options, StardewUI core without preload, log-once. These are not real SMAPI/Pintail or installed provider tests. LMH minimum 112 → 120, B07 aggregate 171 → 179. Three source contracts plus local suite 271/271, R1, R2, manifests and policy checks pass. No local .NET SDK, hosted compile/tests pending.

Live acceptance: run the optional dependency matrix, record actual installed versions and successful binding for the source-verified contracts, exercise GMCM save/reset/actions and GMCM Options color/image on 2.1.0 and a compatible older version, StardewUI lazy/preload and absent dependency. A release version that lacks an optional capability remains on fallback; never claim modern GMCM support by version number alone.

Next B19 — optional GMCM Options fallback controls.
