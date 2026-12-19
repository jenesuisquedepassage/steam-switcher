using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace SteamSwitcher
{
    static class Win
    {
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr p);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public int cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO l);

        // Millisecondes depuis la dernière action de l'utilisateur (souris ou clavier).
        public static int IdleMs()
        {
            var l = new LASTINPUTINFO(); l.cbSize = Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref l)) return int.MaxValue;
            return (int)unchecked((uint)Environment.TickCount - l.dwTime);
        }

        public static bool IsSteamWindow(IntPtr h)
        {
            if (h == IntPtr.Zero) return false;
            int pid; GetWindowThreadProcessId(h, out pid);
            return IsSteamProcess(pid);
        }

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy, mouseData, dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public int dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public int type; public UNION u; }

        const int KEYUP = 0x2, UNICODE = 0x4;
        public const ushort VK_CONTROL = 0x11, VK_RETURN = 0x0D, VK_MENU = 0x12;

        static INPUT Key(ushort vk, ushort scan, int flags)
        {
            var i = new INPUT();
            i.type = 1;
            i.u.ki.wVk = vk; i.u.ki.wScan = scan; i.u.ki.dwFlags = flags;
            return i;
        }

        static void Send(List<INPUT> l)
        {
            INPUT[] a = l.ToArray();
            SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void Press(ushort vk)
        {
            Send(new List<INPUT> { Key(vk, 0, 0), Key(vk, 0, KEYUP) });
        }

        public static void Combo(ushort mod, ushort vk)
        {
            Send(new List<INPUT> { Key(mod, 0, 0), Key(vk, 0, 0), Key(vk, 0, KEYUP), Key(mod, 0, KEYUP) });
        }

        public static void Type(string s)
        {
            foreach (char c in s)
            {
                Send(new List<INPUT> { Key(0, c, UNICODE), Key(0, c, UNICODE | KEYUP) });
                Thread.Sleep(12);
            }
        }

        // Tape seulement tant que la fenêtre h est devant : si l'utilisateur passe sur une autre
        // fenêtre (Discord, navigateur…), on s'arrête aussitôt pour ne rien taper chez elle.
        public static bool TypeInto(IntPtr h, string s)
        {
            foreach (char c in s)
            {
                if (GetForegroundWindow() != h) return false;
                Send(new List<INPUT> { Key(0, c, UNICODE), Key(0, c, UNICODE | KEYUP) });
                Thread.Sleep(12);
            }
            return GetForegroundWindow() == h;
        }

        public static void Click(int x, int y)
        {
            POINT old; GetCursorPos(out old);
            SetCursorPos(x, y);
            var d = new INPUT(); d.type = 0; d.u.mi.dwFlags = 0x2;
            var u = new INPUT(); u.type = 0; u.u.mi.dwFlags = 0x4;
            Send(new List<INPUT> { d, u });
            Thread.Sleep(80);
            SetCursorPos(old.X, old.Y);
        }

        public static void Foreground(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, 9);
            // Une pression d'Alt autorise le changement de premier plan.
            Send(new List<INPUT> { Key(VK_MENU, 0, 0), Key(VK_MENU, 0, KEYUP) });
            SetForegroundWindow(h);
        }

        public static string Text(IntPtr h)
        {
            var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString();
        }

        public static string Class(IntPtr h)
        {
            var sb = new StringBuilder(256); GetClassName(h, sb, 256); return sb.ToString();
        }

        // Fenêtres visibles de Steam (steam.exe / steamwebhelper.exe).
        public static List<IntPtr> SteamWindows()
        {
            var pids = new HashSet<int>();
            foreach (string n in new[] { "steam", "steamwebhelper" })
                foreach (Process p in Process.GetProcessesByName(n)) pids.Add(p.Id);
            var l = new List<IntPtr>();
            EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                int pid; GetWindowThreadProcessId(h, out pid);
                if (pids.Contains(pid) && IsWindowVisible(h) && Text(h).Length > 0) l.Add(h);
                return true;
            }, IntPtr.Zero);
            return l;
        }

        public static bool IsSteamProcess(int pid)
        {
            try
            {
                string n = Process.GetProcessById(pid).ProcessName.ToLowerInvariant();
                return n == "steam" || n == "steamwebhelper";
            }
            catch { return false; }
        }
    }

    // Ce qu'on trouve dans une fenêtre de connexion Steam (via UI Automation).
    class LoginScreen
    {
        public AutomationElement User, Pass, AddAccount, SignIn;
        static readonly string[] SignInNames = { "se connecter", "connexion", "sign in", "log in", "login" };
        public bool Error, Guard;
        public int Count;
        static readonly string[] ErrorWords = { "vérifier votre nom de compte", "check your account name", "mot de passe incorrect", "incorrect password", "trop de tentatives", "too many" };
        static readonly string[] GuardWords = { "steam guard", "code envoyé", "code sent", "saisissez le code", "enter the code", "approuver", "approve" };

        static readonly string[] AddNames = { "ajouter un compte", "add account", "add an account", "ajouter un autre compte" };

        public static LoginScreen Inspect(IntPtr h)
        {
            var ls = new LoginScreen();
            try
            {
                AutomationElement root = AutomationElement.FromHandle(h);
                // Toutes les propriétés utiles lues en une seule fois (bien plus rapide qu'une lecture par élément)
                var cr = new CacheRequest();
                cr.Add(AutomationElement.ControlTypeProperty);
                cr.Add(AutomationElement.NameProperty);
                cr.Add(AutomationElement.IsPasswordProperty);
                cr.Add(AutomationElement.BoundingRectangleProperty);
                AutomationElementCollection all;
                using (cr.Activate()) all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                ls.Count = all.Count;
                var before = new List<AutomationElement>();
                foreach (AutomationElement e in all)
                {
                    ControlType ct = e.Cached.ControlType;
                    if (ct == ControlType.Edit)
                    {
                        if (e.Cached.IsPassword)
                        {
                            if (ls.Pass != null) continue;
                            ls.Pass = e;
                            // Champ identifiant = dernier champ avant le mot de passe qui a le même gabarit que lui
                            // (Chromium expose aussi des petits nœuds « Edit » pour les libellés).
                            System.Windows.Rect p = e.Cached.BoundingRectangle;
                            for (int i = before.Count - 1; i >= 0 && ls.User == null; i--)
                            {
                                System.Windows.Rect r = before[i].Cached.BoundingRectangle;
                                if (!r.IsEmpty && Math.Abs(r.Height - p.Height) < 6 && Math.Abs(r.Width - p.Width) < 12 && r.Bottom <= p.Top + 2) ls.User = before[i];
                            }
                        }
                        else if (ls.Pass == null) before.Add(e);
                    }
                    else
                    {
                        string name = (e.Cached.Name ?? "").Trim().ToLowerInvariant();
                        if (ls.AddAccount == null) foreach (string a in AddNames) if (name == a) ls.AddAccount = e;
                        if (ls.Pass != null && ls.SignIn == null && ct == ControlType.Button)
                            foreach (string a in SignInNames) if (name == a) ls.SignIn = e;
                        foreach (string w in ErrorWords) if (name.Contains(w)) ls.Error = true;
                        foreach (string w in GuardWords) if (name.Contains(w)) ls.Guard = true;
                    }
                }
            }
            catch (Exception ex) { App.Log("UIA : " + ex.Message); }
            return ls;
        }

        // Liste les éléments des fenêtres Steam (types et noms, jamais le contenu des champs).
        public static string Dump()
        {
            var sb = new StringBuilder();
            foreach (IntPtr h in Win.SteamWindows())
            {
                Win.RECT r; Win.GetWindowRect(h, out r);
                sb.AppendLine("Fenêtre « " + Win.Text(h) + " » classe " + Win.Class(h) + " " + (r.Right - r.Left) + "x" + (r.Bottom - r.Top));
                try
                {
                    AutomationElementCollection all = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, Condition.TrueCondition);
                    int n = 0;
                    foreach (AutomationElement e in all)
                    {
                        if (++n > 400) { sb.AppendLine("  …"); break; }
                        ControlType ct = e.Current.ControlType;
                        string name = ct == ControlType.Edit
                            ? "(champ" + (e.Current.IsPassword ? " mot de passe" : "") + (e.Current.IsKeyboardFocusable ? ", focusable" : "") + ", " + e.Current.BoundingRectangle.Width + "x" + e.Current.BoundingRectangle.Height + ")"
                            : (e.Current.Name ?? "");
                        if (name.Length > 60) name = name.Substring(0, 60);
                        if (name.Length == 0 && ct != ControlType.Edit && ct != ControlType.Button) continue;
                        sb.AppendLine("  " + ct.ProgrammaticName.Replace("ControlType.", "") + " : " + name);
                    }
                    sb.AppendLine("  (" + all.Count + " éléments)");
                }
                catch (Exception ex) { sb.AppendLine("  UIA : " + ex.Message); }
            }
            if (sb.Length == 0) sb.AppendLine("Aucune fenêtre Steam ouverte.");
            return sb.ToString();
        }

        static bool Focused(AutomationElement e)
        {
            try
            {
                AutomationElement f = AutomationElement.FocusedElement;
                if (f == null) return false;
                if (Automation.Compare(f, e)) return true;
                // Chromium expose parfois le champ en 2 nœuds superposés : même type, même rectangle.
                if (f.Current.ControlType != ControlType.Edit || f.Current.IsPassword != e.Current.IsPassword) return false;
                if (!Win.IsSteamProcess(f.Current.ProcessId)) return false;
                System.Windows.Rect a = f.Current.BoundingRectangle, b = e.Current.BoundingRectangle;
                return !a.IsEmpty && !b.IsEmpty && a.IntersectsWith(b);
            }
            catch { return false; }
        }

        // Met la fenêtre Steam devant et clique au milieu du champ. Vrai si Steam est bien au premier plan.
        static bool ClickField(IntPtr h, AutomationElement e)
        {
            Win.Foreground(h);
            Thread.Sleep(250);
            try { e.SetFocus(); } catch { }
            System.Windows.Rect r = e.Current.BoundingRectangle;
            if (r.IsEmpty) return false;
            Win.Click((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
            Thread.Sleep(250);
            if (Win.GetForegroundWindow() == h) return true;
            App.Log("Saisie : la fenêtre de Steam n'est pas au premier plan.");
            return false;
        }

        static string ValueOf(AutomationElement e)
        {
            try
            {
                object p;
                if (e.TryGetCurrentPattern(ValuePattern.Pattern, out p)) return ((ValuePattern)p).Current.Value;
            }
            catch { }
            return null;
        }

        static bool SetValue(AutomationElement e, string value)
        {
            try
            {
                object p;
                if (!e.TryGetCurrentPattern(ValuePattern.Pattern, out p)) return false;
                ((ValuePattern)p).SetValue(value);
                return true;
            }
            catch (Exception ex) { App.Log("Saisie discrète : " + ex.GetType().Name); return false; }
        }

        static bool Invoke(AutomationElement e)
        {
            try
            {
                object p;
                if (!e.TryGetCurrentPattern(InvokePattern.Pattern, out p)) return false;
                ((InvokePattern)p).Invoke();
                return true;
            }
            catch (Exception ex) { App.Log("Clic discret : " + ex.GetType().Name); return false; }
        }

        // Saisie discrète : remplit les champs et clique « Se connecter » par l'accessibilité de Windows,
        // sans toucher à la souris ni au clavier, et sans mettre Steam au premier plan.
        public bool FillSilent(string login, string password)
        {
            if (User == null || Pass == null || SignIn == null) { App.Log("Saisie discrète : champ ou bouton introuvable."); return false; }
            if (!SetValue(User, login)) return false;
            Thread.Sleep(150);
            if (ValueOf(User) != login) { App.Log("Saisie discrète : l'identifiant n'a pas pris."); return false; }
            if (!SetValue(Pass, password)) { SetValue(User, ""); return false; }
            Thread.Sleep(200);
            if (!Invoke(SignIn)) { SetValue(Pass, ""); return false; }
            return true;
        }

        // Saisie au clavier (secours) : identifiant puis mot de passe.
        // Chromium ne dit pas quel champ a le focus : on relit le champ identifiant (pas secret) pour vérifier
        // que l'identifiant y est bien arrivé, puis qu'il n'a pas bougé après la frappe du mot de passe.
        // La frappe s'arrête dès que Steam n'est plus devant.
        public bool Fill(IntPtr h, string login, string password)
        {
            if (User == null) { App.Log("Saisie : champ identifiant introuvable."); return false; }
            if (!ClickField(h, User)) return false;
            Win.Combo(Win.VK_CONTROL, 0x41);
            if (!Win.TypeInto(h, login)) { App.Log("Saisie : Steam n'est plus devant, arrêt."); return false; }
            Thread.Sleep(250);
            string v = ValueOf(User);
            if (v != login) { App.Log("Saisie : l'identifiant n'est pas arrivé dans le bon champ (" + (v == null ? "illisible" : "différent") + ")."); return false; }

            if (!ClickField(h, Pass)) return false;
            if (ValueOf(User) != login) return false;
            Win.Combo(Win.VK_CONTROL, 0x41);
            bool ok = Win.TypeInto(h, password);
            Thread.Sleep(250);
            if (!ok || ValueOf(User) != login || Win.GetForegroundWindow() != h)
            {
                // Le mot de passe est peut-être parti ailleurs : on vide le champ identifiant par sécurité.
                App.Log("Saisie : vérification ratée après le mot de passe, champ identifiant vidé.");
                if (Win.GetForegroundWindow() == h) { Win.Combo(Win.VK_CONTROL, 0x41); Win.Press(0x2E); }
                return false;
            }
            Win.Press(Win.VK_RETURN);
            return true;
        }

        public void ClickAdd(IntPtr h)
        {
            // D'abord sans toucher à rien ; la souris seulement en secours.
            if (Invoke(AddAccount)) return;
            Win.Foreground(h);
            Thread.Sleep(200);
            System.Windows.Rect r = AddAccount.Current.BoundingRectangle;
            if (!r.IsEmpty) Win.Click((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
        }
    }

    // Empêche Steam de passer devant pendant la connexion d'un compte mémorisé : si une fenêtre de Steam
    // prend le premier plan sans que tu aies cliqué dessus, elle est réduite et ta fenêtre revient devant.
    // Si tu cliques toi-même sur Steam, on le laisse.
    // Après la connexion (Reduire), la grande fenêtre de Steam est réduite dans la barre des tâches.
    class FocusGuard
    {
        public volatile bool Stop;
        public volatile bool Paused;     // Steam doit pouvoir passer devant (écran de connexion, saisie, « + »)
        public volatile bool Reduire;    // connecté : réduire la fenêtre principale de Steam dès qu'elle s'ouvre
        readonly IntPtr userWindow;

        public FocusGuard(IntPtr userWindow) { this.userWindow = userWindow; }

        static bool SourisDessus(IntPtr h)
        {
            Win.POINT c; Win.RECT r;
            return Win.GetCursorPos(out c) && Win.GetWindowRect(h, out r)
                && c.X >= r.Left && c.X < r.Right && c.Y >= r.Top && c.Y < r.Bottom;
        }

        // Grandes fenêtres de Steam ouvertes (pas réduites)
        static List<IntPtr> Ouvertes()
        {
            var l = new List<IntPtr>();
            foreach (IntPtr h in Win.SteamWindows())
            {
                Win.RECT r;
                if (Win.IsIconic(h) || !Win.GetWindowRect(h, out r)) continue;
                if (r.Right - r.Left > 400 && r.Bottom - r.Top > 300) l.Add(h);
            }
            return l;
        }

        public void Start(int maxSeconds)
        {
            var t = new Thread(delegate()
            {
                var sw = Stopwatch.StartNew();
                IntPtr last = Win.GetForegroundWindow();
                var reduites = new HashSet<IntPtr>();
                while (!Stop && sw.Elapsed.TotalSeconds < maxSeconds)
                {
                    Thread.Sleep(150);
                    if (Reduire)
                    {
                        // Une fois par fenêtre : si tu la rouvres ensuite, on n'y touche plus.
                        foreach (IntPtr h in Ouvertes())
                        {
                            if (reduites.Contains(h)) continue;
                            reduites.Add(h);
                            bool devant = Win.GetForegroundWindow() == h;
                            if (devant && Win.IdleMs() < 600 && SourisDessus(h)) continue;   // c'est toi qui l'as ouverte
                            Win.ShowWindow(h, devant ? 6 : 7);   // réduite dans la barre des tâches, sans prendre le focus
                            App.Log("Fenêtre de Steam réduite dans la barre des tâches.");
                        }
                    }
                    IntPtr f = Win.GetForegroundWindow();
                    if (f == last) continue;
                    IntPtr before = last;
                    last = f;
                    if (Paused || !Win.IsSteamWindow(f) || Win.IsSteamWindow(before)) continue;
                    // Clic juste avant (moins de 0,6 s) avec la souris sur Steam : c'est toi qui l'as ouvert.
                    // (Si tu tapais ailleurs, la souris n'est pas sur Steam : c'est Steam qui s'impose.)
                    if (Win.IdleMs() < 600 && SourisDessus(f)) continue;
                    Win.ShowWindow(f, 6);   // SW_MINIMIZE : Windows remet devant la fenêtre d'avant
                    Thread.Sleep(100);
                    if (Win.GetForegroundWindow() != before && before != IntPtr.Zero) Win.SetForegroundWindow(before);
                    last = Win.GetForegroundWindow();
                    App.Log("Steam voulait passer devant : réduit.");
                }
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    // Changement de compte complet, sur un fil à part.
    class SwitchJob
    {
        readonly App app;
        readonly Account target;
        readonly LoginHelperForm ui;
        public volatile bool Cancel;
        FocusGuard guard;
        static FocusGuard activeGuard;
        static readonly object runLock = new object();
        bool Stale(string where)
        {
            if (!Cancel && Current) return false;
            App.Log("Changement vers " + target.Login + " abandonné (" + where + ") : un autre a été lancé.");
            return true;
        }

        // Numéro du dernier changement lancé : un ancien changement ne doit plus rien faire à Steam.
        static int lastJob;
        readonly int myJob;
        bool Current { get { return myJob == lastJob; } }

        public SwitchJob(App app, Account target, LoginHelperForm ui)
        {
            this.app = app; this.target = target; this.ui = ui;
            myJob = Interlocked.Increment(ref lastJob);
        }

        public void Start()
        {
            var t = new Thread(Run);
            t.IsBackground = true;
            t.Start();
        }

        void Run()
        {
            try
            {
                App.Log("Changement vers " + target.Login);
                // Steam ne doit pas passer devant ce que tu fais pendant la connexion
                // (Désactivé à la demande : Steam passe devant normalement, rien n'est réduit.)
                // Le changement précédent ne doit plus toucher aux fenêtres de Steam
                FocusGuard old = Interlocked.Exchange(ref activeGuard, null);
                if (old != null) old.Stop = true;
                // Si un changement précédent est encore en train de fermer / relancer Steam, on attend qu'il s'arrête.
                Monitor.Enter(runLock);
                bool remembered;
                try {
                if (Stale("au départ")) return;
                Steam.Shutdown(ui.Status);
                if (Stale("après la fermeture de Steam")) return;
                if (Steam.Running()) { ui.Fail("Steam n'a pas pu être fermé."); return; }

                ui.Status("Retrait des comptes jetables de Steam…");
                var disp = new List<string>();
                foreach (Account a in app.Data.Accounts)
                    if (!a.Principal && !string.Equals(a.Login, target.Login, StringComparison.OrdinalIgnoreCase)) disp.Add(a.Login);
                List<string> removed = Steam.Forget(disp, app.PrincipalLogins(), Steam.NewBackupDir());
                if (removed.Count > 0) App.Log("Retirés de Steam : " + string.Join(", ", removed.ToArray()));

                List<Remembered> mem = Steam.ReadRemembered();
                Remembered me = mem.Find(r => string.Equals(r.Login, target.Login, StringComparison.OrdinalIgnoreCase));
                remembered = me != null;
                string sid = !string.IsNullOrEmpty(target.SteamId) ? target.SteamId : me != null ? me.SteamId : null;
                try
                {
                    if (target.Offline)
                        // Hors ligne dès le démarrage de Steam (réglage du compte), puis confirmé après la connexion.
                        App.Log("Hors ligne au démarrage : " + (sid != null && Steam.SetStartupStatus(sid, 0, Steam.NewBackupDir(), -1) ? "réglé" : "pas encore possible (compte jamais connecté ici)"));
                    else if (sid != null && Steam.SetStartupStatus(sid, 1, Steam.NewBackupDir(), 0))
                        // Case décochée mais compte resté « hors ligne » : on le remet en ligne.
                        App.Log("Compte remis en ligne au démarrage (il était resté hors ligne).");
                }
                catch (Exception ex) { App.Log("Statut au démarrage : " + ex.Message); }
                Steam.SetAutoLogin(target.Login);
                if (Stale("avant le lancement de Steam")) return;
                ui.Status(remembered ? "Lancement de Steam (connexion automatique)…" : "Lancement de Steam…");
                Steam.Start();
                } finally { Monitor.Exit(runLock); }
                Wait(remembered);
            }
            catch (Exception ex)
            {
                App.Log("Erreur changement : " + ex);
                ui.Fail(ex.Message);
            }
            finally
            {
                // La fenêtre principale de Steam peut encore s'ouvrir juste après la connexion
                FocusGuard g = guard;
                if (g != null) new Thread(delegate() { Thread.Sleep(20000); g.Stop = true; }) { IsBackground = true }.Start();
            }
        }

        // Statut « Hors ligne » (déconnecté du chat et des amis) par le lien de Steam. Envoyé 2 fois :
        // juste après la connexion, la liste d'amis n'est pas toujours prête.
        void Offline(int account)
        {
            foreach (int wait in new[] { 4000, 15000 })
            {
                Thread.Sleep(wait);
                // Seulement si c'est toujours ce compte-là qui est connecté (pas un compte choisi entre-temps)
                if (!Current || !Steam.Running() || Steam.ActiveUser() != account) { App.Log("Statut hors ligne : annulé (autre compte ou Steam fermé)."); return; }
                try { Process.Start("steam://friends/status/offline"); App.Log("Statut : hors ligne demandé."); }
                catch (Exception ex) { App.Log("Statut hors ligne : " + ex.Message); }
            }
        }

        bool FillKeyboard(LoginScreen ls, IntPtr h)
        {
            bool was = guard != null && guard.Paused;
            if (guard != null) guard.Paused = true;
            try { return ls.Fill(h, target.Login, target.Password); }
            finally { if (guard != null) guard.Paused = was; }
        }

        void Wait(bool remembered)
        {
            var sw = Stopwatch.StartNew();
            bool typed = false, sawField = false, manual = false, errorShown = false, guardShown = false;
            int checks = 0;
            DateTime lastAdd = DateTime.MinValue;
            bool seenAdd = false;
            var seen = new Dictionary<IntPtr, int>();
            while (!Cancel && Current && sw.Elapsed.TotalMinutes < 15)
            {
                // Tant que l'écran de connexion n'est pas rempli, on regarde Steam souvent (0,1 s)
                Thread.Sleep(typed ? 250 : 100);
                int au = Steam.ActiveUser();
                if (au != 0 && Steam.Running())
                {
                    App.Log(string.Format("Connecté ({0}) après {1:0.0} s", target.Login, sw.Elapsed.TotalSeconds));
                    ui.Success(Steam.SteamId64(au));
                    if (guard != null) { guard.Paused = false; guard.Reduire = true; }
                    if (target.Offline) Offline(au);
                    return;
                }
                if (sw.Elapsed.TotalSeconds > 90 && !Steam.Running()) { ui.Fail("Steam s'est fermé."); return; }
                if (typed)
                {
                    if (++checks % 5 != 0) continue;
                    foreach (IntPtr h in Win.SteamWindows())
                    {
                        LoginScreen s = LoginScreen.Inspect(h);
                        if (s.Error && !errorShown) { errorShown = true; ui.Manual("Steam refuse l'identifiant ou le mot de passe. Vérifie-les (clic droit sur la tuile → Modifier) ou tape-les dans Steam."); }
                        else if (s.Guard && !guardShown) { guardShown = true; ui.Guard(); if (guard != null) guard.Stop = true; }
                    }
                    continue;
                }

                foreach (IntPtr h in Win.SteamWindows())
                {
                    LoginScreen ls = LoginScreen.Inspect(h);
                    int before;
                    // Diagnostic : chaque nouvelle fenêtre de Steam, et le moment où son contenu devient lisible
                    if (!seen.TryGetValue(h, out before) || (before < 15 && ls.Count >= 15))
                    {
                        Win.RECT wr; Win.GetWindowRect(h, out wr);
                        App.Log(string.Format("Minutage : fenêtre « {0} » {1}x{2}, {3} éléments, après {4:0.0} s", Win.Text(h), wr.Right - wr.Left, wr.Bottom - wr.Top, ls.Count, sw.Elapsed.TotalSeconds));
                    }
                    seen[h] = ls.Count;
                    if (ls.AddAccount != null && !seenAdd) { seenAdd = true; App.Log(string.Format("Minutage : bouton « + » vu après {0:0.0} s", sw.Elapsed.TotalSeconds)); }
                    // Steam demande une connexion (écran de connexion ou bouton « + ») : il doit pouvoir passer devant.
                    if ((ls.Pass != null || ls.AddAccount != null) && guard != null) guard.Paused = true;
                    if (ls.Pass != null)
                    {
                        sawField = true;
                        typed = true;
                        App.Log(string.Format("Minutage : champs de connexion vus après {0:0.0} s", sw.Elapsed.TotalSeconds));
                        if (!app.Data.AutoType || string.IsNullOrEmpty(target.Password))
                        {
                            ui.Manual("Steam demande le mot de passe : utilise les boutons Copier ci-dessous.");
                            break;
                        }
                        ui.Status("Saisie de l'identifiant et du mot de passe…");
                        Thread.Sleep(250);
                        bool silent = ls.FillSilent(target.Login, target.Password);
                        if (!silent)
                        {
                            // Le champ vient d'apparaître et n'est pas toujours prêt : un 2e essai après une demi-seconde
                            Thread.Sleep(500);
                            LoginScreen again = LoginScreen.Inspect(h);
                            if (again.Pass != null) { ls = again; silent = ls.FillSilent(target.Login, target.Password); }
                        }
                        if (silent)
                        {
                            App.Log("Saisie discrète OK pour " + target.Login);
                            ui.Status("Identifiants envoyés (tu peux faire autre chose). Si Steam demande un code Steam Guard, entre-le dans Steam.");
                        }
                        else if (Win.GetForegroundWindow() != h && Win.IdleMs() < 3000)
                        {
                            // Tu es en train de faire autre chose : pas de frappe au clavier (elle irait chez toi).
                            App.Log("Saisie discrète impossible et utilisateur actif : pas de frappe clavier.");
                            ui.Manual("Steam attend l'identifiant et le mot de passe : ouvre Steam et utilise les boutons Copier ci-dessous.");
                        }
                        else if (FillKeyboard(ls, h))
                        {
                            App.Log("Saisie auto OK pour " + target.Login);
                            ui.Status("Identifiants envoyés. Si Steam demande un code Steam Guard, entre-le dans Steam.");
                        }
                        else
                        {
                            App.Log("Saisie auto refusée (focus incertain) pour " + target.Login);
                            ui.Manual("Saisie auto impossible : clique dans le champ de Steam puis utilise les boutons Copier.");
                        }
                        break;
                    }
                    if (ls.AddAccount != null && (DateTime.Now - lastAdd).TotalSeconds > 2)
                    {
                        lastAdd = DateTime.Now;
                        ui.Status("Ouverture de « Ajouter un compte » dans Steam…");
                        try { ls.ClickAdd(h); } catch (Exception ex) { App.Log("Clic Ajouter un compte : " + ex.Message); }
                        break;
                    }
                }

                if (!sawField && !manual && !remembered && sw.Elapsed.TotalSeconds > 40)
                {
                    manual = true;
                    ui.Manual("Je ne trouve pas les champs de Steam : connecte-toi avec les boutons Copier ci-dessous.");
                }
            }
            if (!Cancel && Current) ui.Fail("Pas de connexion détectée.");
        }
    }
}
