<p align="center">
  <img alt="Borealis Icon" src="src/Borealis.UI.WinUI/Assets/Square150x150Logo.scale-200.png" width="140" />
  <h1 align="center">Borealis</h1>
  <p align="center">
    Animated desktop wallpapers and screensavers for Windows — built on top of <a href="https://github.com/rocksdanister/lively">Lively Wallpaper</a>.
  </p>
</p>

<p align="center">
  <a href="https://github.com/SpoiledUnknown/Borealis/releases/latest"><img alt="GitHub release" src="https://img.shields.io/github/v/release/SpoiledUnknown/Borealis?style=for-the-badge" /></a>
  <a href="https://github.com/SpoiledUnknown/Borealis/releases"><img alt="GitHub downloads" src="https://img.shields.io/github/downloads/SpoiledUnknown/Borealis/total?style=for-the-badge" /></a>
  <a href="LICENSE"><img alt="License: GPL-v3" src="https://img.shields.io/badge/License-GPLv3-blue.svg?style=for-the-badge" /></a>
</p>

## Contents
- [About & Acknowledgements](#about--acknowledgements)
- [What's New in Borealis](#whats-new-in-borealis)
- [Core Features](#core-features)
- [Installation](#installation)
- [Building from Source](#building-from-source)
- [License](#license)

---

## About & Acknowledgements

**Borealis** is a Windows desktop live-wallpaper and screensaver application based on the original **[Lively Wallpaper](https://github.com/rocksdanister/lively)** project.

Full credit and appreciation go to **[Dani John (rocksdanister)](https://github.com/rocksdanister)** for creating Lively Wallpaper and its core architecture, wallpaper engine, IPC, and WinUI 3 foundation. Borealis builds directly on that foundation with a modernized navigation layout, updated .NET runtime, rebranded assets, and a streamlined release/installer pipeline—while preserving full compatibility with existing Lively wallpapers (`LivelyInfo.json`, `LivelyProperties.json`, and themes).

---

## What's New in Borealis

### UI & Navigation Modernization
- **Unified Title Bar & Tabs**: `Library` and `Settings` now live directly beside the Borealis icon and title in a shared title bar across both windows. Removed the redundant settings gear button and three-dot overflow menu.
- **Global Search (`Ctrl + K`)**: Replaced the large title-bar search box with a compact search button that searches across wallpapers, settings pages/sections, and app actions.
- **Compact Update Popover**: Replaced the separate Updates page with an icon-only update button and compact status popover backed by GitHub Releases (`SpoiledUnknown/Borealis`, `vMajor.Minor.Patch`). Re-enabled the **Check for update** option in the system tray and removed the legacy bug-report tray entry.
- **Collapsible Settings Sidebar**: Moved Settings category navigation (`General`, `Performance`, `Wallpaper`, `Screensaver`, `System`) to a vertical left sidebar—collapsed to icons by default and smoothly expandable via the hamburger menu button.
- **Streamlined Choose Display Dialog**: Removed the expandable *Placement Method* section so **Screen**, **Span**, and **Duplicate** options are always immediately visible.
- **Settings & System Cleanups**:
  - Web browser engine configuration is locked to **WebView2** (CefSharp support removed, row kept visible and non-interactive).
  - Replaced *Join the Beta release* on the System page with **Visit Repository**.

### Platform, Branding & Packaging
- **Rebranded to Borealis**: Updated application identity, system tray, views, resources, and custom icon set (including multi-resolution tray, paused-state, WinUI, and installer icons).
- **Upgraded to .NET 11**: Updated target frameworks and NuGet dependencies while keeping `Microsoft.WindowsAppSDK` pinned to `1.7.250606001` for unpackaged `ResourceLoader` stability.
- **Automated Installer Pipeline**: Added [build-installer.ps1](installer%20config/build-installer.ps1) and updated [Script_x64.iss](installer%20config/Script_x64.iss) to build both self-contained (standalone) and framework-dependent x64 Inno Setup installers.

---

## Core Features
- **Multiple Wallpaper Types**: Video/GIF (MPV / VLC), Webpages (WebView2), Shadertoy URLs, and interactive applications/games (Unity, Godot, etc.).
- **Multi-Monitor & Screensaver Support**: Screen, Span, and Duplicate placement modes, plus Windows screensaver integration.
- **Performance Rules**: Automatically pauses playback during fullscreen apps/games, on battery power, or during remote desktop sessions.
- **Automation & Compatibility**: Command-line controls (`Borealis.Utility.Commandline`) and full backward compatibility with existing Lively wallpapers.

---

## Installation

### Install from GitHub Releases (Recommended)
1. Go to the **[Borealis Releases](https://github.com/SpoiledUnknown/Borealis/releases/latest)** page.
2. Download the x64 installer under **Assets**:
   - `borealis_setup_x64_full_v*.exe` — **Standalone** installer (includes the .NET runtime; recommended if you don't have .NET installed).
   - `borealis_setup_x64_v*.exe` — **Framework-dependent** installer (smaller download; requires .NET 11 Desktop Runtime).
3. Run the downloaded `.exe` and follow the setup wizard.

**System Requirements:** Windows 10 (version 1903 or later) / Windows 11 (x64).

---

## Building from Source

1. Install the **.NET 11 SDK**, **Windows App SDK / WinUI 3** build tools, and **Inno Setup 7** (for creating installers).
2. Build the solution (`x64`):
   ```powershell
   dotnet build src/Borealis.UI.WinUI/Borealis.UI.WinUI.csproj -c Release -p:Platform=x64
   dotnet build src/Borealis/Borealis.csproj -c Release -p:Platform=x64
   ```
3. To package the installer, run [build-installer.ps1](installer%20config/build-installer.ps1):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "installer config/build-installer.ps1"
   ```

---

## License

Borealis is licensed under the **[GNU General Public License v3.0 (GPL-v3)](LICENSE)**, in continuation of [Lively Wallpaper](https://github.com/rocksdanister/lively) by Dani John (`rocksdanister`).

## Future
I plan on improving the project further in a different direction, I am open to suggestions in any way, either create an issue, or contact me directly through my [website](https://spoiledunknown.github.io/).
