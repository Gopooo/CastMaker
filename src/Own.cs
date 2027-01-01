// What belongs to a new character: what it says, and the cards that only it can play.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>The voice of a new character. The names are those of the files that BattleREcast reads in sounds/(voice)/: SwapIn.wav, SwapIn_2.wav...</summary>
    class Voice
    {
        public class Take { public Wave Wave; public string From; }
        public class Moment { public string File, Event, Name, Tip; public bool More; }
        public static readonly Moment[] Moments =
        {
            new Moment { File = "SwapIn", Event = "SwapIn", Name = "Enters the fight", Tip = "Its line when it comes in. One short sentence, about 2 seconds." },
            new Moment { File = "SwapOut", Event = "SwapOut", Name = "Leaves the fight", Tip = "Another Skylander takes its place. A few words, about 1 second." },
            new Moment { File = "Character_Hit", Event = "Play_Character_Hit", Name = "Is hit", Tip = "A short cry, less than 1 second. It is heard often: add 2 or 3 different ones." },
            new Moment { File = "OnKnockedOut", Event = "Play_OnKnockedOut", Name = "Is knocked out", Tip = "A longer cry, 1 to 2 seconds." },
            new Moment { File = "OnRankUp", Event = "Play_OnRankUp", Name = "Goes up a rank", Tip = "It becomes stronger: proud or happy words, about 2 seconds." },
            new Moment { File = "TouchReaction", Event = "Play_TouchReaction", Name = "Is touched", Tip = "The player taps on it. A laugh, a surprise, a joke." },
            new Moment { File = "Spell", Event = "Play_Fireball", Name = "Plays a spell", Tip = "Said for every spell. An effort or a short shout, 1 second. Add 2 or 3 different ones." },
            new Moment { File = "Intro_Taunt", Event = "Play_Intro_Taunt", Name = "Before the fight", Tip = "It teases the enemy, about 2 seconds.", More = true },
            new Moment { File = "OnKnockOut", Event = "Play_OnKnockOut", Name = "Knocks out an enemy", Tip = "A short word of victory.", More = true },
            new Moment { File = "OnVictory", Event = "Play_OnVictory", Name = "Wins", Tip = "The fight is won.", More = true },
            new Moment { File = "OnDefeat", Event = "Play_OnDefeat", Name = "Loses", Tip = "The fight is lost.", More = true },
            new Moment { File = "Gear_VO", Event = "Play_Gear_VO", Name = "Puts on a gear", Tip = "It likes its new gear. A few words.", More = true },
            new Moment { File = "OnCharacterSelect", Event = "Play_OnCharacterSelect", Name = "Menu: chosen", Tip = "The player chooses it in the menu.", More = true },
        };
        public readonly SortedDictionary<string, List<Take>> Takes = new SortedDictionary<string, List<Take>>(StringComparer.Ordinal); public List<Take> Of(string file) { List<Take> l; if (!Takes.TryGetValue(file, out l)) Takes[file] = l = new List<Take>(); return l; }
        /// <summary>How many moments have a sound.</summary>
        public int Count { get { return Takes.Values.Count(l => l.Count > 0); } } public void Clear() { Takes.Clear(); }
    }

    class VoiceForm : Board
    {
        readonly Voice voice; readonly Rows moments, takes; readonly Lettering title, tip, says; readonly FlatButton remove, hear, original; readonly Mixer mixer = new Mixer(); readonly Hero hero; readonly string[] files; Game game; Banks banks; bool started, closed, filling; readonly object reading = new object();
        class Row { public Voice.Moment Moment; public int Count; public override string ToString() { return (Count > 0 ? "* " : "") + Moment.Name + (Count > 0 ? "   (" + Count + ")" : ""); } }

        public VoiceForm(Voice voice, string name, Hero hero, string[] files)
        {
            this.voice = voice; this.hero = hero; this.files = files; Func<float, int> Z = v => (int)(v * Theme.Px); Text = "CastMaker - Voice"; Font = new Font("Arial", 9.75f); ClientSize = new Size(Z(760), Z(560)); FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            Action<Control, int, int, int, int> put = (c, x, y, w, h) => { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }; Func<string, int, int, int, int, Color, Lettering> say = (t, x, y, w, h, c) => { var l = new Lettering { Text = t, ForeColor = c }; put(l, x, y, w, h); return l; }; Func<string, int, int, int, int, Color, Action, FlatButton> push = (t, x, y, w, h, c, a) => { var b = new FlatButton(t, c); b.Click += delegate { a(); }; put(b, x, y, w, h); return b; };
            say("The voice of " + name, 36, 28, 680, 34, Skin.Text).Font = new Font("Arial", 16f); say("The first seven matter most. The others are if you want. Yellow: done.", 36, 66, 680, 20, Skin.Soft); moments = new Rows(); put(moments, 40, 96, 270, 350); foreach (Voice.Moment m in Voice.Moments) moments.Items.Add(new Row { Moment = m, Count = voice.Of(m.File).Count });
            title = say("", 334, 94, 390, 28, Skin.Gold); title.Font = new Font("Arial", 14f); tip = say("", 334, 126, 390, 44, Skin.Text); original = push("HEAR " + hero.Name.ToUpper(), 334, 176, 386, 34, Skin.Gray, Original); say("Your sounds (.wav, .mp3 or .ogg)", 334, 224, 390, 20, Skin.Soft); takes = new Rows(); put(takes, 338, 250, 380, 110);
            push("ADD A SOUND...", 334, 374, 150, 38, Skin.Blue, Add); hear = push("PLAY", 492, 374, 100, 38, Skin.Gray, Hear); remove = push("REMOVE", 600, 374, 120, 38, Skin.Gray, () => { int i = takes.SelectedIndex; if (i < 0) return; voice.Of(Now.Moment.File).RemoveAt(i); Fill(); }); say("Several sounds: one is chosen each time.", 334, 420, 390, 20, Skin.Soft);
            says = say("", 36, 458, 500, 60, Skin.Soft); push("DONE", 590, 476, 130, 42, Skin.Blue, Close); moments.SelectedIndexChanged += delegate { if (!filling) Fill(); }; takes.DoubleClick += delegate { Hear(); }; moments.SelectedIndex = 0; Rule();
            FormClosed += delegate { closed = true; if (started) mixer.Dispose(); ThreadPool.QueueUserWorkItem(delegate { lock (reading) if (game != null) { game.Dispose(); game = null; } }); };
        }
        Row Now { get { return (Row)moments.Items[Math.Max(0, moments.SelectedIndex)]; } }
        void Tell(string s, Color c) { says.Text = s; says.ForeColor = c; }
        void Rule() { Tell(voice.Count == 0 ? "Nothing yet: it speaks like " + hero.Name + "." : "It has its own voice: where there is no sound, it says nothing. The noises of its attacks stay.", Skin.Soft); }

        void Fill()
        {
            filling = true; Row r = Now; List<Voice.Take> l = voice.Of(r.Moment.File); title.Text = r.Moment.Name; tip.Text = r.Moment.Tip; int at = takes.SelectedIndex; takes.Items.Clear(); foreach (Voice.Take t in l) takes.Items.Add(t.From + "   (" + (t.Wave.Data.Length / t.Wave.Channels / (float)t.Wave.Rate).ToString("0.0", CultureInfo.InvariantCulture) + " s)"); if (l.Count > 0) takes.SelectedIndex = Math.Max(0, Math.Min(at, l.Count - 1)); hear.Enabled = remove.Enabled = l.Count > 0;
            for (int i = 0; i < moments.Items.Count; i++) { var q = (Row)moments.Items[i]; int n = voice.Of(q.Moment.File).Count; if (q.Count != n) { q.Count = n; int was = moments.SelectedIndex; moments.Items[i] = q; moments.SelectedIndex = was; } } filling = false; Rule();
        }
        void Add()
        {
            using (var d = new OpenFileDialog { Filter = "Sounds|*.wav;*.mp3;*.ogg|All files|*.*", Multiselect = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return; string wrong = null; foreach (string f in d.FileNames) try { Bring(Now.Moment.File, f); } catch (Exception e) { wrong = Path.GetFileName(f) + ": " + e.Message; } Fill(); takes.SelectedIndex = takes.Items.Count - 1; if (wrong != null) Tell(wrong, Skin.Red);
            }
        }
        internal void Bring(string moment, string f) { voice.Of(moment).Add(new Voice.Take { Wave = AudioFile.Read(File.ReadAllBytes(f)), From = Path.GetFileName(f) }); }
        void Sing(List<Banks.Part> p) { if (closed) return; if (!started) { started = true; mixer.Start(); } mixer.Clear(); foreach (Banks.Part x in p) x.Loop = false; mixer.Add(p, this); }
        void Hear() { List<Voice.Take> l = voice.Of(Now.Moment.File); if (l.Count > 0) Sing(new List<Banks.Part> { new Banks.Part { Wave = l[Math.Max(0, takes.SelectedIndex)].Wave } }); }

        // What the Skylander of the game says at this moment: an example of what is wanted
        void Original()
        {
            string e = Now.Moment.Event; ThreadPool.QueueUserWorkItem(delegate
            {
                List<Banks.Part> p = null; try { p = Said(e); } catch (Exception) { } try { BeginInvoke((Action)delegate { if (p == null || p.Count == 0) Tell(hero.Name + " says nothing here.", Skin.Soft); else Sing(p); }); } catch (InvalidOperationException) { }
            });
        }
        internal List<Banks.Part> Said(string e)
        {
            lock (reading)
            {
                if (closed) return null; if (banks == null) { game = new Game(files); var where = new Dictionary<uint, string>(); foreach (string l in File.ReadAllLines(Extract.Sounds)) { int t = l.IndexOf('\t'); if (t > 0) where[uint.Parse(l.Substring(0, t))] = l.Substring(t + 1); } banks = new Banks(n => game != null && game.Has(n) ? game.Read(n) : null, where); banks.Need(hero.Bank); banks.Need(hero.Voice); }
                return Banks.Row(banks.All(e, hero.Sound));
            }
        }
    }

    /// <summary>The cards of a new character: nine at most, the number that BattleREcast reads.</summary>
    class HandForm : Board
    {
        const int Most = 9; readonly List<Card> deck; readonly string name; readonly Hero hero; readonly Rows list; readonly Preview view; readonly Lettering says; readonly FlatButton edit, up, down, remove, add, bring; int turn;
        /// <summary>The card to work on when the window closes, and its place: -1 for a new one.</summary>
        public Card Edit; public int At = -1;

        public HandForm(List<Card> deck, string name, Hero hero)
        {
            this.deck = deck; this.name = name; this.hero = hero; Func<float, int> Z = v => (int)(v * Theme.Px); Text = "CastMaker - Cards"; Font = new Font("Arial", 9.75f); ClientSize = new Size(Z(760), Z(540)); FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = MinimizeBox = MaximizeBox = false;
            Action<Control, int, int, int, int> put = (c, x, y, w, h) => { c.SetBounds(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); }; Func<string, int, int, int, int, Color, Lettering> say = (t, x, y, w, h, c) => { var l = new Lettering { Text = t, ForeColor = c }; put(l, x, y, w, h); return l; }; Func<string, int, int, int, int, Color, Action, FlatButton> push = (t, x, y, w, h, c, a) => { var b = new FlatButton(t, c); b.Click += delegate { a(); }; put(b, x, y, w, h); return b; };
            say("The cards of " + name, 36, 28, 680, 34, Skin.Text).Font = new Font("Arial", 16f); say("Only this character can play them. Nine spells at most, all in the same zip.", 36, 66, 680, 20, Skin.Soft); list = new Rows(); put(list, 40, 98, 400, 216);
            add = push("NEW CARD", 36, 330, 130, 38, Skin.Blue, () => { Edit = new Card { Title = "MY CARD" }; At = -1; Close(); }); edit = push("EDIT", 174, 330, 90, 38, Skin.Gray, Change); bring = push("ADD A CARD .ZIP...", 272, 330, 172, 38, Skin.Gray, Bring); up = push("UP", 36, 376, 90, 34, Skin.Gray, () => Move2(-1)); down = push("DOWN", 134, 376, 90, 34, Skin.Gray, () => Move2(1)); remove = push("REMOVE", 272, 376, 172, 34, Skin.Gray, () => { int i = list.SelectedIndex; if (i >= 0 && Theme.Ask(this, "Remove " + deck[i].Title + "?")) { deck.RemoveAt(i); Fill(i); } });
            view = new Preview(); put(view, 470, 96, 254, 372); says = say("", 36, 420, 410, 56, Skin.Soft); push("DONE", 36, 478, 130, 40, Skin.Blue, Close); list.SelectedIndexChanged += delegate { Show2(); }; list.DoubleClick += delegate { Change(); }; Fill(0);
        }
        protected override void OnLoad(EventArgs e) { base.OnLoad(e); Show2(); }
        void Change() { int i = list.SelectedIndex; if (i < 0) return; Edit = Maker.Copy(deck[i]); At = i; Close(); }
        void Move2(int by) { int i = list.SelectedIndex, to = i + by; if (i < 0 || to < 0 || to >= deck.Count) return; Card c = deck[i]; deck.RemoveAt(i); deck.Insert(to, c); Fill(to); }
        void Fill(int at) { list.Items.Clear(); for (int i = 0; i < deck.Count; i++) list.Items.Add((i + 1) + ".   " + deck[i].Title + "   (" + deck[i].Cost + ")"); if (deck.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(at, deck.Count - 1)); says.ForeColor = Skin.Soft; says.Text = deck.Count == 0 ? "None yet: it can play those of " + hero.Name + "." : "It plays these cards instead of those that only " + hero.Name + " can play."; Show2(); }
        void Show2()
        {
            int i = list.SelectedIndex, me = ++turn; edit.Enabled = remove.Enabled = i >= 0; up.Enabled = i > 0; down.Enabled = i >= 0 && i < deck.Count - 1; add.Enabled = bring.Enabled = deck.Count < Most; if (i < 0) { Image was = view.Real; view.Real = null; view.Invalidate(); if (was != null) was.Dispose(); return; } if (!IsHandleCreated) return;
            CardStudio.Card c = Window.Drawing(deck[i]); float size = Math.Min((float)view.Width / CardStudio.Painter.FullW, (float)view.Height / CardStudio.Painter.FullH); ThreadPool.QueueUserWorkItem(delegate { Bitmap b; try { b = CardStudio.Painter.Make(c, size); } catch (Exception) { return; } try { BeginInvoke((Action)delegate { if (me != turn) { b.Dispose(); return; } Image was = view.Real; view.Real = b; view.Invalidate(); if (was != null) was.Dispose(); }); } catch (InvalidOperationException) { } });
        }
        void Bring() { using (var d = new OpenFileDialog { Filter = "Cards made here|*.zip" }) { if (d.ShowDialog(this) != DialogResult.OK) return; string wrong = Take(d.FileName); if (wrong != null) { says.Text = wrong; says.ForeColor = Skin.Red; } } }
        internal string Take(string path)
        {
            Card c; try { c = Maker.Open(path); } catch (InvalidDataException e) { return e.Message; } catch (Exception) { return "This .zip cannot be read."; } if (c.Gear || c.Relic) return "This is a " + (c.Relic ? "relic" : "gear") + ". For now, a character can only have spells of its own.";
            c.Hero = hero.Id; c.Id = Guid.NewGuid().ToString(); string wrong = Maker.Check(c); if (wrong != null) return wrong; deck.Add(c); Fill(deck.Count - 1); return null;
        }
    }
}
