using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SteamSwitcher
{
    enum Effet { Aucun, Petales, Neige, Bulles, Braises, Lucioles }

    // Un thème : nom, couleurs, petit effet animé dans la barre du haut et les fenêtres.
    class Theme
    {
        public string Id, Nom, Desc;
        public Effet Effet;
        // Couleurs de base (les autres en sont tirées). Le thème « defaut » garde les couleurs d'origine.
        public Color Fond, Panneau, Carte, Bord, Accent, Texte, Gris;
        public Color Vert = Color.FromArgb(110, 215, 110), Or = Color.FromArgb(240, 190, 70);
    }

    // Thèmes au choix dans Options, gardés dans theme.txt (propre à ce PC), appliqués au lancement.
    static class Themes
    {
        public static readonly List<Theme> All = new List<Theme>();
        public static Theme Current;
        static string FilePath { get { return Path.Combine(App.LocalDir, "theme.txt"); } }

        static Theme T(string id, string nom, string desc, Effet e, Color fond, Color panneau, Color carte, Color bord, Color accent, Color texte, Color gris)
        {
            var t = new Theme();
            t.Id = id; t.Nom = nom; t.Desc = desc; t.Effet = e;
            t.Fond = fond; t.Panneau = panneau; t.Carte = carte; t.Bord = bord; t.Accent = accent; t.Texte = texte; t.Gris = gris;
            All.Add(t);
            return t;
        }
        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        static Themes()
        {
            // Couleurs d'origine (lues avant tout changement, pour l'aperçu dans Options)
            T("defaut", "Steam", "Le thème d'origine", Effet.Aucun, Epic.Win, Epic.Panel, Epic.Card, Epic.Border, Epic.Blue, Epic.Text, Epic.Dim);
            T("weeb", "Weeb ✿", "Rose sakura, pétales", Effet.Petales,
                C(22, 14, 32), C(34, 22, 48), C(52, 34, 72), C(82, 54, 108), C(255, 110, 185), C(255, 240, 250), C(205, 172, 215));
            T("minuit", "Minuit", "Noir profond, violet", Effet.Aucun,
                C(6, 6, 9), C(13, 13, 18), C(24, 24, 32), C(40, 40, 52), C(140, 110, 255), C(240, 240, 250), C(150, 150, 168));
            T("hiver", "Hiver", "Bleu glacier, neige", Effet.Neige,
                C(14, 20, 30), C(22, 31, 45), C(34, 47, 66), C(54, 72, 98), C(110, 190, 255), C(240, 247, 255), C(160, 178, 200));
            T("ocean", "Océan", "Bleu-vert, bulles", Effet.Bulles,
                C(6, 18, 28), C(10, 28, 42), C(16, 42, 60), C(28, 64, 86), C(20, 180, 195), C(230, 250, 252), C(140, 180, 190));
            T("foret", "Forêt", "Vert sombre, lucioles", Effet.Lucioles,
                C(10, 18, 13), C(16, 28, 21), C(26, 43, 33), C(42, 66, 52), C(60, 175, 100), C(236, 246, 238), C(150, 175, 158));
            T("lave", "Lave", "Rouge-orange, braises", Effet.Braises,
                C(20, 10, 9), C(32, 16, 13), C(50, 26, 21), C(80, 40, 32), C(235, 85, 40), C(255, 242, 236), C(200, 160, 150));
            Current = All[0];
        }

        public static void Load()
        {
            string id = "defaut";
            try { if (File.Exists(FilePath)) id = File.ReadAllText(FilePath).Trim(); } catch { }
            Use(id);
        }

        public static void Save(string id)
        {
            Directory.CreateDirectory(App.LocalDir);
            File.WriteAllText(FilePath, id);
        }

        public static Theme Find(string id)
        {
            foreach (Theme t in All) if (t.Id == id) return t;
            return All[0];
        }

        // Au lancement (et pour l'aperçu) : avant de créer les fenêtres.
        public static void Use(string id)
        {
            Current = Find(id);
            if (Current.Id != "defaut") Apply(Current);
        }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        static void Apply(Theme t)
        {
            // Bibliothèque (palette façon Epic)
            Epic.Win = t.Fond;
            Epic.Panel = t.Panneau;
            Epic.Card = t.Carte;
            Epic.Border = t.Bord;
            Epic.Pill = Mix(t.Carte, t.Accent, 0.22f);
            Epic.PillHover = Mix(t.Panneau, t.Carte, 0.7f);
            Epic.Text = t.Texte;
            Epic.Dim = t.Gris;
            Epic.Blue = t.Accent;
            Epic.Green = t.Vert;
            Epic.Gold = t.Or;
            // Fenêtres (palette façon Steam)
            Ui.Header = t.Fond;
            Ui.Bg = t.Panneau;
            Ui.BgDeep = Mix(t.Fond, t.Panneau, 0.5f);
            Ui.Card = t.Carte;
            Ui.CardHover = Mix(t.Carte, t.Accent, 0.25f);
            Ui.Field = Mix(t.Carte, t.Bord, 0.5f);
            Ui.Accent = Mix(t.Accent, Color.White, 0.35f);
            Ui.Blue = t.Accent;
            Ui.Primary = Mix(t.Accent, Color.Black, 0.3f);
            Ui.Text = Mix(t.Texte, t.Gris, 0.25f);
            Ui.Bright = t.Texte;
            Ui.Dim = t.Gris;
            Ui.Green = t.Vert;
            Ui.GradTop = Mix(t.Panneau, t.Accent, 0.3f);
            Ui.Edge = Mix(t.Bord, t.Accent, 0.6f);
            if (t.Id == "weeb")
            {
                Ui.Online = Color.FromArgb(160, 220, 255);
                Ui.Orange = Color.FromArgb(255, 185, 95);
                Ui.Red = Color.FromArgb(255, 100, 130);
                Ui.Green = Color.FromArgb(120, 225, 160);
                Epic.Green = Color.FromArgb(120, 230, 170);
                Epic.Gold = Color.FromArgb(255, 205, 100);
            }
        }
    }

    // Petits textes du thème weeb
    static class Weeb
    {
        public static bool On { get { return Themes.Current != null && Themes.Current.Id == "weeb"; } }
        public static string T(string normal, string weeb) { return On ? weeb : normal; }
    }

    // Effet animé du thème : pétales, neige, bulles, braises ou lucioles. Dessiné par la zone qui l'héberge.
    class Particules
    {
        class P { public float X, Y, VX, VY, A, VA, S, Phase; public int Tone; }
        readonly List<P> list = new List<P>();
        readonly Random rnd = new Random();
        readonly int count;
        readonly Effet effet;
        int tick;

        public Particules(Effet e, int count) { effet = e; this.count = count; }

        // null si le thème n'a pas d'effet
        public static Particules Pour(int count)
        {
            Theme t = Themes.Current;
            if (t == null || t.Effet == Effet.Aucun) return null;
            return new Particules(t.Effet, t.Effet == Effet.Lucioles ? count * 2 / 3 : count);
        }

        bool Monte { get { return effet == Effet.Bulles || effet == Effet.Braises; } }

        P New(Size area, bool anywhere)
        {
            var p = new P();
            p.X = (float)(rnd.NextDouble() * area.Width);
            p.Y = anywhere ? (float)(rnd.NextDouble() * area.Height) : (Monte ? area.Height + Ui.S(8) : -Ui.S(10));
            p.A = (float)(rnd.NextDouble() * 360);
            p.VA = (float)(rnd.NextDouble() * 4 - 2);
            p.Phase = (float)(rnd.NextDouble() * Math.PI * 2);
            p.Tone = rnd.Next(3);
            switch (effet)
            {
                case Effet.Petales:
                    if (!anywhere) p.X = (float)(rnd.NextDouble() * (area.Width + 200) - 200);
                    p.VX = 0.4f + (float)rnd.NextDouble() * 0.9f; p.VY = 0.25f + (float)rnd.NextDouble() * 0.5f;
                    p.S = Ui.S(5) + (float)rnd.NextDouble() * Ui.S(5); break;
                case Effet.Neige:
                    p.VX = 0.1f; p.VY = 0.3f + (float)rnd.NextDouble() * 0.5f;
                    p.S = Ui.S(2) + (float)rnd.NextDouble() * Ui.S(3); break;
                case Effet.Bulles:
                    p.VX = 0; p.VY = -(0.3f + (float)rnd.NextDouble() * 0.5f);
                    p.S = Ui.S(3) + (float)rnd.NextDouble() * Ui.S(6); break;
                case Effet.Braises:
                    p.VX = (float)(rnd.NextDouble() * 0.4 - 0.2); p.VY = -(0.4f + (float)rnd.NextDouble() * 0.7f);
                    p.S = Ui.S(2) + (float)rnd.NextDouble() * Ui.S(2); break;
                default: // Lucioles : errent sur place
                    p.VX = (float)(rnd.NextDouble() * 0.6 - 0.3); p.VY = (float)(rnd.NextDouble() * 0.4 - 0.2);
                    p.S = Ui.S(2) + (float)rnd.NextDouble() * Ui.S(2); break;
            }
            return p;
        }

        public void Step(Size area)
        {
            tick++;
            while (list.Count < count) list.Add(New(area, true));
            for (int i = 0; i < list.Count; i++)
            {
                P p = list[i];
                p.X += p.VX * Ui.K; p.Y += p.VY * Ui.K; p.A += p.VA;
                if (effet == Effet.Petales || effet == Effet.Neige) p.X += (float)Math.Sin(p.Y / 9f + p.Phase) * 0.3f;
                else if (Monte) p.X += (float)Math.Sin(p.Y / 12f + p.Phase) * 0.25f;
                else if (tick % 40 == i % 40) { p.VX = (float)(rnd.NextDouble() * 0.6 - 0.3); p.VY = (float)(rnd.NextDouble() * 0.4 - 0.2); }
                bool dehors;
                if (effet == Effet.Lucioles) dehors = p.X < -10 || p.Y < -10 || p.X > area.Width + 10 || p.Y > area.Height + 10;
                else if (Monte) dehors = p.Y < -Ui.S(10);
                else dehors = p.Y > area.Height + Ui.S(10) || p.X > area.Width + Ui.S(10);
                if (dehors) list[i] = New(area, effet == Effet.Lucioles);
            }
        }

        static readonly Color[] Rose = { Color.FromArgb(255, 183, 213), Color.FromArgb(255, 150, 196), Color.FromArgb(255, 214, 232) };
        static readonly Color[] Feu = { Color.FromArgb(255, 150, 40), Color.FromArgb(255, 90, 30), Color.FromArgb(255, 210, 90) };

        public void Draw(Graphics g)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (P p in list)
            {
                g.ResetTransform();
                g.TranslateTransform(p.X, p.Y);
                float s = p.S;
                switch (effet)
                {
                    case Effet.Petales:
                        g.RotateTransform(p.A);
                        using (var b = new SolidBrush(Color.FromArgb(200, Rose[p.Tone]))) g.FillEllipse(b, -s / 2, -s / 4, s, s / 2);
                        using (var b = new SolidBrush(Color.FromArgb(120, 255, 255, 255))) g.FillEllipse(b, -s / 4, -s / 8, s / 3, s / 6);
                        break;
                    case Effet.Neige:
                        using (var b = new SolidBrush(Color.FromArgb(60, 255, 255, 255))) g.FillEllipse(b, -s, -s, s * 2, s * 2);
                        using (var b = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) g.FillEllipse(b, -s / 2, -s / 2, s, s);
                        break;
                    case Effet.Bulles:
                        using (var pen = new Pen(Color.FromArgb(150, 170, 240, 255), 1.2f)) g.DrawEllipse(pen, -s / 2, -s / 2, s, s);
                        using (var b = new SolidBrush(Color.FromArgb(150, 255, 255, 255))) g.FillEllipse(b, -s / 4, -s / 3, s / 4, s / 4);
                        break;
                    case Effet.Braises:
                        int fa = (int)(150 + 100 * Math.Sin(p.A / 20f + p.Phase));
                        using (var b = new SolidBrush(Color.FromArgb(Math.Max(0, fa / 3), Feu[p.Tone]))) g.FillEllipse(b, -s * 1.5f, -s * 1.5f, s * 3, s * 3);
                        using (var b = new SolidBrush(Color.FromArgb(Math.Max(40, Math.Min(255, fa)), Feu[p.Tone]))) g.FillEllipse(b, -s / 2, -s / 2, s, s);
                        break;
                    default:
                        int la = (int)(110 + 110 * Math.Sin(p.A / 15f + p.Phase));
                        if (la > 10)
                        {
                            using (var b = new SolidBrush(Color.FromArgb(la / 4, 210, 255, 120))) g.FillEllipse(b, -s * 2, -s * 2, s * 4, s * 4);
                            using (var b = new SolidBrush(Color.FromArgb(la, 230, 255, 150))) g.FillEllipse(b, -s / 2, -s / 2, s, s);
                        }
                        break;
                }
            }
            g.Restore(st);
        }
    }

    // Choix du thème dans Options : une carte par thème avec ses couleurs et son nom.
    class ThemePicker : Control
    {
        public string Selected;
        public event Action<string> Picked;
        readonly List<Rectangle> rects = new List<Rectangle>();
        int hot = -1;
        const int Cols = 4;

        public ThemePicker()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Selected = Themes.Current.Id;
            Cursor = Cursors.Hand;
            int rows = (Themes.All.Count + Cols - 1) / Cols;
            Size = new Size(Ui.S(4 * 118 + 3 * 8), rows * Ui.S(78) + (rows - 1) * Ui.S(8));
        }

        void Layout2()
        {
            rects.Clear();
            int w = (Width - (Cols - 1) * Ui.S(8)) / Cols, h = Ui.S(78);
            for (int i = 0; i < Themes.All.Count; i++)
                rects.Add(new Rectangle((i % Cols) * (w + Ui.S(8)), (i / Cols) * (h + Ui.S(8)), w, h));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = rects.FindIndex(r => r.Contains(e.Location));
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = rects.FindIndex(r => r.Contains(e.Location));
            if (i >= 0 && Themes.All[i].Id != Selected)
            {
                Selected = Themes.All[i].Id; Invalidate();
                if (Picked != null) Picked(Selected);
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Ui.Bg);
            Ui.Smooth(g);
            Layout2();
            for (int i = 0; i < Themes.All.Count; i++)
            {
                Theme t = Themes.All[i];
                Rectangle r = rects[i];
                bool sel = t.Id == Selected;
                using (GraphicsPath p = Ui.Round(r, Ui.S(8)))
                {
                    using (var b = new SolidBrush(t.Fond)) g.FillPath(b, p);
                    // Mini fenêtre : panneau, deux cartes, bouton à la couleur du thème
                    var pan = new Rectangle(r.X + Ui.S(8), r.Y + Ui.S(8), r.Width - Ui.S(16), Ui.S(34));
                    using (GraphicsPath pp = Ui.Round(pan, Ui.S(4))) using (var b = new SolidBrush(t.Panneau)) g.FillPath(b, pp);
                    for (int k = 0; k < 3; k++)
                    {
                        var c = new Rectangle(pan.X + Ui.S(5) + k * Ui.S(17), pan.Y + Ui.S(5), Ui.S(13), Ui.S(24));
                        using (var b = new SolidBrush(k == 0 ? t.Accent : t.Carte)) g.FillRectangle(b, c);
                    }
                    var btn = new Rectangle(pan.Right - Ui.S(30), pan.Bottom - Ui.S(13), Ui.S(24), Ui.S(8));
                    using (GraphicsPath bp = Ui.Round(btn, Ui.S(4))) using (var b = new SolidBrush(t.Accent)) g.FillPath(b, bp);
                    TextRenderer.DrawText(g, t.Nom, Epic.F(9f, true), new Rectangle(r.X + Ui.S(8), r.Y + Ui.S(46), r.Width - Ui.S(10), Ui.S(16)), t.Texte, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, t.Desc, Epic.F(7.5f, false), new Rectangle(r.X + Ui.S(8), r.Y + Ui.S(61), r.Width - Ui.S(10), Ui.S(14)), t.Gris, TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                    Color bord = sel ? t.Accent : i == hot ? Color.FromArgb(150, 255, 255, 255) : t.Bord;
                    using (var pen = new Pen(bord, sel ? Ui.S(2) : 1)) g.DrawPath(pen, p);
                }
                if (sel)
                {
                    var ck = new Rectangle(r.Right - Ui.S(22), r.Y + Ui.S(47), Ui.S(15), Ui.S(15));
                    using (var b = new SolidBrush(t.Accent)) g.FillEllipse(b, ck);
                    TextRenderer.DrawText(g, "✓", Epic.F(8f, true), ck, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
        }
    }
}
