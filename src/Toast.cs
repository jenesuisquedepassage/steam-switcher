using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SteamSwitcher
{
    // Notification de connexion en bas à droite, façon toast de Steam.
    // Elle ne prend jamais le focus : on peut cliquer « Copier » sans sortir du champ de Steam.
    class LoginHelperForm : Form
    {
        enum State { Busy, Manual, Ok, Fail }

        public SwitchJob Job;
        public event Action<string> Done;

        readonly Account acc;
        readonly Image img;
        readonly bool portrait;
        readonly Label status;
        readonly FlowLayoutPanel copies;
        readonly Panel order;          // case COMMANDE (lien du site, e-mail, mdp) : affichée au Steam Guard
        bool orderShown;
        bool dragging, moved;
        Point dragFrom, dragStart;
        readonly Timer anim;
        State state = State.Busy;
        float sweep;
        int targetY, startY;
        DateTime shownAt;
        Rectangle closeRect;
        bool closeHover;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        public LoginHelperForm(Account a)
        {
            acc = a;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Ui.BgDeep;
            ForeColor = Ui.Text;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;
            Opacity = 0;
            Text = "Connexion à " + a.Login;

            if (a.Games.Count > 0) img = Ui.FromBase64(a.Games[0].Image);
            if (img == null) img = Ui.Avatar(a.SteamId);
            portrait = img != null && img.Height > img.Width;

            status = Ui.Lbl("Préparation…", 9.5f, false, Ui.Text);
            status.Margin = new Padding(0);
            Controls.Add(status);

            copies = Ui.Row();
            copies.WrapContents = true;
            AddCopy("Identifiant", a.Login, false);
            AddCopy("Mot de passe", a.Password, true);
            AddCopy("E-mail", a.Email, false);
            AddCopy("Mdp e-mail", a.EmailPassword, true);
            Controls.Add(copies);

            Width = Ui.S(430);
            order = BuildOrder(a);
            if (order != null) { order.Visible = false; Controls.Add(order); }
            Relayout();

            anim = new Timer();
            anim.Interval = 15;
            anim.Tick += delegate { Tick(); };
            Load += delegate
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                // En haut à droite, glisse vers le bas en apparaissant.
                targetY = wa.Top + Ui.S(16);
                startY = targetY - Ui.S(24);
                Location = new Point(wa.Right - Width - Ui.S(16), startY);
                shownAt = DateTime.Now;
                anim.Start();
            };
            FormClosed += delegate { anim.Stop(); if (Job != null) Job.Cancel = true; };
            MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (closeRect.Contains(e.Location)) { Close(); return; }
            };
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                bool h = closeRect.Contains(e.Location);
                if (h != closeHover) { closeHover = h; Invalidate(closeRect); Cursor = h ? Cursors.Hand : Cursors.SizeAll; }
            };
            // On peut la déplacer en la tirant n'importe où (sauf sur les boutons).
            Drag(this); Drag(status); Drag(copies);
            if (order != null) Drag(order);
        }

        // Pas d'activation : Steam garde le focus.
        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x00000080 | 0x00000008; // NOACTIVATE | TOOLWINDOW | TOPMOST
                p.ClassStyle |= 0x00020000;                         // ombre
                return p;
            }
        }

        void Drag(Control c)
        {
            c.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || (c == this && closeRect.Contains(e.Location))) return;
                dragging = true; dragFrom = Cursor.Position; dragStart = Location; c.Capture = true;
            };
            c.MouseMove += delegate
            {
                if (!dragging) return;
                Point p = Cursor.Position;
                if (!moved && Math.Abs(p.X - dragFrom.X) + Math.Abs(p.Y - dragFrom.Y) < 3) return;
                moved = true;
                if (Opacity < 0.97 && !closing) Opacity = 0.97;
                Location = new Point(dragStart.X + p.X - dragFrom.X, dragStart.Y + p.Y - dragFrom.Y);
            };
            c.MouseUp += delegate { dragging = false; c.Capture = false; };
            if (c != this) c.Cursor = Cursors.SizeAll;
        }

        // Case « COMMANDE » : le lien du site (là où on récupère le code Steam Guard) et 3 boutons qui copient.
        Panel BuildOrder(Account a)
        {
            if (!a.HasOrder()) return null;
            var p = new Panel();
            p.BackColor = Color.FromArgb(24, 32, 42);
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Ui.Orange)) e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
                TextRenderer.DrawText(e.Graphics, "STEAM GUARD (SITE)", new Font("Segoe UI", 8f, FontStyle.Bold), new Point(Ui.S(10), Ui.S(8)), Ui.Orange, TextFormatFlags.NoPadding);
            };
            var row = Ui.Row();
            row.Location = new Point(Ui.S(10), Ui.S(28));
            row.BackColor = p.BackColor;
            if (!string.IsNullOrEmpty(a.OrderUrl))
            {
                Label l = Ui.Lbl(a.OrderUrl, 8.5f, false, Ui.Dim);
                l.AutoSize = false; l.AutoEllipsis = true;
                l.Size = new Size(Width - Ui.S(52), Ui.S(18));
                l.Location = new Point(Ui.S(10), Ui.S(28));
                p.Controls.Add(l);
                row.Top = l.Bottom + Ui.S(6);
            }
            OrderBtn(row, "SITE", "Lien du site", a.OrderUrl, false);
            OrderBtn(row, "EMAIL", "E-mail du site", a.OrderEmail, false);
            OrderBtn(row, "MDP", "Mot de passe du site", a.OrderPassword, true);
            p.Controls.Add(row);
            p.Width = Width - Ui.S(32);
            p.Height = row.Top + row.PreferredSize.Height + Ui.S(4);
            return p;
        }

        void OrderBtn(FlowLayoutPanel row, string text, string what, string value, bool secret)
        {
            if (string.IsNullOrEmpty(value)) return;
            SteamButton b = Ui.Btn(text, text == "SITE");
            b.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            b.Margin = new Padding(0, 0, Ui.S(8), Ui.S(6));
            b.Click += delegate
            {
                Clip.Copy(value, secret);
                SetText(what + " copié : colle-le (Ctrl+V)." + (secret ? " Effacé du presse-papiers dans 30 s." : ""), state == State.Busy ? State.Manual : state);
            };
            row.Controls.Add(b);
        }

        void AddCopy(string label, string value, bool secret)
        {
            if (string.IsNullOrEmpty(value)) return;
            SteamButton b = Ui.Btn("Copier " + label.ToLowerInvariant(), false);
            b.Font = new Font("Segoe UI", 8.5f);
            b.Margin = new Padding(0, 0, Ui.S(6), Ui.S(6));
            b.BackColor = Ui.BgDeep;
            b.Click += delegate
            {
                Clip.Copy(value, secret);
                SetText((secret ? label + " copié : colle-le dans Steam (Ctrl+V). Effacé du presse-papiers dans 30 s." : label + " copié."), state == State.Manual ? State.Manual : state);
            };
            copies.Controls.Add(b);
        }

        int TextX { get { return Ui.S(16) + (portrait ? Ui.S(62) : Ui.S(70)) + Ui.S(14); } }

        void Relayout()
        {
            int x = TextX;
            int w = Width - x - Ui.S(16);
            status.MaximumSize = new Size(w, 0);
            status.MinimumSize = new Size(w, 0);
            status.Location = new Point(x, Ui.S(88));
            int imgBottom = Ui.S(38) + (portrait ? Ui.S(93) : Ui.S(70));
            copies.MaximumSize = new Size(Width - Ui.S(32), 0);
            copies.Location = new Point(Ui.S(16), Math.Max(imgBottom, status.Bottom) + Ui.S(12));
            copies.Visible = copies.Controls.Count > 0;
            int bottom = copies.Visible ? copies.Bottom : Math.Max(imgBottom, status.Bottom);
            if (order != null)
            {
                order.Visible = orderShown;
                if (orderShown) { order.Location = new Point(Ui.S(16), bottom + Ui.S(8)); bottom = order.Bottom; }
            }
            int h = bottom + Ui.S(14) + Ui.S(3);
            if (Height != h) Height = h;   // ancrée en haut : elle grandit vers le bas
            closeRect = new Rectangle(Width - Ui.S(34), Ui.S(6), Ui.S(26), Ui.S(26));
            Invalidate();
        }

        void Tick()
        {
            double t = (DateTime.Now - shownAt).TotalMilliseconds / 240.0;
            if (t < 1)
            {
                double e = 1 - Math.Pow(1 - t, 3);
                Opacity = Math.Min(0.97, e);
                if (!moved) Top = (int)(startY + (targetY - startY) * e);
            }
            else if (!closing && Opacity < 0.97) { Opacity = 0.97; if (!moved) Top = targetY; }
            if (state == State.Busy)
            {
                sweep += 0.012f;
                if (sweep > 1.3f) sweep = -0.3f;
                Invalidate(new Rectangle(0, Height - Ui.S(4), Width, Ui.S(4)));
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            var r = new Rectangle(0, 0, Width, Height);
            using (var b = new LinearGradientBrush(r, Ui.GradTop, Ui.Header, 35f)) g.FillRectangle(b, r);
            using (var pen = new Pen(Ui.Edge)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            // En-tête
            TextRenderer.DrawText(g, Weeb.T("STEAM SWITCHER  ·  CONNEXION", "STEAM SWITCHER  ✿  CONNEXION"), new Font("Segoe UI", 8f, FontStyle.Bold), new Point(Ui.S(16), Ui.S(12)), Ui.Accent, TextFormatFlags.NoPadding);
            using (var pen = new Pen(closeHover ? Color.White : Ui.Dim, Ui.S(2)))
            {
                int c = Ui.S(6);
                Point m = new Point(closeRect.X + closeRect.Width / 2, closeRect.Y + closeRect.Height / 2);
                g.DrawLine(pen, m.X - c, m.Y - c, m.X + c, m.Y + c);
                g.DrawLine(pen, m.X - c, m.Y + c, m.X + c, m.Y - c);
            }

            // Visuel du jeu ou avatar
            var ir = new Rectangle(Ui.S(16), Ui.S(38), portrait ? Ui.S(62) : Ui.S(70), portrait ? Ui.S(93) : Ui.S(70));
            using (var b = new SolidBrush(Color.FromArgb(14, 20, 27))) g.FillRectangle(b, ir);
            if (img != null) { if (portrait) Ui.DrawCover(g, img, ir); else Ui.DrawFit(g, img, ir); }
            else
            {
                using (var b = new LinearGradientBrush(ir, Color.FromArgb(71, 191, 255), Color.FromArgb(26, 68, 194), 90f)) g.FillRectangle(b, ir);
                TextRenderer.DrawText(g, acc.Login.Substring(0, 1).ToUpperInvariant(), new Font("Segoe UI", 22f, FontStyle.Bold), ir, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            Color ring = state == State.Ok ? Ui.Green : state == State.Fail ? Ui.Red : state == State.Manual ? Ui.Orange : Ui.Online;
            using (var pen = new Pen(ring, Ui.S(2))) g.DrawRectangle(pen, ir);

            // Nom + jeux
            int x = TextX, w = Width - x - Ui.S(16);
            var tf = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            string name = string.IsNullOrEmpty(acc.Persona) ? acc.Login : acc.Persona;
            TextRenderer.DrawText(g, name, new Font("Segoe UI", 13f, FontStyle.Bold), new Rectangle(x, Ui.S(36), w, Ui.S(26)), state == State.Ok ? Ui.Green : Ui.Bright, tf);
            string games = "";
            foreach (GameEntry ge in acc.Games) games += (games.Length > 0 ? " · " : "") + ge.Name;
            if (games.Length == 0) games = acc.Login;
            TextRenderer.DrawText(g, games, new Font("Segoe UI", 9f), new Rectangle(x, Ui.S(62), w, Ui.S(18)), Ui.Dim, tf);

            // Barre de progression
            int bh = Ui.S(3), by = Height - bh;
            using (var b = new SolidBrush(Color.FromArgb(30, 40, 52))) g.FillRectangle(b, 0, by, Width, bh);
            if (state == State.Busy)
            {
                int seg = Width / 3, sx = (int)(sweep * Width) - seg / 2;
                var sr = new Rectangle(sx, by, seg, bh);
                using (var b = new LinearGradientBrush(new Rectangle(sx - 1, by, seg + 2, bh), Color.FromArgb(0, 26, 159, 255), Ui.Blue, 0f))
                {
                    var cb = new ColorBlend(3);
                    cb.Colors = new[] { Color.FromArgb(0, 26, 159, 255), Ui.Blue, Color.FromArgb(0, 26, 159, 255) };
                    cb.Positions = new[] { 0f, 0.5f, 1f };
                    b.InterpolationColors = cb;
                    g.FillRectangle(b, sr);
                }
            }
            else
                using (var b = new SolidBrush(ring)) g.FillRectangle(b, 0, by, Width, bh);
        }

        void Do(MethodInvoker m)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(m); } catch { }
        }

        void SetText(string s, State st)
        {
            state = st;
            status.ForeColor = st == State.Manual ? Ui.Orange : st == State.Ok ? Ui.Green : st == State.Fail ? Ui.Red : Ui.Text;
            status.Text = s;
            Relayout();
        }

        public void Status(string s)
        {
            App.Log("Etat : " + s);
            Do(delegate { if (state == State.Busy) SetText(s, State.Busy); });
        }

        public void Manual(string s)
        {
            App.Log("Etat : " + s);
            Do(delegate { SetText(s, State.Manual); });
        }

        // Steam demande le code Steam Guard : message + case COMMANDE si le compte en a une.
        public void Guard()
        {
            App.Log("Etat : Steam Guard demandé");
            Do(delegate
            {
                orderShown = order != null;
                SetText(order != null
                    ? "Steam demande le code Steam Guard : récupère-le sur le site (boutons SITE, EMAIL, MDP ci-dessous), puis tape-le dans Steam."
                    : "Steam demande le code Steam Guard : regarde l'e-mail du compte (boutons Copier ci-dessous) ou l'appli mobile.", State.Manual);
            });
        }

        // Pour l'aperçu : affiche directement l'état « Steam Guard ».
        public void ShowGuardNow() { orderShown = order != null; SetText(order != null ? "Steam demande le code Steam Guard : récupère-le sur le site (boutons SITE, EMAIL, MDP ci-dessous), puis tape-le dans Steam." : "Steam Guard", State.Manual); }

        public void Success(string steamId)
        {
            Do(delegate
            {
                SetText(Weeb.T("Connecté ✔  Bon jeu !", "Connecté ! Bon jeu (◕‿◕)♡"), State.Ok);
                if (Done != null) Done(steamId);
                FadeClose();
            });
        }

        public void Fail(string s)
        {
            App.Log("Echec : " + s);
            Do(delegate { SetText(s, State.Fail); });
        }

        bool closing;

        // Disparaît en fondu (~0,3 s) puis se ferme.
        void FadeClose()
        {
            if (closing) return;
            closing = true;
            anim.Stop();
            var t = new Timer(); t.Interval = 15;
            t.Tick += delegate
            {
                if (IsDisposed) { t.Stop(); return; }
                Opacity -= 0.08;
                Top -= 1;
                if (Opacity <= 0.05) { t.Stop(); Close(); }
            };
            t.Start();
        }
    }
}
