// The MUSIC page: the player's own musics, one or many, in one mod. BattleREcast lists the .ogg files of mods/music in the MUSIC choice of Free Play.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>A music, still as the file of the player: it is only read to be heard, or to make the zip.</summary>
    class Track
    {
        public byte[] File; public string From, Name; public int Volume = 100; public float Seconds; public bool Ogg; public int Channels;
        /// <summary>Its .ogg can go in the zip as it is, without any loss.</summary>
        public bool Same { get { return Ogg && Channels <= 2 && Volume == 100; } }
        public static string Time(float s) { int n = (int)Math.Round(s); return n / 60 + ":" + (n % 60).ToString("00"); }

        public static Track Read(byte[] b, string from)
        {
            using (var s = new Flow(b)) { if (s.Seconds < 1) throw new InvalidDataException("This track is empty."); if (s.Seconds > 900) throw new InvalidDataException("This track is too long: 15 minutes at most."); return new Track { File = b, From = from, Ogg = s.Ogg, Channels = s.Channels, Seconds = s.Seconds }; }
        }

        /// <summary>The whole music, to be heard.</summary>
        public Wave Hear()
        {
            using (var s = new Flow(File)) { var all = new MemoryStream(); var part = new float[4608 * s.Channels]; int n, count = 0; short[] o = new short[Math.Max(4608, (int)(s.Seconds * s.Rate) + 4608) * 2]; while ((n = s.Read(part)) > 0) { if (o.Length < 2 * (count + n)) Array.Resize(ref o, 2 * (count + n) * 3 / 2); for (int i = 0; i < n; i++, count++) { o[2 * count] = Short(s.Left(part, i)); o[2 * count + 1] = Short(s.Right(part, i)); } } Array.Resize(ref o, 2 * count); return new Wave { Rate = s.Rate, Channels = 2, Data = o }; }
        }
        static short Short(float v) { v *= 32767; return (short)(v > 32767 ? 32767 : v < -32768 ? -32768 : Math.Round(v)); }

        /// <summary>The .ogg for the game, always stereo.</summary>
        public byte[] Make(Func<bool> stop)
        {
            if (Same) return File;
            using (var s = new Flow(File)) using (var o = new MemoryStream())
            {
                var info = OggVorbisEncoder.VorbisInfo.InitVariableBitRate(2, s.Rate, 0.6001f); var pages = new OggVorbisEncoder.OggStream(1);
                pages.PacketIn(OggVorbisEncoder.HeaderPacketBuilder.BuildInfoPacket(info)); pages.PacketIn(OggVorbisEncoder.HeaderPacketBuilder.BuildCommentsPacket(new OggVorbisEncoder.Comments())); pages.PacketIn(OggVorbisEncoder.HeaderPacketBuilder.BuildBooksPacket(info));
                Action<bool> write = all => { OggVorbisEncoder.OggPage p; while (pages.PageOut(out p, all)) { o.Write(p.Header, 0, p.Header.Length); o.Write(p.Body, 0, p.Body.Length); } }; write(true);
                var state = OggVorbisEncoder.ProcessingState.Create(info); var part = new float[1024 * s.Channels]; var two = new[] { new float[1024], new float[1024] }; float gain = Volume / 100f; int n;
                Action packets = () => { OggVorbisEncoder.OggPacket p; while (!pages.Finished && state.PacketOut(out p)) { pages.PacketIn(p); write(false); } };
                while ((n = s.Read(part)) > 0) { if (stop()) return null; for (int i = 0; i < n; i++) { two[0][i] = Cut(s.Left(part, i) * gain); two[1][i] = Cut(s.Right(part, i) * gain); } state.WriteData(two, n); packets(); }
                state.WriteEndOfStream(); packets(); write(true); return o.ToArray();
            }
        }
        static float Cut(float v) { return v > 1 ? 1 : v < -1 ? -1 : v; }

        /// <summary>The name of the file, and the one that Free Play shows: capital letters without accents, and nothing that an address does not like.</summary>
        public static string Clean(string s)
        {
            var o = new StringBuilder(); foreach (char c in s.Normalize(NormalizationForm.FormD)) { if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '\'' || c == '\u2019') continue; char u = char.ToUpperInvariant(c); o.Append(u >= 'A' && u <= 'Z' || u >= '0' && u <= '9' || u == '-' ? u : ' '); }
            string t = Regex.Replace(o.ToString(), " +", " ").Trim(' ', '-'); if (t.StartsWith("AMB ")) t = "AMB" + t.Substring(4);      // the game hides AMB_, its background sounds
            return t.Length > 28 ? t.Substring(0, 28).Trim(' ', '-') : t;
        }
    }

    /// <summary>A .mp3, .ogg or .wav read little by little.</summary>
    class Flow : IDisposable
    {
        readonly NLayer.MpegFile mp3; readonly NVorbis.VorbisReader ogg; readonly Wave wav; int at; public readonly int Channels, Rate; public readonly float Seconds; public readonly bool Ogg;
        public Flow(byte[] b)
        {
            string head = Encoding.ASCII.GetString(b, 0, Math.Min(4, b.Length)), kind = b.Length > 12 ? Encoding.ASCII.GetString(b, 4, 4) : "";
            if (head == "RIFF") { wav = AudioFile.Wav(b); Channels = wav.Channels; Rate = wav.Rate; Seconds = wav.Data.Length / wav.Channels / (float)wav.Rate; }
            else if (head == "OggS") { try { ogg = new NVorbis.VorbisReader(new MemoryStream(b), true); } catch (Exception) { throw new InvalidDataException("This .ogg cannot be read (it may be Opus). Save it as an .mp3."); } Ogg = true; Channels = ogg.Channels; Rate = ogg.SampleRate; Seconds = (float)ogg.TotalTime.TotalSeconds; }
            else if (head.StartsWith("ID3") || b.Length > 2 && b[0] == 0xff && (b[1] & 0xe0) == 0xe0 && (b[1] & 6) != 0) { mp3 = new NLayer.MpegFile(new MemoryStream(b)); Channels = mp3.Channels; Rate = mp3.SampleRate; Seconds = (float)mp3.Duration.TotalSeconds; }
            else throw new InvalidDataException(kind == "ftyp" ? "This is an .m4a or a video. Save it as an .mp3 first." : head == "fLaC" ? "This is a .flac. Save it as a .wav or an .mp3 first." : "This file is not an .mp3, an .ogg or a .wav.");
            if (Rate < 8000 || Rate > 192000 || Channels < 1) throw new InvalidDataException("This file cannot be read.");
        }
        /// <summary>How many moments were read, a value for each channel.</summary>
        public int Read(float[] to)
        {
            if (mp3 != null) return Whole(to, (i, n) => mp3.ReadSamples(to, i, n)); if (ogg != null) return Whole(to, (i, n) => ogg.ReadSamples(to, i, n));
            int k = Math.Min(to.Length, wav.Data.Length - at); for (int i = 0; i < k; i++) to[i] = wav.Data[at + i] / 32768f; at += k; return k / Channels;
        }
        int Whole(float[] to, Func<int, int, int> read) { int i = 0, n; while (i < to.Length && (n = read(i, to.Length - i)) > 0) i += n; return i / Channels; }
        // More than two: the middle and the others are shared between both
        public float Left(float[] f, int i) { return Side(f, i * Channels, 0); } public float Right(float[] f, int i) { return Side(f, i * Channels, 1); }
        float Side(float[] f, int p, int side)
        {
            if (Channels == 1) return f[p]; if (Channels == 2) return f[p + side]; if (Channels == 4) return f[p + side] + 0.7f * f[p + 2 + side];
            bool other = Ogg; int rear = other || Channels == 5 ? 3 : 4; float v = f[p + (side == 0 ? 0 : other ? 2 : 1)] + 0.7f * f[p + (other ? 1 : 2)]; return Channels >= 5 ? v + 0.7f * f[p + rear + side] : v;      // Vorbis puts the middle second
        }
        public void Dispose() { if (mp3 != null) mp3.Dispose(); if (ogg != null) ogg.Dispose(); }
    }

    class Musics : Sheet
    {
        readonly float zoom; readonly ListBox list; readonly Label about, status; readonly Entry name, title, author; readonly Count volume; readonly FlatButton play, end, remove, make; readonly Tick each; public readonly Stretch Stretch;
        internal readonly List<Track> tracks = new List<Track>(); readonly Mixer mixer = new Mixer(); bool started, filling, busy, closed; int turn; Track heard; Wave wave; bool playing;

        public Musics(float zoom)
        {
            this.zoom = zoom; Font = new Font("Arial", 9.75f); AllowDrop = true;
            Say("Your music (.mp3, .ogg or .wav). You can also drop files here.", 24, 4, 560, 20, Skin.Soft); list = new Rows { IntegralHeight = false, Font = new Font("Arial", 10f), AllowDrop = true, SelectionMode = SelectionMode.One }; Put(list, 24, 26, 576, 386);
            Push("ADD MUSIC...", 24, 424, 150, 40, Skin.Blue, Add).Font = new Font("Arial", 10f, FontStyle.Bold); Push("ADD A FOLDER...", 182, 424, 140, 40, Skin.Gray, Folder); remove = Push("REMOVE", 478, 424, 122, 40, Skin.Gray, Remove);
            Say("Name in the game", 624, 4, 300, 20, Skin.Soft); name = Box(624, 26, 322); name.MaxLength = 28; about = Say("", 624, 60, 322, 64, Skin.Text);
            play = Push("PLAY", 624, 132, 100, 38, Skin.Blue, () => Hear(false)); end = Push("HEAR THE END AND START", 732, 132, 214, 38, Skin.Gray, () => Hear(true)); Say("Volume %", 624, 186, 80, 20, Skin.Soft); volume = new Count { Minimum = 10, Maximum = 300, Increment = 10, Value = 100 }; Put(volume, 704, 183, 64, 25);
            Say("In the game", 624, 232, 322, 20, Skin.Gold); Say("In FREE PLAY, tap MUSIC: yours come after those of the game, in alphabetical order. A track starts again when it ends: it is best when its end leads to its start.", 624, 254, 322, 76, Skin.Text); Say("All your tracks go in the same zip, and make one mod.", 624, 334, 322, 40, Skin.Soft);
            Say("Name of the mod", 24, 484, 200, 20, Skin.Soft); title = Box(24, 505, 200); title.Text = "MY MUSIC"; title.MaxLength = 40; Say("Made by", 236, 484, 140, 20, Skin.Soft); author = Box(236, 505, 140); author.MaxLength = 40;
            each = new Tick { Text = "One zip for each track", Font = new Font("Arial", 10f) }; Put(each, 24, 538, 260, 26); each.CheckedChanged += delegate { title.Enabled = !each.Checked; };
            status = Say("", 390, 494, 262, 66, Skin.Soft); Push("OPEN...", 660, 504, 84, 40, Skin.Gray, OpenZip); make = Push("MAKE THE ZIP...", 752, 504, 194, 40, Skin.Blue, Save); make.Font = new Font("Arial", 11f, FontStyle.Bold);
            list.SelectedIndexChanged += delegate { if (!filling) Show2(); }; list.DoubleClick += delegate { Hear(false); }; list.KeyDown += (o, e) => { if (e.KeyCode == Keys.Delete) Remove(); };
            name.TextChanged += delegate { Track t = Now; if (filling || t == null) return; t.Name = Track.Clean(name.Text); Row(); }; volume.ValueChanged += delegate { Track t = Now; if (!filling && t != null) { t.Volume = (int)volume.Value; Row(); if (playing) Quiet(); } };
            foreach (Control c in new Control[] { this, list }) { c.DragEnter += (o, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; }; c.DragDrop += (o, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Bring(f.SelectMany(x => Directory.Exists(x) ? Inside(x) : new[] { x }).ToArray()); }; }
            Stretch = new Stretch(this, new Size(Z(970), Z(580)), (r, w, h) => { if (r.Top >= Z(415)) r.Y += h; else if (r.Height > Z(200)) r.Height += h; if (r.Left >= Z(615)) r.X += w; else if (r.Width > Z(500)) r.Width += w; return r; }); Show2();
            VisibleChanged += delegate { if (!Visible) Quiet(); };
        }
        protected override void Dispose(bool all) { closed = true; if (all && started) mixer.Dispose(); base.Dispose(all); }

        int Z(int v) { return (int)(v * zoom); }
        void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }
        Label Say(string text, int x, int y, int w, int h, Color color) { var l = new Lettering { Text = text, ForeColor = color, UseMnemonic = false }; Put(l, x, y, w, h); return l; }
        Entry Box(int x, int y, int w) { var t = new Entry(); Put(t, x, y, w, 25); return t; }
        FlatButton Push(string text, int x, int y, int w, int h, Color color, Action click) { var b = new FlatButton(text, color); b.Click += delegate { click(); }; Put(b, x, y, w, h); return b; }
        void Tell(string text, Color c) { Clicks.Said(text); status.Text = text; status.ForeColor = c; }
        void Later(Action a) { try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { } }
        Track Now { get { int i = list.SelectedIndex; return i >= 0 && i < tracks.Count ? tracks[i] : null; } }
        static string Words(Track t, int i) { return (i + 1) + ".   " + (t.Name == "" ? "(no name)" : t.Name) + "    " + Track.Time(t.Seconds) + (t.Volume == 100 ? "" : "    " + t.Volume + "%"); }

        void Fill(int at) { filling = true; list.Items.Clear(); for (int i = 0; i < tracks.Count; i++) list.Items.Add(Words(tracks[i], i)); if (tracks.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(at, tracks.Count - 1)); filling = false; Show2(); }
        void Row() { int i = list.SelectedIndex; if (i < 0) return; filling = true; list.Items[i] = Words(tracks[i], i); list.SelectedIndex = i; filling = false; }
        void Show2()
        {
            Track t = Now; filling = true; if (playing && t != heard) Quiet(); name.Enabled = volume.Enabled = play.Enabled = end.Enabled = t != null; remove.Enabled = t != null && !busy; name.Text = t == null ? "" : t.Name; volume.Value = t == null ? 100 : t.Volume;
            about.Text = t == null ? "Add a track to begin." : t.From + "\n" + Track.Time(t.Seconds) + ", " + (t.File.Length / 1048576f).ToString("0.0", CultureInfo.InvariantCulture) + " MB" + (t.Seconds > 480 ? "\nLong: it may not start on a small phone." : ""); filling = false;
        }

        // --- Adding --------------------------------------------------------------------------------------

        static readonly string[] Kinds = { ".mp3", ".ogg", ".wav" };
        static string[] Inside(string folder) { try { return Directory.GetFiles(folder).Where(f => Kinds.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToArray(); } catch (Exception) { return new string[0]; } }
        void Add() { using (var d = new OpenFileDialog { Filter = "Musics|*.mp3;*.ogg;*.wav|All files|*.*", Multiselect = true }) if (d.ShowDialog(this) == DialogResult.OK) Bring(d.FileNames); }
        void Folder() { using (var d = new FolderBrowserDialog { Description = "All the .mp3, .ogg and .wav of this folder will be added.", ShowNewFolderButton = false }) { if (d.ShowDialog(this) != DialogResult.OK) return; string[] f = Inside(d.SelectedPath); if (f.Length == 0) Tell("There is no .mp3, .ogg or .wav in this folder.", Skin.Red); else Bring(f); } }
        internal void Bring(string[] files)
        {
            if (busy || files.Length == 0) return; Work(true); Tell(files.Length == 1 ? "Reading..." : "Reading " + files.Length + " tracks...", Skin.Soft);
            ThreadPool.QueueUserWorkItem(delegate
            {
                var got = new List<Track>(); var wrong = new List<string>(); foreach (string f in files) { if (closed) return; try { got.Add(Track.Read(System.IO.File.ReadAllBytes(f), Path.GetFileName(f))); } catch (Exception e) { wrong.Add(Path.GetFileName(f) + ": " + e.Message); } }
                Later(delegate { foreach (Track t in got) { t.Name = Free(Track.Clean(Path.GetFileNameWithoutExtension(t.From)), null); tracks.Add(t); } Work(false); Fill(got.Count > 0 ? tracks.Count - got.Count : list.SelectedIndex); if (wrong.Count > 0) Tell((wrong.Count > 1 ? wrong.Count + " files not added. " : "") + wrong[0], Skin.Red); else Tell(got.Count == 1 ? "Added." : got.Count + " tracks added.", Skin.Green); });
            });
        }
        /// <summary>A name that no other music has.</summary>
        string Free(string s, Track but) { if (s == "") s = "MUSIC"; string t = s; for (int n = 2; tracks.Any(x => x != but && x.Name == t); n++) t = (s.Length > 25 ? s.Substring(0, 25).Trim() : s) + " " + n; return t; }
        void Remove() { int i = list.SelectedIndex; if (i < 0 || busy) return; Quiet(); if (tracks[i] == heard) { heard = null; wave = null; } tracks.RemoveAt(i); Fill(i); }
        void Work(bool on) { busy = on; make.Enabled = !on; Show2(); }

        // --- Hearing -------------------------------------------------------------------------------------

        void Quiet() { turn++; if (started) mixer.Clear(); playing = false; play.Text = "PLAY"; }
        void Hear(bool last)
        {
            Track t = Now; if (t == null) return; bool stop = playing && !last; Quiet(); if (stop) return; int me = turn;
            if (t == heard && wave != null) { Sing(t, last); return; } play.Text = "WAIT..."; heard = null; wave = null;
            ThreadPool.QueueUserWorkItem(delegate { Wave w = null; string wrong = null; try { w = t.Hear(); } catch (Exception e) { wrong = e.Message; } Later(delegate { if (me != turn) return; play.Text = "PLAY"; if (w == null) { Tell("This track cannot be heard: " + wrong, Skin.Red); return; } heard = t; wave = w; Sing(t, last); }); });
        }
        // It goes round, as in the game
        void Sing(Track t, bool last) { if (!started) { started = true; mixer.Start(); } playing = true; play.Text = "STOP"; mixer.Add(new[] { new Banks.Part { Wave = wave, Loop = true, Volume = t.Volume / 100f, Delay = last ? -Math.Max(0, wave.Data.Length / 2 / (float)wave.Rate - 6) : 0 } }, this); }

        // --- The zip -------------------------------------------------------------------------------------

        static string FileName(string s) { return Regex.Replace(s, "[^A-Za-z0-9._-]+", "_"); }
        void Save()
        {
            if (tracks.Count == 0) { Tell("Add a track first.", Skin.Red); return; } int none = tracks.FindIndex(t => t.Name == ""); if (none >= 0) { list.SelectedIndex = none; Tell("Give this track a name.", Skin.Red); return; }
            for (int i = 0; i < tracks.Count; i++) if (tracks.Take(i).Any(t => t.Name.Equals(tracks[i].Name, StringComparison.OrdinalIgnoreCase))) { list.SelectedIndex = i; Tell("Two tracks have the same name.", Skin.Red); return; }
            string word = Maker.Line(title.Text), who = Maker.Line(author.Text), path;
            if (each.Checked) { using (var d = new FolderBrowserDialog { Description = "Where to put the " + tracks.Count + (tracks.Count == 1 ? " zip." : " zips.") }) { if (d.ShowDialog(this) != DialogResult.OK) return; path = d.SelectedPath; } }
            else { if (word == "") { Tell("Give the mod a name.", Skin.Red); return; } using (var d = new SaveFileDialog { Filter = "Mod|*.zip", FileName = FileName(word) + ".zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; path = d.FileName; } }
            Work(true); bool apart = each.Checked; Track[] all = tracks.Select(t => new Track { File = t.File, Name = t.Name, Volume = t.Volume, Ogg = t.Ogg, Channels = t.Channels, Seconds = t.Seconds, From = t.From }).ToArray(); Tell("Making " + all.Length + (all.Length == 1 ? " track..." : " tracks..."), Skin.Soft);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string wrong = null; try { Pack2(path, word, who, all, apart, n => Later(delegate { if (busy) { status.Text = "Making the tracks: " + n + " of " + all.Length + "..."; status.ForeColor = Skin.Soft; } })); } catch (AggregateException e) { wrong = e.Flatten().InnerExceptions[0].Message; } catch (Exception e) { wrong = e.Message; }
                Later(delegate { Work(false); if (wrong != null) Tell("Not saved: " + wrong, Skin.Red); else Tell(apart ? "Done: " + all.Length + (all.Length == 1 ? " zip" : " zips") + " in " + Path.GetFileName(path) + "." : "Done: " + Path.GetFileName(path) + ", " + all.Length + (all.Length == 1 ? " track." : " tracks."), Skin.Green); });
            });
        }
        internal void Pack2(string path, string word, string who, Track[] all, bool apart, Action<int> say)
        {
            var made = new byte[all.Length][]; int done = 0; Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1)) }, i => { byte[] b = all[i].Make(() => closed); if (b == null) throw new OperationCanceledException(); made[i] = b; say(Interlocked.Increment(ref done)); });
            if (!apart) { One(path, word, who, all, made); return; } for (int i = 0; i < all.Length; i++) One(Path.Combine(path, FileName(all[i].Name) + ".zip"), all[i].Name, who, new[] { all[i] }, new[] { made[i] });
        }
        static void One(string path, string word, string who, Track[] all, byte[][] made)
        {
            string temp = path + ".tmp", about = (all.Length == 1 ? "1 track" : all.Length + " tracks") + " for Free Play: " + string.Join(", ", all.Select(t => t.Name).ToArray()); if (about.Length > 200) about = about.Substring(0, 197) + "...";
            using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create)) { Maker.Put(z, "mod.txt", Encoding.UTF8.GetBytes("name=" + word + "\nauthor=" + who + "\nversion=1.0\nabout=" + about + "\n")); for (int i = 0; i < all.Length; i++) Maker.Put(z, "music/" + all[i].Name.Replace(' ', '_') + ".ogg", made[i]); }
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path); System.IO.File.Move(temp, path);
        }

        void OpenZip() { if (busy) return; using (var d = new OpenFileDialog { Filter = "Mod|*.zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; try { Load2(d.FileName); Tell("Opened.", Skin.Green); } catch (Exception e) { Tell(e.Message, Skin.Red); } } }
        internal void Load2(string path)
        {
            var read = new List<Track>(); string words = "";
            using (ZipArchive z = ZipFile.OpenRead(path))
            {
                Func<ZipArchiveEntry, byte[]> all = e => { using (Stream s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }; ZipArchiveEntry t = z.GetEntry("mod.txt"); if (t != null) words = Encoding.UTF8.GetString(all(t));
                foreach (var g in z.Entries.Where(e => e.FullName.StartsWith("music/") && Kinds.Contains(Path.GetExtension(e.Name).ToLowerInvariant())).GroupBy(e => Path.GetFileNameWithoutExtension(e.Name))) { ZipArchiveEntry e = g.OrderBy(x => x.Name.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) ? 0 : 1).First(); Track q = Track.Read(all(e), e.Name); q.Name = g.Key.Replace('_', ' '); read.Add(q); }
            }
            if (read.Count == 0) throw new InvalidDataException("This .zip holds no music."); Quiet(); heard = null; wave = null; tracks.Clear(); tracks.AddRange(read); Func<string, string> word = k => { Match m = Regex.Match(words, "^" + k + "=(.*)$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : ""; }; if (word("name") != "") title.Text = word("name"); author.Text = word("author"); Fill(0);
        }
    }
}
