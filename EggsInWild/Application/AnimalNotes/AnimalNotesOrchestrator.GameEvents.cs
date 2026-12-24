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
    public void OnSaveLoaded()
    {
        EnsureInitialized();
        ReconcileState();
        Save(); // normalize envelope/version + ensure file exists for debugging.
    }

    public void OnSaving()
    {
        if (!_initialized)
            return;

        Save();
    }

    public void OnDayStarted()
    {
        if (!Context.IsWorldReady)
            return;

        if (!ShouldRun())
            return;

        EnsureInitialized();

        RefreshAnimalsOnFarm();
        ReconcileState();
        FindNewHatchedAnimals();
        ProcessPending();
    }

    public void OnDayEnding()
    {
        if (!Context.IsWorldReady)
            return;

        if (!ShouldRun())
            return;

        EnsureInitialized();
        ProcessPending();
    }

    public void OnWarped(GameLocation newLocation)
    {
        if (!Context.IsWorldReady)
            return;

        if (!ShouldRun())
            return;

        EnsureInitialized();

        HandleLocation(newLocation);
        ProcessPending();
    }

    private void HandleLocation(GameLocation location)
    {
        if (_data.Pending.Count == 0)
            return;

        var farmer = Game1.player;
        if (farmer is null)
            return;

        var farmerId = farmer.UniqueMultiplayerID;
        var day = _game.GetDayNumber();
        var locName = location.NameOrUniqueName;

        foreach (var p in _data.Pending
                     .Where(x => string.Equals(x.HomeNameOrUniqueName, locName, StringComparison.OrdinalIgnoreCase))
                     .ToList())
        {
            if (!Utility.doesItemExistAnywhere(p.NoteItemId))
                continue;

            var state = GetOrCreateFarmerState(p, farmerId);
            if (state.QuestGiven)
                continue;

            try
            {
                var hud = new HUDMessage(_i18n.GetPlayerText("ui.hud.animalNotes.questIssued", "You found an Animal Note!"))
                {
                    timeLeft = 5000,
                    messageSubject = ItemRegistry.Create(p.NoteItemId),
                };
                Game1.addHUDMessage(hud);
            }
            catch
            {
                // HUD is best-effort.
            }

            TryAddQuestToFarmer(farmer, p.QuestId);

            state.QuestGiven = true;
            state.DayQuestGiven ??= day;
            LogScopedHelper.Log(_log, ScopedLogCatalog.ModWeCategory.AnimalNotes, $"AnimalNotes: quest '{p.QuestId}' issued for '{p.FarmAnimalName}' (farmer={farmerId}).", StardewModdingAPI.LogLevel.Trace);
        }

        Save();
    }

}
