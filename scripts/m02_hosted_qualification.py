"""Execute and independently review the source-owned M02 DAG (non-release)."""
from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import re
import shutil
import subprocess

PIN = "023978eb1a9dba282d32e8cb43693ca77c29b6c1"
HOSTS = ("ubuntu-24.04-x64", "windows-2022-x64")
JOBS = ("restore_pure", "build_pure", "test_pure",
        "restore_animal", "build_animal", "test_animal")
TESTS = {"test_pure": 21, "test_animal": 8}
SDK = "10.0.100"
RUNTIME = "6.0.36"
REPO = "Mikeyphw/Mike_SVMods"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], text=True).strip()


def context(root):
    e = os.environ
    source = git(root, "rev-parse", "HEAD")
    tree = git(root, "rev-parse", "HEAD^{tree}")
    require(e.get("GITHUB_ACTIONS") == "true" and e.get("GITHUB_REPOSITORY") == REPO,
            "expected real consumer Actions context")
    require(re.fullmatch(r"[0-9a-f]{40}", source) and source == e.get("GITHUB_SHA"),
            "event source mismatch")
    require(git(root, "status", "--porcelain", "--untracked-files=no") == "",
            "tracked source changed")
    run, attempt = (int(e[key]) for key in ("GITHUB_RUN_ID", "GITHUB_RUN_ATTEMPT"))
    require(run > 0 and attempt > 0, "invalid run/attempt")
    return source, tree, run, attempt


def key(profile, job):
    require(profile in HOSTS and job in JOBS, "unknown node identity")
    return ("linux" if profile == HOSTS[0] else "windows") + "-" + job.replace("_", "-")


def artifact(profile, job, run, attempt):
    return f"m02-{key(profile, job)}-{run}-{attempt}"


def graph_for(root):
    from devtool.actions_graph_export import compile_graph
    from devtool_w02_portable_graph_contract import check
    reviewed = check(root, PIN)
    graph = compile_graph(root, target="dn03_r5", workflow="native_r6", devtool_sha=PIN,
                          host_profiles=",".join(HOSTS), cache_locks=False)
    require(graph["graph_sha256"] == reviewed["graph_sha256"], "source graph changed")
    require(graph["consumer_commit"] == git(root, "rev-parse", "HEAD"), "graph source drift")
    require(graph["runtime_sha"] == PIN and len(graph["jobs"]) == 12, "wrong graph runtime")
    bindings = {}
    for profile in HOSTS:
        for index, name in enumerate(JOBS):
            matches = [j for j in graph["jobs"] if j["profile_id"] == profile and j["job"] == name]
            require(len(matches) == 1, "missing or ambiguous native node")
            job = matches[0]
            previous = bindings.get((profile, JOBS[index - 1])) if index else None
            require(job["needs"] == ([previous["id"]] if previous else []), "dependency drift")
            require(job["handoffs"] == ([previous["id"]] if previous and previous["outputs"] else []),
                    "handoff ownership drift")
            require(job["toolchain_version"] == SDK, "SDK policy drift")
            bindings[profile, name] = job
    return graph, bindings


def write(path, value):
    with path.open("x", encoding="utf-8") as stream:
        json.dump(value, stream, sort_keys=True, indent=2)
        stream.write("\n")


def read(path):
    require(path.is_file() and not path.is_symlink() and path.stat().st_size <= 131072,
            f"missing or unsafe evidence: {path.name}")
    return json.loads(path.read_text(encoding="utf-8"))


def verify_host(host, graph, job, source, run, attempt):
    expected = {
        "kind": "devtool.dn02-dotnet-host", "sdk_version": SDK,
        "verified_runtimes": [{"family": "Microsoft.NETCore.App", "version": RUNTIME}],
        "installed_versions_checked": True, "authenticated_host": False,
        "release_qualified": False, "source_commit": source,
        "graph_sha256": graph["graph_sha256"], "node": job["node"],
        "run_id": str(run), "attempt": attempt,
    }
    require(type(host) is dict and host == expected, "host receipt identity/runtime mismatch")


def verify_bundle(directory, graph, job, source, tree, run, attempt):
    from devtool.actions_node_evidence import verify_node_evidence
    from devtool.actions_ci_qualification import review
    require(directory.is_dir() and not directory.is_symlink(), "missing node artifact")
    expected = {"node.json", "host.json"} | ({job["id"]} if job["outputs"] else set())
    require({p.name for p in directory.iterdir()} == expected, "missing/extra node evidence")
    host = read(directory / "host.json")
    verify_host(host, graph, job, source, run, attempt)
    receipt = read(directory / "node.json")
    verification = verify_node_evidence(receipt, graph, job, source=source, source_tree=tree,
                                       run_id=run, attempt=attempt, staging=directory)
    require(receipt["typed_evidence"]["source"]["repository"] == REPO, "wrong repository")
    require(verification["remote_authenticated"] is False and
            verification["release_qualified"] is False, "invalid trust claim")
    result = {"node": job["id"], "profile": job["profile_id"], "job": job["job"],
              "receipt_sha256": receipt["receipt_sha256"], "tests": 0}
    if job["job"] in TESTS:
        require(len(job["outputs"]) == 1, "unexpected test output declaration")
        trx = directory / job["id"] / "payload" / job["outputs"][0]
        report = review(source=source, devtool_sha=PIN, run_id=run, attempt=attempt,
                        profile=job["profile_id"], project=job["dotnet_selected"],
                        test_id=job["job"], trx=trx, expected_tests=TESTS[job["job"]], sdk=SDK)
        require(report["tests"]["passed"] == TESTS[job["job"]], "test count mismatch")
        result.update(tests=report["tests"]["passed"], trx_sha256=report["tests"]["report_sha256"])
    return result


def execute(root, profile, name, output, parent):
    from devtool.actions_graph_export import run_node
    source, tree, run, attempt = context(root)
    graph, jobs = graph_for(root)
    require(os.environ.get("RUNNER_OS") == ("Linux" if profile == HOSTS[0] else "Windows")
            and os.environ.get("RUNNER_ARCH") == "X64", "wrong hosted runner")
    job = jobs[profile, name]
    require(not output.exists(), "refusing reused node output")
    output.mkdir(parents=True)
    inputs = output.parent / "m02-inputs"
    require(not inputs.exists(), "refusing reused inputs")
    inputs.mkdir()
    index = JOBS.index(name)
    if index:
        require(parent is not None, "missing predecessor artifact")
        prior = jobs[profile, JOBS[index - 1]]
        verify_bundle(parent, graph, prior, source, tree, run, attempt)
        if prior["id"] in job["handoffs"]:
            shutil.copytree(parent / prior["id"], inputs / prior["id"])
    else:
        require(parent is None, "unexpected predecessor")
    # The public native executor owns restore/build/test, including fresh
    # per-job restore and staged TRX. Use its returned typed evidence with a
    # consumer-owned fresh staging root (portable on Windows).
    result = run_node(root, target="dn03_r5", workflow="native_r6", devtool_sha=PIN,
                      graph_sha=graph["graph_sha256"], job_id=job["id"], inputs=inputs,
                      outputs=output, host_profiles=",".join(HOSTS), cache_locks=False)
    require(result["status"] == "LOCAL_JOB_SUCCEEDED" and result["job_id"] == job["id"],
            "native executor did not succeed")
    hosts = [r for r in result["node_receipts"] if r.get("kind") == "devtool.dn02-dotnet-host"]
    require(len(hosts) == 1, "missing or ambiguous runtime receipt")
    write(output / "host.json", hosts[0])
    write(output / "node.json", result["typed_node_evidence"])
    verify_bundle(output, graph, job, source, tree, run, attempt)
    context(root)
    print(f"M02_NATIVE_NODE_PASS {job['id']}")


def aggregate(root, directory, output):
    source, tree, run, attempt = context(root)
    graph, jobs = graph_for(root)
    expected = {artifact(p, n, run, attempt) for p in HOSTS for n in JOBS}
    require(directory.is_dir() and not directory.is_symlink() and
            {p.name for p in directory.iterdir()} == expected, "missing or excess DAG artifacts")
    rows = [verify_bundle(directory / artifact(p, n, run, attempt), graph, jobs[p, n],
                          source, tree, run, attempt) for p in HOSTS for n in JOBS]
    require(len(rows) == 12 and sum(r["tests"] for r in rows) == 58, "incomplete hosted matrix")
    write(output, {"schema_version": 1, "kind": "m02-hosted-native-dag-review",
                   "source": source, "source_tree": tree, "devtool_sha": PIN,
                   "graph_sha256": graph["graph_sha256"], "run_id": run, "attempt": attempt,
                   "nodes": rows, "nodes_verified": 12, "test_executions_verified": 58,
                   "coverage_collected": False, "remote_authenticated": False,
                   "release_qualified": False})
    print("M02_HOSTED_12_NODES_58_TESTS_PASS")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    sub = parser.add_subparsers(dest="action", required=True)
    node = sub.add_parser("node")
    node.add_argument("--profile", choices=HOSTS, required=True)
    node.add_argument("--job", choices=JOBS, required=True)
    node.add_argument("--output", type=Path, required=True)
    node.add_argument("--parent", type=Path)
    gate = sub.add_parser("aggregate")
    gate.add_argument("--artifacts", type=Path, required=True)
    gate.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.action == "node":
        execute(args.root, args.profile, args.job, args.output, args.parent)
    else:
        aggregate(args.root, args.artifacts, args.output)


if __name__ == "__main__":
    main()
