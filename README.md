<p align="center">
  <img src="docs/assets/reyvu-banner.png" alt="Reyvu — Native Windows IPTV Player" width="100%" />
</p>

<p align="center">
  <strong>Native Windows IPTV player built with C#, .NET 10, WPF, libmpv (LibVLC fallback), and SQLite.</strong><br/>
  Windows 11 Liquid Glass UI, fast channel zapping, FSR 1 upscaling, deblocking, SDR→HDR, Quick Setup, and automatic live stream recovery.
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: GPL-3.0" src="https://img.shields.io/badge/License-GPL--3.0-BDF574?style=flat-square&labelColor=15171A" /></a>
  <img alt="Platform: Windows x64" src="https://img.shields.io/badge/Platform-Windows%20x64-EDC58E?style=flat-square&labelColor=15171A" />
  <img alt="Runtime: .NET 10" src="https://img.shields.io/badge/.NET-10.0-A8ACB4?style=flat-square&labelColor=15171A" />
  <img alt="Version: v1.0.0-rc.2" src="https://img.shields.io/badge/Version-v1.0.0--rc.2-BDF574?style=flat-square&labelColor=15171A" />
  <img alt="Languages: 5" src="https://img.shields.io/badge/Languages-TR%20%7C%20EN%20%7C%20DE%20%7C%20ES%20%7C%20FR-EDC58E?style=flat-square&labelColor=15171A" />
</p>

<p align="center">
  <a href="https://github.com/furkaneroglu/reyvu/releases"><strong>⬇ Download Windows Installer (.exe) &amp; Portable ZIP</strong></a>
</p>

---

> **Türkçe özet:** Reyvu, Windows x64 için tamamen native (Electron/WebView olmadan) geliştirilen ücretsiz ve açık kaynak IPTV oynatıcısıdır. Güncel ön sürüm **v1.0.0-rc.2** (**Windows 11 Liquid Glass**, **`libmpv` + otomatik `LibVLC 3.0.24` geri dönüşü**, FSR 1 büyütme, `deblock`, SDR→HDR, deneysel MEMC, 4→12 Hızlı kurulum ve **TR / EN / DE / ES / FR** 5 dil). [Kurulum ve ZIP indir](https://github.com/furkaneroglu/reyvu/releases) · [Kullanım](Reyvu/KULLANIM.md) · [Geliştirme](docs/GELISTIRME.md) · [v1.0.0-rc.2 Raporu](docs/Reyvu-1.0-RC2.md) · [Lisans Bildirimleri](THIRD-PARTY-NOTICES.md) · [v2 Mobil Yol Haritası](docs/ROADMAP-V2-MOBIL.md).

## Features

- **100% Native Windows UI:** Built with WPF/XAML (`net10.0-windows`, `win-x64`) — no Electron, WebView, or browser wrapper.
- **5 Languages (Live Switcher):** Turkish, English, German, Spanish, and French — auto-detects Windows UI language on first launch and saves your choice in SQLite.
- **Sources:** Local & remote **M3U / M3U8** playlists and **Xtream Codes** (`live`, `vod`, `series`, episodes) with streaming JSON parsing and gzip/deflate support.
- **XMLTV EPG:** Local (`.xml`, `.xmltv`, `.gz`, `.xml.gz`) and HTTP(S) feeds with auto-discovery (`x-tvg-url`, `url-tvg`, Xtream `xmltv.php`), background XXE-safe streaming XML parsing, channel-key filtering for 50+ MB guides, Now/Next info, and 24h schedule panel.
- **Scale & Responsiveness:** Virtualized channel list with lazy cached async logo loading, pre-indexed Turkish-aware search (`İ`/`I`/`ı`, diacritic-insensitive), and fast `MediaPlayer` reuse across channel switches.
- **Playback, Video Enhancements & Recovery:**
  - Powered by **`libmpv` (`gpu-next` + `d3d11`, `libplacebo v7.420.0`)** with automatic **`LibVLC 3.0.24`** fallback (`LibVLCSharp 3.10.2`).
  - Independent per-feature video enhancements: **AMD FSR 1.0** upscaling (`Shaders/fsr1.glsl`), **FFmpeg `deblock`** cleanup, **SDR → HDR** inverse tone mapping (with native HDR10/HLG passthrough and separate display/Windows HDR status checks), and experimental **auto-FPS motion interpolation (MEMC)** with live monitor Hz tracking and load-based degradation.
  - First-run **Quick Setup** copies 4 single choices into **12 independent SQLite settings** across Live TV, Movies, and Series; subsequent changes inside the player settings popup affect only the active content type.
  - True borderless fullscreen with 3-second inactivity auto-hide (guarded while dragging sliders or browsing track menus) and aspect ratio preservation.
  - Real audio & subtitle track selection (`Off` / `-1` included, Turkish ISO 639 labels).
  - Live stream automatic reconnect with bounded exponential backoff, **half-open TCP freeze detection**, manual retry button, and clean cancellation on channel switch / pause / VOD end.
- **Local Privacy & Persistence:** Favorites and watch history stored locally in SQLite (`%LOCALAPPDATA%\Reyvu\reyvu.db`). Optional saved source encrypted with **Windows DPAPI (`CurrentUser`)** (`source.dat`). URL credentials and tokens are redacted from status/error messages.
- **No Bundled Channels:** Reyvu does **not** include, sell, or provide any IPTV subscriptions or copyrighted streams. You bring your own personal M3U/Xtream sources.

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+K` or `/` | Focus search (Turkish-aware) |
| `Space` | Play / Pause |
| `F` | Toggle true fullscreen |
| `M` | Mute / Unmute |
| `←` / `→` | Seek ±10s (VOD) |
| `↑` / `↓` | Switch live channel (stays in fullscreen) |
| `Esc` | Close track menu / Exit fullscreen / Stop player / Go Home |

## Build & Test

Requirements: **Windows 10/11 (x64)** and **.NET 10 SDK**.

```powershell
# Restore & run unit tests (xUnit)
dotnet restore Reyvu.slnx
dotnet test Reyvu.Tests -c Debug
dotnet test Reyvu.Tests -c Release

# Build Release
dotnet build Reyvu -c Release

# Publish self-contained win-x64 package
dotnet publish Reyvu -c Release -r win-x64 --self-contained true -o release\Reyvu-v0.5

# Build Inno Setup installer (requires Inno Setup 6)
iscc installer\Reyvu.iss
```

See [docs/ROADMAP-V2-MOBIL.md](docs/ROADMAP-V2-MOBIL.md) for the Android & iOS v2.0 architecture comparison.

An isolated Debug WPF end-to-end smoke test suite (`Reyvu/Smoke.cs`) runs only when `REYVU_TEST` is set to a temporary directory. See [docs/GELISTIRME.md](docs/GELISTIRME.md) for full instructions.

## Hardware Acceleration

CPU software decoding (`--avcodec-hw=none`) is the default for maximum stability across Windows GPUs. To test experimental hardware decoding:

```powershell
$env:REYVU_GPU = "1"
.\Reyvu.exe
```

## Disclaimer & Privacy

- Reyvu is a media player only. It does **not** host, provide, or endorse any IPTV streams or third-party playlists.
- Users are solely responsible for ensuring they have legal rights to any media sources they add.
- No telemetry or remote analytics are sent anywhere.

## License

- **Reyvu** is licensed under the **[GNU General Public License v3.0](LICENSE)**.
- Third-party components retain their own licenses (see **[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)**): **libmpv / FFmpeg / libplacebo** (GPL-2.0+ / LGPL-2.1+ via `zhongfly/mpv-winbuild 2026-12-26-b7b815eabe`), **LibVLC / LibVLCSharp** (LGPL-2.1+), **AMD FidelityFX FSR 1.0** (`Shaders/fsr1.glsl`, MIT), **CommunityToolkit.Mvvm** (MIT), and **Microsoft.Data.Sqlite** (MIT; SQLite Public Domain).
- Local `Demo` artwork files from early UI prototyping are excluded from this public repository and from release packages.
