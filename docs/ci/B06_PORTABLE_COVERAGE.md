# B06 — Portable unit test coverage expansion

The existing DN03/M02 qualification retains its immutable 29 distinct tests
(58 executions across Linux and Windows), receipts, and required CI jobs.
B06 adds a separate four-job matrix to CI, not a replacement for those gates.

| Portable project | Existing test sources | Minimum per host |
| --- | --- | ---: |
| LetMeHatch.Portable.Tests | LetMeHatch.Tests (clone IDs and façade, breeding invariants, coop index, breeding dump serialization); LetMeHatch.Core.Tests (clone plan construction) | 19 |
| EggsInWild.Portable.Tests | EggsInWild.Tests (tile-search rejection histograms) | 3 |

The matrix runs on ubuntu-24.04 and windows-2022. Expected additional coverage:
22 distinct cases, 44 executions across both hosts. This is a source inventory
and minimum threshold, not a claim of hosted results. Once the new jobs pass,
portable coverage totals at least 51 distinct cases and 102 executions across
the four portable projects. The full eight original test projects are **not**
qualified: the new projects exercise only the listed portable subsets.

The projects compile the original production and test files through explicit
links; they do not copy tests, introduce game stubs, or change the game-backed
test projects/solution. Two game-independent declarations (LetMeHatch's Enums
and EggsInWild's TileSearchStats) are isolated from game-dependent files without
changing their namespaces or declarations. Both mod projects already include
the new source files via their normal compile globs.

Both portable projects use exactly the net6.0 package graph of the hosted-
qualified AnimalNotes project (Test SDK 17.10.0, xUnit and adapter 2.8.1);
their committed lockfiles are byte-identical to that project's lock. The
existing lock and its provenance are unchanged. Each matrix job must prove
its own locked restore and passing TRX, including its minimum number of
executed tests, before qualification; copied lock bytes are not new hosted
qualification. Artifacts identify project, host, run, and attempt.

Local invocation from the repository SDK-policy directory:

```sh
cd .github/r05-sdk10
dotnet restore ../../Tests/LetMeHatch.Portable.Tests/LetMeHatch.Portable.Tests.csproj --locked-mode --no-http-cache
dotnet test ../../Tests/LetMeHatch.Portable.Tests/LetMeHatch.Portable.Tests.csproj -c Release --no-restore
dotnet restore ../../Tests/EggsInWild.Portable.Tests/EggsInWild.Portable.Tests.csproj --locked-mode --no-http-cache
dotnet test ../../Tests/EggsInWild.Portable.Tests/EggsInWild.Portable.Tests.csproj -c Release --no-restore
```

This is non-release, source-linked test coverage, not SMAPI/game assembly,
device or release qualification. Remaining game-dependent tests retain
their existing project references and must still run in a licensed
game/SMAPI environment.

B09 adds 19 texture-policy/clone-ID/cache-invalidation cases to the LetMeHatch portable project (new minimum 38 per host). Its locked package graph and the historical native test gates are unchanged.

B11 adds 12 game-independent NestCore ID/scheduler regression cases to the
existing locked LetMeHatch portable suite (minimum 50 per host), without
changing package locks or the historical native test gates.
