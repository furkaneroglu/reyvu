using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Reyvu.Core;
using Reyvu.Playback;
using Reyvu.UI;
using Media = Reyvu.Core.Media;

namespace Reyvu;

public partial class MainWindow
{
    IPlaybackBackend? backend;
    readonly MpvVideoHost MpvVideo = new() { Visibility = Visibility.Collapsed, Background = Brushes.Black };
    PlaybackEngineKind activeEngineKind = PlaybackEngineKind.LibVlc;
    bool backendTimerHooked;
    bool usedFallbackEngine;
    string? engineFallbackReason;
    int lastActiveAudioId = -1;
    int lastActiveSubtitleId = -1;
    Media? current;
    Media? previousLiveChannel;
    string? currentAspectRatio;
    float currentPlaybackSpeed = 1.0f;
    DateTime? sleepDeadlineUtc;
    static readonly (string? Value, string LabelKey)[] AspectOptions =
    [
        (null, "player.aspect_auto"),
        ("16:9", "16:9"),
        ("4:3", "4:3"),
        ("21:9", "21:9"),
        ("fill", "player.aspect_fill")
    ];
    static readonly float[] SpeedOptions = [0.5f, 0.75f, 1.0f, 1.25f, 1.5f, 2.0f];
    static readonly int[] SleepMinutesOptions = [0, 15, 30, 60, 90];
    int aspectIndex;
    int speedIndex = 2;
    int sleepIndex;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly DispatcherTimer fullscreenPoll = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly DispatcherTimer volumeOsdTimer = new() { Interval = TimeSpan.FromMilliseconds(1100) };
    readonly DispatcherTimer motionWatchdogTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly MotionPerformanceController motionControl = new();
    string lastMonitorDevice = "";
    int lastMonitorHz;
    double lastMonitorExactHz;
    MotionQualityTier? lastAppliedMotionTier;
    bool lastAppliedMotionActive;
    VideoEnhancementSettings videoEnhancements = new();
    DisplayHdrStatus lastMonitorHdrStatus = DisplayHdrStatus.Unsupported;
    VideoEnhancementPlan? lastAppliedEnhancementPlan;
    bool updatingEnhancementUi;
    Grid? fullscreenOverlayHost;
    Border? fullscreenVolumeOsd;
    TextBlock? fullscreenVolumeText;
    ContentPresenter? fullscreenVolumeIcon;
    bool controlsInFullscreenOverlay;
    bool wndProcHooked;
    const int WM_MOUSEWHEEL = 0x020A;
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
    bool moving, full, ended, preserveFullscreenSwitch, userPaused, updatingTrackLists, isMuted, updatingVolume;
    bool timelineDragging, soundDragging, testDragging;
    bool miniPlayer, statsHudVisible;
    int tick;
    long cachedVodLengthMs;
    readonly object disposeLock = new();
    Task disposalChain = Task.CompletedTask;
    WindowState previousState = WindowState.Normal;
    ResizeMode previousResizeMode = ResizeMode.CanResize;
    WindowStyle previousStyle = WindowStyle.SingleBorderWindow;
    Rect previousBounds;

    void InitPlaybackHooks()
    {
        if (!VideoSurface.Children.Contains(MpvVideo))
            VideoSurface.Children.Insert(0, MpvVideo);
        fullscreenPoll.Tick += FullscreenPollTick;
        motionWatchdogTimer.Tick += MotionWatchdogTick;
        LocationChanged += (_, _) => RefreshMonitorDisplayTarget();
        SizeChanged += (_, _) => RefreshMonitorDisplayTarget();
        StateChanged += (_, _) => RefreshMonitorDisplayTarget();
        DpiChanged += (_, _) => RefreshMonitorDisplayTarget();
        if (Environment.GetEnvironmentVariable("REYVU_MOTION") == "1")
            motionControl.SetUserEnabled(true, DateTime.UtcNow);
        volumeOsdTimer.Tick += (_, _) =>
        {
            volumeOsdTimer.Stop();
            if (fullscreenVolumeOsd != null) fullscreenVolumeOsd.Visibility = Visibility.Collapsed;
        };
        SourceInitialized += (_, _) =>
        {
            if (wndProcHooked) return;
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero && HwndSource.FromHwnd(hwnd) is { } src)
            {
                src.AddHook(PlaybackWndProc);
                wndProcHooked = true;
            }
        };
        HookSliderDrag(Timeline, v =>
        {
            bool wasDragging = timelineDragging;
            timelineDragging = v;
            if (wasDragging && !v) CommitTimelineSeek();
        }, onMouseUp: CommitTimelineSeek);
        HookSliderDrag(Sound, v => soundDragging = v);
        PlayerSettingsBtn.Content = Icons.Create(IconKind.Sliders, 15, Paint("#DCE0EA"));

        // Load persisted volume & mute state outside isolated smoke tests
        if (Environment.GetEnvironmentVariable("REYVU_TEST") == null)
        {
            updatingVolume = true;
            if (double.TryParse(db.GetSetting("volume"), out var savedVol))
                Sound.Value = Math.Clamp(savedVol, 0, 100);
            isMuted = db.GetSetting("muted") == "1";
            updatingVolume = false;
        }
        UpdateVolumeIcon();
        UpdateAspectUi();
        UpdateSpeedUi();
        UpdateSleepUi();
        UpdatePlayerEnhancementsUi();
        UpdateStatsHudUiLabels();
        UpdateEnhancementActiveBadges();
        SetPauseIcon(PauseIconState.Pause);
    }

    void UpdateAspectUi()
    {
        if (AspectLabel == null) return;
        var opt = AspectOptions[Math.Clamp(aspectIndex, 0, AspectOptions.Length - 1)];
        AspectLabel.Text = opt.Value is null or "fill" ? Strings.Get(opt.LabelKey) : opt.Value;
        AspectBtn.ToolTip = Strings.Get("player.aspect_tip");
    }

    void UpdateSpeedUi()
    {
        if (SpeedLabel == null) return;
        SpeedLabel.Text = currentPlaybackSpeed.ToString("0.##", CultureInfo.InvariantCulture) + "×";
        SpeedBtn.ToolTip = Strings.Get("player.speed_tip");
    }

    void UpdateSleepUi()
    {
        if (SleepLabel == null) return;
        SleepOptionLabel.Text = Strings.Get("player.sleep_tip");
        if (sleepDeadlineUtc is DateTime dl)
        {
            int rem = Math.Max(1, (int)Math.Ceiling((dl - DateTime.UtcNow).TotalMinutes));
            SleepLabel.Text = Strings.Format("player.sleep_min_fmt", rem);
            SleepLabel.Visibility = Visibility.Visible;
            SleepBtn.ToolTip = Strings.Format("player.sleep_active_fmt", rem);
            SleepIconHost.Content = Icons.Create(IconKind.Moon, 14, Theme.Amber);
        }
        else
        {
            SleepLabel.Text = "";
            SleepLabel.Visibility = Visibility.Collapsed;
            SleepBtn.ToolTip = Strings.Get("player.sleep_tip");
            SleepIconHost.Content = Icons.Create(IconKind.Moon, 14, Paint("#DCE0EA"));
        }
    }

    void ApplyAspectToPlayer()
    {
        if (backend == null) return;
        var opt = AspectOptions[Math.Clamp(aspectIndex, 0, AspectOptions.Length - 1)];
        currentAspectRatio = opt.Value;
        backend.SetAspect(opt.Value, VideoSurface.ActualWidth, VideoSurface.ActualHeight);
    }

    internal void CycleAspectRatioForTest() => AspectBtnClick(this, new());
    internal void CycleSpeedForTest() => SpeedBtnClick(this, new());
    internal void CycleSleepForTest() => SleepBtnClick(this, new());
    internal string CurrentAspectLabelForTest => AspectLabel.Text;
    internal float CurrentSpeedForTest => currentPlaybackSpeed;
    internal bool HasSleepTimerForTest => sleepDeadlineUtc.HasValue;

    void AspectBtnClick(object s, RoutedEventArgs e)
    {
        aspectIndex = (aspectIndex + 1) % AspectOptions.Length;
        ApplyAspectToPlayer();
        UpdateAspectUi();
        ShowToast($"{Strings.Get("player.aspect_tip")}: {AspectLabel.Text}", IconKind.AspectRatio, Theme.Cyan);
        WakeFullscreenChrome();
    }

    void SpeedBtnClick(object s, RoutedEventArgs e)
    {
        speedIndex = (speedIndex + 1) % SpeedOptions.Length;
        currentPlaybackSpeed = SpeedOptions[speedIndex];
        if (backend != null && current?.Kind != Kind.Live)
            backend.SetRate(currentPlaybackSpeed);
        UpdateSpeedUi();
        ShowToast($"{Strings.Get("player.speed_tip")}: {SpeedLabel.Text}", IconKind.Gauge, Theme.Cyan);
        WakeFullscreenChrome();
    }

    void SleepBtnClick(object s, RoutedEventArgs e)
    {
        sleepIndex = (sleepIndex + 1) % SleepMinutesOptions.Length;
        int mins = SleepMinutesOptions[sleepIndex];
        sleepDeadlineUtc = mins > 0 ? DateTime.UtcNow.AddMinutes(mins) : null;
        UpdateSleepUi();
        var msg = mins > 0
            ? Strings.Format("player.sleep_active_fmt", mins)
            : $"{Strings.Get("player.sleep_tip")}: {Strings.Get("player.sleep_off")}";
        ShowToast(msg, IconKind.Moon, mins > 0 ? Theme.Amber : Theme.Dim);
        WakeFullscreenChrome();
    }

    void LastChannelClick(object s, RoutedEventArgs e) => ReturnToPreviousLiveChannel();

    void ReturnToPreviousLiveChannel()
    {
        if (previousLiveChannel == null) return;
        var target = previousLiveChannel;
        preserveFullscreenSwitch = full;
        try
        {
            if (Browse.IsVisible && currentRows.Count > 0)
            {
                int idx = currentRows.FindIndex(r => r.Media.Id == target.Id);
                if (idx >= 0) { Rows.SelectedIndex = idx; if (!full) Rows.ScrollIntoView(Rows.SelectedItem); return; }
            }
            Start(target, preserveFullscreen: full);
        }
        finally
        {
            preserveFullscreenSwitch = false;
        }
    }

    void TimelineMouseMove(object s, MouseEventArgs e)
    {
        if (current?.Kind == Kind.Live || cachedVodLengthMs <= 0 || Timeline.ActualWidth <= 0)
        {
            TimelineHoverPopup.IsOpen = false;
            return;
        }
        var pt = e.GetPosition(Timeline);
        double ratio = Math.Clamp(pt.X / Timeline.ActualWidth, 0.0, 1.0);
        long ms = (long)(cachedVodLengthMs * ratio);
        TimelineHoverText.Text = TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss");
        TimelineHoverPopup.HorizontalOffset = Math.Clamp(pt.X - 28, 0, Math.Max(0, Timeline.ActualWidth - 56));
        TimelineHoverPopup.IsOpen = true;
    }

    void TimelineMouseLeave(object s, MouseEventArgs e)
    {
        TimelineHoverPopup.IsOpen = false;
    }

    enum PauseIconState { Play, Pause, Replay }

    void SetPauseIcon(PauseIconState state)
    {
        PauseButton.Content = state switch
        {
            PauseIconState.Play => Icons.Create(IconKind.PlayFilled, 16, Theme.LimeInk, filled: true),
            PauseIconState.Replay => Icons.Create(IconKind.Replay, 16, Theme.LimeInk, strokeThickness: 2.2),
            _ => Icons.Create(IconKind.Pause, 15, Theme.LimeInk, filled: true)
        };
    }

    void UpdateVolumeIcon()
    {
        if (MuteBtn == null || Sound == null) return;
        var icon = isMuted || Sound.Value <= 0
            ? IconKind.VolumeMute
            : Sound.Value < 50
                ? IconKind.VolumeLow
                : IconKind.VolumeHigh;
        var brush = isMuted || Sound.Value <= 0 ? Theme.Coral : Theme.Paint("#D8DCE6");
        MuteBtn.Content = Icons.Create(icon, 16, brush);
    }

    void PersistAudioSettings()
    {
        if (db == null || Environment.GetEnvironmentVariable("REYVU_TEST") != null) return;
        db.SetSetting("volume", ((int)Sound.Value).ToString());
        db.SetSetting("muted", isMuted ? "1" : "0");
    }

    void CommitTimelineSeek()
    {
        if (moving || backend?.IsSeekable != true || current?.Kind == Kind.Live) return;
        motionControl.BeginTransitionFlush(DateTime.UtcNow);
        backend.FlushInterpolationCache();
        lastAppliedMotionActive = false;
        backend.Position = Math.Clamp(Timeline.Value / 1000.0, 0.0, 1.0);
    }

    void HookSliderDrag(Slider slider, Action<bool> setDrag, Action? onMouseUp = null)
    {
        slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((_, _) => { setDrag(true); SyncFullscreenDragState(); }));
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) => { setDrag(false); SyncFullscreenDragState(); }));
        slider.PreviewMouseLeftButtonDown += (_, _) => { setDrag(true); SyncFullscreenDragState(); };
        slider.PreviewMouseLeftButtonUp += (_, _) =>
        {
            setDrag(false);
            onMouseUp?.Invoke();
            SyncFullscreenDragState();
        };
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
        TimelineHoverPopup.IsOpen = false;
        if (AudioPopup.IsOpen) AudioPopup.IsOpen = false;
        if (SubtitlePopup.IsOpen) SubtitlePopup.IsOpen = false;
        SyncFullscreenMenuState();
    }

    Thickness WindowedPlaybackMargin()
    {
        double railW = RailCol.Width.Value;
        double left = Browse.IsVisible ? railW + 300 : railW;
        return new Thickness(left, 54, 0, 0);
    }

    void SetVideoSurfaceVisibleForModal(bool visible)
    {
        var vis = visible ? Visibility.Visible : Visibility.Hidden;
        VideoSurface.Visibility = vis;
        if (activeEngineKind == PlaybackEngineKind.LibMpv)
            MpvVideo.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        else
            VlcVideo.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
    }

    void SyncActiveVideoHostVisibility()
    {
        if (activeEngineKind == PlaybackEngineKind.LibMpv)
        {
            VlcVideo.Visibility = Visibility.Collapsed;
            MpvVideo.Visibility = videoHiddenForModal ? Visibility.Hidden : Visibility.Visible;
        }
        else
        {
            MpvVideo.Visibility = Visibility.Collapsed;
            VlcVideo.Visibility = videoHiddenForModal ? Visibility.Hidden : Visibility.Visible;
        }
    }

    IPlaybackBackend EnsureBackend()
    {
        if (!backendTimerHooked)
        {
            timer.Tick += Tick;
            backendTimerHooked = true;
        }
        if (backend != null) return backend;

        string mpvDllPath = "";
        bool mpvAvailable = LibMpvNative.TryResolveDllPath(out mpvDllPath);
        var preferred = PlaybackBackendSelector.ResolvePreferredEngine(
            Environment.GetEnvironmentVariable("REYVU_ENGINE"),
            mpvAvailable);

        var created = PlaybackBackendSelector.CreateWithFallback(
            preferred,
            () =>
            {
                activeEngineKind = PlaybackEngineKind.LibMpv;
                SyncActiveVideoHostVisibility();
                if (Playback.Visibility != Visibility.Visible)
                {
                    Playback.Visibility = Visibility.Visible;
                }
                UpdateLayout();
                var hwnd = MpvVideo.EnsureVideoHwnd();
                return new LibMpvBackend(hwnd, mpvDllPath, Path.Combine(folder, "shader-cache"));
            },
            () =>
            {
                activeEngineKind = PlaybackEngineKind.LibVlc;
                SyncActiveVideoHostVisibility();
                UpdateLayout();
                return new LibVlcBackend(VlcVideo);
            },
            out usedFallbackEngine,
            out engineFallbackReason);

        activeEngineKind = created.EngineKind;
        motionControl.SetBackendSupported(created.SupportsMotionInterpolation);
        SyncActiveVideoHostVisibility();
        WireBackendEvents(created);
        backend = created;
        RefreshMonitorDisplayTarget(force: true);
        return backend;
    }

    void WireBackendEvents(IPlaybackBackend target)
    {
        target.EncounteredError += reason =>
        {
            var sid = Volatile.Read(ref playbackSessionId);
            Dispatcher.BeginInvoke(() => OnPlayerFailureEvent(sid, string.IsNullOrWhiteSpace(reason) ? Strings.Get("reconnect.error") : reason));
        };
        target.EndReached += () =>
        {
            var sid = Volatile.Read(ref playbackSessionId);
            Dispatcher.BeginInvoke(() => OnPlayerEndedEvent(sid));
        };
        target.Playing += () =>
        {
            var sid = Volatile.Read(ref playbackSessionId);
            Dispatcher.BeginInvoke(() => OnPlayerTracksMaybeChanged(sid));
        };
        target.TracksChanged += () =>
        {
            var sid = Volatile.Read(ref playbackSessionId);
            Dispatcher.BeginInvoke(() => OnPlayerTracksMaybeChanged(sid));
        };
        target.CacheResumed += () =>
        {
            var sid = Volatile.Read(ref playbackSessionId);
            Dispatcher.BeginInvoke(() => OnBackendCacheResumed(sid));
        };
    }

    void OnBackendCacheResumed(int sessionId)
    {
        if (sessionId != playbackSessionId || backend == null || current == null) return;
        motionControl.BeginTransitionFlush(DateTime.UtcNow, TimeSpan.FromMilliseconds(350));
        lastAppliedMotionActive = false;
    }

    void Start(Media m, bool preserveFullscreen = false, bool isReconnectAttempt = false)
    {
        bool keepFull = preserveFullscreen && full;
        bool wasHealthy = reconnect.Phase == ReconnectPhase.Idle;
        bool reuse = !isReconnectAttempt && backend != null && wasHealthy;
        if (!isReconnectAttempt && m.Kind == Kind.Live && current?.Kind == Kind.Live && current.Id != m.Id)
            previousLiveChannel = current;
        StopVideo(
            preserveFullscreen: keepFull,
            keepReconnectState: isReconnectAttempt,
            reusePlayer: reuse,
            forceBackgroundDispose: isReconnectAttempt);
        if (miniPlayer) ExitMiniPlayer(restoreDockedLayout: false);
        var sessionId = Volatile.Read(ref playbackSessionId);

        try
        {
            if (keepFull)
            {
                Grid.SetRow(Playback, 0);
                Grid.SetRowSpan(Playback, 2);
                Playback.Margin = new Thickness(0);
                Playback.Background = Brushes.Black;
                Playback.Visibility = Visibility.Visible;
            }
            else
            {
                bool side = Browse.IsVisible;
                Grid.SetRow(Playback, 1);
                Grid.SetRowSpan(Playback, 1);
                Playback.Background = Paint("#0A0C10");
                Playback.Margin = WindowedPlaybackMargin();
                Playback.Visibility = Visibility.Visible;
                if (!side) Scroll.Visibility = Visibility.Hidden;
                DetailsScroll.Visibility = Visibility.Hidden;
            }

            var mp = EnsureBackend();
            SyncActiveVideoHostVisibility();

            current = m;
            ended = false;
            userPaused = false;
            tick = 0;

            var nowUtc = DateTime.UtcNow;
            if (!isReconnectAttempt)
                reconnect.BeginSession(m.Kind, nowUtc);
            else
                reconnect.MarkAttemptStarted(nowUtc);

            resume = m.Kind == Kind.Live || db.IsCompleted(m.Id) ? 0 : db.Position(m.Id);
            cachedVodLengthMs = 0;
            vm.NowPlaying = m.Title;
            UpdateNowPlayingSubtitle();
            vm.Status = isReconnectAttempt
                ? reconnect.FormatStatus(nowUtc)
                : (m.Kind == Kind.Live ? Strings.Get("player.connecting") : Strings.Get("player.loading"));
            SetPauseIcon(PauseIconState.Pause);
            bool isLive = m.Kind == Kind.Live;
            LiveControls.Visibility = isLive ? Visibility.Visible : Visibility.Collapsed;
            VodControls.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            Timeline.Value = 0;
            Back10Btn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            Fwd10Btn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            SpeedBtn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
            PrevChannelBtn.Visibility = isLive ? Visibility.Visible : Visibility.Collapsed;
            NextChannelBtn.Visibility = PrevChannelBtn.Visibility;
            PrevChannelBtn.IsEnabled = Rows.Items.Count > 1;
            NextChannelBtn.IsEnabled = PrevChannelBtn.IsEnabled;
            LastChannelBtn.Visibility = isLive && previousLiveChannel != null ? Visibility.Visible : Visibility.Collapsed;
            QualityBadge.Visibility = Visibility.Collapsed;
            RetryBtn.Visibility = isReconnectAttempt ? Visibility.Visible : Visibility.Collapsed;
            ResetTracksUi();
            UpdatePlayerFavButton();

            if (keepFull)
            {
                chrome.NotifyActivity(nowUtc);
                ApplyFullscreenChromeVisibility();
            }

            var openOpts = new PlaybackOpenOptions(
                Url: m.Url,
                IsLive: isLive,
                NetworkCachingMs: 1000,
                AspectRatio: AspectOptions[Math.Clamp(aspectIndex, 0, AspectOptions.Length - 1)].Value,
                ViewportWidth: VideoSurface.ActualWidth,
                ViewportHeight: VideoSurface.ActualHeight,
                Rate: isLive ? 1.0f : currentPlaybackSpeed,
                Volume: (int)Sound.Value,
                Mute: isMuted);

            if (!mp.Open(openOpts))
                throw new InvalidOperationException($"{mp.EngineKind} Open returned false.");

            var kindPrefs = enhancementPrefs.GetForKind(m.Kind);
            if (!enhancementPrefs.IsSetupCompleted && Environment.GetEnvironmentVariable("REYVU_MOTION") == "1")
                kindPrefs = kindPrefs with { Motion = true };
            videoEnhancements = kindPrefs;
            motionControl.SetUserEnabled(kindPrefs.Motion, nowUtc);
            motionControl.BeginTransitionFlush(nowUtc);
            mp.FlushInterpolationCache();
            lastAppliedMotionActive = false;
            RefreshMonitorDisplayTarget(force: true);
            UpdatePlayerEnhancementsUi();
            UpdateEnhancementActiveBadges();
            UpdateStatsHud(force: statsHudVisible);
            UpdateVolumeIcon();
            timer.Start();
            motionWatchdogTimer.Start();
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
        if (sessionId != playbackSessionId || backend == null || current == null) return;
        RefreshTracks();
        ApplyVideoEnhancementsToBackend();
        UpdatePlayerEnhancementsUi();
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
        if (backend != null && backend.State is PlaybackState.Opening or PlaybackState.Buffering or PlaybackState.Playing)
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
        if (current == null || ended) return;
        ended = true;
        long length = backend?.LengthMs ?? 0;
        if (length <= 0) length = cachedVodLengthMs;
        if (length <= 0) length = db.Duration(current.Id);
        if (current.SeriesId.Length > 0) db.Record(current.SeriesId, 0);
        db.Record(current.Id, length, length, current.SeriesId);
        Timeline.Value = length > 0 ? Timeline.Maximum : 0;
        vm.Status = Strings.Get("player.ended");
        SetPauseIcon(PauseIconState.Replay);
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

    long ReadProgressCounter() => backend?.ReadProgressCounter() ?? 0;

    void Tick(object? sender, EventArgs args)
    {
        if (current == null) return;
        var nowUtc = DateTime.UtcNow;

        if (sleepDeadlineUtc is DateTime dl)
        {
            if (nowUtc >= dl)
            {
                sleepDeadlineUtc = null;
                sleepIndex = 0;
                UpdateSleepUi();
                StopClick(this, new());
                ShowToast(Strings.Get("player.sleep_triggered"), IconKind.Moon, Theme.Amber);
                return;
            }
            if (tick % 15 == 0) UpdateSleepUi();
        }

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

        if (backend == null) return;
        var state = backend.State;

        if (state == PlaybackState.Error)
        {
            OnPlayerFailureEvent(playbackSessionId, Strings.Get("reconnect.error"));
            return;
        }
        if (state == PlaybackState.Ended)
        {
            OnPlayerEndedEvent(playbackSessionId);
            return;
        }
        if (state == PlaybackState.Paused)
        {
            SetPauseIcon(PauseIconState.Play);
            if (current.Kind == Kind.Live)
                vm.Status = Strings.Get("player.paused");
            return;
        }

        if (state is PlaybackState.Opening or PlaybackState.Buffering)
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

        if (state != PlaybackState.Playing) return;

        var len = backend.LengthMs;
        if (len > 0) cachedVodLengthMs = len;
        if (resume > 0 && backend.IsSeekable && len > 0)
        {
            if (resume < len - 1500) backend.TimeMs = resume;
            resume = 0;
        }

        long pos = Math.Max(0, backend.TimeMs);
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

        if (!timelineDragging)
        {
            moving = true;
            Timeline.Value = len > 0 ? 1000d * pos / len : 0;
            moving = false;
        }
        SetPauseIcon(PauseIconState.Pause);
        if (!timelineDragging)
        {
            vm.Status = current.Kind == Kind.Live
                ? Strings.Get("player.playing_live")
                : FormatVodPosition(pos, Math.Max(0, len));
        }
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

        AudioTrackLabel.Text = Strings.Get("player.audio");
        AudioTrackList.Visibility = Visibility.Collapsed;
        AudioTrackUnavailable.Text = Strings.Get("player.audio_none_tip");
        AudioTrackUnavailable.Visibility = Visibility.Visible;
        AudioTrackHeader.ToolTip = null;
        SubtitleTrackLabel.Text = Strings.Get("player.subtitle");
        SubtitleActiveDot.Visibility = Visibility.Collapsed;
        SubtitleTrackBtn.IsEnabled = false;
        SubtitleTrackBtn.ToolTip = Strings.Get("player.subtitle_none_tip");
        QualityBadge.Visibility = Visibility.Collapsed;
    }

    internal void RefreshTracks(bool force = false)
    {
        if (backend == null || current == null) return;

        var snapshot = backend.ReadTracks();
        uint videoHeight = snapshot.VideoHeight;

        if (videoHeight > 0)
        {
            string qLabel = videoHeight >= 2100 ? "4K" : videoHeight >= 1000 ? "1080p" : videoHeight >= 700 ? "720p" : "SD";
            QualityBadgeText.Text = qLabel;
            var qColor = videoHeight >= 2100 ? "#F6C453" : videoHeight >= 1000 ? "#BDF574" : videoHeight >= 700 ? "#38BDF8" : "#A8ACB5";
            var c = (Color)ColorConverter.ConvertFromString(qColor)!;
            QualityBadgeText.Foreground = Theme.Paint(qColor);
            var bg = new SolidColorBrush(Color.FromArgb(34, c.R, c.G, c.B)); bg.Freeze();
            var bd = new SolidColorBrush(Color.FromArgb(90, c.R, c.G, c.B)); bd.Freeze();
            QualityBadge.Background = bg;
            QualityBadge.BorderBrush = bd;
            QualityBadge.Visibility = Visibility.Visible;
        }

        var builtAudio = TrackFormatting.BuildAudioTracks(snapshot.AudioTracks);
        var builtSubs = TrackFormatting.BuildSubtitleTracks(snapshot.SubtitleTracks);
        int curAudio = snapshot.ActiveAudioId;
        int curSub = snapshot.ActiveSubtitleId;
        lastActiveAudioId = curAudio;
        lastActiveSubtitleId = curSub;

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

        AudioTrackList.Visibility = audioTracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AudioTrackUnavailable.Visibility = audioTracks.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
        AudioTrackUnavailable.Text = Strings.Get("player.audio_none_tip");
        var activeAudioLabel = audioTracks.FirstOrDefault(t => t.Id == curAudio)?.Label;
        AudioTrackLabel.Text = audioTracks.Count > 1 ? Strings.Format("player.audio_count", audioTracks.Count) : Strings.Get("player.audio");
        AudioTrackHeader.ToolTip = activeAudioLabel != null
            ? Strings.Format("player.audio_active_tip", activeAudioLabel)
            : Strings.Get(audioTracks.Count > 0 ? "player.audio_tip" : "player.audio_none_tip");

        int realSubCount = subtitleTracks.Count(t => !t.IsDisabled);
        SubtitleTrackBtn.IsEnabled = realSubCount > 0;
        var activeSubLabel = subtitleTracks.FirstOrDefault(t => t.Id == curSub)?.Label ?? Strings.Get("player.off");
        SubtitleTrackLabel.Text = Strings.Get("player.subtitle");
        SubtitleActiveDot.Visibility = realSubCount > 0 && curSub >= 0 ? Visibility.Visible : Visibility.Collapsed;
        SubtitleTrackBtn.ToolTip = realSubCount > 0 ? Strings.Format("player.subtitle_active_tip", activeSubLabel) : Strings.Get("player.subtitle_none_tip");
    }

    void PlayerSettingsBtnClick(object s, RoutedEventArgs e)
    {
        if (SubtitlePopup.IsOpen) SubtitlePopup.IsOpen = false;
        if ((DateTime.UtcNow - audioPopupClosedUtc).TotalMilliseconds < 180) return;
        RefreshTracks(force: true);
        if (AudioPopupScroll != null)
            AudioPopupScroll.MaxHeight = Math.Clamp(ActualHeight - 130, 220, 480);
        UpdatePlayerEnhancementsUi();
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
        if (sender == AudioPopup) AspectBtn.Focus();
        else if (sender == SubtitlePopup) SubtitleTrackList.Focus();
    }

    void PlayerPopupPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        DismissPlayerMenu();
        e.Handled = true;
    }

    void DismissPlayerMenu()
    {
        var launcher = AudioPopup.IsOpen ? PlayerSettingsBtn : SubtitleTrackBtn;
        CloseTrackPopups();
        launcher.Focus();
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
        if (backend == null) return false;
        bool ok = backend.SelectAudioTrack(trackId);
        AudioPopup.IsOpen = false;
        RefreshTracks(force: true);
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
        return ok;
    }

    internal bool SelectSubtitleTrack(int trackId)
    {
        if (backend == null) return false;
        bool ok = backend.SelectSubtitleTrack(trackId);
        SubtitlePopup.IsOpen = false;
        RefreshTracks(force: true);
        WakeFullscreenChrome();
        SyncFullscreenMenuState();
        return ok;
    }

    void Record()
    {
        if (current != null && backend != null && !ended && backend.TimeMs >= 0 && resume == 0)
        {
            if (current.SeriesId.Length > 0) db.Record(current.SeriesId, 0);
            db.Record(current.Id, current.Kind == Kind.Live ? 0 : backend.TimeMs,
                current.Kind == Kind.Live ? 0 : Math.Max(0, backend.LengthMs), current.SeriesId);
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
        if (videoHiddenForModal)
        {
            videoHiddenForModal = false;
            SetVideoSurfaceVisibleForModal(true);
        }

        if (current == null)
        {
            if (miniPlayer) ExitMiniPlayer(restoreDockedLayout: false);
            if (synchronousDispose && backend != null)
            {
                var old = backend;
                backend = null;
                try { old.Stop(); } catch { }
                try { old.Dispose(); } catch { }
            }
            return;
        }
        if (full && !preserveFullscreen) Fullscreen();
        if (miniPlayer && !preserveFullscreen) ExitMiniPlayer(restoreDockedLayout: false);
        timer.Stop();
        motionWatchdogTimer.Stop();
        backend?.FlushInterpolationCache();
        lastAppliedMotionActive = false;
        Record();
        current = null;

        if (!reusePlayer && backend != null)
        {
            if (synchronousDispose)
            {
                var old = backend;
                backend = null;
                try { old.Stop(); } catch { }
                try { old.Dispose(); } catch { }
            }
            else if (backend is LibVlcBackend vlc && (forceBackgroundDispose || wasReconnecting))
            {
                vlc.PrepareReconnectRecycle(forceBackgroundDispose: true);
            }
            else
            {
                try { backend.Stop(); } catch { }
            }
        }

        RetryBtn.Visibility = Visibility.Collapsed;
        ResetTracksUi();
        if (!preserveFullscreen)
        {
            Playback.Visibility = Visibility.Collapsed;
            StatsHudHost.Visibility = Visibility.Collapsed;
            EnhActiveBadges.Visibility = Visibility.Collapsed;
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
        else if (backend != null)
        {
            bool willPause = backend.State == PlaybackState.Playing;
            userPaused = willPause;
            reconnect.SetUserPaused(userPaused, DateTime.UtcNow);
            if (userPaused)
            {
                CancelPendingReconnectTimer();
                RetryBtn.Visibility = Visibility.Collapsed;
            }
            else if (motionControl.UserEnabled)
            {
                motionControl.BeginTransitionFlush(DateTime.UtcNow, TimeSpan.FromMilliseconds(250));
                backend.FlushInterpolationCache();
                lastAppliedMotionActive = false;
            }
            backend.TogglePause();
        }
        WakeFullscreenChrome();
    }

    void SeekBy(long deltaMs)
    {
        if (backend?.IsSeekable == true)
        {
            motionControl.BeginTransitionFlush(DateTime.UtcNow);
            backend.FlushInterpolationCache();
            lastAppliedMotionActive = false;
            long target = Math.Max(0, backend.TimeMs + deltaMs);
            if (backend.LengthMs > 0) target = Math.Min(backend.LengthMs - 500, target);
            backend.TimeMs = Math.Max(0, target);
        }
        WakeFullscreenChrome();
    }

    void SeekBackClick(object s, RoutedEventArgs e) => SeekBy(-10000);
    void SeekFwdClick(object s, RoutedEventArgs e) => SeekBy(10000);
    void PrevChannelClick(object s, RoutedEventArgs e) => SwitchLiveChannel(-1);
    void NextChannelClick(object s, RoutedEventArgs e) => SwitchLiveChannel(1);

    void SoundChange(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (updatingVolume || !IsLoaded) return;
        if (backend != null)
        {
            backend.Volume = (int)e.NewValue;
            if (backend.Volume > 0 && isMuted)
            {
                isMuted = false;
                backend.Mute = false;
            }
        }
        else if (e.NewValue > 0 && isMuted)
        {
            isMuted = false;
        }
        UpdateVolumeIcon();
        PersistAudioSettings();
        WakeFullscreenChrome();
    }

    void MuteClick(object s, RoutedEventArgs e)
    {
        isMuted = !isMuted;
        if (backend != null)
            backend.Mute = isMuted;
        UpdateVolumeIcon();
        PersistAudioSettings();
        WakeFullscreenChrome();
    }

    void Scrub(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (moving || current?.Kind == Kind.Live) return;
        if (timelineDragging && cachedVodLengthMs > 0)
        {
            long previewMs = (long)(cachedVodLengthMs * Math.Clamp(e.NewValue / 1000.0, 0.0, 1.0));
            vm.Status = FormatVodPosition(previewMs, cachedVodLengthMs);
        }
    }

    static string FormatVodPosition(long positionMs, long lengthMs) =>
        $"{TimeSpan.FromMilliseconds(positionMs):hh\\:mm\\:ss} / {TimeSpan.FromMilliseconds(lengthMs):hh\\:mm\\:ss}";

    void PlayerFavClick(object s, RoutedEventArgs e)
    {
        if (current == null) return;
        string targetId = current.SeriesId.Length > 0 ? current.SeriesId : current.Id;
        db.Toggle(targetId);
        UpdatePlayerFavButton();
        bool savedNow = db.Ids(true).Contains(targetId);
        ShowToast(Strings.Get(savedNow ? "toast.added_list" : "toast.removed_list"),
            savedNow ? IconKind.BookmarkFilled : IconKind.Bookmark,
            savedNow ? Theme.Amber : Theme.Dim);
        WakeFullscreenChrome();
    }

    void UpdatePlayerFavButton()
    {
        if (current == null) return;
        string targetId = current.SeriesId.Length > 0 ? current.SeriesId : current.Id;
        bool saved = db.Ids(true).Contains(targetId);
        PlayerFavIconHost.Content = Icons.Create(
            saved ? IconKind.BookmarkFilled : IconKind.Bookmark,
            14,
            saved ? Theme.Amber : Theme.Paint("#DCE0EA"));
        PlayerFavLabel.Text = Strings.CleanLabel(saved ? "common.list_short_saved" : "common.list_short");
        PlayerFavBtn.Foreground = saved ? Theme.Amber : Brushes.White;
    }

    void FullClick(object s, RoutedEventArgs e) => Fullscreen();

    void UpdateFullscreenButtonText()
    {
        PauseButton.ToolTip = $"{Strings.Get("shortcuts.play_pause")} ({Strings.Get("shortcuts.space_key")})";
        Full.ToolTip = full ? $"{Strings.Get("player.windowed")} (F)" : Strings.Get("player.fullscreen_tip");
    }

    IntPtr PlaybackWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEWHEEL && current != null && Playback.Visibility == Visibility.Visible &&
            !IsModalOpen && !IsTrackMenuOpen && IsCursorOverPlaybackSurface())
        {
            short wheelDelta = unchecked((short)((wParam.ToInt64() >> 16) & 0xFFFF));
            if (wheelDelta != 0)
            {
                AdjustVolumeBy(wheelDelta > 0 ? 5 : -5);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    bool IsCursorOverPlaybackSurface()
    {
        if (!GetCursorPos(out var pt)) return false;
        try
        {
            var rel = Playback.PointFromScreen(new Point(pt.X, pt.Y));
            return rel.X >= 0 && rel.Y >= 0 && rel.X <= Playback.ActualWidth && rel.Y <= Playback.ActualHeight;
        }
        catch
        {
            return false;
        }
    }

    internal void AdjustVolumeBy(int delta)
    {
        double next = Math.Clamp(Math.Round(Sound.Value) + delta, 0, 100);
        if (next > 0 && isMuted)
        {
            isMuted = false;
            if (backend != null) backend.Mute = false;
        }
        Sound.Value = next;
        ShowVolumeFeedback((int)next);
    }

    void ShowVolumeFeedback(int level)
    {
        var icon = isMuted || level <= 0 ? IconKind.VolumeMute : level < 50 ? IconKind.VolumeLow : IconKind.VolumeHigh;
        var brush = isMuted || level <= 0 ? Theme.Coral : Lime;
        var text = Strings.Format("player.volume_osd_fmt", level);
        if (full && fullscreenVolumeOsd != null && fullscreenVolumeText != null && fullscreenVolumeIcon != null)
        {
            fullscreenVolumeIcon.Content = Icons.Create(icon, 16, brush);
            fullscreenVolumeText.Text = text;
            fullscreenVolumeOsd.Visibility = Visibility.Visible;
            volumeOsdTimer.Stop();
            volumeOsdTimer.Start();
        }
        else
        {
            ShowToast(text, icon, brush);
        }
    }

    void PlaybackMouseWheel(object s, MouseWheelEventArgs e)
    {
        if (current == null || IsModalOpen) return;
        if (e.OriginalSource is DependencyObject dep)
        {
            var cur = dep;
            while (cur != null && cur != Playback && cur != fullscreenOverlayHost)
            {
                if (cur is ListBox or Popup) return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }
        if (e.Delta != 0)
        {
            AdjustVolumeBy(e.Delta > 0 ? 5 : -5);
            e.Handled = true;
        }
    }

    Grid EnsureFullscreenOverlayHost()
    {
        if (fullscreenOverlayHost != null) return fullscreenOverlayHost;

        var host = new Grid
        {
            // 1/255 alpha is visually invisible yet captures mouse move, double-click, and wheel over the video
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
            DataContext = vm,
            Focusable = true
        };
        System.Windows.Documents.TextElement.SetForeground(host, Foreground);
        System.Windows.Documents.TextElement.SetFontFamily(host, FontFamily);
        host.PreviewMouseMove += PlaybackMouseMove;
        host.PreviewMouseLeftButtonDown += PlaybackMouseDown;
        host.PreviewMouseWheel += PlaybackMouseWheel;
        host.PreviewKeyDown += Keys;

        fullscreenVolumeIcon = new ContentPresenter { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        fullscreenVolumeText = new TextBlock { FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
        var osdStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        osdStack.Children.Add(fullscreenVolumeIcon);
        osdStack.Children.Add(fullscreenVolumeText);
        fullscreenVolumeOsd = new Border
        {
            Background = Paint("#E6121622"),
            BorderBrush = Theme.SpecularBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(16, 9, 18, 9),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 86, 0, 0),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            Child = osdStack
        };
        host.Children.Add(fullscreenVolumeOsd);

        fullscreenOverlayHost = host;
        return host;
    }

    void AttachControlsToFullscreenOverlay()
    {
        if (controlsInFullscreenOverlay) return;
        var host = EnsureFullscreenOverlayHost();
        host.DataContext = vm;

        if (Playback.Children.Contains(PlayerTitle)) Playback.Children.Remove(PlayerTitle);
        if (Playback.Children.Contains(StatsHudHost)) Playback.Children.Remove(StatsHudHost);
        if (Playback.Children.Contains(PlayerControls)) Playback.Children.Remove(PlayerControls);

        // VideoSurface spans ALL 4 rows so video stays 100% fullscreen regardless of bar/HUD visibility
        Grid.SetRow(VideoSurface, 0);
        Grid.SetRowSpan(VideoSurface, 4);

        PlayerTitle.VerticalAlignment = VerticalAlignment.Top;
        PlayerControls.VerticalAlignment = VerticalAlignment.Bottom;
        StatsHudHost.VerticalAlignment = VerticalAlignment.Top;
        StatsHudHost.HorizontalAlignment = HorizontalAlignment.Left;
        StatsHudHost.Margin = new Thickness(16, 66, 16, 0);
        StatsHudHost.CornerRadius = new CornerRadius(10);
        StatsHudHost.BorderThickness = new Thickness(1);
        StatsHudHost.MaxWidth = 560;
        StatsHudHost.IsHitTestVisible = false;
        StatsHudHost.Visibility = statsHudVisible ? Visibility.Visible : Visibility.Collapsed;
        if (!host.Children.Contains(PlayerTitle)) host.Children.Add(PlayerTitle);
        if (!host.Children.Contains(StatsHudHost)) host.Children.Add(StatsHudHost);
        if (!host.Children.Contains(PlayerControls)) host.Children.Add(PlayerControls);

        if (activeEngineKind == PlaybackEngineKind.LibMpv)
        {
            VlcVideo.Content = null;
            MpvVideo.OverlayContent = host;
        }
        else
        {
            MpvVideo.OverlayContent = null;
            VlcVideo.Content = host;
        }
        controlsInFullscreenOverlay = true;
    }

    void DetachControlsFromFullscreenOverlay()
    {
        if (!controlsInFullscreenOverlay) return;
        volumeOsdTimer.Stop();
        if (fullscreenVolumeOsd != null) fullscreenVolumeOsd.Visibility = Visibility.Collapsed;

        MpvVideo.OverlayContent = null;
        VlcVideo.Content = null;
        if (fullscreenOverlayHost != null)
        {
            if (fullscreenOverlayHost.Children.Contains(PlayerTitle)) fullscreenOverlayHost.Children.Remove(PlayerTitle);
            if (fullscreenOverlayHost.Children.Contains(StatsHudHost)) fullscreenOverlayHost.Children.Remove(StatsHudHost);
            if (fullscreenOverlayHost.Children.Contains(PlayerControls)) fullscreenOverlayHost.Children.Remove(PlayerControls);
        }

        Grid.SetRow(VideoSurface, 2);
        Grid.SetRowSpan(VideoSurface, 1);

        Grid.SetRow(PlayerTitle, 0);
        PlayerTitle.VerticalAlignment = VerticalAlignment.Stretch;
        Grid.SetRow(StatsHudHost, 1);
        StatsHudHost.VerticalAlignment = VerticalAlignment.Stretch;
        StatsHudHost.HorizontalAlignment = HorizontalAlignment.Stretch;
        StatsHudHost.Margin = new Thickness(0);
        StatsHudHost.CornerRadius = new CornerRadius(0);
        StatsHudHost.BorderThickness = new Thickness(0, 0, 0, 1);
        StatsHudHost.MaxWidth = double.PositiveInfinity;
        StatsHudHost.IsHitTestVisible = true;
        StatsHudHost.Visibility = statsHudVisible && current != null && !miniPlayer ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetRow(PlayerControls, 3);
        PlayerControls.VerticalAlignment = VerticalAlignment.Stretch;

        if (!Playback.Children.Contains(PlayerTitle)) Playback.Children.Add(PlayerTitle);
        if (!Playback.Children.Contains(StatsHudHost)) Playback.Children.Add(StatsHudHost);
        if (!Playback.Children.Contains(PlayerControls)) Playback.Children.Add(PlayerControls);

        controlsInFullscreenOverlay = false;
    }

    void PlaybackMouseDown(object s, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || current == null) return;
        if (e.OriginalSource is DependencyObject dep)
        {
            var cur = dep;
            while (cur != null && cur != Playback && cur != fullscreenOverlayHost)
            {
                if (cur is ButtonBase or Slider or ListBox or Popup)
                    return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }
        if (miniPlayer) ExitMiniPlayer();
        else Fullscreen();
        e.Handled = true;
    }

    void PlaybackMouseMove(object s, MouseEventArgs e)
    {
        if (!full || Environment.GetEnvironmentVariable("REYVU_TEST") != null) return;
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

        if (Environment.GetEnvironmentVariable("REYVU_TEST") == null &&
            TryGetCursorPosInWindow(out int x, out int y) && pointerTracker.Update(x, y))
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
    void RefreshMonitorDisplayTarget(bool force = false)
    {
        var info = DisplayMonitorInfo.QueryForWindow(this);
        double exactHz = info.ExactRefreshHz >= 23.0 && info.ExactRefreshHz <= 500.0 ? info.ExactRefreshHz : info.RefreshHz;
        bool changed = force ||
                       info.DeviceName != lastMonitorDevice ||
                       info.RefreshHz != lastMonitorHz ||
                       Math.Abs(exactHz - lastMonitorExactHz) >= 0.01 ||
                       info.HdrStatus != lastMonitorHdrStatus;
        if (!changed) return;

        lastMonitorDevice = info.DeviceName;
        lastMonitorHz = info.RefreshHz;
        lastMonitorExactHz = exactHz;
        lastMonitorHdrStatus = info.HdrStatus;
        motionControl.UpdateDisplayHz(exactHz, DateTime.UtcNow);
        if (backend != null)
        {
            backend.SetDisplayRefreshHz(exactHz);
            ApplyMotionStateToBackend(force: true);
            ApplyVideoEnhancementsToBackend(force: true);
        }
        UpdatePlayerEnhancementsUi();
    }

    Kind ActiveEnhancementKind => current?.Kind ?? Kind.Live;

    bool IsFsrShaderAvailable() =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "Shaders", "fsr1.glsl"));

    bool IsEnhancementBackendAvailable()
    {
        if (backend != null) return backend.SupportsVideoEnhancements;
        bool mpvAvailable = LibMpvNative.TryResolveDllPath(out _);
        return PlaybackBackendSelector.ResolvePreferredEngine(
            Environment.GetEnvironmentVariable("REYVU_ENGINE"),
            mpvAvailable) == PlaybackEngineKind.LibMpv;
    }

    void ApplyActiveKindEnhancementsToPlayback(bool force = false)
    {
        var prefs = enhancementPrefs.GetForKind(ActiveEnhancementKind);
        if (!enhancementPrefs.IsSetupCompleted && Environment.GetEnvironmentVariable("REYVU_MOTION") == "1")
            prefs = prefs with { Motion = true };
        videoEnhancements = prefs;
        motionControl.SetUserEnabled(prefs.Motion, DateTime.UtcNow);
        if (backend != null && current != null)
        {
            if (prefs.Motion)
            {
                var tel = backend.ReadTelemetry();
                motionControl.Evaluate(tel, DateTime.UtcNow.AddMilliseconds(250));
            }
            ApplyMotionStateToBackend(force: force);
            ApplyVideoEnhancementsToBackend(force: force);
        }
        UpdatePlayerEnhancementsUi();
    }

    void EnhToggleChanged(object sender, RoutedEventArgs e)
    {
        if (updatingEnhancementUi || sender is not CheckBox chk) return;
        VideoEnhancementFeature feature = chk == EnhMotionToggle ? VideoEnhancementFeature.Motion
            : chk == EnhUpscaleToggle ? VideoEnhancementFeature.Upscaling
            : chk == EnhDeblockToggle ? VideoEnhancementFeature.Deblocking
            : VideoEnhancementFeature.SdrToHdr;
        SetActiveKindEnhancement(feature, chk.IsChecked == true);
    }

    void SetActiveKindEnhancement(VideoEnhancementFeature feature, bool enabled)
    {
        var kind = ActiveEnhancementKind;
        enhancementPrefs.SetFeatureForKind(kind, feature, enabled, db);
        videoEnhancements = enhancementPrefs.GetForKind(kind);
        if (feature == VideoEnhancementFeature.Motion)
        {
            motionControl.SetUserEnabled(enabled, DateTime.UtcNow);
            if (enabled && backend != null && current != null)
            {
                var tel = backend.ReadTelemetry();
                motionControl.Evaluate(tel, DateTime.UtcNow.AddMilliseconds(250));
            }
            ApplyMotionStateToBackend(force: true);
        }
        ApplyVideoEnhancementsToBackend(force: true);
        UpdatePlayerEnhancementsUi();
        WakeFullscreenChrome();
    }

    internal void UpdatePlayerEnhancementsUi()
    {
        if (EnhSectionTitle == null || EnhKindBadgeText == null || EnhScopeHint == null) return;
        var kind = ActiveEnhancementKind;
        string kindLabel = kind switch
        {
            Kind.Movie => Strings.Get("common.movie_name"),
            Kind.Series => Strings.Get("common.series_name"),
            _ => Strings.Get("common.live_name")
        };

        EnhSectionTitle.Text = Strings.Get("enh.section_title");
        EnhKindBadgeText.Text = kindLabel;
        EnhScopeHint.Text = Strings.Format("enh.scope_fmt", kindLabel);

        string badgeHex = kind switch
        {
            Kind.Movie => "#EDC58E",
            Kind.Series => "#38BDF8",
            _ => "#BDF574"
        };
        var badgeColor = (Color)ColorConverter.ConvertFromString(badgeHex)!;
        var badgeBrush = Theme.Paint(badgeHex);
        EnhKindBadgeText.Foreground = badgeBrush;
        var badgeBg = new SolidColorBrush(Color.FromArgb(36, badgeColor.R, badgeColor.G, badgeColor.B)); badgeBg.Freeze();
        var badgeBd = new SolidColorBrush(Color.FromArgb(88, badgeColor.R, badgeColor.G, badgeColor.B)); badgeBd.Freeze();
        EnhKindBadge.Background = badgeBg;
        EnhKindBadge.BorderBrush = badgeBd;

        bool srcHdr = VideoEnhancementPlanner.IsSourceHdr(backend?.ReadSourceColorInfo());
        var states = VideoEnhancementPlanner.EvaluateUiStates(
            enhancementPrefs.GetForKind(kind),
            backendSupported: IsEnhancementBackendAvailable(),
            fsrShaderAvailable: IsFsrShaderAvailable(),
            displayHdr: lastMonitorHdrStatus,
            sourceAlreadyHdr: srcHdr,
            motionTemporarilyPaused: motionControl.IsTemporarilyPaused,
            motionTier: motionControl.EffectiveTier,
            targetDisplayHz: motionControl.TargetDisplayHz,
            sourceFps: motionControl.SourceFps);

        updatingEnhancementUi = true;
        try
        {
            foreach (var state in states)
            {
                (CheckBox Chk, Border ReasonBox, TextBlock ReasonTxt, string TitleKey) target = state.Feature switch
                {
                    VideoEnhancementFeature.Motion => (EnhMotionToggle, EnhMotionReasonBox, EnhMotionReason, "enh.motion.title"),
                    VideoEnhancementFeature.Upscaling => (EnhUpscaleToggle, EnhUpscaleReasonBox, EnhUpscaleReason, "enh.upscale.title"),
                    VideoEnhancementFeature.Deblocking => (EnhDeblockToggle, EnhDeblockReasonBox, EnhDeblockReason, "enh.deblock.title"),
                    _ => (EnhHdrToggle, EnhHdrReasonBox, EnhHdrReason, "enh.hdr.title")
                };

                string title = Strings.Get(target.TitleKey);
                string? reason = state.ReasonLocalizationKey != null ? Strings.Get(state.ReasonLocalizationKey) : null;

                target.Chk.Content = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, MaxWidth = 248 };
                target.Chk.IsChecked = state.SavedEnabled;
                target.Chk.IsEnabled = state.IsInteractive;
                target.Chk.ToolTip = reason ?? title;
                System.Windows.Automation.AutomationProperties.SetName(target.Chk, title);

                if (reason == null)
                {
                    target.ReasonBox.Visibility = Visibility.Collapsed;
                    target.ReasonTxt.Text = "";
                }
                else
                {
                    target.ReasonTxt.Text = reason;
                    target.ReasonBox.Visibility = Visibility.Visible;
                    switch (state.StatusKind)
                    {
                        case EnhancementStatusKind.TemporarilyPaused:
                            target.ReasonBox.Background = Paint("#24F6C453");
                            target.ReasonBox.BorderBrush = Paint("#55F6C453");
                            target.ReasonBox.BorderThickness = new Thickness(1);
                            target.ReasonBox.Padding = new Thickness(6, 3, 6, 3);
                            target.ReasonTxt.Foreground = Paint("#F6C453");
                            break;
                        case EnhancementStatusKind.HardwareBlocked:
                            target.ReasonBox.Background = Paint("#20FF5A67");
                            target.ReasonBox.BorderBrush = Paint("#48FF5A67");
                            target.ReasonBox.BorderThickness = new Thickness(1);
                            target.ReasonBox.Padding = new Thickness(6, 3, 6, 3);
                            target.ReasonTxt.Foreground = Paint("#F3A6AE");
                            break;
                        case EnhancementStatusKind.DegradedQuality:
                        case EnhancementStatusKind.NativeHdrActive:
                            target.ReasonBox.Background = Paint("#1A38BDF8");
                            target.ReasonBox.BorderBrush = Paint("#4438BDF8");
                            target.ReasonBox.BorderThickness = new Thickness(1);
                            target.ReasonBox.Padding = new Thickness(6, 3, 6, 3);
                            target.ReasonTxt.Foreground = Paint("#9CD9F9");
                            break;
                        default:
                            target.ReasonBox.Background = Brushes.Transparent;
                            target.ReasonBox.BorderBrush = Brushes.Transparent;
                            target.ReasonBox.BorderThickness = new Thickness(0);
                            target.ReasonBox.Padding = new Thickness(0, 1, 0, 1);
                            target.ReasonTxt.Foreground = Paint("#8E95A5");
                            break;
                    }
                }
            }
        }
        finally
        {
            updatingEnhancementUi = false;
        }
    }

    void ApplyVideoEnhancementsToBackend(bool force = false)
    {
        if (backend == null) return;
        string fsrPath = Path.Combine(AppContext.BaseDirectory, "Shaders", "fsr1.glsl");
        var srcColor = backend.ReadSourceColorInfo();
        var plan = VideoEnhancementPlanner.BuildPlan(
            videoEnhancements,
            backend.SupportsVideoEnhancements,
            lastMonitorHdrStatus,
            srcColor,
            File.Exists(fsrPath) ? fsrPath : null);
        if (!force && plan == lastAppliedEnhancementPlan)
            return;
        lastAppliedEnhancementPlan = plan;
        backend.ApplyVideoEnhancements(plan);
        UpdateEnhancementActiveBadges();
        if (statsHudVisible) UpdateStatsHud();
    }

    void MotionWatchdogTick(object? sender, EventArgs e)
    {
        if (current == null || backend == null || backend.State != PlaybackState.Playing)
            return;
        RefreshMonitorDisplayTarget();
        ApplyVideoEnhancementsToBackend();
        var telemetry = backend.ReadTelemetry();
        var nowUtc = DateTime.UtcNow;
        bool prevPaused = motionControl.IsTemporarilyPaused;
        var decision = motionControl.Evaluate(telemetry, nowUtc);
        if (decision.Changed || lastAppliedMotionActive != decision.EffectiveEnabled || lastAppliedMotionTier != decision.EffectiveTier)
            ApplyMotionStateToBackend();
        if (decision.Changed || prevPaused != motionControl.IsTemporarilyPaused)
        {
            UpdatePlayerEnhancementsUi();
            UpdateEnhancementActiveBadges();
        }
        if (Environment.GetEnvironmentVariable("REYVU_TEST") == null &&
            motionControl.ShouldTriggerHardResync(telemetry.AvSyncMs, current.Kind == Kind.Live, backend.State == PlaybackState.Playing, nowUtc))
        {
            backend.ResyncAudioVideo();
            motionControl.BeginTransitionFlush(nowUtc, TimeSpan.FromMilliseconds(400));
            lastAppliedMotionActive = false;
        }
        if (statsHudVisible)
            UpdateStatsHud(telemetryOverride: telemetry);
    }

    void ApplyMotionStateToBackend(bool force = false)
    {
        if (backend == null) return;
        var preset = motionControl.CurrentPreset;
        bool shouldEnable = motionControl.UserEnabled &&
                            motionControl.BackendSupported &&
                            !motionControl.IsTransitionFlushing &&
                            !motionControl.IsTemporarilyPaused &&
                            MotionPerformanceController.IsSourceEligible(motionControl.SourceFps, motionControl.TargetDisplayHz);
        if (!force && shouldEnable == lastAppliedMotionActive && preset.Tier == lastAppliedMotionTier)
            return;
        lastAppliedMotionActive = shouldEnable;
        lastAppliedMotionTier = preset.Tier;
        backend.ApplyMotionConfig(preset, shouldEnable);
        UpdateEnhancementActiveBadges();
    }

    // === v1.0.0 Feature Pack: Mini-Player (PiP), Stats HUD (I), Active Badges ===

    internal bool IsMiniPlayerActive => miniPlayer;
    internal bool IsStatsHudVisible => statsHudVisible;
    internal int ActiveBadgeCountForTest => EnhActiveBadges.Children.Count;

    void MiniPlayerClick(object s, RoutedEventArgs e) => EnterMiniPlayer();
    void MiniExpandClick(object s, RoutedEventArgs e) => ExitMiniPlayer();
    void StatsHudBtnClick(object s, RoutedEventArgs e)
    {
        ToggleStatsHud();
        WakeFullscreenChrome();
    }

    internal void ToggleMiniPlayer()
    {
        if (current == null) return;
        if (miniPlayer) ExitMiniPlayer();
        else EnterMiniPlayer();
    }

    internal void EnterMiniPlayer()
    {
        if (current == null || miniPlayer) return;
        if (full) Fullscreen();
        CloseTrackPopups();
        miniPlayer = true;

        // Restore underlying browse/catalog workspace behind bottom-right PiP dock
        if (!IsEpgGuideOpen && !IsDetailsOpen)
        {
            if (Browse.IsVisible) DetailsScroll.Visibility = Visibility.Visible;
            else Scroll.Visibility = Visibility.Visible;
        }

        // Compact mini-player chrome
        PlayerTitle.Padding = new Thickness(10, 5, 4, 5);
        PlayerTitle.BorderBrush = Theme.SpecularBorder;
        PlayerTitle.BorderThickness = new Thickness(1, 1, 1, 1);
        PlayerControls.Height = 36;
        PlayerControls.BorderBrush = Theme.SpecularBorder;
        PlayerControls.BorderThickness = new Thickness(1, 1, 1, 1);
        MiniPlayerBtn.Visibility = Visibility.Collapsed;
        MiniExpandBtn.Visibility = Visibility.Visible;
        PlayerFavBtn.Visibility = Visibility.Collapsed;
        QualityBadge.Visibility = Visibility.Collapsed;
        EnhActiveBadges.Visibility = Visibility.Collapsed;
        StatsHudHost.Visibility = Visibility.Collapsed;
        PrevChannelBtn.Visibility = Visibility.Collapsed;
        NextChannelBtn.Visibility = Visibility.Collapsed;
        Back10Btn.Visibility = Visibility.Collapsed;
        Fwd10Btn.Visibility = Visibility.Collapsed;
        Sound.Visibility = Visibility.Collapsed;
        SubtitleTrackBtn.Visibility = Visibility.Collapsed;
        PlayerSettingsBtn.Visibility = Visibility.Collapsed;
        LiveControls.Visibility = Visibility.Collapsed;
        VodControls.Visibility = Visibility.Collapsed;

        ApplyMiniPlayerLayout();
        ApplyAspectToPlayer();
        ShowToast(Strings.Get("pip.entered_toast"), IconKind.PictureInPicture, Lime);
    }

    internal void ExitMiniPlayer(bool restoreDockedLayout = true)
    {
        if (!miniPlayer) return;
        miniPlayer = false;

        Playback.HorizontalAlignment = HorizontalAlignment.Stretch;
        Playback.VerticalAlignment = VerticalAlignment.Stretch;
        Playback.Width = double.NaN;
        Playback.Height = double.NaN;
        PlayerTitle.Padding = new Thickness(15, 8, 8, 8);
        PlayerTitle.BorderBrush = Paint("#29FFFFFF");
        PlayerTitle.BorderThickness = new Thickness(0, 0, 0, 1);
        PlayerControls.Height = 44;
        PlayerControls.BorderBrush = Paint("#29FFFFFF");
        PlayerControls.BorderThickness = new Thickness(0, 1, 0, 0);

        MiniPlayerBtn.Visibility = Visibility.Visible;
        MiniExpandBtn.Visibility = Visibility.Collapsed;
        PlayerFavBtn.Visibility = Visibility.Visible;
        Sound.Visibility = Visibility.Visible;
        SubtitleTrackBtn.Visibility = Visibility.Visible;
        PlayerSettingsBtn.Visibility = Visibility.Visible;

        bool isLive = current?.Kind == Kind.Live;
        LiveControls.Visibility = isLive ? Visibility.Visible : Visibility.Collapsed;
        VodControls.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
        Back10Btn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
        Fwd10Btn.Visibility = isLive ? Visibility.Collapsed : Visibility.Visible;
        PrevChannelBtn.Visibility = isLive ? Visibility.Visible : Visibility.Collapsed;
        NextChannelBtn.Visibility = PrevChannelBtn.Visibility;
        StatsHudHost.Visibility = statsHudVisible && current != null ? Visibility.Visible : Visibility.Collapsed;
        UpdateEnhancementActiveBadges();

        if (restoreDockedLayout && current != null)
        {
            CloseEpgTimeline(restoreUnderlying: false);
            CloseDetails(restoreUnderlying: false);
            Grid.SetRow(Playback, 1);
            Grid.SetRowSpan(Playback, 1);
            Playback.Margin = WindowedPlaybackMargin();
            if (!Browse.IsVisible) Scroll.Visibility = Visibility.Hidden;
            DetailsScroll.Visibility = Visibility.Hidden;
        }
        ApplyAspectToPlayer();
    }

    void ApplyMiniPlayerLayout()
    {
        if (!miniPlayer) return;
        var (w, h) = MiniPlayerLayout.ComputeSize(Math.Max(600, ActualWidth), Math.Max(420, ActualHeight));
        Playback.Width = w;
        Playback.Height = h;
        Playback.HorizontalAlignment = HorizontalAlignment.Right;
        Playback.VerticalAlignment = VerticalAlignment.Bottom;
        Playback.Margin = new Thickness(0, 0, 16, 16);
    }

    internal void ToggleStatsHud()
    {
        statsHudVisible = !statsHudVisible;
        StatsHudHost.Visibility = statsHudVisible && current != null && !miniPlayer
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateStatsHudUiLabels();
        if (statsHudVisible)
            UpdateStatsHud(force: true);
    }

    void UpdateStatsHudUiLabels()
    {
        if (StatsHudTitle == null) return;
        StatsHudTitle.Text = Strings.Get("hud.title");
        StatsHudEngineLbl.Text = Strings.Get("hud.engine_label") + ":";
        StatsHudVideoLbl.Text = Strings.Get("hud.video_label") + ":";
        StatsHudFpsLbl.Text = Strings.Get("hud.fps_label") + ":";
        StatsHudSyncLbl.Text = Strings.Get("hud.sync_label") + ":";
        StatsHudFiltersLbl.Text = Strings.Get("hud.filters_label") + ":";
        StatsHudOptionText.Text = Strings.Get("hud.toggle_label");
        StatsHudBtn.ToolTip = Strings.Get("hud.toggle_label");
        StatsHudStateLabel.Text = statsHudVisible ? "ON" : Strings.Get("player.off");
        StatsHudStateLabel.Foreground = statsHudVisible ? Lime : Paint("#B7BDCA");
    }

    void UpdateEnhancementActiveBadges()
    {
        if (EnhActiveBadges == null) return;
        EnhActiveBadges.Children.Clear();
        if (current == null || miniPlayer)
        {
            EnhActiveBadges.Visibility = Visibility.Collapsed;
            return;
        }
        var badges = PlaybackStatsFormatter.BuildActiveBadges(lastAppliedEnhancementPlan, motionControl, lastMonitorHz);
        if (badges.Count == 0)
        {
            EnhActiveBadges.Visibility = Visibility.Collapsed;
            return;
        }
        foreach (var b in badges)
        {
            string hex = b.Tone switch
            {
                BadgeTone.Lime => "#BDF574",
                BadgeTone.Cyan => "#38BDF8",
                BadgeTone.Gold => "#EDC58E",
                BadgeTone.Amber => "#F6C453",
                _ => "#AEB4C4"
            };
            var c = (Color)ColorConverter.ConvertFromString(hex)!;
            var pill = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1.5, 5, 1.5),
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromArgb(34, c.R, c.G, c.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(92, c.R, c.G, c.B)),
                BorderThickness = new Thickness(1),
                ToolTip = b.Tooltip,
                Child = new TextBlock
                {
                    Text = b.Label,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.Paint(hex)
                }
            };
            EnhActiveBadges.Children.Add(pill);
        }
        EnhActiveBadges.Visibility = Visibility.Visible;
    }

    void UpdateStatsHud(bool force = false, PlaybackTelemetry? telemetryOverride = null)
    {
        if ((!statsHudVisible && !force) || StatsHudEngine == null) return;
        var tel = telemetryOverride ?? backend?.ReadTelemetry();
        var snap = PlaybackStatsFormatter.Format(
            activeEngineKind,
            usedFallbackEngine,
            tel,
            lastAppliedEnhancementPlan,
            motionControl,
            lastMonitorHz,
            lastMonitorHdrStatus);
        StatsHudEngine.Text = snap.EngineLine;
        StatsHudVideo.Text = snap.VideoLine;
        StatsHudFps.Text = snap.FpsLine;
        StatsHudSync.Text = snap.SyncLine;
        StatsHudFilters.Text = snap.FiltersLine;
    }

    internal void SetMotionInterpolationEnabledForTest(bool enabled)
    {
        motionControl.SetUserEnabled(enabled, DateTime.UtcNow);
        RefreshMonitorDisplayTarget(force: true);
        if (backend != null && current != null)
        {
            if (enabled)
            {
                // Advance past short flush when toggled programmatically during tests
                var tel = backend.ReadTelemetry();
                motionControl.Evaluate(tel, DateTime.UtcNow.AddMilliseconds(250));
            }
            ApplyMotionStateToBackend(force: true);
        }
    }

    internal void SetVideoEnhancementsForTest(VideoEnhancementSettings settings)
    {
        enhancementPrefs.SetForKind(ActiveEnhancementKind, settings, null);
        videoEnhancements = settings;
        SetMotionInterpolationEnabledForTest(settings.Motion);
        ApplyVideoEnhancementsToBackend(force: true);
        UpdatePlayerEnhancementsUi();
    }

    internal VideoEnhancementPreferences EnhancementPrefsForTest => enhancementPrefs;
    internal VideoEnhancementSettings ActiveVideoEnhancementsForTest => videoEnhancements;
    internal Library LibraryForTest => db;

    internal DisplayHdrStatus CurrentMonitorHdrStatusForTest => lastMonitorHdrStatus;
    internal VideoEnhancementPlan? LastAppliedEnhancementPlanForTest => lastAppliedEnhancementPlan;
    internal (string Scale, string GlslShaders, string Vf, string Deband, string InverseToneMapping, string TargetTrc, string TargetColorspaceHint, bool HasFsrPass)? ReadLibMpvFilterStateForTest()
        => backend is LibMpvBackend mpv ? mpv.ReadEffectiveFilterState() : null;
    internal bool CaptureLibMpvScreenshotForTest(string path, string mode = "window")
        => backend is LibMpvBackend mpv && mpv.CaptureScreenshot(path, mode);

    internal MotionPerformanceController MotionControllerForTest => motionControl;
    internal int CurrentMonitorHzForTest => lastMonitorHz;
    internal string CurrentMonitorDeviceForTest => lastMonitorDevice;
    internal PlaybackTelemetry? ReadBackendTelemetryForTest() => backend?.ReadTelemetry();
    internal void RefreshMonitorDisplayTargetForTest() => RefreshMonitorDisplayTarget(force: true);

    internal int ActiveAudioTrackIdForTest => lastActiveAudioId;
    internal int ActiveSubtitleTrackIdForTest => lastActiveSubtitleId;
    internal PlaybackEngineKind ActiveEngineKindForTest => activeEngineKind;
    internal bool UsedFallbackEngineForTest => usedFallbackEngine;
    internal string? EngineFallbackReasonForTest => engineFallbackReason;
    internal bool HasFullscreenOverlayForTest => MpvVideo.OverlayContent != null || VlcVideo.Content != null;

    internal bool IsFullscreenActive => full;
    internal bool IsMutedForTest => isMuted;
    internal bool PlayerMuteForTest => backend?.Mute ?? false;
    internal bool IsFullscreenChromeVisible =>
        PlayerTitle.Visibility == Visibility.Visible && PlayerControls.Visibility == Visibility.Visible;

    void ApplyFullscreenChromeVisibility()
    {
        bool show = !full || chrome.ChromeVisible;
        bool wasHidden = PlayerTitle.Visibility != Visibility.Visible;
        PlayerTitle.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        PlayerControls.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (!show) TimelineHoverPopup.IsOpen = false;
        if (show && wasHidden)
        {
            Motion.FadeIn(PlayerTitle, 150);
            Motion.FadeIn(PlayerControls, 150);
        }
        VideoSurface.Margin = new Thickness(0);
        if (miniPlayer)
            ApplyMiniPlayerLayout();
        else
            Playback.Margin = full ? new Thickness(0) : WindowedPlaybackMargin();
        var cursor = full && !show ? Cursors.None : null;
        Playback.Cursor = cursor;
        if (fullscreenOverlayHost != null)
            fullscreenOverlayHost.Cursor = cursor;
    }

    void Fullscreen()
    {
        if (!full && current == null) return;
        if (miniPlayer) ExitMiniPlayer(restoreDockedLayout: true);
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

            TitleBar.Visibility = Visibility.Collapsed;
            ShellGrid.Visibility = Visibility.Collapsed;
            RootGrid.Margin = new Thickness(0);
            Grid.SetRow(Playback, 0);
            Grid.SetRowSpan(Playback, 2);
            Playback.Margin = new Thickness(0);
            Playback.Background = Brushes.Black;
            UpdateFullscreenButtonText();
            FullIconHost.Content = Icons.Create(IconKind.Minimize, 14, Brushes.White);

            WindowBackdrop.SetFullscreenChrome(this, fullscreen: true, currentBackdrop, BackdropTintLayer);
            if (WindowState == WindowState.Maximized)
                WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            EnsureCoversFullMonitor();

            AttachControlsToFullscreenOverlay();

            if (backend != null)
            {
                ApplyAspectToPlayer();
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

            DetachControlsFromFullscreenOverlay();

            WindowState = WindowState.Normal;
            ResizeMode = previousResizeMode;
            WindowStyle = previousStyle;

            // Re-attach WindowChrome BEFORE restoring bounds/Maximized so VideoView's child HWND
            // measures against the final chromeless client width (eliminating the right-edge grey strip)
            WindowBackdrop.SetFullscreenChrome(this, fullscreen: false, currentBackdrop, BackdropTintLayer);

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

            TitleBar.Visibility = Visibility.Visible;
            ShellGrid.Visibility = Visibility.Visible;
            UpdateWindowFrameMargin();
            Grid.SetRow(Playback, 1);
            Grid.SetRowSpan(Playback, 1);
            Playback.Background = Paint("#0A0C10");
            UpdateFullscreenButtonText();
            FullIconHost.Content = Icons.Create(IconKind.Maximize, 14, Brushes.White);
            ApplyFullscreenChromeVisibility();
            UpdateEnhancementActiveBadges();
            Activate();

            // Force native video HwndHost to resync its child HWND after DWM/WindowChrome settles
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (full || current == null) return;
                VideoSurface.Margin = new Thickness(0, 0, 1, 0);
                VideoSurface.UpdateLayout();
                VideoSurface.Margin = new Thickness(0);
                VideoSurface.UpdateLayout();
                ApplyAspectToPlayer();
            });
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
        if (IsModalOpen)
        {
            if (e.Key == Key.Escape)
            {
                CloseTopModal(false);
                e.Handled = true;
            }
            return;
        }
        bool typingInInput = Search.IsKeyboardFocused || ChannelSearch.IsKeyboardFocused ||
            e.OriginalSource is TextBoxBase or PasswordBox;
        if (e.Key == Key.Escape)
        {
            if (IsTrackMenuOpen) DismissPlayerMenu();
            else if (full) Fullscreen();
            else if (IsEpgGuideOpen) CloseEpgTimeline();
            else if (IsDetailsOpen) CloseDetails();
            else if (miniPlayer && current != null) ExitMiniPlayer();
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
        if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.G && !full && (tab == 1 || IsEpgGuideOpen))
        {
            if (IsEpgGuideOpen) CloseEpgTimeline();
            else OpenEpgTimeline();
            e.Handled = true;
            return;
        }
        if (IsTrackMenuOpen && e.Key is Key.Space or Key.Enter or Key.Up or Key.Down or Key.Left or Key.Right)
            return;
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
            case Key.P: ToggleMiniPlayer(); break;
            case Key.I: ToggleStatsHud(); break;
            case Key.Back:
                if (current.Kind == Kind.Live && previousLiveChannel != null) ReturnToPreviousLiveChannel();
                break;
            case Key.Left:
                if (current.Kind != Kind.Live) SeekBy(-10000);
                break;
            case Key.Right:
                if (current.Kind != Kind.Live) SeekBy(10000);
                break;
            case Key.Up:
                if (current.Kind == Kind.Live) SwitchLiveChannel(-1);
                else Sound.Value = Math.Min(100, Sound.Value + 5);
                break;
            case Key.Down:
                if (current.Kind == Kind.Live) SwitchLiveChannel(1);
                else Sound.Value = Math.Max(0, Sound.Value - 5);
                break;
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
        heroAutoTimer.Stop();
        toastTimer.Stop();
        volumeOsdTimer.Stop();
        channelSearchDebounce.Stop();
        fullscreenPoll.Stop();
        motionWatchdogTimer.Stop();
        StopVideo(synchronousDispose: true);
        MpvVideo.Dispose();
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
