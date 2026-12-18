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
        static readonly string[] ErrorWords = { "vérifier votre nom de compte", "check your account name", "mot de passe incorrect", "incorrect password", "trop de tentatives", "too many" };
        static readonly string[] GuardWords = { "steam guard", "code envoyé", "code sent", "saisissez le code", "enter the code", "approuver", "approve" };

        static readonly string[] AddNames = { "ajouter un compte", "add account", "add an account", "ajouter un autre compte" };

        public static LoginScreen Inspect(IntPtr h)
        {
            var ls = new LoginScreen();
            try
            {
                AutomationElement root = AutomationElement.FromHandle(h);
                AutomationElementCollection all = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
                var before = new List<AutomationElement>();
                foreach (AutomationElement e in all)
                {
                    ControlType ct = e.Current.ControlType;
                    if (ct == ControlType.Edit)
                    {
                        if (e.Current.IsPassword)
                        {
                            if (ls.Pass != null) continue;
                            ls.Pass = e;
                            // Champ identifiant = dernier champ avant le mot de passe qui a le même gabarit que lui
                            // (Chromium expose aussi des petits nœuds « Edit » pour les libellés).
                            System.Windows.Rect p = e.Current.BoundingRectangle;
                            for (int i = before.Count - 1; i >= 0 && ls.User == null; i--)
                            {
                                System.Windows.Rect r = before[i].Current.BoundingRectangle;
                                if (!r.IsEmpty && Math.Abs(r.Height - p.Height) < 6 && Math.Abs(r.Width - p.Width) < 12 && r.Bottom <= p.Top + 2) ls.User = before[i];
                            }
                        }
                        else if (ls.Pass == null) before.Add(e);
                    }
                    else
                    {
                        string name = (e.Current.Name ?? "").Trim().ToLowerInvariant();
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

    // Changement de compte complet, sur un fil à part.
    class SwitchJob
    {
        readonly App app;
        readonly Account target;
        readonly LoginHelperForm ui;
        public volatile bool Cancel;

        public SwitchJob(App app, Account target, LoginHelperForm ui)
        {
            this.app = app; this.target = target; this.ui = ui;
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
                Steam.Shutdown(ui.Status);
                if (Steam.Running()) { ui.Fail("Steam n'a pas pu être fermé."); return; }

                ui.Status("Retrait des comptes jetables de Steam…");
                var disp = new List<string>();
                foreach (Account a in app.Data.Accounts)
                    if (!a.Principal && !string.Equals(a.Login, target.Login, StringComparison.OrdinalIgnoreCase)) disp.Add(a.Login);
                List<string> removed = Steam.Forget(disp, app.PrincipalLogins(), Steam.NewBackupDir());
                if (removed.Count > 0) App.Log("Retirés de Steam : " + string.Join(", ", removed.ToArray()));

                bool remembered = Steam.ReadRemembered().Exists(r => string.Equals(r.Login, target.Login, StringComparison.OrdinalIgnoreCase));
                Steam.SetAutoLogin(target.Login);
                ui.Status(remembered ? "Lancement de Steam (connexion automatique)…" : "Lancement de Steam…");
                Steam.Start();
                Wait(remembered);
            }
            catch (Exception ex)
            {
                App.Log("Erreur changement : " + ex);
                ui.Fail(ex.Message);
            }
        }

        // Statut « invisible » (hors ligne pour les amis) par le lien de Steam. Envoyé 2 fois :
        // juste après la connexion, la liste d'amis n'est pas toujours prête.
        static void Invisible()
        {
            foreach (int wait in new[] { 6000, 20000 })
            {
                Thread.Sleep(wait);
                if (!Steam.Running()) return;
                try { Process.Start("steam://friends/status/invisible"); App.Log("Statut : invisible demandé."); }
                catch (Exception ex) { App.Log("Statut invisible : " + ex.Message); }
            }
        }

        void Wait(bool remembered)
        {
            var sw = Stopwatch.StartNew();
            bool typed = false, sawField = false, manual = false, errorShown = false, guardShown = false;
            int checks = 0;
            DateTime lastAdd = DateTime.MinValue;
            while (!Cancel && sw.Elapsed.TotalMinutes < 15)
            {
                Thread.Sleep(700);
                int au = Steam.ActiveUser();
                if (au != 0 && Steam.Running())
                {
                    ui.Success(Steam.SteamId64(au));
                    if (target.Offline) Invisible();
                    return;
                }
                if (sw.Elapsed.TotalSeconds > 90 && !Steam.Running()) { ui.Fail("Steam s'est fermé."); return; }
                if (typed)
                {
                    if (++checks % 4 != 0) continue;
                    foreach (IntPtr h in Win.SteamWindows())
                    {
                        LoginScreen s = LoginScreen.Inspect(h);
                        if (s.Error && !errorShown) { errorShown = true; ui.Manual("Steam refuse l'identifiant ou le mot de passe. Vérifie-les (clic droit sur la tuile → Modifier) ou tape-les dans Steam."); }
                        else if (s.Guard && !guardShown) { guardShown = true; ui.Guard(); }
                    }
                    continue;
                }

                foreach (IntPtr h in Win.SteamWindows())
                {
                    LoginScreen ls = LoginScreen.Inspect(h);
                    if (ls.Pass != null)
                    {
                        sawField = true;
                        typed = true;
                        if (!app.Data.AutoType || string.IsNullOrEmpty(target.Password))
                        {
                            ui.Manual("Steam demande le mot de passe : utilise les boutons Copier ci-dessous.");
                            break;
                        }
                        ui.Status("Saisie de l'identifiant et du mot de passe…");
                        Thread.Sleep(600);
                        if (ls.FillSilent(target.Login, target.Password))
                        {
                            App.Log("Saisie discrète OK pour " + target.Login);
                            ui.Status("Identifiants envoyés (tu peux faire autre chose). Si Steam demande un code Steam Guard, entre-le dans Steam.");
                        }
                        else if (ls.Fill(h, target.Login, target.Password))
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
                    if (ls.AddAccount != null && (DateTime.Now - lastAdd).TotalSeconds > 8)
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
            if (!Cancel) ui.Fail("Pas de connexion détectée.");
        }
    }
}
