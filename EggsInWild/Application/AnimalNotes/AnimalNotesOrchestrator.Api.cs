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
    public string DumpState(AnimalNotesDumpOptions? options = null)
    {
        if (!Context.IsWorldReady)
            return "World not ready.";

        try { EnsureInitialized(); }
        catch (Exception ex) { return $"AnimalNotes init failed: {ex.Message}"; }

        options ??= new AnimalNotesDumpOptions();

        var day = _game.GetDayNumber();
        var farmers = SafeGetAllFarmers();

        if (options.FarmerId is not null)
            farmers = farmers.Where(f => f.UniqueMultiplayerID == options.FarmerId.Value).ToList();

        var pending = _data.Pending.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(options.AnimalToken))
            pending = pending.Where(p => string.Equals(p.FarmAnimalName, options.AnimalToken, StringComparison.OrdinalIgnoreCase));

        var model = new DumpModel
        {
            Step = _getStep().ToString(),
            Day = day,
            PendingCount = _data.Pending.Count,
            RegisteredTypesCount = _data.RegisteredAnimalTypes.Count,
            Config = new DumpConfigModel
            {
                DebugMode = _debugMode,
                WarnAfterDays = _warnAfterDays,
                PlacementRadius = _placementRadius,
            },
            Farmers = farmers.Select(f => new DumpFarmerModel { Name = f.Name, FarmerId = f.UniqueMultiplayerID }).ToList(),
        };

        foreach (var p in pending.OrderBy(x => x.FarmAnimalName).ThenBy(x => x.AnimalId))
        {
            var noteExists = Utility.doesItemExistAnywhere(p.NoteItemId);
            var noteBlock = GetNoteBlockedReason(p, noteExists);

            var rec = new DumpRecordModel
            {
                AnimalToken = p.FarmAnimalName,
                AnimalId = p.AnimalId,
                HomeNameOrUniqueName = p.HomeNameOrUniqueName,
                UniqueToken = p.UniqueToken,
                NoteItemId = p.NoteItemId,
                NotePlaced = p.NotePlaced,
                NoteExistsNow = noteExists,
                QuestId = p.QuestId,
                MailId = p.MailId,
                NoteBlocked = string.IsNullOrWhiteSpace(noteBlock) ? null : noteBlock,
                PlacementFailureDays = p.ConsecutivePlacementFailureDays,
                LastPlacementFailureReason = string.IsNullOrWhiteSpace(p.LastPlacementFailureReason) ? null : p.LastPlacementFailureReason
            };

            var cleanupStatuses = new List<FarmerCleanupStatus>();

            foreach (var farmer in farmers)
            {
                var state = GetOrCreateFarmerState(p, farmer.UniqueMultiplayerID);
                var questActive = farmer.questLog.Any(q => string.Equals(q.id.Value, p.QuestId, StringComparison.OrdinalIgnoreCase));
                var questCompleted = state.DayQuestCompleted is not null || HasCompletedQuest(farmer, p.QuestId);

                var mailReceived = HasReceivedMail(farmer, p.MailId);
                var mailTomorrow = HasMailForTomorrow(farmer, p.MailId);

                cleanupStatuses.Add(new FarmerCleanupStatus(farmer.UniqueMultiplayerID, state.QuestGiven || questActive, questCompleted, mailReceived));

                var questBlock = GetQuestBlockedReason(p, farmer, noteExists, questActive, questCompleted, state);
                var mailBlock = GetMailBlockedReason(p, day, farmer, mailTomorrow, mailReceived, state);

                rec.Farmers.Add(new DumpRecordFarmerModel
                {
                    Name = farmer.Name,
                    FarmerId = farmer.UniqueMultiplayerID,
                    QuestGiven = state.QuestGiven,
                    QuestActive = questActive,
                    QuestCompleted = questCompleted,
                    QuestCompletedDay = state.DayQuestCompleted,
                    MailQueued = state.MailQueued,
                    MailTomorrow = mailTomorrow,
                    MailReceived = mailReceived,
                    IsInProgress = (state.QuestGiven || questActive) && !questCompleted,
                    UnlockEligibleInDays = TryGetDaysToMature(p.FarmAnimalName, out var dtm) && state.DayQuestCompleted is not null
                        ? AnimalNotesUnlockLogic.DaysUntilUnlockMailEligible(day, state.DayQuestCompleted.Value, dtm)
                        : null,
                    QuestBlocked = string.IsNullOrWhiteSpace(questBlock) ? null : questBlock,
                    MailBlocked = string.IsNullOrWhiteSpace(mailBlock) ? null : mailBlock
                });
            }

            rec.CleanupReadyBalanced = AnimalNotesUnlockLogic.ShouldCleanupBalanced(cleanupStatuses);
            rec.CleanupBlockedBy = BuildCleanupBlockers(cleanupStatuses, farmers, p, day);
            model.Records.Add(rec);
        }

        if (options.AsJson)
            return JsonSerializer.Serialize(model, new JsonSerializerOptions { WriteIndented = true });

        // text format (previous output + extras)
        var lines = new List<string>
        {
            $"AnimalNotes: step={model.Step} day={model.Day} pending={model.PendingCount} registeredTypes={model.RegisteredTypesCount}",
            $"Config: debug={model.Config.DebugMode} warnAfterDays={model.Config.WarnAfterDays} placementRadius={model.Config.PlacementRadius}",
            $"Farmers: {string.Join(", ", model.Farmers.Select(f => $"{f.Name}({f.FarmerId})"))}"
        };

        foreach (var r in model.Records)
        {
            lines.Add(
                $" - {r.AnimalToken} id={r.AnimalId} home='{r.HomeNameOrUniqueName}' token='{r.UniqueToken}' " +
                $"note='{r.NoteItemId}' notePlaced={r.NotePlaced} noteExistsNow={r.NoteExistsNow} quest='{r.QuestId}' mail='{r.MailId}' cleanupReadyBalanced={r.CleanupReadyBalanced}");

            if (r.CleanupBlockedBy.Count > 0)
                lines.Add($"    cleanupBlockedBy: {string.Join(", ", r.CleanupBlockedBy)}");

            if (!string.IsNullOrWhiteSpace(r.NoteBlocked))
                lines.Add($"    noteBlocked: {r.NoteBlocked}");

            foreach (var f in r.Farmers)
            {
                lines.Add(
                    $"    farmer={f.Name}({f.FarmerId}) questGiven={f.QuestGiven} questActive={f.QuestActive} questCompleted={f.QuestCompleted} questDay={f.QuestCompletedDay?.ToString() ?? "-"} " +
                    $"mailQueued={f.MailQueued} mailTomorrow={f.MailTomorrow} mailReceived={f.MailReceived}");

                if (!string.IsNullOrWhiteSpace(f.QuestBlocked))
                    lines.Add($"      questBlocked: {f.QuestBlocked}");

                if (!string.IsNullOrWhiteSpace(f.MailBlocked))
                    lines.Add($"      mailBlocked: {f.MailBlocked}");
            }

            if (r.PlacementFailureDays > 0 || !string.IsNullOrWhiteSpace(r.LastPlacementFailureReason))
                lines.Add($"    placement: failDays={r.PlacementFailureDays} lastFail='{r.LastPlacementFailureReason}'");
        }

        return string.Join(Environment.NewLine, lines);
    }

    public string Repair(bool requeueMail = true, bool reconcileNotes = true, bool force = false)
    {
        if (!Context.IsWorldReady)
            return "World not ready.";

        EnsureInitialized();

        var day = _game.GetDayNumber();
        var before = _data.Pending.Count;

        if (force)
            reconcileNotes = true;

        if (reconcileNotes)
            ReconcileState();

        if (force)
            ForceRecomputeStates(day);

        TrackQuestCompletionsForAllFarmers(day);

        // Attempt note/mail actions once after reconcile.
        TrySpawnNotes(day);

        if (requeueMail)
            TryIssueUnlockMailForAllFarmers(day);

        CleanupCompleted();

        var after = _data.Pending.Count;
        Save();

        return $"AnimalNotes repair complete. pending: {before} -> {after} (day={day}) force={force}.";
    }

    private void ForceRecomputeStates(int dayNumber)
    {
        var farmers = SafeGetAllFarmers();
        if (farmers.Count == 0)
            return;

        foreach (var p in _data.Pending)
        {
            p.NotePlaced = Utility.doesItemExistAnywhere(p.NoteItemId);

            foreach (var farmer in farmers)
            {
                var state = GetOrCreateFarmerState(p, farmer.UniqueMultiplayerID);

                var questActive = false;
                try
                {
                    questActive = farmer.questLog.Any(q =>
                        string.Equals(q.id.Value, p.QuestId, StringComparison.OrdinalIgnoreCase));
                }
                catch
                {
                    // best-effort
                }

                var questCompleted = HasCompletedQuest(farmer, p.QuestId);

                state.QuestGiven = questActive || questCompleted;
                if (!state.QuestGiven)
                    state.DayQuestGiven = null;
                else
                    state.DayQuestGiven ??= dayNumber;

                if (questCompleted && state.DayQuestCompleted is null)
                    state.DayQuestCompleted = dayNumber;

                var mailReceived = HasReceivedMail(farmer, p.MailId);
                var mailTomorrow = HasMailForTomorrow(farmer, p.MailId);

                state.MailQueued = mailReceived || mailTomorrow;
                if (!state.MailQueued)
                    state.DayMailQueued = null;
                else
                    state.DayMailQueued ??= dayNumber;
            }
        }
    }

}
