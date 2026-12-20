namespace Reyvu.Core;

public enum ReconnectPhase
{
    Idle,
    WaitingRetry,
    Reconnecting,
    Exhausted
}

public sealed class LiveReconnectController
{
    public int MaxAttempts { get; }
    public TimeSpan BaseDelay { get; }
    public TimeSpan MaxDelay { get; }
    public TimeSpan FreezeTimeout { get; }
    public TimeSpan StableResetDuration { get; }

    public Kind MediaKind { get; private set; }
    public bool IsLive => MediaKind == Kind.Live;
    public bool UserPaused { get; private set; }
    public ReconnectPhase Phase { get; private set; } = ReconnectPhase.Idle;
    public int Attempt { get; private set; }
    public string LastReason { get; private set; } = "";
    public DateTime NextRetryAtUtc { get; private set; }

    DateTime lastProgressUtc;
    DateTime? stableSinceUtc;
    long lastTimeMs = -1;
    long lastProgressCounter = -1;

    public LiveReconnectController(
        int maxAttempts = 5,
        TimeSpan? baseDelay = null,
        TimeSpan? maxDelay = null,
        TimeSpan? freezeTimeout = null,
        TimeSpan? stableResetDuration = null)
    {
        MaxAttempts = Math.Max(1, maxAttempts);
        BaseDelay = baseDelay ?? TimeSpan.FromSeconds(1);
        MaxDelay = maxDelay ?? TimeSpan.FromSeconds(15);
        FreezeTimeout = freezeTimeout ?? TimeSpan.FromSeconds(12);
        StableResetDuration = stableResetDuration ?? TimeSpan.FromSeconds(4);
    }

    public void BeginSession(Kind kind, DateTime nowUtc)
    {
        MediaKind = kind;
        UserPaused = false;
        Phase = ReconnectPhase.Idle;
        Attempt = 0;
        LastReason = "";
        NextRetryAtUtc = DateTime.MinValue;
        lastProgressUtc = nowUtc;
        stableSinceUtc = null;
        lastTimeMs = -1;
        lastProgressCounter = -1;
    }

    public void Cancel()
    {
        Phase = ReconnectPhase.Idle;
        Attempt = 0;
        LastReason = "";
        NextRetryAtUtc = DateTime.MinValue;
        stableSinceUtc = null;
        UserPaused = false;
    }

    public void SetUserPaused(bool paused, DateTime nowUtc)
    {
        UserPaused = paused;
        lastProgressUtc = nowUtc;
        if (paused)
        {
            stableSinceUtc = null;
            if (Phase == ReconnectPhase.WaitingRetry)
                Phase = ReconnectPhase.Idle;
        }
    }

    public void ReportProgress(long timeMs, long progressCounter, DateTime nowUtc)
    {
        bool hasStats = IsLive && (progressCounter > 0 || lastProgressCounter > 0);
        bool advanced = hasStats
            ? progressCounter > lastProgressCounter
            : (timeMs >= 0 && timeMs != lastTimeMs && (lastTimeMs >= 0 ? timeMs > lastTimeMs : timeMs > 0))
              || (progressCounter > 0 && progressCounter > lastProgressCounter);

        if (timeMs >= 0) lastTimeMs = timeMs;
        if (progressCounter > lastProgressCounter) lastProgressCounter = progressCounter;

        if (!advanced) return;

        lastProgressUtc = nowUtc;
        if (Phase == ReconnectPhase.Reconnecting)
            Phase = ReconnectPhase.Idle;

        if (stableSinceUtc is null)
        {
            stableSinceUtc = nowUtc;
        }
        else if (Attempt > 0 && nowUtc - stableSinceUtc.Value >= StableResetDuration)
        {
            Attempt = 0;
            LastReason = "";
        }
    }

    public bool ShouldTriggerFreeze(DateTime nowUtc, bool isPlayingOrBuffering)
    {
        if (!IsLive || UserPaused || !isPlayingOrBuffering) return false;
        if (Phase == ReconnectPhase.WaitingRetry || Phase == ReconnectPhase.Exhausted) return false;
        return nowUtc - lastProgressUtc >= FreezeTimeout;
    }

    public TimeSpan ComputeDelay(int attemptNumber)
    {
        int exp = Math.Clamp(attemptNumber - 1, 0, 10);
        double seconds = BaseDelay.TotalSeconds * Math.Pow(2, exp);
        return TimeSpan.FromSeconds(Math.Min(MaxDelay.TotalSeconds, seconds));
    }

    public bool TryScheduleReconnect(string reason, DateTime nowUtc, out TimeSpan delay, out int attempt)
    {
        delay = TimeSpan.Zero;
        attempt = Attempt;

        if (!IsLive || UserPaused)
            return false;

        if (Phase == ReconnectPhase.WaitingRetry)
            return false;

        stableSinceUtc = null;
        LastReason = reason;

        if (Attempt >= MaxAttempts)
        {
            Phase = ReconnectPhase.Exhausted;
            return false;
        }

        Attempt++;
        attempt = Attempt;
        delay = ComputeDelay(Attempt);
        NextRetryAtUtc = nowUtc + delay;
        Phase = ReconnectPhase.WaitingRetry;
        return true;
    }

    public void MarkAttemptStarted(DateTime nowUtc)
    {
        Phase = ReconnectPhase.Reconnecting;
        lastProgressUtc = nowUtc;
        lastTimeMs = -1;
        lastProgressCounter = -1;
        stableSinceUtc = null;
    }

    public void BeginManualRetry(DateTime nowUtc)
    {
        UserPaused = false;
        if (Phase == ReconnectPhase.Exhausted || Attempt >= MaxAttempts)
            Attempt = 0;
        Attempt = Math.Min(MaxAttempts, Attempt + 1);
        LastReason = Strings.Get("reconnect.manual");
        MarkAttemptStarted(nowUtc);
    }

    public string FormatStatus(DateTime nowUtc) => Phase switch
    {
        ReconnectPhase.WaitingRetry =>
            Strings.Format(
                "reconnect.waiting",
                string.IsNullOrWhiteSpace(LastReason) ? Strings.Get("reconnect.disconnected") : LastReason,
                Math.Max(1, (int)Math.Ceiling((NextRetryAtUtc - nowUtc).TotalSeconds)),
                Attempt,
                MaxAttempts),
        ReconnectPhase.Reconnecting =>
            Strings.Format("reconnect.reconnecting", Attempt, MaxAttempts),
        ReconnectPhase.Exhausted =>
            Strings.Format("reconnect.exhausted", MaxAttempts),
        _ => ""
    };
}
