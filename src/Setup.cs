// Mi Launcher Setup.exe: installs Mi Launcher and its VODKA engine for the current user (no administrator rights).
// The game is never part of it: the user picks the folder of their own copy in Mi Launcher.
// The same exe, copied as Uninstall.exe in the install folder, removes it again (/uninstall).
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Mi Launcher Setup")]
[assembly: AssemblyDescription("Installs Mi Launcher")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyProduct("Mi Launcher")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Program {
    public const string AppName = "Mi Launcher";
    public const string ExeName = "Mi Launcher.exe";
    public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MiLauncher";
    public static readonly string DataRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Launcher");

    [STAThread]
    static void Main(string[] args) {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length > 0 && args[0].Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) {
            Uninstall.Run();
            return;
        }
        if (args.Length >= 2 && args[0].Equals("/silent", StringComparison.OrdinalIgnoreCase)) {
            // Setup.exe /silent <install folder>: installs with no window (no desktop shortcut, no saves copied).
            var f = new SetupForm();
            f.InstallNow(args[1]);
            return;
        }
        Application.Run(new SetupForm());
    }

    public static Icon AppIcon() {
        try { return Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { return null; }
    }
}

class SetupForm : Form {
    // classic Windows setup wizard: Welcome, Destination, Game folder, Tasks, Ready, Installing, Finish
    enum Pg { Welcome, Dest, Tasks, Ready, Installing, Finish }
    Pg page;
    Panel welcomePanel, bodyPanel, header, footer;
    Label hTitle, hSub, wTitle, wText;
    PictureBox side, hIcon;
    Button backBtn, nextBtn, cancelBtn;
    TextBox installBox, logBox, readyBox;
    CheckBox desktopBox, savesBox, launchBox;
    ProgressBar bar;
    Label status;
    Panel pDest, pTasks, pReady, pInst;
    string installedDir;
    bool busy, failed;
    readonly string victorySaves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"victory\data\7952987A");

    public SetupForm() {
        Text = "Setup - Mi Launcher";
        Icon = Program.AppIcon();
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(600, 440);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SystemColors.Control;

        // ---- footer: etched line + Back / Next / Cancel
        footer = new Panel { Dock = DockStyle.Bottom, Height = 48 };
        footer.Controls.Add(new Label { BorderStyle = BorderStyle.Fixed3D, Height = 2, Dock = DockStyle.Top });
        footer.Controls.Add(new Label { Text = "Mi Launcher 1.0", ForeColor = SystemColors.GrayText, AutoSize = true, Location = new Point(12, 18) });
        backBtn = new Button { Text = "< &Back", Size = new Size(80, 26), Location = new Point(325, 12), UseVisualStyleBackColor = true };
        nextBtn = new Button { Text = "&Next >", Size = new Size(80, 26), Location = new Point(405, 12), UseVisualStyleBackColor = true };
        cancelBtn = new Button { Text = "Cancel", Size = new Size(80, 26), Location = new Point(505, 12), UseVisualStyleBackColor = true };
        backBtn.Click += delegate { Go(page == Pg.Ready ? Pg.Tasks : (Pg)((int)page - 1)); };
        nextBtn.Click += delegate { Next(); };
        cancelBtn.Click += delegate { Close(); };
        footer.Controls.AddRange(new Control[] { backBtn, nextBtn, cancelBtn });
        AcceptButton = nextBtn;

        // ---- welcome / finish layout: side picture + large title
        welcomePanel = new Panel { Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        side = new PictureBox { Dock = DockStyle.Left, Width = 180, Image = SideImage(180, 392), SizeMode = PictureBoxSizeMode.Normal };
        wTitle = new Label { Font = new Font(Font.FontFamily, 14f, FontStyle.Bold), Location = new Point(200, 20), Size = new Size(380, 64) };
        wText = new Label { Location = new Point(200, 96), Size = new Size(380, 200) };
        launchBox = new CheckBox { Text = "&Launch Mi Launcher", Checked = true, AutoSize = true, Location = new Point(200, 300), Visible = false };
        welcomePanel.Controls.AddRange(new Control[] { wTitle, wText, launchBox, side });

        // ---- inner pages: white header with title, subtitle and icon
        bodyPanel = new Panel { Dock = DockStyle.Fill };
        header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = SystemColors.Window };
        hTitle = new Label { Font = new Font(Font, FontStyle.Bold), Location = new Point(20, 12), AutoSize = true };
        hSub = new Label { Location = new Point(36, 32), Size = new Size(470, 30) };
        hIcon = new PictureBox { Size = new Size(48, 48), Location = new Point(536, 8), SizeMode = PictureBoxSizeMode.Zoom, Image = AppBitmap(48) };
        header.Controls.AddRange(new Control[] { hTitle, hSub, hIcon });
        var line = new Label { BorderStyle = BorderStyle.Fixed3D, Height = 2, Dock = DockStyle.Top };

        pDest = Page(); pTasks = Page(); pReady = Page(); pInst = Page();
        installBox = FolderRow(pDest, "Setup will install Mi Launcher into the following folder.",
            "To continue, click Next. If you would like to select a different folder, click Browse.",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Mi Launcher"));
        pDest.Controls.Add(new Label { Text = "At least 250 MB of free disk space is required, including the graphics libraries.", Location = new Point(40, 200), AutoSize = true });


        pTasks.Controls.Add(new Label { Text = "Select the additional tasks you would like Setup to perform while installing Mi Launcher, then click Next.", Location = new Point(40, 16), Size = new Size(520, 34) });
        pTasks.Controls.Add(new Label { Text = "Additional shortcuts:", Location = new Point(40, 60), AutoSize = true });
        desktopBox = new CheckBox { Text = "Create a &desktop shortcut", Checked = true, AutoSize = true, Location = new Point(56, 84) };
        pTasks.Controls.Add(new Label { Text = "Saves:", Location = new Point(40, 120), AutoSize = true });
        savesBox = new CheckBox { Text = "&Import the saves already on this PC (the originals are kept)", AutoSize = true, Location = new Point(56, 144),
            Checked = Directory.Exists(victorySaves), Enabled = Directory.Exists(victorySaves) };
        pTasks.Controls.Add(desktopBox); pTasks.Controls.Add(savesBox);

        pReady.Controls.Add(new Label { Text = "Setup is now ready to begin installing Mi Launcher on your computer.\nClick Install to continue, or click Back to review or change any settings.", Location = new Point(40, 16), Size = new Size(520, 40) });
        readyBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(40, 62), Size = new Size(520, 190), BackColor = SystemColors.Window };
        pReady.Controls.Add(readyBox);

        status = new Label { Text = "Preparing...", Location = new Point(40, 20), Size = new Size(520, 20) };
        bar = new ProgressBar { Location = new Point(40, 46), Size = new Size(520, 20), Style = ProgressBarStyle.Continuous };
        logBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(40, 80), Size = new Size(520, 172), BackColor = SystemColors.Window, Font = new Font("Consolas", 8.5f) };
        pInst.Controls.AddRange(new Control[] { status, bar, logBox });

        bodyPanel.Controls.AddRange(new Control[] { pDest, pTasks, pReady, pInst, line, header });
        Controls.Add(bodyPanel); Controls.Add(welcomePanel); Controls.Add(footer);
        FormClosing += OnClosing;
        Go(Pg.Welcome);
    }

    Panel Page() { return new Panel { Dock = DockStyle.Fill, Visible = false }; }

    TextBox FolderRow(Panel p, string text, string hint, string value) {
        p.Controls.Add(new PictureBox { Image = SystemIcons.Information.ToBitmap(), Size = new Size(32, 32), Location = new Point(40, 16), SizeMode = PictureBoxSizeMode.Zoom, Visible = false });
        p.Controls.Add(new Label { Text = text, Location = new Point(40, 18), Size = new Size(520, 34) });
        p.Controls.Add(new Label { Text = hint, Location = new Point(40, 62), Size = new Size(520, 34) });
        var box = new TextBox { Text = value, Location = new Point(40, 110), Size = new Size(430, 24) };
        var btn = new Button { Text = "B&rowse...", Location = new Point(480, 108), Size = new Size(80, 26), UseVisualStyleBackColor = true };
        btn.Click += delegate {
            using (var d = new FolderBrowserDialog { SelectedPath = box.Text, ShowNewFolderButton = true }) {
                if (d.ShowDialog(this) == DialogResult.OK) box.Text = d.SelectedPath;
            }
        };
        p.Controls.Add(box); p.Controls.Add(btn);
        return box;
    }

    void Go(Pg to) {
        page = to;
        bool big = to == Pg.Welcome || to == Pg.Finish;
        welcomePanel.Visible = big; bodyPanel.Visible = !big;
        foreach (var p in new[] { pDest, pTasks, pReady, pInst }) p.Visible = false;
        backBtn.Visible = true; backBtn.Enabled = to != Pg.Welcome; nextBtn.Enabled = true; cancelBtn.Enabled = true;
        nextBtn.Text = "&Next >"; launchBox.Visible = false;
        switch (to) {
            case Pg.Welcome:
                wTitle.Text = "Welcome to the Mi Launcher Setup Wizard";
                wText.Text = "This will install Mi Launcher 1.0 on your computer.\n\nMi Launcher starts your own copy of the game with the VODKA engine, lets you choose resolution, frame rate and console profile, and shows a summary of each session. You choose the folder of your copy of the game in Mi Launcher itself.\n\nIt is recommended that you close all other applications before continuing.\n\nClick Next to continue, or Cancel to exit Setup.";
                break;
            case Pg.Dest: Header("Select Destination Location", "Where should Mi Launcher be installed?"); pDest.Visible = true; break;
            case Pg.Tasks: Header("Select Additional Tasks", "Which additional tasks should be performed?"); pTasks.Visible = true; break;
            case Pg.Ready:
                Header("Ready to Install", "Setup is now ready to begin installing Mi Launcher on your computer.");
                readyBox.Text = "Destination location:\r\n      " + installBox.Text.Trim() + "\r\n\r\n" +
                    "Additional tasks:\r\n" + (desktopBox.Checked ? "      Create a desktop shortcut\r\n" : "") +
                    (savesBox.Checked ? "      Import the saves already on this PC\r\n" : "") + (!desktopBox.Checked && !savesBox.Checked ? "      None\r\n" : "") +
                    "\r\nDownloads (internet needed once):\r\n      Microsoft D3D12 Agility SDK, NVIDIA DLSS and Streamline, AMD FSR\r\n      (official signed files, about 150 MB, checked against pinned SHA-256)";
                nextBtn.Text = "&Install"; pReady.Visible = true; break;
            case Pg.Installing:
                Header("Installing", "Please wait while Setup installs Mi Launcher on your computer.");
                pInst.Visible = true; backBtn.Enabled = false; nextBtn.Enabled = false; break;
            case Pg.Finish:
                backBtn.Visible = false; cancelBtn.Enabled = false; nextBtn.Text = "&Finish";
                if (failed) {
                    wTitle.Text = "Setup was not completed";
                    wText.Text = "Mi Launcher could not be installed:\n\n" + status.Text + "\n\nCheck the internet connection and run Setup again. Click Finish to exit Setup.";
                } else {
                    wTitle.Text = "Completing the Mi Launcher Setup Wizard";
                    wText.Text = "Setup has finished installing Mi Launcher on your computer. The application may be launched by selecting the installed shortcut in the Start menu" + (desktopBox.Checked ? " or on the desktop." : ".") + "\n\nClick Finish to exit Setup.";
                    launchBox.Visible = true;
                }
                break;
        }
        nextBtn.Focus();
    }

    void Header(string t, string s) { hTitle.Text = t; hSub.Text = s; }

    void Next() {
        switch (page) {
            case Pg.Welcome: Go(Pg.Dest); break;
            case Pg.Dest:
                if (installBox.Text.Trim().Trim('"').Length < 4) { MessageBox.Show(this, "You must enter a full path with drive letter.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                if (Directory.Exists(installBox.Text.Trim()) && Directory.GetFileSystemEntries(installBox.Text.Trim()).Length > 0 && !File.Exists(Path.Combine(installBox.Text.Trim(), Program.ExeName)) &&
                    MessageBox.Show(this, "The folder:\n\n" + installBox.Text.Trim() + "\n\nalready exists and is not empty. Would you like to install to that folder anyway?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                Go(Pg.Tasks); break;
            case Pg.Tasks: Go(Pg.Ready); break;
            case Pg.Ready: Go(Pg.Installing); StartInstall(); break;
            case Pg.Finish:
                if (!failed && launchBox.Checked && installedDir != null) { try { Process.Start(Path.Combine(installedDir, Program.ExeName)); } catch { } }
                busy = false; Close(); break;
        }
    }

    void OnClosing(object s, FormClosingEventArgs e) {
        if (page == Pg.Finish) return;
        if (busy) { e.Cancel = true; return; }
        if (MessageBox.Show(this, "Setup is not complete. If you exit now, Mi Launcher will not be installed.\n\nExit Setup?", "Exit Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) e.Cancel = true;
    }

    // ---- artwork drawn from the app icon, in the logo's colours
    static Bitmap AppBitmap(int size) {
        var b = new Bitmap(size, size);
        try {
            using (var ic = new Icon(Program.AppIcon(), new Size(256, 256)))
            using (var big = ic.ToBitmap())
            using (var g = Graphics.FromImage(b)) {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(big, 0, 0, size, size);
            }
        } catch { }
        return b;
    }
    static Bitmap SideImage(int w, int h) {
        var b = new Bitmap(w, h);
        using (var g = Graphics.FromImage(b))
        using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(28, 34, 48), Color.FromArgb(11, 13, 18), 90f)) {
            g.FillRectangle(br, 0, 0, w, h);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var glow = new SolidBrush(Color.FromArgb(28, 124, 183, 255))) g.FillEllipse(glow, -60, h / 2 - 170, w + 120, 300);
            using (var logo = AppBitmap(112)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(logo, (w - 112) / 2, h / 2 - 96, 112, 112); }
            using (var f = new Font("Segoe UI Semibold", 13f)) {
                var sz = g.MeasureString("Mi Launcher", f);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.DrawString("Mi Launcher", f, new SolidBrush(Color.FromArgb(236, 239, 244)), (w - sz.Width) / 2, h / 2 + 28);
            }
            using (var f = new Font("Segoe UI", 8.5f)) {
                var sz = g.MeasureString("Version 1.0", f);
                g.DrawString("Version 1.0", f, new SolidBrush(Color.FromArgb(124, 183, 255)), (w - sz.Width) / 2, h / 2 + 56);
            }
        }
        return b;
    }

    void Log(string s) {
        if (InvokeRequired) { BeginInvoke(new Action<string>(Log), s); return; }
        logBox.AppendText(s + Environment.NewLine);
    }
    void Step(string s, int pct) {
        if (InvokeRequired) { BeginInvoke(new Action<string, int>(Step), s, pct); return; }
        status.Text = s; bar.Value = Math.Max(0, Math.Min(100, pct));
        Log(s);
    }

    void StartInstall() {
        string dir = installBox.Text.Trim().Trim('"');
        bool desktop = desktopBox.Checked, saves = savesBox.Checked;
        busy = true;
        var t = new Thread(() => {
            try {
                Install(dir, desktop, saves);
                Step("Installation complete.", 100);
                installedDir = dir;
            } catch (Exception e) {
                failed = true;
                Log("ERROR: " + e.Message);
                BeginInvoke(new Action(() => { status.Text = e.Message; }));
            }
            BeginInvoke(new Action(() => { busy = false; Go(Pg.Finish); }));
        });
        t.IsBackground = true;
        t.Start();
    }

    public void InstallNow(string dir) {
        try { Install(dir, false, false); Console.WriteLine("ok"); Environment.ExitCode = 0; }
        catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "launcher-setup-error.txt"), e.ToString()); Environment.ExitCode = 1; }
    }

    void Install(string dir, bool desktop, bool copySaves) {
        Step("Extracting files...", 5);
        Directory.CreateDirectory(dir);
        // replacement shaders of an older engine must not stay beside the new ones
        try { string old = Path.Combine(dir, "vodka", "shader-replace"); if (Directory.Exists(old)) Directory.Delete(old, true); } catch { }
        using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using (var zip = new ZipArchive(res, ZipArchiveMode.Read)) {
            int n = 0;
            foreach (var e in zip.Entries) {
                string to = Path.GetFullPath(Path.Combine(dir, e.FullName));
                if (!to.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                if (e.Name == "") { Directory.CreateDirectory(to); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                e.ExtractToFile(to, true);
                if (++n % 1 == 0) Step("Extracting files: " + e.FullName, 5 + 20 * n / zip.Entries.Count);
            }
        }
        File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(dir, "Uninstall.exe"), true);

        string vodka = Path.Combine(dir, "vodka"), data = Path.Combine(Program.DataRoot, "data"), cache = Path.Combine(Program.DataRoot, "cache");
        Directory.CreateDirectory(data); Directory.CreateDirectory(cache); Directory.CreateDirectory(Path.Combine(vodka, "logs"));
        File.WriteAllText(Path.Combine(dir, "launcher-config.ini"),
            "; Written by Setup.exe: where this installed Mi Launcher finds its engine. The game folder is chosen in Mi Launcher.\r\n" +
            "VodkaDir=" + vodka + "\r\n" +
            "VodkaData=" + data + "\r\n" +
            "VodkaCache=" + cache + "\r\n" +
            "AppIcon=" + Path.Combine(dir, "mi-launcher.ico") + "\r\n",
            new System.Text.UTF8Encoding(false));

        if (copySaves) {
            string from = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"victory\data\7952987A");
            string to = Path.Combine(data, "7952987A");
            if (Directory.Exists(Path.Combine(to, "saves"))) Log("Saves already in " + to + ": left as they are.");
            else {
                Step("Importing saves...", 28);
                foreach (var sub in new[] { "saves", "storage" }) CopyDir(Path.Combine(from, sub), Path.Combine(to, sub));
            }
        }

        Step("Downloading graphics libraries...", 30);
        Runtimes.Install(vodka, Log, (k, n) => Step("Downloading graphics libraries: " + k + " of " + n + " verified", 30 + 60 * k / n));

        Step("Creating shortcuts...", 94);
        string exe = Path.Combine(dir, Program.ExeName);
        string menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Mi Launcher.lnk");
        Shortcut(menu, exe, dir);
        if (desktop) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Mi Launcher.lnk"), exe, dir);

        using (var k = Registry.CurrentUser.CreateSubKey(Program.UninstallKey)) {
            k.SetValue("DisplayName", "Mi Launcher");
            k.SetValue("DisplayIcon", exe);
            k.SetValue("DisplayVersion", System.Reflection.AssemblyName.GetAssemblyName(exe).Version.ToString(3));
            k.SetValue("Publisher", "Mi Launcher");
            k.SetValue("InstallLocation", dir);
            k.SetValue("UninstallString", "\"" + Path.Combine(dir, "Uninstall.exe") + "\" /uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(DirSize(dir) / 1024), RegistryValueKind.DWord);
        }
    }

    public static void Shortcut(string lnk, string target, string workDir) {
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        dynamic sh = Activator.CreateInstance(t);
        dynamic s = sh.CreateShortcut(lnk);
        s.TargetPath = target; s.WorkingDirectory = workDir; s.IconLocation = target + ",0"; s.Description = "Mi Launcher";
        s.Save();
    }

    static void CopyDir(string from, string to) {
        if (!Directory.Exists(from)) return;
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), false);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    public static long DirSize(string d) {
        long n = 0;
        try { foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) n += new FileInfo(f).Length; } catch { }
        return n;
    }
}

static class Uninstall {
    public static void Run() {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (!File.Exists(Path.Combine(dir, Program.ExeName))) {
            MessageBox.Show("This is not an installed Mi Launcher folder.", "Uninstall Mi Launcher"); return;
        }
        if (Process.GetProcessesByName("vodka").Length > 0) {
            MessageBox.Show("The game is running: close it first.", "Uninstall Mi Launcher", MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
        }
        if (MessageBox.Show("Remove Mi Launcher from this PC?\n\nThe game folder is not touched.", "Uninstall Mi Launcher",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        bool wipe = Directory.Exists(Program.DataRoot) && MessageBox.Show(
            "Also delete your saves and shader cache?\n\n" + Program.DataRoot + "\n\nNo = keep them (a later install finds them again).",
            "Uninstall Mi Launcher", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        foreach (var lnk in new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Mi Launcher.lnk"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Mi Launcher.lnk") }) {
            try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
        }
        try { Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallKey, false); } catch { }
        if (wipe) { try { Directory.Delete(Program.DataRoot, true); } catch { } }
        // This exe is inside the folder: a short cmd removes the folder once it has exited.
        Process.Start(new ProcessStartInfo {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = "/d /c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + dir + "\"",
            CreateNoWindow = true, UseShellExecute = false
        });
        MessageBox.Show("Mi Launcher removed." + (wipe ? "" : "\nSaves and cache kept in " + Program.DataRoot + "."), "Uninstall Mi Launcher");
    }
}

// The graphics libraries VODKA needs, downloaded from their publishers and checked against pinned
// SHA-256 values (the same list and values as VODKA v0.7.6's scripts/get-runtimes.ps1, unchanged since v0.7.2). A file is
// only put in place after its hash matches; nothing else is downloaded or run.
static class Runtimes {
    sealed class F { public string Name, Sha, Source; public F(string n, string h, string src = null) { Name = n; Sha = h.ToUpperInvariant(); Source = src ?? n; } }
    sealed class R { public string Label, Folder, Archive, ArchiveSha, Base; public F[] Files; }

    const string Dlss = "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689";
    const string Fsr = "https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/raw/7539ae8b6568ad29ed78a753404351daf3b5cca7/Kits/FidelityFX";

    static readonly R[] All = {
        new R { Label = "Microsoft Direct3D 12 Agility SDK 1.620.2", Folder = "D3D12",
            Archive = "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.620.2/microsoft.direct3d.d3d12.1.620.2.nupkg",
            ArchiveSha = "70489669C2BBEAF318B62D72B0AC3E753D521387BFC848C9763791C4E920BFCC",
            Files = new[] {
                new F("D3D12Core.dll", "70A6D47D335B4A15180544C01A35B84474522A369DC582D85FE057313A3AEAA0", "build/native/bin/x64/D3D12Core.dll"),
                new F("LICENSE.txt", "C30B054818F141F016901BBB6260069BED3BDB0EE30BBAD52F389258EC1A50AF"),
                new F("LICENSE-CODE.txt", "903DF5512F7D02609FED0C780A9B704F5A3EEB6E4D84EBE42A29845C81899A3C"),
            } },
        new R { Label = "NVIDIA DLSS 310.9.16", Folder = "dlss", Base = Dlss,
            Files = new[] {
                new F("nvngx_dlss.dll", "D00B5B0AB29C3CA101B70C3A5ECB3A01B7EF33766A3383A28A18623083E6123E", "lib/Windows_x86_64/rel/nvngx_dlss.dll"),
                new F("LICENSE.txt", "D4216E39EBEF5F9B50A6712EBB37BEEB5379862A67733A9999C651F21592AAF0"),
            } },
        new R { Label = "NVIDIA Streamline 2.14.16", Folder = "streamline",
            Archive = "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip",
            ArchiveSha = "32041E51DB0CAB709A271B72A352281B690C2ABBD669A827809401A5DD23956B",
            Files = new[] {
                new F("sl.interposer.dll", "B1D7395AEBD7B9722841D64DCF7433680020B6A8E421F851C16D5BA0C2182EDF", "bin/x64/sl.interposer.dll"),
                new F("sl.common.dll", "38EEA3B4209AFC455636EA372B5933D65FCC13BECEC6C84D101DCFC4D8648F75", "bin/x64/sl.common.dll"),
                new F("sl.dlss_g.dll", "3ED9538DF724993BEA8A050195A6A78B9C8C8A566D5B05ADE477AAB3C390E90F", "bin/x64/sl.dlss_g.dll"),
                new F("sl.reflex.dll", "443577E869352436FF7EC8F4D9C90418D3E95368436CE219261E0F4F07A38122", "bin/x64/sl.reflex.dll"),
                new F("sl.pcl.dll", "5698C38E722318681F215C9FE68E45B9BEDD51378ACC699D8EEE26E961E57770", "bin/x64/sl.pcl.dll"),
                new F("nvngx_dlssg.dll", "8D59D49B36410DD6B62FEF2503A5871D347415BD85D943FA0848563A95DD50C7", "bin/x64/nvngx_dlssg.dll"),
                new F("license.txt", "7B6F23E7D6F3AD6292F9308D2B42CDC3D82AE4E9B2ABB55F230279D83BEDD43D"),
                new F("3rd-party-licenses.md", "CB251639994465F31D2178C16ACEDF1FF4F9CEF1C370A09782ED36D4C86C1DCA"),
                new F("nvngx_dlss.license.txt", "3027F23CA5A46DD9CB8183FBD522983A86F64D7DAAC5982912BF9F214671F294", "bin/x64/nvngx_dlss.license.txt"),
                new F("reflex.license.txt", "EBF83C07FB3B2939908C3795D887AFDE3161C89A28BA391724EFC784CE1BDABE", "bin/x64/reflex.license.txt"),
            } },
        new R { Label = "AMD FidelityFX SDK 2.4.0", Folder = "fsr", Base = Fsr,
            Files = new[] {
                new F("amd_fidelityfx_loader_dx12.dll", "E2191D3C0828BE45EB8AFFD4E3EC0378F2293ADC345B772A7170EDCF3B021ECB", "signedbin/amd_fidelityfx_loader_dx12.dll"),
                new F("amd_fidelityfx_upscaler_dx12.dll", "AAD4FCCCCB29084A655F9A4F9F613BD22C8C03FB4A0F8840148CC6543B4CCACE", "signedbin/amd_fidelityfx_upscaler_dx12.dll"),
                new F("amd_fidelityfx_framegeneration_dx12.dll", "E6843252F58B0341A0D80F6A20BC0D840643EE95BC48C22CAC08745344577BB6", "signedbin/amd_fidelityfx_framegeneration_dx12.dll"),
                new F("LICENSE.md", "32357259B965D6A8001E9E508BA60EDA6034027C5923A7D226FFBAFF813C2BFB", "docs/license.md"),
            } },
    };

    static string Sha(string path) {
        if (!File.Exists(path)) return "";
        using (var sha = System.Security.Cryptography.SHA256.Create())
        using (var f = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
    }

    static void Download(string url, string path) {
        if (!url.StartsWith("https://")) throw new Exception("Only https downloads are allowed.");
        using (var w = new System.Net.WebClient()) {
            w.Headers.Add("User-Agent", "MiLauncherSetup/1.1");
            w.DownloadFile(url, path);
        }
    }

    public static void Install(string dest, Action<string> log, Action<int, int> done) {
        System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
        int k = 0;
        foreach (var r in All) {
            string folder = Path.Combine(dest, r.Folder);
            var missing = Array.FindAll(r.Files, f => Sha(Path.Combine(folder, f.Name)) != f.Sha);
            if (missing.Length == 0) { log(r.Label + " is already verified."); done(++k, All.Length); continue; }
            log("Downloading " + r.Label + "...");
            string stage = Path.Combine(Path.GetTempPath(), "mil-runtimes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {
                ZipArchive zip = null;
                try {
                    if (r.Archive != null) {
                        string a = Path.Combine(stage, "archive.part");
                        Download(r.Archive, a);
                        if (Sha(a) != r.ArchiveSha) throw new Exception(r.Label + ": the download does not match its SHA-256.");
                        zip = ZipFile.OpenRead(a);
                    }
                    foreach (var f in missing) {
                        string staged = Path.Combine(stage, f.Name);
                        if (zip != null) {
                            var e = zip.GetEntry(f.Source);
                            if (e == null) throw new Exception(r.Label + ": the archive does not contain " + f.Source + ".");
                            e.ExtractToFile(staged);
                        } else Download(r.Base + "/" + f.Source, staged);
                        if (Sha(staged) != f.Sha) throw new Exception(f.Name + " does not match its SHA-256.");
                    }
                } finally { if (zip != null) zip.Dispose(); }
                Directory.CreateDirectory(folder);
                foreach (var f in missing) {
                    string target = Path.Combine(folder, f.Name);
                    string part = target + "." + Guid.NewGuid().ToString("N") + ".part";
                    File.Copy(Path.Combine(stage, f.Name), part);
                    if (File.Exists(target)) File.Replace(part, target, null); else File.Move(part, target);
                }
                log("Verified " + r.Label + ".");
                done(++k, All.Length);
            } finally { try { Directory.Delete(stage, true); } catch { } }
        }
    }
}
