using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using Reyvu.Core;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class MainWindow
{
    LibVLC? engine;
    LibVLCSharp.Shared.MediaPlayer? player;
    Media? current;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly DispatcherTimer fullscreenPoll = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly FullscreenChromeState chrome = new(TimeSpan.FromSeconds(3));
    readonly PointerMotionTracker pointerTracker = new(thresholdPx: 2);
    LiveReconnectController reconnect = new();
    CancellationTokenSource? reconnectCts;
    List<TrackChoice> audioTracks = [];
    List<TrackChoice> subtitleTracks = [];
    string lastTrackSignature = "";
    DateTime audioPopupClosedUtc = DateTime.MinValue;
    DateTime subtitlePopupClosedUtc = DateTime.MinValue;
    int playbackSessionId;
    long resume;
    bool moving, full, ended, preserveFullscreenSwitch, userPaused, updatingTrackLists;
    bool timelineDragging, soundDragging, testDragging;
    int tick;
    readonly object disposeLock = new();
    Task disposalChain = Task.CompletedTask;
    WindowState previousState = WindowState.Normal;
    ResizeMode previousResizeMode = ResizeMode.CanResize;
    WindowStyle previousStyle = WindowStyle.SingleBorderWindow;
    Rect previousBounds;

    void InitPlaybackHooks()
    {
        fullscreenPoll.Tick += FullscreenPollTick;
        HookSliderDrag(Timeline, v => timelineDragging = v);
        HookSliderDrag(Sound, v => soundDragging = v);
    }

    void HookSliderDrag(Slider slider, Action<bool> setDrag)
    {
        slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => { setDrag(true); SyncFullscreenDragState(); }));
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => { setDrag(false); SyncFullscreenDragState(); }));
        slider.PreviewMouseLeftButtonDown += (_, _) => { setDrag(true); SyncFullscreenDragState(); };
        slider.PreviewMouseLeftButtonUp += (_, _) => { setDrag(false); SyncFullscreenDragState(); };
        slider.LostMouseCapture += (_, _) => { setDrag(false); SyncFullscreenDragState(); };
    }

    bool IsControlDragging =>
        testDragging || timelineDragging || soundDragging ||
        Timeline.IsMouseCaptureWithin || Sound.IsMouseCaptureWithin;

    internal bool IsTrackMenuOpen => AudioPopup.IsOpen || SubtitlePopup.IsOpen;

    void SyncFullscreenDragState()
    {
        if (!full) return;
        if (chrome.SetDragging(IsControlDragging, DateTime.UtcNow))
            ApplyFullscreenChromeVisibility();
    }

    void SyncFullscreenMenuState()
    {
        if (!full) return;
        if (chrome.SetMenuOpen(IsTrackMenuOpen, DateTime.UtcNow))
            ApplyFullscreenChromeVisibility();
    }

    void CloseTrackPopups()
    {
        if (AudioPopup.IsOpen) AudioPopup.IsOpen = false;
        if (SubtitlePopup.IsOpen) SubtitlePopup.IsOpen = false;
        SyncFullscreenMenuState();
    }

    Thickness WindowedPlaybackMargin() =>
        Browse.IsVisible ? new Thickness(292, 68, 0, 0) : new Thickness(0, 68, 0, 0);

    void EnqueuePlayerDisposal(LibVLCSharp.Shared.MediaPlayer oldPlayer)
    {
        lock (disposeLock)
        {
            disposalChain = disposalChain.ContinueWith(_ =>
            {
                try { oldPlayer.Stop(); } catch { }
                try { oldPlayer.Dispose(); } catch { }
            }, TaskScheduler.Default);
        }
    }

    LibVLCSharp.Shared.MediaPlayer EnsurePlayer()
    {
        if (engine == null)
        {
            LibVLCSharp.Shared.Core.Initialize();
            engine = new LibVLC(
                Environment.GetEnvironmentVariable("REYVU_GPU") == "1" ? "--avcodec-hw=any" : "--avcodec-hw=none",
                "--avcodec-threads=1",
                "--no-video-title-show",
                "--no-snapshot-preview",
                "--no-video-on-top",
                "--mouse-hide-timeout=3000");
            timer.Tick += Tick;
        }
        if (player == null)
        {
            player = new(engine)
            {
                EnableHardwareDecoding = Environment.GetEnvironmentVariable("REYVU_GPU") == "1",
                EnableKeyInput = false,
                EnableMouseInput = false,
                AspectRatio = null,
                Scale = 0
            };
            player.EncounteredError += (_, _) =>
            {
                var sid = Volatile.Read(ref playbackSessionId);
                Dispatcher.BeginInvoke(() => OnPlayerFailureEvent(sid, Strings.Get("reconnect.error")));
            };
            player.EndReached += (_, _) =>
            {
                var sid = Volatile.Read(ref playbackSessionId);
                Dispatcher.BeginInvoke(() => OnPlayerEndedEvent(sid));
            };
            player.Playing += (_, _) =>
            {
                var sid = Volatile.Read(ref playbackSessionId);
                Dispatcher.BeginInvoke(() => OnPlayerTracksMaybeChanged(sid));
            };
            player.ESAdded += (_, _) =>
            {
                var sid = Volatile.Read(ref playbackSessionId);
                Dispatcher.BeginInvoke(() => OnPlayerTracksMaybeChanged(sid));
            };
            player.ESDeleted += (_, _) =>
            {
                var sid = Volatile.Read(ref playbackSessionId);
                Dispatcher.BeginInvoke(() => OnPlayerTracksMaybeChanged(sid));
            };
            player.ESSelected += (_, _) =>
            {
                var sid = Volatile.Read(ref playbackSessionId);
                Dispatcher.BeginInvoke(() => OnPlayerTracksMaybeChanged(sid));
            };
            Video.MediaPlayer = player;
        }
        return player;
    }

    void Start(Media m, bool preserveFullscreen = false, bool isReconnectAttempt = false)
    {
        bool keepFull = preserveFullscreen && full;
        bool wasHealthy = reconnect.Phase == ReconnectPhase.Idle;
        bool reuse = !isReconnectAttempt && player != null && wasHealthy;
        StopVideo(
            preserveFullscreen: keepFull,
            keepReconnectState: isReconnectAttempt,
            reusePlayer: reuse,
            forceBackgroundDispose: isReconnectAttempt);
        var sessionId = Volatile.Read(ref playbackSessionId);

        try
        {
            var mp = EnsurePlayer();
            if (Video.MediaPlayer != mp) Video.MediaPlayer = mp;

            current = m;
            ended = false;
            userPaused = false;
            tick = 0;

            var nowUtc = DateTime.UtcNow;
            if (!isReconnectAttempt)
                reconnect.BeginSession(m.Kind, nowUtc);
            else
                reconnect.MarkAttemptStarted(nowUtc);

            resume = m.Kind == Kind.Live ? 0 : db.Position(m.Id);
            vm.NowPlaying = m.Title;
            UpdateNowPlayingSubtitle();
            vm.Status = isReconnectAttempt
                ? reconnect.FormatStatus(nowUtc)
                : (m.Kind == Kind.Live ? Strings.Get("player.connecting") : Strings.Get("player.loading"));
            PauseButton.Content = "Ⅱ";
            bool isLive = m.Kind == Kind.Live;
            Timeline.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            Back10Btn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            Fwd10Btn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            LiveBadge.Visibility = isLive ? Visibility.Visible : Visibility.Collapsed;
            RetryBtn.Visibility = isReconnectAttempt ? Visibility.Visible : Visibility.Collapsed;
            ResetTracksUi();
            UpdatePlayerFavButton();

            if (keepFull)
            {
                Grid.SetColumn(Playback, 0);
                Grid.SetColumnSpan(Playback, 2);
                Playback.Margin = new Thickness(0);
                Playback.Background = Brushes.Black;
                Playback.Visibility = Visibility.Visible;
                chrome.NotifyActivity(nowUtc);
                ApplyFullscreenChromeVisibility();
            }
            else
            {
                bool side = Browse.IsVisible;
                Grid.SetColumn(Playback, 1);
                Grid.SetColumnSpan(Playback, 1);
                Playback.Background = Paint("#0E1013");
                Playback.Margin = WindowedPlaybackMargin();
                Playback.Visibility = Visibility.Visible;
                if (!side) Scroll.Visibility = Visibility.Hidden;
                DetailsScroll.Visibility = Visibility.Hidden;
            }

            using var media = new LibVLCSharp.Shared.Media(engine!, new Uri(m.Url));
            media.AddOption(":network-caching=1000");
            if (!mp.Play(media)) throw new InvalidOperationException("LibVLC play returned false.");
            mp.Volume = (int)Sound.Value;
            mp.AspectRatio = null;
            mp.Scale = 0;
            MuteBtn.Content = "\uE767";
            timer.Start();
            RefreshPlayingIndicators();
            _ = sessionId;
        }
        catch
        {
            if (isReconnectAttempt && m.Kind == Kind.Live && !userPaused)
            {
                current = m;
                ScheduleLiveReconnect(Strings.Get("reconnect.failed"));
                return;
            }
            StopVideo();
            if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
                MessageBox.Show(this, Strings.Get("player.init_failed_msg"), "Reyvu");
        }
    }

    void UpdateNowPlayingSubtitle()
    {
        if (current == null) return;
        if (current.Kind == Kind.Live && !demo && epgGuide.HasData)
        {
            var nn = epgGuide.GetNowNext(current, DateTimeOffset.UtcNow);
            if (nn.Now is not null)
            {
                var line = $"{EpgGuide.FormatRange(nn.Now)}  ·  {nn.Now.Title}";
                if (nn.Next is not null)
                    line += $"   ·   {Strings.Format("live.next_short", EpgGuide.FormatTime(nn.Next.StartUtc), nn.Next.Title)}";
                vm.NowPlayingSub = line;
                return;
            }
        }
        vm.NowPlayingSub = current.Caption;
    }

    void OnPlayerTracksMaybeChanged(int sessionId)
    {
        if (sessionId != playbackSessionId || player == null || current == null) return;
        RefreshTracks();
    }

    void OnPlayerFailureEvent(int sessionId, string reason)
    {
        if (sessionId != playbackSessionId || current == null) return;
        if (current.Kind == Kind.Live && !userPaused)
        {
            ScheduleLiveReconnect(reason);
        }
        else
        {
            vm.Status = Strings.Get("player.open_failed");
            RetryBtn.Visibility = Visibility.Visible;
            timer.Stop();
        }
    }

    void OnPlayerEndedEvent(int sessionId)
    {
        if (sessionId != Volatile.Read(ref playbackSessionId) || current == null) return;
        if (player != null && player.State is VLCState.Opening or VLCState.Buffering or VLCState.Playing)
            return;
        if (current.Kind == Kind.Live && !userPaused)
        {
            ScheduleLiveReconnect(Strings.Get("reconnect.disconnected"));
        }
        else if (current.Kind != Kind.Live)
        {
            HandleVodEnded();
        }
    }

    void HandleVodEnded()
    {
        if (current == null) return;
        ended = true;
        db.Record(current.Id, 0, Math.Max(0, player?.Length ?? 0));
        vm.Status = Strings.Get("player.ended");
        PauseButton.Content = "↻";
        RetryBtn.Visibility = Visibility.Collapsed;
        timer.Stop();
    }

    void ScheduleLiveReconnect(string reason)
    {
        if (current == null || current.Kind != Kind.Live || userPaused) return;
        var target = current;
        var sessionId = playbackSessionId;
        var nowUtc = DateTime.UtcNow;

        if (!reconnect.TryScheduleReconnect(reason, nowUtc, out var delay, out _))
        {
            if (reconnect.Phase == ReconnectPhase.Exhausted)
            {
                vm.Status = reconnect.FormatStatus(nowUtc);
                RetryBtn.Visibility = Visibility.Visible;
                timer.Stop();
            }
            return;
        }

        CancelPendingReconnectTimer();
        RetryBtn.Visibility = Visibility.Visible;
        vm.Status = reconnect.FormatStatus(nowUtc);
        if (!timer.IsEnabled) timer.Start();

        reconnectCts = new CancellationTokenSource();
        var ct = reconnectCts.Token;
        _ = RunReconnectDelayAsync(target, sessionId, delay, ct);
    }

    async Task RunReconnectDelayAsync(Media target, int sessionId, TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await Task.Delay(delay, ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (ct.IsCancellationRequested || sessionId != playbackSessionId || current == null || current.Id != target.Id || userPaused)
            return;

        Start(target, preserveFullscreen: full, isReconnectAttempt: true);
    }

    void CancelPendingReconnectTimer()
    {
        try { reconnectCts?.Cancel(); } catch { }
        reconnectCts?.Dispose();
        reconnectCts = null;
    }

    long ReadProgressCounter()
    {
        try
        {
            using var m = player?.Media;
            if (m == null) return 0;
            var st = m.Statistics;
            return Math.Max(0L, st.DecodedVideo) + Math.Max(0L, st.DecodedAudio) + Math.Max(0L, st.DemuxReadBytes);
        }
        catch
        {
            return 0;
        }
    }

    void Tick(object? sender, EventArgs args)
    {
        if (current == null) return;
        var nowUtc = DateTime.UtcNow;

        if (reconnect.Phase == ReconnectPhase.WaitingRetry)
        {
            vm.Status = reconnect.FormatStatus(nowUtc);
            RetryBtn.Visibility = Visibility.Visible;
            return;
        }
        if (reconnect.Phase == ReconnectPhase.Exhausted)
        {
            vm.Status = reconnect.FormatStatus(nowUtc);
            RetryBtn.Visibility = Visibility.Visible;
            timer.Stop();
            return;
        }

        if (player == null) return;
        var state = player.State;

        if (state == VLCState.Error)
        {
            OnPlayerFailureEvent(playbackSessionId, Strings.Get("reconnect.error"));
            return;
        }
        if (state == VLCState.Ended)
        {
            OnPlayerEndedEvent(playbackSessionId);
            return;
        }
        if (state == VLCState.Paused)
        {
            PauseButton.Content = "▶";
            if (current.Kind == Kind.Live)
                vm.Status = Strings.Get("player.paused");
            return;
        }

        if (state is VLCState.Opening or VLCState.Buffering)
        {
            if (current.Kind == Kind.Live && !userPaused)
            {
                if (reconnect.ShouldTriggerFreeze(nowUtc, isPlayingOrBuffering: true))
                {
                    ScheduleLiveReconnect(Strings.Get("reconnect.timeout"));
                    return;
                }
                if (reconnect.Phase == ReconnectPhase.Reconnecting)
                    vm.Status = reconnect.FormatStatus(nowUtc);
            }
            return;
        }

        if (state != VLCState.Playing) return;

        var len = player.Length;
        if (resume > 0 && player.IsSeekable && len > 0)
        {
            if (resume < len - 1500) player.Time = resume;
            resume = 0;
        }

        long pos = Math.Max(0, player.Time);
        if (current.Kind == Kind.Live && !userPaused)
        {
            long progressCounter = ReadProgressCounter();
            reconnect.ReportProgress(pos, progressCounter, nowUtc);
            if (reconnect.ShouldTriggerFreeze(nowUtc, isPlayingOrBuffering: true))
            {
                ScheduleLiveReconnect(Strings.Get("reconnect.frozen"));
                return;
            }
            if (reconnect.Phase == ReconnectPhase.Idle)
                RetryBtn.Visibility = Visibility.Collapsed;
        }

        if (tick++ % 12 == 0) Record();
        if (tick % 3 == 0) RefreshTracks();
        if (tick % 25 == 0) UpdateNowPlayingSubtitle();

        moving = true;
        Timeline.Value = len > 0 ? 1000d * pos / len : 0;
        moving = false;
        PauseButton.Content = "Ⅱ";
        vm.Status = current.Kind == Kind.Live
            ? Strings.Get("player.playing_live")
            : $"{TimeSpan.FromMilliseconds(pos):hh\\:mm\\:ss}   /   {TimeSpan.FromMilliseconds(Math.Max(0, len)):hh\\:mm\\:ss}";
    }

    void ResetTracksUi()
    {
        CloseTrackPopups();
        audioTracks = [];
        subtitleTracks = [new TrackChoice(-1, Strings.Get("player.off"), IsDisabled: true)];
        lastTrackSignature = "";

        updatingTrackLists = true;
        AudioTrackList.ItemsSource = audioTracks;
        AudioTrackList.SelectedIndex = -1;
        SubtitleTrackList.ItemsSource = subtitleTracks;
        SubtitleTrackList.SelectedIndex = 0;
        updatingTrackLists = false;

        AudioTrackBtn.Content = Strings.Get("player.audio");
        AudioTrackBtn.IsEnabled = false;
        AudioTrackBtn.ToolTip = Strings.Get("player.audio_none_tip");
        SubtitleTrackBtn.Content = Strings.Get("player.subtitle");
        SubtitleTrackBtn.IsEnabled = false;
        SubtitleTrackBtn.ToolTip = Strings.Get("player.subtitle_none_tip");
    }

    internal void RefreshTracks(bool force = false)
    {
        if (player == null || current == null) return;

        Dictionary<int, (string? Lang, string? Desc)> metaById = [];
        try
        {
            using var activeMedia = player.Media;
            var mTracks = activeMedia?.Tracks;
            if (mTracks != null)
            {
                foreach (var mt in mTracks)
                {
                    if (mt.TrackType is TrackType.Audio or TrackType.Text)
                        metaById[mt.Id] = (mt.Language, mt.Description);
                }
            }
        }
        catch { }

        var rawAudio = new List<RawTrackInfo>();
        try
        {
            var descs = player.AudioTrackDescription;
            if (descs != null)
            {
                foreach (var d in descs)
                {
                    metaById.TryGetValue(d.Id, out var meta);
                    rawAudio.Add(new RawTrackInfo(d.Id, d.Name, meta.Lang, meta.Desc));
                }
            }
        }
        catch { }

        var rawSubs = new List<RawTrackInfo>();
        try
        {
            var descs = player.SpuDescription;
            if (descs != null)
            {
                foreach (var d in descs)
                {
                    metaById.TryGetValue(d.Id, out var meta);
                    rawSubs.Add(new RawTrackInfo(d.Id, d.Name, meta.Lang, meta.Desc));
                }
            }
        }
        catch { }

        var builtAudio = TrackFormatting.BuildAudioTracks(rawAudio);
        var builtSubs = TrackFormatting.BuildSubtitleTracks(rawSubs);
        int curAudio = -1, curSub = -1;
        try { curAudio = player.AudioTrack; } catch { }
        try { curSub = player.Spu; } catch { }

        var sig = $"A:{curAudio}:{string.Join("|", builtAudio.Select(t => $"{t.Id}={t.Label}"))}#S:{curSub}:{string.Join("|", builtSubs.Select(t => $"{t.Id}={t.Label}"))}";
        if (!force && sig == lastTrackSignature) return;
        lastTrackSignature = sig;

        audioTracks = builtAudio;
        subtitleTracks = builtSubs;

        updatingTrackLists = true;
        AudioTrackList.ItemsSource = audioTracks;
        AudioTrackList.SelectedItem = audioTracks.FirstOrDefault(t => t.Id == curAudio);
        SubtitleTrackList.ItemsSource = subtitleTracks;
        SubtitleTrackList.SelectedItem = subtitleTracks.FirstOrDefault(t => t.Id == curSub) ?? subtitleTracks.FirstOrDefault(t => t.IsDisabled);
        updatingTrackLists = false;

        AudioTrackBtn.IsEnabled = audioTracks.Count > 0;
        var activeAudioLabel = audioTracks.FirstOrDefault(t => t.Id == curAudio)?.Label;
        AudioTrackBtn.Content = audioTracks.Count > 1 ? Strings.Format("player.audio_count", audioTracks.Count) : Strings.Get("player.audio");
        AudioTrackBtn.ToolTip = activeAudioLabel != null ? Strings.Format("player.audio_active_tip", activeAudioLabel) : Strings.Get("player.audio_tip");

        int realSubCount = subtitleTracks.Count(t => !t.IsDisabled);
        SubtitleTrackBtn.IsEnabled = realSubCount > 0;
        var activeSubLabel = subtitleTracks.FirstOrDefault(t => t.Id == curSub)?.Label ?? Strings.Get("player.off");
        SubtitleTrackBtn.Content = realSubCount > 0 && curSub >= 0 ? Strings.Get("player.subtitle_active") : Strings.Get("player.subtitle");
        SubtitleTrackBtn.ToolTip = realSubCount > 0 ? Strings.Format("player.subtitle_active_tip", activeSubLabel) : Strings.Get("player.subtitle_none_tip");
    }

    void AudioTrackBtnClick(object s, RoutedEventArgs e)
    {
        if (SubtitlePopup.IsOpen) SubtitlePopup.IsOpen = false;
        if ((DateTime.UtcNow - audioPopupClosedUtc).TotalMilliseconds < 180) return;
        RefreshTracks(force: true);
        AudioPopup.IsOpen = !AudioPopup.IsOpen;
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
    }

    void SubtitleTrackBtnClick(object s, RoutedEventArgs e)
    {
        if (AudioPopup.IsOpen) AudioPopup.IsOpen = false;
        if ((DateTime.UtcNow - subtitlePopupClosedUtc).TotalMilliseconds < 180) return;
        RefreshTracks(force: true);
        SubtitlePopup.IsOpen = !SubtitlePopup.IsOpen;
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
    }

    void TrackPopupStateChanged(object? sender, EventArgs e)
    {
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
    }

    void AudioPopupClosed(object? sender, EventArgs e)
    {
        audioPopupClosedUtc = DateTime.UtcNow;
        SyncFullscreenMenuState();
    }

    void SubtitlePopupClosed(object? sender, EventArgs e)
    {
        subtitlePopupClosedUtc = DateTime.UtcNow;
        SyncFullscreenMenuState();
    }

    void AudioTrackSelected(object sender, SelectionChangedEventArgs e)
    {
        if (updatingTrackLists || AudioTrackList.SelectedItem is not TrackChoice choice) return;
        SelectAudioTrack(choice.Id);
    }

    void SubtitleTrackSelected(object sender, SelectionChangedEventArgs e)
    {
        if (updatingTrackLists || SubtitleTrackList.SelectedItem is not TrackChoice choice) return;
        SelectSubtitleTrack(choice.Id);
    }

    internal bool SelectAudioTrack(int trackId)
    {
        if (player == null) return false;
        bool ok = false;
        try { ok = player.SetAudioTrack(trackId); } catch { }
        AudioPopup.IsOpen = false;
        RefreshTracks(force: true);
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
        return ok;
    }

    internal bool SelectSubtitleTrack(int trackId)
    {
        if (player == null) return false;
        bool ok = false;
        try { ok = player.SetSpu(trackId); } catch { }
        SubtitlePopup.IsOpen = false;
        RefreshTracks(force: true);
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
        return ok;
    }

    void Record()
    {
        if (current != null && player != null && !ended && player.Time >= 0 && resume == 0)
        {
            if (current.SeriesId.Length > 0) db.Record(current.SeriesId, 0);
            db.Record(current.Id, current.Kind == Kind.Live ? 0 : player.Time, current.Kind == Kind.Live ? 0 : Math.Max(0, player.Length));
        }
    }

    void StopVideo(
        bool preserveFullscreen = false,
        bool keepReconnectState = false,
        bool reusePlayer = false,
        bool synchronousDispose = false,
        bool forceBackgroundDispose = false)
    {
        Interlocked.Increment(ref playbackSessionId);
        CancelPendingReconnectTimer();
        bool wasReconnecting = reconnect.Phase != ReconnectPhase.Idle;
        if (!keepReconnectState)
        {
            reconnect.Cancel();
            userPaused = false;
        }
        CloseTrackPopups();

        if (current == null)
        {
            if (synchronousDispose && player != null)
            {
                var old = player;
                player = null;
                Video.MediaPlayer = null;
                try { old.Stop(); } catch { }
                try { old.Dispose(); } catch { }
            }
            return;
        }
        if (full && !preserveFullscreen) Fullscreen();
        timer.Stop();
        Record();
        current = null;

        if (!reusePlayer && player != null)
        {
            if (synchronousDispose)
            {
                var oldPlayer = player;
                player = null;
                Video.MediaPlayer = null;
                try { oldPlayer.Stop(); } catch { }
                try { oldPlayer.Dispose(); } catch { }
            }
            else if (forceBackgroundDispose || wasReconnecting)
            {
                var oldPlayer = player;
                player = null;
                Video.MediaPlayer = null;
                EnqueuePlayerDisposal(oldPlayer);
            }
            else
            {
                try { player.Stop(); } catch { }
            }
        }

        RetryBtn.Visibility = Visibility.Collapsed;
        ResetTracksUi();
        if (!preserveFullscreen)
        {
            Playback.Visibility = Visibility.Collapsed;
            DetailsScroll.Visibility = Visibility.Visible;
            if (!Browse.IsVisible) Scroll.Visibility = Visibility.Visible;
        }
        RefreshPlayingIndicators();
    }

    void StopClick(object s, RoutedEventArgs e)
    {
        StopVideo();
        if (!Browse.IsVisible) Redraw();
        else if (SelectedBrowseMedia() is Media m) Preview(m);
    }

    void RetryClick(object s, RoutedEventArgs e)
    {
        if (current == null) return;
        CancelPendingReconnectTimer();
        var target = current;
        if (target.Kind == Kind.Live)
        {
            reconnect.BeginManualRetry(DateTime.UtcNow);
            Start(target, preserveFullscreen: full, isReconnectAttempt: true);
        }
        else
        {
            Start(target, preserveFullscreen: full, isReconnectAttempt: false);
        }
        WakeFullscreenChrome();
    }

    void PauseClick(object s, RoutedEventArgs e)
    {
        if (ended && current != null)
        {
            Start(current, preserveFullscreen: full);
        }
        else if (player != null)
        {
            bool willPause = player.State == VLCState.Playing;
            userPaused = willPause;
            reconnect.SetUserPaused(userPaused, DateTime.UtcNow);
            if (userPaused)
            {
                CancelPendingReconnectTimer();
                RetryBtn.Visibility = Visibility.Collapsed;
            }
            player.Pause();
        }
        WakeFullscreenChrome();
    }

    void SeekBy(long deltaMs)
    {
        if (player?.IsSeekable == true)
        {
            long target = Math.Max(0, player.Time + deltaMs);
            if (player.Length > 0) target = Math.Min(player.Length - 500, target);
            player.Time = Math.Max(0, target);
        }
        WakeFullscreenChrome();
    }

    void SeekBackClick(object s, RoutedEventArgs e) => SeekBy(-10000);
    void SeekFwdClick(object s, RoutedEventArgs e) => SeekBy(10000);

    void SoundChange(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (player != null)
        {
            player.Volume = (int)e.NewValue;
            if (player.Volume > 0 && player.Mute)
            {
                player.Mute = false;
                MuteBtn.Content = "\uE767";
            }
        }
        WakeFullscreenChrome();
    }

    void MuteClick(object s, RoutedEventArgs e)
    {
        if (player != null)
        {
            player.Mute = !player.Mute;
            MuteBtn.Content = player.Mute ? "\uE74F" : "\uE767";
        }
        WakeFullscreenChrome();
    }

    void Scrub(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!moving && player?.IsSeekable == true)
            player.Position = (float)(e.NewValue / 1000);
    }

    void PlayerFavClick(object s, RoutedEventArgs e)
    {
        if (current == null) return;
        string targetId = current.SeriesId.Length > 0 ? current.SeriesId : current.Id;
        db.Toggle(targetId);
        UpdatePlayerFavButton();
        WakeFullscreenChrome();
    }

    void UpdatePlayerFavButton()
    {
        if (current == null) return;
        string targetId = current.SeriesId.Length > 0 ? current.SeriesId : current.Id;
        bool saved = db.Ids(true).Contains(targetId);
        PlayerFavBtn.Content = saved ? Strings.Get("common.list_short_saved") : Strings.Get("common.list_short");
    }

    void FullClick(object s, RoutedEventArgs e) => Fullscreen();

    void PlaybackMouseMove(object s, MouseEventArgs e)
    {
        if (!full) return;
        if (TryGetCursorPosInWindow(out int x, out int y) && pointerTracker.Update(x, y))
            NotifyFullscreenPointerMoved(x, y);
    }

    void FullscreenPollTick(object? sender, EventArgs e)
    {
        if (!full) return;
        var now = DateTime.UtcNow;
        if (chrome.SetDragging(IsControlDragging, now))
            ApplyFullscreenChromeVisibility();
        if (chrome.SetMenuOpen(IsTrackMenuOpen, now))
            ApplyFullscreenChromeVisibility();

        if (TryGetCursorPosInWindow(out int x, out int y) && pointerTracker.Update(x, y))
            NotifyFullscreenPointerMoved(x, y);

        if (chrome.Evaluate(now))
            ApplyFullscreenChromeVisibility();
    }

    internal void NotifyFullscreenPointerMoved(int x, int y)
    {
        if (!full) return;
        if (chrome.NotifyActivity(DateTime.UtcNow))
            ApplyFullscreenChromeVisibility();
    }

    internal void WakeFullscreenChrome()
    {
        if (!full) return;
        if (chrome.NotifyActivity(DateTime.UtcNow))
            ApplyFullscreenChromeVisibility();
    }

    internal void SetFullscreenDragStateForTest(bool dragging)
    {
        testDragging = dragging;
        SyncFullscreenDragState();
    }

    internal void SetReconnectPolicyForTest(LiveReconnectController controller) => reconnect = controller;
    internal ReconnectPhase ReconnectPhaseForTest => reconnect.Phase;
    internal int ReconnectAttemptForTest => reconnect.Attempt;
    internal IReadOnlyList<TrackChoice> AudioTracksForTest => audioTracks;
    internal IReadOnlyList<TrackChoice> SubtitleTracksForTest => subtitleTracks;
    internal int ActiveAudioTrackIdForTest => player?.AudioTrack ?? -1;
    internal int ActiveSubtitleTrackIdForTest => player?.Spu ?? -1;

    internal bool IsFullscreenActive => full;
    internal bool IsFullscreenChromeVisible =>
        PlayerTitle.Visibility == Visibility.Visible && PlayerControls.Visibility == Visibility.Visible;

    void ApplyFullscreenChromeVisibility()
    {
        bool show = !full || chrome.ChromeVisible;
        PlayerTitle.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        PlayerControls.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Video.Margin = new Thickness(0);
        Playback.Margin = full ? new Thickness(0) : WindowedPlaybackMargin();
        Playback.Cursor = full && !show ? Cursors.None : null;
    }

    void Fullscreen()
    {
        if (!full && current == null) return;
        CloseTrackPopups();
        full = !full;
        if (full)
        {
            previousState = WindowState;
            previousResizeMode = ResizeMode;
            previousStyle = WindowStyle;
            previousBounds = WindowState == WindowState.Maximized
                ? RestoreBounds
                : new Rect(Left, Top, Width, Height);

            Rail.Visibility = Visibility.Collapsed;
            Work.Visibility = Visibility.Collapsed;
            Grid.SetColumn(Playback, 0);
            Grid.SetColumnSpan(Playback, 2);
            Playback.Margin = new Thickness(0);
            Playback.Background = Brushes.Black;
            Full.Content = Strings.Get("player.windowed");

            if (WindowState == WindowState.Maximized)
                WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            EnsureCoversFullMonitor();

            if (player != null)
            {
                player.AspectRatio = null;
                player.Scale = 0;
            }

            pointerTracker.Reset();
            if (GetCursorPos(out var pt))
                pointerTracker.Seed(pt.X, pt.Y);
            timelineDragging = soundDragging = testDragging = false;
            chrome.EnterFullscreen(DateTime.UtcNow);
            ApplyFullscreenChromeVisibility();
            fullscreenPoll.Start();
            Activate();
        }
        else
        {
            fullscreenPoll.Stop();
            timelineDragging = soundDragging = testDragging = false;
            pointerTracker.Reset();
            chrome.ExitFullscreen();

            WindowState = WindowState.Normal;
            ResizeMode = previousResizeMode;
            WindowStyle = previousStyle;
            if (previousState == WindowState.Maximized)
            {
                WindowState = WindowState.Maximized;
            }
            else
            {
                if (previousBounds.Width > 0 && previousBounds.Height > 0)
                {
                    Left = previousBounds.Left;
                    Top = previousBounds.Top;
                    Width = previousBounds.Width;
                    Height = previousBounds.Height;
                }
                WindowState = previousState;
            }

            Rail.Visibility = Visibility.Visible;
            Work.Visibility = Visibility.Visible;
            Grid.SetColumn(Playback, 1);
            Grid.SetColumnSpan(Playback, 1);
            Playback.Background = Paint("#0E1013");
            Full.Content = Strings.Get("player.fullscreen");
            ApplyFullscreenChromeVisibility();
        }
    }

    void EnsureCoversFullMonitor()
    {
        UpdateLayout();
        var (winRect, monRect, _) = GetWindowMonitorMetrics();
        if (monRect.Width <= 0 || monRect.Height <= 0) return;
        if (winRect.Left <= monRect.Left && winRect.Top <= monRect.Top &&
            winRect.Right >= monRect.Right && winRect.Bottom >= monRect.Bottom)
            return;

        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget == null) return;
        var m = source.CompositionTarget.TransformFromDevice;
        var topLeft = m.Transform(new Point(monRect.Left, monRect.Top));
        var bottomRight = m.Transform(new Point(monRect.Right, monRect.Bottom));
        WindowState = WindowState.Normal;
        Left = topLeft.X;
        Top = topLeft.Y;
        Width = bottomRight.X - topLeft.X;
        Height = bottomRight.Y - topLeft.Y;
    }

    internal (Rect WindowRect, Rect MonitorRect, Rect WorkRect) GetWindowMonitorMetrics()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return (Rect.Empty, Rect.Empty, Rect.Empty);
        GetWindowRect(hwnd, out var wr);
        var mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (mon == IntPtr.Zero || !GetMonitorInfo(mon, ref mi))
            return (ToRect(wr), Rect.Empty, Rect.Empty);
        return (ToRect(wr), ToRect(mi.rcMonitor), ToRect(mi.rcWork));
    }

    bool TryGetCursorPosInWindow(out int x, out int y)
    {
        x = y = 0;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !GetCursorPos(out var pt) || !GetWindowRect(hwnd, out var wr))
            return false;
        if (pt.X < wr.Left || pt.X > wr.Right || pt.Y < wr.Top || pt.Y > wr.Bottom)
            return false;
        x = pt.X;
        y = pt.Y;
        return true;
    }

    void SwitchLiveChannel(int delta)
    {
        if (current == null || current.Kind != Kind.Live || Rows.Items.Count == 0) return;
        int next = (Rows.SelectedIndex + delta + Rows.Items.Count) % Rows.Items.Count;
        preserveFullscreenSwitch = full;
        try
        {
            Rows.SelectedIndex = next;
            if (!full && Rows.SelectedItem != null)
                Rows.ScrollIntoView(Rows.SelectedItem);
        }
        finally
        {
            preserveFullscreenSwitch = false;
        }
    }

    void Keys(object s, KeyEventArgs e)
    {
        bool typingInInput = Search.IsKeyboardFocused || ChannelSearch.IsKeyboardFocused;
        if (e.Key == Key.Escape)
        {
            if (IsTrackMenuOpen) CloseTrackPopups();
            else if (full) Fullscreen();
            else if (current != null) StopClick(this, e);
            else if (Search.Text.Length > 0) { Search.Clear(); Keyboard.ClearFocus(); }
            else if (ChannelSearch.IsKeyboardFocused && ChannelSearch.Text.Length > 0) { ChannelSearch.Clear(); Keyboard.ClearFocus(); }
            else if (tab != 0) Go(0);
            e.Handled = true;
            return;
        }
        if ((e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control) ||
            (!typingInInput && Keyboard.Modifiers == ModifierKeys.None && (e.Key == Key.OemQuestion || e.Key == Key.Divide)))
        {
            if (full) Fullscreen();
            Search.Focus();
            Search.SelectAll();
            e.Handled = true;
            return;
        }
        if (typingInInput) return;
        if (e.Key == Key.Enter && Rows.IsKeyboardFocusWithin && SelectedBrowseMedia() is Media selected)
        {
            Open(selected);
            e.Handled = true;
            return;
        }
        if (current == null) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Space: PauseClick(this, e); break;
            case Key.F: Fullscreen(); break;
            case Key.M: MuteClick(this, e); break;
            case Key.Left: SeekBy(-10000); break;
            case Key.Right: SeekBy(10000); break;
            case Key.Up: SwitchLiveChannel(-1); break;
            case Key.Down: SwitchLiveChannel(1); break;
            default: e.Handled = false; break;
        }
    }

    void Shutdown(object? s, System.ComponentModel.CancelEventArgs e)
    {
        version++;
        epgVersion++;
        load?.Cancel();
        try { epgLoad?.Cancel(); } catch { }
        epgUiTimer.Stop();
        channelSearchDebounce.Stop();
        fullscreenPoll.Stop();
        StopVideo(synchronousDispose: true);
        Task drain;
        lock (disposeLock) { drain = disposalChain; }
        try { drain.Wait(3000); } catch { }
        engine?.Dispose();
        db.Dispose();
    }

    static Rect ToRect(RECT r) => new(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top));

    const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
}
