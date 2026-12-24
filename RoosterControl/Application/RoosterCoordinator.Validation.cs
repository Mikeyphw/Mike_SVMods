using System;
using System.Collections.Generic;
using RoosterControl.Constants;
using RoosterControl.Enums;
using RoosterControl.Framework.Config;
using StardewModdingAPI;
using StardewValley.GameData.FarmAnimals;
using Mikew.NestCore.Helpers.Logging;

using static Mikew.NestCore.Helpers.Logging.ScopedLogCatalog;

namespace RoosterControl.Application;

internal sealed partial class RoosterCoordinator
{
    private void RunStartupValidationV2()
    {
        if (!Context.IsWorldReady)
            return;

        var errors = new List<string>();
        var warnings = new List<string>();

        ValidatePercentRange(Config.General.EggProbability, 0, 100, "General.EggProbability", errors);
        ValidatePercentRange(Config.General.LargeEggProbability, 0, 100, "General.LargeEggProbability", errors);
        ValidatePercentRange(Config.General.FertilizedEggProbability, 0, 100, "General.FertilizedEggProbability", errors);
        ValidatePercentRange(Config.General.RoosterToChickenRatio, 0, 100, "General.RoosterToChickenRatio", errors);
        ValidatePercentRange(
            Config.General.ChosenPercentageDailyLuckBonus,
            0,
            100,
            "General.ChosenPercentageDailyLuckBonus",
            errors
        );

        if (Config.General.BoostByRooster < 0f || Config.General.BoostByRooster > 1000f)
            errors.Add("General.BoostByRooster must be between 0 and 1000.");

        foreach (var (rt, settings) in Config.Roosters)
        {
            if (settings.MatureDays < 0) errors.Add($"Roosters[{rt}].MatureDays must be >= 0.");
            if (settings.ProduceDays < 0) errors.Add($"Roosters[{rt}].ProduceDays must be >= 0.");
            if (settings.Price < 0) errors.Add($"Roosters[{rt}].Price must be >= 0.");

            ValidateProduceEntries(
                roosterType: rt,
                fieldName: "ProduceEntries",
                enabled: settings.ProduceOption == ProduceMode.CustomizeBelow,
                entries: settings.ProduceEntries,
                errors: errors,
                warnings: warnings
            );

            ValidateProduceEntries(
                roosterType: rt,
                fieldName: "DeluxeProduceEntries",
                enabled: settings.DeluxeProduceOption == DeluxeProduceMode.CustomizeBelow,
                entries: settings.DeluxeProduceEntries,
                errors: errors,
                warnings: warnings
            );
        }

        Dictionary<string, FarmAnimalData>? farmAnimals = null;
        try
        {
            farmAnimals = Helper.GameContent.Load<Dictionary<string, FarmAnimalData>>(FarmAnimalsAssetName);
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to load {FarmAnimalsAssetName}: {ex.Message}");
        }

        if (farmAnimals is not null)
        {
            ValidateRequiredFarmAnimalsKeys(farmAnimals, errors);
        }

        if (warnings.Count > 0)
        {
            LogScopedHelper.Log(_log, ModRoosterControlCategory.General, "RoosterControl startup validation warnings:", LogLevel.Warn);
            foreach (var w in warnings)
                LogScopedHelper.Log(_log, ModRoosterControlCategory.General, $"  - {w}", LogLevel.Warn);
        }

        if (errors.Count == 0)
            return;

        LogScopedHelper.Log(_log, ModRoosterControlCategory.General, "RoosterControl startup validation errors (fatal):", LogLevel.Error);
        foreach (var err in errors)
            LogScopedHelper.Log(_log, ModRoosterControlCategory.General, $"  - {err}", LogLevel.Error);

        throw new InvalidOperationException("RoosterControl configuration/data is invalid. See SMAPI log for details.");
    }

    private void ValidateRequiredFarmAnimalsKeys(Dictionary<string, FarmAnimalData> farmAnimals, List<string> errors)
    {
        var required = new[] { RoosterType.White, RoosterType.Brown, RoosterType.Blue, RoosterType.Void, RoosterType.Gold };

        var mearaInstalled = Helper.ModRegistry.IsLoaded("Meara.Roosters");
        foreach (var rt in required)
        {
            var key = ResolveRequiredRoosterFarmAnimalKey(rt);

            if (!farmAnimals.ContainsKey(key) && IsRequiredFarmAnimalKey(key, mearaInstalled))
                errors.Add($"Missing required FarmAnimals key: '{key}'.");
        }
    }

    // The five default keys belong to an optional provider. Missing explicit
    // custom keys or missing keys from an installed provider remain fatal.
    internal static bool IsRequiredFarmAnimalKey(string key, bool mearaInstalled)
        => mearaInstalled || key is not (RoosterKeys.White or RoosterKeys.Brown
            or RoosterKeys.Blue or RoosterKeys.Void or RoosterKeys.Gold);

    private string ResolveRequiredRoosterFarmAnimalKey(RoosterType roosterType)
    {
        if (_catalogs?.Roosters?.Roosters is not null
            && _catalogs.Roosters.Roosters.TryGetValue(roosterType.ToString(), out var entry)
            && !string.IsNullOrWhiteSpace(entry.FarmAnimalKey))
        {
            return entry.FarmAnimalKey.Trim();
        }

        return roosterType switch
        {
            RoosterType.White => RoosterKeys.White,
            RoosterType.Brown => RoosterKeys.Brown,
            RoosterType.Blue => RoosterKeys.Blue,
            RoosterType.Void => RoosterKeys.Void,
            RoosterType.Gold => RoosterKeys.Gold,
            _ => RoosterKeys.White
        };
    }

    private static void ValidatePercentRange(int value, int min, int max, string name, List<string> errors)
    {
        if (value < min || value > max)
            errors.Add($"{name} must be between {min} and {max}.");
    }

    private static void ValidateProduceEntries(
        RoosterType roosterType,
        string fieldName,
        bool enabled,
        List<ProduceEntry> entries,
        List<string> errors,
        List<string> warnings
    )
    {
        if (!enabled)
            return;

        if (entries is null || entries.Count == 0)
        {
            errors.Add($"Roosters[{roosterType}].{fieldName} must contain at least 1 entry when CustomizeBelow.");
            return;
        }

        var sum = 0;
        for (var i = 0; i < entries.Count; i++)
        {
            var p = entries[i].Probability;
            if (p < 0 || p > 100)
                errors.Add($"Roosters[{roosterType}].{fieldName}[{i}].Weight must be 0..100.");
            sum += Math.Max(0, p);

            var choice = entries[i].Choice?.Trim() ?? string.Empty;
            var custom = entries[i].CustomItemName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(choice) && string.IsNullOrWhiteSpace(custom))
                errors.Add($"Roosters[{roosterType}].{fieldName}[{i}] must have a Choice or CustomItemName.");
        }

        if (sum <= 0)
            errors.Add($"Roosters[{roosterType}].{fieldName} weights sum to 0; at least one must be > 0.");
        else if (sum != 100)
            warnings.Add($"Roosters[{roosterType}].{fieldName} weights sum to {sum}; treated as relative weights (normalization implied).");
    }
}

