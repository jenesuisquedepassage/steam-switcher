using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SteamSwitcher
{
    // Tests sans toucher à Steam ni au vrai coffre : node Tests.exe <dossier de copies des fichiers Steam>
    static class Tests
    {
        static int fails;
        static void Ok(bool c, string what) { Console.WriteLine((c ? "OK    " : "ECHEC ") + what); if (!c) fails++; }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "apercu") { if (args.Length > 2) Themes.Use(args[2]); Apercu(args[1]); return; }
            if (args.Length > 0 && args[0] == "steam") { VraiSteam(args[1], int.Parse(args[2])); return; }
            // 0. Vecteurs de test officiels (on compare avec des résultats publiés, pas avec nous-mêmes)
            byte[] tag0 = new byte[16];
            byte[] c0 = Gcm.Encrypt(new byte[32], new byte[12], new byte[0], new byte[16], tag0);
            Ok(Hex(c0) == "cea7403d4d606b6e074ec5d3baf39d18" && Hex(tag0) == "d0d1c8a799996bf0265b98b5d48ab919", "AES-256-GCM = vecteur officiel n°14 (McGrew-Viega / NIST)");
            byte[] tag1 = new byte[16];
            byte[] c1 = Gcm.Encrypt(Unhex("feffe9928665731c6d6a8f9467308308feffe9928665731c6d6a8f9467308308"), Unhex("cafebabefacedbaddecaf888"),
                Unhex("feedfacedeadbeeffeedfacedeadbeefabaddad2"),
                Unhex("d9313225f88406e5a55909c5aff5269a86a7a9531534f7da2e4c303d8a318a721c3c0c95956809532fcf0e2449a6b525b16aedf5aa0de657ba637b39"), tag1);
            Ok(Hex(c1) == "522dc1f099567d07f47f37a32a84427d643a8cdcbfe5c0c97598a2bd2555d1aa8cb08e48590dbb3da7b08b1056828838c5f61e6393ba7a0abcc9f662"
               && Hex(tag1) == "76fc6ece0f4e1768cddf8853bb2d551b", "AES-256-GCM = vecteur officiel n°16 (avec données authentifiées)");
            Ok(Hex(Coffre.DeriveKey("passwordPASSWORDpassword", Encoding.ASCII.GetBytes("saltSALTsaltSALTsaltSALTsaltSALTsalt"), 4096)) == "348c89dbcbd32b2f32d814b8116e84cf2b17347ebc1800181c4e2a1fb8dd53e1", "PBKDF2-SHA256 = vecteur publié (4096 tours)");

            // 1. Chiffrement
            byte[] salt = Coffre.NewSalt();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] key = Coffre.DeriveKey("motdepasse-test", salt, Coffre.Iterations);
            Console.WriteLine("PBKDF2 " + Coffre.Iterations + " itérations : " + sw.ElapsedMilliseconds + " ms");
            byte[] plain = Encoding.UTF8.GetBytes("{\"secret\":\"éàü test\"}");
            byte[] f = Coffre.Seal(plain, key, salt, Coffre.Iterations);
            Ok(Encoding.UTF8.GetString(Coffre.Open(f, key)) == "{\"secret\":\"éàü test\"}", "AES-GCM aller-retour");
            Ok(Encoding.UTF8.GetString(f).IndexOf("secret") < 0, "rien en clair dans le fichier");
            try { Coffre.Open(f, Coffre.DeriveKey("mauvais", salt, Coffre.Iterations)); Ok(false, "mauvais mot de passe refusé"); }
            catch (Exception ex) { Ok(ex.Message.Contains("incorrect"), "mauvais mot de passe refusé (" + ex.Message + ")"); }
            byte[] f2 = Coffre.Seal(plain, key, salt, Coffre.Iterations);
            Ok(Hex(f).Substring(48, 24) != Hex(f2).Substring(48, 24) && Hex(f) != Hex(f2), "nonce neuf à chaque sauvegarde (2 sauvegardes = 2 fichiers différents)");
            byte[] f3 = (byte[])f.Clone(); f3[5] ^= 1;
            try { Coffre.Open(f3, key); Ok(false, "en-tête modifié refusé"); } catch { Ok(true, "en-tête modifié (nombre de tours) refusé"); }
            f[f.Length - 1] ^= 1;
            try { Coffre.Open(f, key); Ok(false, "fichier modifié refusé"); } catch { Ok(true, "fichier modifié refusé"); }

            // 1b. Le vrai coffre (sans le déchiffrer) : en-tête et absence de texte en clair
            string vrai = args.Length > 1 ? args[1] : null;
            if (vrai != null && File.Exists(vrai))
            {
                byte[] v = File.ReadAllBytes(vrai);
                byte[] vs; int vi;
                Ok(Coffre.ReadHeader(v, out vs, out vi), "vrai coffre : en-tête SSV1 valide (" + v.Length + " octets, " + vi + " tours, sel " + Hex(vs).Substring(0, 8) + "…)");
                bool clair = false;
                foreach (Remembered r in Steam.ReadRemembered())
                    foreach (Encoding enc in new Encoding[] { Encoding.UTF8, Encoding.Unicode })
                        if (Hex(v).Contains(Hex(enc.GetBytes(r.Login)))) clair = true;
                foreach (string mot in new[] { "Login", "Password", "Accounts", "{\"" })
                    if (Hex(v).Contains(Hex(Encoding.UTF8.GetBytes(mot)))) clair = true;
                Ok(!clair, "vrai coffre : aucun identifiant ni mot-clé JSON lisible dedans");
                double ent = Entropie(v, 52);
                Ok(ent > 7.0 || v.Length < 1200, "vrai coffre : contenu d'apparence aléatoire (" + ent.ToString("0.00") + " bits/octet)");
            }

            // 2. Coffre complet (export / import) avec images
            App a = App.Create("maitre-test-123");
            var acc = new Account { Id = "1", Login = "jetable1", Password = "pw-ABC", Email = "x@y.z", EmailPassword = "pw2", Games = new List<GameEntry>() };
            acc.Games.Add(new GameEntry { Name = "Portal 2", AppId = 620, Image = Convert.ToBase64String(new byte[50000]) });
            a.Data.Accounts.Add(acc);
            byte[] export = a.Seal();
            App b = App.OpenWithPassword(export, "maitre-test-123");
            Ok(b.Data.Accounts.Count == 1 && b.Data.Accounts[0].Password == "pw-ABC" && b.Data.Accounts[0].Games[0].Image.Length == a.Data.Accounts[0].Games[0].Image.Length, "export puis import (comptes, jeux, visuels)");
            try { App.OpenWithPassword(export, "faux"); Ok(false, "import avec faux mot de passe refusé"); } catch { Ok(true, "import avec faux mot de passe refusé"); }

            // 3. Fichiers Steam (copies)
            if (args.Length == 0) { Console.WriteLine("(pas de dossier de copies : tests Steam sautés)"); Fin(); return; }
            Steam.TestDir = args[0];
            foreach (string p in new[] { Steam.LoginUsersPath, Steam.ConfigPath, Steam.LocalPath })
            {
                string t = File.ReadAllText(p, Encoding.UTF8);
                Ok(Vdf.Write(Vdf.Parse(t)).Replace("\r\n", "\n").Trim() == t.Replace("\r\n", "\n").Trim(), "relecture identique de " + Path.GetFileName(p));
            }
            List<Remembered> rem = Steam.ReadRemembered();
            Console.WriteLine("Comptes mémorisés : " + string.Join(", ", rem.ConvertAll(r => r.Login + " (" + r.Persona + ")").ToArray()));
            if (rem.Count < 2) { Fin(); return; }
            string keep = rem[0].Login, drop = rem[1].Login;
            var prot = new List<string> { keep };

            List<string> none = Steam.Forget(new List<string> { keep }, prot, null);
            Ok(none.Count == 0 && Steam.ReadRemembered().Count == rem.Count, "un compte principal n'est jamais retiré");

            string bk = Path.Combine(args[0], "bak");
            List<string> removed = Steam.Forget(new List<string> { drop }, prot, bk);
            Ok(removed.Count == 1, "jetable retiré de loginusers.vdf");
            Ok(!Steam.ReadRemembered().Exists(r => r.Login == drop) && Steam.ReadRemembered().Exists(r => r.Login == keep), "l'autre compte est toujours là");
            VNode cfg = Vdf.Parse(File.ReadAllText(Steam.ConfigPath)).Path("InstallConfigStore", "Software", "Valve", "Steam", "Accounts");
            Ok(cfg.Get(drop) == null && cfg.Get(keep) != null, "config.vdf : Accounts nettoyé");
            VNode cc = Vdf.Parse(File.ReadAllText(Steam.LocalPath)).Path("MachineUserConfigStore", "Software", "Valve", "Steam", "ConnectCache");
            Ok(cc.Get(Steam.Crc32Hex(drop) + "1") == null && cc.Get(Steam.Crc32Hex(keep) + "1") != null, "local.vdf : jeton du jetable supprimé, jeton du principal gardé");
            Ok(File.Exists(Path.Combine(bk, "loginusers.vdf")) && File.Exists(Path.Combine(bk, "config.vdf")) && File.Exists(Path.Combine(bk, "local.vdf")), "copies de sécurité faites");

            Steam.SetAutoLogin(keep);
            VNode users = Vdf.Parse(File.ReadAllText(Steam.LoginUsersPath)).Get("users");
            Ok(users.Children[0].Str("AutoLogin") == "1", "connexion auto préparée");
            Fin();
        }

        // Captures de l'interface avec de faux comptes (coffre de test, rien d'écrit dans le vrai).
        static void Apercu(string dossier)
        {
            Win.SetProcessDPIAware();
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;
            App a = App.Create("test-apercu");
            UnlockForm.DetectPrincipals(a);
            int n = 0;
            foreach (object[] j in new[] { new object[] { 1245620, "ELDEN RING", "library_600x900.jpg" }, new object[] { 1091400, "Cyberpunk 2077", "header.jpg" },
                                           new object[] { 252490, "Rust", "library_600x900.jpg" }, new object[] { 271590, "Grand Theft Auto V Legacy", "logo.png" } })
            {
                var acc = new Account { Id = "t" + n, Login = "jetable_" + (++n), Password = "x", Games = new List<GameEntry>() };
                byte[] img = Net.TryGet("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/" + j[0] + "/" + j[2]);
                acc.Games.Add(new GameEntry { Name = (string)j[1], AppId = (int)j[0], Image = img == null ? null : Convert.ToBase64String(img) });
                acc.Games[0].Status = n == 1 ? 1 : n == 2 ? 2 : 0;
                acc.Games[0].Favorite = n == 3;
                if (n == 2) { acc.OrderUrl = "https://oplata.info/info/purchases.asp?lang=en-US"; acc.OrderEmail = "exemple@mail.test"; acc.OrderPassword = "test-apercu"; }
                if (n == 3) acc.Games.Add(new GameEntry { Name = "Portal 2", AppId = 620, Image = Convert.ToBase64String(Net.Get("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/620/library_600x900.jpg")) });
                a.Data.Accounts.Add(acc);
            }
            var m = new MainForm(a);
            m.Show();
            Pump(1500);
            Pump(6000);
            var nonPub = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            foreach (System.Windows.Forms.Control c in AllControls(m))
                if ((c is CoverTile && ((CoverTile)c).Title == "Rust") || (c is AccountRow && ((AccountRow)c).Name1 == "caca"))
                {
                    c.GetType().GetField("hover", nonPub).SetValue(c, true);
                    if (c is CoverTile)
                    {
                        c.GetType().GetField("pop", nonPub).SetValue(c, 1f); c.GetType().GetField("dir", nonPub).SetValue(c, 1);
                        c.Parent.GetType().GetMethod("OnTileHover", nonPub).Invoke(c.Parent, new object[] { c, true });
                    }
                    c.Invalidate();
                }
            Pump(300);
            Capture(m, Path.Combine(dossier, "principal.png"));
            m.TopMost = true; m.Activate(); Pump(400);
            foreach (System.Windows.Forms.Control c in AllControls(m))
                if (c is CoverTile && ((CoverTile)c).Title == "Rust")
                    c.Parent.GetType().GetMethod("OnTileHover", nonPub).Invoke(c.Parent, new object[] { c, true });
            foreach (System.Windows.Forms.Form tf in System.Windows.Forms.Application.OpenForms) if (tf is TipForm) tf.TopMost = true;
            Pump(400);
            using (var sb = new System.Drawing.Bitmap(m.Width, m.Height))
            {
                using (var g = System.Drawing.Graphics.FromImage(sb)) g.CopyFromScreen(m.Location, System.Drawing.Point.Empty, m.Size);
                sb.Save(Path.Combine(dossier, "survol.png"));
            }
            m.TopMost = false;
            // Onglet Favoris
            m.GetType().GetField("sortMode", nonPub).SetValue(m, 2);
            var barF = (LibraryBar)m.GetType().GetField("bar", nonPub).GetValue(m); barF.Selected = 2;
            m.GetType().GetMethod("Rebuild", nonPub).Invoke(m, null); Pump(500);
            Capture(m, Path.Combine(dossier, "favoris.png"));
            m.GetType().GetField("sortMode", nonPub).SetValue(m, 0); barF.Selected = 0;
            m.GetType().GetMethod("Rebuild", nonPub).Invoke(m, null); Pump(300);
            m.Size = new System.Drawing.Size(820, 720); Pump(600);
            Capture(m, Path.Combine(dossier, "etroit.png"));
            m.Size = new System.Drawing.Size(1280, 840); Pump(300);
            m.TopMost = true; m.Activate(); m.Size = new System.Drawing.Size(1000, 360); Pump(800);
            using (var sb = new System.Drawing.Bitmap(m.Width, m.Height))
            {
                using (var g = System.Drawing.Graphics.FromImage(sb)) g.CopyFromScreen(m.Location, System.Drawing.Point.Empty, m.Size);
                sb.Save(Path.Combine(dossier, "ecran.png"));
            }
            m.TopMost = false;
            var f = new AccountForm("nouveau", null, "elden ring");
            f.Show();
            Pump(9000);
            Capture(f, Path.Combine(dossier, "ajout.png"));
            var h = new LoginHelperForm(a.Data.Accounts[3]);
            h.Show(); h.Status("Saisie de l'identifiant et du mot de passe…");
            Pump(900);
            Capture(h, Path.Combine(dossier, "assistant.png"));
            h.ShowGuardNow();
            Pump(300);
            Capture(h, Path.Combine(dossier, "assistant2.png"));
            h.Close();
            Account ja = a.Data.Accounts.Find(x => x.Login == "jetable_2");
            var mf = new AccountForm("modifier", ja, null); mf.Show(); Pump(600);
            Capture(mf, Path.Combine(dossier, "modifier.png")); mf.Close();
            var h2 = new LoginHelperForm(ja); h2.Show(); Pump(400); h2.ShowGuardNow(); Pump(400);
            Capture(h2, Path.Combine(dossier, "guard.png")); h2.Close();
            a.Data.LastChange = App.Now(); a.Data.Created = App.Now() - 35 * TimeSpan.TicksPerDay;
            Ok(MainForm.BackupDue(a.Data), "rappel dû après 35 jours avec des changements");
            a.Data.LastExport = App.Now() - 10 * TimeSpan.TicksPerDay; a.Data.LastChange = App.Now() - 20 * TimeSpan.TicksPerDay;
            Ok(!MainForm.BackupDue(a.Data), "pas de rappel sans changement depuis la dernière sauvegarde");
            a.Data.LastExport = App.Now() - 31 * TimeSpan.TicksPerDay; a.Data.LastChange = App.Now();
            Ok(MainForm.BackupDue(a.Data), "rappel dû 31 jours après la dernière sauvegarde + changement");
            a.Data.LastReminder = App.Now() - TimeSpan.TicksPerHour;
            Ok(!MainForm.BackupDue(a.Data), "« plus tard » = pas de rappel avant demain");
            var rm = new BackupReminder(a.Data);
            rm.Show();
            Pump(500);
            Capture(rm, Path.Combine(dossier, "rappel.png"));
            var u1 = new UnlockForm(new byte[64]); u1.Show(); Pump(600);
            Capture(u1, Path.Combine(dossier, "deverrouillage.png")); u1.Close();
            var u2 = new UnlockForm(null); u2.Show(); Pump(600);
            Capture(u2, Path.Combine(dossier, "creation.png")); u2.Close();
            Ok(Updates.IsNewer("1.10.0", "1.9.2") && !Updates.IsNewer("1.2.0", "1.2.0") && !Updates.IsNewer("1.1.0", "1.2.0"), "comparaison des versions");
            var stF = (StatusStrip2)m.GetType().GetField("status", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(m);
            stF.NewVersion = "1.3.0"; stF.Invalidate(); Pump(300);
            Capture(m, Path.Combine(dossier, "version.png"));
            var of = new OptionsForm(a); of.Show(); Pump(600);
            Capture(of, Path.Combine(dossier, "options.png")); of.Close();
        }

        // Changement réel vers un compte (principal ou faux compte sans mot de passe), avec relevé des fenêtres de Steam.
        static void VraiSteam(string login, int secondes)
        {
            Win.SetProcessDPIAware();
            System.Windows.Forms.Application.EnableVisualStyles();
            App a = App.Create("test-steam");
            UnlockForm.DetectPrincipals(a);
            Account t = a.FindByLogin(login);
            if (t == null) { t = new Account { Id = "x", Login = login, Games = new List<GameEntry>() }; a.Data.Accounts.Add(t); }
            string fauxMdp = Environment.GetEnvironmentVariable("SSW_TEST_MDP");
            if (!string.IsNullOrEmpty(fauxMdp) && !t.Principal) t.Password = fauxMdp;
            var h = new LoginHelperForm(t);
            var job = new SwitchJob(a, t, h);
            h.Job = job;
            bool done = false;
            h.Done += delegate(string id) { App.Log("TEST connecté, SteamID " + id); done = true; };
            h.Show();
            job.Start();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long next = 15000;
            while (sw.ElapsedMilliseconds < secondes * 1000L && !done)
            {
                Pump(500);
                if (sw.ElapsedMilliseconds > next) { next += 15000; App.Log("TEST relevé :\n" + LoginScreen.Dump()); }
            }
            App.Log("TEST fin : connecté=" + done + " ActiveUser=" + Steam.ActiveUser() + " AutoLoginUser=" + Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "AutoLoginUser", ""));
            job.Cancel = true;
        }

        static IEnumerable<System.Windows.Forms.Control> AllControls(System.Windows.Forms.Control root)
        {
            foreach (System.Windows.Forms.Control c in root.Controls)
            {
                yield return c;
                foreach (System.Windows.Forms.Control d in AllControls(c)) yield return d;
            }
        }

        static void Pump(int ms)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(20); }
        }

        static void Capture(System.Windows.Forms.Form f, string path)
        {
            using (var b = new System.Drawing.Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                b.Save(path);
            }
        }

        static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }

        static byte[] Unhex(string s)
        {
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(2 * i, 2), 16);
            return b;
        }

        static double Entropie(byte[] b, int from)
        {
            var n = new int[256]; int t = b.Length - from;
            for (int i = from; i < b.Length; i++) n[b[i]]++;
            double e = 0;
            foreach (int c in n) if (c > 0) { double p = (double)c / t; e -= p * Math.Log(p, 2); }
            return e;
        }

        static void Fin()
        {
            Console.WriteLine(fails == 0 ? "TOUT EST OK" : fails + " ECHEC(S)");
            Environment.Exit(fails == 0 ? 0 : 1);
        }
    }
}
