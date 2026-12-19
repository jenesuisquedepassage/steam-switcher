using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SteamSwitcher
{
    // Couleurs et petits outils d'interface, dans l'esprit du client Steam.
    static class Ui
    {
        public static float K = 1f;
        public static int S(int v) { return (int)Math.Round(v * K); }

        public static Color Header = Color.FromArgb(23, 26, 33);       // #171a21
        public static Color Bg = Color.FromArgb(27, 40, 56);           // #1b2838
        public static Color BgDeep = Color.FromArgb(22, 32, 45);
        public static Color Card = Color.FromArgb(32, 46, 61);
        public static Color CardHover = Color.FromArgb(42, 71, 94);    // #2a475e
        public static Color Field = Color.FromArgb(50, 53, 60);        // champs de la fenêtre de connexion Steam
        public static Color Accent = Color.FromArgb(102, 192, 244);    // #66c0f4
        public static Color Blue = Color.FromArgb(26, 159, 255);       // #1a9fff
        public static Color Online = Color.FromArgb(87, 203, 222);     // #57cbde
        public static Color Primary = Color.FromArgb(43, 110, 160);
        public static Color Text = Color.FromArgb(199, 213, 224);      // #c7d5e0
        public static Color Bright = Color.FromArgb(235, 240, 245);
        public static Color Dim = Color.FromArgb(143, 152, 160);       // #8f98a0
        public static Color Green = Color.FromArgb(144, 186, 60);      // #90ba3c (en jeu)
        public static Color Orange = Color.FromArgb(240, 160, 60);
        public static Color Red = Color.FromArgb(230, 90, 80);
        public static Color GradTop = Color.FromArgb(42, 71, 94);       // haut des dégradés (fenêtres, popup)
        public static Color Edge = Color.FromArgb(62, 100, 130);        // bord de la popup de connexion

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        // Barre de titre Windows sombre, de la couleur de l'en-tête (Windows 11).
        public static void DarkTitle(Form f, Color caption)
        {
            f.HandleCreated += delegate
            {
                int on = 1;
                DwmSetWindowAttribute(f.Handle, 20, ref on, 4);
                int c = caption.R | (caption.G << 8) | (caption.B << 16);
                DwmSetWindowAttribute(f.Handle, 35, ref c, 4);
                DwmSetWindowAttribute(f.Handle, 34, ref c, 4);
                int t = Text.R | (Text.G << 8) | (Text.B << 16);
                DwmSetWindowAttribute(f.Handle, 36, ref t, 4);
            };
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string idList);

        // Barres de défilement sombres (Windows 10/11).
        public static void DarkScroll(Control c)
        {
            c.HandleCreated += delegate { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); };
        }

        public static void Cue(TextBox t, string text)
        {
            t.HandleCreated += delegate { SendMessage(t.Handle, 0x1501, (IntPtr)1, text); };
        }

        static Icon appIcon;
        public static Icon AppIcon
        {
            get
            {
                // Icône complète (toutes les tailles) embarquée dans l'exe : nette dans la barre des tâches.
                if (appIcon == null)
                    try
                    {
                        using (Stream s = typeof(Ui).Assembly.GetManifestResourceStream("icone.ico"))
                            if (s != null) appIcon = new Icon(s);
                    }
                    catch { }
                if (appIcon == null) try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                return appIcon;
            }
        }

        public static void Dark(Form f)
        {
            f.BackColor = Bg;
            f.ForeColor = Text;
            f.Font = new Font("Segoe UI", 9.5f);
            if (AppIcon != null) f.Icon = AppIcon;
            DarkTitle(f, Header);
        }

        public static SteamButton Btn(string text, bool primary) { return new SteamButton(text, primary ? SteamButton.Kind.Blue : SteamButton.Kind.Dark); }
        public static SteamButton GreenBtn(string text) { return new SteamButton(text, SteamButton.Kind.Green); }

        public static Label Lbl(string text, float size, bool bold, Color c)
        {
            var l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = c;
            l.BackColor = Color.Transparent;
            l.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            l.Margin = new Padding(S(4), S(6), S(4), S(2));
            return l;
        }

        public static SteamField Box(int width) { return new SteamField(width, false); }

        static Image logoImage;
        public static Image LogoImage
        {
            get
            {
                if (logoImage == null)
                    try
                    {
                        using (Stream s = typeof(Ui).Assembly.GetManifestResourceStream("logo.png"))
                            if (s != null) logoImage = new Bitmap(Image.FromStream(s));
                    }
                    catch { }
                return logoImage;
            }
        }

        // Lien ouvert par un clic sur le logo : lu dans lien-logo.txt à côté de l'exe (fichier local, jamais publié).
        // Pas de fichier = le clic sur le logo ne fait rien.
        public static string LogoUrl
        {
            get
            {
                try
                {
                    string p = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath), "lien-logo.txt");
                    if (!System.IO.File.Exists(p)) return "";
                    string s = System.IO.File.ReadAllText(p).Trim();
                    return s.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? s : "";
                }
                catch { return ""; }
            }
        }

        // Logo, avec « STEAM SWITCHER » à droite si demandé.
        public static void Logo(Graphics g, Rectangle lr, bool withName)
        {
            // Image du logo (banane + compteur), embarquée dans l'exe, en carré arrondi.
            Image img = LogoImage;
            if (img != null)
                using (GraphicsPath p = Round(lr, Math.Max(2, lr.Width / 5)))
                {
                    Region old = g.Clip;
                    g.SetClip(p, CombineMode.Intersect);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, lr);
                    g.Clip = old;
                }
            if (!withName) return;
            using (var f = new Font("Segoe UI", 13f, FontStyle.Bold))
            {
                int x = lr.Right + S(10);
                int y = lr.Y + (lr.Height - TextRenderer.MeasureText("S", f, Size.Empty, TextFormatFlags.NoPadding).Height) / 2;
                TextRenderer.DrawText(g, "STEAM", f, new Point(x, y), Bright, TextFormatFlags.NoPadding);
                x += TextRenderer.MeasureText("STEAM", f, Size.Empty, TextFormatFlags.NoPadding).Width + S(4);
                TextRenderer.DrawText(g, "SWITCHER", f, new Point(x, y), Accent, TextFormatFlags.NoPadding);
            }
        }

        public static FlowLayoutPanel Row()
        {
            var p = new FlowLayoutPanel();
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.WrapContents = false;
            p.Margin = new Padding(0);
            p.BackColor = Color.Transparent;
            return p;
        }

        public static FlowLayoutPanel Column()
        {
            var p = Row();
            p.FlowDirection = FlowDirection.TopDown;
            return p;
        }

        public static Image FromBytes(byte[] b)
        {
            if (b == null || b.Length == 0) return null;
            try
            {
                using (var ms = new MemoryStream(b))
                using (Image i = Image.FromStream(ms))
                    return new Bitmap(i);
            }
            catch { return null; }
        }

        public static Image FromBase64(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            try { return FromBytes(Convert.FromBase64String(s)); } catch { return null; }
        }

        public static Image Avatar(string steamId)
        {
            string p = Steam.AvatarPath(steamId);
            try { return p != null && File.Exists(p) ? FromBytes(File.ReadAllBytes(p)) : null; } catch { return null; }
        }

        public static void DrawFit(Graphics g, Image img, Rectangle area)
        {
            float r = Math.Min((float)area.Width / img.Width, (float)area.Height / img.Height);
            int w = (int)(img.Width * r), h = (int)(img.Height * r);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }

        // Remplit toute la zone (rognée) : pour les couvertures de jeu en portrait.
        public static void DrawCover(Graphics g, Image img, Rectangle area)
        {
            float r = Math.Max((float)area.Width / img.Width, (float)area.Height / img.Height);
            int w = (int)(img.Width * r), h = (int)(img.Height * r);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }

        public static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            if (rad <= 0) { p.AddRectangle(r); return p; }
            int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        // Pastille verte « ▶ SE CONNECTER » façon bouton Jouer de Steam.
        public static void PlayPill(Graphics g, Rectangle r, string text)
        {
            using (GraphicsPath p = Round(r, S(3)))
            using (var b = new LinearGradientBrush(r, Color.FromArgb(117, 176, 34), Color.FromArgb(88, 138, 27), 90f))
                g.FillPath(b, p);
            using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
            {
                int tri = S(8), cx = r.X + S(12), cy = r.Y + r.Height / 2;
                Size ts = TextRenderer.MeasureText(text, f);
                int total = tri + S(8) + ts.Width;
                cx = r.X + (r.Width - total) / 2;
                using (var b = new SolidBrush(Color.White))
                    g.FillPolygon(b, new[] { new Point(cx, cy - tri / 2 - S(1)), new Point(cx + tri, cy), new Point(cx, cy + tri / 2 + S(1)) });
                TextRenderer.DrawText(g, text, f, new Point(cx + tri + S(8), cy - ts.Height / 2), Color.White, TextFormatFlags.NoPadding);
            }
        }

        public static string Ago(long ticks)
        {
            if (ticks <= 0) return "jamais";
            TimeSpan t = DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc);
            if (t.TotalMinutes < 2) return "à l'instant";
            if (t.TotalHours < 1) return "il y a " + (int)t.TotalMinutes + " min";
            if (t.TotalDays < 1) return "il y a " + (int)t.TotalHours + " h";
            return "il y a " + (int)t.TotalDays + " j";
        }

        public static ContextMenuStrip Menu()
        {
            var m = new ContextMenuStrip();
            m.Renderer = new SteamMenuRenderer();
            m.ShowImageMargin = false;
            m.Font = new Font("Segoe UI", 9.5f);
            m.ForeColor = Color.FromArgb(220, 222, 223);
            m.Padding = new Padding(0, S(4), 0, S(4));
            return m;
        }
    }

    // Bouton plat à dégradé : vert (Jouer), bleu (Installer), sombre.
    class SteamButton : Button
    {
        public enum Kind { Green, Blue, Dark }
        public Kind Style;
        bool hover, down;

        public SteamButton(string text, Kind k)
        {
            Style = k;
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Segoe UI", 9.5f, k == Kind.Dark ? FontStyle.Regular : FontStyle.Bold);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Margin = new Padding(Ui.S(4));
            Cursor = Cursors.Hand;
            BackColor = Ui.Bg;
        }

        public override Size GetPreferredSize(Size proposed)
        {
            Size t = TextRenderer.MeasureText(Text, Font);
            return new Size(t.Width + Ui.S(28), Math.Max(t.Height + Ui.S(12), Ui.S(34)));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Color under = Parent == null ? Ui.Bg : Parent.BackColor;
            if (under.A < 255) under = Ui.Bg;
            g.Clear(under);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color top, bottom, text;
            if (Style == Kind.Green) { top = hover ? Color.FromArgb(142, 214, 41) : Color.FromArgb(117, 176, 34); bottom = hover ? Color.FromArgb(106, 166, 33) : Color.FromArgb(88, 138, 27); text = Color.White; }
            else if (Style == Kind.Blue) { top = hover ? Color.FromArgb(102, 204, 255) : Color.FromArgb(71, 191, 255); bottom = hover ? Color.FromArgb(42, 90, 224) : Color.FromArgb(26, 68, 194); text = Color.White; }
            else { top = bottom = hover ? Color.FromArgb(70, 77, 88) : Color.FromArgb(61, 68, 80); text = hover ? Color.White : Color.FromArgb(220, 222, 223); }
            if (down) { top = ControlPaint.Dark(top, 0.1f); bottom = ControlPaint.Dark(bottom, 0.1f); }
            if (!Enabled) { top = bottom = Color.FromArgb(50, 56, 64); text = Ui.Dim; }
            using (GraphicsPath p = Ui.Round(r, Ui.S(3)))
            using (var b = new LinearGradientBrush(r, top, bottom, 90f))
                g.FillPath(b, p);
            TextRenderer.DrawText(g, Text, Font, r, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255)))
                using (GraphicsPath p = Ui.Round(new Rectangle(1, 1, Width - 3, Height - 3), Ui.S(3))) g.DrawPath(pen, p);
        }
    }

    class SteamMenuRenderer : ToolStripProfessionalRenderer
    {
        class Colors : ProfessionalColorTable
        {
            static readonly Color M = Color.FromArgb(61, 68, 80);
            public override Color ToolStripDropDownBackground { get { return M; } }
            public override Color ImageMarginGradientBegin { get { return M; } }
            public override Color ImageMarginGradientMiddle { get { return M; } }
            public override Color ImageMarginGradientEnd { get { return M; } }
            public override Color MenuBorder { get { return Color.FromArgb(40, 45, 54); } }
            public override Color MenuItemBorder { get { return Color.FromArgb(220, 222, 223); } }
            public override Color MenuItemSelected { get { return Color.FromArgb(220, 222, 223); } }
            public override Color SeparatorDark { get { return Color.FromArgb(85, 92, 104); } }
            public override Color SeparatorLight { get { return M; } }
        }

        public SteamMenuRenderer() : base(new Colors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Selected ? Color.FromArgb(23, 29, 37) : Color.FromArgb(220, 222, 223);
            base.OnRenderItemText(e);
        }
    }

    static class Net
    {
        public static byte[] Get(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) SteamSwitcher/1.0";
            req.Timeout = 15000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        public static byte[] TryGet(string url)
        {
            try { return Get(url); } catch { return null; }
        }

        // Jaquette verticale d'un jeu Steam (600 x 900).
        public static byte[] Cover(int appid)
        {
            string b = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/" + appid + "/";
            foreach (string n in new[] { "library_600x900.jpg", "library_600x900_2x.jpg" })
            {
                byte[] d = TryGet(b + n);
                if (d != null && d.Length > 500) return d;
            }
            return null;
        }

        // Bannière horizontale d'un jeu Steam (header.jpg, sinon celle donnée par la fiche du magasin).
        public static byte[] Banner(int appid)
        {
            byte[] d = TryGet("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/" + appid + "/header.jpg");
            if (d != null && d.Length > 500) return d;
            try
            {
                string s = System.Text.Encoding.UTF8.GetString(Get("https://store.steampowered.com/api/appdetails?appids=" + appid + "&filters=basic"));
                int p = s.IndexOf("\"header_image\":\"");
                if (p < 0) return null;
                p += 16;
                return TryGet(s.Substring(p, s.IndexOf('"', p) - p).Replace("\\/", "/"));
            }
            catch { return null; }
        }
    }

    // Presse-papiers : les secrets sont exclus de l'historique Windows (Win+V) et du cloud, puis effacés après 30 s.
    static class Clip
    {
        static Timer timer;
        static string last;

        public static void Copy(string text, bool secret)
        {
            if (string.IsNullOrEmpty(text)) return;
            var d = new DataObject();
            d.SetText(text, TextDataFormat.UnicodeText);
            if (secret)
            {
                d.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4]));
                d.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
                d.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
            }
            try { Clipboard.SetDataObject(d, true, 5, 100); } catch { return; }
            if (!secret) return;
            last = text;
            if (timer == null)
            {
                timer = new Timer();
                timer.Interval = 30000;
                timer.Tick += delegate
                {
                    timer.Stop();
                    try { if (Clipboard.ContainsText() && Clipboard.GetText() == last) Clipboard.Clear(); } catch { }
                    last = null;
                };
            }
            timer.Stop();
            timer.Start();
        }
    }

    // Champ de saisie façon page de connexion Steam : fond gris arrondi, liseré bleu quand on écrit,
    // œil à droite pour afficher / cacher un mot de passe.
    class SteamField : Control
    {
        public readonly TextBox Box;
        readonly bool secret;
        bool hover, eyeHover;
        Rectangle eyeRect;

        public SteamField(int width, bool secret)
        {
            this.secret = secret;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Margin = new Padding(Ui.S(4), Ui.S(3), Ui.S(4), Ui.S(3));
            Box = new TextBox();
            Box.BorderStyle = BorderStyle.None;
            Box.BackColor = Ui.Field;
            Box.ForeColor = Ui.Bright;
            Box.Font = new Font("Segoe UI", 10.5f);
            Box.UseSystemPasswordChar = secret;
            Box.GotFocus += delegate { Invalidate(); };
            Box.LostFocus += delegate { Invalidate(); };
            Box.MouseEnter += delegate { hover = true; Invalidate(); };
            Box.MouseLeave += delegate { hover = false; Invalidate(); };
            Controls.Add(Box);
            Size = new Size(Ui.S(width), Ui.S(40));
            Cursor = Cursors.IBeam;
        }

        public override string Text
        {
            get { return Box == null ? base.Text : Box.Text; }
            set { if (Box == null) base.Text = value; else Box.Text = value ?? ""; }
        }

        public bool Revealed { get { return secret && !Box.UseSystemPasswordChar; } }

        // Style (fond, arrondi, icône à gauche) : par défaut champ Steam, sinon pastille Epic.
        Color fill = Ui.Field;
        public int Radius = -1;
        public string Glyph;
        public Color Fill { get { return fill; } set { fill = value; Box.BackColor = value; Invalidate(); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Box == null) return;
            int eye = secret ? Ui.S(34) : 0;
            int left = Glyph != null ? Ui.S(38) : Ui.S(12);
            Box.Location = new Point(left, (Height - Box.Height) / 2);
            Box.Width = Math.Max(Ui.S(20), Width - left - Ui.S(12) - eye);
            eyeRect = secret ? new Rectangle(Width - Ui.S(38), 0, Ui.S(38), Height) : Rectangle.Empty;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = eyeRect.Contains(e.Location);
            if (h != eyeHover) { eyeHover = h; Cursor = h ? Cursors.Hand : Cursors.IBeam; }
            if (!hover) hover = true;
            Invalidate();
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = false; eyeHover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (eyeRect.Contains(e.Location)) { Box.UseSystemPasswordChar = !Box.UseSystemPasswordChar; Invalidate(); }
            Box.Focus();
            Box.SelectionStart = Box.TextLength;
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            bool focus = Box.Focused;
            if (Parent != null && Parent.BackColor.A == 255) g.Clear(Parent.BackColor);
            using (GraphicsPath p = Ui.Round(r, Radius >= 0 ? Math.Min(Radius, Height / 2) : Ui.S(3)))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (Glyph != null) Epic.Icon(g, Glyph, 11f, new Rectangle(Ui.S(10), 0, Ui.S(24), Height), focus ? Color.White : Epic.Dim);
                Color border = focus ? Ui.Blue : hover ? Color.FromArgb(85, 92, 104) : Color.FromArgb(62, 66, 74);
                using (var pen = new Pen(border, focus ? Ui.S(1) + 0.5f : 1f)) g.DrawPath(pen, p);
            }
            if (secret)
            {
                // Œil (barré quand le mot de passe est caché)
                Color c = eyeHover ? Color.White : Ui.Dim;
                int cx = eyeRect.X + eyeRect.Width / 2 - Ui.S(2), cy = Height / 2;
                int w = Ui.S(9), h = Ui.S(5);
                using (var pen = new Pen(c, Ui.S(1) + 0.6f))
                using (var path = new GraphicsPath())
                {
                    path.AddBezier(cx - w, cy, cx - w / 2, cy - h - 1, cx + w / 2, cy - h - 1, cx + w, cy);
                    path.AddBezier(cx + w, cy, cx + w / 2, cy + h + 1, cx - w / 2, cy + h + 1, cx - w, cy);
                    g.DrawPath(pen, path);
                    g.DrawEllipse(pen, cx - Ui.S(2), cy - Ui.S(2), Ui.S(4), Ui.S(4));
                    if (!Revealed) g.DrawLine(pen, cx - w + Ui.S(1), cy + h + Ui.S(1), cx + w - Ui.S(1), cy - h - Ui.S(1));
                }
            }
        }
    }

    // Champ secret masqué (œil pour afficher).
    class SecretBox : SteamField
    {
        public SecretBox(int width) : base(width, true) { }
        public string Value { get { return Box.Text; } set { Box.Text = value ?? ""; } }
    }

    // Case à cocher dessinée : carré arrondi, bleu Steam quand cochée.
    class SteamCheck : CheckBox
    {
        bool hover;

        public SteamCheck(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Ui.Text;
            Font = new Font("Segoe UI", 9.5f);
            AutoSize = true;
            Cursor = Cursors.Hand;
            Margin = new Padding(Ui.S(4), Ui.S(8), Ui.S(4), Ui.S(2));
        }

        public override Size GetPreferredSize(Size proposed)
        {
            Size t = TextRenderer.MeasureText(Text, Font);
            return new Size(Ui.S(28) + t.Width, Math.Max(Ui.S(24), t.Height + Ui.S(4)));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            base.OnPaintBackground(e);
            Ui.Smooth(g);
            int s = Ui.S(18);
            var r = new Rectangle(Ui.S(1), (Height - s) / 2, s, s);
            using (GraphicsPath p = Ui.Round(r, Ui.S(3)))
            {
                if (Checked)
                    using (var b = new LinearGradientBrush(r, ControlPaint.Light(Ui.Blue, 0.4f), ControlPaint.Dark(Ui.Blue, 0.15f), 90f)) g.FillPath(b, p);
                else
                {
                    using (var b = new SolidBrush(Ui.Field)) g.FillPath(b, p);
                    using (var pen = new Pen(hover ? Color.FromArgb(110, 118, 130) : Color.FromArgb(80, 86, 96))) g.DrawPath(pen, p);
                }
            }
            if (Checked)
                using (var pen = new Pen(Color.White, Ui.S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new Point(r.X + Ui.S(4), r.Y + Ui.S(9)), new Point(r.X + Ui.S(8), r.Y + Ui.S(13)), new Point(r.X + Ui.S(14), r.Y + Ui.S(5)) });
            TextRenderer.DrawText(g, Text, Font, new Point(r.Right + Ui.S(9), (Height - TextRenderer.MeasureText(Text, Font).Height) / 2),
                hover ? Color.White : ForeColor, TextFormatFlags.NoPadding);
        }
    }

    // Logo + « STEAM SWITCHER », pour les fenêtres.
    class LogoTitle : Control
    {
        public LogoTitle(int width)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(Ui.S(width), Ui.S(40));
            Margin = new Padding(Ui.S(4), 0, Ui.S(4), Ui.S(10));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.Smooth(e.Graphics);
            Ui.Logo(e.Graphics, new Rectangle(0, (Height - Ui.S(34)) / 2, Ui.S(34), Ui.S(34)), true);
        }
    }

    // Titre de section façon bibliothèque Steam : « COMPTES JETABLES (5) ──────── ».
    class Section : Control
    {
        public string Count;

        public Section(string text)
        {
            Text = text;
            Dock = DockStyle.Top;
            Height = Ui.S(40);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.Bg);
            int x = Ui.S(22), y = Ui.S(16);
            TextRenderer.DrawText(g, Text, Font, new Point(x, y), Ui.Text, TextFormatFlags.NoPadding);
            x += TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(6);
            if (!string.IsNullOrEmpty(Count))
            {
                TextRenderer.DrawText(g, "(" + Count + ")", Font, new Point(x, y), Ui.Dim, TextFormatFlags.NoPadding);
                x += TextRenderer.MeasureText("(" + Count + ")", Font, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(6);
            }
            int ly = y + Ui.S(8);
            using (var b = new LinearGradientBrush(new Rectangle(x, ly, Math.Max(1, Width - x - Ui.S(22)), 1), Color.FromArgb(70, 90, 110), Ui.Bg, 0f))
                g.FillRectangle(b, x + Ui.S(6), ly, Math.Max(1, Width - x - Ui.S(28)), 1);
        }
    }

    // Carte cliquable : compte principal (large), tuile de jeu (portrait), visuel au choix, « ajouter ».
    class Card : Control
    {
        public Image Img;
        public string Title, Sub;
        public bool Active, Selected, Plus, Wide, Choice;
        bool hover;

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Margin = new Padding(Ui.S(9));
            Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            Color under = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : Ui.Bg;
            g.Clear(under);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Ui.Round(r, Ui.S(4)))
            {
                if (Wide)
                    using (var b = new LinearGradientBrush(r, hover ? ControlPaint.Light(Ui.GradTop, 0.25f) : Ui.GradTop, hover ? Color.FromArgb(36, 52, 70) : Ui.Card, 0f))
                        g.FillPath(b, p);
                else
                    using (var b = new SolidBrush(hover ? Ui.CardHover : Ui.Card)) g.FillPath(b, p);
                g.SetClip(p);
                if (Plus) PaintPlus(g);
                else if (Wide) PaintWide(g);
                else PaintTile(g);
                g.ResetClip();
                Color border = Selected ? Ui.Accent : Active ? Ui.Green : hover ? Color.FromArgb(150, 102, 192, 244) : Color.FromArgb(40, 255, 255, 255);
                using (var pen = new Pen(border, Selected || Active ? Ui.S(2) : 1)) g.DrawPath(pen, p);
            }
        }

        void PaintPlus(Graphics g)
        {
            var inner = new Rectangle(Ui.S(10), Ui.S(10), Width - Ui.S(21), Height - Ui.S(21));
            using (var pen = new Pen(hover ? Ui.Accent : Color.FromArgb(70, 95, 120), 1.5f) { DashStyle = DashStyle.Dash })
            using (GraphicsPath p = Ui.Round(inner, Ui.S(4))) g.DrawPath(pen, p);
            int cx = Width / 2, cy = Height / 2 - Ui.S(16), s = Ui.S(18);
            using (var pen = new Pen(hover ? Ui.Accent : Ui.Dim, Ui.S(3)))
            {
                g.DrawLine(pen, cx - s, cy, cx + s, cy);
                g.DrawLine(pen, cx, cy - s, cx, cy + s);
            }
            TextRenderer.DrawText(g, Title ?? "", new Font("Segoe UI", 9.5f, FontStyle.Bold), new Rectangle(0, cy + Ui.S(30), Width, Ui.S(24)),
                hover ? Ui.Bright : Ui.Dim, TextFormatFlags.HorizontalCenter);
        }

        void PaintTile(Graphics g)
        {
            int textH = Choice ? Ui.S(34) : Ui.S(56);
            var imgArea = new Rectangle(0, 0, Width, Height - textH);
            using (var b = new LinearGradientBrush(imgArea, Color.FromArgb(38, 56, 76), Color.FromArgb(16, 22, 30), 90f)) g.FillRectangle(b, imgArea);
            if (Img != null)
            {
                if (!Choice && Img.Width >= Img.Height * 1.5) Ui.DrawCover(g, Img, imgArea);   // image paysage : remplit la tuile
                else Ui.DrawFit(g, Img, new Rectangle(imgArea.X + Ui.S(6), imgArea.Y + Ui.S(6), imgArea.Width - Ui.S(12), imgArea.Height - Ui.S(12)));
            }
            else
                TextRenderer.DrawText(g, Title ?? "", new Font("Segoe UI", 12f, FontStyle.Bold), new Rectangle(Ui.S(10), 0, Width - Ui.S(20), imgArea.Height),
                    Ui.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);

            if (Active)
            {
                var br = new Rectangle(Ui.S(8), Ui.S(8), Ui.S(84), Ui.S(20));
                using (GraphicsPath p = Ui.Round(br, Ui.S(3)))
                using (var b = new SolidBrush(Color.FromArgb(220, 76, 107, 34))) g.FillPath(b, p);
                TextRenderer.DrawText(g, "CONNECTÉ", new Font("Segoe UI", 8f, FontStyle.Bold), br, Color.FromArgb(214, 245, 160), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            if (hover && !Choice)
            {
                var shade = new Rectangle(0, imgArea.Bottom - Ui.S(70), Width, Ui.S(70));
                using (var b = new LinearGradientBrush(shade, Color.FromArgb(0, 0, 0, 0), Color.FromArgb(200, 10, 14, 20), 90f)) g.FillRectangle(b, shade);
                Ui.PlayPill(g, new Rectangle(Ui.S(12), imgArea.Bottom - Ui.S(44), Width - Ui.S(24), Ui.S(32)), Active ? "RELANCER" : "SE CONNECTER");
            }
            var tf = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Title ?? "", Font, new Rectangle(Ui.S(10), imgArea.Bottom + Ui.S(8), Width - Ui.S(20), Ui.S(20)), hover ? Ui.Bright : Ui.Text, tf);
            if (!string.IsNullOrEmpty(Sub))
                TextRenderer.DrawText(g, Sub, new Font("Segoe UI", 8.5f), new Rectangle(Ui.S(10), imgArea.Bottom + Ui.S(31), Width - Ui.S(20), Ui.S(18)), Active ? Ui.Green : Ui.Dim, tf);
        }

        void PaintWide(Graphics g)
        {
            int pad = Ui.S(14), av = Height - 2 * pad;
            var avr = new Rectangle(pad, pad, av, av);
            Color ring = Active ? Ui.Green : Color.FromArgb(110, 120, 130);
            using (var b = new SolidBrush(ring)) g.FillRectangle(b, Rectangle.Inflate(avr, Ui.S(2), Ui.S(2)));
            if (Img != null) g.DrawImage(Img, avr);
            else
            {
                using (var b = new LinearGradientBrush(avr, Color.FromArgb(71, 191, 255), Color.FromArgb(26, 68, 194), 90f)) g.FillRectangle(b, avr);
                string ini = string.IsNullOrEmpty(Title) ? "?" : Title.Substring(0, 1).ToUpperInvariant();
                TextRenderer.DrawText(g, ini, new Font("Segoe UI", 20f, FontStyle.Bold), avr, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            int x = avr.Right + pad;
            int right = hover ? Width - Ui.S(150) : Width - pad;
            var tf = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, Title ?? "", new Font("Segoe UI", 13f, FontStyle.Bold), new Rectangle(x, pad, right - x, Ui.S(26)), Active ? Ui.Green : Ui.Bright, tf);
            TextRenderer.DrawText(g, Sub ?? "", new Font("Segoe UI", 9f), new Rectangle(x, pad + Ui.S(28), right - x, Ui.S(18)), Ui.Dim, tf);
            TextRenderer.DrawText(g, Active ? "● Connecté sur ce PC" : "Compte principal", new Font("Segoe UI", 8.5f, FontStyle.Bold),
                new Rectangle(x, pad + Ui.S(48), right - x, Ui.S(18)), Active ? Ui.Green : Color.FromArgb(110, 125, 140), tf);
            if (hover) Ui.PlayPill(g, new Rectangle(Width - Ui.S(142), (Height - Ui.S(34)) / 2, Ui.S(128), Ui.S(34)), Active ? "RELANCER" : "SE CONNECTER");
        }
    }
}
