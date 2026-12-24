#!/usr/bin/env python3
"""Expose only source-bound, fully qualified mod ZIPs from trusted hosted builds."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import tempfile
import zipfile

from qualify_game_build import CONFIGS, MODS, ROOT, QualificationFailure, check_metadata, git, inventory, sha
from qualify_hosted_game_build import DIGEST, PLATFORMS, summarize_build, verify_reference

PASS = "BUILD_PACKAGE_AND_LINKED_TESTS_PASS"
TARGETS = {f"{config}-{mod}" for config in CONFIGS for mod in MODS}
MAX_ENTRY_BYTES = 64 * 1024 * 1024



class CandidateAdmissionError(ValueError):
    """Only constant, safe admission messages may be emitted to CI."""


def require(ok, message):
    if not ok:
        raise CandidateAdmissionError(message)


def safe_file(path):
    require(path.is_file() and not path.is_symlink(), "Missing or unsafe file")
    return path


def load_json(path):
    return json.loads(safe_file(path).read_text(encoding="utf-8"))


def inspect_candidate(path, mod, config, row, reference_hashes, scratch):
    """Check every entry against the source allowlist and B32 audited assembly."""
    expected = inventory(ROOT, mod, config)
    entry = mod + ".dll"
    require(row["archive"] == path.name and DIGEST.fullmatch(row["sha256"]), "Wrong archive identity")
    require(sha(safe_file(path)) == row["sha256"], "Candidate digest mismatch")
    wanted = {**expected["shipped"], entry: row["metadata"]["Sha256"]}
    require(row["entries"] == wanted, "Candidate receipt inventory mismatch")
    require(DIGEST.fullmatch(wanted[entry]) and wanted[entry] not in reference_hashes,
            "Entry assembly matches private reference bytes")
    qualified = {f"{mod}/{name}": value for name, value in wanted.items()}
    with zipfile.ZipFile(path) as archive:
        items = archive.infolist()
        names = [item.filename for item in items]
        require(len(names) == len(set(names)) == len({name.casefold() for name in names})
                and set(names) == set(qualified), "Unexpected, duplicate or missing archive member")
        for item in items:
            require(item.orig_filename == item.filename and not item.is_dir()
                    and stat.S_IFMT(item.external_attr >> 16) in (0, stat.S_IFREG)
                    and not item.flag_bits & 1 and item.file_size <= MAX_ENTRY_BYTES,
                    "Unsafe archive member")
            with archive.open(item) as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            require(digest == qualified[item.filename], "Archive member digest mismatch")
        # Recheck B32's audited metadata against the actual entry DLL without
        # extracting arbitrary archive paths or placing loose DLLs in artifacts.
        dll = scratch / entry
        with archive.open(f"{mod}/{entry}") as source, dll.open("wb") as output:
            shutil.copyfileobj(source, output)
        check_metadata(row["metadata"], dll, mod, config, expected)
    manifest = load_json(ROOT / mod / "manifest.json")
    require(manifest["EntryDll"] == entry, "Manifest entry DLL mismatch")
    return {"archive": path.name, "sha256": row["sha256"], "entry_sha256": wanted[entry],
            "version": manifest["Version"], "unique_id": manifest["UniqueID"],
            "minimum_api_version": manifest["MinimumApiVersion"],
            "required_dependencies": [dep["UniqueID"] for dep in manifest.get("Dependencies", [])
                                      if dep.get("IsRequired", True)]}


def stage(references, private, receipt, destination, platform):
    paths = (ROOT.resolve(), references.resolve(), private.resolve(), receipt.resolve(), destination.resolve())
    for i, path in enumerate(paths):
        require(not any(path.is_relative_to(other) or other.is_relative_to(path)
                        for other in paths[:i]), "Staging paths must be disjoint")
    require(not destination.exists() and not destination.is_symlink(), "Artifact destination already exists")
    head, tree = git(ROOT, "rev-parse", "HEAD", "HEAD^{tree}").splitlines()
    require(not git(ROOT, "status", "--porcelain", "--untracked-files=no"), "Dirty source checkout")
    require(head == os.environ.get("B32_SOURCE_COMMIT"), "Workflow source mismatch")
    run, attempt = os.environ.get("B32_RUN_ID", ""), os.environ.get("B32_RUN_ATTEMPT", "")
    require(re.fullmatch(r"[1-9][0-9]*", run) and re.fullmatch(r"[1-9][0-9]*", attempt),
            "Missing workflow identity")
    hosted = load_json(receipt)
    require((hosted.get("status"), hosted.get("stage"), hosted.get("head"), hosted.get("tree"),
             hosted.get("platform"), hosted.get("run_id"), hosted.get("run_attempt")) ==
            ("PASS", "complete", head, tree, platform, run, attempt), "Hosted qualification not passed or stale")
    require(hosted.get("game_runtime") == "NOT_RUN" and hosted.get("release_qualified") is False,
            "Unexpected qualification claims")
    _, verified = verify_reference(references, platform)
    require(verified == hosted["reference"], "Reference receipt mismatch")
    # Refuse any divergence from the exact raw build receipt and passing TRX.
    summary = summarize_build(private, head, tree)
    require(summary["status"] == PASS and summary == hosted["build"], "Build evidence mismatch")
    raw = load_json(private / "build-receipt.json")
    require(set(raw["builds"]) == TARGETS, "Incomplete candidate roster")
    private_hashes = {line.partition("  ")[0] for line in
                      (references / "SHA256SUMS").read_text(encoding="utf-8").splitlines()}
    destination.parent.mkdir(parents=True, exist_ok=True)
    # Keep partially validated packages and loose scratch DLLs outside the upload path.
    with tempfile.TemporaryDirectory(prefix="b33-stage-", dir=destination.parent) as tmp:
        scratch = Path(tmp) / "scratch"
        payload = Path(tmp) / "payload"
        scratch.mkdir()
        payload.mkdir()
        builds = {}
        for config in CONFIGS:
            for mod in MODS:
                key = f"{config}-{mod}"
                name = key + ".zip"
                print("B33 admitting", key, flush=True)
                source = safe_file(private / name)
                target = payload / name
                shutil.copyfile(source, target)
                builds[key] = inspect_candidate(target, mod, config, raw["builds"][key], private_hashes, scratch)
                require(builds[key]["sha256"] == summary["builds"][key]["candidate_sha256"],
                        "Candidate differs from qualified evidence")
        report = {"schema": "B33-hosted-candidates-v1", "status": PASS,
                  "head": head, "tree": tree, "platform": platform, "run_id": run, "run_attempt": attempt,
                  "reference_commit": verified["commit"], "reference_tree": verified["tree"],
                  "hosted_receipt_sha256": sha(receipt), "builds": builds,
                  "game_linked_tests": summary["game_linked_tests"],
                  "game_runtime": "NOT_RUN", "release_qualified": False}
        report_path = payload / "build-receipt.json"
        report_path.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
        checksums = payload / "SHA256SUMS"
        checksums.write_text("".join(f"{sha(path)}  {path.name}\n" for path in sorted(payload.iterdir())),
                             encoding="utf-8", newline="\n")
        require({p.name for p in payload.iterdir()} == {key + ".zip" for key in TARGETS}
                | {"build-receipt.json", "SHA256SUMS"}, "Unexpected publication contents")
        require(not destination.exists() and not destination.is_symlink(), "Artifact destination changed")
        payload.rename(destination)
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--references", required=True, type=Path)
    parser.add_argument("--private-output", required=True, type=Path)
    parser.add_argument("--receipt", required=True, type=Path)
    parser.add_argument("--destination", required=True, type=Path)
    parser.add_argument("--platform", required=True, choices=PLATFORMS)
    args = parser.parse_args()
    try:
        report = stage(args.references, args.private_output, args.receipt, args.destination, args.platform)
    except CandidateAdmissionError as exc:
        print("B33 candidate admission refused:", exc)
        return 1
    except QualificationFailure as exc:
        print("B33 metadata admission refused:", exc.code)
        return 1
    except (ValueError, KeyError, TypeError, OSError, zipfile.BadZipFile):
        # Never emit private paths, raw build errors, or arbitrary diagnostics.
        print("B33 candidate admission refused; no package artifact staged")
        return 1
    print("B33 candidate admission PASS:", len(report["builds"]), "mod-only ZIPs; game runtime NOT_RUN")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
