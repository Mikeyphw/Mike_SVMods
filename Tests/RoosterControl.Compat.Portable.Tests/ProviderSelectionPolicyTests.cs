using System;
using System.Linq;
using RoosterControl.Application.Compat;
using Xunit;

namespace RoosterControl.Compat.Portable.Tests;

public sealed class ProviderSelectionPolicyTests
{
    private static readonly string[] Catalog = { "alpha", "beta", "gamma" };
    private static CompatSelectionState State(params string[] ids) => new() { EnabledRoosterSources = ids.ToList() };

    [Fact]
    public void AllUnchangedDoesNotPersist()
    {
        var state = State(Catalog);
        Assert.Equal(ProviderSelectionPolicy.All, ProviderSelectionPolicy.Current(state.EnabledRoosterSources, Catalog));
        Assert.True(ProviderSelectionPolicy.TryResolve(null, Catalog, Catalog, state.EnabledRoosterSources, out var ids));
        var candidate = State(ids);
        Assert.False(ProviderSelectionPolicy.Commit(state, candidate, _ => throw new Exception("unexpected write")));
    }

    [Fact]
    public void AllToSingleThenAllWritesExactlyOncePerChange()
    {
        var state = State(Catalog);
        var writes = 0;
        foreach (var choice in new[] { ProviderSelectionPolicy.Single("beta"), ProviderSelectionPolicy.All })
        {
            Assert.True(ProviderSelectionPolicy.TryResolve(choice, Catalog, Catalog, state.EnabledRoosterSources, out var ids));
            var candidate = State(ids);
            Assert.True(ProviderSelectionPolicy.Commit(state, candidate, _ => writes++));
            Assert.False(ProviderSelectionPolicy.Commit(state, candidate, _ => writes++));
        }
        Assert.Equal(2, writes);
        Assert.Equal(Catalog, state.EnabledRoosterSources);
    }

    [Fact]
    public void ExistingSubsetAndUnknownRemainKeep()
    {
        foreach (var ids in new[] { new[] { "alpha", "gamma" }, new[] { "removed" }, Array.Empty<string>() })
        {
            Assert.Equal(ProviderSelectionPolicy.Keep, ProviderSelectionPolicy.Current(ids, Catalog));
            Assert.True(ProviderSelectionPolicy.TryResolve(ProviderSelectionPolicy.Keep, Catalog, Catalog, ids, out var selected));
            Assert.Equal(ids, selected);
        }
    }

    [Fact]
    public void CatalogReorderDoesNotChangeChoice()
    {
        Assert.True(ProviderSelectionPolicy.TryResolve(ProviderSelectionPolicy.Single("BETA"), Catalog,
            Catalog.Reverse(), Catalog, out var ids));
        Assert.Equal(new[] { "beta" }, ids);
    }

    [Fact]
    public void RemovedProviderAndChangedAllCatalogAreRejected()
    {
        foreach (var choice in new[] { ProviderSelectionPolicy.Single("beta"), ProviderSelectionPolicy.All })
        {
            Assert.False(ProviderSelectionPolicy.TryResolve(choice, Catalog, new[] { "alpha" }, Catalog, out var ids));
            Assert.Equal(Catalog, ids);
        }
    }

    [Fact]
    public void EmptyCatalogAndBadTokenDoNotOverwriteState()
    {
        Assert.False(ProviderSelectionPolicy.TryResolve(ProviderSelectionPolicy.All, Array.Empty<string>(),
            Array.Empty<string>(), Catalog, out var ids));
        Assert.Equal(Catalog, ids);
        Assert.False(ProviderSelectionPolicy.TryResolve("", Catalog, Catalog, Catalog, out ids));
        Assert.Equal(Catalog, ids);
    }

    [Fact]
    public void ReservedTokenLikeProviderIdsCannotCollide()
    {
        var ids = new[] { "__ALL__", "__KEEP__", "provider:alpha" };
        foreach (var id in ids)
        {
            Assert.True(ProviderSelectionPolicy.TryResolve(ProviderSelectionPolicy.Single(id), ids, ids, ids, out var selected));
            Assert.Equal(new[] { id }, selected);
        }
    }

    [Fact]
    public void WriteFailureLeavesLiveStateUntouched()
    {
        var state = State(Catalog);
        state.SelectedEggSources[EggKind.BrownEgg] = "old";
        var candidate = ProviderSelectionPolicy.Copy(state);
        candidate.SelectedEggSources[EggKind.BrownEgg] = "new";
        candidate.EnabledRoosterSources.Clear();
        Assert.Throws<InvalidOperationException>(() => ProviderSelectionPolicy.Commit(state, candidate,
            _ => throw new InvalidOperationException("write failed")));
        Assert.Equal("old", state.SelectedEggSources[EggKind.BrownEgg]);
        Assert.Equal(Catalog, state.EnabledRoosterSources);
    }

    [Fact]
    public void DiscardedDraftAndUnrelatedEggEditPreserveSubset()
    {
        var state = State("alpha", "gamma");
        var draft = ProviderSelectionPolicy.Copy(state);
        draft.EnabledRoosterSources = Catalog.ToList();
        Assert.Equal(new[] { "alpha", "gamma" }, state.EnabledRoosterSources);
        var candidate = ProviderSelectionPolicy.Copy(state);
        candidate.SelectedEggSources[EggKind.BrownEgg] = "new";
        var writes = 0;
        Assert.True(ProviderSelectionPolicy.Commit(state, candidate, _ => writes++));
        Assert.Equal(1, writes);
        Assert.Equal(new[] { "alpha", "gamma" }, state.EnabledRoosterSources);
    }

    [Fact]
    public void EquivalentSingleAndCaseInsensitiveSetDoNotPersist()
    {
        Assert.False(ProviderSelectionPolicy.Commit(State("alpha"), State("ALPHA"), _ => throw new Exception()));
        Assert.False(ProviderSelectionPolicy.Commit(State("beta", "alpha"), State("ALPHA", "BETA"), _ => throw new Exception()));
    }

    [Fact]
    public void ReopenedDraftUsesLiveProviderCatalogAndPreservesEggChoice()
    {
        var owner = State(Catalog);
        var original = ProviderSelectionPolicy.Copy(owner);
        owner.SelectedEggSources[EggKind.BrownEgg] = "updated";
        Assert.False(ProviderSelectionPolicy.SameState(original, owner));
        var changed = new[] { "alpha", "gamma" };
        Assert.False(ProviderSelectionPolicy.TryResolve(ProviderSelectionPolicy.Single("beta"),
            Catalog, changed, owner.EnabledRoosterSources, out _));
        var reopened = ProviderSelectionPolicy.Copy(owner);
        Assert.True(ProviderSelectionPolicy.TryResolve(ProviderSelectionPolicy.All, changed, changed,
            reopened.EnabledRoosterSources, out var ids));
        reopened.EnabledRoosterSources = ids.ToList();
        int writes = 0;
        Assert.True(ProviderSelectionPolicy.Commit(owner, reopened, _ => writes++));
        Assert.False(ProviderSelectionPolicy.Commit(owner, reopened, _ => writes++));
        Assert.Equal(1, writes);
        Assert.Equal(changed, owner.EnabledRoosterSources);
        Assert.Equal("updated", owner.SelectedEggSources[EggKind.BrownEgg]);
    }
}
