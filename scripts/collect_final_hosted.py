#!/usr/bin/env python3
"""B32 exact-head hosted run/artifact collection via authenticated gh (read only)."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import tempfile
import zipfile

from verify_ui_regression import source_cases, verify_named, digest as file_digest, MANIFEST
from verify_portable_coverage import SUITES, require_ui_coverage
from verify_dotnet_trx import inspect_trx

ROOT = Path(__file__).resolve().parents[1]
REPO = "Mikeyphw/Mike_SVMods"
HOSTS = ("ubuntu-24.04", "windows-2022")
PROJECTS = ("LetMeHatch.Portable.Tests", "EggsInWild.Portable.Tests", "RoosterControl.Compat.Portable.Tests")
M02 = tuple(f"m02-{host}-{stage}-{suite}" for host in ("linux", "windows")
            for suite in ("pure", "animal") for stage in ("restore", "build", "test"))
WORKFLOWS = {
    "ci.yml": ["r05c-animalnotes-locked", *[f"b06-{p}-{h}" for p in PROJECTS for h in HOSTS]],
    "portable-code-coverage.yml": [f"b07-coverage-{host}" for host in HOSTS],
    "devtool-dn03-final-cross-platform.yml": [*[f"dn03-final-{host}" for host in HOSTS], "dn03-final-matrix-review"],
    "devtool-dn03-r7-native-ci.yml": ["dn03-r4-acceptance", *[f"dn03-host-node-{i:02d}" for i in range(1, 7)]],
    "devtool-m02-hosted-native-dag.yml": [*M02, "m02-review"],
    "dn03-r5-source-qualification.yml": [],
}


def select_runs(runs, head):
    found = {}
    for run in runs:
        if run.get("head_sha") != head or run.get("event") != "pull_request":
            continue
        name = run["path"].split("@", 1)[0].rsplit("/", 1)[-1]
        if name in WORKFLOWS and (name not in found or run["id"] > found[name]["id"]):
            found[name] = run
    missing = set(WORKFLOWS) - found.keys()
    incomplete = [name for name, run in found.items() if run["status"] != "completed" or
                  run["conclusion"] != "success" or run["run_attempt"] < 1]
    if missing or incomplete:
        raise ValueError(f"Required exact-head workflow evidence pending: missing={sorted(missing)}, "
                         f"unsuccessful={sorted(incomplete)}")
    return found


def select_artifacts(run, workflow, artifacts):
    suffix = f"-{run['id']}-{run['run_attempt']}"
    latest = {a["name"]: a for a in artifacts if a["name"].endswith(suffix) and not a["expired"]}
    if len(latest) != sum(a["name"].endswith(suffix) and not a["expired"] for a in artifacts):
        raise ValueError("Duplicate artifact identities")
    missing = set(prefix + suffix for prefix in WORKFLOWS[workflow]) - latest.keys()
    if missing:
        raise ValueError(f"Missing current-attempt artifact(s): {sorted(missing)}")
    # Legacy R7 raw artifacts have unversioned names. Capture only the exact-attempt
    # aggregate/host receipts as authoritative. The aggregate itself verifies raw nodes.
    return latest


def api(endpoint):
    return json.loads(subprocess.check_output(["gh", "api", endpoint], cwd=ROOT))


def paged(endpoint, key):
    pages = json.loads(subprocess.check_output(["gh", "api", "--paginate", "--slurp", endpoint], cwd=ROOT))
    return [row for page in pages for row in page[key]]


def read_member(archive, suffix):
    matches = [item for item in archive.infolist() if item.filename == suffix or item.filename.endswith("/" + suffix)]
    if len(matches) != 1 or matches[0].file_size > 64 * 1024 * 1024:
        raise ValueError(f"Missing, ambiguous or oversized report: {suffix}")
    return archive.read(matches[0])


def verify_reports(output, roster, head, tree):
    """Reparse B22 TRX, correlate coverage and M02 aggregate with the same source."""
    checkouts = set()
    ci = roster["ci.yml"]
    for host in HOSTS:
        for project in PROJECTS:
            if project == "EggsInWild.Portable.Tests":
                continue
            path = output / f"b06-{project}-{host}-{ci['id']}-{ci['attempt']}.zip"
            with zipfile.ZipFile(path) as archive, tempfile.TemporaryDirectory() as tmp:
                receipt = json.loads(read_member(archive, "b22.json"))
                trx = Path(tmp) / "portable.trx"
                trx.write_bytes(read_member(archive, "portable.trx"))
                named = verify_named(trx, source_cases(ROOT, project))
                if any(receipt.get(k) != v for k, v in named.items()):
                    raise ValueError(f"B22 named receipt differs from TRX: {project}/{host}")
                expected = {"status": "PASS", "pr_head": head, "tree": tree, "host": host,
                            "project": project, "run": str(ci["id"]), "attempt": str(ci["attempt"]),
                            "manifest_sha256": file_digest(ROOT / MANIFEST),
                            "lock_sha256": file_digest(ROOT / "Tests" / project / "packages.lock.json")}
                if any(receipt.get(k) != v for k, v in expected.items()):
                    raise ValueError("B22 exact source, lock or attempt mismatch")
                checkouts.add(receipt["checkout"])
    if len(checkouts) != 1:
        raise ValueError("B22 host checkout identities disagree")
    checkout = next(iter(checkouts))
    coverage = roster["portable-code-coverage.yml"]
    for host in HOSTS:
        path = output / f"b07-coverage-{host}-{coverage['id']}-{coverage['attempt']}.zip"
        with zipfile.ZipFile(path) as archive, tempfile.TemporaryDirectory() as tmp:
            report = json.loads(read_member(archive, "coverage-summary.json"))
            if report["source"] != checkout or report["host"] != host or set(report["suites"]) != set(SUITES):
                raise ValueError("B07 checkout/suite identity mismatch")
            for suite, (minimum, anchor) in SUITES.items():
                row = report["suites"][suite]
                trx = Path(tmp) / "tests.trx"
                trx.write_bytes(read_member(archive, f"{suite}/tests.trx"))
                if inspect_trx(trx, minimum) != row["tests"] or file_digest(trx) != row["trx_sha256"]:
                    raise ValueError(f"B07 TRX mismatch: {suite}")
                if row["lock_sha256"] != file_digest(ROOT / "Tests" / suite / "packages.lock.json"):
                    raise ValueError(f"B07 lock mismatch: {suite}")
                require_ui_coverage(row["coverage"], suite)
                if not row["coverage"]["files"].get(anchor, {}).get("covered", 0):
                    raise ValueError(f"B07 original coverage anchor missing: {suite}")
                reports = [item for item in archive.infolist() if item.filename.startswith(suite + "/")
                           and item.filename.endswith(".cobertura.xml")]
                if not reports or any(item.file_size > 64 * 1024 * 1024 or
                        hashlib.sha256(archive.read(item)).hexdigest() != row["coverage"]["sha256"] for item in reports):
                    raise ValueError(f"B07 raw coverage digest mismatch: {suite}")
    m02 = roster["devtool-m02-hosted-native-dag.yml"]
    with zipfile.ZipFile(output / f"m02-review-{m02['id']}-{m02['attempt']}.zip") as archive:
        review = json.loads(read_member(archive, "m02-review.json"))
        expected = {"source": checkout, "source_tree": tree, "run_id": m02["id"], "attempt": m02["attempt"],
                    "nodes_verified": 12, "test_executions_verified": 58, "release_qualified": False}
        if any(review.get(k) != v for k, v in expected.items()) or len(review["nodes"]) != 12:
            raise ValueError("M02 aggregate source/attempt mismatch")
    return checkout


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path, help="Fresh private directory for downloaded receipts")
    args = parser.parse_args()
    try:
        head, tree = subprocess.check_output(["git", "-C", str(ROOT), "rev-parse", "HEAD", "HEAD^{tree}"], text=True).split()
        if subprocess.check_output(["git", "-C", str(ROOT), "status", "--porcelain", "--untracked-files=no"], text=True).strip():
            raise ValueError("Tracked source is dirty")
        output = args.output.resolve()
        if output.is_relative_to(ROOT):
            raise ValueError("Evidence directory must be outside source checkout")
        endpoint = f"repos/{REPO}/actions"
        runs = select_runs(paged(f"{endpoint}/runs?head_sha={head}&event=pull_request&per_page=100", "workflow_runs"), head)
        roster = {}
        for workflow, run in runs.items():
            artifacts = select_artifacts(run, workflow, paged(f"{endpoint}/runs/{run['id']}/artifacts?per_page=100", "artifacts"))
            roster[workflow] = {"id": run["id"], "attempt": run["run_attempt"], "head": run["head_sha"],
                                "url": run["html_url"], "artifacts": list(artifacts.values())}
        output.mkdir(parents=True, exist_ok=False)
        for workflow, row in roster.items():
            for artifact in row["artifacts"]:
                name = artifact["name"]
                if not re.fullmatch(r"[A-Za-z0-9_.-]+", name):
                    raise ValueError(f"Unsafe artifact name: {name}")
                path = output / (name + ".zip")
                with path.open("xb") as stream:
                    subprocess.run(["gh", "api", f"{endpoint}/artifacts/{artifact['id']}/zip"], stdout=stream, check=True)
                with path.open("rb") as stream:
                    checksum = hashlib.file_digest(stream, "sha256").hexdigest()
                if artifact.get("digest") and artifact["digest"] != "sha256:" + checksum:
                    raise ValueError(f"Provider artifact digest mismatch: {name}")
                artifact["local_sha256"] = checksum
            # Reject a concurrent rerun rather than silently mixing attempts.
            current = api(f"{endpoint}/runs/{row['id']}")
            if (current["run_attempt"], current["head_sha"], current["conclusion"]) != (row["attempt"], head, "success"):
                raise ValueError(f"Workflow changed while collecting: {workflow}")
        checkout = verify_reports(output, roster, head, tree)
        (output / "hosted-receipt.json").write_text(json.dumps({"status": "HOSTED_PASS", "head": head,
            "tree": tree, "checkout": checkout, "workflows": roster}, indent=2) + "\n", encoding="utf-8")
        print(f"Captured {len(roster)} exact-head successful workflows; no game qualification implied")
        return 0
    except (ValueError, OSError, KeyError, subprocess.SubprocessError) as exc:
        parser.exit(1, f"B32 hosted collection not passed: {exc}\n")


if __name__ == "__main__":
    raise SystemExit(main())
