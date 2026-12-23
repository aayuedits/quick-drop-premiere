// Quick Drop popup: Ctrl+Space pe turant khulne wali search window (Windows ki apni window, Premiere ki web window nahi).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(24, 25, 30), Bg2 = Color.FromArgb(34, 36, 43), Bg3 = Color.FromArgb(48, 51, 61),
        Line = Color.FromArgb(56, 59, 70), Tx = Color.FromArgb(240, 241, 245), Tx2 = Color.FromArgb(184, 188, 200), Tx3 = Color.FromArgb(138, 143, 158),
        Acc = Color.FromArgb(47, 140, 255), Sel = Color.FromArgb(38, 66, 110), Err = Color.FromArgb(255, 110, 110), Ok = Color.FromArgb(90, 200, 140),
        Fx = Color.FromArgb(127, 178, 255), Tr = Color.FromArgb(94, 214, 224), Sfx = Color.FromArgb(95, 211, 154), Mus = Color.FromArgb(200, 155, 255),
        Pre = Color.FromArgb(255, 170, 90), Fav = Color.FromArgb(255, 200, 87), Warn = Color.FromArgb(230, 185, 95);
    public static readonly Font Ui = new Font("Segoe UI", 9.5f), UiBig = new Font("Segoe UI", 13f), UiSmall = new Font("Segoe UI", 8.25f), UiBold = new Font("Segoe UI Semibold", 9.5f);

    public static Color ColorOf(Item it)
    {
        switch (it.Type) { case "fx": return Fx; case "tr": return Tr; case "pre": return Pre; case "sfx": return Sfx; case "mus": return Mus; default: return it.Kind == "mus" ? Mus : Sfx; }
    }

    public static Color ChipColor(string key)
    {
        switch (key) { case "fx": return Fx; case "tr": return Tr; case "pre": return Pre; case "sfx": return Sfx; case "mus": return Mus; case "fav": return Fav; default: return Tx; }
    }
    public static Color Mix(Color a, Color b, double w) { return Color.FromArgb((int)(a.R + (b.R - a.R) * w), (int)(a.G + (b.G - a.G) * w), (int)(a.B + (b.B - a.B) * w)); }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
    public static void DarkScroll(Control c)
    {
        if (c.IsHandleCreated) SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
        c.HandleCreated += delegate { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); };
    }

    /* star: bhara hua = favourite */
    public static void DrawStar(Graphics g, Rectangle r, bool on, bool hot)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var pts = new PointF[10]; float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f + 0.5f;
        for (int i = 0; i < 10; i++) { double a = -Math.PI / 2 + i * Math.PI / 5, rad = i % 2 == 0 ? 8.5 : 3.8; pts[i] = new PointF(cx + (float)(Math.Cos(a) * rad), cy + (float)(Math.Sin(a) * rad)); }
        if (on) using (var b = new SolidBrush(Fav)) g.FillPolygon(b, pts);
        else using (var p = new Pen(hot ? Fav : Tx3, 1.4f) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, pts);
    }

    public static Icon AppIcon()
    {
        var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Acc)) g.FillEllipse(b, 1, 1, 30, 30);
            g.FillPolygon(Brushes.White, new[] { new Point(18, 4), new Point(8, 18), new Point(15, 18), new Point(13, 28), new Point(24, 13), new Point(17, 13) });
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath(); float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    /* chhote icons, code se (koi file nahi) */
    public static void DrawIcon(Graphics g, Item it, Rectangle r, Color c)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(c, 1.6f))
        {
            int x = r.X, y = r.Y, w = r.Width, h = r.Height;
            switch (it.Type)
            {
                case "fx":
                    g.DrawLine(pen, x + 2, y + 4, x + w - 2, y + 4); g.DrawLine(pen, x + 2, y + h / 2, x + w - 2, y + h / 2); g.DrawLine(pen, x + 2, y + h - 4, x + w - 2, y + h - 4);
                    using (var b = new SolidBrush(c)) { g.FillEllipse(b, x + w - 7, y + 2, 4, 4); g.FillEllipse(b, x + 3, y + h / 2 - 2, 4, 4); g.FillEllipse(b, x + w / 2, y + h - 6, 4, 4); }
                    break;
                case "tr":
                    g.DrawLine(pen, x + 2, y + 5, x + w - 2, y + 5); g.DrawLine(pen, x + w - 5, y + 2, x + w - 2, y + 5); g.DrawLine(pen, x + w - 5, y + 8, x + w - 2, y + 5);
                    g.DrawLine(pen, x + 2, y + h - 5, x + w - 2, y + h - 5); g.DrawLine(pen, x + 5, y + h - 8, x + 2, y + h - 5); g.DrawLine(pen, x + 5, y + h - 2, x + 2, y + h - 5);
                    break;
                case "pre":
                    g.DrawRectangle(pen, x + 3, y + 2, w - 6, h - 4); g.DrawLine(pen, x + 6, y + 6, x + w - 6, y + 6); g.DrawLine(pen, x + 6, y + 10, x + w - 6, y + 10);
                    break;
                case "sfx":
                    g.DrawLines(pen, new[] { new Point(x + 1, y + h / 2), new Point(x + 4, y + h / 2), new Point(x + 6, y + 2), new Point(x + 9, y + h - 2), new Point(x + 12, y + 4), new Point(x + 14, y + h / 2), new Point(x + w - 1, y + h / 2) });
                    break;
                case "mus":
                    g.DrawEllipse(pen, x + 2, y + h - 6, 5, 4); g.DrawEllipse(pen, x + w - 7, y + h - 8, 5, 4); g.DrawLines(pen, new[] { new Point(x + 7, y + h - 4), new Point(x + 7, y + 3), new Point(x + w - 2, y + 1), new Point(x + w - 2, y + h - 6) });
                    break;
                default:
                    using (var p = Round(new RectangleF(x + 1, y + 3, w - 2, h - 5), 2)) g.DrawPath(pen, p);
                    g.DrawLine(pen, x + 1, y + 6, x + w / 2 - 1, y + 6);
                    break;
            }
        }
    }
}

/* MCI se sound preview (wav + mp3, bina kisi extra cheez ke) */
public static class Preview
{
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int mciSendString(string cmd, StringBuilder ret, int len, IntPtr cb);
    public static string Playing;
    public static void Play(string path)
    {
        Stop();
        if (mciSendString("open \"" + path + "\" type mpegvideo alias qdprev", null, 0, IntPtr.Zero) != 0) return;
        mciSendString("play qdprev", null, 0, IntPtr.Zero);
        Playing = path;
    }
    public static void Stop() { mciSendString("close qdprev", null, 0, IntPtr.Zero); Playing = null; }
    public static bool Toggle(string path) { if (Playing == path) { Stop(); return false; } Play(path); return true; }
}

/* gol, rangeen tab */
public class Chip : Control
{
    public string Key; bool on, hot;
    public bool On { get { return on; } set { on = value; Invalidate(); } }
    public Chip(string key, string text)
    {
        Key = key; Text = text; Font = Theme.UiBold; Cursor = Cursors.Hand; Margin = new Padding(0, 0, 6, 0); BackColor = Theme.Bg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); SetStyle(ControlStyles.Selectable, false);
        Size = new Size(TextRenderer.MeasureText(text, Font).Width + 18, 28);
    }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var c = Theme.ChipColor(Key); var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Bg);
        using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), 13))
        {
            using (var b = new SolidBrush(on ? c : Theme.Mix(Theme.Bg, c, hot ? 0.28 : 0.15))) g.FillPath(b, p);
            if (!on) using (var pen = new Pen(Theme.Mix(Theme.Bg, c, 0.42))) g.DrawPath(pen, p);
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 1, Height - 1), on ? Color.FromArgb(18, 19, 23) : Theme.Mix(c, Color.White, 0.25), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

public class PopupForm : Form
{
    readonly TextBox q = new TextBox();
    readonly ListBox list = new ListBox();
    readonly Label scope = new Label(), msg = new Label(), gear = new Label();
    readonly FlowLayoutPanel chips = new FlowLayoutPanel();
    static readonly string[] ChipKeys = { "all", "fx", "tr", "pre", "sfx", "mus", "fav" };
    static readonly string[] ChipNames = { "All", "Effects", "Transitions", "Presets", "SFX", "Songs", "Favourites" };
    string filter = "all";
    Item scopeDir;
    List<Item> shown = new List<Item>();
    IntPtr premiere;
    bool busy, dirty = true;
    List<Item> all = new List<Item>();

    public PopupForm()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Bg; ForeColor = Theme.Tx; Font = Theme.Ui; Size = new Size(680, 486); KeyPreview = true;
        Padding = new Padding(1);

        var top = new Panel { Dock = DockStyle.Top, Width = 678, Height = 52, BackColor = Theme.Bg };
        var icon = new Label { Text = "⌕", Font = new Font("Segoe UI Symbol", 15f), ForeColor = Theme.Tx2, AutoSize = false, Size = new Size(30, 50), TextAlign = ContentAlignment.MiddleCenter, Location = new Point(8, 0) };
        scope.AutoSize = true; scope.Font = Theme.Ui; scope.BackColor = Theme.Sel; scope.ForeColor = Theme.Tx; scope.Padding = new Padding(8, 3, 8, 3); scope.Location = new Point(42, 14); scope.Visible = false; scope.Cursor = Cursors.Hand;
        scope.Click += delegate { ExitScope(); };
        q.BorderStyle = BorderStyle.None; q.BackColor = Theme.Bg; q.ForeColor = Theme.Tx; q.Font = Theme.UiBig; q.Location = new Point(42, 13); q.Width = 580;
        q.TextChanged += delegate { Draw(); };
        var esc = new Label { Text = "Esc", Font = Theme.UiSmall, ForeColor = Theme.Tx3, AutoSize = true, Location = new Point(640, 18), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        top.Controls.AddRange(new Control[] { icon, scope, q, esc });

        chips.Dock = DockStyle.Top; chips.Height = 42; chips.Padding = new Padding(12, 6, 8, 6); chips.BackColor = Theme.Bg; chips.WrapContents = false;
        for (int i = 0; i < ChipKeys.Length; i++)
        {
            var c = new Chip(ChipKeys[i], ChipNames[i]);
            c.Click += delegate (object s, EventArgs e) { SetFilter(((Chip)s).Key); };
            chips.Controls.Add(c);
        }

        var sep1 = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Line };
        var foot = new Panel { Dock = DockStyle.Bottom, Width = 678, Height = 36, BackColor = Theme.Bg };
        var keys = new Label { Text = "Enter  apply    Ctrl Enter  apply and stay    Tab  preview    ★  favourite", Font = Theme.UiSmall, ForeColor = Theme.Tx3, AutoSize = true, Location = new Point(14, 11) };
        msg.AutoSize = false; msg.TextAlign = ContentAlignment.MiddleRight; msg.Font = Theme.UiSmall; msg.Size = new Size(190, 36); msg.Location = new Point(392, 0); msg.AutoEllipsis = true; msg.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        gear.Text = "⚙ Settings"; gear.Font = Theme.UiSmall; gear.ForeColor = Theme.Tx2; gear.AutoSize = true; gear.Location = new Point(592, 10); gear.Cursor = Cursors.Hand; gear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        gear.Click += delegate { OpenSettings(); };
        foot.Controls.AddRange(new Control[] { keys, msg, gear });
        var sep2 = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Line };

        list.Dock = DockStyle.Fill; list.BorderStyle = BorderStyle.None; list.BackColor = Theme.Bg; list.ForeColor = Theme.Tx;
        list.DrawMode = DrawMode.OwnerDrawFixed; list.ItemHeight = 36; list.IntegralHeight = false; list.Font = Theme.Ui;
        list.DrawItem += DrawRow;
        list.MouseUp += ListClick;
        list.MouseMove += delegate (object s, MouseEventArgs e)
        {
            int i = list.IndexFromPoint(e.Location); bool star = i >= 0 && i < shown.Count && Parts(shown[i], list.GetItemRectangle(i)).Star.Contains(e.Location);
            int now = star ? i : -1; if (now == hotStar) return;
            int was = hotStar; hotStar = now; list.Cursor = star ? Cursors.Hand : Cursors.Default;
            foreach (int k in new[] { was, now }) if (k >= 0 && k < shown.Count) list.Invalidate(list.GetItemRectangle(k));
        };
        Theme.DarkScroll(list);
        var listWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 4), BackColor = Theme.Bg };
        listWrap.Controls.Add(list);

        Controls.Add(listWrap); Controls.Add(sep2); Controls.Add(foot); Controls.Add(chips); Controls.Add(sep1); Controls.Add(top);
        PaintChips();
        Store.Changed += delegate { dirty = true; if (Visible) BeginInvoke((MethodInvoker)Draw); };
        /* Bahar click = band. Deactivate event pe bharosa nahi: khulte waqt focus hilta hai aur popup turant band ho jaata tha. */
        focusWatch.Tick += delegate
        {
            if (!Visible) { focusWatch.Stop(); return; }
            if (Native.GetForegroundWindow() == Handle) { hadFocus = true; return; }
            if (hadFocus && sinceShow.ElapsedMilliseconds > 500) { HidePopup(); return; }
            if (sinceShow.ElapsedMilliseconds < 2000) { Native.ForceForeground(Handle); Activate(); q.Focus(); }
            else HidePopup();
        };
    }
    readonly System.Windows.Forms.Timer focusWatch = new System.Windows.Forms.Timer { Interval = 80 };
    readonly System.Diagnostics.Stopwatch sinceShow = new System.Diagnostics.Stopwatch();
    bool hadFocus;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.ExStyle |= 0x80; return cp; } // drop shadow, tool window
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.DarkWindow(Handle, true); }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var p = new Pen(Theme.Line)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
    }

    /* ---------- dikhana / chupana ---------- */
    public void ShowFor(IntPtr premiereWnd)
    {
        if (Visible) { HidePopup(); return; }
        premiere = premiereWnd;
        Store.RefreshIfChanged();
        var r = Native.RootRect(premiereWnd);
        var scr = Screen.FromRectangle(r).WorkingArea;
        int x = r.Left + (r.Width - Width) / 2, y = r.Top + Math.Max(60, r.Height / 5);
        x = Math.Max(scr.Left, Math.Min(x, scr.Right - Width)); y = Math.Max(scr.Top, Math.Min(y, scr.Bottom - Height));
        Location = new Point(x, y);
        if (scopeDir != null) ExitScope(false);
        q.Text = ""; Say("", false); filter = "all"; PaintChips();
        Draw();
        hadFocus = false; sinceShow.Restart();
        Show();
        Native.ForceForeground(Handle);
        Activate(); q.Focus();
        focusWatch.Start();
    }
    public void HidePopup() { focusWatch.Stop(); Preview.Stop(); Hide(); }
    /* pehle Premiere ko saamne lao, phir popup chupao: warna Windows settings window ko aage le aata hai */
    void BackToPremiere() { focusWatch.Stop(); if (premiere != IntPtr.Zero) Native.ForceForeground(premiere); HidePopup(); }

    void OpenSettings() { HidePopup(); Program.ShowSettings(); }
    void Say(string t, bool err) { msg.Text = t; msg.ForeColor = err ? Theme.Err : Theme.Ok; }

    void PaintChips()
    {
        foreach (Chip c in chips.Controls) c.On = c.Key == filter;
    }
    void SetFilter(string f) { filter = f; PaintChips(); Draw(); q.Focus(); }

    /* ---------- search ---------- */
    int Score(Item it, string query)
    {
        int s;
        if (query.Length == 0) s = it.Type == "dir" ? (it.Depth == 1 ? 5 : -1) : 0;
        else if (it.Lower.StartsWith(query)) s = 100;
        else if (it.Lower.Contains(" " + query)) s = 90;
        else if (it.Lower.Contains(query)) s = 80;
        else
        {
            string hay = it.Lower + " " + (it.Cat ?? "").ToLowerInvariant() + " " + it.Tag.ToLowerInvariant();
            if (query.Split(' ').All(w => hay.Contains(w))) s = 60;
            else
            {
                string qq = query.Replace(" ", ""); int j = 0, gaps = 0, last = -1;
                for (int i = 0; i < it.Lower.Length && j < qq.Length; i++) if (it.Lower[i] == qq[j]) { if (last >= 0) gaps += i - last - 1; last = i; j++; }
                if (j < qq.Length || gaps > qq.Length * 3) return -1;
                s = 40 - gaps;
            }
        }
        if (s < 0) return -1;
        if (Store.Fav.Contains(it.Id)) s += 15;
        int ri = Store.Recent.IndexOf(it.Id); if (ri >= 0) s += 10 - Math.Min(ri, 9);
        return s;
    }
    bool Pass(Item it)
    {
        if (filter == "all") return true;
        if (filter == "fav") return Store.Fav.Contains(it.Id);
        if (it.Type == "dir") return it.Kind == filter;
        return it.Type == filter;
    }

    void Draw()
    {
        if (dirty) { all = Store.All(); dirty = false; }
        string query = q.Text.Trim().ToLowerInvariant();
        IEnumerable<Item> src;
        if (scopeDir != null)
        {
            var sd = scopeDir;
            src = all.Where(it => it.IsAudio && it.Root == sd.Root && (it.Dir == sd.Dir || it.Dir.StartsWith(sd.Dir + "\\")));
        }
        else if (query.Length == 0 && filter == "all")
        {
            var byId = new Dictionary<string, Item>();
            foreach (var it in all) byId[it.Id] = it;
            var res = new List<Item>();
            foreach (var id in Store.Recent.Concat(Store.Fav)) { Item it; if (byId.TryGetValue(id, out it) && !res.Contains(it)) res.Add(it); }
            if (res.Count == 0) res = all.Where(it => it.Type == "pre").Take(12).Concat(all.Where(it => it.Type == "dir" && it.Depth == 1).Take(20)).ToList();
            Fill(res);
            return;
        }
        else src = all.Where(Pass);

        var scored = new List<KeyValuePair<Item, int>>();
        foreach (var it in src)
        {
            int s = scopeDir != null && query.Length == 0 ? 0 : Score(it, query);
            if (s >= 0) scored.Add(new KeyValuePair<Item, int>(it, s));
        }
        scored.Sort((a, b) =>
        {
            int c = b.Value.CompareTo(a.Value);
            if (c != 0) return c;
            return query.Length > 0 ? a.Key.Name.Length.CompareTo(b.Key.Name.Length) : string.Compare(a.Key.Name, b.Key.Name, StringComparison.OrdinalIgnoreCase);
        });
        Fill(scored.Take(scopeDir != null ? 400 : 100).Select(kv => kv.Key).ToList());
    }

    void Fill(List<Item> items)
    {
        shown = items;
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var it in items) list.Items.Add(it);
        if (items.Count > 0) list.SelectedIndex = 0;
        list.EndUpdate();
        if (all.Count == 0) Say("Add your SFX and music folders in Settings", false);
        else if (items.Count == 0 && q.Text.Length > 0) Say("No results", true);
        else if (msg.ForeColor != Theme.Err || q.Text.Length == 0) Say("", false);
    }

    void DrawRow(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= shown.Count) return;
        var it = shown[e.Index]; var g = e.Graphics; var r = e.Bounds;
        bool sel = (e.State & DrawItemState.Selected) != 0;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Theme.Bg)) g.FillRectangle(bg, r);
        if (sel) using (var p = Theme.Round(new RectangleF(r.X, r.Y + 1, r.Width - 1, r.Height - 2), 6)) using (var b = new SolidBrush(Theme.Sel)) g.FillPath(b, p);
        var col = Theme.ColorOf(it);
        Theme.DrawIcon(g, it, new Rectangle(r.X + 10, r.Y + 9, 17, 16), col);
        int x = r.X + 38;
        string name = it.Name;
        var nameSize = TextRenderer.MeasureText(g, name, Theme.Ui);
        var pt = Parts(it, r);
        bool drag = it.NeedsDrag;
        int right = drag ? pt.Tag.X - 140 : pt.Tag.X - 8;   // text stops before the drag note / tag
        int maxName = Math.Min(r.Width - 330, right - x);
        TextRenderer.DrawText(g, name, it.Type == "dir" ? Theme.UiBold : Theme.Ui, new Rectangle(x, r.Y, Math.Min(nameSize.Width, maxName), r.Height), Theme.Tx, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        x += Math.Min(nameSize.Width, maxName) + 8;
        if (!string.IsNullOrEmpty(it.Cat) && right - x > 30)
        {
            int cw = Math.Min(150, right - x);
            TextRenderer.DrawText(g, it.Cat, Theme.UiSmall, new Rectangle(x, r.Y, cw, r.Height), Theme.Tx3, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            x += Math.Min(TextRenderer.MeasureText(g, it.Cat, Theme.UiSmall).Width, cw) + 8;
        }
        using (var p = Theme.Round(pt.Tag, 9)) using (var b = new SolidBrush(Theme.Mix(sel ? Theme.Sel : Theme.Bg, col, 0.2))) g.FillPath(b, p);
        TextRenderer.DrawText(g, TagOf(it), Theme.UiSmall, pt.Tag, Theme.Mix(col, Color.White, 0.2), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (drag)   // a light note at the side: Premiere has to add this one, by a drag from the Effects panel
            TextRenderer.DrawText(g, "⚠ Drag in Premiere", Theme.UiSmall, new Rectangle(pt.Tag.X - 132, r.Y, 126, r.Height), Theme.Warn, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
        if (it.IsAudio)
        {
            bool playing = Preview.Playing == it.Path;
            TextRenderer.DrawText(g, playing ? "■" : "▶", Theme.Ui, pt.Play, playing ? Theme.Sfx : Theme.Tx2, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
        if (it.Type != "dir") Theme.DrawStar(g, pt.Star, Store.Fav.Contains(it.Id), hotStar == e.Index);
    }

    /* row ke hisse: draw aur click dono yahi use karte hain */
    struct RowParts { public Rectangle Star, Tag, Play; }
    static string TagOf(Item it) { return it.Type == "dir" ? "Folder ›" : it.Tag; }
    static RowParts Parts(Item it, Rectangle r)
    {
        int w = TextRenderer.MeasureText(TagOf(it), Theme.UiSmall).Width + 14;
        var p = new RowParts { Star = new Rectangle(r.Right - 38, r.Y, 32, r.Height) };
        p.Tag = new Rectangle(p.Star.X - w - 4, r.Y + 8, w, r.Height - 16);
        p.Play = new Rectangle(p.Tag.X - 34, r.Y, 30, r.Height);
        return p;
    }

    int hotStar = -1, lastClick = -1;
    void ListClick(object sender, MouseEventArgs e)
    {
        int i = list.IndexFromPoint(e.Location);
        if (i < 0 || i >= shown.Count) return;
        var it = shown[i]; var p = Parts(it, list.GetItemRectangle(i));
        if (it.Type != "dir" && p.Star.Contains(e.Location)) { ToggleFav(it); lastClick = -1; q.Focus(); return; }
        if (it.IsAudio && p.Play.Contains(e.Location)) { DoPreview(it); lastClick = -1; q.Focus(); return; }
        if (lastClick == i) { Apply(it, (ModifierKeys & Keys.Control) != 0); lastClick = -1; return; }
        lastClick = i; q.Focus();
    }

    void ToggleFav(Item it)
    {
        if (it == null || it.Type == "dir") return;
        bool on = Store.ToggleFav(it);
        if (filter == "fav") { int at = list.SelectedIndex; Draw(); if (shown.Count > 0) list.SelectedIndex = Math.Min(Math.Max(at, 0), shown.Count - 1); }
        Say(on ? "Added to favourites" : "Removed from favourites", false);
        list.Invalidate();
    }
    Item Cur { get { int i = list.SelectedIndex; return i >= 0 && i < shown.Count ? shown[i] : null; } }

    void DoPreview(Item it)
    {
        if (it == null || !it.IsAudio) return;
        Preview.Toggle(it.Path); list.Invalidate();
    }

    void EnterScope(Item dir)
    {
        scopeDir = dir; scope.Text = dir.Name + "  ✕"; scope.Visible = true;
        q.Left = scope.Right + 8; q.Width = Width - q.Left - 60;
        q.Text = ""; Draw(); q.Focus();
    }
    void ExitScope(bool redraw = true)
    {
        scopeDir = null; scope.Visible = false; q.Left = 42; q.Width = 580;
        q.Text = ""; if (redraw) Draw(); q.Focus();
    }

    void Apply(Item it, bool stay)
    {
        if (it == null || busy) return;
        if (it.Type == "dir") { EnterScope(it); return; }
        if (it.NeedsDrag) { FindForDrag(it); return; }
        busy = true;
        string query = q.Text;
        if (stay) Say("Applying " + it.Name + "...", false); else BackToPremiere();
        ThreadPool.QueueUserWorkItem(delegate
        {
            string r;
            if (it.IsAudio) r = Bridge.Run("qdInsert", it.Path);
            else if (it.Type == "pre") { string pj = Store.PresetJson(it); r = pj == null ? "ERR:Couldn't read this preset. Open Settings and press Scan effects." : Bridge.RunJson("qdApplyPreset", pj); }
            else r = Bridge.Run("qdApply", it.Kind, it.Name);
            BeginInvoke((MethodInvoker)delegate
            {
                busy = false;
                if (r.StartsWith("OK"))
                {
                    Store.Remember(it);
                    if (stay && Visible) { Say(r.StartsWith("OK:WARN:") ? "Applied, with a note" : "Applied " + it.Name, false); if (!r.StartsWith("OK:WARN:")) return; }
                    if (r.StartsWith("OK:WARN:")) Program.Balloon(r.Substring(8), false);
                    return;
                }
                string err = r.StartsWith("ERR:") ? r.Substring(4) : "Premiere Pro refused: " + r;
                if (stay && Visible) { Say(err, true); return; }
                ShowFor(premiere);
                q.Text = query; q.SelectionStart = q.Text.Length;
                Say(err, true);
            });
        });
    }

    /* Presets with a mask or binary settings: only Premiere adds them exactly, so put the preset in the Effects panel for one drag */
    void FindForDrag(Item it)
    {
        busy = true;
        IntPtr target = premiere;
        BackToPremiere();
        ThreadPool.QueueUserWorkItem(delegate
        {
            Thread.Sleep(250);
            string err = EffectsSearch.Show(target, it.Name);
            BeginInvoke((MethodInvoker)delegate
            {
                busy = false;
                Store.Remember(it);
                string why = "\"" + it.Name + "\" has " + (it.DragReason ?? "settings") + ", which only Premiere can add exactly. ";
                if (err == null) Program.Balloon(why + "It is now in the Effects panel: drag it onto the clip.", false);
                else Program.Balloon(why + err + " Then drag it from the Effects panel onto the clip.", true);
            });
        });
    }

    protected override bool ProcessCmdKey(ref Message m, Keys keyData)
    {
        Keys k = keyData & Keys.KeyCode; bool ctrl = (keyData & Keys.Control) != 0;
        if (k == Keys.Down) { if (list.SelectedIndex < shown.Count - 1) list.SelectedIndex++; return true; }
        if (k == Keys.Up) { if (list.SelectedIndex > 0) list.SelectedIndex--; return true; }
        if (k == Keys.PageDown) { list.SelectedIndex = Math.Min(shown.Count - 1, list.SelectedIndex + 8); return true; }
        if (k == Keys.PageUp) { list.SelectedIndex = Math.Max(0, list.SelectedIndex - 8); return true; }
        if (k == Keys.Enter) { Apply(Cur, ctrl); return true; }
        if (k == Keys.Tab) { DoPreview(Cur); return true; }
        if (k == Keys.Escape) { if (scopeDir != null) ExitScope(); else BackToPremiere(); return true; }
        if (k == Keys.Space && ctrl) { BackToPremiere(); return true; }
        if (k == Keys.Back && scopeDir != null && q.Text.Length == 0) { ExitScope(); return true; }
        if (k == Keys.Right && Cur != null && Cur.Type == "dir" && q.SelectionStart == q.Text.Length) { EnterScope(Cur); return true; }
        if (ctrl && k == Keys.F) { ToggleFav(Cur); return true; }
        if (ctrl && k == Keys.Oemcomma) { OpenSettings(); return true; }
        if (ctrl && k >= Keys.D1 && k <= Keys.D7) { SetFilter(ChipKeys[k - Keys.D1]); return true; }
        return base.ProcessCmdKey(ref m, keyData);
    }
}

/* Shows a preset in Premiere's Effects panel: Shift+7 (Effects panel), Shift+F (its search box), then puts the name in.
   It types nothing unless the search box really has the keyboard, so no timeline shortcut can fire by mistake. */
static class EffectsSearch
{
    [StructLayout(LayoutKind.Sequential)] struct GuiInfo { public int size, flags; public IntPtr active, focus, capture, menu, move, caret; public int l, t, r, b; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);

    static void Key(byte vk, bool shift)
    {
        if (shift) keybd_event(0x10, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, 0, UIntPtr.Zero); Thread.Sleep(30); keybd_event(vk, 0, 2, UIntPtr.Zero);
        if (shift) keybd_event(0x10, 0, 2, UIntPtr.Zero);
    }

    static IntPtr FocusedEdit(IntPtr premiere)
    {
        uint pid; uint thread = GetWindowThreadProcessId(premiere, out pid);
        var g = new GuiInfo(); g.size = Marshal.SizeOf(typeof(GuiInfo));
        if (!GetGUIThreadInfo(thread, ref g) || g.focus == IntPtr.Zero) return IntPtr.Zero;
        var cls = new StringBuilder(64); GetClassName(g.focus, cls, 64);
        return cls.ToString() == "Edit" && GetAncestor(g.focus, 2) == GetAncestor(premiere, 2) ? g.focus : IntPtr.Zero;
    }

    public static string Show(IntPtr premiere, string name)
    {
        if (premiere == IntPtr.Zero || Native.GetForegroundWindow() == IntPtr.Zero || !Native.IsPremiere(Native.GetForegroundWindow())) return "Premiere Pro wasn't in front.";
        IntPtr edit = IntPtr.Zero;
        for (int tries = 0; tries < 2 && edit == IntPtr.Zero; tries++)
        {
            /* a shortcut typed into a text box would become text: Escape only moves the focus out of it */
            for (int i = 0; i < 2 && FocusedEdit(premiere) != IntPtr.Zero; i++) { Key(0x1B, false); Thread.Sleep(150); }
            Key(0x37, true); Thread.Sleep(350);      // Shift+7: Effects panel
            Key(0x46, true); Thread.Sleep(250);      // Shift+F: its search box
            edit = FocusedEdit(premiere);
        }
        if (edit == IntPtr.Zero) return "Couldn't reach the Effects panel search (shortcuts Shift+7 and Shift+F). Type the name there yourself.";
        IntPtr r;
        SendMessageTimeout(edit, 0x00B1, IntPtr.Zero, new IntPtr(-1), 2, 1000, out r);   // select all
        SendMessageTimeout(edit, 0x00C2, new IntPtr(1), name, 2, 1000, out r);           // replace with the name
        return null;
    }
}