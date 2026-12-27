<p align="center">
  <img src="docs/assets/reyvu-banner.png" alt="Reyvu — Native Windows IPTV Player" width="100%" />
</p>

<p align="center">
  <strong>Native Windows x64 IPTV player engineered for smoother FPS and sharper picture quality.</strong><br/>
  Real-time motion interpolation (MEMC), AMD FSR 1.0 upscaling, compression cleanup (deblocking), SDR → HDR conversion, <code>libmpv</code> (<code>gpu-next</code> + <code>d3d11</code>) with automatic <code>LibVLC 3.0.24</code> fallback, and Windows 11 Liquid Glass UI.
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: GPL-3.0" src="https://img.shields.io/badge/License-GPL--3.0-BDF574?style=flat-square&labelColor=15171A" /></a>
  <img alt="Platform: Windows x64" src="https://img.shields.io/badge/Platform-Windows%20x64-EDC58E?style=flat-square&labelColor=15171A" />
  <img alt="Runtime: .NET 10" src="https://img.shields.io/badge/.NET-10.0-A8ACB4?style=flat-square&labelColor=15171A" />
  <img alt="Version: v1.0.0-rc.5" src="https://img.shields.io/badge/Version-v1.0.0--rc.5-BDF574?style=flat-square&labelColor=15171A" />
  <img alt="Engine: libmpv + LibVLC" src="https://img.shields.io/badge/Engine-libmpv%20%2B%20LibVLC-38BDF8?style=flat-square&labelColor=15171A" />
  <img alt="Languages: 5" src="https://img.shields.io/badge/Languages-TR%20%7C%20EN%20%7C%20DE%20%7C%20ES%20%7C%20FR-EDC58E?style=flat-square&labelColor=15171A" />
</p>

<p align="center">
  <a href="https://github.com/furkaneroglu/reyvu/releases/tag/v1.0.0-rc.5"><strong>⬇ Download v1.0.0-rc.5 Installer (.exe) &amp; Portable ZIP</strong></a> ·
  <a href="https://github.com/furkaneroglu/reyvu/releases">All Releases</a>
</p>

---

> **Türkçe özet:** **Reyvu**, Windows x64 için tamamen native (Electron/WebView olmadan) geliştirilen ücretsiz ve açık kaynak IPTV oynatıcısıdır. Düşük FPS ve sıkıştırılmış IPTV yayınlarını **daha akıcı ve daha net** izlemek için **gerçek zamanlı FPS artırıcı (MEMC ara kare üretimi)**, **AMD FSR 1.0 çözünürlük yükseltme**, **FFmpeg `deblock` sıkıştırma izi temizleme** ve **SDR → HDR dönüşümünü** 4 bağımsız anahtarla sunar. **v1.0.0-rc.5** ile **kalıcı `gpu-shader-cache`**, **`display-resample-vdrop`**, **kesirli monitör Hz takibi (`199,999 Hz` / `143,997 Hz`)**, **büyütülmüş VOD önbelleği (`30 sn` / `128 MiB`)** ve **otomatik A/V senkron koruması** eklendi. [Kurulum ve ZIP indir](https://github.com/furkaneroglu/reyvu/releases/tag/v1.0.0-rc.5) · [Kullanım](Reyvu/KULLANIM.md) · [Geliştirme](docs/GELISTIRME.md) · [v1.0.0-rc.5 Raporu](docs/Reyvu-1.0-RC5.md) · [Lisans Bildirimleri](THIRD-PARTY-NOTICES.md) · [v2 Mobil Yol Haritası](docs/ROADMAP-V2-MOBIL.md).

## Video Quality & FPS Enhancement Engine

Reyvu exposes **four strictly independent switches (16 combinations)** powered by `libmpv` (`gpu-next` + `d3d11`, `libplacebo v7.420.0`). Enabling one enhancement never silently turns on another.

| Enhancement | What it does | Smart safeguards |
|---|---|---|
| **⚡ Auto Frame Rate / FPS Boost (MEMC · Experimental)** | Generates real motion-compensated intermediate frames (`libplacebo` gather interpolation) on 15–30 FPS broadcasts to match your monitor's live refresh rate (tested up to `200 Hz` and `144 Hz`). | Tracks monitor changes live (`display-fps-override`), flushes stale frames on channel switch & seek, and steps quality down (`High → Balanced → Fast → Temporary Pause`) under sustained GPU load while preserving your saved setting. *Off by default; brief blending can occur on hard scene cuts due to upstream `libplacebo v7.420.0`.* |
| **🔍 Resolution Upscaling (AMD FSR 1.0)** | Sharpens edges and boosts perceived clarity on SD/720p streams via MIT-licensed `Shaders/fsr1.glsl` (EASU + light RCAS). | Guarded by `//!WHEN OUTPUT.w LUMA.w > OUTPUT.h LUMA.h > *` so it activates only when genuine upscaling is needed. |
| **🧼 Compression Cleanup (FFmpeg Deblock)** | Reduces blocky artifacts and low-bitrate IPTV compression noise in real time (`lavfi deblock`) without changing resolution. | Independent of upscaling and banding reduction (`deband=no`). |
| **🌈 SDR → HDR Conversion** | Maps SDR streams to HDR using `libplacebo` inverse tone mapping (`bt.2446a` + `pq` + `target-colorspace-hint`) on compatible Windows HDR displays. | Separates *"Display does not support HDR"* from *"HDR is turned off in Windows"*. Passes native **HDR10 / HLG** content through untouched — never double-converts. |

### Quick Setup (`4 → 12`) & Per-Content-Type Profiles
- On first launch, a single-screen **Quick Video Setup** modal introduces all 4 enhancements with one toggle each and copies your choices into **12 independent SQLite settings** (`Live TV`, `Movies`, and `Series`).
- Subsequent edits inside the player settings popup apply **only to the active content type** and persist across restarts.
- Unavailable switches remain visible with a clear localized reason distinguishing **hardware/OS blocks** (`display_hdr_unsupported`, `windows_hdr_disabled`, `engine_unsupported`, missing shader) from **temporary load pauses**.

### Automatic Dual-Engine Fallback
- **`libmpv` (`gpu-next` + `d3d11`)** is the default engine (~`68 ms` median local channel switch across 50 consecutive switches in test suite).
- If `libmpv-2.dll` is missing or fails initialization, Reyvu **automatically falls back to `LibVLC 3.0.24`** (`LibVLCSharp 3.10.2`) and safely disables unsupported enhancement controls with a clear explanation.

## Windows 11 Liquid Glass UI & Experience

- **100% Native WPF/XAML (`net10.0-windows`, `win-x64`):** No Electron, WebView, or browser wrapper.
- **Liquid Glass Chrome:** Custom 48px title bar (`WS_SYSMENU` fixed), switchable **Acrylic / Mica / Solid** backdrop, dynamic page ambient aura, and native WPF **`Viewport3D`** poster showcase.
- **Single-Window Architecture:** In-window details view, episode selector, source dialog, settings, shortcuts, and Quick Setup overlays — zero popup window clutter.
- **Relevance Search with Series Visibility:** Expanded M3U (`1. Sezon 2. Bölüm`, `S01B02`, `Episode`, series group detection) and Xtream (array & object-keyed JSON) parsing, episode-title indexing, relevance ranking, balanced first-page quotas across Live/Movies/Series, and always-visible kind filter chips.
- **Standardized Covers, Separate Genre Panel & IMDb Ratings:** Uniform `2:3` / `16:9` aspect framing with `Fant` scaling, zero decoder upscaling, `<80×64` low-res rejection, and blurred-letterbox framing (`LetterboxBlur`). Dedicated full-width **Genres** panel separated from **Sort** (`Top IMDb` included), gold IMDb badges from real Xtream/M3U metadata, and a persistent **Last Sync / Sync Now** card in the bottom rail.
- **Live FPS / Telemetry HUD (`I`) & Active Enhancement Badges:** Toggle a crisp single-line telemetry bar (engine, codec, `hwdec`, resolution, live FPS → monitor Hz, drops/delays, A/V sync, active filters) from the keyboard or player settings popup — works over fullscreen video too. Active header pills show only enabled/paused filters (`FSR 1`, `DEBLOCK`, `SDR→HDR`, `HDR`, `MEMC · Hz`).
- **In-Window Mini-Player / PiP (`P`):** Dock playback to the bottom-right corner (`296–384 × 210–286 DIP`) while browsing tabs or viewing details; double-click, press `P` / `Esc`, or click Expand to return seamlessly.
- **Virtualized EPG Timeline Guide (`G`):** Proportional 3-hour (6 × 30 min) schedule grid with a live Now line, Turkish-aware channel & program search, *"With guide only"* filter, `±2h` shifting, direct channel tuning, and honest *"No schedule data"* rows when no real EPG exists.
- **Adaptive Layout & Player Bar:** Collapsible Material 3 navigation rail (auto-compacts at `≤1150 DIP`), compact **44px** player control bar, scrollable enhancement settings popup with active content-type badge, click-to-point + mouse-wheel volume control, and **true borderless fullscreen** with 3-second inactivity auto-hide.
- **5 Languages (Live Switcher):** Turkish, English, German, Spanish, and French — auto-detects Windows UI language on first launch and persists in SQLite.

## IPTV Core, Scale & Recovery

- **Sources:** Local & remote **M3U / M3U8** (with automatic `/series/` & `SxxExx` season/episode grouping) and **Xtream Codes** (`live`, `vod`, `series`, episodes) with streaming JSON parsing and gzip/deflate support.
- **XMLTV EPG:** Local (`.xml`, `.xmltv`, `.gz`, `.xml.gz`) and HTTP(S) feeds with auto-discovery (`x-tvg-url`, `url-tvg`, Xtream `xmltv.php`), background XXE-safe streaming XML parsing, channel-key filtering for 50+ MB guides, Now/Next bars, and 24h schedule panel.
- **Scale & Search:** Virtualized channel list tested with **50,000 channels** (`~170 ms` load, `~20 ms` Turkish-aware `İ`/`I`/`ı` diacritic-insensitive search) and LRU async logo/poster caching.
- **Stream Recovery:** Bounded exponential backoff reconnect, **half-open TCP freeze detection**, manual retry button, and clean cancellation on channel switch, pause, or VOD end.
- **Local Privacy:** Favorites, history, and enhancement preferences are stored locally in SQLite (`%LOCALAPPDATA%\Reyvu\reyvu.db`). Saved sources are encrypted with **Windows DPAPI (`CurrentUser`)** (`source.dat`). Credentials are redacted from status/error messages.

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+K` or `/` | Focus search (Turkish-aware) |
| `Space` | Play / Pause |
| `F` or Double-click | Toggle true fullscreen |
| `P` | Toggle in-window Mini-Player (PiP) |
| `G` | Open virtualized EPG timeline guide |
| `I` | Toggle live FPS / telemetry HUD |
| `M` / Mouse Wheel | Mute / Adjust volume ±5% |
| `←` / `→` | Seek ±10s (Movies / Series) |
| `↑` / `↓` | Switch live channel (stays in fullscreen) |
| `Backspace` | Return to previous live channel |
| `Esc` | Close popup/modal / Exit fullscreen / Stop player / Go Home |

## Tested Hardware & Transparency

- **Verified on:** Windows 11 Pro (`26300`), `NVIDIA GeForce RTX 3060 12 GB` (driver `32.0.16.2140`), `2560×1440 @ 200 Hz` (HDR enabled, 10 bpc) and `2560×1440 @ 144 Hz` (Windows HDR off, 8 bpc).
- **Test results (`v1.0.0-rc.5`):** Debug/Release build `0 warnings, 0 errors`, **111/111** xUnit tests, WPF Smoke **`164/164 PASS`** (`LibMpv`, `50/50` median `75 ms`, `SHADER_CACHE_FILES=93`, `199,999 Hz` / `143,997 Hz`, `avsync -0,05 ms`) and **`146/146 PASS`** (`LibVlc` fallback, `50/50` median `1023 ms`). *(The 30-minute `libmpv` soak test `PASS` — `1800 s`, zero stalls — was executed on `v1.0.0-rc.2`.)*
- **Not yet physically tested:** AMD / Intel GPUs, 60/75/120 Hz monitors, SDR-only displays without HDR capability, physical OS `%125/%150` DPI scaling, and third-party live IPTV networks. Full details: [docs/Reyvu-1.0-RC5.md](docs/Reyvu-1.0-RC5.md).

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
dotnet publish Reyvu -c Release -r win-x64 --self-contained true -o release\Reyvu-v1.0-RC5

# Build Inno Setup installer (Inno Setup 6/7)
iscc installer\Reyvu.iss
```

To force the fallback engine during testing, set `$env:REYVU_ENGINE = "libvlc"` before launching `Reyvu.exe`. To pre-enable experimental MEMC during testing before Quick Setup completes, set `$env:REYVU_MOTION = "1"`.

See [docs/ROADMAP-V2-MOBIL.md](docs/ROADMAP-V2-MOBIL.md) for the Android & iOS v2.0 roadmap and [docs/GELISTIRME.md](docs/GELISTIRME.md) for isolated Smoke/Soak test instructions.

## Disclaimer & Privacy

- Reyvu is a media player only. It does **not** include, host, sell, or endorse any IPTV subscriptions, streams, or third-party playlists.
- Users are solely responsible for ensuring they have legal rights to any media sources they add.
- No telemetry or remote analytics are sent anywhere.

## License

- **Reyvu** is licensed under the **[GNU General Public License v3.0](LICENSE)**.
- Third-party components retain their own licenses — see **[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)** for full details, pinned commits, and build flags:
  - **`libmpv` / `FFmpeg` / `libplacebo`** (`zhongfly/mpv-winbuild 2026-12-26-b7b815eabe`) — GPL-2.0+ / LGPL-2.1+ (no `--enable-nonfree`)
  - **`LibVLC 3.0.24` / `LibVLCSharp 3.10.2`** — LGPL-2.1+
  - **AMD FidelityFX FSR 1.0** (`Shaders/fsr1.glsl`) — MIT License
  - **CommunityToolkit.Mvvm / Microsoft.Data.Sqlite / .NET 10** — MIT License (SQLite: Public Domain)
- Local `Demo` artwork files from early UI prototyping are excluded from this repository and from release packages.
