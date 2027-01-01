// The STATS page: the health and the power of every character of the game, to change and put in a mod.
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
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace BattlecastMaker
{
    class Stats : Sheet
    {
        class Change { public int[] Health, Power; }

        readonly float zoom; readonly string[] files; readonly ListBox people; readonly Turntable view; readonly Label who, was, warn, status, list; readonly Count[] health = new Count[3], power = new Count[3]; readonly FlatButton undo; readonly Entry title, author;
        readonly Timer timer = new Timer { Interval = 15 }; readonly Stopwatch watch = Stopwatch.StartNew(); double last; int turn; bool filling; decimal before; Game game; Sheet2 now; readonly object reading = new object();
        readonly Dictionary<string, Change> changes = new Dictionary<string, Change>(); public readonly Stretch Stretch;

        public Stats(float zoom, string[] files)
        {
            this.zoom = zoom; this.files = files; Font = new Font("Arial", 9.75f);
            Say("Character", 24, 4, 200, 20, Skin.Soft); people = new Rows { IntegralHeight = false }; Put(people, 24, 26, 200, 406); Push("ADD A MOD...", 24, 438, 200, 34, Skin.Gray, delegate { AddMod(); });
            Say("Drag: turn     Wheel: closer     Right button: up and down", 236, 4, 410, 20, Skin.Soft); view = new Turntable(zoom); Put(view, 236, 26, 410, 446);
            who = Say("", 660, 26, 286, 30, Skin.Text); who.Font = new Font("Arial", 14f, FontStyle.Bold);
            for (int i = 0; i < 3; i++) Say("Rank " + (i + 1), 740 + 70 * i, 66, 64, 20, Skin.Soft);
            Say("Health", 660, 91, 76, 22, Skin.Text); Say("Power", 660, 127, 76, 22, Skin.Text);
            for (int i = 0; i < 3; i++) { health[i] = Number(740 + 70 * i, 88, 1, 9990); power[i] = Number(740 + 70 * i, 124, 0, 990); }
            was = Say("", 660, 160, 286, 40, Skin.Soft); undo = Push("ORIGINAL", 660, 206, 139, 34, Skin.Gray, delegate { changes.Remove(now.Id); Fill(); }); Push("ALL ORIGINAL", 807, 206, 139, 34, Skin.Gray, delegate { if (changes.Count > 0 && Theme.Ask(this, "Put back the stats of the game for everyone?")) { changes.Clear(); Fill(); } });
            Say("In this mod", 660, 254, 286, 20, Skin.Soft); list = Say("", 660, 276, 286, 134, Skin.Text); list.BackColor = Skin.Field; list.Padding = new Padding(4);
            warn = Say("To play online, both players need this same mod.", 660, 420, 286, 40, Skin.Gold);
            Say("Name of the mod", 24, 484, 200, 20, Skin.Soft); title = Box(24, 505, 200); title.Text = "MY STATS"; title.MaxLength = 40; Say("Made by", 236, 484, 140, 20, Skin.Soft); author = Box(236, 505, 140); author.MaxLength = 40;
            status = Say("", 390, 494, 262, 56, Skin.Soft); Push("OPEN...", 660, 504, 84, 40, Skin.Gray, delegate { OpenZip(); }); Push("MAKE THE ZIP...", 752, 504, 194, 40, Skin.Blue, delegate { Save(); }).Font = new Font("Arial", 11f, FontStyle.Bold);
            foreach (Sheet2 s in Maker.Sheets.OrderBy(s => s.Mine ? 0 : 1).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)) people.Items.Add(s);
            people.SelectedIndexChanged += delegate { if (!filling) Choose(); }; foreach (var n in health.Skip(1).Concat(power)) n.ValueChanged += delegate { Read(); };
            // Nearly everyone has the same health at every rank: the three go together, unless they were set apart
            health[0].ValueChanged += delegate { if (filling) return; if (health[1].Value == before && health[2].Value == before) { filling = true; health[1].Value = health[2].Value = health[0].Value; filling = false; } before = health[0].Value; Read(); };
            Pulse.Add(this, () => Alive, Frame); timer.Tick += delegate { if (Alive && (watch.Elapsed.TotalSeconds - last > 0.03 || !Pulse.Works)) Frame(); };
            Stretch = new Stretch(this, new Size(Z(970), Z(580)), (r, w, h) => { if (r.Top >= Z(435)) r.Y += h; else if (r.Height > Z(200)) r.Height += h; if (r.Left >= Z(655)) r.X += w; else if (r.Left >= Z(230) && r.Width > Z(200)) r.Width += w; return r; });
            HandleCreated += delegate { timer.Start(); if (now == null && people.Items.Count > 0) people.SelectedIndex = 0; };
        }
        protected override void Dispose(bool all) { if (all) { Pulse.Remove(this); timer.Stop(); lock (reading) if (game != null) { game.Dispose(); game = null; } } base.Dispose(all); }

        bool Alive { get { Form f = FindForm(); return Visible && f != null && f.WindowState != FormWindowState.Minimized && !(Form.ActiveForm is Arena); } }
        int Z(int v) { return (int)(v * zoom); }
        void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }
        Label Say(string text, int x, int y, int w, int h, Color color) { var l = new Lettering { Text = text, ForeColor = color, UseMnemonic = false }; Put(l, x, y, w, h); return l; }
        Entry Box(int x, int y, int w) { var t = new Entry {  }; Put(t, x, y, w, 25); return t; }
        Count Number(int x, int y, int low, int high) { var n = new Count { Minimum = low, Maximum = high, Increment = 10 }; Put(n, x, y, 64, 25); return n; }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, EventHandler click) { var b = new FlatButton(text, color); b.Click += click; Put(b, x, y, w, h); return b; }
        void Tell(string text, Color c) { Clicks.Said(text); status.Text = text; status.ForeColor = c; }
        void Later(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Frame() { double t = watch.Elapsed.TotalSeconds; float dt = (float)Math.Min(0.1, t - last); last = t; view.Step(dt); view.Invalidate(); view.Update(); }

        // A few characters only have one number, for every rank
        static int[] Three(int[] n) { return n.Length == 0 ? new int[0] : Enumerable.Range(0, 3).Select(i => n[Math.Min(i, n.Length - 1)]).ToArray(); }
        static string Words(int[] n) { return n.Length == 0 ? "none" : n.Distinct().Count() == 1 ? n[0].ToString() : string.Join(" / ", n.Select(v => v.ToString()).ToArray()); }

        void Choose()
        {
            var s = people.SelectedItem as Sheet2; if (s == null || s == now) return; bool same = now != null && string.Equals(now.File, s.File, StringComparison.OrdinalIgnoreCase); now = s; Fill(); if (same && view.Model != null) return;
            int me = ++turn; if (view.Model != null) foreach (Look3D l in view.Model.Shapes.SelectMany(x => x.Parts).Select(p => p.Key).Distinct()) view.Forget(l.Paint); view.Model = null; view.Message = "Loading...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                Model m = null; try { lock (reading) { if (me != turn || IsDisposed) return; if (game == null) game = new Game(files); m = Model.Read(mods.ContainsKey(s.Id) ? Theirs(mods[s.Id], s.File) : game.Character(s.File), s.File, true); } } catch (Exception) { }
                Later(delegate { if (me != turn) return; view.Model = m; view.Message = m == null ? "No picture for this one" : ""; });           // its stats can still be changed
            });
        }

        void Fill()
        {
            if (now == null) return; filling = true; Change c; changes.TryGetValue(now.Id, out c); int[] h = Three(now.Health), p = Three(now.Power); who.Text = now.Name; was.Text = !mods.ContainsKey(now.Id) && !Maker.Sheets.Contains(now) ? "Press ADD A MOD and choose its .zip to see it and its own numbers." : (mods.ContainsKey(now.Id) ? "In its mod: health " : "In the game: health ") + Words(h) + ", power " + Words(p) + ".";
            for (int i = 0; i < 3; i++) { health[i].Enabled = h.Length > 0; power[i].Enabled = p.Length > 0; health[i].Value = Fit(health[i], h.Length == 0 ? 1 : (c == null ? h : c.Health)[i]); power[i].Value = Fit(power[i], p.Length == 0 ? 0 : (c == null ? p : c.Power)[i]); } before = health[0].Value; undo.Enabled = c != null;
            for (int i = 0; i < people.Items.Count; i++) { var s = (Sheet2)people.Items[i]; bool has = changes.ContainsKey(s.Id); if (has != s.Changed) { s.Changed = has; people.Items[i] = s; } } people.SelectedItem = now;
            var done = Everyone.Where(s => changes.ContainsKey(s.Id)).Select(s => s.Name + ": " + Words(changes[s.Id].Health) + " HP, " + Words(changes[s.Id].Power)).ToList(); list.Text = done.Count == 0 ? "Nothing yet." : string.Join("\n", done.Take(6).ToArray()) + (done.Count > 6 ? "\n... and " + (done.Count - 6) + " more" : ""); filling = false;
        }
        static decimal Fit(Count n, int v) { return Math.Max(n.Minimum, Math.Min(n.Maximum, v)); }

        void Read()
        {
            if (filling || now == null) return; int[] h = Three(now.Health), p = Three(now.Power); var c = new Change { Health = h.Length == 0 ? h : health.Select(n => (int)n.Value).ToArray(), Power = p.Length == 0 ? p : power.Select(n => (int)n.Value).ToArray() };
            if (c.Health.SequenceEqual(h) && c.Power.SequenceEqual(p)) changes.Remove(now.Id); else changes[now.Id] = c; Fill(); Tell("", Skin.Soft);
        }

        void Save()
        {
            string name = Maker.Line(title.Text); if (changes.Count == 0) { Tell("Nothing is changed yet.", Skin.Red); return; } if (name == "") { Tell("Give the mod a name.", Skin.Red); return; }
            using (var d = new SaveFileDialog { Filter = "Mod|*.zip", FileName = Regex.Replace(name, "[^A-Za-z0-9._-]+", "_") + ".zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Pack2(d.FileName, name); Tell("Done: " + Path.GetFileName(d.FileName) + ". It holds code, so turn it on in MODS. Needs BattleREcast 1.18.", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } }
        }

        const string Place = "code/stats/";
        internal void Pack2(string path, string name)
        {
            var done = Everyone.Where(s => changes.ContainsKey(s.Id)).ToList(); string about = "Other stats: " + string.Join(", ", done.Select(s => s.Name).ToArray()), temp = path + ".tmp", key = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_'); if (about.Length > 200) about = about.Substring(0, 197) + "..."; if (key == "") key = "stats_" + Guid.NewGuid().ToString("N").Substring(0, 6);
            Func<int[], string> join = n => string.Join(",", n.Select(v => v.ToString()).ToArray()); var o = new StringBuilder("# id=health at rank 1,2,3;power at rank 1,2,3\n"); foreach (Sheet2 s in done) { Change c = changes[s.Id]; o.Append("# " + s.Name + "\n" + s.Id + "=" + join(c.Health) + ";" + join(c.Power) + "\n"); }
            using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Maker.Put(z, "mod.txt", Encoding.UTF8.GetBytes("name=" + name + "\nauthor=" + Maker.Line(author.Text) + "\nversion=1.0\nabout=" + about + "\n")); if (view.Model != null) using (Bitmap b = view.Photo(512)) Maker.Put(z, "mod.png", Maker.Png(b));
                Maker.Put(z, Place + key + ".txt", Encoding.UTF8.GetBytes(o.ToString())); using (Stream s = Maker.Resource("stats.dll")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "code/stats.dll", b); }
            }
            if (File.Exists(path)) File.Delete(path); File.Move(temp, path);
        }

        // --- The characters of other mods: their id, their numbers and their model are in their .zip -----------------------

        readonly Dictionary<string, string> mods = new Dictionary<string, string>(); IEnumerable<Sheet2> Everyone { get { return people.Items.Cast<Sheet2>(); } }
        void Join(Sheet2 s) { filling = true; int at = 0; while (at < people.Items.Count && ((Sheet2)people.Items[at]).Mine && string.Compare(((Sheet2)people.Items[at]).Name, s.Name, StringComparison.OrdinalIgnoreCase) < 0) at++; people.Items.Insert(at, s); filling = false; }
        Pack Theirs(string zip, string file)
        {
            using (ZipArchive z = ZipFile.OpenRead(zip)) { Func<string, byte[]> read = end => { ZipArchiveEntry e = z.Entries.FirstOrDefault(x => ("/" + x.FullName.Replace('\\', '/')).EndsWith("/" + end, StringComparison.OrdinalIgnoreCase)); if (e == null) return null; using (Stream s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }; byte[] b = read("battlemode/characters/" + file + ".slq"); return b == null ? game.Character(file) : Pack.Open(b, n => read(n) ?? (game.Has("assets/AssetBundles/" + n) ? game.Read("assets/AssetBundles/" + n) : null)); }
        }
        void AddMod() { using (var d = new OpenFileDialog { Filter = "Mod|*.zip", Multiselect = true }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Join2(d.FileNames); } catch (Exception e) { Tell(e.Message, Skin.Red); } } }
        internal void Join2(string[] zips)
        {
            Sheet2 first = null; int count = 0; foreach (string zip in zips) using (ZipArchive z = ZipFile.OpenRead(zip)) foreach (ZipArchiveEntry e in z.Entries) if (Regex.IsMatch(e.FullName.Replace('\\', '/'), "(^|/)cards/[^/]+[.]txt$", RegexOptions.IgnoreCase)) using (var r = new StreamReader(e.Open(), Encoding.UTF8))
                        {
                            string[] text = r.ReadToEnd().Split('\n').Select(l => l.Trim()).ToArray(); Func<string, string> word = k => { string l = text.FirstOrDefault(x => x.StartsWith(k + "=")); return l == null ? "" : l.Substring(k.Length + 1).Trim(); }; Func<string, int[]> three = t => { int v; return Three(t.Split(',').Select(p => p.Trim()).Where(p => int.TryParse(p, out v)).Select(p => Math.Abs(int.Parse(p))).ToArray()); };
                            string id = word("id"); Sheet2 from = Maker.Sheets.FirstOrDefault(s => s.Id == word("copy")); if (id.Length != 36 || word("name") == "" || Maker.Sheets.Any(s => s.Id == id)) continue; Sheet2 old = Everyone.FirstOrDefault(s => s.Id == id); if (old != null) people.Items.Remove(old);
                            string file = word("file") != "" ? word("file") : word("prefab") != "" ? word("prefab") : from == null ? "" : from.File; var mine = new Sheet2 { Id = id, Name = word("name"), File = file, Element = word("element"), Mine = true, Health = word("health") != "" || from == null ? three(word("health")) : from.Health, Power = word("attack") != "" || from == null ? three(word("attack")) : from.Power }; mods[id] = zip; Join(mine); count++; if (first == null) first = mine;
                        }
            if (first == null) throw new InvalidDataException("There is no character in this mod."); now = null; people.SelectedItem = first; Choose(); Tell(count + (count == 1 ? " character added to the list." : " characters added to the list.") + " Keep their mod on too.", Skin.Green);
        }

        void OpenZip() { using (var d = new OpenFileDialog { Filter = "Mod|*.zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Load2(d.FileName); Tell("Opened.", Skin.Green); } catch (Exception e) { Tell(e.Message, Skin.Red); } } }
        internal void Load2(string path)
        {
            string words = "", lines = ""; using (ZipArchive z = ZipFile.OpenRead(path)) foreach (ZipArchiveEntry e in z.Entries) if (e.FullName == "mod.txt" || e.FullName.StartsWith(Place)) using (var r = new StreamReader(e.Open(), Encoding.UTF8)) if (e.FullName == "mod.txt") words = r.ReadToEnd(); else lines += r.ReadToEnd() + "\n";
            Func<string, int[]> split = s => s.Trim() == "" ? new int[0] : Three(s.Split(',').Select(v => int.Parse(v.Trim())).ToArray()); var read = new Dictionary<string, Change>();
            foreach (Match m in Regex.Matches(lines, @"^([0-9a-f-]{36})=([\d, ]*);([\d, ]*)", RegexOptions.Multiline)) { Sheet2 s = Everyone.FirstOrDefault(x => x.Id == m.Groups[1].Value); if (s == null) { Match n = Regex.Match(lines, "^# (.+?)\\s*\\n" + m.Groups[1].Value, RegexOptions.Multiline); s = new Sheet2 { Id = m.Groups[1].Value, Name = n.Success ? n.Groups[1].Value : m.Groups[1].Value, File = "", Element = "", Mine = true, Health = split(m.Groups[2].Value), Power = split(m.Groups[3].Value) }; Join(s); } read[s.Id] = new Change { Health = split(m.Groups[2].Value), Power = split(m.Groups[3].Value) }; }
            if (read.Count == 0) throw new InvalidDataException("This .zip holds no stats made here."); changes.Clear(); foreach (var r in read) changes[r.Key] = r.Value;
            Func<string, string> word = k => { Match m = Regex.Match(words, "^" + k + "=(.*)$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : ""; }; title.Text = word("name"); author.Text = word("author"); Fill(); people.SelectedItem = Everyone.First(s => read.ContainsKey(s.Id));
        }
    }
}
