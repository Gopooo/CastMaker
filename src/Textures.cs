// The TEXTURES page: every character of the game, alive, and its pictures to take out, change and put in a mod.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace BattlecastMaker
{
    /// <summary>One character, waiting for the fight. Drag to turn, wheel to come closer, right button to move up and down.</summary>
    class Turntable : Control
    {
        Canvas canvas = new Canvas { Fine = 2 }; GlCanvas gl; readonly Eye eye = new Eye(); Model model; Pose pose; float time, turn, tilt, far, middle, tall, wide, x0, z0; Point from; int hold; readonly Shape shadow; readonly Font font; public string Message = "", Slot = "Idle"; readonly float zoom;

        public Turntable(float zoom)
        {
            this.zoom = zoom; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); font = new Font("Arial", 11f, FontStyle.Bold); Cursor = Cursors.SizeAll;
            shadow = Screen3D.Flat(0, 0, 0, d => d >= 1 ? 0 : 150 * Math.Min(1, (1 - d) * 2));
        }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20; return c; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); gl = GlCanvas.For(this); if (gl != null) canvas = gl; else { canvas = new Canvas(); SetStyle(ControlStyles.Opaque, false); SetStyle(ControlStyles.OptimizedDoubleBuffer, true); } }
        protected override void OnHandleDestroyed(EventArgs e) { if (gl != null) { gl.Dispose(); gl = null; canvas = new Canvas(); } base.OnHandleDestroyed(e); }

        public Model Model
        {
            get { return model; }
            set
            {
                model = value; time = 0; if (model == null) return; pose = new Pose(model.Parent.Length); Move(); float low = float.MaxValue, high = float.MinValue, left = float.MaxValue, right = float.MinValue, back = float.MaxValue, front = float.MinValue;
                foreach (Shape s in model.Shapes) if (s.Visible && s.Place != null) for (int i = 0; i < s.Place.Length; i += 3) { left = Math.Min(left, s.Place[i]); right = Math.Max(right, s.Place[i]); low = Math.Min(low, s.Place[i + 1]); high = Math.Max(high, s.Place[i + 1]); back = Math.Min(back, s.Place[i + 2]); front = Math.Max(front, s.Place[i + 2]); }
                if (low > high) { low = 0; high = 4; left = back = -1; right = front = 1; } tall = Math.Max(0.5f, high - low); wide = Math.Max(right - left, front - back); middle = (low + high) / 2; x0 = (left + right) / 2; z0 = (back + front) / 2; Front();
            }
        }
        public void Front() { turn = 0; tilt = -7; far = Math.Max(tall, wide) * 1.75f; if (model != null) middle = Math.Max(0, middle); Invalidate(); }
        void Move() { pose.Copy(model.Rest); Clip c; if (model.Clips.TryGetValue(Slot, out c) || model.Clips.TryGetValue("Idle", out c)) c.Apply(Slot == "Idle" ? time % c.Length : Math.Min(c.Length, time % (c.Length + 0.6f)), pose); model.Set(pose, Matrix.Turn(-65, 0, 0, 0)); }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); from = e.Location; hold = e.Button == MouseButtons.Left ? 1 : 2; base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { hold = 0; base.OnMouseUp(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (hold == 1) { turn = (turn + (e.X - from.X) * 0.45f) % 360; tilt = Math.Max(-88, Math.Min(60, tilt - (e.Y - from.Y) * 0.35f)); } else if (hold == 2) middle = Math.Max(-2, Math.Min(tall * 1.5f, middle + (e.Y - from.Y) * far * 0.0016f)); from = e.Location; base.OnMouseMove(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { far = Math.Max(0.8f, Math.Min(Math.Max(tall, wide) * 4, far * (e.Delta > 0 ? 0.88f : 1.14f))); }

        public void Step(float dt) { time += dt; if (model != null) Move(); }

        void Scene(Canvas c, int w, int h)
        {
            eye.Yaw = turn; eye.Pitch = tilt; eye.Wide = 36; float need = (float)w / h < 1 ? far * h / w : far; eye.Orbit(x0, middle, z0, need); c.Begin(w, h, eye, 0x2b3a6b, 0x141828); if (model == null) return;
            foreach (Shape s in model.Shapes) if (s.Visible) c.Draw(s, 0, 0); if (eye.Y > 0.1f) { float r = Math.Max(0.8f, wide * 0.55f); float[] p = shadow.Place; for (int i = 0; i < 4; i++) { p[i * 3] = x0 + (i == 0 || i == 3 ? -r : r); p[i * 3 + 1] = 0.01f; p[i * 3 + 2] = z0 + (i < 2 ? -r : r); } c.Draw(shadow, 1, 0); } foreach (Shape s in model.Shapes) if (s.Visible) c.Draw(s, 1, 0);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 20 || Height < 20) return; if (gl != null) { Scene(gl, Width, Height); if (Message != "") gl.Flat().Text(Message, font, Skin.Dim, new RectangleF(0, 0, Width, Height), 0, 1, zoom); gl.Show(); return; }
            Scene(canvas, Width, Height); e.Graphics.DrawImageUnscaled(canvas.End(), 0, 0); if (Message != "") Theme.Write(e.Graphics, Message, new RectangleF(0, 0, Width, Height), Theme.Em(font), Skin.Light, 1, 1, true);
        }
        /// <summary>A photo, for the picture of the mod.</summary>
        public Bitmap Photo(int size) { var c = new Canvas { Fine = 2 }; Scene(c, size, size); return new Bitmap(c.End()); }
        /// <summary>The character alone, on nothing. Drawn on black, then on white: what differs is what can be seen through.</summary>
        public Bitmap Portrait(int size, bool face)
        {
            float t = time; string slot = Slot; time = 0; Slot = "Idle"; Move(); float low = float.MaxValue, high = float.MinValue, x1 = float.MaxValue, x2 = float.MinValue; foreach (Shape s in model.Shapes) if (s.Visible && s.Place != null && s.Parts.Any(p => p.Key.Mix < 2)) for (int i = 0; i < s.Place.Length; i += 3) { low = Math.Min(low, s.Place[i + 1]); high = Math.Max(high, s.Place[i + 1]); x1 = Math.Min(x1, s.Place[i]); x2 = Math.Max(x2, s.Place[i]); }
            if (low > high) { low = 0; high = 4; x1 = -1; x2 = 1; } float all = Math.Max(high - low, x2 - x1) * 1.08f, part = face ? all * 0.6f : all, at = face ? high - part * 0.46f : (low + high) / 2; var look = new Eye { Yaw = 0, Pitch = -5, Wide = 30 }; look.Orbit((x1 + x2) / 2, at, 0, part / 2 / (float)Math.Tan(15 * Math.PI / 180) + (x2 - x1) / 4);
            Func<int, byte[]> draw = back => { var c = new Canvas { Fine = 2 }; c.Begin(size, size, look, back, back); foreach (Shape s in model.Shapes) if (s.Visible) c.Draw(s, 0, 0); foreach (Shape s in model.Shapes) if (s.Visible) c.Draw(s, 1, 0); using (var b = new Bitmap(c.End())) return Skins.Raw(b); };
            byte[] black = draw(0), white = draw(0xffffff); var o = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb); for (int i = 0; i < black.Length; i += 4) { int a = 255 - Math.Max(0, Math.Min(255, (white[i] - black[i] + white[i + 1] - black[i + 1] + white[i + 2] - black[i + 2]) / 3)); for (int k = 0; k < 3; k++) black[i + k] = a == 0 ? (byte)0 : (byte)Math.Min(255, black[i + k] * 255 / a); black[i + 3] = (byte)a; }
            var d = o.LockBits(new Rectangle(0, 0, size, size), System.Drawing.Imaging.ImageLockMode.WriteOnly, o.PixelFormat); for (int y = 0; y < size; y++) System.Runtime.InteropServices.Marshal.Copy(black, y * size * 4, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), size * 4); o.UnlockBits(d); time = t; Slot = slot; Move(); return o;
        }
        public void Forget(Paint p) { if (gl != null) gl.Forget(p); }
    }

    class Skins : Sheet
    {
        class Row { public string Name; public int W, H; public string Use; public bool Changed; public override string ToString() { return (Changed ? "* " : "") + Name + "   " + W + " x " + H + (Use == "_SpecTex" ? "  (shine)" : Use == "_BumpMap" ? "  (relief)" : ""); } }
        class Change { public byte[] Png; public string From; public DateTime Seen; }       // From: the file on this PC, read again when it is saved

        readonly float zoom; readonly string[] files; readonly ListBox people, pictures; readonly Turntable view; readonly PictureBox shown; readonly FlatButton export, all, import, undo, apple; readonly Entry title, author; readonly Label status; readonly Timer timer = new Timer { Interval = 15 }; readonly Stopwatch watch = Stopwatch.StartNew();
        readonly Dictionary<string, Dictionary<string, Change>> changes = new Dictionary<string, Dictionary<string, Change>>(StringComparer.OrdinalIgnoreCase); Game game; Someone now; double last, check; int turn; readonly object reading = new object(); bool filling;

        public Skins(float zoom, string[] files)
        {
            this.zoom = zoom; this.files = files; Font = new Font("Arial", 9.75f);
            people = List(24, 26, 200, 406); apple = Push("GRAPHICS: ANDROID", 24, 438, 200, 34, Skin.Gray, delegate { Settings.Open(this); }); Say("Character", 24, 4, 200, 20, Skin.Soft); view = new Turntable(zoom) { Message = "Loading..." }; Put(view, 236, 26, 410, 446); Say("Drag: turn     Wheel: closer     Right button: up and down", 236, 4, 410, 20, Skin.Soft);
            Say("Textures", 660, 4, 200, 20, Skin.Soft); pictures = List(660, 26, 286, 100); shown = new PictureBox { BackColor = Skin.Field, SizeMode = PictureBoxSizeMode.Zoom }; Put(shown, 660, 134, 286, 250);
            export = Push("EXPORT...", 660, 392, 139, 36, Skin.Blue, delegate { Export(); }); import = Push("IMPORT...", 807, 392, 139, 36, Skin.Blue, delegate { Import(); }); all = Push("EXPORT ALL...", 660, 436, 139, 36, Skin.Gray, delegate { ExportAll(); }); undo = Push("ORIGINAL", 807, 436, 139, 36, Skin.Gray, delegate { Undo(); });
            Say("Name of the mod", 24, 484, 200, 20, Skin.Soft); title = Box(24, 505, 200); title.Text = "MY TEXTURES"; title.MaxLength = 40; Say("Made by", 236, 484, 140, 20, Skin.Soft); author = Box(236, 505, 140); author.MaxLength = 40;
            status = Say("", 390, 494, 262, 56, Skin.Soft); Push("OPEN...", 660, 504, 84, 40, Skin.Gray, delegate { OpenZip(); }); Push("MAKE THE ZIP...", 752, 504, 194, 40, Skin.Blue, delegate { Save(); }).Font = new Font("Arial", 11f, FontStyle.Bold);
            people.SelectedIndexChanged += delegate { if (!filling) Load2(); }; pictures.SelectedIndexChanged += delegate { if (!filling) Show2(); }; timer.Tick += delegate { if (Alive && (watch.Elapsed.TotalSeconds - last > 0.03 || !Pulse.Works)) Frame(); };
            Pulse.Add(this, () => Alive, Frame); Buttons();
            Stretch = new Stretch(this, new Size(Z(970), Z(580)), (r, w, h) => { if (r.Top >= Z(480)) r.Y += h; else if (r.Top >= Z(390)) r.Y += h; else if (r.Height > Z(200)) r.Height += h; if (r.Left >= Z(655)) r.X += w; else if (r.Left >= Z(230) && r.Width > Z(200)) r.Width += w; return r; }); Start();
        }
        protected override void Dispose(bool all2) { if (all2) { Pulse.Remove(this); timer.Stop(); lock (reading) if (game != null) { game.Dispose(); game = null; } } base.Dispose(all2); }

        public readonly Stretch Stretch;
        bool Alive { get { Form f = FindForm(); return Visible && f != null && f.WindowState != FormWindowState.Minimized && !(Form.ActiveForm is Arena); } }
        int Z(int v) { return (int)(v * zoom); }
        void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }
        Label Say(string text, int x, int y, int w, int h, Color color) { var l = new Lettering { Text = text, ForeColor = color, UseMnemonic = false }; Put(l, x, y, w, h); return l; }
        ListBox List(int x, int y, int w, int h) { var l = new Rows { IntegralHeight = false }; Put(l, x, y, w, h); return l; }
        Entry Box(int x, int y, int w) { var t = new Entry {  }; Put(t, x, y, w, 25); return t; }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, EventHandler click) { var b = new FlatButton(text, color); b.Click += click; Put(b, x, y, w, h); return b; }
        void Tell(string text, Color c) { Clicks.Said(text); status.Text = text; status.ForeColor = c; }
        void Later(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }

        // --- The characters --------------------------------------------------------------------------

        void Start()
        {
            HandleCreated += delegate
            {
                if (game != null) return; timer.Start();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    var found = new List<Someone>(); string wrong = null; bool fine = false;
                    try
                    {
                        lock (reading)
                        {
                            game = new Game(files); fine = game.Fine; var known = Maker.People.ToDictionary(p => p.File.ToLowerInvariant());
                            foreach (string n in game.Names) { Match m = Regex.Match(n, @"^assets/AssetBundles/battlemode/characters/(\w+)\.slq$", RegexOptions.IgnoreCase); if (!m.Success) continue; Someone p; string f = m.Groups[1].Value.ToLowerInvariant(); if (!known.TryGetValue(f, out p)) p = new Someone { File = f, Name = f }; else p = new Someone { File = p.File, Name = p.Name == "" ? p.File : p.Name, Mine = p.Mine }; found.Add(p); }
                            foreach (var g in found.GroupBy(p => p.Name).Where(g => g.Count() > 1).ToList()) foreach (Someone p in g) p.Name += " (" + p.File + ")";
                        }
                    }
                    catch (Exception e) { wrong = e.Message; }
                    Later(delegate
                    {
                        if (fine) apple.Text = "GRAPHICS: IPAD";
                        if (wrong != null || found.Count == 0) { view.Message = ""; Tell("The game could not be read: " + (wrong ?? "no character in it"), Skin.Red); return; }
                        foreach (Someone p in found.OrderBy(p => p.Mine ? 0 : 1).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)) people.Items.Add(p); people.SelectedIndex = 0;
                    });
                });
            };
        }

        void Load2()
        {
            var p = people.SelectedItem as Someone; if (p == null || p == now) return; now = p; int me = ++turn; if (view.Model != null) foreach (Look3D l in Looks(view.Model)) view.Forget(l.Paint); view.Message = "Loading..."; view.Model = null; pictures.Items.Clear(); Picture(null); Buttons();
            ThreadPool.QueueUserWorkItem(delegate
            {
                Model m = null; string wrong = null; lock (reading) { if (me != turn || game == null) return; try { m = Model.Read(game.Character(p.File), p.File, true); } catch (Exception e) { wrong = e.Message; } }
                Later(delegate
                {
                    if (me != turn) return; if (wrong != null) { view.Message = ""; Tell(p.Name + " could not be read: " + wrong, Skin.Red); return; }
                    foreach (Look3D l in Looks(m)) Dress(l); view.Model = m; view.Message = ""; Fill(null); if (m.Clips.ContainsKey("Idle")) Tell("", Skin.Soft); else Tell("The game has no waiting movement for " + p.Name + ": it stays still here.", Skin.Soft);
                });
            });
        }
        static IEnumerable<Look3D> Looks(Model m) { return m.Shapes.SelectMany(s => s.Parts).Select(p => p.Key).Distinct(); }
        Dictionary<string, Change> Mine { get { Dictionary<string, Change> d; return now != null && changes.TryGetValue(now.File, out d) ? d : null; } }
        Change Of(string picture) { Change c; return picture != null && Mine != null && Mine.TryGetValue(Clean(picture), out c) ? c : null; }

        // Puts on the model the picture that was brought in, or that of the game
        void Dress(Look3D l)
        {
            if (l.Picture == null) return; Change c = Of(l.Picture); if (l.Paint != l.First) view.Forget(l.Paint);
            if (c == null) l.Paint = l.First; else using (Bitmap b = Read(c.Png)) l.Paint = BattlecastMaker.Paint.From(ToBits(b), l.Tint[0], l.Tint[1], l.Tint[2], l.Tint[3]);
        }

        void Fill(string pick)
        {
            filling = true; pictures.Items.Clear(); Model m = view.Model; if (m != null) foreach (var p in m.Pictures.OrderBy(p => m.Uses[p.Key] == "_MainTex" ? 0 : 1).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase)) { var r = new Row { Name = p.Key, Use = m.Uses[p.Key], W = (int)p.Value.Read()["m_Width"], H = (int)p.Value.Read()["m_Height"] }; Change c = Of(p.Key); if (c != null) { r.Changed = true; r.W = BigEndian(c.Png, 16); r.H = BigEndian(c.Png, 20); } pictures.Items.Add(r); if (p.Key == pick) pictures.SelectedIndex = pictures.Items.Count - 1; }
            if (pictures.SelectedIndex < 0 && pictures.Items.Count > 0) pictures.SelectedIndex = 0;
            for (int i = 0; i < people.Items.Count; i++) { var p = (Someone)people.Items[i]; bool has = changes.ContainsKey(p.File) && changes[p.File].Count > 0; if (has != p.Changed) { p.Changed = has; people.Items[i] = p; } } if (now != null) people.SelectedItem = now;
            filling = false; Show2();
        }
        static int BigEndian(byte[] b, int p) { return b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]; }         // the size, in the first lines of a PNG

        Row Chosen { get { return pictures.SelectedItem as Row; } }
        void Show2() { Row r = Chosen; if (r == null || view.Model == null) Picture(null); else { Change c = Of(r.Name); try { Picture(c != null ? Read(c.Png) : Original(r.Name, false)); } catch (Exception e) { Picture(null); Tell(e.Message, Skin.Red); } } Buttons(); }
        void Picture(Bitmap b) { Image old = shown.Image; shown.Image = b; if (old != null) old.Dispose(); }
        void Buttons() { bool on = Chosen != null; export.Enabled = import.Enabled = all.Enabled = on; undo.Enabled = on && Of(Chosen.Name) != null; }

        void Frame()
        {
            double t = watch.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.1, t - last); last = t; view.Step(dt); view.Invalidate(); view.Update();
            if (t < check) return; check = t + 1; Dictionary<string, Change> d = Mine; if (d == null || view.Model == null) return;
            foreach (var c in d.ToList()) { if (c.Value.From == null) continue; DateTime when; try { when = File.GetLastWriteTimeUtc(c.Value.From); if (when == c.Value.Seen || !File.Exists(c.Value.From) || (DateTime.UtcNow - when).TotalSeconds < 0.5) continue; string name = view.Model.Pictures.Keys.First(k => Clean(k) == c.Key); Bring(name, c.Value.From); Tell(Path.GetFileName(c.Value.From) + " was saved: read again.", Skin.Green); } catch (IOException) { } catch (Exception e) { c.Value.Seen = File.GetLastWriteTimeUtc(c.Value.From); Tell(e.Message, Skin.Red); } }
        }

        // --- Pictures --------------------------------------------------------------------------------

        /// <summary>The same rule in the mod: letters, digits, space . _ -</summary>
        static string Clean(string s) { return Regex.Replace(s, "[^A-Za-z0-9 ._-]", "_"); }
        static Bitmap Read(byte[] png) { using (var m = new MemoryStream(png)) using (var i = Image.FromStream(m)) return Copy(i, i.Width, i.Height); }

        static Bitmap Copy(Image i, int w, int h)
        {
            var b = new Bitmap(w, h, PixelFormat.Format32bppArgb); var s = i as Bitmap;
            if (s != null && w == i.Width && h == i.Height) { BitmapData x = s.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb), y = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); var line = new byte[w * 4]; for (int k = 0; k < h; k++) { Marshal.Copy(new IntPtr(x.Scan0.ToInt64() + (long)k * x.Stride), line, 0, line.Length); Marshal.Copy(line, 0, new IntPtr(y.Scan0.ToInt64() + (long)k * y.Stride), line.Length); } s.UnlockBits(x); b.UnlockBits(y); return b; }        // to the bit, even where it is transparent
            using (Graphics g = Graphics.FromImage(b)) using (var a = new ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); g.CompositingMode = CompositingMode.SourceCopy; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(i, new Rectangle(0, 0, w, h), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, a); } return b;
        }
        internal static byte[] Raw(Bitmap b) { BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var r = new byte[b.Width * b.Height * 4]; for (int y = 0; y < b.Height; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), r, y * b.Width * 4, b.Width * 4); b.UnlockBits(d); return r; }
        internal static Bits ToBits(Bitmap b) { byte[] r = Raw(b); var o = new Bits { W = b.Width, H = b.Height, Data = new byte[r.Length] }; for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) { int p = (y * b.Width + x) * 4, q = ((b.Height - 1 - y) * b.Width + x) * 4; o.Data[q] = r[p + 2]; o.Data[q + 1] = r[p + 1]; o.Data[q + 2] = r[p]; o.Data[q + 3] = r[p + 3]; } return o; }

        /// <summary>The picture of the game. Its transparency often holds something else (the shine): it is only kept where it is one.</summary>
        Bitmap Original(string name, bool always) { bool clear = always || Looks(view.Model).Any(l => l.Picture == name && (l.Mix != 0 || l.Cut)); return Bits.Read(view.Model.Pictures[name]).Bitmap(clear); }

        void Bring(string name, string path)
        {
            byte[] file = File.ReadAllBytes(path); DateTime seen = File.GetLastWriteTimeUtc(path); Bitmap b; try { b = Read(file); } catch (ArgumentException) { throw new InvalidDataException("This picture cannot be read. Use a PNG."); }
            using (b)
            {
                int w = Power(b.Width), h = Power(b.Height); Bitmap sized = w == b.Width && h == b.Height ? Copy(b, w, h) : Copy(b, w, h);
                using (sized)
                {
                    // no transparency in the new picture: that of the game stays, since it can hold the shine
                    byte[] r = Raw(sized); bool solid = true; for (int i = 3; i < r.Length && solid; i += 4) solid = r[i] == 255;
                    if (solid) using (Bitmap o = Original(name, true)) using (Bitmap a = Copy(o, w, h)) { byte[] q = Raw(a); bool useful = false; for (int i = 3; i < q.Length && !useful; i += 4) useful = q[i] != 255; if (useful) { for (int i = 3; i < r.Length; i += 4) r[i] = q[i]; BitmapData d = sized.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); for (int y = 0; y < h; y++) Marshal.Copy(r, y * w * 4, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w * 4); sized.UnlockBits(d); } }
                    Dictionary<string, Change> mine; if (!changes.TryGetValue(now.File, out mine)) changes[now.File] = mine = new Dictionary<string, Change>(StringComparer.OrdinalIgnoreCase); mine[Clean(name)] = new Change { Png = Maker.Png(sized), From = path, Seen = seen };
                }
            }
            foreach (Look3D l in Looks(view.Model)) if (l.Picture == name) Dress(l); Fill(name);
        }
        // Phones want 256, 512, 1024...: the nearest one, never smaller, up to 4096
        static int Power(int v) { int p = 4; while (p < v && p < 4096) p *= 2; return p; }

        // --- Buttons ---------------------------------------------------------------------------------

        void Export()
        {
            Row r = Chosen; using (var d = new SaveFileDialog { Filter = "Picture|*.png", FileName = Clean(r.Name) + ".png" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Write(r.Name, d.FileName); Tell("Done. Change it, then IMPORT it.", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } }
        }
        void Write(string name, string path) { Change c = Of(name); using (Bitmap b = c != null ? Read(c.Png) : Original(name, false)) b.Save(path, ImageFormat.Png); }
        void ExportAll()
        {
            using (var d = new FolderBrowserDialog { Description = "Where to put the textures of " + now.Name }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { string to = Path.Combine(d.SelectedPath, Clean(now.File)); Directory.CreateDirectory(to); foreach (string n in view.Model.Pictures.Keys) Write(n, Path.Combine(to, Clean(n) + ".png")); Tell(view.Model.Pictures.Count + " textures in the folder " + Clean(now.File) + ".", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } }
        }
        void Import()
        {
            Row r = Chosen; using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp|All files|*.*" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Bring(r.Name, d.FileName); Tell("Done. If you save this file again, it changes here too.", Skin.Green); } catch (Exception e) { Tell(e.Message, Skin.Red); } }
        }
        void Undo() { Row r = Chosen; Mine.Remove(Clean(r.Name)); if (Mine.Count == 0) changes.Remove(now.File); foreach (Look3D l in Looks(view.Model)) if (l.Picture == r.Name) Dress(l); Fill(r.Name); Tell("", Skin.Soft); }

        const string Place = "battlemode/textures/";
        void Save()
        {
            var all = changes.Where(c => c.Value.Count > 0).ToList(); if (all.Count == 0) { Tell("Nothing is changed yet: IMPORT a texture first.", Skin.Red); return; } string name = Maker.Line(title.Text); if (name == "") { Tell("Give the mod a name.", Skin.Red); return; }
            using (var d = new SaveFileDialog { Filter = "Mod|*.zip", FileName = Clean(name).Trim().Replace(' ', '_') + ".zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Pack2(d.FileName, name); Tell("Done: " + Path.GetFileName(d.FileName) + ". It holds code, so turn it on in MODS. Needs BattleREcast 1.18.", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } }
        }
        internal void Pack2(string path, string name)
        {
            var all = changes.Where(c => c.Value.Count > 0).ToList(); string who = string.Join(", ", all.Select(c => { var p = people.Items.Cast<Someone>().FirstOrDefault(x => string.Equals(x.File, c.Key, StringComparison.OrdinalIgnoreCase)); return p == null ? c.Key : p.Name; }).ToArray()), temp = path + ".tmp";
            using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Maker.Put(z, "mod.txt", Encoding.UTF8.GetBytes("name=" + name + "\nauthor=" + Maker.Line(author.Text) + "\nversion=1.0\nabout=New textures: " + who + "\n")); if (view.Model != null) using (Bitmap b = view.Photo(512)) Maker.Put(z, "mod.png", Maker.Png(b));
                foreach (var c in all) foreach (var t in c.Value) Maker.Put(z, Place + c.Key.ToLowerInvariant() + "/" + t.Key + ".png", t.Value.Png);
                using (Stream s = Maker.Resource("skins.dll")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "code/skins.dll", b); }
            }
            if (File.Exists(path)) File.Delete(path); File.Move(temp, path);
        }
        void OpenZip()
        {
            using (var d = new OpenFileDialog { Filter = "Mod|*.zip" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var read = new Dictionary<string, Dictionary<string, Change>>(StringComparer.OrdinalIgnoreCase); string words = "";
                    using (ZipArchive z = ZipFile.OpenRead(d.FileName)) foreach (ZipArchiveEntry e in z.Entries) { Func<byte[]> all = () => { using (Stream s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }; if (e.FullName == "mod.txt") words = Encoding.UTF8.GetString(all()); Match k = Regex.Match(e.FullName, "^" + Place + @"([^/]+)/([^/]+)\.png$", RegexOptions.IgnoreCase); if (!k.Success) continue; Dictionary<string, Change> t; if (!read.TryGetValue(k.Groups[1].Value, out t)) read[k.Groups[1].Value] = t = new Dictionary<string, Change>(StringComparer.OrdinalIgnoreCase); t[k.Groups[2].Value] = new Change { Png = all() }; }
                    if (read.Count == 0) throw new InvalidDataException("This .zip holds no texture made here."); changes.Clear(); foreach (var r in read) changes[r.Key] = r.Value;
                    Func<string, string> word = k => { Match m = Regex.Match(words, "^" + k + "=(.*)$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : ""; }; title.Text = word("name"); author.Text = word("author");
                    Someone first = people.Items.Cast<Someone>().FirstOrDefault(p => read.ContainsKey(p.File)); if (view.Model != null) { foreach (Look3D l in Looks(view.Model)) Dress(l); Fill(null); } if (first != null) people.SelectedItem = first; Tell("Opened.", Skin.Green);
                }
                catch (Exception e) { Tell(e.Message, Skin.Red); }
            }
        }
    }
}
