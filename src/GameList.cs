using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace JackboxPartyLauncher
{
    // ---- game list updates (v1.3): new packs and games without a new exe.
    // gamelist.json in the GitHub repo lists packs the exe does not know yet (same fields as the built-in list).
    // On start the launcher downloads it with its signature (gamelist.sig), checks the signature against the public
    // key below, and only then keeps it in data\gamelist.json. A list that is missing, broken, unsigned or signed with
    // another key is ignored, and the last good copy (or just the built-in list) is used. The list only describes
    // games: names, folders inside the games folder, player counts, lengths. It never names a program to run outside
    // a pack's own folder. To publish one, see tools\sign-gamelist.ps1 (the private key never goes in the repo).
    [DataContract] class ListGame
    {
        [DataMember] public string Name, Desc, Code, Genre; // Code: the game's folder name inside its pack (Jackbox code names, like AwShirt)
        [DataMember] public int PMin, PMax, Minutes;
    }
    [DataContract] class ListPack
    {
        [DataMember] public string Name, Short, Folder, Exe, Steam, Desc;
        [DataMember] public List<ListGame> Games;
    }
    [DataContract] class GameListFile
    {
        [DataMember] public string Version; // a date, like 2026.12.20: a newer one replaces an older one
        [DataMember] public List<ListPack> Packs;
    }

    static class GameList
    {
        const string PublicKey = "<RSAKeyValue><Modulus>poKodE+FOBCnxXLtqkObZ7Sb4xWICoyZaMVC6e1mpUh74jJkgWl8NewvQ1JGQyGk3r6pG/kW6luVEWJL2SvvWDoJHyzE0R3KC2ofQjv7gHRle6C6C1eHL+fmmtYF23kH7tfA5cf6bMHcxfGIKEpLbDl9RI+APAHzIEqWfx78YzIwCXerfCihZCuP2MrrtqvewqoVAP4zTnvZ/J3uuNSTuxlvI4nU6pm4KvnNAHMAQppgAvj9DNHuTNmMYKsjw8wwjQNiRaywu1oEIabBn6SIR1kIX/+o8XDmNho2HSzeVTe3tJv/EIZaW0M6qZKq0EWWEVv/Haz8oFIH87EBHtAoSQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        const string Base = "https://raw.githubusercontent.com/yunvalenzuela/Boxguy-Jackbox-Launcher/main/";
        static string FilePath { get { return Path.Combine(Paths.Data, "gamelist.json"); } }
        static string SigPath { get { return Path.Combine(Paths.Data, "gamelist.sig"); } }
        public static GameListFile Current;
        public static string Version { get { return Current != null ? Current.Version : null; } }

        static bool Verify(byte[] data, string sigB64)
        {
            try
            {
                using (var rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false; rsa.FromXmlString(PublicKey);
                    return rsa.VerifyData(data, CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(sigB64.Trim()));
                }
            }
            catch (Exception ex) { Paths.Trace("game list: signature check failed (" + ex.GetType().Name + ")"); return false; }
        }
        static GameListFile Parse(byte[] data)
        {
            using (var ms = new MemoryStream(data)) return (GameListFile)new DataContractJsonSerializer(typeof(GameListFile)).ReadObject(ms);
        }
        static bool Safe(GameListFile f)
        {
            // folders and exe names are plain names: no paths, so a list can only point inside the games folder
            Func<string, bool> plain = s => string.IsNullOrEmpty(s) || (s.IndexOfAny(new[] { '\\', '/', ':' }) < 0 && !s.Contains(".."));
            if (f == null || f.Packs == null) return false;
            foreach (var p in f.Packs)
            {
                if (string.IsNullOrEmpty(p.Name) || string.IsNullOrEmpty(p.Folder) || !plain(p.Folder) || !plain(p.Exe)) return false;
                if (p.Exe != null && !p.Exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
                if (p.Games != null) foreach (var g in p.Games) if (string.IsNullOrEmpty(g.Name) || !plain(g.Code)) return false;
            }
            return true;
        }
        // the copy kept from last time, checked again (a hand-edited file is not trusted)
        public static void LoadSaved()
        {
            try
            {
                if (!File.Exists(FilePath) || !File.Exists(SigPath)) return;
                var data = File.ReadAllBytes(FilePath);
                if (!Verify(data, File.ReadAllText(SigPath))) { Paths.Trace("game list: saved copy not signed, ignored"); return; }
                var f = Parse(data); if (!Safe(f)) return;
                Use(f);
            }
            catch (Exception ex) { Paths.Log(ex, "game list load"); }
        }
        static void Use(GameListFile f)
        {
            Current = f;
            foreach (var p in f.Packs) if (p.Games != null) foreach (var g in p.Games)
            {
                string norm = Search.Norm(g.Name);
                if (g.PMax > 0 || g.Minutes > 0 || g.Genre != null) GameInfo.AddInfo(norm, g.Genre, g.PMin, g.PMax, g.Minutes);
                if (!string.IsNullOrEmpty(g.Code) && !GameInfo.Codenames.ContainsKey(Search.Norm(g.Code))) GameInfo.Codenames[Search.Norm(g.Code)] = norm;
            }
        }
        // packs from the list that the built-in list does not have (by folder key)
        public static IEnumerable<Pack> ExtraPacks(HashSet<string> builtinKeys)
        {
            if (Current == null) yield break;
            foreach (var p in Current.Packs)
            {
                if (builtinKeys.Contains(p.Folder)) continue;
                var games = (p.Games ?? new List<ListGame>()).Select(g => new Game(g.Name, g.Desc ?? "")).ToArray();
                yield return new Pack { Name = p.Name, Short = p.Short ?? p.Name, Folder = p.Folder, Exe = p.Exe, Res = p.Folder, Steam = p.Steam, Desc = p.Desc ?? "", Games = games, NormName = Search.Norm(p.Name + " " + (p.Short ?? "")), BuiltinKey = p.Folder };
            }
        }
        // downloads the list and its signature; true when a newer, valid one was saved (call off the UI thread)
        public static bool Fetch()
        {
            try
            {
                byte[] data; string sig;
                using (var wc = new WebGet())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "Boxguy-Launcher";
                    data = wc.DownloadData(Base + "gamelist.json");
                    sig = Encoding.ASCII.GetString(wc.DownloadData(Base + "gamelist.sig"));
                }
                if (data.Length > 512 * 1024) return false;
                if (!Verify(data, sig)) { Paths.Trace("game list: download not signed with the launcher's key, ignored"); return false; }
                var f = Parse(data); if (!Safe(f)) { Paths.Trace("game list: download refused (unsafe entries)"); return false; }
                if (Current != null && string.CompareOrdinal(f.Version ?? "", Current.Version ?? "") <= 0) return false;
                File.WriteAllBytes(FilePath, data); File.WriteAllText(SigPath, sig.Trim());
                Use(f);
                Paths.Trace("game list: updated to " + f.Version);
                return true;
            }
            catch (Exception ex) { Paths.Trace("game list: " + ex.GetType().Name + " " + ex.Message); return false; }
        }
    }
}
