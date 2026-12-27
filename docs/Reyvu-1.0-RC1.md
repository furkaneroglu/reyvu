# Reyvu 1.0 RC1 · Windows x64

Bu sürüm, gerçek IPTV sağlayıcısıyla kabul testi için hazırlanmış yerel sürüm adayıdır. Kurulum paketi ve ZIP aynı uygulamayı içerir. ZIP'i ayrı bir dizine çıkarıp Reyvu.exe dosyasını çalıştırabilirsiniz. İki sürüm de normal kullanımda %LOCALAPPDATA%\Reyvu profilini kullanır. Eski sürüme dönme olasılığı için Reyvu kapalıyken profilin yerel yedeğini alın. Profili veya kişisel yayın listesini hata raporuna eklemeyin.

## Değişiklikler

- 44 birim yüksekliğindeki çubuğun solunda oynatma, kanal geçişi veya ±10 saniye ve ses var. Sağda altyazı, oynatıcı ayarları ve tam ekran bulunuyor. Ses izi, görüntü oranı, hız, uyku ve son kanal uygun içerikte ayarlardan açılıyor.
- 1150 birim ve altındaki pencerelerde gezinme alanı otomatik daralır. Geniş penceredeki tercih saklanır. Tam ekranda üç saniye işlem yapılmazsa başlık ve alt çubuk gizlenir. Menüler açıkken ve sürüklerken görünür kalır.
- Son izlenen kanallarda arama uygulanır. Tamamlanan film devam listesine geri düşmez. Yeniden açılınca baştan başlar.
- Dizi geçmişi temizlenirken favoriler korunur. Yeni bölüm kayıtlarında dizi kimliği saklanır. Önceki sürümlerde kaydedilmiş bölümler ancak uygulamanın o anda ilgili diziyle eşleştirebildiği ölçüde temizlenebilir.
- İlk açılıştaki iki kaynak düğmesi ilgili formu açar. Kayıtlı Xtream parolası yalnızca aynı sunucu adresi ve kullanıcıyla yeniden kullanılır. Kaynak hatırlanıyorsa elle seçilen EPG de saklanır. Hatırlama kapatılarak başarıyla yüklenen kaynak eski kaydı kaldırır.
- Klavye odağıyla kart eylemleri görünür. Kart gölgeleri ve eğilme efekti azaltıldı. Odak tanıtım alanındayken slayt değişmez.

## Yerel doğrulama

Release birim testlerinde 55 test, son Debug WPF koşusunda 107 kontrol geçti. Gerçek sağlayıcı bilgisi kullanılmadı. İki yerel Xtream sunucusu, XMLTV.gz, çoklu ses ve altyazı, yeniden bağlanma ve donan bağlantıdan elle kurtarma sınandı.

| Ölçüm | Son koşu |
| --- | --- |
| Kanal değiştirme | 50/50 başarılı, medyan 1017 ms, en uzun 1060 ms |
| 50.000 kanalı gösterme | 158 ms |
| Türkçe metinle filtreleme | 17 ms |
| Canlı TV genişlikleri | 880, 900, 1100, 1360 DIP |
| Film zaman çizelgesi | 880 DIP pencerede 125 DIP |

Ölçek görüntüleri %100, %125 ve %150 çözünürlükte üretildi. Bunlar Windows'un gerçek monitör ölçeğini değiştirmiyor. WPF görüntülerinde yerel VLC video yüzeyi siyah görünebilir. Oynatma durumu, video izi ve VLC tarafından gösterilen kare sayısı ayrıca denetlendi.

## Gerçek kaynakla kabul

1. Uygulamayı açıp kendi kaynağınızı yerel olarak ekleyin. Kayıt tercihinin yeniden açılışta korunduğunu kontrol edin.
2. Canlı TV'de kanal grubunu değiştirin. Son izlenenlerde bir kanal ve EPG programı arayın. Gerçek rehberde saatleri karşılaştırın.
3. Tam ekranı açın. Fareyi bırakıp üç saniye bekleyin. Hareket ettirince iki çubuk da dönmeli. Ayarlar açıkken gizlenmemeli. Esc ile önceki pencereye dönün.
4. Bir filmde ses ve altyazıyı değiştirin. Kapatıp sürdürün, sona ulaşınca baştan oynatın. Bir diziyi geçmişten kaldırıp diğer dizinin konumunu ve favorileri kontrol edin.
5. Gerçek Windows ölçeğinde ve varsa ikinci monitörde düğmelerin sığdığını kontrol edin. Bağlantı kesilip geldiğinde tekrar oynatmayı deneyin.
6. Sorun bildirirken sürüm, ekran ölçeği, içerik türü, adımlar, beklenen ve gözlenen sonucu yazın. URL, kullanıcı adı, parola ve kişisel ekran bilgilerini çıkarın.

## Uzun oynatma testini tekrarlama

Debug derlemesinde boş bir geçici dizini REYVU_TEST olarak ayarlayın. REYVU_SOAK değerini 1 yapın. Aşağıdaki komutla o dizinde yerel video oluşturup Debug Reyvu.exe dosyasını çalıştırın. Bu değişkenleri yalnızca test kabuğunda kullanın. Normal WPF testi için REYVU_SOAK tanımlı olmamalı.

```powershell
ffmpeg -f lavfi -i testsrc2=size=320x180:rate=5 -t 1860 -c:v libx264 -preset ultrafast -crf 35 soak.mp4
```

soak.csv dosyası her 30 saniyede medya konumunu, çalışma kümesini, özel belleği ve açık tanıtıcı sayısını kaydeder. Konum ilerlemezse veya saat farkı beş saniyeyi aşarsa test başarısız olur. PASS için en az 30 dakika medya ilerlemesi gerekir.

### Yenilenen Doğrulama (27 Aralık 2026)

- `dotnet build Reyvu -c Release`: `0 Uyarı, 0 Hata`
- `dotnet test Reyvu.Tests -c Debug` ve `-c Release`: **55/55 geçti** (0 başarısız, 0 atlanan)
- İzole WPF `Smoke.cs`: **107 OK, 0 FAIL, PASS** (50/50 kanal geçişi, medyan `1024 ms`, maks `1062 ms`, bellek `294→281 MB`, handle `1445→1379`; 50.000 kanal `165 ms`; Türkçe arama `21 ms`)
- 30 dakikalık yerel oynatma testi (`REYVU_SOAK=1`): **PASS** (`1830 s`, `media_ms=1829651`, `WorkingSet 212,1→221,3 MB`, `PrivateBytes 190,0→197,3 MB`, `Handles 981–1047`). Önceki 360. saniye `-1` hatası yeniden üretilmedi.
- Motor karşılaştırması ([Reyvu-Motor-Karsilastirma.md](Reyvu-Motor-Karsilastirma.md)): **Seçenek A onaylandı** — varsayılan motor **LibVLC 3.0.24** olarak korunuyor, `libmpv` entegrasyonu ertelendi.
- SHA-256 özet dosyası: `release/SHA256SUMS-v1.0.0-rc.1.txt`.
- Kalan kullanıcı doğrulaması: gerçek IPTV kaynağıyla kabul testi ve fiziksel Windows DPI / ikinci monitör gözlemi.
