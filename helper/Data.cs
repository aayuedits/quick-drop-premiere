// Quick Drop data: settings, library (SFX/music), Premiere effects list, tumhare presets, favourites.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

public class Item
{
    public string Id, Name, Lower, Type, Kind, Path, Cat, Dir = "";
    public int Root = -1, Depth, Count;
    public Dictionary<string, object> Preset;   // sirf presets ke liye, only while reading the preset files
    public string PresetFile; public long PresetAt; public int PresetLen;   // where the preset's data sits in the disk cache (not kept in memory)
    public void KnowDrag(string reason) { dragReason = reason; dragKnown = true; }
    public string Tag { get { return Type == "fx" ? "Effect" : Type == "tr" ? "Transition" : Type == "pre" ? "Preset" : Type == "sfx" ? "SFX" : Type == "mus" ? "Song" : "Folder"; } }
    public bool IsAudio { get { return Type == "sfx" || Type == "mus"; } }
    /* What only Premiere can add: a mask, or binary settings (curves, colour wheels, text) that scripts can't carry */
    string dragReason; bool dragKnown;   // worked out once: the list draws it on every repaint
    public string DragReason
    {
        get
        {
            if (dragKnown) return dragReason;
            dragKnown = true;
            if (Type != "pre" || Preset == null || !Preset.ContainsKey("f")) return null;
            bool mask = false, bin = false;
            foreach (var f in (System.Collections.IList)Preset["f"]) { var d = f as Dictionary<string, object>; if (d == null) continue; if (d.ContainsKey("x") && d["x"] is bool && (bool)d["x"]) mask = true; if (d.ContainsKey("z")) bin = true; }
            dragReason = mask ? "a mask" : bin ? "curves or colour data" : null;
            return dragReason;
        }
    }
    public bool NeedsDrag { get { return Type == "pre" && DragReason != null; } }
}

public class LibFolder { public string Path, Type; }

public static class Store
{
    public static readonly string Dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "QuickDrop");
    static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    static readonly Regex AudioExt = new Regex(@"\.(wav|mp3|aif|aiff|m4a|flac|ogg|aac)$", RegexOptions.IgnoreCase);

    public static List<LibFolder> Folders = new List<LibFolder>();
    public static string Hotkey = "Ctrl+Space";
    public static List<string> Fav = new List<string>(), Recent = new List<string>();

    public static volatile List<Item> Effects = new List<Item>(), Library = new List<Item>(), Presets = new List<Item>();
    public static event Action Changed;
    static DateTime effectsTime, presetsTime;
    static string presetsFile;
    static readonly object scanLock = new object();
    static List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
    static Timer rescanTimer;

    public static Serialize Json = new Serialize();
    public class Serialize
    {
        public string To(object o) { return js.Serialize(o); }
        public T From<T>(string s) { return js.Deserialize<T>(s); }
    }

    static string F(string name) { return System.IO.Path.Combine(Dir, name); }
    static Dictionary<string, object> ReadObj(string name)
    {
        try { return js.Deserialize<Dictionary<string, object>>(File.ReadAllText(F(name))); } catch { return new Dictionary<string, object>(); }
    }
    static void WriteObj(string name, object o)
    {
        Directory.CreateDirectory(Dir);
        string tmp = F(name) + ".tmp";
        File.WriteAllText(tmp, js.Serialize(o));
        if (File.Exists(F(name))) File.Delete(F(name));
        File.Move(tmp, F(name));
    }

    /* ---------- settings ---------- */
    public static void LoadConfig()
    {
        var c = ReadObj("config.json");
        Folders = new List<LibFolder>();
        object fo;
        if (c.TryGetValue("folders", out fo) && fo is System.Collections.ArrayList)
            foreach (var x in (System.Collections.ArrayList)fo)
            {
                var d = x as Dictionary<string, object>;
                if (d != null && d.ContainsKey("path")) Folders.Add(new LibFolder { Path = d["path"] as string, Type = (d.ContainsKey("type") ? d["type"] as string : "sfx") == "music" ? "music" : "sfx" });
            }
        object hk;
        if (c.TryGetValue("hotkey", out hk) && hk is string && ((string)hk).Length > 0) Hotkey = (string)hk;
    }
    public static void SaveConfig()
    {
        WriteObj("config.json", new Dictionary<string, object> {
            { "folders", Folders.Select(f => new Dictionary<string, object> { { "path", f.Path }, { "type", f.Type } }).ToList() },
            { "hotkey", Hotkey } });
    }
    public static void LoadState()
    {
        var s = ReadObj("state.json");
        Fav = ToList(s, "fav"); Recent = ToList(s, "recent");
    }
    static List<string> ToList(Dictionary<string, object> d, string k)
    {
        var r = new List<string>(); object o;
        if (d.TryGetValue(k, out o) && o is System.Collections.ArrayList) foreach (var x in (System.Collections.ArrayList)o) if (x is string) r.Add((string)x);
        return r;
    }
    public static void SaveState() { try { WriteObj("state.json", new Dictionary<string, object> { { "fav", Fav }, { "recent", Recent } }); } catch { } }
    public static void Remember(Item it)
    {
        Recent.Remove(it.Id); Recent.Insert(0, it.Id);
        if (Recent.Count > 20) Recent.RemoveRange(20, Recent.Count - 20);
        SaveState();
    }
    public static bool ToggleFav(Item it)
    {
        bool had = Fav.Remove(it.Id);
        if (!had) Fav.Insert(0, it.Id);
        SaveState();
        return !had;
    }

    /* ---------- sab kuch load ---------- */
    public static void ReloadAllAsync()
    {
        ThreadPool.QueueUserWorkItem(delegate { LoadEffects(); ScanLibrary(); LoadPresets(); });
    }
    /* popup khulte waqt: kuch badla ho to chupke se update */
    public static void RefreshIfChanged()
    {
        ThreadPool.QueueUserWorkItem(delegate { LoadEffects(); LoadPresets(); });
    }
    static void Fire() { var c = Changed; if (c != null) try { c(); } catch { } }

    public static void LoadEffects()
    {
        try
        {
            var t = File.GetLastWriteTimeUtc(F("effects.json"));
            if (t == effectsTime) return;
            var d = ReadObj("effects.json");
            var list = new List<Item>();
            Add(list, d, "v", "fx", "Video"); Add(list, d, "a", "fx", "Audio"); Add(list, d, "vt", "tr", "Video"); Add(list, d, "at", "tr", "Audio");
            Effects = list; effectsTime = t; Fire();
        }
        catch { }
    }
    static void Add(List<Item> list, Dictionary<string, object> d, string k, string type, string cat)
    {
        object o;
        if (!d.TryGetValue(k, out o) || !(o is System.Collections.ArrayList)) return;
        var seen = new HashSet<string>();   // Premiere lists some names twice (two "Transform" effects): one row is enough, it applies the current one
        foreach (var x in (System.Collections.ArrayList)o)
        {
            var n = x as string; if (string.IsNullOrEmpty(n) || !seen.Add(n)) continue;
            list.Add(new Item { Id = k + ":" + n, Name = n, Lower = n.ToLowerInvariant(), Type = type, Kind = k, Cat = cat });
        }
    }

    /* ---------- SFX / music library ---------- */
    public static void ScanLibrary()
    {
        lock (scanLock)
        {
            var items = new List<Item>();
            var dirs = new Dictionary<string, Item>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int r = 0; r < Folders.Count; r++)
            {
                var root = Folders[r];
                if (!Directory.Exists(root.Path)) continue;
                string t = root.Type == "music" ? "mus" : "sfx";
                string rootName = System.IO.Path.GetFileName(root.Path.TrimEnd('\\'));
                if (string.IsNullOrEmpty(rootName)) rootName = root.Path;
                Walk(root.Path, delegate (string file, string dir)
                {
                    if (!seen.Add(file)) return;
                    string rel = dir.Length > root.Path.TrimEnd('\\').Length ? dir.Substring(root.Path.TrimEnd('\\').Length + 1) : "";
                    string name = System.IO.Path.GetFileNameWithoutExtension(file);
                    items.Add(new Item { Id = "f:" + file, Name = name, Lower = name.ToLowerInvariant(), Type = t, Path = file, Root = r, Dir = rel,
                        Cat = rel.Length > 0 ? System.IO.Path.GetFileName(dir) : rootName });
                    string acc = "";
                    foreach (var part in rel.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        acc = acc.Length > 0 ? acc + "\\" + part : part;
                        string key = r + "|" + acc;
                        Item di;
                        if (!dirs.TryGetValue(key, out di))
                        {
                            di = new Item { Id = "d:" + key, Name = part, Lower = part.ToLowerInvariant(), Type = "dir", Kind = t, Root = r, Dir = acc, Depth = acc.Split('\\').Length };
                            dirs[key] = di;
                        }
                        di.Count++;
                    }
                });
            }
            foreach (var di in dirs.Values) { di.Cat = di.Count + (di.Count == 1 ? " sound" : " sounds"); items.Add(di); }
            Library = items;
        }
        WatchFolders();
        Fire();
    }

    static void Walk(string root, Action<string, string> onFile)
    {
        var stack = new Stack<string>(); stack.Push(root);
        int n = 0;
        while (stack.Count > 0 && n < 80000)
        {
            string d = stack.Pop();
            try
            {
                foreach (var sub in Directory.GetDirectories(d))
                {
                    var nm = System.IO.Path.GetFileName(sub);
                    if (nm.StartsWith(".") || nm.StartsWith("$")) continue;
                    stack.Push(sub);
                }
                foreach (var f in Directory.GetFiles(d)) if (AudioExt.IsMatch(f)) { onFile(f, d); n++; }
            }
            catch { }
        }
    }

    static void WatchFolders()
    {
        foreach (var w in watchers) try { w.Dispose(); } catch { }
        watchers.Clear();
        foreach (var f in Folders)
        {
            if (!Directory.Exists(f.Path)) continue;
            try
            {
                var w = new FileSystemWatcher(f.Path) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                FileSystemEventHandler h = delegate { ScheduleRescan(); };
                w.Created += h; w.Deleted += h; w.Renamed += delegate { ScheduleRescan(); };
                w.EnableRaisingEvents = true;
                watchers.Add(w);
            }
            catch { }
        }
    }
    public static void ScheduleRescan()
    {
        if (rescanTimer != null) rescanTimer.Dispose();
        rescanTimer = new Timer(delegate { ScanLibrary(); }, null, 2500, Timeout.Infinite);
    }

    /* ---------- tumhare Premiere presets (Effect Presets and Custom Items.prfpset) ---------- */
    static string FindPresetsFile()
    {
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string root = System.IO.Path.Combine(docs, @"Adobe\Premiere Pro");
        if (!Directory.Exists(root)) return null;
        string best = null; DateTime bt = DateTime.MinValue;
        try
        {
            foreach (var ver in Directory.GetDirectories(root))
                foreach (var prof in Directory.GetDirectories(ver, "Profile-*"))
                {
                    var f = System.IO.Path.Combine(prof, "Effect Presets and Custom Items.prfpset");
                    if (File.Exists(f) && File.GetLastWriteTimeUtc(f) > bt) { bt = File.GetLastWriteTimeUtc(f); best = f; }
                }
        }
        catch { }
        return best;
    }

    /* Premiere ke apne inbuilt presets (PiP, Blur, Bevel Edges, Solarize) */
    static readonly string[] FactoryFiles = { "Factory Presets.prfpset", "Lumetri Presets.prfpset" };
    static string FactoryDir()
    {
        try
        {
            string adobe = System.IO.Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Adobe");
            foreach (var dir in Directory.GetDirectories(adobe, "Adobe Premiere Pro*").OrderByDescending(x => x))
            {
                string d = System.IO.Path.Combine(dir, @"LocalizedPresets\en_US\Effect Presets");
                if (File.Exists(System.IO.Path.Combine(d, FactoryFiles[0]))) return d;
            }
        }
        catch { }
        return null;
    }
    static List<Item> LoadFactory(string d)
    {
        var list = new List<Item>();
        if (d == null) return list;
        foreach (var n in FactoryFiles)
            try { list.AddRange(ParsePresets(File.ReadAllText(System.IO.Path.Combine(d, n)))); } catch { }
        foreach (var it in list) { it.Id = "b:" + it.Id; it.Cat = "Premiere  ·  " + it.Cat; }
        return list;
    }

    /* Reading the preset files takes seconds and lots of memory, so it happens only when they change.
       The result goes to a disk cache: in memory stay just the names; a preset's settings are read when it is applied. */
    const string CacheFormat = "qd-presets-3";   // change when the reading of presets changes, so old caches are rebuilt
    static string CacheKey(string user, DateTime t, string fdir)
    {
        var k = new System.Text.StringBuilder(CacheFormat).Append('|').Append(user).Append('|').Append(t.Ticks);
        if (fdir != null) foreach (var n in FactoryFiles) { string p = System.IO.Path.Combine(fdir, n); k.Append('|').Append(p).Append('|').Append(File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0); }
        return k.ToString();
    }

    static List<Item> ReadIndex(string key)
    {
        try
        {
            var d = ReadObj("presets.index.json");
            object k, file, items;
            if (!d.TryGetValue("key", out k) || (k as string) != key || !d.TryGetValue("file", out file) || !d.TryGetValue("items", out items)) return null;
            string cache = F(file as string ?? "");
            if (!File.Exists(cache)) return null;
            var list = new List<Item>();
            foreach (System.Collections.ArrayList r in (System.Collections.ArrayList)items)
            {
                string name = (string)r[1];
                var it = new Item { Id = (string)r[0], Name = name, Lower = name.ToLowerInvariant(), Type = "pre", Kind = "pre", Cat = (string)r[2],
                    PresetFile = cache, PresetAt = Convert.ToInt64(r[4]), PresetLen = Convert.ToInt32(r[5]) };
                it.KnowDrag(r[3] as string);
                list.Add(it);
            }
            return list;
        }
        catch { return null; }
    }

    static void WriteCache(List<Item> list, string key)
    {
        Directory.CreateDirectory(Dir);
        string name = "presets." + DateTime.UtcNow.Ticks + ".cache", path = F(name);
        var rows = new List<object>(); var at = new long[list.Count]; var len = new int[list.Count];
        try
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
                for (int i = 0; i < list.Count; i++)
                {
                    var it = list[i];
                    var drag = it.DragReason;   // worked out while the settings are still here
                    byte[] b = System.Text.Encoding.UTF8.GetBytes(js.Serialize(it.Preset));
                    at[i] = fs.Position; len[i] = b.Length;
                    fs.Write(b, 0, b.Length);
                    rows.Add(new object[] { it.Id, it.Name, it.Cat, drag, at[i], len[i] });
                }
        }
        catch { try { File.Delete(path); } catch { } return; }   // no cache: the settings simply stay in memory
        for (int i = 0; i < list.Count; i++) { list[i].PresetFile = path; list[i].PresetAt = at[i]; list[i].PresetLen = len[i]; list[i].Preset = null; }
        WriteObj("presets.index.json", new Dictionary<string, object> { { "key", key }, { "file", name }, { "items", rows } });
        foreach (var old in Directory.GetFiles(Dir, "presets.*.cache"))   // older caches (one may still be open: then it goes next time)
            if (!string.Equals(old, path, StringComparison.OrdinalIgnoreCase)) try { File.Delete(old); } catch { }
    }

    /* the preset's settings as JSON, read from the disk cache */
    public static string PresetJson(Item it)
    {
        try
        {
            if (it.PresetFile == null) return it.Preset != null ? js.Serialize(it.Preset) : null;
            var b = new byte[it.PresetLen];
            using (var fs = new FileStream(it.PresetFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                fs.Seek(it.PresetAt, SeekOrigin.Begin);
                int got = 0; while (got < b.Length) { int n = fs.Read(b, got, b.Length - got); if (n <= 0) return null; got += n; }
            }
            return System.Text.Encoding.UTF8.GetString(b);
        }
        catch { return null; }
    }

    public static void LoadPresets()
    {
        try
        {
            string f = FindPresetsFile();
            if (f == null) return;
            var t = File.GetLastWriteTimeUtc(f);
            if (f == presetsFile && t == presetsTime) return;
            string fdir = FactoryDir(), key = CacheKey(f, t, fdir);
            var list = ReadIndex(key);
            if (list == null)
            {
                list = ParsePresets(File.ReadAllText(f));
                var have = new HashSet<string>(list.Select(x => x.Id));
                list.AddRange(LoadFactory(fdir).Where(x => have.Add(x.Id)));
                MarkBinary(list);   // first, while every preset still has its own version layout
                Remap(list);
                WriteCache(list, key);
                /* a Regex keeps the last text it searched (here the whole preset file): point them at nothing */
                TopRx.Match(""); RefRx.Match(""); ParamRx.Match(""); PresetRefRx.Match("");
            }
            Presets = list; presetsFile = f; presetsTime = t; Fire();
            /* reading the preset files leaves big temporary text behind: give that memory back */
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Native.TrimMemory();
        }
        catch { }
    }

    /* Binary settings (Lumetri curves, colour wheels, text) contain zero characters, which can't travel through
       Premiere's script channel. Where such a setting differs from what nearly every preset has (the default),
       the preset is marked "z": Quick Drop then hands it to Premiere itself (Effects panel), so nothing is lost. */
    static bool HasZero(string b64)
    {
        if (b64 == null || b64.Length < 8) return false;
        byte[] b; try { b = Convert.FromBase64String(b64); } catch { return false; }
        for (int i = 0; i + 1 < b.Length - 2; i += 2) if (b[i] == 0 && b[i + 1] == 0) return true;   // the last pair may be the end of a text
        return false;
    }

    /* An effect can change between Premiere versions (Lumetri: 98 settings in old presets, 130 now). Premiere matches
       a preset's settings by their ParameterID, so Quick Drop moves old presets onto the newest layout it has seen. */
    static void Remap(List<Item> list)
    {
        var newest = new Dictionary<string, Dictionary<string, object>>();
        foreach (var it in list)
            foreach (Dictionary<string, object> f in (System.Collections.IList)it.Preset["f"])
            {
                string m = (string)f["m"]; Dictionary<string, object> best;
                if (!newest.TryGetValue(m, out best) || (int)f["c"] > (int)best["c"]) newest[m] = f;
            }
        var layouts = new Dictionary<string, Dictionary<int, int>>();
        foreach (var kv in newest)
        {
            var map = new Dictionary<int, int>();
            foreach (Dictionary<string, object> q in (System.Collections.IList)kv.Value["p"]) if (q.ContainsKey("pid")) map[(int)q["pid"]] = (int)q["i"];
            layouts[kv.Key] = map;
        }
        foreach (var it in list)
            foreach (Dictionary<string, object> f in (System.Collections.IList)it.Preset["f"])
            {
                string m = (string)f["m"]; var top = newest[m];
                if ((int)f["c"] == (int)top["c"]) continue;
                var map = layouts[m]; var ps = (System.Collections.IList)f["p"];
                var byOld = new Dictionary<int, int>(); bool usable = true;
                foreach (Dictionary<string, object> q in ps) { if (!q.ContainsKey("pid")) { usable = false; break; } }
                if (!usable || map.Count < 10) continue;   // not enough to go on: keep matching by name
                var keep = new List<Dictionary<string, object>>();
                foreach (Dictionary<string, object> q in ps)
                {
                    int ni; if (!map.TryGetValue((int)q["pid"], out ni)) continue;   // setting that no longer exists
                    byOld[(int)q["i"]] = ni; q["i"] = ni; keep.Add(q);
                }
                ps.Clear(); foreach (var q in keep) ps.Add(q);
                int v;
                if (byOld.TryGetValue((int)f["wi"], out v)) f["wi"] = v; else f["wi"] = -1;
                if (byOld.TryGetValue((int)f["wm"], out v)) f["wm"] = v; else f["wm"] = -1;
                var menus = new List<int>(); foreach (int mi in (List<int>)f["menus"]) if (byOld.TryGetValue(mi, out v)) menus.Add(v);
                f["menus"] = menus; f["c"] = top["c"];
            }
    }

    static void MarkBinary(List<Item> list)
    {
        var seen = new Dictionary<string, Dictionary<string, int>>();
        var hits = new List<Tuple<Dictionary<string, object>, string, string, Dictionary<string, object>>>();
        foreach (var it in list)
            foreach (Dictionary<string, object> f in (System.Collections.IList)it.Preset["f"])
                foreach (Dictionary<string, object> q in (System.Collections.IList)f["p"])
                {
                    if (!q.ContainsKey("t") || (string)q["t"] != "x" || !HasZero((string)q["v"])) continue;
                    string key = (string)f["m"] + "#" + f["c"] + "#" + q["i"], v = (string)q["v"];
                    Dictionary<string, int> c; if (!seen.TryGetValue(key, out c)) seen[key] = c = new Dictionary<string, int>();
                    int n; c.TryGetValue(v, out n); c[v] = n + 1;
                    hits.Add(Tuple.Create(f, key, v, q));
                }
        foreach (var h in hits)
        {
            var c = seen[h.Item2]; int total = c.Values.Sum(), best = c.Values.Max();
            bool isDefault = total >= 5 && c[h.Item3] == best && best * 2 > total;
            if (!isDefault) h.Item1["z"] = true;
            else ((System.Collections.IList)h.Item1["p"]).Remove(h.Item4);   // default anyway: a new effect already has it, and sending it could cut it short
        }
    }

    class Obj { public string Tag, Cls, Body; }
    static readonly Regex TopRx = new Regex("^\\t<(\\w+) ObjectID=\"(\\d+)\"(?: ClassID=\"([^\"]+)\")?[^>]*>(.*?)^\\t</\\1>", RegexOptions.Multiline | RegexOptions.Singleline);
    static readonly Regex RefRx = new Regex("<(?:Item|FilterPreset|Param) Index=\"(\\d+)\" ObjectRef=\"(\\d+)\"/>");
    static readonly Regex ParamRx = new Regex("<Param Index=\"(\\d+)\" ObjectRef=\"(\\d+)\"/>");
    static readonly Regex PresetRefRx = new Regex("<FilterPreset (?:Index=\"\\d+\" )?ObjectRef=\"(\\d+)\"/>");   // purane format mein Index nahi hota
    const string PresetClass = "025f59ac-1f29-42c0-9897-ada1059bd547";

    static string Tag1(string body, string tag)
    {
        var m = Regex.Match(body, "<" + tag + ">(.*?)</" + tag + ">", RegexOptions.Singleline);
        return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value) : null;
    }

    public static List<Item> ParsePresets(string xml)
    {
        var pool = new Dictionary<string, string>();   // same data in many presets: keep one copy
        var objs = new Dictionary<string, Obj>();
        foreach (Match m in TopRx.Matches(xml))
            objs[m.Groups[2].Value] = new Obj { Tag = m.Groups[1].Value, Cls = m.Groups[3].Value.ToLowerInvariant(), Body = m.Groups[4].Value };

        var parent = new Dictionary<string, string>();
        foreach (var kv in objs)
            if (kv.Value.Tag == "BinTreeItem")
                foreach (Match r in RefRx.Matches(kv.Value.Body)) parent[r.Groups[2].Value] = kv.Key;

        var list = new List<Item>();
        foreach (var kv in objs)
        {
            var o = kv.Value;
            if (o.Tag != "TreeItem" || o.Cls != PresetClass) continue;
            string name = (Tag1(o.Body, "Name") ?? "").Trim();
            var dm = Regex.Match(o.Body, "<Data ObjectRef=\"(\\d+)\"/>");
            Obj fpi;
            if (name.Length == 0 || !dm.Success || !objs.TryGetValue(dm.Groups[1].Value, out fpi) || fpi.Tag != "FilterPresetItem") continue;

            var filters = new List<Dictionary<string, object>>();
            foreach (Match r in PresetRefRx.Matches(fpi.Body))
            {
                Obj fp; if (!objs.TryGetValue(r.Groups[1].Value, out fp)) continue;
                var cm = Regex.Match(fp.Body, "<Component ObjectRef=\"(\\d+)\"/>");
                Obj comp; if (!cm.Success || !objs.TryGetValue(cm.Groups[1].Value, out comp)) continue;
                string kind = comp.Tag.StartsWith("Audio") ? "a" : "v";
                var ps = new List<Dictionary<string, object>>();
                int count = 0; string embedded = null; bool lumetri = (Tag1(fp.Body, "FilterMatchName") ?? "") == "AE.ADBE Lumetri";
                foreach (Match pr in ParamRx.Matches(comp.Body))
                {
                    Obj p; count++; if (!objs.TryGetValue(pr.Groups[2].Value, out p)) continue;
                    string ctl = Tag1(p.Body, "ParameterControlType"), keys = Tag1(p.Body, "IsTimeVarying") == "true" ? Tag1(p.Body, "Keyframes") : null;
                    Dictionary<string, object> val;
                    if (!string.IsNullOrEmpty(keys) && ctl != "5") val = new Dictionary<string, object> { { "kf", keys } };
                    else if (p.Tag.StartsWith("Arb"))
                    {
                        // plugin ka apna private data (Lumetri curves waghera); "/v4=" = khaali
                        var bm = Regex.Match(p.Body, "<StartKeyframeValue[^>]*>([^<]*)<");
                        if (!bm.Success || bm.Groups[1].Value.Length < 12) continue;
                        if (lumetri && (Tag1(p.Body, "Name") ?? "") == "Embedded LUTs" || bm.Groups[1].Value.Length > 400000) { embedded = bm.Groups[1].Value; if (lumetri) continue; }
                        val = new Dictionary<string, object> { { "t", "x" }, { "v", bm.Groups[1].Value.Length > 60000 ? "" : Intern(pool, bm.Groups[1].Value) } };   // bada LUT data Premiere ke script channel ko atka deta hai:   // base64
                    }
                    else val = ParseValue(Tag1(p.Body, "StartKeyframe"), ctl);
                    if (val == null) continue;
                    val["i"] = int.Parse(pr.Groups[1].Value);
                    val["n"] = Tag1(p.Body, "Name") ?? "";
                    int pid; if (int.TryParse(Tag1(p.Body, "ParameterID") ?? "", out pid)) val["pid"] = pid;
                    if (lumetri && (string)val["n"] == "Color Space") continue;   // Premiere picks this from the sequence (seen: preset 28, Premiere's own drop 26)
                    ps.Add(val);
                }
                if (embedded != null && lumetri && !Luts.Relink(embedded, ps)) ps.Add(new Dictionary<string, object> { { "t", "x" }, { "v", "" }, { "i", 0 }, { "n", "" } });
                string inputLut = lumetri ? Luts.InputLut(ps) : null;
                int lutAt = -1, lutMenu = -1;   // Basic Correction: the LUT file setting and the "Input LUT" menu after it
                if (inputLut != null)
                {
                    foreach (var q in ps) if (lutAt < 0 && q.ContainsKey("t") && (string)q["t"] == "x" && (int)q["i"] <= 8 && Luts.Text((string)q["v"]).EndsWith(inputLut)) lutAt = (int)q["i"];
                    foreach (var q in ps) if (lutAt >= 0 && lutMenu < 0 && (int)q["i"] > lutAt && (string)q["n"] == "Input LUT") lutMenu = (int)q["i"];
                }
                /* Every LUT / look file setting has a menu after it that must say "file" (1). Presets save it as 0. */
                var menus = new List<int>();
                if (lumetri)
                    foreach (var q in ps)
                    {
                        if (!q.ContainsKey("t") || (string)q["t"] != "x") continue;
                        string file = Luts.Text((string)q["v"]);
                        if (file.Length < 5 || file.IndexOf((char)46) < 0 || (file.IndexOf((char)92) < 0 && file.IndexOf((char)47) < 0)) continue;
                        var menu = ps.Where(m => (int)m["i"] > (int)q["i"] && ((string)m["n"] == "Input LUT" || (string)m["n"] == "Look")).OrderBy(m => (int)m["i"]).FirstOrDefault();
                        if (menu != null && !menus.Contains((int)menu["i"])) menus.Add((int)menu["i"]);
                    }
                filters.Add(new Dictionary<string, object> {
                    { "k", kind }, { "d", Tag1(comp.Body, "DisplayName") ?? "" }, { "m", Tag1(fp.Body, "FilterMatchName") ?? "" },
                    { "ty", int.Parse(Tag1(fp.Body, "Type") ?? "0") },                 // 0 scale, 1 anchor to in point, 2 anchor to out point
                    { "a", Tag1(fp.Body, "AnchorInPoint") ?? "0" }, { "o", Tag1(fp.Body, "AnchorOutPoint") ?? "0" }, { "c", count }, { "p", ps }, { "w", inputLut ?? "" }, { "x", comp.Body.Contains("<SubComponent ") }, { "wi", lutAt }, { "wm", lutMenu }, { "menus", menus },   // x: effect par mask hai
                    { "ch", kind == "a" ? Regex.Matches(Tag1(comp.Body, "AudioChannelLayout") ?? "", "channellabel").Count : 0 } });   // audio presets keep one copy per clip type (mono / stereo / 5.1); Premiere uses only the matching one
            }
            if (filters.Count == 0) continue;

            var path = new List<string>();
            string cur = kv.Key, par;
            while (parent.TryGetValue(cur, out par) && path.Count < 10)
            {
                Obj b; if (!objs.TryGetValue(par, out b)) break;
                string bn = (Tag1(b.Body, "Name") ?? "").Trim();
                if (bn.Length > 0 && bn != "Root") path.Insert(0, bn);
                cur = par;
            }
            string folder = string.Join(" / ", path);
            list.Add(new Item { Id = "p:" + folder + "/" + name, Name = name, Lower = name.ToLowerInvariant(), Type = "pre", Kind = "pre",
                Cat = path.Count > 0 ? path[path.Count - 1] : "Presets",
                Preset = new Dictionary<string, object> { { "name", name }, { "f", filters } } });
        }
        return list;
    }

    static string Intern(Dictionary<string, string> pool, string s) { string o; if (pool.TryGetValue(s, out o)) return o; pool[s] = s; return s; }

    static Dictionary<string, object> ParseValue(string startKey, string ctl)
    {
        if (string.IsNullOrEmpty(startKey)) return null;
        var parts = startKey.Split(',');
        if (parts.Length < 2) return null;
        string v = parts[1].Trim();
        if (v == "true" || v == "false") return new Dictionary<string, object> { { "t", "b" }, { "v", v == "true" } };
        if (v.Contains(":"))
        {
            var xy = v.Split(':'); double x, y;
            if (xy.Length == 2 && double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                return new Dictionary<string, object> { { "t", "p" }, { "v", new[] { x, y } } };
            return null;
        }
        if (ctl == "5")
        {
            ulong c;
            if (!ulong.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out c)) return null;
            return new Dictionary<string, object> { { "t", "c" }, { "v", new[] { (int)((c >> 56) & 0xFF), (int)((c >> 40) & 0xFF), (int)((c >> 24) & 0xFF), (int)((c >> 8) & 0xFF) } } };
        }
        double d;
        if (double.TryParse(v.TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d) && Math.Abs(d) < 1e15)
            return new Dictionary<string, object> { { "t", "n" }, { "v", d } };
        return null;
    }

    /* ---------- sab ek list mein (popup ke liye) ---------- */
    public static List<Item> All()
    {
        var r = new List<Item>(Effects.Count + Library.Count + Presets.Count);
        r.AddRange(Presets); r.AddRange(Effects); r.AddRange(Library);
        return r;
    }
}

/* Lumetri presets apni LUT files apne andar rakhte hain. Scripting se wo data nahi bheja ja sakta,
   isliye use .cube file bana ke effect ko usi file se jodte hain (asli file PC pe ho ya na ho). */
public static class Luts
{
    static readonly System.Text.Encoding Raw = System.Text.Encoding.GetEncoding(28591);   // byte = char, kuch nahi badalta

    public static bool Relink(string embeddedB64, List<Dictionary<string, object>> ps)
    {
        try
        {
            var look = ps.FirstOrDefault(p => p.ContainsKey("t") && (string)p["t"] == "x" && Raw.GetString(Head((string)p["v"])).StartsWith("<Lumetri>"));
            if (look == null) return false;
            string xml = Raw.GetString(Convert.FromBase64String((string)look["v"]));
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(xml, "<embeddedlut>\\s*<hash>([0-9A-Fa-f]{32})</hash>\\s*<filename>(.*?)</filename>", RegexOptions.Singleline)) names[m.Groups[1].Value] = m.Groups[2].Value;

            var data = Convert.FromBase64String(embeddedB64); int at = 0, done = 0;
            var moved = new Dictionary<string, string>();   // purana path -> naya path
            while (at + 20 <= data.Length)
            {
                string hash = BitConverter.ToString(data, at, 16).Replace("-", ""); int size = BitConverter.ToInt32(data, at + 16); at += 20;
                if (size <= 0 || at + size > data.Length) return false;
                string old; if (names.TryGetValue(hash, out old)) { string cube = WriteCube(data, at, size, hash, old); if (cube == null) return false; moved[old] = cube; done++; }
                at += size;
            }
            if (done == 0 || done < names.Count) return false;

            foreach (var kv in moved) xml = xml.Replace(">\"" + kv.Key + "\"<", ">\"" + Raw.GetString(System.Text.Encoding.UTF8.GetBytes(kv.Value)) + "\"<").Replace(">" + kv.Key + "<", ">" + Raw.GetString(System.Text.Encoding.UTF8.GetBytes(kv.Value)) + "<");
            look["v"] = Convert.ToBase64String(Raw.GetBytes(xml));
            foreach (var p in ps)
            {
                if (p == look || !p.ContainsKey("t") || (string)p["t"] != "x" || ((string)p["v"]).Length > 4000) continue;
                string s = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String((string)p["v"])).TrimEnd((char)0);
                foreach (var kv in moved) if (s == System.Text.Encoding.UTF8.GetString(Raw.GetBytes(kv.Key))) p["v"] = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(kv.Value + (char)0));
            }
            return true;
        }
        catch { return false; }
    }

    public static string Text(string b64)
    {
        try { if (b64.Length < 20 || b64.Length > 4000) return ""; return System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(b64)).TrimEnd((char)0); } catch { return ""; }
    }

    /* Basic Correction ka "Input LUT" file name */
    public static string InputLut(List<Dictionary<string, object>> ps)
    {
        foreach (var p in ps)
        {
            if ((int)p["i"] > 8 || !p.ContainsKey("t") || (string)p["t"] != "x") continue;
            string v = (string)p["v"]; if (v.Length < 20 || v.Length > 4000) continue;
            string s = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(v)).TrimEnd((char)0);
            if (s.IndexOf((char)46) > 0) return s.Substring(s.LastIndexOfAny(new[] { (char)92, (char)47 }) + 1);
        }
        return null;
    }

    static byte[] Head(string b64) { return b64.Length < 16 ? new byte[0] : Convert.FromBase64String(b64.Substring(0, 16)); }

    /* "ITX3", size N, 32 byte header, phir N*N*N rgb floats (red sabse tez) = .cube ka hi kram */
    static string WriteCube(byte[] d, int at, int size, string hash, string original)
    {
        if (d[at] != (byte)73 || d[at + 1] != (byte)84 || d[at + 2] != (byte)88) return null;
        int n = BitConverter.ToInt32(d, at + 4); if (n < 2 || n > 129) return null;
        int count = n * n * n, from = at + size - count * 12; if (from < at + 8) return null;
        string name = System.Text.Encoding.UTF8.GetString(Raw.GetBytes(original)); name = name.Substring(name.LastIndexOfAny(new[] { (char)92, (char)47 }) + 1);
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, (char)95);
        string dir = System.IO.Path.Combine(Store.Dir, "LUTs", hash.Substring(0, 8)), file = System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(name) + ".cube");
        if (File.Exists(file)) return file;
        Directory.CreateDirectory(dir);
        var sb = new System.Text.StringBuilder(count * 30); var ci = CultureInfo.InvariantCulture;
        sb.Append("LUT_3D_SIZE ").Append(n).Append("\r\n");
        for (int i = 0; i < count; i++)
            sb.Append(BitConverter.ToSingle(d, from + i * 12).ToString("0.########", ci)).Append((char)32).Append(BitConverter.ToSingle(d, from + i * 12 + 4).ToString("0.########", ci)).Append((char)32).Append(BitConverter.ToSingle(d, from + i * 12 + 8).ToString("0.########", ci)).Append("\r\n");
        File.WriteAllText(file + ".tmp", sb.ToString()); File.Move(file + ".tmp", file);
        return file;
    }
}

/* Premiere ke andar ke Quick Drop bridge se baat */
public static class Bridge
{
    static string Port()
    {
        try { return File.ReadAllText(System.IO.Path.Combine(Store.Dir, "port")).Trim(); } catch { return "47391"; }
    }
    public static string Run(string fn, params object[] args)
    {
        try
        {
            var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Port() + "/run");
            req.Method = "POST"; req.Proxy = null; req.Timeout = 30000; req.ContentType = "application/json";
            var body = System.Text.Encoding.UTF8.GetBytes(Store.Json.To(new Dictionary<string, object> { { "fn", fn }, { "args", args } }));
            using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
            using (var resp = req.GetResponse())
            using (var rd = new StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8)) return rd.ReadToEnd();
        }
        catch { return "ERR:Quick Drop isn't loaded in Premiere Pro yet. Restart Premiere Pro and try again."; }
    }
    /* one argument that is already JSON (a preset from the disk cache), sent as it is */
    public static string RunJson(string fn, string json)
    {
        try
        {
            var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Port() + "/run");
            req.Method = "POST"; req.Proxy = null; req.Timeout = 30000; req.ContentType = "application/json";
            var body = System.Text.Encoding.UTF8.GetBytes("{\"fn\":" + Store.Json.To(fn) + ",\"args\":[" + json + "]}");
            using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
            using (var resp = req.GetResponse())
            using (var rd = new StreamReader(resp.GetResponseStream(), System.Text.Encoding.UTF8)) return rd.ReadToEnd();
        }
        catch { return "ERR:Quick Drop isn't loaded in Premiere Pro yet. Restart Premiere Pro and try again."; }
    }
    public static bool Ping()
    {
        try
        {
            var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + Port() + "/ping");
            req.Proxy = null; req.Timeout = 1500;
            using (req.GetResponse()) return true;
        }
        catch { return false; }
    }
}
