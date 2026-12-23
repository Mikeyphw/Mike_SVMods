# B12 — Baseline reconciliation and qualification ledger

## Baseline checked 2026-12-23

[PR #9](https://github.com/Mikeyphw/Mike_SVMods/pull/9) remains open. The full
checkout matched the PR head `4e01cae21f3faccf1feb50f9539d3a4f19bfe0c7`
(tree `1a7cfe5675c62f3ea1bb9cebca33f3bdaff87444`). The branch is
`feature/b01-m02-hosted-native-dag-20261222`. History matches the [roadmap](../ROADMAP.md):
B01–B11 plus EIW Dev recovery are present; no merge/release is authorized.

This change is documentation-only. Source implementation, source admission,
portable tests/coverage, actual game compile and interactive acceptance are
distinct gates. Existing historical checkmarks are not claims about this head.

## Local verification (Linux x86_64, Python 3.12.16)

Executed from the clean baseline checkout; no tests, workflow definitions, SDK
policy, locks or production code changed.

| Command | Result |
|---|---|
| `python3 scripts/validate_mod_manifests.py` | Passed |
| `python3 -m unittest discover -s scripts/tests -p 'test_*.py'` | 249 passed |
| `python3 scripts/devtool_target_ownership.py --json` | Passed |
| `python3 scripts/devtool_target_jobs.py --json` | Passed |
| `python3 scripts/check_hosted_dotnet_policy.py` | Passed |
| `python3 scripts/check_nuget_candidate_policy.py` | Passed |
| `python3 scripts/check_committed_nuget_locks.py` | Passed |
| `python3 scripts/check_r06_source_contract.py` | Passed |
| `python3 scripts/check_r06b_source_contract.py` | Passed |
| `python3 scripts/devtool_actions_contract.py` | Passed |
| `python3 scripts/dn03_final_source_contract.py` | Passed |
| `python3 scripts/dn03_r5_source_contract.py "$PWD"` | Passed |
| `bash scripts/verify_r2.sh` | 8/8 source placement passed; no build requested |
| `bash scripts/verify_r1.sh` | **Failed** (exit 1): R1D EggsInWild .Action() count (expected 5, got 3) |

The legacy R1 runner reaches its fixed-count check after the R1B/C and earlier
R1D checks pass. The current EIW orchestrator has three action declarations;
the old independent WildAnimals pages were retired before B10. The restored
Dev pages also change the historical page inventory. Do not add dummy controls,
remove restored pages or change numerical expectations merely to make the old
gate pass. The remaining R1D/R1E checks were not reached by this invocation;
B13/B22 should establish current semantic action/page assertions and reconcile
the old runner with explicit reviewed expectations. Preserve the existing
normalization/ID constraints and B11 static locale checks.

## Hosted baseline evidence

GitHub Actions reports all six pull-request-triggered runs completed successfully
for the inspected head. These are baseline run results, not new B12-head results.

| Workflow | Run |
|---|---|
| DN03-R5 source-only admission | [51224256984](https://github.com/Mikeyphw/Mike_SVMods/actions/runs/51224256984) |
| DN03-FINAL portable matrix | [51224256983](https://github.com/Mikeyphw/Mike_SVMods/actions/runs/51224256983) |
| CI | [51224256972](https://github.com/Mikeyphw/Mike_SVMods/actions/runs/51224256972) |
| B07 portable code coverage | [51224256958](https://github.com/Mikeyphw/Mike_SVMods/actions/runs/51224256958) |
| DN03-R7 native CI | [51224256945](https://github.com/Mikeyphw/Mike_SVMods/actions/runs/51224256945) |
| M02 hosted native DAG | [51224256953](https://github.com/Mikeyphw/Mike_SVMods/actions/runs/51224256953) |

The reviewed B07 gate requires at least 99 executions on each of Ubuntu and
Windows (21 RC Pure, 8 EIW AnimalNotes, 50 LMH Portable, 17 RC Compat, 3 EIW
Portable). M02 requires all 12 nodes and 58 executions in four TRX reports.
These are enforced workflow minima, not independently re-parsed counts for B12.
Portable execution and coverage passed at the prior head; rerun existing CI
against each new head, without changing these requirements.

## Full compile and runtime: blocked/not run

- `dotnet --info` exits 127 (command not found). Repository root SDK policy
  selects 10.0.100 with latestFeature roll-forward; portable execution also
  requires net6 runtime. No SDK installation/build was performed on this host.
- Private SMAPI and Stardew Valley reference archives have matching expected
  SHA-256 hashes. A new MonoGame archive contains separate Android, DesktopGL,
  Native, WindowsDX and iOS assemblies. Inventory was inspected, but assembly
  versions, platform/API compatibility, dependencies and complete build
  reference layout have not been validated. Choose the variant matching the
  game runtime; do not treat all variants as interchangeable. No binary is
  added to this repository or CI.
- Debug/Release/Dev builds for all four mods and game-linked tests/consumer
  example: **blocked** pending SDK, restore and compatible game references.
- Gameplay, actual rendered textures, optional-dependency combinations,
  five EIW Dev debug pages and Release absence, GMCM actions/navigation,
  resource lifetime, translations and packaged assets: **not run**. A runnable
  game installation and matching dependencies are required.

Follow the [build and QA matrix](../BUILD_AND_QA.md). Do not promote source or
portable evidence to full runtime acceptance.

## Next work

B12 documentation and baseline ledger delivered with the existing R1
discrepancy explicitly recorded. B13 is next: real non-persistent GMCM actions,
one activation per valid input and safe dispatch; retain existing fallback
pages, IDs, optional dependencies and Dev guards. B21 follows before B23.
All remaining batches stay open in the [ordered roadmap](../ROADMAP.md).

## Follow-up: R1 reconciliation in B13

The legacy R1 failure recorded above is historical. B13 replaced the obsolete
count assumptions with the named current EIW option, action-site, page and link
inventory, including guarded Dev pages; it also distinguishes rg errors from
no matches. The full R1 runner passed through R1E after the change. See
[B13 evidence](B13_GMCM_ACTIONS.md). The six workflows on B12 commit
`b35f948905c81995bb9b2f198c46c9a715638e22` subsequently completed successfully.
