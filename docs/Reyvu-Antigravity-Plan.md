# Reyvu’da otomatik kare hızı ve görüntü iyileştirme

[Plan sayfası](https://chatgpt.com/space/page_78d54626e1048191a562f6dd2eaa31e3) · Antigravity Desktop için yerel devir kopyası

## Yeni sohbet için başlangıç prompt’u

> Reyvu projesinde docs/Reyvu-Antigravity-Plan.md dosyasını oku. İlk oturumda yalnızca 1 ve 2. aşamaları uygula. Mevcut değişiklikleri koru, gerçek IPTV hesabıma dokunma. LibVLC ile libmpv geliştirme sürümünü aynı yerel içeriklerle karşılaştır. Gerçek hareket tahminini kare karıştırmadan ayır. Sonuçları docs/Reyvu-Motor-Karsilastirma.md dosyasına kaydet. Sadece kısa bir özet, ölçülemeyenler ve motor önerinle dön. Motoru değiştirmeden önce kararımı bekle.

Reyvu, 15–30 FPS videolarda hareketi daha akıcı göstermek için ekranın yenileme hızına göre ara kare üretecek. İlk aşamada mevcut LibVLC ile libmpv geliştirme sürümünü karşılaştırarak hangi donanımlarda bu hedefe ulaşılabildiğini belirleyeceğiz.

## Kapsam

- **Otomatik FPS hedefi.** Ara kare üretimi açıksa Reyvu videonun bulunduğu monitörün etkin yenileme hızını hedefler. Pencere başka ekrana taşındığında hedef değişir. Gerçek hız, donanım kapasitesi ve sahneye göre düşebilir.

- **Akıllı denge.** Sahne kesildiğinde veya bozulma riski yüksek olduğunda Reyvu ara kare üretimini geçici olarak durdurur. Kaynak kareleriyle oynatma sürer. Risk geçince ara kare üretimi yeniden başlar. Örneğin maçtan tribüne geçerken iki sahneyi karıştıran bir kare gösterilmemeli.

- **Çözünürlük yükseltme.** Kullanıcı düşük çözünürlüklü içeriği büyütürken diğer iyileştirmeleri kapalı tutabilir.

- **Görüntü temizleme.** Kullanıcı çözünürlüğü değiştirmeden sıkıştırma izlerini azaltabilir.

- **HDR.** Kullanıcı SDR içeriğin HDR’a dönüştürülmesini diğer üç özellikten bağımsız açıp kapatabilir.

- **Donanım desteği.** NVIDIA, AMD ve Intel hedefleniyor. Ortak açık kaynaklı yöntemler ve uyumlu kartlarda üreticiye özel hızlandırmalar kullanılabilir. Her modelde hangi özelliklerin çalışacağı henüz ölçülmedi.

- **Kullanılamayan özellikler.** İlk kurulumda ve ayarlarda ilgili anahtar görünür ancak pasif kalır. Yanında kısa bir gerekçe gösterilir. Örneğin “Bu ekran HDR desteklemiyor” ve “Windows’ta HDR kapalı” ayrı durumlardır.

- **Akıllı performans yönetimi.** Görüntü işleme takılmaya yol açarsa Reyvu işlem kalitesini kademeli düşürür. Sorun sürerse yük oluşturan özelliği geçici olarak durdurur. Kullanıcının kayıtlı tercihi korunur.

- **İçerik türüne göre kayıt.** Reyvu dört özelliğin açık veya kapalı olma durumunu canlı TV, film ve dizi için ayrı ayrı saklar. Bir türde yapılan değişiklik diğerlerini etkilemez. İçerik değiştiğinde ve uygulama yeniden açıldığında ilgili türün tercihleri uygulanır.

- **Hızlı kurulum.** İlk açılışta Reyvu dört özelliği kısaca tanıtır. Kullanıcı her özellik için tek seçim yapar. Reyvu bu dört tercihi canlı TV, film ve diziye kopyalar. Sonraki değişiklikler yalnızca seçilen içerik türüne uygulanır.

- **Motor karşılaştırması.** Reyvu’nun mevcut LibVLC 3.0.24 sürümü ile libmpv’nin hareket tahmini içeren bir geliştirme sürümü karşılaştırılacak. Varsayılan motor değişikliği için henüz karar verilmedi.

- Ücretsiz ve açık kaynaklı Windows uygulamasında görüntü iyileştirmeyi değerlendireceğiz. Gerçek IPTV kaynağıyla testi kullanıcı yapacak.

## Karşılaştırmada başarı ölçütleri

Her koşuda kaynak FPS, ekran Hz, sunulan farklı kare sayısı ve hareket tahminiyle üretilen kareler ayrı raporlanmalı. Tekrarlar ve basit kare karıştırma, başarılı hareket tahmini sayılmaz. Ölçülemeyen değerler doğrulanmamış olarak işaretlenmeli.

## Antigravity geliştirme yol haritası

Uygulama ve yerel testler Antigravity Desktop’ta yürütülecek. Gerçek IPTV kaynağıyla son testi kullanıcı yapacak. Her aşamada yalnızca ilgili dosyaları oku. Kısa bir kayıt tutarak sonraki oturuma sonuç, kanıt yolu, açık risk ve sıradaki işi aktar.

### 1. RC1 ölçümlerini yenile

Mevcut çalışma ağacını koru. GEMINI.md, docs/Reyvu-1.0-RC1.md ve docs/GELISTIRME.md üzerinden SDK ve test ayarlarını doğrula. Kullanıcının profilinden ayrı REYVU_TEST dizini ve yerel medya kullan. Abonelik, parola veya yayın URL’si isteme.

Önceki referans 55 birim testi, 107 WPF kontrolü ve 50 başarılı kanal değişimi. Bunları yeniden ölç. 30 dakikalık yerel oynatma testinde daha önce 360. saniyede konum −1 oldu. Sorunu yeniden üretmeye çalış, medya durumu ve kaynak kullanımını kaydet. Başarısız bir koşuyu başlangıçta bilinen hata olarak ayır.

### 2. İki motoru aynı koşullarda ölç

Varsayılan LibVLC’yi koru. Ayrı bir Windows x64 denemesinde aynı video boyutu, monitör ve yerel içerikle LibVLC, libmpv ve hareket tahmini açık libmpv koşularını karşılaştır. Önce 1080p 30 FPS ile hareket tahminini doğrula. Sonra aşağıdaki test matrisini genişlet.

libmpv için gpu-next, D3D11, display-resample ve interpolation=motion uyumunu doğrula. Etkin ayarları ve hareket tahmini aşamasını kaydet. Çalışmazsa derleme veya sürücü nedenini araştır. Normal kare karıştırmaya düşen koşuyu MEMC başarısı sayma.

Çıktı olarak docs/Reyvu-Motor-Karsilastirma.md içinde her koşunun sürümünü, donanımını, sonuçlarını ve kanıt dosyalarını listele. İlk kare süresi, 50 geçişte başarı ve medyan/p95 süre, düşen kareler, ses kayması, CPU/GPU, bellek ve ek gecikmeyi kaydet. Ölçülemeyen hücreleri açık bırakmak yerine “ölçülmedi” yaz.

**Karar noktası.** Gerçek ara kare üretimi doğrulanamıyorsa veya kritik oynatma sorunları varsa LibVLC’yi koru ve bulguları bildir. Karşılaştırma sonunda devam etmeden önce motor önerisini kullanıcıya sun. Sonraki aşamalar seçilen motora bağlı.

### 3. Oynatıcıyı güvenli biçimde bağla

Onaylanan motoru mevcut oynatma arayüzünün arkasına al. Açma, duraklatma, ileri sarma, ses, altyazı, olaylar ve kaynakları serbest bırakma davranışlarını ortaklaştır. WPF arayüzünü, M3U ve Xtream yüklemeyi, EPG’yi, geçmişi ve favorileri koru.

Kabul için yerel HLS ve MPEG-TS yayınlarında bağlantı kesme, yeniden bağlanma, kanal değişimi ve pencere geçişlerini doğrula. Tam ekranda kontroller üç saniye sonra gizlenmeli. Motor başlatılamazsa mevcut oynatma yoluna güvenli dönüşü sına.

### 4. Otomatik kare hızı ve performans

Ekran değişimlerini izle. Sahne kesiminde, kanal değişiminde ve ileri sarmada eski kareleri temizle. Hareket tahmini güvenilmezse kaynak karelerini göster. Sürekli yük altında önce işlem kalitesini düşür, sonra yalnız zorlanan özelliği geçici durdur. Kısa yük sıçramalarında sürekli açılıp kapanmayı önle.

Kabul için 60 Hz ve erişilebilen yüksek yenilemeli ekranlarda görüntü, ses ve altyazı uyumunu ölç. Yük normale dönünce kayıtlı tercihin korunduğunu doğrula. Sahne kesiminde iki sahnenin birleştiği bir kare görülürse ilgili kontrol başarısızdır.

### 5. Üç bağımsız görüntü filtresi

Büyütme, sıkıştırma izi azaltma ve SDR’dan HDR’a dönüşümü tek tek ekle. Önce libmpv’nin yerleşik olanaklarını değerlendir. Yalnız bant azaltmayı başarılı blok temizleme sayma. Zaten HDR olan kaynağı tekrar dönüştürme. Uyumlu ekran ve açık Windows HDR ayarını ayrı kontrol et.

Dört anahtarın 16 kombinasyonunu ayar testlerinde doğrula. Gerçek görüntüde aynı sahneyi önce tek tek, sonra birlikte karşılaştır. Bir özelliğin açılması kapalı bir işlemi gizlice etkinleştiriyorsa o yöntem bağımsız seçenek olarak sunulamaz.

### 6. Hızlı kurulum ve oynatıcı ayarları

İlk açılışta tek ekranda dört seçim sun. Kaydederken tercihleri canlı TV, film ve dizi için kopyala. Sonrasında oynatıcı ayarlarında yalnız etkin türü değiştir. Donanım engelini ve performans nedeniyle geçici duraklamayı ayır. Mevcut kontrol çubuğunu koru.

Kabul için dört ilk seçimin 12 ayrı değere dönüştüğünü, tür değişimini ve yeniden açılışta tercihlerin korunduğunu doğrula. Beş mevcut dilde, klavyeyle ve dar pencerede kontrol et.

### 7. Sürüm adayı ve devir

Birim, WPF ve uzun oynatma testlerini son yapıda tekrarla. Algılanan GPU, sürücü, monitör ve denenen kombinasyonları raporla. NVIDIA, AMD ve Intel için fiziksel olarak sınanmamış yapılandırmaları belirt. libmpv, FFmpeg ve ek bileşenlerin derleme seçeneklerini, lisans ve dağıtım koşullarını kontrol et.

Sürüm adayını ayrı dizinde hazırla. Eski paketleri ve kullanıcı verisini koru. Kullanıcıya kısa bir gerçek kaynak kontrol listesi sun. Dışarıya yayınlama veya otomatik güncelleme yapma.

## Teknik bulgular

[DLSS Swapper](https://github.com/beeradmoore/dlss-swapper) mevcut DLSS dosyalarını değiştirir. [DLSS 5](https://developer.nvidia.com/blog/whats-new-for-game-developers-dlss-5-with-3d-guided-neural-rendering-nvidia-ace-updates-and-new-rtx-kit-capabilities) oyun motorundan hareket bilgisi bekler. Bu nedenle oynatıcıya yalnızca DLL değiştirerek eklenemez.

[LibVLC 3.0.24’te SDR→HDR dönüşümü](https://github.com/videolan/vlc/blob/3.0.24/modules/video_output/win32/d3d11_tonemap.cpp#L102-L121) NVIDIA TrueHDR gerektiriyor. Üç marka için [libplacebo ile ters ton eşleme](https://github.com/haasn/libplacebo/blob/master/docs/options.md#inverse_tone_mappingyesno) ve [Windows HDR çıkışı](https://learn.microsoft.com/en-us/windows/win32/direct3darticles/high-dynamic-range) değerlendirilebilir. Ekranın HDR desteği ve Windows’ta HDR’nin açık olması ayrı kontroller gerektiriyor. Reyvu’da henüz denenmedi.

**Alternatif.** libmpv ile hedeflenen kare zamanlaması sağlanamazsa [RIFE ve Vulkan](https://github.com/nihui/rife-ncnn-vulkan) ayrıca değerlendirilebilir. Model lisansı ve donanım performansı doğrulanmadan uygulamaya eklenmemeli.

[LibVLC 3.0.24’ün NVIDIA yolu](https://github.com/videolan/vlc/blob/3.0.24/modules/video_output/win32/d3d11_scaler.cpp#L453-L475) yalnızca büyütme sırasında tek bir anahtar kullanıyor. [RTX Video Super Resolution](https://developer.nvidia.com/rtx-video-sdk) büyütme sırasında sıkıştırma izlerini de azaltıyor. Bağımsız kontroller için ayrı filtreler gerekli.

**Öneri.** Büyütme için [FSR 1](https://gpuopen.com/fidelityfx-superresolution/), sıkıştırma izlerini azaltmak için [FFmpeg deblock](https://ffmpeg.org/ffmpeg-filters.html#deblock) karşılaştırma adayı. Aynı sahnede yalnız büyütme, yalnız temizleme, ikisi açık ve ikisi kapalı çıktılar karşılaştırılmalı.

**Önerilen ilk doğrulama.** Reyvu bugün videoyu LibVLC’nin kendi penceresinde gösteriyor. Ara kare üretimi için görüntü karelerine ve zamanlamasına erişim gerekiyor. [LibVLC 3 belgeleri](https://videolan.videolan.me/vlc-3.0/libvlc__media__player_8h_source.html) belleğe kare kopyalamanın performans maliyetine dikkat çekiyor. Önce ayrı bir Windows denemesinde yerel 720p ve 1080p videoları karşılaştırmak, ana oynatıcıyı değiştirmeden bu riski ölçmeyi sağlar.

30 FPS videoda 60 Hz için iki kaynak kare arasına bir, 120 Hz için üç ara kare gerekir. 144 Hz’de zamanlama tam sayı oranına dayanmaz. Ekran değişiminde hedefin güncellenmesi, sahne kesiminde kaynak karelerine dönüş ve yüksek yükte ses uyumunun korunması ayrıca sınanmalı.

## Oynatma motoru karşılaştırması

- **LibVLC 3.** Mevcut kanal geçişi, ses, altyazı ve yeniden bağlanma davranışları için referans. Özel kare üretimi için ek video çıkışı çalışması gerekiyor.

- **libmpv.** [Geliştirme sürümünde](https://mpv.io/manual/master/#options-interpolation) gpu-next ve ekranla eşzamanlama üzerinden hareket tahminiyle ara kare üretimi var. Bu özellik [kararlı 0.42.0 sürümünden](https://github.com/mpv-player/mpv/releases/tag/v0.42.0) sonra eklendi. Hareket tahmini kullanılamazsa normal kare karıştırmaya dönebilir. Bu nedenle özgün karelere dönüşü ve 60 Hz dışındaki ekranlarda gerçek çıkış hızını ayrıca ölçmek gerekiyor.

**Sürüm önerisi.** libmpv için ilk referans [6f64869](https://github.com/mpv-player/mpv/commit/6f648692a6f0ae836de3339598be0221634dd988) ve uyumlu libplacebo 7.418 veya üzeri. Windows x64 denemesinde kullanılan tam sürümler, derleme seçenekleri, GPU, sürücü ve ekran Hz bilgileri rapora kaydedilsin. Özel FFmpeg ve Direct3D motoru bu karşılaştırmaya dahil değil.

**Önerilen ölçüm.** Aynı yerel 720p ve 1080p kliplerini önce iki motorda iyileştirmeler kapalı, sonra libmpv’de hareket tahmini açık çalıştırın. 15, 23,976, 24, 25, 29,97 ve 30 FPS kaynaklarda sahne kesimi, kamera hareketi ve altyazı sınansın. 60, 120 ve 144 Hz ekranlardan erişilebilenlerde [hareket tahmini aşamasının](https://mpv.io/manual/master/#command-interface-vo-passes) gerçekten çalıştığı doğrulansın. Tekrarlanan ve karıştırılan kareler üretilen karelerden ayrılmalı. İki motorda kanal geçiş süresi, kopma sonrası toparlanma, ses izi, tam ekran, gecikme ve kaynak kullanımı karşılaştırılsın. Denenmeyen kart ve ekranlar raporda açıkça belirtilsin.
