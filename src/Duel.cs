// The test fight: one Skylander on each side, and the card played with the actions written in its file, in the order and with the waits of the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    /// <summary>A Skylander in the fight: which movement it plays, like in the game (states, waits and blends of CharacterBattleCtrl_low).</summary>
    class Fighter
    {
        class State { public string Clip, Next = "Idle"; public float Enter, Exit, Leave; }
        static State S(string clip, float enter, float exit, float leave, string next) { return new State { Clip = clip, Enter = enter, Exit = exit, Leave = leave, Next = next }; }
        static readonly Dictionary<string, State> states = new Dictionary<string, State>
        {
            { "Idle", S("Idle", 0, 9, 0, "Idle") }, { "Portal", S("RankUp", 0.021f, 0.98f, 0.04f, "Idle") }, { "Self", S("RankUp", 0.094f, 0.9f, 0.1f, "Idle") }, { "RankUp", S("RankUp", 0.094f, 0.9f, 0.1f, "Idle") }, { "Attack", S("Attack", 0.019f, 0.9f, 0.1f, "Idle") },
            { "Spell1", S("Spell1", 0.027f, 0.93f, 0.073f, "Idle") }, { "Spell2", S("Spell2", 0.016f, 0.95f, 0.052f, "Idle") }, { "Spell3", S("Spell3", 0.026f, 0.9f, 0.1f, "Idle") }, { "Spell4", S("Spell4", 0.033f, 0.96f, 0.1f, "Idle") }, { "Spell5", S("Spell5", 0.033f, 0.97f, 0.029f, "Idle") }, { "Spell6", S("Spell6", 0.03f, 0.95f, 0.052f, "Idle") },
            { "NormalHit", S("Hit", 0.01f, 0.81f, 0.184f, "NormalBack") }, { "NormalBack", S("HitToIdle", 0, 0.9f, 0.031f, "Idle") }, { "HeavyHit", S("Hit", 0.02f, 0.96f, 0.042f, "HeavyBack") }, { "HeavyBack", S("HitToIdle", 0, 0.9f, 0.1f, "Idle") }, { "KnockedOut", S("KnockedOut", 0, 9, 0, "") },
        };
        static readonly Dictionary<int, string> casts = new Dictionary<int, string> { { 1, "Portal" }, { 2, "Spell1" }, { 3, "Spell2" }, { 4, "Spell3" }, { 5, "Spell4" }, { 6, "Spell5" }, { 7, "Spell6" }, { 8, "Self" }, { 10, "Attack" } }, reacts = new Dictionary<int, string> { { 1, "NormalHit" }, { 3, "HeavyHit" } };

        public Model Body; public Hero Hero; public Matrix Place;
        public int Health, Max, Rank; public bool Out; public readonly SortedSet<string> Marks = new SortedSet<string>();       // what the screen shows
        string state = "Idle", wanted; float time, fade, faded; readonly Pose pose, before;

        public Fighter(Model body, Hero hero, Matrix place) { Body = body; Hero = hero; Place = place; pose = new Pose(body.Parent.Length); before = new Pose(body.Parent.Length); pose.Copy(body.Rest); Reset(); }
        public void Reset() { Health = Max = hero(0); Rank = 0; Out = false; Marks.Clear(); state = "Idle"; wanted = null; time = 0; fade = 0; }
        public void Fall() { Health = 0; Out = true; if (Body.Clips.ContainsKey("KnockedOut")) { state = "KnockedOut"; time = 99; } }
        int hero(int rank) { return Hero.Health[Math.Min(rank, Hero.Health.Length - 1)]; }

        /// <summary>false: this Skylander has no such movement in the game.</summary>
        public bool Ask(string kind, int number)
        {
            string s; if (!(kind == "ReactType" ? reacts : casts).TryGetValue(number, out s) || !Body.Clips.ContainsKey(states[s].Clip)) return false;
            wanted = s; return true;
        }
        /// <summary>Where the game would hang an effect: the first part whose name holds this one, or the feet.</summary>
        public Func<Matrix> Joint(string name) { string n = name.ToLowerInvariant(); int i = n == "" ? -1 : Array.FindIndex(Body.Names, x => x.ToLowerInvariant().Contains(n)); if (i < 0) return () => Place; return () => Place * Body.World[i]; }
        public void AskRankUp() { wanted = "RankUp"; }

        Clip Now { get { return Body.Clips[states[state].Clip]; } }
        void Go(string next, float blend) { if (!Body.Clips.ContainsKey(states[next].Clip)) next = Out && Body.Clips.ContainsKey("KnockedOut") ? "KnockedOut" : "Idle"; before.Copy(pose); fade = blend; faded = 0; state = next; time = 0; }

        public void Step(float dt)
        {
            time += dt; faded += dt; State s = states[state]; float length = Now.Length;
            if (state == "Idle")
            {
                if (Out) { wanted = null; Go("HeavyHit", 0.017f * length); }
                else if (wanted != null) { string w = wanted; wanted = null; Go(w, states[w].Enter * length); }
            }
            else if (state == "KnockedOut") { wanted = null; if (!Out) Go("Idle", 0.1f * length); }
            else if (Out && state == "NormalHit" && time >= 0.75f * length) Go("KnockedOut", 0.242f * length);
            else if (Out && state == "HeavyHit" && time >= 0.98f * length) Go("KnockedOut", 0.022f * length);
            else if (time >= s.Exit * length && !(Out && (state == "NormalHit" || state == "HeavyHit"))) Go(s.Next, s.Leave * length);
        }

        public void Show()
        {
            Clip c = Now; pose.Copy(Body.Rest); c.Apply(state == "Idle" ? time % c.Length : Math.Min(time, c.Length), pose);
            if (faded < fade) { var p = new Pose(Body.Parent.Length); p.Copy(before); p.Blend(pose, faded / fade); Body.Set(p, Place); } else Body.Set(pose, Place);
        }
    }

    class Floating { public int Who; public string Text; public System.Drawing.Color Color; public float Age; }

    class Duel
    {
        class Happening { public float Time; public int Order; public Action Do; }
        class Sheet { public int Health, Max, Rank, Last; public bool Out; }

        public readonly Fighter[] Two; public readonly List<Floating> Numbers = new List<Floating>(); /// <summary>Shows an effect: its settings, who sends it, who receives it.</summary>
        public Action<Map, int, int> Show = delegate { }; public Action<string, int, float> Sound = delegate { };
        List<Happening> next = new List<Happening>(); float clock; readonly Random luck = new Random(); float end;
        /// <summary>The gear that ours wears: its definition. Wear: to show its object.</summary>
        public Map Gear; public Action Wear = delegate { };
        public bool Busy { get { return next.Count > 0 || clock < end; } }
        public float Clock { get { return clock; } }

        public Duel(Fighter mine, Fighter other) { Two = new[] { mine, other }; }
        /// <summary>fallen: the card is for a knocked out ally, so ours starts on the ground.</summary>
        public void Reset(bool fallen = false) { next.Clear(); Numbers.Clear(); clock = end = 0; Gear = null; foreach (Fighter f in Two) f.Reset(); if (fallen) Two[0].Fall(); }

        public void Step(float dt)
        {
            clock += dt;
            while (next.Count > 0 && next[0].Time <= clock) { Happening h = next[0]; next.RemoveAt(0); h.Do(); }
            foreach (Fighter f in Two) f.Step(dt);
            foreach (Floating n in Numbers) n.Age += dt; Numbers.RemoveAll(n => n.Age > 1.6f);
        }

        internal static string Get(Map m, string key) { foreach (var k in m) if (string.Equals(k.Key, key, StringComparison.OrdinalIgnoreCase)) return k.Value == null ? "" : Convert.ToString(k.Value, CultureInfo.InvariantCulture); return ""; }
        static float Number(string s) { float f; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : 0; }

        /// <summary>The game computes the whole card at once, then each character shows its part at its own pace: a wait only slows its own target, a sync makes everyone wait for the slowest.</summary>
        public void Play(Card card, List<object> actions) { Plan(card, t => t.Act(0, "spell", actions)); }

        /// <summary>The basic attack of ours, as its own card does it.</summary>
        public void Attack(Card card) { Plan(card, t => t.Act(0, "attack", Two[0].Hero.Attack)); }

        /// <summary>The end of our turn, the attack of the enemy, and the start of our next turn.</summary>
        public void EndTurn(Card card)
        {
            Plan(card, t =>
            {
                bool theirs = Maker.GroupOf(card) == "enemy", relic = Gear != null && card.Relic; Func<string, bool> told = w => Lines(Gear, "OnDropCard").Any(m => Get(m, "Condition").Contains(w));
                if (relic && told("IS SPELL")) { t.Say("You play a spell"); t.Fire("OnDropCard", "IS SPELL"); if (t.Down(1) || t.Down(0)) return; }
                t.Say("End of your turn"); if (!theirs) t.Fire("OnEndTurn", ""); if (t.Down(1) || t.Down(0)) return;
                t.Say("Enemy turn"); if (theirs) { t.Turn(1); t.Fire("OnBeginTurn", ""); t.Turn(0); if (t.Down(1) || t.Down(0)) return; } if (relic && told("IS ABILITY")) { t.Say("The enemy plays a card"); t.Turn(1); t.Fire("OnDropCard", "IS ABILITY"); t.Turn(0); if (t.Down(1) || t.Down(0)) return; }
                if (Two[1].Marks.Contains("SUBDUED")) t.Say("Subdued: it cannot attack"); else t.Act(1, "attack", Two[1].Hero.Attack); if (theirs && !t.Down(0) && !t.Down(1)) { t.Say("End of the enemy turn"); t.Turn(1); t.Fire("OnEndTurn", ""); t.Turn(0); } t.Free(1); if (t.Down(0) || t.Down(1)) return;
                t.Say("Your turn"); if (!theirs) t.Fire("OnBeginTurn", "");
            });
        }
        /// <summary>Ours goes out, then comes back in. The enemy, when it wears the gear.</summary>
        public void Swap(Card card) { Plan(card, t => { int it = Maker.GroupOf(card) == "enemy" ? 1 : 0; string he = it == 1 ? "The enemy swaps " : "Swap "; t.Say(he + "out"); t.Turn(it); t.Fire("OnCharacterSwap", "SwapOut."); if (t.Down(it)) return; t.Say(he + "in"); t.Fire("OnCharacterSwap", "SwapIn."); }); }

        class Told { public Action<int, string, IEnumerable> Act; public Action<string, string> Fire; public Action<string> Say; public Func<int, bool> Down; public Action<int> Free, Turn; }

        static List<Map> Lines(Map gear, string list) { object o; return gear != null && gear.TryGetValue(list, out o) && o is IEnumerable ? ((IEnumerable)o).Cast<Map>().ToList() : new List<Map>(); }
        // The numbers that a gear always changes. attack: also those that only count for an attack
        static int Always(Map gear, string list, bool attack) { return Lines(gear, list).Where(m => attack || !Get(m, "Condition").Contains("ATTACK")).Sum(m => (int)Number(Get(m, "Mod").TrimStart('+'))); }

        void Plan(Card card, Action<Told> script)
        {
            int side = 0, owner = Maker.GroupOf(card) == "enemy" ? 1 : 0; string source = "spell"; Action<string, string> fire = null;
            next.Clear(); clock = 0; var when = new float[2]; int order = 0; var sheets = Two.Select(f => new Sheet { Health = f.Health, Max = f.Max, Rank = f.Rank, Out = f.Out }).ToArray(); var extra = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase); var values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string[] drop = Maker.DropOf(card); int[] dropped = drop[2] == "E" ? new[] { 1 } : new[] { 0 };
            var gestures = new HashSet<int>();
            Func<string, int[]> who = name => { int[] a; if (name == "" || name == "ActivePlayerCharacter") return new[] { side }; if (name == "BuffOwner") return new[] { owner }; if (name == "ActivePlayer") return new[] { 0 }; if (name == "ActiveEnemyCharacter") return new[] { 1 - side }; if (name == "DropTarget") return source == "attack" ? new[] { 1 - side } : dropped; return extra.TryGetValue(name, out a) ? a : new int[0]; };
            Action<float, Action> at = (t, act) => next.Add(new Happening { Time = t, Order = order++, Do = act });
            Action sync = () => when[0] = when[1] = Math.Max(when[0], when[1]);
            Action<int, float, Sheet> show = (i, t, s) => { int h = s.Health, m = s.Max, r = s.Rank; bool o = s.Out; at(t, () => { Two[i].Health = h; Two[i].Max = m; Two[i].Rank = r; Two[i].Out = o; }); };
            Action<int, float, string, System.Drawing.Color> number = (i, t, text, color) => at(t, () => Numbers.Add(new Floating { Who = i, Text = text, Color = color }));
            Action<float, string> note = (t, text) => at(t, () => Numbers.Add(new Floating { Who = -1, Text = text, Color = Skin.Sun }));

            Action<int, int> hurt = (i, amount) =>
            {
                Sheet s = sheets[i]; if (s.Out) return; if (i == owner) amount = Math.Max(0, amount + Always(Gear, "DamageReceivedModifier", source == "attack")); int real = Math.Min(s.Health, amount); s.Health -= real; s.Last = -real; s.Out = s.Health <= 0; show(i, when[i], s); number(i, when[i], "-" + amount, Skin.Rose);
                 if (!gestures.Contains(i) && !s.Out) at(when[i], () => Two[i].Ask("ReactType", 1));
            };
            Action<List<Map>> run = null;
            run = list =>
            {
                foreach (Map step in list)
                {
                    string action = (string)step["Action"]; var a = step.ContainsKey("Args") ? step["Args"] as Map ?? new Map() : new Map(); string target = Get(a, "target"), text = Get(a, "expression"); int[] to = who(target);
                    switch (action)
                    {
                        case "Delay": float wait = Number(Get(a, "duration")); if (target == "") { when[0] += wait; when[1] += wait; } else foreach (int i in to) when[i] += wait; if (Get(a, "sync").ToLower() == "true") sync(); break;
                        case "Sync": sync(); break;
                        case "PlayAnim":
                            string kind = Get(a, "AnimType"); int index = (int)Number(Get(a, "AnimIndex"));
                            foreach (int i in to)
                            {
                                int me = i; float t = when[i]; if (Get(a, "ParameterName") == "RankUp") at(t, () => Two[me].AskRankUp()); else at(t, () => Two[me].Ask(kind, index));
                            }
                            break;
                        case "SetAdditionalTarget":
                            string pick = Get(a, "PlayerSelector"); bool foe = pick == "BUFFOWNERENEMYPLAYER" ? owner == 0 : pick == "BUFFOWNERPLAYER" ? owner == 1 : pick == "ENEMY" == (side == 0), waiting = text.Replace(" ", "").Contains("!ISACTIVE"), low = text.Replace(" ", "").Contains("HEALTH==0");
                            extra[Get(a, "TargetAlias")] = waiting || low ? new int[0] : Get(a, "PlayerSelector") == "ALL" ? new[] { 0, 1 } : new[] { foe ? 1 : 0 }; break;
                        case "SetQueryableValue": string[] dice = text.Split('.'); if (dice[0] == "RANDOMNUMBER") values[Get(a, "queryName")] = luck.Next(int.Parse(dice[1]), int.Parse(dice[2]) + 1); break;
                        case "Condition":
                            if (text.Contains("TARGETLISTCOUNT")) { object there; if (who(text.Split('.')[0]).Any(i => !sheets[i].Out) && a.TryGetValue("OnTrue", out there)) run(((IEnumerable)there).Cast<Map>().ToList()); break; }
                            string q = text.Split(' ')[0].Replace("QUERYABLEVALUE.", ""); int v; bool yes = values.TryGetValue(q, out v) && v == 1; note(Math.Max(when[0], when[1]), yes ? "Luck: yes" : "Luck: no");
                            object then; if (yes && a.TryGetValue("OnTrue", out then)) run(((IEnumerable)then).Cast<Map>().ToList()); break;
                        case "Damage":
                            int blow = text.Contains("ATTACKVALUE") ? Two[side].Hero.Power[Math.Min(sheets[side].Rank, Two[side].Hero.Power.Length - 1)] + (source != "attack" || Gear == null ? 0 : (side == owner ? Always(Gear, "DamageDealtModifier", true) : 0) + (side == 0 ? Maker.Extra(card, "teampower") : -Maker.Extra(card, "foepower"))) : (int)-Number(text);
                            blow = Math.Max(0, blow); foreach (int i in to) hurt(i, blow); if (source == "attack" && to.Contains(1 - side)) fire(side == owner ? "OnDamageDealt" : "OnDamageReceived", ""); break;
                        case "PowerDamage": foreach (int i in to) hurt(i, Two[0].Hero.Power[Math.Min(sheets[0].Rank, Two[0].Hero.Power.Length - 1)]); break;
                        case "Heal":
                            int gain = text.Contains("LASTDAMAGE") ? -who(text.Trim('-', ' ').Split('.')[0]).Select(i => sheets[i].Last).DefaultIfEmpty(0).First() : (int)Number(text);
                            foreach (int i in to) { Sheet s = sheets[i]; if (s.Out) continue; int real = Math.Min(gain, s.Max - s.Health); s.Health += real; show(i, when[i], s); number(i, when[i], "+" + real, Skin.Leaf); } break;
                        case "ChangeMaxHP":
                            int more = (int)Number(text.Replace(" ", "").TrimStart('+'));
                            foreach (int i in to) { Sheet s = sheets[i]; if (s.Out) continue; s.Max = Math.Max(0, s.Max + more); s.Health = Math.Max(0, Math.Min(s.Max, s.Health + more)); s.Out = s.Health <= 0; show(i, when[i], s); string sign = (more > 0 ? "+" : "") + more; number(i, when[i], sign + " max", more > 0 ? Skin.Leaf : Skin.Rose); } break;
                        case "KnockOut": foreach (int i in to) { Sheet s = sheets[i]; s.Health = 0; s.Out = true; show(i, when[i], s); } break;
                        case "ChangeRank": foreach (int i in to) { Sheet s = sheets[i]; if (s.Rank < 2) s.Rank++; show(i, when[i], s); number(i, when[i], "RANK " + (s.Rank + 1) + ", POWER " + Two[i].Hero.Power[Math.Min(s.Rank, Two[i].Hero.Power.Length - 1)], Skin.Sun); } break;
                        case "SwapHealth":
                            int[] with = who(Get(a, "With")); if (with.Length == 0 || with[0] == 0) { note(when[0], "Swap health: needs another character"); break; }
                            int mine = sheets[0].Health; sheets[0].Health = Math.Min(sheets[0].Max, sheets[1].Health); sheets[1].Health = Math.Min(sheets[1].Max, mine); for (int i = 0; i < 2; i++) show(i, when[i], sheets[i]); for (int i = 0; i < 2; i++) number(i, when[i], sheets[i].Health.ToString(), Skin.Sun); break;
                        case "AddBuff": if (card.Gear && Get(a, "BuffName") == Maker.BuffId(card)) 
                            {
                                Action<string> own = l => { foreach (Map m in Lines(Gear, l)) run(((IEnumerable)m["Actions"]).Cast<Map>().ToList()); };
                                own("OnRemoved"); Gear = Maker.Worn(card); at(when[owner], () => { Two[owner].Marks.Add(card.Relic ? "RELIC" : "GEAR"); Wear(); }); own("OnActivated"); break;
                            } if (card.Relic && (Get(a, "BuffName") == Maker.ExtraId(card, "teampower") || Get(a, "BuffName") == Maker.ExtraId(card, "foepower"))) { bool up = Get(a, "BuffName") == Maker.ExtraId(card, "teampower"); foreach (int i in to) number(i, when[i], (up ? "+" + Maker.Extra(card, "teampower") : "-" + Maker.Extra(card, "foepower")) + " power", up ? Skin.Leaf : Skin.Rose); break; } string mark = Maker.StateName(Get(a, "BuffName")); foreach (int i in to) { int me = i; at(when[i], () => Two[me].Marks.Add(mark)); } break;
                        case "DrawCards": note(when[0], "You draw " + Get(a, "Count") + " card(s)"); break;
                        case "ChangeGems": note(when[0], "+" + Get(a, "Count") + (Get(a, "MaxGems") == "True" ? " max gem(s)" : " gem(s) this turn")); break;
                        case "AddCard": note(when[0], "You get a random " + text.Split('.').Last().ToLower() + " card"); break;
                        case "RemoveBuffs": case "StealBuff": note(when[1], "No gear in this test"); break;
                        case "RandomSwap": note(when[0], "Swap: not shown in this test"); break;
                        case "Revive": foreach (int i in to) { Sheet s = sheets[i]; s.Out = false; s.Health = Math.Min(s.Max, (int)Number(Get(a, "HPChange").TrimStart('+'))); show(i, when[i], s); number(i, when[i], "+" + s.Health, Skin.Leaf); } break;
                        case "PlaySFX": string sound = Get(a, "Name"); float loud = Get(a, "Volume") == "" ? 1 : Number(Get(a, "Volume")); foreach (int i in to) { int me = i; at(when[i], () => Sound(sound, me, loud)); } break;
                        case "SpawnVFX":
                            string way = Get(a, "Trajectory").ToLower(); bool sent = way != "" && way != "undefined" && way != "notrajectorytype"; int[] aim = who(Get(a, "destination") == "" ? target : Get(a, "destination"));
                            foreach (int i in to) { int from = sent ? side : i, reach = Get(a, "destination") != "" && aim.Length > 0 ? aim[0] : i; at(when[i], () => Show(a, from, reach)); } break;
                        case "SpawnProjectileVFX": foreach (int i in who(Get(a, "Source"))) foreach (int k in who(Get(a, "Destination")).Take(1)) { int from = i, reach = k; at(when[i], () => Show(a, from, reach)); } break;
                    }
                }
            };
            Action<List<Map>> look = null; look = list => { foreach (Map m in list) { var a = m.ContainsKey("Args") ? m["Args"] as Map : null; if (a == null) continue; if ((string)m["Action"] == "PlayAnim" && Get(a, "AnimType") == "ReactType") { string t = Get(a, "Target"); gestures.UnionWith(t == "DropTarget" ? source == "attack" ? new[] { 1 - side } : dropped : t == "ActivePlayerCharacter" ? new[] { side } : new[] { 1 - side }); } } };
            fire = (list, which) =>
            {
                string before = source; int turn = side; source = "gear";
                foreach (Map m in Lines(Gear, list)) if (Get(m, "Condition").Contains(which) && !sheets[owner].Out) run(((IEnumerable)m["Actions"]).Cast<Map>().ToList());
                source = before; side = turn;
            };
            script(new Told
            {
                Act = (who2, how, actions) => { side = who2; source = how; List<Map> all = actions.Cast<Map>().ToList(); gestures.Clear(); look(all); run(all); sync(); side = 0; source = "spell"; gestures.Clear(); },
                Fire = fire, Say = text => { sync(); note(when[0], text); when[0] += 1; when[1] += 1; }, Down = i => sheets[i].Out, Free = i => { sync(); at(when[i], () => Two[i].Marks.RemoveWhere(m => m != "GEAR" && m != "RELIC")); }, Turn = i => side = i,
            });
            next = next.OrderBy(h => h.Time).ThenBy(h => h.Order).ToList(); end = Math.Max(when[0], when[1]);
        }
    }
}
