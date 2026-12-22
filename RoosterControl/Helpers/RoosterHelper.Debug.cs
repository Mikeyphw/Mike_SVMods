using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using Mikew.NestCore.Framework.Random;
using RoosterControl.Application.Catalogs;
using RoosterControl.Application.FarmAnimals;
using RoosterControl.Application.Planning;
using RoosterControl.Application.Produces;
using RoosterControl.Constants;
using RoosterControl.Enums;
using RoosterControl.Framework.Config;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.GameData.FarmAnimals;

using LuckyTypes = Mikew.NestCore.EnumsAndStrings.Enums.LuckyTypes;

namespace RoosterControl.Helpers;

public sealed partial class RoosterHelper
{
    private void LogOncePerDay(int day, string key, string message, LogLevel level)
    {
        var fullKey = $"{day}|{key}";
        if (!_dailyOnceKeys.Add(fullKey))
            return;

        _monitor.Log(message, level);
    }

    private void MaybeLogDailyProduceSummary(RoosterData rooster, int day)
    {
        if (!Config.General.EnableDebug)
            return;

        if (!rooster.AllProduces.TryGetValue(ProduceTypeEntries.Produce, out var produce))
            return;

        if (!rooster.AllProduces.TryGetValue(ProduceTypeEntries.Deluxe, out var deluxe))
            return;

        var chosenProduce = produce[ProduceEntries.Chosen];
        var chosenDeluxe = deluxe[ProduceEntries.Chosen];

        _ = chosenProduce.TryGetValue(RoosterItemDataEntries.Name, out var cpName);
        _ = chosenProduce.TryGetValue(RoosterItemDataEntries.Probability, out var cpWeight);

        _ = chosenDeluxe.TryGetValue(RoosterItemDataEntries.Name, out var cdName);
        _ = chosenDeluxe.TryGetValue(RoosterItemDataEntries.Probability, out var cdWeight);

        var sumProduce = SumWeights(produce);
        var sumDeluxe = SumWeights(deluxe);

        LogOncePerDay(
            day,
            $"produceSummary|{rooster.RoosterType}",
            $"[produce] {rooster.RoosterType}: chosen={cpName} (w {cpWeight}), deluxe={cdName} (w {cdWeight}); tableSums produce={sumProduce}, deluxe={sumDeluxe}",
            LogLevel.Trace
        );
    }

#if RCTRL_DEV
    public string DebugDumpChosenProduce(
        RoosterType roosterType,
        int? dayOverride = null,
        string? locationNameOverride = null,
        string? buildingTypeOverride = null,
        int? seedOverride = null,
        bool full = false,
        bool json = false
    )
    {
        if (!Roosters.TryGetValue(roosterType, out var rooster))
            return $"[ra_debug_produce] Unknown rooster type: {roosterType}";

        if (!Config.Roosters.TryGetValue(roosterType, out var settings) || settings is null)
            return $"[ra_debug_produce] Missing config settings for rooster type: {roosterType}";

        var buildingType = !string.IsNullOrWhiteSpace(buildingTypeOverride)
            ? buildingTypeOverride!
            : rooster.BuildingRequired.ToString();

        var seedCtx = RoosterSeedPolicy.BuildContext(
            roosterType: rooster.RoosterType,
            farmAnimalName: rooster.FarmAnimalName ?? string.Empty,
            buildingType: buildingType,
            dayOverride: dayOverride,
            locationNameOverride: locationNameOverride,
            seedOverride: seedOverride
        );


        var reproHash = RoosterSeedPolicy.ComputeReproHash("produce", seedCtx);
        var anomalies = new List<DebugWeightAnomaly>();

        static void AddWeightAnomaly(
            List<DebugWeightAnomaly> list,
            string channel,
            DebugProduceSlotDump slotDump,
            string reason
        )
        {
            if (slotDump.RawWeight != slotDump.Weight)
            {
                list.Add(new DebugWeightAnomaly(
                    Channel: channel,
                    SlotOrdinal: slotDump.SlotOrdinal,
                    Slot: slotDump.Slot,
                    RawWeight: slotDump.RawWeight,
                    SanitizedWeight: slotDump.Weight,
                    Reason: reason
                ));
            }
        }

        var produceSeed = RoosterSeedKey.ForChosenProduce(seedCtx, ProduceTypeEntries.Produce);
        var deluxeSeed = RoosterSeedKey.ForChosenProduce(seedCtx, ProduceTypeEntries.Deluxe);

        var produceRoll = RollChosenSlot(settings.ProduceEntries, new SeededRandomProvider(produceSeed));
        var deluxeRoll = RollChosenSlot(settings.DeluxeProduceEntries, new SeededRandomProvider(deluxeSeed));

        var produceChosen = BuildSlotDump(seedCtx, ProduceTypeEntries.Produce, produceRoll);
        var deluxeChosen = BuildSlotDump(seedCtx, ProduceTypeEntries.Deluxe, deluxeRoll);
        var produceCandidates = full ? BuildCandidates(seedCtx, ProduceTypeEntries.Produce, settings.ProduceEntries) : null;
        var deluxeCandidates = full ? BuildCandidates(seedCtx, ProduceTypeEntries.Deluxe, settings.DeluxeProduceEntries) : null;

        // Audit chosen weights (always) and candidates (when --full).
        AddWeightAnomaly(anomalies, "produce:chosen", produceChosen, reason: "chosen slot weight clamped to [0..100]");
        AddWeightAnomaly(anomalies, "deluxe:chosen", deluxeChosen, reason: "chosen slot weight clamped to [0..100]");

        if (produceChosen.CycleDetected)
            anomalies.Add(new DebugWeightAnomaly("produce:chosen", produceChosen.SlotOrdinal, produceChosen.Slot, produceChosen.RawWeight, produceChosen.Weight, "cycle detected during random-group expansion"));
        if (deluxeChosen.CycleDetected)
            anomalies.Add(new DebugWeightAnomaly("deluxe:chosen", deluxeChosen.SlotOrdinal, deluxeChosen.Slot, deluxeChosen.RawWeight, deluxeChosen.Weight, "cycle detected during random-group expansion"));

        if (produceCandidates is not null)
            foreach (var c in produceCandidates)
                AddWeightAnomaly(anomalies, "produce:candidate", c, reason: "candidate weight clamped to [0..100]");
        if (deluxeCandidates is not null)
            foreach (var c in deluxeCandidates)
                AddWeightAnomaly(anomalies, "deluxe:candidate", c, reason: "candidate weight clamped to [0..100]");

        DebugProduceCacheStats? cacheStats = null;
        if (full && _produceResolver is RandomGroupProduceResolver rg)
        {
            var s = rg.GetCacheStats();
            cacheStats = new DebugProduceCacheStats(
                ResolveCacheEntries: s.ResolveCacheEntries,
                ResolveCacheCapacity: s.ResolveCacheCapacity,
                ResolveCacheHits: s.ResolveCacheHits,
                ResolveCacheMisses: s.ResolveCacheMisses,
                ResolveCacheEvictions: s.ResolveCacheEvictions,
                TraceCacheEntries: s.TraceCacheEntries,
                TraceCacheCapacity: s.TraceCacheCapacity,
                TraceCacheHits: s.TraceCacheHits,
                TraceCacheMisses: s.TraceCacheMisses,
                TraceCacheEvictions: s.TraceCacheEvictions
            );
        }

        var anomaliesOrNull = anomalies.Count == 0 ? null : anomalies;

        if (json)
        {
            var dump = new DebugProduceDump(
                RoosterType: roosterType.ToString(),
                FarmAnimalName: seedCtx.FarmAnimalName,
                FarmId: seedCtx.FarmId,
                Day: seedCtx.Day,
                LocationName: seedCtx.LocationName,
                BuildingType: seedCtx.BuildingType,
                SeedOverride: seedOverride,
                ReproHash: reproHash,
                ProduceSeed: produceSeed,
                DeluxeSeed: deluxeSeed,
                ChosenProduce: produceChosen,
                ChosenDeluxe: deluxeChosen,
                ProduceCandidates: produceCandidates,
                DeluxeCandidates: deluxeCandidates,
                WeightAnomalies: anomaliesOrNull,
                CacheStats: cacheStats
            );

            return JsonSerializer.Serialize(dump, new JsonSerializerOptions { WriteIndented = false });
        }

        var sb = new StringBuilder();
        sb.AppendLine("[ra_debug_produce] Inputs:");
        sb.AppendLine($"  roosterType: {roosterType}");
        sb.AppendLine($"  farmAnimalName: {seedCtx.FarmAnimalName}");
        sb.AppendLine($"  farmId: {seedCtx.FarmId}");
        sb.AppendLine($"  day: {seedCtx.Day}");
        sb.AppendLine($"  locationName: {seedCtx.LocationName}");
        sb.AppendLine($"  buildingType: {seedCtx.BuildingType}");
        sb.AppendLine($"  seedOverride: {(seedOverride is null ? "null" : seedOverride.Value.ToString(CultureInfo.InvariantCulture))}");
        sb.AppendLine($"  reproHash: {reproHash}");
        sb.AppendLine("[ra_debug_produce] Seeds:");
        sb.AppendLine($"  produceSeed: {produceSeed}");
        sb.AppendLine($"  deluxeSeed: {deluxeSeed}");
        sb.AppendLine("[ra_debug_produce] Results:");
        sb.AppendLine($"  chosenProduce: {produceChosen.ResolvedId} (slot {produceChosen.Slot} weight {produceChosen.Weight})");
        sb.AppendLine($"  chosenDeluxe: {deluxeChosen.ResolvedId} (slot {deluxeChosen.Slot} weight {deluxeChosen.Weight})");

                if (full)
        {
            var pList = produceCandidates ?? new List<DebugProduceSlotDump>();
            var dList = deluxeCandidates ?? new List<DebugProduceSlotDump>();

            var pTotal = pList.Sum(c => c.Weight);
            var dTotal = dList.Sum(c => c.Weight);

            sb.AppendLine("[ra_debug_produce] Sanity:");
            sb.AppendLine($"  produceTotalWeight: {pTotal}");
            sb.AppendLine($"  deluxeTotalWeight: {dTotal}");

            sb.AppendLine("[ra_debug_produce] ProduceCandidates:");
            foreach (var c in pList)
            {
                var norm = pTotal > 0 ? (c.Weight / (double)pTotal).ToString("0.####", CultureInfo.InvariantCulture) : "n/a";
                sb.AppendLine(
                    $"  {c.Slot}: key={c.ChoiceKey} resolved={c.ResolvedId} rawWeight={c.RawWeight} weight={c.Weight} norm={norm} " +
                    $"baseSeed={c.BaseSeed} traceSteps={c.TraceSteps?.Count ?? 0} cacheHit={c.TraceCacheHit} cycle={c.CycleDetected}"
                );
            }

            sb.AppendLine("[ra_debug_produce] DeluxeCandidates:");
            foreach (var c in dList)
            {
                var norm = dTotal > 0 ? (c.Weight / (double)dTotal).ToString("0.####", CultureInfo.InvariantCulture) : "n/a";
                sb.AppendLine(
                    $"  {c.Slot}: key={c.ChoiceKey} resolved={c.ResolvedId} rawWeight={c.RawWeight} weight={c.Weight} norm={norm} " +
                    $"baseSeed={c.BaseSeed} traceSteps={c.TraceSteps?.Count ?? 0} cacheHit={c.TraceCacheHit} cycle={c.CycleDetected}"
                );
            }

            if (cacheStats is not null)
            {
                sb.AppendLine("[ra_debug_produce] CacheStats:");
                sb.AppendLine($"  resolve: entries={cacheStats.ResolveCacheEntries}/{cacheStats.ResolveCacheCapacity} hits={cacheStats.ResolveCacheHits} misses={cacheStats.ResolveCacheMisses} evictions={cacheStats.ResolveCacheEvictions}");
                sb.AppendLine($"  trace: entries={cacheStats.TraceCacheEntries}/{cacheStats.TraceCacheCapacity} hits={cacheStats.TraceCacheHits} misses={cacheStats.TraceCacheMisses} evictions={cacheStats.TraceCacheEvictions}");
            }

            if (anomaliesOrNull is not null)
            {
                sb.AppendLine("[ra_debug_produce] Anomalies:");
                foreach (var a in anomaliesOrNull)
                    sb.AppendLine($"  {a.Channel} slot={a.Slot} raw={a.RawWeight} weight={a.SanitizedWeight} reason={a.Reason}");
            }
        }


        return sb.ToString().TrimEnd();
    }

    private DebugProduceSlotDump BuildSlotDump(in RoosterSeedKey.Context seedCtx, ProduceTypeEntries produceType, int slotIndex)
    {
        var slot = (ProduceEntries)slotIndex;
        var slotOrdinal = slotIndex + 1;
        var channel = $"produce:{produceType}:{slot}";

        var settings = Config.Roosters[seedCtx.RoosterType];
        var entry = (produceType == ProduceTypeEntries.Produce ? settings.ProduceEntries : settings.DeluxeProduceEntries)[slotIndex] ?? new ProduceEntry();

        var choice = (entry.Choice ?? string.Empty).Trim();
        var choiceKey = choice.Equals(ItemIds.CustomItems.Custom, StringComparison.OrdinalIgnoreCase)
            ? (entry.CustomItemName ?? ItemIds.CustomItems.Custom).Trim()
            : choice;

        var baseSeed = RoosterSeedKey.ForChoiceResolution(seedCtx, channel, slotOrdinal);

        var (resolved, traceSteps, traceCacheHit, cycleDetected) = ResolveWithOptionalTrace(choiceKey, baseSeed);

        return new DebugProduceSlotDump(slotOrdinal, slot.ToString(), choiceKey, resolved, Math.Clamp(entry.Probability, 0, 100), baseSeed, traceSteps, traceCacheHit, cycleDetected, entry.Probability);
    }

#endif
}
