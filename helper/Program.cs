// Quick Drop helper: shortcut sunta hai, apna (native) popup aur settings window dikhata hai,
// aur Premiere ke andar ke chhote Quick Drop bridge se effects / SFX lagwata hai.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    public const int IpcPort = 47393;
    public static NotifyIcon Tray;
    public static PopupForm Popup;
    static SettingsForm settings;

    [STAThread]
    static void Main(string[] args)
    {
        bool wantSettings = args.Length > 0 && args[0].IndexOf("settings", StringComparison.OrdinalIgnoreCase) >= 0;
        bool first;
        var mutex = new Mutex(true, "QuickDropHelper_SingleInstance", out first);
        if (!first)
        {
            if (wantSettings) { try { new WebClient().DownloadString("http://127.0.0.1:" + IpcPort + "/settings"); } catch { } }
            return;
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Store.LoadConfig();
        Store.LoadState();
        Store.ReloadAllAsync();

        Popup = new PopupForm();
        var h = Popup.Handle;  // window bana do (dikhao nahi) taaki popup turant khule

        Tray = new NotifyIcon { Icon = Theme.AppIcon(), Visible = true, Text = "Quick Drop (" + Store.Hotkey + ")" };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Quick Drop settings", null, delegate { ShowSettings(); });
        menu.Items.Add("Quit Quick Drop", null, delegate { Tray.Visible = false; Application.Exit(); });
        Tray.ContextMenuStrip = menu;
        Tray.DoubleClick += delegate { ShowSettings(); };

        Hotkey.Install();
        StartIpc();
        if (wantSettings) Popup.BeginInvoke((MethodInvoker)ShowSettings);

        Lifetime.Start();
        Application.Run();
        Hotkey.Uninstall();
        Tray.Visible = false;
        GC.KeepAlive(mutex);
    }

    public static bool SettingsOpen { get { return settings != null && !settings.IsDisposed && settings.Visible; } }

    public static void ShowSettings()
    {
        if (settings == null || settings.IsDisposed) settings = new SettingsForm();
        if (!settings.Visible) settings.Show();
        if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
        /* Extensions menu wala chhota panel band hote hi Premiere khud ko aage le aata hai: thodi der sabse upar raho */
        var s = settings;
        s.TopMost = true;
        Native.ForceForeground(s.Handle);
        var t = new System.Windows.Forms.Timer { Interval = 1500 };
        t.Tick += delegate
        {
            t.Dispose();
            if (s.IsDisposed) return;
            s.TopMost = false;
            if (s.Visible && s.WindowState != FormWindowState.Minimized) { Native.ForceForeground(s.Handle); s.Activate(); }
        };
        t.Start();
    }

    public static void Balloon(string text, bool warn)
    {
        Tray.ShowBalloonTip(7000, "Quick Drop", text, warn ? ToolTipIcon.Warning : ToolTipIcon.Info);
    }

    /* Premiere ke andar ka Quick Drop panel "settings kholo" bolta hai: chhota local listener */
    static void StartIpc()
    {
        var t = new Thread(delegate ()
        {
            TcpListener l;
            try { l = new TcpListener(IPAddress.Loopback, IpcPort); l.Start(); } catch { return; }
            while (true)
            {
                try
                {
                    using (var c = l.AcceptTcpClient())
                    {
                        var s = c.GetStream();
                        var buf = new byte[2048];
                        int n = s.Read(buf, 0, buf.Length);
                        string req = Encoding.ASCII.GetString(buf, 0, n);
                        if (req.StartsWith("GET /settings")) Popup.BeginInvoke((MethodInvoker)ShowSettings);
                        var resp = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nAccess-Control-Allow-Origin: *\r\nContent-Length: 9\r\nConnection: close\r\n\r\nquickdrop");
                        s.Write(resp, 0, resp.Length);
                    }
                }
                catch { }
            }
        });
        t.IsBackground = true;
        t.Start();
    }
}

/* Quick Drop sirf Premiere ke saath chalta hai: Premiere band hua to ye bhi band.
   (Chalu karne ka kaam Premiere ke andar ka bridge karta hai.) */
static class Lifetime
{
    static System.Windows.Forms.Timer timer;
    static Process premiere;
    static bool seen;
    static int missing;

    public static void Start()
    {
        timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += delegate { Check(); };
        timer.Start();
    }

    static bool Running()
    {
        if (premiere != null)
        {
            try { if (!premiere.HasExited) return true; } catch { }
            premiere.Dispose(); premiere = null;
        }
        foreach (var p in Process.GetProcesses())
        {
            bool yes = false;
            try { yes = premiere == null && p.ProcessName.StartsWith("Adobe Premiere Pro", StringComparison.OrdinalIgnoreCase) && !p.HasExited; } catch { }
            if (yes) premiere = p; else p.Dispose();
        }
        return premiere != null;
    }

    static void Check()
    {
        if (Running()) { seen = true; missing = 0; return; }
        /* Premiere ke bina sirf settings kholi ho to window band hone tak ruko */
        if (!seen && Program.SettingsOpen) { missing = 0; return; }
        if (++missing < 2) return;
        timer.Stop();
        Application.Exit();
    }
}

/* Keyboard shortcut: Windows ka registered hotkey, sirf tab on jab Premiere saamne ho.
   (Low-level keyboard hook pehle tha: Windows use chupke se hata deta hai jab app thodi der busy ho.) */
static class Hotkey
{
    const int WM_HOTKEY = 0x312, ID = 1;
    const uint MOD_ALT = 1, MOD_CTRL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc fn, uint pid, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);

    class Sink : NativeWindow
    {
        public Sink() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY) { IntPtr fg = Native.GetForegroundWindow(); if (Native.IsPremiere(fg)) Program.Popup.ShowFor(fg); return; }
            base.WndProc(ref m);
        }
    }

    static Sink sink;
    static WinEventProc proc = delegate { Update(); };
    static IntPtr evHook;
    static System.Windows.Forms.Timer safety;
    static bool on, warned;
    static uint vk = 0x20, mods = MOD_CTRL;

    public static void Install()
    {
        Parse(Store.Hotkey);
        sink = new Sink();
        evHook = SetWinEventHook(3, 3, IntPtr.Zero, proc, 0, 0, 0);   // foreground window badli
        safety = new System.Windows.Forms.Timer { Interval = 700 };
        safety.Tick += delegate { Update(); };
        safety.Start();
        Update();
    }
    public static void Uninstall() { Off(); if (evHook != IntPtr.Zero) UnhookWinEvent(evHook); }

    static void Off() { if (on) { UnregisterHotKey(sink.Handle, ID); on = false; } }

    static void Update()
    {
        if (sink == null) return;
        bool want = Native.IsPremiere(Native.GetForegroundWindow());
        if (!want) { Off(); return; }
        if (on) return;
        on = RegisterHotKey(sink.Handle, ID, mods | MOD_NOREPEAT, vk);
        if (!on && !warned) { warned = true; Program.Balloon(Store.Hotkey + " is already used by another app. Choose another shortcut in Quick Drop settings.", true); }
    }

    public static void Parse(string hk)
    {
        uint m = 0, k = 0;
        foreach (var part in hk.Split('+'))
        {
            var p = part.Trim().ToLowerInvariant();
            if (p == "ctrl") m |= MOD_CTRL;
            else if (p == "shift") m |= MOD_SHIFT;
            else if (p == "alt") m |= MOD_ALT;
            else if (p == "space") k = 0x20;
            else if (p.Length == 1) k = (uint)char.ToUpperInvariant(p[0]);
        }
        if (k == 0 || m == 0) { k = 0x20; m = MOD_CTRL; }
        Off(); vk = k; mods = m; warned = false;
        if (Program.Tray != null) Program.Tray.Text = "Quick Drop (" + hk + ")";
        Update();
    }
}
static class Native
{
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr p, IntPtr min, IntPtr max);

    /* after loading, hand unused pages back to Windows (Quick Drop sits idle most of the time) */
    public static void TrimMemory()
    {
        try { using (var p = Process.GetCurrentProcess()) SetProcessWorkingSetSize(p.Handle, new IntPtr(-1), new IntPtr(-1)); } catch { }
    }

    static uint lastPid; static bool lastIs;
    public static bool IsPremiere(IntPtr h)
    {
        uint pid; GetWindowThreadProcessId(h, out pid);
        if (pid == 0) return false;
        if (pid == lastPid) return lastIs;
        bool yes = false;
        try { using (var p = Process.GetProcessById((int)pid)) yes = p.ProcessName.StartsWith("Adobe Premiere Pro", StringComparison.OrdinalIgnoreCase); } catch { }
        lastPid = pid; lastIs = yes;
        return yes;
    }

    public static Rectangle RootRect(IntPtr h)
    {
        RECT r;
        IntPtr root = GetAncestor(h, 2);
        if (root == IntPtr.Zero) root = h;
        if (!GetWindowRect(root, out r)) return Screen.PrimaryScreen.WorkingArea;
        return Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
    }

    public static void ForceForeground(IntPtr h)
    {
        IntPtr fg = GetForegroundWindow();
        uint pid;
        uint fgThread = GetWindowThreadProcessId(fg, out pid), me = GetCurrentThreadId();
        if (fgThread != me) AttachThreadInput(me, fgThread, true);
        BringWindowToTop(h);
        SetForegroundWindow(h);
        if (fgThread != me) AttachThreadInput(me, fgThread, false);
    }

    public static void DarkWindow(IntPtr h, bool rounded)
    {
        int on = 1; DwmSetWindowAttribute(h, 20, ref on, 4);           // dark title bar
        if (rounded) { int round = 2; DwmSetWindowAttribute(h, 33, ref round, 4); } // Windows 11 rounded corners
    }
}
