# Reyvu · Antigravity için proje belleği

Çalışma kökü `D:\Projects\IPTV Player`. Güncel ürün **Reyvu v1.0.0-rc.5** (yerel paket, kurulum `.exe`, ZIP ve GitHub ön sürümü hazır; son kararlı yayın `v0.5.0`), Windows x64 için ücretsiz ve açık kaynak (GPL-3.0) 5 dilli (TR/EN/DE/ES/FR) native IPTV oynatıcısı. GitHub deposu: `https://github.com/furkaneroglu/reyvu`. Yeni oturumda önce bu dosyayı oku. Sonraki okumaları göreve göre seç.

## Kesinleşen kararlar

- Ürün adı **Reyvu**. Global hedef kitle var. **v0.5.0** ile 5 dil (`tr`, `en`, `de`, `es`, `fr`) canlı dil seçici ve Windows dili algılamasıyla aktif; yeni arayüz metinlerini mutlaka `Reyvu/Core/Localization.cs` içine ekle. Ekip iletişimi Türkçe.
- **C# 14, .NET 10, WPF/XAML, `libmpv` (`gpu-next` + `d3d11`, otomatik `LibVLC 3.0.24` geri dönüşü), LibVLCSharp, SQLite, CommunityToolkit.Mvvm ve xUnit.** Arayüz yerel Windows olarak kalacak. Electron, WebView, Tauri veya tarayıcı tabanlı ürün istenmiyor.
- Görsel referans [birleşik prototip](Vera.html). Hub ana ekranı, Live canlı TV, Cinema film ve diziler için seçildi. Sabit sol menü, koyu yüzeyler, lime vurgu, sinema alanında altın tonları ve klavye erişimi korunacak. Eski beş tasarım arasında yeniden seçim yapma.
- Kullanıcı önce kararlılık, hızlı kanal geçişi ve sade tasarım istiyor. Tam ekran izlerken üç saniyelik hareketsizlikten sonra başlık ve kontroller kaybolmalı, görüntü oranı korunmalı.
- Ürün kişisel M3U/M3U8 veya Xtream kaynaklarını kullanır. Örnek katalogdaki afişler ve program adları oynatılabilir abonelik içerikleri sayılmaz.

## Hızlı yönlendirme

| İhtiyaç | İlk bakılacak yer |
|---|---|
| Çözüm ve çalışan kod | [Reyvu.slnx](Reyvu.slnx), [Reyvu](Reyvu/Reyvu.csproj) |
| Mimari, derleme, test, paketleme | [Geliştirme rehberi](docs/GELISTIRME.md) |
| Mevcut özellikler ve kullanım | [Kullanım](Reyvu/KULLANIM.md) |
| Son teslimin test kanıtları | [RC5 raporu](docs/Reyvu-1.0-RC5.md), [RC4 raporu](docs/Reyvu-1.0-RC4.md), [RC3 raporu](docs/Reyvu-1.0-RC3.md), [RC2 raporu](docs/Reyvu-1.0-RC2.md), [RC1 raporu](docs/Reyvu-1.0-RC1.md), [Neon v0.8 raporu](docs/Reyvu-Neon-0.8.md) |
| Üçüncü taraf lisans ve derleme bildirimi | [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) |
| Motor karşılaştırması (LibVLC vs libmpv) | [Motor karşılaştırması](docs/Reyvu-Motor-Karsilastirma.md) |
| v2 mobil yol haritası | [Mobil mimari planı](docs/ROADMAP-V2-MOBIL.md) |
| Kurulum betiği | [Reyvu.iss](installer/Reyvu.iss) |
| Açık konular ve önerilen sıra | [Devir notları](docs/DEVIR.md) |

## Çalışma biçimi

Antigravity Desktop ana geliştirme ve test ortamı. Kullanıcı Gemini Neon High ile devam ediyor. Kullanıcı özellikle istemedikçe işleri Codex’e aktarma. Kısa Türkçe yanıtlar ver, uzun terminal çıktıları yerine ilgili hata satırlarını ve sayıları bildir. Bağımsız ve yararlı bir görev yoksa ek ajan açma. Önceden tamamlanan tasarım araştırmasını tekrarlama.

Kod değiştirirken önce hedef davranışı ve ilgili testleri belirle. Mevcut kullanıcı değişikliklerini koru. Test için örnek veri, geçici dizin ve localhost kullan. Özel yayın adreslerini, Xtream parolalarını, EPG bağlantılarındaki anahtarları ve kullanıcı geçmişini çıktılara taşıma. Kullanıcının çalışan uygulamasını kapatma veya kayıtlı kaynağını değiştirme.

`release/`, `out/`, `bin/` ve `obj/` üretilmiş çıktılardır. Kaynak değişikliğini `Reyvu/` ve `Reyvu.Tests/` altında yap. Kökteki HTML, CSS, JS ve `tests/*.cjs` prototip geçmişidir. Telifli `assets/` klasörü Git dışında tutulur ve `IncludeDemoAssets=true` verilmedikçe paketlenmez. Marka simgesi ve banner `Reyvu/Assets/` ve `docs/assets/` altındadır. Prototipleri ve eski sürümleri koru.

Yeni sürüm tesliminde sürüm numarasını, çalıştırılan testleri, bilinen eksikleri ve yeni dosya yollarını güncelle. Geçmiş test sonuçlarını yeni çalıştırılmış gibi aktarma. Herkese açık yayın, lisans seçimi ve sürüm hedefleri için kullanıcı kararlarını esas al.
