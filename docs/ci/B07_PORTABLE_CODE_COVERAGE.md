# B07 — Portable code coverage qualification

B07 adds a separate non-release workflow for all four portable test projects on
Ubuntu 24.04 and Windows 2022. No existing CI job, lockfile, Devtool graph or
release qualification is changed.

The collector is **Microsoft.CodeCoverage 17.10.0**, already present with the
same resolved package version and content hash in the four committed NuGet
locks through Microsoft.NET.Test.Sdk. No new dependency or lock generation is
needed. Each job runs the four original test projects using the existing SDK
10 policy, net6 runtime, locked restore and no-restore test execution with
VSTest `Code Coverage;Format=Cobertura`. The expected minimum is 51 passing
tests on each host (102 across both).

The three source-linked test assemblies also contain production code, so the
runsettings includes those assemblies but excludes test and generated source
paths. The verifier independently uses each project's explicit linked
production compile inputs (and RoosterControl.Pure's linked inputs) as the
source inventory. It counts unique executable source lines per file from
Cobertura class-level line records, takes the maximum hit count for duplicate
lines, and excludes test/generated/external files regardless of report totals.
VSTest may retain two byte-identical copies of a coverage attachment; the
verifier treats those as one report and rejects conflicting digests.
It rejects missing, ambiguous, malformed or zero-production-hit reports,
requires a known production anchor in each suite, and verifies the native TRX
minimums. The JSON summary records line counts, percentages, file details,
unreported source files and raw TRX/coverage/lock SHA-256 hashes. Raw report
and receipt artifacts are uploaded separately per host/run/attempt.

There is deliberately no arbitrary percentage threshold yet: this phase
establishes a measured baseline. It does not count uninstrumented files as
covered, does not claim coverage of the entire mod or game-dependent tests,
and does not substitute coverage for the existing build and test gates.
Reported percentages use only instrumented production lines in that suite.
Do not sum percentages across hosts; they are independent executions of the
same suite. Branch coverage is not independently qualified by this verifier.

See the B07 workflow run for exact hosted results. The workflow succeeds only
when both hosts actually collect and validate all four suites.

B08 extends this existing workflow with the fifth suite, `RoosterControl.Compat.Portable.Tests` (minimum 17 executions per host), using the same locked collector and production-source evidence checks. The original four suites and their minimum counts are unchanged.

B09 raises the LetMeHatch portable suite minimum from 19 to 38 and collects coverage for the linked texture policy and invalidation tracker on both hosts.

B11 raises the LetMeHatch portable suite minimum to 50 and includes linked
NestCore production sources in its coverage inventory. Original suite anchors
and package locks remain unchanged.

B22 adds eight measured UI production anchors and named regressions; B32 raises LMH to 209
with a real compiled-assembly metadata inspection fixture. B34-HF01 raises LMH to 210
with the wrong-signature GMCM provider regression. Final floors: 21 Pure, 8
AnimalNotes, 210 LMH, 31 RC Compat, 6 EIW Portable = 276 per host. The tooling fixture
does not count as coverage of game-dependent code. Use the exact-head workflow receipts.
