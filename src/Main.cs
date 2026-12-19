using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SteamSwitcher
{
    // Barre du haut façon lanceur Epic : logo, onglets en pastilles avec icône.
    class SteamHeader : Control
    {
        public event Action<string, Rectangle> Nav;
        public static readonly string[] Items = { "BIBLIOTHÈQUE", "AJOUTER UN COMPTE", "SAUVEGARDE", "OPTIONS" };
        static readonly string[] Labels = { "Bibliothèque", "Ajouter un compte", "Sauvegarde", "Options" };
        static readonly string[] Glyphs = { Epic.GLibrary, Epic.GAdd, Epic.GSave, Epic.GSettings };
        readonly List<Rectangle> rects = new List<Rectangle>();
        int hover = -1;
        Rectangle logoRect;
        bool logoHover;

        public SteamHeader()
        {
            Dock = DockStyle.Top;
            Height = Ui.S(64);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            // Effet du thème (pétales, neige, bulles…) qui traverse la barre
            sakura = Particules.Pour(18);
            if (sakura != null)
            {
                petalTimer = new System.Windows.Forms.Timer();
                petalTimer.Interval = 40;
                petalTimer.Tick += delegate { if (Visible && Width > 0) { sakura.Step(Size); Invalidate(); } };
                petalTimer.Start();
            }
        }

        Particules sakura;
        static string AppName { get { return Weeb.T("Steam Switcher", "Steam Switcher ✿"); } }
        System.Windows.Forms.Timer petalTimer;
        protected override void Dispose(bool disposing) { if (disposing && petalTimer != null) petalTimer.Dispose(); base.Dispose(disposing); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = rects.FindIndex(r => r.Contains(e.Location));
            bool lh = logoRect.Contains(e.Location);
            if (h != hover || lh != logoHover) { hover = h; logoHover = lh; Cursor = h >= 0 || lh ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; logoHover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (logoRect.Contains(e.Location))
            {
                string lien = Ui.LogoUrl; if (lien.Length > 0) try { System.Diagnostics.Process.Start(lien); } catch { }
                return;
            }
            int i = rects.FindIndex(r => r.Contains(e.Location));
            if (i >= 0 && Nav != null) Nav(Items[i], RectangleToScreen(rects[i]));
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Epic.Win);
            Ui.Smooth(g);
            if (sakura != null) sakura.Draw(g);
            int mid = Height / 2;
            var lr = new Rectangle(Ui.S(22), mid - Ui.S(20), Ui.S(40), Ui.S(40));
            logoRect = lr;
            if (logoHover) lr = Rectangle.Inflate(lr, Ui.S(2), Ui.S(2));
            Ui.Logo(g, lr, false);
            if (logoHover) using (GraphicsPath p = Ui.Round(lr, lr.Width / 5)) using (var pen = new Pen(Epic.Gold, 1.5f)) g.DrawPath(pen, p);
            int x = lr.Right + Ui.S(10);
            Font nf = Epic.F(10.5f, true);
            Size ns = TextRenderer.MeasureText(AppName, nf, Size.Empty, TextFormatFlags.NoPadding);
            // Place nécessaire pour les onglets : sinon on retire le nom, puis les libellés (icônes seules sauf l'onglet actif).
            int need = 0;
            foreach (string l in Labels) need += TextRenderer.MeasureText(l, Epic.F(10.5f, false), Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(52);
            bool withName = x + ns.Width + Ui.S(30) + need < Width - Ui.S(20);
            bool compact = x + Ui.S(20) + need >= Width - Ui.S(20);
            if (withName) { TextRenderer.DrawText(g, AppName, nf, new Point(x, mid - ns.Height / 2), Epic.Text, TextFormatFlags.NoPadding); x += ns.Width + Ui.S(30); }
            else x += Ui.S(20);

            rects.Clear();
            for (int i = 0; i < Items.Length; i++)
            {
                bool sel = i == 0;
                string label = compact && !sel ? "" : Labels[i];
                Font f = Epic.F(10.5f, sel);
                Size s = label.Length > 0 ? TextRenderer.MeasureText(label, f, Size.Empty, TextFormatFlags.NoPadding) : Size.Empty;
                int w = Ui.S(18) + Ui.S(20) + (label.Length > 0 ? Ui.S(8) + s.Width : 0) + Ui.S(2);
                var r = new Rectangle(x, mid - Ui.S(19), w, Ui.S(38));
                rects.Add(r);
                if (sel || hover == i)
                    using (GraphicsPath p = Ui.Round(r, Ui.S(8)))
                    using (var b = new SolidBrush(sel ? Epic.Pill : Epic.PillHover)) g.FillPath(b, p);
                Color c = sel || hover == i ? Epic.Text : Color.FromArgb(200, 200, 208);
                Epic.Icon(g, Glyphs[i], 11f, new Rectangle(r.X + Ui.S(14), r.Y, Ui.S(20), r.Height), c);
                if (label.Length > 0) TextRenderer.DrawText(g, label, f, new Point(r.X + Ui.S(40), mid - s.Height / 2), c, TextFormatFlags.NoPadding);
                x = r.Right + Ui.S(8);
            }
        }
    }

    class MainForm : Form
    {
        readonly App app;
        readonly SteamHeader header;
        readonly LibraryBar bar;
        readonly CoverGrid grid;
        readonly AccountsPanel panel;
        readonly StatusStrip2 status;
        readonly System.Windows.Forms.Timer tick, hourly;
        readonly List<CoverTile> tiles = new List<CoverTile>();
        readonly List<AccountRow> rows = new List<AccountRow>();
        LoginHelperForm helper;
        string activeId = null;
        Account activeAccount;
        int sortMode = 0;

        public MainForm(App app)
        {
            this.app = app;
            Ui.Dark(this);
            BackColor = Epic.Win;
            Ui.DarkTitle(this, Epic.Win);
            Text = "Steam Switcher";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(Ui.S(1360), Ui.S(860));
            MinimumSize = new Size(Ui.S(940), Ui.S(560));
            DoubleBuffered = true;

            // Cadre de gauche : onglets + recherche, puis la grille
            var main = new RoundPanel();
            main.Dock = DockStyle.Fill;
            main.Padding = new Padding(Ui.S(4), Ui.S(4), Ui.S(4), Ui.S(8));
            grid = new CoverGrid();
            grid.Dock = DockStyle.Fill;
            bar = new LibraryBar();
            bar.Search.Box.TextChanged += delegate { Rebuild(); };
            bar.TabChanged += delegate(int i) { sortMode = i; Rebuild(); };
            bar.AddClicked += AddAccount;
            main.Controls.Add(grid);
            main.Controls.Add(bar);

            // Cadre de droite : les comptes (toujours affiché)
            panel = new AccountsPanel();
            panel.Dock = DockStyle.Right;
            panel.Width = Ui.S(380);
            panel.AddClicked += AddAccount;
            panel.SearchClicked += delegate { bar.Search.Box.Focus(); };
            panel.MoreClicked += delegate(Point p) { if (activeAccount != null) MenuCompte(activeAccount, null).Show(panel, p); };
            var gapR = new Panel(); gapR.Dock = DockStyle.Right; gapR.Width = Ui.S(12); gapR.BackColor = Epic.Win;

            var body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Epic.Win;
            body.Padding = new Padding(Ui.S(14), Ui.S(2), Ui.S(14), 0);
            body.Controls.Add(main);
            body.Controls.Add(gapR);
            body.Controls.Add(panel);

            status = new StatusStrip2();
            status.SaveClicked += delegate { Export(); };
            status.UpdateClicked += delegate { try { System.Diagnostics.Process.Start(Updates.ReleasesUrl); } catch { } };
            // Nouvelle version sur GitHub ? (vérifié au lancement, puis toutes les 6 h)
            Updates.Check(this, delegate(string v) { status.NewVersion = v; status.Invalidate(); });
            var upd = new System.Windows.Forms.Timer(); upd.Interval = 6 * 60 * 60 * 1000;
            upd.Tick += delegate { Updates.Check(this, delegate(string v) { status.NewVersion = v; status.Invalidate(); }); };
            upd.Start();
            header = new SteamHeader();
            header.Nav += OnNav;

            Controls.Add(body);
            Controls.Add(status);
            Controls.Add(header);
            Resize += delegate { Adapt(); };

            if (app.Data.Created == 0) { app.Data.Created = App.Now(); app.Save(false); }
            Rebuild();
            Adapt();

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 3000;
            tick.Tick += delegate { UpdateActive(false); };
            tick.Start();

            hourly = new System.Windows.Forms.Timer();
            hourly.Interval = 60 * 60 * 1000;
            hourly.Tick += delegate { CheckBackup(); };
            hourly.Start();
            Shown += delegate
            {
                var t = new System.Windows.Forms.Timer(); t.Interval = 1500;
                t.Tick += delegate { t.Stop(); CheckBackup(); };
                t.Start();
            };
        }

        // Le panneau des comptes reste affiché : il s'affine quand la fenêtre est étroite.
        void Adapt()
        {
            int w = ClientSize.Width < Ui.S(1150) ? Ui.S(320) : Ui.S(380);
            if (panel.Width != w) panel.Width = w;
            grid.MinTile = ClientSize.Width < Ui.S(1100) ? 150 : 165;
            grid.Arrange();
        }

        void OnNav(string item, Rectangle where)
        {
            if (item == "AJOUTER UN COMPTE") AddAccount();
            else if (item == "OPTIONS") { using (var o = new OptionsForm(app)) { o.ShowDialog(this); if (o.Changed) Rebuild(); } }
            else if (item == "SAUVEGARDE")
            {
                ContextMenuStrip m = Ui.Menu();
                m.Items.Add("Exporter une sauvegarde chiffrée…", null, delegate { Export(); });
                m.Items.Add("Importer une sauvegarde…", null, delegate { Import(); });
                m.Items.Add(new ToolStripSeparator());
                var info = new ToolStripLabel("Dernière sauvegarde : " + Ui.Ago(app.Data.LastExport));
                info.ForeColor = Ui.Dim;
                m.Items.Add(info);
                m.Show(where.X, where.Bottom + Ui.S(4));
            }
            else bar.Search.Text = "";
        }

        void UpdateActive(bool force)
        {
            string id = "";
            bool running = Steam.Running();
            int au = running ? Steam.ActiveUser() : 0;
            if (au != 0) id = Steam.SteamId64(au);
            if (id == activeId && !force) return;
            activeId = id;
            Account cur = null;
            foreach (Account a in app.Data.Accounts) if (a.SteamId == id && id != "") cur = a;
            activeAccount = cur;
            string nom = cur != null ? (string.IsNullOrEmpty(cur.Persona) ? cur.Login : cur.Persona) : "Compte inconnu";
            panel.Connected = id != "";
            panel.ConnImage = id != "" ? Ui.Avatar(id) : null;
            if (!running) { panel.ConnName = "Personne"; panel.ConnSub = "Steam est fermé"; status.TextLeft = "Steam est fermé"; status.Dot = Color.FromArgb(95, 95, 105); }
            else if (id == "") { panel.ConnName = "Personne"; panel.ConnSub = "Steam ouvert, pas connecté"; status.TextLeft = "Steam ouvert, personne n'est connecté"; status.Dot = Epic.Gold; }
            else
            {
                panel.ConnName = nom;
                panel.ConnSub = "Connecté" + (cur != null && cur.Login != nom ? " · " + cur.Login : "");
                status.TextLeft = "Connecté : " + nom;
                status.Dot = Epic.Green;
            }
            panel.Invalidate();
            status.Invalidate();
            foreach (CoverTile c in tiles)
            {
                bool on = id != "" && ((Account)c.Account).SteamId == id;
                if (c.Active != on) { c.Active = on; c.Invalidate(); }
            }
            foreach (AccountRow r in rows)
            {
                var a = (Account)r.Account;
                bool on = id != "" && a.SteamId == id;
                if (r.Active == on) continue;
                r.Active = on;
                if (a.Principal) r.Sub = on ? "Connecté sur ce PC" : "Compte principal";
                r.Invalidate();
            }
        }

        static string Lower(string s) { return (s ?? "").ToLowerInvariant(); }

        void Rebuild()
        {
            List<Remembered> rem = Steam.ReadRemembered();
            bool dirty = false;
            foreach (Account a in app.Data.Accounts)
                foreach (Remembered r in rem)
                    if (string.Equals(r.Login, a.Login, StringComparison.OrdinalIgnoreCase) && (a.SteamId != r.SteamId || a.Persona != r.Persona))
                    { a.SteamId = r.SteamId; a.Persona = r.Persona; dirty = true; }
            if (dirty) app.Save(false);

            string q = Lower(bar.Search.Text.Trim());
            var jet = new List<Account>();
            foreach (Account a in app.Data.Accounts) if (!a.Principal) jet.Add(a);

            // --- Grille des jeux
            var entries = new List<KeyValuePair<Account, GameEntry>>();
            int nGames = 0;
            foreach (Account a in jet)
            {
                nGames += a.Games.Count;
                bool accMatch = q.Length == 0 || Lower(a.Login).Contains(q) || Lower(a.Note).Contains(q);
                if (a.Games.Count == 0) { if (accMatch && sortMode != 2) entries.Add(new KeyValuePair<Account, GameEntry>(a, null)); }
                foreach (GameEntry g in a.Games)
                    if ((accMatch || Lower(g.Name).Contains(q)) && (sortMode != 2 || g.Favorite)) entries.Add(new KeyValuePair<Account, GameEntry>(a, g));
            }
            // Onglets : 0 = Jeux, 1 = Par compte, 2 = Favoris (seulement les cœurs), 3 = Ajoutés récemment
            entries.Sort(delegate(KeyValuePair<Account, GameEntry> x, KeyValuePair<Account, GameEntry> y)
            {
                // Les jeux en favori (cœur) d'abord
                bool fx = x.Value != null && x.Value.Favorite, fy = y.Value != null && y.Value.Favorite;
                if (fx != fy) return fx ? -1 : 1;
                if (sortMode == 3) return y.Key.Added.CompareTo(x.Key.Added);
                string kx = sortMode == 1 ? x.Key.Login : (x.Value != null ? x.Value.Name : x.Key.Login);
                string ky = sortMode == 1 ? y.Key.Login : (y.Value != null ? y.Value.Name : y.Key.Login);
                return string.Compare(kx, ky, StringComparison.CurrentCultureIgnoreCase);
            });

            grid.SuspendLayout();
            grid.ClearTiles(); tiles.Clear(); grid.Empty = null;
            grid.AutoScrollPosition = Point.Empty;
            foreach (KeyValuePair<Account, GameEntry> kv in entries) grid.Controls.Add(Tile(kv.Key, kv.Value));
            if (sortMode == 2 && entries.Count == 0)
            {
                grid.Empty = Ui.Lbl(q.Length == 0 ? Weeb.T("Aucun favori pour l'instant : passe la souris sur un jeu et clique sur le cœur.", "Aucun favori… (｡•́︿•̀｡)  Passe la souris sur un jeu et clique sur le cœur ♡") : "Aucun favori ne correspond à « " + bar.Search.Text.Trim() + " ».", 10.5f, false, Ui.Dim);
                grid.Controls.Add(grid.Empty);
            }
            else if (sortMode == 2) { }
            else if (q.Length == 0)
            {
                var plus = new CoverTile();
                plus.Plus = true;
                plus.MouseUp += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) AddAccount(); };
                grid.Controls.Add(plus);
            }
            else if (entries.Count == 0)
            {
                grid.Empty = Ui.Lbl("Aucun jeu ni compte ne correspond à « " + bar.Search.Text.Trim() + " ».", 10.5f, false, Ui.Dim);
                grid.Controls.Add(grid.Empty);
            }
            grid.ResumeLayout();
            grid.Arrange();
            bar.Count = q.Length == 0 ? entries.Count.ToString() : entries.Count + "/" + (nGames + CountEmpty(jet));
            bar.Invalidate();

            // --- Liste des comptes (droite)
            panel.List.SuspendLayout();
            foreach (Control c in panel.List.Controls) c.Dispose();
            panel.List.Controls.Clear(); rows.Clear();
            var tp = new ListTitle("PRINCIPAUX");
            panel.List.Controls.Add(tp);
            int np = 0;
            foreach (Account a in app.Data.Accounts)
            {
                if (!a.Principal) continue;
                np++;
                panel.List.Controls.Add(Row(a));
            }
            tp.Count = np.ToString();
            if (np == 0)
            {
                Label l = Ui.Lbl("Aucun. Options → « Reprendre les comptes déjà dans Steam ».", 8.5f, false, Ui.Dim);
                l.MaximumSize = new Size(Ui.S(240), 0); l.Margin = new Padding(Ui.S(18), Ui.S(4), Ui.S(8), Ui.S(4));
                panel.List.Controls.Add(l);
            }
            var tj = new ListTitle("JETABLES");
            panel.List.Controls.Add(tj);
            int nj = 0;
            var sortedJet = new List<Account>(jet);
            sortedJet.Sort((x, y) => string.Compare(x.Login, y.Login, StringComparison.CurrentCultureIgnoreCase));
            foreach (Account a in sortedJet)
            {
                bool match = q.Length == 0 || Lower(a.Login).Contains(q) || Lower(a.Note).Contains(q);
                foreach (GameEntry g in a.Games) if (Lower(g.Name).Contains(q)) match = true;
                if (!match) continue;
                nj++;
                panel.List.Controls.Add(Row(a));
            }
            tj.Count = q.Length == 0 ? nj.ToString() : nj + "/" + jet.Count;
            panel.List.ResumeLayout();
            panel.FitRows();

            status.TextMid = "Dernière sauvegarde : " + Ui.Ago(app.Data.LastExport) + "   ·   " + jet.Count + " comptes, " + nGames + " jeux";
            status.Invalidate();
            activeId = null;
            UpdateActive(true);
        }

        static int CountEmpty(List<Account> l) { int n = 0; foreach (Account a in l) if (a.Games.Count == 0) n++; return n; }

        AccountRow Row(Account a)
        {
            var r = new AccountRow();
            r.Account = a;
            r.Principal = a.Principal;
            r.Name1 = a.Principal && !string.IsNullOrEmpty(a.Persona) ? a.Persona : a.Login;
            if (a.Principal) { r.Avatar = Ui.Avatar(a.SteamId); r.Sub = "Compte principal"; }
            else
            {
                var names = new List<string>();
                foreach (GameEntry g in a.Games) names.Add(g.Name);
                r.Sub = names.Count == 0 ? "Aucun jeu" : string.Join(" · ", names.ToArray());
                if (!string.IsNullOrEmpty(a.Persona) && a.Persona != a.Login) r.Sub = a.Persona + "  ·  " + r.Sub;
            }
            r.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) SwitchTo(a);
                else if (e.Button == MouseButtons.Right) MenuCompte(a, null).Show(r, e.Location);
            };
            rows.Add(r);
            return r;
        }

        // Jaquettes verticales : si le visuel choisi n'en est pas une, on va chercher celle du jeu (une seule fois).
        readonly HashSet<int> tried = new HashSet<int>();
        void FetchCover(GameEntry g)
        {
            tried.Add(g.AppId);
            var th = new Thread(delegate()
            {
                byte[] d = Net.Cover(g.AppId);
                for (int i = 0; i < 300 && !IsHandleCreated && !IsDisposed; i++) Thread.Sleep(100);   // fenêtre pas encore affichée
                if (d == null || IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        g.Cover = Convert.ToBase64String(d);
                        app.Save(false);
                        foreach (CoverTile t in tiles)
                            if (t.Game == g && !t.IsDisposed) { t.Img = Ui.FromBytes(d); t.Invalidate(); }
                    });
                }
                catch (InvalidOperationException) { }
            });
            th.IsBackground = true;
            th.Start();
        }

        CoverTile Tile(Account a, GameEntry g)
        {
            var c = new CoverTile();
            c.Account = a; c.Game = g; c.Badge = a.Login;
            c.Title = g != null ? g.Name : a.Login;
            c.Login = g != null ? a.Login + (a.Games.Count > 1 ? "  ·  " + a.Games.Count + " jeux" : "") : "aucun jeu";
            if (g != null) { c.Status = Math.Max(0, Math.Min(2, g.Status)); c.Login += "  ·  " + CoverTile.StatusNames[c.Status]; c.CanFavorite = true; c.Favorite = g.Favorite; }
            if (g != null)
            {
                Image img = Ui.FromBase64(g.Cover);
                if (img == null)
                {
                    Image chosen = Ui.FromBase64(g.Image);
                    bool portrait = chosen != null && chosen.Height >= chosen.Width * 1.2;
                    img = portrait ? chosen : (Ui.FromBase64(g.Wide) ?? chosen);
                    if (!portrait && g.AppId > 0 && !tried.Contains(g.AppId)) FetchCover(g);
                }
                c.Img = img;
            }
            c.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && g != null && c.OnHeart(e.Location)) { g.Favorite = !g.Favorite; app.Save(); Rebuild(); }
                else if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && c.OnMore(e.Location))) MenuCompte(a, g).Show(c, e.Location);
                else if (e.Button == MouseButtons.Left) SwitchTo(a);
            };
            tiles.Add(c);
            return c;
        }

        ContextMenuStrip MenuCompte(Account a, GameEntry g)
        {
            ContextMenuStrip m = Ui.Menu();
            m.Items.Add("Se connecter", null, delegate { SwitchTo(a); }).Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Copier l'identifiant", null, delegate { Clip.Copy(a.Login, false); });
            if (!string.IsNullOrEmpty(a.Password)) m.Items.Add("Copier le mot de passe (30 s)", null, delegate { Clip.Copy(a.Password, true); });
            if (!string.IsNullOrEmpty(a.Email)) m.Items.Add("Copier l'e-mail", null, delegate { Clip.Copy(a.Email, false); });
            if (!string.IsNullOrEmpty(a.EmailPassword)) m.Items.Add("Copier le mot de passe de l'e-mail (30 s)", null, delegate { Clip.Copy(a.EmailPassword, true); });
            // Commande : seulement si le compte en a une
            if (a.HasOrder())
            {
                m.Items.Add(new ToolStripSeparator());
                if (!string.IsNullOrEmpty(a.OrderUrl)) m.Items.Add("Steam Guard (site) : copier le lien", null, delegate { Clip.Copy(a.OrderUrl, false); });
                if (!string.IsNullOrEmpty(a.OrderEmail)) m.Items.Add("Steam Guard (site) : copier l'e-mail", null, delegate { Clip.Copy(a.OrderEmail, false); });
                if (!string.IsNullOrEmpty(a.OrderPassword)) m.Items.Add("Steam Guard (site) : copier le mot de passe (30 s)", null, delegate { Clip.Copy(a.OrderPassword, true); });
            }
            // Statut du jeu (barre en bas de la jaquette)
            if (g != null)
            {
                m.Items.Add(new ToolStripSeparator());
                for (int s = 0; s < 3; s++)
                {
                    int st = s;
                    var it = new ToolStripMenuItem("Jeu : " + CoverTile.StatusNames[s].ToLowerInvariant());
                    it.Checked = Math.Max(0, Math.Min(2, g.Status)) == s;
                    it.ForeColor = CoverTile.StatusColor(s);
                    it.Click += delegate { g.Status = st; app.Save(); Rebuild(); };
                    m.Items.Add(it);
                }
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Ajouter un jeu à ce compte", null, delegate { AddGame(a); });
            if (g != null)
            {
                m.Items.Add("Changer le visuel / le jeu", null, delegate { ChangeGame(a, g); });
                m.Items.Add("Retirer ce jeu", null, delegate { a.Games.Remove(g); app.Save(); Rebuild(); });
            }
            m.Items.Add("Modifier le compte", null, delegate { Edit(a); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Supprimer le compte de l'appli", null, delegate
            {
                if (MessageBox.Show(this, "Supprimer « " + a.Login + " » de l'appli ? Son mot de passe sera perdu.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                app.Data.Accounts.Remove(a); app.Save(); Rebuild();
            });
            return m;
        }

        void AddAccount()
        {
            using (var f = new AccountForm("nouveau", null, null))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                Account a = f.ResultAccount;
                Account existing = app.FindByLogin(a.Login);
                if (existing != null)
                {
                    if (MessageBox.Show(this, "Ce compte existe déjà. Lui ajouter ce jeu et mettre à jour ses infos ?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    existing.Password = a.Password; existing.Email = a.Email; existing.EmailPassword = a.EmailPassword;
                    if (!string.IsNullOrEmpty(a.Note)) existing.Note = a.Note;
                    a = existing;
                }
                else app.Data.Accounts.Add(a);
                if (f.ResultGame != null) a.Games.Add(f.ResultGame);
                app.Save();
                Rebuild();
            }
        }

        void AddGame(Account a)
        {
            using (var f = new AccountForm("jeu", a, null))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.ResultGame == null) return;
                a.Games.Add(f.ResultGame);
                app.Save(); Rebuild();
            }
        }

        void ChangeGame(Account a, GameEntry g)
        {
            using (var f = new AccountForm("jeu", a, g.Name))
            {
                if (f.ShowDialog(this) != DialogResult.OK || f.ResultGame == null) return;
                int i = a.Games.IndexOf(g);
                if (i >= 0) a.Games[i] = f.ResultGame;
                app.Save(); Rebuild();
            }
        }

        void Edit(Account a)
        {
            using (var f = new AccountForm("modifier", a, null))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                app.Save(); Rebuild();
            }
        }

        void SwitchTo(Account a)
        {
            if (helper != null && !helper.IsDisposed)
            {
                if (MessageBox.Show(this, "Un changement de compte est en cours. L'annuler ?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                helper.Close();
            }
            if (Steam.RunningAppId() != 0 &&
                MessageBox.Show(this, "Un jeu Steam est ouvert : il va être fermé avec Steam. Continuer ?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            if (!File.Exists(Steam.Exe)) { MessageBox.Show(this, "Steam introuvable : " + Steam.Exe, Text); return; }
            helper = new LoginHelperForm(a);
            var job = new SwitchJob(app, a, helper);
            helper.Job = job;
            helper.Done += delegate(string steamId)
            {
                if (string.IsNullOrEmpty(a.SteamId) && !string.IsNullOrEmpty(steamId)) a.SteamId = steamId;
                app.Save(false);
                Rebuild();
            };
            helper.Show();
            job.Start();
        }

        public bool Export()
        {
            using (var d = new SaveFileDialog())
            {
                d.Filter = "Sauvegarde Steam Switcher (*.ssvx)|*.ssvx";
                d.FileName = "SteamSwitcher-" + DateTime.Now.ToString("yyyy-MM-dd") + ".ssvx";
                string dir = app.Data.ExportFolder;
                d.InitialDirectory = !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                app.Data.LastExport = App.Now();
                app.Data.ExportFolder = Path.GetDirectoryName(d.FileName);
                File.WriteAllBytes(d.FileName, app.Seal());
                app.Save(false);
                Rebuild();
                MessageBox.Show(this, "Sauvegardé : " + app.Data.Accounts.Count + " comptes, jeux et visuels.\nPour l'ouvrir ailleurs il faudra ton mot de passe maître actuel.", Text);
                return true;
            }
        }

        void Import()
        {
            using (var d = new OpenFileDialog())
            {
                d.Filter = "Sauvegarde Steam Switcher (*.ssvx;*.ssv)|*.ssvx;*.ssv|Tous les fichiers|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                byte[] f = File.ReadAllBytes(d.FileName);
                VaultData data = null;
                try { data = App.Decode(Coffre.Open(f, app.Key)); } catch { }
                if (data == null)
                {
                    string pw = Prompt.Ask(this, "Importer", "Mot de passe maître de cette sauvegarde :", true, false);
                    if (pw == null) return;
                    Cursor = Cursors.WaitCursor;
                    try { data = App.OpenWithPassword(f, pw).Data; }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); return; }
                    finally { Cursor = Cursors.Default; }
                }
                DialogResult r = MessageBox.Show(this, data.Accounts.Count + " comptes dans la sauvegarde.\n\nOui = les ajouter à tes comptes actuels (ceux en double sont mis à jour)\nNon = tout remplacer par la sauvegarde", Text, MessageBoxButtons.YesNoCancel);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.No) app.Data.Accounts = data.Accounts;
                else
                    foreach (Account a in data.Accounts)
                    {
                        Account e = app.FindByLogin(a.Login);
                        if (e != null) app.Data.Accounts[app.Data.Accounts.IndexOf(e)] = a;
                        else app.Data.Accounts.Add(a);
                    }
                app.Save();
                Rebuild();
            }
        }

        // Rappel mensuel : s'il y a eu des changements depuis la dernière sauvegarde et que ça fait 30 jours.
        public static bool BackupDue(VaultData d)
        {
            long day = TimeSpan.TicksPerDay, now = App.Now();
            long since = d.LastExport > 0 ? d.LastExport : d.Created;
            return d.Accounts.Count > 0 && since > 0 && now - since >= 30 * day && d.LastChange > d.LastExport && now - d.LastReminder >= day;
        }

        bool reminding;
        void CheckBackup()
        {
            if (reminding || !BackupDue(app.Data)) return;
            reminding = true;
            try
            {
                using (var r = new BackupReminder(app.Data))
                {
                    if (r.ShowDialog(this) == DialogResult.OK && Export()) return;
                    app.Data.LastReminder = App.Now();
                    app.Save(false);
                }
            }
            finally { reminding = false; }
        }
    }

    class BackupReminder : BaseDialog
    {
        public BackupReminder(VaultData d) : base("Sauvegarde du mois")
        {
            Add("SAUVEGARDE DU MOIS", 9f, true, Ui.Accent);
            Add("Pense à sauvegarder tes comptes", 16f, true, Ui.Bright);
            Add("Tu as modifié tes comptes depuis ta dernière sauvegarde (" + Ui.Ago(d.LastExport > 0 ? d.LastExport : d.Created) + ").\n" +
                "Exporte une copie chiffrée (sur une clé USB, un cloud…) pour tout récupérer si ce PC lâche.", 10f, false, Ui.Text);
            Add(d.Accounts.Count + " comptes · ouverture avec ton mot de passe maître", 9f, false, Ui.Dim);
            SteamButton ok = Ui.GreenBtn("SAUVEGARDER MAINTENANT"), later = Ui.Btn("Me le rappeler demain", false);
            ok.Click += delegate { DialogResult = DialogResult.OK; };
            later.Click += delegate { DialogResult = DialogResult.Cancel; };
            Buttons(ok, later);
            AcceptButton = ok; CancelButton = later;
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Win.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12 | (System.Net.SecurityProtocolType)12288;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Ui.K = g.DpiX / 96f;
            Themes.Load();

            if (args.Length > 0 && args[0] == "--diagnostic")
            {
                Directory.CreateDirectory(App.LocalDir);
                File.WriteAllText(Path.Combine(App.LocalDir, "diagnostic.txt"), LoginScreen.Dump());
                return;
            }

            bool created;
            using (var m = new Mutex(true, "SteamSwitcher-unique", out created))
            {
                // Relance (changement de thème) : on attend que l'ancienne fenêtre se ferme
                if (!created && Array.IndexOf(args, "--attendre") >= 0)
                {
                    try { created = m.WaitOne(10000); } catch (AbandonedMutexException) { created = true; }
                }
                if (!created) { MessageBox.Show("Steam Switcher est déjà ouvert.", "Steam Switcher"); return; }
                App.Migrate();
                App app = null;
                byte[] f = File.Exists(App.VaultPath) ? File.ReadAllBytes(App.VaultPath) : null;
                if (f == null || !App.TryDpapi(f, out app))
                {
                    using (var u = new UnlockForm(f))
                    {
                        if (u.ShowDialog() != DialogResult.OK) return;
                        app = u.Result;
                    }
                }
                Application.Run(new MainForm(app));
            }
        }
    }
}
