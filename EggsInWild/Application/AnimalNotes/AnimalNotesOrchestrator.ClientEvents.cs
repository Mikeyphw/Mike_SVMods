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
    public (List<string> QuestIds, List<string> MailIds) GetPeerSyncPayload(long farmerId)
    {
        if (!Context.IsWorldReady)
            return (new List<string>(), new List<string>());

        EnsureInitialized();
        ReconcileState();

        var farmer = SafeGetAllFarmers().FirstOrDefault(f => f.UniqueMultiplayerID == farmerId);
        if (farmer is null)
            return (new List<string>(), new List<string>());

        var day = _game.GetDayNumber();
        var quests = new List<string>();
        var mail = new List<string>();

        foreach (var p in _data.Pending)
        {
            var state = GetOrCreateFarmerState(p, farmerId);

            var questActive = false;
            try { questActive = farmer.questLog.Any(q => string.Equals(q.id.Value, p.QuestId, StringComparison.OrdinalIgnoreCase)); }
            catch { /* ignored */ }

            var questCompleted = state.DayQuestCompleted is not null || HasCompletedQuest(farmer, p.QuestId);

            if ((state.QuestGiven || questActive) && !questCompleted)
                quests.Add(p.QuestId);

            var mailReceived = HasReceivedMail(farmer, p.MailId);
            var mailTomorrow = HasMailForTomorrow(farmer, p.MailId);

            if (mailReceived)
                continue;

            if (mailTomorrow)
            {
                mail.Add(p.MailId);
                continue;
            }

            if (state.DayQuestCompleted is not null
                && HasReceivedMail(farmer, ProgressionIds.Mail.SpecialOrderDoneII)
                && TryGetDaysToMature(p.FarmAnimalName, out var daysToMature)
                && AnimalNotesUnlockLogic.IsUnlockMailEligible(day, state.DayQuestCompleted.Value, daysToMature))
            {
                mail.Add(p.MailId);
            }
        }

        return (quests.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), mail.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }
public bool TryHandleClientNoteFound(AnimalNoteFoundMessage message, long farmerId, out string questId, out bool shouldGrantQuest)
    {
        questId = string.Empty;
        shouldGrantQuest = false;

        if (!Context.IsWorldReady)
            return false;

        if (message is null)
            return false;

        EnsureInitialized();
        ReconcileState();

        if (!IsJunimoNoteId(message.NoteItemId))
            return false;

        if (!Utility.doesItemExistAnywhere(message.NoteItemId))
        {
            LogScopedHelper.Log(_log, ScopedLogCatalog.ModWeCategory.AnimalNotes, $"AnimalNotes: client '{message.FoundByFarmerName}' reported note '{message.NoteItemId}', but it no longer exists.", StardewModdingAPI.LogLevel.Trace);
            return false;
        }

        var token = ExtractAnimalTokenFromNoteId(message.NoteItemId);
        if (string.IsNullOrWhiteSpace(token))
            return false;

        var rec = _data.Pending.FirstOrDefault(p => string.Equals(p.NoteItemId, message.NoteItemId, StringComparison.OrdinalIgnoreCase));
        if (rec is null)
        {
            rec = new HatchedAnimalRecord
            {
                FarmAnimalName = token,
                AnimalId = 0,
                HomeNameOrUniqueName = message.HomeNameOrUniqueName ?? string.Empty,
                HouseType = string.Empty,
                UniqueToken = CreateUniqueToken(0, message.NoteItemId),
                NoteItemId = message.NoteItemId,
                QuestId = AnimalNoteIds.NoteQuestId(token),
                MailId = AnimalNoteIds.NoteMailId(token),
                NotePlaced = true,
            };

            _data.Pending.Add(rec);
        }

        questId = rec.QuestId;

        var state = GetOrCreateFarmerState(rec, farmerId);
        if (state.QuestGiven)
            return true;

        state.QuestGiven = true;
        state.DayQuestGiven ??= _game.GetDayNumber();
        shouldGrantQuest = true;

        Save();
        return true;
    }

    public bool TryHandleClientQuestCompleted(AnimalNoteQuestCompletedMessage message, long farmerId)
    {
        if (!Context.IsWorldReady)
            return false;

        if (message is null || string.IsNullOrWhiteSpace(message.QuestId))
            return false;

        EnsureInitialized();
        ReconcileState();

        var rec = _data.Pending.FirstOrDefault(p => string.Equals(p.QuestId, message.QuestId, StringComparison.OrdinalIgnoreCase));
        if (rec is null)
            return false;

        var state = GetOrCreateFarmerState(rec, farmerId);
        if (state.DayQuestCompleted is not null)
            return true;

        state.DayQuestCompleted = _game.GetDayNumber();
        Save();
        return true;
    }

}
