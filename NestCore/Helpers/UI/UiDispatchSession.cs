using System;
using System.Diagnostics;
using System.Threading;
using Mikew.NestCore.Helpers.Timing;
using StardewModdingAPI;
using StardewModdingAPI.Events;

namespace Mikew.NestCore.Helpers.UI;

/// <summary>Screen-bound lifetime for one view. Worker posts never read SMAPI/game state.</summary>
public sealed class UiDispatchSession : IDisposable
{
    private readonly IGameLoopEvents _events;
    private readonly NextTickQueue _queue = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private readonly int _screen = Context.ScreenId;
    private int _disposed;
    public CancellationToken Token { get; }
    public bool IsOwner => Volatile.Read(ref _disposed) == 0 &&
        Environment.CurrentManagedThreadId == _thread && Context.ScreenId == _screen;

    public UiDispatchSession(IGameLoopEvents events)
    {
        _events = events;
        Token = _cancellation.Token;
        events.UpdateTicked += OnTick;
        events.ReturnedToTitle += OnTitle;
        events.SaveLoaded += OnLoad;
    }

    public bool TryPost(Action action) => Volatile.Read(ref _disposed) == 0 && _queue.TryEnqueue(action);

    private void OnTick(object? sender, UpdateTickedEventArgs e)
    {
        if (IsOwner) _queue.Drain(ex => Trace.TraceError("UI dispatch: {0}", ex));
    }
    private void OnTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        if (IsOwner) Dispose();
    }
    private void OnLoad(object? sender, SaveLoadedEventArgs e)
    {
        if (IsOwner) Dispose();
    }

    // Called by the owning handle on the game thread, before upstream/deferred resource teardown.
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _queue.Dispose();
        _events.UpdateTicked -= OnTick;
        _events.ReturnedToTitle -= OnTitle;
        _events.SaveLoaded -= OnLoad;
        try { _cancellation.Cancel(); }
        catch (AggregateException ex) { Trace.TraceError("UI cancellation: {0}", ex); }
        finally { _cancellation.Dispose(); }
    }
}
