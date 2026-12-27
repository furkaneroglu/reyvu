using Reyvu.Core;

namespace Reyvu.Tests;

public class VideoEnhancementTests
{
    static readonly VideoSourceColorInfo SdrSource = new("bt.1886", "bt.709", 1.0, 854, 480);
    static readonly VideoSourceColorInfo Hdr10Source = new("pq", "bt.2020", 4.9, 1920, 1080);
    static readonly VideoSourceColorInfo HlgSource = new("hlg", "bt.2020", 1.0, 1920, 1080);
    const string ShaderPath = @"D:\Reyvu\Shaders\fsr1.glsl";

    [Fact]
    public void All16Combinations_AreStrictlyIndependentOnSdrAndHdrDisplay()
    {
        for (int mask = 0; mask < 16; mask++)
        {
            bool motion = (mask & 1) != 0;
            bool upscale = (mask & 2) != 0;
            bool deblock = (mask & 4) != 0;
            bool hdr = (mask & 8) != 0;

            var req = new VideoEnhancementSettings(motion, upscale, deblock, hdr);
            var plan = VideoEnhancementPlanner.BuildPlan(req, backendSupported: true, DisplayHdrStatus.Enabled, SdrSource, ShaderPath);

            Assert.Equal(motion, plan.EnableMotion);
            Assert.Equal(upscale, plan.EnableUpscaling);
            Assert.Equal(deblock, plan.EnableDeblocking);
            Assert.Equal(hdr, plan.EnableSdrToHdr);
            Assert.False(plan.NativeHdrPassthrough);

            Assert.Equal(upscale ? ShaderPath : null, plan.UpscaleShaderPath);
            Assert.Equal(upscale ? "ewa_lanczossharp" : "spline36", plan.ScaleFilter);
            Assert.Equal(deblock ? VideoEnhancementPlanner.DefaultDeblockVf : "", plan.DeblockVf);
            Assert.Null(plan.HdrBlockReason);
            Assert.Null(plan.MotionBlockReason);
        }
    }

    [Fact]
    public void All16Combinations_NeverDoubleConvertNativeHdrSource()
    {
        foreach (var hdrSrc in new[] { Hdr10Source, HlgSource, new VideoSourceColorInfo("bt.1886", "bt.2020", 3.2, 3840, 2160) })
        {
            Assert.True(VideoEnhancementPlanner.IsSourceHdr(hdrSrc));
            for (int mask = 0; mask < 16; mask++)
            {
                var req = new VideoEnhancementSettings(
                    Motion: (mask & 1) != 0,
                    Upscaling: (mask & 2) != 0,
                    Deblocking: (mask & 4) != 0,
                    SdrToHdr: (mask & 8) != 0);
                var plan = VideoEnhancementPlanner.BuildPlan(req, backendSupported: true, DisplayHdrStatus.Enabled, hdrSrc, ShaderPath);

                Assert.False(plan.EnableSdrToHdr);
                Assert.True(plan.NativeHdrPassthrough);
                Assert.Equal("source_already_hdr", plan.HdrBlockReason);
                Assert.Equal(req.Motion, plan.EnableMotion);
                Assert.Equal(req.Upscaling, plan.EnableUpscaling);
                Assert.Equal(req.Deblocking, plan.EnableDeblocking);
            }
        }
    }

    [Fact]
    public void DisplayHdrStatus_DistinguishesUnsupportedAndDisabledInWindows()
    {
        Assert.Equal(DisplayHdrStatus.Unsupported, VideoEnhancementPlanner.ClassifyDisplayHdr(false, false));
        Assert.Equal(DisplayHdrStatus.DisabledInWindows, VideoEnhancementPlanner.ClassifyDisplayHdr(true, false));
        Assert.Equal(DisplayHdrStatus.Enabled, VideoEnhancementPlanner.ClassifyDisplayHdr(true, true));

        var req = new VideoEnhancementSettings(SdrToHdr: true);
        var pUnsup = VideoEnhancementPlanner.BuildPlan(req, true, DisplayHdrStatus.Unsupported, SdrSource, ShaderPath);
        Assert.False(pUnsup.EnableSdrToHdr);
        Assert.Equal("display_hdr_unsupported", pUnsup.HdrBlockReason);

        var pOff = VideoEnhancementPlanner.BuildPlan(req, true, DisplayHdrStatus.DisabledInWindows, SdrSource, ShaderPath);
        Assert.False(pOff.EnableSdrToHdr);
        Assert.Equal("windows_hdr_disabled", pOff.HdrBlockReason);

        var pOn = VideoEnhancementPlanner.BuildPlan(req, true, DisplayHdrStatus.Enabled, SdrSource, ShaderPath);
        Assert.True(pOn.EnableSdrToHdr);
        Assert.Null(pOn.HdrBlockReason);
    }

    [Fact]
    public void UnsupportedBackend_DisablesAllFourEnhancementsSafely()
    {
        var req = new VideoEnhancementSettings(Motion: true, Upscaling: true, Deblocking: true, SdrToHdr: true);
        var plan = VideoEnhancementPlanner.BuildPlan(req, backendSupported: false, DisplayHdrStatus.Enabled, SdrSource, ShaderPath);

        Assert.False(plan.EnableMotion);
        Assert.False(plan.EnableUpscaling);
        Assert.False(plan.EnableDeblocking);
        Assert.False(plan.EnableSdrToHdr);
        Assert.Null(plan.UpscaleShaderPath);
        Assert.Equal("", plan.DeblockVf);
        Assert.Equal("engine_unsupported", plan.HdrBlockReason);
        Assert.Equal("engine_unsupported", plan.MotionBlockReason);
    }

    [Fact]
    public void QuickSetup_Copies4ChoicesInto12IndependentSqliteKeysAndPersistsAcrossReopen()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"reyvu-enh-qs-{Guid.NewGuid():N}.db");
        try
        {
            var initial = new VideoEnhancementSettings(Motion: false, Upscaling: true, Deblocking: true, SdrToHdr: false);
            using (var lib = new Library(tempDb))
            {
                var prefs = new VideoEnhancementPreferences();
                prefs.LoadFrom(lib);
                Assert.False(prefs.IsSetupCompleted);
                Assert.Equal(12, VideoEnhancementPreferences.All12Keys.Count);

                prefs.ApplyQuickSetup(initial, lib);
                Assert.True(prefs.IsSetupCompleted);
                Assert.Equal("1", lib.GetSetting(VideoEnhancementPreferences.SetupDoneKey));

                foreach (var kind in new[] { Kind.Live, Kind.Movie, Kind.Series })
                {
                    Assert.Equal(initial, prefs.GetForKind(kind));
                    Assert.Equal("0", lib.GetSetting(VideoEnhancementPreferences.KeyFor(kind, VideoEnhancementFeature.Motion)));
                    Assert.Equal("1", lib.GetSetting(VideoEnhancementPreferences.KeyFor(kind, VideoEnhancementFeature.Upscaling)));
                    Assert.Equal("1", lib.GetSetting(VideoEnhancementPreferences.KeyFor(kind, VideoEnhancementFeature.Deblocking)));
                    Assert.Equal("0", lib.GetSetting(VideoEnhancementPreferences.KeyFor(kind, VideoEnhancementFeature.SdrToHdr)));
                }
            }

            using (var reopened = new Library(tempDb))
            {
                var loaded = new VideoEnhancementPreferences();
                loaded.LoadFrom(reopened);
                Assert.True(loaded.IsSetupCompleted);
                Assert.Equal(initial, loaded.GetForKind(Kind.Live));
                Assert.Equal(initial, loaded.GetForKind(Kind.Movie));
                Assert.Equal(initial, loaded.GetForKind(Kind.Series));
            }
        }
        finally
        {
            try { File.Delete(tempDb); } catch { }
        }
    }

    [Fact]
    public void PerKindEdit_AffectsOnlySelectedKindAndPersistsAcrossReopen()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"reyvu-enh-kind-{Guid.NewGuid():N}.db");
        try
        {
            var initial = new VideoEnhancementSettings(Motion: false, Upscaling: true, Deblocking: true, SdrToHdr: false);
            using (var lib = new Library(tempDb))
            {
                var prefs = new VideoEnhancementPreferences();
                prefs.ApplyQuickSetup(initial, lib);

                prefs.SetFeatureForKind(Kind.Live, VideoEnhancementFeature.Upscaling, false, lib);
                prefs.SetFeatureForKind(Kind.Movie, VideoEnhancementFeature.Deblocking, false, lib);
                prefs.SetFeatureForKind(Kind.Movie, VideoEnhancementFeature.SdrToHdr, true, lib);

                Assert.Equal(new VideoEnhancementSettings(false, false, true, false), prefs.GetForKind(Kind.Live));
                Assert.Equal(new VideoEnhancementSettings(false, true, false, true), prefs.GetForKind(Kind.Movie));
                Assert.Equal(initial, prefs.GetForKind(Kind.Series));
            }

            using (var reopened = new Library(tempDb))
            {
                var loaded = new VideoEnhancementPreferences();
                loaded.LoadFrom(reopened);
                Assert.Equal(new VideoEnhancementSettings(false, false, true, false), loaded.GetForKind(Kind.Live));
                Assert.Equal(new VideoEnhancementSettings(false, true, false, true), loaded.GetForKind(Kind.Movie));
                Assert.Equal(initial, loaded.GetForKind(Kind.Series));
            }
        }
        finally
        {
            try { File.Delete(tempDb); } catch { }
        }
    }

    [Fact]
    public void EvaluateUiStates_SeparatesHardwareBlocksFromTemporaryLoadPause()
    {
        var savedAllOn = new VideoEnhancementSettings(Motion: true, Upscaling: true, Deblocking: true, SdrToHdr: true);

        // LibVLC fallback blocks all 4 with engine_unsupported
        var vlcStates = VideoEnhancementPlanner.EvaluateUiStates(
            savedAllOn, backendSupported: false, fsrShaderAvailable: true, DisplayHdrStatus.Enabled);
        Assert.All(vlcStates, s =>
        {
            Assert.False(s.IsInteractive);
            Assert.Equal(EnhancementStatusKind.HardwareBlocked, s.StatusKind);
            Assert.Equal("enh.reason.engine_unsupported", s.ReasonLocalizationKey);
        });

        // Unsupported HDR vs DisabledInWindows produce distinct reasons
        var unsupHdr = VideoEnhancementPlanner.EvaluateUiStates(
            savedAllOn, backendSupported: true, fsrShaderAvailable: true, DisplayHdrStatus.Unsupported)
            .Single(s => s.Feature == VideoEnhancementFeature.SdrToHdr);
        var winOffHdr = VideoEnhancementPlanner.EvaluateUiStates(
            savedAllOn, backendSupported: true, fsrShaderAvailable: true, DisplayHdrStatus.DisabledInWindows)
            .Single(s => s.Feature == VideoEnhancementFeature.SdrToHdr);
        Assert.False(unsupHdr.IsInteractive);
        Assert.False(winOffHdr.IsInteractive);
        Assert.Equal("enh.reason.hdr_unsupported", unsupHdr.ReasonLocalizationKey);
        Assert.Equal("enh.reason.hdr_windows_off", winOffHdr.ReasonLocalizationKey);
        Assert.NotEqual(unsupHdr.ReasonLocalizationKey, winOffHdr.ReasonLocalizationKey);

        // Temporarily paused motion due to load keeps IsInteractive=true and SavedEnabled=true
        var pausedStates = VideoEnhancementPlanner.EvaluateUiStates(
            savedAllOn, backendSupported: true, fsrShaderAvailable: false, DisplayHdrStatus.Enabled,
            sourceAlreadyHdr: true, motionTemporarilyPaused: true, motionTier: MotionQualityTier.TemporarilyPaused,
            targetDisplayHz: 144, sourceFps: 30);

        var motion = pausedStates.Single(s => s.Feature == VideoEnhancementFeature.Motion);
        Assert.True(motion.SavedEnabled);
        Assert.True(motion.IsInteractive);
        Assert.Equal(EnhancementStatusKind.TemporarilyPaused, motion.StatusKind);
        Assert.Equal("enh.reason.motion_paused_load", motion.ReasonLocalizationKey);

        var upscale = pausedStates.Single(s => s.Feature == VideoEnhancementFeature.Upscaling);
        Assert.False(upscale.IsInteractive);
        Assert.Equal(EnhancementStatusKind.HardwareBlocked, upscale.StatusKind);
        Assert.Equal("enh.reason.shader_missing", upscale.ReasonLocalizationKey);

        var hdrNative = pausedStates.Single(s => s.Feature == VideoEnhancementFeature.SdrToHdr);
        Assert.True(hdrNative.IsInteractive);
        Assert.Equal(EnhancementStatusKind.NativeHdrActive, hdrNative.StatusKind);
        Assert.Equal("enh.reason.hdr_source_native", hdrNative.ReasonLocalizationKey);
    }

    [Fact]
    public void EnhancementScopeFormatting_WorksInAllFiveLanguages()
    {
        var prev = Strings.CurrentLanguage;
        try
        {
            foreach (var lang in new[] { "tr", "en", "de", "es", "fr" })
            {
                Strings.SetLanguage(lang);
                var liveName = Strings.Get("common.live_name");
                var formatted = Strings.Format("enh.scope_fmt", liveName);
                Assert.Contains(liveName, formatted);
                Assert.NotEqual(Strings.Get("enh.reason.hdr_unsupported"), Strings.Get("enh.reason.hdr_windows_off"));
            }
        }
        finally
        {
            Strings.SetLanguage(prev);
        }
    }
}
