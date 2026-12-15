// Quick Drop settings: library folders (tree), sounds list, preview, shortcut, effects scan.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public class SettingsForm : Form
{
    readonly TreeView tree = new TreeView();
    readonly ListView files = new ListView();
    readonly TextBox find = new TextBox();
    readonly Label crumb = new Label(), status = new Label(), conn = new Label(), counts = new Label(), empty = new Label();
    readonly ComboBox hotkey = new ComboBox();
    List<Item> current = new List<Item>();
    int selRoot = -1; string selDir = "";

    public SettingsForm()
    {
        Text = "Quick Drop"; Icon = Theme.AppIcon(); BackColor = Theme.Bg; ForeColor = Theme.Tx; Font = Theme.Ui;
        Size = new Size(1000, 660); MinimumSize = new Size(640, 420); StartPosition = FormStartPosition.CenterScreen;

        /* ---- upar ki patti ---- */
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(12, 10, 12, 6), BackColor = Theme.Bg, WrapContents = false };
        var title = new Label { Text = "Quick Drop", Font = new Font("Segoe UI Semibold", 12.5f), ForeColor = Theme.Tx, AutoSize = true, Margin = new Padding(0, 4, 18, 0) };
        var addSfx = Btn("+ Add SFX folder", true); addSfx.Click += delegate { AddFolder("sfx"); };
        var addMus = Btn("+ Add music folder", false); addMus.Click += delegate { AddFolder("music"); };
        var remove = Btn("Remove folder", false); remove.Click += delegate { RemoveFolder(); };
        var gap = new Label { AutoSize = false, Width = 18 };
        var hkLabel = new Label { Text = "Shortcut", ForeColor = Theme.Tx2, AutoSize = true, Margin = new Padding(0, 7, 6, 0) };
        hotkey.DropDownStyle = ComboBoxStyle.DropDownList; hotkey.FlatStyle = FlatStyle.Flat; hotkey.BackColor = Theme.Bg3; hotkey.ForeColor = Theme.Tx; hotkey.Width = 130; hotkey.Margin = new Padding(0, 3, 14, 0);
        hotkey.Items.AddRange(new object[] { "Ctrl+Space", "Ctrl+Shift+Space", "Ctrl+Alt+Space", "Alt+Q", "Ctrl+Shift+F" });
        hotkey.SelectedItem = Store.Hotkey; if (hotkey.SelectedIndex < 0) hotkey.SelectedIndex = 0;
        hotkey.SelectedIndexChanged += delegate { Store.Hotkey = (string)hotkey.SelectedItem; Store.SaveConfig(); Hotkey.Parse(Store.Hotkey); Status("Shortcut is now " + Store.Hotkey); };
        var scan = Btn("Scan effects", false); scan.Click += delegate { ScanEffects(); };
        top.Controls.AddRange(new Control[] { title, addSfx, addMus, remove, gap, hkLabel, hotkey, scan });

        /* ---- neeche ki patti ---- */
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Theme.Bg2 };
        conn.AutoSize = true; conn.Location = new Point(12, 7); conn.Font = Theme.UiSmall;
        counts.AutoSize = true; counts.Location = new Point(200, 7); counts.Font = Theme.UiSmall; counts.ForeColor = Theme.Tx3;
        status.AutoSize = false; status.TextAlign = ContentAlignment.MiddleRight; status.Font = Theme.UiSmall; status.ForeColor = Theme.Ok; status.Dock = DockStyle.Right; status.Width = 420; status.Padding = new Padding(0, 0, 12, 0);
        bottom.Controls.AddRange(new Control[] { conn, counts, status });

        /* ---- baayein: folder tree ---- */
        tree.Dock = DockStyle.Fill; tree.BackColor = Theme.Bg; tree.ForeColor = Theme.Tx; tree.BorderStyle = BorderStyle.None; tree.Font = Theme.Ui;
        tree.FullRowSelect = true; tree.ShowLines = false; tree.HideSelection = false; tree.ItemHeight = 26; tree.Indent = 16; tree.ShowRootLines = true;
        tree.AfterSelect += delegate { SelectNode(tree.SelectedNode); };

        /* ---- daayein: sounds ---- */
        var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Bg, Padding = new Padding(12, 8, 12, 6) };
        crumb.Dock = DockStyle.Fill; crumb.TextAlign = ContentAlignment.MiddleLeft; crumb.ForeColor = Theme.Tx;
        find.Dock = DockStyle.Right; find.Width = 220; find.BackColor = Theme.Bg2; find.ForeColor = Theme.Tx; find.BorderStyle = BorderStyle.FixedSingle;
        find.TextChanged += delegate { ShowFiles(); };
        var play = Btn("▶ Preview", false); play.Dock = DockStyle.Right; play.Click += delegate { PreviewSel(); };
        var add = Btn("Add to timeline", true); add.Dock = DockStyle.Right; add.Click += delegate { AddSel(); };
        bar.Controls.AddRange(new Control[] { crumb, play, new Panel { Dock = DockStyle.Right, Width = 8 }, add, new Panel { Dock = DockStyle.Right, Width = 10 }, find });

        files.Dock = DockStyle.Fill; files.View = View.Details; files.FullRowSelect = true; files.BorderStyle = BorderStyle.None; files.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        files.BackColor = Theme.Bg; files.ForeColor = Theme.Tx; files.Font = Theme.Ui; files.MultiSelect = false; files.OwnerDraw = true;
        files.Columns.Add("Sound", 380); files.Columns.Add("Folder", 220); files.Columns.Add("Type", 70);
        files.DrawColumnHeader += (s, e) =>
        {
            using (var b = new SolidBrush(Theme.Bg2)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Theme.UiSmall, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height), Theme.Tx2, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        };
        files.DrawItem += (s, e) => { };
        files.DrawSubItem += (s, e) =>
        {
            bool sel = e.Item.Selected;
            using (var b = new SolidBrush(sel ? Theme.Sel : Theme.Bg)) e.Graphics.FillRectangle(b, e.Bounds);
            var it = (Item)e.Item.Tag;
            string txt = e.SubItem.Text;
            Color c = Theme.Tx;
            if (e.ColumnIndex == 0 && Preview.Playing == it.Path) { txt = "■  " + txt; c = Theme.Sfx; }
            else if (e.ColumnIndex == 0) txt = "▶  " + txt;
            if (e.ColumnIndex > 0) c = Theme.Tx3;
            TextRenderer.DrawText(e.Graphics, txt, Theme.Ui, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), c, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
        };
        files.MouseClick += (s, e) =>
        {
            var hit = files.HitTest(e.Location);
            if (hit.Item != null && hit.SubItem == hit.Item.SubItems[0] && e.X < 30) { PreviewItem((Item)hit.Item.Tag); }
        };
        files.DoubleClick += delegate { AddSel(); };
        files.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Space) { PreviewSel(); e.Handled = true; e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Enter) { AddSel(); e.Handled = true; }
        };
        files.Resize += delegate { if (files.Columns.Count == 3) files.Columns[0].Width = Math.Max(200, files.ClientSize.Width - 300); };

        empty.Dock = DockStyle.Fill; empty.TextAlign = ContentAlignment.MiddleCenter; empty.ForeColor = Theme.Tx2; empty.Font = new Font("Segoe UI", 11f);
        empty.Text = "Add your sound library\n\nClick  + Add SFX folder  or  + Add music folder  above.\nSub-folders (Pop, Whoosh, Riser...) show up on the left.";
        right.Controls.Add(files); right.Controls.Add(empty); right.Controls.Add(bar);

        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 280, BackColor = Theme.Line, SplitterWidth = 1, FixedPanel = FixedPanel.Panel1 };
        split.Panel1.BackColor = Theme.Bg; split.Panel2.BackColor = Theme.Bg;
        split.Panel1.Padding = new Padding(6, 6, 0, 6);
        split.Panel1.Controls.Add(tree); split.Panel2.Controls.Add(right);

        var line = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Line };
        Controls.Add(split); Controls.Add(line); Controls.Add(top); Controls.Add(bottom);

        Store.Changed += OnStoreChanged;
        FormClosed += delegate { Store.Changed -= OnStoreChanged; Preview.Stop(); };
        Shown += delegate { split.SplitterDistance = 280; BuildTree(); CheckConnection(); };
        var t = new System.Windows.Forms.Timer { Interval = 5000 }; t.Tick += delegate { CheckConnection(); }; t.Start();
        FormClosed += delegate { t.Dispose(); };
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); Native.DarkWindow(Handle, false);
        SendMessage(find.Handle, 0x1501, (IntPtr)1, "Filter sounds...");   // hint text
    }

    static Button Btn(string text, bool primary)
    {
        var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, Height = 30, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(6, 0, 6, 0), Cursor = Cursors.Hand,
            BackColor = primary ? Theme.Acc : Theme.Bg3, ForeColor = primary ? Color.White : Theme.Tx, UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    void OnStoreChanged() { if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)BuildTree); }
    void Status(string s) { status.Text = s; }

    void CheckConnection()
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            bool ok = Bridge.Ping();
            if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)delegate
            {
                conn.Text = ok ? "● Connected to Premiere Pro" : "● Premiere Pro not connected";
                conn.ForeColor = ok ? Theme.Ok : Theme.Err;
            });
        });
        counts.Text = Store.Effects.Count(x => x.Type == "fx") + " effects · " + Store.Effects.Count(x => x.Type == "tr") + " transitions · " + Store.Presets.Count + " presets";
    }

    /* ---------- tree ---------- */
    void BuildTree()
    {
        var lib = Store.Library;
        tree.BeginUpdate();
        var expanded = new HashSet<string>();
        Collect(tree.Nodes, expanded);
        string selKey = selRoot + "|" + selDir;
        tree.Nodes.Clear();
        TreeNode toSelect = null;
        foreach (var grp in new[] { new[] { "sfx", "SFX" }, new[] { "music", "MUSIC" } })
        {
            var head = new TreeNode(grp[1]) { ForeColor = Theme.Tx3, NodeFont = Theme.UiSmall, Tag = null };
            for (int r = 0; r < Store.Folders.Count; r++)
            {
                var f = Store.Folders[r];
                if (f.Type != grp[0]) continue;
                string name = System.IO.Path.GetFileName(f.Path.TrimEnd('\\')); if (string.IsNullOrEmpty(name)) name = f.Path;
                int total = lib.Count(x => x.IsAudio && x.Root == r);
                bool exists = System.IO.Directory.Exists(f.Path);
                var rootNode = new TreeNode(name + (exists ? "   " + total : "   (folder not found)")) { Tag = r + "|", ForeColor = exists ? Theme.Tx : Theme.Err, ToolTipText = f.Path };
                var dirs = lib.Where(x => x.Type == "dir" && x.Root == r).OrderBy(x => x.Dir, StringComparer.OrdinalIgnoreCase).ToList();
                var map = new Dictionary<string, TreeNode> { { "", rootNode } };
                foreach (var d in dirs)
                {
                    string parentDir = d.Dir.Contains("\\") ? d.Dir.Substring(0, d.Dir.LastIndexOf('\\')) : "";
                    TreeNode parent; if (!map.TryGetValue(parentDir, out parent)) parent = rootNode;
                    var n = new TreeNode(d.Name + "   " + d.Count) { Tag = r + "|" + d.Dir, ForeColor = Theme.Tx };
                    parent.Nodes.Add(n); map[d.Dir] = n;
                }
                head.Nodes.Add(rootNode);
                if (expanded.Contains(r + "|") || selRoot < 0) rootNode.Expand();
                foreach (var kv in map) if (expanded.Contains(r + "|" + kv.Key)) kv.Value.Expand();
                foreach (var kv in map) if ((string)kv.Value.Tag == selKey) toSelect = kv.Value;
            }
            if (head.Nodes.Count == 0) head.Nodes.Add(new TreeNode("No " + (grp[0] == "sfx" ? "SFX" : "music") + " folder yet") { ForeColor = Theme.Tx3, Tag = null });
            tree.Nodes.Add(head); head.Expand();
        }
        if (toSelect == null)
            foreach (TreeNode h in tree.Nodes)
            {
                foreach (TreeNode n in h.Nodes) if (n.Tag != null) { toSelect = n; break; }
                if (toSelect != null) break;
            }
        tree.EndUpdate();
        if (toSelect != null) tree.SelectedNode = toSelect; else SelectNode(null);
        CheckConnection();
    }
    static void Collect(TreeNodeCollection nodes, HashSet<string> set)
    {
        foreach (TreeNode n in nodes) { if (n.IsExpanded && n.Tag is string) set.Add((string)n.Tag); Collect(n.Nodes, set); }
    }

    void SelectNode(TreeNode n)
    {
        if (n == null || !(n.Tag is string)) { selRoot = Store.Folders.Count == 0 ? -1 : selRoot; ShowFiles(); return; }
        var key = (string)n.Tag; int bar = key.IndexOf('|');
        selRoot = int.Parse(key.Substring(0, bar)); selDir = key.Substring(bar + 1);
        ShowFiles();
    }

    void ShowFiles()
    {
        bool none = Store.Folders.Count == 0;
        empty.Visible = none; files.Visible = !none;
        if (none || selRoot < 0 || selRoot >= Store.Folders.Count) { crumb.Text = ""; files.Items.Clear(); return; }
        var f = Store.Folders[selRoot];
        string rootName = System.IO.Path.GetFileName(f.Path.TrimEnd('\\'));
        crumb.Text = rootName + (selDir.Length > 0 ? "  ›  " + selDir.Replace("\\", "  ›  ") : "");
        string q = find.Text.Trim().ToLowerInvariant();
        int r = selRoot; string d = selDir;
        current = Store.Library.Where(x => x.IsAudio && x.Root == r && (d.Length == 0 || x.Dir == d || x.Dir.StartsWith(d + "\\")) && (q.Length == 0 || x.Lower.Contains(q)))
            .OrderBy(x => x.Dir, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Take(3000).ToList();
        files.BeginUpdate();
        files.Items.Clear();
        foreach (var it in current)
        {
            string sub = it.Dir.Length > d.Length ? it.Dir.Substring(d.Length == 0 ? 0 : d.Length + 1).Replace("\\", " › ") : "";
            var li = new ListViewItem(new[] { it.Name, sub, it.Type == "mus" ? "Song" : "SFX" }) { Tag = it };
            files.Items.Add(li);
        }
        files.EndUpdate();
        if (files.Columns.Count == 3) files.Columns[0].Width = Math.Max(200, files.ClientSize.Width - 300);
    }

    Item SelItem { get { return files.SelectedItems.Count > 0 ? (Item)files.SelectedItems[0].Tag : null; } }
    void PreviewSel() { var it = SelItem; if (it != null) PreviewItem(it); }
    void PreviewItem(Item it) { Preview.Toggle(it.Path); files.Invalidate(); }
    void AddSel()
    {
        var it = SelItem; if (it == null) return;
        Status("Adding " + it.Name + "...");
        ThreadPool.QueueUserWorkItem(delegate
        {
            string r = Bridge.Run("qdInsert", it.Path);
            BeginInvoke((MethodInvoker)delegate
            {
                if (r.StartsWith("OK")) { Store.Remember(it); Status("Added " + it.Name + " at the playhead (" + r.Substring(3) + ")"); status.ForeColor = Theme.Ok; }
                else { Status(r.StartsWith("ERR:") ? r.Substring(4) : r); status.ForeColor = Theme.Err; }
            });
        });
    }

    /* ---------- folders ---------- */
    void AddFolder(string type)
    {
        string p = FolderPicker.Pick(Handle, type == "music" ? "Choose your music folder" : "Choose your SFX folder");
        if (p == null) return;
        p = p.TrimEnd('\\');
        if (Store.Folders.Any(x => string.Equals(x.Path, p, StringComparison.OrdinalIgnoreCase))) { Status("This folder is already added"); return; }
        Store.Folders.Add(new LibFolder { Path = p, Type = type });
        Store.SaveConfig();
        selRoot = Store.Folders.Count - 1; selDir = "";
        Status("Reading " + System.IO.Path.GetFileName(p) + "...");
        ThreadPool.QueueUserWorkItem(delegate { Store.ScanLibrary(); BeginInvoke((MethodInvoker)delegate { Status((type == "music" ? "Music" : "SFX") + " folder added"); }); });
    }
    void RemoveFolder()
    {
        if (selRoot < 0 || selRoot >= Store.Folders.Count) { Status("Select a folder on the left first"); return; }
        var f = Store.Folders[selRoot];
        if (MessageBox.Show(this, "Remove this folder from Quick Drop?\n\n" + f.Path + "\n\nNo files will be deleted.", "Quick Drop", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Store.Folders.RemoveAt(selRoot); Store.SaveConfig();
        selRoot = -1; selDir = "";
        ThreadPool.QueueUserWorkItem(delegate { Store.ScanLibrary(); BeginInvoke((MethodInvoker)delegate { Status("Folder removed (no files were deleted)"); }); });
    }

    void ScanEffects()
    {
        Status("Scanning effects in Premiere Pro...");
        ThreadPool.QueueUserWorkItem(delegate
        {
            string r = Bridge.Run("qdRefreshEffects");
            Thread.Sleep(300);
            Store.LoadEffects(); Store.LoadPresets();
            BeginInvoke((MethodInvoker)delegate { Status(r.StartsWith("OK") ? "Effects and presets updated" : (r.StartsWith("ERR:") ? r.Substring(4) : r)); CheckConnection(); });
        });
    }
}

/* Windows ka naya "Select folder" dialog */
public static class FolderPicker
{
    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class FileOpenDialogRCW { }
    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog
    {
        [PreserveSig] int Show(IntPtr parent);
        void SetFileTypes(uint c, IntPtr f); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i);
        void Advise(IntPtr p, out uint c); void Unadvise(uint c);
        void SetOptions(uint fos); void GetOptions(out uint fos);
        void SetDefaultFolder(IShellItem si); void SetFolder(IShellItem si); void GetFolder(out IShellItem si); void GetCurrentSelection(out IShellItem si);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string n); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string n);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string t); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string t);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string t); void GetResult(out IShellItem si);
        void AddPlace(IShellItem si, int fdap); void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string e);
        void Close(int hr); void SetClientGuid(ref Guid g); void ClearClientData(); void SetFilter(IntPtr f);
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv); void GetParent(out IShellItem si);
        void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        void GetAttributes(uint mask, out uint attrs); void Compare(IShellItem si, uint hint, out int order);
    }

    public static string Pick(IntPtr owner, string title)
    {
        try
        {
            var dlg = (IFileDialog)new FileOpenDialogRCW();
            dlg.SetOptions(0x20 | 0x40 | 0x800);  // pick folders, file system only, path must exist
            dlg.SetTitle(title);
            if (dlg.Show(owner) != 0) return null;
            IShellItem si; dlg.GetResult(out si);
            string path; si.GetDisplayName(0x80058000, out path);
            return path;
        }
        catch
        {
            using (var f = new FolderBrowserDialog { Description = title, ShowNewFolderButton = false })
                return f.ShowDialog() == DialogResult.OK ? f.SelectedPath : null;
        }
    }
}
