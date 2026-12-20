# Reyvu v0.3.0 — Değişiklikler ve Doğrulama Raporu

**Kapsam:** Native Windows WPF + LibVLCSharp uygulaması `v0.2.0` → `v0.3.0` sürümüne yükseltildi. Mevcut koyu arayüz, gerçek tam ekran otomatik gizlenmesi, `v0.1`/`v0.2` paketleri ve prototip dosyaları korundu; kullanıcının özel IPTV verilerine ve çalışan uygulamasına dokunulmadı.

## 1. Uygulanan Özellikler

1. **Gerçek XMLTV EPG (`Reyvu/Core/Epg.cs`, `Reyvu/Core/Playlist.cs`, `Reyvu/Sources.cs`, `Reyvu/MainWindow.xaml*`):**
   - Yerel dosya (`.xml`, `.xmltv`, `.gz`, `.xml.gz`) ve HTTP(S) URL girişi; sihirli bayt (`0x1F 0x8B`) ve HTTP sıkıştırma üzerinden şeffaf `.gz` açma.
   - M3U `#EXTM3U` `x-tvg-url` / `url-tvg` ve `#EXTINF` `tvg-id` / `tvg-name`, Xtream `xmltv.php` ve `epg_channel_id` otomatik algılama; elle yenileme ve sonradan EPG ekleme.
   - Akışlı (streaming) güvenli `XmlReader` (`DtdProcessing.Ignore`, `XmlResolver = null`, boyut ve karakter sınırı), arka planda UI dışı ayrıştırma, yerel saat dilimi dönüşümü, kanal listesi / oynatıcıda **Şimdi / Sıradaki** ve sağ sahnede **Yayın akışı**.
   - EPG hatası canlı yayını engellemez; URL/kimlik sırları maskelenir (`Playlist.RedactSecrets`), kaynak ve EPG adresi isteğe bağlı olarak Windows DPAPI (`CurrentUser`) ile `source.dat` içinde saklanır.
2. **Gerçek Ses ve Altyazı İzi Seçimi (`Reyvu/Core/TrackFormatting.cs`, `Reyvu/Core/FullscreenState.cs`, `Reyvu/Playback.cs`, `Reyvu/MainWindow.xaml`):**
   - Oynatıcı alt çubuğunda yukarı açılan (`Popup`, `Placement="Top"`) **Ses** ve **Altyazı** menüleri (`Kapalı` / `-1` dahil, ISO 639 dil adları Türkçe).
   - Kanal/medya değişiminde iz listesi sıfırlanıp LibVLC `ESAdded`/`ESDeleted`/`ESSelected`/`Playing` olayları ve periyodik yenileme ile güncellenir.
   - Tam ekranda iz menüsü açıkken `FullscreenChromeState.IsMenuOpen` kontrollerin gizlenmesini engeller; menü kapanınca 3 sn sayacı yeniden başlar.
3. **Canlı Yayın Otomatik Yeniden Bağlanma (`Reyvu/Core/ReconnectState.cs`, `Reyvu/Playback.cs`):**
   - Canlı yayında beklenmedik kopma (`Ended`), hata (`Error`) veya donma (`FreezeTimeout`) durumunda sınırlı artan beklemeli yeniden bağlanma (`1s, 2s, 4s, 8s, 15s`, en fazla 5 deneme).
   - Geri sayım durumu ve **Yeniden dene** düğmesi; kanal değişimi, durdurma ve kapanışta bekleme anında iptal edilir.
   - Film/dizi (VOD) sonunda ve kullanıcı duraklattığında otomatik yeniden bağlanma tetiklenmez.

## 2. Gerçek Doğrulama (Uçtan Uca)

- **Debug WPF Smoke (`REYVU_TEST` geçici klasör, `Reyvu.exe`, 49/49 kontrol `PASS`, 0 hata):**
  - Gerçek MPEG-TS (`Example/Test1.ts`, `Test2.ts`) oynatma, duraklatma/devam, `2560x1440` monitörde görev çubuğunu örten gerçek tam ekran, 3 sn otomatik gizlenme, sürükleme koruması, tam ekranda kanal geçişi ve `Normal`/`Maximized` dönüşü doğrulandı.
  - Gerçek XMLTV biçiminde `.xml.gz` dosyası + M3U `x-tvg-url` + `tvg-id` yüklenip kanal listesinde ve oynatıcıda **Şimdi / Sıradaki** görünümü doğrulandı; hatalı EPG URL'sinin aktif oynatmayı kesmediği doğrulandı.
  - Gerçek `ffmpeg` ile üretilen 2 sesli (`tur`, `eng`) + 2 SRT altyazılı (`tur`, `eng`) `multitrack.mkv` üzerinde LibVLC ile ses izi geçişi (`1 -> 2`), altyazı geçişleri (`3`, `4`) ve `Kapalı` (`-1`) doğrulandı.
  - Tam ekranda ses izi menüsü açıkken 3,4 sn boyunca kontrollerin gizlenmediği, menü kapandıktan 3,4 sn sonra gizlendiği ve `Test1.ts` kanalına geçince iz listesinin yenilendiği (`subs=1`) doğrulandı.
  - Localhost TCP canlı MPEG-TS akışı oynatılırken: duraklatmanın yeniden bağlanmayı tetiklemediği, sunucu kesilip geri getirildiğinde oynatmanın otomatik `Playing` durumuna döndüğü (`reqs=2`), ikinci kesintide bekleme sırasında kanal değişiminin eski akışa yeniden bağlanmayı tamamen iptal ettiği (`reqs=2 -> 2`) ve elle **Yeniden dene** ile geri dönüş doğrulandı.
  - Gerçek `ffmpeg` ile üretilen 3 sn'lik `short_vod.mp4` sonunda yeniden bağlanmanın tetiklenmediği (`phase=Idle`, `attempt=0`, `Yayın sona erdi.`) doğrulandı.
- **Derleme ve Dağıtım Paketi:**
  - `dotnet build Reyvu -c Release`: `0` uyarı, `0` hata.
  - `dotnet publish Reyvu -c Release -r win-x64 --self-contained true -o release\Reyvu-v0.3`: `Reyvu.exe` (`ProductVersion 0.3.0`) üretildi.
  - `release/Reyvu-0.3-win-x64.zip`: `877` öğe (`125.156.882` bayt); `Reyvu.exe`, `libvlc/win-x64/libvlc.dll`, `libvlccore.dll` ve `Example/Test.m3u` doğrulandı.

## 3. Birim Testleri ve Simülasyon

- **xUnit (`dotnet test Reyvu.Tests`, Debug ve Release):** `24/24` geçti.
  - `EpgTests`: Zaman dilimi dönüşümleri, `.gz` XMLTV, localhost HTTP `.gz` sunucusu, `x-tvg-url`/`url-tvg` ve uzak listede yerel EPG engeli, XXE ve Billion Laughs reddi, sır maskeleme.
  - `TrackFormattingTests`: Dil kodu yerelleştirme, `Kapalı` seçeneği, tekrarlı iz adlandırması.
  - `ReconnectStateTests`: Sınırlı artan bekleme (`1s..10s`), 5 denemede `Exhausted`, donma tespiti (zaman ilerletme simülasyonu), kararlı oynatmada sayaç sıfırlama, VOD sonu ve duraklatma koruması.
  - `FullscreenStateTests`: 3 sn hareketsizlik, sürükleme ve açık menü koruması, fare hareket eşiği (sentetik saat/koordinat).
  - `ProviderTests`, `PlaylistTests`, `CatalogTests`, `LibraryTests`: Yerel sahte Xtream `player_api.php` (`epg_channel_id` + `xmltv.php`), M3U ayrıştırma, Türkçe arama ve SQLite kalıcılık.
- **Not:** Smoke testinde tam ekran fare uyandırması kullanıcı imlecini oynatmamak için `NotifyFullscreenPointerMoved` test kancasıyla simüle edilmiştir.

## 4. Kalanlar

- Gerçek üçüncü parti IPTV / Xtream sunucuları (kullanıcı hesabı gerektiren canlı sağlayıcılar) ve çok büyük (50+ MB) canlı EPG beslemeleriyle saha testi yapılmadı.
- Donma (`FreezeTimeout`) senaryosu birim testinde deterministik olarak doğrulandı; gerçek ağ üzerinde yarı-açık (half-open) TCP donma testi yalnızca kısa kesinti/yeniden bağlanma ile örtüşen akışta doğrulandı.
- `Demo/` görsellerinin dağıtım paketinden çıkarılması ileriki sürüm paketleme kararına bırakıldı.
