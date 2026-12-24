#!/usr/bin/env python3
"""Private B32 compile, metadata and package qualification. Never deploy or publish."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import platform
import re
import shutil
import subprocess
import tempfile
import zipfile

from verify_asset_inventory import verify as verify_assets
from verify_dotnet_trx import inspect_trx

ROOT = Path(__file__).resolve().parents[1]
MODS = ("NestCore", "EggsInWild", "LetMeHatch", "RoosterControl")
CONFIGS = ("Debug", "Release", "Dev")
DEV_TYPES = {
    "EggsInWild": ("EggsInWild.Infrastructure.Integrations.Gmcm.Pages.Debug.DebugPages",),
}
DEV_METHODS = {
    "NestCore": ("Mikew.NestCore.Integrations.StardewUI.Dsl.StardewUiHost::EnableHotReloading",
                 "Mikew.NestCore.Integrations.StardewUI.Dsl.StardewUiHost::EnableHotReloadingWithSourceSync",
                 "Mikew.NestCore.Integrations.StardewUI.StardewUiIntegration::EnableHotReloading",
                 "Mikew.NestCore.Integrations.StardewUI.StardewUiIntegration::get_SupportsHotReload",
                 "StardewUI.Framework.ViewEngineExtensions::EnableHotReloadingWithSourceSync"),
    "LetMeHatch": ("LetMeHatch.Infrastructure.Commands.LmhConsoleCommands::HandleDebug",),
    "RoosterControl": ("RoosterControl.Application.RoosterCoordinator::ParseDebugArgs",),
}
GAME_REFS = ("Stardew Valley.dll", "StardewValley.GameData.dll", "xTile.dll",
             "MonoGame.Framework.dll", "StardewModdingAPI.dll",
             "smapi-internal/0Harmony.dll", "smapi-internal/SMAPI.Toolkit.dll",
             "smapi-internal/SMAPI.Toolkit.CoreInterfaces.dll")


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def digest(data):
    return hashlib.sha256(data).hexdigest()


def git(root, *args):
    return subprocess.check_output(["git", "-C", str(root), *args], text=True).strip()


def files(root, folder):
    return {p.relative_to(root).as_posix(): p for p in sorted((root / folder).rglob("*")) if p.is_file()}


def inventory(root, mod, config):
    if mod not in MODS or config not in CONFIGS:
        raise ValueError("Unknown build configuration or mod")
    base = root / mod
    shipped = {"manifest.json": base / "manifest.json", **files(base, "i18n"), **files(base, "assets")}
    data = files(base, "ModData" if mod == "EggsInWild" else "data")
    if config == "Dev":
        shipped.update(data)
        embedded = {}
        resources = {}
    else:
        if mod == "EggsInWild":
            data.update({k: v for k, v in shipped.items() if k.startswith("assets/") and k.endswith(".json")})
            shipped = {k: v for k, v in shipped.items() if k not in data}
        embedded = {k: digest(v.read_bytes().decode("utf-8-sig").encode("utf-8"))
                    for k, v in data.items() if k.endswith(".json")}
        resources = {"LMH.Integration/" + k.removeprefix("data/Integrations/"): sha(v)
                     for k, v in data.items() if mod == "LetMeHatch" and
                     k.startswith("data/Integrations/") and k.endswith(".png")}
    if len({k.casefold() for k in shipped}) != len(shipped):
        raise ValueError(f"Case-colliding shipped paths: {mod}")
    for key, path in shipped.items():
        if path.is_symlink() or not path.is_file() or path.suffix.lower() in (".dll", ".exe", ".so", ".dylib"):
            raise ValueError(f"Unsafe shipped source: {mod}/{key}")
    return {"shipped": {k: sha(v) for k, v in shipped.items()}, "embedded": embedded, "resources": resources}


class QualificationFailure(ValueError):
    """Structured, safe evidence about a known qualification refusal."""
    def __init__(self, code, message, **details):
        super().__init__(message)
        self.code = code
        self.details = details


def differences(expected, actual):
    return {"missing": sorted(set(expected) - set(actual))[:40],
            "changed": sorted(name for name in set(expected) & set(actual)
                              if expected[name] != actual[name])[:40],
            "unexpected_count": len(set(actual) - set(expected))}


def integration_resources(resources):
    # Match BreedingDataLoader's runtime identity policy. Windows MSBuild may
    # preserve backslashes in RecursiveDir metadata; normalize before comparing
    # exact resource names AND bytes. Never collapse ambiguous duplicate names.
    result = {}
    for raw_name, value in resources.items():
        name = raw_name.replace("\\", "/")
        if not name.startswith("LMH.Integration/"):
            continue
        if name in result:
            raise QualificationFailure("RESOURCE_CANONICAL_COLLISION", "Duplicate canonical integration resource", resource=name)
        result[name] = value
    return result


def check_metadata(meta, dll, mod, config, expected):
    if meta["Name"] != mod or meta["Sha256"] != sha(dll):
        raise QualificationFailure("ASSEMBLY_IDENTITY", f"Assembly identity mismatch: {mod}")
    if meta["EmbeddedText"] != expected["embedded"]:
        raise QualificationFailure("EMBEDDED_JSON", f"Embedded JSON differs from source: {mod}/{config}",
                                   **differences(expected["embedded"], meta["EmbeddedText"]))
    resources = integration_resources(meta["Resources"])
    if resources != expected["resources"]:
        raise QualificationFailure("EMBEDDED_TEXTURES", f"Embedded integration textures differ from source: {mod}/{config}",
                                   **differences(expected["resources"], resources))
    for field, symbols in (("Types", DEV_TYPES.get(mod, ())), ("Methods", DEV_METHODS.get(mod, ()))):
        for symbol in symbols:
            if (symbol in meta[field]) != (config == "Dev"):
                raise QualificationFailure("DEV_SYMBOL", f"Dev-only symbol mismatch: {mod}/{config}/{symbol}",
                                           symbol=symbol)


def package(root, mod, config, output, destination, meta):
    expected = inventory(root, mod, config)
    dll = output / (mod + ".dll")
    check_metadata(meta, dll, mod, config, expected)
    # Match every shipped byte to actual MSBuild output, never substitute source files.
    # Dependencies supplied by the game/SMAPI and the separate NestCore mod are not distributed.
    entries = {**expected["shipped"], dll.name: sha(dll)}
    disk = {p.relative_to(output).as_posix(): p for p in output.rglob("*") if p.is_file()}
    for name, value in entries.items():
        path = disk.get(name)
        if not path or path.is_symlink() or sha(path) != value:
            raise QualificationFailure("PACKAGE_OUTPUT", f"Missing, wrong-case or changed build output: {mod}/{config}/{name}", file=name)
    omitted = set(disk) - set(entries)
    leaked = omitted & (set(expected["embedded"]) | {
        "data/Integrations/" + name.removeprefix("LMH.Integration/") for name in expected["resources"]})
    if leaked:
        raise QualificationFailure("PACKAGE_EDITABLE_LEAK", f"Non-Dev editable files leaked into build output: {sorted(leaked)}", files=sorted(leaked)[:40])
    # Audit the actual deterministic private candidate ZIP after writing it.
    with zipfile.ZipFile(destination, "x", compression=zipfile.ZIP_DEFLATED) as archive:
        for name in sorted(entries):
            item = zipfile.ZipInfo(f"{mod}/{name}", date_time=(1980, 1, 1, 0, 0, 0))
            item.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(item, disk[name].read_bytes())
    with zipfile.ZipFile(destination) as archive:
        actual = {item.filename: digest(archive.read(item)) for item in archive.infolist()}
        wanted = {f"{mod}/{name}": value for name, value in entries.items()}
        if len(archive.infolist()) != len(actual) or actual != wanted:
            raise QualificationFailure("PACKAGE_ZIP_INVENTORY", "Candidate ZIP inventory/hash mismatch")
    # Non-public evidence; omitted raw copy-local files are not shipping inputs.
    return {"archive": destination.name, "sha256": sha(destination), "entries": entries,
            "omitted_build_files": sorted(omitted), "metadata": meta}


def preflight(game):
    blockers = []
    dotnet = shutil.which("dotnet")
    sdk, runtimes = "", ""
    if dotnet:
        try:
            sdk = subprocess.check_output([dotnet, "--version"], cwd=ROOT, text=True, stderr=subprocess.STDOUT).strip()
            runtimes = subprocess.check_output([dotnet, "--list-runtimes"], text=True).strip()
        except subprocess.CalledProcessError as exc:
            blockers.append(f"SDK probe failed (exit {exc.returncode})")
        if not re.fullmatch(r"10\.0\.\d+", sdk):
            blockers.append("Repository SDK 10.0 policy not satisfied")
        if not re.search(r"(?m)^Microsoft\.NETCore\.App 6\.", runtimes):
            blockers.append("net6 runtime unavailable")
    else:
        blockers.append("dotnet SDK executable unavailable")
    refs = {}
    if game is None or not game.is_dir():
        blockers.append("Specify a private compatible Stardew Valley/SMAPI installation with --game-path")
    else:
        for name in GAME_REFS:
            path = game / name
            if not path.is_file() or path.stat().st_size < 128:
                blockers.append(f"Missing game/SMAPI reference: {name}")
            else:
                refs[name] = sha(path)
    return {"sdk": sdk, "runtimes": runtimes, "references": refs,
            "host": platform.platform(), "blockers": blockers}


def run_logged(command, cwd, log):
    with log.open("x", encoding="utf-8") as stream:
        result = subprocess.run(command, cwd=cwd, stdout=stream, stderr=subprocess.STDOUT, timeout=600)
    if result.returncode:
        raise QualificationFailure("COMMAND_FAILED", f"Command failed ({result.returncode}); see {log.name}", exit_code=result.returncode)


def failure_record(phase, exc):
    record = {"phase": phase, "code": "UNCLASSIFIED", "exception_type": type(exc).__name__}
    if isinstance(exc, QualificationFailure):
        record.update(code=exc.code, details=exc.details)
    elif isinstance(exc, subprocess.TimeoutExpired):
        record["code"] = "TIMEOUT"
    elif phase == "linked-test-evidence":
        record["code"] = "LINKED_TEST_EVIDENCE"
    return record


def write_receipt(folder, receipt):
    (folder / "build-receipt.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")


def build(game, folder):
    if game is None:
        raise ValueError("Private --game-path required")
    if folder.is_relative_to(ROOT) or folder.is_relative_to(game) or game.is_relative_to(folder):
        raise ValueError("Use a fresh private output directory outside the source and game directories")
    if git(ROOT, "status", "--porcelain", "--untracked-files=no"):
        raise ValueError("Tracked checkout is dirty; commit/review changes first")
    env = preflight(game)
    if env["blockers"]:
        raise ValueError("; ".join(env["blockers"]))
    folder.mkdir(parents=True, exist_ok=False)
    head, tree = git(ROOT, "rev-parse", "HEAD"), git(ROOT, "rev-parse", "HEAD^{tree}")
    receipt = {"status": "PENDING_OR_FAILED", "head": head, "tree": tree, "environment": env,
               "builds": {}, "game_linked_tests": {}, "failures": {}, "game_runtime": "NOT_RUN"}
    write_receipt(folder, receipt)
    dotnet = shutil.which("dotnet")
    flags = [f"-p:GamePath={game}", "-p:EnableModDeploy=false", "-p:EnableModZip=false"]
    try:
        # Build from exact clean Git bytes, preserving the operator's checkout and game.
        with tempfile.TemporaryDirectory(prefix="b32-source-") as tmp:
            work = Path(tmp) / "src"
            subprocess.run(["git", "-C", str(ROOT), "worktree", "add", "--detach", str(work), head], check=True)
            try:
                verify_assets(work)
                tool = work / "tools/B32AssemblyAudit/B32AssemblyAudit.csproj"
                run_logged([dotnet, "build", str(tool), "-c", "Release"], work, folder / "metadata-tool.log")
                inspector = tool.parent / "bin/Release/net6.0/B32AssemblyAudit.dll"
                for config in CONFIGS:
                    for mod in MODS:
                        target = work / mod / f"{mod}.csproj"
                        key = f"{config}-{mod}"
                        log = folder / f"{key}.log"
                        phase = "compile"
                        try:
                            run_logged([dotnet, "build", str(target), "-c", config, *flags], work, log)
                            phase = "metadata"
                            output = target.parent / "bin" / config / "net6.0"
                            meta = json.loads(subprocess.check_output([dotnet, str(inspector), str(output / (mod + ".dll"))], cwd=work))
                            phase = "package"
                            receipt["builds"][key] = {"log_sha256": sha(log), **package(
                                work, mod, config, output, folder / f"{key}.zip", meta)}
                        except (ValueError, OSError, KeyError, subprocess.SubprocessError) as exc:
                            receipt["failures"][key] = failure_record(phase, exc)
                        write_receipt(folder, receipt)
                # Run actual game-reference tests separately, not as a substitute for live SMAPI.
                for project in sorted((work / "Tests").glob("*/*.csproj")):
                    name = project.stem
                    if ".Portable." in name or name in ("RoosterControl.PureTests", "EggsInWild.AnimalNotes.Tests"):
                        continue
                    result = folder / f"{name}.trx"
                    log = folder / f"{name}.log"
                    phase = "linked-test"
                    try:
                        run_logged([dotnet, "test", str(project), "-c", "Release", *flags,
                                    "--logger", "console;verbosity=normal",
                                    "--logger", f"trx;LogFileName={result.name}", "--results-directory", str(folder)], work, log)
                        phase = "linked-test-evidence"
                        receipt["game_linked_tests"][name] = {
                            **inspect_trx(result), "trx_sha256": sha(result), "log_sha256": sha(log)}
                    except (ValueError, OSError, KeyError, subprocess.SubprocessError) as exc:
                        receipt["failures"][name] = failure_record(phase, exc)
                    write_receipt(folder, receipt)
            finally:
                # Only remove the isolated worktree created above.
                subprocess.run(["git", "-C", str(ROOT), "worktree", "remove", "--force", str(work)], check=True)
        if preflight(game)["references"] != env["references"]:
            raise ValueError("Game reference bytes changed during build")
        if receipt["failures"]:
            raise QualificationFailure("TARGET_FAILURES", "One or more qualification targets failed")
        receipt["status"] = "BUILD_PACKAGE_AND_LINKED_TESTS_PASS"
    except Exception as exc:
        if not receipt["failures"]:
            receipt["failures"]["qualification"] = failure_record("setup-or-finalize", exc)
        receipt["error"] = str(exc)
        raise
    finally:
        write_receipt(folder, receipt)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("inventory", "preflight", "build"))
    parser.add_argument("--game-path", type=Path)
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    game = args.game_path.resolve() if args.game_path else None
    try:
        if args.mode == "inventory":
            print(json.dumps({"assets": verify_assets(), "mod_inventory": {
                f"{config}-{mod}": inventory(ROOT, mod, config) for config in CONFIGS for mod in MODS}}, indent=2))
        elif args.mode == "preflight":
            result = preflight(game)
            print(json.dumps(result, indent=2))
            return int(bool(result["blockers"]))
        else:
            if not args.output:
                raise ValueError("Private --output required for build")
            build(game, args.output.resolve())
        return 0
    except (ValueError, OSError, KeyError, subprocess.SubprocessError) as exc:
        parser.exit(1, f"B32 qualification not passed: {exc}\n")


if __name__ == "__main__":
    raise SystemExit(main())
