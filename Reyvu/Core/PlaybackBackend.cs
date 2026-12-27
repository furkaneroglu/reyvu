namespace Reyvu.Core;

public enum PlaybackEngineKind
{
    LibMpv,
    LibVlc
}

public enum PlaybackState
{
    Idle,
    Opening,
    Buffering,
    Playing,
    Paused,
    Stopped,
    Ended,
    Error
}

public sealed record PlaybackTrackSnapshot(
    IReadOnlyList<RawTrackInfo> AudioTracks,
    IReadOnlyList<RawTrackInfo> SubtitleTracks,
    int ActiveAudioId,
    int ActiveSubtitleId,
    uint VideoHeight,
    int VideoTrackCount);

public sealed record PlaybackOpenOptions(
    string Url,
    bool IsLive,
    int NetworkCachingMs = 1000,
    string? AspectRatio = null,
    double ViewportWidth = 0,
    double ViewportHeight = 0,
    float Rate = 1.0f,
    int Volume = 85,
    bool Mute = false);

public interface IPlaybackBackend : IDisposable
{
    PlaybackEngineKind EngineKind { get; }
    PlaybackState State { get; }
    long TimeMs { get; set; }
    long LengthMs { get; }
    bool IsSeekable { get; }
    double Position { get; set; }
    int Volume { get; set; }
    bool Mute { get; set; }
    int VideoTrackCount { get; }
    string? AspectRatio { get; }
    bool SupportsMotionInterpolation { get; }
    bool SupportsVideoEnhancements { get; }

    bool Open(PlaybackOpenOptions options);
    void Stop();
    void TogglePause();
    void SetRate(float rate);
    void SetAspect(string? aspectValue, double viewportWidth, double viewportHeight);
    void SetDisplayRefreshHz(double hz);
    void ApplyMotionConfig(MotionPreset preset, bool active);
    void FlushInterpolationCache();
    void ResyncAudioVideo();
    VideoSourceColorInfo ReadSourceColorInfo();
    void ApplyVideoEnhancements(VideoEnhancementPlan plan);
    PlaybackTelemetry ReadTelemetry();
    PlaybackTrackSnapshot ReadTracks();
    bool SelectAudioTrack(int trackId);
    bool SelectSubtitleTrack(int trackId);
    long ReadProgressCounter();

    event Action? Playing;
    event Action? TracksChanged;
    event Action? EndReached;
    event Action? CacheResumed;
    event Action<string>? EncounteredError;
}

public static class PlaybackBackendSelector
{
    public static PlaybackEngineKind ResolvePreferredEngine(string? envEngine, bool mpvAvailable)
    {
        var normalized = (envEngine ?? "").Trim().ToLowerInvariant();
        if (normalized is "libvlc" or "vlc")
            return PlaybackEngineKind.LibVlc;
        if (normalized is "libmpv" or "mpv")
            return mpvAvailable ? PlaybackEngineKind.LibMpv : PlaybackEngineKind.LibVlc;
        return mpvAvailable ? PlaybackEngineKind.LibMpv : PlaybackEngineKind.LibVlc;
    }

    public static IPlaybackBackend CreateWithFallback(
        PlaybackEngineKind preferred,
        Func<IPlaybackBackend> createMpv,
        Func<IPlaybackBackend> createVlc,
        out bool fellBack,
        out string? fallbackReason)
    {
        fellBack = false;
        fallbackReason = null;

        if (preferred == PlaybackEngineKind.LibMpv)
        {
            try
            {
                return createMpv();
            }
            catch (Exception ex)
            {
                fellBack = true;
                fallbackReason = $"{ex.GetType().Name}: {ex.Message}";
            }
        }

        return createVlc();
    }
}
