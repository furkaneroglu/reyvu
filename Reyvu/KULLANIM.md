# Reyvu 0.5 — Kullanım ve Geliştirici Notları

Reyvu, **.NET 10** (`net10.0-windows`, `win-x64`, WPF) ve LibVLCSharp tabanlı native Windows IPTV oynatıcısıdır.

## Hızlı Başlangıç (Kullanıcı)

1. `Reyvu.exe` dosyasını çalıştırın.
2. **Kaynak ekle** > **Yerel test listesini aç** seçeneğiyle paket içindeki `Example\Test.m3u` listesini yükleyin.
3. Liste görünümünde bir yayını açmak için satıra **çift tıklayın** veya satır seçiliyken **Enter** tuşuna basın.

### Kaynak Ekleme (M3U, Xtream ve XMLTV EPG)

- **M3U / M3U8:** Yerel dosya seçebilir (`M3U dosyası seç`), HTTP/HTTPS liste bağlantısı girebilir veya komut satırından dosya yolu verebilirsiniz (`Reyvu.exe liste.m3u`). Uzak M3U listelerinin yerel dosyalara erişimi güvenlik nedeniyle engellenir.
- **Xtream:** Sunucu adresini (şema belirtilmezse `https://` kullanılır), kullanıcı adını ve parolayı girin. Canlı TV, film (VOD) ve dizi/bölüm katalogları yüklenir.
- **XMLTV EPG (Yayın Rehberi):**
  - M3U üst bilgisindeki `x-tvg-url` / `url-tvg` ve kanal `tvg-id` bilgileri ile Xtream `xmltv.php` (`epg_channel_id`) adresi otomatik algılanır.
  - İsteğe bağlı olarak **Kaynak ekle** penceresinden veya Canlı TV görünümündeki **EPG ekle / Rehberi yenile** düğmesinden özel XMLTV dosyası (`.xml`, `.xmltv`, `.gz`, `.xml.gz`) veya HTTP(S) bağlantısı girebilirsiniz.
  - Yayın rehberi arayüzü kilitlemeden arka planda güvenli XML ayrıştırıcıyla (DTD/XXE kapalı, boyut sınırlı) işlenir; rehber hatası canlı yayını engellemez.
  - Saatler yerel saat dilimine çevrilir; kanal listesinde ve oynatıcıda **Şimdi / Sıradaki**, sağ sahnede kanalın **Yayın akışı** gösterilir.
- **Kaynağı hatırla:** İsteğe bağlı olarak kaynak ve EPG adresi Windows DPAPI (`CurrentUser`) ile şifrelenerek mevcut Windows hesabı için saklanır.
- **Kaynağı unut ve örneklere dön:** Kayıtlı kaynak ve EPG ayarını kaldırır, örnek kataloğa döner.

### Oynatıcı, Dil ve Performans Özellikleri (v0.5)

- **5 Dilli Arayüz:** Türkçe, İngilizce, Almanca, İspanyolca ve Fransızca. İlk açılışta Windows dili otomatik algılanır; sol menü altındaki dil seçiciden anlık değiştirilebilir ve SQLite içinde saklanır.

- **Büyük Katalog ve EPG Desteği:** 10.000+ kanallı listelerde sanallaştırılmış liste, gecikmeli/önbellekli logo yükleme, ön-indekslenmiş Türkçe arama ve 50+ MB XMLTV dosyalarında yalnızca listedeki kanalları tutan akışlı ayrıştırma.
- **Hızlı ve Sızıntısız Kanal Geçişi:** Normal kanal geçişlerinde tek `MediaPlayer` örneği yeniden kullanılır; donmuş/yeniden bağlanan oturumlar ise arayüzü kilitlemeden sıralı arka plan kuyruğunda temizlenir.
- **Yarı-Açık TCP Donma Kurtarma:** Canlı akışta bağlantı açık kalıp veri gelmediğinde (oynatıcı saati ilerlese bile `DecodedVideo`/`DecodedAudio`/`DemuxReadBytes` durduğunda) donma zaman aşımı güvenilir biçimde devreye girer.
- **Ses ve Altyazı İzi Seçimi:** Oynatıcı alt çubuğundaki **Ses** ve **Altyazı** düğmelerinden gerçek LibVLC ses ve altyazı izlerini (dil/isim etiketleriyle, altyazı için **Kapalı** dahil) seçebilirsiniz. Kanal değiştiğinde iz listeleri otomatik yenilenir; tam ekranda iz menüsü açıkken kontroller otomatik gizlenmez.
- **Canlı Yayın Otomatik Yeniden Bağlanma:** Canlı yayında beklenmedik bağlantı kopması, hata veya donma durumunda sınırlı artan beklemeli (exponential backoff, en fazla 5 deneme) otomatik yeniden bağlanma devreye girer. Durum satırında geri sayım ve **Yeniden dene** düğmesi gösterilir; kanal değişimi, durdurma veya kapanışta bekleme iptal edilir. VOD (film/dizi) sonunda ve kullanıcı duraklattığında tetiklenmez.
- **Gerçek Tam Ekran:** `F` tuşu veya **Tam ekran** düğmesiyle görev çubuğunu örten çerçevesiz tam ekrana geçilir; 3 saniye hareketsizlikte kontroller otomatik gizlenir, fare hareketi veya tuşla geri gelir.

### Kısayollar

- `Ctrl+K` veya `/`: Arama kutusuna odaklan (Türkçe karakter duyarsız arama)
- `Space`: Oynat / Duraklat
- `F`: Gerçek tam ekran
- `M`: Sessiz / Ses aç
- `Sol / Sağ Ok`: ±10 saniye sarma (aranabilir içeriklerde)
- `Yukarı / Aşağı Ok`: Canlı TV kanal değiştirme (tam ekrandan çıkmadan)
- `Esc`: Açık iz menüsünü kapat / Tam ekrandan çık / Oynatıcıyı kapat / Ana sayfaya dön

### Video Çözümleme (CPU / Deneysel GPU)

- **Varsayılan:** CPU yazılım çözümleme (`--avcodec-hw=none`, donanım hızlandırma kapalı).
- **Deneysel GPU:** Donanım çözümlemeyi denemek için uygulamayı `REYVU_GPU=1` ortam değişkeniyle başlatın (`--avcodec-hw=any`). Bu kip deneyseldir; sorun yaşarsanız değişkeni kaldırıp CPU varsayılanına dönün.

```powershell
$env:REYVU_GPU="1"
.\Reyvu.exe
```

### Yerel Veriler

Uygulama kullanıcı verilerini `%LOCALAPPDATA%\Reyvu\` klasöründe tutar:

- `reyvu.db`: SQLite veritabanı (favoriler, izleme geçmişi ve kalınan süre)
- `source.dat`: Windows DPAPI (`CurrentUser`) ile şifrelenmiş kaynak ve EPG bilgisi

### Demo İçerikler Hakkında

Release paketleri telifli örnek afişleri (`Demo/*.jpg`) içermez; örnek katalog ilk açılışta temiz koyu gradyan kartlarıyla çalışır. Yerel geliştirme sırasında afişleri kopyalamak için `-p:IncludeDemoAssets=true` bayrağı kullanılabilir. `Example` klasörü yalnızca yerel test dosyalarını (`Test.m3u`, `Test1.ts`, `Test2.ts`) içerir.

## Geliştirici Notları

- **Platform:** .NET 10 SDK (`net10.0-windows`, `x64`, `win-x64`)
- **Ana bağımlılıklar:** `LibVLCSharp.WPF 3.10.2`, `VideoLAN.LibVLC.Windows 3.0.24`, `CommunityToolkit.Mvvm 8.4.2`, `Microsoft.Data.Sqlite 10.0.16`
- **Birim testleri (`Reyvu.Tests`, xUnit, `net10.0`):**
  - `LibraryTests`: Favori, kalınan süre/geçmiş ve Türkçe arama normalizasyonu
  - `PlaylistTests`: M3U metadata, göreli URL, kararlı kimlik ve uzak listede yerel dosya engeli
  - `ProviderTests`: Yerel sahte Xtream sunucusu ile katalog, bölüm, `epg_channel_id` ve `xmltv.php`
  - `EpgTests`: XMLTV zaman dilimi, `.gz` dosya/HTTP akışı, Şimdi/Sıradaki, `x-tvg-url`/`url-tvg`, XXE/Billion Laughs koruması, sır maskeleme
  - `TrackFormattingTests`: Ses ve altyazı iz etiketleme, dil eşleme, `Kapalı` seçeneği ve çakışma ayrımı
  - `ReconnectStateTests`: Sınırlı artan bekleme, donma tespiti, iptal, elle yeniden deneme, VOD sonu ve duraklatma koruması
  - `FullscreenStateTests`: 3 sn hareketsizlik, sürükleme ve açık menü koruması, fare hareket eşiği
  - `CatalogTests`: Türkçe yerel sıralama ve kanal/program filtreleme
  - `Smoke.cs`: Yalnızca `DEBUG` derlemesinde `REYVU_TEST` ortam değişkeniyle çalışır (kullanıcı verilerine dokunmaz).

```powershell
$env:DOTNET_ROOT = Join-Path $env:LOCALAPPDATA "ReyvuSDK"
& (Join-Path $env:DOTNET_ROOT "dotnet.exe") test Reyvu.Tests -c Release
& (Join-Path $env:DOTNET_ROOT "dotnet.exe") build Reyvu -c Release
```
