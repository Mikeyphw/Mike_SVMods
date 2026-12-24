using System;
using Mikew.NestCore.Helpers.Logging;
using StardewModdingAPI;
using StardewModdingAPI.Events;

using LogScopedHelper = Mikew.NestCore.Helpers.Logging.LogScopedHelper;
using ScopedLogCatalog = Mikew.NestCore.Helpers.Logging.ScopedLogCatalog;

namespace Mikew.NestCore.Helpers.Timing
{
    /// <summary>
    /// Queues actions to run on the next SMAPI update tick.
    /// </summary>
    public sealed class NextTickScheduler : IDisposable
    {
        private readonly IModHelper _helper;
        private readonly ILog _log;
        private readonly NextTickQueue _queue = new();
        private bool _subscribed;

        public NextTickScheduler(IModHelper helper, ILog log)
        {
            _helper = helper ?? throw new ArgumentNullException(nameof(helper));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            Subscribe();
        }

        public NextTickScheduler(IModHelper helper, IMonitor monitor)
            : this(helper, new SmapiLog(monitor))
        {
        }

        /// <summary>Posts work from any thread. Throws if this scheduler was disposed.</summary>
        public void Enqueue(Action action)
        {
            if (!TryEnqueue(action))
                throw new ObjectDisposedException(nameof(NextTickScheduler));
        }

        /// <summary>Posts work from any thread; returns false after disposal.</summary>
        public bool TryEnqueue(Action action) => _queue.TryEnqueue(action);

        /// <summary>Dispose on the game thread, dropping pending work.</summary>
        public void Dispose()
        {
            _queue.Dispose();
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed)
                return;

            _helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
                return;

            _helper.Events.GameLoop.UpdateTicked -= OnUpdateTicked;
            _subscribed = false;
        }

        private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
        {
            _queue.Drain(ex =>
                LogScopedHelper.Log(_log, ScopedLogCatalog.ModNestCoreCategory.Runtime, $"NextTick action failed.\n{ex}", LogLevel.Error));
        }
    }
}
