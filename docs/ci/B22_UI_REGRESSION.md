# B22 — Integrated UI regression and smoke evidence

Source implementation complete; hosted and actual game acceptance pending.

## Portable checks

- The explicit [regression manifest](b22-regression.json) names 94 facts (80 LMH/NestCore, 14 RC), including four new cross-policy cases. It covers B13 action gestures, B14/B15 menu and HUD admission/cleanup, B16 transactional registration, B17 independent optional capabilities, B18 session cancellation and dispatch, B19/B20 fallback and visual widget state, B21 provider selection, B29 localization and B31 provider preview policy, and B34-HF01 GMCM signature gating. Existing theory cases continue to execute under the full suite floors.
- The same locked net6 tests execute on Ubuntu 24.04 and Windows 2022 under the isolated SDK 10.0.100 policy. Each B06 LMH/RC artifact now includes a named regression receipt bound to the actual checked-out commit/tree, PR head, run/attempt, SDK/runtime, manifest, lock and TRX digest. A missing, substituted, duplicate or non-passing named fact fails admission; test counts alone are insufficient.
- Minimum execution counts: LMH 210, RC Compat 31, EIW 6. B07 additionally requires measured hits in eight linked UI production policy files, retaining original coverage anchors. M02's 12-node graph, independent native receipts and locks remain unchanged.
- Local source tests integrate stable launcher IDs (including intentional repeated logical IDs on separate pages), page-scoped field IDs, balanced StarML elements/attributes and default/PT-BR translations with existing Dev-only EIW debug page, optional API, rebuild/dedup, localization and ownership contracts. These are source admissions, not an actual StarML engine parse or render.
- Portable fake menus and proxy APIs test policy and lifecycle only. Fake texture draws are not graphics-device or actual rendering evidence.

## Real game smoke

From the exact clean source checkout, after obtaining the compatible game/SMAPI/MonoGame references and SDK and passing the full Dev/Release compiler gate, create the operator matrix outside the repository:

```sh
python3 scripts/ui_smoke_matrix.py plan /PRIVATE/ui-smoke.json
python3 scripts/ui_smoke_matrix.py verify /PRIVATE/ui-smoke.json
```

The generator creates 80 NOT_RUN rows: ten optional integration profiles × Dev/Release × default/PT-BR × mouse/controller. Older Options profiles must use a supported compatible legacy API (1.6/2.0); current profiles should use compatible 2.1.0 or newer. The content-patcher profile includes a custom pack; split-screen rows exercise both host and client. Required-only and other absence profiles deliberately omit the unavailable optional APIs, rather than requiring impossible editor operations.

For each executed row record exact game/SMAPI/SDK/host and installed optional versions, individual check verdicts and observed behavior, and one or more real log/screenshot/video files with SHA-256 relative to the matrix directory. Record both supported UI scale extremes and the actual optional capability selection in the observations. Use disposable saves and capture title/saving/closing/reopening transitions. For blocked rows provide the reason; do not mark an unsupported combination PASS. See [BUILD_AND_QA](../BUILD_AND_QA.md) for the detailed checklist and compile prerequisites. Manual evidence audit validates completeness and file identity, not whether the observations are truthful; operator review remains necessary.

All rows must pass before the matrix verifier returns PASS. It does not run the game; a generated template, synthetic verifier fixture, hosted portable receipt, or reference archive alone is not game qualification. UI layout/controller focus, graphics lifetime and actual cross-mod behavior remain outstanding.

## Next

B32 combined qualification, packaging, localization and texture acceptance. Do not promote B22 or B32 to release-qualified while the real game build/smoke matrix remains unexecuted.
