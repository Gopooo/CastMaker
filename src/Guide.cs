// How to make a character, step by step. Each click written here was tried in Blender 4.2 and 5.3.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BattlecastMaker
{
    /// <summary>Stays open beside Blender: it does not stop the other windows.</summary>
    class Guide : Board
    {
        static readonly string[][] pages =
        {
            new[] { "What you need",
                "Blender 4.2 or newer. It is free, on blender.org.",
                "The 3D model of your character: one that you made, or one that its author lets you use.",
                "A Skylander of the game to start from. It lends its moves, its attacks, its cards, its effects and its voice.",
                "What is yours: the model, its colours, its picture, its name, its element, its health and its power.",
                "!For a first try, change a Skylander instead of making a new one: do step 2 and 3, reshape or repaint its body in Blender, then go to step 7. Nothing has to be tied." },
            new[] { "Choose the Skylander",
                "On this page, under 1, choose one whose body is like yours: as many arms and legs, about the same shape.",
                "Play its moves with the list above it. Your character will do the same ones.",
                "Press SAVE IT FOR BLENDER. You get a .glb file: its body, its bones and its moves.",
                "!This model belongs to Activision: keep the file for yourself." },
            new[] { "Open it in Blender",
                "New file: General. Press A, then X, to delete the cube, the lamp and the camera.",
                "File > Import > glTF 2.0, and choose the .glb file.",
                "Click on its bones. On the right, open the tab with the green little man (Data), and press Rest Position. It stops moving.",
                "!Never move, rename or delete the bones in Edit Mode: the moves of the game would not fit any more." },
            new[] { "Put yours in its place",
                "File > Import, or File > Append if your model is in another .blend file.",
                "Does it come with its own bones? Click on it, press Alt+P, Clear and Keep Transformation. In the wrench tab remove its Armature, in the green tab delete all its Vertex Groups, then delete its old bones.",
                "Put it exactly over the Skylander: G moves, R turns, S changes the size. It must look the same way and have its feet at the same place.",
                "In Edit Mode, bend its arms and legs until they follow those of the Skylander.",
                "Back in Object Mode: Ctrl+A, All Transforms." },
            new[] { "Tie it to the bones",
                "In Object Mode, click on YOUR model, then Shift+click on the body of the Skylander.",
                "Menu Object > Link/Transfer Data > Transfer Mesh Data. A small panel opens at the bottom left.",
                "In it, in this order. Data Type: Vertex Group(s). Vertex Mapping: Nearest Face Interpolated. Source Layers Selection: All Layers. Destination Layers Matching: By Name.",
                "Click on your model, then Shift+click on the bones. Press Ctrl+P, Armature Deform.",
                "Click on the bones and press Pose Position again. Press Space: your model must move.",
                "Delete the body of the Skylander. Keep the bones.",
                "!Something is pulled the wrong way? Click on your model and correct it in Weight Paint." },
            new[] { "Its colours",
                "Each material needs one picture, plugged in the Base Color of its Principled BSDF. A plain colour works too.",
                "A normal map is kept: the game shows the relief.",
                "Colours made with other nodes are lost. Bake them in a picture first.",
                "Stay under 40,000 triangles, or a phone may slow down. The Decimate modifier removes some." },
            new[] { "Bring it back",
                "File > Export > glTF 2.0. Format: glTF Binary (.glb).",
                "Here, choose the same Skylander under 1, then press OPEN MY MODEL.",
                "Read What was found in your file. The good answer is: It holds on the bones of ... all the moves work.",
                "Play every move in the list and look at it from all sides. Something wrong? Correct it in Blender, export, open it again." },
            new[] { "Its card, and the zip",
                "Give it a name, an element, its health, and its power at each rank.",
                "Its picture is a photo of the 3D model. CHOOSE takes yours instead.",
                "ITS VOICE and ITS CARDS are explained in the next two pages. Without them, it speaks like the Skylander that it comes from, and plays the same cards.",
                "Press MAKE THE ZIP. OPEN brings it back here later, to change it.",
                "In the game: MODS, ADD A MOD, choose the zip and turn it on. The game asks first, because it holds code. It needs BattleREcast 1.18.",
                "It is a new character. The Skylander that it comes from stays as it is." },
            new[] { "Its voice (if you want)",
                "Press ITS VOICE. The list shows each moment when a character speaks. The first seven matter most.",
                "Choose a moment. It says what to record and how long. HEAR plays what the Skylander of the game says, as an example.",
                "Record your sounds with your phone or with a program like Audacity (free). Save them as .wav, .mp3 or .ogg.",
                "ADD A SOUND. With several sounds, one is chosen each time: good for Is hit and Plays a spell, which are heard often.",
                "A moment in yellow has its sound. As soon as there is one sound, the others without any stay silent: it never speaks with the voice of someone else.",
                "!Use your own voice, or sounds that you may use." },
            new[] { "Its cards (if you want)",
                "Press ITS CARDS, then NEW CARD. The page CARDS opens, for this character.",
                "Give the card its name, its picture, its gems and its effects. It can use the animations of the Skylander that your character comes from.",
                "TEST IN 3D shows it. Then press KEEP THIS CARD: you are back here.",
                "ADD A CARD .ZIP takes a spell that you made before.",
                "Nine at most. They take the place of the cards that only the Skylander of the game can play. The cards for everyone still work." },
            new[] { "Your own moves (if you want)",
                "Change a move of the game: click on the bones, choose it in the Action Editor (Attack_..., Idle_...) and change the poses. Only what you changed is replaced.",
                "Or keep the bones of your own model, and skip step 5. Name its actions like this: Idle (waits), Attack, Hit (is hit), HitToIdle (stands up again), KnockedOut, RankUp, Spell1 to Spell6.",
                "A move that you do not make is replaced by Idle. So Idle is the one that you need.",
                "Each move is made longer or shorter, to last as long as that of the Skylander. The blow lands at the same moment.",
                "With its own bones, SIZE % makes it bigger or smaller. It must look the same way as the Skylander." },
            new[] { "When something is wrong",
                "It stands still: it is not tied to the bones. Do step 5 again.",
                "It has the moves of the game but one part stays behind: this part has no weights. Weight Paint, or step 5 for this part.",
                "It is grey or white: no picture in the Base Color of its material.",
                "It looks away or lies down: turn it in Object Mode, then Ctrl+A, All Transforms, and tie it again.",
                "It says that the bones were moved: import the Skylander again in a new file, and never change its bones in Edit Mode.",
                "It says that a move does not move: press Pose Position before you export.",
                "It has things of the Skylander around it, flames for example: tick Remove flames and lights." },
        };

        static Guide open; int page; readonly Lettering step, title; readonly List<Lettering> numbers = new List<Lettering>(), lines = new List<Lettering>(); readonly FlatButton back, next; readonly float zoom = Theme.Px;
        int Z(float v) { return (int)(v * zoom); }
        public static void Open(Control from, int page = 0) { if (open == null || open.IsDisposed) { open = new Guide(); Form f = from.FindForm(); open.Show(f); } open.Activate(); open.Go(page); }

        Guide()
        {
            Text = "CastMaker - Make a character"; Font = new Font("Arial", 9.75f); ClientSize = new Size(Z(700), Z(560)); FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent; MaximizeBox = false; ShowInTaskbar = false; try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            step = new Lettering { ForeColor = Skin.Gold, Font = new Font("Arial", 10f), Bounds = new Rectangle(Z(40), Z(30), Z(300), Z(20)) }; title = new Lettering { ForeColor = Skin.Text, Font = new Font("Arial", 18f), Bounds = new Rectangle(Z(40), Z(50), Z(620), Z(38)) }; Controls.Add(step); Controls.Add(title);
            for (int i = 0; i < 7; i++) { var n = new Lettering { ForeColor = Skin.Gold, Font = new Font("Arial", 12.5f) }; var l = new Lettering { ForeColor = Skin.Text, Font = new Font("Arial", 11.75f) }; numbers.Add(n); lines.Add(l); Controls.Add(n); Controls.Add(l); }
            back = new FlatButton("BACK", Skin.Gray) { Bounds = new Rectangle(Z(40), Z(494), Z(130), Z(40)) }; next = new FlatButton("NEXT", Skin.Blue) { Bounds = new Rectangle(Z(530), Z(494), Z(130), Z(40)) }; var close = new FlatButton("CLOSE", Skin.Gray) { Bounds = new Rectangle(Z(285), Z(494), Z(130), Z(40)) }; Controls.Add(back); Controls.Add(next); Controls.Add(close); back.Click += delegate { Go(page - 1); }; next.Click += delegate { Go(page + 1); }; close.Click += delegate { Close(); };
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape) { Close(); return true; } if (k == Keys.Right || k == Keys.Left) { Go(page + (k == Keys.Right ? 1 : -1)); return true; } return base.ProcessCmdKey(ref m, k); }

        void Go(int to)
        {
            page = Math.Max(0, Math.Min(pages.Length - 1, to)); string[] p = pages[page]; step.Text = page < 8 ? "STEP " + (page + 1) + " OF 8" : "AND ALSO"; title.Text = p[0]; back.Enabled = page > 0; next.Enabled = page < pages.Length - 1; float em = Theme.Em(lines[0].Font), y = 100 * zoom; int count = 0; SuspendLayout();
            var tall = new List<float>(); float all = 0; for (int i = 1; i < p.Length; i++) { float h = Theme.Tall(p[i].TrimStart('!'), em, Z(580)); tall.Add(h); all += h; } float gap = Math.Min(18 * zoom, (Z(484) - y - all) / tall.Count);
            for (int i = 0; i < lines.Count; i++)
            {
                bool there = i < p.Length - 1; numbers[i].Visible = lines[i].Visible = there; if (!there) continue; bool note = p[i + 1].StartsWith("!"); numbers[i].Text = note ? "!" : page == pages.Length - 1 ? "-" : ++count + "."; lines[i].Text = p[i + 1].TrimStart('!'); lines[i].ForeColor = note ? Skin.Gold : Skin.Text;
                numbers[i].Bounds = new Rectangle(Z(40), (int)y, Z(30), Z(24)); lines[i].Bounds = new Rectangle(Z(72), (int)y, Z(588), (int)Math.Ceiling(tall[i]) + 2); y += tall[i] + gap;
            }
            ResumeLayout(); Invalidate(true);
        }
    }
}
