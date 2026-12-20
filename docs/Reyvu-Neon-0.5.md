# Reyvu v0.5.0 — Çoklu Dil, Windows Setup Kurulumu ve v2 Mobil Yol Haritası

**Kapsam:** `v0.4.0` → `v0.5.0`. Native Windows WPF + LibVLCSharp uygulamasına 5 dilli arayüz (`tr`, `en`, `de`, `es`, `fr`), Inno Setup 6 Windows kurulum sihirbazı (`.exe`), taşınabilir ZIP, SHA-256 doğrulama dosyası, GitHub Releases yayını ve v2.0 mobil mimari planı eklendi.

## 1. Uygulanan Değişiklikler

1. **5 Dilli Yerelleştirme Motoru (`Reyvu/Core/Localization.cs`, `Library.cs`, `Catalog.cs`, `ReconnectState.cs`, `TrackFormatting.cs`, `Epg.cs`):**
   - Desteklenen diller: **Türkçe (`tr`), English (`en`), Deutsch (`de`), Español (`es`), Français (`fr`)**.
   - `Strings.ResolveSystemLanguage()` ilk açılışta Windows arayüz dilini otomatik algılar; desteklenmeyen dillerde `en` seçilir.
   - Seçilen dil SQLite `settings` tablosunda (`language`) kalıcı olarak saklanır.
   - `Catalog.AllGroupToken` (`__ALL__`) sayesinde dil değişimi aktif grup/tür filtrelerini bozmaz; sıralama `Strings.CurrentCulture.CompareInfo` ile yapılır.
   - `TrackFormatting` ses/altyazı dil adları ve `Kapalı`/`Off`/`Aus`/`Desactivado`/`Désactivé` etiketleri, `LiveReconnectController` durum mesajları ve `Xmltv` hata mesajları aktif dile uyar.
2. **Canlı Dil Seçici (`Reyvu/MainWindow.xaml`, `MainWindow.xaml.cs`, `Sources.cs`, `Playback.cs`):**
   - Sol menü altında küre simgeli kompakt `LanguagePicker` (`ComboBox`).
   - Uygulama yeniden başlatılmadan tüm menüler, arama/filtreler, oynatıcı kontrolleri, iz menüleri, EPG metinleri ve diyaloglar anında güncellenir.
3. **Windows Kurulum Sihirbazı (`installer/Reyvu.iss`):**
   - Inno Setup 6.7.3 ile 5 dilli (`Turkish`, `English`, `German`, `Spanish`, `French`) kurulum sihirbazı.
   - Yönetici izni gerektirmeyen kullanıcı bazlı kurulum (`%LOCALAPPDATA%\Programs\Reyvu`, diyalog ile tüm kullanıcılar seçilebilir).
   - `reyvu.ico` simgesi, GPL-3.0 `LICENSE` metni, isteğe bağlı masaüstü kısayolu, isteğe bağlı `.m3u`/`.m3u8` dosya ilişkilendirmesi ve `lzma2/ultra64` sıkıştırma.
4. **v2.0 Mobil Mimari Planı (`docs/ROADMAP-V2-MOBIL.md`):**
   - `.NET MAUI` vs Tam Native (`Kotlin/Compose + Media3`, `Swift/SwiftUI + MobileVLCKit`) vs `Flutter` karşılaştırması.
   - GPL-3.0 ile Apple App Store şartları arasındaki lisans uyumsuzluğu uyarısı ve çözüm seçenekleri.
   - `Reyvu.Core.csproj` ayrıştırması ve `.reyvu` şifreli kaynak aktarım hazırlığı.

## 2. Doğrulama Sonuçları

- **xUnit (`Reyvu.Tests`, Debug & Release):** **`35/35` geçti** (`1 sn`, `0` hata) — yeni `LocalizationTests` dahil (5 dilde tüm anahtarların doluluğu, sistem dili algılama, `TrackFormatting`/`ReconnectState`/`Catalog` çoklu dil testleri, SQLite `settings` kalıcılığı).
- **Derleme (Debug & Release):** **`0` uyarı, `0` hata**.
- **İzole WPF Smoke & Stres (`REYVU_TEST`, CPU varsayılan):** **`63/63` `OK`, `0` `FAIL`, `PASS`:**
  - 50 ardışık kanal değişimi: **`50/50`**, median **`1016 ms`**, max **`1027 ms`**, bellek `272 MB → 257 MB`, handle `1355 → 991`.
  - 10.000 kanallı sanallaştırılmış UI: yükleme **`64 ms`**, Türkçe arama **`12 ms`**.
  - Canlı dil geçişleri: `en`, `de`, `es`, `fr` → `tr` tam doğrulandı.
  - Yarı-açık TCP donma → `Exhausted` → elle kurtarma, XMLTV `.gz`, çoklu ses/altyazı ve gerçek tam ekran doğrulandı.
  - *(Not: İlk Smoke çalıştırmasında gerçek fare imleci hareketiyle örtüşen tek bir `chrome hides again 3s after drag ends` zamanlaması tetiklendi; hemen ardından yapılan tekrarda **`63/63` `PASS`** alındı.)*

## 3. Yayın Dosyaları (`v0.5.0`)

| Dosya | Boyut | SHA-256 |
|---|---:|---|
| `Reyvu-0.5.0-Setup-win-x64.exe` | `71.013.304` bayt (~67,7 MB) | `e952d590e6a5021043debdd3166901d339ff1cb0023f8c7afbc2a9a467ae405b` |
| `Reyvu-0.5.0-win-x64.zip` | `116.762.726` bayt (~111,4 MB) | `fdbcfa5b7f23648810cd0e028b0baaa9cdcddb759a8896b3756b87c2fdc74c6f` |

- `release/Reyvu-v0.5/Reyvu.exe`: `FileVersion 0.5.0.0`, `Demo/*.jpg` sayısı: **`0`**.
- `Reyvu-0.5.0-Setup-win-x64.exe`: gömülü Reyvu simgesi doğrulandı (`32x32`).
- GitHub Release: `https://github.com/furkaneroglu/reyvu/releases/tag/v0.5.0`
