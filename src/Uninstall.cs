// Removes Mi Launcher:  "Mi Launcher.exe" /uninstall  (Windows' Installed apps runs it).
// It deletes only the files Mi Launcher put there. Anything else in the folder stays, and so does the
// folder: it may have been chosen by the player and hold other things.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

static class Uninstall {
    public const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MiLauncher";
    const string Exe = "Mi Launcher.exe", Title = "Uninstall Mi Launcher";
    static readonly string[] AppFiles = { "Mi Launcher.exe.old", "Uninstall.exe", "launcher-config.ini", "launcher-config.ps1", "mi-launcher.ico", "mi-launcher.png",
        @"vodka\vodka.exe", @"vodka\vodka.exe.old", @"vodka\LICENSE", @"vodka\LICENSE.old", @"vodka\SOURCE.txt", @"vodka\SOURCE.txt.old", @"vodka\bindings.ini", @"vodka\get-runtimes.ps1", @"vodka\update.tmp.zip" };
    static readonly string[] AppDirs = { "web", "web.old", "web.new", "webview2",
        @"vodka\shader-replace", @"vodka\shader-replace.old", @"vodka\D3D12", @"vodka\dlss", @"vodka\streamline", @"vodka\fsr", @"vodka\logs", @"vodka\update.tmp" };
    static readonly string[] DataFiles = { "launcher-settings.json", "playtime.json", "playtime.json.bak", "playtime.json.tmp", "launcher-errors.log" };
    static readonly string[] DataDirs = { "data", "cache", "webview" };      // Backups, if it is here, is always kept

    static void Remove(string root, string[] files, string[] dirs) {
        foreach (var f in files) try { string p = Path.Combine(root, f); if (File.Exists(p)) { File.SetAttributes(p, FileAttributes.Normal); File.Delete(p); } } catch { }
        foreach (var d in dirs) try { string p = Path.Combine(root, d); if (Directory.Exists(p)) Directory.Delete(p, true); } catch { }
    }
    static void RemoveIfEmpty(string d) { try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { } }

    // everything of ours except the running program itself
    public static void RemoveApp(string dir) {
        Remove(dir, AppFiles, AppDirs);
        RemoveIfEmpty(Path.Combine(dir, "vodka"));
    }
    public static void RemoveData(string root) { Remove(root, DataFiles, DataDirs); RemoveIfEmpty(root); }

    public static void Run() {
        string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Launcher");
        if (!File.Exists(Path.Combine(dir, "launcher-config.ini"))) { MessageBox.Show("This is not an installed Mi Launcher folder.", Title); return; }
        int me = Process.GetCurrentProcess().Id;
        while (Process.GetProcessesByName("vodka").Length > 0 || Process.GetProcessesByName("Mi Launcher").Any(p => p.Id != me))
            if (MessageBox.Show("Close the game and Mi Launcher, then press Retry.", Title, MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry) return;
        if (MessageBox.Show("Remove Mi Launcher from this PC?\n\nOnly its own files are deleted. The game and your other files are not touched.", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        bool wipe = Directory.Exists(data) && MessageBox.Show("Also delete your saves, playtime, settings and shader cache?\n\n" + data + "\n\nBackups you made are kept.\nNo = keep everything (a later install finds it again).",
            Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        foreach (var sf in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory })
            try { File.Delete(Path.Combine(Environment.GetFolderPath(sf), "Mi Launcher.lnk")); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(Key, false); } catch { }
        RemoveApp(dir);
        if (wipe) RemoveData(data);
        bool others = Directory.EnumerateFileSystemEntries(dir).Any(p => !string.Equals(Path.GetFileName(p), Exe, StringComparison.OrdinalIgnoreCase));
        MessageBox.Show("Mi Launcher removed." + (others ? "\n\nThis folder holds other files, so it was kept:\n" + dir : "") + (wipe ? "" : "\n\nSaves, settings and cache kept in:\n" + data), Title);
        // this program cannot delete itself while it runs: a short command deletes that one file, then the folder only if it is empty (no /s)
        Process.Start(new ProcessStartInfo {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"), WorkingDirectory = Environment.SystemDirectory,
            Arguments = "/d /c \"ping -n 3 127.0.0.1 >nul & del /f /q \"" + Path.Combine(dir, Exe) + "\" & rmdir \"" + dir + "\"\"",
            CreateNoWindow = true, UseShellExecute = false });
    }

    // Uninstall.exe of 1.4.1 and older deleted the whole folder. Point Windows to this one and remove the old program.
    public static void ReplaceOld(string dir) {
        try {
            dir = dir.TrimEnd('\\');
            using (var k = Registry.CurrentUser.OpenSubKey(Key, true)) {
                if (k == null || !string.Equals(Convert.ToString(k.GetValue("InstallLocation")).TrimEnd('\\'), dir, StringComparison.OrdinalIgnoreCase)) return;
                k.SetValue("UninstallString", "\"" + Path.Combine(dir, Exe) + "\" /uninstall");
            }
            string old = Path.Combine(dir, "Uninstall.exe");
            if (File.Exists(old)) File.Delete(old);
        } catch { }
    }
}
