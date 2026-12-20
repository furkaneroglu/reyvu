# Reyvu v0.4.0 — Değişiklikler, Stres Ölçümleri ve Doğrulama Raporu

**Kapsam:** Native Windows WPF + LibVLCSharp uygulaması `v0.3.0` → `v0.4.0` sürümüne yükseltildi. Ölçeklenebilirlik (10.000+ kanal ve 50+ MB XMLTV), kararlılık (LibVLC handle sızıntı düzeltmeleri, `MediaPlayer` yeniden kullanımı, yarı-açık TCP donma kurtarma), yeni Reyvu marka simgesi/banner, GPL-3.0 lisansı, telifsiz paketleme ve herkese açık GitHub deposu (`furkaneroglu/reyvu`) tamamlandı. Önceki `v0.1`/`v0.2`/`v0.3` paketlerine ve kullanıcı verilerine (`%LOCALAPPDATA%\Reyvu\`) dokunulmadı.

## 1. Uygulanan Değişiklikler

1. **Marka Simgesi ve Telifsiz Paketleme (`Reyvu/Assets/`, `docs/assets/`, `Reyvu/Reyvu.csproj`, `Reyvu/MainWindow.xaml`, `Reyvu/Sources.cs`):**
   - Gemini Nano Banana ile özgün geometrik lime (`#BDF574`) V/play-prism uygulama simgesi ve README banner üretildi.
   - Çok çözünürlüklü Vista+ PNG sıkıştırmalı `Reyvu/Assets/reyvu.ico` (16/24/32/48/64/128/256 px), `Reyvu/Assets/reyvu-icon.png` (256 px) ve `docs/assets/reyvu-banner.png` (1280 px) oluşturuldu.
   - `.exe` uygulama simgesi (`<ApplicationIcon>`), pencere simgesi, diyalog simgeleri ve sol menü logosu güncellendi.
   - Telifli `assets/*.jpg` kopyalaması `IncludeDemoAssets=true` koşuluna bağlandı (varsayılan `false`). Eksik görsel durumunda şık koyu gradyan yedek kartları (`MissingArtBrush`) gösteriliyor.
2. **Büyük Katalog ve 50+ MB XMLTV EPG (`Reyvu/Core/Library.cs`, `Catalog.cs`, `Epg.cs`, `Playlist.cs`, `App.xaml`, `MainWindow.xaml.cs`, `Sources.cs`):**
   - `Library.Normalize`: ASCII hızlı yol (sıfır LINQ, `stackalloc`) ve Türkçe `İ`/`I`/`ı` pariteli ayrıştırma.
   - `CatalogSearchIndex`: Ön-indekslenmiş arama ve tek kelimelik sorgularda birleşik string ayırmasını önleyen `Catalog.FilterChannels`.
   - `Xmltv`: İsteğe bağlı `allowedChannelKeys` kanal filtresi (50+ MB küresel XMLTV beslemelerinde eşleşmeyen `<programme>` düğümlerini içerik okumadan atlar), yerel string havuzu (`channelId`/`category`), `list.TrimExcess()`, ikili arama (`GetSchedule`) ve `EpgGuide` kanal çözümleme önbelleği.
   - `Playlist`: `SocketsHttpHandler` (otomatik `GZip`/`Deflate`, `User-Agent: Reyvu/0.4`) ve `JsonDocument.ParseAsync` ile akışlı JSON ayrıştırma (tepe bellek kullanımını düşürür).
   - WPF Arayüz: `ComboBox` için `VirtualizingStackPanel`, önbellekli donmuş fırçalar (`Paint`), `ChannelRow` (`ObservableObject`) üzerinde gecikmeli/LRU önbellekli (en fazla 256) asenkron logo yükleyici, O(1) `RefreshPlayingIndicators`, yerinde `RefreshChannelRowSubtitles` ve 140 ms `channelSearchDebounce`.
3. **Oynatma Kararlılığı, Handle Sızıntısı Düzeltmesi ve Donma Kurtarma (`Reyvu/Playback.cs`, `Reyvu/Core/ReconnectState.cs`):**
   - `ReadProgressCounter()` ve `RefreshTracks()` içinde `using var` ile yerel LibVLC `Media` tutamaç sızıntıları kapatıldı.
   - Normal sağlıklı kanal geçişlerinde tek `MediaPlayer` örneği yeniden kullanılıyor; donmuş veya yeniden bağlanan oturumlarda eski oynatıcı `Video.MediaPlayer` bağlantısından koparılıp sıralı arka plan kuyruğunda (`disposalChain`) temizleniyor.
   - **Yarı-açık TCP donma düzeltmesi:** Canlı akışlarda LibVLC istatistik sayacı (`DecodedVideo + DecodedAudio + DemuxReadBytes`) gözlemlendikten sonra `player.Time` saat kaymasının `lastProgressUtc` zamanlayıcısını sıfırlaması engellendi.

## 2. Doğrulama Sonuçları

- **xUnit (`Reyvu.Tests`, Debug ve Release):** `30/30` geçti (`~1 sn`, `0` hata).
  - Yeni `ScaleAndCompatibilityTests`: Türkçe/ASCII `Normalize` paritesi, 10.000 kanallı M3U ayrıştırma/arama, 53 MB sıkıştırılmamış ve `.xml.gz` XMLTV filtreli ayrıştırma, gzip sıkıştırmalı sahte Xtream akışlı JSON + bozuk giriş dayanıklılığı ve görselsiz `Demo` kataloğu.
  - Yeni `ReconnectStateTests.FreezesWhenProgressCounterStallsEvenIfPlayerTimeDrifts`.
- **Debug ve Release Derleme:** `0` uyarı, `0` hata.
- **İzole WPF Smoke & Stres (`REYVU_TEST`, CPU varsayılan):** `PASS` (`0` `FAIL` — önceki tüm v0.3 kontrolleri + yeni v0.4 kontrolleri):
  - Uygulama simgesi doğrulandı (`window icon assigned`).
  - **Yarı-açık TCP donma kurtarma:** İlk paket gönderilip soket açık tutulduğunda `FreezeTimeout` → 3 deneme → `Exhausted` (`reqs=4`) → sunucu dönünce elle **Yeniden dene** ile `Playing` durumuna dönüş doğrulandı.
  - **50 ardışık kanal değişimi (`MediaPlayer` yeniden kullanım öncesi vs sonrası):**
    - Önceki (her geçişte yeni `MediaPlayer` + paralel `Dispose`): Bellek `278 MB → 444 MB` (+166 MB), OS handle `1363 → 2883` (+1520 sızıntı).
    - **Sonraki (`v0.4.0`):** **`50/50`** başarılı, median **`1041 ms`**, max **`1053 ms`**, bellek **`273 MB → 262 MB`** (-11 MB), OS handle **`1368 → 987`** (-381, sızıntı yok).
  - **10.000 kanallı sanallaştırılmış WPF UI:** Yükleme **`52 ms`**, Türkçe arama (`"istanbul ozel"`) **`11 ms`**.

## 3. CPU vs Deneysel GPU (`REYVU_GPU=1`) Ölçümü

Aynı `Smoke.cs` senaryosu ile (NVIDIA GeForce RTX 3060):

| Kip | Sonuç | 50 Geçiş (Median / Max) | Bellek | Handle | Decoder / `h264` Uyarı Satırı |
|---|---|---:|---:|---:|---:|
| **CPU (varsayılan)** | `PASS` | `1041 ms` / `1053 ms` | `273 → 262 MB` | `1368 → 987` | `14` |
| **GPU (`REYVU_GPU=1`, D3D11VA)** | `PASS` | `852 ms` / `1059 ms` | `328 → 300 MB` | `1439 → 983` | `77` |

**Karar:** `REYVU_GPU=1` kanal geçişinde ~189 ms daha hızlı olsa da `get_buffer() failed` / `no frame!` uyarı sayısının belirgin biçimde yüksek olması (77 vs 14) ve daha yüksek başlangıç belleği nedeniyle **CPU varsayılan olarak korundu**.

## 4. Paket ve Açık Kaynak Deposu

- `release/Reyvu-v0.4/Reyvu.exe`: `ProductVersion 0.4.0`, `FileVersion 0.4.0.0`, gömülü Win32 simge doğrulandı, `libvlc/win-x64/libvlc.dll`, `libvlccore.dll` ve `Example/Test.m3u` mevcut, `Demo/*.jpg` sayısı: **`0`**.
- `release/Reyvu-0.4-win-x64.zip`: `116.729.694` bayt (telifli Demo JPG'leri çıkarıldığı için v0.3'e göre ~8,4 MB daha küçük).
- Lisans: `LICENSE` (GNU GPL-3.0 verbatim).
- GitHub deposu: `https://github.com/furkaneroglu/reyvu` (`public`, `main`).
