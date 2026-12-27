using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Reyvu.Core;

public sealed record PlaylistResult(
    List<Media> Items,
    List<string> EpgUrls,
    Dictionary<string, List<Media>>? SeriesEpisodes = null);

public static partial class Playlist
{
    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
        {
            Timeout = TimeSpan.FromSeconds(60)
        };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Reyvu/0.8");
        return client;
    }

    [GeneratedRegex("""(?i)^(?<name>.+?)\s*(?:[-–:|]\s*)?(?:S(?<s>\d{1,2})\s*[-._ ]?\s*[EB](?<e>\d{1,3})|(?<s>\d{1,2})x(?<e>\d{1,3})|Sezon\s*(?<s>\d{1,2})\s*(?:[-–:|, ]+)?B[oö]l[uü]m\s*(?<e>\d{1,3})|(?<s>\d{1,2})\.\s*Sezon\s*(?:[-–:|, ]+)?(?<e>\d{1,3})\.\s*B[oö]l[uü]m)(?:\s*[-–:|]\s*(?<epTitle>.*))?$""")]
    private static partial Regex EpisodePattern();

    [GeneratedRegex("""(?i)^(?<name>.+?)\s*(?:[-–:|]\s*)?(?:(?:B[oö]l[uü]m|Episode|Ep\.?)\s*(?<e>\d{1,3})|(?<e>\d{1,3})\.\s*B[oö]l[uü]m)(?:\s*[-–:|]\s*(?<epTitle>.*))?$""")]
    private static partial Regex EpisodeOnlyPattern();

    [GeneratedRegex("""(?i)(?:\bimdb\s*[:\-]?\s*(?<r>10(?:[.,]0)?|\d(?:[.,]\d)?)|\(\s*(?<r>10(?:[.,]0)?|\d(?:[.,]\d)?)\s*/\s*10\s*\)|★\s*(?<r>10(?:[.,]0)?|\d(?:[.,]\d)?))""")]
    private static partial Regex TitleRatingRegex();

    [GeneratedRegex("""\b(19\d{2}|20[0-3]\d)\b""")]
    private static partial Regex YearRegex();

    public static bool TryParseEpisodeInfo(string? title, out string seriesName, out int season, out int episode, out string episodeTitle, bool allowEpisodeOnly = false)
    {
        seriesName = "";
        season = 0;
        episode = 0;
        episodeTitle = "";
        if (string.IsNullOrWhiteSpace(title)) return false;

        var trimmed = title.Trim();
        var m = EpisodePattern().Match(trimmed);
        if (m.Success)
        {
            var baseName = m.Groups["name"].Value.Trim(' ', '-', '–', ':', '|', '_');
            if (baseName.Length == 0) return false;
            if (!int.TryParse(m.Groups["s"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out season) || season < 0 || season > 99)
                return false;
            if (!int.TryParse(m.Groups["e"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out episode) || episode <= 0 || episode > 999)
                return false;

            seriesName = baseName;
            episodeTitle = m.Groups["epTitle"].Value.Trim();
            return true;
        }

        if (allowEpisodeOnly)
        {
            var em = EpisodeOnlyPattern().Match(trimmed);
            if (em.Success)
            {
                var baseName = em.Groups["name"].Value.Trim(' ', '-', '–', ':', '|', '_');
                if (baseName.Length == 0) return false;
                if (!int.TryParse(em.Groups["e"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out episode) || episode <= 0 || episode > 999)
                    return false;

                season = 1;
                seriesName = baseName;
                episodeTitle = em.Groups["epTitle"].Value.Trim();
                return true;
            }
        }

        return false;
    }

    public static bool IsSeriesGroupTitle(string? group)
    {
        if (string.IsNullOrWhiteSpace(group)) return false;
        var norm = Library.Normalize(group);
        if (norm.Length == 0) return false;

        bool hasMovieWord = false;
        bool hasSeriesWord = false;
        var tokens = norm.Split([' ', '/', '|', '-', '–', ':', '_', '(', ')', '[', ']', ',', '.'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var t in tokens)
        {
            if (t is "film" or "filmler" or "filmleri" or "movie" or "movies" or "vod" or "cinema" or "sinema")
                hasMovieWord = true;
            if (t is "dizi" or "diziler" or "dizileri" or "series" or "serie" or "serien" or "anime" or "animes")
                hasSeriesWord = true;
        }
        if (norm.Contains("tv shows", StringComparison.Ordinal) || norm.Contains("tv series", StringComparison.Ordinal))
            hasSeriesWord = true;

        return hasSeriesWord && !hasMovieWord;
    }

    public static double TryParseRating(string? attrValue, string? rating5Value, string? title)
    {
        if (TryParseTenScale(attrValue, out double r)) return r;
        if (TryParseFiveScale(rating5Value, out double r5)) return r5;
        if (!string.IsNullOrWhiteSpace(title))
        {
            var m = TitleRatingRegex().Match(title);
            if (m.Success && TryParseTenScale(m.Groups["r"].Value, out double rt))
                return rt;
        }
        return 0;
    }

    static bool TryParseTenScale(string? raw, out double result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim();
        int slash = s.IndexOf('/');
        if (slash > 0) s = s[..slash].Trim();
        s = s.Replace(',', '.');
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v is >= 0.5 and <= 10.0)
        {
            result = Math.Round(v, 1, MidpointRounding.AwayFromZero);
            return true;
        }
        return false;
    }

    static bool TryParseFiveScale(string? raw, out double result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim().Replace(',', '.');
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v is >= 0.25 and <= 5.0)
        {
            result = Math.Round(v * 2.0, 1, MidpointRounding.AwayFromZero);
            return true;
        }
        return false;
    }

    static int TryParseYear(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        var m = YearRegex().Match(raw);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int y) ? y : 0;
    }

    [GeneratedRegex("""(?<key>[\w-]+)\s*=\s*(?:"(?<value>[^"]*)"|'(?<value>[^']*)'|(?<value>[^\s,]+))""")]
    private static partial Regex Attribute();

    [GeneratedRegex("""(?i)([?&](?:password|pass|pwd|username|user|token|api_key|apikey|key|auth)=)([^&\s]+)""")]
    private static partial Regex SensitiveQueryRegex();

    [GeneratedRegex("""(?i)(https?://)([^/\s:@]+):([^/\s@]+)@""")]
    private static partial Regex SensitiveUserInfoRegex();

    [GeneratedRegex("""(?i)(/(?:live|movie|series)/)([^/\s]+)/([^/\s]+)/""")]
    private static partial Regex SensitiveXtreamPathRegex();

    public static string RedactSecrets(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var s = SensitiveUserInfoRegex().Replace(text, "$1***:***@");
        s = SensitiveQueryRegex().Replace(s, "$1***");
        s = SensitiveXtreamPathRegex().Replace(s, "$1***/***/");
        return s;
    }

    public static List<Media> Parse(string text, Uri? origin = null) =>
        ParseWithMetadata(text, origin).Items;

    public static PlaylistResult ParseWithMetadata(string text, Uri? origin = null)
    {
        using var lines = new StringReader(text);
        var items = new List<Media>();
        var epgUrls = new List<string>();
        var seriesEpisodes = new Dictionary<string, List<Media>>(StringComparer.Ordinal);
        var seriesPlaceholders = new Dictionary<string, int>(StringComparer.Ordinal);
        var seenEpg = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string title = "", group = "";

        while (lines.ReadLine() is { } raw)
        {
            var line = raw.Trim().TrimStart('\uFEFF');
            if (line.Length == 0) continue;

            if (line.StartsWith("#EXTM3U", StringComparison.OrdinalIgnoreCase))
            {
                foreach (Match match in Attribute().Matches(line[7..]))
                {
                    var key = match.Groups["key"].Value;
                    if (!key.Equals("x-tvg-url", StringComparison.OrdinalIgnoreCase)
                        && !key.Equals("url-tvg", StringComparison.OrdinalIgnoreCase))
                        continue;

                    foreach (var part in match.Groups["value"].Value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var resolved = Xmltv.ResolveSource(part, origin);
                        if (resolved is not null && seenEpg.Add(resolved.AbsoluteUri))
                            epgUrls.Add(resolved.AbsoluteUri);
                    }
                }
                continue;
            }

            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                attributes.Clear();
                var info = line[8..];
                var comma = MetadataEnd(info);
                foreach (Match match in Attribute().Matches(info[..(comma < 0 ? info.Length : comma)]))
                    attributes[match.Groups["key"].Value] = match.Groups["value"].Value;
                title = comma < 0 ? "" : info[(comma + 1)..].Trim();
                group = attributes.GetValueOrDefault("group-title", "");
                continue;
            }
            if (line.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase))
            {
                group = line[8..].Trim();
                continue;
            }
            if (line[0] == '#') continue;

            var target = Resolve(line, origin);
            if (target is not null)
            {
                var tvgName = attributes.GetValueOrDefault("tvg-name", "");
                var display = First(title, tvgName, FileName(target));
                var channelId = attributes.GetValueOrDefault("tvg-id", "");
                var path = target.AbsolutePath;
                var ext = Path.GetExtension(path).ToLowerInvariant();
                bool hasSeriesPath = path.Contains("/series/", StringComparison.OrdinalIgnoreCase);
                bool hasMoviePath = path.Contains("/movie/", StringComparison.OrdinalIgnoreCase);
                bool hasVideoExt = ext is ".mp4" or ".mkv" or ".webm" or ".avi" or ".mov";
                bool isSeriesGroup = IsSeriesGroupTitle(group);
                bool allowEpOnly = hasSeriesPath || isSeriesGroup || hasVideoExt;
                string seriesBase = "", epExtraTitle = "";
                int seasonNum = 0, episodeNum = 0;
                bool hasEpisodeInfo = !hasMoviePath && TryParseEpisodeInfo(display, out seriesBase, out seasonNum, out episodeNum, out epExtraTitle, allowEpisodeOnly: allowEpOnly);
                bool isSeries = hasSeriesPath
                    || (hasEpisodeInfo && (hasVideoExt || !path.Contains("/live/", StringComparison.OrdinalIgnoreCase)))
                    || (!hasMoviePath && hasVideoExt && isSeriesGroup);
                bool isMovie = !isSeries && (hasMoviePath || hasVideoExt);
                var kind = isSeries ? Kind.Series : isMovie ? Kind.Movie : Kind.Live;
                var source = origin is null ? SafeScope(target) : SafeScope(origin);
                var logo = Resolve(attributes.GetValueOrDefault("tvg-logo", ""), origin);
                var logoUrl = logo?.AbsoluteUri ?? "";
                var ratingAttr = First(
                    attributes.GetValueOrDefault("imdb-rating", ""),
                    attributes.GetValueOrDefault("imdb", ""),
                    attributes.GetValueOrDefault("tvg-rating", ""),
                    attributes.GetValueOrDefault("rating", ""));
                double itemRating = kind == Kind.Live ? 0 : TryParseRating(ratingAttr, null, display);

                if (isSeries && hasEpisodeInfo)
                {
                    var groupKey = group + "|" + Library.Normalize(seriesBase);
                    var parentId = StableId(source, "M3USeries", groupKey);
                    var epIdentity = $"{parentId}|S{seasonNum:D2}E{episodeNum:D3}|{FileName(target)}";
                    var epId = StableId(source, "M3UEpisode", epIdentity);
                    if (seen.Add(epId))
                    {
                        var epLabel = string.IsNullOrWhiteSpace(epExtraTitle) ? display : epExtraTitle;
                        var epMedia = new Media(
                            epId, epLabel, Kind.Series, target.AbsoluteUri, group, logoUrl,
                            Season: seasonNum, Episode: episodeNum, SeriesId: parentId,
                            EpgId: channelId, TvgName: tvgName, Rating: itemRating);

                        if (!seriesEpisodes.TryGetValue(parentId, out var epList))
                        {
                            epList = [];
                            seriesEpisodes[parentId] = epList;
                            seriesPlaceholders[parentId] = items.Count;
                            items.Add(new Media(
                                parentId, seriesBase, Kind.Series, "", group, logoUrl,
                                Season: 1, Episode: 0, SeriesId: "",
                                EpgId: channelId, TvgName: tvgName, Rating: itemRating));
                        }
                        else
                        {
                            int pIdx = seriesPlaceholders[parentId];
                            if (logoUrl.Length > 0 && items[pIdx].Image.Length == 0)
                                items[pIdx] = items[pIdx] with { Image = logoUrl };
                            if (itemRating > 0 && items[pIdx].Rating <= 0)
                                items[pIdx] = items[pIdx] with { Rating = itemRating };
                        }
                        epList.Add(epMedia);
                    }
                }
                else
                {
                    var identity = channelId.Length > 0 ? channelId : display + "|" + group + "|" + FileName(target);
                    var id = StableId(source, kind.ToString(), identity);
                    if (seen.Add(id))
                    {
                        items.Add(new Media(
                            id, display, kind, target.AbsoluteUri, group, logoUrl,
                            EpgId: channelId, TvgName: tvgName, Rating: itemRating));
                    }
                }
            }
            attributes.Clear();
            title = group = "";
        }

        if (seriesEpisodes.Count > 0)
        {
            foreach (var (parentId, epList) in seriesEpisodes)
            {
                epList.Sort((a, b) =>
                {
                    int cmp = a.Season.CompareTo(b.Season);
                    return cmp != 0 ? cmp : a.Episode.CompareTo(b.Episode);
                });
                int distinctSeasons = epList.Select(e => e.Season).Distinct().Count();
                int idx = seriesPlaceholders[parentId];
                items[idx] = items[idx] with { Season = Math.Max(1, distinctSeasons) };
            }
        }

        return new PlaylistResult(items, epgUrls, seriesEpisodes.Count > 0 ? seriesEpisodes : null);
    }

    public static async Task<List<Media>> LoadAsync(string path, CancellationToken ct) =>
        (await LoadWithMetadataAsync(path, ct)).Items;

    public static async Task<PlaylistResult> LoadWithMetadataAsync(string path, CancellationToken ct)
    {
        var origin = Resolve(path.Trim(), null) ?? throw new ArgumentException("Invalid playlist path.");
        var text = origin.IsFile
            ? await File.ReadAllTextAsync(origin.LocalPath, ct)
            : await DownloadAsync(origin, ct);
        if (text.Contains("#EXT-X-TARGETDURATION", StringComparison.Ordinal)
            || text.Contains("#EXT-X-STREAM-INF", StringComparison.Ordinal))
            return new PlaylistResult(
                [new Media(StableId(SafeScope(origin), "HLS", FileName(origin)), FileName(origin), Kind.Live, origin.AbsoluteUri)],
                []);
        return ParseWithMetadata(text, origin);
    }

    public static async Task<List<Media>> XtreamAsync(string server, string user, string password, CancellationToken ct) =>
        (await XtreamWithMetadataAsync(server, user, password, ct)).Items;

    public static async Task<PlaylistResult> XtreamWithMetadataAsync(string server, string user, string password, CancellationToken ct)
    {
        var endpoint = server.Trim();
        if (!endpoint.Contains("://", StringComparison.Ordinal)) endpoint = "https://" + endpoint;
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var parsed) || !IsWeb(parsed)
            || parsed.UserInfo.Length != 0 || parsed.Query.Length != 0 || parsed.Fragment.Length != 0)
            throw new ArgumentException("Enter an HTTP or HTTPS server address.");
        var baseUri = parsed.AbsoluteUri.TrimEnd('/');
        if (baseUri.EndsWith("/player_api.php", StringComparison.OrdinalIgnoreCase))
            baseUri = baseUri[..^"/player_api.php".Length];
        var credentials = "username=" + Uri.EscapeDataString(user) + "&password=" + Uri.EscapeDataString(password);
        var api = baseUri + "/player_api.php?" + credentials;
        var xmltvUrl = baseUri + "/xmltv.php?" + credentials;
        var streamer = baseUri + "/{0}/" + Uri.EscapeDataString(user) + "/" + Uri.EscapeDataString(password) + "/";
        var tasks = new[]
        {
            LoadGroupAsync(api, streamer, baseUri, "live", Kind.Live, ct),
            LoadGroupAsync(api, streamer, baseUri, "vod", Kind.Movie, ct),
            LoadGroupAsync(api, streamer, baseUri, "series", Kind.Series, ct)
        };
        var results = await Task.WhenAll(tasks);
        if (results.All(result => result is null))
            throw new InvalidOperationException("The provider did not return a catalog. Check the server and sign-in details.");
        var items = results.OfType<List<Media>>().SelectMany(list => list).ToList();
        return new PlaylistResult(items, [xmltvUrl]);
    }

    public static async Task<List<Media>> EpisodesAsync(Media series, CancellationToken ct)
    {
        var uri = new Uri(series.Url);
        if (!IsWeb(uri)) throw new ArgumentException("Invalid series endpoint.");
        using var doc = await ReadJsonAsync(series.Url, ct);
        var episodes = Property(doc.RootElement, "episodes");
        var items = new List<Media>();
        foreach (var season in ObjectValues(episodes))
        {
            if (season.Value.ValueKind != JsonValueKind.Array) continue;
            foreach (var entry in season.Value.EnumerateArray())
            {
                var providerId = Value(entry, "id");
                if (!IsProviderId(providerId)) continue;
                int s = Number(Value(entry, "season"), Number(season.Key, 1));
                int e = Number(Value(entry, "episode_num"), 0);
                var info = Property(entry, "info");
                var stream = EpisodeStream(uri, providerId, Extension(Value(entry, "container_extension"), "mp4"));
                var title = First(Value(entry, "title"), e > 0 ? $"Episode {e}" : series.Title);
                var epRating = TryParseRating(Value(info, "rating"), Value(info, "rating_5based"), title);
                items.Add(new Media(StableId(series.Id, "episode", providerId), title, Kind.Series,
                    stream, series.Group, First(Value(info, "movie_image"), series.Image), Value(info, "plot"), s, e, series.Id,
                    Rating: epRating > 0 ? epRating : series.Rating));
            }
        }
        return items.OrderBy(item => item.Season).ThenBy(item => item.Episode).ToList();
    }

    private static async Task<List<Media>?> LoadGroupAsync(string api, string streamer, string scope, string type, Kind kind, CancellationToken ct)
    {
        var listings = type == "series" ? "get_series" : $"get_{type}_streams";
        var categories = CategoryNamesAsync(api + $"&action=get_{type}_categories", ct);
        try
        {
            using var doc = await ReadJsonAsync(api + "&action=" + listings, ct);
            var groups = await categories;
            if (doc.RootElement.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object)) return null;
            var items = new List<Media>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in EnumerateCollection(doc.RootElement))
            {
                if (entry.ValueKind != JsonValueKind.Object) continue;
                var providerId = Value(entry, kind == Kind.Series ? "series_id" : "stream_id").Trim();
                var title = First(Value(entry, "name"), Value(entry, "title")).Trim();
                if (!IsProviderId(providerId) || title.Length == 0 || !seen.Add(providerId)) continue;
                string stream = kind switch
                {
                    Kind.Series => api + "&action=get_series_info&series_id=" + providerId,
                    Kind.Movie => string.Format(CultureInfo.InvariantCulture, streamer, "movie") + providerId + "." + Extension(Value(entry, "container_extension"), "mp4"),
                    _ => string.Format(CultureInfo.InvariantCulture, streamer, "live") + providerId + ".ts"
                };
                var epgId = kind == Kind.Live ? Value(entry, "epg_channel_id") : "";
                var iconOrCover = First(Value(entry, "stream_icon"), Value(entry, "cover"));
                var backdropUrl = "";
                if (entry.TryGetProperty("backdrop_path", out var bp))
                {
                    if (bp.ValueKind == JsonValueKind.Array && bp.GetArrayLength() > 0 && bp[0].ValueKind == JsonValueKind.String)
                        backdropUrl = bp[0].GetString() ?? "";
                    else if (bp.ValueKind == JsonValueKind.String)
                        backdropUrl = bp.GetString() ?? "";
                }
                double rating = kind == Kind.Live ? 0 : TryParseRating(Value(entry, "rating"), Value(entry, "rating_5based"), title);
                int year = kind == Kind.Live ? 0 : TryParseYear(First(Value(entry, "year"), Value(entry, "releaseDate"), Value(entry, "release_date"), title));
                items.Add(new Media(
                    StableId(scope, type, providerId), title, kind, stream,
                    groups.GetValueOrDefault(Value(entry, "category_id"), ""),
                    iconOrCover,
                    Value(entry, "plot"),
                    Year: year,
                    EpgId: epgId,
                    Backdrop: backdropUrl,
                    Logo: kind == Kind.Live ? iconOrCover : "",
                    Rating: rating));
            }
            return items;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && IsRequestFailure(ex))
        {
            await categories;
            return null;
        }
    }

    private static async Task<Dictionary<string, string>> CategoryNamesAsync(string url, CancellationToken ct)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var doc = await ReadJsonAsync(url, ct);
            if (doc.RootElement.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
                foreach (var item in EnumerateCollection(doc.RootElement))
                    if (item.ValueKind == JsonValueKind.Object)
                        result[Value(item, "category_id")] = Value(item, "category_name");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && IsRequestFailure(ex)) { }
        return result;
    }

    private static async Task<JsonDocument> ReadJsonAsync(string url, CancellationToken ct)
    {
        var uri = new Uri(url);
        if (!IsWeb(uri)) throw new ArgumentException("Playlists must use HTTP, HTTPS, or a local file.");
        try
        {
            using var resp = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            await using var stream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            return await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        }
        catch (HttpRequestException) { throw new IOException("Could not reach the playlist provider."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException("The playlist provider timed out."); }
    }

    private static async Task<string> DownloadAsync(Uri uri, CancellationToken ct)
    {
        if (!IsWeb(uri)) throw new ArgumentException("Playlists must use HTTP, HTTPS, or a local file.");
        try { return await Http.GetStringAsync(uri, ct); }
        catch (HttpRequestException) { throw new IOException("Could not reach the playlist provider."); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException("The playlist provider timed out."); }
    }

    private static bool IsRequestFailure(Exception ex) => ex is IOException or TimeoutException or JsonException;
    private static bool IsWeb(Uri uri) => uri.Scheme is "http" or "https";
    private static JsonElement Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : default;
    private static string Value(JsonElement element, string name) => Property(element, name) switch
    {
        { ValueKind: JsonValueKind.String } value => value.GetString() ?? "",
        { ValueKind: JsonValueKind.Number } value => value.GetRawText(),
        _ => ""
    };

    private static IEnumerable<JsonElement> EnumerateCollection(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray())
                yield return item;
        else if (value.ValueKind == JsonValueKind.Object)
            foreach (var prop in value.EnumerateObject())
                yield return prop.Value;
    }

    private static IEnumerable<KeyValuePair<string, JsonElement>> ObjectValues(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
            foreach (var item in value.EnumerateObject())
                yield return new(item.Name, item.Value);
        if (value.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (var item in value.EnumerateArray())
                yield return new((index++).ToString(CultureInfo.InvariantCulture), item);
        }
    }

    private static string EpisodeStream(Uri api, string id, string extension)
    {
        var query = api.Query.TrimStart('?').Split('&').Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2);
        string user = "", password = "";
        foreach (var pair in query)
        {
            if (pair[0] == "username") user = pair[1];
            if (pair[0] == "password") password = pair[1];
        }
        return new Uri(api, $"series/{user}/{password}/{id}.{extension}").AbsoluteUri;
    }

    private static bool IsProviderId(string value) => value.Length > 0 && value.All(char.IsAsciiDigit);
    private static string Extension(string value, string fallback) =>
        value.Length is > 0 and <= 8 && value.All(char.IsAsciiLetterOrDigit) ? value : fallback;
    private static int Number(string value, int fallback) => int.TryParse(value, out int number) ? number : fallback;
    private static string First(params string[] values) => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
    private static string FileName(Uri uri) => First(Uri.UnescapeDataString(uri.Segments.LastOrDefault()?.TrimEnd('/') ?? ""), uri.Host, "Media");
    private static string SafeScope(Uri uri) => uri.IsFile ? uri.AbsolutePath : uri.Scheme + "://" + uri.Host + ":" + uri.Port;
    private static string StableId(string scope, string type, string item) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{scope}|{type}|{item}")));

    private static Uri? Resolve(string value, Uri? origin)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (origin is not null && Uri.TryCreate(origin, value, out var relative))
            return Allowed(relative, origin);
        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute)) return Allowed(absolute, origin);
        try { return new Uri(Path.GetFullPath(value)); }
        catch (ArgumentException) { return null; }
        catch (NotSupportedException) { return null; }
    }

    private static Uri? Allowed(Uri uri, Uri? origin) =>
        uri.Scheme is "http" or "https" or "rtsp" or "rtmp" or "udp" or "rtp"
        || uri.IsFile && (origin is null || origin.IsFile) ? uri : null;

    private static int MetadataEnd(string text)
    {
        char quote = '\0';
        for (int i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (quote == '\0' && character == ',') return i;
            if (character == quote) quote = '\0';
            else if (quote == '\0' && character is '"' or '\'') quote = character;
        }
        return -1;
    }
}
