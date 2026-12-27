# Reyvu 1.0 RC4 · Windows x64

Bu sürüm, `v1.0.0-rc.3` sonrasında kullanıcı geri bildirimleriyle geliştirilen 5 iyileştirmeyi (dizi arama ve alaka/denge sıralaması, sol alt köşe son eşitleme & *Şimdi eşitle* kartı, standart `2:3` / `16:9` yüksek kaliteli kapak çerçeveleme, sıralamadan ayrı tam genişlikli cam **Türler** paneli ve gerçek IMDb puanları + *Yüksek IMDb* sıralaması) içeren sürüm adayıdır (`v1.0.0-rc.4`). GitHub ön sürümü (`v1.0.0-rc.4`) olarak yayınlanmıştır.

> Not: Kullanıcı talebiyle `release/` altındaki eski yerel paketler RC4 doğrulandıktan sonra temizlenmiş, `%LOCALAPPDATA%\Reyvu\` kullanıcı profili korunmuştur.

---

## 1. RC3’ten bu yana değişiklikler

- **Aramada Dizi Sonuçları & Alaka Sıralaması (`Reyvu/Core/Playlist.cs`, `Catalog.cs`, `MainWindow.xaml.cs`):**
  - M3U dizi algılama genişletildi (`1. Sezon 2. Bölüm`, `S01B02`, `Episode`/`Ep`/`Bölüm` ve `TR DİZİ` / `Series` grup tespiti); Xtream’de hem dizi (`[...]`) hem nesne (`{"1": {...}}`) JSON yanıtları desteklenir.
  - `CatalogSearchIndex` dizi bölüm başlıklarını da indeksler; `SearchAndRank` sonuçları alaka sırasına dizer; `SelectBalancedPage` ilk 500 sonuçta dizilerin kalabalık canlı/film listeleri altında kaybolmasını engeller.
  - Arama görünümündeki 4 tür çipi (`Tümü`, `Canlı TV`, `Filmler`, `Diziler`) her zaman görünür (0 sonuçlu olan pasif).
- **Sol Alt Köşe Son Güncelleme & "Şimdi eşitle" Kartı (`Reyvu/Core/SourceSync.cs`, `MainWindow.xaml`, `Sources.cs`):**
  - İçerik sayısının hemen altında SQLite kalıcı son eşitleme zamanı (`source.last_sync_utc`: *Az önce / HH:mm / tarih*) ve tek tıkla **Şimdi eşitle** düğmesi.
  - Dar menü modunda simge düzenine uyum sağlar.
- **Standart ve Yüksek Kaliteli Kapak Fotoğrafları (`Reyvu/Core/ArtworkFraming.cs`, `AspectRatioDecorator.cs`, `ArtworkLoader.cs`, `PosterCard.cs`):**
  - Tüm dikey poster kartları standart **`2:3`**, geniş kartlar **`16:9`** orana sabitlendi (kart üstü düğmeler dinamik yüksekliğe göre hizalanır).
  - Dekoderde doğal boyuttan küçük görseller yukarı ölçeklenmez (`ComputeDecodeWidth`); `BitmapScalingMode.Fant` kullanılır; düşük çözünürlüklü ikonlar (`<80×64`) reddedilip temiz vektör kapağa düşer; en-boy oranı aşırı farklı kapaklar bozulmadan **bulanık arka planlı çerçeve (`LetterboxBlur`)** içinde gösterilir.
- **Sıralamadan Tamamen Ayrı Tür Filtresi Paneli (`Reyvu/MainWindow.xaml.cs`):**
  - Filmler / Diziler ekranında üst satırda yalnızca **Sırala** (`Önerilen`, `En yeni`, **`Yüksek IMDb`**, `Ada göre`), hemen altında ayrı tam genişlikli cam **Türler** paneli (tür başına içerik sayısı, seçili türü tek tıkla temizleme hapı, 10+ türde canlı *"Tür ara..."*, 12+ türde *"+N tür daha"* / *"Daha az göster"*).
- **IMDb Puanları (`Reyvu/Core/Media.cs`, `Playlist.cs`, `HeroShowcase.cs`, `PosterCard.cs`, `Sources.cs`):**
  - Xtream (`rating` / `rating_5based`), M3U (`imdb-rating`, `imdb`, `tvg-rating`, `rating` ve başlıktaki açık `IMDb 8.4` / `(7.5/10)` / `★ 9.1` desenleri) ve örnek katalogdan okunan gerçek puanlar kartlarda, Hero’da, detay sayfasında ve arama önizlemesinde altın yıldızlı rozet olarak gösterilir. Puan verisi olmayan içeriklere uydurma puan eklenmez.
- **5 dil (`tr`/`en`/`de`/`es`/`fr`):** 15 yeni `rail.sync_*`, `cinema.*`, `common.imdb_badge` anahtarı 5 dilde eklendi.
- **Sürüm `1.0.0-rc.4`:** `Reyvu/Reyvu.csproj`, `Reyvu/MainWindow.xaml` (`v1.0 RC4`) ve `installer/Reyvu.iss`.

---

## 2. Doğrulama sonuçları (28 Aralık 2026)

| Kontrol | Sonuç | Detay |
| --- | --- | --- |
| `dotnet build Reyvu -c Debug` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.4`) |
| `dotnet build Reyvu -c Release` | **PASS** | `0 Uyarı, 0 Hata` (`1.0.0-rc.4`) |
| `dotnet test Reyvu.Tests -c Debug` | **109/109 geçti** | `0 başarısız, 0 atlanan` (14 yeni `CatalogEnhancementsTests` dahil) |
| `dotnet test Reyvu.Tests -c Release` | **109/109 geçti** | `0 başarısız, 0 atlanan` |
| `Smoke.cs` — **`LibMpv` varsayılan** (RC4 son baytlar) | **164 OK, 0 FAIL, PASS** | `50/50` kanal geçişi medyan **`67 ms`**, maks `95 ms`, bellek `319→304 MB`, handle `1124→925` |
| `Smoke.cs` — **`LibVlc` otomatik geri dönüş** (RC4 son baytlar) | **146 OK, 0 FAIL, PASS** | `50/50` kanal geçişi medyan **`1039 ms`**, maks `1072 ms`, bellek `297→284 MB`, handle `1439→1376` |
| Release RC4 izole başlatma (`release/Reyvu-v1.0-RC4/Reyvu.exe`) | **PASS** | `RC4_LAUNCH_ALIVE=True`, `RESPONDING=True`, `DemoJpgs=0`, `ProductVersion=1.0.0-rc.4` |
| Görsel inceleme (`v11_cinema_genres.png`, `v11_search_series.png`, `v11_rail_sync.png`) | **PASS** | `v1.0 RC4` rozeti, ayrı tür paneli, `2:3` posterler, IMDb rozetleri, eşitleme kartı temiz |
| Inno Setup 7.1.1 kurulum derlemesi (`installer/Reyvu.iss`) | **PASS** | `0 hata` (`73,5 sn`) |

*Not:* **30 dakikalık `libmpv` uzun oynatma (`REYVU_SOAK=1`) testi `v1.0.0-rc.2` kapsamında koşulmuştur (`PASS`, `1800 s`, WS `249,2 → 273,9 MB`, Handles `906 → 969`); RC4 üzerinde yeniden koşulmamıştır.**

*Kanıt dosyaları:* `%USERPROFILE%\.gemini\antigravity\brain\95436360-9cf7-4c78-9a02-a173d110df6b\scratch\motor-eval\rc4\smoke-mpv\result.txt`, `smoke-fallback\result.txt`, `smoke-mpv\v11_cinema_genres.png`.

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

---

## 5. Paket dosyaları ve SHA-256 özetleri

Paket dizini: `release/Reyvu-v1.0-RC4/` (`Demo/*.jpg` = `0`, `libmpv/win-x64/libmpv-2.dll`, `Shaders/fsr1.glsl`, `libvlc/win-x64/libvlc.dll`, `LICENSE`, `THIRD-PARTY-NOTICES.md` ve `Example/Test.m3u` dahil).

| Dosya | Boyut | SHA-256 |
| --- | ---: | --- |
| `Reyvu-1.0.0-rc.4-Setup-win-x64.exe` | 105.872.818 bayt (`101,0 MB`) | `6beb6f8f89efd4d90e5bb310a8b7e68068a142789483b688f636d31d71277447` |
| `Reyvu-1.0.0-rc.4-win-x64.zip` | 166.667.366 bayt (`158,9 MB`) | `c5b56e439286d56fe35e6ad727950583076b2373758be80d3fd0da801b351ab9` |
| `Reyvu-v1.0-RC4\Reyvu.exe` | 230.912 bayt (`0,2 MB`) | `3cb1e6a11a0a3b2950bebaddfc889f80ec7f829aad06c0520c3be3cccc2e91e3` |
| `Reyvu-v1.0-RC4\libmpv\win-x64\libmpv-2.dll` | 125.034.496 bayt (`119,2 MB`) | `0c16f6f99523deb708f3d66295cc6b91e1c0475862a4d70ca9a3dfab769c94a2` |

Özet dosyası: `release/SHA256SUMS-v1.0.0-rc.4.txt`.
