using System.Globalization;

namespace Reyvu.Core;

public enum BadgeTone
{
    Lime,
    Cyan,
    Gold,
    Amber,
    Muted
}

public sealed record ActiveEnhancementBadge(
    string Label,
    string Tooltip,
    BadgeTone Tone);

public sealed record PlaybackStatsSnapshot(
    string EngineLine,
    string VideoLine,
    string FpsLine,
    string SyncLine,
    string FiltersLine,
    IReadOnlyList<ActiveEnhancementBadge> Badges);

public static class PlaybackStatsFormatter
{
    public static IReadOnlyList<ActiveEnhancementBadge> BuildActiveBadges(
        VideoEnhancementPlan? plan,
        MotionPerformanceController motion,
        int monitorHz)
    {
        var badges = new List<ActiveEnhancementBadge>(4);

        if (motion.UserEnabled && motion.BackendSupported)
        {
            if (motion.IsTemporarilyPaused)
            {
                badges.Add(new ActiveEnhancementBadge(
                    Strings.Get("hud.badge.memc_paused"),
                    Strings.Get("enh.reason.motion_paused_load"),
                    BadgeTone.Amber));
            }
            else
            {
                int hz = monitorHz > 0 ? monitorHz : (int)Math.Round(motion.TargetDisplayHz);
                badges.Add(new ActiveEnhancementBadge(
                    $"MEMC · {hz}Hz",
                    Strings.Get("enh.motion.title"),
                    BadgeTone.Cyan));
            }
        }

        if (plan?.EnableUpscaling == true)
            badges.Add(new ActiveEnhancementBadge("FSR 1", Strings.Get("enh.upscale.title"), BadgeTone.Lime));

        if (plan?.EnableDeblocking == true)
            badges.Add(new ActiveEnhancementBadge("DEBLOCK", Strings.Get("enh.deblock.title"), BadgeTone.Gold));

        if (plan?.EnableSdrToHdr == true)
            badges.Add(new ActiveEnhancementBadge("SDR→HDR", Strings.Get("enh.hdr.title"), BadgeTone.Amber));
        else if (plan?.NativeHdrPassthrough == true)
            badges.Add(new ActiveEnhancementBadge("HDR", Strings.Get("enh.reason.hdr_source_native"), BadgeTone.Gold));

        return badges;
    }

    public static PlaybackStatsSnapshot Format(
        PlaybackEngineKind engine,
        bool usedFallback,
        PlaybackTelemetry? telemetry,
        VideoEnhancementPlan? plan,
        MotionPerformanceController motion,
        int monitorHz,
        DisplayHdrStatus monitorHdr)
    {
        var badges = BuildActiveBadges(plan, motion, monitorHz);

        string engineName = engine == PlaybackEngineKind.LibMpv
            ? "libmpv (gpu-next · d3d11)"
            : "LibVLC 3.0.24";
        string engineLine = usedFallback
            ? $"{engineName} · {Strings.Get("hud.fallback_tag")}"
            : engineName;

        string videoLine;
        if (telemetry is { VideoWidth: > 0, VideoHeight: > 0 })
        {
            var parts = new List<string>(3) { $"{telemetry.VideoWidth}×{telemetry.VideoHeight}" };
            if (!string.IsNullOrWhiteSpace(telemetry.VideoCodec))
                parts.Add(telemetry.VideoCodec.ToUpperInvariant());
            if (!string.IsNullOrWhiteSpace(telemetry.HwDec) && !string.Equals(telemetry.HwDec, "no", StringComparison.OrdinalIgnoreCase))
                parts.Add(telemetry.HwDec);
            else if (engine == PlaybackEngineKind.LibMpv)
                parts.Add("SW");
            videoLine = string.Join(" · ", parts);
        }
        else if (telemetry is not null && !string.IsNullOrWhiteSpace(telemetry.VideoCodec))
        {
            videoLine = telemetry.VideoCodec.ToUpperInvariant();
        }
        else
        {
            videoLine = "—";
        }

        double srcFps = telemetry?.SourceFps ?? 0;
        double dispHz = telemetry is { DisplayFps: > 0 } ? telemetry.DisplayFps : monitorHz;
        string memcState = motion.UserEnabled && motion.BackendSupported
            ? (motion.IsTemporarilyPaused
                ? Strings.Get("hud.badge.memc_paused")
                : $"{Strings.Get("hud.memc_active")} ({motion.EffectiveTier})")
            : Strings.Get("hud.memc_off");
        string fpsPart = srcFps > 0 ? $"{srcFps.ToString("0.##", CultureInfo.InvariantCulture)} fps" : "— fps";
        string hzPart = dispHz > 0 ? $"{dispHz.ToString("0.#", CultureInfo.InvariantCulture)} Hz" : "— Hz";
        string fpsLine = $"{fpsPart} → {hzPart} · {memcState}";

        string syncLine = telemetry != null && engine == PlaybackEngineKind.LibMpv
            ? $"drop {telemetry.DroppedFrames} · delay {telemetry.DelayedFrames} · A/V {telemetry.AvSyncMs.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)} ms"
            : "—";

        string hdrTag = monitorHdr switch
        {
            DisplayHdrStatus.Enabled => "HDR ON",
            DisplayHdrStatus.DisabledInWindows => "HDR Win OFF",
            _ => "SDR"
        };
        string filtersLine = badges.Count > 0
            ? $"{string.Join(" · ", badges.Select(b => b.Label))} ({hdrTag})"
            : $"{Strings.Get("hud.filters_none")} ({hdrTag})";

        return new PlaybackStatsSnapshot(engineLine, videoLine, fpsLine, syncLine, filtersLine, badges);
    }
}

public static class MiniPlayerLayout
{
    public static (double Width, double Height) ComputeSize(double windowWidth, double windowHeight)
    {
        double safeW = Math.Max(480, windowWidth);
        double safeH = Math.Max(360, windowHeight);
        double width = Math.Clamp(Math.Round(safeW * 0.29), 296, 384);
        double maxHeight = Math.Max(180, Math.Floor(safeH * 0.48));
        double height = Math.Clamp(Math.Round(width * 9.0 / 16.0 + 70), 210, Math.Min(286, maxHeight));
        return (width, height);
    }
}
