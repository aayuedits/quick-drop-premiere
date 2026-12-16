// Quick Drop Setup: ek click mein Premiere plugin + shortcut helper install (ya /uninstall).
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup
{
    const string Version = "1.1.0";
    static string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string extDir = Path.Combine(appData, @"Adobe\CEP\extensions\com.quickdrop");
    static string progDir = Path.Combine(localApp, @"Programs\QuickDrop");
    static string helperExe = Path.Combine(progDir, "QuickDropHelper.exe");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\QuickDrop";

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        bool uninstall = args.Length > 0 && args[0].ToLowerInvariant().Contains("uninstall");
        if (args.Length > 0 && args[0].ToLowerInvariant().Contains("silent"))
        {
            try { DoInstall(); Environment.Exit(0); } catch (Exception ex) { Console.Error.WriteLine(ex.Message); Environment.Exit(1); }
        }
        Application.Run(MakeForm(uninstall));
    }

    static Form MakeForm(bool uninstall)
    {
        var f = new Form
        {
            Text = uninstall ? "Uninstall Quick Drop" : "Quick Drop Setup",
            ClientSize = new Size(440, 250), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
            BackColor = Color.FromArgb(31, 31, 31), ForeColor = Color.FromArgb(230, 230, 230),
            Font = new Font("Segoe UI", 10f)
        };
        var title = new Label { Text = "Quick Drop " + Version, Font = new Font("Segoe UI Semibold", 15f), AutoSize = true, Location = new Point(22, 18) };
        var body = new Label
        {
            Location = new Point(24, 62), Size = new Size(395, 120), ForeColor = Color.FromArgb(185, 185, 185),
            Text = uninstall
                ? "Quick Drop will be removed from this computer.\nYour SFX and music files will not be touched."
                : "Effects, SFX and songs in Premiere Pro with one shortcut (Ctrl + Space).\n\nAfter installing, open Premiere Pro and add your folders in:\nWindow > Extensions > Quick Drop"
        };
        var btn = new Button
        {
            Text = uninstall ? "Uninstall" : "Install", Size = new Size(140, 38), Location = new Point(278, 194),
            FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(47, 140, 255), ForeColor = Color.White
        };
        btn.FlatAppearance.BorderSize = 0;
        var cancel = new Button
        {
            Text = "Cancel", Size = new Size(100, 38), Location = new Point(168, 194), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(51, 51, 51), ForeColor = Color.FromArgb(230, 230, 230)
        };
        cancel.FlatAppearance.BorderSize = 0;
        cancel.Click += delegate { f.Close(); };
        btn.Click += delegate
        {
            btn.Enabled = cancel.Enabled = false;
            f.Cursor = Cursors.WaitCursor;
            try
            {
                string done = uninstall ? DoUninstall() : DoInstall();
                body.Text = done; body.ForeColor = Color.FromArgb(120, 220, 160);
                btn.Text = "Done"; btn.Enabled = true; cancel.Visible = false;
                btn.Click += delegate { f.Close(); };
            }
            catch (Exception ex)
            {
                body.Text = "Something went wrong:\n" + ex.Message + "\n\nClose Premiere Pro and run the setup again.";
                body.ForeColor = Color.FromArgb(255, 120, 120);
                cancel.Enabled = true; cancel.Text = "Close";
            }
            f.Cursor = Cursors.Default;
        };
        f.Controls.AddRange(new Control[] { title, body, btn, cancel });
        f.AcceptButton = btn;
        return f;
    }

    static void KillHelper()
    {
        foreach (var p in Process.GetProcessesByName("QuickDropHelper"))
        {
            try { p.Kill(); p.WaitForExit(3000); } catch { }
        }
    }

    static string DoInstall()
    {
        KillHelper();
        // Premiere khula ho to folder lock ho sakta hai: tab files ke upar hi likh dete hain
        if (Directory.Exists(extDir)) try { Directory.Delete(extDir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Directory.CreateDirectory(extDir);
        Directory.CreateDirectory(progDir);

        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
        using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
        {
            foreach (var e in zip.Entries)
            {
                string name = e.FullName.Replace('\\', '/');
                if (name.EndsWith("/")) continue;
                string dest;
                if (name.StartsWith("extension/")) dest = Path.Combine(extDir, name.Substring(10).Replace('/', '\\'));
                else dest = Path.Combine(progDir, name.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using (var src = e.Open())
                using (var outF = File.Create(dest)) src.CopyTo(outF);
            }
        }
        string self = Assembly.GetExecutingAssembly().Location;
        string uninst = Path.Combine(progDir, "QuickDropSetup.exe");
        if (!string.Equals(self, uninst, StringComparison.OrdinalIgnoreCase)) File.Copy(self, uninst, true);

        // Bina Adobe signature wale panels load karne ki ijazat (Premiere 2020 se 2026+ tak)
        for (int v = 8; v <= 14; v++)
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Adobe\CSXS." + v))
                k.SetValue("PlayerDebugMode", "1", RegistryValueKind.String);

        // Purane version Windows ke saath chalu hote the: ab Quick Drop sirf Premiere ke saath chalta hai
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue("QuickDrop", false);
        using (var k = Registry.CurrentUser.CreateSubKey(UninstKey))
        {
            k.SetValue("DisplayName", "Quick Drop for Premiere Pro");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "Quick Drop");
            k.SetValue("DisplayIcon", helperExe);
            k.SetValue("UninstallString", "\"" + uninst + "\" /uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        bool premiereOpen = Process.GetProcesses().Length > 0 && Array.Exists(Process.GetProcesses(),
            p => { try { return p.ProcessName.StartsWith("Adobe Premiere Pro"); } catch { return false; } });
        if (premiereOpen) Process.Start(new ProcessStartInfo(helperExe) { UseShellExecute = true, WorkingDirectory = progDir });
        return "Installed!\n\n" +
               (premiereOpen ? "Premiere Pro is open: close it and open it again.\n" : "Now open Premiere Pro.\n") +
               "Quick Drop opens and closes together with Premiere Pro.\n\n" +
               "Add your folders in Window > Extensions > Quick Drop,\nthen press Ctrl + Space on the timeline.";
    }

    static string DoUninstall()
    {
        KillHelper();
        if (Directory.Exists(extDir)) Directory.Delete(extDir, true);
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue("QuickDrop", false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstKey, false);
        // Ye setup khud progDir mein chal raha ho sakta hai: band hone ke baad folder hatao
        Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + progDir + "\"")
        { CreateNoWindow = true, UseShellExecute = false });
        return "Quick Drop has been removed.\nRestart Premiere Pro to remove it from the menu too.";
    }
}
