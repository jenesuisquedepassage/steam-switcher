using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace SteamSwitcher
{
    class Remembered
    {
        public string SteamId, Login, Persona;
    }

    static class Steam
    {
        const string RegKey = @"Software\Valve\Steam";

        public static string Dir
        {
            get
            {
                string p = null;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey)) if (k != null) p = k.GetValue("SteamPath") as string;
                if (string.IsNullOrEmpty(p)) p = @"C:\Program Files (x86)\Steam";
                return Path.GetFullPath(p.Replace('/', '\\'));
            }
        }

        public static string Exe { get { return Path.Combine(Dir, "steam.exe"); } }
        // Pour les tests : travailler sur des copies des fichiers, sans toucher au registre.
        public static string TestDir;

        public static string LoginUsersPath { get { return TestDir != null ? Path.Combine(TestDir, "loginusers.vdf") : Path.Combine(Dir, @"config\loginusers.vdf"); } }
        public static string ConfigPath { get { return TestDir != null ? Path.Combine(TestDir, "config.vdf") : Path.Combine(Dir, @"config\config.vdf"); } }
        public static string LocalPath { get { return TestDir != null ? Path.Combine(TestDir, "local.vdf") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Steam\local.vdf"); } }

        public static string AvatarPath(string steamId)
        {
            return string.IsNullOrEmpty(steamId) ? null : Path.Combine(Dir, @"config\avatarcache\" + steamId + ".png");
        }

        public static List<Remembered> ReadRemembered()
        {
            var l = new List<Remembered>();
            try
            {
                if (!File.Exists(LoginUsersPath)) return l;
                VNode users = Vdf.Parse(File.ReadAllText(LoginUsersPath, Encoding.UTF8)).Get("users");
                if (users == null || users.Children == null) return l;
                foreach (VNode u in users.Children)
                {
                    if (u.Children == null) continue;
                    var r = new Remembered();
                    r.SteamId = u.Key; r.Login = u.Str("AccountName"); r.Persona = u.Str("PersonaName");
                    if (!string.IsNullOrEmpty(r.Login)) l.Add(r);
                }
            }
            catch (Exception ex) { App.Log("loginusers.vdf illisible : " + ex.Message); }
            return l;
        }

        public static bool Running()
        {
            return Process.GetProcessesByName("steam").Length > 0;
        }

        static bool AnyLeft()
        {
            return Process.GetProcessesByName("steam").Length > 0 || Process.GetProcessesByName("steamwebhelper").Length > 0;
        }

        public static int RunningAppId()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey))
            {
                object v = k == null ? null : k.GetValue("RunningAppID");
                return v is int ? (int)v : 0;
            }
        }

        // Compte connecté (SteamID32), 0 si personne. Valeur fiable seulement si Steam tourne.
        public static int ActiveUser()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey + @"\ActiveProcess"))
            {
                object v = k == null ? null : k.GetValue("ActiveUser");
                return v is int ? (int)v : 0;
            }
        }

        public static string SteamId64(int accountId)
        {
            return (76561197960265728UL + (uint)accountId).ToString();
        }

        // Statut du chat au démarrage de Steam (0 = hors ligne, 1 = en ligne, 7 = invisible), écrit dans
        // userdata\<id>\config\localconfig.vdf (clé FriendStoreLocalPrefs_<id>). Steam doit être fermé.
        // Faux si le compte n'a pas encore ces réglages (jamais connecté sur ce PC).
        // onlyIf >= 0 : ne change que si le statut actuel vaut onlyIf.
        public static bool SetStartupStatus(string steamId64, int state, string backupDir, int onlyIf)
        {
            ulong id64;
            if (!ulong.TryParse(steamId64, out id64) || id64 < 76561197960265728UL) return false;
            string acc = (id64 - 76561197960265728UL).ToString();
            string path = Path.Combine(Dir, "userdata", acc, "config", "localconfig.vdf");
            if (!File.Exists(path)) return false;
            string text = File.ReadAllText(path, Encoding.UTF8);
            var re = new System.Text.RegularExpressions.Regex("(\"FriendStoreLocalPrefs_" + acc + "\"\\s+\"[^\\r\\n]*?\\\\\"ePersonaState\\\\\":)(\\d+)");
            System.Text.RegularExpressions.Match m = re.Match(text);
            if (!m.Success) return false;
            if (onlyIf >= 0 && m.Groups[2].Value != onlyIf.ToString()) return false;
            if (m.Groups[2].Value == state.ToString()) return onlyIf < 0;
            if (backupDir != null)
            {
                Directory.CreateDirectory(backupDir);
                File.Copy(path, Path.Combine(backupDir, "localconfig_" + acc + ".vdf"), true);
            }
            text = text.Substring(0, m.Groups[2].Index) + state + text.Substring(m.Groups[2].Index + m.Groups[2].Length);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }

        public static void Shutdown(Action<string> status)
        {
            if (!AnyLeft()) return;
            status("Fermeture de Steam…");
            if (Running())
            {
                try { Process.Start(Exe, "-shutdown"); } catch (Exception ex) { App.Log("steam -shutdown : " + ex.Message); }
            }
            var sw = Stopwatch.StartNew();
            while (AnyLeft() && sw.Elapsed.TotalSeconds < 30) Thread.Sleep(150);
            if (AnyLeft())
            {
                status("Steam ne se ferme pas, on le force…");
                foreach (string n in new[] { "steam", "steamwebhelper" })
                    foreach (Process p in Process.GetProcessesByName(n))
                        try { p.Kill(); } catch { }
                sw.Restart();
                while (AnyLeft() && sw.Elapsed.TotalSeconds < 10) Thread.Sleep(300);
            }
            Thread.Sleep(300);
        }

        public static string Crc32Hex(string s)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte b in Encoding.UTF8.GetBytes(s))
            {
                c ^= b;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
            }
            return (~c).ToString("x");
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // Retire des comptes de Steam (liste des comptes mémorisés + jeton de connexion).
        // Steam doit être fermé. Les comptes protégés (principaux) ne sont JAMAIS retirés.
        public static List<string> Forget(List<string> logins, List<string> protectedLogins, string backupDir)
        {
            var todo = new List<string>();
            foreach (string l in logins)
            {
                bool prot = false;
                foreach (string p in protectedLogins) if (Same(p, l)) prot = true;
                if (!prot && !string.IsNullOrEmpty(l)) todo.Add(l);
            }
            var removed = new List<string>();
            if (todo.Count == 0) return removed;

            Vdf.Edit(LoginUsersPath, delegate(VNode root)
            {
                VNode users = root.Get("users");
                if (users == null || users.Children == null) return false;
                foreach (VNode u in users.Children)
                    if (u.Children != null && todo.Exists(l => Same(l, u.Str("AccountName")))) removed.Add(u.Str("AccountName"));
                return users.Children.RemoveAll(u => u.Children != null && todo.Exists(l => Same(l, u.Str("AccountName")))) > 0;
            }, backupDir);

            Vdf.Edit(ConfigPath, delegate(VNode root)
            {
                VNode acc = root.Path("InstallConfigStore", "Software", "Valve", "Steam", "Accounts");
                if (acc == null || acc.Children == null) return false;
                return acc.Children.RemoveAll(c => todo.Exists(l => Same(l, c.Key))) > 0;
            }, backupDir);

            Vdf.Edit(LocalPath, delegate(VNode root)
            {
                VNode cc = root.Path("MachineUserConfigStore", "Software", "Valve", "Steam", "ConnectCache");
                if (cc == null || cc.Children == null) return false;
                var keys = new List<string>();
                foreach (string l in todo) { keys.Add(Crc32Hex(l) + "1"); keys.Add(Crc32Hex(l.ToLowerInvariant()) + "1"); }
                return cc.Children.RemoveAll(c => keys.Exists(k => Same(k, c.Key))) > 0;
            }, backupDir);

            if (TestDir != null) return removed;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                string cur = k.GetValue("AutoLoginUser") as string;
                if (todo.Exists(l => Same(l, cur))) k.SetValue("AutoLoginUser", "", RegistryValueKind.String);
            }
            return removed;
        }

        // Prépare la connexion automatique au compte voulu (Steam fermé).
        public static void SetAutoLogin(string login)
        {
            Vdf.Edit(LoginUsersPath, delegate(VNode root)
            {
                VNode users = root.Get("users");
                if (users == null || users.Children == null) return false;
                foreach (VNode u in users.Children)
                {
                    if (u.Children == null) continue;
                    bool me = Same(u.Str("AccountName"), login);
                    u.Set("AutoLogin", me ? "1" : "0");
                    if (u.Get("MostRecent") != null) u.Set("MostRecent", me ? "1" : "0");
                    if (me)
                    {
                        u.Set("RememberPassword", "1");
                        if (u.Get("AllowAutoLogin") != null) u.Set("AllowAutoLogin", "1");
                        u.Set("timestamp", ((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds).ToString());
                    }
                }
                return true;
            }, null);
            if (TestDir != null) return;
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                k.SetValue("AutoLoginUser", login, RegistryValueKind.String);
                k.SetValue("RememberPassword", 1, RegistryValueKind.DWord);
            }
            // Valeur périmée laissée par la dernière session : remise à zéro pour détecter la vraie connexion.
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey + @"\ActiveProcess"))
                k.SetValue("ActiveUser", 0, RegistryValueKind.DWord);
        }

        // silent : Steam démarre dans la zone de notification, sans ouvrir sa fenêtre principale.
        public static void Start(bool silent = false)
        {
            var psi = new ProcessStartInfo(Exe);
            if (silent) psi.Arguments = "-silent";
            psi.WorkingDirectory = Dir;
            psi.UseShellExecute = true;
            Process.Start(psi);
        }

        public static string NewBackupDir()
        {
            string d = Path.Combine(App.BackupRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
            try
            {
                if (Directory.Exists(App.BackupRoot))
                {
                    var all = new List<string>(Directory.GetDirectories(App.BackupRoot));
                    all.Sort();
                    while (all.Count > 15) { Directory.Delete(all[0], true); all.RemoveAt(0); }
                }
            }
            catch { }
            return d;
        }
    }
}
