# M02 hosted native .NET DAG — B01

This adds a separate non-release hosted qualification campaign to PRs, main pushes
and full manual dispatches. The existing DN03-R7, R8, FINAL and M02 source-only
workflows and main ruleset remain unchanged.

The source-owned `dn03_r5/native_r6` graph is compiled with the immutable M02
Devtool commit on each node and at aggregation. Two independent six-node chains
(restore, build, test for Pure and AnimalNotes) use Ubuntu 24.04 x64 and Windows
Server 2022 x64. Every node invokes Devtool's native executor; independent
fresh locked restores inside downstream nodes are not represented as shared
cross-job filesystem state. Only the declared TRX handoff is transferred to
the next native node; every predecessor receipt is verified before execution.

The final gate requires all 12 successful node results and exactly 12 current
run/attempt artifacts. It checks source/tree/graph/host/runtime identity,
re-hashes native output bytes, independently reparses four TRX reports and
requires 21 + 8 executions per host, all passed and none skipped. The aggregate
is a local evidence review performed on GitHub-hosted runners; it does not
claim independent remote authentication, coverage, device or release approval.

The SDK remains 10.0.100 with runtime 6.0.36 (via SDK 6.0.428 in an isolated
runner-local installation); no change to tracked global.json or lock files.
Devtool's native runtime produces typed node evidence using the caller-selected
staging root; the consumer persists the returned object portably without
depending on a POSIX-only file permission call.

Retry the entire workflow (not failed jobs alone) because all artifacts are
bound to the current run attempt. Review `m02-review-<run>-<attempt>` only after
the aggregate passes. Keep the existing required checks in place; this
workflow is not automatically a branch protection requirement.
