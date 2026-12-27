# Reyvu · Windows geliştirme rehberi

Komutları Windows PowerShell 7 ile çözüm kökünde çalıştır. Kod ve kullanıcı verileri ayrı tutulur. Testler için kişisel bir IPTV aboneliği gerekmez.

## Kod haritası

| Dosya | Sorumluluk |
|---|---|
| `Reyvu/App.xaml` | Ortak WPF stilleri |
| `Reyvu/MainWindow.xaml` ve `MainWindow.xaml.cs` | Pencere, gezinme, arama, raflar, katalog ve oynatıcı yerleşimi |
| `Reyvu/Sources.cs` | Kaynak ekleme, kaydı geri yükleme, EPG ve dizi bölümleri |
| `Reyvu/Playback.cs` | LibVLC yaşam döngüsü, klavye, ses, altyazı, tam ekran, bağlantı durumları |
| `Reyvu/Core/Media.cs`, `Catalog.cs` | İçerik modeli, demo ve katalog davranışları |
| `Reyvu/Core/Library.cs` | SQLite kayıtları ve arama normalizasyonu |
| `Reyvu/Core/Playlist.cs`, `Epg.cs` | M3U, Xtream, XMLTV ve kanal eşleştirme |
| `Reyvu/Core/FullscreenState.cs`, `ReconnectState.cs`, `TrackFormatting.cs` | Test edilebilir durum mantığı ve iz adları |
| `Reyvu.Tests/` | xUnit, Core kaynakları doğrudan derlemeye dahil edilir |
| `Reyvu/Smoke.cs` | Debug WPF uygulama testi |

CommunityToolkit.Mvvm kullanılıyor. Arayüz mantığının önemli bir bölümü halen pencerenin partial sınıflarında. Yeni davranışların bağımsız mantığını mümkünse Core içinde test et.

## Derleme ve birim testleri

Yerel SDK, sistemdeki `dotnet` komutundan farklı bir dizine kuruldu. Aşağıdaki ayarlar yalnızca geçerli oturumda kullanılır.

```powershell
Set-Location -LiteralPath 'D:\Projects\IPTV Player'
$localSdk = Join-Path $env:LOCALAPPDATA 'ReyvuSDK'
if (Test-Path "$localSdk\dotnet.exe") {
    $env:DOTNET_ROOT = $localSdk
    $env:PATH = "$localSdk;$env:PATH"
}
dotnet --list-sdks
dotnet restore Reyvu.slnx
dotnet build Reyvu -c Release --no-restore
dotnet test Reyvu.Tests -c Debug --no-restore
dotnet test Reyvu.Tests -c Release --no-restore
```

.NET 10 SDK görünmeli. NuGet bağımlılıklarının sürüm kaynağı iki `.csproj` dosyasıdır. Normal çalıştırma için `dotnet run --project Reyvu -c Release` kullanıcı profilini kullanır. Otomatik kontrol için aşağıdaki izole akışı tercih et.

## Yerel WPF testi

`Smoke.cs` yalnızca Debug derlemesinde `REYVU_TEST` tanımlıysa çalışır. Gerçek pencere açar, tam ekrana geçer ve kapanır. Etkileşimli bir Windows oturumu kullan. Bu sırada fareyi oynatmak zamanlama ölçümünü etkileyebilir. `Reyvu/Example/Test.m3u`, `Test1.ts` ve `Test2.ts` projede bulunur. Ayrıca geçici klasörde iki ses ve iki altyazı izli `multitrack.mkv` ile kısa `short_vod.mp4` gerekir. Aşağıdaki tarif bu iki dosyayı FFmpeg ile oluşturur.

```powershell
$run = Join-Path $env:TEMP ("Reyvu-" + [guid]::NewGuid())
New-Item -ItemType Directory -Path $run | Out-Null
$sub = Join-Path $run 'sample.srt'
"1`n00:00:00,100 --> 00:00:15,000`nReyvu test`n" | Set-Content -Encoding utf8 $sub
$clip = (Resolve-Path 'Reyvu/Example/Test1.ts').Path
ffmpeg -v error -i $clip -f lavfi -i 'sine=frequency=660:duration=20' -i $sub -map 0:v:0 -map 0:a:0 -map 1:a:0 -map 2:s:0 -map 2:s:0 -t 20 -c:v copy -c:a aac -c:s srt -metadata:s:a:0 language=tur -metadata:s:a:1 language=eng -metadata:s:s:0 language=tur -metadata:s:s:1 language=eng "$run/multitrack.mkv"
if ($LASTEXITCODE) { throw 'Çok izli medya üretilemedi.' }
ffmpeg -v error -i $clip -t 2 -c copy "$run/short_vod.mp4"
if ($LASTEXITCODE) { throw 'Kısa video üretilemedi.' }
dotnet build Reyvu -c Debug
if ($LASTEXITCODE) { throw 'Debug derlemesi başarısız.' }
$oldTest = $env:REYVU_TEST
try {
    $env:REYVU_TEST = $run
    & '.\Reyvu\bin\Debug\net10.0-windows\win-x64\Reyvu.exe' | Out-Null
    $log = Get-Content -LiteralPath "$run/result.txt" -ErrorAction Stop
    $log | Select-Object -Last 5
    if ($log -notcontains 'PASS') { throw "Kontrol başarısız. $run/result.txt" }
} finally {
    $env:REYVU_TEST = $oldTest
}
```

Önce sonucu ve varsa `FAIL` satırlarını gör. Günlük, yerel test ekran görüntüleri ve medya `$run` dizininde kalır. Test kullanıcının gerçek kaynak bilgilerini gerektirmez. Yerel test başarısı, dış sağlayıcı veya uzun süreli ağ testi yerine geçmez.

## Veri, dağıtım ve geriye uyumluluk

- `%LOCALAPPDATA%\Reyvu\reyvu.db` geçmiş ve favoriler içindir. Test veya sıfırlama amacıyla kullanıcının kayıtlarını silme.
- `%LOCALAPPDATA%\Reyvu\source.dat` isteğe bağlı kayıtlı kaynaktır. Windows DPAPI CurrentUser korumasını ve maskelemeyi koru. Kaynak adresleri parola içerebilir.
- `REYVU_GPU=1` deneysel. Varsayılan LibVLC için işlemci üzerinden çözmedir.
- `Reyvu/libmpv/win-x64/libmpv-2.dll` (125 MB ikili dosya) Git dışında tutulur (`.gitignore`). DLL mevcutsa varsayılan motor `libmpv` (`gpu-next` + `d3d11`, `interpolation=no`), yoksa veya başlatma başarısız olursa otomatik `LibVLC 3.0.24` kullanılır.
- Test ve teşhis amaçlı ortam değişkenleri: `REYVU_ENGINE=libmpv|libvlc` (tercih edilen motor), `REYVU_MPV_DLL=<yol>` (özel DLL veya geri dönüş testi).
- Onaylanan yeni sürümde `Reyvu/Reyvu.csproj` sürümünü güncelle. `dotnet publish Reyvu -c Release -r win-x64 --self-contained true -o release/Reyvu-vX.Y` komutunda X.Y yerine yeni sürümü yaz. Yeni ve boş hedef kullan. Eski paketleri değiştirme.
- ZIP içinde uygulamayı tek klasörde tut. `Reyvu.exe`, `libvlc/win-x64`, `Example` ve gerekli çalışma zamanı dosyalarını doğrula. Yerel deneme paketiyle kamuya açık dağıtımın içerik haklarını ayrı değerlendir.
