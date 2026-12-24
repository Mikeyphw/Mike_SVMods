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
    private static Dictionary<string, HashSet<long>> ToHashSetDict(Dictionary<string, List<long>> raw)
    {
        var dict = new Dictionary<string, HashSet<long>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (k, v) in raw)
            dict[k] = new HashSet<long>(v ?? new List<long>());
        return dict;
    }

    
    private void ReconcileState()
    {
        EnsureUniqueTokens();
        UpdateHomeReferencesFromCurrentAnimals();
        ReconcileExistingNotesInAnimalHouses();
        NormalizeFlagsFromWorldState();
        DeduplicatePending();
    }

    private static string CreateUniqueToken(long animalId, string noteItemId)
        => $"{animalId}:{noteItemId}";

    private void EnsureUniqueTokens()
    {
        foreach (var p in _data.Pending)
        {
            if (string.IsNullOrWhiteSpace(p.UniqueToken))
                p.UniqueToken = CreateUniqueToken(p.AnimalId, p.NoteItemId);
        }
    }

    private void UpdateHomeReferencesFromCurrentAnimals()
    {
        foreach (var p in _data.Pending)
        {
            if (p.AnimalId <= 0)
                continue;

            FarmAnimal? animal = null;
            try { animal = Utility.getAnimal(p.AnimalId); }
            catch { /* ignored */ }

            if (animal is null)
                continue;

            var home = animal.home?.GetIndoors();
            if (home is not null)
                p.HomeNameOrUniqueName = home.NameOrUniqueName;
        }
    }

    private void ReconcileExistingNotesInAnimalHouses()
    {
        // If a note exists in-world but there is no record, recreate the record so quest/mail still function.
        foreach (var b in Game1.getFarm().buildings.Where(IsCoopOrBarn))
        {
            if (b.indoors.Value is not AnimalHouse ah)
                continue;

            foreach (var obj in ah.objects.Values)
            {
                if (obj is null)
                    continue;

                var noteId = obj.ItemId;
                if (!IsJunimoNoteId(noteId))
                    continue;

                var token = ExtractAnimalTokenFromNoteId(noteId);
                if (string.IsNullOrWhiteSpace(token))
                    continue;

                var animalId = TryFindAnimalIdInHouse(ah, token);

                var exists = _data.Pending.Any(p =>
                    string.Equals(p.NoteItemId, noteId, StringComparison.OrdinalIgnoreCase)
                    && (animalId <= 0 || p.AnimalId == animalId));

                if (exists)
                    continue;

                var rec = new HatchedAnimalRecord
                {
                    FarmAnimalName = token,
                    AnimalId = animalId,
                    HomeNameOrUniqueName = ah.NameOrUniqueName,
                    HouseType = b.buildingType.Value,
                    UniqueToken = CreateUniqueToken(animalId, noteId),
                    NoteItemId = noteId,
                    QuestId = AnimalNoteIds.NoteQuestId(token),
                    MailId = AnimalNoteIds.NoteMailId(token),
                    NotePlaced = true,
                };

                _data.Pending.Add(rec);
            }
        }
    }

    private static long TryFindAnimalIdInHouse(AnimalHouse house, string animalType)
    {
        try
        {
            foreach (var a in house.animals.Values)
            {
                if (string.Equals(a.type.Value, animalType, StringComparison.OrdinalIgnoreCase))
                    return a.myID.Value;
            }
        }
        catch
        {
            // ignored
        }

        return 0;
    }

    private static bool IsJunimoNoteId(string itemId)
        => !string.IsNullOrWhiteSpace(itemId) && itemId.StartsWith($"{Constants.ModId}_junimoNote_", StringComparison.OrdinalIgnoreCase);

    private static string ExtractAnimalTokenFromNoteId(string noteId)
        => noteId.Replace($"{Constants.ModId}_junimoNote_", string.Empty, StringComparison.OrdinalIgnoreCase);

    private void NormalizeFlagsFromWorldState()
    {
        var day = _game.GetDayNumber();
        var farmers = SafeGetAllFarmers();

        foreach (var p in _data.Pending)
        {
            p.NotePlaced = Utility.doesItemExistAnywhere(p.NoteItemId);

            foreach (var farmer in farmers)
            {
                var state = GetOrCreateFarmerState(p, farmer.UniqueMultiplayerID);

                var questActive = false;
                try { questActive = farmer.questLog.Any(q => string.Equals(q.id.Value, p.QuestId, StringComparison.OrdinalIgnoreCase)); }
                catch { /* ignored */ }

                var questCompleted = HasCompletedQuest(farmer, p.QuestId);

                if (questActive || questCompleted)
                    state.QuestGiven = true;

                if (questCompleted && state.DayQuestCompleted is null)
                    state.DayQuestCompleted = day;
            }
        }
    }

    private void DeduplicatePending()
    {
        if (_data.Pending.Count <= 1)
            return;

        var byId = new Dictionary<long, HatchedAnimalRecord>();
        var keep = new List<HatchedAnimalRecord>();

        foreach (var p in _data.Pending)
        {
            if (p.AnimalId <= 0)
            {
                keep.Add(p);
                continue;
            }

            if (!byId.TryGetValue(p.AnimalId, out var existing))
            {
                byId[p.AnimalId] = p;
                keep.Add(p);
                continue;
            }

            existing.NotePlaced |= p.NotePlaced;
            existing.DayNotePlaced ??= p.DayNotePlaced;

            if (string.IsNullOrWhiteSpace(existing.HomeNameOrUniqueName))
                existing.HomeNameOrUniqueName = p.HomeNameOrUniqueName;

            if (string.IsNullOrWhiteSpace(existing.UniqueToken))
                existing.UniqueToken = p.UniqueToken;

            if (existing.FarmerStates is null)
                existing.FarmerStates = new Dictionary<long, AnimalNotesFarmerState>();

            if (p.FarmerStates is not null)
            {
                foreach (var (farmerId, state) in p.FarmerStates)
                {
                    if (state is null)
                        continue;

                    if (!existing.FarmerStates.TryGetValue(farmerId, out var dst) || dst is null)
                    {
                        existing.FarmerStates[farmerId] = state;
                        continue;
                    }

                    dst.QuestGiven |= state.QuestGiven;
                    dst.DayQuestGiven ??= state.DayQuestGiven;
                    dst.DayQuestCompleted ??= state.DayQuestCompleted;
                    dst.MailQueued |= state.MailQueued;
                    dst.DayMailQueued ??= state.DayMailQueued;
                }
            }
        }

        _data.Pending = keep;
    }


}
