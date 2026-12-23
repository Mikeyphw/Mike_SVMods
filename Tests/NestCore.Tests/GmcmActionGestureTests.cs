using Mikew.NestCore.Integrations.Gmcm;
using Xunit;

namespace NestCore.Tests;

public sealed class GmcmActionGestureTests
{
    [Fact]
    public void ValidPressReleaseDispatchesExactlyOnce()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        Assert.False(gesture.TakePending(true));
        Assert.True(gesture.Release(1, true));
        Assert.True(gesture.TakePending(true));
        Assert.False(gesture.TakePending(true));
    }

    [Fact]
    public void HeldAndRepeatedPressDoNotActivate()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        gesture.Press(1, true);
        Assert.False(gesture.TakePending(true));
        Assert.True(gesture.Release(1, true));
        Assert.False(gesture.Release(1, true));
        Assert.True(gesture.TakePending(true));
        Assert.False(gesture.TakePending(true));
    }

    [Fact]
    public void DisabledPressCannotBeActivatedByLaterRelease()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, false);
        Assert.False(gesture.Release(1, true));
        Assert.False(gesture.TakePending(true));
    }

    [Fact]
    public void ReleaseOutsideOrDisabledCancels()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        Assert.False(gesture.Release(1, false));
        Assert.False(gesture.TakePending(true));
    }

    [Fact]
    public void DifferentButtonCannotCompleteGesture()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        Assert.False(gesture.Release(2, true));
        Assert.False(gesture.TakePending(true));
        Assert.True(gesture.Release(1, true));
        Assert.True(gesture.TakePending(true));
    }

    [Fact]
    public void CloseFocusLossOrScrollCancelsPress()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        gesture.Cancel();
        Assert.Null(gesture.PressedButton);
        Assert.False(gesture.Release(1, true));
    }

    [Fact]
    public void CloseOrResetBeforeDispatchCancelsPending()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        gesture.Release(1, true);
        gesture.Cancel();
        Assert.False(gesture.TakePending(true));
        gesture.Press(1, true);
        gesture.Release(1, true);
        Assert.True(gesture.TakePending(true));
    }

    [Fact]
    public void DispatchRevalidatesEligibilityAndDoesNotRetry()
    {
        var gesture = new GmcmActionGesture();
        gesture.Press(1, true);
        gesture.Release(1, true);
        Assert.False(gesture.TakePending(false));
        Assert.False(gesture.TakePending(true));
    }
}
