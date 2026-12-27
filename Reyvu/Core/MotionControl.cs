namespace Reyvu.Core;

public enum MotionQualityTier
{
    High = 0,
    Balanced = 1,
    Fast = 2,
    TemporarilyPaused = 3
}

public sealed record MotionPreset(
    MotionQualityTier Tier,
    bool InterpolationEnabled,
    double MotionScale,
    int CoarseBlockSize,
    int FineBlockSize,
    int TraceSteps,
    double InpaintThreshold,
    double QualityRadius);

public static class MotionPresets
{
    public static readonly MotionPreset High = new(
        MotionQualityTier.High,
        InterpolationEnabled: true,
        MotionScale: 1.0,
        CoarseBlockSize: 8,
        FineBlockSize: 1,
        TraceSteps: 3,
        InpaintThreshold: 0.35,
        QualityRadius: 0.0625);

    public static readonly MotionPreset Balanced = new(
        MotionQualityTier.Balanced,
        InterpolationEnabled: true,
        MotionScale: 0.75,
        CoarseBlockSize: 8,
        FineBlockSize: 2,
        TraceSteps: 1,
        InpaintThreshold: 0.20,
        QualityRadius: 0.0625);

    // Mirrors upstream libplacebo pl_frame_interp_fast_params
    public static readonly MotionPreset Fast = new(
        MotionQualityTier.Fast,
        InterpolationEnabled: true,
        MotionScale: 0.5,
        CoarseBlockSize: 8,
        FineBlockSize: 2,
        TraceSteps: 0,
        InpaintThreshold: 0.0,
        QualityRadius: 0.125);

    public static readonly MotionPreset Paused = new(
        MotionQualityTier.TemporarilyPaused,
        InterpolationEnabled: false,
        MotionScale: 0.5,
        CoarseBlockSize: 8,
        FineBlockSize: 2,
        TraceSteps: 0,
        InpaintThreshold: 0.0,
        QualityRadius: 0.125);

    public static MotionPreset ForTier(MotionQualityTier tier) => tier switch
    {
        MotionQualityTier.High => High,
        MotionQualityTier.Balanced => Balanced,
        MotionQualityTier.Fast => Fast,
        _ => Paused
    };
}

public sealed record PlaybackTelemetry(
    double SourceFps,
    double DisplayFps,
    long DroppedFrames,
    long DelayedFrames,
    long MistimedFrames,
    double AvSyncMs,
    bool MotionPassActive,
    string VideoCodec = "",
    string HwDec = "",
    int VideoWidth = 0,
    int VideoHeight = 0,
    double EstimatedDisplayFps = 0);

public sealed record MotionControlDecision(
    bool Changed,
    MotionQualityTier EffectiveTier,
    bool EffectiveEnabled,
    double TargetDisplayHz,
    string Reason);

public sealed class MotionPerformanceController
{
    public const int StressWindowsToDegrade = 3;
    public const int CleanWindowsToRecoverTier = 8;
    public const int CleanWindowsToResumeFromPause = 12;
    public const int MaxRecoveriesPerSession = 2;
    public const double HighRefreshThresholdHz = 140.0;
    public const double SevereAvSyncMs = 150.0;
    public const int SevereAvSyncWindowsToPause = 2;
    public const double HardResyncThresholdMs = 280.0;
    public const int HardResyncWindows = 3;
    public static readonly TimeSpan HardResyncCooldown = TimeSpan.FromSeconds(30);

    public bool UserEnabled { get; private set; }
    public bool BackendSupported { get; private set; } = true;
    public double TargetDisplayHz { get; private set; } = 60.0;
    public double SourceFps { get; private set; }
    public MotionQualityTier EffectiveTier { get; private set; } = MotionQualityTier.High;
    public bool IsTemporarilyPaused => UserEnabled && EffectiveTier == MotionQualityTier.TemporarilyPaused;
    public bool IsTransitionFlushing { get; private set; }
    public string LastReason { get; private set; } = "";
    public int RecoveryCount { get; private set; }

    DateTime _flushUntilUtc = DateTime.MinValue;
    bool _hasBaseline;
    long _lastDropped;
    long _lastDelayed;
    int _stressedStreak;
    int _severeAvSyncStreak;
    int _hardResyncStreak;
    DateTime _lastHardResyncUtc = DateTime.MinValue;
    int _cleanStreak;
    bool _lastEffectiveEnabled;

    public MotionPreset CurrentPreset => MotionPresets.ForTier(EffectiveTier);

    public static bool IsSourceEligible(double sourceFps, double displayHz) =>
        sourceFps >= 12.0 && sourceFps <= 48.0 && displayHz >= sourceFps * 1.15;

    static MotionQualityTier InitialTierForHz(double displayHz) =>
        displayHz >= HighRefreshThresholdHz ? MotionQualityTier.Fast : MotionQualityTier.High;

    public void SetBackendSupported(bool supported)
    {
        BackendSupported = supported;
        if (!supported)
        {
            _lastEffectiveEnabled = false;
            LastReason = "backend_unsupported";
        }
    }

    public void SetUserEnabled(bool enabled, DateTime nowUtc)
    {
        UserEnabled = enabled;
        RecoveryCount = 0;
        _stressedStreak = 0;
        _severeAvSyncStreak = 0;
        _hardResyncStreak = 0;
        _cleanStreak = 0;
        _hasBaseline = false;
        EffectiveTier = InitialTierForHz(TargetDisplayHz);
        LastReason = enabled ? "user_enabled" : "user_disabled";
        if (enabled)
            BeginTransitionFlush(nowUtc, TimeSpan.FromMilliseconds(150));
        else
        {
            IsTransitionFlushing = false;
            _flushUntilUtc = DateTime.MinValue;
            _lastEffectiveEnabled = false;
        }
    }

    public bool UpdateDisplayHz(double hz, DateTime nowUtc)
    {
        if (!double.IsFinite(hz) || hz < 23.0 || hz > 500.0)
            return false;
        if (Math.Abs(TargetDisplayHz - hz) < 0.5)
            return false;

        TargetDisplayHz = hz;
        _stressedStreak = 0;
        _severeAvSyncStreak = 0;
        _cleanStreak = 0;
        _hasBaseline = false;
        if (EffectiveTier != MotionQualityTier.TemporarilyPaused)
            EffectiveTier = InitialTierForHz(hz);
        LastReason = $"display_hz_{Math.Round(hz)}";
        if (UserEnabled && BackendSupported)
            BeginTransitionFlush(nowUtc, TimeSpan.FromMilliseconds(150));
        return true;
    }

    public void BeginTransitionFlush(DateTime nowUtc, TimeSpan? hold = null)
    {
        IsTransitionFlushing = true;
        _flushUntilUtc = nowUtc + (hold ?? TimeSpan.FromMilliseconds(280));
        _stressedStreak = 0;
        _severeAvSyncStreak = 0;
        _cleanStreak = 0;
        _hasBaseline = false;
        LastReason = "transition_flush";
    }

    public MotionControlDecision Evaluate(PlaybackTelemetry telemetry, DateTime nowUtc)
    {
        if (telemetry.SourceFps > 0 && double.IsFinite(telemetry.SourceFps))
            SourceFps = telemetry.SourceFps;

        if (!UserEnabled)
            return FinalizeDecision(false, "user_disabled");

        if (!BackendSupported)
            return FinalizeDecision(false, "backend_unsupported");

        if (IsTransitionFlushing)
        {
            if (nowUtc < _flushUntilUtc)
                return FinalizeDecision(false, "transition_flush");
            IsTransitionFlushing = false;
            _hasBaseline = false;
            LastReason = "flush_done";
        }

        if (!IsSourceEligible(SourceFps, TargetDisplayHz))
            return FinalizeDecision(false, SourceFps <= 0 ? "fps_unknown" : "fps_ineligible");

        if (!_hasBaseline)
        {
            _hasBaseline = true;
            _lastDropped = telemetry.DroppedFrames;
            _lastDelayed = telemetry.DelayedFrames;
            bool enabled = EffectiveTier != MotionQualityTier.TemporarilyPaused;
            return FinalizeDecision(enabled, "baseline");
        }

        long deltaDrops = Math.Max(0, telemetry.DroppedFrames - _lastDropped);
        long deltaDelayed = Math.Max(0, telemetry.DelayedFrames - _lastDelayed);
        _lastDropped = telemetry.DroppedFrames;
        _lastDelayed = telemetry.DelayedFrames;

        bool severeAvSync = Math.Abs(telemetry.AvSyncMs) >= SevereAvSyncMs;
        if (severeAvSync) _severeAvSyncStreak++;
        else _severeAvSyncStreak = 0;

        bool stressed = deltaDrops >= 3 || deltaDelayed >= 8 || Math.Abs(telemetry.AvSyncMs) >= 60.0;
        bool clean = deltaDrops == 0 && deltaDelayed <= 1 && Math.Abs(telemetry.AvSyncMs) < 35.0;

        string reason = LastReason;
        if (_severeAvSyncStreak >= SevereAvSyncWindowsToPause && EffectiveTier < MotionQualityTier.TemporarilyPaused)
        {
            EffectiveTier = MotionQualityTier.TemporarilyPaused;
            _stressedStreak = 0;
            _severeAvSyncStreak = 0;
            _cleanStreak = 0;
            reason = "degraded_avsync_pause";
        }
        else if (stressed)
        {
            _cleanStreak = 0;
            _stressedStreak++;
            if (_stressedStreak >= StressWindowsToDegrade && EffectiveTier < MotionQualityTier.TemporarilyPaused)
            {
                EffectiveTier = EffectiveTier switch
                {
                    MotionQualityTier.High => MotionQualityTier.Balanced,
                    MotionQualityTier.Balanced => MotionQualityTier.Fast,
                    MotionQualityTier.Fast => MotionQualityTier.TemporarilyPaused,
                    _ => MotionQualityTier.TemporarilyPaused
                };
                _stressedStreak = 0;
                reason = $"degraded_{EffectiveTier}";
            }
        }
        else if (clean)
        {
            _stressedStreak = 0;
            _cleanStreak++;
            if (EffectiveTier == MotionQualityTier.TemporarilyPaused)
            {
                if (_cleanStreak >= CleanWindowsToResumeFromPause && RecoveryCount < MaxRecoveriesPerSession)
                {
                    EffectiveTier = MotionQualityTier.Fast;
                    RecoveryCount++;
                    _cleanStreak = 0;
                    reason = "recovered_fast";
                }
            }
            else if (TargetDisplayHz < HighRefreshThresholdHz && _cleanStreak >= CleanWindowsToRecoverTier)
            {
                if (EffectiveTier == MotionQualityTier.Fast)
                {
                    EffectiveTier = MotionQualityTier.Balanced;
                    _cleanStreak = 0;
                    reason = "recovered_balanced";
                }
                else if (EffectiveTier == MotionQualityTier.Balanced)
                {
                    EffectiveTier = MotionQualityTier.High;
                    _cleanStreak = 0;
                    reason = "recovered_high";
                }
            }
        }
        else
        {
            // Mild fluctuation: reset stress streak so brief spikes do not flap tiers.
            _stressedStreak = 0;
        }

        bool finalEnabled = EffectiveTier != MotionQualityTier.TemporarilyPaused;
        return FinalizeDecision(finalEnabled, reason);
    }

    public bool ShouldTriggerHardResync(double avSyncMs, bool isLive, bool isPlaying, DateTime nowUtc)
    {
        if (isLive || !isPlaying || !double.IsFinite(avSyncMs) || Math.Abs(avSyncMs) < HardResyncThresholdMs)
        {
            _hardResyncStreak = 0;
            return false;
        }
        if (nowUtc - _lastHardResyncUtc < HardResyncCooldown)
            return false;

        _hardResyncStreak++;
        if (_hardResyncStreak < HardResyncWindows)
            return false;

        _hardResyncStreak = 0;
        _lastHardResyncUtc = nowUtc;
        return true;
    }

    MotionControlDecision FinalizeDecision(bool enabled, string reason)
    {
        bool changed = enabled != _lastEffectiveEnabled || reason != LastReason &&
            (reason.StartsWith("degraded_", StringComparison.Ordinal) ||
             reason.StartsWith("recovered_", StringComparison.Ordinal) ||
             reason.StartsWith("display_hz_", StringComparison.Ordinal));
        _lastEffectiveEnabled = enabled;
        LastReason = reason;
        return new MotionControlDecision(changed, EffectiveTier, enabled, TargetDisplayHz, reason);
    }
}
