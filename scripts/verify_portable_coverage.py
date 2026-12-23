#!/usr/bin/env python3
"""Verify VSTest and Cobertura evidence for each locked B07 portable suite.

Compute production-only line coverage from explicit linked compile inputs.
Do not trust a report-wide line-rate (which may include test/generated code).
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

from verify_dotnet_trx import inspect_trx, TrxError

SUITES = {
    "RoosterControl.PureTests": (21, "RoosterControl/Application/Produces/RandomGroupProduceResolver.cs"),
    "EggsInWild.AnimalNotes.Tests": (8, "EggsInWild/Application/AnimalNotes/AnimalNoteIds.cs"),
    "LetMeHatch.Portable.Tests": (208, "LetMeHatch/Core/Cloning/CloneIdService.cs"),
    "RoosterControl.Compat.Portable.Tests": (31, "RoosterControl/Application/Compat/CompatCatalogPolicy.cs"),
    "EggsInWild.Portable.Tests": (6, "EggsInWild/Application/Spawning/Diagnostics/TileSearchHistogram.cs"),
}
COLLECTOR = "17.10.0"
# B22 production policy must be executed, not merely linked into the test DLL.
UI_ANCHORS = {
    "LetMeHatch.Portable.Tests": (
        "NestCore/Integrations/Gmcm/GmcmActionGesture.cs",
        "NestCore/Integrations/Gmcm/GmcmRegistration.cs",
        "NestCore/Integrations/Gmcm/NativeGmcmFallback.cs",
        "NestCore/Integrations/Gmcm/GmcmImageChoiceSession.cs",
        "NestCore/Integrations/StardewUI/Dsl/StardewUiMenuHost.cs",
        "NestCore/Helpers/UI/UiDispatchSession.cs",
    ),
    "RoosterControl.Compat.Portable.Tests": (
        "RoosterControl/Application/Compat/ProviderSelectionPolicy.cs",
        "RoosterControl/Application/Compat/ProviderPreviewPolicy.cs",
    ),
}


def require_ui_coverage(coverage, suite):
    for anchor in UI_ANCHORS.get(suite, ()):
        if coverage["files"].get(anchor, {}).get("covered", 0) < 1:
            raise CoverageError(f"Missing measured UI policy coverage: {anchor}")



class CoverageError(ValueError):
    pass


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def production_files(repo: Path, suite: str) -> set[str]:
    name = "RoosterControl.Pure" if suite == "RoosterControl.PureTests" else suite
    folder = repo / name if suite == "RoosterControl.PureTests" else repo / "Tests" / name
    project = folder / (name + ".csproj")
    files = set()
    for item in ET.parse(project).getroot().iter("Compile"):
        include = item.get("Include")
        if not include:
            continue
        if any(c in include for c in "*?$"):
            raise CoverageError(f"Nonliteral Compile Include: {include}")
        path = (folder / include.replace("\\", "/")).resolve()
        rel = path.relative_to(repo.resolve()).as_posix()
        if rel.startswith(("RoosterControl/", "EggsInWild/", "LetMeHatch/", "NestCore/")):
            if not path.is_file() or path.suffix != ".cs":
                raise CoverageError(f"Missing production source: {rel}")
            files.add(rel)
    if SUITES[suite][1] not in files:
        raise CoverageError(f"Production inventory missing anchor: {suite}")
    return files


def map_filename(filename: str, sources: list[str], allowed: set[str]) -> str | None:
    # Cobertura can report absolute paths or paths relative to its <sources>.
    # Match complete repository-relative paths, never arbitrary basenames.
    filename = filename.replace("\\", "/")
    if ".." in filename.split("/"):
        raise CoverageError(f"Unsafe coverage filename: {filename}")
    candidates = [filename] + [s.replace("\\", "/").rstrip("/") + "/" + filename for s in sources]
    matches = {p for p in allowed if any(c.casefold() == p.casefold() or c.casefold().endswith("/" + p.casefold()) for c in candidates)}
    if len(matches) > 1:
        raise CoverageError(f"Ambiguous coverage filename: {filename}")
    return next(iter(matches), None)


def inspect_coverage(path: Path, allowed: set[str], anchor: str) -> dict:
    if not path.is_file() or path.is_symlink() or not 32 <= path.stat().st_size <= 64 * 1024 * 1024:
        raise CoverageError(f"Missing or unsafe coverage report: {path}")
    root = ET.parse(path).getroot()
    if root.tag != "coverage":
        raise CoverageError("Not a Cobertura coverage document")
    sources = [n.text.strip() for n in root.findall("./sources/source") if n.text and n.text.strip()]
    files: dict[str, dict[int, int]] = {}
    for cls in root.findall("./packages/package/classes/class"):
        filename = cls.get("filename", "")
        if not filename:
            raise CoverageError("Missing Cobertura class filename")
        mapped = map_filename(filename, sources, allowed)
        if mapped is None:
            continue
        lines = files.setdefault(mapped, {})
        for line in cls.findall("./lines/line"):
            try:
                number, hits = int(line.attrib["number"]), int(line.attrib["hits"])
            except (KeyError, ValueError) as exc:
                raise CoverageError("Invalid Cobertura line record") from exc
            if number <= 0 or hits < 0:
                raise CoverageError("Invalid Cobertura line number or hit count")
            lines[number] = max(lines.get(number, 0), hits)
    if not any(h > 0 for h in files.get(anchor, {}).values()):
        raise CoverageError(f"Expected production code was not covered: {anchor}")
    rows = {f: {"covered": sum(h > 0 for h in lines.values()), "valid": len(lines)}
            for f, lines in sorted(files.items()) if lines}
    covered = sum(r["covered"] for r in rows.values())
    valid = sum(r["valid"] for r in rows.values())
    if not 0 < covered <= valid:
        raise CoverageError("No valid production line coverage")
    return {"covered": covered, "valid": valid, "percent": round(covered * 100 / valid, 2),
            "files": rows, "unreported_sources": sorted(allowed - rows.keys()),
            "sha256": sha256(path)}


def select_report(folder: Path) -> Path:
    # VSTest retains the original attachment and may copy it into the TRX
    # attachment tree. Accept only byte-identical copies of one report.
    reports = sorted(folder.rglob("*.cobertura.xml"))
    if not reports:
        raise CoverageError("No Cobertura report was produced")
    for report in reports:
        if not report.is_file() or report.is_symlink() or not 32 <= report.stat().st_size <= 64 * 1024 * 1024:
            raise CoverageError(f"Missing or unsafe coverage report: {report}")
    hashes = {sha256(report) for report in reports}
    if len(hashes) != 1:
        raise CoverageError(f"Conflicting Cobertura reports: {len(hashes)} different digests")
    return reports[0]


def verify_suite(repo: Path, results: Path, suite: str) -> dict:
    minimum, anchor = SUITES[suite]
    lock = repo / "Tests" / suite / "packages.lock.json"
    packages = json.loads(lock.read_text(encoding="utf-8"))["dependencies"]["net6.0"]
    collector = packages["Microsoft.CodeCoverage"]
    if collector["resolved"] != COLLECTOR or not collector.get("contentHash"):
        raise CoverageError("Collector is not the expected committed locked version")
    folder = results / suite
    report = select_report(folder)
    trx = folder / "tests.trx"
    coverage = inspect_coverage(report, production_files(repo, suite), anchor)
    require_ui_coverage(coverage, suite)
    return {
        "tests": inspect_trx(trx, minimum),
        "trx_sha256": sha256(trx),
        "lock_sha256": sha256(lock),
        "coverage": coverage,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--results", type=Path, required=True)
    parser.add_argument("--host", choices=("ubuntu-24.04", "windows-2022"), required=True)
    parser.add_argument("--source", required=True)
    args = parser.parse_args()
    try:
        if not re.fullmatch("[0-9a-f]{40}", args.source):
            raise CoverageError("Invalid source commit")
        suites = {suite: verify_suite(args.repo, args.results, suite) for suite in SUITES}
        receipt = {"schema": 1, "source": args.source, "host": args.host,
                   "collector": COLLECTOR, "suites": suites}
        out = args.results / "coverage-summary.json"
        out.write_text(json.dumps(receipt, sort_keys=True, indent=2) + "\n", encoding="utf-8")
        for suite, result in suites.items():
            cov = result["coverage"]
            print(f"{suite}: {result['tests']['passed']} tests; {cov['covered']}/{cov['valid']} production lines ({cov['percent']}%)")
        print("B07_PORTABLE_COVERAGE_PASS")
    except (OSError, ValueError, KeyError, ET.ParseError, TrxError) as exc:
        parser.exit(1, f"B07_PORTABLE_COVERAGE_FAIL: {exc}\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
