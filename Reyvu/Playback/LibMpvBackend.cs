using System.Globalization;
using Reyvu.Core;

namespace Reyvu.Playback;

public sealed class LibMpvBackend : IPlaybackBackend
{
    readonly object _ctxLock = new();
    readonly Thread _eventThread;
    IntPtr _ctx;
    volatile bool _disposed;
    volatile bool _stopRequested;
    volatile int _state = (int)PlaybackState.Idle;
    volatile int _videoTrackCount;
    int _volume = 85;
    bool _mute;
    bool _motionActive;
    bool _wasPausedForCache;
    volatile bool _resyncing;
    string _lastAppliedVf = "";
    string _lastAppliedShader = "";
    string? _aspectRatio;
    long _lastProgressCounter;
    int _sessionId;

    public LibMpvBackend(IntPtr hwnd, string dllPath, string? shaderCacheDir = null)
    {
        if (hwnd == IntPtr.Zero)
            throw new InvalidOperationException("MpvVideoHost window handle is zero.");

        LibMpvNative.EnsureLoaded(dllPath);
        _ctx = LibMpvNative.mpv_create();
        if (_ctx == IntPtr.Zero)
            throw new InvalidOperationException("mpv_create returned null.");

        void SetOpt(string k, string v) => LibMpvNative.SetOptionString(_ctx, k, v);

        SetOpt("config", "no");
        SetOpt("terminal", "no");
        SetOpt("osc", "no");
        SetOpt("osd-level", "0");
        SetOpt("input-default-bindings", "no");
        SetOpt("input-vo-keyboard", "no");
        SetOpt("keep-open", "no");
        SetOpt("sub-auto", "no");
        SetOpt("vo", "gpu-next");
        SetOpt("gpu-api", "d3d11");
        SetOpt("gpu-shader-cache", "yes");
        if (!string.IsNullOrWhiteSpace(shaderCacheDir))
        {
            Directory.CreateDirectory(shaderCacheDir);
            SetOpt("gpu-shader-cache-dir", shaderCacheDir);
        }
        SetOpt("d3d11-sync-interval", "1");
        SetOpt("swapchain-depth", "3");
        SetOpt("hwdec", "auto-safe");
        // Stage 3/4/5 default keeps enhancements disabled until explicitly enabled.
        SetOpt("hwdec-extra-frames", "8");
        SetOpt("interpolation-preserve", "no");
        SetOpt("interpolation-threshold", "0.01");
        SetOpt("video-sync-max-video-change", "1");
        SetOpt("video-sync-max-audio-change", "0.125");
        SetOpt("tscale", "oversample");
        SetOpt("interpolation", "no");
        SetOpt("video-sync", "audio");
        SetOpt("scale", "spline36");
        SetOpt("scale-antiring", "0");
        SetOpt("glsl-shaders", "");
        SetOpt("deband", "no");
        SetOpt("vf", "");
        SetOpt("inverse-tone-mapping", "no");
        SetOpt("target-colorspace-hint", "no");
        SetOpt("cache", "yes");
        SetOpt("cache-pause-wait", "0.5");
        SetOpt("cache-secs", "1.5");
        SetOpt("demuxer-readahead-secs", "1");
        SetOpt("demuxer-max-bytes", "2MiB");
        SetOpt("network-timeout", "4");
        SetOpt("hls-bitrate", "max");
        SetOpt("force-seekable", "no");
        LibMpvNative.SetOptionInt64(_ctx, "wid", hwnd.ToInt64());

        int init = LibMpvNative.mpv_initialize(_ctx);
        if (init < 0)
        {
            var err = LibMpvNative.ErrorString(init);
            LibMpvNative.mpv_terminate_destroy(_ctx);
            _ctx = IntPtr.Zero;
            throw new InvalidOperationException($"mpv_initialize failed: {err}");
        }

        LibMpvNative.ObserveProperty(_ctx, 1, "pause", LibMpvNative.MPV_FORMAT_FLAG);
        LibMpvNative.ObserveProperty(_ctx, 2, "paused-for-cache", LibMpvNative.MPV_FORMAT_FLAG);
        LibMpvNative.ObserveProperty(_ctx, 3, "core-idle", LibMpvNative.MPV_FORMAT_FLAG);
        LibMpvNative.ObserveProperty(_ctx, 4, "track-list/count", LibMpvNative.MPV_FORMAT_INT64);

        _eventThread = new Thread(EventLoop)
        {
            IsBackground = true,
            Name = "Reyvu-LibMpv-Events"
        };
        _eventThread.Start();
    }

    public PlaybackEngineKind EngineKind => PlaybackEngineKind.LibMpv;
    public PlaybackState State => (PlaybackState)_state;
    public int VideoTrackCount => _videoTrackCount;
    public string? AspectRatio => _aspectRatio;
    public bool SupportsMotionInterpolation => true;
    public bool SupportsVideoEnhancements => true;

    public event Action? Playing;
    public event Action? TracksChanged;
    public event Action? EndReached;
    public event Action? CacheResumed;
    public event Action<string>? EncounteredError;

    public long TimeMs
    {
        get
        {
            lock (_ctxLock)
            {
                if (_ctx == IntPtr.Zero) return -1;
                var sec = LibMpvNative.GetPropertyDouble(_ctx, "time-pos");
                return sec.HasValue && double.IsFinite(sec.Value) && sec.Value >= 0
                    ? (long)(sec.Value * 1000.0)
                    : -1;
            }
        }
        set
        {
            lock (_ctxLock)
            {
                if (_ctx == IntPtr.Zero) return;
                if (_motionActive)
                    FlushInterpolationCacheLocked();
                double sec = Math.Max(0, value) / 1000.0;
                LibMpvNative.Command(_ctx, "seek", sec.ToString("0.###", CultureInfo.InvariantCulture), "absolute");
            }
        }
    }

    public long LengthMs
    {
        get
        {
            lock (_ctxLock)
            {
                if (_ctx == IntPtr.Zero) return 0;
                var sec = LibMpvNative.GetPropertyDouble(_ctx, "duration");
                return sec.HasValue && double.IsFinite(sec.Value) && sec.Value > 0
                    ? (long)(sec.Value * 1000.0)
                    : 0;
            }
        }
    }

    public bool IsSeekable
    {
        get
        {
            lock (_ctxLock)
            {
                return _ctx != IntPtr.Zero && LibMpvNative.GetPropertyFlag(_ctx, "seekable") == true;
            }
        }
    }

    public double Position
    {
        get
        {
            lock (_ctxLock)
            {
                if (_ctx == IntPtr.Zero) return 0;
                var pct = LibMpvNative.GetPropertyDouble(_ctx, "percent-pos");
                return pct.HasValue && double.IsFinite(pct.Value)
                    ? Math.Clamp(pct.Value / 100.0, 0.0, 1.0)
                    : 0;
            }
        }
        set
        {
            lock (_ctxLock)
            {
                if (_ctx == IntPtr.Zero) return;
                if (_motionActive)
                    FlushInterpolationCacheLocked();
                double pct = Math.Clamp(value, 0.0, 1.0) * 100.0;
                LibMpvNative.Command(_ctx, "seek", pct.ToString("0.###", CultureInfo.InvariantCulture), "absolute-percent");
            }
        }
    }

    public int Volume
    {
        get => _volume;
        set
        {
            _volume = Math.Clamp(value, 0, 100);
            lock (_ctxLock)
            {
                if (_ctx != IntPtr.Zero)
                    LibMpvNative.SetPropertyDouble(_ctx, "volume", _volume);
            }
        }
    }

    public bool Mute
    {
        get => _mute;
        set
        {
            _mute = value;
            lock (_ctxLock)
            {
                if (_ctx != IntPtr.Zero)
                    LibMpvNative.SetPropertyFlag(_ctx, "mute", _mute);
            }
        }
    }

    public bool Open(PlaybackOpenOptions options)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return false;
            Interlocked.Increment(ref _sessionId);
            _stopRequested = false;
            _wasPausedForCache = false;
            _resyncing = false;
            _lastProgressCounter = 0;
            _videoTrackCount = 0;
            _state = (int)PlaybackState.Opening;

            _volume = Math.Clamp(options.Volume, 0, 100);
            _mute = options.Mute;
            LibMpvNative.SetPropertyDouble(_ctx, "volume", _volume);
            LibMpvNative.SetPropertyFlag(_ctx, "mute", _mute);
            LibMpvNative.SetPropertyDouble(_ctx, "speed", options.IsLive ? 1.0 : Math.Clamp(options.Rate, 0.25f, 4.0f));
            LibMpvNative.SetPropertyFlag(_ctx, "pause", false);
            if (options.IsLive)
            {
                LibMpvNative.SetPropertyDouble(_ctx, "cache-pause-wait", 0.5);
                LibMpvNative.SetPropertyDouble(_ctx, "cache-secs", 1.0);
                LibMpvNative.SetPropertyDouble(_ctx, "demuxer-readahead-secs", 0.5);
                LibMpvNative.SetPropertyString(_ctx, "demuxer-max-bytes", "4MiB");
                LibMpvNative.SetPropertyString(_ctx, "stream-buffer-size", "128KiB");
                LibMpvNative.SetPropertyDouble(_ctx, "network-timeout", 4.0);
            }
            else
            {
                LibMpvNative.SetPropertyDouble(_ctx, "cache-pause-wait", 2.5);
                LibMpvNative.SetPropertyDouble(_ctx, "cache-secs", 30.0);
                LibMpvNative.SetPropertyDouble(_ctx, "demuxer-readahead-secs", 20.0);
                LibMpvNative.SetPropertyString(_ctx, "demuxer-max-bytes", "128MiB");
                LibMpvNative.SetPropertyString(_ctx, "stream-buffer-size", "512KiB");
                LibMpvNative.SetPropertyDouble(_ctx, "network-timeout", 12.0);
            }
            if (_motionActive)
                FlushInterpolationCacheLocked();
            ApplyAspectLocked(options.AspectRatio);

            int r = LibMpvNative.Command(_ctx, "loadfile", options.Url, "replace");
            return r >= 0;
        }
    }

    public void Stop()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            _stopRequested = true;
            _state = (int)PlaybackState.Stopped;
            _videoTrackCount = 0;
            LibMpvNative.Command(_ctx, "stop");
        }
    }

    public void TogglePause()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            LibMpvNative.Command(_ctx, "cycle", "pause");
        }
    }

    public void SetRate(float rate)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            LibMpvNative.SetPropertyDouble(_ctx, "speed", Math.Clamp(rate, 0.25f, 4.0f));
        }
    }

    public void SetAspect(string? aspectValue, double viewportWidth, double viewportHeight)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            ApplyAspectLocked(aspectValue);
        }
    }

    void ApplyAspectLocked(string? aspectValue)
    {
        _aspectRatio = aspectValue;
        if (aspectValue == "fill")
        {
            LibMpvNative.SetPropertyFlag(_ctx, "keepaspect", false);
            LibMpvNative.SetPropertyString(_ctx, "video-aspect-override", "-1");
        }
        else if (string.IsNullOrWhiteSpace(aspectValue))
        {
            LibMpvNative.SetPropertyFlag(_ctx, "keepaspect", true);
            LibMpvNative.SetPropertyString(_ctx, "video-aspect-override", "-1");
        }
        else
        {
            LibMpvNative.SetPropertyFlag(_ctx, "keepaspect", true);
            LibMpvNative.SetPropertyString(_ctx, "video-aspect-override", aspectValue);
        }
    }

    public void SetDisplayRefreshHz(double hz)
    {
        if (!double.IsFinite(hz) || hz < 23.0 || hz > 500.0) return;
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            LibMpvNative.SetPropertyDouble(_ctx, "display-fps-override", hz);
        }
    }

    public void ApplyMotionConfig(MotionPreset preset, bool active)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            if (active && preset.InterpolationEnabled)
            {
                LibMpvNative.SetPropertyString(_ctx, "motion-algo", "gather");
                LibMpvNative.SetPropertyDouble(_ctx, "motion-strength", 0.0);
                LibMpvNative.SetPropertyDouble(_ctx, "motion-scale", preset.MotionScale);
                LibMpvNative.SetPropertyInt64(_ctx, "motion-block-size-coarse", preset.CoarseBlockSize);
                LibMpvNative.SetPropertyInt64(_ctx, "motion-block-size-fine", preset.FineBlockSize);
                LibMpvNative.SetPropertyInt64(_ctx, "motion-trace-steps", preset.TraceSteps);
                LibMpvNative.SetPropertyDouble(_ctx, "motion-inpaint-threshold", preset.InpaintThreshold);
                LibMpvNative.SetPropertyDouble(_ctx, "motion-quality-radius", preset.QualityRadius);
                LibMpvNative.SetPropertyString(_ctx, "video-sync", "display-resample-vdrop");
                LibMpvNative.SetPropertyString(_ctx, "interpolation", "motion");
                _motionActive = true;
            }
            else
            {
                LibMpvNative.SetPropertyString(_ctx, "interpolation", "no");
                LibMpvNative.SetPropertyString(_ctx, "video-sync", "audio");
                _motionActive = false;
            }
        }
    }

    public void FlushInterpolationCache()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            FlushInterpolationCacheLocked();
        }
    }

    void FlushInterpolationCacheLocked()
    {
        if (!_motionActive) return;
        LibMpvNative.SetPropertyString(_ctx, "interpolation", "no");
        LibMpvNative.SetPropertyString(_ctx, "video-sync", "audio");
        _motionActive = false;
    }

    public void ResyncAudioVideo()
    {
        int sid;
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero || _stopRequested || _resyncing) return;
            sid = _sessionId;
            _resyncing = true;
            FlushInterpolationCacheLocked();
            LibMpvNative.SetPropertyFlag(_ctx, "pause", true);
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(45).ConfigureAwait(false);
            lock (_ctxLock)
            {
                if (!_disposed && !_stopRequested && _ctx != IntPtr.Zero && _sessionId == sid)
                    LibMpvNative.SetPropertyFlag(_ctx, "pause", false);
                _resyncing = false;
            }
        });
    }

    public VideoSourceColorInfo ReadSourceColorInfo()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero)
                return new VideoSourceColorInfo(null, null, 0, 0, 0);
            string? gamma = LibMpvNative.GetPropertyString(_ctx, "video-params/gamma");
            string? prim = LibMpvNative.GetPropertyString(_ctx, "video-params/primaries");
            double sigPeak = LibMpvNative.GetPropertyDouble(_ctx, "video-params/sig-peak") ?? 0;
            int w = (int)(LibMpvNative.GetPropertyInt64(_ctx, "video-params/w") ?? 0);
            int h = (int)(LibMpvNative.GetPropertyInt64(_ctx, "video-params/h") ?? 0);
            return new VideoSourceColorInfo(gamma, prim, sigPeak, w, h);
        }
    }

    public void ApplyVideoEnhancements(VideoEnhancementPlan plan)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;

            // 1. Upscaling (strictly independent: FSR 1 shader + ewa_lanczossharp when enabled)
            LibMpvNative.SetPropertyString(_ctx, "scale", plan.ScaleFilter);
            LibMpvNative.SetPropertyDouble(_ctx, "scale-antiring", plan.EnableUpscaling ? 0.6 : 0.0);
            string shaderPath = plan.EnableUpscaling &&
                                !string.IsNullOrWhiteSpace(plan.UpscaleShaderPath) &&
                                File.Exists(plan.UpscaleShaderPath)
                ? plan.UpscaleShaderPath
                : "";
            if (shaderPath != _lastAppliedShader)
            {
                _lastAppliedShader = shaderPath;
                if (shaderPath.Length > 0)
                    LibMpvNative.Command(_ctx, "change-list", "glsl-shaders", "set", shaderPath);
                else
                    LibMpvNative.Command(_ctx, "change-list", "glsl-shaders", "clr", "");
                // Also double-check mpv didn't keep an empty path on Windows semicolons
            }

            // 2. Deblocking (strictly independent: real FFmpeg deblock filter, NOT deband)
            LibMpvNative.SetPropertyFlag(_ctx, "deband", false);
            string targetVf = plan.EnableDeblocking ? plan.DeblockVf : "";
            if (targetVf != _lastAppliedVf)
            {
                _lastAppliedVf = targetVf;
                LibMpvNative.SetPropertyString(_ctx, "vf", targetVf);
            }

            // 3. SDR->HDR inverse tone mapping (never double-converts native HDR sources)
            if (plan.EnableSdrToHdr)
            {
                LibMpvNative.SetPropertyString(_ctx, "blend-subtitles", "no");
                LibMpvNative.SetPropertyString(_ctx, "target-prim", "bt.2020");
                LibMpvNative.SetPropertyString(_ctx, "target-trc", "pq");
                LibMpvNative.SetPropertyString(_ctx, "target-peak", "400");
                LibMpvNative.SetPropertyString(_ctx, "tone-mapping", "bt.2446a");
                LibMpvNative.SetPropertyString(_ctx, "target-colorspace-hint", "yes");
                LibMpvNative.SetPropertyString(_ctx, "inverse-tone-mapping", "yes");
            }
            else if (plan.NativeHdrPassthrough)
            {
                LibMpvNative.SetPropertyString(_ctx, "inverse-tone-mapping", "no");
                LibMpvNative.SetPropertyString(_ctx, "target-prim", "auto");
                LibMpvNative.SetPropertyString(_ctx, "target-trc", "auto");
                LibMpvNative.SetPropertyString(_ctx, "target-peak", "auto");
                LibMpvNative.SetPropertyString(_ctx, "target-colorspace-hint", "yes");
            }
            else
            {
                LibMpvNative.SetPropertyString(_ctx, "inverse-tone-mapping", "no");
                LibMpvNative.SetPropertyString(_ctx, "target-prim", "auto");
                LibMpvNative.SetPropertyString(_ctx, "target-trc", "auto");
                LibMpvNative.SetPropertyString(_ctx, "target-peak", "auto");
                LibMpvNative.SetPropertyString(_ctx, "target-colorspace-hint", "no");
            }
        }
    }

    internal (string Scale, string GlslShaders, string Vf, string Deband, string InverseToneMapping, string TargetTrc, string TargetColorspaceHint, bool HasFsrPass) ReadEffectiveFilterState()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return ("", "", "", "", "", "", "", false);
            string scale = LibMpvNative.GetPropertyString(_ctx, "scale") ?? "";
            string shaders = LibMpvNative.GetPropertyString(_ctx, "glsl-shaders") ?? "";
            string vf = LibMpvNative.GetPropertyString(_ctx, "vf") ?? "";
            string deband = LibMpvNative.GetPropertyString(_ctx, "deband") ?? "";
            string itm = LibMpvNative.GetPropertyString(_ctx, "inverse-tone-mapping") ?? "";
            string trc = LibMpvNative.GetPropertyString(_ctx, "target-trc") ?? "";
            string hint = LibMpvNative.GetPropertyString(_ctx, "target-colorspace-hint") ?? "";
            bool hasFsr = false;
            if (LibMpvNative.GetPropertyNode(_ctx, "vo-passes") is Dictionary<string, object?> passes)
            {
                foreach (var kv in passes)
                {
                    if (kv.Value is not List<object?> list) continue;
                    foreach (var item in list)
                    {
                        if (item is Dictionary<string, object?> map &&
                            map.TryGetValue("desc", out var dv) &&
                            dv is string desc &&
                            desc.Contains("FSR1", StringComparison.OrdinalIgnoreCase))
                        {
                            hasFsr = true;
                            break;
                        }
                    }
                    if (hasFsr) break;
                }
            }
            return (scale, shaders, vf, deband, itm, trc, hint, hasFsr);
        }
    }

    internal bool CaptureScreenshot(string pngPath, string mode = "window")
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return false;
            return LibMpvNative.Command(_ctx, "screenshot-to-file", pngPath, mode) >= 0;
        }
    }

    public PlaybackTelemetry ReadTelemetry()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero)
                return new PlaybackTelemetry(0, 0, 0, 0, 0, 0, false);

            double srcFps = LibMpvNative.GetPropertyDouble(_ctx, "container-fps") ?? 0;
            if (srcFps <= 0)
                srcFps = LibMpvNative.GetPropertyDouble(_ctx, "estimated-vf-fps") ?? 0;
            double dispFps = LibMpvNative.GetPropertyDouble(_ctx, "display-fps") ?? 0;
            double estDispFps = LibMpvNative.GetPropertyDouble(_ctx, "estimated-display-fps") ?? 0;
            long dropped = LibMpvNative.GetPropertyInt64(_ctx, "frame-drop-count") ?? 0;
            long delayed = LibMpvNative.GetPropertyInt64(_ctx, "vo-delayed-frame-count") ?? 0;
            long mistimed = LibMpvNative.GetPropertyInt64(_ctx, "mistimed-frame-count") ?? 0;
            double avsyncMs = (LibMpvNative.GetPropertyDouble(_ctx, "avsync") ?? 0) * 1000.0;
            string codec = LibMpvNative.GetPropertyString(_ctx, "video-format") ?? "";
            if (string.IsNullOrWhiteSpace(codec))
                codec = LibMpvNative.GetPropertyString(_ctx, "video-codec") ?? "";
            string hwdec = LibMpvNative.GetPropertyString(_ctx, "hwdec-current") ?? "";
            int width = (int)(LibMpvNative.GetPropertyInt64(_ctx, "video-params/w") ?? 0);
            int height = (int)(LibMpvNative.GetPropertyInt64(_ctx, "video-params/h") ?? 0);
            bool motionPass = false;
            if (LibMpvNative.GetPropertyNode(_ctx, "vo-passes") is Dictionary<string, object?> passes &&
                passes.TryGetValue("motion", out var motionObj) &&
                motionObj is List<object?> list &&
                list.Count > 0)
            {
                motionPass = true;
            }
            return new PlaybackTelemetry(
                srcFps, dispFps, dropped, delayed, mistimed, avsyncMs, motionPass,
                codec, hwdec, width, height, estDispFps);
        }
    }

    public PlaybackTrackSnapshot ReadTracks()
    {
        var audio = new List<RawTrackInfo>();
        var subs = new List<RawTrackInfo>();
        int activeAudio = -1;
        int activeSub = -1;
        uint videoHeight = 0;
        int videoCount = 0;

        object? node;
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero)
                return new PlaybackTrackSnapshot(audio, subs, -1, -1, 0, 0);
            node = LibMpvNative.GetPropertyNode(_ctx, "track-list");
        }

        if (node is List<object?> list)
        {
            foreach (var entry in list)
            {
                if (entry is not Dictionary<string, object?> map) continue;
                var type = map.TryGetValue("type", out var tv) ? tv as string : null;
                int id = map.TryGetValue("id", out var iv) && iv is long lv ? (int)lv : -1;
                bool selected = map.TryGetValue("selected", out var sv) && sv is true;
                var lang = map.TryGetValue("lang", out var lav) ? lav as string : null;
                var title = map.TryGetValue("title", out var tiv) ? tiv as string : null;

                if (type == "audio" && id >= 0)
                {
                    audio.Add(new RawTrackInfo(id, title, lang, title));
                    if (selected) activeAudio = id;
                }
                else if (type == "sub" && id >= 0)
                {
                    subs.Add(new RawTrackInfo(id, title, lang, title));
                    if (selected) activeSub = id;
                }
                else if (type == "video")
                {
                    videoCount++;
                    if (map.TryGetValue("demux-h", out var hv) && hv is long h && h > videoHeight)
                        videoHeight = (uint)h;
                }
            }
        }

        _videoTrackCount = videoCount;
        return new PlaybackTrackSnapshot(audio, subs, activeAudio, activeSub, videoHeight, videoCount);
    }

    public bool SelectAudioTrack(int trackId)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return false;
            return LibMpvNative.SetPropertyString(_ctx, "aid", trackId < 0 ? "no" : trackId.ToString(CultureInfo.InvariantCulture)) >= 0;
        }
    }

    public bool SelectSubtitleTrack(int trackId)
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return false;
            return LibMpvNative.SetPropertyString(_ctx, "sid", trackId < 0 ? "no" : trackId.ToString(CultureInfo.InvariantCulture)) >= 0;
        }
    }

    public long ReadProgressCounter()
    {
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return _lastProgressCounter;
            if (LibMpvNative.GetPropertyFlag(_ctx, "paused-for-cache") == true)
                return _lastProgressCounter;
            long frames = LibMpvNative.GetPropertyInt64(_ctx, "estimated-frame-number") ?? 0;
            double posSec = LibMpvNative.GetPropertyDouble(_ctx, "time-pos") ?? 0;
            long counter = Math.Max(0, frames) + Math.Max(0, (long)(posSec * 100.0));
            if (counter > _lastProgressCounter) _lastProgressCounter = counter;
            return _lastProgressCounter;
        }
    }

    void SyncStateFromProperties()
    {
        if (_stopRequested) return;
        bool? pausedForCache;
        bool? paused;
        long? tracks;
        double? timePos;
        bool cacheJustResumed = false;
        lock (_ctxLock)
        {
            if (_ctx == IntPtr.Zero) return;
            pausedForCache = LibMpvNative.GetPropertyFlag(_ctx, "paused-for-cache");
            paused = LibMpvNative.GetPropertyFlag(_ctx, "pause");
            tracks = LibMpvNative.GetPropertyInt64(_ctx, "track-list/count");
            timePos = LibMpvNative.GetPropertyDouble(_ctx, "time-pos");

            if (pausedForCache == true)
            {
                _wasPausedForCache = true;
            }
            else if (_wasPausedForCache)
            {
                _wasPausedForCache = false;
                if (_motionActive) FlushInterpolationCacheLocked();
                cacheJustResumed = true;
            }
        }

        if (_resyncing)
        {
            if (cacheJustResumed) CacheResumed?.Invoke();
            return;
        }

        if (pausedForCache == true)
            _state = (int)PlaybackState.Buffering;
        else if (paused == true)
            _state = (int)PlaybackState.Paused;
        else if (timePos.HasValue && timePos.Value >= 0)
            _state = (int)PlaybackState.Playing;
        else if (tracks.HasValue && tracks.Value > 0 && State is PlaybackState.Opening or PlaybackState.Buffering)
            _state = (int)PlaybackState.Playing;

        if (cacheJustResumed)
            CacheResumed?.Invoke();
    }

    unsafe void EventLoop()
    {
        while (!_disposed)
        {
            IntPtr ctx;
            lock (_ctxLock) { ctx = _ctx; }
            if (ctx == IntPtr.Zero) break;

            var ev = LibMpvNative.mpv_wait_event(ctx, 0.2);
            if (_disposed) break;
            if (ev == null || ev->EventId == LibMpvNative.MPV_EVENT_NONE) continue;

            switch (ev->EventId)
            {
                case LibMpvNative.MPV_EVENT_SHUTDOWN:
                    return;

                case LibMpvNative.MPV_EVENT_START_FILE:
                    if (!_stopRequested)
                        _state = (int)PlaybackState.Opening;
                    break;

                case LibMpvNative.MPV_EVENT_FILE_LOADED:
                case LibMpvNative.MPV_EVENT_PLAYBACK_RESTART:
                    if (!_stopRequested)
                    {
                        SyncStateFromProperties();
                        if (_state is (int)PlaybackState.Opening or (int)PlaybackState.Idle)
                            _state = (int)PlaybackState.Playing;
                        _ = ReadTracks();
                        Playing?.Invoke();
                        TracksChanged?.Invoke();
                    }
                    break;

                case LibMpvNative.MPV_EVENT_VIDEO_RECONFIG:
                case LibMpvNative.MPV_EVENT_AUDIO_RECONFIG:
                    if (!_stopRequested)
                    {
                        _ = ReadTracks();
                        TracksChanged?.Invoke();
                    }
                    break;

                case LibMpvNative.MPV_EVENT_PROPERTY_CHANGE:
                    if (!_stopRequested)
                    {
                        SyncStateFromProperties();
                        if (ev->ReplyUserdata == 4)
                        {
                            _ = ReadTracks();
                            TracksChanged?.Invoke();
                        }
                    }
                    break;

                case LibMpvNative.MPV_EVENT_END_FILE:
                    if (ev->Data != IntPtr.Zero && !_stopRequested)
                    {
                        var ef = *(LibMpvNative.MpvEventEndFile*)ev->Data;
                        if (ef.Reason == LibMpvNative.MPV_END_FILE_REASON_STOP ||
                            ef.Reason == LibMpvNative.MPV_END_FILE_REASON_QUIT)
                            break;

                        if (ef.Reason == LibMpvNative.MPV_END_FILE_REASON_ERROR)
                        {
                            _state = (int)PlaybackState.Error;
                            EncounteredError?.Invoke(LibMpvNative.ErrorString(ef.Error));
                        }
                        else if (ef.Reason == LibMpvNative.MPV_END_FILE_REASON_EOF)
                        {
                            _state = (int)PlaybackState.Ended;
                            EndReached?.Invoke();
                        }
                    }
                    break;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        IntPtr ctx;
        lock (_ctxLock) { ctx = _ctx; }
        if (ctx != IntPtr.Zero)
            LibMpvNative.mpv_wakeup(ctx);
        try { _eventThread.Join(2000); } catch { }
        lock (_ctxLock)
        {
            if (_ctx != IntPtr.Zero)
            {
                LibMpvNative.mpv_terminate_destroy(_ctx);
                _ctx = IntPtr.Zero;
            }
        }
    }
}
