using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace SteamSwitcher
{
    public class GameEntry
    {
        public string Name { get; set; }
        public int AppId { get; set; }
        public string Image { get; set; }   // octets de l'image en base64
        public string Wide { get; set; }
        public int Status { get; set; }     // 0 = pas commencé (pas de barre), 1 = en cours (orange), 2 = terminé (vert)
        public bool Favorite { get; set; }  // cœur : en tête de la bibliothèque
        public string Cover { get; set; }   // jaquette verticale (bibliothèque)    // version horizontale pour les tuiles (si Image n'est pas en paysage)
    }

    public class Account
    {
        public string Id { get; set; }
        public string Login { get; set; }
        public string Password { get; set; }
        public string Email { get; set; }
        public string EmailPassword { get; set; }
        public string SteamId { get; set; }
        public string Persona { get; set; }
        public string Note { get; set; }
        // Commande (site où récupérer le code Steam Guard) : lien, e-mail et mot de passe du site
        public string OrderUrl { get; set; }
        public string OrderEmail { get; set; }
        public string OrderPassword { get; set; }
        public bool HasOrder() { return !string.IsNullOrEmpty(OrderUrl) || !string.IsNullOrEmpty(OrderEmail) || !string.IsNullOrEmpty(OrderPassword); }
        public bool Principal { get; set; }
        public bool Offline { get; set; }   // se mettre invisible pour les amis à la connexion de ce compte
        public long Added { get; set; }
        public List<GameEntry> Games { get; set; }
    }

    public class VaultData
    {
        public int Version { get; set; }
        public bool AutoType { get; set; }
        public bool Offline { get; set; }      // ancien réglage global (plus utilisé : c'est par compte)
        public List<Account> Accounts { get; set; }
        // Dates en ticks UTC (0 = jamais)
        public long Created { get; set; }
        public long LastChange { get; set; }
        public long LastExport { get; set; }
        public long LastReminder { get; set; }
        public string ExportFolder { get; set; }
    }

    // État de l'appli : données déchiffrées + clé en mémoire.
    class App
    {
        // Le coffre vit dans Documents\SteamSwitcher\Ne pas supprimer.
        // Ce qui est propre à ce PC (déverrouillage auto, journal, copies des fichiers Steam) va dans %LOCALAPPDATA%.
        static readonly string Forced = Environment.GetEnvironmentVariable("STEAMSWITCHER_DIR");
        static readonly string OldDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SteamSwitcher");
        static readonly string ExeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static readonly string Dir = Forced ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"SteamSwitcher\Ne pas supprimer");
        public static readonly string LocalDir = Forced ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SteamSwitcher");
        public const string VaultName = "coffre-steamswitcher.ssv";
        public const string Version = "1.2.0";   // à changer à chaque nouvelle version (comparé aux Releases GitHub)
        public static readonly string VaultPath = Path.Combine(Dir, VaultName);
        public static readonly string BakPath = Path.Combine(LocalDir, VaultName + ".bak");
        public static readonly string DpapiPath = Path.Combine(LocalDir, "cle-auto.dpapi");
        public static readonly string LogPath = Path.Combine(LocalDir, "journal.txt");
        public static readonly string BackupRoot = Path.Combine(LocalDir, "sauvegardes-steam");

        static bool Writable(string dir)
        {
            try
            {
                string t = Path.Combine(dir, ".ssw_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(t, "");
                File.Delete(t);
                return true;
            }
            catch { return false; }
        }

        // Anciennes versions : coffre à côté de l'exe, ou tout dans %APPDATA%\SteamSwitcher. On déplace.
        public static void Migrate()
        {
            if (Forced == null)
                try
                {
                    foreach (string n in new[] { VaultName, "coffre.ssv" })
                    {
                        string o = Path.Combine(ExeDir, n);
                        if (!File.Exists(o) || File.Exists(VaultPath)) continue;
                        Directory.CreateDirectory(Dir);
                        File.Copy(o, VaultPath);
                        if (new FileInfo(VaultPath).Length != new FileInfo(o).Length) throw new IOException("copie incomplète");
                        File.Delete(o);
                        Log("Coffre déplacé dans " + VaultPath);
                    }
                }
                catch (Exception ex) { Log("Déplacement du coffre vers Documents raté : " + ex.Message); }
            // Ancien nom du coffre à côté de l'exe : coffre.ssv -> coffre-steamswitcher.ssv
            try
            {
                string oldName = Path.Combine(Dir, "coffre.ssv");
                if (File.Exists(oldName) && !File.Exists(VaultPath)) { File.Move(oldName, VaultPath); Log("Coffre renommé en " + VaultName); }
                string oldBak = Path.Combine(LocalDir, "coffre.ssv.bak");
                if (File.Exists(oldBak) && !File.Exists(BakPath)) File.Move(oldBak, BakPath);
            }
            catch (Exception ex) { Log("Renommage du coffre raté : " + ex.Message); }
            if (Forced != null || string.Equals(Dir, OldDir, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                string oldVault = Path.Combine(OldDir, "coffre.ssv");
                if (!File.Exists(oldVault)) return;
                Directory.CreateDirectory(LocalDir);
                Directory.CreateDirectory(Dir);
                if (!File.Exists(VaultPath)) File.Copy(oldVault, VaultPath);
                foreach (string n in new[] { "cle-auto.dpapi", "journal.txt", "coffre.ssv.bak" })
                {
                    string o = Path.Combine(OldDir, n), d = Path.Combine(LocalDir, n);
                    if (File.Exists(o) && !File.Exists(d)) File.Move(o, d);
                }
                if (Directory.Exists(Path.Combine(OldDir, "sauvegardes-steam")) && !Directory.Exists(BackupRoot))
                    Directory.Move(Path.Combine(OldDir, "sauvegardes-steam"), BackupRoot);
                File.Move(oldVault, Path.Combine(LocalDir, "coffre-ancien-emplacement.ssv"));
                try { Directory.Delete(OldDir, true); } catch { }
                Log("Coffre déplacé : " + VaultPath);
            }
            catch (Exception ex) { Log("Déplacement du coffre raté : " + ex.Message); }
        }
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SteamSwitcher-cle-auto-v1");

        public VaultData Data;
        public byte[] Key;
        public byte[] Salt;
        public int Iter;

        public static JavaScriptSerializer Json()
        {
            var j = new JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            return j;
        }

        public static VaultData Decode(byte[] plain)
        {
            VaultData d = Json().Deserialize<VaultData>(Encoding.UTF8.GetString(plain));
            if (d == null) d = new VaultData();
            if (d.Accounts == null) d.Accounts = new List<Account>();
            foreach (Account a in d.Accounts)
            {
                if (a.Games == null) a.Games = new List<GameEntry>();
                if (string.IsNullOrEmpty(a.Id)) a.Id = Guid.NewGuid().ToString("N");
            }
            return d;
        }

        public byte[] Seal()
        {
            byte[] plain = Encoding.UTF8.GetBytes(Json().Serialize(Data));
            return Coffre.Seal(plain, Key, Salt, Iter);
        }

        public static long Now() { return DateTime.UtcNow.Ticks; }

        // change = vraie modification de l'utilisateur (compte, jeu, mot de passe) : compte pour le rappel de sauvegarde.
        public void Save() { Save(true); }

        public void Save(bool change)
        {
            if (change) Data.LastChange = Now();
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(LocalDir);
            byte[] f = Seal();
            string tmp = VaultPath + ".tmp";
            File.WriteAllBytes(tmp, f);
            if (File.Exists(VaultPath)) File.Copy(VaultPath, BakPath, true);
            File.Copy(tmp, VaultPath, true);
            File.Delete(tmp);
            if (File.Exists(DpapiPath)) SaveDpapi();
        }

        // Déverrouillage auto : la clé dérivée, protégée par Windows (DPAPI, ce compte Windows sur ce PC).
        public void SaveDpapi()
        {
            byte[] blob = new byte[4 + 16 + 32];
            Buffer.BlockCopy(BitConverter.GetBytes(Iter), 0, blob, 0, 4);
            Buffer.BlockCopy(Salt, 0, blob, 4, 16);
            Buffer.BlockCopy(Key, 0, blob, 20, 32);
            File.WriteAllBytes(DpapiPath, ProtectedData.Protect(blob, Entropy, DataProtectionScope.CurrentUser));
        }

        public static bool TryDpapi(byte[] vaultFile, out App app)
        {
            app = null;
            try
            {
                if (!File.Exists(DpapiPath)) return false;
                byte[] blob = ProtectedData.Unprotect(File.ReadAllBytes(DpapiPath), Entropy, DataProtectionScope.CurrentUser);
                var a = new App();
                a.Iter = BitConverter.ToInt32(blob, 0);
                a.Salt = new byte[16]; Buffer.BlockCopy(blob, 4, a.Salt, 0, 16);
                a.Key = new byte[32]; Buffer.BlockCopy(blob, 20, a.Key, 0, 32);
                a.Data = Decode(Coffre.Open(vaultFile, a.Key));
                app = a;
                return true;
            }
            catch (Exception ex) { Log("Déverrouillage auto impossible : " + ex.Message); return false; }
        }

        public static App OpenWithPassword(byte[] vaultFile, string password)
        {
            byte[] salt; int iter;
            if (!Coffre.ReadHeader(vaultFile, out salt, out iter)) throw new InvalidDataException("Ce fichier n'est pas un coffre Steam Switcher.");
            var a = new App();
            a.Salt = salt; a.Iter = iter;
            a.Key = Coffre.DeriveKey(password, salt, iter);
            a.Data = Decode(Coffre.Open(vaultFile, a.Key));
            return a;
        }

        public static App Create(string password)
        {
            var a = new App();
            a.Salt = Coffre.NewSalt();
            a.Iter = Coffre.Iterations;
            a.Key = Coffre.DeriveKey(password, a.Salt, a.Iter);
            a.Data = new VaultData();
            a.Data.Version = 1;
            a.Data.AutoType = true; a.Data.Created = Now();
            a.Data.Accounts = new List<Account>();
            return a;
        }

        public void ChangePassword(string password)
        {
            Salt = Coffre.NewSalt();
            Iter = Coffre.Iterations;
            Key = Coffre.DeriveKey(password, Salt, Iter);
            Save();
        }

        public Account FindByLogin(string login)
        {
            foreach (Account a in Data.Accounts)
                if (string.Equals(a.Login, login, StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }

        public List<string> PrincipalLogins()
        {
            var l = new List<string>();
            foreach (Account a in Data.Accounts) if (a.Principal) l.Add(a.Login);
            return l;
        }

        static readonly object logLock = new object();
        public static void Log(string s)
        {
            try
            {
                lock (logLock)
                {
                    Directory.CreateDirectory(LocalDir);
                    if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 512 * 1024) File.Delete(LogPath);
                    File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }
    }
}
