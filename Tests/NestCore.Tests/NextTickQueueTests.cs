using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Mikew.NestCore.Helpers.Timing;
using Xunit;

namespace NestCore.Tests;

public sealed class NextTickQueueTests
{
    [Fact]
    public void Drain_PreservesFifoAndDefersReentrantWork()
    {
        using var queue = new NextTickQueue();
        var seen = new List<int>();
        queue.TryEnqueue(() =>
        {
            seen.Add(1);
            queue.TryEnqueue(() => seen.Add(3));
        });
        queue.TryEnqueue(() => seen.Add(2));
        queue.Drain(ex => throw ex);
        Assert.Equal(new[] { 1, 2 }, seen);
        queue.Drain(ex => throw ex);
        Assert.Equal(new[] { 1, 2, 3 }, seen);
    }

    [Fact]
    public async Task ConcurrentProducers_RunExactlyOnceWhenTickDrains()
    {
        using var queue = new NextTickQueue();
        var seen = new ConcurrentBag<int>();
        await Task.WhenAll(System.Linq.Enumerable.Range(0, 100)
            .Select(i => Task.Run(() => Assert.True(queue.TryEnqueue(() => seen.Add(i))))));
        Assert.Empty(seen);
        queue.Drain(ex => throw ex);
        Assert.Equal(System.Linq.Enumerable.Range(0, 100), seen.OrderBy(x => x));
    }

    [Fact]
    public void Disposal_DropsPendingAndRejectsLaterWork()
    {
        var queue = new NextTickQueue();
        var called = false;
        queue.TryEnqueue(() => called = true);
        queue.Dispose();
        queue.Dispose();
        Assert.False(queue.TryEnqueue(() => called = true));
        queue.Drain(ex => throw ex);
        Assert.False(called);
    }

    [Fact]
    public void Drain_ExceptionDoesNotBlockRemainingWork()
    {
        using var queue = new NextTickQueue();
        var errors = new List<Exception>();
        var called = false;
        queue.TryEnqueue(() => throw new InvalidOperationException("test"));
        queue.TryEnqueue(() => called = true);
        queue.Drain(errors.Add);
        Assert.IsType<InvalidOperationException>(Assert.Single(errors));
        Assert.True(called);
    }

    [Fact]
    public void DisposeDuringDrain_DropsRemainingBatch()
    {
        var queue = new NextTickQueue();
        var called = false;
        queue.TryEnqueue(queue.Dispose);
        queue.TryEnqueue(() => called = true);
        queue.Drain(ex => throw ex);
        Assert.False(called);
    }
}
