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
    private const int SaveDataVersion = SaveKeys.Version;

    private readonly ISaveDataStore _store;
    private readonly IModDataLoader _dataLoader;
    private readonly IGameStateReader _game;
    private readonly bool _debugMode;
    private readonly int _warnAfterDays;
    private readonly int _placementRadius;
    private readonly I18TranslationHelper _i18n;
    private readonly IGameMailService _mail;
    private readonly IGameQuestService _quests;
    private readonly IGameObjectPlacer _placer;
    private readonly ProgressionService _progression;
    private readonly ILog _log;
    private readonly Func<ProgressionStep> _getStep;
    private readonly Func<bool> _isMainPlayer;
    private readonly Action<long, AnimalNoteQueueMailMessage>? _sendQueueMailMessage;

    private AnimalNotesSaveData _data = new();
    private bool _initialized;


    public AnimalNotesOrchestrator(
        ISaveDataStore store,
        IModDataLoader dataLoader,
        IGameStateReader game,
        I18TranslationHelper i18n,
        bool debugMode,
        int warnAfterDays,
        int placementRadius,
        IGameMailService mail,
        IGameQuestService quests,
        IGameObjectPlacer placer,
        ProgressionService progression,
        ILog log,
        Func<ProgressionStep> getStep,
        Func<bool> isMainPlayer,
        Action<long, AnimalNoteQueueMailMessage>? sendQueueMailMessage)
    {
        _store = store;
        _dataLoader = dataLoader;
        _game = game;
        _i18n = i18n;
        _debugMode = debugMode;
        _warnAfterDays = Math.Max(1, warnAfterDays);
        _placementRadius = Math.Max(1, placementRadius);
        _mail = mail;
        _quests = quests;
        _placer = placer;
        _progression = progression;
        _log = log;
        _getStep = getStep;
        _isMainPlayer = isMainPlayer;
        _sendQueueMailMessage = sendQueueMailMessage;
    }
}
