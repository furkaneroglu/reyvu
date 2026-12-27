# Reyvu 1.0 RC5 · Windows x64

Bu sürüm, film/dizi (VOD) oynatılırken `libmpv` `display-resample` (MEMC) ve D3D11 etkileşiminde görülebilen **video hızlanma / ağır çekim dalgalanması ve A/V senkron kaymasını** kökünden çözen sürüm adayıdır (`v1.0.0-rc.5`). GitHub ön sürümü (`v1.0.0-rc.5`) olarak yayınlanmıştır.

> Not: `release/Reyvu-v1.0-RC4/` paketi ve `%LOCALAPPDATA%\Reyvu\` kullanıcı profili korunmuştur.

---

## 1. RC4’ten bu yana değişiklikler (Kök Neden ve Çözüm)

- **Kalıcı Disk `gpu-shader-cache` (`Reyvu/Playback/LibMpvBackend.cs`, `Playback.cs`):**
  - `config=no` nedeniyle kapalı kalan gölgelendirici önbelleği `%LOCALAPPDATA%\Reyvu\shader-cache` dizininde etkinleştirildi.
  - İlk `motion` açılışında `shaderc` + `D3DCompiler` kaynaklı ~850–1.400 ms HLSL→DXBC derleme donmasının yarattığı ~845 ms başlangıç A/V sıçraması ortadan kaldırıldı (`Smoke.cs` sırasında `93` derlenmiş gölgelendirici dosyası kalıcı yazıldı).
- **`video-sync=display-resample-vdrop` + D3D11 Kararlılık Ayarları:**
  - `display-resample` yerine `display-resample-vdrop` kullanılarak geç kalan video karelerinin **1–2 sn hızlanma / ağır çekim** yapmadan atılması sağlandı.
  - `d3d11-sync-interval=1`, `swapchain-depth=3`, `interpolation-threshold=0.01`, `video-sync-max-video-change=1`, `video-sync-max-audio-change=0.125` eklendi.
- **Kesin Kesirli Monitör Yenileme Hızı (`Reyvu/UI/DisplayMonitorInfo.cs`, `Playback.cs`):**
  - `DISPLAYCONFIG_RATIONAL` (`Numerator / Denominator`) üzerinden monitörün gerçek kesirli Hz değeri (`199,999 Hz`, `143,997 Hz`, `59,940 Hz` vb.) alınıp `libmpv` `display-fps-override` değerine aktarılıyor.
- **Büyütülmüş Film/Dizi (VOD) Önbelleği & Önbellek/Duraklatma Sonrası Temizlik:**
  - VOD için `cache-pause-wait=2.5`, `cache-secs=30.0`, `demuxer-readahead-secs=20.0`, `demuxer-max-bytes=128MiB`, `stream-buffer-size=512KiB`, `network-timeout=12.0`.
  - `IPlaybackBackend.CacheResumed` olayı ve kullanıcı duraklat/devam (`PauseClick`) akışıyla eski ara-kare tamponu otomatik temizlenir.
- **Hızlı A/V Kayması Koruması ve Sessiz Saat Yeniden Kilitleme (`Reyvu/Core/MotionControl.cs`, `Playback.cs`):**
  - `|A/V| ≥ 150 ms` ardışık 2 sn sürerse MEMC doğrudan `TemporarilyPaused` (`degraded_avsync_pause`) durumuna geçer ve `video-sync=audio` kipine döner (`UserEnabled` korunur).
  - Film/Dizide `|A/V| ≥ 280 ms` ardışık 3 sn sürerse (30 sn bekleme korumalı) 45 ms’lik görünmez `ResyncAudioVideo()` uygulanır.
- **Sürüm `1.0.0-rc.5`:** `Reyvu/Reyvu.csproj`, `Reyvu/MainWindow.xaml` (`v1.0 RC5`) ve `installer/Reyvu.iss`.

---

## 2. Doğrulama sonuçları (28 Aralık 2026)

| Kontrol | Sonuç | Detay |
| --- | --- | --- |
| `dotnet build Reyvu -c Debug` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.5`) |
| `dotnet build Reyvu -c Release` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.5`) |
| `dotnet test Reyvu.Tests -c Debug` | **111/111 geçti** | `0 başarısız, 0 atlanan` (2 yeni A/V koruma & resync testi dahil) |
| `dotnet test Reyvu.Tests -c Release` | **111/111 geçti** | `0 başarısız, 0 atlanan` |
| `Smoke.cs` — **`LibMpv` varsayılan** (RC5 son baytlar) | **164 OK, 0 FAIL, PASS** | `50/50` medyan **`75 ms`**, maks `102 ms`, bellek `308→312 MB`, handle `1125→924`, `SHADER_CACHE_FILES=93`, **`199,999 Hz` / `143,997 Hz`**, **`avsync -0,05 ms`** |
| `Smoke.cs` — **`LibVlc` otomatik geri dönüş** (RC5 son baytlar) | **146 OK, 0 FAIL, PASS** | `50/50` medyan **`1023 ms`**, maks `1067 ms`, bellek `301→286 MB`, handle `1443→1383` |
| Release RC5 izole başlatma (`release/Reyvu-v1.0-RC5/Reyvu.exe`) | **PASS** | `RC5_LAUNCH_ALIVE=True`, `RESPONDING=True`, `DemoJpgs=0`, `ProductVersion=1.0.0-rc.5` |
| Inno Setup 7.1.1 kurulum derlemesi (`installer/Reyvu.iss`) | **PASS** | `0 hata` (`84,9 sn`) |

*Not — kök neden kanıtı:* Shader önbelleği ve `vdrop` eklenmeden önceki ilk RC5 Smoke denemesinde tam olarak `FAIL: Stage4 audio sync within 60ms (845,16ms)` yakalandı; `log_mpv_motion_DISPLAY1_200Hz.txt` içinde senkron HLSL→DXBC derleme maliyeti doğrulandıktan sonra düzeltme uygulandı ve sonraki koşuda `avsync -0,05 ms` ile **`164/164 PASS`** elde edildi. **30 dakikalık `libmpv` uzun oynatma (`REYVU_SOAK=1`) testi `v1.0.0-rc.2` kapsamında koşulmuştur (`PASS`, `1800 s`); RC5 üzerinde yeniden koşulmamıştır.**

*Kanıt dosyaları:* `%USERPROFILE%\.gemini\antigravity\brain\95436360-9cf7-4c78-9a02-a173d110df6b\scratch\motor-eval\rc5\smoke-mpv\result.txt`, `smoke-fallback\result.txt`.

---

## 3. Donanım, sürücü, monitör ve denenmemiş kapsam

### Fiziksel olarak sınanan ortam
- **İşletim sistemi:** Microsoft Windows 11 Pro `10.0.26300` (x64)
- **GPU ve sürücü:** `NVIDIA GeForce RTX 3060` (12 GB, `10de:2487`, sürücü `32.0.16.2140` / `621.40`)
- **Monitör 1 (`\\.\DISPLAY1`):** `2560×1440 @ 200 Hz` (`199,999 Hz`), HDR destekli ve **Windows’ta HDR açık** (`10 bpc`)
- **Monitör 2 (`\\.\DISPLAY2`):** `2560×1440 @ 144 Hz` (`143,997 Hz`), HDR destekli fakat **Windows’ta HDR kapalı** (`8 bpc`)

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

---

## 5. Paket dosyaları ve SHA-256 özetleri

Paket dizini: `release/Reyvu-v1.0-RC5/` (`Demo/*.jpg` = `0`, `libmpv/win-x64/libmpv-2.dll`, `Shaders/fsr1.glsl`, `libvlc/win-x64/libvlc.dll`, `LICENSE`, `THIRD-PARTY-NOTICES.md` ve `Example/Test.m3u` dahil).

| Dosya | Boyut | SHA-256 |
| --- | ---: | --- |
| `Reyvu-1.0.0-rc.5-Setup-win-x64.exe` | 105.871.115 bayt (`101,0 MB`) | `b05aec118e6c0abad038f8e99a07987a0b6409f6f07a3fee7399ddf514c45c15` |
| `Reyvu-1.0.0-rc.5-win-x64.zip` | 166.669.084 bayt (`158,9 MB`) | `c378ef9588aab609031e29e195d77b2658d0ea1850b4398cef6991eeed38ffc7` |
| `Reyvu-v1.0-RC5\Reyvu.exe` | 230.912 bayt (`0,2 MB`) | `c722ac272439f6ce8ebb77452624e5ad5e4f7c6d4bcad46afff62265323f6156` |
| `Reyvu-v1.0-RC5\libmpv\win-x64\libmpv-2.dll` | 125.034.496 bayt (`119,2 MB`) | `0c16f6f99523deb708f3d66295cc6b91e1c0475862a4d70ca9a3dfab769c94a2` |

Özet dosyası: `release/SHA256SUMS-v1.0.0-rc.5.txt`.
