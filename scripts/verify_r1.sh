#!/usr/bin/env bash
set -euo pipefail

ROOT="${1:-.}"

cd "$ROOT"

fail() {
  echo "❌ $1" >&2
  exit 1
}

pass() {
  echo "✅ $1"
}

# rg exit 1 means no matches; any other nonzero status is a tool error.
search() {
  local status=0
  rg -n "$@" || status=$?
  if (( status > 1 )); then
    echo "rg failed ($status)" >&2
    return "$status"
  fi
}

expect_zero_matches() {
  local name="$1" pattern="$2" output
  shift 2
  output="$(search "$pattern" "$@")" || fail "$name: search failed"
  [[ -z "$output" ]] || { echo "$output"; fail "$name"; }
  pass "$name"
}

expect_some_matches() {
  local name="$1" pattern="$2" output
  shift 2
  output="$(search "$pattern" "$@")" || fail "$name: search failed"
  [[ -n "$output" ]] || fail "$name"
  pass "$name"
}

expect_file_exists() {
  local path="$1"
  [[ -f "$path" ]] || fail "Expected file to exist: $path"
  pass "File exists: $path"
}

expect_file_absent() {
  local path="$1"
  [[ ! -e "$path" ]] || fail "Expected path to be absent: $path"
  pass "Path absent: $path"
}

echo "== R1 verification runner =="

# -----------------------------
# R1B — LetMeHatch normalization
# -----------------------------
echo
echo "== R1B: LetMeHatch =="

expect_zero_matches \
  "R1B old static page ids removed" \
  '"(editsEggList|editsBirthText|editsCloneEggs|eggPalette|eggColorOverrides|breedingPacks|itemMappings|itemMappingsEgg|itemMappingsMilk|itemMappingsMisc)"' \
  LetMeHatch

expect_zero_matches \
  "R1B old optionId literals removed" \
  'optionId:\s*"(EditEggListByName|EditBirthText|AlternateBirthText|CloneVanillaEggs|CloneMachineRules|UseDynamicCloneTextures|DinoEggsAsArtifact|OnlyFertilizedEggs|ColorMilk|ExclusiveRabbitWool|ChangeEggColors|DynamicCloneTintMode|LinkAnimalColorToEggs|BreedingSystemEnabled|DeterministicBreedingRng|DailyLuckBonus|StabilizeFarmAnimalsAssetOrder|ShowEdits|ShowAnimalKeys|VerboseLogging|TestingLogging)"' \
  LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs

expect_zero_matches \
  "R1B old manual GMCM text keys removed from C#" \
  'config\.(ApplyDailyBoost|NormalEggChance|LargeEggChance|FertilizedEggChance|EnableMale|AddAsAlternatePurchase|MaleChance|BoostByMale)\.' \
  LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs

expect_zero_matches \
  "R1B deleted legacy page keys removed from i18n" \
  'config\.page\.(BirthText|CloneEggs|EggColors|EggList|EggsEnabled|ManageChosenColors|eggRelations)\.name' \
  LetMeHatch/i18n/default.json LetMeHatch/i18n/pt-br.json

expect_some_matches \
  "R1B canonical new page keys exist" \
  '"config\.page\.(edits\.eggList|edits\.birthText|edits\.cloneEggs|colors\.eggPalette|colors\.eggColorOverrides|advanced\.itemMappings|advanced\.itemMappings\.egg|advanced\.itemMappings\.milk|advanced\.itemMappings\.misc)\.name"' \
  LetMeHatch/i18n/default.json LetMeHatch/i18n/pt-br.json

expect_some_matches \
  "R1B canonical new option ids exist" \
  'optionId:\s*"(general\.editEggListByName|general\.editBirthText|general\.alternateBirthText|cloning\.cloneVanillaEggs|cloning\.cloneMachineRules|cloning\.useDynamicCloneTextures|cloning\.dinoEggAsArtifact|cloning\.onlyFertilizedEggs|cloning\.colorClonedMilk|cloning\.exclusiveRabbitWool|colors\.changeEggColors|colors\.dynamicCloneTintMode|colors\.linkAnimalColorToEgg|breeding\.systemEnabled|breeding\.deterministicRng|breeding\.dailyLuckBonus|advanced\.stabilizeFarmAnimalsAssetOrder|debug\.showEdits|debug\.showAnimalKeys|debug\.verboseLogging|debug\.testingLogging)"' \
  LetMeHatch/Integrations/Gmcm/LmhGmcmMenu.cs

# -----------------------------
# R1C — RoosterControl prune
# -----------------------------
echo
echo "== R1C: RoosterControl =="

expect_zero_matches \
  "R1C no legacy GMCM alias prefixes remain in RoosterControl C#" \
  'config\.(Bool|Number|Text|Page|Section)\.' \
  RoosterControl -g'*.cs'

expect_zero_matches \
  "R1C no legacy GMCM alias prefixes remain in RoosterControl i18n" \
  '"config\.(Bool|Number|Text)\.' \
  RoosterControl/i18n/default.json RoosterControl/i18n/pt-br.json

expect_some_matches \
  "R1C canonical lowercase GMCM keys still exist in RoosterControl i18n" \
  '"config\.(page|section|text|value|paragraph)\.' \
  RoosterControl/i18n/default.json RoosterControl/i18n/pt-br.json

# -----------------------------
# R1D — EggsInWild verification
# -----------------------------
echo
echo "== R1D: EggsInWild =="

expect_file_exists "EggsInWild/i18n/default.json"
# New locales are allowed; B11 locale parity governs their contents.
expect_file_absent "EggsInWild/ModEntry.Gmcm.WildAnimals.cs"

expect_zero_matches \
  "R1D no legacy GMCM alias prefixes anywhere in EggsInWild" \
  'config\.(Bool|Number|Text|Page|Section)\.' \
  EggsInWild

expect_zero_matches \
  "R1D no PascalCase GMCM option ids in EggsInWild" \
  'optionId:\s*"[A-Z]' \
  EggsInWild/Infrastructure/Integrations/Gmcm EggsInWild/ModEntry.Gmcm.cs

expect_zero_matches \
  "R1D no PascalCase GMCM page/link ids in EggsInWild" \
  '\b(Page|Link|Links)\(\s*"[A-Z]' \
  EggsInWild/Infrastructure/Integrations/Gmcm EggsInWild/ModEntry.Gmcm.cs

expect_zero_matches \
  "R1D no fake-bool button pattern remains in EggsInWild" \
  'getValue:\s*\(\)\s*=>\s*false' \
  EggsInWild/Infrastructure/Integrations/Gmcm -g'*.cs'

# Named inventory replaces the obsolete pre-consolidation occurrence counts.
python3 scripts/verify_r1_eiw.py .

# -----------------------------
# R1E — final repo validation
# -----------------------------
echo
echo "== R1E: final repo validation =="

expect_some_matches \
  "R1E NestCore docs include GMCM normalization section title" \
  'GMCM id and i18n normalization' \
  NestCore/GMCM_BUILDER.md

expect_some_matches \
  "R1E NestCore docs mention dotted lowerCamel" \
  'dotted lowerCamel' \
  NestCore/GMCM_BUILDER.md

expect_some_matches \
  "R1E NestCore docs mention avoiding PascalCase GMCM ids" \
  'Avoid PascalCase GMCM ids' \
  NestCore/GMCM_BUILDER.md

pass "All R1 verification gates passed"

echo
echo "Next build gate:"
echo "  dotnet build NestCore/NestCore.csproj"
echo "  dotnet build RoosterControl/RoosterControl.csproj"
echo "  dotnet build LetMeHatch/LetMeHatch.csproj"
echo "  dotnet build EggsInWild/EggsInWild.csproj"
echo "  dotnet build Mike_SVMods.sln"

