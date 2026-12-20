# Reyvu v0.4.0 · Devir notları

## Mevcut durum

`v0.4.0` ile ölçeklenebilirlik, kararlılık, marka simgesi/banner, GPL-3.0 lisansı ve açık kaynak GitHub deposu (`furkaneroglu/reyvu`) tamamlandı.

| Sürüm | Teslim |
|---|---|
| v0.1 | WPF ana ekranı, M3U ve Xtream, LibVLC oynatma, favoriler ve SQLite geçmişi |
| [v0.2](Reyvu-Neon-0.2.md) | Gerçek tam ekran, 3 saniyede gizlenen kontroller, kanal listesi, arama ve Cinema katalogları |
| [v0.3](Reyvu-Neon-0.3.md) | XMLTV EPG, ses ve altyazı izleri, otomatik ve elle yeniden bağlanma |
| [v0.4](Reyvu-Neon-0.4.md) | 10.000 kanal UI sanallaştırma + 50 MB EPG filtreleme, `MediaPlayer` yeniden kullanımı (0 handle sızıntısı), yarı-açık TCP donma kurtarma, Nano Banana simge/banner, GPL-3.0 ve telifsiz paketleme |

Yerel çalıştırılabilir dosya `release/Reyvu-v0.4/Reyvu.exe`, paket `release/Reyvu-0.4-win-x64.zip`. Eski `release/Reyvu/`, `release/Reyvu-v0.2/` ve `release/Reyvu-v0.3/` klasörleri ve ZIP'leri korunmuştur. Git deposu `main` dalıyla `https://github.com/furkaneroglu/reyvu` üzerinde yayındadır (`/assets/`, `release/`, `*.zip`, `out/`, `bin/`, `obj/` hariç).

## Son rapordaki kanıtlar

Neon High, v0.3 için Debug ve Release xUnit testlerinde 24/24, WPF testinde 49/49 kontrol ve Release derlemesinde sıfır hata, sıfır uyarı bildirdi. Bu sayılar o sürümün geçmiş kaydıdır. Yerel test sunucusu ile kısa yayın kesintisi, geri dönüş, kanal değiştirirken iptal ve film sonunda tekrar bağlanmama kontrol edildi. Özel sağlayıcı hesabı kullanılmadı.

## v0.5 İçin Önerilen Sonraki İşler

1. **Çoklu dil (TR/EN i18n):** Sabit Türkçe arayüz metinlerini `.resx` kaynaklarına taşıma.
2. **Gerçek sağlayıcı saha testi:** İzin verilen canlı M3U ve Xtream sunucularıyla uzun süreli (30+ dk) oynatma ve EPG eşleştirme doğrulaması.
3. **Kullanıcı özellikleri:** Çoklu kaynak yönetimi, en-boy oranı seçici, kanal/grup gizleme ve özel logo/poster yükleme.
4. **Kod mimarisi:** İsteğe bağlı olarak `MainWindow` partial sınıflarından ViewModel ayrıştırmasını genişletme.

## Korunacak davranışlar

- Son izlenen canlı kanala dönüş, ayrı bölüm konumları, listem ve boş geçmiş görünümü.
- Tam ekranda kanal değişiminde pencereye dönmeme, çıkışta eski pencere durumunun geri gelmesi, ses veya zaman sürüklerken ve iz menüsü açıkken kontrollerin kaybolmaması.
- Türkçe aramada noktalı ve noktasız I, kaynak değişiminde eski olayların iptali, favori ve geçmiş kayıtlarının korunması.
- Gerçek rehber verisi yoksa örnek programı gerçekmiş gibi göstermeme.

Geçmiş [Vera incelemesi](Gemini-Neon-High.md) prototip dönemine aittir. Oradaki maddeleri doğrudan güncel hata listesi kabul etme.
