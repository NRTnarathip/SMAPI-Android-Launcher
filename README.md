<div align="center">

<img src="SMAPIGameLoader/Resources/Drawable/smapi_icon.png" width="128" alt="SMAPI icon">

# SMAPI Launcher

**Stardew Valley + SMAPI, running natively on Android — no PC required.**

[![Version](https://img.shields.io/badge/version-2.0.0-2ea44f?style=flat-square)](https://github.com/NRTnarathip/SMAPI-Android-Launcher/releases)
[![Platform](https://img.shields.io/badge/Android-9%2B%20%C2%B7%20arm64-3ddc84?style=flat-square&logo=android&logoColor=white)](https://github.com/NRTnarathip/SMAPI-Android-Launcher/wiki/How-To-Install-SMAPI)
[![.NET](https://img.shields.io/badge/.NET-9-512bd4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![License](https://img.shields.io/badge/license-GPL--3.0-blue?style=flat-square)](LICENSE)
[![Discord](https://img.shields.io/badge/Discord-SMAPI%20Thailand-5865f2?style=flat-square&logo=discord&logoColor=white)](https://discord.com/invite/ETtycvcJjr)

<a href="https://github.com/NRTnarathip/SMAPI-Android-Launcher/releases/latest">
  <img src="https://img.shields.io/badge/%E2%AC%87%EF%B8%8F%20Download%20APK-latest%20release-2ea44f?style=for-the-badge" alt="Download APK" height="44">
</a>

</div>

<br>

<p align="center">
  <img src="docs/images/home.png" width="320" alt="SMAPI Launcher home screen showing launcher, game and SMAPI status">
</p>

## About

This is an SMAPI Android Launcher that runs **Stardew Valley with SMAPI mods** directly on your device.

It clones the game you already own on the Play Store, extracts its assemblies, applies Harmony patches,
and boots a custom Mono runtime — all from a small Material 3 interface. No modified game APK, no PC,
no reinstalling the game.

> [!NOTE]
> This project only works with the **official Stardew Valley app from the Play Store**.
> Modified or pirated game builds are not supported.

## Features

| | Feature | What it does |
|:-:|---------|--------------|
| 🎮 | **One-tap launch** | Patches and launches the game with SMAPI in a single press. |
| 🧩 | **Mod Manager** | Enable/disable, sort, search and delete mods. Edit `config.json` with a built-in tree editor. |
| 📜 | **Log viewer** | Severity filters, paged view and **one-click upload to [smapi.io/log](https://smapi.io/log)**. |
| ⬇️ | **SMAPI updates** | Check, download and reinstall the latest SMAPI without uninstalling anything. |
| 🔄 | **Launcher updates** | Built-in checker tells you when a newer launcher release is available. |
| 📊 | **Status panel** | Launcher, game and SMAPI versions, build codes and install state at a glance. |
| 🎨 | **Themes** | Dark and festive Christmas palettes. |

## Requirements

- Android **9.0 (API 28)** or newer
- **64-bit** device (`arm64-v8a`) — 32-bit devices are not supported
- Stardew Valley installed from the **Play Store**

## Install

1. Download the latest APK from the [Releases page](https://github.com/NRTnarathip/SMAPI-Android-Launcher/releases/latest).
2. Install it, then open **Launcher**.
3. Tap **Download SMAPI** -> **Install** on the SMAPI card, and **Play Game**.

Full walkthrough with screenshots: **[How To Install SMAPI →](https://github.com/NRTnarathip/SMAPI-Android-Launcher/wiki/How-To-Install-SMAPI)**

## Build from source

```bat
tools.cmd dev          :: build Dev, then install to the connected device
tools.cmd build dev    :: build only
tools.cmd release      :: build Release, then install
```

Requires the .NET 9 SDK with the Android workload, Android SDK and JDK 17. The custom Mono runtime and
Harmony/MonoMod builds in `SharedLibs/` **must not** be replaced with stock or NuGet versions.

See **[docs/building.md](docs/building.md)** for prerequisites, the custom runtime setup and release packaging.

## Documentation

- [Building from source](docs/building.md)
- [ADB command bridge](docs/adb-command-bridge.md) — debug-only automation of launcher screens


## Community & credits

- 💬 **[SMAPI Thailand & Global Discord](https://discord.com/invite/ETtycvcJjr)** — support and modding chat
- Thanks to **Eky-Team** for the guides and resources on patching .NET 8 to .NET 9
- Thanks to **Pathoschild** for SMAPI, guidance and the Stardew modding community

## Star History

<a href="https://star-history.com/#NRTnarathip/SMAPI-Android-Launcher&Date">
  <img src="https://api.star-history.com/svg?repos=NRTnarathip/SMAPI-Android-Launcher&type=Date" alt="Star History Chart" width="640">
</a>

## License

[GNU General Public License v3.0](LICENSE)
