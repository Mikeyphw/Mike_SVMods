# B33 — Hosted mod candidates for runtime qualification

B32's exact-source two-host build, metadata, package and linked-test checks remain
mandatory. B33 extends the existing **B32 private game-linked qualification**
workflow rather than building an independent untested copy of the mods. A
candidate upload is permitted only after that host passes all 12 targets, all
six linked test projects, the pinned reference inventory recheck, and the B33
admission step. Only main and the explicitly named current qualification feature branch are
trusted push/dispatch refs; B34-HF03 replaces the previous B34-HF01 feature ref.
No fork/PR-triggered secret-bearing job, workflow cache or release publication is
introduced.

## Download and install

After **both** matrix jobs are successful, visit the run's Artifacts section.
Choose one `b33-mods-linux-x64-<run-id>-<attempt>` or
`b33-mods-windows-x64-<run-id>-<attempt>` artifact. The host label indicates the
build/test host rather than a certified runtime compatibility claim. Retention
is 14 days. Download the complete artifact from the intended exact source run
(e.g. the merged main run), not from a failed or stale attempt.

Each artifact contains 12 standalone ZIPs (one per mod and configuration),
`build-receipt.json` and `SHA256SUMS`. No loose binaries, raw build output,
logs, TRX, reference checkout or private key are uploaded. Each ZIP has one
top-level mod directory, its own manifest and entry assembly, and only the
source-matched content appropriate to the configuration. Use Release for
ordinary gameplay testing, Dev for editable data and developer controls,
and Debug only for diagnostic builds. Do not mix configurations or runs.

1. Extract the Actions artifact to an empty folder; keep the 12 inner ZIPs
   intact until checksum verification and any runtime evidence recording are done.
2. In that folder verify the complete inventory with `sha256sum -c SHA256SUMS`.
   The source commit, tree, host, run/attempt and package SHA-256 values are in
   `build-receipt.json`. This checksum inventory provides integrity, not an
   independent signature.
3. Unzip only the desired configuration's packages into a disposable game's Mods
   folder, replacing earlier versions cleanly (back up existing configs/saves).
   Install NestCore and the other required manifest dependencies separately.
   These archives do not install SMAPI, Content Patcher, third-party content
   packs, optional integrations or game files.
4. Use the exact source checkout corresponding to the artifact's commit for
   B32's combined QA checker:
   `python3 scripts/ui_smoke_matrix.py plan /PRIVATE/b34-smoke.json --combined`.
   Record package hashes from the downloaded receipt and complete the actual
   gameplay observations. Verify with
   `python3 scripts/ui_smoke_matrix.py verify /PRIVATE/b34-smoke.json --combined --build-receipt /PRIVATE/download/build-receipt.json`.
   Keep the full artifact alongside the receipt; the existing checker validates
   all 12 archives, even though the matrix executes Release and Dev.

## Admission and limitations

- The staging command checks exact head/tree, run, attempt, platform, PASS
  receipt, reference pin and verified checksum inventory, and re-parses every
  passing linked TRX through the unchanged B32 gate.
- It copies the already-built ZIPs into a fresh temporary area, verifies SHA-256
  against both private and sanitized receipts, checks the complete source-derived
  ZIP allowlist, individual member hashes, entry assembly metadata, embedded
  resources and configuration-specific Dev symbols. Duplicate/case-colliding
  members, symlink members, extra DLLs, and renamed private reference bytes are
  refused. The publication directory appears only once the full 12-package
  roster passes. The output contains only the admitted ZIPs and two small
  provenance files.
- The sanitized receipt preserves the existing B32 runtime-checker fields
  (head, tree, status, builds/archive/SHA-256), plus host, reference, version,
  required dependency and test information. The workflow still deletes all
  private output and the publication staging directory after artifact upload.
- B33 produces **test candidates**, not a production release. The artifact
  does not certify live-game startup, gameplay, device compatibility, visual
  appearance, save migration or the 112-row B32 runtime acceptance matrix.
  `game_runtime=NOT_RUN` and `release_qualified=false` remain explicit.

## Verification

The Python suite exercises synthetic archive/evidence fixtures for successful
whole-roster admission and rejects a failed or stale receipt, missing/tampered
ZIP, unexpected DLL, duplicate members, renamed reference bytes, symlink
members and overlapping paths. It does not substitute those fixtures for actual
compiled binaries. Hosted qualification and artifact inspection remain required.
