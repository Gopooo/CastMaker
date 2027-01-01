// The islands and the missions of the REALMS page, and their .zip: the folder "realms" that BattleREcast reads, with files written like those of the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    class Mission
    {
        public string Id = Guid.NewGuid().ToString(), DeckId = Guid.NewGuid().ToString(), Name = "NEW MISSION", Text = "", Lines = "", Deck = "auto", Stage = "Fire", ModStage = "", Music = "fire_mission_music", Rule = "", Bonus = "", Icon = "", RawName = "";
        public string[] Enemies = { "", "", "" }; public int[] Health = new int[3], Coins = { 5, 10, 15 }; public int Mistakes = 30; public List<string> Cards = new List<string>(); public byte[] Picture; public Map Raw; public List<string> RawLines = new List<string>(); public string RawTip = "", Tip = "";
        public Mission Copy() { var m = (Mission)MemberwiseClone(); m.Id = Guid.NewGuid().ToString(); m.DeckId = Guid.NewGuid().ToString(); m.Enemies = (string[])Enemies.Clone(); m.Health = (int[])Health.Clone(); m.Coins = (int[])Coins.Clone(); m.Cards = Cards.ToList(); return m; }
    }

    class Isle
    {
        public bool Mine; public string Id = Guid.NewGuid().ToString(), Campaign = Guid.NewGuid().ToString(), Name = "", Locked = "", Look = "", Folder = "", Element = "", GameBanner = "", StandIn = "90d911c7-503d-4eed-9d76-8df15a6c1039";
        public Isle Before; public float X, Y, W, H, ButtonX, ButtonY; public int Size = 100, BannerY; public Bitmap Picture; public byte[] Icon, Banner; public PointF? From, To; public List<Mission> Missions = new List<Mission>(); public Dictionary<string, byte[]> More = new Dictionary<string, byte[]>(); public List<string> MoreLines = new List<string>();
        public PointF Button { get { return new PointF(X + ButtonX, Y + ButtonY); } }
        public Isle Root { get { Isle i = this; while (i.Mine) i = i.Before; return i; } }
        /// <summary>The picture it shows. Without its own, that of the island it is copied from.</summary>
        public Bitmap Face { get { Isle i = this; while (i.Mine && i.Picture == null) i = i.Before; return i.Mine ? i.Picture : Story.Image("map/" + i.Look + ".png"); } }
        public bool Open { get { return Mine || Element != "DOJO"; } }        // the lessons of the Dojo follow their script step by step
        public string Icon3 { get { return Element != "" ? Element : Root.Element; } }
    }

    /// <summary>A lightning of the map: the last two numbers are its widths at both ends.</summary>
    class Bolt { public string A, B; public PointF P, Q; public float Wide0, Wide1; public float Long { get { return Dist(P, Q); } } public static float Dist(PointF a, PointF b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); } }

    static class Realm
    {
        // Where the game puts its islands: element, picture, middle, size, and its button from the middle
        static readonly string[] places = { "378c151c-816d-4bf5-9beb-abe12b91e061 DOJO AcademyIsland -789 -1464 2700 2700 352 611", "4a91a3e1-29c1-4114-921f-a6f1feee3c37 FIRE FireIsland 1249 731 1716 2022 0 0", "f9702ff8-b419-4e4d-be93-906203b1f435 AIR AirIsland 2674 -1442 2000 1700 147 159",
            "c650ae24-7194-4a22-a16f-7e8e9860ccfe TECH TechIsland 4226 767 1800 2571 116 26", "3b819fe4-b239-4d7d-b16d-9a11d23b32dd UNDEAD UndeadIsland 5892 -2028 2344 2414 -58 -169", "a4f34632-c936-4530-9b84-f658918bd5a6 LIFE LifeIsland 7173 1748 1647 2036 -33 215", "4f09aa7d-fb27-4f3e-a96f-e3e42ba524ac MAGIC MagicIsland 7698 -370 2676 2057 0 54",
            "6cb01a45-39bd-4534-829f-84ccac84a949 WATER WaterIsland 10404 -2359 2300 3594 51 477", "e721a838-77f8-4180-bb87-233cedbb64d7 EARTH EarthIsland 10797 1055 1976 1976 0 0", "66cf49c4-b876-46e0-8e59-92cca84b414b KAOS KaosIsland 14907 565 3200 3665 0 0" };
        // Its lightnings. For an island with two, the last one is the one that BattleREcast copies
        public static readonly Bolt[] Bolts = { B("DOJO", "FIRE", 575, -687, 1135, 147, 536, 268), B("FIRE", "AIR", 1859, 105, 2715, -747, 397, 199), B("FIRE", "TECH", 2086, 989, 3212, 1421, 251, 125), B("AIR", "UNDEAD", 3642, -2092, 4618, -2094, 191, 381), B("TECH", "LIFE", 5079, 1283, 6313, 1469, 311, 155), B("TECH", "MAGIC", 4943, 479, 6831, -87, 377, 188),
            B("MAGIC", "WATER", 8116, -1075, 9070, -1575, 410, 205), B("UNDEAD", "WATER", 6826, -2313, 9214, -1987, 661, 330), B("WATER", "EARTH", 11269, -914, 11319, 184, 545, 272), B("LIFE", "EARTH", 7937, 1431, 9753, 1017, 388, 194), B("EARTH", "KAOS", 11690, 607, 13218, 849, 309, 154) };
        static Bolt B(string a, string b, float x, float y, float x1, float y1, float w, float w1) { return new Bolt { A = a, B = b, P = new PointF(x, y), Q = new PointF(x1, y1), Wide0 = w, Wide1 = w1 }; }
        /// <summary>The sky of the map: no island outside of it.</summary>
        public static readonly RectangleF Sky = new RectangleF(6628 - 12000, -340 - 5170, 24000, 10340);
        public const float Usual = 2150;

        public static readonly string[][] Stages = { new[] { "Air", "Air Realm", "air_mission_music" }, new[] { "Earth", "Earth Realm", "earth_mission_music" }, new[] { "Fire", "Fire Realm", "fire_mission_music" }, new[] { "Life", "Life Realm", "life_mission_music" }, new[] { "Magic", "Magic Realm", "magic_mission_music" }, new[] { "Tech", "Tech Realm", "tech_mission_music" }, new[] { "Undead", "Undead Realm", "undead_mission_music" }, new[] { "Water", "Water Realm", "water_mission_music" }, new[] { "KaosLair", "Kaos Realm", "kaos_mission_music" }, new[] { "Tutorial_Dojo", "Dojo", "tutorial_music" } };
        public static readonly string[] Elements = { "AIR", "EARTH", "FIRE", "LIFE", "MAGIC", "TECH", "UNDEAD", "WATER" };

        static string Get(Map m, string k) { return Extract.Get(m, k); }
        static IEnumerable<object> List(Map m, string k) { return Story.List(m, k); }
        static string N(double v) { return Math.Round(v, 2).ToString(CultureInfo.InvariantCulture); }

        public static List<Isle> Originals()
        {
            var all = new List<Isle>();
            foreach (string l in places)
            {
                string[] p = l.Split(' '); Map d = Story.Islands.First(i => Get(i, "id") == p[0]); Func<int, float> f = i => float.Parse(p[i], CultureInfo.InvariantCulture); var camps = List(d, "campaigns").OfType<Map>().ToList();
                var o = new Isle { Id = p[0], Name = p[1] == "DOJO" ? "DOJO" : Story.Say(Get(d, "name")), Element = p[1], Look = p[2], X = f(3), Y = f(4), W = f(5), H = f(6), ButtonX = f(7), ButtonY = f(8), GameBanner = Get(camps[0], "banner"), BannerY = (int)Number(Get(camps[0], "yOffset")) };
                foreach (string id in camps.SelectMany(c => List(c, "missionIDs")).Cast<string>()) { Map m; if (Story.Missions.TryGetValue(id, out m)) o.Missions.Add(Read(m, Story.Say, null, null)); }
                all.Add(o);
            }
            return all;
        }
        static float Number(string s) { float v; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0; }

        // --- Places ------------------------------------------------------------------------------------

        /// <summary>An island made from another keeps its size and the place of its button: the game copies the first one.</summary>
        public static void Follow(Isle i) { Isle r = i.Root; i.W = r.W; i.H = r.H; i.ButtonX = r.ButtonX; i.ButtonY = r.ButtonY; }

        /// <summary>Size of the picture on the map.</summary>
        public static SizeF Shown(Isle i)
        {
            if (!i.Mine) return new SizeF(i.W, i.H); if (i.Picture == null) return Shown(i.Before); float w = i.Picture.Width, h = i.Picture.Height, k = Usual * i.Size / 100 / Math.Max(w, h);
            k = Math.Min(k, Math.Min(i.W / w, i.H / h)); return new SizeF(w * k, h * k);
        }

        static float Edge(Isle i, float dx, float dy) { SizeF s = Shown(i); float a = Math.Abs(dx) / (s.Width * 0.47f), b = Math.Abs(dy) / (s.Height * 0.47f), n = (float)Math.Sqrt(a * a + b * b); return n < 1e-6f ? 0 : 1 / n; }

        public static Bolt BoltOf(Isle i)
        {
            float dx = i.X - i.Before.X, dy = i.Y - i.Before.Y, far = Math.Max(1, (float)Math.Sqrt(dx * dx + dy * dy)); dx /= far; dy /= far; float a = Edge(i.Before, dx, dy) + 60, b = Edge(i, dx, dy) + 60; if (a + b > far - 200) { float mid = far * a / (a + b); a = Math.Max(0, mid - 100); b = Math.Max(0, far - mid - 100); }
            var o = new Bolt { P = i.From ?? new PointF(i.Before.X + dx * a, i.Before.Y + dy * a), Q = i.To ?? new PointF(i.X - dx * b, i.Y - dy * b) }; Bolt m = Bolts.Last(x => x.B == i.Root.Element); float k = o.Long / m.Long; o.Wide0 = m.Wide0 * k; o.Wide1 = m.Wide1 * k; return o;
        }

        // --- Read --------------------------------------------------------------------------------------

        static string Norm(object o)
        {
            var m = o as Map; if (m != null) return "{" + string.Join(",", m.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key.ToLower() + ":" + Norm(k.Value)).ToArray()) + "}";
            if (o is string || !(o is IEnumerable)) return Convert.ToString(o, CultureInfo.InvariantCulture); return "[" + string.Join(",", ((IEnumerable)o).Cast<object>().Select(Norm).ToArray()) + "]";
        }

        const string Moves = "AddAdditionalSinglePlayerMissionItems", First = "PreAddAdditionalStartupItems"; static readonly string[] seats = { "PlayerB_CharacterOne", "PlayerB_CharacterTwo", "PlayerB_CharacterThree" };

        /// <summary>A mission of the game, or of a .zip: "mine" gives the texts that are only in that .zip, "decks" its decks.</summary>
        public static Mission Read(Map d, Func<string, string> say, Func<string, string> mine, Dictionary<string, List<string>> decks)
        {
            var m = new Mission { Id = Get(d, "id"), Name = say(Get(d, "namelockey")), RawName = say(Get(d, "namelockey")), Text = say(Get(d, "briefingDesc")), Stage = Get(d, "stagePrefab"), Music = Get(d, "battleModeBGM"), Icon = Get(d, "missionSelectIcon"), Raw = d };
            var who = List(d, "enemyCharacterIDs").Cast<string>().ToList(); for (int i = 0; i < 3; i++) m.Enemies[i] = i < who.Count ? who[i] : "";
            var use = List(d, "enemyDeckIDs").Cast<string>().ToList(); if (decks != null && use.Count > 0 && decks.ContainsKey(use[0])) { m.Deck = "own"; m.DeckId = use[0]; m.Cards = decks[use[0]]; } else m.Deck = use.Count == 0 ? "none" : string.Join(",", use.ToArray());
            var coins = List(d, "rewards").OfType<Map>().Select(r => List(r, "rewardValues").OfType<Map>().Select(v => (int)Number(Get(v, "coins"))).FirstOrDefault()).ToList(); for (int i = 0; i < 3; i++) m.Coins[i] = i < coins.Count ? coins[i] : 0;
            m.Mistakes = d.ContainsKey("AIInfo") ? (int)Math.Round(100 * Number(Get((Map)d["AIInfo"], "MistakeProbability"))) : 30;

            Map scripts = d.ContainsKey("scriptDictionary") ? d["scriptDictionary"] as Map : null; var acts = List(scripts, Moves).OfType<Map>().ToList(); var left = acts.Where(a => Get(a, "Action") != "Delay").ToList(); var norm = left.Select(Norm).ToList();
            Func<ArrayList, bool> has = want => { var w = want.Cast<object>().Select(Norm).ToList(); if (w.Count == 0 || !w.All(norm.Contains)) return false; foreach (string s in w) { int i = norm.IndexOf(s); norm.RemoveAt(i); left.RemoveAt(i); } return true; };
            Bonus bonus = Story.Bonuses.FirstOrDefault(b => has(b.Acts)); Rule rule = Story.Rules.FirstOrDefault(r => has(r.Acts)); m.Bonus = bonus == null ? "" : bonus.Element; m.Rule = rule == null ? "" : rule.Id;
            foreach (Map a in left.ToList())
            {
                Map g = Story.Small(a); int seat = Array.IndexOf(seats, Get(g, "target")); Match q = Regex.Match(g.ContainsKey("modifier") && g["modifier"] is Map ? Get((Map)g["modifier"], "Mod") : "", "^=(\\d+)$");
                if (Get(a, "Action") == "OverrideMaxHp" && seat >= 0 && q.Success) { m.Health[seat] = int.Parse(q.Groups[1].Value); left.Remove(a); }
                else if (Get(a, "Action") == "AddBuff" && seat >= 0 && Story.Own.ContainsKey(m.Enemies[seat]) && Story.Own[m.Enemies[seat]].Contains(Get(g, "BuffName"))) left.Remove(a);
            }
            if (left.Count > 0 || scripts != null && scripts.Keys.Any(k => k != Moves && k != "AddAdditionalStartupItems" && !(k == First && Norm(scripts[k]) == Norm(rule == null ? new ArrayList() : rule.Before))) || List(d, "playerDeckIDs").Any() || List(d, "playerCharacterIDs").Any() || Get(d, "enemyMirrorMode") == "True") m.Rule = "raw";
            var own = new List<string>(); foreach (string k in new[] { "briefingCond1", "briefingCond2", "briefingCond3", "briefingCond4" }) { string key = Get(d, k), t = key == "" || mine == null ? "" : mine(key); if (t != "") own.Add(t); else if (Story.Say(key) != "") m.RawLines.Add(key); }
            if (m.Rule != "raw") own.InsertRange(0, m.RawLines.Where(k => (rule == null || k != rule.Line) && (bonus == null || k != bonus.Line3 && k != bonus.Line4)).Select(Flat));        // a line of the game about its enemies can be edited too
            m.Lines = string.Join("\r\n", own.Distinct().ToArray()); m.RawTip = Story.Say(Get(d, "briefingCondInMatch")) != "" ? Get(d, "briefingCondInMatch") : ""; if (mine != null) m.Tip = mine(Get(d, "briefingCondInMatch")); return m;
        }

        static string Flat(string key) { return Regex.Replace(Story.Say(key), "\\s+", " ").Trim(); }

        /// <summary>Text lines under PARAMETERS, at most 4: the rule, what the author wrote, then the two of the bonus. Those that start with # are keys of the game.</summary>
        public static List<string> Lines(Mission m)
        {
            var o = new List<string>(); var own = m.Lines.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l != "").Select(l => m.Rule == "raw" ? l : m.RawLines.Where(k => Flat(k) == l).Select(k => "#" + k).FirstOrDefault() ?? l); Rule r = Story.Rules.FirstOrDefault(x => x.Id == m.Rule); Bonus b = Story.Bonuses.FirstOrDefault(x => x.Element == m.Bonus);
            if (m.Rule == "raw") o.AddRange(m.RawLines.Select(k => "#" + k)); else if (r != null) o.Add("#" + r.Line); o.AddRange(own); if (m.Rule != "raw" && b != null) { o.Add("#" + b.Line3); o.Add("#" + b.Line4); } return o.Take(4).ToList();
        }

        /// <summary>30 cards for these enemies: their own, then the usual spells of their element. Same way as the decks of Dark Realm.</summary>
        public static List<string> AutoDeck(Mission m)
        {
            var o = new List<string>(); var who = m.Enemies.Where(e => e != "").ToList(); if (who.Count == 0) return o;
            for (int n = 0; n < who.Count; n++)
            {
                int want = 30 * (n + 1) / who.Count - 30 * n / who.Count; string e = who[n]; Sheet2 s = Maker.Sheets.FirstOrDefault(x => x.Id == e); var mine = Story.Cards.Where(c => c.Only.Contains(e)).Select(c => c.Id).ToList();
                var usual = Story.Cards.Where(c => c.Only.Length == 0 && c.Usual && c.Type.EndsWith("Spell") && c.Element == (s == null ? "NONE" : s.Element)).OrderBy(c => c.Cost).ThenBy(c => c.Id, StringComparer.Ordinal).ToList(); var part = mine.Concat(mine).Take(want * 4 / 5).ToList();
                for (int j = 0; part.Count < want && usual.Count > 0; j++) part.Add(usual[(j * 3 + j / usual.Count) % usual.Count].Id); o.AddRange(part);
            }
            return o;
        }
        public static IEnumerable<CardInfo> Usable(Mission m) { var who = m.Enemies.Where(e => e != "").ToList(); var el = who.Select(e => Maker.Sheets.FirstOrDefault(s => s.Id == e)).Where(s => s != null).Select(s => s.Element).ToList(); return Story.Cards.Where(c => c.Only.Length > 0 ? c.Only.Any(who.Contains) : c.Element == "NONE" || el.Contains(c.Element)); }

        /// <summary>Picture that the game uses for a mission against the same enemies.</summary>
        public static string UsualIcon(Mission m) { foreach (string e in m.Enemies.Where(x => x != "")) { Map d = Story.Missions.Values.FirstOrDefault(x => List(x, "enemyCharacterIDs").Cast<string>().FirstOrDefault() == e && Get(x, "missionSelectIcon") != ""); if (d != null) return Get(d, "missionSelectIcon"); CardInfo c = Story.Cards.FirstOrDefault(x => x.Only.Contains(e) && x.Picture != "" && Story.Pictures.ContainsKey(x.Picture)); if (c != null) return c.Picture; } return "Spells/SmashAndGrab"; }

        // --- Pictures ----------------------------------------------------------------------------------

        // The game only shows a part of the square picture of a mission: the middle, a little to the top
        public static readonly RectangleF MissionWindow = new RectangleF(0.08f, 0.16f, 0.82f, 0.59f), BannerWindow = new RectangleF(0f, 0.2f, 1f, 0.4f);

        /// <summary>A square picture where "window" shows the most of this one. What is around it is its reflection.</summary>
        public static byte[] Frame(Image from, RectangleF window)
        {
            if (Math.Abs(from.Width - from.Height) <= from.Width / 20) { if (from.Width <= 1024) return Maker.Png(from); using (var b = new Bitmap(1024, 1024)) { using (Graphics g = Graphics.FromImage(b)) { Fine(g); g.DrawImage(from, 0, 0, 1024, 1024); } return Maker.Png(b); } }
            const int side = 1024; float w = window.Width * side, h = window.Height * side, k = Math.Max(w / from.Width, h / from.Height), x = (window.X + window.Width / 2) * side - from.Width * k / 2, y = (window.Y + window.Height / 2) * side - from.Height * k / 2;
            using (var b = new Bitmap(side, side)) { using (Graphics g = Graphics.FromImage(b)) { Fine(g); using (var t = new TextureBrush(from, WrapMode.TileFlipXY)) { t.TranslateTransform(x, y); t.ScaleTransform(k, k); g.FillRectangle(t, 0, 0, side, side); } } return Maker.Png(b); }
        }
        static void Fine(Graphics g) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.SmoothingMode = SmoothingMode.HighQuality; }

        static Bitmap Whole(Isle i)
        {
            SizeF s = Shown(i); float k = Math.Min(2048f / Math.Max(i.W, i.H), i.Picture.Width / s.Width); var b = new Bitmap((int)Math.Round(i.W * k), (int)Math.Round(i.H * k), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b)) { Fine(g); g.DrawImage(i.Picture, (b.Width - s.Width * k) / 2, (b.Height - s.Height * k) / 2, s.Width * k, s.Height * k); } return b;
        }

        /// <summary>Without the empty edges, the middle stays the middle.</summary>
        static Bitmap Cut(Bitmap b)
        {
            int left = b.Width, top = b.Height; var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var row = new int[b.Width];
            for (int y = 0; y < b.Height; y++) { System.Runtime.InteropServices.Marshal.Copy(d.Scan0 + y * d.Stride, row, 0, b.Width); for (int x = 0; x < b.Width; x++) if (((row[x] >> 24) & 255) > 4) { left = Math.Min(left, Math.Min(x, b.Width - 1 - x)); top = Math.Min(top, Math.Min(y, b.Height - 1 - y)); } }
            b.UnlockBits(d); return left >= b.Width / 2 || top >= b.Height / 2 ? new Bitmap(b) : b.Clone(new Rectangle(left, top, b.Width - 2 * left, b.Height - 2 * top), PixelFormat.Format32bppArgb);
        }

        public static string IconName(string element) { return element == "KAOS" ? "TutorialDialogCharacter_Kaos" : element == "DOJO" ? "TutorialDialogCharacter" : "element-Icons_" + (element == "TECH" ? "gear" : element.ToLower()) + "_selected"; }

        // --- Write -------------------------------------------------------------------------------------

        // The missions of the game that were changed: only what is different is written, the rest stays word for word that of the game
        static readonly Dictionary<string, Mission> game = new Dictionary<string, Mission>();
        public static Mission Original(Mission m) { Mission o; if (!game.TryGetValue(m.Id, out o)) game[m.Id] = o = Read(Story.Missions[m.Id], Story.Say, null, null); return o; }
        /// <summary>What was changed in a mission of the game: names of its fields.</summary>
        static List<string> Different(Mission m)
        {
            Mission o = Original(m); var l = new List<string>(); Action<bool, string> add = (yes, fields) => { if (yes) l.AddRange(fields.Split(' ')); }; bool who = !m.Enemies.SequenceEqual(o.Enemies), rule = m.Rule != o.Rule || m.Bonus != o.Bonus;
            add(m.Name.Trim() != o.Name.Trim(), "namelockey"); add(m.Text.Trim() != o.Text.Trim(), "briefingDesc"); add(who, "enemyCharacterIDs"); add(m.Deck != o.Deck, "enemyDeckIDs"); add(m.Mistakes != o.Mistakes, "AIInfo"); add(m.Stage != o.Stage, "stagePrefab islandType"); add(m.Music != o.Music, "battleModeBGM"); add(m.Picture != null || m.Icon != o.Icon, "missionSelectIcon");
            add(rule || who && m.Rule != "raw" || !m.Health.SequenceEqual(o.Health) || m.Rule == "raw" && Norm(m.Raw["scriptDictionary"]) != Norm(o.Raw["scriptDictionary"]), "scriptDictionary playerDeckIDs playerCharacterIDs forcePlayerToUseDeck enemyMirrorMode");
            add(rule || !Lines(m).SequenceEqual(Lines(o)), "briefingCond1 briefingCond2 briefingCond3 briefingCond4 briefingCondInMatch"); return l;
        }
        public static bool Changed(Mission m) { return m.ModStage != "" || Different(m).Count > 0; }
        public static List<Mission> Changes(List<Isle> all) { return all.Where(i => !i.Mine).SelectMany(i => i.Missions).Where(Changed).ToList(); }

        static void Story2(ZipArchive z, string folder, List<Mission> list)
        {
            string at = "realms/" + folder + "/", all = ""; var texts = new Map(); var o = new StringBuilder("change=1\nafter=none\n");
            for (int n = 0; n < list.Count; n++)
            {
                Mission m = list[n]; string two = (n + 1).ToString("00"); if (m.ModStage != "") o.Append("stage=mission" + two + "," + m.ModStage + "\n"); Map made = Sheet(m, folder, n + 1, null, texts, z, at), d = Story.Copy(Story.Missions[m.Id]);
                foreach (string k in Different(m)) { object v; if (made.TryGetValue(k, out v)) d[k] = v; else d.Remove(k); } string s = Story.Write(d); all += s; Maker.Put(z, at + "mission" + two + ".json", utf.GetBytes(s));
            }
            foreach (string k in texts.Keys.ToList()) if (!all.Contains("\"" + k + "\"")) texts.Remove(k); texts["island_" + folder] = "Story missions";
            Maker.Put(z, at + "realm.txt", utf.GetBytes(o.ToString())); Maker.Put(z, at + "texts.json", utf.GetBytes(Story.Write(texts))); Maker.Put(z, at + "island.json", utf.GetBytes("{\"campaigns\":[],\"name\":\"island_" + folder + "\",\"requirements\":[],\"prerequisites\":[],\"id\":\"" + Guid.NewGuid() + "\"}"));
            using (Stream s = Maker.Resource("story.dll")) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); Maker.Put(z, "code/story.dll", b); }
        }

        public static string Check(List<Isle> all)
        {
            var mine = all.Where(i => i.Mine).ToList(); if (mine.Count == 0 && Changes(all).Count == 0) return "Nothing to save yet: put a new island on the map, or change a mission.";
            foreach (Isle i in all)
            {
                if (i.Name.Trim() == "") return "One of your islands has no name."; if (i.Missions.Count == 0) return i.Name + " has no mission yet.";
                for (int n = 0; n < i.Missions.Count; n++) { Mission m = i.Missions[n]; if (!i.Mine && !Changed(m)) continue; string at = i.Name + ", mission " + (n + 1) + ": "; if (m.Name.Trim() != "" && m.Rule == "raw" && !List(m.Raw, "enemyCharacterIDs").Any() && m.Enemies.All(e => e == "")) continue; if (m.Name.Trim() == "") return at + "it has no name."; if (m.Enemies.All(e => e == "")) return at + "it has no enemy."; if (m.Enemies[0] == "") return at + "choose the first enemy."; if (m.Deck == "own" && m.Cards.Count < 10) return at + "the enemies need more cards."; if (m.Deck == "none") return at + "choose the cards of the enemies."; if (m.Deck == "auto" && AutoDeck(m).Count == 0) return at + "no card fits these enemies."; }
            }
            return null;
        }

        static readonly Encoding utf = new UTF8Encoding(false);
        public static void Save(List<Isle> all, string path, string title, string author)
        {
            var order = new List<Isle>(); Action<Isle> add = null; add = i => { order.Add(i); foreach (Isle c in all.Where(x => x.Mine && x.Before == i)) add(c); }; foreach (Isle i in all.Where(x => x.Mine && !x.Before.Mine)) add(i);
            string word = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "_").Trim('_'), temp = path + ".tmp"; if (word == "") word = "realm_" + Guid.NewGuid().ToString().Substring(0, 8); var changes = Changes(all);
            for (int n = 0; n < order.Count; n++) if (order.Count > 1 || order[n].Folder == "") order[n].Folder = word + "_" + (n + 1).ToString("00");         // the game reads the folders in this order: the island before is always there first
            using (var f = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                string about = string.Join(", ", order.Select(i => i.Name + " (" + i.Missions.Count + " missions)").ToArray()); if (order.Count > 0) about = (order.Count > 1 ? "New realms: " : "New realm: ") + about; if (changes.Count > 0) about += (about == "" ? "Changes " : ". Changes ") + changes.Count + (changes.Count == 1 ? " mission" : " missions") + " of the story"; if (about.Length > 200) about = about.Substring(0, 197) + "...";
                Maker.Put(z, "mod.txt", utf.GetBytes("name=" + title + "\nauthor=" + Maker.Line(author) + "\nversion=1.0\nabout=" + Maker.Line(about) + "\n"));
                Image face = order.Count > 0 ? order[0].Face : Realms.PictureOf(changes[0]); using (var b = new Bitmap(512, 512)) { using (Graphics g = Graphics.FromImage(b)) { Fine(g); float k = 512f / Math.Max(face.Width, face.Height); g.DrawImage(face, (512 - face.Width * k) / 2, (512 - face.Height * k) / 2, face.Width * k, face.Height * k); } Maker.Put(z, "mod.png", Maker.Png(b)); }
                foreach (Isle i in order) Write(z, i); if (changes.Count > 0) Story2(z, word + "_story", changes);
            }
            if (File.Exists(path)) File.Delete(path); File.Move(temp, path);
        }

        static void Write(ZipArchive z, Isle i)
        {
            string at = "realms/" + i.Folder + "/", key = "island_" + i.Folder; Action<string, object> put = (n, what) => Maker.Put(z, at + n, utf.GetBytes(Story.Write(what))); var texts = new Map(); var use = new HashSet<string>(); Isle b = i.Before;
            string locked = i.Locked.Trim() == "" ? "Win the last mission of " + b.Name + " first." : Maker.Line(i.Locked); texts[key] = Maker.Line(i.Name); texts[key + "_locked_reason"] = texts[key + "_lock_reason"] = locked;
            // What the game copies, seen from it: the island before, and the lightning that leads to it
            Bolt mine = BoltOf(i), model = b.Mine ? BoltOf(b) : Bolts.Last(x => x.B == b.Element); PointF from = b.Button; double turn = Math.Atan2(model.Q.Y - model.P.Y, model.Q.X - model.P.X) * 180 / Math.PI;
            var o = new StringBuilder("after=" + b.Id + "\nplace=" + Math.Round(i.X - b.X) + "," + Math.Round(i.Y - b.Y) + "\nstandin=" + i.StandIn + "\n");
            for (int n = 0; n < i.Missions.Count; n++) if (i.Missions[n].ModStage != "") o.Append("stage=mission" + (n + 1).ToString("00") + "," + i.Missions[n].ModStage + "\n");
            o.Append("arrow=" + string.Join(",", new double[] { mine.P.X - from.X, mine.P.Y - from.Y, mine.Q.X - from.X, mine.Q.Y - from.Y }.Select(v => Math.Round(v).ToString(CultureInfo.InvariantCulture)).ToArray()) + "," + N(model.Long) + "," + N(turn) + "\n"); foreach (string l in i.MoreLines) o.Append(l + "\n");
            Maker.Put(z, at + "realm.txt", utf.GetBytes(o.ToString()));
            for (int n = 0; n < i.Missions.Count; n++) put("mission" + (n + 1).ToString("00") + ".json", Sheet(i.Missions[n], i.Folder, n + 1, n == 0 ? null : i.Missions[n - 1].Id, texts, z, at));
            put("island.json", new Map { { "campaigns", new[] { new Map { { "missionIDs", i.Missions.Select(m => m.Id).ToArray() }, { "banner", i.Banner != null || i.GameBanner == "" ? "realm_" + i.Folder + "_banner" : i.GameBanner }, { "yOffset", i.BannerY.ToString() }, { "name", key }, { "requirements", new object[0] }, { "id", i.Campaign } } } }, { "name", key }, { "requirements", new object[0] }, { "prerequisites", new[] { b.Id } }, { "id", i.Id } });
            put("texts.json", texts);
            if (i.Picture != null) using (Bitmap p = Whole(i)) Maker.Put(z, at + "island.png", Maker.Png(p));
            if (i.Banner != null) Maker.Put(z, at + "banner.png", i.Banner); else if (i.GameBanner == "") Maker.Put(z, at + "banner.png", Maker.Png(BannerOf(i)));
            byte[] icon = i.Icon ?? (i.Element != "" && i.Element != i.Root.Element ? Maker.Png(Story.Image("ui/" + IconName(i.Icon3) + ".png")) : null); if (icon != null) Maker.Put(z, at + "icon.png", icon);
            foreach (var m in i.More) Maker.Put(z, at + m.Key, m.Value);
        }

        static readonly Dictionary<Bitmap, Bitmap> banners = new Dictionary<Bitmap, Bitmap>();
        /// <summary>Without another choice, the banner is the picture of the island.</summary>
        public static Bitmap BannerOf(Isle i)
        {
            Bitmap p = i.Face, b; if (banners.TryGetValue(p, out b)) return b;
            b = new Bitmap(1024, 1024); using (Graphics g = Graphics.FromImage(b)) { Fine(g); float k = 1024f / Math.Max(p.Width, p.Height); g.DrawImage(p, (1024 - p.Width * k) / 2, (1024 - p.Height * k) / 2, p.Width * k, p.Height * k); } return banners[p] = b;
        }

        static Map Do(string action, Map args) { return new Map { { "Action", action }, { "Args", args } }; }

        static Map Sheet(Mission m, string folder, int number, string before, Map texts, ZipArchive z, string at)
        {
            Map d = Story.Copy(m.Raw ?? Story.Missions.Values.First(x => Get(x, "namelockey") == "a1_cu_m1_name")); string key = folder + "_m" + number, two = number.ToString("00"); Rule rule = Story.Rules.FirstOrDefault(r => r.Id == m.Rule); Bonus bonus = Story.Bonuses.FirstOrDefault(b => b.Element == m.Bonus);
            d["id"] = m.Id; d["namelockey"] = key + "_name"; texts[key + "_name"] = Maker.Line(m.Name); d["briefingDesc"] = key + "_briefing"; texts[key + "_briefing"] = m.Text.Trim() == "" ? " " : Maker.Line(m.Text); d["description"] = folder + ", mission " + number;
            d["requirements"] = before == null ? new object[0] : new object[] { new Map { { "conditions", new[] { "MISSION" } }, { "parameters", new[] { new Map { { "missionID", before } } } }, { "conditionMode", "OR" } } };
            d["rewards"] = m.Coins.Select(c => new Map { { "rewardTypes", new[] { "COINS" } }, { "rewardValues", new[] { new Map { { "coins", c.ToString() } } } } }).ToArray();
            d["enemyCharacterIDs"] = m.Enemies.Where(e => e != "").ToArray(); d["stagePrefab"] = d["islandType"] = m.Stage; d["battleModeBGM"] = m.Music;
            if (m.Deck == "auto" || m.Deck == "own") { d["enemyDeckIDs"] = new[] { m.DeckId }; Maker.Put(z, at + "deck" + two + ".json", utf.GetBytes(Story.Write(new Map { { "DeckCards", (m.Deck == "own" ? m.Cards : AutoDeck(m)).Select(c => new Map { { "CardDefId", c }, { "CardVariant", "None" } }).ToArray() }, { "isDefault", false }, { "description", folder + " " + number }, { "id", m.DeckId } }))); }
            else d["enemyDeckIDs"] = m.Deck == "none" ? new string[0] : m.Deck.Split(',');
            Map ai = d.ContainsKey("AIInfo") ? (Map)d["AIInfo"] : new Map(); if (!List(ai, "MoodDefIdList").Any()) ai["MoodDefIdList"] = new[] { "83bf8056-f533-4ea4-9775-6c32ddc8feee", "8a71d8e3-3841-4f99-8285-b6ff3a2af688" }; ai["MistakeProbability"] = m.Mistakes / 100.0; if (!ai.ContainsKey("FavoriteCharacterType")) { ai["FavoriteCharacterType"] = "None"; ai["FavoriteCharacterTargetProbability"] = 0.0; } d["AIInfo"] = ai;

            Map scripts = d.ContainsKey("scriptDictionary") ? (Map)d["scriptDictionary"] : new Map(); var acts = new List<object>();
            if (m.Rule == "raw") acts.AddRange(List(scripts, Moves).OfType<Map>().Where(a => { Map g = Story.Small(a); return !(Get(a, "Action") == "OverrideMaxHp" && seats.Contains(Get(g, "target"))); }));
            else
            {
                if (bonus != null) acts.AddRange(bonus.Acts.Cast<object>()); if (rule != null) acts.AddRange(rule.Acts.Cast<object>());
                for (int i = 0; i < 3; i++) if (m.Enemies[i] != "" && Story.Own.ContainsKey(m.Enemies[i])) foreach (string buff in Story.Own[m.Enemies[i]]) { acts.Add(Do("AddBuff", new Map { { "BuffName", buff }, { "Target", seats[i] } })); acts.Add(Do("Delay", new Map { { "Target", seats[i] }, { "duration", 2.0 }, { "sync", "true" } })); }
                Map model = Story.Missions.Values.First(x => Get(x, "namelockey") == "a1_cu_m1_name"); scripts = new Map { { "AddAdditionalStartupItems", ((Map)model["scriptDictionary"])["AddAdditionalStartupItems"] } }; if (rule != null && rule.Before.Count > 0) scripts[First] = rule.Before; d["scriptDictionary"] = scripts; d["playerDeckIDs"] = d["playerCharacterIDs"] = new object[0]; d["forcePlayerToUseDeck"] = false; d.Remove("enemyMirrorMode");
            }
            for (int i = 0; i < 3; i++) if (m.Enemies[i] != "" && m.Health[i] > 0) acts.Add(Do("OverrideMaxHp", new Map { { "target", seats[i] }, { "modifier", new Map { { "Mod", "=" + m.Health[i] } } }, { "changeCurrentMaxHp", "true" } }));
            scripts[Moves] = acts.ToArray();

            foreach (string k in new[] { "briefingCond1", "briefingCond2", "briefingCond3", "briefingCond4", "briefingCondInMatch" }) d.Remove(k);
            string tip = m.Rule == "raw" ? m.RawTip : rule != null ? rule.Tip : m.RawLines.Count > 0 && Lines(m).Any(l => l == "#" + m.RawLines[0]) ? m.RawTip : ""; int c2 = 0; foreach (string l in Lines(m)) { string k = l.StartsWith("#") ? l.Substring(1) : key + "_param_" + (c2 + 1); if (!l.StartsWith("#")) { texts[k] = l; if (tip == "" && l == m.Tip.Trim()) tip = k; } d["briefingCond" + ++c2] = k; } if (tip != "") d["briefingCondInMatch"] = tip;
            if (m.Picture != null) { d["missionSelectIcon"] = "realm_" + folder + "_m" + two; Maker.Put(z, at + "m" + two + ".png", m.Picture); } else d["missionSelectIcon"] = m.Icon != "" ? m.Icon : UsualIcon(m);
            return d;
        }

        // --- Open --------------------------------------------------------------------------------------

        static List<Mission> Sheets(SortedDictionary<string, byte[]> files, string at, string r, Func<string, string> say, Func<string, string> own, Func<string, string> text)
        {
                var decks = new Dictionary<string, List<string>>(); foreach (string k in files.Keys.Where(k => Regex.IsMatch(k, "^" + Regex.Escape(at) + @"deck[^/]*\.json$")).ToList()) { Map q = Story.Parse(text(k)); decks[Get(q, "id")] = List(q, "DeckCards").OfType<Map>().Select(c => Get(c, "CardDefId")).ToList(); files.Remove(k); }
                var read = new List<Mission>(); Func<string, byte[]> take = n => { byte[] v; if (!files.TryGetValue(at + n, out v)) return null; files.Remove(at + n); return v; };
                foreach (string k in files.Keys.Where(k => Regex.IsMatch(k, "^" + Regex.Escape(at) + @"mission[^/]*\.json$")).ToList())
                {
                    Map q = Story.Parse(text(k)); Mission m = Read(q, say, own, decks); string name = Path.GetFileNameWithoutExtension(k); if (m.Icon.StartsWith("realm_")) { m.Picture = take(m.Icon.Substring(m.Icon.LastIndexOf('_') + 1) + ".png"); m.Icon = ""; }
                    Match s = Regex.Match(r, "^stage=" + name + ",(.*)$", RegexOptions.Multiline); if (s.Success) m.ModStage = s.Groups[1].Value.Trim(); read.Add(m); files.Remove(k);
                }
                return read;
        }

        /// <summary>Adds the islands of a .zip to the map. Returns its name and its author.</summary>
        public static string[] Open(string path, List<Isle> all)
        {
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal); using (ZipArchive z = ZipFile.OpenRead(path)) foreach (ZipArchiveEntry e in z.Entries) if (!e.FullName.EndsWith("/") && (e.FullName == "mod.txt" || e.FullName.StartsWith("realms/"))) using (Stream s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); files[e.FullName] = m.ToArray(); }
            Func<string, string> text = n => files.ContainsKey(n) ? Encoding.UTF8.GetString(files[n]).TrimStart('\ufeff').Replace("\r", "") : ""; Func<string, string, string> word = (s, k) => { Match m = Regex.Match(s, "^" + k + "=(.*)$", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : ""; };
            var folders = files.Keys.Where(k => k.EndsWith("/realm.txt")).Select(k => k.Substring(0, k.Length - 9)).ToList(); if (folders.Count == 0) throw new InvalidDataException("This .zip holds no realm.");
            var made = new List<Isle>(); var changed = new Dictionary<string, Mission>();
            foreach (string at in folders)
            {
                string r = text(at + "realm.txt"); Map d = Story.Parse(text(at + "island.json")), camp = List(d, "campaigns").OfType<Map>().FirstOrDefault(), t = files.ContainsKey(at + "texts.json") ? Story.Parse(text(at + "texts.json")) : new Map(); Func<string, string> own = k => { object v; return k != "" && t.TryGetValue(k, out v) ? Convert.ToString(v) : ""; }, say = k => own(k) != "" ? own(k).Trim() : Story.Say(k);
                if (word(r, "change") == "1") { foreach (Mission m in Sheets(files, at, r, say, own, text)) if (Story.Missions.ContainsKey(m.Id)) changed[m.Id] = m; continue; }
                string after = word(r, "after"), folder = at.Trim('/'); folder = folder.Substring(folder.LastIndexOf('/') + 1); var i = new Isle { Mine = true, Folder = folder, Id = Get(d, "id"), Campaign = Get(camp, "id"), Name = say(Get(d, "name")), Locked = own(Get(d, "name") + "_locked_reason"), BannerY = (int)Number(Get(camp, "yOffset")) };
                i.Before = made.Concat(all.Where(x => !x.Mine)).FirstOrDefault(x => x.Id == after); if (i.Before == null) throw new InvalidDataException("The island before " + i.Name + " is not here."); if (word(r, "standin") != "") i.StandIn = word(r, "standin"); Follow(i);
                float[] p = word(r, "place").Split(',').Select(Number).ToArray(), a = word(r, "arrow").Split(',').Select(Number).ToArray(); if (p.Length == 2) { i.X = i.Before.X + p[0]; i.Y = i.Before.Y + p[1]; } else { i.X = i.Before.X + 2600; i.Y = i.Before.Y - 1500; } PointF b = i.Before.Button; if (a.Length == 6) { i.From = new PointF(b.X + a[0], b.Y + a[1]); i.To = new PointF(b.X + a[2], b.Y + a[3]); }
                Func<string, byte[]> take = n => { byte[] v; if (!files.TryGetValue(at + n, out v)) return null; files.Remove(at + n); return v; };
                byte[] art = take("island.png"); if (art != null) using (var whole = new Bitmap(new MemoryStream(art))) { i.Picture = Cut(whole); i.Size = (int)Math.Round(100 * Math.Max(i.W * i.Picture.Width / whole.Width, i.H * i.Picture.Height / whole.Height) / Usual); }
                i.Icon = take("icon.png"); if (i.Icon != null) foreach (string e in Elements) if (Maker.Png(Story.Image("ui/" + IconName(e) + ".png")).SequenceEqual(i.Icon)) { i.Element = e; i.Icon = null; break; }
                string banner = Get(camp, "banner"); if (banner.StartsWith("realm_")) i.Banner = take("banner.png"); else i.GameBanner = banner;
                var read = Sheets(files, at, r, say, own, text).ToDictionary(m => m.Id);
                foreach (string id in List(camp, "missionIDs").Cast<string>()) if (read.ContainsKey(id)) i.Missions.Add(read[id]);
                i.MoreLines = r.Split('\n').Where(l => l.StartsWith("effect=")).ToList(); foreach (string k in files.Keys.Where(k => k.StartsWith(at)).ToList()) { string n = k.Substring(at.Length); if (n != "realm.txt" && n != "island.json" && n != "texts.json" && n != "log.txt") i.More[n] = files[k]; files.Remove(k); }
                made.Add(i);
            }
            all.RemoveAll(x => x.Mine); foreach (Isle i in all) for (int n = 0; n < i.Missions.Count; n++) { Mission m; string id = i.Missions[n].Id; i.Missions[n] = changed.TryGetValue(id, out m) ? m : Read(Story.Missions[id], Story.Say, null, null); if (m != null) m.Coins = Original(m).Coins.ToArray(); } all.AddRange(made); string w = text("mod.txt"); return new[] { word(w, "name"), word(w, "author") };
        }
    }
}
