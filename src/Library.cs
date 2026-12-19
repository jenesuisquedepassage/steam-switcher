using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace SteamSwitcher
{
    // Palette et icônes façon lanceur Epic (gris très sombre, cadres arrondis, bleu clair).
    static class Epic
    {
        public static Color Win = Color.FromArgb(16, 16, 20);
        public static Color Panel = Color.FromArgb(24, 24, 29);
        public static Color Card = Color.FromArgb(36, 36, 42);
        public static Color Border = Color.FromArgb(48, 48, 56);
        public static Color Pill = Color.FromArgb(50, 50, 58);
        public static Color PillHover = Color.FromArgb(40, 40, 47);
        public static Color Text = Color.FromArgb(245, 245, 247);
        public static Color Dim = Color.FromArgb(160, 160, 170);
        public static Color Blue = Color.FromArgb(38, 187, 255);
        public static Color Green = Color.FromArgb(100, 210, 70);
        public static Color Gold = Color.FromArgb(240, 190, 70);

        // Glyphes de la police d'icônes de Windows (Segoe Fluent Icons / MDL2 Assets).
        public const string GLibrary = "\uE8F1", GAdd = "\uE710", GSave = "\uE74E", GSettings = "\uE713", GSearch = "\uE721",
            GPeople = "\uE716", GMore = "\uE712", GPlay = "\uE768", GHistory = "\uE81C", GAddFriend = "\uE8FA", GDown = "\uE70D",
            GCloud = "\uE753", GBack = "\uE72B", GForward = "\uE72A", GDownload = "\uE896";

        static string iconFamily;
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static Font F(float size, bool bold)
        {
            string k = "t" + size + bold;
            Font f;
            if (!fonts.TryGetValue(k, out f)) { f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular); fonts[k] = f; }
            return f;
        }

        public static Font IconFont(float size)
        {
            if (iconFamily == null)
            {
                iconFamily = "Segoe UI Symbol";
                foreach (string n in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
                    using (var t = new Font(n, 10f)) if (t.Name == n) { iconFamily = n; break; }
            }
            string k = "i" + size;
            Font f;
            if (!fonts.TryGetValue(k, out f)) { f = new Font(iconFamily, size); fonts[k] = f; }
            return f;
        }

        public static void Icon(Graphics g, string glyph, float size, Rectangle r, Color c)
        {
            TextRenderer.DrawText(g, glyph, IconFont(size), r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        public static Color ColorOf(string s)
        {
            Color[] p = { Color.FromArgb(94, 168, 255), Color.FromArgb(146, 214, 92), Color.FromArgb(240, 160, 60), Color.FromArgb(214, 112, 214),
                          Color.FromArgb(90, 210, 190), Color.FromArgb(240, 105, 105), Color.FromArgb(160, 140, 255) };
            int h = 0; foreach (char c in s ?? "") h = h * 31 + c;
            return p[Math.Abs(h % p.Length)];
        }

        // Rond d'avatar : image, ou initiale sur fond de couleur ; pastille d'état en bas à droite.
        public static void Avatar(Graphics g, Rectangle ar, Image img, string name, Color? dot, Color under)
        {
            using (var clip = new GraphicsPath())
            {
                clip.AddEllipse(ar);
                if (img != null) { Region old = g.Clip; g.SetClip(clip, CombineMode.Intersect); Ui.DrawCover(g, img, ar); g.Clip = old; }
                else
                {
                    using (var b = new SolidBrush(ColorOf(name))) g.FillEllipse(b, ar);
                    string ini = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
                    TextRenderer.DrawText(g, ini, F(ar.Width > Ui.S(30) ? 12f : 8.5f, true), ar, Color.FromArgb(22, 22, 26), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }
            if (dot.HasValue)
            {
                int d = Math.Max(Ui.S(9), ar.Width / 3 - Ui.S(1));
                var dr = new Rectangle(ar.Right - d + Ui.S(1), ar.Bottom - d + Ui.S(1), d, d);
                using (var b = new SolidBrush(under)) g.FillEllipse(b, Rectangle.Inflate(dr, Ui.S(2), Ui.S(2)));
                using (var b = new SolidBrush(dot.Value)) g.FillEllipse(b, dr);
            }
        }

        public static Color Under(Control c) { return c.Parent != null ? c.Parent.BackColor : Panel; }
    }

    // Cadre arrondi à bordure fine (les deux grands panneaux d'Epic).
    class RoundPanel : Panel
    {
        public RoundPanel()
        {
            BackColor = Epic.Panel;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Epic.Under(this));
            Ui.Smooth(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Ui.Round(r, Ui.S(10)))
            {
                using (var b = new SolidBrush(Epic.Panel)) g.FillPath(b, p);
                using (var pen = new Pen(Epic.Border)) g.DrawPath(pen, p);
            }
        }
    }

    // Jaquette de jeu. Au survol (façon bibliothèque Steam) : la jaquette grossit un peu, cœur en haut à gauche,
    // rond du compte qui « pop », « ⋯ » en haut à droite, gros bouton bleu en bas, nom du jeu dans une bulle sous la jaquette.
    class CoverTile : Control
    {
        public Image Img;
        public string Title = "", Login = "", Badge = "";
        public bool Active, Plus, Favorite, CanFavorite;
        public int Status = -1;   // -1 = pas de barre (compte sans jeu)
        public event Action<CoverTile, bool> HoverChanged;

        public static readonly string[] StatusNames = { "Pas commencé", "En cours", "Terminé" };
        public static Color StatusColor(int s)
        {
            // pas commencé = gris (pas de barre), en cours = orange, terminé = vert
            return s == 1 ? Color.FromArgb(245, 150, 40) : s == 2 ? Color.FromArgb(90, 200, 80) : Color.FromArgb(130, 130, 140);
        }
        public object Account, Game;
        bool hover;
        string hot = "";
        Rectangle moreRect, heartRect, playRect;

        public CoverTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        public bool OnMore(Point p) { return hover && moreRect.Contains(p); }
        public bool OnHeart(Point p) { return hover && CanFavorite && heartRect.Contains(p); }

        // Animation du survol (0 → 1) : petit rebond du rond du compte, léger zoom de la jaquette.
        Timer anim;
        float pop;
        int dir;

        void Animate(int d)
        {
            dir = d;
            if (anim == null)
            {
                anim = new Timer();
                anim.Interval = 15;
                anim.Tick += delegate
                {
                    pop = Math.Max(0f, Math.Min(1f, pop + dir * 0.2f));   // ~80 ms
                    Invalidate();
                    if (pop <= 0f || pop >= 1f) anim.Stop();
                };
            }
            anim.Start();
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * (float)Math.Pow(x - 1, 3) + c1 * (float)Math.Pow(x - 1, 2);
        }

        protected override void Dispose(bool disposing) { if (disposing && anim != null) anim.Dispose(); base.Dispose(disposing); }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true; Animate(1); Invalidate();
            if (HoverChanged != null) HoverChanged(this, true);
            base.OnMouseEnter(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false; hot = ""; Animate(-1); Invalidate();
            if (HoverChanged != null) HoverChanged(this, false);
            base.OnMouseLeave(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            string h = moreRect.Contains(e.Location) ? "more" : CanFavorite && heartRect.Contains(e.Location) ? "heart" : playRect.Contains(e.Location) ? "play" : "";
            if (h != hot) { hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        static readonly ImageAttributes Faded = MakeFaded();
        static ImageAttributes MakeFaded()
        {
            var cm = new ColorMatrix(); cm.Matrix33 = 0.3f;
            var ia = new ImageAttributes(); ia.SetColorMatrix(cm);
            return ia;
        }

        // Petit bouton carré sombre et translucide (cœur, « ⋯ »).
        static void Square(Graphics g, Rectangle r, string glyph, Color glyphColor, bool on, float alpha)
        {
            using (GraphicsPath p = Ui.Round(r, Ui.S(5)))
            {
                using (var b = new SolidBrush(Color.FromArgb((int)((on ? 235 : 190) * alpha), on ? 70 : 34, on ? 74 : 38, on ? 84 : 46))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb((int)(110 * alpha), 255, 255, 255))) g.DrawPath(pen, p);
            }
            Epic.Icon(g, glyph, 13f, r, Color.FromArgb((int)(255 * alpha), glyphColor));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Epic.Under(this));
            Ui.Smooth(g);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.Round(r, Ui.S(6)))
            {
                if (Plus) { PaintPlus(g, path); return; }
                g.SetClip(path);
                using (var b = new LinearGradientBrush(r, Color.FromArgb(46, 46, 54), Color.FromArgb(26, 26, 32), 90f)) g.FillRectangle(b, r);
                // Pas de zoom au survol (retiré)
                int z = 0;
                Rectangle ir = Rectangle.Inflate(r, z, z * 3 / 2);
                if (Img != null)
                {
                    if (Img.Height >= Img.Width * 1.2) Ui.DrawCover(g, Img, ir);
                    else
                    {
                        float sc = Math.Max(ir.Width / (float)Img.Width, ir.Height / (float)Img.Height);
                        int w = (int)(Img.Width * sc), h = (int)(Img.Height * sc);
                        g.DrawImage(Img, new Rectangle(ir.X + (ir.Width - w) / 2, ir.Y + (ir.Height - h) / 2, w, h), 0, 0, Img.Width, Img.Height, GraphicsUnit.Pixel, Faded);
                        Ui.DrawFit(g, Img, new Rectangle(Ui.S(8) - z, Height / 4 - z, Width - Ui.S(16) + 2 * z, Height / 3 + z));
                        TextRenderer.DrawText(g, Title, Epic.F(11f, true), new Rectangle(Ui.S(10), Height * 2 / 3 - Ui.S(8), Width - Ui.S(20), Ui.S(50)),
                            Epic.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                    }
                }
                else
                    TextRenderer.DrawText(g, Title, Epic.F(13f, true), new Rectangle(Ui.S(12), 0, Width - Ui.S(24), Height),
                        Epic.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);

                int sq = Ui.S(38), m = Ui.S(10);
                heartRect = CanFavorite ? new Rectangle(m, m, sq, sq) : Rectangle.Empty;
                moreRect = new Rectangle(Width - m - sq, m, sq, sq);
                int pw = Math.Min(Width - Ui.S(28), Ui.S(150));
                playRect = new Rectangle((Width - pw) / 2, Height - Ui.S(48), pw, Ui.S(30));

                if (pop > 0f)
                {
                    // Ombre douce derrière le bouton, pour qu'il ressorte sur toutes les jaquettes
                    var shade = new Rectangle(0, Height * 3 / 5, Width, Height - Height * 3 / 5 + 1);
                    using (var b = new LinearGradientBrush(shade, Color.FromArgb(0, 8, 8, 12), Color.FromArgb((int)(170 * pop), 8, 8, 12), 90f)) g.FillRectangle(b, shade);
                    if (CanFavorite) Square(g, heartRect, Favorite ? "\uEB52" : "\uEB51", Favorite ? Color.FromArgb(255, 95, 125) : Color.White, hot == "heart", pop);
                    Square(g, moreRect, Epic.GMore, Color.White, hot == "more", pop);
                    // Bouton bleu qui monte en apparaissant
                    var pr = playRect; pr.Offset(0, (int)((1f - pop) * Ui.S(14)));
                    Color blue = hot == "play" ? ControlPaint.Light(Epic.Blue, 0.35f) : Epic.Blue;
                    using (GraphicsPath p = Ui.Round(pr, Ui.S(4)))
                    using (var b = new SolidBrush(Color.FromArgb((int)(255 * pop), blue))) g.FillPath(b, p);
                    string txt = Active ? "Relancer" : "Se connecter";
                    Font bf = Epic.F(9f, true);
                    Size ts = TextRenderer.MeasureText(txt, bf, Size.Empty, TextFormatFlags.NoPadding);
                    int ix = pr.X + (pr.Width - ts.Width - Ui.S(18)) / 2;
                    Color fg = Color.FromArgb((int)(255 * pop), 255, 255, 255);
                    Epic.Icon(g, Epic.GPlay, 8f, new Rectangle(ix, pr.Y, Ui.S(12), pr.Height), fg);
                    TextRenderer.DrawText(g, txt, bf, new Point(ix + Ui.S(18), pr.Y + (pr.Height - ts.Height) / 2), fg, TextFormatFlags.NoPadding);
                }

                // Rond du compte : seulement au survol, il « pop » à droite du cœur.
                int full = Ui.S(26);
                int bx = (CanFavorite ? heartRect.Right + Ui.S(8) : m) + full / 2, cy = m + sq / 2;
                float popSc = dir > 0 ? EaseOutBack(pop) : pop;
                int bs = (int)(full * popSc);
                if (pop > 0f && bs > Ui.S(4))
                {
                    int ox = (int)((1f - pop) * -Ui.S(10));
                    var br = new Rectangle(bx - bs / 2 + ox, cy - bs / 2, bs, bs);
                    using (var b = new SolidBrush(Color.FromArgb((int)(200 * pop), 16, 16, 20))) g.FillEllipse(b, Rectangle.Inflate(br, Ui.S(2), Ui.S(2)));
                    Epic.Avatar(g, br, null, bs > Ui.S(16) ? Badge : "", null, Color.Black);
                }
                if (Active)
                {
                    // « Connecté » : en haut à gauche, puis sous le cœur pendant le survol
                    var ar = new Rectangle(m, m + (int)((sq + Ui.S(8)) * Math.Min(1f, pop)), Ui.S(86), Ui.S(22));
                    using (GraphicsPath p = Ui.Round(ar, Ui.S(11)))
                    using (var b = new SolidBrush(Color.FromArgb(225, 16, 16, 20))) g.FillPath(b, p);
                    using (var b = new SolidBrush(Epic.Green)) g.FillEllipse(b, ar.X + Ui.S(9), ar.Y + Ui.S(7), Ui.S(8), Ui.S(8));
                    TextRenderer.DrawText(g, "Connecté", Epic.F(8.5f, true), new Rectangle(ar.X + Ui.S(20), ar.Y, ar.Width - Ui.S(22), ar.Height),
                        Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                // Barre du statut : rien = pas commencé, orange = en cours, vert = terminé.
                if (Status > 0)
                {
                    int bh = Ui.S(5);
                    using (var b = new SolidBrush(StatusColor(Status))) g.FillRectangle(b, 0, Height - bh, Width, bh);
                }
                g.ResetClip();
                if (pop > 0f) using (var pen = new Pen(Color.FromArgb((int)(150 * pop), 255, 255, 255), Ui.S(2))) g.DrawPath(pen, path);
            }
        }

        void PaintPlus(Graphics g, GraphicsPath path)
        {
            using (var b = new SolidBrush(hover ? Epic.Card : Color.FromArgb(30, 30, 36))) g.FillPath(b, path);
            using (var pen = new Pen(hover ? Epic.Blue : Epic.Border, 1.5f) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, path);
            var c = new Rectangle(Width / 2 - Ui.S(26), Height / 2 - Ui.S(42), Ui.S(52), Ui.S(52));
            using (var b = new SolidBrush(hover ? Epic.Blue : Epic.Pill)) g.FillEllipse(b, c);
            Epic.Icon(g, Epic.GAdd, 16f, c, hover ? Color.FromArgb(10, 10, 14) : Color.White);
            TextRenderer.DrawText(g, "Ajouter un compte", Epic.F(10f, true), new Rectangle(0, c.Bottom + Ui.S(12), Width, Ui.S(24)),
                hover ? Color.White : Epic.Dim, TextFormatFlags.HorizontalCenter);
        }
    }

    // Grille qui s'adapte à la largeur, jaquettes au format 3:4 comme chez Epic.
    class CoverGrid : Panel
    {
        public int MinTile = 165, Gap = 14, Pad = 22;
        public Label Empty;

        public CoverGrid()
        {
            AutoScroll = true;
            DoubleBuffered = true;
            BackColor = Epic.Panel;
            Ui.DarkScroll(this);
            Resize += delegate { Arrange(); };
            ControlAdded += delegate(object s, ControlEventArgs e)
            {
                var t = e.Control as CoverTile;
                if (t != null) t.HoverChanged += OnTileHover;
            };
            Scroll += delegate { HideTip(); };
            MouseWheel += delegate { HideTip(); };
            HandleDestroyed += delegate { if (tip != null) tip.Dispose(); };
        }

        // Bulle avec le nom du jeu, sous la jaquette survolée (comme dans Steam) : petite fenêtre flottante sans focus.
        TipForm tip;

        void HideTip() { if (tip != null && tip.Visible) tip.Hide(); }

        // Retire les jaquettes.
        public void ClearTiles()
        {
            HideTip();
            var old = new List<Control>();
            foreach (Control c in Controls) old.Add(c);
            foreach (Control c in old) { Controls.Remove(c); c.Dispose(); }
        }

        void OnTileHover(CoverTile t, bool on)
        {
            if (!on || t.Plus) { HideTip(); return; }
            if (tip == null || tip.IsDisposed) tip = new TipForm();
            tip.Content.Text = t.Title;
            tip.Content.Sub = t.Login;
            Size s = tip.Content.Measure();
            Point tl = t.PointToScreen(Point.Empty);
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int x = tl.X + (t.Width - s.Width) / 2;
            x = Math.Max(wa.Left + Ui.S(4), Math.Min(x, wa.Right - s.Width - Ui.S(4)));
            int y = tl.Y + t.Height + Ui.S(6);
            if (y + s.Height > wa.Bottom) y = tl.Y - s.Height - Ui.S(6);
            tip.Bounds = new Rectangle(x, y, s.Width, s.Height);
            tip.Content.Invalidate();
            Form owner = FindForm();
            if (!tip.Visible) { if (owner != null && tip.Owner != owner) tip.Owner = owner; tip.Show(); }
        }

        public void Arrange()
        {
            int pad = Ui.S(Pad), gap = Ui.S(Gap), min = Ui.S(MinTile);
            int avail = ClientSize.Width - 2 * pad;
            if (avail < min) avail = min;
            int cols = Math.Max(1, (avail + gap) / (min + gap));
            int w = (avail - gap * (cols - 1)) / cols;
            int h = w * 4 / 3;
            Point o = AutoScrollPosition;
            SuspendLayout();
            int i = 0;
            foreach (Control c in Controls)
            {
                if (!(c is CoverTile)) continue;
                c.Bounds = new Rectangle(pad + (i % cols) * (w + gap) + o.X, Ui.S(4) + (i / cols) * (h + gap) + o.Y, w, h);
                i++;
            }
            if (Empty != null) Empty.Location = new Point(pad + o.X, Ui.S(16) + o.Y);
            AutoScrollMargin = new Size(0, pad);
            ResumeLayout();
        }
    }

    // Fenêtre flottante de la bulle : ne prend jamais le focus, ne va pas dans la barre des tâches.
    class TipForm : Form
    {
        public readonly NameTip Content = new NameTip();

        public TipForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Epic.Panel;
            Content.Dock = DockStyle.Fill;
            Controls.Add(Content);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020; // NOACTIVATE | TOOLWINDOW | TRANSPARENT (la souris passe à travers)
                return p;
            }
        }
    }

    // Bulle sombre : nom du jeu en blanc, compte + statut en gris dessous.
    class NameTip : Control
    {
        public string Sub = "";

        public NameTip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public Size Measure()
        {
            Size a = TextRenderer.MeasureText(Text ?? "", Epic.F(10f, true), Size.Empty, TextFormatFlags.NoPadding);
            Size b = TextRenderer.MeasureText(Sub ?? "", Epic.F(8.5f, false), Size.Empty, TextFormatFlags.NoPadding);
            int w = Math.Min(Ui.S(340), Math.Max(a.Width, b.Width) + Ui.S(24));
            return new Size(w, a.Height + (Sub.Length > 0 ? b.Height + Ui.S(3) : 0) + Ui.S(16));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Epic.Under(this));
            Ui.Smooth(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Ui.Round(r, Ui.S(4)))
            {
                using (var b = new SolidBrush(Color.FromArgb(28, 30, 36))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(70, 74, 84))) g.DrawPath(pen, p);
            }
            var tf = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            Size a = TextRenderer.MeasureText(Text ?? "", Epic.F(10f, true), Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Text, Epic.F(10f, true), new Rectangle(Ui.S(12), Ui.S(8), Width - Ui.S(24), a.Height), Color.White, tf);
            if (Sub.Length > 0)
                TextRenderer.DrawText(g, Sub, Epic.F(8.5f, false), new Rectangle(Ui.S(12), Ui.S(8) + a.Height + Ui.S(3), Width - Ui.S(24), Ui.S(18)), Epic.Dim, tf);
        }
    }

    // Ligne de la liste des comptes (comme la liste d'amis).
    class AccountRow : Control
    {
        public Image Avatar;
        public string Name1 = "", Sub = "";
        public bool Active, Principal;
        public object Account;
        bool hover;

        public AccountRow()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Ui.S(54);
            Cursor = Cursors.Hand;
            Margin = new Padding(Ui.S(10), 0, Ui.S(10), 0);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color under = Epic.Under(this);
            g.Clear(under);
            Ui.Smooth(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (hover) { using (GraphicsPath p = Ui.Round(r, Ui.S(8))) using (var b = new SolidBrush(Epic.Card)) g.FillPath(b, p); under = Epic.Card; }
            int av = Ui.S(40);
            var ar = new Rectangle(Ui.S(10), (Height - av) / 2, av, av);
            Epic.Avatar(g, ar, Avatar, Name1, Active ? Epic.Green : Color.FromArgb(90, 90, 100), under);
            int x = ar.Right + Ui.S(12), right = Width - Ui.S(hover ? 46 : 10);
            var tf = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Name1, Epic.F(10f, true), new Rectangle(x, Height / 2 - Ui.S(18), right - x, Ui.S(20)), Epic.Text, tf);
            TextRenderer.DrawText(g, Sub, Epic.F(8.5f, false), new Rectangle(x, Height / 2 + Ui.S(2), right - x, Ui.S(18)), Active ? Epic.Green : Epic.Dim, tf);
            if (hover)
            {
                var pr = new Rectangle(Width - Ui.S(40), (Height - Ui.S(30)) / 2, Ui.S(30), Ui.S(30));
                using (var b = new SolidBrush(Epic.Blue)) g.FillEllipse(b, pr);
                Epic.Icon(g, Epic.GPlay, 9f, new Rectangle(pr.X + Ui.S(1), pr.Y, pr.Width, pr.Height), Color.FromArgb(10, 10, 14));
            }
        }
    }

    // Sous-titre de la liste : « PRINCIPAUX (2) ».
    class ListTitle : Control
    {
        public string Count = "";
        public ListTitle(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Ui.S(30);
            Margin = new Padding(Ui.S(10), Ui.S(6), Ui.S(10), 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Epic.Under(this));
            Font f = Epic.F(8.5f, true);
            int x = Ui.S(10);
            TextRenderer.DrawText(g, Text, f, new Point(x, Ui.S(10)), Epic.Dim, TextFormatFlags.NoPadding);
            x += TextRenderer.MeasureText(Text, f, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(6);
            if (Count.Length > 0) TextRenderer.DrawText(g, Count, f, new Point(x, Ui.S(10)), Color.FromArgb(110, 110, 120), TextFormatFlags.NoPadding);
        }
    }

    // Panneau de droite (toujours affiché) : onglet « Comptes », compte connecté, bouton d'ajout, liste.
    class AccountsPanel : RoundPanel
    {
        public readonly FlowLayoutPanel List;
        public event Action AddClicked, SearchClicked;
        public event Action<Point> MoreClicked;
        public Image ConnImage;
        public string ConnName = "Personne", ConnSub = "Steam est fermé";
        public bool Connected;
        Rectangle moreRect, addRect, addIcon, searchIcon;
        string hot = "";
        const int Top0 = 262;

        public AccountsPanel()
        {
            Padding = new Padding(Ui.S(2), Ui.S(Top0), Ui.S(4), Ui.S(10));
            List = new FlowLayoutPanel();
            List.Dock = DockStyle.Fill;
            List.FlowDirection = FlowDirection.TopDown;
            List.WrapContents = false;
            List.AutoScroll = true;
            List.BackColor = Epic.Panel;
            Ui.DarkScroll(List);
            List.Resize += delegate { FitRows(); };
            Controls.Add(List);
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                string h = moreRect.Contains(e.Location) ? "more" : addRect.Contains(e.Location) ? "add" : addIcon.Contains(e.Location) ? "addi" : searchIcon.Contains(e.Location) ? "search" : "";
                if (h != hot) { hot = h; Cursor = h != "" ? Cursors.Hand : Cursors.Default; Invalidate(); }
            };
            MouseLeave += delegate { hot = ""; Invalidate(); };
            MouseClick += delegate(object s, MouseEventArgs e)
            {
                if ((addRect.Contains(e.Location) || addIcon.Contains(e.Location)) && AddClicked != null) AddClicked();
                else if (searchIcon.Contains(e.Location) && SearchClicked != null) SearchClicked();
                else if (moreRect.Contains(e.Location) && Connected && MoreClicked != null) MoreClicked(new Point(moreRect.X, moreRect.Bottom));
            };
        }

        public void FitRows()
        {
            int w = List.ClientSize.Width - Ui.S(20);
            foreach (Control c in List.Controls) c.Width = w;
        }

        void Square(Graphics g, Rectangle r, string glyph, bool on)
        {
            using (GraphicsPath p = Ui.Round(r, Ui.S(8)))
            {
                using (var b = new SolidBrush(on ? Epic.Pill : Epic.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Epic.Border)) g.DrawPath(pen, p);
            }
            Epic.Icon(g, glyph, 11f, r, Color.White);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            int W = Width, x0 = Ui.S(18);
            // Onglet
            Epic.Icon(g, Epic.GPeople, 12f, new Rectangle(x0, Ui.S(18), Ui.S(22), Ui.S(26)), Color.White);
            TextRenderer.DrawText(g, "Comptes", Epic.F(11f, true), new Point(x0 + Ui.S(28), Ui.S(20)), Epic.Text, TextFormatFlags.NoPadding);
            int tw = TextRenderer.MeasureText("Comptes", Epic.F(11f, true), Size.Empty, TextFormatFlags.NoPadding).Width;
            using (var b = new SolidBrush(Epic.Blue)) g.FillRectangle(b, x0, Ui.S(48), tw + Ui.S(28), Ui.S(2));
            // Avatar du compte connecté (en haut à droite)
            var big = new Rectangle(W - Ui.S(58), Ui.S(12), Ui.S(40), Ui.S(40));
            Epic.Avatar(g, big, ConnImage, Connected ? ConnName : "?", Connected ? Epic.Green : Color.FromArgb(90, 90, 100), Epic.Panel);

            // Carte du compte connecté
            var card = new Rectangle(Ui.S(14), Ui.S(68), W - Ui.S(28), Ui.S(68));
            using (GraphicsPath p = Ui.Round(card, Ui.S(10))) using (var b = new SolidBrush(Epic.Card)) g.FillPath(b, p);
            var ar = new Rectangle(card.X + Ui.S(12), card.Y + (card.Height - Ui.S(42)) / 2, Ui.S(42), Ui.S(42));
            Epic.Avatar(g, ar, ConnImage, Connected ? ConnName : "?", Connected ? Epic.Green : Color.FromArgb(90, 90, 100), Epic.Card);
            int tx = ar.Right + Ui.S(12);
            var tf = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, ConnName, Epic.F(10.5f, true), new Rectangle(tx, card.Y + Ui.S(15), card.Right - tx - Ui.S(54), Ui.S(20)), Epic.Text, tf);
            TextRenderer.DrawText(g, ConnSub, Epic.F(8.5f, false), new Rectangle(tx, card.Y + Ui.S(37), card.Right - tx - Ui.S(54), Ui.S(18)), Connected ? Epic.Green : Epic.Dim, tf);
            moreRect = Connected ? new Rectangle(card.Right - Ui.S(46), card.Y + (card.Height - Ui.S(34)) / 2, Ui.S(34), Ui.S(34)) : Rectangle.Empty;
            if (Connected) Square(g, moreRect, Epic.GMore, hot == "more");

            // « + Ajouter un compte »
            addRect = new Rectangle(Ui.S(14), card.Bottom + Ui.S(10), W - Ui.S(28), Ui.S(40));
            using (GraphicsPath p = Ui.Round(addRect, Ui.S(8)))
            {
                using (var b = new SolidBrush(hot == "add" ? Epic.Pill : Epic.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Epic.Border)) g.DrawPath(pen, p);
            }
            string at = "Ajouter un compte";
            Size ats = TextRenderer.MeasureText(at, Epic.F(10f, true), Size.Empty, TextFormatFlags.NoPadding);
            int ax = addRect.X + (addRect.Width - ats.Width - Ui.S(24)) / 2;
            Epic.Icon(g, Epic.GAdd, 10f, new Rectangle(ax, addRect.Y, Ui.S(16), addRect.Height), Color.White);
            TextRenderer.DrawText(g, at, Epic.F(10f, true), new Point(ax + Ui.S(24), addRect.Y + (addRect.Height - ats.Height) / 2), Epic.Text, TextFormatFlags.NoPadding);

            using (var pen = new Pen(Epic.Border)) g.DrawLine(pen, Ui.S(14), addRect.Bottom + Ui.S(16), W - Ui.S(14), addRect.Bottom + Ui.S(16));

            // Titre « Comptes » + boutons
            int hy = addRect.Bottom + Ui.S(30);
            TextRenderer.DrawText(g, "Tous les comptes", Epic.F(13f, true), new Point(x0, hy + Ui.S(4)), Epic.Text, TextFormatFlags.NoPadding);
            searchIcon = new Rectangle(W - Ui.S(54), hy, Ui.S(38), Ui.S(38));
            addIcon = new Rectangle(searchIcon.X - Ui.S(46), hy, Ui.S(38), Ui.S(38));
            Square(g, addIcon, Epic.GAddFriend, hot == "addi");
            Square(g, searchIcon, Epic.GSearch, hot == "search");
        }
    }

    // Haut de la grille : onglets (tri), recherche en pastille, bouton bleu « + ».
    class LibraryBar : Panel
    {
        public readonly SteamField Search;
        public event Action<int> TabChanged;
        public event Action AddClicked;
        public string[] Tabs = { "Jeux", "Par compte", "Favoris", "Ajoutés récemment" };
        public int Selected;
        public string Count = "";
        readonly List<Rectangle> tabRects = new List<Rectangle>();
        Rectangle addRect;
        int hot = -2;

        public LibraryBar()
        {
            Dock = DockStyle.Top;
            Height = Ui.S(78);
            BackColor = Epic.Panel;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Search = new SteamField(280, false);
            Search.Fill = Epic.Panel;
            Search.Radius = 99;
            Search.Glyph = Epic.GSearch;
            Search.Size = new Size(Ui.S(280), Ui.S(40));
            Ui.Cue(Search.Box, "Chercher dans la bibliothèque");
            Controls.Add(Search);
            Resize += delegate { Place(); };
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                int h = addRect.Contains(e.Location) ? -1 : tabRects.FindIndex(r => r.Contains(e.Location));
                if (h == -1 && !addRect.Contains(e.Location)) h = -2;
                if (h != hot) { hot = h; Cursor = h != -2 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            };
            MouseLeave += delegate { hot = -2; Invalidate(); };
            MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (addRect.Contains(e.Location)) { if (AddClicked != null) AddClicked(); return; }
                int i = tabRects.FindIndex(r => r.Contains(e.Location));
                if (i >= 0 && i != Selected) { Selected = i; Invalidate(); if (TabChanged != null) TabChanged(i); }
            };
        }

        int TabsRight()
        {
            int x = Ui.S(26);
            foreach (string t in Tabs) x += TextRenderer.MeasureText(t, Epic.F(10.5f, false), Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(24);
            return x;
        }

        void Place()
        {
            int right = Width - Ui.S(22);
            addRect = new Rectangle(right - Ui.S(42), (Height - Ui.S(42)) / 2 + Ui.S(4), Ui.S(42), Ui.S(42));
            int sw = Math.Max(Ui.S(150), Math.Min(Ui.S(300), addRect.X - Ui.S(14) - TabsRight()));
            Search.Size = new Size(sw, Ui.S(40));
            Search.Location = new Point(addRect.X - Ui.S(12) - sw, (Height - Search.Height) / 2 + Ui.S(4));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            tabRects.Clear();
            int x = Ui.S(26), y = Height / 2 - Ui.S(6);
            for (int i = 0; i < Tabs.Length; i++)
            {
                Font f = Epic.F(10.5f, false);
                Size s = TextRenderer.MeasureText(Tabs[i], f, Size.Empty, TextFormatFlags.NoPadding);
                if (x + s.Width > Search.Left - Ui.S(8)) break;
                tabRects.Add(new Rectangle(x - Ui.S(6), y - Ui.S(10), s.Width + Ui.S(12), s.Height + Ui.S(24)));
                bool sel = i == Selected;
                Color c = sel || hot == i ? Epic.Text : Epic.Dim;
                TextRenderer.DrawText(g, Tabs[i], f, new Point(x, y), c, TextFormatFlags.NoPadding);
                if (sel) using (var b = new SolidBrush(Epic.Blue)) g.FillRectangle(b, x, y + s.Height + Ui.S(8), s.Width, Ui.S(2));
                if (sel && Count.Length > 0 && x + s.Width + Ui.S(40) < Search.Left)
                    TextRenderer.DrawText(g, Count, Epic.F(8.5f, false), new Point(x + s.Width + Ui.S(5), y + Ui.S(2)), Epic.Dim, TextFormatFlags.NoPadding);
                x += s.Width + Ui.S(24) + (sel && Count.Length > 0 ? Ui.S(22) : 0);
            }
            using (var b = new SolidBrush(hot == -1 ? ControlPaint.Light(Epic.Blue, 0.35f) : Epic.Blue)) g.FillEllipse(b, addRect);
            Epic.Icon(g, Epic.GAdd, 13f, addRect, Color.FromArgb(10, 10, 14));
        }
    }

    // Barre du bas : état de Steam à gauche, dernière sauvegarde au milieu, bouton « Sauvegarder » à droite.
    class StatusStrip2 : Control
    {
        public string TextLeft = "", TextMid = "";
        public Color Dot = Color.Gray;
        public event Action SaveClicked, UpdateClicked;
        public string NewVersion;   // non nul = une version plus récente existe
        Rectangle saveRect, updRect;
        bool saveHover, updHover;

        public StatusStrip2()
        {
            Dock = DockStyle.Bottom;
            Height = Ui.S(44);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = saveRect.Contains(e.Location), u = NewVersion != null && updRect.Contains(e.Location);
            if (h != saveHover || u != updHover) { saveHover = h; updHover = u; Cursor = h || u ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { saveHover = false; updHover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (saveRect.Contains(e.Location) && SaveClicked != null) SaveClicked();
            else if (NewVersion != null && updRect.Contains(e.Location) && UpdateClicked != null) UpdateClicked();
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Epic.Win);
            Ui.Smooth(g);
            int d = Ui.S(9);
            using (var b = new SolidBrush(Dot)) g.FillEllipse(b, Ui.S(26), (Height - d) / 2, d, d);
            Font f = Epic.F(9.5f, false);
            // Bouton à droite
            string st = "Sauvegarder maintenant";
            Size ss = TextRenderer.MeasureText(st, Epic.F(9f, false), Size.Empty, TextFormatFlags.NoPadding);
            saveRect = new Rectangle(Width - Ui.S(20) - ss.Width - Ui.S(42), (Height - Ui.S(28)) / 2, ss.Width + Ui.S(42), Ui.S(28));
            using (GraphicsPath p = Ui.Round(saveRect, Ui.S(14)))
            {
                using (var b = new SolidBrush(saveHover ? Color.FromArgb(70, 60, 30) : Color.FromArgb(46, 40, 24))) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(120, Epic.Gold))) g.DrawPath(pen, p);
            }
            Epic.Icon(g, Epic.GSave, 9f, new Rectangle(saveRect.X + Ui.S(10), saveRect.Y, Ui.S(18), saveRect.Height), Epic.Gold);
            TextRenderer.DrawText(g, st, Epic.F(9f, false), new Point(saveRect.X + Ui.S(32), saveRect.Y + (saveRect.Height - ss.Height) / 2), Epic.Gold, TextFormatFlags.NoPadding);
            // Numéro de version, et à côté la pastille « nouvelle version » s'il y en a une
            Font vf = Epic.F(8.5f, false);
            string vt = "v" + App.Version;
            Size vs = TextRenderer.MeasureText(vt, vf, Size.Empty, TextFormatFlags.NoPadding);
            int vx = saveRect.X - Ui.S(14) - vs.Width;
            TextRenderer.DrawText(g, vt, vf, new Point(vx, (Height - vs.Height) / 2), Epic.Dim, TextFormatFlags.NoPadding);
            int rightEdge = vx - Ui.S(10);
            if (NewVersion != null)
            {
                string ut = "Nouvelle version " + NewVersion;
                Font uf = Epic.F(8.5f, true);
                Size us = TextRenderer.MeasureText(ut, uf, Size.Empty, TextFormatFlags.NoPadding);
                updRect = new Rectangle(rightEdge - us.Width - Ui.S(34), (Height - Ui.S(26)) / 2, us.Width + Ui.S(34), Ui.S(26));
                using (GraphicsPath p = Ui.Round(updRect, Ui.S(13)))
                using (var b = new SolidBrush(updHover ? ControlPaint.Light(Epic.Green, 0.3f) : Epic.Green)) g.FillPath(b, p);
                Epic.Icon(g, Epic.GDownload, 8.5f, new Rectangle(updRect.X + Ui.S(8), updRect.Y, Ui.S(16), updRect.Height), Color.FromArgb(16, 30, 12));
                TextRenderer.DrawText(g, ut, uf, new Point(updRect.X + Ui.S(26), updRect.Y + (updRect.Height - us.Height) / 2), Color.FromArgb(16, 30, 12), TextFormatFlags.NoPadding);
                rightEdge = updRect.X - Ui.S(10);
            }
            // Gauche et milieu
            int third = Width / 3;
            TextRenderer.DrawText(g, TextLeft, f, new Rectangle(Ui.S(44), 0, third - Ui.S(30), Height), Epic.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            int midW = rightEdge - third;
            if (midW > Ui.S(120))
            {
                Size ms = TextRenderer.MeasureText(TextMid, f, Size.Empty, TextFormatFlags.NoPadding);
                int mx = third + Math.Max(0, (midW - ms.Width - Ui.S(26)) / 2);
                Epic.Icon(g, Epic.GCloud, 10f, new Rectangle(mx, 0, Ui.S(20), Height), Epic.Dim);
                TextRenderer.DrawText(g, TextMid, f, new Rectangle(mx + Ui.S(26), 0, midW - Ui.S(26), Height), Epic.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
    }
}
