using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using Mikew.NestCore.Helpers;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Extensions;
using EggsInWild.Application.AnimalNotes.Messages;
using EggsInWild.Application.Progression;
using EggsInWild.Core.Enums;
using EggsInWild.Core.Ids;
using EggsInWild.Infrastructure.Game;
using Mikew.NestCore.Helpers.Logging;
using EggsInWild.Infrastructure.ModData;
using Mikew.NestCore.Helpers.SaveData;
using LogScopedHelper = Mikew.NestCore.Helpers.Logging.LogScopedHelper;
using static Mikew.NestCore.Helpers.Logging.ScopedLogCatalog;

namespace EggsInWild.Application.AnimalNotes;

public sealed partial class AnimalNotesOrchestrator
{
    private bool ShouldRun()
    {
        if (!_isMainPlayer())
            return false;

        return _getStep() >= ProgressionStep.PartVI;
    }

    private void EnsureInitialized()
    {
        if (_initialized)
            return;

        var envelope = _store.ReadEnvelope<AnimalNotesSaveData>(SaveKeys.AnimalNotes);
        if (envelope is null)
        {
            _data = new AnimalNotesSaveData();
        }
        else if (envelope.Version != SaveDataVersion)
        {
            LogScopedHelper.Log(_log, ScopedLogCatalog.ModWeCategory.AnimalNotes, $"AnimalNotes: save data version {envelope.Version} != {SaveDataVersion}; resetting AnimalNotes state.", StardewModdingAPI.LogLevel.Warn);
            _data = new AnimalNotesSaveData();
        }
        else
        {
            _data = envelope.Data ?? new AnimalNotesSaveData();
        }

        if (!ValidateSaveData(_data, out var reason))
        {
            LogScopedHelper.Log(_log, ScopedLogCatalog.ModWeCategory.AnimalNotes, $"AnimalNotes: invalid save data ({reason}); resetting AnimalNotes state.", StardewModdingAPI.LogLevel.Error);
            _data = new AnimalNotesSaveData();
        }

        _initialized = true;
    }

    private static bool ValidateSaveData(AnimalNotesSaveData data, out string reason)
    {
        reason = string.Empty;

        if (data is null)
        {
            reason = "null data";
            return false;
        }

        if (data.Pending is null)
        {
            reason = "Pending list is null";
            return false;
        }

        for (var i = 0; i < data.Pending.Count; i++)
        {
            var r = data.Pending[i];
            if (r is null)
            {
                reason = $"Pending[{i}] is null";
                return false;
            }

            if (string.IsNullOrWhiteSpace(r.FarmAnimalName))
            {
                reason = $"Pending[{i}] missing FarmAnimalName";
                return false;
            }

            if (string.IsNullOrWhiteSpace(r.NoteItemId) || string.IsNullOrWhiteSpace(r.QuestId) || string.IsNullOrWhiteSpace(r.MailId))
            {
                reason = $"Pending[{i}] missing ids (note/quest/mail)";
                return false;
            }

            if (r.FarmerStates is null)
            {
                reason = $"Pending[{i}] FarmerStates is null";
                return false;
            }
        }

        return true;
    }

    private void Save()
        => _store.WriteEnvelope(SaveKeys.AnimalNotes, new SaveDataEnvelope<AnimalNotesSaveData>(SaveDataVersion, _data));

    private HashSet<string> GetEligibleAnimalTypes()
    {
        var snapshot = _dataLoader.Load();

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, wa) in snapshot.WildAnimals)
        {
            if (wa.Enabled && Game1.farmAnimalData.ContainsKey(k))
                keys.Add(k);
        }

        return keys;
    }

    private void RefreshAnimalsOnFarm()
    {
        var eligible = GetEligibleAnimalTypes();

        if (_data.AnimalsOnTheFarm.Count > 0)
            _data.AnimalsOnTheFarmYesterday = new Dictionary<string, List<long>>(_data.AnimalsOnTheFarm, StringComparer.OrdinalIgnoreCase);

        _data.AnimalsOnTheFarm = GetAnimalsOnFarm(eligible);
        Save();
    }

    private static Dictionary<string, List<long>> GetAnimalsOnFarm(HashSet<string> eligible)
    {
        var dict = new Dictionary<string, HashSet<long>>(StringComparer.OrdinalIgnoreCase);

        foreach (var b in Game1.getFarm().buildings.Where(IsCoopOrBarn))
        {
            if (b.indoors.Value is not AnimalHouse ah)
                continue;

            foreach (var a in ah.animals.Values)
            {
                var type = a.type.Value;
                if (!eligible.Contains(type))
                    continue;

                if (!dict.TryGetValue(type, out var set))
                    dict[type] = set = new HashSet<long>();

                set.Add(a.myID.Value);
            }
        }

        foreach (var a in Game1.getFarm().animals.Values)
        {
            var type = a.type.Value;
            if (!eligible.Contains(type))
                continue;

            if (!dict.TryGetValue(type, out var set))
                dict[type] = set = new HashSet<long>();

            set.Add(a.myID.Value);
        }

        return dict.ToDictionary(p => p.Key, p => p.Value.ToList(), StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsCoopOrBarn(Building building)
        => building.buildingType.Value.ContainsIgnoreCase("coop")
           || building.buildingType.Value.ContainsIgnoreCase("barn");

    private void FindNewHatchedAnimals()
    {
        var today = ToHashSetDict(_data.AnimalsOnTheFarm);
        var yesterday = ToHashSetDict(_data.AnimalsOnTheFarmYesterday);

        var addedAny = false;

        foreach (var (type, idsToday) in today)
        {
            if (_data.RegisteredAnimalTypes.Contains(type))
                continue;

            var added = !yesterday.TryGetValue(type, out var idsYesterday)
                ? idsToday
                : idsToday.Except(idsYesterday).ToHashSet();

            if (added.Count == 0)
                continue;

            var noteItemId = AnimalNoteIds.NoteItemId(type);

            foreach (var animalId in added)
            {
                if (_data.Pending.Any(p => p.AnimalId == animalId))
                    continue;

                FarmAnimal? animal = null;
                try { animal = Utility.getAnimal(animalId); }
                catch { /* ignored */ }

                if (animal is null)
                    continue;

                var home = animal.home?.GetIndoors();
                var homeName = home?.NameOrUniqueName ?? string.Empty;

                var rec = new HatchedAnimalRecord
                {
                    FarmAnimalName = type,
                    AnimalId = animalId,
                    HomeNameOrUniqueName = homeName,
                    HouseType = animal.buildingTypeILiveIn?.Name ?? string.Empty,
                    UniqueToken = CreateUniqueToken(animalId, noteItemId),
                    NoteItemId = noteItemId,
                    QuestId = AnimalNoteIds.NoteQuestId(type),
                    MailId = AnimalNoteIds.NoteMailId(type),
                    NotePlaced = false,
                    QuestGiven = false,
                    DayNotePlaced = null,
                    DayQuestGiven = null,
                };

                _data.Pending.Add(rec);
                addedAny = true;

                LogScopedHelper.Log(_log, ScopedLogCatalog.ModWeCategory.AnimalNotes, $"AnimalNotes: detected new '{type}' (id={animalId}) home='{homeName}'.", StardewModdingAPI.LogLevel.Trace);
            }
        }

        if (addedAny)
        {
            DeduplicatePending();
            Save();
        }
    }

}
