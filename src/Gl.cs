// The same drawing as Canvas.cs, by the graphics card, with the OpenGL that comes with Windows.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>What is drawn flat over the scene: bars, words, the card.</summary>
    abstract class Over
    {
        public abstract void Box(RectangleF r, Color c);
        public abstract void Picture(Bitmap b, RectangleF r, float alpha);
        readonly Dictionary<string, Bitmap> words = new Dictionary<string, Bitmap>(); protected Action<Bitmap> Forget = delegate { };
        /// <summary>side: -1 left, 0 middle, 1 right. The words are drawn once and kept.</summary>
        public void Text(string s, Font f, Color c, RectangleF r, int side, float alpha = 1, float soft = 1)
        {
            if (s == "" || alpha <= 0) return; string key = f.Size + "|" + c.ToArgb() + "|" + s; Bitmap b;
            if (!words.TryGetValue(key, out b))
            {
                if (words.Count > 80) { foreach (Bitmap o in words.Values) { Forget(o); o.Dispose(); } words.Clear(); }
                b = Theme.Words(s, f.SizeInPoints * Theme.Px * 96 / 72, c); if (b == null) { SizeF z; using (var t = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(t)) z = g.MeasureString(s, f); b = new Bitmap((int)z.Width + 6, (int)z.Height + 4, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(b)) using (var dark = new SolidBrush(Color.FromArgb(190, 0, 0, 0))) using (var p = new SolidBrush(c)) { g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.DrawString(s, f, dark, 1 + 1.5f * soft, 1.5f * soft); g.DrawString(s, f, p, 1, 0); } } words[key] = b;
            }
            float x = side < 0 ? r.X : side > 0 ? r.Right - b.Width : r.X + (r.Width - b.Width) / 2; Picture(b, new RectangleF((int)x, (int)(r.Y + (r.Height - b.Height) / 2), b.Width, b.Height), alpha);
        }
    }

    class OverPaper : Over
    {
        public Graphics G; public override void Box(RectangleF r, Color c) { using (var b = new SolidBrush(c)) G.FillRectangle(b, r); }
        public override void Picture(Bitmap b, RectangleF r, float alpha)
        {
            if (alpha >= 1) { G.DrawImage(b, r); return; } using (var a = new ImageAttributes()) { a.SetColorMatrix(new ColorMatrix { Matrix33 = alpha }); G.DrawImage(b, Rectangle.Round(r), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a); }
        }
    }

    unsafe class GlCanvas : Canvas, IDisposable
    {
        const string L = "opengl32.dll";
        [DllImport(L)] static extern void glClear(int m); [DllImport(L)] static extern void glClearColor(float r, float g, float b, float a); [DllImport(L)] static extern void glEnable(int c); [DllImport(L)] static extern void glDisable(int c); [DllImport(L)] static extern void glBlendFunc(int s, int d); [DllImport(L)] static extern void glDepthMask(byte f); [DllImport(L)] static extern void glDepthFunc(int f);
        [DllImport(L)] static extern void glMatrixMode(int m); [DllImport(L)] static extern void glLoadIdentity(); [DllImport(L)] static extern void glLoadMatrixf(float* m); [DllImport(L)] static extern void glViewport(int x, int y, int w, int h); [DllImport(L)] static extern void glFrontFace(int m); [DllImport(L)] static extern void glAlphaFunc(int f, float r);
        [DllImport(L)] static extern void glGenTextures(int n, int* t); [DllImport(L)] static extern void glDeleteTextures(int n, int* t); [DllImport(L)] static extern void glBindTexture(int t, int id); [DllImport(L)] static extern void glTexImage2D(int t, int level, int inside, int w, int h, int border, int format, int type, void* p); [DllImport(L)] static extern void glTexParameteri(int t, int n, int v); [DllImport(L)] static extern void glTexEnvi(int t, int n, int v); [DllImport(L)] static extern void glTexEnvf(int t, int n, float v);
        [DllImport(L)] static extern void glEnableClientState(int a); [DllImport(L)] static extern void glDisableClientState(int a); [DllImport(L)] static extern void glVertexPointer(int n, int type, int stride, void* p); [DllImport(L)] static extern void glTexCoordPointer(int n, int type, int stride, void* p); [DllImport(L)] static extern void glColorPointer(int n, int type, int stride, void* p); [DllImport(L)] static extern void glDrawElements(int mode, int n, int type, void* p); [DllImport(L)] static extern void glDrawArrays(int mode, int first, int n);
        [DllImport(L)] static extern void glFinish(); [DllImport(L)] static extern void glReadPixels(int x, int y, int w, int h, int format, int type, void* p); [DllImport(L)] static extern IntPtr glGetString(int n); [DllImport(L)] static extern int glGetError();
        const int Tex2D = 0xDE1, Blend = 0xBE2, Depth = 0xB71, Cull = 0xB44, Alpha = 0xBC0, Float = 0x1406, Byte = 0x1401, UInt = 0x1405, Bgra = 0x80E1;

        // --- The window ----------------------------------------------------------------------------

        [StructLayout(LayoutKind.Sequential)] struct Format { public short Size, Version; public int Flags; public byte Type, Color, R, Rs, G, Gs, B, Bs, A, As, Acc, Ar, Ag, Ab, Aa, Depth, Stencil, Aux, Layer, Reserved; public int Mask, Visible, Damage; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr d); [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr d, ref Format f); [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr d, int n, ref Format f); [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr d);
        [DllImport(L)] static extern IntPtr wglCreateContext(IntPtr d); [DllImport(L)] static extern bool wglMakeCurrent(IntPtr d, IntPtr c); [DllImport(L)] static extern bool wglDeleteContext(IntPtr c); [DllImport(L)] static extern IntPtr wglGetProcAddress(string n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate bool Choose(IntPtr d, int[] a, float[] b, int most, int[] formats, out int n); [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate bool Interval(int n);

        IntPtr window, device, context; readonly Dictionary<object, int> pictures = new Dictionary<object, int>(); public string Card = "";

        static Format Usual() { return new Format { Size = (short)Marshal.SizeOf(typeof(Format)), Version = 1, Flags = 4 | 32 | 1, Color = 32, Depth = 24 }; }

        /// <summary>null when this PC has no real OpenGL: the scene is then drawn by the processor.</summary>
        public static GlCanvas For(Control c)
        {
            try
            {
                if (Environment.OSVersion.Platform != PlatformID.Win32NT) return null; int fine = 0; Format f = Usual(); wglMakeCurrent(IntPtr.Zero, IntPtr.Zero);          // OpenGL must be loaded first
                // Soft edges can only be asked with a first, temporary window
                using (var t = new Control()) { t.CreateControl(); IntPtr w = t.Handle, d = GetDC(w); if (SetPixelFormat(d, ChoosePixelFormat(d, ref f), ref f)) { IntPtr k = wglCreateContext(d); if (k != IntPtr.Zero && wglMakeCurrent(d, k)) { IntPtr p = wglGetProcAddress("wglChoosePixelFormatARB"); if (p.ToInt64() > 8) { var ask = (Choose)Marshal.GetDelegateForFunctionPointer(p, typeof(Choose)); var found = new int[1]; int n; if (ask(d, new[] { 0x2001, 1, 0x2010, 1, 0x2011, 1, 0x2003, 0x2027, 0x2014, 24, 0x2022, 24, 0x2041, 1, 0x2042, 4, 0 }, null, 1, found, out n) && n > 0) fine = found[0]; } wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); } if (k != IntPtr.Zero) wglDeleteContext(k); } ReleaseDC(w, d); }
                var g = new GlCanvas { window = c.Handle }; g.device = GetDC(g.window); f = Usual(); if (fine == 0 || !SetPixelFormat(g.device, fine, ref f)) if (!SetPixelFormat(g.device, ChoosePixelFormat(g.device, ref f), ref f)) return null;
                g.context = wglCreateContext(g.device); if (g.context == IntPtr.Zero || !wglMakeCurrent(g.device, g.context)) return null; g.Card = Marshal.PtrToStringAnsi(glGetString(0x1F01)) ?? ""; if (g.Card.Contains("GDI Generic")) { g.Dispose(); return null; }
                IntPtr s = wglGetProcAddress("wglSwapIntervalEXT"); if (s.ToInt64() > 8) ((Interval)Marshal.GetDelegateForFunctionPointer(s, typeof(Interval)))(1); return g;
            }
            catch (Exception) { return null; }
        }
        /// <summary>For the tests: the context is made by the caller.</summary>
        internal static GlCanvas Bare() { return new GlCanvas(); }

        public void Dispose() { if (context != IntPtr.Zero) { wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); wglDeleteContext(context); context = IntPtr.Zero; } if (device != IntPtr.Zero) { ReleaseDC(window, device); device = IntPtr.Zero; } }

        // --- The scene -----------------------------------------------------------------------------

        int now = -1, mixNow = -1; bool cutNow, bothNow, mirrorNow, deepNow;
        public override void Begin(int w, int h, Eye e, int top, int bottom)
        {
            if (context != IntPtr.Zero) wglMakeCurrent(device, context); Fine = Part = 1; e.Ready(); Aim(w, h, e); glViewport(0, 0, w, h); glDepthMask(1); glClearColor((bottom >> 16 & 255) / 255f, (bottom >> 8 & 255) / 255f, (bottom & 255) / 255f, 1); glClear(0x4100);
            const float near = 0.3f, far = 6000; float k = 1 / (float)Math.Tan(e.Wide * Math.PI / 360); var p = stackalloc float[16]; for (int i = 0; i < 16; i++) p[i] = 0; p[0] = k * h / w; p[5] = k; p[10] = -(far + near) / (far - near); p[11] = -1; p[14] = -2 * far * near / (far - near); glMatrixMode(0x1701); glLoadMatrixf(p);
            p[0] = e.RX; p[4] = e.RY; p[8] = e.RZ; p[1] = e.UX; p[5] = e.UY; p[9] = e.UZ; p[2] = -e.FX; p[6] = -e.FY; p[10] = -e.FZ; p[3] = p[7] = p[11] = 0; p[15] = 1; p[12] = -(e.RX * e.X + e.RY * e.Y + e.RZ * e.Z); p[13] = -(e.UX * e.X + e.UY * e.Y + e.UZ * e.Z); p[14] = e.FX * e.X + e.FY * e.Y + e.FZ * e.Z; glMatrixMode(0x1700); glLoadMatrixf(p); glMatrixMode(0x1702); glLoadIdentity();
            glEnable(Tex2D); glEnable(Depth); glDepthFunc(0x203); glEnableClientState(0x8074); glEnableClientState(0x8078); glEnableClientState(0x8076); glAlphaFunc(0x204, 0.5f);
            // picture x colour x 2: the light may be brighter than white
            glTexEnvi(0x2300, 0x2200, 0x8570); glTexEnvi(0x2300, 0x8571, 0x2100); glTexEnvi(0x2300, 0x8572, 0x2100); glTexEnvf(0x2300, 0x8573, 2); glTexEnvf(0x2300, 0xD1C, 2); now = mixNow = -1; State(0, false, false, false, true); count = 0;
        }

        void State(int mix, bool cut, bool both, bool mirror, bool deep)
        {
            if (mixNow < 0) { mixNow = mix; cutNow = !cut; bothNow = !both; mirrorNow = !mirror; deepNow = !deep; mix = mix == 0 ? 0 : mix; mixNow = -2; }
            if (mix != mixNow) { mixNow = mix; if (mix == 0) { glDisable(Blend); glDepthMask(1); } else { glEnable(Blend); glDepthMask(0); glBlendFunc(mix == 5 ? 1 : 0x302, mix == 2 ? 1 : mix == 4 ? 0x301 : 0x303); } }
            if (cut != cutNow) { cutNow = cut; if (cut) glEnable(Alpha); else glDisable(Alpha); } if (both != bothNow) { bothNow = both; if (both) glDisable(Cull); else glEnable(Cull); } if (mirror != mirrorNow) { mirrorNow = mirror; glFrontFace(mirror ? 0x901 : 0x900); } if (deep != deepNow) { deepNow = deep; if (deep) glEnable(Depth); else glDisable(Depth); }
        }

        void Use(object key, Paint.Level[] levels, bool repeat)
        {
            int id; if (!pictures.TryGetValue(key, out id))
            {
                glGenTextures(1, &id); pictures[key] = id; glBindTexture(Tex2D, id); for (int i = 0; i < levels.Length; i++) fixed (int* p = levels[i].Data) glTexImage2D(Tex2D, i, 0x8058, levels[i].W, levels[i].H, 0, Bgra, Byte, p);
                glTexParameteri(Tex2D, 0x813D, levels.Length - 1); glTexParameteri(Tex2D, 0x2801, levels.Length > 1 ? 0x2703 : 0x2601); glTexParameteri(Tex2D, 0x2800, 0x2601); glTexParameteri(Tex2D, 0x2802, repeat ? 0x2901 : 0x812F); glTexParameteri(Tex2D, 0x2803, repeat ? 0x2901 : 0x812F); now = id; return;
            }
            if (id != now) { now = id; glBindTexture(Tex2D, id); }
        }
        public void Forget(object key) { int id; if (key != null && pictures.TryGetValue(key, out id)) { pictures.Remove(key); glDeleteTextures(1, &id); now = -1; } }

        float[] light = new float[0]; int[] some = new int[0];
        public override void Draw(Shape s, int pass, double time, float open = 0)
        {
            bool any = false; foreach (var p in s.Parts) any |= (p.Key.Mix == 0 ? 0 : 1) == pass; if (!any) return; Flush();
            int n = s.Mesh.Count; float[] place = s.Place, no = s.Normal, uv = s.Mesh.Channel[3], col = light; int du = s.Mesh.Parts[3];
            if (s.Still) { if (s.Kept == null) { s.Kept = new float[n * 4]; Shine(s.Kept, no, place, n, 1, false); } col = s.Kept; } else { if (light.Length < n * 4) light = new float[n * 4]; col = light; Shine(col, no, place, n, s.Clear, true); }
            fixed (float* v = place) fixed (float* c = col) fixed (float* t = uv ?? place)
            {
                glVertexPointer(3, Float, 0, v); glTexCoordPointer(2, Float, uv == null ? 12 : du * 4, t);
                foreach (var part in s.Parts)
                {
                    Look3D l = part.Key; if ((l.Mix == 0 ? 0 : 1) != pass) continue; int[] list = part.Value; int size = list.Length;
                    if (open > 0)
                    {
                        if (some.Length < size) some = new int[size]; int m = 0; float ex = eye.X * eye.FX + eye.Y * eye.FY + eye.Z * eye.FZ + open;
                        for (int i = 0; i + 2 < size; i += 3) { int a = list[i] * 3, b = list[i + 1] * 3, d = list[i + 2] * 3; if ((v[a + 1] > 0.6f || v[b + 1] > 0.6f || v[d + 1] > 0.6f) && v[a] * eye.FX + v[a + 1] * eye.FY + v[a + 2] * eye.FZ < ex && v[b] * eye.FX + v[b + 1] * eye.FY + v[b + 2] * eye.FZ < ex && v[d] * eye.FX + v[d + 1] * eye.FY + v[d + 2] * eye.FZ < ex) continue; some[m++] = list[i]; some[m++] = list[i + 1]; some[m++] = list[i + 2]; }
                        list = some; size = m;
                    }
                    if (size == 0) continue; State(l.Mix, l.Cut, l.BothSides, s.Mirror, true); Use(l.Paint, l.Paint.Levels, true); count += size / 3;
                    float ou = (float)((l.OffU + l.SpeedU * time) % 1), ov = (float)((l.OffV + l.SpeedV * time) % 1); bool move = ou != 0 || ov != 0 || l.ScaleU != 1 || l.ScaleV != 1; if (move) { var m = stackalloc float[16]; for (int i = 0; i < 16; i++) m[i] = 0; m[0] = l.ScaleU; m[5] = l.ScaleV; m[10] = m[15] = 1; m[12] = ou; m[13] = ov; glLoadMatrixf(m); }
                    if (l.Lit) glColorPointer(4, Float, 0, c); else { glDisableClientState(0x8076); glColor4f(0.5f, 0.5f, 0.5f, s.Clear / 2); }
                    fixed (int* q = list) glDrawElements(4, size, UInt, q); if (!l.Lit) glEnableClientState(0x8076); if (move) glLoadIdentity();
                }
            }
        }
        [DllImport(L)] static extern void glColor4f(float r, float g, float b, float a);

        void Shine(float[] to, float[] no, float[] at, int n, float clear, bool rims)
        {
            for (int i = 0, o = 0, q = 0; i < n; i++, o += 3, q += 4)
            {
                float nx = no[o], ny = no[o + 1], nz = no[o + 2], lamp = nx * -0.32f + ny * 0.72f + nz * -0.62f; if (lamp < 0) lamp = 0; float l = 0.62f + 0.20f * ny + 0.52f * lamp;
                if (rims) { float x = at[o] - eye.X, y = at[o + 1] - eye.Y, z = at[o + 2] - eye.Z, d = (float)Math.Sqrt(x * x + y * y + z * z), face = d > 0 ? -(x * nx + y * ny + z * nz) / d : 1, rim = 1 - (face > 0 ? face : 0); l += rim * rim * rim * 0.2f + lamp * lamp * lamp * lamp * 0.1f; }
                l *= 0.5f; to[q] = to[q + 1] = to[q + 2] = l; to[q + 3] = clear * 0.5f;
            }
        }

        // Particles: gathered as long as they use the same picture
        [StructLayout(LayoutKind.Sequential)] struct Dot { public float X, Y, Z, U, V, R, G, B, A; }
        Dot[] dots = new Dot[4096]; int full; Look3D same;
        public override void Quad(Vec a, Vec b, Vec c, Vec d, float u0, float v0, float u1, float v1, Look3D l, Ink ink, bool held)
        {
            if (same != l) { Flush(); same = l; } if (full + 4 > dots.Length) Array.Resize(ref dots, dots.Length * 2); float eu = held ? (u1 - u0) * 0.004f : 0, ev = held ? (v1 - v0) * 0.004f : 0; u0 = (u0 + eu) * l.ScaleU + l.OffU; u1 = (u1 - eu) * l.ScaleU + l.OffU; v0 = (v0 + ev) * l.ScaleV + l.OffV; v1 = (v1 - ev) * l.ScaleV + l.OffV; ink.R /= 2; ink.G /= 2; ink.B /= 2; ink.A /= 2;
            Put(a, u0, v0, ink); Put(b, u1, v0, ink); Put(c, u1, v1, ink); Put(d, u0, v1, ink); count += 2;
        }
        void Put(Vec v, float u, float w, Ink i) { dots[full++] = new Dot { X = v.X, Y = v.Y, Z = v.Z, U = u, V = w, R = i.R, G = i.G, B = i.B, A = i.A }; }
        void Flush()
        {
            if (full > 0 && same != null) { State(same.Mix, same.Cut, true, false, true); Use(same.Paint, same.Paint.Levels, true); fixed (Dot* p = dots) { int z = sizeof(Dot); glVertexPointer(3, Float, z, p); glTexCoordPointer(2, Float, z, (byte*)p + 12); glColorPointer(4, Float, z, (byte*)p + 20); glDrawArrays(7, 0, full); } } full = 0; same = null;
        }

        Dot[] solid = new Dot[0];
        public override void Mesh(Solid m, Vec at, Turn way, float size, Look3D l, Ink ink)
        {
            Flush(); if (solid.Length < m.Count) solid = new Dot[m.Count]; float[] p = m.Channel[0], no = m.Channel[1], uv = m.Channel[3]; int dp = m.Parts[0], dn = m.Parts[1], du = m.Parts[3];
            for (int i = 0; i < m.Count; i++)
            {
                Vec v = at + way * new Vec(p[i * dp] * size, p[i * dp + 1] * size, p[i * dp + 2] * size); float s = 0.5f; if (no != null && l.Lit) { Vec n = way * new Vec(no[i * dn], no[i * dn + 1], no[i * dn + 2]); s = (0.62f + 0.2f * n.Y + 0.52f * Math.Max(0, n.X * -0.32f + n.Y * 0.72f + n.Z * -0.62f)) / 2; }
                solid[i] = new Dot { X = v.X, Y = v.Y, Z = v.Z, U = uv == null ? 0 : uv[i * du] * l.ScaleU + l.OffU, V = uv == null ? 0 : uv[i * du + 1] * l.ScaleV + l.OffV, R = ink.R * s, G = ink.G * s, B = ink.B * s, A = ink.A / 2 };
            }
            State(l.Mix, l.Cut, l.BothSides, false, true); Use(l.Paint, l.Paint.Levels, true); fixed (Dot* q = solid) { int z = sizeof(Dot); glVertexPointer(3, Float, z, q); glTexCoordPointer(2, Float, z, (byte*)q + 12); glColorPointer(4, Float, z, (byte*)q + 20); foreach (int[] t in m.Groups) fixed (int* k = t) { glDrawElements(4, t.Length, UInt, k); count += t.Length / 3; } }
        }

        // --- Flat, over the scene ------------------------------------------------------------------

        class OverGl : Over
        {
            readonly GlCanvas c; static readonly object white = new object(); static readonly Paint.Level[] one = { new Paint.Level { W = 1, H = 1, Data = new[] { -1 } } }; public OverGl(GlCanvas c) { this.c = c; Forget = b => c.Forget(b); }
            public override void Box(RectangleF r, Color k) { c.Use(white, one, false); c.Flat(r, new Ink { R = k.R / 255f, G = k.G / 255f, B = k.B / 255f, A = k.A / 255f }); }
            public override void Picture(Bitmap b, RectangleF r, float alpha)
            {
                Paint.Level[] l = null; if (!c.pictures.ContainsKey(b)) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); var bits = new Bits { W = b.Width, H = b.Height, Data = new byte[b.Width * b.Height * 4] }; for (int y = 0; y < b.Height; y++) { byte* q = (byte*)d.Scan0 + (long)y * d.Stride; int o = y * b.Width * 4; for (int x = 0; x < b.Width; x++, q += 4, o += 4) { bits.Data[o] = q[2]; bits.Data[o + 1] = q[1]; bits.Data[o + 2] = q[0]; bits.Data[o + 3] = q[3]; } } b.UnlockBits(d); l = Paint.From(bits).Levels; }
                c.Use(b, l, false); c.Flat(r, new Ink { R = 1, G = 1, B = 1, A = alpha });
            }
        }
        OverGl over;
        public Over Flat()
        {
            Flush(); glMatrixMode(0x1701); var p = stackalloc float[16]; for (int i = 0; i < 16; i++) p[i] = 0; p[0] = 2f / W; p[5] = -2f / H; p[10] = -1; p[12] = -1; p[13] = 1; p[15] = 1; glLoadMatrixf(p); glMatrixMode(0x1700); glLoadIdentity(); glMatrixMode(0x1702); State(1, false, true, false, false); return over ?? (over = new OverGl(this));
        }
        void Flat(RectangleF r, Ink k) { full = 0; k.R /= 2; k.G /= 2; k.B /= 2; k.A /= 2; Put(new Vec(r.X, r.Y, 0), 0, 0, k); Put(new Vec(r.Right, r.Y, 0), 1, 0, k); Put(new Vec(r.Right, r.Bottom, 0), 1, 1, k); Put(new Vec(r.X, r.Bottom, 0), 0, 1, k); fixed (Dot* p = dots) { int z = sizeof(Dot); glVertexPointer(3, Float, z, p); glTexCoordPointer(2, Float, z, (byte*)p + 12); glColorPointer(4, Float, z, (byte*)p + 20); glDrawArrays(7, 0, 4); } full = 0; }

        public void Show() { Flush(); if (device != IntPtr.Zero) SwapBuffers(device); else glFinish(); }
        internal Bitmap Read() { Flush(); var b = new Bitmap(W, H, PixelFormat.Format32bppRgb); var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); glReadPixels(0, 0, W, H, Bgra, Byte, (void*)d.Scan0); b.UnlockBits(d); b.RotateFlip(RotateFlipType.RotateNoneFlipY); int e = glGetError(); if (e != 0) throw new InvalidOperationException("OpenGL " + e); return b; }
    }
}
