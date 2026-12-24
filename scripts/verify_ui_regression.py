#!/usr/bin/env python3
"""B22: verify named source-linked UI regression facts in genuine hosted TRX."""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

from verify_dotnet_trx import inspect_trx, TrxError

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = "docs/ci/b22-regression.json"


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def source_cases(root, project):
    groups = json.loads((root / MANIFEST).read_text(encoding="utf-8"))
    folder = root / "Tests" / project
    links = {node.get("Link"): (folder / node.attrib["Include"]).resolve()
             for node in ET.parse(folder / (project + ".csproj")).iter("Compile")}
    wanted = set()
    for group in groups:
        if group["project"] != project:
            continue
        for path in [group["test_file"], *group["production"]]:
            if links.get(path) != (root / path).resolve() or not (root / path).is_file():
                raise TrxError(f"Missing exact source link: {path}")
        source = (root / group["test_file"]).read_text(encoding="utf-8-sig")
        facts = re.findall(r"\[Fact\]\s+public void (\w+)\(", source)
        if Counter(facts) != Counter(group["facts"]):
            raise TrxError(f"Fact roster changed: {group['test_file']}; review B22 manifest")
        for fact in facts:
            identity = (group["class_name"], fact)
            if identity in wanted:
                raise TrxError(f"Duplicate regression identity: {identity}")
            wanted.add(identity)
    if not wanted:
        raise TrxError(f"No regression cases for {project}")
    return wanted


def verify_named(path, wanted):
    summary = inspect_trx(path)
    root = ET.parse(path).getroot()
    definitions = {}
    for unit in root.findall("./{*}TestDefinitions/{*}UnitTest"):
        method = unit.find("{*}TestMethod")
        test_id = unit.get("id")
        if method is None or not test_id or test_id in definitions:
            raise TrxError("Missing or duplicate TRX test definition")
        definitions[test_id] = (method.get("className", "").split(",", 1)[0], method.get("name", ""))
    observed = Counter()
    executions = set()
    for result in root.findall("./{*}Results/{*}UnitTestResult"):
        execution_id = result.get("executionId")
        test_id = result.get("testId")
        if not execution_id or execution_id in executions or test_id not in definitions:
            raise TrxError("Missing/duplicate execution identity or missing test definition")
        executions.add(execution_id)
        identity = definitions[test_id]
        # Facts have no parameterized display name. Require the real definition
        # and result to agree, not merely a matching substring in a display name.
        if identity in wanted:
            cls, method = identity
            if result.get("testName") not in (method, f"{cls}.{method}"):
                raise TrxError(f"Unexpected display identity: {identity}")
            observed[identity] += 1
    if len(executions) != summary["executed"]:
        raise TrxError("Unexpected nested or omitted test results")
    if observed != Counter({case: 1 for case in wanted}):
        missing = sorted(wanted - observed.keys())
        duplicates = sorted(case for case, count in observed.items() if count != 1)
        raise TrxError(f"Named regression evidence incomplete: missing={missing}, duplicate={duplicates}")
    return {"executed": summary["executed"], "named_passed": [f"{c}.{m}" for c, m in sorted(wanted)],
            "trx_sha256": digest(path)}


def git(root, ref):
    return subprocess.check_output(["git", "-C", str(root), "rev-parse", ref], text=True).strip()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", required=True)
    parser.add_argument("--file", type=Path, required=True)
    parser.add_argument("--receipt", type=Path, required=True)
    parser.add_argument("--host", required=True)
    parser.add_argument("--sdk", required=True)
    parser.add_argument("--runtime", required=True)
    args = parser.parse_args()
    try:
        wanted = source_cases(ROOT, args.project)
        evidence = verify_named(args.file, wanted)
        checkout = git(ROOT, "HEAD")
        if checkout != os.environ["GITHUB_SHA"]:
            raise TrxError("Hosted checkout does not match GITHUB_SHA")
        receipt = {"status": "PASS", "scope": "portable UI policy, not game runtime",
                   "project": args.project, "host": args.host, "sdk": args.sdk, "runtime": args.runtime,
                   "checkout": checkout, "tree": git(ROOT, "HEAD^{tree}"),
                   "pr_head": os.environ["B22_HEAD"], "run": os.environ["GITHUB_RUN_ID"],
                   "attempt": os.environ["GITHUB_RUN_ATTEMPT"],
                   "manifest_sha256": digest(ROOT / MANIFEST),
                   "lock_sha256": digest(ROOT / "Tests" / args.project / "packages.lock.json"), **evidence}
        args.receipt.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
        print(f"B22 named regression PASS: {len(wanted)} facts")
    except (TrxError, OSError, ValueError, KeyError, ET.ParseError, subprocess.CalledProcessError) as exc:
        parser.exit(1, f"B22 regression rejected: {exc}\n")


if __name__ == "__main__":
    main()
