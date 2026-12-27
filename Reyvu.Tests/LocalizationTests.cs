using System.Globalization;
using Reyvu.Core;

namespace Reyvu.Tests;

[CollectionDefinition("Localization", DisableParallelization = true)]
public sealed class LocalizationCollection;

[Collection("Localization")]
public class LocalizationTests
{
    [Fact]
    public void AllKeysExistAndAreNonEmptyInAllFiveLanguages()
    {
        var languages = new[] { "tr", "en", "de", "es", "fr" };
        Assert.Equal(5, Strings.Supported.Count);
        Assert.True(Strings.AllKeys.Count > 100);

        foreach (var lang in languages)
        {
            foreach (var key in Strings.AllKeys)
            {
                Assert.True(Strings.HasKey(lang, key), $"Missing or empty key '{key}' for language '{lang}'");
            }
        }
    }

    [Fact]
    public void ResolveSystemLanguage_MapsSupportedAndFallsBackToEnglish()
    {
        Assert.Equal("tr", Strings.ResolveSystemLanguage(CultureInfo.GetCultureInfo("tr-TR")));
        Assert.Equal("en", Strings.ResolveSystemLanguage(CultureInfo.GetCultureInfo("en-GB")));
        Assert.Equal("de", Strings.ResolveSystemLanguage(CultureInfo.GetCultureInfo("de-AT")));
        Assert.Equal("es", Strings.ResolveSystemLanguage(CultureInfo.GetCultureInfo("es-MX")));
        Assert.Equal("fr", Strings.ResolveSystemLanguage(CultureInfo.GetCultureInfo("fr-CA")));
        Assert.Equal("en", Strings.ResolveSystemLanguage(CultureInfo.GetCultureInfo("ja-JP")));
    }

    [Fact]
    public void CoreFormattersAndTracks_AdaptToAllLanguages()
    {
        var prev = Strings.CurrentLanguage;
        try
        {
            var rawAudio = new[] { new RawTrackInfo(1, null, "tur"), new RawTrackInfo(2, null, "eng") };
            var rawSubs = new[] { new RawTrackInfo(3, null, "deu") };
            var ctrl = new LiveReconnectController(maxAttempts: 3);
            var t0 = new DateTime(2026, 12, 20, 20, 0, 0, DateTimeKind.Utc);
            ctrl.BeginSession(Kind.Live, t0);
            ctrl.TryScheduleReconnect("Err", t0, out _, out _);

            Strings.SetLanguage("tr");
            Assert.Equal("Türkçe", TrackFormatting.BuildAudioTracks(rawAudio)[0].Label);
            Assert.Equal("Kapalı", TrackFormatting.BuildSubtitleTracks(rawSubs)[0].Label);
            Assert.Contains("yeniden bağlanılıyor", ctrl.FormatStatus(t0));

            Strings.SetLanguage("en");
            Assert.Equal("Turkish", TrackFormatting.BuildAudioTracks(rawAudio)[0].Label);
            Assert.Equal("Off", TrackFormatting.BuildSubtitleTracks(rawSubs)[0].Label);
            Assert.Contains("reconnecting in", ctrl.FormatStatus(t0));

            Strings.SetLanguage("de");
            Assert.Equal("Türkisch", TrackFormatting.BuildAudioTracks(rawAudio)[0].Label);
            Assert.Equal("Aus", TrackFormatting.BuildSubtitleTracks(rawSubs)[0].Label);

            Strings.SetLanguage("es");
            Assert.Equal("Turco", TrackFormatting.BuildAudioTracks(rawAudio)[0].Label);
            Assert.Equal("Desactivado", TrackFormatting.BuildSubtitleTracks(rawSubs)[0].Label);

            Strings.SetLanguage("fr");
            Assert.Equal("Turc", TrackFormatting.BuildAudioTracks(rawAudio)[0].Label);
            Assert.Equal("Désactivé", TrackFormatting.BuildSubtitleTracks(rawSubs)[0].Label);
        }
        finally
        {
            Strings.SetLanguage(prev);
        }
    }

    [Fact]
    public void Catalog_AllGroupTokenWorksRegardlessOfActiveLanguage()
    {
        var prev = Strings.CurrentLanguage;
        try
        {
            var items = new[]
            {
                new Media("1", "Alpha", Kind.Live, "http://127.0.0.1/1.ts", "News"),
                new Media("2", "Beta", Kind.Live, "http://127.0.0.1/2.ts", "Sports")
            };
            foreach (var lang in new[] { "tr", "en", "de", "es", "fr" })
            {
                Strings.SetLanguage(lang);
                Assert.Equal(2, Catalog.FilterChannels(items, Catalog.AllGroupToken, "").Count);
                Assert.Equal(2, Catalog.FilterChannels(items, Strings.Get("common.all"), "").Count);
                Assert.Equal(2, Catalog.FilterAndSort(items, Catalog.AllGroupToken, "title").Count);
            }
        }
        finally
        {
            Strings.SetLanguage(prev);
        }
    }

    [Fact]
    public void Library_PersistsSettingsInSqlite()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"reyvu-settings-{Guid.NewGuid():N}.db");
        try
        {
            using (var lib = new Library(tempDb))
            {
                Assert.Null(lib.GetSetting("language"));
                lib.SetSetting("language", "de");
                Assert.Equal("de", lib.GetSetting("language"));
                lib.SetSetting("language", "fr");
                Assert.Equal("fr", lib.GetSetting("language"));
            }
            using (var reopened = new Library(tempDb))
            {
                Assert.Equal("fr", reopened.GetSetting("language"));
            }
        }
        finally
        {
            try { File.Delete(tempDb); } catch { }
        }
    }

    [Fact]
    public void MediaCaption_LocalizesSeasonEpisodeShortTag()
    {
        var prev = Strings.CurrentLanguage;
        try
        {
            var ep = new Media("ep1", "Test Ep", Kind.Series, "http://127.0.0.1/1.mp4", "Drama", Season: 2, Episode: 5);
            Strings.SetLanguage("tr");
            Assert.StartsWith("S2 B5", ep.Caption);
            Strings.SetLanguage("en");
            Assert.StartsWith("S2 E5", ep.Caption);
            Strings.SetLanguage("de");
            Assert.StartsWith("S2 F5", ep.Caption);
            Strings.SetLanguage("es");
            Assert.StartsWith("T2 E5", ep.Caption);
            Strings.SetLanguage("fr");
            Assert.StartsWith("S2 É5", ep.Caption);
        }
        finally
        {
            Strings.SetLanguage(prev);
        }
    }

    [Fact]
    public void Library_PersistsAppearanceAndMotionSettings()
    {
        using var lib = new Library(":memory:");
        lib.SetSetting("backdrop", "mica");
        lib.SetSetting("motion", "reduced");
        lib.SetSetting("rail_collapsed", "1");
        lib.SetSetting("hero_autoplay", "0");

        Assert.Equal("mica", lib.GetSetting("backdrop"));
        Assert.Equal("reduced", lib.GetSetting("motion"));
        Assert.Equal("1", lib.GetSetting("rail_collapsed"));
        Assert.Equal("0", lib.GetSetting("hero_autoplay"));
    }
}
