#!/usr/bin/env python3
"""Verify pinned private compile references; expose only bounded JSON build evidence."""
from __future__ import annotations

import argparse
import json
import os
from pathlib import Path, PurePosixPath
import re
import subprocess
import xml.etree.ElementTree as ET

from qualify_game_build import CONFIGS, MODS, GAME_REFS, ROOT, git, preflight, sha
from verify_dotnet_trx import inspect_trx

REFERENCE_REPO = "Mikeyphw/StardewBuildReferences"
REFERENCE_COMMIT = "36596b49b5b930882cb6c020358a4e151d238ad1"
REFERENCE_TREE = "827d90e8d17d424cea824a209c3af07f64ba48fa"
REFERENCE_FILES = 95
PLATFORMS = ("linux-x64", "windows-x64")
UNSUPPLIED = ("SkiaSharp.dll", "Steamworks.NET.dll", "GalaxyCSharp.dll", "TextCopy.dll")
DIGEST = re.compile(r"[0-9a-f]{64}")
DIAGNOSTIC = re.compile(r"\b(?:error|warning)\s+((?:CS|MSB|NU|NETSDK|VSTEST)\d{3,5})\b\s*:\s*(.*)", re.I)
# Record compiler codes and missing assembly names, not raw logs or arbitrary
# diagnostic text (which may contain proprietary source or credential material).
ASSEMBLY = re.compile(r"\b[A-Za-z0-9_.-]+(?:\.dll|\.exe)\b", re.I)


def require(ok, message):
    if not ok:
        raise ValueError(message)


def verify_reference(root, platform):
    require(platform in PLATFORMS, "Unknown reference platform")
    require(root.is_dir() and not root.is_symlink(), "Missing private reference checkout")
    require(git(root, "rev-parse", "HEAD") == REFERENCE_COMMIT, "Reference commit mismatch")
    require(git(root, "rev-parse", "HEAD^{tree}") == REFERENCE_TREE, "Reference tree mismatch")
    require(not git(root, "status", "--porcelain", "--untracked-files=all"), "Dirty private reference checkout")
    tracked = set(subprocess.check_output(["git", "-C", str(root), "ls-files", "-z"]).decode("utf-8").rstrip("\0").split("\0"))
    require(len(tracked) == REFERENCE_FILES, "Reference inventory count mismatch")
    checksums = {}
    for line in (root / "SHA256SUMS").read_text(encoding="utf-8").splitlines():
        digest, sep, name = line.partition("  ")
        path = PurePosixPath(name)
        require(sep and DIGEST.fullmatch(digest) and name == path.as_posix()
                and not path.is_absolute() and "\\" not in name and ":" not in name
                and all(part not in ("..", ".", ".git") for part in path.parts)
                and name not in checksums, "Invalid checksum inventory")
        checksums[name] = digest
    require(set(checksums) | {"SHA256SUMS"} == tracked and "SHA256SUMS" not in checksums,
            "Checksum inventory does not match tracked files")
    actual = set()
    for path in root.rglob("*"):
        relative = path.relative_to(root)
        if relative.parts[0] == ".git":
            continue
        require(not path.is_symlink(), "Symlink in private checkout")
        if path.is_file():
            actual.add(relative.as_posix())
        else:
            require(path.is_dir(), "Unexpected filesystem entry")
    require(actual == tracked, "Unexpected or missing physical reference files")
    for name, digest in checksums.items():
        require(sha(root / name) == digest, "Reference file checksum mismatch: " + name)
    game = root / platform / "game"
    require(all((game / name).is_file() for name in GAME_REFS), "Required game reference missing")
    return game, {"repository": REFERENCE_REPO, "commit": REFERENCE_COMMIT, "tree": REFERENCE_TREE,
                  "platform": platform, "verified_files": len(tracked),
                  "sha256sums_sha256": sha(root / "SHA256SUMS"),
                  "unsupplied": [name for name in UNSUPPLIED if not (game / name).is_file()]}


# Only extract structured identifiers, counters and known failure classes.
# Test output can include private paths, arguments, assertion values and logs.
EXCEPTION = re.compile(r"\b(?:System|Xunit\.Sdk|Microsoft\.TestPlatform)(?:\.[A-Za-z_][A-Za-z0-9_]*)*Exception\b")
MISSING_ASSEMBLY = re.compile(r"Could not load file or assembly ['\"]([A-Za-z0-9_. -]{1,120})(?=[,'\"])", re.I)
MANIFEST_ASSEMBLY = re.compile(r"^\s*path:\s*['\"]([A-Za-z0-9_. -]{1,120}\.dll)['\"]\s*$", re.I)
TEST_NAME = re.compile(r"[A-Za-z_][A-Za-z0-9_.+]{0,179}")
ASSERTION = re.compile(r"\bAssert\.[A-Za-z]{1,30}\(\)")
RUNTIME_MARKERS = {
    "dependency_manifest_missing": "an assembly specified in the application dependencies manifest",
    "testhost_exited": "testhost process",
    "test_run_aborted": "test run aborted",
    "no_tests_discovered": "no test is available",
    "framework_missing": "you must install or update .net",
}


def runtime_details(message):
    lower = message.lower()
    return {
        "exceptions": set(EXCEPTION.findall(message)),
        "missing_assemblies": set(MISSING_ASSEMBLY.findall(message)) | set(MANIFEST_ASSEMBLY.findall(message)),
        "assertions": set(ASSERTION.findall(message)),
        "markers": {key for key, phrase in RUNTIME_MARKERS.items() if phrase in lower},
    }


def merge_details(target, message):
    for key, values in runtime_details(message).items():
        target.setdefault(key, set()).update(values)


def failure_trx(path):
    if not path.is_file() or path.is_symlink():
        return {"state": "missing"}
    if path.stat().st_size > 32 * 1024 * 1024:
        return {"state": "oversized"}
    try:
        root = ET.parse(path).getroot()
    except (ET.ParseError, OSError):
        return {"state": "invalid"}
    if root.tag.rsplit("}", 1)[-1] != "TestRun":
        return {"state": "invalid"}
    summary = root.find(".//{*}ResultSummary")
    counters = summary.find("{*}Counters") if summary is not None else None
    counts = {}
    if counters is not None:
        for key in ("total", "executed", "passed", "failed", "error", "timeout", "aborted", "notExecuted"):
            value = counters.get(key, "")
            if re.fullmatch(r"[0-9]{1,9}", value):
                counts[key] = int(value)
    failures = []
    failure_count = 0
    for row in root.iterfind(".//{*}UnitTestResult"):
        if row.get("outcome") == "Passed":
            continue
        failure_count += 1
        if len(failures) >= 80:
            continue
        display = row.get("testName", "").split("(", 1)[0].strip()
        detail = {}
        message = row.find(".//{*}ErrorInfo/{*}Message")
        if message is not None:
            merge_details(detail, (message.text or "")[:16384])
        failures.append({"test": display if TEST_NAME.fullmatch(display) else "[redacted]",
                         "outcome": row.get("outcome") if row.get("outcome") in
                         ("Failed", "Error", "Timeout", "Aborted", "NotExecuted", "Inconclusive") else "other",
                         **{key: sorted(values)[:30] for key, values in detail.items() if values}})
    return {"state": "parsed", "counts": counts, "failure_count": failure_count, "failures": failures}



def diagnostics(folder):
    result = {}
    for path in sorted(folder.glob("*.log")):
        if path.is_symlink() or not path.is_file():
            continue
        # No raw log is exposed. Count codes, extract assembly basenames and
        # retain a bounded set of path-redacted compiler error messages.
        codes = {}
        assemblies = set()
        compiler_errors = set()
        runtime = {}
        with path.open(encoding="utf-8", errors="replace") as stream:
            for line in stream:
                merge_details(runtime, line[:8192])
                match = DIAGNOSTIC.search(line[:8192])
                if not match:
                    continue
                code, message = match.groups()
                code = code.upper()
                codes[code] = codes.get(code, 0) + 1
                assemblies.update(ASSEMBLY.findall(message)[:20])
                # Compiler diagnostics needed to fix the user's source. Exclude
                # arbitrary #error/#warning messages and never expose full paths.
                if code.startswith("CS") and code not in {"CS1029", "CS1030"} and "error" in match[0].lower():
                    # MSBuild appends the project path in brackets; omit it.
                    short = re.sub(r"\s+\[[^\]]*\]\s*$", "", message).strip()
                    short = re.sub(r"(?i)(?:[A-Z]:[\\/]|/)[^\s'\"<>]+", "[path]", short)
                    if len(compiler_errors) < 40:
                        compiler_errors.add(code + ": " + short[:350])
        runtime = {key: sorted(values)[:50] for key, values in runtime.items() if values}
        if codes or runtime:
            result[path.name] = {"codes": codes, "assembly_names": sorted(assemblies)[:50],
                                 "compiler_errors": sorted(compiler_errors), "runtime": runtime}
    return result


def summarize_build(folder, head, tree):
    path = folder / "build-receipt.json"
    if not path.is_file() or path.is_symlink():
        return {"status": "NO_BUILD_RECEIPT", "builds": {}, "game_linked_tests": {}, "failures": {}}
    data = json.loads(path.read_text(encoding="utf-8"))
    require(data.get("head") == head and data.get("tree") == tree, "Build receipt source mismatch")
    records = {}
    expected = {f"{config}-{mod}" for config in CONFIGS for mod in MODS}
    require(set(data["builds"]) <= expected, "Unexpected build receipt target")
    for name, row in data["builds"].items():
        require(DIGEST.fullmatch(row["sha256"]) and DIGEST.fullmatch(row["log_sha256"]), "Invalid build digest")
        records[name] = {"candidate_sha256": row["sha256"], "log_sha256": row["log_sha256"]}
    tests = {}
    for name, row in data["game_linked_tests"].items():
        require(re.fullmatch(r"[A-Za-z0-9_.-]+", name) and DIGEST.fullmatch(row["trx_sha256"])
                and DIGEST.fullmatch(row["log_sha256"]), "Invalid linked test digest")
        trx = folder / (name + ".trx")
        require(sha(trx) == row["trx_sha256"], "Linked test receipt digest mismatch")
        counts = inspect_trx(trx)
        require(all(row.get(k) == value for k, value in counts.items()), "Linked test counters mismatch")
        tests[name] = {"trx_sha256": row["trx_sha256"], "log_sha256": row["log_sha256"],
                       "executed": counts["executed"], "passed": counts["passed"]}
    expected_tests = {project.stem for project in (ROOT / "Tests").glob("*/*.csproj")
                      if ".Portable." not in project.stem and project.stem not in
                      ("RoosterControl.PureTests", "EggsInWild.AnimalNotes.Tests")}
    failures = data.get("failures", {})
    require(set(failures) <= expected | expected_tests | {"qualification"}, "Unexpected failed target")
    for target, failure in failures.items():
        require(failure.get("phase") in {"compile", "metadata", "package", "linked-test",
                                        "linked-test-evidence", "setup-or-finalize"}
                and re.fullmatch(r"[A-Z_]+", failure.get("code", "")),
                "Invalid failure record")
        if failure["phase"] in {"linked-test", "linked-test-evidence"}:
            failure["test_evidence"] = failure_trx(folder / (target + ".trx"))
        require(target not in records and target not in tests, "Target has conflicting evidence")
    status = data.get("status")
    if status == "BUILD_PACKAGE_AND_LINKED_TESTS_PASS":
        require(set(records) == expected and set(tests) == expected_tests and tests and not failures,
                "Incomplete passing build receipt")
    else:
        status = "BUILD_NOT_PASSED"
    return {"status": status, "builds": records, "game_linked_tests": tests, "failures": failures}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--references", required=True, type=Path)
    parser.add_argument("--platform", required=True, choices=PLATFORMS)
    parser.add_argument("--private-output", required=True, type=Path)
    parser.add_argument("--receipt", required=True, type=Path)
    args = parser.parse_args()
    references = args.references.resolve()
    output = args.private_output.resolve()
    receipt = args.receipt.resolve()
    # Refuse overlapping destinations. The output folder is deliberately not
    # the artifact directory; only the synthesized receipt can leave the runner.
    if (receipt.is_relative_to(output) or output.is_relative_to(ROOT) or output.is_relative_to(references)
            or ROOT.is_relative_to(output) or references.is_relative_to(output)
            or receipt.is_relative_to(ROOT) or receipt.is_relative_to(references)
            or receipt.exists() or output.exists()):
        parser.error("Require fresh, separate private output and receipt paths")
    data = {"status": "FAILED", "game_runtime": "NOT_RUN", "release_qualified": False,
            "platform": args.platform, "run_id": os.environ.get("B32_RUN_ID"),
            "run_attempt": os.environ.get("B32_RUN_ATTEMPT"), "stage": "source"}
    try:
        head, tree = git(ROOT, "rev-parse", "HEAD", "HEAD^{tree}").splitlines()
        require(head == os.environ.get("B32_SOURCE_COMMIT"), "Workflow source commit mismatch")
        data.update(head=head, tree=tree, stage="reference")
        require(os.environ.get("B32_REFERENCE_REPOSITORY") == REFERENCE_REPO
                and os.environ.get("B32_REFERENCE_COMMIT") == REFERENCE_COMMIT, "Reference configuration mismatch")
        game, data["reference"] = verify_reference(references, args.platform)
        data["stage"] = "preflight"
        pre = preflight(game)
        data["environment"] = {"sdk": pre["sdk"], "runtimes": pre["runtimes"], "reference_hashes": pre["references"],
                               "blockers": pre["blockers"]}
        require(not pre["blockers"], "Game reference/SDK preflight failed")
        data["stage"] = "build"
        # The existing B32 runner creates a clean detached source worktree,
        # checks actual compiled packages and linked tests without deploying.
        from qualify_game_build import build
        try:
            build(game, output)
        finally:
            data["diagnostics"] = diagnostics(output)
            data["build"] = summarize_build(output, head, tree)
        require(data["build"]["status"] == "BUILD_PACKAGE_AND_LINKED_TESTS_PASS", "Build gate not passed")
        data["stage"] = "reference-recheck"
        _, after = verify_reference(references, args.platform)
        require(after == data["reference"], "Reference inventory changed during build")
        data.update(status="PASS", stage="complete")
    except (ValueError, OSError, KeyError, subprocess.SubprocessError, json.JSONDecodeError):
        # Do not print or persist raw exception strings from build tooling.
        print("B32 hosted qualification failed at stage:", data["stage"])
    finally:
        receipt.parent.mkdir(parents=True, exist_ok=True)
        with receipt.open("x", encoding="utf-8") as stream:
            json.dump(data, stream, indent=2)
            stream.write("\n")
    print("B32 hosted result:", data["status"], "game runtime NOT_RUN")
    return int(data["status"] != "PASS")


if __name__ == "__main__":
    raise SystemExit(main())
