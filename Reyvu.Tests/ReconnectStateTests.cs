using Reyvu.Core;

namespace Reyvu.Tests;

public sealed class ReconnectStateTests
{
    [Fact]
    public void ExponentialBackoffIsBoundedAndExhaustsAtMaxAttempts()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var ctrl = new LiveReconnectController(
            maxAttempts: 5,
            baseDelay: TimeSpan.FromSeconds(1),
            maxDelay: TimeSpan.FromSeconds(10));

        ctrl.BeginSession(Kind.Live, t0);

        TimeSpan[] expected =
        [
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(4),
            TimeSpan.FromSeconds(8),
            TimeSpan.FromSeconds(10)
        ];

        for (int i = 0; i < expected.Length; i++)
        {
            Assert.True(ctrl.TryScheduleReconnect("Bağlantı koptu", t0.AddSeconds(i), out var delay, out var attempt));
            Assert.Equal(i + 1, attempt);
            Assert.Equal(expected[i], delay);
            Assert.Equal(ReconnectPhase.WaitingRetry, ctrl.Phase);
            ctrl.MarkAttemptStarted(t0.AddSeconds(i + 1));
            Assert.Equal(ReconnectPhase.Reconnecting, ctrl.Phase);
        }

        Assert.False(ctrl.TryScheduleReconnect("Bağlantı koptu", t0.AddSeconds(20), out _, out _));
        Assert.Equal(ReconnectPhase.Exhausted, ctrl.Phase);
        Assert.Contains("5/5", ctrl.FormatStatus(t0.AddSeconds(20)));

        // Manual retry restarts cleanly from exhausted state
        ctrl.BeginManualRetry(t0.AddSeconds(21));
        Assert.Equal(ReconnectPhase.Reconnecting, ctrl.Phase);
        Assert.Equal(1, ctrl.Attempt);
    }

    [Fact]
    public void DoesNotTriggerOnVodEndOrWhenUserPaused()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var ctrl = new LiveReconnectController(freezeTimeout: TimeSpan.FromSeconds(5));

        // VOD must never reconnect
        ctrl.BeginSession(Kind.Movie, t0);
        Assert.False(ctrl.TryScheduleReconnect("Yayın bitti", t0.AddSeconds(1), out _, out _));
        Assert.False(ctrl.ShouldTriggerFreeze(t0.AddSeconds(30), isPlayingOrBuffering: true));
        Assert.Equal(ReconnectPhase.Idle, ctrl.Phase);

        // Series must never reconnect
        ctrl.BeginSession(Kind.Series, t0);
        Assert.False(ctrl.TryScheduleReconnect("Yayın bitti", t0.AddSeconds(1), out _, out _));

        // Paused live stream must never reconnect or freeze-trigger
        ctrl.BeginSession(Kind.Live, t0);
        ctrl.SetUserPaused(true, t0.AddSeconds(1));
        Assert.False(ctrl.ShouldTriggerFreeze(t0.AddSeconds(30), isPlayingOrBuffering: true));
        Assert.False(ctrl.TryScheduleReconnect("Bağlantı koptu", t0.AddSeconds(30), out _, out _));
    }

    [Fact]
    public void DetectsFreezeAndResetsAttemptsAfterStablePlayback()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var ctrl = new LiveReconnectController(
            freezeTimeout: TimeSpan.FromSeconds(6),
            stableResetDuration: TimeSpan.FromSeconds(4));

        ctrl.BeginSession(Kind.Live, t0);
        ctrl.ReportProgress(1000, 10, t0.AddSeconds(1));
        Assert.False(ctrl.ShouldTriggerFreeze(t0.AddSeconds(6), isPlayingOrBuffering: true));
        Assert.True(ctrl.ShouldTriggerFreeze(t0.AddSeconds(7.1), isPlayingOrBuffering: true));

        Assert.True(ctrl.TryScheduleReconnect("Yayın dondu", t0.AddSeconds(7.1), out _, out var attempt));
        Assert.Equal(1, attempt);
        ctrl.MarkAttemptStarted(t0.AddSeconds(8.1));

        // Stream recovers and advances for >= 4s -> attempt resets to 0
        ctrl.ReportProgress(2000, 20, t0.AddSeconds(9));
        Assert.Equal(ReconnectPhase.Idle, ctrl.Phase);
        Assert.Equal(1, ctrl.Attempt);

        ctrl.ReportProgress(6500, 80, t0.AddSeconds(13.5));
        Assert.Equal(0, ctrl.Attempt);

        // Cancel clears state immediately
        Assert.True(ctrl.TryScheduleReconnect("Bağlantı koptu", t0.AddSeconds(20), out _, out _));
        ctrl.Cancel();
        Assert.Equal(ReconnectPhase.Idle, ctrl.Phase);
        Assert.Equal(0, ctrl.Attempt);
    }

    [Fact]
    public void FreezesWhenProgressCounterStallsEvenIfPlayerTimeDrifts()
    {
        var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
        var ctrl = new LiveReconnectController(
            freezeTimeout: TimeSpan.FromSeconds(5),
            stableResetDuration: TimeSpan.FromSeconds(4));

        ctrl.BeginSession(Kind.Live, t0);
        ctrl.ReportProgress(1000, 100, t0.AddSeconds(1));
        // Player clock drifts forward, but decoded/demuxed counter stays flat at 100
        ctrl.ReportProgress(3000, 100, t0.AddSeconds(3));
        Assert.False(ctrl.ShouldTriggerFreeze(t0.AddSeconds(5), isPlayingOrBuffering: true));
        ctrl.ReportProgress(8000, 100, t0.AddSeconds(8));
        Assert.True(ctrl.ShouldTriggerFreeze(t0.AddSeconds(8), isPlayingOrBuffering: true));
    }
}
