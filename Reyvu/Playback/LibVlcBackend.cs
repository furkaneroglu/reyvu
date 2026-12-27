using LibVLCSharp.Shared;
using LibVLCSharp.WPF;
using Reyvu.Core;

namespace Reyvu.Playback;

public sealed class LibVlcBackend : IPlaybackBackend
{
    readonly VideoView _videoView;
    readonly LibVLC _engine;
    readonly object _disposeLock = new();
    Task _disposalChain = Task.CompletedTask;
    MediaPlayer? _player;
    string? _aspectRatio;
    bool _disposed;

    public LibVlcBackend(VideoView videoView)
    {
        _videoView = videoView;
        LibVLCSharp.Shared.Core.Initialize();
        bool useGpu = Environment.GetEnvironmentVariable("REYVU_GPU") == "1";
        _engine = new LibVLC(
            useGpu ? "--avcodec-hw=any" : "--avcodec-hw=none",
            "--avcodec-threads=1",
            "--no-video-title-show",
            "--no-snapshot-preview",
            "--no-video-on-top",
            "--mouse-hide-timeout=3000");
        EnsurePlayer();
    }

    public PlaybackEngineKind EngineKind => PlaybackEngineKind.LibVlc;
    public string? AspectRatio => _aspectRatio;
    public int VideoTrackCount => _player?.VideoTrackCount ?? 0;
    public bool SupportsMotionInterpolation => false;
    public bool SupportsVideoEnhancements => false;

    public PlaybackState State => _player?.State switch
    {
        VLCState.NothingSpecial => PlaybackState.Idle,
        VLCState.Opening => PlaybackState.Opening,
        VLCState.Buffering => PlaybackState.Buffering,
        VLCState.Playing => PlaybackState.Playing,
        VLCState.Paused => PlaybackState.Paused,
        VLCState.Stopped => PlaybackState.Stopped,
        VLCState.Ended => PlaybackState.Ended,
        VLCState.Error => PlaybackState.Error,
        _ => PlaybackState.Idle
    };

    public long TimeMs
    {
        get => _player?.Time ?? -1;
        set { if (_player != null) _player.Time = Math.Max(0, value); }
    }

    public long LengthMs => _player?.Length ?? 0;
    public bool IsSeekable => _player?.IsSeekable == true;

    public double Position
    {
        get => _player?.Position ?? 0;
        set { if (_player != null) _player.Position = (float)Math.Clamp(value, 0.0, 1.0); }
    }

    public int Volume
    {
        get => _player?.Volume ?? 0;
        set { if (_player != null) _player.Volume = Math.Clamp(value, 0, 100); }
    }

    public bool Mute
    {
        get => _player?.Mute ?? false;
        set { if (_player != null) _player.Mute = value; }
    }

    public event Action? Playing;
    public event Action? TracksChanged;
    public event Action? EndReached;
    public event Action? CacheResumed { add { } remove { } }
    public event Action<string>? EncounteredError;

    MediaPlayer EnsurePlayer()
    {
        if (_player != null) return _player;
        bool useGpu = Environment.GetEnvironmentVariable("REYVU_GPU") == "1";
        var mp = new MediaPlayer(_engine)
        {
            EnableHardwareDecoding = useGpu,
            EnableKeyInput = false,
            EnableMouseInput = false,
            AspectRatio = null,
            Scale = 0
        };
        mp.EncounteredError += (_, _) => EncounteredError?.Invoke(Strings.Get("reconnect.error"));
        mp.EndReached += (_, _) => EndReached?.Invoke();
        mp.Playing += (_, _) => Playing?.Invoke();
        mp.ESAdded += (_, _) => TracksChanged?.Invoke();
        mp.ESDeleted += (_, _) => TracksChanged?.Invoke();
        mp.ESSelected += (_, _) => TracksChanged?.Invoke();
        _player = mp;
        _videoView.MediaPlayer = mp;
        return mp;
    }

    void EnqueueDispose(MediaPlayer old)
    {
        lock (_disposeLock)
        {
            _disposalChain = _disposalChain.ContinueWith(_ =>
            {
                try { old.Stop(); } catch { }
                try { old.Dispose(); } catch { }
            }, TaskScheduler.Default);
        }
    }

    public void PrepareReconnectRecycle(bool forceBackgroundDispose)
    {
        if (_player == null) return;
        if (forceBackgroundDispose)
        {
            var old = _player;
            _player = null;
            _videoView.MediaPlayer = null;
            EnqueueDispose(old);
        }
    }

    public bool Open(PlaybackOpenOptions options)
    {
        var mp = EnsurePlayer();
        if (_videoView.MediaPlayer != mp) _videoView.MediaPlayer = mp;

        using var media = new LibVLCSharp.Shared.Media(_engine, new Uri(options.Url));
        media.AddOption($":network-caching={Math.Max(100, options.NetworkCachingMs)}");
        if (!mp.Play(media))
            return false;

        mp.Volume = Math.Clamp(options.Volume, 0, 100);
        mp.Mute = options.Mute;
        SetAspect(options.AspectRatio, options.ViewportWidth, options.ViewportHeight);
        if (!options.IsLive && Math.Abs(options.Rate - 1.0f) > 0.01f)
            try { mp.SetRate(options.Rate); } catch { }
        return true;
    }

    public void Stop()
    {
        try { _player?.Stop(); } catch { }
    }

    public void TogglePause()
    {
        try { _player?.Pause(); } catch { }
    }

    public void SetRate(float rate)
    {
        try { _player?.SetRate(rate); } catch { }
    }

    public void SetAspect(string? aspectValue, double viewportWidth, double viewportHeight)
    {
        _aspectRatio = aspectValue;
        if (_player == null) return;
        if (aspectValue == "fill")
        {
            _player.AspectRatio = null;
            _player.CropGeometry = null;
            if (viewportWidth > 0 && viewportHeight > 0)
                _player.AspectRatio = $"{(int)viewportWidth}:{(int)viewportHeight}";
        }
        else
        {
            _player.CropGeometry = null;
            _player.AspectRatio = aspectValue;
        }
        _player.Scale = 0;
    }

    public void SetDisplayRefreshHz(double hz) { }
    public void ApplyMotionConfig(MotionPreset preset, bool active) { }
    public void FlushInterpolationCache() { }
    public VideoSourceColorInfo ReadSourceColorInfo() => new(null, null, 0, 0, 0);
    public void ApplyVideoEnhancements(VideoEnhancementPlan plan) { }

    public PlaybackTelemetry ReadTelemetry()
    {
        long lost = 0;
        try
        {
            using var m = _player?.Media;
            if (m != null) lost = Math.Max(0, m.Statistics.LostPictures);
        }
        catch { }
        return new PlaybackTelemetry(0, 0, lost, 0, 0, 0, false);
    }

    public PlaybackTrackSnapshot ReadTracks()
    {
        var rawAudio = new List<RawTrackInfo>();
        var rawSubs = new List<RawTrackInfo>();
        var metaById = new Dictionary<int, (string? Lang, string? Desc)>();
        uint videoHeight = 0;
        int activeAudio = -1;
        int activeSub = -1;

        if (_player == null)
            return new PlaybackTrackSnapshot(rawAudio, rawSubs, -1, -1, 0, 0);

        try
        {
            using var activeMedia = _player.Media;
            var mTracks = activeMedia?.Tracks;
            if (mTracks != null)
            {
                foreach (var mt in mTracks)
                {
                    if (mt.TrackType is TrackType.Audio or TrackType.Text)
                        metaById[mt.Id] = (mt.Language, mt.Description);
                    else if (mt.TrackType == TrackType.Video && mt.Data.Video.Height > videoHeight)
                        videoHeight = mt.Data.Video.Height;
                }
            }
        }
        catch { }

        try
        {
            var descs = _player.AudioTrackDescription;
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

        try
        {
            var descs = _player.SpuDescription;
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

        try { activeAudio = _player.AudioTrack; } catch { }
        try { activeSub = _player.Spu; } catch { }
        return new PlaybackTrackSnapshot(rawAudio, rawSubs, activeAudio, activeSub, videoHeight, VideoTrackCount);
    }

    public bool SelectAudioTrack(int trackId)
    {
        try { return _player?.SetAudioTrack(trackId) ?? false; } catch { return false; }
    }

    public bool SelectSubtitleTrack(int trackId)
    {
        try { return _player?.SetSpu(trackId) ?? false; } catch { return false; }
    }

    public void ResyncAudioVideo() { }

    public long ReadProgressCounter()
    {
        try
        {
            using var m = _player?.Media;
            if (m == null) return 0;
            var st = m.Statistics;
            return Math.Max(0L, st.DecodedVideo) + Math.Max(0L, st.DecodedAudio) + Math.Max(0L, st.DemuxReadBytes);
        }
        catch
        {
            return 0;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_player != null)
        {
            var p = _player;
            _player = null;
            try { _videoView.MediaPlayer = null; } catch { }
            try { p.Stop(); } catch { }
            try { p.Dispose(); } catch { }
        }
        Task drain;
        lock (_disposeLock) { drain = _disposalChain; }
        try { drain.Wait(3000); } catch { }
        try { _engine.Dispose(); } catch { }
    }
}
