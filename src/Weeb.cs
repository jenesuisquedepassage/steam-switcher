using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace SteamSwitcher
{
    // Thème « weeb » : nuit violette, rose sakura, pétales qui tombent et petits kaomojis.
    // Choisi dans Options, gardé dans theme.txt (propre à ce PC), appliqué au lancement.
    static class Weeb
    {
        public static bool On;
        static string FilePath { get { return Path.Combine(App.LocalDir, "theme.txt"); } }

        public static void Load()
        {
            try { On = File.Exists(FilePath) && File.ReadAllText(FilePath).Trim() == "weeb"; } catch { On = false; }
            if (On) Apply();
        }

        public static void Save(bool on)
        {
            Directory.CreateDirectory(App.LocalDir);
            File.WriteAllText(FilePath, on ? "weeb" : "normal");
        }

        public static void ForceOn() { On = true; Apply(); }   // pour l'aperçu

        // Texte normal ou version weeb
        public static string T(string normal, string weeb) { return On ? weeb : normal; }

        static void Apply()
        {
            // Bibliothèque (palette façon Epic)
            Epic.Win = Color.FromArgb(22, 14, 32);
            Epic.Panel = Color.FromArgb(34, 22, 48);
            Epic.Card = Color.FromArgb(52, 34, 72);
            Epic.Border = Color.FromArgb(82, 54, 108);
            Epic.Pill = Color.FromArgb(92, 58, 122);
            Epic.PillHover = Color.FromArgb(66, 42, 90);
            Epic.Text = Color.FromArgb(255, 240, 250);
            Epic.Dim = Color.FromArgb(205, 172, 215);
            Epic.Blue = Color.FromArgb(255, 110, 185);     // rose sakura
            Epic.Green = Color.FromArgb(120, 230, 170);    // menthe
            Epic.Gold = Color.FromArgb(255, 205, 100);
            // Fenêtres (palette façon Steam)
            Ui.Header = Color.FromArgb(26, 16, 38);
            Ui.Bg = Color.FromArgb(40, 24, 58);
            Ui.BgDeep = Color.FromArgb(32, 20, 46);
            Ui.Card = Color.FromArgb(54, 34, 76);
            Ui.CardHover = Color.FromArgb(84, 50, 112);
            Ui.Field = Color.FromArgb(62, 42, 84);
            Ui.Accent = Color.FromArgb(255, 160, 215);
            Ui.Blue = Color.FromArgb(255, 110, 185);
            Ui.Online = Color.FromArgb(160, 220, 255);
            Ui.Primary = Color.FromArgb(196, 80, 160);
            Ui.Text = Color.FromArgb(242, 222, 242);
            Ui.Bright = Color.FromArgb(255, 245, 252);
            Ui.Dim = Color.FromArgb(192, 160, 205);
            Ui.Green = Color.FromArgb(120, 225, 160);
            Ui.Orange = Color.FromArgb(255, 185, 95);
            Ui.Red = Color.FromArgb(255, 100, 130);
            Ui.GradTop = Color.FromArgb(96, 42, 112);
            Ui.Edge = Color.FromArgb(200, 110, 180);
        }
    }

    // Pétales de cerisier qui tombent en tournoyant (dessinés par la zone qui les héberge).
    class Sakura
    {
        class Petal { public float X, Y, VX, VY, A, VA, S; public int Tone; }
        readonly List<Petal> petals = new List<Petal>();
        readonly Random rnd = new Random();
        static readonly Color[] Tones = { Color.FromArgb(255, 183, 213), Color.FromArgb(255, 150, 196), Color.FromArgb(255, 214, 232) };
        readonly int count;

        public Sakura(int count) { this.count = count; }

        Petal New(Size area, bool anywhere)
        {
            var p = new Petal();
            p.X = (float)(rnd.NextDouble() * (area.Width + 200) - 200);
            p.Y = anywhere ? (float)(rnd.NextDouble() * area.Height) : -Ui.S(10);
            p.VX = 0.4f + (float)rnd.NextDouble() * 0.9f;
            p.VY = 0.25f + (float)rnd.NextDouble() * 0.5f;
            p.A = (float)(rnd.NextDouble() * 360);
            p.VA = (float)(rnd.NextDouble() * 4 - 2);
            p.S = Ui.S(5) + (float)rnd.NextDouble() * Ui.S(5);
            p.Tone = rnd.Next(Tones.Length);
            return p;
        }

        public void Step(Size area)
        {
            while (petals.Count < count) petals.Add(New(area, true));
            for (int i = 0; i < petals.Count; i++)
            {
                Petal p = petals[i];
                p.X += p.VX * Ui.K; p.Y += p.VY * Ui.K; p.A += p.VA;
                p.X += (float)Math.Sin(p.Y / 9f) * 0.3f;
                if (p.Y > area.Height + Ui.S(10) || p.X > area.Width + Ui.S(10)) petals[i] = New(area, false);
            }
        }

        public void Draw(Graphics g)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Petal p in petals)
            {
                g.ResetTransform();
                g.TranslateTransform(p.X, p.Y);
                g.RotateTransform(p.A);
                using (var b = new SolidBrush(Color.FromArgb(200, Tones[p.Tone])))
                    g.FillEllipse(b, -p.S / 2, -p.S / 4, p.S, p.S / 2);
                using (var b = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                    g.FillEllipse(b, -p.S / 4, -p.S / 8, p.S / 3, p.S / 6);
            }
            g.Restore(st);
        }
    }
}
