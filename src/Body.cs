// A Skylander or a stage of the player's own copy of the game: bones, shapes, pictures and movements (Unity 5.3).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BattlecastBuilder;

namespace BattlecastMaker
{
    using Map = Dictionary<string, object>;

    /// <summary>Position, rotation and size in one: three lines of four numbers.</summary>
    struct Matrix
    {
        public float A, B, C, D, E, F, G, H, I, J, K, L;
        public static readonly Matrix One = new Matrix { A = 1, F = 1, K = 1 };

        public static Matrix Of(float px, float py, float pz, float x, float y, float z, float w, float sx, float sy, float sz)
        {
            float n = (float)Math.Sqrt(x * x + y * y + z * z + w * w); if (n > 1e-9f) { x /= n; y /= n; z /= n; w /= n; } else w = 1;
            return new Matrix
            {
                A = (1 - 2 * (y * y + z * z)) * sx, B = 2 * (x * y - z * w) * sy, C = 2 * (x * z + y * w) * sz, D = px,
                E = 2 * (x * y + z * w) * sx, F = (1 - 2 * (x * x + z * z)) * sy, G = 2 * (y * z - x * w) * sz, H = py,
                I = 2 * (x * z - y * w) * sx, J = 2 * (y * z + x * w) * sy, K = (1 - 2 * (x * x + y * y)) * sz, L = pz,
            };
        }
        public static Matrix Turn(float degrees, float x, float y, float z) { double a = degrees * Math.PI / 360; return Of(x, y, z, 0, (float)Math.Sin(a), 0, (float)Math.Cos(a), 1, 1, 1); }

        public static Matrix operator *(Matrix m, Matrix n)
        {
            return new Matrix
            {
                A = m.A * n.A + m.B * n.E + m.C * n.I, B = m.A * n.B + m.B * n.F + m.C * n.J, C = m.A * n.C + m.B * n.G + m.C * n.K, D = m.A * n.D + m.B * n.H + m.C * n.L + m.D,
                E = m.E * n.A + m.F * n.E + m.G * n.I, F = m.E * n.B + m.F * n.F + m.G * n.J, G = m.E * n.C + m.F * n.G + m.G * n.K, H = m.E * n.D + m.F * n.H + m.G * n.L + m.H,
                I = m.I * n.A + m.J * n.E + m.K * n.I, J = m.I * n.B + m.J * n.F + m.K * n.J, K = m.I * n.C + m.J * n.G + m.K * n.K, L = m.I * n.D + m.J * n.H + m.K * n.L + m.L,
            };
        }
        public float Sign { get { return A * (F * K - G * J) - B * (E * K - G * I) + C * (E * J - F * I); } }
        public static Matrix Read(Map m) { Func<string, float> f = k => (float)m[k]; return new Matrix { A = f("e00"), B = f("e01"), C = f("e02"), D = f("e03"), E = f("e10"), F = f("e11"), G = f("e12"), H = f("e13"), I = f("e20"), J = f("e21"), K = f("e22"), L = f("e23") }; }
    }


    class Paint
    {
        public class Level { public int W, H; public int[] Data; }
        public Level[] Levels; public string Name = "";

        public static Paint From(Bits b, float red = 1, float green = 1, float blue = 1, float clear = 1)
        {
            if (red != 1 || green != 1 || blue != 1 || clear != 1) { float[] by = { red, green, blue, clear }; for (int k = 0; k < 4; k++) if (by[k] != 1) for (int i = k; i < b.Data.Length; i += 4) b.Data[i] = (byte)Math.Max(0, Math.Min(255, b.Data[i] * by[k])); }
            var l = new List<Level>(); var d = new int[b.W * b.H];
            for (int i = 0, p = 0; i < d.Length; i++, p += 4) d[i] = b.Data[p + 3] << 24 | b.Data[p] << 16 | b.Data[p + 1] << 8 | b.Data[p + 2];
            l.Add(new Level { W = b.W, H = b.H, Data = d });
            while (l[l.Count - 1].W > 4 && l[l.Count - 1].H > 4)
            {
                Level o = l[l.Count - 1]; int w = o.W / 2, h = o.H / 2; var n = new int[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int p = 2 * y * o.W + 2 * x; int a = o.Data[p], c = o.Data[p + 1], e = o.Data[p + o.W], f = o.Data[p + o.W + 1]; int v = 0;
                        for (int s = 0; s < 32; s += 8) v |= ((a >> s & 255) + (c >> s & 255) + (e >> s & 255) + (f >> s & 255) + 2 >> 2) << s;
                        n[y * w + x] = v;
                    }
                l.Add(new Level { W = w, H = h, Data = n });
            }
            return new Paint { Levels = l.ToArray() };
        }
        public static Paint Flat(float r, float g, float b, float a)
        {
            Func<float, int> c = v => (int)(Math.Max(0, Math.Min(1, v)) * 255); int all = c(a) << 24 | c(r) << 16 | c(g) << 8 | c(b);
            return new Paint { Levels = new[] { new Level { W = 1, H = 1, Data = new[] { all } } } };
        }
    }

    class Look3D
    {
        public string Picture; public float[] Tint = { 1, 1, 1, 1 }; public Paint First;         // Picture: the name of its main picture; First: as it is in the game
        public string Name; public Paint Paint; public int Mix;         // Mix 0: solid, 1: see-through, 2: light, 4: soft light, 5: see-through already multiplied
        public bool BothSides, Lit = true, Cut; public float ScaleU = 1, ScaleV = 1, OffU, OffV, SpeedU, SpeedV;
        public Look3D Copy() { return (Look3D)MemberwiseClone(); }
    }

    /// <summary>A movement: for every curve, pieces of third degree; or one value per image; or a constant.</summary>
    class Clip
    {
        struct Key { public float Time, A, B, C, D; }
        struct Track { public int Node, What, At; }         // What 1: position, 2: rotation, 3: size, 4: rotation in degrees, 5: visible
        public string Name; public float Length;
        Key[][] keys; int streamed, dense, frames; float[] samples, constant; float begin, rate; Track[] tracks;

        public static Clip Read(Map c, Dictionary<uint, int> paths)
        {
            var muscle = (Map)c["m_MuscleClip"]; var m = (Map)muscle["m_Clip"]; if (m.ContainsKey("data")) m = (Map)m["data"];
            Map st = (Map)m["m_StreamedClip"], de = (Map)m["m_DenseClip"], co = (Map)m["m_ConstantClip"];
            var r = new Clip { Name = (string)c["m_Name"], Length = Math.Max(0.02f, (float)muscle["m_StopTime"]), streamed = (int)Number(st["curveCount"]), dense = (int)Number(de["m_CurveCount"]), frames = (int)Number(de["m_FrameCount"]), begin = (float)de["m_BeginTime"], rate = (float)de["m_SampleRate"],
                samples = (float[])de["m_SampleArray"], constant = (float[])co["data"] };
            var raw = (uint[])st["data"]; var f = new float[raw.Length]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length * 4);
            var lists = new List<Key>[r.streamed]; for (int i = 0; i < r.streamed; i++) lists[i] = new List<Key>();
            for (int q = 0; q + 1 < raw.Length; )
            {
                float t = f[q]; int n = (int)raw[q + 1]; q += 2;
                for (int i = 0; i < n; i++, q += 5) if (raw[q] < r.streamed) lists[raw[q]].Add(new Key { Time = t, A = f[q + 1], B = f[q + 2], C = f[q + 3], D = f[q + 4] });
            }
            r.keys = lists.Select(l => l.ToArray()).ToArray();
            var tracks = new List<Track>(); int at = 0;
            foreach (Map b in (object[])((Map)c["m_ClipBindingConstant"])["genericBindings"])
            {
                int kind = Convert.ToInt32(b["classID"]), what = (int)Number(b["attribute"]), n = kind == 4 ? (what == 2 ? 4 : 3) : 1, node;
                if (paths.TryGetValue((uint)Number(b["path"]), out node)) { if (kind == 4 && what > 0 && what < 5) tracks.Add(new Track { Node = node, What = what, At = at }); else if (kind == 1) tracks.Add(new Track { Node = node, What = 5, At = at }); }
                at += n;
            }
            r.tracks = tracks.ToArray(); return r;
        }
        static long Number(object o) { return Convert.ToInt64(o); }

        float Value(int i, float t)
        {
            if (i < streamed)
            {
                Key[] k = keys[i]; if (k.Length == 0) return 0;
                int a = 0, b = k.Length - 1; while (a < b) { int m = a + b + 1 >> 1; if (k[m].Time <= t) a = m; else b = m - 1; }
                float x = k[a].Time > -1e30f && t > k[a].Time ? t - k[a].Time : 0; return ((k[a].A * x + k[a].B) * x + k[a].C) * x + k[a].D;
            }
            i -= streamed;
            if (i < dense) { float x = Math.Max(0, Math.Min(frames - 1, (t - begin) * rate)); int a = (int)x, b = Math.Min(frames - 1, a + 1); float u = samples[a * dense + i], v = samples[b * dense + i]; return u + (v - u) * (x - a); }
            i -= dense; return i < constant.Length ? constant[i] : 0;
        }

        public class Lane { public int Node, Mask; public float[] Data; }
        Lane[] lanes; int images; Clip under;
        /// <summary>A move made in Blender: every image is known. under: the move of the game, for the bones that it does not hold.</summary>
        public static Clip Of(string name, float length, int images, Lane[] lanes, Clip under) { return new Clip { Name = name, Length = length, images = images, lanes = lanes, under = under, tracks = new Track[0] }; }

        public void Apply(float t, Pose p)
        {
            if (lanes != null)
            {
                if (under != null) under.Apply(t / Length * under.Length, p); float x = Math.Max(0, Math.Min(images - 1, t / Length * (images - 1))); int a = (int)x, b = Math.Min(images - 1, a + 1); x -= a; int[] from = { 0, 3, 7 }, size = { 3, 4, 3 };
                foreach (Lane l in lanes) { int row = l.Data.Length / images, at = 0; for (int g = 0; g < 3; g++) if ((l.Mask & 1 << g) != 0) { for (int k = 0; k < size[g]; k++) { float u = l.Data[a * row + at + k], v = l.Data[b * row + at + k]; p.Local[l.Node * 10 + from[g] + k] = u + (v - u) * x; } at += size[g]; } }
                return;
            }
            foreach (Track k in tracks)
            {
                int o = k.Node * 10;
                switch (k.What)
                {
                    case 1: for (int i = 0; i < 3; i++) p.Local[o + i] = Value(k.At + i, t); break;
                    case 2: for (int i = 0; i < 4; i++) p.Local[o + 3 + i] = Value(k.At + i, t); break;
                    case 3: for (int i = 0; i < 3; i++) p.Local[o + 7 + i] = Value(k.At + i, t); break;
                    case 4:
                        double x = Value(k.At, t) * Math.PI / 360, y = Value(k.At + 1, t) * Math.PI / 360, z = Value(k.At + 2, t) * Math.PI / 360, cx = Math.Cos(x), sx = Math.Sin(x), cy = Math.Cos(y), sy = Math.Sin(y), cz = Math.Cos(z), sz = Math.Sin(z);
                        p.Local[o + 3] = (float)(cy * sx * cz + sy * cx * sz); p.Local[o + 4] = (float)(sy * cx * cz - cy * sx * sz); p.Local[o + 5] = (float)(cy * cx * sz - sy * sx * cz); p.Local[o + 6] = (float)(cy * cx * cz + sy * sx * sz); break;
                    case 5: p.On[k.Node] = Value(k.At, t) > 0.5f; break;
                }
            }
        }
    }

    class Pose
    {
        public float[] Local; public bool[] On;
        public Pose(int nodes) { Local = new float[nodes * 10]; On = new bool[nodes]; }
        public void Copy(Pose p) { Buffer.BlockCopy(p.Local, 0, Local, 0, Local.Length * 4); Array.Copy(p.On, On, On.Length); }
        /// <summary>w 0: this pose, 1: the other one.</summary>
        public void Blend(Pose p, float w)
        {
            for (int o = 0; o < Local.Length; o += 10)
            {
                float d = 0; for (int i = 3; i < 7; i++) d += Local[o + i] * p.Local[o + i];
                for (int i = 0; i < 10; i++) { float v = i > 2 && i < 7 && d < 0 ? -p.Local[o + i] : p.Local[o + i]; Local[o + i] += (v - Local[o + i]) * w; }
            }
            if (w > 0.5f) Array.Copy(p.On, On, On.Length);
        }
    }

    /// <summary>One mesh of the model, moved by its bones, then drawn in parts, one for each material.</summary>
    class Shape
    {
        public Solid Mesh; public int Node; public int[] Bones, Touch; public Matrix[] Rest; public float[] Weight;
        public List<KeyValuePair<Look3D, int[]>> Parts = new List<KeyValuePair<Look3D, int[]>>();
        public float[] Place, Normal; public bool Visible, Mirror; public int Order; public float Clear = 1; public bool Still; public float[] Kept;       // Still: it never moves, its light is kept
        /// <summary>The same shape, for another place and its own changes.</summary>
        public Shape Fresh() { var s = (Shape)MemberwiseClone(); s.Place = s.Normal = null; s.Parts = Parts.Select(p => new KeyValuePair<Look3D, int[]>(p.Key.Copy(), p.Value)).ToList(); return s; }

        public void Move(Matrix[] world, Matrix root)
        {
            int n = Mesh.Count; float[] p = Mesh.Channel[0], q = Mesh.Channel[1]; int dp = Mesh.Parts[0], dq = Mesh.Parts[1];
            if (Place == null) { Place = new float[n * 3]; Normal = new float[n * 3]; }
            Matrix[] move = null; Matrix one = root * world[Node]; Mirror = one.Sign < 0;
            if (Bones != null) { move = new Matrix[Bones.Length]; for (int i = 0; i < move.Length; i++) move[i] = Bones[i] < 0 ? one : root * world[Bones[i]] * Rest[i]; Mirror = move.Length > 0 && move[0].Sign < 0; }
            for (int v = 0, o = 0; v < n; v++, o += 3)
            {
                Matrix m = one;
                if (move != null)
                {
                    int w = v * 4; m = move[Touch[w]]; float a = Weight[w];
                    if (a < 0.999f)
                    {
                        Matrix s = default(Matrix);
                        for (int k = 0; k < 4; k++) { float f = Weight[w + k]; if (f <= 0) continue; Matrix b = move[Touch[w + k]]; s.A += f * b.A; s.B += f * b.B; s.C += f * b.C; s.D += f * b.D; s.E += f * b.E; s.F += f * b.F; s.G += f * b.G; s.H += f * b.H; s.I += f * b.I; s.J += f * b.J; s.K += f * b.K; s.L += f * b.L; }
                        m = s;
                    }
                }
                float x = p[v * dp], y = p[v * dp + 1], z = p[v * dp + 2];
                Place[o] = m.A * x + m.B * y + m.C * z + m.D; Place[o + 1] = m.E * x + m.F * y + m.G * z + m.H; Place[o + 2] = m.I * x + m.J * y + m.K * z + m.L;
                if (q == null) { Normal[o + 1] = 1; continue; }
                x = q[v * dq]; y = q[v * dq + 1]; z = q[v * dq + 2];
                float nx = m.A * x + m.B * y + m.C * z, ny = m.E * x + m.F * y + m.G * z, nz = m.I * x + m.J * y + m.K * z, l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz); if (l < 1e-9f) l = 1;
                Normal[o] = nx / l; Normal[o + 1] = ny / l; Normal[o + 2] = nz / l;
            }
        }
    }

    class Model
    {
        public string[] Names; public int[] Parent; public Pose Rest; public Shape[] Shapes; public Dictionary<string, Clip> Clips = new Dictionary<string, Clip>(); public Matrix[] World;
        /// <summary>Every picture of the materials: main, shine, relief.</summary>
        public Dictionary<string, Pack.Thing> Pictures = new Dictionary<string, Pack.Thing>(); public Dictionary<string, string> Uses = new Dictionary<string, string>();
        int animator = -1;

        // The clips of the battle: the number is that of the original one in the game, which every Skylander replaces by its own
        static readonly Dictionary<long, string> slots = new Dictionary<long, string>
        {
            { -3474986577373807513, "Idle" }, { -5792028999186814532, "RankUp" }, { -5834070554173195719, "KnockedOut" }, { 7383602033760304340, "Attack" }, { -8436713617608274738, "Hit" }, { -32958292785918248, "HitToIdle" },
            { -6742868240678412908, "Spell1" }, { -5993949170774302557, "Spell2" }, { -8019479714246771587, "Spell3" }, { -2352994712904318913, "Spell4" }, { 5076959847562873453, "Spell5" }, { -6178355812959864451, "Spell6" },
        };

        /// <summary>wanted: the prefab, such as "spitfire". null: a stage, everything in the file.</summary>
        public static Model Read(Pack pack, string wanted, bool still = false)
        {
            var m = new Model(); var nodeOf = new Dictionary<long, int>(); var nodes = new List<Pack.Thing>(); var games = new Dictionary<long, Map>(); var parts = new Dictionary<long, List<Pack.Thing>>();
            foreach (Pack.Thing t in pack.Of(1)) games[t.Id] = t.Read();
            Func<Pack.Thing, Map> owner = t => { Pack.Thing g = pack.Follow(t.Read()["m_GameObject"]); return g == null ? null : g.Read(); };
            Func<Pack.Thing, long> ownerId = t => Convert.ToInt64(((Map)t.Read()["m_GameObject"])["m_PathID"]);
            var onGame = new Dictionary<long, int>();
            Pack.Thing top = null, anim = null;
            if (wanted != null)
            {
                foreach (Pack.Thing a in pack.Of(95))
                {
                    Pack.Thing c = pack.Follow(a.Read()["m_Controller"]); if (c == null || !c.Name.Contains("Battle")) continue;
                    Pack.Thing t = pack.Of(4).First(x => ownerId(x) == ownerId(a)); while (pack.Follow(t.Read()["m_Father"]) != null) t = pack.Follow(t.Read()["m_Father"]);
                    if (anim != null && !string.Equals((string)owner(t)["m_Name"], wanted, StringComparison.OrdinalIgnoreCase)) continue;
                    top = t; anim = a;
                }
                if (anim == null && still)         // no movement for the battle: as it stands
                    foreach (Pack.Thing t in pack.Of(4)) if (pack.Follow(t.Read()["m_Father"]) == null && (top == null || string.Equals((string)owner(t)["m_Name"], wanted, StringComparison.OrdinalIgnoreCase))) top = t;
                if (top == null) throw new BuildException("This Skylander has no battle movements in this file.");
            }
            Action<Pack.Thing, int> walk = null; var parent = new List<int>();
            walk = (t, up) => { int i = nodes.Count; nodes.Add(t); parent.Add(up); nodeOf[t.Id] = i; onGame[ownerId(t)] = i; foreach (object c in (object[])t.Read()["m_Children"]) { Pack.Thing k = pack.Follow(c); if (k != null) walk(k, i); } };
            if (top != null) walk(top, -1); else foreach (Pack.Thing t in pack.Of(4).ToList()) if (pack.Follow(t.Read()["m_Father"]) == null) walk(t, -1);
            m.Parent = parent.ToArray(); m.Names = nodes.Select(t => (string)owner(t)["m_Name"]).ToArray(); m.Rest = new Pose(nodes.Count); m.World = new Matrix[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                Map t = nodes[i].Read(); int k = i * 10; m.Rest.On[i] = Convert.ToInt32(owner(nodes[i])["m_IsActive"]) != 0;
                foreach (var g in new[] { new[] { "m_LocalPosition", "xyz" }, new[] { "m_LocalRotation", "xyzw" }, new[] { "m_LocalScale", "xyz" } }) foreach (char c in g[1]) m.Rest.Local[k++] = (float)((Map)t[g[0]])[c.ToString()];
            }
            if (top != null) { m.Rest.On[0] = true; for (int i = 0; i < 3; i++) m.Rest.Local[i] = 0; }

            var looks = new Dictionary<long, Look3D>(); var meshes = new Dictionary<long, Solid>(); var filters = new Dictionary<long, Pack.Thing>(); var shapes = new List<Shape>(); var flows = new Dictionary<long, float[]>();
            foreach (Pack.Thing f in pack.Of(33)) filters[ownerId(f)] = pack.Follow(f.Read()["m_Mesh"]);
            if (wanted == null) foreach (Pack.Thing s in pack.Of(114)) { Map b = s.Read(); if (b.ContainsKey("uvAnimationRate")) { var v = (Map)b["uvAnimationRate"]; flows[ownerId(s)] = new[] { (float)v["x"], (float)v["y"] }; } }
            foreach (Pack.Thing r in pack.Of(137).Concat(pack.Of(23)).ToList())
            {
                int node; Map q = r.Read(); if (!onGame.TryGetValue(ownerId(r), out node) || Convert.ToInt32(q["m_Enabled"]) == 0) continue;
                bool soft = r.Class == 137; Pack.Thing mesh = null; if (soft) mesh = pack.Follow(q["m_Mesh"]); else filters.TryGetValue(ownerId(r), out mesh);
                if (mesh == null) continue;
                Solid s; if (!meshes.TryGetValue(mesh.Id, out s)) meshes[mesh.Id] = s = Solid.Read(mesh);
                if (s.Count == 0 || s.Channel[0] == null) continue;
                Shape h = ReadShape(pack, q, s, node, soft, nodeOf); if (h == null) continue;
                var materials = (object[])q["m_Materials"]; var only = q.ContainsKey("m_SubsetIndices") ? q["m_SubsetIndices"] as uint[] : null;
                for (int k = 0; k < materials.Length; k++)
                {
                    int group = only != null && k < only.Length ? (int)only[k] : k; Pack.Thing t = pack.Follow(materials[k]); if (group >= s.Groups.Length || t == null) continue;
                    if (wanted != null) foreach (var x in Pairs(((Map)t.Read()["m_SavedProperties"])["m_TexEnvs"])) { Pack.Thing pic = t.Home.Follow(((Map)x.Value)["m_Texture"]); if (pic != null && pic.Class == 28 && !m.Pictures.ContainsKey(pic.Name)) { m.Pictures[pic.Name] = pic; m.Uses[pic.Name] = x.Key; } }
                    Look3D l; float[] flow; bool moves = flows.TryGetValue(ownerId(r), out flow);
                    if (moves || !looks.TryGetValue(t.Id, out l)) { try { l = ReadLook(pack, t); } catch (System.IO.InvalidDataException) { l = null; } if (moves && l != null) { l.SpeedU = flow[0]; l.SpeedV = flow[1]; } else looks[t.Id] = l; }
                    if (l != null) h.Parts.Add(new KeyValuePair<Look3D, int[]>(l, s.Groups[group]));
                }
                if (h.Parts.Count > 0) shapes.Add(h);
            }
            m.Shapes = shapes.ToArray();
            if (anim != null)
            {
                int start = onGame[ownerId(anim)]; m.animator = start; var paths = new Dictionary<uint, int>();
                for (int i = start; i < nodes.Count; i++) { string p = ""; int j = i; while (j != start && j >= 0) { p = p == "" ? m.Names[j] : m.Names[j] + "/" + p; j = m.Parent[j]; } if (j == start) paths[Crc(p)] = i; }
                Pack.Thing c = pack.Follow(anim.Read()["m_Controller"]);
                foreach (Map o in (object[])c.Read()["m_Clips"])
                {
                    string slot; Pack.Thing to = c.Home.Follow(o["m_OverrideClip"]);
                    if (to != null && slots.TryGetValue(Convert.ToInt64(((Map)o["m_OriginalClip"])["m_PathID"]), out slot)) m.Clips[slot] = Clip.Read(to.Read(), paths);
                }
                if (!still && !m.Clips.ContainsKey("Idle")) throw new BuildException("This Skylander has no battle movements in this file.");
            }
            return m;
        }

        public static Shape ReadShape(Pack pack, Map q, Solid s, int node, bool soft, Dictionary<long, int> nodeOf)
        {
            var h = new Shape { Mesh = s, Node = node }; var skin = soft ? (object[])s.From["m_Skin"] : null; if (!soft || skin.Length != s.Count) return h;
            h.Bones = ((object[])q["m_Bones"]).Select(b => { int i; Pack.Thing t = pack.Follow(b); return t != null && nodeOf.TryGetValue(t.Id, out i) ? i : -1; }).ToArray();
            h.Rest = ((object[])s.From["m_BindPose"]).Select(b => Matrix.Read((Map)b)).ToArray(); h.Weight = new float[s.Count * 4]; h.Touch = new int[s.Count * 4];
            if (h.Bones.Length == 0 || h.Bones.Length > h.Rest.Length) return null;
            for (int v = 0; v < s.Count; v++) for (int k = 0; k < 4; k++) { var w = (Map)skin[v]; h.Weight[v * 4 + k] = (float)w["weight[" + k + "]"]; h.Touch[v * 4 + k] = Math.Min(h.Bones.Length - 1, Convert.ToInt32(w["boneIndex[" + k + "]"])); }
            return h;
        }

        static readonly uint[] table = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ c >> 1 : c >> 1; return c; }).ToArray();
        public static uint Crc(string s) { uint c = 0xffffffff; foreach (byte b in Encoding.UTF8.GetBytes(s)) c = table[(c ^ b) & 255] ^ c >> 8; return ~c; }

        static IEnumerable<KeyValuePair<string, object>> Pairs(object list) { foreach (Map p in (object[])list) { object k = p["first"]; yield return new KeyValuePair<string, object>(k is Map ? (string)((Map)k)["name"] : (string)k, p["second"]); } }

        public static Look3D ReadLook(Pack pack, Pack.Thing t)
        {
            pack = t.Home; Map m = t.Read(), saved = (Map)m["m_SavedProperties"]; string name = (string)m["m_Name"]; if (name.Contains("DepthMask")) return null;
            var l = new Look3D { Name = name }; Pack.Thing main = null; var white = new Map { { "r", 1f }, { "g", 1f }, { "b", 1f }, { "a", 1f } }; Map tint = white;
            foreach (var p in Pairs(saved["m_TexEnvs"])) if (p.Key == "_MainTex") { var e = (Map)p.Value; main = pack.Follow(e["m_Texture"]); var s = (Map)e["m_Scale"]; var o = (Map)e["m_Offset"]; l.ScaleU = (float)s["x"]; l.ScaleV = (float)s["y"]; l.OffU = (float)o["x"]; l.OffV = (float)o["y"]; }
            foreach (var p in Pairs(saved["m_Colors"])) if (p.Key == "_Color") tint = (Map)p.Value;
            foreach (var p in Pairs(saved["m_Colors"])) if (p.Key == "_RGBA_MOD") { tint = (Map)p.Value; l.Lit = false; }
            if (name.Contains("Sky")) l.Lit = false;
            Pack.Thing shader = pack.Follow(m["m_Shader"]); string code = shader == null ? "" : Script(shader), kind = shader == null ? "" : shader.Name;
            foreach (var p in Pairs(saved["m_Colors"])) if (p.Key == "_TintColor" && kind.Contains("Particle") && code.Contains("_TintColor")) { var c = (Map)p.Value; tint = new Map { { "r", (float)c["r"] * 2 }, { "g", (float)c["g"] * 2 }, { "b", (float)c["b"] * 2 }, { "a", (float)c["a"] * 2 } }; }
            if (code.Contains("DstColor") || code.Contains("Blend Zero")) return null;
            bool clear = code.Contains("Transparent"); l.BothSides = code.Contains("Cull Off");
            if (clear) l.Mix = code.Contains("Blend SrcAlpha OneMinus") ? 1 : code.Contains("Blend One OneMinusSrcColor") ? 4 : code.Contains("Blend One OneMinusSrcAlpha") ? 5 : code.Contains("Blend SrcAlpha One") || code.Contains("Blend One One") ? 2 : 0;
            if (kind.Contains("Particle")) l.Lit = false;
            l.Cut = code.Contains("AlphaTest") || code.Contains("TransparentCutout");
            if (main == null && code.Contains("Simple Glass")) { l.Mix = 1; l.Paint = Paint.Flat((float)tint["r"], (float)tint["g"], (float)tint["b"], (float)tint["a"]); return l; }        // glass of one colour; the reflections of the game are not drawn
            if (main == null) { if (kind.Contains("Projector") || shader != null && code.Contains("ZWrite Off")) return null; l.Paint = Paint.Flat((float)tint["r"], (float)tint["g"], (float)tint["b"], (float)tint["a"]); return l; }
            l.Paint = Paint.From(Bits.Read(main), (float)tint["r"], (float)tint["g"], (float)tint["b"], (float)tint["a"]); l.Paint.Name = main.Name; l.Picture = main.Name; l.First = l.Paint; l.Tint = new[] { (float)tint["r"], (float)tint["g"], (float)tint["b"], (float)tint["a"] }; return l;
        }
        static string Script(Pack.Thing t) { object s; return t.Read().TryGetValue("m_Script", out s) ? s as string ?? (s is byte[] ? Encoding.UTF8.GetString((byte[])s) : "") : ""; }

        /// <summary>Puts the model in this pose, there.</summary>
        public void Set(Pose p, Matrix root)
        {
            var on = new bool[Parent.Length];
            for (int i = 0, o = 0; i < Parent.Length; i++, o += 10)
            {
                float[] l = p.Local; Matrix m = Matrix.Of(l[o], l[o + 1], l[o + 2], l[o + 3], l[o + 4], l[o + 5], l[o + 6], l[o + 7], l[o + 8], l[o + 9]);
                World[i] = Parent[i] < 0 ? m : World[Parent[i]] * m; on[i] = p.On[i] && (Parent[i] < 0 || on[Parent[i]]);
            }
            foreach (Shape s in Shapes) s.Visible = on[s.Node];
            System.Threading.Tasks.Parallel.ForEach(Shapes, s => { if (s.Visible) s.Move(World, root); });
        }
        public int Find(string name) { return Array.FindIndex(Names, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)); }
    }
}
