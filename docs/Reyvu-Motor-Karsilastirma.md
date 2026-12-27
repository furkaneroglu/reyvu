# Reyvu · Motor Karşılaştırma Raporu (Aşama 1 & Aşama 2)

Tarih: 27 Aralık 2026  
Kapsam: `docs/Reyvu-Antigravity-Plan.md` uyarınca yalnızca **Aşama 1 (RC1 ölçümlerini yenile)** ve **Aşama 2 (LibVLC 3.0.24 vs libmpv-dev karşılaştırması)**.  
Durum: **Karar verildi (27 Aralık 2026) — Seçenek A onaylandı: varsayılan motor olarak LibVLC 3.0.24 korunuyor; `libmpv` entegrasyonu ertelendi.** Mevcut çalışma ağacı ve kullanıcı profili korundu; gerçek IPTV hesabı/URL/parola kullanılmadı.

---

## 1. Yönetici Özeti ve Motor Önerisi

- **RC1 temel sağlığı temiz:** Birim testleri **55/55**, izole WPF `Smoke.cs` **107 OK / 0 FAIL (PASS)**, **30 dakikalık yerel soak testi `PASS`** (`1830 s`, `1829651 ms`, 360. saniyedeki eski `-1` hatası yeniden üretilmedi).
- **Resmi `mpv-player/mpv` `git-release` (`af4a2cd74`) gerçek MEMC yapmıyor:** Paket **`libplacebo v7.396.0`** içeriyor (`< 7.418`). `--interpolation=motion` verildiğinde hata vermiyor ancak `vo-passes` yalnızca **`frame mixing (1 frame)`** (basit kare karıştırma) çalıştırıyor.
- **`zhongfly/mpv-winbuild` (`2026-12-26-b7b815eabe`, `libplacebo v7.420.0`) gerçek MEMC yapıyor:** `vo-passes` altında **63 hareket tahmini GPU pass’ı** (`pyramid REDUCE`, `exhaustive motion search 8x8`, `motion vector refinement 4x4→1x1`, `motion inpaint`) ve `redraw` aşamasında **`frame interpolation (gather), color encoding, dithering (10 bits)`** aktif; görsel piksel testinde tek ve keskin ara konumlu çubuk doğrulandı.
- **Ancak doğrudan üretime geçişi engelleyen 4 kritik bulgu saptandı:**
  1. **Sahne kesiminde iki sahneyi birleştirme (görsel kanıtlı, BAŞARISIZ):** Sert sahne kesiminde (mavi/dikey beyaz çubuk → turuncu/yatay sarı çubuk) hem 200 Hz hem 144 Hz’de `interpolation=motion` (`motion-strength=0` varsayılanı) iki sahneyi **birleştirip bozuyor** (`memc_mpv_motion_DISPLAY1_200Hz_cutblend.png`, `memc_mpv_motion_DISPLAY2_144Hz_cutblend.png`). Hızlı hareket / yüksek yükte yer yer çift tepe (blend) geri düşüşü de görüldü (`memc_mpv_motion_DISPLAY1_200Hz_dual.png`).
  2. **Düşen / zamanlaması kaçan kareler ve ses senkronizasyon uyarısı:** 5 saniyelik `matrix.csv` koşularında `mpv_base` ve `libvlc_sw` **0 düşen kare** verirken `mpv_motion`, 200 Hz’de **30–62 düşen kare / 31–62 mistimed**, 144 Hz ikincil monitörde **47–63 düşen kare / 57–60 delayed / 79–97 mistimed** ve **`avsync -17,6 ila -24,2 ms`** üretti. Verbose log’da `[warn][cplayer] Audio/Video desynchronisation detected!` uyarısı kaydedildi.
  3. **İkincil monitörde `display-fps` güncellenmiyor:** Pencere `DISPLAY1 (200 Hz)` → `DISPLAY2 (144 Hz)` taşındıktan 1,5 saniye sonra `libmpv` `display-fps` hâlâ **`199.999000`** döndürdü (uygulamanın monitör değişimini kendisinin algılayıp hedefi güncellemesi gerekir).
  4. **Resmi dağıtım/lisans olgunluğu:** `libplacebo >= 7.418` henüz resmi `mpv-player/mpv` `git-release` derlemesinde yok; üçüncü taraf GPL geliştirme derlemesi (`zhongfly`, `debug=true`, `125 MB` tek DLL) gerekiyor.

### Motor Önerisi (Kararınız Bekleniyor)

- **Seçenek A — Temkinli / Önerilen:** Varsayılan **LibVLC 3.0.24’ü koru**. Planın karar noktası kuralı (“sahne kesiminde iki sahnenin birleştiği bir kare görülürse ilgili kontrol başarısızdır”) ve `mpv_motion`’ın yüksek kare düşürme/ikincil monitör zamanlama sorunları nedeniyle **şu an `interpolation=motion`’ı varsayılan olarak açmak riskli**.
- **Seçenek B — Kontrollü Hibrit Deneme:** Eğer hedef yalnızca daha hızlı kanal geçişi (**16 ms vs 483 ms**, yerel HTTP TS) ve ileride `libplacebo` olgunlaştığında HDR/büyütme/MEMC altyapısı ise **`libmpv` (`zhongfly` `b7b815eabe`)** `interpolation=no` (`mpv_base`) varsayılanıyla entegre edilebilir (`0` düşen kare, `2.2×` hızlı TTFF, `30×` hızlı yerel kanal geçişi). `interpolation=motion` ise **deneysel** bayrak arkasında tutulmalı ve sahne kesimi algılama + `motion-strength`/`interpolation` geçici kapatma katmanı yazılmadan varsayılan yapılmamalıdır.

> **Karar (27 Aralık 2026):** Kullanıcı önce Seçenek A’yı onayladı; ardından görüntü iyileştirme yol haritasındaki (Aşama 3–7) `libmpv` gereksinimi nedeniyle **Aşama 3’te `libmpv` motorunu `IPlaybackBackend` arkasına, otomatik `LibVLC 3.0.24` geri dönüşüyle bağlama** kararı verdi. İyileştirmeler/MEMC Aşama 3’te kapalıdır (`interpolation=no`).

> **Aşama 3 Sonucu (27 Aralık 2026):** Tamamlandı — Debug/Release **0 uyarı, 0 hata**; `Reyvu.Tests` **67/67**; WPF `Smoke.cs` **varsayılan `LibMpv`: 111/111 PASS** (50/50 kanal geçişi medyan **`62 ms`**, maks `110 ms`) ve **otomatik `LibVLC` geri dönüşü: 111/111 PASS** (medyan `1040 ms`).

> **Aşama 4 Sonucu (27 Aralık 2026):** Tamamlandı — `MotionPerformanceController` (`Reyvu/Core/MotionControl.cs`), `DisplayMonitorInfo` (`display-fps-override`), geçiş temizliği (`interpolation-preserve=no`, `hwdec-extra-frames=8`) ve 1 sn watchdog eklendi.
> - `dotnet test Reyvu.Tests` (Debug & Release): **81/81 geçti** (14 yeni `MotionControlTests`).
> - WPF `Smoke.cs`: **`LibMpv`: 118/118 PASS** (`DISPLAY1 200 Hz → DISPLAY2 144 Hz` canlı takip `mpv=144` **çözüldü**, `avsync=-0,05 ms`, ses/altyazı OK, seek geçiş temizliği OK, `50/50` medyan `73 ms`) ve **`LibVlc` geri dönüşü: 113/113 PASS**.
> - `Fast` preset (`motion-scale=0.5`, `trace-steps=0`, `inpaint-threshold=0`): GPU maliyeti **`2,84 ms → 0,86–1,07 ms`** (42 pass), `144 Hz` **`delayed` `52 → 4`**, `avsync` **`−23,8 ms → −7,9 ms`** iyileşti. Ancak `dropped` `55–57` düzeyinde kaldı.
> - **Bilinen upstream sınırlama (BAŞARISIZ sahne kesimi kontrolü):** `libplacebo v7.420.0` `motion.c:3026` sert sahne kesiminde kaynak kareye atlamak yerine `smoothstep(0, 1, t)` karıştırmasına düştüğü için `memc_mpv_motion_fast_DISPLAY1_200Hz_cutblend.png` ve `memc_mpv_motion_fast_DISPLAY2_144Hz_cutblend.png` karelerinde iki sahne birleşmeye devam etmektedir. Bu nedenle otomatik kare hızı **varsayılan olarak kapalı** tutulmalı (`UserEnabled=false`) ve Aşama 6 ayarlarında *deneysel* olarak sunulmalıdır.

> **Aşama 5 Sonucu (27 Aralık 2026):** Tamamlandı — 3 bağımsız filtre eklendi (`Reyvu/Core/VideoEnhancements.cs`, `Reyvu/Shaders/fsr1.glsl`, `DisplayMonitorInfo` Windows Advanced Color HDR algılama):
> - `dotnet test Reyvu.Tests` (Debug & Release): **85/85 geçti** (`0..15` tüm 16 kombinasyon bağımsızlığı, HDR10/HLG çift dönüşüm engeli, `Unsupported` ≠ `DisabledInWindows` ≠ `Enabled` ayrımı).
> - WPF `Smoke.cs`: **`LibMpv` 126/126 PASS** (`blocky_480p_sdr.mkv` `1144×695`, `all-off` izole, `upscale-only` `hasFsr=True`, `deblock-only` gerçek `lavfi deblock`, `upscale+deblock` birlikte, `SDR→HDR` `DISPLAY1 Enabled` aktif / `DISPLAY2 DisabledInWindows` engelli, `hdr10_1080p.mkv` `source_already_hdr` korumalı) ve **`LibVlc` 113/113 PASS**.
> - Piksel ölçümü (`stage5/smoke-mpv-pass/s5_*.png`): `all_off` (`sharpness=1.46`, `blockiness=0.664`) → `upscale_only` FSR 1 (`sharpness=1.52`) → `deblock_only` (`blockiness=0.628` — blok sınırı kontrastı azaldı). *(Not: kareler oynatma sırasında farklı zamanlarda alındığından karşılaştırma nitel/yön göstericidir; aynı kare referanslı kesin ölçüm yapılmadı.)*

---

## 2. Test Ortamı, Donanım ve Tam Sürüm Bilgileri

| Bileşen | Değer |
|---|---|
| İşletim Sistemi | Microsoft Windows 11 Pro `10.0.26300` |
| CPU | AMD Ryzen 5 7600X (6 çekirdek / 12 iş parçacığı) |
| RAM | 32 GB (`32905180 KB`) |
| GPU | NVIDIA GeForce RTX 3060 (`12288 MiB` VRAM) |
| GPU Sürücüsü | `621.40` (WDDM `32.0.16.2140`) |
| Monitör 1 (Birincil) | `\\.\DISPLAY1` · `2560×1440 @ 200 Hz` |
| Monitör 2 (İkincil) | `\\.\DISPLAY2` · `2560×1440 @ 144 Hz` |
| .NET SDK | `.NET 10` (`%LOCALAPPDATA%\ReyvuSDK\dotnet.exe`) |
| FFmpeg / FFprobe | `9.1-full_build` (sentetik klip üretimi) |
| Mevcut Motor (Reyvu) | `LibVLCSharp 3.10.2` + `VideoLAN.LibVLC.Windows 3.0.24` (varsayılan `--avcodec-hw=none`; karşılaştırmada ek `--avcodec-hw=d3d11va` referansı) |
| `libmpv` #1 (Resmi `git-release`) | `mpv v0.42.0-dev-gaf4a2cd74` (`af4a2cd74959d5f734f3d772dae7362c661cf740`, 2026-12-21), `ffmpeg git-2026-12-21-a6e9c95`, **`libplacebo v7.396.0`** (GPL), SHA-256: `8a01b466b84188912ecbd615114039951043ad9b5d3ef05801b6754675372f8e` |
| `libmpv` #2 (`zhongfly/mpv-winbuild`) | `mpv v0.42.0-304-gb7b815eab` (`2026-12-26-b7b815eabe`), `ffmpeg N-130939-ge14354e60`, **`libplacebo v7.420.0 (v7.387.0-374-gaaafef9-dirty)`** (API v420, GPL), SHA-256: `1b10409b464f18941b60ed43c64ad0c688e0637cb9b8ac01cc29212db3c35640` |

**`zhongfly` derleme bayrakları (`Configuration:`):** `-Ddefault_library=shared -Dprefer_static=true -Ddebug=true -Db_ndebug=true -Doptimization=3 -Db_lto=true -Db_lto_mode=thin -Dlibmpv=true -Dlua=enabled -Djavascript=enabled -Dsdl2-gamepad=enabled -Dlibarchive=enabled -Dlibbluray=enabled -Ddvdnav=enabled -Duchardet=enabled -Drubberband=enabled -Dlcms2=enabled -Dopenal=enabled -Dspirv-cross=enabled -Dvulkan=enabled -Dvapoursynth=enabled -Dsubrandr=enabled -Dsixel=enabled -Dgl=enabled -Degl-angle=enabled -Dlibcurl=enabled` (etkin özellikler arasında `d3d11`, `cuda-hwaccel`, `amf`, `vaapi-win32`, `shaderc`, `vulkan`, `zimg`, `libplacebo`, `gpl`).

**Türkçe yerel ayar notu:** `libmpv` çağrılmadan önce `ucrtbase.dll` `setlocale(4 /* LC_NUMERIC */, "C")` çağrısı uygulandı.

---

## 3. Aşama 1 — RC1 Referans Ölçümleri ve 30 Dakikalık Soak Testi

| Kontrol | Önceki Referans (`Reyvu-1.0-RC1.md`) | Yenilenen Ölçüm (27 Ara 2026) | Sonuç |
|---|---|---|---|
| `dotnet build Reyvu -c Release` | Temiz | `0 Uyarı, 0 Hata` | PASS |
| `dotnet test Reyvu.Tests -c Debug` | 55 | **55/55** (0 başarısız, 0 atlanan, 1 s) | PASS |
| `dotnet test Reyvu.Tests -c Release` | 55 | **55/55** (0 başarısız, 0 atlanan, 1 s) | PASS |
| İzole WPF `Smoke.cs` | 107 | **107 OK, 0 FAIL** | **PASS** |
| 50 ardışık kanal değişimi (WPF) | 50/50, medyan 1017 ms, maks 1060 ms | **50/50**, medyan **1024 ms**, maks **1062 ms** (`294→281 MB`, `1445→1379` handle) | PASS |
| 50.000 kanal yükleme | 158 ms | **165 ms** | PASS |
| Türkçe metinle filtreleme | 17 ms | **21 ms** | PASS |
| 30 dakikalık soak (`REYVU_SOAK=1`) | İlk koşuda 360. sn `media_ms=-1` | **`1830 s`, `media_ms=1829651`**, `WorkingSet 212,1→221,3 MB`, `PrivateBytes 190,0→197,3 MB`, `Handles 981–1047` (başlangıç `996`, bitiş `1023`) | **PASS** |

**360. saniye `-1` karşılaştırması:**
- Eski koşuda (`%TEMP%\ReyvuRC1-253e9c07-c1cb-4fa9-9703-f417289c0a5a\soak.csv`) `270 s` civarında özel bellek `323 MB`’a sıçramış, `360 s`’de handle sayısı `1052→900` düşerken `media_ms=-1` olmuştu.
- Temiz yeni koşuda (`rc1/soak/soak.csv`) `360 s` noktasında `media_ms=359401`, `WorkingSet=217,8 MB`, `PrivateBytes=190,7 MB`, `Handles=1039` ile sorunsuz ilerledi ve 30 dakika `PASS` verdi. Eski tekil hata yeniden üretilemedi; yine de uzun saha kullanımında gözlemlenmesi gerekir.

---

## 4. Gerçek Hareket Tahmini (MEMC) vs Kare Karıştırma Doğrulaması (`1080p 30 FPS`)

Test klibi: `memc_bar_1080p_30fps.mkv` (0–3,5 s koyu mavi arka plan + soldan sağa kayan tek parlak beyaz dikey çubuk; 3,5 s’de sıcak turuncu arka plan + sarı yatay çubuğa **sert sahne kesimi**; 440 Hz ses + SRT altyazı).

### 4.1 Resmi `libmpv` vs `zhongfly` `libmpv` (`probe`)

| Özellik | Resmi (`af4a2cd74`) | `zhongfly` (`b7b815eabe`) |
|---|---|---|
| `libplacebo-version` | `v7.396.0` | **`v7.420.0`** |
| `vo` / `gpu-api` / `hwdec-current` | `gpu-next` / `d3d11` / `d3d11va` | `gpu-next` / `d3d11` / `d3d11va` |
| `video-sync` / `interpolation` | `display-resample` / `motion` | `display-resample` / `motion` |
| `motion-algo` | `(null)` | **`gather`** |
| `motion-strength` / `coarse` / `fine` / `trace-steps` | `(null)` | `0.0` / `8` / `1` / `3` |
| `vo-passes` `"motion"` bölümü | **YOK** | **63 GPU pass’ı** |
| `vo-passes` `"redraw"` aşaması | `frame mixing (1 frame), color encoding, dithering (10 bits)` (**sadece karıştırma!**) | **`frame interpolation (gather), color encoding, dithering (10 bits)`** (`0,196 ms/kare`) |
| Gerçek MEMC doğrulaması | **HAYIR (fallback)** | **EVET (hareket tahmini aktif)** |

### 4.2 `zhongfly` `vo-passes` Hareket Tahmini GPU Maliyeti (İlk `probe`, `DISPLAY1 200 Hz`)

- `fresh` (kaynak kare başına): 5 pass, toplam ort. `1,869 ms` (ilk kare shader derlemesinde `21,8–27,1 ms` tepe).
- `motion` (kaynak kare çifti başına): 63 pass (`pyramid REDUCE 1280×720→80×45`, `exhaustive motion search 8×8`, `smoothing`, `inline fill`, `brightness gain`, `refinement 4×4→1×1`, `inpaint pyramid`), toplam ort. `5,101 ms` (`motion quality blur vertical` ilk kare shader derlemesinde `118,372 ms` tepe — kararlı durumda ~`2,28 ms`/kare çifti).
- `redraw` (ekran yenileme karesi başına): `frame interpolation (gather), color encoding, dithering (10 bits)` = ort. **`0,196 ms`** (`peak 0,249 ms`).

### 4.3 `memc-verify` Görsel ve Sayısal Sonuçları (`DISPLAY1 200 Hz` ve `DISPLAY2 144 Hz`)

| Motor | Ekran | TTFF (ms) | `unique_fps`* | `motion` pass | `motion` / `total` GPU ms | Dropped / Delayed / Mistimed | `avsync` (ms) | Sahne Kesimi Karışımı | Yorum |
|---|---|---:|---:|---|---:|---|---:|---:|---|
| `libvlc_sw` | 200 Hz | 768 | 19,1 | yok | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 0 | MEMC yok (kaynak kare tekrarı, keskin) |
| `libvlc_d3d11` | 200 Hz | 267 | 18,7 | yok | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 0 | MEMC yok (D3D11VA hızlı açılış) |
| `mpv_base` | 200 Hz | 356 | 17,7 | `False` | 0 / 1,472 | 0 / 0 / ölçülmedi | 0,00 | 0 | Temel referans, `interpolation=no` |
| `mpv_blend` | 200 Hz | 332 | 20,8 | `False` | 0 / 1,158 | 0 / 1 / 3 | −8,67 | 0 | **Kare karıştırma:** merdiven/hayaletli kenarlar |
| `mpv_motion` | 200 Hz | 336 | 21,1 | **`True`** (69) | 2,799 / 9,811 | **65 / 3 / 66** | −0,81 | **1 (BAŞARISIZ)** | Gerçek ara kare + sahne kesimi morphing + 3 çift tepe |
| `mpv_motion_hw_no` | 200 Hz | 323 | 21,6 | **`True`** (70) | 2,377 / 10,990 | **61 / 2 / 61** | +9,51 | **1 (BAŞARISIZ)** | `hwdec=no` fark yaratmadı |
| `libvlc_sw` | 144 Hz | 708 | 19,4 | yok | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 0 | MEMC yok |
| `libvlc_d3d11` | 144 Hz | 288 | 18,9 | yok | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 0 | MEMC yok |
| `mpv_base` | 144 Hz | 337 | 17,5 | `False` | 0 / 1,316 | 0 / 0 / ölçülmedi | 0,00 | 0 | Temel referans |
| `mpv_blend` | 144 Hz | 329 | 23,2 | `False` | 0 / 1,329 | 0 / 56 / 38 | −11,46 | 0 | Kare karıştırma (`estDispFps=200` DWM!) |
| `mpv_motion` | 144 Hz | 322 | 20,3 | **`True`** (69) | 2,844 / 9,593 | **63 / 52 / 96** | **−23,84** | **1 (BAŞARISIZ)** | Gerçek ara kare + sahne kesimi morphing + 3 çift tepe |
| `mpv_motion_hw_no` | 144 Hz | 321 | 20,8 | **`True`** (70) | 2,386 / 10,249 | **58 / 57 / 91** | **−19,92** | **1 (BAŞARISIZ)** | `hwdec=no` aynı kusur |

*\*Not 1 (ölçüm şeffaflığı):* Canlı `CopyFromScreen` döngüsü `~20–25 Hz` yakalama tavanına takıldığı için `30 FPS` üstündeki benzersiz çıktı hızı doğrudan ölçülmedi (`15 FPS` klipte artış `12,5 → 22,1` olarak görüldü).  
*\*Not 2 (grid wrap-around):* `memc_bar_1080p_30fps.mkv` klibinde `mod(n*32, 1640)` formülü `1640 % 32 = 8` nedeniyle başa sardığında piksel ızgarasını kaydırdı; bu nedenle otomatik `scene1Intermediate` sayacı `libvlc`/`mpv_base` için de `18` döndürdü. Ancak doğrudan incelenen PNG’lerde `libvlc_sw` **kaynak kare**, `mpv_blend` **hayaletli karıştırma**, `mpv_motion` ise **gerçek hareket-telafili tek keskin çubuk** (ve ayrı karelerde sahne kesimi morphing / çift tepe fallback) olarak görsel olarak doğrulandı.

**Kritik görsel kanıtlar:**
- `memc_libvlc_sw_DISPLAY1_200Hz_inter.png`: Keskin özgün kaynak kare.
- `memc_mpv_blend_DISPLAY1_200Hz_inter.png`: Gri sol/sağ hayalet bantları (kare karıştırma).
- `memc_mpv_motion_DISPLAY1_200Hz_inter.png`: Tek ve keskin hareket-telafili beyaz çubuk (gerçek MEMC).
- `memc_mpv_motion_DISPLAY1_200Hz_dual.png`: Yüksek hareket/fallback anında çift yarı saydam çubuk.
- `memc_mpv_motion_DISPLAY1_200Hz_cutblend.png` & `memc_mpv_motion_DISPLAY2_144Hz_cutblend.png`: **Sert sahne kesiminde mavi dikey çubuk + turuncu yatay sarı çubuk aynı karede birleşmiş ve sağ kenarda bloklu warping bozulması oluşmuş.**

---

## 5. Test Matrisi Karşılaştırması (`matrix.csv` — 54 Koşu)

Her koşu: `1280×720` pencereli, `5 s` ölçüm penceresi, H.264 `yuv420p` + AAC 48kHz + SRT altyazı, 4. saniyede sert sahne kesimi.

### 5.1 `DISPLAY1` (`2560×1440 @ 200 Hz`) — `720p` ve `1080p`

| Çöz. | Kaynak FPS | Motor | TTFF (ms) | `unique_fps`* | MEMC pass | `motion` / `total` ms | Drop / Delay / Mistimed | `avsync` (ms) | CPU % | GPU ort/tepe % | VRAM (MB) | WS (MB) |
|---|---:|---|---:|---:|---|---:|---|---:|---:|---:|---:|---:|
| 720p | 15 | `libvlc_sw` | 779 | 12,5 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,9 | 4,1 / 9,0 | 2570 | 95,2 |
| 720p | 15 | `mpv_base` | 395 | 12,6 | False | 0 / 0,867 | 0 / 0 / ölçülmedi | 0,00 | 3,4 | 5,7 / 10,0 | 2616 | 149,2 |
| 720p | 15 | `mpv_motion` | 356 | **22,1** | True | 3,167 / 3,514 | 30 / 3 / 31 | +10,06 | 7,8 | 13,8 / 30,0 | 2661 | 201,1 |
| 720p | 23,976 | `libvlc_sw` | 712 | 20,2 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,1 | 8,0 / 27,0 | 2573 | 176,7 |
| 720p | 23,976 | `mpv_base` | 296 | 20,3 | False | 0 / 0,463 | 0 / 0 / ölçülmedi | 0,00 | 3,4 | 6,1 / 10,0 | 2622 | 175,0 |
| 720p | 23,976 | `mpv_motion` | 295 | 23,9 | True | 2,894 / 3,577 | 47 / 2 / 48 | +12,78 | 8,1 | 12,2 / 28,0 | 2672 | 223,0 |
| 720p | 24 | `libvlc_sw` | 704 | 20,2 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,6 | 7,5 / 28,0 | 2578 | 179,7 |
| 720p | 24 | `mpv_base` | 294 | 20,3 | False | 0 / 0,426 | 0 / 0 / ölçülmedi | 0,00 | 3,3 | 6,6 / 11,0 | 2609 | 177,3 |
| 720p | 24 | `mpv_motion` | 290 | 22,9 | True | 4,657 / 5,431 | 50 / 4 / 50 | −2,70 | 7,0 | 20,0 / 43,0 | 2662 | 224,6 |
| 720p | 25 | `libvlc_sw` | 709 | 20,9 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,7 | 9,0 / 41,0 | 2568 | 186,4 |
| 720p | 25 | `mpv_base` | 303 | 21,1 | False | 0 / 0,396 | 0 / 0 / ölçülmedi | 0,00 | 3,3 | 6,1 / 11,0 | 2610 | 183,2 |
| 720p | 25 | `mpv_motion` | 293 | 22,7 | True | 3,985 / 5,130 | 50 / 5 / 52 | −0,14 | 7,6 | 18,6 / 41,0 | 2653 | 225,7 |
| 720p | 29,97 | `libvlc_sw` | 700 | 25,0 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,5 | 6,2 / 10,0 | 2563 | 185,4 |
| 720p | 29,97 | `mpv_base` | 308 | 25,2 | False | 0 / 0,527 | 0 / 0 / ölçülmedi | 0,00 | 3,6 | 6,2 / 11,0 | 2606 | 183,6 |
| 720p | 29,97 | `mpv_motion` | 293 | 24,4 | True | 3,448 / 3,873 | 61 / 2 / 61 | −1,19 | 7,1 | 17,1 / 34,0 | 2660 | 230,0 |
| 720p | 30 | `libvlc_sw` | 702 | 25,1 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,1 | 7,8 / 29,0 | 2570 | 189,9 |
| 720p | 30 | `mpv_base` | 304 | 25,3 | False | 0 / 0,632 | 0 / 0 / ölçülmedi | 0,00 | 3,8 | 7,4 / 11,0 | 2610 | 227,5 |
| 720p | 30 | `mpv_motion` | 288 | 25,0 | True | 3,046 / 3,641 | 61 / 2 / 61 | −2,18 | 7,2 | 14,1 / 29,0 | 2653 | 230,2 |
| 1080p | 15 | `libvlc_sw` | 708 | 12,4 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,8 | 5,9 / 21,0 | 2570 | 195,5 |
| 1080p | 15 | `mpv_base` | 396 | 12,6 | False | 0 / 1,663 | 0 / 0 / ölçülmedi | 0,00 | 3,3 | 6,3 / 11,0 | 2693 | 237,2 |
| 1080p | 15 | `mpv_motion` | 385 | **21,1** | True | 2,781 / 13,888 | 30 / 4 / 32 | −3,23 | 7,5 | 13,3 / 30,0 | 2740 | 306,9 |
| 1080p | 23,976 | `libvlc_sw` | 702 | 20,0 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,1 | 8,1 / 30,0 | 2570 | 267,0 |
| 1080p | 23,976 | `mpv_base` | 323 | 19,7 | False | 0 / 1,490 | 0 / 0 / ölçülmedi | 0,00 | 4,2 | 8,0 / 16,0 | 2684 | 254,0 |
| 1080p | 23,976 | `mpv_motion` | 303 | 20,1 | True | 3,988 / 12,224 | 51 / 4 / 52 | +13,08 | 7,2 | 19,4 / 38,0 | 2730 | 258,4 |
| 1080p | 24 | `libvlc_sw` | 709 | 20,2 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,2 | 8,6 / 33,0 | 2565 | 208,9 |
| 1080p | 24 | `mpv_base` | 334 | 19,9 | False | 0 / 1,378 | 0 / 0 / ölçülmedi | 0,00 | 3,5 | 7,1 / 14,0 | 2684 | 251,3 |
| 1080p | 24 | `mpv_motion` | 315 | 18,7 | True | 3,818 / 6,294 | 51 / 5 / 53 | +1,05 | 8,6 | 17,6 / 40,0 | 2735 | 318,4 |
| 1080p | 25 | `libvlc_sw` | 700 | 20,9 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,1 | 8,7 / 39,0 | 2570 | 281,7 |
| 1080p | 25 | `mpv_base` | 320 | 20,9 | False | 0 / 1,466 | 0 / 0 / ölçülmedi | 0,00 | 3,2 | 7,1 / 14,0 | 2688 | 259,9 |
| 1080p | 25 | `mpv_motion` | 306 | 21,5 | True | 3,441 / 11,415 | 52 / 5 / 54 | +1,58 | 7,0 | 16,8 / 41,0 | 2728 | 324,3 |
| 1080p | 29,97 | `libvlc_sw` | 708 | 24,4 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,3 | 9,7 / 35,0 | 2571 | 284,1 |
| 1080p | 29,97 | `mpv_base` | 321 | 23,7 | False | 0 / 1,672 | 0 / 0 / ölçülmedi | 0,00 | 3,5 | 9,7 / 17,0 | 2691 | 269,0 |
| 1080p | 29,97 | `mpv_motion` | 306 | 22,3 | True | 2,848 / 9,186 | 62 / 3 / 62 | +2,28 | 7,9 | 14,7 / 31,0 | 2735 | 327,3 |
| 1080p | 30 | `libvlc_sw` | 717 | 24,7 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,0 | 6,0 / 10,0 | 2565 | 264,1 |
| 1080p | 30 | `mpv_base` | 331 | 24,3 | False | 0 / 1,604 | 0 / 0 / ölçülmedi | 0,00 | 3,1 | 9,3 / 16,0 | 2684 | 213,6 |
| 1080p | 30 | `mpv_motion` | 314 | 21,5 | True | 2,783 / 9,107 | 62 / 3 / 62 | −1,14 | 7,2 | 15,0 / 31,0 | 2726 | 325,0 |

### 5.2 `DISPLAY2` (`2560×1440 @ 144 Hz`, İkincil Monitör) — Seçili Alt Küme

| Çöz. | Kaynak FPS | Motor | TTFF (ms) | `unique_fps`* | MEMC pass | `motion` / `total` ms | Drop / Delay / Mistimed | `avsync` (ms) | CPU % | GPU ort/tepe % | VRAM (MB) | WS (MB) |
|---|---:|---|---:|---:|---|---:|---|---:|---:|---:|---:|---:|
| 720p | 23,976 | `libvlc_sw` | 701 | 20,2 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,7 | 6,8 / 31,0 | 2563 | 306,0 |
| 720p | 23,976 | `mpv_base` | 305 | 20,1 | False | 0 / 0,450 | 0 / 0 / ölçülmedi | 0,00 | 3,4 | 5,4 / 8,0 | 2610 | 262,8 |
| 720p | 23,976 | `mpv_motion` | 287 | 23,3 | True | 2,945 / 3,619 | 47 / **60** / 79 | −1,78 | 7,5 | 10,8 / 26,0 | 2653 | 306,0 |
| 720p | 25 | `libvlc_sw` | 701 | 20,9 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 3,6 | 7,5 / 23,0 | 2563 | 267,0 |
| 720p | 25 | `mpv_base` | 300 | 21,0 | False | 0 / 0,603 | 0 / 0 / ölçülmedi | 0,00 | 3,4 | 5,6 / 10,0 | 2616 | 259,3 |
| 720p | 25 | `mpv_motion` | 286 | 21,5 | True | 4,741 / 5,798 | 51 / **59** / 89 | **−24,15** | 7,1 | 17,1 / 38,0 | 2663 | 300,6 |
| 720p | 30 | `libvlc_sw` | 709 | 24,9 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,0 | 9,4 / 41,0 | 2567 | 268,0 |
| 720p | 30 | `mpv_base` | 303 | 25,2 | False | 0 / 0,364 | 0 / 0 / ölçülmedi | 0,00 | 3,6 | 6,5 / 12,0 | 2604 | 268,4 |
| 720p | 30 | `mpv_motion` | 292 | 24,9 | True | 3,437 / 4,120 | 58 / **60** / 97 | −0,97 | 8,2 | 13,4 / 30,0 | 2656 | 307,9 |
| 1080p | 23,976 | `libvlc_sw` | 709 | 20,0 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,3 | 8,1 / 31,0 | 2564 | 243,8 |
| 1080p | 23,976 | `mpv_base` | 322 | 19,7 | False | 0 / 1,819 | 0 / 0 / ölçülmedi | +0,01 | 3,4 | 7,3 / 12,0 | 2683 | 271,1 |
| 1080p | 23,976 | `mpv_motion` | 312 | 20,3 | True | 3,022 / 10,585 | 47 / **60** / 88 | **−17,59** | 7,2 | 13,5 / 32,0 | 2725 | 329,5 |
| 1080p | 25 | `libvlc_sw` | 702 | 21,0 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,0 | 8,2 / 33,0 | 2564 | 276,7 |
| 1080p | 25 | `mpv_base` | 321 | 20,8 | False | 0 / 1,500 | 0 / 0 / ölçülmedi | +0,01 | 3,5 | 7,8 / 15,0 | 2683 | 278,8 |
| 1080p | 25 | `mpv_motion` | 311 | 19,9 | True | 2,732 / 9,903 | 49 / **60** / 90 | **−18,04** | 7,7 | 12,2 / 29,0 | 2726 | 335,7 |
| 1080p | 30 | `libvlc_sw` | 714 | 24,9 | n/a | 0 / 0 | 0 / ölçülmedi / ölçülmedi | ölçülmedi | 4,3 | 8,8 / 26,0 | 2571 | 276,6 |
| 1080p | 30 | `mpv_base` | 322 | 24,1 | False | 0 / 1,397 | 0 / 0 / ölçülmedi | 0,00 | 3,6 | 9,0 / 17,0 | 2690 | 276,8 |
| 1080p | 30 | `mpv_motion` | 309 | 20,1 | True | 4,114 / 11,437 | 63 / **57** / 96 | **−20,24** | 7,1 | 19,2 / 42,0 | 2734 | 337,4 |

**Not:** `dropped` sayısı `mpv_motion` koşularında kaynak FPS ile neredeyse birebir (`~2× kaynak FPS`: 15 FPS → 30 drop, 25 FPS → 50 drop, 30 FPS → 61–63 drop) arttı. İkincil monitörde (`DISPLAY2`) Windows DWM senkronizasyon uyumsuzluğu `delayed` değerini `2–5`’ten **`57–60`**’a çıkardı.

---

## 6. Kanal Geçişi, Kopma Toparlanması, Çoklu İz, Tam Ekran ve Monitör Değişimi

| Senaryo | `libvlc_sw` | `mpv_base` | `mpv_motion` |
|---|---|---|---|
| **50 yerel HTTP TS kanal geçişi** | **50/50** · medyan `483 ms` · P95 `499,1 ms` · maks `529 ms` · WS `82,7→143,4 MB` · Handle `494→902` | **50/50** · medyan **`16,5 ms`** · P95 `31,6 ms` · maks `320 ms` · WS `128,1→254,0 MB` · Handle `901→1147` | **50/50** · medyan **`16,0 ms`** · P95 `32,6 ms` · maks `283 ms` · WS `185,3→267,0 MB` · Handle `930→1171` |
| **HTTP kopma algılama** | `detectedEnd=false` (6 s içinde olay gelmedi) | **`detectedEnd=true`** (`detectMs` ölçülmedi — bkz. not) | ölçülmedi |
| **Yeniden bağlanma (toparlanma)** | Başarılı, `467 ms` | Başarılı, **`84 ms`** | ölçülmedi |
| **Çoklu ses & altyazı (`multitrack.mkv`)** | 3 ses / 3 altyazı, geçiş OK (`aid=2`, `spu=4`) | 5 toplam iz, geçiş OK (`aid=2`, `sid=2`, kapatma `no`) | ölçülmedi |
| **Tam ekran `2560×1440 @ 200 Hz`** | ölçülmedi | ölçülmedi | `motion` pass aktif (`4,31 ms`, toplam `7,635 ms`) |
| **Monitör taşıma (`DISPLAY1→DISPLAY2`)** | ölçülmedi | ölçülmedi | `display-fps`: `199.999` → **`199.999` (1,5 s içinde güncellenmedi)** |

*Notlar:*
- `switch50` testinde `libvlc_sw` `:network-caching=300` ve `DecodedVideo > 0` bekledi; `libmpv` `reconfig && playback-time >= 0.0` bekledi. Farkın bir bölümü LibVLC’nin 300 ms önbelleklemesinden gelir; buna rağmen `libmpv` ilk kare ve kanal geçişinde belirgin şekilde hızlıdır.
- `reconnect_mpv` testinde `detectMs` değerinin `-1` yazılması test koşucusunun `ended` koşulu sonrası zamanlayıcı kontrolündeki sıralama hatasıdır (`detectedEnd=true` gerçekleşti); kesin algılama süresi bu nedenle `"ölçülmedi"` sayılmalıdır.

---

## 7. Ölçülemeyenler ve Doğrulanmamış Kapsam

- **Gerçek çıkış FPS’i (`60–200 FPS`):** `CopyFromScreen` tabanlı yakalama `~20–25 Hz` tavanında kaldığı için `30 FPS` üstündeki benzersiz kare sayısı doğrudan **ölçülmedi**. (Bunun için DXGI Desktop Duplication veya yüksek hızlı harici yakalama gerekir.)
- **Ek uçtan uca (cam-to-cam) gecikme:** **ölçülmedi** (fiziksel yüksek hızlı kamera veya donanımsal gecikme ölçer gerektirir).
- **60 Hz ve 120 Hz monitörler:** Bu sistemde fiziksel olarak yalnızca `200 Hz` ve `144 Hz` ekranlar mevcuttur; 60 Hz ve 120 Hz **ölçülmedi**.
- **AMD ve Intel GPU’lar:** Yalnızca `NVIDIA GeForce RTX 3060` (sürücü `621.40`) sınandı; AMD ve Intel **ölçülmedi**.
- **Uzun süreli `libmpv` oynatma (30 dk soak) ve gerçek IPTV sağlayıcısı:** **ölçülmedi** (plan gereği yalnızca RC1 LibVLC soak koşuldu; gerçek IPTV kaynağını kullanıcı test edecek).
- **HDR / Büyütme (FSR 1) / Deblock filtreleri:** Aşama 5 kapsamında olduğundan bu raporda **ölçülmedi**.
- **`libvlc` `delayed` / `mistimed` / `avsync` sayaçları:** LibVLC 3 API’si doğrudan eşdeğer sayaç sunmadığından **ölçülmedi**.

---

## 8. Kanıt Dosyaları

Tümü workspace dışında şu kök dizindedir:  
`%USERPROFILE%\.gemini\antigravity\brain\95436360-9cf7-4c78-9a02-a173d110df6b\scratch\motor-eval\`

- **Aşama 1 (RC1):**
  - `rc1\xunit.txt`
  - `rc1\smoke\result.txt`
  - `rc1\soak\soak.csv`
- **Aşama 2 (`MotorBench` & ham çıktılar):**
  - `evidence\probe_official.txt`, `evidence\probe_official_full.log`, `evidence\probe_official_vopasses.json`
  - `evidence\probe_zhongfly.txt`, `evidence\probe_zhongfly_full.log`, `evidence\probe_zhongfly_vopasses.json`
  - `evidence\memc_verify_summary.json`
  - `evidence\matrix.csv`
  - `evidence\switch50.json`
  - `evidence\features.json`
  - `evidence\vopasses_mpv_*.json`, `evidence\log_mpv_*.txt`, `evidence\profile_*.json`
  - `evidence\memc_libvlc_sw_DISPLAY1_200Hz_inter.png`
  - `evidence\memc_mpv_blend_DISPLAY1_200Hz_inter.png`, `evidence\memc_mpv_blend_DISPLAY1_200Hz_dual.png`
  - `evidence\memc_mpv_motion_DISPLAY1_200Hz_inter.png`, `evidence\memc_mpv_motion_DISPLAY1_200Hz_dual.png`, `evidence\memc_mpv_motion_DISPLAY1_200Hz_cutblend.png`
  - `evidence\memc_mpv_motion_DISPLAY2_144Hz_inter.png`, `evidence\memc_mpv_motion_DISPLAY2_144Hz_cutblend.png`
- **Karşılaştırma aracı ve sentetik test medyaları:**
  - `MotorBench\` (`MotorBench.csproj`, `LibMpv.cs`, `FrameAnalyzer.cs`, `SystemSampler.cs`, `Program.cs`)
  - `media\memc_bar_1080p_30fps.mkv`, `media\clip_{720p,1080p}_{15,23.976,24,25,29.97,30}fps.mkv`
