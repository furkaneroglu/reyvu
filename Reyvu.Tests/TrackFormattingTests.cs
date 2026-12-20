using Reyvu.Core;

namespace Reyvu.Tests;

public sealed class TrackFormattingTests
{
    [Fact]
    public void BuildsLocalizedAudioTracksAndDisambiguatesDuplicates()
    {
        var tracks = TrackFormatting.BuildAudioTracks(
        [
            new RawTrackInfo(-1, "Disable"),
            new RawTrackInfo(1, "Track 1 - [Turkish]", Language: "tur", Description: "Stereo"),
            new RawTrackInfo(2, "Track 2 - [English]", Language: "eng"),
            new RawTrackInfo(3, "Track 3 - [English]", Language: "eng")
        ]);

        Assert.Equal(3, tracks.Count);
        Assert.Equal(1, tracks[0].Id);
        Assert.Equal("Türkçe · Stereo", tracks[0].Label);
        Assert.Equal("İngilizce (1)", tracks[1].Label);
        Assert.Equal("İngilizce (2)", tracks[2].Label);
    }

    [Fact]
    public void BuildsSubtitleTracksWithDisabledOptionFirst()
    {
        var tracks = TrackFormatting.BuildSubtitleTracks(
        [
            new RawTrackInfo(-1, "Disable"),
            new RawTrackInfo(4, "Track 1 - [tr]", Language: "tr"),
            new RawTrackInfo(5, "Track 2 - [deu]", Description: "Almanca (SDH)"),
            new RawTrackInfo(6, "Track 3 - [en]", Language: "eng", Description: "English")
        ]);

        Assert.Equal(4, tracks.Count);
        Assert.Equal(-1, tracks[0].Id);
        Assert.Equal("Kapalı", tracks[0].Label);
        Assert.True(tracks[0].IsDisabled);
        Assert.Equal("Türkçe", tracks[1].Label);
        Assert.Equal("Almanca (SDH)", tracks[2].Label);
        Assert.Equal("İngilizce", tracks[3].Label);
    }
}
