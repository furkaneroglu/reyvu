using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Reyvu.Core;

namespace Reyvu.UI;

/// <summary>
/// Centralized asynchronous image/artwork loader with byte-budgeted LRU memory cache,
/// in-flight request deduplication, HTTP concurrency cap, User-Agent, and negative cache.
/// </summary>
public static class ArtworkLoader
{
    static readonly HttpClient Http = CreateClient();
    static readonly SemaphoreSlim Slots = new(8, 8);
    static readonly object CacheLock = new();

    const int MaxCachedItems = 768;
    const long MaxCachedBytes = 160L * 1024 * 1024;
    const int MaxImageBytes = 4 * 1024 * 1024;
    static readonly TimeSpan NegativeCacheTtl = TimeSpan.FromMinutes(5);

    readonly record struct CacheEntry(string Key, ImageSource Image, long Bytes);

    static readonly Dictionary<string, LinkedListNode<CacheEntry>> Cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly LinkedList<CacheEntry> Lru = new();
    static long cachedBytesTotal;

    static readonly ConcurrentDictionary<string, DateTime> FailedUrls = new(StringComparer.OrdinalIgnoreCase);
    static readonly ConcurrentDictionary<string, Task<ImageSource?>> InFlight = new(StringComparer.OrdinalIgnoreCase);

    static HttpClient CreateClient()
    {
        var c = new HttpClient(new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromSeconds(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
        c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Reyvu/0.8");
        return c;
    }

    static string CacheKey(string url, int decodeWidth) => $"{decodeWidth}|{url}";

    static long EstimateBytes(ImageSource img) =>
        img is BitmapSource bs ? Math.Max(4096L, (long)bs.PixelWidth * bs.PixelHeight * 4L) : 65536L;

    public static bool TryGetCached(string? url, int decodeWidth, out ImageSource? img)
    {
        img = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        var key = CacheKey(url, decodeWidth);
        lock (CacheLock)
        {
            if (Cache.TryGetValue(key, out var node))
            {
                Lru.Remove(node);
                Lru.AddFirst(node);
                img = node.Value.Image;
                return true;
            }
        }
        return false;
    }

    static void Store(string key, ImageSource img)
    {
        long bytes = EstimateBytes(img);
        lock (CacheLock)
        {
            if (Cache.TryGetValue(key, out var existing))
            {
                cachedBytesTotal -= existing.Value.Bytes;
                Lru.Remove(existing);
                existing.Value = new CacheEntry(key, img, bytes);
                Lru.AddFirst(existing);
                cachedBytesTotal += bytes;
            }
            else
            {
                var node = Lru.AddFirst(new CacheEntry(key, img, bytes));
                Cache[key] = node;
                cachedBytesTotal += bytes;
            }

            while ((Cache.Count > MaxCachedItems || cachedBytesTotal > MaxCachedBytes) && Lru.Last is { } oldest)
            {
                cachedBytesTotal -= oldest.Value.Bytes;
                Cache.Remove(oldest.Value.Key);
                Lru.RemoveLast();
            }
        }
    }

    static bool IsTemporarilyFailed(string key)
    {
        if (!FailedUrls.TryGetValue(key, out var failAt)) return false;
        if (DateTime.UtcNow - failAt < NegativeCacheTtl) return true;
        FailedUrls.TryRemove(key, out _);
        return false;
    }

    public static Task<ImageSource?> LoadAsync(string? url, int decodeWidth, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url)) return Task.FromResult<ImageSource?>(null);
        if (TryGetCached(url, decodeWidth, out var cached)) return Task.FromResult(cached);

        var key = CacheKey(url, decodeWidth);
        if (IsTemporarilyFailed(key)) return Task.FromResult<ImageSource?>(null);

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return Task.FromResult<ImageSource?>(null);
        if (uri.Scheme is not ("http" or "https" or "file")) return Task.FromResult<ImageSource?>(null);

        // Deduplicate concurrent downloads for the exact same URL + decode width
        var task = InFlight.GetOrAdd(key, _ => DownloadAndDecodeAsync(key, uri, decodeWidth));
        return ct.CanBeCanceled ? task.WaitAsync(ct) : task;
    }

    static async Task<ImageSource?> DownloadAndDecodeAsync(string key, Uri uri, int decodeWidth)
    {
        bool acquired = false;
        try
        {
            await Slots.WaitAsync().ConfigureAwait(false);
            acquired = true;

            BitmapImage? bmp;
            if (uri.IsFile)
            {
                if (!File.Exists(uri.LocalPath))
                {
                    FailedUrls[key] = DateTime.UtcNow;
                    return null;
                }
                int targetDecodeW = 0;
                using (var probe = File.OpenRead(uri.LocalPath))
                {
                    var decoder = BitmapDecoder.Create(probe, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    if (decoder.Frames.Count > 0)
                        targetDecodeW = ArtworkFraming.ComputeDecodeWidth(decoder.Frames[0].PixelWidth, decoder.Frames[0].PixelHeight, decodeWidth);
                }
                bmp = new BitmapImage();
                bmp.BeginInit();
                if (targetDecodeW > 0) bmp.DecodePixelWidth = targetDecodeW;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = uri;
                bmp.EndInit();
                bmp.Freeze();
            }
            else
            {
                using var resp = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                {
                    FailedUrls[key] = DateTime.UtcNow;
                    return null;
                }
                if (resp.Content.Headers.ContentLength is long len && len > MaxImageBytes)
                {
                    FailedUrls[key] = DateTime.UtcNow;
                    return null;
                }

                await using var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var ms = new MemoryStream();
                var buffer = new byte[16384];
                int total = 0;
                int read;
                while ((read = await netStream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
                {
                    total += read;
                    if (total > MaxImageBytes)
                    {
                        FailedUrls[key] = DateTime.UtcNow;
                        return null;
                    }
                    ms.Write(buffer, 0, read);
                }
                if (total == 0)
                {
                    FailedUrls[key] = DateTime.UtcNow;
                    return null;
                }
                int targetDecodeW = 0;
                ms.Position = 0;
                try
                {
                    var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    if (decoder.Frames.Count > 0)
                        targetDecodeW = ArtworkFraming.ComputeDecodeWidth(decoder.Frames[0].PixelWidth, decoder.Frames[0].PixelHeight, decodeWidth);
                }
                catch { targetDecodeW = 0; }

                ms.Position = 0;
                bmp = new BitmapImage();
                bmp.BeginInit();
                if (targetDecodeW > 0) bmp.DecodePixelWidth = targetDecodeW;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
            }

            Store(key, bmp);
            return bmp;
        }
        catch
        {
            FailedUrls[key] = DateTime.UtcNow;
            return null;
        }
        finally
        {
            if (acquired) Slots.Release();
            InFlight.TryRemove(key, out _);
        }
    }

    public static void AttachImage(Image target, string? url, int decodeWidth, Action<ImageSource>? onSuccess = null, Action? onFallback = null)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            target.Tag = null;
            target.Source = null;
            onFallback?.Invoke();
            return;
        }

        if (TryGetCached(url, decodeWidth, out var cached) && cached != null)
        {
            target.Tag = url;
            target.Source = cached;
            onSuccess?.Invoke(cached);
            return;
        }

        var token = url;
        target.Tag = token;
        var disp = target.Dispatcher;
        _ = Task.Run(async () =>
        {
            var img = await LoadAsync(url, decodeWidth).ConfigureAwait(false);
            if (disp == null) return;
            _ = disp.BeginInvoke(() =>
            {
                if (!ReferenceEquals(target.Tag, token)) return;
                if (img != null)
                {
                    target.Source = img;
                    onSuccess?.Invoke(img);
                }
                else
                {
                    target.Source = null;
                    onFallback?.Invoke();
                }
            });
        });
    }
}
