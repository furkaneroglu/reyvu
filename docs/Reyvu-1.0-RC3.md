# Reyvu 1.0 RC3 · Windows x64

Bu sürüm, `v1.0.0-rc.2` üzerine eklenen **v1.0.0 Özellik Paketi** (Canlı FPS / Teknik İstatistik HUD + etkin filtre rozetleri, Pencere içi Mini-Player / PiP, Sanallaştırılmış EPG Zaman Çizelgesi Rehberi) ve doğrulama/paketleme iyileştirmelerini içeren sürüm adayıdır (`v1.0.0-rc.3`). **Mevcut `release/Reyvu-v1.0-RC1/` ve `release/Reyvu-v1.0-RC2/` paketleri, eski arşivler ve `%LOCALAPPDATA%\Reyvu\` kullanıcı profili korunmuştur.** GitHub ön sürümü (`v1.0.0-rc.3`) olarak yayınlanmıştır.

---

## 1. RC2’den bu yana değişiklikler

- **Canlı FPS & Teknik İstatistik HUD (`I`) + Etkin Filtre Rozetleri:**
  - `Reyvu/Core/PlaybackStats.cs` (`PlaybackStatsFormatter`, `ActiveEnhancementBadge`), `MotionControl.cs` ve `LibMpvBackend.cs` (video codec, `hwdec`, çözünürlük, `estimated-display-fps`).
  - Oynatıcı başlığında yalnız etkin/duraklatılmış rozetler gösterilir (`FSR 1`, `DEBLOCK`, `SDR→HDR`, `HDR`, `MEMC · Hz` / `MEMC · Duraklatıldı`).
  - `I` tuşuyla veya oynatıcı ayarları menüsünden açılıp kapanan tek satırlık HUD (tam ekranda `fullscreenOverlayHost` içinde video üstünde görünür; 44px `PlayerControls` çubuğu değiştirilmedi).
- **Pencere İçi Mini-Player / PiP (`P`):**
  - `MiniPlayerLayout.ComputeSize(w, h)` ile sağ alt köşede çerçeveli yerleştirme (`296–384 × 210–286 DIP`, `880×560` dar pencere uyumlu).
  - `Go()` sekme geçişlerinde ve detay açılışında oynatmayı kesmeden sürdürür; çift tık, `P`, `Esc` veya büyüt düğmesiyle normal oynatıcıya döner.
- **Sanallaştırılmış EPG Zaman Çizelgesi Rehberi (`G`):**
  - `Reyvu/Core/EpgTimeline.cs` + `Reyvu/UI/Controls/EpgTimelineView.cs` (`EpgTrackPanel` oranlı blok yerleşimi, 6 × 30 dk / 3 saatlik pencere, kırmızı *Şimdi* çizgisi).
  - Türkçe kanal ve program araması, *"Yalnızca rehberli"* filtresi, `±2 sa` / *Şimdi* kaydırma, doğrudan kanal açma ve rehbersiz kanalda uydurma veri olmadan *"Yayın akışı verisi yok"* satırı.
  - Dar pencere (`880×560`) için 2 satırlı duyarlı araç çubuğu.
- **5 dil (`tr`/`en`/`de`/`es`/`fr`) ve ikonlar:**
  - `Reyvu/Core/Localization.cs` içine 31 yeni `pip.*`, `hud.*`, `epg_grid.*`, `shortcuts.pip/hud/epg_guide` anahtarı 5 dilde eklendi.
  - `Reyvu/UI/Icons.cs` içine `IconKind.PictureInPicture` ve `IconKind.Activity` eklendi.
- **Test ve paketleme iyileştirmeleri:**
  - `Reyvu/Smoke.cs`: Çoklu monitörlü sistemlerde belirleyici Hz/HDR doğrulaması için test penceresi birincil monitöre (`SystemParameters.WorkArea`) sabitlendi ve Bölüm 20 eklendi.
  - `installer/Reyvu.iss`: Inno Setup 7.1.1'de eskimiş uyarı veren `LZMAUseSeparateProcess=yes` yönergesi kaldırıldı.
  - Sürüm `1.0.0-rc.3` (`Reyvu/Reyvu.csproj`, `Reyvu/MainWindow.xaml` rozeti `v1.0 RC3`, `installer/Reyvu.iss`).

---

## 2. Doğrulama sonuçları (27 Aralık 2026)

| Kontrol | Sonuç | Detay |
| --- | --- | --- |
| `dotnet build Reyvu -c Debug` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.3`) |
| `dotnet build Reyvu -c Release` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.3`) |
| `dotnet test Reyvu.Tests -c Debug` | **95/95 geçti** | `0 başarısız, 0 atlanan` (6 yeni `V10FeaturesTests` dahil) |
| `dotnet test Reyvu.Tests -c Release` | **95/95 geçti** | `0 başarısız, 0 atlanan` |
| `Smoke.cs` — **`LibMpv` varsayılan** (RC3 son baytlar, tekli koşu) | **158 OK, 0 FAIL, PASS** | `50/50` kanal geçişi medyan **`70 ms`**, maks `94 ms`, bellek `345→313 MB`, handle `1129→930` |
| `Smoke.cs` — **`LibVlc` otomatik geri dönüş** (RC3 son baytlar) | **140 OK, 0 FAIL, PASS** | `50/50` kanal geçişi medyan **`1032 ms`**, maks `1054 ms`, bellek `296→279 MB`, handle `1430→1371` |
| Release RC3 izole başlatma (`release/Reyvu-v1.0-RC3/Reyvu.exe`) | **PASS** | `RC3_LAUNCH_ALIVE=True`, `RESPONDING=True`, `DemoJpgs=0`, `ProductVersion=1.0.0-rc.3` |
| Görsel inceleme (`v10_stats_hud.png`) | **PASS** | `v1.0 RC3` rozeti, tek satırlık HUD, etkin filtre rozetleri temiz |
| Inno Setup 7.1.1 kurulum derlemesi (`installer/Reyvu.iss`) | **PASS** | `0 hata`, `LZMAUseSeparateProcess` uyarısı yok (`75,6 sn`) |

*Not — önceki Smoke koşuları ve kararlılık:* İlk toplu RC3 Smoke denemelerinde eksik kopyalanan `short_vod.mp4` ve masaüstü odak/etkileşim kaynaklı tam ekran `Maximized` zinciri dalgalanması görüldü; dosya tamamlanıp tekil koşu yapıldığında hem `LibVlc` (**140/140 PASS**) hem `LibMpv` (**158/158 PASS**) sıfır hatayla geçti. **30 dakikalık `libmpv` uzun oynatma (`REYVU_SOAK=1`) testi `v1.0.0-rc.2` kapsamında koşulmuştur (`PASS`, `1800 s`, WS `249,2 → 273,9 MB`, Handles `906 → 969`); RC3 üzerinde yeniden koşulmamıştır.**

*Kanıt dosyaları:* `%USERPROFILE%\.gemini\antigravity\brain\95436360-9cf7-4c78-9a02-a173d110df6b\scratch\motor-eval\rc3\smoke-mpv\result.txt`, `smoke-fallback\result.txt`, `smoke-mpv\v10_stats_hud.png`.

---

## 3. Donanım, sürücü, monitör ve denenmemiş kapsam

### Fiziksel olarak sınanan ortam
- **İşletim sistemi:** Microsoft Windows 11 Pro `10.0.26300` (x64)
- **GPU ve sürücü:** `NVIDIA GeForce RTX 3060` (12 GB, `10de:2487`, sürücü `32.0.16.2140` / `621.40`)
- **Monitör 1 (`\\.\DISPLAY1`):** `2560×1440 @ 200 Hz`, HDR destekli ve **Windows’ta HDR açık** (`10 bpc`)
- **Monitör 2 (`\\.\DISPLAY2`):** `2560×1440 @ 144 Hz`, HDR destekli fakat **Windows’ta HDR kapalı** (`8 bpc`)

### Fiziksel olarak **sınanmamış** yapılandırmalar
- **AMD GPU’lar** ve **Intel GPU’lar** (Arc / iGPU)
- **60 Hz, 75 Hz ve 120 Hz monitörler**
- **HDR desteklemeyen (yalnız SDR) monitörler** (yalnız birim testlerinde doğrulandı)
- **Gerçek Windows OS DPI ölçekleri** (`%125` / `%150`)
- **Gerçek IPTV sağlayıcı yayınları** (kullanıcı kabul testi bekleniyor)

### Bilinen teknik sınır
- **`libplacebo v7.420.0` sahne kesimi (`src/shaders/motion.c:3026`):** Sert sahne kesiminde kısa kare karışması oluşabilir; bu nedenle **MEMC varsayılan olarak kapalıdır** ve **Deneysel** olarak işaretlidir.

---

## 4. Bileşenler ve lisans uyumu

Ayrıntılı liste paketin içindeki `THIRD-PARTY-NOTICES.md` ve `LICENSE` dosyalarındadır:
- **Reyvu:** `GPL-3.0` (`LICENSE`)
- **`libmpv-2.dll`** (`zhongfly/mpv-winbuild` `2026-12-26-b7b815eabe`, `125.034.496` bayt, SHA-256 `0c16f6f99523deb708f3d66295cc6b91e1c0475862a4d70ca9a3dfab769c94a2`) — GPL-2.0+ / LGPL-2.1+ (`--enable-nonfree` yok)
- **`LibVLC 3.0.24` / `LibVLCSharp.WPF 3.10.2`:** `LGPL-2.1-or-later`
- **`Shaders/fsr1.glsl` (AMD FidelityFX FSR 1.0):** `MIT License`
- **`CommunityToolkit.Mvvm 8.4.2`, `Microsoft.Data.Sqlite 10.0.16`, .NET 10 / WPF:** `MIT License` (SQLite kamu malı)
- **GPL-3.0 §6 uyarısı:** Herkese açık ikili dağıtımda sabitlenmiş commit’lere karşılık gelen kaynak arşivleri ve derleme betikleri de yayınla birlikte erişilebilir tutulmalıdır.

---

## 5. Paket dosyaları ve SHA-256 özetleri

Paket dizini: `release/Reyvu-v1.0-RC3/` (`Demo/*.jpg` = `0`, `libmpv/win-x64/libmpv-2.dll`, `Shaders/fsr1.glsl`, `libvlc/win-x64/libvlc.dll`, `LICENSE`, `THIRD-PARTY-NOTICES.md` ve `Example/Test.m3u` dahil).

| Dosya | Boyut | SHA-256 |
| --- | ---: | --- |
| `Reyvu-1.0.0-rc.3-Setup-win-x64.exe` | 105.855.121 bayt (`101,0 MB`) | `4707511016533eb3f3fee2f82aa9d4f3c4c1a24d2eaf67d15443d1e263f860e3` |
| `Reyvu-1.0.0-rc.3-win-x64.zip` | 166.640.040 bayt (`158,9 MB`) | `4fa4dcb761d7adabb6186cd9753cbbf971ffd0737c871097b70488a3bedb5262` |
| `Reyvu-v1.0-RC3\Reyvu.exe` | 230.912 bayt (`0,2 MB`) | `e0f73e4a7fa375ad84cdc9415d4d5a89fb1194b7240707c60d02c30766ab132e` |
| `Reyvu-v1.0-RC3\libmpv\win-x64\libmpv-2.dll` | 125.034.496 bayt (`119,2 MB`) | `0c16f6f99523deb708f3d66295cc6b91e1c0475862a4d70ca9a3dfab769c94a2` |

Özet dosyası: `release/SHA256SUMS-v1.0.0-rc.3.txt`.
