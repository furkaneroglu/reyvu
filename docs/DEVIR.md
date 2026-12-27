# Reyvu v1.0.0-rc.5 · Devir notları

## Mevcut durum

**`v1.0.0-rc.5`** sürüm adayı yerel olarak derlendi, test edildi, paketlendi ve GitHub ön sürümü (`prerelease`) olarak yayınlandı (`release/Reyvu-v1.0-RC5/`, `release/Reyvu-1.0.0-rc.5-win-x64.zip`, `release/Reyvu-1.0.0-rc.5-Setup-win-x64.exe`, `release/SHA256SUMS-v1.0.0-rc.5.txt`, [Reyvu-1.0-RC5.md](Reyvu-1.0-RC5.md)). GitHub’daki son kararlı yayın `v0.5.0`’dır.

> Not: `release/Reyvu-v1.0-RC4/` paketi ve `%LOCALAPPDATA%\Reyvu\` kullanıcı profili korunmuştur; masaüstü kısayolu `release/Reyvu-v1.0-RC5/Reyvu.exe` hedefine güncellendi.

## v1.0.0-rc.5 doğrulama ve paketleme kanıtları (28 Aralık 2026)

- **A/V senkron & MEMC kararlılık kök çözümü:** Kalıcı disk `gpu-shader-cache` (`93` önbellek dosyası; ilk `motion` açılışındaki ~850–1.400 ms HLSL→DXBC derleme donmasını giderir), `video-sync=display-resample-vdrop` (hızlanma/ağır çekim yerine geç kare atma), `d3d11-sync-interval=1`, `swapchain-depth=3`, `DISPLAYCONFIG_RATIONAL` kesirli monitör Hz (`199,999 Hz` / `143,997 Hz`), büyütülmüş VOD önbelleği (`30 sn` / `128 MiB`), `CacheResumed` + duraklat/devam flush, `|A/V| ≥ 150 ms` 2 sn hızlı MEMC duraklatması ve `|A/V| ≥ 280 ms` 3 sn sessiz 45 ms `ResyncAudioVideo`.
- **Derleme & xUnit:** Debug ve Release derleme **0 uyarı, 0 hata**; Debug ve Release `Reyvu.Tests` **111/111 geçti**.
- **WPF `Smoke.cs` (RC5 son baytlar, birincil monitöre sabitli):** **`LibMpv` 164 OK / 0 FAIL / PASS** (`50/50` medyan `75 ms`, maks `102 ms`, `SHADER_CACHE_FILES=93`, `199,999 Hz` / `143,997 Hz`, `avsync -0,05 ms`); **`LibVlc` geri dönüşü 146 OK / 0 FAIL / PASS** (`50/50` medyan `1023 ms`, maks `1067 ms`).
- **Paketleme & başlatma:** `release/Reyvu-v1.0-RC5/` (`DemoJpgs=0`, `ProductVersion=1.0.0-rc.5`, `RC5_LAUNCH_ALIVE=True RESPONDING=True`), ZIP (`158,9 MB`, SHA-256 `c378ef95...`), Inno Setup 7.1.1 `.exe` (`101,0 MB`, SHA-256 `b05aec11...`), `SHA256SUMS-v1.0.0-rc.5.txt`.
- **Not:** 30 dakikalık `libmpv` soak testi (`REYVU_SOAK=1`) **`v1.0.0-rc.2`** üzerinde koşulmuştur (`PASS`, `1800 s`); RC5’te yeniden koşulmamıştır. Ayrıntılar: [Reyvu-1.0-RC5.md](Reyvu-1.0-RC5.md).

## v1.0.0-rc.4 doğrulama ve paketleme kanıtları (28 Aralık 2026)

- **Kullanıcı geri bildirimi iyileştirmeleri:** M3U/Xtream gelişmiş dizi algılama + bölüm araması + alaka/dengeli ilk 500 sonuç sıralaması (`SelectBalancedPage`), sol alt köşe kalıcı son eşitleme zamanı & **Şimdi eşitle** kartı, standart `2:3`/`16:9` yüksek kaliteli kapaklar (`BitmapScalingMode.Fant`, upscale engeli, `<80×64` reddi, `LetterboxBlur`), sıralamadan tamamen ayrı tam genişlikli cam **Türler** paneli (+ `Yüksek IMDb` sıralaması), gerçek IMDb puan rozetleri (Xtream/M3U/Demo) ve 15 yeni 5 dilli metin.
- **Derleme & xUnit:** Debug ve Release derleme **0 uyarı, 0 hata**; Debug ve Release `Reyvu.Tests` **109/109 geçti** (`14` yeni `CatalogEnhancementsTests` dahil).
- **WPF `Smoke.cs` (RC4 son baytlar, birincil monitöre sabitli):** **`LibMpv` 164 OK / 0 FAIL / PASS** (`50/50` medyan `67 ms`, maks `95 ms`, bellek `319→304 MB`, handle `1124→925`); **`LibVlc` geri dönüşü 146 OK / 0 FAIL / PASS** (`50/50` medyan `1039 ms`, maks `1072 ms`, bellek `297→284 MB`, handle `1439→1376`). Görseller (`v11_cinema_genres.png`, `v11_search_series.png`, `v11_rail_sync.png`) doğrulandı.
- **Paketleme & başlatma:** `release/Reyvu-v1.0-RC4/` (`DemoJpgs=0`, `ProductVersion=1.0.0-rc.4`, `RC4_LAUNCH_ALIVE=True RESPONDING=True`), ZIP (`158,9 MB`, SHA-256 `c5b56e43...`), Inno Setup 7.1.1 `.exe` (`101,0 MB`, SHA-256 `6beb6f8f...`), `SHA256SUMS-v1.0.0-rc.4.txt`.
- **Not:** 30 dakikalık `libmpv` soak testi (`REYVU_SOAK=1`) **`v1.0.0-rc.2`** üzerinde koşulmuştur (`PASS`, `1800 s`); RC4’te yeniden koşulmamıştır. Ayrıntılar: [Reyvu-1.0-RC4.md](Reyvu-1.0-RC4.md).

## v1.0.0-rc.3 doğrulama ve paketleme kanıtları (27 Aralık 2026)

- **Sürüm & kurulum betiği:** `Reyvu/Reyvu.csproj`, `Reyvu/MainWindow.xaml` (`v1.0 RC3`) ve `installer/Reyvu.iss` `1.0.0-rc.3` olarak güncellendi; Inno Setup 7.1.1'de eskimiş `LZMAUseSeparateProcess=yes` yönergesi kaldırıldı.
- **Derleme & xUnit:** Debug ve Release derleme **0 uyarı, 0 hata**; Debug ve Release `Reyvu.Tests` **95/95 geçti** (`0 başarısız, 0 atlanan`).
- **WPF `Smoke.cs` (RC3 son baytlar, birincil monitöre sabitli):** **`LibMpv` 158 OK / 0 FAIL / PASS** (`50/50` medyan `70 ms`, maks `94 ms`, bellek `345→313 MB`, handle `1129→930`); **`LibVlc` geri dönüşü 140 OK / 0 FAIL / PASS** (`50/50` medyan `1032 ms`, maks `1054 ms`, bellek `296→279 MB`, handle `1430→1371`). Görsel: `v10_stats_hud.png` doğrulandı (`v1.0 RC3` rozeti + tek satırlık HUD).
- **Paketleme & başlatma:** `release/Reyvu-v1.0-RC3/` (`DemoJpgs=0`, `ProductVersion=1.0.0-rc.3`, `RC3_LAUNCH_ALIVE=True RESPONDING=True`), ZIP (`158,9 MB`, SHA-256 `4fa4dcb7...`), Inno Setup 7.1.1 `.exe` (`101,0 MB`, SHA-256 `47075110...`), `SHA256SUMS-v1.0.0-rc.3.txt`.
- **Not:** 30 dakikalık `libmpv` soak testi (`REYVU_SOAK=1`) **`v1.0.0-rc.2`** üzerinde koşulmuştur (`PASS`, `1800 s`); RC3'te yeniden koşulmamıştır. Ayrıntılar: [Reyvu-1.0-RC3.md](Reyvu-1.0-RC3.md).

## v1.0.0 Özellik Paketi (Mini-Player PiP, EPG Zaman Çizelgesi, Canlı FPS/Filtre HUD — 27 Aralık 2026)

- **Canlı FPS & Teknik İstatistik HUD (`I`) + Etkin Filtre Rozetleri:** `Reyvu/Core/PlaybackStats.cs` (`PlaybackStatsFormatter`, `ActiveEnhancementBadge`), `MotionControl.cs` / `LibMpvBackend.cs` (codec, `hwdec`, çözünürlük, `estimated-display-fps`). Oynatıcı başlığında yalnız etkin/duraklatılmış rozetler (`FSR 1`, `DEBLOCK`, `SDR→HDR`, `HDR`, `MEMC · Hz` / `MEMC · Duraklatıldı`), `I` tuşuyla veya Ayarlar menüsünden açılan tek satırlık HUD (tam ekranda overlay içinde korunur).
- **Pencere İçi Mini-Player / PiP (`P`):** `MiniPlayerLayout` (sağ alt `296–384 × 210–286 DIP`, `880×560` uyumlu), `Go()` sekme geçişlerinde ve detay açılışında oynatmayı kesmeden sürdürür; çift tık veya `Esc`/`P`/büyüt düğmesiyle geri döner.
- **Sanallaştırılmış EPG Zaman Çizelgesi Rehberi (`G`):** `Reyvu/Core/EpgTimeline.cs` + `Reyvu/UI/Controls/EpgTimelineView.cs` (`EpgTrackPanel` oranlı blok yerleşimi, 6 × 30 dk dilim, kırmızı Şimdi çizgisi, Türkçe kanal/program araması, `"Yalnızca rehberli"`, `±2 sa` kaydırma, doğrudan kanal açma, rehbersiz kanalda uydurma veri olmadan *"Yayın akışı verisi yok"* satırı).
- **5 dil (`tr`/`en`/`de`/`es`/`fr`):** 31 yeni `pip.*`, `hud.*`, `epg_grid.*`, `shortcuts.*` anahtarı eklendi.
- **Durum:** `v1.0.0-rc.3` ön sürümü olarak yayınlandı.

## Aşama 7 doğrulama kanıtları (27 Aralık 2026)

- **Sürüm & lisans:** `Reyvu/Reyvu.csproj`, `MainWindow.xaml` ve `installer/Reyvu.iss` `1.0.0-rc.2` olarak güncellendi; `LICENSE` ve yeni `THIRD-PARTY-NOTICES.md` çıktıya eklendi (GPL-3.0 §6 uyarınca herkese açık ikili dağıtımdan önce sabit commit kaynak arşivleri eklenmelidir).
- **Derleme & birim testleri:** Debug ve Release derleme **0 uyarı, 0 hata**; Debug ve Release `Reyvu.Tests` **89/89 geçti**.
- **30 dakikalık `libmpv` uzun oynatma (`REYVU_SOAK=1`):** **PASS** (`1800 s`, `media_ms=1800000`, `libmpv-2.dll` yüklü; WS `249,2 → 273,9 MB`, Private `223,7 → 246,9 MB`, Handles `906 → 969`; hiç takılma yok, `~24 MB` bellek artışının uzun kullanımda izlenmesi önerilir).
- **Paketleme & başlatma:** `release/Reyvu-v1.0-RC2/` (`DemoJpgs=0`, `ProductVersion=1.0.0-rc.2`, `RC2_LAUNCH_ALIVE=True RESPONDING=True`), ZIP (`158,9 MB`), Inno Setup 7.1.1 `.exe` (`100,9 MB`), `SHA256SUMS-v1.0.0-rc.2.txt`.
- **RC2 yeniden paketleme `Smoke.cs` notu:** Sürüm/lisans güncellemesi sonrası koşuda `LibMpv` penceresi `\\.\DISPLAY2` (`144 Hz`, HDR kapalı) üzerinde açıldığından 3 test buna bağlı kaldı (`137 OK / 3 FAIL`, `50/50` medyan `79 ms`, tüm `Stage6` **PASS**); `LibVlc` koşusunda iz menüsü açıkken odak kaybına bağlı 1 kontrol düştü (`123 OK / 1 FAIL`, `50/50` medyan `1032 ms`). Aynı kodun `DISPLAY1` üzerindeki Stage 6 koşusu **`142/142 PASS`** (`LibMpv`) ve **`124/124 PASS`** (`LibVlc`).
- Ayrıntılı GPU/sürücü/monitör matrisi, denenmemiş AMD/Intel/60–120 Hz donanımlar ve gerçek IPTV kabul listesi: [Reyvu-1.0-RC2.md](Reyvu-1.0-RC2.md).

## Aşama 6 doğrulama kanıtları (27 Aralık 2026)

- `Reyvu/Core/Library.cs` (`SetSettings` işlemsel toplu SQLite kaydı), `Reyvu/Core/VideoEnhancements.cs` (`VideoEnhancementPreferences`: ilk kurulum `4 → 12` ayrı anahtar `enh.<live|movie|series>.<motion|upscaling|deblocking|sdr_to_hdr>` + `enh.setup_done`; `VideoEnhancementPlanner.EvaluateUiStates` donanım engeli vs geçici yük duraklatması ayrımı).
- `Reyvu/Core/Localization.cs`: 29 yeni `enh.*` anahtarı 5 dilde (`tr`/`en`/`de`/`es`/`fr`) eksiksiz eklendi (`Bu ekran HDR desteklemiyor.` ve `Windows’ta HDR kapalı.` ayrı).
- `Reyvu/Sources.cs`, `Reyvu/MainWindow.xaml`, `Reyvu/MainWindow.xaml.cs`, `Reyvu/Playback.cs`: Tek pencereli `ShowQuickSetupModalAsync` (ilk açılış + Ayarlar'dan yeniden açma), mevcut 44px `PlayerControls` çubuğunu koruyan kaydırılabilir `AudioPopup` (etkin içerik türü rozeti + `SizeChanged` uyumlu `MaxHeight`), içerik türü geçişinde ilgili tercihin uygulanması.
- `dotnet build Reyvu -c Debug` & `-c Release`: **0 uyarı, 0 hata**.
- `dotnet test Reyvu.Tests` (Debug & Release): **89/89 geçti** (4 yeni Stage 6 testi).
- İzole WPF `Smoke.cs`: **`LibMpv` 142 OK / 0 FAIL / PASS** (`windows=1[MainWindow]`, `4 → 12` SQLite kopyalama, `Canlı TV` / `Film` / `Dizi` izolasyonu, `Film` geçişinde `hasFsr=True`, geçici yük duraklatması ≠ `windows_hdr_disabled`, gerçek SQLite yeniden açılış kalıcılığı, `880×560` `maxH=430`, `Esc` odak dönüşü, 5 dil, `50/50` medyan `68 ms`) ve **`LibVlc` geri dönüşü 124 OK / 0 FAIL / PASS** (`fallback=True`, `engine_unsupported` gerekçesi, `maxH=430`, `50/50` medyan `1051 ms`).

## Aşama 5 doğrulama kanıtları (27 Aralık 2026)

- `Reyvu/Core/VideoEnhancements.cs` (`VideoEnhancementPlanner` 16 bağımsız kombinasyon, `DisplayHdrStatus`: `Unsupported`/`DisabledInWindows`/`Enabled`, HDR10/HLG passthrough), `Reyvu/Shaders/fsr1.glsl` (MIT AMD FSR 1 EASU + hafif RCAS, sadece büyütmede `//!WHEN OUTPUT.w LUMA.w >`), `DisplayMonitorInfo.cs` (`DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO`), `LibMpvBackend` (gerçek `lavfi deblock`, `change-list glsl-shaders`, `inverse-tone-mapping` + `bt.2446a` + `pq` + `target-colorspace-hint`).
- `dotnet build Reyvu -c Debug` & `-c Release`: **0 uyarı, 0 hata**.
- `dotnet test Reyvu.Tests` (Debug & Release): **85/85 geçti** (4 yeni `VideoEnhancementTests` — 16 kombinasyon ve HDR testleri).
- İzole WPF `Smoke.cs`: **`LibMpv` 126 OK / 0 FAIL / PASS** (`upscale-only` `hasFsr=True`, `deblock-only` `lavfi deblock`, `upscale+deblock` birlikte, `SDR→HDR` `DISPLAY1 Enabled` aktif / `DISPLAY2 DisabledInWindows` engelli, `hdr10_1080p.mkv` `source_already_hdr`, `50/50` medyan `78 ms`) ve **`LibVlc` 113 OK / 0 FAIL / PASS**.

## Aşama 4 doğrulama kanıtları (27 Aralık 2026)

- `Reyvu/Core/MotionControl.cs` (`MotionPresets` `High`/`Balanced`/`Fast`/`TemporarilyPaused`, `MotionPerformanceController` 3 pencere stres histerezisi, `8/12` temiz pencere toparlanma, `MaxRecoveriesPerSession=2`, `UserEnabled` koruması), `Reyvu/UI/DisplayMonitorInfo.cs` (`MonitorFromWindow` + `EnumDisplaySettings`), `LibMpvBackend` (`hwdec-extra-frames=8`, `interpolation-preserve=no`, `display-fps-override`), `Playback.cs` 1 sn watchdog eklendi.
- `dotnet test Reyvu.Tests` (Debug & Release): **81/81 geçti** (14 yeni `MotionControlTests`).
- İzole WPF `Smoke.cs`: **`LibMpv` 118 OK / 0 FAIL / PASS** (`DISPLAY1 200 Hz → DISPLAY2 144 Hz` canlı güncelleme `mpv=144`, `avsync=-0,05 ms`, ses/altyazı OK, seek geçiş temizliği OK, `50/50` medyan `73 ms`) ve **`LibVlc` geri dönüşü 113 OK / 0 FAIL / PASS**.
- `Fast` preset ölçümü (`memc_bar_1080p_30fps.mkv`): GPU `motion` maliyeti `2,84 ms → 0,86–1,07 ms`, `144 Hz` `delayed` `52 → 4`, `avsync` `−23,8 ms → −7,9 ms`; **upstream `libplacebo v7.420.0` `motion.c:3026` sert sahne kesiminde kaynak kareye atlamadığı için iki sahne hâlâ birleşiyor** (`memc_mpv_motion_fast_*_cutblend.png`). Bu nedenle varsayılan `UserEnabled=false` korunur.

## Aşama 3 doğrulama kanıtları (27 Aralık 2026)

- `dotnet build Reyvu -c Debug` & `-c Release`: **0 uyarı, 0 hata**.
- `dotnet test Reyvu.Tests -c Debug` & `-c Release`: **67/67 geçti** (55 mevcut + 12 yeni `PlaybackBackendTests`).
- İzole WPF `Smoke.cs` — **varsayılan `LibMpv`**: **111 OK, 0 FAIL, PASS** (`50/50` kanal geçişi medyan **`62 ms`**, maks `110 ms`, bellek `331→301 MB`, handle `1173→936`; 50.000 kanal `169 ms`, Türkçe arama `19 ms`; yerel HLS başlatma + 503 kesinti/toparlanma + pencere geçişi `OK`).
- İzole WPF `Smoke.cs` — **bozuk DLL ile otomatik `LibVLC` geri dönüşü (`REYVU_MPV_DLL`)**: **111 OK, 0 FAIL, PASS** (`fallback=True`, `50/50` medyan `1040 ms`, maks `1047 ms`, yerel HLS `tracks=2` + kesinti/toparlanma + pencere geçişi `OK`).
- Tam ekran overlay kapanışındaki `Win32Exception (1400)` hatası `MpvVideoHost.CloseOverlayWindow()` içinde ertelenmiş kapanışla (`DispatcherPriority.Background`) giderildi ve yeniden doğrulandı.

| Sürüm | Teslim |
|---|---|
| v0.1 | WPF ana ekranı, M3U ve Xtream, LibVLC oynatma, favoriler ve SQLite geçmişi |
| [v0.2](Reyvu-Neon-0.2.md) | Gerçek tam ekran, 3 saniyede gizlenen kontroller, kanal listesi, arama ve Cinema katalogları |
| [v0.3](Reyvu-Neon-0.3.md) | XMLTV EPG, ses ve altyazı izleri, otomatik ve elle yeniden bağlanma |
| [v0.4](Reyvu-Neon-0.4.md) | 10.000 kanal UI sanallaştırma + 50 MB EPG filtreleme, `MediaPlayer` yeniden kullanımı (0 handle sızıntısı), yarı-açık TCP donma kurtarma, Nano Banana simge/banner, GPL-3.0 ve telifsiz paketleme |
| [v0.5](Reyvu-Neon-0.5.md) | 5 dil (`tr`/`en`/`de`/`es`/`fr`) canlı dil seçici, SQLite dil kaydı, Inno Setup 6 kurulum `.exe` + taşınabilir ZIP + GitHub Releases, [v2 mobil yol haritası](ROADMAP-V2-MOBIL.md) |
| [v0.6](Reyvu-Neon-0.6.md) | M3U `/series/` + `SxxExx` dizi gruplama, 40+ vektör ikon (`Icons.cs`), sayfa bazlı renk kimliği & gradyan kapaklar (`Theme.cs`), asenkron LRU `ArtworkLoader.cs`, kalıcı ses/mute, pürüzsüz timeline scrub, çift tık tam ekran, dinamik kalite rozeti, sekmeli kaynak dialogu, Listem/Geçmiş yenilemesi |
| [v0.7](Reyvu-Neon-0.7.md) | Windows 11 Liquid Glass (Acrylic/Mica) + özel 48px cam başlık çubuğu (`WindowBackdrop.cs`), animasyon motoru (`Motion.cs`), daraltılabilir M3 sol menü & kayan aktif hap, atmosferik sayfa aurası, canlı TV ekolayzer & nabız, yüzen cam oynatıcı ve Görünüm/Ayarlar paneli |
| [v0.8](Reyvu-Neon-0.8.md) | Native WPF `Viewport3D` 3D poster sahnesi, dinamik ortam aydınlatması, türe özel vektörel kapaklar, etkileşimli `PosterCard` & yerinde `HeroShowcase`, %100 tek pencere detay/modal mimarisi, `WS_SYSMENU` düzeltmesi, 160 MiB LRU önbellek, Canlı TV EPG çubukları, gelişmiş oynatıcı, gerçek tam ekran overlay ve fare tekerlekli ses kontrolü |
| [1.0-RC1](Reyvu-1.0-RC1.md) | 44px sade oynatıcı çubuğu, ≤1150px otomatik daralan gezinme rayı, arama uyumlu son izlenenler, dizi geçmişi/favori koruması, Xtream parola güvenliği, klavye erişimli kartlar, 30 dk soak `PASS` |

| [1.0-RC2](Reyvu-1.0-RC2.md) | `libmpv` (`gpu-next`+`d3d11`) + otomatik `LibVLC` geri dönüşü, canlı monitör Hz/HDR takibi, FSR 1 + `deblock` + SDR→HDR, `4 → 12` hızlı kurulum, 5 dil, `THIRD-PARTY-NOTICES.md`, 30 dk `libmpv` soak `PASS` |
| [1.0-RC3](Reyvu-1.0-RC3.md) | Canlı FPS/Teknik İstatistik HUD (`I`) + etkin filtre rozetleri, pencere içi Mini-Player/PiP (`P`), sanallaştırılmış EPG Zaman Çizelgesi Rehberi (`G`), 31 yeni 5 dilli metin, `Smoke.cs` birincil monitör sabitlemesi |
| [1.0-RC4](Reyvu-1.0-RC4.md) | Aramada dizi görünürlüğü + alaka/denge sıralaması, sol alt eşitleme kartı, standart `2:3`/`16:9` yüksek kaliteli kapaklar (`LetterboxBlur`), ayrı cam **Türler** paneli, gerçek IMDb puanları + *Yüksek IMDb* sıralaması |
| [1.0-RC5](Reyvu-1.0-RC5.md) | Kalıcı `gpu-shader-cache`, `display-resample-vdrop`, kesirli `DISPLAYCONFIG_RATIONAL` monitör Hz, büyütülmüş VOD önbelleği, `CacheResumed`/duraklatma flush ve otomatik A/V senkron koruması |

Güncel sürüm adayı `release/Reyvu-v1.0-RC5/Reyvu.exe`, kurulum dosyası `release/Reyvu-1.0.0-rc.5-Setup-win-x64.exe`, taşınabilir paket `release/Reyvu-1.0.0-rc.5-win-x64.zip`, özet dosyası `release/SHA256SUMS-v1.0.0-rc.5.txt`. `release/Reyvu-v1.0-RC4/` ve `%LOCALAPPDATA%\Reyvu\` korunmuştur. GitHub deposundaki son kararlı sürüm `v0.5.0`, son ön sürüm `v1.0.0-rc.5`'tir.

## Son rapordaki kanıtlar

v1.0.0-rc.1 için (27 Aralık 2026) Debug ve Release xUnit testleri **55/55**, izole WPF `Smoke.cs` testi **107 OK, 0 FAIL, PASS** (50.000 kanal yükleme `165 ms`, Türkçe arama `21 ms`, `50/50` ardışık kanal geçişi medyan `1024 ms`, maks `1062 ms`, bellek `294→281 MB`, handle `1445→1379`), 30 dakikalık yerel oynatma testi (`REYVU_SOAK=1`) **`PASS`** (`1830 s`, `media_ms=1829651`, `WorkingSet 212,1→221,3 MB`, `PrivateBytes 190,0→197,3 MB`, `Handles 981–1047`; önceki 360. sn `-1` hatası yeniden üretilmedi). Motor karşılaştırması [Reyvu-Motor-Karsilastirma.md](Reyvu-Motor-Karsilastirma.md) dosyasında kaydedildi (Seçenek A — LibVLC 3.0.24 korundu).

## Sonraki Önerilen İşler

1. **RC5 gerçek IPTV kabul testi & kararlı `v1.0.0` kararı:** Film/dizi uzun izlemede A/V senkron + DPI + farklı donanım testleri sonrası kararlı `v1.0.0` yayınına geçiş (isteğe bağlı TMDb/OMDb IMDb anahtarı değerlendirmesiyle).
2. **v2.0 mobil teknoloji ve lisans kararı:** [ROADMAP-V2-MOBIL.md](ROADMAP-V2-MOBIL.md) üzerinden `.NET MAUI` vs Tam Native vs `Flutter` seçimi ve `Reyvu.Core.csproj` ayrıştırması.
3. **İleride motor Ar-Ge’si:** Daha olgun resmi `libplacebo` sürümü (sahne kesimi ve ikincil monitör zamanlaması çözüldüğünde) veya RIFE/Vulkan deneyi.

## Korunacak davranışlar

- Son izlenen canlı kanala dönüş, ayrı bölüm konumları, listem ve boş geçmiş görünümü.
- Tam ekranda kanal değişiminde pencereye dönmeme, çıkışta eski pencere durumunun geri gelmesi, ses veya zaman sürüklerken ve iz menüsü açıkken kontrollerin kaybolmaması.
- Türkçe aramada noktalı ve noktasız I, kaynak değişiminde eski olayların iptali, favori ve geçmiş kayıtlarının korunması.
- Gerçek rehber verisi yoksa örnek programı gerçekmiş gibi göstermeme.

Geçmiş [Vera incelemesi](Gemini-Neon-High.md) prototip dönemine aittir. Oradaki maddeleri doğrudan güncel hata listesi kabul etme.
