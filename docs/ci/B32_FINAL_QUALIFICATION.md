# B32 — Combined final qualification and packaging

Final source overlay implemented. **Not release-qualified.** Game-dependent compile and runtime are blocked in the implementation environment.

## Build and archive changes

- Make SDK default None item copy metadata explicit for all four mod manifests, i18n, view/sprite assets and Dev data. Do not duplicate implicit items. Non-Dev EIW/RC JSON and LMH integration data remain embedded; change generated text directory separator to be cross-platform.
- Keep the StardewUI upstream API signatures; source-sync extension, optional hot-reload discovery and public activation wrappers are Dev-only. Regular Release diagnostic/logging controls are intentionally preserved.
- Private candidate ZIPs consume real compiled output rather than repacking source or raw project output. Exact manifest/locales/views/sprite/data hashes are checked, with case-sensitive names; only each mod's entry DLL and allowlisted content ship. Never include raw copy-local game, MonoGame, SMAPI, Harmony or separate NestCore binaries in another mod ZIP.
- The metadata tool reads managed PE bytes without loading game DLLs. Check entry assembly identity, known Dev-only symbols, generated JSON initializer string bytes and actual embedded resource bytes. Non-Dev LMH ships 24 exact adult/baby/shop PNG resources plus 5 JSON payloads, including the pack translations. Dev ships the editable files. The checks cannot prove actual graphics rendering, all behavior of a compiled binary, or installability.
- The portable metadata fixture inspects a genuine compiled test assembly's generated-text pattern and embedded PNG inventory. It does not prove the game DLLs compile.

## Exact-head hosted receipts

After final head workflows complete successfully, on an authenticated desktop with GitHub CLI:

    python3 scripts/collect_final_hosted.py /PRIVATE/b32-hosted

This read-only collector requires the six PR workflows at the exact checked-out head, the latest successful run/attempt per workflow, all required current-attempt artifacts, and checks provider artifact digests when present. It captures the downloaded ZIPs and independently reparses B22 named TRX, correlates lock/manifest and B07 raw TRX/coverage hashes and checks the M02 12-node/58-test aggregate. The checkout tree must equal the current head tree even if GitHub used a synthetic PR merge commit. Legacy R7 unversioned raw artifacts are not treated as current-attempt receipts; its same-attempt aggregate and host receipts are retained. Other native gates retain their existing reviewers. Use a new collection directory for each attempt. Archive evidence privately; no upload, release or merge is performed.

## Private compile and package gate

    python3 scripts/qualify_game_build.py inventory
    python3 scripts/qualify_game_build.py preflight --game-path "/PRIVATE/Stardew Valley"
    python3 scripts/qualify_game_build.py build --game-path "/PRIVATE/Stardew Valley" --output /PRIVATE/b32-build

Use an actual compatible game/SMAPI installation with game, MonoGame, xTile and SMAPI internal assemblies in the correct layout, SDK 10 per global.json, net6 runtime, and NuGet access for the existing game-linked project graph. The runner refuses dirty tracked source, missing reference assemblies, missing SDK/runtime, or an output path inside source/game. It builds in an isolated worktree at exact HEAD, disables deployment and automatic ModBuildConfig ZIP generation, compiles the four projects in each of Debug, Release and Dev, validates the actual outputs and writes private per-mod/config candidate ZIPs and logs. The runner never deploys or launches a game. It separately executes available non-portable test projects in Release, requiring real passing TRX. Game-linked projects without committed locks use their declared packages; existing portable committed locks and hosted graph are unchanged. A failed build/metadata check/test retains a partial, non-passing receipt. Do not publish partial ZIPs. Compile and package checks are not game acceptance.

## Combined game acceptance

    python3 scripts/ui_smoke_matrix.py plan /PRIVATE/b32-smoke.json --combined
    python3 scripts/ui_smoke_matrix.py verify /PRIVATE/b32-smoke.json --combined --build-receipt /PRIVATE/b32-build/build-receipt.json

112 rows = the original ten B22 optional profiles plus NestCore-only and each gameplay mod individually (with its required dependencies), across Dev/Release, default/PT-BR and mouse/controller. The combined rows require actual installed candidate package SHA-256 per mod, source-matched build receipt, observations and hashed evidence. Record required dependency versions alongside optional versions in the startup observations. Follow the detailed [QA checklist](../BUILD_AND_QA.md) for each applicable observation, including eight male animals, pixel/tint parity, save migration and preserved IDs, placed incubator refresh, manual logs, language/layout and preview allocation. Use disposable saves and review evidence; hashed files do not certify the tester's claims. Keep unsupported or blocked rows explicit. The command cannot drive or inspect live gameplay automatically.

## Local implementation evidence

- Source-contract suite: 323 passing tests; R1 all gates passed and R2 eight source placement checks passed. All manifest, NuGet lock/policy, Devtool target and DN03 source checks passed. No local .NET compiler is present.
- Static asset check: 69 PNG images, 33 registrations, 15 static crop/sheet checks. All 12 source configuration inventories generated without errors; no game-linked DLL or real archive has been produced.
- B22 predecessor: CI, B07 coverage, DN03-FINAL, DN03-R5, DN03-R7 successful; M02 still running at observation. Re-run exact final head evidence before promotion.
- Provided Sv.zip and Smapi.zip contain reference assemblies, not a complete game installation. MonoGame.Framework.7z contains supplied framework variants; compatibility with the actual game remains unverified. No reference archives or game files are committed or distributed.
- Current blockers: .NET SDK executable absent; complete compatible installation and runtime not available in this environment. Build, full linked test execution, actual packaging, and all 112 manual rows remain NOT_RUN.

**Exit criterion:** all exact-head hosted evidence, private build/package gate and combined game matrix pass, then operator review of logs and artifacts. No automatic release or merge. A user-approved deferral must be explicit; no pending gate is counted as passing.

## Hosted private reference qualification (B32-HF01)

The dedicated `B32 private game-linked qualification` workflow runs on trusted
pushes to main or the current B32 feature branch and trusted manual dispatches.
It does not run on pull requests, fork builds, or pull_request_target. The
consumer must have `STARDEW_REFERENCES_REPO`, `STARDEW_REFERENCES_COMMIT` and the
read-only `STARDEW_REFERENCES_SSH_KEY` configured by the private bootstrap.

The pinned reference commit is `36596b49b5b930882cb6c020358a4e151d238ad1`
(tree `827d90e8d17d424cea824a209c3af07f64ba48fa`). Both pinned platform
directories are checked against Git identity, exact 95-file inventory and
SHA256SUMS, then passed to the existing B32 compile/package/linked-test gate.
The source and reference checkouts are siblings; credentials are not persisted.
The hosted runner uses SDK 10 and net6 runtime. A missing DLL, compilation error,
package error or linked-test failure fails the corresponding host job.

At B32 only the synthesized `b32-hosted-receipt.json` was uploaded. This contains
source/reference identity, package/test digests and bounded diagnostic summaries.
No reference files, private candidate ZIPs, raw logs, raw test results or cache
are uploaded. The runner removes the private output and reference checkout.
A successful hosted result is compile-and-linked-test evidence, not a live-game
or release qualification. At B32, candidate ZIPs for manual acceptance had to be built privately.
B33 now adds the separately admitted hosted mod-only artifacts; see
[B33 hosted distribution](B33_HOSTED_DISTRIBUTION.md).

## B32-HF02: hosted run 51505474639

Both hosts verified the private reference pin and SDK/runtime. Linux compiled
and packaged NestCore, EggsInWild and LetMeHatch in Debug before CS1061 in
RoosterControl: its active asset editor referenced a formatter in an excluded
legacy partial. Move that existing localized formatter to the active partial.

Windows compiled LetMeHatch but did not record its candidate. HF01 did not
retain package-validation reasons, so the exact Windows refusal is unknown.
The auditor now follows the runtime's slash-normalized integration resource
identity on both hosts, while rejecting canonical collisions and requiring the
same full inventory and hashes. A portable assembly test checks all 24 paths,
not merely a resource count.

The qualification loop now records each target's failure phase and safe
structured reason, and continues the remaining build and linked-test targets.
Any failure still prevents overall qualification. The hosted JSON can identify
metadata/package refusals without publishing raw logs, assemblies or packages.
