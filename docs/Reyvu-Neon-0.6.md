# Reyvu v0.6.0 — Teslim ve Doğrulama Raporu

Tarih: 21 Aralık 2026  
Durum: **Yerel paket hazır** (GitHub Release yayını kullanıcı onayı bekliyor)

## Yapılan Değişiklikler

### Çekirdek Katman (`Reyvu/Core` — saf `net10.0`)
- **[Playlist.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Core/Playlist.cs):** `/series/` yolundaki içerikler ve `SxxExx` / `Sxx EXX` / `NxNN` / `Sezon X Bölüm Y` kalıpları artık `Kind.Series` olarak ayrıştırılıyor ve aynı dizi altındaki bölümler tek bir dizi kartı altında sezon/bölüm sıralı (`PlaylistResult.SeriesEpisodes`) gruplanıyor. `User-Agent` `Reyvu/0.6` oldu.
- **[Library.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Core/Library.cs):** `favorited_at` sütun migrasyonu (`EnsureColumns()`), `RemoveFromHistory(id)`, `ClearHistory()` (favorileri korur) ve `IsCompleted(id)` (%95 eşik).
- **[Media.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Core/Media.cs):** Sabit Türkçe `"B"` ve `"2 sa 46 dk"`/`"2 sezon"` metinleri 5 dilde dinamik hale getirildi (`LocalizedDurationText`, `common.season_episode_short`).
- **[Localization.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Core/Localization.cs):** 5 dilin tamamına (`tr`, `en`, `de`, `es`, `fr`) tüm yeni v0.6.0 anahtarları ve `CleanLabel()` yardımcısı eklendi.
- **[Epg.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Core/Epg.cs):** `User-Agent` `Reyvu/0.6` olarak güncellendi.

### Yeni Modüler WPF Görsel Katmanı (`Reyvu/UI`) & Stiller
- **[Icons.cs](file:///d:/Projects/IPTV%20Player/Reyvu/UI/Icons.cs):** Fonttan bağımsız, 40+ donmuş (`Freeze()`) Lucide tarzı `StreamGeometry` vektör ikonu.
- **[Theme.cs](file:///d:/Projects/IPTV%20Player/Reyvu/UI/Theme.cs):** Sayfa bazlı renk kimliği (Hub Lime `#BDF574`, Canlı TV Coral `#FF5A67`, Filmler/Diziler Altın `#EDC58E`, Listem Amber `#F6C453`, Geçmiş Cyan `#38BDF8`), kategori renk rozetleri ve görselsiz/demo kartlar için çok-duraklı gradyan + filigran ikonlu kapak üreticisi (`BuildFallbackArt`). Türkçe `I/ı` büyük harf düzeltmeli `Monogram()`.
- **[ArtworkLoader.cs](file:///d:/Projects/IPTV%20Player/Reyvu/UI/ArtworkLoader.cs):** Merkezi asenkron görsel yükleyici (LRU 512 önbellek, `SemaphoreSlim(8)`, 5 dk negatif önbellek, `User-Agent: Reyvu/0.6`).
- **[App.xaml](file:///d:/Projects/IPTV%20Player/Reyvu/App.xaml):** Koyu tema `PasswordBox`, `CheckBox`, `CardButton`, `CinemaCardButton`, `IconButton`, `DangerOutline`, `Button` disabled durumları, `ComboBox` `TextTrimming` ve yatay/dikey `ScrollBar`.

### Ana Arayüz, Oynatıcı ve Kaynak Yönetimi
- **[MainWindow.xaml](file:///d:/Projects/IPTV%20Player/Reyvu/MainWindow.xaml) & [MainWindow.xaml.cs](file:///d:/Projects/IPTV%20Player/Reyvu/MainWindow.xaml.cs):** Vektör ikonlu sol menü + renkli kaynak durum noktası + `v0.6` rozeti, aktif sayfa renk geçişi, 8 sütunlu tek satır ızgara, kategori değiştirirken ve kanal ararken yayını kesmeme, resize scroll koruması, `Listem` tür filtreleri ve ayrı canlı/VOD düzeni, `İzleme geçmişi` temizleme/silme + tamamlanmışları "İzlemeye devam et"ten eleme, büyük global aramada tür sekmeleri ve 500 sonuç sınırı (`Daha fazla göster`).
- **[Playback.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Playback.cs):** Vektör ikonlu kontroller, kanal değiştirme butonları (`Önceki`/`Sonraki`), kalıcı SQLite ses ve `Mute` senkronu, pürüzsüz timeline scrub (bırakınca tek seek), çift tıklama tam ekran, LibVLC'den dinamik çözünürlük rozeti (`4K`/`1080p`/`720p`/`SD`), VOD'da yukarı/aşağı ses kontrolü.
- **[Sources.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Sources.cs):** Sekmeli M3U/Xtream dialogu, mevcut kaynak ön-doldurma, tek seferlik açışta `source.dat` korunması, `Enter`/`Esc` kısayolları, koyu tema bildirim/onay dialogları (`ShowNotice`/`ShowConfirm`), ayrı `detailsVersion` sayacı ve birleşik M3U+Xtream sezon/bölüm açıcısı.

## Doğrulama Sonuçları

| Test | Sonuç |
|---|---|
| `dotnet test Reyvu.Tests -c Debug` | **43/43 PASSED** (1 s, 0 hata) |
| `dotnet test Reyvu.Tests -c Release` | **43/43 PASSED** (1 s, 0 hata) |
| `dotnet build Reyvu -c Debug` | **0 Uyarı, 0 Hata** |
| İzole WPF `Smoke.cs` (`REYVU_TEST`) | **66/66 OK, 0 FAIL, PASS** |
| 50 kanal geçişi | `50/50`, medyan `1015 ms`, bellek `280 MB → 260 MB`, handle `1346 → 976` |
| 10.000 kanal UI sanallaştırma | `62 ms` yükleme, `11 ms` Türkçe arama |
| Gerçek 52.071 satırlık M3U (anonim) | `628 ms`: `7.298` Canlı TV (`52` grup), `10.406` Film (`18` grup), `1.640` Dizi kartı (`1.631` gruplanmış, `2.990` sezon, `34.358` bölüm, `9` tekil, `21` grup) |

## Yerel Paketler

| Dosya | Boyut | SHA-256 |
|---|---|---|
| `release/Reyvu-v0.6/Reyvu.exe` | Self-contained (`FileVersion 0.6.0.0`, `0` Demo JPG) | — |
| `release/Reyvu-0.6.0-Setup-win-x64.exe` | `71,044,201` bayt | `7e3b3c1b66793c1b500dfd6feb9feecf8cc99a564b08500ab34c0bbbc4a05eea` |
| `release/Reyvu-0.6.0-win-x64.zip` | `116,784,217` bayt | `438d7e777aeed18db32b5526a607aaa8db14515a14bba917af5bc0ed16804fc3` |

Doğrulama dosyası: `release/SHA256SUMS-v0.6.0.txt`  
Masaüstü kısayolu: `%USERPROFILE%\OneDrive\Masaüstü\Reyvu.lnk` → `D:\Projects\IPTV Player\release\Reyvu-v0.6\Reyvu.exe`
