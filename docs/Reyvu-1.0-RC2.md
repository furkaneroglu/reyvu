# Reyvu 1.0 RC2 · Windows x64

Bu sürüm, [Reyvu-Antigravity-Plan.md](Reyvu-Antigravity-Plan.md) yol haritasının 3–7. aşamalarını içeren yerel sürüm adayıdır (`v1.0.0-rc.2`). **Mevcut `release/Reyvu-v1.0-RC1/` paketi, eski arşivler ve `%LOCALAPPDATA%\Reyvu\` kullanıcı profili korunmuştur.** Dışarıya Git commit/push veya GitHub Release yayını yapılmamıştır.

---

## 1. RC1’den bu yana değişiklikler (Aşama 3–6)

- **Aşama 3 — Çift oynatma motoru (`IPlaybackBackend`):** `libmpv` (`zhongfly/mpv-winbuild` `2026-12-26-b7b815eabe`, `libplacebo v7.420.0`, `gpu-next` + `d3d11`) varsayılan motor olarak bağlandı; `libmpv-2.dll` yoksa veya başlatılamazsa otomatik **`LibVLC 3.0.24`** geri dönüşü devreye girer (`Reyvu/Core/PlaybackBackend.cs`, `Reyvu/Playback/LibMpvNative.cs`, `LibMpvBackend.cs`, `LibVlcBackend.cs`, `Reyvu/UI/MpvVideoHost.cs`).
- **Aşama 4 — Otomatik kare hızı ve performans yönetimi:** `MotionPerformanceController` (`High` / `Balanced` / `Fast` / `TemporarilyPaused`), `DisplayMonitorInfo` canlı monitör Hz takibi (`display-fps-override`), kanal geçişi/seek temizliği (`FlushInterpolationCache`) ve yüksek yükte kullanıcı tercihini koruyan kademeli kalite düşürme eklendi.
- **Aşama 5 — Üç bağımsız görüntü filtresi:** `VideoEnhancementPlanner` (16 bağımsız kombinasyon), MIT lisanslı AMD FSR 1.0 büyütme gölgelendiricisi (`Shaders/fsr1.glsl`, yalnızca büyütmede aktif), FFmpeg `lavfi deblock`, `DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO` ile `Unsupported` / `DisabledInWindows` / `Enabled` ayrımı ve doğal HDR10/HLG kaynaklarda çift dönüşüm engeli (passthrough).
- **Aşama 6 — Hızlı kurulum ve içerik türüne göre ayarlar:** Tek pencereli `Hızlı görüntü kurulumu` (4 ilk seçim → `enh.live.*`, `enh.movie.*`, `enh.series.*` altında **12 bağımsız SQLite değeri** + `enh.setup_done`), mevcut **44px `PlayerControls`** çubuğunu koruyan kaydırılabilir `AudioPopup`, etkin içerik türü rozeti, donanım engeli vs geçici yük duraklatması ayrımı ve 5 dil (`tr`/`en`/`de`/`es`/`fr`) desteği.

---

## 2. Doğrulama sonuçları (27 Aralık 2026)

| Kontrol | Sonuç | Detay |
| --- | --- | --- |
| `dotnet build Reyvu -c Debug` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.2`) |
| `dotnet build Reyvu -c Release` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.2`) |
| `dotnet test Reyvu.Tests` (Debug & Release) | **89/89 geçti** | `0 başarısız, 0 atlanan` |
| **30 dk `libmpv` uzun oynatma (`REYVU_SOAK=1`)** | **PASS** | `1800 s`, `media_ms=1800000`, `libmpv-2.dll` yüklü (`libvlc.dll` yüklenmedi); WS `249,2 → 273,9 MB` (min `239,1`, maks `273,9`), Private `223,7 → 246,9 MB` (min `216,6`, maks `246,9`), Handles `906 → 969` (min `900`, maks `969`) |
| Stage 6 `Smoke.cs` — `LibMpv` (`DISPLAY1` 200 Hz, HDR açık) | **142 OK, 0 FAIL, PASS** | `50/50` kanal geçişi medyan **`68 ms`** (maks `95 ms`), `windows=1[MainWindow]`, `4 → 12` kopyalama, tür izolasyonu, `Film` geçişinde `hasFsr=True`, geçici yük duraklatması ≠ `windows_hdr_disabled`, `880×560` `maxH=430` |
| Stage 6 `Smoke.cs` — `LibVlc` geri dönüşü | **124 OK, 0 FAIL, PASS** | `fallback=True`, `50/50` medyan `1051 ms` (maks `1064 ms`), `engine_unsupported` gerekçeleri, `maxH=430` |
| RC2 yeniden paketleme `Smoke.cs` (sürüm metni + lisans ekleme sonrası) | Kısmi (pencere konumu / odak kaynaklı) | **`LibMpv`**: `137 OK, 3 FAIL` (`50/50` medyan `79 ms`; pencere **`\\.\DISPLAY2` 144 Hz / HDR kapalı** üzerinde açıldığı için `Stage4 avsync=781 ms`, `secondary monitor` karşılaştırması ve `source_already_hdr` yerine `windows_hdr_disabled` önceliği görüldü; tüm `Stage6` kontrolleri **PASS**). **`LibVlc`**: `123 OK, 1 FAIL` (`50/50` medyan `1032 ms`; tam ekran iz menüsü açıkken pencere odak kaybı kaynaklı tek hata). |
| Release RC2 izole başlatma (`release/Reyvu-v1.0-RC2/Reyvu.exe`) | **PASS** | `RC2_LAUNCH_ALIVE=True`, `RESPONDING=True`, `DemoJpgs=0`, `ProductVersion=1.0.0-rc.2` |

*Soak notu:* 30 dakikalık `libmpv` testinde hiç takılma veya hata olmadı; `WorkingSet` `+24,7 MB` ve `PrivateBytes` `+23,2 MB` artış gösterdi (tanıtıcı sayısı `900–969` aralığında kararlı). Gerçek uzun kullanımda bellek eğiliminin izlenmesi önerilir.

*Kanıt dosyaları:* `%USERPROFILE%\.gemini\antigravity\brain\95436360-9cf7-4c78-9a02-a173d110df6b\scratch\motor-eval\stage7\soak\soak.csv`, `stage6\smoke-mpv\result.txt`, `stage6\smoke-fallback\result.txt`, `stage7\smoke-mpv\result.txt`, `stage7\smoke-fallback\result.txt`.

---

## 3. Donanım, sürücü, monitör ve denenmemiş kapsam

### Fiziksel olarak sınanan ortam
- **İşletim sistemi:** Microsoft Windows 11 Pro `10.0.26300` (x64)
- **GPU ve sürücü:** `NVIDIA GeForce RTX 3060` (12 GB, `10de:2487`, sürücü `32.0.16.2140` / `621.40`)
- **Monitör 1 (`\\.\DISPLAY1`):** `2560×1440 @ 200 Hz`, HDR destekli ve **Windows’ta HDR açık** (`10 bpc`)
- **Monitör 2 (`\\.\DISPLAY2`):** `2560×1440 @ 144 Hz`, HDR destekli fakat **Windows’ta HDR kapalı** (`8 bpc`)

### Sınanan kombinasyonlar
- 16/16 planlayıcı birim testi (`VideoEnhancementTests`).
- Canlı `libmpv` üzerinde: `0000` (hepsi kapalı), `0100` (yalnız FSR 1), `0010` (yalnız `deblock`), `0110` (FSR 1 + `deblock`), `0001` (yalnız SDR→HDR), doğal `hdr10_1080p.mkv` passthrough, ikincil monitörde `windows_hdr_disabled`, `4 → 12` hızlı kurulum, `Canlı TV` / `Film` / `Dizi` izolasyonu ve yeniden açılış kalıcılığı, geçici yük duraklatması vs donanım engeli, 5 dil ve `880×560` dar pencere.

### Fiziksel olarak **sınanmamış** yapılandırmalar
- **AMD GPU’lar** ve **Intel GPU’lar** (Arc / iGPU) — `libmpv` içinde `amf`, `d3d11`, `vaapi-win32`, `vulkan` özellikleri derli olsa da fiziksel test yapılmadı.
- **60 Hz, 75 Hz ve 120 Hz monitörler.**
- **HDR desteklemeyen (yalnız SDR) monitörler** (yalnız birim testlerinde doğrulandı).
- **Gerçek Windows OS DPI ölçekleri** (`%125` / `%150`) — mevcut görüntüler mantıksal çözünürlük simülasyonudur.
- **Gerçek IPTV sağlayıcı yayınları** (kullanıcı kabul testi bekleniyor).

### Bilinen teknik sınır
- **`libplacebo v7.420.0` sahne kesimi (`src/shaders/motion.c:3026`):** Sert sahne kesiminde kaynak kareye atlamak yerine `smoothstep(0, 1, t)` ile kısa kare karışması oluşur. Bu nedenle **MEMC varsayılan olarak kapalıdır** ve arayüzde **Deneysel** olarak işaretlidir.
- **İkincil monitörde MEMC zamanlaması:** `DISPLAY2` (`144 Hz`) üzerinde Windows DWM zamanlaması nedeniyle daha yüksek gecikmeli kare (`delayed`) ve `avsync` sapması görülebilmektedir.

---

## 4. Bileşenler, derleme seçenekleri ve lisans uyumu

Ayrıntılı liste paketin içindeki `THIRD-PARTY-NOTICES.md` ve `LICENSE` dosyalarındadır:
- **Reyvu:** `GPL-3.0` (`LICENSE`)
- **`libmpv-2.dll`** (`zhongfly/mpv-winbuild` `2026-12-26-b7b815eabe`, `125.034.496` bayt, SHA-256 `0c16f6f99523deb708f3d66295cc6b91e1c0475862a4d70ca9a3dfab769c94a2`):
  - `mpv v0.42.0-304-gb7b815eab` (`gpl` etkin, `GPL-2.0-or-later`)
  - `libplacebo v7.420.0` (`LGPL-2.1-or-later`)
  - `FFmpeg N-130939-ge14354e60` (`--enable-nonfree` yok)
  - **GPL-3.0 §6 uyarısı:** İkili paketler herkese açık yayınlanmadan önce sabitlenmiş commit’lere karşılık gelen kaynak arşivleri ve derleme betikleri de yayınla birlikte sunulmalıdır.
- **`LibVLC 3.0.24` / `LibVLCSharp.WPF 3.10.2`:** `LGPL-2.1-or-later` (dinamik bağlı geri dönüş motoru).
- **`Shaders/fsr1.glsl` (AMD FidelityFX FSR 1.0):** `MIT License` (telif bildirimi dosya başında korunmuştur).
- **`CommunityToolkit.Mvvm 8.4.2`, `Microsoft.Data.Sqlite 10.0.16`, .NET 10 / WPF:** `MIT License` (SQLite kamu malı).

---

## 5. Paket dosyaları ve SHA-256 özetleri

Paket dizini: `release/Reyvu-v1.0-RC2/` (`Demo/*.jpg` = `0`, `Example` = `3`, `Shaders/fsr1.glsl` ve `libmpv/win-x64/libmpv-2.dll` dahil).

| Dosya | Boyut | SHA-256 |
| --- | ---: | --- |
| `release/Reyvu-1.0.0-rc.2-Setup-win-x64.exe` | `100,9 MB` | `6c805f38ff72e031ed4dd2ebc83c70ef3031504adc31a811d030685e6ef5cfca` |
| `release/Reyvu-1.0.0-rc.2-win-x64.zip` | `158,9 MB` | `2ca1989db12826201713c67e318eafc9d85ffb8a0682efc22aa9c195b8940144` |
| `release/Reyvu-v1.0-RC2/Reyvu.exe` | — | `739afd392791bd7a7e02ce8b74148a3eabe108b5b6bbcd09fd9d0e3b9421630c` |
| `release/Reyvu-v1.0-RC2/libmpv/win-x64/libmpv-2.dll` | `119,2 MB` | `0c16f6f99523deb708f3d66295cc6b91e1c0475862a4d70ca9a3dfab769c94a2` |

Özet dosyası: `release/SHA256SUMS-v1.0.0-rc.2.txt`. Kurulum dosyası **Inno Setup 7.1.1** ile derlenmiştir (mevcut `LZMAUseSeparateProcess` yönergesi bu sürümde yok sayıldı uyarısı verdi; kurulum sorunsuz üretildi).

---

## 6. Kullanıcı için gerçek IPTV kabul kontrol listesi

1. **Hızlı kurulum (`4 → 12`):** `release/Reyvu-v1.0-RC2/Reyvu.exe` dosyasını açın (isterseniz mevcut profili önce yedekleyin). İlk ekranda dört tercihi seçip kaydedin; **Oynatıcı ayarları** içinde **Canlı TV**, **Film** ve **Dizi** için aynı ayarların kopyalandığını kontrol edin.
2. **İçerik türü izolasyonu ve kalıcılık:** Canlı TV’de bir filtreyi kapatıp Film’e geçin; Film ayarının değişmediğini görün. Uygulamayı kapatıp yeniden açarak tercihlerin korunduğunu doğrulayın.
3. **Kanal geçişi ve kopma toparlanması:** Gerçek IPTV listenizde hızlı kanal geçişini (hedef `<150 ms` yerel önbellekle; gerçek ağda sağlayıcıya bağlı), EPG saatlerini ve bağlantı kesilip gelince yeniden bağlanmayı deneyin.
4. **Görüntü filtreleri:** Düşük çözünürlüklü bir yayında **FSR 1 büyütme** ve **Deblock** filtrelerini önce tek tek, sonra birlikte deneyin. HDR açık ekranda **SDR → HDR** dönüşümünü ve doğal HDR bir içerikte çift dönüşüm yapılmadığını gözlemleyin.
5. **MEMC (Deneysel):** İsterseniz spor/filmde **Otomatik kare hızı** seçeneğini açıp sert sahne kesimlerinde görüntü ve ses uyumunu gözlemleyin; rahatsız ederse kapatın (varsayılan kapalıdır).
6. **İkinci monitör ve gerçek DPI:** Pencereyi diğer monitöre taşıyın; Windows HDR kapalı ekranda **SDR → HDR** anahtarının pasif ve *"Windows’ta HDR kapalı."* gerekçeli göründüğünü kontrol edin.
7. **Tam ekran ve klavye:** Tam ekranda fareyi bırakınca 3 sn’de çubukların gizlendiğini, ayar menüsü açıkken gizlenmediğini ve `Esc` / `Tab` geçişlerinin düzgün çalıştığını doğrulayın.
8. **Raporlama:** Sorun görürseniz GPU modeli, sürücü, monitör Hz, Windows ölçeği, içerik türü ve adımları paylaşın; **URL, kullanıcı adı ve parolanızı paylaşmayın.**
