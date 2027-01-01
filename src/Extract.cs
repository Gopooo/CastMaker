// Takes from the player's own copy of the game what this program shows: frames, fonts and icons of the cards, and the moves of its spells.
// The result stays on this computer (AppData\Local\CastMaker). Nothing of the game is in this program.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using BattlecastBuilder;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    /// <summary>A mesh of Unity 5.3.</summary>
    class Solid
    {
        public int Count; public float[][] Channel = new float[8][]; public int[] Parts = new int[8];      // position, normal, colour, uv 1 to 4, tangent
        public int[] Triangles; public int[][] Groups; public Map From;

        public static Solid Read(Pack.Thing t)
        {
            Map m = t.Read(), v = (Map)m["m_VertexData"]; var s = new Solid { From = m, Count = (int)(long)Convert.ToInt64(v["m_VertexCount"]) };
            var c = ((object[])v["m_Channels"]).Cast<Map>().ToArray(); var b = (byte[])v["m_DataSize"];
            int[] size = { 4, 2, 1, 1 }; var stride = new int[4]; var start = new int[4];
            for (int i = 0; i < c.Length; i++) { int d = (int)c[i]["dimension"], f = (int)c[i]["format"], st = (int)c[i]["stream"]; if (d > 0) stride[st] = Math.Max(stride[st], (int)c[i]["offset"] + (f == 2 ? 4 : d * size[f])); }
            for (int i = 0; i < 4; i++) stride[i] = stride[i] + 3 & ~3;
            for (int i = 1; i < 4; i++) start[i] = start[i - 1] + stride[i - 1] * s.Count + 15 & ~15;
            for (int i = 0; i < c.Length && i < 8; i++)
            {
                int d = (int)c[i]["dimension"], f = (int)c[i]["format"], st = (int)c[i]["stream"], at = (int)c[i]["offset"];
                if (d == 0) continue;
                if (f == 2) d = 4;
                var o = new float[s.Count * d]; s.Channel[i] = o; s.Parts[i] = d;
                for (int k = 0; k < s.Count; k++)
                    for (int j = 0; j < d; j++)
                    {
                        int p = start[st] + stride[st] * k + at + j * size[f];
                        o[k * d + j] = f == 0 ? BitConverter.ToSingle(b, p) : f == 1 ? Half(BitConverter.ToUInt16(b, p)) : f == 2 ? b[p] / 255f : (sbyte)b[p] / 127f;
                    }
            }
            var index = (byte[])m["m_IndexBuffer"]; var groups = new List<int[]>();
            foreach (Map q in (object[])m["m_SubMeshes"])
            {
                int first = (int)Convert.ToInt64(q["firstByte"]) / 2, n = (int)Convert.ToInt64(q["indexCount"]); var g = new List<int>();
                Func<int, int> I = k => BitConverter.ToUInt16(index, (first + k) * 2);
                if (Convert.ToInt32(q["topology"]) == 1) { for (int k = 0; k + 2 < n; k++) { int x = I(k), y = I(k + 1), z = I(k + 2); if (x != y && y != z && x != z) g.AddRange((k & 1) == 0 ? new[] { x, y, z } : new[] { y, x, z }); } }
                else for (int k = 0; k < n; k++) g.Add(I(k));
                groups.Add(g.ToArray());
            }
            s.Groups = groups.ToArray(); s.Triangles = groups.SelectMany(g => g).ToArray();
            return s;
        }

        static float Half(int h)
        {
            int e = h >> 10 & 31, m = h & 1023; double v = e == 0 ? m * Math.Pow(2, -24) : (1 + m / 1024.0) * Math.Pow(2, e - 15);
            return (float)((h & 0x8000) != 0 ? -v : v);
        }
    }

    /// <summary>The outlines of a TrueType font, in the simple text that Frames.cs reads.</summary>
    class FontOutlines
    {
        readonly byte[] b; readonly Dictionary<string, int> table = new Dictionary<string, int>(); readonly float em; readonly bool wide; readonly int metrics, glyphs;
        int U(int p) { return b[p] << 8 | b[p + 1]; }
        int S(int p) { return (short)U(p); }
        int L(int p) { return U(p) << 16 | U(p + 2); }

        FontOutlines(byte[] file)
        {
            b = file; for (int i = 0, n = U(4); i < n; i++) table[Encoding.ASCII.GetString(b, 12 + 16 * i, 4)] = L(12 + 16 * i + 8);
            em = U(table["head"] + 18); wide = U(table["head"] + 50) != 0; metrics = U(table["hhea"] + 34); glyphs = U(table["maxp"] + 4);
        }

        public static string Write(byte[] file)
        {
            var f = new FontOutlines(file); var o = new StringBuilder(); int h = f.table["hhea"], c = f.table["cmap"], best = 0;
            o.AppendFormat(CultureInfo.InvariantCulture, "{0:0.000000} {1:0.000000}\n", f.S(h + 4) / f.em, -f.S(h + 6) / f.em);
            for (int i = 0, n = f.U(c + 2); i < n; i++) if (f.U(c + 4 + 8 * i) == 3 && f.U(c + f.L(c + 8 + 8 * i)) == 4) best = c + f.L(c + 8 + 8 * i);
            if (best == 0) throw new InvalidDataException("font");
            int seg = f.U(best + 6), ends = best + 14, starts = ends + seg + 2, delta = starts + seg, range = delta + seg;
            for (int s = 0; s < seg; s += 2)
                for (int ch = f.U(starts + s), end = f.U(ends + s); ch <= end && ch < 0x2200; ch++)
                {
                    int r = f.U(range + s), g = r == 0 ? ch + f.U(delta + s) & 0xffff : f.U(range + s + r + 2 * (ch - f.U(starts + s)));
                    if (r != 0 && g != 0) g = g + f.U(delta + s) & 0xffff;
                    if (ch < 32 || g == 0 || g >= f.glyphs) continue;
                    var path = new StringBuilder(); if (f.table.ContainsKey("CFF ")) f.Curves(g, path); else f.Glyph(g, 1, 0, 0, 1, 0, 0, path, 0);
                    o.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.#####}\t{2}\n", ch, f.U(f.table["hmtx"] + 4 * Math.Min(g, f.metrics - 1)) / f.em, path.ToString().Trim());
                }
            return o.ToString();
        }

        // The other kind of outlines (OpenType): small programs that draw curves. The game's title font is one of them.
        List<int[]> glyphPrograms, shared, own;
        List<int[]> Index(ref int p)
        {
            var o = new List<int[]>(); int n = U(p), size = b[p + 2], at = p + 3; if (n == 0) { p += 2; return o; }
            Func<int, int> off = i => { int v = 0; for (int k = 0; k < size; k++) v = v << 8 | b[at + i * size + k]; return v; }; int from = at + (n + 1) * size - 1;
            for (int i = 0; i < n; i++) o.Add(new[] { from + off(i), from + off(i + 1) }); p = from + off(n); return o;
        }
        Dictionary<int, List<double>> Facts(int p, int end)
        {
            var o = new Dictionary<int, List<double>>(); var v = new List<double>();
            while (p < end)
            {
                int c = b[p++];
                if (c <= 21) { if (c == 12) c = 1200 + b[p++]; o[c] = v; v = new List<double>(); }
                else if (c == 28) { v.Add((short)U(p)); p += 2; } else if (c == 29) { v.Add(L(p)); p += 4; }
                else if (c == 30) { for (bool more = true; more; ) { int x = b[p++]; more = (x & 15) != 15 && x >> 4 != 15; } v.Add(0); }
                else if (c <= 246) v.Add(c - 139); else if (c <= 250) v.Add((c - 247) * 256 + b[p++] + 108); else v.Add(-(c - 251) * 256 - b[p++] - 108);
            }
            return o;
        }
        void Curves(int g, StringBuilder o)
        {
            if (glyphPrograms == null)
            {
                int start = table["CFF "], p = start + b[start + 2]; Index(ref p); var top = Index(ref p); Index(ref p); shared = Index(ref p); var facts = Facts(top[0][0], top[0][1]); own = new List<int[]>();
                if (facts.ContainsKey(18)) { int q = start + (int)facts[18][1]; var mine = Facts(q, q + (int)facts[18][0]); if (mine.ContainsKey(19)) { int s = q + (int)mine[19][0]; own = Index(ref s); } }
                p = start + (int)facts[17][0]; glyphPrograms = Index(ref p);
            }
            var st = new List<double>(); double x = 0, y = 0; int stems = 0; bool open = false; Func<double, string> f = v => (v / em).ToString("0.0000", CultureInfo.InvariantCulture);
            Action<double, double> move = (dx, dy) => { if (open) o.Append("Z "); open = true; x += dx; y += dy; o.Append("M " + f(x) + " " + f(y) + " "); };
            Action<double, double> line = (dx, dy) => { x += dx; y += dy; o.Append("L " + f(x) + " " + f(y) + " "); };
            Action<double, double, double, double, double, double> curve = (a, c, d, e, h, i) => { double x1 = x + a, y1 = y + c, x2 = x1 + d, y2 = y1 + e; x = x2 + h; y = y2 + i; o.Append("C " + f(x1) + " " + f(y1) + " " + f(x2) + " " + f(y2) + " " + f(x) + " " + f(y) + " "); };
            Func<int[], int, bool> run = null;
            run = (w, depth) =>
            {
                for (int p = w[0]; p < w[1] && depth < 11; )
                {
                    int c = b[p++], i = 0, n = st.Count;
                    if (c == 28) { st.Add((short)U(p)); p += 2; continue; }
                    if (c >= 32) { if (c <= 246) st.Add(c - 139); else if (c <= 250) st.Add((c - 247) * 256 + b[p++] + 108); else if (c <= 254) st.Add(-(c - 251) * 256 - b[p++] - 108); else { st.Add(L(p) / 65536.0); p += 4; } continue; }
                    if (c == 10 || c == 29) { var from = c == 10 ? own : shared; int k = (int)st[n - 1] + (from.Count < 1240 ? 107 : from.Count < 33900 ? 1131 : 32768); st.RemoveAt(n - 1); if (run(from[k], depth + 1)) return true; continue; }
                    if (c == 11) return false;
                    if (c == 14) { if (open) o.Append("Z "); open = false; return true; }
                    if (c == 12)
                    {
                        int k = b[p++];
                        if (k == 35) { curve(st[0], st[1], st[2], st[3], st[4], st[5]); curve(st[6], st[7], st[8], st[9], st[10], st[11]); }
                        else if (k == 34) { curve(st[0], 0, st[1], st[2], st[3], 0); curve(st[4], 0, st[5], -st[2], st[6], 0); }
                        else if (k == 36) { curve(st[0], st[1], st[2], st[3], st[4], 0); curve(st[5], 0, st[6], st[7], st[8], -(st[1] + st[3] + st[7])); }
                        else if (k == 37) { double dx = st[0] + st[2] + st[4] + st[6] + st[8], dy = st[1] + st[3] + st[5] + st[7] + st[9]; bool flat = Math.Abs(dx) > Math.Abs(dy); curve(st[0], st[1], st[2], st[3], st[4], st[5]); curve(st[6], st[7], st[8], st[9], flat ? st[10] : -dx, flat ? -dy : st[10]); }
                    }
                    else if (c == 1 || c == 3 || c == 18 || c == 23) stems += n / 2;
                    else if (c == 19 || c == 20) { stems += n / 2; p += (stems + 7) / 8; }
                    else if (c == 21) move(st[n - 2], st[n - 1]); else if (c == 22) move(st[n - 1], 0); else if (c == 4) move(0, st[n - 1]);
                    else if (c == 5) for (; i + 1 < n; i += 2) line(st[i], st[i + 1]);
                    else if (c == 6 || c == 7) for (bool flat = c == 6; i < n; i++, flat = !flat) { if (flat) line(st[i], 0); else line(0, st[i]); }
                    else if (c == 8 || c == 24) { for (; i + 5 < n; i += 6) curve(st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]); if (c == 24) line(st[i], st[i + 1]); }
                    else if (c == 25) { for (; i + 7 < n; i += 2) line(st[i], st[i + 1]); curve(st[i], st[i + 1], st[i + 2], st[i + 3], st[i + 4], st[i + 5]); }
                    else if (c == 27) { double e = 0; if (n % 4 == 1) e = st[i++]; for (; i + 3 < n; i += 4, e = 0) curve(st[i], e, st[i + 1], st[i + 2], st[i + 3], 0); }
                    else if (c == 26) { double e = 0; if (n % 4 == 1) e = st[i++]; for (; i + 3 < n; i += 4, e = 0) curve(e, st[i], st[i + 1], st[i + 2], 0, st[i + 3]); }
                    else if (c == 30 || c == 31) for (bool flat = c == 31; i + 3 < n; i += 4, flat = !flat) { double e = n - i == 5 ? st[i + 4] : 0; if (flat) curve(st[i], 0, st[i + 1], st[i + 2], e, st[i + 3]); else curve(0, st[i], st[i + 1], st[i + 2], st[i + 3], e); }
                    st.Clear();
                }
                return false;
            };
            run(glyphPrograms[g], 0); if (open) o.Append("Z ");
        }

        void Glyph(int g, float xx, float xy, float yx, float yy, float dx, float dy, StringBuilder o, int depth)
        {
            int loca = table["loca"], from = wide ? L(loca + 4 * g) : U(loca + 2 * g) * 2, to = wide ? L(loca + 4 * g + 4) : U(loca + 2 * g + 2) * 2, p = table["glyf"] + from;
            if (from == to || depth > 5) return;
            int n = S(p); p += 10;
            if (n < 0)
            {
                for (int flags = 32; (flags & 32) != 0; )
                {
                    flags = U(p); int part = U(p + 2); p += 4; float x, y, a = 1, e = 0, c = 0, d = 1;
                    if ((flags & 1) != 0) { x = S(p); y = S(p + 2); p += 4; } else { x = (sbyte)b[p]; y = (sbyte)b[p + 1]; p += 2; }
                    if ((flags & 8) != 0) { a = d = S(p) / 16384f; p += 2; } else if ((flags & 64) != 0) { a = S(p) / 16384f; d = S(p + 2) / 16384f; p += 4; } else if ((flags & 128) != 0) { a = S(p) / 16384f; e = S(p + 2) / 16384f; c = S(p + 4) / 16384f; d = S(p + 6) / 16384f; p += 8; }
                    if ((flags & 2) == 0) x = y = 0;
                    Glyph(part, a * xx + e * yx, a * xy + e * yy, c * xx + d * yx, c * xy + d * yy, x * xx + y * yx + dx, x * xy + y * yy + dy, o, depth + 1);
                }
                return;
            }
            var ends = new int[n]; for (int i = 0; i < n; i++, p += 2) ends[i] = U(p);
            p += 2 + U(p); int count = n == 0 ? 0 : ends[n - 1] + 1; var flag = new byte[count]; var X = new float[count]; var Y = new float[count];
            for (int i = 0; i < count; ) { byte f = b[p++]; flag[i++] = f; if ((f & 8) != 0) for (int r = b[p++]; r > 0; r--) flag[i++] = f; }
            for (int i = 0, v = 0; i < count; i++) { if ((flag[i] & 2) != 0) v += (flag[i] & 16) != 0 ? b[p++] : -b[p++]; else if ((flag[i] & 16) == 0) { v += S(p); p += 2; } X[i] = v; }
            for (int i = 0, v = 0; i < count; i++) { if ((flag[i] & 4) != 0) v += (flag[i] & 32) != 0 ? b[p++] : -b[p++]; else if ((flag[i] & 32) == 0) { v += S(p); p += 2; } Y[i] = v; }
            for (int i = 0; i < count; i++) { float x = X[i], y = Y[i]; X[i] = (x * xx + y * yx + dx) / em; Y[i] = (x * xy + y * yy + dy) / em; }
            for (int k = 0, a = 0; k < n; a = ends[k++] + 1)
            {
                int m = ends[k] - a + 1; if (m < 2) continue;
                Func<int, bool> on = i => (flag[a + i % m] & 1) != 0; Func<int, float> px = i => X[a + i % m], py = i => Y[a + i % m];
                int s = 0; while (s < m && !on(s)) s++;
                float sx, sy; if (s == m) { s = 0; sx = (px(0) + px(m - 1)) / 2; sy = (py(0) + py(m - 1)) / 2; s = -1; } else { sx = px(s); sy = py(s); }
                o.AppendFormat(CultureInfo.InvariantCulture, "M {0:0.0000} {1:0.0000} ", sx, sy);
                int first = s + 1, total = s < 0 ? m : m - 1;
                for (int i = 0; i < total; i++)
                {
                    int q = first + i;
                    if (on(q)) { o.AppendFormat(CultureInfo.InvariantCulture, "L {0:0.0000} {1:0.0000} ", px(q), py(q)); continue; }
                    float ex, ey; bool last = i == total - 1;
                    if (last) { ex = sx; ey = sy; } else if (on(q + 1)) { ex = px(q + 1); ey = py(q + 1); i++; } else { ex = (px(q) + px(q + 1)) / 2; ey = (py(q) + py(q + 1)) / 2; }
                    o.AppendFormat(CultureInfo.InvariantCulture, "Q {0:0.0000} {1:0.0000} {2:0.0000} {3:0.0000} ", px(q), py(q), ex, ey);
                }
                o.Append("Z ");
            }
        }
    }

    static class Extract
    {
        public const string Version = "13";
        static string folder;
        /// <summary>The program had another name before 2.0: what it had read moves with it.</summary>
        public static string Folder { get { if (folder != null) return folder; string at = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), old = Path.Combine(at, "BattlecastMaker"), now = Path.Combine(at, "CastMaker"); if (!Directory.Exists(now) && Directory.Exists(old)) try { Directory.Move(old, now); } catch (Exception) { } return folder = now; } }
        public static string Frames { get { return Path.Combine(Folder, "frames.zip"); } }
        public static string Looks { get { return Path.Combine(Folder, "data.json"); } }
        /// <summary>Where the player's own copy of the game is. Empty: not found any more.</summary>
        /// <summary>The game, then the iPad version when it is wanted.</summary>
        public static string[] Paths { get { string[] all = GameFiles; return all.Length > 0 && Apple && File.Exists(AppleFile) ? all.Concat(new[] { AppleFile }).ToArray() : all; } }
        static bool IsApple(string p) { return p.EndsWith(".ipa", StringComparison.OrdinalIgnoreCase); } static string[] Lines(string name) { string p = Path.Combine(Folder, name); return File.Exists(p) ? File.ReadAllLines(p) : new string[0]; }
        public static string[] GameFiles { get { string[] all = Lines("game.txt").Where(l => l != "" && !IsApple(l)).ToArray(); return all.All(File.Exists) ? all : new string[0]; } }
        // ipad.txt: "on" or "off", then where the file is. Version 2.1 wrote it with the game.
        /// <summary>true: with the iPad version.</summary>
        public static bool Apple { get { string[] l = Lines("ipad.txt"); return l.Length > 0 ? l[0] == "on" : Lines("game.txt").Any(IsApple); } }
        public static string AppleFile { get { string[] l = Lines("ipad.txt"); return l.Length > 1 ? l[1] : l.Length > 0 ? "" : Lines("game.txt").FirstOrDefault(IsApple) ?? ""; } }
        public static void SetApple(bool on, string path) { File.WriteAllText(Path.Combine(Folder, "ipad.txt"), (on ? "on" : "off") + "\n" + path); }
        public static bool Done { get { string v = Path.Combine(Folder, "version.txt"); return File.Exists(v) && File.ReadAllText(v) == Version && File.Exists(Frames) && File.Exists(Looks); } }

        const string Cards = "dynamic_cards.sab", Shared = "shared_assets.sab", Templates = "cards/dynamictemplates.sab", Atlases = "gui/atlases";

        public static void Run(string[] paths, Action<double, string> step)
        {
            Directory.CreateDirectory(Folder); KeepTexts(paths);
            string mark = Path.Combine(Folder, "version.txt"); File.Delete(mark);
            step(0.02, "Opening the game...");
            using (var game = new Game(paths))
            {
                foreach (string f in new[] { Cards, Shared, Templates, Atlases })
                    if (!game.Has("assets/AssetBundles/" + f)) throw new BuildException("The game data is not in this file. Choose the Battlecast.apk made by Battlecast Builder, and the OBB too if it was built without it.");
                step(0.1, "Reading the frames of the cards...");
                Frame(game, step);
                step(0.75, "Reading the menus..."); Theme.Take(game);
                step(0.8, "Reading the spells...");
                var definitions = Definitions(game); File.WriteAllText(Looks, Spells(definitions), new UTF8Encoding(false));
                step(0.85, "Reading the story map..."); try { File.Delete(Story.Trouble); Story.Extract(game, definitions, p => step(0.85 + 0.1 * p, "Reading the story map...")); } catch (Exception e) { File.Delete(Story.File); File.WriteAllText(Story.Trouble, e.ToString()); }        // the other pages do not need it
                step(0.95, "Reading the sounds...");
                File.WriteAllLines(Sounds, Listen(game).ToArray());
            }
            string own = paths.FirstOrDefault(p => !string.IsNullOrEmpty(p) && IsApple(p)); if (own != null) SetApple(true, own); else SetApple(Apple, AppleFile);
            File.WriteAllText(Path.Combine(Folder, "game.txt"), string.Join("\n", paths.Where(p => !string.IsNullOrEmpty(p) && !IsApple(p)).ToArray()));
            File.WriteAllText(mark, Version);
            step(1, "Done");
        }

        public static string Sounds { get { return Path.Combine(Folder, "sounds.txt"); } }

        // Which bank holds each sound. The music stays out.
        static IEnumerable<string> Listen(Game game)
        {
            var seen = new HashSet<uint>(); string start = Banks.Place.ToLowerInvariant();
            foreach (string n in game.Names.Where(x => x.ToLowerInvariant().StartsWith(start) && x.ToLowerInvariant().EndsWith(".bnk") && x.IndexOf("music", StringComparison.OrdinalIgnoreCase) < 0).OrderBy(x => x.ToLowerInvariant().Contains("/ar_")).ThenBy(x => x, StringComparer.Ordinal).ToList())
                foreach (uint id in Banks.Events(game.Read(n))) if (seen.Add(id)) yield return id + "\t" + n.Substring(start.Length, n.Length - start.Length - 4);
        }

        // --- Frames, fonts and icons -----------------------------------------------------------------

        static string Word(object o) { return o is Map ? (string)((Map)o)["name"] : (string)o; }
        public static string Missing { get { return Path.Combine(Folder, "missing.png"); } }

        static readonly string[] Shapes = { "desc:7353517235528564575", "type:2036918033665810540", "name:-2164306334193732008", "gearname:8013071058386423618", "cost:7616452624451519747", "health:8624405143569996832", "power:-2953410255027938913",
            "charname:2746780233252120461", "abname:-5458448004359869676", "portrait:1126063372454919574", "gearportrait:7823703064813532129", "relicportrait:-4623286650960703121", "charportrait:-4432087089064436714", "charback:-2994863911994917099", "abframe:-515944794488034026" };

        static void Frame(Game game, Action<double, string> step)
        {
            string temp = Frames + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create))
            using (var z = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Action<string, byte[]> put = (name, data) => { using (Stream s = z.CreateEntry(name, CompressionLevel.Fastest).Open()) s.Write(data, 0, data.Length); };
                Action<string, string> text = (name, words) => put(name, Encoding.UTF8.GetBytes(words));
                Action<string, Pack.Thing, bool> picture = (name, t, alpha) => { using (var b = Bits.Read(t).Bitmap(alpha)) using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); put(name, m.ToArray()); } };

                Pack cards = game.Bundle(Cards);
                step(0.4, "Reading the frames of the cards...");
                foreach (string s in Shapes) { string[] p = s.Split(':'); text("mesh/" + p[0] + ".txt", Mesh(cards.Things[long.Parse(p[1])], false)); }
                foreach (var c in cards.Container)
                {
                    Match q = Regex.Match(c.Key, @"frames/(soul|portal)-(spell|gear|relic)/\1_\2_frame_(\w+)\.prefab"); string who = q.Groups[1].Value, kind = q.Groups[2].Value;
                    if (!q.Success) { q = Regex.Match(c.Key, @"frames/(skylander)/(skylander)_frame_(\w+)\.prefab"); who = "soul"; kind = "character"; }
                    if (!q.Success || c.Key.Contains("sepia") || q.Groups[3].Value == "silver" || c.Value.Class != 43) continue;
                    text("mesh/frame_" + who + "_" + kind + "_" + q.Groups[3].Value + ".txt", Mesh(c.Value, true));
                }
                const string At = "assets/activegameassets/cards/frames/";
                foreach (string kind in new[] { "spell", "gear", "relic", "skylander" })
                    foreach (string s in new[] { "", "silver_" }) picture("tex/mask_" + (kind == "skylander" ? "character" : kind) + (s == "" ? "" : "_silver") + ".png", cards.Container[At + "frame_" + kind + "_" + s + "mask.tga"], true);
                picture("tex/ability.png", cards.Container[At + "specialability/special_ability_card_square.png"], true);
                picture("tex/portraitmask.png", cards.Container[At + "card_mask.tga"], true);
                foreach (string e in "air earth fire life magic none tech undead water".Split(' ')) picture("tex/back_" + e + ".jpg", cards.Container[At + "skylander/digital_skylander_" + e + "_bkgd.png"], false);

                // The picture that the game shows when a card has none: its question mark, as it is
                var plain = (Map)cards.Container["assets/activegameassets/cards/portraits/missing_generic_portrait_gold.mat"].Read()["m_SavedProperties"];
                foreach (Map x in (object[])plain["m_TexEnvs"]) if (Word(x["first"]) == "_MainTex") using (var p = Bits.Read(cards.Follow(((Map)x["second"])["m_Texture"])).Bitmap(false)) File.WriteAllBytes(Missing, Maker.Square(p));
                step(0.6, "Reading the icons and the fonts...");
                Pack templates = game.Bundle(Templates), atlases = game.Bundle(Atlases);
                picture("tex/atlas.png", atlases.Of(28).First(t => t.Name == "DynamicCardIconAtlas_0"), true);
                Map atlas = templates.Of(114).Select(t => t.Read()).First(m => m.ContainsKey("mSprites") && ((object[])m["mSprites"]).Cast<Map>().Any(s => (string)s["name"] == "CardIcon_Gem"));
                text("sprites.txt", string.Join("\n", ((object[])atlas["mSprites"]).Cast<Map>().Select(s => string.Join("\t", new[] { "name", "x", "y", "width", "height", "paddingLeft", "paddingRight", "paddingTop", "paddingBottom" }.Select(k => Convert.ToString(s[k], CultureInfo.InvariantCulture)).ToArray())).ToArray()));
                Pack shared = game.Bundle(Shared);
                text("name.txt", FontOutlines.Write((byte[])shared.Of(128).First(t => t.Name == "Arial Black").Read()["m_FontData"]));
                text("desc.txt", FontOutlines.Write((byte[])shared.Of(128).First(t => t.Name == "Arial Bold").Read()["m_FontData"]));
                text("emblems.txt", ""); text("cards.txt", "");
            }
            File.Delete(Frames); File.Move(temp, Frames);
        }

        static string Mesh(Pack.Thing t, bool colors)
        {
            Solid s = Solid.Read(t); var o = new StringBuilder(); float[] p = s.Channel[0], u = s.Channel[3]; int a = s.Parts[0], b = s.Parts[3]; CultureInfo c = CultureInfo.InvariantCulture;
            o.AppendFormat("{0} {1}\n", s.Count, s.Triangles.Length / 3);
            for (int i = 0; i < s.Count; i++) o.AppendFormat(c, "{0:0.00000} {1:0.00000} {2:0.00000} {3:0.00000}\n", p[i * a], p[i * a + 2], u[i * b], u[i * b + 1]);
            for (int i = 0; i < s.Triangles.Length; i += 3) o.AppendFormat("{0} {1} {2}\n", s.Triangles[i], s.Triangles[i + 1], s.Triangles[i + 2]);
            if (colors) foreach (int k in new[] { 2, 4, 5, 6 }) { float[] v = s.Channel[k]; int n = s.Parts[k]; float alpha = n > 3 ? v[3] : 1; o.AppendFormat(c, "{0:0.0000} {1:0.0000} {2:0.0000}\n", v[0] * alpha, v[1] * alpha, n > 2 ? v[2] * alpha : 0); }
            return o.ToString();
        }

        // --- Spells ----------------------------------------------------------------------------------

        static readonly HashSet<string> Seen = new HashSet<string> { "Delay", "SpawnVFX", "PlayAnim", "PlaySFX", "SetCharacterCameraAnimation", "PlayCharacterSound", "SpawnProjectileVFX", "SpawnScreenVFX", "Sync", "PanCamera", "DelayPanCamera", "SetAdditionalTarget" };

        /// <summary>The definitions of the game: small text files, one for each card, Skylander, effect...</summary>
        public static List<KeyValuePair<string, string>> Definitions(Game game)
        {
            var all = new List<KeyValuePair<string, string>>();
            foreach (string n in game.Names.Where(x => Regex.IsMatch(x, "^assets/bin/Data/[0-9a-f]{32}$", RegexOptions.IgnoreCase)))
            {
                byte[] b = game.Read(n); Assets a;
                try { a = new Assets(b, 0, b.Length); } catch (InvalidDataException) { continue; }
                foreach (Assets.Item i in a.Items)
                {
                    if (i.Class != 49) continue;
                    byte[] d = i.Data; int size = BitConverter.ToInt32(d, 0), p = 4 + size + 3 & ~3;
                    all.Add(new KeyValuePair<string, string>(Encoding.UTF8.GetString(d, 4, size), Encoding.UTF8.GetString(d, p + 4, BitConverter.ToInt32(d, p))));
                }
            }
            return all;
        }

        internal static Map Small(object args) { var r = new Map(StringComparer.OrdinalIgnoreCase); var m = args as Map; if (m != null) foreach (var k in m) r[k.Key] = k.Value; return r; }
        internal static string Get(Map m, string key) { object v; return m.TryGetValue(key, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        // --- The texts -----------------------------------------------------------------------------------
        // The game never held its own texts. BattleREcast recovered them: they are read in the APK that its builder made, and kept with the rest.
        static string TextFile { get { return Path.Combine(Folder, "texts.json"); } }
        static void KeepTexts(string[] paths)
        {
            foreach (string p in paths)
            {
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
                try { using (var z = System.IO.Compression.ZipFile.OpenRead(p)) { var e = z.GetEntry("assets/battlecast/localization.json"); if (e == null) continue; using (var s = e.Open()) using (var f = File.Create(TextFile)) s.CopyTo(f); return; } } catch (InvalidDataException) { }
            }
            foreach (string p in paths) if (!string.IsNullOrEmpty(p)) { string near = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(p)), "localization.json"); if (File.Exists(near)) { File.Copy(near, TextFile, true); return; } }       // or next to the game, as in the folder of the project
            if (!File.Exists(TextFile)) throw new BattlecastBuilder.BuildException("Choose the Battlecast.apk made by Battlecast Builder: the names of the cards and the Skylanders are only in that one.");
        }
        internal static Map Texts() { return new JavaScriptSerializer { MaxJsonLength = 1 << 28 }.Deserialize<Map>(File.ReadAllText(TextFile, Encoding.UTF8)); }

        public static string Spells(List<KeyValuePair<string, string>> definitions)
        {
            var json = new JavaScriptSerializer { MaxJsonLength = 1 << 28, RecursionLimit = 200 };
            Map words = Texts();
            Func<string, string> say = k => { object v; string s = k != "" && words.TryGetValue(k, out v) ? (string)v : ""; return s == k ? "" : s; };
            var cards = new List<Map>(); var heroes = new Dictionary<string, object[]>(); var people = new Dictionary<string, object[]>(); var stats = new Dictionary<string, object[]>(); var worn = new Dictionary<string, Map>(); var attack = new Map(); var everyone = new Dictionary<string, object[]>();
            foreach (var d in definitions)
            {
                if (!d.Value.TrimStart('\ufeff', ' ', '\r', '\n', '\t').StartsWith("{")) continue;
                Map m; try { m = json.Deserialize<Map>(d.Value.TrimStart('\ufeff')); } catch (Exception) { continue; }
                if (m.ContainsKey("OnDropCardJson")) cards.Add(m); else if (m.ContainsKey("BuffName")) worn[Get(m, "id")] = m;
                if (m.ContainsKey("characterlockey") && Get(m, "id") != "") stats[Get(m, "id")] = new object[] { Get(m, "id"), Title(say(Get(m, "characterlockey"))), Get(m, "PrefabName"), Get(m, "element").ToUpper(), Get(m, "IsPlayable") == "True", m.ContainsKey("base_max_hp") ? m["base_max_hp"] : new int[0], m.ContainsKey("attackValue") ? m["attackValue"] : new int[0] };
                if (m.ContainsKey("characterlockey") && Get(m, "PrefabName") != "" && !people.ContainsKey(Get(m, "PrefabName").ToLower())) people[Get(m, "PrefabName").ToLower()] = new object[] { Get(m, "PrefabName"), Title(say(Get(m, "characterlockey"))), Get(m, "IsPlayable") == "True" };
                if (m.ContainsKey("characterlockey") && Get(m, "SoundBank") != "") { string voice = Get(m, "WwiseId") + "|" + Get(m, "SoundBank").ToLower(), called = Title(say(Get(m, "characterlockey"))); if (called != "" && (!everyone.ContainsKey(voice) || Get(m, "IsPlayable") == "True" && (!(bool)everyone[voice][5] || called.Length < ((string)everyone[voice][0]).Length))) everyone[voice] = new object[] { called, Get(m, "SoundBank"), Get(m, "SoundBankVO"), Get(m, "WwiseId"), Get(m, "PrefabName"), Get(m, "IsPlayable") == "True" }; }
                if (m.ContainsKey("OnDropCardJson")) { }
                else if (m.ContainsKey("characterlockey") && Get(m, "IsPlayable") == "True" && say(Get(m, "characterlockey")) != "") heroes[Get(m, "id")] = new object[] { Get(m, "id"), Title(say(Get(m, "characterlockey"))), Get(m, "element").ToUpper(), Get(m, "PrefabName"), m.ContainsKey("base_max_hp") ? m["base_max_hp"] : new[] { 300 }, m.ContainsKey("attackValue") ? m["attackValue"] : new[] { -50 }, Get(m, "SoundBank"), Get(m, "SoundBankVO"), Get(m, "WwiseId") };
            }
            foreach (var h in definitions) { Match q = Regex.Match(h.Value, "\"basic_attack_card_id\"\\s*:\\s*\"([^\"]+)\""), i = Regex.Match(h.Value, "\"id\"\\s*:\\s*\"([0-9a-f-]{36})\""); Map c = q.Success && i.Success && heroes.ContainsKey(i.Groups[1].Value) ? cards.FirstOrDefault(x => Get(x, "id") == q.Groups[1].Value) : null; if (c != null) attack[i.Groups[1].Value] = c["OnDropCardJson"]; }
            var looks = new SortedDictionary<string, Map>(StringComparer.Ordinal); var usual = new HashSet<string> { "DropTarget", "ActivePlayerCharacter", "ActiveEnemyCharacter" };
            foreach (Map c in cards)
            {
                var a = (c["OnDropCardJson"] as ArrayList ?? new ArrayList()).Cast<object>().OfType<Map>().ToList(); var only = c.ContainsKey("LimitedToCharacter") ? c["LimitedToCharacter"] as ArrayList : null;
                string kind = Get(c, "CardType"), name = say(Get(c, "CardName")), who = only != null && only.Count == 1 ? (string)only[0] : "";
                if (kind != "OffensiveSpell" && kind != "DefensiveSpell" && kind != "OffensiveEquipment" && kind != "Relic" || name == "" || a.Any(x => Get(x, "Action") == "Condition") || only != null && only.Count > 1 || who != "" && !heroes.ContainsKey(who)) continue;
                Map put = kind == "OffensiveEquipment" || kind == "Relic" ? a.FirstOrDefault(x => Get(x, "Action") == "AddBuff") : null; string buff = put == null ? "" : Get(Small(put["Args"]), "BuffName"); bool gear = put != null || kind == "OffensiveEquipment" || kind == "Relic"; string group = !gear ? "" : kind == "Relic" ? "relic" : Get(Small(c["DropTarget"]), "playerSelector") == "PLAYER" ? "me" : "enemy";
                if (gear && (!worn.ContainsKey(buff) || Get(worn[buff], "BuffUIObject") == "")) continue;
                var see = a.Where(x => Seen.Contains(Get(x, "Action"))).ToList(); var aliases = new HashSet<string>(see.Where(x => Get(x, "Action") == "SetAdditionalTarget").Select(x => Get(Small(x["Args"]), "targetalias").ToLower()));
                if (see.Any(x => { Map m = Small(x.ContainsKey("Args") ? x["Args"] : null); return new[] { "target", "source", "destination" }.Any(k => Get(m, k) != "" && !usual.Contains(Get(m, k)) && !aliases.Contains(Get(m, k).ToLower())) || m.Values.Any(v => v is string && ((string)v).Contains("QUERYABLE")); })) continue;
                if (!see.Any(x => Get(x, "Action").Contains("VFX") || Get(x, "Action") == "PlaySFX")) continue;           // cards that the game never finished: nothing to see or to hear
                int first = gear ? a.IndexOf(put) : a.FindIndex(x => !Seen.Contains(Get(x, "Action"))), at = first < 0 ? Math.Max(0, see.Count - 1) : a.Take(first).Count(x => Seen.Contains(Get(x, "Action")));
                name = Title(name); if (looks.ContainsKey(name + (gear ? "\n" + group : ""))) continue;
                looks[name + (gear ? "\n" + group : "")] = new Map { { "gear", gear }, { "group", group }, { "obj", gear ? Get(worn[buff], "BuffUIObject") : "" }, { "sprite", gear ? Get(worn[buff], "BuffUISprite") : "" }, { "buff", buff }, { "n", name }, { "el", Get(c, "Element").ToUpper() }, { "who", who }, { "side", Get(Small(c.ContainsKey("DropTarget") ? c["DropTarget"] : null), "playerSelector") }, { "at", at },
                    { "a", see.Select(x => new Map { { "Action", x["Action"] }, { "Args", x.ContainsKey("Args") && x["Args"] != null ? x["Args"] : new Map() } }).ToArray() } };
            }
            if (looks.Count == 0 || heroes.Count == 0) throw new BuildException("The cards of the game were not found in this file.");
            var talk = everyone.Values.ToArray();
            return json.Serialize(new Map { { "looks", looks.Values.ToArray() }, { "voices", talk }, { "people", people.Values.ToArray() }, { "stats", stats.Values.ToArray() }, { "attacks", attack }, { "heroes", heroes.Values.OrderBy(h => (string)h[1], StringComparer.Ordinal).ToArray() } });
        }

        internal static string Title(string s) { return Regex.Replace(s.ToLower(), @"(^|[\s\-(])([a-z])", m => m.Groups[1].Value + m.Groups[2].Value.ToUpper()); }
    }
}
