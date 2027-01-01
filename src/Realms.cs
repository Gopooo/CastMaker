// The REALMS page: the map of the story, new islands with their links, and inside them the missions, drawn like the game does.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>Pieces of the game's windows, drawn where the game has them.</summary>
    static class Ui
    {
        public static void Fine(Graphics g, bool best) { g.InterpolationMode = best ? InterpolationMode.HighQualityBicubic : InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.SmoothingMode = SmoothingMode.AntiAlias; }
        public static ImageAttributes Tint(float r, float gr, float b, float a) { var o = new ImageAttributes(); o.SetColorMatrix(new ColorMatrix(new[] { new[] { r, 0, 0, 0, 0 }, new[] { 0, gr, 0, 0, 0 }, new[] { 0, 0, b, 0, 0 }, new[] { 0, 0, 0, a, 0 }, new[] { 0f, 0, 0, 0, 1 } })); o.SetWrapMode(WrapMode.TileFlipXY); return o; }
        static readonly ImageAttributes plain = Tint(1, 1, 1, 1);

        static readonly Dictionary<string, Bitmap> ready = new Dictionary<string, Bitmap>(), turned = new Dictionary<string, Bitmap>();
        /// <summary>x and y: its middle, in pixels. k: pixels for one unit of the game. sliced: the corners keep their size. turn: 0, 90 or -1 for its reflection.</summary>
        public static void Sprite(Graphics g, string name, float x, float y, float w, float h, float k, bool sliced = false, int turn = 0, float[] tint = null)
        {
            Bitmap b = Story.Image("ui/" + name + ".png"), o; if (b == null || w < 1 || h < 1) return; float[] e = Story.Border(name);
            if (turn != 0) { if (!turned.TryGetValue(name, out o)) { if (turn == 90) { o = new Bitmap(b); o.RotateFlip(RotateFlipType.Rotate270FlipNone); } else { o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppArgb); for (int i = 0; i < b.Width; i++) for (int j = 0; j < b.Height; j++) o.SetPixel(b.Width - 1 - i, j, b.GetPixel(i, j)); } turned[name] = o; } b = o; if (turn == 90) { float v = w; w = h; h = v; } }
            int W = Math.Max(1, (int)Math.Round(w)), H = Math.Max(1, (int)Math.Round(h)); string key = name + "|" + W + "|" + H + "|" + turn + "|" + (tint == null ? "" : string.Join(",", tint.Select(t => t.ToString()).ToArray()));
            if (!ready.TryGetValue(key, out o))
            {
                if (ready.Count > 400) { foreach (Bitmap old in ready.Values) old.Dispose(); ready.Clear(); }
                o = new Bitmap(W, H, PixelFormat.Format32bppPArgb);
                using (Graphics q = Graphics.FromImage(o)) using (ImageAttributes t = tint == null ? null : Tint(tint[0], tint[1], tint[2], tint[3]))
                {
                    Fine(q, true); q.CompositingMode = CompositingMode.SourceCopy; if (!sliced || e.Take(4).All(v => v == 0)) Piece(q, b, 0, 0, W, H, 0, 0, b.Width, b.Height, t);
                    else
                    {
                        float s = e[4] / e[5]; float[] sx = { 0, e[0] * s, b.Width - e[1] * s, b.Width }, sy = { 0, e[2] * s, b.Height - e[3] * s, b.Height }; Func<float, float> r = v => (float)Math.Round(v); float[] dx = { 0, r(Math.Min(e[0] * k, W / 2f)), W - r(Math.Min(e[1] * k, W / 2f)), W }, dy = { 0, r(Math.Min(e[2] * k, H / 2f)), H - r(Math.Min(e[3] * k, H / 2f)), H };
                        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) Piece(q, b, dx[i], dy[j], dx[i + 1] - dx[i], dy[j + 1] - dy[j], sx[i], sy[j], sx[i + 1] - sx[i], sy[j + 1] - sy[j], t);
                    }
                }
                ready[key] = o;
            }
            g.DrawImage(o, (float)Math.Round(x - w / 2), (float)Math.Round(y - h / 2), W, H);
        }
        public static void Piece(Graphics g, Image b, float x, float y, float w, float h, float sx, float sy, float sw, float sh, ImageAttributes tint) 
        {
            if (w < 0.2f || h < 0.2f || sw <= 0 || sh <= 0) return; var to = new[] { new PointF(x, y), new PointF(x + w, y), new PointF(x, y + h) }; var from = new RectangleF(sx, sy, sw, sh); bool part = sx > 0 || sy > 0 || sw < b.Width || sh < b.Height;
            if (tint == null && part) g.DrawImage(b, to, from, GraphicsUnit.Pixel); else g.DrawImage(b, to, from, GraphicsUnit.Pixel, tint ?? plain);
        }

        static readonly Dictionary<string, Bitmap> words = new Dictionary<string, Bitmap>(); static readonly Dictionary<string, KeyValuePair<Image, Bitmap>> shrunk = new Dictionary<string, KeyValuePair<Image, Bitmap>>();
        /// <summary>The same as Write, but each text is only drawn once.</summary>
        public static void Text(Graphics g, string s, bool title, float x, float y, float w, float h, float size, int align, Color top, Color low, float edge, bool wrap = true)
        {
            if (string.IsNullOrEmpty(s) || size < 2 || w < 1 || h < 1) return; float pad = (float)Math.Ceiling(edge * 2 + size * 0.4f + 2); int W = (int)Math.Ceiling(w + 2 * pad), H = (int)Math.Ceiling(h + 2 * pad); if (W > 3000 || H > 3000) { Write(g, s, title, x, y, w, h, size, align, top, low, edge, wrap); return; }
            string key = string.Join("|", new object[] { title, w.ToString("0.0"), h.ToString("0.0"), size.ToString("0.00"), align, top.ToArgb(), low.ToArgb(), edge.ToString("0.0"), wrap, s }); Bitmap b; if (!words.TryGetValue(key, out b)) { if (words.Count > 300) { foreach (Bitmap old in words.Values) old.Dispose(); words.Clear(); } words[key] = b = new Bitmap(W, H, PixelFormat.Format32bppPArgb); using (Graphics q = Graphics.FromImage(b)) { Fine(q, true); Write(q, s, title, W / 2f, H / 2f, w, h, size, align, top, low, edge, wrap); } }
            g.DrawImage(b, new Rectangle((int)Math.Round(x - W / 2f), (int)Math.Round(y - H / 2f), W, H), 0, 0, W, H, GraphicsUnit.Pixel);
        }
        /// <summary>A part of a picture, made smaller once and kept.</summary>
        public static void Kept(Graphics g, Image i, RectangleF to, RectangleF from) { int W = (int)Math.Round(to.Width), H = (int)Math.Round(to.Height); if (W < 1 || H < 1) return; string key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(i) + "|" + W + "|" + H + "|" + from; KeyValuePair<Image, Bitmap> o; if (!shrunk.TryGetValue(key, out o) || o.Key != i) { if (shrunk.Count > 60) { foreach (var old in shrunk.Values) old.Value.Dispose(); shrunk.Clear(); } var b = new Bitmap(W, H, PixelFormat.Format32bppPArgb); using (Graphics q = Graphics.FromImage(b)) { Fine(q, true); Piece(q, i, 0, 0, W, H, from.X, from.Y, from.Width, from.Height, null); } shrunk[key] = o = new KeyValuePair<Image, Bitmap>(i, b); } g.DrawImage(o.Value, new Rectangle((int)Math.Round(to.X), (int)Math.Round(to.Y), W, H), 0, 0, W, H, GraphicsUnit.Pixel); }

        /// <summary>Text in the box, made smaller until it fits, like the labels of the game. align: 0 middle, 1 left, 3 right.</summary>
        static void Write(Graphics g, string s, bool title, float x, float y, float w, float h, float size, int align, Color top, Color low, float edge, bool wrap = true)
        {
            if (string.IsNullOrEmpty(s) || size < 2) return; CardStudio.TypeFace face = title ? Story.Title : CardStudio.Data.Title; List<string> lines; float line = face.Up + face.Down;
            while (true) { lines = Wrap(face, s, wrap ? w / size : 1e6f); if (size < 3 || lines.Count * line * size <= h * 1.02f && lines.All(q => face.Width(q) * size <= w * 1.01f)) break; size *= 0.95f; }
            using (var p = new GraphicsPath())
            {
                float all = lines.Count * line * size, at = y - all / 2; foreach (string q in lines) { float wide = face.Width(q) * size; face.Add(p, q, align == 1 ? x - w / 2 : align == 3 ? x + w / 2 - wide : x - wide / 2, at + face.Up * size, size); at += line * size; }
                if (edge > 0) using (var pen = new Pen(Color.Black, edge * 2) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
                using (var b = new LinearGradientBrush(new RectangleF(x - w, y - Math.Max(4, line * size) / 2, w * 2, Math.Max(4, line * size)), top, low, 90f) { WrapMode = WrapMode.TileFlipXY }) g.FillPath(b, p);
            }
        }
        static List<string> Wrap(CardStudio.TypeFace f, string s, float room)
        {
            var o = new List<string>(); foreach (string part in s.Replace("\r", "").Split('\n')) { string now = ""; foreach (string word in part.Split(' ')) { string more = now == "" ? word : now + " " + word; if (now != "" && f.Width(more) > room) { o.Add(now); now = word; } else now = more; } o.Add(now); } return o;
        }
        public static readonly Color Low = Color.FromArgb(181, 181, 181);
    }

    /// <summary>The map of the story.</summary>
    class StoryMap : Control, IFramed
    {
        public readonly List<Isle> All; public Isle Now, Linking; public bool Placing; public event Action<Isle> Chosen, Opened; public event Action Changed; public event Action<string> Said;
        float cx = 6900, cy = -200, k = 0, ox, oy; Isle held, over; int end; bool pan, moved; Point last, press; PointF mouse; readonly Dictionary<Bitmap, Bitmap> small = new Dictionary<Bitmap, Bitmap>(); float smallAt; static Bitmap[] bolts;

        public StoryMap(List<Isle> all) { All = all; clock.Tick += delegate { Beat(); }; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); }
        float Least { get { return Math.Min(Width / Realm.Sky.Width, Height / Realm.Sky.Height); } }
        public void All2() { k = Least * 1.12f; cx = 7000; cy = -300; aim = 0; Invalidate(); }
        PointF S(PointF p) { return new PointF(p.X * k - ox, -p.Y * k - oy); }        // ox, oy: the corner of what is drawn, in pixels of the whole map
        PointF W(Point p) { return new PointF((p.X - Width / 2f) / k + cx, cy - (p.Y - Height / 2f) / k); }
        void Bound() { k = Math.Max(Least, Math.Min(0.6f, k)); float hw = Width / 2f / k, hh = Height / 2f / k; RectangleF s = Realm.Sky; cx = hw * 2 > s.Width ? s.X + s.Width / 2 : Math.Max(s.Left + hw, Math.Min(s.Right - hw, cx)); cy = hh * 2 > s.Height ? s.Y + s.Height / 2 : Math.Max(s.Top + hh, Math.Min(s.Bottom - hh, cy)); ox = (float)Math.Round(cx * k - Width / 2f); oy = (float)Math.Round(-cy * k - Height / 2f); }
        public void Show(Isle i) { cx = i.X; cy = i.Y; aim = 0; if (k < 0.07f) k = 0.07f; Invalidate(); }

        Isle At(PointF p) { for (int i = All.Count - 1; i >= 0; i--) { SizeF s = Realm.Shown(All[i]); if (Math.Abs(p.X - All[i].X) < s.Width * 0.45f && Math.Abs(p.Y - All[i].Y) < s.Height * 0.45f) return All[i]; PointF b = All[i].Button; if (p.X > b.X - 150 && p.X < b.X + 1010 && Math.Abs(p.Y - b.Y) < 130) return All[i]; } return null; }
        static bool Under(Isle i, Isle top) { while (i != null) { if (i == top) return true; i = i.Before; } return false; }
        string Why(Isle child, Isle before) { return before.Element == "DOJO" && !before.Mine ? "A new island cannot start from the Dojo." : Under(before, child) ? "That would be a circle." : null; }

        public void Link(Isle child, Isle before) { child.Before = before; child.From = child.To = null; Fit(child); if (Changed != null) Changed(); Invalidate(); }
        void Fit(Isle i) { Realm.Follow(i); foreach (Isle c in All.Where(x => x.Mine && x.Before == i)) Fit(c); }
        void Move(Isle i, float x, float y)
        {
            RectangleF s = Realm.Sky; x = Math.Max(s.Left + 900, Math.Min(s.Right - 900, x)); y = Math.Max(s.Top + 900, Math.Min(s.Bottom - 900, y)); float dx = x - i.X, dy = y - i.Y; i.X = x; i.Y = y;
            if (i.To != null) i.To = new PointF(i.To.Value.X + dx, i.To.Value.Y + dy); foreach (Isle c in All.Where(c => c.Mine && c.Before == i && c.From != null)) c.From = new PointF(c.From.Value.X + dx, c.From.Value.Y + dy);
        }
        public Isle Put(PointF p)
        {
            Isle before = Now != null && Why(new Isle(), Now) == null ? Now : All.Where(i => i.Mine || i.Element != "DOJO").OrderBy(i => Bolt.Dist(p, new PointF(i.X, i.Y))).First();
            var n = new Isle { Mine = true, Name = "NEW REALM", Before = before }; Realm.Follow(n); All.Add(n); Move(n, p.X, p.Y); return n;
        }

        int Handle(Point p) { if (Now == null || !Now.Mine) return 0; Bolt b = Realm.BoltOf(Now); PointF m = p; return Bolt.Dist(m, S(b.P)) < 13 ? 1 : Bolt.Dist(m, S(b.Q)) < 13 ? 2 : 0; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus(); base.OnMouseDown(e); last = press = e.Location; moved = false; PointF p = W(e.Location); if (e.Button == MouseButtons.Right) { if (Placing || Linking != null) { Placing = false; Linking = null; Say(""); Invalidate(); return; } pan = true; return; } if (e.Button != MouseButtons.Left) { pan = true; return; }
            if (Placing) { Placing = false; Now = Put(p); Say(""); if (Chosen != null) Chosen(Now); if (Changed != null) Changed(); Invalidate(); return; }
            Isle at = At(p); if (Linking != null) { if (at == null || at == Linking) return; string why = Why(Linking, at); if (why != null) { Say(why); return; } Isle c = Linking; Linking = null; Link(c, at); Say(""); return; }
            end = Handle(e.Location); if (end > 0) return; if (at != Now) { Now = at; if (Chosen != null) Chosen(at); Invalidate(); } if (at != null && at.Mine) held = at; else pan = true;
        }
        void Say(string s) { if (Said != null) Said(s); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); mouse = W(e.Location); float dx = (e.X - last.X) / k, dy = -(e.Y - last.Y) / k; if (Math.Abs(e.X - press.X) + Math.Abs(e.Y - press.Y) > 4) moved = true;
            if (Placing || Linking != null) { over = Linking != null ? At(mouse) : null; Invalidate(); }
            else if (end > 0 && moved) { over = end == 1 ? At(mouse) : null; if (over == Now || over == Now.Before) over = null; if (end == 1) Now.From = mouse; else Now.To = mouse; Invalidate(); }
            else if (held != null && moved) { Move(held, held.X + dx, held.Y + dy); Invalidate(); Update(); }
            else if (pan && e.Button != MouseButtons.None) { cx -= dx; cy -= dy; aim = 0; Bound(); Invalidate(); Update(); }
            else if (e.Button == MouseButtons.None) Cursor = Handle(e.Location) > 0 ? Cursors.SizeAll : At(mouse) != null ? Cursors.Hand : Cursors.Default;
            last = e.Location;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (end == 1 && over != null) { string why = Why(Now, over); if (why == null) { Link(Now, over); Say(""); } else { Now.From = null; Say(why); } } over = null; if ((end > 0 || held != null) && moved && Changed != null) Changed(); end = 0; held = null; pan = false; Invalidate();
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); Isle at = At(W(e.Location)); if (at != null && Handle(e.Location) == 0 && Opened != null) { held = null; Opened(at); } }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Near(e.Delta > 0 ? 1.25f : 1 / 1.25f, e.Location); }
        public void Closer(bool yes) { Near(yes ? 1.35f : 1 / 1.35f, new Point(Width / 2, Height / 2)); }

        // Closer or further, without a jump: aim is where it goes, and what is under the mouse stays under it
        readonly Timer clock = new Timer { Interval = 10 }; float aim; Point pin; DateTime calm;
        void Near(float by, Point at) { aim = Math.Max(Least, Math.Min(0.6f, (aim > 0 ? aim : k) * by)); pin = at; clock.Start(); }
        void Beat()
        {
            if (aim > 0) { PointF a = W(pin); k = Math.Abs(aim / k - 1) < 0.01f ? aim : k * (float)Math.Pow(aim / k, 0.32); if (k == aim) aim = 0; PointF b = W(pin); cx += a.X - b.X; cy += a.Y - b.Y; Bound(); calm = DateTime.UtcNow.AddMilliseconds(60); Invalidate(); Update(); return; }
            if (!Visible || DateTime.UtcNow < calm) return; var w = System.Diagnostics.Stopwatch.StartNew(); do { Point? t = Missing(); if (t == null) { clock.Stop(); break; } Make(t.Value); } while (w.ElapsedMilliseconds < 8); Invalidate();
        }
        protected override void Dispose(bool all) { if (all) { clock.Dispose(); Empty(); if (far != null) far.Dispose(); far = null; } base.Dispose(all); }

        // --- The map is painted once, in squares that are kept: moving it only puts them elsewhere. What moves on its own is drawn over them.
        const int Side = 384; readonly Dictionary<Point, Bitmap> squares = new Dictionary<Point, Bitmap>(); float squaresAt; Bitmap far; float farAt; bool drawFar;
        class Seen { public string Look; public RectangleF Room; } readonly Dictionary<Isle, Seen> seen = new Dictionary<Isle, Seen>(); readonly HashSet<Isle> alive = new HashSet<Isle>();
        void Empty() { foreach (Bitmap b in squares.Values) b.Dispose(); squares.Clear(); }
        static string LookOf(Isle i, bool live) { if (live) return ""; Bolt b = i.Mine ? Realm.BoltOf(i) : null; SizeF s = Realm.Shown(i); return i.X + "|" + i.Y + "|" + s.Width + "|" + s.Height + "|" + i.Name + "|" + i.Icon3 + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(i.Icon) + "|" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(i.Face) + "|" + i.ButtonX + "|" + i.ButtonY + (b == null ? "" : "|" + b.P + b.Q + b.Wide0 + "|" + b.Wide1); }
        /// <summary>All that belongs to an island, its lightning too, in units of the map (y up).</summary>
        RectangleF RoomOf(Isle i)
        {
            SizeF s = Realm.Shown(i); float z = Math.Max(1, 0.06f / Math.Max(0.001f, farAt > 0 ? Math.Min(k, farAt) : Least)); RectangleF r = new RectangleF(i.X - s.Width / 2, i.Y - s.Height / 2, s.Width, s.Height); Action<PointF> tag = t => r = RectangleF.Union(r, new RectangleF(t.X - 130 * z, t.Y - 130 * z, 1160 * z, 260 * z)); if (!i.Mine && i.Element == "DOJO") { tag(new PointF(i.X + 352, i.Y + 611)); tag(new PointF(i.X - 369, i.Y - 73)); } else tag(i.Button);
            if (i.Mine) { Bolt b = Realm.BoltOf(i); float w = Math.Max(Math.Max(b.Wide0, b.Wide1), 260); r = RectangleF.Union(r, RectangleF.FromLTRB(Math.Min(b.P.X, b.Q.X) - w, Math.Min(b.P.Y, b.Q.Y) - w, Math.Max(b.P.X, b.Q.X) + w, Math.Max(b.P.Y, b.Q.Y) + w)); } r.Inflate(60, 60); return r;
        }
        // What changed since the last time is painted again, and nothing else
        void Watch()
        {
            alive.Clear(); if (moved && Now != null && Now.Mine && (held != null || end > 0) || Linking != null) { Isle top = Linking ?? Now; if (held != null) foreach (Isle i in All.Where(i => i == held || i.Mine && i.Before == held)) alive.Add(i); else alive.Add(top); }
            var dirty = new List<RectangleF>(); foreach (Isle i in seen.Keys.Where(i => !All.Contains(i)).ToList()) { dirty.Add(seen[i].Room); seen.Remove(i); }
            foreach (Isle i in All) { string look = LookOf(i, alive.Contains(i)); Seen o; bool had = seen.TryGetValue(i, out o); if (had && o.Look == look) continue; if (had && o.Look != "") dirty.Add(o.Room); RectangleF room = RoomOf(i); if (look != "") dirty.Add(room); seen[i] = new Seen { Look = look, Room = room }; }
            if (far == null || dirty.Count == 0) return;
            foreach (RectangleF r in dirty)
            {
                foreach (Point t in squares.Keys.Where(t => Box(r, squaresAt).IntersectsWith(new RectangleF(t.X * Side, t.Y * Side, Side, Side))).ToList()) { squares[t].Dispose(); squares.Remove(t); }
                RectangleF f = Box(r, farAt), all = Box(Realm.Sky, farAt); f.Offset(-all.X, -all.Y); f = RectangleF.FromLTRB((int)f.Left - 1, (int)f.Top - 1, (int)f.Right + 2, (int)f.Bottom + 2); drawFar = true; using (Graphics g = Graphics.FromImage(far)) { g.SetClip(f); Part(g, farAt, all.X, all.Y, f); } drawFar = false;
            }
            foreach (Point t in Shown()) if (!squares.ContainsKey(t) && squaresAt == k) Make(t);
        }
        static RectangleF Box(RectangleF r, float k) { return new RectangleF(r.X * k, -(r.Y + r.Height) * k, r.Width * k, r.Height * k); }
        IEnumerable<Point> Shown() { for (int y = (int)Math.Floor(oy / Side); y * Side < oy + Height; y++) for (int x = (int)Math.Floor(ox / Side); x * Side < ox + Width; x++) yield return new Point(x, y); }
        /// <summary>The next square to paint: those that are seen first, then those around.</summary>
        Point? Missing()
        {
            if (far == null || Width < 2) return null; if (squaresAt != k) { Empty(); squaresAt = k; } foreach (Point t in Shown()) if (!squares.ContainsKey(t)) return t; RectangleF all = Box(Realm.Sky, k); int x0 = (int)Math.Floor(ox / Side) - 1, y0 = (int)Math.Floor(oy / Side) - 1, x1 = (int)Math.Floor((ox + Width) / Side) + 1, y1 = (int)Math.Floor((oy + Height) / Side) + 1;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) if ((x == x0 || x == x1 || y == y0 || y == y1) && !squares.ContainsKey(new Point(x, y)) && all.IntersectsWith(new RectangleF(x * Side, y * Side, Side, Side))) return new Point(x, y); return null;
        }
        void Make(Point t)
        {
            if (squaresAt != k) { Empty(); squaresAt = k; } if (squares.Count > 160) foreach (Point old in squares.Keys.OrderByDescending(q => Math.Abs(q.X * Side - ox - Width / 2) + Math.Abs(q.Y * Side - oy - Height / 2)).Take(60).ToList()) { squares[old].Dispose(); squares.Remove(old); }
            var b = new Bitmap(Side, Side, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) Part(g, k, t.X * Side, t.Y * Side, new RectangleF(0, 0, Side, Side)); squares[t] = b;
        }
        // The sky, the lightnings, the islands and their names, seen from a corner of the map. clip: what is needed of it
        void Part(Graphics g, float zoom, float x, float y, RectangleF clip)
        {
            float k0 = k, x0 = ox, y0 = oy; k = zoom; ox = x; oy = y; g.Clear(Color.FromArgb(18, 60, 100)); Ui.Fine(g, false); Sky(g, clip); Func<PointF, PointF, float, bool> near = (p, q, w) => new RectangleF(Math.Min(p.X, q.X) - w, Math.Min(p.Y, q.Y) - w, Math.Abs(p.X - q.X) + 2 * w, Math.Abs(p.Y - q.Y) + 2 * w).IntersectsWith(clip);
            foreach (Bolt b in Realm.Bolts.Concat(All.Where(i => i.Mine && !alive.Contains(i)).Select(Realm.BoltOf))) if (near(S(b.P), S(b.Q), Math.Max(Math.Max(b.Wide0, b.Wide1), 200) * k + 4)) Draw(g, b, false);
            foreach (Isle i in All) if (!alive.Contains(i)) { SizeF s = Realm.Shown(i); PointF c = S(new PointF(i.X, i.Y)); if (near(c, c, Math.Max(s.Width, s.Height) * k / 2 + 2)) Face(g, i, c, s); }
            foreach (Isle i in All) if (!alive.Contains(i)) Names(g, i, clip); k = k0; ox = x0; oy = y0;
        }
        static readonly Dictionary<int, TextureBrush> skies = new Dictionary<int, TextureBrush>();
        void Sky(Graphics g, RectangleF clip)
        {
            Bitmap sky = Story.Image("map/IslandMap_BG.png"); if (sky == null) return; PointF a = S(new PointF(Realm.Sky.Left, Realm.Sky.Bottom)); float tw = Realm.Sky.Width / 2.5f * k, th = Realm.Sky.Height / 1.1f * k; int part = 1; while (part < 16 && sky.Width / (part * 2) >= tw && sky.Height / (part * 2) >= th) part *= 2;
            TextureBrush t; if (!skies.TryGetValue(part, out t)) { using (var b = new Bitmap(sky.Width / part, sky.Height / part, PixelFormat.Format32bppPArgb)) { using (Graphics q = Graphics.FromImage(b)) { Ui.Fine(q, true); q.CompositingMode = CompositingMode.SourceCopy; Ui.Piece(q, sky, 0, 0, b.Width, b.Height, 0, 0, sky.Width, sky.Height, null); } skies[part] = t = new TextureBrush(b); } }
            t.ResetTransform(); t.TranslateTransform(a.X, a.Y); t.ScaleTransform(tw * part / sky.Width, th * part / sky.Height); g.InterpolationMode = InterpolationMode.Bilinear; g.FillRectangle(t, clip); Ui.Fine(g, false);
        }
        void Face(Graphics g, Isle i, PointF c, SizeF s) { Bitmap f = i.Face; if (f == null) return; float w = s.Width * k, h = s.Height * k; if (drawFar) { Ui.Piece(g, f, c.X - w / 2, c.Y - h / 2, w, h, 0, 0, f.Width, f.Height, null); return; } Bitmap b = Sized(f, w, h); g.DrawImage(b, new Rectangle((int)Math.Round(c.X - b.Width / 2f), (int)Math.Round(c.Y - b.Height / 2f), b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel); }
        void Names(Graphics g, Isle i, RectangleF clip) { Action<PointF, string> one = (at, name) => { PointF p = S(at); float u = k * Math.Max(1, 0.06f / k); if (new RectangleF(p.X - 130 * u, p.Y - 130 * u, 1160 * u, 260 * u).IntersectsWith(clip)) Tag(g, i, at, name); }; if (!i.Mine && i.Element == "DOJO") { one(new PointF(i.X + 352, i.Y + 611), Story.Say("advanced_tutorial")); one(new PointF(i.X - 369, i.Y - 73), Story.Say("basic_tutorial")); } else one(i.Button, i.Name); }

        Bitmap Sized(Bitmap b, float w, float h)
        {
            Bitmap s; if (smallAt != k) { foreach (Bitmap x in small.Values) x.Dispose(); small.Clear(); smallAt = k; } if (small.TryGetValue(b, out s) && s.Width == Math.Max(1, (int)w) && s.Height == Math.Max(1, (int)h)) return s; if (s != null) s.Dispose();
            s = new Bitmap(Math.Max(1, (int)w), Math.Max(1, (int)h), PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(s)) { Ui.Fine(g, true); Ui.Piece(g, b, 0, 0, s.Width, s.Height, 0, 0, b.Width, b.Height, null); } return small[b] = s;
        }

        // The lightning is a strip of light that gets thinner. 0: from its start, 1: the other way
        static Bitmap Strip(bool back, float thin)
        {
            Bitmap t = Story.Image("map/wafer_ribbon_beams.png"); const int w = 512, h = 128; var o = new Bitmap(w, h, PixelFormat.Format32bppArgb); if (t == null) return o; var src = new int[t.Width * t.Height]; Bitmap t32 = t.Clone(new Rectangle(0, 0, t.Width, t.Height), PixelFormat.Format32bppArgb);
            var d = t32.LockBits(new Rectangle(0, 0, t.Width, t.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); for (int y = 0; y < t.Height; y++) System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, src, y * t.Width, t.Width); t32.UnlockBits(d); t32.Dispose(); var px = new int[w * h];
            Func<float, float, float> light = (u, v) => { if (u < 0 || u >= 1) return 0; int x = (int)(u * t.Width), y = (int)((v - (float)Math.Floor(v)) * t.Height) % t.Height; return (src[y * t.Width + x] >> 8 & 255) / 255f; };
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
            {
                float along = (x + 0.5f) / w, wide = back ? thin + (1 - thin) * along : 1 - (1 - thin) * along, off = (y + 0.5f) / h - 0.5f, a = 0; for (int q = 0; q < 4; q++) { float o2 = off + (q - 1.5f) / h / 4; a += light(o2 / wide + 0.5f, along * 2) * 0.9f + light(o2 / 0.13f + 0.5f, along * 7) * 0.9f; }
                a = Math.Min(1, a / 4 * 2.4f * Math.Min(1, Math.Min(along, 1 - along) * 14)); px[y * w + x] = (int)(a * 255) << 24 | (int)(150 + 105 * a) << 16 | (int)(215 + 40 * a) << 8 | 255;
            }
            var e = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * w, e.Scan0 + y * e.Stride, w); o.UnlockBits(e); return o;
        }

        void Draw(Graphics g, Bolt b, bool dim)
        {
            if (bolts == null) bolts = new[] { Strip(false, 0.5f), Strip(true, 0.5f) }; PointF p = S(b.P), q = S(b.Q); float len = Bolt.Dist(p, q); if (len < 3) return; float wide = Math.Max(b.Wide0, b.Wide1) * k * 1.0f, nx = -(q.Y - p.Y) / len * wide / 2, ny = (q.X - p.X) / len * wide / 2;
            using (var t = Ui.Tint(1, 1, 1, dim ? 0.5f : 1)) { Bitmap s = bolts[b.Wide1 > b.Wide0 ? 1 : 0]; g.DrawImage(s, new[] { new PointF(p.X - nx, p.Y - ny), new PointF(q.X - nx, q.Y - ny), new PointF(p.X + nx, p.Y + ny) }, new RectangleF(0, 0, s.Width, s.Height), GraphicsUnit.Pixel, t); }
            foreach (PointF c in new[] { p, q }) { float r = Math.Max(3, 130 * k); using (var path = new GraphicsPath()) { path.AddEllipse(c.X - r, c.Y - r, 2 * r, 2 * r); using (var f = new PathGradientBrush(path) { CenterColor = Color.FromArgb(dim ? 110 : 230, 235, 248, 255), SurroundColors = new[] { Color.FromArgb(0, 140, 210, 255) } }) g.FillPath(f, path); } }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; if (Width < 20 || Height < 20) return; if (k == 0) All2(); Bound();
            if (far == null) { farAt = 2048 / Realm.Sky.Width; far = new Bitmap(2048, (int)Math.Ceiling(Realm.Sky.Height * farAt), PixelFormat.Format32bppPArgb); Watch(); RectangleF all = Box(Realm.Sky, farAt); drawFar = true; using (Graphics q = Graphics.FromImage(far)) Part(q, farAt, all.X, all.Y, new RectangleF(0, 0, far.Width, far.Height)); drawFar = false; } else Watch();
            var here = Shown().ToList(); if (aim == 0 && squaresAt == k) { var w = System.Diagnostics.Stopwatch.StartNew(); foreach (Point t in here) if (!squares.ContainsKey(t)) { Make(t); if (w.ElapsedMilliseconds > 5) break; } }
            // A square that is not ready yet is shown from the small picture of the whole map
            g.PixelOffsetMode = PixelOffsetMode.Half; RectangleF whole = Box(Realm.Sky, k); float z = farAt / k; var not = squaresAt == k ? here.Where(t => !squares.ContainsKey(t)).ToList() : null;
            if (not == null || not.Count > 0)
            {
                g.InterpolationMode = InterpolationMode.Bilinear; if (!clock.Enabled) clock.Start(); foreach (Rectangle r in not == null || not.Count > 6 ? new List<Rectangle> { ClientRectangle } : not.Select(t => new Rectangle((int)(t.X * Side - ox), (int)(t.Y * Side - oy), Side, Side))) g.DrawImage(far, r, (ox + r.X - whole.X) * z, (oy + r.Y - whole.Y) * z, r.Width * z, r.Height * z, GraphicsUnit.Pixel);
            }
            g.InterpolationMode = InterpolationMode.NearestNeighbor; if (squaresAt == k) foreach (Point t in here) { Bitmap b; if (squares.TryGetValue(t, out b)) g.DrawImage(b, new Rectangle((int)(t.X * Side - ox), (int)(t.Y * Side - oy), Side, Side), 0, 0, Side, Side, GraphicsUnit.Pixel); }
            if (pan && !clock.Enabled) clock.Start(); Ui.Fine(g, false); RectangleF view = ClientRectangle; foreach (Isle i in alive) Draw(g, Realm.BoltOf(i), Linking == i);
            foreach (Isle i in All.Where(i => alive.Contains(i) || i == Now || i == over)) { SizeF s = Realm.Shown(i); PointF c = S(new PointF(i.X, i.Y)); if (i == Now || i == over) Glow(g, c, s, i == over ? Skin.Leaf : Skin.Sun); Face(g, i, c, s); }
            var top = All.Where(i => alive.Contains(i) || i == Now || i == over).Select(i => { SizeF s = Realm.Shown(i); PointF c = S(new PointF(i.X, i.Y)); return RectangleF.Intersect(view, new RectangleF(c.X - s.Width * k / 2, c.Y - s.Height * k / 2, s.Width * k, s.Height * k)); }).ToList(); foreach (Isle i in All) if (alive.Contains(i) || i == Now || i == over) Names(g, i, view); else foreach (RectangleF r in top) if (r.Width > 0 && r.Height > 0) Names(g, i, r);
            if (Now != null && Now.Mine && !Placing && Linking == null) { Bolt b = Realm.BoltOf(Now); foreach (PointF p in new[] { S(b.P), S(b.Q) }) using (var pen = new Pen(Skin.Sun, 2)) { g.DrawEllipse(pen, p.X - 7, p.Y - 7, 14, 14); } }
            if (Placing) { PointF c = S(mouse); float r = Realm.Usual / 2 * k; using (var pen = new Pen(Skin.Sun, 2) { DashStyle = DashStyle.Dash }) g.DrawEllipse(pen, c.X - r, c.Y - r, 2 * r, 2 * r); }
            if (Linking != null) using (var pen = new Pen(Skin.Sun, 2) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, S(mouse), S(new PointF(Linking.X, Linking.Y)));
        }
        void Glow(Graphics g, PointF c, SizeF s, Color color) { float w = s.Width * k * 0.62f + 8, h = s.Height * k * 0.62f + 8; using (var p = new GraphicsPath()) { p.AddEllipse(c.X - w, c.Y - h, 2 * w, 2 * h); using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(210, color), SurroundColors = new[] { Color.FromArgb(0, color) }, FocusScales = new PointF(0.45f, 0.45f) }) g.FillPath(b, p); } }
        void Tag(Graphics g, Isle i, PointF at, string name)
        {
            PointF p = S(at); float z = Math.Max(1, 0.06f / k), u = k * z; Ui.Sprite(g, "dialogbox", p.X + 566 * u, p.Y, 884 * u, 233 * u, u); Bitmap own = i.Icon == null ? null : Realms.Decode(i.Icon); if (own != null) Ui.Piece(g, own, p.X - 110 * u, p.Y - 110 * u, 220 * u, 220 * u, 0, 0, own.Width, own.Height, null); else Ui.Sprite(g, Realm.IconName(i.Icon3), p.X, p.Y, 220 * u, 227 * u, u);
            Ui.Text(g, name, false, p.X + 566 * u, p.Y, 764 * u, 153 * u, 140 * u, 0, Color.White, Ui.Low, 0, false);
        }
    }

    /// <summary>An island, opened: the window of the missions, as in the game.</summary>
    class Inside : Control, IFramed
    {
        public Isle Isle; public int Now; float scroll; bool drag, moved, sorting; Point last, press; public event Action Chosen, Sorted; public event Action<string> Asked;
        public Inside() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); }

        // What the camera shows: the units of the game, its middle at 0,0
        const float Left = -650, Top = 640, Wide = 1670, High = 1350; float k { get { return Math.Min(Width / Wide, Height / High); } }
        float X(float v) { return (v - Left) * k + (Width - Wide * k) / 2; } float Y(float v) { return (Top - v) * k + (Height - High * k) / 2; }
        const float Step = 450, First = -355, Row = 13; int Count { get { return Isle.Missions.Count + (Isle.Mine ? 1 : 0); } }
        float Most { get { return Math.Max(0, Count * Step - 1111 + 20); } }
        public void Open(Isle i, int now) { Isle = i; Now = Math.Max(0, Math.Min(i.Missions.Count - 1, now)); scroll = 0; See(); }
        public void See() { float at = Now * Step; if (at - scroll < 0) scroll = at; if (at - scroll > 1111 - Step) scroll = at - 1111 + Step + 20; scroll = Math.Max(0, Math.Min(Most, scroll)); Invalidate(); }
        public Mission Mission { get { return Isle != null && Now >= 0 && Now < Isle.Missions.Count ? Isle.Missions[Now] : null; } }

        void S(Graphics g, string n, float x, float y, float w, float h, bool sliced = false, int turn = 0, float[] tint = null) { Ui.Sprite(g, n, X(x), Y(y), w * k, h * k, k, sliced, turn, tint); }
        void T(Graphics g, string s, bool title, float x, float y, float w, float h, float size, int align, Color top, Color low, float edge, bool wrap = true) { Ui.Text(g, s, title, X(x), Y(y), w * k, h * k, size * k, align, top, low, edge * k, wrap); }
        RectangleF R(float x, float y, float w, float h) { return new RectangleF(X(x - w / 2), Y(y + h / 2), w * k, h * k); }
        void Rock(Graphics g, float x, float y, float w, float h, RectangleF uv, float r, float gr, float b) { Bitmap t = Story.Image("map/rock_base_02_c.png"); if (t == null) return; RectangleF d = R(x, y, w, h); float sx = d.Width / uv.Width / t.Width, sy = d.Height / uv.Height / t.Height; using (var a = Ui.Tint(r, gr, b, 1)) { a.SetWrapMode(WrapMode.Tile); using (var q = new TextureBrush(t, new Rectangle(0, 0, t.Width, t.Height), a)) { q.TranslateTransform(d.X, d.Y); q.ScaleTransform(sx, sy); q.TranslateTransform(-uv.X * t.Width, 0); g.FillRectangle(q, d); } } }

        Bitmap ground; bool told; protected override void Dispose(bool all) { if (all && ground != null) { ground.Dispose(); ground = null; } base.Dispose(all); }
        void Ground(Graphics g)
        {
            Bitmap back = Story.Image("map/takeover_overlay_full.png"); if (back != null) using (var t = Ui.Tint(0.47f, 0.367f, 0.367f, 1)) { float s = Math.Max(Width / 2049f, Height / 1536f); Ui.Piece(g, back, Width / 2f - 1024.5f * s, Height / 2f - 768 * s, 2049 * s, 1536 * s, 0, 0, back.Width, back.Height, t); }
            if (told) Rock(g, 760, 117, 383, 640, new RectangleF(0, 0, 1.66f, 2.86f), 0.63f, 0.64f, 0.66f);
            Rock(g, 1, 123, 1154, 684, new RectangleF(-0.68f, 0, 4.756f, 2.876f), 0.31f, 0.32f, 0.36f);
        }

        static readonly Color olive = Color.FromArgb(185, 193, 43);
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Color.Black); if (Isle == null) return; Ui.Fine(g, false); Mission m = Mission;
if (ground == null || ground.Size != Size || told != (m != null)) { told = m != null; if (ground != null) ground.Dispose(); ground = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb); using (Graphics q = Graphics.FromImage(ground)) { q.Clear(Color.Black); Ui.Fine(q, false); Ground(q); } } g.DrawImage(ground, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel);
            if (m != null) Briefing(g, m);

            // The window: its rock, the banner under its header, the missions, then the frame

            GraphicsState was = g.Save(); g.SetClip(R(0, 360, 1116.7f, 193.6f), CombineMode.Intersect); Image ban = Isle.Banner != null ? Realms.Decode(Isle.Banner) : Isle.GameBanner != "" ? Story.Image("art/" + Isle.GameBanner + ".jpg") : Realm.BannerOf(Isle); RectangleF b = R(-277, 283 + Isle.BannerY, 750, 750); if (ban != null) Ui.Piece(g, ban, b.X, b.Y, b.Width, b.Height, 0, 0, ban.Width, ban.Height, null); g.Restore(was);
            S(g, "mission_header_coverup", 176, 361, 775, 209, true); int count = Isle.Missions.Count; S(g, "meter_backing", 305, 416, 466, 27, true, 0, new float[] { 0, 0, 0, 1 });
            T(g, "0", false, 133, 370, 86, 74, 37, 3, olive, olive, 3); T(g, "/", false, 190, 370, 26, 105, 37, 0, olive, olive, 3); T(g, count.ToString(), false, 246, 369, 86, 72, 37, 1, olive, olive, 3); T(g, "MISSIONS", false, count > 9 ? 376 : 346, 370, 348, 62, 37, 0, olive, olive, 3);
            T(g, "0", false, 251, 290, 67, 74, 34, 3, olive, olive, 3); T(g, "/", false, 299, 289, 26, 105, 47, 0, olive, olive, 3); T(g, (3 * count).ToString(), false, 345, 290, 62, 72, 34, 1, olive, olive, 3); S(g, "mission_star", 388, 292, 32, 30);

            was = g.Save(); g.SetClip(R(0, Row, 1111, 452), CombineMode.Intersect); for (int i = 0; i < Count; i++) { float x = First + i * Step - scroll; if (x > -900 && x < 900) Icon(g, i < count ? Isle.Missions[i] : null, x, i == Now, i); } g.Restore(was);
            S(g, "campaign_frame_InnerShadow", 1, 20, 1184, 516, true);
            S(g, "mission_select_popup_mid", -1, 256, 1117, 28); S(g, "mission_select_popup_left", -577, 119, 719, 36, true, 90); S(g, "mission_select_popup_right", 574, 119, 719, 36, true, 90); S(g, "mission_select_popup_top", -1, 465, 1117, 28, true); S(g, "mission_select_popup_bottom", -1, -224, 1117, 31, true);
            T(g, Isle.Name.ToUpper(), true, 84, 568, 1088, 84, 80, 1, Color.White, Color.FromArgb(166, 166, 166), 3, false); T(g, "SELECT MISSION", false, -249, 506, 664, 70, 44, 0, Color.White, Ui.Low, 3, false);
            Bitmap own = Isle.Icon == null ? null : Realms.Decode(Isle.Icon); if (own != null) { RectangleF r = R(-538, 551, 117, 117); Ui.Piece(g, own, r.X, r.Y, r.Width, r.Height, 0, 0, own.Width, own.Height, null); } else S(g, Realm.IconName(Isle.Icon3), -538, 551, 117, 119);
            if (m != null) Bottom(g, m); else if (Isle.Mine) T(g, "ADD A FIRST MISSION", false, 0, -480, 900, 80, 40, 0, Skin.Sun, Skin.Sun, 3);
        }

        void Icon(Graphics g, Mission m, float x, bool now, int number)
        {
            const float y = Row + 4 + 112; if (m == null) { using (var p = new Pen(Skin.Dim, 3 * k + 1) { DashStyle = DashStyle.Dash }) { RectangleF r = R(x, y - 112, 368, 264); g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); } T(g, "+", false, x, y - 100, 200, 200, 150, 0, Skin.Dim, Skin.Dim, 0); T(g, "NEW MISSION", false, x, y + 62, 324, 63, 29, 0, Skin.Dim, Skin.Dim, 0); return; }
            Image i = Realms.PictureOf(m); RectangleF d = R(x, y - 112, 368, 264); RectangleF v = Realm.MissionWindow; if (i != null) Ui.Kept(g, i, d, new RectangleF(v.X * i.Width, v.Y * i.Height, v.Width * i.Width, v.Height * i.Height)); S(g, "mission_select_image_overlay_360", x - 1, y - 112, 381, 279, true, 0, new[] { 1, 1, 1, 0.81f });
            float[] t = now ? new[] { 1, 0.886f, 0, 1 } : null; S(g, "window_deselect_right", x + 198, y - 111, 31, 261, false, 0, t); S(g, "window_deselect_left", x - 197, y - 111, 31, 261, false, 0, t); S(g, "window_deselect_top", x + 1, y + 33, 432, 31, false, 0, t); S(g, "window_deselect_bottom", x + 1, y - 259, 433, 37, false, 0, t);
            T(g, m.Name.ToUpper(), false, x, y + 62, 324, 63, 29, 0, Color.White, Ui.Low, 1.5f); for (int s = -1; s < 2; s++) S(g, "star_backing", x + 90 * s, y - 293, 62, 62);
        }

        void Briefing(Graphics g, Mission m)
        {
            S(g, "meter_backing", 762, 116, 368, 626, true); S(g, "Slideout_Top", 760, 436, 405, 20); S(g, "Slideout_Bottom", 760, -204, 405, 24); S(g, "Slideout_Right", 952, 117, 618, 20, false, 90);
            T(g, "REWARDS", false, 768, 388, 326, 46, 33, 1, Color.White, Ui.Low, 0); for (int r = 0; r < 3; r++) { float y = 342 - 54 * r; for (int s = 0; s < 3 - r; s++) S(g, "mission_star", 627 + 46.5f * s, y, 40, 38); T(g, m.Coins[2 - r].ToString(), false, 818, y - 3, 134, 46, 39, 1, Color.White, Ui.Low, 0); S(g, "coin", 913, y + 3, 42, 39); }
            T(g, "PARAMETERS", false, 780, 119, 344, 60, 29, 1, Color.White, Color.White, 1.5f); float[] at = { 58, -10, -75, -144 }; var l = Realm.Lines(m); for (int i = 0; i < l.Count; i++) T(g, l[i].StartsWith("#") ? Story.Say(l[i].Substring(1)) : l[i], false, 773, at[i], 321, 62, 20.6f, 1, Color.White, Ui.Low, 1.5f);
        }

        void Bottom(Graphics g, Mission m)
        {
            const float s = 1.35f, y = -500; S(g, "DialogFrame_Halved", 294 * s, y, 590 * s, 276 * s, false, -1); S(g, "DialogFrame_Halved", -295 * s, y, 590 * s, 276 * s); S(g, "TutorialDialogCharacter", -456 * s, y, 244 * s, 242 * s); S(g, "play_btn", 455 * s, y + 6 * s, 248 * s, 248 * s);
            T(g, m.Name.ToUpper(), true, -29 * s, y + 66 * s, 578 * s, 68 * s, 41 * s, 1, Color.White, Color.FromArgb(166, 166, 166), 3, false); T(g, m.Text, false, 4 * s, y - 32 * s, 649 * s, 127 * s, 36.8f * s, 1, Color.White, Ui.Low, 3); T(g, "PLAY", false, 455 * s, y + 6 * s, 180 * s, 90 * s, 46 * s, 0, Color.White, Ui.Low, 1.5f);
        }

        int Tile(Point p) { float x = (p.X - X(0)) / k + scroll, y = Top - (p.Y - (Height - High * k) / 2) / k; if (Math.Abs(x - scroll) > 555 || y > Row + 226 || y < Row - 226) return -1; int i = (int)Math.Floor((x - First) / Step + 0.5f); return i >= 0 && i < Count ? i : -1; }
        string Area(Point p) { Func<float, float, float, float, bool> on = (x, y, w, h) => R(x, y, w, h).Contains(p); return on(0, 360, 1116, 194) ? "banner" : on(84, 568, 1088, 84) ? "title" : on(-538, 551, 117, 119) ? "icon" : on(-39, -411, 780, 92) ? "name" : on(5, -543, 876, 171) ? "text" : on(768, 300, 380, 230) ? "coins" : on(773, -20, 380, 330) ? "lines" : ""; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Focus(); if (Isle == null) return; last = press = e.Location; moved = false; int t = Tile(e.Location); drag = t >= 0 || Tile(new Point((int)X(0), e.Y)) >= 0; sorting = false;
            if (t >= 0 && t == Isle.Missions.Count) { drag = false; if (Asked != null) Asked("new"); return; } if (t >= 0) { if (t != Now) { Now = t; if (Chosen != null) Chosen(); } sorting = Isle.Mine; Invalidate(); return; }
            string a = Area(e.Location); if (a != "" && Asked != null) Asked(a);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (Isle == null) return; if (Math.Abs(e.X - press.X) > 5) moved = true; if (e.Button == MouseButtons.None) { Cursor = Tile(e.Location) >= 0 || (Isle.Mine || Isle.Open && "name text lines".Contains(Area(e.Location))) && Area(e.Location) != "" ? Cursors.Hand : Cursors.Default; return; }
            if (drag && moved && sorting) { int t = Tile(e.Location); if (t >= 0 && t < Isle.Missions.Count && t != Now) { Mission m = Isle.Missions[Now]; Isle.Missions.RemoveAt(Now); Isle.Missions.Insert(t, m); Now = t; if (Sorted != null) Sorted(); Invalidate(); } }
            else if (drag && moved) { scroll = Math.Max(0, Math.Min(Most, scroll - (e.X - last.X) / k)); Invalidate(); } last = e.Location;
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = sorting = false; }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Isle == null) return; scroll = Math.Max(0, Math.Min(Most, scroll - Math.Sign(e.Delta) * Step / 2)); Invalidate(); }
    }

    class Realms : Sheet
    {
        class Pair { public string Id, Name; public override string ToString() { return Name; } }
        readonly float zoom; readonly List<Isle> all; readonly StoryMap map; readonly Inside inside; public readonly Stretch Stretch; bool filling, opened; Mission copied; string file;
        readonly List<Control> gMap = new List<Control>(), gHome = new List<Control>(), gIsle = new List<Control>(), gMine = new List<Control>(), gIn = new List<Control>(), gMission = new List<Control>(), gEdit = new List<Control>(), gBack = new List<Control>(); readonly Dictionary<Control, bool> locks = new Dictionary<Control, bool>();
        readonly Label hint, status, who, after, about, number, deckSays, coinSays; readonly Entry name, locked, title, author, mName, mText, mLines; readonly ComboBox symbol, deck, stage, music, rule, bonus; readonly ComboBox[] enemy = new ComboBox[3]; readonly Count size, bannerY, mistakes; readonly Count[] health = new Count[3], coins = new Count[3];
        static readonly Dictionary<byte[], Bitmap> decoded = new Dictionary<byte[], Bitmap>(); public static Bitmap Decode(byte[] b) { Bitmap o; if (!decoded.TryGetValue(b, out o)) decoded[b] = o = new Bitmap(new MemoryStream(b)); return o; }
        public static Image PictureOf(Mission m) { return m.Picture != null ? Decode(m.Picture) : Story.Image("art/" + (m.Icon != "" ? m.Icon : Realm.UsualIcon(m)) + ".jpg"); }

        public Realms(float zoom)
        {
            this.zoom = zoom; Font = new Font("Arial", 9.75f); Story.Open(); all = Realm.Originals();
            var bold = new Font("Arial", 9.75f, FontStyle.Bold); map = new StoryMap(all); Put(map, 24, 34, 626, 440); inside = new Inside { Visible = false }; Put(inside, 24, 34, 626, 440);
            G(gMap, Push("+ NEW ISLAND", 24, 2, 120, 28, Skin.Blue, delegate { map.Linking = null; map.Placing = true; map.Focus(); map.Invalidate(); hint.Text = "Click on the map, where the island goes."; })).Font = bold; G(gIn, Push("< MAP", 24, 2, 84, 28, Skin.Blue, delegate { Leave(); })).Font = bold;
            hint = Say("", 154, 7, 420, 20, Skin.Soft); G(gMap, Push("-", 580, 2, 32, 28, Skin.Gray, delegate { map.Closer(false); })); G(gMap, Push("+", 618, 2, 32, 28, Skin.Gray, delegate { map.Closer(true); }));

            // Nothing chosen
            G(gHome, Say("The story map", 660, 34, 286, 28, Skin.Text)).Font = new Font("Arial", 14f, FontStyle.Bold);
            G(gHome, Say("1.  NEW ISLAND, then click on the map.\n\n2.  Drag it where you want. Drag the ends of its lightning: drop the first one on another island to link it there.\n\n3.  Double click on an island to go inside. Yours, or those of the game: their missions can be changed too.\n\nDrag the sky: move.   Wheel: closer.\n\nA new island opens when the last mission of the island before it is won. The islands of the game stay in their place.", 660, 70, 286, 330, Skin.Soft));

            // An island
            who = G(gIsle, Say("", 660, 34, 286, 28, Skin.Text)); who.Font = new Font("Arial", 14f, FontStyle.Bold); after = G(gIsle, Say("", 660, 64, 286, 20, Skin.Soft)); about = G(gIsle, Say("", 660, 84, 286, 20, Skin.Soft)); G(gIsle, Push("GO INSIDE", 660, 110, 286, 40, Skin.Blue, delegate { Enter(map.Now); })).Font = new Font("Arial", 11f, FontStyle.Bold);
            G(gMine, Say("Name", 660, 160, 286, 18, Skin.Soft)); name = G(gMine, Box(660, 179, 286)); name.MaxLength = 30; name.TextChanged += delegate { if (filling) return; map.Now.Name = name.Text; who.Text = name.Text; map.Invalidate(); };
            G(gMine, Say("Text while it is locked", 660, 210, 286, 18, Skin.Soft)); locked = G(gMine, Box(660, 229, 286)); locked.MaxLength = 90; locked.TextChanged += delegate { if (!filling) map.Now.Locked = locked.Text; };
            G(gMine, Say("Picture", 660, 260, 90, 18, Skin.Soft)); G(gMine, Push("PICTURE...", 660, 279, 138, 30, Skin.Gray, delegate { IslePicture(); })); G(gMine, Say("Size %", 808, 260, 66, 18, Skin.Soft)); size = G(gMine, Number(808, 281, 66, 20, 170, 5)); size.ValueChanged += delegate { if (filling) return; map.Now.Size = (int)size.Value; map.Invalidate(); };
            G(gMine, Say("Symbol", 660, 316, 138, 18, Skin.Soft)); symbol = G(gMine, List(660, 335, 138)); symbol.Items.Add(new Pair { Id = "", Name = "Like the island before" }); foreach (string e in Realm.Elements) symbol.Items.Add(new Pair { Id = e, Name = Extract.Title(e) }); symbol.Items.Add(new Pair { Id = "own", Name = "My picture..." }); symbol.SelectedIndexChanged += delegate { if (!filling) Symbol(); };
            G(gMine, Say("Banner       up/down", 808, 316, 138, 18, Skin.Soft)); G(gMine, Push("BANNER...", 808, 333, 86, 28, Skin.Gray, delegate { BannerPicture(); })); bannerY = G(gMine, Number(898, 335, 48, -280, 280, 10)); bannerY.ValueChanged += delegate { if (!filling) map.Now.BannerY = (int)bannerY.Value; };
            G(gMine, Push("CHANGE ITS LINK", 660, 376, 138, 34, Skin.Gray, delegate { map.Placing = false; map.Linking = map.Now; map.Focus(); map.Invalidate(); hint.Text = "Click on the island that comes before it."; })); G(gMine, Push("STRAIGHT LINK", 808, 376, 138, 34, Skin.Gray, delegate { map.Now.From = map.Now.To = null; map.Invalidate(); }));
            G(gMine, Push("DELETE THIS ISLAND", 660, 418, 286, 34, Skin.Gray, delegate { Remove(); }));

            // A mission
            number = G(gMission, Say("", 660, 5, 130, 20, Skin.Gold)); number.Font = bold; G(gMission, Push("COPY", 880, 2, 66, 28, Skin.Gray, delegate { copied = inside.Mission; Tell("Copied. Go to another island or mission, then PASTE.", Skin.Green); })); G(gEdit, Push("DELETE", 802, 2, 72, 28, Skin.Gray, delegate { if (inside.Mission == null || !Ask("Delete the mission " + inside.Mission.Name + "?")) return; inside.Isle.Missions.RemoveAt(inside.Now); inside.Open(inside.Isle, inside.Now); Fill(); }));
            G(gBack, Push("ORIGINAL", 794, 2, 80, 28, Skin.Gray, delegate { Mission o = Realm.Original(inside.Mission); Mission m = o.Copy(); m.Id = o.Id; inside.Isle.Missions[inside.Now] = m; Fill(); }));
            G(gMission, Say("Name", 660, 25, 100, 17, Skin.Soft)); mName = G(gMission, Box(660, 42, 286)); mName.MaxLength = 40; mName.TextChanged += delegate { Edit(m => m.Name = mName.Text); };
            G(gMission, Say("Text", 660, 69, 100, 17, Skin.Soft)); mText = G(gMission, Box(660, 86, 286)); mText.Multiline = true; mText.Height = Z(46); mText.MaxLength = 220; mText.TextChanged += delegate { Edit(m => m.Text = mText.Text.Replace("\r", "").Replace("\n", " ")); };
            G(gMission, Say("Enemies", 660, 134, 120, 17, Skin.Soft)); G(gMission, Say("Health (0 = usual)", 820, 134, 126, 17, Skin.Soft));
            for (int i = 0; i < 3; i++)
            {
                int n = i; enemy[i] = G(gMission, List(660, 151 + 27 * i, 208)); if (i > 0) enemy[i].Items.Add(new Pair { Id = "", Name = "(nobody)" }); foreach (Sheet2 s in Maker.Sheets.OrderBy(s => s.Mine ? 1 : 0).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)) enemy[i].Items.Add(new Pair { Id = s.Id, Name = s.Name });
                enemy[i].SelectedIndexChanged += delegate { Edit(m => m.Enemies[n] = Id(enemy[n])); if (!filling) Deck(); }; health[i] = G(gMission, Number(874, 151 + 27 * i, 72, 0, 9990, 50)); health[i].ValueChanged += delegate { Edit(m => m.Health[n] = (int)health[n].Value); };
            }
            G(gMission, Say("Their cards", 660, 233, 80, 17, Skin.Soft)); deckSays = G(gMission, Say("", 740, 233, 206, 17, Skin.Soft)); deckSays.TextAlign = ContentAlignment.TopRight; deck = G(gMission, List(660, 250, 208)); deck.Items.Add(new Pair { Id = "auto", Name = "Made for these enemies" }); deck.Items.Add(new Pair { Id = "own", Name = "My choice" });
            foreach (Isle i in all) for (int n = 0; n < i.Missions.Count; n++) if (i.Missions[n].Deck != "auto" && Story.Decks.ContainsKey(i.Missions[n].Deck.Split(',')[0])) deck.Items.Add(new Pair { Id = i.Missions[n].Deck, Name = Extract.Title(i.Name) + " " + (n + 1) + ": " + Extract.Title(i.Missions[n].Name) });
            deck.SelectedIndexChanged += delegate { Edit(m => { m.Deck = Id(deck); if (m.Deck == "own" && m.Cards.Count == 0) m.Cards = Realm.AutoDeck(m); }); Deck(); }; G(gMission, Push("CARDS...", 874, 249, 72, 27, Skin.Gray, delegate { Cards(); }));
            G(gMission, Say("Stage", 660, 279, 138, 17, Skin.Soft)); stage = G(gMission, List(660, 296, 138)); foreach (string[] s in Realm.Stages) stage.Items.Add(new Pair { Id = s[0], Name = s[1] }); stage.Items.Add(new Pair { Id = "zip", Name = "From a stage .zip..." }); stage.SelectedIndexChanged += delegate { if (!filling) Stage(); };
            G(gMission, Say("Music", 808, 279, 138, 17, Skin.Soft)); music = G(gMission, List(808, 296, 138)); foreach (string[] s in Realm.Stages) music.Items.Add(new Pair { Id = s[2], Name = s[1] }); music.Items.Add(new Pair { Id = "boss_music", Name = "Boss" }); music.SelectedIndexChanged += delegate { Edit(m => m.Music = Id(music)); };
            G(gMission, Say("Special rule of the game", 660, 324, 200, 17, Skin.Soft)); rule = G(gMission, List(660, 341, 286)); rule.DropDownWidth = Z(560); rule.Items.Add(new Pair { Id = "", Name = "None" }); foreach (Rule r in Story.Rules) rule.Items.Add(new Pair { Id = r.Id, Name = r.Text }); rule.SelectedIndexChanged += delegate { Edit(m => m.Rule = Id(rule)); };
            G(gMission, Say("Bonus of the realm", 660, 369, 138, 17, Skin.Soft)); bonus = G(gMission, List(660, 386, 138)); bonus.DropDownWidth = Z(420); bonus.Items.Add(new Pair { Id = "", Name = "None" }); foreach (Bonus b in Story.Bonuses) bonus.Items.Add(new Pair { Id = b.Element, Name = Extract.Title(b.Element) + ":  " + Story.Say(b.Line3) + "  " + Story.Say(b.Line4) }); bonus.SelectedIndexChanged += delegate { Edit(m => m.Bonus = Id(bonus)); };
            G(gMission, Say("Enemy mistakes %", 808, 369, 138, 17, Skin.Soft)); mistakes = G(gMission, Number(808, 386, 138, 0, 100, 5)); mistakes.ValueChanged += delegate { Edit(m => m.Mistakes = (int)mistakes.Value); };
            G(gMission, coinSays = Say("Coins for 1, 2, 3 stars", 660, 414, 138, 17, Skin.Soft)); for (int i = 0; i < 3; i++) { int n = i; coins[i] = G(gMission, Number(660 + 47 * i, 431, 44, 0, 999, 5)); coins[i].ValueChanged += delegate { Edit(m => m.Coins[n] = (int)coins[n].Value); }; }
            G(gMission, Say("Your parameters", 808, 414, 138, 17, Skin.Soft)); mLines = G(gMission, Box(808, 431, 138)); mLines.Multiline = true; mLines.Height = Z(42); mLines.WordWrap = false; mLines.MaxLength = 400; mLines.TextChanged += delegate { Edit(m => m.Lines = mLines.Text); };
            G(gIn, Push("+ MISSION", 116, 2, 92, 28, Skin.Gray, delegate { Add(null); })); G(gIn, Push("PASTE", 214, 2, 62, 28, Skin.Gray, delegate { if (copied == null) Tell("Nothing copied yet: open any island, choose a mission, COPY.", Skin.Red); else if (inside.Isle.Mine) Add(copied.Copy()); else if (Ask("Replace what is in " + inside.Mission.Name + "?")) { Mission old = inside.Mission, m = copied.Copy(); m.Id = old.Id; m.Coins = old.Coins; inside.Isle.Missions[inside.Now] = m; Fill(); } })); G(gIn, Push("MY PICTURE...", 282, 2, 112, 28, Skin.Gray, delegate { MissionPicture(); })); G(gIn, Push("PICTURE OF THE GAME...", 400, 2, 168, 28, Skin.Gray, delegate { GamePicture(); }));

            // The mod
            Say("Name of the mod", 24, 484, 200, 20, Skin.Soft); title = Box(24, 505, 200); title.Text = "MY REALM"; title.MaxLength = 40; Say("Made by", 236, 484, 140, 20, Skin.Soft); author = Box(236, 505, 140); author.MaxLength = 40;
            status = Say("", 390, 490, 262, 64, Skin.Soft); Push("OPEN...", 660, 504, 84, 40, Skin.Gray, delegate { OpenZip(); }); Push("MAKE THE ZIP...", 752, 504, 194, 40, Skin.Blue, delegate { Save(); }).Font = new Font("Arial", 11f, FontStyle.Bold);

            map.Chosen += delegate { Fill(); }; map.Changed += delegate { Fill(); }; map.Opened += Enter; map.Said += s => hint.Text = s; inside.Chosen += Fill; inside.Sorted += Fill; inside.Asked += Asked;
            Stretch = new Stretch(this, new Size(Z(970), Z(580)), (r, w, h) => { if (r.Top >= Z(480)) r.Y += h; else if (r.Height > Z(400) && r.Width > Z(500)) r.Height += h; if (r.Left >= Z(655)) r.X += w; else if (r.Left >= Z(575) && r.Top < Z(30)) r.X += w; else if (r.Width > Z(500) || r.Left == Z(390) && r.Top > Z(480)) r.Width += w; return r; }); Fill();
        }

        T G<T>(List<Control> group, T c) where T : Control { group.Add(c); return c; }
        int Z(int v) { return (int)(v * zoom); }
        void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }
        Label Say(string text, int x, int y, int w, int h, Color color) { var l = new Lettering { Text = text, ForeColor = color, UseMnemonic = false }; Put(l, x, y, w, h); return l; }
        Entry Box(int x, int y, int w) { var t = new Entry {  }; Put(t, x, y, w, 25); return t; }
        Count Number(int x, int y, int w, int low, int high, int by) { var n = new Count { Minimum = low, Maximum = high, Increment = by }; Put(n, x, y, w, 25); return n; }
        ComboBox List(int x, int y, int w) { var c = new Drop { MaxDropDownItems = 24 }; Put(c, x, y, w, 25); c.MouseWheel += delegate(object s, MouseEventArgs e) { if (!c.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; }; return c; }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, EventHandler click) { var b = new FlatButton(text, color); b.Click += click; Put(b, x, y, w, h); return b; }
        void Tell(string text, Color c) { Clicks.Said(text); status.Text = text; status.ForeColor = c; }
        bool Ask(string s) { return Theme.Ask(this, s); }
        static string Id(ComboBox c) { var p = c.SelectedItem as Pair; return p == null ? "" : p.Id; }
        static void Pick(ComboBox c, string id, string words) { foreach (Pair p in c.Items) if (p.Id == id) { c.SelectedItem = p; return; } var made = new Pair { Id = id, Name = words }; c.Items.Add(made); c.SelectedItem = made; }
        static decimal Fit(Count n, int v) { return Math.Max(n.Minimum, Math.Min(n.Maximum, v)); }
        void Edit(Action<Mission> change) { if (filling || inside.Mission == null || !inside.Isle.Open) return; change(inside.Mission); inside.Invalidate(); Mark(); }
        void Mark() { Isle i = inside.Isle; number.Text = "MISSION " + (inside.Now + 1) + (!i.Mine && Realm.Changed(inside.Mission) ? " *" : ""); number.ForeColor = !i.Mine && Realm.Changed(inside.Mission) ? Skin.Green : Skin.Gold; }

        // --- What is on the right ------------------------------------------------------------------------

        void Fill()
        {
            filling = true; Isle i = opened ? inside.Isle : map.Now; bool mine = i != null && i.Mine; Mission m = opened ? inside.Mission : null; SuspendLayout(); map.Visible = !opened; inside.Visible = opened;
            Action<List<Control>, bool> show = (g, yes) => { foreach (Control c in g) if (c.Visible != yes || !IsHandleCreated) c.Visible = yes; }; show(gMap, !opened); show(gHome, !opened && i == null); show(gIsle, !opened && i != null); show(gMine, !opened && mine); foreach (Control c in gIn) c.Visible = opened && (mine || c.Text == "< MAP" || i.Open && c.Text != "+ MISSION"); show(gMission, m != null); show(gEdit, m != null && mine); show(gBack, m != null && !mine && i.Open);
            if (!opened) { hint.Visible = true; if (map.Placing || map.Linking != null) { } else if (i == null) hint.Text = ""; } else { hint.Text = "The lessons of the Dojo stay as they are. They can be copied."; hint.Visible = !i.Open; }
            if (!opened && i != null)
            {
                who.Text = i.Name; after.Text = mine ? "Opens after:  " + Extract.Title(i.Before.Name) : i.Element == "DOJO" ? "" : "Opens after:  " + string.Join(", ", Realm.Bolts.Where(b => b.B == i.Element).Select(b => Extract.Title(all.First(x => !x.Mine && x.Element == b.A).Name)).ToArray()); about.Text = i.Missions.Count + (i.Missions.Count == 1 ? " mission" : " missions") + (mine ? "" : (i.Open && i.Missions.Any(Realm.Changed) ? ", " + i.Missions.Count(Realm.Changed) + " changed" : ""));
                if (mine) { name.Text = i.Name; locked.Text = i.Locked; size.Value = Fit(size, i.Size); size.Enabled = i.Picture != null; bannerY.Value = Fit(bannerY, i.BannerY); Pick(symbol, i.Icon != null ? "own" : i.Element, ""); }
            }
            if (m != null)
            {
                Mark(); coinSays.Text = mine ? "Coins for 1, 2, 3 stars" : "Coins: as in the game"; mName.Text = m.Name; if (mText.Text != m.Text) mText.Text = m.Text; if (mLines.Text != m.Lines) mLines.Text = m.Lines; for (int n = 0; n < 3; n++) { Pick(enemy[n], m.Enemies[n], m.Enemies[n] == "" ? "Choose..." : "A Skylander of a mod"); health[n].Value = Fit(health[n], m.Health[n]); coins[n].Value = Fit(coins[n], m.Coins[n]); }
                Pick(deck, m.Deck, m.Deck == "none" ? "Chosen by its script" : "Cards of the game"); if (m.ModStage != "") Pick(stage, "+" + m.ModStage, "Mod: " + m.ModStage); else Pick(stage, m.Stage, m.Stage); Pick(music, m.Music, m.Music); foreach (Pair p in rule.Items.Cast<Pair>().Where(p => p.Id == "raw").ToList()) rule.Items.Remove(p); Pick(rule, m.Rule, "Its own script" + (m.RawName == "" ? "" : ", as in " + m.RawName));
                Pick(bonus, m.Bonus, m.Bonus); mistakes.Value = Fit(mistakes, m.Mistakes); foreach (Control c in gMission) if (c is Entry) { ((Entry)c).ReadOnly = !i.Open;  } else if (c is ComboBox || c is Count) c.Enabled = coins.Contains(c) ? mine : i.Open; Deck();
            }
            ResumeLayout(); filling = false; if (opened) inside.Invalidate(); else map.Invalidate();
        }
        void Deck() { Mission m = inside.Mission; if (m == null) return; int n = m.Deck == "auto" ? Realm.AutoDeck(m).Count : m.Deck == "own" ? m.Cards.Count : m.Deck.Split(',').Where(Story.Decks.ContainsKey).Sum(d => Story.Decks[d].Length); deckSays.Text = n + " cards"; }

        void Enter(Isle i) { if (i == null) return; map.Placing = false; map.Linking = null; map.Now = i; opened = true; inside.Open(i, 0); Fill(); inside.Focus(); }
        void Leave() { opened = false; hint.Text = ""; Fill(); map.Focus(); }

        void Asked(string what)
        {
            bool mine = inside.Isle.Mine; if (what == "new") { Add(null); return; } if (!inside.Isle.Open || !mine && what != "name" && what != "text" && what != "lines") return;
            if (what == "banner") BannerPicture(); else if (what == "title" || what == "icon") { Leave(); if (what == "title") { name.Focus(); name.SelectAll(); } else symbol.Focus(); } else { Entry t = what == "name" ? mName : what == "text" ? mText : what == "lines" ? mLines : null; if (t != null) { t.Focus(); t.SelectAll(); } else if (what == "coins") coins[0].Focus(); }
        }

        void Add(Mission m)
        {
            Isle i = inside.Isle; if (m == null)
            {
                string e = i.Icon3; string[] s = Realm.Stages.FirstOrDefault(x => x[0].ToUpper() == e) ?? Realm.Stages.First(x => x[0] == "KaosLair"); Mission before = i.Missions.LastOrDefault(); m = new Mission { Stage = s[0], Music = s[2] }; if (before != null) { m.Stage = before.Stage; m.ModStage = before.ModStage; m.Music = before.Music; m.Bonus = before.Bonus; m.Enemies = (string[])before.Enemies.Clone(); m.Mistakes = Math.Max(5, before.Mistakes - 2); }
                else { Mission first = all.First(x => !x.Mine && x.Element == (e == "KAOS" ? "FIRE" : e)).Missions[0]; m.Enemies = (string[])first.Enemies.Clone(); }
            }
            i.Missions.Add(m); inside.Open(i, i.Missions.Count - 1); Fill(); mName.Focus(); mName.SelectAll();
        }

        void Remove() { Isle i = map.Now; if (all.Any(x => x.Mine && x.Before == i)) { Tell("Another island comes after this one: link that one elsewhere first.", Skin.Red); return; } if (!Ask("Delete " + i.Name + (i.Missions.Count > 0 ? " and its missions?" : "?"))) return; all.Remove(i); map.Now = null; Fill(); }

        // --- Pictures --------------------------------------------------------------------------------------

        Bitmap Choose() { using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif" }) { if (d.ShowDialog(this) != DialogResult.OK) return null; try { using (var m = new MemoryStream(System.IO.File.ReadAllBytes(d.FileName))) using (Image i = Image.FromStream(m)) return new Bitmap(i); } catch (Exception) { Tell("This picture cannot be read.", Skin.Red); return null; } } }
        void IslePicture() { Bitmap b = Choose(); if (b == null) return; if (b.Width > 2048 || b.Height > 2048) using (Bitmap old = b) { float k = 2048f / Math.Max(b.Width, b.Height); b = new Bitmap(old, (int)(old.Width * k), (int)(old.Height * k)); } map.Now.Picture = b; Fill(); if (b.GetPixel(0, 0).A > 200 && b.GetPixel(b.Width - 1, 0).A > 200) Tell("This picture has no transparent background: it will be a rectangle on the map.", Skin.Gold); }
        void Symbol() { Isle i = map.Now; string id = Id(symbol); if (id == "own") { Bitmap b = Choose(); if (b != null) using (b) i.Icon = Small(b); } else { i.Icon = null; i.Element = id; } Fill(); }
        static byte[] Small(Bitmap b) { using (var o = new Bitmap(256, 256)) { using (Graphics g = Graphics.FromImage(o)) { Ui.Fine(g, true); float k = 256f / Math.Max(b.Width, b.Height); g.DrawImage(b, (256 - b.Width * k) / 2, (256 - b.Height * k) / 2, b.Width * k, b.Height * k); } return Maker.Png(o); } }
        void BannerPicture() { Isle i = opened ? inside.Isle : map.Now; Bitmap b = Choose(); if (b == null) return; using (b) i.Banner = Realm.Frame(b, Realm.BannerWindow); Fill(); }
        void MissionPicture() { Mission m = inside.Mission; if (m == null) return; Bitmap b = Choose(); if (b == null) return; using (b) m.Picture = Realm.Frame(b, Realm.MissionWindow); inside.Invalidate(); Mark(); }
        void GamePicture() { Mission m = inside.Mission; if (m == null) return; using (var d = new Gallery(zoom)) if (d.ShowDialog(this) == DialogResult.OK) { m.Icon = d.Result; m.Picture = null; inside.Invalidate(); Mark(); } }

        void Stage()
        {
            string id = Id(stage); if (id != "zip") { Edit(m => { if (id.StartsWith("+")) m.ModStage = id.Substring(1); else { m.Stage = id; m.ModStage = ""; } }); return; }
            using (var d = new OpenFileDialog { Filter = "Stage mod|*.zip" })
                if (d.ShowDialog(this) == DialogResult.OK) try
                    {
                        var found = new List<string[]>(); using (ZipArchive z = ZipFile.OpenRead(d.FileName)) foreach (ZipArchiveEntry e in z.Entries) { Match q = Regex.Match(e.FullName, @"(?:^|/)stages/([^/]+)\.txt$"); if (!q.Success) continue; using (var r = new StreamReader(e.Open())) { string t = r.ReadToEnd(); Match b = Regex.Match(t, @"^base=(\w+)", RegexOptions.Multiline), n = Regex.Match(t, @"^name=(.+)$", RegexOptions.Multiline); found.Add(new[] { q.Groups[1].Value, b.Success ? b.Groups[1].Value : "", n.Success ? n.Groups[1].Value.Trim() : q.Groups[1].Value }); } }
                        if (found.Count == 0) Tell("This .zip holds no stage.", Skin.Red);
                        else { foreach (string[] s in found) if (!stage.Items.Cast<Pair>().Any(p => p.Id == "+" + s[0])) stage.Items.Add(new Pair { Id = "+" + s[0], Name = "Mod: " + s[2] }); string[] f = found[0]; Edit(m => { m.ModStage = f[0]; string b = f[1].ToLower(); string[] g = Realm.Stages.FirstOrDefault(s => s[0].ToLower() == b || b == "kaos" && s[0] == "KaosLair" || b == "dojo" && s[0] == "Tutorial_Dojo"); if (g != null) m.Stage = g[0]; }); Tell((found.Count == 1 ? "Stage added." : found.Count + " stages added to the list.") + " Its own mod must be installed too.", Skin.Green); }
                    }
                    catch (Exception e) { Tell(e.Message, Skin.Red); }
            Fill();
        }

        void Cards() { Mission m = inside.Mission; if (m == null) return; using (var d = new DeckForm(zoom, m, inside.Isle.Open)) if (d.ShowDialog(this) == DialogResult.OK) { m.Cards = d.Result; m.Deck = "own"; Fill(); } }

        // --- The file --------------------------------------------------------------------------------------

        void Save()
        {
            string n = Maker.Line(title.Text), wrong = Realm.Check(all); if (wrong != null) { Tell(wrong, Skin.Red); return; } if (n == "") { Tell("Give the mod a name.", Skin.Red); return; }
            using (var d = new SaveFileDialog { Filter = "Mod|*.zip", FileName = file ?? Regex.Replace(n, "[^A-Za-z0-9._-]+", "_") + ".zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Realm.Save(all, d.FileName, n, author.Text); file = Path.GetFileName(d.FileName); Tell("Done: " + file + (Realm.Changes(all).Count > 0 ? ". It holds code, so turn it on in MODS. Needs BattleREcast 1.18." : ". Add it in MODS, then open the story map."), Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } }
        }
        void OpenZip() { using (var d = new OpenFileDialog { Filter = "Mod|*.zip" }) { if ((all.Any(i => i.Mine) || Realm.Changes(all).Count > 0) && !Ask("Open another file? What you did not save is lost.") || d.ShowDialog(this) != DialogResult.OK) return; try { Load2(d.FileName); Tell("Opened.", Skin.Green); } catch (Exception e) { Tell(e.Message, Skin.Red); } } }
        internal void Load2(string path) { string[] w = Realm.Open(path, all); if (w[0] != "") title.Text = w[0]; author.Text = w[1]; file = Path.GetFileName(path); opened = false; map.Now = all.FirstOrDefault(i => i.Mine) ?? all.FirstOrDefault(i => i.Missions.Any(Realm.Changed)); if (map.Now != null) map.Show(map.Now); Fill(); }
    }

    /// <summary>The pictures of the game's cards, to choose one.</summary>
    class Gallery : Board
    {
        public string Result; readonly float zoom; readonly List<KeyValuePair<string, string>> all; List<KeyValuePair<string, string>> shown; readonly Entry find; readonly Grid grid;
        class Grid : ScrollableControl, IFramed { protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.Dark(this); } public Grid() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); AutoScroll = true; } }
        int Z(int v) { return (int)(v * zoom); }
        public Gallery(float zoom)
        {
            this.zoom = zoom; Text = "Pictures of the game"; Font = new Font("Arial", 9.75f); ClientSize = new Size(Z(792), Z(552)); StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = MinimizeBox = false; all = Story.Pictures.Select(p => new KeyValuePair<string, string>(p.Key, (string)p.Value)).OrderBy(p => p.Value, StringComparer.OrdinalIgnoreCase).ToList(); shown = all;
            Controls.Add(new Lettering { Text = "Search", ForeColor = Skin.Soft, Bounds = new Rectangle(Z(32), Z(33), Z(60), Z(20)) }); find = new Entry { Bounds = new Rectangle(Z(100), Z(30), Z(240), Z(25)) }; Controls.Add(find);
            grid = new Grid { Bounds = new Rectangle(Z(32), Z(66), Z(728), Z(454)), BackColor = Skin.Field, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right }; Controls.Add(grid); grid.Paint += Draw; grid.Resize += delegate { Size2(); }; grid.Scroll += delegate { grid.Invalidate(); }; grid.MouseWheel += delegate { grid.Invalidate(); }; Size2();
            find.TextChanged += delegate { string f = find.Text.Trim().ToLower(); shown = all.Where(p => p.Value.ToLower().Contains(f)).ToList(); Size2(); grid.Invalidate(); };
            grid.MouseClick += delegate(object s, MouseEventArgs e) { int i = (e.Y - grid.AutoScrollPosition.Y) / High * Across + Math.Min(Across - 1, e.X / Wide); if (i >= 0 && i < shown.Count) { Result = shown[i].Key; DialogResult = DialogResult.OK; } }; grid.MouseEnter += delegate { grid.Focus(); };
        }
        int Wide { get { return Z(140); } } int High { get { return Z(122); } } int Across { get { return Math.Max(1, grid.ClientSize.Width / Wide); } }
        void Size2() { grid.AutoScrollMinSize = new Size(0, (shown.Count + Across - 1) / Across * High + Z(8)); }
        void Draw(object o, PaintEventArgs e)
        {
            Ui.Fine(e.Graphics, false); RectangleF v = Realm.MissionWindow;
            for (int i = 0; i < shown.Count; i++) { int x = i % Across * Wide + Z(8), y = i / Across * High + grid.AutoScrollPosition.Y + Z(8); if (y > grid.Height || y + High < 0) continue; Bitmap b = Story.Image("art/" + shown[i].Key + ".jpg"); if (b != null) Ui.Piece(e.Graphics, b, x, y, Wide - Z(8), (Wide - Z(8)) * 264f / 368, v.X * b.Width, v.Y * b.Height, v.Width * b.Width, v.Height * b.Height, null); Theme.Write(e.Graphics, shown[i].Value, new RectangleF(x, y + (Wide - Z(8)) * 264 / 368, Wide - Z(8), Z(20)), Theme.Em(Font) * 0.92f, Skin.Light, 1, 1, false); }
        }
    }

    /// <summary>The cards of the enemies.</summary>
    class DeckForm : Board
    {
        class Line { public CardInfo Card; public string Id; public int Count; public override string ToString() { return Count + " x   " + (Card == null ? "A card of a mod" : Card.ToString()); } }
        public List<string> Result; readonly ListBox left, right; readonly Entry find; readonly Label total; readonly List<CardInfo> may;
        public DeckForm(float zoom, Mission m, bool mine)
        {
            Func<int, int> Z = v => (int)(v * zoom); Text = "Cards of the enemies"; Font = new Font("Arial", 9.75f); ClientSize = new Size(Z(752), Z(532)); StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            Func<string, int, int, int, Label> say = (t, x, y, w) => { var l = new Lettering { Text = t, ForeColor = Skin.Soft, Bounds = new Rectangle(Z(x + 16), Z(y + 16), Z(w), Z(20)) }; Controls.Add(l); return l; }; Func<int, ListBox> list = x => { var l = new Rows { IntegralHeight = false, Bounds = new Rectangle(Z(x + 16), Z(80), Z(320), Z(376)) }; Controls.Add(l); return l; };
            Func<string, int, int, Color, EventHandler, FlatButton> push = (t, x, w, c, e) => { var b = new FlatButton(t, c) { Bounds = new Rectangle(Z(x + 16), Z(466), Z(w), Z(36)) }; b.Click += e; Controls.Add(b); return b; };
            say("Cards that these enemies can play", 20, 12, 300); find = new Entry { Bounds = new Rectangle(Z(36), Z(48), Z(320), Z(25)) }; Controls.Add(find); total = say("", 380, 38, 320); left = list(20); right = list(380);
            may = Realm.Usable(m).OrderBy(c => c.Cost).ThenBy(c => c.Name).ToList(); find.TextChanged += delegate { Left2(); }; Left2(); List<string> now = m.Deck == "own" ? m.Cards : m.Deck == "auto" ? Realm.AutoDeck(m) : m.Deck.Split(',').Where(Story.Decks.ContainsKey).SelectMany(d => Story.Decks[d]).ToList(); foreach (var g in now.GroupBy(c => c)) right.Items.Add(new Line { Id = g.Key, Card = Story.Cards.FirstOrDefault(c => c.Id == g.Key), Count = g.Count() }); Sum();
            Action add = () => { var c = left.SelectedItem as CardInfo; if (c == null || !mine) return; for (int i = 0; i < right.Items.Count; i++) { var l = (Line)right.Items[i]; if (l.Id == c.Id) { l.Count++; right.Items[i] = l; right.SelectedIndex = i; Sum(); return; } } right.Items.Add(new Line { Card = c, Id = c.Id, Count = 1 }); right.SelectedIndex = right.Items.Count - 1; Sum(); };
            Action take = () => { int i = right.SelectedIndex; if (i < 0 || !mine) return; var l = (Line)right.Items[i]; if (--l.Count == 0) { right.Items.RemoveAt(i); if (right.Items.Count > 0) right.SelectedIndex = Math.Min(i, right.Items.Count - 1); } else { right.Items[i] = l; right.SelectedIndex = i; } Sum(); };
            left.DoubleClick += delegate { add(); }; right.DoubleClick += delegate { take(); }; if (mine) { push("ADD  >", 20, 154, Skin.Gray, delegate { add(); }); push("<  REMOVE", 186, 154, Skin.Gray, delegate { take(); }); push("USE THESE CARDS", 380, 200, Skin.Blue, delegate { Result = right.Items.Cast<Line>().SelectMany(l => Enumerable.Repeat(l.Id, l.Count)).ToList(); DialogResult = DialogResult.OK; }); } push(mine ? "CANCEL" : "CLOSE", 592, 108, Skin.Gray, delegate { DialogResult = DialogResult.Cancel; });
        }
        void Left2() { string f = find.Text.Trim().ToLower(); left.BeginUpdate(); left.Items.Clear(); foreach (CardInfo c in may.Where(c => c.Name.ToLower().Contains(f))) left.Items.Add(c); left.EndUpdate(); }
        void Sum() { total.Text = right.Items.Cast<Line>().Sum(l => l.Count) + " cards (the decks of the game have about 30)"; }
    }
}
