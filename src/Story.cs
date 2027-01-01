// The story of the game: its map, its islands and its missions. Read once from the player's own copy, like the cards, into realms.zip.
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
using System.Web.Script.Serialization;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    class CardInfo { public string Id, Name, Element, Type, Picture; public int Cost; public string[] Only; public bool Usual; public override string ToString() { return Cost + "   " + Name + (Element == "NONE" ? "" : "   (" + Element.ToLower() + ")"); } }
    class Rule { public string Id, Text, Line, Tip; public ArrayList Acts, Before; public override string ToString() { return Text; } }
    class Bonus { public string Element, Against, Line3, Line4; public ArrayList Acts; public override string ToString() { return Extract.Title(Element); } }

    static class Story
    {
        public static string File { get { return Path.Combine(BattlecastMaker.Extract.Folder, "realms.zip"); } }
        public static string Trouble { get { return Path.Combine(BattlecastMaker.Extract.Folder, "realms_error.txt"); } }
        static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 1 << 28, RecursionLimit = 200 };
        public static T Copy<T>(T o) { return json.Deserialize<T>(json.Serialize(o)); }
        public static string Write(object o) { return json.Serialize(o); }
        public static Map Parse(string s) { return json.Deserialize<Map>(s.TrimStart('\ufeff')); }
        static string Get(Map m, string k) { return BattlecastMaker.Extract.Get(m, k); }
        internal static IEnumerable<object> List(Map m, string k) { object v; m.TryGetValue(k, out v); return v is string || !(v is IEnumerable) ? Enumerable.Empty<object>() : ((IEnumerable)v).Cast<object>(); }

        // --- Taken from the game -------------------------------------------------------------------------

        const string Portraits = "assets/activegameassets/cards/portraits/";
        static readonly string[] Sprites = { "coin", "day_checkmark", "day_filled", "dialogbox", "campaign_frame_InnerShadow", "campaign_meter_cropped", "DialogFrame_Halved", "gradient_overlay_720", "meter_backing", "mission_header_coverup", "mission_select_image_overlay_360", "mission_select_popup_bottom", "mission_select_popup_left", "mission_select_popup_mid", "mission_select_popup_right", "mission_select_popup_top", "mission_star", "play_btn", "Slideout_Bottom", "Slideout_Right", "Slideout_Top", "star_backing", "TutorialDialogCharacter", "TutorialDialogCharacter_Kaos", "window_deselect_bottom", "window_deselect_left", "window_deselect_right", "window_deselect_top" };

        public static void Extract(Game game, List<KeyValuePair<string, string>> definitions, Action<double> step)
        {
            Map words = Words(); Func<string, string> say = k => { object v; return k != "" && words.TryGetValue(k, out v) && (string)v != k ? (string)v : ""; };
            var missions = new Dictionary<string, Map>(); var decks = new Map(); var cards = new List<Map>(); var people = new Dictionary<string, Map>(); var buffs = new Dictionary<string, string>(); Map story = null;
            foreach (var d in definitions)
            {
                string s = d.Value.TrimStart('\ufeff', ' ', '\r', '\n', '\t'); if (!s.StartsWith("{")) continue; Map m; try { m = json.Deserialize<Map>(s); } catch (Exception) { continue; } string id = Get(m, "id");
                if (m.ContainsKey("islands")) { if (story == null || List(m, "islands").Count() > List(story, "islands").Count()) story = m; }
                else if (m.ContainsKey("missionBehaviorDictionary")) missions[id] = m;
                else if (m.ContainsKey("DeckCards")) decks[id] = List(m, "DeckCards").OfType<Map>().Select(c => Get(c, "CardDefId")).ToArray();
                else if (m.ContainsKey("OnDropCardJson")) cards.Add(m); else if (m.ContainsKey("BuffName")) buffs[id] = Get(m, "BuffName"); else if (m.ContainsKey("characterlockey")) people[id] = m;
            }
            if (story == null || missions.Count == 0) throw new BattlecastBuilder.BuildException("The story of the game was not found in this file.");
            var used = List(story, "islands").OfType<Map>().SelectMany(i => List(i, "campaigns")).OfType<Map>().SelectMany(c => List(c, "missionIDs")).Select(o => (string)o).Where(missions.ContainsKey).Distinct().ToList();

            // What the game itself adds to a fight: the rule of the mission, the bonus of the realm, and what a few enemies always have
            string[] seat = { "PlayerB_CharacterOne", "PlayerB_CharacterTwo", "PlayerB_CharacterThree" }; var rules = new List<Map>(); var bonuses = new List<Map>(); var own = new Dictionary<string, List<string>>(); var times = new Dictionary<string, int>();
            foreach (string id in used)
            {
                Map m = missions[id], sd = m["scriptDictionary"] as Map; var acts = List(sd, "AddAdditionalSinglePlayerMissionItems").OfType<Map>().ToList(); Func<Map, Map> args = a => Small(a); Func<Map, string> buff = a => { string b; return Get(a, "Action") == "AddBuff" && buffs.TryGetValue(Get(args(a), "BuffName"), out b) ? b : ""; };
                var rule = acts.Where(a => Regex.IsMatch(buff(a), "^[a-z]+mission\\d+behavior|^(cogofwar|ghostswords)buff")).ToList(); string about = say(Get(m, "briefingCond1")), what = string.Join(",", rule.Select(buff).Distinct().ToArray());
                if (rule.Count > 0 && about != "" && !what.StartsWith("lifemission4") && !what.StartsWith("lifemission7") && !what.StartsWith("lifemission8")) rules.Add(new Map { { "id", what }, { "text", about }, { "line", Get(m, "briefingCond1") }, { "tip", Get(m, "briefingCondInMatch") }, { "acts", acts.Where(a => rule.Contains(a) || !Regex.IsMatch(Get(a, "Action"), "^(AddBuff|Delay|Condition|OverrideMaxHp)$")).ToList() }, { "before", List(sd, "PreAddAdditionalStartupItems").ToArray() } });
                var bonus = acts.Where(a => buff(a).StartsWith("elementalassault") || Get(a, "Action") == "Condition" && Get(args(a), "Expression").Contains("CHARACTERELEMENT")).ToList(); Match q = Regex.Match(string.Join(" ", bonus.Select(a => Get(args(a), "Expression")).ToArray()), "CHARACTERELEMENT == (\\w+)");
                if (bonus.Count == 4 && q.Success && Get(m, "briefingCond4") != "" && !bonuses.Any(b => (string)b["el"] == q.Groups[1].Value)) bonuses.Add(new Map { { "el", q.Groups[1].Value }, { "l3", Get(m, "briefingCond3") }, { "l4", Get(m, "briefingCond4") }, { "acts", bonus } });
                var who = List(m, "enemyCharacterIDs").Select(o => (string)o).ToList();
                for (int i = 0; i < who.Count && i < 3; i++)
                {
                    var has = acts.Where(a => Get(args(a), "Target") == seat[i] && Regex.IsMatch(buff(a), "^spellpunk|ability")).Select(a => Get(args(a), "BuffName")).ToList();
                    int n; times.TryGetValue(who[i], out n); times[who[i]] = n + 1; if (!own.ContainsKey(who[i])) own[who[i]] = new List<string>(); own[who[i]].AddRange(has);
                }
            }
            foreach (string e in own.Keys.ToList()) own[e] = own[e].GroupBy(b => b).Where(g => g.Count() * 2 > times[e]).Select(g => g.Key).ToList();        // nearly always there
            var list = new List<object>(); var pictures = new Dictionary<string, string>();
            foreach (Map c in cards)
            {
                string name = say(Get(c, "CardName")), kind = Get(c, "CardType"), art = List(c, "PortraitMaterialOrTexturePaths").Select(o => o as string).FirstOrDefault() ?? ""; if (kind == "BasicAttack" || kind == "SpecialAttack" || name == "") continue;
                if (art != "") pictures["Spells/" + art] = name;
                list.Add(new object[] { Get(c, "id"), BattlecastMaker.Extract.Title(name), Get(c, "Element").ToUpper(), Get(c, "GemCost") == "" ? 0 : c["GemCost"], kind, List(c, "LimitedToCharacter").ToArray(), Get(c, "IsEligibleForAutoPopulation") == "True" && Get(c, "SetId") == "1", art == "" ? "" : "Spells/" + art });
            }
            foreach (Map m in missions.Values) if (Get(m, "missionSelectIcon") != "" && !pictures.ContainsKey(Get(m, "missionSelectIcon"))) pictures[Get(m, "missionSelectIcon")] = say(Get(m, "namelockey"));
            foreach (Map c in List(story, "islands").OfType<Map>().SelectMany(i => List(i, "campaigns")).OfType<Map>()) if (!pictures.ContainsKey(Get(c, "banner"))) pictures[Get(c, "banner")] = say(Get(c, "name"));

            string temp = File + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create)) using (var z = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Action<string, byte[]> put = (name, data) => { using (Stream s = z.CreateEntry(name, CompressionLevel.Fastest).Open()) s.Write(data, 0, data.Length); };
                Pack scene = Pack.Scene(game.Read("assets/AssetBundles/scenes/islandselect")), atlases = game.Bundle("gui/atlases"), shared = game.Bundle("shared_assets.sab");
                put("title.txt", Encoding.UTF8.GetBytes(FontOutlines.Write((byte[])shared.Of(128).First(t => t.Name == "CCHeroSandwichMeat").Read()["m_FontData"])));
                // Pictures of the map: the islands and the backs of the windows are widgets, the sky and the lightning are on 3D shapes
                var seen = new HashSet<string>();
                Action<Pack.Thing, bool> picture = (t, alpha) => { if (t == null || t.Class != 28 || !seen.Add(t.Name)) return; try { using (Bitmap b = Bits.Read(t).Bitmap(alpha)) put("map/" + t.Name + ".png", Maker.Png(b)); } catch (Exception) { } };
                foreach (Pack.Thing t in scene.Of(114).ToList()) { Map m; try { m = t.Read(); } catch (Exception) { continue; } if (m.ContainsKey("mTexture") && m.ContainsKey("mWidth")) picture(scene.Follow(m["mTexture"]), true); }
                foreach (Pack.Thing t in scene.Of(23).ToList()) foreach (object p in List(t.Read(), "m_Materials")) { Pack.Thing k = t.Home.Follow(p); if (k == null || !Regex.IsMatch(k.Name, "^CloudTile_Skl?y|UIFLOW$")) continue; foreach (Map x in List((Map)k.Read()["m_SavedProperties"], "m_TexEnvs").OfType<Map>()) if (Named(x["first"]) == "_MainTex") picture(k.Home.Follow(((Map)x["second"])["m_Texture"]), false); }
                step(0.2);
                // Pieces of the windows, cut out of their sheets
                var cut = new StringBuilder(); var left = new HashSet<string>(Sprites.Concat("air earth fire life magic gear undead water".Split(' ').Select(e => "element-Icons_" + e + "_selected")));
                foreach (Pack home in new[] { atlases, scene }) foreach (Pack.Thing t in home.Everywhere(114))
                {
                    Map m; try { m = t.Read(); } catch (Exception) { continue; } if (!m.ContainsKey("mSprites")) continue; var all = List(m, "mSprites").OfType<Map>().ToList(); if (!all.Any(s => left.Contains(Get(s, "name")))) continue;
                    Pack.Thing thing = t.Home.Follow(m["m_GameObject"]); string sheet = thing == null ? "" : thing.Name; Pack.Thing page = atlases.Of(28).FirstOrDefault(p => p.Name == sheet + "_0"); if (page == null) continue;
                    if (sheet != "MissionSelectUI" && sheet != "MissionSelectUI2" && sheet != "MenuGUIAtlas") continue;
                    using (Bitmap b = Bits.Read(page).Bitmap(true))
                    {
                        Func<Map, string, int> n = (s, k) => Convert.ToInt32(s[k]); int far = all.Max(s => n(s, "x") + n(s, "width")), side = 64; while (side < far) side *= 2; float k2 = Math.Max(1, (float)b.Width / side), size = m.ContainsKey("mPixelSize") ? Convert.ToSingle(m["mPixelSize"]) : 1;
                        foreach (Map s in all) if (left.Remove(Get(s, "name")))
                            using (Bitmap c = b.Clone(new Rectangle((int)(n(s, "x") * k2), (int)(n(s, "y") * k2), (int)(n(s, "width") * k2), (int)(n(s, "height") * k2)), PixelFormat.Format32bppArgb))
                            { put("ui/" + Get(s, "name") + ".png", Maker.Png(c)); cut.AppendLine(Get(s, "name") + "\t" + string.Join("\t", new[] { "borderLeft", "borderRight", "borderTop", "borderBottom" }.Select(k => (n(s, k) * size).ToString(CultureInfo.InvariantCulture)).Concat(new[] { k2.ToString(CultureInfo.InvariantCulture), size.ToString(CultureInfo.InvariantCulture) }).ToArray())); }
                    }
                }
                put("ui.txt", Encoding.UTF8.GetBytes(cut.ToString())); step(0.3);

                Pack art = game.Bundle("dynamic_cards.sab"); var found = new Map(); int done = 0;
                var index = new Dictionary<string, Pack.Thing>(); foreach (var c in art.Container) if (c.Value.Class == 28 && c.Key.StartsWith(Portraits)) index[c.Key.Substring(Portraits.Length, c.Key.LastIndexOf('.') - Portraits.Length)] = c.Value;
                foreach (var p in pictures) { Pack.Thing t; if (index.TryGetValue(p.Key.ToLowerInvariant(), out t)) try { using (Bitmap b = Bits.Read(t).Bitmap(false)) using (Bitmap s = Fit(b, 320)) put("art/" + p.Key + ".jpg", Jpeg(s)); found[p.Key] = BattlecastMaker.Extract.Title(p.Value); } catch (Exception) { } if (++done % 20 == 0) step(0.3 + 0.6 * done / pictures.Count); }
                var faces = new Map();
                foreach (var c in people) { string f = List(c.Value, "characterPortraitMaterialNames").Select(o => o as string).FirstOrDefault() ?? Get(c.Value, "PrefabName"); Pack.Thing t; if (index.TryGetValue("characters/" + f.ToLowerInvariant(), out t)) try { using (Bitmap b = Bits.Read(t).Bitmap(true)) using (var s = new Bitmap(128, 128, PixelFormat.Format32bppArgb)) { using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(b, 0, 0, 128, 128); } put("face/" + c.Key + ".png", Maker.Png(s)); } faces[c.Key] = f; } catch (Exception) { } }
                put("story.json", Encoding.UTF8.GetBytes(json.Serialize(new Map { { "islands", story["islands"] }, { "missions", missions.Values.ToArray() }, { "decks", decks }, { "cards", list }, { "rules", rules }, { "bonuses", bonuses }, { "own", own.Where(o => o.Value.Count > 0).ToDictionary(o => o.Key, o => (object)o.Value) }, { "pictures", found } })));
            }
            if (System.IO.File.Exists(File)) System.IO.File.Delete(File); System.IO.File.Move(temp, File); step(1);
        }
        static string Named(object o) { return o is Map ? (string)((Map)o)["name"] : o as string; }
        internal static Map Small(Map act) { object a; act.TryGetValue("Args", out a); return BattlecastMaker.Extract.Small(a); }
        static Map Words() { return BattlecastMaker.Extract.Texts(); }
        static Bitmap Fit(Image b, int side) { float k = Math.Min(1, (float)side / Math.Max(b.Width, b.Height)); var o = new Bitmap(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)), PixelFormat.Format24bppRgb); using (Graphics g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; using (var w = new ImageAttributes()) { w.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(b, new Rectangle(0, 0, o.Width, o.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, w); } } return o; }
        static byte[] Jpeg(Image i) { using (var m = new MemoryStream()) { var q = new EncoderParameters(1); q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L); i.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); return m.ToArray(); } }

        // --- Read back ----------------------------------------------------------------------------------

        static ZipArchive zip; static Map words; static readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>(); static Dictionary<string, float[]> borders;
        public static List<Map> Islands; public static Dictionary<string, Map> Missions; public static Dictionary<string, string[]> Decks; public static List<CardInfo> Cards; public static List<Rule> Rules; public static List<Bonus> Bonuses; public static Dictionary<string, string[]> Own; public static Map Pictures; public static CardStudio.TypeFace Title;
        public static string Say(string key) { object v; return key != null && words.TryGetValue(key, out v) && (string)v != key ? (string)v : ""; }

        public static void Open()
        {
            if (Islands != null) return; words = Words(); zip = ZipFile.OpenRead(File); Map d = json.Deserialize<Map>(Encoding.UTF8.GetString(Bytes("story.json")));
            Missions = List(d, "missions").OfType<Map>().ToDictionary(m => Get(m, "id")); Decks = ((Map)d["decks"]).ToDictionary(k => k.Key, k => ((IEnumerable)k.Value).Cast<string>().ToArray()); Pictures = (Map)d["pictures"]; Own = ((Map)d["own"]).ToDictionary(k => k.Key, k => ((IEnumerable)k.Value).Cast<string>().ToArray());
            Cards = List(d, "cards").Cast<ArrayList>().Select(c => new CardInfo { Id = (string)c[0], Name = (string)c[1], Element = (string)c[2], Cost = Convert.ToInt32(c[3]), Type = (string)c[4], Only = ((IEnumerable)c[5]).Cast<string>().ToArray(), Usual = (bool)c[6], Picture = (string)c[7] }).ToList();
            Rules = List(d, "rules").OfType<Map>().Select(r => new Rule { Id = (string)r["id"], Text = (string)r["text"], Line = (string)r["line"], Tip = (string)r["tip"], Acts = (ArrayList)r["acts"], Before = (ArrayList)r["before"] }).ToList();
            Bonuses = List(d, "bonuses").OfType<Map>().Select(r => new Bonus { Element = (string)r["el"], Line3 = (string)r["l3"], Line4 = (string)r["l4"], Acts = (ArrayList)r["acts"] }).ToList();
            borders = Encoding.UTF8.GetString(Bytes("ui.txt")).Split('\n').Select(l => l.Trim().Split('\t')).Where(p => p.Length == 7).ToDictionary(p => p[0], p => p.Skip(1).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray());
            Title = new CardStudio.TypeFace(Encoding.UTF8.GetString(Bytes("title.txt")).Split('\n')); Islands = List(d, "islands").OfType<Map>().ToList();
        }
        static byte[] Bytes(string name) { ZipArchiveEntry e = zip.GetEntry(name); if (e == null) return null; using (Stream s = e.Open()) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
        /// <summary>A picture of the game, null if it is not there. Do not dispose it.</summary>
        public static Bitmap Image(string name) { Bitmap b; if (!images.TryGetValue(name, out b)) { byte[] d = Bytes(name); images[name] = b = d == null ? null : new Bitmap(new MemoryStream(d)); } return b; }
        public static float[] Border(string sprite) { float[] b; return borders.TryGetValue(sprite, out b) ? b : new float[] { 0, 0, 0, 0, 1, 1 }; }
    }
}
