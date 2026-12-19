using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace SteamSwitcher
{
    class BaseDialog : Form
    {
        protected readonly FlowLayoutPanel Body;
        Particules petals;

        public BaseDialog(string title)
        {
            Ui.Dark(this);
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Ui.S(16));
            Body = Ui.Column();
            Controls.Add(Body);
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        // Fond en dégradé bleu nuit, comme les fenêtres de Steam.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Ui.Bg);
            var r = new Rectangle(0, 0, Math.Max(1, ClientSize.Width), Ui.S(200));
            using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(r, Ui.GradTop, Ui.Bg, 90f))
                e.Graphics.FillRectangle(b, r);
            // Effet du thème (pétales, neige…) posé en haut de la fenêtre, immobile
            if (petals == null) { petals = Particules.Pour(12); if (petals != null) petals.Step(new Size(Math.Max(1, ClientSize.Width), Ui.S(160))); }
            if (petals != null) petals.Draw(e.Graphics);
        }

        protected Label Add(string text, float size, bool bold, Color c)
        {
            Label l = Ui.Lbl(text, size, bold, c);
            l.MaximumSize = new Size(Ui.S(560), 0);
            Body.Controls.Add(l);
            return l;
        }

        protected FlowLayoutPanel Buttons(params Button[] bs)
        {
            FlowLayoutPanel r = Ui.Row();
            r.Margin = new Padding(0, Ui.S(12), 0, 0);
            foreach (Button b in bs) r.Controls.Add(b);
            Body.Controls.Add(r);
            return r;
        }
    }

    // Petite fenêtre de saisie (texte ou secret).
    class Prompt : BaseDialog
    {
        readonly SecretBox secret, confirm;
        readonly SteamField plain;

        Prompt(string title, string message, bool isSecret, bool withConfirm) : base(title)
        {
            Add(message, 9.5f, false, Ui.Text);
            if (isSecret)
            {
                secret = new SecretBox(320); Body.Controls.Add(secret);
                if (withConfirm) { Add("Confirme :", 9f, false, Ui.Dim); confirm = new SecretBox(320); Body.Controls.Add(confirm); }
            }
            else { plain = Ui.Box(320); Body.Controls.Add(plain); }
            Button ok = Ui.Btn("OK", true), cancel = Ui.Btn("Annuler", false);
            ok.Click += delegate
            {
                if (confirm != null && confirm.Value != secret.Value) { MessageBox.Show(this, "Les deux mots de passe ne sont pas pareils.", Text); return; }
                DialogResult = DialogResult.OK;
            };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }

        public static string Ask(IWin32Window owner, string title, string message, bool isSecret, bool withConfirm)
        {
            using (var p = new Prompt(title, message, isSecret, withConfirm))
            {
                if (p.ShowDialog(owner) != DialogResult.OK) return null;
                return isSecret ? p.secret.Value : p.plain.Text;
            }
        }
    }

    class TextView : BaseDialog
    {
        public TextView(string title, string text) : base(title)
        {
            var t = new TextBox();
            t.Multiline = true; t.ReadOnly = true; t.ScrollBars = ScrollBars.Both; t.WordWrap = false;
            t.BackColor = Ui.Field; t.ForeColor = Ui.Text; t.Font = new Font("Consolas", 9f);
            t.Size = new Size(Ui.S(760), Ui.S(480));
            t.Text = text.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n");
            Body.Controls.Add(t);
            Button c = Ui.Btn("Copier", false), ok = Ui.Btn("Fermer", true);
            c.Click += delegate { Clip.Copy(t.Text, false); };
            ok.Click += delegate { Close(); };
            Buttons(ok, c);
        }
    }

    // Création ou ouverture du coffre.
    class UnlockForm : BaseDialog
    {
        public App Result;
        readonly byte[] vault;
        readonly SecretBox pass, pass2;
        readonly CheckBox auto;
        readonly Label error;

        static Label Caps(string text)
        {
            Label l = Ui.Lbl(text, 8.5f, true, Ui.Blue);
            l.Margin = new Padding(Ui.S(4), Ui.S(14), Ui.S(4), Ui.S(2));
            return l;
        }

        // Fenêtre façon page de connexion Steam.
        public UnlockForm(byte[] vaultFile) : base("Steam Switcher")
        {
            vault = vaultFile;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            Padding = new Padding(Ui.S(30), Ui.S(24), Ui.S(30), Ui.S(20));
            const int W = 380;
            bool create = vault == null;

            Body.Controls.Add(new LogoTitle(W));
            Add(create ? Weeb.T("Crée ton coffre", "Crée ton coffre ✿") : Weeb.T("Content de te revoir", "Okaeri, senpai ♡"), 18f, true, Ui.Bright);
            Add(create
                ? "Ton mot de passe maître chiffre tous tes comptes.\nSi tu l'oublies, personne ne pourra les récupérer."
                : "Ton coffre est verrouillé. Tape ton mot de passe maître.", 9.5f, false, Ui.Dim);

            Body.Controls.Add(Caps("MOT DE PASSE MAÎTRE"));
            pass = new SecretBox(W); Body.Controls.Add(pass);
            if (create) { Body.Controls.Add(Caps("ENCORE UNE FOIS")); pass2 = new SecretBox(W); Body.Controls.Add(pass2); }

            error = Ui.Lbl("", 9f, false, Ui.Red);
            error.Visible = false;
            Body.Controls.Add(error);

            auto = new SteamCheck("Déverrouiller tout seul sur ce PC");
            auto.Checked = true;
            Body.Controls.Add(auto);
            Label hint = Ui.Lbl("Protégé par ta session Windows : sur un autre PC, il faudra le mot de passe.", 8f, false, Ui.Dim);
            hint.Margin = new Padding(Ui.S(32), 0, Ui.S(4), Ui.S(4));
            Body.Controls.Add(hint);

            SteamButton ok = Ui.Btn(create ? "CRÉER LE COFFRE" : "DÉVERROUILLER", true);
            ok.AutoSize = false;
            ok.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            ok.Size = new Size(Ui.S(W), Ui.S(46));
            ok.Margin = new Padding(Ui.S(4), Ui.S(18), Ui.S(4), Ui.S(6));
            ok.Click += delegate { Go(); };
            Body.Controls.Add(ok);

            FlowLayoutPanel links = Ui.Row();
            links.Margin = new Padding(0, Ui.S(4), 0, 0);
            if (create) links.Controls.Add(Link("J'ai une sauvegarde (importer)", delegate { ImportFirst(); }));
            links.Controls.Add(Link("Quitter", delegate { DialogResult = DialogResult.Cancel; }));
            Body.Controls.Add(links);

            Label foot = Ui.Lbl("Chiffré en AES-256 · rien ne quitte ce PC", 8f, false, Color.FromArgb(100, 110, 120));
            foot.Margin = new Padding(Ui.S(4), Ui.S(14), Ui.S(4), 0);
            Body.Controls.Add(foot);

            AcceptButton = ok;
            Shown += delegate { pass.Box.Focus(); };
        }

        static LinkLabel Link(string text, EventHandler click)
        {
            var l = new LinkLabel();
            l.Text = text; l.AutoSize = true;
            l.LinkColor = Ui.Accent; l.ActiveLinkColor = Color.White; l.VisitedLinkColor = Ui.Accent;
            l.LinkBehavior = LinkBehavior.HoverUnderline;
            l.BackColor = Color.Transparent;
            l.Font = new Font("Segoe UI", 9.5f);
            l.Margin = new Padding(Ui.S(4), Ui.S(2), Ui.S(16), Ui.S(2));
            l.Click += click;
            return l;
        }

        void ShowError(string msg)
        {
            error.Text = msg; error.Visible = true;
            pass.Box.SelectAll(); pass.Box.Focus();
        }

        void Go()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                if (vault == null)
                {
                    if (pass.Value.Length < 8) { ShowError("Mets au moins 8 caractères."); return; }
                    if (pass.Value != pass2.Value) { ShowError("Les deux mots de passe ne sont pas pareils."); return; }
                    Result = App.Create(pass.Value);
                    DetectPrincipals(Result);
                    Result.Save();
                }
                else
                {
                    try { Result = App.OpenWithPassword(vault, pass.Value); }
                    catch (Exception ex) { ShowError(ex.Message.StartsWith("Mot de passe incorrect") ? "Mot de passe incorrect." : ex.Message); return; }
                    // Coffre d'une version précédente avec moins de tours PBKDF2 : on le renforce (nouveau sel).
                    if (Result.Iter < Coffre.Iterations) Result.ChangePassword(pass.Value);
                }
                ApplyAuto();
                DialogResult = DialogResult.OK;
            }
            finally { Cursor = Cursors.Default; }
        }

        void ApplyAuto()
        {
            if (auto.Checked) Result.SaveDpapi();
            else if (File.Exists(App.DpapiPath)) File.Delete(App.DpapiPath);
        }

        void ImportFirst()
        {
            using (var d = new OpenFileDialog())
            {
                d.Filter = "Sauvegarde Steam Switcher (*.ssvx;*.ssv)|*.ssvx;*.ssv|Tous les fichiers|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                byte[] f = File.ReadAllBytes(d.FileName);
                string pw = Prompt.Ask(this, "Importer", "Mot de passe maître de cette sauvegarde :", true, false);
                if (pw == null) return;
                Cursor = Cursors.WaitCursor;
                try
                {
                    Result = App.OpenWithPassword(f, pw);
                    Directory.CreateDirectory(App.Dir);
                    Result.Save();
                    ApplyAuto();
                    MessageBox.Show(this, Result.Data.Accounts.Count + " comptes importés. Ton mot de passe maître est celui de la sauvegarde.", Text);
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
                finally { Cursor = Cursors.Default; }
            }
        }

        // Comptes déjà mémorisés dans Steam au premier lancement = comptes principaux.
        public static void DetectPrincipals(App app)
        {
            foreach (Remembered r in Steam.ReadRemembered())
            {
                if (app.FindByLogin(r.Login) != null) continue;
                var a = new Account();
                a.Id = Guid.NewGuid().ToString("N");
                a.Login = r.Login; a.SteamId = r.SteamId; a.Persona = r.Persona;
                a.Principal = true;
                a.Games = new List<GameEntry>();
                a.Added = DateTime.UtcNow.Ticks;
                app.Data.Accounts.Add(a);
            }
        }
    }

    // Choix d'un jeu + visuel, et (nouveau compte) identifiants.
    class AccountForm : BaseDialog
    {
        public Account ResultAccount;
        public GameEntry ResultGame;

        readonly bool withAccount, withGame;
        readonly SteamField search;
        readonly ListBox results;
        readonly Label imgStatus;
        readonly FlowLayoutPanel imgRow;
        readonly List<Card> choices = new List<Card>();
        readonly List<byte[]> choiceBytes = new List<byte[]>();
        readonly SteamField login, email, note;
        readonly SecretBox pass, emailPass, orderPass;
        readonly SteamField orderUrl, orderEmail;
        readonly CheckBox principal, offline;
        readonly List<object[]> found = new List<object[]>();
        int loadToken;
        readonly Account editing;

        // mode : "nouveau", "jeu" (ajouter un jeu / changer le visuel), "modifier" (compte seulement)
        public AccountForm(string mode, Account acc, string gameName) : base(mode == "nouveau" ? "Ajouter un compte" : mode == "jeu" ? "Jeu et visuel" : "Modifier le compte")
        {
            editing = acc;
            withGame = mode != "modifier";
            withAccount = mode != "jeu";

            if (withGame)
            {
                Add("Le jeu", 12f, true, Ui.Text);
                FlowLayoutPanel r = Ui.Row();
                search = Ui.Box(420);
                search.Text = gameName ?? "";
                Button go = Ui.Btn("Chercher", true);
                go.Click += delegate { Search(); };
                search.Box.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(); } };
                r.Controls.Add(search); r.Controls.Add(go);
                Body.Controls.Add(r);
                results = new ListBox();
                results.BackColor = Ui.Field; results.ForeColor = Ui.Text; results.BorderStyle = BorderStyle.FixedSingle;
                results.Size = new Size(Ui.S(520), Ui.S(110)); results.Margin = new Padding(Ui.S(4));
                results.SelectedIndexChanged += delegate { LoadImages(); };
                Ui.DarkScroll(results);
                Body.Controls.Add(results);
                Add("Choisis un visuel", 12f, true, Ui.Text);
                imgStatus = Add("Cherche le jeu, puis clique dessus dans la liste.", 9f, false, Ui.Dim);
                imgRow = Ui.Row();
                for (int i = 0; i < 3; i++)
                {
                    var c = new Card(); c.Choice = true;
                    c.Size = new Size(Ui.S(200), Ui.S(250));
                    c.Visible = false;
                    int idx = i;
                    c.Click += delegate { Select(idx); };
                    choices.Add(c); choiceBytes.Add(null);
                    imgRow.Controls.Add(c);
                }
                Body.Controls.Add(imgRow);
            }

            if (withAccount)
            {
                // Deux colonnes : le compte Steam à gauche, la commande à droite.
                FlowLayoutPanel cols = Ui.Row();
                cols.WrapContents = false;
                FlowLayoutPanel left = Ui.Column(), right = Ui.Column();
                left.Margin = new Padding(0, 0, Ui.S(24), 0);
                left.Controls.Add(Ui.Lbl("Le compte Steam", 12f, true, Ui.Text));
                var t = new TableLayoutPanel();
                t.AutoSize = true; t.ColumnCount = 2;
                login = Ui.Box(230); pass = new SecretBox(230);
                email = Ui.Box(230); emailPass = new SecretBox(230); note = Ui.Box(230);
                AddRow(t, "Identifiant", login);
                AddRow(t, "Mot de passe", pass);
                AddRow(t, "E-mail (optionnel)", email);
                AddRow(t, "Mdp de l'e-mail", emailPass);
                left.Controls.Add(t);
                principal = new SteamCheck("");
                principal.Text = "Compte principal (jamais retiré de Steam)";
                principal.AutoSize = true; principal.ForeColor = Ui.Text; principal.Margin = new Padding(Ui.S(4), Ui.S(8), 0, 0);
                left.Controls.Add(principal);
                offline = new SteamCheck("");
                offline.Text = "Me mettre hors ligne (déconnecté du chat et des amis) sur ce compte";
                offline.AutoSize = true; offline.ForeColor = Ui.Text; offline.Margin = new Padding(Ui.S(4), Ui.S(6), 0, 0);
                left.Controls.Add(offline);

                right.Controls.Add(Ui.Lbl("STEAM GUARD (SITE)", 12f, true, Ui.Text));
                Label hint = Ui.Lbl("Optionnel. Le site où tu récupères le code Steam Guard : la connexion l'affichera avec les boutons SITE, EMAIL, MDP.", 8.5f, false, Ui.Dim);
                hint.MaximumSize = new Size(Ui.S(360), 0);
                right.Controls.Add(hint);
                var t2 = new TableLayoutPanel();
                t2.AutoSize = true; t2.ColumnCount = 2;
                orderUrl = Ui.Box(230); orderEmail = Ui.Box(230); orderPass = new SecretBox(230);
                Ui.Cue(orderUrl.Box, "https://…");
                AddRow(t2, "Lien du site", orderUrl);
                AddRow(t2, "E-mail du site", orderEmail);
                AddRow(t2, "Mdp du site", orderPass);
                AddRow(t2, "Note (optionnel)", note);
                right.Controls.Add(t2);

                cols.Controls.Add(left);
                cols.Controls.Add(right);
                Body.Controls.Add(cols);
                if (acc != null)
                {
                    login.Text = acc.Login; pass.Value = acc.Password; email.Text = acc.Email;
                    emailPass.Value = acc.EmailPassword; note.Text = acc.Note; principal.Checked = acc.Principal; offline.Checked = acc.Offline;
                    orderUrl.Text = acc.OrderUrl ?? ""; orderEmail.Text = acc.OrderEmail ?? ""; orderPass.Value = acc.OrderPassword;
                }
                Add("Le mot de passe est chiffré dans le coffre, jamais écrit en clair.", 8.5f, false, Ui.Dim);
            }

            Button ok = Ui.Btn("Enregistrer", true), cancel = Ui.Btn("Annuler", false);
            ok.Click += delegate { Save(); };
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; };
            Buttons(ok, cancel);
            CancelButton = cancel;
            if (withGame && !string.IsNullOrEmpty(gameName)) Shown += delegate { Search(); };
        }

        static void AddRow(TableLayoutPanel t, string label, Control c)
        {
            Label l = Ui.Lbl(label, 9.5f, false, Ui.Dim);
            l.Anchor = AnchorStyles.Left;
            t.Controls.Add(l);
            t.Controls.Add(c);
        }

        void Search()
        {
            string term = search.Text.Trim();
            if (term.Length == 0) return;
            results.Items.Clear(); found.Clear();
            results.Items.Add("Recherche…");
            var th = new Thread(delegate()
            {
                string err = null;
                var list = new List<object[]>();
                try
                {
                    byte[] b = Net.Get("https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(term) + "&l=french&cc=FR");
                    var d = App.Json().DeserializeObject(System.Text.Encoding.UTF8.GetString(b)) as Dictionary<string, object>;
                    object[] items = d != null && d.ContainsKey("items") ? d["items"] as object[] : null;
                    if (items != null)
                        foreach (object o in items)
                        {
                            var it = o as Dictionary<string, object>;
                            if (it == null) continue;
                            list.Add(new object[] { Convert.ToInt32(it["id"]), Convert.ToString(it["name"]) });
                        }
                }
                catch (Exception ex) { err = ex.Message; }
                Ui_(delegate
                {
                    results.Items.Clear();
                    if (err != null) { results.Items.Add("Erreur : " + err); return; }
                    found.AddRange(list);
                    foreach (object[] f in list) results.Items.Add(f[1] + "   (" + f[0] + ")");
                    if (list.Count == 0) results.Items.Add("Rien trouvé : le nom tapé sera gardé, sans visuel.");
                    else results.SelectedIndex = 0;
                });
            });
            th.IsBackground = true; th.Start();
        }

        void Ui_(MethodInvoker m)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(m); } catch { }
        }

        void LoadImages()
        {
            int i = results.SelectedIndex;
            if (i < 0 || i >= found.Count) return;
            int appid = (int)found[i][0];
            int token = ++loadToken;
            for (int k = 0; k < 3; k++) { choices[k].Visible = false; choiceBytes[k] = null; }
            imgStatus.Text = "Chargement des visuels…";
            var th = new Thread(delegate()
            {
                string b = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/" + appid + "/";
                string[][] cands = {
                    new[] { b + "library_600x900.jpg", "Jaquette" },
                    new[] { b + "header.jpg", "Bannière" },
                    new[] { b + "capsule_616x353.jpg", "Capsule" },
                    new[] { b + "logo.png", "Logo" } };
                var got = new List<object[]>();
                foreach (string[] c in cands)
                {
                    if (got.Count >= 3 || token != loadToken) break;
                    byte[] data = Net.TryGet(c[0]);
                    if (data != null && data.Length > 500) got.Add(new object[] { data, c[1] });
                }
                if (got.Count < 3 && token == loadToken)
                {
                    try
                    {
                        byte[] j = Net.Get("https://store.steampowered.com/api/appdetails?appids=" + appid + "&filters=basic");
                        string s = System.Text.Encoding.UTF8.GetString(j);
                        int p = s.IndexOf("\"header_image\":\"");
                        if (p > 0)
                        {
                            p += 16;
                            string url = s.Substring(p, s.IndexOf('"', p) - p).Replace("\\/", "/");
                            byte[] data = Net.TryGet(url);
                            if (data != null) got.Add(new object[] { data, "Bannière" });
                        }
                    }
                    catch { }
                }
                Ui_(delegate
                {
                    if (token != loadToken) return;
                    for (int k = 0; k < 3; k++)
                    {
                        if (k < got.Count)
                        {
                            choiceBytes[k] = (byte[])got[k][0];
                            choices[k].Img = Ui.FromBytes(choiceBytes[k]);
                            choices[k].Title = (string)got[k][1];
                            choices[k].Visible = true;
                        }
                    }
                    imgStatus.Text = got.Count == 0 ? "Aucun visuel trouvé pour ce jeu." : "Clique sur le visuel que tu veux.";
                    Select(0);
                });
            });
            th.IsBackground = true; th.Start();
        }

        int selected = -1;
        void Select(int i)
        {
            selected = choiceBytes[i] == null ? -1 : i;
            for (int k = 0; k < 3; k++) { choices[k].Selected = k == selected; choices[k].Invalidate(); }
        }

        void Save()
        {
            if (withGame)
            {
                int i = results.SelectedIndex;
                var g = new GameEntry();
                if (i >= 0 && i < found.Count) { g.AppId = (int)found[i][0]; g.Name = (string)found[i][1]; }
                else g.Name = search.Text.Trim();
                if (selected >= 0) g.Image = Convert.ToBase64String(choiceBytes[selected]);
                if (string.IsNullOrEmpty(g.Name) && !withAccount) { MessageBox.Show(this, "Tape le nom du jeu.", Text); return; }
                ResultGame = string.IsNullOrEmpty(g.Name) ? null : g;
            }
            if (withAccount)
            {
                if (login.Text.Trim().Length == 0) { MessageBox.Show(this, "Il faut l'identifiant de connexion Steam.", Text); return; }
                Account a = editing ?? new Account();
                if (editing == null)
                {
                    a.Id = Guid.NewGuid().ToString("N");
                    a.Games = new List<GameEntry>();
                    a.Added = DateTime.UtcNow.Ticks;
                }
                if (!string.Equals(a.Login, login.Text.Trim(), StringComparison.OrdinalIgnoreCase)) a.SteamId = null;
                a.Login = login.Text.Trim();
                a.Password = pass.Value;
                a.Email = email.Text.Trim();
                a.EmailPassword = emailPass.Value;
                a.Note = note.Text.Trim();
                a.OrderUrl = orderUrl.Text.Trim();
                a.OrderEmail = orderEmail.Text.Trim();
                a.OrderPassword = orderPass.Value;
                a.Principal = principal.Checked;
                a.Offline = offline.Checked;
                ResultAccount = a;
            }
            DialogResult = DialogResult.OK;
        }
    }

    class OptionsForm : BaseDialog
    {
        readonly App app;
        public bool Changed;

        public OptionsForm(App app) : base("Options")
        {
            this.app = app;
            var auto = new SteamCheck("");
            auto.Text = "Déverrouiller le coffre tout seul sur ce PC (DPAPI Windows)";
            auto.Checked = File.Exists(App.DpapiPath);
            var type = new SteamCheck("");
            type.Text = "Taper identifiant et mot de passe dans la fenêtre de Steam";
            type.Checked = app.Data.AutoType;
            foreach (CheckBox c in new[] { auto, type }) { c.AutoSize = true; c.ForeColor = Ui.Text; c.Margin = new Padding(Ui.S(4), Ui.S(6), 0, 0); Body.Controls.Add(c); }

            Label th = Add("THÈME", 8.5f, true, Ui.Accent);
            th.Margin = new Padding(Ui.S(4), Ui.S(14), 0, Ui.S(4));
            var picker = new ThemePicker();
            picker.Margin = new Padding(Ui.S(4), 0, 0, Ui.S(8));
            Body.Controls.Add(picker);
            picker.Picked += delegate(string id)
            {
                Themes.Save(id);
                if (MessageBox.Show(this, "Thème « " + Themes.Find(id).Nom + " » choisi. Il s'applique au prochain lancement : relancer l'appli maintenant ?", Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    try { Process.Start(Application.ExecutablePath, "--attendre"); } catch { return; }
                    Application.Exit();
                }
            };
            auto.CheckedChanged += delegate { if (auto.Checked) app.SaveDpapi(); else if (File.Exists(App.DpapiPath)) File.Delete(App.DpapiPath); };
            type.CheckedChanged += delegate { app.Data.AutoType = type.Checked; app.Save(); };

            Button pw = Ui.Btn("Changer le mot de passe maître", false);
            pw.Click += delegate
            {
                string p = Prompt.Ask(this, "Mot de passe maître", "Nouveau mot de passe maître (8 caractères minimum) :", true, true);
                if (p == null) return;
                if (p.Length < 8) { MessageBox.Show(this, "Trop court.", Text); return; }
                Cursor = Cursors.WaitCursor;
                app.ChangePassword(p);
                Cursor = Cursors.Default;
                MessageBox.Show(this, "C'est changé. Les anciennes exportations gardent l'ancien mot de passe.", Text);
            };
            Button det = Ui.Btn("Reprendre les comptes déjà dans Steam comme principaux", false);
            det.Click += delegate
            {
                int before = app.Data.Accounts.Count;
                UnlockForm.DetectPrincipals(app);
                app.Save(); Changed = true;
                MessageBox.Show(this, (app.Data.Accounts.Count - before) + " compte(s) ajouté(s).", Text);
            };
            Button diag = Ui.Btn("Diagnostic de la fenêtre Steam", false);
            diag.Click += delegate
            {
                Cursor = Cursors.WaitCursor;
                string d = LoginScreen.Dump();
                Cursor = Cursors.Default;
                App.Log("Diagnostic :\n" + d);
                using (var v = new TextView("Diagnostic", d)) v.ShowDialog(this);
            };
            Button folder = Ui.Btn("Ouvrir le dossier du coffre", false);
            folder.Click += delegate { Process.Start("explorer.exe", "/select,\"" + App.VaultPath + "\""); };
            Button src = Ui.Btn("Récupérer le code source (.zip)", false);
            src.Click += delegate
            {
                using (System.IO.Stream s = typeof(OptionsForm).Assembly.GetManifestResourceStream("code-source.zip"))
                using (var d = new SaveFileDialog())
                {
                    if (s == null) { MessageBox.Show(this, "Pas de code source dans cette version.", Text); return; }
                    d.Filter = "Archive zip (*.zip)|*.zip";
                    d.FileName = "SteamSwitcher-code-source.zip";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    using (var f = File.Create(d.FileName)) s.CopyTo(f);
                    MessageBox.Show(this, "Code source enregistré. Pour recompiler : décompresse, puis lance build.ps1.", Text);
                }
            };
            foreach (Button b in new[] { pw, det, diag, folder, src }) Body.Controls.Add(b);
            Add("Coffre : " + App.VaultPath + "\nPropre à ce PC (déverrouillage auto, journal, copies Steam) : " + App.LocalDir, 8.5f, false, Ui.Dim);
            Button ok = Ui.Btn("Fermer", true);
            ok.Click += delegate { Close(); };
            Buttons(ok);
        }
    }
}
