// From Battlecast Card Studio: draws any card of the game in high definition, with the game's own frames, meshes, colours and fonts.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace CardStudio
{
    class Card
    {
        public string Key = "", Kind = "spell", Element = "magic", Rarity = "Common", Emblem = "magic", Art = "", Name = "", Text = "", Label = "";
        public bool Own, Silver, Reward; public int Cost, Power, Health;
        public Picture Custom;                      // the user's own picture
        public Card Copy() { return (Card)MemberwiseClone(); }
        public override string ToString() { return Name == "" ? Key : Name; }
    }

    class Picture
    {
        public int W, H; public byte[] Data;        // blue, green, red, alpha
        public static Picture From(Bitmap b, bool premultiply)
        {
            var p = new Picture { W = b.Width, H = b.Height, Data = new byte[b.Width * b.Height * 4] };
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < p.H; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p.Data, y * p.W * 4, p.W * 4);
            b.UnlockBits(d);
            if (premultiply) for (int i = 0; i < p.Data.Length; i += 4) { int a = p.Data[i + 3]; for (int k = 0; k < 3; k++) p.Data[i + k] = (byte)((p.Data[i + k] * a + 127) / 255); }
            return p;
        }
        static readonly float[][] Curve = Enumerable.Range(0, 257).Select(n =>
        {
            float t = n / 256f, t2 = t * t, t3 = t2 * t;
            return new[] { (-t + 2 * t2 - t3) / 2, (2 - 5 * t2 + 3 * t3) / 2, (t + 4 * t2 - 3 * t3) / 2, (t3 - t2) / 2 };
        }).ToArray();
        /// <summary>Smooth reading, x and y in pixels.</summary>
        public void Read(float x, float y, float[] to)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float[] cx = Curve[(int)((x - ix) * 256)], cy = Curve[(int)((y - iy) * 256)];
            float b = 0, g = 0, r = 0, a = 0;
            for (int j = 0; j < 4; j++)
            {
                int row = Math.Min(Math.Max(iy + j - 1, 0), H - 1) * W;
                for (int i = 0; i < 4; i++)
                {
                    float w = cx[i] * cy[j]; int at = (row + Math.Min(Math.Max(ix + i - 1, 0), W - 1)) * 4;
                    b += w * Data[at]; g += w * Data[at + 1]; r += w * Data[at + 2]; a += w * Data[at + 3];
                }
            }
            to[0] = Clamp(b); to[1] = Clamp(g); to[2] = Clamp(r); to[3] = Clamp(a);
        }
        public static float Clamp(float v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
    }

    class Shape { public float[] X, Z, U, V; public int[] T; public float[][] Tint; }
    class Sprite { public int X, Y, W, H, L, R, T, B; }

    /// <summary>One of the game's fonts, as outlines: the same result on every PC.</summary>
    class TypeFace
    {
        class Glyph { public float Wide; public string[] Path; }
        public readonly float Up, Down; readonly Dictionary<char, Glyph> glyphs = new Dictionary<char, Glyph>();
        public TypeFace(string[] lines)
        {
            string[] h = lines[0].Split(' '); Up = Data.F(h[0]); Down = Data.F(h[1]);
            foreach (string s in lines.Skip(1)) { string[] p = s.Split('\t'); if (p.Length == 3) glyphs[(char)int.Parse(p[0])] = new Glyph { Wide = Data.F(p[1]), Path = p[2].Split(' ') }; }
        }
        Glyph Of(char c) { Glyph g; return glyphs.TryGetValue(c, out g) ? g : glyphs['?']; }
        public float Width(string s) { float w = 0; foreach (char c in s) w += Of(c).Wide; return w; }
        /// <summary>Adds a line of text, x and y at the start of its baseline.</summary>
        public void Add(GraphicsPath to, string text, float x, float y, float em)
        {
            foreach (char c in text)
            {
                Glyph g = Of(c); string[] p = g.Path; var now = new PointF();
                Func<int, PointF> at = i => new PointF(x + Data.F(p[i]) * em, y - Data.F(p[i + 1]) * em);
                for (int i = 0; i < p.Length; i++)
                {
                    if (p[i] == "M") { to.StartFigure(); now = at(i + 1); i += 2; }
                    else if (p[i] == "L") { PointF b = at(i + 1); to.AddLine(now, b); now = b; i += 2; }
                    else if (p[i] == "Q")
                    {
                        PointF m = at(i + 1), b = at(i + 3);
                        to.AddBezier(now, new PointF(now.X + (m.X - now.X) * 2 / 3, now.Y + (m.Y - now.Y) * 2 / 3), new PointF(b.X + (m.X - b.X) * 2 / 3, b.Y + (m.Y - b.Y) * 2 / 3), b); now = b; i += 4;
                    }
                    else if (p[i] == "C") { PointF b = at(i + 5); to.AddBezier(now, at(i + 1), at(i + 3), b); now = b; i += 6; }
                    else if (p[i] == "Z") to.CloseFigure();
                }
                x += g.Wide * em;
            }
        }
    }

    static class Data
    {
        public static readonly List<Card> Cards = new List<Card>();
        public static readonly List<KeyValuePair<string, string>> Emblems = new List<KeyValuePair<string, string>>();
        public static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        public static TypeFace Title, Body;
        static readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>();
        static readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
        static ZipArchive zip;
        public static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        static byte[] Bytes(string name)
        {
            lock (zip)
            {
                ZipArchiveEntry e = zip.GetEntry(name);
                if (e == null) return null;
                using (Stream s = e.Open()) { var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
            }
        }
        static string[] Lines(string name) { return Encoding.UTF8.GetString(Bytes(name)).Replace("\r", "").Split('\n'); }

        public static void Open(Stream from)
        {
            zip = new ZipArchive(from, ZipArchiveMode.Read);
            Title = new TypeFace(Lines("name.txt")); Body = new TypeFace(Lines("desc.txt"));
            foreach (string l in Lines("sprites.txt")) { string[] p = l.Split('\t'); if (p.Length < 9) continue; int[] n = p.Skip(1).Select(int.Parse).ToArray(); Sprites[p[0]] = new Sprite { X = n[0], Y = n[1], W = n[2], H = n[3], L = n[4], R = n[5], T = n[6], B = n[7] }; }
            foreach (string l in Lines("emblems.txt")) { string[] p = l.Split('\t'); if (p.Length == 2) Emblems.Add(new KeyValuePair<string, string>(p[0], p[1])); }
            foreach (string l in Lines("cards.txt"))
            {
                string[] p = l.Split('\t'); if (p.Length < 14) continue;
                Cards.Add(new Card { Key = p[0], Kind = p[1], Element = p[2], Own = p[3] == "1", Cost = int.Parse(p[4]), Power = int.Parse(p[5]), Health = int.Parse(p[6]), Rarity = p[7], Emblem = p[8], Art = p[9], Name = p[10], Text = p[11].Replace("\\n", "\n"), Label = p[12], Reward = p[13] == "1" });
            }
        }

        public static Shape Mesh(string name)
        {
            lock (shapes)
            {
                Shape s; if (shapes.TryGetValue(name, out s)) return s;
                byte[] raw = Bytes("mesh/" + name + ".txt"); if (raw == null) return shapes[name] = null;
                string[] l = Encoding.ASCII.GetString(raw).Split('\n'); string[] h = l[0].Split(' '); int n = int.Parse(h[0]), t = int.Parse(h[1]);
                s = new Shape { X = new float[n], Z = new float[n], U = new float[n], V = new float[n], T = new int[t * 3] };
                for (int i = 0; i < n; i++) { string[] p = l[1 + i].Split(' '); s.X[i] = F(p[0]); s.Z[i] = F(p[1]); s.U[i] = F(p[2]); s.V[i] = F(p[3]); }
                for (int i = 0; i < t; i++) { string[] p = l[1 + n + i].Split(' '); for (int k = 0; k < 3; k++) s.T[i * 3 + k] = int.Parse(p[k]); }
                if (l.Length > 4 + n + t) s.Tint = Enumerable.Range(0, 4).Select(i => l[1 + n + t + i].Split(' ').Select(F).ToArray()).ToArray();
                return shapes[name] = s;
            }
        }

        public static Picture Image(string name, bool premultiply)
        {
            lock (pictures)
            {
                Picture p; if (pictures.TryGetValue(name, out p)) return p;
                byte[] raw = Bytes(name); if (raw == null) return null;
                using (var b = new Bitmap(new MemoryStream(raw))) p = Picture.From(b, premultiply);
                if (name.StartsWith("art/")) foreach (string old in pictures.Keys.Where(k => k.StartsWith("art/")).Take(pictures.Count(k => k.Key.StartsWith("art/")) - 24).ToList()) pictures.Remove(old);
                return pictures[name] = p;
            }
        }
    }

    /// <summary>Draws one card.</summary>
    class Painter
    {
        public const int FullW = 1210, FullH = 1660;
        const float Unit = 1500, Left = 40, Top = 60, CenterX = 645, CenterY = 885;     // pixels for one unit of the game, and the part that is kept
        readonly float scale; readonly int w, h; readonly byte[] pixels; readonly int[] mark; int layer;

        Painter(float size) { scale = size * 2; w = (int)Math.Round(FullW * size) * 2; h = (int)Math.Round(FullH * size) * 2; pixels = new byte[w * h * 4]; mark = new int[w * h]; }

        delegate void Shader(float[] c, float u, float v);

        void Draw(Shape s, Picture p, float px, float pz, float sx, float sz, Shader change)
        {
            if (s == null || p == null) return;
            int id = ++layer, n = s.X.Length; var X = new float[n]; var Y = new float[n];
            for (int i = 0; i < n; i++) { X[i] = ((s.X[i] * sx + px) * Unit + CenterX - Left) * scale; Y[i] = (CenterY - (s.Z[i] * sz + pz) * Unit - Top) * scale; }
            for (int t = 0; t < s.T.Length; t += 3)
            {
                int a = s.T[t], b = s.T[t + 1], c = s.T[t + 2];
                float bx = X[b] - X[a], by = Y[b] - Y[a], cx = X[c] - X[a], cy = Y[c] - Y[a], d = bx * cy - cx * by;
                if (Math.Abs(d) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(X[a], Math.Min(X[b], X[c])))), x1 = Math.Min(w, (int)Math.Ceiling(Math.Max(X[a], Math.Max(X[b], X[c]))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(Y[a], Math.Min(Y[b], Y[c])))), y1 = Math.Min(h, (int)Math.Ceiling(Math.Max(Y[a], Math.Max(Y[b], Y[c]))));
                float ax = X[a], ay = Y[a];
                Action<int> row = y =>
                {
                    var q = new float[4]; float dy = y + 0.5f - ay;
                    for (int x = x0; x < x1; x++)
                    {
                        float dx = x + 0.5f - ax, v = (dx * cy - cx * dy) / d, e = (bx * dy - dx * by) / d;
                        if (v < -0.0001f || e < -0.0001f || v + e > 1.0001f) continue;
                        int at = y * w + x; if (mark[at] == id) continue; mark[at] = id;
                        float U = s.U[a] + v * (s.U[b] - s.U[a]) + e * (s.U[c] - s.U[a]), V = s.V[a] + v * (s.V[b] - s.V[a]) + e * (s.V[c] - s.V[a]);
                        p.Read(U * p.W - 0.5f, (1 - V) * p.H - 0.5f, q);
                        if (change != null) change(q, U, V);
                        if (q[3] <= 0) continue;
                        float keep = 1 - q[3] / 255; at *= 4;
                        for (int k = 0; k < 4; k++) pixels[at + k] = (byte)Math.Min(255, q[k] + pixels[at + k] * keep + 0.5f);
                    }
                };
                if (y1 - y0 > 64) Parallel.For(y0, y1, row); else for (int y = y0; y < y1; y++) row(y);
            }
        }

        static readonly Shape Square = new Shape { X = new[] { -.5f, .5f, .5f, -.5f }, Z = new[] { -.5f, -.5f, .5f, .5f }, U = new[] { 0f, 1, 1, 0 }, V = new[] { 0f, 0, 1, 1 }, T = new[] { 0, 1, 2, 0, 2, 3 } };

        void Icon(string name, float x, float z, float sx, float sz)
        {
            Picture p; Sprite s;
            if (name == "dark" || name == "light") p = Data.Image("tex/icon_" + name + ".png", true);
            else if (Data.Sprites.TryGetValue(name, out s))
            {
                // The places are written for a picture of 256, or of 512 when the APK was made with the iPad version
                Picture all = Data.Image("tex/atlas.png", true); int side = 256; foreach (Sprite o in Data.Sprites.Values) while (side < Math.Max(o.X + o.W, o.Y + o.H)) side *= 2; int k = Math.Max(1, all.W / side); if (all.W < side) return;
                p = new Picture { W = (s.W + s.L + s.R) * k, H = (s.H + s.T + s.B) * k }; p.Data = new byte[p.W * p.H * 4];
                for (int y = 0; y < s.H * k; y++) Buffer.BlockCopy(all.Data, ((s.Y * k + y) * all.W + s.X * k) * 4, p.Data, ((s.T * k + y) * p.W + s.L * k) * 4, s.W * k * 4);
            }
            else return;
            Draw(Square, p, x, z, sx, sz, null);
        }

        /// <summary>Lines of text in a picture of the size used by the game, shared between the given lines.</summary>
        Picture Text(TypeFace f, IList<string> lines, float width, float height, float size, float pitch, Color color, float edge, bool centered)
        {
            float k = Math.Min(1f, scale / 2 * 1.02f); int W = Math.Max(1, (int)(width * k)), H = Math.Max(1, (int)(height * k));
            using (var b = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                using (var path = new GraphicsPath())
                {
                    g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float em = size * k; path.FillMode = FillMode.Winding;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (lines[i] == "") continue;
                        float middle = H / 2f + (i - (lines.Count - 1) / 2f) * pitch * k, baseline = middle + (f.Up - f.Down) * em / 2;
                        float x = centered ? (W - f.Width(lines[i]) * em) / 2 : edge * k;
                        f.Add(path, lines[i], x, baseline, em);
                    }
                    if (edge > 0) using (var pen = new Pen(Color.Black, edge * 2 * k) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                    using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
                }
                return Picture.From(b, true);
            }
        }

        void Line(string text, string mesh, float px, float pz, float width, float height, float size, Color color, float edge)
        {
            if (string.IsNullOrEmpty(text)) return;
            float room = width * 0.985f / Data.Title.Width(text);
            Draw(Data.Mesh(mesh), Text(Data.Title, new[] { text }, width, height, Math.Min(size, room), 0, color, edge, true), px, pz, 1, 1, null);
        }

        void Paragraph(string text, float px, float pz, float sz, int most)
        {
            const float W = 1770, H = 585, Edge = 6;
            if (string.IsNullOrWhiteSpace(text)) return;
            float size = 133; List<string> lines;
            while (true)
            {
                lines = new List<string>();
                foreach (string part in text.Replace("\r", "").Split('\n'))
                {
                    string now = "";
                    foreach (string word in part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string next = now == "" ? word : now + " " + word;
                        if (now != "" && Data.Body.Width(next) * size > W - 2 * Edge) { lines.Add(now); now = word; } else now = next;
                    }
                    lines.Add(now);
                }
                if (lines.Count * size <= H && lines.Count <= most || size < 30) break;
                size -= 1;
            }
            Draw(Data.Mesh("desc"), Text(Data.Body, lines, W, H, size, size, Color.White, Edge, false), px, pz, 1, sz, null);
        }

        static readonly Dictionary<string, float[]> Extra = new Dictionary<string, float[]> { { "dark", new[] { 74 / 255f, 54 / 255f, 158 / 255f } }, { "light", new[] { 236 / 255f, 178 / 255f, 56 / 255f } } };

        static float[][] Colors(Card c, Shape frame)
        {
            float[] e; if (!Extra.TryGetValue(c.Element, out e)) return frame.Tint;
            float[][] t = frame.Tint.Select(x => (float[])x.Clone()).ToArray(); float low = e.Min() * 0.75f;
            if (t[0].Max() > 0.05f) { t[0] = e.Select(v => (v + 1) / 2).ToArray(); t[1] = e.Select(v => (v - low) * 0.95f).ToArray(); t[2] = e; }
            else if (c.Silver) { t[1] = e; t[2] = e.Select(v => v * 0.09f).ToArray(); }
            else t[2] = e;
            return t;
        }

        static Picture Art(Card c)
        {
            if (c.Custom != null) return c.Custom;
            return c.Art == "" ? null : Data.Image("art/" + c.Art, true);
        }

        /// <param name="size">1 for the full size.</param>
        public static Bitmap Make(Card c, float size)
        {
            var p = new Painter(size); bool person = c.Kind == "character", relic = c.Kind == "relic", ability = c.Kind == "ability";
            string element = Extra.ContainsKey(c.Element) ? "magic" : c.Element == "none" ? "nonelemental" : c.Element;
            Picture art = Art(c); Shader solid = null;
            if (person) p.Draw(Data.Mesh("charback"), Data.Image("tex/back_" + c.Element + ".jpg", true), 0, 0, 1, 1, null);
            else if (relic) p.Draw(Data.Mesh("relicportrait"), art, 0, 0, 1, 1, solid);
            else if (c.Kind == "gear") p.Draw(Data.Mesh("gearportrait"), art, 0, -0.001f, 1.05f, 1.05f, solid);
            else p.Draw(Data.Mesh("portrait"), art, 0, 0, 1.05f, 1.05f, solid);

            if (ability) p.Draw(Data.Mesh("abframe"), Data.Image("tex/ability.png", true), 0, 0, 1, 1, null);
            else
            {
                string type = person ? "soul" : c.Own && !c.Silver ? "soul" : "portal";
                Shape frame = Data.Mesh("frame_" + type + "_" + c.Kind + "_" + (c.Silver ? "silver_" : "") + element) ?? Data.Mesh("frame_" + type + "_" + c.Kind + "_" + element) ?? Data.Mesh("frame_portal_" + c.Kind + "_" + element);
                float[][] t = Colors(c, frame);
                p.Draw(frame, Data.Image("tex/mask_" + c.Kind + (c.Silver ? "_silver" : "") + ".png", false), 0, 0, 1, 1, (q, u, v) =>
                {
                    float r = q[2], g = q[1], b = q[0], a = q[3];
                    q[2] = Picture.Clamp(r * t[0][0] + g * t[1][0] + b * t[2][0] + a * t[3][0]);
                    q[1] = Picture.Clamp(r * t[0][1] + g * t[1][1] + b * t[2][1] + a * t[3][1]);
                    q[0] = Picture.Clamp(r * t[0][2] + g * t[1][2] + b * t[2][2] + a * t[3][2]);
                    q[3] = 255;
                });
            }
            Color white = Color.White, black = Color.Black;
            if (person)
            {
                Picture cut = Data.Image("tex/portraitmask.png", false);
                p.Draw(Data.Mesh("charportrait"), art, 0, -0.029f, 1, 1, (q, u, v) => { var m = new float[4]; cut.Read(u * cut.W - 0.5f, (1 - v) * cut.H - 0.5f, m); for (int k = 0; k < 4; k++) q[k] *= m[2] / 255; });
                p.Paragraph(c.Text, 0.02f, -0.035f, 0.9f, 5);
                p.Line(c.Label, "type", 0, -0.123f, 1390, 290, 152, black, 0);
                p.Line(c.Name, "charname", 0, 0, 2000, 300, 186, black, 0);
                p.Icon("CardIcon_Heart", 0.319f, 0.458f, 0.14f, 0.14f); p.Icon("CardIcon_Damage", -0.317f, 0.461f, 0.145f, 0.145f);
                p.Icon("Rarity_Icon_" + c.Rarity, 0.004f, -0.487f, 0.056f, 0.060f); p.Icon(c.Emblem, 0, 0.448f, 0.16f, 0.16f);
                p.Line(c.Power.ToString(), "power", 0, 0, 750, 700, 420, white, 18);
                p.Line(c.Health.ToString(), "health", 0, 0, 750, 700, 420, white, 18);
            }
            else
            {
                p.Paragraph(c.Text, 0, ability ? -0.055f : 0, 1, 4);
                p.Line(c.Label, "type", 0, 0, 1390, 290, 152, black, 0);
                p.Line(c.Name, ability ? "abname" : c.Kind == "spell" ? "name" : "gearname", 0, ability ? -0.164f : 0, 2000, 300, 186, ability ? white : black, 0);
                p.Icon(c.Emblem, -0.001f, ability ? 0.464f : 0.46f, ability ? 0.155f : 0.16f, ability ? 0.155f : 0.16f);
                if (!ability) { p.Icon("CardIcon_Gem", -0.314f, 0.458f, 0.15f, 0.15f); p.Icon("Rarity_Icon_" + c.Rarity, 0.001f, -0.498f, 0.057f, 0.062f); }
                if (relic) p.Icon("CardIcon_Heart", 0.319f, 0.465f, 0.15f, 0.15f);
                p.Line(c.Cost.ToString(), "cost", -0.002f, 0.025f, 540, 360, 305, white, 13);
                if (relic) p.Line(c.Health.ToString(), "health", 0, 0.025f, 750, 700, 420, white, 18);
            }
            return p.Result();
        }

        Bitmap Result()
        {
            int W = w / 2, H = h / 2; var line = new byte[W * H * 4];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int a = (y * 2 * w + x * 2) * 4, b = a + w * 4, to = (y * W + x) * 4, alpha = pixels[a + 3] + pixels[a + 7] + pixels[b + 3] + pixels[b + 7];
                    if (alpha == 0) continue;
                    for (int k = 0; k < 3; k++) line[to + k] = (byte)Math.Min(255, ((pixels[a + k] + pixels[a + 4 + k] + pixels[b + k] + pixels[b + 4 + k]) * 255 + alpha / 2) / alpha);
                    line[to + 3] = (byte)((alpha + 2) / 4);
                }
            });
            var r = new Bitmap(W, H, PixelFormat.Format32bppArgb); BitmapData d = r.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < H; y++) Marshal.Copy(line, y * W * 4, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), W * 4);
            r.UnlockBits(d); return r;
        }
    }
}
