// The SOUNDS page: hear the sounds and the voices of the game, take them out as .wav, and put others in their place.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>Sound files of the player: .wav, .mp3 (NLayer) and .ogg (NVorbis).</summary>
    static class AudioFile
    {
        public const int Longest = 60;
        public static Wave Read(byte[] b)
        {
            Wave w; string head = Encoding.ASCII.GetString(b, 0, Math.Min(4, b.Length));
            if (head == "RIFF") w = Wav(b); else if (head == "OggS") w = Ogg(b); else if (head.StartsWith("ID3") || b.Length > 2 && b[0] == 0xff && (b[1] & 0xe0) == 0xe0 && (b[1] & 6) != 0) w = Mp3(b); else throw new InvalidDataException("This file is not a .wav, an .mp3 or an .ogg.");
            if (w.Data.Length / w.Channels < 200) throw new InvalidDataException("This sound is empty."); if (w.Data.Length / w.Channels > w.Rate * Longest) throw new InvalidDataException("This sound is too long: " + Longest + " seconds at most."); return Two(w);
        }
        static short Cut(double v) { v *= 32767; return (short)(v > 32767 ? 32767 : v < -32768 ? -32768 : Math.Round(v)); }
        static Wave Of(List<float> f, int channels, int rate) { var s = new short[f.Count / channels * channels]; for (int i = 0; i < s.Length; i++) s[i] = Cut(f[i]); return new Wave { Rate = rate, Channels = channels, Data = s }; }
        // More than two: left, right, then the middle and the others shared between both
        static Wave Two(Wave w) { if (w.Channels <= 2) return w; int c = w.Channels, n = w.Data.Length / c; var s = new short[n * 2]; for (int i = 0; i < n; i++) for (int side = 0; side < 2; side++) { double v = w.Data[i * c + side]; for (int k = 2; k < c; k++) if (k == 2 && c != 4 || k % 2 == (c == 4 ? side : 1 - side) && k != 3 || c == 4 && k == 2 + side) v += .7 * w.Data[i * c + k]; s[2 * i + side] = Cut(v / 32768); } return new Wave { Rate = w.Rate, Channels = 2, Data = s }; }

        internal static Wave Wav(byte[] b)
        {
            int kind = 0, channels = 0, rate = 0, bits = 0;
            for (int p = 12; p + 8 <= b.Length; )
            {
                string id = Encoding.ASCII.GetString(b, p, 4); long size = BitConverter.ToUInt32(b, p + 4); p += 8; int left = (int)Math.Min(size, b.Length - p);
                if (id == "fmt " && left >= 16) { kind = BitConverter.ToUInt16(b, p); channels = BitConverter.ToUInt16(b, p + 2); rate = BitConverter.ToInt32(b, p + 4); bits = BitConverter.ToUInt16(b, p + 14); if (kind == 0xfffe && left >= 26) kind = BitConverter.ToUInt16(b, p + 24); }
                if (id == "data")
                {
                    if (channels < 1 || rate < 4000 || rate > 200000 || !(kind == 1 && (bits == 8 || bits == 16 || bits == 24 || bits == 32) || kind == 3 && (bits == 32 || bits == 64))) throw new InvalidDataException("This kind of .wav cannot be read. Save it as a 16-bit .wav.");
                    int step = bits / 8, n = left / step / channels * channels; var s = new short[n];
                    for (int i = 0, k = p; i < n; i++, k += step) s[i] = kind == 3 ? Cut(bits == 32 ? BitConverter.ToSingle(b, k) : BitConverter.ToDouble(b, k)) : bits == 8 ? (short)((b[k] - 128) << 8) : bits == 16 ? BitConverter.ToInt16(b, k) : (short)(b[k + step - 2] | b[k + step - 1] << 8);
                    return new Wave { Rate = rate, Channels = channels, Data = s };
                }
                p += left + (left & 1);
            }
            throw new InvalidDataException("There is no sound in this .wav.");
        }
        static Wave Mp3(byte[] b) { using (var f = new NLayer.MpegFile(new MemoryStream(b))) { int channels = f.Channels, rate = f.SampleRate, n; var all = new List<float>(); var part = new float[4608]; while ((n = f.ReadSamples(part, 0, part.Length)) > 0 && all.Count <= (long)rate * channels * (Longest + 1)) all.AddRange(part.Take(n)); return Of(all, channels, rate); } }
        static Wave Ogg(byte[] b) { using (var f = new NVorbis.VorbisReader(new MemoryStream(b), true)) { int channels = f.Channels, rate = f.SampleRate, n; var all = new List<float>(); var part = new float[4096 / channels * channels]; while ((n = f.ReadSamples(part, 0, part.Length)) > 0 && all.Count <= (long)rate * channels * (Longest + 1)) all.AddRange(part.Take(n)); return Of(all, channels, rate); } }

        /// <summary>A 16-bit .wav, the only kind that BattleREcast reads.</summary>
        public static byte[] Write(Wave w, float volume)
        {
            using (var m = new MemoryStream()) using (var o = new BinaryWriter(m))
            {
                int size = w.Data.Length * 2; o.Write(Encoding.ASCII.GetBytes("RIFF")); o.Write(36 + size); o.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); o.Write(16); o.Write((short)1); o.Write((short)w.Channels); o.Write(w.Rate); o.Write(w.Rate * w.Channels * 2); o.Write((short)(w.Channels * 2)); o.Write((short)16); o.Write(Encoding.ASCII.GetBytes("data")); o.Write(size);
                foreach (short s in w.Data) { float v = s * volume; o.Write((short)(v > 32767 ? 32767 : v < -32768 ? -32768 : v)); } o.Flush(); return m.ToArray();
            }
        }

        /// <summary>What an event plays, in one sound.</summary>
        public static Wave Mix(List<Banks.Part> parts)
        {
            const int rate = 44100; var o = new float[0]; foreach (Banks.Part p in parts) { int from = (int)(p.Delay * rate), n = (int)(p.Wave.Data.Length / p.Wave.Channels / (p.Wave.Rate * p.Speed) * rate); if (o.Length < 2 * (from + n)) Array.Resize(ref o, 2 * (from + n)); for (int i = 0; i < n; i++) { double at = i * (double)p.Wave.Rate * p.Speed / rate; int k = (int)at, last = p.Wave.Data.Length / p.Wave.Channels - 1; float f = (float)(at - k); for (int c = 0; c < 2; c++) { int ch = Math.Min(c, p.Wave.Channels - 1); float a = p.Wave.Data[Math.Min(k, last) * p.Wave.Channels + ch], b = p.Wave.Data[Math.Min(k + 1, last) * p.Wave.Channels + ch]; o[2 * (from + i) + c] += (a + (b - a) * f) * p.Volume; } } }
            return new Wave { Rate = rate, Channels = 2, Data = o.Select(v => (short)Math.Max(-32768, Math.Min(32767, v))).ToArray() };
        }
    }

    class Voices : Sheet
    {
        /// <summary>A sound of the game that can be changed. Number: of the Skylander who says it, -1 when it is a noise, the same for everyone.</summary>
        class Item { public string Event, Label, Key; public int Number = -1; public bool Changed; public override string ToString() { return (Changed ? "*  " : "") + Label; } }
        class Take { public Wave Wave; public string From; }
        class New { public Item Item; public string Who; public List<Take> Takes = new List<Take>(); public int Volume = 100; }
        class Person { public string Name, Bank, Voice; public int Number = -1; public string[] Homes; public List<Item> Items; public bool Changed; public override string ToString() { return (Changed ? "*  " : "") + Name; } }

        readonly float zoom; readonly string[] files; readonly ListBox people, sounds, takes; readonly Label what, about, status; readonly Count volume; readonly Entry title, author, find; readonly FlatButton play, export, add, hear, remove, back; readonly ComboBox which; int kinds; public readonly Stretch Stretch;
        readonly Mixer mixer = new Mixer(); readonly object reading = new object(); Game game; Banks banks; Dictionary<uint, string> where; bool started, filling; int turn; string[][] names; readonly SortedDictionary<string, New> changes = new SortedDictionary<string, New>(StringComparer.Ordinal);

        // One line is shared by the sounds of all these spells
        const string Spell = "Play_Fireball"; readonly HashSet<string> spells = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // The events where a Skylander speaks, said in words
        static readonly string[][] lines = { new[] { "Play_Intro_Taunt", "Before the fight" }, new[] { "SwapIn", "Enters the fight" }, new[] { "SwapOut", "Leaves the fight" }, new[] { "Play_Character_Hit", "Is hit" }, new[] { "Play_OnKnockedOut", "Is knocked out" }, new[] { "Play_OnKnockOut", "Knocks out an enemy" }, new[] { "Play_OnVictory", "Wins" }, new[] { "Play_OnDefeat", "Loses" }, new[] { "Play_OnTie", "Draw" }, new[] { "Play_OnRankUp", "Goes up a rank" }, new[] { "Play_TouchReaction", "Is touched" }, new[] { "Play_Character_Idle", "Waits" }, new[] { "Play_Gear_VO", "Puts on a gear" }, new[] { "Play_Relic_VO", "Plays a relic" }, new[] { Spell, "Plays a spell" }, new[] { "Play_PortalSpell_VO", "Plays a portal spell" }, new[] { "Play_OnCharacterSelect", "Menu: chosen" }, new[] { "Play_OnCharacterLevel", "Menu: goes up a level" }, new[] { "Play_OnCharacterGuilded", "Menu: becomes golden" }, new[] { "Play_OnCharacterOpened", "Menu: is unlocked" } };

        public Voices(float zoom, string[] files)
        {
            this.zoom = zoom; this.files = files; Font = new Font("Arial", 9.75f);
            Say("Who", 24, 4, 200, 20, Skin.Soft); people = List(24, 26, 200, 446); Say("Search", 236, 4, 60, 20, Skin.Soft); find = Box(296, 0, 350); sounds = List(236, 26, 410, 446); sounds.Font = new Font("Arial", 10f);
            what = Say("", 660, 26, 286, 50, Skin.Text); what.Font = new Font("Arial", 13f, FontStyle.Bold); play = Push("PLAY", 660, 80, 139, 38, Skin.Blue, delegate { Hear(); }); export = Push("SAVE AS .WAV...", 807, 80, 139, 38, Skin.Gray, delegate { Export(); }); which = new Drop(); Put(which, 660, 122, 286, 25); which.SelectedIndexChanged += delegate { if (!filling) Words2(); }; about = Say("", 660, 150, 286, 34, Skin.Soft);
            Say("Instead of it", 660, 184, 160, 20, Skin.Soft); takes = List(660, 206, 286, 92); add = Push("ADD A SOUND...", 660, 306, 139, 34, Skin.Blue, delegate { Add(); }); hear = Push("PLAY MINE", 807, 306, 139, 34, Skin.Gray, delegate { HearMine(); }); remove = Push("REMOVE", 660, 348, 139, 30, Skin.Gray, delegate { Remove(); }); back = Push("ORIGINAL", 807, 348, 139, 30, Skin.Gray, delegate { Item i = Now; if (i != null) { changes.Remove(i.Key); Fill(); } });
            Say("Volume %", 660, 390, 80, 20, Skin.Soft); volume = new Count { Minimum = 10, Maximum = 400, Increment = 10, Value = 100 }; Put(volume, 740, 387, 59, 25); volume.ValueChanged += delegate { New n = Mine; if (!filling && n != null) n.Volume = (int)volume.Value; };
            Say("Several sounds: one is chosen each time. .wav, .mp3 or .ogg.", 660, 420, 286, 40, Skin.Soft);
            Say("Name of the mod", 24, 484, 200, 20, Skin.Soft); title = Box(24, 505, 200); title.Text = "MY SOUNDS"; title.MaxLength = 40; Say("Made by", 236, 484, 140, 20, Skin.Soft); author = Box(236, 505, 140); author.MaxLength = 40;
            status = Say("", 390, 494, 262, 56, Skin.Soft); Push("OPEN...", 660, 504, 84, 40, Skin.Gray, delegate { OpenZip(); }); Push("MAKE THE ZIP...", 752, 504, 194, 40, Skin.Blue, delegate { Save(); }).Font = new Font("Arial", 11f, FontStyle.Bold);
            using (var r = new StreamReader(Maker.Resource("events.txt"))) names = r.ReadToEnd().Split('\n').Select(l => l.Trim().Split('\t')).Where(l => l.Length == 2).ToArray();
            using (var r = new StreamReader(Maker.Resource("spell.txt"))) foreach (string l in r.ReadToEnd().Split('\n')) spells.Add(l.Trim());
            people.Items.Add(new Person { Name = "SPELLS AND FIGHT", Homes = new[] { "shared_spells" } }); people.Items.Add(new Person { Name = "MENUS", Homes = new[] { "main_menu_ui" } });
            foreach (ArrayList t in Maker.Talkers.OrderBy(t => (bool)t[5] ? 0 : 1).ThenBy(t => (string)t[0], StringComparer.OrdinalIgnoreCase)) { float n; float.TryParse((string)t[3], NumberStyles.Float, CultureInfo.InvariantCulture, out n); if (people.Items.Cast<Person>().Any(x => x.Name == (string)t[0] && x.Bank == (string)t[1])) continue; people.Items.Add(new Person { Name = (string)t[0], Bank = (string)t[1], Voice = (string)t[2], Number = (int)Math.Round(n), Homes = new[] { ((string)t[1]).ToLower() } }); }
            people.SelectedIndexChanged += delegate { if (!filling) { Fill(); } }; sounds.SelectedIndexChanged += delegate { if (!filling) Show2(); }; sounds.DoubleClick += delegate { Hear(); }; takes.DoubleClick += delegate { HearMine(); }; find.TextChanged += delegate { Fill(); };
            Stretch = new Stretch(this, new Size(Z(970), Z(580)), (r, w, h) => { if (r.Top >= Z(480)) r.Y += h; else if (r.Height > Z(200)) r.Height += h; if (r.Left >= Z(655)) r.X += w; else if (r.Left >= Z(230) && r.Width > Z(200)) r.Width += w; return r; });
            HandleCreated += delegate { if (people.SelectedIndex < 0) Open(); };
        }
        protected override void Dispose(bool all) { if (all) { if (started) mixer.Dispose(); lock (reading) if (game != null) { game.Dispose(); game = null; } } base.Dispose(all); }

        int Z(int v) { return (int)(v * zoom); }
        void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }
        Label Say(string text, int x, int y, int w, int h, Color color) { var l = new Lettering { Text = text, ForeColor = color, UseMnemonic = false }; Put(l, x, y, w, h); return l; }
        Entry Box(int x, int y, int w) { var t = new Entry {  }; Put(t, x, y, w, 25); return t; }
        ListBox List(int x, int y, int w, int h) { var l = new Rows { IntegralHeight = false }; Put(l, x, y, w, h); return l; }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, EventHandler click) { var b = new FlatButton(text, color); b.Click += click; Put(b, x, y, w, h); return b; }
        void Tell(string text, Color c) { Clicks.Said(text); status.Text = text; status.ForeColor = c; }
        void Later(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
        Item Now { get { return sounds.SelectedItem as Item; } } New Mine { get { New n; return Now != null && changes.TryGetValue(Now.Key, out n) ? n : null; } }

        // --- The sounds of the game ----------------------------------------------------------------------

        void Open()
        {
            Tell("Opening the sounds of the game...", Skin.Soft); people.Enabled = false;
            ThreadPool.QueueUserWorkItem(delegate { string wrong = null; try { lock (reading) Ready(); } catch (Exception e) { wrong = e.Message; } Later(delegate { people.Enabled = true; Tell(wrong == null ? "" : "The sounds could not be opened: " + wrong, wrong == null ? Skin.Soft : Skin.Red); if (wrong == null) foreach (Person q in people.Items.Cast<Person>().ToArray()) if (q.Bank != null && empty.Contains(q.Bank)) people.Items.Remove(q); if (wrong == null) people.SelectedIndex = 2 < people.Items.Count ? 2 : 0; }); });
        }
        internal void Ready()
        {
            if (banks != null) return; game = new Game(files); where = new Dictionary<uint, string>(); foreach (string l in System.IO.File.ReadAllLines(Extract.Sounds)) { int t = l.IndexOf('\t'); if (t > 0) where[uint.Parse(l.Substring(0, t))] = l.Substring(t + 1); }
            banks = new Banks(n => game != null && game.Has(n) ? game.Read(n) : null, where); names = names.Where(n => where.ContainsKey(Banks.Hash(n[0]))).ToArray();
            var homes = new HashSet<string>(where.Values.Select(k => k.Substring(k.LastIndexOf('/') + 1)), StringComparer.OrdinalIgnoreCase);
            foreach (Person q in people.Items) if (q.Bank != null && !new[] { q.Bank, q.Voice }.Any(k => !string.IsNullOrEmpty(k) && homes.Contains(k))) empty.Add(q.Bank);
        }

        static string Words(string e, string who) { string s = Regex.Replace(e, "^Play_", "", RegexOptions.IgnoreCase); s = Regex.Replace(s, "([a-z])([A-Z])", "$1 $2").Replace('_', ' ').Trim(); s = Regex.Replace(s, "\\s+", " "); if (who != "" && s.Replace(" ", "").StartsWith(who, StringComparison.OrdinalIgnoreCase)) { int k = 0, n = 0; while (n < who.Length && k < s.Length) if (s[k++] != ' ') n++; if (s.Length - k > 2) s = s.Substring(k).Trim(); } return Extract.Title(s); }

        /// <summary>The sounds of someone: its noises, then what it says.</summary>
        List<Item> Of(Person p)
        {
            if (p.Items != null) return p.Items; var l = new List<Item>(); string own = Regex.Replace(p.Bank ?? "", "[^A-Za-z]", "");
            lock (reading)
            {
                if (p.Bank != null) { banks.Need(p.Bank); banks.Need(p.Voice); }
                if (p.Number >= 0) foreach (string[] n in names) if ((n[0] == Spell || !spells.Contains(n[0])) && banks.Choices(n[0], p.Number).Any(c => c.Mine && banks.Heard(c.Media))) { string[] w = lines.FirstOrDefault(x => x[0] == n[0]); l.Add(new Item { Event = n[0], Number = p.Number, Key = (n[0] == Spell ? "spell" : n[0].ToLowerInvariant()) + "@" + p.Number, Label = "VOICE   " + (w != null ? w[1] : Words(n[0], "")) }); }
                l = l.OrderBy(i => { int k = Array.FindIndex(lines, x => x[0] == i.Event); return k < 0 ? 99 : k; }).ToList();
                foreach (string[] n in names) { string home = where[Banks.Hash(n[0])]; home = home.Substring(home.LastIndexOf('/') + 1).ToLower(); if (!p.Homes.Contains(home) && !p.Homes.Intersect(n[1].Split(',')).Any()) continue; if (banks.Choices(n[0], 0).Any(c => !c.Mine && banks.Heard(c.Media))) l.Add(new Item { Event = n[0], Key = n[0].ToLowerInvariant(), Label = p.Bank == null ? Words(n[0], "") : "SOUND  " + Words(n[0], own) }); }
            }
            return p.Items = l;
        }

        void Fill()
        {
            var p = people.SelectedItem as Person; if (p == null || banks == null) return; Item was = Now; filling = true; string f = find.Text.Trim().ToLower(); List<Item> all = Of(p); foreach (Item i in all) i.Changed = changes.ContainsKey(i.Key); sounds.BeginUpdate(); sounds.Items.Clear(); foreach (Item i in all) if (i.Label.ToLower().Contains(f)) sounds.Items.Add(i); sounds.EndUpdate();
            for (int k = 0; k < people.Items.Count; k++) { var q = (Person)people.Items[k]; bool has = q.Items != null ? q.Items.Any(i => changes.ContainsKey(i.Key)) : changes.Keys.Any(c => q.Number >= 0 && c.EndsWith("@" + q.Number)); if (has != q.Changed) { q.Changed = has; people.Items[k] = q; } } people.SelectedItem = p;
            if (was != null && sounds.Items.Contains(was)) sounds.SelectedItem = was; else if (sounds.Items.Count > 0) sounds.SelectedIndex = 0; filling = false; Show2(); if (all.Count == 0) Tell("The game has no sound for " + p.Name + ".", Skin.Soft); else if (status.Text.StartsWith("The game has no")) Tell("", Skin.Soft);
        }

        void Show2()
        {
            Item i = Now; New n = Mine; filling = true; foreach (Control c in new Control[] { play, export, add }) c.Enabled = i != null; hear.Enabled = remove.Enabled = back.Enabled = volume.Enabled = n != null; what.Text = i == null ? "" : Regex.Replace(i.Label, "^(VOICE|SOUND) +", ""); takes.Items.Clear(); if (n != null) { foreach (Take t in n.Takes) takes.Items.Add(t.From + "   (" + (t.Wave.Data.Length / t.Wave.Channels / (float)t.Wave.Rate).ToString("0.0", CultureInfo.InvariantCulture) + " s)"); takes.SelectedIndex = 0; volume.Value = Math.Max(volume.Minimum, Math.Min(volume.Maximum, n.Volume)); } else volume.Value = 100;
            about.Text = ""; if (i != null) lock (reading) { var c = banks.Choices(i.Event, Math.Max(0, i.Number)); about.Text = i.Number >= 0 ? (c.Any(x => !x.Mine) ? (i.Event == Spell ? "The same for every spell; the noise of the spell stays." : "The noise that goes with it stays.") : "") : (People().Any(p => banks.Choices(i.Event, p).Any(x => x.Mine)) ? "Skylanders also speak with this one: your sound takes the place of everything." : ""); }
            // Each sound of this moment, to hear and save them all or only one
            which.Items.Clear(); kinds = 0; if (i != null) lock (reading) { bool together = i.Number < 0 && banks.Play(i.Event, 0).Count > 1; kinds = banks.Choices(i.Event, Math.Max(0, i.Number)).Where(x => x.Mine == i.Number >= 0 && banks.Heard(x.Media)).Select(x => x.Media).Distinct().Count(); string word = i.Number >= 0 ? "Line " : "Sound "; if (kinds > 1) which.Items.Add(together ? "All, together and one by one" : "All " + kinds + ", one after the other"); if (kinds > 1 && together) which.Items.Add("Together, as in the game"); for (int k = 1; k <= kinds; k++) which.Items.Add(word + k + " of " + kinds); together2 = together && kinds > 1; }
            which.Enabled = kinds > 1; if (which.Items.Count > 0) which.SelectedIndex = 0; Words2(); filling = false;
        }
        bool together2; void Words2() { bool all = kinds > 1 && which.SelectedIndex == 0; play.Text = all ? "PLAY ALL" : "PLAY"; export.Text = all ? "SAVE ALL..." : "SAVE AS .WAV..."; }
        /// <summary>What is chosen in the list: everything, or one of them.</summary>
        List<List<Banks.Part>> Chosen(Item i, int at) { List<List<Banks.Part>> l; lock (reading) l = banks.All(i.Event, i.Number); return kinds > 1 && at > 0 && at <= l.Count ? new List<List<Banks.Part>> { l[at - 1] } : l; }
        IEnumerable<float> People() { return new float[] { 59, 24, 69, 60, 63, 64, 47, 35 }; }

        readonly HashSet<string> empty = new HashSet<string>();
        void Sing(List<Banks.Part> p) { if (!started) { started = true; mixer.Start(); } mixer.Clear(); foreach (Banks.Part x in p) x.Loop = false; mixer.Add(p, this); }
        void Hear() { Item i = Now; if (i == null || banks == null) return; int me = ++turn, at = which.SelectedIndex; ThreadPool.QueueUserWorkItem(delegate { try { var p = Banks.Row(Chosen(i, at)); if (me == turn) Sing(p); } catch (Exception) { } }); }
        void HearMine() { New n = Mine; if (n == null) return; Take t = n.Takes[Math.Max(0, takes.SelectedIndex)]; ++turn; Sing(new List<Banks.Part> { new Banks.Part { Wave = t.Wave, Volume = n.Volume / 100f } }); }

        void Export()
        {
            Item i = Now; if (i == null) return; using (var d = new SaveFileDialog { Filter = "Sound|*.wav", FileName = Regex.Replace(i.Key.Replace("play_", ""), "@.*$", "_" + Regex.Replace(((Person)people.SelectedItem).Name.ToLowerInvariant(), "[^a-z0-9]+", "_")) + ".wav" }) if (d.ShowDialog(this) == DialogResult.OK) try { int n = Export2(i, which.SelectedIndex, d.FileName); if (n == 0) Tell("Nothing to save.", Skin.Red); else Tell(n == 1 ? "Saved: " + Path.GetFileName(d.FileName) : n + " files saved: " + Path.GetFileNameWithoutExtension(d.FileName) + "_1.wav to _" + n + ".wav", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); }
        }
        int Export2(Item i, int at, string path)
        {
            var all = Chosen(i, at); string start = Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path)); if (all.Count > 1) for (int k = 1; k <= all.Count; k++) if (System.IO.File.Exists(start + "_" + k + ".wav") && !Theme.Ask(this, "Replace " + Path.GetFileName(start) + "_" + k + ".wav and those that follow?")) return 0; else if (System.IO.File.Exists(start + "_" + k + ".wav")) break;
            for (int k = 0; k < all.Count; k++) System.IO.File.WriteAllBytes(all.Count == 1 ? path : start + "_" + (k + 1) + ".wav", AudioFile.Write(AudioFile.Mix(all[k]), 1)); return all.Count;
        }

        // --- Those of the player -------------------------------------------------------------------------

        void Add()
        {
            Item i = Now; if (i == null) return; using (var d = new OpenFileDialog { Filter = "Sounds|*.wav;*.mp3;*.ogg", Multiselect = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return; string wrong = null; int good = 0;
                foreach (string f in d.FileNames) try { Put2(i, AudioFile.Read(System.IO.File.ReadAllBytes(f)), Path.GetFileName(f)); good++; } catch (Exception e) { wrong = Path.GetFileName(f) + ": " + e.Message; }
                Fill(); if (wrong != null) Tell(wrong, Skin.Red); else Tell(good == 1 ? "Added." : good + " sounds added.", Skin.Green); if (takes.Items.Count > 0) takes.SelectedIndex = takes.Items.Count - 1;
            }
        }
        internal void Put2(object item, Wave w, string from) { var i = (Item)item; New n; if (!changes.TryGetValue(i.Key, out n)) changes[i.Key] = n = new New { Item = i, Who = people.SelectedItem is Person ? ((Person)people.SelectedItem).Name : "" }; if (n.Takes.Count >= 9) throw new InvalidDataException("9 sounds at most for one."); n.Takes.Add(new Take { Wave = w, From = from }); }
        void Remove() { New n = Mine; if (n == null) return; n.Takes.RemoveAt(Math.Max(0, takes.SelectedIndex)); if (n.Takes.Count == 0) changes.Remove(Now.Key); Fill(); }

        const string Place = "sounds/replaced/";
        void Save()
        {
            string name = Maker.Line(title.Text); if (changes.Count == 0) { Tell("Nothing is changed yet.", Skin.Red); return; } if (name == "") { Tell("Give the mod a name.", Skin.Red); return; }
            using (var d = new SaveFileDialog { Filter = "Mod|*.zip", FileName = Regex.Replace(name, "[^A-Za-z0-9._-]+", "_") + ".zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Pack2(d.FileName, name); Tell("Done: " + Path.GetFileName(d.FileName) + ". It holds code, so turn it on in MODS. Needs BattleREcast 1.18.", Skin.Green); } catch (Exception e) { Tell("Not saved: " + e.Message, Skin.Red); } }
        }
        internal void Pack2(string path, string name)
        {
            string temp = path + ".tmp", who = string.Join(", ", changes.Values.Select(n => n.Who).Where(w => w != "").Select(w => Extract.Title(w)).Distinct().ToArray()), about = changes.Count + (changes.Count == 1 ? " other sound" : " other sounds") + (who == "" ? "" : ": " + who); if (about.Length > 200) about = about.Substring(0, 197) + "...";
            using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Maker.Put(z, "mod.txt", Encoding.UTF8.GetBytes("name=" + name + "\nauthor=" + Maker.Line(author.Text) + "\nversion=1.0\nabout=" + about + "\n")); Maker.Put(z, "mod.png", Picture());
                foreach (var c in changes) for (int k = 0; k < c.Value.Takes.Count; k++) Maker.Put(z, Place + c.Key + (k == 0 ? "" : "#" + (k + 1)) + ".wav", AudioFile.Write(c.Value.Takes[k].Wave, c.Value.Volume / 100f));
                if (changes.Keys.Any(k => k.StartsWith("spell@"))) Maker.Put(z, Place + "spell.txt", Encoding.UTF8.GetBytes(string.Join("\n", spells.ToArray())));
                using (Stream s = Maker.Resource("voices.dll")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "code/voices.dll", b); }
            }
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path); System.IO.File.Move(temp, path);
        }
        // Bars, like the drawing of a sound
        byte[] Picture()
        {
            using (var b = new Bitmap(512, 512)) { using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(Skin.Night); short[] d = changes.Values.First().Takes[0].Wave.Data; float top = d.Select(v => Math.Abs((float)v)).Max() + 1; for (int i = 0; i < 24; i++) { float h = 14 + 400 * Enumerable.Range(0, 200).Select(k => Math.Abs((float)d[(int)((i + k / 200f) * (d.Length - 1) / 24)])).Max() / top; using (var q = new SolidBrush(i % 3 == 1 ? Skin.Sun : Skin.Sky)) g.FillRectangle(q, 28 + 19 * i, 256 - h / 2, 11, h); } } return Maker.Png(b); }
        }

        void OpenZip() { using (var d = new OpenFileDialog { Filter = "Mod|*.zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Load2(d.FileName); Tell("Opened.", Skin.Green); } catch (Exception e) { Tell(e.Message, Skin.Red); } } }
        internal void Load2(string path)
        {
            string words = ""; var read = new SortedDictionary<string, New>(StringComparer.Ordinal);
            using (ZipArchive z = ZipFile.OpenRead(path)) foreach (ZipArchiveEntry e in z.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal)) if (e.FullName == "mod.txt" || e.FullName.StartsWith(Place) && e.FullName.EndsWith(".wav")) using (Stream s = e.Open()) using (var m = new MemoryStream())
                    {
                        s.CopyTo(m); if (e.FullName == "mod.txt") { words = Encoding.UTF8.GetString(m.ToArray()); continue; } string key = e.FullName.Substring(Place.Length, e.FullName.Length - Place.Length - 4); int cut = key.IndexOf('#'); if (cut > 0) key = key.Substring(0, cut);
                        New n; if (!read.TryGetValue(key, out n)) { int at = key.IndexOf('@'), number = -1; if (at > 0) int.TryParse(key.Substring(at + 1), out number); Person p = people.Items.Cast<Person>().FirstOrDefault(x => number >= 0 && x.Number == number); read[key] = n = new New { Item = new Item { Key = key }, Who = p == null ? "" : p.Name }; } n.Takes.Add(new Take { Wave = AudioFile.Read(m.ToArray()), From = Path.GetFileName(e.FullName) });
                    }
            if (read.Count == 0) throw new InvalidDataException("This .zip holds no sounds made here."); changes.Clear(); foreach (var r in read) changes[r.Key] = r.Value; Func<string, string> word = k => { Match m = Regex.Match(words, "^" + k + "=(.*)$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : ""; }; title.Text = word("name"); author.Text = word("author");
            Person first = people.Items.Cast<Person>().FirstOrDefault(x => x.Number >= 0 && changes.Keys.Any(k => k.EndsWith("@" + x.Number))); if (first != null) people.SelectedItem = first; Fill();
        }
    }
}
