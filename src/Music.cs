// The music of the Dojo, quietly behind the windows. It is read in the player's own copy of the game each time: nothing of it is kept here.
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace BattlecastMaker
{
    static class Music
    {
        const string Bank = "tutorial_music"; const float Level = 0.2f;       // far below the voices and the sounds
        static Mixer mixer; static System.Windows.Forms.Timer clock; static bool asked, over; static Func<bool> quiet; static string Note { get { return Path.Combine(Extract.Folder, "music.txt"); } }
        /// <summary>What the player chose: on, unless it was turned off.</summary>
        public static bool On { get { try { return !File.Exists(Note) || File.ReadAllText(Note).Trim() != "off"; } catch (IOException) { return true; } } set { try { File.WriteAllText(Note, value ? "on" : "off"); } catch (IOException) { } wanted = value; Ask(); } }
        static bool wanted;

        /// <summary>hush: when it must be silent.</summary>
        public static void Start(Func<bool> hush) { quiet = hush; wanted = On; clock = new System.Windows.Forms.Timer { Interval = 40 }; clock.Tick += delegate { Beat(); }; clock.Start(); Ask(); }
        public static void Stop() { over = true; if (clock != null) clock.Dispose(); if (mixer != null) mixer.Dispose(); mixer = null; }

        // Louder or lower little by little; once silent, it waits where it is
        static void Beat() { Mixer m = mixer; if (m == null) return; float to = wanted && !quiet() ? Level : 0; if (to > 0) m.Speed = 1; m.Volume = to > m.Volume ? Math.Min(to, m.Volume + Level / 40) : Math.Max(to, m.Volume - Level / 12); if (m.Volume <= 0) m.Speed = 0; }

        static void Ask()
        {
            if (!wanted || asked) return; asked = true; string[] files = Extract.Paths; if (files.Length == 0) return;
            new Thread(delegate()
            {
                try { Wave w = Read(files); if (w == null || over) return; var m = new Mixer { Volume = 0, Speed = 0 }; m.Add(new[] { new Banks.Part { Wave = w, Loop = true } }, null); m.Start(); mixer = m; if (over) m.Dispose(); }
                catch (Exception) { }           // no music, and everything else works
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>The bank says which file it plays; the file itself is next to it.</summary>
        public static Wave Read(string[] files)
        {
            using (var g = new Game(files))
            {
                string bank = Banks.Place + Bank + ".bnk"; if (!g.Has(bank)) return null; byte[] b = g.Read(bank);
                foreach (uint id in Banks.Files(b)) { string name = g.Names.FirstOrDefault(n => n.EndsWith("/" + id + ".wem", StringComparison.OrdinalIgnoreCase)); if (name != null) return Vorbis.Decode(g.Read(name)); } return null;
            }
        }
    }
}

namespace BattlecastMaker
{
    /// <summary>The small sounds of the menus of the game, on the tabs and the buttons.</summary>
    static class Clicks
    {
        public const string Tap = "MenuSelect", Back = "Play_Menu_Back", Next = "Play_Collection_Page_Right", Before = "Play_Collection_Page_Left", Made = "Play_New_Pack_Done";
        static Mixer mixer; static volatile Banks banks; static bool on; static string Note { get { return Path.Combine(Extract.Folder, "clicks.txt"); } }
        public static bool On { get { try { return !File.Exists(Note) || File.ReadAllText(Note).Trim() != "off"; } catch (IOException) { return true; } } set { try { File.WriteAllText(Note, value ? "on" : "off"); } catch (IOException) { } on = value; } }

        public static void Start()
        {
            on = On; string[] files = Extract.Paths; if (files.Length == 0 || !File.Exists(Extract.Sounds)) return;
            new Thread(delegate()
            {
                try
                {
                    var where = new System.Collections.Generic.Dictionary<uint, string>(); foreach (string l in File.ReadAllLines(Extract.Sounds)) { int t = l.IndexOf('\t'); if (t > 0) where[uint.Parse(l.Substring(0, t))] = l.Substring(t + 1); }
                    where[Banks.Hash(Tap)] = "main_menu_ui";
                    using (var g = new Game(files)) { var b = new Banks(n => { try { return g.Has(n) ? g.Read(n) : null; } catch (ObjectDisposedException) { return null; } }, where); foreach (string s in new[] { Tap, Back, Next, Before, Made }) foreach (Banks.Leaf l in b.Choices(s, 0)) b.Sound(l.Media); banks = b; }
                    mixer = new Mixer { Volume = 0.6f }; mixer.Start();
                }
                catch (Exception) { banks = null; }         // no sounds, and everything else works
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
        }
        public static void Stop() { if (mixer != null) mixer.Dispose(); mixer = null; }

        public static void Play(string name) { Banks b = banks; Mixer m = mixer; if (!on || b == null || m == null) return; try { var parts = b.Play(name, 0); foreach (Banks.Part p in parts) p.Loop = false; m.Add(parts, null); } catch (Exception) { } }
        /// <summary>For a button. Those that play something keep quiet, and those of the fight too.</summary>
        public static void Of(System.Windows.Forms.Control button) { string t = button.Text; if (t.StartsWith("PLAY") || button.FindForm() is Arena) return; Play(t == "CLOSE" || t == "CANCEL" || t == "NO" || t == "< MAP" ? Back : Tap); }
        /// <summary>For what a page says: a file was made.</summary>
        public static void Said(string text) { if (text.StartsWith("Done: ")) Play(Made); }
    }
}
