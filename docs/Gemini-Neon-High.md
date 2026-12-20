# Gemini Neon High · Vera ikinci görüşü

Antigravity · gemini-4-neon-high · Bu metin modelin inceleme yanıtıdır. Öneriler henüz proje kararları değildir.

**İnceleme Kapsamı:** [view0.jpg](../assets/view0.jpg), [view1.jpg](../assets/view1.jpg), [view2.jpg](../assets/view2.jpg), [view3.jpg](../assets/view3.jpg) ve [view4.jpg](../assets/view4.jpg) görsel olarak tek tek açıldı; [README.md](../README.md), [app.js](../app.js), [homes.js](../homes.js), [live.js](../live.js), [native.js](../native.js), [cinema.js](../cinema.js), [check.cjs](../tests/check.cjs) ve [2026-12-20-iptv.md](../docs/superpowers/plans/2026-12-20-iptv.md) salt okunur incelendi, test çalıştırılmadı.

---

### 1. Gözlemler

#### Görsel Değerlendirme
- **01 Hub** ([view0.jpg](../assets/view0.jpg)): *Güçlü:* Dengeli üç içerik akışı, yüksek kontrastlı yeşil "İzle" vurgusu, `Ctrl K` ipucu ve okunaklı "İzlemeye devam et" ilerleme çubukları. *Zayıf:* Canlı TV şeridinde yalnızca logo görünür (kanal/program adı yok); büyük öne çıkan alanı Film/Dizi raflarını ekran altına iter; "Kişisel profil" pasiftir.
- **02 Live** ([view1.jpg](../assets/view1.jpg)): *Güçlü:* Numaralı, logolu, program adlı ve kategori filtreli sol liste, büyük 16:9 sahne ve saatli "Yayın akışı" masaüstü IPTV kullanımına doğrudan oturur. *Zayıf:* Üç ayrı oynat düğmesi tekrar yaratır; dolu kırmızı çubuk canlı yayın için yanıltıcıdır; "Listem" ve "Devam et" erişimi yoktur.
- **03 Cinema** ([view2.jpg](../assets/view2.jpg)): *Güçlü:* Güçlü sinematik hiyerarşi, sıcak altın vurgu ve `/` kısayol ipucu. *Zayıf:* Üst kahraman alanı ekranın çoğunu kaplayıp ilk afiş sırasını ve başlıkları keser; Canlı TV, Listem ve devam etme geri plandadır.
- **04 Native** ([view3.jpg](../assets/view3.jpg)): *Güçlü:* Sıralanabilir tablo, sol gezinti, sağ önizleme, kaynak ve durum çubuğuyla yerel Windows (WinUI/WPF) kalıplarına en yakın yapıdır. *Zayıf:* Açık tema uzun izlemede göz yorabilir; önizleme sahnesi küçük, EPG/Listem/Devam et eksiktir ve önizleme başlığındaki panel ikonu işlevsizdir.
- **05 Flow** ([view4.jpg](../assets/view4.jpg)): *Güçlü:* Kaldığın yerden tek tıkla dönme odağı sade, kalan süre ve son izlenenler şeridi nettir. *Zayıf:* Masaüstü için bilgi yoğunluğu düşüktür, üst gezinti arka plan görseliyle kontrast riski taşır ve son izlenen canlı kanallar hiç görünmez.

#### Kritik UX ve Kod Bulguları
- [app.js](../app.js) (`play`, `recent`): Canlı kanallar `progress` nesnesine yazılmadığı için [homes.js](../homes.js) (`flow`) kapsamda belirtilen "son izlenen kanala dönme" akışını karşılamaz; `progress` boşsa çalışma hatası riski vardır.
- [app.js](../app.js) (`library`, `keydown`): Bölüm geçişleri kullanıcıyı seçili tasarımın kabuğundan çıkarıp tek tip ızgaraya düşürür; tam ekran (`F`), sessiz (`M`) ve dikey ses/kanal kısayolları eksiktir.
- [live.js](../live.js) (`liveProgram`, `liveToggleVolume`, `liveFilter`): Satır içi ses/tam ekran kontrolleri ana oynatıcıyla senkron değildir; kanal listesinde ok tuşu gezintisi ve Türkçe `ı/i` normalizasyonu yoktur; EPG saatleri/programları kategoriye sabitlenmiştir.
- [native.js](../native.js) (`nativeNavigate`, `native`, `nativeFiltered`): Ok tuşları odağı taşısa da sağ önizlemeyi güncellemez; satırdan doğrudan oynatma, `Listem`/`Devam et` girişi ve Türkçe `ı/i` normalizasyonu eksiktir.
- [cinema.js](../cinema.js) (`cinemaHero`) başlık bölmesini `isDune` ile tek filme sabitler; [homes.js](../homes.js) (`hub`) karusel geçişinde tüm DOM'u yenileyip odağı kaybeder; [check.cjs](../tests/check.cjs) tasarım-özel kontrolleri (filtre, sıralama, ok gezintisi, boş `localStorage`) test etmez.

#### Planın Açıkları
- [2026-12-20-iptv.md](../docs/superpowers/plans/2026-12-20-iptv.md) yalnızca Aşama-1 özetidir; yerel Windows uygulaması için hedef Windows sürümü, ölçülebilir hız/kararlılık eşikleri, açık kaynak lisansı ve telifli demo görsellerin ([README.md](../README.md)) temizliği tanımsızdır.
- Gerçek IPTV ölçeği (10.000+ kanal/VOD, bozuk M3U/Xtream toleransı, XMLTV EPG, sanallaştırılmış liste, kimlik bilgisi saklama) ve oynatma dayanıklılığı (otomatik yeniden bağlanma, donanım çözme düşüşü, ses/altyazı seçimi) planda yoktur.
- C# .NET 10 WPF vs WinUI 3 ve LibVLC vs libmpv için seçim ölçütleri ile çoklu ajan (Astra/Neon/Sol/Helium) uygulama/doğrulama protokolü tanımlanmamıştır.

---

### 2. Öneriler

#### Tercih Sıralaması
**1. Live > 2. Hub > 3. Native > 4. Cinema > 5. Flow.**

*Gerekçe:* Masaüstü IPTV'nin temel döngüsü canlı akış izlerken kanal taramak olduğundan **Live** en güçlü çekirdektir. **Hub**, canlı + VOD + devam etme dengesiyle en iyi ikinci temeldir. **Native**, klavye/tablo/durum çubuğu ergonomisi için kaynak alınmalı ve karanlık tema ile desteklenmelidir. **Cinema** afiş/detay görünümünde, **Flow** ise ayrı kabuk yerine ana ekrandaki "Devam et" bloğunda kullanılmalıdır. Nihai yerel uygulama için **Live çekirdeği + Hub "Devam et"/VOD rafları + Native klavye/durum çubuğu** bileşimini öneririm.

#### Yerel Uygulama İçin En Değerli Doğrulama Deneyi
Çerçeve ve motor kararını varsayımla değil gerçek veriyle vermek için, tam arayüze geçmeden **2×2 dar bir yerel teknik deney** (WPF vs WinUI 3 × LibVLC vs libmpv) çalıştırın:
1. 10.000+ kanallı bir M3U listesinde sanallaştırılmış tablo/liste kaydırma ve anlık Türkçe filtreleme tepkisini ölçün.
2. Video yüzeyi üzerinde yarı saydam yerel kontrol/kanal katmanı (WPF `HwndHost` airspace kısıtı vs WinUI 3 `SwapChainPanel` kompozisyonu) ve pencere↔tam ekran geçişini sınayın.
3. Gerçek HLS/MPEG-TS akışlarda 50 ardışık kanal geçişinde ilk kareye ulaşma süresini ve 30 dakikalık oynatmada RAM/GPU/handle kararlılığını kaydedin.

