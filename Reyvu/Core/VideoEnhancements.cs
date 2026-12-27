namespace Reyvu.Core;

public enum DisplayHdrStatus
{
    Unsupported,
    DisabledInWindows,
    Enabled
}

public enum VideoEnhancementFeature
{
    Motion,
    Upscaling,
    Deblocking,
    SdrToHdr
}

public enum EnhancementStatusKind
{
    Available,
    HardwareBlocked,
    TemporarilyPaused,
    DegradedQuality,
    NativeHdrActive
}

public sealed record EnhancementControlState(
    VideoEnhancementFeature Feature,
    bool SavedEnabled,
    bool IsInteractive,
    EnhancementStatusKind StatusKind,
    string? ReasonLocalizationKey);

public sealed record VideoEnhancementSettings(
    bool Motion = false,
    bool Upscaling = false,
    bool Deblocking = false,
    bool SdrToHdr = false);

public sealed class VideoEnhancementPreferences
{
    public const string SetupDoneKey = "enh.setup_done";

    static readonly Kind[] AllKinds = [Kind.Live, Kind.Movie, Kind.Series];
    static readonly VideoEnhancementFeature[] AllFeatures =
    [
        VideoEnhancementFeature.Motion,
        VideoEnhancementFeature.Upscaling,
        VideoEnhancementFeature.Deblocking,
        VideoEnhancementFeature.SdrToHdr
    ];

    public static readonly IReadOnlyList<string> All12Keys = AllKinds
        .SelectMany(k => AllFeatures.Select(f => KeyFor(k, f)))
        .ToArray();

    readonly Dictionary<Kind, VideoEnhancementSettings> _byKind = new()
    {
        [Kind.Live] = new VideoEnhancementSettings(),
        [Kind.Movie] = new VideoEnhancementSettings(),
        [Kind.Series] = new VideoEnhancementSettings()
    };

    public bool IsSetupCompleted { get; private set; }

    public static string KindKey(Kind kind) => kind switch
    {
        Kind.Live => "live",
        Kind.Movie => "movie",
        Kind.Series => "series",
        _ => "live"
    };

    public static string FeatureKey(VideoEnhancementFeature feature) => feature switch
    {
        VideoEnhancementFeature.Motion => "motion",
        VideoEnhancementFeature.Upscaling => "upscaling",
        VideoEnhancementFeature.Deblocking => "deblocking",
        VideoEnhancementFeature.SdrToHdr => "sdr_to_hdr",
        _ => "motion"
    };

    public static string KeyFor(Kind kind, VideoEnhancementFeature feature) =>
        $"enh.{KindKey(kind)}.{FeatureKey(feature)}";

    public VideoEnhancementSettings GetForKind(Kind kind) =>
        _byKind.TryGetValue(kind, out var s) ? s : new VideoEnhancementSettings();

    public void LoadFrom(Library db)
    {
        IsSetupCompleted = db.GetSetting(SetupDoneKey) == "1";
        foreach (var kind in AllKinds)
        {
            _byKind[kind] = new VideoEnhancementSettings(
                Motion: db.GetSetting(KeyFor(kind, VideoEnhancementFeature.Motion)) == "1",
                Upscaling: db.GetSetting(KeyFor(kind, VideoEnhancementFeature.Upscaling)) == "1",
                Deblocking: db.GetSetting(KeyFor(kind, VideoEnhancementFeature.Deblocking)) == "1",
                SdrToHdr: db.GetSetting(KeyFor(kind, VideoEnhancementFeature.SdrToHdr)) == "1");
        }
    }

    public void ApplyQuickSetup(VideoEnhancementSettings initialChoices, Library? db)
    {
        foreach (var kind in AllKinds)
            _byKind[kind] = initialChoices;
        IsSetupCompleted = true;

        if (db == null) return;
        var pairs = new List<(string Key, string Value)>(13);
        foreach (var kind in AllKinds)
        {
            pairs.Add((KeyFor(kind, VideoEnhancementFeature.Motion), initialChoices.Motion ? "1" : "0"));
            pairs.Add((KeyFor(kind, VideoEnhancementFeature.Upscaling), initialChoices.Upscaling ? "1" : "0"));
            pairs.Add((KeyFor(kind, VideoEnhancementFeature.Deblocking), initialChoices.Deblocking ? "1" : "0"));
            pairs.Add((KeyFor(kind, VideoEnhancementFeature.SdrToHdr), initialChoices.SdrToHdr ? "1" : "0"));
        }
        pairs.Add((SetupDoneKey, "1"));
        db.SetSettings(pairs);
    }

    public void SetFeatureForKind(Kind kind, VideoEnhancementFeature feature, bool enabled, Library? db)
    {
        var cur = GetForKind(kind);
        _byKind[kind] = feature switch
        {
            VideoEnhancementFeature.Motion => cur with { Motion = enabled },
            VideoEnhancementFeature.Upscaling => cur with { Upscaling = enabled },
            VideoEnhancementFeature.Deblocking => cur with { Deblocking = enabled },
            VideoEnhancementFeature.SdrToHdr => cur with { SdrToHdr = enabled },
            _ => cur
        };
        db?.SetSetting(KeyFor(kind, feature), enabled ? "1" : "0");
    }

    public void SetForKind(Kind kind, VideoEnhancementSettings settings, Library? db)
    {
        _byKind[kind] = settings;
        db?.SetSettings(
        [
            (KeyFor(kind, VideoEnhancementFeature.Motion), settings.Motion ? "1" : "0"),
            (KeyFor(kind, VideoEnhancementFeature.Upscaling), settings.Upscaling ? "1" : "0"),
            (KeyFor(kind, VideoEnhancementFeature.Deblocking), settings.Deblocking ? "1" : "0"),
            (KeyFor(kind, VideoEnhancementFeature.SdrToHdr), settings.SdrToHdr ? "1" : "0")
        ]);
    }
}

public sealed record VideoSourceColorInfo(
    string? Gamma,
    string? Primaries,
    double SigPeak,
    int VideoWidth,
    int VideoHeight);

public sealed record VideoEnhancementPlan(
    bool EnableMotion,
    bool EnableUpscaling,
    bool EnableDeblocking,
    bool EnableSdrToHdr,
    bool NativeHdrPassthrough,
    string? UpscaleShaderPath,
    string ScaleFilter,
    string DeblockVf,
    string? HdrBlockReason,
    string? MotionBlockReason);

public static class VideoEnhancementPlanner
{
    public const string DefaultDeblockVf =
        "lavfi=[deblock=filter=strong:block=8:alpha=0.09:beta=0.05:gamma=0.05:delta=0.05]";

    static readonly HashSet<string> HdrGammaTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "pq", "hlg", "st2084", "smpte2084", "arib-std-b67", "v-log", "s-log1", "s-log2", "dolbyvision"
    };

    public static bool IsSourceHdr(VideoSourceColorInfo? src)
    {
        if (src == null) return false;
        if (!string.IsNullOrWhiteSpace(src.Gamma) && HdrGammaTags.Contains(src.Gamma.Trim()))
            return true;
        if (double.IsFinite(src.SigPeak) && src.SigPeak > 1.2)
            return true;
        return false;
    }

    public static DisplayHdrStatus ClassifyDisplayHdr(bool hdrSupported, bool hdrEnabled)
    {
        if (!hdrSupported) return DisplayHdrStatus.Unsupported;
        if (!hdrEnabled) return DisplayHdrStatus.DisabledInWindows;
        return DisplayHdrStatus.Enabled;
    }

    public static VideoEnhancementPlan BuildPlan(
        VideoEnhancementSettings requested,
        bool backendSupported,
        DisplayHdrStatus displayHdr,
        VideoSourceColorInfo? sourceColor,
        string? fsr1ShaderPath)
    {
        if (!backendSupported)
        {
            return new VideoEnhancementPlan(
                EnableMotion: false,
                EnableUpscaling: false,
                EnableDeblocking: false,
                EnableSdrToHdr: false,
                NativeHdrPassthrough: false,
                UpscaleShaderPath: null,
                ScaleFilter: "spline36",
                DeblockVf: "",
                HdrBlockReason: "engine_unsupported",
                MotionBlockReason: "engine_unsupported");
        }

        bool enableMotion = requested.Motion;
        bool enableUpscaling = requested.Upscaling;
        bool enableDeblocking = requested.Deblocking;
        bool srcHdr = IsSourceHdr(sourceColor);
        bool nativeHdrPassthrough = srcHdr && displayHdr == DisplayHdrStatus.Enabled;

        bool enableSdrToHdr = false;
        string? hdrBlockReason = null;

        if (displayHdr == DisplayHdrStatus.Unsupported)
        {
            hdrBlockReason = "display_hdr_unsupported";
        }
        else if (displayHdr == DisplayHdrStatus.DisabledInWindows)
        {
            hdrBlockReason = "windows_hdr_disabled";
        }
        else if (srcHdr)
        {
            hdrBlockReason = "source_already_hdr";
        }
        else if (requested.SdrToHdr)
        {
            enableSdrToHdr = true;
        }

        return new VideoEnhancementPlan(
            EnableMotion: enableMotion,
            EnableUpscaling: enableUpscaling,
            EnableDeblocking: enableDeblocking,
            EnableSdrToHdr: enableSdrToHdr,
            NativeHdrPassthrough: nativeHdrPassthrough,
            UpscaleShaderPath: enableUpscaling ? fsr1ShaderPath : null,
            ScaleFilter: enableUpscaling ? "ewa_lanczossharp" : "spline36",
            DeblockVf: enableDeblocking ? DefaultDeblockVf : "",
            HdrBlockReason: hdrBlockReason,
            MotionBlockReason: null);
    }

    public static IReadOnlyList<EnhancementControlState> EvaluateUiStates(
        VideoEnhancementSettings saved,
        bool backendSupported,
        bool fsrShaderAvailable,
        DisplayHdrStatus displayHdr,
        bool sourceAlreadyHdr = false,
        bool motionTemporarilyPaused = false,
        MotionQualityTier motionTier = MotionQualityTier.High,
        double targetDisplayHz = 60.0,
        double sourceFps = 0.0)
    {
        if (!backendSupported)
        {
            const string engineReason = "enh.reason.engine_unsupported";
            return
            [
                new(VideoEnhancementFeature.Motion, saved.Motion, false, EnhancementStatusKind.HardwareBlocked, engineReason),
                new(VideoEnhancementFeature.Upscaling, saved.Upscaling, false, EnhancementStatusKind.HardwareBlocked, engineReason),
                new(VideoEnhancementFeature.Deblocking, saved.Deblocking, false, EnhancementStatusKind.HardwareBlocked, engineReason),
                new(VideoEnhancementFeature.SdrToHdr, saved.SdrToHdr, false, EnhancementStatusKind.HardwareBlocked, engineReason)
            ];
        }

        EnhancementControlState motionState;
        if (saved.Motion && motionTemporarilyPaused)
        {
            motionState = new(VideoEnhancementFeature.Motion, saved.Motion, true,
                EnhancementStatusKind.TemporarilyPaused, "enh.reason.motion_paused_load");
        }
        else if (saved.Motion && targetDisplayHz < MotionPerformanceController.HighRefreshThresholdHz &&
                 motionTier is MotionQualityTier.Balanced or MotionQualityTier.Fast)
        {
            motionState = new(VideoEnhancementFeature.Motion, saved.Motion, true,
                EnhancementStatusKind.DegradedQuality, "enh.reason.motion_degraded_load");
        }
        else if (saved.Motion && sourceFps > 0 && !MotionPerformanceController.IsSourceEligible(sourceFps, targetDisplayHz))
        {
            motionState = new(VideoEnhancementFeature.Motion, saved.Motion, true,
                EnhancementStatusKind.Available, "enh.reason.motion_source_high_fps");
        }
        else
        {
            motionState = new(VideoEnhancementFeature.Motion, saved.Motion, true,
                EnhancementStatusKind.Available, "enh.reason.motion_experimental_hint");
        }

        var upscaleState = fsrShaderAvailable
            ? new EnhancementControlState(VideoEnhancementFeature.Upscaling, saved.Upscaling, true, EnhancementStatusKind.Available, null)
            : new EnhancementControlState(VideoEnhancementFeature.Upscaling, saved.Upscaling, false, EnhancementStatusKind.HardwareBlocked, "enh.reason.shader_missing");

        var deblockState = new EnhancementControlState(
            VideoEnhancementFeature.Deblocking, saved.Deblocking, true, EnhancementStatusKind.Available, null);

        EnhancementControlState hdrState = displayHdr switch
        {
            DisplayHdrStatus.Unsupported => new(VideoEnhancementFeature.SdrToHdr, saved.SdrToHdr, false,
                EnhancementStatusKind.HardwareBlocked, "enh.reason.hdr_unsupported"),
            DisplayHdrStatus.DisabledInWindows => new(VideoEnhancementFeature.SdrToHdr, saved.SdrToHdr, false,
                EnhancementStatusKind.HardwareBlocked, "enh.reason.hdr_windows_off"),
            _ when sourceAlreadyHdr => new(VideoEnhancementFeature.SdrToHdr, saved.SdrToHdr, true,
                EnhancementStatusKind.NativeHdrActive, "enh.reason.hdr_source_native"),
            _ => new(VideoEnhancementFeature.SdrToHdr, saved.SdrToHdr, true,
                EnhancementStatusKind.Available, null)
        };

        return [motionState, upscaleState, deblockState, hdrState];
    }
}
