# Reyvu v0.2.0 — İnceleme, Düzeltmeler ve Doğrulama

**Kapsam:** Birleşik Vera prototipi (`Vera.html`, `vera.js`, `vera.css`, `catalog.*`, `tv.*`, `player.js`) ile yerel WPF uygulaması (`Reyvu/`) karşılaştırıldı; prototip dosyalarına ve v0.1 dağıtımına dokunulmadan yerel WPF üzerinde düzeltmeler yapıldı.

## 1. Önceliklendirilen Bulgular

1. **P0 · Gerçek tam ekran ve otomatik gizlenme (`Playback.cs`, `MainWindow.xaml`):**
   - v0.1'de tam ekranda üst başlık (`PlayerTitle`), alt kontroller ve kenar boşlukları kalıcı görünüyordu; video ekranı tam kaplamıyordu.
   - `WindowStyle.None` + `CanResize` geçişinde görev çubuğunun görünme riski ve `Maximized` durumundan tam ekrana geçerken pencere durumunun bozulma riski vardı.
   - LibVLC `HwndHost` üzerinde WPF `MouseMove` tetiklenmediği için güvenilir fare hareketi denetimi yoktu; ayrıca sentetik layout `MouseMove` olayları hareketsizlik sayacını sıfırlayabiliyordu.
   - Tam ekranda `↑/↓` kanal değişimi tam ekrandan çıkıp geri girerek kırpışma yaratıyordu.
2. **P1 · Canlı TV ve oynatıcı yerleşimi (`tv.*`, `player.js`):**
   - Kanal listesinde sıra numarası (`01`), kanal logosu/rozeti, aktif yayın göstergesi, panel içi kanal araması ve kategori çipleri eksikti.
   - Sağ sahne (ŞİMDİ YAYINDA başlığı, 16:9 önizleme + `● CANLI` etiketi, örnek Yayın Akışı şeridi) ve oynatıcıda `±10 sn` düğmeleri ile favori düğmesi yoktu.
   - `Playback` kenar boşluğu sabit `288` piksel olduğu için sol listeyle çakışabiliyordu.
3. **P1 · Ana ekran, Cinema katalog ve gezinme (`vera.*`, `catalog.*`):**
   - Ana ekran afişi köşesiz ve tek düğmeliydi; nokta göstergeleri (carousel dots), kırmızı canlı TV noktası, yatay istasyon kartları, `İzlemeye devam et` ilerleme çubuğu / kalan süre ve afiş alt başlıkları eksikti.
   - Filmler/Diziler sayfalarında `‹ 1 / 4 ›` sayacı, tür filtresi (`Tüm türler`) ve sıralama (`Önerilen`, `En yeni`, `Ada göre`) yoktu.
   - Koyu tema `ComboBox`, `Slider`, `ScrollBar` stilleri, `Ayrıntılar` penceresi, `Klavye kısayolları` penceresi, `/` arama kısayolu ve boş durum yönlendirmeleri eksikti.

## 2. Yapılan Düzeltmeler

- **Gerçek tam ekran (`Reyvu/Core/FullscreenState.cs`, `Reyvu/Playback.cs`, `Reyvu/MainWindow.xaml`):**
  - `WindowStyle.None` + `ResizeMode.NoResize` + monitör alanı doğrulaması (`GetMonitorInfo` / `GetWindowRect`) ile görev çubuğu gizlenerek tam monitör (`rcMonitor`) kapsaması sağlandı.
  - 3 saniye hareketsizlikte `PlayerTitle`, `PlayerControls` ve tüm boşluklar `Collapsed`/`0` olur; LibVLC `VideoView` ekranın tamamına genişler, oran korunur (`AspectRatio = null`, `Scale = 0`).
  - Win32 `GetCursorPos` yoklaması + `PointerMotionTracker` (2 px eşik, sentetik `MouseMove` korumalı) ile LibVLC HWND üzerinde fare hareketi algılanır ve kontroller geri gelir.
  - `Timeline`/`Sound` sürükleme sırasında gizlenme engellenir; sürükleme bitince 3 sn sayacı yeniden başlar.
  - Test edilebilir `NotifyFullscreenPointerMoved` / `SetFullscreenDragStateForTest` kancaları eklendi (kullanıcı imleci oynatılmaz).
  - `F`, `Esc`, `Space`, `M`, `←/→`, `↑/↓` (tam ekrandan çıkmadan kanal geçişi) ve `Normal`/`Maximized` pencere durumu dönüşü korundu. `EnableKeyInput/EnableMouseInput = false` ile LibVLC'nin klavye odağını yutması önlendi.
- **Arayüz ve prototip uyumu (`Reyvu/App.xaml`, `Reyvu/MainWindow.xaml`, `Reyvu/MainWindow.xaml.cs`, `Reyvu/Sources.cs`, `Reyvu/Core/Media.cs`, `Reyvu/Core/Catalog.cs`, `Reyvu/Core/Library.cs`):**
  - Koyu WPF `ComboBox`, `Slider`, `ScrollBar` ve buton stilleri eklendi.
  - Sol menüye ayırıcı çizgi, `Kısayollar` penceresi, üst çubuğa temizleme düğmesi ve `/` kısayolu eklendi.
  - Ana ekrana yuvarlatılmış nokta göstergeli kahraman alanı, kırmızı noktalı Canlı TV istasyon kartları, ilerleme çubuklu `İzlemeye devam et` kartları ve alt başlıklı film/dizi rafları eklendi; `Library` veritabanına geriye uyumlu `duration` sütunu eklendi.
  - Canlı TV görünümüne numaralı/logolu/göstergeli kanal listesi, panel içi Türkçe arama, kategori çipleri (büyük listelerde `ComboBox`), sağ program sahnesi ve demo yayın akışı eklendi.
  - Filmler/Diziler için altın vurgulu Cinema kahramanı (`‹ 1 / 4 ›`), `Tüm türler` filtresi, Türkçe sıralama ve `Ayrıntılar` penceresi eklendi.
- **Sürüm ve dağıtım:** `Reyvu/Reyvu.csproj` sürümü `0.2.0` yapıldı; `release/Reyvu-v0.2` klasörüne self-contained `win-x64` publish edildi (`v0.1` dosyaları korundu).

## 3. Kalanlar

- Gerçek IPTV kaynakları için XMLTV EPG ayrıştırma ve canlı yayın akışı gösterimi (şu an yalnızca örnek katalogda statik akış gösterilir, gerçek akışlarda sahte EPG üretilmez).
- Oynatıcı içinde ses/altyazı izi seçimi ve ağ kopmasında otomatik yeniden bağlanma.
- `Demo/` görsellerinin dağıtım paketinden çıkarılması paketleme aşamasında ayrıca değerlendirilmelidir.

## 4. Testler ve Doğrulama

- **Birim testleri (`dotnet test Reyvu.Tests`, Debug ve Release):** `13/13` geçti (`LibraryTests`, `PlaylistTests`, `ProviderTests`, yeni `FullscreenStateTests`, yeni `CatalogTests`).
- **Debug Smoke testi (`REYVU_TEST` geçici klasör + yerel `Example/Test.m3u`):** `PASS` (`0` hata).
  - Gerçek MPEG-TS (`Test1.ts`, `Test2.ts`) oynatma, duraklatma/devam, ekran görüntüleri ve kare yakalama doğrulandı.
  - Tam ekran geçişi: `2560x1440` monitörde görev çubuğu (`work=2560x1392`) örtülerek `2560x1440` doğrulandı.
  - 3 sn hareketsizlikte üst/alt kontrollerin gizlenip videonun `2560x1440` tam ekrana genişlediği, oran ayarının korunduğu doğrulandı.
  - Test hareket metoduyla kontrollerin geri geldiği, sürüklemede gizlenmediği, sürükleme bitiminden 3 sn sonra yeniden gizlendiği doğrulandı.
  - Tam ekranda kanal geçişi (`02 · Renk testi`), çıkışta `Normal` ve `Maximized` pencere durumlarının geri yüklenmesi doğrulandı.
- **Derleme ve Publish:** `dotnet build Reyvu -c Release` (`0` uyarı, `0` hata) ve `dotnet publish Reyvu -c Release -r win-x64 --self-contained true -o release\Reyvu-v0.2` (`ProductVersion 0.2.0`) başarılı.
