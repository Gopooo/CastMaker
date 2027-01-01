// From a scene of Blender to a character: which bones hold the points, which moves are the player's own, and the file that the game reads.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace BattlecastMaker
{
    /// <summary>A character made in Blender, ready to be written. Code/characters.dll reads the same file in the game.</summary>
    class Hero3D
    {
        public class Bone { public int Node; public string Path; public Matrix Bind; }                      // Node: of its own skeleton, -1 when Path is a bone of the game
        public class Cloth { public string Name; public int Picture = -1, Relief = -1; public bool Clear; }
        public class Part { public int Cloth; public float[] Place, Way, Side, Uv, Weight; public int[] Touch, Triangles; public int Count { get { return Place.Length / 3; } } }
        public class Lane { public int Node; public string Path; public int Mask; public float[] Data; }     // Data: for each image, place (1), turn (2), size (4), those of the mask
        public class Move { public string Slot; public float Length; public int Frames; public List<Lane> Lanes = new List<Lane>(); }
        public class Tie { public string Path; public int Node; public float[] Turn; }                       // a bone of the game that follows one of ours, for the effects tied to it

        public string Id = "", File = ""; public bool Own, NoFlames; public List<string> Remove = new List<string>(), Flames = new List<string>(), Names = new List<string>(); public List<int> Up = new List<int>(); public List<float[]> Local = new List<float[]>();
        public List<Bone> Bones = new List<Bone>(); public List<Cloth> Cloths = new List<Cloth>(); public List<byte[]> Pictures = new List<byte[]>(); public List<Part> Parts = new List<Part>(); public List<Move> Moves = new List<Move>(); public List<Tie> Ties = new List<Tie>();
        public readonly List<string> Notes = new List<string>(); public float Grow = 1; public int Triangles { get { return Parts.Sum(p => p.Triangles.Length / 3); } }

        // --- From Blender --------------------------------------------------------------------------------------------------------

        public static Hero3D From(Scene3D s, Rig rig, bool own = false)
        {
            var h = new Hero3D(); var used = Enumerable.Range(0, s.Nodes.Count).Where(i => s.Nodes[i].Mesh >= 0 && s.Meshes[s.Nodes[i].Mesh].Count > 0).ToList(); if (used.Count == 0) throw new InvalidDataException("There is no model in this .glb.");
            Matrix[] rest = s.Worlds(); var jointOf = new Dictionary<int, KeyValuePair<Scene3D.Skeleton, int>>(); foreach (var k in s.Skins) for (int i = 0; i < k.Joints.Length; i++) if (!jointOf.ContainsKey(k.Joints[i])) jointOf[k.Joints[i]] = new KeyValuePair<Scene3D.Skeleton, int>(k, i);
            // Where a bone stands in the model at rest, and what the whole skeleton was moved by
            Func<int, Matrix> bind = n => jointOf[n].Key.Bind[jointOf[n].Value];
            var game = rig.Joints.ToDictionary(j => rig.Name[j], j => j, StringComparer.OrdinalIgnoreCase); var pairs = new Dictionary<int, int>(); foreach (int n in jointOf.Keys) { int j; if (game.TryGetValue(s.Nodes[n].Name, out j) && !pairs.ContainsValue(j)) pairs[n] = j; }

            // Which bones hold something
            var holds = new HashSet<int>(); foreach (int n in used) { Scene3D.Skeleton k = s.Nodes[n].Skin < 0 ? null : s.Skins[s.Nodes[n].Skin]; foreach (var p in s.Meshes[s.Nodes[n].Mesh]) if (k != null && p.Weight != null) for (int i = 0; i < p.Weight.Length; i++) if (p.Weight[i] > 0 && p.Touch[i] < k.Joints.Length) holds.Add(k.Joints[p.Touch[i]]); }
            int same = holds.Count(n => pairs.ContainsKey(n)); Matrix fit = Matrix.One; double off = 0; bool match = !own && holds.Count > 0 && same * 10 >= holds.Count * 6;
            if (match)
            {
                var a = pairs.Select(p => { Matrix m = bind(p.Key).Inverse(); return new Vec(m.D, m.H, m.L); }).ToList(); var b = pairs.Select(p => { Matrix m = rig.Frame[p.Value]; return new Vec(m.D, m.H, m.L); }).ToList(); fit = Fit(a, b); off = Math.Sqrt(a.Select((v, i) => { Vec d = fit.Place(v.X, v.Y, v.Z) - b[i]; return (double)d.Dot(d); }).Average()) / rig.Tall;
                if (off > 0.02) { match = false; h.Notes.Add("The bones were moved in Blender: the character keeps your skeleton, with the moves that are in your file."); }
            }
            h.Own = !match; if (h.Own) h.Free(s, rig, used, rest, jointOf, pairs); else h.Worn(s, rig, used, rest, jointOf, pairs, bind, fit);
            h.Dress(s); if (match && rig.Turned) foreach (Part p in h.Parts) p.Triangles = Other(p.Triangles); foreach (Shape x in rig.Skin) { string p = rig.Path(x.Node); if (!h.Remove.Contains(p)) h.Remove.Add(p); } foreach (Shape x in rig.Extra) { string p = rig.Path(x.Node); if (!h.Flames.Contains(p)) h.Flames.Add(p); }
            if (h.Triangles > 40000) h.Notes.Add("It has " + h.Triangles.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " triangles. The Skylanders of the game have around " + (rig.Skin.Sum(x => x.Parts.Sum(p => p.Value.Length / 3)) / 1000 * 1000).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + ": a phone may slow down."); return h;
        }

        /// <summary>The best turn, size and place that bring these points on those.</summary>
        static Matrix Fit(List<Vec> a, List<Vec> b)
        {
            int n = a.Count; if (n < 3) return Matrix.One; Vec ma = a.Aggregate((x, y) => x + y) * (1f / n), mb = b.Aggregate((x, y) => x + y) * (1f / n); var s = new double[3, 3]; double la = 0, lb = 0;
            for (int i = 0; i < n; i++) { Vec p = a[i] - ma, q = b[i] - mb; double[] u = { p.X, p.Y, p.Z }, v = { q.X, q.Y, q.Z }; for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) s[j, k] += u[j] * v[k]; la += p.Dot(p); lb += q.Dot(q); } if (la < 1e-12) return Matrix.One;
            double[,] m = { { s[0, 0] + s[1, 1] + s[2, 2], s[1, 2] - s[2, 1], s[2, 0] - s[0, 2], s[0, 1] - s[1, 0] }, { 0, s[0, 0] - s[1, 1] - s[2, 2], s[0, 1] + s[1, 0], s[2, 0] + s[0, 2] }, { 0, 0, -s[0, 0] + s[1, 1] - s[2, 2], s[1, 2] + s[2, 1] }, { 0, 0, 0, -s[0, 0] - s[1, 1] + s[2, 2] } }; for (int i = 0; i < 4; i++) for (int j = 0; j < i; j++) m[i, j] = m[j, i];
            double add = Math.Sqrt(la * lb) + 1e-9; for (int i = 0; i < 4; i++) m[i, i] += add; double[] w = { 1, 0.01, 0.02, 0.03 }; for (int t = 0; t < 2000; t++) { var x = new double[4]; double l = 0; for (int i = 0; i < 4; i++) { for (int j = 0; j < 4; j++) x[i] += m[i, j] * w[j]; l += x[i] * x[i]; } l = Math.Sqrt(l); double d = 0; for (int i = 0; i < 4; i++) { x[i] /= l; d += Math.Abs(x[i] - w[i]); } w = x; if (d < 1e-13) break; }
            float z = (float)Math.Sqrt(lb / la); if (Math.Abs(z - 1) < 0.002f) z = 1; Matrix r = Matrix.Of(0, 0, 0, (float)w[1], (float)w[2], (float)w[3], (float)w[0], z, z, z); Vec c = mb - r.Way(ma.X, ma.Y, ma.Z); r.D = c.X; r.H = c.Y; r.L = c.Z; return r;
        }

        // The model holds on the skeleton of the game: every move of the game works
        void Worn(Scene3D s, Rig rig, List<int> used, Matrix[] rest, Dictionary<int, KeyValuePair<Scene3D.Skeleton, int>> jointOf, Dictionary<int, int> pairs, Func<int, Matrix> bind, Matrix fit)
        {
            var number = new Dictionary<int, int>(); var lost = new SortedDictionary<string, string>(); int main = rig.Joints.OrderByDescending(j => rig.Joints.Count(k => { int a = k; while (a >= 0 && a != j) a = rig.Up[a]; return a == j; })).First();
            Func<int, int> bone = j => { int b; if (!number.TryGetValue(j, out b)) { number[j] = b = Bones.Count; Bones.Add(new Bone { Node = -1, Path = rig.Path(j), Bind = rig.Bind[j] }); } return b; };
            Func<int, int> known = n => { int a = n, j; while (a >= 0) { if (pairs.TryGetValue(a, out j)) return j; a = s.Nodes[a].Up; } return -1; };
            foreach (int n in used)
            {
                Scene3D.Node x = s.Nodes[n]; Scene3D.Skeleton k = x.Skin < 0 ? null : s.Skins[x.Skin];
                foreach (var p in s.Meshes[x.Mesh])
                {
                    if (k != null && p.Weight != null)
                    {
                        var to = new Dictionary<int, int>(); Func<int, int> map = i => { int b; if (to.TryGetValue(i, out b)) return b; int j = i < k.Joints.Length ? known(k.Joints[i]) : -1; if (j < 0) j = main; if (i < k.Joints.Length && !pairs.ContainsKey(k.Joints[i])) lost[s.Nodes[k.Joints[i]].Name] = rig.Name[j]; return to[i] = bone(j); };
                        Put(p, v => fit, v => { int b = 0; float sum = 0; for (int i = 0; i < 4; i++) sum += p.Weight[v * 4 + i]; return sum <= 0 ? new[] { new KeyValuePair<int, float>(bone(main), 1) } : Enumerable.Range(v * 4, 4).Where(i => p.Weight[i] > 0).Select(i => new KeyValuePair<int, float>(map(p.Touch[i]), p.Weight[i])).GroupBy(q => q.Key).Select(q => new KeyValuePair<int, float>(q.Key, q.Sum(r => r.Value))).Skip(b).ToArray(); }); continue;
                    }
                    // An object without weights: tied to a bone in Blender, or alone in the scene
                    int a = x.Up; while (a >= 0 && !jointOf.ContainsKey(a)) a = s.Nodes[a].Up; int on = a < 0 ? main : known(a); if (on < 0) on = main; Matrix at; if (a >= 0) at = fit * bind(a).Inverse() * rest[a].Inverse() * rest[n]; else { int any = jointOf.Keys.First(); at = fit * (rest[any] * bind(any)).Inverse() * rest[n]; Notes.Add("\"" + p.Name + "\" is tied to no bone: it follows " + rig.Name[main] + "."); } int one = bone(on); Put(p, v => at, v => new[] { new KeyValuePair<int, float>(one, 1) });
                }
            }
            if (lost.Count > 0) Notes.Add("Bones that the game does not have were replaced by the one above them: " + string.Join(", ", lost.Take(4).Select(q => q.Key + " by " + q.Value).ToArray()) + (lost.Count > 4 ? "..." : "") + ".");

            // The moves that were changed in Blender
            int frozen = 0; Matrix back = fit.Inverse(); foreach (string slot in Glb.Slots)
            {
                Scene3D.Move m = Find(s, slot); Clip c; if (m == null) continue; bool has = rig.Body.Clips.TryGetValue(slot, out c); int frames = Images(m); var all = new List<Dictionary<int, Matrix>>(); double turn = 0, far = 0; int count = 0; var list = pairs.ToList();
                for (int f = 0; f < frames; f++)
                {
                    Matrix[] w = s.Worlds(m, m.Length * f / (frames - 1)); var now = new Dictionary<int, Matrix>(); Matrix whole = (rest[list[0].Key] * bind(list[0].Key)).Inverse(); foreach (var q in list) now[q.Value] = fit * whole * w[q.Key] * bind(q.Key) * back; all.Add(now); if (!has) continue;
                    // Blender writes 24 images a second, the game has 30: the same move is looked for a little before and after
                    var olds = Enumerable.Range(-2, 5).Select(k => rig.Seen(c, Math.Max(0, Math.Min(c.Length, m.Length * f / (frames - 1) + k / 48f)))).ToArray(); // a bone that the game squashes, or hides by making it tiny, and those under it: Blender cannot say it the same way, they tell nothing
                    var squashed = new HashSet<int>(); var raw = rig.Frames(c, Math.Min(c.Length, m.Length * f / (frames - 1))); foreach (int j in rig.Joints) { float[] z = raw[j].Split(); float lo = Math.Min(Math.Abs(z[7]), Math.Min(z[8], z[9])), hi = Math.Max(Math.Abs(z[7]), Math.Max(z[8], z[9])); if (hi > lo * 1.08f || hi < 0.05f || rig.Up[j] >= 0 && squashed.Contains(rig.Up[j])) squashed.Add(j); }
                    foreach (var q in list)
                    {
                        if (squashed.Contains(q.Value)) continue; float[] x = (now[q.Value] * rig.Frame[q.Value]).Split(); double d = 9e9, e = 9e9, slack = 0, slack2 = 0; float[] middle = olds[2][q.Value].Split(); Func<float[], float[], double> apart = (y, z) => Math.Sqrt((y[0] - z[0]) * (y[0] - z[0]) + (y[1] - z[1]) * (y[1] - z[1]) + (y[2] - z[2]) * (y[2] - z[2])) / rig.Tall;
                        foreach (var old in olds) { float[] y = old[q.Value].Split(); d = Math.Min(d, apart(x, y)); e = Math.Min(e, Turns.Apart(x, y)); slack = Math.Max(slack, apart(middle, y)); slack2 = Math.Max(slack2, Turns.Apart(middle, y)); } if (e > 8 + slack2) turn++; if (d > 0.03 + slack) far++; count++;
                    }
                }
                if (Spy != null) Spy(slot + " " + m.Length + " " + (has ? c.Length : 0) + " turn " + turn / count + " far " + far / count);
                if (has && turn < count * 0.01 && far < count * 0.01 && Math.Abs(m.Length - c.Length) < 0.15 + c.Length * 0.05) continue;       // the move of the game
                // Rest Position left on in Blender: every move comes back without moving
                if (has && frames > 4 && all.All(q => q.All(b2 => { Matrix f0 = all[0][b2.Key], f1 = b2.Value; return Math.Abs(f0.A - f1.A) + Math.Abs(f0.F - f1.F) + Math.Abs(f0.K - f1.K) + Math.Abs(f0.B - f1.B) + Math.Abs(f0.C - f1.C) + Math.Abs(f0.G - f1.G) < 0.003f && Math.Abs(f0.D - f1.D) + Math.Abs(f0.H - f1.H) + Math.Abs(f0.L - f1.L) < rig.Tall * 0.003f; }))) { frozen++; continue; }
                // back to the bones of the game: each one against the one above it
                var v = new Move { Slot = slot, Length = m.Length, Frames = frames }; Model b = rig.Body; var lanes = rig.Joints.Where(j => pairs.ContainsValue(j)).ToDictionary(j => j, j => new float[frames * 10]);
                for (int f = 0; f < frames; f++)
                {
                    var p = new Pose(b.Parent.Length); p.Copy(b.Rest); if (has) c.Apply(c.Length * f / (frames - 1), p); var w = new Matrix[b.Parent.Length];
                    for (int i = 0; i < w.Length; i++) { Matrix up = b.Parent[i] < 0 ? Matrix.One : w[b.Parent[i]]; float[] lane; if (!lanes.TryGetValue(i, out lane)) { w[i] = up * Turns.Of(p.Local, i * 10); continue; } w[i] = all[f][i] * rig.Bind[i].Inverse(); float[] l = (up.Inverse() * w[i]).Split(); Array.Copy(l, 0, lane, f * 10, 10); w[i] = up * Turns.Of(l); }
                }
                foreach (var lane in lanes) v.Lanes.Add(Pack3(-1, rig.Path(lane.Key), lane.Value, frames)); Moves.Add(v);
            }
            if (frozen > 0) Notes.Add(frozen + (frozen == 1 ? " move does" : " moves do") + " not move in your file: those of the game are used. In Blender, the skeleton was left on Rest Position.");
        }

        // The model has a skeleton of its own: it moves with the moves of its file, at the pace of those of the game
        void Free(Scene3D s, Rig rig, List<int> used, Matrix[] rest, Dictionary<int, KeyValuePair<Scene3D.Skeleton, int>> jointOf, Dictionary<int, int> pairs)
        {
            var keep = new HashSet<int>(); Action<int> need = n => { for (int a = n; a >= 0 && keep.Add(a); a = s.Nodes[a].Up) { } }; foreach (int n in used) if (s.Nodes[n].Skin < 0 || s.Meshes[s.Nodes[n].Mesh].Any(p => p.Weight == null)) need(n); foreach (int n in jointOf.Keys) need(n);
            var sockets = Enumerable.Range(0, s.Nodes.Count).Where(n => s.Nodes[n].Mesh < 0 && !jointOf.ContainsKey(n) && Array.IndexOf(rig.Body.Names, s.Nodes[n].Name) > 0).ToList(); foreach (int n in sockets) need(n);
            var number = new Dictionary<int, int>(); Action<int> add = null; add = n => { if (number.ContainsKey(n)) return; int up = s.Nodes[n].Up; if (up >= 0) add(up); number[n] = Names.Count; Names.Add(s.Nodes[n].Name); Up.Add(up < 0 ? -1 : number[up]); Local.Add((float[])s.Nodes[n].Local.Clone()); }; foreach (int n in keep.OrderBy(k => k)) add(n);
            var bones = new Dictionary<int, int>(); Func<int, Matrix, int> bone = (n, m) => { int b; if (!bones.TryGetValue(n, out b)) { bones[n] = b = Bones.Count; Bones.Add(new Bone { Node = number[n], Bind = m }); } return b; };
            foreach (int n in used)
            {
                Scene3D.Skeleton k = s.Nodes[n].Skin < 0 ? null : s.Skins[s.Nodes[n].Skin]; foreach (var p in s.Meshes[s.Nodes[n].Mesh])
                    if (k == null || p.Weight == null) { int one = Bones.Count; Bones.Add(new Bone { Node = number[n], Bind = Matrix.One }); Put(p, v => Matrix.One, v => new[] { new KeyValuePair<int, float>(one, 1) }); }
                    else
                    {
                        // The same bone can be tied in two ways by two skins: then the points are brought to the first one
                        var to = k.Joints.Select((j, i) => bone(j, k.Bind[i])).ToArray(); var by = k.Joints.Select((j, i) => Bones[to[i]].Bind.Inverse() * k.Bind[i]).ToArray(); int root = 0;
                        Put(p, v => by[Math.Min(by.Length - 1, p.Touch[v * 4])], v => { var w = Enumerable.Range(v * 4, 4).Where(i => p.Weight[i] > 0 && p.Touch[i] < to.Length).Select(i => new KeyValuePair<int, float>(to[p.Touch[i]], p.Weight[i])).ToArray(); return w.Length == 0 ? new[] { new KeyValuePair<int, float>(to[root], 1) } : w; });
                    }
            }
            // Not tied to the skeleton, and on nothing that moves
            var lively = new HashSet<int>(s.Moves.SelectMany(m => m.Tracks.Select(t => t.Node))); if (s.Skins.Count + lively.Count > 0 && used.All(n => { if (s.Nodes[n].Skin >= 0 && s.Meshes[s.Nodes[n].Mesh].Any(p => p.Weight != null)) return false; for (int a = n; a >= 0; a = s.Nodes[a].Up) if (lively.Contains(a)) return false; return true; })) Notes.Add("Your model is not tied to the bones: it will stand still. Open the GUIDE, step 5.");
            var missing = new List<string>(); foreach (string slot in Glb.Slots)
            {
                Scene3D.Move m = Find(s, slot); if (m == null && slot == "Idle" && s.Moves.Count == 1 && !Glb.Slots.Any(x => Find(s, x) != null)) m = s.Moves[0]; if (m == null) { if (rig.Body.Clips.ContainsKey(slot)) missing.Add(slot); continue; }
                int frames = Images(m); var v = new Move { Slot = slot, Length = m.Length, Frames = frames }; var lanes = m.Tracks.Select(t => t.Node).Distinct().Where(number.ContainsKey).ToDictionary(n => n, n => new float[frames * 10]);
                for (int f = 0; f < frames; f++) { float[][] l = s.Locals(m, m.Length * f / (frames - 1)); foreach (var n in lanes) Array.Copy(l[n.Key], 0, n.Value, f * 10, 10); } foreach (var n in lanes) v.Lanes.Add(Pack3(number[n.Key], "", n.Value, frames, s.Nodes[n.Key].Local)); Moves.Add(v);
            }
            if (Moves.Count == 0) Notes.Add("It has its own skeleton and no move with a name of the game: it will stand still. The names are Idle, Attack, Hit, HitToIdle, KnockedOut, RankUp, Spell1 to Spell6."); else if (missing.Count > 0) Notes.Add("Moves that your file does not have, replaced by Idle: " + string.Join(", ", missing.ToArray()) + ".");
            // What the game ties to its own bones follows ours when the names are the same
            Matrix[] stand = Rig.Worlds(rig.Body, rig.Body.Rest); foreach (var p in pairs) { Matrix mine = jointOf[p.Key].Key.Bind[jointOf[p.Key].Value].Inverse().Rigid(), theirs = rig.Bind[p.Value].Inverse().Rigid(); Ties.Add(new Tie { Path = rig.Path(p.Value), Node = number[p.Key], Turn = (mine.Inverse() * theirs).Split().Skip(3).Take(4).ToArray() }); }
            foreach (int n in sockets) Ties.Add(new Tie { Path = rig.Path(Array.IndexOf(rig.Body.Names, s.Nodes[n].Name)), Node = number[n], Turn = new float[] { 0, 0, 0, 1 } }); Ties.Sort((a, b) => a.Path.Split('/').Length.CompareTo(b.Path.Split('/').Length));
        }

        // The images that Blender wrote, or 30 a second when it only wrote a few
        static int Images(Scene3D.Move m) { int most = m.Tracks.Max(t => t.Time.Length); return Math.Max(2, Math.Min(3000, most - 1 >= m.Length * 20 ? most : (int)Math.Round(m.Length * 30) + 1)); }

        /// <summary>The move of this name. Blender adds the name of the object behind: "Idle_Spyro", "Idle.001".</summary>
        static Scene3D.Move Find(Scene3D s, string slot)
        {
            Func<string, string> bare = n => new string(n.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant(); string want = bare(slot); Func<string, int> fits = n => { string b = n.Split('|').Last(); string t = b.Split('_', '.', ' ')[0]; if (bare(b) == want) return 3; if (bare(t) == want) return 2; return bare(b).StartsWith(want) && !Glb.Slots.Any(x => x.Length > slot.Length && bare(b).StartsWith(bare(x))) ? 1 : 0; };
            return s.Moves.Select(m => new { m, f = fits(m.Name) }).Where(x => x.f > 0).OrderByDescending(x => x.f).Select(x => x.m).FirstOrDefault();
        }

        // Only what changes is kept
        internal static Action<string> Spy; static Lane Pack3(int node, string path, float[] all, int frames, float[] rest = null)
        {
            for (int f = 1; f < frames; f++) { float d = 0; for (int k = 3; k < 7; k++) d += all[f * 10 + k] * all[f * 10 - 10 + k]; if (d < 0) for (int k = 3; k < 7; k++) all[f * 10 + k] = -all[f * 10 + k]; }
            var l = new Lane { Node = node, Path = path }; int[] from = { 0, 3, 7 }, size = { 3, 4, 3 }; for (int g = 0; g < 3; g++) { bool still = rest != null; for (int f = 0; f < frames && still; f++) for (int k = from[g]; k < from[g] + size[g]; k++) if (Math.Abs(all[f * 10 + k] - rest[k]) > 1e-5f) still = false; if (!still) l.Mask |= 1 << g; }
            var o = new List<float>(); for (int f = 0; f < frames; f++) for (int g = 0; g < 3; g++) if ((l.Mask & 1 << g) != 0) for (int k = 0; k < size[g]; k++) o.Add(all[f * 10 + from[g] + k]); l.Data = o.ToArray(); return l;
        }

        // Points of one material together, 65000 at most in one part
        void Put(Scene3D.Piece p, Func<int, Matrix> at, Func<int, KeyValuePair<int, float>[]> hold)
        {
            for (int t = 0; t < p.Triangles.Length; )
            {
                var number = new Dictionary<int, int>(); var tri = new List<int>(); while (t < p.Triangles.Length && number.Count < 64990) { for (int k = 0; k < 3; k++) { int v = p.Triangles[t + k], n; if (!number.TryGetValue(v, out n)) number[v] = n = number.Count; tri.Add(n); } t += 3; }
                int c = number.Count; var o = new Part { Cloth = p.Material, Place = new float[c * 3], Way = new float[c * 3], Uv = new float[c * 2], Weight = new float[c * 4], Touch = new int[c * 4], Triangles = tri.ToArray() };
                foreach (var q in number) { int v = q.Key, i = q.Value; Matrix m = at(v); Vec a = m.Place(p.Place[v * 3], p.Place[v * 3 + 1], p.Place[v * 3 + 2]); o.Place[i * 3] = a.X; o.Place[i * 3 + 1] = a.Y; o.Place[i * 3 + 2] = a.Z; if (p.Way != null) { Vec w = Unit(m.Way(p.Way[v * 3], p.Way[v * 3 + 1], p.Way[v * 3 + 2])); o.Way[i * 3] = w.X; o.Way[i * 3 + 1] = w.Y; o.Way[i * 3 + 2] = w.Z; } if (p.Uv != null) { o.Uv[i * 2] = p.Uv[v * 2]; o.Uv[i * 2 + 1] = p.Uv[v * 2 + 1]; } KeyValuePair<int, float>[] h = hold(v).OrderByDescending(x => x.Value).Take(4).ToArray(); float sum = h.Sum(x => x.Value); for (int k = 0; k < h.Length; k++) { o.Touch[i * 4 + k] = h[k].Key; o.Weight[i * 4 + k] = h[k].Value / sum; } }
                if (p.Way == null) Smooth(o); Parts.Add(o);
            }
        }
        static Vec Unit(Vec v) { float l = v.Length; return l < 1e-9f ? new Vec(0, 1, 0) : v * (1 / l); }
        static Vec At(float[] f, int i) { return new Vec(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); }
        static void Smooth(Part o) { var n = new Vec[o.Count]; for (int i = 0; i < o.Triangles.Length; i += 3) { int a = o.Triangles[i], b = o.Triangles[i + 1], c = o.Triangles[i + 2]; Vec w = (At(o.Place, b) - At(o.Place, a)).Cross(At(o.Place, c) - At(o.Place, a)); n[a] = n[a] + w; n[b] = n[b] + w; n[c] = n[c] + w; } for (int i = 0; i < n.Length; i++) { Vec u = Unit(n[i]); o.Way[i * 3] = u.X; o.Way[i * 3 + 1] = u.Y; o.Way[i * 3 + 2] = u.Z; } }

        // Materials, pictures, and the direction of the relief on each point
        void Dress(Scene3D s)
        {
            var pictures = new Dictionary<string, int>(); var cloths = new Dictionary<int, int>(); foreach (Part p in Parts.ToArray())
            {
                int c; if (!cloths.TryGetValue(p.Cloth, out c)) { Scene3D.Look l = p.Cloth < 0 ? new Scene3D.Look { Tint = new[] { 0.8f, 0.8f, 0.8f, 1f } } : s.Looks[p.Cloth]; cloths[p.Cloth] = c = Cloths.Count; Cloths.Add(new Cloth { Name = l.Name, Clear = l.Alpha != "OPAQUE", Picture = Picture(s, l.Picture, l.Tint, l.Alpha, pictures), Relief = l.Relief < 0 ? -1 : Picture(s, l.Relief, new[] { 1f, 1f, 1f, 1f }, "OPAQUE", pictures) }); }
                bool both = p.Cloth >= 0 && s.Looks[p.Cloth].BothSides; p.Cloth = c; if (both && p.Count <= 32000) Twice(p); Sides(p);
            }
        }
        static int[] Other(int[] t) { var o = new int[t.Length]; for (int i = 0; i < t.Length; i += 3) { o[i] = t[i]; o[i + 1] = t[i + 2]; o[i + 2] = t[i + 1]; } return o; }
        // The game hides the back of a surface: it is drawn a second time, turned
        static void Twice(Part p)
        {
            int n = p.Count; Func<float[], float[]> two = f => f.Concat(f).ToArray(); p.Place = two(p.Place); p.Uv = two(p.Uv); p.Weight = two(p.Weight); p.Touch = p.Touch.Concat(p.Touch).ToArray(); p.Way = p.Way.Concat(p.Way.Select(f => -f)).ToArray(); int[] t = p.Triangles; var o = new int[t.Length]; for (int i = 0; i < t.Length; i += 3) { o[i] = t[i] + n; o[i + 1] = t[i + 2] + n; o[i + 2] = t[i + 1] + n; } p.Triangles = t.Concat(o).ToArray();
        }
        static void Sides(Part p)
        {
            var u = new Vec[p.Count]; var v = new Vec[p.Count]; for (int i = 0; i < p.Triangles.Length; i += 3)
            {
                int a = p.Triangles[i], b = p.Triangles[i + 1], c = p.Triangles[i + 2]; Vec e = At(p.Place, b) - At(p.Place, a), f = At(p.Place, c) - At(p.Place, a); float x1 = p.Uv[b * 2] - p.Uv[a * 2], y1 = p.Uv[b * 2 + 1] - p.Uv[a * 2 + 1], x2 = p.Uv[c * 2] - p.Uv[a * 2], y2 = p.Uv[c * 2 + 1] - p.Uv[a * 2 + 1], d = x1 * y2 - x2 * y1; if (Math.Abs(d) < 1e-12f) continue; d = 1 / d;
                Vec s = (e * y2 - f * y1) * d, t = (f * x1 - e * x2) * d; foreach (int k in new[] { a, b, c }) { u[k] = u[k] + s; v[k] = v[k] + t; }
            }
            p.Side = new float[p.Count * 4]; for (int i = 0; i < p.Count; i++) { Vec n = At(p.Way, i), t = u[i] - n * n.Dot(u[i]); if (t.Length < 1e-9f) t = Math.Abs(n.Y) < 0.9f ? n.Cross(new Vec(0, 1, 0)) : n.Cross(new Vec(1, 0, 0)); t = Unit(t); p.Side[i * 4] = t.X; p.Side[i * 4 + 1] = t.Y; p.Side[i * 4 + 2] = t.Z; p.Side[i * 4 + 3] = n.Cross(t).Dot(v[i]) < 0 ? -1 : 1; }
        }
        int Picture(Scene3D s, int n, float[] tint, string alpha, Dictionary<string, int> done)
        {
            Func<float, float> show = f => (float)Math.Pow(Math.Max(0, Math.Min(1, f)), 1 / 2.2); float[] by = { show(tint[0]), show(tint[1]), show(tint[2]), alpha == "OPAQUE" ? 1 : tint[3] }; string key = n + "|" + alpha + "|" + string.Join(",", by.Select(f => f.ToString("0.000")).ToArray()); int at; if (done.TryGetValue(key, out at)) return at; byte[] b;
            if (n < 0) using (var p = new Bitmap(8, 8)) { using (Graphics g = Graphics.FromImage(p)) g.Clear(Color.FromArgb((int)(by[3] * 255), (int)(by[0] * 255), (int)(by[1] * 255), (int)(by[2] * 255))); b = Maker.Png(p); }
            else
            {
                b = s.Pictures[n]; bool png = b.Length > 8 && b[0] == 0x89 && b[1] == 'P', jpg = b.Length > 3 && b[0] == 0xff && b[1] == 0xd8; if (!png && !jpg) throw new InvalidDataException("The picture \"" + s.PictureNames[n] + "\" is not a .png or a .jpg. In the export window of Blender, Material, Images: Automatic.");
                // Colour of the material on the picture. A solid one has no transparency: what the file says there would change its light in the game.
                bool dyed = by.Any(f => Math.Abs(f - 1) > 0.004f); if (dyed || png && alpha == "OPAQUE" && (b.Length > 25 && (b[25] & 4) != 0 || b[25] == 3)) using (var m = new MemoryStream(b)) using (var p = new Bitmap(m)) { byte[] r = Skins.Raw(p); bool clear = false; for (int i = 0; i < r.Length; i += 4) { if (alpha == "OPAQUE") { clear |= r[i + 3] != 255; r[i + 3] = 255; } if (dyed) { r[i] = (byte)(r[i] * by[2] + 0.5f); r[i + 1] = (byte)(r[i + 1] * by[1] + 0.5f); r[i + 2] = (byte)(r[i + 2] * by[0] + 0.5f); r[i + 3] = (byte)(r[i + 3] * by[3] + 0.5f); } } if (dyed || clear) using (var o = new Bitmap(p.Width, p.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb)) { var d = o.LockBits(new Rectangle(0, 0, o.Width, o.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, o.PixelFormat); for (int y = 0; y < o.Height; y++) System.Runtime.InteropServices.Marshal.Copy(r, y * o.Width * 4, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), o.Width * 4); o.UnlockBits(d); b = Maker.Png(o); } }
            }
            Pictures.Add(b); return done[key] = Pictures.Count - 1;
        }

        // --- The file --------------------------------------------------------------------------------------------------------------

        public byte[] Write()
        {
            var m = new MemoryStream(); var o = new BinaryWriter(m); Action<string> text = s => { byte[] b = Encoding.UTF8.GetBytes(s); o.Write(b.Length); o.Write(b); }; Action<float[]> many = f => { foreach (float x in f) o.Write(x); }; Action<Matrix> grid = x => many(new[] { x.A, x.B, x.C, x.D, x.E, x.F, x.G, x.H, x.I, x.J, x.K, x.L }); Action<List<string>> texts = l => { o.Write(l.Count); foreach (string s in l) text(s); };
            o.Write(Encoding.ASCII.GetBytes("BC3D")); o.Write(1); text(Id); text(File); o.Write((Own ? 1 : 0) | (NoFlames ? 2 : 0)); o.Write(Grow); texts(Remove); texts(Flames);
            o.Write(Names.Count); for (int i = 0; i < Names.Count; i++) { text(Names[i]); o.Write(Up[i]); many(Local[i]); } o.Write(Bones.Count); foreach (Bone b in Bones) { o.Write(b.Node); text(b.Path ?? ""); grid(b.Bind); }
            o.Write(Pictures.Count); foreach (byte[] p in Pictures) { o.Write(p.Length); o.Write(p); } o.Write(Cloths.Count); foreach (Cloth c in Cloths) { text(c.Name); o.Write(c.Clear ? 1 : 0); o.Write(c.Picture); o.Write(c.Relief); }
            o.Write(Parts.Count); foreach (Part p in Parts) { o.Write(p.Cloth); o.Write(p.Count); many(p.Place); many(p.Way); many(p.Side); many(p.Uv); many(p.Weight); foreach (int t in p.Touch) o.Write((ushort)t); o.Write(p.Triangles.Length); foreach (int t in p.Triangles) o.Write((ushort)t); }
            o.Write(Moves.Count); foreach (Move v in Moves) { text(v.Slot); o.Write(v.Length); o.Write(v.Frames); o.Write(v.Lanes.Count); foreach (Lane l in v.Lanes) { o.Write(l.Node); text(l.Path); o.Write(l.Mask); o.Write(l.Data.Length); many(l.Data); } }
            o.Write(Ties.Count); foreach (Tie t in Ties) { text(t.Path); o.Write(t.Node); many(t.Turn); } o.Flush(); return m.ToArray();
        }

        public static Hero3D Read(byte[] b)
        {
            var i = new BinaryReader(new MemoryStream(b)); Func<string> text = () => Encoding.UTF8.GetString(i.ReadBytes(i.ReadInt32())); Func<int, float[]> many = n => { var f = new float[n]; for (int k = 0; k < n; k++) f[k] = i.ReadSingle(); return f; }; Func<Matrix> grid = () => { float[] f = many(12); return new Matrix { A = f[0], B = f[1], C = f[2], D = f[3], E = f[4], F = f[5], G = f[6], H = f[7], I = f[8], J = f[9], K = f[10], L = f[11] }; }; Func<List<string>> texts = () => { int n = i.ReadInt32(); var l = new List<string>(); while (n-- > 0) l.Add(text()); return l; };
            if (Encoding.ASCII.GetString(i.ReadBytes(4)) != "BC3D" || i.ReadInt32() != 1) throw new InvalidDataException("This character comes from a newer version."); var h = new Hero3D { Id = text(), File = text() }; int flags = i.ReadInt32(); h.Own = (flags & 1) != 0; h.NoFlames = (flags & 2) != 0; h.Grow = i.ReadSingle(); h.Remove = texts(); h.Flames = texts();
            for (int n = i.ReadInt32(); n > 0; n--) { h.Names.Add(text()); h.Up.Add(i.ReadInt32()); h.Local.Add(many(10)); } for (int n = i.ReadInt32(); n > 0; n--) h.Bones.Add(new Bone { Node = i.ReadInt32(), Path = text(), Bind = grid() }); for (int n = i.ReadInt32(); n > 0; n--) h.Pictures.Add(i.ReadBytes(i.ReadInt32())); for (int n = i.ReadInt32(); n > 0; n--) h.Cloths.Add(new Cloth { Name = text(), Clear = i.ReadInt32() != 0, Picture = i.ReadInt32(), Relief = i.ReadInt32() });
            for (int n = i.ReadInt32(); n > 0; n--) { var p = new Part { Cloth = i.ReadInt32() }; int c = i.ReadInt32(); p.Place = many(c * 3); p.Way = many(c * 3); p.Side = many(c * 4); p.Uv = many(c * 2); p.Weight = many(c * 4); p.Touch = new int[c * 4]; for (int k = 0; k < c * 4; k++) p.Touch[k] = i.ReadUInt16(); p.Triangles = new int[i.ReadInt32()]; for (int k = 0; k < p.Triangles.Length; k++) p.Triangles[k] = i.ReadUInt16(); h.Parts.Add(p); }
            for (int n = i.ReadInt32(); n > 0; n--) { var v = new Move { Slot = text(), Length = i.ReadSingle(), Frames = i.ReadInt32() }; for (int k = i.ReadInt32(); k > 0; k--) { var l = new Lane { Node = i.ReadInt32(), Path = text(), Mask = i.ReadInt32() }; l.Data = many(i.ReadInt32()); v.Lanes.Add(l); } h.Moves.Add(v); } for (int n = i.ReadInt32(); n > 0; n--) h.Ties.Add(new Tie { Path = text(), Node = i.ReadInt32(), Turn = many(4) }); return h;
        }

        // --- To see it here ----------------------------------------------------------------------------------------------------------

        /// <summary>The character as the game will show it, moved by the same moves. rig: of the Skylander it takes its moves from.</summary>
        public Model Show(Rig rig)
        {
            Model b = rig.Body; var m = new Model(); var paths = new Dictionary<string, int>(); for (int i = 0; i < b.Names.Length; i++) { string p = rig.Path(i); if (!paths.ContainsKey(p)) paths[p] = i; }
            if (!Own) { m.Names = b.Names; m.Parent = b.Parent; m.Rest = b.Rest; foreach (var c in b.Clips) m.Clips[c.Key] = c.Value; }
            else { m.Names = new[] { "" }.Concat(Names).ToArray(); m.Parent = new[] { -1 }.Concat(Up.Select(u => u + 1)).ToArray(); m.Rest = new Pose(m.Names.Length); for (int i = 0; i < m.Names.Length; i++) m.Rest.On[i] = true; new[] { 0, 0, 0, 0, 0, 0, 1, Grow, Grow, Grow }.CopyTo(m.Rest.Local, 0); for (int i = 0; i < Local.Count; i++) Local[i].CopyTo(m.Rest.Local, i * 10 + 10); }
            m.World = new Matrix[m.Parent.Length]; Clip idle = null;
            foreach (Move v in Moves) { Clip old; b.Clips.TryGetValue(v.Slot, out old); m.Clips[v.Slot] = Clip.Of(v.Slot, v.Length, v.Frames, v.Lanes.Select(l => new Clip.Lane { Node = l.Node >= 0 ? l.Node + 1 : paths[l.Path], Mask = l.Mask, Data = l.Data }).ToArray(), Own ? null : old); } if (Own && m.Clips.TryGetValue("Idle", out idle)) foreach (string s in Glb.Slots) if (!m.Clips.ContainsKey(s) && b.Clips.ContainsKey(s)) m.Clips[s] = idle;
            var paints = Pictures.Select(p => { using (var s = new MemoryStream(p)) using (var g = new Bitmap(s)) return Paint.From(Skins.ToBits(g)); }).ToArray(); var looks = Cloths.Select(c => new Look3D { Name = c.Name, Paint = paints[c.Picture], Mix = c.Clear ? 1 : 0 }).ToArray(); int[] at = Bones.Select(x => x.Node >= 0 ? x.Node + 1 : paths[x.Path]).ToArray(); Matrix[] bind = Bones.Select(x => x.Bind).ToArray(); var shapes = new List<Shape>();
            foreach (Part p in Parts) { int[] tri = !Own && rig.Turned ? Other(p.Triangles) : p.Triangles; var s = new Solid { Count = p.Count, Triangles = tri, Groups = new[] { tri } }; s.Channel[0] = p.Place; s.Parts[0] = 3; s.Channel[1] = p.Way; s.Parts[1] = 3; s.Channel[3] = p.Uv; s.Parts[3] = 2; var h = new Shape { Mesh = s, Node = 0, Bones = at, Rest = bind, Weight = p.Weight, Touch = p.Touch }; h.Parts.Add(new KeyValuePair<Look3D, int[]>(looks[p.Cloth], tri)); shapes.Add(h); }
            if (!Own) shapes.AddRange(b.Shapes.Where(x => !rig.Skin.Contains(x) && (!NoFlames || !rig.Extra.Contains(x)))); m.Shapes = shapes.ToArray(); return m;
        }
    }
}
