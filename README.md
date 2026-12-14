# Mi Launcher

A small Windows launcher for the [VODKA](https://github.com/skuza-oss/vodka) engine: pick your settings, press Play, see how it ran.

Website and installer: **https://milauncher.click**

## Features

- **Launch options** before Play: DLSS or FSR, frame generation, FPS counter on screen, NVIDIA Reflex
- **Session details**: frame rate per minute, lowest and highest, VRAM, GPU health
- **Playtime**: total, per save slot, and custom named counters
- **Game data**: back up and load saves, reset story or settings, clear the shader cache (every action asks first)
- **One-click updates**: the launcher checks `update.json` on the website, downloads the package, verifies its SHA-256 and restarts
- Opens in under a second, installs per user without admin rights

## How it works

`src/Launcher.cs` is a WPF window hosting WebView2. The interface is plain HTML/CSS/JS in `web/`, served from a virtual host
(`https://mi-launcher.local/`). The page and the program talk through `postMessage` (see the top of `web/app.js`).
The game is started as `vodka.exe run <game> --execute --console <series-s|series-x>` with `LARP_*` settings in the environment.

`src/Setup.cs` is the installer: a classic wizard that unpacks the launcher and VODKA, then downloads the official
Microsoft D3D12 Agility SDK, NVIDIA DLSS / Streamline and AMD FSR files and checks them against pinned SHA-256 hashes.

The launcher does not include or download any game files. You need your own copy of the game.

## Build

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
  -r:System.IO.Compression.FileSystem.dll -r:System.Core.dll -r:System.dll -out:"Mi Launcher.exe" src\Launcher.cs
```

Put `Mi Launcher.exe`, `web\` and `webview2\` in one folder, with a `launcher-config.ini` containing `VodkaDir=<path to vodka>`
(defaults to a `vodka\` folder next to the program). Add your own `web\bg.webp` for the background picture.

## License

MIT, see [LICENSE](LICENSE). VODKA is a separate project under GPL-3.0. Inter font: SIL Open Font License (`web/fonts/Inter-LICENSE.txt`).

Not affiliated with any game publisher.
