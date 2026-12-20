# Reyvu v0.5.0 · Devir notları

## Mevcut durum

`v0.5.0` ile 5 dil desteği (`tr`, `en`, `de`, `es`, `fr`), Inno Setup 6 Windows kurulum sihirbazı (`.exe`), taşınabilir ZIP, SHA-256 doğrulama dosyası, GitHub Releases yayını ve v2.0 mobil mimari planı tamamlandı.

| Sürüm | Teslim |
|---|---|
| v0.1 | WPF ana ekranı, M3U ve Xtream, LibVLC oynatma, favoriler ve SQLite geçmişi |
| [v0.2](Reyvu-Neon-0.2.md) | Gerçek tam ekran, 3 saniyede gizlenen kontroller, kanal listesi, arama ve Cinema katalogları |
| [v0.3](Reyvu-Neon-0.3.md) | XMLTV EPG, ses ve altyazı izleri, otomatik ve elle yeniden bağlanma |
| [v0.4](Reyvu-Neon-0.4.md) | 10.000 kanal UI sanallaştırma + 50 MB EPG filtreleme, `MediaPlayer` yeniden kullanımı (0 handle sızıntısı), yarı-açık TCP donma kurtarma, Nano Banana simge/banner, GPL-3.0 ve telifsiz paketleme |
| [v0.5](Reyvu-Neon-0.5.md) | 5 dil (`tr`/`en`/`de`/`es`/`fr`) canlı dil seçici, SQLite dil kaydı, Inno Setup 6 kurulum `.exe` + taşınabilir ZIP + GitHub Releases, [v2 mobil yol haritası](ROADMAP-V2-MOBIL.md) |

Yerel çalıştırılabilir dosya `release/Reyvu-v0.5/Reyvu.exe`, kurulum dosyası `release/Reyvu-0.5.0-Setup-win-x64.exe`, taşınabilir paket `release/Reyvu-0.5.0-win-x64.zip`. Eski `release/Reyvu*` sürümleri korunmuştur. Git deposu `main` dalıyla `https://github.com/furkaneroglu/reyvu` üzerinde yayındadır.

## Son rapordaki kanıtlar

Neon High, v0.3 için Debug ve Release xUnit testlerinde 24/24, WPF testinde 49/49 kontrol ve Release derlemesinde sıfır hata, sıfır uyarı bildirdi. Bu sayılar o sürümün geçmiş kaydıdır. Yerel test sunucusu ile kısa yayın kesintisi, geri dönüş, kanal değiştirirken iptal ve film sonunda tekrar bağlanmama kontrol edildi. Özel sağlayıcı hesabı kullanılmadı.

## Sonraki Önerilen İşler

1. **Kullanıcı `.m3u` testi:** Gerçek M3U dosyasıyla gizlilik korumalı tanılama ve uzun süreli (30+ dk) oynatma/EPG saha doğrulaması.
2. **v2.0 mobil teknoloji ve lisans kararı:** [ROADMAP-V2-MOBIL.md](ROADMAP-V2-MOBIL.md) üzerinden `.NET MAUI` vs Tam Native vs `Flutter` seçimi ve `Reyvu.Core.csproj` ayrıştırması.
3. **Kullanıcı özellikleri:** Çoklu kaynak yönetimi, en-boy oranı seçici, kanal/grup gizleme ve özel logo/poster yükleme.
4. **Kod mimarisi:** `MainWindow` partial sınıflarından ViewModel ayrıştırmasını genişletme.

## Korunacak davranışlar

- Son izlenen canlı kanala dönüş, ayrı bölüm konumları, listem ve boş geçmiş görünümü.
- Tam ekranda kanal değişiminde pencereye dönmeme, çıkışta eski pencere durumunun geri gelmesi, ses veya zaman sürüklerken ve iz menüsü açıkken kontrollerin kaybolmaması.
- Türkçe aramada noktalı ve noktasız I, kaynak değişiminde eski olayların iptali, favori ve geçmiş kayıtlarının korunması.
- Gerçek rehber verisi yoksa örnek programı gerçekmiş gibi göstermeme.

Geçmiş [Vera incelemesi](Gemini-Neon-High.md) prototip dönemine aittir. Oradaki maddeleri doğrudan güncel hata listesi kabul etme.
