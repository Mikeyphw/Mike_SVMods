#!/usr/bin/env python3
"""R2 source-placement checks; not a C# compiler or a substitute for --build."""
from __future__ import annotations

import argparse
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
import re
import subprocess
import sys


class VerificationError(ValueError):
    pass


def require(condition, message):
    if not condition:
        raise VerificationError(message)


# Mask non-code while preserving offsets/newlines. Recognize regular,
# verbatim, interpolated and raw C# strings, chars and comments.
def mask(source):
    n = len(source)

    def comment(i):
        if source.startswith("//", i):
            end = source.find("\n", i)
            return n if end < 0 else end
        if source.startswith("/*", i):
            end = source.find("*/", i + 2)
            require(end >= 0, "unterminated block comment")
            return end + 2
        return None

    def literal(i):
        m = re.match(r'(?P<d>\$*)(?P<q>"{3,})', source[i:])
        if m:
            end = source.find(m["q"], i + len(m[0]))
            require(end >= 0, "unterminated raw string")
            return end + len(m["q"])
        m = re.match(r'(?P<p>\$@|@\$|\$|@)?(?P<q>["\'])', source[i:])
        if not m:
            return None
        prefix = m["p"] or ""
        quote = m["q"]
        j = i + len(m[0])
        while j < n:
            if source[j] == quote:
                if "@" in prefix and source.startswith(quote * 2, j):
                    j += 2
                    continue
                return j + 1
            if source[j] == "\\" and "@" not in prefix:
                j += 2
            elif "$" in prefix and source.startswith("{{", j):
                j += 2
            elif "$" in prefix and source[j] == "{":
                j += 1
                level = 1
                while j < n and level:
                    end = comment(j) or literal(j)
                    if end is not None:
                        j = end
                        continue
                    level += (source[j] == "{") - (source[j] == "}")
                    j += 1
                require(level == 0, "unterminated interpolation")
            else:
                j += 1
        raise VerificationError("unterminated string or character literal")

    result = list(source)
    i = 0
    while i < n:
        end = comment(i)
        is_literal = end is None
        if is_literal:
            end = literal(i)
        if end is None:
            i += 1
            continue
        result[i:end] = ['\n' if c == '\n' else ' ' for c in source[i:end]]
        if is_literal:
            result[i] = '~'  # an opaque expression token, not a declaration
        i = end
    return "".join(result)


TYPE = re.compile(r'\b(record\s+(?:class|struct)|class|record|struct|interface|enum)\s+([A-Za-z_]\w*)\b')
NAMESPACE = re.compile(r'\bnamespace\s+([\w.]+)\s*[;{]')
MODIFIERS = r'(?:public|private|internal|protected|static|async|virtual|override|sealed|new|unsafe|extern|partial|readonly)'
METHOD = re.compile(
    r'(?m)^[ \t]*(?:public|private|internal|protected)\s+'
    r'(?:(?:' + MODIFIERS + r')\s+)*'
    r'(?:\([^{};=]*?\)|[\w@.<>?,\[\]\s]+?)\s+'
    r'(?P<name>[A-Za-z_]\w*)\s*(?:<[^;{}()]+>)?\s*\('
)


@dataclass(frozen=True)
class TypeDecl:
    kind: str
    name: str
    namespace: str
    start: int
    open: int | None
    end: int
    modifiers: frozenset[str]


def strip_directives(code):
    # This is a source-placement check, not a build configuration evaluator.
    # Preserve symbolic branches (including RCTRL_DEV); exclude literal-dead
    # branches, which cannot be evidence of a real implementation.
    stack = []
    result = []
    active = True
    for line in code.splitlines(keepends=True):
        directive = re.match(r"^\s*#(if|elif|else|endif)\b(.*)", line)
        if directive:
            kind, expression = directive[1], directive[2].strip()
            truth = {"true": True, "false": False, "!true": False, "!false": True}.get(expression)
            if kind == "if":
                stack.append((active, truth))
                active = active and truth is not False
            elif kind in ("else", "elif"):
                require(bool(stack), "unmatched preprocessor branch")
                parent, prior = stack[-1]
                if kind == "else":
                    active = parent and prior is not True
                else:
                    active = parent and prior is not True and truth is not False
                    stack[-1] = (parent, True if prior is True or truth is True else
                                 False if prior is False and truth is False else None)
            else:
                require(bool(stack), "unmatched #endif")
                active, _ = stack.pop()
        if active and not re.match(r"^\s*#", line):
            result.append(line)
        else:
            result.append("".join("\n" if c == "\n" else " " for c in line))
    require(not stack, "unterminated preprocessor branch")
    return "".join(result)


class Source:
    def __init__(self, path):
        self.path = path
        require(path.is_file(), f"missing source file: {path}")
        self.code = mask(path.read_text(encoding="utf-8-sig"))
        # Preprocessor directives may contain region markers but cannot be
        # declarations. Keep line positions stable.
        self.code = strip_directives(self.code)
        self.depth = [0] * (len(self.code) + 1)
        self.braces = {}
        stack = []
        for i, c in enumerate(self.code):
            self.depth[i] = len(stack)
            if c == '{':
                stack.append(i)
            elif c == '}':
                require(bool(stack), f"unbalanced braces: {path}")
                self.braces[stack.pop()] = i
        require(not stack, f"unbalanced braces: {path}")
        self.types = []
        namespaces = list(NAMESPACE.finditer(self.code))
        for m in TYPE.finditer(self.code):
            # Generic constraints and record class/struct suffixes are not
            # separate type declarations.
            if m[2] in ("where", "new") or re.search(r'\brecord\s+$', self.code[max(0,m.start()-12):m.start()]):
                continue
            pos = m.end()
            paren = 0
            while pos < len(self.code):
                c = self.code[pos]
                if c == '(':
                    paren += 1
                elif c == ')':
                    paren -= 1
                elif paren == 0 and c in '{;=}':
                    break
                pos += 1
            if pos == len(self.code) or self.code[pos] not in '{;':
                continue
            opening = pos if self.code[pos] == '{' else None
            end = self.braces[opening] if opening is not None else pos
            ns = next((x[1] for x in reversed(namespaces) if x.start() < m.start()), "")
            before = re.search(r'(?:(?:\b' + MODIFIERS + r')\s+)*$', self.code[:m.start()])
            modifiers = frozenset(before[0].split()) if before else frozenset()
            self.types.append(TypeDecl(m[1].split()[0], m[2], ns, m.start(), opening, end, modifiers))

    def declarations(self, owner):
        """Direct method declarations and whether they have a body."""
        if owner.open is None:
            return []
        found = []
        for m in METHOD.finditer(self.code, owner.open + 1, owner.end):
            if self.depth[m.start()] != self.depth[owner.open] + 1:
                continue
            pos = m.end()
            level = 1
            while pos < owner.end and level:
                level += (self.code[pos] == '(') - (self.code[pos] == ')')
                pos += 1
            if level:
                continue
            suffix = self.code[pos:owner.end].lstrip()
            # Reject prototypes, fields, delegates and calls. Support ordinary
            # and expression-bodied implementations.
            if suffix.startswith('{'):
                found.append((m["name"], True))
            elif suffix.startswith('=>') and suffix[2:].lstrip()[:1] not in ('', ';'):
                found.append((m["name"], True))
            elif suffix.startswith(';'):
                found.append((m["name"], False))
        return found


CONFIG = """DebugKnobsConfig DesertTombKnobs DesertTombGenerationKnobs
DesertTombSpawningKnobs DesertTombPopulationKnobs DesertTombLootLuckKnobs
DesertTombBreakablesKnobs SpawningChanceModifiersKnobs WeightingKnobs MonstersKnobs
PharaohKnobs SandiKnobs CrawlerKnobs HurricaneKnobs MatangoKnobs""".split()
WEGG = {"WeggVerifyOptions": "record", "WeggVerifyResult": "record",
        "WeggVerifyStatus": "enum", "WeggVerifyCheck": "record",
        "WeggVerifyReport": "class", "IContentPatcherApiProbe": "interface",
        "WeightRow": "record", "WeightRowSet": "class"}
DUMP = "DumpModel DumpConfigModel DumpFarmerModel DumpRecordModel DumpRecordFarmerModel".split()
DEBUG = "DebugProduceDump DebugProduceCacheStats DebugWeightAnomaly DebugProduceSlotDump DebugResolutionStep".split()
ANIMAL = {
    "Api": "DumpState Repair ForceRecomputeStates",
    "ClientEvents": "GetPeerSyncPayload TryHandleClientNoteFound TryHandleClientQuestCompleted",
    "GameEvents": "OnSaveLoaded OnSaving OnDayStarted OnDayEnding OnWarped HandleLocation",
    "InitAndSave": "ShouldRun EnsureInitialized ValidateSaveData Save GetEligibleAnimalTypes RefreshAnimalsOnFarm GetAnimalsOnFarm IsCoopOrBarn FindNewHatchedAnimals",
    "Reconcile": "ToHashSetDict ReconcileState CreateUniqueToken EnsureUniqueTokens UpdateHomeReferencesFromCurrentAnimals ReconcileExistingNotesInAnimalHouses TryFindAnimalIdInHouse IsJunimoNoteId ExtractAnimalTokenFromNoteId NormalizeFlagsFromWorldState DeduplicatePending",
    "PendingProcessing": "TranslateOrFallback ProcessPending TrySpawnNotes ResolveAnimalHome GetNoteBlockedReason GetQuestBlockedReason GetMailBlockedReason BuildCleanupBlockers ResetPlacementFailures RecordPlacementFailure TryFindPlacementTile",
    "FarmerState": "TryIssueUnlockMailForAllFarmers TrackQuestCompletionsForAllFarmers SafeGetAllFarmers GetOrCreateFarmerState TryAddQuestToFarmer HasCompletedQuest HasReceivedMail HasMailForTomorrow AddMailForTomorrow TryGetDaysToMature CleanupCompleted",
}
# Original region membership recovered from f8c2269 (last source revision with
# the original regions). Names, not empty region markers, are the contract.
ITEMS = """CloneItemsFromGame CloneEggsFromFarmAnimalProducePlan CloneEggsFromGame
GetClonedItems CreateCloneFromBlueprint CreateClonedItemData SetItemDataProperties
HandleDinosaurEgg SetDescriptionAndDisplayName SetPrice GetAnimalPrice GetAlternatePurchasePrice
CalculateItemPrice SetItemDataContextTags GetKeysByValue GetKeyByValueGalaxy
SetItemDataCustomFields ColorTheItem ColorToHex AddClonedItems GetPrice_Egg GetPrice_Milk
GetPrice_Misc GetBaseAnimal GetLargeIncrementValue GetPrice CalculateTargetAnimalCost"""
EGGS = """SetFertilizedEggs GetFertilizedEgg HandleContextTags HandleNonClonedEgg FindColor
GetColorTag SetCustomFields GetColorFromTags CreateEggData ReplaceOriginalItemForClone
SyncEggColors AddFertilizedEggs EditFancyChickensEggs UpdateAnimalData RemoveFancyChickensEggs
EditNewClonedEggs EditNewFertilizedEggs"""
ROOSTER = "LogOncePerDay MaybeLogDailyProduceSummary DebugDumpChosenProduce BuildSlotDump"

PHASES = ("EIW-R2-1", "EIW-R2-2", "EIW-R2-3", "EIW-R2-4",
          "LMH-R2-1", "LMH-R2-2", "RC-R2-1", "RC-R2-2")
CFG = Path("EggsInWild/Infrastructure/Config")
DIAG = Path("EggsInWild/Infrastructure/Diagnostics")
AN = Path("EggsInWild/Application/AnimalNotes")
LMH = Path("LetMeHatch/Cloning")
RC = Path("RoosterControl/Helpers")


def files(root, directory, pattern):
    return {p.relative_to(root): Source(p) for p in sorted((root / directory).glob(pattern))}


def exact_types(root, base, base_name, expected, namespace, scope):
    sources = {p: Source(root / p) for p in set(scope) | {base} | set(expected)}
    base_src = sources[base]
    require([(t.kind, t.name, t.namespace) for t in base_src.types] ==
            [("class", base_name, namespace)], f"{base}: expected only {base_name}")
    for path, spec in expected.items():
        src = sources[path]
        actual = [(t.kind, t.name, t.namespace) for t in src.types]
        require(Counter(actual) == Counter((kind, name, namespace) for name, kind in spec.items()),
                f"{path}: expected exactly {', '.join(spec)}; found {actual}")
        for name in spec:
            locations = [p for p, s in sources.items() for t in s.types
                         if t.name == name and t.namespace == namespace]
            require(locations == [path], f"{name}: expected only in {path}; found {locations}")


def exact_methods(root, directory, base, owner, namespace, destinations, pattern, modifiers):
    sources = files(root, directory, pattern)
    expected_paths = {base} | set(destinations)
    for path in expected_paths:
        require(path in sources, f"missing source file: {path}")
    members = {}
    for path, src in sources.items():
        owners = [t for t in src.types if t.name == owner and t.namespace == namespace
                  and not any(parent.open is not None and parent.open < t.start < parent.end
                              for parent in src.types)]
        if path in expected_paths:
            require(len(owners) == 1 and owners[0].kind == "class" and
                    modifiers <= owners[0].modifiers and owners[0].open is not None,
                    f"{path}: expected {namespace}.{owner} with modifiers {sorted(modifiers)}")
        members[path] = [m for t in owners for m in src.declarations(t)]
    errors = []
    for path, names in destinations.items():
        for name in names.split():
            locations = [(p, body) for p, methods in members.items() for m, body in methods if m == name]
            if locations != [(path, True)]:
                errors.append(f"{name}: expected exactly one implementation in {path}; found " +
                              (", ".join(f"{p} ({'body' if body else 'declaration only'})" for p, body in locations) or "none"))
    require(not errors, "\n".join(errors))


def verify(root, phase):
    if phase == "EIW-R2-1":
        expected = {CFG / "DebugKnobs" / (n + ".cs"): {n: "class"} for n in CONFIG}
        exact_types(root, CFG / "DebugKnobs.cs", "DebugKnobs", expected,
                    "EggsInWild.Infrastructure.Config", files(root, CFG / "DebugKnobs", "*.cs"))
    elif phase == "EIW-R2-2":
        expected = {DIAG / "WeggVerify" / (n + ".cs"): {n: k} for n, k in WEGG.items()}
        exact_types(root, DIAG / "WeggVerifier.cs", "WeggVerifier", expected,
                    "EggsInWild.Infrastructure.Diagnostics", files(root, DIAG / "WeggVerify", "*.cs"))
    elif phase == "EIW-R2-3":
        exact_types(root, AN / "AnimalNotesOrchestrator.cs", "AnimalNotesOrchestrator",
                    {AN / "DumpModels.cs": dict.fromkeys(DUMP, "class")},
                    "EggsInWild.Application.AnimalNotes", files(root, AN, "AnimalNotesOrchestrator*.cs"))
    elif phase == "RC-R2-1":
        exact_types(root, RC / "RoosterControl.cs", "RoosterHelper",
                    {RC / "RoosterDebugModels.cs": dict.fromkeys(DEBUG, "record")},
                    "RoosterControl.Helpers", files(root, RC, "*.cs"))
    elif phase == "EIW-R2-4":
        exact_methods(root, AN, AN / "AnimalNotesOrchestrator.cs", "AnimalNotesOrchestrator",
                      "EggsInWild.Application.AnimalNotes",
                      {AN / f"AnimalNotesOrchestrator.{suffix}.cs": names for suffix, names in ANIMAL.items()},
                      "AnimalNotesOrchestrator*.cs", {"public", "sealed", "partial"})
    elif phase in ("LMH-R2-1", "LMH-R2-2"):
        destinations = {LMH / "ItemManager.Eggs.cs": EGGS}
        if phase == "LMH-R2-2":
            destinations[LMH / "ItemManager.Items.cs"] = ITEMS
        exact_methods(root, LMH, LMH / "ItemManager.cs", "ItemManager", "LetMeHatch.Cloning",
                      destinations, "ItemManager*.cs", {"public", "partial"})
    elif phase == "RC-R2-2":
        exact_methods(root, RC, RC / "RoosterControl.cs", "RoosterHelper", "RoosterControl.Helpers",
                      {RC / "RoosterHelper.Debug.cs": ROOSTER}, "*.cs", {"public", "sealed", "partial"})
    else:
        raise VerificationError(f"unknown phase: {phase}")


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", nargs="?", default=".", type=Path)
    parser.add_argument("--phase", action="append", choices=(*PHASES, "ALL"))
    parser.add_argument("--build", action="store_true", help="run the existing full solution build gate after source checks")
    args = parser.parse_args(argv)
    selected = PHASES if not args.phase or "ALL" in args.phase else dict.fromkeys(args.phase)
    failed = 0
    for phase in selected:
        try:
            verify(args.root, phase)
        except (VerificationError, OSError, UnicodeError) as exc:
            print(f"FAIL {phase}: {exc}", file=sys.stderr)
            failed += 1
        else:
            print(f"PASS {phase}: source placement")
    if failed:
        print(f"R2 source placement: {len(selected)-failed}/{len(selected)} passed; build not run", file=sys.stderr)
        return 1
    print(f"R2 source placement: {len(selected)}/{len(selected)} passed")
    if args.build:
        for project in ("NestCore/NestCore.csproj", "EggsInWild/EggsInWild.csproj",
                        "LetMeHatch/LetMeHatch.csproj", "RoosterControl/RoosterControl.csproj",
                        "Mike_SVMods.sln"):
            try:
                subprocess.run(["dotnet", "build", project], cwd=args.root, check=True)
            except (OSError, subprocess.CalledProcessError) as exc:
                print(f"FAIL build: {exc}", file=sys.stderr)
                return 1
        print("PASS full build gate")
    else:
        print("Build not requested; source placement only")
    return 0


if __name__ == "__main__":
    sys.exit(main())
