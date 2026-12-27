using System.Globalization;

namespace Reyvu.Core;

public sealed class CatalogSearchIndex
{
    public readonly record struct Entry(string Title, string Group, string Show, string Episodes);

    readonly Dictionary<string, Entry> entries;

    public CatalogSearchIndex(IEnumerable<Media> items, IReadOnlyDictionary<string, List<Media>>? seriesEpisodes = null)
    {
        entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var m in items)
        {
            if (m.Id.Length > 0 && !entries.ContainsKey(m.Id))
            {
                string epNorm = "";
                if (seriesEpisodes is not null && seriesEpisodes.TryGetValue(m.Id, out var eps) && eps.Count > 0)
                    epNorm = Library.Normalize(string.Join(" ", eps.Select(e => e.Title).Where(t => !string.IsNullOrWhiteSpace(t))));
                entries[m.Id] = new Entry(
                    Library.Normalize(m.Title),
                    Library.Normalize(m.Group),
                    Library.Normalize(m.Show),
                    epNorm);
            }
        }
    }

    public int Count => entries.Count;

    public Entry GetOrCompute(Media media)
    {
        if (media.Id.Length > 0 && entries.TryGetValue(media.Id, out var existing))
            return existing;
        return new Entry(
            Library.Normalize(media.Title),
            Library.Normalize(media.Group),
            Library.Normalize(media.Show),
            "");
    }

    public int ScoreMatch(Media media, string normalizedQuery, string? extraNormalized = null)
    {
        if (normalizedQuery.Length == 0) return 0;
        var e = GetOrCompute(media);
        if (e.Title == normalizedQuery) return 0;
        if (e.Title.StartsWith(normalizedQuery, StringComparison.Ordinal)) return 1;
        if (e.Title.Contains(" " + normalizedQuery, StringComparison.Ordinal)) return 2;
        if (e.Title.Contains(normalizedQuery, StringComparison.Ordinal)) return 3;
        if (e.Show.Contains(normalizedQuery, StringComparison.Ordinal)
            || e.Group.Contains(normalizedQuery, StringComparison.Ordinal)
            || (e.Episodes.Length > 0 && e.Episodes.Contains(normalizedQuery, StringComparison.Ordinal)))
            return 4;
        if (!string.IsNullOrEmpty(extraNormalized) && extraNormalized.Contains(normalizedQuery, StringComparison.Ordinal))
            return 4;
        if (normalizedQuery.Contains(' '))
        {
            var combined = $"{e.Title} {e.Show} {e.Group} {e.Episodes} {extraNormalized}";
            if (combined.Contains(normalizedQuery, StringComparison.Ordinal))
                return 4;
        }
        return -1;
    }

    public bool Matches(Media media, string normalizedQuery, string? extraNormalized = null) =>
        ScoreMatch(media, normalizedQuery, extraNormalized) >= 0;
}

public static class Catalog
{
    public const string AllGroupToken = "__ALL__";

    public static bool IsAllGroup(string? group) =>
        string.IsNullOrWhiteSpace(group)
        || group == AllGroupToken
        || group == "Tümü"
        || string.Equals(group, Strings.Get("common.all"), StringComparison.OrdinalIgnoreCase);

    public static List<Media> SearchAndRank(IEnumerable<Media> source, string rawQuery, CatalogSearchIndex index)
    {
        var norm = Library.Normalize((rawQuery ?? "").Trim());
        if (norm.Length == 0) return source.ToList();

        var hits = new List<(Media Item, int Score, int Order)>();
        int order = 0;
        foreach (var m in source)
        {
            int score = index.ScoreMatch(m, norm);
            if (score >= 0)
                hits.Add((m, score, order));
            order++;
        }
        hits.Sort((a, b) =>
        {
            int cmp = a.Score.CompareTo(b.Score);
            return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
        });
        var result = new List<Media>(hits.Count);
        foreach (var h in hits) result.Add(h.Item);
        return result;
    }

    public static List<Media> SelectBalancedPage(IReadOnlyList<Media> ranked, int limit)
    {
        if (limit <= 0) return [];
        if (ranked.Count <= limit) return ranked is List<Media> l ? new List<Media>(l) : ranked.ToList();

        int liveCount = 0, movieCount = 0, seriesCount = 0;
        foreach (var m in ranked)
        {
            switch (m.Kind)
            {
                case Kind.Live: liveCount++; break;
                case Kind.Movie: movieCount++; break;
                case Kind.Series: seriesCount++; break;
            }
        }
        int presentKinds = (liveCount > 0 ? 1 : 0) + (movieCount > 0 ? 1 : 0) + (seriesCount > 0 ? 1 : 0);
        if (presentKinds <= 1)
            return ranked.Take(limit).ToList();

        int minPerKind = Math.Max(25, limit / presentKinds);
        int liveQuota = Math.Min(liveCount, minPerKind);
        int movieQuota = Math.Min(movieCount, minPerKind);
        int seriesQuota = Math.Min(seriesCount, minPerKind);

        var chosen = new bool[ranked.Count];
        int picked = 0, livePicked = 0, moviePicked = 0, seriesPicked = 0;

        for (int i = 0; i < ranked.Count && picked < limit; i++)
        {
            switch (ranked[i].Kind)
            {
                case Kind.Live when livePicked < liveQuota:
                    chosen[i] = true; livePicked++; picked++; break;
                case Kind.Movie when moviePicked < movieQuota:
                    chosen[i] = true; moviePicked++; picked++; break;
                case Kind.Series when seriesPicked < seriesQuota:
                    chosen[i] = true; seriesPicked++; picked++; break;
            }
        }

        for (int i = 0; i < ranked.Count && picked < limit; i++)
        {
            if (!chosen[i])
            {
                chosen[i] = true;
                picked++;
            }
        }

        var result = new List<Media>(picked);
        for (int i = 0; i < ranked.Count; i++)
            if (chosen[i]) result.Add(ranked[i]);
        return result;
    }

    public static List<Media> FilterAndSort(IEnumerable<Media> source, string? group, string? sortOrder)
    {
        var query = IsAllGroup(group)
            ? source
            : source.Where(m => string.Equals(m.Group, group, StringComparison.OrdinalIgnoreCase));

        var list = query.ToList();
        var cmpInfo = Strings.CurrentCulture.CompareInfo;
        switch (sortOrder)
        {
            case "title":
                list.Sort((a, b) => cmpInfo.Compare(a.Title, b.Title, CompareOptions.IgnoreCase));
                break;
            case "newest":
                list.Sort((a, b) =>
                {
                    int cmp = b.Year.CompareTo(a.Year);
                    return cmp != 0 ? cmp : cmpInfo.Compare(a.Title, b.Title, CompareOptions.IgnoreCase);
                });
                break;
            case "rating":
                list.Sort((a, b) =>
                {
                    int cmp = b.Rating.CompareTo(a.Rating);
                    if (cmp != 0) return cmp;
                    cmp = b.Year.CompareTo(a.Year);
                    return cmp != 0 ? cmp : cmpInfo.Compare(a.Title, b.Title, CompareOptions.IgnoreCase);
                });
                break;
        }
        return list;
    }

    public static List<Media> FilterChannels(
        IEnumerable<Media> channels,
        string? category,
        string? query,
        Func<Media, string?>? extraText = null,
        CatalogSearchIndex? index = null)
    {
        bool filterGroup = !IsAllGroup(category);
        var norm = Library.Normalize((query ?? "").Trim());
        if (norm.Length == 0)
        {
            if (!filterGroup) return channels is List<Media> list ? new List<Media>(list) : channels.ToList();
            var grouped = new List<Media>();
            foreach (var c in channels)
                if (string.Equals(c.Group, category, StringComparison.OrdinalIgnoreCase))
                    grouped.Add(c);
            return grouped;
        }

        bool multiWord = norm.Contains(' ');
        var result = new List<Media>();
        foreach (var c in channels)
        {
            if (filterGroup && !string.Equals(c.Group, category, StringComparison.OrdinalIgnoreCase))
                continue;

            string title, group, show;
            if (index is not null)
            {
                var e = index.GetOrCompute(c);
                title = e.Title;
                group = e.Group;
                show = e.Show;
            }
            else
            {
                title = Library.Normalize(c.Title);
                group = Library.Normalize(c.Group);
                show = Library.Normalize(c.Show);
            }

            if (title.Contains(norm, StringComparison.Ordinal)
                || show.Contains(norm, StringComparison.Ordinal)
                || group.Contains(norm, StringComparison.Ordinal))
            {
                result.Add(c);
                continue;
            }

            string extraNorm = "";
            if (extraText is not null)
            {
                var extra = extraText(c);
                if (!string.IsNullOrEmpty(extra))
                {
                    extraNorm = Library.Normalize(extra);
                    if (extraNorm.Contains(norm, StringComparison.Ordinal))
                    {
                        result.Add(c);
                        continue;
                    }
                }
            }

            if (multiWord)
            {
                var combined = extraNorm.Length > 0
                    ? $"{title} {show} {group} {extraNorm}"
                    : $"{title} {show} {group}";
                if (combined.Contains(norm, StringComparison.Ordinal))
                    result.Add(c);
            }
        }
        return result;
    }
}
