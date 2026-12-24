using EggsInWild.Core.Content;
using Xunit;

public sealed class IncubatorRefreshTests
{
    [Fact]
    public void FernChangesBothWaysButUnchangedSettingsDoNotRefresh()
    {
        var policy = new IncubatorRefreshPolicy();
        Assert.True(policy.Observe(true, true));
        Assert.False(policy.Observe(true, true));
        Assert.True(policy.Observe(true, false));
        Assert.False(policy.Observe(true, false));
        Assert.True(policy.Observe(true, true));
    }

    [Fact]
    public void ProgressionAndSessionChangesRefreshBaseAsset()
    {
        var policy = new IncubatorRefreshPolicy();
        Assert.True(policy.Observe(false, true));
        Assert.True(policy.Observe(true, true));
        Assert.True(policy.Observe(true, true, force: true));
        policy.Reset();
        Assert.True(policy.Observe(true, true));
    }

    [Fact]
    public void RuleTargetsAreExactAndOptional()
    {
        Assert.Equal(new[] { "Mods/Pack/bigcraftables/wildeggincubator", "Data/BigCraftables" },
            IncubatorRefreshPolicy.Targets("Pack", false));
        Assert.Equal(new[] { "Mods/Pack/bigcraftables/wildeggincubator", "Data/BigCraftables", "Data/CraftingRecipes", "Data/Machines" },
            IncubatorRefreshPolicy.Targets("Pack", true));
    }
}
