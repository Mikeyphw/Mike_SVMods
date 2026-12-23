#!/usr/bin/env python3
"""Generate and audit the B22 manual game UI matrix; never execute game tests."""
from __future__ import annotations

import argparse
import hashlib
from itertools import product
import json
import re
from pathlib import Path
import subprocess

PROFILES = {
    "required-only": (),
    "gmcm-only": ("gmcm",),
    "gmcm-options-current": ("gmcm", "options"),
    "gmcm-options-legacy": ("gmcm", "options"),
    "stardewui-only": ("stardewui",),
    "gmcm-stardewui": ("gmcm", "stardewui"),
    "all-current": ("gmcm", "options", "stardewui"),
    "all-legacy": ("gmcm", "options", "stardewui"),
    "content-patcher": ("gmcm", "options", "stardewui", "content_patcher", "custom_pack"),
    "split-screen": ("gmcm", "options", "stardewui"),
}


def scenarios():
    for profile, config, locale, input_mode in product(
            PROFILES, ("Dev", "Release"), ("default", "pt-br"), ("mouse", "controller")):
        optional = PROFILES[profile]
        checks = ["startup-gameplay", "save-load-title", "locale-and-layout", "dev-debug-visibility"]
        if "gmcm" in optional:
            checks += ["actions-or-disabled", "save-reset-cancel", "provider-choice-and-catalog-change",
                       "color-image-paragraph", "repeat-registration"]
        if "stardewui" in optional:
            checks += ["editor-draft-save-discard-reload", "dirty-close", "repeat-open-close",
                       "async-close-reopen", "hud-and-focus"]
        if "gmcm" in optional and "stardewui" in optional:
            checks += ["menu-handoff-or-safe-fallback"]
        if profile == "content-patcher":
            checks += ["custom-asset-invalidation"]
        if profile == "split-screen":
            checks += ["host-client-isolation-and-authority"]
        yield {"id": "/".join((profile, config, locale, input_mode)), "profile": profile,
               "configuration": config, "locale": locale, "input": input_mode,
               "optional": list(optional), "checks": checks}


def plan(head, tree):
    return {"head": head, "tree": tree, "game": "", "smapi": "", "sdk": "", "host": "",
            "rows": [{**spec, "versions": {}, "observations": {}, "status": "NOT_RUN",
                      "evidence": [], "reason": ""} for spec in scenarios()]}


def audit(data, head, tree, evidence_root):
    if data.get("head") != head or data.get("tree") != tree:
        raise ValueError("Matrix source identity differs from verified checkout")
    expected = {spec["id"]: spec for spec in scenarios()}
    seen = set()
    counts = dict.fromkeys(("PASS", "FAIL", "BLOCKED", "NOT_RUN"), 0)
    for row in data["rows"]:
        row_id = row["id"]
        if row_id in seen or row_id not in expected:
            raise ValueError(f"Unknown or duplicate matrix row: {row_id}")
        seen.add(row_id)
        if any(row.get(key) != value for key, value in expected[row_id].items()):
            raise ValueError(f"Changed scenario: {row_id}")
        status = row["status"]
        if status not in counts:
            raise ValueError(f"Unknown status: {status}")
        counts[status] += 1
        if status == "BLOCKED" and not row["reason"].strip():
            raise ValueError(f"Missing blocker: {row_id}")
        if status not in ("PASS", "FAIL"):
            continue
        if any(not data.get(key, "").strip() for key in ("game", "smapi", "sdk", "host")):
            raise ValueError("Executed matrix requires game, SMAPI, SDK and host versions")
        if set(row["versions"]) != set(row["optional"]) or any(
                not version.strip() for version in row["versions"].values()):
            raise ValueError(f"Optional version inventory mismatch: {row_id}")
        if "options" in row["optional"]:
            version = re.fullmatch(r"(\d+)\.(\d+)(?:\.\d+)?", row["versions"]["options"])
            if version is None:
                raise ValueError(f"Record a released GMCM Options version: {row_id}")
            major_minor = tuple(map(int, version.groups()))
            legacy = row["profile"].endswith("-legacy")
            if (legacy and major_minor not in ((1, 6), (2, 0))) or (not legacy and major_minor < (2, 1)):
                raise ValueError(f"Wrong GMCM Options API profile: {row_id}")
        if set(row["observations"]) != set(row["checks"]) or any(
                not item.get("observed", "").strip() or item.get("status") not in ("PASS", "FAIL")
                for item in row["observations"].values()):
            raise ValueError(f"Incomplete individual observations: {row_id}")
        if (status == "PASS") != all(item["status"] == "PASS" for item in row["observations"].values()):
            raise ValueError(f"Row verdict contradicts observations: {row_id}")
        if not row["evidence"]:
            raise ValueError(f"No evidence for executed row: {row_id}")
        for item in row["evidence"]:
            path = (evidence_root / item["path"]).resolve()
            if not path.is_relative_to(evidence_root.resolve()) or not path.is_file() or not path.stat().st_size:
                raise ValueError(f"Evidence path missing/unsafe: {row_id}")
            if hashlib.sha256(path.read_bytes()).hexdigest() != item["sha256"]:
                raise ValueError(f"Evidence digest mismatch: {row_id}")
    if seen != expected.keys():
        raise ValueError("Missing matrix rows")
    return {"status": "PASS" if counts["PASS"] == len(expected) else "PENDING_OR_FAILED", **counts}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("plan", "verify"))
    parser.add_argument("file", type=Path)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    if subprocess.check_output(["git", "-C", str(root), "status", "--porcelain", "--untracked-files=no"], text=True).strip():
        parser.exit(1, "B22 manual evidence requires a clean tracked source checkout\n")
    head, tree = (subprocess.check_output(["git", "-C", str(root), "rev-parse", ref], text=True).strip()
                  for ref in ("HEAD", "HEAD^{tree}"))
    if args.mode == "plan":
        with args.file.open("x", encoding="utf-8") as out:
            json.dump(plan(head, tree), out, indent=2)
            out.write("\n")
        return 0
    try:
        result = audit(json.loads(args.file.read_text(encoding="utf-8")), head, tree, args.file.parent)
        print(json.dumps(result))
        return 0 if result["status"] == "PASS" else 1
    except (ValueError, KeyError, TypeError, OSError) as exc:
        parser.exit(1, f"B22 manual evidence rejected: {exc}\n")


if __name__ == "__main__":
    raise SystemExit(main())
