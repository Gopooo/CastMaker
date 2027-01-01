// The window can take any size: everything grows with it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>Remembers where things are at the first size, and puts them where they go at another one. All grows alike; the place left over is given out by "rule".</summary>
    class Stretch
    {
        class One { public Control What; public Rectangle At; public Font Font; }
        readonly List<One> all = new List<One>(); readonly Size first; readonly Control home; readonly Func<Rectangle, int, int, Rectangle> rule; readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        /// <summary>rule: the first place, what is left in width and in height (in first units) -> the new place, before it all grows.</summary>
        public Stretch(Control home, Size first, Func<Rectangle, int, int, Rectangle> rule) { this.home = home; this.first = first; this.rule = rule; foreach (Control c in home.Controls) all.Add(new One { What = c, At = c.Bounds, Font = c.Font }); }

        public void Apply()
        {
            Size now = home.ClientSize; if (now.Width < 50 || now.Height < 50) return; float k = Math.Min((float)now.Width / first.Width, (float)now.Height / first.Height); int w = (int)(now.Width / k) - first.Width, h = (int)(now.Height / k) - first.Height; home.SuspendLayout();
            foreach (One o in all)
            {
                Rectangle r = rule(o.At, Math.Max(0, w), Math.Max(0, h)); string key = o.Font.Name + o.Font.Style + o.Font.Size * k; Font f; if (Math.Abs(k - 1) < 0.005f) f = o.Font; else if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(o.Font.FontFamily, o.Font.Size * k, o.Font.Style); o.What.Font = f;
                o.What.SetBounds((int)(r.X * k), (int)(r.Y * k), (int)(r.Width * k), (int)(r.Height * k));
            }
            home.ResumeLayout();
        }
    }

    /// <summary>The whole screen, and back. F11, or Escape to leave.</summary>
    static class Full
    {
        class Before { public FormBorderStyle Border; public FormWindowState State; public Rectangle At; } static readonly Dictionary<Form, Before> all = new Dictionary<Form, Before>(); static readonly HashSet<Form> told = new HashSet<Form>();
        public static bool Is(Form f) { return all.ContainsKey(f); }
        public static void Turn(Form f)
        {
            Before b; if (all.TryGetValue(f, out b)) { all.Remove(f); f.FormBorderStyle = b.Border; f.Bounds = b.At; f.WindowState = b.State; return; }
            Rectangle all2 = Screen.FromRectangle(f.Bounds).Bounds; b = new Before { Border = f.FormBorderStyle, State = f.WindowState }; if (f.WindowState != FormWindowState.Normal) f.WindowState = FormWindowState.Normal; b.At = f.Bounds; all[f] = b; if (told.Add(f)) f.FormClosed += delegate { all.Remove(f); told.Remove(f); };
            f.FormBorderStyle = FormBorderStyle.None; f.Bounds = all2;
        }
        public static bool Key(Form f, Keys k) { if (k == Keys.F11 || k == Keys.Escape && Is(f) && !Lists(f).Any(c => c.DroppedDown)) { Turn(f); return true; } return false; }
        static IEnumerable<ComboBox> Lists(Control c) { return c.Controls.Cast<Control>().SelectMany(x => x is ComboBox ? new[] { (ComboBox)x } : Lists(x)); }
    }
}
