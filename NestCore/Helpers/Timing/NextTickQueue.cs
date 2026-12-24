// Game-independent queue used by the SMAPI scheduler.
using System;
using System.Collections.Generic;

namespace Mikew.NestCore.Helpers.Timing;

internal sealed class NextTickQueue : IDisposable
{
    private readonly object _gate = new();
    private Queue<Action> _pending = new();
    private bool _disposed;

    public bool TryEnqueue(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_gate)
        {
            if (_disposed)
                return false;

            _pending.Enqueue(action);
            return true;
        }
    }

    // Snapshot at tick start: work posted during callbacks belongs to the next tick.
    public void Drain(Action<Exception> onError)
    {
        Queue<Action> batch;
        lock (_gate)
        {
            if (_disposed)
                return;
            batch = _pending;
            _pending = new();
        }

        while (batch.Count != 0)
        {
            lock (_gate)
            {
                if (_disposed)
                    return;
            }

            try { batch.Dequeue()(); }
            catch (Exception ex) { onError(ex); }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _pending.Clear();
        }
    }
}
