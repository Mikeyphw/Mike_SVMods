using System;
using System.Collections.Generic;
using Mikew.NestCore.Helpers.Logging;
using Mikew.NestCore.Helpers.Timing;
using StardewModdingAPI;

using LogScopedHelper = Mikew.NestCore.Helpers.Logging.LogScopedHelper;
using ScopedLogCatalog = Mikew.NestCore.Helpers.Logging.ScopedLogCatalog;

namespace Mikew.NestCore.Helpers.Content
{
    /// <summary>
    /// Batches invalidate requests and flushes them on the next tick to avoid spamming.
    /// </summary>
    public sealed class AssetInvalidationBatcher : IDisposable
    {
        private readonly IModHelper _helper;
        private readonly ILog _log;
        private readonly NextTickScheduler _nextTick;
        private readonly Dictionary<string, int> _pending = new(AssetNameIdentity.Comparer);
        private readonly object _gate = new();
        private readonly HashSet<string> _active = new(AssetNameIdentity.Comparer);
        private readonly bool _ownsScheduler;
        private long _epoch;
        private long _ticket;
        private bool _flushing;
        private bool _disposed;
        private bool _flushQueued;

        public AssetInvalidationBatcher(IModHelper helper, ILog log, NextTickScheduler? nextTick = null)
        {
            _helper = helper ?? throw new ArgumentNullException(nameof(helper));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _ownsScheduler = nextTick is null;
            _nextTick = nextTick ?? new NextTickScheduler(_helper, _log);
        }

        public AssetInvalidationBatcher(IModHelper helper, IMonitor monitor, NextTickScheduler? nextTick = null)
            : this(helper, new SmapiLog(monitor), nextTick)
        {
        }

        public void Request(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName)) return;
            lock (_gate)
            {
                if (_disposed) return;
                var name = AssetNameIdentity.Normalize(assetName);
                if (_active.Contains(name)) return;
                _pending.TryAdd(name, 0);
                Schedule();
            }
        }

        // Caller holds _gate. A queued callback is bound to this session and ticket.
        private void Schedule()
        {
            if (_flushQueued || _pending.Count == 0 || _disposed) return;
            _flushQueued = true;
            var epoch = _epoch;
            var ticket = ++_ticket;
            if (!_nextTick.TryEnqueue(() => FlushCore(epoch, ticket)))
                _flushQueued = false;
        }

        public void Flush()
        {
            long epoch, ticket;
            lock (_gate)
            {
                if (_disposed || _flushing) return;
                epoch = _epoch;
                ticket = ++_ticket;
            }
            FlushCore(epoch, ticket);
        }

        private void FlushCore(long epoch, long ticket)
        {
            KeyValuePair<string, int>[] batch;
            lock (_gate)
            {
                if (_disposed || epoch != _epoch || ticket != _ticket) return;
                _flushQueued = false;
                if (_flushing) { Schedule(); return; }
                _flushing = true;
                batch = _pending.ToArray();
                _active.UnionWith(_pending.Keys);
                _pending.Clear();
            }
            try
            {
                foreach (var (name, attempts) in batch)
                {
                    lock (_gate)
                        if (_disposed || epoch != _epoch) break;
                    try { _helper.GameContent.InvalidateCache(name); }
                    catch (Exception ex)
                    {
                        // A transient failure gets two retries, without blocking other names.
                        lock (_gate)
                            if (!_disposed && epoch == _epoch && attempts < 2)
                                _pending.TryAdd(name, attempts + 1);
                        LogScopedHelper.Log(_log, ScopedLogCatalog.ModNestCoreCategory.Content,
                            $"Failed to invalidate '{name}' (attempt {attempts + 1}).\n{ex}", LogLevel.Error);
                    }
                }
            }
            finally
            {
                lock (_gate)
                {
                    _flushing = false;
                    _active.Clear();
                    Schedule();
                }
            }
        }

        public void ResetPending()
        {
            lock (_gate)
            {
                _epoch++;
                _ticket++;
                _pending.Clear();
                _active.Clear();
                _flushQueued = false;
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _disposed = true;
                ResetPending();
            }
            if (_ownsScheduler) _nextTick.Dispose();
        }
    }
}
