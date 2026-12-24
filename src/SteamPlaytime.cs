using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace JackboxPartyLauncher
{
    // ---- Steam play time (v1.3): Steam keeps how long each game was played, per account, in
    // userdata\<account>\config\localconfig.vdf. The launcher reads it (never writes) so a new install starts with
    // the packs' history instead of an empty page. Steam counts a whole pack, not its games, so only pack totals
    // are filled in, and only upward: time the launcher measured itself is never replaced by a smaller number.
    static class SteamPlaytime
    {
        public sealed class Entry { public int Minutes; public long LastUnix; }

        // app id -> play time, summed over every Steam account on this PC
        public static Dictionary<string, Entry> Read()
        {
            var res = new Dictionary<string, Entry>();
            foreach (var root in SteamRoots())
            {
                string ud = Path.Combine(root, "userdata");
                if (!Directory.Exists(ud)) continue;
                foreach (var acc in Directory.GetDirectories(ud))
                {
                    string f = Path.Combine(Path.Combine(acc, "config"), "localconfig.vdf");
                    if (!File.Exists(f)) continue;
                    try
                    {
                        var vdf = Vdf.Parse(File.ReadAllText(f));
                        var apps = Vdf.Find(vdf, "UserLocalConfigStore", "Software", "Valve", "Steam", "apps") ?? Vdf.Find(vdf, "UserLocalConfigStore", "Software", "valve", "Steam", "apps");
                        if (apps == null) continue;
                        foreach (var kv in apps)
                        {
                            var app = kv.Value as Dictionary<string, object>; if (app == null) continue;
                            int min; long last;
                            int.TryParse(Vdf.Str(app, "Playtime"), out min); long.TryParse(Vdf.Str(app, "LastPlayed"), out last);
                            if (min <= 0) continue;
                            Entry e; if (!res.TryGetValue(kv.Key, out e)) res[kv.Key] = e = new Entry();
                            e.Minutes += min; e.LastUnix = Math.Max(e.LastUnix, last);
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "steam play time"); }
                }
            }
            return res;
        }
        static IEnumerable<string> SteamRoots()
        {
            var l = new List<string>();
            foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam" })
                foreach (var name in new[] { "SteamPath", "InstallPath" })
                    try { var v = Microsoft.Win32.Registry.GetValue(key, name, null) as string; if (!string.IsNullOrEmpty(v)) l.Add(v.Replace('/', '\\')); } catch { }
            l.Add(@"C:\Program Files (x86)\Steam");
            return l.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        // Valve's text format: "key" "value" pairs and "key" { ... } blocks; keys are case-insensitive
        static class Vdf
        {
            public static Dictionary<string, object> Parse(string s) { int i = 0; return Block(s, ref i); }
            static Dictionary<string, object> Block(string s, ref int i)
            {
                var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                while (true)
                {
                    Skip(s, ref i);
                    if (i >= s.Length || s[i] == '}') { i++; return d; }
                    string k = Token(s, ref i); Skip(s, ref i);
                    if (i < s.Length && s[i] == '{') { i++; d[k] = Block(s, ref i); }
                    else d[k] = Token(s, ref i);
                }
            }
            static void Skip(string s, ref int i)
            {
                while (i < s.Length)
                {
                    if (char.IsWhiteSpace(s[i])) i++;
                    else if (s[i] == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; }
                    else break;
                }
            }
            static string Token(string s, ref int i)
            {
                if (i >= s.Length) return "";
                if (s[i] != '"') { int st = i; while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}') i++; return s.Substring(st, i - st); }
                i++; var sb = new System.Text.StringBuilder();
                while (i < s.Length && s[i] != '"') { if (s[i] == '\\' && i + 1 < s.Length) { i++; } sb.Append(s[i]); i++; }
                i++; return sb.ToString();
            }
            public static Dictionary<string, object> Find(Dictionary<string, object> d, params string[] path)
            {
                foreach (var p in path) { object o; if (d == null || !d.TryGetValue(p, out o)) return null; d = o as Dictionary<string, object>; }
                return d;
            }
            public static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) ? o as string : null; }
        }
    }
}
