// How the program looks: like the menus of the game. The wood, the leather, the parchment, the buttons and the lettering are read from the
// player's own copy of the game at the first start. This program holds none of them: before that, plain ones are drawn here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace BattlecastMaker
{
    static class Skin
    {
        // On the parchment: ink. Light: on the dark slots and the pictures.
        public static readonly Color Text = Color.FromArgb(58, 33, 14), Soft = Color.FromArgb(82, 50, 22), Gold = Color.FromArgb(136, 34, 20), Green = Color.FromArgb(28, 104, 24), Red = Color.FromArgb(176, 24, 16);
        public static readonly Color Light = Color.FromArgb(244, 238, 222), Dim = Color.FromArgb(166, 172, 182), Field = Color.FromArgb(24, 29, 34), Back = Color.FromArgb(236, 221, 172), Night = Color.FromArgb(20, 24, 43), Sun = Color.FromArgb(255, 205, 84), Sky = Color.FromArgb(47, 123, 255), Leaf = Color.FromArgb(74, 214, 130), Rose = Color.FromArgb(255, 139, 116);
        // Which button: green for what makes something, blue for the others
        public static readonly Color Blue = Color.FromArgb(62, 146, 46), Gray = Color.FromArgb(40, 88, 166), Card = Color.FromArgb(41, 88, 166);
    }

    static class Theme
    {
        const string Name = "CastMaker"; public static string File { get { return Path.Combine(Extract.Folder, "theme.zip"); } }
        static readonly Dictionary<string, Bitmap> pieces = new Dictionary<string, Bitmap>(); static CardStudio.TypeFace face; static bool tried; static volatile bool stale;

        // --- From the game ---------------------------------------------------------------------------------------------------------

        static readonly string[][] wanted =
        {
            new[] { "CardCollectionGuiAtlasiPad", "modal_apply_btn", "modal_button_bl", "modal_reset_btn", "deck_cardframe_base_inactive", "filter_radial_active", "filter_radial_inactive", "collection_deck_frame_inactive" },
            new[] { "CardCollectionSharedAtlas", "bookmark_thin", "tab_deselected", "tab_selected", "lvlup_meter_base" },
        };
        static readonly string[] walls = { "background_pages", "book_cover_repeat", "book_cover_corner", "wood_texture" };

        /// <summary>What a menu is made of. What is not found is drawn here instead: the program works all the same.</summary>
        public static void Take(Game game)
        {
            string temp = File + ".tmp"; using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Action<string, byte[]> put = (n, b) => { using (Stream s = z.CreateEntry(n, CompressionLevel.Fastest).Open()) s.Write(b, 0, b.Length); };
                try
                {
                    Pack atlases = game.Bundle("gui/atlases"); foreach (Pack.Thing t in atlases.Everywhere(114))
                    {
                        Map m; try { m = t.Read(); } catch (Exception) { continue; } if (!m.ContainsKey("mSprites")) continue; Pack.Thing owner = t.Home.Follow(m["m_GameObject"]); string sheet = owner == null ? "" : owner.Name; string[] want = wanted.FirstOrDefault(w => w[0] == sheet); Pack.Thing page = atlases.Of(28).FirstOrDefault(p => p.Name == sheet + "_0"); if (want == null || page == null) continue;
                        var all = ((object[])m["mSprites"]).Cast<Map>().ToList(); Func<Map, string, int> n = (s, k) => Convert.ToInt32(s[k]); int far = all.Max(s => Math.Max(n(s, "x") + n(s, "width"), n(s, "y") + n(s, "height"))), side = 64; while (side < far) side *= 2; float usual = m.ContainsKey("mPixelSize") ? Convert.ToSingle(m["mPixelSize"]) / 2 : 1; if (usual < 0.1f || usual > 1) usual = 1;
                        using (Bitmap b = Bits.Read(page).Bitmap(true)) { float k2 = (float)b.Width / side; foreach (Map s in all) if (want.Contains((string)s["name"])) using (Bitmap c = b.Clone(new Rectangle((int)(n(s, "x") * k2), (int)(n(s, "y") * k2), (int)(n(s, "width") * k2), (int)(n(s, "height") * k2)), PixelFormat.Format32bppArgb)) if (usual > 0.99f && k2 < 1.01f) put((string)s["name"] + ".png", Maker.Png(c)); else using (Bitmap d = Grown(c, 0, 0, c.Width, c.Height, (int)Math.Round(n(s, "width") * usual), (int)Math.Round(n(s, "height") * usual), 0, 0, 0, 0, 1)) using (var q = d.Clone(new Rectangle(0, 0, d.Width, d.Height), PixelFormat.Format32bppArgb)) put((string)s["name"] + ".png", Maker.Png(q)); }        // the iPad's are larger: the corners are measured on the usual ones
                    }
                }
                catch (Exception) { }
                Pack.Thing font = null; try
                {
                    Pack scene = Pack.Scene(game.Read("assets/AssetBundles/scenes/cardcollection")); var done = new HashSet<string>();
                    foreach (Pack.Thing t in scene.Everywhere(28).OrderByDescending(t => Convert.ToInt32(t.Read()["m_Width"]) * Convert.ToInt32(t.Read()["m_Height"]))) if (walls.Contains(t.Name) && done.Add(t.Name)) try { using (Bitmap b = Bits.Read(t).Bitmap(t.Name == "background_pages" || t.Name == "book_cover_corner")) put(t.Name + ".png", Maker.Png(b)); } catch (Exception) { }
                    font = scene.Everywhere(128).FirstOrDefault(t => t.Name.StartsWith("CCHero"));
                }
                catch (Exception) { }
                try { if (font == null) font = Pack.Scene(game.Read("assets/AssetBundles/scenes/islandselect")).Everywhere(128).First(t => t.Name.StartsWith("CCHero")); put("letters.txt", Encoding.UTF8.GetBytes(FontOutlines.Write((byte[])font.Read()["m_FontData"]))); } catch (Exception) { }
            }
            if (System.IO.File.Exists(File)) System.IO.File.Delete(File); System.IO.File.Move(temp, File); stale = true;
        }

        static void Ready()
        {
            if (stale) { stale = tried = false; pieces.Clear(); ready.Clear(); face = null; } if (tried) return; tried = true; if (!System.IO.File.Exists(File)) return;
            try { using (ZipArchive z = ZipFile.OpenRead(File)) foreach (ZipArchiveEntry e in z.Entries) using (Stream s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); if (e.Name == "letters.txt") face = new CardStudio.TypeFace(Encoding.UTF8.GetString(m.ToArray()).Split('\n')); else { m.Position = 0; using (var b = new Bitmap(m)) { var o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(o)) g.DrawImage(b, 0, 0, b.Width, b.Height); pieces[Path.GetFileNameWithoutExtension(e.Name)] = o; } } } } catch (Exception) { }
        }
        /// <summary>A piece of the menus of the game, or null.</summary>
        static Bitmap Piece(string name) { lock (pieces) { Ready(); Bitmap b; return pieces.TryGetValue(name, out b) ? b : null; } }

        // --- Drawing ---------------------------------------------------------------------------------------------------------------

        /// <summary>A piece whose corners keep their shape. l, t, r, b: how much of it is a corner; k: their size here.</summary>
        static void Nine(Graphics g, Bitmap p, Rectangle to, float l, float t, float r, float b, float k)
        {
            if (to.Width < 2 || to.Height < 2) return; k = Math.Min(k, Math.Min(to.Width / (l + r), to.Height / (t + b))); string key = pieces.First(q => q.Value == p).Key + " " + to.Width + " " + to.Height + " " + k; Bitmap o;
            if (!ready.TryGetValue(key, out o)) { if (ready.Count > 500) { foreach (Bitmap old in ready.Values) old.Dispose(); ready.Clear(); } ready[key] = o = Grown(p, 0, 0, p.Width, p.Height, to.Width, to.Height, l, t, r, b, k); } Theme.Put(g, o, to.X, to.Y);
        }
        static readonly Dictionary<string, Bitmap> ready = new Dictionary<string, Bitmap>();
        // Drawn dot by dot: the same on every PC, with no line between the parts
        class Mean { public int First; public float[] Part; }
        static Mean[] Means(int from, int size, int to, float a, float b, float k)
        {
            float A = (float)Math.Round(a * k), B = (float)Math.Round(b * k), M = to - A - B; Func<float, float> at = x => x < A ? x * a / A : x > to - B && B > 0 ? size - (to - x) * b / B : M > 0 ? a + (x - A) * (size - a - b) / M : a; var o = new Mean[to];
            for (int i = 0; i < to; i++) { float x = at(i), y = at(i + 1), c = (x + y) / 2, w = Math.Max(1, y - x), low = c - w / 2 - 0.5f, high = c + w / 2 + 0.5f; if (w > 1.001f) { low += 0.5f; high -= 0.5f; } int f = (int)Math.Floor(low), n = (int)Math.Ceiling(high) - f; var part = new float[Math.Max(1, n)]; float all = 0; for (int j = 0; j < n; j++) { float v = w > 1.001f ? Math.Max(0, Math.Min(high, f + j + 1) - Math.Max(low, f + j)) : Math.Max(0, 1 - Math.Abs(f + j + 0.5f - c)); part[j] = v; all += v; } if (all <= 0) { part[0] = 1; all = 1; } for (int j = 0; j < part.Length; j++) part[j] /= all; o[i] = new Mean { First = from + f, Part = part }; }
            return o;
        }
        static Bitmap Grown(Bitmap p, int sx, int sy, int sw, int sh, int W, int H, float l, float t, float r, float b, float k)
        {
            BitmapData d = p.LockBits(new Rectangle(0, 0, p.Width, p.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); int row = d.Stride, tall = p.Height; var s = new byte[row * tall]; Marshal.Copy(d.Scan0, s, 0, s.Length); p.UnlockBits(d); Mean[] X = Means(sx, sw, W, l, r, k), Y = Means(sy, sh, H, t, b, k); int x1 = sx + sw - 1, y1 = sy + sh - 1; var half = new float[W * sh * 4];
            for (int y = 0; y < sh; y++) for (int x = 0; x < W; x++) { Mean m = X[x]; int q = (y * W + x) * 4; for (int j = 0; j < m.Part.Length; j++) { float v = m.Part[j]; if (v == 0) continue; int at = (y + sy) * row + Math.Max(sx, Math.Min(x1, m.First + j)) * 4; half[q] += s[at] * v; half[q + 1] += s[at + 1] * v; half[q + 2] += s[at + 2] * v; half[q + 3] += s[at + 3] * v; } }
            var o = new Bitmap(W, H, PixelFormat.Format32bppPArgb); d = o.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); var e = new byte[d.Stride * H];
            for (int y = 0; y < H; y++) { Mean m = Y[y]; for (int x = 0; x < W; x++) { float c0 = 0.5f, c1 = 0.5f, c2 = 0.5f, c3 = 0.5f; for (int j = 0; j < m.Part.Length; j++) { float v = m.Part[j]; if (v == 0) continue; int at = ((Math.Max(sy, Math.Min(y1, m.First + j)) - sy) * W + x) * 4; c0 += half[at] * v; c1 += half[at + 1] * v; c2 += half[at + 2] * v; c3 += half[at + 3] * v; } int q = y * d.Stride + x * 4; byte al = (byte)Math.Min(255, c3); e[q] = (byte)Math.Min(al, c0); e[q + 1] = (byte)Math.Min(al, c1); e[q + 2] = (byte)Math.Min(al, c2); e[q + 3] = al; } }
            Marshal.Copy(e, 0, d.Scan0, e.Length); o.UnlockBits(d); return o;
        }
        /// <summary>Dot for dot, whatever the size Windows gives to everything.</summary>
        public static void Put(Graphics g, Bitmap b, int x, int y) { g.DrawImage(b, new Rectangle(x, y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
        static GraphicsPath Round(RectangleF r, float c) { var p = new GraphicsPath(); c = Math.Max(1, Math.Min(c, Math.Min(r.Width, r.Height) / 2 - 1)); p.AddArc(r.X, r.Y, c * 2, c * 2, 180, 90); p.AddArc(r.Right - c * 2, r.Y, c * 2, c * 2, 270, 90); p.AddArc(r.Right - c * 2, r.Bottom - c * 2, c * 2, c * 2, 0, 90); p.AddArc(r.X, r.Bottom - c * 2, c * 2, c * 2, 90, 90); p.CloseFigure(); return p; }
        static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

        static void Tile(Graphics g, string name, Rectangle to, float k, Color plain)
        {
            Bitmap b = Piece(name); if (b == null) { using (var s = new LinearGradientBrush(new Rectangle(to.X, to.Y - 1, to.Width, to.Height + 2), Mix(plain, Color.White, 0.06f), Mix(plain, Color.Black, 0.15f), 90f)) g.FillRectangle(s, to); return; }
            using (var t = new TextureBrush(b, WrapMode.TileFlipXY)) { t.ScaleTransform(k, k); t.TranslateTransform(to.X / k, to.Y / k); g.FillRectangle(t, to); }
        }
        static void Shade(Graphics g, int x, int y, int w, int h, int from, int to) { if (w > 0 && h > 0) using (var b = new LinearGradientBrush(new Rectangle(x, y - 1, w, h + 2), Color.FromArgb(from, 0, 0, 0), Color.FromArgb(to, 0, 0, 0), 90f)) g.FillRectangle(b, x, y, w, h); }

        /// <summary>The whole wall behind a window. top: where the page starts; 0: only the page. k: the size of everything.</summary>
        public static Bitmap Wall(Size size, float k, int top)
        {
            var o = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(o))
            {
                int wood = (int)(44 * k); if (top > 0) { Tile(g, "wood_texture", new Rectangle(0, 0, o.Width, wood), 0.5f * k, Color.FromArgb(70, 42, 28)); Shade(g, 0, 0, o.Width, wood, 0, 90); }
                Tile(g, "book_cover_repeat", new Rectangle(0, top > 0 ? wood : 0, o.Width, o.Height), 0.5f * k, Color.FromArgb(62, 18, 20)); if (top > 0) { using (var p = new Pen(Color.FromArgb(200, 12, 6, 4), Math.Max(1, 2 * k))) g.DrawLine(p, 0, wood, o.Width, wood); Shade(g, 0, wood, o.Width, (int)(14 * k), 120, 0); }
                var page = new Rectangle((int)(3 * k), top > 0 ? top - (int)(19 * k) : (int)(2 * k), o.Width - (int)(6 * k), 0); page.Height = o.Height - page.Y - (int)(3 * k); Page(g, page, k);
                Bitmap corner = Piece("book_cover_corner"); if (corner != null && top > 0) { int w = (int)(corner.Width * 0.14f * k), h = (int)(corner.Height * 0.14f * k); g.InterpolationMode = InterpolationMode.HighQualityBicubic; int d = (int)(5 * k); g.DrawImage(corner, new Rectangle(-d, o.Height + d, w, -h)); g.DrawImage(corner, new Rectangle(o.Width + d, o.Height + d, -w, -h)); }
            }
            return o;
        }
        public static Bitmap Wood(Size size) { var o = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb); float k = size.Height / 44f; using (Graphics g = Graphics.FromImage(o)) { Tile(g, "wood_texture", new Rectangle(0, 0, o.Width, o.Height), 0.5f * k, Color.FromArgb(70, 42, 28)); Shade(g, 0, 0, o.Width, (int)(8 * k), 150, 0); } return o; }
        static void Page(Graphics g, Rectangle to, float k)
        {
            Bitmap b = Piece("background_pages"); if (b == null) { using (var s = new LinearGradientBrush(to, Color.FromArgb(243, 231, 186), Color.FromArgb(230, 212, 158), 60f)) using (GraphicsPath p = Round(to, 6 * k)) { g.FillPath(s, p); using (var n = new Pen(Color.FromArgb(120, 160, 110, 40), Math.Max(1, 1.5f * k))) { g.DrawPath(n, p); to.Inflate((int)(-9 * k), (int)(-9 * k)); g.DrawRectangle(n, to); } } return; }
            // The game has half of an open book: the other side is the same one, turned
            float c = 90f * b.Width / 1024, z = 0.31f * k * 1024 / b.Width; int mid = to.Width / 2 + 1; using (Bitmap left = Grown(b, 0, 0, b.Width / 2, b.Height, mid, to.Height, c, c, 0, c, z)) { Theme.Put(g, left, to.X, to.Y); left.RotateFlip(RotateFlipType.RotateNoneFlipX); Theme.Put(g, left, to.Right - mid, to.Y); }
        }

        /// <summary>What is behind something that sits on a page.</summary>
        public static void Behind(Graphics g, Control c)
        {
            int x = 0, y = 0; for (Control p = c; p != null; p = p.Parent) { var b = p as IWall; if (b != null) { Bitmap w = b.Wall; if (w == null) break; if (x + c.Width > w.Width || y + c.Height > w.Height) g.Clear(Skin.Back); Theme.Put(g, w, -x, -y); return; } x += p.Left; y += p.Top; }
            g.Clear(Skin.Back);
        }

        public enum Look { Green, Blue, Red, Off }
        public static void Button(Graphics g, Rectangle r, Look look, bool over, bool down, float k)
        {
            Bitmap b = Piece(look == Look.Green ? "modal_apply_btn" : look == Look.Blue ? "modal_button_bl" : look == Look.Red ? "modal_reset_btn" : "deck_cardframe_base_inactive");
            if (b != null) { float q = Math.Min(1.2f * k, r.Height / (float)b.Height * 1.28f); if (look == Look.Off) Nine(g, b, r, 44, 40, 44, 40, q); else if (look == Look.Red) Nine(g, b, r, 34, 40, 34, 34, q); else Nine(g, b, r, 38, 40, 38, 40, q); }
            else { Color c = look == Look.Green ? Color.FromArgb(62, 146, 46) : look == Look.Blue ? Color.FromArgb(44, 92, 170) : look == Look.Red ? Color.FromArgb(190, 36, 30) : Color.FromArgb(64, 68, 84); r.Inflate(-1, -1); using (GraphicsPath p = Round(r, 5 * k)) using (var s = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Mix(c, Color.White, 0.2f), Mix(c, Color.Black, 0.25f), 90f)) using (var n = new Pen(Color.Black, 2 * k)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(s, p); g.DrawPath(n, p); } }
            if (over && !down || down) { r.Inflate((int)(-4 * k), (int)(-4 * k)); if (r.Width > 4 && r.Height > 4) using (GraphicsPath p = Round(r, 4 * k)) using (var s = new SolidBrush(down ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(38, 255, 255, 255))) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(s, p); } }
        }
        /// <summary>A dark slot of stone: what is written or chosen goes in it.</summary>
        public static void Slot(Graphics g, Rectangle r, float k, bool on)
        {
            Bitmap b = Piece("collection_deck_frame_inactive"); if (b != null) Nine(g, b, r, 24, 24, 24, 24, 0.42f * k);
            else { using (var s = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(18, 22, 26), Color.FromArgb(34, 39, 44), 90f)) using (GraphicsPath p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1.5f, r.Height - 1.5f), 4 * k)) using (var n = new Pen(Color.FromArgb(84, 90, 96), 1.5f * k)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(s, p); g.DrawPath(n, p); } }
            var i = new Rectangle(r.X + (int)(4 * k), r.Y + (int)(4 * k), r.Width - (int)(8 * k), r.Height - (int)(8 * k)); if (i.Width > 0 && i.Height > 0) using (var s = new SolidBrush(Skin.Field)) g.FillRectangle(s, i); if (on) using (var p = new Pen(Skin.Sun, Math.Max(1, k))) g.DrawRectangle(p, r.X + 2 * k, r.Y + 2 * k, r.Width - 4 * k - 1, r.Height - 4 * k - 1);
        }
        /// <summary>The blue square with a triangle. way: 1 down, -1 up.</summary>
        public static void Arrow(Graphics g, Rectangle r, int way, bool on, bool down, float k) { Button(g, r, on ? Look.Blue : Look.Off, false, down, k); float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, s = Math.Min(r.Width, r.Height) * 0.22f; g.SmoothingMode = SmoothingMode.AntiAlias; using (var b = new SolidBrush(on ? Color.White : Skin.Dim)) g.FillPolygon(b, new[] { new PointF(x - s * 1.25f, y - s * 0.7f * way), new PointF(x + s * 1.25f, y - s * 0.7f * way), new PointF(x, y + s * 0.9f * way) }); }
        public static void Tick(Graphics g, Rectangle r, bool on, float k) { Bitmap b = Piece(on ? "filter_radial_active" : "filter_radial_inactive"); g.SmoothingMode = SmoothingMode.AntiAlias; if (b != null) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, r); return; } using (var s = new SolidBrush(on ? Color.FromArgb(62, 146, 46) : Color.FromArgb(150, 150, 155))) g.FillEllipse(s, r); using (var p = new Pen(Color.FromArgb(40, 40, 44), 2 * k)) g.DrawEllipse(p, r); if (on) using (var p = new Pen(Color.White, 2.4f * k)) g.DrawLines(p, new[] { new PointF(r.X + r.Width * 0.28f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.45f, r.Y + r.Height * 0.7f), new PointF(r.X + r.Width * 0.76f, r.Y + r.Height * 0.3f) }); }
        public static void Gauge(Graphics g, Rectangle r, double value) { float k = r.Height / 14f; Slot(g, r, k, false); var i = new Rectangle(r.X + (int)(4 * k), r.Y + (int)(4 * k), (int)((r.Width - 8 * k) * value), r.Height - (int)(8 * k)); if (i.Width > 0 && i.Height > 0) using (var b = new LinearGradientBrush(new Rectangle(i.X, i.Y - 1, i.Width, i.Height + 2), Color.FromArgb(120, 214, 74), Color.FromArgb(46, 128, 34), 90f)) g.FillRectangle(b, i); }
        /// <summary>A tab at the top of the book: the chosen one is a torn blue cloth that hangs on the page.</summary>
        public static void Tab(Graphics g, Rectangle r, bool chosen, bool over, float k)
        {
            Bitmap b = Piece(chosen ? "bookmark_thin" : "tab_deselected"); if (b != null) { if (chosen) Nine(g, b, r, 14, 30, 14, 52, 0.5f * k); else { Nine(g, b, r, 40, 40, 40, 40, 0.42f * k); } }
            else { Color c = chosen ? Color.FromArgb(10, 104, 168) : Color.FromArgb(62, 68, 92); using (GraphicsPath p = Round(new RectangleF(r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3), 5 * k)) using (var s = new LinearGradientBrush(r, Mix(c, Color.White, 0.12f), Mix(c, Color.Black, 0.3f), 90f)) using (var n = new Pen(Color.FromArgb(20, 20, 26), 2 * k)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(s, p); g.DrawPath(n, p); } }
            if (over && !chosen) { r.Inflate((int)(-6 * k), (int)(-6 * k)); using (var s = new SolidBrush(Color.FromArgb(30, 255, 255, 255))) g.FillRectangle(s, r); }
        }

        // --- Letters ---------------------------------------------------------------------------------------------------------------

        static float Wide(string s, float em) { return face != null ? face.Width(s) * em : 0; }
        /// <summary>The lettering of the game. It gets a little smaller when there is no room for it. at: 0 left, 1 middle, 2 right; down: 0 top, 1 middle.</summary>
        public static void Write(Graphics g, string s, RectangleF r, float em, Color color, int at, int down, bool wrap, float edge = 0, Color? low = null)
        {
            if (string.IsNullOrEmpty(s) || r.Width < 4 || r.Height < 4) return; lock (pieces) Ready(); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (face == null)
            {
                using (var f = new Font("Arial", em * 0.92f, FontStyle.Bold, GraphicsUnit.Pixel)) using (var b = new SolidBrush(color)) using (var t = new StringFormat(wrap ? 0 : StringFormatFlags.NoWrap) { Alignment = (StringAlignment)at, LineAlignment = (StringAlignment)down, Trimming = StringTrimming.EllipsisCharacter }) { if (edge > 0) using (var d = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) g.DrawString(s, f, d, new RectangleF(r.X + 1, r.Y + 1, r.Width, r.Height), t); g.DrawString(s, f, b, r, t); } return;
            }
            float line = face.Up + face.Down, first = em; List<string> lines; while (true) { lines = wrap ? Wrap(s, r.Width / em) : new List<string> { s.Replace('\n', ' ') }; bool ok = lines.Count * line * em <= r.Height + em * 0.35f && lines.All(q => face.Width(q) * em <= r.Width + 0.5f); if (ok || em <= first * (wrap ? 0.72f : 0.8f)) break; em *= 0.96f; }
            if (!wrap && face.Width(s) * em > r.Width) { string q = lines[0]; while (q.Length > 1 && (face.Width(q) + face.Width("...")) * em > r.Width) q = q.Substring(0, q.Length - 1); lines[0] = q.TrimEnd() + "..."; }
            using (var p = new GraphicsPath(FillMode.Winding))
            {
                float all = lines.Count * line * em, y = down == 1 ? r.Y + (r.Height - all) / 2 : r.Y; foreach (string q in lines) { float w = face.Width(q) * em; if (q != "") face.Add(p, q, at == 0 ? r.X : at == 2 ? r.Right - w : r.X + (r.Width - w) / 2, y + face.Up * em, em); y += line * em; }
                if (edge > 0) using (var pen = new Pen(Color.FromArgb(235, 10, 12, 20), edge * 2) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                if (low == null) using (var b = new SolidBrush(color)) g.FillPath(b, p); else using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y + (r.Height - em) / 2 - 1, r.Width, em + 2), color, low.Value, 90f) { WrapMode = WrapMode.TileFlipXY }) g.FillPath(b, p);
            }
        }
        static List<string> Wrap(string s, float room) { var o = new List<string>(); foreach (string part in s.Replace("\r", "").Split('\n')) { string now = null; foreach (string word in part.Split(' ')) { string more = now == null ? word : now + " " + word; if (now != null && face.Width(more) > room) { o.Add(now); now = word; } else now = more; } o.Add(now ?? ""); } return o; }
        /// <summary>The height that a text takes when it is this wide.</summary>
        public static float Tall(string s, float em, float wide) { lock (pieces) Ready(); if (face != null) return Wrap(s, wide / em).Count * (face.Up + face.Down) * em; using (var b = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(b)) using (var f = new Font("Arial", em * 0.92f, FontStyle.Bold, GraphicsUnit.Pixel)) return g.MeasureString(s, f, (int)wide).Height + 2; }
        /// <summary>The height of the letters for this font: the windows give their sizes with it.</summary>
        public static float Em(Font f) { return f.SizeInPoints * 96f / 72 * 1.09f * Px; }
        /// <summary>How much bigger Windows shows everything.</summary>
        public static readonly float Px = Dots(); static float Dots() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
        /// <summary>Words on their own, for the 3D scenes. Null: the lettering of the game is not here.</summary>
        public static Bitmap Words(string s, float em, Color c) { lock (pieces) Ready(); if (face == null) return null; float edge = Math.Max(1, em * 0.09f); var b = new Bitmap((int)(Wide(s, em) + 2 * edge) + 4, (int)((face.Up + face.Down) * em + 2 * edge) + 2, PixelFormat.Format32bppArgb); using (Graphics g = Graphics.FromImage(b)) Write(g, s, new RectangleF(edge + 1, edge, b.Width, b.Height - 2 * edge), em, c, 0, 1, false, edge); return b; }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
        public static void Dark(Control c) { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch (Exception) { } }

        /// <summary>A question or a message, in a window like the others.</summary>
        public static bool Ask(IWin32Window owner, string text, bool choice = true)
        {
            float z; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) z = g.DpiX / 96f; Func<float, int> Z = v => (int)(v * z); int extra = Math.Min(220, Math.Max(0, text.Length - 130) / 2); using (var f = new Board { Text = Name, ClientSize = new Size(Z(460), Z(170 + extra)), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = owner == null ? FormStartPosition.CenterScreen : FormStartPosition.CenterParent, Font = new Font("Arial", 9.75f, FontStyle.Bold) })
            {
                f.Controls.Add(new Lettering { Text = text, ForeColor = Skin.Text, Font = new Font("Arial", 11f), Bounds = new Rectangle(Z(28), Z(26), Z(404), Z(80 + extra)), TextAlign = ContentAlignment.MiddleCenter }); var yes = new FlatButton(choice ? "YES" : "OK", Skin.Blue) { Bounds = new Rectangle(choice ? Z(90) : Z(160), Z(114 + extra), Z(140), Z(38)), DialogResult = DialogResult.OK }; f.Controls.Add(yes); f.AcceptButton = yes;
                if (choice) { var no = new FlatButton("NO", Skin.Gray) { Bounds = new Rectangle(Z(240), Z(114 + extra), Z(140), Z(38)), DialogResult = DialogResult.Cancel }; f.Controls.Add(no); f.CancelButton = no; } return f.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }

    // --- The pieces of a window ----------------------------------------------------------------------------------------------------

    interface IWall { Bitmap Wall { get; } }
    /// <summary>Has a slot around it.</summary>
    interface IFramed { }

    /// <summary>Draws a slot around the lists and the pictures that it holds.</summary>
    static class Frames2
    {
        public static bool Has(Control c) { return c is ListBox || c is PictureBox || c is Turntable || c is IFramed; }
        public static void Follow(Control home) { home.ControlAdded += (o, e) => { Control c = e.Control; if (!Has(c)) return; Rectangle old = c.Bounds; EventHandler again = delegate { Rectangle r = Rectangle.Union(old, c.Bounds); r.Inflate(8, 8); home.Invalidate(r); old = c.Bounds; }; c.VisibleChanged += again; c.LocationChanged += again; c.SizeChanged += again; }; }
        public static void Draw(Graphics g, Control home) { foreach (Control c in home.Controls) if (c.Visible && Has(c)) { float k = Math.Max(1, c.Font.SizeInPoints / 9.75f * Theme.Px); int d = (int)(5 * k); Rectangle r = c.Bounds; r.Inflate(d, d); if (g.ClipBounds.IntersectsWith(r)) Theme.Slot(g, r, k, false); } }
    }

    /// <summary>A window on its own page: the questions, the galleries, the first start.</summary>
    class Board : Form, IWall
    {
        Bitmap wall; protected bool Held; protected virtual int Top2 { get { return 0; } } protected virtual float Big { get { return DeviceDpi2 / 96f; } } static float DeviceDpi2 { get { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX; } }
        public Board() { AutoScaleMode = AutoScaleMode.None; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Skin.Back; Frames2.Follow(this); }
        public Bitmap Wall { get { if (ClientSize.Width < 1 || ClientSize.Height < 1) return null; if (wall == null || wall.Size != ClientSize && !Held) { if (wall != null) wall.Dispose(); wall = Theme.Wall(ClientSize, Big, Top2); } return wall; } }
        public void Again() { if (wall != null) wall.Dispose(); wall = null; Invalidate(true); }
        protected override void OnPaintBackground(PaintEventArgs e) { Bitmap w = Wall; if (w != null) { if (w.Size != ClientSize) e.Graphics.Clear(Skin.Back); Theme.Put(e.Graphics, w, 0, 0); } Frames2.Draw(e.Graphics, this); }
        protected override void Dispose(bool all) { if (all && wall != null) { wall.Dispose(); wall = null; } base.Dispose(all); }
    }
    /// <summary>A page inside the main window.</summary>
    class Sheet : Panel
    {
        public Sheet() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Frames2.Follow(this); }
        protected override void OnPaintBackground(PaintEventArgs e) { Theme.Behind(e.Graphics, this); Frames2.Draw(e.Graphics, this); }
    }

    /// <summary>A strip of wood with buttons.</summary>
    class Plank : Panel, IWall
    {
        Bitmap wall; public Plank() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        public Bitmap Wall { get { if (Width < 1 || Height < 1) return null; if (wall == null || wall.Size != Size) { if (wall != null) wall.Dispose(); wall = Theme.Wood(Size); } return wall; } }
        protected override void OnPaintBackground(PaintEventArgs e) { Bitmap w = Wall; if (w != null) Theme.Put(e.Graphics, w, 0, 0); } protected override void Dispose(bool all) { if (all && wall != null) { wall.Dispose(); wall = null; } base.Dispose(all); }
    }

    class Lettering : Label
    {
        bool Dark { get { return BackColor == Skin.Field; } }
        public Lettering() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); UseMnemonic = false; }
        protected override void OnPaintBackground(PaintEventArgs e) { Theme.Behind(e.Graphics, this); }
        protected override void OnPaint(PaintEventArgs e)
        {
            float em = Theme.Em(Font), k = em / 13.5f; var r = new RectangleF(0, 0, Width, Height); if (Dark) { Theme.Slot(e.Graphics, ClientRectangle, k, false); r.Inflate(-10 * k, -9 * k); }
            int at = TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.MiddleRight ? 2 : TextAlign == ContentAlignment.MiddleCenter || TextAlign == ContentAlignment.TopCenter ? 1 : 0, down = TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.MiddleCenter || TextAlign == ContentAlignment.MiddleRight ? 1 : 0; Color c = Dark && ForeColor == Skin.Text ? Skin.Light : ForeColor; if (!Enabled) c = Color.FromArgb(150, c); Theme.Write(e.Graphics, Text, r, em, c, at, down, true);
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    }

    /// <summary>The name of the program, on the wood.</summary>
    class Sign : Lettering { protected override void OnPaint(PaintEventArgs e) { float em = Theme.Em(Font); Theme.Write(e.Graphics, Text, new RectangleF(3, 0, Width - 6, Height), em, Color.FromArgb(255, 236, 150), 0, 1, false, em * 0.09f, Color.FromArgb(240, 160, 40)); } }

    class FlatButton : Button
    {
        protected override void OnClick(EventArgs e) { Clicks.Of(this); base.OnClick(e); }
        bool over, down; public FlatButton(string text, Color color) { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Text = text; BackColor = color; ForeColor = Color.White; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); } protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); } protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); } protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); } protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Theme.Behind(g, this); float em = Theme.Em(Font), k = em / 13.5f; string t = Text; bool bad = t == "DELETE" || t == "REMOVE" || t.StartsWith("DELETE "); Theme.Button(g, ClientRectangle, !Enabled ? Theme.Look.Off : bad ? Theme.Look.Red : BackColor == Skin.Blue ? Theme.Look.Green : Theme.Look.Blue, over, down, k);
            Theme.Write(g, t, new RectangleF(6 * k, (down ? 1 : 0) - 1 * k, Width - 12 * k, Height), em, Enabled ? Color.White : Skin.Dim, 1, 1, false, Enabled ? 1.3f * k : 0); if (Focused && ShowFocusCues) using (var p = new Pen(Skin.Sun, Math.Max(1, k))) g.DrawRectangle(p, 3 * k, 3 * k, Width - 7 * k, Height - 8 * k);
        }
    }

    /// <summary>A tab at the top of the book.</summary>
    class Tab : Control
    {
        bool over, on; public bool On { get { return on; } set { if (on == value) return; on = value; Invalidate(); } }
        public Tab(string text) { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); Text = text; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); } protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaintBackground(PaintEventArgs e) { Theme.Behind(e.Graphics, this); }
        protected override void OnPaint(PaintEventArgs e) { float em = Theme.Em(Font), k = em / 15f; int low = (int)(Height * 0.79f); if (!on) e.Graphics.SetClip(new Rectangle(0, 0, Width, low)); Theme.Tab(e.Graphics, new Rectangle(on ? 0 : (int)(-3 * k), 0, Width + (on ? 0 : (int)(6 * k)), on ? Height : low + (int)(13 * k)), on, over, k); e.Graphics.ResetClip(); Theme.Write(e.Graphics, Text, new RectangleF(8 * k, (on ? 0 : 2) * k, Width - 16 * k, low), em, on ? Color.White : over ? Skin.Light : Color.FromArgb(186, 194, 214), 1, 1, false, 1.4f * k); }
    }

    class Tick : CheckBox
    {
        public Tick() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); Cursor = Cursors.Hand; }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; Theme.Behind(g, this); float em = Theme.Em(Font), k = em / 13.5f; int d = (int)Math.Min(Height, 24 * k); Theme.Tick(g, new Rectangle(0, (Height - d) / 2, d, d), Checked, k); Theme.Write(g, Text, new RectangleF(d + 5 * k, 0, Width - d - 5 * k, Height), em, Skin.Text, 0, 1, false); }
        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
    }

    /// <summary>A box to write in, inside a slot.</summary>
    class Entry : Control
    {
        readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Skin.Field, ForeColor = Skin.Light };
        public Entry() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; Height = 26; Cursor = Cursors.IBeam; Controls.Add(box); box.TextChanged += delegate { OnTextChanged(EventArgs.Empty); }; box.GotFocus += delegate { Invalidate(); }; box.LostFocus += delegate { Invalidate(); }; box.KeyDown += (o, e) => OnKeyDown(e); }
        public override string Text { get { return box.Text; } set { box.Text = value; } } public int MaxLength { get { return box.MaxLength; } set { box.MaxLength = value; } } public bool Multiline { get { return box.Multiline; } set { box.Multiline = value; Lay(); } } public bool WordWrap { get { return box.WordWrap; } set { box.WordWrap = value; } } public bool ReadOnly { get { return box.ReadOnly; } set { box.ReadOnly = value; box.BackColor = Skin.Field; box.ForeColor = value ? Skin.Dim : Skin.Light; } } public void SelectAll() { box.SelectAll(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); box.Focus(); } protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); box.Focus(); } protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Lay(); } protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); box.Font = new Font("Arial", Font.SizeInPoints * 0.98f, FontStyle.Bold); Lay(); }
        void Lay() { float k = Math.Max(1, Font.SizeInPoints / 9.75f * Theme.Px); int x = (int)(8 * k), y = Multiline ? (int)(7 * k) : Math.Max(2, (Height - box.Height) / 2); box.SetBounds(x, y, Math.Max(4, Width - 2 * x), Multiline ? Math.Max(8, Height - 2 * y) : box.Height); }
        protected override void OnPaintBackground(PaintEventArgs e) { } protected override void OnPaint(PaintEventArgs e) { Theme.Behind(e.Graphics, this); Theme.Slot(e.Graphics, ClientRectangle, Math.Max(1, Theme.Em(Font) / 13.5f), box.Focused && !box.ReadOnly); }
    }

    /// <summary>A number, with its two arrows.</summary>
    class Count : Control
    {
        readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Skin.Field, ForeColor = Skin.Light }; readonly Timer again = new Timer(); decimal now, low, high = 100, by = 1; int hold; bool writing; public event EventHandler ValueChanged;
        public Count()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; Height = 26; Controls.Add(box); box.Text = "0"; box.GotFocus += delegate { Invalidate(); }; box.LostFocus += delegate { Commit(); Invalidate(); }; again.Tick += delegate { again.Interval = 60; Go(hold); };
            box.TextChanged += delegate { decimal v; if (!writing && decimal.TryParse(box.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) && v >= low && v <= high) Set(v, false); };
            box.KeyPress += (o, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar) && !(e.KeyChar == '-' && low < 0)) e.Handled = true; }; box.KeyDown += (o, e) => { if (e.KeyCode == Keys.Up) { Go(1); e.Handled = true; } if (e.KeyCode == Keys.Down) { Go(-1); e.Handled = true; } if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; } }; box.MouseWheel += (o, e) => { if (box.Focused) Go(e.Delta > 0 ? 1 : -1); };
        }
        void Commit() { decimal v; Set(decimal.TryParse(box.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out v) ? Math.Max(low, Math.Min(high, v)) : now, true); }
        void Set(decimal v, bool write) { bool other = v != now; now = v; if (write) { writing = true; string t = ((int)v).ToString(CultureInfo.InvariantCulture); if (box.Text != t) box.Text = t; writing = false; } if (other && ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
        public decimal Value { get { return now; } set { if (value < low || value > high) throw new ArgumentOutOfRangeException("Value"); Set(value, true); } } public decimal Minimum { get { return low; } set { low = value; if (high < low) high = low; if (now < low) Set(low, true); } } public decimal Maximum { get { return high; } set { high = value; if (low > high) low = high; if (now > high) Set(high, true); } } public decimal Increment { get { return by; } set { by = value; } }
        void Go(int way) { Commit(); Set(Math.Max(low, Math.Min(high, now + by * way)), true); }
        int Side { get { return (int)Math.Min(Width * 0.42f, Height * 0.92f); } } Rectangle Arrow(int way) { int s = Side, h = Height / 2; return new Rectangle(Width - s, way > 0 ? 0 : h, s, way > 0 ? h : Height - h); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (!Enabled) return; box.Focus(); hold = Arrow(1).Contains(e.Location) ? 1 : Arrow(-1).Contains(e.Location) ? -1 : 0; if (hold != 0 && e.Button == MouseButtons.Left) { Go(hold); again.Interval = 400; again.Start(); Invalidate(); } } protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); again.Stop(); hold = 0; Invalidate(); } protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) { again.Stop(); hold = 0; Invalidate(); } }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); box.Focus(); } protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Lay(); } protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); box.ForeColor = Enabled ? Skin.Light : Skin.Dim; box.BackColor = Skin.Field; Invalidate(); } protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); box.Font = new Font("Arial", Font.SizeInPoints * 0.98f, FontStyle.Bold); Lay(); }
        void Lay() { float k = Math.Max(1, Font.SizeInPoints / 9.75f * Theme.Px); int x = (int)(7 * k); box.SetBounds(x, Math.Max(2, (Height - box.Height) / 2), Math.Max(4, Width - x - Side - (int)(2 * k)), box.Height); }
        protected override void Dispose(bool all) { if (all) again.Dispose(); base.Dispose(all); } protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; float k = Math.Max(1, Theme.Em(Font) / 13.5f); Theme.Behind(g, this); Theme.Slot(g, ClientRectangle, k, box.Focused); Theme.Arrow(g, Arrow(1), -1, Enabled, hold == 1, k); Theme.Arrow(g, Arrow(-1), 1, Enabled, hold == -1, k); }
    }

    /// <summary>A choice in a list that opens.</summary>
    class Drop : ComboBox
    {
        public Drop() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); DrawMode = DrawMode.OwnerDrawFixed; DropDownStyle = ComboBoxStyle.DropDownList; FlatStyle = FlatStyle.Flat; BackColor = Skin.Field; ForeColor = Skin.Light; }
        void High() { int h = Math.Max(12, (int)(Font.SizeInPoints * Theme.Px * 96 / 72 * 1.52f)); if (ItemHeight != h) ItemHeight = h; } protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); High(); } protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); High(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); High(); } protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); } protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); } protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); } protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Graphics g = e.Graphics; float em = Theme.Em(Font), k = Math.Max(1, em / 13.5f); Theme.Behind(g, this); Theme.Slot(g, ClientRectangle, k, Focused && Enabled); int s = (int)(Height * 0.96f); Theme.Arrow(g, new Rectangle(Width - s - 1, 0, s, Height), 1, Enabled, DroppedDown, k); Theme.Write(g, SelectedItem == null ? "" : GetItemText(SelectedItem), new RectangleF(8 * k, 0, Width - s - 11 * k, Height), em, Enabled ? Skin.Light : Skin.Dim, 0, 1, false); }
        protected override void OnDrawItem(DrawItemEventArgs e) { if (e.Index < 0 || e.Index >= Items.Count) return; Rows.Row(e.Graphics, e.Bounds, GetItemText(Items[e.Index]), Theme.Em(Font), (e.State & DrawItemState.Selected) != 0, false); }
    }

    class Rows : ListBox
    {
        public Rows() { DrawMode = DrawMode.OwnerDrawFixed; BorderStyle = BorderStyle.None; IntegralHeight = false; BackColor = Skin.Field; ForeColor = Skin.Light; } void High() { int h = Math.Max(12, (int)(Font.SizeInPoints * Theme.Px * 96 / 72 * 1.5f)); if (ItemHeight != h) ItemHeight = h; } protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); High(); Theme.Dark(this); } protected override void OnParentChanged(EventArgs e) { base.OnParentChanged(e); High(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); High(); }
        protected override void OnDrawItem(DrawItemEventArgs e) { if (e.Index < 0 || e.Index >= Items.Count) return; Row(e.Graphics, e.Bounds, GetItemText(Items[e.Index]), Theme.Em(Font), (e.State & DrawItemState.Selected) != 0, true); }
        public static void Row(Graphics to, Rectangle r, string s, float em, bool chosen, bool lines)
        {
            if (r.Width < 2 || r.Height < 2) return; using (var o = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(o)) { var a = new Rectangle(0, 0, r.Width, r.Height); if (chosen) using (var b = new LinearGradientBrush(new Rectangle(0, -1, r.Width, r.Height + 2), Color.FromArgb(24, 132, 196), Color.FromArgb(8, 74, 122), 90f)) g.FillRectangle(b, a); else { g.Clear(Skin.Field); if (lines) using (var p = new Pen(Color.FromArgb(38, 45, 52))) g.DrawLine(p, 0, r.Height - 1, r.Width, r.Height - 1); } float k = em / 13.5f; bool star = s.StartsWith("* "); if (star) s = s.Substring(2).TrimStart(); Theme.Write(g, s, new RectangleF(6 * k, 0, r.Width - 10 * k, r.Height), em, star ? Skin.Sun : Color.White, 0, 1, false); } Theme.Put(to, o, r.X, r.Y); }
        }
    }
}
