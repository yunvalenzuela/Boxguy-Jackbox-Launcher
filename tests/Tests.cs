// Small checks for the parts that would hurt most if they broke quietly (v1.3). Run with tests/run-tests.sh
// (Linux or macOS with Mono) or tests\run-tests.cmd on Windows: it builds the launcher's code with this file and
// prints PASS or FAIL for each check. Nothing here draws, opens windows or touches the network.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace JackboxPartyLauncher
{
    static class TestRunner
    {
        static int fails, runs;
        static void Check(string name, bool ok) { runs++; if (!ok) fails++; Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name); }
        static object Call(object target, Type t, string method, params object[] args)
        {
            var m = t.GetMethod(method, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);
            return m.Invoke(target, args);
        }

        public static int Main()
        {
            Voting(); GameListChecks(); Vdf();
            Console.WriteLine(); Console.WriteLine(runs - fails + " of " + runs + " passed");
            return fails == 0 ? 0 : 1;
        }

        // the phone vote's rules: suggestions, one veto each, a vetoed game takes no votes
        static void Voting()
        {
            var s = new PollServer();
            for (int i = 0; i < 5; i++) s.Cat.Add(new PollServer.CatGame { Name = "Game " + i, Line = "", Desc = "", Players = "", Tags = new string[0] });
            s.CatPacks = new[] { "Pack" };
            var t = typeof(PollServer);
            Func<string, int, string> suggest = (id, g) => (string)Call(s, t, "Suggest", id, g);
            Func<string, int, string> veto = (id, c) => (string)Call(s, t, "Veto", id, c);
            Check("a suggestion joins the list", suggest("ana", 1).Contains("\"ok\":1") && s.Choices.Count == 1);
            Check("the same game suggested twice stays once", suggest("ben", 1).Contains("\"was\":1") && s.Choices.Count == 1);
            suggest("ben", 2);
            Check("your own idea cannot be vetoed by you", veto("ana", 0).Contains("\"ok\":0"));
            s.Votes["cy"] = 1;
            Check("a veto is taken", veto("ana", 1).Contains("\"ok\":1") && s.Vetoed(1));
            Check("votes for a vetoed game are dropped", !s.Votes.ContainsKey("cy"));
            Check("one veto per phone per round", veto("ana", 0).Contains("\"ok\":0"));
            Check("tapping your veto again takes it back", veto("ana", 1).Contains("\"off\":1") && !s.Vetoed(1));
            s.Phase = 1;
            Check("no vetoes once voting is over", veto("ben", 0).Contains("\"ok\":0"));
        }

        // game list updates: only signed lists, only plain names
        static void GameListChecks()
        {
            var t = typeof(GameList);
            var safeList = new GameListFile { Version = "1", Packs = new List<ListPack> { new ListPack { Name = "Pack 13", Folder = "13", Exe = "The Jackbox Party Pack 13.exe", Games = new List<ListGame> { new ListGame { Name = "New Game", Code = "NewGame" } } } } };
            Check("a plain list is accepted", (bool)Call(null, t, "Safe", safeList));
            safeList.Packs[0].Exe = "..\\..\\evil.exe";
            Check("a list that points outside the games folder is refused", !(bool)Call(null, t, "Safe", safeList));
            safeList.Packs[0].Exe = "C:\\Windows\\evil.exe";
            Check("a full path is refused", !(bool)Call(null, t, "Safe", safeList));
            safeList.Packs[0].Exe = "setup.bat";
            Check("only .exe names are accepted", !(bool)Call(null, t, "Safe", safeList));
            // the repo's own gamelist.json and .sig: looked for upward from where the tests run
            string dir = Path.GetDirectoryName(Path.GetFullPath(typeof(TestRunner).Assembly.Location));
            while (dir != null && !File.Exists(Path.Combine(dir, "gamelist.json"))) dir = Path.GetDirectoryName(dir);
            string json = dir == null ? "" : Path.Combine(dir, "gamelist.json"), sig = dir == null ? "" : Path.Combine(dir, "gamelist.sig");
            if (File.Exists(json) && File.Exists(sig))
            {
                var data = File.ReadAllBytes(json); string sg = File.ReadAllText(sig);
                Check("the repo's game list carries a valid signature", (bool)Call(null, t, "Verify", data, sg));
                data[data.Length / 2] ^= 1;
                Check("a changed game list fails the signature check", !(bool)Call(null, t, "Verify", data, sg));
            }
            else Console.WriteLine("SKIP  game list signature (gamelist.json / gamelist.sig not found next to tests)");
        }

        // the updater reads the version stamped in an exe; this exe carries one
        // Steam's localconfig.vdf: nested blocks, quoted keys, comments
        static void Vdf()
        {
            var vdfT = typeof(SteamPlaytime).GetNestedType("Vdf", BindingFlags.NonPublic);
            string text = "\"UserLocalConfigStore\"\n{\n // a comment\n \"Software\" { \"Valve\" { \"Steam\" { \"apps\" {\n  \"434170\" { \"LastPlayed\" \"1700000000\" \"Playtime\" \"125\" \"cloud\" { \"last_sync_state\" \"synchronized\" } }\n  \"331670\" { \"Playtime\" \"7\" }\n } } } }\n}";
            var d = (Dictionary<string, object>)Call(null, vdfT, "Parse", text);
            var apps = (Dictionary<string, object>)Call(null, vdfT, "Find", d, new[] { "UserLocalConfigStore", "Software", "valve", "Steam", "apps" });
            Check("Steam's file is read, keys in any letter case", apps != null && apps.Count == 2);
            var pp3 = apps["434170"] as Dictionary<string, object>;
            Check("play time and last played come out right", pp3 != null && (string)pp3["Playtime"] == "125" && (string)pp3["LastPlayed"] == "1700000000");
        }
    }
}
