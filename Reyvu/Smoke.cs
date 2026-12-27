#if DEBUG
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class MainWindow
{
    async Task Smoke(string dir)
    {
        Directory.CreateDirectory(dir);
        if (Environment.GetEnvironmentVariable("REYVU_SOAK") == "1")
        {
            await PlaybackSoak(dir);
            return;
        }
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
            // Anchor test window on primary monitor for deterministic multi-monitor Hz / HDR assertions
            WindowState = WindowState.Normal;
            Left = Math.Max(0, SystemParameters.WorkArea.Left + 80);
            Top = Math.Max(0, SystemParameters.WorkArea.Top + 60);
            Width = 1360;
            Height = 900;

            // === 0. Existing v0.2 UI screens & playback + true fullscreen ===
            Check(Icon != null, "window icon assigned");
            Check(TitleBar.Visibility == Visibility.Visible, "v0.8 custom TitleBar visible");
            await Task.Delay(120);
            Check(!Reyvu.UI.WindowBackdrop.HasNativeSysMenu(this), "WS_SYSMENU stripped at startup");

            // Enable native WPF 3D stage briefly for v0.8 visual screenshots
            bool prev3d = Reyvu.UI.HeroStage3D.Effects3DEnabled;
            Reyvu.UI.HeroStage3D.Effects3DEnabled = true;
            Reyvu.UI.Motion.ReducedMotion = false;
            foreach (var i in new[] { 0, 1, 2, 3 })
            {
                Go(i);
                await Task.Delay(320);
                UpdateLayout();
                var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                bmp.Render(this);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var stream = File.Create(System.IO.Path.Combine(dir, "screen" + i + ".png"));
                encoder.Save(stream);
            }

            // Test in-place hero slide swap without full-page Redraw
            Go(0);
            await Task.Delay(250);
            var heroBefore = ContentStack.Children[0];
            int idxBefore = ActiveHeroIndexForTest;
            StepActiveHeroForTest();
            await Task.Delay(180);
            Check(IsHeroUsingInPlaceSwap && ReferenceEquals(heroBefore, ContentStack.Children[0]) && ActiveHeroIndexForTest != idxBefore,
                $"v0.8 hero swaps in-place without full Redraw ({idxBefore}->{ActiveHeroIndexForTest})");

            // Capture compact rail screenshot
            Go(0);
            ToggleRail(true, persist: false);
            await Task.Delay(180);
            UpdateLayout();
            Check(Math.Abs(RailCol.Width.Value - 72) < 1, $"v0.7 compact rail width={RailCol.Width.Value:0}");
            {
                var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                bmp.Render(this);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var stream = File.Create(System.IO.Path.Combine(dir, "screen_compact.png"));
                encoder.Save(stream);
            }
            ToggleRail(false, persist: false);
            UpdateLayout();
            Check(Math.Abs(RailCol.Width.Value - 216) < 1, $"v0.7 expanded rail width={RailCol.Width.Value:0}");

            ApplyBackdropStyle(Reyvu.UI.BackdropStyle.Mica, persist: false);
            ApplyBackdropStyle(Reyvu.UI.BackdropStyle.Acrylic, persist: false);
            await Task.Delay(120);
            Check(!Reyvu.UI.WindowBackdrop.HasNativeSysMenu(this), "WS_SYSMENU stripped in Acrylic mode");
            ApplyBackdropStyle(Reyvu.UI.BackdropStyle.Solid, persist: false);
            Check(true, "v0.7 backdrop styles toggled cleanly (Mica/Acrylic/Solid)");

            // Single-window checks: In-window Details & Liquid Glass Modals (still with 3D enabled for rich screenshots)
            var demoSeries = items.First(x => x.Kind == Kind.Series);
            ShowDetails(demoSeries);
            await Task.Delay(320);
            UpdateLayout();
            Check(IsDetailsOpen && Application.Current.Windows.Count == 1,
                $"single-window inline details open (windows={Application.Current.Windows.Count})");
            RefreshEpgUi();
            Check(IsDetailsOpen, "EPG refresh did not close open details view");
            {
                var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                bmp.Render(this);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var stream = File.Create(System.IO.Path.Combine(dir, "screen_details.png"));
                encoder.Save(stream);
            }
            CloseDetails();
            UpdateLayout();
            Check(!IsDetailsOpen, "inline details closed cleanly");

            SettingsClick(this, new());
            await Task.Delay(260);
            UpdateLayout();
            Check(IsModalOpen && Application.Current.Windows.Count == 1,
                $"single-window settings modal open (windows={Application.Current.Windows.Count})");
            {
                var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                bmp.Render(this);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bmp));
                using var stream = File.Create(System.IO.Path.Combine(dir, "screen_settings_modal.png"));
                encoder.Save(stream);
            }
            CloseTopModal(false);
            UpdateLayout();
            Check(!IsModalOpen, "settings modal closed cleanly");

            ShortcutsClick(this, new());
            await Task.Delay(180);
            UpdateLayout();
            Check(IsModalOpen && Application.Current.Windows.Count == 1,
                $"single-window shortcuts modal open (windows={Application.Current.Windows.Count})");
            CloseTopModal(false);
            UpdateLayout();
            Check(!IsModalOpen, "shortcuts modal closed cleanly");

            // Restore deterministic reduced motion / non-3D mode for stress/timing checks
            Reyvu.UI.Motion.ReducedMotion = true;
            Reyvu.UI.HeroStage3D.Effects3DEnabled = prev3d;

            // Player aspect / speed / sleep controls state sanity
            CycleAspectRatioForTest();
            Check(CurrentAspectLabelForTest == "16:9", $"aspect ratio cycled ({CurrentAspectLabelForTest})");
            CycleSpeedForTest();
            Check(Math.Abs(CurrentSpeedForTest - 1.25f) < 0.01f, $"playback speed cycled ({CurrentSpeedForTest})");
            CycleSleepForTest();
            Check(HasSleepTimerForTest, "sleep timer enabled");
            // Reset back to defaults
            while (CurrentAspectLabelForTest != Strings.Get("player.aspect_auto")) CycleAspectRatioForTest();
            while (Math.Abs(CurrentSpeedForTest - 1.0f) > 0.01f) CycleSpeedForTest();
            while (HasSleepTimerForTest) CycleSleepForTest();

            var testM3uPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test.m3u");
            items = await Playlist.LoadAsync(testM3uPath, default);
            demo = false;
            Go(1);
            await Task.Delay(200);
            Check(Rows.Items.Count == 2, $"Test.m3u rows ({Rows.Items.Count})");

            Open(items[0]);
            await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
            UpdateLayout();
            Check(backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0,
                $"video playing engine={ActiveEngineKindForTest} state={backend?.State} time={backend?.TimeMs} tracks={backend?.VideoTrackCount}");
            {
                long startCounter = backend?.ReadProgressCounter() ?? 0;
                bool progressed = await WaitUntil(() => (backend?.ReadProgressCounter() ?? 0) > startCounter, 3500);
                Check(progressed, $"RC1 presented/decoded frames progressed (engine={ActiveEngineKindForTest}, start={startCounter}, end={backend?.ReadProgressCounter() ?? 0})");
            }

            // RC1: exercise the live control bar at supported logical window widths.
            // Render at three DPI resolutions; this simulates output scaling, not a monitor DPI change.
            var savedWidth = Width;
            var savedHeight = Height;
            var savedWindowState = WindowState;
            WindowState = WindowState.Normal;
            foreach (int width in new[] { 880, 900, 1100, 1360 })
            {
                Width = width;
                Height = 800;
                await Task.Delay(150);
                UpdateLayout();
                Check(Math.Abs(RailCol.Width.Value - (width <= 1150 ? 72 : 216)) < 1,
                    $"RC1 adaptive navigation {width} DIP rail={RailCol.Width.Value}");
                var buttons = new[] { PauseButton, PrevChannelBtn, NextChannelBtn, MuteBtn, SubtitleTrackBtn, PlayerSettingsBtn, Full };
                var bounds = buttons.Select(b => b.TransformToAncestor(PlayerControls)
                    .TransformBounds(new Rect(0, 0, b.ActualWidth, b.ActualHeight))).ToArray();
                var dock = new Rect(0, 0, PlayerControls.ActualWidth, PlayerControls.ActualHeight);
                bool inside = buttons.All(b => b.IsVisible && b.ActualWidth > 0 && b.ActualHeight > 0)
                    && bounds.All(r => r.Left >= -0.5 && r.Top >= -0.5 && r.Right <= dock.Right + 0.5 && r.Bottom <= dock.Bottom + 0.5);
                bool separate = true;
                for (int a = 0; a < bounds.Length; a++)
                    for (int b = a + 1; b < bounds.Length; b++)
                    {
                        var intersection = Rect.Intersect(bounds[a], bounds[b]);
                        if (!intersection.IsEmpty && intersection.Width > 0.5 && intersection.Height > 0.5) separate = false;
                    }
                Check(inside && separate, $"RC1 player controls in bounds and separate at {width} DIP (actual={ActualWidth:0}, dock={dock}, bounds={string.Join("; ", bounds.Select(r => r.ToString()))})");
                foreach (int scale in new[] { 100, 125, 150 })
                {
                    double factor = scale / 100.0;
                    var bmp = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(ActualWidth * factor)),
                        Math.Max(1, (int)Math.Ceiling(ActualHeight * factor)), 96 * factor, 96 * factor, PixelFormats.Pbgra32);
                    bmp.Render(this);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bmp));
                    using var stream = File.Create(System.IO.Path.Combine(dir, $"player_{width}_{scale}.png"));
                    encoder.Save(stream);
                }
            }
            Width = savedWidth;
            Height = savedHeight;
            WindowState = savedWindowState;
            await Task.Delay(150);
            UpdateLayout();

            PauseClick(this, new());
            await Task.Delay(350);
            Check(backend?.State == PlaybackState.Paused, $"pause state={backend?.State}");
            PauseClick(this, new());
            await Task.Delay(350);
            Check(backend?.State == PlaybackState.Playing, $"resume state={backend?.State}");

            double winVideoW = VideoSurface.ActualWidth;
            double winVideoH = VideoSurface.ActualHeight;
            var origState = WindowState;
            Log($"windowed state={origState} video={winVideoW:0}x{winVideoH:0}");

            // 1. Enter true fullscreen
            Fullscreen();
            await Task.Delay(350);
            UpdateLayout();
            var (fsWinRect, monRect, workRect) = GetWindowMonitorMetrics();
            Log($"fullscreen win={fsWinRect} mon={monRect} work={workRect} actual={ActualWidth:0}x{ActualHeight:0}");
            Check(IsFullscreenActive, "entered fullscreen");
            Check(TitleBar.Visibility == Visibility.Collapsed, "v0.7 custom TitleBar hidden in fullscreen");
            Check(WindowStyle == WindowStyle.None && ResizeMode == ResizeMode.NoResize, $"borderless style={WindowStyle} resize={ResizeMode}");
            Check(fsWinRect.Width >= monRect.Width - 1 && fsWinRect.Height >= monRect.Height - 1,
                $"covers full monitor/taskbar win={fsWinRect.Width:0}x{fsWinRect.Height:0} mon={monRect.Width:0}x{monRect.Height:0}");
            Check(IsFullscreenChromeVisible, "chrome initially visible in fullscreen");
            Check(Math.Abs(VideoSurface.ActualWidth - ActualWidth) < 2 && Math.Abs(VideoSurface.ActualHeight - ActualHeight) < 2,
                $"video is ALREADY 100% fullscreen while overlay bars visible ({VideoSurface.ActualWidth:0}x{VideoSurface.ActualHeight:0} vs {ActualWidth:0}x{ActualHeight:0})");

            // Volume click-to-point & wheel adjustment sanity
            Check(Sound.IsMoveToPointEnabled, "volume slider IsMoveToPointEnabled=true");
            double volBefore = Sound.Value;
            AdjustVolumeBy(10);
            Check(Math.Abs(Sound.Value - Math.Min(100, volBefore + 10)) < 0.5, $"wheel volume up ({volBefore}->{Sound.Value})");
            AdjustVolumeBy(-15);
            Check(Math.Abs(Sound.Value - Math.Max(0, Math.Min(100, volBefore + 10) - 15)) < 0.5, $"wheel volume down ({Sound.Value})");
            Sound.Value = volBefore;

            // 2. Wait > 3s inactivity -> chrome & margins collapse, video fills 100% of screen
            await Task.Delay(3400);
            UpdateLayout();
            Check(PlayerTitle.Visibility == Visibility.Collapsed && PlayerControls.Visibility == Visibility.Collapsed,
                $"chrome auto-hidden title={PlayerTitle.Visibility} controls={PlayerControls.Visibility} drag={IsControlDragging} menu={IsTrackMenuOpen} idleMs={(DateTime.UtcNow - chrome.LastActivityUtc).TotalMilliseconds:0}");
            Check(Playback.Margin == new Thickness(0) && VideoSurface.Margin == new Thickness(0),
                $"zero margins playback={Playback.Margin} video={VideoSurface.Margin}");
            Check(Math.Abs(VideoSurface.ActualWidth - ActualWidth) < 2 && Math.Abs(VideoSurface.ActualHeight - ActualHeight) < 2 &&
                  VideoSurface.ActualWidth > winVideoW && VideoSurface.ActualHeight > winVideoH,
                $"video expanded to full screen video={VideoSurface.ActualWidth:0}x{VideoSurface.ActualHeight:0} win={ActualWidth:0}x{ActualHeight:0}");
            Check(backend?.AspectRatio == null,
                $"aspect preserved ratio={backend?.AspectRatio ?? "default"}");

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
            await WaitUntil(() => vm.NowPlaying == items[1].Title && backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
            UpdateLayout();
            Check(IsFullscreenActive, "channel switch kept fullscreen");
            Check(vm.NowPlaying == items[1].Title, $"channel switched to {vm.NowPlaying}");
            Check(backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0,
                $"switched video playing state={backend?.State} time={backend?.TimeMs} tracks={backend?.VideoTrackCount}");

            // 6. Exit fullscreen restores normal window state & controls
            Fullscreen();
            await Task.Delay(350);
            UpdateLayout();
            Check(!IsFullscreenActive, "exited fullscreen");
            Check(TitleBar.Visibility == Visibility.Visible, "v0.7 custom TitleBar restored after fullscreen");
            Check(!Reyvu.UI.WindowBackdrop.HasNativeSysMenu(this), "WS_SYSMENU stripped after normal fullscreen exit");
            Check(WindowStyle == WindowStyle.SingleBorderWindow && ResizeMode == ResizeMode.CanResize && WindowState == origState,
                $"window state restored style={WindowStyle} resize={ResizeMode} state={WindowState}");
            Check(IsFullscreenChromeVisible, "chrome visible after exit");
            Check(!HasFullscreenOverlayForTest && Math.Abs(VideoSurface.ActualWidth - Playback.ActualWidth) <= 2,
                $"no grey right-edge gap after fullscreen exit (videoW={VideoSurface.ActualWidth:0}, playbackW={Playback.ActualWidth:0})");
            Check(VideoSurface.ActualWidth < ActualWidth, $"video returned to docked width={VideoSurface.ActualWidth:0} win={ActualWidth:0}");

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
            Check(!Reyvu.UI.WindowBackdrop.HasNativeSysMenu(this), "WS_SYSMENU stripped after maximized fullscreen exit");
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
            await WaitUntil(() => backend?.State == PlaybackState.Playing, 4000);
            UpdateNowPlayingSubtitle();
            Check(vm.NowPlayingSub.Contains("Canlı Stüdyo Yayını", StringComparison.Ordinal) &&
                  vm.NowPlayingSub.Contains("Gece Belgeseli", StringComparison.Ordinal),
                $"player subtitle shows Now/Next ({vm.NowPlayingSub})");

            // Broken EPG source must NOT disrupt active playback
            await LoadEpgAsync(["http://127.0.0.1:1/nonexistent-epg.xml"], null);
            Check(backend?.State == PlaybackState.Playing && !string.IsNullOrWhiteSpace(epgErrorText),
                $"EPG error did not interrupt playback state={backend?.State} err={epgErrorText}");
            StopVideo();
            ResetEpg();

            // === 9. v0.3 FFmpeg multi-audio + multi-subtitle selection + fullscreen menu-open guard + track refresh ===
            var multiPath = System.IO.Path.Combine(dir, "multitrack.mkv");
            if (File.Exists(multiPath))
            {
                var multiMedia = new Media("multi-1", "Çok Sesli Altyazılı Test", Kind.Movie, new Uri(multiPath).AbsoluteUri, "Test");
                WindowState = WindowState.Normal;
                Width = 880;
                Start(multiMedia);
                await WaitUntil(() => backend?.State == PlaybackState.Playing && AudioTracksForTest.Count >= 2 && SubtitleTracksForTest.Count >= 3, 6000);
                RefreshTracks(force: true);
                UpdateLayout();
                Check(Back10Btn.IsVisible && Fwd10Btn.IsVisible && Timeline.IsVisible && Timeline.ActualWidth >= 60 &&
                    Full.TranslatePoint(new Point(Full.ActualWidth, 0), PlayerControls).X <= PlayerControls.ActualWidth + 0.5,
                    $"RC1 narrow VOD transport and fullscreen fit, timeline={Timeline.ActualWidth:0}");
                Width = savedWidth;
                WindowState = savedWindowState;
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
                PlayerSettingsBtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                await Task.Delay(150);
                Check(AudioPopup.IsOpen && AudioTrackList.IsVisible && SpeedBtn.IsVisible && SleepBtn.IsVisible,
                    "RC1 settings button opens audio, speed and sleep controls in fullscreen");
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
                await WaitUntil(() => backend?.State == PlaybackState.Playing, 4000);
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
                bool initiallyPlaying = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 7000);
                Check(initiallyPlaying, $"localhost live stream started state={backend?.State} reqs={Volatile.Read(ref streamRequestCount)}");

                // Pause guard on live stream: must NOT trigger reconnect
                PauseClick(this, new());
                await Task.Delay(1500);
                Check(backend?.State == PlaybackState.Paused && ReconnectPhaseForTest == ReconnectPhase.Idle,
                    $"live pause did not trigger reconnect state={backend?.State} phase={ReconnectPhaseForTest}");
                PauseClick(this, new());
                await WaitUntil(() => backend?.State == PlaybackState.Playing, 3000);

                // Drop localhost stream and verify automatic recovery when server returns
                Volatile.Write(ref serverOnline, 0);
                KickActiveClient();
                bool enteredReconnect = await WaitUntil(() =>
                    ReconnectPhaseForTest is ReconnectPhase.WaitingRetry or ReconnectPhase.Reconnecting, 25000);
                Check(enteredReconnect, $"live drop triggered reconnect phase={ReconnectPhaseForTest} attempt={ReconnectAttemptForTest} status={vm.Status}");
                Check(RetryBtn.Visibility == Visibility.Visible, $"manual retry button visible ({RetryBtn.Visibility})");

                await Task.Delay(600);
                Volatile.Write(ref serverOnline, 1);
                bool recovered = await WaitUntil(() =>
                    backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0 && ReconnectPhaseForTest == ReconnectPhase.Idle, 14000);
                Check(recovered && Volatile.Read(ref streamRequestCount) >= 2,
                    $"localhost live stream auto-recovered state={backend?.State} tracks={backend?.VideoTrackCount} reqs={Volatile.Read(ref streamRequestCount)}");

                // Cancellation check: drop stream -> while waiting retry, switch channel -> bring server back -> ensure zero stale requests
                Volatile.Write(ref serverOnline, 0);
                KickActiveClient();
                bool waitingAgain = await WaitUntil(() => ReconnectPhaseForTest == ReconnectPhase.WaitingRetry, 12000);
                Check(waitingAgain, $"second drop entered WaitingRetry phase={ReconnectPhaseForTest}");

                int reqsBeforeSwitch = Volatile.Read(ref streamRequestCount);
                Start(items[1]);
                await WaitUntil(() => backend?.State == PlaybackState.Playing && current?.Id == items[1].Id, 5000);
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
                bool manualRecovered = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 8000);
                Check(manualRecovered, $"manual retry recovered playback state={backend?.State} tracks={backend?.VideoTrackCount}");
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
                var vodMedia = new Media("short-vod-" + Guid.NewGuid().ToString("N"), "Kısa VOD Test", Kind.Movie, new Uri(vodPath).AbsoluteUri, "Test");
                items.Add(vodMedia);
                Start(vodMedia);
                bool vodEnded = await WaitUntil(() => ended || backend?.State == PlaybackState.Ended, 10000);
                await Task.Delay(1800);
                Check(vodEnded && ReconnectPhaseForTest == ReconnectPhase.Idle && ReconnectAttemptForTest == 0 && vm.Status == "Yayın sona erdi.",
                    $"VOD end did not trigger reconnect ended={vodEnded} phase={ReconnectPhaseForTest} attempt={ReconnectAttemptForTest} status={vm.Status}");
                StopVideo();
                Go(0); // Redraw refreshes the progress snapshot used by the home shelf.
                Check(IsCompletedFast(vodMedia) && !Stored(false).Where(m => m.Kind == Kind.Live || !IsCompletedFast(m)).Any(m => m.Id == vodMedia.Id),
                    $"RC1 naturally completed film excluded from continue watching (completed={IsCompletedFast(vodMedia)})");
                Start(vodMedia);
                Check(resume == 0 && await WaitUntil(() => backend?.State == PlaybackState.Playing, 2500),
                    "RC1 replay completed film from start");
                StopVideo();
                db.RemoveFromHistory(vodMedia.Id);
                items.Remove(vodMedia);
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
                bool freezeStarted = await WaitUntil(() => backend?.State == PlaybackState.Playing, 6000);
                Check(freezeStarted, $"half-open TCP stream initially playing state={backend?.State}");

                // Wait for FreezeTimeout -> 3 retries -> Exhausted
                bool hitExhausted = await WaitUntil(() => ReconnectPhaseForTest == ReconnectPhase.Exhausted, 30000, 200);
                Check(hitExhausted && ReconnectAttemptForTest == 3 && RetryBtn.Visibility == Visibility.Visible,
                    $"half-open TCP freeze exhausted phase={ReconnectPhaseForTest} attempt={ReconnectAttemptForTest} reqs={Volatile.Read(ref freezeReqCount)} status={vm.Status}");

                // Server recovers -> manual RetryClick restores live playback
                Volatile.Write(ref freezeStall, 0);
                RetryClick(this, new());
                bool freezeRecovered = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 8000);
                Check(freezeRecovered, $"manual retry recovered after Exhausted state={backend?.State} tracks={backend?.VideoTrackCount}");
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
                await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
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
                    bool ok = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000, 30);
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

            // === 13. v0.8 50,000-Channel UI Virtualization & Search Stress ===
            var stressItems = new List<Media>(50_000);
            string[] stressGroups = ["Haber", "Spor", "Belgesel", "Sinema", "Müzik", "Ulusal"];
            for (int i = 1; i <= 50_000; i++)
            {
                var g = stressGroups[i % stressGroups.Length];
                var title = i == 37777 ? "İstanbul Özel Spor 37777" : $"Kanal {i} {g}";
                stressItems.Add(new Media($"st-{i}", title, Kind.Live, $"http://127.0.0.1:9999/{i}.ts", g, EpgId: $"epg.{i}"));
            }
            var swUi = System.Diagnostics.Stopwatch.StartNew();
            items = stressItems;
            RebuildSearchIndex();
            demo = false;
            Go(1);
            UpdateLayout();
            var load50kMs = swUi.ElapsedMilliseconds;
            Check(Rows.Items.Count == 50_000 && load50kMs < 3000, $"50k channels loaded in virtualized UI ({Rows.Items.Count} rows, {load50kMs}ms)");

            swUi.Restart();
            reset = true;
            ChannelSearch.Text = "istanbul ozel";
            reset = false;
            ApplyGroup();
            UpdateLayout();
            var filter50kMs = swUi.ElapsedMilliseconds;
            Check(Rows.Items.Count == 1 && filter50kMs < 1500, $"50k Turkish search filtered cleanly ({Rows.Items.Count} row, {filter50kMs}ms)");

            // === 14. v0.5 Live 5-Language UI Switching ===
            ApplyLanguage("en", persist: false);
            UpdateLayout();
            Check(vm.Heading == "Live TV" && ShortcutsLabel.Text.Trim() == "Shortcuts" && AudioTrackLabel.Text == "Audio" && SubtitleTrackLabel.Text == "Subtitles",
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

            // === 15. v0.6 M3U /series/ grouping + mute sync + non-destructive group filter ===
            var v06M3uPath = System.IO.Path.Combine(dir, "v06_test.m3u");
            var v06Url1 = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts")).AbsoluteUri;
            var v06Url2 = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test2.ts")).AbsoluteUri;
            File.WriteAllText(v06M3uPath,
                $"#EXTM3U\n" +
                $"#EXTINF:-1 group-title=\"Haber\",Haber Kanal 1\n{v06Url1}\n" +
                $"#EXTINF:-1 group-title=\"Spor\",Spor Kanal 2\n{v06Url2}\n" +
                $"#EXTINF:-1 group-title=\"Drama\",Örnek Dizi S01 E02\nhttp://example.test/series/u/p/102.mkv\n" +
                $"#EXTINF:-1 group-title=\"Drama\",Örnek Dizi S01 E01\nhttp://example.test/series/u/p/101.mkv\n" +
                $"#EXTINF:-1 group-title=\"Drama\",Örnek Dizi S02 E01\nhttp://example.test/series/u/p/201.mkv\n" +
                $"#EXTINF:-1 group-title=\"Sinema\",Örnek Film\nhttp://example.test/movie/u/p/301.mp4\n");

            var v06Res = await Playlist.LoadWithMetadataAsync(v06M3uPath, default);
            var seriesItem = v06Res.Items.FirstOrDefault(x => x.Kind == Kind.Series);
            var movieItem = v06Res.Items.FirstOrDefault(x => x.Kind == Kind.Movie);
            Check(v06Res.Items.Count(x => x.Kind == Kind.Live) == 2 &&
                  v06Res.Items.Count(x => x.Kind == Kind.Movie) == 1 &&
                  v06Res.Items.Count(x => x.Kind == Kind.Series) == 1 &&
                  seriesItem != null && seriesItem.Season == 2 &&
                  v06Res.SeriesEpisodes != null &&
                  v06Res.SeriesEpisodes.TryGetValue(seriesItem.Id, out var groupedEps) &&
                  groupedEps.Count == 3 && groupedEps[0].Season == 1 && groupedEps[0].Episode == 1 &&
                  groupedEps[2].Season == 2 && groupedEps[2].Episode == 1 &&
                  movieItem != null,
                $"v0.6 M3U /series/ grouped into 1 series with 2 seasons / 3 sorted episodes");

            items = v06Res.Items;
            m3uSeriesEpisodes = v06Res.SeriesEpisodes ?? [];
            RebuildSearchIndex();
            demo = false;
            Go(1);
            await Task.Delay(200);
            Open(items.First(x => x.Kind == Kind.Live));
            await WaitUntil(() => backend?.State == PlaybackState.Playing, 4000);

            // RC1: recent channels must still honor the channel search text.
            var recentItems = items.Where(x => x.Kind == Kind.Live).ToList();
            // Use unique generated IDs so this check never changes existing history.
            var recentTestItems = recentItems.Select((m, i) => new Media(
                "rc1-recent-" + Guid.NewGuid().ToString("N"), "RC1 Kanal " + i, Kind.Live, m.Url, "RC1")).ToList();
            var itemsBeforeRecentTest = items;
            items = recentTestItems;
            RebuildSearchIndex();
            Go(1);
            foreach (var m in recentTestItems) db.Record(m.Id, 0);
            liveQuickFilter = "recent";
            reset = true;
            ChannelSearch.Text = "rc1-eslesmeyen-arama";
            reset = false;
            ApplyGroup();
            Check(Rows.Items.Count == 0, $"RC1 recent channels respect nonmatching search ({Rows.Items.Count})");
            reset = true;
            ChannelSearch.Clear();
            reset = false;
            ApplyGroup();
            Check(Rows.Items.Count == 2, $"RC1 recent channels return after clearing search ({Rows.Items.Count})");
            foreach (var m in recentTestItems) db.RemoveFromHistory(m.Id);
            items = itemsBeforeRecentTest;
            RebuildSearchIndex();
            Go(1);
            Open(items.First(x => x.Kind == Kind.Live));
            await WaitUntil(() => backend?.State == PlaybackState.Playing, 4000);

            // Mute sync across channel switch
            if (!IsMutedForTest) MuteClick(this, new());
            await Task.Delay(150);
            SwitchLiveChannel(1);
            await WaitUntil(() => backend?.State == PlaybackState.Playing && current?.Title == "Spor Kanal 2", 4000);
            await Task.Delay(200);
            Check(IsMutedForTest && PlayerMuteForTest, $"mute preserved across channel switch (ui={IsMutedForTest}, vlc={PlayerMuteForTest})");

            // Group filter while playing MUST NOT stop active stream
            activeChannelGroup = "Spor";
            ApplyGroup();
            await Task.Delay(250);
            Check(current != null && backend?.State == PlaybackState.Playing, $"group filter did not stop live playback (state={backend?.State})");

            // === 16. Stage 3: Engine status, local HLS disconnect/reconnect, window transitions, fallback ===
            Check(true, $"Stage3 active engine={ActiveEngineKindForTest} fallback={UsedFallbackEngineForTest} reason={EngineFallbackReasonForTest ?? "none"}");

            // Local HLS live server (.m3u8 + .ts) with 503 outage and automatic reconnect recovery
            var hlsSeg1 = File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts"));
            var hlsSeg2 = File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test2.ts"));
            int hlsDrop = 0;
            int hlsReqCount = 0;
            using var hlsListener = new HttpListener();
            int hlsPort = 0;
            using (var tmpSock = new TcpListener(IPAddress.Loopback, 0))
            {
                tmpSock.Start();
                hlsPort = ((IPEndPoint)tmpSock.LocalEndpoint).Port;
                tmpSock.Stop();
            }
            hlsListener.Prefixes.Add($"http://127.0.0.1:{hlsPort}/");
            hlsListener.Start();
            using var hlsCts = new CancellationTokenSource();
            _ = Task.Run(async () =>
            {
                while (!hlsCts.IsCancellationRequested)
                {
                    try
                    {
                        var ctx = await hlsListener.GetContextAsync();
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                var p = ctx.Request.Url?.AbsolutePath ?? "/";
                                if (Volatile.Read(ref hlsDrop) == 1)
                                {
                                    ctx.Response.StatusCode = 503;
                                    ctx.Response.Close();
                                    return;
                                }
                                if (p.EndsWith(".m3u8"))
                                {
                                    int seq = (int)(Environment.TickCount64 / 5000); Interlocked.Increment(ref hlsReqCount);
                                    var m3u8 = $"#EXTM3U\n#EXT-X-VERSION:3\n#EXT-X-TARGETDURATION:6\n#EXT-X-MEDIA-SEQUENCE:{seq}\n#EXTINF:5.0,\nseg0.ts\n#EXTINF:5.0,\nseg1.ts\n";
                                    var bytes = Encoding.UTF8.GetBytes(m3u8);
                                    ctx.Response.ContentType = "application/vnd.apple.mpegurl";
                                    ctx.Response.ContentLength64 = bytes.Length;
                                    await ctx.Response.OutputStream.WriteAsync(bytes);
                                    ctx.Response.Close();
                                }
                                else
                                {
                                    var seg = p.Contains("seg1") ? hlsSeg2 : hlsSeg1;
                                    ctx.Response.ContentType = "video/mp2t";
                                    ctx.Response.ContentLength64 = seg.Length;
                                    await ctx.Response.OutputStream.WriteAsync(seg);
                                    ctx.Response.Close();
                                }
                            }
                            catch { }
                        });
                    }
                    catch { break; }
                }
            });

            try
            {
                var hlsUrl = $"http://127.0.0.1:{hlsPort}/live.m3u8";
                var hlsItem = new Media("hls-stage3", "Local HLS Live", Kind.Live, hlsUrl, "HLS");
                SetReconnectPolicyForTest(new LiveReconnectController(
                    maxAttempts: 4,
                    baseDelay: TimeSpan.FromMilliseconds(350),
                    maxDelay: TimeSpan.FromSeconds(1),
                    freezeTimeout: TimeSpan.FromSeconds(4),
                    stableResetDuration: TimeSpan.FromSeconds(1)));
                Open(hlsItem);
                bool hlsStarted = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 7000);
                Check(hlsStarted, $"Stage3 local HLS live started (engine={ActiveEngineKindForTest}, state={backend?.State}, tracks={backend?.VideoTrackCount})");

                // Window state transitions during active playback (Normal -> Maximized -> Normal)
                WindowState = WindowState.Maximized;
                await Task.Delay(250);
                UpdateLayout();
                bool maxOk = backend?.State is PlaybackState.Playing or PlaybackState.Buffering && Math.Abs(VideoSurface.ActualWidth - Playback.ActualWidth) <= 2;
                WindowState = WindowState.Normal;
                await Task.Delay(250);
                UpdateLayout();
                bool normOk = backend?.State is PlaybackState.Playing or PlaybackState.Buffering && Math.Abs(VideoSurface.ActualWidth - Playback.ActualWidth) <= 2;
                Check(maxOk && normOk, $"Stage3 window transition kept playback aligned (maxOk={maxOk}, normOk={normOk}, videoW={VideoSurface.ActualWidth:0}, playbackW={Playback.ActualWidth:0})");

                // Trigger 503 outage -> verify reconnect -> restore 200 -> verify auto recovery
                Interlocked.Exchange(ref hlsDrop, 1);
                bool sawReconnect = await WaitUntil(() => ReconnectPhaseForTest is ReconnectPhase.WaitingRetry or ReconnectPhase.Reconnecting, 25000);
                Interlocked.Exchange(ref hlsDrop, 0);
                bool hlsRecovered = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0 && ReconnectPhaseForTest == ReconnectPhase.Idle, 20000);
                Check(sawReconnect && hlsRecovered, $"Stage3 local HLS disconnect/reconnect recovered (sawReconnect={sawReconnect}, recovered={hlsRecovered}, state={backend?.State})");
                SetReconnectPolicyForTest(new LiveReconnectController());
            }
            finally
            {
                hlsCts.Cancel();
                hlsListener.Stop();
            }

            // === 17. Stage 4: Monitor Hz tracking, motion interpolation control, transition flush, audio/sub sync ===
            {
                var multiPathStage4 = System.IO.Path.Combine(dir, "multitrack.mkv");
                if (File.Exists(multiPathStage4))
                {
                    var s4Item = new Media("stage4-multi", "Stage 4 Multi", Kind.Movie, new Uri(multiPathStage4).AbsoluteUri, "Test");
                    Open(s4Item);
                    bool s4Started = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                    Check(s4Started, $"Stage4 multitrack started (engine={ActiveEngineKindForTest}, hz={CurrentMonitorHzForTest})");

                    SetMotionInterpolationEnabledForTest(true);
                    if (ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                    {
                        await Task.Delay(1200);
                        var tel1 = ReadBackendTelemetryForTest();
                        if (tel1 != null && Math.Abs(tel1.AvSyncMs) >= 60.0)
                        {
                            await WaitUntil(() =>
                            {
                                tel1 = ReadBackendTelemetryForTest();
                                return tel1 != null && Math.Abs(tel1.AvSyncMs) < 60.0;
                            }, 2500);
                        }
                        bool hzMatched = tel1 != null && Math.Abs(tel1.DisplayFps - CurrentMonitorHzForTest) < 1.5;
                        Check(hzMatched, $"Stage4 libmpv display-fps tracks primary monitor ({tel1?.DisplayFps:0.###} vs {CurrentMonitorHzForTest}Hz)");
                        Check(tel1 != null && Math.Abs(tel1.AvSyncMs) < 60.0, $"Stage4 audio sync within 60ms ({tel1?.AvSyncMs:0.##}ms)");

                        // Switch audio & subtitle tracks while motion control is enabled
                        RefreshTracks(force: true);
                        bool aSwitched = AudioTracksForTest.Count >= 2 && SelectAudioTrack(AudioTracksForTest[1].Id);
                        bool sSwitched = SubtitleTracksForTest.Count >= 2 && SelectSubtitleTrack(SubtitleTracksForTest[1].Id);
                        Check(aSwitched && sSwitched, $"Stage4 audio/subtitle tracks switch cleanly with motion enabled (a={aSwitched}, s={sSwitched})");

                        // Move window to secondary monitor if available (e.g. DISPLAY2 144 Hz) and confirm live Hz target update!
                        var primaryInfo = Reyvu.UI.DisplayMonitorInfo.QueryForWindow(this);
                        if (SystemParameters.VirtualScreenWidth > SystemParameters.PrimaryScreenWidth + 100)
                        {
                            double prevLeft = Left, prevTop = Top;
                            var prevState = WindowState;
                            WindowState = WindowState.Normal;
                            double targetLeft = SystemParameters.VirtualScreenLeft < -100
                                ? SystemParameters.VirtualScreenLeft + 80
                                : SystemParameters.PrimaryScreenWidth + 80;
                            Left = targetLeft;
                            Top = 80;
                            await Task.Delay(450);
                            RefreshMonitorDisplayTargetForTest();
                            await Task.Delay(450);
                            var tel2 = ReadBackendTelemetryForTest();
                            bool movedHzOk = CurrentMonitorDeviceForTest != primaryInfo.DeviceName &&
                                             tel2 != null &&
                                             Math.Abs(tel2.DisplayFps - CurrentMonitorHzForTest) < 1.5;
                            Check(movedHzOk, $"Stage4 secondary monitor Hz tracked live (dev={CurrentMonitorDeviceForTest}, hz={CurrentMonitorHzForTest}, mpv={tel2?.DisplayFps:0.###})");

                            // Restore primary monitor position
                            Left = prevLeft;
                            Top = prevTop;
                            WindowState = prevState;
                            await Task.Delay(300);
                            RefreshMonitorDisplayTargetForTest();
                        }

                        // Seek triggers transition flush to prevent blending stale frames
                        SeekBy(2000);
                        Check(MotionControllerForTest.IsTransitionFlushing, "Stage4 seek triggers interpolation transition flush");
                        await Task.Delay(450);
                        Check(backend?.State == PlaybackState.Playing, $"Stage4 playback resumed after seek flush (state={backend?.State})");
                    }
                    else
                    {
                        await Task.Delay(250);
                        var telVlc = ReadBackendTelemetryForTest();
                        Check(telVlc != null && !telVlc.MotionPassActive && !MotionControllerForTest.BackendSupported,
                            $"Stage4 LibVlc safely reports motion unsupported (supported={MotionControllerForTest.BackendSupported})");
                    }

                    SetMotionInterpolationEnabledForTest(false);
                }
            }

            // === 18. Stage 5: Independent Upscaling (FSR1), Deblock, SDR->HDR + native HDR guard ===
            {
                RefreshMonitorDisplayTargetForTest();
                Log($"Stage5 primary monitor HDR status={CurrentMonitorHdrStatusForTest}");
                var blockyPath = System.IO.Path.Combine(dir, "blocky_480p_sdr.mkv");
                var hdr10Path = System.IO.Path.Combine(dir, "hdr10_1080p.mkv");
                if (File.Exists(blockyPath) && ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                {
                    var s5Sdr = new Media("stage5-sdr", "Blocky 480p SDR", Kind.Movie, new Uri(blockyPath).AbsoluteUri, "Test");
                    // Collapse live sidebar so docked video surface is > 854x480 and triggers real upscaling!
                    Go(2);
                    Width = 1360;
                    Height = 900;
                    UpdateLayout();
                    Open(s5Sdr);
                    await Task.Delay(250);
                    UpdateLayout();
                    bool s5Started = await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                    Check(s5Started, $"Stage5 blocky 480p SDR started (state={backend?.State}, win={VideoSurface.ActualWidth:0}x{VideoSurface.ActualHeight:0})");

                    // 1. All off (0000)
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, false, false, false));
                    await Task.Delay(500);
                    var fOff = ReadLibMpvFilterStateForTest();
                    Check(fOff.HasValue && fOff.Value.GlslShaders == "" && fOff.Value.Vf == "" && fOff.Value.InverseToneMapping == "no" && fOff.Value.Deband == "no",
                        $"Stage5 all-off isolated (shader='{fOff?.GlslShaders}', vf='{fOff?.Vf}', itm='{fOff?.InverseToneMapping}', deband='{fOff?.Deband}')");
                    CaptureLibMpvScreenshotForTest(System.IO.Path.Combine(dir, "s5_all_off.png"), "window");

                    // 2. Upscaling only (0100)
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, true, false, false));
                    await Task.Delay(700);
                    var fUp = ReadLibMpvFilterStateForTest();
                    Check(fUp.HasValue && fUp.Value.HasFsrPass && fUp.Value.Vf == "" && fUp.Value.InverseToneMapping == "no" && fUp.Value.Deband == "no",
                        $"Stage5 upscale-only FSR1 active & isolated (hasFsr={fUp?.HasFsrPass}, shader='{fUp?.GlslShaders}', scale={fUp?.Scale}, winW={VideoSurface.ActualWidth:0}x{VideoSurface.ActualHeight:0}, vf='{fUp?.Vf}', itm='{fUp?.InverseToneMapping}')");
                    CaptureLibMpvScreenshotForTest(System.IO.Path.Combine(dir, "s5_upscale_only.png"), "window");

                    // 3. Deblocking only (0010)
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, false, true, false));
                    await Task.Delay(700);
                    var fDeb = ReadLibMpvFilterStateForTest();
                    Check(fDeb.HasValue && fDeb.Value.Vf.Contains("deblock", StringComparison.OrdinalIgnoreCase) && !fDeb.Value.HasFsrPass && fDeb.Value.GlslShaders == "" && fDeb.Value.InverseToneMapping == "no",
                        $"Stage5 deblock-only active & isolated (vf='{fDeb?.Vf}', hasFsr={fDeb?.HasFsrPass}, itm='{fDeb?.InverseToneMapping}')");
                    CaptureLibMpvScreenshotForTest(System.IO.Path.Combine(dir, "s5_deblock_only.png"), "window");

                    // 4. Upscale + Deblock (0110)
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, true, true, false));
                    await Task.Delay(700);
                    var fBoth = ReadLibMpvFilterStateForTest();
                    Check(fBoth.HasValue && fBoth.Value.HasFsrPass && fBoth.Value.Vf.Contains("deblock", StringComparison.OrdinalIgnoreCase) && fBoth.Value.InverseToneMapping == "no",
                        $"Stage5 upscale+deblock combined (hasFsr={fBoth?.HasFsrPass}, vf='{fBoth?.Vf}', itm='{fBoth?.InverseToneMapping}')");
                    CaptureLibMpvScreenshotForTest(System.IO.Path.Combine(dir, "s5_upscale_deblock.png"), "window");

                    // 5. SDR->HDR only (0001)
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, false, false, true));
                    await Task.Delay(700);
                    var fHdr = ReadLibMpvFilterStateForTest();
                    if (CurrentMonitorHdrStatusForTest == DisplayHdrStatus.Enabled)
                    {
                        Check(fHdr.HasValue && fHdr.Value.InverseToneMapping == "yes" && fHdr.Value.TargetTrc == "pq" && fHdr.Value.TargetColorspaceHint == "yes" && fHdr.Value.Vf == "" && fHdr.Value.GlslShaders == "",
                            $"Stage5 SDR->HDR active on HDR-enabled display (itm='{fHdr?.InverseToneMapping}', trc='{fHdr?.TargetTrc}', hint='{fHdr?.TargetColorspaceHint}')");
                    }
                    else
                    {
                        Check(fHdr.HasValue && fHdr.Value.InverseToneMapping == "no",
                            $"Stage5 SDR->HDR blocked cleanly ({CurrentMonitorHdrStatusForTest})");
                    }
                    CaptureLibMpvScreenshotForTest(System.IO.Path.Combine(dir, "s5_hdr_only.png"), "window");

                    // Move to secondary monitor if Windows HDR is off there and confirm live gating
                    if (CurrentMonitorHdrStatusForTest == DisplayHdrStatus.Enabled &&
                        SystemParameters.VirtualScreenWidth > SystemParameters.PrimaryScreenWidth + 100)
                    {
                        double prevLeft = Left, prevTop = Top;
                        var prevState = WindowState;
                        WindowState = WindowState.Normal;
                        Left = SystemParameters.VirtualScreenLeft < -100
                            ? SystemParameters.VirtualScreenLeft + 80
                            : SystemParameters.PrimaryScreenWidth + 80;
                        Top = 80;
                        await Task.Delay(500);
                        RefreshMonitorDisplayTargetForTest();
                        await Task.Delay(400);
                        var fHdr2 = ReadLibMpvFilterStateForTest();
                        if (CurrentMonitorHdrStatusForTest == DisplayHdrStatus.DisabledInWindows)
                        {
                            Check(fHdr2.HasValue && fHdr2.Value.InverseToneMapping == "no" && LastAppliedEnhancementPlanForTest?.HdrBlockReason == "windows_hdr_disabled",
                                $"Stage5 SDR->HDR blocked when Windows HDR disabled on secondary monitor (status={CurrentMonitorHdrStatusForTest}, reason={LastAppliedEnhancementPlanForTest?.HdrBlockReason})");
                        }
                        Left = prevLeft;
                        Top = prevTop;
                        WindowState = prevState;
                        await Task.Delay(300);
                        RefreshMonitorDisplayTargetForTest();
                    }
                }

                if (File.Exists(hdr10Path) && ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                {
                    var s5Hdr10 = new Media("stage5-hdr10", "Native HDR10", Kind.Movie, new Uri(hdr10Path).AbsoluteUri, "Test");
                    Open(s5Hdr10);
                    await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, false, false, true));
                    await Task.Delay(600);
                    var fNative = ReadLibMpvFilterStateForTest();
                    Check(fNative.HasValue && fNative.Value.InverseToneMapping == "no" && LastAppliedEnhancementPlanForTest?.HdrBlockReason == "source_already_hdr",
                        $"Stage5 native HDR10 never double-converted (itm='{fNative?.InverseToneMapping}', reason={LastAppliedEnhancementPlanForTest?.HdrBlockReason})");
                }

                SetVideoEnhancementsForTest(new VideoEnhancementSettings());
            }

            // === 19. Stage 6: Quick Setup (4->12), Per-Kind Isolation, Pause vs Hardware Block, Narrow/Keyboard/5-Lang ===
            {
                var s6SavedW = Width;
                var s6SavedH = Height;
                var s6SavedState = WindowState;
                void SavePng(UIElement el, int w, int h, string fileName)
                {
                    var bmp = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(el);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    using var st = File.Create(System.IO.Path.Combine(dir, fileName));
                    enc.Save(st);
                }

                // 19.1 Quick Setup modal (single window, 4 choices -> 12 SQLite values)
                StopVideo();
                WindowState = WindowState.Normal;
                Width = 1360;
                Height = 900;
                UpdateLayout();
                var qsTask = ShowQuickSetupModalAsync(isRerun: false);
                bool qsOpen = await WaitUntil(() => IsModalOpen && QuickSetupCardForTest != null && QuickSetupChecksForTest.Count == 4, 3000);
                await Task.Delay(260);
                UpdateLayout();
                int winCount = Application.Current.Windows.Count;
                var winTypes = string.Join(",", Application.Current.Windows.Cast<Window>().Select(w => w.GetType().Name));
                Check(qsOpen && (winCount == 1 || (ActiveEngineKindForTest == PlaybackEngineKind.LibVlc && Application.Current.Windows.Cast<Window>().All(w => w == this || w.GetType().FullName?.Contains("ForegroundWindow") == true))),
                    $"Stage6 quick setup opened single-window (open={qsOpen}, windows={winCount}[{winTypes}], checks={QuickSetupChecksForTest.Count})");
                SavePng(this, (int)ActualWidth, (int)ActualHeight, "s6_quick_setup.png");

                // Narrow 880x560 layout fit check
                Width = 880;
                Height = 560;
                await Task.Delay(200);
                UpdateLayout();
                var qsCard = QuickSetupCardForTest;
                bool qsFitsNarrow = qsCard != null && qsCard.ActualWidth <= ActualWidth - 16 && qsCard.ActualHeight <= ActualHeight - 40;
                Check(qsFitsNarrow,
                    $"Stage6 quick setup fits 880x560 (card={qsCard?.ActualWidth:0}x{qsCard?.ActualHeight:0}, win={ActualWidth:0}x{ActualHeight:0})");
                SavePng(this, (int)ActualWidth, (int)ActualHeight, "s6_quick_setup_narrow.png");

                bool modalFocused = qsCard != null && qsCard.IsKeyboardFocusWithin;
                Check(modalFocused, $"Stage6 quick setup received keyboard focus (focused={modalFocused})");

                // Restore size before selecting and saving
                Width = 1360;
                Height = 900;
                await Task.Delay(150);
                UpdateLayout();

                if (ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                {
                    var mChk = QuickSetupChecksForTest[VideoEnhancementFeature.Motion];
                    var uChk = QuickSetupChecksForTest[VideoEnhancementFeature.Upscaling];
                    var dChk = QuickSetupChecksForTest[VideoEnhancementFeature.Deblocking];
                    var hChk = QuickSetupChecksForTest[VideoEnhancementFeature.SdrToHdr];
                    Check(mChk.IsEnabled && uChk.IsEnabled && dChk.IsEnabled,
                        $"Stage6 quick setup LibMpv toggles enabled (m={mChk.IsEnabled}, u={uChk.IsEnabled}, d={dChk.IsEnabled}, h={hChk.IsEnabled})");
                    uChk.IsChecked = true;
                    dChk.IsChecked = true;
                    ConfirmQuickSetupForTest();
                    await qsTask;
                    bool all12Match = EnhancementPrefsForTest.IsSetupCompleted &&
                                      LibraryForTest.GetSetting(VideoEnhancementPreferences.SetupDoneKey) == "1" &&
                                      new[] { Kind.Live, Kind.Movie, Kind.Series }.All(k =>
                                          EnhancementPrefsForTest.GetForKind(k) == new VideoEnhancementSettings(false, true, true, false) &&
                                          LibraryForTest.GetSetting(VideoEnhancementPreferences.KeyFor(k, VideoEnhancementFeature.Motion)) == "0" &&
                                          LibraryForTest.GetSetting(VideoEnhancementPreferences.KeyFor(k, VideoEnhancementFeature.Upscaling)) == "1" &&
                                          LibraryForTest.GetSetting(VideoEnhancementPreferences.KeyFor(k, VideoEnhancementFeature.Deblocking)) == "1" &&
                                          LibraryForTest.GetSetting(VideoEnhancementPreferences.KeyFor(k, VideoEnhancementFeature.SdrToHdr)) == "0");
                    Check(all12Match, "Stage6 quick setup copied 4 choices to 12 independent SQLite values (0,1,1,0 x 3)");
                }
                else
                {
                    bool allBlocked = QuickSetupChecksForTest.Values.All(c => !c.IsEnabled) &&
                                      QuickSetupReasonsForTest.Values.All(r => r.Text == Strings.Get("enh.reason.engine_unsupported"));
                    Check(allBlocked, "Stage6 quick setup LibVlc disables all 4 toggles with engine_unsupported reason");
                    ConfirmQuickSetupForTest();
                    await qsTask;
                    bool all12Zero = EnhancementPrefsForTest.IsSetupCompleted &&
                                     LibraryForTest.GetSetting(VideoEnhancementPreferences.SetupDoneKey) == "1" &&
                                     VideoEnhancementPreferences.All12Keys.All(k => LibraryForTest.GetSetting(k) == "0");
                    Check(all12Zero, "Stage6 quick setup LibVlc saved 12 zero values + setup_done=1");
                }

                // 19.2 Per-kind isolation inside Player Settings AudioPopup & content-type switching
                var blockyPath6 = System.IO.Path.Combine(dir, "blocky_480p_sdr.mkv");
                var mediaUrl6 = File.Exists(blockyPath6)
                    ? new Uri(blockyPath6).AbsoluteUri
                    : new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts")).AbsoluteUri;

                Go(2);
                Open(new Media("s6-live", "Stage6 Live", Kind.Live, mediaUrl6, "Test"));
                await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                await Task.Delay(350);

                PlayerSettingsBtnClick(this, new());
                await Task.Delay(250);
                AudioPopup.Child?.UpdateLayout();
                Check(AudioPopup.IsOpen && EnhKindBadgeText.Text == Strings.Get("common.live_name"),
                    $"Stage6 AudioPopup opened for Live (open={AudioPopup.IsOpen}, badge='{EnhKindBadgeText.Text}')");
                if (AudioPopup.Child is FrameworkElement popupEl)
                    SavePng(popupEl, (int)Math.Ceiling(popupEl.ActualWidth), (int)Math.Ceiling(popupEl.ActualHeight), "s6_player_popup.png");

                if (ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                {
                    EnhUpscaleToggle.IsChecked = false;
                    await Task.Delay(600);
                    var liveState = ReadLibMpvFilterStateForTest();
                    bool liveIsolated = EnhancementPrefsForTest.GetForKind(Kind.Live) == new VideoEnhancementSettings(false, false, true, false) &&
                                        EnhancementPrefsForTest.GetForKind(Kind.Movie) == new VideoEnhancementSettings(false, true, true, false) &&
                                        EnhancementPrefsForTest.GetForKind(Kind.Series) == new VideoEnhancementSettings(false, true, true, false) &&
                                        liveState.HasValue && !liveState.Value.HasFsrPass &&
                                        liveState.Value.Vf.Contains("deblock", StringComparison.OrdinalIgnoreCase);
                    Check(liveIsolated, $"Stage6 Live edit isolated & applied (hasFsr={liveState?.HasFsrPass}, vf='{liveState?.Vf}')");

                    // Switch to Movie: navigate out of Live browse sidebar so VideoSurface is 1144x695 > 854x480
                    Go(2);
                    Open(new Media("s6-movie", "Stage6 Movie", Kind.Movie, mediaUrl6, "Test"));
                    await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                    await Task.Delay(600);
                    var movBefore = ReadLibMpvFilterStateForTest();
                    bool movieAuto = ActiveVideoEnhancementsForTest == new VideoEnhancementSettings(false, true, true, false) &&
                                     EnhKindBadgeText.Text == Strings.Get("common.movie_name") &&
                                     movBefore.HasValue && movBefore.Value.HasFsrPass;
                    Check(movieAuto, $"Stage6 Movie switch auto-loaded Movie prefs (badge='{EnhKindBadgeText.Text}', hasFsr={movBefore?.HasFsrPass}, win={VideoSurface.ActualWidth:0}x{VideoSurface.ActualHeight:0})");

                    EnhDeblockToggle.IsChecked = false;
                    await Task.Delay(500);
                    bool movIsolated = EnhancementPrefsForTest.GetForKind(Kind.Movie) == new VideoEnhancementSettings(false, true, false, false) &&
                                       EnhancementPrefsForTest.GetForKind(Kind.Live) == new VideoEnhancementSettings(false, false, true, false) &&
                                       EnhancementPrefsForTest.GetForKind(Kind.Series) == new VideoEnhancementSettings(false, true, true, false);
                    Check(movIsolated, "Stage6 Movie edit isolated from Live & Series");

                    // Switch to Series: Series settings still (false, true, true, false)
                    Go(3);
                    Open(new Media("s6-series", "Stage6 Series", Kind.Series, mediaUrl6, "Test"));
                    await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                    await Task.Delay(500);
                    Check(ActiveVideoEnhancementsForTest == new VideoEnhancementSettings(false, true, true, false) &&
                          EnhKindBadgeText.Text == Strings.Get("common.series_name"),
                        $"Stage6 Series switch preserved Series prefs (badge='{EnhKindBadgeText.Text}')");

                    // 19.3 Temporary load pause vs Hardware block distinction
                    EnhMotionToggle.IsChecked = true;
                    await Task.Delay(200);
                    var t0 = DateTime.UtcNow;
                    MotionControllerForTest.UpdateDisplayHz(144, t0);
                    MotionControllerForTest.Evaluate(new PlaybackTelemetry(30, 144, 0, 0, 0, 0, true), t0.AddSeconds(1));
                    for (int s = 1; s <= 4; s++)
                        MotionControllerForTest.Evaluate(new PlaybackTelemetry(30, 144, s * 10, 0, 0, 0, true), t0.AddSeconds(1 + s));
                    UpdatePlayerEnhancementsUi();
                    bool pauseDistinct = MotionControllerForTest.IsTemporarilyPaused &&
                                         EnhMotionToggle.IsChecked == true &&
                                         EnhMotionToggle.IsEnabled &&
                                         EnhMotionReason.Text == Strings.Get("enh.reason.motion_paused_load");
                    Check(pauseDistinct, $"Stage6 temporary load pause distinct from hardware block (paused={MotionControllerForTest.IsTemporarilyPaused}, enabled={EnhMotionToggle.IsEnabled}, checked={EnhMotionToggle.IsChecked}, reason='{EnhMotionReason.Text}')");

                    // Secondary monitor Windows HDR off check
                    if (CurrentMonitorHdrStatusForTest == DisplayHdrStatus.Enabled &&
                        SystemParameters.VirtualScreenWidth > SystemParameters.PrimaryScreenWidth + 100)
                    {
                        double pL = Left, pT = Top;
                        var pSt = WindowState;
                        WindowState = WindowState.Normal;
                        Left = SystemParameters.VirtualScreenLeft < -100
                            ? SystemParameters.VirtualScreenLeft + 80
                            : SystemParameters.PrimaryScreenWidth + 80;
                        Top = 80;
                        await Task.Delay(450);
                        RefreshMonitorDisplayTargetForTest();
                        UpdatePlayerEnhancementsUi();
                        if (CurrentMonitorHdrStatusForTest == DisplayHdrStatus.DisabledInWindows)
                        {
                            Check(!EnhHdrToggle.IsEnabled && EnhHdrReason.Text == Strings.Get("enh.reason.hdr_windows_off"),
                                $"Stage6 HDR popup distinguishes windows_hdr_disabled (enabled={EnhHdrToggle.IsEnabled}, reason='{EnhHdrReason.Text}')");
                        }
                        Left = pL;
                        Top = pT;
                        WindowState = pSt;
                        await Task.Delay(250);
                        RefreshMonitorDisplayTargetForTest();
                    }
                }
                else
                {
                    Check(!EnhUpscaleToggle.IsEnabled && EnhUpscaleReason.Text == Strings.Get("enh.reason.engine_unsupported"),
                        $"Stage6 AudioPopup LibVlc shows engine_unsupported (reason='{EnhUpscaleReason.Text}')");
                }

                // 19.4 Restart persistence check on a real SQLite file
                var restartDbPath = System.IO.Path.Combine(dir, "stage6_restart.db");
                try
                {
                    using (var wDb = new Library(restartDbPath))
                    {
                        var wp = new VideoEnhancementPreferences();
                        wp.ApplyQuickSetup(new VideoEnhancementSettings(false, true, true, false), wDb);
                        wp.SetFeatureForKind(Kind.Live, VideoEnhancementFeature.Upscaling, false, wDb);
                        wp.SetFeatureForKind(Kind.Movie, VideoEnhancementFeature.Deblocking, false, wDb);
                        wp.SetFeatureForKind(Kind.Series, VideoEnhancementFeature.Motion, true, wDb);
                    }
                    using (var rDb = new Library(restartDbPath))
                    {
                        var rp = new VideoEnhancementPreferences();
                        rp.LoadFrom(rDb);
                        bool restartOk = rp.IsSetupCompleted &&
                                         rp.GetForKind(Kind.Live) == new VideoEnhancementSettings(false, false, true, false) &&
                                         rp.GetForKind(Kind.Movie) == new VideoEnhancementSettings(false, true, false, false) &&
                                         rp.GetForKind(Kind.Series) == new VideoEnhancementSettings(true, true, true, false);
                        Check(restartOk, "Stage6 SQLite restart persisted all 12 distinct per-kind preferences");
                    }
                }
                finally
                {
                    try { File.Delete(restartDbPath); } catch { }
                }

                // 19.5 Narrow window 880x560 + keyboard Esc + 5 languages
                WindowState = WindowState.Normal;
                Width = 880;
                Height = 560;
                await Task.Delay(180);
                UpdateLayout();
                if (!AudioPopup.IsOpen) PlayerSettingsBtnClick(this, new());
                await Task.Delay(150);
                AudioPopup.Child?.UpdateLayout();
                bool popupFits = AudioPopupScroll.MaxHeight <= Math.Clamp(ActualHeight - 130, 220, 480) + 0.5 &&
                                 Full.TranslatePoint(new Point(Full.ActualWidth, 0), PlayerControls).X <= PlayerControls.ActualWidth + 0.5;
                Check(popupFits, $"Stage6 AudioPopup + 44px bar fit at 880x560 (maxH={AudioPopupScroll.MaxHeight:0}, winH={ActualHeight:0})");

                DismissPlayerMenu();
                await Task.Delay(120);
                Check(!AudioPopup.IsOpen && PlayerSettingsBtn.IsKeyboardFocused,
                    $"Stage6 Esc/dismiss closed AudioPopup and restored focus (open={AudioPopup.IsOpen}, focused={PlayerSettingsBtn.IsKeyboardFocused})");

                bool langOk = true;
                foreach (var lc in new[] { "en", "de", "es", "fr", "tr" })
                {
                    ApplyLanguage(lc, persist: false);
                    UpdatePlayerEnhancementsUi();
                    if (string.IsNullOrWhiteSpace(EnhSectionTitle.Text) ||
                        string.IsNullOrWhiteSpace(EnhKindBadgeText.Text) ||
                        string.IsNullOrWhiteSpace(EnhScopeHint.Text) ||
                        EnhMotionToggle.Content is not System.Windows.Controls.TextBlock mt || string.IsNullOrWhiteSpace(mt.Text) ||
                        EnhUpscaleToggle.Content is not System.Windows.Controls.TextBlock ut || string.IsNullOrWhiteSpace(ut.Text) ||
                        EnhDeblockToggle.Content is not System.Windows.Controls.TextBlock dt || string.IsNullOrWhiteSpace(dt.Text) ||
                        EnhHdrToggle.Content is not System.Windows.Controls.TextBlock ht || string.IsNullOrWhiteSpace(ht.Text))
                        langOk = false;
                }
                Check(langOk, "Stage6 player enhancement UI localized across all 5 languages (en/de/es/fr/tr)");

                Width = s6SavedW;
                Height = s6SavedH;
                WindowState = s6SavedState;
                EnhancementPrefsForTest.ApplyQuickSetup(new VideoEnhancementSettings(), null);
                SetVideoEnhancementsForTest(new VideoEnhancementSettings());
            }

            // === 20. v1.0 Feature Pack: Active Badges, Stats HUD (I), Mini-Player (PiP), EPG Timeline ===
            {
                var v10SavedW = Width;
                var v10SavedH = Height;
                var v10SavedState = WindowState;
                void SaveV10Png(string name)
                {
                    var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(this);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    using var st = File.Create(System.IO.Path.Combine(dir, name));
                    enc.Save(st);
                }

                // 20.1 Active Enhancement Badges & Live Stats HUD (I)
                WindowState = WindowState.Normal;
                Width = 1360;
                Height = 900;
                Go(2);
                var blockyV10 = System.IO.Path.Combine(dir, "blocky_480p_sdr.mkv");
                var urlV10 = File.Exists(blockyV10)
                    ? new Uri(blockyV10).AbsoluteUri
                    : new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts")).AbsoluteUri;
                Open(new Media("v10-vod", "v1.0 Feature Pack Video", Kind.Movie, urlV10, "Test"));
                await WaitUntil(() => backend?.State == PlaybackState.Playing && (backend?.VideoTrackCount ?? 0) > 0, 5000);
                if (ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                    SetVideoEnhancementsForTest(new VideoEnhancementSettings(false, true, true, false));
                await Task.Delay(500);
                UpdateLayout();

                if (ActiveEngineKindForTest == PlaybackEngineKind.LibMpv)
                    Check(ActiveBadgeCountForTest >= 2 && EnhActiveBadges.Visibility == Visibility.Visible,
                        $"v10 active enhancement badges shown (count={ActiveBadgeCountForTest})");
                else
                    Check(ActiveBadgeCountForTest == 0 && EnhActiveBadges.Visibility == Visibility.Collapsed,
                        $"v10 LibVlc shows zero active enhancement badges (count={ActiveBadgeCountForTest})");

                ToggleStatsHud();
                await Task.Delay(300);
                UpdateLayout();
                Check(IsStatsHudVisible && StatsHudHost.Visibility == Visibility.Visible &&
                      !string.IsNullOrWhiteSpace(StatsHudEngine.Text) && StatsHudFps.Text.Contains("Hz"),
                    $"v10 stats HUD visible (engine='{StatsHudEngine.Text}', fps='{StatsHudFps.Text}')");
                SaveV10Png("v10_stats_hud.png");

                // Fullscreen keeps Stats HUD visible and restores cleanly on exit
                Fullscreen();
                await Task.Delay(260);
                UpdateLayout();
                Check(IsFullscreenActive && StatsHudHost.Visibility == Visibility.Visible,
                    "v10 stats HUD preserved inside fullscreen overlay");
                Fullscreen();
                await Task.Delay(260);
                UpdateLayout();
                Check(!IsFullscreenActive && StatsHudHost.Visibility == Visibility.Visible &&
                      Math.Abs(VideoSurface.ActualWidth - Playback.ActualWidth) <= 2,
                    $"v10 stats HUD restored after fullscreen exit (videoW={VideoSurface.ActualWidth:0}, playbackW={Playback.ActualWidth:0})");
                ToggleStatsHud();
                Check(!IsStatsHudVisible && StatsHudHost.Visibility == Visibility.Collapsed, "v10 stats HUD toggled off cleanly");

                // 20.2 Mini-Player (PiP) persists playback across tab navigation
                EnterMiniPlayer();
                await Task.Delay(250);
                UpdateLayout();
                Check(IsMiniPlayerActive && Playback.ActualWidth <= 390 && Playback.ActualWidth >= 290,
                    $"v10 Mini-Player entered compact bottom-right dock (size={Playback.ActualWidth:0}x{Playback.ActualHeight:0})");

                Go(0);
                await Task.Delay(250);
                UpdateLayout();
                Check(IsMiniPlayerActive && backend?.State == PlaybackState.Playing,
                    $"v10 Mini-Player survived Go(0) navigation (state={backend?.State})");
                SaveV10Png("v10_mini_player.png");

                Go(2);
                await Task.Delay(200);
                UpdateLayout();
                Check(IsMiniPlayerActive && backend?.State == PlaybackState.Playing,
                    $"v10 Mini-Player survived Go(2) navigation (state={backend?.State})");

                Width = 880;
                Height = 560;
                await Task.Delay(180);
                UpdateLayout();
                Check(Playback.ActualWidth <= 390 && Playback.ActualHeight <= ActualHeight * 0.52,
                    $"v10 Mini-Player resized cleanly at 880x560 (pip={Playback.ActualWidth:0}x{Playback.ActualHeight:0})");

                Width = 1360;
                Height = 900;
                await Task.Delay(150);
                ExitMiniPlayer();
                await Task.Delay(220);
                UpdateLayout();
                Check(!IsMiniPlayerActive && VideoSurface.ActualWidth > 500,
                    $"v10 Mini-Player expanded back to docked player (videoW={VideoSurface.ActualWidth:0})");

                SetVideoEnhancementsForTest(new VideoEnhancementSettings());
                StopVideo();

                // 20.3 Virtualized EPG Timeline Guide (real XMLTV .gz + Turkish filter + shift + direct tune)
                var epgNowLocal = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3));
                static string V10XmlTime(DateTimeOffset dto) => dto.ToString("yyyyMMddHHmmss +0300", System.Globalization.CultureInfo.InvariantCulture);
                var v10Xml = $"""
                    <?xml version="1.0" encoding="UTF-8"?>
                    <tv>
                      <channel id="v10.ch1"><display-name lang="tr">İstanbul Spor HD</display-name></channel>
                      <channel id="v10.ch2"><display-name lang="tr">Belgesel TV</display-name></channel>
                      <programme start="{V10XmlTime(epgNowLocal.AddMinutes(-20))}" stop="{V10XmlTime(epgNowLocal.AddMinutes(45))}" channel="v10.ch1">
                        <title lang="tr">İstanbul Özel Maçı</title>
                        <desc lang="tr">Canlı spor yayını.</desc>
                      </programme>
                      <programme start="{V10XmlTime(epgNowLocal.AddMinutes(45))}" stop="{V10XmlTime(epgNowLocal.AddMinutes(135))}" channel="v10.ch1">
                        <title lang="tr">Maç Sonu Analiz</title>
                      </programme>
                      <programme start="{V10XmlTime(epgNowLocal.AddMinutes(-10))}" stop="{V10XmlTime(epgNowLocal.AddMinutes(60))}" channel="v10.ch2">
                        <title lang="tr">Vahşi Doğa</title>
                      </programme>
                    </tv>
                    """;
                var v10EpgPath = System.IO.Path.Combine(dir, "v10_guide.xml.gz");
                using (var fs = File.Create(v10EpgPath))
                using (var gz = new GZipStream(fs, CompressionLevel.Fastest))
                {
                    var bytes = Encoding.UTF8.GetBytes(v10Xml);
                    gz.Write(bytes, 0, bytes.Length);
                }
                var t1Uri = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test1.ts")).AbsoluteUri;
                var t2Uri = new Uri(System.IO.Path.Combine(AppContext.BaseDirectory, "Example", "Test2.ts")).AbsoluteUri;
                items =
                [
                    new Media("v10-live-1", "İstanbul Spor HD", Kind.Live, t1Uri, "Spor", EpgId: "v10.ch1"),
                    new Media("v10-live-2", "Belgesel TV", Kind.Live, t2Uri, "Belgesel", EpgId: "v10.ch2"),
                    new Media("v10-live-3", "Rehbersiz Haber", Kind.Live, t1Uri, "Haber", EpgId: "v10.missing")
                ];
                RebuildSearchIndex();
                demo = false;
                activeEpgSources = [v10EpgPath];
                await LoadEpgAsync(activeEpgSources, null);
                Go(1);
                OpenEpgTimeline();
                await Task.Delay(250);
                UpdateLayout();

                var winCountEpg = Application.Current.Windows.Count;
                Check(IsEpgGuideOpen && EpgTimelineForTest != null && EpgTimelineForTest.VisibleRowCount == 3 &&
                      EpgTimelineForTest.MatchedWithEpgCount == 2 &&
                      (winCountEpg == 1 || (ActiveEngineKindForTest == PlaybackEngineKind.LibVlc &&
                        Application.Current.Windows.Cast<Window>().All(w => w == this || w.GetType().FullName?.Contains("ForegroundWindow") == true))),
                    $"v10 EPG timeline opened single-window (rows={EpgTimelineForTest?.VisibleRowCount}, matched={EpgTimelineForTest?.MatchedWithEpgCount}, windows={winCountEpg})");
                SaveV10Png("v10_epg_timeline.png");

                var startBefore = EpgTimelineForTest!.WindowStartUtc;
                EpgTimelineForTest.ShiftWindowHours(2);
                Check(EpgTimelineForTest.WindowStartUtc == startBefore.AddHours(2), "v10 EPG timeline shifts +2h");
                EpgTimelineForTest.JumpToNow();

                EpgTimelineForTest.SetSearchForTest("istanbul ozel");
                Check(EpgTimelineForTest.VisibleRowCount == 1, $"v10 EPG Turkish program search filtered cleanly ({EpgTimelineForTest.VisibleRowCount})");
                EpgTimelineForTest.SetSearchForTest("");

                EpgTimelineForTest.SetOnlyWithEpgForTest(true);
                Check(EpgTimelineForTest.VisibleRowCount == 2, $"v10 EPG only-with-guide filter worked ({EpgTimelineForTest.VisibleRowCount})");
                EpgTimelineForTest.SetOnlyWithEpgForTest(false);

                Width = 880;
                Height = 560;
                await Task.Delay(180);
                UpdateLayout();
                SaveV10Png("v10_epg_timeline_narrow.png");

                bool tuned = EpgTimelineForTest.TuneFirstRowForTest();
                await WaitUntil(() => !IsEpgGuideOpen && backend?.State == PlaybackState.Playing, 5000);
                Check(tuned && !IsEpgGuideOpen && backend?.State == PlaybackState.Playing,
                    $"v10 EPG timeline tuned channel directly (tuned={tuned}, open={IsEpgGuideOpen}, state={backend?.State})");

                // 20.4 5-language check for new labels
                bool v10LangOk = true;
                foreach (var lc in new[] { "en", "de", "es", "fr", "tr" })
                {
                    ApplyLanguage(lc, persist: false);
                    if (string.IsNullOrWhiteSpace(StatsHudTitle.Text) ||
                        string.IsNullOrWhiteSpace(StatsHudOptionText.Text) ||
                        string.IsNullOrWhiteSpace(Strings.Get("epg_grid.open_btn")) ||
                        string.IsNullOrWhiteSpace(Strings.Get("pip.enter_tip")))
                        v10LangOk = false;
                }
                Check(v10LangOk, "v10 new feature pack localized across all 5 languages (en/de/es/fr/tr)");

                ResetEpg();
                Width = v10SavedW;
                Height = v10SavedH;
                WindowState = v10SavedState;
            }

            // === 21. v1.1 UX Feedback Pack: Series search, sync card, standard 2:3 covers, separate genre panel, IMDb badges ===
            {
                void SaveV11Png(string fileName)
                {
                    var bmp = new RenderTargetBitmap(Math.Max(1, (int)ActualWidth), Math.Max(1, (int)ActualHeight), 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(this);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    using var fs = File.Create(System.IO.Path.Combine(dir, fileName));
                    enc.Save(fs);
                }

                StopVideo();
                Width = 1360;
                Height = 900;
                WindowState = WindowState.Normal;
                ApplyLanguage("tr", persist: false);

                // 21.1 Search includes Series chip & Series results even on broad query
                items = Demo.Items();
                RebuildSearchIndex();
                demo = true;
                activeSourceConfig = null;
                lastSourceSyncUtc = null;
                UpdateSourceStatusText();
                Go(0);
                await Task.Delay(180);
                Search.Text = "a";
                await Task.Delay(320);
                Redraw(animatePage: false);
                await Task.Delay(180);
                UpdateLayout();
                Check(SearchKindChips.Visibility == Visibility.Visible && SearchKindChips.Children.Count == 4,
                    $"v11 search shows all 4 kind chips (count={SearchKindChips.Children.Count})");
                Check(currentRows.Any(r => r.Media.Kind == Kind.Series),
                    $"v11 search results include Series (seriesRows={currentRows.Count(r => r.Media.Kind == Kind.Series)})");
                SaveV11Png("v11_search_series.png");

                // 21.2 Movies page: separate genre panel, IMDb badges, 2:3 poster aspect
                Go(2);
                await Task.Delay(300);
                UpdateLayout();
                // Scroll slightly down to showcase toolbar, separate genre panel, and IMDb poster cards
                Scroll.ScrollToVerticalOffset(340);
                await Task.Delay(150);
                UpdateLayout();
                SaveV11Png("v11_cinema_genres.png");

                var moviesWithRating = items.Count(m => m.Kind == Kind.Movie && m.HasRating);
                Check(moviesWithRating > 0 && items.Count(m => m.Kind == Kind.Series && m.HasRating) > 0,
                    $"v11 demo catalog exposes IMDb ratings (movies={moviesWithRating})");
                Check(SourceSyncTime.Visibility == Visibility.Visible && SyncNowBtn.Visibility == Visibility.Visible,
                    "v11 rail sync time and button visible");

                // 21.3 Sync card active after loading local M3U source
                var v11M3u = System.IO.Path.Combine(dir, "v11_sync.m3u");
                File.WriteAllText(v11M3u,
                    "#EXTM3U\n" +
                    "#EXTINF:-1 group-title=\"TR DİZİ\" imdb-rating=\"8.5\",Örnek Dizi 1. Sezon 1. Bölüm - Pilot\n" +
                    "http://example.test/vod/ornek_s1b1.mp4\n" +
                    "#EXTINF:-1 group-title=\"Bilim kurgu\" imdb-rating=\"8.7\",Örnek Film\n" +
                    "http://example.test/movie/ornek.mp4\n");
                await LoadSource(new(v11M3u, "", ""), remembered: false);
                await Task.Delay(250);
                UpdateLayout();
                Check(SyncNowBtn.IsEnabled && lastSourceSyncUtc != null && !string.IsNullOrWhiteSpace(SourceSyncTime.Text),
                    $"v11 sync card enabled after source load (enabled={SyncNowBtn.IsEnabled}, text='{SourceSyncTime.Text}')");
                SaveV11Png("v11_rail_sync.png");

                // 21.4 Verify 5-language localization for new v11 keys
                bool v11LangOk = true;
                foreach (var lc in new[] { "en", "de", "es", "fr", "tr" })
                {
                    ApplyLanguage(lc, persist: false);
                    if (string.IsNullOrWhiteSpace(Strings.Get("rail.sync_now")) ||
                        string.IsNullOrWhiteSpace(Strings.Get("cinema.genres_title")) ||
                        string.IsNullOrWhiteSpace(Strings.Get("cinema.sort_rating")) ||
                        string.IsNullOrWhiteSpace(Strings.Get("common.imdb_badge")))
                        v11LangOk = false;
                }
                Check(v11LangOk, "v11 new UX keys localized across all 5 languages (en/de/es/fr/tr)");
                demo = true;
                activeSourceConfig = null;
                lastSourceSyncUtc = null;
                items = Demo.Items();
                m3uSeriesEpisodes = [];
                RebuildSearchIndex();
                UpdateSourceStatusText();
            }

            if (IsMutedForTest) MuteClick(this, new());
            StopVideo();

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
