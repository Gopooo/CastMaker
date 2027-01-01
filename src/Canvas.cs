// A small 3D drawing engine, only with the processor: the same picture on every PC, whatever the graphics card.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;

namespace BattlecastMaker
{
    class Eye
    {
        public float X, Y, Z, Yaw, Pitch, Wide = 40;         // degrees; Yaw 0 looks toward +z
        public float FX, FY, FZ, RX, RY, RZ, UX, UY, UZ;
        public void Ready()
        {
            double y = Yaw * Math.PI / 180, p = Pitch * Math.PI / 180; FX = (float)(Math.Sin(y) * Math.Cos(p)); FY = (float)Math.Sin(p); FZ = (float)(Math.Cos(y) * Math.Cos(p));
            RX = (float)Math.Cos(y); RY = 0; RZ = (float)-Math.Sin(y); UX = FY * RZ - FZ * RY; UY = FZ * RX - FX * RZ; UZ = FX * RY - FY * RX;
        }
        public void Orbit(float cx, float cy, float cz, float far) { Ready(); X = cx - FX * far; Y = cy - FY * far; Z = cz - FZ * far; }
    }

    unsafe class Canvas
    {
        struct Face
        {
            public float Low, High;                                                  // lines
            public float A0, B0, C0, A1, B1, C1, A2, B2, C2, X0, X1;                 // the three sides, then the columns
            public float W, Wx, Wy, U, Ux, Uy, V, Vx, Vy, S, Sx, Sy, T, Tx, Ty;      // 1/distance, picture, light, shine: at 0,0 and per pixel
            public Paint.Level Paint; public int Mix, R, G, B, A; public bool Cut;           // R G B A: the ink, 256 is white
        }

        int[] color = new int[0]; float[] depth = new float[0]; Face[] faces = new Face[4096]; protected int count;
        /// <summary>Fine 2: twice as many points, for soft edges. Part 2: half of the size, for the heaviest effects on a slow PC.</summary>
        public int W, H, Fine = 1, Part = 1; float zoom, midX, midY; protected Eye eye; public Bitmap Image; public int Triangles { get { return count; } }

        protected void Aim(int w, int h, Eye e) { eye = e; W = w; H = h; midX = W / 2f; midY = H / 2f; zoom = (float)(midY / Math.Tan(e.Wide * Math.PI / 360)); }

        public virtual void Begin(int w, int h, Eye e, int top, int bottom)
        {
            e.Ready(); eye = e; w = Math.Max(16, w); h = Math.Max(16, h);
            if (Image == null || Image.Width != w || Image.Height != h) { if (Image != null) Image.Dispose(); Image = new Bitmap(w, h, PixelFormat.Format32bppRgb); }
            W = w * Fine; H = h * Fine; midX = W / 2f; midY = H / 2f; zoom = (float)(midY / Math.Tan(e.Wide * Math.PI / 360)); count = 0;
            if (color.Length < W * H) { color = new int[W * H]; depth = new float[W * H]; }
            Parallel.For(0, H, y =>
            {
                int k = y * 256 / H, c = 0; for (int s = 0; s < 24; s += 8) c |= ((top >> s & 255) * (256 - k) + (bottom >> s & 255) * k >> 8) << s;
                for (int i = y * W, end = i + W; i < end; i++) { color[i] = c; depth[i] = 0; }
            });
        }

        float[] sx = new float[0], sy, sw, su, sv, sl, ss; const float Near = 0.3f;

        public bool Project(float x, float y, float z, out PointF p)
        {
            x -= eye.X; y -= eye.Y; z -= eye.Z; float d = x * eye.FX + y * eye.FY + z * eye.FZ; p = PointF.Empty; if (d < Near) return false;
            p = new PointF((midX + (x * eye.RX + y * eye.RY + z * eye.RZ) / d * zoom) / Fine * Part, (midY - (x * eye.UX + y * eye.UY + z * eye.UZ) / d * zoom) / Fine * Part); return true;
        }

        public void Draw(Model m, double time) { foreach (int pass in new[] { 0, 1 }) foreach (Shape s in m.Shapes) if (s.Visible) Draw(s, pass, time); }

        /// <summary>open: what stands closer than this, above the ground, is left out so that it does not hide the fight.
        /// pass 0: the solid parts. 1: the see-through ones, drawn after everything solid.</summary>
        public virtual void Draw(Shape s, int pass, double time, float open = 0)
        {
            bool any = false; foreach (var p in s.Parts) any |= (p.Key.Mix == 0 ? 0 : 1) == pass; if (!any) return;
            int n = s.Mesh.Count; Room(n); if (s.Clear < 1) Dip(new Ink { R = 1, G = 1, B = 1, A = s.Clear });
            float[] p0 = s.Place, no = s.Normal, uv = s.Mesh.Channel[3]; int du = s.Mesh.Parts[3];
            for (int i = 0, o = 0; i < n; i++, o += 3)
            {
                float x = p0[o] - eye.X, y = p0[o + 1] - eye.Y, z = p0[o + 2] - eye.Z, nx = no[o], ny = no[o + 1], nz = no[o + 2];
                sx[i] = x * eye.RX + y * eye.RY + z * eye.RZ; sy[i] = x * eye.UX + y * eye.UY + z * eye.UZ; sw[i] = x * eye.FX + y * eye.FY + z * eye.FZ;
                // the light: from the sky, from the ground, and a lamp behind the shoulder of the viewer
                float lamp = nx * -0.32f + ny * 0.72f + nz * -0.62f; if (lamp < 0) lamp = 0;
                sl[i] = 0.62f + 0.20f * ny + 0.52f * lamp;
                float far = (float)Math.Sqrt(x * x + y * y + z * z), face = far > 0 ? -(x * nx + y * ny + z * nz) / far : 1, rim = 1 - Math.Max(0, face); ss[i] = rim * rim * rim * 26 + lamp * lamp * lamp * lamp * 14;
            }
            foreach (var part in s.Parts)
            {
                Look3D l = part.Key; if ((l.Mix == 0 ? 0 : 1) != pass) continue;
                float ou = (float)((l.OffU + l.SpeedU * time) % 1), ov = (float)((l.OffV + l.SpeedV * time) % 1);
                for (int i = 0; i < n; i++) { su[i] = uv == null ? 0 : uv[i * du] * l.ScaleU + ou; sv[i] = uv == null ? 0 : uv[i * du + 1] * l.ScaleV + ov; }
                int[] t = part.Value;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; if (open > 0 && sw[a] < open && sw[b] < open && sw[c] < open && (p0[a * 3 + 1] > 0.6f || p0[b * 3 + 1] > 0.6f || p0[c * 3 + 1] > 0.6f)) continue;
                    Add(a, b, c, l, s.Mirror);
                }
            }
            if (s.Clear < 1) Dip(Ink.White);
        }

        int inkR = 256, inkG = 256, inkB = 256, inkA = 256;
        void Dip(Ink i) { Func<float, int> q = v => (int)(Math.Max(0, Math.Min(4, v)) * 256); inkR = q(i.R); inkG = q(i.G); inkB = q(i.B); inkA = q(i.A); }
        void Room(int n) { if (sx.Length < n) { sx = new float[n]; sy = new float[n]; sw = new float[n]; su = new float[n]; sv = new float[n]; sl = new float[n]; ss = new float[n]; } }
        void Set(int i, Vec v, float u, float w) { float x = v.X - eye.X, y = v.Y - eye.Y, z = v.Z - eye.Z; sx[i] = x * eye.RX + y * eye.RY + z * eye.RZ; sy[i] = x * eye.UX + y * eye.UY + z * eye.UZ; sw[i] = x * eye.FX + y * eye.FY + z * eye.FZ; su[i] = u; sv[i] = w; sl[i] = 1; ss[i] = 0; }

        /// <summary>A flat piece: a particle, or a part of a trail. held: the picture stops at its edges.</summary>
        public virtual void Quad(Vec a, Vec b, Vec c, Vec d, float u0, float v0, float u1, float v1, Look3D l, Ink ink, bool held)
        {
            Room(4); float eu = (u1 - u0) * 0.004f, ev = (v1 - v0) * 0.004f; if (held) { u0 += eu; u1 -= eu; v0 += ev; v1 -= ev; }
            Set(0, a, u0 * l.ScaleU + l.OffU, v0 * l.ScaleV + l.OffV); Set(1, b, u1 * l.ScaleU + l.OffU, v0 * l.ScaleV + l.OffV); Set(2, c, u1 * l.ScaleU + l.OffU, v1 * l.ScaleV + l.OffV); Set(3, d, u0 * l.ScaleU + l.OffU, v1 * l.ScaleV + l.OffV);
            Dip(ink); flat = true; Add(0, 1, 2, l, false); Add(0, 2, 3, l, false); flat = false; Dip(Ink.White);
        }
        bool flat;

        /// <summary>A particle that is a small object.</summary>
        public virtual void Mesh(Solid m, Vec at, Turn way, float size, Look3D l, Ink ink)
        {
            Room(m.Count); float[] p = m.Channel[0], no = m.Channel[1], uv = m.Channel[3]; int dp = m.Parts[0], dn = m.Parts[1], du = m.Parts[3];
            for (int i = 0; i < m.Count; i++)
            {
                Set(i, at + way * new Vec(p[i * dp] * size, p[i * dp + 1] * size, p[i * dp + 2] * size), uv == null ? 0 : uv[i * du] * l.ScaleU + l.OffU, uv == null ? 0 : uv[i * du + 1] * l.ScaleV + l.OffV);
                if (no != null && l.Lit) { Vec n = way * new Vec(no[i * dn], no[i * dn + 1], no[i * dn + 2]); float lamp = Math.Max(0, n.X * -0.32f + n.Y * 0.72f + n.Z * -0.62f); sl[i] = 0.62f + 0.2f * n.Y + 0.52f * lamp; }
            }
            Dip(ink); foreach (int[] t in m.Groups) for (int i = 0; i + 2 < t.Length; i += 3) Add(t[i], t[i + 1], t[i + 2], l, false); Dip(Ink.White);
        }

        struct Corner { public float X, Y, W, U, V, S, T; }
        Corner Get(int i) { return new Corner { X = sx[i], Y = sy[i], W = sw[i], U = su[i], V = sv[i], S = sl[i], T = ss[i] }; }
        static Corner Between(Corner a, Corner b) { float k = (Near - a.W) / (b.W - a.W); return new Corner { X = a.X + (b.X - a.X) * k, Y = a.Y + (b.Y - a.Y) * k, W = Near, U = a.U + (b.U - a.U) * k, V = a.V + (b.V - a.V) * k, S = a.S + (b.S - a.S) * k, T = a.T + (b.T - a.T) * k }; }

        void Add(int i, int j, int k, Look3D l, bool mirror)
        {
            int behind = (sw[i] < Near ? 1 : 0) + (sw[j] < Near ? 1 : 0) + (sw[k] < Near ? 1 : 0); if (behind == 3) return;
            Corner a = Get(i), b = Get(j), c = Get(k);
            if (behind == 0) { Add(a, b, c, l, mirror); return; }
            while (behind == 1 ? a.W >= Near : a.W < Near) { Corner t = a; a = b; b = c; c = t; }
            if (behind == 2) { Add(a, Between(a, b), Between(a, c), l, mirror); return; }
            Corner p = Between(a, b), q = Between(a, c); Add(p, b, c, l, mirror); Add(p, c, q, l, mirror);
        }

        void Add(Corner a, Corner b, Corner c, Look3D l, bool mirror)
        {
            float ia = 1 / a.W, ib = 1 / b.W, ic = 1 / c.W, ax = midX + a.X * ia * zoom, ay = midY - a.Y * ia * zoom, bx = midX + b.X * ib * zoom, by = midY - b.Y * ib * zoom, cx = midX + c.X * ic * zoom, cy = midY - c.Y * ic * zoom;
            float low = Math.Min(ay, Math.Min(by, cy)), high = Math.Max(ay, Math.Max(by, cy)), left = Math.Min(ax, Math.Min(bx, cx)), right = Math.Max(ax, Math.Max(bx, cx));
            if (high < 0 || low > H || right < 0 || left > W) return;
            float area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay); if (Math.Abs(area) < 1e-6f) return;
            if (!l.BothSides && !flat && area > 0 == mirror) return;                          // the back of the shape
            float k = 1 / area; if (count == faces.Length) Array.Resize(ref faces, count * 2);
            var f = new Face { Low = Math.Max(0, low), High = Math.Min(H, high), X0 = Math.Max(0, left), X1 = Math.Min(W, right), Mix = l.Mix, Cut = l.Cut, R = inkR, G = inkG, B = inkB, A = inkA };
            // side opposite to each corner: 1 on the corner, 0 on the side
            f.A0 = (by - cy) * k; f.B0 = (cx - bx) * k; f.C0 = (bx * cy - cx * by) * k; f.A1 = (cy - ay) * k; f.B1 = (ax - cx) * k; f.C1 = (cx * ay - ax * cy) * k; f.A2 = (ay - by) * k; f.B2 = (bx - ax) * k; f.C2 = (ax * by - bx * ay) * k;
            Plane(ref f, ia, ib, ic, out f.W, out f.Wx, out f.Wy); Plane(ref f, a.U * ia, b.U * ib, c.U * ic, out f.U, out f.Ux, out f.Uy); Plane(ref f, a.V * ia, b.V * ib, c.V * ic, out f.V, out f.Vx, out f.Vy);
            Plane(ref f, l.Lit ? a.S : 1, l.Lit ? b.S : 1, l.Lit ? c.S : 1, out f.S, out f.Sx, out f.Sy); Plane(ref f, l.Lit ? a.T : 0, l.Lit ? b.T : 0, l.Lit ? c.T : 0, out f.T, out f.Tx, out f.Ty);
            Paint.Level[] all = l.Paint.Levels; double pixels = Math.Abs(area), points = Math.Abs((b.U - a.U) * (c.V - a.V) - (c.U - a.U) * (b.V - a.V)) * (double)all[0].W * all[0].H; int level = 0;
            while (level < all.Length - 1 && points > pixels * 2) { points /= 4; level++; }
            f.Paint = all[level]; faces[count++] = f;
        }
        static void Plane(ref Face f, float a, float b, float c, out float v, out float x, out float y) { x = a * f.A0 + b * f.A1 + c * f.A2; y = a * f.B0 + b * f.B1 + c * f.B2; v = a * f.C0 + b * f.C1 + c * f.C2; }

        const int Band = 24;
        public Bitmap End()
        {
            int bands = (H + Band - 1) / Band; var first = new List<int>[bands]; for (int i = 0; i < bands; i++) first[i] = new List<int>();
            for (int i = 0; i < count; i++) for (int b = (int)faces[i].Low / Band, e = Math.Min(bands - 1, (int)faces[i].High / Band); b <= e; b++) first[b].Add(i);
            Parallel.For(0, bands, b => { fixed (int* c = color) fixed (float* d = depth) foreach (int i in first[b]) Fill(ref faces[i], Math.Max(0, b * Band), Math.Min(H, (b + 1) * Band), c, d); });
            BitmapData to = Image.LockBits(new Rectangle(0, 0, Image.Width, Image.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); int n = Fine;
            byte* at = (byte*)to.Scan0; int stride = to.Stride, w = Image.Width;
            Parallel.For(0, Image.Height, y =>
            {
                int* o = (int*)(at + (long)y * stride);
                fixed (int* c = color)
                {
                    if (n == 1) { int* p = c + y * W; for (int x = 0; x < w; x++) o[x] = p[x]; return; }
                    int* q = c + 2 * y * W, r = q + W;
                    for (int x = 0; x < w; x++, q += 2, r += 2)
                    {
                        int a = q[0], b = q[1], e = r[0], f = r[1];
                        int rb = (a & 0xff00ff) + (b & 0xff00ff) + (e & 0xff00ff) + (f & 0xff00ff) + 0x20002 >> 2 & 0xff00ff, g = (a & 0xff00) + (b & 0xff00) + (e & 0xff00) + (f & 0xff00) + 0x200 >> 2 & 0xff00; o[x] = rb | g;
                    }
                }
            });
            Image.UnlockBits(to); return Image;
        }

        static void Side(float a, float v, ref float x0, ref float x1) { if (a > 0) { float x = -v / a; if (x > x0) x0 = x; } else if (a < 0) { float x = -v / a; if (x < x1) x1 = x; } else if (v < 0) x1 = -1; }

        void Fill(ref Face f, int from, int to, int* color, float* depth)
        {
            int y0 = Math.Max(from, (int)Math.Ceiling(f.Low - 0.5f)), y1 = Math.Min(to - 1, (int)Math.Ceiling(f.High - 0.5f) - 1); Paint.Level p = f.Paint; int pw = p.W, ph = p.H; bool level = Math.Abs(f.Wx) * (f.X1 - f.X0) < (f.W + f.Wx * f.X0 + f.Wy * f.Low) * 1e-4f, dyed = f.R != 256 || f.G != 256 || f.B != 256 || f.A != 256, easy = (pw & pw - 1) == 0 && (ph & ph - 1) == 0;
            fixed (int* pic = p.Data)
                for (int y = y0; y <= y1; y++)
                {
                    float cy = y + 0.5f, x0 = f.X0, x1 = f.X1;
                    Side(f.A0, f.B0 * cy + f.C0, ref x0, ref x1); Side(f.A1, f.B1 * cy + f.C1, ref x0, ref x1); Side(f.A2, f.B2 * cy + f.C2, ref x0, ref x1);
                    int i0 = Math.Max(0, (int)Math.Ceiling(x0 - 0.5f)), i1 = Math.Min(W - 1, (int)Math.Ceiling(x1 - 0.5f) - 1); if (i0 > i1) continue;
                    float cx = i0 + 0.5f, w = f.W + f.Wx * cx + f.Wy * cy, u = f.U + f.Ux * cx + f.Uy * cy, v = f.V + f.Vx * cx + f.Vy * cy, s = (f.S + f.Sx * cx + f.Sy * cy) * 256, t = f.T + f.Tx * cx + f.Ty * cy, sx = f.Sx * 256;
                    float far = 1 / (w + f.Wx * (i1 - i0) / 2);
                    int* c = color + (long)y * W + i0; float* d = depth + (long)y * W + i0;
                    for (int x = i0; x <= i1; x++, c++, d++, w += f.Wx, u += f.Ux, v += f.Vx, s += sx, t += f.Tx)
                    {
                        if (w <= *d) continue;
                        if (!level) far = 1 / w; float tu = u * far * pw - 0.5f, tv = v * far * ph - 0.5f; int iu = (int)tu, iv = (int)tv; if (tu < iu) iu--; if (tv < iv) iv--;
                        int fu = (int)((tu - iu) * 256), fv = (int)((tv - iv) * 256), ju, jv;
                        if (easy) { iu &= pw - 1; iv &= ph - 1; ju = iu + 1 & pw - 1; jv = iv + 1 & ph - 1; } else { iu %= pw; if (iu < 0) iu += pw; iv %= ph; if (iv < 0) iv += ph; ju = iu + 1 == pw ? 0 : iu + 1; jv = iv + 1 == ph ? 0 : iv + 1; }
                        uint a = (uint)pic[iv * pw + iu], b = (uint)pic[iv * pw + ju], e = (uint)pic[jv * pw + iu], g = (uint)pic[jv * pw + ju]; if (f.Mix != 0 && ((a | b | e | g) >> 24 == 0 && f.Mix != 5 || ((a | b | e | g) & 0xffffff) == 0 && f.Mix != 1 && f.Mix != 5)) continue;        // nothing there
                        uint wa = (uint)((256 - fu) * (256 - fv) >> 8), wb = (uint)(fu * (256 - fv) >> 8), we = (uint)((256 - fu) * fv >> 8), wg = 256 - wa - wb - we;
                        uint rb = (a & 0xff00ff) * wa + (b & 0xff00ff) * wb + (e & 0xff00ff) * we + (g & 0xff00ff) * wg >> 8 & 0xff00ff, ag = (a >> 8 & 0xff00ff) * wa + (b >> 8 & 0xff00ff) * wb + (e >> 8 & 0xff00ff) * we + (g >> 8 & 0xff00ff) * wg >> 8 & 0xff00ff;
                        int light = (int)s, shine = (int)t, R = ((int)(rb >> 16) * light >> 8) + shine, G = ((int)(ag & 255) * light >> 8) + shine, B = ((int)(rb & 255) * light >> 8) + shine, A = (int)(ag >> 16);
                        if (dyed) { R = R * f.R >> 8; G = G * f.G >> 8; B = B * f.B >> 8; A = A * f.A >> 8; if (A > 255) A = 255; } if (R > 255) R = 255; if (G > 255) G = 255; if (B > 255) B = 255;
                        if (f.Mix == 0) { if (f.Cut && A < 128) continue; *c = R << 16 | G << 8 | B; *d = w; continue; }
                        int k = *c, r0 = k >> 16 & 255, g0 = k >> 8 & 255, b0 = k & 255; A += A >> 7;
                        if (f.Mix == 1) { r0 += (R - r0) * A >> 8; g0 += (G - g0) * A >> 8; b0 += (B - b0) * A >> 8; }
                        else if (f.Mix == 5) { r0 = R + (r0 * (256 - A) >> 8); g0 = G + (g0 * (256 - A) >> 8); b0 = B + (b0 * (256 - A) >> 8); if (r0 > 255) r0 = 255; if (g0 > 255) g0 = 255; if (b0 > 255) b0 = 255; }
                        else if (f.Mix == 4) { R = R * A >> 8; G = G * A >> 8; B = B * A >> 8; r0 = R + (r0 * (256 - R) >> 8); g0 = G + (g0 * (256 - G) >> 8); b0 = B + (b0 * (256 - B) >> 8); }
                        else { r0 += R * A >> 8; g0 += G * A >> 8; b0 += B * A >> 8; if (r0 > 255) r0 = 255; if (g0 > 255) g0 = 255; if (b0 > 255) b0 = 255; }
                        *c = r0 << 16 | g0 << 8 | b0;
                    }
                }
        }
    }
}
