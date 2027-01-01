// The effects of the spells (battlemode/vfx.sab): particles, moving shapes, trails and the small scripts of the game that drive them.
// The game is made with Unity 5.3; its particle system is written again here from its settings. Close to the game, not the same to the pixel.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    struct Vec
    {
        public float X, Y, Z; public Vec(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec operator +(Vec a, Vec b) { return new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec operator -(Vec a, Vec b) { return new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec operator *(Vec a, float k) { return new Vec(a.X * k, a.Y * k, a.Z * k); }
        public float Dot(Vec b) { return X * b.X + Y * b.Y + Z * b.Z; }
        public Vec Cross(Vec b) { return new Vec(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public Vec Unit { get { float l = Length; return l > 1e-9f ? this * (1 / l) : new Vec(0, 0, 1); } }
        public static Vec Read(object o) { var m = (Map)o; return new Vec((float)m["x"], (float)m["y"], (float)m["z"]); }
    }

    struct Turn
    {
        public float X, Y, Z, W; public Turn(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static readonly Turn None = new Turn(0, 0, 0, 1);
        public static Turn operator *(Turn a, Turn b) { return new Turn(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y + a.Y * b.W + a.Z * b.X - a.X * b.Z, a.W * b.Z + a.Z * b.W + a.X * b.Y - a.Y * b.X, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z); }
        public static Vec operator *(Turn q, Vec v) { var u = new Vec(q.X, q.Y, q.Z); Vec t = u.Cross(v) * 2; return v + t * q.W + u.Cross(t); }
        public Turn Back { get { return new Turn(-X, -Y, -Z, W); } }
        public static Turn Around(Vec axis, float radians) { Vec a = axis.Unit * (float)Math.Sin(radians / 2); return new Turn(a.X, a.Y, a.Z, (float)Math.Cos(radians / 2)); }
        /// <summary>Degrees, like in Unity: z, then x, then y.</summary>
        public static Turn Euler(float x, float y, float z) { const float r = (float)Math.PI / 180; return Around(new Vec(0, 1, 0), y * r) * Around(new Vec(1, 0, 0), x * r) * Around(new Vec(0, 0, 1), z * r); }
        public static Turn Look(Vec forward) { Vec f = forward.Unit, r = new Vec(0, 1, 0).Cross(f); r = r.Length < 1e-5f ? new Vec(1, 0, 0) : r.Unit; Vec u = f.Cross(r); return Of(new Matrix { A = r.X, E = r.Y, I = r.Z, B = u.X, F = u.Y, J = u.Z, C = f.X, G = f.Y, K = f.Z }); }
        public static Turn Of(Matrix m)
        {
            Vec a = new Vec(m.A, m.E, m.I).Unit, b = new Vec(m.B, m.F, m.J).Unit, c = new Vec(m.C, m.G, m.K).Unit; if (a.Cross(b).Dot(c) < 0) a = a * -1; float t = a.X + b.Y + c.Z;
            if (t > 0) { float s = (float)Math.Sqrt(t + 1) * 2; return new Turn((b.Z - c.Y) / s, (c.X - a.Z) / s, (a.Y - b.X) / s, s / 4); }
            if (a.X > b.Y && a.X > c.Z) { float s = (float)Math.Sqrt(1 + a.X - b.Y - c.Z) * 2; return new Turn(s / 4, (b.X + a.Y) / s, (c.X + a.Z) / s, (b.Z - c.Y) / s); }
            if (b.Y > c.Z) { float s = (float)Math.Sqrt(1 + b.Y - a.X - c.Z) * 2; return new Turn((b.X + a.Y) / s, s / 4, (c.Y + b.Z) / s, (c.X - a.Z) / s); }
            { float s = (float)Math.Sqrt(1 + c.Z - a.X - b.Y) * 2; return new Turn((c.X + a.Z) / s, (c.Y + b.Z) / s, s / 4, (a.Y - b.X) / s); }
        }
    }

    /// <summary>A curve of Unity.</summary>
    class Curve
    {
        readonly float[] t, v, a, b;
        public Curve(object curve) { var k = (object[])((Map)curve)["m_Curve"]; t = k.Select(x => (float)((Map)x)["time"]).ToArray(); v = k.Select(x => (float)((Map)x)["value"]).ToArray(); a = k.Select(x => (float)((Map)x)["inSlope"]).ToArray(); b = k.Select(x => (float)((Map)x)["outSlope"]).ToArray(); }
        public bool Empty { get { return t.Length == 0; } }
        public float At(float x)
        {
            int n = t.Length; if (n == 0) return 0; if (x <= t[0]) return v[0]; if (x >= t[n - 1]) return v[n - 1]; int i = 1; while (t[i] < x) i++;
            float d = t[i] - t[i - 1], s = (x - t[i - 1]) / d, p = b[i - 1], q = a[i]; if (float.IsInfinity(p) || float.IsInfinity(q)) return v[i - 1]; float s2 = s * s, s3 = s2 * s; return (2 * s3 - 3 * s2 + 1) * v[i - 1] + (s3 - 2 * s2 + s) * d * p + (3 * s2 - 2 * s3) * v[i] + (s3 - s2) * d * q;
        }
    }

    /// <summary>A setting of a particle system: a number, a curve, or something between two of them.</summary>
    class Amount
    {
        readonly float scale; readonly int kind; readonly Curve high, low;
        public Amount(object o) { var m = (Map)o; scale = (float)m["scalar"]; kind = Convert.ToInt32(m["minMaxState"]); high = new Curve(m["maxCurve"]); low = new Curve(m["minCurve"]); }
        public float At(float t, float luck) { switch (kind) { case 0: return scale; case 1: return high.At(t) * scale; case 3: t = 0; break; } float a = low.At(t), b = high.At(t); return (a + (b - a) * luck) * scale; }
        public bool Zero { get { return kind == 0 && scale == 0; } }
    }

    struct Ink
    {
        public float R, G, B, A;
        public static Ink Read(object o) { uint c = Convert.ToUInt32(((Map)o)["rgba"]); return new Ink { R = (c & 255) / 255f, G = (c >> 8 & 255) / 255f, B = (c >> 16 & 255) / 255f, A = (c >> 24) / 255f }; }
        public static Ink Mix(Ink a, Ink b, float k) { return new Ink { R = a.R + (b.R - a.R) * k, G = a.G + (b.G - a.G) * k, B = a.B + (b.B - a.B) * k, A = a.A + (b.A - a.A) * k }; }
        public static Ink operator *(Ink a, Ink b) { return new Ink { R = a.R * b.R, G = a.G * b.G, B = a.B * b.B, A = a.A * b.A }; }
        public static readonly Ink White = new Ink { R = 1, G = 1, B = 1, A = 1 };
    }

    class Shades
    {
        class Ramp
        {
            readonly Ink[] keys; readonly float[] ct, at;
            public Ramp(object o) { var m = (Map)o; keys = Enumerable.Range(0, 8).Select(i => Ink.Read(m["key" + i])).ToArray(); ct = Enumerable.Range(0, Convert.ToInt32(m["m_NumColorKeys"])).Select(i => Convert.ToInt32(m["ctime" + i]) / 65535f).ToArray(); at = Enumerable.Range(0, Convert.ToInt32(m["m_NumAlphaKeys"])).Select(i => Convert.ToInt32(m["atime" + i]) / 65535f).ToArray(); }
            static float Find(float[] t, float x, out int a, out int b) { a = b = 0; if (t.Length == 0) return 0; if (x <= t[0]) return 0; int i = 1; while (i < t.Length && t[i] < x) i++; if (i >= t.Length) { a = b = t.Length - 1; return 0; } a = i - 1; b = i; float d = t[i] - t[i - 1]; return d > 0 ? (x - t[i - 1]) / d : 1; }
            public Ink At(float x) { int a, b; float k = Find(ct, x, out a, out b); Ink c = Ink.Mix(keys[a], keys[b], k); k = Find(at, x, out a, out b); c.A = keys[a].A + (keys[b].A - keys[a].A) * k; return c; }
        }
        readonly int kind; readonly Ink low, high; readonly Ramp from, to;
        public Shades(object o) { var m = (Map)o; kind = Convert.ToInt32(m["minMaxState"]); low = Ink.Read(m["minColor"]); high = Ink.Read(m["maxColor"]); if (kind == 1 || kind == 3) to = new Ramp(m["maxGradient"]); if (kind == 3) from = new Ramp(m["minGradient"]); }
        public Ink At(float t, float luck) { switch (kind) { case 0: return high; case 1: return to.At(t); case 2: return Ink.Mix(low, high, luck); default: return Ink.Mix(from.At(t), to.At(t), luck); } }
    }

    /// <summary>The settings of a particle system, as they are in the game.</summary>
    class Fountain
    {
        public float Length, Speed; public bool Loop, Prewarm, Awake, Local; public int Scaling, Most;
        public Amount Delay, Life, Quick, Size, Spin, SpinX, SpinY; public Shades Start; public float Gravity, Flip; public bool Turning3D;
        public bool Emits; public int By; public Amount Rate; public float[] BurstAt; public int[] BurstLow, BurstHigh;
        public bool Shaped, Anywhere; public int Shape; public float Radius, Angle, Deep, Arc; public Vec Box; public Solid Mesh; public int Place;
        public Amount SizeLife, SpinLife, SizeQuick, SpinQuick, Frame, PushX, PushY, PushZ, MoveX, MoveY, MoveZ, Limit, LimitX, LimitY, LimitZ, Inherit; public Shades Colour; public int TilesX = 1, TilesY = 1, Row, InheritMode; public float Cycles, Dampen; public bool OneRow, AnyRow, PushWorld, MoveWorld;
        public float QuickLow, QuickHigh, SpinLow, SpinHigh, Bounce = 1, Lost, Damp, Wall; public bool Hits;
        public long[] Birth = new long[0], Death = new long[0], Hit = new long[0];
        // drawing
        public Look3D Look; public int Mode, Order; public float Stretch, Swift, Biggest, Fudge; public Solid[] Shapes = new Solid[0]; public Vec Pivot; public bool ToView;

        public static Fountain Read(Pack pack, Pack.Thing thing, Pack.Thing renderer, Func<Pack.Thing, Look3D> look, Func<object, Solid> solid)
        {
            Map m = thing.Read(), i = (Map)m["InitialModule"], e = (Map)m["EmissionModule"], s = (Map)m["ShapeModule"]; Func<string, Map> on = n => { var x = (Map)m[n]; return (bool)x["enabled"] ? x : null; };
            var f = new Fountain
            {
                Length = Math.Max(0.02f, (float)m["lengthInSec"]), Speed = (float)m["speed"], Loop = (bool)m["looping"], Prewarm = (bool)m["prewarm"], Awake = (bool)m["playOnAwake"], Local = (bool)m["moveWithTransform"], Scaling = Convert.ToInt32(m["scalingMode"]), Delay = new Amount(m["startDelay"]),
                Life = new Amount(i["startLifetime"]), Quick = new Amount(i["startSpeed"]), Size = new Amount(i["startSize"]), Spin = new Amount(i["startRotation"]), SpinX = new Amount(i["startRotationX"]), SpinY = new Amount(i["startRotationY"]), Start = new Shades(i["startColor"]), Gravity = (float)i["gravityModifier"], Flip = (float)i["randomizeRotationDirection"], Most = Convert.ToInt32(i["maxNumParticles"]), Turning3D = (bool)i["rotation3D"],
                Emits = (bool)e["enabled"], By = Convert.ToInt32(e["m_Type"]), Rate = new Amount(e["rate"]), Shaped = (bool)s["enabled"], Shape = Convert.ToInt32(s["type"]), Radius = (float)s["radius"], Angle = (float)s["angle"] * (float)Math.PI / 180, Deep = (float)s["length"], Arc = (float)s["arc"] * (float)Math.PI / 180, Box = new Vec((float)s["boxX"], (float)s["boxY"], (float)s["boxZ"]), Anywhere = (bool)s["randomDirection"], Place = Convert.ToInt32(s["placementMode"]),
            };
            int bursts = Convert.ToInt32(e["m_BurstCount"]); f.BurstAt = Enumerable.Range(0, bursts).Select(k => (float)e["time" + k]).ToArray(); f.BurstLow = Enumerable.Range(0, bursts).Select(k => Convert.ToInt32(e["cnt" + k])).ToArray(); f.BurstHigh = Enumerable.Range(0, bursts).Select(k => Convert.ToInt32(e["cntmax" + k])).ToArray();
            if (f.Shaped && f.Shape == 6) f.Mesh = solid(s["m_Mesh"]);
            Map x1; if ((x1 = on("SizeModule")) != null) f.SizeLife = new Amount(x1["curve"]); if ((x1 = on("RotationModule")) != null) f.SpinLife = new Amount(x1["curve"]); if ((x1 = on("ColorModule")) != null) f.Colour = new Shades(x1["gradient"]);
            if ((x1 = on("UVModule")) != null) { f.Frame = new Amount(x1["frameOverTime"]); f.TilesX = Math.Max(1, Convert.ToInt32(x1["tilesX"])); f.TilesY = Math.Max(1, Convert.ToInt32(x1["tilesY"])); f.OneRow = Convert.ToInt32(x1["animationType"]) == 1; f.Row = Convert.ToInt32(x1["rowIndex"]); f.Cycles = (float)x1["cycles"]; f.AnyRow = (bool)x1["randomRow"]; }
            if ((x1 = on("VelocityModule")) != null) { f.MoveX = new Amount(x1["x"]); f.MoveY = new Amount(x1["y"]); f.MoveZ = new Amount(x1["z"]); f.MoveWorld = (bool)x1["inWorldSpace"]; }
            if ((x1 = on("ForceModule")) != null) { f.PushX = new Amount(x1["x"]); f.PushY = new Amount(x1["y"]); f.PushZ = new Amount(x1["z"]); f.PushWorld = (bool)x1["inWorldSpace"]; }
            if ((x1 = on("ClampVelocityModule")) != null) { f.Dampen = (float)x1["dampen"]; if ((bool)x1["separateAxis"]) { f.LimitX = new Amount(x1["x"]); f.LimitY = new Amount(x1["y"]); f.LimitZ = new Amount(x1["z"]); } else f.Limit = new Amount(x1["magnitude"]); }
            if ((x1 = on("InheritVelocityModule")) != null) { f.Inherit = new Amount(x1["m_Curve"]); f.InheritMode = Convert.ToInt32(x1["m_Mode"]); }
            if ((x1 = on("SizeBySpeedModule")) != null) { f.SizeQuick = new Amount(x1["curve"]); f.QuickLow = (float)((Map)x1["range"])["x"]; f.QuickHigh = (float)((Map)x1["range"])["y"]; }
            if ((x1 = on("RotationBySpeedModule")) != null) { f.SpinQuick = new Amount(x1["curve"]); f.SpinLow = (float)((Map)x1["range"])["x"]; f.SpinHigh = (float)((Map)x1["range"])["y"]; }
            if ((x1 = on("CollisionModule")) != null) { f.Hits = true; f.Bounce = new Amount(x1["m_Bounce"]).At(0, 0.5f); f.Damp = new Amount(x1["m_Dampen"]).At(0, 0.5f); f.Lost = new Amount(x1["m_EnergyLossOnCollision"]).At(0, 0.5f); f.Wall = (float)x1["radiusScale"]; }
            if ((x1 = on("SubModule")) != null) { Func<string[], long[]> ids = n => n.Select(k => pack.Follow(x1[k])).Where(t => t != null).Select(t => t.Id).ToArray(); f.Birth = ids(new[] { "subEmitterBirth", "subEmitterBirth1" }); f.Death = ids(new[] { "subEmitterDeath", "subEmitterDeath1" }); f.Hit = ids(new[] { "subEmitterCollision", "subEmitterCollision1" }); }
            if (renderer != null)
            {
                Map r = renderer.Read(); f.Mode = Convert.ToInt32(r["m_RenderMode"]); f.Order = Convert.ToInt32(r["m_SortingOrder"]); f.Stretch = (float)r["m_LengthScale"]; f.Swift = (float)r["m_VelocityScale"]; f.Biggest = (float)r["m_MaxParticleSize"]; f.Fudge = (float)r["m_SortingFudge"]; f.Pivot = Vec.Read(r["m_Pivot"]); f.ToView = Convert.ToInt32(r["m_RenderAlignment"]) == 0;
                if ((bool)Convert.ToBoolean(r["m_Enabled"])) f.Look = ((object[])r["m_Materials"]).Select(pack.Follow).Where(t => t != null).Select(look).FirstOrDefault();
                if (f.Mode == 4) f.Shapes = new[] { "m_Mesh", "m_Mesh1", "m_Mesh2", "m_Mesh3" }.Select(k => solid(r[k])).Where(q => q != null).ToArray();
            }
            return f;
        }
    }

    /// <summary>A prefab of the game, read once and used for every copy.</summary>
    class Prefab
    {
        public class Script { public string Kind; public int Node; public Map Data; public long[] Aim; }
        public class Ribbon { public int Node; public Look3D Look; public float Time, From, To; public Ink[] Colours; public float Least; public bool Line; public Vec[] Points; public bool World; }
        public class Mover { public int Node; public Clip Clip; public bool Loop; }
        public string Name; public int[] Parent; public string[] Names; public Pose Rest; public List<Shape> Shapes = new List<Shape>(); public Dictionary<int, Fountain> Fountains = new Dictionary<int, Fountain>(); public Dictionary<long, int> FountainOf = new Dictionary<long, int>(), NodeOf = new Dictionary<long, int>(); public List<Script> Scripts = new List<Script>(); public List<Ribbon> Ribbons = new List<Ribbon>(); public List<Mover> Movers = new List<Mover>(); public HashSet<int> Driven = new HashSet<int>();
    }

    /// <summary>All the effects of the game.</summary>
    class Effects
    {
        readonly Pack pack; readonly System.Collections.Concurrent.ConcurrentDictionary<string, Prefab> ready = new System.Collections.Concurrent.ConcurrentDictionary<string, Prefab>(); readonly Dictionary<long, Look3D> looks = new Dictionary<long, Look3D>(); readonly Dictionary<long, Solid> solids = new Dictionary<long, Solid>(); readonly Dictionary<long, string> kinds = new Dictionary<long, string>();
        public const string Place = "assets/activegameassets/vfx/prefabs/";
        public Effects(Pack pack) { this.pack = pack; }

        public Prefab Get(string name) { string k = name.ToLowerInvariant(); Prefab p; if (ready.TryGetValue(k, out p)) return p; lock (ready) { if (ready.TryGetValue(k, out p)) return p; Pack.Thing t; if (!pack.Container.TryGetValue(Place + k + ".prefab", out t)) return ready[k] = null; return ready[k] = Read(t); } }
        public Prefab Get(object pointer) { lock (ready) { Pack.Thing t = pack.Follow(pointer); if (t != null && t.Class == 4) t = pack.Follow(t.Read()["m_GameObject"]); if (t == null || t.Class != 1) return null; string k = "#" + t.Id; Prefab p; return ready.TryGetValue(k, out p) ? p : ready[k] = Read(t); } }

        /// <summary>The object of a gear, by the name that its definition gives.</summary>
        public Prefab Gear(string name) { string k = "gear " + name.ToLowerInvariant(), end = "/" + name.ToLowerInvariant() + ".prefab"; Prefab p; lock (ready) { if (ready.TryGetValue(k, out p)) return p; var t = pack.Container.Where(c => c.Key.StartsWith("assets/activegameassets/buffsandstuff/") && c.Key.EndsWith(end)).Select(c => c.Value).FirstOrDefault(); return ready[k] = t == null ? null : Read(t); } }

        /// <summary>Everything that this effect will bring later too.</summary>
        public void Warm(string name) { Prefab p = Get(name); if (p != null) Warm(p, 0); }
        void Warm(Prefab p, int depth) { if (depth < 3) foreach (var s in p.Scripts) if (s.Kind == "GeneralInstantiator") { Prefab q = Get(s.Data["prefab"]); if (q != null) Warm(q, depth + 1); } }

        Look3D Look(Pack.Thing t) { Look3D l; if (!looks.TryGetValue(t.Id, out l)) { try { l = Model.ReadLook(pack, t); } catch (System.IO.InvalidDataException) { l = null; } looks[t.Id] = l; } return l; }
        Solid Mesh(object pointer) { Pack.Thing t = pack.Follow(pointer); if (t == null || t.Class != 43) return null; Solid s; if (!solids.TryGetValue(t.Id, out s)) solids[t.Id] = s = Solid.Read(t); return s.Count > 0 && s.Channel[0] != null ? s : null; }
        string Kind(Map b) { Pack.Thing t = pack.Follow(b["m_Script"]); if (t == null) return ""; string k; if (!kinds.TryGetValue(t.Id, out k)) kinds[t.Id] = k = (string)t.Read()["m_ClassName"]; return k; }
        static IEnumerable<object> Parts(Map game) { foreach (object c in (object[])game["m_Component"]) { var m = (Map)c; yield return m.ContainsKey("second") ? m["second"] : m["component"]; } }

        Prefab Read(Pack.Thing root)
        {
            var p = new Prefab { Name = root.Name }; var transforms = new List<Map>(); var parent = new List<int>(); var games = new List<Map>(); var parts = new List<List<Pack.Thing>>();
            Action<Pack.Thing, int> walk = null;
            walk = (g, up) =>
            {
                Map game = g.Read(); var all = Parts(game).Select(pack.Follow).Where(t => t != null).ToList(); Pack.Thing place = all.First(t => t.Class == 4); int i = games.Count; games.Add(game); parent.Add(up); transforms.Add(place.Read()); parts.Add(all); p.NodeOf[g.Id] = i; foreach (Pack.Thing t in all) p.NodeOf[t.Id] = i;
                foreach (object c in (object[])place.Read()["m_Children"]) { Pack.Thing k = pack.Follow(c); if (k != null) walk(pack.Follow(k.Read()["m_GameObject"]), i); }
            };
            walk(root, -1); int n = games.Count; p.Parent = parent.ToArray(); p.Names = games.Select(g => (string)g["m_Name"]).ToArray(); p.Rest = new Pose(n);
            for (int i = 0; i < n; i++) { int k = i * 10; p.Rest.On[i] = Convert.ToInt32(games[i]["m_IsActive"]) != 0; foreach (var g in new[] { new[] { "m_LocalPosition", "xyz" }, new[] { "m_LocalRotation", "xyzw" }, new[] { "m_LocalScale", "xyz" } }) foreach (char c in g[1]) p.Rest.Local[k++] = (float)((Map)transforms[i][g[0]])[c.ToString()]; }
            p.Rest.On[0] = true;
            for (int i = 0; i < n; i++)
                foreach (Pack.Thing t in parts[i])
                {
                    Map m; switch (t.Class)
                    {
                        case 198: p.Fountains[i] = Fountain.Read(pack, t, parts[i].FirstOrDefault(x => x.Class == 199), Look, Mesh); p.FountainOf[t.Id] = i; break;
                        case 23: case 137:
                            m = t.Read(); if (!Convert.ToBoolean(m["m_Enabled"])) break; Pack.Thing filter = parts[i].FirstOrDefault(x => x.Class == 33); Solid s = t.Class == 137 ? Mesh(m["m_Mesh"]) : filter == null ? null : Mesh(filter.Read()["m_Mesh"]); if (s == null) break;
                            Shape h = Model.ReadShape(pack, m, s, i, t.Class == 137, p.NodeOf); if (h == null) break; var materials = (object[])m["m_Materials"];
                            for (int k = 0; k < materials.Length && k < s.Groups.Length; k++) { Pack.Thing q = pack.Follow(materials[k]); Look3D l = q == null ? null : Look(q); if (l != null) h.Parts.Add(new KeyValuePair<Look3D, int[]>(l.Copy(), s.Groups[k])); }
                            if (h.Parts.Count > 0) { h.Order = Convert.ToInt32(m["m_SortingOrder"]); p.Shapes.Add(h); } break;
                        case 95:
                            Pack.Thing c = pack.Follow(t.Read()["m_Controller"]); if (c == null || c.Class != 91) break; m = c.Read(); var clips = (object[])m["m_AnimationClips"]; if (clips.Length == 0) break; int first = 0; bool loop = false;
                            try { var machine = Inside(((object[])((Map)m["m_Controller"])["m_StateMachineArray"])[0]); var state = Inside(((object[])machine["m_StateConstantArray"])[Convert.ToInt32(machine["m_DefaultState"])]); loop = Convert.ToBoolean(state["m_Loop"]); var tree = Inside(((object[])state["m_BlendTreeConstantArray"])[0]); var leaf = Inside(((object[])tree["m_NodeArray"])[0]); first = Convert.ToInt32(leaf["m_ClipID"]); } catch (Exception) { }
                            Pack.Thing clip = first >= 0 && first < clips.Length ? pack.Follow(clips[first]) : null; if (clip == null) break;
                            var paths = new Dictionary<uint, int>(); for (int q = i; q < n; q++) { string w = ""; int j = q; while (j != i && j >= 0) { w = w == "" ? p.Names[j] : p.Names[j] + "/" + w; j = p.Parent[j]; } if (j == i && !paths.ContainsKey(Model.Crc(w))) paths[Model.Crc(w)] = q; }
                            try { var r = Clip.Read(clip.Read(), paths); object setting; p.Movers.Add(new Prefab.Mover { Node = i, Clip = r, Loop = clip.Read().TryGetValue("m_MuscleClip", out setting) && ((Map)setting).ContainsKey("m_LoopTime") ? Convert.ToBoolean(((Map)setting)["m_LoopTime"]) : loop }); } catch (Exception) { } break;
                        case 96:
                            m = t.Read(); var col = (Map)m["m_Colors"]; Pack.Thing mt = ((object[])m["m_Materials"]).Select(pack.Follow).FirstOrDefault(x => x != null); if (mt != null && Convert.ToBoolean(m["m_Enabled"])) p.Ribbons.Add(new Prefab.Ribbon { Node = i, Look = Look(mt), Time = (float)m["m_Time"], From = (float)m["m_StartWidth"], To = (float)m["m_EndWidth"], Least = (float)m["m_MinVertexDistance"], Colours = Enumerable.Range(0, 5).Select(k => Ink.Read(col["m_Color[" + k + "]"])).ToArray() }); break;
                        case 120:
                            m = t.Read(); var pa = (Map)m["m_Parameters"]; mt = ((object[])m["m_Materials"]).Select(pack.Follow).FirstOrDefault(x => x != null); if (mt != null && Convert.ToBoolean(m["m_Enabled"])) p.Ribbons.Add(new Prefab.Ribbon { Node = i, Line = true, Look = Look(mt), From = (float)pa["startWidth"], To = (float)pa["endWidth"], Colours = new[] { Ink.Read(pa["m_StartColor"]), Ink.Read(pa["m_EndColor"]) }, Points = ((object[])m["m_Positions"]).Select(Vec.Read).ToArray(), World = (bool)m["m_UseWorldSpace"] }); break;
                        case 114:
                            m = t.Read(); if (!Convert.ToBoolean(m["m_Enabled"])) break; string kind = Kind(m); if (kind == "" || kind == "ParticleSystemObject") break; p.Scripts.Add(new Prefab.Script { Kind = kind, Node = i, Data = m }); break;
                    }
                }
            foreach (Fountain f in p.Fountains.Values) foreach (long id in f.Birth.Concat(f.Death).Concat(f.Hit)) { int k; if (p.FountainOf.TryGetValue(id, out k)) p.Driven.Add(k); }
            return p;
        }
        static Map Inside(object o) { var m = (Map)o; return m.ContainsKey("data") && m["data"] is Map ? (Map)m["data"] : m; }
    }

    /// <summary>What an effect needs to know about the fight.</summary>
    class Stage3D { public Effects Effects; public Eye Eye; public Action<float, float> Shake = delegate { }; public Action<Effect> Add = delegate { }; public readonly Random Luck = new Random(); }

    /// <summary>One copy of an effect, alive.</summary>
    class Effect
    {
        class Grain { public Vec P, V, Before; public float Age, Life, Size, Spin, SpinX, SpinY, L1, L2, L3, L4, Turned; public Ink Ink; public int Mesh, Row; public float[] Owed; }
        class Spring { public Fountain F; public int Node; public readonly List<Grain> Grains = new List<Grain>(); public float Clock, Wait, Owed, Ran; public bool Alive, Started, Driven; public Vec Last; public bool HasLast; public Vec Drift; }
        class Trail { public readonly List<Vec> Points = new List<Vec>(); public readonly List<float> Ages = new List<float>(); }

        readonly Prefab p; readonly Stage3D stage; readonly Pose pose; readonly Matrix[] world; readonly Turn[] turned; readonly bool[] on, was; readonly float[] since; readonly Dictionary<int, Spring> springs = new Dictionary<int, Spring>(); readonly Shape[] shapes; readonly Trail[] trails; readonly Vec[] speed; readonly float[] fade; readonly bool[] done; readonly float[] vanish;
        public Func<Matrix> Root; public Vec? At; public Func<float, Vec> Path; public Func<Vec> Aim; public float Age; public bool Over, Keep; public string Name { get { return p.Name; } } readonly float limit; float quiet;

        public Effect(Prefab prefab, Stage3D stage, Func<Matrix> root)
        {
            p = prefab; this.stage = stage; Root = root; int n = p.Parent.Length; pose = new Pose(n); pose.Copy(p.Rest); world = new Matrix[n]; turned = new Turn[n]; on = new bool[n]; was = new bool[n]; since = new float[n]; speed = new Vec[n]; fade = Enumerable.Repeat(1f, n).ToArray(); vanish = Enumerable.Repeat(-1f, n).ToArray(); done = new bool[p.Scripts.Count];
            foreach (var f in p.Fountains) springs[f.Key] = new Spring { F = f.Value, Node = f.Key, Driven = p.Driven.Contains(f.Key), Wait = f.Value.Delay.At(0, Chance()) };
            shapes = p.Shapes.Select(s => s.Fresh()).ToArray(); trails = p.Ribbons.Select(r => new Trail()).ToArray(); limit = p.Scripts.Where(s => s.Kind == "VFXDuration" && !Convert.ToBoolean(s.Data["Loop"])).Select(s => (float)s.Data["Duration"]).Concat(p.Scripts.Where(s => s.Kind.StartsWith("VFXEventListener")).Select(s => (float)s.Data["m_lifeTime"])).Where(t => t > 0).DefaultIfEmpty(12).Max();
        }
        float Chance() { return (float)stage.Luck.NextDouble(); }

        static Vec Spot(Matrix m) { return new Vec(m.D, m.H, m.L); }
        static Vec Point(Matrix m, Vec v) { return new Vec(m.A * v.X + m.B * v.Y + m.C * v.Z + m.D, m.E * v.X + m.F * v.Y + m.G * v.Z + m.H, m.I * v.X + m.J * v.Y + m.K * v.Z + m.L); }
        static Vec Wide(Matrix m) { return new Vec(new Vec(m.A, m.E, m.I).Length, new Vec(m.B, m.F, m.J).Length, new Vec(m.C, m.G, m.K).Length); }
        Vec Local(int i) { return new Vec(pose.Local[i * 10], pose.Local[i * 10 + 1], pose.Local[i * 10 + 2]); }
        void Local(int i, Vec v) { pose.Local[i * 10] = v.X; pose.Local[i * 10 + 1] = v.Y; pose.Local[i * 10 + 2] = v.Z; }
        Turn Way(int i) { int k = i * 10 + 3; return new Turn(pose.Local[k], pose.Local[k + 1], pose.Local[k + 2], pose.Local[k + 3]); }
        void Way(int i, Turn t) { int k = i * 10 + 3; pose.Local[k] = t.X; pose.Local[k + 1] = t.Y; pose.Local[k + 2] = t.Z; pose.Local[k + 3] = t.W; }

        Matrix above; Turn aboveTurn;
        void Update(int from)
        {
            if (from == 0) { above = Root(); aboveTurn = Turn.Of(above); }
            for (int i = from; i < world.Length; i++)
            {
                int o = i * 10, u = p.Parent[i]; float[] l = pose.Local; Matrix m = Matrix.Of(l[o], l[o + 1], l[o + 2], l[o + 3], l[o + 4], l[o + 5], l[o + 6], l[o + 7], l[o + 8], l[o + 9]); world[i] = (u < 0 ? above : world[u]) * m; turned[i] = (u < 0 ? aboveTurn : turned[u]) * Way(i); on[i] = pose.On[i] && (u < 0 || on[u]);
                if (i == 0 && (At.HasValue || Path != null)) { Vec w = Path != null ? Path(Age) : At.Value; world[0].D = w.X; world[0].H = w.Y; world[0].L = w.Z; }
            }
        }
        void Move(int i, Vec to) { Matrix u = p.Parent[i] < 0 ? above : world[p.Parent[i]]; Local(i, Point(Inverse(u), to)); Update(i); }
        static Matrix Inverse(Matrix m)
        {
            float d = m.Sign; if (Math.Abs(d) < 1e-12f) return Matrix.One; float k = 1 / d; var r = new Matrix { A = (m.F * m.K - m.G * m.J) * k, B = (m.C * m.J - m.B * m.K) * k, C = (m.B * m.G - m.C * m.F) * k, E = (m.G * m.I - m.E * m.K) * k, F = (m.A * m.K - m.C * m.I) * k, G = (m.C * m.E - m.A * m.G) * k, I = (m.E * m.J - m.F * m.I) * k, J = (m.B * m.I - m.A * m.J) * k, K = (m.A * m.F - m.B * m.E) * k };
            r.D = -(r.A * m.D + r.B * m.H + r.C * m.L); r.H = -(r.E * m.D + r.F * m.H + r.G * m.L); r.L = -(r.I * m.D + r.J * m.H + r.K * m.L); return r;
        }
        void Rotate(int i, Vec axis, float degrees, bool self) { Turn t = Turn.Around(axis, degrees * (float)Math.PI / 180); if (self) Way(i, Way(i) * t); else { Turn u = p.Parent[i] < 0 ? aboveTurn : turned[p.Parent[i]]; Way(i, u.Back * t * u * Way(i)); } }
        void Shift(int i, Vec by, bool self) { Turn u = p.Parent[i] < 0 ? aboveTurn : turned[p.Parent[i]]; Vec w = self ? turned[i] * by : by; Vec s = Wide(p.Parent[i] < 0 ? above : world[p.Parent[i]]); Vec l = u.Back * w; Local(i, Local(i) + new Vec(l.X / Math.Max(1e-6f, s.X), l.Y / Math.Max(1e-6f, s.Y), l.Z / Math.Max(1e-6f, s.Z))); }

        public void Step(float dt)
        {
            if (Over) return; Age += dt;
            foreach (var m in p.Movers) if (on[m.Node] || Age <= dt) { float t = since[m.Node] + dt; m.Clip.Apply(m.Loop ? t % m.Clip.Length : Math.Min(t, m.Clip.Length), pose); }
            Update(0); for (int i = 0; i < on.Length; i++) { if (vanish[i] >= 0 && Age >= vanish[i]) { pose.On[i] = false; on[i] = false; } if (on[i]) since[i] = was[i] ? since[i] + dt : 0; }
            for (int s = 0; s < p.Scripts.Count; s++) if (on[p.Scripts[s].Node]) Run(s, dt, !was[p.Scripts[s].Node]);
            Update(0); bool busy = false; for (int i = 0; i < on.Length; i++) { if (on[i] && !was[i]) { Spring q; if (springs.TryGetValue(i, out q) && !q.Driven && q.F.Awake) { q.Started = true; q.Alive = true; q.Clock = 0; if (q.F.Prewarm && q.F.Loop) for (float t = 0; t < q.F.Length; t += 0.05f) Grow(q, 0.05f); } } was[i] = on[i]; }
            foreach (Spring q in springs.Values) if (on[q.Node]) { Grow(q, Math.Min(0.1f, dt * q.F.Speed)); busy |= q.Grains.Count > 0 || q.Alive && !(q.F.Loop && limit == 12 && Age > 8) || q.Wait > 0 && q.Started; } else if (q.Grains.Count > 0) q.Grains.Clear();
            for (int i = 0; i < trails.Length; i++) { Prefab.Ribbon r = p.Ribbons[i]; if (r.Line) continue; Trail t = trails[i]; for (int k = 0; k < t.Ages.Count; k++) t.Ages[k] += dt; while (t.Ages.Count > 0 && t.Ages[0] > r.Time) { t.Ages.RemoveAt(0); t.Points.RemoveAt(0); } if (!on[r.Node]) { t.Points.Clear(); t.Ages.Clear(); continue; } Vec w = Spot(world[r.Node]); if (t.Points.Count == 0 || (w - t.Points[t.Points.Count - 1]).Length > r.Least) { t.Points.Add(w); t.Ages.Add(0); } }
            bool seen = shapes.Any(h => on[h.Node]) && (p.Scripts.Any(s => s.Kind == "DestroyMe" || s.Kind.StartsWith("VFX")) || p.Movers.Any(m => on[m.Node] && since[m.Node] < m.Clip.Length) || Age < 1); busy |= p.Scripts.Any(s => s.Kind == "DelayActivator" && (float)s.Data["fSpawnDelay"] > Age || s.Kind == "GeneralInstantiator" && (float)s.Data["fInitDelay"] > Age);
            quiet = busy || seen ? 0 : quiet + dt; if (!Keep && (Age > limit || quiet > 0.3f)) Over = true;
        }

        void Run(int index, float dt, bool first)
        {
            Prefab.Script s = p.Scripts[index]; int i = s.Node, k; Map d = s.Data; Func<string, float> f = n => { object v; return d.TryGetValue(n, out v) && v != null ? Convert.ToSingle(v) : 0; }; Func<string, bool> b = n => { object v; return d.TryGetValue(n, out v) && Convert.ToBoolean(v); }; Func<string, int> to = n => { object v; int q; return d.TryGetValue(n, out v) && v is Map && p.NodeOf.TryGetValue(Convert.ToInt64(((Map)v)["m_PathID"]), out q) ? q : -1; };
            switch (s.Kind)
            {
                case "OffsetZ": if (stage.Eye == null || i == 0) break; { Vec c = new Vec(stage.Eye.X, stage.Eye.Y, stage.Eye.Z), w = Spot(p.Parent[i] < 0 ? above : world[p.Parent[i]]), r = w - c; float deep = r.X * stage.Eye.FX + r.Y * stage.Eye.FY + r.Z * stage.Eye.FZ; if (deep > 0.5f) Move(i, c + r * (Math.Max(0.5f, deep + f("zdepth")) / deep)); } break;
                case "rotator": Rotate(i, new Vec(0, 1, 0), f("rotationSpeed") * dt, b("isLocal")); break;
                case "RotatorAllAxes": Rotate(i, new Vec(0, 1, 0), f("rotationSpeedY") * dt, b("isLocal")); Rotate(i, new Vec(1, 0, 0), f("rotationSpeedX") * dt, b("isLocal")); Rotate(i, new Vec(0, 0, 1), f("rotationSpeedZ") * dt, b("isLocal")); break;
                case "TranslatorAllAxes": Shift(i, new Vec(f("SpeedX"), f("SpeedY"), f("SpeedZ")) * dt, b("isLocal")); break;
                case "SineMove": { float t = since[i] * f("CurveSpeed"), a = f("MoveSpeed"); Shift(i, new Vec((float)Math.Sin(t) + a, -(float)Math.Sin(t) + a, 0) * dt, false); } break;
                case "DelayActivator": if (!done[index] && since[i] >= f("fSpawnDelay")) { done[index] = true; k = to("VFX"); if (k >= 0) { pose.On[k] = true; if (b("killAfterLifetime")) vanish[k] = Age + f("lifetime"); } } break;
                case "DestroyMe": if (first) { k = to("VFX"); if (k < 0) k = i; vanish[k] = Age + f("lifetime"); } break;
                case "InvokeCameraShake": if (!done[index] && since[i] >= f("DelayTime")) { done[index] = true; stage.Shake(f("CameraShakeTime"), f("CameraShakeMagnitude")); } break;
                case "ScrollingUVs": foreach (Shape h in shapes) if (h.Node == i) foreach (var q in h.Parts) { var r = (Map)d["uvAnimationRate"]; q.Key.SpeedU = (float)r["x"]; q.Key.SpeedV = (float)r["y"]; } break;
                case "UVAnimator": { int nx = Math.Max(1, (int)f("uvSizeX")), ny = Math.Max(1, (int)f("uvSizeY")), t = (int)(Age * f("fps")) % (nx * ny); foreach (Shape h in shapes) if (h.Node == i) foreach (var q in h.Parts) { q.Key.ScaleU = 1f / nx; q.Key.ScaleV = 1f / ny; q.Key.OffU = t % nx / (float)nx; q.Key.OffV = 1 - 1f / ny - t / nx / (float)ny; } } break;
                case "LookAtFrontOfStage": if (first) { Turn u = p.Parent[i] < 0 ? aboveTurn : turned[p.Parent[i]]; Way(i, u.Back * Turn.Euler(0, 180, 0)); } break;
                case "LookAtCenterOfStage": if (first) Face(i, new Vec(0, Spot(world[i]).Y, 3.3f)); break;
                case "OrientToTarget": if ((first || b("m_adjustEveryFrame")) && Aim != null) { Vec t = Aim(); Face(i, new Vec(t.X, Spot(world[i]).Y, t.Z)); } break;
                case "RelocateToTarget": if ((first || b("m_adjustEveryFrame")) && Aim != null) Move(i, Aim()); break;
                case "FadeObjectInOut": if (b("fadeOutOnStart")) { float t = since[i] - f("fadeDelay"), l = Math.Max(0.01f, f("fadeTime")); fade[i] = 1 - Math.Max(0, Math.Min(1, t / l)); } else if (b("fadeInOnStart")) fade[i] = Math.Max(0, Math.Min(1, (since[i] - f("fadeDelay")) / Math.Max(0.01f, f("fadeTime")))); break;
                case "TweenScale": { var c = new Curve(d["animationCurve"]); float t = Math.Max(0, Math.Min(1, (since[i] - f("delay")) / Math.Max(0.01f, f("duration")))), a = c.Empty ? t : c.At(t); Vec x = Vec.Read(d["from"]), y = Vec.Read(d["to"]); Vec v = x + (y - x) * a; pose.Local[i * 10 + 7] = v.X; pose.Local[i * 10 + 8] = v.Y; pose.Local[i * 10 + 9] = v.Z; } break;
                case "TweenRotation": { var c = new Curve(d["animationCurve"]); float t = Math.Max(0, Math.Min(1, (since[i] - f("delay")) / Math.Max(0.01f, f("duration")))), a = c.Empty ? t : c.At(t); Vec x = Vec.Read(d["from"]), y = Vec.Read(d["to"]); Vec v = x + (y - x) * a; Way(i, Turn.Euler(v.X, v.Y, v.Z)); } break;
                case "UseTheForce": if (first) speed[i] = turned[i] * new Vec(0, 0, f("ForceScale") * 0.02f); speed[i] = speed[i] + new Vec(0, -9.81f * dt, 0); Shift(i, speed[i] * dt, false); break;
                case "GeneralInstantiator":
                    if (done[index] || since[i] < f("fInitDelay")) break; done[index] = true; Prefab made = stage.Effects.Get(d["prefab"]); if (made == null) break; int count = Math.Min(20, Math.Max(1, (int)f("NumberOfInstances"))); bool keep = b("bInheritOrientation");
                    for (int c = 0; c < count; c++) { var off = new Vec((Chance() - 0.5f) * 2 * f("width"), (Chance() - 0.5f) * 2 * f("height"), (Chance() - 0.5f) * 2 * f("depth")); Vec w = Point(world[i], off); Turn q = keep ? turned[i] : Turn.None; Matrix m = Matrix.Of(w.X, w.Y, w.Z, q.X, q.Y, q.Z, q.W, 1, 1, 1); stage.Add(new Effect(made, stage, () => m) { Aim = Aim, Age = -c * f("fSpawnDelay") }); } break;
            }
        }
        void Face(int i, Vec at) { Vec w = at - Spot(world[i]); if (w.Length < 1e-3f) return; Turn u = p.Parent[i] < 0 ? aboveTurn : turned[p.Parent[i]]; Way(i, u.Back * Turn.Look(w)); Update(i); }

        // --- Particles -----------------------------------------------------------------------------

        void Grow(Spring s, float dt)
        {
            Fountain f = s.F; Vec here = Spot(world[s.Node]); s.Drift = s.HasLast && dt > 0 ? (here - s.Last) * (1 / dt) : new Vec(); float moved = s.HasLast ? (here - s.Last).Length : 0; s.Last = here; s.HasLast = true;
            if (s.Started && s.Alive)
            {
                float left = dt; if (s.Wait > 0) { float w = Math.Min(s.Wait, dt); s.Wait -= w; left -= w; }
                if (left > 0) { float a = s.Clock; s.Clock += left; if (f.Emits) Emit(s, a, s.Clock, moved, ref s.Owed, null, new Vec()); if (s.Clock >= f.Length && !f.Loop) s.Alive = false; }
            }
            var dead = new List<Grain>();
            foreach (Grain g in s.Grains)
            {
                g.Before = g.P; g.Age += dt; float t = Math.Min(1, g.Age / g.Life); if (g.Age >= g.Life) dead.Add(g); if (dt <= 0) continue; Turn w = turned[s.Node];
                if (f.Gravity != 0) { var v = new Vec(0, -9.81f * f.Gravity * dt, 0); g.V = g.V + (f.Local ? w.Back * v : v); }
                if (f.PushX != null) { var v = new Vec(f.PushX.At(t, g.L1), f.PushY.At(t, g.L2), f.PushZ.At(t, g.L3)) * dt; if (f.PushWorld && f.Local) v = w.Back * v; else if (!f.PushWorld && !f.Local) v = w * v; g.V = g.V + v; }
                Vec move = g.V; if (f.MoveX != null) { var v = new Vec(f.MoveX.At(t, g.L1), f.MoveY.At(t, g.L2), f.MoveZ.At(t, g.L3)); if (f.MoveWorld && f.Local) v = w.Back * v; else if (!f.MoveWorld && !f.Local) v = w * v; move = move + v; }
                if (f.Limit != null) { float l = f.Limit.At(t, g.L4), q = move.Length; if (q > l && q > 1e-5f) { float keep = (float)Math.Pow(1 - Math.Min(1, f.Dampen), dt * 30), n = l + (q - l) * keep; g.V = g.V * (n / q); move = move * (n / q); } }
                else if (f.LimitX != null) { float keep = (float)Math.Pow(1 - Math.Min(1, f.Dampen), dt * 30); Func<float, float, float> cut = (v, l) => Math.Abs(v) > l ? Math.Sign(v) * (l + (Math.Abs(v) - l) * keep) : v; g.V = new Vec(cut(g.V.X, f.LimitX.At(t, g.L1)), cut(g.V.Y, f.LimitY.At(t, g.L2)), cut(g.V.Z, f.LimitZ.At(t, g.L3))); move = g.V; }
                g.P = g.P + move * dt; float spin = 0; if (f.SpinLife != null) spin = f.SpinLife.At(t, g.L2); if (f.SpinQuick != null) spin += f.SpinQuick.At(Math.Max(0, Math.Min(1, (move.Length - f.SpinLow) / Math.Max(1e-4f, f.SpinHigh - f.SpinLow))), g.L2); g.Turned += spin * dt * (g.Mesh < 0 ? -1 : 1);
                if (f.Hits) { Vec q = f.Local ? World(s, g.P) : g.P; if (q.Y < 0) { Vec v = f.Local ? w * g.V : g.V; if (v.Y < 0) { v = new Vec(v.X * (1 - f.Damp), -v.Y * f.Bounce * (1 - f.Damp), v.Z * (1 - f.Damp)); g.V = f.Local ? w.Back * v : v; q.Y = 0; if (!f.Local) g.P = q; g.Age += f.Lost * g.Life; foreach (long id in f.Hit) Child(id, q, 0, 0.001f, null); } } }
                if (f.Birth.Length > 0) { if (g.Owed == null) g.Owed = new float[f.Birth.Length]; for (int k = 0; k < f.Birth.Length; k++) { int node; if (!p.FountainOf.TryGetValue(f.Birth[k], out node)) continue; Spring c = springs[node]; float a = Math.Max(0, g.Age - dt), z = g.Age; if (c.F.Loop || a < c.F.Length) Emit(c, a, z, (g.P - g.Before).Length, ref g.Owed[k], f.Local ? World(s, g.P) : g.P, f.Local ? w * g.V : g.V); } }
            }
            foreach (Grain g in dead) { foreach (long id in f.Death) Child(id, f.Local ? World(s, g.P) : g.P, 0, 0.001f, g); }
            if (dead.Count > 0) s.Grains.RemoveAll(g => g.Age >= g.Life);
        }
        void Child(long id, Vec at, float a, float b, Grain g) { int node; if (!p.FountainOf.TryGetValue(id, out node)) return; float none = 0; Emit(springs[node], a, b, 0, ref none, at, g == null ? new Vec() : g.V); }

        // The place of a particle that moves with its emitter: the size of the emitter does not count (scalingMode 2) or counts
        Vec World(Spring s, Vec v) { if (s.F.Scaling != 2) { Vec k = s.F.Scaling == 0 ? Wide(world[s.Node]) : Own(s.Node); v = new Vec(v.X * k.X, v.Y * k.Y, v.Z * k.Z); } return Spot(world[s.Node]) + turned[s.Node] * v; }
        Vec Own(int i) { return new Vec(pose.Local[i * 10 + 7], pose.Local[i * 10 + 8], pose.Local[i * 10 + 9]); }

        void Emit(Spring s, float a, float b, float moved, ref float owed, Vec? at, Vec push)
        {
            Fountain f = s.F; float t = a % f.Length / f.Length; if (f.By == 0) owed += f.Rate.At(t, Chance()) * (b - a); else owed += f.Rate.At(t, Chance()) * moved; int n = (int)owed; owed -= n;
            for (int k = 0; k < f.BurstAt.Length; k++) { float w = f.BurstAt[k]; if (f.Loop) { double turnA = Math.Floor((a - w) / f.Length), turnB = Math.Floor((b - w) / f.Length); if (a == 0 && w == 0 || turnB > turnA && b > w) n += stage.Luck.Next(f.BurstLow[k], Math.Max(f.BurstLow[k], f.BurstHigh[k]) + 1); } else if (w >= a && w < b || w == 0 && a == 0) n += stage.Luck.Next(f.BurstLow[k], Math.Max(f.BurstLow[k], f.BurstHigh[k]) + 1); }
            int room = Math.Min(f.Most, 1500) - s.Grains.Count; if (n > room) n = room;
            for (int k = 0; k < n; k++)
            {
                Vec d, v = Shape(f, out d); var g = new Grain { L1 = Chance(), L2 = Chance(), L3 = Chance(), L4 = Chance(), Life = Math.Max(0.001f, f.Life.At(t, Chance())), Size = f.Size.At(t, Chance()), Spin = f.Spin.At(t, Chance()), Ink = f.Start.At(t, Chance()), Row = f.AnyRow ? stage.Luck.Next(f.TilesY) : f.Row, Mesh = f.Shapes.Length > 0 ? stage.Luck.Next(f.Shapes.Length) : 0 };
                if (f.Turning3D) { g.SpinX = f.SpinX.At(t, Chance()); g.SpinY = f.SpinY.At(t, Chance()); } if (f.Flip > 0 && Chance() < f.Flip) { g.Spin = -g.Spin; g.Mesh = -g.Mesh - 1; } float q = f.Quick.At(t, Chance()); Vec wide = Wide(world[s.Node]);
                if (f.Scaling == 2) v = new Vec(v.X * wide.X, v.Y * wide.Y, v.Z * wide.Z);
                if (f.Local && !at.HasValue) { g.P = v; g.V = d * q; }
                else if (f.Local) { g.P = turned[s.Node].Back * (at.Value - Spot(world[s.Node])) + v; g.V = d * q; }
                else { if (f.Scaling != 2) { Vec o = f.Scaling == 0 ? wide : Own(s.Node); v = new Vec(v.X * o.X, v.Y * o.Y, v.Z * o.Z); q *= (o.X + o.Y + o.Z) / 3; } g.P = (at.HasValue ? at.Value : Spot(world[s.Node])) + turned[s.Node] * v; g.V = turned[s.Node] * d * q; }
                if (f.Inherit != null) g.V = g.V + (f.Local ? turned[s.Node].Back * (at.HasValue ? push : s.Drift) : at.HasValue ? push : s.Drift) * f.Inherit.At(0, g.L1);
                g.Age = (b - a) * Chance(); g.P = g.P + g.V * g.Age; s.Grains.Add(g);
            }
        }

        Vec Shape(Fountain f, out Vec way)
        {
            way = new Vec(0, 0, 1); if (!f.Shaped) return new Vec(); Vec v = new Vec(); float a, r; const float two = (float)Math.PI * 2;
            switch (f.Shape)
            {
                case 0: case 1: case 2: case 3: { float z = Chance() * 2 - 1, w = (float)Math.Sqrt(Math.Max(0, 1 - z * z)); a = Chance() * two; way = new Vec((float)Math.Cos(a) * w, (float)Math.Sin(a) * w, f.Shape > 1 ? Math.Abs(z) : z); v = way * (f.Radius * ((f.Shape & 1) == 1 ? 1 : (float)Math.Pow(Chance(), 1 / 3.0))); } break;
                case 4: case 7: case 8: case 9: { a = Chance() * f.Arc; bool shell = f.Shape == 7 || f.Shape == 9; r = shell ? 1 : (float)Math.Sqrt(Chance()); float x = (float)Math.Cos(a) * r, y = (float)Math.Sin(a) * r, s = (float)Math.Sin(f.Angle); way = new Vec(x * s, y * s, (float)Math.Cos(f.Angle)).Unit; v = new Vec(x * f.Radius, y * f.Radius, 0); if (f.Shape > 7) v = v + way * (f.Deep * Chance()); } break;
                case 5: v = new Vec((Chance() - 0.5f) * f.Box.X, (Chance() - 0.5f) * f.Box.Y, (Chance() - 0.5f) * f.Box.Z); break;
                case 6: if (f.Mesh != null) { int i = stage.Luck.Next(f.Mesh.Count), n = f.Mesh.Parts[0], m = f.Mesh.Parts[1]; float[] q = f.Mesh.Channel[0], o = f.Mesh.Channel[1]; v = new Vec(q[i * n], q[i * n + 1], q[i * n + 2]); if (o != null) way = new Vec(o[i * m], o[i * m + 1], o[i * m + 2]).Unit; if (f.Place == 2 && f.Mesh.Triangles.Length > 2) { int t = stage.Luck.Next(f.Mesh.Triangles.Length / 3) * 3; float x = Chance(), y = Chance(); if (x + y > 1) { x = 1 - x; y = 1 - y; } Func<int, Vec> at = k => { int e = f.Mesh.Triangles[t + k] * n; return new Vec(q[e], q[e + 1], q[e + 2]); }; Vec c = at(0); v = c + (at(1) - c) * x + (at(2) - c) * y; } } break;
                case 10: case 11: a = Chance() * f.Arc; r = f.Shape == 11 ? 1 : (float)Math.Sqrt(Chance()); way = new Vec((float)Math.Cos(a), (float)Math.Sin(a), 0); v = way * (r * f.Radius); break;
                case 12: v = new Vec((Chance() * 2 - 1) * f.Radius, 0, 0); way = new Vec(0, 1, 0); break;
            }
            if (f.Anywhere) { float z = Chance() * 2 - 1, w = (float)Math.Sqrt(Math.Max(0, 1 - z * z)); a = Chance() * two; way = new Vec((float)Math.Cos(a) * w, (float)Math.Sin(a) * w, z); } return v;
        }

        // --- Drawing -------------------------------------------------------------------------------

        public void Solid(Canvas c, double time) { foreach (Shape h in Seen()) c.Draw(h, 0, time); foreach (Spring s in springs.Values) if (s.F.Look != null && s.F.Look.Mix == 0 && on[s.Node]) Draw(c, s); }
        IEnumerable<Shape> Seen() { foreach (Shape h in shapes) { if (!on[h.Node]) continue; float a = 1; for (int i = h.Node; i >= 0; i = p.Parent[i]) a *= fade[i]; if (a <= 0.01f) continue; h.Clear = a; h.Move(world, Matrix.One); yield return h; } }

        /// <summary>The see-through parts, with what decides their order: number of the layer, then distance.</summary>
        public void Clear(Canvas c, double time, List<KeyValuePair<double, Action>> to)
        {
            Eye e = stage.Eye; Func<Vec, double> far = v => (v.X - e.X) * e.FX + (v.Y - e.Y) * e.FY + (v.Z - e.Z) * e.FZ;
            foreach (Shape h in Seen().ToList()) { Shape q = h; to.Add(new KeyValuePair<double, Action>(h.Order * 10000.0 - far(Spot(world[h.Node])), () => c.Draw(q, 1, time))); }
            foreach (Spring s in springs.Values) if (s.F.Look != null && s.F.Look.Mix != 0 && on[s.Node] && s.Grains.Count > 0) { Spring q = s; to.Add(new KeyValuePair<double, Action>(s.F.Order * 10000.0 - far(Spot(world[s.Node])) - s.F.Fudge, () => Draw(c, q))); }
            for (int i = 0; i < trails.Length; i++) { int k = i; Prefab.Ribbon r = p.Ribbons[i]; if (r.Look != null && on[r.Node]) to.Add(new KeyValuePair<double, Action>(-far(Spot(world[r.Node])), () => Draw(c, r, trails[k]))); }
        }

        void Draw(Canvas c, Prefab.Ribbon r, Trail t)
        {
            var pts = new List<Vec>(); var at = new List<float>(); Eye e = stage.Eye; var eye = new Vec(e.X, e.Y, e.Z);
            if (r.Line) { Prefab.Script s = p.Scripts.FirstOrDefault(x => x.Node == r.Node && x.Kind == "LineAttach"); int a, b; if (s != null && p.NodeOf.TryGetValue(Convert.ToInt64(((Map)s.Data["start"])["m_PathID"]), out a) && p.NodeOf.TryGetValue(Convert.ToInt64(((Map)s.Data["end"])["m_PathID"]), out b)) { pts.Add(Spot(world[a])); pts.Add(Spot(world[b])); } else foreach (Vec v in r.Points) pts.Add(r.World ? v : Point(world[r.Node], v)); for (int i = 0; i < pts.Count; i++) at.Add(pts.Count > 1 ? i / (float)(pts.Count - 1) : 0); }
            else { pts.Add(Spot(world[r.Node])); at.Add(0); for (int i = t.Points.Count - 1; i >= 0; i--) { pts.Add(t.Points[i]); at.Add(Math.Min(1, t.Ages[i] / Math.Max(0.01f, r.Time))); } }
            if (pts.Count < 2) return; Vec[] left = new Vec[pts.Count], right = new Vec[pts.Count];
            for (int i = 0; i < pts.Count; i++) { Vec d = pts[Math.Min(pts.Count - 1, i + 1)] - pts[Math.Max(0, i - 1)], n = d.Cross(pts[i] - eye); n = n.Length > 1e-7f ? n.Unit : new Vec(0, 1, 0); float w = (r.From + (r.To - r.From) * at[i]) / 2; left[i] = pts[i] + n * w; right[i] = pts[i] - n * w; }
            for (int i = 0; i + 1 < pts.Count; i++) { if (at[i + 1] <= at[i]) continue; float m = (at[i] + at[i + 1]) / 2 * (r.Colours.Length - 1); int k = Math.Min(r.Colours.Length - 2, (int)m); Ink ink = Ink.Mix(r.Colours[k], r.Colours[k + 1], m - k); c.Quad(left[i], left[i + 1], right[i + 1], right[i], at[i], 0, at[i + 1], 1, r.Look, ink, true); }
        }

        void Draw(Canvas c, Spring s)
        {
            Fountain f = s.F; Eye e = stage.Eye; Vec right = new Vec(e.RX, e.RY, e.RZ), up = new Vec(e.UX, e.UY, e.UZ), fore = new Vec(e.FX, e.FY, e.FZ), eye = new Vec(e.X, e.Y, e.Z); float big = 1; if (f.Scaling == 0) { Vec w = Wide(world[s.Node]); big = (w.X + w.Y + w.Z) / 3; } else if (f.Scaling == 1) { Vec w = Own(s.Node); big = (w.X + w.Y + w.Z) / 3; }
            float tall = 2 * (float)Math.Tan(e.Wide * Math.PI / 360), a = 1; for (int i = s.Node; i >= 0; i = p.Parent[i]) a *= fade[i];
            foreach (Grain g in s.Grains)
            {
                float t = Math.Min(1, g.Age / g.Life), size = g.Size * big; if (f.SizeLife != null) size *= f.SizeLife.At(t, g.L3); if (f.SizeQuick != null) size *= f.SizeQuick.At(Math.Max(0, Math.Min(1, (g.V.Length - f.QuickLow) / Math.Max(1e-4f, f.QuickHigh - f.QuickLow))), g.L3); if (size <= 0) continue;
                Ink ink = g.Ink; if (f.Colour != null) ink = ink * f.Colour.At(t, g.L4); ink.A *= a; if (ink.A <= 0.003f && f.Look.Mix != 0 && f.Look.Mix != 5) continue; Vec w = f.Local ? World(s, g.P) : g.P; float deep = (w - eye).Dot(fore); if (deep < 0.3f && f.Mode != 4) continue; float most = f.Biggest * tall * deep; if (f.Mode != 4 && size > most) size = most;
                float u0 = 0, v0 = 0, u1 = 1, v1 = 1; if (f.Frame != null) { int n = f.OneRow ? f.TilesX : f.TilesX * f.TilesY; float q = f.Frame.At(t, g.L1) * f.Cycles; int k = (int)(q * n); k = q >= 1 && q == Math.Floor(q) ? n - 1 : k % n; if (k < 0) k += n; int x = k % f.TilesX, y = f.OneRow ? g.Row : k / f.TilesX; u0 = x / (float)f.TilesX; u1 = u0 + 1f / f.TilesX; v1 = 1 - y / (float)f.TilesY; v0 = v1 - 1f / f.TilesY; }
                float spin = g.Spin + g.Turned, h = size / 2;
                switch (f.Mode)
                {
                    case 4:
                        if (f.Shapes.Length == 0) break; Solid m = f.Shapes[(g.Mesh < 0 ? -g.Mesh - 1 : g.Mesh) % f.Shapes.Length]; const float deg = 180 / (float)Math.PI; Turn own = f.Turning3D ? Turn.Euler(g.SpinX * deg, g.SpinY * deg, spin * deg) : Turn.Around(new Vec(0, 0, 1), spin); c.Mesh(m, w, (f.Local ? turned[s.Node] : Turn.None) * own, size, f.Look, ink); break;
                    case 1:
                        { Vec v = f.Local ? turned[s.Node] * g.V : g.V; float fast = v.Length; Vec d = fast > 1e-4f ? v * (1 / fast) : fore, side = d.Cross(w - eye); if (side.Length < 1e-6f) break; side = side.Unit * h; Vec tail = w - d * (size * f.Stretch + fast * f.Swift); c.Quad(tail + side, w + side, w - side, tail - side, u0, v0, u1, v1, f.Look, ink, true); } break;
                    default:
                        { float cs = (float)Math.Cos(spin) * h, sn = (float)Math.Sin(spin) * h; Vec x = right, y = up; if (f.Mode == 2) { x = new Vec(1, 0, 0); y = new Vec(0, 0, 1); } else if (f.Mode == 3) { y = new Vec(0, 1, 0); x = y.Cross(fore).Unit; } else if (!f.ToView) { x = turned[s.Node] * new Vec(1, 0, 0); y = turned[s.Node] * new Vec(0, 1, 0); }
                          Vec p1 = x * cs - y * sn, p2 = x * sn + y * cs, o = w + p1 * (2 * f.Pivot.X) + p2 * (2 * f.Pivot.Y); c.Quad(o - p1 - p2, o + p1 - p2, o + p1 + p2, o - p1 + p2, u0, v0, u1, v1, f.Look, ink, true); } break;
                }
            }
        }
    }
}
