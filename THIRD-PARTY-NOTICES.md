# Reyvu — Third-Party Licenses & Build Notices

Reyvu is free and open-source software distributed under the **GNU General Public License v3.0 (GPL-3.0)** (see `LICENSE`).

This release candidate (`v1.0.0-rc.2`) bundles or links the following third-party open-source components:

---

## 1. libmpv (`libmpv-2.dll`), FFmpeg & libplacebo

- **Binary source:** `zhongfly/mpv-winbuild` release `2026-12-26-b7b815eabe` (`mpv-dev-x86_64`)
- **File:** `libmpv/win-x64/libmpv-2.dll` (`125,034,496` bytes)
- **SHA-256:** `0C16F6F99523DEB708F3D66295CC6B91E1C0475862A4D70CA9A3DFAB769C94A2`
- **Included upstream versions:**
  - **mpv:** `v0.42.0-304-gb7b815eab` (built `Dec 26 2026 12:24:39`) — **GPL-2.0-or-later** (`gpl` feature enabled; compatible with Reyvu's GPL-3.0)
  - **libplacebo:** `v7.420.0` (`v7.387.0-374-gaaafef9-dirty`) — **LGPL-2.1-or-later**
  - **FFmpeg:** `N-130939-ge14354e60` (`libavcodec 63.36.102`, `libavdevice 63.6.100`, `libavfilter 12.13.100`, `libavformat 63.24.100`, `libavutil 61.22.101`, `libswresample 7.7.100`, `libswscale 10.6.100`) — **GPL-2.0-or-later / GPL-3.0** (no `--enable-nonfree` flag present)
- **Meson / build configuration:**
  `-Ddefault_library=shared -Dprefer_static=true -Doptimization=3 -Db_lto=true -Db_lto_mode=thin -Dlibmpv=true -Dlua=enabled -Djavascript=enabled -Dlibarchive=enabled -Dlibbluray=enabled -Ddvdnav=enabled -Duchardet=enabled -Drubberband=enabled -Dlcms2=enabled -Dopenal=enabled -Dspirv-cross=enabled -Dvulkan=enabled -Dvapoursynth=enabled -Dsubrandr=enabled -Dsixel=enabled -Dgl=enabled -Degl-angle=enabled -Dlibcurl=enabled`
- **Enabled features:** `amf`, `cuda-hwaccel`, `cuda-interop`, `d3d-hwaccel`, `d3d11`, `d3d9-hwaccel`, `direct3d`, `ffmpeg`, `ffnvcodec`, `gl`, `gpl`, `lcms2`, `libass`, `libplacebo`, `luajit`, `shaderc`, `spirv-cross`, `vaapi-win32`, `vulkan`, `wasapi`, `zimg`, `zlib` (among others).
- **Upstream source & GPL-3.0 §6 compliance note:**
  - mpv: https://github.com/mpv-player/mpv (commit `b7b815eab`)
  - libplacebo: https://github.com/haasn/libplacebo (commit `aaafef9`)
  - FFmpeg: https://git.ffmpeg.org/ffmpeg.git (commit `e14354e60`)
  - Build scripts: https://github.com/zhongfly/mpv-winbuild
  - Before any public redistribution of binary packages containing `libmpv-2.dll`, corresponding upstream source archives and build scripts for the exact pinned commits must be hosted or mirrored alongside the release in accordance with GPL-3.0 Section 6.

---

## 2. LibVLC (`VideoLAN.LibVLC.Windows 3.0.24`) & LibVLCSharp (`3.10.2`)

- **License:** **LGPL-2.1-or-later**
- **Role:** Automatic fallback playback engine when `libmpv-2.dll` is unavailable or fails initialization. Dynamically linked via `libvlc/win-x64/`.
- **Source:** https://code.videolan.org/videolan/vlc (tag `3.0.24`) and https://code.videolan.org/videolan/LibVLCSharp

---

## 3. AMD FidelityFX Super Resolution 1.0 (FSR 1) GLSL Shader

- **File:** `Shaders/fsr1.glsl`
- **Copyright:** Copyright (c) 2021 Advanced Micro Devices, Inc. All rights reserved.
- **License:** **MIT License** (full notice preserved at the top of `Shaders/fsr1.glsl`).
- **Source:** https://gpuopen.com/fidelityfx-superresolution/

---

## 4. .NET Managed Libraries

- **CommunityToolkit.Mvvm `8.4.2`** — MIT License (https://github.com/CommunityToolkit/dotnet)
- **Microsoft.Data.Sqlite `10.0.16`** — MIT License (https://github.com/dotnet/efcore); bundles SQLite (Public Domain).
- **.NET 10 Runtime / WPF** — MIT License (https://github.com/dotnet/runtime, https://github.com/dotnet/wpf).
