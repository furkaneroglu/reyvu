using Reyvu.Core;

namespace Reyvu.Tests;

public class PlaybackBackendTests
{
    sealed class FakeBackend : IPlaybackBackend
    {
        public PlaybackEngineKind EngineKind { get; }
        public PlaybackState State { get; set; } = PlaybackState.Idle;
        public long TimeMs { get; set; }
        public long LengthMs => 60000;
        public bool IsSeekable => true;
        public double Position { get; set; }
        public int Volume { get; set; } = 80;
        public bool Mute { get; set; }
        public int VideoTrackCount => 1;
        public string? AspectRatio { get; private set; }
        public bool SupportsMotionInterpolation => EngineKind == PlaybackEngineKind.LibMpv;
        public bool SupportsVideoEnhancements => EngineKind == PlaybackEngineKind.LibMpv;
        public bool Disposed { get; private set; }

        public event Action? Playing;
        public event Action? TracksChanged;
        public event Action? EndReached;
        public event Action? CacheResumed { add { } remove { } }
        public event Action<string>? EncounteredError;

        public FakeBackend(PlaybackEngineKind kind) => EngineKind = kind;
        public bool Open(PlaybackOpenOptions options) { State = PlaybackState.Playing; Playing?.Invoke(); return true; }
        public void Stop() => State = PlaybackState.Stopped;
        public void TogglePause() => State = State == PlaybackState.Playing ? PlaybackState.Paused : PlaybackState.Playing;
        public void SetRate(float rate) { }
        public void SetAspect(string? aspectValue, double viewportWidth, double viewportHeight) => AspectRatio = aspectValue;
        public void SetDisplayRefreshHz(double hz) { }
        public void ApplyMotionConfig(MotionPreset preset, bool active) { }
        public void FlushInterpolationCache() { }
        public void ResyncAudioVideo() { }
        public VideoSourceColorInfo ReadSourceColorInfo() => new("bt.1886", "bt.709", 1.0, 1280, 720);
        public void ApplyVideoEnhancements(VideoEnhancementPlan plan) { }
        public PlaybackTelemetry ReadTelemetry() => new(30, 60, 0, 0, 0, 0, false);
        public PlaybackTrackSnapshot ReadTracks() => new([], [], -1, -1, 1080, 1);
        public bool SelectAudioTrack(int trackId) { TracksChanged?.Invoke(); return true; }
        public bool SelectSubtitleTrack(int trackId) { TracksChanged?.Invoke(); return true; }
        public long ReadProgressCounter() => 1;
        public void TriggerEnd() => EndReached?.Invoke();
        public void TriggerError(string msg) => EncounteredError?.Invoke(msg);
        public void Dispose() => Disposed = true;
    }

    [Theory]
    [InlineData(null, true, PlaybackEngineKind.LibMpv)]
    [InlineData("", true, PlaybackEngineKind.LibMpv)]
    [InlineData(null, false, PlaybackEngineKind.LibVlc)]
    [InlineData("libmpv", true, PlaybackEngineKind.LibMpv)]
    [InlineData("mpv", true, PlaybackEngineKind.LibMpv)]
    [InlineData("libmpv", false, PlaybackEngineKind.LibVlc)]
    [InlineData("libvlc", true, PlaybackEngineKind.LibVlc)]
    [InlineData("vlc", true, PlaybackEngineKind.LibVlc)]
    public void ResolvePreferredEngine_RespectsEnvAndAvailability(string? env, bool mpvAvailable, PlaybackEngineKind expected)
    {
        var actual = PlaybackBackendSelector.ResolvePreferredEngine(env, mpvAvailable);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void CreateWithFallback_ReturnsMpvWhenInitSucceeds()
    {
        bool vlcCalled = false;
        using var chosen = PlaybackBackendSelector.CreateWithFallback(
            PlaybackEngineKind.LibMpv,
            () => new FakeBackend(PlaybackEngineKind.LibMpv),
            () => { vlcCalled = true; return new FakeBackend(PlaybackEngineKind.LibVlc); },
            out bool fellBack,
            out string? reason);

        Assert.Equal(PlaybackEngineKind.LibMpv, chosen.EngineKind);
        Assert.False(fellBack);
        Assert.Null(reason);
        Assert.False(vlcCalled);
    }

    [Fact]
    public void CreateWithFallback_FallsBackToVlcWhenMpvInitThrows()
    {
        using var chosen = PlaybackBackendSelector.CreateWithFallback(
            PlaybackEngineKind.LibMpv,
            () => throw new FileNotFoundException("libmpv-2.dll missing"),
            () => new FakeBackend(PlaybackEngineKind.LibVlc),
            out bool fellBack,
            out string? reason);

        Assert.Equal(PlaybackEngineKind.LibVlc, chosen.EngineKind);
        Assert.True(fellBack);
        Assert.NotNull(reason);
        Assert.Contains("FileNotFoundException", reason);
    }

    [Fact]
    public void CreateWithFallback_SkipsMpvWhenVlcPreferred()
    {
        bool mpvCalled = false;
        using var chosen = PlaybackBackendSelector.CreateWithFallback(
            PlaybackEngineKind.LibVlc,
            () => { mpvCalled = true; return new FakeBackend(PlaybackEngineKind.LibMpv); },
            () => new FakeBackend(PlaybackEngineKind.LibVlc),
            out bool fellBack,
            out string? reason);

        Assert.Equal(PlaybackEngineKind.LibVlc, chosen.EngineKind);
        Assert.False(fellBack);
        Assert.Null(reason);
        Assert.False(mpvCalled);
    }

    [Fact]
    public void TrackFormatting_FormatsMpvStyleTracks()
    {
        var prev = Strings.CurrentLanguage;
        try
        {
            Strings.SetLanguage("tr");
            var audio = TrackFormatting.BuildAudioTracks([
                new RawTrackInfo(1, null, "tur", null),
                new RawTrackInfo(2, "Stereo", "eng", "Stereo")
            ]);
            Assert.Equal(2, audio.Count);
            Assert.Equal("Türkçe", audio[0].Label);
            Assert.Contains("İngilizce", audio[1].Label);

            var subs = TrackFormatting.BuildSubtitleTracks([
                new RawTrackInfo(1, null, "tur", null),
                new RawTrackInfo(2, null, "eng", null)
            ]);
            Assert.Equal(3, subs.Count);
            Assert.True(subs[0].IsDisabled);
            Assert.Equal("Türkçe", subs[1].Label);
            Assert.Equal("İngilizce", subs[2].Label);
        }
        finally
        {
            Strings.SetLanguage(prev);
        }
    }
}
