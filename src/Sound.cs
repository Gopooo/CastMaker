// The sounds of the player's own copy of the game: Wwise banks (version 113), the Vorbis of Wwise, and a small mixer for Windows.
// The code books (codebooks.bin, aoTuV) come from ww2ogg, Copyright (c) 2002 Xiph.org Foundation, (c) 2009-2016 Adam Gashlin, BSD license (LICENSE-ww2ogg.txt).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BattlecastMaker
{
    /// <summary>A decoded sound.</summary>
    class Wave { public int Rate, Channels; public short[] Data; }

    /// <summary>Vorbis I as Wwise writes it: no Ogg pages, a shorter setup, code books kept outside of the file.</summary>
    class Vorbis
    {
        class Reader
        {
            readonly byte[] b; int at, end; public Reader(byte[] b, int from, int length) { this.b = b; at = from * 8; end = (from + length) * 8; }
            public bool Over; public int Read(int n) { int v = 0; for (int i = 0; i < n; i++, at++) { if (at >= end) { Over = true; return v; } v |= (b[at >> 3] >> (at & 7) & 1) << i; } return v; }
            public uint Long(int n) { uint low = (uint)Read(Math.Min(16, n)); return n > 16 ? low | (uint)Read(n - 16) << 16 : low; }
        }

        class Book
        {
            public int Dim, Entries; int[] lengths; public float[] Table; int[] child; int nodes = 1;
            public Book(Reader r)
            {
                Dim = r.Read(4); Entries = r.Read(14); lengths = new int[Entries];
                if (r.Read(1) != 0) { int l = r.Read(5) + 1; for (int i = 0; i < Entries; l++) for (int n = r.Read(Log(Entries - i)); n > 0 && i < Entries; n--) lengths[i++] = l; }
                else { int size = r.Read(3); bool sparse = r.Read(1) != 0; for (int i = 0; i < Entries; i++) if (!sparse || r.Read(1) != 0) lengths[i] = r.Read(size) + 1; }
                if (r.Read(1) != 0)
                {
                    float low = Float(r.Long(32)), step = Float(r.Long(32)); int bits = r.Read(4) + 1; bool add = r.Read(1) != 0; int n = (int)Math.Floor(Math.Pow(Entries, 1.0 / Dim)); while (Power(n + 1, Dim) <= Entries) n++; while (Power(n, Dim) > Entries) n--;
                    var m = new int[n]; for (int i = 0; i < n; i++) m[i] = r.Read(bits); Table = new float[Entries * Dim];
                    for (int i = 0; i < Entries; i++) { float last = 0; int by = 1; for (int d = 0; d < Dim; d++) { float v = m[i / by % n] * step + low + last; if (add) last = v; Table[i * Dim + d] = v; by *= n; } }
                }
                Build();
            }
            static long Power(long a, int n) { long v = 1; while (n-- > 0 && v < 1 << 30) v *= a; return v; }
            static float Float(uint x) { double m = x & 0x1fffff; if ((x & 0x80000000) != 0) m = -m; return (float)(m * Math.Pow(2, (int)((x & 0x7fe00000) >> 21) - 788)); }
            // The tree of the codes: each entry takes the first free leaf at its depth
            void Build()
            {
                child = new int[2 * (2 * Entries + 64)]; int used = lengths.Count(l => l > 0);
                if (used == 0) return;
                var free = new uint[33]; int first = Array.FindIndex(lengths, l => l > 0); Put(0, lengths[first], first); for (int i = 1; i <= lengths[first]; i++) free[i] = 1u << 32 - i;
                for (int e = first + 1; e < Entries; e++)
                {
                    int l = lengths[e], z = l; if (l == 0) continue; while (z > 0 && free[z] == 0) z--; if (z == 0) throw new InvalidDataException("sound book");
                    uint c = free[z]; free[z] = 0; Put(c, l, e); for (int y = l; y > z; y--) free[y] = c + (1u << 32 - y);
                }
            }
            void Put(uint code, int length, int entry)
            {
                int n = 0; for (int i = 0; i < length; i++) { int k = n * 2 + (int)(code >> 31 - i & 1); if (i == length - 1) child[k] = -entry - 1; else { if (child[k] == 0) { child[k] = nodes++; if (nodes * 2 + 2 > child.Length) Array.Resize(ref child, child.Length * 2); } n = child[k]; } }
            }
            public int Next(Reader r) { int n = 0; for (int i = 0; i < 33; i++) { int c = child[n * 2 + r.Read(1)]; if (r.Over || c == 0) { r.Over = true; return -1; } if (c < 0) return -c - 1; n = c; } return -1; }
        }

        class Floor { public int[] Part, Dim, Sub, Master, X, Order, Low, High; public int[][] Books; public int By; }
        class Residue { public int Type, Begin, End, Size, Classes, Master; public int[][] Books; }
        class Mapping { public int[] Magnitude, Angle, Mux, Floor, Residue; }

        static int Log(int v) { int n = 0; while (v > 0) { n++; v >>= 1; } return n; }
        static byte[] library; static readonly Dictionary<int, Book> known = new Dictionary<int, Book>();
        static Book Known(int id)
        {
            lock (known)
            {
                Book k; if (known.TryGetValue(id, out k)) return k;
                if (library == null) using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("codebooks.bin")) using (var m = new MemoryStream()) { s.CopyTo(m); library = m.ToArray(); }
                int table = BitConverter.ToInt32(library, library.Length - 4), from = BitConverter.ToInt32(library, table + 4 * id), to = BitConverter.ToInt32(library, table + 4 * id + 4); return known[id] = new Book(new Reader(library, from, to - from));
            }
        }

        readonly byte[] b; readonly int channels, rate; readonly bool modified; readonly int[] size = new int[2]; Book[] books; Floor[] floors; Residue[] residues; Mapping[] mappings; int[] modeBig, modeMap; readonly float[][] window = new float[2][];

        /// <summary>file: a .wem, RIFF with its "fmt " and "data".</summary>
        public static Wave Decode(byte[] file) { var v = new Vorbis(file); return v.result; }
        Wave result;

        Vorbis(byte[] file)
        {
            b = file; int format = 0, formatSize = 0, data = 0, length = 0;
            for (int p = 12; p + 8 <= b.Length; ) { string n = Encoding.ASCII.GetString(b, p, 4); int l = BitConverter.ToInt32(b, p + 4); if (n == "fmt ") { format = p + 8; formatSize = l; } if (n == "data") { data = p + 8; length = Math.Min(l, b.Length - data); } p += 8 + l + (l & 1); }
            if (format == 0 || data == 0) throw new InvalidDataException("sound"); int kind = BitConverter.ToUInt16(b, format); channels = BitConverter.ToUInt16(b, format + 2); rate = BitConverter.ToInt32(b, format + 4);
            if (kind != 0xffff || formatSize != 0x42) throw new InvalidDataException("sound " + kind.ToString("x"));
            int v = format + 0x18, samples = BitConverter.ToInt32(b, v), signal = BitConverter.ToInt32(b, v + 4), setup = data + BitConverter.ToInt32(b, v + 0x10), audio = data + BitConverter.ToInt32(b, v + 0x14); modified = signal != 0x4a && signal != 0x4b && signal != 0x69 && signal != 0x70;
            size[0] = 1 << b[v + 0x28]; size[1] = 1 << b[v + 0x29];
            Setup(new Reader(b, setup + 2, BitConverter.ToUInt16(b, setup)));
            for (int i = 0; i < 2; i++) { int n = size[i] / 2; window[i] = new float[n]; for (int k = 0; k < n; k++) { double s = Math.Sin((k + 0.5) / n * Math.PI / 2); window[i][k] = (float)Math.Sin(Math.PI / 2 * s * s); } }
            var o = new float[channels][]; for (int c = 0; c < channels; c++) o[c] = new float[samples + size[1] * 2];
            var packets = new List<int[]>(); for (int p = audio; p + 2 <= data + length; ) { int l = BitConverter.ToUInt16(b, p); if (l == 0 && p + 2 >= data + length) break; packets.Add(new[] { p + 2, Math.Min(l, data + length - p - 2) }); p += 2 + l; }
            int bits = Log(modeBig.Length - 1), centre = 0, before = -1;
            for (int i = 0; i < packets.Count; i++)
            {
                var r = new Reader(b, packets[i][0], packets[i][1]); if (!modified) r.Read(1); int mode = r.Read(bits); if (mode >= modeBig.Length) break; int big = modeBig[mode], after = big;
                bool longBefore = before < 0 || before == 1;
                if (big == 1) { if (modified) { if (i + 1 < packets.Count) { int m = new Reader(b, packets[i + 1][0], packets[i + 1][1]).Read(bits); after = m < modeBig.Length ? modeBig[m] : 0; } } else { longBefore = r.Read(1) != 0; after = r.Read(1); } }
                int n = size[big]; centre += before < 0 ? 0 : size[before] / 4 + n / 4; float[][] block = Block(r, modeMap[mode], n);
                // the first packet only prepares the second one
                int lw = big == 1 && !longBefore ? 0 : big, rw = big == 1 && after == 0 ? 0 : big, ln = size[lw] / 2, rn = size[rw] / 2;
                for (int c = 0; c < channels; c++)
                {
                    float[] x = block[c], y = o[c]; int from = centre - n / 2;
                    for (int k = 0; k < n; k++)
                    {
                        float w; if (k < n / 2) { int q = k - (n / 4 - ln / 2); w = q < 0 ? 0 : q >= ln ? 1 : window[lw][q]; } else { int q = k - (3 * n / 4 - rn / 2); w = q < 0 ? 1 : q >= rn ? 0 : window[rw][rn - 1 - q]; }
                        int t = from + k; if (t >= 0 && t < y.Length) y[t] += x[k] * w;
                    }
                }
                before = big;
            }
            result = new Wave { Rate = rate, Channels = channels, Data = new short[samples * channels] };
            for (int c = 0; c < channels; c++) for (int i = 0; i < samples; i++) { float f = o[c][i] * 32767; result.Data[i * channels + c] = (short)(f > 32767 ? 32767 : f < -32768 ? -32768 : f); }
        }

        void Setup(Reader r)
        {
            books = new Book[r.Read(8) + 1]; for (int i = 0; i < books.Length; i++) books[i] = Known(r.Read(10));
            floors = new Floor[r.Read(6) + 1];
            for (int i = 0; i < floors.Length; i++)
            {
                var f = floors[i] = new Floor { Part = new int[r.Read(5)] }; for (int k = 0; k < f.Part.Length; k++) f.Part[k] = r.Read(4); int classes = f.Part.DefaultIfEmpty(-1).Max() + 1;
                f.Dim = new int[classes]; f.Sub = new int[classes]; f.Master = new int[classes]; f.Books = new int[classes][];
                for (int k = 0; k < classes; k++) { f.Dim[k] = r.Read(3) + 1; f.Sub[k] = r.Read(2); if (f.Sub[k] != 0) f.Master[k] = r.Read(8); f.Books[k] = new int[1 << f.Sub[k]]; for (int m = 0; m < f.Books[k].Length; m++) f.Books[k][m] = r.Read(8) - 1; }
                f.By = r.Read(2) + 1; int range = r.Read(4); var x = new List<int> { 0, 1 << range }; foreach (int p in f.Part) for (int m = 0; m < f.Dim[p]; m++) x.Add(r.Read(range));
                f.X = x.ToArray(); f.Order = Enumerable.Range(0, x.Count).OrderBy(k => f.X[k]).ToArray(); f.Low = new int[x.Count]; f.High = new int[x.Count];
                for (int k = 2; k < x.Count; k++) { int lo = 0, hi = 1; for (int m = 0; m < k; m++) { if (f.X[m] < f.X[k] && f.X[m] > f.X[lo]) lo = m; if (f.X[m] > f.X[k] && f.X[m] < f.X[hi]) hi = m; } f.Low[k] = lo; f.High[k] = hi; }
            }
            residues = new Residue[r.Read(6) + 1];
            for (int i = 0; i < residues.Length; i++)
            {
                var e = residues[i] = new Residue { Type = r.Read(2), Begin = r.Read(24), End = r.Read(24), Size = r.Read(24) + 1, Classes = r.Read(6) + 1, Master = r.Read(8) }; var cascade = new int[e.Classes];
                for (int k = 0; k < e.Classes; k++) { cascade[k] = r.Read(3); if (r.Read(1) != 0) cascade[k] |= r.Read(5) << 3; }
                e.Books = cascade.Select(c => Enumerable.Range(0, 8).Select(k => (c >> k & 1) != 0 ? r.Read(8) : -1).ToArray()).ToArray();
            }
            mappings = new Mapping[r.Read(6) + 1];
            for (int i = 0; i < mappings.Length; i++)
            {
                var m = mappings[i] = new Mapping(); int subs = r.Read(1) != 0 ? r.Read(4) + 1 : 1, steps = r.Read(1) != 0 ? r.Read(8) + 1 : 0, bits = Log(channels - 1); m.Magnitude = new int[steps]; m.Angle = new int[steps];
                for (int k = 0; k < steps; k++) { m.Magnitude[k] = r.Read(bits); m.Angle[k] = r.Read(bits); }
                r.Read(2); m.Mux = new int[channels]; if (subs > 1) for (int c = 0; c < channels; c++) m.Mux[c] = r.Read(4); m.Floor = new int[subs]; m.Residue = new int[subs]; for (int k = 0; k < subs; k++) { r.Read(8); m.Floor[k] = r.Read(8); m.Residue[k] = r.Read(8); }
            }
            int modes = r.Read(6) + 1; modeBig = new int[modes]; modeMap = new int[modes]; for (int i = 0; i < modes; i++) { modeBig[i] = r.Read(1); modeMap[i] = r.Read(8); }
        }

        float[][] Block(Reader r, int map, int n)
        {
            Mapping m = mappings[map]; int half = n / 2; var curve = new float[channels][]; var rest = new float[channels][]; var empty = new bool[channels];
            for (int c = 0; c < channels; c++) { curve[c] = Curve(r, floors[m.Floor[m.Mux[c]]], half); rest[c] = new float[half]; empty[c] = curve[c] == null; }
            for (int k = 0; k < m.Magnitude.Length; k++) if (!empty[m.Magnitude[k]] || !empty[m.Angle[k]]) empty[m.Magnitude[k]] = empty[m.Angle[k]] = false;
            for (int s = 0; s < m.Floor.Length; s++) { var mine = Enumerable.Range(0, channels).Where(c => m.Mux[c] == s).ToArray(); Rest(r, residues[m.Residue[s]], mine.Select(c => rest[c]).ToArray(), mine.Select(c => empty[c]).ToArray(), half); }
            for (int k = m.Magnitude.Length - 1; k >= 0; k--) { float[] a = rest[m.Magnitude[k]], g = rest[m.Angle[k]]; for (int i = 0; i < half; i++) { float x = a[i], y = g[i]; if (x > 0) { if (y > 0) g[i] = x - y; else { g[i] = x; a[i] = x + y; } } else { if (y > 0) g[i] = x + y; else { g[i] = x; a[i] = x - y; } } } }
            for (int c = 0; c < channels; c++) { if (curve[c] == null) { rest[c] = new float[n]; continue; } for (int i = 0; i < half; i++) rest[c][i] *= curve[c][i]; rest[c] = Turn(rest[c]); }
            return rest;
        }

        static readonly int[] ranges = { 256, 128, 86, 64 }; static readonly float[] loud = Enumerable.Range(0, 256).Select(i => (float)Math.Pow(10, (i * 0.5 * 1.09374998 - 139.4476) / 20)).ToArray();
        static float Loud(int i) { return (float)Math.Exp(0.06296137 * (Math.Max(0, Math.Min(255, i)) - 255)); }

        float[] Curve(Reader r, Floor f, int n)
        {
            if (r.Read(1) == 0) return null; int range = ranges[f.By - 1], bits = Log(range - 1); var y = new int[f.X.Length]; y[0] = r.Read(bits); y[1] = r.Read(bits); int at = 2;
            foreach (int p in f.Part) { int value = f.Sub[p] > 0 ? books[f.Master[p]].Next(r) : 0; for (int k = 0; k < f.Dim[p]; k++) { int book = f.Books[p][value & (1 << f.Sub[p]) - 1]; value >>= f.Sub[p]; y[at++] = book >= 0 ? books[book].Next(r) : 0; } }
            if (r.Over) return null; var used = new bool[y.Length]; used[0] = used[1] = true; var e = new int[y.Length]; e[0] = y[0]; e[1] = y[1];
            for (int k = 2; k < y.Length; k++)
            {
                int lo = f.Low[k], hi = f.High[k], dy = e[hi] - e[lo], adx = f.X[hi] - f.X[lo], off = Math.Abs(dy) * (f.X[k] - f.X[lo]) / adx, guess = dy < 0 ? e[lo] - off : e[lo] + off, v = y[k], up = range - guess, down = guess, room = Math.Min(up, down) * 2;
                if (v == 0) { e[k] = guess; continue; } used[lo] = used[hi] = used[k] = true; e[k] = v >= room ? (up > down ? v - down + guess : guess - v + up - 1) : (v & 1) != 0 ? guess - (v + 1) / 2 : guess + v / 2;
            }
            var o = new float[n]; int lx = 0, ly = e[0] * f.By;
            foreach (int k in f.Order.Skip(1)) if (used[k]) { int hx = f.X[k], hy = e[k] * f.By; Line(lx, ly, hx, hy, o); lx = hx; ly = hy; }
            for (int i = lx; i < n; i++) o[i] = Loud(ly); return o;
        }
        static void Line(int x0, int y0, int x1, int y1, float[] o) { int dy = y1 - y0, adx = x1 - x0, step = adx == 0 ? 0 : dy / adx, sy = dy < 0 ? step - 1 : step + 1, ady = Math.Abs(dy) - Math.Abs(step) * adx, y = y0, err = 0; for (int x = x0; x < x1 && x < o.Length; x++) { if (x > x0) { err += ady; if (err >= adx) { err -= adx; y += sy; } else y += step; } o[x] = Loud(y); } }

        void Rest(Reader r, Residue e, float[][] o, bool[] empty, int n)
        {
            if (o.Length == 0 || empty.All(x => x)) return; bool woven = e.Type == 2; int tracks = woven ? 1 : o.Length, all = woven ? n * o.Length : n, from = Math.Min(e.Begin, all), to = Math.Min(e.End, all), parts = (to - from) / e.Size; Book master = books[e.Master]; int per = master.Dim; var kind = new int[tracks][]; for (int c = 0; c < tracks; c++) kind[c] = new int[parts + per];
            for (int pass = 0; pass < 8; pass++)
                for (int p = 0; p < parts; )
                {
                    if (pass == 0) for (int c = 0; c < tracks; c++) if (woven || !empty[c]) { int v = master.Next(r); if (r.Over) return; for (int k = per - 1; k >= 0; k--) { kind[c][p + k] = v % e.Classes; v /= e.Classes; } }
                    for (int k = 0; k < per && p < parts; k++, p++)
                        for (int c = 0; c < tracks; c++)
                        {
                            if (!woven && empty[c]) continue; int id = e.Books[kind[c][p]][pass]; if (id < 0) continue; Book q = books[id]; if (q.Table == null) continue; int at = from + p * e.Size;
                            if (e.Type == 0) { int step = e.Size / q.Dim; for (int i = 0; i < step; i++) { int v = q.Next(r); if (r.Over) return; for (int d = 0; d < q.Dim; d++) o[c][at + i + d * step] += q.Table[v * q.Dim + d]; } }
                            else for (int i = 0; i < e.Size; ) { int v = q.Next(r); if (r.Over) return; for (int d = 0; d < q.Dim && i < e.Size; d++, i++) { int t = at + i; if (woven) o[t % o.Length][t / o.Length] += q.Table[v * q.Dim + d]; else o[c][t] += q.Table[v * q.Dim + d]; } }
                        }
                }
        }

        // Inverse MDCT, by a Fourier transform of a quarter of the size
        static float[] Turn(float[] x)
        {
            int h = x.Length, n = h * 2, q = h / 2; var re = new double[q]; var im = new double[q];
            for (int k = 0; k < q; k++) { double a = x[2 * k], c = x[h - 1 - 2 * k], w = 2 * Math.PI / n * (k + 0.125), cs = Math.Cos(w), sn = Math.Sin(w); re[k] = a * cs + c * sn; im[k] = c * cs - a * sn; }
            Fourier(re, im); var o = new float[n]; var u = new double[h];
            for (int k = 0; k < q; k++) { double w = 2 * Math.PI / n * (k + 0.125), cs = Math.Cos(w), sn = Math.Sin(w), a = re[k] * cs + im[k] * sn, c = im[k] * cs - re[k] * sn; u[2 * k] = a; u[h - 1 - 2 * k] = -c; }
            for (int i = 0; i < q; i++) { o[i] = (float)u[q + i]; o[h - 1 - i] = (float)-u[q + i]; o[h + i] = (float)-u[q - 1 - i]; o[n - 1 - i] = (float)-u[q - 1 - i]; }
            return o;
        }
        static void Fourier(double[] re, double[] im)
        {
            int n = re.Length; for (int i = 1, j = 0; i < n; i++) { int b = n >> 1; for (; (j & b) != 0; b >>= 1) j ^= b; j |= b; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
            for (int l = 2; l <= n; l <<= 1) { double a = -2 * Math.PI / l, wr = Math.Cos(a), wi = Math.Sin(a); for (int i = 0; i < n; i += l) { double cr = 1, ci = 0; for (int k = 0; k < l / 2; k++) { int p = i + k, q = p + l / 2; double xr = re[q] * cr - im[q] * ci, xi = re[q] * ci + im[q] * cr; re[q] = re[p] - xr; im[q] = im[p] - xi; re[p] += xr; im[p] += xi; double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t; } } }
        }
    }
}

namespace BattlecastMaker
{
    /// <summary>Banks of sounds. An event starts some sounds, chosen at random or by the Skylander, like in the game.</summary>
    class Banks
    {
        class Node { public int Kind; public uint Id, Parent, Media, Group, Default; public byte[] Body; public int At, End; public float Volume, Pitch, VolumeLow, VolumeHigh, PitchLow, PitchHigh, Delay; public bool Streamed, Sequence, Continuous, Loop; public List<uint> Children = new List<uint>(); public Dictionary<uint, List<uint>> Cases = new Dictionary<uint, List<uint>>(); public Dictionary<uint, int> Weight = new Dictionary<uint, int>(); }
        public class Part { public Wave Wave; public float Delay, Volume = 1, Speed = 1; public bool Loop; }

        readonly Dictionary<uint, Node> nodes = new Dictionary<uint, Node>(); readonly Dictionary<uint, ArraySegment<byte>> media = new Dictionary<uint, ArraySegment<byte>>(); readonly Dictionary<uint, Wave> waves = new Dictionary<uint, Wave>(); readonly HashSet<string> loaded = new HashSet<string>();
        readonly Dictionary<uint, List<KeyValuePair<float, uint>>> switches = new Dictionary<uint, List<KeyValuePair<float, uint>>>(); readonly Dictionary<uint, int> turns = new Dictionary<uint, int>(); readonly Dictionary<uint, uint> last = new Dictionary<uint, uint>();
        readonly Func<string, byte[]> read; readonly Dictionary<uint, string> where; readonly Random luck = new Random(); public const string Place = "assets/Audio/GeneratedSoundBanks/Android/";

        public static uint Hash(string name) { uint h = 2166136261; foreach (char c in name.ToLowerInvariant()) h = h * 16777619 ^ (byte)c; return h; }

        /// <summary>read: a file of the game, null when it is missing. where: event -> bank.</summary>
        public Banks(Func<string, byte[]> read, Dictionary<uint, string> where) { this.read = read; this.where = where; Load("Init"); }

        static IEnumerable<KeyValuePair<string, ArraySegment<byte>>> Chunks(byte[] b) { for (int p = 0; p + 8 <= b.Length; ) { int l = BitConverter.ToInt32(b, p + 4); if (l < 0 || p + 8 + l > b.Length) yield break; yield return new KeyValuePair<string, ArraySegment<byte>>(Encoding.ASCII.GetString(b, p, 4), new ArraySegment<byte>(b, p + 8, l)); p += 8 + l; } }

        /// <summary>The events of a bank, without reading the rest.</summary>
        public static IEnumerable<uint> Events(byte[] b)
        {
            foreach (var c in Chunks(b)) if (c.Key == "HIRC") { int p = c.Value.Offset, n = BitConverter.ToInt32(b, p); p += 4; for (int i = 0; i < n; i++) { if (b[p] == 4) yield return BitConverter.ToUInt32(b, p + 5); p += 5 + BitConverter.ToInt32(b, p + 1); } }
        }

        /// <summary>The files that the sounds of a bank play.</summary>
        public static IEnumerable<uint> Files(byte[] b) { foreach (var c in Chunks(b)) if (c.Key == "HIRC") { int p = c.Value.Offset, n = BitConverter.ToInt32(b, p); p += 4; for (int i = 0; i < n; i++) { if (b[p] == 2) yield return BitConverter.ToUInt32(b, p + 14); p += 5 + BitConverter.ToInt32(b, p + 1); } } }

        /// <summary>The banks of a Skylander: its sounds and its voice.</summary>
        public void Need(string bank) { if (!string.IsNullOrEmpty(bank)) { string p = where.Values.FirstOrDefault(v => string.Equals(v.Substring(v.LastIndexOf('/') + 1), bank, StringComparison.OrdinalIgnoreCase)); if (p != null) Load(p); } }

        void Load(string name)
        {
            if (!loaded.Add(name)) return; byte[] b = read(Place + name + ".bnk"); if (b == null) return; int index = 0, count = 0, data = 0;
            foreach (var c in Chunks(b))
            {
                int o = c.Value.Offset;
                if (c.Key == "DIDX") { index = o; count = c.Value.Count / 12; }
                else if (c.Key == "DATA") data = o;
                else if (c.Key == "HIRC") { int n = BitConverter.ToInt32(b, o); o += 4; for (int i = 0; i < n; i++) { int l = BitConverter.ToInt32(b, o + 1); Read(b, b[o], o + 5, o + 5 + l); o += 5 + l; } }
                else if (c.Key == "STMG")
                {
                    int p = o + 6, states = BitConverter.ToInt32(b, p); p += 4; for (int i = 0; i < states; i++) { p += 8; int k = BitConverter.ToInt32(b, p); p += 4 + 12 * k; }
                    int groups = BitConverter.ToInt32(b, p); p += 4;
                    for (int i = 0; i < groups; i++) { uint id = BitConverter.ToUInt32(b, p); p += 9; int k = BitConverter.ToInt32(b, p); p += 4; var l = new List<KeyValuePair<float, uint>>(); for (; k > 0; k--, p += 12) l.Add(new KeyValuePair<float, uint>(BitConverter.ToSingle(b, p), BitConverter.ToUInt32(b, p + 4))); switches[id] = l; }
                }
            }
            for (int i = 0; i < count; i++) { int p = index + 12 * i; uint id = BitConverter.ToUInt32(b, p); if (!media.ContainsKey(id)) media[id] = new ArraySegment<byte>(b, data + BitConverter.ToInt32(b, p + 4), BitConverter.ToInt32(b, p + 8)); }
        }

        void Read(byte[] b, int kind, int p, int end)
        {
            var n = new Node { Kind = kind, Id = BitConverter.ToUInt32(b, p), Body = b, At = p + 4, End = end }; if (nodes.ContainsKey(n.Id)) return; p += 4;
            switch (kind)
            {
                case 4: for (int c = BitConverter.ToInt32(b, p), i = 0; i < c; i++) n.Children.Add(BitConverter.ToUInt32(b, p + 4 + 4 * i)); break;
                case 3: if (BitConverter.ToUInt16(b, p) != 0x403) return; n.Children.Add(BitConverter.ToUInt32(b, p + 2)); p += 7; Props(n, b, ref p); break;
                case 2: n.Streamed = b[p + 4] != 0; n.Media = BitConverter.ToUInt32(b, p + 5); p += 14; Base(n, b, ref p); break;
                case 5: case 6: case 7: case 9: Base(n, b, ref p); if (kind == 5) Order(n, b, p, end); if (kind == 6) Choice(n, b, p, end); break;
                default: return;
            }
            nodes[n.Id] = n; Node up; if (kind != 3 && kind != 4 && n.Parent != 0) { if (!below.ContainsKey(n.Parent)) below[n.Parent] = new List<uint>(); below[n.Parent].Add(n.Id); } if (nodes.TryGetValue(n.Parent, out up)) { }
        }
        readonly Dictionary<uint, List<uint>> below = new Dictionary<uint, List<uint>>();

        static void Base(Node n, byte[] b, ref int p) { int effects = b[p + 1]; p += 2; if (effects > 0) p += 1 + 7 * effects; p += 1 + 4; n.Parent = BitConverter.ToUInt32(b, p); p += 5; Props(n, b, ref p); }
        static void Props(Node n, byte[] b, ref int p)
        {
            int c = b[p++], v = p + c; for (int i = 0; i < c; i++) { float f = BitConverter.ToSingle(b, v + 4 * i); switch (b[p + i]) { case 0: n.Volume = f; break; case 2: n.Pitch = f; break; case 14: n.Delay = BitConverter.ToInt32(b, v + 4 * i) / 1000f; if (f > 1 && f < 60000) n.Delay = f / 1000; break; case 58: n.Loop = BitConverter.ToInt32(b, v + 4 * i) != 1; break; } } p = v + 4 * c;
            c = b[p++]; v = p + c; for (int i = 0; i < c; i++) { float low = BitConverter.ToSingle(b, v + 8 * i), high = BitConverter.ToSingle(b, v + 8 * i + 4); if (b[p + i] == 0) { n.VolumeLow = low; n.VolumeHigh = high; } else if (b[p + i] == 2) { n.PitchLow = low; n.PitchHigh = high; } } p = v + 8 * c;
        }
        // The list to play is at the end of the object
        static void Order(Node n, byte[] b, int from, int end)
        {
            for (int c = 0; end - 2 - 8 * c - 4 - 4 * c >= from; c++)
            {
                int list = end - 2 - 8 * c; if (BitConverter.ToUInt16(b, list) != c) continue; int k = -1;
                for (int m = c; m < c + 200; m++) { int q = list - 4 * m - 4; if (q < from + 24) break; if (BitConverter.ToInt32(b, q) == m) { k = q; break; } }
                if (k < 0) continue; n.Continuous = (b[k - 1] & 8) != 0; n.Sequence = b[k - 2] == 1; n.Loop = false;
                for (int i = 0; i < c; i++) { uint id = BitConverter.ToUInt32(b, list + 2 + 8 * i); n.Children.Add(id); n.Weight[id] = Math.Max(1, BitConverter.ToInt32(b, list + 6 + 8 * i)); } if (c > 0) return;
            }
        }
        void Choice(Node n, byte[] b, int from, int end)
        {
            for (int p = from; p + 13 < end; p++)
            {
                uint g = BitConverter.ToUInt32(b, p); if (!switches.ContainsKey(g)) continue; int q = p + 9, c = BitConverter.ToInt32(b, q); if (c < 0 || c > 2000 || q + 8 + 4 * c > end) continue; q += 4 + 4 * c; int groups = BitConverter.ToInt32(b, q); if (groups < 0 || groups > 2000) continue; q += 4;
                n.Group = g; n.Default = BitConverter.ToUInt32(b, p + 4); for (int i = 0; i < groups && q + 8 <= end; i++) { uint id = BitConverter.ToUInt32(b, q); int m = BitConverter.ToInt32(b, q + 4); q += 8; var l = new List<uint>(); for (; m > 0 && q + 4 <= end; m--, q += 4) l.Add(BitConverter.ToUInt32(b, q)); n.Cases[id] = l; } return;
            }
        }

        /// <summary>What this event plays now. who: the number of the Skylander for the sounds.</summary>
        public List<Part> Play(string name, float who)
        {
            var r = new List<Part>(); uint id = Hash(name); string bank; if (where.TryGetValue(id, out bank)) Load(bank); Node e; if (!nodes.TryGetValue(id, out e) || e.Kind != 4) return r;
            foreach (uint a in e.Children) { Node act; if (nodes.TryGetValue(a, out act)) foreach (uint t in act.Children) Walk(t, who, act.Delay, r); } return r;
        }
        /// <summary>Every sound that this event can choose for this Skylander. Mine: chosen because it is this one.</summary>
        public class Leaf { public uint Media, Node; public bool Mine, Loop; }
        public List<Leaf> Choices(string name, float who)
        {
            var r = new List<Leaf>(); uint id = Hash(name); string bank; if (where.TryGetValue(id, out bank)) Load(bank); Node e; if (!nodes.TryGetValue(id, out e) || e.Kind != 4) return r;
            foreach (uint a in e.Children) { Node act; if (nodes.TryGetValue(a, out act)) foreach (uint t in act.Children) Look(t, who, false, r); } return r;
        }
        /// <summary>One of these sounds, alone, as loud as in the game.</summary>
        public List<Part> Only(Leaf l) { var r = new List<Part>(); Walk(l.Node, 0, 0, r); foreach (Part p in r) p.Loop = false; return r; }
        /// <summary>All that this event can play: its voice for a Skylander (who 0 or more), its noises for -1. Sounds that go together come first, as in the game, then one by one.</summary>
        public List<List<Part>> All(string name, float who)
        {
            var o = new List<List<Part>>(); var leaves = Choices(name, Math.Max(0, who)).Where(l => l.Mine == who >= 0 && Heard(l.Media)).GroupBy(l => l.Media).Select(g => g.First()).ToList(); if (who < 0) { var whole = Play(name, 0); if (whole.Count > 1) { foreach (Part p in whole) p.Loop = false; o.Add(whole); } }
            foreach (Leaf l in leaves) { var one = Only(l); if (one.Count > 0) o.Add(one); } return o;
        }
        static float Long(List<Part> l) { return l.Select(p => Math.Max(0, p.Delay) + p.Wave.Data.Length / p.Wave.Channels / (float)p.Wave.Rate / p.Speed).DefaultIfEmpty(0).Max(); }
        /// <summary>One after the other, with a short silence between them.</summary>
        public static List<Part> Row(List<List<Part>> all) { var o = new List<Part>(); float at = 0; foreach (var l in all) { foreach (Part p in l) o.Add(new Part { Wave = p.Wave, Delay = at + Math.Max(0, p.Delay), Volume = p.Volume, Speed = p.Speed }); at += Long(l) + 0.4f; } return o; }

        /// <summary>Is this sound in the banks that are open?</summary>
        public bool Heard(uint id) { return media.ContainsKey(id) || nodes.Values.Any(n => n.Kind == 2 && n.Media == id && n.Streamed); }
        public Wave Sound(uint id) { Node n = nodes.Values.FirstOrDefault(x => x.Kind == 2 && x.Media == id); return n == null ? null : Get(n); }
        void Look(uint id, float who, bool mine, List<Leaf> to)
        {
            Node n; if (!nodes.TryGetValue(id, out n)) return; List<uint> l = n.Children; if (n.Kind == 2) { to.Add(new Leaf { Node = n.Id, Media = n.Media, Mine = mine, Loop = n.Loop }); return; }
            if (n.Kind == 6) { uint now = n.Default; foreach (var s in switches[n.Group]) if (who >= s.Key) now = s.Value; mine = n.Cases.TryGetValue(now, out l); if (!mine && !n.Cases.TryGetValue(n.Default, out l)) return; }
            else if (n.Kind == 7 || n.Kind == 9) { if (!below.TryGetValue(id, out l)) return; } foreach (uint c in l.ToList()) Look(c, who, mine, to);
        }

        float Range(float a, float b) { return a + (b - a) * (float)luck.NextDouble(); }

        float Walk(uint id, float who, float delay, List<Part> to)
        {
            Node n; if (!nodes.TryGetValue(id, out n)) return 0; List<uint> all = n.Children;
            switch (n.Kind)
            {
                case 2:
                    Wave w = Get(n); if (w == null) return 0; float volume = 0, pitch = 0; bool loop = n.Loop; for (Node k = n; k != null; ) { volume += k.Volume + Range(k.VolumeLow, k.VolumeHigh); pitch += k.Pitch + Range(k.PitchLow, k.PitchHigh); Node up; k = nodes.TryGetValue(k.Parent, out up) ? up : null; }
                    var part = new Part { Wave = w, Delay = delay, Volume = (float)Math.Pow(10, volume / 20), Speed = (float)Math.Pow(2, pitch / 1200), Loop = loop }; to.Add(part); return w.Data.Length / w.Channels / (float)w.Rate / part.Speed;
                case 5:
                    if (all.Count == 0) return 0; if (n.Continuous) { float t = 0; foreach (uint c in n.Sequence ? all : all.OrderBy(x => luck.Next()).ToList()) t += Walk(c, who, delay + t, to); return t; }
                    if (n.Sequence) { int turn; turns.TryGetValue(id, out turn); turns[id] = turn + 1; return Walk(all[turn % all.Count], who, delay, to); }
                    uint before; last.TryGetValue(id, out before); var can = all.Count > 1 ? all.Where(c => c != before).ToList() : all; int sum = can.Sum(c => n.Weight[c]), pick = luck.Next(sum); foreach (uint c in can) { pick -= n.Weight[c]; if (pick < 0) { last[id] = c; return Walk(c, who, delay, to); } } return 0;
                case 6:
                    uint now = n.Default; foreach (var s in switches[n.Group]) if (who >= s.Key) now = s.Value; List<uint> l; if (!n.Cases.TryGetValue(now, out l) && !n.Cases.TryGetValue(n.Default, out l)) return 0; return l.Select(c => Walk(c, who, delay, to)).DefaultIfEmpty(0).Max();
                case 7: case 9: List<uint> m; return below.TryGetValue(id, out m) ? m.Select(c => Walk(c, who, delay, to)).DefaultIfEmpty(0).Max() : 0;
            }
            return 0;
        }

        Wave Get(Node n)
        {
            Wave w; if (waves.TryGetValue(n.Media, out w)) return w; ArraySegment<byte> s; byte[] f = null;
            if (n.Streamed) f = read(Place + n.Media + ".wem"); if (f == null && media.TryGetValue(n.Media, out s)) { f = new byte[s.Count]; Buffer.BlockCopy(s.Array, s.Offset, f, 0, s.Count); }
            try { if (f != null) w = Vorbis.Decode(f); } catch (Exception) { } return waves[n.Media] = w;
        }
    }

    /// <summary>Plays several sounds at once. Follows the speed of the scene: slow motion and pause too.</summary>
    class Mixer : IDisposable
    {
        class Voice { public Banks.Part Part; public double At; public object Owner; public float Fade = 1; public bool Ending; }
        const int Rate = 44100, Frames = 1024, Count = 4; readonly List<Voice> voices = new List<Voice>(); public double Speed = 1; public volatile float Volume = 0.7f; volatile bool stop; Thread thread;

        [StructLayout(LayoutKind.Sequential)] struct Format { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)] struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int device, ref Format f, IntPtr call, IntPtr user, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        public void Start() { thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; thread.Start(); }
        public void Add(IEnumerable<Banks.Part> parts, object owner) { lock (voices) foreach (Banks.Part p in parts) voices.Add(new Voice { Part = p, At = -p.Delay * p.Wave.Rate, Owner = owner }); }
        public void Clear() { lock (voices) foreach (Voice v in voices) v.Ending = true; }
        /// <summary>Ends the sounds that go on for ever.</summary>
        public void EndLoops() { lock (voices) foreach (Voice v in voices) if (v.Part.Loop) v.Ending = true; }

        /// <summary>The next images of sound, stereo.</summary>
        public void Mix(short[] to, int frames)
        {
            var sum = new float[frames * 2]; double speed = Speed;
            if (speed > 0) lock (voices)
            {
                foreach (Voice v in voices)
                {
                    Wave w = v.Part.Wave; int n = w.Data.Length / w.Channels; double step = w.Rate * (double)v.Part.Speed / Rate * speed; float g = v.Part.Volume * Volume;
                    for (int i = 0; i < frames; i++, v.At += step)
                    {
                        if (v.Ending) { v.Fade -= 1f / 2000; if (v.Fade <= 0) break; } if (v.At < 0) continue; if (v.At >= n - 1) { if (!v.Part.Loop) break; v.At -= n - 1; }
                        int a = (int)v.At; float f = (float)(v.At - a); for (int c = 0; c < 2; c++) { int q = Math.Min(c, w.Channels - 1); float x = w.Data[a * w.Channels + q], y = w.Data[(a + 1) * w.Channels + q]; sum[i * 2 + c] += (x + (y - x) * f) * g * v.Fade; }
                    }
                }
                voices.RemoveAll(v => v.Fade <= 0 || !v.Part.Loop && v.At >= v.Part.Wave.Data.Length / v.Part.Wave.Channels - 1);
            }
            for (int i = 0; i < sum.Length; i++) { float x = sum[i] / 32768; if (x > 0.8f) x = 0.8f + 0.2f * (float)Math.Tanh((x - 0.8f) * 5); else if (x < -0.8f) x = -0.8f + 0.2f * (float)Math.Tanh((x + 0.8f) * 5); to[i] = (short)(x * 32767); }
        }

        void Run()
        {
            IntPtr h = IntPtr.Zero; var memory = new List<IntPtr>(); var heads = new IntPtr[Count]; int size = Marshal.SizeOf(typeof(Header)), flags = (int)Marshal.OffsetOf(typeof(Header), "Flags");
            try
            {
                var f = new Format { Tag = 1, Channels = 2, Rate = Rate, Bytes = Rate * 4, Align = 4, Bits = 16 }; if (waveOutOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) return;       // no loudspeaker: silent
                for (int i = 0; i < Count; i++) { IntPtr d = Marshal.AllocHGlobal(Frames * 4); heads[i] = Marshal.AllocHGlobal(size); memory.Add(d); memory.Add(heads[i]); Marshal.StructureToPtr(new Header { Data = d, Length = Frames * 4 }, heads[i], false); waveOutPrepareHeader(h, heads[i], size); Marshal.WriteInt32(heads[i], flags, Marshal.ReadInt32(heads[i], flags) | 1); }
                var b = new short[Frames * 2];
                while (!stop) { bool wrote = false; for (int i = 0; i < Count; i++) if ((Marshal.ReadInt32(heads[i], flags) & 1) != 0) { Mix(b, Frames); Marshal.Copy(b, 0, Marshal.ReadIntPtr(heads[i]), b.Length); Marshal.WriteInt32(heads[i], flags, Marshal.ReadInt32(heads[i], flags) & ~1); waveOutWrite(h, heads[i], size); wrote = true; } if (!wrote) Thread.Sleep(4); }
                waveOutReset(h); for (int i = 0; i < Count; i++) waveOutUnprepareHeader(h, heads[i], size);
            }
            catch (DllNotFoundException) { } finally { if (h != IntPtr.Zero) try { waveOutClose(h); } catch (DllNotFoundException) { } foreach (IntPtr m in memory) Marshal.FreeHGlobal(m); }
        }
        public void Dispose() { stop = true; if (thread != null) thread.Join(500); }
    }
}
