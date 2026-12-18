using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SteamSwitcher
{
    // Fichiers texte "KeyValues" de Steam (.vdf). Les chaînes sont gardées brutes (échappements intacts)
    // pour que la réécriture d'un fichier ne change rien d'autre que ce qu'on modifie.
    class VNode
    {
        public string Key;
        public string Value;
        public List<VNode> Children;

        public VNode Get(string key)
        {
            if (Children == null) return null;
            foreach (VNode c in Children)
                if (string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        public VNode Path(params string[] keys)
        {
            VNode n = this;
            foreach (string k in keys) { if (n == null) return null; n = n.Get(k); }
            return n;
        }

        public string Str(string key)
        {
            VNode c = Get(key);
            return c == null ? null : c.Value;
        }

        public void Set(string key, string value)
        {
            VNode c = Get(key);
            if (c == null) { c = new VNode(); c.Key = key; Children.Add(c); }
            c.Value = value;
        }
    }

    static class Vdf
    {
        // Jetons : "q:" + texte d'une chaîne, "{" ou "}".
        public static List<string> Tokens(string s)
        {
            var t = new List<string>();
            int i = 0, n = s.Length;
            while (i < n)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || c == '﻿') { i++; continue; }
                if (c == '/' && i + 1 < n && s[i + 1] == '/') { while (i < n && s[i] != '\n') i++; continue; }
                if (c == '{' || c == '}') { t.Add(c.ToString()); i++; continue; }
                if (c == '"')
                {
                    var sb = new StringBuilder();
                    i++;
                    while (i < n && s[i] != '"')
                    {
                        if (s[i] == '\\' && i + 1 < n) { sb.Append(s[i]).Append(s[i + 1]); i += 2; continue; }
                        sb.Append(s[i]); i++;
                    }
                    i++;
                    t.Add("q:" + sb);
                    continue;
                }
                var u = new StringBuilder();
                while (i < n && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}' && s[i] != '"') { u.Append(s[i]); i++; }
                if (u.Length > 0 && u[0] == '[') throw new InvalidDataException("Condition VDF non gérée");
                t.Add("q:" + u);
            }
            return t;
        }

        public static VNode Parse(string s)
        {
            List<string> t = Tokens(s);
            var root = new VNode();
            root.Children = new List<VNode>();
            int i = 0;
            ParseList(t, ref i, root.Children, true);
            return root;
        }

        static void ParseList(List<string> t, ref int i, List<VNode> list, bool top)
        {
            while (i < t.Count)
            {
                string k = t[i];
                if (k == "}") { if (top) throw new InvalidDataException("} en trop"); i++; return; }
                if (!k.StartsWith("q:")) throw new InvalidDataException("clé attendue");
                i++;
                if (i >= t.Count) throw new InvalidDataException("fin inattendue");
                var node = new VNode();
                node.Key = k.Substring(2);
                string v = t[i];
                if (v == "{")
                {
                    i++;
                    node.Children = new List<VNode>();
                    ParseList(t, ref i, node.Children, false);
                }
                else if (v.StartsWith("q:")) { node.Value = v.Substring(2); i++; }
                else throw new InvalidDataException("valeur attendue");
                list.Add(node);
            }
            if (!top) throw new InvalidDataException("{ non fermé");
        }

        public static string Write(VNode root)
        {
            var sb = new StringBuilder();
            foreach (VNode c in root.Children) W(sb, c, 0);
            return sb.ToString();
        }

        static void W(StringBuilder sb, VNode n, int depth)
        {
            string ind = new string('\t', depth);
            if (n.Children != null)
            {
                sb.Append(ind).Append('"').Append(n.Key).Append("\"\n");
                sb.Append(ind).Append("{\n");
                foreach (VNode c in n.Children) W(sb, c, depth + 1);
                sb.Append(ind).Append("}\n");
            }
            else
            {
                sb.Append(ind).Append('"').Append(n.Key).Append("\"\t\t\"").Append(n.Value).Append("\"\n");
            }
        }

        static bool SameTokens(string a, string b)
        {
            List<string> x = Tokens(a), y = Tokens(b);
            if (x.Count != y.Count) return false;
            for (int i = 0; i < x.Count; i++) if (x[i] != y[i]) return false;
            return true;
        }

        // Lit, modifie et réécrit un fichier .vdf, avec copie de sécurité.
        // Si le fichier ne se relit pas à l'identique, on n'y touche pas.
        public static bool Edit(string path, Func<VNode, bool> change, string backupDir)
        {
            if (!File.Exists(path)) return false;
            string text = File.ReadAllText(path, Encoding.UTF8);
            VNode root;
            try
            {
                root = Parse(text);
                if (!SameTokens(text, Write(root))) { App.Log("Format inattendu, fichier non modifié : " + path); return false; }
            }
            catch (Exception ex) { App.Log("Lecture impossible, fichier non modifié : " + path + " (" + ex.Message + ")"); return false; }
            if (!change(root)) return false;
            string output = Write(root);
            if (text.Contains("\r\n")) output = output.Replace("\n", "\r\n");
            if (backupDir != null)
            {
                Directory.CreateDirectory(backupDir);
                File.Copy(path, System.IO.Path.Combine(backupDir, System.IO.Path.GetFileName(path)), true);
            }
            string tmp = path + ".ssw_tmp";
            File.WriteAllText(tmp, output, new UTF8Encoding(false));
            File.Copy(tmp, path, true);
            File.Delete(tmp);
            return true;
        }
    }
}
