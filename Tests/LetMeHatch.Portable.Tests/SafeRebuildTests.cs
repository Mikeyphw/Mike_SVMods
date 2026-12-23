using Mikew.NestCore.Integrations.Gmcm;
using Mikew.NestCore.Integrations.StardewUI;
using Mikew.NestCore.Integrations.StardewUI.Dsl;
using Xunit;

public sealed class SafeRebuildTests
{
    [Fact]
    public void GmcmBuildFailureRestoresConfirmedPreviousDefinition()
    {
        var state = new GmcmRegistration<string>();
        var operations = new List<string>();
        void Register(string value) => operations.Add("register:" + value);
        void Build(string value)
        {
            operations.Add("build:" + value);
            if (value == "bad") throw new InvalidOperationException();
        }
        void Remove() => operations.Add("remove");
        state.Replace("good", Register, Build, Remove, _ => { });
        Assert.Throws<InvalidOperationException>(() => state.Replace("bad", Register, Build, Remove, _ => { }));
        Assert.Equal("good", state.Current);
        Assert.False(state.IsUncertain);
        Assert.Equal(new[] { "register:good", "build:good", "remove", "register:bad", "build:bad",
            "remove", "register:good", "build:good" }, operations);
    }

    [Fact]
    public void GmcmUnknownRegisterFailureNeverUnregistersUnconfirmedOwner()
    {
        var state = new GmcmRegistration<string>();
        int removes = 0;
        Assert.Throws<InvalidOperationException>(() => state.Replace("bad", _ => throw new InvalidOperationException(),
            _ => { }, () => removes++, _ => { }));
        state.Remove(() => removes++);
        Assert.True(state.IsUncertain);
        Assert.Null(state.Current);
        Assert.Equal(0, removes);
        Assert.Throws<InvalidOperationException>(() => state.Replace("retry", _ => { }, _ => { }, () => removes++, _ => { }));
    }

    [Fact]
    public void GmcmRemovalFailureFencesSubsequentRegistration()
    {
        var state = new GmcmRegistration<string>();
        int registrations = 0;
        state.Replace("good", _ => registrations++, _ => { }, () => { }, _ => { });
        Assert.Throws<InvalidOperationException>(() => state.Replace("new", _ => registrations++, _ => { },
            () => throw new InvalidOperationException(), _ => { }));
        Assert.True(state.IsUncertain);
        Assert.Null(state.Current);
        Assert.Equal(1, registrations);
    }

    [Fact]
    public void MappingDedupAndConflictPreflight()
    {
        var ledger = new AssetRegistrationLedger();
        var view = new AssetRegistrationLedger.Mapping("views", "Mods/X/Views", "/root/views");
        int calls = 0;
        ledger.Register(new[] { view }, _ => calls++);
        ledger.Register(new[] { view with { Prefix = "mods/x/views" } }, _ => calls++);
        var sprites = new AssetRegistrationLedger.Mapping("sprites", "Mods/X/Sprites", "/root/sprites");
        Assert.Throws<InvalidOperationException>(() => ledger.Register(new[] { sprites, view with { Directory = "/other" } }, _ => calls++));
        Assert.Equal(1, calls);
        ledger.Register(new[] { view, sprites }, _ => calls++);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void MappingFailureFencesRetry()
    {
        var ledger = new AssetRegistrationLedger();
        var view = new AssetRegistrationLedger.Mapping("views", "Mods/X/Views", "/root/views");
        int calls = 0;
        Assert.Throws<InvalidOperationException>(() => ledger.Register(new[] { view }, _ => { calls++; throw new InvalidOperationException(); }));
        Assert.Throws<InvalidOperationException>(() => ledger.Register(new[] { view }, _ => calls++));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void PreloadOnceAndIncrementalModelTypes()
    {
        var ledger = new AssetRegistrationLedger();
        int assets = 0;
        var types = new List<Type>();
        ledger.PreloadAssets(() => assets++);
        ledger.PreloadAssets(() => assets++);
        ledger.PreloadModels(new[] { typeof(string), typeof(string) }, types.AddRange);
        ledger.PreloadModels(new[] { typeof(string), typeof(int) }, types.AddRange);
        Assert.Equal(1, assets);
        Assert.Equal(new[] { typeof(string), typeof(int) }, types);
    }

}
