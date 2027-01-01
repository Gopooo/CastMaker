// Characters made in Blender: the model of a Skylander goes out as a .glb, any .glb comes back, and becomes a character of the game.
// The file made here holds only what the player drew: the moves, the voice and the attacks stay those of the Skylander of the player's own game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string, object>;

namespace BattlecastMaker
{
    static class Turns
    {
        public static Matrix Inverse(this Matrix m)
        {
            double a = m.F * (double)m.K - m.G * (double)m.J, b = m.G * (double)m.I - m.E * (double)m.K, c = m.E * (double)m.J - m.F * (double)m.I, d = m.A * a + m.B * b + m.C * c; if (Math.Abs(d) < 1e-30) return Matrix.One; d = 1 / d;
            var r = new Matrix
            {
                A = (float)(a * d), B = (float)((m.C * (double)m.J - m.B * (double)m.K) * d), C = (float)((m.B * (double)m.G - m.C * (double)m.F) * d),
                E = (float)(b * d), F = (float)((m.A * (double)m.K - m.C * (double)m.I) * d), G = (float)((m.C * (double)m.E - m.A * (double)m.G) * d),
                I = (float)(c * d), J = (float)((m.B * (double)m.I - m.A * (double)m.J) * d), K = (float)((m.A * (double)m.F - m.B * (double)m.E) * d),
            };
            r.D = -(r.A * m.D + r.B * m.H + r.C * m.L); r.H = -(r.E * m.D + r.F * m.H + r.G * m.L); r.L = -(r.I * m.D + r.J * m.H + r.K * m.L); return r;
        }
        /// <summary>Place, turn and size, ten numbers. The size is that of each axis.</summary>
        public static float[] Split(this Matrix m)
        {
            double sx = Math.Sqrt(m.A * (double)m.A + m.E * (double)m.E + m.I * (double)m.I), sy = Math.Sqrt(m.B * (double)m.B + m.F * (double)m.F + m.J * (double)m.J), sz = Math.Sqrt(m.C * (double)m.C + m.G * (double)m.G + m.K * (double)m.K); if (m.Sign < 0) sx = -sx;
            if (Math.Abs(sx) < 1e-12) sx = 1e-12; if (sy < 1e-12) sy = 1e-12; if (sz < 1e-12) sz = 1e-12;
            // the three axes, made square again: a turn cannot hold a slant
            double ax = m.A / sx, ay = m.E / sx, az = m.I / sx, bx = m.B / sy, by = m.F / sy, bz = m.J / sy; double k = ax * bx + ay * by + az * bz; bx -= k * ax; by -= k * ay; bz -= k * az; double l = Math.Sqrt(bx * bx + by * by + bz * bz); if (l < 1e-9) l = 1; bx /= l; by /= l; bz /= l;
            double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx, x, y, z, w, t = ax + by + cz;
            if (t > 0) { double s = Math.Sqrt(t + 1) * 2; w = s / 4; x = (bz - cy) / s; y = (cx - az) / s; z = (ay - bx) / s; }
            else if (ax > by && ax > cz) { double s = Math.Sqrt(1 + ax - by - cz) * 2; w = (bz - cy) / s; x = s / 4; y = (bx + ay) / s; z = (cx + az) / s; }
            else if (by > cz) { double s = Math.Sqrt(1 + by - ax - cz) * 2; w = (cx - az) / s; x = (bx + ay) / s; y = s / 4; z = (cy + bz) / s; }
            else { double s = Math.Sqrt(1 + cz - ax - by) * 2; w = (ay - bx) / s; x = (cx + az) / s; y = (cy + bz) / s; z = s / 4; }
            return new[] { m.D, m.H, m.L, (float)x, (float)y, (float)z, (float)w, (float)sx, (float)sy, (float)sz };
        }
        public static Matrix Of(float[] l, int o = 0) { return Matrix.Of(l[o], l[o + 1], l[o + 2], l[o + 3], l[o + 4], l[o + 5], l[o + 6], l[o + 7], l[o + 8], l[o + 9]); }
        /// <summary>The same place and turn, without its size.</summary>
        public static Matrix Rigid(this Matrix m) { float[] s = m.Split(); return Matrix.Of(s[0], s[1], s[2], s[3], s[4], s[5], s[6], 1, 1, 1); }
        /// <summary>Left hand to right hand, and back: x changes side.</summary>
        public static Matrix Mirror(this Matrix m) { m.B = -m.B; m.C = -m.C; m.D = -m.D; m.E = -m.E; m.I = -m.I; return m; }
        public static Vec Place(this Matrix m, float x, float y, float z) { return new Vec(m.A * x + m.B * y + m.C * z + m.D, m.E * x + m.F * y + m.G * z + m.H, m.I * x + m.J * y + m.K * z + m.L); }
        public static Vec Way(this Matrix m, float x, float y, float z) { return new Vec(m.A * x + m.B * y + m.C * z, m.E * x + m.F * y + m.G * z, m.I * x + m.J * y + m.K * z); }
        /// <summary>Degrees between two turns.</summary>
        public static double Apart(float[] a, float[] b) { double d = Math.Abs(a[3] * (double)b[3] + a[4] * (double)b[4] + a[5] * (double)b[5] + a[6] * (double)b[6]); return Math.Acos(Math.Min(1, d)) * 360 / Math.PI; }
    }

    /// <summary>The skeleton of a character of the game, as Blender sees it: only the bones that hold something, standing as the model was drawn.</summary>
    class Rig
    {
        public Model Body; public List<Shape> Skin = new List<Shape>(), Extra = new List<Shape>();      // Extra: its flames and lights
        public List<int> Joints = new List<int>(); public Dictionary<int, Matrix> Bind = new Dictionary<int, Matrix>();     // from the standing model to the bone
        public Dictionary<int, Matrix> Frame = new Dictionary<int, Matrix>(); public Dictionary<int, string> Name = new Dictionary<int, string>(); public Dictionary<int, int> Up = new Dictionary<int, int>(); public float Tall; public bool Turned;       // Turned: the whole model is seen in a mirror (Tree Rex)
        Matrix flat = Matrix.One; public readonly HashSet<Shape> back = new HashSet<Shape>(); readonly Dictionary<Shape, Matrix[]> move = new Dictionary<Shape, Matrix[]>();

        public static Matrix[] Worlds(Model m, Pose p) { var w = new Matrix[m.Parent.Length]; for (int i = 0; i < w.Length; i++) { Matrix l = Turns.Of(p.Local, i * 10); w[i] = m.Parent[i] < 0 ? l : w[m.Parent[i]] * l; } return w; }
        public string Path(int node) { string p = ""; for (int i = node; Body.Parent[i] >= 0; i = Body.Parent[i]) p = p == "" ? Body.Names[i] : Body.Names[i] + "/" + p; return p; }

        public Rig(Model m)
        {
            Body = m; var pose = new Pose(m.Parent.Length); pose.Copy(m.Rest); Matrix[] stand = Worlds(m, pose); Turned = stand[0].Sign < 0; foreach (Shape s in m.Shapes) if (stand[s.Node].Sign < 0) back.Add(s); Clip idle; if (m.Clips.TryGetValue("Idle", out idle)) idle.Apply(0, pose); var on = new bool[m.Parent.Length]; for (int i = 0; i < on.Length; i++) on[i] = pose.On[i] && (m.Parent[i] < 0 || on[m.Parent[i]]);
            foreach (Shape s in m.Shapes) { if (!on[s.Node] || s.Mesh.Groups.All(g => g.Length == 0)) continue; string n = m.Names[s.Node].ToLowerInvariant(); if (n.Contains("shadow") || n.Contains("blob")) continue; if (s.Parts.Any(p => p.Key.Mix == 0 || p.Key.Mix == 1 && s.Bones != null)) Skin.Add(s); else Extra.Add(s); }
            var heavy = new Dictionary<int, float>();
            foreach (Shape s in Skin.Where(x => x.Bones != null).OrderByDescending(x => x.Mesh.Count))
            {
                var weight = new float[s.Bones.Length]; for (int k = 0; k < s.Weight.Length; k++) weight[s.Touch[k]] += s.Weight[k]; var used = Enumerable.Range(0, s.Bones.Length).Where(b => s.Bones[b] >= 0).ToList(); if (used.Count == 0) continue;
                int shared = used.Where(b => Bind.ContainsKey(s.Bones[b])).OrderByDescending(b => weight[b]).DefaultIfEmpty(-1).First(), any = used.OrderByDescending(b => weight[b]).First(); Matrix to = Matrix.One;
                if (shared >= 0) to = Bind[s.Bones[shared]].Inverse() * s.Rest[shared]; else if (Bind.Count > 0) { int j = heavy.OrderByDescending(h => h.Value).First().Key; to = (stand[j] * Bind[j]).Inverse() * stand[s.Bones[any]] * s.Rest[any]; }
                foreach (int b in used) { if (!Bind.ContainsKey(s.Bones[b])) Bind[s.Bones[b]] = s.Rest[b] * to.Inverse(); float f; heavy.TryGetValue(s.Bones[b], out f); heavy[s.Bones[b]] = f + weight[b]; }
                move[s] = Enumerable.Range(0, s.Bones.Length).Select(b => s.Bones[b] < 0 ? to : Bind[s.Bones[b]].Inverse() * s.Rest[b]).ToArray();
            }
            if (heavy.Count > 0) { int j = heavy.OrderByDescending(h => h.Value).First().Key; flat = stand[j] * Bind[j]; Matrix away = flat.Inverse(); foreach (int k in Bind.Keys.ToList()) Bind[k] = Bind[k] * away; }
            foreach (Shape s in Skin.Where(x => x.Bones == null))
            {
                if (!Bind.ContainsKey(s.Node)) { int a = m.Parent[s.Node]; while (a >= 0 && !Bind.ContainsKey(a)) a = m.Parent[a]; Bind[s.Node] = (a < 0 ? stand[s.Node] : Bind[a].Inverse() * stand[a].Inverse() * stand[s.Node]).Inverse(); }
            }
            // The names must be all different, and short enough for Blender
            Joints = Bind.Keys.OrderBy(k => k).ToList(); var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (int j in Joints) { string n = m.Names[j]; if (n.Length > 55) n = n.Substring(0, 55); string t = n; for (int k = 2; !taken.Add(t); k++) t = n + "_" + k; Name[j] = t; Frame[j] = Bind[j].Inverse().Rigid(); int a = m.Parent[j]; while (a >= 0 && !Bind.ContainsKey(a)) a = m.Parent[a]; Up[j] = a; }
            float low = float.MaxValue, high = float.MinValue; foreach (Shape s in Skin) { float[] p = Points(s); for (int i = 1; i < p.Length; i += 3) { low = Math.Min(low, p[i]); high = Math.Max(high, p[i]); } } Tall = Math.Max(0.01f, high - low);
        }

        /// <summary>The points of a shape, on the standing model.</summary>
        public float[] Points(Shape s, bool ways = false)
        {
            int n = s.Mesh.Count; float[] p = s.Mesh.Channel[ways ? 1 : 0]; if (p == null) return null; int d = s.Mesh.Parts[ways ? 1 : 0]; var o = new float[n * 3]; Matrix[] by; bool soft = move.TryGetValue(s, out by); if (soft) by = by.Select(b => flat * b).ToArray(); Matrix one = soft ? Matrix.One : Bind[s.Node].Inverse();
            for (int v = 0; v < n; v++)
            {
                float x = p[v * d], y = p[v * d + 1], z = p[v * d + 2]; Vec r = new Vec(); if (!soft) r = ways ? one.Way(x, y, z) : one.Place(x, y, z); else for (int k = 0; k < 4; k++) { float w = s.Weight[v * 4 + k]; if (w > 0) r = r + (ways ? by[s.Touch[v * 4 + k]].Way(x, y, z) : by[s.Touch[v * 4 + k]].Place(x, y, z)) * w; }
                if (ways) { float l = (float)Math.Sqrt(r.X * r.X + r.Y * r.Y + r.Z * r.Z); if (l < 1e-9f) l = 1; r = r * (1 / l); } o[v * 3] = r.X; o[v * 3 + 1] = r.Y; o[v * 3 + 2] = r.Z;
            }
            return o;
        }

        /// <summary>The same, as a file can hold them: each bone from the one above it, without slant.</summary>
        public Dictionary<int, Matrix> Seen(Clip c, float t) { var f = Frames(c, t); var o = new Dictionary<int, Matrix>(); foreach (int j in Joints) o[j] = Up[j] < 0 ? Turns.Of(f[j].Split()) : o[Up[j]] * Turns.Of((f[Up[j]].Inverse() * f[j]).Split()); return o; }
        /// <summary>Every bone at this moment of a move, where Blender puts it.</summary>
        public Dictionary<int, Matrix> Frames(Clip c, float t) { var p = new Pose(Body.Parent.Length); p.Copy(Body.Rest); c.Apply(t, p); Matrix[] w = Worlds(Body, p); return Joints.ToDictionary(j => j, j => w[j] * Bind[j] * Frame[j]); }
    }

    /// <summary>The .glb files: the one exchange format that Blender reads and writes without any add-on.</summary>
    static class Glb
    {
        public static readonly string[] Slots = { "Idle", "Attack", "Hit", "HitToIdle", "KnockedOut", "RankUp", "Spell1", "Spell2", "Spell3", "Spell4", "Spell5", "Spell6" };

        public static byte[] Write(Rig rig, string name)
        {
            var bin = new MemoryStream(); var views = new List<object>(); var accessors = new List<object>(); var o = new BinaryWriter(bin);
            Func<byte[], int, int> view = (b, target) => { while (bin.Length % 4 != 0) o.Write((byte)0); var v = new Map { { "buffer", 0 }, { "byteOffset", (int)bin.Length }, { "byteLength", b.Length } }; if (target > 0) v["target"] = target; views.Add(v); o.Write(b); o.Flush(); return views.Count - 1; };
            Func<float[], int, bool, int, int> floats = (f, size, bounds, target) =>
            {
                var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length); var a = new Map { { "bufferView", view(b, target) }, { "componentType", 5126 }, { "count", f.Length / size }, { "type", size == 1 ? "SCALAR" : size == 16 ? "MAT4" : "VEC" + size } };
                if (bounds) { var lo = Enumerable.Range(0, size).Select(k => { float m = float.MaxValue; for (int i = k; i < f.Length; i += size) m = Math.Min(m, f[i]); return m; }).ToArray(); var hi = Enumerable.Range(0, size).Select(k => { float m = float.MinValue; for (int i = k; i < f.Length; i += size) m = Math.Max(m, f[i]); return m; }).ToArray(); a["min"] = lo; a["max"] = hi; } accessors.Add(a); return accessors.Count - 1;
            };
            Func<int[], string, int, int> shorts = (f, type, size) => { var s = f.Select(x => (ushort)x).ToArray(); var b = new byte[s.Length * 2]; Buffer.BlockCopy(s, 0, b, 0, b.Length); accessors.Add(new Map { { "bufferView", view(b, size == 1 ? 34963 : 34962) }, { "componentType", 5123 }, { "count", f.Length / size }, { "type", type } }); return accessors.Count - 1; };

            // The skeleton: node 0 is the whole, then one node for each bone
            var nodes = new List<Map> { new Map { { "name", name } } }; var number = new Dictionary<int, int>(); foreach (int j in rig.Joints) { number[j] = nodes.Count; nodes.Add(new Map { { "name", rig.Name[j] } }); }
            Func<Dictionary<int, Matrix>, int, float[]> local = (all, j) => ((rig.Up[j] < 0 ? all[j] : all[rig.Up[j]].Inverse() * all[j]).Mirror()).Split(); var top = new List<int>();
            foreach (int j in rig.Joints) { float[] l = local(rig.Frame, j); Map n = nodes[number[j]]; n["translation"] = l.Take(3).ToArray(); n["rotation"] = l.Skip(3).Take(4).ToArray(); Map up = nodes[rig.Up[j] < 0 ? 0 : number[rig.Up[j]]]; if (!up.ContainsKey("children")) up["children"] = new List<int>(); ((List<int>)up["children"]).Add(number[j]); }
            var binds = new List<float>(); foreach (int j in rig.Joints) { Matrix m = rig.Frame[j].Inverse().Mirror(); binds.AddRange(new[] { m.A, m.E, m.I, 0, m.B, m.F, m.J, 0, m.C, m.G, m.K, 0, m.D, m.H, m.L, 1 }); }
            var skins = new[] { new Map { { "name", name }, { "skeleton", 0 }, { "joints", rig.Joints.Select(j => number[j]).ToArray() }, { "inverseBindMatrices", floats(binds.ToArray(), 16, false, 0) } } };

            var images = new List<object>(); var materials = new List<object>(); var meshes = new List<object>(); var pictures = new Dictionary<Paint, int>(); var looks = new Dictionary<Look3D, int>(); var order = rig.Joints.Select((j, i) => new { j, i }).ToDictionary(x => x.j, x => x.i); var said = new HashSet<string>();
            foreach (Shape s in rig.Skin)
            {
                float[] p = rig.Points(s), q = rig.Points(s, true); int n = s.Mesh.Count; for (int i = 0; i < p.Length; i += 3) { p[i] = -p[i]; if (q != null) q[i] = -q[i]; }
                int place = floats(p, 3, true, 34962), way = q == null ? -1 : floats(q, 3, false, 34962), joints, weights; var t = new int[n * 4]; var w = new float[n * 4];
                for (int v = 0; v < n; v++) if (s.Bones == null) { t[v * 4] = order[s.Node]; w[v * 4] = 1; } else { float sum = 0; for (int k = 0; k < 4; k++) { int b = s.Bones[s.Touch[v * 4 + k]]; float f = b < 0 ? 0 : s.Weight[v * 4 + k]; if (f <= 0) continue; t[v * 4 + k] = order[b]; w[v * 4 + k] = f; sum += f; } if (sum <= 0) w[v * 4] = 1; else for (int k = 0; k < 4; k++) w[v * 4 + k] /= sum; }
                joints = shorts(t, "VEC4", 4); weights = floats(w, 4, false, 34962); var prims = new List<object>();
                foreach (var part in s.Parts)
                {
                    Look3D l = part.Key; if (part.Value.Length == 0) continue; var g = new int[part.Value.Length]; for (int i = 0; i + 2 < g.Length; i += 3) { int turn = rig.back.Contains(s) ? 1 : 0; g[i] = part.Value[i]; g[i + 1] = part.Value[i + 2 - turn]; g[i + 2] = part.Value[i + 1 + turn]; }
                    float[] uv = s.Mesh.Channel[3]; int du = s.Mesh.Parts[3], map = -1; if (uv != null) { var u = new float[n * 2]; for (int v = 0; v < n; v++) { u[v * 2] = uv[v * du] * l.ScaleU + l.OffU; u[v * 2 + 1] = 1 - (uv[v * du + 1] * l.ScaleV + l.OffV); } map = floats(u, 2, false, 34962); }
                    int look; if (!looks.TryGetValue(l, out look))
                    {
                        Paint.Level z = l.Paint.Levels[0]; int pic; if (!pictures.TryGetValue(l.Paint, out pic)) { images.Add(new Map { { "name", l.Paint.Name == "" ? l.Name : l.Paint.Name }, { "mimeType", "image/png" }, { "bufferView", view(Png(z, l.Mix != 0), 0) } }); pictures[l.Paint] = pic = images.Count - 1; }
                        var m = new Map { { "name", l.Name }, { "pbrMetallicRoughness", new Map { { "baseColorTexture", new Map { { "index", pic } } }, { "metallicFactor", 0f }, { "roughnessFactor", 0.8f } } }, { "doubleSided", l.BothSides } }; if (l.Mix != 0) m["alphaMode"] = "BLEND"; materials.Add(m); looks[l] = look = materials.Count - 1;
                    }
                    var a = new Map { { "POSITION", place }, { "JOINTS_0", joints }, { "WEIGHTS_0", weights } }; if (way >= 0) a["NORMAL"] = way; if (map >= 0) a["TEXCOORD_0"] = map; prims.Add(new Map { { "attributes", a }, { "indices", shorts(g, "SCALAR", 1) }, { "material", look } });
                }
                if (prims.Count == 0) continue; string called = rig.Body.Names[s.Node], c2 = called; for (int k = 2; !said.Add(c2); k++) c2 = called + "_" + k; meshes.Add(new Map { { "name", c2 }, { "primitives", prims } }); nodes.Add(new Map { { "name", c2 }, { "mesh", meshes.Count - 1 }, { "skin", 0 } }); top.Add(nodes.Count - 1);
            }

            var animations = new List<object>();
            foreach (string slot in Slots)
            {
                Clip c; if (!rig.Body.Clips.TryGetValue(slot, out c)) continue; int frames = Math.Max(2, (int)Math.Round(c.Length * 30) + 1); var all = new List<Dictionary<int, Matrix>>(); for (int i = 0; i < frames; i++) all.Add(rig.Frames(c, c.Length * i / (frames - 1)));
                int time = floats(Enumerable.Range(0, frames).Select(i => c.Length * i / (frames - 1)).ToArray(), 1, true, 0); var samplers = new List<object>(); var channels = new List<object>();
                foreach (int j in rig.Joints)
                {
                    float[] still = local(rig.Frame, j); var l = all.Select(a => local(a, j)).ToArray(); for (int i = 1; i < frames; i++) { float d = 0; for (int k = 3; k < 7; k++) d += l[i][k] * l[i - 1][k]; if (d < 0) for (int k = 3; k < 7; k++) l[i][k] = -l[i][k]; }
                    foreach (var x in new[] { new { Path = "translation", From = 0, Size = 3, Least = rig.Tall * 1e-5f }, new { Path = "rotation", From = 3, Size = 4, Least = 1e-5f }, new { Path = "scale", From = 7, Size = 3, Least = 1e-4f } })
                    {
                        Func<float[], float[], bool> same = (a, b) => { float d = 0, e = 0; for (int k = x.From; k < x.From + x.Size; k++) { d = Math.Max(d, Math.Abs(a[k] - b[k])); e = Math.Max(e, Math.Abs(a[k] + b[k])); } return d <= x.Least || x.Size == 4 && e <= x.Least; };
                        if (x.Path == "scale" && l.All(a => same(a, still))) continue;
                        samplers.Add(new Map { { "input", time }, { "interpolation", "LINEAR" }, { "output", floats(l.SelectMany(a => a.Skip(x.From).Take(x.Size)).ToArray(), x.Size, false, 0) } }); channels.Add(new Map { { "sampler", samplers.Count - 1 }, { "target", new Map { { "node", number[j] }, { "path", x.Path } } } });
                    }
                }
                animations.Add(new Map { { "name", slot }, { "samplers", samplers }, { "channels", channels } });
            }

            while (bin.Length % 4 != 0) o.Write((byte)0); o.Flush(); top.Insert(0, 0);
            var root = new Map { { "asset", new Map { { "version", "2.0" }, { "generator", "CastMaker" } } }, { "scene", 0 }, { "scenes", new[] { new Map { { "nodes", top } } } }, { "nodes", nodes }, { "skins", skins }, { "meshes", meshes }, { "materials", materials }, { "textures", images.Select((x, i) => new Map { { "source", i } }).ToArray() }, { "images", images }, { "accessors", accessors }, { "bufferViews", views }, { "buffers", new[] { new Map { { "byteLength", (int)bin.Length } } } } }; if (animations.Count > 0) root["animations"] = animations;
            byte[] text = Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = 1 << 29, RecursionLimit = 100 }.Serialize(root)); int pad = (4 - text.Length % 4) % 4; var file = new MemoryStream(); var f2 = new BinaryWriter(file);
            f2.Write(0x46546C67); f2.Write(2); f2.Write((int)(12 + 8 + text.Length + pad + 8 + bin.Length)); f2.Write(text.Length + pad); f2.Write(0x4E4F534A); f2.Write(text); for (int i = 0; i < pad; i++) f2.Write((byte)32); f2.Write((int)bin.Length); f2.Write(0x004E4942); f2.Write(bin.ToArray()); f2.Flush(); return file.ToArray();
        }

        static byte[] Png(Paint.Level l, bool clear)
        {
            using (var b = new Bitmap(l.W, l.H, PixelFormat.Format32bppArgb)) { BitmapData d = b.LockBits(new Rectangle(0, 0, l.W, l.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); for (int y = 0; y < l.H; y++) { var row = new int[l.W]; for (int x = 0; x < l.W; x++) row[x] = clear ? l.Data[(l.H - 1 - y) * l.W + x] : l.Data[(l.H - 1 - y) * l.W + x] | unchecked((int)0xff000000); System.Runtime.InteropServices.Marshal.Copy(row, 0, d.Scan0 + y * d.Stride, l.W); } b.UnlockBits(d); return Maker.Png(b); }
        }
    }

    /// <summary>What is in a .glb, with x turned to the side of the game.</summary>
    class Scene3D
    {
        public class Node { public string Name; public int Up = -1, Mesh = -1, Skin = -1; public float[] Local = { 0, 0, 0, 0, 0, 0, 1, 1, 1, 1 }; }
        public class Skeleton { public int[] Joints; public Matrix[] Bind; }
        public class Piece { public string Name; public int Material = -1, Count; public float[] Place, Way, Uv, Weight; public int[] Touch, Triangles; }
        public class Look { public string Name = "Material"; public float[] Tint = { 1, 1, 1, 1 }; public int Picture = -1, Relief = -1; public string Alpha = "OPAQUE"; public bool BothSides; }
        public class Track { public int Node, From, Size; public float[] Time, Value; public string Kind; }
        public class Move { public string Name; public float Length; public List<Track> Tracks = new List<Track>(); }
        public List<Node> Nodes = new List<Node>(); public List<Skeleton> Skins = new List<Skeleton>(); public List<List<Piece>> Meshes = new List<List<Piece>>(); public List<Look> Looks = new List<Look>(); public List<byte[]> Pictures = new List<byte[]>(); public List<string> PictureNames = new List<string>(); public List<Move> Moves = new List<Move>();

        static int I(Map m, string k, int no = -1) { object v; return m.TryGetValue(k, out v) ? Convert.ToInt32(v) : no; }
        static string S(Map m, string k, string no = "") { object v; return m.TryGetValue(k, out v) ? Convert.ToString(v) : no; }
        static Map M(Map m, string k) { object v; return m != null && m.TryGetValue(k, out v) ? v as Map : null; }
        static List<Map> L(Map m, string k) { object v; return m != null && m.TryGetValue(k, out v) && v is ArrayList ? ((ArrayList)v).Cast<Map>().ToList() : new List<Map>(); }
        static float[] F(Map m, string k) { object v; return m != null && m.TryGetValue(k, out v) && v is ArrayList ? ((ArrayList)v).Cast<object>().Select(x => Convert.ToSingle(x, CultureInfo.InvariantCulture)).ToArray() : null; }

        public static Scene3D Read(byte[] b)
        {
            if (b.Length < 20 || BitConverter.ToInt32(b, 0) != 0x46546C67) throw new InvalidDataException("This is not a .glb file. In Blender: File, Export, glTF 2.0, and choose the format \"glTF Binary (.glb)\".");
            Map g = null; int start = -1, end = 0; for (int p = 12; p + 8 <= b.Length; ) { int l = BitConverter.ToInt32(b, p), kind = BitConverter.ToInt32(b, p + 4); if (l < 0 || p + 8 + (long)l > b.Length) break; if (kind == 0x4E4F534A) g = new JavaScriptSerializer { MaxJsonLength = 1 << 29, RecursionLimit = 200 }.Deserialize<Map>(Encoding.UTF8.GetString(b, p + 8, l)); else if (kind == 0x004E4942 && start < 0) { start = p + 8; end = start + l; } p += 8 + l; }
            if (g == null || start < 0) throw new InvalidDataException("This .glb is damaged."); var r = new Scene3D(); object need; if (g.TryGetValue("extensionsRequired", out need) && need is ArrayList) foreach (string x in ((ArrayList)need).Cast<string>()) if (x.Contains("draco") || x.Contains("meshopt") || x.Contains("quantization")) throw new InvalidDataException("This .glb is compressed. In the export window of Blender, turn off Compression.");
            List<Map> views = L(g, "bufferViews"), accessors = L(g, "accessors");
            Func<int, byte[]> chunk = v => { Map m = views[v]; int o = start + I(m, "byteOffset", 0), n = I(m, "byteLength", 0); if (o < 0 || n < 0 || o + (long)n > end) throw new InvalidDataException("This .glb is damaged."); var c = new byte[n]; Buffer.BlockCopy(b, o, c, 0, n); return c; };
            Func<int, float[]> read = a =>
            {
                Map m = accessors[a]; int count = I(m, "count", 0), type = I(m, "componentType", 0), size = new Dictionary<string, int> { { "SCALAR", 1 }, { "VEC2", 2 }, { "VEC3", 3 }, { "VEC4", 4 }, { "MAT4", 16 } }[S(m, "type")], one = type == 5120 || type == 5121 ? 1 : type == 5122 || type == 5123 ? 2 : 4; bool part = m.ContainsKey("normalized") && Convert.ToBoolean(m["normalized"]); var o = new float[(long)count * size]; if (M(m, "sparse") != null) throw new InvalidDataException("This .glb is written in a way that is not known here. Export it from Blender."); if (I(m, "bufferView") < 0) return o;
                Map v = views[I(m, "bufferView")]; int at = start + I(v, "byteOffset", 0) + I(m, "byteOffset", 0), step = I(v, "byteStride", one * size); if (at + (long)step * Math.Max(0, count - 1) + one * size > end) throw new InvalidDataException("This .glb is damaged.");
                for (int i = 0; i < count; i++) for (int k = 0; k < size; k++) { int p = at + i * step + k * one; float f = type == 5126 ? BitConverter.ToSingle(b, p) : type == 5125 ? BitConverter.ToUInt32(b, p) : type == 5123 ? BitConverter.ToUInt16(b, p) : type == 5122 ? BitConverter.ToInt16(b, p) : type == 5121 ? (float)b[p] : (sbyte)b[p]; if (part) f = type == 5123 ? f / 65535 : type == 5121 ? f / 255 : type == 5122 ? Math.Max(-1, f / 32767) : type == 5120 ? Math.Max(-1, f / 127) : f; o[i * size + k] = f; }
                return o;
            };
            Func<int, int[]> whole = a => { Map m = accessors[a]; if (I(m, "componentType") != 5125) return read(a).Select(f => (int)f).ToArray(); int count = I(m, "count", 0); Map v = views[I(m, "bufferView")]; int at = start + I(v, "byteOffset", 0) + I(m, "byteOffset", 0); if (at + 4L * count > end) throw new InvalidDataException("This .glb is damaged."); return Enumerable.Range(0, count).Select(i => (int)BitConverter.ToUInt32(b, at + 4 * i)).ToArray(); };

            List<Map> nodes = L(g, "nodes"); foreach (Map n in nodes)
            {
                var x = new Node { Name = S(n, "name"), Mesh = I(n, "mesh"), Skin = I(n, "skin") }; float[] m = F(n, "matrix"), t = F(n, "translation"), q = F(n, "rotation"), s = F(n, "scale");
                if (m != null) x.Local = new Matrix { A = m[0], E = m[1], I = m[2], B = m[4], F = m[5], J = m[6], C = m[8], G = m[9], K = m[10], D = m[12], H = m[13], L = m[14] }.Mirror().Split(); else { if (t != null) { x.Local[0] = -t[0]; x.Local[1] = t[1]; x.Local[2] = t[2]; } if (q != null) { x.Local[3] = q[0]; x.Local[4] = -q[1]; x.Local[5] = -q[2]; x.Local[6] = q[3]; } if (s != null) for (int k = 0; k < 3; k++) x.Local[7 + k] = s[k]; } r.Nodes.Add(x);
            }
            for (int i = 0; i < nodes.Count; i++) { float[] c = F(nodes[i], "children"); if (c != null) foreach (float k in c) r.Nodes[(int)k].Up = i; }
            foreach (Map s in L(g, "skins")) { var k = new Skeleton { Joints = F(s, "joints").Select(f => (int)f).ToArray() }; int a = I(s, "inverseBindMatrices"); float[] m = a < 0 ? null : read(a); k.Bind = k.Joints.Select((j, i) => m == null ? Matrix.One : new Matrix { A = m[i * 16], E = m[i * 16 + 1], I = m[i * 16 + 2], B = m[i * 16 + 4], F = m[i * 16 + 5], J = m[i * 16 + 6], C = m[i * 16 + 8], G = m[i * 16 + 9], K = m[i * 16 + 10], D = m[i * 16 + 12], H = m[i * 16 + 13], L = m[i * 16 + 14] }.Mirror()).ToArray(); r.Skins.Add(k); }
            foreach (Map m in L(g, "meshes"))
            {
                var all = new List<Piece>(); r.Meshes.Add(all);
                foreach (Map p in L(m, "primitives"))
                {
                    if (I(p, "mode", 4) != 4) continue; Map a = M(p, "attributes"); if (a == null || I(a, "POSITION") < 0) continue; var x = new Piece { Name = S(m, "name", "Mesh"), Material = I(p, "material"), Place = read(I(a, "POSITION")) }; x.Count = x.Place.Length / 3; if (x.Count == 0) continue; if (I(a, "NORMAL") >= 0) x.Way = read(I(a, "NORMAL"));
                    Map lk = x.Material >= 0 ? L(g, "materials")[x.Material] : null; Map tx = M(M(lk, "pbrMetallicRoughness"), "baseColorTexture"); int set = tx == null ? 0 : I(tx, "texCoord", 0); if (I(a, "TEXCOORD_" + set) >= 0) { x.Uv = read(I(a, "TEXCOORD_" + set)); Map tt = M(M(tx, "extensions"), "KHR_texture_transform"); float[] of = F(tt, "offset") ?? new float[2], sc = F(tt, "scale") ?? new[] { 1f, 1f }; float ro = tt != null && tt.ContainsKey("rotation") ? Convert.ToSingle(tt["rotation"]) : 0, co = (float)Math.Cos(ro), si = (float)Math.Sin(ro); for (int i = 0; i < x.Count; i++) { float u = x.Uv[i * 2] * sc[0], w = x.Uv[i * 2 + 1] * sc[1]; x.Uv[i * 2] = co * u + si * w + of[0]; x.Uv[i * 2 + 1] = 1 - (-si * u + co * w + of[1]); } }
                    for (int i = 0; i < x.Place.Length; i += 3) { x.Place[i] = -x.Place[i]; if (x.Way != null) x.Way[i] = -x.Way[i]; } int[] tr = I(p, "indices") >= 0 ? whole(I(p, "indices")) : Enumerable.Range(0, x.Count).ToArray(); x.Triangles = new int[tr.Length / 3 * 3]; for (int i = 0; i + 2 < tr.Length; i += 3) { x.Triangles[i] = tr[i]; x.Triangles[i + 1] = tr[i + 2]; x.Triangles[i + 2] = tr[i + 1]; } if (x.Triangles.Any(t => t < 0 || t >= x.Count)) throw new InvalidDataException("This .glb is damaged.");
                    if (I(a, "JOINTS_0") >= 0 && I(a, "WEIGHTS_0") >= 0)
                    {
                        var sets = new List<KeyValuePair<float[], float[]>>(); for (int k = 0; I(a, "JOINTS_" + k) >= 0 && I(a, "WEIGHTS_" + k) >= 0; k++) sets.Add(new KeyValuePair<float[], float[]>(read(I(a, "JOINTS_" + k)), read(I(a, "WEIGHTS_" + k)))); x.Weight = new float[x.Count * 4]; x.Touch = new int[x.Count * 4];
                        for (int v = 0; v < x.Count; v++) { var best = sets.SelectMany(q => Enumerable.Range(v * 4, 4).Select(k => new KeyValuePair<int, float>((int)q.Key[k], q.Value[k]))).Where(q => q.Value > 0).GroupBy(q => q.Key).Select(q => new KeyValuePair<int, float>(q.Key, q.Sum(k => k.Value))).OrderByDescending(q => q.Value).Take(4).ToArray(); float sum = best.Sum(q => q.Value); for (int k = 0; k < best.Length; k++) { x.Touch[v * 4 + k] = best[k].Key; x.Weight[v * 4 + k] = best[k].Value / sum; } }
                    }
                    all.Add(x);
                }
            }
            List<Map> textures = L(g, "textures"), images = L(g, "images"); foreach (Map i in images) { if (I(i, "bufferView") < 0) throw new InvalidDataException("A picture is missing from this .glb."); r.Pictures.Add(chunk(I(i, "bufferView"))); r.PictureNames.Add(S(i, "name", "picture")); }
            Func<Map, int> picture = t => { if (t == null || I(t, "index") < 0) return -1; Map q = textures[I(t, "index")]; int n = I(q, "source"); if (n < 0) n = I(M(M(q, "extensions"), "EXT_texture_webp") ?? new Map(), "source"); return n; };
            foreach (Map m in L(g, "materials")) { Map p = M(m, "pbrMetallicRoughness"); r.Looks.Add(new Look { Name = S(m, "name", "Material"), Tint = F(p, "baseColorFactor") ?? new[] { 1f, 1f, 1f, 1f }, Picture = picture(M(p, "baseColorTexture")), Relief = picture(M(m, "normalTexture")), Alpha = S(m, "alphaMode", "OPAQUE"), BothSides = m.ContainsKey("doubleSided") && Convert.ToBoolean(m["doubleSided"]) }); }
            foreach (Map a in L(g, "animations"))
            {
                var move = new Move { Name = S(a, "name") }; List<Map> samplers = L(a, "samplers"); foreach (Map c in L(a, "channels"))
                {
                    Map to = M(c, "target"), s = samplers[I(c, "sampler")]; string path = S(to, "path"); if (I(to, "node") < 0 || path == "weights") continue; var t = new Track { Node = I(to, "node"), From = path == "translation" ? 0 : path == "rotation" ? 3 : 7, Size = path == "rotation" ? 4 : 3, Kind = S(s, "interpolation", "LINEAR"), Time = read(I(s, "input")), Value = read(I(s, "output")) }; if (t.Time.Length == 0) continue;
                    if (t.Kind == "CUBICSPLINE") { int z = t.Size; var v = new float[t.Time.Length * z]; for (int i = 0; i < t.Time.Length; i++) Array.Copy(t.Value, (i * 3 + 1) * z, v, i * z, z); t.Value = v; t.Kind = "LINEAR"; }
                    for (int i = 0; i < t.Value.Length; i += t.Size) if (t.From == 0) t.Value[i] = -t.Value[i]; else if (t.From == 3) { t.Value[i + 1] = -t.Value[i + 1]; t.Value[i + 2] = -t.Value[i + 2]; } move.Tracks.Add(t); move.Length = Math.Max(move.Length, t.Time[t.Time.Length - 1]);
                }
                if (move.Tracks.Count > 0) { float first = move.Tracks.Min(t => t.Time[0]); if (first > 0) { foreach (float[] t in move.Tracks.Select(t => t.Time).Distinct()) for (int i = 0; i < t.Length; i++) t[i] -= first; move.Length -= first; } move.Length = Math.Max(0.02f, move.Length); r.Moves.Add(move); }
            }
            return r;
        }

        /// <summary>Every node, at this moment of a move, or at rest.</summary>
        public Matrix[] Worlds(Move m = null, float t = 0) { float[][] l = Locals(m, t); var w = new Matrix[Nodes.Count]; var done = new bool[w.Length]; Action<int> go = null; go = i => { if (done[i]) return; done[i] = true; Matrix x = Turns.Of(l[i]); if (Nodes[i].Up >= 0) { go(Nodes[i].Up); x = w[Nodes[i].Up] * x; } w[i] = x; }; for (int i = 0; i < w.Length; i++) go(i); return w; }
        public float[][] Locals(Move m, float t)
        {
            var l = Nodes.Select(n => (float[])n.Local.Clone()).ToArray(); if (m == null) return l;
            foreach (Track k in m.Tracks)
            {
                int a = Array.BinarySearch(k.Time, t); if (a < 0) a = Math.Max(0, ~a - 1); int b = Math.Min(k.Time.Length - 1, a + 1); float u = b == a || k.Time[b] <= k.Time[a] || k.Kind == "STEP" ? 0 : Math.Max(0, Math.Min(1, (t - k.Time[a]) / (k.Time[b] - k.Time[a]))), d = 0; if (k.Size == 4) for (int i = 0; i < 4; i++) d += k.Value[a * 4 + i] * k.Value[b * 4 + i];
                for (int i = 0; i < k.Size; i++) { float x = k.Value[a * k.Size + i], y = k.Value[b * k.Size + i]; if (d < 0) y = -y; l[k.Node][k.From + i] = x + (y - x) * u; }
            }
            return l;
        }
    }
}
