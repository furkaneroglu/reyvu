# Reyvu v2.0 — Mobil Uygulama Mimari Yol Haritası (Android & iOS)

Bu belge, Reyvu'nun masaüstü (Windows x64 / WPF) çekirdeğini bozmadan **Android ve iOS** telefon/tablet (ve sonraki aşamada Android TV / tvOS) sürümlerine hazırlanmak için karşılaştırmalı teknik karar rehberidir.

---

## 1. Hedef Platformlar ve Kapsam

- **Faz 1 (v2.0 Çekirdek Mobil):** Android 10+ (telefon/tablet) ve iOS 16+ (iPhone/iPad).
- **Faz 2 (v2.1 TV / Büyük Ekran):** Android TV / Google TV (uzaktan kumanda / D-Pad odak yönetimi) ve isteğe bağlı tvOS.
- **Ortak Özellikler:** M3U/M3U8 & Xtream, XMLTV EPG (filtreli + önbellekli), çoklu ses/altyazı izi, canlı yayın otomatik yeniden bağlanma, favoriler/izleme geçmişi, 5+ dil desteği, dokunmatik oynatıcı jestleri (parlaklık/ses/sarma), Picture-in-Picture (PiP) ve Chromecast/AirPlay.

---

## 2. Teknoloji Karşılaştırma Matrisi

| Kriter | **.NET MAUI** (`C# / .NET 10` + `LibVLCSharp`) | **Tam Native** (`Kotlin/Compose` + `Swift/SwiftUI`) | **Flutter** (`Dart` + `media_kit / libmpv`) |
|---|---|---|---|
| **Kod Paylaşımı** | **Çok yüksek** (`Reyvu.Core` doğrudan ortak: M3U, Xtream, EPG, SQLite, i18n, reconnect) | Düşük (her platformda ayrı mantık ve test) | Orta (tek UI, fakat mevcut C# `Core` yeniden yazılır) |
| **Oynatıcı Motoru** | `LibVLCSharp` (Android/iOS) — Windows ile aynı motor ve davranış | Android: **Media3 ExoPlayer** / iOS: **KSPlayer / MobileVLCKit** | `libmpv` (`media_kit`) — güçlü ama paket boyutu yüksek |
| **UI Akıcılığı ve Yerel His** | İyi (liste sanallaştırma dikkat ister) | **Mükemmel** (en düşük pil tüketimi, tam yerel jest/PiP) | **Çok iyi** (tutarlı koyu tasarım, hızlı animasyon) |
| **Geliştirme Hızı (Tek/Küçük Ekip)** | **Hızlı** (mevcut C# bilgisi ve testler korunur) | Yavaş (iki ayrı dil, iki ayrı build/release hattı) | Hızlı (UI tarafında; C# çekirdek taşıma maliyeti var) |
| **Bakım Maliyeti** | Düşük–Orta (tek dil, MAUI yükseltme takibi gerekir) | Yüksek (özellikle hata düzeltmelerini 2 kez yapmak) | Orta |
| **Android TV / Kumanda** | Orta (özel D-Pad odak düzenlemesi gerekir) | **En güçlü** (Leanback / Compose TV / tvOS native) | Orta |
| **iOS Derleme Gereksinimi** | macOS + Xcode gerekir | macOS + Xcode gerekir | macOS + Xcode gerekir |

### Önerilen Değerlendirme Notu
- **Mevcut `Reyvu.Core` birikimini ve hızı maksimize etmek istiyorsak:** `.NET MAUI` (önce `Reyvu.Core` ayrıştırmasıyla).
- **En üst düzey mobil deneyim, pil ömrü, PiP ve Android TV kalitesi öncelikliyse:** Tam Native (Android Kotlin/Compose + Media3, iOS SwiftUI + MobileVLCKit/KSPlayer).
- **Görsel tasarım tutarlılığı ve masaüstüyle birebir animasyon kontrolü öncelikliyse:** Flutter (C# çekirdeğin Dart'a taşınma maliyeti kabul edilerek).

---

## 3. Kritik Lisans & Mağaza Uyarısı (GPL-3.0 vs Apple App Store)

> **Önemli:** Reyvu masaüstü **GPL-3.0** lisanslıdır. Ancak **Apple App Store** hizmet şartları (DRM ve yeniden dağıtım kısıtları) GPL-3.0 ile uyumsuz kabul edilir; GPL-3.0 lisanslı bir uygulama üçüncü parti katkıları varsa doğrudan App Store'da yayınlanamaz (VLC bile bu nedenle iOS'ta LGPL/MPLv2 istisnası veya çift lisanslama kullanır).

**v2.0 öncesi karar verilmesi gereken seçenekler:**
1. **Çift lisans / Core ayrımı:** `Reyvu.Core` bağımsız kütüphanesini **MIT / Apache-2.0** (veya **LGPL-2.1+**) tutmak; oynatıcı katmanında yalnızca LGPL/MIT bileşenler (Media3, MobileVLCKit LGPL, LibVLCSharp LGPL) kullanmak.
2. **Proje sahibi hakları:** Tüm katkılar size aitken lisans güncellemesi / Contributor License Agreement (CLA) kararını v2.0 öncesinde netleştirmek.
3. **Android (Google Play / APK):** GPL-3.0 dağıtımına teknik engel yoktur; yine de tek lisans tutarlılığı tercih edilir.

---

## 4. v1.x → v2.0 Ortak Çekirdek Hazırlığı

Hangi mobil teknoloji seçilirse seçilsin, **v1.x sürecinde** yapılacak en verimli 3 hazırlık:

1. **`Reyvu.Core` projesini bağımsızlaştır (`Reyvu.Core.csproj`, `net10.0`):**
   - `Playlist.cs`, `Epg.cs`, `Catalog.cs`, `Library.cs`, `Media.cs`, `ReconnectState.cs`, `TrackFormatting.cs`, `FullscreenState.cs`, `Localization.cs`.
   - WPF ve Windows API bağımlılığı olmadan ayrı NuGet/proje referansı hâline gelir (zaten `Reyvu.Tests` saf `.NET 10` ile derliyor!).
2. **PC ↔ Mobil Kaynak/Liste Taşıma Formatı (`.reyvu`):**
   - Parola korumalı (AES-GCM + Argon2/PBKDF2) tek dosyalı veya yerel ağ QR kodlu kaynak, favori ve dil aktarımı (sunucu/bulut gerekmeden gizlilik dostu).
3. **i18n Anahtar Sözleşmesi:**
   - v0.5.0'da eklenen `Strings` anahtarları (`nav.*`, `live.*`, `player.*`, `source.*` vb.) doğrudan mobil sürümlere JSON/RESX olarak aktarılabilir.

---

## 5. Fazlı Yol Haritası

- **Faz 0 — Karar & Mimari İskelet:** Teknoloji seçimi (`.NET MAUI` vs Native vs `Flutter`) + lisans kararı + `Reyvu.Core.csproj` ayrımı.
- **Faz 1 — Android MVP:** M3U/Xtream kaynak ekleme, kanal listesi/arama, oynatma (tam ekran + otomatik yeniden bağlanma + ses/altyazı izi), SQLite favoriler/geçmiş, 5 dil.
- **Faz 2 — Android EPG, PiP & Jestler:** Filtreli XMLTV EPG, parlaklık/ses/sarma jestleri, Picture-in-Picture ve arka planda ses.
- **Faz 3 — iOS Sürümü:** iPhone/iPad arayüz uyarlaması, AirPlay/PiP ve TestFlight dağıtımı.
- **Faz 4 — TV Sürümleri:** Android TV / Google TV D-Pad arayüzü ve `.reyvu` yerel QR aktarım.

---

## 6. Birlikte Netleştirilecek Kararlar

- [ ] Mobil teknoloji seçimi: `.NET MAUI` / `Tam Native` / `Flutter`
- [ ] v2 lisans stratejisi (App Store uyumluluğu için `Core` MIT/LGPL ayrımı)
- [ ] İlk hedef platform önceliği (Android APK / Google Play mi, eş zamanlı iOS mu?)
- [ ] İlk sürümde TV (Android TV) kapsam içi mi yoksa Faz 4'te mi?
