using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace BattlecastMaker
{
    /// <summary>The fight, and the card at the bottom: drag it onto a Skylander. Drag beside the card to turn, wheel to come closer.</summary>
    class Screen3D : Control
    {
        Canvas canvas = new Canvas(); GlCanvas gl; readonly OverPaper paper = new OverPaper(); public readonly Eye Eye = new Eye(); public Duel Duel; public Model Stage; public string Message = ""; public readonly List<Effect> Effects = new List<Effect>();
        public float Turn, Tilt, Far, Middle; Point from; bool turning, holding, over; Point hand; PointF grip; double slow = 20; readonly Shape shadow, ring; public float Zoom = 1; public float Seconds; float shaking, strength; readonly Random luck = new Random();
        readonly Font small, big, huge; Bitmap card; public string[] Drop; public Action<string> Play = delegate { };

        public Screen3D(float zoom)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Zoom = zoom; Front();
            small = new Font("Arial", 9f, FontStyle.Bold); big = new Font("Arial", 12f, FontStyle.Bold); huge = new Font("Arial", 24f, FontStyle.Bold);
            shadow = Flat(0, 0, 0, d => d >= 1 ? 0 : 150 * Math.Min(1, (1 - d) * 2)); ring = Flat(255, 214, 90, d => d > 1 ? 0 : d > 0.86 ? 255 : 40 + 60 * d);
        }
        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20; return c; } }          // a window that keeps its own drawing surface, for OpenGL
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); gl = GlCanvas.For(this); if (gl != null) canvas = gl; else { SetStyle(ControlStyles.Opaque, false); SetStyle(ControlStyles.OptimizedDoubleBuffer, true); } }
        protected override void OnHandleDestroyed(EventArgs e) { if (gl != null) { gl.Dispose(); gl = null; canvas = new Canvas(); } base.OnHandleDestroyed(e); }
        internal void Use(GlCanvas c) { gl = c; canvas = c; }

        internal static Shape Flat(byte r, byte g, byte u, Func<double, double> clear)
        {
            var b = new Bits { W = 64, H = 64, Data = new byte[16384] }; for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { double d = Math.Sqrt((x - 31.5) * (x - 31.5) + (y - 31.5) * (y - 31.5)) / 31; int o = (y * 64 + x) * 4; b.Data[o] = r; b.Data[o + 1] = g; b.Data[o + 2] = u; b.Data[o + 3] = (byte)clear(d); }
            var s = new Solid { Count = 4 }; s.Channel[3] = new float[] { 0, 0, 1, 0, 1, 1, 0, 1 }; s.Parts[3] = 2; var h = new Shape { Mesh = s, Visible = true, Place = new float[12], Normal = new float[] { 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0 } };
            h.Parts.Add(new KeyValuePair<Look3D, int[]>(new Look3D { Paint = BattlecastMaker.Paint.From(b), Mix = 1, BothSides = true, Lit = false }, new[] { 0, 1, 2, 0, 2, 3 })); return h;
        }

        public string Card { get { return gl != null ? gl.Card : "no graphics card"; } } public int Images;
        public void Front() { Turn = 0; Tilt = -11; Far = 15.5f; Middle = 1.5f; }
        public Bitmap Hand { set { if (card != null) { if (gl != null) gl.Forget(card); card.Dispose(); } card = value; Invalidate(); } }
        public void Shake(float time, float how) { shaking = time; strength = how; }

        // --- The card in the hand -------------------------------------------------------------------

        RectangleF Rest { get { float h = Math.Min(240 * Zoom, Height * 0.36f), w = h * card.Width / card.Height; bool up = over && !holding; return new RectangleF((Width - w) / 2, Height - h * (up ? 0.99f : 0.8f), w, h); } }
        int Under(Point m)
        {
            int best = -1; float least = 170 * Zoom; for (int i = 0; i < 2; i++) { Fighter f = Duel.Two[i]; PointF p; if (!canvas.Project(f.Place.D, 1.8f, f.Place.L, out p)) continue; float dx = m.X - p.X, dy = (m.Y - p.Y) * 0.8f, d = (float)Math.Sqrt(dx * dx + dy * dy); if (d < least) { least = d; best = i; } } return best;
        }
        // Drop[2]: E an enemy, P one of mine, K knocked out and mine
        int Good(Point m) { if (Drop == null || Duel == null) return -1; int i = Under(m), want = Drop[2] == "E" ? 1 : 0; if (Drop[0] == "me") return m.Y < Height * 0.72f ? 0 : -1; return i == want ? i : -1; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus(); from = hand = e.Location; if (e.Button == MouseButtons.Left && card != null && Duel != null && Message == "" && Rest.Contains(e.Location)) { RectangleF r = Rest; grip = new PointF((e.X - r.X) / r.Width, (e.Y - r.Y) / r.Height); holding = true; } else turning = true; Invalidate(); base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            turning = false; if (holding) { holding = false; over = false; if (Good(e.Location) >= 0) Play(null); else if (Under(e.Location) >= 0 && e.Y < Height * 0.72f) Play("This card goes on " + (Drop == null ? "a Skylander" : Drop[5]) + "."); Invalidate(); } base.OnMouseUp(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            hand = e.Location; if (turning) { Turn = (Turn + (e.X - from.X) * 0.35f) % 360; Tilt = Math.Max(-85, Math.Min(4, Tilt - (e.Y - from.Y) * 0.25f)); from = e.Location; }
            bool was = over; over = card != null && Rest.Contains(e.Location); if (over != was) Cursor = over || holding ? Cursors.Hand : Cursors.Default; base.OnMouseMove(e);        // no drawing here: a mouse can move 1000 times a second
        }
        protected override void OnMouseWheel(MouseEventArgs e) { Far = Math.Max(4, Math.Min(26, Far * (e.Delta > 0 ? 0.9f : 1.11f))); }

        // --- The picture ----------------------------------------------------------------------------

        public void Look(float dt)
        {
            float x = 0, y = 0; if (shaking > 0) { shaking -= dt; x = (float)(luck.NextDouble() * 2 - 1) * strength; y = (float)(luck.NextDouble() * 2 - 1) * strength; }
            Eye.Yaw = Turn; Eye.Pitch = Tilt; Eye.Wide = 40; Eye.Orbit(x, Middle + y, 3.3f, Far); if (Eye.Y < 0.3f) Eye.Y = 0.3f;
        }

        void Scene(int w, int h)
        {
            Duel d = Duel; canvas.Begin(w, h, Eye, 0x24356b, 0x0d101e); float open = Far - 2;
            if (Stage != null) Draw(Stage, 0, open); foreach (Fighter f in d.Two) Draw(f.Body, 0); foreach (Effect e in Effects) e.Solid(canvas, Seconds);
            foreach (Fighter f in d.Two) Shade(f); if (Stage != null) Draw(Stage, 1, open);
            int good = holding ? Good(hand) : -1; if (good >= 0) { Fighter f = d.Two[good]; Lay(ring, f.Place.D, f.Place.L, 2.3f, 0.1f); }
            foreach (Fighter f in d.Two) Draw(f.Body, 1); var clear = new List<KeyValuePair<double, Action>>(); foreach (Effect e in Effects) e.Clear(canvas, Seconds, clear); foreach (var c in clear.OrderBy(c => c.Key)) c.Value();
        }
        void Hud(Over o)
        {
            Bars(o, Duel); if (card == null) return; RectangleF r = Rest; if (holding) { float k = Good(hand) >= 0 ? 0.62f : 0.8f; r = new RectangleF(hand.X - grip.X * r.Width * k, hand.Y - grip.Y * r.Height * k, r.Width * k, r.Height * k); } o.Picture(card, r, 1);
        }

        /// <summary>By the processor, on paper.</summary>
        public void Render(Graphics g, int w, int h)
        {
            if (gl != null) { Scene(w, h); Hud(gl.Flat()); using (Bitmap b = gl.Read()) g.DrawImageUnscaled(b, 0, 0); return; }
            int k = canvas.Part; Scene((w + k - 1) / k, (h + k - 1) / k); Bitmap all = canvas.End(); if (k == 1) { g.DrawImageUnscaled(all, 0, 0); return; }
            InterpolationMode before = g.InterpolationMode; g.InterpolationMode = InterpolationMode.Bilinear; g.DrawImage(all, 0, 0, w, h); g.InterpolationMode = before;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; if (Width < 20 || Height < 20) return;
            if (Duel == null || Message != "") { if (gl != null) { Eye.Ready(); canvas.Begin(Width, Height, Eye, 0x0d101e, 0x0d101e); gl.Flat().Text(Message, big, Skin.Dim, new RectangleF(0, 0, Width, Height), 0, 1, Zoom); gl.Show(); return; } g.Clear(Skin.Field); Theme.Write(g, Message, new RectangleF(0, 0, Width, Height), Theme.Em(big), Skin.Light, 1, 1, true); return; }
            Images++; Look(0); if (gl != null) { Scene(Width, Height); Hud(gl.Flat()); gl.Show(); return; }
            var clock = Stopwatch.StartNew(); Render(g, Width, Height); slow += (clock.Elapsed.TotalMilliseconds - slow) * 0.15;                  // without a graphics card: smooth first, fine edges when the PC has time for them
            if (slow > 30 && canvas.Part < 3) { if (canvas.Fine == 2) canvas.Fine = 1; else canvas.Part++; slow = 15; } else if (slow < 5) { if (canvas.Part > 1) canvas.Part--; else canvas.Fine = 2; slow = 15; }
            g.InterpolationMode = InterpolationMode.Bilinear; paper.G = g; Hud(paper);
        }
        void Draw(Model m, int pass, float open = 0) { foreach (Shape s in m.Shapes) if (s.Visible) canvas.Draw(s, pass, Seconds, open); }

        void Lay(Shape s, float x, float z, float r, float y) { float[] p = s.Place; for (int i = 0; i < 4; i++) { p[i * 3] = x + (i == 0 || i == 3 ? -r : r); p[i * 3 + 1] = y; p[i * 3 + 2] = z + (i < 2 ? -r : r); } canvas.Draw(s, 1, 0); }
        void Shade(Fighter f)
        {
            float x = 0, z = 0; int n = 0; Shape s = f.Body.Shapes.OrderByDescending(q => q.Mesh.Count).First(); if (s.Place == null) return; for (int i = 0; i < s.Mesh.Count; i += 8) { x += s.Place[i * 3]; z += s.Place[i * 3 + 2]; n++; } Lay(shadow, x / n, z / n, 1.9f, 0.06f);
        }

        void Bars(Over o, Duel d)
        {
            float w = Math.Min(320 * Zoom, Width * 0.4f), h = 18 * Zoom, y = 34 * Zoom;
            for (int i = 0; i < 2; i++)
            {
                Fighter f = d.Two[i]; float x = i == 0 ? 16 * Zoom : Width - 16 * Zoom - w, part = f.Max > 0 ? Math.Min(1, (float)f.Health / f.Max) : 0; int side = i == 0 ? -1 : 1; o.Text(f.Hero.Name + (f.Rank > 0 ? "   RANK " + (f.Rank + 1) : ""), big, Color.White, new RectangleF(x, y - 27 * Zoom, w, 26 * Zoom), side, 1, Zoom);
                o.Box(new RectangleF(x, y, w, h), Color.FromArgb(190, 13, 16, 30)); if (part > 0) o.Box(new RectangleF(i == 0 ? x : x + w * (1 - part), y, w * part, h), part > 0.3f ? Skin.Leaf : Skin.Rose);
                o.Text(f.Out ? "KNOCKED OUT" : f.Health + " / " + f.Max, small, Color.White, new RectangleF(x, y, w, h), 0, 1, Zoom); if (f.Marks.Count > 0) o.Text(string.Join("  ", f.Marks.ToArray()), small, Skin.Sun, new RectangleF(x, y + h + 3 * Zoom, w, 20 * Zoom), side, 1, Zoom);
            }
            foreach (Floating n in d.Numbers)
            {
                PointF p; if (n.Who < 0) p = new PointF(Width / 2f, Height * 0.3f); else { Fighter f = d.Two[n.Who]; if (!canvas.Project(f.Place.D, 4.4f, f.Place.L, out p)) continue; }
                o.Text(n.Text, huge, n.Color, new RectangleF(p.X - 250 * Zoom, p.Y - n.Age * 40 * Zoom - 40 * Zoom, 500 * Zoom, 50 * Zoom), 0, Math.Max(0, Math.Min(1, (1.6f - n.Age) * 2)), Zoom);
            }
        }
    }

    /// <summary>The scenes move as soon as Windows has nothing else to ask, at the rhythm of the screen. Their timers only help when a menu or a message holds the program.</summary>
    static class Pulse
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Note { public IntPtr Window; public int Kind; public IntPtr A, B; public int Time, X, Y, More; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PeekMessage(out Note n, IntPtr w, int from, int to, int remove);
        class One { public object Who; public Func<bool> Ready; public Action Frame; } static readonly List<One> all = new List<One>(); public static readonly bool Works = Environment.OSVersion.Platform == PlatformID.Win32NT;
        public static void Add(object who, Func<bool> ready, Action frame) { if (all.Count == 0) Application.Idle += Turn; all.Add(new One { Who = who, Ready = ready, Frame = frame }); }
        public static void Remove(object who) { all.RemoveAll(o => o.Who == who); if (all.Count == 0) Application.Idle -= Turn; }
        static void Turn(object s, EventArgs e) { Note n; while (Works && !PeekMessage(out n, IntPtr.Zero, 0, 0, 0)) { var now = all.Where(o => o.Ready()).ToList(); if (now.Count == 0) return; var w = Stopwatch.StartNew(); foreach (One o in now) o.Frame(); if (w.ElapsedMilliseconds < 4) Thread.Sleep(1); } }
    }

    class Arena : Form
    {
        class Item { public Hero Hero; public override string ToString() { return Hero.Name; } }
        const string Place = "assets/AssetBundles/", Dojo = "scenes/tutorial_dojo.slq";
        readonly float zoom; readonly Func<Card> card; readonly Func<CardStudio.Card> drawing; readonly Screen3D screen; readonly ComboBox mine, other; readonly FlatButton reset, pace, mute, hit, end, swap; Effect worn; readonly Panel strip; readonly Mixer mixer = new Mixer(); Banks banks; Stage3D stage; Model dojo;
        readonly Timer timer = new Timer { Interval = 10 }; readonly Stopwatch watch = Stopwatch.StartNew(); double last; bool loading, closed, looked; int turn, speed; string shown = ""; double check, count; Game game; readonly object reading = new object(), hearing = new object(); readonly string[] files;

        public Arena(Func<Card> card, Func<CardStudio.Card> drawing, string[] files)
        {
            this.card = card; this.drawing = drawing; this.files = files; AutoScaleMode = AutoScaleMode.None; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) zoom = g.DpiX / 96f;
            Text = "CastMaker - Test"; Font = new Font("Arial", 9.75f); BackColor = Skin.Night; StartPosition = FormStartPosition.CenterScreen; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            Rectangle room = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea; ClientSize = new Size(Math.Min(room.Width - 40, Z(1120)), Math.Min(room.Height - 60, Z(700))); MinimumSize = new Size(Z(1010), Z(480));
            strip = new Plank { Dock = DockStyle.Bottom, Height = Z(44) }; screen = new Screen3D(zoom) { Dock = DockStyle.Fill, Message = "Loading..." }; Controls.Add(screen); Controls.Add(strip);
            mine = List(); other = List(); hit = Push("ATTACK", delegate { Move2(d => d.Attack(card())); }); end = Push("END TURN", delegate { Move2(d => d.EndTurn(card())); }); swap = Push("SWAP", delegate { Move2(d => d.Swap(card())); }); hit.BackColor = end.BackColor = swap.BackColor = Skin.Blue; reset = Push("RESET", delegate { Reset(); }); pace = Push("SPEED: NORMAL", delegate { speed = (speed + 1) % 4; pace.Text = "SPEED: " + new[] { "NORMAL", "1/2", "1/4", "PAUSE" }[speed]; mixer.Speed = Pace; }); mute = Push("SOUND: ON", delegate { mixer.Volume = mixer.Volume > 0 ? 0 : 0.7f; mute.Text = mixer.Volume > 0 ? "SOUND: ON" : "SOUND: OFF"; });
            strip.Resize += delegate { Place2(); }; Place2(); foreach (Hero h in Maker.Fighters) { mine.Items.Add(new Item { Hero = h }); other.Items.Add(new Item { Hero = h }); }
            mine.SelectedIndexChanged += delegate { Load2(); }; other.SelectedIndexChanged += delegate { Load2(); }; screen.Play = Play;
            Pulse.Add(this, () => timer.Enabled && WindowState != FormWindowState.Minimized, Frame); timer.Tick += delegate { if (watch.Elapsed.TotalSeconds - last > 0.03 || !Pulse.Works) Frame(); }; Load += delegate { Start(); }; FormClosed += delegate { closed = true; Pulse.Remove(this); timer.Stop(); mixer.Dispose(); ThreadPool.QueueUserWorkItem(delegate { lock (reading) if (game != null) { game.Dispose(); game = null; } }); };
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k) { return Full.Key(this, k) || base.ProcessCmdKey(ref m, k); }
        float Pace { get { return new[] { 1f, 0.5f, 0.25f, 0f }[speed]; } }
        int Z(int v) { return (int)(v * zoom); }
        FlatButton Push(string text, EventHandler click) { var b = new FlatButton(text, Skin.Gray) { Font = new Font("Arial", 8.25f, FontStyle.Bold) }; b.Click += click; strip.Controls.Add(b); return b; }
        ComboBox List() { var c = new Drop { MaxDropDownItems = 20 }; c.MouseWheel += delegate(object s, MouseEventArgs e) { if (!c.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; }; strip.Controls.Add(c); return c; }
        void Place2() { int w = strip.ClientSize.Width, x = w / 2; mine.SetBounds(Z(10), Z(8), Z(170), Z(26)); other.SetBounds(w - Z(180), Z(8), Z(170), Z(26)); int at = x - Z(308); foreach (var b in new[] { new KeyValuePair<FlatButton, int>(hit, 84), new KeyValuePair<FlatButton, int>(end, 96), new KeyValuePair<FlatButton, int>(swap, 76), new KeyValuePair<FlatButton, int>(reset, 90), new KeyValuePair<FlatButton, int>(pace, 130), new KeyValuePair<FlatButton, int>(mute, 110) }) { b.Key.SetBounds(at, Z(7), Z(b.Value), Z(27)); at += Z(b.Value + 6); } }

        void Move2(Action<Duel> what) { Duel d = screen.Duel; if (d == null || loading || d.Busy) return; if (d.Two[0].Out || d.Two[1].Out) { Reset(); if (d.Two[0].Out) return; } mixer.EndLoops(); what(d); }

        // The object of the gear: like BuffUIEquipment in the game, it grows in front of the camera, waits, then goes to its owner and stays there.
        // The camera of the game sees wider (60 degrees): the object is put further here, to look as big.
        void Wear()
        {
            if (worn != null) worn.Over = true; worn = null; Look l = Maker.LookOf(card()); if (l == null || stage.Effects == null) return; Prefab p; try { p = stage.Effects.Gear(l.Thing); } catch (Exception) { return; } if (p == null) return;
            Card now = card(); Func<Matrix> socket = now.Relic ? (() => Matrix.Turn(-60, -4f, 0, 0.85f)) : screen.Duel.Two[Maker.GroupOf(now) == "enemy" ? 1 : 0].Joint("VFX_Socket_Equipment");      /* Relic_Hero: where the scene of the game puts it */ Effect e = null; Func<float, float> soft = t => { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }; Turn eyes = Turn.None; Vec from = new Vec();
            e = new Effect(p, stage, () =>
            {
                float t = e == null ? 0 : e.Age, size = 0.1f + 0.9f * soft(soft(soft(soft(t)))), k = soft(soft(soft(t - 2.4f)));
                if (t < 2.4f) { Eye y = screen.Eye; float deep = 3.5f * 0.57735f / (float)Math.Tan(y.Wide * Math.PI / 360); from = new Vec(y.X + y.FX * deep - y.UX * 0.5f, y.Y + y.FY * deep - y.UY * 0.5f, y.Z + y.FZ * deep - y.UZ * 0.5f); eyes = Turn.Look(new Vec(y.FX, y.FY, y.FZ)); }
                Matrix j = socket(); Vec at = from + (new Vec(j.D, j.H, j.L) - from) * k; Turn q = eyes; if (q.W < 0) q = new Turn(-q.X, -q.Y, -q.Z, -q.W); float a = 1 - k; return Matrix.Of(at.X, at.Y, at.Z, q.X * a, q.Y * a - (now.Relic ? k * 0.5f : 0), q.Z * a, q.W * a + k * (now.Relic ? 0.866f : 1), size, size, size);
            }) { Keep = true };
            worn = e; fresh.Add(e);
        }
        static Hero Of(ComboBox c) { return c.SelectedItem == null ? null : ((Item)c.SelectedItem).Hero; }
        static void Pick(ComboBox c, Hero h) { for (int i = 0; i < c.Items.Count; i++) if (((Item)c.Items[i]).Hero == h) c.SelectedIndex = i; }

        void Start()
        {
            loading = true; Card c = card(); Hero me = Maker.Fighters.FirstOrDefault(h => h.Id == c.Hero) ?? Maker.Fighters.FirstOrDefault(h => h.Name == "Spyro") ?? Maker.Fighters[0]; Pick(mine, me); Pick(other, Maker.Fighters.FirstOrDefault(h => h.Name == "Eruptor" && h != me) ?? Maker.Fighters.First(h => h != me));
            ThreadPool.QueueUserWorkItem(delegate
            {
                string wrong = null;
                try
                {
                    lock (reading)
                    {
                        game = new Game(files); var where = new Dictionary<uint, string>(); foreach (string l in File.ReadAllLines(Extract.Sounds)) { int t = l.IndexOf('\t'); if (t > 0) where[uint.Parse(l.Substring(0, t))] = l.Substring(t + 1); }
                        banks = new Banks(n => game != null && game.Has(n) ? game.Read(n) : null, where); stage = new Stage3D { Eye = screen.Eye, Shake = (t, m) => screen.Shake(t, m), Add = e => fresh.Add(e) };
                        if (game.Has(Place + Dojo)) { dojo = Model.Read(Pack.Scene(game.Read(Place + Dojo)), null); dojo.Set(dojo.Rest, Matrix.One); foreach (Shape h in dojo.Shapes) h.Still = true; }
                        if (game.Has(Place + "battlemode/vfx.sab")) stage.Effects = new Effects(game.Bundle("battlemode/vfx.sab"));
                    }
                }
                catch (Exception e) { wrong = e.Message; }
                Later(delegate { if (wrong != null) { screen.Message = "The game could not be opened: " + wrong; screen.Invalidate(); return; } mixer.Start(); loading = false; Load2(); });
            });
        }
        readonly List<Effect> fresh = new List<Effect>();
        void Later(Action a) { try { if (!closed) BeginInvoke((Action)delegate { if (!closed) a(); }); } catch (InvalidOperationException) { } }

        readonly Dictionary<string, Model> ready = new Dictionary<string, Model>();
        Model Get(string side, Hero h) { string key = side + h.File; Model m; if (ready.TryGetValue(key, out m)) return m; m = Model.Read(game.Character(h.File), h.File); if (ready.Count > 5) ready.Clear(); return ready[key] = m; }

        // The models are read in another thread; only the last choice counts
        void Load2()
        {
            Hero a = Of(mine), b = Of(other); if (loading || a == null || b == null) return; int me = ++turn; timer.Stop(); screen.Message = "Loading..."; screen.Invalidate(); mixer.Clear();
            ThreadPool.QueueUserWorkItem(delegate
            {
                Model x = null, y = null; string wrong = null;
                lock (reading) { if (me != turn || game == null) return; string now = a.Name; try { x = Get("1", a); now = b.Name; y = Get("2", b); lock (hearing) foreach (Hero h in new[] { a, b }) { banks.Need(h.Bank); banks.Need(h.Voice); } } catch (Exception e) { wrong = now + " could not be read: " + e.Message; } }
                Later(delegate
                {
                    if (me != turn) return; if (wrong != null) { screen.Message = wrong; screen.Invalidate(); return; }
                    var d = new Duel(new Fighter(x, a, Matrix.Turn(180, -4.75f, 0, 4f)), new Fighter(y, b, Matrix.Turn(0, 4.512f, 0, 4f))); d.Show = Show2; d.Sound = Sound; d.Wear = Wear;
                    screen.Duel = d; screen.Stage = dojo; screen.Message = ""; shown = ""; check = 0; Reset(); last = watch.Elapsed.TotalSeconds; timer.Start();
                });
            });
        }

        void Frame() { Tick(); screen.Update(); }

        void Tick()
        {
            double now = watch.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.1, now - last); last = now; if (WindowState == FormWindowState.Minimized || screen.Duel == null) return; if (now > check) { check = now + 0.3; Card c = card(); string sheet = Maker.Sheet(c, "x") + (c.Picture == null ? 0 : c.Picture.GetHashCode()); if (sheet != shown) { shown = sheet; NewCard(c); } }
            Advance(dt * Pace); screen.Invalidate(); if (now > count) { Text = "CastMaker - Test   " + (int)Math.Round(screen.Images / Math.Max(0.1, now - count + 1)) + " fps   " + screen.Card; screen.Images = 0; count = now + 1; }
        }
        void Advance(float dt)
        {
            screen.Seconds += dt; screen.Look(dt); screen.Duel.Step(dt); foreach (Fighter f in screen.Duel.Two) f.Show();
            foreach (Effect e in screen.Effects) e.Step(dt); for (int k = 0; k < fresh.Count && k < 200; k++) { fresh[k].Step(0.001f); screen.Effects.Add(fresh[k]); } fresh.Clear(); screen.Effects.RemoveAll(e => e.Over);
        }

        // The card changed in the other window: its picture, and what it will need
        void NewCard(Card c)
        {
            screen.Drop = Maker.DropOf(c); CardStudio.Card d = drawing(); string mine2 = shown; float size = Math.Max(1, Math.Min(240 * zoom, screen.Height * 0.36f)) / CardStudio.Painter.FullH; if (c.On == "ko" != screen.Duel.Two[0].Out && !screen.Duel.Busy) Reset(); warm = false; List<object> actions = Maker.Actions(c); Hero a = Of(mine), b = Of(other);
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap p = null; try { p = CardStudio.Painter.Make(d, size); } catch (Exception) { } Later(delegate { if (mine2 == shown && p != null) screen.Hand = p; });
                Look thing = Maker.LookOf(c); if (c.Gear && thing != null && stage.Effects != null) try { stage.Effects.Gear(thing.Thing); } catch (Exception) { }
                foreach (Dictionary<string, object> m in actions.Cast<object>().Concat(a.Attack.Cast<object>()).Concat(b.Attack.Cast<object>())) { var g = m["Args"] as Dictionary<string, object>; if (g == null) continue; string kind = (string)m["Action"]; try { if (kind == "PlaySFX") lock (hearing) banks.Play(Duel.Get(g, "Name"), Duel.Get(g, "Target") == "ActivePlayerCharacter" ? a.Sound : b.Sound); else if (kind.EndsWith("VFX") && stage.Effects != null) stage.Effects.Warm(Duel.Get(g, "VfxName")); } catch (Exception) { } }
                Later(delegate { if (mine2 != shown) return; warm = true; if (waiting) { waiting = false; Play(null); } });
            });
        }

        bool warm, waiting;
        void Play(string wrong)
        {
            if (wrong == null && !warm) { waiting = true; return; }          // its effects are still being read
            Card c = card(); Duel d = screen.Duel; wrong = wrong ?? Maker.Check(c); if (wrong == null && c.Hero != "" && Of(mine).Id != c.Hero) wrong = "Only for " + Maker.Fighters.First(h => h.Id == c.Hero).Name; if (wrong != null) { d.Numbers.Add(new Floating { Who = -1, Text = wrong, Color = Skin.Rose }); return; }
            if (d.Two[1].Out || d.Two[0].Out != (c.On == "ko")) Reset(); mixer.EndLoops(); d.Play(c, Maker.Actions(c));
        }
        void Reset() { mixer.Clear(); screen.Effects.Clear(); fresh.Clear(); screen.Duel.Reset(card().On == "ko"); }

        void Sound(string name, int who, float loud)
        {
float number = screen.Duel.Two[who].Hero.Sound; ThreadPool.QueueUserWorkItem(delegate { try { List<Banks.Part> p; lock (hearing) p = banks.Play(name, number); foreach (Banks.Part x in p) x.Volume *= loud; mixer.Add(p, name); } catch (Exception) { } });
        }

        // Where an effect starts and where it goes: like BattleModeUtil.sPlayVFX and VFXController in the game
        void Show2(Dictionary<string, object> a, int from, int to)
        {
            if (stage.Effects == null) return; Prefab p; try { p = stage.Effects.Get(Duel.Get(a, "VfxName")); } catch (Exception) { return; } if (p == null) return;
            Func<string, float> n = k => { float f; return float.TryParse(Duel.Get(a, k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) ? f : 0; };
            Fighter source = screen.Duel.Two[from], target = screen.Duel.Two[to]; Func<Matrix> joint = source.Joint(Duel.Get(a, "SocketName")); var e = new Effect(p, stage, joint); Matrix j = joint(); Vec foe = new Vec(screen.Duel.Two[1 - to].Place.D, 2, 4f); e.Aim = () => foe;
            Vec start = new Vec(j.D + n("offX"), j.H + n("offY"), j.L + n("offZ")), end = new Vec(target.Place.D + n("endOffX"), n("endOffY"), target.Place.L + n("endOffZ")); float time = Duel.Get(a, "Duration") == "" ? 1 : Math.Max(0.05f, n("Duration")), pull = 9.81f * (Duel.Get(a, "heightScale") == "" ? 1 : n("heightScale"));
            switch (Duel.Get(a, "Trajectory").ToLowerInvariant())
            {
                case "spot": e.At = end; break;
                case "straightfromsky": { Eye y = screen.Eye; float deep = (end.X - y.X) * y.FX + (end.Y - y.Y) * y.FY + (end.Z - y.Z) * y.FZ, up = deep * (float)Math.Tan(y.Wide * Math.PI / 360); Vec top = new Vec(y.X + y.FX * deep + y.UX * up, y.Y + y.FY * deep + y.UY * up, y.Z + y.FZ * deep + y.UZ * up); e.Path = t => top + (end - top) * Math.Min(1, t / time); } break;
                case "straightfromto": e.Path = t => start + (end - start) * Math.Min(1, t / time); break;
                case "projectile": case "fountain": e.Path = t => { t = Math.Min(t, time); Vec v = start + (end - start) * (t / time); return new Vec(v.X, v.Y + pull * t * (time - t) / 2, v.Z); }; break;
                case "centroid": e.At = new Vec(target.Place.D + n("offX"), 0.9f + p.Rest.Local[1] + n("offY"), target.Place.L + n("offZ")); break;       // the game takes the middle of the team; here the team is one Skylander
                case "centerstage": e.At = new Vec(n("offX"), n("offY"), 3.3f + n("offZ")); break;
            }
            fresh.Add(e);
        }

        /// <summary>For the tests: the scene, moment by moment, without a window.</summary>
        internal void Film(float seconds, float step, Action<Bitmap, int> frame, int w, int h) { for (int i = 0; i * step < seconds; i++) { Advance(step); using (var b = new Bitmap(w, h)) { using (Graphics g = Graphics.FromImage(b)) screen.Render(g, w, h); frame(b, i); } } }
    }
}
