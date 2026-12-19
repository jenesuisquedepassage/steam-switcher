using System;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Steam Switcher")]
[assembly: AssemblyProduct("Steam Switcher")]
[assembly: AssemblyVersion(SteamSwitcher.App.Version + ".0")]
[assembly: AssemblyFileVersion(SteamSwitcher.App.Version + ".0")]

namespace SteamSwitcher
{
    // Regarde sur GitHub si une version plus récente existe (dernière Release publiée).
    // Rien n'est envoyé : simple lecture de la page publique des versions.
    static class Updates
    {
        public const string ReleasesUrl = "https://github.com/jenesuisquedepassage/steam-switcher/releases/latest";
        const string ApiUrl = "https://api.github.com/repos/jenesuisquedepassage/steam-switcher/releases/latest";

        public static void Check(Control ui, Action<string> onNewer)
        {
            var t = new Thread(delegate()
            {
                try
                {
                    string json;
                    using (var wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "SteamSwitcher";
                        wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                        wc.Encoding = System.Text.Encoding.UTF8;
                        json = wc.DownloadString(ApiUrl);
                    }
                    var d = new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string, object>>(json);
                    object tag;
                    if (d == null || !d.TryGetValue("tag_name", out tag) || tag == null) return;
                    string latest = tag.ToString().Trim().TrimStart('v', 'V');
                    if (!IsNewer(latest, App.Version)) return;
                    App.Log("Nouvelle version disponible : " + latest);
                    if (ui.IsHandleCreated && !ui.IsDisposed) ui.BeginInvoke(onNewer, latest);
                }
                catch (Exception ex) { App.Log("Vérification des mises à jour : " + ex.Message); }
            });
            t.IsBackground = true;
            // Attendre que la fenêtre existe avant de répondre
            if (!ui.IsHandleCreated) ui.HandleCreated += delegate { t.Start(); };
            else t.Start();
        }

        public static bool IsNewer(string a, string b)
        {
            Version va, vb;
            return System.Version.TryParse(a, out va) && System.Version.TryParse(b, out vb) && va > vb;
        }
    }
}
