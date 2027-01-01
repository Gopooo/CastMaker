using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Windows.Forms;

[assembly: AssemblyTitle("CastMaker")]
[assembly: AssemblyProduct("CastMaker")]
[assembly: AssemblyDescription("Makes your own cards for Skylanders Battlecast, as a .zip for the Mods menu of BattleREcast")]
[assembly: AssemblyVersion("2.9.1.0")]
[assembly: AssemblyFileVersion("2.9.1.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.6.1", FrameworkDisplayName = ".NET Framework 4.6.1")]

namespace BattlecastMaker
{
    // The card, drawn by Frames.cs
    class Preview : Control
    {
        public Bitmap Real;
        public Preview() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.Behind(g, this);
            if (Real == null) return;
            float k = Math.Min((float)Width / Real.Width, (float)Height / Real.Height);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (Math.Abs(k - 1) < 0.02f) g.DrawImageUnscaled(Real, (Width - Real.Width) / 2, 0); else g.DrawImage(Real, (Width - Real.Width * k) / 2, 0, Real.Width * k, Real.Height * k);
        }
    }

    class Bar : Control
    {
        double value;
        public Bar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true); }
        public double Value { set { this.value = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { Theme.Behind(e.Graphics, this); Theme.Gauge(e.Graphics, ClientRectangle, value); }
    }

    // First start: the player's own copy of the game gives the frames, the fonts and the spells.
    class Setup : Board
    {
        readonly float zoom; readonly Entry apk, obb; readonly Label state; readonly Bar bar; readonly FlatButton go; bool busy;

        public Setup()
        {
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) zoom = g.DpiX / 96f;
            Text = "CastMaker"; Font = new Font("Arial", 9.75f); BackColor = Skin.Back; ForeColor = Skin.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            Say("Your game", 24, 16, 400, 34, Skin.Text, new Font("Arial", 18f, FontStyle.Bold));
            Say("CastMaker holds nothing of the game. It takes the frames of the cards, the fonts and the spells from your own copy, once. They stay on this PC.", 26, 54, 560, 42, Skin.Soft, Font);
            apk = Row("The Battlecast.apk made by Battlecast Builder", 108, "Battlecast.apk|*.apk|All files|*.*");
            obb = Row("The OBB, only if your Battlecast.apk was built without it", 168, "Game data|*.obb|All files|*.*");
            state = Say("", 24, 236, 562, 40, Skin.Soft, Font);
            bar = new Bar { Left = 24, Top = 278, Width = 562, Height = 16 }; Controls.Add(bar);
            go = new FlatButton("START", Skin.Blue) { Left = 24, Top = 302, Width = 562, Height = 42, Font = new Font("Arial", 11f, FontStyle.Bold), Enabled = false };
            go.Click += delegate { Start(); }; Controls.Add(go);
            string[] last = Extract.GameFiles; if (last.Length > 0) apk.Text = last[0]; if (last.Length > 1) obb.Text = last[1]; go.Enabled = File.Exists(apk.Text);
            apk.TextChanged += delegate { go.Enabled = File.Exists(apk.Text) && !busy; }; ClientSize = new Size(634, 392); foreach (Control c in Controls) c.Location = new Point(c.Left + 12, c.Top + 14);
            if (zoom != 1f) { ClientSize = new Size((int)(634 * zoom), (int)(392 * zoom)); foreach (Control c in Controls) c.SetBounds((int)(c.Left * zoom), (int)(c.Top * zoom), (int)(c.Width * zoom), (int)(c.Height * zoom)); }
            FormClosing += delegate(object s, FormClosingEventArgs e) { if (busy) e.Cancel = true; };
        }

        Label Say(string text, int x, int y, int w, int h, Color color, Font font) { var l = new Lettering { Text = text, Left = x, Top = y, Width = w, Height = h, ForeColor = color, Font = font }; Controls.Add(l); return l; }

        Entry Row(string name, int y, string filter)
        {
            Say(name, 24, y, 562, 20, Skin.Soft, Font);
            var t = new Entry { Left = 24, Top = y + 22, Width = 450 }; Controls.Add(t);
            var b = new FlatButton("Browse...", Skin.Gray) { Left = 484, Top = y + 21, Width = 102, Height = 27 }; Controls.Add(b);
            b.Click += delegate { if (busy) return; using (var d = new OpenFileDialog { Filter = filter }) if (d.ShowDialog(this) == DialogResult.OK) t.Text = d.FileName; };
            return t;
        }

        void Start()
        {
            string[] paths = { apk.Text, File.Exists(obb.Text) ? obb.Text : null };
            busy = true; go.Enabled = false; state.ForeColor = Skin.Soft;
            new System.Threading.Thread(delegate()
            {
                string wrong = null;
                try { Extract.Run(paths, (p, t) => BeginInvoke((Action)delegate { bar.Value = p; state.Text = t; })); }
                catch (BattlecastBuilder.BuildException e) { wrong = e.Message; }
                catch (UnauthorizedAccessException) { wrong = "This file cannot be opened. Close the programs that use it."; }
                catch (IOException e) { wrong = e.Message; }
                catch (OutOfMemoryException) { wrong = "Not enough memory. Close other programs and try again."; }
                catch (Exception e) { wrong = "This game could not be read: " + e.Message; }
                BeginInvoke((Action)delegate
                {
                    busy = false;
                    if (wrong == null) { DialogResult = DialogResult.OK; return; }
                    state.Text = wrong; state.ForeColor = Skin.Red; bar.Value = 0; go.Enabled = true;
                });
            }) { IsBackground = true }.Start();
        }
    }

    /// <summary>Which game is used: its files, and the graphics of Android or of the iPad.</summary>
    class Settings : Board
    {
        readonly Entry file; readonly Tick android, ipad; readonly Lettering says; readonly bool inside, before;

        public static void Open(Control from) { using (var s = new Settings()) s.ShowDialog(from); }

        Settings()
        {
            float zoom = Theme.Px; Func<int, int> Z = v => (int)(v * zoom); Text = "CastMaker - Settings"; Font = new Font("Arial", 9.75f); ClientSize = new Size(Z(560), Z(404)); FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            Action<Control, int, int, int, int> put = (c, x, y, w, h) => { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }; Func<string, int, int, int, int, Color, Lettering> say = (t, x, y, w, h, c) => { var l = new Lettering { Text = t, ForeColor = c }; put(l, x, y, w, h); return l; }; Func<string, int, int, int, int, Color, Action, FlatButton> push = (t, x, y, w, h, c, a) => { var b = new FlatButton(t, c); b.Click += delegate { a(); }; put(b, x, y, w, h); return b; };
            string[] game = Extract.GameFiles; try { using (var g = new Game(game)) inside = g.Fine; } catch (Exception) { } before = inside || Extract.Apple && File.Exists(Extract.AppleFile);
            say("GRAPHICS", 32, 28, 230, 22, Skin.Gold); android = new Tick { Text = "Android", Font = new Font("Arial", 11f), Checked = !before }; put(android, 32, 54, 230, 26); say("The usual ones.", 62, 80, 200, 20, Skin.Soft); ipad = new Tick { Text = "iPad", Font = new Font("Arial", 11f), Checked = before }; put(ipad, 32, 106, 480, 26); say("Larger textures, and the real Kaos.", 62, 132, 460, 20, Skin.Soft);
            say("The iPad version (.ipa)", 62, 160, 300, 20, Skin.Soft); file = new Entry { Text = inside ? "Already in your APK" : Extract.AppleFile, ReadOnly = true }; put(file, 62, 181, 344, 26); push("BROWSE...", 414, 179, 112, 30, Skin.Gray, Browse).Enabled = !inside;
            say("YOUR GAME", 32, 224, 300, 22, Skin.Gold); var own = new Entry { Text = game.Length > 0 ? game[0] : "Not found any more", ReadOnly = true }; put(own, 32, 249, 374, 26); push("CHANGE...", 414, 247, 112, 30, Skin.Gray, () => { if (Theme.Ask(this, Lost)) Again("game"); });
            says = say("", 32, 286, 496, 40, Skin.Red); push("CLOSE", 32, 332, 130, 42, Skin.Gray, Close); push("SAVE AND START AGAIN", 270, 332, 256, 42, Skin.Blue, Save).Font = new Font("Arial", 11f, FontStyle.Bold);
            say("SOUND", 300, 28, 226, 22, Skin.Gold); var music = new Tick { Text = "Music of the Dojo", Font = new Font("Arial", 11f), Checked = Music.On }; put(music, 300, 54, 226, 26); music.CheckedChanged += delegate { Music.On = music.Checked; }; var clicks = new Tick { Text = "Sounds of the menus", Font = new Font("Arial", 11f), Checked = Clicks.On }; put(clicks, 300, 84, 226, 26); clicks.CheckedChanged += delegate { Clicks.On = clicks.Checked; Clicks.Play(Clicks.Tap); };
            android.AutoCheck = ipad.AutoCheck = false; android.Click += delegate { Pick(false); }; ipad.Click += delegate { Pick(true); if (!File.Exists(file.Text) && !inside) Browse(); };
        }
        const string Lost = "CastMaker starts again. What you did not save on any page is lost. Go on?";
        void Pick(bool apple) { ipad.Checked = apple; android.Checked = !apple; says.Text = !apple && inside ? "The Android graphics are not in this APK: it was made with the iPad version. Choose another game with CHANGE: the original XAPK, or an APK made without the iPad version." : ""; }
        void Browse()
        {
            using (var d = new OpenFileDialog { Filter = "The iPad version|*.ipa|All files|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return; bool good; try { using (var g = new Game(d.FileName)) good = g.Fine; } catch (Exception) { good = false; }
                if (good) { file.Text = d.FileName; Pick(true); } else says.Text = "This is not the iPad version of the game, or its characters are not inside.";
            }
        }
        void Save()
        {
            if (ipad.Checked && !inside && !File.Exists(file.Text)) { says.Text = "Choose the .ipa file first."; return; } if (android.Checked && inside) { Pick(false); return; }
            if (!inside && ipad.Checked == before && file.Text == Extract.AppleFile || inside && ipad.Checked) { Close(); return; }
            if (!Theme.Ask(this, Lost)) return; Extract.SetApple(ipad.Checked, inside ? Extract.AppleFile : file.Text); Again("");
        }
        static void Again(string how) { System.Diagnostics.Process.Start(Application.ExecutablePath, how); Environment.Exit(0); }
    }

    class Window : Board
    {
        class Choice { public string Id, Name; public override string ToString() { return Name; } }

        readonly float zoom; protected override int Top2 { get { return (int)(95 * Big); } } protected override float Big { get { return zoom * Math.Min(ClientSize.Width / (Wide * zoom), ClientSize.Height / (High * zoom)); } } const int Wide = 1010, High = 684, Above = 95;
        Card card = new Card();
        bool filling;
        string file;
        readonly Entry title, author, words;
        readonly ComboBox element, rarity, hero, drop, look, kind, target, chance, gift, type, trigger;
        readonly Count cost, amount, life;
        readonly ListBox steps;
        readonly CheckBox own;
        readonly Label amountName, targetName, giftName, status, triggerName, chanceName, lookName, dropName, lifeName;
        readonly FlatButton up, down, remove;
        readonly Preview preview;
        readonly Timer wait = new Timer { Interval = 60 };
        int turn;

        public Window()
        {
            Maker.Load();
            CardStudio.Data.Open(new MemoryStream(File.ReadAllBytes(Extract.Frames)));
            wait.Tick += delegate { wait.Stop(); Draw(); };
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) zoom = g.DpiX / 96f;
            Text = "CastMaker"; Font = new Font("Arial", 9.75f); BackColor = Skin.Back; ForeColor = Skin.Text;
            FormBorderStyle = FormBorderStyle.Sizable; StartPosition = FormStartPosition.CenterScreen; KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            Controls.Add(new Sign { Text = "CASTMAKER", Left = 36, Top = 3, Width = 330, Height = 40, Font = new Font("Arial", 20f, FontStyle.Bold) });

            const int A = 24, W = 270, B = 318, V = 330;
            int y = 88;
            Head("1.  THE CARD", A, y);
            y += 26; title = Box("Name", A, ref y, W); title.MaxLength = 28;
            author = Box("Made by", A, ref y, W); author.MaxLength = 40;
            element = List("Element", A, y, 130); cost = Number("Gems", A + 140, y, 60, 0, 10); y += 52;
            rarity = List("Rarity", A, y, 130); type = List("Type", A + 140, y, 130); y += 52;
            hero = List("Usable by", A, y, W); y += 52;
            drop = List("Dropped on", A, y, W, out dropName); life = Number("Health of the relic", A, y, 130, 10, 250, out lifeName); life.Increment = 10; y += 58;
            var browse = Push("CHOOSE A PICTURE...", A, y, 170, 32, Skin.Gray, delegate { ChoosePicture(); });
            Push("REMOVE", A + 178, y, 92, 32, Skin.Gray, delegate { card.Picture = null; Show2(); }); y += 48;
            Say("Square is best: the middle is kept.", A, y - 10, W, 20, Skin.Soft, Font);

            y = 88;
            Head("2.  WHAT IT DOES, IN THIS ORDER", B, y); y += 26;
            steps = new Rows { Left = B, Top = y, Width = V, Height = 128, HorizontalScrollbar = true };
            Controls.Add(steps); y += 136;
            Push("ADD AN EFFECT", B, y, 130, 30, Skin.Blue, delegate { AddStep(); });
            up = Push("UP", B + 138, y, 48, 30, Skin.Gray, delegate { Move2(-1); });
            down = Push("DOWN", B + 192, y, 58, 30, Skin.Gray, delegate { Move2(1); });
            remove = Push("DELETE", B + 256, y, 74, 30, Skin.Gray, delegate { RemoveStep(); }); y += 42;
            kind = List("Effect", B, y, V); kind.MaxDropDownItems = 20; y += 52;
            target = List("On", B, y, 200, out targetName); gift = List("Element of the card", B, y, 200, out giftName); amount = Number("Amount", B + 210, y, 120, 0, 500, out amountName); y += 52;
            chance = List("Luck", B, y, 120, out chanceName); trigger = List("When", B + 130, y, 200, out triggerName); y += 60;
            Head("3.  HOW IT LOOKS", B, y); y += 26;
            look = List("Animation and sounds copied from this card", B, y, V, out lookName); look.MaxDropDownItems = 25; y += 52;

            const int C = 676, P = 270;
            preview = new Preview { Left = C - 12, Top = 84, Width = P + 24, Height = 404 };
            Controls.Add(preview);
            own = new Tick { Text = "Write the text myself", Left = C, Top = 496, Width = P, Height = 24, ForeColor = Skin.Text };
            Controls.Add(own);
            words = new Entry { Left = C, Top = 522, Width = P, Height = 62, Multiline = true, MaxLength = 200 };
            Controls.Add(words);

            fresh = Push("NEW", A, 604, 70, 40, Skin.Gray, delegate { if (into != null) { if (Theme.Ask(this, "Go back without keeping what you changed on this card?")) Leave(false); return; } if (Sure()) { card = new Card { Author = card.Author }; file = null; card.Steps.Add(new Step()); Fill(); } });
            other = Push("OPEN...", A + 78, 604, 84, 40, Skin.Gray, delegate { OpenFile(); });
            status = Say("", 200, 596, 308, 56, Skin.Soft, Font);
            Push("TEST IN 3D", B + V - 130, 604, 130, 40, Skin.Gray, delegate { Test(); }).Font = new Font("Arial", 10f, FontStyle.Bold); status.TextAlign = ContentAlignment.MiddleLeft;
            Push("PNG...", C, 604, 70, 40, Skin.Gray, delegate { SavePng(); });
            make = Push("MAKE THE ZIP...", C + 78, 604, P - 78, 40, Skin.Blue, delegate { if (into != null) Leave(true); else Save(); }); make.Font = new Font("Arial", 11f, FontStyle.Bold);

            full = Push("FULL SCREEN", 860, 8, 122, 30, Skin.Gray, delegate { Turn(); });
            Push("SETTINGS", 744, 8, 110, 30, Skin.Gray, delegate { Settings.Open(this); });
            string[] names = { "CARDS", "TEXTURES", "STATS", "SOUNDS", "MUSIC", "REALMS", "CHARACTERS" }; int[] pages = { 0, 1, 2, 4, 6, 3, 5 }, wide = { 108, 140, 104, 122, 104, 122, 188 };
            for (int i = 0, x = 61; i < 7; x += wide[i++]) { int n = pages[i]; Tab t = tabs[n] = new Tab(names[i]) { Left = x, Top = 45, Width = wide[i] - 4, Height = 46, On = n == 0, Font = new Font("Arial", 12.5f, FontStyle.Bold) }; t.Click += delegate { Page(n); }; Controls.Add(t); }
            type.Items.Add(new Choice { Id = "spell", Name = "Spell" }); type.Items.Add(new Choice { Id = "gear", Name = "Gear" }); type.Items.Add(new Choice { Id = "relic", Name = "Relic" });
            foreach (string e in Maker.Elements) { element.Items.Add(new Choice { Id = e, Name = e == "NONE" ? "None" : Nice(e) }); if (e != "NONE") gift.Items.Add(new Choice { Id = e, Name = Nice(e) }); }
            foreach (string r in Maker.Rarities) rarity.Items.Add(new Choice { Id = r, Name = Nice(r) });
            hero.Items.Add(new Choice { Id = "", Name = "Every Skylander" });
            foreach (string[] h in Maker.Heroes) hero.Items.Add(new Choice { Id = h[0], Name = h[1] });
            foreach (int n in new[] { 1, 2, 3, 4 }) chance.Items.Add(new Choice { Id = n.ToString(), Name = n == 1 ? "Always" : "1 chance in " + n });

            EventHandler edit = delegate { Read(); };
            title.TextChanged += edit; author.TextChanged += edit; words.TextChanged += edit; own.CheckedChanged += edit; cost.ValueChanged += edit;
            element.SelectedIndexChanged += edit; rarity.SelectedIndexChanged += edit; drop.SelectedIndexChanged += delegate { if (filling) return; if (card.Gear) { card.On = Id(drop); Maker.Suit(card); Fill(); } else Read(); }; life.ValueChanged += edit; look.SelectedIndexChanged += edit;
            hero.SelectedIndexChanged += delegate { if (!filling) { Read(); FillLooks(); Read(); } };
            steps.SelectedIndexChanged += delegate { if (!filling) FillStep(); };
            kind.SelectedIndexChanged += delegate { if (!filling) ChangeKind(); };
            type.SelectedIndexChanged += delegate { if (!filling && Type() != Id(type)) { Maker.Turn(card, Id(type)); Fill(); } };
            trigger.SelectedIndexChanged += delegate { ReadStep(); }; target.SelectedIndexChanged += delegate { ReadStep(); }; chance.SelectedIndexChanged += delegate { ReadStep(); }; gift.SelectedIndexChanged += delegate { ReadStep(); }; amount.ValueChanged += delegate { ReadStep(); };

            ClientSize = new Size(Wide, High); foreach (Control c in Controls) if (c.Top >= 80) c.Location = new Point(c.Left + 20, c.Top + Above - 80);
            Zoom(this); Rectangle desk = Screen.PrimaryScreen.WorkingArea; Size need = Size; float small = Math.Min(1, Math.Min((desk.Width - 8f) / need.Width, (desk.Height - 8f) / need.Height)); MinimumSize = new Size((int)(need.Width * small), (int)(need.Height * small)); int top = (int)(Above * zoom);
            // The title on the left, the tabs on the right, the page in the middle
            stretch = new Stretch(this, ClientSize, (r, w, h) => { if (r.Top >= top) r.Offset(w / 2, h / 2); else if (r.Top < 40 * zoom && r.Left > 700 * zoom) r.X += w; return r; });
            if (small < 1) HandleCreated += delegate { Size = MinimumSize; Fit(); }; ResizeBegin += delegate { dragged = Held = true; }; ResizeEnd += delegate { dragged = Held = false; if (ClientSize != fitted) { Fit(); Again(); } }; Resize += delegate { if (!dragged) Fit(); };
            card.Steps.Add(new Step());
            Fill();
            // Silent while something else is listened to: the page of the sounds, and the test in 3D
            Load += delegate { Music.Start(() => WindowState == FormWindowState.Minimized || voices != null && voices.Visible || musics != null && musics.Visible || arena != null && !arena.IsDisposed); Clicks.Start(); }; FormClosed += delegate { Music.Stop(); Clicks.Stop(); };
        }

        void Zoom(Control all)
        {
            if (zoom == 1f) return;
            ClientSize = new Size((int)(Wide * zoom), (int)(High * zoom));
            foreach (Control c in all.Controls) { int h = (int)(c.Height * zoom); c.SetBounds((int)(c.Left * zoom), (int)(c.Top * zoom), (int)(c.Width * zoom), h); }
        }

        static string Nice(string s) { return char.ToUpper(s[0]) + s.Substring(1).ToLower(); }

        // --- Building the window -------------------------------------------------------------------

        Label Say(string text, int x, int y, int w, int h, Color color, Font font)
        {
            var l = new Lettering { Text = text, Left = x, Top = y, Width = w, Height = h, ForeColor = color, Font = font };
            Controls.Add(l); return l;
        }
        void Head(string text, int x, int y) { Say(text, x, y, 285, 22, Skin.Gold, new Font("Arial", 9.75f, FontStyle.Bold)); }
        Entry Box(string name, int x, ref int y, int w)
        {
            Say(name, x, y, w, 20, Skin.Soft, Font);
            var t = new Entry { Left = x, Top = y + 20, Width = w };
            Controls.Add(t); y += 52; return t;
        }
        ComboBox List(string name, int x, int y, int w) { Label l; return List(name, x, y, w, out l); }
        ComboBox List(string name, int x, int y, int w, out Label l)
        {
            l = Say(name, x, y, w, 20, Skin.Soft, Font);
            var c = new Drop { Left = x, Top = y + 20, Width = w,  };
            c.MouseWheel += delegate(object s, MouseEventArgs e) { if (!c.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; };        // the wheel must not change a choice by accident
            Controls.Add(c); return c;
        }
        Count Number(string name, int x, int y, int w, int low, int high) { Label l; return Number(name, x, y, w, low, high, out l); }
        Count Number(string name, int x, int y, int w, int low, int high, out Label l)
        {
            l = Say(name, x, y, w, 20, Skin.Soft, Font);
            var n = new Count { Left = x, Top = y + 20, Width = w, Minimum = low, Maximum = high };
            Controls.Add(n); return n;
        }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, EventHandler click)
        {
            var b = new FlatButton(text, color) { Left = x, Top = y, Width = w, Height = h };
            b.Click += click; Controls.Add(b); return b;
        }

        // --- Card -> window --------------------------------------------------------------------------

        static void Pick(ComboBox c, string id)
        {
            for (int i = 0; i < c.Items.Count; i++) if (((Choice)c.Items[i]).Id == id) { c.SelectedIndex = i; return; }
            c.SelectedIndex = c.Items.Count > 0 ? 0 : -1;
        }
        static string Id(ComboBox c) { return c.SelectedItem == null ? "" : ((Choice)c.SelectedItem).Id; }

        string Type() { return Type(card); } static string Type(Card card) { return card.Relic ? "relic" : card.Gear ? "gear" : "spell"; }
        void Fill()
        {
            filling = true; drop.Items.Clear(); foreach (string[] d in Maker.Drops) if (!card.Gear || d[0] == "me" || d[0] == "enemy") drop.Items.Add(new Choice { Id = d[0], Name = d[1] });
            trigger.Items.Clear(); foreach (string[] t in Maker.TriggersFor(card)) trigger.Items.Add(new Choice { Id = t[0], Name = t[1] }); life.Value = Math.Max(life.Minimum, Math.Min(life.Maximum, card.Health)); life.Visible = lifeName.Visible = card.Relic; drop.Visible = dropName.Visible = !card.Relic;
            title.Text = card.Title; author.Text = card.Author; cost.Value = Math.Max(0, Math.Min(10, card.Cost)); own.Checked = card.OwnText; words.Text = card.Text;
            Pick(element, card.Element); Pick(rarity, card.Rarity); Pick(hero, card.Hero); Pick(drop, card.On); Pick(type, Type()); lookName.Text = card.Relic ? "Object, animation and sounds copied from this relic" : card.Gear ? "Object, animation and sounds copied from this gear" : "Animation and sounds copied from this card";
            kind.Items.Clear(); foreach (Kind k in Maker.KindsFor(card)) kind.Items.Add(new Choice { Id = k.Id, Name = k.Name + (k.Worn ? "  (always)" : "") });
            filling = false;
            FillLooks();
            FillSteps(card.Steps.Count > 0 ? 0 : -1);
        }

        // Animations made for one Skylander only work with this one
        void FillLooks()
        {
            bool before = filling; filling = true;
            look.Items.Clear();
            if (!card.Gear) look.Items.Add(new Choice { Id = "", Name = "None, a simple gesture" });
            foreach (Look l in Maker.LooksFor(card).Where(l => l.Who != "" && l.Who == card.Hero)) look.Items.Add(new Choice { Id = l.Name, Name = l.Name + "  (" + Maker.Heroes.First(h => h[0] == l.Who)[1] + ")" });
            foreach (Look l in Maker.LooksFor(card).Where(l => l.Who == "")) look.Items.Add(new Choice { Id = l.Name, Name = l.Name + (l.Element == "NONE" ? "" : "  (" + Nice(l.Element) + ")") });
            Pick(look, card.Look);
            card.Look = Id(look);
            filling = before;
        }

        string Line(Step s)
        {
            Kind k = Maker.KindOf(s.Kind);
            string t = k.Name;
            if (k.High > 0) t += ": " + s.Amount;
            if (k.Id == "card") t += ": " + Nice(s.Element);
            Target to = k.Who == "" || k.Who == "K" || k.Who == "C" ? null : Maker.Targets.First(x => x.Id == s.Target);
            if (to != null) t += "  >  " + (to.Id == Maker.GroupOf(card) ? "the one who wears it" : to.Name.ToLower());
            if (card.Gear && !k.Worn) t = Maker.TriggerOf(s, card)[1] + ":  " + t;
            if (s.Chance > 1) t += "  (1 in " + s.Chance + ")";
            return (Maker.Problem(s, card) != null ? "!  " : "") + t;
        }

        void FillSteps(int pick)
        {
            filling = true;
            steps.Items.Clear();
            foreach (Step s in card.Steps) steps.Items.Add(Line(s));
            steps.SelectedIndex = Math.Min(pick, steps.Items.Count - 1);
            filling = false;
            FillStep();
        }

        Step Current { get { return steps.SelectedIndex < 0 || steps.SelectedIndex >= card.Steps.Count ? null : card.Steps[steps.SelectedIndex]; } }

        void FillStep()
        {
            filling = true;
            Step s = Current;
            foreach (Control c in new Control[] { kind, target, amount, chance, gift, trigger, remove }) c.Enabled = s != null;
            up.Enabled = s != null && steps.SelectedIndex > 0; down.Enabled = s != null && steps.SelectedIndex < card.Steps.Count - 1;
            if (s != null)
            {
                Kind k = Maker.KindOf(s.Kind);
                Pick(kind, s.Kind);
                List<Target> can = Maker.TargetsFor(k, card);
                target.Items.Clear();
                foreach (Target t in can) target.Items.Add(new Choice { Id = t.Id, Name = t.Id == "chosen" ? "The one it is dropped on" : t.Id == Maker.GroupOf(card) ? "The one who wears it" : t.Name });
                if (can.Count > 0 && can.All(t => t.Id != s.Target)) s.Target = can[0].Id;
                Pick(target, s.Target);
                target.Visible = targetName.Visible = can.Count > 0;
                gift.Visible = giftName.Visible = k.Id == "card"; Pick(gift, s.Element); s.Element = Id(gift);
                amount.Visible = amountName.Visible = k.High > 0;
                if (k.High > 0) { s.Amount = Math.Max(k.Low, Math.Min(k.High, s.Amount)); amount.Minimum = 0; amount.Maximum = k.High; amount.Minimum = k.Low; amount.Increment = k.By; amount.Value = s.Amount; }
                Pick(chance, s.Chance.ToString()); Pick(trigger, s.Trigger); trigger.Visible = triggerName.Visible = card.Gear && !k.Worn; chance.Visible = chanceName.Visible = !k.Worn; if (k.Worn) s.Chance = 1;
                steps.Items[steps.SelectedIndex] = Line(s);
            }
            filling = false;
            Show2();
        }

        void Show2()
        {
            string auto = Maker.Sentence(card);
            filling = true;
            words.ReadOnly = !card.OwnText; 
            if (!card.OwnText && words.Text != auto) words.Text = auto;
            filling = false;
            wait.Stop(); wait.Start();
            string wrong = Maker.Check(card);
            Tell(wrong ?? (card.Steps.Any(s => Maker.KindOf(s.Kind).Code) ? "Ready. This card holds code: the game will ask before turning it on, and it needs BattleREcast 1.17 or newer." : card.Relic ? "Ready. A relic holds code: the game will ask before turning it on, and it needs BattleREcast 1.18." : "Ready."), wrong != null ? Skin.Red : Skin.Green);
        }

        // The sign at the top: of the Skylander, or of the element. High Noon Trigger Happy has that of Trigger Happy.
        static string Emblem(Card card)
        {
            if (card.Hero == "") return card.Element.ToLower();
            if (CardStudio.Data.Sprites.ContainsKey(card.Hero)) return card.Hero;
            string name = Maker.Heroes.First(h => h[0] == card.Hero)[1];
            string[] same = Maker.Heroes.FirstOrDefault(h => h[0] != card.Hero && name.EndsWith(h[1]) && CardStudio.Data.Sprites.ContainsKey(h[0]));
            return same != null ? same[0] : card.Element.ToLower();
        }

        CardStudio.Card Real() { return Drawing(card); }
        internal static CardStudio.Card Drawing(Card card)
        {
            using (var b = new Bitmap(new MemoryStream(card.Picture ?? Maker.Blank(card.Element))))
                return new CardStudio.Card
                {
                    Kind = Type(card), Health = card.Health, Element = card.Element.ToLower(), Emblem = Emblem(card), Own = card.Hero != "", Cost = card.Cost, Rarity = Nice(card.Rarity),
                    Name = card.Title.Trim().ToUpper(), Text = card.OwnText ? card.Text : Maker.Sentence(card), Label = Type(card).ToUpper(), Custom = CardStudio.Picture.From(b, true),
                };
        }

        // In another thread: the window stays quick while typing. Only the last drawing asked is shown.
        void Draw()
        {
            int mine = ++turn;
            CardStudio.Card c = Real();
            float size = Math.Min((float)preview.Width / CardStudio.Painter.FullW, (float)preview.Height / CardStudio.Painter.FullH);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap b;
                try { b = CardStudio.Painter.Make(c, size); } catch (Exception e) { string wrong = e.Message; try { BeginInvoke((Action)delegate { if (mine == turn) Tell("The card cannot be drawn: " + wrong, Skin.Red); }); } catch (InvalidOperationException) { } return; }
                try { BeginInvoke((Action)delegate { if (mine != turn) { b.Dispose(); return; } Bitmap old = preview.Real; preview.Real = b; preview.Invalidate(); if (old != null) old.Dispose(); }); }
                catch (InvalidOperationException) { }           // the window is closing
            });
        }

        // --- A card of a new character: it is made here, and goes back to the page of the characters --------------------------------

        readonly FlatButton fresh, other, make; Action<Card> into; Card kept; string keptFile, keptName;
        /// <summary>name: of the character. hero: the Skylander that it comes from, whose animations it can do.</summary>
        internal void MakeFor(Card c, string name, string from, Action<Card> done)
        {
            if (into == null) { kept = card; keptFile = file; } into = done; card = c; file = null; c.Hero = from; c.Gear = c.Relic = false; Rename(from, name); type.Enabled = hero.Enabled = other.Enabled = false; fresh.Text = "BACK"; make.Text = "KEEP THIS CARD"; Fill(); Page(0);
        }
        void Rename(string id, string name) { filling = true; for (int i = 0; i < hero.Items.Count; i++) { var q = (Choice)hero.Items[i]; if (q.Id != id) continue; keptName = q.Name; hero.Items[i] = new Choice { Id = id, Name = name }; } filling = false; }
        void Leave(bool keep)
        {
            string wrong = keep ? Maker.Check(card) : null; if (wrong != null) { Tell(wrong, Skin.Red); return; } Action<Card> done = into; Card made = card; into = null; Rename(made.Hero, keptName); type.Enabled = hero.Enabled = other.Enabled = true; fresh.Text = "NEW"; make.Text = "MAKE THE ZIP..."; card = kept; file = keptFile; Fill(); Page(5); done(keep ? made : null);
        }

        readonly Stretch stretch; bool dragged; Size fitted; readonly FlatButton full;
        void Fit()
        {
            if (WindowState == FormWindowState.Minimized || ClientSize == fitted) return; bool one = fitted.IsEmpty && ClientSize == new Size((int)(Wide * zoom), (int)(High * zoom)); fitted = ClientSize; if (one && skins == null && stats == null && realms == null && voices == null && heroes == null && musics == null) return;
            stretch.Apply(); Fit2(); Draw();
        }
        void Fit2()
        {
            float k = Math.Min(ClientSize.Width / (Wide * zoom), ClientSize.Height / (High * zoom)); int top = (int)(Above * zoom * k), side = (int)(20 * zoom * k); var page = new Rectangle(side, top, ClientSize.Width - 2 * side, ClientSize.Height - top - (int)(8 * zoom * k));
            if (skins != null) { skins.Bounds = page; skins.Stretch.Apply(); } if (stats != null) { stats.Bounds = page; stats.Stretch.Apply(); }
            if (realms != null) { realms.Bounds = page; realms.Stretch.Apply(); }
            if (voices != null) { voices.Bounds = page; voices.Stretch.Apply(); }
            if (heroes != null) { heroes.Bounds = page; heroes.Stretch.Apply(); }
            if (musics != null) { musics.Bounds = page; musics.Stretch.Apply(); }
        }
        void Turn() { Full.Turn(this); full.Text = Full.Is(this) ? "WINDOW" : "FULL SCREEN"; }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (Full.Key(this, k)) { full.Text = Full.Is(this) ? "WINDOW" : "FULL SCREEN"; return true; } return base.ProcessCmdKey(ref m, k); }

        readonly Tab[] tabs = new Tab[7]; Musics musics; Skins skins; Stats stats; Realms realms; Voices voices; Characters heroes;
        int shown;
        void Page(int page)
        {
            if (page != shown) Clicks.Play(tabs[page].Left > tabs[shown].Left ? Clicks.Next : Clicks.Before);
            if (page == 6 && musics == null) { musics = new Musics(zoom) { Visible = false }; Controls.Add(musics); musics.BringToFront(); Fit2(); }
            if (page == 1 && skins == null || page == 2 && stats == null || page == 3 && realms == null || page == 4 && voices == null || page == 5 && heroes == null)
            {
                string[] paths = Extract.Paths; if (paths.Length == 0) { using (var s = new Setup()) if (s.ShowDialog(this) != DialogResult.OK) return; paths = Extract.Paths; }
                if (page == 3 && !File.Exists(Story.File)) { Theme.Ask(this, "The story map could not be read in your copy of the game.\n\n" + (File.Exists(Story.Trouble) ? File.ReadAllText(Story.Trouble).Split('\n')[0] + "\n\nThe whole message is in " + Story.Trouble : ""), false); return; }
                Panel made = page == 1 ? (Panel)(skins = new Skins(zoom, paths)) : page == 2 ? stats = new Stats(zoom, paths) : page == 3 ? realms = new Realms(zoom) : page == 4 ? voices = new Voices(zoom, paths) : (Panel)(heroes = new Characters(zoom, paths) { Cards = MakeFor }); made.Visible = false; Controls.Add(made); made.BringToFront(); Fit2();
            }
            if (skins != null) skins.Visible = page == 1; if (stats != null) stats.Visible = page == 2; if (realms != null) realms.Visible = page == 3; if (voices != null) voices.Visible = page == 4; if (heroes != null) heroes.Visible = page == 5; if (musics != null) musics.Visible = page == 6; if (page > 0) (page == 6 ? musics : page == 1 ? skins : page == 2 ? stats : page == 3 ? realms : page == 4 ? voices : (Panel)heroes).Focus();
            shown = page; for (int i = 0; i < 7; i++) tabs[i].On = i == page;
        }

        Arena arena;
        // The fight in 3D, with the Skylanders and the stages of the player's own copy of the game
        void Test()
        {
            if (arena != null && !arena.IsDisposed) { arena.Activate(); return; }
            string[] paths = Extract.Paths;
            if (paths.Length == 0) { using (var s = new Setup()) if (s.ShowDialog(this) != DialogResult.OK) return; paths = Extract.Paths; }
            arena = new Arena(() => card, Real, paths); if (Full.Is(this)) Full.Turn(arena); arena.Show();
        }

        void SavePng()
        {
            using (var d = new SaveFileDialog { Filter = "Picture|*.png", FileName = FileName() + ".png" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { using (Bitmap b = CardStudio.Painter.Make(Real(), 1f)) b.Save(d.FileName, System.Drawing.Imaging.ImageFormat.Png); Tell("Done: " + Path.GetFileName(d.FileName), Skin.Green); }
                catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); }
            }
        }

        string FileName() { string s = string.Join("_", card.Title.Trim().Split(Path.GetInvalidFileNameChars().Concat(new[] { ' ' }).ToArray(), StringSplitOptions.RemoveEmptyEntries)); return s == "" ? "card" : s; }

        void Tell(string text, Color color) { Clicks.Said(text); status.Text = text; status.ForeColor = color; }

        // --- Window -> card --------------------------------------------------------------------------

        void Read()
        {
            if (filling) return;
            string on = card.On;
            card.Title = title.Text; card.Author = author.Text; card.Cost = (int)cost.Value; card.Element = Id(element); card.Rarity = Id(rarity); card.Hero = Id(hero); if (!card.Relic) card.On = Id(drop); card.Health = (int)life.Value; card.Look = Id(look);
            if (own.Checked && !card.OwnText) card.Text = Maker.Sentence(card); else if (own.Checked) card.Text = words.Text;
            if (own.Checked != card.OwnText) { card.OwnText = own.Checked; filling = true; words.Text = card.Text; filling = false; }
            if (on != card.On) FillSteps(steps.SelectedIndex); else Show2();
        }

        void ReadStep()
        {
            Step s = Current;
            if (filling || s == null) return;
            if (target.Visible && target.SelectedItem != null) s.Target = Id(target);
            if (chance.SelectedItem != null) s.Chance = int.Parse(Id(chance)); s.Element = Id(gift); if (trigger.SelectedItem != null) s.Trigger = Id(trigger);
            if (amount.Visible) s.Amount = (int)amount.Value;
            filling = true; steps.Items[steps.SelectedIndex] = Line(s); filling = false;
            Show2();
        }

        void ChangeKind()
        {
            Step s = Current;
            if (s == null) return;
            s.Kind = Id(kind);
            s.Amount = Maker.KindOf(s.Kind).Usual;
            FillStep();
        }

        void AddStep()
        {
            if (card.Steps.Count >= 8) { Tell("8 effects at most.", Skin.Red); return; }
            string side = Maker.DropOf(card)[2];
            card.Steps.Add(new Step { Kind = card.Gear ? Maker.FirstOf(card) : side == "K" ? "revive" : side == "P" ? "heal" : "damage" });
            card.Steps[card.Steps.Count - 1].Amount = Maker.KindOf(card.Steps[card.Steps.Count - 1].Kind).Usual;
            FillSteps(card.Steps.Count - 1);
        }
        void RemoveStep() { int i = steps.SelectedIndex; if (i < 0) return; card.Steps.RemoveAt(i); FillSteps(Math.Min(i, card.Steps.Count - 1)); }
        void Move2(int by)
        {
            int i = steps.SelectedIndex, to = i + by;
            if (i < 0 || to < 0 || to >= card.Steps.Count) return;
            Step s = card.Steps[i]; card.Steps.RemoveAt(i); card.Steps.Insert(to, s); FillSteps(to);
        }

        // --- Files -----------------------------------------------------------------------------------

        bool Sure() { return Theme.Ask(this, "Start a new card? What you did not save is lost."); }

        void ChoosePicture()
        {
            using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { card.Picture = Maker.Square(d.FileName); Show2(); }
                catch (Exception) { Tell("This picture cannot be read. Use a .png or a .jpg.", Skin.Red); }
            }
        }

        void OpenFile()
        {
            using (var d = new OpenFileDialog { Filter = "Cards made here|*.zip" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { card = Maker.Open(d.FileName); file = d.FileName; Fill(); }
                catch (InvalidDataException e) { Tell(e.Message, Skin.Red); }
                catch (Exception) { Tell("This .zip cannot be read.", Skin.Red); }
            }
        }

        void Save()
        {
            string wrong = Maker.Check(card);
            if (wrong != null) { Tell(wrong, Skin.Red); return; }
            using (var d = new SaveFileDialog { Filter = "Mod for BattleREcast|*.zip", FileName = file != null ? Path.GetFileName(file) : FileName() + ".zip" })
            {
                if (file != null) d.InitialDirectory = Path.GetDirectoryName(file);
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { Maker.Save(card, d.FileName); file = d.FileName; Tell("Done: " + Path.GetFileName(file) + ". In the game: Mods, then ADD A MOD.", Skin.Green); }
                catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); }
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("game") && Extract.Done) using (var s = new Setup()) s.ShowDialog();
            if (!Extract.Done) using (var s = new Setup()) if (s.ShowDialog() != DialogResult.OK) return;
            Application.Run(new Window());
        }
    }
}
