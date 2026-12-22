// Mi Launcher.exe: the whole launcher in one program. A native window shows web\index.html (WebView2);
// this file starts the game with the VODKA engine, watches the session, reads its summary and looks
// after the game data. It runs no script and no PowerShell, and it never changes a game file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

[assembly: AssemblyTitle("Mi Launcher")]
[assembly: AssemblyProduct("Mi Launcher")]
[assembly: AssemblyDescription("Mi Launcher")]
[assembly: AssemblyCompany("Mi Launcher")]
[assembly: AssemblyCopyright("Mi Launcher")]
[assembly: AssemblyFileVersion("1.4.2.0")]
[assembly: AssemblyVersion("1.4.2.0")]

static class Program {
    public static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;

    [STAThread]
    static void Main(string[] args) {
        // dates and numbers are written and read the same way whatever region Windows is set to
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length > 0 && args[0].Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) { Uninstall.Run(); return; }
        // the WebView2 libraries live in webview2\ beside the program
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => {
            string p = Path.Combine(Base, "webview2", new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Updater.CleanUp();
        Task.Run(() => Uninstall.ReplaceOld(Base));
        Run();
    }

    // problems that do not stop the launcher are kept in launcher-errors.log beside its settings
    public static string ErrorLog;
    public static void Note(Exception e) {
        try {
            if (ErrorLog == null) return;
            if (File.Exists(ErrorLog) && new FileInfo(ErrorLog).Length > 200000) File.Delete(ErrorLog);
            File.AppendAllText(ErrorLog, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + e + "\r\n");
        } catch { }
    }

    static void Run() {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (s, e) => {
            Note(e.Exception);
            MessageBox.Show(e.Exception.Message, Launcher.AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        app.Run(new Launcher());
    }
}

sealed class Launcher : Window {
    public const string AppName = "Mi Launcher";
    const string GameExeName = "game_scarlett_master.exe";
    static readonly string[] BgNames = { "DiscordPTB", "Discord", "Spotify", "Telegram", "chrome", "msedge", "steamwebhelper", "EpicGamesLauncher" };
    static readonly Dictionary<string, string[]> Allowed = new Dictionary<string, string[]> {
        { "Res", new[] { "1280x720", "1920x1080", "2560x1440" } },
        { "Fps", new[] { "30", "40", "60", "120", "1000" } },
        { "Console", new[] { "series-s", "series-x" } },
        { "Upscaler", new[] { "dlss", "fsr", "off" } },
        { "FrameGen", new[] { "off", "2x", "3x", "4x" } },
        { "Overlay", new[] { "off", "mini", "full" } },
        { "Reflex", new[] { "off", "on", "boost" } },
    };

    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly string vodkaDir, vodkaData, vodkaCache, vodkaExe, vodkaLog, appIcon, setDir, setFile;
    readonly string titleDir, savesDir, gameIni, backupDir;
    readonly Dictionary<string, object> choice;
    readonly WebView2 wv = new WebView2();
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    string gameDir = "";
    Process proc;
    DateTime started;
    const string BuiltInDiscordAppId = "1583891357586559170";   // the Discord application named "Mi Launcher" (Developer Portal → Application ID)
    string DiscordAppId;
    bool lowered;
    Playtime play;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

    public Launcher() {
        string b = Program.Base;
        // An installed copy has launcher-config.ini beside it (written by Setup) naming VODKA's folders.
        // Older installs wrote launcher-config.ps1 with the same names; it is only read as text, never run.
        var cfg = ReadConfig(Path.Combine(b, "launcher-config.ini"));
        if (cfg.Count == 0) cfg = ReadConfig(Path.Combine(b, "launcher-config.ps1"));
        vodkaDir = Get(cfg, "VodkaDir") ?? Path.Combine(b, "vodka");
        vodkaData = Get(cfg, "VodkaData") ?? Path.Combine(vodkaDir, "data");
        vodkaCache = Get(cfg, "VodkaCache") ?? Path.Combine(vodkaDir, "cache");
        vodkaExe = Path.Combine(vodkaDir, "vodka.exe");
        vodkaLog = Path.Combine(vodkaDir, @"logs\play.log");
        Updater.EngineDir = vodkaDir;
        DiscordAppId = Get(cfg, "DiscordAppId") ?? BuiltInDiscordAppId;
        appIcon = Get(cfg, "AppIcon");
        if (appIcon == null || !File.Exists(appIcon)) appIcon = Path.Combine(b, "mi-launcher.ico");
        setDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Launcher");
        string testDir = Environment.GetEnvironmentVariable("MIL_SETTINGS_DIR");   // used only to check builds
        if (!string.IsNullOrEmpty(testDir)) setDir = testDir;
        Program.ErrorLog = Path.Combine(setDir, "launcher-errors.log");
        setFile = Path.Combine(setDir, "launcher-settings.json");
        titleDir = Path.Combine(vodkaData, "7952987A");
        savesDir = Path.Combine(titleDir, "saves");
        gameIni = Path.Combine(titleDir, "settings.ini");
        backupDir = PickBackupDir(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Mi Launcher\Backups"), Path.Combine(setDir, "Backups"));

        choice = ReadSettings();
        play = Playtime.Load(Path.Combine(setDir, "playtime.json"));
        // the game folder is chosen in Mi Launcher; an older config or the launcher's own folder also work
        foreach (var d in new[] { choice["GameDir"] as string, Get(cfg, "GameDir"), b.TrimEnd('\\') })
            if (IsGameDir(d)) { gameDir = d; break; }

        Title = AppName; Width = 1180; Height = 800; MinWidth = 960; MinHeight = 680;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = (Brush)new BrushConverter().ConvertFromString("#121621");
        try { Icon = BitmapFrame.Create(new Uri(appIcon)); } catch { }
        SourceInitialized += (s, e) => { int v = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref v, 4); };

        CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(b, "webview2"));
        wv.CreationProperties = new CoreWebView2CreationProperties {
            UserDataFolder = Path.Combine(setDir, "webview"),
            // local page only: no SmartScreen URL check or other online features
            AdditionalBrowserArguments = "--disable-features=msSmartScreenProtection,msEdgeUpdate,msWebOOUI,msPdfOOUI --disable-background-networking --disable-component-update --disable-extensions --disable-sync --disable-default-apps --no-first-run",
        };
        wv.DefaultBackgroundColor = System.Drawing.ColorTranslator.FromHtml("#121621");
        Content = wv;
        wv.CoreWebView2InitializationCompleted += OnWebReady;
        wv.WebMessageReceived += (s, e) => { try { OnMessage(json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson)); } catch (Exception ex) { Program.Note(ex); } };
        Loaded += async (s, e) => { try { await wv.EnsureCoreWebView2Async(); } catch { } };
        Closing += OnClosing;
        timer.Tick += OnTick;
        SetBgPriority(ProcessPriorityClass.Normal);
    }

    // ------------------------------------------------------------------ settings and config
    static Dictionary<string, string> ReadConfig(string path) {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path)) return d;
        foreach (var line in File.ReadAllLines(path)) {
            var m = Regex.Match(line, @"^\s*\$(\w+)\s*=\s*'((?:[^']|'')*)'\s*$");
            if (m.Success) d[m.Groups[1].Value] = m.Groups[2].Value.Replace("''", "'");
            else { m = Regex.Match(line, @"^\s*(\w+)\s*=(.*)$"); if (m.Success) d[m.Groups[1].Value] = m.Groups[2].Value.Trim(); }
        }
        return d;
    }
    static string Get(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) && v.Length > 0 ? v : null; }

    Dictionary<string, object> ReadSettings() {
        var s = new Dictionary<string, object> {
            { "Res", "1920x1080" }, { "Fps", "60" }, { "Console", "series-s" }, { "LowBg", true }, { "SkipIntro", true }, { "GameDir", "" },
            { "Upscaler", "dlss" }, { "FrameGen", "2x" }, { "Overlay", "off" }, { "Reflex", "on" }, { "AskBefore", true }, { "Discord", true },
        };
        try {
            var j = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(setFile));
            foreach (var k in s.Keys.ToList()) if (j.ContainsKey(k) && j[k] != null) s[k] = j[k];
        } catch { }
        return s;
    }
    void SaveSettings() {
        try { Directory.CreateDirectory(setDir); File.WriteAllText(setFile, json.Serialize(choice), new UTF8Encoding(false)); } catch { }
    }
    static bool IsGameDir(string d) { return !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, GameExeName)); }
    static bool Flag(object o) { return o is bool && (bool)o; }

    // ------------------------------------------------------------------ talking to the page
    void Send(Dictionary<string, object> msg) {
        if (wv.CoreWebView2 != null) wv.CoreWebView2.PostWebMessageAsJson(json.Serialize(msg));
    }
    void SetState(string eyebrow, string headline, string lead, string tone) {
        Send(new Dictionary<string, object> { { "type", "state" }, { "kind", "other" }, { "eyebrow", eyebrow }, { "headline", headline }, { "lead", lead }, { "tone", tone } });
    }
    void SendBusy(bool busy) {
        Send(new Dictionary<string, object> { { "type", "busy" }, { "busy", busy } });
        UpdateDiscord();
        // while the game runs the page needs almost nothing: let WebView2 give memory back
        try { if (wv.CoreWebView2 != null) wv.CoreWebView2.MemoryUsageTargetLevel = busy ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal; } catch { }
    }
    void SendGame() { Send(new Dictionary<string, object> { { "type", "game" }, { "game", IsGameDir(gameDir) }, { "gameDir", gameDir } }); }

    void OnWebReady(object sender, CoreWebView2InitializationCompletedEventArgs e) {
        if (!e.IsSuccess) {
            MessageBox.Show("The Microsoft Edge WebView2 Runtime is needed to show Mi Launcher.\n\n" + e.InitializationException.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            Close(); return;
        }
        var c = wv.CoreWebView2;
        c.Settings.AreDevToolsEnabled = false;
        c.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
        c.Settings.AreDefaultContextMenusEnabled = false;
        c.Settings.IsStatusBarEnabled = false;
        c.Settings.IsZoomControlEnabled = false;
        c.Settings.AreBrowserAcceleratorKeysEnabled = false;
        c.SetVirtualHostNameToFolderMapping("mi-launcher.local", Path.Combine(Program.Base, "web"), CoreWebView2HostResourceAccessKind.DenyCors);
        // the page stays inside Mi Launcher: no other sites, no new windows
        c.NavigationStarting += (s, a) => { if (!a.Uri.StartsWith("https://mi-launcher.local/")) a.Cancel = true; };
        c.NewWindowRequested += (s, a) => a.Handled = true;
        string shot = Environment.GetEnvironmentVariable("MIL_SHOT");
        if (!string.IsNullOrEmpty(shot)) c.NavigationCompleted += async (s, a) => {
            await Task.Delay(1500);
            string js = Environment.GetEnvironmentVariable("MIL_SHOT_JS");
            if (!string.IsNullOrEmpty(js)) { await c.ExecuteScriptAsync(js); await Task.Delay(1200); }
            using (var f = File.Create(shot)) await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
            Close();
        };
        c.Navigate("https://mi-launcher.local/index.html");
    }

    void OnMessage(Dictionary<string, object> m) {
        string cmd = m.ContainsKey("cmd") ? m["cmd"] as string : null;
        switch (cmd) {
            case "ready":
                Send(new Dictionary<string, object> {
                    { "type", "init" },
                    { "settings", new Dictionary<string, object> { { "Res", choice["Res"] }, { "Fps", choice["Fps"] }, { "Console", choice["Console"] },
                        { "Upscaler", choice["Upscaler"] }, { "FrameGen", choice["FrameGen"] }, { "Overlay", choice["Overlay"] }, { "Reflex", choice["Reflex"] }, { "AskBefore", Flag(choice["AskBefore"]) }, { "Discord", Flag(choice["Discord"]) } } },
                    { "game", IsGameDir(gameDir) }, { "gameDir", gameDir }, { "engine", File.Exists(vodkaExe) },
                    { "version", Assembly.GetExecutingAssembly().GetName().Version.ToString(3) },
                });
                Task.Run(() => Updater.Check()).ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion && t.Result != null) Dispatcher.Invoke(() => Send(t.Result)); });
                if (proc == null) FollowRunningGame();
                UpdateLastGame();
                SendPlaytime(null, null);
                UpdateDiscord();
                // warm up once in the background (disk, log parser) so the first Session or Data opens at once
                { string log = vodkaLog, saves = savesDir, cache = vodkaCache;
                  Task.Run(() => { try { Summary.Data(log); Summary.Text(log); int n; long bytes; DirInfo(saves, out n, out bytes); DirInfo(cache, out n, out bytes); } catch { } }); }
                if (proc == null && Process.GetProcessesByName("vodka").Length > 0) SetState("Already running", "The game is already open.", "Close it before starting a new session from here.", "warn");
                break;
            case "set": {
                string k = m.ContainsKey("key") ? Convert.ToString(m["key"]) : "";
                object raw = m.ContainsKey("value") ? m["value"] : null;
                if (proc != null) break;
                if (Allowed.ContainsKey(k) && Allowed[k].Contains(Convert.ToString(raw))) { choice[k] = Convert.ToString(raw); SaveSettings(); }
                else if ((k == "LowBg" || k == "SkipIntro" || k == "AskBefore" || k == "Discord") && raw is bool) { choice[k] = raw; SaveSettings(); if (k == "Discord") UpdateDiscord(); }
                break;
            }
            case "settings":
                Send(new Dictionary<string, object> {
                    { "type", "settings" }, { "busy", proc != null },
                    { "settings", new Dictionary<string, object> { { "LowBg", Flag(choice["LowBg"]) }, { "SkipIntro", Flag(choice["SkipIntro"]) }, { "AskBefore", Flag(choice["AskBefore"]) } } },
                    { "version", Assembly.GetExecutingAssembly().GetName().Version.ToString(3) },
                    { "engineVersion", Updater.EngineVersion().Major > 0 || Updater.EngineVersion().Minor > 0 ? Updater.EngineVersion().ToString(Updater.EngineVersion().Revision > 0 ? 4 : 3) : "" },
                });
                break;
            case "checkupdate":
                Task.Run(() => Updater.Check()).ContinueWith(t => Dispatcher.Invoke(() =>
                    Send(t.Result ?? new Dictionary<string, object> { { "type", "update" }, { "state", Updater.Reached ? "none" : "offline" } })));
                break;
            case "update":
                if (proc != null) { Send(new Dictionary<string, object> { { "type", "update" }, { "state", "error" }, { "note", "Close the game first." } }); break; }
                Send(new Dictionary<string, object> { { "type", "update" }, { "state", "working" } });
                Task.Run(() => { Updater.Check(); return Updater.Install(); }).ContinueWith(t => Dispatcher.Invoke(() => {
                    if (t.Result == null) { Process.Start(new ProcessStartInfo { FileName = Path.Combine(Program.Base, "Mi Launcher.exe"), UseShellExecute = false, WorkingDirectory = Program.Base }); Close(); }
                    else Send(new Dictionary<string, object> { { "type", "update" }, { "state", "error" }, { "note", t.Result } });
                }));
                break;
            case "link": {
                // only these addresses open, in the default browser
                string to = m.ContainsKey("to") ? Convert.ToString(m["to"]) : "";
                string url = to == "website" ? "https://milauncher.click" : to == "vodka" ? "https://github.com/skuza-oss/vodka" : null;
                if (to == "changelogs") {
                    // the full changelog on the website, at one version when it is a plain version number
                    string v = m.ContainsKey("v") ? Convert.ToString(m["v"]) : "";
                    url = "https://www.milauncher.click/changelogs" + (System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d+(\.\d+){2,3}$") ? "#v" + v : "");
                }
                if (url != null) Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
                break;
            }
            case "play": {
                // short on memory or disk: say so first, the player can still go ahead
                bool force = m.ContainsKey("force") && Flag(m["force"]);
                var low = force ? null : LowResources();
                if (low != null && low.Count > 0) Send(new Dictionary<string, object> { { "type", "lowres" }, { "items", low } });
                else StartGame();
                break;
            }
            case "playtime": SendPlaytime("", "ok"); break;
            case "playop": PlayOp(m); break;
            case "pickgame": if (proc == null) SelectGameDir(); break;
            case "details": {
                string log = vodkaLog;
                Task.Run(() => new object[] { Summary.Data(log), Summary.Text(log) }).ContinueWith(t => {
                    var r = t.Status == TaskStatus.RanToCompletion ? t.Result : new object[] { null, "" };
                    Send(new Dictionary<string, object> { { "type", "details" }, { "data", r[0] }, { "text", r[1] } });
                }, TaskScheduler.FromCurrentSynchronizationContext());
                break;
            }
            case "logs": { string d = Path.GetDirectoryName(vodkaLog); if (Directory.Exists(d)) OpenFolder(d); break; }
            case "saves": { string d = Directory.Exists(savesDir) ? savesDir : vodkaData; if (Directory.Exists(d)) OpenFolder(d); break; }
            case "data": SendData("", "ok"); break;
            case "dataop": DataOp(m.ContainsKey("op") ? Convert.ToString(m["op"]) : ""); break;
        }
    }

    static void OpenFolder(string d) { Process.Start(new ProcessStartInfo { FileName = d, UseShellExecute = true }); }

    // The summary is read in the background so the window never waits for it.
    void UpdateLastGame() {
        string log = vodkaLog;
        Task.Run(() => Summary.Data(log)).ContinueWith(t => {
            Send(new Dictionary<string, object> { { "type", "session" }, { "data", t.Status == TaskStatus.RanToCompletion ? t.Result : null } });
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    // ------------------------------------------------------------------ starting and watching the game
    static void SetBgPriority(ProcessPriorityClass cls) {
        foreach (var n in BgNames)
            foreach (var p in Process.GetProcessesByName(n)) { try { p.PriorityClass = cls; } catch { } finally { p.Dispose(); } }
    }

    // ------------------------------------------------------------------ memory and disk check before Play
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    class MemStatus { public uint dwLength = (uint)Marshal.SizeOf(typeof(MemStatus)); public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] static extern bool GlobalMemoryStatusEx([In, Out] MemStatus m);
    const double MinFreeRamGB = 3, MinFreeDiskGB = 8;     // below these the engine throttles shader work and stops writing its cache
    List<object> LowResources() {
        var list = new List<object>();
        try {
            var ms = new MemStatus();
            if (GlobalMemoryStatusEx(ms)) {
                double free = ms.ullAvailPhys / 1073741824.0, total = ms.ullTotalPhys / 1073741824.0;
                if (free < MinFreeRamGB) list.Add(new Dictionary<string, object> { { "kind", "ram" },
                    { "title", string.Format(CultureInfo.InvariantCulture, "Memory: {0:0.0} GB free of {1:0} GB", free, total) },
                    { "text", "Close browsers, other launchers and apps you don't need. The game wants at least 3 GB free." } });
            }
        } catch { }
        var roots = new List<string>();
        foreach (var d in new[] { vodkaCache, vodkaData, Environment.GetFolderPath(Environment.SpecialFolder.Windows) }) {
            try { string r = Path.GetPathRoot(Path.GetFullPath(d)); if (!string.IsNullOrEmpty(r) && !roots.Contains(r, StringComparer.OrdinalIgnoreCase)) roots.Add(r); } catch { }
        }
        foreach (var r in roots) {
            try {
                var di = new DriveInfo(r); if (!di.IsReady) continue;
                double free = di.AvailableFreeSpace / 1073741824.0;
                if (free < MinFreeDiskGB) list.Add(new Dictionary<string, object> { { "kind", "disk" },
                    { "title", string.Format(CultureInfo.InvariantCulture, "Disk {0} {1:0.0} GB free", r.TrimEnd('\\'), free) },
                    { "text", "The engine keeps its cache and Windows its page file here. Free at least 15 GB: empty Downloads and the Recycle Bin, remove what you don't use." } });
            } catch { }
        }
        return list;
    }

    void StartGame() {
        if (!File.Exists(vodkaExe)) { SetState("Engine missing", "Something is missing.", "The engine is not in " + vodkaDir + ". Reinstall Mi Launcher.", "err"); return; }
        if (!IsGameDir(gameDir)) { SelectGameDir(); if (!IsGameDir(gameDir)) return; }
        if (Process.GetProcessesByName("vodka").Length > 0) { SetState("Already running", "The game is already open.", "Close it before starting a new session.", "warn"); return; }
        if (dataBusy) { SetState("One moment", "Data is being changed.", "Wait for the operation in Data to finish, then press Play.", "warn"); return; }
        SaveSettings();

        var psi = new ProcessStartInfo {
            FileName = vodkaExe,
            Arguments = "run \"" + Path.Combine(gameDir, GameExeName) + "\" --execute --console " + choice["Console"] + (Flag(choice["SkipIntro"]) ? " -- -skipToIIS" : ""),
            WorkingDirectory = vodkaDir,
            UseShellExecute = false,
        };
        // only these LARP_ switches reach the game: cache and saves in their own folders
        foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToList())
            psi.EnvironmentVariables.Remove(k);
        psi.EnvironmentVariables["LARP_DATA_DIR"] = vodkaData;
        psi.EnvironmentVariables["LARP_CACHE_DIR"] = vodkaCache;
        psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(vodkaDir, "dlss");
        psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = Path.Combine(vodkaDir, "streamline");
        psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(vodkaDir, "fsr");
        psi.EnvironmentVariables["LARP_RESOLUTION"] = Convert.ToString(choice["Res"]);
        psi.EnvironmentVariables["LARP_FRAME_RATE"] = Convert.ToString(choice["Fps"]);
        // launch options from the pop-up before Play
        string up = Convert.ToString(choice["Upscaler"]), fg = Convert.ToString(choice["FrameGen"]);
        psi.EnvironmentVariables["LARP_UPSCALER"] = up;
        if (up == "off") fg = "off";                       // frame generation needs DLSS or FSR
        if (up == "fsr" && fg != "off") fg = "2x";         // FSR makes one picture per frame
        psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = fg;
        if (fg != "off") psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = up;
        psi.EnvironmentVariables["LARP_PERF_OVERLAY"] = Convert.ToString(choice["Overlay"]);
        psi.EnvironmentVariables["LARP_REFLEX"] = Convert.ToString(choice["Reflex"]);

        try {
            Directory.CreateDirectory(Path.GetDirectoryName(vodkaLog));
            Directory.CreateDirectory(vodkaData); Directory.CreateDirectory(vodkaCache);
            lowered = Flag(choice["LowBg"]);
            if (lowered) SetBgPriority(ProcessPriorityClass.Idle);
            proc = Engine.Start(psi, vodkaLog);
        } catch (Exception ex) {
            proc = null; Program.Note(ex);
            if (lowered) SetBgPriority(ProcessPriorityClass.Normal);
            SetState("Could not start", "The game did not start.", ex.Message, "err");
            return;
        }
        started = DateTime.Now;
        SendBusy(true);
        SetState("Playing", "Have fun.", "The first start after an update compiles shaders. Wait for the counter at the top of the game window.", "live");
        timer.Start();
    }

    // The game can outlive this window, and the engine can start itself again: pick up the one that runs.
    bool FollowRunningGame() {
        var p = Engine.Running(vodkaExe);
        if (p == null) return false;
        proc = p;
        try { started = p.StartTime; } catch { started = DateTime.Now; }
        SendBusy(true);
        SetState("Playing", "Have fun.", "The game is running.", "live");
        timer.Start();
        return true;
    }

    void OnTick(object sender, EventArgs e) {
        if (proc == null) return;
        if (proc.HasExited) {
            int code = 0; try { code = proc.ExitCode; } catch { }
            proc.Dispose(); proc = null;
            var again = Engine.Running(vodkaExe);     // the engine started itself again: same session
            if (again != null) { proc = again; return; }
            timer.Stop();
            if (lowered) SetBgPriority(ProcessPriorityClass.Normal);
            play.Record(started, DateTime.Now, savesDir);
            SendBusy(false);
            SendPlaytime(null, null);
            // the engine ends with 0 after a normal exit, with anything else after a crash
            if (code == 0) SetState("Session ended", "Welcome back.", "Your summary is below.", "ok");
            else SetState("The game crashed", "The game closed by itself.", "Code 0x" + code.ToString("X8") + ". The log is kept until the next Play: open it with Logs.", "err");
            UpdateLastGame();
            return;
        }
        var el = DateTime.Now - started;
        Send(new Dictionary<string, object> { { "type", "clock" }, { "text", string.Format("{0:00}:{1:00}", Math.Floor(el.TotalMinutes), el.Seconds) } });
    }

    void SelectGameDir() {
        using (var d = new System.Windows.Forms.FolderBrowserDialog {
            Description = "Select the folder of your copy of the game (the one that contains " + GameExeName + ").",
            ShowNewFolderButton = false, SelectedPath = gameDir,
        }) {
            if (d.ShowDialog(new Win32Owner(new WindowInteropHelper(this).Handle)) != System.Windows.Forms.DialogResult.OK) return;
            if (!IsGameDir(d.SelectedPath)) {
                MessageBox.Show(this, GameExeName + " was not found in:\n\n" + d.SelectedPath + "\n\nSelect the folder of your copy of the game.", AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            gameDir = d.SelectedPath; choice["GameDir"] = gameDir; SaveSettings();
            SendGame();
        }
    }
    sealed class Win32Owner : System.Windows.Forms.IWin32Window { public Win32Owner(IntPtr h) { Handle = h; } public IntPtr Handle { get; private set; } }

    // ------------------------------------------------------------------ game data: back up, load, reset
    // Every change first makes a backup in Documents\Mi Launcher\Backups, so nothing is ever lost.
    static void DirInfo(string d, out int files, out long bytes) {
        files = 0; bytes = 0;
        if (!Directory.Exists(d)) return;
        try { foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories)) { files++; bytes += f.Length; } } catch { }
    }
    // Documents first; if Windows does not let us write there (folder protection, broken OneDrive), next to the launcher's data
    static string PickBackupDir(string docs, string fallback) {
        try {
            Directory.CreateDirectory(docs);
            string t = Path.Combine(docs, ".write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(t, ""); File.Delete(t);
            return docs;
        } catch { }
        try { Directory.CreateDirectory(fallback); } catch { }
        return fallback;
    }
    bool GameOpen() { return proc != null || Process.GetProcessesByName("vodka").Length > 0; }
    bool dataBusy;
    void SendData(string note, string tone) {
        // folder sizes are read off the window's thread: a big shader cache no longer freezes the launcher
        bool busy = GameOpen(); string saves = savesDir, cache = vodkaCache, backups = backupDir, ini = gameIni;
        Task.Run(() => {
            int sf, cf; long sb, cb;
            DirInfo(saves, out sf, out sb); DirInfo(cache, out cf, out cb);
            FileInfo last = null; int count = 0;
            try { var all = new DirectoryInfo(backups).GetFiles("saves-*.zip"); count = all.Length; last = all.OrderByDescending(f => f.LastWriteTime).FirstOrDefault(); } catch { }
            return new Dictionary<string, object> {
                { "type", "data" }, { "saves", sf }, { "savesBytes", sb }, { "cacheBytes", cb }, { "settings", File.Exists(ini) },
                { "lastBackup", last != null ? last.LastWriteTime.ToString("dd/MM HH:mm") : "" },
                { "backups", count }, { "backupDir", backups },
                { "busy", busy }, { "note", note }, { "tone", tone },
            };
        }).ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) Send(t.Result); }, TaskScheduler.FromCurrentSynchronizationContext());
    }
    static string Stamp() { return DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture); }
    // Backups hold 7952987A/saves/..., the layout VODKA's own launcher looks for:
    // once extracted, the folder can be picked there under Saves. Backups made
    // before 1.4.1 hold only what is inside saves; UnpackSaves reads both.
    const string BackupRoot = "7952987A/saves/";
    static readonly Regex SaveEntry = new Regex(@"^(7952987A/saves/)?[0-9A-Fa-f]{16}/[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}/[^/]+/", RegexOptions.IgnoreCase);
    static void PackSaves(string saves, string zip) {
        string root = Path.GetFullPath(saves).TrimEnd('\\') + "\\";
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) {
            foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                z.CreateEntryFromFile(f, BackupRoot + f.Substring(root.Length).Replace('\\', '/'), CompressionLevel.Optimal);
            foreach (var d in Directory.GetDirectories(root, "*", SearchOption.AllDirectories))
                if (!Directory.EnumerateFileSystemEntries(d).Any()) z.CreateEntry(BackupRoot + d.Substring(root.Length).Replace('\\', '/') + "/");
        }
    }
    // Unpacks into tmp and returns the folder in it that takes the place of saves.
    static string UnpackSaves(string zip, string tmp) {
        ZipFile.ExtractToDirectory(zip, tmp);
        string inner = Path.Combine(tmp, "7952987A", "saves");
        return Directory.Exists(inner) ? inner : tmp;
    }
    string BackupSaves(string why) {
        int n; long b; DirInfo(savesDir, out n, out b);
        if (n == 0) return null;
        Directory.CreateDirectory(backupDir);
        string zip = Path.Combine(backupDir, "saves-" + Stamp() + "-" + why + ".zip");
        // written under another name and checked first: a file in Backups is always a complete one
        string part = zip + ".part";
        try {
            PackSaves(savesDir, part);
            using (var z = ZipFile.OpenRead(part))
                if (z.Entries.Count(x => x.Name.Length > 0) < n) throw new IOException("the backup is not complete.");
            File.Move(part, zip);
        } catch { try { File.Delete(part); } catch { } throw; }
        return zip;
    }
    void DataOp(string op) {
        if (op == "openbackups") { try { Directory.CreateDirectory(backupDir); OpenFolder(backupDir); } catch (Exception ex) { SendData("Could not open the folder: " + ex.Message, "err"); } return; }
        if (dataBusy) return;
        if (GameOpen()) { SendData("Close the game first.", "warn"); return; }
        try {
            int n; long b;
            switch (op) {
                case "backup": {
                    dataBusy = true;
                    Task.Run(() => BackupSaves("manual")).ContinueWith(t => {
                        dataBusy = false;
                        if (t.IsFaulted) SendData("Backup failed: " + t.Exception.GetBaseException().Message, "err");
                        else if (t.Result != null) SendData("Backup done: " + Path.GetFileName(t.Result), "ok");
                        else SendData("There are no saves to back up yet. Play first, then try again.", "warn");
                    }, TaskScheduler.FromCurrentSynchronizationContext());
                    break;
                }
                case "load": {
                    var d = new Microsoft.Win32.OpenFileDialog { Title = "Load saves", Filter = "Save backup (*.zip)|*.zip" };
                    if (Directory.Exists(backupDir)) d.InitialDirectory = backupDir;
                    if (d.ShowDialog(this) != true) return;
                    using (var z = ZipFile.OpenRead(d.FileName)) {
                        bool any = z.Entries.Any(x => x.Name.Length > 0);
                        bool bad = z.Entries.Any(x => Regex.IsMatch(x.FullName, @"(^|[\\/])\.\.([\\/]|$)") || Regex.IsMatch(x.FullName, @"^[\\/]") || x.FullName.Contains(":"));
                        // a backup holds <profile>/<title>/..., at the top or under 7952987A/saves
                        any = any && z.Entries.Any(x => SaveEntry.IsMatch(x.FullName.Replace('\\', '/')));
                        if (!any || bad) { SendData("That .zip holds no saves. Choose one made with Back up saves. Nothing was changed.", "err"); return; }
                    }
                    if (MessageBox.Show(this, "Load the saves from:\n" + Path.GetFileName(d.FileName) + "\n\nYour current saves are backed up first, then replaced.", AppName, MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
                    string was = BackupSaves("before-load");
                    // unpacked next to the saves, then swapped: if anything fails the current saves stay
                    Directory.CreateDirectory(titleDir);
                    string id = Guid.NewGuid().ToString("N").Substring(0, 8), from, tmp = Path.Combine(titleDir, "load-" + id), old = Path.Combine(titleDir, "old-" + id);
                    try { from = UnpackSaves(d.FileName, tmp); } catch { try { Directory.Delete(tmp, true); } catch { } throw; }
                    bool had = Directory.Exists(savesDir);
                    if (had) Directory.Move(savesDir, old);
                    try { Directory.Move(from, savesDir); } catch { if (had) Directory.Move(old, savesDir); throw; }
                    if (from != tmp) try { Directory.Delete(tmp, true); } catch { }
                    if (had) try { Directory.Delete(old, true); } catch { }
                    SendData(was != null ? "Saves loaded. The previous ones are in Backups." : "Saves loaded.", "ok");
                    break;
                }
                case "resetstory": {
                    DirInfo(savesDir, out n, out b);
                    if (n == 0) { SendData("There is no story progress to reset.", "warn"); return; }
                    string z = BackupSaves("before-reset");
                    if (z == null || !File.Exists(z)) throw new IOException("The backup could not be made, so nothing was removed.");
                    Directory.Delete(savesDir, true);
                    SendData("Story reset. Backup: " + Path.GetFileName(z) + ".", "ok");
                    break;
                }
                case "resetsettings":
                    if (!File.Exists(gameIni)) { SendData("In-game settings are already at their defaults.", "warn"); return; }
                    Directory.CreateDirectory(backupDir);
                    File.Copy(gameIni, Path.Combine(backupDir, "settings-" + Stamp() + ".ini"));
                    File.Delete(gameIni);
                    SendData("In-game settings reset. The old file is in Backups.", "ok");
                    break;
                case "clearcache": {
                    DirInfo(vodkaCache, out n, out b);
                    if (n == 0) { SendData("The shader cache is already empty.", "warn"); return; }
                    // several GB: off the window's thread
                    dataBusy = true; string cache = vodkaCache;
                    Task.Run(() => {
                        var dir = new DirectoryInfo(cache);
                        foreach (var f in dir.GetFiles()) { f.Attributes = FileAttributes.Normal; f.Delete(); }
                        foreach (var sd in dir.GetDirectories()) sd.Delete(true);
                    }).ContinueWith(t => {
                        dataBusy = false;
                        if (t.IsFaulted) SendData("The cache was not fully cleared: " + t.Exception.GetBaseException().Message, "err");
                        else SendData("Shader cache cleared. The next start will take longer.", "ok");
                    }, TaskScheduler.FromCurrentSynchronizationContext());
                    break;
                }
            }
        } catch (Exception ex) { SendData("Could not finish: " + ex.Message, "err"); }
    }

    // ------------------------------------------------------------------ playtime
    void SendPlaytime(string note, string tone) {
        var d = play.ToMessage(proc != null ? (double?)(DateTime.Now - started).TotalSeconds : null);
        d["type"] = "playtime"; d["open"] = note != null; d["note"] = note ?? ""; d["tone"] = tone ?? "ok";
        Send(d);
    }
    void PlayOp(Dictionary<string, object> m) {
        string op = m.ContainsKey("op") ? Convert.ToString(m["op"]) : "";
        string id = m.ContainsKey("id") ? Convert.ToString(m["id"]) : "";
        string name = m.ContainsKey("name") ? Convert.ToString(m["name"]).Trim() : "";
        if (name.Length > 40) name = name.Substring(0, 40);
        string note;
        switch (op) {
            case "new": note = play.AddTracker(name); break;
            case "use": note = play.UseTracker(id); break;
            case "rename": note = play.RenameTracker(id, name); break;
            case "reset": note = play.ResetTracker(id); break;
            case "delete": note = play.DeleteTracker(id); break;
            case "adjust": {
                double h; note = double.TryParse(Convert.ToString(m.ContainsKey("hours") ? m["hours"] : ""), NumberStyles.Float, CultureInfo.InvariantCulture, out h)
                    ? play.AdjustTracker(id, h) : "Enter a number of hours.";
                break;
            }
            default: return;
        }
        play.Save();
        SendPlaytime(note, note.StartsWith("!") ? "warn" : "ok");
    }

    // ------------------------------------------------------------------ closing
    // ------------------------------------------------------------------ Discord: "Playing Mi Launcher" with two buttons
    readonly DateTime opened = DateTime.UtcNow;
    void UpdateDiscord() {
        if (string.IsNullOrEmpty(DiscordAppId) || !Flag(choice["Discord"])) { DiscordRpc.Set(DiscordAppId, null); return; }
        bool playing = proc != null;
        string res = Convert.ToString(choice["Res"]); res = res.EndsWith("x720") ? "720p" : res.EndsWith("x1440") ? "1440p" : "1080p";
        string up = Convert.ToString(choice["Upscaler"]); up = up == "dlss" ? "DLSS" : up == "fsr" ? "FSR" : "";
        string fg = Convert.ToString(choice["FrameGen"]); if (fg != "off" && up != "") up += " " + fg;
        var start = playing ? started.ToUniversalTime() : opened;
        DiscordRpc.Set(DiscordAppId, new Dictionary<string, object> {
            { "details", playing ? "In game" : "In the launcher" },
            { "state", playing ? res + " · " + (Convert.ToString(choice["Fps"]) == "1000" ? "Unlimited" : choice["Fps"]) + " fps" + (up != "" ? " · " + up : "") : "Getting ready to play" },
            { "timestamps", new Dictionary<string, object> { { "start", (long)(start - new DateTime(1970, 1, 1)).TotalSeconds } } },
            { "assets", new Dictionary<string, object> { { "large_image", "https://www.milauncher.click/assets/logo.png" }, { "large_text", "Mi Launcher" } } },
            { "buttons", new object[] {
                new Dictionary<string, object> { { "label", "Website" }, { "url", "https://www.milauncher.click" } },
                new Dictionary<string, object> { { "label", "GitHub" }, { "url", "https://github.com/midevv13/mi-launcher" } } } },
        });
    }

    void OnClosing(object sender, System.ComponentModel.CancelEventArgs e) {
        if (proc != null && !proc.HasExited) {
            if (MessageBox.Show(this, "The game is still running. Close Mi Launcher anyway? The game keeps running. To count this session in Playtime, open Mi Launcher again before you quit the game.", AppName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { e.Cancel = true; return; }
        }
        timer.Stop();
        if (lowered) SetBgPriority(ProcessPriorityClass.Normal);
        wv.Dispose();
    }
}

// Starts VODKA with its output going straight to the log file. The game never depends on this window: with a
// pipe, closing the launcher would break the engine's output and could end the game.
static class Engine {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo { public int cb; public string res, desktop, title; public int x, y, w, h, cw, ch, fill, flags; public short show, cbRes2; public IntPtr res2, hIn, hOut, hErr; }
    [StructLayout(LayoutKind.Sequential)] struct ProcInfo { public IntPtr hProcess, hThread; public int pid, tid; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref StartupInfo si, out ProcInfo pi);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    public static Process Start(ProcessStartInfo psi, string log) {
        var env = new StringBuilder();
        foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().OrderBy(k => k, StringComparer.OrdinalIgnoreCase)) env.Append(k).Append('=').Append(psi.EnvironmentVariables[k]).Append('\0');
        env.Append('\0');
        IntPtr block = Marshal.StringToHGlobalUni(env.ToString());
        try {
            using (var f = new FileStream(log, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Inheritable)) {
                IntPtr h = f.SafeFileHandle.DangerousGetHandle();
                var si = new StartupInfo { flags = 0x100, hOut = h, hErr = h };      // STARTF_USESTDHANDLES
                si.cb = Marshal.SizeOf(typeof(StartupInfo));
                ProcInfo pi;
                if (!CreateProcessW(psi.FileName, new StringBuilder("\"" + psi.FileName + "\" " + psi.Arguments), IntPtr.Zero, IntPtr.Zero, true, 0x08000400, block, psi.WorkingDirectory, ref si, out pi))   // no window, Unicode environment
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                try { var p = Process.GetProcessById(pi.pid); var keep = p.Handle; return p; }      // the open handle keeps the exit code readable
                finally { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
            }
        } finally { Marshal.FreeHGlobal(block); }
    }
    public static Process Running(string exe) {
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))) {
            try { if (!p.HasExited && string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) { var keep = p.Handle; return p; } } catch { }
            p.Dispose();
        }
        return null;
    }
}

// Summary of the last session, read from VODKA's logs\play.log.
static class Summary {
    sealed class Info {
        public DateTime Written; public double Minutes; public List<int> Fps = new List<int>();
        public int? VramUsed, VramBudget; public int Errors; public bool Crash;
    }

    static Info Read(string logPath) {
        if (!File.Exists(logPath)) return null;
        string[] lines;
        using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(fs, Encoding.UTF8)) lines = r.ReadToEnd().Split('\n');
        var info = new Info { Written = File.GetLastWriteTime(logPath) };
        var stamps = new List<DateTime>();
        var perMin = new SortedDictionary<string, List<double>>(StringComparer.Ordinal);
        var ansi = new Regex(@"\x1b\[[0-9;]*m");
        var fpsRe = new Regex(@"larp_gpu::host: ([\d.]+) fps, .* (\d+) draws/frame");
        var memRe = new Regex(@"card_mb=(\d+) budget_mb=(\d+)");
        var stampRe = new Regex(@"^\d{4}-\d\d-\d\dT");
        foreach (var raw in lines) {
            string l = ansi.Replace(raw.TrimEnd('\r'), "");
            if (stampRe.IsMatch(l) && l.Length >= 19) {
                DateTime t; if (DateTime.TryParse(l.Substring(0, 19), CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) stamps.Add(t);
            }
            var m = fpsRe.Match(l);
            // only frames of real play: the shader-compiling screen draws a handful of objects
            if (m.Success && int.Parse(m.Groups[2].Value) > 1000 && l.Length >= 16) {
                string k = l.Substring(0, 16);     // date and minute, so a session across midnight stays in order
                List<double> list; if (!perMin.TryGetValue(k, out list)) perMin[k] = list = new List<double>();
                list.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            }
            m = memRe.Match(l);
            if (m.Success) { int used = int.Parse(m.Groups[1].Value); if (info.VramUsed == null || used > info.VramUsed) { info.VramUsed = used; info.VramBudget = int.Parse(m.Groups[2].Value); } }
            if (l.Contains(" ERROR ")) info.Errors++;
            if (l.Contains("device removed") || l.Contains("host GPU failure")) info.Crash = true;
        }
        if (stamps.Count > 0) info.Minutes = Math.Round((stamps[stamps.Count - 1] - stamps[0]).TotalMinutes, 1);
        foreach (var kv in perMin) info.Fps.Add((int)Math.Round(kv.Value.Average()));
        return info;
    }

    public static Dictionary<string, object> Data(string logPath) {
        var i = Read(logPath);
        if (i == null) return null;
        bool any = i.Fps.Count > 0;
        return new Dictionary<string, object> {
            { "Log", "play.log" }, { "Ended", i.Written.ToString("dd/MM HH:mm") }, { "Minutes", i.Minutes }, { "PlayMinutes", i.Fps.Count },
            { "FpsAvg", any ? (object)(int)Math.Round(i.Fps.Average()) : null }, { "FpsMin", any ? (object)i.Fps.Min() : null }, { "FpsMax", any ? (object)i.Fps.Max() : null },
            { "FpsList", i.Fps },
            { "VramUsedGB", i.VramUsed.HasValue ? (object)Math.Round(i.VramUsed.Value / 1024.0, 1) : null },
            { "VramBudGB", i.VramBudget.HasValue ? (object)Math.Round(i.VramBudget.Value / 1024.0, 1) : null },
            { "Errors", i.Errors }, { "Failed", i.Errors }, { "NoRoom", 0 }, { "Resets", 0 }, { "GpuCrash", i.Crash },
        };
    }

    public static string Text(string logPath) {
        var i = Read(logPath);
        if (i == null) return "No session log found yet.";
        var sb = new StringBuilder();
        sb.AppendLine("=============== MI LAUNCHER - LAST SESSION ===============");
        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Length:             {0} minutes ({1} of them playing)", i.Minutes, i.Fps.Count));
        if (i.Fps.Count > 0) {
            sb.AppendLine(string.Format("Real fps:           average {0}, lowest {1}, highest {2}  (without generated frames)", (int)Math.Round(i.Fps.Average()), i.Fps.Min(), i.Fps.Max()));
            sb.AppendLine("fps minute by minute: " + string.Join(" ", i.Fps));
        } else sb.AppendLine("No playing minutes yet (only the shader-compiling screen).");
        if (i.VramUsed.HasValue) sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "Peak VRAM:          {0:N1} / {1:N1} GB", i.VramUsed.Value / 1024.0, i.VramBudget.Value / 1024.0));
        sb.AppendLine("Errors:             " + i.Errors);
        if (i.Crash) sb.AppendLine("WARNING: the GPU froze during this session (device removed).");
        sb.Append("========================================================");
        return sb.ToString();
    }
}

// Playtime kept by Mi Launcher in %LOCALAPPDATA%\Launcher\playtime.json: the total, time per save slot
// (the slot the game wrote during a session gets that session) and custom counters the player names.
sealed class Playtime {
    string file;
    public double Total;
    public int Sessions;
    public string Since = "";
    public Dictionary<string, double> Saves = new Dictionary<string, double>();
    public Dictionary<string, string> SaveSeen = new Dictionary<string, string>();
    public List<Dictionary<string, object>> Trackers = new List<Dictionary<string, object>>();
    static readonly JavaScriptSerializer J = new JavaScriptSerializer();

    static Playtime Read(string path) {
        var p = new Playtime();
        var d = J.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        p.Total = Convert.ToDouble(d["Total"], CultureInfo.InvariantCulture);
        p.Sessions = Convert.ToInt32(d["Sessions"]);
        p.Since = Convert.ToString(d["Since"]);
        foreach (var kv in (Dictionary<string, object>)d["Saves"]) p.Saves[kv.Key] = Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture);
        if (d.ContainsKey("SaveSeen")) foreach (var kv in (Dictionary<string, object>)d["SaveSeen"]) p.SaveSeen[kv.Key] = Convert.ToString(kv.Value);
        foreach (var t in (System.Collections.ArrayList)d["Trackers"]) p.Trackers.Add((Dictionary<string, object>)t);
        return p;
    }
    // A file that cannot be read is set aside, never overwritten; the copy from the save before takes its place.
    public static Playtime Load(string path) {
        Playtime p = null;
        if (File.Exists(path)) {
            try { p = Read(path); }
            catch (Exception e) { Program.Note(e); try { File.Copy(path, path + ".damaged-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)); } catch { } }
        }
        if (p == null && File.Exists(path + ".bak")) try { p = Read(path + ".bak"); } catch (Exception e) { Program.Note(e); }
        if (p == null) p = new Playtime();
        p.file = path;
        if (p.Since == "") p.Since = DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        return p;
    }
    // When a slot was last played. Kept with the year since 1.4.2; older entries are day and month in the
    // format of the PC's region, and mean the last time that day came round.
    public static DateTime Seen(string t) {
        DateTime d;
        if (DateTime.TryParseExact(t, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
        var m = Regex.Match(t ?? "", @"^(\d{1,2})\D+(\d{1,2})\D+(\d{1,2})\D+(\d{1,2})$");
        if (m.Success) for (int y = DateTime.Now.Year; y > DateTime.Now.Year - 5; y--)
            if (DateTime.TryParseExact(string.Format("{0:0000}-{1:00}-{2:00} {3:00}:{4:00}", y, int.Parse(m.Groups[2].Value), int.Parse(m.Groups[1].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value)),
                "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && d <= DateTime.Now.AddDays(1)) return d;
        return DateTime.MinValue;
    }
    DateTime SeenSlot(string slot) { string t; return SaveSeen.TryGetValue(slot, out t) ? Seen(t) : DateTime.MinValue; }
    public void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp = file + ".tmp";
            File.WriteAllText(tmp, J.Serialize(new Dictionary<string, object> {
                { "Total", Total }, { "Sessions", Sessions }, { "Since", Since }, { "Saves", Saves }, { "SaveSeen", SaveSeen }, { "Trackers", Trackers } }), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(tmp, file, file + ".bak"); else File.Move(tmp, file);
        } catch (Exception e) { Program.Note(e); }
    }

    // Story save slots are the SARCnnnn containers; the one written during the session gets the time.
    public void Record(DateTime start, DateTime end, string savesDir) {
        double sec = Math.Max(0, (end - start).TotalSeconds);
        if (sec < 5) return;
        Total += sec; Sessions++;
        string slot = null; DateTime newest = start.AddSeconds(-5);
        try {
            if (Directory.Exists(savesDir))
                foreach (var d in Directory.EnumerateDirectories(savesDir, "SARC*", SearchOption.AllDirectories)) {
                    string key = Path.GetFileName(d).Split('~')[0];
                    if (!Regex.IsMatch(key, @"^SARC\d+$")) continue;
                    foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)) {
                        var t = File.GetLastWriteTime(f);
                        if (t > newest) { newest = t; slot = key; }
                    }
                }
        } catch { }
        if (slot != null) {
            double v; Saves.TryGetValue(slot, out v); Saves[slot] = v + sec;
            SaveSeen[slot] = end.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
        foreach (var t in Trackers) if (t["Active"] is bool && (bool)t["Active"]) t["Sec"] = Convert.ToDouble(t["Sec"], CultureInfo.InvariantCulture) + sec;
        Save();
    }

    Dictionary<string, object> Find(string id) { return Trackers.FirstOrDefault(t => Convert.ToString(t["Id"]) == id); }
    public string AddTracker(string name) {
        if (name.Length == 0) return "!Give the counter a name.";
        if (Trackers.Count >= 12) return "!You can keep up to 12 counters.";
        foreach (var t in Trackers) t["Active"] = false;
        Trackers.Add(new Dictionary<string, object> { { "Id", Guid.NewGuid().ToString("N").Substring(0, 8) }, { "Name", name }, { "Sec", 0.0 }, { "Active", true }, { "Created", DateTime.Now.ToString("dd/MM/yyyy") } });
        return "Counter “" + name + "” created and counting.";
    }
    public string UseTracker(string id) {
        var x = Find(id); if (x == null) return "!Counter not found.";
        bool was = x["Active"] is bool && (bool)x["Active"];
        foreach (var t in Trackers) t["Active"] = false;
        x["Active"] = !was;
        return was ? "Paused “" + x["Name"] + "”." : "“" + x["Name"] + "” now counts your sessions.";
    }
    public string RenameTracker(string id, string name) {
        var x = Find(id); if (x == null) return "!Counter not found.";
        if (name.Length == 0) return "!Give the counter a name.";
        x["Name"] = name; return "Renamed.";
    }
    public string ResetTracker(string id) { var x = Find(id); if (x == null) return "!Counter not found."; x["Sec"] = 0.0; return "“" + x["Name"] + "” set to zero."; }
    public string DeleteTracker(string id) { var x = Find(id); if (x == null) return "!Counter not found."; Trackers.Remove(x); return "Counter removed."; }
    public string AdjustTracker(string id, double hours) {
        var x = Find(id); if (x == null) return "!Counter not found.";
        if (hours < 0 || hours > 100000) return "!Enter between 0 and 100000 hours.";
        x["Sec"] = hours * 3600; return "“" + x["Name"] + "” set to " + hours.ToString("0.##", CultureInfo.InvariantCulture) + " h.";
    }

    public Dictionary<string, object> ToMessage(double? liveSec) {
        double live = liveSec ?? 0;
        var saves = Saves.OrderByDescending(kv => SeenSlot(kv.Key))
            .Select(kv => (object)new Dictionary<string, object> {
                { "Slot", kv.Key }, { "Sec", kv.Value }, { "Last", SeenSlot(kv.Key) > DateTime.MinValue ? SeenSlot(kv.Key).ToString("dd/MM HH:mm", CultureInfo.InvariantCulture) : "" } }).ToList();
        var trackers = Trackers.Select(t => (object)new Dictionary<string, object> {
            { "Id", t["Id"] }, { "Name", t["Name"] }, { "Active", t["Active"] is bool && (bool)t["Active"] },
            { "Sec", Convert.ToDouble(t["Sec"], CultureInfo.InvariantCulture) + ((t["Active"] is bool && (bool)t["Active"]) ? live : 0) },
            { "Created", t.ContainsKey("Created") ? t["Created"] : "" } }).ToList();
        return new Dictionary<string, object> {
            { "total", Total + live }, { "sessions", Sessions }, { "since", Since }, { "live", liveSec.HasValue },
            { "saves", saves }, { "trackers", trackers },
        };
    }
}

// Updates: the site lists the newest version in update.json. The package is a zip of Mi Launcher.exe and web\,
// checked against the SHA-256 in update.json. A running program cannot be overwritten but can be renamed,
// so the old files become *.old, the new ones go in place, the launcher restarts and the next start removes *.old.
// update.json can also name an engine package (VODKA built from source: vodka.exe, shader-replace\, LICENSE,
// SOURCE.txt), with its own SHA-256. It replaces only those files in the engine folder: the graphics libraries,
// logs, settings, saves and shader cache stay. Launchers before 1.3.3 ignore the "engine" entry.
static class Updater {
    // the site's own domain first; the Vercel address stays as a fallback and is where packages are kept,
    // because launchers 1.2.0 accept packages only from there
    static readonly string[] Sites = { "https://www.milauncher.click/", "https://mi-launcher.vercel.app/" };
    static Dictionary<string, object> info, engine;
    public static string EngineDir;   // set by the launcher window
    public static bool Reached;       // the last check got an answer from the site

    static System.Net.WebClient Client() {
        System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
        var w = new System.Net.WebClient(); w.Headers["User-Agent"] = "MiLauncher"; w.Headers["Cache-Control"] = "no-cache";
        return w;
    }
    static bool OurSite(string url) { return Sites.Any(x => url.StartsWith(x)) || url.StartsWith("https://milauncher.click/"); }

    // the engine version, from the first line of SOURCE.txt ("VODKA v0.7.6 ...", or "VODKA v0.8.1.1" for a
    // build with Mi Launcher's own changes); 0.0.0 when it cannot be read
    public static Version EngineVersion() {
        try {
            var m = Regex.Match(File.ReadLines(Path.Combine(EngineDir, "SOURCE.txt")).First(), @"VODKA v(\d+\.\d+\.\d+(?:\.\d+)?)");
            if (m.Success) return new Version(m.Groups[1].Value);
        } catch { }
        return new Version(0, 0, 0);
    }

    public static Dictionary<string, object> Check() {
        try {
            Reached = false;
            if (Environment.GetEnvironmentVariable("MIL_NO_UPDATE") == "1") return null;
            string test = Environment.GetEnvironmentVariable("MIL_UPDATE_URL"), text = null;
            foreach (var url in test != null ? new[] { test } : Sites.Select(x => x + "update.json").ToArray()) {
                try { using (var w = Client()) text = w.DownloadString(url + "?t=" + DateTime.Now.Ticks); break; } catch { }
            }
            if (text == null) return null;
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);
            var latest = new Version(Convert.ToString(d["version"]));
            info = null; engine = null; Reached = true;
            string zip = Convert.ToString(d["url"]);
            if (latest > Assembly.GetExecutingAssembly().GetName().Version && (OurSite(zip) || test != null)) info = d;
            var e = d.ContainsKey("engine") ? d["engine"] as Dictionary<string, object> : null;
            if (e != null && EngineDir != null && File.Exists(Path.Combine(EngineDir, "vodka.exe"))
                && new Version(Convert.ToString(e["version"])) > EngineVersion() && (OurSite(Convert.ToString(e["url"])) || test != null)) engine = e;
            if (info == null && engine == null) return null;
            var r = new Dictionary<string, object> { { "type", "update" }, { "state", "available" },
                { "version", (info != null ? latest : Assembly.GetExecutingAssembly().GetName().Version).ToString(3) },
                { "launcher", info != null },
                { "notes", info != null && d.ContainsKey("notes") ? Convert.ToString(d["notes"]) : "" } };
            if (engine != null) {
                r["engine"] = Convert.ToString(engine["version"]);
                if (info == null) r["notes"] = engine.ContainsKey("notes") ? Convert.ToString(engine["notes"]) : "";
            }
            return r;
        } catch { return null; }
    }

    static string Fetch(Dictionary<string, object> what, string tmp, Func<string, bool> allowed, string[] required) {
        string pkg = tmp + ".zip";
        try {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            using (var w = Client()) w.DownloadFile(Convert.ToString(what["url"]), pkg);
            string sum; using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(pkg))
                sum = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            if (sum != Convert.ToString(what["sha256"]).ToLowerInvariant()) return "The download did not match. Try again later.";
            using (var z = ZipFile.OpenRead(pkg)) {
                foreach (var e in z.Entries) {
                    string n = e.FullName.Replace('\\', '/');
                    if (n.Contains("..") || n.StartsWith("/") || n.Contains(":") || !allowed(n)) return "The update package is not valid.";
                }
                z.ExtractToDirectory(tmp);
            }
            foreach (var r in required) if (!File.Exists(Path.Combine(tmp, r)) && !Directory.Exists(Path.Combine(tmp, r))) return "The update package is not valid.";
            return null;
        } catch (Exception ex) { return "Could not download the update: " + ex.Message; }
        finally { try { File.Delete(pkg); } catch { } }
    }

    // returns null when done, otherwise the reason it stopped (nothing is changed then)
    public static string Install() {
        if (info == null && engine == null) return "No update found.";
        if (engine != null) {
            string err = InstallEngine();
            if (err != null) return err;
            engine = null;
        }
        return info == null ? null : InstallLauncher();
    }

    static string InstallEngine() {
        if (Process.GetProcessesByName("vodka").Length > 0) return "Close the game first.";
        string tmp = Path.Combine(EngineDir, "update.tmp");   // same drive as the engine, so folders can be moved
        string err = Fetch(engine, tmp, n => n == "vodka.exe" || n == "LICENSE" || n == "SOURCE.txt" || n.StartsWith("shader-replace/"),
            new[] { "vodka.exe", "SOURCE.txt", "shader-replace" });
        if (err != null) return err;
        string[] names = { "vodka.exe", "LICENSE", "SOURCE.txt", "shader-replace" };
        var moved = new List<string>();
        try {
            foreach (var n in names) {   // old files aside first, so a failure can put them back
                string p = Path.Combine(EngineDir, n), o = p + ".old";
                if (File.Exists(o)) File.Delete(o); if (Directory.Exists(o)) Directory.Delete(o, true);
                if (File.Exists(p)) { File.Move(p, o); moved.Add(n); }
                else if (Directory.Exists(p)) { Directory.Move(p, o); moved.Add(n); }
            }
            foreach (var n in names) {
                string from = Path.Combine(tmp, n), to = Path.Combine(EngineDir, n);
                if (File.Exists(from)) File.Move(from, to); else if (Directory.Exists(from)) Directory.Move(from, to);
            }
        } catch (Exception ex) {
            foreach (var n in names) {
                string p = Path.Combine(EngineDir, n), o = p + ".old";
                if (!moved.Contains(n)) continue;
                try { if (File.Exists(p)) File.Delete(p); if (Directory.Exists(p)) Directory.Delete(p, true);
                      if (File.Exists(o)) File.Move(o, p); else if (Directory.Exists(o)) Directory.Move(o, p); } catch { }
            }
            return "Could not install the engine update: " + ex.Message;
        }
        foreach (var n in names) {
            string o = Path.Combine(EngineDir, n) + ".old";
            try { if (File.Exists(o)) File.Delete(o); if (Directory.Exists(o)) Directory.Delete(o, true); } catch { }
        }
        try { Directory.Delete(tmp, true); } catch { }
        return null;
    }

    static string InstallLauncher() {
        string tmp = Path.Combine(Path.GetTempPath(), "MiLauncherUpdate");
        string err = Fetch(info, tmp, n => n == "Mi Launcher.exe" || n.StartsWith("web/"), new[] { "Mi Launcher.exe", "web" });
        if (err != null) return err;

        string b = Program.Base, exe = Path.Combine(b, "Mi Launcher.exe"), web = Path.Combine(b, "web"), fresh = web + ".new";
        try {
            // the download can be on another drive, where a folder cannot be moved from: copy it beside the old one first
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            CopyDir(Path.Combine(tmp, "web"), fresh);
            TryClean();
            File.Move(exe, exe + ".old");
            if (Directory.Exists(web)) Directory.Move(web, web + ".old");
        } catch (Exception ex) {
            try { if (!File.Exists(exe) && File.Exists(exe + ".old")) File.Move(exe + ".old", exe); } catch { }
            try { Directory.Delete(fresh, true); } catch { }
            return "Could not replace the files: " + ex.Message;
        }
        try {
            File.Copy(Path.Combine(tmp, "Mi Launcher.exe"), exe);
            Directory.Move(fresh, web);
            try { Directory.Delete(tmp, true); } catch { }
            try {   // keep the version in Windows' Installed apps list current
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MiLauncher", true))
                    if (k != null && string.Equals(Convert.ToString(k.GetValue("InstallLocation")).TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        k.SetValue("DisplayVersion", Convert.ToString(info["version"]));
            } catch { }
            return null;
        } catch (Exception ex) {   // put the old version back
            try { if (File.Exists(exe)) File.Delete(exe); File.Move(exe + ".old", exe); } catch { }
            try { if (Directory.Exists(web)) Directory.Delete(web, true); Directory.Move(web + ".old", web); } catch { }
            return "Could not install the update: " + ex.Message;
        }
    }
    static void CopyDir(string from, string to) {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
    // the old program may still be closing: try for a few seconds in the background
    public static void CleanUp() {
        Task.Run(() => { for (int i = 0; i < 20 && (File.Exists(Path.Combine(Program.Base, "Mi Launcher.exe.old")) || Directory.Exists(Path.Combine(Program.Base, "web.old"))); i++) { TryClean(); System.Threading.Thread.Sleep(500); } });
    }
    static void TryClean() {
        string b = Program.Base;
        try { File.Delete(Path.Combine(b, "Mi Launcher.exe.old")); } catch { }
        try { if (Directory.Exists(Path.Combine(b, "web.old"))) Directory.Delete(Path.Combine(b, "web.old"), true); } catch { }
    }
}


// Discord Rich Presence over Discord's local pipe (\\.\pipe\discord-ipc-N). No library, nothing sent online by us:
// Discord itself shows the activity. If Discord is closed, it tries again quietly every 20 seconds.
static class DiscordRpc {
    static readonly object gate = new object();
    static System.Threading.Thread worker;
    static readonly System.Threading.AutoResetEvent wake = new System.Threading.AutoResetEvent(false);
    static string appId; static Dictionary<string, object> want; static bool dirty;
    static System.IO.Pipes.NamedPipeClientStream pipe; static string pipeApp;
    static readonly JavaScriptSerializer js = new JavaScriptSerializer();

    public static void Set(string id, Dictionary<string, object> activity) {
        lock (gate) {
            appId = id; want = activity; dirty = true;
            if (worker == null && !string.IsNullOrEmpty(id)) { worker = new System.Threading.Thread(Loop) { IsBackground = true, Name = "discord" }; worker.Start(); }
        }
        wake.Set();
    }
    static void Loop() {
        while (true) {
            wake.WaitOne(20000);
            string id; Dictionary<string, object> act; bool d;
            lock (gate) { id = appId; act = want; d = dirty; }
            try {
                if (pipe != null && (!pipe.IsConnected || pipeApp != id)) Close();
                if (pipe == null) {
                    if (string.IsNullOrEmpty(id) || act == null) continue;      // nothing to show: stay disconnected
                    if (!Connect(id)) continue;
                    d = true;
                }
                if (!d) continue;
                Write(1, new Dictionary<string, object> { { "cmd", "SET_ACTIVITY" }, { "nonce", Guid.NewGuid().ToString() },
                    { "args", new Dictionary<string, object> { { "pid", Process.GetCurrentProcess().Id }, { "activity", act } } } });
                Read();
                lock (gate) { if (want == act) dirty = false; }
                if (act == null) Close();
            } catch { Close(); }
        }
    }
    static bool Connect(string id) {
        for (int i = 0; i < 10; i++) {
            var p = new System.IO.Pipes.NamedPipeClientStream(".", "discord-ipc-" + i, System.IO.Pipes.PipeDirection.InOut);
            try { p.Connect(150); } catch { p.Dispose(); continue; }
            pipe = p; pipeApp = id;
            try { Write(0, new Dictionary<string, object> { { "v", 1 }, { "client_id", id } }); Read(); return true; }
            catch { Close(); return false; }
        }
        return false;
    }
    static void Write(int op, object body) {
        byte[] b = Encoding.UTF8.GetBytes(js.Serialize(body)), f = new byte[8 + b.Length];
        BitConverter.GetBytes(op).CopyTo(f, 0); BitConverter.GetBytes(b.Length).CopyTo(f, 4); b.CopyTo(f, 8);
        pipe.Write(f, 0, f.Length); pipe.Flush();
    }
    static void Read() {
        byte[] h = new byte[8]; Fill(h);
        int op = BitConverter.ToInt32(h, 0), n = BitConverter.ToInt32(h, 4);
        if (n < 0 || n > 1 << 20) throw new IOException("bad frame");
        Fill(new byte[n]);
        if (op == 2) throw new IOException("closed by Discord");
    }
    static void Fill(byte[] b) { int o = 0; while (o < b.Length) { int r = pipe.Read(b, o, b.Length - o); if (r <= 0) throw new IOException("pipe closed"); o += r; } }
    static void Close() { try { if (pipe != null) pipe.Dispose(); } catch { } pipe = null; pipeApp = null; }
}
