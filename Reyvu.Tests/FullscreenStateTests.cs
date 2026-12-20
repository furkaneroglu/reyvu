using Reyvu.Core;

namespace Reyvu.Tests;

public sealed class FullscreenStateTests
{
    [Fact]
    public void HidesAfterThreeSecondsAndWakesOnActivity()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var state = new FullscreenChromeState(TimeSpan.FromSeconds(3));

        state.EnterFullscreen(t0);
        Assert.True(state.IsFullscreen);
        Assert.True(state.ChromeVisible);

        Assert.False(state.Evaluate(t0.AddMilliseconds(2900)));
        Assert.True(state.ChromeVisible);

        Assert.True(state.Evaluate(t0.AddSeconds(3)));
        Assert.False(state.ChromeVisible);

        Assert.True(state.NotifyActivity(t0.AddSeconds(4)));
        Assert.True(state.ChromeVisible);

        Assert.False(state.Evaluate(t0.AddSeconds(6.5)));
        Assert.True(state.Evaluate(t0.AddSeconds(7.1)));
        Assert.False(state.ChromeVisible);
    }

    [Fact]
    public void DraggingPreventsAutoHideAndRestartsTimerOnRelease()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var state = new FullscreenChromeState(TimeSpan.FromSeconds(3));

        state.EnterFullscreen(t0);
        state.SetDragging(true, t0.AddSeconds(1));

        Assert.False(state.Evaluate(t0.AddSeconds(10)));
        Assert.True(state.ChromeVisible);

        state.SetDragging(false, t0.AddSeconds(10));
        Assert.False(state.Evaluate(t0.AddSeconds(12.5)));
        Assert.True(state.ChromeVisible);

        Assert.True(state.Evaluate(t0.AddSeconds(13.1)));
        Assert.False(state.ChromeVisible);
    }

    [Fact]
    public void ExitFullscreenAlwaysRestoresChrome()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var state = new FullscreenChromeState(TimeSpan.FromSeconds(3));

        state.EnterFullscreen(t0);
        state.Evaluate(t0.AddSeconds(4));
        Assert.False(state.ChromeVisible);

        Assert.True(state.ExitFullscreen());
        Assert.False(state.IsFullscreen);
        Assert.True(state.ChromeVisible);
    }

    [Fact]
    public void MenuOpenPreventsAutoHideAndRestartsTimerOnClose()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var state = new FullscreenChromeState(TimeSpan.FromSeconds(3));

        state.EnterFullscreen(t0);
        state.SetMenuOpen(true, t0.AddSeconds(1));

        Assert.False(state.Evaluate(t0.AddSeconds(12)));
        Assert.True(state.ChromeVisible);

        state.SetMenuOpen(false, t0.AddSeconds(12));
        Assert.False(state.Evaluate(t0.AddSeconds(14.5)));
        Assert.True(state.ChromeVisible);

        Assert.True(state.Evaluate(t0.AddSeconds(15.1)));
        Assert.False(state.ChromeVisible);
    }

    [Fact]
    public void PointerTrackerIgnoresInitialSeedAndOnePixelJitter()
    {
        var tracker = new PointerMotionTracker(thresholdPx: 2);
        tracker.Seed(500, 400);

        Assert.False(tracker.Update(500, 400));
        Assert.False(tracker.Update(501, 400));
        Assert.False(tracker.Update(500, 401));
        Assert.True(tracker.Update(502, 400));
        Assert.False(tracker.Update(502, 400));
        Assert.True(tracker.Update(502, 404));
    }
}
