// Reads the player's own copy of the game: files inside an APK, XAPK or OBB, and the objects of Unity 5.3 inside them, with the description
// of each kind of object that the files carry themselves. Bundles and compressions: Models.cs, from Battlecast Builder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BattlecastBuilder;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    /// <summary>All the files of the game, wherever they are: in the .apk, in the .obb, or in one of them inside the other.</summary>
    class Game : IDisposable
    {
        class Place { public ZipSource Zip; public ZipItem Item; }
        readonly Dictionary<string, Place> files = new Dictionary<string, Place>(StringComparer.OrdinalIgnoreCase);
        readonly List<IDisposable> open = new List<IDisposable>();
        readonly List<string> temporary = new List<string>();

        public Game(params string[] paths)
        {
            try { foreach (string p in paths) if (!string.IsNullOrEmpty(p)) Add(new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16), 0); }
            catch (Exception) { Dispose(); throw; }
        }

        void Add(Stream s, int depth)
        {
            ZipSource zip;
            try { zip = new ZipSource(s); } catch (Exception) { s.Dispose(); throw; }
            open.Add(zip);
            foreach (ZipItem i in zip.Items)
            {
                if (i.IsFolder) continue;
                string name = i.Name.ToLowerInvariant();
                if (depth < 2 && (name.EndsWith(".obb") || name.EndsWith(".apk")))
                {
                    if (i.Method == 0) { Add(zip.Flow(i), depth + 1); continue; }
                    string t = Path.GetTempFileName(); temporary.Add(t);
                    using (Stream from = zip.Flow(i)) using (var to = new FileStream(t, FileMode.Create)) from.CopyTo(to);
                    Add(new FileStream(t, FileMode.Open, FileAccess.Read), depth + 1);
                }
                else { string at = Home(i.Name); if (at != null) files[at] = new Place { Zip = zip, Item = i }; }
            }
        }

        const string Bundles = "assets/AssetBundles/", Better = "assets/battlecast/models/", Apple = "/Data/Raw/AssetBundles/"; readonly HashSet<string> better = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>true when the graphics of the iPad version are here: in an APK that Battlecast Builder made with it, or its own file.</summary>
        public bool Fine { get { return better.Any(n => n.StartsWith(Characters, StringComparison.OrdinalIgnoreCase)); } }
        /// <summary>Where a file goes. The builder puts what it converts next to the game, and the iPad version has its own folders and endings: here they take the place of the Android ones. null: not needed.</summary>
        string Home(string name)
        {
            string at; int apple = name.IndexOf(Apple, StringComparison.OrdinalIgnoreCase); if (name.StartsWith(Better, StringComparison.OrdinalIgnoreCase)) at = Bundles + name.Substring(Better.Length); else if (name.StartsWith("Payload/", StringComparison.OrdinalIgnoreCase)) { if (apple < 0) return null; at = Bundles + name.Substring(apple + Apple.Length); if (!at.StartsWith(Characters, StringComparison.OrdinalIgnoreCase)) return null; }
            else return better.Contains(name) ? null : name;
            if (at.EndsWith(".shq", StringComparison.OrdinalIgnoreCase)) at = at.Substring(0, at.Length - 4) + ".slq"; better.Add(at); return at;
        }

        public bool Has(string name) { return files.ContainsKey(Usual(name)); }
        string Usual(string name) { return better.Count > 0 && !files.ContainsKey(name) && name.EndsWith(".shq", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) + ".slq" : name; }
        public IEnumerable<string> Names { get { return files.Keys; } }
        public byte[] Read(string name)
        {
            Place p;
            if (!files.TryGetValue(Usual(name), out p)) throw new FileNotFoundException("Missing in this game: " + name);
            lock (p.Zip) return ZipSource.Unpack(p.Item, p.Zip.Raw(p.Item));
        }
        public Pack Bundle(string name) { return Pack.Open(Read("assets/AssetBundles/" + name)); }
        /// <summary>A character, with the file it shares with others: the Spell Punks have one body and one set of movements for all of them.</summary>
        public Pack Character(string file) { return Pack.Open(Read(Characters + file.ToLowerInvariant() + ".slq"), n => n.StartsWith("battlemode/characters/") && Has("assets/AssetBundles/" + n) ? Read("assets/AssetBundles/" + n) : null); }
        const string Characters = "assets/AssetBundles/battlemode/characters/";

        public void Dispose()
        {
            foreach (IDisposable d in Enumerable.Reverse(open)) d.Dispose();
            foreach (string t in temporary) try { File.Delete(t); } catch (IOException) { }
        }
    }

    /// <summary>The objects of one bundle.</summary>
    class Pack
    {
        class Node { public string Type, Name; public int Size, Flags; public bool Array; public List<Node> Below = new List<Node>(); }
        public class Thing
        {
            public long Id; public int Class; internal int Kind, Start, Length; public Pack Home;
            Map read;
            public Map Read() { return read ?? (read = Home.Value(this)); }
            public string Name { get { object n; return Read().TryGetValue("m_Name", out n) ? n as string ?? "" : ""; } }
        }

        readonly byte[] data;
        readonly Dictionary<int, Node> kinds = new Dictionary<int, Node>();
        public readonly Dictionary<long, Thing> Things = new Dictionary<long, Thing>();
        /// <summary>Name in the game, in small letters -> object.</summary>
        public readonly Dictionary<string, Thing> Container = new Dictionary<string, Thing>();
        static Dictionary<int, string> common;

        static int Big(byte[] b, int p) { return b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]; }

        readonly List<string> outside = new List<string>(); Dictionary<string, Pack> beside;

        public static Pack Open(byte[] file) { return Files(file)[0].Value(); }

        /// <summary>With the bundles it needs: "find" gives those that matter, by their name in the game.</summary>
        public static Pack Open(byte[] file, Func<string, byte[]> find)
        {
            var all = new Dictionary<string, Pack>(); var seen = new HashSet<string>(); Func<byte[], Pack> open = null;
            open = b =>
            {
                var f = Files(b)[0]; Pack p = f.Value(); p.beside = all; all[f.Key.ToLowerInvariant()] = p;
                foreach (Thing t in p.Of(142).ToList()) { object names; if (t.Read().TryGetValue("m_Dependencies", out names)) foreach (object n in (System.Collections.IEnumerable)names) if (seen.Add((string)n)) { byte[] other = find((string)n); if (other != null) open(other); } }
                return p;
            };
            return open(file);
        }

        // Some files of the game are in an older box: UnityRaw 3, not compressed
        static List<KeyValuePair<string, Func<Pack>>> Files(byte[] b)
        {
            var r = new List<KeyValuePair<string, Func<Pack>>>(); int p = 0; Func<string> word = () => { int from = p; while (b[p++] != 0) { } return Encoding.UTF8.GetString(b, from, p - 1 - from); };
            string kind = word(); int format = Big(b, p); p += 4;
            if (kind != "UnityRaw" || format >= 6) { var o = new Bundle(b); for (int i = 0; i < o.Files; i++) { int n = i; r.Add(new KeyValuePair<string, Func<Pack>>(o.NameOf(i), () => new Pack(o.File(n)))); } return r; }
            word(); word(); int start = Big(b, p + 4); p = start; int count = Big(b, p); p += 4;
            for (int i = 0; i < count; i++) { string name = word(); int at = start + Big(b, p), size = Big(b, p + 4); p += 8; r.Add(new KeyValuePair<string, Func<Pack>>(name, () => { var f = new byte[size]; Buffer.BlockCopy(b, at, f, 0, size); return new Pack(f); })); }
            return r;
        }

        /// <summary>The files of a stage: the objects in the last one, their shapes and pictures in the others.</summary>
        public static Pack Scene(byte[] file)
        {
            var all = new Dictionary<string, Pack>(); Pack last = null;
            foreach (var f in Files(file))
            {
                Pack p; try { p = f.Value(); } catch (InvalidDataException) { continue; }
                p.beside = all; all[f.Key.ToLowerInvariant()] = p; if (last == null || p.Of(4).Any()) last = p;
            }
            if (last == null) throw new InvalidDataException("no stage in this file");
            return last;
        }

        public Pack(byte[] file)
        {
            data = file;
            if (common == null)
            {
                var c = new Dictionary<int, string>();
                using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("strings.txt")))
                    for (string l; (l = r.ReadLine()) != null; ) { int i = l.IndexOf(' '); c[int.Parse(l.Substring(0, i))] = l.Substring(i + 1); }
                common = c;
            }
            int objects = Big(file, 12), p = 20;
            if (Big(file, 8) != 15) throw new InvalidDataException("not a Unity 5.3 file");
            while (file[p++] != 0) { }
            p += 4;
            bool trees = file[p++] != 0;
            for (int n = Int(ref p); n > 0; n--)
            {
                int kind = Int(ref p); p += kind < 0 ? 32 : 16;
                if (!trees) continue;
                int count = Int(ref p), size = Int(ref p), words = p + 24 * count;
                var path = new List<Node>();
                for (int i = 0; i < count; i++, p += 24)
                {
                    int level = file[p + 2];
                    var node = new Node { Array = file[p + 3] != 0, Type = Word(words, BitConverter.ToInt32(file, p + 4)), Name = Word(words, BitConverter.ToInt32(file, p + 8)), Size = BitConverter.ToInt32(file, p + 12), Flags = BitConverter.ToInt32(file, p + 20) };
                    if (level > 0) path[level - 1].Below.Add(node); else kinds[kind] = node;
                    if (path.Count > level) path.RemoveRange(level, path.Count - level);
                    path.Add(node);
                }
                p = words + size;
            }
            for (int n = Int(ref p); n > 0; n--)
            {
                p = p + 3 & ~3;
                var t = new Thing { Home = this, Id = BitConverter.ToInt64(file, p), Start = objects + BitConverter.ToInt32(file, p + 8), Length = BitConverter.ToInt32(file, p + 12), Kind = BitConverter.ToInt32(file, p + 16), Class = BitConverter.ToUInt16(file, p + 20) };
                Things[t.Id] = t; p += 25;
            }
            for (int n = Int(ref p); n > 0; n--) p = (p + 4 + 3 & ~3) + 8;
            for (int n = Int(ref p); n > 0; n--)
            {
                while (file[p++] != 0) { }
                p += 20; int from = p; while (file[p] != 0) p++;
                outside.Add(Encoding.UTF8.GetString(file, from, p++ - from).ToLowerInvariant());
            }
            foreach (Thing t in Things.Values.Where(x => x.Class == 142).ToList())
                foreach (Map e in (object[])t.Read()["m_Container"]) { Thing to = Follow(((Map)e["second"])["asset"]); if (to != null) Container[((string)e["first"]).ToLowerInvariant()] = to; }
        }

        string Word(int words, int at)
        {
            string s;
            if (at < 0) return common.TryGetValue(at & 0x7fffffff, out s) ? s : "?";
            int from = words + at; return Encoding.UTF8.GetString(data, from, Array.IndexOf(data, (byte)0, from) - from);
        }
        int Int(ref int p) { p += 4; return BitConverter.ToInt32(data, p - 4); }

        /// <summary>The object a reference points to, when it is in the same bundle.</summary>
        public Thing Follow(object pointer)
        {
            var m = pointer as Map; Thing t; Pack p = this; if (m == null) return null;
            int file = Convert.ToInt32(m["m_FileID"]);
            if (file != 0 && (beside == null || file > outside.Count || !beside.TryGetValue(outside[file - 1].Substring(outside[file - 1].LastIndexOf('/') + 1), out p))) return null;
            return p.Things.TryGetValue(Convert.ToInt64(m["m_PathID"]), out t) ? t : null;
        }
        /// <summary>In this file and in those that came with it.</summary>
        public IEnumerable<Thing> Everywhere(int kind) { return (beside == null ? new List<Pack> { this } : beside.Values.ToList()).SelectMany(p => p.Of(kind)); }
        public IEnumerable<Thing> Of(int kind) { return Things.Values.Where(t => t.Class == kind); }

        Map Value(Thing t)
        {
            Node n;
            if (!kinds.TryGetValue(t.Kind, out n)) throw new InvalidDataException("unknown object");
            int p = t.Start; var r = (Map)Read(n, ref p);
            return r;
        }

        object Read(Node n, ref int p)
        {
            object v; bool align = (n.Flags & 0x4000) != 0;
            if (n.Below.Count == 0) v = Simple(n.Type, n.Size, ref p);
            else if (n.Type == "string") { int c = Int(ref p); v = Encoding.UTF8.GetString(data, p, c); p = p + c + 3 & ~3; return v; }
            else if (n.Below.Count == 1 && n.Below[0].Array || n.Array)
            {
                Node a = n.Array ? n : n.Below[0], item = a.Below[1]; int c = Int(ref p);
                align |= (a.Flags & 0x4000) != 0;
                if (n.Type == "TypelessData" || item.Below.Count == 0 && item.Size == 1) { var b = new byte[c]; Buffer.BlockCopy(data, p, b, 0, c); p += c; v = b; }
                else if (item.Below.Count == 0 && item.Type == "float") { var b = new float[c]; Buffer.BlockCopy(data, p, b, 0, 4 * c); p += 4 * c; v = b; }
                else if (item.Below.Count == 0 && (item.Type == "int" || item.Type == "unsigned int" || item.Type == "SInt32" || item.Type == "UInt32")) { var b = new uint[c]; Buffer.BlockCopy(data, p, b, 0, 4 * c); p += 4 * c; v = b; }
                else { var l = new object[c]; for (int i = 0; i < c; i++) l[i] = Read(item, ref p); v = l; }
            }
            else if (n.Type == "TypelessData") { int c = Int(ref p); var b = new byte[c]; Buffer.BlockCopy(data, p, b, 0, c); p += c; v = b; align = true; }
            else { var m = new Map(); foreach (Node b in n.Below) m[b.Name] = Read(b, ref p); v = m; }
            if (align) p = p + 3 & ~3;
            return v;
        }

        object Simple(string type, int size, ref int p)
        {
            int q = p; p += size;
            switch (type)
            {
                case "bool": return data[q] != 0;
                case "SInt8": case "char": return (int)(sbyte)data[q];
                case "UInt8": return (int)data[q];
                case "SInt16": case "short": return (int)BitConverter.ToInt16(data, q);
                case "UInt16": case "unsigned short": return (int)BitConverter.ToUInt16(data, q);
                case "float": return BitConverter.ToSingle(data, q);
                case "double": return BitConverter.ToDouble(data, q);
                case "SInt64": case "long long": return BitConverter.ToInt64(data, q);
                case "UInt64": case "unsigned long long": return BitConverter.ToUInt64(data, q);
                case "unsigned int": case "UInt32": return (long)BitConverter.ToUInt32(data, q);
                default: if (size == 4) return BitConverter.ToInt32(data, q); if (size == 0) return null; throw new InvalidDataException("type " + type);
            }
        }
    }

    /// <summary>A picture of the game, as red, green, blue, alpha, first line at the bottom like in Unity.</summary>
    class Bits
    {
        public int W, H; public byte[] Data;

        public static Bits Read(Pack.Thing t)
        {
            Map m = t.Read();
            return Read((byte[])m["image data"], (int)m["m_Width"], (int)m["m_Height"], (int)m["m_TextureFormat"]);
        }

        public static Bits Read(byte[] b, int w, int h, int format)
        {
            var r = new Bits { W = w, H = h, Data = new byte[w * h * 4] }; byte[] o = r.Data; int n = w * h;
            switch (format)
            {
                case 1: for (int i = 0; i < n; i++) { o[i * 4] = o[i * 4 + 1] = o[i * 4 + 2] = 255; o[i * 4 + 3] = b[i]; } break;
                case 2: for (int i = 0; i < n; i++) { int v = b[i * 2] | b[i * 2 + 1] << 8; o[i * 4 + 3] = (byte)((v >> 12) * 17); o[i * 4] = (byte)((v >> 8 & 15) * 17); o[i * 4 + 1] = (byte)((v >> 4 & 15) * 17); o[i * 4 + 2] = (byte)((v & 15) * 17); } break;
                case 3: for (int i = 0; i < n; i++) { o[i * 4] = b[i * 3]; o[i * 4 + 1] = b[i * 3 + 1]; o[i * 4 + 2] = b[i * 3 + 2]; o[i * 4 + 3] = 255; } break;
                case 4: Buffer.BlockCopy(b, 0, o, 0, n * 4); break;
                case 5: for (int i = 0; i < n; i++) { o[i * 4 + 3] = b[i * 4]; o[i * 4] = b[i * 4 + 1]; o[i * 4 + 1] = b[i * 4 + 2]; o[i * 4 + 2] = b[i * 4 + 3]; } break;
                case 7: for (int i = 0; i < n; i++) { int v = b[i * 2] | b[i * 2 + 1] << 8, x = v >> 11, y = v >> 5 & 63, z = v & 31; o[i * 4] = (byte)(x << 3 | x >> 2); o[i * 4 + 1] = (byte)(y << 2 | y >> 4); o[i * 4 + 2] = (byte)(z << 3 | z >> 2); o[i * 4 + 3] = 255; } break;
                case 13: for (int i = 0; i < n; i++) { int v = b[i * 2] | b[i * 2 + 1] << 8; o[i * 4] = (byte)((v >> 12) * 17); o[i * 4 + 1] = (byte)((v >> 8 & 15) * 17); o[i * 4 + 2] = (byte)((v >> 4 & 15) * 17); o[i * 4 + 3] = (byte)((v & 15) * 17); } break;
                case 30: case 31: case 32: case 33:
                    uint[] c = Pvrtc.Decode(b, 0, w, h, format < 32); for (int i = 0; i < n; i++) { o[i * 4] = (byte)c[i]; o[i * 4 + 1] = (byte)(c[i] >> 8); o[i * 4 + 2] = (byte)(c[i] >> 16); o[i * 4 + 3] = (byte)(c[i] >> 24); } break;
                case 34: case 45: Etc(b, 8, 0, o, w, h, false); break;
                case 47: Etc(b, 16, 8, o, w, h, true); break;
                default: throw new InvalidDataException("picture format " + format);
            }
            return r;
        }

        static readonly int[] Small = { 2, 5, 9, 13, 18, 24, 33, 47 }, Large = { 8, 17, 29, 42, 60, 80, 106, 183 }, Far = { 3, 6, 11, 16, 23, 32, 41, 64 };
        static readonly int[][] Steps =
        {
            new[] { -3, -6, -9, -15, 2, 5, 8, 14 }, new[] { -3, -7, -10, -13, 2, 6, 9, 12 }, new[] { -2, -5, -8, -13, 1, 4, 7, 12 }, new[] { -2, -4, -6, -13, 1, 3, 5, 12 }, new[] { -3, -6, -8, -12, 2, 5, 7, 11 }, new[] { -3, -7, -9, -11, 2, 6, 8, 10 },
            new[] { -4, -7, -8, -11, 3, 6, 7, 10 }, new[] { -3, -5, -8, -11, 2, 4, 7, 10 }, new[] { -2, -6, -8, -10, 1, 5, 7, 9 }, new[] { -2, -5, -8, -10, 1, 4, 7, 9 }, new[] { -2, -4, -8, -10, 1, 3, 7, 9 }, new[] { -2, -5, -7, -10, 1, 4, 6, 9 },
            new[] { -3, -4, -7, -10, 2, 3, 6, 9 }, new[] { -1, -2, -3, -10, 0, 1, 2, 9 }, new[] { -4, -6, -8, -9, 3, 5, 7, 8 }, new[] { -3, -5, -7, -9, 2, 4, 6, 8 },
        };
        static byte Clamp(int v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }
        static int Sign(int v, int bits) { return v >= 1 << bits - 1 ? v - (1 << bits) : v; }

        // ETC1 and ETC2, blocks of 4 x 4 written column by column; with alpha, 8 bytes of transparency (EAC) come first
        static void Etc(byte[] b, int size, int color, byte[] o, int w, int h, bool alpha)
        {
            int across = (w + 3) / 4; var c = new int[4, 3];
            for (int by = 0; by * 4 < h; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    int p = (by * across + bx) * size;
                    if (p + size > b.Length) return;
                    int q = p + color; uint bits = (uint)(b[q + 4] << 24 | b[q + 5] << 16 | b[q + 6] << 8 | b[q + 7]);
                    int r = b[q], g = b[q + 1], l = b[q + 2], f = b[q + 3], mode = 0;       // 0: two halves, 1: T, 2: H, 3: flat gradient
                    int r1, g1, b1, r2, g2, b2;
                    if ((f & 2) == 0)
                    {
                        r1 = (r >> 4) * 17; r2 = (r & 15) * 17; g1 = (g >> 4) * 17; g2 = (g & 15) * 17; b1 = (l >> 4) * 17; b2 = (l & 15) * 17;
                    }
                    else
                    {
                        int R = (r >> 3) + Sign(r & 7, 3), G = (g >> 3) + Sign(g & 7, 3), B = (l >> 3) + Sign(l & 7, 3);
                        if (R < 0 || R > 31) mode = 1; else if (G < 0 || G > 31) mode = 2; else if (B < 0 || B > 31) mode = 3;
                        r1 = r >> 3; g1 = g >> 3; b1 = l >> 3; r1 = r1 << 3 | r1 >> 2; g1 = g1 << 3 | g1 >> 2; b1 = b1 << 3 | b1 >> 2; r2 = R << 3 | R >> 2; g2 = G << 3 | G >> 2; b2 = B << 3 | B >> 2;
                    }
                    if (mode == 1)
                    {
                        r1 = (r >> 1 & 12 | r & 3) * 17; g1 = (g >> 4) * 17; b1 = (g & 15) * 17; r2 = (l >> 4) * 17; g2 = (l & 15) * 17; b2 = (f >> 4) * 17;
                        int d = Far[f >> 1 & 6 | f & 1];
                        Put(c, 0, r1, g1, b1); Put(c, 1, r2 + d, g2 + d, b2 + d); Put(c, 2, r2, g2, b2); Put(c, 3, r2 - d, g2 - d, b2 - d);
                    }
                    else if (mode == 2)
                    {
                        r1 = r >> 3 & 15; g1 = (r & 7) << 1 | g >> 4 & 1; b1 = g & 8 | (g & 3) << 1 | l >> 7; r2 = l >> 3 & 15; g2 = (l & 7) << 1 | f >> 7; b2 = f >> 3 & 15;
                        int d = Far[f & 4 | (f & 1) << 1 | ((r1 << 8 | g1 << 4 | b1) >= (r2 << 8 | g2 << 4 | b2) ? 1 : 0)];
                        r1 *= 17; g1 *= 17; b1 *= 17; r2 *= 17; g2 *= 17; b2 *= 17;
                        Put(c, 0, r1 + d, g1 + d, b1 + d); Put(c, 1, r1 - d, g1 - d, b1 - d); Put(c, 2, r2 + d, g2 + d, b2 + d); Put(c, 3, r2 - d, g2 - d, b2 - d);
                    }
                    int ro = 0, go = 0, bo = 0, rh = 0, gh = 0, bh = 0, rv = 0, gv = 0, bv = 0;
                    if (mode == 3)
                    {
                        int e = b[q + 4], k = b[q + 5], m = b[q + 6], n = b[q + 7];
                        ro = r >> 1 & 63; go = (r & 1) << 6 | g >> 1 & 63; bo = (g & 1) << 5 | l & 24 | (l & 3) << 1 | f >> 7; rh = f >> 1 & 62 | f & 1; gh = e >> 1; bh = (e & 1) << 5 | k >> 3; rv = (k & 7) << 3 | m >> 5; gv = (m & 31) << 2 | n >> 6; bv = n & 63;
                        ro = ro << 2 | ro >> 4; bo = bo << 2 | bo >> 4; rh = rh << 2 | rh >> 4; bh = bh << 2 | bh >> 4; rv = rv << 2 | rv >> 4; bv = bv << 2 | bv >> 4; go = go << 1 | go >> 6; gh = gh << 1 | gh >> 6; gv = gv << 1 | gv >> 6;
                    }
                    int t1 = f >> 5, t2 = f >> 2 & 7; bool flip = (f & 1) != 0;
                    ulong a = 0; int ab = 0, am = 0; int[] at = null;
                    if (alpha) { ab = b[p]; am = b[p + 1] >> 4; at = Steps[b[p + 1] & 15]; for (int i = 2; i < 8; i++) a = a << 8 | b[p + i]; }
                    for (int x = 0; x < 4; x++)
                        for (int y = 0; y < 4; y++)
                        {
                            int X = bx * 4 + x, Y = by * 4 + y, i = x * 4 + y;
                            if (X >= w || Y >= h) continue;
                            int to = (Y * w + X) * 4, low = (int)(bits >> i & 1), high = (int)(bits >> i + 16 & 1);
                            if (mode == 0)
                            {
                                bool second = flip ? y > 1 : x > 1; int t = second ? t2 : t1, d = low != 0 ? Large[t] : Small[t]; if (high != 0) d = -d;
                                o[to] = Clamp((second ? r2 : r1) + d); o[to + 1] = Clamp((second ? g2 : g1) + d); o[to + 2] = Clamp((second ? b2 : b1) + d);
                            }
                            else if (mode == 3)
                            {
                                o[to] = Clamp((x * (rh - ro) + y * (rv - ro) + 4 * ro + 2) >> 2); o[to + 1] = Clamp((x * (gh - go) + y * (gv - go) + 4 * go + 2) >> 2); o[to + 2] = Clamp((x * (bh - bo) + y * (bv - bo) + 4 * bo + 2) >> 2);
                            }
                            else { int k = high << 1 | low; o[to] = (byte)c[k, 0]; o[to + 1] = (byte)c[k, 1]; o[to + 2] = (byte)c[k, 2]; }
                            o[to + 3] = alpha ? Clamp(ab + am * at[(int)(a >> 45 - 3 * i & 7)]) : (byte)255;
                        }
                }
        }
        static void Put(int[,] c, int i, int r, int g, int b) { c[i, 0] = Clamp(r); c[i, 1] = Clamp(g); c[i, 2] = Clamp(b); }

        public System.Drawing.Bitmap Bitmap(bool alpha)
        {
            var b = new System.Drawing.Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var d = b.LockBits(new System.Drawing.Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); var line = new byte[W * 4];
            for (int y = 0; y < H; y++)
            {
                int from = (H - 1 - y) * W * 4;
                for (int x = 0; x < W * 4; x += 4) { line[x] = Data[from + x + 2]; line[x + 1] = Data[from + x + 1]; line[x + 2] = Data[from + x]; line[x + 3] = alpha ? Data[from + x + 3] : (byte)255; }
                System.Runtime.InteropServices.Marshal.Copy(line, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), line.Length);
            }
            b.UnlockBits(d); return b;
        }
    }
}
