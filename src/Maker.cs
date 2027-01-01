// The part of CastMaker that writes the card: no window here. A card is a list of steps, turned into the actions of the game.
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
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    // One kind of effect. {0}: amount, {1}: target, in the sentence of the card.
    class Kind
    {
        public string Id, Name, Text, Who;          // Who: which targets make sense: E enemy, P mine, A all of them, "" none
        public int Low, High, Usual, By = 1;        // High 0: no amount
        public string Group = "me";                 // which kind of gear can do it: see GroupOf
        public bool Code, Worn, Both;               // Worn: only for a gear, works all the time. Both: a spell or a gear can do it
        public Kind(string id, string name, string who, int low, int high, int usual, int by, string text) { Id = id; Name = name; Who = who; Low = low; High = high; Usual = usual; By = by; Text = text; }
    }

    class Target
    {
        public string Id, Name, Text, Side;
        public Target(string id, string name, string side, string text) { Id = id; Name = name; Side = side; Text = text; }
    }

    class Step
    {
        public string Kind = "damage", Target = "chosen", Element = "FIRE", Trigger = "end";
        public int Amount = 40, Chance = 1;         // Chance: 1 in N
    }

    class Look
    {
        public string Name, Element, Who, Side;
        public int At;
        public bool Gear; public string Thing, Sprite, Buff, Group;     // a gear: the object that turns around the Skylander, its icon, and its id in the game
        public ArrayList Actions;
        public override string ToString() { return Name; }
    }

    /// <summary>Anyone with a model: Skylanders, villains, their troops.</summary>
    class Someone { public string File, Name; public bool Mine, Changed; public override string ToString() { return (Changed ? "* " : "") + Name; } }

    /// <summary>What the game says of a character. Health and Power: at rank 1, 2, 3.</summary>
    class Sheet2 { public string Id, Name, File, Element; public bool Mine, Changed; public int[] Health, Power; public override string ToString() { return (Changed ? "* " : "") + Name; } }

    class Hero { public string Id, Name, Element, File, Bank, Voice; public float Sound; public int[] Health, Power; public ArrayList Attack = new ArrayList(); public override string ToString() { return Name; } }

    class Card
    {
        public string Id = Guid.NewGuid().ToString(), Title = "MY CARD", Text = "", Author = "", Element = "NONE", Rarity = "rare", Hero = "", On = "enemy", Look = "";
        public int Cost = 3;
        public bool Gear, Relic;                    // a relic is made like a gear, but it belongs to the player and it has health
        public int Health = 40;
        public bool OwnText;
        public List<Step> Steps = new List<Step>();
        public byte[] Picture;                      // PNG, 512 x 512
    }

    static class Maker
    {
        public static readonly string[] Elements = { "NONE", "AIR", "EARTH", "FIRE", "LIFE", "MAGIC", "TECH", "UNDEAD", "WATER" };
        public static readonly string[] Rarities = { "common", "rare", "epic", "ultimate" };

        public static readonly Kind[] Kinds =
        {
            new Kind("damage", "Deal damage", "EA", 10, 500, 40, 10, "Deal {0} damage to {1}."),
            new Kind("power", "Deal damage equal to my power", "EA", 0, 0, 0, 1, "Deal damage equal to your active Skylander's power to {1}."),
            new Kind("drain", "Drain health", "E", 10, 500, 30, 10, "Drain {0} health from {1}."),
            new Kind("heal", "Heal", "PA", 10, 500, 50, 10, "Restore {0} health to {1}."),
            new Kind("maxup", "Give max health", "P", 10, 500, 40, 10, "Give {1} +{0} max health."),
            new Kind("maxdown", "Remove max health", "E", 10, 300, 20, 10, "Give {1} -{0} max health."),
            new Kind("draw", "Draw cards", "", 1, 5, 1, 1, "Draw {0} card(s)."),
            new Kind("gems", "Gain gems this turn", "", 1, 5, 1, 1, "Gain {0} gem(s) this turn."),
            new Kind("maxgem", "Gain a gem for the rest of the battle", "", 1, 2, 1, 1, "Gain {0} max gem(s)."),
            new Kind("card", "Get a random card of an element", "", 0, 0, 0, 1, "Gain a random {2} card."),
            new Kind("rank", "Rank up", "P", 0, 0, 0, 1, "Rank up {1}."),
            new Kind("snare", "Snare (it cannot swap)", "E", 0, 0, 0, 1, "Snare {1}."),
            new Kind("mute", "Mute (it cannot use its cards)", "E", 0, 0, 0, 1, "Mute {1}."),
            new Kind("subdue", "Subdue (it cannot attack)", "E", 0, 0, 0, 1, "Subdue {1}."),
            new Kind("break", "Destroy its gear", "E", 0, 0, 0, 1, "Destroy the gear of {1}."),
            new Kind("steal", "Steal its gear", "E", 0, 0, 0, 1, "Steal the gear of {1}."),
            new Kind("swapin", "Swap in the chosen character", "C", 0, 0, 0, 1, "Swap it in."),
            new Kind("swaphealth", "Swap health with it (new effect, uses code)", "C", 0, 0, 0, 1, "Swap health with it.") { Code = true },
            new Kind("revive", "Bring a knocked out ally back", "K", 10, 300, 100, 10, "Return a knocked out ally to your sidelines with {0} health."),
            new Kind("ko", "Knock out", "EP", 0, 0, 0, 1, "Knock out {1}."),
            new Kind("boost", "More power", "", 10, 200, 10, 10, "+{0} power.") { Worn = true },
            new Kind("armor", "Less damage from attacks", "", 10, 200, 20, 10, "Attacks deal -{0} damage to owner.") { Worn = true },
            new Kind("shield", "Less damage from everything", "", 10, 200, 10, 10, "-{0} damage from all sources.") { Worn = true },
            new Kind("weak", "Less power", "", 10, 200, 20, 10, "-{0} power.") { Worn = true, Group = "enemy" },
            new Kind("teampower", "More power for all my team", "", 10, 200, 10, 10, "Give each ally +{0} power.") { Worn = true, Group = "relic" },
            new Kind("foepower", "Less power for all enemies", "", 10, 200, 10, 10, "Give each enemy -{0} power.") { Worn = true, Group = "relic" },
            new Kind("teamarmor", "Less damage from the attacks of the enemy", "", 10, 200, 20, 10, "Enemy attacks deal -{0} damage.") { Worn = true, Group = "relic" },
            new Kind("spells", "Double damage of my spells", "", 0, 0, 0, 1, "You and your allies get x2 spell damage.") { Worn = true, Group = "relic" },
            new Kind("tough", "More max health while it is on", "", 10, 500, 40, 10, "+{0} max health.") { Worn = true },
        };

        static readonly string[] both = { "damage", "heal", "maxup", "maxdown", "draw", "card", "rank", "snare", "mute", "subdue", "break" };
        public static IEnumerable<Kind> KindsFor(Card c) { string g = GroupOf(c); return c.Gear ? Kinds.Where(k => k.Worn && k.Group == g).Concat(Kinds.Where(k => both.Contains(k.Id) && (g != "enemy" || k.Id != "draw" && k.Id != "card") || g == "relic" && k.Id == "gems")) : Kinds.Where(k => !k.Worn); }

        /// <summary>"me": a gear for my Skylander. "enemy": a gear put on the enemy. "relic". "": a spell.</summary>
        public static string GroupOf(Card c) { return !c.Gear ? "" : c.Relic ? "relic" : c.On == "enemy" ? "enemy" : "me"; }

        // When a gear does something: id, name, words, list of the definition, condition. The conditions are those of the gears of the game.
        public static readonly string[][] Triggers =
        {
            new[] { "begin", "My turn starts", "At the start of your turn, ", "OnBeginTurn", "BuffOwner.PLAYERTYPE == ActivePlayerCharacter.PLAYERTYPE" },
            new[] { "end", "My turn ends", "At the end of your turn, ", "OnEndTurn", "BuffOwner.PLAYERTYPE == ActivePlayerCharacter.PLAYERTYPE" },
            new[] { "attack", "It attacks", "After owner attacks, ", "OnDamageDealt", "DamagedAgent.PLAYERTYPE != BuffOwner.PLAYERTYPE && DamagingAgent.AGENTINSTANCE == BuffOwner.AGENTINSTANCE && ACTIONSOURCETYPE IS ATTACK && DamagedAgent.ISACTIVE" },
            new[] { "hit", "It is attacked", "When owner is attacked, ", "OnDamageReceived", "DamagedAgent.AGENTINSTANCE == BuffOwner.AGENTINSTANCE && DamagingAgent.PLAYERTYPE != BuffOwner.PLAYERTYPE && ACTIONSOURCETYPE == ATTACK" },
            new[] { "in", "It swaps in", "When owner swaps in, ", "OnCharacterSwap", "SwapIn.AGENTINSTANCE == BuffOwner.AGENTINSTANCE" },
            new[] { "out", "It swaps out", "When owner swaps out, ", "OnCharacterSwap", "SwapOut.AGENTINSTANCE == BuffOwner.AGENTINSTANCE" },
            new[] { "now", "Once, when played", "", "", "" },
        };
        // Same for a gear on an enemy: "owner" is the enemy who wears it
        static readonly string[][] onEnemy = Triggers.Select(t => t[0] == "begin" ? new[] { t[0], "Its turn starts", "At the start of owner's turn, ", t[3], t[4] } : t[0] == "end" ? new[] { t[0], "Its turn ends", "At the end of owner's turn, ", t[3], t[4] } : t).ToArray();
        // When a relic does something. The conditions are those of the relics of the game: Everflowing Fountain, Arkeyan Ice Chest, Heart of the Forest, Arcane Prism, Screamcatcher, Kraken's Beak, Rearview Mirror.
        static readonly string[][] ofRelic =
        {
            Triggers[0], Triggers[1],
            new[] { "attack", "An ally attacks", "When an ally attacks, ", "OnDamageDealt", "DamagingAgent.PLAYERTYPE == BuffOwner.PLAYERTYPE && ACTIONSOURCETYPE IS ATTACK" },
            new[] { "spell", "I play a spell", "When you play a spell, ", "OnDropCard", "( ACTIONSOURCETYPE IS SPELL ) && ( ActivePlayerCharacter.PLAYERTYPE == BuffOwner.PLAYERTYPE )" },
            new[] { "foecard", "The enemy plays a card", "When the enemy plays a card, ", "OnDropCard", "ActivePlayerCharacter.PLAYERTYPE != BuffOwner.PLAYERTYPE && ! ( ACTIONSOURCETYPE IS ATTACK || ACTIONSOURCETYPE IS ABILITY )" },
            new[] { "in", "An ally swaps in", "When an ally swaps in, ", "OnCharacterSwap", "SwapIn.PLAYERTYPE == BuffOwner.PLAYERTYPE" },
            new[] { "out", "An ally swaps out", "When an ally swaps out, ", "OnCharacterSwap", "SwapOut.PLAYERTYPE == BuffOwner.PLAYERTYPE" },
            Triggers[6],
        };
        public static string[][] TriggersFor(Card c) { string g = GroupOf(c); return g == "relic" ? ofRelic : g == "enemy" ? onEnemy : Triggers; }
        public static string[] TriggerOf(Step s, Card c) { return TriggersFor(c).FirstOrDefault(t => t[0] == s.Trigger) ?? TriggersFor(c)[1]; }
        public static IEnumerable<Look> LooksFor(Card c) { string g = GroupOf(c); return Looks.Where(l => l.Group == g); }
        public static Look LookOf(Card c) { return LooksFor(c).FirstOrDefault(l => l.Name == c.Look) ?? (c.Gear ? LooksFor(c).FirstOrDefault(l => l.Who == "") : null); }

        /// <summary>The first effect of a new card of this type.</summary>
        public static string FirstOf(Card c) { switch (GroupOf(c)) { case "me": return "boost"; case "enemy": return "weak"; case "relic": return "teampower"; } return "damage"; }

        /// <summary>To another type of card: what this one cannot do is replaced.</summary>
        public static void Turn(Card c, string type) { c.Gear = type != "spell"; c.Relic = type == "relic"; c.On = c.Gear ? "me" : "enemy"; Suit(c); }
        public static void Suit(Card c)
        {
            c.Look = ""; var can = KindsFor(c).ToList();
            foreach (Step s in c.Steps) { if (TriggersFor(c).All(t => t[0] != s.Trigger)) s.Trigger = "end"; if (can.All(k => k.Id != s.Kind)) { s.Kind = FirstOf(c); s.Amount = KindOf(s.Kind).Usual; s.Chance = 1; } var to = TargetsFor(KindOf(s.Kind), c); if (to.Count > 0 && to.All(t => t.Id != s.Target)) s.Target = to[0].Id; }
        }

        public static readonly Target[] Targets =
        {
            new Target("chosen", "The chosen one", "C", ""),
            new Target("enemy", "The active enemy", "E", "the active enemy"),
            new Target("enemies", "All enemies", "E", "all enemies"),
            new Target("anyenemy", "A random enemy", "E", "a random enemy"),
            new Target("weakest", "The enemy with the least health", "E", "the enemy with the least health"),
            new Target("me", "My active Skylander", "P", "your active Skylander"),
            new Target("team", "All my team", "P", "all your Skylanders"),
            new Target("anyally", "A random ally", "P", "a random ally"),
        };

        // Where the card is dropped
        public static readonly string[][] Drops =
        {
            new[] { "enemy", "The active enemy", "E", "ENEMY", "HEALTH > 0 && ISCHARACTER && ISACTIVE", "the active enemy" },
            new[] { "anyenemy", "Any enemy I choose", "E", "ENEMY", "HEALTH > 0 && ISCHARACTER", "an enemy" },
            new[] { "me", "My active Skylander", "P", "PLAYER", "HEALTH > 0 && ISCHARACTER && ISACTIVE", "your active Skylander" },
            new[] { "anyally", "Any ally I choose", "P", "PLAYER", "HEALTH > 0 && ISCHARACTER", "an ally" },
            new[] { "ko", "A knocked out ally", "K", "PLAYER", "ISCHARACTER && HEALTH == 0", "a knocked out ally" },
        };

        public static readonly List<Look> Looks = new List<Look>();
        public static readonly List<Someone> People = new List<Someone>();
        public static readonly List<Sheet2> Sheets = new List<Sheet2>();
        public static readonly List<Hero> Fighters = new List<Hero>();
        /// <summary>Everyone who makes noise: name, bank of sounds, bank of the voice, number, file, playable.</summary>
        public static readonly List<ArrayList> Talkers = new List<ArrayList>();
        public static readonly List<string[]> Heroes = new List<string[]>();         // id, name, element

        static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 1 << 28, RecursionLimit = 200 };

        internal static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        public static void Load()
        {
            Looks.Clear(); Heroes.Clear();
            var all = json.Deserialize<Map>(File.ReadAllText(Extract.Looks, Encoding.UTF8));
            foreach (Map l in (ArrayList)all["looks"])
                Looks.Add(new Look { Name = (string)l["n"], Element = (string)l["el"], Who = (string)l["who"], Side = (string)l["side"], At = (int)l["at"], Actions = (ArrayList)l["a"], Gear = (bool)l["gear"], Thing = (string)l["obj"], Sprite = (string)l["sprite"], Buff = (string)l["buff"], Group = (string)l["group"] });
            Func<object, int[]> numbers = o => ((ArrayList)o).Cast<object>().Select(v => Math.Abs(Convert.ToInt32(v))).ToArray();
            Sheets.Clear(); foreach (ArrayList s in (ArrayList)all["stats"]) Sheets.Add(new Sheet2 { Id = (string)s[0], Name = (string)s[1] == "" ? (string)s[2] : (string)s[1], File = (string)s[2], Element = (string)s[3], Mine = (bool)s[4], Health = numbers(s[5]), Power = numbers(s[6]) });
            foreach (var g in Sheets.GroupBy(s => s.Name).Where(g => g.Count() > 1).ToList()) foreach (Sheet2 s in g) s.Name += " (" + s.File + ")";
            foreach (var g in Sheets.GroupBy(s => s.Name).Where(g => g.Count() > 1).ToList()) { int n = 0; foreach (Sheet2 s in g) s.Name += " " + ++n; }
            People.Clear(); foreach (ArrayList p in (ArrayList)all["people"]) People.Add(new Someone { File = (string)p[0], Name = (string)p[1], Mine = (bool)p[2] });
            Talkers.Clear(); foreach (ArrayList t in (ArrayList)all["voices"]) Talkers.Add(t);
            Fighters.Clear();
            foreach (ArrayList h in (ArrayList)all["heroes"])
            {
                Heroes.Add(new[] { (string)h[0], (string)h[1], (string)h[2] });
                Fighters.Add(new Hero { Id = (string)h[0], Name = (string)h[1], Element = (string)h[2], File = (string)h[3], Health = ((ArrayList)h[4]).Cast<object>().Select(Convert.ToInt32).ToArray(), Power = ((ArrayList)h[5]).Cast<object>().Select(v => Math.Abs(Convert.ToInt32(v))).ToArray(), Bank = (string)h[6], Voice = (string)h[7], Sound = float.Parse((string)h[8] == "" ? "0" : (string)h[8], CultureInfo.InvariantCulture) });
            }
            var attacks = (Map)all["attacks"]; foreach (Hero h in Fighters) if (attacks.ContainsKey(h.Id)) h.Attack = (ArrayList)attacks[h.Id];
        }

        public static Kind KindOf(string id) { return Kinds.First(k => k.Id == id); }
        public static string[] DropOf(Card c) { return Drops.First(d => d[0] == c.On); }

        // The targets that fit this effect when the card is dropped there. Empty: the effect needs none.
        public static List<Target> TargetsFor(Kind k, Card c)
        {
            string side = DropOf(c)[2];
            var list = new List<Target>();
            if (k.Who == "" || k.Who == "K") return list;
            if (c.Gear) return Targets.Where(t => t.Id != "chosen" && t.Id != "weakest" && (k.Who.Contains("A") || k.Who.Contains(t.Side))).ToList();
            if (k.Who == "C") { if (side != "K") list.Add(Targets[0]); return list; }
            foreach (Target t in Targets)
            {
                string s = t.Side == "C" ? side : t.Side;
                if (t.Id == "enemies" && (k.Id == "drain" || k.Id == "steal")) continue;
                if (s != "K" && (k.Who.Contains("A") || k.Who.Contains(s))) list.Add(t);
            }
            return list;
        }

        // Why this step cannot work, or null.
        public static string Problem(Step s, Card c)
        {
            Kind k = KindOf(s.Kind);
            string drop = c.On;
            if (KindsFor(c).All(x => x != k)) return "\"" + k.Name + "\" does not work on this kind of card.";
            if (k.Who == "K" && drop != "ko") return "\"" + k.Name + "\" needs a card dropped on a knocked out ally.";
            if (k.Id == "swapin" && drop != "anyenemy" && drop != "anyally") return "\"" + k.Name + "\" needs a card dropped on \"Any enemy I choose\" or \"Any ally I choose\".";
            if (k.Id == "swaphealth" && drop != "enemy" && drop != "anyenemy" && drop != "anyally") return "\"" + k.Name + "\" needs a card dropped on an enemy or on any ally.";
            if (k.Who != "" && k.Who != "K" && !TargetsFor(k, c).Any(t => t.Id == s.Target)) return "\"" + k.Name + "\" cannot be used on this target.";
            return null;
        }

        public static string Check(Card c)
        {
            if (c.Title.Trim().Length == 0) return "Give the card a name.";
            if (c.Steps.Count == 0) return "Add at least one effect.";
            foreach (Step s in c.Steps) { string p = Problem(s, c); if (p != null) return p; }
            Look l = LookOf(c);
            if (l != null && l.Who != "" && l.Who != c.Hero) return "The animation of " + l.Name + " only works for " + Heroes.First(h => h[0] == l.Who)[1] + ". Choose this Skylander in \"Usable by\", or another animation.";
            return null;
        }

        // --- The sentence of the card --------------------------------------------------------------

        public static string Sentence(Card c)
        {
            var parts = new List<string>();
            bool named = false;                     // "an enemy" the first time, then "it"
            foreach (Step s in c.Steps)
            {
                Kind k = KindOf(s.Kind);
                if (Problem(s, c) != null) continue;
                string who = "";
                if (k.Who != "" && k.Who != "K")
                {
                    if (s.Target != "chosen") who = s.Target == GroupOf(c) ? "owner" : Targets.First(t => t.Id == s.Target).Text;
                    else if (k.Who == "C") { if (!named) { k = new Kind(k.Id, k.Name, k.Who, 0, 0, 0, 1, k.Text.Replace("Swap it in", "Swap in " + DropOf(c)[5]).Replace("with it", "with " + DropOf(c)[5])); named = true; } }
                    else { who = named ? "it" : DropOf(c)[5]; named = true; }
                }
                string t2 = string.Format(k.Text, s.Amount, who, s.Element.Substring(0, 1) + s.Element.Substring(1).ToLower());
                t2 = t2.Replace("(s)", s.Amount > 1 ? "s" : "").Replace("the gear of it", "its gear");
                if (s.Chance > 1) t2 = "1 chance in " + s.Chance + ": " + char.ToLower(t2[0]) + t2.Substring(1);
                if (c.Gear && !k.Worn && s.Trigger != "now") t2 = TriggerOf(s, c)[2] + (s.Chance > 1 ? t2 : char.ToLower(t2[0]) + t2.Substring(1));
                parts.Add(t2);
            }
            return string.Join(" ", parts.ToArray());
        }

        // --- The actions of the game ---------------------------------------------------------------

        static Map Do(string action, params object[] args)
        {
            var a = new Map();
            for (int i = 0; i < args.Length; i += 2) a[(string)args[i]] = args[i + 1];
            return new Map { { "Action", action }, { "Args", a } };
        }

        public static object Act(string action, params object[] args) { return Do(action, args); }

        const string Me = "ActivePlayerCharacter", Foe = "ActiveEnemyCharacter", Dropped = "DropTarget";

        // In a gear, "mine" and "the enemy" are those of who wears it, whoever is playing
        static string Aim(string target, int n, List<object> to, bool worn, Card c)
        {
            if (!worn) return Aim(target, n, to);
            string g = GroupOf(c); if (target == g) return "BuffOwner";
            bool foes = target == "enemy" || target == "enemies" || target == "anyenemy", all = target != "anyenemy" && target != "anyally";
            to.Add(Do("SetAdditionalTarget", "TargetAlias", "MakerTarget" + n, "PlayerSelector", foes == (g != "enemy") ? "BUFFOWNERENEMYPLAYER" : "BUFFOWNERPLAYER", "Expression", "HEALTH > 0 && ISCHARACTER" + (target == "enemy" || target == "me" ? " && ISACTIVE" : ""), "TargetSelection", all ? "ALL" : "RANDOM"));
            return "MakerTarget" + n;
        }

        static string Aim(string target, int n, List<object> to)
        {
            switch (target)
            {
                case "chosen": return Dropped;
                case "me": return Me;
                case "enemy": return Foe;
            }
            string alias = "MakerTarget" + n;
            bool foes = target == "enemies" || target == "anyenemy" || target == "weakest", all = target == "enemies" || target == "team";
            string filter = "HEALTH > 0 && ISCHARACTER";
            if (target == "weakest")
            {
                to.Add(Do("SetQueryableValue", "queryName", "makerlow" + n, "expression", "ActiveEnemyCharacter.PLAYERMINHEALTH.false"));
                filter = "HEALTH == QUERYABLEVALUE.makerlow" + n;
            }
            to.Add(Do("SetAdditionalTarget", "TargetAlias", alias, "PlayerSelector", foes ? "ENEMY" : "PLAYER", "Expression", filter, "TargetSelection", all ? "ALL" : "RANDOM"));
            return alias;
        }

        static readonly Dictionary<string, string> states = new Dictionary<string, string>
        {
            { "snare", "37b5c89b-8039-42c5-9b18-42222d3e6fdf" }, { "mute", "b67b24d9-00ae-41a9-92a4-7cbcae198235" }, { "subdue", "f0955c22-30e6-485b-9cf8-138b7f2b366c" },
        };

        public static string StateName(string id) { string k = states.FirstOrDefault(s => s.Value == id).Key; return k == null ? "State" : k == "snare" ? "SNARED" : k == "mute" ? "MUTED" : "SUBDUED"; }

        static void Effect(Step s, Card c, int n, List<object> to, bool worn = false)
        {
            var mine = new List<object>(); string Me = worn ? "BuffOwner" : Maker.Me;
            Kind k = KindOf(s.Kind);
            // A relic belongs to the player: the cards and the gems go through the active Skylander of this player
            if (worn && c.Relic && k.Who == "") { Me = "MakerMine" + n; to.Add(Do("SetAdditionalTarget", "TargetAlias", Me, "PlayerSelector", "BUFFOWNERPLAYER", "Expression", "HEALTH > 0 && ISCHARACTER && ISACTIVE", "TargetSelection", "ALL")); }
            string who = k.Who == "" || k.Who == "K" ? Dropped : Aim(s.Target, n, to, worn, c), amount = s.Amount.ToString(CultureInfo.InvariantCulture);
            switch (s.Kind)
            {
                case "damage": mine.Add(Do("Damage", "Target", who, "Expression", "-" + amount)); break;
                case "power": mine.Add(Do("PowerDamage", "Source", Me, "Target", who)); break;
                case "drain":
                    mine.Add(Do("Damage", "Target", who, "Expression", "-" + amount));
                    mine.Add(Do("Heal", "Target", Me, "Expression", "- " + who + ".LASTDAMAGE"));
                    break;
                case "heal": mine.Add(Do("Heal", "Target", who, "Expression", amount)); break;
                case "maxup": mine.Add(Do("ChangeMaxHP", "Target", who, "Expression", "+" + amount, "dontKill", "false")); break;
                case "maxdown": mine.Add(Do("ChangeMaxHP", "Target", who, "Expression", "-" + amount, "dontKill", "false")); break;
                case "draw": mine.Add(Do("DrawCards", "Target", Me, "Count", amount)); break;
                case "gems": mine.Add(Do("ChangeGems", "Target", Me, "Count", amount, "ActiveGems", "True", "MaxGems", "False")); break;
                case "maxgem": mine.Add(Do("ChangeGems", "Target", Me, "Count", amount, "ActiveGems", "False", "MaxGems", "True")); break;
                case "card": mine.Add(Do("AddCard", "Target", Me, "CardTargetLocation", "HAND", "Expression", "RANDOM PORTALCARDSOFELEMENT." + s.Element)); break;
                case "rank": mine.Add(Do("ChangeRank", "Target", who, "Expression", "1")); break;
                case "snare": case "mute": case "subdue": mine.Add(Do("AddBuff", "Target", who, "BuffName", states[s.Kind])); break;
                case "break": mine.Add(Do("RemoveBuffs", "Target", who, "BuffsToRemove", "GearBuff")); break;
                case "steal": mine.Add(Do("StealBuff", "source", who, "target", Me, "buffType", "GearBuff")); break;
                case "swapin": mine.Add(Do("RandomSwap", "SwapInTarget", Dropped, "SwapOutTarget", DropOf(c)[2] == "E" ? Foe : Me)); break;
                case "swaphealth": mine.Add(Do("SwapHealth", "Target", Me, "With", Dropped)); break;
                case "revive": mine.Add(Do("Revive", "Target", Dropped, "HPChange", "+" + amount)); break;
                case "ko": mine.Add(Do("KnockOut", "Target", who)); break;
                default: throw new InvalidOperationException(s.Kind);
            }
            if (s.Kind == "damage" || s.Kind == "power" || s.Kind == "drain") mine.Add(Do("PlaySFX", "Target", who, "Name", "Play_Character_Hit", "Looping", false, "Pitch", 1.0, "Volume", 1.0));
            if (worn && who.StartsWith("MakerTarget")) mine = new List<object> { Do("Condition", "Expression", who + ".TARGETLISTCOUNT > 0", "OnTrue", mine, "OnFalse", new object[0]) };       // nobody left there: nothing happens
            if (s.Chance <= 1) { to.AddRange(mine); return; }
            to.Add(Do("SetQueryableValue", "queryName", "makerluck" + n, "expression", "RANDOMNUMBER.1." + s.Chance));
            to.Add(Do("Condition", "Expression", "QUERYABLEVALUE.makerluck" + n + " == 1", "OnTrue", mine));
        }

        public static List<object> Actions(Card c)
        {
            if (c.Gear) return Wear(c);
            var all = new List<object>();
            var effects = new List<object>();
            for (int i = 0; i < c.Steps.Count; i++) Effect(c.Steps[i], c, i + 1, effects);
            Look look = LookOf(c);
            if (look == null)
            {
                all.Add(Do("PlayAnim", "Target", Me, "AnimType", "CastType", "AnimIndex", 1));
                all.Add(Do("Delay", "Target", Dropped, "duration", 0.8));
                all.AddRange(effects);
                all.Add(Do("Delay", "Target", Dropped, "duration", 1.2, "sync", true));
                return all;
            }
            for (int i = 0; i < look.Actions.Count; i++)
            {
                if (i == look.At) { if (c.Steps.Any(s => s.Target != "chosen" || KindOf(s.Kind).Who == "")) all.Add(Do("Sync")); all.AddRange(effects); }
                all.Add(look.Actions[i]);
            }
            if (look.At >= look.Actions.Count) all.AddRange(effects);
            return all;
        }

        // --- Gears ---------------------------------------------------------------------------------

        public static string BuffId(Card c) { return c.Id.Substring(0, 35) + (c.Id[35] == 'b' ? 'c' : 'b'); }

        // The card of a gear only puts it on: the rest is in the definition of the gear
        static List<object> Wear(Card c)
        {
            var all = new List<object>(); Look look = LookOf(c); string mine = BuffId(c);
            var see = json.Deserialize<ArrayList>(look.Buff == "" ? json.Serialize(look.Actions) : json.Serialize(look.Actions).Replace(look.Buff, mine)); var put = new List<object> { Do("AddBuff", "Target", c.Relic ? "ActivePlayer" : Dropped, "BuffName", mine) };
            for (int i = 0; i < c.Steps.Count; i++) if (c.Steps[i].Trigger == "now" && !KindOf(c.Steps[i].Kind).Worn) Effect(c.Steps[i], c, i + 1, put);
            for (int i = 0; i < see.Count; i++) { if (i == look.At) all.AddRange(put); all.Add(see[i]); }
            if (look.At >= see.Count) all.AddRange(put); return all;
        }

        /// <summary>What a relic puts on each ally ("teampower") or on each enemy ("foepower"), like Azurite Weathervane: its id.</summary>
        public static string ExtraId(Card c, string kind) { return c.Id.Substring(0, 34) + (c.Id[34] == 'e' ? "d" : "e") + (kind == "teampower" ? "a" : "f"); }
        public static int Extra(Card c, string kind) { return c.Relic ? c.Steps.Where(s => s.Kind == kind).Sum(s => s.Amount) : 0; }
        static readonly string[] lists = "DamageReceivedModifier DamageDealtModifier HealReceivedModifier HealDealtModifier DamageDealtModifierModifier OnBeginTurn OnEndTurn OnDamageDealt OnDamageReceived OnHealRecieved OnActivated OnRemoved OnBuffActivated OnBuffRemoved OnCharacterKnockOut OnCharacterSwap OnDrawCard OnDropCard BuffSFXMapping".Split(' ');
        public static string ExtraBuff(Card c, string kind)
        {
            string words = (kind == "teampower" ? "+" : "-") + Extra(c, kind) + " power."; var m = new Map { { "BuffName", c.Title.Trim().ToUpper() }, { "BuffDescription", words }, { "BuffHelpText", words }, { "BuffCategory", "PositiveSpell" }, { "BuffDelayCount", 0.0 }, { "BuffTimeoutCount", -1.0 }, { "BuffUIObject", "" }, { "BuffUISprite", "" } };
            foreach (string l in lists) m[l] = new List<object>(); m["DamageDealtModifier"] = new[] { new Map { { "Condition", "ACTIONSOURCETYPE IS ATTACK && DamagingAgent.PLAYERTYPE == BuffedAgent.PLAYERTYPE" }, { "Mod", (kind == "teampower" ? "+" : "-") + Extra(c, kind) } } };
            m["BuffFlags"] = new[] { "OffensiveBuff" }; m["ParentCardID"] = c.Id; m["id"] = ExtraId(c, kind); return json.Serialize(m);
        }

        public static Map Worn(Card c) { return json.Deserialize<Map>(Gear(c)); }
        /// <summary>The definition of the gear itself, written like those of the game.</summary>
        public static string Gear(Card c)
        {
            string words = (c.OwnText ? c.Text : Sentence(c)).Trim(), name = c.Title.Trim().ToUpper(); Look look = LookOf(c);
            var m = new Map { { "BuffName", name }, { "BuffDescription", words }, { "BuffHelpText", words }, { "BuffCategory", GroupOf(c) == "enemy" ? "OffensiveEquipment" : "PositiveSpell" }, { "BuffDelayCount", 0.0 }, { "BuffTimeoutCount", -1.0 }, { "BuffUIObject", look.Thing }, { "BuffUISprite", look.Sprite } };
            foreach (string l in lists) m[l] = new List<object>();
            Action<string, string, object> on = (list, when, what) => ((List<object>)m[list]).Add(new Map { { "Condition", when }, { what is string ? "Mod" : "Actions", what } });
            Action<string, string, string> global = (list, when, what) => ((List<object>)m[list]).Add(new Map { { "Condition", when }, { "Mod", what }, { "IsGlobal", "true" } });
            foreach (string x in new[] { "teampower", "foepower" }) if (Extra(c, x) > 0)
                {
                    object aim = Do("SetAdditionalTarget", "TargetAlias", "Maker" + x, "PlayerSelector", x == "teampower" ? "BUFFOWNERPLAYER" : "BUFFOWNERENEMYPLAYER", "Expression", "HEALTH > 0 && ISCHARACTER", "TargetSelection", "ALL");
                    on("OnActivated", "TRUE", new List<object> { aim, Do("AddBuff", "BuffName", ExtraId(c, x), "Target", "Maker" + x) }); on("OnRemoved", "TRUE", new List<object> { aim, Do("RemoveBuffWithID", "BuffID", ExtraId(c, x), "Target", "Maker" + x) });
                }
            for (int i = 0; i < c.Steps.Count; i++)
            {
                Step s = c.Steps[i]; Kind k = KindOf(s.Kind); string n = s.Amount.ToString(CultureInfo.InvariantCulture);
                switch (s.Kind)
                {
                    case "boost": on("DamageDealtModifier", "ACTIONSOURCETYPE == ATTACK", "+" + n); continue;
                    case "weak": on("DamageDealtModifier", "ACTIONSOURCETYPE == ATTACK", "-" + n); continue;
                    case "teampower": case "foepower": continue;
                    case "teamarmor": global("DamageReceivedModifier", "DamagedAgent.AGENTINSTANCE != BuffOwner.AGENTINSTANCE && DamagedAgent.PLAYERTYPE == BuffOwner.PLAYERTYPE && ACTIONSOURCETYPE IS ATTACK && DamagedAgent.PLAYERTYPE != DamagingAgent.PLAYERTYPE", "-" + n); continue;
                    case "spells": global("DamageDealtModifier", "ACTIONSOURCETYPE IS SPELL && BuffedAgent.PLAYERTYPE == DamagingAgent.PLAYERTYPE", "* 2"); continue;
                    case "armor": on("DamageReceivedModifier", "ACTIONSOURCETYPE == ATTACK && DamagedAgent.AGENTINSTANCE == BuffOwner.AGENTINSTANCE", "-" + n); continue;
                    case "shield": on("DamageReceivedModifier", "DamagedAgent.AGENTINSTANCE == BuffOwner.AGENTINSTANCE", "-" + n); continue;
                    case "tough":
                        on("OnActivated", "True", new List<object> { Do("ChangeMaxHP", "Target", "BuffOwner", "Expression", "+ " + n, "dontKill", "false") });
                        on("OnRemoved", "True", new List<object> { Do("ChangeMaxHP", "Target", "BuffOwner", "Expression", "- " + n, "dontKill", "true") }); continue;
                }
                if (s.Trigger == "now") continue;
                string[] t = TriggerOf(s, c); var what = new List<object>(); if (s.Trigger == "attack" || s.Trigger == "hit") { what.Add(Do("Sync")); what.Add(Do("Delay", "Target", "BuffOwner", "duration", 0.6, "sync", true)); }
                Effect(s, c, i + 1, what, true); what.Add(Do("Delay", "Target", "BuffOwner", "duration", 0.6, "sync", true)); on(t[3], c.Relic ? t[4] : t[4] + " && BuffOwner.HEALTH > 0", what);
            }
            m["BuffFlags"] = GroupOf(c) == "enemy" ? new[] { "GearBuff", "NegativeBuff" } : new[] { "GearBuff" }; if (c.Relic) m["MaxHealth"] = c.Health; m["ParentCardID"] = c.Id; m["id"] = BuffId(c); return json.Serialize(m);
        }

        // The file of the card, written like those of the game. key: its name in the mod.
        public static string Sheet(Card c, string key)
        {
            string[] drop = DropOf(c);
            string wounded = drop[2] == "P" ? "DropTarget.HEALTH == MAXHP" : "false";
            var m = new Map
            {
                { "Title", c.Title.Trim().ToUpper() }, { "Text", (c.OwnText ? c.Text : Sentence(c)).Trim() }, { "Note", "Made with CastMaker" }, { "CardName", key }, { "CardDescription", key }, { "Element", c.Element },
                { "DropTarget", new Map { { "targetSelector", "ALL" }, { "playerSelector", drop[3] }, { "filter", drop[4] } } },
                { "PortraitMaterialOrTexturePaths", new[] { key } }, { "GemCost", c.Cost }, { "DropSFXName", "DropCard" }, { "LiftSFXName", "PickCard" }, { "CardType", c.Relic ? "Relic" : c.Gear ? "OffensiveEquipment" : "OffensiveSpell" },
                { "SFXMapping", new object[0] }, { "ToolTipID", 0 }, { "CardVariant", "None" }, { "IsTargetable", c.On != "me" }, { "CardRarity", c.Rarity }, { "IsEligibleForAutoPopulation", false }, { "IsCollectable", true },
                { "OnDropCardJson", Actions(c) },
                { "AIInfo", new Map
                    {
                        { "CardSelector", new Map { { "DoNotPlay", "false" }, { "DefinitelyPlay", "false" }, { "AlwaysPlay", "true" }, { "TryNotToPlay", "false" } } },
                        { "CardScore", new Map { { "OffensiveScore", drop[2] == "E" ? 0.8 : 0.3 }, { "DefensiveScore", drop[2] == "E" ? 0.0 : 0.5 }, { "OffensiveBuffScore", 0 }, { "DefensiveBuffScore", 0 }, { "GeneralScore", 0.7 } } },
                        { "TargetEvaluator", new[] { new Map { { "TargetQuery", "ISCHARACTER" }, { "TieBreakerQueryType", "MIN" }, { "TieBreakerQuery", "HEALTH" } } } }, { "PreComboCards", new object[0] },
                    } },
                { "id", c.Id }, { "SetId", 1 },
            };
            if (c.Gear) { m["Tooltips"] = new[] { c.Relic ? "tooltip_relic" : "tooltip_gear" }; m["IsTargetable"] = !c.Relic; }
            if (c.Relic) ((Map)((Map)m["AIInfo"])["CardSelector"])["DoNotPlay"] = "ActivePlayerCharacter.HASRELIC";
            if (GroupOf(c) == "enemy") ((Map)((Map)m["AIInfo"])["CardSelector"])["DoNotPlay"] = "ActiveEnemyCharacter.HASBUFFTYPE.GearBuff,NegativeBuff";
            if (c.Hero != "") m["LimitedToCharacter"] = new[] { c.Hero };
            return json.Serialize(m);
        }

        /// <summary>A card that only a new character can play. from: the Skylander that it is a copy of. number: 1 to 9. Its id is the one that the game gives to it (game/Cards.cs).</summary>
        public static string OwnCard(Card c, string from, string owner, int number, string key)
        {
            Card k = Copy(c); k.Id = owner.Substring(0, 34) + "c" + number; k.Hero = from; return Sheet(k, key).Replace("\"LimitedToCharacter\":[\"" + from + "\"]", "\"LimitedToCharacter\":[\"" + owner + "\"]");
        }

        // --- The zip --------------------------------------------------------------------------------

        public static string Key(Card c)
        {
            string s = Regex.Replace(c.Title.ToLowerInvariant(), "[^a-z0-9]", "");
            return "mk_" + (s.Length > 20 ? s.Substring(0, 20) : s.Length == 0 ? "card" : s) + "_" + c.Id.Substring(0, 4);
        }

        internal static void Put(ZipArchive z, string name, byte[] data)
        {
            using (Stream s = z.CreateEntry(name, CompressionLevel.Optimal).Open()) s.Write(data, 0, data.Length);
        }

        internal static string Line(string s) { return s.Replace("\r", " ").Replace("\n", " ").Trim(); }

        /// <summary>All that is needed to open a card again.</summary>
        public static Map Data(Card c)
        {
            return new Map
                {
                    { "id", c.Id }, { "title", c.Title }, { "text", c.Text }, { "ownText", c.OwnText }, { "author", c.Author }, { "element", c.Element }, { "rarity", c.Rarity }, { "hero", c.Hero }, { "on", c.On }, { "look", c.Look }, { "cost", c.Cost },
                    { "gear", c.Gear }, { "relic", c.Relic }, { "health", c.Health }, { "picture", c.Picture != null },
                    { "steps", c.Steps.Select(s => new Map { { "kind", s.Kind }, { "target", s.Target }, { "element", s.Element }, { "amount", s.Amount }, { "chance", s.Chance }, { "trigger", s.Trigger } }).ToArray() },
                };
        }

        public static void Save(Card c, string path)
        {
            string wrong = Check(c);
            if (wrong != null) throw new InvalidDataException(wrong);
            string key = Key(c), temp = path + ".tmp";
            byte[] picture = c.Picture ?? Blank(c.Element);
            using (var f = new FileStream(temp, FileMode.Create))
            using (var z = new ZipArchive(f, ZipArchiveMode.Create))
            {
                Put(z, "mod.txt", Encoding.UTF8.GetBytes("name=" + Line(c.Title) + "\nauthor=" + Line(c.Author) + "\nversion=1.0\nabout=" + Line(c.OwnText ? c.Text : Sentence(c)) + "\n"));
                Put(z, "mod.png", picture);
                Put(z, "cards/" + key + ".card", Encoding.UTF8.GetBytes(Sheet(c, key)));
                Put(z, "cards/" + key + ".png", picture);
                if (c.Gear) Put(z, "cards/" + key + (c.Relic ? "_relic.json" : ".buff"), Encoding.UTF8.GetBytes(Gear(c)));
                foreach (string x in new[] { "teampower", "foepower" }) if (Extra(c, x) > 0) Put(z, "cards/" + key + "_" + x + ".buff", Encoding.UTF8.GetBytes(ExtraBuff(c, x)));
                if (c.Relic) using (Stream r = Resource("relics.dll")) { var b = new byte[r.Length]; r.Read(b, 0, b.Length); Put(z, "code/relics.dll", b); }
                if (c.Steps.Any(s => KindOf(s.Kind).Code))
                    using (Stream r = Resource("health_swap.dll")) { var b = new byte[r.Length]; r.Read(b, 0, b.Length); Put(z, "code/health_swap.dll", b); }
                Put(z, "maker.json", Encoding.UTF8.GetBytes(json.Serialize(Data(c))));
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        public static Card Copy(Card c) { Card k = From(json.Deserialize<Map>(json.Serialize(Data(c)))); k.Picture = c.Picture; return k; }
        public static Card From(Map m)
        {
                var c = new Card
                {
                    Id = (string)m["id"], Title = (string)m["title"], Text = (string)m["text"], OwnText = (bool)m["ownText"], Author = (string)m["author"], Element = (string)m["element"], Rarity = (string)m["rarity"],
                    Hero = (string)m["hero"], On = (string)m["on"], Look = (string)m["look"], Cost = (int)m["cost"],
                };
                c.Gear = m.ContainsKey("gear") && (bool)m["gear"]; c.Relic = m.ContainsKey("relic") && (bool)m["relic"]; if (m.ContainsKey("health")) c.Health = (int)m["health"];
                foreach (Map s in (ArrayList)m["steps"]) c.Steps.Add(new Step { Trigger = s.ContainsKey("trigger") ? (string)s["trigger"] : "end", Kind = (string)s["kind"], Target = (string)s["target"], Element = (string)s["element"], Amount = (int)s["amount"], Chance = (int)s["chance"] });
                foreach (Step s in c.Steps) { KindOf(s.Kind); if (TriggersFor(c).All(t => t[0] != s.Trigger)) throw new InvalidDataException("This card holds something that this version does not know."); }
                DropOf(c);
                return c;
        }

        public static Card Open(string path)
        {
            using (ZipArchive z = ZipFile.OpenRead(path))
            {
                ZipArchiveEntry e = z.GetEntry("maker.json");
                if (e == null) throw new InvalidDataException("This .zip was not made with CastMaker.");
                Map m;
                using (var r = new StreamReader(e.Open(), Encoding.UTF8)) m = json.Deserialize<Map>(r.ReadToEnd());
                Card c = From(m);
                if ((bool)m["picture"])
                    using (Stream s = z.GetEntry("mod.png").Open()) using (var b = new MemoryStream()) { s.CopyTo(b); c.Picture = b.ToArray(); }
                return c;
            }
        }

        // --- Pictures -------------------------------------------------------------------------------

        public static Color ColorOf(string element)
        {
            switch (element)
            {
                case "AIR": return Color.FromArgb(110, 190, 235);
                case "EARTH": return Color.FromArgb(150, 100, 60);
                case "FIRE": return Color.FromArgb(225, 80, 40);
                case "LIFE": return Color.FromArgb(80, 170, 70);
                case "MAGIC": return Color.FromArgb(140, 80, 200);
                case "TECH": return Color.FromArgb(230, 150, 40);
                case "UNDEAD": return Color.FromArgb(105, 90, 140);
                case "WATER": return Color.FromArgb(45, 105, 205);
            }
            return Color.FromArgb(95, 105, 130);
        }

        internal static byte[] Png(Image i) { using (var m = new MemoryStream()) { i.Save(m, ImageFormat.Png); return m.ToArray(); } }

        // The middle of a picture, as a square
        public static byte[] Square(string path)
        {
            using (var from = Image.FromFile(path)) return Square(from);
        }

        public static byte[] Square(Image from)
        {
            int side = Math.Min(from.Width, from.Height);
            using (var to = new Bitmap(512, 512, PixelFormat.Format24bppRgb))
            using (Graphics g = Graphics.FromImage(to))
            {
                g.Clear(Color.Black);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (var w = new ImageAttributes())
                {
                    w.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(from, new Rectangle(0, 0, 512, 512), (from.Width - side) / 2, (from.Height - side) / 2, side, side, GraphicsUnit.Pixel, w);
                }
                return Png(to);
            }
        }

        // Without a picture: the question mark of the game
        public static byte[] Blank(string element)
        {
            string game = Extract.Missing; if (File.Exists(game)) return File.ReadAllBytes(game);
            Color c = ColorOf(element);
            using (var b = new Bitmap(512, 512, PixelFormat.Format24bppRgb))
            using (Graphics g = Graphics.FromImage(b))
            using (var back = new LinearGradientBrush(new Rectangle(0, 0, 512, 512), c, Color.FromArgb(c.R / 3, c.G / 3, c.B / 3), 90f))
            using (var font = new Font(FontFamily.GenericSansSerif, 260, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var middle = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.FillRectangle(back, 0, 0, 512, 512);
                g.DrawString("?", font, Brushes.White, new RectangleF(0, 10, 512, 512), middle);
                return Png(b);
            }
        }
    }
}
