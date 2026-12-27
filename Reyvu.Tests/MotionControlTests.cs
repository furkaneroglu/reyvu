using Reyvu.Core;

namespace Reyvu.Tests;

public class MotionControlTests
{
    static readonly DateTime T0 = new(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void DisabledOrUnsupported_NeverActivates()
    {
        var ctrl = new MotionPerformanceController();
        var d1 = ctrl.Evaluate(new PlaybackTelemetry(30, 60, 0, 0, 0, 0, false), T0);
        Assert.False(d1.EffectiveEnabled);

        ctrl.SetUserEnabled(true, T0);
        ctrl.SetBackendSupported(false);
        var d2 = ctrl.Evaluate(new PlaybackTelemetry(30, 60, 0, 0, 0, 0, false), T0.AddSeconds(1));
        Assert.False(d2.EffectiveEnabled);
        Assert.True(ctrl.UserEnabled);
    }

    [Theory]
    [InlineData(15, 60, true)]
    [InlineData(23.976, 60, true)]
    [InlineData(24, 144, true)]
    [InlineData(25, 200, true)]
    [InlineData(29.97, 60, true)]
    [InlineData(30, 60, true)]
    [InlineData(60, 60, false)]
    [InlineData(50, 60, false)]
    [InlineData(0, 144, false)]
    public void SourceEligibility_MatchesRefreshRatio(double sourceFps, double hz, bool expected)
    {
        Assert.Equal(expected, MotionPerformanceController.IsSourceEligible(sourceFps, hz));
    }

    [Fact]
    public void UpdateDisplayHz_SelectsFastTierAtHighRefreshAndFlushes()
    {
        var ctrl = new MotionPerformanceController();
        ctrl.SetUserEnabled(true, T0);
        Assert.Equal(MotionQualityTier.High, ctrl.EffectiveTier);

        Assert.True(ctrl.UpdateDisplayHz(200, T0.AddSeconds(1)));
        Assert.Equal(200, ctrl.TargetDisplayHz);
        Assert.Equal(MotionQualityTier.Fast, ctrl.EffectiveTier);
        Assert.True(ctrl.IsTransitionFlushing);

        var during = ctrl.Evaluate(new PlaybackTelemetry(30, 200, 0, 0, 0, 0, false), T0.AddMilliseconds(1100));
        Assert.False(during.EffectiveEnabled);

        var after = ctrl.Evaluate(new PlaybackTelemetry(30, 200, 0, 0, 0, 0, false), T0.AddMilliseconds(1300));
        Assert.True(after.EffectiveEnabled);

        Assert.True(ctrl.UpdateDisplayHz(144, T0.AddSeconds(2)));
        Assert.Equal(144, ctrl.TargetDisplayHz);
        Assert.Equal(MotionQualityTier.Fast, ctrl.EffectiveTier);
    }

    [Fact]
    public void TransitionFlush_TemporarilySuppressesMotionThenResumes()
    {
        var ctrl = new MotionPerformanceController();
        ctrl.SetUserEnabled(true, T0);
        ctrl.BeginTransitionFlush(T0, TimeSpan.FromMilliseconds(300));

        Assert.False(ctrl.Evaluate(new PlaybackTelemetry(24, 60, 0, 0, 0, 0, false), T0.AddMilliseconds(150)).EffectiveEnabled);
        Assert.True(ctrl.Evaluate(new PlaybackTelemetry(24, 60, 0, 0, 0, 0, false), T0.AddMilliseconds(350)).EffectiveEnabled);
    }

    [Fact]
    public void BriefLoadSpike_DoesNotDegradeTier()
    {
        var ctrl = new MotionPerformanceController();
        ctrl.SetUserEnabled(true, T0);
        var t = T0.AddSeconds(1);
        ctrl.Evaluate(new PlaybackTelemetry(30, 60, 0, 0, 0, 0, true), t);

        // Two stressed windows (below threshold of 3)
        ctrl.Evaluate(new PlaybackTelemetry(30, 60, 5, 0, 0, 0, true), t.AddSeconds(1));
        ctrl.Evaluate(new PlaybackTelemetry(30, 60, 10, 0, 0, 0, true), t.AddSeconds(2));
        Assert.Equal(MotionQualityTier.High, ctrl.EffectiveTier);

        // Clean window resets streak
        ctrl.Evaluate(new PlaybackTelemetry(30, 60, 10, 0, 0, 0, true), t.AddSeconds(3));
        Assert.Equal(MotionQualityTier.High, ctrl.EffectiveTier);

        // Another single spike still does not degrade
        ctrl.Evaluate(new PlaybackTelemetry(30, 60, 20, 0, 0, 0, true), t.AddSeconds(4));
        Assert.Equal(MotionQualityTier.High, ctrl.EffectiveTier);
    }

    [Fact]
    public void SustainedLoad_DegradesStepwiseWithoutMutatingUserPreference()
    {
        var ctrl = new MotionPerformanceController();
        ctrl.SetUserEnabled(true, T0);
        var t = T0.AddSeconds(1);
        long drops = 0;
        ctrl.Evaluate(new PlaybackTelemetry(30, 60, drops, 0, 0, 0, true), t);

        void FeedStress(int windows)
        {
            for (int i = 0; i < windows; i++)
            {
                t = t.AddSeconds(1);
                drops += 5;
                ctrl.Evaluate(new PlaybackTelemetry(30, 60, drops, 0, 0, 0, true), t);
            }
        }

        FeedStress(3);
        Assert.Equal(MotionQualityTier.Balanced, ctrl.EffectiveTier);
        FeedStress(3);
        Assert.Equal(MotionQualityTier.Fast, ctrl.EffectiveTier);
        FeedStress(3);
        Assert.Equal(MotionQualityTier.TemporarilyPaused, ctrl.EffectiveTier);
        Assert.True(ctrl.IsTemporarilyPaused);
        Assert.True(ctrl.UserEnabled);

        // Recover after sustained clean windows
        for (int i = 0; i < MotionPerformanceController.CleanWindowsToResumeFromPause; i++)
        {
            t = t.AddSeconds(1);
            ctrl.Evaluate(new PlaybackTelemetry(30, 60, drops, 0, 0, 0, false), t);
        }
        Assert.Equal(MotionQualityTier.Fast, ctrl.EffectiveTier);
        Assert.Equal(1, ctrl.RecoveryCount);
        Assert.True(ctrl.UserEnabled);

        // Second pause + recovery hits max cap (2)
        FeedStress(3);
        Assert.Equal(MotionQualityTier.TemporarilyPaused, ctrl.EffectiveTier);
        for (int i = 0; i < MotionPerformanceController.CleanWindowsToResumeFromPause; i++)
        {
            t = t.AddSeconds(1);
            ctrl.Evaluate(new PlaybackTelemetry(30, 60, drops, 0, 0, 0, false), t);
        }
        Assert.Equal(MotionQualityTier.Fast, ctrl.EffectiveTier);
        Assert.Equal(2, ctrl.RecoveryCount);

        // Third pause stays paused for remainder of session (prevents endless oscillation)
        FeedStress(3);
        Assert.Equal(MotionQualityTier.TemporarilyPaused, ctrl.EffectiveTier);
        for (int i = 0; i < 20; i++)
        {
            t = t.AddSeconds(1);
            ctrl.Evaluate(new PlaybackTelemetry(30, 60, drops, 0, 0, 0, false), t);
        }
        Assert.Equal(MotionQualityTier.TemporarilyPaused, ctrl.EffectiveTier);
        Assert.True(ctrl.UserEnabled);
    }

    [Fact]
    public void SevereAvSyncDrift_ImmediatelyPausesMotionInTwoWindows()
    {
        var ctrl = new MotionPerformanceController();
        ctrl.SetUserEnabled(true, T0);
        var t = T0.AddSeconds(1);
        ctrl.Evaluate(new PlaybackTelemetry(24, 60, 0, 0, 0, 0, true), t);
        Assert.Equal(MotionQualityTier.High, ctrl.EffectiveTier);

        var d1 = ctrl.Evaluate(new PlaybackTelemetry(24, 60, 0, 0, 0, 190.0, true), t.AddSeconds(1));
        Assert.Equal(MotionQualityTier.High, d1.EffectiveTier);

        var d2 = ctrl.Evaluate(new PlaybackTelemetry(24, 60, 0, 0, 0, 190.0, true), t.AddSeconds(2));
        Assert.Equal(MotionQualityTier.TemporarilyPaused, d2.EffectiveTier);
        Assert.False(d2.EffectiveEnabled);
        Assert.Equal("degraded_avsync_pause", d2.Reason);
        Assert.True(ctrl.UserEnabled);
    }

    [Fact]
    public void HardResyncGuard_TriggersAfterThreeSevereWindows_RespectsCooldownAndSkipsLive()
    {
        var ctrl = new MotionPerformanceController();
        var t = T0;

        // Live streams never trigger VOD hard resync
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: true, isPlaying: true, t));
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: true, isPlaying: true, t.AddSeconds(1)));
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: true, isPlaying: true, t.AddSeconds(2)));

        // VOD: two severe windows + clean resets streak
        Assert.False(ctrl.ShouldTriggerHardResync(320, isLive: false, isPlaying: true, t.AddSeconds(3)));
        Assert.False(ctrl.ShouldTriggerHardResync(-320, isLive: false, isPlaying: true, t.AddSeconds(4)));
        Assert.False(ctrl.ShouldTriggerHardResync(20, isLive: false, isPlaying: true, t.AddSeconds(5)));

        // Three consecutive severe windows trigger resync
        Assert.False(ctrl.ShouldTriggerHardResync(300, isLive: false, isPlaying: true, t.AddSeconds(6)));
        Assert.False(ctrl.ShouldTriggerHardResync(310, isLive: false, isPlaying: true, t.AddSeconds(7)));
        Assert.True(ctrl.ShouldTriggerHardResync(340, isLive: false, isPlaying: true, t.AddSeconds(8)));

        // Cooldown prevents repeating within 30s
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: false, isPlaying: true, t.AddSeconds(15)));
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: false, isPlaying: true, t.AddSeconds(20)));
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: false, isPlaying: true, t.AddSeconds(25)));

        // After cooldown elapses, three consecutive windows can trigger again
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: false, isPlaying: true, t.AddSeconds(39)));
        Assert.False(ctrl.ShouldTriggerHardResync(350, isLive: false, isPlaying: true, t.AddSeconds(40)));
        Assert.True(ctrl.ShouldTriggerHardResync(350, isLive: false, isPlaying: true, t.AddSeconds(41)));
    }
}
