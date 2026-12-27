# Reyvu v0.8.0 — Native WPF 3D & Etkileşimli Arayüz Raporu

Tarih: 25 Aralık 2026  
Durum: Yerel paket hazır (`release/Reyvu-v0.8/Reyvu.exe`). Git commit/push ve GitHub yayını kullanıcı onayı bekliyor.

## Özet

**GPT-6.3 Astra**’nın bağımsız ikinci göz denetimi ([astra_audit_v07.md](file:///C:/Users/furka/.gemini/antigravity/brain/95436360-9cf7-4c78-9a02-a173d110df6b/astra_audit_v07.md)) ve teknik araştırma sonucunda `Three.js + WebView2` yerine **%100 Native WPF `Viewport3D` (`Media3D` + `SpecularMaterial`) + Dinamik Ortam Aydınlatması + Pointer Glare** mimarisi seçildi.

### Öne çıkan yenilikler

- **Gerçek 3D Poster Vitrini (`Reyvu/UI/Effects/HeroStage3D.cs`):** `PerspectiveCamera`, `AmbientLight`, fareyi takip eden `DirectionalLight`, `DiffuseMaterial` + `SpecularMaterial` ile Hero sağ sahnesinde ve Detay sayfası sol sütununda havada süzülen 2:3 3D poster. Donanım / `ReducedMotion` / `3D kapalı` durumunda otomatik 2D geçiş.
- **İçerikten Dinamik Ortam Aydınlatması (`Core/ColorMath.cs`, `UI/Artwork/ArtworkPalette.cs`):** `32×32` piksel örnekleme ile afişten baskın vurgu rengi çıkarılır; `PageAuraLayer` ve poster arka ışığı yumuşak geçişle o içeriğin atmosferine bürünür.
- **Türe Özel Vektörel Kapaklar (`UI/Artwork/FallbackArtwork.cs`):** Bilim kurgu yörünge halkaları, gerilim/aksiyon diyagonal ışık huzmeleri, belgesel topografik dalgaları, haber/canlı yayın sinyal arkları, sinema lens halkaları ve editoryal tipografi (`Dİ/YI/OP` klasör monogramları yerine).
- **Gerçek Etkileşimli `PosterCard` (`UI/Controls/PosterCard.cs`, `UI/Effects/PosterTiltEffect.cs`):**
  - 1360 px genişlikte varsayılan 6 sütun (~160 px okunaklı poster; Ayarlar’dan kompakt 8 sütun açılabilir).
  - İç içe olmayan bağımsız kardeş kontroller: gövde (detay/oynat), merkez cam `▶` (doğrudan oynat), sağ üst `♡` (anında favori), sağ alt `ⓘ` (detay), sağ tık bağlam menüsü.
  - Sıfır bellek tahsisli fareyi takip eden cam parlaması (`RadialGradientBrush`) ve yükselme efekti.
- **Yerinde Değişen `HeroShowcase` (`UI/Controls/HeroShowcase.cs`):** Otomatik/elle slayt geçişinde tüm sayfa `Redraw()` edilmez; başlık, 3D poster ve ortam ışığı yerinde güncellenir.
- **Yenilenmiş Detay Sayfası & İlk Kullanım (`Sources.cs`):** Bölünmüş 3D posterli sinematik Hero, dinamik üst başlık (`Diziler`/`Filmler`/`Canlı TV`), `"S1 B4'ten devam et"`, 16:9 görsel bölüm kartları (`50 dk` yerelleştirilmiş), `Benzer içerikler` rafı, demo modunda `Reyvu’ya hoş geldiniz` şeridi, önizlemeli Ayarlar modalı (`3D poster sahnesi`, `Kompakt ızgara`).
- **Canlı TV & Gelişmiş Oynatıcı (`MainWindow.xaml`, `Playback.cs`):** Kanal satırlarında EPG ilerleme çubuğu + kalan dakika + satır içi favori kalp butonu, `Favoriler` / `Son izlenen` hızlı filtreleri, görüntü oranı (`Auto`, `16:9`, `4:3`, `21:9`, `Doldur`), VOD hız (`0.5×–2×`), uyku zamanlayıcısı (`15–90 dk`), önceki canlı kanala dönüş (`Backspace`), timeline hover `HH:MM:SS` önizleme.
- **Performans ve Hata Düzeltmeleri:** Bayt bütçeli (`160 MiB`) ve istek birleştirmeli `ArtworkLoader`, toplu SQLite `GetFavoritesSet()` / `GetProgressMap()`, `ReducedMotion`’a bağlı kanal ekolayzırı, EPG yenilemesinin açık detayı kapatmaması, Listem 2. sayfa filtre korunumu.
- **5 Dil Desteği (`Core/Localization.cs`):** Tüm yeni anahtarlar `tr`, `en`, `de`, `es`, `fr` dillerine eklendi.
- **Tam Ekran ve Ses Deneyimi Düzeltmeleri (`MainWindow.xaml`, `App.xaml`, `Playback.cs`):**
  - **Gerçek tam ekran üst katmanı (`VideoView.Content`):** Tam ekrana geçildiğinde video hemen 100% monitör boyutuna yayılır (`Row=0`, `RowSpan=3`); başlık ve kontrol barları videoyu daraltmadan saydam üst katmanda yüzer, 3 saniye hareketsizlikte gizlenir.
  - **Tam ekrandan çıkışta gri sağ şerit düzeltmesi:** `VideoView` arka planı siyah yapıldı, çıkışta `WindowChrome` pencere boyutundan önce geri yüklendi ve `DispatcherPriority.Loaded` HWND yerleşim senkronu eklendi.
  - **Tıklamayla anında ses seçimi ve fare tekerleği:** Ses kaydırıcısında `IsMoveToPointEnabled="True"` ve 18 px tıklama alanı açıldı; oynatıcı yüzeyi üzerinde fare tekerleğiyle (`±5%`, `WM_MOUSEWHEEL` + tam ekran OSD rozeti) ses yükseltme/kısma eklendi (Canlı TV kanal listesi kaydırmasını bozmadan).

## Doğrulama

- `dotnet test Reyvu.Tests -c Debug` & `-c Release`: **47/47 geçti** (`ColorMath`, `Library` toplu sorgu, `Media` URL ayrımı ve 5 dil anahtar doğrulaması dahil).
- `dotnet build Reyvu -c Debug`: **0 uyarı, 0 hata**.
- İzole WPF `Smoke.cs`:
  - **50.000 kanal** sanallaştırılmış yükleme: **147 ms**, Türkçe arama (`istanbul ozel`): **22 ms**.
  - **50/50** ardışık kanal geçişi (`median=1028 ms`, `285→270 MB`, `1377→1304` handle).
  - Tam ekran anında %100 boyut (`2560×1440` üst/alt barlar görünürken), çıkışta sıfır sağ kenar boşluğu (`videoW=844, playbackW=844`), `IsMoveToPointEnabled=true`, tekerlek ile ses (`70→80→65`), 3 sn otomatik gizleme ve sürükleme sonrası gizleme doğrulandı.
  - Hero yerinde slayt değişimi, EPG yenilemede detay korunumu, tek pencere (`windows=1`), `WS_SYSMENU` kapalı, görüntü oranı / hız / uyku zamanlayıcısı doğrulandı.
  - Bilinen not: Opsiyonel `multitrack.mkv` ve `short_vod.mp4` geçici test klasöründe üretilmediği için atlandı.
- Gerçek açılış (`REYVU_TEST` olmadan `release/Reyvu-v0.8/Reyvu.exe`): `FileVersion=0.8.0.0`, `DemoJpgs=0`, `alive=True`, `style=0x16C70000`, `hasSysMenu=False`, temiz kapanış.
- Görsel kontrol: `v08_home.png`, `v08_live.png`, `v08_movies.png`, `v08_series.png`, `v08_details.png`, `v08_settings.png` incelendi.
