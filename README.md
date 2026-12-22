<p align="center">
  <img src="assets/readme/banner.webp" alt="Mi Launcher" width="100%">
</p>

<p align="center">
  <a href="https://github.com/midevv13/mi-launcher/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/midevv13/mi-launcher?style=flat-square&label=release&color=7cb7ff&labelColor=1f2024"></a>
  <a href="https://github.com/midevv13/mi-launcher/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/midevv13/mi-launcher/total?style=flat-square&color=5cd3a1&labelColor=1f2024"></a>
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-a4a6ae?style=flat-square&labelColor=1f2024">
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-a4a6ae?style=flat-square&labelColor=1f2024"></a>
</p>

<p align="center">
  A small Windows launcher for the <a href="https://github.com/skuza-oss/vodka">VODKA</a> engine.<br>
  Pick your settings, press Play, and get a clear report when you stop.
</p>

<p align="center">
  <a href="https://milauncher.click"><b>Website</b></a> &nbsp;·&nbsp;
  <a href="https://milauncher.click/download/MiLauncherSetup.exe"><b>Download</b></a> &nbsp;·&nbsp;
  <a href="https://www.milauncher.click/changelogs"><b>Changelog</b></a> &nbsp;·&nbsp;
  <a href="https://github.com/midevv13/mi-launcher/issues"><b>Report a problem</b></a> &nbsp;·&nbsp;
  <b>Discord:</b> <code>mhche</code>
</p>

<br>

<p align="center"><img src="assets/readme/main.webp" alt="Mi Launcher main window: Play button, settings and the last session" width="100%"></p>

<table>
  <tr>
    <td width="50%"><img src="assets/readme/launch.webp" alt="Before you play: upscaler, frame generation, FPS on screen and NVIDIA Reflex"><p align="center"><b>Before you play</b><br><sub>DLSS or FSR, frame generation, FPS counter, Reflex</sub></p></td>
    <td width="50%"><img src="assets/readme/session.webp" alt="Session details with frame rate per minute and GPU health"><p align="center"><b>Session details</b><br><sub>Opens from the top bar: frame rate by minute, lows, VRAM, GPU health</sub></p></td>
  </tr>
  <tr>
    <td width="50%"><img src="assets/readme/playtime.webp" alt="Playtime per save slot and custom counters"><p align="center"><b>Playtime</b><br><sub>Total, per save slot, and your own counters</sub></p></td>
    <td width="50%"><img src="assets/readme/settings.webp" alt="Launcher settings"><p align="center"><b>Settings</b><br><sub>Background apps, intro videos, Discord, updates</sub></p></td>
  </tr>
</table>

## In game

The engine's performance panel and settings menu, in the same look as the launcher.

<p align="center"><img src="assets/readme/overlays.webp" alt="F10 settings menu between the small and the full F9 performance panel" width="100%"></p>

| Keys | What it does |
| --- | --- |
| <kbd>F9</kbd> | Performance panel: frame rate, frame times, lows, GPU, CPU and video memory. Press again for the full panel. |
| <kbd>F9</kbd> + <kbd>←</kbd> <kbd>↑</kbd> <kbd>→</kbd> <kbd>↓</kbd> | Move the panel to another corner. It stays there next time. |
| <kbd>F10</kbd> | Settings without leaving the game: upscaling, frame generation, detail, display, key bindings. |

The overlay ships in the engine build that comes with the launcher. Its source is at
[midevv13/vodka](https://github.com/midevv13/vodka/tree/mi-overlay) (GPL-3.0).

## Features

| Feature | What you get |
| --- | --- |
| **Launch options** | DLSS or FSR, frame generation, an on-screen FPS counter and NVIDIA Reflex, chosen right before you play |
| **Session details** | Frame rate per minute, lowest and highest, VRAM use and GPU health after every session |
| **Playtime** | Total time, time per save slot, and your own named counters |
| **Discord status** | Friends see *Playing Mi Launcher*, how long, and in game the resolution, frame rate and upscaler, with buttons to the website and GitHub. One switch in Settings turns it off |
| **Background slideshow** | The background changes picture every few seconds with a slow fade; the dots at the top pick one. It pauses while you play. The pictures come with the installer, not with this source |
| **Save backups** | Back up and restore saves, reset the story or settings, clear the shader cache. Every action asks first |
| **One-click updates** | Updates the launcher and the engine: downloads, checks the SHA-256 and restarts by itself |
| **Low memory warning** | Before Play it checks free memory and disk. Under 3 GB of memory or 8 GB of disk it says what is short and how to free it, the usual cause of stutters and freezes. Check again, play anyway or cancel |
| **Light and quick** | Opens in under a second and keeps quiet while you play: no blur effects, memory handed back. Installs per user, no admin rights, official signed libraries only |

## Get started

1. **Install.** Download [MiLauncherSetup.exe](https://milauncher.click/download/MiLauncherSetup.exe) and run it. It sets up the launcher and the engine and fetches the official graphics libraries.
2. **Choose your game folder.** Point Mi Launcher at your own copy of the game. Nothing of the game is included or downloaded.
3. **Play.** Pick resolution, frame rate and graphics options. After the session, see how it ran.

Mi Launcher updates itself. Every version, with what is new, improved and fixed and the engine it ships with, is on the [changelog page](https://www.milauncher.click/changelogs).

## Help

Questions, problems or ideas: message **mhche** on Discord (also in Settings → About, one click copies the name), or [open an issue](https://github.com/midevv13/mi-launcher/issues).

## Under the hood

`src/Launcher.cs` is a WPF window hosting WebView2. The interface is plain HTML/CSS/JS in `web/`, served from a virtual host
(`https://mi-launcher.local/`). The page and the program talk through `postMessage` (see the top of `web/app.js`).
The game is started as `vodka.exe run <game> --execute --console <series-s|series-x>` with `LARP_*` settings in the environment.

`src/Setup.cs` is the installer: a classic wizard that unpacks the launcher and VODKA, then downloads the official
Microsoft D3D12 Agility SDK, NVIDIA DLSS / Streamline and AMD FSR files and checks them against pinned SHA-256 hashes.

The launcher does not include or download any game files. You need your own copy of the game.

### Build

Needs Windows and the .NET Framework 4 compiler that ships with Windows (`csc.exe`), plus the WebView2 SDK DLLs
(`Microsoft.Web.WebView2.Core.dll`, `Microsoft.Web.WebView2.Wpf.dll`, `WebView2Loader.dll` from the
[Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) NuGet package) in a `webview2\` folder.

```powershell
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
& "$fw\csc.exe" -nologo -target:winexe -platform:x64 -optimize -win32icon:assets\mi-launcher.ico `
  -r:webview2\Microsoft.Web.WebView2.Core.dll -r:webview2\Microsoft.Web.WebView2.Wpf.dll `
  -r:$wpf\PresentationFramework.dll -r:$wpf\PresentationCore.dll -r:$wpf\WindowsBase.dll -r:System.Xaml.dll `
  -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Web.Extensions.dll -r:System.IO.Compression.dll `
  -r:System.IO.Compression.FileSystem.dll -r:System.Core.dll -r:System.dll -out:"Mi Launcher.exe" src\Launcher.cs src\Uninstall.cs
```

Put `Mi Launcher.exe`, `web\` and `webview2\` in one folder, with a `launcher-config.ini` containing `VodkaDir=<path to vodka>`
(defaults to a `vodka\` folder next to the program). Add your own `web\bg.webp` for the background picture.

## License

MIT, see [LICENSE](LICENSE). VODKA is a separate project under GPL-3.0. Inter font: SIL Open Font License (`web/fonts/Inter-LICENSE.txt`).

<sub>Screenshots use sample data. Not affiliated with any game publisher.</sub>
