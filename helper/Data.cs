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
    public Dictionary<string, object> Preset;   // sirf presets ke liye
    public string Tag { get { return Type == "fx" ? "Effect" : Type == "tr" ? "Transition" : Type == "pre" ? "Preset" : Type == "sfx" ? "SFX" : Type == "mus" ? "Song" : "Folder"; } }
    public bool IsAudio { get { return Type == "sfx" || Type == "mus"; } }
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
        foreach (var x in (System.Collections.ArrayList)o)
        {
            var n = x as string; if (string.IsNullOrEmpty(n)) continue;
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
    static List<Item> factory;
    static List<Item> LoadFactory()
    {
        var none = new List<Item>();
        try
        {
            string adobe = System.IO.Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Adobe");
            foreach (var dir in Directory.GetDirectories(adobe, "Adobe Premiere Pro*").OrderByDescending(x => x))
            {
                string d = System.IO.Path.Combine(dir, @"LocalizedPresets\en_US\Effect Presets");
                if (!File.Exists(System.IO.Path.Combine(d, "Factory Presets.prfpset"))) continue;
                var list = new List<Item>();
                foreach (var n in new[] { "Factory Presets.prfpset", "Lumetri Presets.prfpset" })
                    try { list.AddRange(ParsePresets(File.ReadAllText(System.IO.Path.Combine(d, n)))); } catch { }
                foreach (var it in list) { it.Id = "b:" + it.Id; it.Cat = "Premiere  ·  " + it.Cat; }
                return list;
            }
        }
        catch { }
        return none;
    }

    public static void LoadPresets()
    {
        try
        {
            string f = FindPresetsFile();
            if (f == null) return;
            var t = File.GetLastWriteTimeUtc(f);
            if (f == presetsFile && t == presetsTime) return;
            var list = ParsePresets(File.ReadAllText(f));
            if (factory == null) factory = LoadFactory();
            var have = new HashSet<string>(list.Select(x => x.Id));
            list.AddRange(factory.Where(x => have.Add(x.Id)));
            Presets = list; presetsFile = f; presetsTime = t; Fire();
        }
        catch { }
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
                    ps.Add(val);
                }
                if (embedded != null && lumetri && !Luts.Relink(embedded, ps)) ps.Add(new Dictionary<string, object> { { "t", "x" }, { "v", "" }, { "i", 0 }, { "n", "" } });
                string inputLut = lumetri ? Luts.InputLut(ps) : null;
                filters.Add(new Dictionary<string, object> {
                    { "k", kind }, { "d", Tag1(comp.Body, "DisplayName") ?? "" }, { "m", Tag1(fp.Body, "FilterMatchName") ?? "" },
                    { "ty", int.Parse(Tag1(fp.Body, "Type") ?? "0") },                 // 0 scale, 1 anchor to in point, 2 anchor to out point
                    { "a", Tag1(fp.Body, "AnchorInPoint") ?? "0" }, { "o", Tag1(fp.Body, "AnchorOutPoint") ?? "0" }, { "c", count }, { "p", ps }, { "w", inputLut ?? "" }, { "x", comp.Body.Contains("<SubComponent ") } });   // x: effect par mask hai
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

    /* Basic Correction ka "Input LUT": scripting ise load nahi karta, isliye user ko batate hain */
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
