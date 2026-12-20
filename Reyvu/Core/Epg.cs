using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Xml;

namespace Reyvu.Core;

public sealed record EpgProgram(
    string ChannelId,
    DateTimeOffset StartUtc,
    DateTimeOffset StopUtc,
    string Title,
    string Description = "",
    string Category = "");

public sealed record EpgNowNext(EpgProgram? Now, EpgProgram? Next);

public sealed record EpgLoadResult(
    EpgGuide Guide,
    int SourcesLoaded,
    int SourcesFailed,
    string? ErrorMessage);

public sealed class EpgGuide
{
    public static readonly EpgGuide Empty = new(
        new Dictionary<string, List<EpgProgram>>(StringComparer.OrdinalIgnoreCase),
        new Dictionary<string, string>(StringComparer.Ordinal),
        DateTimeOffset.MinValue);

    readonly Dictionary<string, List<EpgProgram>> programsByChannel;
    readonly Dictionary<string, string> normalizedNameToChannelId;
    readonly ConcurrentDictionary<string, string?> resolvedChannelCache = new(StringComparer.Ordinal);

    internal EpgGuide(
        Dictionary<string, List<EpgProgram>> programsByChannel,
        Dictionary<string, string> normalizedNameToChannelId,
        DateTimeOffset loadedAtUtc)
    {
        this.programsByChannel = programsByChannel;
        this.normalizedNameToChannelId = normalizedNameToChannelId;
        LoadedAtUtc = loadedAtUtc;
        ProgramCount = programsByChannel.Values.Sum(list => list.Count);
    }

    public DateTimeOffset LoadedAtUtc { get; }
    public int ChannelCount => programsByChannel.Count;
    public int ProgramCount { get; }
    public bool HasData => ProgramCount > 0;

    public string? ResolveChannelId(Media media)
    {
        if (programsByChannel.Count == 0) return null;
        if (media.Id.Length > 0 && resolvedChannelCache.TryGetValue(media.Id, out var cached))
            return cached;

        string? resolved = ResolveChannelIdUncached(media);
        if (media.Id.Length > 0)
            resolvedChannelCache.TryAdd(media.Id, resolved);
        return resolved;
    }

    string? ResolveChannelIdUncached(Media media)
    {
        if (!string.IsNullOrWhiteSpace(media.EpgId))
        {
            var epgId = media.EpgId.Trim();
            if (programsByChannel.ContainsKey(epgId))
                return epgId;
            var normId = Library.Normalize(epgId);
            if (normId.Length > 0 && normalizedNameToChannelId.TryGetValue(normId, out var mappedById) && programsByChannel.ContainsKey(mappedById))
                return mappedById;
        }

        if (!string.IsNullOrWhiteSpace(media.TvgName))
        {
            var tvg = media.TvgName.Trim();
            if (programsByChannel.ContainsKey(tvg))
                return tvg;
            var normTvg = Library.Normalize(tvg);
            if (normTvg.Length > 0 && normalizedNameToChannelId.TryGetValue(normTvg, out var mappedTvg) && programsByChannel.ContainsKey(mappedTvg))
                return mappedTvg;
        }

        var title = media.Title.Trim();
        if (title.Length > 0)
        {
            if (programsByChannel.ContainsKey(title))
                return title;
            var normTitle = Library.Normalize(title);
            if (normTitle.Length > 0 && normalizedNameToChannelId.TryGetValue(normTitle, out var mappedTitle) && programsByChannel.ContainsKey(mappedTitle))
                return mappedTitle;
        }

        return null;
    }

    public EpgNowNext GetNowNext(Media media, DateTimeOffset nowUtc)
    {
        var channelId = ResolveChannelId(media);
        if (channelId is null || !programsByChannel.TryGetValue(channelId, out var list) || list.Count == 0)
            return new EpgNowNext(null, null);

        EpgProgram? now = null;
        EpgProgram? next = null;

        int lo = 0, hi = list.Count - 1, idx = list.Count;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) / 2);
            if (list[mid].StopUtc > nowUtc)
            {
                idx = mid;
                hi = mid - 1;
            }
            else
            {
                lo = mid + 1;
            }
        }

        for (int i = idx; i < list.Count; i++)
        {
            var p = list[i];
            if (now is null && p.StartUtc <= nowUtc && nowUtc < p.StopUtc)
            {
                now = p;
                continue;
            }
            if (p.StartUtc >= (now?.StopUtc ?? nowUtc))
            {
                next = p;
                break;
            }
        }

        return new EpgNowNext(now, next);
    }

    public IReadOnlyList<EpgProgram> GetSchedule(Media media, DateTimeOffset fromUtc, TimeSpan window, int maxItems = 12)
    {
        var channelId = ResolveChannelId(media);
        if (channelId is null || !programsByChannel.TryGetValue(channelId, out var list) || list.Count == 0)
            return Array.Empty<EpgProgram>();

        var cutoffUtc = fromUtc + window;
        var result = new List<EpgProgram>(Math.Min(maxItems, 16));
        int lo = 0, hi = list.Count - 1, idx = list.Count;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) / 2);
            if (list[mid].StopUtc > fromUtc)
            {
                idx = mid;
                hi = mid - 1;
            }
            else
            {
                lo = mid + 1;
            }
        }
        for (int i = idx; i < list.Count; i++)
        {
            var p = list[i];
            if (p.StartUtc > cutoffUtc) break;
            result.Add(p);
            if (result.Count >= maxItems) break;
        }
        return result;
    }

    public static double ProgressRatio(EpgProgram program, DateTimeOffset nowUtc)
    {
        var total = (program.StopUtc - program.StartUtc).TotalSeconds;
        if (total <= 0) return 0;
        var elapsed = (nowUtc - program.StartUtc).TotalSeconds;
        return Math.Clamp(elapsed / total, 0.0, 1.0);
    }

    public static string FormatTime(DateTimeOffset utc, TimeZoneInfo? tz = null)
    {
        var local = TimeZoneInfo.ConvertTime(utc, tz ?? TimeZoneInfo.Local);
        return local.ToString("HH:mm", CultureInfo.InvariantCulture);
    }

    public static string FormatRange(EpgProgram program, TimeZoneInfo? tz = null) =>
        $"{FormatTime(program.StartUtc, tz)}–{FormatTime(program.StopUtc, tz)}";
}

public static class Xmltv
{
    public const long MaxUncompressedBytes = 128L * 1024 * 1024;
    public const long MaxXmlCharacters = 150_000_000L;

    static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        ConnectTimeout = TimeSpan.FromSeconds(15),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(90)
    };

    public static bool TryParseTimestamp(string? raw, out DateTimeOffset utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var s = raw.Trim();
        int space = s.IndexOf(' ');
        string datePart;
        string offsetPart;
        if (space >= 0)
        {
            datePart = s[..space].Trim();
            offsetPart = s[(space + 1)..].Trim();
        }
        else
        {
            int tzIdx = -1;
            for (int i = 8; i < s.Length; i++)
            {
                if (s[i] is '+' or '-' or 'Z' or 'z')
                {
                    tzIdx = i;
                    break;
                }
            }
            if (tzIdx >= 0)
            {
                datePart = s[..tzIdx];
                offsetPart = s[tzIdx..];
            }
            else
            {
                datePart = s;
                offsetPart = "";
            }
        }

        if (datePart.Length < 8 || !datePart.All(char.IsAsciiDigit))
            return false;

        int year = ParseDigits(datePart, 0, 4);
        int month = ParseDigits(datePart, 4, 2);
        int day = ParseDigits(datePart, 6, 2);
        int hour = datePart.Length >= 10 ? ParseDigits(datePart, 8, 2) : 0;
        int minute = datePart.Length >= 12 ? ParseDigits(datePart, 10, 2) : 0;
        int second = datePart.Length >= 14 ? ParseDigits(datePart, 12, 2) : 0;

        if (year < 1970 || year > 2200 || month is < 1 or > 12 || day is < 1 or > 31
            || hour is < 0 or > 23 || minute is < 0 or > 59 || second is < 0 or > 59)
            return false;

        TimeSpan offset = TimeSpan.Zero;
        if (offsetPart.Length > 0 && !offsetPart.Equals("Z", StringComparison.OrdinalIgnoreCase)
            && !offsetPart.Equals("UTC", StringComparison.OrdinalIgnoreCase)
            && !offsetPart.Equals("GMT", StringComparison.OrdinalIgnoreCase))
        {
            var clean = offsetPart.Replace(":", "");
            if (clean.Length is 5 && clean[0] is '+' or '-' && clean[1..].All(char.IsAsciiDigit))
            {
                int sign = clean[0] == '-' ? -1 : 1;
                int oh = ParseDigits(clean, 1, 2);
                int om = ParseDigits(clean, 3, 2);
                if (oh > 14 || om > 59) return false;
                offset = new TimeSpan(sign * oh, sign * om, 0);
            }
            else
            {
                return false;
            }
        }

        try
        {
            var dto = new DateTimeOffset(year, month, day, hour, minute, second, offset);
            utc = dto.ToUniversalTime();
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    static int ParseDigits(string s, int start, int len)
    {
        int value = 0;
        for (int i = 0; i < len; i++)
            value = value * 10 + (s[start + i] - '0');
        return value;
    }

    public static EpgGuide Parse(
        Stream stream,
        DateTimeOffset? referenceNowUtc = null,
        TimeSpan? retentionPast = null,
        TimeSpan? retentionFuture = null,
        CancellationToken ct = default,
        ISet<string>? allowedChannelKeys = null)
    {
        var programs = new Dictionary<string, List<EpgProgram>>(StringComparer.OrdinalIgnoreCase);
        var nameMap = new Dictionary<string, string>(StringComparer.Ordinal);
        ParseInto(stream, programs, nameMap, referenceNowUtc, retentionPast, retentionFuture, ct, allowedChannelKeys);
        FinalizePrograms(programs);
        return new EpgGuide(programs, nameMap, DateTimeOffset.UtcNow);
    }

    public static async Task<EpgLoadResult> LoadAsync(
        IEnumerable<string> sources,
        Uri? origin = null,
        DateTimeOffset? referenceNowUtc = null,
        TimeSpan? retentionPast = null,
        TimeSpan? retentionFuture = null,
        CancellationToken ct = default,
        ISet<string>? allowedChannelKeys = null)
    {
        var uniqueSources = sources
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (uniqueSources.Count == 0)
            return new EpgLoadResult(EpgGuide.Empty, 0, 0, null);

        var programs = new Dictionary<string, List<EpgProgram>>(StringComparer.OrdinalIgnoreCase);
        var nameMap = new Dictionary<string, string>(StringComparer.Ordinal);
        int loaded = 0, failed = 0;
        string? lastError = null;

        foreach (var raw in uniqueSources)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var uri = ResolveSource(raw, origin)
                    ?? throw new ArgumentException("Geçersiz EPG adresi veya uzak listeden yerel dosya erişimi engellendi.");

                if (uri.IsFile)
                {
                    if (!File.Exists(uri.LocalPath))
                        throw new FileNotFoundException("EPG dosyası bulunamadı.");
                    await using var fs = new FileStream(uri.LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: false);
                    ParseInto(fs, programs, nameMap, referenceNowUtc, retentionPast, retentionFuture, ct, allowedChannelKeys);
                }
                else
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, uri);
                    req.Headers.TryAddWithoutValidation("Accept", "application/xml, text/xml, application/gzip, */*");
                    req.Headers.TryAddWithoutValidation("User-Agent", "Reyvu/0.4");
                    using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                    resp.EnsureSuccessStatusCode();
                    await using var netStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    ParseInto(netStream, programs, nameMap, referenceNowUtc, retentionPast, retentionFuture, ct, allowedChannelKeys);
                }
                loaded++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                lastError = DescribeSafeError(ex);
            }
        }

        if (loaded == 0)
            return new EpgLoadResult(EpgGuide.Empty, 0, failed, lastError ?? "Yayın rehberi alınamadı.");

        FinalizePrograms(programs);
        var guide = new EpgGuide(programs, nameMap, DateTimeOffset.UtcNow);
        return new EpgLoadResult(guide, loaded, failed, failed > 0 ? lastError : null);
    }

    public static Uri? ResolveSource(string value, Uri? origin)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        if (origin is not null && Uri.TryCreate(origin, trimmed, out var relative))
            return AllowedEpgUri(relative, origin);
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absolute))
            return AllowedEpgUri(absolute, origin);
        if (origin is not null && !origin.IsFile)
            return null;
        try
        {
            return new Uri(Path.GetFullPath(trimmed));
        }
        catch
        {
            return null;
        }
    }

    static Uri? AllowedEpgUri(Uri uri, Uri? origin) =>
        uri.Scheme is "http" or "https"
        || (uri.IsFile && (origin is null || origin.IsFile))
            ? uri
            : null;

    static string DescribeSafeError(Exception ex) => ex switch
    {
        XmlException => "XMLTV verisi geçersiz veya desteklenmeyen biçimde.",
        InvalidDataException => "Sıkıştırılmış EPG verisi okunamadı veya boyut sınırını aştı.",
        FileNotFoundException => "EPG dosyası bulunamadı.",
        TimeoutException => "EPG sunucusu zaman aşımına uğradı.",
        TaskCanceledException => "EPG sunucusu zaman aşımına uğradı.",
        HttpRequestException => "EPG sunucusuna bağlanılamadı.",
        ArgumentException a => Playlist.RedactSecrets(a.Message),
        _ => "Yayın rehberi okunamadı."
    };

    static void ParseInto(
        Stream input,
        Dictionary<string, List<EpgProgram>> programs,
        Dictionary<string, string> nameMap,
        DateTimeOffset? referenceNowUtc,
        TimeSpan? retentionPast,
        TimeSpan? retentionFuture,
        CancellationToken ct,
        ISet<string>? allowedChannelKeys)
    {
        var header = new byte[2];
        int read = ReadUpTo(input, header, 2);
        if (read == 0) throw new InvalidDataException("Boş EPG akışı.");

        using var prefixed = new PrefixStream(header, read, input);
        bool isGzip = read == 2 && header[0] == 0x1F && header[1] == 0x8B;
        Stream decoded = isGzip
            ? new GZipStream(prefixed, CompressionMode.Decompress, leaveOpen: true)
            : prefixed;

        try
        {
            using var bounded = new BoundedReadStream(decoded, MaxUncompressedBytes);
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
                IgnoreWhitespace = true,
                MaxCharactersInDocument = MaxXmlCharacters,
                MaxCharactersFromEntities = 1024,
                CheckCharacters = false
            };

            DateTimeOffset? minStopUtc = referenceNowUtc.HasValue
                ? referenceNowUtc.Value - (retentionPast ?? TimeSpan.FromHours(6))
                : null;
            DateTimeOffset? maxStartUtc = referenceNowUtc.HasValue
                ? referenceNowUtc.Value + (retentionFuture ?? TimeSpan.FromHours(48))
                : null;

            bool filterByChannel = allowedChannelKeys is { Count: > 0 };
            var allowedXmlIds = filterByChannel
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                : null;
            var channelIdPool = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var categoryPool = new Dictionary<string, string>(StringComparer.Ordinal);

            using var reader = XmlReader.Create(bounded, settings);
            int nodeCounter = 0;
            bool sawTvElement = false;

            while (reader.Read())
            {
                if ((++nodeCounter & 0x3FF) == 0)
                    ct.ThrowIfCancellationRequested();

                if (reader.NodeType != XmlNodeType.Element) continue;

                if (reader.LocalName.Equals("tv", StringComparison.OrdinalIgnoreCase))
                {
                    sawTvElement = true;
                    continue;
                }

                if (reader.LocalName.Equals("channel", StringComparison.OrdinalIgnoreCase))
                {
                    sawTvElement = true;
                    ReadChannel(reader, nameMap, allowedChannelKeys, allowedXmlIds, channelIdPool);
                }
                else if (reader.LocalName.Equals("programme", StringComparison.OrdinalIgnoreCase))
                {
                    sawTvElement = true;
                    ReadProgramme(reader, programs, minStopUtc, maxStartUtc, allowedChannelKeys, allowedXmlIds, channelIdPool, categoryPool);
                }
            }

            if (!sawTvElement)
                throw new XmlException("XMLTV kök öğesi (<tv>) bulunamadı.");
        }
        finally
        {
            if (isGzip) decoded.Dispose();
        }
    }

    static string InternLocal(Dictionary<string, string> pool, string value)
    {
        if (value.Length == 0) return "";
        if (pool.TryGetValue(value, out var existing))
            return existing;
        pool[value] = value;
        return value;
    }

    static void ReadChannel(
        XmlReader reader,
        Dictionary<string, string> nameMap,
        ISet<string>? allowedChannelKeys,
        HashSet<string>? allowedXmlIds,
        Dictionary<string, string> channelIdPool)
    {
        var rawId = reader.GetAttribute("id")?.Trim();
        if (string.IsNullOrEmpty(rawId))
        {
            if (!reader.IsEmptyElement) reader.Skip();
            return;
        }

        bool filter = allowedChannelKeys is { Count: > 0 };
        bool matched = !filter;
        string? normId = null;
        if (filter)
        {
            if (allowedChannelKeys!.Contains(rawId))
            {
                matched = true;
            }
            else
            {
                normId = Library.Normalize(rawId);
                if (normId.Length > 0 && allowedChannelKeys.Contains(normId))
                    matched = true;
            }
        }

        var id = InternLocal(channelIdPool, rawId);
        List<string>? displayNames = filter && !matched ? [] : null;
        if (!filter || matched)
        {
            allowedXmlIds?.Add(id);
            RegisterName(nameMap, id, id, normId);
        }

        if (reader.IsEmptyElement) return;

        int depth = reader.Depth;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                break;
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName.Equals("display-name", StringComparison.OrdinalIgnoreCase))
            {
                var display = reader.ReadElementContentAsString().Trim();
                if (display.Length > 0)
                {
                    if (matched)
                    {
                        RegisterName(nameMap, display, id);
                    }
                    else
                    {
                        var normDisplay = Library.Normalize(display);
                        displayNames!.Add(normDisplay);
                        if (allowedChannelKeys!.Contains(display) || (normDisplay.Length > 0 && allowedChannelKeys.Contains(normDisplay)))
                        {
                            matched = true;
                            allowedXmlIds?.Add(id);
                            RegisterName(nameMap, id, id, normId);
                            foreach (var dn in displayNames)
                                if (dn.Length > 0 && !nameMap.ContainsKey(dn))
                                    nameMap[dn] = id;
                            displayNames.Clear();
                        }
                    }
                }
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                    break;
            }
        }
    }

    static void RegisterName(Dictionary<string, string> nameMap, string name, string channelId, string? preNormalized = null)
    {
        var norm = preNormalized ?? Library.Normalize(name);
        if (norm.Length > 0 && !nameMap.ContainsKey(norm))
            nameMap[norm] = channelId;
    }

    static void ReadProgramme(
        XmlReader reader,
        Dictionary<string, List<EpgProgram>> programs,
        DateTimeOffset? minStopUtc,
        DateTimeOffset? maxStartUtc,
        ISet<string>? allowedChannelKeys,
        HashSet<string>? allowedXmlIds,
        Dictionary<string, string> channelIdPool,
        Dictionary<string, string> categoryPool)
    {
        var rawChannelId = reader.GetAttribute("channel")?.Trim();
        if (string.IsNullOrEmpty(rawChannelId))
        {
            if (!reader.IsEmptyElement) reader.Skip();
            return;
        }

        if (allowedChannelKeys is { Count: > 0 })
        {
            bool allowed = allowedXmlIds!.Contains(rawChannelId)
                || allowedChannelKeys.Contains(rawChannelId);
            if (!allowed)
            {
                var normCh = Library.Normalize(rawChannelId);
                if (normCh.Length > 0 && allowedChannelKeys.Contains(normCh))
                {
                    allowed = true;
                    allowedXmlIds.Add(rawChannelId);
                }
            }
            if (!allowed)
            {
                if (!reader.IsEmptyElement) reader.Skip();
                return;
            }
        }

        var startRaw = reader.GetAttribute("start");
        var stopRaw = reader.GetAttribute("stop");

        if (!TryParseTimestamp(startRaw, out var startUtc))
        {
            if (!reader.IsEmptyElement) reader.Skip();
            return;
        }

        DateTimeOffset stopUtc = TryParseTimestamp(stopRaw, out var parsedStop) && parsedStop > startUtc
            ? parsedStop
            : DateTimeOffset.MinValue;

        if (maxStartUtc.HasValue && startUtc > maxStartUtc.Value)
        {
            if (!reader.IsEmptyElement) reader.Skip();
            return;
        }
        if (minStopUtc.HasValue && stopUtc != DateTimeOffset.MinValue && stopUtc <= minStopUtc.Value)
        {
            if (!reader.IsEmptyElement) reader.Skip();
            return;
        }

        string title = "", desc = "", category = "";
        if (!reader.IsEmptyElement)
        {
            int depth = reader.Depth;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                    break;
                if (reader.NodeType != XmlNodeType.Element) continue;

                if (reader.LocalName.Equals("title", StringComparison.OrdinalIgnoreCase))
                {
                    var val = reader.ReadElementContentAsString().Trim();
                    if (title.Length == 0 && val.Length > 0) title = val;
                }
                else if (reader.LocalName.Equals("desc", StringComparison.OrdinalIgnoreCase))
                {
                    var val = reader.ReadElementContentAsString().Trim();
                    if (desc.Length == 0 && val.Length > 0) desc = val;
                }
                else if (reader.LocalName.Equals("category", StringComparison.OrdinalIgnoreCase))
                {
                    var val = reader.ReadElementContentAsString().Trim();
                    if (category.Length == 0 && val.Length > 0) category = InternLocal(categoryPool, val);
                }

                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                    break;
            }
        }

        if (title.Length == 0) return;

        var channelId = InternLocal(channelIdPool, rawChannelId);
        if (!programs.TryGetValue(channelId, out var list))
        {
            list = [];
            programs[channelId] = list;
        }
        list.Add(new EpgProgram(channelId, startUtc, stopUtc, title, desc, category));
    }

    static void FinalizePrograms(Dictionary<string, List<EpgProgram>> programs)
    {
        foreach (var (_, list) in programs)
        {
            list.Sort((a, b) => a.StartUtc.CompareTo(b.StartUtc));
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].StopUtc == DateTimeOffset.MinValue)
                {
                    var fallbackStop = i + 1 < list.Count && list[i + 1].StartUtc > list[i].StartUtc
                        ? list[i + 1].StartUtc
                        : list[i].StartUtc + TimeSpan.FromHours(1);
                    list[i] = list[i] with { StopUtc = fallbackStop };
                }
            }
            // Deduplicate identical start times
            for (int i = list.Count - 1; i > 0; i--)
            {
                if (list[i].StartUtc == list[i - 1].StartUtc && list[i].Title == list[i - 1].Title)
                    list.RemoveAt(i);
            }
            list.TrimExcess();
        }
    }

    static int ReadUpTo(Stream s, byte[] buffer, int count)
    {
        int total = 0;
        while (total < count)
        {
            int n = s.Read(buffer, total, count - total);
            if (n <= 0) break;
            total += n;
        }
        return total;
    }

    sealed class PrefixStream(byte[] prefix, int prefixLen, Stream inner) : Stream
    {
        int offset;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int o, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int o, int count)
        {
            if (offset < prefixLen)
            {
                int take = Math.Min(count, prefixLen - offset);
                Buffer.BlockCopy(prefix, offset, buffer, o, take);
                offset += take;
                return take;
            }
            return inner.Read(buffer, o, count);
        }
    }

    sealed class BoundedReadStream(Stream inner, long maxBytes) : Stream
    {
        long totalRead;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int o, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = inner.Read(buffer, offset, count);
            if (n > 0)
            {
                totalRead += n;
                if (totalRead > maxBytes)
                    throw new InvalidDataException("EPG verisi izin verilen maksimum boyutu aştı.");
            }
            return n;
        }
    }
}
