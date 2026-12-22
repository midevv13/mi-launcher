<p align="center">
  <a href="https://www.milauncher.click"><img src="assets/readme/banner.webp" alt="Mi Launcher. Pick, play, see how it ran." width="100%"></a>
</p>

<p align="center">
  <a href="https://github.com/midevv13/mi-launcher/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/midevv13/mi-launcher?style=flat-square&label=release&color=7cb7ff&labelColor=1b1c20"></a>
  <a href="https://github.com/midevv13/mi-launcher/releases"><img alt="Downloads" src="https://img.shields.io/github/downloads/midevv13/mi-launcher/total?style=flat-square&color=5cd3a1&labelColor=1b1c20"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-8b92a4?style=flat-square&labelColor=1b1c20"></a>
</p>

<p align="center">
  A small, free launcher for Windows, built around the <a href="https://github.com/skuza-oss/vodka">VODKA</a> engine.<br>
  Choose your settings, press Play, and get a clear report when you stop.
</p>

<p align="center">
  <a href="https://www.milauncher.click/download/MiLauncherSetup.exe"><b>Download for Windows</b></a> &nbsp;·&nbsp;
  <a href="https://www.milauncher.click"><b>Website</b></a> &nbsp;·&nbsp;
  <a href="https://www.milauncher.click/changelogs"><b>Changelog</b></a>
</p>

## Install

1. Run [MiLauncherSetup.exe](https://www.milauncher.click/download/MiLauncherSetup.exe) on Windows 10 or 11. No admin rights needed.
2. Choose the folder with your own copy of the game.
3. Press Play.

> [!NOTE]
> The installer is not signed, so Windows may call the publisher unknown. You can compare it with the SHA-256 at the bottom of the [website](https://www.milauncher.click).
> Mi Launcher never includes or downloads game files.

## Before you play

Upscaler, frame generation, FPS counter and NVIDIA Reflex in one window. It also warns you when memory or disk space is low, the usual cause of stutters.

<img src="assets/readme/before.webp" alt="Before you play window: upscaler, frame generation, FPS on screen and NVIDIA Reflex" width="100%">

## While you play

| Keys | What it does |
| --- | --- |
| <kbd>F9</kbd> | Shows the performance panel. Press again for the full one. |
| <kbd>F9</kbd> + arrows | Moves the panel to another corner. |
| <kbd>F10</kbd> | Opens the settings menu inside the game. |

<img src="assets/readme/overlays.webp" alt="F10 settings menu and the full F9 performance panel" width="100%">

## After you play

- **Session:** frame rate for every minute, lows, video memory and GPU health. After a crash, the code.
- **Playtime:** total, for each save slot, and your own counters.
- **Data:** back up and restore saves, reset the story or settings, clear the shader cache.

<img src="assets/readme/after.webp" alt="Session report, playtime and data panels" width="100%">

Updates install with one click, and your saves and settings stay as they are. Discord status is optional.

## Help

Message **mhche** on Discord or [open an issue](https://github.com/midevv13/mi-launcher/issues). In the launcher, **Logs** opens the folder with the file to attach.

## For developers

| Path | What it is |
| --- | --- |
| `src/Launcher.cs` | The program: a WPF window with WebView2. It starts the engine and reads its log |
| `web/` | The interface, in plain HTML, CSS and JavaScript. It talks to the program through `postMessage` |
| `src/Setup.cs` | The installer. It downloads the official Microsoft, NVIDIA and AMD libraries and checks their SHA-256 |
| `src/Uninstall.cs` | The uninstaller. It removes only Mi Launcher's own files |

The in-game panels are part of the engine build: [midevv13/vodka](https://github.com/midevv13/vodka/tree/mi-overlay), GPL-3.0.

<details>
<summary><b>Build it yourself</b></summary>

<br>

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

</details>

## License

[MIT](LICENSE). VODKA is a separate project under GPL-3.0. The Inter font is under the SIL Open Font License.

<sub>Pictures use sample data. Not affiliated with any game publisher.</sub>
