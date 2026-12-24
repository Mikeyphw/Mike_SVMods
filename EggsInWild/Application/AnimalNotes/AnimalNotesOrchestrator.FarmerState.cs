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
    private void TryIssueUnlockMailForAllFarmers(int dayNumber)
    {
        var farmers = SafeGetAllFarmers();
        if (farmers.Count == 0)
            return;

        var online = new HashSet<long>(Game1.getOnlineFarmers().Select(f => f.UniqueMultiplayerID));

        foreach (var p in _data.Pending)
        {
            if (!TryGetDaysToMature(p.FarmAnimalName, out var daysToMature))
                continue;

            foreach (var farmer in farmers)
            {
                var farmerId = farmer.UniqueMultiplayerID;
                var state = GetOrCreateFarmerState(p, farmerId);

                if (HasReceivedMail(farmer, p.MailId) || HasMailForTomorrow(farmer, p.MailId))
                {
                    state.MailQueued = true;
                    continue;
                }

                if (!HasReceivedMail(farmer, ProgressionIds.Mail.SpecialOrderDoneII))
                    continue;

                if (state.DayQuestCompleted is null)
                    continue;

                if (!AnimalNotesUnlockLogic.IsUnlockMailEligible(dayNumber, state.DayQuestCompleted.Value, daysToMature))
                    continue;

                AddMailForTomorrow(farmer, p.MailId, noLetter: false);
                state.MailQueued = true;
                state.DayMailQueued ??= dayNumber;

                // For online farmhands, also send a message so they queue it locally immediately.
                if (!_isMainPlayer() || farmerId == Game1.player.UniqueMultiplayerID)
                    continue;

                if (online.Contains(farmerId))
                {
                try { _sendQueueMailMessage?.Invoke(farmerId, new AnimalNoteQueueMailMessage { MailId = p.MailId, NoLetter = false }); }
                    catch { /* best-effort */ }
                }

                LogScopedHelper.Log(_log, ScopedLogCatalog.ModWeCategory.AnimalNotes, $"AnimalNotes: queued unlock mail '{p.MailId}' for '{p.FarmAnimalName}' (farmer={farmerId}).", StardewModdingAPI.LogLevel.Trace);
            }
        }

        Save();
    }

    private void TrackQuestCompletionsForAllFarmers(int dayNumber)
    {
        var farmers = SafeGetAllFarmers();
        if (farmers.Count == 0)
            return;

        foreach (var p in _data.Pending)
        {
            foreach (var farmer in farmers)
            {
                var state = GetOrCreateFarmerState(p, farmer.UniqueMultiplayerID);
                if (state.DayQuestCompleted is not null)
                    continue;

                if (HasCompletedQuest(farmer, p.QuestId))
                    state.DayQuestCompleted = dayNumber;
            }
        }

        Save();
    }

    private static List<Farmer> SafeGetAllFarmers()
    {
        try { return Game1.getAllFarmers().ToList(); }
        catch { return new List<Farmer>(); }
    }

    private static AnimalNotesFarmerState GetOrCreateFarmerState(HatchedAnimalRecord record, long farmerId)
    {
        if (!record.FarmerStates.TryGetValue(farmerId, out var state) || state is null)
        {
            state = new AnimalNotesFarmerState();
            record.FarmerStates[farmerId] = state;
        }

        return state;
    }

    private static void TryAddQuestToFarmer(Farmer farmer, string questId)
    {
        if (string.IsNullOrWhiteSpace(questId))
            return;

        try
        {
            if (farmer.questLog.Any(q => string.Equals(q.id.Value, questId, StringComparison.OrdinalIgnoreCase)))
                return;
        }
        catch
        {
            // ignored
        }

        try { farmer.addQuest(questId); }
        catch { /* ignored */ }
    }

    private static bool HasCompletedQuest(Farmer farmer, string questId)
    {
        var method = farmer.GetType().GetMethod("hasCompletedQuest", new[] { typeof(string) });
        if (method is null)
            return false;

        try { return (bool)(method.Invoke(farmer, new object[] { questId }) ?? false); }
        catch { return false; }
    }

    private static bool HasReceivedMail(Farmer farmer, string mailId)
        => farmer.mailReceived.Contains(mailId);

    private static bool HasMailForTomorrow(Farmer farmer, string mailId)
        => farmer.mailForTomorrow.Any(entry => string.Equals(entry, mailId, StringComparison.Ordinal) || entry.StartsWith(mailId + "%&", StringComparison.Ordinal));

    private static void AddMailForTomorrow(Farmer farmer, string mailId, bool noLetter)
    {
        if (HasReceivedMail(farmer, mailId) || HasMailForTomorrow(farmer, mailId))
            return;

        farmer.mailForTomorrow.Add(noLetter ? mailId + "%&NL&%" : mailId);
    }

    private static bool TryGetDaysToMature(string farmAnimalName, out int daysToMature)
    {
        daysToMature = 0;

        try
        {
            if (!Game1.farmAnimalData.TryGetValue(farmAnimalName, out var data))
                return false;

            daysToMature = data.DaysToMature;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void CleanupCompleted()
    {
        var farmers = SafeGetAllFarmers();
        if (farmers.Count == 0)
            return;

        var removedAny = false;

        for (var i = _data.Pending.Count - 1; i >= 0; i--)
        {
            var p = _data.Pending[i];
            var statuses = new List<FarmerCleanupStatus>();

            foreach (var farmer in farmers)
            {
                var state = GetOrCreateFarmerState(p, farmer.UniqueMultiplayerID);
                var questCompleted = state.DayQuestCompleted is not null || HasCompletedQuest(farmer, p.QuestId);
                var mailReceived = HasReceivedMail(farmer, p.MailId);

                statuses.Add(new FarmerCleanupStatus(
                    FarmerId: farmer.UniqueMultiplayerID,
                    QuestGiven: state.QuestGiven,
                    QuestCompleted: questCompleted,
                    MailReceived: mailReceived));
            }

            if (!AnimalNotesUnlockLogic.ShouldCleanupBalanced(statuses))
                continue;

            _data.Pending.RemoveAt(i);
            _data.RegisteredAnimalTypes.Add(p.FarmAnimalName);
            removedAny = true;
        }

        if (removedAny)
            Save();
    }
}
