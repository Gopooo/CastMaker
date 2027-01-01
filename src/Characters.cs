// The CHARACTERS page: a Skylander goes to Blender, comes back changed or entirely new, and becomes a character of its own.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Map = System.Collections.Generic.Dictionary<string, object>;
using Timer = System.Windows.Forms.Timer;

namespace BattlecastMaker
{
    class Characters : Sheet
    {
        class Pick { public string Id, Name; public override string ToString() { return Name; } }

        readonly float zoom; readonly string[] files; readonly ComboBox from, moves, element; readonly Turntable view; readonly Label status, notes, sizeName; readonly Entry title, author; readonly Count[] power = new Count[3]; readonly Count health, size; readonly CheckBox flames; readonly PictureBox face; readonly FlatButton send, picture, plain, speak, hand; public Action<Card, string, string, Action<Card>> Cards; readonly Voice voice = new Voice(); readonly List<Card> deck = new List<Card>(); public readonly Stretch Stretch;
        readonly Timer timer = new Timer { Interval = 15 }; readonly Stopwatch watch = Stopwatch.StartNew(); double last; readonly object reading = new object(); int turn; bool filling, busy; Game game;
        Rig rig; Scene3D scene; Hero3D hero; byte[] mine; string id = Guid.NewGuid().ToString(), was = "";       // mine: the picture that the player chose

        public Characters(float zoom, string[] files)
        {
            this.zoom = zoom; this.files = files; Font = new Font("Arial", 9.75f);
            Head("1.  IT COMES FROM", 24, 4); Say("It gives its moves, attacks, cards and voice", 24, 28, 200, 36, Skin.Soft); from = List(24, 66, 200); from.MaxDropDownItems = 28;
            send = Push("SAVE IT FOR BLENDER...", 24, 100, 200, 36, Skin.Blue, delegate { Send(); });
            Head("2.  IN BLENDER", 24, 152); Say("Import the file, put your model in the place of the Skylander, tie it to its bones and export it as .glb.", 24, 176, 200, 68, Skin.Soft); Say("Never done it? Every click is explained:", 24, 250, 200, 36, Skin.Soft); Push("STEP BY STEP GUIDE", 24, 288, 200, 40, Skin.Gray, delegate { Guide.Open(this); });
            Head("3.  BACK HERE", 24, 344); Push("OPEN MY MODEL (.GLB)...", 24, 368, 200, 36, Skin.Blue, delegate { Bring(); }); flames = new Tick { Text = "Remove flames and lights"}; Put(flames, 24, 410, 200, 24); sizeName = Say("Size %", 24, 440, 60, 20, Skin.Soft); size = Number(90, 437, 10, 1000, 100); size.Increment = 5;
            Say("Drag: turn     Wheel: closer", 236, 4, 180, 20, Skin.Soft); Say("Move", 440, 4, 44, 20, Skin.Soft); moves = List(486, 0, 160); view = new Turntable(zoom) { Message = "Loading..." }; Put(view, 236, 30, 410, 442);
            Head("4.  ITS CARD", 660, 4); Say("Name", 660, 30, 60, 20, Skin.Soft); title = Box(726, 27, 220); title.MaxLength = 24; title.Text = "MY SKYLANDER"; Say("Element", 660, 62, 60, 20, Skin.Soft); element = List(726, 59, 130); foreach (string e in Maker.Elements.Skip(1).Concat(new[] { "LIGHT", "DARK" })) element.Items.Add(new Pick { Id = e, Name = Extract.Title(e) });
            Say("Health", 660, 94, 60, 20, Skin.Soft); health = Number(726, 91, 10, 9990, 290); Say("Power at rank 1, 2, 3", 660, 126, 70, 36, Skin.Soft); for (int i = 0; i < 3; i++) power[i] = Number(740 + 70 * i, 129, 0, 990, i == 2 ? 100 : 50);
            Say("Picture", 660, 172, 60, 20, Skin.Soft); face = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Skin.Field }; Put(face, 726, 172, 100, 100); picture = Push("CHOOSE...", 834, 172, 112, 32, Skin.Gray, delegate { Choose(); }); plain = Push("USE THE 3D", 834, 210, 112, 32, Skin.Gray, delegate { mine = null; Portrait(); });
            speak = Push("", 660, 282, 139, 34, Skin.Gray, delegate { Voice2(); }); hand = Push("", 807, 282, 139, 34, Skin.Gray, delegate { Deck2(); }); Say("What was found in your file", 660, 326, 286, 20, Skin.Soft); notes = Say("", 660, 348, 286, 124, Skin.Text); notes.BackColor = Skin.Field; notes.Padding = new Padding(4); Counts();
            Say("Made by", 24, 484, 140, 20, Skin.Soft); author = Box(24, 505, 200); author.MaxLength = 40; status = Say("", 236, 494, 410, 56, Skin.Soft); Push("OPEN...", 660, 504, 84, 40, Skin.Gray, delegate { OpenZip(); }); Push("MAKE THE ZIP...", 752, 504, 194, 40, Skin.Blue, delegate { Save(); }).Font = new Font("Arial", 11f, FontStyle.Bold);
            foreach (Hero h in Maker.Fighters.OrderBy(h => h.Name, StringComparer.OrdinalIgnoreCase)) from.Items.Add(h);
            from.SelectedIndexChanged += delegate { if (!filling) Change(); }; moves.SelectedIndexChanged += delegate { view.Slot = moves.Text; }; flames.CheckedChanged += delegate { if (!filling) See(); }; size.ValueChanged += delegate { if (!filling) See(); };
            Pulse.Add(this, () => Alive, Frame); timer.Tick += delegate { if (Alive && (watch.Elapsed.TotalSeconds - last > 0.03 || !Pulse.Works)) Frame(); };
            Stretch = new Stretch(this, new Size(Z(970), Z(580)), (r, w, h) => { if (r.Top >= Z(480)) r.Y += h; else if (r.Height > Z(200)) r.Height += h; if (r.Left >= Z(655)) r.X += w; else if (r.Left >= Z(430)) r.X += w; else if (r.Left >= Z(230) && r.Width > Z(200)) r.Width += w; return r; });
            HandleCreated += delegate { timer.Start(); if (from.SelectedIndex < 0) from.SelectedIndex = Math.Max(0, from.Items.Cast<Hero>().ToList().FindIndex(h => h.Name == "Spyro")); }; element.SelectedIndex = 4;
        }
        protected override void Dispose(bool all) { if (all) { Pulse.Remove(this); timer.Stop(); lock (reading) if (game != null) { game.Dispose(); game = null; } } base.Dispose(all); }

        bool Alive { get { Form f = FindForm(); return Visible && f != null && f.WindowState != FormWindowState.Minimized && !(Form.ActiveForm is Arena); } }
        int Z(int v) { return (int)(v * zoom); }
        void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }
        Label Say(string text, int x, int y, int w, int h, Color color) { var l = new Lettering { Text = text, ForeColor = color, UseMnemonic = false }; Put(l, x, y, w, h); return l; }
        void Head(string text, int x, int y) { Say(text, x, y, 210, 20, Skin.Gold).Font = new Font("Arial", 9f, FontStyle.Bold); }
        Entry Box(int x, int y, int w) { var t = new Entry {  }; Put(t, x, y, w, 25); return t; }
        ComboBox List(int x, int y, int w) { var c = new Drop {  }; c.MouseWheel += delegate(object s, MouseEventArgs e) { if (!c.DroppedDown) ((HandledMouseEventArgs)e).Handled = true; }; Put(c, x, y, w, 25); return c; }
        Count Number(int x, int y, int low, int high, int now) { var n = new Count { Minimum = low, Maximum = high, Increment = 10, Value = now }; Put(n, x, y, 64, 25); return n; }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, EventHandler click) { var b = new FlatButton(text, color); b.Click += click; Put(b, x, y, w, h); return b; }
        void Tell(string text, Color c) { Clicks.Said(text); status.Text = text; status.ForeColor = c; }
        void Later(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Frame() { double t = watch.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.1, t - last); last = t; view.Step(dt); view.Invalidate(); view.Update(); }

        // --- The Skylander of the game -------------------------------------------------------------------------------------------------

        Rig Load(Hero h) { lock (reading) { if (IsDisposed) return null; if (game == null) game = new Game(files); return new Rig(Model.Read(game.Character(h.File), h.File)); } }
        void Change()
        {
            var h = from.SelectedItem as Hero; if (h == null) return; int me = ++turn; busy = true; view.Model = null; view.Message = "Loading..."; send.Enabled = false; Hero3D kept = scene == null ? hero : null;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Rig r = null; string wrong = null; try { r = Load(h); } catch (Exception e) { wrong = e.Message; }
                Later(delegate
                {
                    if (me != turn) return; busy = false; if (r == null) { rig = null; view.Message = "This one cannot be used: " + wrong; notes.Text = ""; return; } rig = r; view.Message = ""; send.Enabled = true;
                    if (hero == null && scene == null) { filling = true; health.Value = Math.Max(10, h.Health[0]); for (int i = 0; i < 3; i++) power[i].Value = h.Power[Math.Min(i, h.Power.Length - 1)]; for (int i = 0; i < element.Items.Count; i++) if (((Pick)element.Items[i]).Id == h.Element) element.SelectedIndex = i; filling = false; }
                    if (scene != null) Build(); else if (kept != null && !kept.Own && kept.Bones.Any(b => b.Node < 0 && !Holds(b.Path))) { hero = null; Tell("This model is made for the bones of another Skylander: open its .glb again.", Skin.Red); See(); } else See();
                });
            });
        }
        bool Holds(string path) { return Enumerable.Range(1, rig.Body.Names.Length - 1).Any(i => rig.Path(i) == path); }

        void See()
        {
            if (rig == null) return; sizeName.Enabled = size.Enabled = hero != null && hero.Own; if (hero != null) { hero.NoFlames = flames.Checked; hero.Grow = hero.Own ? (float)size.Value / 100 : 1; } Model m = hero == null ? rig.Body : hero.Show(rig); view.Model = m; string now = moves.Text; moves.Items.Clear(); foreach (string s in Glb.Slots) if (m.Clips.ContainsKey(s)) moves.Items.Add(s); if (moves.Items.Count > 0) moves.SelectedIndex = Math.Max(0, moves.Items.IndexOf(now)); moves.Enabled = moves.Items.Count > 0;
            notes.Text = hero == null ? "Nothing yet: this is the Skylander of the game." : Words(); Portrait();
        }
        string Words()
        {
            var l = new List<string> { hero.Triangles.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " triangles, " + hero.Cloths.Count + (hero.Cloths.Count == 1 ? " material." : " materials."), hero.Own ? "It has its own bones." : "It holds on the bones of " + ((Hero)from.SelectedItem).Name + ": all the moves work." };
            if (hero.Moves.Count > 0) l.Add((hero.Own ? "Moves: " : "Moves that you changed: ") + string.Join(", ", hero.Moves.Select(m => m.Slot).ToArray()) + "."); l.AddRange(hero.Notes); return string.Join("\n", l.ToArray());
        }

        void Send()
        {
            var h = from.SelectedItem as Hero; if (rig == null || h == null) return; using (var d = new SaveFileDialog { Filter = "3D model for Blender|*.glb", FileName = Regex.Replace(h.Name, "[^A-Za-z0-9]+", "_") + ".glb" })
            { if (d.ShowDialog(this) != DialogResult.OK) return; try { Cursor = Cursors.WaitCursor; File.WriteAllBytes(d.FileName, Glb.Write(rig, h.Name)); Tell("Saved: " + Path.GetFileName(d.FileName) + ". In Blender: File, Import, glTF 2.0. Its model belongs to Activision: keep it for yourself.", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } finally { Cursor = Cursors.Default; } }
        }

        // --- That of the player ----------------------------------------------------------------------------------------------------------

        void Bring()
        {
            if (rig == null || busy) return; using (var d = new OpenFileDialog { Filter = "3D model from Blender|*.glb" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Cursor = Cursors.WaitCursor; Bring2(d.FileName); } catch (Exception e) { Tell(e is InvalidDataException ? e.Message : "This file could not be read: " + e.Message, Skin.Red); } finally { Cursor = Cursors.Default; } }
        }
        internal void Bring2(string path) { Scene3D s = Scene3D.Read(File.ReadAllBytes(path)); Hero3D h = Hero3D.From(s, rig); scene = s; hero = h; filling = true; size.Value = 100; filling = false; See(); Tell("Opened: " + Path.GetFileName(path) + ". Look at its moves, then make the zip.", Skin.Green); }
        void Build() { try { hero = Hero3D.From(scene, rig); Tell("", Skin.Soft); } catch (Exception e) { hero = null; Tell(e.Message, Skin.Red); } See(); }

        // --- Its picture -----------------------------------------------------------------------------------------------------------------

        void Choose() { using (var d = new OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { mine = File.ReadAllBytes(d.FileName); Portrait(); } catch (Exception e) { mine = null; Tell("This picture cannot be used: " + e.Message, Skin.Red); } } }
        void Portrait() { if (view.Model == null) return; Image old = face.Image; using (Bitmap b = Drawn(0, 200)) face.Image = new Bitmap(b); if (old != null) old.Dispose(); plain.Enabled = mine != null; }
        /// <summary>kind 0: the whole character. 1: its face, for the small ones.</summary>
        Bitmap Drawn(int kind, int side)
        {
            if (mine != null) using (var m = new MemoryStream(Maker.Square(Image.FromStream(new MemoryStream(mine))))) using (var b = new Bitmap(m)) return new Bitmap(b, side, side);
            return view.Portrait(side, kind == 1);
        }

        // --- What it says, and its own cards ----------------------------------------------------------------------------------------------

        void Counts() { int v = voice.Count; speak.Text = v == 0 ? "ITS VOICE..." : "ITS VOICE (" + v + ")"; hand.Text = deck.Count == 0 ? "ITS CARDS..." : "ITS CARDS (" + deck.Count + ")"; }
        string Called { get { string n = Maker.Line(title.Text); return n == "" ? "This character" : n; } }
        void Voice2() { var h = from.SelectedItem as Hero; if (h == null) return; using (var d = new VoiceForm(voice, Called, h, files)) d.ShowDialog(this); Counts(); }
        void Deck2()
        {
            var h = from.SelectedItem as Hero; if (h == null) return; int at; Card edit; using (var d = new HandForm(deck, Called, h)) { d.ShowDialog(this); at = d.At; edit = d.Edit; } Counts(); if (edit == null) return;
            if (at < 0) { edit.Element = element.SelectedItem != null && Maker.Elements.Contains(((Pick)element.SelectedItem).Id) ? ((Pick)element.SelectedItem).Id : h.Element; edit.Steps.Add(new Step()); }
            Cards(edit, Called, h.Id, c => { if (c != null) { if (at < 0) deck.Add(c); else if (at < deck.Count) deck[at] = c; } Counts(); BeginInvoke((Action)Deck2); });
        }

        // --- The zip ---------------------------------------------------------------------------------------------------------------------

        void Save()
        {
            string name = Maker.Line(title.Text); if (hero == null || rig == null) { Tell("Open your model first.", Skin.Red); return; } if (name == "") { Tell("Give it a name.", Skin.Red); return; }
            foreach (Card c in deck) { c.Hero = ((Hero)from.SelectedItem).Id; string wrong = Maker.Check(c); if (wrong != null) { Tell("Its card " + c.Title + ": " + wrong, Skin.Red); return; } }
            using (var d = new SaveFileDialog { Filter = "Mod|*.zip", FileName = Regex.Replace(name, "[^A-Za-z0-9._-]+", "_") + ".zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Cursor = Cursors.WaitCursor; Pack2(d.FileName, name); Tell("Done: " + Path.GetFileName(d.FileName) + ". It holds code, so turn it on in MODS. Needs BattleREcast 1.18.", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } finally { Cursor = Cursors.Default; } }
        }
        internal void Pack2(string path, string name)
        {
            // Another name: another character. The same one: a new version of it.
            if (was != "" && !string.Equals(was, name, StringComparison.OrdinalIgnoreCase)) id = Guid.NewGuid().ToString(); was = name;
            var h = (Hero)from.SelectedItem; string plainName = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]", ""), key = "mk3d_" + (plainName.Length > 16 ? plainName.Substring(0, 16) : plainName) + "_" + id.Substring(0, 4), temp = path + ".tmp"; hero.Id = id; hero.File = h.File; string kind = ((Pick)element.SelectedItem).Id; bool odd = kind == "LIGHT" || kind == "DARK";
            // The game has eight elements. Light and Dark are only shown: under them, that of the Skylander that it comes from.
            string card = "copy=" + h.Id + "\nid=" + id + "\nkey=" + key + "_name\nname=" + name.ToUpper() + "\nelement=" + (odd ? h.Element : kind) + "\n" + (odd ? "look=" + kind.ToLower() + "\n" : "") + "health=" + (int)health.Value + "\nattack=" + string.Join(",", power.Select(p => ((int)p.Value).ToString()).ToArray()) + "\npicture=" + key + "\n" + (voice.Count > 0 ? "voice=" + key + "\n" : "") + (deck.Count > 0 ? "cards=" + string.Join(",", deck.Select((c, i) => key + "_c" + (i + 1) + ".json").ToArray()) + "\n" : "");
            using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Maker.Put(z, "mod.txt", Encoding.UTF8.GetBytes("name=" + name + "\nauthor=" + Maker.Line(author.Text) + "\nversion=1.0\nabout=A new character, with the moves and attacks of " + h.Name + (voice.Count > 0 ? ", its own voice" : " and the voice too") + (deck.Count > 0 ? ", and " + deck.Count + (deck.Count == 1 ? " card" : " cards") + " of its own" : "") + ".\n")); using (Bitmap b = mine != null ? Drawn(0, 512) : view.Photo(512)) Maker.Put(z, "mod.png", Maker.Png(b));
                Maker.Put(z, "cards/" + key + ".txt", Encoding.UTF8.GetBytes(card)); using (Bitmap b = Drawn(0, 512)) { byte[] p = Maker.Png(b); Maker.Put(z, "cards/" + key + ".png", p); } using (Bitmap b = Drawn(1, 256)) { byte[] p = Maker.Png(b); Maker.Put(z, "cards/" + key + "_avatar.png", p); Maker.Put(z, "cards/" + key + "_deck.png", p); }
                Maker.Put(z, "battlemode/characters3d/" + key + ".bin", hero.Write()); using (Stream s = Maker.Resource("characters.dll")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "code/characters.dll", b); }
                foreach (var l in voice.Takes) for (int i = 0; i < l.Value.Count; i++) Maker.Put(z, "sounds/" + key + "/" + l.Key + (i == 0 ? "" : "_" + (i + 1)) + ".wav", AudioFile.Write(l.Value[i].Wave, 1)); if (voice.Count > 0) using (Stream s = Maker.Resource("spell.txt")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "sounds/" + key + "/spell.txt", b); }
                for (int i = 0; i < deck.Count; i++) { Maker.Put(z, "cards/" + key + "_c" + (i + 1) + ".json", Encoding.UTF8.GetBytes(Maker.OwnCard(deck[i], h.Id, id, i + 1, key + "_card" + (i + 1)))); Maker.Put(z, "cards/" + key + "_card" + (i + 1) + ".png", deck[i].Picture ?? Maker.Blank(deck[i].Element)); }
                if (deck.Any(c => c.Steps.Any(s => Maker.KindOf(s.Kind).Code))) using (Stream s = Maker.Resource("health_swap.dll")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "code/health_swap.dll", b); }
                Maker.Put(z, "character.json", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new Map { { "from", h.Id }, { "id", id }, { "name", name }, { "author", author.Text }, { "element", kind }, { "health", (int)health.Value }, { "power", power.Select(p => (int)p.Value).ToArray() }, { "size", (int)size.Value }, { "flames", flames.Checked }, { "picture", mine != null }, { "notes", hero.Notes.ToArray() }, { "voice", voice.Takes.Where(v => v.Value.Count > 0).ToDictionary(v => v.Key, v => (object)v.Value.Select(t => t.From).ToArray()) }, { "deck", deck.Select(c => Maker.Data(c)).ToArray() } })));
            }
            if (File.Exists(path)) File.Delete(path); File.Move(temp, path);
        }

        void OpenZip() { using (var d = new OpenFileDialog { Filter = "Mod|*.zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Load2(d.FileName); } catch (Exception e) { Tell(e.Message, Skin.Red); } } }
        internal void Load2(string path)
        {
            Map m = null; Hero3D read = null; byte[] face2 = null; var said = new Dictionary<string, byte[]>(); var drawn = new Dictionary<int, byte[]>(); Func<ZipArchiveEntry, byte[]> all = e => { using (Stream s = e.Open()) using (var b = new MemoryStream()) { s.CopyTo(b); return b.ToArray(); } };
            using (ZipArchive z = ZipFile.OpenRead(path)) foreach (ZipArchiveEntry e in z.Entries) if (e.FullName == "character.json") m = new JavaScriptSerializer().Deserialize<Map>(Encoding.UTF8.GetString(all(e))); else if (e.FullName.StartsWith("battlemode/characters3d/") && e.FullName.EndsWith(".bin")) read = Hero3D.Read(all(e)); else if (Regex.IsMatch(e.FullName, "^cards/mk3d_[a-z0-9]*_[0-9a-f]{4}[.]png$")) face2 = all(e); else if (e.FullName.StartsWith("sounds/mk3d_") && e.FullName.EndsWith(".wav")) said[Path.GetFileNameWithoutExtension(e.FullName)] = all(e); else { Match q = Regex.Match(e.FullName, "^cards/mk3d_.*_card([1-9])[.]png$"); if (q.Success) drawn[int.Parse(q.Groups[1].Value)] = all(e); }
            if (m == null || read == null) throw new InvalidDataException("This .zip holds no character made here."); Hero h = from.Items.Cast<Hero>().FirstOrDefault(x => x.Id == (string)m["from"]); if (h == null) throw new InvalidDataException("The Skylander that it comes from is not in your copy of the game."); foreach (string n in ((System.Collections.ArrayList)m["notes"]).Cast<string>()) read.Notes.Add(n);
            var cards2 = new List<Card>(); if (m.ContainsKey("deck")) foreach (Map c in (System.Collections.ArrayList)m["deck"]) { Card k = Maker.From(c); byte[] b; if ((bool)c["picture"] && drawn.TryGetValue(cards2.Count + 1, out b)) k.Picture = b; cards2.Add(k); } voice.Clear(); if (m.ContainsKey("voice")) foreach (var v in (Map)m["voice"]) { int k = 0; foreach (string f in (System.Collections.ArrayList)v.Value) { byte[] b; if (said.TryGetValue(v.Key + (++k == 1 ? "" : "_" + k), out b)) voice.Of(v.Key).Add(new Voice.Take { Wave = AudioFile.Read(b), From = f }); } } deck.Clear(); deck.AddRange(cards2); Counts();
            filling = true; id = (string)m["id"]; title.Text = was = (string)m["name"]; author.Text = (string)m["author"]; for (int i = 0; i < element.Items.Count; i++) if (((Pick)element.Items[i]).Id == (string)m["element"]) element.SelectedIndex = i; health.Value = (int)m["health"]; var p = (System.Collections.ArrayList)m["power"]; for (int i = 0; i < 3; i++) power[i].Value = (int)p[i]; size.Value = (int)m["size"]; flames.Checked = (bool)m["flames"]; mine = (bool)m["picture"] ? face2 : null; scene = null; hero = read; from.SelectedItem = h; filling = false; Tell("Opened.", Skin.Green); Change();
        }
    }
}
