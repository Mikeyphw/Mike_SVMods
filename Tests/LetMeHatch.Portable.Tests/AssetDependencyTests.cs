using LetMeHatch.Core.Cloning;
using Xunit;

public sealed class AssetDependencyTests
{
    private static void Flush(CloneTextureInvalidationTracker tracker, Action<string> action)
        => Assert.True(tracker.FlushPending(action, (_, ex) => throw ex));

    [Fact]
    public void SourceIdentityDeduplicatesAndDoesNotInvalidateUnrelatedAtlas()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("Clone/A", new[] { "Maps\\Birds", "Data/Objects" });
        tracker.Track("Clone/B", new[] { "Maps/Cows", "Data/Objects" });
        Assert.True(tracker.QueueDependents(new[] { "maps/birds", "MAPS/BIRDS" }));
        Assert.True(tracker.QueueDependents(new[] { "Maps/Birds" }));
        var processed = new List<string>();
        Flush(tracker, processed.Add);
        Assert.Equal("Clone/A", Assert.Single(processed));
        Assert.Equal("Clone/B", Assert.Single(tracker.GetNames()));
        Assert.False(tracker.HasPending);
    }

    [Fact]
    public void ReplacingGenerationRemovesOldSourceEdgeAndKeepsNewMissingSource()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("clone", new[] { "old" });
        tracker.Track("clone", new[] { "missing/new" });
        Assert.False(tracker.QueueDependents(new[] { "old" }));
        Assert.True(tracker.QueueDependents(new[] { "missing/new" }));
        Flush(tracker, name => Assert.Equal("clone", name));
        Assert.Equal(0, tracker.Count);
    }

    [Fact]
    public void NestedAndCyclicDependenciesAreVisitedOnceAndRootNotInvalidatedAgain()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a", new[] { "root", "c" });
        tracker.Track("b", new[] { "a" });
        tracker.Track("c", new[] { "b", "c" });
        Assert.True(tracker.QueueDependents(new[] { "a" }));
        var processed = new List<string>();
        Flush(tracker, processed.Add);
        Assert.Equal(new[] { "b", "c" }, processed);
        Assert.Equal(new[] { "a" }, tracker.GetNames());
    }

    [Fact]
    public void DataInvalidationQueuesAllItsDependentsAndDoesNotLoadDuringNotification()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a", new[] { "Data/Objects" });
        tracker.Track("b", new[] { "Data/Objects", "Data/FarmAnimals" });
        tracker.Track("c", new[] { "Data/Monsters" });
        tracker.QueueDependents(new[] { "data/objects", "data/farmanimals" });
        Assert.Equal(3, tracker.Count);
        var processed = new List<string>();
        Flush(tracker, processed.Add);
        Assert.Equal(new[] { "a", "b" }, processed);
    }

    [Fact]
    public void SynchronousReloadAndNestedNotificationDoNotRepeatActiveBatch()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a", new[] { "root" });
        tracker.Track("b", new[] { "a" });
        tracker.Track("c", new[] { "other" });
        tracker.QueueDependents(new[] { "root" });
        var processed = new List<string>();
        Flush(tracker, name =>
        {
            processed.Add(name);
            tracker.Track(name, new[] { "root" });
            tracker.QueueDependents(new[] { "root", "other" });
            tracker.FlushPending(_ => throw new Exception("recursive flush"), (_, ex) => throw ex);
        });
        Assert.Equal(new[] { "a", "b" }, processed);
        Assert.True(tracker.HasPending);
        Flush(tracker, processed.Add);
        Assert.Equal(new[] { "a", "b", "c" }, processed);
        Assert.False(tracker.HasPending);
    }

    [Fact]
    public void FailureRetainsDependenciesAndRetriesOnlyFailedNames()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a", new[] { "root" });
        tracker.Track("b", new[] { "root" });
        tracker.QueueDependents(new[] { "root" });
        Assert.False(tracker.FlushPending(name => { if (name == "a") throw new Exception("temporary"); }, (_, _) => { }));
        Assert.Equal("a", Assert.Single(tracker.GetNames()));
        Assert.True(tracker.HasPending);
        Flush(tracker, name => Assert.Equal("a", name));
        Assert.False(tracker.HasPending);
    }

    [Fact]
    public void SessionFenceDropsQueuedWorkAndRejectsLateBatchRemainder()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a", new[] { "root" });
        tracker.Track("b", new[] { "root" });
        tracker.QueueDependents(new[] { "root" });
        Flush(tracker, name =>
        {
            Assert.Equal("a", name);
            tracker.ResetSession();
            tracker.Track("new", new[] { "root" });
        });
        Assert.False(tracker.HasPending);
        Assert.Equal("new", Assert.Single(tracker.GetNames()));
    }

    [Fact]
    public void TitleCleanupFailureCarriesOnlyResidualNamesNotOldEdges()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a", new[] { "old-source" });
        tracker.Track("b", new[] { "old-source" });
        tracker.Invalidate(name => { if (name == "a") throw new Exception("temporary"); }, (_, _) => { });
        tracker.ResetSession(retainNamesForRetry: true);
        Assert.False(tracker.QueueDependents(new[] { "old-source" }));
        Assert.True(tracker.HasPending);
        Flush(tracker, name => Assert.Equal("a", name));
        Assert.Equal(0, tracker.Count);
    }

    [Fact]
    public void ExplicitMatchingInvalidatesOnlySelectedGeneration()
    {
        var tracker = new CloneTextureInvalidationTracker();
        tracker.Track("a");
        tracker.Track("b");
        tracker.QueueMatching(name => name == "b");
        Flush(tracker, name => Assert.Equal("b", name));
        Assert.Equal("a", Assert.Single(tracker.GetNames()));
    }
}
