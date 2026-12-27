namespace Reyvu.Core;

public sealed record EpgTimelineBlock(
    EpgProgram? Program,
    string Title,
    string TimeRange,
    double StartFraction,
    double WidthFraction,
    bool IsOnAir,
    bool IsGap,
    bool IsDemo);

public sealed record EpgTimelineRow(
    Media Channel,
    int Index,
    bool HasGuideData,
    IReadOnlyList<EpgTimelineBlock> Blocks);

public sealed record EpgTimelineSnapshot(
    DateTimeOffset WindowStartUtc,
    DateTimeOffset WindowEndUtc,
    IReadOnlyList<DateTimeOffset> SlotStartsUtc,
    double? NowMarkerFraction,
    IReadOnlyList<EpgTimelineRow> Rows,
    int TotalLiveCount,
    int MatchedWithEpgCount);

public static class EpgTimelineBuilder
{
    public static readonly TimeSpan DefaultWindowDuration = TimeSpan.FromHours(3);
    static readonly TimeSpan SlotDuration = TimeSpan.FromMinutes(30);

    public static DateTimeOffset AlignWindowStart(DateTimeOffset anchorUtc, TimeZoneInfo? tz = null)
    {
        var zone = tz ?? TimeZoneInfo.Local;
        var local = TimeZoneInfo.ConvertTime(anchorUtc, zone);
        int flooredMin = local.Minute >= 30 ? 30 : 0;
        var alignedLocal = new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, flooredMin, 0, local.Offset);
        return alignedLocal.ToUniversalTime();
    }

    public static EpgTimelineSnapshot Build(
        IReadOnlyList<Media> liveChannels,
        EpgGuide guide,
        DateTimeOffset nowUtc,
        DateTimeOffset windowStartUtc,
        TimeSpan windowDuration,
        string searchQuery = "",
        bool onlyWithEpg = false,
        bool demoMode = false,
        TimeZoneInfo? tz = null)
    {
        if (windowDuration <= TimeSpan.Zero)
            windowDuration = DefaultWindowDuration;
        var zone = tz ?? TimeZoneInfo.Local;
        var windowEndUtc = windowStartUtc + windowDuration;

        int slotCount = Math.Max(1, (int)Math.Round(windowDuration.TotalMinutes / SlotDuration.TotalMinutes));
        var slots = new List<DateTimeOffset>(slotCount);
        for (int i = 0; i < slotCount; i++)
            slots.Add(windowStartUtc + TimeSpan.FromTicks(SlotDuration.Ticks * i));

        double totalSec = Math.Max(1.0, windowDuration.TotalSeconds);
        double nowFracRaw = (nowUtc - windowStartUtc).TotalSeconds / totalSec;
        double? nowMarker = nowFracRaw is >= 0.0 and <= 1.0 ? nowFracRaw : null;

        string normQuery = string.IsNullOrWhiteSpace(searchQuery) ? "" : Library.Normalize(searchQuery.Trim());
        string noDataLabel = Strings.Get("epg_grid.no_data");

        var rows = new List<EpgTimelineRow>(Math.Min(liveChannels.Count, 256));
        int totalLive = 0;
        int matchedWithEpg = 0;

        for (int i = 0; i < liveChannels.Count; i++)
        {
            var ch = liveChannels[i];
            if (ch.Kind != Kind.Live) continue;
            totalLive++;

            bool hasGuideData = false;
            var blocks = new List<EpgTimelineBlock>();

            if (demoMode)
            {
                blocks = BuildDemoBlocks(ch, nowUtc, windowStartUtc, windowEndUtc, totalSec, zone);
                hasGuideData = blocks.Count > 0;
            }
            else if (guide.HasData)
            {
                var schedule = guide.GetSchedule(ch, windowStartUtc, windowDuration, maxItems: 24);
                if (schedule.Count > 0)
                {
                    hasGuideData = true;
                    for (int pIdx = 0; pIdx < schedule.Count; pIdx++)
                    {
                        var prog = schedule[pIdx];
                        var clippedStart = prog.StartUtc < windowStartUtc ? windowStartUtc : prog.StartUtc;
                        var clippedEnd = prog.StopUtc > windowEndUtc ? windowEndUtc : prog.StopUtc;
                        if (clippedEnd <= clippedStart) continue;

                        double startFrac = Math.Clamp((clippedStart - windowStartUtc).TotalSeconds / totalSec, 0.0, 0.99);
                        double widthFrac = Math.Max(0.02, Math.Min(1.0 - startFrac, (clippedEnd - clippedStart).TotalSeconds / totalSec));
                        bool onAir = prog.StartUtc <= nowUtc && nowUtc < prog.StopUtc;
                        blocks.Add(new EpgTimelineBlock(
                            Program: prog,
                            Title: prog.Title,
                            TimeRange: EpgGuide.FormatRange(prog, zone),
                            StartFraction: startFrac,
                            WidthFraction: widthFrac,
                            IsOnAir: onAir,
                            IsGap: false,
                            IsDemo: false));
                    }
                }
            }

            if (hasGuideData)
                matchedWithEpg++;

            if (onlyWithEpg && !demoMode && !hasGuideData)
                continue;

            if (normQuery.Length > 0)
            {
                bool match = Library.Normalize(ch.Title).Contains(normQuery, StringComparison.Ordinal)
                    || (!string.IsNullOrWhiteSpace(ch.Group) && Library.Normalize(ch.Group).Contains(normQuery, StringComparison.Ordinal));
                if (!match)
                {
                    for (int b = 0; b < blocks.Count; b++)
                    {
                        if (!blocks[b].IsGap && Library.Normalize(blocks[b].Title).Contains(normQuery, StringComparison.Ordinal))
                        {
                            match = true;
                            break;
                        }
                    }
                }
                if (!match) continue;
            }

            if (blocks.Count == 0)
            {
                blocks.Add(new EpgTimelineBlock(
                    Program: null,
                    Title: noDataLabel,
                    TimeRange: "",
                    StartFraction: 0.0,
                    WidthFraction: 1.0,
                    IsOnAir: false,
                    IsGap: true,
                    IsDemo: false));
            }

            rows.Add(new EpgTimelineRow(ch, totalLive, hasGuideData, blocks));
        }

        return new EpgTimelineSnapshot(windowStartUtc, windowEndUtc, slots, nowMarker, rows, totalLive, matchedWithEpg);
    }

    static List<EpgTimelineBlock> BuildDemoBlocks(
        Media ch,
        DateTimeOffset nowUtc,
        DateTimeOffset windowStartUtc,
        DateTimeOffset windowEndUtc,
        double totalSec,
        TimeZoneInfo zone)
    {
        var list = new List<EpgTimelineBlock>(3);
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, zone);
        var baseHour = new DateTimeOffset(localNow.Year, localNow.Month, localNow.Day, localNow.Hour, 0, 0, localNow.Offset).ToUniversalTime();

        Demo.UpcomingShows.TryGetValue(ch.Group, out var next);
        string[] titles =
        [
            !string.IsNullOrWhiteSpace(ch.Show) ? ch.Show : ch.Title,
            !string.IsNullOrWhiteSpace(next.Next1) ? next.Next1 : ch.Title,
            !string.IsNullOrWhiteSpace(next.Next2) ? next.Next2 : ch.Title
        ];

        for (int i = 0; i < 3; i++)
        {
            var s = baseHour.AddHours(i);
            var e = s.AddHours(1);
            var cs = s < windowStartUtc ? windowStartUtc : s;
            var ce = e > windowEndUtc ? windowEndUtc : e;
            if (ce <= cs) continue;

            double sf = Math.Clamp((cs - windowStartUtc).TotalSeconds / totalSec, 0.0, 0.99);
            double wf = Math.Max(0.02, Math.Min(1.0 - sf, (ce - cs).TotalSeconds / totalSec));
            bool onAir = s <= nowUtc && nowUtc < e;
            var range = $"{EpgGuide.FormatTime(s, zone)}–{EpgGuide.FormatTime(e, zone)}";
            list.Add(new EpgTimelineBlock(null, titles[i], range, sf, wf, onAir, IsGap: false, IsDemo: true));
        }
        return list;
    }
}
