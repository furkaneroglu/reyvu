# Reyvu v0.7.0 — Liquid Glass & Material Design 3 Teslim Raporu

Tarih: 21 Aralık 2026  
Durum: **Yerel paket hazır** (GitHub Release yayını kullanıcı onayı bekliyor)

## Öne Çıkan Yenilikler

### Windows 11 Liquid Glass & Çerçevesiz Özel Başlık Çubuğu
- **[WindowBackdrop.cs](file:///d:/Projects/IPTV%20Player/Reyvu/UI/WindowBackdrop.cs):** `AllowsTransparency=False` korunarak (LibVLC `VideoView` HWND airspace ile %100 uyumlu) Windows 11 `DwmSetWindowAttribute` (`DWMWA_SYSTEMBACKDROP_TYPE`: `Acrylic` / `Mica` / `Solid`, `DWMWA_USE_IMMERSIVE_DARK_MODE`, `DWMWA_WINDOW_CORNER_PREFERENCE` yuvarlak köşeler) ve `WindowChrome` (`CaptionHeight=48`, `GlassFrameThickness=-1`, Maximized 7px taşma telafisi, tam ekran keskin geçiş) eklendi.
- **[MainWindow.xaml](file:///d:/Projects/IPTV%20Player/Reyvu/MainWindow.xaml):** Klasik Windows başlık çubuğu tamamen kaldırılıp yerine tek birleşik **48px özel Liquid Glass başlık çubuğu** kuruldu (sol: daraltma düğmesi + logo + `v0.7` rozeti, orta: odaklanınca `344px → 426px` genişleyen Spotlight arama kapsülü `Ctrl K`, sağ: Ayarlar + özel `─ / ▢ / ✕` pencere butonları).

### Material Design 3 Expressive & 60 FPS GPU-Hızlandırmalı Hareket Sistemi
- **[Motion.cs](file:///d:/Projects/IPTV%20Player/Reyvu/UI/Motion.cs):** M3 Emphasized Decelerate ve Spring eğrileriyle 60 FPS GPU-hızlandırmalı animasyonlar (`AnimatePageEnter`, ilk 12 kartta `AnimateStaggerCards`, fiziksel yükselme + dokunsal basış `AttachCardHover`, `AnimateNavPill`, `AnimateGradientStop`, `AnimateHeroSwap`, `AnimateDialogOpen`, `StartPulse`, `StartShimmer`, M3 `Toast`). `ReducedMotion` ve test ortamı izolasyonu yerleşiktir.
- **Daraltılabilir M3 Navigasyon Rayı & Kayan Aktif Hap:** Sol menü `216px ↔ 72px` arası daraltılıp açılabilir (`rail_collapsed` SQLite kalıcı); aktif sekme göstergesi (`NavActivePill`) sekmeden sekmeye yumuşak kayma ve renk geçişiyle hareket eder.
- **Atmosferik Sayfa Aurası & Yuvarlak Köşe Kırpması:** Her sekmede sağ-üstten yayılan `RadialGradientBrush` ortam ışığı 420ms renk erimesiyle değişir; Hero ve kartlar `RectangleGeometry` kırpmasıyla pürüzsüz yuvarlak köşeli ve 135° `SpecularBorder` cam çerçevelidir.
- **Canlı TV Ekolayzer, Nabız & Yüzen Cam Oynatıcı:** Oynatılan kanal satırındaki 3 yeşil ekolayzer çubuğu ritmik dans eder, `CANLI` rozetindeki nokta nabız atar, oynatıcı üst/alt barları 14px yuvarlatılmış yüzen cam kapsüller halinde görünür ve tam ekranda 3 sn hareketsizlikte tam `Collapsed` olarak videoyu %100 ekrana yayar.
- **Çerçevesiz Cam Diyaloglar & Görünüm Ayarları ([Sources.cs](file:///d:/Projects/IPTV%20Player/Reyvu/Sources.cs)):** Tüm diyaloglar (Ayrıntılar, Kaynak, Kısayollar, EPG, Uyarı/Onay ve yeni **Görünüm ve Ayarlar** paneli) özel 44px cam başlık çubuğu + Windows 11 Acrylic + açılış Pop-In animasyonuyla açılır. Yeni Ayarlar panelinden cam materyali (`Liquid Glass` / `Mica` / `Koyu opak`), animasyon modu, 8 sn Hero otomatik slayt, kompakt sol menü ve 5 dil canlı değiştirilebilir.

## Doğrulama Sonuçları

| Kontrol | Sonuç |
|---|---|
| `dotnet test Reyvu.Tests -c Debug` | **44/44 PASSED** (1 s, 0 hata) |
| `dotnet test Reyvu.Tests -c Release` | **44/44 PASSED** (1 s, 0 hata) |
| `dotnet build Reyvu -c Debug` | **0 Uyarı, 0 Hata** |
| İzole WPF `Smoke.cs` (`REYVU_TEST`) | **72/72 OK, 0 FAIL, PASS** |
| 50 kanal geçişi | `50/50`, medyan `1023 ms`, bellek `281 MB → 268 MB`, handle `1395 → 1348` |
| 10.000 kanal UI sanallaştırma | `68 ms` yükleme, `11 ms` Türkçe arama |
| Gerçek açılış testi (`REYVU_TEST` olmadan) | **BAŞARILI** (`alive=True`, pencere başlığı `Reyvu`, 0 çökme) |
| Görsel ekran görüntüsü denetimi | `screen0..3.png` + `screen_compact.png` incelendi, yuvarlak köşe clip doğrulandı |

## Yerel Paketler

| Dosya | Boyut | SHA-256 |
|---|---|---|
| `release/Reyvu-v0.7/Reyvu.exe` | Self-contained (`FileVersion 0.7.0.0`, `0` Demo JPG) | — |
| `release/Reyvu-0.7.0-Setup-win-x64.exe` | `71,063,086` bayt | `76b9ab3efd43fcac4144bc6bb22df0d3944eabe801d70d425dba90d9d0ed5ed9` |
| `release/Reyvu-0.7.0-win-x64.zip` | `116,804,938` bayt | `65c238cae164d9bbbd731bc636d255ad4ae59e5fa864d54c153617c5088579e1` |

Doğrulama dosyası: `release/SHA256SUMS-v0.7.0.txt`  
Masaüstü kısayolu: `%USERPROFILE%\OneDrive\Masaüstü\Reyvu.lnk` → `D:\Projects\IPTV Player\release\Reyvu-v0.7\Reyvu.exe`
