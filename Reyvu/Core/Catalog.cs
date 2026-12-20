using System.Globalization;

namespace Reyvu.Core;

public sealed class CatalogSearchIndex
{
    public readonly record struct Entry(string Title, string Group, string Show);

    readonly Dictionary<string, Entry> entries;

    public CatalogSearchIndex(IEnumerable<Media> items)
    {
        entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var m in items)
        {
            if (m.Id.Length > 0 && !entries.ContainsKey(m.Id))
                entries[m.Id] = new Entry(
                    Library.Normalize(m.Title),
                    Library.Normalize(m.Group),
                    Library.Normalize(m.Show));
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
            Library.Normalize(media.Show));
    }

    public bool Matches(Media media, string normalizedQuery, string? extraNormalized = null)
    {
        if (normalizedQuery.Length == 0) return true;
        var e = GetOrCompute(media);
        if (e.Title.Contains(normalizedQuery, StringComparison.Ordinal)
            || e.Show.Contains(normalizedQuery, StringComparison.Ordinal)
            || e.Group.Contains(normalizedQuery, StringComparison.Ordinal))
            return true;
        if (!string.IsNullOrEmpty(extraNormalized) && extraNormalized.Contains(normalizedQuery, StringComparison.Ordinal))
            return true;
        if (normalizedQuery.Contains(' '))
        {
            var combined = string.IsNullOrEmpty(extraNormalized)
                ? $"{e.Title} {e.Show} {e.Group}"
                : $"{e.Title} {e.Show} {e.Group} {extraNormalized}";
            return combined.Contains(normalizedQuery, StringComparison.Ordinal);
        }
        return false;
    }
}

public static class Catalog
{
    public const string AllGroupToken = "__ALL__";

    public static bool IsAllGroup(string? group) =>
        string.IsNullOrWhiteSpace(group)
        || group == AllGroupToken
        || group == "Tümü"
        || string.Equals(group, Strings.Get("common.all"), StringComparison.OrdinalIgnoreCase);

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
