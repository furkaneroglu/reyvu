#if DEBUG
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LibVLCSharp.Shared;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class MainWindow
{
    async Task Smoke(string dir)
    {
        Directory.CreateDirectory(dir);
        var logFile = System.IO.Path.Combine(dir, "result.txt");
        File.WriteAllText(logFile, "");
        int failures = 0;

        void Log(string t) => File.AppendAllText(logFile, Playlist.RedactSecrets(t) + "\n");
        void Check(bool ok, string label)
        {
            if (ok) Log("OK: " + label);
            else { failures++; Log("FAIL: " + label); }
        }

        async Task<bool> WaitUntil(Func<bool> predicate, int timeoutMs, int stepMs = 120)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (predicate()) return true;
                await Task.Delay(stepMs);
            }
            return predicate();
        }

        try
        {
            // === 0. Existing v0.2 UI screens & playback + true fullscreen ===
            Check(Icon != null, "window icon assigned");
            foreach (var i in new[] { 0, 1, 2, 3 })
            {
                Go(i);
                await Task.Delay(250);
                UpdateLayout();
                var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                bmp.Render(this);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var stream = File.Create(System.IO.Path.Combine(dir, "screen" + i + ".png"));
                encoder.Save(stream);
            }

            var testM3uPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test.m3u");
            items = await Playlist.LoadAsync(testM3uPath, default);
            demo = false;
            Go(1);
            await Task.Delay(200);
            Check(Rows.Items.Count == 2, $"Test.m3u rows ({Rows.Items.Count})");

            Open(items[0]);
            await WaitUntil(() => player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 5000);
            UpdateLayout();
            Check(player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0,
                $"video playing state={player?.State} time={player?.Time} tracks={player?.VideoTrackCount}");
            player?.TakeSnapshot(0, System.IO.Path.Combine(dir, "frame.png"), 320, 180);

            PauseClick(this, new());
            await Task.Delay(350);
            Check(player?.State == VLCState.Paused, $"pause state={player?.State}");
            PauseClick(this, new());
            await Task.Delay(350);
            Check(player?.State == VLCState.Playing, $"resume state={player?.State}");

            double winVideoW = Video.ActualWidth;
            double winVideoH = Video.ActualHeight;
            var origState = WindowState;
            Log($"windowed state={origState} video={winVideoW:0}x{winVideoH:0}");

            // 1. Enter true fullscreen
            Fullscreen();
            await Task.Delay(350);
            UpdateLayout();
            var (fsWinRect, monRect, workRect) = GetWindowMonitorMetrics();
            Log($"fullscreen win={fsWinRect} mon={monRect} work={workRect} actual={ActualWidth:0}x{ActualHeight:0}");
            Check(IsFullscreenActive, "entered fullscreen");
            Check(WindowStyle == WindowStyle.None && ResizeMode == ResizeMode.NoResize, $"borderless style={WindowStyle} resize={ResizeMode}");
            Check(fsWinRect.Width >= monRect.Width - 1 && fsWinRect.Height >= monRect.Height - 1,
                $"covers full monitor/taskbar win={fsWinRect.Width:0}x{fsWinRect.Height:0} mon={monRect.Width:0}x{monRect.Height:0}");
            Check(IsFullscreenChromeVisible, "chrome initially visible in fullscreen");

            // 2. Wait > 3s inactivity -> chrome & margins collapse, video fills 100% of screen
            await Task.Delay(3400);
            UpdateLayout();
            Check(PlayerTitle.Visibility == Visibility.Collapsed && PlayerControls.Visibility == Visibility.Collapsed,
                $"chrome auto-hidden title={PlayerTitle.Visibility} controls={PlayerControls.Visibility}");
            Check(Playback.Margin == new Thickness(0) && Video.Margin == new Thickness(0),
                $"zero margins playback={Playback.Margin} video={Video.Margin}");
            Check(Math.Abs(Video.ActualWidth - ActualWidth) < 2 && Math.Abs(Video.ActualHeight - ActualHeight) < 2 &&
                  Video.ActualWidth > winVideoW && Video.ActualHeight > winVideoH,
                $"video expanded to full screen video={Video.ActualWidth:0}x{Video.ActualHeight:0} win={ActualWidth:0}x{ActualHeight:0}");
            Check(player?.AspectRatio == null && player?.Scale == 0,
                $"aspect preserved ratio={player?.AspectRatio ?? "default"} scale={player?.Scale}");

            // 3. Testable pointer activity wakes chrome WITHOUT moving OS cursor
            NotifyFullscreenPointerMoved(320, 240);
            await Task.Delay(150);
            UpdateLayout();
            Check(IsFullscreenChromeVisible, "chrome restored on simulated pointer move");

            // 4. Dragging prevents hiding; releasing drag restarts 3s timer
            SetFullscreenDragStateForTest(true);
            await Task.Delay(3300);
            UpdateLayout();
            Check(IsFullscreenChromeVisible, "chrome stays visible while dragging");
            SetFullscreenDragStateForTest(false);
            await Task.Delay(3400);
            UpdateLayout();
            Check(!IsFullscreenChromeVisible, "chrome hides again 3s after drag ends");

            // 5. Channel switch stays in fullscreen and preserves aspect/playback
            SwitchLiveChannel(1);
            await WaitUntil(() => vm.NowPlaying == items[1].Title && player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 5000);
            UpdateLayout();
            Check(IsFullscreenActive, "channel switch kept fullscreen");
            Check(vm.NowPlaying == items[1].Title, $"channel switched to {vm.NowPlaying}");
            Check(player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0,
                $"switched video playing state={player?.State} time={player?.Time} tracks={player?.VideoTrackCount}");

            // 6. Exit fullscreen restores normal window state & controls
            Fullscreen();
            await Task.Delay(350);
            UpdateLayout();
            Check(!IsFullscreenActive, "exited fullscreen");
            Check(WindowStyle == WindowStyle.SingleBorderWindow && ResizeMode == ResizeMode.CanResize && WindowState == origState,
                $"window state restored style={WindowStyle} resize={ResizeMode} state={WindowState}");
            Check(IsFullscreenChromeVisible, "chrome visible after exit");
            Check(Video.ActualWidth < ActualWidth, $"video returned to docked width={Video.ActualWidth:0} win={ActualWidth:0}");

            // 7. Maximized state preservation across fullscreen roundtrip
            WindowState = WindowState.Maximized;
            await Task.Delay(250);
            Fullscreen();
            await Task.Delay(250);
            var (maxFsWin, maxMon, _) = GetWindowMonitorMetrics();
            Check(IsFullscreenActive && maxFsWin.Height >= maxMon.Height - 1, "fullscreen from Maximized covers monitor");
            Fullscreen();
            await Task.Delay(250);
            Check(!IsFullscreenActive && WindowState == WindowState.Maximized && WindowStyle == WindowStyle.SingleBorderWindow,
                $"restored Maximized state={WindowState} style={WindowStyle}");
            WindowState = origState;
            StopVideo();

            // === 8. v0.3 Real XMLTV EPG (.xml.gz + M3U x-tvg-url + tvg-id + Now/Next + non-blocking error) ===
            var nowTr = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3));
            static string XmlTime(DateTimeOffset dto) => dto.ToString("yyyyMMddHHmmss +0300", System.Globalization.CultureInfo.InvariantCulture);
            var xmltvContent = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE tv SYSTEM "xmltv.dtd">
                <tv generator-info-name="ReyvuSmoke">
                  <channel id="reyvu.ch1"><display-name lang="tr">01 · Görüntü ve ses</display-name></channel>
                  <channel id="reyvu.ch2"><display-name lang="tr">02 · Renk testi</display-name></channel>
                  <programme start="{XmlTime(nowTr.AddMinutes(-20))}" stop="{XmlTime(nowTr.AddMinutes(40))}" channel="reyvu.ch1">
                    <title lang="tr">Canlı Stüdyo Yayını</title>
                    <desc lang="tr">Gerçek XMLTV EPG doğrulama programı.</desc>
                    <category lang="tr">Haber</category>
                  </programme>
                  <programme start="{XmlTime(nowTr.AddMinutes(40))}" stop="{XmlTime(nowTr.AddMinutes(100))}" channel="reyvu.ch1">
                    <title lang="tr">Gece Belgeseli</title>
                    <desc lang="tr">Sıradaki program.</desc>
                  </programme>
                  <programme start="{XmlTime(nowTr.AddMinutes(100))}" stop="{XmlTime(nowTr.AddMinutes(160))}" channel="reyvu.ch1">
                    <title lang="tr">Sabah Kuşağı</title>
                  </programme>
                </tv>
                """;
            var gzEpgPath = System.IO.Path.Combine(dir, "guide.xml.gz");
            using (var fs = File.Create(gzEpgPath))
            using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
            {
                var bytes = Encoding.UTF8.GetBytes(xmltvContent);
                gz.Write(bytes, 0, bytes.Length);
            }

            var test1Uri = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts")).AbsoluteUri;
            var test2Uri = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test2.ts")).AbsoluteUri;
            var epgM3uPath = System.IO.Path.Combine(dir, "epg_test.m3u");
            File.WriteAllText(epgM3uPath,
                $"#EXTM3U x-tvg-url=\"guide.xml.gz\"\n" +
                $"#EXTINF:-1 tvg-id=\"reyvu.ch1\" group-title=\"Reyvu\",01 · Görüntü ve ses\n{test1Uri}\n" +
                $"#EXTINF:-1 tvg-id=\"reyvu.ch2\" group-title=\"Reyvu\",02 · Renk testi\n{test2Uri}\n");

            var parsedEpgM3u = await Playlist.LoadWithMetadataAsync(epgM3uPath, default);
            Check(parsedEpgM3u.EpgUrls.Count == 1 && parsedEpgM3u.EpgUrls[0].EndsWith("guide.xml.gz", StringComparison.OrdinalIgnoreCase),
                $"M3U x-tvg-url discovered ({parsedEpgM3u.EpgUrls.FirstOrDefault()})");
            Check(parsedEpgM3u.Items[0].EpgId == "reyvu.ch1", $"M3U tvg-id parsed ({parsedEpgM3u.Items[0].EpgId})");

            items = parsedEpgM3u.Items;
            activeEpgSources = parsedEpgM3u.EpgUrls;
            activeSourceOrigin = new Uri(epgM3uPath);
            Go(1);
            await LoadEpgAsync(activeEpgSources, activeSourceOrigin);
            UpdateLayout();
            var nn = epgGuide.GetNowNext(items[0], DateTimeOffset.UtcNow);
            Check(epgGuide.HasData && nn.Now?.Title == "Canlı Stüdyo Yayını" && nn.Next?.Title == "Gece Belgeseli",
                $"XMLTV .gz loaded now={nn.Now?.Title} next={nn.Next?.Title}");
            var firstRowSub = (Rows.Items.Count > 0 && Rows.Items[0] is ChannelRow cr) ? cr.Subtitle : "";
            Check(firstRowSub.Contains("Canlı Stüdyo Yayını", StringComparison.Ordinal),
                $"channel row subtitle updated from EPG ({firstRowSub})");

            Open(items[0]);
            await WaitUntil(() => player?.State == VLCState.Playing, 4000);
            UpdateNowPlayingSubtitle();
            Check(vm.NowPlayingSub.Contains("Canlı Stüdyo Yayını", StringComparison.Ordinal) &&
                  vm.NowPlayingSub.Contains("Gece Belgeseli", StringComparison.Ordinal),
                $"player subtitle shows Now/Next ({vm.NowPlayingSub})");

            // Broken EPG source must NOT disrupt active playback
            await LoadEpgAsync(["http://127.0.0.1:1/nonexistent-epg.xml"], null);
            Check(player?.State == VLCState.Playing && !string.IsNullOrWhiteSpace(epgErrorText),
                $"EPG error did not interrupt playback state={player?.State} err={epgErrorText}");
            StopVideo();
            ResetEpg();

            // === 9. v0.3 FFmpeg multi-audio + multi-subtitle selection + fullscreen menu-open guard + track refresh ===
            var multiPath = System.IO.Path.Combine(dir, "multitrack.mkv");
            if (File.Exists(multiPath))
            {
                var multiMedia = new Media("multi-1", "Çok Sesli Altyazılı Test", Kind.Movie, new Uri(multiPath).AbsoluteUri, "Test");
                Start(multiMedia);
                await WaitUntil(() => player?.State == VLCState.Playing && AudioTracksForTest.Count >= 2 && SubtitleTracksForTest.Count >= 3, 6000);
                RefreshTracks(force: true);
                Log($"multitrack audio=[{string.Join(", ", AudioTracksForTest.Select(t => $"{t.Id}:{t.Label}"))}] sub=[{string.Join(", ", SubtitleTracksForTest.Select(t => $"{t.Id}:{t.Label}"))}]");

                Check(AudioTracksForTest.Count >= 2, $"multi audio tracks found ({AudioTracksForTest.Count})");
                Check(SubtitleTracksForTest.Count >= 3 && SubtitleTracksForTest[0].IsDisabled && SubtitleTracksForTest[0].Label == "Kapalı",
                    $"multi subtitle tracks + Kapalı found ({SubtitleTracksForTest.Count})");

                if (AudioTracksForTest.Count >= 2)
                {
                    var initialAudio = ActiveAudioTrackIdForTest;
                    var altAudio = AudioTracksForTest.First(t => t.Id != initialAudio);
                    SelectAudioTrack(altAudio.Id);
                    await WaitUntil(() => ActiveAudioTrackIdForTest == altAudio.Id, 2000);
                    Check(ActiveAudioTrackIdForTest == altAudio.Id, $"audio track switched {initialAudio} -> {ActiveAudioTrackIdForTest} ({altAudio.Label})");
                }

                if (SubtitleTracksForTest.Count >= 3)
                {
                    var sub1 = SubtitleTracksForTest[1];
                    var sub2 = SubtitleTracksForTest[2];
                    SelectSubtitleTrack(sub1.Id);
                    await WaitUntil(() => ActiveSubtitleTrackIdForTest == sub1.Id, 2000);
                    Check(ActiveSubtitleTrackIdForTest == sub1.Id, $"subtitle track 1 selected ({sub1.Id}:{sub1.Label})");

                    SelectSubtitleTrack(sub2.Id);
                    await WaitUntil(() => ActiveSubtitleTrackIdForTest == sub2.Id, 2000);
                    Check(ActiveSubtitleTrackIdForTest == sub2.Id, $"subtitle track 2 selected ({sub2.Id}:{sub2.Label})");

                    SelectSubtitleTrack(-1);
                    await WaitUntil(() => ActiveSubtitleTrackIdForTest == -1, 2000);
                    Check(ActiveSubtitleTrackIdForTest == -1, "subtitle disabled (Kapalı / -1)");
                }

                // Fullscreen with track popup open must NOT auto-hide controls
                Fullscreen();
                await Task.Delay(300);
                AudioPopup.IsOpen = true;
                SyncFullscreenMenuState();
                await Task.Delay(3400);
                UpdateLayout();
                Check(IsTrackMenuOpen && IsFullscreenChromeVisible, "fullscreen controls stay visible while track menu is open");

                AudioPopup.IsOpen = false;
                SyncFullscreenMenuState();
                await Task.Delay(3400);
                UpdateLayout();
                Check(!IsTrackMenuOpen && !IsFullscreenChromeVisible, "fullscreen controls hide 3s after track menu closes");

                Fullscreen();
                await Task.Delay(250);

                // Switch to Test1.ts (no subtitle tracks) -> verify track list refreshes
                Start(items[0]);
                await WaitUntil(() => player?.State == VLCState.Playing, 4000);
                await Task.Delay(500);
                RefreshTracks(force: true);
                Check(SubtitleTracksForTest.Count == 1 && SubtitleTracksForTest[0].IsDisabled,
                    $"tracks refreshed on channel change (subs={SubtitleTracksForTest.Count}, audio={AudioTracksForTest.Count})");
                StopVideo();
            }
            else
            {
                Check(false, $"multitrack.mkv missing at {multiPath}");
            }

            // === 10. v0.3 Localhost live stream drop, auto-reconnect, pause guard, cancellation & VOD end guard ===
            var tsPayload = File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts"));
            using var serverCts = new CancellationTokenSource();
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int streamPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            int serverOnline = 1;
            int streamRequestCount = 0;
            TcpClient? activeStreamClient = null;
            object clientLock = new();

            void KickActiveClient()
            {
                lock (clientLock)
                {
                    try { activeStreamClient?.Close(); } catch { }
                    activeStreamClient = null;
                }
            }

            var serverTask = Task.Run(async () =>
            {
                while (!serverCts.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await listener.AcceptTcpClientAsync(serverCts.Token); }
                    catch { break; }

                    _ = Task.Run(async () =>
                    {
                        using (client)
                        {
                            try
                            {
                                using var net = client.GetStream();
                                var buf = new byte[1024];
                                int headerBytes = await net.ReadAsync(buf, serverCts.Token);
                                if (headerBytes <= 0) return;

                                Interlocked.Increment(ref streamRequestCount);
                                if (Volatile.Read(ref serverOnline) == 0)
                                {
                                    var err = Encoding.ASCII.GetBytes("HTTP/1.1 503 Service Unavailable\r\nConnection: close\r\nContent-Length: 0\r\n\r\n");
                                    await net.WriteAsync(err, serverCts.Token);
                                    return;
                                }

                                lock (clientLock) { activeStreamClient = client; }
                                var okHdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: video/mp2t\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
                                await net.WriteAsync(okHdr, serverCts.Token);

                                int offset = 0;
                                const int chunk = 32768;
                                while (Volatile.Read(ref serverOnline) == 1 && !serverCts.IsCancellationRequested)
                                {
                                    int take = Math.Min(chunk, tsPayload.Length - offset);
                                    await net.WriteAsync(tsPayload.AsMemory(offset, take), serverCts.Token);
                                    offset += take;
                                    if (offset >= tsPayload.Length) offset = 0;
                                    await Task.Delay(40, serverCts.Token);
                                }
                            }
                            catch { }
                        }
                    });
                }
            });

            try
            {
                SetReconnectPolicyForTest(new LiveReconnectController(
                    maxAttempts: 5,
                    baseDelay: TimeSpan.FromSeconds(1),
                    maxDelay: TimeSpan.FromSeconds(4),
                    freezeTimeout: TimeSpan.FromSeconds(8),
                    stableResetDuration: TimeSpan.FromSeconds(2)));

                var localLive = new Media("localhost-live-1", "Localhost Canlı Akış", Kind.Live, $"http://127.0.0.1:{streamPort}/live.ts", "Test");
                Start(localLive);
                bool initiallyPlaying = await WaitUntil(() => player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 7000);
                Check(initiallyPlaying, $"localhost live stream started state={player?.State} reqs={Volatile.Read(ref streamRequestCount)}");

                // Pause guard on live stream: must NOT trigger reconnect
                PauseClick(this, new());
                await Task.Delay(1500);
                Check(player?.State == VLCState.Paused && ReconnectPhaseForTest == ReconnectPhase.Idle,
                    $"live pause did not trigger reconnect state={player?.State} phase={ReconnectPhaseForTest}");
                PauseClick(this, new());
                await WaitUntil(() => player?.State == VLCState.Playing, 3000);

                // Drop localhost stream and verify automatic recovery when server returns
                Volatile.Write(ref serverOnline, 0);
                KickActiveClient();
                bool enteredReconnect = await WaitUntil(() =>
                    ReconnectPhaseForTest is ReconnectPhase.WaitingRetry or ReconnectPhase.Reconnecting, 12000);
                Check(enteredReconnect, $"live drop triggered reconnect phase={ReconnectPhaseForTest} attempt={ReconnectAttemptForTest} status={vm.Status}");
                Check(RetryBtn.Visibility == Visibility.Visible, $"manual retry button visible ({RetryBtn.Visibility})");

                await Task.Delay(600);
                Volatile.Write(ref serverOnline, 1);
                bool recovered = await WaitUntil(() =>
                    player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0 && ReconnectPhaseForTest == ReconnectPhase.Idle, 14000);
                Check(recovered && Volatile.Read(ref streamRequestCount) >= 2,
                    $"localhost live stream auto-recovered state={player?.State} tracks={player?.VideoTrackCount} reqs={Volatile.Read(ref streamRequestCount)}");

                // Cancellation check: drop stream -> while waiting retry, switch channel -> bring server back -> ensure zero stale requests
                Volatile.Write(ref serverOnline, 0);
                KickActiveClient();
                bool waitingAgain = await WaitUntil(() => ReconnectPhaseForTest == ReconnectPhase.WaitingRetry, 12000);
                Check(waitingAgain, $"second drop entered WaitingRetry phase={ReconnectPhaseForTest}");

                int reqsBeforeSwitch = Volatile.Read(ref streamRequestCount);
                Start(items[1]);
                await WaitUntil(() => player?.State == VLCState.Playing && current?.Id == items[1].Id, 5000);
                Volatile.Write(ref serverOnline, 1);
                await Task.Delay(2500);
                Check(ReconnectPhaseForTest == ReconnectPhase.Idle && current?.Id == items[1].Id && Volatile.Read(ref streamRequestCount) == reqsBeforeSwitch,
                    $"reconnect cleanly cancelled on channel switch (reqs before={reqsBeforeSwitch}, after={Volatile.Read(ref streamRequestCount)})");
                StopVideo();

                // Manual retry check: start while offline -> WaitingRetry -> server back online -> manual RetryClick recovers immediately
                Volatile.Write(ref serverOnline, 0);
                Start(localLive);
                bool waitingForManual = await WaitUntil(() => ReconnectPhaseForTest == ReconnectPhase.WaitingRetry, 10000);
                Check(waitingForManual, $"offline start entered WaitingRetry for manual retry phase={ReconnectPhaseForTest}");
                Volatile.Write(ref serverOnline, 1);
                RetryClick(this, new());
                bool manualRecovered = await WaitUntil(() => player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 8000);
                Check(manualRecovered, $"manual retry recovered playback state={player?.State} tracks={player?.VideoTrackCount}");
                StopVideo();
            }
            finally
            {
                serverCts.Cancel();
                KickActiveClient();
                listener.Stop();
                try { await serverTask; } catch { }
            }

            // VOD end guard: short VOD finishes naturally and MUST NOT trigger reconnect
            var vodPath = System.IO.Path.Combine(dir, "short_vod.mp4");
            if (File.Exists(vodPath))
            {
                var vodMedia = new Media("short-vod-1", "Kısa VOD Test", Kind.Movie, new Uri(vodPath).AbsoluteUri, "Test");
                Start(vodMedia);
                bool vodEnded = await WaitUntil(() => ended || player?.State == VLCState.Ended, 10000);
                await Task.Delay(1800);
                Check(vodEnded && ReconnectPhaseForTest == ReconnectPhase.Idle && ReconnectAttemptForTest == 0 && vm.Status == "Yayın sona erdi.",
                    $"VOD end did not trigger reconnect ended={vodEnded} phase={ReconnectPhaseForTest} attempt={ReconnectAttemptForTest} status={vm.Status}");
                StopVideo();
            }
            else
            {
                Check(false, $"short_vod.mp4 missing at {vodPath}");
            }

            // === 11. v0.4 Real Half-Open TCP Freeze -> Backoff -> Exhausted -> Manual Retry ===
            using var freezeCts = new CancellationTokenSource();
            using var freezeListener = new TcpListener(IPAddress.Loopback, 0);
            freezeListener.Start();
            int freezePort = ((IPEndPoint)freezeListener.LocalEndpoint).Port;
            int freezeStall = 1; // 1 = send initial frames then hold open sending 0 bytes
            int freezeReqCount = 0;
            var activeFreezeClients = new List<TcpClient>();
            object freezeLock = new();

            var freezeServerTask = Task.Run(async () =>
            {
                while (!freezeCts.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await freezeListener.AcceptTcpClientAsync(freezeCts.Token); }
                    catch { break; }

                    lock (freezeLock) { activeFreezeClients.Add(client); }
                    _ = Task.Run(async () =>
                    {
                        using (client)
                        {
                            try
                            {
                                using var net = client.GetStream();
                                var buf = new byte[1024];
                                int hn = await net.ReadAsync(buf, freezeCts.Token);
                                if (hn <= 0) return;

                                int reqNo = Interlocked.Increment(ref freezeReqCount);
                                var okHdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: video/mp2t\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
                                await net.WriteAsync(okHdr, freezeCts.Token);

                                if (Volatile.Read(ref freezeStall) == 1)
                                {
                                    // On first request send a small initial burst (~256 KB) so LibVLC reaches Playing quickly then drains buffer while socket stays OPEN.
                                    if (reqNo == 1)
                                    {
                                        int burstLimit = Math.Min(256 * 1024, tsPayload.Length);
                                        int sent = 0;
                                        while (sent < burstLimit && !freezeCts.IsCancellationRequested)
                                        {
                                            int take = Math.Min(32768, burstLimit - sent);
                                            await net.WriteAsync(tsPayload.AsMemory(sent, take), freezeCts.Token);
                                            sent += take;
                                            await Task.Delay(20, freezeCts.Token);
                                        }
                                    }
                                    // Half-open stall: keep TCP open, send zero bytes forever until cancelled/closed
                                    await Task.Delay(Timeout.Infinite, freezeCts.Token);
                                }
                                else
                                {
                                    int off = 0;
                                    while (Volatile.Read(ref freezeStall) == 0 && !freezeCts.IsCancellationRequested)
                                    {
                                        int take = Math.Min(32768, tsPayload.Length - off);
                                        await net.WriteAsync(tsPayload.AsMemory(off, take), freezeCts.Token);
                                        off = (off + take) % tsPayload.Length;
                                        await Task.Delay(40, freezeCts.Token);
                                    }
                                }
                            }
                            catch { }
                        }
                    });
                }
            });

            try
            {
                SetReconnectPolicyForTest(new LiveReconnectController(
                    maxAttempts: 3,
                    baseDelay: TimeSpan.FromMilliseconds(400),
                    maxDelay: TimeSpan.FromSeconds(1),
                    freezeTimeout: TimeSpan.FromSeconds(3),
                    stableResetDuration: TimeSpan.FromSeconds(2)));

                var freezeMedia = new Media("freeze-live-1", "Yarı-Açık TCP Donma Testi", Kind.Live, $"http://127.0.0.1:{freezePort}/stall.ts", "Test");
                Start(freezeMedia);
                bool freezeStarted = await WaitUntil(() => player?.State == VLCState.Playing, 6000);
                Check(freezeStarted, $"half-open TCP stream initially playing state={player?.State}");

                // Wait for FreezeTimeout -> 3 retries -> Exhausted
                bool hitExhausted = await WaitUntil(() => ReconnectPhaseForTest == ReconnectPhase.Exhausted, 30000, 200);
                Check(hitExhausted && ReconnectAttemptForTest == 3 && RetryBtn.Visibility == Visibility.Visible,
                    $"half-open TCP freeze exhausted phase={ReconnectPhaseForTest} attempt={ReconnectAttemptForTest} reqs={Volatile.Read(ref freezeReqCount)} status={vm.Status}");

                // Server recovers -> manual RetryClick restores live playback
                Volatile.Write(ref freezeStall, 0);
                RetryClick(this, new());
                bool freezeRecovered = await WaitUntil(() => player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 8000);
                Check(freezeRecovered, $"manual retry recovered after Exhausted state={player?.State} tracks={player?.VideoTrackCount}");
                StopVideo();
            }
            finally
            {
                freezeCts.Cancel();
                lock (freezeLock)
                {
                    foreach (var c in activeFreezeClients) { try { c.Close(); } catch { } }
                    activeFreezeClients.Clear();
                }
                freezeListener.Stop();
                try { await freezeServerTask; } catch { }
            }

            // === 12. v0.4 50 Consecutive Channel Switches (Memory, Handle & First-Frame Latency) ===
            var tsPayload2 = File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test2.ts"));
            using var zapCts = new CancellationTokenSource();
            using var zapListener = new TcpListener(IPAddress.Loopback, 0);
            zapListener.Start();
            int zapPort = ((IPEndPoint)zapListener.LocalEndpoint).Port;

            var zapServerTask = Task.Run(async () =>
            {
                while (!zapCts.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await zapListener.AcceptTcpClientAsync(zapCts.Token); }
                    catch { break; }

                    _ = Task.Run(async () =>
                    {
                        using (client)
                        {
                            try
                            {
                                using var net = client.GetStream();
                                var buf = new byte[1024];
                                int hn = await net.ReadAsync(buf, zapCts.Token);
                                if (hn <= 0) return;
                                var reqStr = Encoding.ASCII.GetString(buf, 0, hn);
                                var src = reqStr.Contains("/ch2.ts") ? tsPayload2 : tsPayload;
                                var okHdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: video/mp2t\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n");
                                await net.WriteAsync(okHdr, zapCts.Token);
                                int off = 0;
                                while (!zapCts.IsCancellationRequested)
                                {
                                    int take = Math.Min(32768, src.Length - off);
                                    await net.WriteAsync(src.AsMemory(off, take), zapCts.Token);
                                    off = (off + take) % src.Length;
                                    await Task.Delay(30, zapCts.Token);
                                }
                            }
                            catch { }
                        }
                    });
                }
            });

            try
            {
                var zap1 = new Media("zap-1", "Zap Kanal 1", Kind.Live, $"http://127.0.0.1:{zapPort}/ch1.ts", "Test");
                var zap2 = new Media("zap-2", "Zap Kanal 2", Kind.Live, $"http://127.0.0.1:{zapPort}/ch2.ts", "Test");

                // Warm up once before measuring baseline handles/working set
                Start(zap1);
                await WaitUntil(() => player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 5000);
                await Task.Delay(250);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                var proc = System.Diagnostics.Process.GetCurrentProcess();
                proc.Refresh();
                long memBeforeMb = proc.WorkingSet64 / (1024 * 1024);
                int handlesBefore = proc.HandleCount;

                var latencies = new List<long>(50);
                int playedOk = 0;
                for (int i = 0; i < 50; i++)
                {
                    var target = (i % 2 == 0) ? zap2 : zap1;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    Start(target);
                    bool ok = await WaitUntil(() => player?.State == VLCState.Playing && (player?.VideoTrackCount ?? 0) > 0, 5000, 30);
                    sw.Stop();
                    if (ok) { playedOk++; latencies.Add(sw.ElapsedMilliseconds); }
                }

                StopVideo();
                await Task.Delay(300);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                proc.Refresh();
                long memAfterMb = proc.WorkingSet64 / (1024 * 1024);
                int handlesAfter = proc.HandleCount;
                latencies.Sort();
                long medMs = latencies.Count > 0 ? latencies[latencies.Count / 2] : -1;
                long maxMs = latencies.Count > 0 ? latencies[^1] : -1;
                Log($"50-switch stats: ok={playedOk}/50 median={medMs}ms max={maxMs}ms mem={memBeforeMb}MB->{memAfterMb}MB handles={handlesBefore}->{handlesAfter}");
                Check(playedOk >= 49, $"50 consecutive channel switches played ({playedOk}/50, median={medMs}ms, max={maxMs}ms)");
                Check(handlesAfter - handlesBefore < 250, $"handle count stable across 50 switches ({handlesBefore}->{handlesAfter})");
                Check(memAfterMb - memBeforeMb < 150, $"memory stable across 50 switches ({memBeforeMb}MB->{memAfterMb}MB)");
            }
            finally
            {
                zapCts.Cancel();
                zapListener.Stop();
                try { await zapServerTask; } catch { }
            }

            // === 13. v0.4 10,000-Channel UI Virtualization & Search Stress ===
            var stressItems = new List<Media>(10_000);
            string[] stressGroups = ["Haber", "Spor", "Belgesel", "Sinema", "Müzik", "Ulusal"];
            for (int i = 1; i <= 10_000; i++)
            {
                var g = stressGroups[i % stressGroups.Length];
                var title = i == 7777 ? "İstanbul Özel Spor 7777" : $"Kanal {i} {g}";
                stressItems.Add(new Media($"st-{i}", title, Kind.Live, $"http://127.0.0.1:9999/{i}.ts", g, EpgId: $"epg.{i}"));
            }
            var swUi = System.Diagnostics.Stopwatch.StartNew();
            items = stressItems;
            RebuildSearchIndex();
            demo = false;
            Go(1);
            UpdateLayout();
            var load10kMs = swUi.ElapsedMilliseconds;
            Check(Rows.Items.Count == 10_000 && load10kMs < 3000, $"10k channels loaded in virtualized UI ({Rows.Items.Count} rows, {load10kMs}ms)");

            swUi.Restart();
            reset = true;
            ChannelSearch.Text = "istanbul ozel";
            reset = false;
            ApplyGroup();
            UpdateLayout();
            var filter10kMs = swUi.ElapsedMilliseconds;
            Check(Rows.Items.Count == 1 && filter10kMs < 1000, $"10k Turkish search filtered cleanly ({Rows.Items.Count} row, {filter10kMs}ms)");

            // === 14. v0.5 Live 5-Language UI Switching ===
            ApplyLanguage("en", persist: false);
            UpdateLayout();
            Check(vm.Heading == "Live TV" && ShortcutsLabel.Text.Trim() == "Shortcuts" && AudioTrackBtn.Content?.ToString() == "Audio" && SubtitleTrackBtn.Content?.ToString() == "Subtitles",
                $"switched UI to English (heading={vm.Heading}, shortcuts={ShortcutsLabel.Text.Trim()})");

            ApplyLanguage("de", persist: false);
            UpdateLayout();
            Check(vm.Heading == "Live-TV" && ShortcutsLabel.Text.Trim() == "Tastenkürzel",
                $"switched UI to German (heading={vm.Heading}, shortcuts={ShortcutsLabel.Text.Trim()})");

            ApplyLanguage("es", persist: false);
            UpdateLayout();
            Check(vm.Heading == "TV en vivo" && ShortcutsLabel.Text.Trim() == "Atajos",
                $"switched UI to Spanish (heading={vm.Heading}, shortcuts={ShortcutsLabel.Text.Trim()})");

            ApplyLanguage("fr", persist: false);
            UpdateLayout();
            Check(vm.Heading == "TV en direct" && ShortcutsLabel.Text.Trim() == "Raccourcis",
                $"switched UI to French (heading={vm.Heading}, shortcuts={ShortcutsLabel.Text.Trim()})");

            ApplyLanguage("tr", persist: false);
            UpdateLayout();
            Check(vm.Heading == "Canlı TV" && ShortcutsLabel.Text.Trim() == "Kısayollar",
                $"restored UI to Turkish (heading={vm.Heading}, shortcuts={ShortcutsLabel.Text.Trim()})");

            Log(failures == 0 ? "PASS" : $"FAILURES={failures}");
        }
        catch (Exception ex)
        {
            Log("EXCEPTION: " + ex);
            Log("FAILURES=" + (failures + 1));
        }
        Close();
    }
}
#endif
