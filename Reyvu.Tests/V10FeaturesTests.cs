using System.Diagnostics;
using System.Text;
using Reyvu.Core;

namespace Reyvu.Tests;

[Collection("Localization")]
public class V10FeaturesTests
{
    static readonly VideoSourceColorInfo SdrSrc = new("bt.1886", "bt.709", 1.0, 854, 480);

    [Fact]
    public void PlaybackStatsFormatter_BuildsActiveBadgesAndPausedMemcDistinctly()
    {
        var motion = new MotionPerformanceController();
        var offPlan = VideoEnhancementPlanner.BuildPlan(new(), true, DisplayHdrStatus.Enabled, SdrSrc, @"C:\fsr1.glsl");
        Assert.Empty(PlaybackStatsFormatter.BuildActiveBadges(offPlan, motion, 200));

        // FSR 1 + Deblock + SDR->HDR
        var fullPlan = VideoEnhancementPlanner.BuildPlan(
            new VideoEnhancementSettings(Motion: true, Upscaling: true, Deblocking: true, SdrToHdr: true),
            true, DisplayHdrStatus.Enabled, SdrSrc, @"C:\fsr1.glsl");
        var t0 = new DateTime(2026, 12, 27, 20, 0, 0, DateTimeKind.Utc);
        motion.UpdateDisplayHz(200, t0);
        motion.SetUserEnabled(true, t0);
        var activeBadges = PlaybackStatsFormatter.BuildActiveBadges(fullPlan, motion, 200);
        Assert.Contains(activeBadges, b => b.Label == "MEMC · 200Hz" && b.Tone == BadgeTone.Cyan);
        Assert.Contains(activeBadges, b => b.Label == "FSR 1" && b.Tone == BadgeTone.Lime);
        Assert.Contains(activeBadges, b => b.Label == "DEBLOCK" && b.Tone == BadgeTone.Gold);
        Assert.Contains(activeBadges, b => b.Label == "SDR→HDR" && b.Tone == BadgeTone.Amber);

        // Temporarily paused MEMC shows distinct amber paused badge
        motion.Evaluate(new PlaybackTelemetry(30, 200, 0, 0, 0, 0, true), t0.AddSeconds(1));
        for (int i = 1; i <= 4; i++)
            motion.Evaluate(new PlaybackTelemetry(30, 200, i * 10, 0, 0, 0, true), t0.AddSeconds(1 + i));
        Assert.True(motion.IsTemporarilyPaused);
        var pausedBadges = PlaybackStatsFormatter.BuildActiveBadges(fullPlan, motion, 200);
        Assert.Contains(pausedBadges, b => b.Label == Strings.Get("hud.badge.memc_paused") && b.Tone == BadgeTone.Amber);

        // Native HDR passthrough emits HDR badge instead of SDR->HDR
        var hdrPlan = VideoEnhancementPlanner.BuildPlan(
            new VideoEnhancementSettings(SdrToHdr: true),
            true, DisplayHdrStatus.Enabled, new VideoSourceColorInfo("pq", "bt.2020", 4.0, 1920, 1080), null);
        var hdrBadges = PlaybackStatsFormatter.BuildActiveBadges(hdrPlan, new MotionPerformanceController(), 200);
        Assert.Single(hdrBadges);
        Assert.Equal("HDR", hdrBadges[0].Label);
    }

    [Fact]
    public void PlaybackStatsFormatter_FormatsTelemetryAcrossAllFiveLanguages()
    {
        var prev = Strings.CurrentLanguage;
        try
        {
            var motion = new MotionPerformanceController();
            var plan = VideoEnhancementPlanner.BuildPlan(new(Upscaling: true), true, DisplayHdrStatus.Enabled, SdrSrc, @"C:\fsr1.glsl");
            var tel = new PlaybackTelemetry(29.97, 200, 1, 2, 0, -1.2, false, "h264", "d3d11va", 1920, 1080, 199.9);
            foreach (var lang in new[] { "tr", "en", "de", "es", "fr" })
            {
                Strings.SetLanguage(lang);
                var snap = PlaybackStatsFormatter.Format(PlaybackEngineKind.LibMpv, false, tel, plan, motion, 200, DisplayHdrStatus.Enabled);
                Assert.Contains("libmpv", snap.EngineLine);
                Assert.Contains("1920×1080", snap.VideoLine);
                Assert.Contains("H264", snap.VideoLine);
                Assert.Contains("29.97 fps", snap.FpsLine);
                Assert.Contains("200 Hz", snap.FpsLine);
                Assert.Contains("FSR 1", snap.FiltersLine);

                var vlcSnap = PlaybackStatsFormatter.Format(PlaybackEngineKind.LibVlc, true, null, null, motion, 144, DisplayHdrStatus.DisabledInWindows);
                Assert.Contains("LibVLC", vlcSnap.EngineLine);
                Assert.Contains(Strings.Get("hud.fallback_tag"), vlcSnap.EngineLine);
            }
        }
        finally
        {
            Strings.SetLanguage(prev);
        }
    }

    [Fact]
    public void MiniPlayerLayout_ClampsCleanlyForWideAndNarrowWindows()
    {
        var (w1, h1) = MiniPlayerLayout.ComputeSize(880, 560);
        Assert.InRange(w1, 296, 384);
        Assert.InRange(h1, 210, 560 * 0.48);

        var (w2, h2) = MiniPlayerLayout.ComputeSize(1360, 900);
        Assert.InRange(w2, 340, 384);
        Assert.InRange(h2, 230, 286);

        var (w3, h3) = MiniPlayerLayout.ComputeSize(2560, 1440);
        Assert.Equal(384, w3);
        Assert.Equal(286, h3);
    }

    [Fact]
    public void EpgTimelineBuilder_Builds3HourWindowWithNowMarkerAndNoFabricatedGaps()
    {
        var nowUtc = new DateTimeOffset(2026, 12, 27, 18, 15, 0, TimeSpan.Zero);
        var winStart = new DateTimeOffset(2026, 12, 27, 18, 0, 0, TimeSpan.Zero);
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <tv>
              <channel id="ch1"><display-name>İstanbul Haber</display-name></channel>
              <programme start="20261227173000 +0000" stop="20261227190000 +0000" channel="ch1">
                <title>Akşam Özel</title>
              </programme>
              <programme start="20261227190000 +0000" stop="20261227203000 +0000" channel="ch1">
                <title>Gece Bülteni</title>
              </programme>
            </tv>
            """;
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var guide = Xmltv.Parse(ms, nowUtc, TimeSpan.FromHours(6), TimeSpan.FromHours(12));
        var channels = new[]
        {
            new Media("1", "İstanbul Haber", Kind.Live, "http://127.0.0.1/1.ts", "Haber", EpgId: "ch1"),
            new Media("2", "Rehbersiz Kanal", Kind.Live, "http://127.0.0.1/2.ts", "Genel", EpgId: "missing")
        };

        var snap = EpgTimelineBuilder.Build(channels, guide, nowUtc, winStart, TimeSpan.FromHours(3));
        Assert.Equal(6, snap.SlotStartsUtc.Count);
        Assert.NotNull(snap.NowMarkerFraction);
        Assert.InRange(snap.NowMarkerFraction!.Value, 0.08, 0.09);
        Assert.Equal(2, snap.TotalLiveCount);
        Assert.Equal(1, snap.MatchedWithEpgCount);
        Assert.Equal(2, snap.Rows.Count);

        var row1 = snap.Rows[0];
        Assert.True(row1.HasGuideData);
        Assert.Equal(2, row1.Blocks.Count);
        Assert.True(row1.Blocks[0].IsOnAir);
        Assert.Equal("Akşam Özel", row1.Blocks[0].Title);
        Assert.InRange(row1.Blocks[0].StartFraction, 0.0, 0.001);
        Assert.InRange(row1.Blocks[0].WidthFraction, 0.32, 0.34); // clipped 18:00-19:00 = 1/3 of 3h

        var row2 = snap.Rows[1];
        Assert.False(row2.HasGuideData);
        Assert.Single(row2.Blocks);
        Assert.True(row2.Blocks[0].IsGap);
        Assert.Equal(Strings.Get("epg_grid.no_data"), row2.Blocks[0].Title);
    }

    [Fact]
    public void EpgTimelineBuilder_FiltersByTurkishChannelOrProgramTitleAndOnlyWithEpg()
    {
        var nowUtc = new DateTimeOffset(2026, 12, 27, 18, 15, 0, TimeSpan.Zero);
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <tv>
              <channel id="ch1"><display-name>Spor TV</display-name></channel>
              <programme start="20261227180000 +0000" stop="20261227193000 +0000" channel="ch1">
                <title>İstanbul Derbisi</title>
              </programme>
            </tv>
            """;
        using var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var guide = Xmltv.Parse(ms, nowUtc, TimeSpan.FromHours(6), TimeSpan.FromHours(12));
        var channels = new[]
        {
            new Media("1", "Spor TV", Kind.Live, "http://127.0.0.1/1.ts", "Spor", EpgId: "ch1"),
            new Media("2", "Müzik TV", Kind.Live, "http://127.0.0.1/2.ts", "Müzik")
        };

        var byProg = EpgTimelineBuilder.Build(channels, guide, nowUtc, nowUtc.AddMinutes(-15), TimeSpan.FromHours(3), searchQuery: "istanbul derbisi");
        Assert.Single(byProg.Rows);
        Assert.Equal("Spor TV", byProg.Rows[0].Channel.Title);

        var onlyEpg = EpgTimelineBuilder.Build(channels, guide, nowUtc, nowUtc.AddMinutes(-15), TimeSpan.FromHours(3), onlyWithEpg: true);
        Assert.Single(onlyEpg.Rows);
        Assert.Equal("Spor TV", onlyEpg.Rows[0].Channel.Title);
    }

    [Fact]
    public void EpgTimelineBuilder_Handles10000ChannelsQuickly()
    {
        var nowUtc = DateTimeOffset.UtcNow;
        var channels = new List<Media>(10_000);
        for (int i = 0; i < 10_000; i++)
            channels.Add(new Media($"c-{i}", $"Kanal {i}", Kind.Live, $"http://127.0.0.1/{i}.ts", "Genel"));

        var sw = Stopwatch.StartNew();
        var snap = EpgTimelineBuilder.Build(channels, EpgGuide.Empty, nowUtc, EpgTimelineBuilder.AlignWindowStart(nowUtc), TimeSpan.FromHours(3));
        sw.Stop();

        Assert.Equal(10_000, snap.Rows.Count);
        Assert.True(sw.ElapsedMilliseconds < 1500, $"EPG build took {sw.ElapsedMilliseconds}ms");
    }
}
