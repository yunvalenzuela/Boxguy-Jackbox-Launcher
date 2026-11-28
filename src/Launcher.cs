using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Boxguy Launcher for Jackbox")]
[assembly: AssemblyDescription("Boxguy: an unofficial launcher for Jackbox Party Packs")]
[assembly: AssemblyProduct("Boxguy Launcher for Jackbox")]
[assembly: AssemblyCompany("Yun Valenzuela")]
[assembly: AssemblyCopyright("Jackbox Games, Inc.")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace JackboxPartyLauncher
{
    // =====================================================================
    // Data
    // =====================================================================
    // what you changed about one game (anything left empty keeps the original)
    [DataContract]
    class GameEdit
    {
        [DataMember] public string Name, Desc;
        [DataMember] public string[] Tags;
        [DataMember] public int PMin, PMax, Minutes; // 0: unchanged
    }

    class Game
    {
        public string Name, Desc, Norm, Genre, LaunchPath, Folder;
        public string Find;                       // what search matches: its own key, plus a new name if you renamed it
        public string OrigName, OrigDesc; public string[] OrigTags; public int OrigPMin, OrigPMax, OrigMinutes; // before any of your edits
        public string[] Tags = new string[0];
        public int PMin, PMax, Minutes;
        public Game(string name, string desc)
        {
            Name = name; Desc = desc; Norm = Search.Norm(name); Find = Norm;
            GameInfo.Apply(this);
            ApplyTags();
            OrigName = Name; OrigDesc = Desc; OrigTags = Tags; OrigPMin = PMin; OrigPMax = PMax; OrigMinutes = Minutes;
        }
        // categories (a game can have several); the first one is its main category
        public void ApplyTags()
        {
            Tags = GameInfo.TagsFor(this);
            if (Tags.Length > 0) Genre = Tags[0];
        }
        public bool HasTag(string t) { foreach (var x in Tags) if (string.Equals(x, t, StringComparison.OrdinalIgnoreCase)) return true; return false; }
        // "1 player", "3-8 players"; "" when not listed
        public string PlayersText() { return PMax <= 0 ? "" : PMin == PMax ? PMin + (PMin == 1 ? " player" : " players") : PMin + "-" + PMax + " players"; }
        // "45 min", "1 hour", "1.5 hours", "2 hours", "1 hour 10 min"
        public static string Duration(int m)
        {
            if (m <= 0) return "";
            if (m < 60) return m + " min";
            int h = m / 60, r = m % 60;
            if (r == 0) return h + (h == 1 ? " hour" : " hours");
            if (r == 30) return h + ".5 hours";
            return h + (h == 1 ? " hour " : " hours ") + r + " min";
        }
        public string MetaText()
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(Genre)) parts.Add(Genre);
            if (PMax > 0) parts.Add(PlayersText());
            if (Minutes > 0) parts.Add(Duration(Minutes));
            return string.Join("  \u2022  ", parts.ToArray());
        }
    }

    // Official genre, player count and length (jackboxgames.com pack pages); lengths the site does not list come from the Megapicker catalog
    static class GameInfo
    {
        static readonly Dictionary<string, object[]> info = new Dictionary<string, object[]>
        {
            {"youdontknowjack2015", new object[]{"Trivia",1,4,20}}, {"fibbagexl", new object[]{"Deception",2,8,15}},
            {"drawful", new object[]{"Drawing",3,8,15}}, {"lieswatter", new object[]{"True or False",1,100,15}},
            {"wordspud", new object[]{"Writing",2,8,15}},
            {"earwax", new object[]{"Musical",3,8,15}}, {"fibbage2", new object[]{"Deception",2,8,15}},
            {"bidiots", new object[]{"Drawing",3,6,15}}, {"quiplashxl", new object[]{"Fill in the blank",3,8,15}},
            {"bombcorp", new object[]{"Puzzle",1,4,15}},
            {"teeko", new object[]{"Drawing",3,8,30}}, {"quiplash2", new object[]{"Fill in the blank",3,8,15}},
            {"triviamurderparty", new object[]{"Trivia",1,8,15}}, {"fakinit", new object[]{"Deception",3,6,15}},
            {"guesspionage", new object[]{"Voting",2,8,15}},
            {"fibbage3", new object[]{"Deception",2,8,15}}, {"survivetheinternet", new object[]{"Writing",3,8,20}},
            {"monsterseekingmonster", new object[]{"Dating",3,7,15}}, {"civicdoodle", new object[]{"Drawing",3,8,20}},
            {"bracketeering", new object[]{"Voting",3,16,15}},
            {"madversecity", new object[]{"Musical",3,8,15}}, {"youdontknowjackfullstream", new object[]{"Trivia",1,8,15}},
            {"splittheroom", new object[]{"Writing",3,8,15}}, {"patentlystupid", new object[]{"Drawing",3,8,20}},
            {"zeepledome", new object[]{"Skill",1,6,10}},
            {"rolemodels", new object[]{"Voting",3,6,15}}, {"pushthebutton", new object[]{"Deception",4,10,20}},
            {"jokeboat", new object[]{"Speaking",3,8,15}}, {"triviamurderparty2", new object[]{"Trivia",1,8,15}},
            {"dictionarium", new object[]{"Writing",3,8,10}},
            {"thedevilsandthedetails", new object[]{"Puzzle",3,8,15}}, {"champdup", new object[]{"Drawing",3,8,20}},
            {"talkingpoints", new object[]{"Speaking",3,8,20}}, {"quiplash3", new object[]{"Fill in the blank",3,8,15}},
            {"blatherround", new object[]{"Trivia",2,6,15}},
            {"jobjob", new object[]{"Writing",3,10,20}}, {"weaponsdrawn", new object[]{"Drawing",4,8,20}},
            {"drawfulanimate", new object[]{"Drawing",3,10,15}}, {"thepollmine", new object[]{"Voting",2,10,15}},
            {"thewheelofenormousproportions", new object[]{"Trivia",2,8,15}},
            {"junktopia", new object[]{"Writing",3,8,20}}, {"quixort", new object[]{"Trivia",1,10,20}},
            {"roomerang", new object[]{"Writing",4,9,30}}, {"nonsensory", new object[]{"Writing",3,8,25}},
            {"fibbage4", new object[]{"Deception",2,8,20}},
            {"fixytext", new object[]{"Writing",3,8,15}}, {"teeko2", new object[]{"Drawing",3,8,20}},
            {"dodoremi", new object[]{"Music",1,9,5}}, {"timejinx", new object[]{"Trivia",1,8,20}},
            {"hypnotorious", new object[]{"Deception",4,8,20}},
            {"suspectives", new object[]{"Deception",4,8,15}}, {"doominate", new object[]{"Writing",3,8,20}},
            {"legendsoftrivia", new object[]{"Trivia",1,6,20}}, {"cookiehaus", new object[]{"Drawing",3,8,20}},
            {"hearsay", new object[]{"Sound",2,8,15}},
            {"fakinitallnightlong", new object[]{"Deception",3,8,25}}, {"dirtydrawful", new object[]{"Drawing",3,8,20}},
            {"letmefinish", new object[]{"Speaking",3,8,15}},
            {"megapals", new object[]{"Fill in the blank",3,8,15}}, {"hyperface", new object[]{"Drawing",3,8,15}},
            {"weforgotacard", new object[]{"Writing",3,8,20}}, {"idolfactions", new object[]{"Trivia",2,8,15}},
            {"debateandswitch", new object[]{"Presentation",2,8,15}},
            // standalone games (players: Jackbox's player count guide; Survey Scramble: its Steam page). Length not published: 0
            {"drawful2", new object[]{"Drawing",3,8,0}}, {"quiplash", new object[]{"Fill in the blank",3,8,0}},
            {"quiplash2interlashional", new object[]{"Fill in the blank",3,8,0}}, {"thejackboxsurveyscramble", new object[]{"Trivia",2,10,0}},
            {"fakinitxl", new object[]{"Deception",3,8,25}}, // jackboxgames.com Fakin' It XL page
            // the classic YOU DON'T KNOW JACK games: 1-3 players (Jackbox's player count guide, "YDKJ Classic Pack"); the 2011 one: up to two (its Steam page)
            {"youdontknowjackvol1xl", new object[]{"Trivia",1,3,0}}, {"youdontknowjackvol2", new object[]{"Trivia",1,3,0}},
            {"youdontknowjackvol3", new object[]{"Trivia",1,3,0}}, {"youdontknowjackvol4theride", new object[]{"Trivia",1,3,0}},
            {"youdontknowjackvol6thelostgold", new object[]{"Trivia",1,3,0}}, {"youdontknowjackmovies", new object[]{"Trivia",1,3,0}},
            {"youdontknowjacktelevision", new object[]{"Trivia",1,3,0}}, {"youdontknowjacksports", new object[]{"Trivia",1,3,0}},
            {"youdontknowjackheadrush", new object[]{"Trivia",1,3,0}}, {"youdontknowjack", new object[]{"Trivia",1,2,0}},
        };

        public static void Apply(Game g)
        {
            object[] v;
            if (!info.TryGetValue(g.Norm, out v))
            {
                // a game the launcher does not know yet: use Jackbox's own data from the Megapicker
                var mg = MpCatalog.Find(g.Norm);
                if (mg == null) return;
                g.PMin = mg.Min; g.PMax = mg.Max; g.Minutes = mg.Minutes;
                if (mg.Types.Length > 0) g.Genre = MpCatalog.TagsOf(mg)[0];
                if (string.IsNullOrEmpty(g.Desc) && !string.IsNullOrEmpty(mg.Desc)) g.Desc = SteamInfo.OneLiner(mg.Desc);
                return;
            }
            g.Genre = (string)v[0]; g.PMin = (int)v[1]; g.PMax = (int)v[2]; g.Minutes = (int)v[3];
        }

        // ---- categories: the game types, Solo Play (singlePlayer) and Team Play (teamWork) from Jackbox's
        // own game catalog in The Jackbox Megapicker, in its order (the first type is the main one).
        // Everyone can change them in data\\categories.txt, which is written on first start. Everyone can change them in
        // data\categories.txt, which is written on first start.
        // the same set (and order) as the Jackbox Megapicker filters, plus its two play modes
        public static readonly string[] BaseTags = { "Drawing", "Trivia", "Deception", "Writing", "Sound", "Puzzle", "Speaking",
            "Action", "Role Play", "Strategy", "Solo Play", "Team Play" };

        static readonly string[,] defaultTags =
        {
            {"You Don't Know Jack 2015", "Trivia, Solo Play"}, {"Fibbage XL", "Trivia"}, {"Drawful", "Drawing"},
            {"Word Spud", "Writing"}, {"Lie Swatter", "Trivia, Solo Play"}, {"Fibbage 2", "Trivia"},
            {"Earwax", "Sound"}, {"Bidiots", "Drawing"}, {"Quiplash XL", "Writing"},
            {"Bomb Corp.", "Puzzle, Solo Play"}, {"Quiplash 2", "Writing"}, {"Trivia Murder Party", "Trivia, Solo Play"},
            {"Guesspionage", "Trivia"}, {"Tee K.O.", "Drawing"}, {"Fakin' It", "Deception"},
            {"Fibbage 3", "Trivia"}, {"Survive the Internet", "Writing"}, {"Monster Seeking Monster", "Strategy, Role Play"},
            {"Bracketeering", "Writing"}, {"Civic Doodle", "Drawing"}, {"Mad Verse City", "Writing, Sound"},
            {"Patently Stupid", "Drawing, Speaking"}, {"Split the Room", "Writing"}, {"Zeeple Dome", "Action, Solo Play, Team Play"},
            {"You Don't Know Jack: Full Stream", "Trivia, Solo Play"}, {"Trivia Murder Party 2", "Trivia, Strategy, Solo Play"}, {"Role Models", "Strategy, Role Play"},
            {"Joke Boat", "Writing, Speaking"}, {"Dictionarium", "Writing"}, {"Push the Button", "Deception, Writing, Drawing, Team Play"},
            {"Quiplash 3", "Writing"}, {"The Devils and the Details", "Puzzle, Strategy, Role Play, Team Play"}, {"Champ'd Up", "Drawing, Writing"},
            {"Talking Points", "Speaking"}, {"Blather 'Round", "Trivia, Writing"}, {"Drawful Animate", "Drawing"},
            {"The Wheel of Enormous Proportions", "Trivia"}, {"Job Job", "Writing"}, {"The Poll Mine", "Strategy, Team Play"},
            {"Weapons Drawn", "Deception, Drawing"}, {"Quixort", "Trivia, Action, Solo Play, Team Play"}, {"Junktopia", "Speaking, Writing"},
            {"Nonsensory", "Drawing, Writing"}, {"Roomerang", "Writing, Role Play"}, {"Fibbage 4", "Trivia"},
            {"Tee K.O. 2", "Drawing"}, {"Dodo Re Mi", "Sound, Action, Solo Play, Team Play"}, {"FixyText", "Writing, Team Play"},
            {"Timejinx", "Trivia, Solo Play"}, {"Hypnotorious", "Deception"}, {"Suspectives", "Deception, Role Play"},
            {"Doominate", "Writing"}, {"Legends of Trivia", "Trivia, Solo Play, Team Play"}, {"Cookie Haus", "Drawing, Writing"},
            {"Hear Say", "Sound, Speaking"}, {"Fakin' It All Night Long", "Deception"}, {"Dirty Drawful", "Drawing"},
            {"Let Me Finish", "Drawing, Speaking"}, {"Mega Pals", "Writing"}, {"Hyperface", "Drawing"},
            {"We Forgot a Card", "Writing"}, {"Idol Factions", "Trivia, Action, Team Play"}, {"Debate and Switch", "Speaking"},
            {"Fakin It XL", "Deception"}, {"Trivia Murder Party 3", "Trivia, Action"},
            {"YOU DON'T KNOW JACK Vol. 1 XL", "Trivia"}, {"YOU DON'T KNOW JACK Vol. 2", "Trivia"}, {"YOU DON'T KNOW JACK Vol. 3", "Trivia"},
            {"YOU DON'T KNOW JACK Vol. 4 The Ride", "Trivia"}, {"YOU DON'T KNOW JACK Vol. 6 The Lost Gold", "Trivia"}, {"YOU DON'T KNOW JACK MOVIES", "Trivia"},
            {"YOU DON'T KNOW JACK TELEVISION", "Trivia"}, {"YOU DON'T KNOW JACK SPORTS", "Trivia"}, {"YOU DON'T KNOW JACK HEADRUSH", "Trivia"}, {"YOU DON'T KNOW JACK", "Trivia"},
            {"Drawful 2", "Drawing"}, {"Quiplash", "Writing"}, {"Quiplash 2 InterLASHional", "Writing"}, {"The Jackbox Survey Scramble", "Trivia, Team Play"},
        };

        static Dictionary<string, string[]> userTags;
        static DateTime tagsStamp;
        public static List<string> AllTags = new List<string>(BaseTags);

        static string[] SplitTags(string v)
        {
            return v.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).Select(x =>
            {
                foreach (var b in BaseTags) if (string.Equals(b, x, StringComparison.OrdinalIgnoreCase)) return b;
                return x;
            }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        static string FromGenre(string genre)
        {
            if (string.IsNullOrEmpty(genre)) return null;
            switch (genre.ToLowerInvariant())
            {
                case "fill in the blank": return "Writing";
                case "deception": return "Deception";
                case "musical": case "music": case "sound": return "Sound";
                case "presentation": return "Speaking";
                case "true or false": return "Trivia";
                case "skill": return "Action";
                case "dating": return "Role Play";
                case "voting": return "Trivia";
            }
            return genre;
        }

        // reads data\categories.txt (written with the defaults the first time); true if it changed
        public static bool LoadTags()
        {
            string file = Paths.CategoriesFile;
            try
            {
                if (!File.Exists(file))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("# Categories for each game, used by the Games view filters and the CATEGORY sort.");
                    sb.AppendLine("# Defaults come from the game catalog inside The Jackbox Megapicker (game types, Solo Play, Team Play).");
                    sb.AppendLine("# One game per line:  Game Name = Category, Category, ...   The first category is the main one.");
                    sb.AppendLine("# You can use your own category names too. Save the file and switch back to the launcher.");
                    sb.AppendLine("# Built-in categories: " + string.Join(", ", BaseTags));
                    sb.AppendLine();
                    for (int i = 0; i < defaultTags.GetLength(0); i++) sb.AppendLine(defaultTags[i, 0] + " = " + defaultTags[i, 1]);
                    File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
                }
                var stamp = File.GetLastWriteTimeUtc(file);
                if (userTags != null && stamp == tagsStamp) return false;
                tagsStamp = stamp;
                var d = new Dictionary<string, string[]>();
                foreach (var raw in File.ReadAllLines(file))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = Search.Norm(line.Substring(0, eq));
                    var tags = SplitTags(line.Substring(eq + 1));
                    if (key.Length > 0) d[key] = tags;
                }
                userTags = d;
            }
            catch (Exception ex) { Paths.Log(ex, "categories"); if (userTags == null) userTags = new Dictionary<string, string[]>(); }
            var all = new List<string>(BaseTags);
            foreach (var v in userTags.Values) foreach (var tg in v) if (!all.Contains(tg, StringComparer.OrdinalIgnoreCase)) all.Add(tg);
            AllTags = all;
            return true;
        }

        public static string[] TagsFor(Game g)
        {
            if (userTags == null) LoadTags();
            string[] t;
            if (userTags.TryGetValue(g.Norm, out t)) return t;
            for (int i = 0; i < defaultTags.GetLength(0); i++)
                if (Search.Norm(defaultTags[i, 0]) == g.Norm) return SplitTags(defaultTags[i, 1]);
            var mg = MpCatalog.Find(g.Norm);
            if (mg != null && mg.Types.Length > 0) return MpCatalog.TagsOf(mg);
            string fg = FromGenre(g.Genre);
            return fg == null ? new string[0] : new[] { fg };
        }

        // ---- popularity. There is no public play count per game, so this uses published
        // "best Jackbox games" lists:
        //   Epic Games Store, "The 10 best games from the 10 Jackbox Party Packs released so far" (unranked)
        //   Daily Dot, "The Best Jackbox Games, ranked" (Oct 6, 2024, ranked 1-20)
        //   Digital Trends, "The best Jackbox games" (updated Apr 21, 2022, unranked)
        //   Gfinity, "Best Jackbox games - Our top picks" (Nov 4, 2022, 8 picks, series named with a best version)
        //   Pro Game Guides, "Every Jackbox Party Pack Game, Ranked" (no date shown, ranked 1-45)
        // Critic score = how many of the five lists include the game, plus a little for its place on the two ranked lists.
        // A list naming a whole series (like "Quiplash") counts for every game in that series in the packs.
        // On top of that the launcher adds what it knows about you: how often you started the game here, and your hearts.
        static readonly string[] epicList = { "triviamurderparty", "triviamurderparty2", "quiplashxl", "quiplash2", "quiplash3", "splittheroom",
            "fibbagexl", "fibbage2", "fibbage3", "fibbage4", "drawful", "teeko", "fakinit", "dodoremi", "weaponsdrawn", "madversecity" };
        static readonly string[][] dailyDot = {
            new[]{"triviamurderparty"}, new[]{"dodoremi"}, new[]{"bombcorp"}, new[]{"thedevilsandthedetails"}, new[]{"pushthebutton"},
            new[]{"quiplashxl","quiplash2","quiplash3"}, new[]{"roomerang"}, new[]{"hypnotorious"}, new[]{"fibbagexl","fibbage2","fibbage3","fibbage4"},
            new[]{"champdup"}, new[]{"patentlystupid"}, new[]{"guesspionage"}, new[]{"fixytext"}, new[]{"teeko"}, new[]{"madversecity"},
            new[]{"timejinx"}, new[]{"jobjob"}, new[]{"talkingpoints"}, new[]{"nonsensory"}, new[]{"drawful"} };
        static readonly string[] digitalTrends = { "drawful", "quiplashxl", "fibbage2", "teeko", "guesspionage", "quiplash2", "triviamurderparty",
            "fakinit", "civicdoodle", "survivetheinternet", "fibbage3", "patentlystupid", "splittheroom", "madversecity", "rolemodels",
            "jokeboat", "blatherround", "champdup", "thewheelofenormousproportions", "weaponsdrawn" };

        static readonly string[] gfinity = { "fibbagexl", "fibbage2", "fibbage3", "fibbage4", "teeko", "teeko2", "drawful", "drawfulanimate",
            "quiplashxl", "quiplash2", "quiplash3", "fakinit", "triviamurderparty", "triviamurderparty2", "bidiots", "madversecity" };
        // Pro Game Guides ranks single games; its plain "Quiplash", "Fibbage" and "You Don't Know Jack" are read as the pack versions
        static readonly string[] proGameGuides = { "blatherround", "quixort", "fibbage4", "fibbage3", "triviamurderparty2", "nonsensory",
            "thewheelofenormousproportions", "quiplash2", "quiplash3", "drawfulanimate", "drawful", "champdup", "thepollmine", "teeko",
            "quiplashxl", "jobjob", "fibbage2", "weaponsdrawn", "triviamurderparty", "pushthebutton", "thedevilsandthedetails", "bombcorp",
            "junktopia", "talkingpoints", "splittheroom", "fibbagexl", "youdontknowjackfullstream", "roomerang", "rolemodels", "survivetheinternet",
            "patentlystupid", "civicdoodle", "monsterseekingmonster", "bracketeering", "madversecity", "fakinit", "earwax", "jokeboat",
            "guesspionage", "bidiots", "lieswatter", "wordspud", "dictionarium", "zeepledome", "youdontknowjack2015" };
        public const int CriticListCount = 5;

        public static int CriticLists(string norm)
        {
            int n = 0;
            if (epicList.Contains(norm)) n++;
            if (DailyDotRank(norm) > 0) n++;
            if (digitalTrends.Contains(norm)) n++;
            if (gfinity.Contains(norm)) n++;
            if (Array.IndexOf(proGameGuides, norm) >= 0 && Array.IndexOf(proGameGuides, norm) < 20) n++; // its top 20 counts as "on the list"
            return n;
        }
        public static int DailyDotRank(string norm)
        {
            for (int i = 0; i < dailyDot.Length; i++) if (dailyDot[i].Contains(norm)) return i + 1;
            return 0;
        }
        // What players think, which counts most: unduel.com "All 62 Jackbox Games Ranked, Best to Worst",
        // a ranking from the combined votes of its community (checked November 2026). Games newer than that vote start in the middle.
        static readonly string[] playerVote = {
            "triviamurderparty2", "fibbage3", "quiplash3", "jobjob", "fibbage4", "blatherround", "teeko", "survivetheinternet", "pushthebutton", "champdup",
            "talkingpoints", "thejackboxsurveyscramble", "triviamurderparty", "quiplash2", "patentlystupid", "thepollmine", "suspectives", "doominate", "hearsay", "rolemodels",
            "teeko2", "fakinit", "quiplashxl", "quiplash", "thewheelofenormousproportions", "madversecity", "drawfulanimate", "splittheroom", "legendsoftrivia", "drawful2",
            "quixort", "guesspionage", "drawful", "monsterseekingmonster", "youdontknowjackfullstream", "nonsensory", "cookiehaus", "fibbage2", "roomerang", "bidiots",
            "fibbagexl", "dodoremi", "timejinx", "fakinitallnightlong", "weaponsdrawn", "youdontknowjack2015", "fibbage", "thedevilsandthedetails", "junktopia", "jokeboat",
            "bracketeering", "earwax", "dictionarium", "civicdoodle", "bombcorp", "dirtydrawful", "fixytext", "hypnotorious", "wordspud", "lieswatter",
            "letmefinish", "zeepledome" };
        public static int PlayerRank(string norm) { int i = Array.IndexOf(playerVote, norm); return i < 0 ? 0 : i + 1; }
        public static int PlayerVoteCount { get { return playerVote.Length; } }
        public static int Popularity(string norm)
        {
            // players first (up to 620), critics on top as a smaller nudge (up to about 270)
            int pr = PlayerRank(norm);
            int players = pr > 0 ? (playerVote.Length + 1 - pr) * 10 : (playerVote.Length / 2) * 10; // not in the vote (too new): the middle
            int r = DailyDotRank(norm);
            int pg = Array.IndexOf(proGameGuides, norm);
            int critics = CriticLists(norm) * 40 + (r > 0 ? 30 - r : 0) / 2 + (pg >= 0 ? (45 - pg) / 4 : 0);
            return players + critics;
        }

        // internal folder names that do not look like the game name
        public static readonly Dictionary<string, string> Codenames = new Dictionary<string, string>
        {
            // Pack 1
            {"ydkj2015", "youdontknowjack2015"},
            // Pack 2
            {"auction", "bidiots"}, {"bombinterns", "bombcorp"},
            // Pack 3
            {"awshirt", "teeko"}, {"pollposition", "guesspionage"}, {"triviadeath", "triviamurderparty"},
            // Pack 4
            {"monstermingle", "monsterseekingmonster"}, {"overdrawn", "civicdoodle"},
            // Pack 5
            {"rapbattle", "madversecity"}, {"slingshoot", "zeepledome"}, {"ydkj2018", "youdontknowjackfullstream"},
            // Pack 6
            {"triviadeath2", "triviamurderparty2"}, {"ridictionary", "dictionarium"},
            // Pack 7
            {"blankyblank", "blatherround"}, {"everyday", "thedevilsandthedetails"}, {"jackboxtalks", "talkingpoints"},
            {"worldchampions", "champdup"},
            // Pack 8
            {"jobgame", "jobjob"}, {"murderdetectives", "weaponsdrawn"}, {"surveybomb", "thepollmine"}, {"thewheel", "thewheelofenormousproportions"},
            // Pack 9
            {"antiquegame", "junktopia"}, {"lineup", "quixort"}, {"makefriends", "roomerang"}, {"rangegame", "nonsensory"},
            // Pack 10
            {"awshirt2", "teeko2"}, {"nopusopus", "dodoremi"}, {"strangers", "hypnotorious"}, {"timetrivia", "timejinx"},
            {"riskytext", "fixytext"},
            // Pack 11
            {"cookiesgame", "cookiehaus"}, {"micgame", "hearsay"}, {"triviarpg", "legendsoftrivia"},
            {"dirtydetectives", "suspectives"}, {"youruinedit", "doominate"},
            // Pack 12
            {"gratingcards", "weforgotacard"}, {"megafriends", "megapals"}, {"reactiongame", "hyperface"},
            {"wordprocessing", "idolfactions"}, {"debate", "debateandswitch"},
            // Naughty Pack
            {"captcha", "letmefinish"}, {"drawful3", "dirtydrawful"}, {"fakinit2", "fakinitallnightlong"},
        };
    }

    class Pack
    {
        public string Name, Short, Folder, Exe, Res, Steam, Desc, NormName, BuiltinKey, Args;
        public int Order;
        public Game[] Games;
        public Image Cover;
        public TextureBrush Brush;
        public bool Installed;
        public bool Custom; public int CustomIndex = -1; public string CoverPath;
    }

    [DataContract] class CustomGame { [DataMember] public string Name; [DataMember] public string Desc; }
    [DataContract] class CustomPack
    {
        [DataMember] public string Name; [DataMember] public string Folder; [DataMember] public string Exe;
        [DataMember] public string Cover; [DataMember] public string Steam; [DataMember] public string Desc;
        [DataMember] public List<CustomGame> Games;
        [DataMember] public string Replaces;   // folder key of a built-in pack this entry edits
        [DataMember] public string Args;       // what the game needs to be started with ("steam:<id>" = start it through Steam)
        [DataMember] public bool Hidden;       // hidden from the grid (built-in packs, and packs or games you added)
    }
    [DataContract] class CatalogFile { [DataMember] public List<CustomPack> Packs; }
    [DataContract] class PlaySession { [DataMember] public string K; [DataMember] public long T; [DataMember] public int S; } // game key, start (UTC ticks), seconds
    // one file with everything the launcher keeps about you (not covers or music): Back up and Restore in Stats
    [DataContract] class BackupFile
    {
        [DataMember] public string Kind; [DataMember] public int Version; [DataMember] public string Made;
        [DataMember] public Prefs Prefs; [DataMember] public List<CustomPack> Packs; [DataMember] public string Categories;
    }

    // Reads a pack's info from the public Steam store data feed
    static class SteamInfo
    {
        public class Result { public string Name, Desc, HeaderUrl, AppId; public List<CustomGame> Games = new List<CustomGame>(); }

        public static string AppId(string link)
        {
            var m = System.Text.RegularExpressions.Regex.Match(link ?? "", @"(?:app/|appids=)(\d+)");
            if (m.Success) return m.Groups[1].Value;
            m = System.Text.RegularExpressions.Regex.Match((link ?? "").Trim(), @"^\d+$");
            return m.Success ? m.Value : null;
        }

        // pulls one string value out of the JSON without needing a JSON library
        public static string JsonString(string json, string key)
        {
            int i = json.IndexOf("\"" + key + "\":\"", StringComparison.Ordinal);
            if (i < 0) return null;
            i += key.Length + 4;
            var sb = new StringBuilder();
            while (i < json.Length)
            {
                char c = json[i++];
                if (c == '"') break;
                if (c != '\\' || i >= json.Length) { sb.Append(c); continue; }
                char e = json[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': break;
                    case 't': sb.Append(' '); break;
                    case 'u':
                        if (i + 4 <= json.Length) { sb.Append((char)Convert.ToInt32(json.Substring(i, 4), 16)); i += 4; }
                        break;
                    default: sb.Append(e); break;
                }
            }
            return sb.ToString();
        }

        public static string StripHtml(string html)
        {
            if (html == null) return "";
            var s = System.Text.RegularExpressions.Regex.Replace(html, @"<\s*(br|/p|/li|/h\d|/div|li|h\d)[^>]*>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"<[^>]+>", "");
            s = System.Net.WebUtility.HtmlDecode(s).Replace('\u00A0', ' ').Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201C', '"').Replace('\u201D', '"').Replace("\u2026", "...");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"[ \t]+", " ");
            return s;
        }

        // first sentence, kept short enough for the one line under the game name
        public static string OneLiner(string text)
        {
            text = (text ?? "").Trim();
            // drop a trailing player count like "(3-8 Players)"
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\s*\([^()]*players?[^()]*\)\s*$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
            var m = System.Text.RegularExpressions.Regex.Match(text, @"^.*?[a-z0-9)""'][.!?](?=\s+[A-Z""'\u201C]|\s*$)");
            string s = m.Success ? m.Value : text;
            if (s.Length > 72)
            {
                int cut = s.LastIndexOf(' ', 69);
                s = (cut > 30 ? s.Substring(0, cut) : s.Substring(0, 69)).TrimEnd(',', ';', ' ', '-') + "...";
            }
            return s.Trim();
        }

        // Jackbox store pages list games in one of two ways:
        //   older packs:  "Game Name (Genre, Genre): what it is..." on one line
        //   newer packs:  a heading "Game Name (Genre, Genre)" with the description on the next line
        public static List<CustomGame> ParseGames(string detailedHtml)
        {
            var games = new List<CustomGame>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lines = StripHtml(detailedHtml).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            var inline = new System.Text.RegularExpressions.Regex(@"^(?:[\u2022\-\*]\s*)?([A-Za-z0-9][^():]{1,48}?)\s*\(([^()]{2,40})\)\s*:\s*(.+)$");
            var heading = new System.Text.RegularExpressions.Regex(@"^(?:[\u2022\-\*]\s*)?([A-Za-z0-9][^():]{1,48}?)\s*\(([^()]{2,40})\)\s*$");
            for (int i = 0; i < lines.Count && games.Count < 10; i++)
            {
                string name = null, desc = null;
                var m = inline.Match(lines[i]);
                if (m.Success) { name = m.Groups[1].Value.Trim(); desc = m.Groups[3].Value; }
                else
                {
                    m = heading.Match(lines[i]);
                    // the next line has to be a real sentence, not another heading
                    if (m.Success && i + 1 < lines.Count && lines[i + 1].Length >= 20 && !heading.IsMatch(lines[i + 1]))
                    {
                        name = m.Groups[1].Value.Trim(); desc = lines[i + 1]; i++;
                    }
                }
                if (name == null || name.Split(' ').Length > 7 || !seen.Add(name)) continue;
                games.Add(new CustomGame { Name = name, Desc = OneLiner(desc) });
            }
            return games;
        }

        public static Result Parse(string json, string appId)
        {
            if (json.IndexOf("\"success\":true", StringComparison.Ordinal) < 0) return null;
            var r = new Result { AppId = appId };
            r.Name = JsonString(json, "name");
            r.Desc = StripHtml(JsonString(json, "short_description")).Trim();
            r.HeaderUrl = JsonString(json, "header_image");
            r.Games = ParseGames(JsonString(json, "detailed_description"));
            if (r.Games.Count == 0) r.Games = ParseGames(JsonString(json, "about_the_game"));
            return r;
        }
    }

    // Extra packs added from Settings, saved next to the launcher as catalog.json
    static class Catalog
    {
        static string Local(string baseDir) { return Paths.CatalogFile; }
        static string Roaming()
        {
            return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JackboxPartyLauncher"), "catalog.json");
        }

        public static List<CustomPack> Load(string baseDir)
        {
            foreach (var f in new[] { Local(baseDir), Roaming() })
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    using (var s = File.OpenRead(f))
                    {
                        var cf = (CatalogFile)new DataContractJsonSerializer(typeof(CatalogFile)).ReadObject(s);
                        var list = cf != null && cf.Packs != null ? cf.Packs : new List<CustomPack>();
                        foreach (var p in list) if (p.Games == null) p.Games = new List<CustomGame>();
                        return list.Where(p => (!string.IsNullOrEmpty(p.Name) && !string.IsNullOrEmpty(p.Exe)) || (p.Replaces != null && p.Hidden)).ToList();
                    }
                }
                catch { }
            }
            return new List<CustomPack>();
        }

        public static string Save(string baseDir, List<CustomPack> packs)
        {
            var cf = new CatalogFile { Packs = packs };
            foreach (var f in new[] { Local(baseDir), Roaming() })
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(f));
                    using (var ms = new MemoryStream())
                    {
                        using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                            new DataContractJsonSerializer(typeof(CatalogFile)).WriteObject(w, cf);
                        File.WriteAllBytes(f, ms.ToArray());
                    }
                    if (f != Local(baseDir)) try { if (File.Exists(Local(baseDir))) File.Delete(Local(baseDir)); } catch { }
                    return null;
                }
                catch { }
            }
            return "Could not save the catalog file.";
        }

        public static string ShortName(string name)
        {
            name = name.Trim();
            if (name.StartsWith("The Jackbox ", StringComparison.OrdinalIgnoreCase)) return name.Substring(12);
            return name;
        }

        public static Pack ToPack(CustomPack cp, int idx)
        {
            var games = (cp.Games ?? new List<CustomGame>()).Where(g => !string.IsNullOrEmpty(g.Name)).Select(g => new Game(g.Name, g.Desc ?? "")).ToArray();
            string shortName = ShortName(cp.Name);
            return new Pack
            {
                Name = cp.Name, Short = shortName, Folder = cp.Folder ?? "", Exe = cp.Exe, Res = "", Steam = cp.Steam ?? "",
                Desc = string.IsNullOrWhiteSpace(cp.Desc) ? "A pack you added to your collection." : cp.Desc,
                Games = games, NormName = Search.Norm(cp.Name + " " + shortName), Custom = true, CustomIndex = idx, CoverPath = cp.Cover, Args = cp.Args
            };
        }

        // Find the game exe in a folder, looking one level down too (some packs keep it in a "game" subfolder)
        // the game exe when it is clear which one it is, otherwise null (several or none)
        public static string FindExeSure(string folder)
        {
            try
            {
                var skip = new[] { "crashpad", "unins", "setup", "redist", "vc_", "dxsetup", "launcher", "dotnet", "ue4prereq" };
                Func<string, bool> ok = f => { var n = Path.GetFileName(f).ToLowerInvariant(); return !skip.Any(k => n.Contains(k)); };
                var files = Directory.GetFiles(folder, "*.exe").Where(ok).ToList();
                if (files.Count == 0)
                    foreach (var d in Directory.GetDirectories(folder))
                        try { files.AddRange(Directory.GetFiles(d, "*.exe").Where(ok)); } catch { }
                var jb = files.Where(f => Path.GetFileName(f).ToLowerInvariant().Contains("jackbox")).ToList();
                if (jb.Count == 1) return jb[0];
                if (jb.Count == 0 && files.Count == 1) return files[0];
                return null;
            }
            catch { return null; }
        }

        public static string FindExe(string folder)
        {
            try
            {
                var skip = new[] { "crashpad", "unins", "setup", "redist", "vc_", "dxsetup", "launcher", "dotnet", "ue4prereq" };
                Func<string, bool> ok = f => { var n = Path.GetFileName(f).ToLowerInvariant(); return !skip.Any(k => n.Contains(k)); };
                var files = Directory.GetFiles(folder, "*.exe").Where(ok).ToList();
                if (files.Count == 0)
                    foreach (var d in Directory.GetDirectories(folder))
                        try { files.AddRange(Directory.GetFiles(d, "*.exe").Where(ok)); } catch { }
                if (files.Count == 0) return null;
                var jb = files.Where(f => Path.GetFileName(f).ToLowerInvariant().Contains("jackbox")).ToList();
                var pool = jb.Count > 0 ? jb : files;
                return pool.OrderByDescending(f => new FileInfo(f).Length).First();
            }
            catch { return null; }
        }

        public static string FindHeader(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            foreach (var n in new[] { "header.jpg", "header.png" })
            {
                try { var f = Path.Combine(folder, n); if (File.Exists(f)) return f; } catch { }
            }
            return null;
        }
    }

    // All launcher data lives in .\data next to the exe (AppData is only a fallback if that folder is read-only)
    static class Paths
    {
        public static readonly string Base = AppDomain.CurrentDomain.BaseDirectory;
        static string data;
        public static string Data
        {
            get
            {
                if (data != null) return data;
                foreach (var d in new[] { Path.Combine(Base, "data"), Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JackboxPartyLauncher"), "data") })
                {
                    try
                    {
                        Directory.CreateDirectory(d);
                        string probe = Path.Combine(d, ".write_test");
                        File.WriteAllText(probe, ""); File.Delete(probe);
                        return data = d;
                    }
                    catch { }
                }
                return data = Path.Combine(Base, "data");
            }
        }
        public static string CatalogFile { get { return Path.Combine(Data, "catalog.json"); } }
        public static string Covers { get { var d = Path.Combine(Data, "covers"); try { Directory.CreateDirectory(d); } catch { } return d; } }
        public static string Fonts { get { var d = Path.Combine(Data, "fonts"); try { Directory.CreateDirectory(d); } catch { } return d; } }
        public static string MusicFile { get { return Path.Combine(Data, "music.mp3"); } }
        public static string CrashLog { get { return Path.Combine(Data, "crash.log"); } }
        public static string PrefsFile { get { return Path.Combine(Data, "prefs.json"); } }
        public static string CategoriesFile { get { return Path.Combine(Data, "categories.txt"); } }
        public static string GameArt
        {
            get
            {
                var d = Path.Combine(Data, "games");
                try
                {
                    Directory.CreateDirectory(d);
                    string help = Path.Combine(d, "README.txt");
                    if (!File.Exists(help))
                        File.WriteAllText(help, "Put a picture for any game here and the Games view uses it as that game's tile.\r\n\r\n" +
                            "Name the file after the game, for example:\r\n  Quiplash 3.png\r\n  Trivia Murder Party 2.jpg\r\n\r\n" +
                            "Spaces, capitals and punctuation do not matter. PNG, JPG and BMP work.\r\n" +
                            "Best size: 460 x 215 (the same shape as the Steam pack headers). Other sizes are cropped to fit.\r\n");
                }
                catch { }
                return d;
            }
        }

        // moves catalog.json and covers from older versions into .\data (once)
        public static void Migrate()
        {
            try
            {
                string oldCat = Path.Combine(Base, "catalog.json");
                if (File.Exists(oldCat) && !File.Exists(CatalogFile)) File.Move(oldCat, CatalogFile);
                string oldCovers = Path.Combine(Base, "covers");
                if (Directory.Exists(oldCovers))
                {
                    foreach (var f in Directory.GetFiles(oldCovers))
                    {
                        string to = Path.Combine(Covers, Path.GetFileName(f));
                        try { if (!File.Exists(to)) File.Move(f, to); } catch { }
                    }
                    try { if (Directory.GetFileSystemEntries(oldCovers).Length == 0) Directory.Delete(oldCovers); } catch { }
                }
            }
            catch { }
        }

        // data\startup.log: one line per startup step, rewritten on every start
        static bool traceStarted;
        public static void Trace(string step)
        {
            try
            {
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + step + "\r\n";
                if (!traceStarted) { traceStarted = true; File.WriteAllText(Path.Combine(Data, "startup.log"), "Boxguy Launcher " + Assembly.GetExecutingAssembly().GetName().Version + ", " + Environment.OSVersion + ", " + (Environment.Is64BitProcess ? "64-bit" : "32-bit") + "\r\n" + line); }
                else File.AppendAllText(Path.Combine(Data, "startup.log"), line);
            }
            catch { }
        }

        static int logged;
        public static void Log(Exception ex, string where)
        {
            try
            {
                if (logged++ > 20) return; // never flood the disk
                File.AppendAllText(CrashLog, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  [" + where + "]\r\n" + ex + "\r\n\r\n");
            }
            catch { }
        }
    }

    // data\prefs.json: favorites, recently played and the last view and filters
    [DataContract]
    class Prefs
    {
        [DataMember] public List<string> Favorites = new List<string>();
        [DataMember] public List<string> Recent = new List<string>();
        [DataMember] public Dictionary<string, int> Plays = new Dictionary<string, int>(); // how many times each game was started here
        [DataMember] public Dictionary<string, long> LastPlayed = new Dictionary<string, long>(); // when (UTC ticks), per game and per pack
        [DataMember] public Dictionary<string, int> PlaySeconds = new Dictionary<string, int>(); // time spent in it, per game and per pack
        [DataMember] public int Players;
        [DataMember] public bool GamesView;
        [DataMember] public int Filter;
        [DataMember] public int Sort = 2;           // Games view: 0 A-Z, 1 pack, 2 popular, 3 category (popular first)
        [DataMember] public bool SortDefaulted = true; // the switch to Popular as the default was applied (old files lack it)
        [DataMember] public List<string> Categories = new List<string>();
        [DataMember] public bool Fullscreen;
        [DataMember] public bool CatAll;
        [DataMember] public List<string> NotifiedPacks = new List<string>();
        [DataMember] public List<string> AutoSeen = new List<string>();
        [DataMember] public bool ScanCleanupDone;
        [DataMember] public bool NoVotes;
        [DataMember] public List<PlaySession> Sessions = new List<PlaySession>(); // each time a game was played: when and how long (for the Stats charts)
        [DataMember] public List<string> HiddenGames = new List<string>(); // single games kept out of the Games view (still in their pack)
        [DataMember] public int TextSize; // 0 normal, 1 large, 2 larger (reading text only)
        [DataMember] public bool SkipLogo; // the Jackbox Games logo video is moved aside while a pack runs (try-out)
        [DataMember] public List<string> MovedIntros = new List<string>(); // videos moved aside right now (put back after the game, or on the next start)
        [DataMember] public bool NoCard;
        [DataMember] public bool CardDefault11; // 1.1: hardware acceleration was turned back on once (test builds could leave it off) // draw on the processor (Ctrl+Shift+G, or after drawing on the graphics card crashed)
        [DataMember] public bool NoRecs; // the "Good for tonight" row on Games is on unless turned off in Settings
        public bool Recs { get { return !NoRecs; } set { NoRecs = !value; } }
        [DataMember] public bool SkipSplash; // open straight to the launcher, without the box guy's intro // never ask after a game
        [DataMember] public Dictionary<string, int> Votes = new Dictionary<string, int>(); // Loved it +1, Skip next time -1 (after a game) // the one-time cleanup of the first scanner's mistakes has run // packs the scanner already added once (so a pack you remove stays removed)
        [DataMember] public bool SoundsOff;
        [DataMember] public bool NoGoodbyeJump;
        [DataMember] public bool LessMotion;
        [DataMember] public int PackCols; // tiles across in the packs view (0 = automatic)
        // General settings (0 is always the default, because older settings files do not have them)
        [DataMember] public int StartScreen;   // 0 like last time, 1 full screen, 2 window
        [DataMember] public int LaunchView;    // 0 like last time, 1 packs, 2 games
        [DataMember] public int LaunchFilter;  // 0 like last time, 1 all, 2 favorites, 3 recent
        [DataMember] public int StartPlayers;  // 0 like last time, -1 any, n players
        [DataMember] public int SfxCut;        // how much quieter the sound effects are, 0 to 100 (0 = full)
        [DataMember] public int MusicCut;      // the same for the music
        [DataMember] public int PadStyle;      // 0 automatic, 1 Xbox, 2 PlayStation
        [DataMember] public bool HideMissing;  // packs you do not have are left out of the grid
        [DataMember] public bool FamilyFriendly; // the Naughty Pack and its games are left out
        [DataMember] public string GamesFolder; // where the pack folders are (empty: next to the launcher)
        [DataMember] public Dictionary<string, GameEdit> GameEdits = new Dictionary<string, GameEdit>(); // your changes to games
        [DataMember] public string MusicFile;   // the launcher's music (empty: data\music.mp3)
        [DataMember] public int GameCols; // tiles across in the games view (0 = automatic)
        [DataMember] public bool MusicOff;

        public static Prefs Load()
        {
            try
            {
                if (File.Exists(Paths.PrefsFile))
                    using (var s = File.OpenRead(Paths.PrefsFile))
                    {
                        var p = (Prefs)new DataContractJsonSerializer(typeof(Prefs)).ReadObject(s);
                        if (p != null)
                        {
                            if (p.Favorites == null) p.Favorites = new List<string>();
                            if (p.Recent == null) p.Recent = new List<string>();
                            if (p.Categories == null) p.Categories = new List<string>();
                            if (p.NotifiedPacks == null) p.NotifiedPacks = new List<string>();
                            if (p.AutoSeen == null) p.AutoSeen = new List<string>();
                            p.Sort = Math.Max(0, Math.Min(3, p.Sort));
                            if (!p.SortDefaulted) { p.Sort = 2; p.SortDefaulted = true; } // Popular is the default now
                            p.Players = Math.Max(0, Math.Min(16, p.Players));
                            p.Filter = Math.Max(0, Math.Min(2, p.Filter));
                            return p;
                        }
                    }
            }
            catch (Exception ex) { Paths.Log(ex, "prefs load"); }
            return new Prefs();
        }

        public void Save()
        {
            try
            {
                string tmp = Paths.PrefsFile + ".tmp";
                using (var s = File.Create(tmp)) new DataContractJsonSerializer(typeof(Prefs)).WriteObject(s, this);
                if (File.Exists(Paths.PrefsFile)) File.Delete(Paths.PrefsFile);
                File.Move(tmp, Paths.PrefsFile);
            }
            catch (Exception ex) { Paths.Log(ex, "prefs save"); }
        }
    }

    static class Search
    {
        public static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s.ToLowerInvariant()) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }
    }

    static class Data
    {
        static Game G(string n, string d) { return new Game(n, d); }
        static Pack P(string name, string shortName, string folder, string exe, string steam, string desc, params Game[] games)
        {
            return new Pack { Name = name, Short = shortName, Folder = folder, Exe = exe, Res = folder, Steam = steam, Desc = desc, Games = games, NormName = Search.Norm(name + " " + shortName), BuiltinKey = folder };
        }

        public static Pack[] All()
        {
            return new[] {
                P("The Jackbox Party Pack", "Party Pack 1", "1", "The Jackbox Party Pack.exe", "https://store.steampowered.com/app/331670/",
                  "The one that started it all. Bluff your friends, draw terrible pictures and test your trivia smarts, all from the phones in your pocket.",
                  G("You Don't Know Jack 2015", "The irreverent trivia show where wrong answers get roasted"),
                  G("Drawful", "Draw weird prompts, then fool everyone with fake titles"),
                  G("Word Spud", "Build silly word chains while the room votes on each link"),
                  G("Lie Swatter", "Swat the lies in fast true or false trivia"),
                  G("Fibbage XL", "Bluff with fake answers to weird but true trivia")),
                P("The Jackbox Party Pack 2", "Party Pack 2", "2", "The Jackbox Party Pack 2.exe", "https://store.steampowered.com/app/397460/",
                  "Five more party games, from the comedy showdown Quiplash XL to sound effect battles, drawing auctions and a bomb defusing team puzzle.",
                  G("Fibbage 2", "More bluffing with fake answers to strange true facts"),
                  G("Earwax", "Pick sound effects that answer prompts in the funniest way"),
                  G("Bidiots", "Draw art, then bid on mystery masterpieces at auction"),
                  G("Quiplash XL", "Head to head joke answers, and the crowd picks the winner"),
                  G("Bomb Corp.", "Work together to defuse bombs by following the rules")),
                P("The Jackbox Party Pack 3", "Party Pack 3", "3", "The Jackbox Party Pack 3.exe", "https://store.steampowered.com/app/434170/",
                  "A fan favorite with Quiplash 2, the deadly trivia of Trivia Murder Party, poll guessing, T-shirt design battles and a sneaky hunt for the faker.",
                  G("Quiplash 2", "Write the funniest answer to prompts in joke duels"),
                  G("Trivia Murder Party", "Answer trivia or face deadly minigames in a killer hotel"),
                  G("Guesspionage", "Guess what percent of people do weird things"),
                  G("Tee K.O.", "Draw and write slogans, then combine them into battling shirts"),
                  G("Fakin' It", "Everyone gets a secret task except the faker. Find them")),
                P("The Jackbox Party Pack 4", "Party Pack 4", "4", "The Jackbox Party Pack 4.exe", "https://store.steampowered.com/app/610180/",
                  "Bluff your way through Fibbage 3, twist what your friends say into internet comments, go on monster dates, settle silly debates and draw a town together.",
                  G("Fibbage 3", "The bluffing trivia classic, plus a mode all about you"),
                  G("Survive the Internet", "Twist answers into terrible out of context internet posts"),
                  G("Monster Seeking Monster", "Text and date as monsters with secret powers"),
                  G("Bracketeering", "Bet on which silly answers win a bracket tournament"),
                  G("Civic Doodle", "Take turns adding to town murals in a drawing battle")),
                P("The Jackbox Party Pack 5", "Party Pack 5", "5", "The Jackbox Party Pack 5.exe", "https://store.steampowered.com/app/774461/",
                  "Classic trivia meets rap battles, silly invention pitches, room splitting hypotheticals and a chaotic alien arena.",
                  G("You Don't Know Jack: Full Stream", "The sarcastic trivia show, built for streaming"),
                  G("Split the Room", "Finish odd hypotheticals so they divide the group evenly"),
                  G("Mad Verse City", "Write rhymes for giant robots in rap battles"),
                  G("Patently Stupid", "Draw and pitch inventions that solve silly problems"),
                  G("Zeeple Dome", "Fling yourself at aliens in a physics arena battle")),
                P("The Jackbox Party Pack 6", "Party Pack 6", "6", "The Jackbox Party Pack 6.exe", "https://store.steampowered.com/app/1005300/",
                  "Survive another round of Trivia Murder Party, find out what your friends really think of you, write jokes, invent definitions and catch the alien in the crew.",
                  G("Trivia Murder Party 2", "More deadly trivia and more twisted minigames"),
                  G("Role Models", "Find out which role each friend fits, then argue about it"),
                  G("Joke Boat", "Write jokes from prompts and perform them on a cruise"),
                  G("Dictionarium", "Invent definitions for made up words and vote"),
                  G("Push the Button", "Find the aliens hidden among your spaceship crew")),
                P("The Jackbox Party Pack 7", "Party Pack 7", "7", "The Jackbox Party Pack 7.exe", "https://store.steampowered.com/app/1211630/",
                  "Quiplash 3 leads a pack of family chore chaos, champion drawing duels, improvised slideshow talks and describing things with a tiny vocabulary.",
                  G("Quiplash 3", "The joke duel game, now with a clay art makeover"),
                  G("The Devils and the Details", "A family of devils juggles chores together in chaos"),
                  G("Champ'd Up", "Draw champions and battle them in silly categories"),
                  G("Talking Points", "Improvise a talk while a partner picks your slides"),
                  G("Blather 'Round", "Describe a thing using only a tiny list of words")),
                P("The Jackbox Party Pack 8", "Party Pack 8", "8", "The Jackbox Party Pack 8.exe", "https://store.steampowered.com/app/1552350/",
                  "Animated doodles, a giant trivia wheel, job interviews built from words other players wrote, group opinion polls and murder mysteries hidden in drawings.",
                  G("Drawful Animate", "Drawful with two frame animated doodles"),
                  G("The Wheel of Enormous Proportions", "Earn trivia slices on a giant wheel of fortune"),
                  G("Job Job", "Answer interview questions with words other players wrote"),
                  G("The Poll Mine", "Guess how your team ranked answers to escape a mine"),
                  G("Weapons Drawn", "Hide letters in drawings to commit and solve murders")),
                P("The Jackbox Party Pack 9", "Party Pack 9", "9", "The Jackbox Party Pack 9.exe", "https://store.steampowered.com/app/1850960",
                  "Fibbage 4 returns with fresh lies, joined by a reality show elimination game, a junk shop adventure, a game of guessing ratings and a fast sorting trivia game.",
                  G("Fibbage 4", "The bluffing trivia classic returns with fresh lies"),
                  G("Roomerang", "Survive a reality show by playing your assigned role"),
                  G("Junktopia", "Turned into frogs, sell junk with made up backstories"),
                  G("Nonsensory", "Draw or write clues that land on a number on a scale"),
                  G("Quixort", "Sort falling answers into the right order as a team")),
                P("The Jackbox Party Pack 10", "Party Pack 10", "10", "The Jackbox Party Pack 10.exe", "https://store.steampowered.com/app/2216830",
                  "Design shirts for battle in Tee K.O. 2, type a group message with no delete key, answer trivia across time, play a hypnotized character and make music with your phone.",
                  G("Tee K.O. 2", "The shirt design battle returns with new drawing tools"),
                  G("FixyText", "Type a group message together, with no delete key"),
                  G("Timejinx", "Guess when things happened in time travel trivia"),
                  G("Hypnotorious", "Play a hypnotized identity and find your group"),
                  G("Dodo Re Mi", "Your phone becomes the instrument in a music game")),
                P("The Jackbox Party Pack 11", "Party Pack 11", "11", "The Jackbox Party Pack 11.exe", "https://store.steampowered.com/app/3364070",
                  "Five brand new games. Team trivia in a world full of monsters, wrecking wholesome jokes, making sounds with your phone microphone, cookie drawings and social sleuthing.",
                  G("Legends of Trivia", "Team trivia against monsters in a fantasy world"),
                  G("Doominate", "Wreck wholesome jokes to win over the crowd"),
                  G("Hear Say", "Use your phone microphone to make sounds for prompts"),
                  G("Cookie Haus", "A sweet drawing game full of kooky cookie creations"),
                  G("Suspectives", "Sleuth through social clues to find the suspect")),
                P("The Jackbox Party Pack 12", "Party Pack 12", "12", "The Jackbox Party Pack 12.exe", "https://store.steampowered.com/app/4199960",
                  "Five new games about getting to know your friends. Goofy greeting cards, warped selfies, silly debates where you switch sides, team trivia and finishing each other's thoughts.",
                  G("We Forgot a Card", "Write greeting cards for unusual occasions, then go head to head"),
                  G("Hyperface", "Warp a selfie or stock photo to answer a prompt"),
                  G("Debate and Switch", "Argue a silly side while the room moves to the one they back"),
                  G("Idol Factions", "Two teams race to sort words into the right categories"),
                  G("MegaPals", "Type as many answers as you can and try to match your friends")),
                P("The Jackbox Naughty Pack", "Naughty Pack", "N", "The Jackbox Naughty Pack.exe", "https://store.steampowered.com/app/2652000",
                  "An adults only pack with a spicy social deduction game, a cheeky drawing game and a presentation game about the most ridiculous questions in life. Mature content.",
                  G("Fakin' It All Night Long", "The faker hunt returns with spicier secret tasks"),
                  G("Dirty Drawful", "Drawful with naughty prompts"),
                  G("Let Me Finish", "Give presentations on ridiculous questions")),
            };
        }
    }

    // =====================================================================
    // Look
    // =====================================================================
    static class C
    {
        public static readonly Color Bg = Color.FromArgb(22, 16, 42);
        public static readonly Color Panel = Color.FromArgb(36, 28, 64);
        public static readonly Color Panel2 = Color.FromArgb(48, 38, 84);
        public static readonly Color Pink = Color.FromArgb(255, 60, 142);
        public static readonly Color Purple = Color.FromArgb(120, 60, 220);
        public static readonly Color Yellow = Color.FromArgb(255, 210, 63);
        public static readonly Color Teal = Color.FromArgb(40, 205, 190);
        public static readonly Color Orange = Color.FromArgb(255, 128, 48);
        public static readonly Color Text = Color.White;
        public static readonly Color Soft = Color.FromArgb(214, 206, 240);
        public static readonly Color Muted = Color.FromArgb(150, 140, 185);
        public static readonly Color Ink = Color.FromArgb(40, 22, 60);
        public static readonly Color[] Chips = { Pink, Purple, Yellow, Teal, Orange };
        public static Color Lerp(Color a, Color b, float k)
        {
            k = k < 0 ? 0 : k > 1 ? 1 : k;
            return Color.FromArgb((int)(a.A + (b.A - a.A) * k), (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }
        public static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c.R, c.G, c.B); }
    }

    // Font pair: Supria for the characters it has, a system font for the rest
    class TF : IDisposable
    {
        static int nextId;
        public readonly int Id = ++nextId;
        public Font P, F; public float AscP, AscF, LineH; public bool PrimaryIsSupria;
        public void Dispose() { if (P != F) P.Dispose(); F.Dispose(); }
        public static bool Has(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || " !,-.?".IndexOf(c) >= 0;
        }
        // looking a font up by its name searches every installed font (slow with many fonts): each family once only
        static readonly Dictionary<string, FontFamily> families = new Dictionary<string, FontFamily>();
        static readonly Dictionary<string, float> ascents = new Dictionary<string, float>();
        static FontFamily Family(string name)
        {
            FontFamily f;
            if (!families.TryGetValue(name, out f)) { try { f = new FontFamily(name); } catch { f = FontFamily.GenericSansSerif; } families[name] = f; }
            return f;
        }
        public TF(FontFamily fam, string fallback, float px, FontStyle fbStyle)
        {
            var fbFam = Family(fallback);
            F = new Font(fbFam, px, fbFam.IsStyleAvailable(fbStyle) ? fbStyle : FontStyle.Regular, GraphicsUnit.Pixel);
            P = fam != null ? new Font(fam, px, FontStyle.Regular, GraphicsUnit.Pixel) : F;
            PrimaryIsSupria = fam != null;
            AscP = fam != null ? px * Asc(fam, FontStyle.Regular) : px * Asc(fbFam, F.Style);
            AscF = px * Asc(fbFam, F.Style);
            LineH = px * 1.25f;
        }
        // the font's ascent for 1 pixel of size (the same for every size, so worked out once per font)
        static float Asc(FontFamily ff, FontStyle st)
        {
            string key = ff.Name + "|" + (int)st;
            float a;
            if (ascents.TryGetValue(key, out a)) return a;
            try
            {
                if (!ff.IsStyleAvailable(st)) st = FontStyle.Regular;
                a = (float)ff.GetCellAscent(st) / ff.GetEmHeight(st);
            }
            catch { a = 0.95f; }
            ascents[key] = a; return a;
        }
        public bool AllPrimary(string s)
        {
            if (!PrimaryIsSupria) return true;
            foreach (var c in s) if (!Has(c)) return false;
            return true;
        }
    }

    static class Draw
    {
        static readonly StringFormat Typo = MakeTypo();
        static StringFormat MakeTypo()
        {
            var f = (StringFormat)StringFormat.GenericTypographic.Clone();
            f.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            return f;
        }

        static IEnumerable<KeyValuePair<string, bool>> Runs(TF tf, string s)
        {
            if (!tf.PrimaryIsSupria) { yield return new KeyValuePair<string, bool>(s, true); yield break; }
            int i = 0;
            while (i < s.Length)
            {
                bool prim = TF.Has(s[i]);
                int j = i + 1;
                while (j < s.Length && TF.Has(s[j]) == prim) j++;
                yield return new KeyValuePair<string, bool>(s.Substring(i, j - i), prim);
                i = j;
            }
        }

        // ---- caches: text is measured and rendered once, then reused every frame
        public static float Scale = 1f;
        static readonly Bitmap measureBmp = new Bitmap(1, 1);
        static readonly Graphics mg = MakeMeasure();
        static Graphics MakeMeasure() { var g = Gfx.Open(measureBmp); g.TextRenderingHint = TextRenderingHint.AntiAlias; return g; }
        static readonly Dictionary<string, float> widths = new Dictionary<string, float>();
        static readonly Dictionary<int, Dictionary<string, float>> textW = new Dictionary<int, Dictionary<string, float>>(); // text widths by font
        class TextImg { public Bitmap Bmp; public float PadL, PadT; public long LastUse; }
        static long useClock;
        static int Q(int v) { v = v & 0xF8; return v | (v >> 5); }

        // drops the least recently used half instead of everything, so what is on screen stays ready
        static void TrimTextCache()
        {
            var all = texts.SelectMany(d => d.Value.Select(kv => new { K = d.Key, S = kv.Key, T = kv.Value })).OrderBy(x => x.T.LastUse).Take(textCount / 2).ToList();
            foreach (var x in all) { x.T.Bmp.Dispose(); texts[x.K].Remove(x.S); textCount--; }
        }
        // looked up by font and color first, then by the text itself: no new key string for every text on every frame
        static readonly Dictionary<long, Dictionary<string, TextImg>> texts = new Dictionary<long, Dictionary<string, TextImg>>();
        static int textCount;
        static readonly Dictionary<string, KeyValuePair<Bitmap, float>> blocks = new Dictionary<string, KeyValuePair<Bitmap, float>>();
        static readonly ImageAttributes fadeAttr = new ImageAttributes();

        public static void ClearTextCache()
        {
            foreach (var d in texts.Values) foreach (var t in d.Values) t.Bmp.Dispose();
            texts.Clear(); textCount = 0;
            foreach (var b in blocks.Values) b.Key.Dispose();
            blocks.Clear();
        }

        public static float W(Gfx g, TF tf, string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            Dictionary<string, float> byFont;
            if (!textW.TryGetValue(tf.Id, out byFont)) textW[tf.Id] = byFont = new Dictionary<string, float>();
            float w;
            if (byFont.TryGetValue(s, out w)) return w;
            w = 0;
            foreach (var r in Runs(tf, s)) w += mg.MeasureString(r.Key, r.Value ? tf.P : tf.F, PointF.Empty, Typo).Width;
            if (byFont.Count > 3000) byFont.Clear();
            byFont[s] = w;
            return w;
        }

        // copies a cached image so that it lands exactly on screen pixels (sharp and fast), with optional fade
        static void Blit(Gfx g, Bitmap bmp, float lx, float ly, float alpha)
        {
            var el = g.Elements;
            bool axisAligned = Math.Abs(el[1]) < 1e-4f && Math.Abs(el[2]) < 1e-4f;
            if (axisAligned && Math.Abs(el[0] - Scale) < 1e-3f && Math.Abs(el[3] - Scale) < 1e-3f)
            {
                g.BlitPixels(bmp, (int)Math.Round(el[0] * lx + el[4]), (int)Math.Round(el[3] * ly + el[5]), alpha, fadeAttr);
                return;
            }
            var dest = new RectangleF(lx, ly, bmp.Width / Scale, bmp.Height / Scale);
            if (alpha >= 0.998f) g.DrawImage(bmp, dest);
            else { Gfx.SetAlpha(fadeAttr, alpha); g.DrawImage(bmp, Rectangle.Round(dest), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, fadeAttr); }
        }

        public static void Txt(Gfx g, TF tf, string s, Color c, float x, float y)
        {
            if (string.IsNullOrEmpty(s) || c.A == 0) return;
            var el = g.Elements;
            if (Math.Abs(el[1]) > 1e-4f || Math.Abs(el[2]) > 1e-4f) { TxtVector(g, tf, s, c, x, y); return; }
            // colors rounded to 32 levels per channel: invisible to the eye, keeps the cache small during fades
            c = Color.FromArgb(c.A, Q(c.R), Q(c.G), Q(c.B));
            long fk = ((long)tf.Id << 32) | (uint)((c.R << 16) | (c.G << 8) | c.B);
            Dictionary<string, TextImg> bucket;
            if (!texts.TryGetValue(fk, out bucket)) texts[fk] = bucket = new Dictionary<string, TextImg>();
            TextImg ti;
            if (!bucket.TryGetValue(s, out ti))
            {
                float w = W(g, tf, s);
                float padL = 3, padT = tf.LineH * 0.4f;
                int bw = Math.Max(1, (int)Math.Ceiling((w + padL * 2 + tf.P.Size * 0.15f) * Scale));
                int bh = Math.Max(1, (int)Math.Ceiling((tf.LineH + padT * 2) * Scale));
                var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bmp))
                {
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    bg.ScaleTransform(Scale, Scale);
                    TxtVector(bg, tf, s, Color.FromArgb(255, c), padL, padT);
                }
                if (textCount > 900) TrimTextCache();
                bucket[s] = ti = new TextImg { Bmp = bmp, PadL = padL, PadT = padT }; textCount++;
            }
            ti.LastUse = ++useClock;
            Blit(g, ti.Bmp, x - ti.PadL, y - ti.PadT, c.A / 255f);
        }

        // wrapped paragraph, cached the same way; returns its height
        public static float Block(Gfx g, Font f, string s, Color c, float x, float y, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = f.GetHashCode() + "|" + f.Name + f.Size + "|" + width + "|" + c.R + "," + c.G + "," + c.B + "|" + s;
            KeyValuePair<Bitmap, float> b;
            if (!blocks.TryGetValue(key, out b))
            {
                float h = Math.Min(maxH, mg.MeasureString(s, f, (int)width).Height);
                var bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling((width + 4) * Scale)), Math.Max(1, (int)Math.Ceiling((h + 6) * Scale)), PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bmp))
                {
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    bg.ScaleTransform(Scale, Scale);
                    using (var br = new SolidBrush(Color.FromArgb(255, c))) bg.DrawString(s, f, br, new RectangleF(0, 0, width, h + 4));
                }
                if (blocks.Count > 60) { foreach (var v in blocks.Values) v.Key.Dispose(); blocks.Clear(); }
                blocks[key] = b = new KeyValuePair<Bitmap, float>(bmp, h);
            }
            if (c.A > 0) Blit(g, b.Key, x, y, c.A / 255f);
            return b.Value;
        }

        // A paragraph in the brand font, where only the characters it does not have (like ' : ( ) &) use the
        // backup font, on the same baseline. (Switching the whole paragraph for one apostrophe looked inconsistent.)
        static List<List<KeyValuePair<string, bool>>> MixedLines(TF tf, string s, float width, out float lineH)
        {
            lineH = tf.LineH;
            Func<string, bool, float> mw = (r, prim) => r.Length == 0 ? 0 : mg.MeasureString(r, prim ? tf.P : tf.F, new PointF(0, 0), Typo).Width;
            Func<string, List<KeyValuePair<string, bool>>> runs = w =>
            {
                var l = new List<KeyValuePair<string, bool>>(); var sb = new StringBuilder(); bool cur = true;
                foreach (var ch in w)
                {
                    bool pr = !tf.PrimaryIsSupria || TF.Has(ch);
                    if (sb.Length > 0 && pr != cur) { l.Add(new KeyValuePair<string, bool>(sb.ToString(), cur)); sb.Clear(); }
                    cur = pr; sb.Append(ch);
                }
                if (sb.Length > 0) l.Add(new KeyValuePair<string, bool>(sb.ToString(), cur));
                return l;
            };
            float space = mw(" ", true);
            var lines = new List<List<KeyValuePair<string, bool>>>(); var line = new List<KeyValuePair<string, bool>>(); float lw = 0;
            foreach (var word in s.Replace("\r", "").Split(' '))
            {
                if (word.Length == 0) continue;
                var wr = runs(word); float ww = wr.Sum(r => mw(r.Key, r.Value));
                if (line.Count > 0 && lw + space + ww > width) { lines.Add(line); line = new List<KeyValuePair<string, bool>>(); lw = 0; }
                if (line.Count > 0) { line.Add(new KeyValuePair<string, bool>(" ", true)); lw += space; }
                line.AddRange(wr); lw += ww;
            }
            if (line.Count > 0) lines.Add(line);
            return lines;
        }
        public static float MixedHeight(TF tf, string s, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = "mh|" + tf.Id + "|" + width + "|" + s;
            float h;
            if (widths.TryGetValue(key, out h)) return h;
            float lh; var lines = MixedLines(tf, s, width, out lh);
            int maxLines = Math.Max(1, (int)Math.Floor(maxH / lh + 0.01f));
            h = Math.Min(lines.Count, maxLines) * lh;
            widths[key] = h;
            return h;
        }
        public static float MixedBlock(Gfx g, TF tf, string s, Color c, float x, float y, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = "mb|" + tf.Id + "|" + width + "|" + maxH + "|" + c.R + "," + c.G + "," + c.B + "|" + s;
            KeyValuePair<Bitmap, float> b;
            if (!blocks.TryGetValue(key, out b))
            {
                float lh; var lines = MixedLines(tf, s, width, out lh);
                int maxLines = Math.Max(1, (int)Math.Floor(maxH / lh + 0.01f));
                int n = Math.Min(lines.Count, maxLines);
                float h = n * lh;
                var bmp = new Bitmap(Math.Max(1, (int)Math.Ceiling((width + 6) * Scale)), Math.Max(1, (int)Math.Ceiling((h + 8) * Scale)), PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bmp))
                using (var br = new SolidBrush(Color.FromArgb(255, c)))
                {
                    bg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    bg.ScaleTransform(Scale, Scale);
                    for (int i = 0; i < n; i++)
                    {
                        float cx = 0;
                        bool last = i == n - 1 && lines.Count > n;
                        var ln = lines[i];
                        if (last) ln = new List<KeyValuePair<string, bool>>(ln) { new KeyValuePair<string, bool>("...", true) }; // more text than fits
                        foreach (var r in ln)
                        {
                            var f = r.Value ? tf.P : tf.F;
                            float dy = r.Value ? 0 : tf.AscP - tf.AscF; // same baseline for both fonts
                            bg.DrawString(r.Key, f, br, cx, i * lh + dy, Typo);
                            cx += mg.MeasureString(r.Key, f, new PointF(0, 0), Typo).Width;
                        }
                    }
                }
                if (blocks.Count > 60) { foreach (var v in blocks.Values) v.Key.Dispose(); blocks.Clear(); }
                blocks[key] = b = new KeyValuePair<Bitmap, float>(bmp, h);
            }
            if (c.A > 0) Blit(g, b.Key, x, y, c.A / 255f);
            return b.Value;
        }

        public static float BlockHeight(Font f, string s, float width, float maxH)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string key = "h|" + f.Name + f.Size + "|" + width + "|" + s;
            float h;
            if (widths.TryGetValue(key, out h)) return h;
            h = Math.Min(maxH, mg.MeasureString(s, f, (int)width).Height);
            widths[key] = h;
            return h;
        }

        public static void ImageAt(Gfx g, Bitmap bmp, float x, float y, float alpha) { Blit(g, bmp, x, y, alpha); }

        // for things that move slowly (box guy, stripes): smooth sub-pixel placement instead of snapping
        public static void ImageSmooth(Gfx g, Bitmap bmp, float x, float y)
        {
            var im = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(bmp, new RectangleF(x, y, bmp.Width / Scale, bmp.Height / Scale));
            g.InterpolationMode = im;
        }

        static void TxtVector(Gfx g, TF tf, string s, Color c, float x, float y)
        {
            float baseline = y + (tf.LineH - tf.P.Size) / 2 + tf.AscP;
            using (var b = new SolidBrush(c))
                foreach (var r in Runs(tf, s))
                {
                    var f = r.Value ? tf.P : tf.F;
                    float asc = r.Value ? tf.AscP : tf.AscF;
                    g.DrawString(r.Key, f, b, x, baseline - asc, Typo);
                    x += g.MeasureString(r.Key, f, PointF.Empty, Typo).Width;
                }
        }

        public static void Center(Gfx g, TF tf, string s, Color c, RectangleF box)
        {
            float w = W(g, tf, s);
            Txt(g, tf, s, c, box.X + (box.Width - w) / 2, box.Y + (box.Height - tf.LineH) / 2);
        }

        public static void Right(Gfx g, TF tf, string s, Color c, float right, float y)
        {
            Txt(g, tf, s, c, right - W(g, tf, s), y);
        }

        public static void Fit(Gfx g, TF tf, string s, Color c, float x, float y, float maxW)
        {
            Txt(g, tf, FitText(g, tf, s, maxW), c, x, y);
        }

        public static string FitText(Gfx g, TF tf, string s, float maxW)
        {
            if (W(g, tf, s) <= maxW) return s;
            while (s.Length > 1 && W(g, tf, s + "...") > maxW) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd() + "...";
        }

        public static GraphicsPath RR(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); Gfx.MarkRR(p, r, 0); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            Gfx.MarkRR(p, r, d / 2);
            return p;
        }

        public static RectangleF Grow(RectangleF r, float s)
        {
            float w = r.Width * s, h = r.Height * s;
            return new RectangleF(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
        }

        public static RectangleF Lerp(RectangleF a, RectangleF b, float k)
        {
            return new RectangleF(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Width + (b.Width - a.Width) * k, a.Height + (b.Height - a.Height) * k);
        }

        public static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        public static float EaseOut(float x) { x = Clamp01(x); return 1 - (1 - x) * (1 - x) * (1 - x); }
        public static float EaseInOut(float x) { x = Clamp01(x); return x < 0.5f ? 4 * x * x * x : 1 - (float)Math.Pow(-2 * x + 2, 3) / 2; }
        public static float EaseBack(float x)
        {
            x = Clamp01(x); const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * (float)Math.Pow(x - 1, 3) + c1 * (float)Math.Pow(x - 1, 2);
        }
    }

    // =====================================================================
    // Windows helpers
    // =====================================================================
    // Jackbox's own game and pack list, read from the Megapicker and kept in data\games\covers\catalog.txt.
    // Used for games and packs the launcher does not know yet (new packs in the future).
    static class MpCatalog
    {
        public class G { public string Title, Norm, Desc; public string[] Types = new string[0]; public bool Solo, Team; public int Min, Max, Minutes; public int[] Products = new int[0]; }
        public class P { public int Id; public string Title, Type, SteamId; public DateTime Release; }
        public static List<G> Games = new List<G>();
        public static List<P> Packs = new List<P>();
        public static string File { get { return Path.Combine(MegapickerArt.ArtDir, "catalog.txt"); } }
        static Dictionary<string, G> byNorm = new Dictionary<string, G>();

        static readonly Dictionary<string, string> typeNames = new Dictionary<string, string>
        { {"trivia","Trivia"}, {"drawing","Drawing"}, {"writing","Writing"}, {"sound","Sound"}, {"puzzle","Puzzle"}, {"deception","Deception"},
          {"strategy","Strategy"}, {"rolePlay","Role Play"}, {"speaking","Speaking"}, {"action","Action"} };

        public static string[] TagsOf(G g)
        {
            var t = g.Types.Select(x => typeNames.ContainsKey(x) ? typeNames[x] : x).ToList();
            if (g.Solo) t.Add("Solo Play");
            if (g.Team) t.Add("Team Play");
            return t.ToArray();
        }

        public static G Find(string norm)
        {
            G g;
            if (byNorm.TryGetValue(norm, out g)) return g;
            if (norm == "quiplashxl" && byNorm.TryGetValue("quiplash", out g)) return g;
            return null;
        }

        public static P PackForSteam(string steamId) { return Packs.FirstOrDefault(x => x.SteamId == steamId); }
        public static List<G> GamesOf(int productId) { return Games.Where(x => x.Products.Contains(productId)).ToList(); }

        // ---- reading Jackbox's catalog out of main.js
        static string Esc(string v) { return (v ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " "); }
        static string Unjs(string v)
        {
            return System.Text.RegularExpressions.Regex.Replace(v ?? "", @"\\u([0-9a-fA-F]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString())
                .Replace("\\\"", "\"").Replace("\\'", "'").Replace("\\n", " ");
        }

        public static void Extract(string mainJs)
        {
            var sb = new StringBuilder();
            var RX = new Func<string, string, string>((text, pat) => { var m = System.Text.RegularExpressions.Regex.Match(text, pat); return m.Success ? m.Groups[1].Value : ""; });
            var starts = System.Text.RegularExpressions.Regex.Matches(mainJs, "\\{id:(\\d+),title:\"((?:[^\"\\\\]|\\\\.)*)\",");
            for (int i = 0; i < starts.Count; i++)
            {
                var m = starts[i];
                int end = i + 1 < starts.Count ? starts[i + 1].Index : Math.Min(mainJs.Length, m.Index + 6000);
                string e = mainJs.Substring(m.Index, Math.Min(end - m.Index, 6000));
                string title = Unjs(m.Groups[2].Value);
                string type = RX(e, "^\\{id:\\d+,title:\"(?:[^\"\\\\]|\\\\.)*\",type:\"(\\w+)\"");
                if (type.Length > 0)
                {
                    // a product: pack, standalone game, bundle or soundtrack
                    string sid = RX(e, "steamId:([0-9.e]+)");
                    long sidN; double sidD;
                    if (!long.TryParse(sid, out sidN) && double.TryParse(sid, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sidD)) sidN = (long)sidD; // 2652e3
                    sb.Append("P\t").Append(m.Groups[1].Value).Append('\t').Append(Esc(title)).Append('\t').Append(type).Append('\t').Append(sidN)
                      .Append('\t').Append(RX(e, "releaseDate:\"([^\"]+)\"")).Append("\n");
                    continue;
                }
                if (e.IndexOf("minPlayerCount", StringComparison.Ordinal) < 0) continue; // not a game
                string types = string.Join(",", System.Text.RegularExpressions.Regex.Matches(RX(e, "types:\\[([^\\]]*)\\]"), "\"(\\w+)\"").Cast<System.Text.RegularExpressions.Match>().Select(x => x.Groups[1].Value).ToArray());
                string feats = RX(e, "features:\\[([^\\]]*)\\]");
                sb.Append("G\t").Append(Esc(title)).Append('\t').Append(types).Append('\t').Append(feats.Contains("\"singlePlayer\"") ? 1 : 0)
                  .Append('\t').Append(feats.Contains("\"teamWork\"") ? 1 : 0).Append('\t').Append(RX(e, "minPlayerCount:(\\d+)")).Append('\t').Append(RX(e, "maxPlayerCount:(\\d+)"))
                  .Append('\t').Append(RX(e, "duration:(\\d+)")).Append('\t').Append(RX(e, "products:\\[([\\d,]*)\\]"))
                  .Append('\t').Append(Esc(Unjs(RX(e, "description:\\{en:\"((?:[^\"\\\\]|\\\\.)*)\"")))).Append("\n");
            }
            Directory.CreateDirectory(MegapickerArt.ArtDir);
            System.IO.File.WriteAllText(File, sb.ToString(), new UTF8Encoding(false));
        }

        public static void Load()
        {
            var games = new List<G>(); var packs = new List<P>(); var map = new Dictionary<string, G>();
            try
            {
                if (System.IO.File.Exists(File))
                    foreach (var line in System.IO.File.ReadAllLines(File))
                    {
                        var f = line.Split('\t');
                        int n;
                        if (f[0] == "G" && f.Length >= 10)
                        {
                            var g = new G { Title = f[1], Norm = Search.Norm(f[1]), Types = f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                                Solo = f[3] == "1", Team = f[4] == "1", Desc = f[9],
                                Products = f[8].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out n) ? n : -1).ToArray() };
                            int.TryParse(f[5], out g.Min); int.TryParse(f[6], out g.Max); int.TryParse(f[7], out g.Minutes);
                            games.Add(g);
                            if (!map.ContainsKey(g.Norm)) map[g.Norm] = g;
                        }
                        else if (f[0] == "P" && f.Length >= 6)
                        {
                            var p = new P { Title = f[2], Type = f[3], SteamId = f[4] };
                            int.TryParse(f[1], out p.Id);
                            DateTime.TryParse(f[5], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal, out p.Release);
                            packs.Add(p);
                        }
                    }
            }
            catch (Exception ex) { Paths.Log(ex, "megapicker catalog"); }
            Games = games; Packs = packs; byNorm = map;
        }
    }

    // Game art from the user's own Jackbox Megapicker install: its app.asar holds a background and a logo
    // for every game. They are combined into one tile picture per game in data\games\covers.
    static class MegapickerArt
    {
        // data\games\covers (it was data\games\megapicker before: moved over once, so nothing is made again)
        static bool artMoved;
        public static string ArtDir
        {
            get
            {
                string d = Path.Combine(Paths.GameArt, "covers");
                if (!artMoved)
                {
                    artMoved = true;
                    try
                    {
                        string old = Path.Combine(Paths.GameArt, "megapicker");
                        if (Directory.Exists(old) && !Directory.Exists(d)) { Directory.Move(old, d); Paths.Trace("game art folder renamed: megapicker -> covers"); }
                        else if (Directory.Exists(old) && Directory.Exists(d))
                        {
                            foreach (var f in Directory.GetFiles(old)) { string t = Path.Combine(d, Path.GetFileName(f)); if (!File.Exists(t)) File.Move(f, t); }
                            if (Directory.GetFileSystemEntries(old).Length == 0) Directory.Delete(old);
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "rename game art folder"); }
                }
                return d;
            }
        }

        public static string FindAsar(string baseDir)
        {
            var cands = new List<string>();
            try
            {
                string hint = Path.Combine(Paths.Data, "megapicker.txt"); // optional: path written by the user
                if (File.Exists(hint)) cands.Add(File.ReadAllText(hint).Trim().Trim('"'));
            }
            catch { }
            const string rel = @"steamapps\common\The Jackbox Megapicker\resources\app.asar";
            var libs = new List<string>();
            foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
                foreach (var name in new[] { "SteamPath", "InstallPath" })
                    try { var v = Microsoft.Win32.Registry.GetValue(key, name, null) as string; if (!string.IsNullOrEmpty(v)) libs.Add(v.Replace('/', '\\')); } catch { }
            libs.Add(@"C:\Program Files (x86)\Steam");
            foreach (var lib in libs.ToArray())
            {
                try
                {
                    string vdf = Path.Combine(lib, @"steamapps\libraryfolders.vdf");
                    if (!File.Exists(vdf)) continue;
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch { }
            }
            foreach (var lib in libs) cands.Add(Path.Combine(lib, rel));
            cands.Add(Path.Combine(baseDir, @"The Jackbox Megapicker\resources\app.asar"));
            cands.Add(Path.Combine(baseDir, @"Megapicker\resources\app.asar"));
            foreach (var c in cands) try { if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c; } catch { }
            return null;
        }

        // true when the pictures are missing or the Megapicker changed since the last import
        public static bool NeedsImport(string asar)
        {
            try
            {
                if (!File.Exists(Path.Combine(ArtDir, "catalog.txt"))) return true; // older copies lack Jackbox's game list
                string stamp = Path.Combine(ArtDir, "source.txt");
                string now = asar + "|" + new FileInfo(asar).Length + "|" + File.GetLastWriteTimeUtc(asar).Ticks;
                return !File.Exists(stamp) || File.ReadAllText(stamp) != now;
            }
            catch { return true; }
        }

        static string Norm(string s) { return Search.Norm(s); }

        // returns how many game pictures were written
        public static int Import(string asar, List<string> ourGames)
        {
            Directory.CreateDirectory(ArtDir);
            int written = 0;
            using (var fs = new FileStream(asar, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var head = new byte[16];
                fs.Read(head, 0, 16);
                long hs = BitConverter.ToUInt32(head, 4), jl = BitConverter.ToUInt32(head, 12);
                if (jl <= 0 || jl > 50000000) throw new InvalidDataException("not an app.asar file");
                var hj = new byte[jl]; fs.Read(hj, 0, (int)jl);
                string header = Encoding.UTF8.GetString(hj);
                long dataBase = 8 + hs;
                Func<string, byte[]> file = name =>
                {
                    var m = System.Text.RegularExpressions.Regex.Match(header, "\"" + System.Text.RegularExpressions.Regex.Escape(name) + "\":\\{\"size\":(\\d+),\"offset\":\"(\\d+)\"");
                    if (!m.Success) return null;
                    int size = int.Parse(m.Groups[1].Value); long off = long.Parse(m.Groups[2].Value);
                    var buf = new byte[size];
                    fs.Seek(dataBase + off, SeekOrigin.Begin);
                    int got = 0; while (got < size) { int r = fs.Read(buf, got, size - got); if (r <= 0) break; got += r; }
                    return buf;
                };
                var im = System.Text.RegularExpressions.Regex.Match(header, "\"(index-[A-Za-z0-9_-]+\\.js)\":\\{\"size\"");
                if (!im.Success) throw new InvalidDataException("no renderer script in app.asar");
                string js = Encoding.UTF8.GetString(file(im.Groups[1].Value));
                string main = Encoding.UTF8.GetString(file("main.js") ?? new byte[0]);
                // game id -> title
                var idOf = new Dictionary<string, string>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(main, "\\{id:(\\d+),title:\"((?:[^\"\\\\]|\\\\.)*)\",(?:products|description):"))
                {
                    string k = Norm(m.Groups[2].Value);
                    if (!idOf.ContainsKey(k)) idOf[k] = m.Groups[1].Value;
                }
                if (idOf.ContainsKey("quiplash") && !idOf.ContainsKey("quiplashxl")) idOf["quiplashxl"] = idOf["quiplash"]; // same game, older name
                try { MpCatalog.Extract(main); } catch (Exception ex) { Paths.Log(ex, "megapicker catalog"); }
                // pictures for every game Jackbox lists, so packs you add later already have theirs
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(main, "\\{id:\\d+,title:\"((?:[^\"\\\\]|\\\\.)*)\",(?:products|description):"))
                    ourGames.Add(m.Groups[1].Value);
                // picture variables -> files or inline data
                var v2f = new Dictionary<string, string>(); var v2d = new Dictionary<string, string>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(js, "([A-Za-z_$][\\w$]*)=\"\"\\+new URL\\(\"([^\"]+)\",import\\.meta\\.url\\)\\.href"))
                    if (!v2f.ContainsKey(m.Groups[1].Value)) v2f[m.Groups[1].Value] = m.Groups[2].Value;
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(js, "([A-Za-z_$][\\w$]*)=\"data:image/[a-z]+;base64,([A-Za-z0-9+/=]+)\""))
                    if (!v2d.ContainsKey(m.Groups[1].Value)) v2d[m.Groups[1].Value] = m.Groups[2].Value;
                var art = new Dictionary<string, Dictionary<string, string>>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(js, "\"\\.\\./\\.\\./assets/images/games/(\\d+)/(tile-background\\.jpg|tile-logo\\.png)\":([A-Za-z_$][\\w$]*)"))
                {
                    Dictionary<string, string> d;
                    if (!art.TryGetValue(m.Groups[1].Value, out d)) art[m.Groups[1].Value] = d = new Dictionary<string, string>();
                    d[m.Groups[2].Value] = m.Groups[3].Value;
                }
                Func<string, Image> load = v =>
                {
                    byte[] bytes = null; string fn;
                    if (v2f.TryGetValue(v, out fn)) bytes = file(fn);
                    else if (v2d.ContainsKey(v)) bytes = Convert.FromBase64String(v2d[v]);
                    if (bytes == null) return null;
                    using (var ms = new MemoryStream(bytes)) using (var tmp = Image.FromStream(ms)) return new Bitmap(tmp);
                };
                var jpg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                foreach (var name in ourGames.Distinct())
                {
                    string id; Dictionary<string, string> d; string bgv, lgv;
                    if (!idOf.TryGetValue(Norm(name), out id) || !art.TryGetValue(id, out d)) continue;
                    if (!d.TryGetValue("tile-background.jpg", out bgv) || !d.TryGetValue("tile-logo.png", out lgv)) continue;
                    try
                    {
                        using (var bg = load(bgv)) using (var lg = load(lgv))
                        {
                            if (bg == null || lg == null) continue;
                            // logo over background, cut to the 460 x 215 tile shape (keeping the middle)
                            const int ow = 920, oh = 430;
                            float srcH = bg.Width * 215f / 460f, sy = (bg.Height - srcH) / 2;
                            using (var outB = new Bitmap(ow, oh, PixelFormat.Format24bppRgb))
                            {
                                using (var g = Gfx.Open(outB))
                                {
                                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                    var dst = new Rectangle(0, 0, ow, oh);
                                    g.DrawImage(bg, dst, 0, sy, bg.Width, srcH, GraphicsUnit.Pixel);
                                    float lsy = (lg.Height - lg.Width * 215f / 460f) / 2;
                                    g.DrawImage(lg, dst, 0, lsy, lg.Width, lg.Width * 215f / 460f, GraphicsUnit.Pixel);
                                }
                                string safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
                                outB.Save(Path.Combine(ArtDir, safe + ".jpg"), jpg, ep);
                                written++;
                            }
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "megapicker art " + name); }
                }
            }
            try { File.WriteAllText(Path.Combine(ArtDir, "source.txt"), asar + "|" + new FileInfo(asar).Length + "|" + File.GetLastWriteTimeUtc(asar).Ticks); } catch { }
            return written;
        }
    }

    // Sound effects, made in code (no sound files needed) and played through Windows PlaySound
    static class Sfx
    {
        [DllImport("winmm.dll", SetLastError = true)] static extern bool PlaySound(IntPtr data, IntPtr mod, uint flags);
        const uint SND_ASYNC = 0x1, SND_NODEFAULT = 0x2, SND_MEMORY = 0x4;
        public static bool On = true;
        public static float Volume = 1; // 0 to 1, from the General settings
        static bool broken;
        const int Rate = 22050;
        static readonly Dictionary<string, GCHandle> sounds = new Dictionary<string, GCHandle>();
        static double lastHover;
        static readonly Stopwatch clock = Stopwatch.StartNew();

        // one note: frequency slides from f0 to f1; a little second harmonic makes it rounder
        static void Tone(List<float> buf, int start, double ms, double f0, double f1, double vol, double attackMs = 3, double harm = 0.25, double noise = 0)
        {
            int n = (int)(Rate * ms / 1000), atk = Math.Max(1, (int)(Rate * attackMs / 1000));
            while (buf.Count < start + n) buf.Add(0);
            double ph = 0; var rnd = new Random(7);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n;
                double f = f0 + (f1 - f0) * t;
                ph += 2 * Math.PI * f / Rate;
                double env = (i < atk ? (double)i / atk : 1) * Math.Pow(1 - t, 2.2);
                double v = Math.Sin(ph) + harm * Math.Sin(2 * ph) + noise * (rnd.NextDouble() * 2 - 1);
                buf[start + i] += (float)(v * env * vol);
            }
        }

        // a held note whose pitch follows f(t) (t from 0 to 1), with vibrato and a buzzy edge (0 smooth, 1 brassy)
        static void Voice(List<float> buf, int start, double ms, Func<double, double> f, double vibHz, double vibDepth, double vol, double buzz)
        {
            int n = (int)(Rate * ms / 1000), atk = Math.Max(1, Rate * 6 / 1000);
            while (buf.Count < start + n) buf.Add(0);
            double ph = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / n, sec = (double)i / Rate;
                double fr = f(t) * (1 + vibDepth * Math.Sin(2 * Math.PI * vibHz * sec));
                ph += 2 * Math.PI * fr / Rate;
                double env = (i < atk ? (double)i / atk : 1) * (t > 0.8 ? (1 - t) / 0.2 : 1);
                double v = Math.Sin(ph);
                for (int k = 2; k <= 6; k++) v += buzz * Math.Sin(k * ph) / k;
                buf[start + i] += (float)(v * env * vol / (1 + buzz));
            }
        }

        static List<float> Make(string name)
        {
            var b = new List<float>();
            int ms = Rate / 1000;
            switch (name)
            {
                case "hover": Tone(b, 0, 28, 1900, 2100, 0.10, 1, 0.1); break;
                case "click": Tone(b, 0, 40, 1300, 1100, 0.22, 1, 0.3); break;
                case "open": Tone(b, 0, 110, 420, 980, 0.30, 2, 0.35); Tone(b, 55 * ms, 90, 980, 1250, 0.18); break;
                case "back": Tone(b, 0, 110, 900, 430, 0.26, 2, 0.35); break;
                case "favon": Tone(b, 0, 70, 1320, 1320, 0.22, 1, 0.4); Tone(b, 60 * ms, 140, 1760, 1760, 0.22, 1, 0.4); break;
                case "favoff": Tone(b, 0, 110, 760, 520, 0.20, 2, 0.3); break;
                case "tick": Tone(b, 0, 32, 1500, 1200, 0.24, 0.5, 0.2, 0.15); break;
                case "win":
                    {
                        double[] notes = { 523.25, 659.25, 783.99, 1046.5 };
                        for (int i = 0; i < 4; i++) Tone(b, i * 85 * ms, i == 3 ? 420 : 150, notes[i], notes[i], 0.22, 2, 0.4);
                        Tone(b, 255 * ms, 420, 1318.5, 1318.5, 0.10, 4, 0.2);
                        break;
                    }
                case "launch": Tone(b, 0, 380, 180, 900, 0.16, 30, 0.2, 0.55); Tone(b, 120 * ms, 260, 660, 1320, 0.14, 10, 0.3); break;
                case "nope": Tone(b, 0, 90, 220, 180, 0.22, 2, 0.6); Tone(b, 110 * ms, 120, 200, 160, 0.22, 2, 0.6); break;
                case "swoosh": Tone(b, 0, 160, 300, 700, 0.10, 20, 0.1, 0.5); break;
                case "boing": Tone(b, 0, 90, 240, 620, 0.28, 2, 0.5); Tone(b, 80 * ms, 220, 620, 420, 0.18, 2, 0.5); break;
                case "goodbye":
                    {
                        // the box guy's goodbye leap, timed to the animation: a cork pop out of the box,
                        // a slide whistle as he flies at you, then a big cartoon honk and a spring wobble
                        Tone(b, 0, 70, 180, 520, 0.30, 1, 0.6, 0.5);                                         // pop out of the box
                        Voice(b, 160 * ms, 170, t => 260 + 520 * Math.Sin(t * Math.PI), 0, 0, 0.22, 0.4);    // boing
                        Voice(b, 380 * ms, 170, t => 340 + 680 * Math.Sin(t * Math.PI), 0, 0, 0.22, 0.4);    // BOING, higher
                        Voice(b, 850 * ms, 70, t => 420 + 120 * t, 0, 0, 0.18, 0.3);                       // "huh?"...
                        Voice(b, 925 * ms, 90, t => 560 + 260 * t, 0, 0, 0.20, 0.3);                       // ..."HUH?!" (the double-take)
                        Tone(b, 930 * ms, 100, 62, 40, 0.6, 2, 0.2);                                        // heartbeat
                        Voice(b, 1000 * ms, 620, t => 1150 - 600 * t, 16, 0.06, 0.20, 1.0);                 // SHRIEK
                        Voice(b, 1000 * ms, 620, t => 1210 - 640 * t, 13, 0.05, 0.16, 1.0);                 // (a second voice, slightly off: harsher)
                        Tone(b, 1000 * ms, 520, 340, 90, 0.30, 1, 0.5, 0.9);                                // noise burst
                        Tone(b, 1230 * ms, 260, 70, 34, 0.60, 1, 0.3, 0.2);                                 // the thud when he hits the screen
                        Voice(b, 1560 * ms, 300, t => 1800 - 1500 * t, 6, 0.03, 0.20, 0.05);               // fwoooop, back into the screen
                        Tone(b, 1850 * ms, 60, 900, 1400, 0.28, 0.5, 0.3, 0.3);                             // pop
                        break;
                    }
                default:
                    if (name.StartsWith("p")) { double f = 520 + int.Parse(name.Substring(1)) * 45; Tone(b, 0, 55, f, f * 1.06, 0.22, 1, 0.3); }
                    break;
            }
            return b;
        }

        static GCHandle Wave(List<float> samples)
        {
            int n = samples.Count;
            var data = new byte[44 + n * 2];
            Action<int, string> str = (o, v) => { for (int i = 0; i < 4; i++) data[o + i] = (byte)v[i]; };
            Action<int, int> i32 = (o, v) => BitConverter.GetBytes(v).CopyTo(data, o);
            Action<int, short> i16 = (o, v) => BitConverter.GetBytes(v).CopyTo(data, o);
            str(0, "RIFF"); i32(4, 36 + n * 2); str(8, "WAVE"); str(12, "fmt "); i32(16, 16); i16(20, 1); i16(22, 1);
            i32(24, Rate); i32(28, Rate * 2); i16(32, 2); i16(34, 16); str(36, "data"); i32(40, n * 2);
            for (int i = 0; i < n; i++)
            {
                float v = Math.Max(-1f, Math.Min(1f, samples[i]));
                i16(44 + i * 2, (short)(v * 32000));
            }
            return GCHandle.Alloc(data, GCHandleType.Pinned); // stays put while Windows plays it
        }

        public static void Play(string name)
        {
            if (!On || broken) return;
            try
            {
                if (name == "hover")
                {
                    double now = clock.Elapsed.TotalMilliseconds;
                    if (now - lastHover < 70) return; // sweeping across tiles should not rattle
                    lastHover = now;
                }
                if (Volume <= 0.01f) return;
                GCHandle h;
                string key = name + "|" + (int)Math.Round(Volume * 20); // each volume step made once
                if (!sounds.TryGetValue(key, out h)) { var buf = Make(name); for (int i = 0; i < buf.Count; i++) buf[i] *= Volume * Volume; h = Wave(buf); sounds[key] = h; }
                // PlaySound opens the sound device on every call, which can hold the caller for several
                // milliseconds; on the drawing thread that was a hitch on every click, so it runs on its own thread
                lock (queueLock) { queued = h.AddrOfPinnedObject(); }
                if (player == null)
                {
                    player = new System.Threading.Thread(() =>
                    {
                        while (true)
                        {
                            wake.WaitOne();
                            IntPtr next; lock (queueLock) { next = queued; queued = IntPtr.Zero; }
                            if (next == IntPtr.Zero) continue;
                            try { PlaySound(next, IntPtr.Zero, SND_ASYNC | SND_MEMORY | SND_NODEFAULT); }
                            catch (Exception ex) { broken = true; Paths.Trace("sound effects off: " + ex.GetType().Name); return; }
                        }
                    }) { IsBackground = true, Name = "sounds", Priority = System.Threading.ThreadPriority.AboveNormal };
                    player.Start();
                }
                wake.Set();
            }
            catch (Exception ex) { broken = true; Paths.Trace("sound effects off: " + ex.GetType().Name); }
        }
        static System.Threading.Thread player; static readonly object queueLock = new object(); static IntPtr queued;
        static readonly System.Threading.AutoResetEvent wake = new System.Threading.AutoResetEvent(false);

        public static void Stop() { try { if (!broken) PlaySound(IntPtr.Zero, IntPtr.Zero, 0); } catch { } }
    }

    // Xbox (and other XInput) controllers
    static class Pad
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct State { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int Get14(int i, out State s);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int Get910(int i, out State s);
        public const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, Start = 0x0010, Back = 0x0020,
            LS = 0x0040, RS = 0x0080, LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
        static int dll; // 0 untried, 1 xinput1_4, 2 xinput9_1_0, -1 none
        public static bool Read(int i, out State s)
        {
            s = new State();
            if (dll < 0) return false;
            try
            {
                if (dll == 0 || dll == 1) { try { bool ok = Get14(i, out s) == 0; dll = 1; return ok; } catch (DllNotFoundException) { if (dll == 1) throw; dll = 2; } }
                bool ok2 = Get910(i, out s) == 0; dll = 2; return ok2;
            }
            catch (Exception ex) { dll = -1; Paths.Trace("no controller support here: " + ex.GetType().Name); return false; }
        }
    }

    // ---- Gfx: the one drawing surface every screen draws on. It is either a normal GDI+ Graphics (pictures made
    // ahead of time, snapshots, computers without a graphics card) or Direct2D on the graphics card (the window).
    // Every screen calls the same methods; on the card each shape, picture and gradient is drawn by the GPU,
    // so the processor no longer fills every pixel of a full screen frame.
    sealed class GfxState { public Matrix M; public int Depth; public SmoothingMode Sm; public InterpolationMode Im; public PixelOffsetMode Pm; public GraphicsState G; }
    sealed class GfxClip { public Region R; public int Depth; }
    sealed class RRInfo { public RectangleF R; public float Rad; }
    sealed class LinInfo { public PointF A, B; }
    sealed class TexInfo { public Image Img; public float Alpha = 1; }
    sealed class AlphaBox { public float A = 1; }

    sealed class Gfx
    {
        // ---- what the card needs to know about GDI+ objects it cannot read back
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GraphicsPath, RRInfo> rrTable = new System.Runtime.CompilerServices.ConditionalWeakTable<GraphicsPath, RRInfo>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LinearGradientBrush, LinInfo> linTable = new System.Runtime.CompilerServices.ConditionalWeakTable<LinearGradientBrush, LinInfo>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextureBrush, TexInfo> texTable = new System.Runtime.CompilerServices.ConditionalWeakTable<TextureBrush, TexInfo>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ImageAttributes, AlphaBox> alphaTable = new System.Runtime.CompilerServices.ConditionalWeakTable<ImageAttributes, AlphaBox>();
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Image, AlphaBox> verTable = new System.Runtime.CompilerServices.ConditionalWeakTable<Image, AlphaBox>();
        public static void MarkRR(GraphicsPath p, RectangleF r, float rad) { try { rrTable.Add(p, new RRInfo { R = r, Rad = rad }); } catch { } }
        public static LinearGradientBrush Lin(RectangleF r, Color a, Color b, LinearGradientMode mode)
        {
            var br = new LinearGradientBrush(r, a, b, mode) { WrapMode = WrapMode.TileFlipXY };
            var li = mode == LinearGradientMode.Vertical ? new LinInfo { A = new PointF(r.X + r.Width / 2, r.Top), B = new PointF(r.X + r.Width / 2, r.Bottom) }
                                                         : new LinInfo { A = new PointF(r.Left, r.Y + r.Height / 2), B = new PointF(r.Right, r.Y + r.Height / 2) };
            try { linTable.Add(br, li); } catch { }
            return br;
        }
        public static TextureBrush Tex(Image img, WrapMode wm) { var t = new TextureBrush(img, wm); try { texTable.Add(t, new TexInfo { Img = img }); } catch { } return t; }
        public static TextureBrush Tex(Image img, ImageAttributes ia, float alpha)
        {
            var t = new TextureBrush(img, new RectangleF(0, 0, img.Width, img.Height), ia);
            try { texTable.Add(t, new TexInfo { Img = img, Alpha = alpha }); } catch { }
            return t;
        }
        public static void SetAlpha(ImageAttributes ia, float a)
        {
            ia.SetColorMatrix(new ColorMatrix { Matrix33 = a });
            AlphaBox b; if (alphaTable.TryGetValue(ia, out b)) b.A = a; else try { alphaTable.Add(ia, new AlphaBox { A = a }); } catch { }
        }
        public static LinInfo LinOf(LinearGradientBrush b) { LinInfo li; return linTable.TryGetValue(b, out li) ? li : null; }
        public static TexInfo TexOf(TextureBrush b) { TexInfo ti; return texTable.TryGetValue(b, out ti) ? ti : null; }
        static float AlphaOf(ImageAttributes ia) { if (ia == null) return 1; AlphaBox b; return alphaTable.TryGetValue(ia, out b) ? b.A : 1; }
        // a picture that was drawn into again: the card's copy is made new
        public static void Touch(Image img) { if (img == null) return; AlphaBox b; if (verTable.TryGetValue(img, out b)) b.A += 1; else try { verTable.Add(img, new AlphaBox { A = 1 }); } catch { } }
        public static Graphics Open(Image img) { Touch(img); return Graphics.FromImage(img); }
        static float VerOf(Image img) { AlphaBox b; return verTable.TryGetValue(img, out b) ? b.A : 0; }

        static readonly Bitmap measureBmp = new Bitmap(1, 1);
        static readonly Graphics mg = Gfx.Open(measureBmp);

        // ---------------------------------------------------------------- GDI+ side
        readonly Graphics G;
        readonly D2DCore D;
        public Gfx(Graphics g) { G = g; }
        public Gfx(D2DCore d) { D = d; m = new Matrix(); }
        public static implicit operator Gfx(Graphics g) { return g == null ? null : new Gfx(g); }
        public bool OnCard { get { return D != null; } }
        public Graphics Gdi { get { return G; } }

        // ---------------------------------------------------------------- card state
        Matrix m; bool mDirty = true, elDirty = true; float[] el;
        // the six numbers of the current transform, without making a new object each time on the card
        public float[] Elements
        {
            get
            {
                if (G != null) { using (var t = G.Transform) return t.Elements; }
                if (elDirty) { el = m.Elements; elDirty = false; }
                return el;
            }
        }
        // a ready-made picture copied 1:1 onto screen pixels at whole-pixel spot (dx, dy): text and tile pictures
        public void BlitPixels(Image img, int dx, int dy, float alpha, ImageAttributes gdiAttr)
        {
            if (G != null)
            {
                var saved = G.Transform; var imo = G.InterpolationMode;
                G.ResetTransform(); G.InterpolationMode = InterpolationMode.NearestNeighbor;
                var dest = new Rectangle(dx, dy, img.Width, img.Height);
                if (alpha >= 0.998f) G.DrawImage(img, dest);
                else { gdiAttr.SetColorMatrix(new ColorMatrix { Matrix33 = alpha }); G.DrawImage(img, dest, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, gdiAttr); }
                G.InterpolationMode = imo; G.Transform = saved; saved.Dispose();
                return;
            }
            if (alpha <= 0.002f) return;
            IntPtr bmp = D.BitmapFor(img, VerOf(img)); if (bmp == IntPtr.Zero) return;
            D.SetTransform(1, 0, 0, 1, 0, 0); mDirty = true; // straight in window pixels; the next shape puts the transform back
            D.DrawBitmap(bmp, new RectangleF(dx, dy, img.Width, img.Height), new RectangleF(0, 0, img.Width, img.Height), Math.Min(1f, alpha), 0);
        }
        SmoothingMode sm = SmoothingMode.None; InterpolationMode im = InterpolationMode.Bilinear; PixelOffsetMode pm = PixelOffsetMode.Default;
        CompositingMode cm = CompositingMode.SourceOver; CompositingQuality cq = CompositingQuality.Default; TextRenderingHint th = TextRenderingHint.AntiAlias;
        readonly List<int> clips = new List<int>(); // 0: an axis-aligned clip, 1: a layer
        readonly List<RectangleF> clipBounds = new List<RectangleF>(); // the clip in window pixels, after each push
        public int BaseDepth;

        public SmoothingMode SmoothingMode { get { return G != null ? G.SmoothingMode : sm; } set { if (G != null) G.SmoothingMode = value; else { if (sm != value) { sm = value; D.SetAA(value == SmoothingMode.AntiAlias || value == SmoothingMode.HighQuality); mDirty = elDirty = true; } } } }
        public InterpolationMode InterpolationMode { get { return G != null ? G.InterpolationMode : im; } set { if (G != null) G.InterpolationMode = value; else im = value; } }
        public PixelOffsetMode PixelOffsetMode { get { return G != null ? G.PixelOffsetMode : pm; } set { if (G != null) G.PixelOffsetMode = value; else if (pm != value) { pm = value; mDirty = elDirty = true; } } }
        public CompositingMode CompositingMode { get { return G != null ? G.CompositingMode : cm; } set { if (G != null) G.CompositingMode = value; else cm = value; } }
        public CompositingQuality CompositingQuality { get { return G != null ? G.CompositingQuality : cq; } set { if (G != null) G.CompositingQuality = value; else cq = value; } }
        public TextRenderingHint TextRenderingHint { get { return G != null ? G.TextRenderingHint : th; } set { if (G != null) G.TextRenderingHint = value; else th = value; } }
        public float DpiX { get { return G != null ? G.DpiX : 96f; } }

        // ---- transforms
        public Matrix Transform
        {
            get { return G != null ? G.Transform : m.Clone(); }
            set { if (G != null) G.Transform = value; else { m.Dispose(); m = value.Clone(); mDirty = elDirty = true; } }
        }
        public void ResetTransform() { if (G != null) G.ResetTransform(); else { m.Reset(); mDirty = elDirty = true; } }
        public void TranslateTransform(float x, float y) { if (G != null) G.TranslateTransform(x, y); else { m.Translate(x, y); mDirty = elDirty = true; } }
        public void ScaleTransform(float x, float y) { if (G != null) G.ScaleTransform(x, y); else { m.Scale(x, y); mDirty = elDirty = true; } }
        public void RotateTransform(float a) { if (G != null) G.RotateTransform(a); else { m.Rotate(a); mDirty = elDirty = true; } }
        bool shapeOffset; // GDI+ puts pixel centers on whole numbers unless told otherwise; the card on halves
        void Sync(bool shape)
        {
            bool off = shape && pm != PixelOffsetMode.Half && pm != PixelOffsetMode.HighQuality;
            if (!mDirty && off == shapeOffset) return;
            var e = m.Elements;
            D.SetTransform(e[0], e[1], e[2], e[3], e[4] + (off ? 0.5f : 0), e[5] + (off ? 0.5f : 0));
            shapeOffset = off; mDirty = false;
        }
        bool Rotated { get { var e = m.Elements; return Math.Abs(e[1]) > 1e-5f || Math.Abs(e[2]) > 1e-5f; } }
        RectangleF ToDevice(RectangleF r)
        {
            var pts = new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left, r.Bottom), new PointF(r.Right, r.Bottom) };
            m.TransformPoints(pts);
            float l = pts.Min(p => p.X), t = pts.Min(p => p.Y), rr = pts.Max(p => p.X), b = pts.Max(p => p.Y);
            return RectangleF.FromLTRB(l, t, rr, b);
        }
        RectangleF CurClip { get { return clipBounds.Count > 0 ? clipBounds[clipBounds.Count - 1] : new RectangleF(-1e6f, -1e6f, 2e6f, 2e6f); } }

        // ---- save and restore
        public GfxState Save()
        {
            if (G != null) return new GfxState { G = G.Save() };
            return new GfxState { M = m.Clone(), Depth = clips.Count, Sm = sm, Im = im, Pm = pm };
        }
        public void Restore(GfxState s)
        {
            if (s == null) return;
            if (G != null) { G.Restore(s.G); return; }
            PopTo(s.Depth);
            m.Dispose(); m = s.M.Clone(); mDirty = elDirty = true;
            SmoothingMode = s.Sm; im = s.Im; pm = s.Pm;
        }

        // ---- clipping
        public GfxClip Clip
        {
            get { return G != null ? new GfxClip { R = G.Clip } : new GfxClip { Depth = clips.Count }; }
            set { if (G != null) { G.Clip = value.R; } else PopTo(value.Depth); }
        }
        public void PopTo(int depth)
        {
            depth = Math.Max(0, depth);
            while (clips.Count > depth)
            {
                int k = clips[clips.Count - 1]; clips.RemoveAt(clips.Count - 1); clipBounds.RemoveAt(clipBounds.Count - 1);
                if (k == 0) D.PopAxis(); else D.PopLayer();
            }
        }
        public void ResetClip() { if (G != null) G.ResetClip(); else PopTo(BaseDepth); }
        public void SetClip(RectangleF r) { SetClip(r, CombineMode.Replace); }
        public void SetClip(Rectangle r) { SetClip((RectangleF)r, CombineMode.Replace); }
        public void SetClip(RectangleF r, CombineMode mode)
        {
            if (G != null) { G.SetClip(r, mode); return; }
            if (mode == CombineMode.Replace) PopTo(BaseDepth);
            var dev = RectangleF.Intersect(CurClip, ToDevice(r));
            if (Rotated)
            {
                using (var gp = new GraphicsPath()) { gp.AddRectangle(r); PushLayer(gp, dev); }
                return;
            }
            Sync(false);
            D.PushAxis(r);
            clips.Add(0); clipBounds.Add(dev);
        }
        public void SetClip(GraphicsPath p, CombineMode mode)
        {
            if (G != null) { G.SetClip(p, mode); return; }
            if (mode == CombineMode.Replace) PopTo(BaseDepth);
            var dev = RectangleF.Intersect(CurClip, ToDevice(p.GetBounds()));
            PushLayer(p, dev);
        }
        void PushLayer(GraphicsPath p, RectangleF dev)
        {
            Sync(false);
            IntPtr geo = D.Geometry(p, true);
            if (geo == IntPtr.Zero) { D.PushAxis(p.GetBounds()); clips.Add(0); clipBounds.Add(dev); return; }
            D.PushLayer(geo, sm == SmoothingMode.AntiAlias || sm == SmoothingMode.HighQuality);
            D2DCore.Release(geo);
            clips.Add(1); clipBounds.Add(dev);
        }
        public bool IsVisible(RectangleF r)
        {
            if (G != null) return G.IsVisible(r);
            return CurClip.IntersectsWith(ToDevice(r));
        }

        // ---- filling and outlining
        public void Clear(Color c) { if (G != null) G.Clear(c); else D.Clear(c); }

        public void FillPath(Brush b, GraphicsPath p)
        {
            if (G != null) { G.FillPath(b, p); return; }
            Sync(true);
            RRInfo rr;
            if (rrTable.TryGetValue(p, out rr)) { using (var br = D.BrushFor(b, this)) if (br.Ok) { if (rr.Rad <= 0.25f) D.FillRect(rr.R, br.P); else D.FillRR(rr.R, rr.Rad, br.P); } return; }
            IntPtr geo = D.Geometry(p, true); if (geo == IntPtr.Zero) return;
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillGeo(geo, br.P);
            D2DCore.Release(geo);
        }
        public void DrawPath(Pen pen, GraphicsPath p)
        {
            if (G != null) { G.DrawPath(pen, p); return; }
            Sync(true);
            RRInfo rr;
            if (rrTable.TryGetValue(p, out rr)) { using (var br = D.PenBrush(pen)) if (br.Ok) { if (rr.Rad <= 0.25f) D.DrawRect(rr.R, br.P, pen.Width, D.Stroke(pen)); else D.DrawRR(rr.R, rr.Rad, br.P, pen.Width, D.Stroke(pen)); } return; }
            IntPtr geo = D.Geometry(p, false); if (geo == IntPtr.Zero) return;
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawGeo(geo, br.P, pen.Width, D.Stroke(pen));
            D2DCore.Release(geo);
        }
        public void FillRectangle(Brush b, RectangleF r)
        {
            if (G != null) { G.FillRectangle(b, r); return; }
            Sync(true);
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillRect(r, br.P);
        }
        public void FillRectangle(Brush b, Rectangle r) { FillRectangle(b, (RectangleF)r); }
        public void FillRectangle(Brush b, float x, float y, float w, float h) { FillRectangle(b, new RectangleF(x, y, w, h)); }
        public void FillRectangle(Brush b, int x, int y, int w, int h) { FillRectangle(b, new RectangleF(x, y, w, h)); }
        public void DrawRectangle(Pen pen, float x, float y, float w, float h)
        {
            if (G != null) { G.DrawRectangle(pen, x, y, w, h); return; }
            Sync(true);
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawRect(new RectangleF(x, y, w, h), br.P, pen.Width, D.Stroke(pen));
        }
        public void DrawRectangle(Pen pen, Rectangle r) { DrawRectangle(pen, r.X, r.Y, r.Width, r.Height); }
        public void FillEllipse(Brush b, RectangleF r)
        {
            if (G != null) { G.FillEllipse(b, r); return; }
            Sync(true);
            using (var br = D.BrushFor(b, this)) if (br.Ok) D.FillEllipse(r, br.P);
        }
        public void FillEllipse(Brush b, float x, float y, float w, float h) { FillEllipse(b, new RectangleF(x, y, w, h)); }
        public void DrawEllipse(Pen pen, RectangleF r)
        {
            if (G != null) { G.DrawEllipse(pen, r); return; }
            Sync(true);
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawEllipse(r, br.P, pen.Width, D.Stroke(pen));
        }
        public void DrawEllipse(Pen pen, float x, float y, float w, float h) { DrawEllipse(pen, new RectangleF(x, y, w, h)); }
        public void DrawLine(Pen pen, float x1, float y1, float x2, float y2)
        {
            if (G != null) { G.DrawLine(pen, x1, y1, x2, y2); return; }
            Sync(true);
            using (var br = D.PenBrush(pen)) if (br.Ok) D.DrawLine(x1, y1, x2, y2, br.P, pen.Width, D.Stroke(pen));
        }
        public void DrawLine(Pen pen, PointF a, PointF b) { DrawLine(pen, a.X, a.Y, b.X, b.Y); }
        void ViaPath(Action<GraphicsPath> build, Pen pen, Brush fill)
        {
            using (var gp = new GraphicsPath()) { build(gp); if (fill != null) FillPath(fill, gp); else DrawPath(pen, gp); }
        }
        public void DrawLines(Pen pen, PointF[] pts) { if (G != null) { G.DrawLines(pen, pts); return; } ViaPath(gp => gp.AddLines(pts), pen, null); }
        public void DrawPolygon(Pen pen, PointF[] pts) { if (G != null) { G.DrawPolygon(pen, pts); return; } ViaPath(gp => gp.AddPolygon(pts), pen, null); }
        public void FillPolygon(Brush b, PointF[] pts) { if (G != null) { G.FillPolygon(b, pts); return; } ViaPath(gp => gp.AddPolygon(pts), null, b); }
        public void DrawArc(Pen pen, float x, float y, float w, float h, float start, float sweep) { if (G != null) { G.DrawArc(pen, x, y, w, h, start, sweep); return; } ViaPath(gp => gp.AddArc(x, y, w, h, start, sweep), pen, null); }

        // ---- pictures
        public void DrawImage(Image img, RectangleF dst)
        {
            if (G != null) { G.DrawImage(img, dst); return; }
            Pic(img, dst, new RectangleF(0, 0, img.Width, img.Height), 1f);
        }
        public void DrawImage(Image img, Rectangle dst) { if (G != null) { G.DrawImage(img, dst); return; } DrawImage(img, (RectangleF)dst); }
        public void DrawImage(Image img, float x, float y, float w, float h) { if (G != null) { G.DrawImage(img, x, y, w, h); return; } DrawImage(img, new RectangleF(x, y, w, h)); }
        public void DrawImage(Image img, Rectangle dst, float sx, float sy, float sw, float sh, GraphicsUnit u)
        {
            if (G != null) { G.DrawImage(img, dst, sx, sy, sw, sh, u); return; }
            Pic(img, dst, new RectangleF(sx, sy, sw, sh), 1f);
        }
        public void DrawImage(Image img, Rectangle dst, float sx, float sy, float sw, float sh, GraphicsUnit u, ImageAttributes ia)
        {
            if (G != null) { G.DrawImage(img, dst, sx, sy, sw, sh, u, ia); return; }
            Pic(img, dst, new RectangleF(sx, sy, sw, sh), AlphaOf(ia));
        }
        public void DrawImage(Image img, Rectangle dst, int sx, int sy, int sw, int sh, GraphicsUnit u, ImageAttributes ia)
        {
            if (G != null) { G.DrawImage(img, dst, sx, sy, sw, sh, u, ia); return; }
            Pic(img, dst, new RectangleF(sx, sy, sw, sh), AlphaOf(ia));
        }
        public void DrawImage(Image img, PointF[] pts, RectangleF src, GraphicsUnit u, ImageAttributes ia)
        {
            if (G != null) { G.DrawImage(img, pts, src, u, ia); return; }
            // a parallelogram: the picture is placed by a transform that maps its corners onto the three points
            float sw = Math.Max(1e-3f, src.Width), sh = Math.Max(1e-3f, src.Height);
            using (var pm2 = new Matrix((pts[1].X - pts[0].X) / sw, (pts[1].Y - pts[0].Y) / sw, (pts[2].X - pts[0].X) / sh, (pts[2].Y - pts[0].Y) / sh, pts[0].X, pts[0].Y))
            {
                var keep = m.Clone();
                m.Multiply(pm2, MatrixOrder.Prepend); mDirty = elDirty = true;
                Pic(img, new RectangleF(0, 0, sw, sh), src, AlphaOf(ia));
                m.Dispose(); m = keep; mDirty = elDirty = true;
            }
        }
        public void DrawImageUnscaled(Image img, int x, int y)
        {
            if (G != null) { G.DrawImageUnscaled(img, x, y); return; }
            Pic(img, new RectangleF(x, y, img.Width, img.Height), new RectangleF(0, 0, img.Width, img.Height), 1f);
        }
        // a picture with a see-through amount (used by the text and picture caches)
        public void DrawImageAlpha(Image img, RectangleF dst, float alpha, ImageAttributes gdiAttr)
        {
            if (G != null)
            {
                if (alpha >= 0.998f) { G.DrawImage(img, dst); return; }
                gdiAttr.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
                G.DrawImage(img, new[] { dst.Location, new PointF(dst.Right, dst.Y), new PointF(dst.X, dst.Bottom) }, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, gdiAttr);
                return;
            }
            Pic(img, dst, new RectangleF(0, 0, img.Width, img.Height), alpha);
        }
        void Pic(Image img, RectangleF dst, RectangleF src, float alpha)
        {
            if (img == null || alpha <= 0.002f || dst.Width <= 0 || dst.Height <= 0) return;
            Sync(false);
            IntPtr bmp = D.BitmapFor(img, VerOf(img));
            if (bmp == IntPtr.Zero) return;
            D.DrawBitmap(bmp, dst, src, Math.Min(1f, alpha), im == InterpolationMode.NearestNeighbor ? 0 : 1);
        }

        // ---- text (only the few places that do not use the text cache)
        public SizeF MeasureString(string s, Font f, PointF at, StringFormat sf) { return G != null ? G.MeasureString(s, f, at, sf) : mg.MeasureString(s, f, at, sf); }
        public void DrawString(string s, Font f, Brush b, float x, float y, StringFormat sf)
        {
            if (G != null) { G.DrawString(s, f, b, x, y, sf); return; }
            var sz = mg.MeasureString(s, f, PointF.Empty, sf);
            TextPic(s, f, b, new RectangleF(x, y, sz.Width + 4, sz.Height + 4), sf, false);
        }
        public void DrawString(string s, Font f, Brush b, RectangleF r, StringFormat sf)
        {
            if (G != null) { G.DrawString(s, f, b, r, sf); return; }
            TextPic(s, f, b, r, sf, true);
        }
        void TextPic(string s, Font f, Brush b, RectangleF r, StringFormat sf, bool boxed)
        {
            var sb = b as SolidBrush; if (sb == null || string.IsNullOrEmpty(s) || r.Width < 1 || r.Height < 1) return;
            var e = m.Elements; float k = (float)Math.Sqrt(e[0] * e[0] + e[1] * e[1]); if (k < 0.05f) return;
            string key = s + "|" + f.Name + f.Size + f.Style + "|" + sb.Color.ToArgb() + "|" + r.Width + "x" + r.Height + "|" + k + (sf != null ? "|" + (int)sf.Alignment + (int)sf.FormatFlags : "");
            var bmp = D.TextBitmap(key, () =>
            {
                var bm = new Bitmap(Math.Max(1, (int)Math.Ceiling(r.Width * k)), Math.Max(1, (int)Math.Ceiling(r.Height * k)), PixelFormat.Format32bppPArgb);
                using (var tg = Gfx.Open(bm))
                {
                    tg.TextRenderingHint = TextRenderingHint.AntiAlias; tg.ScaleTransform(k, k);
                    using (var tb = new SolidBrush(sb.Color))
                    {
                        if (boxed) tg.DrawString(s, f, tb, new RectangleF(0, 0, r.Width, r.Height), sf);
                        else tg.DrawString(s, f, tb, 0, 0, sf);
                    }
                }
                return bm;
            });
            if (bmp != null) Pic(bmp, r, new RectangleF(0, 0, bmp.Width, bmp.Height), 1f);
        }
    }

    // ---- the graphics card side of Gfx: Direct2D through its COM tables
    sealed class D2DCore : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] public struct PixFmt { public int Format, Alpha; }
        [StructLayout(LayoutKind.Sequential)] struct RTProps { public int Type; public PixFmt Px; public float DpiX, DpiY; public int Usage, MinLevel; }
        [StructLayout(LayoutKind.Sequential)] struct HwndProps { public IntPtr Hwnd; public uint W, H; public int Present; }
        [StructLayout(LayoutKind.Sequential)] struct BmpProps { public PixFmt Px; public float DpiX, DpiY; }
        [StructLayout(LayoutKind.Sequential)] struct SizeU { public uint W, H; }
        [StructLayout(LayoutKind.Sequential)] struct RectF { public float L, T, R, B; public RectF(RectangleF r) { L = r.Left; T = r.Top; R = r.Right; B = r.Bottom; } }
        [StructLayout(LayoutKind.Sequential)] struct Pt { public float X, Y; public Pt(float x, float y) { X = x; Y = y; } public Pt(PointF p) { X = p.X; Y = p.Y; } }
        [StructLayout(LayoutKind.Sequential)] struct ColorF { public float R, G, B, A; public ColorF(Color c) { R = c.R / 255f; G = c.G / 255f; B = c.B / 255f; A = c.A / 255f; } }
        [StructLayout(LayoutKind.Sequential)] struct Mat { public float M11, M12, M21, M22, Dx, Dy; }
        [StructLayout(LayoutKind.Sequential)] struct RRect { public RectF R; public float Rx, Ry; }
        [StructLayout(LayoutKind.Sequential)] struct Ell { public Pt C; public float Rx, Ry; }
        [StructLayout(LayoutKind.Sequential)] struct Bez { public Pt A, B, C; }
        [StructLayout(LayoutKind.Sequential)] struct StrokeProps { public int StartCap, EndCap, DashCap, LineJoin; public float MiterLimit; public int DashStyle; public float DashOffset; }
        [StructLayout(LayoutKind.Sequential)] struct BrushProps { public float Opacity; public Mat T; }
        [StructLayout(LayoutKind.Sequential)] struct BmpBrushProps { public int ExtX, ExtY, Interp; }
        [StructLayout(LayoutKind.Sequential)] struct Stop { public float Pos; public ColorF C; }
        [StructLayout(LayoutKind.Sequential)] struct LinProps { public Pt A, B; }
        [StructLayout(LayoutKind.Sequential)] struct RadProps { public Pt C, O; public float Rx, Ry; }
        [StructLayout(LayoutKind.Sequential)] struct LayerParams { public RectF Bounds; public IntPtr Mask; public int MaskAA; public Mat MaskT; public float Opacity; public IntPtr OpBrush; public int Options; }

        const CallingConvention SC = CallingConvention.StdCall;
        [DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, ref Guid riid, IntPtr options, out IntPtr factory);
        [UnmanagedFunctionPointer(SC)] delegate uint ReleaseFn(IntPtr self);
        [UnmanagedFunctionPointer(SC)] delegate int CreateHwndRTFn(IntPtr self, ref RTProps rt, ref HwndProps hw, out IntPtr target);
        [UnmanagedFunctionPointer(SC)] delegate int CreatePathGeoFn(IntPtr self, out IntPtr geo);
        [UnmanagedFunctionPointer(SC)] delegate int CreateStrokeFn(IntPtr self, ref StrokeProps p, IntPtr dashes, uint n, out IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate int CreateBitmapFn(IntPtr self, SizeU size, IntPtr src, uint pitch, ref BmpProps props, out IntPtr bmp);
        [UnmanagedFunctionPointer(SC)] delegate int CreateBmpBrushFn(IntPtr self, IntPtr bmp, ref BmpBrushProps bp, ref BrushProps p, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateSolidFn(IntPtr self, ref ColorF c, IntPtr props, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateStopsFn(IntPtr self, [In] Stop[] stops, uint n, int gamma, int extend, out IntPtr coll);
        [UnmanagedFunctionPointer(SC)] delegate int CreateLinFn(IntPtr self, ref LinProps lp, IntPtr props, IntPtr stops, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateRadFn(IntPtr self, ref RadProps rp, IntPtr props, IntPtr stops, out IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate int CreateLayerFn(IntPtr self, IntPtr size, out IntPtr layer);
        [UnmanagedFunctionPointer(SC)] delegate void DrawLineFn(IntPtr self, Pt a, Pt b, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void DrawRectFn(IntPtr self, ref RectF r, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillRectFn(IntPtr self, ref RectF r, IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawRRFn(IntPtr self, ref RRect r, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillRRFn(IntPtr self, ref RRect r, IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawEllFn(IntPtr self, ref Ell e, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillEllFn(IntPtr self, ref Ell e, IntPtr brush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawGeoFn(IntPtr self, IntPtr geo, IntPtr brush, float w, IntPtr st);
        [UnmanagedFunctionPointer(SC)] delegate void FillGeoFn(IntPtr self, IntPtr geo, IntPtr brush, IntPtr opBrush);
        [UnmanagedFunctionPointer(SC)] delegate void DrawBitmapFn(IntPtr self, IntPtr bmp, ref RectF dst, float opacity, int interp, ref RectF src);
        [UnmanagedFunctionPointer(SC)] delegate void SetTransformFn(IntPtr self, ref Mat m);
        [UnmanagedFunctionPointer(SC)] delegate void SetIntFn(IntPtr self, int v);
        [UnmanagedFunctionPointer(SC)] delegate void PushLayerFn(IntPtr self, ref LayerParams p, IntPtr layer);
        [UnmanagedFunctionPointer(SC)] delegate void VoidFn(IntPtr self);
        [UnmanagedFunctionPointer(SC)] delegate void PushAxisFn(IntPtr self, ref RectF r, int aa);
        [UnmanagedFunctionPointer(SC)] delegate void ClearFn(IntPtr self, ref ColorF c);
        [UnmanagedFunctionPointer(SC)] delegate int EndDrawFn(IntPtr self, IntPtr t1, IntPtr t2);
        [UnmanagedFunctionPointer(SC)] delegate int ResizeFn(IntPtr self, ref SizeU size);
        [UnmanagedFunctionPointer(SC)] delegate void SetColorFn(IntPtr self, ref ColorF c);
        [UnmanagedFunctionPointer(SC)] delegate void SetFloatFn(IntPtr self, float v);
        [UnmanagedFunctionPointer(SC)] delegate int OpenFn(IntPtr self, out IntPtr sink);
        [UnmanagedFunctionPointer(SC)] delegate void BeginFigFn(IntPtr self, Pt p, int begin);
        [UnmanagedFunctionPointer(SC)] delegate void AddLineFn(IntPtr self, Pt p);
        [UnmanagedFunctionPointer(SC)] delegate void AddBezFn(IntPtr self, ref Bez b);
        [UnmanagedFunctionPointer(SC)] delegate int CloseFn(IntPtr self);

        static IntPtr Fn(IntPtr obj, int index) { return Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size); }
        static T Slot<T>(IntPtr obj, int index) where T : class { return (T)(object)Marshal.GetDelegateForFunctionPointer(Fn(obj, index), typeof(T)); }
        public static void Release(IntPtr o) { if (o != IntPtr.Zero) try { Slot<ReleaseFn>(o, 2)(o); } catch { } }

        readonly IntPtr hwnd; IntPtr factory, target, solid, layer; uint tw, th;
        public bool Ok { get; private set; }
        public string Why = "", Kind = "";
        int resets;
        public bool InFrame;

        // the target's functions, looked up once (looking them up for every call would cost more than the drawing)
        DrawLineFn dLine; DrawRectFn dRect; FillRectFn fRect; DrawRRFn dRR; FillRRFn fRR; DrawEllFn dEll; FillEllFn fEll;
        DrawGeoFn dGeo; FillGeoFn fGeo; DrawBitmapFn dBmp; SetTransformFn setT; SetIntFn setAA; PushLayerFn pushL; VoidFn popL;
        PushAxisFn pushA; VoidFn popA; ClearFn clear; VoidFn begin; EndDrawFn end; SetColorFn solidColor; CreateBitmapFn mkBmp;
        CreatePathGeoFn mkGeo; CreateStrokeFn mkStroke; CreateSolidFn mkSolid; CreateStopsFn mkStops; CreateLinFn mkLin; CreateRadFn mkRad; CreateBmpBrushFn mkBmpBrush;
        OpenFn openGeo; BeginFigFn sinkBegin; AddLineFn sinkLine; AddBezFn sinkBez; SetIntFn sinkEnd; CloseFn sinkClose; SetIntFn sinkFill;

        public D2DCore(IntPtr hwnd)
        {
            this.hwnd = hwnd;
            try
            {
                var iid = new Guid("06152247-6f50-465a-9245-118bfd3b6007"); // ID2D1Factory
                int hr = D2D1CreateFactory(0, ref iid, IntPtr.Zero, out factory);
                if (hr < 0 || factory == IntPtr.Zero) { Why = "no factory, 0x" + hr.ToString("X8"); return; }
                mkGeo = Slot<CreatePathGeoFn>(factory, 10); mkStroke = Slot<CreateStrokeFn>(factory, 11);
                Ok = true;
            }
            catch (Exception ex) { Why = ex.GetType().Name; Ok = false; }
        }

        bool MakeTarget(uint w, uint h)
        {
            DropDevice();
            var hp = new HwndProps { Hwnd = hwnd, W = w, H = h, Present = 3 }; // keep what is on screen between frames (only the changed part is drawn), do not wait
            foreach (int type in new[] { 2 })   // the graphics card only: without one, the processor draws the old way (Hardware acceleration off)
            {
                var rp = new RTProps { Type = type, Px = new PixFmt { Format = 87, Alpha = 3 }, DpiX = 96, DpiY = 96 };
                int hr = Slot<CreateHwndRTFn>(factory, 14)(factory, ref rp, ref hp, out target);
                if (hr >= 0 && target != IntPtr.Zero)
                {
                    Kind = type == 2 ? "graphics card" : "software"; tw = w; th = h;
                    mkBmp = Slot<CreateBitmapFn>(target, 4); mkBmpBrush = Slot<CreateBmpBrushFn>(target, 7); mkSolid = Slot<CreateSolidFn>(target, 8);
                    mkStops = Slot<CreateStopsFn>(target, 9); mkLin = Slot<CreateLinFn>(target, 10); mkRad = Slot<CreateRadFn>(target, 11);
                    dLine = Slot<DrawLineFn>(target, 15); dRect = Slot<DrawRectFn>(target, 16); fRect = Slot<FillRectFn>(target, 17);
                    dRR = Slot<DrawRRFn>(target, 18); fRR = Slot<FillRRFn>(target, 19); dEll = Slot<DrawEllFn>(target, 20); fEll = Slot<FillEllFn>(target, 21);
                    dGeo = Slot<DrawGeoFn>(target, 22); fGeo = Slot<FillGeoFn>(target, 23); dBmp = Slot<DrawBitmapFn>(target, 26);
                    setT = Slot<SetTransformFn>(target, 30); setAA = Slot<SetIntFn>(target, 32);
                    pushL = Slot<PushLayerFn>(target, 40); popL = Slot<VoidFn>(target, 41); pushA = Slot<PushAxisFn>(target, 45); popA = Slot<VoidFn>(target, 46);
                    clear = Slot<ClearFn>(target, 47); begin = Slot<VoidFn>(target, 48); end = Slot<EndDrawFn>(target, 49);
                    var c = new ColorF(Color.White);
                    if (mkSolid(target, ref c, IntPtr.Zero, out solid) < 0) { Why = "no brush"; return false; }
                    solidColor = Slot<SetColorFn>(solid, 8);
                    if (Slot<CreateLayerFn>(target, 13)(target, IntPtr.Zero, out layer) < 0) layer = IntPtr.Zero;
                    Paths.Trace("Direct2D drawing ready: " + Kind + ", " + w + "x" + h);
                    return true;
                }
                Why = "no target, 0x" + hr.ToString("X8");
            }
            return false;
        }

        // everything that belongs to the card (pictures, brushes): dropped when the card resets or the target is made again
        void DropDevice()
        {
            foreach (var b in bitmaps.Values) Release(b.P); bitmaps.Clear();
            foreach (var s in strokes.Values) Release(s); strokes.Clear();
            foreach (var t in texts.Values) t.Dispose(); texts.Clear();
            Release(solid); solid = IntPtr.Zero; Release(layer); layer = IntPtr.Zero;
            Release(target); target = IntPtr.Zero;
        }

        public void Prepare(int w, int h) { try { if (Ok && target == IntPtr.Zero && w > 0 && h > 0 && !MakeTarget((uint)w, (uint)h)) Ok = false; } catch (Exception ex) { Why = ex.GetType().Name; Ok = false; } }
        // ---- a frame
        public bool Begin(int winW, int winH, out bool fresh)
        {
            fresh = false;
            if (!Ok || winW <= 0 || winH <= 0) return false;
            uint ww = (uint)winW, wh = (uint)winH;
            if (target == IntPtr.Zero) { if (!MakeTarget(ww, wh)) { Ok = false; return false; } fresh = true; }
            else if (tw != ww || th != wh)
            {
                var sz = new SizeU { W = ww, H = wh };
                if (Slot<ResizeFn>(target, 58)(target, ref sz) < 0) { if (!MakeTarget(ww, wh)) { Ok = false; return false; } }
                tw = ww; th = wh; fresh = true;
            }
            begin(target); InFrame = true; frame++;
            var id = new Mat { M11 = 1, M22 = 1 }; setT(target, ref id);
            setAA(target, 0);
            return true;
        }
        // false: drawing on the card failed for good (the caller goes back to the processor)
        public bool End(out bool lost)
        {
            lost = false; InFrame = false;
            int hr = end(target, IntPtr.Zero, IntPtr.Zero);
            if (frame % 120 == 0) Sweep();
            if ((uint)hr == 0x8899000C) // the card was reset (driver update, sleep...): made again on the next frame
            {
                DropDevice(); lost = true;
                if (++resets > 5) { Why = "the graphics card keeps resetting"; Ok = false; return false; }
                return true;
            }
            resets = 0;
            if (hr < 0) { Why = "draw failed, 0x" + hr.ToString("X8"); Ok = false; return false; }
            return true;
        }

        // ---- state
        public void SetTransform(float a, float b, float c, float d, float e, float f) { var mt = new Mat { M11 = a, M12 = b, M21 = c, M22 = d, Dx = e, Dy = f }; setT(target, ref mt); }
        public void SetAA(bool on) { setAA(target, on ? 0 : 1); }
        public void PushAxis(RectangleF r) { var rf = new RectF(r); pushA(target, ref rf, 1); } // aliased: clips land on whole pixels like GDI+
        public void PopAxis() { popA(target); }
        public void PushLayer(IntPtr geo, bool aa)
        {
            var lp = new LayerParams { Bounds = new RectF { L = -1e7f, T = -1e7f, R = 1e7f, B = 1e7f }, Mask = geo, MaskAA = aa ? 0 : 1, MaskT = new Mat { M11 = 1, M22 = 1 }, Opacity = 1, OpBrush = IntPtr.Zero, Options = 0 };
            pushL(target, ref lp, layer);
        }
        public void PopLayer() { popL(target); }
        public void Clear(Color c) { var cf = new ColorF(c); clear(target, ref cf); }

        // ---- shapes
        public void FillRect(RectangleF r, IntPtr b) { var rf = new RectF(r); fRect(target, ref rf, b); }
        public void DrawRect(RectangleF r, IntPtr b, float w, IntPtr st) { var rf = new RectF(r); dRect(target, ref rf, b, w, st); }
        public void FillRR(RectangleF r, float rad, IntPtr b) { rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2); var rr = new RRect { R = new RectF(r), Rx = rad, Ry = rad }; fRR(target, ref rr, b); }
        public void DrawRR(RectangleF r, float rad, IntPtr b, float w, IntPtr st) { rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2); var rr = new RRect { R = new RectF(r), Rx = rad, Ry = rad }; dRR(target, ref rr, b, w, st); }
        public void FillEllipse(RectangleF r, IntPtr b) { var e = new Ell { C = new Pt(r.X + r.Width / 2, r.Y + r.Height / 2), Rx = r.Width / 2, Ry = r.Height / 2 }; fEll(target, ref e, b); }
        public void DrawEllipse(RectangleF r, IntPtr b, float w, IntPtr st) { var e = new Ell { C = new Pt(r.X + r.Width / 2, r.Y + r.Height / 2), Rx = r.Width / 2, Ry = r.Height / 2 }; dEll(target, ref e, b, w, st); }
        public void DrawLine(float x1, float y1, float x2, float y2, IntPtr b, float w, IntPtr st) { dLine(target, new Pt(x1, y1), new Pt(x2, y2), b, w, st); }
        public void FillGeo(IntPtr geo, IntPtr b) { fGeo(target, geo, b, IntPtr.Zero); }
        public void DrawGeo(IntPtr geo, IntPtr b, float w, IntPtr st) { dGeo(target, geo, b, w, st); }

        // a GDI+ path as a card shape (released by the caller)
        public IntPtr Geometry(GraphicsPath p, bool filled)
        {
            IntPtr geo, sink;
            if (mkGeo(factory, out geo) < 0 || geo == IntPtr.Zero) return IntPtr.Zero;
            if (openGeo == null) openGeo = Slot<OpenFn>(geo, 17);
            if (openGeo(geo, out sink) < 0 || sink == IntPtr.Zero) { Release(geo); return IntPtr.Zero; }
            if (sinkBegin == null)
            {
                sinkFill = Slot<SetIntFn>(sink, 3); sinkBegin = Slot<BeginFigFn>(sink, 5); sinkEnd = Slot<SetIntFn>(sink, 8);
                sinkClose = Slot<CloseFn>(sink, 9); sinkLine = Slot<AddLineFn>(sink, 10); sinkBez = Slot<AddBezFn>(sink, 11);
            }
            try
            {
                if (p.PointCount == 0) { sinkClose(sink); Release(sink); return geo; }
                sinkFill(sink, p.FillMode == FillMode.Winding ? 1 : 0);
                var pts = p.PathPoints; var types = p.PathTypes;
                bool open = false; int fb = filled ? 0 : 1;
                for (int i = 0; i < pts.Length; )
                {
                    int t = types[i] & 0x07;
                    if (t == 0) { if (open) sinkEnd(sink, 0); sinkBegin(sink, new Pt(pts[i]), fb); open = true; if ((types[i] & 0x80) != 0) { sinkEnd(sink, 1); open = false; } i++; continue; }
                    if (!open) { sinkBegin(sink, new Pt(pts[i]), fb); open = true; }
                    if (t == 3 && i + 2 < pts.Length)
                    {
                        var bz = new Bez { A = new Pt(pts[i]), B = new Pt(pts[i + 1]), C = new Pt(pts[i + 2]) };
                        sinkBez(sink, ref bz);
                        bool close = (types[i + 2] & 0x80) != 0; i += 3;
                        if (close) { sinkEnd(sink, 1); open = false; }
                        continue;
                    }
                    sinkLine(sink, new Pt(pts[i]));
                    bool cl = (types[i] & 0x80) != 0; i++;
                    if (cl) { sinkEnd(sink, 1); open = false; }
                }
                if (open) sinkEnd(sink, 0);
                sinkClose(sink);
            }
            catch { Release(sink); Release(geo); return IntPtr.Zero; }
            Release(sink);
            return geo;
        }

        // ---- line styles (round ends and corners), kept
        readonly Dictionary<int, IntPtr> strokes = new Dictionary<int, IntPtr>();
        public IntPtr Stroke(Pen pen)
        {
            int sc = Cap(pen.StartCap), ec = Cap(pen.EndCap), lj = pen.LineJoin == LineJoin.Round ? 2 : pen.LineJoin == LineJoin.Bevel ? 1 : 3;
            if (sc == 0 && ec == 0 && lj == 3) return IntPtr.Zero; // the default
            int key = sc | (ec << 4) | (lj << 8);
            IntPtr st;
            if (strokes.TryGetValue(key, out st)) return st;
            var sp = new StrokeProps { StartCap = sc, EndCap = ec, DashCap = 0, LineJoin = lj, MiterLimit = 10, DashStyle = 0 };
            if (mkStroke(factory, ref sp, IntPtr.Zero, 0, out st) < 0) st = IntPtr.Zero;
            strokes[key] = st; return st;
        }
        static int Cap(LineCap c) { return c == LineCap.Round ? 2 : c == LineCap.Square ? 1 : c == LineCap.Triangle ? 3 : 0; }

        // ---- brushes: the solid one is reused (its color is changed); gradients and pictures are made for the call
        public struct BrushUse : IDisposable
        {
            public IntPtr P; public bool Ok; public bool Own;
            public void Dispose() { if (Own) Release(P); }
        }
        public BrushUse PenBrush(Pen pen)
        {
            if (pen.PenType == PenType.SolidColor) { var c = new ColorF(pen.Color); solidColor(solid, ref c); return new BrushUse { P = solid, Ok = pen.Color.A > 0 }; }
            var b = pen.Brush; var u = BrushFor(b, null);
            if (!(b is SolidBrush) || u.P != solid) { } // a gradient pen: its own brush, released by the caller
            b.Dispose(); return u;
        }
        public BrushUse BrushFor(Brush b, Gfx gfx)
        {
            var sb = b as SolidBrush;
            if (sb != null) { var c = new ColorF(sb.Color); solidColor(solid, ref c); return new BrushUse { P = solid, Ok = sb.Color.A > 0 }; }
            try
            {
                var lb = b as LinearGradientBrush;
                if (lb != null) return Linear(lb);
                var pb = b as PathGradientBrush;
                if (pb != null) return Radial(pb);
                var tb = b as TextureBrush;
                if (tb != null) return Texture(tb);
            }
            catch (Exception ex) { if (!brushLogged) { brushLogged = true; Paths.Log(ex, "card brush"); } }
            return new BrushUse();
        }
        bool brushLogged;
        BrushUse Linear(LinearGradientBrush lb)
        {
            var cols = lb.LinearColors; var r = lb.Rectangle;
            LinInfo li = Gfx.LinOf(lb) ?? new LinInfo { A = new PointF(r.Left, r.Y + r.Height / 2), B = new PointF(r.Right, r.Y + r.Height / 2) };
            var stops = new[] { new Stop { Pos = 0, C = new ColorF(cols[0]) }, new Stop { Pos = 1, C = new ColorF(cols[1]) } };
            IntPtr coll; if (mkStops(target, stops, 2, 0, 0, out coll) < 0) return new BrushUse();
            var lp = new LinProps { A = new Pt(li.A), B = new Pt(li.B) };
            IntPtr br; int hr = mkLin(target, ref lp, IntPtr.Zero, coll, out br); Release(coll);
            return hr < 0 ? new BrushUse() : new BrushUse { P = br, Ok = true, Own = true };
        }
        BrushUse Radial(PathGradientBrush pb)
        {
            var r = pb.Rectangle; var cp = pb.CenterPoint;
            var list = new List<Stop>();
            ColorBlend cb = null; try { cb = pb.InterpolationColors; if (cb != null && (cb.Colors == null || cb.Colors.Length < 2)) cb = null; } catch { cb = null; }
            if (cb != null)
                for (int i = cb.Colors.Length - 1; i >= 0; i--) list.Add(new Stop { Pos = 1 - cb.Positions[i], C = new ColorF(cb.Colors[i]) }); // GDI+ counts from the edge in
            else
            {
                var sc = pb.SurroundColors;
                list.Add(new Stop { Pos = 0, C = new ColorF(pb.CenterColor) });
                list.Add(new Stop { Pos = 1, C = new ColorF(sc != null && sc.Length > 0 ? sc[0] : Color.Transparent) });
            }
            var arr = list.ToArray();
            IntPtr coll; if (mkStops(target, arr, (uint)arr.Length, 0, 0, out coll) < 0) return new BrushUse();
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            var rp = new RadProps { C = new Pt(cx, cy), O = new Pt(cp.X - cx, cp.Y - cy), Rx = r.Width / 2, Ry = r.Height / 2 };
            IntPtr br; int hr = mkRad(target, ref rp, IntPtr.Zero, coll, out br); Release(coll);
            return hr < 0 ? new BrushUse() : new BrushUse { P = br, Ok = true, Own = true };
        }
        BrushUse Texture(TextureBrush tb)
        {
            var ti = Gfx.TexOf(tb);
            if (ti == null || ti.Img == null) return new BrushUse();
            IntPtr bmp = BitmapFor(ti.Img, 0); if (bmp == IntPtr.Zero) return new BrushUse();
            var e = tb.Transform.Elements;
            int ext = tb.WrapMode == WrapMode.Clamp ? 0 : tb.WrapMode == WrapMode.Tile ? 1 : 2;
            var bbp = new BmpBrushProps { ExtX = ext, ExtY = ext, Interp = 1 };
            var bp = new BrushProps { Opacity = ti.Alpha, T = new Mat { M11 = e[0], M12 = e[1], M21 = e[2], M22 = e[3], Dx = e[4], Dy = e[5] } };
            IntPtr br; if (mkBmpBrush(target, bmp, ref bbp, ref bp, out br) < 0) return new BrushUse();
            return new BrushUse { P = br, Ok = true, Own = true };
        }

        // ---- pictures: each GDI+ picture is copied to the card once (again only when it is drawn into)
        sealed class CardBmp { public IntPtr P; public float Ver; public long Used; public int W, H; }
        readonly Dictionary<Image, CardBmp> bitmaps = new Dictionary<Image, CardBmp>();
        long frame; long uploadBytes;
        public IntPtr BitmapFor(Image img, float ver)
        {
            CardBmp cb;
            if (bitmaps.TryGetValue(img, out cb))
            {
                if (cb.Ver == ver && cb.W == img.Width && cb.H == img.Height) { cb.Used = frame; return cb.P; }
                Release(cb.P); bitmaps.Remove(img);
            }
            var bm = img as Bitmap; if (bm == null) return IntPtr.Zero;
            int w = bm.Width, h = bm.Height; if (w <= 0 || h <= 0) return IntPtr.Zero;
            BitmapData d = null; IntPtr p = IntPtr.Zero;
            try
            {
                d = bm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                var props = new BmpProps { Px = new PixFmt { Format = 87, Alpha = 1 }, DpiX = 96, DpiY = 96 }; // premultiplied, like GDI+ PArgb
                if (mkBmp(target, new SizeU { W = (uint)w, H = (uint)h }, d.Scan0, (uint)d.Stride, ref props, out p) < 0) p = IntPtr.Zero;
            }
            catch { p = IntPtr.Zero; }
            finally { if (d != null) try { bm.UnlockBits(d); } catch { } }
            if (p == IntPtr.Zero) return IntPtr.Zero;
            bitmaps[img] = new CardBmp { P = p, Ver = ver, Used = frame, W = w, H = h };
            uploadBytes += (long)w * h * 4;
            return p;
        }
        public void DrawBitmap(IntPtr bmp, RectangleF dst, RectangleF src, float alpha, int interp)
        {
            var d = new RectF(dst); var s = new RectF(src);
            dBmp(target, bmp, ref d, alpha, interp, ref s);
        }
        // pictures not drawn for a while leave the card (most are text the launcher no longer shows)
        void Sweep()
        {
            var old = bitmaps.Where(kv => frame - kv.Value.Used > 600).Select(kv => kv.Key).ToList();
            foreach (var k in old) { Release(bitmaps[k].P); bitmaps.Remove(k); }
            if (texts.Count > 200) { foreach (var t in texts.Values) t.Dispose(); texts.Clear(); }
        }
        readonly Dictionary<string, Bitmap> texts = new Dictionary<string, Bitmap>();
        public Bitmap TextBitmap(string key, Func<Bitmap> make)
        {
            Bitmap b; if (texts.TryGetValue(key, out b)) return b;
            try { b = make(); } catch { return null; }
            texts[key] = b; return b;
        }

        public void Dispose() { DropDevice(); Release(factory); factory = IntPtr.Zero; Ok = false; }
    }

    // ---- the graphics card's driver takes a few hundred ms to start the first time. It is started on its own
    // thread while the launcher gets ready, so the first Direct2D frame does not freeze the opening animation.
    static class GpuWarm
    {
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, IntPtr levels, uint n, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint ReleaseFn(IntPtr self);
        static IntPtr dev, ctx; static System.Threading.Thread th;
        public static void Start()
        {
            if (Type.GetType("Mono.Runtime") != null || Environment.GetEnvironmentVariable("JBPL_NOD2D") == "1") return;
            try
            {
                th = new System.Threading.Thread(() =>
                {
                    var sw = Stopwatch.StartNew();
                    try { int lvl; int hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out lvl, out ctx); Paths.Trace("graphics card started early in " + sw.ElapsedMilliseconds + " ms" + (hr < 0 ? " (failed 0x" + hr.ToString("X8") + ")" : "")); }
                    catch (Exception ex) { Paths.Trace("graphics card early start: " + ex.GetType().Name); }
                }) { IsBackground = true, Name = "gpu warm" };
                th.Start();
            }
            catch { }
        }
        public static void Wait(int ms) { try { if (th != null) th.Join(ms); } catch { } }
        static void Rel(IntPtr o) { if (o == IntPtr.Zero) return; try { var f = (ReleaseFn)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), 2 * IntPtr.Size), typeof(ReleaseFn)); f(o); } catch { } }
        public static void Done() { Wait(0); if (th != null && th.IsAlive) return; Rel(ctx); Rel(dev); ctx = dev = IntPtr.Zero; }
    }

    // ---- what the launcher calls itself
    static class Branding
    {
        public const string Over = "COMPLETE COLLECTION LAUNCHER";
        public const string Title = "THE JACKBOX PARTY PACK";
        public const string Footer = "\u00A9 2026 Jackbox Games, Inc.";
    }

    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        public static bool OursInFront()
        {
            try { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return pid == (uint)Process.GetCurrentProcess().Id; }
            catch { return true; }
        }
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [DllImport("gdi32.dll")] public static extern bool GdiFlush();
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] public static extern int GetUpdateRgn(IntPtr hWnd, IntPtr hRgn, bool erase);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int x1, int y1, int x2, int y2);
        [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, int cx1, int cy1, uint rop);
        [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);
        [StructLayout(LayoutKind.Sequential)] public struct BIH { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("gdi32.dll", EntryPoint = "CreateDIBSection")] public static extern IntPtr CreateDib(IntPtr hdc, ref BIH bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        public static void TryDpiAware() { try { SetProcessDPIAware(); } catch { } }

        // --- frame pacing: wait for the desktop compositor, which runs at the monitor refresh rate
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("dwmapi.dll")] static extern int DwmIsCompositionEnabled(out bool enabled);
        [StructLayout(LayoutKind.Sequential)] struct NativeMsg { public IntPtr hwnd; public uint msg; public IntPtr wParam, lParam; public uint time; public int x, y; }
        [DllImport("user32.dll")] static extern bool PeekMessage(out NativeMsg msg, IntPtr hWnd, uint min, uint max, uint remove);

        static readonly bool fakeVsync = Environment.GetEnvironmentVariable("JBPL_FAKE_VSYNC") == "1";
        public static bool VsyncAvailable()
        {
            if (fakeVsync) return true;
            try { bool on; return DwmIsCompositionEnabled(out on) == 0 && on; } catch { return false; }
        }
        public static bool WaitForVsync()
        {
            if (fakeVsync) { System.Threading.Thread.Sleep(7); return true; }
            try { return DwmFlush() == 0; } catch { return false; }
        }
        public static bool AppIdle() { try { NativeMsg m; return !PeekMessage(out m, IntPtr.Zero, 0, 0, 0); } catch { return false; } }

        public static float DpiScale()
        {
            try { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f); } catch { return 1f; }
        }

        // The box guy picture is stored as a photo (JPEG, small) plus its see-through outline (a tiny PNG),
        // put back together here: about a quarter of the size of one PNG, and it looks the same.
        public static Image Splash()
        {
            using (var rgb = (Bitmap)Res("splash_rgb.jpg"))
            using (var al = (Bitmap)Res("splash_a.png"))
            {
                int w = rgb.Width, h = rgb.Height;
                var outB = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                var r0 = new Rectangle(0, 0, w, h);
                var dc = rgb.LockBits(r0, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var da = al.LockBits(r0, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var dout = outB.LockBits(r0, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var pc = new byte[dc.Stride * h]; var pa = new byte[da.Stride * h];
                    Marshal.Copy(dc.Scan0, pc, 0, pc.Length); Marshal.Copy(da.Scan0, pa, 0, pa.Length);
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            pc[y * dc.Stride + x * 4 + 3] = pa[y * da.Stride + x * 4]; // the outline's grey level becomes the alpha
                    for (int y = 0; y < h; y++) Marshal.Copy(pc, y * dc.Stride, IntPtr.Add(dout.Scan0, y * dout.Stride), w * 4);
                }
                finally { rgb.UnlockBits(dc); al.UnlockBits(da); outB.UnlockBits(dout); }
                return outB;
            }
        }

        public static bool HasRes(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceInfo(name) != null; }
        public static Image Res(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return new Bitmap(16, 16);
                using (var img = Image.FromStream(s)) return new Bitmap(img);
            }
        }
    }

    // =====================================================================
    // Background music (Windows MCI, plays mp3 and loops)
    // =====================================================================
    class Music
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string cmd, StringBuilder ret, int retLen, IntPtr cb);
        const string Alias = "jbpl_bgm";
        const int MaxVol = 550; // MCI volume range is 0 to 1000
        bool ok, playing; int lastVol = -1;
        public float Vol;
        public static float Level = 1; // 0 to 1, from the General settings
        public bool Available { get { return ok; } }

        public Music() : this(Paths.MusicFile) { }
        bool ready; string file;
        // the file is opened by Open(), called a moment after the launcher has opened (opening it takes Windows
        // about 0.1 s, which froze the opening animation). It has to be the window's own thread: the music
        // device did not open from a thread of its own.
        public Music(string file)
        {
            this.file = file;
            try { ok = File.Exists(file); } catch { ok = false; } // no music file: the music button is hidden
        }
        public void Open()
        {
            if (!ok || ready) return;
            try
            {
                Send("close " + Alias);
                ok = Send("open \"" + file + "\" type mpegvideo alias " + Alias) == 0;
                if (ok) { lastVol = -1; SetVol(0); ready = true; }
            }
            catch { ok = false; }
        }

        static int Send(string cmd) { try { return mciSendString(cmd, null, 0, IntPtr.Zero); } catch { return -1; } }
        static void Cmd(string c) { Send(c); }

        void SetVol(float v)
        {
            int n = (int)(Math.Max(0, Math.Min(1, v)) * MaxVol * Level * Level);
            if (n == lastVol) return;
            lastVol = n;
            Cmd("setaudio " + Alias + " volume to " + n);
        }

        public void Update(float target, float dt, float fadeSeconds)
        {
            if (!ok || !ready) return; // still opening: the fade starts once it is open
            float step = dt / fadeSeconds;
            if (Vol < target) Vol = Math.Min(target, Vol + step); else if (Vol > target) Vol = Math.Max(target, Vol - step);
            if (target > 0 && !playing) { Cmd("play " + Alias + " repeat"); playing = true; }
            SetVol(Vol * Vol);
            if (Vol <= 0 && target <= 0 && playing) { Cmd("pause " + Alias); playing = false; }
        }

        public void Close() { if (ok && ready) { Send("stop " + Alias); Send("close " + Alias); } ok = false; ready = false; }
    }

    // =====================================================================
    // The box guy, popping out of the launcher: his own see-through window sitting on the launcher's
    // top-left corner, so he can stick out past its edge. Clicks on the empty space around him go
    // through to whatever is underneath (Windows does that for fully see-through pixels).
    // =====================================================================
    sealed class GuyWindow : Form
    {
        public const float LW = 520, LH = 510;        // size in launcher units (room to grow, flip and jump)
        public const float OX = -222, OY = -314;      // top-left, relative to the launcher's inside
        public const float GH = 176;                  // the box guy's height
        public const float GuyX = 146, Ground = 410;   // where he stands inside this window (feet at y 96 of the launcher)
        readonly float scale;
        readonly Bitmap guyBmp, glowBmp;
        Bitmap frame;
        const float GlowPad = 20;
        public Action Pressed;                        // set by the launcher
        public bool Hovered;

        public GuyWindow(Image guy, float scale)
        {
            this.scale = scale;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.Manual;
            Text = "";
            float gw = guy.Width * GH / guy.Height;
            guyBmp = new Bitmap(Math.Max(1, (int)Math.Round(gw * scale)), Math.Max(1, (int)Math.Round(GH * scale)), PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(guyBmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(guy, new Rectangle(0, 0, guyBmp.Width, guyBmp.Height));
            }
            // a soft pink glow around him, like the stage lights (his shape, blurred, in pink)
            {
                int sw = Math.Max(4, (int)((gw + GlowPad * 2) / 4)), sh = Math.Max(4, (int)((GH + GlowPad * 2) / 4));
                using (var small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb))
                {
                    using (var g = Gfx.Open(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.DrawImage(guy, new RectangleF(GlowPad / 4, GlowPad / 4, gw / 4, GH / 4));
                    }
                    var d = small.LockBits(new Rectangle(0, 0, sw, sh), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                    var px = new byte[d.Stride * sh];
                    Marshal.Copy(d.Scan0, px, 0, px.Length);
                    for (int i = 0; i < px.Length; i += 4) { px[i] = 142; px[i + 1] = 60; px[i + 2] = 255; px[i + 3] = (byte)(px[i + 3] * 0.5); }
                    Marshal.Copy(px, 0, d.Scan0, px.Length);
                    small.UnlockBits(d);
                    Launcher.BlurSmall(small);
                    glowBmp = new Bitmap(Math.Max(1, (int)((gw + GlowPad * 2) * scale)), Math.Max(1, (int)((GH + GlowPad * 2) * scale)), PixelFormat.Format32bppPArgb);
                    using (var g = Gfx.Open(glowBmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(small, new Rectangle(0, 0, glowBmp.Width, glowBmp.Height), 0, 0, sw, sh, GraphicsUnit.Pixel, ia); }
                    }
                }
            }
            int fw = Math.Max(1, (int)Math.Ceiling(LW * scale)), fh = Math.Max(1, (int)Math.Ceiling(LH * scale));
            // the picture is drawn straight into the bitmap Windows shows (no copying every frame)
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            try
            {
                var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = fw, biHeight = -fh, biPlanes = 1, biBitCount = 32 };
                dibBmp = CreateDIBSection(sdc, ref bi, 0, out dibBits, IntPtr.Zero, 0);
                if (dibBmp != IntPtr.Zero) { dibDc = Native.CreateCompatibleDC(sdc); dibOld = Native.SelectObject(dibDc, dibBmp); }
            }
            finally { Native.ReleaseDC(IntPtr.Zero, sdc); }
            frame = dibBmp != IntPtr.Zero ? new Bitmap(fw, fh, fw * 4, PixelFormat.Format32bppPArgb, dibBits) : new Bitmap(fw, fh, PixelFormat.Format32bppPArgb);
            Size = frame.Size;
        }

        public float GuyW { get { return guyBmp.Width / scale; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x80 | 0x08000000; // layered (see-through), tool window (no taskbar), no focus steal
                return cp;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        // draws him and puts the window at (screen) x, y
        public void Show(int x, int y, float dx, float dy, float tilt, float squash, float alpha) { Show(x, y, dx, dy, tilt, squash, alpha, 1f, false, 0f); }
        // Fast path: when only his place on screen changes (most of a hop), the window is just moved;
        // Windows keeps the picture, so nothing is redrawn and old and new pictures can never mix.
        float pDx = float.NaN, pDy, pTilt, pSquash, pSize, pSpin, pFace; byte pAlpha; bool pushedOnce;
        [DllImport("user32.dll", EntryPoint = "SetWindowPos")] static extern bool MoveOnly(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        public void Show(int x, int y, float dx, float dy, float tilt, float squash, float alpha, float size, bool mirror, float spin)
        { Show(x, y, dx, dy, tilt, squash, alpha, size, mirror ? -1f : 1f, spin); }
        // faceX: 1 = facing right, -1 = mirrored; in between he is turning (squeezed sideways, like a card flipping)
        public void Show(int x, int y, float dx, float dy, float tilt, float squash, float alpha, float size, float faceX, float spin)
        {
            bool mirror = faceX < 0;
            byte op = (byte)Math.Max(0, Math.Min(255, (int)(alpha * 255)));
            if (pushedOnce && dx == pDx && dy == pDy && tilt == pTilt && squash == pSquash && size == pSize && spin == pSpin && faceX == pFace && op == pAlpha)
            {
                if (Left != x || Top != y) MoveOnly(Handle, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010); // no size, no z-order, no activate
                return;
            }
            pDx = dx; pDy = dy; pTilt = tilt; pSquash = squash; pSize = size; pSpin = spin; pFace = faceX; pAlpha = op; pushedOnce = true;
            using (var g = Gfx.Open(frame))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float w = GuyW, h = GH;
                // he turns and squashes around his feet (the bottom of the box)
                float fx = (GuyX + w / 2 + dx) * scale, fy = (Ground + dy) * scale;
                g.TranslateTransform(fx, fy);
                if (Math.Abs(spin) > 0.01f)
                {
                    // a flip: turns around his middle, not his feet
                    float mid = h / 2 * size * scale;
                    g.TranslateTransform(0, -mid); g.RotateTransform(spin); g.TranslateTransform(0, mid);
                }
                g.RotateTransform(tilt);
                g.ScaleTransform((1 + squash * 0.5f) * size * (Math.Abs(faceX) < 0.06f ? (mirror ? -0.06f : 0.06f) : faceX), (1 - squash) * size);
                g.DrawImage(guyBmp, new RectangleF(-w / 2 * scale, -h * scale, w * scale, h * scale));
            }
            Push(x, y, op);
        }

        // one bitmap kept for the window's whole life (making a new one every frame was slow, so frames came late)
        IntPtr dibBmp = IntPtr.Zero, dibDc = IntPtr.Zero, dibBits = IntPtr.Zero, dibOld = IntPtr.Zero;
        void Push(int x, int y, byte opacity)
        {
            if (dibBmp == IntPtr.Zero) { PushLayered(this, frame, x, y, opacity); return; }
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            try
            {
                Native.GdiFlush();
                if (Width != frame.Width || Height != frame.Height)
                    SetWindowPos(Handle, IntPtr.Zero, x, y, frame.Width, frame.Height, 0x0010 | 0x0004);
                var size = new Native.SIZE(frame.Width, frame.Height);
                var src = new Native.POINT(0, 0);
                var top = new Native.POINT(x, y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, dibDc, ref src, 0, ref blend, 2))
                    throw new Exception("layered window failed");
            }
            finally { Native.ReleaseDC(IntPtr.Zero, screenDc); }
        }
        void FreeDib()
        {
            try
            {
                if (dibDc != IntPtr.Zero) { Native.SelectObject(dibDc, dibOld); Native.DeleteDC(dibDc); dibDc = IntPtr.Zero; }
                if (dibBmp != IntPtr.Zero) { Native.DeleteObject(dibBmp); dibBmp = IntPtr.Zero; }
            }
            catch { }
        }

        // puts a premultiplied picture on a see-through (layered) window at screen x, y
        internal static void PushLayered(Form f, Bitmap frame, int x, int y, byte opacity)
        {
            IntPtr Handle = f.Handle;
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                // Windows wants pre-blended (premultiplied) pixels here; the frame is drawn in exactly that
                // format, so its pixels are copied straight into a matching bitmap (soft edges stay clean)
                var bi = new BITMAPINFOHEADER { biSize = 40, biWidth = frame.Width, biHeight = -frame.Height, biPlanes = 1, biBitCount = 32 };
                IntPtr bits;
                hBmp = CreateDIBSection(screenDc, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (hBmp == IntPtr.Zero) throw new Exception("no bitmap for the box guy");
                var data = frame.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    var row = new byte[frame.Width * 4];
                    for (int r = 0; r < frame.Height; r++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0, r * data.Stride), row, 0, row.Length);
                        Marshal.Copy(row, 0, IntPtr.Add(bits, r * frame.Width * 4), row.Length);
                    }
                }
                finally { frame.UnlockBits(data); }
                old = Native.SelectObject(memDc, hBmp);
                // only a size change needs SetWindowPos; the move happens inside UpdateLayeredWindow together with the new picture
                // (moving first, then drawing, showed the old picture at the new place for a moment: a double image)
                if (f.Width != frame.Width || f.Height != frame.Height)
                    SetWindowPos(Handle, IntPtr.Zero, x, y, frame.Width, frame.Height, 0x0010 | 0x0004); // no activate, keep order
                var size = new Native.SIZE(frame.Width, frame.Height);
                var src = new Native.POINT(0, 0);
                var top = new Native.POINT(x, y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2))
                    throw new Exception("layered window failed");
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, old); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left && Pressed != null) Pressed(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hovered = true; Cursor = Cursors.Hand; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hovered = false; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { guyBmp.Dispose(); glowBmp.Dispose(); frame.Dispose(); }
            FreeDib();
            base.Dispose(disposing);
        }
    }

    // =====================================================================
    // The window buttons as cardboard tags hanging over the launcher's top edge
    // =====================================================================

    // =====================================================================
    // Goodbye joke: when you leave, the box guy leaps out of the monitor at you
    // =====================================================================
    sealed class GuyJump : Form
    {
        readonly Image guy; readonly Rectangle scr; readonly PointF start; readonly float h0;
        readonly Stopwatch sw = new Stopwatch();
        readonly Timer timer = new Timer { Interval = 15 };
        public Action Done;
        bool finished; Rectangle lastR;
        const double Pop = 0.16, Hop = 0.22, Crouch = 0.42, Leap = 0.24, Hold = 0.30, Fade = 0.30; // Crouch: the stare; Fade: he gets sucked back into the screen
        const double Rise = Pop + Hop * 2 + Crouch; // everything before the lunge

        public GuyJump(Image guy, PointF startCenter, float startHeight, Rectangle screen)
        {
            this.guy = guy; start = startCenter; h0 = startHeight; scr = screen;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; TopMost = true; Text = "";
            Bounds = new Rectangle((int)start.X, (int)start.Y, 1, 1);
            timer.Tick += delegate { Step(); };
        }
        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | 0x20 | 0x8; return cp; } } // layered, tool, no focus, click-through, topmost
        protected override bool ShowWithoutActivation { get { return true; } }

        // one picture the size of the screen, shared with Windows: each frame is drawn straight into it
        // (no new picture and no copying per frame, which is what made the jump stutter)
        IntPtr screenDc, memDc, hBmp, oldBmp, bits;
        [StructLayout(LayoutKind.Sequential)]
        struct BIH { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc, ref BIH bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        public void Begin()
        {
            screenDc = Native.GetDC(IntPtr.Zero);
            memDc = Native.CreateCompatibleDC(screenDc);
            var bi = new BIH { biSize = 40, biWidth = scr.Width, biHeight = -scr.Height, biPlanes = 1, biBitCount = 32 };
            hBmp = CreateDIBSection(screenDc, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (hBmp == IntPtr.Zero) throw new Exception("no picture for the goodbye jump");
            oldBmp = Native.SelectObject(memDc, hBmp);
            Show(); sw.Start(); timer.Interval = 10; timer.Start();
            Sfx.Play("goodbye");
            Step();
        }

        void Step()
        {
            if (finished) return;
            double t = sw.Elapsed.TotalSeconds;
            float aspect = (float)guy.Width / guy.Height;
            float cx, cy, h, rot = 0, alpha = 1, sq = 0;
            float bigH = scr.Height * 1.35f;
            var mid = new PointF(scr.X + scr.Width / 2f, scr.Y + scr.Height * 0.55f);
            // pops out, hops toward you twice (bigger each time), crouches, then LUNGES at your face
            float baseY = start.Y - h0 * 0.35f;
            Func<float, float> hopSize = k => h0 * (1 + 0.35f * k + 0.25f * k * k);
            if (t < Pop)
            {
                float f = (float)(t / Pop);
                cx = start.X; cy = start.Y - (float)Math.Sin(f * Math.PI * 0.5) * h0 * 0.35f;
                h = h0; sq = -0.15f * (float)Math.Sin(f * Math.PI); // stretches as he pops up
            }
            else if (t < Pop + Hop * 2)
            {
                int k = t < Pop + Hop ? 0 : 1;
                float f = (float)((t - Pop - Hop * k) / Hop);
                float k0 = k, k1 = k + 1;
                h = hopSize(k0) + (hopSize(k1) - hopSize(k0)) * f;
                // each hop lands a bit closer to the middle of the screen
                float pp = (k0 + f) / 3f;
                cx = start.X + (mid.X - start.X) * pp;
                cy = baseY + (mid.Y - baseY) * pp - (float)Math.Sin(f * Math.PI) * h0 * (0.7f + 0.3f * k);
                sq = f < 0.15f ? 0.22f * (1 - f / 0.15f) : f > 0.85f ? 0.25f * (f - 0.85f) / 0.15f : -0.12f * (float)Math.Sin((f - 0.15f) / 0.7f * Math.PI);
                rot = (k == 0 ? -1 : 1) * 10 * (float)Math.Sin(f * Math.PI);
            }
            else if (t < Pop + Hop * 2 + Crouch)
            {
                // the stare: tilts his head one way, then the other (curious)... a double-take... then trembles
                float f = (float)((t - Pop - Hop * 2) / Crouch);
                h = hopSize(2); cx = start.X + (mid.X - start.X) * (2 / 3f); cy = baseY + (mid.Y - baseY) * (2 / 3f);
                if (f < 0.6f) rot = (float)Math.Sin(f / 0.6f * Math.PI * 2) * 12;                               // curious head tilts
                else if (f < 0.75f) { float d = (f - 0.6f) / 0.15f; rot = (float)Math.Sin(d * Math.PI * 3) * 7 * (1 - d); sq = -0.1f * (1 - d); cy -= h0 * 0.12f * (float)Math.Sin(d * Math.PI); } // double-take
                else { float tr = (f - 0.75f) / 0.25f; cx += (float)Math.Sin(t * 120) * 5 * tr; sq = 0.3f * tr; } // trembling, squashing down to spring
            }
            else if (t < Rise + Leap)
            {
                // LUNGE: grows faster and faster toward your face, stretched with speed, wobbling
                float f = (float)((t - Rise) / Leap), e = f * f * f;
                float sx0 = start.X + (mid.X - start.X) * (2 / 3f), sy0 = baseY + (mid.Y - baseY) * (2 / 3f);
                cx = sx0 + (mid.X - sx0) * (float)Math.Sqrt(f);
                cy = sy0 + (mid.Y - sy0) * (float)Math.Sqrt(f) - (float)Math.Sin(f * Math.PI) * h0 * 0.6f;
                h = hopSize(2) + (bigH - hopSize(2)) * e;
                sq = -0.25f * (float)Math.Sin(f * Math.PI);
                rot = (float)Math.Sin(f * 22) * 9 * (1 - f);
            }
            else if (t < Rise + Leap + Hold)
            {
                // right in your face: the picture drawn last stays as it is; only the window shakes
                // (redrawing a screen-sized picture every frame is what made the end stutter)
                float f = (float)((t - Rise - Leap) / Hold);
                if (lastR.Width > 0)
                {
                    var rnd = new Random((int)(t * 1000));
                    int shake = (int)((1 - f * 0.6f) * scr.Height * 0.02f);
                    int sx = rnd.Next(-shake, shake + 1), sy = rnd.Next(-shake, shake + 1);
                    var size0 = new Native.SIZE(lastR.Width - Math.Abs(sx), lastR.Height - Math.Abs(sy));
                    var src0 = new Native.POINT(lastR.X - scr.X + Math.Max(0, -sx), lastR.Y - scr.Y + Math.Max(0, -sy));
                    var top0 = new Native.POINT(lastR.X + Math.Max(0, sx), lastR.Y + Math.Max(0, sy));
                    var bl = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
                    try { Native.UpdateLayeredWindow(Handle, screenDc, ref top0, ref size0, memDc, ref src0, 0, ref bl, 2); } catch { }
                }
                return;
            }
            else
            {
                // ...then he is sucked back into the screen like water down a drain, spinning, and is gone
                float f = (float)((t - Rise - Leap - Hold) / Fade);
                if (f >= 1) { Finish(); return; }
                float e = f * f;
                h = bigH * (1 - e) + 2;
                cx = mid.X; cy = mid.Y - (float)Math.Sin(f * Math.PI) * h0 * 0.3f;
                rot = 720 * e;
            }
            float w = h * aspect * (1 + sq * 0.5f); float hh = h * (1 - sq);
            // the picture's box on screen (with room for the tilt), cut to the screen
            float pad = Math.Max(w, hh) * 0.08f;
            var want = Rectangle.FromLTRB((int)(cx - w / 2 - pad), (int)(cy - hh / 2 - pad), (int)(cx + w / 2 + pad), (int)(cy + hh / 2 + pad));
            var r = Rectangle.Intersect(want, scr);
            if (r.Width < 2 || r.Height < 2) return;
            try
            {
                int lx = r.X - scr.X, ly = r.Y - scr.Y; // where this frame sits inside the screen-sized picture
                using (var frame = new Bitmap(r.Width, r.Height, scr.Width * 4, PixelFormat.Format32bppPArgb, IntPtr.Add(bits, (ly * scr.Width + lx) * 4)))
                using (var g = Gfx.Open(frame))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                    g.CompositingQuality = CompositingQuality.HighSpeed;
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.TranslateTransform(cx - r.X, cy - r.Y);
                    g.RotateTransform(rot);
                    g.DrawImage(guy, new RectangleF(-w / 2, -hh / 2, w, hh));
                }
                var size = new Native.SIZE(r.Width, r.Height);
                var src = new Native.POINT(lx, ly);
                var top = new Native.POINT(r.X, r.Y);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = (byte)(alpha * 255), AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2)) throw new Exception("layered window failed");
                lastR = r;
            }
            catch (Exception ex) { Paths.Log(ex, "goodbye jump"); Finish(); }
        }

        void Finish()
        {
            if (finished) return;
            finished = true; timer.Stop();
            try { Hide(); } catch { }
            try
            {
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, oldBmp); Native.DeleteObject(hBmp); hBmp = IntPtr.Zero; }
                if (memDc != IntPtr.Zero) { Native.DeleteDC(memDc); memDc = IntPtr.Zero; }
                if (screenDc != IntPtr.Zero) { Native.ReleaseDC(IntPtr.Zero, screenDc); screenDc = IntPtr.Zero; }
            }
            catch { }
            if (Done != null) Done();
        }
    }

    // =====================================================================
    // Splash: the box guy fades in and out on a see-through window
    // =====================================================================
    class Splash : Form
    {
        readonly Bitmap art;
        readonly Timer timer = new Timer { Interval = 15 };
        readonly Stopwatch clock = new Stopwatch();
        double offset;
        const double FadeIn = 0.35, Hold = 0.55, FadeOut = 0.3;
        readonly int cw, ch, aw, ah;

        // the splash is the window in front; as it closes it hands that spot to the launcher. Without this, Windows
        // gave the front to whatever app was open before, and the launcher opened behind everything.
        // (Windows only lets the app that is already in front choose who comes next, so this must happen here.)
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { if (Launcher.MainHwnd != IntPtr.Zero && !IsMono) Native.SetForegroundWindow(Launcher.MainHwnd); } catch { }
            base.OnFormClosing(e);
        }
        static readonly bool IsMono = Type.GetType("Mono.Runtime") != null;
        public Splash()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Boxguy Launcher";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            float scale = Native.DpiScale();
            var src = Native.Splash();
            aw = (int)(420 * scale); ah = src.Height * aw / src.Width;
            art = new Bitmap(aw, ah, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(art))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, aw, ah));
            }
            src.Dispose();
            cw = (int)(aw * 1.12f); ch = (int)(ah * 1.12f) + (int)(10 * scale);
            var wa = Screen.PrimaryScreen.WorkingArea;
            Bounds = new Rectangle(wa.X + (wa.Width - cw) / 2, wa.Y + (wa.Height - ch) / 2, cw, ch);
            timer.Tick += (s, e) => { if (!Frame() && failed && !IsDisposed) Close(); };
            Click += delegate { Skip(); };
            KeyDown += delegate { Skip(); };
        }

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x80000; /* WS_EX_LAYERED */ return cp; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Paths.Trace("splash shown");
            clock.Start();
            if (!Frame()) { Close(); return; }
            timer.Interval = 10;
            timer.Start();
        }

        void Unhook() { }

        protected override void OnFormClosed(FormClosedEventArgs e) { timer.Stop(); base.OnFormClosed(e); }

        void Skip()
        {
            double t = clock.Elapsed.TotalSeconds + offset;
            if (t < FadeIn + Hold) offset += (FadeIn + Hold) - t;
        }

        Bitmap canvas;
        bool failed;
        bool Frame()
        {
            double t = clock.Elapsed.TotalSeconds + offset;
            float alpha, s, bob = 0;
            if (t < FadeIn) { float k = (float)(t / FadeIn); alpha = Draw.EaseOut(k); s = 0.86f + 0.14f * Draw.EaseBack(k); }
            else if (t < FadeIn + Hold) { alpha = 1; s = 1; bob = (float)Math.Sin((t - FadeIn) * 3.2) * 4f; }
            else if (t < FadeIn + Hold + FadeOut)
            {
                float k = (float)((t - FadeIn - Hold) / FadeOut); alpha = 1 - Draw.EaseOut(k); s = 1 + 0.08f * Draw.EaseOut(k);
                // the launcher starts fading in under the splash as it fades out: one smooth hand-over, no empty desktop between
                if (Launcher.SplashLeaving != null) Launcher.SplashLeaving.Set();
            }
            else { Unhook(); timer.Stop(); Close(); return false; }

            try
            {
                if (canvas == null) canvas = new Bitmap(cw, ch, PixelFormat.Format32bppArgb);
                using (var g = Gfx.Open(canvas))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float w = aw * s, h = ah * s;
                    g.DrawImage(art, new RectangleF((cw - w) / 2, (ch - h) / 2 + bob, w, h));
                }
                SetBits(canvas, (byte)(255 * Draw.Clamp01(alpha)));
                return true;
            }
            catch (Exception ex) { Paths.Log(ex, "splash frame"); Unhook(); timer.Stop(); failed = true; return false; }
        }

        void SetBits(Bitmap bmp, byte opacity)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = Native.SelectObject(memDc, hBmp);
                var size = new Native.SIZE(bmp.Width, bmp.Height);
                var src = new Native.POINT(0, 0);
                var top = new Native.POINT(Left, Top);
                var blend = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2))
                    throw new Exception("layered window failed");
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, old); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { timer.Dispose(); art.Dispose(); if (canvas != null) canvas.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // =====================================================================
    // Launcher
    // =====================================================================
    class Launcher : Form
    {
        Pack[] packs;
        List<CustomPack> custom;

        // layout (96 dpi units)
        const int W = 1040, HeaderH = 88; static int H = 640; // H grows on tall screens and windows (portrait), so the grid gets the extra room
        internal const int WCONST = W;
        const int ToolY = 108, ToolH = 34;
        static int GridBottom { get { return H - 44; } }
        const int Row2Y = ToolY + ToolH + 8, Row2H = 50; // Games view: category icons and sort
        int GridY { get { return gamesView ? Row2Y + Row2H + 22 : 158; } }
        int GridClipTop { get { return gamesView ? Row2Y + Row2H + 4 : ToolY + ToolH + 2; } }
        // same left and right edges as SURPRISE ME above them
        static RectangleF CatR { get { return R(new RectangleF(W - 26 - 176, Row2Y + 2, 176, 26)); } }         // SORT menu button
        static RectangleF MatchR { get { return R(new RectangleF(W - 26 - 176, Row2Y + 31, 92, 19)); } }      // ANY OF THESE / ALL OF THESE
        // each category icon gets the width its label needs; the spare room is shared out evenly
        RectangleF[] iconRects;
        // just around a category's icon and label (the cell itself is stretched to share out spare room)
        RectangleF TagHug(int i)
        {
            var r = TagIconR(i);
            float w = Math.Min(r.Width - 2, Math.Max(34, Draw.W(null, fIcon, GameInfo.BaseTags[i].ToUpperInvariant())) + 14);
            return new RectangleF(r.X + r.Width / 2 - w / 2, r.Y + 1, w, r.Height - 2);
        }
        RectangleF TagIconR(int i)
        {
            if (iconRects == null)
            {
                var tags = GameInfo.BaseTags;
                var w = tags.Select(tg => Math.Max(50f, Draw.W(null, fIcon, tg.ToUpperInvariant()) + 12)).ToArray();
                float avail = CatR.X - 14 - (26 - EX) - 14, extra = Math.Max(0, (avail - w.Sum()) / tags.Length);
                iconRects = new RectangleF[tags.Length];
                float x = 26 - EX;
                for (int k = 0; k < tags.Length; k++)
                {
                    if (k == 10) x += 14; // gap before the play modes
                    iconRects[k] = new RectangleF(x, Row2Y, w[k] + extra, Row2H);
                    x += w[k] + extra;
                }
            }
            return iconRects[i];
        }
        int sortMode; float sortAnim;
        readonly List<string> catSel = new List<string>();
        bool catOpen; float catAnim;
        readonly List<KeyValuePair<string, RectangleF>> catChips = new List<KeyValuePair<string, RectangleF>>();
        RectangleF catPanelR;
        // grid layout with optional group headers (Games view sorted by pack or category)
        readonly List<RectangleF> slotR = new List<RectangleF>();
        readonly List<KeyValuePair<string, float>> groupHeads = new List<KeyValuePair<string, float>>();
        readonly List<string> groupCounts = new List<string>();
        float contentBottom;
        // scrollbar dragging
        RectangleF thumbR, trackR; bool dragThumb; float dragOff, thumbHover;
        const int DY = 22, RDY = 11; // the detail page sits a little lower in the taller window
        int Cols = 4; float GapX = 20, tgtW = 232, curW = 232;
        float TileWNow { get { return curW; } }
        float TileHNow { get { return curW * 215f / 460f; } }
        float CapH { get { return gamesView || filter == 2 ? 56 : 44; } } // games: name and player count under every tile; Recent: when it was played, under every pack
        float PitchFor(float w) { return w * 215f / 460f + CapH; }
        float scroll, scrollTarget;
        static readonly RectangleF CoverR = new RectangleF(26, 152 + DY, 460, 215);
        static readonly RectangleF PlayR = new RectangleF(26, 388 + DY, 460, 62);
        static readonly RectangleF BackR = new RectangleF(26, 106 + DY, 136, 34);
        static readonly RectangleF FavR = new RectangleF(RightX + RightW - 38, 104 + RDY, 38, 38);

        // toolbar under the header
        static RectangleF ViewR { get { return L(new RectangleF(26, ToolY, 220, ToolH)); } }
        static RectangleF FilterR { get { return L(new RectangleF(26 + 220 + 14, ToolY, 330, ToolH)); } }
        static RectangleF PlayersR { get { return L(new RectangleF(26 + 220 + 14 + 330 + 14, ToolY, 206, ToolH)); } }
        static RectangleF SurpriseR { get { return R(new RectangleF(W - 26 - 176, ToolY, 176, ToolH)); } }
        static RectangleF MinusR { get { return new RectangleF(PlayersR.X + 4, PlayersR.Y + 4, 26, 26); } }
        static RectangleF PlusR { get { return new RectangleF(PlayersR.Right - 30, PlayersR.Y + 4, 26, 26); } }

        // grid items: a pack (Packs view) or a game (Games view)
        class Item { public Pack P; public Game G; public int PI, GI = -1; public string Key, FavKey; public bool Rec, RecUsed; }
        Item[] items = new Item[0];
        bool gamesView; int players, filter; // filter: 0 all, 1 favorites, 2 recent
        Prefs prefs;
        float viewAnim, filterAnim;
        int heroItem = -1, selGame = -1;
        double introBase = 1e12; float introStep = 55; // set when the window shows (loading takes a moment, and the intro must not play unseen)
        double shownAt = -1;
        public static IntPtr MainHwnd; // so the splash can hand the front spot to the launcher as it closes
        public static System.Threading.ManualResetEvent SplashGate;
        public static System.Threading.ManualResetEvent SplashLeaving = new System.Threading.ManualResetEvent(false); // the splash has started fading out // set when the splash has finished (null: no splash)
        bool waitingSplash;
        // time since the window appeared: the opening animations count from here, not from when loading began
        double SinceShown { get { return shownAt < 0 ? 0 : clock.Elapsed.TotalMilliseconds - shownAt; } }
        RectangleF[] heartR = new RectangleF[0];
        float[] favPop = new float[0];
        string overTool; readonly Dictionary<string, float> toolHover = new Dictionary<string, float>();
        bool overFav, overPackMenu; float favHover, packMenuHover, detailFavPop; RectangleF packMenuR;
        readonly List<RectangleF> chipHeartR = new List<RectangleF>(); int overChipHeart = -1;
        string toast; double toastUntil;
        // Surprise me
        bool spinning; List<int> spinSeq; int spinStep, spinGame; double nextSpin;
        readonly Random rng = new Random();
        static readonly RectangleF CloseR0 = new RectangleF(W - 12 - 36, 0, 36, 30);
        static readonly RectangleF MinR0 = new RectangleF(W - 12 - 108, 0, 36, 30);  // order: minimize, full screen, close (side by side)
        static readonly RectangleF FullR0 = new RectangleF(W - 12 - 72, 0, 36, 30);
        RectangleF CloseR { get { return Ext(CloseR0); } }
        RectangleF MinR { get { return Ext(MinR0); } }
        RectangleF FullR { get { return Ext(FullR0); } }
        RectangleF Ext(RectangleF r) { r.X += ExtX; return r; }
        // at full screen the main screen spreads to the screen edges: left things move left by EX, right things right
        static float EX;
        static RectangleF L(RectangleF r) { r.X -= EX; return r; }
        static RectangleF R(RectangleF r) { r.X += EX; return r; }
        // ---- fullscreen / TV mode: the whole launcher is scaled up to fill the screen
        bool fullscreen; float baseScale = 1f, offX, offY; Rectangle restoreBounds;
        float ExtX { get { return offX / scale; } } // how far the screen reaches past each side, in launcher units
        float fullHover; bool overFull;
        // the search field and the round buttons share one dark pod, centered on the title's height
        const float RowY = 35, HBtn = 34, SearchW = 236; // the header row: search and round buttons, centered on the title
        RectangleF MusicR { get { return MusicR0.IsEmpty ? MusicR0 : R(MusicR0); } }
        RectangleF MusicR0 = new RectangleF(W - 26 - HBtn, RowY, HBtn, HBtn);
        RectangleF GearR { get { return GearR0.IsEmpty ? GearR0 : R(GearR0); } }
        RectangleF GearR0 = new RectangleF(W - 26 - HBtn * 2 - 8, RowY, HBtn, HBtn);
        RectangleF SfxR { get { return SfxR0.IsEmpty ? SfxR0 : R(SfxR0); } }
        RectangleF SfxR0 = new RectangleF(W - 26 - HBtn * 3 - 16, RowY, HBtn, HBtn);
        RectangleF SearchR { get { return SearchR0.IsEmpty ? SearchR0 : R(SearchR0); } }
        RectangleF SearchR0 = new RectangleF(W - 26 - HBtn * 3 - 16 - 14 - SearchW, RowY, SearchW, HBtn);
        RectangleF ClearR { get { return new RectangleF(SearchR.Right - 32, SearchR.Y + 6, 24, 24); } }
        bool HasMusic { get { return music != null && music.Available; } }
        // every kind of sound file Windows' own player can usually play (a file it cannot play is turned down when picked)
        static readonly string[] MusicTypes = { ".mp3", ".m4a", ".aac", ".mp4", ".wma", ".wav", ".flac", ".ogg", ".opus", ".aif", ".aiff" };
        string MusicPath()
        {
            if (!string.IsNullOrEmpty(prefs.MusicFile) && File.Exists(Path.Combine(Paths.Data, prefs.MusicFile))) return Path.Combine(Paths.Data, prefs.MusicFile); // your pick
            foreach (var ext in MusicTypes) { var f = Path.Combine(Paths.Data, "music" + ext); if (File.Exists(f)) return f; } // a music file you put in the data folder
            return BuiltInMusic();
        }

        // the lobby music lives inside the exe. Windows can only play it from a file, so it is unpacked once
        // to the Windows temp folder (not your folders) and played from there.
        static string BuiltInMusic()
        {
            try
            {
                string ext = ".m4a";
                var asm = Assembly.GetExecutingAssembly();
                var rs0 = asm.GetManifestResourceStream("music.m4a");
                if (rs0 == null) { rs0 = asm.GetManifestResourceStream("music.mp3"); ext = ".mp3"; } // older builds
                using (var rs = rs0)
                {
                    if (rs == null) return Paths.MusicFile;
                    string dir = Path.Combine(Path.GetTempPath(), "JackboxPartyLauncher");
                    string f = Path.Combine(dir, "music_" + rs.Length + ext);
                    if (File.Exists(f) && new FileInfo(f).Length == rs.Length) return f;
                    Directory.CreateDirectory(dir);
                    using (var fs = File.Create(f)) rs.CopyTo(fs);
                    return f;
                }
            }
            catch (Exception ex) { Paths.Log(ex, "built-in music"); return Paths.MusicFile; }
        }
        // the round header buttons shift over when there is no music button
        void LayoutHeaderButtons()
        {
            if (HasMusic)
            {
                // sound effects, music, then settings last at the far right (where people look for it)
                GearR0 = new RectangleF(W - 26 - HBtn, RowY, HBtn, HBtn);
                MusicR0 = new RectangleF(W - 26 - HBtn * 2 - 8, RowY, HBtn, HBtn);
                SfxR0 = new RectangleF(W - 26 - HBtn * 3 - 16, RowY, HBtn, HBtn);
            }
            else
            {
                MusicR0 = RectangleF.Empty;
                GearR0 = new RectangleF(W - 26 - HBtn, RowY, HBtn, HBtn);
                SfxR0 = new RectangleF(W - 26 - HBtn * 2 - 8, RowY, HBtn, HBtn);
            }
            SearchR0 = new RectangleF(SfxR0.X - 14 - SearchW, RowY, SearchW, HBtn);
        }
        void ChooseMusic(bool reset)
        {
            string name = null;
            if (!reset)
                using (var d = new OpenFileDialog { Title = "Pick the launcher music", Filter = "Music|" + string.Join(";", MusicTypes.Select(x => "*" + x)) + "|All files|*.*" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        // first a quick check that Windows can play it at all
                        var test = new Music(d.FileName); test.Open(); bool plays = test.Available; test.Close();
                        if (!plays) { Msg("Windows cannot play " + Path.GetExtension(d.FileName).TrimStart('.').ToUpperInvariant() + " files here. MP3, M4A, WMA and WAV always work.", false); music = new Music(MusicPath()); music.Open(); return; }
                        // a copy goes into the data folder, so the music keeps working if the original moves
                        name = "music_custom" + Path.GetExtension(d.FileName).ToLowerInvariant();
                        foreach (var old in MusicTypes) { var of = Path.Combine(Paths.Data, "music_custom" + old); if (old != Path.GetExtension(name)) try { if (File.Exists(of)) File.Delete(of); } catch { } }
                        try { music.Close(); } catch { }
                        File.Copy(d.FileName, Path.Combine(Paths.Data, name), true);
                    }
                    catch (Exception ex) { Paths.Log(ex, "music copy"); Msg("Could not copy that file.", false); music = new Music(MusicPath()); music.Open(); return; }
                }
            try { music.Close(); } catch { }
            prefs.MusicFile = name; prefs.Save();
            music = new Music(MusicPath()); music.Open();
            LayoutHeaderButtons(); DropLayers(); toolCacheKey = null;
            Msg(reset ? (HasMusic ? "Back to the original music." : "Music removed.") : HasMusic ? "New music set: " + Path.GetFileName(name) : "That file could not be played.", HasMusic || reset);
        }
        void ChooseGamesFolder(bool reset)
        {
            if (reset) prefs.GamesFolder = null;
            else
                using (var d = new FolderBrowserDialog { Description = "Pick the folder that holds your Jackbox pack folders", ShowNewFolderButton = false })
                {
                    try { d.SelectedPath = GamesDir; } catch { }
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    // stored relative to the launcher when it is inside it (like .\games), so the whole thing can be moved
                    string full = d.SelectedPath, b = baseDir.TrimEnd('\\') + "\\";
                    prefs.GamesFolder = full.StartsWith(b, StringComparison.OrdinalIgnoreCase) ? ".\\" + full.Substring(b.Length) : full;
                    if (full.TrimEnd('\\').Equals(baseDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) prefs.GamesFolder = null;
                }
            prefs.Save();
            foundExes.Clear(); FindGames();
            foreach (var p in packs) p.Installed = File.Exists(ExePath(p));
            DropTileImages(); UpdateFilter();
            int n = packs.Count(p => p.Installed);
            Msg("Games folder: " + (string.IsNullOrEmpty(prefs.GamesFolder) ? "next to the launcher" : prefs.GamesFolder) + "   (" + n + (n == 1 ? " pack found)" : " packs found)"), n > 0);
        }
        const float RightX = 516, RightW = 498;

        // state
        readonly string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Timer timer = new Timer { Interval = 10 };
        readonly PrivateFontCollection pfc = new PrivateFontCollection();
        Music music;
        Image guy;
        float scale = 1f;
        int sel = 0, hoverTile = -1, focusTile = -1;
        float t = 0f, tTarget = 0f;
        float[] tileHover, hoverVel, tileVis, px, py;
        bool[] match; string[] matchGame; bool[] nameMatch;
        List<int> visible = new List<int>();
        string query = ""; bool searchFocused; float searchFocusAnim;
        float backSel;
        float playHover, backHover, steamHover, musicHover, closeHover, minHover, searchHover;
        bool overPlay, overBack, overSteam, overMusic, overClose, overMin, overSearch;
        bool musicOn = true;
        bool closing; float closeFade = 1f, appear = 0f;
        double lastMs;
        RectangleF steamR;

        TF fIcon, fOverline, fTitle, fCaption, fCaption2, fDetailTitle, fDesc, fLabel, fChip, fChipDesc, fPlay, fPlaySmall, fSmall, fBadge, fNum, fSearch, fTool;

        public Launcher()
        {
            Text = "Boxguy Launcher";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = C.Bg;
            KeyPreview = true;
            AllowDrop = true; // drop a picture on a game, or the Megapicker's app.asar anywhere
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            if (dibOn) { SetStyle(ControlStyles.OptimizedDoubleBuffer, false); SetStyle(ControlStyles.Opaque, true); } // drawn into its own memory picture (see OnPaint)
            SetStyle(ControlStyles.StandardDoubleClick, false); // quick repeated clicks (like + + +) all count
            AutoScaleMode = AutoScaleMode.None;


            try { Opacity = 0; } catch { }
            scale = Native.DpiScale();
            baseScale = scale;
            Draw.Scale = scale;
            ClientSize = new Size((int)(W * scale), (int)(H * scale));
            if (SnapOn) Size = new Size((int)(W * scale), (int)(H * scale)); // with the snap styles Windows Forms adds an invisible frame to ClientSize; the whole window is the picture
            MinimumSize = new Size((int)(W * scale * 0.55f), (int)(640 * scale * 0.55f)); // small, but still usable

            var ctorSw = Stopwatch.StartNew();
            LoadSupria();
            Paths.Trace("  fonts read: " + ctorSw.ElapsedMilliseconds + " ms");
            famBlack = Fam("Supria Black"); famHeavy = Fam("Supria Heavy"); famBold = Fam("Supria Bold"); famMed = Fam("Supria Medium");
            MakeFonts(0);
            Paths.Trace("  fonts made: " + ctorSw.ElapsedMilliseconds + " ms");

            // the box guy is the splash picture made smaller (one picture in the exe instead of two)
            using (var big = Native.Splash())
            {
                var gb = new Bitmap(628, 502, PixelFormat.Format32bppPArgb);
                using (var gg = Gfx.Open(gb)) { gg.InterpolationMode = InterpolationMode.HighQualityBicubic; gg.PixelOffsetMode = PixelOffsetMode.HighQuality; gg.DrawImage(big, new Rectangle(0, 0, 628, 502)); }
                guy = gb;
            }
            Paths.Trace("  fonts and box guy: " + ctorSw.ElapsedMilliseconds + " ms");
            custom = Catalog.Load(baseDir);
            // a pack you added yourself that is now built in (like Party Pack 12): fold it into the built-in one
            try
            {
                bool moved = false;
                foreach (var b in Data.All())
                {
                    if (custom.Any(c => c.Replaces == b.BuiltinKey)) continue;
                    var mine = custom.FirstOrDefault(c => c.Replaces == null && (Search.Norm(c.Name ?? "") == Search.Norm(b.Name) || Search.Norm(Catalog.ShortName(c.Name ?? "")) == Search.Norm(b.Short)));
                    if (mine == null) continue;
                    mine.Replaces = b.BuiltinKey; moved = true;
                    mine.Games = null; mine.Desc = null; mine.Cover = null; mine.Name = b.Name; // the checked built-in data and cover take over; your game path stays
                    Paths.Trace("catalog: " + mine.Name + " is now built in, merged");
                }
                if (moved) Catalog.Save(baseDir, custom);
            }
            catch (Exception ex) { Paths.Log(ex, "merge built-in packs"); }

            prefs = Prefs.Load(); PutIntrosBack();
            if (!prefs.CardDefault11) { prefs.CardDefault11 = true; prefs.NoCard = false; prefs.Save(); } // a logo video left aside by a crash goes back
            // packs added before the shared starter was understood: give them their launch setting
            try
            {
                bool fixedAny = false;
                foreach (var c in custom)
                    if (c.Replaces == null && string.IsNullOrEmpty(c.Args) && IsSharedStarter(c.Exe))
                    {
                        string a = ArgsFor(c.Exe, KnownByName(c.Name), SteamInfo.AppId(c.Steam));
                        if (a != null) { c.Args = a; fixedAny = true; Paths.Trace("launch setting added for " + c.Name + ": " + a); }
                    }
                if (fixedAny) Catalog.Save(baseDir, custom);
            }
            catch (Exception ex) { Paths.Log(ex, "launch settings"); }
            // the first version of the scanner also added launcher copies and apps that are not packs: take those back out
            try
            {
                if (prefs.AutoSeen != null && prefs.AutoSeen.Count > 0 && !prefs.ScanCleanupDone) // once only
                {
                    int before = custom.Count;
                    custom.RemoveAll(c =>
                    {
                        if (c.Replaces != null || string.IsNullOrEmpty(c.Exe)) return false;
                        string ek = "exe:" + Path.GetFileName(c.Exe).ToLowerInvariant(), id = SteamInfo.AppId(c.Steam);
                        string k = prefs.AutoSeen.Contains(ek) ? ek : id != null && prefs.AutoSeen.Contains("steam:" + id) ? "steam:" + id : null;
                        if (k == null) return false;
                        if (IsLauncherExe(Path.GetFileName(c.Exe))) return true;             // never a game
                        if (KnownByName(c.Name) != null || (id != null && KnownById(id) != null)) return false; // a known Jackbox title: it stays
                        if (!IsPackName(c.Name)) { prefs.AutoSeen.Remove(k); return true; }  // asked about again, in Settings
                        return false;
                    });
                    if (custom.Count != before) { Catalog.Save(baseDir, custom); Paths.Trace("scanner cleanup: " + (before - custom.Count) + " taken out"); }
                    prefs.ScanCleanupDone = true; prefs.Save();
                }
            }
            catch (Exception ex) { Paths.Log(ex, "scanner cleanup"); }
            Sfx.On = !prefs.SoundsOff;
            musicOn = !prefs.MusicOff; // music and sound effects stay the way you left them
            Paths.Trace("  catalog and settings: " + ctorSw.ElapsedMilliseconds + " ms");
            MpCatalog.Load(); // before the packs are built, so unknown games get Jackbox's own info
            Paths.Trace("  Megapicker list: " + ctorSw.ElapsedMilliseconds + " ms");
            gamesView = prefs.LaunchView == 0 ? prefs.GamesView : prefs.LaunchView == 2;
            players = prefs.StartPlayers == 0 ? prefs.Players : prefs.StartPlayers < 0 ? 0 : prefs.StartPlayers;
            filter = prefs.LaunchFilter == 0 ? prefs.Filter : prefs.LaunchFilter - 1;
            Sfx.Volume = 1 - prefs.SfxCut / 100f; Music.Level = 1 - prefs.MusicCut / 100f;
            music = new Music(MusicPath());
            Paths.Trace("  music opened: " + ctorSw.ElapsedMilliseconds + " ms");
            LayoutHeaderButtons();
            sortMode = prefs.Sort; sortAnim = sortMode; catSel.AddRange(prefs.Categories); catAll = prefs.CatAll;
            GameInfo.LoadTags();
            viewAnim = gamesView ? 1 : 0; filterAnim = filter;
            Paths.Trace("  music and tags: " + ctorSw.ElapsedMilliseconds + " ms");
            RebuildPacks(false);
            Paths.Trace("  packs and covers: " + ctorSw.ElapsedMilliseconds + " ms");
            BuildSettingsControls();

            timer.Tick += Tick;
        }

        bool loopDead;
        volatile bool framePending, pacerStop;
        double frameMsAvg, frameMsPeak; // how long a frame takes to make, on average (for the even pacing)
        System.Threading.Thread pacer;

        // A background helper waits for each screen refresh (via the desktop compositor) and asks
        // the window to draw one frame. If that is not possible, the plain timer is used instead.
        void StartPacing()
        {
            if (!Native.VsyncAvailable()) { Paths.Trace("frame pacing: timer (no compositor)"); timer.Interval = 10; timer.Start(); return; }
            Action frame = () =>
            {
                try
                {
                    if (loopDead || IsDisposed) return;
                    long f0 = Stopwatch.GetTimestamp();
                    Tick(null, EventArgs.Empty);
                    long f1 = Stopwatch.GetTimestamp();
                    if (!loopDead && !IsDisposed && WindowState != FormWindowState.Minimized) Update();
                    long f2 = Stopwatch.GetTimestamp();
                    double fm = (f2 - f0) * 1000.0 / Stopwatch.Frequency;
                    if (profOn) { profTick += (f1 - f0) * 1000.0 / Stopwatch.Frequency; profUpdate += (f2 - f1) * 1000.0 / Stopwatch.Frequency; profFrames++; }
                    frameMsAvg = frameMsAvg <= 0 ? fm : frameMsAvg * 0.9 + fm * 0.1;
                    // the slow frames decide the pace, not the average: frames that are usually quick but now and then
                    // a little too slow missed a refresh here and there, which looks like jitter
                    if (fm < 120 && SinceShown > 900) frameMsPeak = Math.Max(fm, frameMsPeak * 0.96); // one-off slow frames while it opens do not set the pace for the next seconds
                    WatchWholeFrame(fm);
                }
                catch (Exception ex) { Paths.Log(ex, "frame"); }
                finally
                {
                    // only now may the next frame be requested: Windows handles frame requests before
                    // mouse and keyboard input, so asking early would keep pushing input back
                    framePending = false;
                }
            };
            Action fallback = () => { if (!loopDead && !IsDisposed) { Paths.Trace("frame pacing: switched to timer"); timer.Interval = 10; timer.Start(); } };
            pacer = new System.Threading.Thread(() =>
            {
                int tooFast = 0;
                // Even frame gaps: when a frame takes longer than one refresh, draw on every 2nd (or 3rd) refresh
                // on purpose. Skipping refreshes only when late gives gaps of 1, 2, 1, 1, 2... which looks like stutter.
                double period = 0; int every = 1, want = 1, wantFor = 0; long n = 0, lastSwitch = -100000;
                var sw = Stopwatch.StartNew();
                while (!pacerStop)
                {
                    double before = sw.Elapsed.TotalMilliseconds;
                    if (hiddenForGame) { System.Threading.Thread.Sleep(50); continue; } // a game is running: stay idle
                    if (isMinimized) { System.Threading.Thread.Sleep(250); continue; } // minimized: nothing to draw
                    // while it can be seen it always runs at the monitor's rate, in front or not (slowing it down looked like lag)
                    bool ok = Native.WaitForVsync();
                    double took = sw.Elapsed.TotalMilliseconds - before;
                    // DwmFlush failing, or returning instantly over and over, means no real refresh sync here
                    if (!ok || (took < 1.0 && ++tooFast > 30)) { try { BeginInvoke(fallback); } catch { } return; }
                    if (took >= 1.0) { tooFast = 0; if (took < 60) period = period <= 0 ? took : period * 0.95 + took * 0.05; }
                    if (period > 0 && frameMsAvg > 0)
                    {
                        double need = Math.Max(frameMsAvg * 1.08, frameMsPeak) + 0.4; // what a frame needs, slow ones included
                        int w = Math.Max(1, Math.Min(3, (int)Math.Ceiling(need / period)));
                        // a lower step needs the frames to fit easily (no flip-flopping between two rates)
                        if (w < every && need * 1.15 > period * w) w = every;
                        if (w == want) wantFor++; else { want = w; wantFor = 0; }
                        // a steady rate matters more than the top one: switching between 45 and 30 frames a second every
                        // couple of seconds looked like stutter, so a change needs to hold for a while, and after one
                        // the rate stays put for at least 4 seconds
                        if (want != every && n - lastSwitch > 180 && wantFor > (want > every ? 30 : 120)) { every = want; lastSwitch = n; Paths.Trace("frame pacing: every " + every + " refresh(es), frame " + frameMsAvg.ToString("0.0") + " ms, refresh " + period.ToString("0.0") + " ms"); }
                    }
                    if (++n % every != 0) continue;
                    if (framePending) continue; // still drawing the last frame: skip this refresh, input gets its turn
                    framePending = true;
                    try { BeginInvoke(frame); } catch { return; } // window closed
                }
            });
            pacer.IsBackground = true;
            pacer.Name = "frame pacer";
            pacer.Start();
            Paths.Trace("frame pacing: monitor refresh rate");
        }

        void StopLoop() { pacerStop = true; }
        volatile bool isMinimized;
        // ---- any screen shape: the 1040-wide layout is scaled to fit; extra width widens the grid (ultrawide),
        // extra height makes the canvas taller (portrait), so the grid gets the room instead of empty space
        bool sizingSelf; System.Windows.Forms.Timer resizeTimer;
        float rf = 1f;                  // window pixels per drawn pixel (above 1 only in full screen with the graphics card)
        const float RenderCap = 1.6f;   // full screen is drawn at most 1.6 times the base size, then stretched by the card
        void FitView(int cw, int ch) { FitView(cw, ch, false); }
        // while an edge is dragged with the graphics card on: everything keeps the size its pictures were made at,
        // the card stretches the frame to the window (rf), and the layout fills the new shape at every step
        void FitViewKeep(int cw, int ch, float keep)
        {
            if (cw < 50 || ch < 50) return;
            rf = Math.Max(0.2f, Math.Min(cw / (float)W, ch / 640f) / keep);
            scale = keep;
            float cwR = cw / rf, chR = ch / rf;
            H = Math.Max(640, (int)Math.Floor(chR / scale));
            offX = (float)Math.Floor((cwR - W * scale) / 2); offY = 0;
            EX = offX / scale;
            Draw.Scale = scale;
        }
        void FitView(int cw, int ch, bool live)
        {
            if (cw < 50 || ch < 50) return;
            scale = Math.Min(cw / (float)W, ch / 640f);
            // while dragging, the size moves in small steps, so most steps reuse the text and pictures already made
            // (remaking all of them at every step is what let the new edge show black)
            if (live) scale = Math.Max(0.3f, (float)Math.Floor(scale / 0.04f) * 0.04f);
            // full screen is drawn at full size (sharp). With JBPL_FASTFULL=1 it is drawn smaller and the card stretches it (smoother, softer)
            // (most of the time goes into drawing pixels, and this draws about half as many)
            rf = 1f;
            float cwR = cw / rf, chR = ch / rf;
            H = Math.Max(640, (int)Math.Floor(chR / scale));
            offX = (float)Math.Floor((cwR - W * scale) / 2); offY = 0;
            EX = offX / scale; // all of the extra width is used
            Draw.Scale = scale;
        }
        Size fittedSize; // the window size everything was last made for
        void ApplyResize()
        {
            if (fullscreen || WindowState == FormWindowState.Minimized || ClientSize.Width < 50) return;
            if (ClientSize == fittedSize) return; // nothing really changed (Windows sends sizes while the window opens): no remaking, no hitch
            fittedSize = ClientSize;
            Paths.Trace("window resized to " + ClientSize.Width + "x" + ClientSize.Height);
            FitView(ClientSize.Width, ClientSize.Height);
            iconRects = null; toolCacheKey = null;
            RescaleCaches(); RelayoutWidth(); if (!Detail) WarmTiles(150); FullFor(500); Invalidate();
        }
        // while an edge is being dragged: everything follows the window at once; the tile pictures are stretched
        // until the edge stops, then remade sharp at the new size
        bool inSizeMove, sizeMoveLoop; Bitmap sizeSnap; float dragScale = 1f;
        // dragged by the header and let go at a screen edge: the top makes it full screen, the left or right side
        // gives it that half of the screen (like Windows snapping, done by the launcher itself)
        void EdgeSnap()
        {
            if (IsDisposed || fullscreen || SnapOn) return;
            try
            {
                var cur = Cursor.Position; var scr = Screen.FromPoint(cur); var b = scr.Bounds; var wa = scr.WorkingArea;
                Paths.Trace("drag ended at " + cur.X + "," + cur.Y + " on a " + b.Width + "x" + b.Height + " screen");
                if (cur.Y <= b.Top + 6) { SetFullscreen(true); return; }
                if (cur.X <= b.Left + 6 || cur.X >= b.Right - 7)
                {
                    bool left = cur.X <= b.Left + 6;
                    var half = new Rectangle(left ? wa.X : wa.X + wa.Width / 2, wa.Y, wa.Width / 2, wa.Height);
                    Bounds = half; // OnResize fits the layout to the new shape
                }
            }
            catch (Exception ex) { Paths.Log(ex, "edge snap"); }
        }
        void MakeSizeSnap()
        {
            try
            {
                if (sizeSnap != null) { sizeSnap.Dispose(); sizeSnap = null; }
                int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, ClientSize.Height);
                var bm = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var g = Gfx.Open(bm))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(C.Bg); ApplyView(g); RenderScene(g);
                }
                sizeSnap = bm;
            }
            catch (Exception ex) { Paths.Log(ex, "size snapshot"); sizeSnap = null; }
        }
        double lastLiveResize;
        void LiveResize()
        {
            if (fullscreen || WindowState != FormWindowState.Normal || ClientSize.Width < 50) return;
            float old = scale;
            FitView(ClientSize.Width, ClientSize.Height, true);
            iconRects = null; toolCacheKey = null;
            if (Math.Abs(scale - old) > 0.001f) RescaleCaches(false);
            else
            {
                // same size of everything, only more or less room: just the width-wide pictures are remade
                if (toolCache != null) { toolCache.Dispose(); toolCache = null; }
                DropLayers(); LayoutTextBoxes();
            }
            RelayoutWidth();
            forceFull = true; FullFor(300); Invalidate(); Update();
        }
        // the window can be resized by dragging its edges (it has no Windows frame of its own)
        protected override void WndProc(ref Message m)
        {
            // newly uncovered window area is filled with the launcher color right away (Windows showed black there
            // until the next frame was drawn)
            // no visible frame or title bar: the whole window is the launcher's own picture
            if (SnapOn && m.Msg == 0x83 && m.WParam != IntPtr.Zero) { m.Result = IntPtr.Zero; return; }
            // the exact spots to redraw (a few confetti pieces, a bulb...), not just one box around all of them
            if (m.Msg == 0x0F && dibOn)
            {
                try
                {
                    IntPtr rg = Native.CreateRectRgn(0, 0, 0, 0);
                    if (Native.GetUpdateRgn(Handle, rg, false) > 1) { if (paintRgn != null) paintRgn.Dispose(); paintRgn = Region.FromHrgn(rg); }
                    Native.DeleteObject(rg);
                }
                catch { paintRgn = null; }
            }
            // WM_ENTERSIZEMOVE also comes when the window is only being moved: nothing changes until its size does
            if (m.Msg == 0x231 && !fullscreen) sizeMoveLoop = true;
            if (m.Msg == 0x232) sizeMoveLoop = false; // (edge snapping runs right after the header drag, see EdgeSnap)
            if (m.Msg == 0x232 && inSizeMove) // WM_EXITSIZEMOVE: the edge is let go, everything is made sharp at the final size
            {
                inSizeMove = false; if (sizeSnap != null) { sizeSnap.Dispose(); sizeSnap = null; }
                if (resizeTimer != null) resizeTimer.Stop();
                ApplyResize();
            }
            if (m.Msg == 0x14 && inSizeMove && card == null && !fullscreen && IsHandleCreated) // only mid-drag: at other times it flashed a bare purple screen before each frame
            {
                try { using (var g = Graphics.FromHdc(m.WParam)) g.Clear(C.Bg); m.Result = (IntPtr)1; return; } catch { }
            }
            base.WndProc(ref m);
            if (m.Msg == 0x84 && !fullscreen && WindowState == FormWindowState.Normal && (int)m.Result == 1) // WM_NCHITTEST on the client area
            {
                int lp = m.LParam.ToInt32(); var pt = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                int b = Math.Max(5, (int)(6 * baseScale)); bool l = pt.X < b, r = pt.X >= ClientSize.Width - b, t = pt.Y < b, bo = pt.Y >= ClientSize.Height - b;
                int hit = t && l ? 13 : t && r ? 14 : bo && l ? 16 : bo && r ? 17 : l ? 10 : r ? 11 : t ? 12 : bo ? 15 : 0;
                if (hit != 0) m.Result = (IntPtr)hit;
            }
        }
        static readonly bool SnapOn = Type.GetType("Mono.Runtime") == null && Environment.GetEnvironmentVariable("JBPL_SNAP") == "1"; // Windows' own snapping (needs a hidden frame, which cut off the footer): off; the launcher snaps by itself instead (see EdgeSnap)
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // dragged to the top edge (or the title area double-clicked): Windows maximizes it, which here means full screen
            if (WindowState == FormWindowState.Maximized && !fullscreen && IsHandleCreated)
            {
                BeginInvoke((Action)(() => { if (IsDisposed || fullscreen) return; sizingSelf = true; WindowState = FormWindowState.Normal; sizingSelf = false; SetFullscreen(true); }));
                return;
            }
            if (sizeMoveLoop && !inSizeMove && !fullscreen && IsHandleCreated && !sizingSelf) { inSizeMove = true; dragScale = scale; if (card == null) MakeSizeSnap(); } // an edge really is being dragged
            if (inSizeMove && !fullscreen && IsHandleCreated && card != null)
            {
                // with the graphics card: the real launcher at every step of the drag, laid out for the new shape
                // and stretched by the card (no still picture). It is made sharp at the new size when the edge is let go.
                float oldEx = EX;
                FitViewKeep(ClientSize.Width, ClientSize.Height, dragScale);
                RelayoutWidth();
                if (Math.Abs(EX - oldEx) > 0.5f) { if (headerBg != null) { headerBg.Dispose(); headerBg = null; } if (headerStripes != null) { headerStripes.Dispose(); headerStripes = null; } iconRects = null; toolCacheKey = null; if (toolCache != null) { toolCache.Dispose(); toolCache = null; } }
                forceFull = true; FullFor(300); Invalidate(); Update();
                return;
            }
            if (inSizeMove && !fullscreen && IsHandleCreated)
            {
                // Windows waits for each step of the drag to be drawn; anything slow leaves black there. So every step
                // shows the last picture at once (instant), and the real layout is redone a few times a second
                double nowS = clock.Elapsed.TotalMilliseconds;
                if (nowS - lastLiveResize > 140) { lastLiveResize = nowS; LiveResize(); MakeSizeSnap(); }
                Invalidate(); Update();
                return;
            }
            if (!sizingSelf && !fullscreen && IsHandleCreated && WindowState == FormWindowState.Normal)
            {
                double nowR = clock.Elapsed.TotalMilliseconds;
                lastLiveResize = nowR; LiveResize(); // drawn at every step of the drag, so the new edge never shows black
                if (resizeTimer == null) { resizeTimer = new System.Windows.Forms.Timer { Interval = 180 }; resizeTimer.Tick += delegate { resizeTimer.Stop(); ApplyResize(); }; }
                resizeTimer.Stop(); resizeTimer.Start(); // once the edge stops moving for a moment, sharp pictures
            }
            bool m = WindowState == FormWindowState.Minimized;
            if (m && !isMinimized) TrimMemory("minimized");
            isMinimized = m;
        }

        // Gives memory back while nobody is looking (minimized, or a game is running): the ready-made pictures
        // are dropped (they are remade as needed) and Windows is told it may take back the unused pages.
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);
        void TrimMemory(string why)
        {
            try
            {
                foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear();
                foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear();
                foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear();
                if (panelSnap != null) { panelSnap.Dispose(); panelSnap = null; panelSnapStale = true; }
                ClearBanks();
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                if (!IsMono) SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
                Paths.Trace("memory trimmed (" + why + ")");
            }
            catch (Exception ex) { Paths.Log(ex, "trim memory"); }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= 0x00020000;        // WS_MINIMIZEBOX: taskbar click minimizes and restores
                // a sizing frame, caption and maximize box, all hidden (see WM_NCCALCSIZE): they are what lets Windows
                // snap the window when it is dragged to a screen edge (top: full screen here, sides: half the screen)
                if (SnapOn) cp.Style |= 0x00040000 | 0x00C00000 | 0x00010000;
                cp.ClassStyle |= 0x00020000;   // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            MainHwnd = Handle;
            // if the last start stopped while drawing on the card, this start draws the old way (Ctrl+Shift+G tries again)
            string cardMark = Path.Combine(Paths.Data, "drawing-on-card.check");
            try { if (File.Exists(cardMark)) { File.Delete(cardMark); prefs.NoCard = true; prefs.Save(); Paths.Trace("the last start stopped while drawing on the graphics card: drawing the old way"); } } catch { }
            if (prefs.NoCard) Paths.Trace("hardware acceleration is off (Settings): the processor draws");
            if (dibOn && !prefs.NoCard && Environment.GetEnvironmentVariable("JBPL_NOD2D") != "1" && Environment.GetEnvironmentVariable("JBPL_CPUDRAW") != "1")
            {
                try { File.WriteAllText(cardMark, "drawing on the graphics card started " + DateTime.Now); } catch { }
                var markTimer = new Timer { Interval = 6000 };
                markTimer.Tick += delegate { markTimer.Stop(); markTimer.Dispose(); try { File.Delete(cardMark); } catch { } }; // it worked for a few seconds: fine
                markTimer.Start();
                // everything is drawn by the graphics card (Direct2D); the processor only decides what goes where
                card = new D2DCore(Handle);
                if (card.Ok)
                {
                    var swp = Stopwatch.StartNew();
                    GpuWarm.Wait(1500); // the driver is already starting on its own thread
                    card.Prepare(ClientSize.Width, ClientSize.Height);
                    GpuWarm.Done();
                    Paths.Trace("drawing with Direct2D on the " + card.Kind + " (ready before showing, " + swp.ElapsedMilliseconds + " ms)");
                }
                if (!card.Ok) { Paths.Trace("no graphics card for drawing (" + card.Why + "): hardware acceleration off"); card.Dispose(); card = null; noGpu = true; }
            }
            try { int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { } // Windows 11 rounded corners
        }

        // the tile pictures on screen are made right away (up to a time limit), so the next frames are quick ones
        FontFamily famBlack, famHeavy, famBold, famMed;
        // the fonts, with reading text (captions, descriptions, notes) made bigger for the Text size setting
        void MakeFonts(int size)
        {
            FontFamily black = famBlack, heavy = famHeavy, bold = famBold, med = famMed;
            const string fb = "Segoe UI";
            float k = size == 2 ? 1.25f : size == 1 ? 1.12f : 1f;
            fTitle = new TF(black, fb, 32, FontStyle.Bold);
            fCaption = new TF(heavy, fb, 15 * k, FontStyle.Bold);
            fCaption2 = new TF(med, fb, 12 * k, FontStyle.Regular);
            fDetailTitle = new TF(black, fb, 30, FontStyle.Bold);
            fDesc = new TF(med, fb, 16 * k, FontStyle.Regular);
            fLabel = new TF(heavy, fb, 13, FontStyle.Bold);
            fNum = new TF(black, fb, 14, FontStyle.Bold);
            fChip = new TF(bold, fb, 16, FontStyle.Bold);
            fChipDesc = new TF(med, fb, 13 * k, FontStyle.Regular);
            fPlay = new TF(black, fb, 28, FontStyle.Bold);
            fPlaySmall = new TF(black, fb, 21, FontStyle.Bold);
            fTool = new TF(heavy, fb, 12.5f, FontStyle.Bold);
            fSmall = new TF(med, fb, 14 * k, FontStyle.Regular);
            fBadge = new TF(heavy, fb, 11.5f, FontStyle.Bold);
            fIcon = new TF(heavy, fb, 10.5f, FontStyle.Bold);
            fOverline = new TF(heavy, fb, 11.5f, FontStyle.Bold);
            fSearch = new TF(bold, fb, 15, FontStyle.Bold);
        }
        void WarmTiles(int maxMs)
        {
            try
            {
                var sw0 = Stopwatch.StartNew(); int made = 0;
                foreach (int i in visible.ToList())
                {
                    if (sw0.ElapsedMilliseconds > maxMs || made >= 30) break;
                    buildsThisFrame = 0;
                    if (items[i].G != null) GameTileImage(items[i]); else TileImage(items[i].P);
                    made++;
                }
                buildsThisFrame = 0;
                Paths.Trace("tiles ready: " + made + " in " + sw0.ElapsedMilliseconds + " ms");
            }
            catch (Exception ex) { Paths.Log(ex, "warm tiles"); }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Paths.Trace("launcher shown");
            // full screen first (still invisible), so everything below is made at the size you will see
            if (prefs.StartScreen == 1 || (prefs.StartScreen == 0 && prefs.Fullscreen)) { prefs.Fullscreen = false; SetFullscreen(true); }
            else if (ClientSize.Width > 50 && ClientSize.Height > 50 && (Math.Abs(ClientSize.Width - W * scale) > 1 || Math.Abs(ClientSize.Height - H * scale) > 1))
            {
                // the window Windows actually made is not quite the size asked for (its hidden frame for snapping
                // can change it): fit the layout to the real window, so nothing (like the footer) ends up cut off
                Paths.Trace("window is " + ClientSize.Width + "x" + ClientSize.Height + ", expected " + (int)(W * scale) + "x" + (int)(H * scale) + ": fitting");
                FitView(ClientSize.Width, ClientSize.Height);
                iconRects = null; toolCacheKey = null; RescaleCaches(); RelayoutWidth();
            }
            // the first screen's tile pictures are made now, while the window is still see-through, so the opening
            // animation runs smoothly from its first frame instead of stalling while tiles are made one by one
            WarmTiles(700);
            fittedSize = ClientSize;
            // draw the whole launcher twice while still invisible: the header, toolbar and background pictures are
            // made now, so the first frames you see are quick ones (no frozen background while they are built)
            try
            {
                var sw1 = Stopwatch.StartNew();
                shownAt = clock.Elapsed.TotalMilliseconds - 2000; introBase = 0; // everything in its finished state for these
                for (int k = 0; k < 2; k++) { forceFull = true; Invalidate(); Update(); }
                Paths.Trace("first frames drawn unseen in " + sw1.ElapsedMilliseconds + " ms");
            }
            catch (Exception ex) { Paths.Log(ex, "warm frames"); }
            if (SplashGate != null && !SplashGate.WaitOne(0))
            {
                // ready, but the splash is still playing: stay invisible until it ends, then fade in at once
                waitingSplash = true; shownAt = -1; introBase = 1e12; appear = 0f;
                var wt = new Timer { Interval = 15 };
                wt.Tick += delegate
                {
                    if (!SplashGate.WaitOne(0) && !SplashLeaving.WaitOne(0)) return;
                    wt.Stop(); wt.Dispose();
                    waitingSplash = false;
                    BeginOpening();
                    try { Activate(); } catch { }
                };
                wt.Start();
                return;
            }
            BeginOpening();
        }

        void BeginOpening()
        {
            // the clock starts over here, and the opening counts from this same moment
            // (it used to count from before the restart, so everything waited that long again behind a bare background)
            clock.Restart(); lastMs = 0;
            shownAt = 0;
            introBase = 0;               // the tiles start dropping in as the window fades in
            appear = 0f;                 // the fade starts now too
            // the picture kept from the warm-up frames shows the finished launcher; draw the very first opening frame
            // into it now, while still see-through, so the fade-in does not flash the finished screen first
            try { forceFull = true; Invalidate(); Update(); } catch { }
            FullFor(1500);
            // safety net: whatever happens, the window is fully visible after 1.5 seconds
            var safety = new Timer { Interval = 1500 };
            safety.Tick += delegate
            {
                safety.Stop(); safety.Dispose();
                if (!closing && appear < 1f) { appear = 1f; EndSeeThrough(); Paths.Trace("fade-in safety net used"); }
            };
            safety.Start();
            StartArtImport(null, false);
            CheckNewPacks();
            { var mt = new Timer { Interval = 1700 }; mt.Tick += delegate { mt.Stop(); mt.Dispose(); try { music.Open(); if (!HasMusic) { LayoutHeaderButtons(); DropLayers(); toolCacheKey = null; FullFor(300); Invalidate(); Paths.Trace("music could not be opened"); } } catch { } }; mt.Start(); } // after the opening animation
            CreateGuyWindow();
            StartPacing();
            Activate();
            // backup: if another app still ended up in front, lift the launcher above it anyway
            if (!IsMono && !Native.OursInFront()) { try { TopMost = true; TopMost = false; BringToFront(); Activate(); Native.SetForegroundWindow(Handle); } catch { } }
        }

        // ---------- fonts ----------
        void LoadSupria()
        {
            try
            {
                string dir = Paths.Fonts;
                foreach (var w in new[] { "Medium", "Bold", "Heavy", "Black" })
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("supria_" + w + ".ttf"))
                    {
                        if (s == null) continue;
                        string f = Path.Combine(dir, "supria_" + w + ".ttf");
                        if (!File.Exists(f) || new FileInfo(f).Length != s.Length)
                        {
                            try { using (var o = File.Create(f)) s.CopyTo(o); } catch { }
                        }
                        try { pfc.AddFontFile(f); } catch { }
                    }
                }
            }
            catch { }
        }

        FontFamily Fam(string name)
        {
            if (Environment.GetEnvironmentVariable("JBPL_SYSTEM_FONTS") == "1")
            {
                try { var sys = new FontFamily(name); if (sys.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return sys; } catch { }
            }
            foreach (var f in pfc.Families) if (f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return f;
            try { var sys = new FontFamily(name); if (sys.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) return sys; } catch { }
            return null;
        }

        // the folder that holds the pack folders: next to the launcher, or the one picked in Settings (like .\games)
        string GamesDir { get { try { return string.IsNullOrEmpty(prefs.GamesFolder) ? baseDir : Path.GetFullPath(Path.Combine(baseDir, prefs.GamesFolder)); } catch { return baseDir; } } }
        string ExePath(Pack p)
        {
            string main = Path.Combine(Path.Combine(GamesDir, p.Folder ?? ""), p.Exe ?? "");
            if (File.Exists(main)) return main;
            // not where it was expected: wherever the finder saw the game's exe (any folder name, Steam libraries too)
            string found;
            if (p.Exe != null && foundExes.TryGetValue(Path.GetFileName(p.Exe).ToLowerInvariant(), out found) && File.Exists(found)) return found;
            return main;
        }

        // ---- the game finder: every pack's exe is looked for by its file name, so folders can be named and placed
        // any way you like. It looks next to the launcher, in the games folder from Settings, and in every Steam library.
        // A few folders deep only, and it stops after a few thousand folders, so it stays quick.
        readonly Dictionary<string, string> foundExes = new Dictionary<string, string>();
        IEnumerable<string> FinderRoots()
        {
            var roots = new List<string> { GamesDir, baseDir };
            if (IsMono) return roots.Distinct(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    var sp = k == null ? null : k.GetValue("SteamPath") as string;
                    if (!string.IsNullOrEmpty(sp))
                    {
                        sp = sp.Replace('/', '\\');
                        roots.Add(Path.Combine(sp, @"steamapps\common"));
                        string vdf = Path.Combine(sp, @"steamapps\libraryfolders.vdf");
                        if (File.Exists(vdf))
                            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                                roots.Add(Path.Combine(m.Groups[1].Value.Replace("\\\\", "\\"), @"steamapps\common"));
                    }
                }
            }
            catch (Exception ex) { Paths.Log(ex, "steam libraries"); }
            return roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        }
        // ---- new packs: anything Jackbox installed on this PC that the launcher does not know yet is added by itself.
        // Sources: Steam's own install records (steamapps\appmanifest_*.acf) and Jackbox exe files in your games folder.
        // Details come from the public Steam store page (no Jackbox servers needed); without internet it is added with just its name.
        bool autoAddStarted;
        class FoundPack { public string Key, Name, Folder, Exe, AppId, Args; public SteamInfo.Result Info; public string Cover; public KnownTitle Known; }
        // Jackbox's newer games share one starter program that is told which game to open ("product/fakin-it-xl").
        // Known ones get that setting; any other is started through Steam, which always passes the right one.
        static bool IsSharedStarter(string exe) { return Path.GetFileName(exe ?? "").StartsWith("launch_megapicker", StringComparison.OrdinalIgnoreCase); }
        static string ArgsFor(string exe, KnownTitle kt, string appId)
        {
            if (!IsSharedStarter(exe)) return null;
            if (kt != null && kt.Product != null) return kt.Product;
            string id = appId ?? (kt != null ? kt.AppId : null);
            return id != null ? "steam:" + id : null;
        }
        class KnownTitle { public string AppId, Name, Desc, Product; public string[][] Games; }
        // Jackbox games sold on their own on Steam (not part of a numbered pack). Found by Steam ID, so their names
        // do not need to say "Jackbox". Each is added by itself; the Party Starter is a small pack of three games.
        static readonly KnownTitle[] KnownTitles = {
            new KnownTitle { AppId = "442070", Name = "Drawful 2", Desc = "The drawing game of terrible drawings and wrong guesses, on its own.",
                Games = new[] { new[] { "Drawful 2", "Draw a weird prompt badly, then fool everyone with fake titles" } } },
            new KnownTitle { AppId = "351510", Name = "Quiplash", Desc = "The original say-anything party game, on its own.",
                Games = new[] { new[] { "Quiplash", "Answer silly prompts head to head while everyone votes" } } },
            new KnownTitle { AppId = "1111940", Name = "Quiplash 2 InterLASHional", Desc = "Quiplash 2 in English, French, Italian, German and Spanish.",
                Games = new[] { new[] { "Quiplash 2 InterLASHional", "Quiplash 2, playable in five languages" } } },
            new KnownTitle { AppId = "448080", Name = "Fibbage XL", Desc = "The bluffing trivia game from the first Party Pack, on its own.",
                Games = new[] { new[] { "Fibbage XL", "Fool your friends with fake answers to strange true facts" } } },
            new KnownTitle { AppId = "2948640", Name = "The Jackbox Survey Scramble", Desc = "Guessing games built on real one-word answers from surveys.",
                Games = new[] { new[] { "The Jackbox Survey Scramble", "Guess how people answered one-word surveys, in teams or alone" } } },
            new KnownTitle { AppId = "5054700", Name = "Fakin It XL", Product = "product/fakin-it-xl", Desc = "Fakin' It from Party Pack 3, made bigger, with remote play.",
                Games = new[] { new[] { "Fakin It XL", "Find the faker who never got the prompt, in the room or online" } } },
            new KnownTitle { AppId = "3048060", Name = "Trivia Murder Party 3", Desc = "Trivia and deadly minigames at a summer camp, on its own (Early Access).",
                Games = new[] { new[] { "Trivia Murder Party 3", "Answer trivia or face deadly minigames, locally or online" } } },
            new KnownTitle { AppId = "252730", Name = "YOU DON'T KNOW JACK Vol. 1 XL", Desc = "The original 1995 trivia game show that started it all.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 1 XL", "The original 1995 trivia game show that started it all" } } },
            new KnownTitle { AppId = "259940", Name = "YOU DON'T KNOW JACK Vol. 2", Desc = "The second classic volume, with all-new questions.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 2", "The second classic volume, with all-new questions" } } },
            new KnownTitle { AppId = "259960", Name = "YOU DON'T KNOW JACK Vol. 3", Desc = "The third classic volume, Cookie's first as full-time host.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 3", "The third classic volume, Cookie's first as full-time host" } } },
            new KnownTitle { AppId = "259980", Name = "YOU DON'T KNOW JACK Vol. 4 The Ride", Desc = "The fourth classic volume, a fresh take on the show.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 4 The Ride", "The fourth classic volume, a fresh take on the show" } } },
            new KnownTitle { AppId = "260080", Name = "YOU DON'T KNOW JACK Vol. 6 The Lost Gold", Desc = "The smallest classic volume, found again after years.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK Vol. 6 The Lost Gold", "The smallest classic volume, found again after years" } } },
            new KnownTitle { AppId = "260000", Name = "YOU DON'T KNOW JACK MOVIES", Desc = "Classic trivia all about movies, the hardest of the series.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK MOVIES", "Classic trivia all about movies, the hardest of the series" } } },
            new KnownTitle { AppId = "260040", Name = "YOU DON'T KNOW JACK TELEVISION", Desc = "Classic trivia all about TV shows.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK TELEVISION", "Classic trivia all about TV shows" } } },
            new KnownTitle { AppId = "260020", Name = "YOU DON'T KNOW JACK SPORTS", Desc = "Classic trivia all about sports.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK SPORTS", "Classic trivia all about sports" } } },
            new KnownTitle { AppId = "260060", Name = "YOU DON'T KNOW JACK HEADRUSH", Desc = "Classic trivia with a younger, rowdier spin.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK HEADRUSH", "Classic trivia with a younger, rowdier spin" } } },
            new KnownTitle { AppId = "99200", Name = "YOU DON'T KNOW JACK", Desc = "The 2011 YDKJ, with Cookie Masterson as host.",
                Games = new[] { new[] { "YOU DON'T KNOW JACK", "The 2011 YDKJ, with Cookie Masterson as host" } } },
            new KnownTitle { AppId = "1755580", Name = "The Jackbox Party Starter", Desc = "Three updated favorites: Quiplash 3, Trivia Murder Party 2 and Tee K.O.",
                Games = new[] { new[] { "Quiplash 3", "The say-anything prompt battle, updated" }, new[] { "Trivia Murder Party 2", "Answer trivia or face deadly mini-games, updated" }, new[] { "Tee K.O.", "Draw, write slogans and battle with T-shirts, updated" } } },
        };
        static KnownTitle KnownById(string id) { return KnownTitles.FirstOrDefault(k => k.AppId == id); }
        // matched loosely: "Drawful 2", "Drawful2", "The Jackbox Survey Scramble" or "SurveyScramble" all count
        static string Core(string s) { string n = Search.Norm(s ?? ""); foreach (var cut in new[] { "thejackbox", "jackbox" }) if (n.StartsWith(cut)) { n = n.Substring(cut.Length); break; } return n; }
        static KnownTitle KnownByName(string name)
        {
            string n = Core(name);
            if (n.Length < 4) return null;
            var exact = KnownTitles.FirstOrDefault(k => Core(k.Name) == n);
            if (exact != null) return exact;
            // "Quiplash 2 InterLASHional" must not be taken for "Quiplash": only the longest title that fits counts
            return KnownTitles.Where(k => { string c = Core(k.Name); return c.Length >= 6 && (n.StartsWith(c) || c.StartsWith(n) && n.Length >= 8); })
                              .OrderByDescending(k => Core(k.Name).Length).FirstOrDefault();
        }
        // the game's exe in an install folder: the one that is clear, else the one named like the game, else the biggest
        static string ExeFor(string folder, KnownTitle kt, string installDir)
        {
            string sure = Catalog.FindExeSure(folder);
            if (sure != null || kt == null) return sure;
            try
            {
                var skip = new[] { "crash", "unins", "setup", "redist", "vc_", "dxsetup", "launcher", "dotnet", "prereq", "captiveappentry", "helper" };
                var exes = Directory.GetFiles(folder, "*.exe").Concat(Directory.GetDirectories(folder).SelectMany(d => { try { return Directory.GetFiles(d, "*.exe"); } catch { return new string[0]; } }))
                    .Where(f => { var n = Path.GetFileName(f).ToLowerInvariant(); return !skip.Any(k => n.Contains(k)); }).ToList();
                if (exes.Count == 0) return null;
                var named = exes.FirstOrDefault(f => KnownByName(Path.GetFileNameWithoutExtension(f)) == kt || Search.Norm(Path.GetFileNameWithoutExtension(f)) == Search.Norm(installDir ?? ""));
                return named ?? exes.OrderByDescending(f => new FileInfo(f).Length).First();
            }
            catch { return null; }
        }
        List<FoundPack> foundAsk = new List<FoundPack>(); // found, but not a pack (Megapicker, a standalone game): waits for you in Settings
        static bool IsPackName(string n) { return System.Text.RegularExpressions.Regex.IsMatch(n ?? "", @"\bpack\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
        static bool IsLauncherExe(string fileName)
        {
            string n = (fileName ?? "").ToLowerInvariant();
            string me = ""; try { me = Path.GetFileName(Application.ExecutablePath).ToLowerInvariant(); } catch { }
            return n.Contains("launcher") || n == me;
        }

        volatile bool scanRunning; double lastScanAt = -1e9;
        void StartAutoAdd()
        {
            if (scanRunning || hiddenForGame) return;
            scanRunning = true; lastScanAt = clock.Elapsed.TotalMilliseconds;
            // what the launcher already knows: Steam ids, exe names and pack names
            var knownIds = new HashSet<string>();
            var knownExe = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // full paths: several games can share an exe name
            var knownName = new HashSet<string>();
            foreach (var p in Data.All().Concat(packs))
            {
                var id = SteamInfo.AppId(p.Steam); if (id != null) knownIds.Add(id);
                try { string ep = ExePath(p); if (!string.IsNullOrEmpty(p.Exe)) knownExe.Add(Path.GetFullPath(ep)); } catch { }
                knownName.Add(Search.Norm(p.Name ?? ""));
            }
            foreach (var c in custom)
            {
                var id = SteamInfo.AppId(c.Steam); if (id != null) knownIds.Add(id);
                try { if (!string.IsNullOrEmpty(c.Exe)) knownExe.Add(Path.GetFullPath(Path.Combine(Path.Combine(GamesDir, c.Folder ?? ""), c.Exe))); } catch { }
                knownName.Add(Search.Norm(c.Name ?? ""));
            }
            var seen = new HashSet<string>(prefs.AutoSeen ?? new List<string>());
            var roots = FinderRoots().ToList();
            string gamesDir = GamesDir, coverDir = CoversDir();
            var ui = this;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                var found = new List<FoundPack>();
                try
                {
                    // 1. Steam: every installed app whose name says Jackbox
                    foreach (var common in roots.Where(r => r.EndsWith("common", StringComparison.OrdinalIgnoreCase)))
                    {
                        string apps = Path.GetDirectoryName(common);
                        string[] acfs; try { acfs = Directory.GetFiles(apps, "appmanifest_*.acf"); } catch { continue; }
                        foreach (var acf in acfs)
                        {
                            string txt; try { txt = File.ReadAllText(acf); } catch { continue; }
                            Func<string, string> val = k => { var m = System.Text.RegularExpressions.Regex.Match(txt, "\"" + k + "\"\\s+\"([^\"]*)\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : null; };
                            string id = val("appid"), name = val("name"), dir = val("installdir");
                            if (id == null || name == null || dir == null) continue;
                            var kt = KnownById(id);
                            if (kt == null && name.IndexOf("jackbox", StringComparison.OrdinalIgnoreCase) < 0) continue;
                            if (knownIds.Contains(id) || seen.Contains("steam:" + id) || knownName.Contains(Search.Norm(name))) continue;
                            string folder = Path.Combine(common, dir);
                            string exe = ExeFor(folder, kt, dir);
                            if (kt != null) Paths.Trace("scan: Steam has " + name + " (" + id + ") in " + folder + (exe == null ? ": no game exe found there" : ": " + Path.GetFileName(exe)));
                            if (exe == null || knownExe.Contains(Path.GetFullPath(exe)) || IsLauncherExe(Path.GetFileName(exe))) continue;
                            found.Add(new FoundPack { Key = "steam:" + id, AppId = id, Name = kt != null ? kt.Name : name, Folder = Path.GetDirectoryName(exe), Exe = Path.GetFileName(exe), Known = kt, Args = ArgsFor(exe, kt, id) });
                        }
                    }
                    // 2. your games folder: a Jackbox exe nobody has claimed yet (also catches copies that are not from Steam)
                    foreach (var root in new[] { gamesDir, baseDir }.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (!Directory.Exists(root)) continue;
                        // every exe up to 7 folders deep (with a time and folder limit, and skipping folders that are never games)
                        var exes = new List<string>();
                        var skipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "data", "save", "saves", "logs", "cache", "node_modules", ".git", "windows", "$recycle.bin", "system volume information", "redist", "_commonredist", "directx", "dotnet", "covers", "fonts" };
                        var bq = new Queue<KeyValuePair<string, int>>(); bq.Enqueue(new KeyValuePair<string, int>(root, 0));
                        var bsw = Stopwatch.StartNew(); int bn = 0;
                        while (bq.Count > 0 && bn < 4000 && bsw.ElapsedMilliseconds < 1500)
                        {
                            var cur = bq.Dequeue(); bn++;
                            try
                            {
                                if (cur.Value > 0)
                                    foreach (var f in Directory.EnumerateFiles(cur.Key, "*.exe"))
                                    {
                                        string fn0 = Path.GetFileName(f), dn0 = Path.GetFileName(cur.Key);
                                        if (fn0.IndexOf("jackbox", StringComparison.OrdinalIgnoreCase) >= 0 || KnownByName(Path.GetFileNameWithoutExtension(f)) != null
                                            || (KnownByName(dn0) != null && !IsLauncherExe(fn0) && fn0.IndexOf("crash", StringComparison.OrdinalIgnoreCase) < 0)) exes.Add(f);
                                    }
                                if (cur.Value < 7)
                                    foreach (var d in Directory.EnumerateDirectories(cur.Key))
                                    {
                                        string dn = Path.GetFileName(d);
                                        if (dn.StartsWith(".") || skipDirs.Contains(dn)) continue;
                                        bq.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                                    }
                            }
                            catch { } // a folder we may not open
                        }
                        if (bq.Count > 0) Paths.Trace("scan: stopped at the limit in " + root + " (" + bn + " folders, " + bsw.ElapsedMilliseconds + " ms)");
                        foreach (var f in exes)
                        {
                            string fn = Path.GetFileName(f), name = Path.GetFileNameWithoutExtension(f);
                            if (knownExe.Contains(Path.GetFullPath(f)) || seen.Contains("exe:" + fn.ToLowerInvariant()) || knownName.Contains(Search.Norm(name)) || IsLauncherExe(fn)) continue;
                            if (found.Any(x => string.Equals(x.Exe, fn, StringComparison.OrdinalIgnoreCase))) continue;
                            var kn = KnownByName(name) ?? KnownByName(Path.GetFileName(Path.GetDirectoryName(f)));
                            if (kn != null) Paths.Trace("scan: found " + kn.Name + " at " + f);
                            if (kn != null && found.Any(x => x.Known == kn)) continue; // already found through Steam
                            found.Add(new FoundPack { Key = IsSharedStarter(fn) ? "exe:" + Path.GetFullPath(f).ToLowerInvariant() : "exe:" + fn.ToLowerInvariant(), Name = kn != null ? kn.Name : name, Folder = Path.GetDirectoryName(f), Exe = fn, Known = kn, AppId = kn != null ? kn.AppId : null, Args = ArgsFor(fn, kn, null) });
                        }
                    }
                    // a cover from Steam on this PC first (works offline)
                    foreach (var fp in found)
                    {
                        string aid = fp.AppId ?? (fp.Known != null ? fp.Known.AppId : null);
                        if (aid == null) continue;
                        string lh = LocalSteamHeader(aid, 400);
                        if (lh != null) try { Directory.CreateDirectory(coverDir); string cf = Path.Combine(coverDir, aid + ".jpg"); File.Copy(lh, cf, true); fp.Cover = cf; } catch { }
                    }
                    // details from the public Steam store (an exe found without Steam is matched by name through Steam's search)
                    if (found.Count > 0)
                    {
                        try { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; } catch { }
                        using (var wc = new System.Net.WebClient { Encoding = Encoding.UTF8 })
                            foreach (var fp in found)
                            {
                                try
                                {
                                    wc.Headers["User-Agent"] = "Mozilla/5.0";
                                    if (fp.AppId == null)
                                    {
                                        string sj = wc.DownloadString("https://store.steampowered.com/api/storesearch/?term=" + Uri.EscapeDataString(fp.Name) + "&l=english&cc=US");
                                        var m = System.Text.RegularExpressions.Regex.Match(sj, "\"id\":(\\d+),\"name\":\"([^\"]+)\"");
                                        if (m.Success && Search.Norm(m.Groups[2].Value) == Search.Norm(fp.Name)) fp.AppId = m.Groups[1].Value;
                                    }
                                    if (fp.AppId == null) continue;
                                    wc.Headers["User-Agent"] = "Mozilla/5.0";
                                    fp.Info = SteamInfo.Parse(wc.DownloadString("https://store.steampowered.com/api/appdetails?appids=" + fp.AppId + "&l=english"), fp.AppId);
                                    if (fp.Info != null && !string.IsNullOrEmpty(fp.Info.HeaderUrl) && fp.Cover == null)
                                    {
                                        Directory.CreateDirectory(coverDir);
                                        string cf = Path.Combine(coverDir, fp.AppId + ".jpg");
                                        wc.Headers["User-Agent"] = "Mozilla/5.0";
                                        File.WriteAllBytes(cf, wc.DownloadData(fp.Info.HeaderUrl));
                                        fp.Cover = cf;
                                    }
                                }
                                catch (Exception ex) { Paths.Log(ex, "new pack info " + fp.Name); }
                            }
                    }
                }
                catch (Exception ex) { Paths.Log(ex, "new pack scan"); }
                Paths.Trace("new pack scan: " + found.Count + " new");
                try { ui.BeginInvoke((Action)(() => { try { if (found.Count > 0) SortFound(found); RecheckInstalled(); } finally { scanRunning = false; } })); }
                catch { scanRunning = false; }
            });
        }

        // packs go in by themselves; anything else waits in Settings > Catalog until you add or ignore it
        // a pack you installed or uninstalled while the launcher was open: its Installed / Not installed updates
        void RecheckInstalled()
        {
            bool changed = false;
            if (packs.Any(p => !File.Exists(ExePath(p)))) { try { foundExes.Clear(); FindGames(); } catch (Exception ex) { Paths.Log(ex, "game finder") ; } }
            foreach (var p in packs) { bool now = File.Exists(ExePath(p)); if (now != p.Installed) { p.Installed = now; changed = true; } }
            if (changed) { Paths.Trace("installed packs changed"); DropTileImages(); UpdateFilter(); entriesCache = null; settingsDirty = true; }
        }

        // ---- picking up installs while the launcher is open, without polling:
        // Windows tells us when something changes in the Steam libraries or the games folder (a short wait lets an
        // install finish writing), and coming back to the window checks once more, at most once a minute
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        System.Windows.Forms.Timer watchDelay;
        void StartWatching()
        {
            try
            {
                watchDelay = new System.Windows.Forms.Timer { Interval = 4000 };
                watchDelay.Tick += delegate { watchDelay.Stop(); if (!hiddenForGame) { Paths.Trace("rescan: something changed in a game folder"); StartAutoAdd(); } };
                Action<string, string, bool> watch = (dir, filter, sub) =>
                {
                    if (!Directory.Exists(dir)) return;
                    // Steam records: files. Game folders: only folders appearing or going (games saving files do not count)
                    var w = new FileSystemWatcher(dir, filter) { IncludeSubdirectories = sub, NotifyFilter = sub ? NotifyFilters.DirectoryName : NotifyFilters.FileName | NotifyFilters.DirectoryName };
                    FileSystemEventHandler h = (o, e) => { try { BeginInvoke((Action)(() => { watchDelay.Stop(); watchDelay.Start(); })); } catch { } };
                    w.Created += h; w.Deleted += h; w.Renamed += (o, e) => h(o, null);
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                };
                foreach (var root in FinderRoots())
                {
                    if (root.EndsWith("common", StringComparison.OrdinalIgnoreCase)) watch(Path.GetDirectoryName(root), "appmanifest_*.acf", false); // Steam's install records
                    else watch(root, "*", true); // a game folder added anywhere in the games folder (folders only, see below)
                }
                Paths.Trace("watching " + watchers.Count + " folders for new installs");
            }
            catch (Exception ex) { Paths.Log(ex, "watch folders"); }
        }
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            if (autoAddStarted && !hiddenForGame && clock.Elapsed.TotalMilliseconds - lastScanAt > 60000) StartAutoAdd();
        }

        void AnswerFound(int i, bool add)
        {
            if (i < 0 || i >= foundAsk.Count) return;
            var f = foundAsk[i]; foundAsk.RemoveAt(i); entriesCache = null; panelSnapStale = true;
            if (add) { AddFoundPacks(new List<FoundPack> { f }); Msg("Added " + f.Name + ".", true); }
            else { prefs.AutoSeen.Add(f.Key); prefs.Save(); Msg("Ignored " + f.Name + ". It will not be suggested again.", true); }
        }

        void SortFound(List<FoundPack> found)
        {
            Func<FoundPack, string> nameOf = f => f.Info != null && !string.IsNullOrEmpty(f.Info.Name) ? f.Info.Name : f.Name;
            var packsFound = found.Where(f => f.Known != null || IsPackName(nameOf(f))).ToList(); // known Jackbox titles and packs: added by themselves
            var others = found.Where(f => f.Known == null && !IsPackName(nameOf(f)) && !foundAsk.Any(x => x.Key == f.Key)).ToList();
            foreach (var f in others) { f.Name = nameOf(f); foundAsk.Add(f); }
            if (packsFound.Count > 0) AddFoundPacks(packsFound);
            if (others.Count > 0)
            {
                entriesCache = null; settingsDirty = true; panelSnapStale = true;
                if (packsFound.Count == 0) ShowToast(others.Count == 1 ? "Found " + others[0].Name + ": add it in Settings, Library" : "Found " + others.Count + " Jackbox apps: add them in Settings, Library");
            }
        }

        // ---- sharper covers: Steam keeps a 920 x 430 copy of each header (the store shows it at 460 x 215).
        // It is fetched once per pack in the background and kept in data\covers; the built-in cover stays as the fallback.
        static string HdCoverFile(string appId) { return Path.Combine(Paths.Covers, "hd_" + appId + ".jpg"); }

        // Steam's own copy of a game's library header on this PC (no internet needed): Steam\appcache\librarycache,
        // as <id>_header.jpg (older Steam) or inside a <id> folder (newer Steam). The widest header-shaped one wins.
        static string SteamDir()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                { var sp = k == null ? null : k.GetValue("SteamPath") as string; if (!string.IsNullOrEmpty(sp)) return sp.Replace('/', '\\'); }
            }
            catch { }
            return null;
        }
        static string LocalSteamHeader(string appId, int minWidth)
        {
            try
            {
                string sd = SteamDir(); if (sd == null) return null;
                string lc = Path.Combine(Path.Combine(sd, "appcache"), "librarycache");
                if (!Directory.Exists(lc)) return null;
                var cands = new List<string>();
                foreach (var f in Directory.GetFiles(lc, appId + "_*header*.jpg")) cands.Add(f);
                string sub = Path.Combine(lc, appId);
                if (Directory.Exists(sub)) cands.AddRange(Directory.GetFiles(sub, "*header*.jpg", SearchOption.AllDirectories));
                string best = null; int bestW = 0;
                foreach (var f in cands)
                    try
                    {
                        using (var fs = File.OpenRead(f)) using (var im = Image.FromStream(fs, false, false))
                        {
                            float ar = (float)im.Width / im.Height;
                            if (ar > 2.0f && ar < 2.3f && im.Width >= minWidth && im.Width > bestW) { best = f; bestW = im.Width; }
                        }
                    }
                    catch { }
                if (best != null) Paths.Trace("Steam's own picture for " + appId + ": " + best + " (" + bestW + " wide)");
                return best;
            }
            catch { return null; }
        }
        void FetchHdCovers()
        {
            var ids = new List<KeyValuePair<string, string>>();
            foreach (var p in packs)
            {
                string id = SteamInfo.AppId(p.Steam);
                if (id == null || File.Exists(HdCoverFile(id)) || ids.Any(x => x.Key == id)) continue;
                string none = HdCoverFile(id) + ".none"; // Steam answered but had no larger copy: asked again after 30 days
                try { if (File.Exists(none) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(none)).TotalDays < 30) continue; } catch { }
                ids.Add(new KeyValuePair<string, string>(id, p.Short));
            }
            if (ids.Count == 0) return;
            var ui = this;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                int got = 0;
                try { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; } catch { }
                foreach (var kv in ids)
                {
                    string id = kv.Key;
                    // Steam's own sharper copy already on this PC: no download needed
                    string local = LocalSteamHeader(id, 900);
                    if (local != null) { try { File.Copy(local, HdCoverFile(id), true); got++; Paths.Trace("HD cover for " + kv.Value + ": from Steam on this PC"); continue; } catch { } }
                    try
                    {
                        using (var wc = new System.Net.WebClient { Encoding = Encoding.UTF8 })
                        {
                            // the store's own address for the header (newer packs keep it under a changing folder name)
                            var bases = new List<string>(); bool reached = false;
                            try
                            {
                                wc.Headers["User-Agent"] = "Mozilla/5.0";
                                string hu = SteamInfo.JsonString(wc.DownloadString("https://store.steampowered.com/api/appdetails?appids=" + id + "&filters=basic&l=english"), "header_image");
                                reached = true;
                                if (!string.IsNullOrEmpty(hu)) { hu = hu.Split('?')[0]; bases.Add(hu.Substring(0, hu.LastIndexOf('/') + 1)); }
                            }
                            catch { }
                            bases.Add("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/" + id + "/");
                            bases.Add("https://cdn.cloudflare.steamstatic.com/steam/apps/" + id + "/");
                            byte[] best = null; string from = null;
                            foreach (var b in bases.Distinct())
                                foreach (var name in new[] { "header_2x.jpg", "library_header_2x.jpg" })
                                {
                                    if (best != null) break;
                                    try
                                    {
                                        wc.Headers["User-Agent"] = "Mozilla/5.0";
                                        var data = wc.DownloadData(b + name);
                                        using (var ms = new MemoryStream(data)) using (var im = Image.FromStream(ms))
                                        {
                                            float ar = (float)im.Width / im.Height;
                                            if (im.Width >= 900 && ar > 2.0f && ar < 2.3f) { best = data; from = b + name; }
                                        }
                                    }
                                    catch { } // not there: try the next
                                }
                            if (best != null) { File.WriteAllBytes(HdCoverFile(id), best); got++; Paths.Trace("HD cover for " + kv.Value + ": " + from); }
                            else if (reached) { Paths.Trace("HD cover for " + kv.Value + ": Steam has no larger header, the built-in one stays"); try { File.WriteAllText(HdCoverFile(id) + ".none", ""); } catch { } }
                            else { Paths.Trace("HD covers: Steam could not be reached, tried again next time"); break; }
                        }
                    }
                    catch (Exception ex) { Paths.Log(ex, "HD cover " + id); }
                }
                if (got > 0) try { ui.BeginInvoke((Action)(() => { Paths.Trace("HD covers: " + got + " new"); RebuildPacks(false); })); } catch { }
            });
        }

        void AddFoundPacks(List<FoundPack> found)
        {
            foreach (var fp in found)
            {
                var cp = new CustomPack { Name = fp.Name, Folder = fp.Folder, Exe = fp.Exe, Cover = fp.Cover, Args = fp.Args, Games = new List<CustomGame>() };
                if (fp.AppId != null) cp.Steam = "https://store.steampowered.com/app/" + fp.AppId;
                if (fp.Info != null)
                {
                    if (!string.IsNullOrEmpty(fp.Info.Name)) cp.Name = fp.Info.Name;
                    cp.Desc = fp.Info.Desc;
                    var mp = fp.AppId != null ? MpCatalog.PackForSteam(fp.AppId) : null;
                    var mg = mp != null ? MpCatalog.GamesOf(mp.Id) : new List<MpCatalog.G>();
                    cp.Games = mg.Count > 0 ? mg.Select(x => new CustomGame { Name = x.Title, Desc = SteamInfo.OneLiner(x.Desc ?? "") }).ToList() : fp.Info.Games;
                }
                if (fp.Known != null)
                {
                    cp.Name = fp.Known.Name; cp.Desc = fp.Known.Desc;
                    cp.Steam = "https://store.steampowered.com/app/" + fp.Known.AppId;
                    cp.Games = fp.Known.Games.Select(x => new CustomGame { Name = x[0], Desc = x[1] }).ToList();
                }
                if (cp.Games.Count == 0) cp.Games.Add(new CustomGame { Name = cp.Name, Desc = "" }); // a single game (or the list is unknown): the pack itself
                custom.Add(cp);
                prefs.AutoSeen.Add(fp.Key);
                Paths.Trace("new pack added: " + cp.Name + " (" + fp.Key + ")");
            }
            Catalog.Save(baseDir, custom); prefs.Save();
            RebuildPacks(true);
            Sfx.Play("favon");
            ShowToast(found.Count == 1 ? "Found " + Catalog.ShortName(custom[custom.Count - 1].Name) + " on this PC and added it" : "Found " + found.Count + " new packs on this PC and added them");
        }

        void FindGames()
        {
            var want = new HashSet<string>(packs.Where(p => p.Exe != null && !File.Exists(Path.Combine(Path.Combine(GamesDir, p.Folder ?? ""), p.Exe)))
                                                .Select(p => Path.GetFileName(p.Exe).ToLowerInvariant()));
            want.ExceptWith(foundExes.Where(kv => File.Exists(kv.Value)).Select(kv => kv.Key));
            if (want.Count == 0) return;
            var sw = Stopwatch.StartNew(); int visited = 0;
            foreach (var root in FinderRoots())
            {
                var q = new Queue<KeyValuePair<string, int>>(); q.Enqueue(new KeyValuePair<string, int>(root, 0));
                while (q.Count > 0 && want.Count > 0 && visited < 6000 && sw.ElapsedMilliseconds < 1500)
                {
                    var cur = q.Dequeue(); visited++;
                    try
                    {
                        foreach (var f in Directory.EnumerateFiles(cur.Key, "*.exe"))
                        {
                            string n = Path.GetFileName(f).ToLowerInvariant();
                            if (want.Remove(n)) foundExes[n] = f;
                        }
                        if (cur.Value < 7) // up to 7 folders deep
                            foreach (var d in Directory.EnumerateDirectories(cur.Key))
                            {
                                string dn = Path.GetFileName(d);
                                if (dn.StartsWith(".") || dn.Equals("data", StringComparison.OrdinalIgnoreCase) && cur.Key == baseDir) continue;
                                q.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                            }
                    }
                    catch { } // a folder we may not open: skipped
                }
            }
            Paths.Trace("game finder: " + foundExes.Count + " found elsewhere, " + visited + " folders, " + sw.ElapsedMilliseconds + " ms");
        }

        // (Re)creates the pack list: built-in packs first, then the ones added in Settings
        void RebuildPacks(bool animate)
        {
            entriesCache = null; settingsDirty = true;
            DropTileImages();
            var oldPacks = packs;
            var list = new List<Pack>();
            foreach (var b in Data.All())
            {
                int idx = custom.FindIndex(c => c.Replaces == b.BuiltinKey);
                if (idx < 0) { list.Add(b); continue; }
                if (custom[idx].Hidden) continue;
                var ep = Catalog.ToPack(custom[idx], idx);
                ep.Custom = false; ep.BuiltinKey = b.BuiltinKey; ep.Res = b.Res;
                if (string.IsNullOrWhiteSpace(custom[idx].Desc)) ep.Desc = b.Desc;
                if (ep.Games.Length == 0) ep.Games = b.Games;
                list.Add(ep);
            }
            for (int c = 0; c < custom.Count; c++) if (custom[c].Replaces == null && !custom[c].Hidden) list.Add(Catalog.ToPack(custom[c], c));
            // numbered Party Packs in number order, everything else (Naughty Pack, other packs) after them
            var builtinOrder = Data.All().ToDictionary(b => b.BuiltinKey, b => PackOrder(b.Short));
            foreach (var p in list) p.Order = !p.Custom && p.BuiltinKey != null && builtinOrder.ContainsKey(p.BuiltinKey) ? builtinOrder[p.BuiltinKey] : PackOrder(p.Short);
            string selKey = packs != null && sel < packs.Length ? CoverKey(packs[sel]) : null;
            packs = list.Select((p, i) => new { p, i }).OrderBy(x => x.p.Order).ThenBy(x => x.i).Select(x => x.p).ToArray();
            try { FindGames(); } catch (Exception ex) { Paths.Log(ex, "game finder"); }
            try { ApplyGameEdits(); } catch (Exception ex) { Paths.Log(ex, "game edits"); }
            foreach (var p in packs)
            {
                p.Cover = LoadCover(p); p.Brush = Gfx.Tex(p.Cover, WrapMode.Clamp); coverSmall.Remove(p);
                p.Installed = File.Exists(ExePath(p));
            }
            sel = 0;
            if (selKey != null) for (int i = 0; i < packs.Length; i++) if (CoverKey(packs[i]) == selKey) sel = i;
            ScanGameFolders();
            LoadGameArtList(); PreloadArt();
            RebuildItems(animate);
            if (oldPacks != null)
                foreach (var op in oldPacks)
                {
                    try { if (op.Brush != null) op.Brush.Dispose(); if (op.Cover != null) op.Cover.Dispose(); } catch { }
                }
            if (settingsOpen)
            {
                curW = tgtW;
                for (int i = 0; i < items.Length; i++) { tileVis[i] = match[i] ? 1 : 0; if (match[i]) { var r = SlotRect(SlotOf(i)); px[i] = r.X; py[i] = r.Y; } }
                DropSnapshot(); // made again when the processor next draws Settings
            }
        }

        static string FavKey(Pack p, Game g) { return g == null ? CoverKey(p) : CoverKey(p) + "/" + g.Norm; }

        // (Re)creates the grid items for the current view. Tiles that existed before keep their place
        // so they can glide to their new spot; new ones fade in.
        void RebuildItems(bool animate)
        {
            var old = new Dictionary<string, float[]>();
            if (items != null && px != null)
                for (int i = 0; i < items.Length && i < px.Length; i++) old[items[i].Key] = new[] { px[i], py[i], tileVis[i] };
            string heroKey = heroItem >= 0 && heroItem < items.Length ? items[heroItem].Key : null;
            var list = new List<Item>();
            for (int pi = 0; pi < packs.Length; pi++)
            {
                var p = packs[pi];
                if (!gamesView) { list.Add(new Item { P = p, PI = pi, Key = "p:" + CoverKey(p), FavKey = FavKey(p, null) }); continue; }
                for (int gi = 0; gi < p.Games.Length; gi++)
                {
                    var gm = p.Games[gi];
                    if (prefs.HiddenGames != null && prefs.HiddenGames.Contains(FavKey(p, gm))) continue; // hidden (still on its pack's page)
                    list.Add(new Item { P = p, G = gm, PI = pi, GI = gi, Key = "g:" + FavKey(p, gm), FavKey = FavKey(p, gm) });
                }
            }
            if (gamesView && list.Count > 0)
                for (int k = 0; k < RecN; k++) { var f = list[0]; list.Add(new Item { Rec = true, P = f.P, G = f.G, PI = f.PI, GI = f.GI, Key = f.Key, FavKey = f.FavKey }); }
            items = list.ToArray();
            int n = items.Length;
            tileHover = new float[n]; hoverVel = new float[n]; tileVis = new float[n]; px = new float[n]; py = new float[n];
            match = new bool[n]; matchGame = new string[n]; nameMatch = new bool[n];
            heartR = new RectangleF[n]; favPop = new float[n];
            PickCols();
            if (!animate) curW = tgtW;
            for (int i = 0; i < n; i++)
            {
                float[] o;
                if (animate && old.TryGetValue(items[i].Key, out o)) { px[i] = o[0]; py[i] = o[1]; tileVis[i] = o[2]; }
                else { tileVis[i] = animate ? 0 : 1; px[i] = float.NaN; }
            }
            heroItem = -1; hoverTile = -1; focusTile = -1;
            if (heroKey != null) for (int i = 0; i < n; i++) if (items[i].Key == heroKey) heroItem = i;
            UpdateFilter();
            for (int i = 0; i < n; i++)
            {
                if (float.IsNaN(px[i])) { var r = SlotRect(Math.Max(0, SlotOf(i))); px[i] = r.X; py[i] = r.Y; }
                if (!animate) tileVis[i] = match[i] ? 1 : 0;
            }
        }

        // index of the tile that shows a pack (Packs view) or one of its games (Games view)
        int ItemForPack(int pi, int gi)
        {
            for (int i = 0; i < items.Length; i++)
                if (items[i].PI == pi && (items[i].G == null || gi < 0 || items[i].GI == gi)) return i;
            return -1;
        }

        static int LongestCommon(string a, string b)
        {
            int best = 0;
            var prev = new int[b.Length + 1];
            for (int i = 1; i <= a.Length; i++)
            {
                var cur = new int[b.Length + 1];
                for (int j = 1; j <= b.Length; j++)
                    if (a[i - 1] == b[j - 1]) { cur[j] = prev[j - 1] + 1; if (cur[j] > best) best = cur[j]; }
                prev = cur;
            }
            return best;
        }

        // Finds each game's own folder inside the pack so it can be launched directly (like the Megapicker does).
        void ScanGameFolders()
        {
            var report = new StringBuilder();
            report.AppendLine("Game folders found in each pack (used to launch games directly)");
            report.AppendLine();
            foreach (var p in packs)
            {
                foreach (var gm in p.Games) { gm.LaunchPath = null; gm.Folder = null; }
                string gamesDir;
                // next to the pack's own exe (where it really is, also when the game finder found it elsewhere)
                try { string ex = ExePath(p); gamesDir = Path.Combine(File.Exists(ex) ? Path.GetDirectoryName(ex) : Path.Combine(GamesDir, p.Folder ?? ""), "games"); } catch { continue; }
                report.AppendLine(p.Name + "  (" + gamesDir + ")");
                if (!Directory.Exists(gamesDir)) { report.AppendLine("  no games folder"); report.AppendLine(); continue; }
                var folders = new List<KeyValuePair<string, string>>(); // folder name -> main .swf
                try
                {
                    foreach (var d in Directory.GetDirectories(gamesDir))
                    {
                        string name = Path.GetFileName(d);
                        if (name.Equals("Picker", StringComparison.OrdinalIgnoreCase)) continue;
                        string swf = Path.Combine(d, name + ".swf");
                        if (!File.Exists(swf)) swf = Directory.GetFiles(d, "*.swf").FirstOrDefault();
                        folders.Add(new KeyValuePair<string, string>(name, swf));
                    }
                }
                catch { }
                var free = folders.Where(f => f.Value != null).ToList();
                // 1) known internal names, 2) exact name, 3) close name
                foreach (var gm in p.Games)
                {
                    var hit = free.FirstOrDefault(f => { string c; return GameInfo.Codenames.TryGetValue(Search.Norm(f.Key), out c) && c == gm.Norm; });
                    if (hit.Key == null) hit = free.FirstOrDefault(f => Search.Norm(f.Key) == gm.Norm);
                    if (hit.Key != null) { Assign(gm, hit, gamesDir); free.Remove(hit); }
                }
                while (true)
                {
                    float bestScore = 0; Game bestGame = null; KeyValuePair<string, string> bestFolder = default(KeyValuePair<string, string>);
                    foreach (var gm in p.Games.Where(x => x.LaunchPath == null))
                        foreach (var f in free)
                        {
                            string a = Search.Norm(f.Key), b = gm.Norm;
                            if (a.Length == 0 || b.Length == 0) continue;
                            int l = LongestCommon(a, b);
                            float score = (a.Contains(b) || b.Contains(a)) ? 0.9f : (float)l / Math.Min(a.Length, b.Length);
                            if (l >= 5 && score >= 0.6f && score > bestScore) { bestScore = score; bestGame = gm; bestFolder = f; }
                        }
                    if (bestGame == null) break;
                    Assign(bestGame, bestFolder, gamesDir); free.Remove(bestFolder);
                }
                foreach (var f in folders)
                {
                    var gm = p.Games.FirstOrDefault(x => x.Folder == f.Key);
                    report.AppendLine("  " + f.Key + (f.Value == null ? "  (no game file)" : "") + "  ->  " + (gm != null ? gm.Name : "not matched"));
                }
                foreach (var gm in p.Games.Where(x => x.LaunchPath == null))
                    report.AppendLine("  (no folder for " + gm.Name + ", opens the pack menu)");
                report.AppendLine();
            }
            try { File.WriteAllText(Path.Combine(Paths.Data, "games_found.txt"), report.ToString()); } catch { }
        }

        static void Assign(Game gm, KeyValuePair<string, string> folder, string gamesDir)
        {
            gm.Folder = folder.Key;
            // same form the Megapicker uses: games\<Folder>\<File>.swf, relative to the pack
            gm.LaunchPath = "games\\" + folder.Key + "\\" + Path.GetFileName(folder.Value);
        }

        Image GeneratedCover(string name)
        {
            var bmp = new Bitmap(460, 215);
            using (var g = Gfx.Open(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                var r = new Rectangle(0, 0, 460, 215);
                using (var b = new LinearGradientBrush(r, C.Purple, C.Pink, 25f) { WrapMode = WrapMode.TileFlipXY }) g.FillRectangle(b, r);
                using (var pen = new Pen(Color.FromArgb(26, 255, 255, 255), 14))
                    for (int x = -215; x < 460 + 215; x += 44) g.DrawLine(pen, x, 215, x + 215, 0);
                var m = System.Text.RegularExpressions.Regex.Match(name ?? "", @"(\d+)\s*$");
                string title = (m.Success ? name.Substring(0, m.Index) : name ?? "").Trim().ToUpperInvariant();
                if (title.StartsWith("THE ")) title = title.Substring(4);
                using (var f = new TF(Fam("Supria Black"), "Segoe UI", 28, FontStyle.Bold))
                using (var sf = new StringFormat())
                {
                    float maxW = m.Success ? 250 : 300;
                    var font = f.AllPrimary(title) ? f.P : f.F;
                    using (var sh = new SolidBrush(Color.FromArgb(70, 30, 10, 50))) g.DrawString(title, font, sh, new RectangleF(24, 26, maxW, 160), sf);
                    using (var wb = new SolidBrush(Color.White)) g.DrawString(title, font, wb, new RectangleF(22, 23, maxW, 160), sf);
                }
                if (m.Success)
                {
                    using (var f = new TF(Fam("Supria Black"), "Segoe UI", 130, FontStyle.Bold))
                    {
                        float w = Draw.W(g, f, m.Groups[1].Value);
                        float x = 460 - 26 - w, y = (215 - f.LineH) / 2;
                        using (var path = new GraphicsPath())
                        {
                            Draw.Txt(g, f, m.Groups[1].Value, Color.FromArgb(90, 30, 10, 50), x + 6, y + 6);
                            Draw.Txt(g, f, m.Groups[1].Value, C.Yellow, x, y);
                        }
                    }
                }
                else
                {
                    float gh = 150, gw = guy.Width * gh / guy.Height;
                    g.DrawImage(guy, new RectangleF(460 - gw - 16, 215 - gh - 10, gw, gh));
                }
            }
            return bmp;
        }

        // Covers are kept in the launcher's own "covers" folder, so they survive uninstalling a pack
        string CoversDir() { return Paths.Covers; }

        string ResolvePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                string full = Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path);
                if (File.Exists(full)) return full;
                // older catalogs pointed at .\covers, which now lives in .\data\covers
                string moved = Path.Combine(CoversDir(), Path.GetFileName(path));
                return File.Exists(moved) ? moved : full;
            }
            catch { return null; }
        }

        static string CoverKey(Pack p) { return p.Custom ? "pack_" + Search.Norm(p.Name) : "builtin_" + p.BuiltinKey; }

        // copies an image into the covers folder (only if it changed) and returns the stored path, relative when possible
        string StoreCover(string src, string key)
        {
            try
            {
                src = ResolvePath(src);
                if (src == null || !File.Exists(src)) return null;
                string dir = CoversDir();
                string full = Path.GetFullPath(src);
                if (full.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) return RelOrAbs(full);
                string ext = Path.GetExtension(src).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") ext = ".png";
                string dest = Path.Combine(dir, key + ext);
                foreach (var old in Directory.GetFiles(dir, key + ".*")) if (!old.Equals(dest, StringComparison.OrdinalIgnoreCase)) try { File.Delete(old); } catch { }
                var fi = new FileInfo(src);
                if (!File.Exists(dest) || new FileInfo(dest).Length != fi.Length || File.GetLastWriteTimeUtc(dest) < fi.LastWriteTimeUtc)
                    File.Copy(src, dest, true);
                return RelOrAbs(dest);
            }
            catch { return null; }
        }

        string StoredCover(string key)
        {
            try
            {
                var dir = CoversDir();
                if (!Directory.Exists(dir)) return null;
                return Directory.GetFiles(dir, key + ".*").FirstOrDefault();
            }
            catch { return null; }
        }

        Image LoadCover(Pack p)
        {
            string src = null;
            string chosen = ResolvePath(p.CoverPath);
            if (chosen != null && File.Exists(chosen)) src = chosen;
            // Steam's sharper copy of the header, when it has been fetched (and you have not picked your own)
            if (src == null) { string sid = SteamInfo.AppId(p.Steam); if (sid != null && File.Exists(HdCoverFile(sid))) src = HdCoverFile(sid); }
            // a built-in pack uses the cover inside the launcher, unless you picked another one
            if (src == null && !string.IsNullOrEmpty(p.Res) && Native.HasRes("cover_" + p.Res + ".png")) return Native.Res("cover_" + p.Res + ".png");
            if (src == null)
            {
                // a header.jpg/png in the game folder: remember a copy of it, then use it
                var header = Catalog.FindHeader(Path.Combine(GamesDir, p.Folder ?? ""));
                if (header != null) src = ResolvePath(StoreCover(header, CoverKey(p))) ?? header;
            }
            if (src == null) src = StoredCover(CoverKey(p)); // the game folder is gone, the remembered copy is not
            if (src != null) try { using (var tmp = Image.FromFile(src)) return new Bitmap(tmp); } catch { }
            if (!string.IsNullOrEmpty(p.Res) && Native.HasRes("cover_" + p.Res + ".png")) return Native.Res("cover_" + p.Res + ".png");
            return GeneratedCover(p.Name);
        }

        // ---------- search, filters, favorites, recently played ----------
        bool IsFav(string key) { return prefs.Favorites.Contains(key); }
        bool Fits(Game g) { return players <= 0 || g.PMax <= 0 || (players >= g.PMin && players <= g.PMax); }
        int FitCount(Pack p) { int n = 0; foreach (var g in p.Games) if (Fits(g)) n++; return n; }

        // position in the recently played list (0 = most recent), or -1
        // ---- "Good for tonight": a few games picked for this session, first on the Games page.
        // Picked from installed games that fit the player count, skipping what was played in the last few sessions,
        // mostly by the players' ranking (and your own votes), favorites nudged up, with some chance mixed in so the
        // row is different each time the launcher opens (but stays the same while it is open). At most one per pack.
        const int RecN = 5; const string RecHead = "Good for tonight";
        readonly int recSeed = Environment.TickCount;
        double RecJitter(string key) { unchecked { int h = recSeed; foreach (char c in key) h = h * 31 + c; return new Random(h).NextDouble(); } }
        void UpdateRecs()
        {
            var cands = new List<Item>();
            foreach (var it in items)
            {
                if (it.Rec || it.G == null || !it.P.Installed) continue;
                if (!Fits(it.G)) continue;
                if (prefs.FamilyFriendly && IsNaughty(it.P)) continue;
                int rr = RecentRank(it); if (rr >= 0 && rr < 6) continue; // played lately: let others have a turn
                cands.Add(it);
            }
            double maxPop = Math.Max(1, cands.Count > 0 ? cands.Max(c => PopScore(c)) : 1);
            var ranked = cands.OrderByDescending(c => PopScore(c) / maxPop * 0.55 + (IsFav(c.FavKey) ? 0.25 : 0) + RecJitter(c.FavKey) * 0.45).ToList();
            var picks = new List<Item>(); var usedPacks = new HashSet<int>();
            foreach (var c in ranked) { if (picks.Count >= RecN) break; if (usedPacks.Add(c.PI)) picks.Add(c); }
            int k = 0;
            foreach (var it in items)
            {
                if (!it.Rec) continue;
                if (k < picks.Count) { var c = picks[k]; it.P = c.P; it.G = c.G; it.PI = c.PI; it.GI = c.GI; it.Key = c.Key; it.FavKey = c.FavKey; it.RecUsed = true; }
                else it.RecUsed = false;
                k++;
            }
        }

        int RecentRank(Item it)
        {
            var rec = prefs.Recent;
            if (it.G != null) return rec.IndexOf(it.FavKey);
            string k = it.FavKey;
            for (int i = 0; i < rec.Count; i++) if (rec[i] == k || rec[i].StartsWith(k + "/")) return i;
            return -1;
        }

        // Packs view FAVORITES shows only packs you liked yourself (liking a game does not like its pack)
        bool PackHasFav(Item it) { return IsFav(it.FavKey); }

        bool catAll; // false: games with ANY picked category; true: games with ALL of them
        bool CatMatch(Game g)
        {
            if (catSel.Count == 0) return true;
            if (catAll) { foreach (var c in catSel) if (!g.HasTag(c)) return false; return true; }
            foreach (var c in catSel) if (g.HasTag(c)) return true;
            return false;
        }

        // the category a game is grouped under: its first one that you picked, otherwise its main one
        string GroupTag(Game g)
        {
            foreach (var tg in g.Tags) if (catSel.Contains(tg, StringComparer.OrdinalIgnoreCase)) return tg;
            return g.Tags.Length > 0 ? g.Tags[0] : "Other";
        }

        static string SortName(string n)
        {
            n = n.Trim();
            if (n.StartsWith("The ", StringComparison.OrdinalIgnoreCase)) n = n.Substring(4);
            return n;
        }

        int TagOrder(Game g)
        {
            if (g.Tags.Length == 0) return 999;
            string gt = GroupTag(g);
            int i = GameInfo.AllTags.FindIndex(x => string.Equals(x, gt, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? 998 : i;
        }

        void ToggleFav(string key, float bx = -1, float by = -1)
        {
            bool on = !prefs.Favorites.Remove(key);
            if (on) prefs.Favorites.Add(key);
            prefs.Save();
            Sfx.Play(on ? "favon" : "favoff");
            if (on && bx >= 0) HeartBurst(bx, by);
        }
        static PointF Mid(RectangleF r) { return new PointF(r.X + r.Width / 2, r.Y + r.Height / 2); }

        // Popular = the critics' lists, plus your own habits: every start here adds (up to 6 starts),
        // a heart adds more, and a game played in the last few sessions gets a small nudge
        int PopScore(Item it)
        {
            int score = GameInfo.Popularity(it.G.Norm);
            // what your room said after playing: the game's own votes, and half of the votes for its pack
            if (prefs.Votes != null)
            {
                int v; if (prefs.Votes.TryGetValue(it.FavKey, out v)) score += v * 60;
                if (prefs.Votes.TryGetValue(FavKey(it.P, null), out v)) score += v * 30;
            }
            int plays = 0;
            if (prefs.Plays != null) prefs.Plays.TryGetValue(it.FavKey, out plays);
            score += Math.Min(plays, 6) * 35;
            if (IsFav(it.FavKey)) score += 120;
            int ri = prefs.Recent.IndexOf(it.FavKey);
            if (ri >= 0 && ri < 5) score += 25 - ri * 5;
            return score;
        }

        string[] playingKeys; DateTime playStart;
        // after a game: the time spent goes onto the game and its pack
        string playingName;
        void CountPlayTime()
        {
            if (playingKeys == null) return;
            int secs = (int)Math.Max(0, Math.Min(24 * 3600, (DateTime.UtcNow - playStart).TotalSeconds));
            if (secs >= 180 && !string.IsNullOrEmpty(playingName) && !prefs.NoVotes) AskVote(playingKeys[0], playingName, secs / 60); // only after a real session
            if (prefs.PlaySeconds == null) prefs.PlaySeconds = new Dictionary<string, int>();
            foreach (var k in playingKeys) { int had; prefs.PlaySeconds.TryGetValue(k, out had); prefs.PlaySeconds[k] = had + secs; }
            if (prefs.Sessions == null) prefs.Sessions = new List<PlaySession>();
            prefs.Sessions.Add(new PlaySession { K = playingKeys[0], T = playStart.Ticks, S = secs });
            if (prefs.Sessions.Count > 3000) prefs.Sessions.RemoveRange(0, prefs.Sessions.Count - 3000);
            playingKeys = null;
            prefs.Save();
        }
        // "2h ago  •  1h 20m" for the Recent view; null when it was never started here
        string PlayedText(string key, bool longForm)
        {
            long t0; if (prefs.LastPlayed == null || !prefs.LastPlayed.TryGetValue(key, out t0)) return null;
            var ago = DateTime.UtcNow - new DateTime(t0, DateTimeKind.Utc);
            string a = ago.TotalMinutes < 1 ? "just now" : ago.TotalMinutes < 60 ? (int)ago.TotalMinutes + "m ago" : ago.TotalHours < 24 ? (int)ago.TotalHours + "h ago"
                     : ago.TotalDays < 7 ? (int)ago.TotalDays + "d ago" : new DateTime(t0, DateTimeKind.Utc).ToLocalTime().ToString("MMM d");
            int secs = 0; if (prefs.PlaySeconds != null) prefs.PlaySeconds.TryGetValue(key, out secs);
            string tm = secs < 60 ? "" : secs < 3600 ? (secs / 60) + "m" : (secs / 3600) + "h " + (secs % 3600 / 60) + "m";
            if (longForm) return "Last played " + a + (tm.Length > 0 ? "   \u2022   " + tm + " played in total" : "");
            return a + (tm.Length > 0 ? "  \u2022  " + tm : "");
        }

        void RememberPlayed(Pack p, Game g)
        {
            if (g == null && IsStandalone(p)) { string gk = FavKey(p, p.Games[0]); prefs.Recent.Remove(gk); prefs.Recent.Insert(0, gk); } // shows in Recent games too
            string key = FavKey(p, g);
            prefs.Recent.Remove(key);
            prefs.Recent.Insert(0, key);
            while (prefs.Recent.Count > 30) prefs.Recent.RemoveAt(prefs.Recent.Count - 1);
            if (prefs.Plays == null) prefs.Plays = new Dictionary<string, int>();
            int n; prefs.Plays.TryGetValue(key, out n); prefs.Plays[key] = n + 1;
            if (prefs.LastPlayed == null) prefs.LastPlayed = new Dictionary<string, long>();
            long nowT = DateTime.UtcNow.Ticks;
            prefs.LastPlayed[key] = nowT; prefs.LastPlayed[FavKey(p, null)] = nowT;
            playingKeys = g != null ? new[] { key, FavKey(p, null) } : new[] { key }; playStart = DateTime.UtcNow;
            playingName = g != null ? g.Name : p.Short;
            prefs.Save();
        }

        void UpdateFilter()
        {
            FullFor();
            // the grid is changing (All, Favorites, Recent, a search...): the detail card does not follow along.
            // It comes back once the mouse moves onto a tile again.
            infoItem = -1; infoPending = -1; infoAnim = 0; hoverTile = -1;
            string q = Search.Norm(query);
            visible.Clear();
            var ranks = new Dictionary<int, int>();
            bool recOn = gamesView && filter == 0 && q.Length == 0 && catSel.Count == 0 && prefs.Recs;
            if (recOn) UpdateRecs();
            var recList = new List<int>();
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i]; var p = it.P;
                matchGame[i] = null; nameMatch[i] = false;
                if (it.Rec) { match[i] = recOn && it.RecUsed; if (match[i]) recList.Add(i); continue; }
                bool ok;
                if (it.G == null)
                {
                    if (q.Length == 0) ok = true;
                    else
                    {
                        nameMatch[i] = p.NormName.Contains(q);
                        foreach (var g in p.Games) if (g.Find.Contains(q) && !RowHidden(p, g)) { matchGame[i] = g.Name; break; } // hidden games are not found
                        ok = nameMatch[i] || matchGame[i] != null;
                    }
                    if (ok && players > 0 && p.Games.Length > 0) ok = FitCount(p) > 0;
                    if (ok && filter == 1) ok = PackHasFav(it);
                }
                else
                {
                    ok = q.Length == 0 || it.G.Find.Contains(q) || p.NormName.Contains(q);
                    if (!ok && q.Length > 0) foreach (var tg in it.G.Tags) if (Search.Norm(tg).Contains(q)) { ok = true; break; } // "drawing" finds drawing games
                    if (ok) ok = Fits(it.G) && CatMatch(it.G);
                    if (ok && filter == 1) ok = IsFav(it.FavKey);
                }
                if (ok && prefs.HideMissing && !p.Installed) ok = false;
                if (ok && prefs.FamilyFriendly && IsNaughty(p)) ok = false;
                if (ok && filter == 2) { int r = RecentRank(it); ok = r >= 0; ranks[i] = r; }
                match[i] = ok;
                if (ok) visible.Add(i);
            }
            var groups = new List<string>();
            if (filter == 2) visible = visible.OrderBy(i => ranks[i]).ToList();
            else if (gamesView)
            {
                switch (sortMode)
                {
                    case 0: visible = visible.OrderBy(i => SortName(items[i].G.Name), StringComparer.OrdinalIgnoreCase).ToList(); break;
                    case 1:
                        visible = visible.OrderBy(i => items[i].PI).ThenBy(i => items[i].GI).ToList();
                        groups = visible.Select(i => items[i].P.Short).ToList();
                        break;
                    case 2:
                        visible = visible.OrderByDescending(i => PopScore(items[i])).ThenByDescending(i => items[i].P.Order)
                            .ThenBy(i => SortName(items[i].G.Name), StringComparer.OrdinalIgnoreCase).ToList();
                        break;
                    case 3:
                        visible = visible.OrderBy(i => TagOrder(items[i].G)).ThenBy(i => SortName(items[i].G.Name), StringComparer.OrdinalIgnoreCase).ToList();
                        groups = visible.Select(i => GroupTag(items[i].G)).ToList();
                        break;
                }
            }
            else if (q.Length == 0 && visible.Any(i => IsStandalone(items[i].P)) && visible.Any(i => !IsStandalone(items[i].P)))
            {
                // packs first, then the standalone games, all in the same grid (no heading)
                // packs keep their own order (by number); the standalone games are sorted A to Z on their own
                var packPart = visible.Where(i => !IsStandalone(items[i].P)).ToList();
                var soloPart = visible.Where(i => IsStandalone(items[i].P)).OrderBy(i => SortName(items[i].P.Name), StringComparer.OrdinalIgnoreCase).ToList();
                visible = packPart.Concat(soloPart).ToList();
            }
            if (recList.Count > 0 && visible.Count > RecN + 3)
            {
                // the picks go first, in a row of their own under their own heading
                if (groups.Count != visible.Count) groups = Enumerable.Repeat("All games", visible.Count).ToList();
                groups = Enumerable.Repeat(RecHead, recList.Count).Concat(groups).ToList();
                visible = recList.Concat(visible).ToList();
            }
            else foreach (int ri in recList) match[ri] = false;
            LayoutSlots(groups);
            if (focusTile >= 0 && (focusTile >= match.Length || !match[focusTile])) focusTile = visible.Count > 0 ? visible[0] : -1;
            scrollTarget = Math.Min(scrollTarget, MaxScroll());
        }

        // places every visible tile; with groups, each group starts a new row under its own heading
        void LayoutSlots(List<string> groups)
        {
            // while you type a search the tiles keep their size (no jumping around); otherwise they fit what is showing
            PickCols(query.Length > 0 ? (gamesView ? items.Length : packs.Length) : visible.Count, groups != null && groups.Count == visible.Count && visible.Count > 0);
            curW = tgtW; // tiles take their new size at once: pictures drawn at their own size are much cheaper than stretched ones
            slotR.Clear(); groupHeads.Clear(); groupCounts.Clear();
            float pitch = PitchFor(tgtW), th = tgtW * 215f / 460f;
            int count = visible.Count;
            if (groups == null || groups.Count != count || count == 0)
            {
                int rows = (Math.Max(1, count) + Cols - 1) / Cols;
                float content = rows * pitch - 14;
                float y0 = GridY, avail = GridBottom - GridY;
                // a short list (like the packs) spreads its rows out a little instead of leaving big bands above and below
                if (query.Length == 0 && content < avail && rows > 1)
                {
                    float extra = Math.Min(40, (avail - content) / (rows + 1));
                    pitch += extra; content = rows * pitch - 14 - extra;
                }
                if (query.Length == 0 && content < avail) y0 += (avail - content) / 2;
                for (int slot = 0; slot < count; slot++)
                {
                    int r = slot / Cols, c = slot % Cols;
                    int inRow = r == rows - 1 ? count - r * Cols : Cols;
                    float rowW = inRow * tgtW + (inRow - 1) * GapX;
                    float x0 = (W - rowW) / 2;
                    slotR.Add(new RectangleF(x0 + c * (tgtW + GapX), y0 + r * pitch, tgtW, th));
                }
                contentBottom = y0 + rows * pitch;
                return;
            }
            float fullW = Cols * tgtW + (Cols - 1) * GapX, gx = (W - fullW) / 2;
            float y = GridY - 4;
            int start = 0;
            while (start < count)
            {
                int end = start;
                while (end < count && groups[end] == groups[start]) end++;
                if (groups[start].Length > 0) // an empty label: no heading (the packs above the Standalone row)
                {
                    if (start > 0) y += 8;
                    groupHeads.Add(new KeyValuePair<string, float>(groups[start], y));
                    groupCounts.Add(groups[start] == RecHead ? (players > 0 ? "PICKED FOR " + players + (players == 1 ? " PLAYER" : " PLAYERS") : "NEW PICKS EVERY TIME YOU OPEN THE LAUNCHER")
                                    : (end - start) == 1 ? "1 GAME" : (end - start) + " GAMES");
                    y += 34;
                }
                else y += 6;
                int gn = end - start, grows = (gn + Cols - 1) / Cols;
                for (int k = start; k < end; k++)
                {
                    int r = (k - start) / Cols, c = (k - start) % Cols;
                    float rx = gx;
                    if (groups[start].Length == 0) // the packs: like the plain grid, a short last row sits in the middle
                    {
                        int inRow = r == grows - 1 ? gn - r * Cols : Cols;
                        rx = (W - (inRow * tgtW + (inRow - 1) * GapX)) / 2;
                    }
                    slotR.Add(new RectangleF(rx + c * (tgtW + GapX), y + r * pitch, tgtW, th));
                }
                y += ((end - start + Cols - 1) / Cols) * pitch + 10;
                start = end;
            }
            contentBottom = y;
        }

        static bool IsStandalone(Pack p) { return p != null && p.Games.Length == 1; }
        int SlotOf(int i) { int s = visible.IndexOf(i); return s; }

        // Rows are centered, so a short last row sits in the middle instead of hanging left (see LayoutSlots)
        RectangleF SlotRect(int slot)
        {
            if (slot >= 0 && slot < slotR.Count) return slotR[slot];
            return new RectangleF((W - tgtW) / 2, GridY, tgtW, tgtW * 215f / 460f);
        }

        float MaxScroll() { return Math.Max(0, contentBottom - 14 - GridBottom); }

        // current animated rectangle on screen (centered on its slot as the tile size animates)
        RectangleF TileNow(int i)
        {
            float w = TileWNow, h = TileHNow;
            return new RectangleF(px[i] + (tgtW - w) / 2, py[i] - scroll, w, h);
        }

        // ---------- animation loop ----------
        void Tick(object sender, EventArgs e)
        {
            if (hiddenForGame) return; // no work at all while a game is running
            if (!autoAddStarted && SinceShown > 2500) { autoAddStarted = true; StartAutoAdd(); StartWatching(); try { FetchHdCovers(); } catch (Exception ex) { Paths.Log(ex, "HD covers"); } }
            try { TickCore(); }
            catch (Exception ex) { Paths.Log(ex, "tick"); }
        }

        void TickCore()
        {
            double now = clock.Elapsed.TotalMilliseconds;
            float dt = (float)Math.Min(0.05, (now - lastMs) / 1000.0);
            lastMs = now;

            if (!closing && appear < 1f && !waitingSplash)
            {
                appear = Math.Min(1f, appear + dt / 0.22f);
                try { Opacity = Draw.EaseOut(appear); } catch { }
                if (appear >= 1f) EndSeeThrough();
            }

            moving = false;
            Snap = prefs.LessMotion ? 1000f : 2.2f; TagsStill = lite; // Less motion: everything lands at once; normal: snappy
            UpdateConfetti(dt);
            UpdateTags(dt);
            float step = dt / 0.2f; // page in and out
            if (prefs.LessMotion) t = tTarget; // no motion: pages switch at once
            else if (t < tTarget) t = Math.Min(tTarget, t + step); else if (t > tTarget) t = Math.Max(tTarget, t - step);
            if (t != tTarget) moving = true;

            float k = Rate(dt, 14f), km = Rate(dt, 11f);
            Ease(ref curW, tgtW, km, 0.05f);
            scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget));
            Ease(ref scroll, scrollTarget, Rate(dt, 12f), 0.2f);
            bool wasSettingsMoving = Math.Abs((settingsOpen ? 1f : 0f) - settingsAnim) > 0.001f;
            if (packSlide != 0) { Ease(ref packSlide, 0f, Rate(dt, 16f), 0.004f); }
            Ease(ref settingsAnim, settingsOpen ? 1f : 0f, Rate(dt, settingsOpen ? 13f : 10f), 0.002f);
            if (!settingsOpen && settingsAnim < 0.04f) settingsAnim = 0f; else if (settingsOpen && settingsAnim > 0.985f) settingsAnim = 1f; // no long invisible tail of fade frames
            if (wasSettingsMoving && !settingsOpen && settingsAnim == 0f) { DropSnapshot(); Invalidate(); }
            gearSpin += dt * (40f + 260f * gearHover);
            { bool m0 = moving; moving = false; Ease(ref gearHover, overGear ? 1f : 0f, HoverK(k), 0.003f); moving = m0; }
            bool settingsMoving = false;
            foreach (var key in btnHover.Keys.ToList())
            {
                float v = btnHover[key], target = key == overBtn ? 1f : 0f;
                if (Math.Abs(target - v) > 0.003f) { settingsMoving = true; btnHover[key] = v + (target - v) * k; } else btnHover[key] = target;
            }
            UpdateSettingsControls();
            if (!settingsOpen && !helpOpen && tTarget < 0.5f && !closing && !spinning && !padNav && !catOpen && !oskOpen && !quitAsk) // with a controller in use, or a menu open, tiles ignore the mouse
            {
                var mp = PointToClient(MousePosition);
                int ht = ClientRectangle.Contains(mp) ? TileAt(Unscale(mp)) : -1;
                if (ht != hoverTile)
                {
                    hoverTile = ht;
                    if (ht >= 0) focusTile = -1;
                    Cursor = ht >= 0 ? Cursors.Hand : Cursors.Default;
                }
            }
            bool gridMoving = false;
            for (int i = 0; i < items.Length; i++)
            {
                float target = (t < 0.01f && match[i] && (i == hoverTile || i == focusTile)) ? 1f : 0f;
                if (favPop[i] > 0) favPop[i] = Math.Max(0, favPop[i] - dt / 0.45f);
                bool m0 = moving; moving = false;
                if (lite)
                {
                    // Less motion: a tile takes its hover look at once, drawn whole in one frame. A spring drawn at the
                    // low idle rate could show a tile half old, half new for a moment (it looked like tearing).
                    if (tileHover[i] != target) { tileHover[i] = target; hoverVel[i] = 0; DirtyTile(i); tileLookChanged = true; }
                }
                else Spring(ref tileHover[i], ref hoverVel[i], target, dt);
                if (moving || favPop[i] > 0) DirtyTile(i); // only this tile and its surroundings need redrawing
                moving = false;
                Ease(ref tileVis[i], match[i] ? 1f : 0f, match[i] ? km : Rate(dt, 26f), 0.01f); // leaving tiles go quickly
                if (match[i])
                {
                    var r = SlotRect(SlotOf(i));
                    Ease(ref px[i], r.X, km, 0.1f); Ease(ref py[i], r.Y, km, 0.1f);
                }
                gridMoving |= moving; moving = m0;
            }
            moving |= gridMoving;
            Ease(ref playHover, overPlay ? 1f : 0f, k, 0.003f);
            // the yellow highlights spring over with a little overshoot
            if (prefs.LessMotion) { if (viewAnim != (gamesView ? 1f : 0f) || filterAnim != filter) dirtyToolbar = true; viewAnim = gamesView ? 1f : 0f; filterAnim = filter; viewVel = filterVel = 0; }
            if (Bouncy(ref viewAnim, ref viewVel, gamesView ? 1f : 0f, dt)) dirtyToolbar = true;
            if (Bouncy(ref filterAnim, ref filterVel, filter, dt)) dirtyToolbar = true;
            {
                // the detail panel appears after resting on a tile for a moment
                int want = t < 0.01f && !spinning && !catOpen && !dragThumb && settingsAnim <= 0f && !oskOpen && SinceShown > 1100 && IntroP(Math.Max(0, hoverTile)) >= 1f
                    ? (padNav ? (uiFocus == null ? focusTile : -1) : hoverTile) : -1;
                if (want != infoPending) { infoPending = want; infoSince = now; }
                // with a controller it waits until you rest on a tile, so it does not pop up on every move
                double wait = padNav ? 850 : (infoAnim > 0.3f ? 120 : 480);
                bool show = infoPending >= 0 && now - infoSince > wait && Math.Abs(scroll - scrollTarget) < 2;
                if (show && infoItem != infoPending)
                {
                    if (infoAnim < 0.05f) infoItem = infoPending;
                    else show = false; // fade the old one out first
                }
                { bool m0 = moving; Ease(ref infoAnim, show ? 1f : 0f, Rate(dt, show ? 14f : 22f), 0.004f); moving = m0; }
                if (infoAnim <= 0.004f && !show) infoItem = infoPending >= 0 && now - infoSince > wait ? infoPending : -1;
                if ((infoAnim > 0 && infoAnim < 1) || (infoPending >= 0 && infoAnim < 1)) DirtyInfo();
            }
            PollPad(now);
            UpdateGuyWindow(now, dt);
            if (UpdateParticles(Math.Min(dt, 0.05f))) moving = true;
            if (Bouncy(ref sortAnim, ref sortVel, sortMode, dt)) dirtyToolbar = true;
            if (guyJump >= 0) { guyJump += dt / 0.7f; if (guyJump >= 1) guyJump = -1; } // header: redrawn every frame anyway
            { bool m0 = moving; moving = false; Ease(ref sfxHover, overSfx ? 1f : 0f, HoverK(k), 0.003f); moving = m0; }
            Ease(ref catAnim, catOpen ? 1f : 0f, Rate(dt, 18f), 0.002f);
            if (catOpen || catAnim > 0) FullFor(60);
            { bool m0 = moving; moving = false; Ease(ref thumbHover, dragThumb || overThumb ? 1f : 0f, k, 0.003f); if (moving) dirtyScrollbar = true; moving = m0; }
            {
                bool m0 = moving; moving = false;
                foreach (var key in ToolKeys)
                {
                    float v; toolHover.TryGetValue(key, out v);
                    float tv = key == overTool || key == uiFocus ? 1f : 0f;
                    Ease(ref v, tv, k, 0.003f); toolHover[key] = v;
                }
                if (moving) dirtyToolbar = true;
                moving = m0;
            }
            Ease(ref favHover, overFav || (Detail && detailFocus == "fav") ? 1f : 0f, k, 0.003f);
            Ease(ref prevPackHover, overPrevPack ? 1f : 0f, k, 0.003f); Ease(ref nextPackHover, overNextPack ? 1f : 0f, k, 0.003f);
            Ease(ref packMenuHover, overPackMenu || (Detail && detailFocus == "packmenu") ? 1f : 0f, k, 0.003f);
            if (detailFavPop > 0) { detailFavPop = Math.Max(0, detailFavPop - dt / 0.45f); moving = true; }
            if (spinning) { moving = true; SpinTick(now); }
            if (toast != null && now > toastUntil + 400) toast = null;
            if (toast != null) dirtyToast = true;
            UpdateCoverArt(dt);
            for (int ci = 0; ci < chipHover.Length; ci++) Ease(ref chipHover[ci], ci == overChip && Detail && t > 0.99f ? 1f : 0f, Rate(dt, 20f), 0.003f);
            Ease(ref backHover, overBack || detailFocus == "back" ? 1f : 0f, k, 0.003f);
            Ease(ref backSel, Detail && detailFocus == "back" ? 1f : 0f, k, 0.003f);
            Ease(ref steamHover, overSteam || (Detail && detailFocus == "steam") ? 1f : 0f, k, 0.003f);
            {
                // all in the header, which is redrawn every frame anyway
                bool m0 = moving;
                Ease(ref musicHover, overMusic ? 1f : 0f, HoverK(k), 0.003f);
                Ease(ref closeHover, overClose ? 1f : 0f, HoverK(k), 0.003f);
                Ease(ref minHover, overMin ? 1f : 0f, HoverK(k), 0.003f);
                Ease(ref fullHover, overFull ? 1f : 0f, HoverK(k), 0.003f);
                Ease(ref searchHover, overSearch ? 1f : 0f, HoverK(k), 0.003f);
                Ease(ref searchFocusAnim, (searchFocused || query.Length > 0) ? 1f : 0f, k, 0.003f);
                moving = m0;
                // any header button changed its look: the header is drawn again (in plain mode it otherwise waits)
                float sig = gearHover + sfxHover * 2 + musicHover * 4 + closeHover * 8 + minHover * 16 + fullHover * 32 + searchHover * 64;
                if (sig != headerHoverSig) { headerHoverSig = sig; headerChanged = true; }
            }

            if (closing || launching) music.Update(0f, dt, 0.22f);
            else music.Update(musicOn ? 1f : 0f, dt, musicOn ? 1.4f : 0.5f);

            if (launching)
            {
                closeFade -= dt / 0.25f;
                try { Opacity = Math.Max(0, closeFade); } catch { }
                if (closeFade <= 0) { launching = false; HideForGame(); return; }
                Invalidate(); return;
            }
            if (closing)
            {
                closeFade -= dt / 0.25f;
                try { Opacity = Math.Max(0, closeFade); } catch { }
                if (closeFade <= 0)
                {
                    loopDead = true; StopLoop(); timer.Stop(); music.Close();
                    if (jumping) { try { Hide(); if (guyWin != null) guyWin.Hide(); } catch { } return; } // the goodbye jump ends the app
                    Application.Exit(); return;
                }
                Invalidate(); return;
            }

            // Every frame repaints the whole window, so every animation stays in step.
            // Only the low-end mode slows down to about 30 frames per second while nothing is moving.
            bool busy = moving || settingsMoving || wasSettingsMoving || settingsDirty || fetching || appear < 1f
                        || SinceShown < 2200 || (settingsAnim > 0f && settingsAnim < 1f);
            // the closing picture of the panel is made ahead of time, while nothing is changing in Settings,
            // so pressing close starts the fade at once instead of first stopping to draw the whole panel
            if (settingsDirty || settingsMoving || oskOpen) { panelSnapStale = true; panelQuietSince = now; }
            if (settingsOpen && settingsAnim >= 1f && panelSnapStale && now - panelQuietSince > 350 && !IsDisposed) { MakePanelSnap(); panelSnapStale = false; }
            settingsDirty = false;
            // after anything you do (click, key, controller, scroll, filter) and while tiles play their
            // entrance, the whole window is redrawn; partial redraws are only for idle time and hovering
            bool introRunning = now - introBase < Math.Min(items.Length, 21) * introStep + 520;
            // the grid moved without an animation (dragging the scrollbar sets the scroll directly):
            // the whole grid has to be redrawn, not only the little confetti spots
            if (scroll != lastPaintScroll) { lastPaintScroll = scroll; FullFor(150); }
            bool partial = !busy && !forceFull && now >= fullUntil && !introRunning;
            forceFull = false;
            if (!partial)
            {
                ClearDirty();
                if (lite && !busy && !HeaderHoverMoving && !tileLookChanged && now - lastIdlePaint < 33) return;
                lastIdlePaint = now;
                Invalidate();
                return;
            }
            // Nothing big is moving: only redraw the parts that change. At full screen this is the
            // difference between redrawing millions of pixels every frame and a few thousand.
            if (lite && !HeaderHoverMoving && !headerChanged && !tileLookChanged && now - lastIdlePaint < 33) return; // keep the dirty spots for the next frame, so nothing gets stuck
            // Idle: when only the decoration moves (chasing lights, twinkles, confetti), it is drawn about 30 times a second
            // instead of at the monitor's full rate (90 or 144 times a second), and about 15 times a second while another
            // window is in front. Anything you do (hovering, clicking, scrolling) still draws at full speed.
            {
                bool decoOnly = dirtyRects.Count == 0 && !headerChanged && !HeaderHoverMoving && !tileLookChanged && !dirtyToolbar && !dirtyScrollbar
                                && !dirtyToast && uiFocus == null && !(Detail && descRow >= 0) && !(Detail && detailFocus != null) && !settingsOpen && !helpOpen && !quitAsk && !voteAsk;
                double gap = Form.ActiveForm != this ? 66 : 33;
                if (decoOnly && now - lastIdlePaint < gap) return;
            }
            lastIdlePaint = now;
            if (settingsAnim < 1f)
            {
                float ext = ExtX;
                if (!lite || headerChanged || (lite && HeaderHoverMoving)) Dirty(new RectangleF(-ext, 0, W + 2 * ext, HeaderH + 12)); // bulbs, twinkles, tags (every other frame at full screen)
                if (dirtyToolbar && !Detail) Dirty(new RectangleF(-EX, ToolTop, W + 2 * EX, ToolBottom - ToolTop));
                if (dirtyScrollbar) Dirty(new RectangleF(W + EX - 26, GridY - 8, 26, GridBottom - GridY + 16));
                if (dirtyToast) Dirty(new RectangleF(W / 2f - 320, H - 100, 640, 60));
                if (uiFocus != null && !Detail) { var ur = UiRect(uiFocus); ur.Inflate(12, 12); Dirty(ur); }
                if (Detail && t > 0.99f && sel < packs.Length && packs[sel].Installed) { var pr = PlayR; pr.Inflate(24, 24); Dirty(pr); } // PLAY pulses
                if (Detail && descRow >= 0 && !descDirty.IsEmpty) { var dd = descDirty; dd.Inflate(4, 4); Dirty(dd); } // a description sliding along
                if (Detail && detailFocus != null) { Dirty(new RectangleF(0, HeaderH, 512, H - HeaderH)); Dirty(Draw.Grow(FavR, 1.6f)); } // the focus ring pulses
            }
            if (!lite) foreach (var cr in confettiDirty) Invalidate(ToWin(cr)); // just the little spots the confetti moved through
            foreach (var dr in dirtyRects) Invalidate(ToWin(dr));
            ClearDirty();
        }

        // A window fading in is "see-through" (layered), which Windows draws much more slowly.
        // Once fully shown it must become a normal window again.
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        void EndSeeThrough()
        {
            try
            {
                Opacity = 1.0;
                if (IsMono) return;
                const int GWL_EXSTYLE = -20, WS_EX_LAYERED = 0x80000;
                int ex = GetWindowLong(Handle, GWL_EXSTYLE);
                if ((ex & WS_EX_LAYERED) != 0) { SetWindowLong(Handle, GWL_EXSTYLE, ex & ~WS_EX_LAYERED); Paths.Trace("window set back to normal (not see-through)"); }
            }
            catch (Exception ex2) { Paths.Log(ex2, "see-through off"); }
        }

        // ---- speed check: Ctrl+Shift+P writes frames per second and drawing time to data\startup.log
        bool perfOn; int perfFrames, perfFull; double perfMs, perfFrom;
        void PerfFrame(double ms, bool full)
        {
            if (!perfOn) return;
            perfFrames++; perfMs += ms; if (full) perfFull++;
            double now = clock.Elapsed.TotalMilliseconds;
            if (now - perfFrom >= 1000)
            {
                Paths.Trace(string.Format("speed: {0} frames/s, {1:0.0} ms drawing each ({2} whole-window), window {3}x{4}, scale {5:0.00}{6}",
                    perfFrames, perfMs / Math.Max(1, perfFrames), perfFull, ClientSize.Width, ClientSize.Height, scale, lite ? ", lite mode" : ""));
                perfFrames = 0; perfFull = 0; perfMs = 0; perfFrom = now;
            }
        }

        // ---- the box guy outside the window (Windows only; in full screen he stays in the header)
        GuyWindow guyWin; bool guyWinFailed; double guyNextHop; float guyHoverWiggle;
        bool GuyOut { get { return guyWin != null && !guyWinFailed && !fullscreen; } }

        void CreateGuyWindow()
        {
            if (IsMono || guyWin != null) return;
            try
            {
                guyWin = new GuyWindow(guy, baseScale);
                guyWin.Pressed = GuyPressed;
                guyWin.Show(this); // owned: stays above the launcher, minimizes with it
                guyNextHop = clock.Elapsed.TotalMilliseconds + 6000;
                DropLayers(); // the header is redrawn for the guy being outside (title spacing)
                Paths.Trace("box guy window shown");
            }
            catch (Exception ex) { guyWinFailed = true; Paths.Log(ex, "box guy window"); try { if (guyWin != null) guyWin.Dispose(); } catch { } guyWin = null; }
        }

        // grab him to move the launcher; a plain click makes him jump
        void GuyPressed()
        {
            var before = Location;
            try { var dragFrom = Bounds; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); if (Bounds.Location != dragFrom.Location) EdgeSnap(); } catch { } // the drag ends when SendMessage returns: let go at a screen edge, it snaps
            if (Location == before) { if (guyPerch > 0.999f) PerchPoke(); else { guyJump = 0f; Sfx.Play("boing"); } }
            try { Activate(); } catch { }
        }

        float lastGuyX = float.NaN, lastGuyY, lastGuyT, lastGuyS, lastGuyA = -1, lastGuyZ, lastGuySpin; Point lastGuyPos;

        // ---- the box guy in Settings: he leaps onto the top edge of the panel and hangs out there.
        // He looks at the mouse, wanders along the edge, dances, cheers when something is saved,
        // slumps when something goes wrong, and does tricks when you poke him.
        float guyPerch;                 // 0 = at home by the title, 1 = sitting on the Settings panel
        float perchX = 410;             // where along the panel top he sits (launcher units): between the page title and the tabs
        float hopFrom, hopTo; double hopStart = -1; const double HopMs = 640;
        string trick; double trickStart; double nextIdle;
        bool faceLeft; double lastTurn; int showOff;
        static readonly RectangleF PerchRange = new RectangleF(362, 0, 96, 0); // between the title and the page tabs // x range on the panel top where he covers no buttons

        PointF GuyHomeFeet(out float size)
        {
            if (!fullscreen) { size = 1f; return new PointF(GuyWindow.OX + GuyWindow.GuyX + guyWin.GuyW / 2, GuyWindow.OY + GuyWindow.Ground); }
            // full screen: he lives in the header, smaller
            float gh = HeaderH - 6, gw = guy.Width * gh / guy.Height;
            size = gh * scale / (GuyWindow.GH * baseScale);
            return new PointF(16 - EX + gw / 2, 4 + gh);
        }

        void StartTrick(string name) { trick = name; trickStart = clock.Elapsed.TotalMilliseconds; }

        // a poke while he sits on the panel: one of a few tricks
        void PerchPoke()
        {
            string[] tricks = { "flip", "triple", "shake", "spin" };
            StartTrick(tricks[rng.Next(tricks.Length)]);
            Sfx.Play("boing");
            nextIdle = clock.Elapsed.TotalMilliseconds + 2500;
        }

        // a cheer or a slump, for messages in Settings
        void GuyReact(bool good) { if (guyPerch > 0.98f && hopStart < 0) StartTrick(good ? "cheer" : "slump"); }

        void UpdateGuyWindow(double now, float dt)
        {
            if (guyWin == null || guyWinFailed) return;
            // in Settings he comes along (even at full screen, where he normally lives in the header)
            float want = settingsOpen && !fullscreen ? 1f : 0f;
            if (prefs.LessMotion) guyPerch = want;
            // (moves toward 'want' and stops there: the old version slipped back from 1 every frame and climbed again,
            //  which was the endless little bounce on the spot)
            else if (want > guyPerch) guyPerch = Math.Min(1, guyPerch + dt / 0.62f);
            else if (want < guyPerch) guyPerch = Math.Max(0, guyPerch - dt / 0.55f);
            bool perching = guyPerch > 0.001f;
            if (perching) moving = true;
            bool show = (!fullscreen || perching) && !hiddenForGame && WindowState != FormWindowState.Minimized && Visible;
            float alpha = show ? Math.Min(appear, closeFade) : 0f;
            try
            {
                if (alpha < 0.01f)
                {
                    if (guyWin.Visible) guyWin.Hide();
                    lastGuyA = -1;
                    return;
                }
                if (!guyWin.Visible) guyWin.Show(this);
                float sec = (float)(now / 1000.0);
                float intro = Draw.EaseBack(Draw.Clamp01((float)(now - 150) / 750f));
                if (prefs.LessMotion) intro = 1;
                float bob = prefs.LessMotion ? 0 : (float)Math.Sin(sec * 2.2) * 2.5f;
                float dy = bob - (1 - intro) * 140;
                float dx = 0, tilt = 0, squash = 0, spin = 0, lift = 0;
                bool mirror = false;

                float homeSize; var home = GuyHomeFeet(out homeSize);
                float perchSize = 1.75f; // bigger on the panel: the panel is closer to you than the launcher behind it
                var feet = home; float size = homeSize;

                if (perching)
                {
                    // ---- the leap between home and the panel: a big arc with a flip, a squash on landing
                    float pe = Draw.EaseInOut(guyPerch);
                    var perch = new PointF(perchX, ModalR.Y + 40);
                    feet = new PointF(home.X + (perch.X - home.X) * pe, home.Y + (perch.Y - home.Y) * pe);
                    size = homeSize + (perchSize - homeSize) * pe;
                    if (guyPerch < 0.999f)
                    {
                        lift = (float)Math.Sin(guyPerch * Math.PI) * 150;
                        spin = (settingsOpen ? 1 : -1) * 360 * Draw.EaseInOut(Draw.Clamp01((guyPerch - 0.15f) / 0.7f));
                        mirror = !settingsOpen; // faces the way he flies
                        trick = null; hopStart = -1; nextIdle = now + 1800;
                    }
                    else if (!prefs.LessMotion)
                    {
                        // just landed: he shows off right away (two moves in his first seconds), so it is clear he is alive
                        if (lastGuyZ < 0.999f) { StartTrick("land"); Sfx.Play("hover"); nextIdle = now + 550; showOff = 2; }
                        // ---- sitting on the panel
                        // he looks at the mouse
                        var m = PointToClient(Cursor.Position);
                        float mx = (m.X - offX) / scale;
                        // turns only when the mouse is clearly to one side, and not more than about twice a second
                        // (with a small margin he kept flipping back and forth while the mouse was over him)
                        if (Math.Abs(mx - perchX) > 140 && (mx < perchX) != faceLeft && now - lastTurn > 900 && trick == null && hopStart < 0) { faceLeft = mx < perchX; lastTurn = now; }
                        mirror = faceLeft;

                        // now and then: wander along the edge, or a little dance
                        if (trick == null && hopStart < 0 && now > nextIdle)
                        {
                            int pick = showOff == 2 ? 0 : showOff == 1 ? 3 : rng.Next(4); // show-off: a hop, then a dance
                            if (pick <= 2)
                            {
                                // one clear hop to the other part of the edge (never a hop on the spot)
                                hopFrom = perchX;
                                float mid = PerchRange.X + PerchRange.Width / 2;
                                hopTo = perchX < mid ? mid + 20 + (float)rng.NextDouble() * (PerchRange.Right - mid - 20) : PerchRange.X + (float)rng.NextDouble() * (mid - 20 - PerchRange.X);
                                hopStart = now;
                            }
                            else StartTrick("dance");
                            if (showOff > 0) { showOff--; nextIdle = now + 900 + rng.Next(300); }
                            else nextIdle = now + 1600 + rng.Next(1200);
                        }
                        if (hopStart >= 0)
                        {
                            float f = (float)((now - hopStart) / HopMs);
                            if (f >= 1) { perchX = hopTo; hopStart = -1; StartTrick("land"); }
                            else
                            {
                                // one smooth arc: crouch a little, fly, land (then the landing squash)
                                float e = Draw.EaseInOut(f);
                                perchX = hopFrom + (hopTo - hopFrom) * e;
                                lift += (float)Math.Sin(f * Math.PI) * 60;
                                mirror = hopTo < hopFrom; if (faceLeft != mirror) { faceLeft = mirror; lastTurn = now; }
                                tilt = (hopTo > hopFrom ? 1 : -1) * 7 * (float)Math.Sin(f * Math.PI);
                            }
                            feet.X = perchX;
                        }
                        if (trick != null)
                        {
                            float tt = (float)(now - trickStart) / 1000f;
                            switch (trick)
                            {
                                case "land": // squash and wobble after the leap
                                    if (tt > 0.45f) { trick = null; break; }
                                    squash = 0.22f * (float)Math.Sin(tt / 0.45f * Math.PI) * (1 - tt / 0.45f * 0.5f);
                                    tilt = (float)Math.Sin(tt * 30) * 6 * (1 - tt / 0.45f);
                                    break;
                                case "flip": // a big backflip
                                    if (tt > 0.85f) { trick = null; break; }
                                    { float f = tt / 0.85f; lift += (float)Math.Sin(f * Math.PI) * 110; spin = (faceLeft ? 360 : -360) * Draw.EaseInOut(f); }
                                    break;
                                case "spin": // spins on the spot like a top
                                    if (tt > 0.9f) { trick = null; break; }
                                    { float f = tt / 0.9f; mirror = ((int)(f * 4) & 1) == 1 ? !faceLeft : faceLeft; squash = -0.05f * (float)Math.Sin(f * Math.PI); lift += (float)Math.Sin(f * Math.PI) * 18; }
                                    break;
                                case "triple": // three quick bounces, each higher
                                    if (tt > 1.1f) { trick = null; break; }
                                    { int n = Math.Min(2, (int)(tt / 0.3667f)); float f = (tt - n * 0.3667f) / 0.3667f; lift += (float)Math.Sin(f * Math.PI) * (25 + n * 22); squash = f < 0.12f ? 0.15f : 0; }
                                    break;
                                case "shake": // shakes his head no
                                    if (tt > 0.8f) { trick = null; break; }
                                    tilt = (float)Math.Sin(tt * 34) * 14 * (1 - tt / 0.8f);
                                    break;
                                case "dance": // sways side to side
                                    if (tt > 1.6f) { trick = null; break; }
                                    { float f = tt / 1.6f; tilt = (float)Math.Sin(tt * 9) * 11 * (float)Math.Sin(f * Math.PI); lift += Math.Abs((float)Math.Sin(tt * 9)) * 8 * (float)Math.Sin(f * Math.PI); if (tt > 0.5f && tt < 1.1f) mirror = !faceLeft; } // one turn in the middle of the dance
                                    break;
                                case "cheer": // two happy jumps
                                    if (tt > 0.8f) { trick = null; break; }
                                    { float f = (tt / 0.4f) % 1f; lift += (float)Math.Sin(f * Math.PI) * 45; tilt = (float)Math.Sin(tt * 16) * 8; }
                                    break;
                                case "slump": // droops and sighs
                                    if (tt > 1.3f) { trick = null; break; }
                                    { float f = (float)Math.Sin(Math.Min(1, tt / 1.3f) * Math.PI); squash = 0.16f * f; tilt = -12 * f; }
                                    break;
                            }
                        }
                    }
                    if (guyPerch >= 0.999f && guyJump >= 0) guyJump = -1; // the poke tricks replace the plain jump here
                }
                else if (guyJump >= 0)
                {
                    // jump: crouch, fly up with a spin of the head, land with a squash
                    float j = guyJump;
                    if (j < 0.12f) squash = 0.12f * (float)Math.Sin(j / 0.12f * Math.PI);
                    else if (j < 0.85f) { float f = (j - 0.12f) / 0.73f; dy -= (float)Math.Sin(f * Math.PI) * 70; tilt = (float)Math.Sin(f * Math.PI * 2) * 12; }
                    else squash = 0.18f * (float)Math.Sin((j - 0.85f) / 0.15f * Math.PI);
                }
                else if (now > guyNextHop && !prefs.LessMotion)
                {
                    // every so often a little hop on his own
                    guyJump = 0.0f; guyNextHop = now + 7000 + rng.Next(6000);
                }
                guyHoverWiggle += ((guyWin.Hovered ? 1f : 0f) - guyHoverWiggle) * Rate(dt, 10f);
                // pointed at: a quick wiggle at home; on the panel (where he is big and the mouse is often over him) a slow lean
                if (!prefs.LessMotion) tilt += perching ? (float)Math.Sin(sec * 3) * 4 * guyHoverWiggle : (float)Math.Sin(sec * 18) * 5 * guyHoverWiggle;

                // where his window goes: his feet land on 'feet' (launcher units), lifted by 'lift'
                var origin = PointToScreen(Point.Empty);
                // in a window he grows and shrinks with it (k: how big the launcher is drawn now, against its usual size)
                float k = fullscreen ? 1f : Math.Max(0.4f, Math.Min(1.6f, scale * rf / baseScale));
                float sx = origin.X + rf * (offX + feet.X * scale), sy = origin.Y + rf * (offY + (feet.Y - lift) * scale);
                if (!perching && !fullscreen)
                {
                    // at home: his feet stay at the same spot of the window's top-left corner, at the window's size
                    sx = origin.X + (GuyWindow.OX + GuyWindow.GuyX + guyWin.GuyW / 2) * baseScale * k;
                    sy = origin.Y + (GuyWindow.OY + GuyWindow.Ground) * baseScale * k + dy * baseScale * (k - 1);
                }
                if (!fullscreen) size = Math.Min(1.9f, size * k); // (his own window has room for about this much)
                int x = (int)Math.Round(sx - (GuyWindow.GuyX + guyWin.GuyW / 2) * baseScale);
                int y = (int)Math.Round(sy - GuyWindow.Ground * baseScale);
                var pos = new Point(x, y);
                // turning is never instant: he squeezes through a quick turn (about a tenth of a second),
                // and a turn that would last only a frame or two never shows at all (no flicker)
                float wantFace = mirror ? -1f : 1f;
                if (guyPerch < 0.999f || prefs.LessMotion) faceX = wantFace;
                else { float stepF = dt / 0.11f * 2f; faceX += Math.Max(-stepF, Math.Min(stepF, wantFace - faceX)); }
                lastGuyZ = guyPerch;
                // redraw only when something changed
                if (Math.Abs(dx - lastGuyX) < 0.02f && Math.Abs(dy - lastGuyY) < 0.02f && Math.Abs(tilt - lastGuyT) < 0.02f && Math.Abs(squash - lastGuyS) < 0.002f
                    && Math.Abs(alpha - lastGuyA) < 0.004f && pos == lastGuyPos && Math.Abs(size - lastGuyZ2) < 0.001f && faceX == lastGuyF && Math.Abs(spin - lastGuySpin) < 0.05f) return;
                lastGuyX = dx; lastGuyY = dy; lastGuyT = tilt; lastGuyS = squash; lastGuyA = alpha; lastGuyPos = pos; lastGuyZ2 = size; lastGuyF = faceX; lastGuySpin = spin;
                guyWin.Show(x, y, dx, perching ? 0 : dy, tilt, squash, alpha, size, faceX, spin);
            }
            catch (Exception ex) { guyWinFailed = true; Paths.Log(ex, "box guy window"); try { guyWin.Hide(); } catch { } DropLayers(); }
        }
        float lastGuyZ2, lastGuyF = 9, faceX = 1;

        // ---- partial redraws
        readonly List<Rectangle> dirtyRects = new List<Rectangle>();
        bool dirtyToolbar, dirtyScrollbar, dirtyToast, forceFull, headerChanged;
        double fullUntil; float lastPaintScroll = -1;
        void FullFor(double ms = 450) { fullUntil = Math.Max(fullUntil, clock.Elapsed.TotalMilliseconds + ms); }
        Rectangle ToWin(Rectangle r) { if (rf == 1f) return r; return Rectangle.FromLTRB((int)Math.Floor(r.Left * rf) - 1, (int)Math.Floor(r.Top * rf) - 1, (int)Math.Ceiling(r.Right * rf) + 1, (int)Math.Ceiling(r.Bottom * rf) + 1); }
        void ClearDirty() { dirtyRects.Clear(); dirtyToolbar = dirtyScrollbar = dirtyToast = headerChanged = tileLookChanged = false; }
        void Dirty(RectangleF r)
        {
            dirtyRects.Add(Rectangle.FromLTRB((int)Math.Floor(offX + r.Left * scale) - 2, (int)Math.Floor(offY + r.Top * scale) - 2,
                (int)Math.Ceiling(offX + r.Right * scale) + 2, (int)Math.Ceiling(offY + r.Bottom * scale) + 2));
        }
        // a tile, its glow, shadow, heart and caption
        void DirtyTile(int i)
        {
            if (t > 0.01f) { forceFull = true; return; }
            var r = TileNow(i);
            Dirty(new RectangleF(r.X - 26, Math.Max(GridClipTop - 2, r.Y - 24), r.Width + 52, r.Height + CapH + 48));
        }
        // the detail panel can sit on either side of the tile
        void DirtyInfo()
        {
            int it = infoItem >= 0 ? infoItem : infoPending;
            if (it < 0 || it >= items.Length) { forceFull = true; return; }
            var r = TileNow(it);
            Dirty(new RectangleF(r.X - 340, GridClipTop - 2, r.Width + 680, GridBottom - GridClipTop + 10));
        }

        bool moving, settingsDirty;
        readonly List<RectangleF> chipRects = new List<RectangleF>();
        // hidden games are left off their pack's page too, until "SHOW n HIDDEN" (at the top right of the list) is used
        bool showHiddenRows, overHidToggle; RectangleF hidToggleR;
        bool RowHidden(Pack p, Game g) { return prefs.HiddenGames != null && prefs.HiddenGames.Contains(FavKey(p, g)); }
        bool RowShown(Pack p, int i) { return showHiddenRows || !RowHidden(p, p.Games[i]); }
        int HiddenCount(Pack p) { int n = 0; foreach (var g in p.Games) if (RowHidden(p, g)) n++; return n; }
        // the next row on the page in that direction, skipping hidden ones (-1 above the first, the game count below the last)
        int NextRow(int from, int dir)
        {
            var p = packs[sel]; int i = from + dir;
            while (i >= 0 && i < p.Games.Length && !RowShown(p, i)) i += dir;
            return Math.Max(-1, Math.Min(p.Games.Length, i));
        }
        void ToggleHiddenRows()
        {
            showHiddenRows = !showHiddenRows; Sfx.Play("click");
            if (!showHiddenRows && selGame >= 0 && selGame < packs[sel].Games.Length && !RowShown(packs[sel], selGame)) selGame = -1;
            FullFor(400); Invalidate();
        }
        readonly float[] chipHover = new float[12];
        int overChip = -1;
        double lastIdlePaint;
        static float Rate(float dt, float speed) { return 1f - (float)Math.Exp(-speed * dt * Snap); }
        // how fast everything moves: normal is snappy, Less motion is close to instant
        static float Snap = 1.5f;

        // snappy spring: starts moving immediately and settles in about 0.15 s with a small overshoot
        void Spring(ref float x, ref float v, float target, float dt)
        {
            if (Snap > 100 || (Math.Abs(target - x) < 0.002f && Math.Abs(v) < 0.02f)) { x = target; v = 0; return; }
            const float stiffness = 700f, damping = 34f;
            float left = Math.Min(dt, 0.05f);
            while (left > 0)
            {
                float h = Math.Min(left, 1f / 240f); // small steps keep it stable on any refresh rate
                v += ((target - x) * stiffness - v * damping) * h;
                x += v * h;
                left -= h;
            }
            moving = true;
        }
        void Ease(ref float v, float target, float k, float eps)
        {
            if (Math.Abs(target - v) <= eps) { v = target; return; }
            v += (target - v) * k;
            moving = true;
        }

        // tiles appear one after another (by their place in the grid), when the launcher opens or the view changes
        float IntroP(int slot) { if (prefs.LessMotion) return 1f; return Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - introBase - Math.Min(Math.Max(slot, 0), 20) * introStep * 0.5f) / 220f); }

        // ---------- painting ----------
        // ---- the frame is drawn into a picture kept in memory that Windows can copy straight to the screen.
        // GDI+ draws into a plain memory picture several times faster than through a Windows drawing handle, which
        // is what Windows Forms' own double buffering gave it; at 1440p full screen that was about half of each frame.
        bool dibOn = !IsMono && Environment.GetEnvironmentVariable("JBPL_OLDPAINT") != "1";
        IntPtr dibDc, dibBmp, dibOld; Bitmap dibPic; int dibW, dibH; Region paintRgn;
        D2DCore card; bool lastCard; // drawing on the graphics card
        bool EnsureDib()
        {
            int w = Math.Max(1, (int)Math.Ceiling(ClientSize.Width / rf)), h = Math.Max(1, (int)Math.Ceiling(ClientSize.Height / rf));
            if (dibPic != null && dibW == w && dibH == h) return true;
            FreeBackDib();
            IntPtr sdc = Native.GetDC(IntPtr.Zero);
            try
            {
                var bi = new Native.BIH { biSize = 40, biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
                IntPtr bits; dibBmp = Native.CreateDib(sdc, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (dibBmp == IntPtr.Zero || bits == IntPtr.Zero) return false;
                dibDc = Native.CreateCompatibleDC(sdc); dibOld = Native.SelectObject(dibDc, dibBmp);
                dibPic = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
                dibW = w; dibH = h;
                forceFull = true; // a new picture starts empty: the first frame on it is a whole one
                return true;
            }
            finally { Native.ReleaseDC(IntPtr.Zero, sdc); }
        }
        void FreeBackDib()
        {
            if (dibPic != null) { dibPic.Dispose(); dibPic = null; }
            if (dibDc != IntPtr.Zero) { Native.SelectObject(dibDc, dibOld); Native.DeleteDC(dibDc); dibDc = IntPtr.Zero; }
            if (dibBmp != IntPtr.Zero) { Native.DeleteObject(dibBmp); dibBmp = IntPtr.Zero; }
            dibW = dibH = 0;
        }
        void DibFailed(Exception ex)
        {
            Paths.Log(ex, "fast drawing"); Paths.Trace("fast drawing off: " + ex.Message);
            dibOn = false; FreeBackDib();
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Opaque, false);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            long p0 = profOn ? Stopwatch.GetTimestamp() : 0;
            if (card != null && card.Ok && Opacity >= 0.999 && !controlsShown && clock.Elapsed.TotalMilliseconds > gdiUntil)
            {
                if (PaintOnCard(e.ClipRectangle)) { if (profOn) { profPaint += (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency; profPaints++; } return; }
            }
            else if (lastCard) { lastCard = false; forceFull = true; } // the old way draws everything once after the card
            if (dibOn)
            {
                try
                {
                    if (!EnsureDib()) throw new Exception("no memory picture");
                    var wc = e.ClipRectangle; // window pixels; the frame may be drawn smaller (rf)
                    var cl0 = rf == 1f ? wc : Rectangle.FromLTRB((int)Math.Floor(wc.Left / rf) - 1, (int)Math.Floor(wc.Top / rf) - 1, (int)Math.Ceiling(wc.Right / rf) + 1, (int)Math.Ceiling(wc.Bottom / rf) + 1);
                    var clip = Rectangle.Intersect(cl0, new Rectangle(0, 0, dibW, dibH));
                    if (forceFull) clip = new Rectangle(0, 0, dibW, dibH);
                    if (rf != 1f && paintRgn != null) { paintRgn.Dispose(); paintRgn = null; } // (the exact spots are in window pixels)
                    if (clip.Width <= 0 || clip.Height <= 0) return;
                    using (var bg = Gfx.Open(dibPic))
                    {
                        if (paintRgn != null && !forceFull) { bg.SetClip(paintRgn, CombineMode.Replace); bg.SetClip(clip, CombineMode.Intersect); } else bg.SetClip(clip);
                        if (paintRgn != null) { paintRgn.Dispose(); paintRgn = null; }
                        try { PaintCore(bg, clip); }
                        catch (Exception ex2)
                        {
                            Paths.Log(ex2, "paint");
                            if (!lite) { lite = true; DropLayers(); }
                            try { bg.ResetTransform(); bg.Clear(C.Bg); } catch { }
                        }
                    }
                    Native.GdiFlush();
                    // to the screen: the processor's picture is copied in (with a graphics card everything is drawn there instead)
                    {
                        IntPtr hdc = e.Graphics.GetHdc();
                        try
                        {
                            if (rf == 1f) Native.BitBlt(hdc, clip.X, clip.Y, clip.Width, clip.Height, dibDc, clip.X, clip.Y, 0x00CC0020); // SRCCOPY
                            else
                            {
                                Native.SetStretchBltMode(hdc, 4); // HALFTONE: smooth stretching
                                Native.StretchBlt(hdc, (int)(clip.X * rf), (int)(clip.Y * rf), (int)Math.Ceiling(clip.Width * rf), (int)Math.Ceiling(clip.Height * rf), dibDc, clip.X, clip.Y, clip.Width, clip.Height, 0x00CC0020);
                            }
                        }
                        finally { e.Graphics.ReleaseHdc(hdc); }
                    }
                    if (profOn) { profPaint += (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency; profPaints++; }
                    return;
                }
                catch (Exception ex) { DibFailed(ex); return; }
            }
            try { PaintCore(e.Graphics, e.ClipRectangle); if (profOn) { profPaint += (Stopwatch.GetTimestamp() - p0) * 1000.0 / Stopwatch.Frequency; profPaints++; } }
            catch (Exception ex)
            {
                Paths.Log(ex, "paint");
                if (!lite) { lite = true; DropLayers(); } // fall back to the simplest drawing
                try { e.Graphics.ResetTransform(); e.Graphics.Clear(C.Bg); } catch { }
            }
        }

        bool firstPaintLogged;
        // hardware acceleration on or off (Settings remembers it, Ctrl+Shift+G is for this run only)
        bool noGpu; // no graphics card could be used here
        void SwitchCard(bool on, bool remember)
        {
            string msg;
            if (!on) { if (card != null) { card.Dispose(); card = null; } lastCard = false; msg = "Hardware acceleration off: the processor draws"; }
            else
            {
                if (card == null)
                {
                    card = new D2DCore(Handle);
                    if (card.Ok) card.Prepare(ClientSize.Width, ClientSize.Height);
                    if (!card.Ok) { card.Dispose(); card = null; noGpu = true; msg = "No graphics card found: the processor keeps drawing"; on = false; remember = false; }
                    else msg = "Hardware acceleration on: the graphics card draws";
                }
                else msg = "Hardware acceleration on: the graphics card draws";
            }
            if (remember) { prefs.NoCard = !on; prefs.Save(); }
            if (settingsOpen) Msg(msg + ".", card != null); else ShowToast(msg + " (Ctrl+Shift+G to switch)");
            Paths.Trace(card != null ? "hardware acceleration on" : "hardware acceleration off");
            forceFull = true; FullFor(300); settingsDirty = true; panelSnapStale = true; Invalidate();
        }

        // one frame drawn by the graphics card; false: the card gave up, the old way takes over
        int cardErrors;
        bool PaintOnCard(Rectangle clip)
        {
            if (card.InFrame) return true; // a frame is already being drawn (asked again from inside it)
            bool fresh;
            if (!card.Begin(ClientSize.Width, ClientSize.Height, out fresh)) { Paths.Trace("Direct2D drawing off: " + card.Why); card.Dispose(); card = null; forceFull = true; return false; }
            var full = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            if (fresh || !lastCard || forceFull) clip = full; // what is on the card's screen is old: all of it is drawn
            clip = Rectangle.Intersect(clip, full);
            if (paintRgn != null) { paintRgn.Dispose(); paintRgn = null; }
            var g = new Gfx(card);
            g.SetClip(clip); g.BaseDepth = 1;
            try { PaintCore(g, clip); }
            catch (Exception ex)
            {
                Paths.Log(ex, "card paint");
                if (++cardErrors > 3) { g.PopTo(0); bool l0; card.End(out l0); Paths.Trace("Direct2D drawing off after errors"); card.Dispose(); card = null; forceFull = true; Invalidate(); return false; }
            }
            g.PopTo(0);
            bool lost;
            if (!card.End(out lost)) { Paths.Trace("Direct2D drawing off: " + card.Why); card.Dispose(); card = null; forceFull = true; Invalidate(); return false; }
            if (lost) { forceFull = true; Invalidate(); }
            lastCard = true;
            return true;
        }

        void PaintCore(Gfx g0, Rectangle clipRect)
        {
            if (inSizeMove && sizeSnap != null)
            {
                // mid-drag: the last picture as it is, and the launcher color around it (never black)
                var sg = g0; sg.ResetTransform();
                sg.CompositingMode = CompositingMode.SourceCopy;
                sg.DrawImageUnscaled(sizeSnap, 0, 0);
                using (var b = new SolidBrush(C.Bg))
                {
                    if (ClientSize.Width > sizeSnap.Width) sg.FillRectangle(b, sizeSnap.Width, 0, ClientSize.Width - sizeSnap.Width, ClientSize.Height);
                    if (ClientSize.Height > sizeSnap.Height) sg.FillRectangle(b, 0, sizeSnap.Height, ClientSize.Width, ClientSize.Height - sizeSnap.Height);
                }
                sg.CompositingMode = CompositingMode.SourceOver;
                return;
            }
            // a tile picture made last frame may have been drawn only inside a small dirty spot (like a confetti piece),
            // leaving bits of the new picture over the old one: redraw everything once so every tile matches
            if (buildsThisFrame > 0) { FullFor(120); Invalidate(); }
            buildsThisFrame = 0;
            if (buildsPending) { buildsPending = false; FullFor(120); } // keep drawing until every tile has its new picture
            if (!firstPaintLogged) { firstPaintLogged = true; Paths.Trace("first frame drawn"); }
            var g = g0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighSpeed;

            if (settingsAnim > 0f && g.OnCard)
            {
                // Settings on the graphics card: the launcher itself is drawn under the panel (about a millisecond),
                // so opening Settings no longer stops to make a full screen still picture first
                ApplyView(g);
                RenderScene(g);
                g.ResetTransform(); ApplyView(g);
                DrawSettings(g);
                DrawQuitAsk(g);
                return;
            }
            if (settingsAnim > 0f && bgSharp == null) TakeSnapshot(); // the processor draws Settings: a still picture underneath, made once
            if (settingsAnim > 0f && bgSharp != null)
            {
                // Settings: a still picture of the launcher sits underneath and only a dark layer fades over it.
                // (The old way redrew the whole live launcher and blended a full screen blurred picture on
                // every frame of the fade, three full screen passes, which is what made it lag at full screen.)
                g.ResetTransform();
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                if (!IsMono) g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(bgSharp, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.InterpolationMode = InterpolationMode.Bilinear;
                ApplyView(g);
                DrawSettings(g);
                DrawQuitAsk(g); // a question asked from Settings (like removing a pack) sits on top
                return;
            }

            ApplyView(g);
            var sw = Stopwatch.StartNew();
            RenderScene(g);
            WatchFrameTime(sw.Elapsed.TotalMilliseconds, clipRect);
            PerfFrame(sw.Elapsed.TotalMilliseconds, clipRect.Width >= ClientSize.Width * 0.9f && clipRect.Height >= ClientSize.Height * 0.9f);
        }

        // ---- automatic "lite" mode for slow PCs: if full frames are too slow, drop the costly effects
        bool autoLite = Environment.GetEnvironmentVariable("JBPL_LITE") == "1";
        bool lite { get { return autoLite || (prefs != null && prefs.LessMotion); } set { autoLite = value; } }
        int slowFrames, fastFrames; double heavyAt = -1e9;
        void WatchFrameTime(double ms, Rectangle clip)
        {
            if (lite) return;
            bool full = clip.Width >= ClientSize.Width * 0.9f && clip.Height >= ClientSize.Height * 0.9f;
            if (!full || SinceShown < 1500) return; // ignore partial repaints and the first frames
            // frames that make tile pictures, or right after switching views or full screen, are slow on purpose:
            // they must not push the launcher into the plain mode for good
            if (buildsThisFrame > 0 || buildsPending || clock.Elapsed.TotalMilliseconds - heavyAt < 1500) return;
            if (ms > 28) slowFrames++; else fastFrames++;
            if (slowFrames >= 45 && slowFrames > fastFrames) GoLite("drawing too slow");
            if (fastFrames > 600) { fastFrames = 0; slowFrames = 0; }
        }

        // the whole frame (animations, drawing and copying to the screen), not only the drawing: on a weak laptop
        // (a Celeron, say) the copying and the rest can be the slow part. Under about 30 frames a second most of
        // the time, the costly decoration goes (confetti, twinkles, chasing bulbs, backdrop detail) so movement stays smooth.
        int wholeSlow, wholeFast;
        void WatchWholeFrame(double ms)
        {
            if (lite || SinceShown < 2500 || settingsAnim > 0f) return;
            if (buildsThisFrame > 0 || buildsPending || clock.Elapsed.TotalMilliseconds - heavyAt < 1500) return;
            if (ms > 30) wholeSlow++; else if (ms > 8) wholeFast++; // tiny frames (a blinking spot) say nothing about speed
            if (wholeSlow >= 60 && wholeSlow > wholeFast) GoLite("whole frames " + frameMsAvg.ToString("0") + " ms");
            if (wholeSlow + wholeFast > 500) { wholeSlow = wholeFast = 0; }
        }
        void GoLite(string why)
        {
            if (lite) return;
            lite = true; DropLayers(); toolCacheKey = null; FullFor(300);
            Paths.Trace("plain mode: " + why);
            ShowToast("Lighter effects on, so this PC stays smooth");
        }

        void DropLayers()
        {
            if (bgLayer != null) { bgLayer.Dispose(); bgLayer = null; }
            if (headerBg != null) { headerBg.Dispose(); headerBg = null; }
            if (headerStripes != null) { headerStripes.Dispose(); headerStripes = null; }
            if (guySmall != null) { guySmall.Dispose(); guySmall = null; }
            if (titleLayer != null) { titleLayer.Dispose(); titleLayer = null; }
            if (guyGlow != null) { guyGlow.Dispose(); guyGlow = null; }
            if (bulbYellow != null) { foreach (var bb in bulbYellow.Concat(bulbCream)) bb.Dispose(); bulbYellow = bulbCream = null; }
        }

        Bitmap bgLayer;
        void RenderScene(Gfx g)
        {
            if (profOn) { if (!profSw.IsRunning) profSw.Start(); profLast = profSw.Elapsed.TotalMilliseconds; }
            if (g.OnCard)
            {
                // on the card the background is simply drawn (a full window picture copied every frame cost more)
                g.Clear(C.Bg);
                if (!lite) DrawBackdrop(g);
            }
            else if (bgLayer == null)
            {
                // covers the whole window (in fullscreen, also the space beside the launcher)
                bgLayer = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height), PixelFormat.Format32bppPArgb);
                using (var bg = Gfx.Open(bgLayer))
                {
                    bg.Clear(C.Bg);
                    bg.SmoothingMode = SmoothingMode.AntiAlias;
                    bg.TranslateTransform(offX, offY);
                    bg.ScaleTransform(scale, scale);
                    if (!lite) DrawBackdrop(bg);
                }
            }
            if (!g.OnCard)
            {
                var st = g.Save();
                g.ResetTransform();
                var im = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                // the background covers everything, so it is copied straight in instead of blended
                // (much faster at full screen); Mono's drawing library mishandles this, so only on Windows
                if (!IsMono) g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(bgLayer, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.InterpolationMode = im;
                g.Restore(st);
            }
            DrawConfetti(g);
            DrawTwinkles(g);
            Prof(0);
            float te = Draw.EaseInOut(t);
            if (t < 1f) { DrawGrid(g, te); Prof(1); DrawToolbar(g); DrawInfoPanel(g); DrawCatPanel(g); Prof(2); }
            if (t > 0f)
            {
                if (Math.Abs(packSlide) > 0.004f)
                {
                    // the new pack slides in from the side it came from (solid, no see-through: cheap)
                    var st0 = g.Save();
                    g.TranslateTransform(packSlide * 90, 0);
                    DrawDetail(g, te);
                    g.Restore(st0);
                }
                else DrawDetail(g, te);
                DrawPackFlip(g, te);
            }
            DrawFooter(g);
            DrawToast(g);
            // the header is drawn only when this frame's update area reaches it (frames where only the tiles move skip it)
            if (g.IsVisible(new RectangleF(-ExtX, -2, W + 2 * ExtX, HeaderH + 14))) DrawHeader(g);
            Prof(3);
            DrawUiFocus(g);
            DrawDetailFocus(g);
            DrawParticles(g);
            DrawOsk(g);
            DrawVote(g);
            DrawHelp(g);
            DrawQuitAsk(g);
        }

        // "Leave the launcher?" box, opened by B on the main screen of a controller
        // ---- on-screen keyboard for searching with a controller (QWERTY, like Xbox and Steam)
        bool oskOpen, oskTop; int oskSel; double oskAt;
        TextBox oskTarget; // null: the search box
        // a real keyboard's shape: the letter rows are staggered, backspace ends the bottom letter row,
        // and the space bar is in the middle of the last row. Letters and numbers only.
        static readonly string[] OskRows = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
        static readonly float[] OskRowOffset = { 0, 0, 0.5f, 1f }; // in keys
        const float OskKey = 44, OskGap = 7, OskKH = 34;
        const int OskBack = 36, OskClear = 37, OskSpace = 38, OskDone = 39;
        RectangleF OskR { get { float w = 10 * OskKey + 9 * OskGap + 36; float h = 26 + 5 * (OskKH + OskGap) + 30; return new RectangleF(W / 2f - w / 2, oskTop ? HeaderH - 30 : H - 44 - h - 4, w, h); } }
        static int OskCount { get { return 40; } }
        RectangleF OskKeyR(int i)
        {
            var p = OskR; float x0 = p.X + 18, y0 = p.Y + 18, u = OskKey + OskGap;
            Func<float, int, float, RectangleF> at = (col, row, wide) => new RectangleF(x0 + col * u, y0 + row * (OskKH + OskGap), wide * u - OskGap, OskKH);
            int start = 0;
            for (int r = 0; r < 4; r++)
            {
                if (i < start + OskRows[r].Length) return at(OskRowOffset[r] + (i - start), r, 1);
                start += OskRows[r].Length;
            }
            switch (i)
            {
                case OskBack: return at(8f, 3, 1.5f);
                case OskClear: return at(0, 4, 2);
                case OskSpace: return at(2, 4, 6);
                default: return at(8, 4, 2);
            }
        }
        string OskLabel(int i)
        {
            int start = 0;
            for (int r = 0; r < 4; r++) { if (i < start + OskRows[r].Length) return OskRows[r][i - start].ToString(); start += OskRows[r].Length; }
            switch (i)
            {
                case OskBack: return "BKSP";
                case OskClear: return oskTarget != null && oskTarget.Multiline ? "NEW LINE" : "CLEAR";
                case OskSpace: return "SPACE";
                default: return "DONE";
            }
        }
        string OskText { get { return oskTarget == null ? query : oskTarget.Text; } }
        void OskSet(string v)
        {
            if (oskTarget == null) SetQuery(v);
            else { oskTarget.Text = v; oskTarget.SelectionStart = v.Length; settingsDirty = true; }
        }

        void OpenOsk() { OpenOsk(null); }
        void OpenOsk(TextBox target)
        {
            oskTarget = target; oskOpen = true; oskSel = 11; oskAt = clock.Elapsed.TotalMilliseconds;
            if (target == null) { searchFocused = true; uiFocus = null; focusTile = -1; oskTop = false; }
            else
            {
                // keep the box being typed in visible: the keyboard goes to the other half of the screen
                var fr = target == tbName ? FName : target == tbSteam ? FSteam : target == tbDesc ? FDesc : FGames;
                oskTop = fr.Y + fr.Height / 2 > H / 2;
            }
            Sfx.Play("open"); FullFor(400); settingsDirty = true;
            UpdateSettingsControls();
        }
        void CloseOsk(bool toResults)
        {
            oskOpen = false; FullFor(300); Sfx.Play("back"); settingsDirty = true;
            if (oskTarget != null) { oskTarget = null; UpdateSettingsControls(); return; }
            searchFocused = false;
            if (toResults && query.Length > 0 && visible.Count > 0) { focusTile = visible[0]; ScrollToSlot(0); } // straight onto the first result
        }
        void OskPress(int i)
        {
            string l = OskLabel(i), cur = OskText;
            if (l == "SPACE") OskSet(cur + " ");
            else if (l == "BKSP") { if (cur.Length > 0) OskSet(cur.Substring(0, cur.Length - 1)); }
            else if (l == "CLEAR") OskSet("");
            else if (l == "NEW LINE") OskSet(cur + "\r\n");
            else if (l == "DONE") { CloseOsk(true); return; }
            else
            {
                // search: lower case. Pack details: a capital at the start of each word (links stay lower case)
                bool cap = oskTarget != null && oskTarget != tbSteam && (cur.Length == 0 || cur.EndsWith(" ") || cur.EndsWith("\n"));
                OskSet(cur + (cap ? l : l.ToLowerInvariant()));
            }
            Sfx.Play("tick");
        }
        bool OskKeyNav(Keys k)
        {
            var cur = OskKeyR(oskSel); float cx = cur.X + cur.Width / 2;
            int best = oskSel;
            if (k == Keys.Left || k == Keys.Right)
            {
                // along the row, wrapping round
                var row = Enumerable.Range(0, OskCount).Where(i => Math.Abs(OskKeyR(i).Y - cur.Y) < 1).ToList();
                int at = row.IndexOf(oskSel);
                best = row[(at + (k == Keys.Right ? 1 : row.Count - 1)) % row.Count];
            }
            else
            {
                float ty = cur.Y + (k == Keys.Down ? 1 : -1) * (OskKH + OskGap);
                float bd = float.MaxValue;
                for (int i = 0; i < OskCount; i++)
                {
                    var r = OskKeyR(i); if (Math.Abs(r.Y - ty) > 1) continue;
                    float d = Math.Abs(r.X + r.Width / 2 - cx); if (d < bd) { bd = d; best = i; }
                }
            }
            if (best != oskSel) { oskSel = best; Sfx.Play("hover"); }
            return true;
        }
        void DrawOsk(Gfx g)
        {
            if (!oskOpen || (oskTarget != null && !settingsOpen)) return;
            double now = clock.Elapsed.TotalMilliseconds;
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - oskAt) / (prefs.LessMotion ? 1f : 120f)));
            var p = OskR; p.Y += (1 - a) * 30;
            float dy = p.Y - OskR.Y;
            using (var sp = Draw.RR(new RectangleF(p.X, p.Y + 8, p.Width, p.Height), 20)) using (var sb = new SolidBrush(Color.FromArgb((int)(110 * a), 0, 0, 0))) g.FillPath(sb, sp);
            using (var path = Draw.RR(p, 20))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(29, 16, 56), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawPath(pen, path);
            }
            float pulse = 0.7f + 0.3f * (float)Math.Sin(now / 1000.0 * 6);
            for (int i = 0; i < OskCount; i++)
            {
                var r = OskKeyR(i); r.Y += dy;
                bool on = i == oskSel;
                string l = OskLabel(i);
                var fill = on ? C.Yellow : Color.FromArgb(52, 38, 94);
                using (var kp = Draw.RR(r, 10))
                {
                    using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, kp);
                    if (on) { var fr = r; fr.Inflate(3, 3); using (var fp = Draw.RR(fr, 12)) using (var pen = new Pen(C.A(Cream, a * pulse), 2f)) g.DrawPath(pen, fp); }
                }
                if (l == "BKSP")
                {
                    // backspace: an arrow-shaped key outline with an x
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                    var col = C.A(on ? C.Ink : Color.White, a);
                    using (var pen = new Pen(col, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawPolygon(pen, new[] { new PointF(cx - 13, cy), new PointF(cx - 6, cy - 7), new PointF(cx + 12, cy - 7), new PointF(cx + 12, cy + 7), new PointF(cx - 6, cy + 7) });
                        g.DrawLine(pen, cx - 1, cy - 3, cx + 5, cy + 3); g.DrawLine(pen, cx + 5, cy - 3, cx - 1, cy + 3);
                    }
                }
                else Draw.Center(g, l.Length <= 2 ? fChip : fBadge, l, C.A(on ? C.Ink : Color.White, a), new RectangleF(r.X, r.Y + 1, r.Width, r.Height));
            }
            // what the buttons do
            var hints = new[] { new[] { "A", "Type" }, new[] { "X", "Backspace" }, new[] { "Y", "Clear" }, new[] { "B", "Done" } };
            float tw = 0; foreach (var h in hints) tw += 20 + 5 + Draw.W(g, fCaption2, h[1]) + 16; tw -= 16;
            float hx = p.X + p.Width / 2 - tw / 2, hy = p.Bottom - 26;
            foreach (var h in hints)
            {
                DrawPadMark(g, h[0], new RectangleF(hx, hy, 18, 18), a);
                Draw.Txt(g, fCaption2, h[1], C.A(C.Soft, a), hx + 23, hy + 1);
                hx += 20 + 5 + Draw.W(g, fCaption2, h[1]) + 16;
            }
            FullFor(100);
        }

        // Leaving for real. The box guy jumps out of the monitor at you as a goodbye (Windows only).
        bool jumping;
        new void Leave(bool fromDialog)
        {
            if (closing) return;
            closing = true;
            if (IsMono || prefs.NoGoodbyeJump) return;
            try
            {
                PointF startC; float startH;
                if (fromDialog)
                {
                    // where he just ducked: the top middle of the Pack It Up card
                    startC = new PointF(QuitBox.X + QuitBox.Width / 2, QuitBox.Y); startH = 176 * guy.Height / (float)guy.Width;
                }
                else { startC = new PointF(16 + 50, 46); startH = HeaderH; }
                var sp = PointToScreen(new Point((int)((startC.X * scale + offX) * rf), (int)((startC.Y * scale + offY) * rf)));
                var j = new GuyJump(guy, sp, startH * scale * rf, Screen.FromControl(this).Bounds);
                j.Done = () => { try { Application.Exit(); } catch { } };
                jumping = true;
                j.Begin();
            }
            catch (Exception ex) { jumping = false; Paths.Log(ex, "goodbye jump"); }
        }

        // "Pack it up?": the box guy peeks over the card, and ducks into it when you leave
        // ---- "Did the room like it?" after a game: a small card that goes away on its own
        bool voteAsk; string voteKey, voteName; int voteOver = -1, voteChosen = -1; double voteAt, voteDoneAt;
        // small and quiet: a corner card, mouse only (no key or button can answer it by accident), gone in 6 seconds
        const double VoteShowMs = 6000; double votePaused;
        static RectangleF VoteBox { get { return new RectangleF(W - 26 - 320, H - 128, 320, 84); } }
        static RectangleF VoteBtn(int i) { var b = VoteBox; float[] w = { 84, 56, 124 }; float x = b.X + 14; for (int k = 0; k < i; k++) x += w[k] + 8; return new RectangleF(x, b.Y + 44, w[i], 26); }
        static RectangleF VoteClose { get { var b = VoteBox; return new RectangleF(b.Right - 26, b.Y + 8, 18, 18); } }
        static readonly string[] VoteLabels = { "LOVED IT", "OK", "SKIP NEXT TIME" };
        void AskVote(string key, string name, int mins)
        {
            voteAsk = true; voteKey = key; voteName = name; voteOver = -1; voteChosen = -1;
            voteAt = clock.Elapsed.TotalMilliseconds + 900; // after the launcher has come back
            FullFor(1500);
        }
        void AnswerVote(int choice)
        {
            if (!voteAsk || voteChosen >= 0) return;
            voteChosen = choice; voteDoneAt = clock.Elapsed.TotalMilliseconds;
            if (choice != 1)
            {
                if (prefs.Votes == null) prefs.Votes = new Dictionary<string, int>();
                int v; prefs.Votes.TryGetValue(voteKey, out v); prefs.Votes[voteKey] = Math.Max(-5, Math.Min(5, v + (choice == 0 ? 1 : -1)));
                prefs.Save();
                if (sortMode == 2) UpdateFilter();
            }
            Sfx.Play(choice == 0 ? "favon" : "click");
            FullFor(700);
        }
        bool VoteVisible { get { return voteAsk && clock.Elapsed.TotalMilliseconds >= voteAt; } }
        void DrawVote(Gfx g)
        {
            if (!voteAsk) return;
            double now = clock.Elapsed.TotalMilliseconds;
            if (now < voteAt) { FullFor(100); return; }
            if (voteOver >= 0 && voteChosen < 0) { voteAt += now - (votePaused > 0 ? votePaused : now); votePaused = now; } else votePaused = 0; // waits while you point at it
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - voteAt) / 220f));
            if (voteChosen >= 0) a *= 1 - Draw.Clamp01((float)(now - voteDoneAt - 350) / 220f);
            else if (now - voteAt > VoteShowMs) a *= 1 - Draw.Clamp01((float)(now - voteAt - VoteShowMs) / 300f);
            if (a <= 0.001f && (voteChosen >= 0 || now - voteAt > VoteShowMs)) { voteAsk = false; FullFor(200); return; }
            var box = VoteBox; float dy = (1 - a) * 12; box.Y += dy;
            using (var path = Draw.RR(box, 14))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(240, 34, 19, 56), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(Color.FromArgb(90, 255, 255, 255), a), 1.2f)) g.DrawPath(pen, path);
            }
            string q = voteChosen == 0 ? "Noted: more of " + voteName : voteChosen == 2 ? "Noted: less of " + voteName : voteChosen == 1 ? "Thanks" : "Did the room like " + voteName + "?";
            Draw.Txt(g, fChip, Draw.FitText(g, fChip, q, box.Width - 50), C.A(Color.White, a), box.X + 14, box.Y + 12);
            // close
            var cr = VoteClose; cr.Y += dy;
            using (var pen = new Pen(C.A(voteOver == 3 ? Color.White : C.Muted, a), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            { float x0 = cr.X + 9, y0 = cr.Y + 9; g.DrawLine(pen, x0 - 4, y0 - 4, x0 + 4, y0 + 4); g.DrawLine(pen, x0 + 4, y0 - 4, x0 - 4, y0 + 4); }
            for (int i = 0; i < 3; i++)
            {
                var r = VoteBtn(i); r.Y += dy;
                bool on = voteChosen == i, hov = voteOver == i && voteChosen < 0;
                var fill = on ? C.Yellow : hov ? Color.FromArgb(82, 72, 120) : Color.FromArgb(56, 48, 86);
                using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(fill, a * (voteChosen >= 0 && !on ? 0.5f : 1f)))) g.FillPath(b, p);
                Draw.Center(g, fBadge, VoteLabels[i], C.A(on ? C.Ink : C.Soft, a), r);
            }
            if (voteChosen < 0)
            {
                float left = 1 - Draw.Clamp01((float)((now - voteAt) / VoteShowMs));
                using (var b = new SolidBrush(C.A(Color.FromArgb(120, 255, 255, 255), a * 0.5f))) g.FillRectangle(b, box.X + 14, box.Bottom - 8, (box.Width - 28) * left, 1.5f);
            }
            Dirty(Draw.Grow(VoteBox, 1.15f)); FullFor(100);
        }
        // mouse only; true when the card took the click
        bool VoteClick(PointF pt)
        {
            if (!VoteVisible || voteChosen >= 0) return false;
            if (VoteClose.Contains(pt)) { voteChosen = 1; voteDoneAt = clock.Elapsed.TotalMilliseconds - 350; FullFor(400); return true; }
            for (int i = 0; i < 3; i++) if (VoteBtn(i).Contains(pt)) { AnswerVote(i); return true; }
            return VoteBox.Contains(pt);
        }
        void VoteHover(PointF pt)
        {
            int o = -1;
            if (VoteVisible && voteChosen < 0) { if (VoteClose.Contains(pt)) o = 3; else for (int i = 0; i < 3; i++) if (VoteBtn(i).Contains(pt)) o = i; if (o < 0 && VoteBox.Contains(pt)) o = 9; }
            if (o != voteOver) { voteOver = o; FullFor(150); }
        }

        // ---- shortcuts overlay (F1 or ?)
        bool helpOpen; double helpAt;
        RectangleF helpLinkR; bool helpLinkHover; const string DevUrl = "https://github.com/yunvalenzuela";
        bool footHover; RectangleF footR; // the hint line at the bottom: points to the shortcuts list
        void ToggleHelp() { helpOpen = !helpOpen; if (helpOpen) { hoverTile = -1; infoItem = -1; infoPending = -1; overTool = null; } helpAt = clock.Elapsed.TotalMilliseconds; Sfx.Play(helpOpen ? "swoosh" : "click"); FullFor(400); }
        void DrawHelp(Gfx g)
        {
            if (!helpOpen) return;
            float a = Draw.EaseOut(Draw.Clamp01((float)(clock.Elapsed.TotalMilliseconds - helpAt) / 160f));
            using (var b = new SolidBrush(C.A(Color.FromArgb(10, 6, 22), 0.72f * a))) { float ey = offY / scale; g.FillRectangle(b, -offX / scale - 2, -ey - 2, W + offX / scale * 2 + 4, H + ey * 2 + 4); }
            var box = new RectangleF((W - 700) / 2f, Math.Max(16, (H - 532) / 2f), 700, 532); box.Y += (1 - a) * 16; // centered in the window (it used to stay below the header)
            using (var path = Draw.RR(box, 22))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(34, 19, 56), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fDetailTitle, "CONTROLS", C.A(Color.White, a), new RectangleF(box.X, box.Y + 18, box.Width, 40));
            // one row per action: what it does, then its key, then its controller button
            var rows = new[] {
                new[] { "Open or play", "Enter", "A" },
                new[] { "Back", "Esc", "B" },
                new[] { "Favorite", "Click the heart", "X" },
                new[] { "Surprise me", "Ctrl + R", "Y" },
                new[] { "Packs or games", "Tab", "LT|RT" },
                new[] { "Next or previous pack", "Page Up / Down", "LB|RB" },
                new[] { "Search", "Type", "LS|RS" },
                new[] { "Bigger or smaller tiles", "Ctrl + / -", "LB|RS" },
                new[] { "Edit a pack or game", "Right-click", "SEL:hold" },
                new[] { "Settings", "Ctrl + ,", "SEL" },
                new[] { "Full screen", "F11", "START" },
                new[] { "This list", "F1", "START:hold" } };
            float c0 = box.X + 40, c1 = box.X + 300, c2 = box.X + 500, y0 = box.Y + 70, rh = 25;
            Draw.Txt(g, fLabel, "ACTION", C.A(C.Yellow, a), c0, y0);
            Draw.Txt(g, fLabel, "KEYBOARD", C.A(C.Yellow, a), c1, y0);
            Draw.Txt(g, fLabel, PadPS ? "PLAYSTATION" : "CONTROLLER", C.A(C.Yellow, a), c2, y0);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = y0 + 24 + i * rh;
                if (i % 2 == 0) using (var b = new SolidBrush(C.A(Color.FromArgb(18, 255, 255, 255), a))) g.FillRectangle(b, box.X + 24, y - 2, box.Width - 48, rh);
                Draw.Txt(g, fSmall, rows[i][0], C.A(C.Text, a), c0, y + 1);
                string k = rows[i][1];
                if (k == "Type" || k == "Click the heart") Draw.Txt(g, fSmall, k, C.A(C.Soft, a), c1, y + 1);
                else
                {
                    float kw = Draw.W(g, fBadge, k) + 16;
                    var kr = new RectangleF(c1, y, kw, 20);
                    using (var p = Draw.RR(kr, 6))
                    {
                        using (var b = new SolidBrush(C.A(Color.FromArgb(62, 54, 92), a))) g.FillPath(b, p);
                        using (var pen = new Pen(C.A(Color.FromArgb(120, 110, 160), a), 1f)) g.DrawPath(pen, p);
                    }
                    Draw.Center(g, fBadge, k, C.A(Color.White, a), kr);
                }
                string m = rows[i][2]; if (m.Length == 0) { Draw.Txt(g, fSmall, "\u2014", C.A(C.Muted, a), c2, y + 1); continue; }
                bool hold = m.EndsWith(":hold"); if (hold) m = m.Substring(0, m.Length - 5);
                float x = c2;
                foreach (var mk in m.Split('|'))
                {
                    if (mk == "START")
                    {
                        string st = PadPS ? "OPTIONS" : "MENU";
                        var sr = new RectangleF(x, y, Draw.W(g, fBadge, st) + 14, 20);
                        using (var p = Draw.RR(sr, 10)) using (var b = new SolidBrush(C.A(Color.FromArgb(70, 62, 104), a))) g.FillPath(b, p);
                        Draw.Center(g, fBadge, st, C.A(Color.White, a), sr); x += sr.Width + 4; continue;
                    }
                    float mw = mk.Length == 1 ? 20 : 30;
                    DrawPadMark(g, mk, new RectangleF(x, y, mw, 20), a); x += mw + 4;
                }
                Draw.Txt(g, fCaption2, hold ? "hold" : (m == "SEL" ? "tap" : m.StartsWith("LS") ? "click" : m == "LB|RS" ? "hold, up or down" : ""), C.A(C.Muted, a), x + 4, y + 3);
            }
            {
                // a thin line, then three centered lines with even spacing: the build, the credit, the games' owner
                float lineY = box.Bottom - 116;
                using (var pen = new Pen(C.A(Color.FromArgb(70, 255, 255, 255), a), 1f)) g.DrawLine(pen, box.X + 160, lineY, box.Right - 160, lineY);
                var ver = Assembly.GetExecutingAssembly().GetName().Version;
                // every line is placed the same way (by its top edge) and 22 apart, so the gaps are even
                Action<string, Color, float> line = (txt, col, y) => Draw.Txt(g, fCaption2, txt, col, box.X + (box.Width - Draw.W(g, fCaption2, txt)) / 2, y);
                line("Boxguy Launcher for Jackbox   v" + ver.Major + "." + ver.Minor + "." + ver.Build, C.A(C.Muted, a), lineY + 14);
                const string by = "Launcher developed and designed by ", gh = "Yun Valenzuela"; // the name opens the GitHub page
                float bw = Draw.W(g, fCaption2, by), gw = Draw.W(g, fCaption2, gh), aw = 12, cx0 = box.X + (box.Width - bw - gw - aw) / 2, cy0 = lineY + 36;
                Draw.Txt(g, fCaption2, by, C.A(C.Soft, a), cx0, cy0);
                var lc = C.A(helpLinkHover ? Color.White : C.Yellow, a);
                Draw.Txt(g, fCaption2, gh, lc, cx0 + bw, cy0);
                {
                    // a small drawn arrow (the font's own arrow sign came out tiny and blurry)
                    float ax = cx0 + bw + gw + 5, ay = cy0 + 4;
                    using (var pen = new Pen(lc, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    { g.DrawLine(pen, ax, ay + 7, ax + 7, ay); g.DrawLine(pen, ax + 2.5f, ay, ax + 7, ay); g.DrawLine(pen, ax + 7, ay, ax + 7, ay + 4.5f); }
                }
                helpLinkR = new RectangleF(cx0 + bw - 4, cy0 - 3, gw + aw + 8, 22);
                if (helpLinkHover) using (var pen = new Pen(lc, 1f)) g.DrawLine(pen, cx0 + bw, cy0 + 16, cx0 + bw + gw, cy0 + 16);
                line("All games are by Jackbox Games, Inc.", C.A(C.Muted, a), lineY + 58);
                line("Press any key to close", C.A(Color.FromArgb(120, C.Muted), a), lineY + 88);
            }
            FullFor(100);
        }

        double startDownAt; bool startUsed;
        bool quitAsk, quitLeaving; int quitOver = -1; double quitAt, quitLeaveAt;
        // a question with a longer explanation gets a taller box, so its text is never cut off
        RectangleF QuitBox { get { float h = askDo != null ? 240 : 196; return new RectangleF((W - 440) / 2f, 230 - (h - 196) / 2, 440, h); } }
        int QuitBtnCount { get { return askThird != null && askDo != null ? 3 : 2; } }
        RectangleF QuitBtn(int i)
        {
            var b = QuitBox; int n = QuitBtnCount;
            float gap = 12, w = n == 3 ? 118 : 178, x0 = b.X + (b.Width - n * w - (n - 1) * gap) / 2;
            return new RectangleF(x0 + i * (w + gap), b.Bottom - 68, w, 46);
        }
        void AskQuit() { askDo = null; quitAsk = true; quitLeaving = false; quitOver = -1; quitAt = clock.Elapsed.TotalMilliseconds; Sfx.Play("swoosh"); FullFor(400); }

        // the same box, for any question (like removing a pack): the box guy peeks over it too
        Action askDo; string askTitle, askText, askNo, askYes;
        Action askNoDo; // the left button's own action (null: it just closes the box)
        string askThird; // with three buttons: KEEP (closes), the left action (askNoDo), and the right one (askDo)
        void Confirm(string title, string text, string no, string yes, Action onYes) { Confirm(title, text, no, yes, onYes, null); }
        void Confirm(string title, string text, string no, string yes, Action onYes, Action onNo)
        {
            askTitle = title; askText = text; askNo = no; askYes = yes; askDo = onYes; askNoDo = onNo; askThird = null;
            quitAsk = true; quitLeaving = false; quitOver = -1; quitAt = clock.Elapsed.TotalMilliseconds;
            if (settingsOpen) foreach (var tb in AllBoxes) tb.Visible = false; // real Windows boxes would show through the card
            controlsShown = false;
            Sfx.Play("swoosh"); FullFor(400); settingsDirty = true; RepaintAll();
        }
        // three answers: KEEP IT, a middle one and a right one
        void Confirm3(string title, string text, string keep, string mid, string right, Action onRight, Action onMid)
        {
            Confirm(title, text, mid, right, onRight, onMid); askThird = keep;
        }
        void AnswerButton(int i)
        {
            if (QuitBtnCount == 3)
            {
                if (i == 0) { AnswerQuit(false); return; }        // keep: nothing happens
                if (i == 1) { AnswerQuit(false, true); return; }  // the middle action
                AnswerQuit(true, false); return;                  // the right action (straight in: the one-argument version treats a yes from the keyboard as keep)
            }
            if (i == 0) AnswerQuit(false, true); else AnswerQuit(true);
        }
        void AnswerQuit(bool leave) { if (leave && QuitBtnCount == 3) leave = false; AnswerQuit(leave, false); } // keys and A: never the risky choice
        void AnswerQuit(bool leave, bool leftButton)
        {
            if (quitLeaving) return;
            if (askDo != null)
            {
                var act = askDo; var noAct = askNoDo; askDo = null; askNoDo = null; askThird = null; quitAsk = false; FullFor(300); settingsDirty = true; panelSnapStale = true;
                Sfx.Play(leave ? "back" : "click");
                if (leave) act();
                else if (leftButton && noAct != null) noAct(); // Esc or a click outside the box only closes it
                return;
            }
            if (leave) { quitLeaving = true; quitLeaveAt = clock.Elapsed.TotalMilliseconds; Sfx.Play("back"); FullFor(900); return; } // he ducks, then the window closes
            quitAsk = false; FullFor(300); Sfx.Play("click");
        }
        void DrawQuitAsk(Gfx g)
        {
            if (!quitAsk) return;
            g.CompositingMode = CompositingMode.SourceOver;
            g.ResetClip();
            double now = clock.Elapsed.TotalMilliseconds;
            float a = Draw.EaseOut(Draw.Clamp01((float)(now - quitAt) / (prefs.LessMotion ? 1f : 140f)));
            using (var b = new SolidBrush(C.A(Color.FromArgb(10, 6, 22), 0.74f * a))) { float ey = offY / scale; g.FillRectangle(b, -offX / scale - 2, -ey - 2, W + offX / scale * 2 + 4, H + ey * 2 + 4); }
            var box = QuitBox; box.Y += (1 - Draw.EaseBack(a)) * 24;

            // the guy: pops up behind the card, now and then ducks halfway, and ducks all the way when you leave
            float gw = 176, gh = guy.Height * gw / guy.Width;
            float pop = Draw.EaseBack(Draw.Clamp01((float)(now - quitAt - 120) / 420f));
            double cyc = ((now - quitAt) / 2400.0) % 1.0;
            float duck = cyc < 0.4 ? 0 : cyc < 0.55 ? Draw.EaseInOut((float)((cyc - 0.4) / 0.15)) * 0.32f : cyc < 0.75 ? 0.32f : cyc < 0.9 ? (1 - Draw.EaseInOut((float)((cyc - 0.75) / 0.15))) * 0.32f : 0;
            if (quitLeaving) { float q = Draw.Clamp01((float)(now - quitLeaveAt) / 380f); duck = Math.Max(duck, q * q); }
            if (quitOver == 1 && !quitLeaving) duck = Math.Max(duck, 0.12f); // nervous when you point at PACK IT UP
            float peek = gh * 0.72f; // how much of him shows above the card
            float gy = box.Y + 8 - peek * pop + duck * (peek + 6);
            float wob = (float)Math.Sin(now / 160.0) * (quitOver == 1 && !quitLeaving ? 1.5f : 0);
            var gr = new RectangleF(box.X + box.Width / 2 - gw / 2 + wob, gy, gw, gh);
            var st0 = g.Save();
            g.SetClip(new RectangleF(box.X - 40, -400, box.Width + 80, box.Y + 10 + 400)); // he never shows below the card's top
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(guy, gr);
            g.Restore(st0);

            // the card
            using (var path = Draw.RR(box, 22))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(34, 19, 56), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2.5f)) g.DrawPath(pen, path);
            }
            var titleR = new RectangleF(box.X, box.Y + 24, box.Width, 40);
            bool asking = askDo != null;
            string title = asking ? askTitle : "PACK IT UP?";
            Draw.Center(g, fDetailTitle, title, C.A(C.Pink, a), new RectangleF(titleR.X + 3, titleR.Y + 3, titleR.Width, titleR.Height));
            Draw.Center(g, fDetailTitle, title, C.A(Color.White, a), titleR);
            if (asking) using (var sf = new StringFormat { Alignment = StringAlignment.Center }) using (var tb2 = new SolidBrush(C.A(C.Muted, a))) g.DrawString(askText, fChipDesc.F, tb2, new RectangleF(box.X + 28, box.Y + 66, box.Width - 56, box.Bottom - 80 - (box.Y + 66)), sf);
            else Draw.Center(g, fChipDesc, "He gets back in the box until next time.", C.A(C.Muted, a), new RectangleF(box.X, box.Y + 66, box.Width, 22));
            string[] labels = asking ? (QuitBtnCount == 3 ? new[] { askThird, askNo, askYes } : new[] { askNo, askYes }) : new[] { "NOT YET", "PACK IT UP" };
            for (int i = 0; i < labels.Length; i++)
            {
                string mark = i == 0 ? "B" : labels.Length == 3 ? null : "A"; // B stays, A leaves (with three, only B is marked)
                var br = QuitBtn(i); br.Y += (1 - Draw.EaseBack(a)) * 24;
                bool f = false, hov = i == quitOver;
                var fill = i == 0 ? C.Yellow : Color.FromArgb(62, 54, 92);
                if (hov && i > 0) fill = Color.FromArgb(82, 72, 120);
                using (var path = Draw.RR(br, br.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, path);
                    if (f && !padConnected || f && padNav) { float pulse = 0.65f + 0.35f * (float)Math.Sin(now / 1000.0 * 6); var fr = br; fr.Inflate(4, 4); using (var fp = Draw.RR(fr, fr.Height / 2)) using (var pen = new Pen(C.A(Cream, a * pulse), 2.5f)) g.DrawPath(pen, fp); }
                }
                var ink = C.A(i == 0 ? C.Ink : C.Text, a);
                if (padNav && mark != null)
                {
                    float lw = Draw.W(g, fChip, labels[i]), tot = 20 + 8 + lw, x0 = br.X + (br.Width - tot) / 2;
                    DrawPadMark(g, mark, new RectangleF(x0, br.Y + br.Height / 2 - 10, 20, 20), a);
                    Draw.Txt(g, fChip, labels[i], ink, x0 + 28, br.Y + (br.Height - fChip.LineH) / 2);
                }
                else Draw.Center(g, fChip, labels[i], ink, br);
            }
            if (quitLeaving && now - quitLeaveAt > 430 && !closing) Leave(true);
            FullFor(100); // keep him and the focus ring moving
        }

        // timing of each part of a frame, written to startup.log when JBPL_PROFILE=1 (for tuning)
        static readonly bool profOn = (Environment.GetEnvironmentVariable("JBPL_PROFILE") ?? "").Trim() == "1"; // trimmed: "set X=1 && app" in cmd leaves a space
        double profTick, profUpdate, profPaint; int profFrames, profPaints;
        readonly double[] profSum = new double[5]; int profN; readonly Stopwatch profSw = new Stopwatch(); double profLast;
        void Prof(int part)
        {
            if (!profOn) return;
            double now = profSw.Elapsed.TotalMilliseconds;
            if (part == 0) { profSum[4] += now - profLast; }
            else profSum[part] += now - profLast;
            profLast = now;
            if (part == 3 && ++profN >= 120)
            {
                Paths.Trace(string.Format("frame ms: backdrop {0:0.0}  grid {1:0.0}  toolbar {2:0.0}  rest+header {3:0.0}  (scale {4:0.00}{5})",
                    profSum[4] / profN, profSum[1] / profN, profSum[2] / profN, profSum[3] / profN, scale, fullscreen ? ", full screen" : ""));
                // the whole frame: the step (animations, input), the drawing call itself, and the drawing plus copying to the screen
                if (profFrames > 0) Paths.Trace(string.Format("  whole frame ms: step {0:0.0}  paint {1:0.0}  paint+copy to screen {2:0.0}  frames {3}",
                    profTick / profFrames, profPaints > 0 ? profPaint / profPaints : 0, profUpdate / profFrames, profFrames));
                profTick = profUpdate = profPaint = 0; profFrames = profPaints = 0;
                Array.Clear(profSum, 0, 5); profN = 0;
            }
        }

        Bitmap bgSharp, bgBlur;

        // one still picture of the launcher, plus a blurred and dimmed copy for behind the Settings panel
        void TakeSnapshot()
        {
            DropSnapshot();
            int w = Math.Max(1, ClientSize.Width), h = Math.Max(1, ClientSize.Height);
            bgSharp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(bgSharp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                ApplyView(g);
                RenderScene(g);
            }
            // (Settings sits on this still picture with a dark layer over it)
        }

        public static void BlurSmall(Bitmap b) { BoxBlur(b, 2); BoxBlur(b, 2); BoxBlur(b, 2); }

        // simple separable box blur on a small 32-bit image
        static void BoxBlur(Bitmap bmp, int r)
        {
            var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int w = bmp.Width, h = bmp.Height, stride = data.Stride;
                var px = new byte[stride * h];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                var tmp = new byte[px.Length];
                for (int pass = 0; pass < 2; pass++)
                {
                    var src = pass == 0 ? px : tmp; var dst = pass == 0 ? tmp : px;
                    int lines = pass == 0 ? h : w, len = pass == 0 ? w : h;
                    for (int line = 0; line < lines; line++)
                        for (int i = 0; i < len; i++)
                            for (int ch = 0; ch < 4; ch++)
                            {
                                int sum = 0, n = 0;
                                for (int k = -r; k <= r; k++)
                                {
                                    int j = Math.Max(0, Math.Min(len - 1, i + k));
                                    int idx = pass == 0 ? line * stride + j * 4 + ch : j * stride + line * 4 + ch;
                                    sum += src[idx]; n++;
                                }
                                int o = pass == 0 ? line * stride + i * 4 + ch : i * stride + line * 4 + ch;
                                dst[o] = (byte)(sum / n);
                            }
                }
                Marshal.Copy(px, 0, data.Scan0, px.Length);
            }
            finally { bmp.UnlockBits(data); Gfx.Touch(bmp); }
        }

        void DropSnapshot()
        {
            if (bgSharp != null) { bgSharp.Dispose(); bgSharp = null; }
            if (bgBlur != null) { bgBlur.Dispose(); bgBlur = null; }
        }

        Bitmap glowPurple, glowPink;
        // ---- confetti drifting up behind everything (Background B). Each piece only redraws the few
        // pixels around it, so it costs very little even at full screen.
        struct Bit { public float X, Y, VY, Sway, Phase, Rot, VR, Size; public int Col; }
        Bit[] confetti;
        readonly List<Rectangle> confettiDirty = new List<Rectangle>();
        static readonly Color[] ConfettiCols = { Color.FromArgb(255, 210, 63), Color.FromArgb(255, 60, 142), Color.FromArgb(140, 90, 255), Color.FromArgb(255, 246, 208), Color.FromArgb(70, 224, 255) };
        readonly Random confRng = new Random();
        const float ConfTop = HeaderH + 10;

        void NewBit(ref Bit b, bool anywhere)
        {
            b.X = -EX + (float)confRng.NextDouble() * (W + 2 * EX);
            b.Y = anywhere ? ConfTop + (float)confRng.NextDouble() * (H - ConfTop) : H + 8;
            b.VY = 12 + (float)confRng.NextDouble() * 16;
            b.Sway = 6 + (float)confRng.NextDouble() * 10; b.Phase = (float)(confRng.NextDouble() * 6.28);
            b.Rot = (float)(confRng.NextDouble() * 360); b.VR = (float)(confRng.NextDouble() * 160 - 80);
            b.Size = 3.5f + (float)confRng.NextDouble() * 2.5f; b.Col = confRng.Next(ConfettiCols.Length);
        }

        RectangleF BitRect(ref Bit b, float sec) { float x = b.X + (float)Math.Sin(sec * 0.9 + b.Phase) * b.Sway; return new RectangleF(x - b.Size - 2, b.Y - b.Size - 2, b.Size * 2 + 4, b.Size * 2 + 4); }

        void UpdateConfetti(float dt)
        {
            confettiDirty.Clear();
            if (lite || hiddenForGame) return;
            int n = fullscreen ? 46 : 32;
            if (confetti == null || confetti.Length != n) { confetti = new Bit[n]; for (int i = 0; i < n; i++) NewBit(ref confetti[i], true); }
            float sec = (float)clock.Elapsed.TotalSeconds;
            for (int i = 0; i < confetti.Length; i++)
            {
                var before = BitRect(ref confetti[i], sec - dt);
                confetti[i].Y -= confetti[i].VY * dt; confetti[i].Rot += confetti[i].VR * dt;
                if (confetti[i].Y < ConfTop) NewBit(ref confetti[i], false);
                var after = BitRect(ref confetti[i], sec);
                confettiDirty.Add(ToScreen(before)); confettiDirty.Add(ToScreen(after));
            }
        }

        Rectangle ToScreen(RectangleF r)
        {
            return Rectangle.FromLTRB((int)Math.Floor(r.X * scale + offX) - 1, (int)Math.Floor(r.Y * scale + offY) - 1, (int)Math.Ceiling(r.Right * scale + offX) + 1, (int)Math.Ceiling(r.Bottom * scale + offY) + 1);
        }

        void DrawConfetti(Gfx g)
        {
            if (lite || confetti == null || settingsAnim > 0.98f) return;
            float sec = (float)clock.Elapsed.TotalSeconds;
            var pts = new PointF[4];
            for (int i = 0; i < confetti.Length; i++)
            {
                var b = confetti[i];
                float x = b.X + (float)Math.Sin(sec * 0.9 + b.Phase) * b.Sway, y = b.Y;
                // fades in at the bottom and out before the header
                float a = Draw.Clamp01((y - ConfTop) / 90f) * Draw.Clamp01((H + 8 - y) / 40f) * 0.5f;
                if (a < 0.02f) continue;
                double r = b.Rot * Math.PI / 180;
                float flip = (float)Math.Abs(Math.Cos(sec * 2.2 + b.Phase)); // a little flutter
                float hw = b.Size, hh = b.Size * 0.55f * (0.35f + 0.65f * flip);
                float c = (float)Math.Cos(r), sn = (float)Math.Sin(r);
                pts[0] = new PointF(x + (-hw * c - -hh * sn), y + (-hw * sn + -hh * c));
                pts[1] = new PointF(x + (hw * c - -hh * sn), y + (hw * sn + -hh * c));
                pts[2] = new PointF(x + (hw * c - hh * sn), y + (hw * sn + hh * c));
                pts[3] = new PointF(x + (-hw * c - hh * sn), y + (-hw * sn + hh * c));
                using (var br = new SolidBrush(C.A(ConfettiCols[b.Col], a))) g.FillPolygon(br, pts);
            }
        }

        // ---- the header's sign board dots twinkle now and then (Background C)
        void DrawTwinkles(Gfx g) { }
        void DrawHeaderTwinkles(Gfx g, float ext, float sec)
        {
            if (lite || bulbCream == null) return;
            const int Slots = 22; const double Period = 3.2;
            int cols = (int)((W + 2 * ext) / 14), rows = (int)((HeaderH - 30) / 14);
            for (int k = 0; k < Slots; k++)
            {
                double ph = sec / Period + k * 0.618;
                long cyc = (long)Math.Floor(ph); double f = ph - cyc;
                if (f > 0.35) continue; // each slot is lit for a short moment, then waits
                uint h = (uint)(cyc * 2654435761L + k * 40503L);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                int cx = (int)(h % (uint)Math.Max(1, cols)), cy = (int)((h / 7919) % (uint)Math.Max(1, rows));
                float x = -ext - (ext % 14) + 7 + cx * 14, y = 7 + cy * 14;
                if (!titleKeepOut.IsEmpty && titleKeepOut.Contains(x, y)) continue; // not over the title (it is drawn underneath now)
                float lvl = (float)Math.Sin(f / 0.35 * Math.PI);
                int step = Math.Max(0, Math.Min(BulbSteps - 1, (int)Math.Round(lvl * (BulbSteps - 1))));
                var spr = ((k & 1) == 0 ? bulbYellow : bulbCream)[step];
                float sz = 12 * (0.5f + 0.5f * lvl);
                g.DrawImage(spr, new RectangleF(x - sz / 2, y - sz / 2, sz, sz));
            }
        }

        void DrawBackdrop(Gfx g)
        {
            if (glowPurple == null) { glowPurple = GlowSprite(260, C.Purple, 0.16f); glowPink = GlowSprite(220, C.Pink, 0.10f); }
            // the header's purple spotlight carries on down onto the page
            if (glowStage == null) glowStage = GlowSprite(380, StageTop, 0.22f);
            g.DrawImage(glowStage, W * 0.18f - 380, 30 - 380, 760, 760);
            g.DrawImage(glowPurple, 900 - 260, 520 - 260, 520, 520);
            g.DrawImage(glowPink, 120 - 220, 560 - 220, 440, 440);
        }

        Bitmap GlowSprite(float r, Color c, float a)
        {
            int px2 = (int)(r * 2 * scale);
            var bmp = new Bitmap(px2, px2, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                Glow(g, r, r, r, c, a);
            }
            return bmp;
        }

        static void Glow(Gfx g, float cx, float cy, float r, Color c, float a)
        {
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                using (var b = new PathGradientBrush(path) { CenterColor = C.A(c, a), SurroundColors = new[] { Color.FromArgb(0, c) } })
                    g.FillPath(b, path);
            }
        }

        Bitmap headerBg, headerStripes, guySmall, glowStage;

        // ---- the Marquee header: a dark stage, a row of chasing light bulbs along the bottom, a glowing title.
        // Everything that does not move is drawn once into pictures; only the bulbs change each frame.
        static readonly Color Cream = Color.FromArgb(255, 246, 208);
        static readonly Color StageTop = Color.FromArgb(59, 26, 122), StageMid = Color.FromArgb(29, 16, 56), StageEdge = Color.FromArgb(23, 12, 46);
        Bitmap titleLayer, guyGlow;
        Bitmap[] bulbYellow, bulbCream; // each in several brightness steps
        const int BulbSteps = 8;
        const float BulbY = 85, BulbGap = 20; // just under the title

        void BuildHeaderLayers()
        {
            float ext = ExtX;
            int w = (int)Math.Ceiling((W + 2 * ext) * scale) + 2, h = (int)Math.Ceiling(HeaderH * scale);
            headerBg = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(headerBg))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                g.TranslateTransform(ext, 0); // launcher x 0 sits ext in
                using (var b = new SolidBrush(StageEdge)) g.FillRectangle(b, -ext - 1, -1, W + 2 * ext + 2, HeaderH + 2);
                // a purple spotlight from the top left, fading to the dark stage
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(W * 0.18f - W * 0.75f, -HeaderH * 1.6f, W * 1.5f, HeaderH * 3.2f);
                    using (var pb = new PathGradientBrush(path) { CenterPoint = new PointF(W * 0.18f, 0), CenterColor = StageTop, SurroundColors = new[] { StageEdge } })
                    {
                        var blend = new ColorBlend(3) { Colors = new[] { StageEdge, StageMid, StageTop }, Positions = new[] { 0f, 0.4f, 1f } };
                        pb.InterpolationColors = blend;
                        g.FillPath(pb, path);
                    }
                }
                // a fine grid of dots, like a sign board
                using (var b = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
                    for (float y = 7; y < HeaderH; y += 14)
                        for (float x = -ext - (ext % 14) + 7; x < W + ext; x += 14) g.FillEllipse(b, x - 1.3f, y - 1.3f, 2.6f, 2.6f);
            }
            // the stage fades out at the bottom (to see-through, not to a flat color), so the light that
            // spills onto the page below shows through and there is no edge under the bulbs
            {
                const float fade = 46;
                var rect = new Rectangle(0, 0, headerBg.Width, headerBg.Height);
                var d = headerBg.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                var px = new byte[d.Stride * d.Height];
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                int y0 = (int)((HeaderH - fade) * scale);
                for (int y = Math.Max(0, y0); y < d.Height; y++)
                {
                    float f = 1 - Draw.Clamp01((y - y0) / (fade * scale));
                    f = f * f * (3 - 2 * f); // smooth
                    int row = y * d.Stride;
                    for (int i = row; i < row + d.Width * 4; i++) px[i] = (byte)(px[i] * f);
                }
                Marshal.Copy(px, 0, d.Scan0, px.Length);
                headerBg.UnlockBits(d); Gfx.Touch(headerBg);
            }
            headerStripes = null;

            float gh = HeaderH - 6, gw = guy.Width * gh / guy.Height;
            guySmall = new Bitmap(Math.Max(1, (int)Math.Round(gw * scale)), Math.Max(1, (int)Math.Round(gh * scale)), PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(guySmall))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(guy, new Rectangle(0, 0, guySmall.Width, guySmall.Height));
            }
            // a pink glow behind the box guy: his shape, blurred, in pink
            {
                const float pad = 18;
                int gw2 = Math.Max(4, (int)((gw + pad * 2) / 4)), gh2 = Math.Max(4, (int)((gh + pad * 2) / 4));
                using (var small = new Bitmap(gw2, gh2, PixelFormat.Format32bppArgb))
                {
                    using (var g = Gfx.Open(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.DrawImage(guy, new RectangleF(pad / 4, pad / 4, gw / 4, gh / 4));
                    }
                    var rect = new Rectangle(0, 0, gw2, gh2);
                    var d = small.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                    var px = new byte[d.Stride * gh2];
                    Marshal.Copy(d.Scan0, px, 0, px.Length);
                    for (int i = 0; i < px.Length; i += 4) { px[i] = 142; px[i + 1] = 60; px[i + 2] = 255; px[i + 3] = (byte)(px[i + 3] * 0.55); }
                    Marshal.Copy(px, 0, d.Scan0, px.Length);
                    small.UnlockBits(d);
                    BoxBlur(small, 2); BoxBlur(small, 2); BoxBlur(small, 2);
                    guyGlow = new Bitmap(Math.Max(1, (int)((gw + pad * 2) * scale)), Math.Max(1, (int)((gh + pad * 2) * scale)), PixelFormat.Format32bppPArgb);
                    using (var g = Gfx.Open(guyGlow))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(small, new Rectangle(0, 0, guyGlow.Width, guyGlow.Height), 0, 0, gw2, gh2, GraphicsUnit.Pixel, ia); }
                    }
                }
            }
            // the title: spaced yellow overline, then the title with a pink glow and a pink offset shadow
            {
                float tw = W - 120, th = 70;
                titleLayer = new Bitmap((int)Math.Ceiling(tw * scale), (int)Math.Ceiling(th * scale), PixelFormat.Format32bppPArgb);
                using (var g = Gfx.Open(titleLayer))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.ScaleTransform(scale, scale);
                    string title = Branding.Title;
                    float x0 = 8, y0 = 25;
                    var glow = Color.FromArgb(26, 255, 60, 142);
                    for (int r = 7; r >= 3; r -= 2)
                        for (int k = 0; k < 16; k++)
                        {
                            double an = k * Math.PI / 8;
                            Draw.Txt(g, fTitle, title, glow, x0 + (float)Math.Cos(an) * r, y0 + (float)Math.Sin(an) * r);
                        }
                    Draw.Txt(g, fTitle, title, C.Pink, x0 + 3, y0 + 3);
                    Draw.Txt(g, fTitle, title, Color.White, x0, y0);
                    // overline with wide letter spacing
                    // with the big guy outside, his box flap reaches further right at the overline's height
                    // With the big guy outside the window his box flap covers the start of the title row, so the
                    // line ends where the title ends instead (like a sign's tagline); in full screen it starts with it.
                    // the line starts exactly where the title starts, with its usual wide letter spacing
                    string over = Branding.Over;
                    const float gap = 3.6f;
                    float ox = x0 + 2;
                    foreach (var ch in over)
                    {
                        string cs = ch.ToString();
                        if (ch != ' ') Draw.Txt(g, fOverline, cs, C.Yellow, ox, 10);
                        ox += (ch == ' ' ? 6 : Draw.W(g, fOverline, cs)) + gap;
                    }
                }
            }
            // the bulbs: a soft glow and a bright core, pre-drawn at several brightness steps
            bulbYellow = new Bitmap[BulbSteps]; bulbCream = new Bitmap[BulbSteps];
            for (int k = 0; k < BulbSteps; k++)
            {
                float lvl = 0.3f + 0.7f * k / (BulbSteps - 1);
                bulbYellow[k] = MakeBulb(C.Yellow, lvl);
                bulbCream[k] = MakeBulb(Cream, lvl);
            }
        }

        Bitmap MakeBulb(Color c, float lvl)
        {
            const float R = 11; // sprite radius
            var bmp = new Bitmap((int)Math.Ceiling(R * 2 * scale), (int)Math.Ceiling(R * 2 * scale), PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(scale, scale);
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(0, 0, R * 2, R * 2);
                    using (var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb((int)(150 * lvl * lvl), c), SurroundColors = new[] { Color.FromArgb(0, c) } })
                        g.FillPath(pb, path);
                }
                var core = C.Lerp(Color.FromArgb(90, 70, 40), c, 0.35f + 0.65f * lvl);
                using (var b = new SolidBrush(core)) g.FillEllipse(b, R - 4.5f, R - 4.5f, 9, 9);
                if (lvl > 0.7f) using (var b = new SolidBrush(Color.FromArgb((int)(200 * (lvl - 0.7f) / 0.3f), 255, 255, 255))) g.FillEllipse(b, R - 2.2f, R - 3f, 3.4f, 3.4f);
            }
            return bmp;
        }

        void DrawBulbs(Gfx g, float ext, float sec)
        {
            int first = (int)Math.Floor((-ext + 6) / BulbGap), last = (int)Math.Ceiling((W + ext - 6) / BulbGap);
            for (int i = first; i <= last; i++)
            {
                float x = 10 + i * BulbGap;
                if (x < -ext + 4 || x > W + ext - 4) continue;
                float lvl = 1f;
                if (!lite)
                {
                    // a chase: bright pulses run left to right along the row
                    double ph = i * 0.62 - sec * 7.5;
                    double wave = Math.Cos(ph) * 0.5 + 0.5;
                    lvl = 0.25f + 0.75f * (float)Math.Pow(wave, 2.2);
                }
                int step = Math.Max(0, Math.Min(BulbSteps - 1, (int)Math.Round(lvl * (BulbSteps - 1))));
                var spr = ((i & 1) == 0 ? bulbYellow : bulbCream)[step];
                Draw.ImageAt(g, spr, x - 11, BulbY - 11, 1);
            }
        }

        // the gear looks the same every 45 degrees. Idle it turns slowly, so it moves in small half-degree steps
        // (the old 1.5 degree steps came only about 7 times a second there, which looked like lag); hovered it spins fast
        float GearAngle { get { if (lite) return 0; double q = gearHover > 0.05f ? 1.5 : 0.5; return (float)((Math.Round(gearSpin * 0.25 / q) * q) % 45.0); } }
        readonly Dictionary<string, Bitmap> drawCache = new Dictionary<string, Bitmap>();
        float drawCacheScale;
        void CachedDraw(Gfx g, string key, RectangleF area, Action<Gfx> draw)
        {
            if (g.OnCard) { draw(g); return; } // the graphics card draws these shapes directly (and right at any size, also mid-resize)
            if (drawCacheScale != scale) { foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear(); drawCacheScale = scale; }
            // snap the area to whole screen pixels so the copy lands exactly where the drawing would have
            float[] el; using (var m = g.Transform) el = m.Elements;
            float px0 = (float)Math.Floor(el[0] * area.X + el[4]), py0 = (float)Math.Floor(el[3] * area.Y + el[5]);
            var snapped = new RectangleF((px0 - el[4]) / el[0], (py0 - el[5]) / el[3], area.Width + 2 / scale, area.Height + 2 / scale);
            key += "|" + ((el[4] - Math.Floor(el[4])) * 4).ToString("0") + ((el[5] - Math.Floor(el[5])) * 4).ToString("0");
            Bitmap bmp;
            if (!drawCache.TryGetValue(key, out bmp))
            {
                int w = Math.Max(1, (int)Math.Ceiling(snapped.Width * scale)), h = Math.Max(1, (int)Math.Ceiling(snapped.Height * scale));
                bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var cg = Gfx.Open(bmp))
                {
                    cg.SmoothingMode = SmoothingMode.AntiAlias; cg.PixelOffsetMode = g.PixelOffsetMode;
                    cg.ScaleTransform(el[0], el[3]); cg.TranslateTransform(-snapped.X, -snapped.Y);
                    draw(cg);
                }
                if (drawCache.Count > 700) { foreach (var b in drawCache.Values) b.Dispose(); drawCache.Clear(); }
                drawCache[key] = bmp;
            }
            var st = g.Save();
            g.ResetTransform();
            var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(bmp, new Rectangle((int)px0, (int)py0, bmp.Width, bmp.Height));
            g.InterpolationMode = im;
            g.Restore(st);
        }

        Bitmap headerComp, headerCompFor; float headerCompTx; RectangleF titleKeepOut;
        void DrawHeader(Gfx g)
        {
            if (headerBg == null) BuildHeaderLayers();
            float ext = ExtX;
            var hr = new RectangleF(-ext, 0, W + 2 * ext, HeaderH);
            float s = (float)clock.Elapsed.TotalSeconds;
            float tx0 = (GuyOut ? 150 : 16 + (guy.Width * (HeaderH - 6) / guy.Height) + 6) - EX;
            float ta0 = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 0) / 320f));
            // once the title has arrived, the header background and the title are one ready-made picture,
            // copied in as-is (no blending): two large see-through layers fewer on every frame
            bool useComp = ta0 >= 1f && !IsMono && !g.OnCard; // (on the card blending is free: no ready-made header picture)
            if (useComp)
            {
                int cw = Math.Max(1, (int)Math.Ceiling((W + 2 * ext) * scale)), chh = Math.Max(1, (int)Math.Ceiling(HeaderH * scale));
                if (headerComp == null || headerCompFor != headerBg || headerComp.Width != cw || headerComp.Height != chh || Math.Abs(headerCompTx - tx0) > 0.01f)
                {
                    if (headerComp != null) headerComp.Dispose();
                    headerComp = new Bitmap(cw, chh, PixelFormat.Format32bppPArgb);
                    using (var cg = Gfx.Open(headerComp))
                    {
                        cg.Clear(StageEdge); // fully solid, so it can be copied in without blending
                        cg.TranslateTransform(ext * scale, 0); cg.ScaleTransform(scale, scale);
                        Draw.ImageAt(cg, headerBg, -ext, 0, 1);
                        Draw.ImageAt(cg, titleLayer, tx0 - 8, 6, 1);
                    }
                    headerCompFor = headerBg; headerCompTx = tx0;
                }
                var st = g.Save();
                var px = g.Transform.Elements;
                g.ResetTransform();
                var cm = g.CompositingMode; g.CompositingMode = CompositingMode.SourceCopy;
                var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(headerComp, new Rectangle((int)Math.Round(px[4] - ext * scale), (int)Math.Round(px[5]), headerComp.Width, headerComp.Height));
                g.CompositingMode = cm; g.InterpolationMode = im;
                g.Restore(st);
                var oldClip0 = g.Clip;
                g.SetClip(hr, CombineMode.Intersect);
                titleKeepOut = new RectangleF(tx0 - 8, 6, titleLayer.Width / scale, titleLayer.Height / scale);
                DrawHeaderTwinkles(g, ext, s);
                titleKeepOut = RectangleF.Empty;
                g.Clip = oldClip0;
            }
            else
            {
                var oldClip = g.Clip;
                g.SetClip(hr, CombineMode.Intersect);
                Draw.ImageAt(g, headerBg, -ext, 0, 1);
                DrawHeaderTwinkles(g, ext, s);
                g.Clip = oldClip;
            }
            DrawBulbs(g, ext, s); // outside the header's clip, so their glow is not cut off at its bottom edge
            float intro = Draw.EaseBack(Draw.Clamp01((float)clock.Elapsed.TotalMilliseconds / 650f));
            float bob = lite ? 0 : (float)Math.Sin(s * 2.2) * 2.5f;
            float gh = HeaderH - 6, gw = guy.Width * gh / guy.Height;
            float jump = guyJump >= 0 ? (float)Math.Sin(Math.PI * Math.Min(1, guyJump * 1.15f)) * 26 * (1 - guyJump * 0.3f) : 0;
            float wob = guyJump >= 0 ? (float)Math.Sin(guyJump * 30) * 3 * (1 - guyJump) : 0;
            float gy = 4 + bob + (1 - intro) * 50 - jump;
            if (!GuyOut && guyPerch < 0.01f) // at full screen he leaves the header while he is in Settings
            {
                Draw.ImageSmooth(g, guySmall, 16 - EX + wob, gy);
            }


            // the big guy outside: the title starts where his box allows (see the overline note in BuildHeaderLayers)
            float tx = (GuyOut ? 150 : 16 + gw + 6) - EX; // with the big guy outside, room for his box flap
            float ta = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 0) / 320f));
            float ox = (1 - ta) * 20;
            if (!useComp) Draw.ImageAt(g, titleLayer, tx + ox - 8, 6, ta); // the layer has 8 px room on the left for the glow

            DrawSearch(g, ta);
            // the round buttons are drawn once per look (hover step, turn of the gear, twinkle step) and then
            // just copied: drawing their shapes every frame was the most expensive part of the header
            {
                float gh0 = gearHover, sh0 = sfxHover, qa = (float)Math.Round(ta * 20) / 20f;
                gearHover = (float)Math.Round(gh0 * 10) / 10f; sfxHover = (float)Math.Round(sh0 * 10) / 10f;
                float tw = Sfx.On && !lite ? (float)Math.Round(Math.Sin(clock.Elapsed.TotalSeconds * 3) * 6) : 99;
                CachedDraw(g, "gear|" + gearHover + "|" + GearAngle + "|" + qa, Draw.Grow(GearR0.IsEmpty ? GearR : GearR, 1.25f), gg => DrawGear(gg, qa));
                if (HasMusic) DrawMusicButton(g, ta);
                CachedDraw(g, "sfx|" + sfxHover + "|" + tw + "|" + Sfx.On + "|" + qa, Draw.Grow(SfxR, 1.25f), gg => DrawSfxButton(gg, qa));
                gearHover = gh0; sfxHover = sh0;
            }
            DrawWindowButtons(g);
        }

        // minimize, full screen and close: little cardboard tags hanging on strings from the top edge.
        // They sway a touch all the time and swing when you point at them.
        float[] tagSwing = new float[3], tagVel = new float[3];
        void DrawWindowButtons(Gfx g)
        {
            var rects = new[] { MinR, FullR, CloseR };
            float[] ax = new float[3], str = new float[3];
            for (int i = 0; i < 3; i++) { ax[i] = rects[i].X + rects[i].Width / 2; str[i] = 0.5f + i * 0.8f; }
            // each tag is drawn once per look (its swing in quarter degrees, its hover step) and then just copied
            float sec = (float)clock.Elapsed.TotalSeconds; var hv = new[] { minHover, fullHover, closeHover };
            for (int i = 0; i < 3; i++)
            {
                float ang = TagsStill ? 0 : tagSwing[i] + (float)Math.Sin(sec * 1.3 + i * 1.7) * 2f;
                ang = (float)Math.Round(ang * 4) / 4f;
                float hq = (float)Math.Round(hv[i] * 10) / 10f;
                int ii = i; float axi = ax[i], sti = str[i];
                CachedDraw(g, "tag|" + i + "|" + ang + "|" + hq + "|" + fullscreen, new RectangleF(axi - 30, -2, 60, sti + 30),
                    gg => DrawTag(gg, ii, axi, 0, sti, ang, hq, fullscreen, 0.9f));
            }
        }

        // the cardboard tags: hanging from (ax, top) on strings of the given lengths; size scales the tags
        internal static bool TagsStill;
        internal static void DrawTags(Gfx g, float[] axs, float top, float[] strs, float[] swing, float[] hov, bool fs, float sec, float size)
        {
            for (int i = 0; i < 3; i++)
                DrawTag(g, i, axs[i], top, strs[i], TagsStill ? 0 : swing[i] + (float)Math.Sin(sec * 1.3 + i * 1.7) * 2f, hov[i], fs, size);
        }
        internal static void DrawTag(Gfx g, int i, float ax, float top, float str, float ang, float hovI, bool fs, float size)
        {
            var cardTop = Color.FromArgb(206, 160, 96); var cardBot = Color.FromArgb(172, 126, 68); var edge = Color.FromArgb(130, 92, 46);
            var ink = Color.FromArgb(62, 38, 16); var red = Color.FromArgb(196, 36, 58);
            var hov = new float[3]; hov[i] = hovI;
            {
                var st = g.Save();
                g.TranslateTransform(ax, top);
                g.RotateTransform(ang);
                using (var pen = new Pen(Color.FromArgb(220, 214, 180, 120), 1.3f * size)) g.DrawLine(pen, 0, 0, 0, str);
                float tw = 27 * size * (1 + 0.06f * hov[i]), th = 19 * size * (1 + 0.06f * hov[i]);
                var tr = new RectangleF(-tw / 2, str, tw, th);
                using (var sp = Draw.RR(new RectangleF(tr.X + 1, tr.Y + 2.5f * size, tr.Width, tr.Height), 5 * size)) using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, sp);
                using (var tp = Draw.RR(tr, 5 * size))
                {
                    using (var lg = Gfx.Lin(new RectangleF(tr.X, tr.Y - 1, tr.Width, tr.Height + 2), C.Lerp(cardTop, Color.FromArgb(232, 194, 128), hov[i] * 0.6f), cardBot, LinearGradientMode.Vertical)) g.FillPath(lg, tp);
                    using (var pen = new Pen(edge, 1f)) g.DrawPath(pen, tp);
                }
                using (var hb = new SolidBrush(Color.FromArgb(150, 90, 60, 30))) g.FillEllipse(hb, -1.6f * size, str + 2.2f * size, 3.2f * size, 3.2f * size); // the hole the string goes through
                float cx = 0, cy = tr.Y + tr.Height / 2 + 1.5f * size;
                var col = i == 2 ? C.Lerp(red, C.Pink, hov[i]) : ink;
                using (var pen = new Pen(col, 1.9f * size) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float k = size;
                    if (i == 0) g.DrawLine(pen, cx - 4.5f * k, cy, cx + 4.5f * k, cy);
                    else if (i == 1)
                    {
                        float d = 4.2f * k, l = 2.8f * k;
                        for (int sx = -1; sx <= 1; sx += 2)
                            for (int sy = -1; sy <= 1; sy += 2)
                            {
                                float x = cx + sx * d, y = cy + sy * d * 0.8f, dir = fs ? 1 : -1;
                                g.DrawLine(pen, x, y, x + sx * l * dir, y);
                                g.DrawLine(pen, x, y, x, y + sy * l * dir);
                            }
                    }
                    else { g.DrawLine(pen, cx - 3.8f * k, cy - 3.8f * k, cx + 3.8f * k, cy + 3.8f * k); g.DrawLine(pen, cx + 3.8f * k, cy - 3.8f * k, cx - 3.8f * k, cy + 3.8f * k); }
                }
                g.Restore(st);
            }
        }

        // the tags swing like a pendulum: pointing at one gives it a push
        bool[] tagWasOver = new bool[3];
        void UpdateTags(float dt)
        {
            bool[] over = { overMin, overFull, overClose };
            for (int i = 0; i < 3; i++)
            {
                if (over[i] && !tagWasOver[i]) { if (!lite) tagVel[i] += (i % 2 == 0 ? 1 : -1) * 260; Sfx.Play("tick"); }
                tagWasOver[i] = over[i];
                tagVel[i] += (-tagSwing[i] * 90f - tagVel[i] * 3.2f) * dt;
                tagSwing[i] += tagVel[i] * dt;
            }
        }

        void DrawSearch(Gfx g, float a)
        {
            var r = SearchR;
            float f = searchFocusAnim;
            using (var path = Draw.RR(r, r.Height / 2))
            {
                var fill = C.Lerp(Color.FromArgb(200, 18, 10, 38), Color.FromArgb(245, 255, 255, 255), f);
                using (var b = new SolidBrush(C.A(fill, a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, (0.4f + 0.45f * searchHover) * a * (1 - f)), 1.3f)) g.DrawPath(pen, path);
                if (f > 0.01f) using (var pen = new Pen(C.A(C.Yellow, f * a), 2.5f)) g.DrawPath(pen, path);
            }
            var ink = C.Lerp(Cream, C.Ink, f);
            // magnifier
            using (var pen = new Pen(C.A(ink, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float my = r.Y + r.Height / 2 - 7;
                g.DrawEllipse(pen, r.X + 14, my, 12, 12);
                g.DrawLine(pen, r.X + 24.5f, my + 10.5f, r.X + 29, my + 15);
            }
            float textX = r.X + 38, maxW = r.Width - 38 - (query.Length > 0 ? 36 : 14);
            float ty = r.Y + (r.Height - fSearch.LineH) / 2;
            if (query.Length == 0)
            {
                Draw.Txt(g, fSearch, searchFocused ? "" : "Search games", C.A(C.Lerp(Cream, C.Muted, f), a), textX, ty);
            }
            else
            {
                string shown = query;
                while (shown.Length > 1 && Draw.W(g, fSearch, shown) > maxW) shown = shown.Substring(1);
                if (searchAll) using (var sb2 = new SolidBrush(C.A(Color.FromArgb(120, 255, 60, 142), a))) g.FillRectangle(sb2, textX - 1, r.Y + 8, Draw.W(g, fSearch, shown) + 2, r.Height - 16); // Ctrl+A: all selected
                Draw.Txt(g, fSearch, shown, C.A(C.Ink, a), textX, ty);
                textX += Draw.W(g, fSearch, shown);
                // clear button
                var cr = ClearR;
                using (var b = new SolidBrush(C.A(Color.FromArgb(40, 40, 22, 60), a))) g.FillEllipse(b, cr);
                using (var pen = new Pen(C.A(C.Ink, a), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = cr.X + cr.Width / 2, cy = cr.Y + cr.Height / 2;
                    g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4); g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4);
                }
            }
            if (searchFocused && ((int)(clock.Elapsed.TotalMilliseconds / 530) % 2 == 0))
                using (var pen = new Pen(C.A(C.Pink, a), 2)) g.DrawLine(pen, textX + 2, r.Y + 9, textX + 2, r.Bottom - 9);
        }

        // sound effects on/off: a little sparkle (crossed out when off)
        void DrawSfxButton(Gfx g, float a)
        {
            var r = Draw.Grow(SfxR, 1 + 0.08f * sfxHover);
            using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * sfxHover) * a))) g.FillEllipse(b, r);
            using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * sfxHover) * a), 1.5f)) g.DrawEllipse(pen, r);
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            float tw = Sfx.On && !lite ? (float)Math.Round(Math.Sin(clock.Elapsed.TotalSeconds * 3) * 6) / 6f * 0.12f : 0; // 13 steps: each one drawn once and kept
            using (var path = new GraphicsPath())
            {
                float R = 9 * (1 + tw), rr = 2.6f;
                path.AddPolygon(new[] { new PointF(cx, cy - R), new PointF(cx + rr, cy - rr), new PointF(cx + R, cy), new PointF(cx + rr, cy + rr),
                    new PointF(cx, cy + R), new PointF(cx - rr, cy + rr), new PointF(cx - R, cy), new PointF(cx - rr, cy - rr) });
                using (var b = new SolidBrush(C.A(C.Yellow, a * (Sfx.On ? 1f : 0.6f)))) g.FillPath(b, path);
            }
            if (Sfx.On) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillEllipse(b, cx + 6, cy - 10, 4, 4);
            else using (var pen = new Pen(C.A(C.Yellow, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, cx - 9, cy + 9, cx + 9, cy - 9);
        }

        void DrawMusicButton(Gfx g, float a)
        {
            var r = Draw.Grow(MusicR, 1 + 0.08f * musicHover);
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(r);
                using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * musicHover) * a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * musicHover) * a), 1.5f)) g.DrawPath(pen, p);
            }
            float cx = r.X + r.Width / 2 - 4, cy = r.Y + r.Height / 2;
            var ink = C.A(C.Yellow, a);
            using (var b = new SolidBrush(ink))
            using (var sp = new GraphicsPath())
            {
                sp.AddPolygon(new[] {
                    new PointF(cx - 8, cy - 4.5f), new PointF(cx - 3.5f, cy - 4.5f), new PointF(cx + 2.5f, cy - 10),
                    new PointF(cx + 2.5f, cy + 10), new PointF(cx - 3.5f, cy + 4.5f), new PointF(cx - 8, cy + 4.5f) });
                g.FillPath(b, sp);
            }
            using (var pen = new Pen(ink, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (musicOn)
                {
                    float beat = 0.5f + 0.5f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6);
                    g.DrawArc(pen, cx + 1, cy - 5, 8, 10, -50, 100);
                    using (var p2 = new Pen(C.A(C.Yellow, a * (0.45f + 0.55f * beat)), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(p2, cx - 2, cy - 10, 16, 20, -50, 100);
                }
                else
                {
                    g.DrawLine(pen, cx + 7, cy - 4.5f, cx + 14, cy + 4.5f);
                    g.DrawLine(pen, cx + 14, cy - 4.5f, cx + 7, cy + 4.5f);
                }
            }
        }

        void DrawFooter(Gfx g)
        {
            float a = Draw.Clamp01((float)(SinceShown - 900) / 500f);
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            string credit = Branding.Footer;
            float hintsW = 0;
            if (gridA > 0.01f)
            {
                // a "?" circle at the end: it, or the hints themselves, open the full list of shortcuts
                float right = W + EX - 26, cy = H - 25 + fCaption2.LineH / 2;
                var qr = new RectangleF(right - 18, cy - 9, 18, 18);
                using (var b = new SolidBrush(C.A(footHover ? C.Yellow : Color.FromArgb(62, 54, 92), a * gridA))) g.FillEllipse(b, qr);
                Draw.Center(g, fBadge, "?", C.A(footHover ? C.Ink : C.Soft, a * gridA), new RectangleF(qr.X, qr.Y + 0.5f, qr.Width, qr.Height));
                right -= 26;
                if (padNav) hintsW = DrawPadHints(g, right, H - 25, a * gridA) + 26;
                else
                {
                    const string full = "Type to search   \u2022   Tab: packs or games   \u2022   Arrows and Enter to pick   \u2022   Right-click edit   \u2022   F11 full screen";
                    string kb = footHover ? "All controls" : full;
                    hintsW = Draw.W(g, fCaption2, full) + 26;
                    Draw.Right(g, fCaption2, kb, C.A(footHover ? C.Yellow : C.Muted, a * gridA), right, H - 25);
                }
                footR = Draw.Grow(qr, 1.6f); // only the "?" circle (a little bigger to point at) opens the controls list
            }
            // the credit only shows when it has room beside the hints
            float cw = Draw.W(g, fCaption2, credit);
            float roomA = gridA > 0.01f && 26 - EX + cw + 24 > W + EX - 26 - hintsW ? 1 - gridA : 1;
            if (roomA > 0.01f) Draw.Txt(g, fCaption2, credit, C.A(C.Muted, a * 0.85f * roomA), 26 - EX, H - 25);
        }

        // Controller hints drawn with Xbox style button marks, right aligned; returns the width used
        static readonly Color XA = Color.FromArgb(96, 178, 56), XB = Color.FromArgb(226, 68, 60), XX = Color.FromArgb(58, 140, 230), XY = Color.FromArgb(240, 192, 48);
        float DrawPadHints(Gfx g, float right, float y, float a)
        {
            // each hint: button marks, then a short label
            var hints = new[] {
                new[] { "A", "Open" }, new[] { "B", "Back" }, new[] { "X", "Like" }, new[] { "Y", "Surprise" },
                new[] { "LB", "RB", "Filter" }, new[] { "LT", "RT", "Packs / Games" }, new[] { "RS", "Players" }, new[] { "SEL", "Hold: Edit" } };
            const float gapItem = 16, gapLabel = 5, gapMark = 3;
            float cy = y + fCaption2.LineH / 2 + 0.5f;
            Func<string, float> markW = m => m.Length == 1 || m == "RS" ? 17 : 24;
            float total = 0;
            foreach (var h in hints)
            {
                for (int i = 0; i < h.Length - 1; i++) total += markW(h[i]) + (i > 0 ? gapMark : 0);
                total += gapLabel + Draw.W(g, fCaption2, h[h.Length - 1]);
            }
            total += gapItem * (hints.Length - 1);
            float x = right - total;
            foreach (var h in hints)
            {
                for (int i = 0; i < h.Length - 1; i++)
                {
                    if (i > 0) x += gapMark;
                    string m = h[i]; float mw = markW(m);
                    DrawPadMark(g, m, new RectangleF(x, cy - 8.5f, mw, 17), a);
                    x += mw;
                }
                x += gapLabel;
                string label = h[h.Length - 1];
                Draw.Txt(g, fCaption2, label, C.A(C.Text, a * 0.8f), x, y);
                x += Draw.W(g, fCaption2, label) + gapItem;
            }
            return total;
        }

        // PlayStation controllers usually reach Windows through a helper that makes them look like an Xbox pad,
        // so the pad itself cannot say which it is. The real device is still listed by Windows though:
        // Sony's maker number (054C) among the connected game devices means the PlayStation look.
        bool PadIsSony; double selectDownAt; bool selectUsed;
        [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICELIST { public IntPtr hDevice; public uint dwType; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint GetRawInputDeviceList([Out] RAWINPUTDEVICELIST[] list, ref uint num, uint size);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, StringBuilder data, ref uint size);
        static bool DetectSony()
        {
            if (IsMono) return false;
            try
            {
                uint n = 0, sz = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICELIST));
                GetRawInputDeviceList(null, ref n, sz);
                if (n == 0) return false;
                var list = new RAWINPUTDEVICELIST[n];
                if (GetRawInputDeviceList(list, ref n, sz) == uint.MaxValue) return false;
                foreach (var d in list)
                {
                    if (d.dwType != 2) continue; // HID devices (not mouse or keyboard)
                    uint len = 0; GetRawInputDeviceInfo(d.hDevice, 0x20000007, null, ref len);
                    if (len == 0) continue;
                    var sb = new StringBuilder((int)len + 1);
                    GetRawInputDeviceInfo(d.hDevice, 0x20000007, sb, ref len);
                    if (sb.ToString().ToUpperInvariant().Contains("VID_054C")) return true;
                }
            }
            catch { }
            return false;
        }
        bool PadPS { get { return prefs.PadStyle == 2 || (prefs.PadStyle == 0 && PadIsSony); } }

        void DrawPadMark(Gfx g, string m, RectangleF r, float a) { DrawPadMark(g, m, r, a, PadPS); }
        void DrawPadMark(Gfx g, string m, RectangleF r, float a, bool usePs)
        {
            if (m == "SEL")
            {
                // SELECT: the View button (two windows) on Xbox, Create / Share (three lines) on PlayStation
                using (var path = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(Color.FromArgb(70, 62, 104), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(Color.FromArgb(120, 110, 160), a), 1f)) g.DrawPath(pen, path);
                }
                float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                using (var pen = new Pen(C.A(Color.White, a), 1.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    if (usePs) for (int i = -1; i <= 1; i++) g.DrawLine(pen, cx - 4.5f, cy + i * 3.2f, cx + 4.5f, cy + i * 3.2f);
                    else { g.DrawRectangle(pen, cx - 5, cy - 4, 6.5f, 5.5f); g.DrawLine(pen, cx - 1.5f, cy + 4, cx + 5, cy + 4); g.DrawLine(pen, cx + 5, cy + 4, cx + 5, cy - 1.5f); }
                }
                return;
            }
            if (usePs)
            {
                if (m.Length == 1)
                {
                    // the PlayStation face buttons: a dark disc with the colored shape
                    using (var b = new SolidBrush(C.A(Color.FromArgb(40, 36, 58), a))) g.FillEllipse(b, r);
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, k = r.Width * 0.26f;
                    var col = m == "A" ? Color.FromArgb(124, 178, 232) : m == "B" ? Color.FromArgb(255, 102, 102) : m == "X" ? Color.FromArgb(242, 140, 220) : Color.FromArgb(64, 226, 160);
                    using (var pen = new Pen(C.A(col, a), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        if (m == "A") { g.DrawLine(pen, cx - k, cy - k, cx + k, cy + k); g.DrawLine(pen, cx + k, cy - k, cx - k, cy + k); }
                        else if (m == "B") g.DrawEllipse(pen, cx - k, cy - k, k * 2, k * 2);
                        else if (m == "X") g.DrawRectangle(pen, cx - k * 0.9f, cy - k * 0.9f, k * 1.8f, k * 1.8f);
                        else g.DrawPolygon(pen, new[] { new PointF(cx, cy - k * 1.05f), new PointF(cx + k * 1.05f, cy + k * 0.8f), new PointF(cx - k * 1.05f, cy + k * 0.8f) });
                    }
                    return;
                }
                string ps = m == "LB" ? "L1" : m == "RB" ? "R1" : m == "LT" ? "L2" : m == "RT" ? "R2" : m == "RS" ? "R3" : m == "LS" ? "L3" : m;
                using (var path = Draw.RR(r, m[1] == 'T' ? 5 : r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(Color.FromArgb(70, 62, 104), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(Color.FromArgb(120, 110, 160), a), 1f)) g.DrawPath(pen, path);
                }
                Draw.Center(g, fIcon, ps, C.A(Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
                return;
            }
            if (m.Length == 1)
            {
                var col = m == "A" ? XA : m == "B" ? XB : m == "X" ? XX : XY;
                using (var b = new SolidBrush(C.A(col, a))) g.FillEllipse(b, r);
                Draw.Center(g, fIcon, m, C.A(m == "Y" ? C.Ink : Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
                return;
            }
            float rad = m == "RS" ? r.Height / 2 : (m[1] == 'T' ? 5 : r.Height / 2);
            using (var path = Draw.RR(r, rad))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(70, 62, 104), a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(Color.FromArgb(120, 110, 160), a), 1f)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fIcon, m, C.A(Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
        }

        void DrawGrid(Gfx g, float te)
        {
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            var oldClip = g.Clip;
            g.SetClip(new RectangleF(-EX, GridClipTop, W + 2 * EX, GridBottom - GridClipTop + 8), CombineMode.Intersect);
            float view0 = GridClipTop - 40, view1 = GridBottom + 60;
            for (int i = 0; i < items.Length; i++)
            {
                heartR[i] = RectangleF.Empty;
                if (t > 0 && i == heroItem) continue;
                var it = items[i]; var p = it.P;
                float vis = tileVis[i];
                if (vis < 0.01f) continue;
                float ip = IntroP(SlotOf(i));
                if (ip <= 0) continue;
                float h = tileHover[i];
                var r = TileNow(i);
                if (r.Bottom < view0 || r.Y > view1) continue; // scrolled out of sight
                r.Y += (1 - Draw.EaseOut(ip)) * 22 - h * 2 - te * 10;
                if (h > 0.001f) r = Draw.Grow(r, 1 + 0.03f * h); // only a hovered tile changes size (resizing pictures is slow)
                float a = Math.Min(ip * 2.6f, 1f) * gridA * vis;
                // a see-through picture costs several times a solid one: the last few percent of a fade are
                // invisible, so the tile is simply solid from there (the slide still carries the motion)
                if (a > 0.95f) a = 1f;
                if (a < 0.03f) continue;
                // Coming and going without see-through pictures (a see-through tile costs several times a solid one,
                // and 12 at once is what made switching lag at full screen): a tile grows in from a little smaller,
                // and a leaving one shrinks away. Solid all the way; only the very first and last moments are skipped.
                if (a < 1f && !lite && gridA > 0.99f)
                {
                    float k = Draw.EaseOut(a);
                    if (k < 0.12f) continue;
                    float sc = match[i] ? 0.82f + 0.18f * k : 0.55f + 0.45f * k;
                    r = Draw.Grow(r, sc);
                    a = 1f;
                    quickScale = true; // for these few frames: no shadow, and the fastest resize (nobody sees the difference mid-motion)
                }
                else quickScale = false;

                if (a > 0.97f && !quickScale) DrawShadow(g, r, a, h); // no shadow while a tile fades: one less see-through picture per tile
                if (h > 0.01f)
                {
                    var glowCol = C.A(spinning ? C.Yellow : C.Pink, 0.9f * h * a);
                    using (var gp = Draw.RR(Draw.Grow(r, 1.035f), 15)) using (var gb = new SolidBrush(glowCol)) g.FillPath(gb, gp);
                }

                leavingNow = !match[i];
                if (it.G == null) DrawTile(g, p, r, a);
                else DrawGameTile(g, it, r, a);
                leavingNow = false; quickScale = false;

                // favorite heart: always shown when set, otherwise only on hover
                bool fav = IsFav(it.FavKey);
                float ha = Math.Max(fav ? 1f : 0f, h) * a;
                if (ha > 0.02f && !spinning)
                {
                    float pop = favPop[i];
                    var hr = new RectangleF(r.Right - 34, r.Y + 6, 28, 28);
                    heartR[i] = hr;
                    using (var cb = new SolidBrush(C.A(Color.FromArgb(150, 16, 10, 30), ha))) g.FillEllipse(cb, hr);
                    DrawHeart(g, hr.X + hr.Width / 2, hr.Y + hr.Height / 2 + 0.5f, 7.5f * (1 + 0.45f * (float)Math.Sin(pop * Math.PI)), fav, ha);
                }

                // captions never get wider than the tile's own slot, so neighbors never overlap
                var slotW = tgtW - 4;
                var cap = new RectangleF(r.X + r.Width / 2 - slotW / 2, r.Bottom + 5, slotW, 22);
                if (it.G != null)
                {
                    var capColor = p.Installed ? (h > 0.5f ? C.Yellow : C.Text) : C.Muted;
                    // pack and players only show on the tile you point at (or pick with the controller)
                    // name, with the player count right under it
                    string pl = it.G.PlayersText();
                    // on Recent: when it was last played and for how long, instead of the player count
                    string played = filter == 2 ? PlayedText(it.FavKey, false) : null;
                    var subCol = played != null ? C.Teal : (Fits(it.G) ? C.Muted : C.Pink);
                    if (played != null) pl = played;
                    // always under the tile: games without their own picture show their pack's cover now, not a name card
                    Draw.Center(g, fCaption, Draw.FitText(g, fCaption, it.G.Name, cap.Width), C.A(capColor, a), cap);
                    if (pl.Length > 0) Draw.Center(g, fCaption2, Draw.FitText(g, fCaption2, pl, cap.Width), C.A(subCol, a), new RectangleF(cap.X, cap.Bottom - 2, cap.Width, 18));
                }
                else if (query.Length > 0 && matchGame[i] != null && !nameMatch[i])
                {
                    Draw.Center(g, fCaption, Draw.FitText(g, fCaption, matchGame[i], cap.Width), C.A(C.Yellow, a), cap);
                    Draw.Center(g, fCaption2, "in " + p.Short, C.A(C.Muted, a), new RectangleF(cap.X, cap.Bottom - 2, cap.Width, 18));
                }
                else
                {
                    var capColor = p.Installed ? (h > 0.5f ? C.Yellow : C.Text) : C.Muted;
                    Draw.Center(g, fCaption, Draw.FitText(g, fCaption, p.Short, cap.Width), C.A(capColor, a), cap);
                    string pplayed = filter == 2 ? PlayedText(it.FavKey, false) : null;
                    if (pplayed != null) Draw.Center(g, fCaption2, Draw.FitText(g, fCaption2, (p.Games.Length == 1 ? "Standalone  \u2022  " : "") + pplayed, cap.Width), C.A(C.Teal, a), new RectangleF(cap.X, cap.Bottom - 3, cap.Width, 18));
                    else if (p.Games.Length == 1) Draw.Center(g, fCaption2, "Standalone", C.A(C.Muted, a), new RectangleF(cap.X, cap.Bottom - 3, cap.Width, 18)); // a single game, not a pack
                    if (players > 0 && p.Games.Length > 0)
                    {
                        // how many of the pack's games work for the chosen player count
                        int fit = FitCount(p);
                        string sub = fit == p.Games.Length ? "ALL " + fit + " FIT" : fit + " OF " + p.Games.Length + " FIT";
                        float sw = Draw.W(g, fBadge, sub) + 18;
                        var pr = new RectangleF(r.X + 8, r.Bottom - 28, sw, 20);
                        using (var pp = Draw.RR(pr, 10)) using (var pb = new SolidBrush(C.A(Color.FromArgb(215, 16, 10, 30), a))) g.FillPath(pb, pp);
                        Draw.Center(g, fBadge, sub, C.A(fit == p.Games.Length ? C.Yellow : Color.White, a), pr);
                    }
                }
            }

            // group headings (sorted by pack or category)
            for (int gi = 0; gi < groupHeads.Count; gi++)
            {
                float hy = groupHeads[gi].Value - scroll;
                if (hy < view0 - 40 || hy > view1) continue;
                float ia = IntroP(0) * gridA;
                string label = groupHeads[gi].Key.ToUpperInvariant();
                var col = groupHeads[gi].Key == RecHead ? C.Pink : sortMode == 3 ? GenreColor(groupHeads[gi].Key) : C.Yellow;
                float lx = slotR.Count > 0 ? slotR[0].X : 26;
                using (var b = new SolidBrush(C.A(col, ia))) g.FillEllipse(b, lx, hy + 7, 10, 10);
                Draw.Txt(g, fLabel, label, C.A(C.Text, ia), lx + 18, hy + 3);
                float lw = Draw.W(g, fLabel, label);
                Draw.Txt(g, fCaption2, groupCounts[gi], C.A(C.Muted, ia), lx + 33 + lw, hy + 4);
                float lineX = lx + 45 + lw + Draw.W(g, fCaption2, groupCounts[gi]);
                using (var pen = new Pen(C.A(Color.FromArgb(40, 255, 255, 255), ia), 1)) g.DrawLine(pen, lineX, hy + 12, W - lx, hy + 12);
            }

            g.Clip = oldClip;

            float ms = MaxScroll();
            thumbR = trackR = RectangleF.Empty;
            if (ms > 1 && gridA > 0.01f)
            {
                float trackY = GridY - 4, trackH = GridBottom - GridY;
                float view = GridBottom - GridY;
                float thumbH = Math.Max(40, trackH * view / (view + ms));
                float thumbY = trackY + (trackH - thumbH) * (scroll / ms);
                trackR = new RectangleF(W + EX - 22, trackY, 22, trackH);
                thumbR = new RectangleF(W + EX - 22, thumbY, 22, thumbH);
                float tw = 5 + 4 * thumbHover;
                if (thumbHover > 0.01f)
                    using (var p = Draw.RR(new RectangleF(W + EX - 10 - tw / 2 - 1, trackY, tw + 2, trackH), (tw + 2) / 2))
                    using (var b = new SolidBrush(C.A(Color.FromArgb(25, 255, 255, 255), thumbHover * gridA))) g.FillPath(b, p);
                using (var p = Draw.RR(new RectangleF(W + EX - 10 - tw / 2, thumbY, tw, thumbH), tw / 2))
                using (var b = new SolidBrush(C.A(C.Lerp(C.Muted, C.Yellow, thumbHover), (0.6f + 0.4f * thumbHover) * gridA))) g.FillPath(b, p);
            }

            if (visible.Count == 0)
            {
                string title = "No matches", line;
                if (query.Length > 0) line = "Nothing " + (filter == 1 ? "in your favorites " : filter == 2 ? "you played recently " : "in the collection ") + "matches \u201C" + query + "\u201D" + (players > 0 ? " for " + players + (players == 1 ? " player" : " players") : "");
                else if (gamesView && catSel.Count >= 2 && catAll) { title = "No game has all of those"; line = "Switch to ANY to see games with any of them"; }
                else if (filter == 1 && !AnyFav()) { title = "No favorites yet"; line = "Hover a pack or game and click the heart to add it here"; }
                else if (filter == 2 && prefs.Recent.Count == 0) { title = "Nothing played yet"; line = "Games you start from the launcher show up here"; }
                else if (players > 0)
                {
                    string pc = players + (players == 1 ? " player" : " players");
                    title = filter == 1 ? "No favorites for " + pc : filter == 2 ? "Nothing recent for " + pc : "Nothing for " + pc;
                    line = (filter == 0 ? "Change" : "Try ALL, or change") + " the player count above";
                }
                else line = "Try a different filter";
                Draw.Center(g, fDetailTitle, title, C.A(C.Text, gridA), new RectangleF(0, 300, W, 40));
                Draw.Center(g, fSmall, line, C.A(C.Muted, gridA), new RectangleF(0, 342, W, 24));
            }
        }

        bool AnyFav() { foreach (var it in items) if (it.G == null ? PackHasFav(it) : IsFav(it.FavKey)) return true; return false; }

        static void DrawHeart(Gfx g, float cx, float cy, float s, bool filled, float a)
        {
            using (var path = new GraphicsPath())
            {
                // two round lobes meeting in a point
                path.AddBezier(cx, cy + s, cx - s * 1.9f, cy - s * 0.1f, cx - s * 1.05f, cy - s * 1.45f, cx, cy - s * 0.55f);
                path.AddBezier(cx, cy - s * 0.55f, cx + s * 1.05f, cy - s * 1.45f, cx + s * 1.9f, cy - s * 0.1f, cx, cy + s);
                path.CloseFigure();
                if (filled) using (var b = new SolidBrush(C.A(C.Pink, a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(filled ? C.Pink : Color.White, a), 2f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
        }

        // ---- toolbar: PACKS / GAMES, ALL / FAVORITES / RECENT, players, SURPRISE ME
        float TH(string k) { float v; return toolHover.TryGetValue(k, out v) ? v : 0; }
        static readonly string[] ToolKeys = new[] { "view0", "view1", "f0", "f1", "f2", "minus", "plus", "surprise", "cat", "any", "all" }
            .Concat(GameInfo.BaseTags.Select(x => "t:" + x)).ToArray();
        bool overThumb; string overCatChip;
        float viewVel, filterVel, sortVel, guyJump = -1, sfxHover; bool overSfx;
        // damped spring, stepped in small pieces so it behaves the same at any frame rate; true while moving
        static bool Bouncy(ref float x, ref float v, float target, float dt)
        {
            if (Snap > 100) { bool ch = x != target; x = target; v = 0; return ch; }
            if (Math.Abs(x - target) < 0.001f && Math.Abs(v) < 0.01f) { x = target; v = 0; return false; }
            float rem = Math.Min(dt, 0.1f);
            while (rem > 0)
            {
                float h = Math.Min(rem, 1f / 240f); rem -= h;
                v += ((target - x) * 380f - v * 24f) * h;
                x += v * h;
            }
            return true;
        }
        // hover detail panel
        int infoPending = -1, infoItem = -1; double infoSince; float infoAnim; bool padNav;
        // controller
        int padIndex = -1; double padScanAt; ushort padPrev; bool padConnected;
        Keys padHeld = Keys.None; double padRepeatAt; byte ltPrev, rtPrev; int rxHeld; double rxRepeatAt;

        bool fromPad;
        void PadKey(Keys k)
        {
            var m = Message.Create(Handle, 0x0100, IntPtr.Zero, IntPtr.Zero);
            fromPad = true;
            try { ProcessCmdKey(ref m, k); } finally { fromPad = false; }
        }

        void PollPad(double now)
        {
            if (hiddenForGame || closing || launching) return;
            if (Form.ActiveForm != this) { padHeld = Keys.None; return; } // only the window you are using listens
            Pad.State st;
            if (padIndex < 0)
            {
                if (now < padScanAt) return;
                padScanAt = now + 2000; // looking for a controller is slow, so only every 2 seconds
                for (int i = 0; i < 4; i++) if (Pad.Read(i, out st)) { padIndex = i; padPrev = st.Buttons; padConnected = true; Paths.Trace("controller " + i + " connected"); PadIsSony = DetectSony(); toolCacheKey = null; break; }
                return;
            }
            if (!Pad.Read(padIndex, out st)) { padIndex = -1; padConnected = false; padScanAt = now + 1000; return; }
            ushort b = st.Buttons, pressed = (ushort)(b & ~padPrev), released = (ushort)(padPrev & ~b);
            padPrev = b;
            // directions: d-pad or left stick, repeating while held
            const int dead = 16000;
            Keys dir = Keys.None;
            if ((b & Pad.Up) != 0 || st.LY > dead) dir = Keys.Up;
            else if ((b & Pad.Down) != 0 || st.LY < -dead) dir = Keys.Down;
            else if ((b & Pad.Left) != 0 || st.LX < -dead) dir = Keys.Left;
            else if ((b & Pad.Right) != 0 || st.LX > dead) dir = Keys.Right;
            if (dir != padHeld)
            {
                padHeld = dir;
                if (dir != Keys.None)
                {
                    // nothing picked yet in the grid (just started, or after switching Packs / Games): the first press
                    // only lights up the first tile; it used to also move, landing on the second row
                    bool justPicked = !Detail && !settingsOpen && !oskOpen && !quitAsk && !catOpen && !helpOpen && uiFocus == null && focusTile < 0;
                    PadNav();
                    if (!(justPicked && focusTile >= 0)) PadKey(dir); else Sfx.Play("hover");
                    padRepeatAt = now + 380;
                }
            }
            else if (dir != Keys.None && now >= padRepeatAt) { PadKey(dir); padRepeatAt = now + 110; }
            // right stick scrolls the grid
            // right stick left / right changes the player count (hold to keep stepping)
            int rx = 0;
            bool lbHeld = (st.Buttons & Pad.LB) != 0 && lbDownAt > 0;
            if (!Detail && !settingsOpen && !lbHeld && Math.Abs((int)st.RX) > 20000 && Math.Abs((int)st.RX) > Math.Abs((int)st.RY)) rx = st.RX > 0 ? 1 : -1;
            if (rx != rxHeld) { rxHeld = rx; if (rx != 0) { PadNav(); SetPlayers(players + rx); rxRepeatAt = now + 450; } }
            else if (rx != 0 && now >= rxRepeatAt) { SetPlayers(players + rx); rxRepeatAt = now + 220; }
            if (!Detail && !settingsOpen && rx == 0 && !lbHeld && Math.Abs((int)st.RY) > 9000)
                scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget - st.RY / 32768f * 14f));
            // LB held + right stick up or down: bigger or smaller tiles (hold to keep stepping)
            int rz = !Detail && !settingsOpen && lbHeld && Math.Abs((int)st.RY) > 20000 ? (st.RY > 0 ? 1 : -1) : 0;
            if (rz != rzHeld) { rzHeld = rz; if (rz != 0) { lbUsed = true; PadNav(); ResizeTiles(rz); rzRepeatAt = now + 450; } }
            else if (rz != 0 && now >= rzRepeatAt) { ResizeTiles(rz); rzRepeatAt = now + 260; }
            bool selectWaiting = (selectDownAt > 0 && !selectUsed && (st.Buttons & Pad.Back) != 0) || (startDownAt > 0 && !startUsed && (st.Buttons & Pad.Start) != 0); // SELECT held: keep checking, nothing new is pressed meanwhile
            if (pressed == 0 && released == 0 && !selectWaiting && !(st.LT > 120 && ltPrev <= 120) && !(st.RT > 120 && rtPrev <= 120)) { ltPrev = st.LT; rtPrev = st.RT; return; }
            if (helpOpen && pressed != 0) { ToggleHelp(); startDownAt = 0; ltPrev = st.LT; rtPrev = st.RT; return; }
            if (helpOpen && (released & Pad.Start) != 0) { startDownAt = 0; ltPrev = st.LT; rtPrev = st.RT; return; }
            PadNav();
            if (quitAsk && (pressed & Pad.A) != 0) AnswerQuit(true); // exit box: A leaves, B stays
            else if ((pressed & Pad.A) != 0) PadKey(Keys.Enter);
            if ((pressed & Pad.B) != 0)
            {
                // B on the main screen with nothing left to back out of: offer to leave
                if (!quitAsk && !Detail && !settingsOpen && !spinning && !catOpen && uiFocus == null && query.Length == 0 && !searchFocused) AskQuit();
                else PadKey(Keys.Escape);
            }
            if (oskOpen)
            {
                if ((pressed & Pad.X) != 0) OskPress(OskBack);  // backspace
                if ((pressed & Pad.Y) != 0 && OskText.Length > 0) { OskSet(""); Sfx.Play("tick"); } // clear
                ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if (settingsOpen)
            {
                // LB / RB: General and Catalog, like the tabs on top
                if ((pressed & (Pad.LB | Pad.RB)) != 0 && settingsTab != 2 && !oskOpen)
                {
                    bool fwd = (pressed & Pad.RB) != 0; // General, Library, Stats (and around)
                    int nx = settingsTab == 1 ? (fwd ? 0 : 3) : settingsTab == 0 ? (fwd ? 3 : 1) : (fwd ? 1 : 0);
                    SettingsActivate("tab:" + nx);
                    setFocus = "tab:" + settingsTab; Sfx.Play("tick");
                }
                ltPrev = st.LT; rtPrev = st.RT; return;
            }
            if ((pressed & Pad.Y) != 0) PadKey(Keys.Control | Keys.R);
            if ((pressed & Pad.X) != 0) FavFocused();
            if (quitAsk) { ltPrev = st.LT; rtPrev = st.RT; return; }
            // SELECT: a tap opens search; held for half a second it edits what is highlighted
            if ((pressed & Pad.Back) != 0) { selectDownAt = clock.Elapsed.TotalMilliseconds; selectUsed = false; }
            if ((st.Buttons & Pad.Back) != 0 && !selectUsed && selectDownAt > 0 && clock.Elapsed.TotalMilliseconds - selectDownAt > 500)
            { selectUsed = true; if (!settingsOpen) EditHere(true); }
            if ((released & Pad.Back) != 0 && !selectUsed && selectDownAt > 0 && !oskOpen && !quitAsk) { if (settingsOpen) CloseSettings(); else OpenSettings(); } // SELECT tap: settings
            if ((released & Pad.Back) != 0) selectDownAt = 0;
            // MENU: a tap switches full screen (on release), holding it half a second opens the shortcuts list
            if ((pressed & Pad.Start) != 0) { startDownAt = clock.Elapsed.TotalMilliseconds; startUsed = false; }
            if ((st.Buttons & Pad.Start) != 0 && !startUsed && startDownAt > 0 && clock.Elapsed.TotalMilliseconds - startDownAt > 500) { startUsed = true; if (!helpOpen) ToggleHelp(); }
            if ((released & Pad.Start) != 0) { if (!startUsed && startDownAt > 0) SetFullscreen(!fullscreen); startDownAt = 0; }
            if (Detail && !settingsOpen)
            {
                if ((pressed & Pad.LB) != 0) SwitchPack(-1); // shoulder buttons flip packs on the pack page
                if ((pressed & Pad.RB) != 0) SwitchPack(1);
            }
            if (!Detail)
            {
                // LB acts when let go, so holding it with the right stick can change the tile size instead
                if ((pressed & Pad.LB) != 0) { lbDownAt = clock.Elapsed.TotalMilliseconds; lbUsed = false; }
                if ((released & Pad.LB) != 0) { if (!lbUsed && lbDownAt > 0) SetFilter((filter + 2) % 3); lbDownAt = 0; }
                if ((pressed & Pad.RB) != 0) SetFilter((filter + 1) % 3);
                if (st.LT > 120 && ltPrev <= 120) SetView(false); // LT: packs
                if (st.RT > 120 && rtPrev <= 120) SetView(true);  // RT: games
                if ((pressed & Pad.RS) != 0 && (st.Buttons & Pad.LB) != 0 && lbDownAt > 0) { lbUsed = true; ResizeTiles(0); } // LB + right stick click: automatic tile size
                else if ((pressed & (Pad.LS | Pad.RS)) != 0 && !oskOpen) { if (Detail) Back(); OpenOsk(); } // clicking either stick: search
            }
            ltPrev = st.LT; rtPrev = st.RT;
        }

        double lbDownAt, rzRepeatAt; bool lbUsed; int rzHeld;
        void PadNav()
        {
            if (!padNav) { padNav = true; Cursor = Cursors.Default; hoverTile = -1; overTool = null; overPlay = false; HideMouse(true); }
            hoverTile = -1;
            if (!Detail && uiFocus == null && focusTile < 0 && visible.Count > 0) focusTile = heroItem >= 0 && heroItem < match.Length && match[heroItem] ? heroItem : visible[0];
        }

        // X on a controller: favorite what is selected
        void FavFocused()
        {
            if (Detail)
            {
                var p = packs[sel];
                if (selGame >= 0 && selGame < p.Games.Length)
                {
                    var hr = selGame < chipHeartR.Count ? Mid(chipHeartR[selGame]) : new PointF(-1, -1);
                    ToggleFav(FavKey(p, p.Games[selGame]), hr.X, hr.Y);
                }
                else { var fm = Mid(FavR); ToggleFav(FavKey(p, null), fm.X, fm.Y); detailFavPop = 1f; }
            }
            else if (focusTile >= 0 && focusTile < items.Length)
            {
                var tr = TileNow(focusTile);
                ToggleFav(items[focusTile].FavKey, tr.Right - 20, tr.Y + 20); favPop[focusTile] = 1f;
            }
            else return;
            if (filter == 1) UpdateFilter();
        }

        void Segmented(Gfx g, RectangleF r, string[] labels, string keyPrefix, float pos, float a)
        {
            float seg = r.Width / labels.Length;
            using (var path = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(C.Panel, a))) g.FillPath(b, path);
            var hl = new RectangleF(r.X + 3 + pos * seg, r.Y + 3, seg - 6, r.Height - 6);
            using (var path = Draw.RR(hl, hl.Height / 2)) using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(b, path);
            for (int i = 0; i < labels.Length; i++)
            {
                var cell = new RectangleF(r.X + i * seg, r.Y, seg, r.Height);
                float on = Draw.Clamp01(1 - Math.Abs(pos - i));
                float hv = TH(keyPrefix + i);
                if (hv > 0.01f && on < 0.99f)
                    using (var path = Draw.RR(new RectangleF(cell.X + 3, cell.Y + 3, cell.Width - 6, cell.Height - 6), (cell.Height - 6) / 2))
                    using (var b = new SolidBrush(C.A(Color.FromArgb(40, 255, 255, 255), hv * (1 - on) * a))) g.FillPath(b, path);
                Draw.Center(g, fTool, labels[i], C.A(C.Lerp(C.Lerp(C.Soft, Color.White, hv), C.Ink, on), a), cell);
            }
        }

        // The toolbar rarely changes, so it is drawn once into a picture and reused until something on it moves.
        Bitmap toolCache; string toolCacheKey; double toolCacheAt = -1e9;
        const float ToolTop = ToolY - 8, ToolBottom = Row2Y + Row2H + 6;

        string ToolbarKey(float a)
        {
            var sb = new StringBuilder(160);
            sb.Append(gamesView).Append(viewAnim.ToString("0.000")).Append('|').Append(filterAnim.ToString("0.000")).Append('|').Append(sortAnim.ToString("0.000"))
              .Append('|').Append(players).Append('|').Append(filter).Append('|').Append(sortMode).Append('|').Append(catAll).Append('|').Append(catAnim.ToString("0.00"))
              .Append('|').Append(visible.Count).Append('|').Append(string.Join(",", catSel)).Append('|').Append(a.ToString("0.00")).Append('|').Append(scale).Append('|').Append(EX);
            foreach (var k in ToolKeys) sb.Append('|').Append(TH(k).ToString("0.00"));
            return sb.ToString();
        }

        void DrawToolbar(Gfx g)
        {
            float gridA0 = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float ta0 = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 40) / 320f));
            // cache only the settled toolbar (not while it fades in or out, or while the die tumbles)
            if (lite || spinning || ta0 < 1f || gridA0 < 1f) { DrawToolbarLive(g); return; }
            string key = ToolbarKey(gridA0 * ta0);
            double tnow = clock.Elapsed.TotalMilliseconds;
            if (toolCache != null && key != toolCacheKey && tnow - toolCacheAt < 120) { toolCacheAt = tnow; DrawToolbarLive(g); return; } // mid-animation: no point caching
            if (toolCache == null || key != toolCacheKey)
            {
                toolCacheAt = tnow;
                int w = (int)Math.Ceiling((W + 2 * EX) * scale), h = (int)Math.Ceiling((ToolBottom - ToolTop) * scale);
                if (toolCache == null || toolCache.Width != w || toolCache.Height != h) { if (toolCache != null) toolCache.Dispose(); toolCache = new Bitmap(w, h, PixelFormat.Format32bppPArgb); }
                using (var tg = Gfx.Open(toolCache))
                {
                    tg.Clear(Color.Transparent);
                    tg.SmoothingMode = SmoothingMode.AntiAlias;
                    tg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    tg.InterpolationMode = InterpolationMode.Bilinear;
                    tg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    tg.ScaleTransform(scale, scale);
                    tg.TranslateTransform(EX, -ToolTop);
                    DrawToolbarLive(tg);
                }
                toolCacheKey = key;
            }
            Draw.ImageAt(g, toolCache, -EX, ToolTop, 1);
        }

        void DrawToolbarLive(Gfx g)
        {
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float ta = Draw.EaseOut(Draw.Clamp01((float)(SinceShown - 40) / 320f));
            float a = gridA * ta;
            if (a < 0.01f) return;
            float oy = (1 - ta) * -8;
            var st = g.Save();
            g.TranslateTransform(0, oy);
            Segmented(g, ViewR, new[] { "PACKS", "GAMES" }, "view", viewAnim, a);
            Segmented(g, FilterR, new[] { "ALL", "FAVORITES", "RECENT" }, "f", filterAnim, a);

            // players: - [ANY PLAYERS] +
            using (var path = Draw.RR(PlayersR, PlayersR.Height / 2))
            {
                using (var b = new SolidBrush(C.A(players > 0 ? C.Panel2 : C.Panel, a))) g.FillPath(b, path);
                if (players > 0) using (var pen = new Pen(C.A(C.Yellow, a * 0.9f), 2)) g.DrawPath(pen, path);
            }
            foreach (var key in new[] { "minus", "plus" })
            {
                var br = key == "minus" ? MinusR : PlusR;
                bool enabled = key == "minus" ? players > 0 : players < 16;
                float hv = TH(key);
                using (var b = new SolidBrush(C.A(C.Lerp(Color.FromArgb(50, 255, 255, 255), C.Yellow, hv), a * (enabled ? 1f : 0.4f)))) g.FillEllipse(b, br);
                using (var pen = new Pen(C.A(C.Lerp(Color.White, C.Ink, hv), a * (enabled ? 1f : 0.5f)), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = br.X + br.Width / 2, cy = br.Y + br.Height / 2;
                    g.DrawLine(pen, cx - 5.5f, cy, cx + 5.5f, cy);
                    if (key == "plus") g.DrawLine(pen, cx, cy - 5.5f, cx, cy + 5.5f);
                }
            }
            string pl = players == 0 ? "ANY PLAYERS" : players == 1 ? "1 PLAYER" : players + " PLAYERS";
            Draw.Center(g, fTool, pl, C.A(players > 0 ? C.Yellow : C.Soft, a), new RectangleF(MinusR.Right, PlayersR.Y, PlusR.X - MinusR.Right, PlayersR.Height));

            // surprise me
            {
                float hv = TH("surprise");
                var r = Draw.Grow(SurpriseR, 1 + 0.04f * hv);
                using (var sp = Draw.RR(new RectangleF(r.X, r.Y + 3, r.Width, r.Height), r.Height / 2))
                using (var sb = new SolidBrush(C.A(Color.FromArgb(150, 120, 20, 70), a))) g.FillPath(sb, sp);
                using (var path = Draw.RR(r, r.Height / 2))
                using (var b = new SolidBrush(C.A(C.Lerp(C.Pink, Color.FromArgb(255, 96, 166), hv), a))) g.FillPath(b, path);
                // a die that tumbles while spinning or hovered
                float ang = spinning ? (float)(clock.Elapsed.TotalSeconds * 540 % 360) : hv * 20f;
                float dx = r.X + 24, dy = r.Y + r.Height / 2;
                var dst = g.Save();
                g.TranslateTransform(dx, dy); g.RotateTransform(ang);
                using (var dp = Draw.RR(new RectangleF(-9, -9, 18, 18), 4.5f)) using (var db = new SolidBrush(C.A(Color.White, a))) g.FillPath(db, dp);
                using (var pb = new SolidBrush(C.A(C.Pink, a)))
                    foreach (var pt in new[] { new PointF(-4.5f, -4.5f), new PointF(0, 0), new PointF(4.5f, 4.5f) })
                        g.FillEllipse(pb, pt.X - 1.9f, pt.Y - 1.9f, 3.8f, 3.8f);
                g.Restore(dst);
                Draw.Center(g, fTool, "SURPRISE ME", C.A(Color.White, a), new RectangleF(r.X + 36, r.Y, r.Width - 44, r.Height));
            }
            if (gamesView) { if (ta >= 1f && !lite && !spinning) DrawRow2Cached(g, a); else DrawRow2(g, a); }
            g.Restore(st);
        }

        // the category row only changes when you pick or hover something in it, so it keeps its own picture:
        // switching All / Favorites / Recent then only redraws the pills that move (much less work at 1440p)
        Bitmap row2Cache; string row2Key;
        const float Row2Top = Row2Y - 12;
        void DrawRow2Cached(Gfx g, float a)
        {
            var sb = new StringBuilder(120);
            sb.Append(sortAnim.ToString("0.000")).Append('|').Append(sortMode).Append('|').Append(catAll).Append('|').Append(catAnim.ToString("0.00"))
              .Append('|').Append(visible.Count).Append('|').Append(string.Join(",", catSel)).Append('|').Append(a.ToString("0.00")).Append('|').Append(scale).Append('|').Append(EX);
            foreach (var k in ToolKeys) sb.Append('|').Append(TH(k).ToString("0.00"));
            string key = sb.ToString();
            if (row2Cache == null || key != row2Key)
            {
                int w = (int)Math.Ceiling((W + 2 * EX) * scale), h = (int)Math.Ceiling((ToolBottom - Row2Top) * scale);
                if (row2Cache == null || row2Cache.Width != w || row2Cache.Height != h) { if (row2Cache != null) row2Cache.Dispose(); row2Cache = new Bitmap(w, h, PixelFormat.Format32bppPArgb); }
                using (var tg = Gfx.Open(row2Cache))
                {
                    tg.Clear(Color.Transparent);
                    tg.SmoothingMode = SmoothingMode.AntiAlias;
                    tg.TextRenderingHint = TextRenderingHint.AntiAlias;
                    tg.InterpolationMode = InterpolationMode.Bilinear;
                    tg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    tg.ScaleTransform(scale, scale);
                    tg.TranslateTransform(EX, -Row2Top);
                    DrawRow2(tg, a);
                }
                row2Key = key;
            }
            Draw.ImageAt(g, row2Cache, -EX, Row2Top, 1);
        }

        string CatLabel()
        {
            if (catSel.Count == 0) return "ALL CATEGORIES";
            if (catSel.Count == 1) return catSel[0].ToUpperInvariant();
            string j = catAll ? " + " : " or ";
            if (catSel.Count == 2) return (catSel[0] + j + catSel[1]).ToUpperInvariant();
            return catSel.Count + (catAll ? " CATEGORIES (ALL)" : " CATEGORIES (ANY)");
        }

        static readonly string[] SortNames = { "ALPHABETICAL", "PARTY PACK", "POPULARITY", "CATEGORY" };
        static readonly int[] SortOrder = { 2, 0, 3, 1 }; // menu order: popular, alphabetical, category, pack

        void DrawRow2(Gfx g, float a)
        {
            // category icons, like the Megapicker: pick as many as you like
            var tags = GameInfo.BaseTags;
            for (int i = 0; i < tags.Length; i++)
            {
                var r = TagIconR(i);
                bool on = catSel.Contains(tags[i], StringComparer.OrdinalIgnoreCase);
                float hv = TH("t:" + tags[i]);
                var col = GenreColor(tags[i]);
                var hug = TagHug(i);
                if (on || hv > 0.01f)
                    using (var path = Draw.RR(hug, 12))
                    using (var b = new SolidBrush(C.A(on ? Color.FromArgb(60, col) : Color.FromArgb(28, 255, 255, 255), a * (on ? 1 : hv)))) g.FillPath(b, path);
                if (on) using (var path = Draw.RR(hug, 12)) using (var pen = new Pen(C.A(col, a), 2)) g.DrawPath(pen, path);
                float lift = hv * 2;
                var ic = on ? col : C.Lerp(Color.FromArgb(200, 190, 230), Color.White, hv);
                if (catSel.Count > 0 && !on) ic = C.Lerp(Color.FromArgb(120, 110, 150), Color.White, hv);
                DrawTagIcon(g, tags[i], r.X + r.Width / 2, r.Y + 17 - lift, 11, C.A(ic, a));
                string lbl = tags[i].ToUpperInvariant();
                Draw.Center(g, fIcon, lbl, C.A(on ? Color.White : C.Lerp(C.Soft, Color.White, hv), a * (catSel.Count > 0 && !on ? 0.7f : 1)), new RectangleF(r.X, r.Y + 31, r.Width, 16));
            }
            using (var pen = new Pen(C.A(Color.FromArgb(50, 255, 255, 255), a), 1.5f)) g.DrawLine(pen, TagIconR(10).X - 7, Row2Y + 8, TagIconR(10).X - 7, Row2Y + Row2H - 8);

            // sort menu button
            float hvs = TH("cat");
            using (var path = Draw.RR(CatR, CatR.Height / 2))
            {
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, hvs), a))) g.FillPath(b, path);
                if (catOpen) using (var pen = new Pen(C.A(C.Yellow, a * 0.9f), 2)) g.DrawPath(pen, path);
            }
            string sl = filter == 2 ? "RECENT" : SortNames[sortMode];
            var lc = C.A(C.Lerp(C.Soft, Color.White, hvs), a);
            {
                // a sort mark before the name: three bars getting shorter, with a little down arrow
                float ix = CatR.X + 14, iy = CatR.Y + CatR.Height / 2;
                using (var pen = new Pen(lc, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLine(pen, ix, iy - 5, ix + 9, iy - 5);
                    g.DrawLine(pen, ix, iy, ix + 6, iy);
                    g.DrawLine(pen, ix, iy + 5, ix + 3, iy + 5);
                    g.DrawLine(pen, ix + 13, iy - 6, ix + 13, iy + 5);
                    g.DrawLines(pen, new[] { new PointF(ix + 10.5f, iy + 2.5f), new PointF(ix + 13, iy + 5.5f), new PointF(ix + 15.5f, iy + 2.5f) });
                }
            }
            sl = Draw.FitText(g, fTool, sl, CatR.Width - 14 - 22 - 34);
            Draw.Txt(g, fTool, sl, lc, CatR.X + 14 + 22, CatR.Y + (CatR.Height - fTool.LineH) / 2);
            using (var pen = new Pen(C.A(C.Soft, a), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float cx = CatR.Right - 18, cy = CatR.Y + CatR.Height / 2;
                float f = 1 - 2 * Draw.EaseInOut(catAnim);
                g.DrawLines(pen, new[] { new PointF(cx - 5, cy - 2.5f * f), new PointF(cx, cy + 2.5f * f), new PointF(cx + 5, cy - 2.5f * f) });
            }
            int n = visible.Count(i => !items[i].Rec);
            if (catSel.Count >= 2)
            {
                // with two or more categories picked: games with ANY of them, or only games with ALL of them
                using (var mp = Draw.RR(MatchR, 9.5f)) using (var mb = new SolidBrush(C.A(C.Panel, a))) g.FillPath(mb, mp);
                var onR = new RectangleF(MatchR.X + (catAll ? MatchR.Width / 2 : 0) + 2, MatchR.Y + 2, MatchR.Width / 2 - 4, MatchR.Height - 4);
                using (var mp = Draw.RR(onR, onR.Height / 2)) using (var mb = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(mb, mp);
                Draw.Center(g, fIcon, "ANY", C.A(catAll ? C.Soft : C.Ink, a), new RectangleF(MatchR.X, MatchR.Y, MatchR.Width / 2, MatchR.Height));
                Draw.Center(g, fIcon, "ALL", C.A(catAll ? C.Ink : C.Soft, a), new RectangleF(MatchR.X + MatchR.Width / 2, MatchR.Y, MatchR.Width / 2, MatchR.Height));
                Draw.Right(g, fIcon, n == 1 ? "1 GAME" : n + " GAMES", C.A(C.Soft, a * 0.85f), CatR.Right - 4, Row2Y + 34); // the count stays, beside ANY / ALL
            }
            else Draw.Center(g, fIcon, n == 1 ? "1 GAME" : n + " GAMES", C.A(C.Soft, a * 0.85f), new RectangleF(CatR.X, Row2Y + 31, CatR.Width, 16)); // on the category names' line
        }

        // simple drawn icons for the categories
        // Every icon is drawn the same height and centered on the same middle line: each one is measured once
        // (drawn small off screen, its inked area found), then moved and scaled to fit a common box.
        static readonly Dictionary<string, float[]> tagIconFit = new Dictionary<string, float[]>();
        static void DrawTagIcon(Gfx g, string tag, float cx, float cy, float s, Color col)
        {
            float[] fit;
            if (!tagIconFit.TryGetValue(tag ?? "", out fit))
            {
                fit = new float[] { 0, 0, 1 };
                try
                {
                    const int N = 96; const float S0 = 30;
                    using (var bmp = new Bitmap(N, N, PixelFormat.Format32bppArgb))
                    {
                        using (var bg = Gfx.Open(bmp)) { bg.SmoothingMode = SmoothingMode.AntiAlias; DrawTagIconRaw(bg, tag, N / 2f, N / 2f, S0, Color.White); }
                        int x0 = N, y0 = N, x1 = -1, y1 = -1;
                        var d = bmp.LockBits(new Rectangle(0, 0, N, N), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        var px = new byte[d.Stride * N];
                        Marshal.Copy(d.Scan0, px, 0, px.Length);
                        bmp.UnlockBits(d);
                        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                            if (px[y * d.Stride + x * 4 + 3] > 60) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                        if (x1 > x0 && y1 > y0)
                        {
                            float w = (x1 - x0 + 1) / S0, h = (y1 - y0 + 1) / S0;   // in units of s
                            float k = Math.Min(1.9f / h, 2.15f / w);                // all the same height, very wide ones a bit smaller
                            float mx = ((x0 + x1 + 1) / 2f - N / 2f) / S0, my = ((y0 + y1 + 1) / 2f - N / 2f) / S0;
                            fit = new float[] { -mx * k, -my * k, k };
                        }
                    }
                }
                catch { }
                tagIconFit[tag ?? ""] = fit;
            }
            DrawTagIconRaw(g, tag, cx + fit[0] * s, cy + fit[1] * s, s * fit[2], col);
        }
        static void DrawTagIconRaw(Gfx g, string tag, float cx, float cy, float s, Color col)
        {
            using (var pen = new Pen(col, 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(col))
            {
                switch (tag)
                {
                    case "Drawing": // pencil
                        g.DrawPolygon(pen, new[] { new PointF(cx - s * 0.75f, cy + s * 0.75f), new PointF(cx - s * 0.55f, cy + s * 0.15f), new PointF(cx + s * 0.45f, cy - s * 0.85f),
                            new PointF(cx + s * 0.85f, cy - s * 0.45f), new PointF(cx - s * 0.15f, cy + s * 0.55f) });
                        g.DrawLine(pen, cx - s * 0.55f, cy + s * 0.15f, cx - s * 0.15f, cy + s * 0.55f);
                        break;
                    case "Trivia": // light bulb
                        g.DrawEllipse(pen, cx - s * 0.6f, cy - s * 0.95f, s * 1.2f, s * 1.2f);
                        g.DrawLine(pen, cx - s * 0.32f, cy + s * 0.45f, cx + s * 0.32f, cy + s * 0.45f);
                        g.DrawLine(pen, cx - s * 0.22f, cy + s * 0.8f, cx + s * 0.22f, cy + s * 0.8f);
                        break;
                    case "Deception": // masked eyes
                        using (var path = new GraphicsPath())
                        {
                            path.AddBezier(cx - s, cy - s * 0.35f, cx - s * 0.4f, cy - s * 0.6f, cx + s * 0.4f, cy - s * 0.6f, cx + s, cy - s * 0.35f);
                            path.AddBezier(cx + s, cy - s * 0.35f, cx + s * 0.9f, cy + s * 0.5f, cx + s * 0.3f, cy + s * 0.5f, cx, cy + s * 0.15f);
                            path.AddBezier(cx, cy + s * 0.15f, cx - s * 0.3f, cy + s * 0.5f, cx - s * 0.9f, cy + s * 0.5f, cx - s, cy - s * 0.35f);
                            g.DrawPath(pen, path);
                        }
                        g.FillEllipse(b, cx - s * 0.62f, cy - s * 0.25f, s * 0.42f, s * 0.3f);
                        g.FillEllipse(b, cx + s * 0.2f, cy - s * 0.25f, s * 0.42f, s * 0.3f);
                        break;
                    case "Writing": // a sheet of paper with a folded corner and lines of writing
                        g.DrawLines(pen, new[] { new PointF(cx + s * 0.25f, cy - s * 0.95f), new PointF(cx - s * 0.7f, cy - s * 0.95f), new PointF(cx - s * 0.7f, cy + s * 0.95f),
                            new PointF(cx + s * 0.7f, cy + s * 0.95f), new PointF(cx + s * 0.7f, cy - s * 0.5f), new PointF(cx + s * 0.25f, cy - s * 0.95f),
                            new PointF(cx + s * 0.25f, cy - s * 0.5f), new PointF(cx + s * 0.7f, cy - s * 0.5f) });
                        g.DrawLine(pen, cx - s * 0.35f, cy - s * 0.1f, cx + s * 0.35f, cy - s * 0.1f);
                        g.DrawLine(pen, cx - s * 0.35f, cy + s * 0.25f, cx + s * 0.35f, cy + s * 0.25f);
                        g.DrawLine(pen, cx - s * 0.35f, cy + s * 0.6f, cx + s * 0.1f, cy + s * 0.6f);
                        break;
                    case "Sound": // waveform
                        float[] hs = { 0.3f, 0.7f, 1f, 0.55f, 0.85f, 0.35f };
                        for (int i = 0; i < hs.Length; i++) { float x = cx - s * 0.9f + i * s * 0.36f; g.DrawLine(pen, x, cy - s * hs[i] * 0.85f, x, cy + s * hs[i] * 0.85f); }
                        break;
                    case "Puzzle": // puzzle piece
                        using (var path = new GraphicsPath())
                        {
                            float l = cx - s * 0.75f, t2 = cy - s * 0.55f, r2 = cx + s * 0.75f, bt = cy + s * 0.85f;
                            path.AddLine(l, t2, cx - s * 0.25f, t2);
                            path.AddArc(cx - s * 0.3f, t2 - s * 0.45f, s * 0.6f, s * 0.6f, 160, 220);
                            path.AddLine(cx + s * 0.25f, t2, r2, t2);
                            path.AddLine(r2, t2, r2, cy - s * 0.05f);
                            path.AddArc(r2 - s * 0.15f, cy - s * 0.1f, s * 0.55f, s * 0.55f, 250, 220);
                            path.AddLine(r2, cy + s * 0.4f, r2, bt);
                            path.AddLine(r2, bt, l, bt);
                            path.CloseFigure();
                            g.DrawPath(pen, path);
                        }
                        break;
                    case "Speaking": // megaphone
                        g.DrawPolygon(pen, new[] { new PointF(cx - s * 0.85f, cy - s * 0.3f), new PointF(cx + s * 0.55f, cy - s * 0.85f),
                            new PointF(cx + s * 0.55f, cy + s * 0.85f), new PointF(cx - s * 0.85f, cy + s * 0.3f) });
                        g.DrawLine(pen, cx - s * 0.5f, cy + s * 0.35f, cx - s * 0.35f, cy + s * 0.95f);
                        g.DrawArc(pen, cx + s * 0.55f, cy - s * 0.35f, s * 0.5f, s * 0.7f, -70, 140);
                        break;
                    case "Action": // burst
                        {
                            var pts = new PointF[16];
                            for (int i = 0; i < 16; i++) { double an = i * Math.PI / 8 - Math.PI / 2; float rr = i % 2 == 0 ? s : s * 0.45f; pts[i] = new PointF(cx + (float)Math.Cos(an) * rr, cy + (float)Math.Sin(an) * rr); }
                            g.DrawPolygon(pen, pts);
                        }
                        break;
                    case "Role Play": // pointed hat
                        g.DrawPolygon(pen, new[] { new PointF(cx - s * 0.55f, cy + s * 0.5f), new PointF(cx + s * 0.1f, cy - s), new PointF(cx + s * 0.55f, cy + s * 0.5f) });
                        g.DrawLine(pen, cx - s * 0.95f, cy + s * 0.75f, cx + s * 0.95f, cy + s * 0.75f);
                        g.FillEllipse(b, cx - s * 0.12f, cy - s * 0.05f, s * 0.24f, s * 0.24f);
                        break;
                    case "Strategy": // castle tower
                        g.DrawLines(pen, new[] { new PointF(cx - s * 0.7f, cy + s * 0.9f), new PointF(cx - s * 0.7f, cy - s * 0.8f), new PointF(cx - s * 0.35f, cy - s * 0.8f),
                            new PointF(cx - s * 0.35f, cy - s * 0.5f), new PointF(cx, cy - s * 0.5f), new PointF(cx, cy - s * 0.8f), new PointF(cx + s * 0.35f, cy - s * 0.8f),
                            new PointF(cx + s * 0.35f, cy - s * 0.5f), new PointF(cx + s * 0.7f, cy - s * 0.5f), new PointF(cx + s * 0.7f, cy - s * 0.8f), new PointF(cx + s * 0.7f, cy + s * 0.9f),
                            new PointF(cx - s * 0.7f, cy + s * 0.9f) });
                        g.DrawArc(pen, cx - s * 0.22f, cy + s * 0.2f, s * 0.44f, s * 0.6f, 180, 180);
                        break;
                    case "Solo Play": // one player
                        g.DrawEllipse(pen, cx - s * 0.35f, cy - s * 0.95f, s * 0.7f, s * 0.7f);
                        g.DrawArc(pen, cx - s * 0.75f, cy - s * 0.05f, s * 1.5f, s * 1.6f, 180, 180);
                        break;
                    case "Team Play": // two players
                        g.DrawEllipse(pen, cx - s * 0.95f, cy - s * 0.85f, s * 0.6f, s * 0.6f);
                        g.DrawEllipse(pen, cx + s * 0.35f, cy - s * 0.85f, s * 0.6f, s * 0.6f);
                        g.DrawArc(pen, cx - s * 1.15f, cy - s * 0.05f, s * 1.0f, s * 1.4f, 180, 180);
                        g.DrawArc(pen, cx + s * 0.15f, cy - s * 0.05f, s * 1.0f, s * 1.4f, 180, 180);
                        break;
                    default:
                        g.FillEllipse(b, cx - s * 0.4f, cy - s * 0.4f, s * 0.8f, s * 0.8f);
                        break;
                }
            }
        }

        // sort menu (drawn above the grid)
        void DrawCatPanel(Gfx g)
        {
            catChips.Clear();
            if (catAnim < 0.01f || !gamesView) { catPanelR = RectangleF.Empty; return; }
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float a = Draw.EaseOut(catAnim) * gridA;
            string[] notes = { "by game name", "packs in order, with headings", "critics\u2019 lists, your plays and hearts", "grouped by category" };
            float pw = 250, rowH = 40, pad = 8;
            var pr = new RectangleF(CatR.Right - pw, CatR.Bottom + 8 - (1 - Draw.EaseOut(catAnim)) * 8, pw, pad * 2 + rowH * 4);
            catPanelR = pr;
            DrawShadow(g, pr, a, 0);
            using (var path = Draw.RR(pr, 14))
            {
                using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(Color.FromArgb(60, 255, 255, 255), a), 1.5f)) g.DrawPath(pen, path);
            }
            for (int row = 0; row < 4; row++)
            {
                int i = SortOrder[row];
                var rr = new RectangleF(pr.X + pad, pr.Y + pad + row * rowH, pw - pad * 2, rowH);
                string key = "s" + i;
                catChips.Add(new KeyValuePair<string, RectangleF>(key, rr));
                bool cur = sortMode == i && filter != 2;
                if (overCatChip == key || uiFocus == key || cur)
                    using (var hp = Draw.RR(rr, 10)) using (var hb = new SolidBrush(C.A(cur ? Color.FromArgb(50, 255, 213, 61) : Color.FromArgb(30, 255, 255, 255), a))) g.FillPath(hb, hp);
                Draw.Txt(g, fTool, SortNames[i], C.A(cur ? C.Yellow : Color.White, a), rr.X + 12, rr.Y + 5);
                Draw.Txt(g, fCaption2, notes[i], C.A(C.Muted, a), rr.X + 12, rr.Y + 21);
            }
        }

        // ---- detail panel next to a tile you rest on
        void DrawInfoPanel(Gfx g)
        {
            if (infoItem < 0 || infoItem >= items.Length || infoAnim < 0.01f || !match[infoItem]) return;
            float gridA = 1 - Draw.EaseOut(Draw.Clamp01(t / 0.38f));
            float a = Draw.EaseOut(infoAnim) * gridA;
            var it = items[infoItem]; var p = it.P; var gm = it.G;
            var tr = TileNow(infoItem);
            const float pw = 300, pad = 16;
            float iw = pw - pad * 2;
            // measure
            string title = gm != null ? gm.Name : p.Name;
            var titleLines = WrapTwo(g, fChip, title, iw);
            string desc = gm != null ? gm.Desc : p.Desc;
            float descH = string.IsNullOrEmpty(desc) ? 0 : Draw.MixedHeight(fChipDesc, desc, iw, gm != null ? 60f : 76f);
            float h = pad + titleLines.Count * fChip.LineH + 2 + fCaption2.LineH + 10;
            List<RectangleF> tagR = new List<RectangleF>();
            if (gm != null)
            {
                float x = 0, y = 0;
                foreach (var tg in gm.Tags)
                {
                    float w = Draw.W(g, fBadge, tg.ToUpperInvariant()) + 16;
                    if (x > 0 && x + w > iw) { x = 0; y += 24; }
                    tagR.Add(new RectangleF(x, y, w, 20)); x += w + 6;
                }
                if (tagR.Count > 0) h += y + 20 + 8;
                h += 22 + 10; // players and length pills
            }
            h += descH + 8;
            int lists = gm != null ? GameInfo.CriticLists(gm.Norm) : 0;
            if (lists > 0 || (gm != null && GameInfo.PlayerRank(gm.Norm) > 0)) h += fCaption2.LineH + 4;
            int shownGames = 0;
            if (gm == null && p.Games.Length > 0) { shownGames = Math.Min(p.Games.Length, 6); h += 6 + fLabel.LineH + 4 + shownGames * 20; }
            h += pad - 4;
            // place beside the tile, on whichever side has room
            float px0 = tr.Right + 14;
            if (px0 + pw > W + EX - 12) px0 = tr.X - 14 - pw;
            float slide = (1 - Draw.EaseOut(infoAnim)) * (px0 > tr.X ? -10 : 10);
            float py0 = Math.Max(GridClipTop + 4, Math.Min(tr.Y - 6, GridBottom - h));
            var r = new RectangleF(px0 + slide, py0, pw, h);
            DrawShadow(g, r, a * 0.9f, 0);
            using (var path = Draw.RR(r, 14))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(255, 44, 30, 78), Math.Min(1f, a * 1.6f)))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(Color.FromArgb(70, 255, 255, 255), a), 1.5f)) g.DrawPath(pen, path);
            }
            float cy = r.Y + pad, cx = r.X + pad;
            foreach (var ln in titleLines) { Draw.Txt(g, fChip, ln, C.A(Color.White, a), cx, cy); cy += fChip.LineH; }
            cy += 2;
            Draw.Txt(g, fCaption2, gm != null ? p.Name : (p.Installed ? "Installed" : "Not installed"), C.A(C.Muted, a), cx, cy);
            cy += fCaption2.LineH + 10;
            if (gm != null)
            {
                for (int i = 0; i < tagR.Count; i++)
                {
                    var tg = gm.Tags[i]; var col = GenreColor(tg);
                    var rr = new RectangleF(cx + tagR[i].X, cy + tagR[i].Y, tagR[i].Width, tagR[i].Height);
                    using (var pp = Draw.RR(rr, 10)) using (var pb = new SolidBrush(C.A(col, a))) g.FillPath(pb, pp);
                    Draw.Center(g, fBadge, tg.ToUpperInvariant(), C.A(OnColor(col), a), rr);
                }
                if (tagR.Count > 0) cy += tagR[tagR.Count - 1].Y + 20 + 10;
                // players and length, as two pills on one line (same style and height as the categories)
                float px2 = cx;
                string pls = gm.PMax <= 0 ? "Players not listed" : gm.PlayersText();
                foreach (var pill in new[] { pls, gm.Minutes > 0 ? Game.Duration(gm.Minutes) : null })
                {
                    if (pill == null) continue;
                    bool isPl = pill == pls;
                    float tw = Draw.W(g, fBadge, pill.ToUpperInvariant());
                    var pr = new RectangleF(px2, cy, tw + 36, 22);
                    using (var pp = Draw.RR(pr, 11))
                    {
                        using (var pb = new SolidBrush(C.A(Color.FromArgb(40, 255, 255, 255), a))) g.FillPath(pb, pp);
                        if (isPl && !Fits(gm)) using (var pen = new Pen(C.A(C.Pink, a), 1.5f)) g.DrawPath(pen, pp);
                    }
                    var ic = C.A(isPl && !Fits(gm) ? C.Pink : Color.White, a);
                    if (isPl) DrawTagIcon(g, "Team Play", pr.X + 15, pr.Y + 11, 6.2f, ic);
                    else using (var pen = new Pen(ic, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawEllipse(pen, pr.X + 9, pr.Y + 5, 12, 12);
                        g.DrawLine(pen, pr.X + 15, pr.Y + 8, pr.X + 15, pr.Y + 11);
                        g.DrawLine(pen, pr.X + 15, pr.Y + 11, pr.X + 17.5f, pr.Y + 12.5f);
                    }
                    Draw.Txt(g, fBadge, pill.ToUpperInvariant(), ic, pr.X + 26, pr.Y + (pr.Height - fBadge.LineH) / 2);
                    px2 = pr.Right + 6;
                }
                cy += 22 + 10;
            }
            if (descH > 0) { Draw.MixedBlock(g, fChipDesc, desc, C.A(C.Soft, a), cx, cy, iw, gm != null ? 60f : 76f); cy += descH + 8; }
            {
                int prk = gm != null ? GameInfo.PlayerRank(gm.Norm) : 0;
                string rk = prk > 0 ? "Players rank it #" + prk + " of " + GameInfo.PlayerVoteCount : null;
                string cl = lists > 0 ? lists + " of " + GameInfo.CriticListCount + " critic lists" : null;
                string line = rk != null && cl != null ? rk + "  \u2022  " + cl : rk ?? (cl != null ? "On " + cl : null);
                if (line != null) { Draw.Txt(g, fCaption2, Draw.FitText(g, fCaption2, "\u2605  " + line, iw), C.A(C.Yellow, a), cx, cy); cy += fCaption2.LineH + 4; }
            }
            if (shownGames > 0)
            {
                cy += 6;
                Draw.Txt(g, fLabel, p.Games.Length + (p.Games.Length == 1 ? " GAME" : " GAMES"), C.A(C.Yellow, a), cx, cy);
                cy += fLabel.LineH + 4;
                for (int i = 0; i < shownGames; i++)
                {
                    var pg = p.Games[i];
                    string line = pg.Name + (i == shownGames - 1 && p.Games.Length > shownGames ? "  +" + (p.Games.Length - shownGames) + " more" : "");
                    float ga = Fits(pg) ? 1f : 0.4f;
                    using (var b = new SolidBrush(C.A(GenreColor(pg.Genre), a * ga))) g.FillEllipse(b, cx, cy + 6, 7, 7);
                    Draw.Txt(g, fCaption2, Draw.FitText(g, fCaption2, line, iw - 14), C.A(C.Text, a * ga), cx + 14, cy + 1);
                    cy += 20;
                }
            }
        }

        void ToggleCat(string tag)
        {
            if (tag == "\u0000clear") catSel.Clear();
            else if (tag == "\u0000any" || tag == "\u0000all") { catAll = tag == "\u0000all"; prefs.CatAll = catAll; }
            else if (tag.Length == 2 && tag[0] == 's') { catOpen = false; SetSort(tag[1] - '0'); return; }
            else
            {
                int i = catSel.FindIndex(x => string.Equals(x, tag, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) catSel.RemoveAt(i); else catSel.Add(tag);
            }
            prefs.Categories = new List<string>(catSel); prefs.Save();
            Sfx.Play("click");
            scrollTarget = 0;
            UpdateFilter();
        }

        // ---- game pictures: imported from the Megapicker, or dropped onto a game
        bool importing;
        void StartArtImport(string asar, bool userAsked)
        {
            if (importing) return;
            var names = new List<string>();
            foreach (var p in packs) foreach (var gm in p.Games) names.Add(gm.Name);
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            importing = true;
            var th = new System.Threading.Thread(() =>
            {
                string msg = null;
                try
                {
                    string path = asar ?? MegapickerArt.FindAsar(baseDir);
                    if (path == null) { if (userAsked) msg = "Could not find The Jackbox Megapicker"; }
                    else if (userAsked || MegapickerArt.NeedsImport(path))
                    {
                        int n = MegapickerArt.Import(path, names);
                        Paths.Trace("megapicker art: " + n + " games from " + path);
                        if (asar != null) try { File.WriteAllText(Path.Combine(Paths.Data, "megapicker.txt"), path); } catch { }
                        msg = n > 0 ? "Added pictures for " + n + " games from the Megapicker" : "No game pictures found in that file";
                    }
                }
                catch (Exception ex) { Paths.Log(ex, "megapicker import"); msg = "Could not read the Megapicker pictures"; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        importing = false;
                        if (msg != null && msg.StartsWith("Added"))
                        {
                            artSrc.Clear(); LoadGameArtList(); DropTileImages();
                            MpCatalog.Load();
                            foreach (var pk in packs) foreach (var gm in pk.Games) { GameInfo.Apply(gm); gm.ApplyTags(); }
                            UpdateFilter();
                        }
                        if (msg != null) ShowToast(msg);
                        if (!CheckNewPacks()) { } // a new pack notice (if any) follows the import message
                    }));
                }
                catch { importing = false; }
            });
            th.IsBackground = true; th.Name = "art import";
            th.Start();
        }


        Game GameUnder(Point screen, out int tile)
        {
            tile = -1;
            var pt = Unscale(PointToClient(screen));
            if (settingsOpen) return null;
            if (Detail)
            {
                for (int i = 0; i < chipRects.Count && i < packs[sel].Games.Length; i++) if (chipRects[i].Contains(pt)) return packs[sel].Games[i];
                return null;
            }
            int ti = TileAt(pt);
            if (ti >= 0 && items[ti].G != null) { tile = ti; return items[ti].G; }
            return null;
        }

        // ---- edit in place: F2 (or Ctrl+E) on what the mouse points at, or hold SELECT on what the controller highlights.
        // A pack opens in Catalog, ready to change; a game asks for its picture.
        void EditHere(bool fromPad)
        {
            if (settingsOpen || quitAsk || launching || closing) return;
            Game gm = null; Pack pk = null;
            if (Detail)
            {
                pk = packs[sel];
                int gi = fromPad ? selGame : overChip;
                if (gi >= 0 && gi < pk.Games.Length) gm = pk.Games[gi];
            }
            else
            {
                int ti = fromPad || padNav ? focusTile : hoverTile;
                if (ti < 0 || ti >= items.Length) { Sfx.Play("nope"); ShowToast("Point at a pack or a game first"); return; }
                pk = packs[items[ti].PI];
                if (items[ti].G != null) gm = items[ti].G;
            }
            if (gm != null) { OpenGameEditor(pk, gm); return; }
            if (pk == null) return;
            var e = Entries().FirstOrDefault(x => x.P == pk);
            if (e == null) return;
            OpenSettings();
            settingsTab = 0; controlsShown = false; // the boxes appear when the panel has finished opening
            BeginEdit(e.Key);
            setFocus = padNav ? "f:name" : null;
        }

        void ApplyGameEdits()
        {
            if (prefs.GameEdits == null) prefs.GameEdits = new Dictionary<string, GameEdit>();
            foreach (var p in packs)
                foreach (var g in p.Games) ApplyGameEdit(p, g);
        }
        void ApplyGameEdit(Pack p, Game g)
        {
            GameEdit e;
            bool has = prefs.GameEdits != null && prefs.GameEdits.TryGetValue(FavKey(p, g), out e) ? true : (e = null) != null;
            g.Name = has && !string.IsNullOrEmpty(e.Name) ? e.Name : g.OrigName;
            g.Desc = has && e.Desc != null ? e.Desc : g.OrigDesc;
            g.Tags = has && e.Tags != null && e.Tags.Length > 0 ? e.Tags : g.OrigTags;
            g.Genre = g.Tags.Length > 0 ? g.Tags[0] : g.Genre;
            g.PMin = has && e.PMin > 0 ? e.PMin : g.OrigPMin; g.PMax = has && e.PMax > 0 ? e.PMax : g.OrigPMax; g.Minutes = has && e.Minutes > 0 ? e.Minutes : g.OrigMinutes;
            g.Find = g.Name == g.OrigName ? g.Norm : g.Norm + "|" + Search.Norm(g.Name);
        }

        // ---- the game editor (Ctrl+E / F2 on a game, or hold SELECT): name, picture, categories and description
        static int MinStep(int m) { return m < 60 ? 5 : m < 180 ? 15 : m < 600 ? 30 : 60; }
        Game editGame; Pack editGamePack; List<string> editTags = new List<string>(); int editPMin, editPMax, editMins;
        TextBox tbGName, tbGDesc;
        static readonly string[] EditTagList = { "Drawing", "Trivia", "Deception", "Writing", "Sound", "Puzzle", "Speaking", "Action", "Role Play", "Strategy", "Solo Play", "Team Play" };
        static RectangleF GEPicCard { get { return new RectangleF(ModalR.X + 24, ModalR.Y + 92, 330, 364); } }
        static RectangleF GEInfoCard { get { return new RectangleF(ModalR.X + 366, ModalR.Y + 92, 490, 364); } }
        static RectangleF GEPic { get { var c = GEPicCard; return new RectangleF(c.X + 16, c.Y + 36, 298, 139); } }
        static RectangleF FGName { get { var c = GEInfoCard; return new RectangleF(c.X + 16, c.Y + 34, c.Width - 32, 32); } }
        static RectangleF FGDesc { get { var c = GEInfoCard; return new RectangleF(c.X + 16, c.Y + 102, c.Width - 32, 70); } }
        static RectangleF TagR(int i)
        {
            var c = GEInfoCard; float w = (c.Width - 32 - 3 * 8) / 4;
            return new RectangleF(c.X + 16 + (i % 4) * (w + 8), c.Y + 210 + (i / 4) * 40, w, 32);
        }
        List<KeyValuePair<string, RectangleF>> GameEditButtons()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            Action<string, RectangleF> add = (id, r) => l.Add(new KeyValuePair<string, RectangleF>(id, r));
            add("tab:1", TabR(0)); add("tab:0", TabR(1)); add("tab:3", TabR(2));
            add("f:gname", FGName); add("f:gdesc", FGDesc);
            for (int i = 0; i < EditTagList.Length; i++) add("ge:tag:" + i, TagR(i));
            var pc = GEPicCard;
            add("ge:pic", new RectangleF(pc.X + 16, GEPic.Bottom + 12, 145, 32));
            add("ge:nopic", new RectangleF(pc.X + 169, GEPic.Bottom + 12, 145, 32));
            // players (fewest, most) and length: small minus / plus buttons
            float sy = GEPic.Bottom + 104;
            add("ge:pmin-", new RectangleF(pc.X + 110, sy, 24, 24)); add("ge:pmin+", new RectangleF(pc.X + 166, sy, 24, 24));
            add("ge:pmax-", new RectangleF(pc.X + 222, sy, 24, 24)); add("ge:pmax+", new RectangleF(pc.X + 278, sy, 24, 24));
            add("ge:min-", new RectangleF(pc.X + 110, sy + 32, 24, 24)); add("ge:min+", new RectangleF(pc.X + 166, sy + 32, 24, 24));
            add("ge:cancel", new RectangleF(ModalR.X + 24, ModalR.Y + 508, 110, 34));
            add("ge:orig", new RectangleF(ModalR.X + 142, ModalR.Y + 508, 190, 34));
            add("ge:hide", new RectangleF(ModalR.X + 340, ModalR.Y + 508, 190, 34));
            add("ge:save", new RectangleF(ModalR.X + 856 - 200, ModalR.Y + 508, 200, 34));
            return l;
        }

        // focus a box with the cursor at the end, no text selected (Windows selects all on first focus)
        static void FocusQuiet(TextBox tb)
        {
            tb.Focus();
            tb.SelectionStart = tb.TextLength; tb.SelectionLength = 0;
            tb.BeginInvoke((Action)(() => { if (tb.SelectionLength == tb.TextLength && tb.TextLength > 0) { tb.SelectionStart = tb.TextLength; tb.SelectionLength = 0; } }));
        }

        void OpenGameEditor(Pack p, Game g)
        {
            editGame = g; editGamePack = p;
            editTags = new List<string>(g.Tags);
            editPMin = g.PMin > 0 ? g.PMin : 1; editPMax = g.PMax > 0 ? g.PMax : 8; editMins = g.Minutes > 0 ? g.Minutes : 15;
            if (tbGName == null) return;
            tbGName.Text = g.Name; tbGDesc.Text = g.Desc ?? "";
            if (!settingsOpen) OpenSettings();
            settingsTab = 2; settingsMsg = null; panelSnapStale = true;
            setFocus = padNav ? "f:gname" : null;
            controlsShown = false; // the text boxes appear once the panel has finished opening (no pop)
        }

        bool GameEditAction(string id)
        {
            if (settingsTab != 2 || editGame == null) return false;
            if (id == "f:gname") { OpenOsk(tbGName); return true; }
            if (id == "f:gdesc") { OpenOsk(tbGDesc); return true; }
            if (!id.StartsWith("ge:")) return false;
            var parts = id.Split(':');
            switch (parts[1])
            {
                case "tag":
                    {
                        string t = EditTagList[int.Parse(parts[2])];
                        if (editTags.Contains(t)) { if (editTags.Count > 1) editTags.Remove(t); else { Msg("A game needs at least one category.", false); return true; } }
                        else editTags.Add(t);
                        Sfx.Play("click"); return true;
                    }
                case "pic":
                    using (var d = new OpenFileDialog { Title = "Pick a picture for " + editGame.Name, Filter = "Pictures (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" })
                        if (d.ShowDialog(this) == DialogResult.OK) { SetGameArt(editGame, d.FileName, -1); coverArt.Clear(); thumbs.Clear(); Msg("New picture saved.", true); }
                    return true;
                case "nopic":
                    {
                        int n = 0;
                        try { foreach (var f in Directory.GetFiles(Paths.GameArt)) if (Search.Norm(Path.GetFileNameWithoutExtension(f)) == editGame.Norm) { File.Delete(f); n++; } } catch (Exception ex) { Paths.Log(ex, "remove picture"); }
                        artSrc.Clear(); LoadGameArtList(); DropTileImages(); coverArt.Clear(); thumbs.Clear();
                        Msg(n > 0 ? "Picture removed." : "This game has no picture to remove.", n > 0); return true;
                    }
                case "pmin-": editPMin = Math.Max(1, editPMin - 1); Sfx.Play("tick"); return true;
                case "pmin+": editPMin = Math.Min(editPMax, editPMin + 1); Sfx.Play("tick"); return true;
                case "pmax-": editPMax = Math.Max(editPMin, editPMax - 1); Sfx.Play("tick"); return true;
                case "pmax+": editPMax = Math.Min(100, editPMax + 1); Sfx.Play("tick"); return true;
                // steps grow with the length: 5 minutes up to an hour, then 15, 30, and whole hours past 10 hours
                // (it used to stop at 3 hours, which is too short for games you add that are not party games)
                case "min-": editMins = Math.Max(5, editMins - MinStep(editMins - 1)); Sfx.Play("tick"); return true;
                case "min+": editMins = Math.Min(100 * 60, editMins + MinStep(editMins)); Sfx.Play("tick"); return true;
                case "orig":
                    editPMin = editGame.OrigPMin > 0 ? editGame.OrigPMin : 1; editPMax = editGame.OrigPMax > 0 ? editGame.OrigPMax : 8; editMins = editGame.OrigMinutes > 0 ? editGame.OrigMinutes : 15;
                    tbGName.Text = editGame.OrigName; tbGDesc.Text = editGame.OrigDesc ?? ""; editTags = new List<string>(editGame.OrigTags);
                    Msg("Back to the original. Save to keep it.", true); return true;
                case "hide":
                    {
                        if (prefs.HiddenGames == null) prefs.HiddenGames = new List<string>();
                        string hk = FavKey(editGamePack, editGame);
                        bool now = !prefs.HiddenGames.Contains(hk);
                        if (now) prefs.HiddenGames.Add(hk); else prefs.HiddenGames.Remove(hk);
                        prefs.Save(); Sfx.Play("click");
                        if (gamesView) { RebuildItems(true); UpdateFilter(); }
                        Msg(now ? editGame.Name + " is hidden from Games. It stays on its pack's page." : editGame.Name + " shows in Games again.", true);
                        return true;
                    }
                case "cancel": editGame = null; settingsTab = 1; CloseSettings(); return true;
                case "save": SaveGameEdit(); return true;
            }
            return true;
        }

        bool GameHidden() { return editGame != null && prefs.HiddenGames != null && prefs.HiddenGames.Contains(FavKey(editGamePack, editGame)); }
        void SaveGameEdit()
        {
            var g = editGame; var p = editGamePack;
            string name = tbGName.Text.Trim(), desc = tbGDesc.Text.Trim().Replace("\r\n", " ").Replace("\n", " ");
            if (name.Length == 0) { Msg("The game needs a name.", false); return; }
            var e = new GameEdit
            {
                Name = name == g.OrigName ? null : name,
                Desc = desc == (g.OrigDesc ?? "") ? null : desc,
                Tags = editTags.SequenceEqual(g.OrigTags) ? null : editTags.ToArray(),
                PMin = editPMin == g.OrigPMin ? 0 : editPMin, PMax = editPMax == g.OrigPMax ? 0 : editPMax, Minutes = editMins == g.OrigMinutes ? 0 : editMins
            };
            if (prefs.GameEdits == null) prefs.GameEdits = new Dictionary<string, GameEdit>();
            string key = FavKey(p, g);
            if (e.Name == null && e.Desc == null && e.Tags == null && e.PMin == 0 && e.PMax == 0 && e.Minutes == 0) prefs.GameEdits.Remove(key); else prefs.GameEdits[key] = e;
            prefs.Save();
            ApplyGameEdit(p, g);
            DropTileImages(); UpdateFilter();
            string nm = g.Name;
            editGame = null; settingsTab = 1; CloseSettings();
            Sfx.Play("favon"); ShowToast("Saved changes to " + nm);
        }

        void DrawGameEdit(Gfx g, float a)
        {
            var eg = editGame; if (eg == null) return;
            var gb = GameEditButtons().ToDictionary(kv => kv.Key, kv => kv.Value);
            Action<RectangleF, string> card = (r, title) =>
            {
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = new SolidBrush(C.A(Color.FromArgb(36, 27, 68), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(Color.FromArgb(58, 48, 98), a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.Txt(g, fLabel, title, C.A(C.Yellow, a), r.X + 16, r.Y + 10);
            };
            // picture
            var pc = GEPicCard; card(pc, "PICTURE");
            var pr = GEPic;
            if (HasArt(eg)) DrawThumb(g, eg.Norm, pr, a);
            else
            {
                // no picture of its own: the pack cover stands in (as on its tile), and says so
                bool drew = false;
                try
                {
                    var cv = editGamePack != null ? CoverSmall(editGamePack) : null;
                    if (cv != null)
                    {
                        var st = g.Save();
                        using (var p = Draw.RR(pr, 8)) g.SetClip(p, CombineMode.Intersect);
                        float sa = (float)cv.Width / cv.Height, da = pr.Width / pr.Height;
                        var sr = sa > da ? new RectangleF((cv.Width - cv.Height * da) / 2, 0, cv.Height * da, cv.Height) : new RectangleF(0, (cv.Height - cv.Width / da) / 2, cv.Width, cv.Width / da);
                        using (var ia = new ImageAttributes()) { Gfx.SetAlpha(ia, a); g.DrawImage(cv, new[] { new PointF(pr.X, pr.Y), new PointF(pr.Right, pr.Y), new PointF(pr.X, pr.Bottom) }, sr, GraphicsUnit.Pixel, ia); }
                        var strip = new RectangleF(pr.X, pr.Bottom - 26, pr.Width, 26);
                        using (var b = new SolidBrush(C.A(Color.FromArgb(200, 12, 8, 24), a))) g.FillRectangle(b, strip);
                        Draw.Center(g, fCaption2, "Using the pack cover", C.A(C.Soft, a), strip);
                        g.Restore(st);
                        drew = true;
                    }
                }
                catch { }
                if (!drew)
                {
                    using (var p = Draw.RR(pr, 8)) using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, p);
                    Draw.Center(g, fSmall, "No picture yet", C.A(C.Muted, a), pr);
                }
            }
            Btn(g, "ge:pic", gb["ge:pic"], "CHOOSE", false, a);
            Btn(g, "ge:nopic", gb["ge:nopic"], "REMOVE", false, a);
            float iy = gb["ge:pic"].Bottom + 20;
            Draw.Txt(g, fCaption2, "IN", C.A(C.Muted, a), pc.X + 16, iy);
            Draw.Fit(g, fSmall, editGamePack.Name, C.A(Color.White, a), pc.X + 16, iy + 16, pc.Width - 32);
            Action<string, string> step = (id, sym) =>
            {
                var r = gb[id]; float hv; if (!btnHover.TryGetValue(id, out hv)) btnHover[id] = hv = 0;
                using (var b = new SolidBrush(C.A(C.Lerp(Color.FromArgb(62, 54, 92), Color.FromArgb(92, 82, 135), hv), a))) g.FillEllipse(b, r);
                Draw.Center(g, fBadge, sym, C.A(Color.White, a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
            };
            float sy0 = gb["ge:pmin-"].Y;
            Draw.Txt(g, fSmall, "Players", C.A(C.Soft, a), pc.X + 16, sy0 + 3);
            step("ge:pmin-", "-"); step("ge:pmin+", "+"); step("ge:pmax-", "-"); step("ge:pmax+", "+");
            Draw.Center(g, fChip, editPMin.ToString(), C.A(Color.White, a), new RectangleF(gb["ge:pmin-"].Right, sy0, 32, 24));
            Draw.Center(g, fCaption2, "to", C.A(C.Muted, a), new RectangleF(gb["ge:pmin+"].Right, sy0, 32, 24));
            Draw.Center(g, fChip, editPMax.ToString(), C.A(Color.White, a), new RectangleF(gb["ge:pmax-"].Right, sy0, 32, 24));
            Draw.Txt(g, fSmall, "Length", C.A(C.Soft, a), pc.X + 16, sy0 + 35);
            step("ge:min-", "-"); step("ge:min+", "+");
            bool inHours = editMins >= 60;
            string lenNum = inHours ? (editMins % 60 == 0 ? (editMins / 60).ToString() : (editMins / 60.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)) : editMins.ToString();
            Draw.Center(g, fChip, lenNum, C.A(Color.White, a), new RectangleF(gb["ge:min-"].Right, sy0 + 32, 32, 24));
            Draw.Txt(g, fCaption2, inHours ? (editMins == 60 ? "hour, about" : "hours, about") : "minutes, about", C.A(C.Muted, a), gb["ge:min+"].Right + 8, sy0 + 37);

            // details
            var ic = GEInfoCard; card(ic, "NAME");
            Field(g, FGName, tbGName, a);
            Draw.Txt(g, fLabel, "DESCRIPTION", C.A(C.Yellow, a), ic.X + 16, ic.Y + 78);
            Field(g, FGDesc, tbGDesc, a);
            Draw.Txt(g, fLabel, "CATEGORIES", C.A(C.Yellow, a), ic.X + 16, ic.Y + 186);
            Draw.Txt(g, fCaption2, "pick one or more; the first one is its main category", C.A(C.Muted, a), ic.X + 16 + Draw.W(g, fLabel, "CATEGORIES") + 8, ic.Y + 188);
            for (int i = 0; i < EditTagList.Length; i++)
            {
                string t = EditTagList[i]; bool on = editTags.Contains(t);
                var r = TagR(i);
                float h; if (!btnHover.TryGetValue("ge:tag:" + i, out h)) btnHover["ge:tag:" + i] = h = 0;
                var col = GenreColor(t);
                using (var p = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(on ? col : C.Lerp(C.Panel2, Color.FromArgb(64, 52, 108), h), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(on ? col : C.Lerp(Color.FromArgb(90, 80, 130), col, h), a), 1.3f)) g.DrawPath(pen, p);
                }
                DrawTagIcon(g, t, r.X + 18, r.Y + r.Height / 2, 6.5f, C.A(on ? OnColor(col) : C.Soft, a));
                Draw.Center(g, fBadge, t.ToUpperInvariant(), C.A(on ? OnColor(col) : C.Soft, a), new RectangleF(r.X + 26, r.Y + 0.5f, r.Width - 30, r.Height));
                if (on && editTags[0] == t) using (var b = new SolidBrush(C.A(Color.White, a))) g.FillEllipse(b, r.Right - 12, r.Y + 4, 6, 6); // the main one
            }
            Btn(g, "ge:cancel", gb["ge:cancel"], "CANCEL", false, a);
            Btn(g, "ge:orig", gb["ge:orig"], "BACK TO ORIGINAL", false, a);
            Btn(g, "ge:hide", gb["ge:hide"], GameHidden() ? "SHOW IN GAMES" : "HIDE FROM GAMES", false, a);
            Btn(g, "ge:save", gb["ge:save"], "SAVE CHANGES", true, a);
        }

        static bool IsPicture(string f)
        {
            string e = Path.GetExtension(f).ToLowerInvariant();
            return e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".bmp" || e == ".gif" || e == ".webp";
        }

        protected override void OnDragEnter(DragEventArgs e) { base.OnDragEnter(e); OnDragOver(e); }

        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);
            e.Effect = DragDropEffects.None;
            var files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
            if (files == null || files.Length == 0) return;
            if (files[0].EndsWith(".asar", StringComparison.OrdinalIgnoreCase)) { e.Effect = DragDropEffects.Copy; return; }
            int tile; var gm = GameUnder(new Point(e.X, e.Y), out tile);
            hoverTile = tile;
            if (gm != null && IsPicture(files[0])) e.Effect = DragDropEffects.Copy;
        }

        protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;
            if (files[0].EndsWith(".asar", StringComparison.OrdinalIgnoreCase)) { StartArtImport(files[0], true); return; }
            int tile; var gm = GameUnder(new Point(e.X, e.Y), out tile);
            if (gm == null || !IsPicture(files[0])) return;
            SetGameArt(gm, files[0], tile);
        }

        // a game's own picture (its "header"): saved into data\games, cut to the tile shape
        void SetGameArt(Game gm, string file, int tile)
        {
            try
            {
                // saved as the game's own picture, cut to the tile shape
                using (var src = Image.FromFile(file))
                using (var outB = new Bitmap(920, 430, PixelFormat.Format24bppRgb))
                {
                    using (var g = Gfx.Open(outB))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float sa = (float)src.Width / src.Height, da = 920f / 430f;
                        var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                         : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                        g.DrawImage(src, new Rectangle(0, 0, 920, 430), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel);
                    }
                    string safe = string.Join("_", gm.Name.Split(Path.GetInvalidFileNameChars()));
                    foreach (var old in Directory.GetFiles(Paths.GameArt))
                        if (Search.Norm(Path.GetFileNameWithoutExtension(old)) == gm.Norm) try { File.Delete(old); } catch { }
                    outB.Save(Path.Combine(Paths.GameArt, safe + ".png"), ImageFormat.Png);
                }
                artSrc.Clear(); LoadGameArtList(); DropTileImages();
                if (tile >= 0) favPop[tile] = 1f;
                Sfx.Play("favon");
                ShowToast("New picture for " + gm.Name);
            }
            catch (Exception ex) { Paths.Log(ex, "drop picture"); Sfx.Play("nope"); ShowToast("That picture could not be opened"); }
        }

        // ---- new packs: Jackbox lists them in the Megapicker before you add them here
        List<MpCatalog.P> NewPacks()
        {
            var have = new HashSet<string>();
            var names = new HashSet<string>();
            foreach (var p in packs) { var id = SteamInfo.AppId(p.Steam ?? ""); if (id != null) have.Add(id); names.Add(Search.Norm(p.Name)); }
            foreach (var c in custom) { var id = SteamInfo.AppId(c.Steam ?? ""); if (id != null) have.Add(id); } // hidden ones count as known too
            // only packs newer than the newest one you already have (so older packs you do not own stay quiet)
            var known = MpCatalog.Packs.Where(x => have.Contains(x.SteamId)).Select(x => x.Release).ToList();
            DateTime newest = known.Count > 0 ? known.Max() : DateTime.MinValue;
            return MpCatalog.Packs.Where(x => x.Type == "pack" && x.Release <= DateTime.UtcNow && x.Release > newest && !have.Contains(x.SteamId)
                && !names.Contains(Search.Norm(x.Title)) && !names.Contains(Search.Norm("The " + x.Title)))
                .OrderByDescending(x => x.Release).ToList();
        }

        bool CheckNewPacks()
        {
            var fresh = NewPacks().Where(x => !prefs.NotifiedPacks.Contains(x.SteamId)).ToList();
            if (fresh.Count == 0) return false;
            foreach (var x in fresh) prefs.NotifiedPacks.Add(x.SteamId);
            prefs.Save();
            var t = new Timer { Interval = 2600 }; // after any other message
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                ShowToast(fresh.Count == 1 ? fresh[0].Title + " is out: open Settings to add it" : fresh.Count + " new packs are out: open Settings to add them");
            };
            t.Start();
            return true;
        }

        // Settings opens with the next new pack already filled in: games from the Megapicker,
        // description and header from Steam, and its folder if it sits next to the launcher.
        void PrefillNewPack()
        {
            if (editKey != null || editingPack != null) return;
            if (tbName.Text.Trim().Length > 0 || tbSteam.Text.Trim().Length > 0 || tbGames.Text.Trim().Length > 0) return;
            var np = NewPacks().FirstOrDefault();
            if (np == null) return;
            tbSteam.Text = "https://store.steampowered.com/app/" + np.SteamId;
            tbName.Text = np.Title.StartsWith("Jackbox", StringComparison.OrdinalIgnoreCase) ? "The " + np.Title : np.Title; // Steam's style of the name
            var games = MpCatalog.GamesOf(np.Id);
            if (games.Count > 0) tbGames.Text = string.Join("\r\n", games.Select(x => x.Title + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + SteamInfo.OneLiner(x.Desc))).ToArray());
            try
            {
                // look for its folder next to the launcher: a folder holding "<pack name>.exe"
                string want1 = Search.Norm(np.Title), want2 = Search.Norm("The " + np.Title);
                foreach (var dir in Directory.GetDirectories(baseDir))
                {
                    var exe = Catalog.FindExeSure(dir);
                    if (exe == null) continue;
                    string en = Search.Norm(Path.GetFileNameWithoutExtension(exe));
                    if (en == want1 || en == want2) { tbFolder.Text = Path.GetDirectoryName(exe); tbExe.Text = exe; break; }
                }
            }
            catch { }
            newPackPrefill = np.Title;
            FetchSteam();
        }
        string newPackPrefill;

        void ShowToast(string text) { FullFor(); toast = text; toastUntil = clock.Elapsed.TotalMilliseconds + 2200; }

        void DrawToast(Gfx g)
        {
            if (toast == null) return;
            double now = clock.Elapsed.TotalMilliseconds;
            float a = Draw.Clamp01((float)(toastUntil + 400 - now) / 400f) * Draw.Clamp01((float)(now - (toastUntil - 2200)) / 160f);
            float w = Draw.W(g, fSmall, toast) + 40;
            var r = new RectangleF((W - w) / 2, H - 92 + (1 - a) * 10, w, 36);
            using (var path = Draw.RR(r, 18))
            {
                using (var b = new SolidBrush(C.A(C.Panel2, a * 0.97f))) g.FillPath(b, path);
                using (var pen = new Pen(C.A(C.Yellow, a), 2)) g.DrawPath(pen, path);
            }
            Draw.Center(g, fSmall, toast, C.A(C.Text, a), r);
        }

        Bitmap shadowSprite;
        const float ShPad = 14;
        float shadowW = -1;
        static readonly bool IsMono = Type.GetType("Mono.Runtime") != null;
        void DrawShadow(Gfx g, RectangleF r, float a, float lift)
        {
            if (lite) return;
            if (shadowSprite != null && Math.Abs(shadowW - tgtW) > 0.01f) { shadowSprite.Dispose(); shadowSprite = null; }
            if (shadowSprite == null)
            {
                float bw = tgtW, bh = tgtW * 215f / 460f;
                shadowW = tgtW;
                shadowSprite = new Bitmap((int)((bw + ShPad * 2) * scale), (int)((bh + ShPad * 2) * scale), PixelFormat.Format32bppPArgb);
                using (var sg = Gfx.Open(shadowSprite))
                {
                    sg.SmoothingMode = SmoothingMode.AntiAlias;
                    sg.ScaleTransform(scale, scale);
                    for (int s = 6; s >= 1; s--)
                        using (var sp = Draw.RR(new RectangleF(ShPad - s, ShPad + 2 + s * 1.2f, bw + s * 2, bh + s), 14 + s))
                        using (var sb = new SolidBrush(Color.FromArgb(20, 0, 0, 0))) sg.FillPath(sb, sp);
                }
            }
            float sx = r.Width / shadowW, sy = r.Height / (shadowW * 215f / 460f);
            if (Math.Abs(sx - 1) < 0.002f && Math.Abs(sy - 1) < 0.002f && lift < 0.001f)
            {
                Draw.ImageAt(g, shadowSprite, r.X - ShPad, r.Y - ShPad, a); // tile at rest: plain copy, no resampling
                return;
            }
            var dest = new RectangleF(r.X - ShPad * sx, r.Y - ShPad * sy + lift * 3, r.Width + ShPad * 2 * sx, r.Height + ShPad * 2 * sy);
            if (a >= 0.99f) { g.DrawImage(shadowSprite, dest); return; }
            using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                g.DrawImage(shadowSprite, Rectangle.Round(dest), 0, 0, shadowSprite.Width, shadowSprite.Height, GraphicsUnit.Pixel, ia);
            }
        }

        // ---- prepared tile images
        readonly Dictionary<Pack, Bitmap> tileImgs = new Dictionary<Pack, Bitmap>();
        // the "ADDED" badge only shows until the launcher is restarted
        readonly HashSet<string> addedThisSession = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        float tileImgW = -1;

        // Pictures for the last few tile sizes are kept: packs and games, All, Favorites and Recent can each have
        // their own size now, and remaking every picture on each switch is what made switching lag at full screen.
        readonly Dictionary<float, Dictionary<Pack, Bitmap>> tileBank = new Dictionary<float, Dictionary<Pack, Bitmap>>();
        readonly Dictionary<float, Dictionary<string, Bitmap>> gameBank = new Dictionary<float, Dictionary<string, Bitmap>>();
        readonly List<float> tileBankOrder = new List<float>(), gameBankOrder = new List<float>();
        Dictionary<Pack, Bitmap> tilePrev; Dictionary<string, Bitmap> gamePrev; // last size's pictures, stretched in while new ones are made
        static float WKey(float w) { return (float)Math.Round(w, 1); }

        void SwapBank<K>(Dictionary<K, Bitmap> cur, ref float curW, float newW, Dictionary<float, Dictionary<K, Bitmap>> bank, List<float> order, ref Dictionary<K, Bitmap> prev)
        {
            if (curW >= 0 && cur.Count > 0)
            {
                var keep = new Dictionary<K, Bitmap>(cur);
                bank[WKey(curW)] = keep; order.Remove(WKey(curW)); order.Add(WKey(curW));
                prev = keep;
            }
            cur.Clear();
            Dictionary<K, Bitmap> found;
            if (bank.TryGetValue(WKey(newW), out found))
            {
                foreach (var kv in found) cur[kv.Key] = kv.Value;
                bank.Remove(WKey(newW)); order.Remove(WKey(newW));
                if (prev == found) prev = null;
            }
            while (order.Count > 3)
            {
                var old = bank[order[0]];
                foreach (var b in old.Values) b.Dispose();
                if (prev == old) prev = null;
                bank.Remove(order[0]); order.RemoveAt(0);
            }
            curW = newW;
        }

        bool quickScale; // a tile growing in or shrinking away: resized the fastest way
        bool leavingNow; // set while a tile that is fading out is drawn
        static Bitmap AnyPicture<K>(Dictionary<float, Dictionary<K, Bitmap>> bank, Dictionary<K, Bitmap> prev, Dictionary<K, Bitmap> stale, K key)
        {
            Bitmap b;
            if (prev != null && prev.TryGetValue(key, out b)) return b;
            foreach (var d in bank.Values) if (d.TryGetValue(key, out b)) return b;
            return stale.TryGetValue(key, out b) ? b : null;
        }

        void ClearBanks()
        {
            foreach (var d in tileBank.Values) foreach (var b in d.Values) b.Dispose();
            foreach (var d in gameBank.Values) foreach (var b in d.Values) b.Dispose();
            tileBank.Clear(); gameBank.Clear(); tileBankOrder.Clear(); gameBankOrder.Clear();
            tilePrev = null; gamePrev = null;
        }

        void DropTileImages()
        {
            ClearBanks();
            // the old pictures are kept for a moment: while the new ones are made a few per frame, the
            // old ones are stretched into place, so switching to full screen never stalls on 60 pictures at once
            foreach (var b in staleTileImgs.Values) b.Dispose();
            staleTileImgs.Clear();
            foreach (var kv in tileImgs) staleTileImgs[kv.Key] = kv.Value;
            tileImgs.Clear();
            foreach (var b in staleGameImgs.Values) b.Dispose();
            staleGameImgs.Clear();
            foreach (var kv in gameImgs) staleGameImgs[kv.Key] = kv.Value;
            gameImgs.Clear();
            DropCoverArt();
        }
        readonly Dictionary<Pack, Bitmap> staleTileImgs = new Dictionary<Pack, Bitmap>();
        readonly Dictionary<string, Bitmap> staleGameImgs = new Dictionary<string, Bitmap>();
        int buildsThisFrame; bool buildsPending;
        const int BuildsPerFrame = 3;

        // pictures for tiles are made from a smaller copy of each piece of art, loaded once and kept
        // (decoding a big PNG from disk every time the tile size changes was the slowest part of a frame)
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Bitmap> artSrc =
            new System.Collections.Concurrent.ConcurrentDictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        internal static Bitmap LoadArtSource(string path)
        {
            Bitmap b;
            if (artSrc.TryGetValue(path, out b)) return b;
            try
            {
                using (var tmp = Image.FromFile(path))
                {
                    int w = Math.Min(tmp.Width, 760), h = Math.Max(1, (int)Math.Round((double)tmp.Height * w / tmp.Width));
                    b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (var g = Gfx.Open(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(tmp, new Rectangle(0, 0, w, h));
                    }
                }
            }
            catch (Exception ex) { Paths.Log(ex, "game art " + path); return null; }
            return artSrc.GetOrAdd(path, b);
        }
        static Bitmap SmallCopy(Image src)
        {
            int w = Math.Min(src.Width, 760), h = Math.Max(1, (int)Math.Round((double)src.Height * w / src.Width));
            var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var g = Gfx.Open(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, new Rectangle(0, 0, w, h)); }
            return b;
        }
        readonly Dictionary<Pack, Bitmap> coverSmall = new Dictionary<Pack, Bitmap>();
        Bitmap CoverSmall(Pack p)
        {
            Bitmap b;
            if (!coverSmall.TryGetValue(p, out b) || b == null) { b = SmallCopy(p.Cover); coverSmall[p] = b; }
            return b;
        }
        // loads every game picture in the background at start, so the first full screen switch is quick too
        void PreloadArt()
        {
            var paths = gameArt.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var th = new System.Threading.Thread(() => { foreach (var path in paths) { try { LoadArtSource(path); } catch { } } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
        }
        bool OverBudget() { return buildsThisFrame >= BuildsPerFrame; }

        // ---- game tiles: the user's own picture from data\games, or one made from the pack cover
        readonly Dictionary<string, Bitmap> gameImgs = new Dictionary<string, Bitmap>();
        Dictionary<string, string> gameArt = new Dictionary<string, string>();
        float gameImgW = -1;

        void LoadGameArtList()
        {
            gameArt = new Dictionary<string, string>();
            try
            {
                var dirs = new List<string> { Paths.GameArt };
                if (Directory.Exists(MegapickerArt.ArtDir)) dirs.Add(MegapickerArt.ArtDir); // your own pictures win
                foreach (var dir in dirs)
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") continue;
                        string key = Search.Norm(Path.GetFileNameWithoutExtension(f));
                        if (key.Length > 0 && !gameArt.ContainsKey(key)) gameArt[key] = f;
                    }
            }
            catch { }
        }

        bool HasArt(Game g) { return gameArt.ContainsKey(g.Norm); }

        // every built-in category has its own color; your own categories get one from the palette
        static readonly Dictionary<string, Color> tagColors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase)
        {
            {"Drawing", Color.FromArgb(255, 138, 61)}, {"Trivia", Color.FromArgb(255, 200, 40)}, {"Deception", Color.FromArgb(229, 72, 77)},
            {"Writing", Color.FromArgb(61, 145, 255)}, {"Sound", Color.FromArgb(199, 125, 255)}, {"Puzzle", Color.FromArgb(43, 200, 182)},
            {"Speaking", Color.FromArgb(74, 210, 120)}, {"Action", Color.FromArgb(244, 63, 94)}, {"Role Play", Color.FromArgb(155, 92, 255)},
            {"Strategy", Color.FromArgb(132, 204, 22)}, {"Solo Play", Color.FromArgb(56, 189, 248)}, {"Team Play", Color.FromArgb(255, 79, 163)},
        };
        static Color GenreColor(string genre)
        {
            Color c;
            if (genre != null && tagColors.TryGetValue(genre, out c)) return c;
            int h = 0; foreach (var ch in genre ?? "") h = h * 31 + ch;
            return C.Chips[(h & 0x7fffffff) % C.Chips.Length];
        }
        // dark text on light colors, white text on dark ones
        static Color OnColor(Color c) { return (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) > 165 ? C.Ink : Color.White; }

        Bitmap GameTileImage(Item it)
        {
            if (Math.Abs(gameImgW - tgtW) > 0.01f) SwapBank(gameImgs, ref gameImgW, tgtW, gameBank, gameBankOrder, ref gamePrev);
            Bitmap bmp;
            if (gameImgs.TryGetValue(it.Key, out bmp)) return bmp;
            if (leavingNow) return AnyPicture(gameBank, gamePrev, staleGameImgs, it.Key);
            if (OverBudget()) { buildsPending = true; if (gamePrev != null && gamePrev.TryGetValue(it.Key, out bmp)) return bmp; return staleGameImgs.TryGetValue(it.Key, out bmp) ? bmp : null; } // null: a plain card for a frame or two
            buildsThisFrame++;
            var p = it.P; var gm = it.G;
            float lw = tgtW, lh = tgtW * 215f / 460f;
            int w = Math.Max(1, (int)Math.Round(lw * scale)), h = Math.Max(1, (int)Math.Round(lh * scale));
            Image art = null;
            string artPath;
            if (gameArt.TryGetValue(gm.Norm, out artPath)) art = LoadArtSource(artPath); // kept in memory, not disposed here
            bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Gfx.Open(scaled))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        var src = art ?? CoverSmall(p);
                        // fill the tile, cropping whatever does not fit the shape
                        float sa = (float)src.Width / src.Height, da = (float)w / h;
                        var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                         : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                        using (var ia = new ImageAttributes())
                        {
                            ia.SetWrapMode(WrapMode.TileFlipXY);
                            sg.DrawImage(src, new Rectangle(0, 0, w, h), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    using (var g = Gfx.Open(bmp))
                    using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = TextRenderingHint.AntiAlias;
                        using (var path = Draw.RR(new RectangleF(0, 0, w, h), 12 * scale)) g.FillPath(tb, path);
                        g.ScaleTransform(scale, scale);
                        var r = new RectangleF(0, 0, lw, lh);
                        if (!string.IsNullOrEmpty(gm.Genre))
                        {
                            // its picture (or, without one, its pack's cover as is): keep the category visible on it
                            var col = GenreColor(gm.Genre);
                            string gl = gm.Genre.ToUpperInvariant();
                            float gw = Draw.W(g, fBadge, gl) + 18;
                            var pr = new RectangleF(10, 10, gw, 20);
                            using (var sp = Draw.RR(new RectangleF(pr.X, pr.Y + 1.5f, pr.Width, pr.Height), 10)) using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, sp);
                            using (var pp = Draw.RR(pr, 10)) using (var pb = new SolidBrush(col)) g.FillPath(pb, pp);
                            Draw.Center(g, fBadge, gl, OnColor(col), pr);
                        }
                        if (!p.Installed)
                        {
                            using (var op = Draw.RR(r, 12)) using (var ob = new SolidBrush(Color.FromArgb(150, 16, 10, 30))) g.FillPath(ob, op);
                            Badge(g, "NOT INSTALLED", r.Width / 2, r.Height / 2, 1);
                        }
                    }
                }
            }
            finally { }
            gameImgs[it.Key] = bmp;
            return bmp;
        }

        // splits text into at most two lines that fit, shortening the second one if needed
        static List<string> WrapTwo(Gfx g, TF tf, string s, float maxW)
        {
            var res = new List<string>();
            if (Draw.W(g, tf, s) <= maxW) { res.Add(s); return res; }
            var words = s.Split(' ');
            string line = "";
            int i = 0;
            for (; i < words.Length; i++)
            {
                string tryLine = line.Length == 0 ? words[i] : line + " " + words[i];
                if (Draw.W(g, tf, tryLine) > maxW && line.Length > 0) break;
                line = tryLine;
            }
            res.Add(Draw.FitText(g, tf, line, maxW));
            if (i < words.Length) res.Add(Draw.FitText(g, tf, string.Join(" ", words, i, words.Length - i), maxW));
            return res;
        }

        void DrawGameTile(Gfx g, Item it, RectangleF r, float a)
        {
            var img = GameTileImage(it);
            if (img == null && leavingNow) return;
            if (img == null)
            {
                var col = GenreColor(it.G.Genre);
                using (var path = Draw.RR(r, 12))
                using (var lg = Gfx.Lin(new RectangleF(r.X - 1, r.Y, r.Width + 2, r.Height), C.A(C.Lerp(col, C.Panel, 0.55f), a), C.A(C.Panel, a), LinearGradientMode.Horizontal)) g.FillPath(lg, path);
                return;
            }
            float baseW = tgtW, baseH = tgtW * 215f / 460f;
            if (Math.Abs(r.Width - baseW) < 0.05f && Math.Abs(r.Height - baseH) < 0.05f && img.Width == (int)Math.Round(baseW * scale)) { Draw.ImageAt(g, img, r.X, r.Y, a); return; }
            var im = g.InterpolationMode;
            g.InterpolationMode = quickScale ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            if (a >= 0.998f) g.DrawImage(img, r);
            else using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                var pts = new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) };
                g.DrawImage(img, pts, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, ia);
            }
            g.InterpolationMode = im;
        }

        Bitmap TileImage(Pack p)
        {
            if (Math.Abs(tileImgW - tgtW) > 0.01f) SwapBank(tileImgs, ref tileImgW, tgtW, tileBank, tileBankOrder, ref tilePrev);
            Bitmap bmp;
            if (tileImgs.TryGetValue(p, out bmp)) return bmp;
            if (leavingNow) return AnyPicture(tileBank, tilePrev, staleTileImgs, p);
            if (OverBudget() && tilePrev != null && tilePrev.TryGetValue(p, out bmp)) { buildsPending = true; return bmp; }
            if (OverBudget() && staleTileImgs.TryGetValue(p, out bmp)) { buildsPending = true; return bmp; }
            buildsThisFrame++;
            float lw = tgtW, lh = tgtW * 215f / 460f;
            int w = Math.Max(1, (int)Math.Round(lw * scale)), h = Math.Max(1, (int)Math.Round(lh * scale));
            bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (var sg = Gfx.Open(scaled))
                {
                    sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    sg.DrawImage(CoverSmall(p), new Rectangle(0, 0, w, h));
                }
                using (var g = Gfx.Open(bmp))
                using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    using (var path = Draw.RR(new RectangleF(0, 0, w, h), 12 * scale)) g.FillPath(tb, path);
                    g.ScaleTransform(scale, scale);
                    var r = new RectangleF(0, 0, lw, lh);
                    if (!p.Installed)
                    {
                        using (var op = Draw.RR(r, 12)) using (var ob = new SolidBrush(Color.FromArgb(150, 16, 10, 30))) g.FillPath(ob, op);
                        Badge(g, "NOT INSTALLED", r.Width / 2, r.Height / 2, 1);
                    }
                    else if (p.Custom && addedThisSession.Contains(p.Name)) Badge(g, "ADDED", r.Right - 34, 18, 1);
                }
            }
            tileImgs[p] = bmp;
            return bmp;
        }

        void DrawTile(Gfx g, Pack p, RectangleF r, float a)
        {
            var img = TileImage(p);
            if (img == null) return; // a leaving tile with no picture at hand: it is gone a moment early
            float baseW = tgtW, baseH = tgtW * 215f / 460f;
            if (Math.Abs(r.Width - baseW) < 0.05f && Math.Abs(r.Height - baseH) < 0.05f && img.Width == (int)Math.Round(baseW * scale)) { Draw.ImageAt(g, img, r.X, r.Y, a); return; } // exact size: plain copy
            var im = g.InterpolationMode;
            g.InterpolationMode = quickScale ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            if (a >= 0.998f) g.DrawImage(img, r);
            else using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                var pts = new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) };
                g.DrawImage(img, pts, new RectangleF(0, 0, img.Width, img.Height), GraphicsUnit.Pixel, ia);
            }
            g.InterpolationMode = im;
        }

        // ---- particles: confetti for a surprise pick, little hearts for a new favorite
        class Particle { public float X, Y, VX, VY, Rot, VR, Life, Max, Size; public Color Col; public int Kind; }
        readonly List<Particle> parts = new List<Particle>();

        void Confetti(float x, float y, int n, float spread)
        {
            if (lite) n /= 3;
            var cols = new[] { C.Yellow, C.Pink, C.Purple, C.Teal, C.Orange, Color.White };
            for (int i = 0; i < n; i++)
            {
                double ang = -Math.PI / 2 + (rng.NextDouble() - 0.5) * spread;
                float sp = 260 + (float)rng.NextDouble() * 420;
                parts.Add(new Particle { X = x, Y = y, VX = (float)Math.Cos(ang) * sp, VY = (float)Math.Sin(ang) * sp, Rot = (float)rng.NextDouble() * 360,
                    VR = (float)(rng.NextDouble() - 0.5) * 900, Max = 1.4f + (float)rng.NextDouble() * 0.9f, Size = 5 + (float)rng.NextDouble() * 5, Col = cols[rng.Next(cols.Length)], Kind = 0 });
            }
        }

        void HeartBurst(float x, float y)
        {
            for (int i = 0; i < 9; i++)
            {
                double ang = -Math.PI / 2 + (rng.NextDouble() - 0.5) * 2.4;
                float sp = 90 + (float)rng.NextDouble() * 120;
                parts.Add(new Particle { X = x, Y = y, VX = (float)Math.Cos(ang) * sp, VY = (float)Math.Sin(ang) * sp, Rot = (float)(rng.NextDouble() - 0.5) * 40,
                    VR = 0, Max = 0.7f + (float)rng.NextDouble() * 0.3f, Size = 4 + (float)rng.NextDouble() * 3, Col = rng.Next(3) == 0 ? C.Yellow : C.Pink, Kind = 1 });
            }
        }

        bool UpdateParticles(float dt)
        {
            if (parts.Count == 0) return false;
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.Life += dt;
                if (p.Life >= p.Max) { parts.RemoveAt(i); continue; }
                float drag = p.Kind == 0 ? 1.6f : 2.5f;
                p.VX -= p.VX * drag * dt; p.VY -= p.VY * drag * dt;
                p.VY += (p.Kind == 0 ? 620 : -60) * dt; // confetti falls, hearts float up
                p.X += p.VX * dt; p.Y += p.VY * dt; p.Rot += p.VR * dt;
            }
            return true;
        }

        void DrawParticles(Gfx g)
        {
            foreach (var p in parts)
            {
                float a = Draw.Clamp01((p.Max - p.Life) / 0.35f);
                if (p.Kind == 1) { DrawHeart(g, p.X, p.Y, p.Size, true, a); continue; }
                var st = g.Save();
                g.TranslateTransform(p.X, p.Y); g.RotateTransform(p.Rot);
                float flip = (float)Math.Abs(Math.Cos(p.Rot * 0.05)); // confetti flutters
                using (var b = new SolidBrush(C.A(p.Col, a))) g.FillRectangle(b, -p.Size / 2, -p.Size * 0.3f * flip, p.Size, p.Size * 0.6f * flip + 0.6f);
                g.Restore(st);
            }
        }

        // the pack page cover, made once at its exact size on screen with smooth scaling (stretching the
        // picture as a pattern looked blocky when blown up, like 2.25 times at 1440p full screen)
        readonly Dictionary<string, Bitmap> bigCovers = new Dictionary<string, Bitmap>();
        void DrawCover(Gfx g, Pack p, RectangleF r, float rad)
        {
            int w = (int)Math.Round(r.Width * scale), h = (int)Math.Round(r.Height * scale);
            if (Math.Abs(r.Width - CoverR.Width) < 0.5f && Math.Abs(r.Height - CoverR.Height) < 0.5f && p.Cover != null)
            {
                string key = CoverKey(p) + "|" + w + "|" + p.Cover.GetHashCode();
                Bitmap bmp;
                if (!bigCovers.TryGetValue(key, out bmp))
                {
                    if (bigCovers.Count > 6) { foreach (var x in bigCovers.Values) x.Dispose(); bigCovers.Clear(); }
                    bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                    using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                    {
                        using (var sg = Gfx.Open(scaled))
                        {
                            sg.InterpolationMode = InterpolationMode.HighQualityBicubic; sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); sg.DrawImage(p.Cover, new Rectangle(0, 0, w, h), 0, 0, p.Cover.Width, p.Cover.Height, GraphicsUnit.Pixel, ia); }
                        }
                        using (var bg = Gfx.Open(bmp))
                        using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                        using (var path = Draw.RR(new RectangleF(0, 0, w, h), rad * scale))
                        { bg.SmoothingMode = SmoothingMode.AntiAlias; bg.FillPath(tb, path); }
                    }
                    bigCovers[key] = bmp;
                }
                Draw.ImageAt(g, bmp, r.X, r.Y, 1);
                return;
            }
            var b = p.Brush;
            b.ResetTransform();
            b.TranslateTransform(r.X, r.Y);
            b.ScaleTransform(r.Width / p.Cover.Width, r.Height / p.Cover.Height);
            using (var path = Draw.RR(r, rad)) g.FillPath(b, path);
        }

        void Badge(Gfx g, string text, float cx, float cy, float a)
        {
            float w = Draw.W(g, fBadge, text);
            var r = new RectangleF(cx - w / 2 - 11, cy - 12, w + 22, 24);
            using (var p = Draw.RR(r, r.Height / 2)) using (var b = new SolidBrush(C.A(C.Pink, a))) g.FillPath(b, p);
            Draw.Center(g, fBadge, text, C.A(Color.White, a), r);
        }

        void DrawDetail(Gfx g, float te)
        {
            var p = packs[sel];
            float ca = Draw.Clamp01((t - 0.42f) / 0.58f);
            float ce = Draw.EaseOut(ca);

            // back button
            {
                var r = BackR; r.X -= (1 - ce) * 20;
                using (var path = Draw.RR(r, r.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(backHover > 0.01f ? C.Panel2 : C.Panel, C.Yellow, backSel), ce))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.Lerp(C.Muted, C.Yellow, backHover), ce), 2)) g.DrawPath(pen, path);
                }
                Draw.Center(g, fLabel, gamesView ? "\u2039  ALL GAMES" : "\u2039  ALL PACKS", C.A(C.Lerp(C.Lerp(C.Soft, C.Yellow, backHover), C.Ink, backSel), ce), r);
            }

            // right column
            float ox = (1 - ce) * 34;
            float x = RightX + ox;
            {
                // a name too long for the line slides along (after a short pause) instead of being cut with "..."
                float tw = Draw.W(g, fDetailTitle, p.Name), avail = RightW - 50;
                if (tw <= avail || prefs.LessMotion) Draw.Fit(g, fDetailTitle, p.Name, C.A(C.Text, ce), x + 1, 104 + RDY, avail); // +1: lines up with the description
                else
                {
                    double ms = clock.Elapsed.TotalMilliseconds - titleStart - 1200;
                    if (titleFor != p.Name) { titleFor = p.Name; titleStart = clock.Elapsed.TotalMilliseconds; ms = -1; }
                    float off = PingPong(ms, tw - avail + 4, 55, 1400);
                    var clip = new RectangleF(x - 2, 100 + RDY, avail + 4, fDetailTitle.LineH + 10);
                    var st = g.Save(); g.SetClip(clip, CombineMode.Intersect);
                    Draw.Txt(g, fDetailTitle, p.Name, C.A(C.Text, ce), x + 1 - off, 104 + RDY);
                    g.Restore(st);
                    Dirty(clip);
                }
            }
            {
                // favorite the whole pack
                bool fav = IsFav(FavKey(p, null));
                var fr = FavR; fr.X += ox;
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, favHover), ce))) g.FillEllipse(b, fr);
                if (favHover > 0.01f) using (var pen = new Pen(C.A(C.Pink, ce * favHover), 2)) g.DrawEllipse(pen, fr);
                DrawHeart(g, fr.X + fr.Width / 2, fr.Y + fr.Height / 2 + 0.5f, 8.5f * (1 + 0.45f * (float)Math.Sin(detailFavPop * Math.PI)), fav, ce);
            }
            float descH = Draw.MixedHeight(fDesc, p.Desc, RightW, 100f);
            Draw.MixedBlock(g, fDesc, p.Desc, C.A(C.Soft, ce), x, 150 + RDY, RightW, 100f);
            float listY = 150 + RDY + descH + 14;
            bool solo = IsStandalone(p);
            if (solo) DrawSoloInfo(g, p.Games[0], x, listY, ce);
            int nHid = solo ? 0 : HiddenCount(p);
            int nShown = showHiddenRows ? p.Games.Length : p.Games.Length - nHid;
            if (!solo) Draw.Txt(g, fLabel, nShown == 0 ? "GAMES IN THIS PACK" : nShown == 1 ? "1 GAME IN THIS PACK" : nShown + " GAMES IN THIS PACK", C.A(C.Yellow, ce), x, listY);
            float fitRight = x + RightW;
            hidToggleR = RectangleF.Empty;
            if (nHid > 0)
            {
                // the way back to hidden games: shows them on this page (faded, marked Hidden) or tucks them away again
                string ht = (showHiddenRows ? "HIDE " : "SHOW ") + nHid + " HIDDEN";
                float tw2 = Draw.W(g, fBadge, ht) + 18;
                var tr = new RectangleF(x + RightW - tw2, listY - 3, tw2, 20);
                hidToggleR = new RectangleF(RightX + RightW - tw2, tr.Y, tw2, tr.Height);
                bool on = overHidToggle || detailFocus == "hid";
                using (var tp = Draw.RR(tr, 10))
                {
                    using (var tb = new SolidBrush(C.A(on ? C.Yellow : Color.FromArgb(62, 54, 92), ce))) g.FillPath(tb, tp);
                }
                Draw.Center(g, fBadge, ht, C.A(on ? C.Ink : C.Soft, ce), new RectangleF(tr.X, tr.Y + 0.5f, tr.Width, tr.Height));
                fitRight = tr.X - 12;
            }
            else if (detailFocus == "hid") detailFocus = null;
            if (players > 0 && p.Games.Length > 0 && !solo)
                Draw.Right(g, fCaption2, FitCount(p) + " of " + p.Games.Length + " fit " + players + (players == 1 ? " player" : " players"), C.A(C.Muted, ce), fitRight, listY + 1);

            string q = Search.Norm(query);
            const float chipH = 54, chipGap = 7;
            bool packHasArt = p.Games.Any(HasArt);
            chipRects.Clear(); chipHeartR.Clear();
            if (p.Games.Length == 0)
                Draw.Txt(g, fSmall, "No game list was added for this pack.", C.A(C.Muted, ce), x, listY + 28);
            int vrow = -1;
            for (int i = 0; i < (solo ? 0 : p.Games.Length); i++)
            {
                if (!RowShown(p, i)) { chipRects.Add(RectangleF.Empty); chipHeartR.Add(RectangleF.Empty); continue; } // hidden: not on the page
                vrow++;
                float gp = Draw.EaseBack(Draw.Clamp01((t - 0.5f - vrow * 0.07f) / 0.36f));
                if (gp <= 0) { chipRects.Add(RectangleF.Empty); chipHeartR.Add(RectangleF.Empty); continue; }
                float ga = Draw.Clamp01(gp);
                var game = p.Games[i];
                var r = new RectangleF(x + (1 - gp) * 40, listY + 24 + vrow * (chipH + chipGap), RightW, chipH);
                chipRects.Add(new RectangleF(RightX, r.Y, RightW, chipH));
                chipHeartR.Add(new RectangleF(RightX + RightW - 38, r.Y + (chipH - 30) / 2, 30, 30));
                float ch = i < chipHover.Length ? chipHover[i] : 0;
                r.X -= ch * 4;
                var col = C.Chips[i % C.Chips.Length];
                bool picked = i == selGame;
                bool hit = picked || (q.Length > 0 && game.Find.Contains(q));
                if (!Fits(game) && !picked) ga *= 0.42f; // does not fit the chosen player count
                bool hiddenRow = RowHidden(p, game);
                if (hiddenRow && !picked && ch < 0.5f) ga *= 0.38f; // hidden from Games: faded here, still playable
                using (var path = Draw.RR(r, 12))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(hit ? C.Panel2 : C.Panel, Color.FromArgb(58, 46, 100), ch), ga))) g.FillPath(b, path);
                    if (hit || ch > 0.01f) using (var pen = new Pen(C.A(C.Lerp(C.Yellow, col, hit ? 0 : 1), ga * Math.Max(hit ? 1 : 0, ch)), 2)) g.DrawPath(pen, path);
                }
                // a little picture of the game when the pack has any (with its number on it); otherwise the number square
                float txl = 54;
                if (packHasArt)
                {
                    var th = new RectangleF(r.X + 8, r.Y + 7, 72, chipH - 14);
                    if (HasArt(game)) DrawThumb(g, game.Norm, th, ga);
                    else using (var tp = Draw.RR(th, 8)) using (var tb = new SolidBrush(C.A(C.Lerp(col, C.Panel, 0.35f), ga))) g.FillPath(tb, tp);
                    var nb2 = new RectangleF(th.X + 3, th.Y + 3, 17, 17);
                    using (var np = Draw.RR(nb2, 5)) using (var nb = new SolidBrush(C.A(col, ga))) g.FillPath(nb, np);
                    Draw.Center(g, fBadge, (vrow + 1).ToString(), C.A(col == C.Yellow ? C.Ink : Color.White, ga), new RectangleF(nb2.X, nb2.Y + 0.5f, nb2.Width, nb2.Height));
                    txl = 90;
                }
                else
                {
                    var num = new RectangleF(r.X + 10, r.Y + (chipH - 32) / 2, 32, 32);
                    using (var np = Draw.RR(num, 9)) using (var nb = new SolidBrush(C.A(col, ga))) g.FillPath(nb, np);
                    Draw.Center(g, fNum, (vrow + 1).ToString(), C.A(col == C.Yellow ? C.Ink : Color.White, ga), num);
                }
                // right side: game info, which turns into a PLAY button on hover
                // players and length on the top line; every category as a little colored pill on the second
                string meta = game.PlayersText()
                              + (game.Minutes > 0 ? (game.PMax > 0 ? "  \u2022  " : "") + Game.Duration(game.Minutes) : "");
                // on Recent: the players stay, and when it was last played takes the length's place
                long lastT = 0; string rowPlayed = filter == 2 && prefs.LastPlayed != null && prefs.LastPlayed.TryGetValue(FavKey(p, game), out lastT) ? AgoText(lastT) : null;
                if (rowPlayed != null) meta = (game.PMax > 0 ? game.PlayersText() + "  \u2022  " : "") + rowPlayed;
                float metaW = meta.Length > 0 ? Draw.W(g, fCaption2, meta) : 0;
                float rightW = Math.Max(metaW, 96);
                const float heartW = 34;
                Draw.Fit(g, fChip, game.Name, C.A(hit ? C.Yellow : C.Text, ga), r.X + txl, r.Y + 7, r.Width - txl - 12 - rightW - 10 - heartW);
                float pillsX = r.Right - 14 - heartW;
                {
                    var tags = hiddenRow ? new[] { "Hidden" } : (game.Tags ?? new string[0]); // a hidden game says so instead of its categories
                    for (int ti = tags.Length - 1; ti >= 0; ti--)
                    {
                        string lbl = tags[ti].ToUpperInvariant();
                        float pw = Draw.W(g, fBadge, lbl) + 12;
                        if (pillsX - pw < r.X + txl + 110) break; // keep room for the description
                        var pr = new RectangleF(pillsX - pw, r.Y + 30, pw, 16);
                        var pc = hiddenRow ? Color.FromArgb(90, 82, 120) : GenreColor(tags[ti]);
                        using (var pp = Draw.RR(pr, 8)) using (var pb = new SolidBrush(C.A(pc, ga * 0.9f))) g.FillPath(pb, pp);
                        Draw.Center(g, fBadge, lbl, C.A(OnColor(pc), ga), new RectangleF(pr.X, pr.Y + 0.5f, pr.Width, pr.Height));
                        pillsX -= pw + 4;
                    }
                }
                {
                    // a description too long for its row slides along (on the row you point at or picked), so all of it can be read
                    float dx0 = r.X + txl, avail = pillsX - 8 - dx0;
                    string desc = game.Desc ?? "";
                    float dw = desc.Length > 0 ? Draw.W(g, fChipDesc, desc) : 0;
                    bool active = (i == overChip || ch > 0.05f || i == selGame) && !prefs.LessMotion && ga > 0.99f; // starts the moment the mouse is on the row
                    if (dw > avail && active)
                    {
                        if (descRow != i) { descRow = i; descStart = clock.Elapsed.TotalMilliseconds; }
                        double ms = clock.Elapsed.TotalMilliseconds - descStart - 300; // a 0.3 second pause, then it runs
                        float off = PingPong(ms, dw - avail + 16, 62, 1200);
                        var clipR = new RectangleF(dx0, r.Y + 26, avail, chipH - 28);
                        var st = g.Save();
                        g.SetClip(clipR, CombineMode.Intersect);
                        var dc = C.A(C.Soft, ga * 0.9f);
                        Draw.Txt(g, fChipDesc, desc, dc, dx0 - off, r.Y + 29);
                        // soft edges: the text fades in and out instead of being cut
                        var bgc = C.Lerp(hit ? C.Panel2 : C.Panel, Color.FromArgb(58, 46, 100), ch);
                        const float fe = 14;
                        if (off > 0.5f)
                            using (var lb = Gfx.Lin(new RectangleF(dx0 - 1, clipR.Y, fe + 2, clipR.Height), bgc, Color.FromArgb(0, bgc), LinearGradientMode.Horizontal))
                                g.FillRectangle(lb, dx0, clipR.Y, fe, clipR.Height);
                        using (var rb = Gfx.Lin(new RectangleF(dx0 + avail - fe - 1, clipR.Y, fe + 2, clipR.Height), Color.FromArgb(0, bgc), bgc, LinearGradientMode.Horizontal))
                            g.FillRectangle(rb, dx0 + avail - fe, clipR.Y, fe, clipR.Height);
                        g.Restore(st);
                        descDirty = clipR; Dirty(clipR); // asks for the next frame right here (the title does the same)
                    }
                    else
                    {
                        if (descRow == i && !active) descRow = -1;
                        Draw.Fit(g, fChipDesc, desc, C.A(C.Soft, ga * 0.9f), dx0, r.Y + 29, avail);
                    }
                }
                if (meta.Length > 0 && ch < 0.99f) Draw.Right(g, fCaption2, meta, C.A(rowPlayed != null ? C.Teal : C.Muted, ga * (1 - ch)), r.Right - 14 - heartW, r.Y + 9);
                {
                    bool gfav = IsFav(FavKey(p, game));
                    float hov = i == overChipHeart ? 1f : 0f;
                    float hx = r.Right - 23, hy = r.Y + chipH / 2;
                    if (hov > 0) using (var hb = new SolidBrush(C.A(Color.FromArgb(50, 255, 255, 255), ga))) g.FillEllipse(hb, hx - 15, hy - 15, 30, 30);
                    DrawHeart(g, hx, hy + 0.5f, 7f, gfav, ga * (gfav || hov > 0 ? 1f : 0.55f));
                }
                if (ch > 0.01f && p.Installed)
                {
                    string label = game.LaunchPath != null ? "PLAY" : "OPEN PACK";
                    float lw = Draw.W(g, fBadge, label) + (game.LaunchPath != null ? 34 : 22);
                    var pr = new RectangleF(r.Right - 12 - heartW - lw, r.Y + 6, lw, 22);
                    using (var pp = Draw.RR(pr, 11)) using (var pb = new SolidBrush(C.A(C.Yellow, ga * ch))) g.FillPath(pb, pp);
                    if (game.LaunchPath != null)
                    {
                        Draw.Txt(g, fBadge, label, C.A(C.Ink, ga * ch), pr.X + 11, pr.Y + (pr.Height - fBadge.LineH) / 2);
                        float tx0 = pr.Right - 17, cy = pr.Y + pr.Height / 2;
                        using (var tp = new GraphicsPath())
                        {
                            tp.AddPolygon(new[] { new PointF(tx0, cy - 5), new PointF(tx0 + 8, cy), new PointF(tx0, cy + 5) });
                            using (var tb = new SolidBrush(C.A(C.Ink, ga * ch))) g.FillPath(tb, tp);
                        }
                    }
                    else Draw.Center(g, fBadge, label, C.A(C.Ink, ga * ch), pr);
                }
            }

            // play button
            {
                float pa = Draw.EaseBack(Draw.Clamp01((t - 0.55f) / 0.45f));
                var r = PlayR; r.Y += (1 - pa) * 26;
                float a = Draw.Clamp01(pa);
                float h = Math.Max(playHover, detailFocus == null && padNav ? 1f : 0f);
                float sec = (float)clock.Elapsed.TotalSeconds;
                const float rad = 16, rim = 9;
                if (p.Installed)
                {
                    r.Y -= 3 * h;
                    using (var sp = Draw.RR(new RectangleF(r.X, r.Y + 6 + 3 * h, r.Width, r.Height), rad))
                    using (var sb = new SolidBrush(C.A(Color.FromArgb(179, 138, 28), a))) g.FillPath(sb, sp);
                    using (var path = Draw.RR(r, rad)) using (var b = new SolidBrush(C.A(Color.FromArgb(190, 128, 18), a))) g.FillPath(b, path);
                    var face = new RectangleF(r.X + rim, r.Y + rim, r.Width - rim * 2, r.Height - rim * 2);
                    using (var path = Draw.RR(face, rad - rim + 2)) using (var b = new SolidBrush(C.A(C.Lerp(C.Yellow, Color.FromArgb(255, 226, 110), h), a))) g.FillPath(b, path);
                    if (bulbYellow != null)
                    {
                        int n = (int)((r.Width - rad * 2) / 19) + 1;
                        float gap = (r.Width - rad * 2) / Math.Max(1, n - 1);
                        for (int row = 0; row < 2; row++)
                            for (int i = 0; i < n; i++)
                            {
                                int idx = row == 0 ? i : 2 * n - 1 - i;
                                float lvl;
                                if (h > 0.02f && !lite) { double w = Math.Cos(idx * 0.7 - sec * 9) * 0.5 + 0.5; lvl = 0.3f + 0.7f * (float)Math.Pow(w, 2); lvl = 0.45f + (lvl - 0.45f) * h; }
                                else lvl = ((idx & 1) == 0 ? 0.55f : 0.4f) + (lite ? 0 : 0.1f * (float)Math.Sin(sec * 1.6 + idx));
                                int step = Math.Max(0, Math.Min(BulbSteps - 1, (int)Math.Round(lvl * (BulbSteps - 1))));
                                var spr = ((idx & 1) == 0 ? bulbCream : bulbYellow)[step];
                                float bx = r.X + rad + i * gap, by = row == 0 ? r.Y + rim / 2 : r.Bottom - rim / 2;
                                var bd = new RectangleF(bx - 8.5f, by - 8.5f, 17, 17);
                                if (a >= 0.998f) g.DrawImage(spr, bd);
                                else using (var ia = new ImageAttributes())
                                {
                                    Gfx.SetAlpha(ia, a);
                                    g.DrawImage(spr, new[] { bd.Location, new PointF(bd.Right, bd.Y), new PointF(bd.X, bd.Bottom) }, new RectangleF(0, 0, spr.Width, spr.Height), GraphicsUnit.Pixel, ia);
                                }
                            }
                    }
                    float d = 38, cx = face.X + 10 + d / 2, cy = face.Y + face.Height / 2;
                    float ds = 1 + 0.06f * h * (float)Math.Sin(sec * 8);
                    using (var b = new SolidBrush(C.A(C.Ink, a))) g.FillEllipse(b, cx - d / 2 * ds, cy - d / 2 * ds, d * ds, d * ds);
                    using (var tp = new GraphicsPath())
                    {
                        tp.AddPolygon(new[] { new PointF(cx - 6, cy - 9), new PointF(cx + 10, cy), new PointF(cx - 6, cy + 9) });
                        using (var tb = new SolidBrush(C.A(C.Yellow, a))) g.FillPath(tb, tp);
                    }
                    var ink = C.A(C.Ink, a);
                    float tx = cx + d / 2 + 14, maxW = face.Right - 14 - tx;
                    if (selGame >= 0 && selGame < p.Games.Length)
                    {
                        string name = Draw.FitText(g, fLabel, p.Games[selGame].Name.ToUpperInvariant(), maxW);
                        float th = fPlaySmall.LineH * 0.82f + fLabel.LineH;
                        float ty = cy - th / 2;
                        Draw.Txt(g, fPlaySmall, "PLAY", ink, tx, ty - fPlaySmall.LineH * 0.1f);
                        Draw.Txt(g, fLabel, name, ink, tx, ty + fPlaySmall.LineH * 0.82f);
                    }
                    else Draw.Txt(g, fPlay, "PLAY", ink, tx, cy - fPlay.LineH / 2);
                }
                else
                {
                    using (var path = Draw.RR(r, rad)) using (var b = new SolidBrush(C.A(Color.FromArgb(62, 54, 92), a))) g.FillPath(b, path);
                    Draw.Center(g, fPlay, "NOT INSTALLED", C.A(C.Muted, a), r);
                }
            }

            // status + steam link
            {
                packMenuR = RectangleF.Empty;
                if (p.Installed && selGame >= 0 && selGame < p.Games.Length)
                {
                    string pm = "Open the pack menu instead  \u203A";
                    packMenuR = new RectangleF(28, 464 + DY, Draw.W(g, fSmall, pm), fSmall.LineH);
                    Draw.Txt(g, fSmall, pm, C.A(C.Lerp(C.Soft, C.Yellow, packMenuHover), ce), packMenuR.X, packMenuR.Y);
                }
                else
                {
                    string status = p.Installed ? "Installed and ready to play" : p.Custom ? "Could not find the game exe. Check it in Settings." : "Put the game in folder " + p.Folder + " to play it";
                    string pp = filter == 2 && p.Installed ? PlayedText(FavKey(p, null), true) : null;
                    if (pp != null) status = pp;
                    Draw.Txt(g, fSmall, status, C.A(pp != null ? C.Teal : p.Installed ? C.Muted : C.Pink, ce), 28, 464 + DY);
                }
                string link = "View on Steam  \u203A";
                steamR = string.IsNullOrEmpty(p.Steam) ? RectangleF.Empty : new RectangleF(28, 489 + DY, Draw.W(g, fSmall, link), fSmall.LineH);
                if (!steamR.IsEmpty)
                Draw.Txt(g, fSmall, link, C.A(C.Lerp(C.Pink, C.Yellow, steamHover), ce), steamR.X, steamR.Y);
                if (steamHover > 0.05f && !steamR.IsEmpty)
                    using (var pen = new Pen(C.A(C.Yellow, ce * steamHover), 1.5f))
                        g.DrawLine(pen, steamR.X + 2, steamR.Bottom, steamR.X + 2 + (steamR.Width - 10) * steamHover, steamR.Bottom);
            }

            // hero cover flying from its tile
            {
                var from = heroItem >= 0 && heroItem < items.Length ? TileNow(heroItem) : CoverR;
                var r = Draw.Lerp(from, CoverR, te);
                float rad = 12 + 4 * te;
                for (int s = 6; s >= 1; s--)
                    using (var sp = Draw.RR(new RectangleF(r.X - s, r.Y + 4 + s * 2.2f, r.Width + s * 2, r.Height + s), rad + 2))
                    using (var sb = new SolidBrush(Color.FromArgb(22, 0, 0, 0))) g.FillPath(sb, sp);
                if (te >= 0.999f) DrawCover(g, p, r, rad);
                else
                {
                    // during the flight the picture is cut to the same rounded corners as its shadow and outline at every size
                    // (scaling the prepared tile also scaled its corners, so the edges did not line up and then jumped at the end)
                    if (p.Cover != null)
                    {
                        RoundedImage(g, p.Cover, r, rad, 1);
                        if (!p.Installed) using (var op = Draw.RR(r, rad)) using (var ob = new SolidBrush(Color.FromArgb((int)(150 - 40 * te), 16, 10, 30))) g.FillPath(ob, op);
                    }
                    else DrawTile(g, p, r, 1);
                    // from a game tile: the game picture fades into the pack cover on the way
                    // (unless that game's picture is staying on as the cover)
                    bool keeps = heroItem >= 0 && heroItem < items.Length && items[heroItem].G != null && artCurKey == items[heroItem].G.Norm;
                    if (heroItem >= 0 && heroItem < items.Length && items[heroItem].G != null && te < 0.98f && !keeps)
                    {
                        var flat = HasArt(items[heroItem].G) ? CoverArtFlat(items[heroItem].G.Norm) : null;
                        if (flat != null) RoundedImage(g, flat, r, rad, 1 - Draw.EaseOut(te));
                        else DrawGameTile(g, items[heroItem], r, 1 - Draw.EaseOut(te));
                    }
                }
                // the picked or pointed-at game's own picture over the pack cover
                if (artOldKey != null && artOldA > 0.01f) DrawCoverArt(g, artOldKey, r, rad, artOldA);
                if (artCurKey != null && artCurA > 0.01f) DrawCoverArt(g, artCurKey, r, rad, Draw.EaseOut(artCurA));
                if (!p.Installed && te >= 0.999f)
                    using (var op = Draw.RR(r, rad)) using (var ob = new SolidBrush(Color.FromArgb(110, 16, 10, 30))) g.FillPath(ob, op);
                if (ca > 0)
                    using (var pen = new Pen(C.A(Color.White, 0.10f * ce), 2)) using (var bp = Draw.RR(r, rad)) g.DrawPath(pen, bp);
            }
        }

        // ---- game picture as the pack page cover (crossfades as you point at or pick games)
        string artCurKey, artOldKey; float artCurA, artOldA;
        readonly Dictionary<string, Bitmap> coverArt = new Dictionary<string, Bitmap>();
        readonly Dictionary<string, Bitmap> coverArtFlat = new Dictionary<string, Bitmap>(); // the same pictures without corners (for any size)
        Bitmap CoverArtFlat(string key)
        {
            int w = Math.Max(1, (int)Math.Round(CoverR.Width * scale));
            Bitmap b;
            if (!coverArtFlat.TryGetValue(key + "|" + w, out b)) { DrawCoverArt(null, key, CoverR, 16, 0); coverArtFlat.TryGetValue(key + "|" + w, out b); }
            return b;
        }
        // a picture filling a rounded rectangle exactly (smooth corners, any size, optional fade)
        readonly Dictionary<Image, TextureBrush> roundBrushes = new Dictionary<Image, TextureBrush>();
        void RoundedImage(Gfx g, Image img, RectangleF r, float rad, float a)
        {
            if (img == null || a <= 0.004f || r.Width < 1 || r.Height < 1) return;
            TextureBrush tb = null; bool temp = false;
            try
            {
                if (a >= 0.998f)
                {
                    if (!roundBrushes.TryGetValue(img, out tb))
                    {
                        if (roundBrushes.Count > 8) { foreach (var x in roundBrushes.Values) x.Dispose(); roundBrushes.Clear(); }
                        roundBrushes[img] = tb = Gfx.Tex(img, WrapMode.TileFlipXY);
                    }
                }
                else
                {
                    using (var ia = new ImageAttributes())
                    {
                        Gfx.SetAlpha(ia, a);
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        tb = Gfx.Tex(img, ia, a); temp = true;
                    }
                }
                tb.ResetTransform();
                tb.TranslateTransform(r.X, r.Y);
                tb.ScaleTransform(r.Width / img.Width, r.Height / img.Height);
                var im = g.InterpolationMode; var sm = g.SmoothingMode;
                g.InterpolationMode = InterpolationMode.Bilinear; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Draw.RR(r, rad)) g.FillPath(tb, path);
                g.InterpolationMode = im; g.SmoothingMode = sm;
            }
            catch (Exception ex) { Paths.Log(ex, "rounded image"); }
            finally { if (temp && tb != null) tb.Dispose(); }
        }

        RectangleF prevPackR, nextPackR; bool overPrevPack, overNextPack; float prevPackHover, nextPackHover;
        // a standalone game's page: its categories, players and length, and what players and critics think of it
        void DrawSoloInfo(Gfx g, Game gm, float x, float y, float a)
        {
            float ga = Draw.Clamp01((t - 0.5f) / 0.4f) * a;
            if (ga < 0.01f) return;
            Draw.Txt(g, fLabel, "ABOUT THIS GAME", C.A(C.Yellow, ga), x, y);
            float cy = y + 26, cx = x;
            foreach (var tg in gm.Tags)
            {
                var col = GenreColor(tg);
                float w = Draw.W(g, fBadge, tg.ToUpperInvariant()) + 34;
                var r = new RectangleF(cx, cy, w, 26);
                using (var p = Draw.RR(r, 13)) using (var b = new SolidBrush(C.A(col, ga))) g.FillPath(b, p);
                DrawTagIcon(g, tg, r.X + 14, r.Y + 13, 6f, C.A(OnColor(col), ga));
                Draw.Txt(g, fBadge, tg.ToUpperInvariant(), C.A(OnColor(col), ga), r.X + 24, r.Y + (r.Height - fBadge.LineH) / 2);
                cx += w + 8;
            }
            cy += 38;
            string pl = gm.PMax <= 0 ? "Players not listed" : gm.PlayersText();
            Draw.Txt(g, fChip, pl + (gm.Minutes > 0 ? "   \u2022   about " + Game.Duration(gm.Minutes) : ""), C.A(C.Text, ga), x, cy);
            cy += fChip.LineH + 10;
            if (!string.IsNullOrEmpty(gm.Desc)) { Draw.MixedBlock(g, fDesc, gm.Desc, C.A(C.Soft, ga), x, cy, RightW, 60f); cy += Draw.MixedHeight(fDesc, gm.Desc, RightW, 60f) + 10; }
            int prk = GameInfo.PlayerRank(gm.Norm), lists = GameInfo.CriticLists(gm.Norm);
            if (prk > 0) { Draw.Txt(g, fCaption2, "\u2605  Players rank it #" + prk + " of " + GameInfo.PlayerVoteCount + " Jackbox games", C.A(C.Yellow, ga), x, cy); cy += fCaption2.LineH + 4; }
            if (lists > 0) Draw.Txt(g, fCaption2, "\u2605  On " + lists + " of " + GameInfo.CriticListCount + " critics\u2019 best-of lists", C.A(C.Yellow, ga), x, cy);
        }

        void DrawPackFlip(Gfx g, float te)
        {
            prevPackR = nextPackR = RectangleF.Empty;
            int pv = NeighborPack(-1), nx = NeighborPack(1);
            if (pv < 0 || nx < 0 || pv == sel) return;
            float a = Draw.Clamp01((t - 0.6f) / 0.4f);
            if (a < 0.02f) return;
            // packs wrap around (the first pack's previous is the last one); standalone games do not: the first has
            // only next, the last only previous (LB and RB still wrap for both)
            var order = PackOrder(); int at = order.IndexOf(sel);
            bool wrap = !IsStandalone(packs[sel]);
            bool hasPrev = wrap || at > 0, hasNext = wrap || (at >= 0 && at < order.Count - 1);
            string pl = "\u2039  " + packs[pv].Short.ToUpperInvariant(), nl = packs[nx].Short.ToUpperInvariant() + "  \u203A";
            float pw = Draw.W(g, fLabel, pl) + 30, nw = Draw.W(g, fLabel, nl) + 30;
            const float h = 34;
            float listBottom = 0; foreach (var cr0 in chipRects) if (!cr0.IsEmpty) listBottom = Math.Max(listBottom, cr0.Bottom);
            // always under PLAY on the left, lined up with its left edge
            float y = H - 82;
            prevPackR = hasPrev ? new RectangleF(PlayR.X + 2, y, pw, h) : RectangleF.Empty;
            nextPackR = hasNext ? new RectangleF(hasPrev ? prevPackR.Right + 10 : PlayR.X + 2, y, nw, h) : RectangleF.Empty;
            var lastR = hasNext ? nextPackR : prevPackR;
            Action<RectangleF, string, float> pill = (r, label, hv) =>
            {
                using (var path = Draw.RR(r, h / 2))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, hv), a))) g.FillPath(b, path);
                    using (var pen = new Pen(C.A(C.Lerp(Color.FromArgb(90, 80, 130), C.Yellow, hv), a), 1.6f)) g.DrawPath(pen, path);
                }
                Draw.Center(g, fLabel, label, C.A(C.Lerp(C.Soft, C.Yellow, hv), a), r);
            };
            if (hasPrev) pill(prevPackR, pl, prevPackHover);
            if (hasNext) pill(nextPackR, nl, nextPackHover);
            if (padNav)
            {
                // which shoulder buttons flip packs
                DrawPadMark(g, "LB", new RectangleF(lastR.Right + 12, y + 8, 24, 18), a);
                DrawPadMark(g, "RB", new RectangleF(lastR.Right + 40, y + 8, 24, 18), a);
            }
        }

        // small game pictures for the list, made once per size (rounded corners, cropped to fit)
        readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();
        void DrawThumb(Gfx g, string key, RectangleF r, float a)
        {
            int w = Math.Max(1, (int)Math.Round(r.Width * scale)), h = Math.Max(1, (int)Math.Round(r.Height * scale));
            string ck = key + "|" + w + "x" + h;
            Bitmap bmp;
            if (!thumbs.TryGetValue(ck, out bmp))
            {
                string path; if (!gameArt.TryGetValue(key, out path)) return;
                var src = LoadArtSource(path); if (src == null) return;
                bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Gfx.Open(scaled))
                    {
                        sg.InterpolationMode = InterpolationMode.HighQualityBicubic; sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        float sa = (float)src.Width / src.Height, da = (float)w / h;
                        var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                         : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                        using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); sg.DrawImage(src, new Rectangle(0, 0, w, h), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel, ia); }
                    }
                    using (var bg = Gfx.Open(bmp))
                    using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                    { bg.SmoothingMode = SmoothingMode.AntiAlias; using (var pth = Draw.RR(new RectangleF(0, 0, w, h), 8 * scale)) bg.FillPath(tb, pth); }
                }
                if (thumbs.Count > 80) { foreach (var b in thumbs.Values) b.Dispose(); thumbs.Clear(); }
                thumbs[ck] = bmp;
            }
            Draw.ImageAt(g, bmp, r.X, r.Y, a);
        }

        string CoverArtTarget()
        {
            // flying back to a game tile: keep that game's picture all the way, so it lands as the tile you picked
            if (tTarget < 0.5f && t > 0f && heroItem >= 0 && heroItem < items.Length && items[heroItem].G != null && HasArt(items[heroItem].G))
                return items[heroItem].G.Norm;
            if (!Detail || sel >= packs.Length) return null;
            var p = packs[sel];
            int gi = overChip >= 0 ? overChip : selGame;
            if (gi < 0 || gi >= p.Games.Length || !HasArt(p.Games[gi])) return null;
            return p.Games[gi].Norm;
        }

        void UpdateCoverArt(float dt)
        {
            string target = CoverArtTarget();
            if (target != artCurKey)
            {
                // the old picture fades out while the new one fades in
                if (artCurKey != null && artCurA > 0.01f) { artOldKey = artCurKey; artOldA = artCurA; }
                artCurKey = target; artCurA = 0;
                if (tTarget < 0.5f && target != null) { artCurA = 1; artOldKey = null; } // flying back: no fade, no pack cover peeking
            }
            float k = Rate(dt, 12f);
            if (artCurKey != null) Ease(ref artCurA, 1f, k, 0.004f);
            if (artOldKey != null) { Ease(ref artOldA, 0f, k * 1.3f, 0.004f); if (artOldA <= 0.004f) artOldKey = null; }
        }

        void DrawCoverArt(Gfx g, string key, RectangleF r, float rad, float a)
        {
            Bitmap bmp;
            int w = Math.Max(1, (int)Math.Round(CoverR.Width * scale)), h = Math.Max(1, (int)Math.Round(CoverR.Height * scale));
            string ck = key + "|" + w;
            if (!coverArt.TryGetValue(ck, out bmp))
            {
                string path;
                if (!gameArt.TryGetValue(key, out path)) return;
                try
                {
                    using (var src = Image.FromFile(path))
                    {
                        var scaled = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                        using (var sg = Gfx.Open(scaled))
                        {
                            sg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            sg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            float sa = (float)src.Width / src.Height, da = (float)w / h;
                            var sr = sa > da ? new RectangleF((src.Width - src.Height * da) / 2, 0, src.Height * da, src.Height)
                                             : new RectangleF(0, (src.Height - src.Width / da) / 2, src.Width, src.Width / da);
                            sg.DrawImage(src, new Rectangle(0, 0, w, h), sr.X, sr.Y, sr.Width, sr.Height, GraphicsUnit.Pixel);
                        }
                        bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                        using (var bg = Gfx.Open(bmp))
                        using (var tb = new TextureBrush(scaled, WrapMode.Clamp))
                        {
                            bg.SmoothingMode = SmoothingMode.AntiAlias;
                            using (var path2 = Draw.RR(new RectangleF(0, 0, w, h), 16 * scale)) bg.FillPath(tb, path2);
                        }
                        if (coverArtFlat.Count > 40) { foreach (var b in coverArtFlat.Values) b.Dispose(); coverArtFlat.Clear(); foreach (var x in roundBrushes.Values) x.Dispose(); roundBrushes.Clear(); }
                        coverArtFlat[ck] = scaled;
                    }
                    if (coverArt.Count > 40) { foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear(); }
                    coverArt[ck] = bmp;
                }
                catch (Exception ex) { Paths.Log(ex, "cover art"); gameArt.Remove(key); return; }
            }
            if (g == null) return; // only getting it ready
            if (Math.Abs(bmp.Width - r.Width * scale) < 1.5f && Math.Abs(bmp.Height - r.Height * scale) < 1.5f) { Draw.ImageAt(g, bmp, r.X, r.Y, a); return; }
            Bitmap flat2; if (coverArtFlat.TryGetValue(ck, out flat2)) { RoundedImage(g, flat2, r, rad, a); return; } // other sizes: corners that match
            var im = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.Bilinear;
            using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                g.DrawImage(bmp, new[] { new PointF(r.X, r.Y), new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) }, new RectangleF(0, 0, bmp.Width, bmp.Height), GraphicsUnit.Pixel, ia);
            }
            g.InterpolationMode = im;
        }

        void DropCoverArt()
        {
            foreach (var b in coverArt.Values) b.Dispose(); coverArt.Clear();
            foreach (var b in roundBrushes.Values) b.Dispose(); roundBrushes.Clear();
            foreach (var b in coverArtFlat.Values) b.Dispose(); coverArtFlat.Clear();
        }

        // ---------- input ----------
        PointF Unscale(Point p) { return new PointF((p.X / rf - offX) / scale, (p.Y / rf - offY) / scale); }

        void ApplyView(Gfx g) { g.ResetTransform(); if (g.OnCard && rf != 1f) g.ScaleTransform(rf, rf); g.TranslateTransform(offX, offY); g.ScaleTransform(scale, scale); }

        // after the usable width changes (full screen on or off): bigger or smaller tiles, laid out again
        // the packs should all fit without scrolling: at full screen the wider tiles may need one more column
        // how many tiles across, worked out from the space there is (responsive: window, full screen, any screen shape)
        // and from how many tiles are showing:
        //  - when they can all fit without scrolling, the biggest tiles that do (12 packs: 4 x 3; 4 favorites: 2 x 2)
        //  - when they cannot (all 60 games), tiles about 200 units wide, so a wider screen gets more across
        // You can still pick a size yourself (Ctrl + mouse wheel, Ctrl + / -, left stick click); Ctrl + 0 goes back to automatic.
        void PickCols() { PickCols(gamesView ? items.Length : packs.Length, gamesView && sortMode != 2 && sortMode != 0); }
        void PickCols(int count, bool grouped)
        {
            float availW = 988f + 2 * EX;
            int manual = gamesView ? manualGameCols : manualPackCols;
            // a size picked by hand is for long lists; when everything showing fits in one row of that size
            // (like 3 favorites), the automatic size takes over again so the few tiles fill the screen
            if (manual > 0 && Math.Max(1, count) > manual)
            {
                Cols = manual; GapX = Cols <= 4 ? 26 : 22;
                tgtW = (availW - (Cols - 1) * GapX) / Cols;
                return;
            }
            // the usual size when they do not all fit
            int stdCols = gamesView ? Math.Max(4, Math.Min(8, (int)Math.Round((availW + 22) / (196f + 22)))) : 5;
            float stdW = (availW - (stdCols - 1) * 22) / stdCols;
            int n = Math.Max(1, count);
            float availH = GridBottom - GridY;
            float capH = PitchFor(0);
            float maxW = availW * 0.34f; // one or two tiles never get silly big
            int best = stdCols; float bestW = 0, bestGap = 22;
            if (!grouped)
                for (int c = 1; c <= 8; c++)
                {
                    // a few tiles (up to 4) always sit side by side in one row, packs and games alike
                    // (2 packs used to stack in one column while 2 games sat next to each other)
                    if (n <= 4 && c != n) continue;
                    float gap = c <= 4 ? 26 : 22;
                    int rows = (n + c - 1) / c;
                    float byW = (availW - (c - 1) * gap) / c;
                    float byH = ((availH + 14) / rows - capH) * 460f / 215f;
                    float w = Math.Min(Math.Min(byW, byH), maxW);
                    // a nearly empty last row looks unfinished: a small penalty for it
                    int last = n - (rows - 1) * c;
                    float score = w * (rows > 1 && last * 2 < c ? 0.96f : 1f);
                    if (score > bestW + 0.5f) { bestW = score; best = c; bestGap = gap; }
                }
            if (bestW >= stdW * 0.97f) { Cols = best; GapX = bestGap; tgtW = RecalcW(best, bestGap, n, availW, availH, capH, maxW); }
            else { Cols = stdCols; GapX = 22; tgtW = stdW; }
        }
        float RecalcW(int c, float gap, int n, float availW, float availH, float capH, float maxW)
        {
            int rows = (n + c - 1) / c;
            float byW = (availW - (c - 1) * gap) / c;
            float byH = ((availH + 14) / rows - capH) * 460f / 215f;
            return Math.Max(120, Math.Min(Math.Min(byW, byH), maxW));
        }
        int manualPackCols, manualGameCols; // picked by hand this session (0 = automatic)
        const int MinCols = 2, MaxCols = 8;

        // dir +1: bigger tiles (fewer across), -1: smaller; 0: back to automatic
        void ResizeTiles(int dir)
        {
            int c;
            if (dir == 0) c = 0;
            else
            {
                c = Math.Max(MinCols, Math.Min(MaxCols, Cols - dir));
                if (c == Cols && (gamesView ? manualGameCols : manualPackCols) > 0) { Sfx.Play("tick"); return; }
            }
            if (gamesView) manualGameCols = c; else manualPackCols = c;
            UpdateFilter();
            FullFor(600);
            Sfx.Play("hover");
            ShowToast(c == 0 ? "Automatic tile size" : c + " tiles across   •   " + (padNav ? "LB + click RS" : "Ctrl+0") + " for automatic");
        }


        void RelayoutWidth()
        {
            PickCols();
            curW = tgtW;
            UpdateFilter();
            for (int i = 0; i < items.Length; i++) { int sl = SlotOf(i); if (sl >= 0) { var r = SlotRect(sl); px[i] = r.X; py[i] = r.Y; } } // settle straight into the new places
        }

        void SetFullscreen(bool on)
        {
            if (on == fullscreen || settingsOpen || closing) return;
            fullscreen = on;
            prefs.Fullscreen = on; prefs.Save();
            if (on)
            {
                restoreBounds = Bounds;
                var scr = Screen.FromControl(this).Bounds;
                sizingSelf = true; Bounds = scr; sizingSelf = false;
                FitView(scr.Width, scr.Height);
            }
            else
            {
                var scr = Screen.FromControl(this).WorkingArea;
                var size = restoreBounds.Width > 0 ? restoreBounds.Size : new Size((int)(W * baseScale), (int)(640 * baseScale));
                var loc = restoreBounds.Width > 0 ? restoreBounds.Location : new Point(scr.X + (scr.Width - size.Width) / 2, scr.Y + (scr.Height - size.Height) / 2);
                sizingSelf = true; Bounds = new Rectangle(loc, size); sizingSelf = false;
                FitView(ClientSize.Width, ClientSize.Height);
            }
            heavyAt = clock.Elapsed.TotalMilliseconds;
            iconRects = null; toolCacheKey = null;
            RescaleCaches();
            RelayoutWidth();
            fittedSize = ClientSize;
            if (shownAt >= 0 && !Detail) WarmTiles(250); // no stutter of tiles being remade during the first frames at the new size
            FullFor(800);
            Sfx.Play("swoosh");
            Paths.Trace("fullscreen " + (on ? "on, scale " + scale.ToString("0.00") : "off"));
            Invalidate();
        }

        // everything drawn ahead of time at the old size is redrawn at the new one
        void RescaleCaches() { RescaleCaches(true); }
        void RescaleCaches(bool tiles)
        {
            if (toolCache != null) { toolCache.Dispose(); toolCache = null; }
            iconRects = null;
            Draw.Scale = scale;
            Draw.ClearTextCache();
            if (tiles) DropTileImages();
            DropLayers();
            if (glowPurple != null) { glowPurple.Dispose(); glowPurple = null; }
            if (glowStage != null) { glowStage.Dispose(); glowStage = null; }
            if (glowPink != null) { glowPink.Dispose(); glowPink = null; }
            if (shadowSprite != null) { shadowSprite.Dispose(); shadowSprite = null; }
            if (previewRounded != null) { previewRounded.Dispose(); previewRounded = null; }
            LayoutTextBoxes();
        }

        static bool InCircle(RectangleF c, PointF pt)
        {
            float dx = pt.X - (c.X + c.Width / 2), dy = pt.Y - (c.Y + c.Height / 2), rr = c.Width / 2;
            return dx * dx + dy * dy <= rr * rr;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (helpOpen) return; // nothing scrolls behind the controls page
            if (quitAsk) return; // no scrolling behind the exit box
            if (settingsOpen)
            {
                if (ListR.Contains(Unscale(e.Location))) { listScroll -= e.Delta * 0.5f; settingsDirty = true; }
                return;
            }
            FullFor();
            if (Detail) return;
            var wp = Unscale(e.Location);
            if (PlayersR.Contains(wp)) { SetPlayers(players + (e.Delta > 0 ? 1 : -1)); return; }
            if ((ModifierKeys & Keys.Control) != 0) { ResizeTiles(e.Delta > 0 ? 1 : -1); return; } // Ctrl + wheel: tile size
            scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget - e.Delta * 0.6f));
        }

        int TileAt(PointF pt)
        {
            if (pt.Y < GridClipTop || pt.Y > GridBottom + 4) return -1;
            foreach (int i in visible)
            {
                if (tileVis[i] < 0.5f) continue;
                var r = TileNow(i); r.Height += CapH - 4;
                if (r.Contains(pt)) return i;
            }
            return -1;
        }

        // which toolbar control is under the pointer
        string ToolAt(PointF pt)
        {
            if (Detail || t > 0.05f) return null;
            if (ViewR.Contains(pt)) return pt.X < ViewR.X + ViewR.Width / 2 ? "view0" : "view1";
            if (FilterR.Contains(pt)) return "f" + Math.Min(2, (int)((pt.X - FilterR.X) / (FilterR.Width / 3)));
            if (InCircle(Draw.Grow(MinusR, 1.25f), pt)) return "minus";
            if (InCircle(Draw.Grow(PlusR, 1.25f), pt)) return "plus";
            if (SurpriseR.Contains(pt)) return "surprise";
            if (gamesView)
            {
                for (int i = 0; i < GameInfo.BaseTags.Length; i++) if (TagIconR(i).Contains(pt)) return "t:" + GameInfo.BaseTags[i];
                if (CatR.Contains(pt)) return "cat";
                if (catSel.Count >= 2 && MatchR.Contains(pt)) return pt.X < MatchR.X + MatchR.Width / 2 ? "any" : "all";
            }
            return null;
        }

        void ToolClick(string id)
        {
            if (id != "minus" && id != "plus" && id != "surprise") Sfx.Play("click");
            if (spinning && id != "surprise") StopSpin();
            switch (id)
            {
                case "view0": SetView(false); break;
                case "view1": SetView(true); break;
                case "f0": case "f1": case "f2": SetFilter(id[1] - '0'); break;
                case "minus": SetPlayers(players - 1); break;
                case "plus": SetPlayers(players + 1); break;
                case "surprise": if (!spinning) Surprise(); break;
                case "cat": catOpen = !catOpen; break;
                case "any": case "all": ToggleCat(id == "all" ? "\u0000all" : "\u0000any"); break;
                default: if (id.StartsWith("t:")) ToggleCat(id.Substring(2)); break;
            }
            if (id != "cat") catOpen = false;
        }

        void SetView(bool games)
        {
            if (games == gamesView) return;
            gamesView = games;
            heavyAt = clock.Elapsed.TotalMilliseconds;
            prefs.GamesView = games; prefs.Save();
            if (uiFocus != null && (uiFocus.StartsWith("t:") || uiFocus == "cat" || uiFocus == "any" || uiFocus == "all")) uiFocus = games ? "view1" : "view0";
            Sfx.Play("swoosh");
            scroll = scrollTarget = 0;
            heroItem = -1;
            introBase = clock.Elapsed.TotalMilliseconds - 60; introStep = games ? 22 : 40;
            RebuildItems(false);
        }

        void SetSort(int m)
        {
            if (filter == 2) SetFilter(0); // RECENT has its own order; picking a sort means you want that order
            if (m == sortMode) return;
            sortMode = m; prefs.Sort = m; prefs.Save();
            scroll = scrollTarget = 0;
            introBase = clock.Elapsed.TotalMilliseconds - 60; introStep = 18;
            UpdateFilter();
            for (int i = 0; i < items.Length; i++) if (match[i]) { var r = SlotRect(SlotOf(i)); px[i] = r.X; py[i] = r.Y; }
        }

        void SetFilter(int f)
        {
            if (f == filter) return;
            filter = f; prefs.Filter = f; prefs.Save();
            scrollTarget = 0;
            UpdateFilter();
        }

        void SetPlayers(int n)
        {
            n = Math.Max(0, Math.Min(16, n));
            if (n == players) return;
            players = n; prefs.Players = n; prefs.Save();
            Sfx.Play("p" + n);
            UpdateFilter();
        }

        bool Detail { get { return tTarget > 0.5f; } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var pt = Unscale(e.Location);
            if (settingsOpen && settingsTab == 1)
            {
                bool gi = GamesInfoR.Contains(pt) || (gamesInfoHover && Draw.Grow(GamesInfoR, 1.6f).Contains(pt));
                if (gi != gamesInfoHover) { gamesInfoHover = gi; settingsDirty = true; panelSnapStale = true; Invalidate(); }
            }
            else gamesInfoHover = false;
            if (settingsOpen && sliderDrag != null) { if ((MouseButtons & MouseButtons.Left) != 0) { SetSlider(sliderDrag, pt.X); settingsDirty = true; } else sliderDrag = null; }
            overClose = CloseR.Contains(pt);
            overMin = MinR.Contains(pt);
            overFull = FullR.Contains(pt) && !settingsOpen;
            overMusic = HasMusic && InCircle(MusicR, pt);
            overSearch = SearchR.Contains(pt);
            overGear = InCircle(GearR, pt);
            overSfx = InCircle(SfxR, pt) && !settingsOpen;
            if (helpOpen)
            {
                // the controls page covers everything: nothing behind it reacts to the mouse
                bool lh = helpLinkR.Contains(Unscale(e.Location)); if (lh != helpLinkHover) { helpLinkHover = lh; FullFor(150); Invalidate(); }
                Cursor = lh ? Cursors.Hand : Cursors.Default;
                if (hoverTile >= 0 || overTool != null || footHover) { hoverTile = -1; overTool = null; footHover = false; infoItem = -1; infoPending = -1; FullFor(200); }
                overGear = overSfx = overMusic = overSearch = overClose = overMin = overFull = overPlay = overBack = false;
                return;
            }
            { bool fh = !Detail && !settingsOpen && !quitAsk && footR.Contains(Unscale(e.Location)); if (fh != footHover) { footHover = fh; FullFor(200); } if (fh) { Cursor = Cursors.Hand; hoverTile = -1; return; } }
            if (voteAsk) { VoteHover(Unscale(e.Location)); if (voteOver >= 0) { hoverTile = -1; Cursor = Cursors.Hand; return; } }
            if (quitAsk)
            {
                // the exit box takes the mouse: nothing behind it lights up or reacts
                int qo = -1; for (int qi = 0; qi < QuitBtnCount; qi++) if (QuitBtn(qi).Contains(Unscale(e.Location))) qo = qi;
                if (qo != quitOver) { quitOver = qo; if (qo >= 0) Sfx.Play("hover"); }
                hoverTile = -1; overTool = null; overCatChip = null; overClose = overMin = overFull = overMusic = overSearch = overGear = overSfx = overPlay = overBack = overSteam = false;
                if (padNav && e.Location != lastMouse && lastMouse != Point.Empty) { padNav = false; HideMouse(false); FullFor(200); }
                lastMouse = e.Location;
                Cursor = qo >= 0 ? Cursors.Hand : Cursors.Default;
                return;
            }
            if (settingsOpen)
            {
                hoverTile = -1; overPlay = overBack = overSteam = overSearch = overMusic = overGear = false;
                var nb = SettingsButtonAt(pt);
                if (nb != overBtn) { overBtn = nb; overBtnAt = clock.Elapsed.TotalMilliseconds; settingsDirty = true; }
                Cursor = (overBtn != null || overClose || overMin) ? Cursors.Hand : Cursors.Default;
                return;
            }
            bool inHeader = pt.Y < HeaderH;
            if (padNav && e.Location != lastMouse && lastMouse != Point.Empty) { padNav = false; uiFocus = null; detailFocus = null; HideMouse(false); FullFor(200); }
            lastMouse = e.Location;
            if (dragThumb)
            {
                // dragging the scrollbar
                float ms = MaxScroll();
                float span = trackR.Height - thumbR.Height;
                if (span > 1) scroll = scrollTarget = Math.Max(0, Math.Min(ms, (pt.Y - dragOff - trackR.Y) / span * ms));
                hoverTile = -1; Cursor = Cursors.Hand;
                return;
            }
            overThumb = !Detail && t < 0.05f && trackR.Contains(pt);
            overCatChip = null;
            bool inCat = catOpen && catPanelR.Contains(pt);
            if (inCat) foreach (var kv in catChips) if (kv.Value.Contains(pt)) { overCatChip = kv.Key; break; }
            overTool = inCat ? null : ToolAt(pt);
            int prevHover = hoverTile;
            hoverTile = !Detail && !inHeader && overTool == null && !spinning && !inCat && !overThumb ? TileAt(pt) : -1;
            if (hoverTile >= 0 && hoverTile != prevHover && t < 0.01f) Sfx.Play("hover");
            if (hoverTile >= 0) focusTile = -1;
            overPlay = Detail && PlayR.Contains(pt) && packs[sel].Installed;
            overBack = Detail && BackR.Contains(pt);
            overSteam = Detail && steamR.Contains(pt);
            overFav = Detail && t > 0.9f && InCircle(FavR, pt);
            overPackMenu = Detail && packMenuR.Contains(pt);
            overPrevPack = Detail && t > 0.9f && prevPackR.Contains(pt); overNextPack = Detail && t > 0.9f && nextPackR.Contains(pt);
            overChip = -1; overChipHeart = -1;
            { bool oh = Detail && t > 0.9f && !hidToggleR.IsEmpty && hidToggleR.Contains(pt); if (oh != overHidToggle) { overHidToggle = oh; FullFor(150); } }
            if (Detail && t > 0.99f)
                for (int ci = 0; ci < chipRects.Count; ci++)
                    if (chipRects[ci].Contains(pt))
                    {
                        if (ci < chipHeartR.Count && chipHeartR[ci].Contains(pt)) overChipHeart = ci;
                        else if (packs[sel].Installed) overChip = ci;
                        break;
                    }
            if (overSearch) Cursor = Cursors.IBeam;
            else Cursor = (hoverTile >= 0 || overFull || overSfx || (pt.Y < HeaderH && pt.X >= 16 && pt.X < 96) || overTool != null || overThumb || overCatChip != null || overPlay || overBack || overSteam || overMusic || overClose || overMin || overGear || overChip >= 0 || overChipHeart >= 0 || overFav || overPackMenu || overPrevPack || overNextPack || overHidToggle) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverTile = -1; overPlay = overBack = overSteam = overMusic = overClose = overMin = overSearch = overFav = overPackMenu = false;
            overTool = null; overChip = -1; overChipHeart = -1;
        }

        Point lastMouse;
        bool downHandled; // the press already did something: the click that follows must not open a tile

        protected override void OnMouseUp(MouseEventArgs e)
        {
            FullFor();
            base.OnMouseUp(e);
            dragThumb = false; if (sliderDrag != null) { sliderDrag = null; try { Capture = false; } catch { } }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            FullFor();
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) downHandled = false; // a fresh press: nothing left over from an earlier one
            if (helpOpen)
            {
                // the controls page takes every click: the link opens GitHub, anything else closes the page
                if (e.Button == MouseButtons.Left) downHandled = true;
                if (helpLinkR.Contains(Unscale(e.Location)) && e.Button == MouseButtons.Left) { try { Process.Start(new ProcessStartInfo(DevUrl) { UseShellExecute = true }); } catch { } return; }
                ToggleHelp(); return;
            }
            var pt = Unscale(e.Location);
            if (e.Button == MouseButtons.XButton1 && Detail) { Back(); return; }
            // a volume slider grabs the mouse the moment it is pressed (other Settings buttons act on release)
            if (e.Button == MouseButtons.Left && settingsOpen && settingsTab == 1 && settingsAnim > 0.97f)
            {
                var sid = SettingsButtonAt(pt);
                if (sid == "g:sfx" || sid == "g:mus") { downHandled = true; sliderDrag = sid; try { Capture = true; } catch { } SetSlider(sid, pt.X); settingsDirty = true; return; }
            }
            if (e.Button == MouseButtons.Right && !settingsOpen && !quitAsk)
            {
                // right-click a pack or a game: edit it right there
                EditHere(false); // (no downHandled here: a right click never gets a click event to clear it, so it swallowed the next left click)
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (oskOpen)
            {
                for (int i = 0; i < OskCount; i++) if (OskKeyR(i).Contains(pt)) { oskSel = i; OskPress(i); return; }
                if (!OskR.Contains(pt) && !SearchR.Contains(pt)) CloseOsk(false);
                else return;
            }
            if (helpOpen && helpLinkR.Contains(pt)) { downHandled = true; try { Process.Start(new ProcessStartInfo(DevUrl) { UseShellExecute = true }); } catch { } return; } // the GitHub link opens in the browser
            if (helpOpen) { downHandled = true; ToggleHelp(); return; }
            if (!Detail && !settingsOpen && !quitAsk && footR.Contains(pt)) { downHandled = true; ToggleHelp(); return; }
            if (!quitAsk && !settingsOpen && voteAsk && VoteClick(pt)) { downHandled = true; return; }
            if (quitAsk)
            {
                downHandled = true; // this press belonged to the exit box: its release must not click what is behind it
                int qb = -1; for (int qi = 0; qi < QuitBtnCount; qi++) if (QuitBtn(qi).Contains(pt)) qb = qi;
                if (qb >= 0) AnswerButton(qb);
                else if (!QuitBox.Contains(pt)) AnswerQuit(false);
                return;
            }
            if (settingsOpen)
            {
                if (pt.Y < 30 && !CloseR.Contains(pt) && !MinR.Contains(pt))
                    try { var dragFrom = Bounds; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); if (Bounds.Location != dragFrom.Location) EdgeSnap(); } catch { } // the drag ends when SendMessage returns: let go at a screen edge, it snaps
                return;
            }
            if (SearchR.Contains(pt))
            {
                if (query.Length > 0 && ClearR.Contains(pt)) SetQuery("");
                searchFocused = true;
                return;
            }
            searchFocused = false;
            downHandled = false;
            if (catOpen && !closing)
            {
                downHandled = true;
                // category panel: chips toggle; a press anywhere else closes it
                if (catPanelR.Contains(pt))
                {
                    foreach (var kv in catChips) if (kv.Value.Contains(pt)) { ToggleCat(kv.Key); break; }
                    return;
                }
                if (ToolAt(pt) != "cat") { catOpen = false; if (pt.Y > HeaderH) return; }
                downHandled = false;
            }
            if (!closing && !launching)
            {
                // toolbar acts on press: every press counts, even quick repeats on + and -
                var tool = ToolAt(pt);
                if (tool != null) { ToolClick(tool); downHandled = true; return; }
                if (!Detail && t < 0.05f && trackR.Contains(pt))
                {
                    downHandled = true;
                    if (thumbR.Contains(pt)) dragOff = pt.Y - thumbR.Y;
                    else
                    {
                        // press on the track: jump there and keep dragging from the middle of the thumb
                        dragOff = thumbR.Height / 2;
                        float span = trackR.Height - thumbR.Height;
                        if (span > 1) scroll = scrollTarget = Math.Max(0, Math.Min(MaxScroll(), (pt.Y - dragOff - trackR.Y) / span * MaxScroll()));
                    }
                    dragThumb = true;
                    return;
                }
            }
            if (pt.Y < HeaderH && !fullscreen && !(pt.X >= 16 && pt.X < 96) && !InCircle(SfxR, pt) && !FullR.Contains(pt) && !CloseR.Contains(pt) && !MinR.Contains(pt) && !(HasMusic && InCircle(MusicR, pt)) && !InCircle(GearR, pt))
            {
                // drag the window by its header
                try { var dragFrom = Bounds; Native.ReleaseCapture(); Native.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); if (Bounds.Location != dragFrom.Location) EdgeSnap(); } catch { } // the drag ends when SendMessage returns: let go at a screen edge, it snaps
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || closing || launching) return;
            if (downHandled) { downHandled = false; return; }
            var pt = Unscale(e.Location);
            if (CloseR.Contains(pt)) { if (!quitAsk) AskQuit(); return; }
            if (MinR.Contains(pt)) { WindowState = FormWindowState.Minimized; return; }
            if (FullR.Contains(pt) && !settingsOpen) { SetFullscreen(!fullscreen); return; }
            if (settingsOpen) { SettingsClick(pt); settingsDirty = true; return; }
            if (InCircle(GearR, pt)) { OpenSettings(); return; }
            if (HasMusic && InCircle(MusicR, pt)) { musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); Sfx.Play("click"); ShowToast(musicOn ? "Music on" : "Music off"); return; }
            if (InCircle(SfxR, pt) && !settingsOpen) { ToggleSfx(); return; }
            if (!settingsOpen && pt.Y < HeaderH && pt.X >= 16 && pt.X < 16 + 80) { guyJump = 0f; Sfx.Play("boing"); return; }
            if (pt.Y < HeaderH) return;
            if (!Detail)
            {
                if (ToolAt(pt) != null || spinning) return;
                int i = TileAt(pt);
                if (i >= 0 && t < 0.05f)
                {
                    if (!heartR[i].IsEmpty && Draw.Grow(heartR[i], 1.2f).Contains(pt))
                    {
                        var hm = Mid(heartR[i]);
                        ToggleFav(items[i].FavKey, hm.X, hm.Y); favPop[i] = 1f;
                        if (filter == 1) UpdateFilter();
                        return;
                    }
                    Open(i);
                }
            }
            else
            {
                if (t < 0.9f) return;
                var game = sel < packs.Length ? packs[sel].Games : new Game[0];
                if (!hidToggleR.IsEmpty && hidToggleR.Contains(pt)) ToggleHiddenRows();
                else if (overChipHeart >= 0 && overChipHeart < game.Length) { var hm = Mid(chipHeartR[overChipHeart]); ToggleFav(FavKey(packs[sel], game[overChipHeart]), hm.X, hm.Y); if (filter == 1) UpdateFilter(); }
                else if (InCircle(FavR, pt)) { var fm = Mid(FavR); ToggleFav(FavKey(packs[sel], null), fm.X, fm.Y); detailFavPop = 1f; if (filter == 1) UpdateFilter(); }
                else if (prevPackR.Contains(pt)) SwitchPack(-1);
                else if (nextPackR.Contains(pt)) SwitchPack(1);
                else if (overChip >= 0 && overChip < game.Length) PlayGame(game[overChip]);
                else if (PlayR.Contains(pt)) Play();
                else if (packMenuR.Contains(pt)) PlayGame(null);
                else if (BackR.Contains(pt)) Back();
                else if (steamR.Contains(pt) || CoverR.Contains(pt)) Steam();
            }
        }

        bool searchAll; // Ctrl+A in the search box: the next key replaces or deletes everything
        void SetQuery(string q)
        {
            searchAll = false; headerChanged = true;
            query = q;
            UpdateFilter();
            if (Detail && q.Length > 0) Back();
        }

        // the nearest tile in the row above or below (rows can be uneven when grouped under headings)
        int SlotAbove(int s, bool up)
        {
            var cur = SlotRect(s);
            float cx = cur.X + cur.Width / 2;
            int best = -1; float bestRow = float.MaxValue, bestX = float.MaxValue;
            for (int k = 0; k < visible.Count; k++)
            {
                var r = SlotRect(k);
                float dy = up ? cur.Y - r.Y : r.Y - cur.Y;
                if (dy < cur.Height * 0.5f) continue;
                float dx = Math.Abs(r.X + r.Width / 2 - cx);
                if (dy < bestRow - 1 || (Math.Abs(dy - bestRow) <= 1 && dx < bestX)) { best = k; bestRow = dy; bestX = dx; }
            }
            return best;
        }

        // ---- controller / keyboard focus on the toolbar and header buttons
        string uiFocus;
        List<string[]> UiRows()
        {
            var rows = new List<string[]>();
            rows.Add(new[] { "min", "full", "close" });        // window buttons along the top edge
            var head = new List<string> { "search", "sfx", "gear" };      // search and the round header buttons
            if (HasMusic) head.Add("music");
            rows.Add(head.ToArray());
            rows.Add(new[] { "view0", "view1", "f0", "f1", "f2", "minus", "plus", "surprise" });
            if (gamesView)
            {
                rows.Add(GameInfo.BaseTags.Select(x => "t:" + x).Concat(new[] { "cat" }).ToArray());
                if (catSel.Count >= 2) rows.Add(new[] { "any", "all" }); // sits under the sort button
            }
            // Left/Right follow what you see: each row in screen order, left to right
            for (int i = 0; i < rows.Count; i++) rows[i] = rows[i].OrderBy(id => UiRect(id).X).ThenBy(id => UiRect(id).Y).ToArray();
            return rows;
        }

        RectangleF UiRect(string id)
        {
            switch (id)
            {
                case "sfx": return SfxR; case "music": return MusicR; case "gear": return GearR; case "search": return SearchR;
                case "min": return MinR; case "full": return FullR; case "close": return CloseR;
                case "view0": return new RectangleF(ViewR.X, ViewR.Y, ViewR.Width / 2, ViewR.Height);
                case "view1": return new RectangleF(ViewR.X + ViewR.Width / 2, ViewR.Y, ViewR.Width / 2, ViewR.Height);
                case "minus": return MinusR; case "plus": return PlusR; case "surprise": return SurpriseR;
                case "cat": return CatR;
                case "any": return new RectangleF(MatchR.X, MatchR.Y, MatchR.Width / 2, MatchR.Height);
                case "all": return new RectangleF(MatchR.X + MatchR.Width / 2, MatchR.Y, MatchR.Width / 2, MatchR.Height);
            }
            if (id.Length == 2 && id[0] == 'f') { float w = FilterR.Width / 3; return new RectangleF(FilterR.X + (id[1] - '0') * w, FilterR.Y, w, FilterR.Height); }
            if (id.Length == 2 && id[0] == 's') { foreach (var kv in catChips) if (kv.Key == id) return kv.Value; return CatR; }
            if (id.StartsWith("t:")) { int i = Array.IndexOf(GameInfo.BaseTags, id.Substring(2)); if (i >= 0) return TagIconR(i); }
            return RectangleF.Empty;
        }

        void EnterUi(float x)
        {
            var rows = UiRows();
            uiFocus = Nearest(rows[rows.Count - 1], x);
            focusTile = -1; hoverTile = -1;
            Sfx.Play("hover");
        }

        string Nearest(string[] row, float x)
        {
            string best = row[0]; float bd = float.MaxValue;
            foreach (var id in row) { var r = UiRect(id); float d = Math.Abs(r.X + r.Width / 2 - x); if (d < bd) { bd = d; best = id; } }
            return best;
        }

        bool UiKey(Keys k)
        {
            if (Detail || settingsOpen) { uiFocus = null; return false; }
            // the sort menu is a little list of its own
            if (catOpen && uiFocus.Length == 2 && uiFocus[0] == 's')
            {
                int i = uiFocus[1] - '0';
                int row = Array.IndexOf(SortOrder, i);
                if (k == Keys.Up) i = SortOrder[Math.Max(0, row - 1)];
                else if (k == Keys.Down) i = SortOrder[Math.Min(3, row + 1)];
                else if (k == Keys.Enter || k == Keys.Space) { SetSort(i); catOpen = false; uiFocus = "cat"; Sfx.Play("click"); return true; }
                else if (k == Keys.Escape) { catOpen = false; uiFocus = "cat"; return true; }
                else return true;
                uiFocus = "s" + i; Sfx.Play("hover");
                return true;
            }
            var rows = UiRows();
            int r = rows.FindIndex(row => row.Contains(uiFocus));
            if (r < 0) { uiFocus = null; return false; }
            int c = Array.IndexOf(rows[r], uiFocus);
            var cur = UiRect(uiFocus); float cx = cur.X + cur.Width / 2;
            string next = uiFocus;
            switch (k)
            {
                case Keys.Left: next = rows[r][Math.Max(0, c - 1)]; break;
                case Keys.Right: next = rows[r][Math.Min(rows[r].Length - 1, c + 1)]; break;
                case Keys.Up: if (r > 0) next = Nearest(rows[r - 1], cx); break;
                case Keys.Down:
                    // ANY / ALL sit under the sort button only, so the category icons go straight down to the games
                    if (uiFocus.StartsWith("t:")) { LeaveUi(cx); return true; }
                    if (r < rows.Count - 1) next = Nearest(rows[r + 1], cx);
                    else { LeaveUi(cx); return true; }
                    break;
                case Keys.Escape: LeaveUi(cx); return true;
                case Keys.Enter: case Keys.Space: UiActivate(uiFocus); return true;
                default: return false; // other keys (typing, shortcuts) work as usual
            }
            if (next != uiFocus) { uiFocus = next; Sfx.Play("hover"); }
            return true;
        }

        void LeaveUi(float x)
        {
            uiFocus = null;
            if (visible.Count == 0) return;
            // the tile nearest to where you were, in the top row you can see
            int best = visible[0]; float bd = float.MaxValue;
            for (int k = 0; k < visible.Count; k++)
            {
                var r = SlotRect(k);
                if (r.Y - scrollTarget < GridY - 10) continue;
                float d = Math.Abs(r.Y - scrollTarget - GridY) * 4 + Math.Abs(r.X + r.Width / 2 - x);
                if (d < bd) { bd = d; best = visible[k]; }
            }
            focusTile = best;
            Sfx.Play("hover");
        }

        void UiActivate(string id)
        {
            switch (id)
            {
                case "search": uiFocus = null; OpenOsk(); return;
                case "sfx": ToggleSfx(); return;
                case "music": musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); Sfx.Play("click"); ShowToast(musicOn ? "Music on" : "Music off"); return;
                case "gear": uiFocus = null; OpenSettings(); return;
                case "min": WindowState = FormWindowState.Minimized; return;
                case "full": SetFullscreen(!fullscreen); return;
                case "close": uiFocus = null; AskQuit(); return;
                case "cat": ToolClick("cat"); if (catOpen) uiFocus = "s" + sortMode; return;
            }
            ToolClick(id);
            if (!UiRows().Any(row => row.Contains(uiFocus))) uiFocus = null; // e.g. the category row left with the Games view
        }

        // ---- pack page with a controller or arrow keys: the game list on the right, and a left column
        // with ALL PACKS, PLAY, "Open the pack menu instead" and "View on Steam"; the heart sits above the games
        string detailFocus;

        bool openedFromGame;
        int descRow = -1; double descStart; RectangleF descDirty; // the sliding description on the pack page // opened from a game tile: B goes straight back to the grid

        // Pack page with a controller or arrows. The pack itself or one of its games is highlighted
        // (PLAY follows it, so PLAY needs no ring of its own). Up / Down walk the games; past either end
        // of the list you are back on the pack. Left from the pack reaches the links on the left.
        List<string> DetailLeft()
        {
            var l = new List<string> { "back" };
            if (!packMenuR.IsEmpty) l.Add("packmenu");
            if (!steamR.IsEmpty) l.Add("steam");
            return l;
        }

        bool DetailKey(Keys k)
        {
            int ng = packs[sel].Games.Length;
            if (detailFocus == null)
            {
                switch (k)
                {
                    case Keys.Up: case Keys.Down:
                        // above the pack itself is its heart (top right)
                        if (k == Keys.Up && (selGame < 0 || ng == 0)) { detailFocus = "fav"; Sfx.Play("hover"); return true; }
                        if (ng == 0) return true;
                        if (k == Keys.Down)
                        {
                            int nd = NextRow(selGame, 1);
                            if (nd >= ng) { if (!hidToggleR.IsEmpty) { detailFocus = "hid"; selGame = -1; } else selGame = -1; } // past the last: SHOW HIDDEN, or back to the pack
                            else selGame = nd;
                        }
                        else selGame = NextRow(selGame, -1);
                        Sfx.Play("hover"); return true;
                    case Keys.Left:
                        if (selGame >= 0) selGame = -1; // from a game: back to the pack
                        else detailFocus = DetailLeft().Count > 1 ? DetailLeft()[1] : "back";
                        Sfx.Play("hover"); return true;
                    case Keys.Right:
                        if (selGame < 0 && ng > 0)
                        {
                            int f0 = NextRow(-1, 1);
                            if (f0 < ng) selGame = f0; else if (!hidToggleR.IsEmpty) detailFocus = "hid";
                            Sfx.Play("hover");
                        }
                        return true;
                    case Keys.Escape:
                        // a game picked inside the pack: B first returns to the pack
                        if (selGame >= 0 && !openedFromGame) { selGame = -1; Sfx.Play("hover"); return true; }
                        return false; // back to the grid
                }
                return false;
            }
            if (detailFocus == "hid")
            {
                switch (k)
                {
                    case Keys.Escape: detailFocus = null; Sfx.Play("hover"); return true;
                    case Keys.Up: detailFocus = null; selGame = NextRow(packs[sel].Games.Length, -1); Sfx.Play("hover"); return true;
                    case Keys.Enter: case Keys.Space: ToggleHiddenRows(); return true;
                }
                return true;
            }
            if (detailFocus == "fav")
            {
                switch (k)
                {
                    case Keys.Escape: case Keys.Down: detailFocus = null; Sfx.Play("hover"); return true;
                    case Keys.Left: detailFocus = "back"; Sfx.Play("hover"); return true;
                    case Keys.Enter: case Keys.Space:
                        { var fm = Mid(FavR); ToggleFav(FavKey(packs[sel], null), fm.X, fm.Y); detailFavPop = 1f; if (filter == 1) UpdateFilter(); }
                        return true;
                }
                return true;
            }
            if (k == Keys.Escape || k == Keys.Right) { detailFocus = null; Sfx.Play("hover"); return true; }
            var left = DetailLeft();
            int i = Math.Max(0, left.IndexOf(detailFocus));
            switch (k)
            {
                case Keys.Up: if (i > 0) { detailFocus = left[i - 1]; Sfx.Play("hover"); } return true;
                case Keys.Down: if (i < left.Count - 1) { detailFocus = left[i + 1]; Sfx.Play("hover"); } return true;
                case Keys.Left: return true;
                case Keys.Enter: case Keys.Space:
                    string f = detailFocus;
                    if (f == "back") { detailFocus = null; Back(); }
                    else if (f == "packmenu") PlayGame(null);
                    else if (f == "steam") Steam();
                    return true;
            }
            return false;
        }

        void DrawDetailFocus(Gfx g)
        {
            if (!Detail || t < 0.9f || settingsOpen) return;
            if (detailFocus == null)
            {
                // the pack itself is highlighted: a ring around its cover
                return; // the pack itself needs no ring: PLAY lighting up says it all
            }
            RectangleF r;
            switch (detailFocus)
            {
                case "back": r = BackR; break;
                case "packmenu": r = packMenuR; break;
                case "steam": r = steamR; break;
                case "fav": r = FavR; break;
                default: return;
            }
            if (r.IsEmpty) { detailFocus = null; return; }
            // the focused button lights up on its own (see backSel, favHover, packMenuHover, steamHover)
        }

        // the arrow disappears while the controller is in use and comes back when the mouse moves
        bool mouseHidden;
        void HideMouse(bool hide)
        {
            if (hide == mouseHidden) return;
            mouseHidden = hide;
            try { if (hide) Cursor.Hide(); else Cursor.Show(); } catch { }
        }

        void ToggleSfx()
        {
            Sfx.On = !Sfx.On; prefs.SoundsOff = !Sfx.On; prefs.Save();
            if (Sfx.On) Sfx.Play("click"); else Sfx.Stop();
            ShowToast(Sfx.On ? "Sound effects on" : "Sound effects off");
        }

        void DrawUiFocus(Gfx g)
        {
            if (uiFocus == null || Detail || settingsOpen) return;
            bool sortItem = catOpen && uiFocus.Length == 2 && uiFocus[0] == 's';
            if (!sortItem && !UiRows().Any(row => row.Contains(uiFocus))) { uiFocus = null; return; } // e.g. a category after switching to Packs
            var r = UiRect(uiFocus);
            if (r.IsEmpty) return;
            float pulse = 0.65f + 0.35f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6);
            // the ring hugs what you see: segment pills sit 3 inside their cell
            bool seg = uiFocus.StartsWith("view") || (uiFocus.Length == 2 && uiFocus[0] == 'f');
            if (uiFocus == "min" || uiFocus == "full" || uiFocus == "close")
            {
                // around the hanging cardboard tag itself
                int ti = uiFocus == "min" ? 0 : uiFocus == "full" ? 1 : 2;
                float ax = r.X + r.Width / 2, str = 0.5f + ti * 0.8f;
                r = new RectangleF(ax - 12.2f - 3, str - 3, 24.3f + 6, 17.1f + 6);
                using (var pen = new Pen(C.A(C.Yellow, 0.65f + 0.35f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6)), 2.5f)) using (var path = Draw.RR(r, 8)) g.DrawPath(pen, path);
                return;
            }
            else if (seg) r.Inflate(-1, -1);
            else if (uiFocus == "any" || uiFocus == "all") r.Inflate(0.5f, 0.5f);
            else if (uiFocus.StartsWith("t:"))
            {
                // a category: hug the icon and its label, not the whole stretched cell
                // one ring, right on the category's own outline (no second ring around a picked one)
                r = TagHug(Array.IndexOf(GameInfo.BaseTags, uiFocus.Substring(2)));
                using (var pen = new Pen(C.A(C.Yellow, 0.7f + 0.3f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6)), 2.5f)) using (var path = Draw.RR(r, 12)) g.DrawPath(pen, path);
                return;
            }
            else r.Inflate(2, 2);
            bool round = uiFocus == "sfx" || uiFocus == "music" || uiFocus == "gear" || uiFocus == "minus" || uiFocus == "plus";
            using (var pen = new Pen(C.A(C.Yellow, pulse), 2.5f))
            {
                if (round) g.DrawEllipse(pen, r);
                else using (var path = Draw.RR(r, uiFocus.StartsWith("t:") ? 10 : r.Height / 2)) g.DrawPath(pen, path);
            }
        }

        void ScrollToSlot(int s)
        {
            if (s < 0) return;
            var fr = SlotRect(s);
            if (fr.Y - scrollTarget < GridY) scrollTarget = fr.Y - GridY;
            if (fr.Y + fr.Height + CapH - scrollTarget > GridBottom) scrollTarget = fr.Y + fr.Height + CapH - GridBottom;
            scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget));
        }

        // ---- Surprise me: a highlight hops across the tiles, slows down and lands on a random game
        // that fits the current view, search, filter and player count
        void Surprise()
        {
            if (Detail || t > 0.05f || spinning) return;
            var cands = new List<int[]>(); // { item, game (-1 = whole pack) }
            foreach (int i in visible)
            {
                var it = items[i];
                if (!it.P.Installed || it.Rec) continue; // the picks row repeats games already in the grid
                if (it.G != null) { cands.Add(new[] { i, it.GI }); continue; }
                if (it.P.Games.Length == 0) { cands.Add(new[] { i, -1 }); continue; }
                for (int gi = 0; gi < it.P.Games.Length; gi++) if (Fits(it.P.Games[gi])) cands.Add(new[] { i, gi });
            }
            if (cands.Count == 0)
            {
                ShowToast(visible.Count == 0 ? "Nothing to pick from. Try another filter." : "None of these are installed yet");
                Sfx.Play("nope");
                return;
            }
            var pick = cands[rng.Next(cands.Count)];
            var onScreen = visible.Where(i =>
            {
                var r = SlotRect(SlotOf(i));
                return r.Y - scrollTarget >= GridY - 10 && r.Bottom - scrollTarget <= GridBottom;
            }).ToList();
            if (onScreen.Count == 0) onScreen = visible.ToList();
            spinSeq = new List<int>();
            int hops = visible.Count <= 1 ? 0 : 14 + rng.Next(5);
            int prev = -1;
            for (int k = 0; k < hops; k++)
            {
                int c = onScreen[rng.Next(onScreen.Count)];
                if (onScreen.Count > 1) while (c == prev) c = onScreen[rng.Next(onScreen.Count)];
                spinSeq.Add(c); prev = c;
            }
            if (spinSeq.Count > 0 && spinSeq[spinSeq.Count - 1] == pick[0] && onScreen.Count > 1) spinSeq.RemoveAt(spinSeq.Count - 1);
            spinSeq.Add(pick[0]);
            spinGame = pick[1]; spinStep = 0; spinning = true;
            nextSpin = clock.Elapsed.TotalMilliseconds;
            searchFocused = false; hoverTile = -1; overTool = null;
            Cursor = Cursors.Default;
        }

        void SpinTick(double now)
        {
            if (now < nextSpin) return;
            if (spinStep < spinSeq.Count)
            {
                focusTile = spinSeq[spinStep];
                if (spinStep == spinSeq.Count - 1) ScrollToSlot(SlotOf(focusTile));
                spinStep++;
                if (spinStep < spinSeq.Count) Sfx.Play("tick");
                else
                {
                    // landed: fanfare, confetti and a happy box guy
                    Sfx.Play("win");
                    var sr = SlotRect(SlotOf(focusTile));
                    Confetti(sr.X + sr.Width / 2, sr.Y - scrollTarget + sr.Height / 2, 70, 2.2f);
                    guyJump = 0f;
                }
                float k = (float)spinStep / spinSeq.Count;
                nextSpin = now + 55 + 300 * k * k * k; // quick hops first, then slower and slower
                if (spinStep == spinSeq.Count) nextSpin = now + 560; // a short beat on the winner
                return;
            }
            spinning = false;
            int win = spinSeq[spinSeq.Count - 1];
            if (win >= 0 && win < items.Length && match[win]) Open(win, spinGame);
        }

        void StopSpin() { spinning = false; }

        // opens the pack page from a tile; from a game tile (or a surprise pick) that game is selected
        void Open(int i) { Open(i, items[i].GI); }
        void Open(int i, int game)
        {
            heroItem = i; sel = items[i].PI; selGame = game; detailFocus = null; openedFromGame = game >= 0; showHiddenRows = false;
            // opening a game: its picture is the cover from the start (no flash of the pack cover)
            var og = game >= 0 && game < items[i].P.Games.Length ? items[i].P.Games[game] : null;
            artOldKey = null; artOldA = 0;
            if (og != null && HasArt(og)) { artCurKey = og.Norm; artCurA = 1; } else { artCurKey = null; artCurA = 0; }
            Sfx.Play("open");
            hoverTile = -1; focusTile = i; tTarget = 1f; searchFocused = false; Cursor = Cursors.Default;
            overTool = null;
        }
        // ---- flip to the previous / next pack without leaving the pack page (buttons at the bottom right,
        // LB / RB on a controller, Page Up / Page Down or [ ] on the keyboard). It follows the order of the
        // tiles you came from (so with Favorites on, it only flips through your favorite packs).
        List<int> PackOrder()
        {
            var l = new List<int>();
            // packs flip between packs, standalone games between standalone games (in the order the grid shows them)
            bool solo = sel < packs.Length && IsStandalone(packs[sel]);
            if (!gamesView) foreach (int v in visible) if (v < items.Length && items[v].G == null && !l.Contains(items[v].PI) && IsStandalone(items[v].P) == solo) l.Add(items[v].PI);
            if (l.Count == 0 || !l.Contains(sel))
            {
                l.Clear();
                var ks = Enumerable.Range(0, packs.Length).Where(k => IsStandalone(packs[k]) == solo);
                if (solo) ks = ks.OrderBy(k => SortName(packs[k].Name), StringComparer.OrdinalIgnoreCase);
                l.AddRange(ks);
            }
            return l;
        }
        int NeighborPack(int dir)
        {
            var l = PackOrder();
            if (l.Count < 2) return -1;
            int at = Math.Max(0, l.IndexOf(sel));
            return l[(at + dir + l.Count) % l.Count];
        }
        string titleFor; double titleStart;
        // text too long for its space slides left until its end shows, waits, slides back, waits, and so on
        // (no wrap-around copy of the text chasing itself)
        static float PingPong(double ms, float dist, float speed, double waitMs)
        {
            if (ms <= 0 || dist <= 0) return 0;
            double travel = dist / speed * 1000.0, period = 2 * (travel + waitMs), u = ms % period;
            Func<double, float> ease = x => (float)(x * x * (3 - 2 * x));
            if (u < travel) return dist * ease(u / travel);
            u -= travel; if (u < waitMs) return dist;
            u -= waitMs; if (u < travel) return dist * (1 - ease(u / travel));
            return 0;
        }
        float packSlide; // -1..1 while the page slides to another pack
        void SwitchPack(int dir)
        {
            if (!Detail || t < 0.9f) return;
            int to = NeighborPack(dir);
            if (to < 0 || to == sel) return;
            sel = to; selGame = -1; openedFromGame = false; detailFocus = null; descRow = -1; showHiddenRows = false;
            artOldKey = null; artOldA = 0; artCurKey = null; artCurA = 0;
            overChip = overChipHeart = -1;
            for (int k = 0; k < chipHover.Length; k++) chipHover[k] = 0;
            // going back later flies the cover home to this pack's own tile, when it has one
            heroItem = -1;
            for (int k = 0; k < items.Length; k++) if (items[k].G == null && items[k].PI == to) { heroItem = k; break; }
            if (heroItem >= 0) focusTile = heroItem;
            packSlide = prefs.LessMotion ? 0 : dir;
            Sfx.Play("hover"); FullFor(500);
        }

        void Back()
        {
            if (tTarget > 0.5f) Sfx.Play("back");
            tTarget = 0f;
            focusTile = heroItem >= 0 && heroItem < match.Length && match[heroItem] ? heroItem : -1;
            overPlay = overBack = overSteam = overFav = overPackMenu = false; overChip = overChipHeart = -1;
            Cursor = Cursors.Default;
        }
        void Steam() { var u = packs[sel].Steam; if (string.IsNullOrEmpty(u)) return; try { Process.Start(u); } catch { } }

        void Play()
        {
            var p = packs[sel];
            PlayGame(selGame >= 0 && selGame < p.Games.Length ? p.Games[selGame] : null);
        }

        // ---- back to the launcher when the game closes
        volatile bool hiddenForGame;
        bool launching;

        void StartGameWatch(Process proc, string exe)
        {
            launching = true;
            closeFade = 1f;
            hoverTile = -1; overChip = -1;
            string procName = Path.GetFileNameWithoutExtension(exe);
            var watcher = new System.Threading.Thread(() =>
            {
                try
                {
                    var started = DateTime.Now;
                    bool sawWindow = WaitForGameWindowToClose(proc);
                    // A pack that quits within a few seconds without ever showing a window has most likely
                    // restarted itself: only then wait briefly for the new copy and watch that one instead.
                    if (!sawWindow && (DateTime.Now - started).TotalSeconds < 8)
                    {
                        var until = DateTime.Now.AddSeconds(proc == null ? 30 : 4); // through Steam: Steam may take a while
                        while (DateTime.Now < until)
                        {
                            Process again = null;
                            try { again = Process.GetProcessesByName(procName).FirstOrDefault(); } catch { }
                            if (again != null) { WaitForGameWindowToClose(again); break; }
                            System.Threading.Thread.Sleep(100);
                        }
                    }
                }
                catch (Exception ex) { Paths.Log(ex, "game watch"); }
                try { BeginInvoke(new Action(ReturnFromGame)); } catch { }
            });
            watcher.IsBackground = true;
            watcher.Name = "game watch";
            watcher.Start();
        }

        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);

        // Returns as soon as the game's window is gone (no need to wait for the game to finish cleaning up).
        // The result says whether a game window was ever seen.
        static bool WaitForGameWindowToClose(Process p)
        {
            if (p == null) return false;
            bool sawWindow = false;
            DateTime goneSince = DateTime.MaxValue;
            while (true)
            {
                try
                {
                    if (p.HasExited) return sawWindow;
                    p.Refresh();
                    IntPtr h = p.MainWindowHandle;
                    bool visible = false;
                    try { visible = h != IntPtr.Zero && IsWindowVisible(h); } catch { visible = h != IntPtr.Zero; }
                    if (visible) { sawWindow = true; goneSince = DateTime.MaxValue; }
                    else if (sawWindow)
                    {
                        // the window must stay gone for half a second, so a quick switch to fullscreen
                        // (where the window is briefly replaced) never brings the launcher back mid-game
                        if (goneSince == DateTime.MaxValue) goneSince = DateTime.Now;
                        else if ((DateTime.Now - goneSince).TotalMilliseconds >= 500) return true;
                    }
                }
                catch { return sawWindow; }
                System.Threading.Thread.Sleep(100);
            }
        }

        void HideForGame()
        {
            if (settingsOpen) CloseSettings();
            hiddenForGame = true;
            try { if (guyWin != null) guyWin.Hide(); } catch { } // his own window: hidden too
            try { Hide(); } catch { }
            TrimMemory("game running"); // the game gets the memory instead
            Paths.Trace("hidden while the game runs");
        }

        void ReturnFromGame()
        {
            if (IsDisposed || loopDead) return;
            Paths.Trace("game closed, back to the launcher");
            launching = false;
            try { CountPlayTime(); } catch (Exception ex) { Paths.Log(ex, "play time"); }
            PutIntrosBack();
            // back to the main grid
            tTarget = 0f; t = 0f; query = ""; searchFocused = false; UpdateFilter();
            foreach (var p in packs) p.Installed = File.Exists(ExePath(p));
            DropTileImages();
            appear = 0f; closeFade = 1f;
            try { Opacity = 0; } catch { }
            lastMs = clock.Elapsed.TotalMilliseconds;
            hiddenForGame = false;
            try { Show(); WindowState = FormWindowState.Normal; Activate(); } catch { }
            // same safety net as on start: never stay invisible
            var safety = new Timer { Interval = 1500 };
            safety.Tick += delegate { safety.Stop(); safety.Dispose(); if (appear < 1f) { appear = 1f; EndSeeThrough(); } };
            safety.Start();
            Invalidate();
        }

        // ---- skipping the Jackbox logo video: it is renamed while the pack runs, then named back
        const string IntroFile = "developerintro.usm", IntroAside = ".boxguy-skip";
        void MoveIntro(string dir)
        {
            try
            {
                string f = Path.Combine(Path.Combine(dir, "videos"), IntroFile);
                if (!File.Exists(f) || File.Exists(f + IntroAside)) return;
                File.Move(f, f + IntroAside);
                if (prefs.MovedIntros == null) prefs.MovedIntros = new List<string>();
                prefs.MovedIntros.Add(f); prefs.Save(); // saved first, so a crash still puts it back on the next start
                Paths.Trace("logo video moved aside: " + f);
            }
            catch (Exception ex) { Paths.Log(ex, "skip logo"); }
        }
        void PutIntrosBack()
        {
            if (prefs.MovedIntros == null || prefs.MovedIntros.Count == 0) return;
            foreach (var f in prefs.MovedIntros.ToList())
            {
                try
                {
                    if (File.Exists(f + IntroAside) && !File.Exists(f)) File.Move(f + IntroAside, f);
                    if (File.Exists(f) || !File.Exists(f + IntroAside)) prefs.MovedIntros.Remove(f);
                    Paths.Trace("logo video put back: " + f);
                }
                catch (Exception ex) { Paths.Log(ex, "put logo back"); } // the game may still hold it: tried again next time
            }
            prefs.Save();
        }

        // game == null opens the pack menu; otherwise the pack starts straight in that game
        void PlayGame(Game game)
        {
            var p = packs[sel];
            var exe = ExePath(p);
            if (!File.Exists(exe))
            {
                p.Installed = false;
                Bitmap stale; if (tileImgs.TryGetValue(p, out stale)) { stale.Dispose(); tileImgs.Remove(p); }
                foreach (var d in tileBank.Values) if (d.TryGetValue(p, out stale)) { stale.Dispose(); d.Remove(p); }
                return;
            }
            try
            {
                var dir = Path.GetDirectoryName(exe);
                Directory.SetCurrentDirectory(dir);
                if (prefs.SkipLogo) MoveIntro(dir);
                if (p.Args != null && p.Args.StartsWith("steam:"))
                {
                    // started through Steam (it passes the game's own launch setting)
                    Paths.Trace("launch " + p.Name + " through Steam");
                    Process.Start("steam://rungameid/" + p.Args.Substring(6));
                    RememberPlayed(p, game);
                    Sfx.Play("launch");
                    StartGameWatch(null, exe);
                    return;
                }
                var psi = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = true };
                if (game != null && game.LaunchPath != null)
                    psi.Arguments = "-launchTo " + game.LaunchPath + " -jbg.config isBundle=false";
                else if (!string.IsNullOrEmpty(p.Args)) psi.Arguments = p.Args;
                Paths.Trace("launch " + p.Name + (game != null ? " / " + game.Name : "") + " " + psi.Arguments);
                var proc = Process.Start(psi);
                RememberPlayed(p, game);
                Sfx.Play("launch");
                StartGameWatch(proc, exe);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not start the game:\n" + ex.Message, "Launch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            FullFor();
            base.OnKeyPress(e);
            if (closing || settingsOpen || spinning || char.IsControl(e.KeyChar)) return;
            if (e.KeyChar == ' ' && query.Length == 0 && !searchFocused) return;
            if (query.Length >= 40) return;
            searchFocused = true;
            SetQuery((searchAll ? "" : query) + e.KeyChar); // typing over a selection replaces it
            e.Handled = true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            FullFor();
            if (closing || launching) return true;
            if (helpOpen) { ToggleHelp(); return true; } // any key closes the shortcuts list
            if ((keyData == Keys.F1 || keyData == (Keys.Shift | Keys.OemQuestion)) && !settingsOpen && !quitAsk && !(searchFocused && query.Length > 0)) { ToggleHelp(); return true; }
            if (searchAll) switch (keyData & Keys.KeyCode) // moving away (arrows, Tab, Enter, Esc...) drops the selection
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: case Keys.Home: case Keys.End:
                    case Keys.Tab: case Keys.Enter: case Keys.Escape: searchAll = false; headerChanged = true; break;
                }
            if (oskOpen && !quitAsk && (oskTarget == null || fromPad))
            {
                switch (keyData)
                {
                    case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return OskKeyNav(keyData);
                    case Keys.Enter: OskPress(oskSel); return true;
                    case Keys.Escape: CloseOsk(true); return true;
                }
                // a real keyboard still types as usual
            }
            if (quitAsk)
            {
                if (keyData == Keys.Enter || keyData == Keys.Space) AnswerQuit(true);
                else if (keyData == Keys.Escape) AnswerQuit(false);
                return true;
            }
            if (settingsOpen)
            {
                if (fromPad && SettingsPadKey(keyData)) return true;
                if (keyData == Keys.Escape) { CloseSettings(); return true; }
                return base.ProcessCmdKey(ref msg, keyData);
            }
            if (spinning)
            {
                if (keyData == Keys.Escape) StopSpin();
                return true; // the pick is on its way: keys wait
            }
            if (catOpen && !(uiFocus != null && uiFocus.Length == 2 && uiFocus[0] == 's')
                && (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Enter || keyData == Keys.Space))
                uiFocus = "s" + sortMode; // the sort menu was opened with the mouse: the keys still drive it
            if (uiFocus != null && UiKey(keyData)) return true;
            if (Detail && t > 0.9f && DetailKey(keyData)) return true;
            switch (keyData)
            {
                case Keys.Control | Keys.Oemcomma:
                    OpenSettings(); return true;
                case Keys.Control | Keys.Shift | Keys.P:
                    perfOn = !perfOn; perfFrom = clock.Elapsed.TotalMilliseconds; perfFrames = 0; perfMs = 0; perfFull = 0;
                    ShowToast(perfOn ? "Speed check on: writing to data\\startup.log" : "Speed check off");
                    return true;
                case Keys.Control | Keys.Shift | Keys.G:
                    SwitchCard(card == null, false); return true;
                case Keys.F11:
                case Keys.Alt | Keys.Enter:
                    SetFullscreen(!fullscreen); return true;
                case Keys.Tab:
                case Keys.Shift | Keys.Tab:
                    if (!Detail && !searchFocused) SetView(!gamesView);
                    else if (!Detail) { searchFocused = false; SetView(!gamesView); }
                    return true;
                case Keys.Control | Keys.R:
                    if (Detail) Back();
                    Surprise(); return true;
                case Keys.D1: case Keys.D2: case Keys.D3: case Keys.D4: case Keys.D5:
                case Keys.D6: case Keys.D7: case Keys.D8: case Keys.D9:
                    if (Detail && query.Length == 0 && !searchFocused)
                    {
                        int gi = keyData - Keys.D1;
                        if (gi < packs[sel].Games.Length && packs[sel].Installed) PlayGame(packs[sel].Games[gi]);
                        return true;
                    }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.Control | Keys.Oemplus: case Keys.Control | Keys.Add:
                    if (!Detail && !settingsOpen) ResizeTiles(1); return true;
                case Keys.Control | Keys.OemMinus: case Keys.Control | Keys.Subtract:
                    if (!Detail && !settingsOpen) ResizeTiles(-1); return true;
                case Keys.Control | Keys.D0: case Keys.Control | Keys.NumPad0:
                    if (!Detail && !settingsOpen) ResizeTiles(0); return true;
                case Keys.PageUp: case Keys.OemOpenBrackets:
                    if (Detail) { SwitchPack(-1); return true; }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.PageDown: case Keys.OemCloseBrackets:
                    if (Detail) { SwitchPack(1); return true; }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.F2: case Keys.Control | Keys.E:
                    EditHere(false); return true;
                case Keys.Control | Keys.M:
                    musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); ShowToast(musicOn ? "Music on" : "Music off"); return true;
                case Keys.Control | Keys.F:
                    searchFocused = true; if (Detail) Back(); return true;
                case Keys.Escape:
                    if (catOpen) catOpen = false;
                    else if (query.Length > 0) { SetQuery(""); searchFocused = false; }
                    else if (searchFocused) searchFocused = false;
                    else if (Detail) Back();
                    else if (fullscreen) SetFullscreen(false); // nothing else to close: Esc leaves full screen
                    return true;
                case Keys.Control | Keys.A:
                    if (query.Length > 0 && !Detail) { searchAll = true; searchFocused = true; headerChanged = true; }
                    return true;
                case Keys.Delete:
                    if (searchAll || (searchFocused && query.Length > 0)) { SetQuery(""); return true; }
                    return base.ProcessCmdKey(ref msg, keyData);
                case Keys.Back:
                    if (searchAll && query.Length > 0) SetQuery("");
                    else if (query.Length > 0 && (searchFocused || !Detail)) SetQuery(query.Substring(0, query.Length - 1));
                    else if (Detail) Back();
                    return true;
                case Keys.Control | Keys.Back:
                    SetQuery(""); return true;
                case Keys.Enter:
                    if (Detail) Play();
                    else
                    {
                        int target = focusTile >= 0 && match[focusTile] ? focusTile : hoverTile >= 0 ? hoverTile : (visible.Count > 0 ? (query.Length > 0 || heroItem < 0 || !match[heroItem] ? visible[0] : heroItem) : -1);
                        if (target >= 0) Open(target);
                    }
                    return true;
                case Keys.Space:
                    if (query.Length > 0 || searchFocused) return base.ProcessCmdKey(ref msg, keyData);
                    if (Detail) Play();
                    else
                    {
                        int target = focusTile >= 0 ? focusTile : hoverTile >= 0 ? hoverTile : heroItem;
                        if (target >= 0 && target < match.Length && match[target]) Open(target);
                    }
                    return true;
                case Keys.Up: case Keys.Down:
                    if (Detail)
                    {
                        // pick a game on the pack page (above the first one = the whole pack)
                        int ng = packs[sel].Games.Length;
                        if (ng == 0) return true;
                        int before = selGame;
                        if (keyData == Keys.Down) { int nd = NextRow(selGame, 1); if (nd < ng) selGame = nd; }
                        else selGame = NextRow(selGame, -1);
                        if (selGame != before) Sfx.Play("hover");
                        return true;
                    }
                    goto case Keys.Left;
                case Keys.Left: case Keys.Right:
                    if (!Detail && visible.Count > 0)
                    {
                        searchFocused = false;
                        int cur = focusTile >= 0 ? focusTile : (hoverTile >= 0 ? hoverTile : -1);
                        int s = cur >= 0 ? visible.IndexOf(cur) : -1;
                        if (s < 0) { focusTile = visible[0]; return true; }
                        if (keyData == Keys.Left) s = Math.Max(0, s - 1);
                        if (keyData == Keys.Right) s = Math.Min(visible.Count - 1, s + 1);
                        if (keyData == Keys.Up || keyData == Keys.Down)
                        {
                            int ns = SlotAbove(s, keyData == Keys.Up);
                            if (ns < 0)
                            {
                                if (keyData == Keys.Up) { EnterUi(SlotRect(s).X + SlotRect(s).Width / 2); return true; } // top row: up into the toolbar
                                ns = s;
                            }
                            s = ns;
                        }
                        if (focusTile != visible[s]) Sfx.Play("hover");
                        focusTile = visible[s]; hoverTile = -1;
                        ScrollToSlot(s);
                    }
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // =================================================================
        // Settings: Update Catalog (add, edit, hide or remove packs)
        // =================================================================
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        class Entry { public string Key, Name, BuiltinKey; public Pack P; public bool Hidden, IsCustom, Edited; public int CIdx = -1, Order, Found = -1; public string Disp; }

        bool settingsOpen, overGear, fetching, controlsShown; int controlsTab = -1;
        float settingsAnim, gearSpin, gearHover, listScroll;
        string overBtn, editKey, pendingCover, settingsMsg, previewKey;
        bool settingsMsgOk;
        Pack editingPack;
        Image previewImg;
        readonly Dictionary<string, float> btnHover = new Dictionary<string, float>();
        TextBox tbName, tbFolder, tbExe, tbSteam, tbDesc, tbGames;
        TextBox[] Visibles { get { return settingsTab == 2 ? new[] { tbGName, tbGDesc } : new[] { tbName, tbExe, tbSteam, tbDesc, tbGames }; } }
        TextBox[] AllBoxes { get { return new[] { tbName, tbExe, tbSteam, tbDesc, tbGames, tbGName, tbGDesc }; } }

        static readonly RectangleF ModalR = new RectangleF(80, 40, 880, 560);
        static float LX { get { return ModalR.X + 38; } }
        static float RX { get { return ModalR.X + 370; } }
        const float LW = 292, RWd = 472, RowH = 44, RowGap = 6;
        static RectangleF ListR { get { return new RectangleF(LX, ModalR.Y + 124, LW, 200); } }
        static RectangleF FName { get { return new RectangleF(RX, ModalR.Y + 122, RWd, 34); } }
        static RectangleF FExe { get { return new RectangleF(RX, ModalR.Y + 186, RWd - 110, 34); } }
        static RectangleF FSteam { get { return new RectangleF(RX, ModalR.Y + 250, RWd - 130, 34); } }
        static RectangleF FDesc { get { return new RectangleF(RX, ModalR.Y + 314, RWd, 48); } }
        static RectangleF FGames { get { return new RectangleF(RX, ModalR.Y + 392, RWd, 88); } }
        static RectangleF Thumb { get { return new RectangleF(LX, ModalR.Y + 378, 166, 76); } }
        static RectangleF JumpR { get { return new RectangleF(LX, ModalR.Bottom - 46, 160, 30); } }
        static RectangleF MotionR { get { return new RectangleF(LX + 168, ModalR.Bottom - 46, 148, 30); } }
        static RectangleF SaveR { get { return new RectangleF(RX + RWd - 200, ModalR.Y + 508, 200, 34); } }
        static RectangleF CancelR { get { return new RectangleF(RX, ModalR.Y + 508, 110, 34); } }
        static RectangleF ResetR { get { return new RectangleF(RX + 120, ModalR.Y + 508, 160, 34); } }

        static int PackOrder(string shortName)
        {
            var m = System.Text.RegularExpressions.Regex.Match(shortName ?? "", @"^Party Pack (\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success ? int.Parse(m.Groups[1].Value) : 100000;
        }

        List<Entry> entriesCache;
        List<Entry> Entries()
        {
            if (entriesCache != null) return entriesCache;
            var list = new List<Entry>();
            foreach (var b in Data.All())
            {
                int idx = custom.FindIndex(c => c.Replaces == b.BuiltinKey);
                bool hidden = idx >= 0 && custom[idx].Hidden;
                var p = packs.FirstOrDefault(x => !x.Custom && x.BuiltinKey == b.BuiltinKey);
                list.Add(new Entry { Key = "b:" + b.BuiltinKey, BuiltinKey = b.BuiltinKey, P = hidden ? null : p, Name = hidden || p == null ? b.Name : p.Name, Hidden = hidden, Edited = idx >= 0 && !hidden, CIdx = idx, Order = PackOrder(b.Short), Disp = hidden || p == null ? b.Short : p.Short });
            }
            for (int i = 0; i < custom.Count; i++)
            {
                if (custom[i].Replaces != null) continue;
                var p = packs.FirstOrDefault(x => x.Custom && x.CustomIndex == i);
                list.Add(new Entry { Key = "c:" + i, P = custom[i].Hidden ? null : p, Hidden = custom[i].Hidden, Name = custom[i].Name, IsCustom = true, CIdx = i, Order = PackOrder(Catalog.ShortName(custom[i].Name)), Disp = Catalog.ShortName(custom[i].Name) });
            }
            for (int i = 0; i < foundAsk.Count; i++) list.Add(new Entry { Key = "fd:" + i, Name = foundAsk[i].Name, Disp = foundAsk[i].Name, Found = i, Order = -1 }); // on top, so you see them
            return entriesCache = list.Select((e, i) => new { e, i }).OrderBy(x => x.e.Order).ThenBy(x => x.i).Select(x => x.e).ToList();
        }

        float MaxListScroll(int count) { return Math.Max(0, count * (RowH + RowGap) - RowGap - ListR.Height); }

        RectangleF RowRect(int i) { return new RectangleF(ListR.X, ListR.Y + i * (RowH + RowGap) - listScroll, ListR.Width - 10, RowH); }

        List<KeyValuePair<string, RectangleF>> SettingsButtons()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            Action<string, RectangleF> add = (id, r) => l.Add(new KeyValuePair<string, RectangleF>(id, r));
            add("close", new RectangleF(ModalR.Right - 56, ModalR.Y + 22, 32, 32));
            add("tab:1", TabR(0)); add("tab:0", TabR(1)); add("tab:3", TabR(2));
            if (settingsTab == 1) { foreach (var kv in GeneralButtons()) l.Add(kv); return l; }
            if (settingsTab == 3) { var dc = StatsDataR; float bw = (dc.Width - 32 - 16) / 3; add("g:backup", new RectangleF(dc.X + 16, dc.Bottom - 46, bw, 30)); add("g:restore", new RectangleF(dc.X + 16 + bw + 8, dc.Bottom - 46, bw, 30)); add("g:reset", new RectangleF(dc.X + 16 + 2 * (bw + 8), dc.Bottom - 46, bw, 30)); return l; }
            if (settingsTab == 2) { foreach (var kv in GameEditButtons()) if (!kv.Key.StartsWith("tab:")) l.Add(kv); return l; }
            add("browse", new RectangleF(RX + RWd - 100, FExe.Y, 100, 34));
            add("steam", new RectangleF(RX + RWd - 120, FSteam.Y, 120, 34));
            add("img", new RectangleF(LX + 180, Thumb.Y, 112, 34));
            add("imgauto", new RectangleF(LX + 180, Thumb.Y + 42, 112, 34));
            add("save", SaveR);
            if (editKey != null) add("cancel", CancelR);
            if (editKey != null && editKey.StartsWith("b:") && custom.Any(c => c.Replaces == editKey.Substring(2))) add("reset", ResetR);
            var es = Entries();
            for (int i = 0; i < es.Count; i++)
            {
                var r = RowRect(i);
                if (r.Bottom < ListR.Y + 6 || r.Y > ListR.Bottom - 6) continue;
                var br = new RectangleF(r.Right - 32, r.Y + 9, 26, 26);
                add((es[i].Hidden ? "rs:" : "rm:") + es[i].Key, br);
                add("row:" + es[i].Key, r);
            }
            return l;
        }

        string SettingsButtonAt(PointF pt)
        {
            foreach (var b in SettingsButtons())
            {
                if (b.Key.StartsWith("row:") || b.Key.StartsWith("rm:") || b.Key.StartsWith("rs:"))
                    if (!ListR.Contains(pt)) continue;
                if (b.Value.Contains(pt)) return b.Key;
            }
            return null;
        }

        void BuildSettingsControls()
        {
            Func<RectangleF, bool, TextBox> make = (r, multi) =>
            {
                var tb = new TextBox
                {
                    BorderStyle = BorderStyle.None, BackColor = C.Panel2, ForeColor = Color.White,
                    Font = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point), Visible = false,
                    Multiline = multi, AcceptsReturn = multi, WordWrap = multi
                };
                if (multi)
                {
                    tb.ScrollBars = ScrollBars.None; // the Windows scrollbar is a white box here: a slim one is drawn in Field instead
                    tb.MouseWheel += (o, e) =>
                    {
                        if (IsMono) return;
                        Native.SendMessage(tb.Handle, 0x00B6 /* EM_LINESCROLL */, IntPtr.Zero, (IntPtr)(-Math.Sign(e.Delta) * 2));
                        var he = e as HandledMouseEventArgs; if (he != null) he.Handled = true;
                        settingsDirty = true; panelSnapStale = true;
                    };
                    tb.KeyUp += delegate { settingsDirty = true; };
                    tb.MouseUp += delegate { settingsDirty = true; };
                }
                Controls.Add(tb);
                tbLayout.Add(new KeyValuePair<TextBox, RectangleF>(tb, r));
                PlaceTextBox(tb, r);
                tb.GotFocus += delegate { settingsDirty = true; };
                tb.LostFocus += delegate { settingsDirty = true; };
                tb.TextChanged += delegate { settingsDirty = true; };
                return tb;
            };
            tbName = make(FName, false);
            tbExe = make(FExe, false);
            tbSteam = make(FSteam, false);
            // a pasted Steam link on a new pack fetches by itself (on a pack you are editing, only the button does, so nothing is overwritten by surprise)
            tbSteam.TextChanged += delegate
            {
                string id = SteamInfo.AppId(tbSteam.Text);
                if (id == null || id == autoSteamId || editKey != null || fetching) return;
                autoSteamId = id; FetchSteam();
            };
            tbDesc = make(FDesc, true);
            tbGames = make(FGames, true);
            tbFolder = new TextBox { Visible = false }; // keeps the chosen folder, never shown
            tbGName = make(FGName, false);
            tbGDesc = make(FGDesc, true);
            Cue(tbName, "The Jackbox Party Pack 12");
            Cue(tbExe, "Click Browse to pick the game folder");
            Cue(tbSteam, "https://store.steampowered.com/app/...");
        }

        readonly List<KeyValuePair<TextBox, RectangleF>> tbLayout = new List<KeyValuePair<TextBox, RectangleF>>();

        void PlaceTextBox(TextBox tb, RectangleF r)
        {
            float ws = scale * rf, ox = offX * rf, oy = offY * rf; // the boxes are real windows: placed in window pixels
            float fs = 10.5f * ws / baseScale;
            if (Math.Abs(tb.Font.Size - fs) > 0.05f) tb.Font = new Font("Segoe UI", fs, FontStyle.Regular, GraphicsUnit.Point);
            int x = (int)(ox + (r.X + 12) * ws), w = (int)((r.Width - 24) * ws);
            if (tb.Multiline) tb.Bounds = new Rectangle(x, (int)(oy + (r.Y + 7) * ws), w, (int)((r.Height - 14) * ws));
            else tb.Bounds = new Rectangle(x, (int)(oy + r.Y * ws + (r.Height * ws - tb.PreferredHeight) / 2), w, tb.PreferredHeight);
        }

        void LayoutTextBoxes() { foreach (var kv in tbLayout) PlaceTextBox(kv.Key, kv.Value); }

        void Cue(TextBox tb, string text)
        {
            tb.HandleCreated += delegate { try { SendMessage(tb.Handle, 0x1501, (IntPtr)1, text); } catch { } };
        }

        static bool IsNaughty(Pack p) { return p.BuiltinKey == "N" || (p.Name ?? "").IndexOf("naughty", StringComparison.OrdinalIgnoreCase) >= 0; }
        int settingsTab = 1; // 0 the catalog, 1 general (opens on general), 2 editing one game
        string SettingsTitle { get { return settingsTab == 0 ? "Library" : settingsTab == 2 ? "Edit Game" : settingsTab == 3 ? "Play Stats" : "General"; } }
        RectangleF TabR(int i) { float w = 108; float x = ModalR.Right - 56 - 14 - 3 * w - 16; return new RectangleF(x + i * (w + 8), ModalR.Y + 23, w, 30); }
        static float GLx { get { return ModalR.X + 30; } }
        static float GRx { get { return ModalR.X + 466; } }
        const float GColW = 384;
        static readonly int[] PlayerSteps = { 0, -1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 16 };

        // one segment of a choice row (or a tab): yellow when chosen
        void Seg(Gfx g, string id, RectangleF r, string label, bool on, float a)
        {
            float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
            using (var p = Draw.RR(r, r.Height / 2))
            {
                using (var b = new SolidBrush(C.A(on ? C.Yellow : C.Lerp(C.Panel2, Color.FromArgb(64, 52, 108), h), a))) g.FillPath(b, p);
                if (!on) using (var pen = new Pen(C.A(C.Lerp(Color.FromArgb(90, 80, 130), C.Yellow, h), a), 1.2f)) g.DrawPath(pen, p);
            }
            Draw.Center(g, fBadge, Draw.FitText(g, fBadge, label, r.Width - 10), C.A(on ? C.Ink : C.Lerp(C.Soft, Color.White, h), a), new RectangleF(r.X, r.Y + 0.5f, r.Width, r.Height));
        }
        List<RectangleF> SegRow(float x, float y, float w, int n) { var l = new List<RectangleF>(); float gap = 6, sw = (w - gap * (n - 1)) / n; for (int i = 0; i < n; i++) l.Add(new RectangleF(x + i * (sw + gap), y, sw, 32)); return l; }

        // where everything on the General page sits: four cards, two per column. Every row is a name on the left and
        // its control on the right, all lined up, so the page reads as a list instead of a wall of buttons.
        const float GenTitleH = 34, GenLabelW = 128;
        const float GenPad = 6; // below the last row of a card
        // every row on the page is the same height, and both columns hold 9 rows, so the two columns line up exactly
        static float GenRowH(int card) { return (ModalR.Height - 92 - 24 - 12 - 2 * GenTitleH - 2 * GenPad) / 9f; }
        static readonly int[] GenRows = { 5, 4, 4, 5 };
        static RectangleF CardR(int i)
        {
            float cl = ModalR.X + 24, cr = ModalR.X + 446, cw = 410, y0 = ModalR.Y + 92, bottom = ModalR.Bottom - 24;
            float h0 = GenTitleH + GenRows[0] * GenRowH(0) + GenPad, h2 = GenTitleH + GenRows[2] * GenRowH(2) + GenPad;
            switch (i)
            {
                case 0: return new RectangleF(cl, y0, cw, h0);                              // startup
                case 1: return new RectangleF(cl, y0 + h0 + 12, cw, bottom - (y0 + h0 + 12)); // your games
                case 2: return new RectangleF(cr, y0, cw, h2);                              // sound
                default: return new RectangleF(cr, y0 + h2 + 12, cw, bottom - (y0 + h2 + 12)); // controller and extras
            }
        }
        static float CardRow(int card, int i) { return CardR(card).Y + GenTitleH + i * GenRowH(card); }   // top of a row
        // the control part of a row (right of the name), 30 tall, centered in the row
        static RectangleF CardCtl(int card, int i, float x0 = 0, float w = -1)
        {
            var c = CardR(card); float cx = c.X + 16 + GenLabelW + x0;
            return new RectangleF(cx, CardRow(card, i) + (GenRowH(card) - 30) / 2, w < 0 ? c.Right - 16 - cx : w, 30);
        }
        // a whole row that turns something on or off (click anywhere on it)
        static RectangleF ToggleRowR(int card, int i) { var c = CardR(card); return new RectangleF(c.X + 6, CardRow(card, i) + 2, c.Width - 12, GenRowH(card) - 4); }

        List<KeyValuePair<string, RectangleF>> GeneralButtons()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            Action<string, RectangleF> add = (id, r) => l.Add(new KeyValuePair<string, RectangleF>(id, r));
            Action<string, int, int, int> segs = (id, card, row, n) =>
            {
                var c = CardCtl(card, row); float gap = 5, sw = (c.Width - gap * (n - 1)) / n;
                for (int i = 0; i < n; i++) add(id + i, new RectangleF(c.X + i * (sw + gap), c.Y, sw, 30));
            };
            // startup
            segs("g:scr:", 0, 0, 3);
            segs("g:view:", 0, 1, 3);
            segs("g:filt:", 0, 2, 4);
            { var c = CardCtl(0, 3); add("g:pl:-", new RectangleF(c.X, c.Y, 30, 30)); add("g:pl:+", new RectangleF(c.Right - 30, c.Y, 30, 30)); }
            // your games
            { var c = CardCtl(1, 0); add("g:folder", new RectangleF(c.Right - 72 - 8 - 92, c.Y, 92, 30)); add("g:folder0", new RectangleF(c.Right - 72, c.Y, 72, 30)); }
            segs("g:miss:", 1, 1, 2);
            // sound
            add("g:sfx", CardCtl(2, 0)); add("g:mus", CardCtl(2, 1));
            add("g:musicon", ToggleRowR(2, 2));
            { var c = CardCtl(2, 3); add("g:music", new RectangleF(c.Right - 72 - 8 - 92, c.Y, 92, 30)); add("g:music0", new RectangleF(c.Right - 72, c.Y, 72, 30)); }
            // controller, then on/off rows
            segs("g:pad:", 3, 0, 3);
            add("g:splash", ToggleRowR(0, 4));
            add("g:logo", ToggleRowR(1, 2)); add("g:recs", ToggleRowR(1, 3));
            add("motion", ToggleRowR(3, 1)); add("jump", ToggleRowR(3, 2)); add("g:fam", ToggleRowR(3, 3)); add("g:gpu", ToggleRowR(3, 4));
            return l;
        }

        string sliderDrag; double resetAsk;
        RectangleF SliderTrack(RectangleF r) { return new RectangleF(r.X + 12, r.Y + r.Height / 2 - 4, r.Width - 12 - 58, 8); }
        void SetSlider(string id, float x)
        {
            var b = GeneralButtons().First(kv => kv.Key == id).Value; var tr = SliderTrack(b);
            int v = (int)Math.Round(Draw.Clamp01((x - tr.X) / tr.Width) * 20) * 5; // steps of 5
            ApplyVolume(id, v);
        }
        void NudgeSlider(string id, int d) { int cur = id == "g:sfx" ? 100 - prefs.SfxCut : 100 - prefs.MusicCut; ApplyVolume(id, Math.Max(0, Math.Min(100, cur + d))); }
        double lastVolTick;
        void ApplyVolume(string id, int v)
        {
            if (id == "g:sfx")
            {
                if (100 - prefs.SfxCut == v) return;
                prefs.SfxCut = 100 - v; Sfx.Volume = v / 100f;
                if (clock.Elapsed.TotalMilliseconds - lastVolTick > 90) { lastVolTick = clock.Elapsed.TotalMilliseconds; Sfx.Play("tick"); } // hear the new level
            }
            else { if (100 - prefs.MusicCut == v) return; prefs.MusicCut = 100 - v; Music.Level = v / 100f; }
            prefs.Save(); settingsDirty = true; panelSnapStale = true;
        }

        // returns true when the id belonged to the General page (or the tabs)
        bool GeneralAction(string id)
        {
            if (id.StartsWith("tab:"))
            {
                int t0 = id[4] - '0';
                if (t0 != settingsTab)
                {
                    settingsTab = t0; settingsMsg = null; Sfx.Play("hover"); if (oskOpen) { oskOpen = false; oskTarget = null; } // a note from one page does not belong on the other
                    // the catalog's text boxes are real Windows boxes: shown only on the catalog page
                    bool show = settingsOpen && settingsAnim > 0.97f && settingsTab == 0;
                    foreach (var tb in AllBoxes) tb.Visible = false;
                    if (show) foreach (var tb in Visibles) tb.Visible = true;
                    editGame = null;
                    controlsShown = show;
                    RepaintAll(); // hidden Windows boxes leave their old pixels behind until the whole window repaints
                    if (show) FocusQuiet(tbName); else { ActiveControl = null; Focus(); }
                    setFocus = padNav ? "tab:" + t0 : null;
                }
                return true;
            }
            if (!id.StartsWith("g:") && id != "jump" && id != "motion") return false;
            if (id == "g:sfx" || id == "g:mus") return true;
            if (id == "jump") { ToggleJump(); return true; }
            if (id == "motion") { ToggleMotion(); return true; }
            if (id == "g:text")
            {
                prefs.TextSize = (prefs.TextSize + 1) % 3; prefs.Save(); Sfx.Play("click");
                MakeFonts(prefs.TextSize); Draw.ClearTextCache(); DropTileImages(); toolCacheKey = null; iconRects = null; panelSnapStale = true; RelayoutWidth(); FullFor(500);
                Msg(prefs.TextSize == 0 ? "Text is back to its normal size." : "Captions and descriptions are " + (prefs.TextSize == 2 ? "much " : "") + "bigger now.", true);
                return true;
            }
            if (id == "g:musicon") { musicOn = !musicOn; prefs.MusicOff = !musicOn; prefs.Save(); Sfx.Play("click"); Msg(musicOn ? "Music on." : "Music off. The sound effects stay on.", true); return true; }
            if (id == "g:gpu") { SwitchCard(card == null, true); Sfx.Play("click"); return true; }
            if (id == "g:logo") { prefs.SkipLogo = !prefs.SkipLogo; prefs.Save(); Sfx.Play("click"); Msg(prefs.SkipLogo ? "Game intro skipped: the Jackbox logo video does not play when a pack starts." : "The game intro (Jackbox logo video) plays again.", true); return true; }
            if (id == "g:backup") { BackUp(); return true; }
            if (id == "g:restore") { Restore(); return true; }
            if (id == "g:recs") { prefs.Recs = !prefs.Recs; prefs.Save(); Sfx.Play("click"); if (gamesView) UpdateFilter(); Msg(!prefs.Recs ? "The Good for tonight row is hidden." : "Good for tonight now shows at the top of Games.", true); return true; }
            if (id == "g:splash") { prefs.SkipSplash = !prefs.SkipSplash; prefs.Save(); Sfx.Play("click"); Msg(prefs.SkipSplash ? "The splash art is skipped from the next start." : "The splash art plays from the next start.", true); return true; }
            Sfx.Play("click");
            var parts = id.Split(':');
            switch (parts[1])
            {
                case "scr": prefs.StartScreen = int.Parse(parts[2]); Msg(new[] { "Starts the way you left it.", "Always starts in full screen.", "Always starts in a window." }[prefs.StartScreen], true); break;
                case "view": prefs.LaunchView = int.Parse(parts[2]); Msg(new[] { "Opens on packs or games, the way you left it.", "Always opens on the packs.", "Always opens on the games." }[prefs.LaunchView], true); break;
                case "filt": prefs.LaunchFilter = int.Parse(parts[2]); Msg(new[] { "Opens on the list you used last.", "Always opens on All.", "Always opens on Favorites.", "Always opens on Recent." }[prefs.LaunchFilter], true); break;
                case "pl":
                    {
                        int at = Math.Max(0, Array.IndexOf(PlayerSteps, prefs.StartPlayers));
                        at = Math.Max(0, Math.Min(PlayerSteps.Length - 1, at + (parts[2] == "+" ? 1 : -1)));
                        prefs.StartPlayers = PlayerSteps[at];
                        break;
                    }
                case "sfx": case "mus": return true; // handled while pressing and dragging
                case "folder": ChooseGamesFolder(false); return true;
                case "folder0": ChooseGamesFolder(true); return true;
                case "music": ChooseMusic(false); return true;
                case "music0": ChooseMusic(true); return true;
                case "pad": prefs.PadStyle = int.Parse(parts[2]); toolCacheKey = null; break;
                case "miss":
                    prefs.HideMissing = parts[2] == "1"; prefs.Save(); UpdateFilter();
                    Msg(prefs.HideMissing ? "Packs you do not have are hidden." : "Packs you do not have are shown again.", true); break;
                case "fam":
                    prefs.FamilyFriendly = !prefs.FamilyFriendly; prefs.Save(); UpdateFilter();
                    Msg(prefs.FamilyFriendly ? "Family friendly on: the Naughty Pack is hidden." : "Family friendly off: the Naughty Pack is back.", true); break;
                case "reset":
                    // a second press within a few seconds is needed, so it is never wiped by accident
                    if (resetAsk <= 0 || clock.Elapsed.TotalMilliseconds - resetAsk > 4000) { resetAsk = clock.Elapsed.TotalMilliseconds; Msg("Press RESET again to clear Recent, play counts and play time.", false); break; }
                    resetAsk = 0;
                    prefs.Recent.Clear(); if (prefs.Plays != null) prefs.Plays.Clear(); if (prefs.LastPlayed != null) prefs.LastPlayed.Clear(); if (prefs.PlaySeconds != null) prefs.PlaySeconds.Clear(); if (prefs.Sessions != null) prefs.Sessions.Clear();
                    prefs.Save(); UpdateFilter(); Msg("Play history cleared.", true); break;
            }
            prefs.Save();
            return true;
        }

        // ---- Play Stats: what has been played, how much, and what is waiting to be tried (all from this PC's history)
        static RectangleF StatsDataR { get { var M = ModalR; return new RectangleF(M.Right - 24 - 344, M.Bottom - 24 - 116, 344, 116); } }
        void DrawStats(Gfx g, float a)
        {
            var M = ModalR;
            Action<RectangleF, string> card = (r, title) =>
            {
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = new SolidBrush(C.A(Color.FromArgb(36, 27, 68), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(Color.FromArgb(58, 48, 98), a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.Txt(g, fLabel, title, C.A(C.Yellow, a), r.X + 16, r.Y + 10);
            };
            Action<RectangleF, Color, float> bar = (r, col, al) =>
            {
                if (r.Width < 1) return;
                using (var p = Draw.RR(r, Math.Min(r.Height / 2, 4))) using (var b = new SolidBrush(C.A(col, a * al))) g.FillPath(b, p);
            };
            var plays = prefs.Plays ?? new Dictionary<string, int>();
            var secsD = prefs.PlaySeconds ?? new Dictionary<string, int>();
            var lastD = prefs.LastPlayed ?? new Dictionary<string, long>();
            var sess = prefs.Sessions ?? new List<PlaySession>();
            Func<string, string> shortName = n => n != null && n.StartsWith("The Jackbox ", StringComparison.OrdinalIgnoreCase) && n.Length > 16 ? n.Substring(12) : n; // its pack line says the rest
            Func<int, string> hm = t => t < 60 ? "under 1m" : t < 3600 ? (t / 60) + "m" : (t / 3600) + "h " + (t % 3600 / 60) + "m";
            // every game this launcher knows, by its history key
            var rows = new List<Tuple<string, string, int, int, long, Game>>(); // name, pack, plays, seconds, last, game
            int totalSecs = 0, started = 0, tried = 0;
            var never = new List<Tuple<string, string, int>>();
            foreach (var p in packs)
            {
                int ps; if (secsD.TryGetValue(FavKey(p, null), out ps)) totalSecs += ps;
                foreach (var gm in p.Games)
                {
                    string k = FavKey(p, gm); int n, sc; long lt;
                    plays.TryGetValue(k, out n); secsD.TryGetValue(k, out sc); lastD.TryGetValue(k, out lt);
                    if (IsStandalone(p)) { int pn; if (plays.TryGetValue(FavKey(p, null), out pn)) n += pn; if (sc == 0) secsD.TryGetValue(FavKey(p, null), out sc); }
                    if (n > 0) { tried++; rows.Add(Tuple.Create(gm.Name, p.Short, n, sc, lt, gm)); }
                    else if (p.Installed && !(prefs.FamilyFriendly && IsNaughty(p)) && !RowHidden(p, gm))
                    {
                        int rank = GameInfo.PlayerRank(gm.Norm);
                        never.Add(Tuple.Create(gm.Name, p.Short, rank > 0 ? rank : 999));
                    }
                }
            }
            foreach (var v in plays.Values) started += v;
            int longest = 0; var days = new HashSet<DateTime>();
            foreach (var se in sess) { longest = Math.Max(longest, se.S); days.Add(new DateTime(se.T, DateTimeKind.Utc).ToLocalTime().Date); }

            // ---- overview: five big numbers
            var ov = new RectangleF(M.X + 24, M.Y + 92, M.Width - 48, 96);
            card(ov, "OVERVIEW");
            string[] big = { totalSecs < 60 ? "0m" : totalSecs >= 36000 ? (totalSecs / 3600) + "h" : hm(totalSecs), started.ToString(), tried.ToString(), sess.Count == 0 ? "0m" : hm(longest), days.Count.ToString() };
            string[] lbl = { "time played", "games started", "different games played", "longest session", days.Count == 1 ? "day with games" : "days with games" };
            float cw = (ov.Width - 32) / 5;
            for (int i = 0; i < 5; i++)
            {
                // five equal columns, each number and its label centered in its own
                var col = new RectangleF(ov.X + 16 + i * cw, ov.Y, cw, ov.Height);
                Draw.Txt(g, fDetailTitle, big[i], C.A(Color.White, a), col.X + (cw - Draw.W(g, fDetailTitle, big[i])) / 2, ov.Y + 34);
                Draw.Txt(g, fCaption2, lbl[i], C.A(C.Muted, a), col.X + (cw - Draw.W(g, fCaption2, lbl[i])) / 2, ov.Y + 72);
            }

            float midY = ov.Bottom + 12, botY = M.Bottom - 24 - 116, midH = botY - 12 - midY;
            float mpW = 360, catW = 214, nvW = (M.Width - 48) - mpW - catW - 24;

            // ---- most played, with a bar for how much time each one got
            var mp = new RectangleF(M.X + 24, midY, mpW, midH);
            card(mp, "MOST PLAYED");
            var top = rows.OrderByDescending(r => r.Item3).ThenByDescending(r => r.Item4).Take(Math.Max(1, (int)((midH - 44) / 31))).ToList();
            if (top.Count == 0) Draw.Txt(g, fSmall, "Nothing played from the launcher yet.", C.A(C.Muted, a), mp.X + 16, mp.Y + 44);
            int maxN = top.Count > 0 ? top.Max(r => r.Item3) : 1;
            for (int i = 0; i < top.Count; i++)
            {
                var r = top[i]; float y = mp.Y + 36 + i * 31;
                Draw.Txt(g, fCaption, (i + 1) + ".", C.A(C.Yellow, a), mp.X + 16, y);
                string right = r.Item3 + (r.Item3 == 1 ? " time" : " times") + (r.Item4 >= 60 ? "  •  " + hm(r.Item4) : "");
                float rw = Draw.W(g, fCaption2, right);
                Draw.Txt(g, fCaption, Draw.FitText(g, fCaption, shortName(r.Item1), mp.Width - 58 - rw - 12), C.A(Color.White, a), mp.X + 38, y);
                Draw.Right(g, fCaption2, right, C.A(C.Soft, a), mp.Right - 16, y + 2);
                float bw = mp.Width - 54;
                bar(new RectangleF(mp.X + 38, y + 21, bw, 4), Color.FromArgb(52, 42, 92), 1);
                bar(new RectangleF(mp.X + 38, y + 21, Math.Max(4, bw * r.Item3 / (float)maxN), 4), C.Chips[i % C.Chips.Length], 1);
            }

            // ---- what kind of games: time (or plays, before any time is counted) per category
            var ct = new RectangleF(mp.Right + 12, midY, catW, midH);
            card(ct, "WHAT YOU PLAY");
            var byCat = new Dictionary<string, int>();
            bool useTime = rows.Any(r => r.Item4 >= 60);
            foreach (var r in rows)
                foreach (var tg in r.Item6.Tags ?? new string[0])
                { int had; byCat.TryGetValue(tg, out had); byCat[tg] = had + (useTime ? r.Item4 : r.Item3); }
            var cats = byCat.OrderByDescending(kv => kv.Value).Take(Math.Max(1, (int)((midH - 44) / 26))).ToList();
            if (cats.Count == 0) Draw.Txt(g, fSmall, "Shows once you play.", C.A(C.Muted, a), ct.X + 16, ct.Y + 44);
            int maxC = cats.Count > 0 ? cats[0].Value : 1;
            for (int i = 0; i < cats.Count; i++)
            {
                float y = ct.Y + 36 + i * 26;
                Draw.Txt(g, fCaption2, cats[i].Key.ToUpperInvariant(), C.A(Color.White, a), ct.X + 16, y);
                Draw.Right(g, fCaption2, useTime ? hm(cats[i].Value) : cats[i].Value + "x", C.A(C.Soft, a), ct.Right - 16, y);
                float bw = ct.Width - 32;
                bar(new RectangleF(ct.X + 16, y + 16, bw, 4), Color.FromArgb(52, 42, 92), 1);
                bar(new RectangleF(ct.X + 16, y + 16, Math.Max(4, bw * cats[i].Value / (float)maxC), 4), GenreColor(cats[i].Key), 1);
            }

            // ---- never played yet: installed, the players' favorites first
            var wt = new RectangleF(ct.Right + 12, midY, nvW, midH);
            card(wt, "NEVER PLAYED YET");
            if (never.Count > 0) Draw.Right(g, fCaption2, never.Count + " games", C.A(C.Muted, a), wt.Right - 16, wt.Y + 11);
            var pick = never.OrderBy(x => x.Item3).Take(Math.Max(1, (int)((midH - 44) / 31))).ToList();
            if (pick.Count == 0) Draw.Txt(g, fSmall, "You have played everything. Nice.", C.A(C.Muted, a), wt.X + 16, wt.Y + 44);
            for (int i = 0; i < pick.Count; i++)
            {
                float y = wt.Y + 36 + i * 31;
                Draw.Txt(g, fCaption, Draw.FitText(g, fCaption, shortName(pick[i].Item1), wt.Width - 32), C.A(Color.White, a), wt.X + 16, y);
                Draw.Txt(g, fCaption2, pick[i].Item2, C.A(C.Muted, a), wt.X + 16, y + 15);
            }

            // ---- the last 30 days: minutes played each day
            var dy = new RectangleF(M.X + 24, botY, M.Width - 48 - StatsDataR.Width - 12, 116);
            card(dy, "LAST 30 DAYS");
            var today = DateTime.Now.Date; var mins = new float[30];
            foreach (var se in sess)
            {
                int back = (int)(today - new DateTime(se.T, DateTimeKind.Utc).ToLocalTime().Date).TotalDays;
                if (back >= 0 && back < 30) mins[29 - back] += se.S / 60f;
            }
            float maxM = Math.Max(1, mins.Max()), sum30 = mins.Sum();
            Draw.Right(g, fCaption2, sum30 < 1 ? (sess.Count == 0 ? "fills in as you play" : "nothing this month") : hm((int)(sum30 * 60)) + " this month", C.A(C.Muted, a), dy.Right - 16, dy.Y + 11);
            {
                float bx = dy.X + 16, bw2 = dy.Width - 32, slot = bw2 / 30f, base0 = dy.Bottom - 26, hMax = 54;
                for (int i = 0; i < 30; i++)
                {
                    float hh = mins[i] <= 0 ? 3 : Math.Max(5, hMax * mins[i] / maxM);
                    bar(new RectangleF(bx + i * slot + 1.5f, base0 - hh, slot - 3, hh), mins[i] <= 0 ? Color.FromArgb(52, 42, 92) : (i == 29 ? C.Yellow : C.Pink), 1);
                }
                Draw.Txt(g, fCaption2, today.AddDays(-29).ToString("MMM d"), C.A(C.Muted, a), bx, base0 + 5);
                Draw.Right(g, fCaption2, "today", C.A(C.Muted, a), bx + bw2, base0 + 5);
            }

            // ---- your data: one file to take to another PC
            var dc = StatsDataR;
            card(dc, "YOUR DATA");
            Draw.Txt(g, fCaption2, "Back up or restore everything, or clear the play history", C.A(C.Muted, a), dc.X + 16, dc.Y + 36);
            float bw3 = (dc.Width - 32 - 16) / 3;
            Btn(g, "g:backup", new RectangleF(dc.X + 16, dc.Bottom - 46, bw3, 30), "BACK UP", false, a);
            Btn(g, "g:restore", new RectangleF(dc.X + 16 + bw3 + 8, dc.Bottom - 46, bw3, 30), "RESTORE", false, a);
            bool askingR = resetAsk > 0 && clock.Elapsed.TotalMilliseconds - resetAsk < 4000;
            {
                // clearing the history cannot be undone: a coral button, apart from the safe ones
                var rr = new RectangleF(dc.X + 16 + 2 * (bw3 + 8), dc.Bottom - 46, bw3, 30);
                float h; if (!btnHover.TryGetValue("g:reset", out h)) btnHover["g:reset"] = h = 0;
                var coral = Color.FromArgb(255, 112, 112);
                using (var p = Draw.RR(rr, rr.Height / 2))
                {
                    using (var b = new SolidBrush(C.A(askingR ? coral : C.Lerp(C.Panel2, Color.FromArgb(84, 40, 64), h), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(coral, a * (0.6f + 0.4f * h)), 1.5f)) g.DrawPath(pen, p);
                }
                Draw.Center(g, fLabel, askingR ? "SURE?" : "RESET", C.A(askingR ? C.Ink : coral, a), rr);
            }
            if (askingR) settingsDirty = true;
        }

        // ---- backup and restore: one JSON file
        BackupFile MakeBackup()
        {
            string cats = null; try { if (File.Exists(Paths.CategoriesFile)) cats = File.ReadAllText(Paths.CategoriesFile); } catch { }
            return new BackupFile { Kind = "Boxguy Launcher backup", Version = 1, Made = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Prefs = prefs, Packs = custom, Categories = cats };
        }
        static void WriteBackup(BackupFile b, string file)
        {
            using (var ms = new MemoryStream())
            {
                using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                    new DataContractJsonSerializer(typeof(BackupFile)).WriteObject(w, b);
                File.WriteAllBytes(file, ms.ToArray());
            }
        }
        void BackUp()
        {
            using (var d = new SaveFileDialog { Title = "Save a backup of the launcher", Filter = "Boxguy backup (*.json)|*.json", FileName = "Boxguy backup " + DateTime.Now.ToString("yyyy-MM-dd") + ".json" })
            {
                try { d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { prefs.Save(); WriteBackup(MakeBackup(), d.FileName); Msg("Backup saved: " + Path.GetFileName(d.FileName), true); }
                catch (Exception ex) { Paths.Log(ex, "backup"); Msg("Could not save the backup there.", false); }
            }
        }
        void Restore()
        {
            string file;
            using (var d = new OpenFileDialog { Title = "Pick a launcher backup", Filter = "Boxguy backup (*.json)|*.json" })
            {
                try { d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                file = d.FileName;
            }
            BackupFile b = null;
            try { using (var st = File.OpenRead(file)) b = (BackupFile)new DataContractJsonSerializer(typeof(BackupFile)).ReadObject(st); }
            catch (Exception ex) { Paths.Log(ex, "restore read"); }
            if (b == null || b.Kind != "Boxguy Launcher backup" || b.Prefs == null) { Msg("That file is not a Boxguy Launcher backup.", false); return; }
            Confirm("RESTORE THIS BACKUP?", "From " + (b.Made ?? "an earlier date") + ". It replaces your favorites, history, stats and settings here. What you have now is saved in the data folder first. The launcher restarts after.", "KEEP IT", "RESTORE", () =>
            {
                try
                {
                    prefs.Save();
                    WriteBackup(MakeBackup(), Path.Combine(Paths.Data, "before restore " + DateTime.Now.ToString("yyyy-MM-dd HHmm") + ".json"));
                    var np = b.Prefs;
                    // anything the backup does not have (a list, a text setting) keeps what is here now
                    foreach (var fi in typeof(Prefs).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (!fi.FieldType.IsValueType && fi.GetValue(np) == null) fi.SetValue(np, fi.GetValue(prefs));
                    if (!string.IsNullOrEmpty(np.MusicFile) && !File.Exists(Path.Combine(Paths.Data, np.MusicFile))) np.MusicFile = null; // music is not in the backup
                    np.Save();
                    if (b.Packs != null) Catalog.Save(baseDir, b.Packs);
                    if (b.Categories != null) File.WriteAllText(Paths.CategoriesFile, b.Categories);
                    prefs = Prefs.Load(); // anything saved before the restart keeps the restored data
                    Paths.Trace("restored a backup from " + (b.Made ?? "?"));
                    Application.Restart();
                }
                catch (Exception ex) { Paths.Log(ex, "restore"); Msg("Could not restore that backup.", false); }
            });
        }
        string AgoText(long t0)
        {
            var ago = DateTime.UtcNow - new DateTime(t0, DateTimeKind.Utc);
            return ago.TotalMinutes < 1 ? "just now" : ago.TotalMinutes < 60 ? (int)ago.TotalMinutes + "m ago" : ago.TotalHours < 24 ? (int)ago.TotalHours + "h ago"
                 : ago.TotalDays < 7 ? (int)ago.TotalDays + "d ago" : new DateTime(t0, DateTimeKind.Utc).ToLocalTime().ToString("MMM d");
        }

        void DrawGeneral(Gfx g, float a)
        {
            var gb = GeneralButtons().ToDictionary(kv => kv.Key, kv => kv.Value);
            Action<int, string> card = (i, title) =>
            {
                var r = CardR(i);
                using (var p = Draw.RR(r, 14))
                {
                    using (var b = new SolidBrush(C.A(Color.FromArgb(36, 27, 68), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(Color.FromArgb(58, 48, 98), a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.Txt(g, fLabel, title, C.A(C.Yellow, a), r.X + 16, r.Y + 12);
            };
            // a row's name on the left, centered on its control; an optional quiet line under it
            Action<int, int, string, string> name = (c, row, t, sub) =>
            {
                var ctl = CardCtl(c, row); float cy = ctl.Y + ctl.Height / 2;
                if (sub == null) Draw.Txt(g, fSmall, t, C.A(C.Text, a), CardR(c).X + 16, cy - fSmall.LineH / 2);
                else
                {
                    Draw.Txt(g, fSmall, t, C.A(C.Text, a), CardR(c).X + 16, cy - fSmall.LineH + 1);
                    Draw.Txt(g, fCaption2, Draw.FitText(g, fCaption2, sub, GenLabelW + 20), C.A(C.Muted, a), CardR(c).X + 16, cy + 2);
                }
            };
            // thin lines between rows
            Action<int, int> rule = (c, rows) =>
            {
                var r = CardR(c);
                using (var pen = new Pen(C.A(Color.FromArgb(48, 40, 84), a), 1f))
                    for (int i = 1; i < rows; i++) { float y = CardRow(c, i); g.DrawLine(pen, r.X + 16, y, r.Right - 16, y); }
            };

            // ---- startup
            // an on/off row: its name, a switch at the right end, the whole row lights up under the pointer
            Action<string, int, int, string, bool> toggle = (id, c, row, label, on) =>
            {
                var rr = gb[id]; float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                if (h > 0.01f) using (var p = Draw.RR(rr, 10)) using (var b = new SolidBrush(C.A(Color.FromArgb((int)(40 * h), 255, 255, 255), a))) g.FillPath(b, p);
                name(c, row, label, null);
                var ctl = CardCtl(c, row);
                var tr = new RectangleF(ctl.Right - 38, ctl.Y + ctl.Height / 2 - 10, 38, 20);
                using (var tp = Draw.RR(tr, 10)) using (var tb = new SolidBrush(C.A(on ? C.Yellow : Color.FromArgb(80, 70, 120), a))) g.FillPath(tb, tp);
                float kx = on ? tr.Right - 17 : tr.X + 3;
                using (var kb = new SolidBrush(C.A(on ? C.Ink : C.Soft, a))) g.FillEllipse(kb, kx, tr.Y + 3, 14, 14);
                Draw.Right(g, fCaption2, on ? "ON" : "OFF", C.A(on ? C.Yellow : C.Muted, a), tr.X - 10, ctl.Y + (ctl.Height - fCaption2.LineH) / 2);
            };

            card(0, "WHEN THE LAUNCHER OPENS");
            rule(0, 5);
            name(0, 0, "Screen", null);
            string[] scr = { "LAST TIME", "FULL", "WINDOW" };
            for (int i = 0; i < 3; i++) Seg(g, "g:scr:" + i, gb["g:scr:" + i], scr[i], prefs.StartScreen == i, a);
            name(0, 1, "Opens on", null);
            string[] vw = { "LAST TIME", "PACKS", "GAMES" };
            for (int i = 0; i < 3; i++) Seg(g, "g:view:" + i, gb["g:view:" + i], vw[i], prefs.LaunchView == i, a);
            name(0, 2, "Showing", null);
            string[] ft = { "LAST", "ALL", "FAVS", "RECENT" };
            for (int i = 0; i < 4; i++) Seg(g, "g:filt:" + i, gb["g:filt:" + i], ft[i], prefs.LaunchFilter == i, a);
            name(0, 3, "Players", null);
            foreach (var pm in new[] { "g:pl:-", "g:pl:+" })
            {
                var br = gb[pm]; float hh; if (!btnHover.TryGetValue(pm, out hh)) btnHover[pm] = hh = 0;
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.Yellow, hh), a))) g.FillEllipse(b, br);
                using (var pen = new Pen(C.A(hh > 0.5f ? C.Ink : Color.White, a), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float cx = br.X + br.Width / 2, cy = br.Y + br.Height / 2;
                    g.DrawLine(pen, cx - 6, cy, cx + 6, cy);
                    if (pm.EndsWith("+")) g.DrawLine(pen, cx, cy - 6, cx, cy + 6);
                }
            }
            string pl = prefs.StartPlayers == 0 ? "LAST TIME" : prefs.StartPlayers < 0 ? "ANY" : prefs.StartPlayers + (prefs.StartPlayers == 1 ? " PLAYER" : " PLAYERS");
            Draw.Center(g, fLabel, pl, C.A(Color.White, a), new RectangleF(gb["g:pl:-"].Right, gb["g:pl:-"].Y, gb["g:pl:+"].X - gb["g:pl:-"].Right, 30));
            toggle("g:splash", 0, 4, "Splash art", !prefs.SkipSplash);

            // ---- your games
            card(1, "YOUR GAMES");
            rule(1, 4);
            name(1, 0, "Games folder", string.IsNullOrEmpty(prefs.GamesFolder) ? "Next to the launcher" : prefs.GamesFolder);
            Btn(g, "g:folder", gb["g:folder"], "BROWSE", false, a);
            Btn(g, "g:folder0", gb["g:folder0"], "RESET", false, a);
            name(1, 1, "Packs you lack", null);
            Seg(g, "g:miss:0", gb["g:miss:0"], "SHOW THEM", !prefs.HideMissing, a);
            Seg(g, "g:miss:1", gb["g:miss:1"], "HIDE THEM", prefs.HideMissing, a);
            toggle("g:logo", 1, 2, "Skip game intro", prefs.SkipLogo);
            toggle("g:recs", 1, 3, "Good for tonight", prefs.Recs);
            {
                // a small (i) beside the card title: point at it to see how the launcher finds games and keeps its files
                var ir = GamesInfoR; bool on = gamesInfoHover;
                using (var b = new SolidBrush(C.A(on ? C.Yellow : C.Panel2, a))) g.FillEllipse(b, ir);
                using (var pen = new Pen(C.A(on ? C.Yellow : C.Muted, a), 1.3f)) g.DrawEllipse(pen, ir);
                Draw.Center(g, fBadge, "i", C.A(on ? C.Ink : Color.White, a), new RectangleF(ir.X, ir.Y + 0.5f, ir.Width, ir.Height));
            }

            // ---- sound
            card(2, "SOUND");
            rule(2, 4);
            Action<string, int, string, int> slider = (id, row, label, v) =>
            {
                name(2, row, label, null);
                var r = gb[id]; var tr = SliderTrack(r);
                float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
                using (var p = Draw.RR(tr, 4)) using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, p);
                var fr = new RectangleF(tr.X, tr.Y, Math.Max(8, tr.Width * v / 100f), tr.Height);
                using (var p = Draw.RR(fr, 4)) using (var b = new SolidBrush(C.A(v == 0 ? C.Muted : C.Yellow, a))) g.FillPath(b, p);
                float kx = tr.X + tr.Width * v / 100f, ky = tr.Y + tr.Height / 2, kr = 9 + 2 * h;
                using (var b = new SolidBrush(C.A(Cream, a))) g.FillEllipse(b, kx - kr, ky - kr, kr * 2, kr * 2);
                using (var pen = new Pen(C.A(C.Yellow, a), 2f)) g.DrawEllipse(pen, kx - kr, ky - kr, kr * 2, kr * 2);
                Draw.Right(g, fLabel, v == 0 ? "OFF" : v + "%", C.A(v == 0 ? C.Muted : Color.White, a), r.Right - 2, r.Y + (r.Height - fLabel.LineH) / 2);
            };
            slider("g:sfx", 0, "Sound effects", 100 - prefs.SfxCut);
            slider("g:mus", 1, "Music", 100 - prefs.MusicCut);
            toggle("g:musicon", 2, 2, "Play music", musicOn);
            name(2, 3, "Launcher music", !HasMusic ? "No music file yet" : string.IsNullOrEmpty(prefs.MusicFile) ? "Fibbage 3 lobby music" : "Your own music");
            Btn(g, "g:music", gb["g:music"], "CHOOSE", false, a);
            Btn(g, "g:music0", gb["g:music0"], "RESET", false, a);

            // ---- extras
            card(3, "CONTROLLER AND EXTRAS");
            rule(3, 5);
            name(3, 0, "Controller", prefs.PadStyle == 0 ? (PadIsSony ? "PlayStation pad found" : "showing Xbox") : null);
            string[] pads = { "AUTO", "XBOX", "PS" };
            for (int i = 0; i < 3; i++) Seg(g, "g:pad:" + i, gb["g:pad:" + i], pads[i], prefs.PadStyle == i, a);
            toggle("motion", 3, 1, "Fewer animations", prefs.LessMotion);
            toggle("jump", 3, 2, "Goodbye kiss", !prefs.NoGoodbyeJump);
            toggle("g:fam", 3, 3, "Family friendly", prefs.FamilyFriendly);
            toggle("g:gpu", 3, 4, "Hardware acceleration", this.card != null);
            if (noGpu && this.card == null) { var ctl = CardCtl(3, 4); Draw.Right(g, fCaption2, "no graphics card found", C.A(C.Muted, a), ctl.Right - 92, ctl.Y + (ctl.Height - fCaption2.LineH) / 2); }
            if (gamesInfoHover) DrawGamesInfo(g, a);
        }

        RectangleF GamesInfoR { get { var c = CardR(1); float tw = Draw.W(null, fLabel, "YOUR GAMES"); return new RectangleF(c.X + 16 + tw + 8, c.Y + 12 + fLabel.LineH / 2 - 8.5f, 17, 17); } } // just after the card title, centered on it
        bool gamesInfoHover;
        static readonly string[] GamesInfoLines =
        {
            "Each pack is found by its own game file (like \"The Jackbox Party Pack 3.exe\"), so the folder names do not matter.",
            "It looks in the games folder set here, next to the launcher, and in every Steam library, up to 3 folders deep.",
            "Packs you add in Library keep the game file you picked for them.",
            "Your covers, game pictures, music, play history and settings live in the data folder next to the launcher. Move the launcher folder and they all come along.",
        };
        void DrawGamesInfo(Gfx g, float a)
        {
            var ir = GamesInfoR;
            const float w = 400, pad = 14;
            float lineGap = 6, y = pad + fLabel.LineH + 8, textW = w - pad * 2 - 14;
            var heights = new List<float>();
            foreach (var l in GamesInfoLines) { float hh = Draw.BlockHeight(fCaption2.F, l, textW, 200); heights.Add(hh); y += hh + lineGap; }
            float h = y + pad - lineGap;
            var r = new RectangleF(ir.X - 20, ir.Y - h - 10, w, h); // above the (i), over the card above it
            using (var p = Draw.RR(Draw.Grow(r, 1.02f), 14)) using (var b = new SolidBrush(C.A(Color.FromArgb(90, 0, 0, 0), a))) g.FillPath(b, p);
            using (var p = Draw.RR(r, 12))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(48, 36, 88), a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, a), 1.4f)) g.DrawPath(pen, p);
            }
            Draw.Txt(g, fLabel, "HOW YOUR GAMES ARE FOUND", C.A(C.Yellow, a), r.X + pad, r.Y + pad);
            float yy = r.Y + pad + fLabel.LineH + 8;
            for (int i = 0; i < GamesInfoLines.Length; i++)
            {
                using (var b = new SolidBrush(C.A(C.Yellow, a))) g.FillEllipse(b, r.X + pad, yy + 6, 5, 5);
                Draw.Block(g, fCaption2.F, GamesInfoLines[i], C.A(Color.FromArgb(235, 230, 255), a), r.X + pad + 14, yy, textW, heights[i] + 2);
                yy += heights[i] + lineGap;
            }
        }

        void UpdateSettingsControls()
        {
            bool show = settingsOpen && settingsAnim > 0.97f && !(oskOpen && oskTarget != null) && !quitAsk && (settingsTab == 0 || settingsTab == 2);
            if (tbName == null) return;
            if (!show)
            {
                // safety: a text box left showing while it should not be (seen at full screen) is hidden and wiped
                bool stray = false;
                foreach (var tb in AllBoxes) if (tb.Visible) { stray = true; break; }
                if (stray && !controlsShown) { ActiveControl = null; Focus(); foreach (var tb in AllBoxes) tb.Visible = false; RepaintAll(); }
            }
            if (show == controlsShown && (!show || controlsTab == settingsTab)) return;
            bool tabChanged = show && controlsShown && controlsTab != settingsTab; // Library to Edit Game or back: other boxes
            controlsShown = show; controlsTab = settingsTab;
            if (tabChanged) { ActiveControl = null; Focus(); }
            if (!show) { ActiveControl = null; Focus(); }
            foreach (var tb in AllBoxes) tb.Visible = false;
            if (show) foreach (var tb in Visibles) tb.Visible = true;
            if (show) { FocusQuiet(settingsTab == 2 ? tbGName : tbName); if (tabChanged) RepaintAll(); } else { ActiveControl = null; RepaintAll(); }
        }

        // the whole window is drawn again right away and once more a moment later: the text boxes are real Windows
        // controls, and where one had just been hidden its last picture could stay on screen (seen at full screen)
        double gdiUntil; // a text box was just hidden: drawn the old way for a moment, which always covers where it was
        void RepaintAll()
        {
            gdiUntil = clock.Elapsed.TotalMilliseconds + 700;
            forceFull = true; FullFor(400); Invalidate(true); Update();
            var t2 = new System.Windows.Forms.Timer { Interval = 90 };
            t2.Tick += delegate { t2.Stop(); t2.Dispose(); if (IsDisposed) return; forceFull = true; FullFor(300); Invalidate(true); };
            t2.Start();
        }
        // a header button is still easing in or out of its hover look: drawn at the full frame rate even in plain mode
        // (at 30 frames a second, on top of full screen pacing, the hover looked laggy)
        float headerHoverSig; bool tileLookChanged;
        // Less motion (and the plain mode for slow PCs): header buttons switch to their hover look at once.
        // A fade there, drawn at the low idle rate, looked laggy and could stop halfway.
        float HoverK(float k) { return lite ? 1f : k; }
        static bool Mid01(float v) { return v > 0.002f && v < 0.998f; }
        bool HeaderHoverMoving
        {
            get
            {
                return Mid01(gearHover) || Mid01(sfxHover) || Mid01(musicHover) || Mid01(searchHover) || Mid01(minHover) || Mid01(fullHover) || Mid01(closeHover);
            }
        }
        void OpenSettings()
        {
            settingsTab = 1; panelSnapStale = true; searchFocused = false; settingsMsg = null; setFocus = padNav ? "tab:1" : null;
            if (oskOpen) { oskOpen = false; oskTarget = null; }
            hoverTile = -1; overGear = false; overMusic = overSearch = false;
            DropSnapshot(); // made only if the processor draws Settings (on the card the launcher is drawn live under it)
            settingsOpen = true;
            try { PrefillNewPack(); } catch (Exception ex) { Paths.Log(ex, "prefill new pack"); }
            Invalidate();
        }

        void CloseSettings()
        {
            settingsOpen = false; overBtn = null; setFocus = null;
            if (oskOpen && oskTarget != null) { oskOpen = false; oskTarget = null; }
            // focus leaves the text boxes before they hide: hiding the one being typed in moved Windows' focus
            // to the next box, which selected all of its text
            ActiveControl = null; Focus();
            foreach (var tb in AllBoxes) tb.Visible = false;
            controlsShown = false;
            RepaintAll(); // nothing of the text boxes may stay on screen
        }

        // Less motion: no confetti, twinkles or chasing bulbs, no hops from the box guy, and a calmer frame rate
        void ToggleMotion()
        {
            prefs.LessMotion = !prefs.LessMotion; prefs.Save();
            DropLayers(); toolCacheKey = null; FullFor(300);
            Msg(prefs.LessMotion ? "Fewer animations: no confetti, twinkles or bouncing, and moves happen almost at once." : "All animations are back.", true);
        }

        void ToggleJump()
        {
            prefs.NoGoodbyeJump = !prefs.NoGoodbyeJump; prefs.Save();
            Msg(prefs.NoGoodbyeJump ? "Goodbye kiss off: no box guy when you leave." : "Goodbye kiss on: the box guy jumps at you when you leave.", true);
        }

        void Msg(string text, bool ok) { settingsMsg = text; settingsMsgOk = ok; settingsDirty = true; GuyReact(ok); }

        // ---- Settings with a controller: everything gets a highlight, the D-pad moves it, A presses it,
        // and text boxes open the on-screen keyboard
        string setFocus;
        List<KeyValuePair<string, RectangleF>> SettingsFocusables()
        {
            var l = new List<KeyValuePair<string, RectangleF>>();
            if (settingsTab == 1 || settingsTab == 2 || settingsTab == 3)
            {
                foreach (var b in SettingsButtons()) l.Add(b);
                return l;
            }
            l.Add(new KeyValuePair<string, RectangleF>("f:name", FName));
            l.Add(new KeyValuePair<string, RectangleF>("f:exe", FExe));
            l.Add(new KeyValuePair<string, RectangleF>("f:steam", FSteam));
            l.Add(new KeyValuePair<string, RectangleF>("f:desc", FDesc));
            l.Add(new KeyValuePair<string, RectangleF>("f:games", FGames));
            foreach (var b in SettingsButtons()) if (!b.Key.StartsWith("row:") && !b.Key.StartsWith("rm:") && !b.Key.StartsWith("rs:")) l.Add(b);
            var es = Entries();
            for (int i = 0; i < es.Count; i++)
            {
                var r = RowRect(i); // every row, also ones scrolled out of the list (moving onto one scrolls it in)
                l.Add(new KeyValuePair<string, RectangleF>("row:" + es[i].Key, new RectangleF(r.X, r.Y, r.Width - 40, r.Height)));
                l.Add(new KeyValuePair<string, RectangleF>((es[i].Hidden ? "rs:" : "rm:") + es[i].Key, new RectangleF(r.Right - 32, r.Y + 9, 26, 26)));
            }
            return l;
        }

        bool SettingsPadKey(Keys k)
        {
            var all = SettingsFocusables();
            int at = setFocus == null ? -1 : all.FindIndex(x => x.Key == setFocus);
            if (at < 0) { setFocus = "f:name"; Sfx.Play("hover"); settingsDirty = true; return k != Keys.Escape; }
            var cur = all[at].Value; float cx = cur.X + cur.Width / 2, cy = cur.Y + cur.Height / 2;
            if (k == Keys.Enter || k == Keys.Space) { SettingsActivate(setFocus); return true; }
            if ((k == Keys.Left || k == Keys.Right) && (setFocus == "g:sfx" || setFocus == "g:mus")) { NudgeSlider(setFocus, k == Keys.Right ? 10 : -10); return true; }
            if (k != Keys.Left && k != Keys.Right && k != Keys.Up && k != Keys.Down) return false;
            string best = null; float bd = float.MaxValue;
            foreach (var c in all)
            {
                if (c.Key == setFocus) continue;
                var r = c.Value; float x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
                float along, side;
                switch (k)
                {
                    case Keys.Left: along = cur.X - r.Right + 1; side = Math.Abs(y - cy); if (x >= cx) continue; break;
                    case Keys.Right: along = r.X - cur.Right + 1; side = Math.Abs(y - cy); if (x <= cx) continue; break;
                    case Keys.Up: along = cur.Y - r.Bottom + 1; side = Math.Abs(x - cx); if (y >= cy) continue; break;
                    default: along = r.Y - cur.Bottom + 1; side = Math.Abs(x - cx); if (y <= cy) continue; break;
                }
                float d = Math.Max(0, along) + side * 2.2f;
                if (d < bd) { bd = d; best = c.Key; }
            }
            if (best != null)
            {
                setFocus = best; Sfx.Play("hover"); settingsDirty = true;
                // keep a pack row in view
                if (best.StartsWith("row:") || best.StartsWith("rm:") || best.StartsWith("rs:"))
                {
                    var r = all.First(x => x.Key == best).Value;
                    if (r.Y < ListR.Y) listScroll -= ListR.Y - r.Y + 4;
                    else if (r.Bottom > ListR.Bottom) listScroll += r.Bottom - ListR.Bottom + 4;
                    listScroll = Math.Max(0, Math.Min(MaxListScroll(Entries().Count), listScroll));
                }
            }
            return true;
        }

        void SettingsActivate(string id)
        {
            if (GameEditAction(id) || GeneralAction(id)) { settingsDirty = true; panelSnapStale = true; return; }
            if (id == "f:name") OpenOsk(tbName);
            else if (id == "f:exe") BrowseFolder();
            else if (id == "f:steam") OpenOsk(tbSteam);
            else if (id == "f:desc") OpenOsk(tbDesc);
            else if (id == "f:games") OpenOsk(tbGames);
            else if (id == "close") CloseSettings();
            else if (id == "jump") ToggleJump();
            else if (id == "motion") ToggleMotion();
            else if (id == "browse") BrowseFolder();
            else if (id == "steam") FetchSteam();
            else if (id == "img") ChooseImage();
            else if (id == "imgauto") { pendingCover = null; Msg("Cover set to automatic.", true); }
            else if (id == "save") SavePack();
            else if (id == "cancel") { ClearForm(); Msg("Stopped editing. The form is ready for a new pack.", true); }
            else if (id == "reset") ResetBuiltin();
            else if (id.StartsWith("row:")) BeginEdit(id.Substring(4));
            else if (id.StartsWith("rm:")) RemoveEntry(id.Substring(3));
            else if (id.StartsWith("rs:")) RestoreEntry(id.Substring(3));
            Sfx.Play("click"); settingsDirty = true;
        }

        void DrawSettingsFocus(Gfx g)
        {
            if (setFocus == null || !padNav || oskOpen) return;
            var f = SettingsFocusables().FirstOrDefault(x => x.Key == setFocus);
            if (f.Key == null) { setFocus = null; return; }
            var r = f.Value;
            if ((setFocus.StartsWith("row:") || setFocus.StartsWith("rm:") || setFocus.StartsWith("rs:")) && (r.Bottom < ListR.Y || r.Y > ListR.Bottom)) return;
            r.Inflate(3, 3);
            float pulse = 0.65f + 0.35f * (float)Math.Sin(clock.Elapsed.TotalSeconds * 6);
            bool round = setFocus == "close" || setFocus.StartsWith("rm:") || setFocus.StartsWith("rs:");
            using (var pen = new Pen(C.A(C.Yellow, pulse), 2.5f))
            {
                if (round) g.DrawEllipse(pen, r);
                else using (var path = Draw.RR(r, setFocus.StartsWith("f:") || setFocus.StartsWith("row:") ? 12 : r.Height / 2)) g.DrawPath(pen, path);
            }
            settingsDirty = true; // keep the ring pulsing
        }

        bool singleFilled;
        void ClearForm()
        {
            autoSteamId = null;
            foreach (var tb in Visibles) tb.Text = "";
            tbFolder.Text = "";
            pendingCover = null; editKey = null; editingPack = null; previewKey = null;
        }

        void SettingsClick(PointF pt)
        {
            if (!ModalR.Contains(pt)) { CloseSettings(); return; }
            var id = SettingsButtonAt(pt);
            if (id == null) return;
            if (GameEditAction(id) || GeneralAction(id)) { settingsDirty = true; panelSnapStale = true; return; }
            if (id == "close") CloseSettings();
            else if (id == "jump") ToggleJump();
            else if (id == "motion") ToggleMotion();
            else if (id == "browse") BrowseFolder();
            else if (id == "steam") FetchSteam();
            else if (id == "img") ChooseImage();
            else if (id == "imgauto") { pendingCover = null; Msg("Cover set to automatic.", true); }
            else if (id == "save") SavePack();
            else if (id == "cancel") { ClearForm(); Msg("Stopped editing. The form is ready for a new pack.", true); }
            else if (id == "reset") ResetBuiltin();
            else if (id.StartsWith("row:")) BeginEdit(id.Substring(4));
            else if (id.StartsWith("rm:")) RemoveEntry(id.Substring(3));
            else if (id.StartsWith("rs:")) RestoreEntry(id.Substring(3));
        }

        void BeginEdit(string key)
        {
            if (key.StartsWith("fd:")) { AnswerFound(int.Parse(key.Substring(3)), true); return; }
            var e = Entries().FirstOrDefault(x => x.Key == key);
            if (e == null) return;
            if (e.Hidden) { Msg("This pack is hidden. Click + to bring it back first.", false); return; }
            var p = e.P; if (p == null) return;
            editKey = key; editingPack = p; previewKey = null;
            {
                var esl = Entries(); int ix = esl.FindIndex(x => x.Key == key);
                if (ix >= 0)
                {
                    float top = ix * (RowH + RowGap), bot = top + RowH;
                    if (top - 3 < listScroll) listScroll = Math.Max(0, top - 3);
                    else if (bot + 3 > listScroll + ListR.Height) listScroll = bot + 3 - ListR.Height;
                    listScroll = Math.Max(0, Math.Min(MaxListScroll(esl.Count), listScroll));
                }
            }
            tbName.Text = p.Name;
            string exe = ExePath(p);
            try { exe = Path.GetFullPath(exe); } catch { }
            tbExe.Text = exe;
            tbFolder.Text = Path.GetDirectoryName(exe);
            tbSteam.Text = p.Steam ?? "";
            tbDesc.Text = p.Desc ?? "";
            tbGames.Text = string.Join("\r\n", p.Games.Select(x => x.Name + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + x.Desc)).ToArray());
            pendingCover = string.IsNullOrEmpty(p.CoverPath) ? null : ResolvePath(p.CoverPath);
            Msg("Editing " + p.Name + ". Change anything, then save.", true);
        }

        void GuessName(string exe)
        {
            if (tbName.Text.Trim().Length == 0 && exe != null) tbName.Text = Path.GetFileNameWithoutExtension(exe);
        }

        // one button: pick the pack folder; only if the game exe is unclear, pick the exe in that folder
        void BrowseFolder()
        {
            using (var d = new FolderBrowserDialog { Description = "Pick the folder that has the game", ShowNewFolderButton = false })
            {
                try { d.SelectedPath = Directory.Exists(tbFolder.Text) ? tbFolder.Text : baseDir; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                tbFolder.Text = d.SelectedPath;
                previewKey = null;
                var exe = Catalog.FindExeSure(d.SelectedPath);
                if (exe != null)
                {
                    tbExe.Text = exe;
                    tbFolder.Text = Path.GetDirectoryName(exe);
                    GuessName(exe);
                    Msg("Found the game. Check the details, then save.", true);
                    return;
                }
                Msg("Pick the game exe in that folder.", true);
                ChooseExe();
                if (tbExe.Text.Trim().Length > 0 && File.Exists(tbExe.Text.Trim())) Msg("Got it. Check the details, then save.", true);
            }
        }

        void ChooseExe()
        {
            using (var d = new OpenFileDialog { Filter = "Game (*.exe)|*.exe", Title = "Pick the game exe" })
            {
                try { if (Directory.Exists(tbFolder.Text)) d.InitialDirectory = tbFolder.Text; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                tbExe.Text = d.FileName;
                tbFolder.Text = Path.GetDirectoryName(d.FileName);
                GuessName(d.FileName);
                settingsMsg = null; previewKey = null;
            }
        }

        void ChooseImage()
        {
            using (var d = new OpenFileDialog { Filter = "Images (*.jpg, *.png)|*.jpg;*.jpeg;*.png;*.bmp", Title = "Pick a cover image, 460 x 215 looks best" })
            {
                try { if (Directory.Exists(tbFolder.Text)) d.InitialDirectory = tbFolder.Text; } catch { }
                if (d.ShowDialog(this) != DialogResult.OK) return;
                pendingCover = d.FileName;
                settingsMsg = null;
            }
        }

        string RelOrAbs(string path)
        {
            try
            {
                var full = Path.GetFullPath(path).TrimEnd('\\', '/');
                var root = Path.GetFullPath(baseDir).TrimEnd('\\', '/');
                if (full.Equals(root, StringComparison.OrdinalIgnoreCase)) return "";
                if (full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return full.Substring(root.Length + 1);
                return full;
            }
            catch { return path; }
        }

        bool IsEditing(Pack p)
        {
            if (editKey == null) return false;
            if (editKey.StartsWith("b:")) return !p.Custom && p.BuiltinKey == editKey.Substring(2);
            return p.Custom && "c:" + p.CustomIndex == editKey;
        }

        void SavePack()
        {
            string name = tbName.Text.Trim(), folder = tbFolder.Text.Trim(), exe = tbExe.Text.Trim();
            if (exe.Length == 0 && Directory.Exists(folder)) exe = Catalog.FindExe(folder) ?? "";
            if (exe.Length > 0 && !Path.IsPathRooted(exe)) exe = Path.Combine(folder.Length > 0 ? folder : baseDir, exe);
            if (name.Length == 0) { Msg("Give the pack a name first.", false); return; }
            if (exe.Length == 0 || !File.Exists(exe)) { Msg("Could not find the game exe. Use Browse or Choose.", false); return; }
            if (packs.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && !IsEditing(p))) { Msg("A pack with that name is already in the collection.", false); return; }

            var games = new List<CustomGame>();
            foreach (var raw in tbGames.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = raw.Trim(); if (line.Length == 0) continue;
                int dash = line.IndexOf(" - ", StringComparison.Ordinal);
                games.Add(dash > 0 ? new CustomGame { Name = line.Substring(0, dash).Trim(), Desc = line.Substring(dash + 3).Trim() } : new CustomGame { Name = line, Desc = "" });
            }
            // no game list: it is one game on its own (a standalone, or any game you add), so the list is made for you:
            // its own name, with the first sentence of the description as its one-liner
            if (games.Count == 0) games.Add(new CustomGame { Name = name, Desc = SteamInfo.OneLiner(tbDesc.Text.Trim()) ?? "" });
            string steam = tbSteam.Text.Trim();
            if (steam.Length > 0 && !steam.StartsWith("http", StringComparison.OrdinalIgnoreCase)) steam = "https://" + steam;

            string coverKey = editKey != null && editKey.StartsWith("b:") ? "builtin_" + editKey.Substring(2) : "pack_" + Search.Norm(name);
            string storedCover = pendingCover != null ? StoreCover(pendingCover, coverKey) ?? pendingCover : null;
            if (storedCover == null)
            {
                var header = Catalog.FindHeader(Path.GetDirectoryName(exe));
                if (header != null) StoreCover(header, coverKey); // remembered automatically, used if the folder disappears
            }
            var cp = new CustomPack
            {
                Name = name, Folder = RelOrAbs(Path.GetDirectoryName(exe)), Exe = Path.GetFileName(exe),
                Cover = storedCover, Steam = steam, Desc = tbDesc.Text.Trim(), Games = games
            };
            string done;
            if (editKey == null) { custom.Add(cp); addedThisSession.Add(name); done = "Added " + name + "! Close Settings to see it."; }
            else if (editKey.StartsWith("c:"))
            {
                int i = int.Parse(editKey.Substring(2));
                if (i >= 0 && i < custom.Count) custom[i] = cp; else custom.Add(cp);
                done = "Saved your changes to " + name + ".";
            }
            else
            {
                string key = editKey.Substring(2);
                cp.Replaces = key;
                int i = custom.FindIndex(c => c.Replaces == key);
                if (i >= 0) custom[i] = cp; else custom.Add(cp);
                done = "Saved your changes to " + name + ".";
            }
            var err = Catalog.Save(baseDir, custom);
            RebuildPacks(true);
            ClearForm();
            if (err != null) Msg("Changed, but " + err.ToLowerInvariant(), false); else Msg(done, true);
        }

        void ResetBuiltin()
        {
            if (editKey == null || !editKey.StartsWith("b:")) return;
            string key = editKey.Substring(2);
            custom.RemoveAll(c => c.Replaces == key);
            Catalog.Save(baseDir, custom);
            RebuildPacks(true);
            var b = Data.All().First(x => x.BuiltinKey == key);
            ClearForm();
            Msg(b.Name + " is back to the original.", true);
        }

        void RemoveEntry(string key)
        {
            if (key.StartsWith("fd:")) { AnswerFound(int.Parse(key.Substring(3)), false); return; }
            var e = Entries().FirstOrDefault(x => x.Key == key);
            if (e == null) return;
            if (e.IsCustom)
            {
                string nm = e.Name;
                Confirm3("HIDE OR REMOVE?", "Hide takes " + nm + " off the grid but keeps it in your Library, ready to bring back. Remove takes it off the launcher. The game files stay either way.", "KEEP IT", "HIDE", "REMOVE", () =>
                {
                    int ci = custom.FindIndex(c => c.Name == nm && c.Replaces == null);
                    if (ci < 0) return;
                    custom.RemoveAt(ci);
                    Msg("Removed " + nm + ".", true);
                    if (Detail) { tTarget = 0f; t = 0f; }
                    if (editKey != null) ClearForm();
                    Catalog.Save(baseDir, custom);
                    RebuildPacks(true);
                }, () =>
                {
                    // hidden: off the grid, still in the Library list with a + to bring it back
                    int ci = custom.FindIndex(c => c.Name == nm && c.Replaces == null);
                    if (ci < 0) return;
                    custom[ci].Hidden = true;
                    Msg("Hid " + nm + ". Click + to bring it back.", true);
                    if (Detail) { tTarget = 0f; t = 0f; }
                    if (editKey != null) ClearForm();
                    Catalog.Save(baseDir, custom); entriesCache = null;
                    RebuildPacks(true);
                });
                return;
            }
            else
            {
                int i = custom.FindIndex(c => c.Replaces == e.BuiltinKey);
                if (i >= 0) custom[i].Hidden = true;
                else custom.Add(new CustomPack { Name = e.Name, Replaces = e.BuiltinKey, Hidden = true, Games = new List<CustomGame>() });
                Msg("Hid " + e.Name + ". Click + to bring it back.", true);
            }
            if (Detail) { tTarget = 0f; t = 0f; }
            if (editKey != null) ClearForm();
            Catalog.Save(baseDir, custom);
            RebuildPacks(true);
        }

        void RestoreEntry(string key)
        {
            if (key.StartsWith("c:"))
            {
                int ci; if (!int.TryParse(key.Substring(2), out ci) || ci < 0 || ci >= custom.Count) return;
                custom[ci].Hidden = false;
                Msg("Brought back " + custom[ci].Name + ".", true);
                Catalog.Save(baseDir, custom); entriesCache = null; RebuildPacks(true);
                return;
            }
            if (!key.StartsWith("b:")) return;
            string bk = key.Substring(2);
            int i = custom.FindIndex(c => c.Replaces == bk);
            if (i < 0) return;
            if (string.IsNullOrEmpty(custom[i].Exe)) custom.RemoveAt(i); else custom[i].Hidden = false;
            Catalog.Save(baseDir, custom);
            RebuildPacks(true);
            Msg("Brought " + Data.All().First(x => x.BuiltinKey == bk).Name + " back.", true);
        }

        string autoSteamId;
        void FetchSteam()
        {
            if (fetching) return;
            string id = SteamInfo.AppId(tbSteam.Text);
            if (id == null) { Msg("Paste the game's Steam store link first.", false); return; }
            tbSteam.Text = "https://store.steampowered.com/app/" + id;
            fetching = true;
            Msg("Getting the pack info from Steam...", true);
            string folderHeader = Catalog.FindHeader(tbFolder.Text.Trim());
            bool wantCover = pendingCover == null && folderHeader == null && (editingPack == null || string.IsNullOrEmpty(editingPack.Res));
            string coverDir = CoversDir();
            var ui = System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext();
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                try { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; } catch { } // TLS 1.2
                using (var wc = new System.Net.WebClient { Encoding = Encoding.UTF8 })
                {
                    wc.Headers.Add("User-Agent", "Mozilla/5.0");
                    string json = wc.DownloadString("https://store.steampowered.com/api/appdetails?appids=" + id + "&l=english");
                    var r = SteamInfo.Parse(json, id);
                    string cover = null;
                    if (r != null && wantCover && !string.IsNullOrEmpty(r.HeaderUrl))
                    {
                        foreach (var dir in new[] { coverDir, Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JackboxPartyLauncher"), "covers") })
                        {
                            try
                            {
                                Directory.CreateDirectory(dir);
                                string f = Path.Combine(dir, id + ".jpg");
                                File.WriteAllBytes(f, wc.DownloadData(r.HeaderUrl));
                                cover = f; break;
                            }
                            catch { }
                        }
                    }
                    return new KeyValuePair<SteamInfo.Result, string>(r, cover);
                }
            }).ContinueWith(task =>
            {
                fetching = false;
                if (task.IsFaulted || task.Result.Key == null)
                {
                    if (newPackPrefill != null) { Msg("Filled in from the Megapicker. Steam is offline: no cover yet.", false); newPackPrefill = null; return; }
                    Msg("Could not get info from Steam. Check the link and your internet.", false); return;
                }
                var r = task.Result.Key;
                if (tbName.Text.Trim().Length == 0 && !string.IsNullOrEmpty(r.Name)) tbName.Text = r.Name;
                if (!string.IsNullOrEmpty(r.Desc)) tbDesc.Text = r.Desc;
                // Jackbox's own game list (Megapicker) beats reading it out of the Steam page text
                var mpPack = MpCatalog.PackForSteam(id);
                var mpGames = mpPack != null ? MpCatalog.GamesOf(mpPack.Id) : new List<MpCatalog.G>();
                if (mpGames.Count > 0) tbGames.Text = string.Join("\r\n", mpGames.Select(x => x.Title + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + SteamInfo.OneLiner(x.Desc))).ToArray());
                else if (r.Games.Count > 0) tbGames.Text = string.Join("\r\n", r.Games.Select(x => x.Name + (string.IsNullOrEmpty(x.Desc) ? "" : " - " + x.Desc)).ToArray());
                else if (tbName.Text.Trim().Length > 0)
                {
                    // no game list on the page: it is one game on its own, so it lists itself, with a bit of its description
                    string one = SteamInfo.OneLiner(r.Desc ?? tbDesc.Text);
                    tbGames.Text = tbName.Text.Trim() + (string.IsNullOrEmpty(one) ? "" : " - " + one);
                    singleFilled = true;
                }
                if (task.Result.Value != null) { pendingCover = task.Result.Value; previewKey = null; }
                var got = new List<string>();
                if (!string.IsNullOrEmpty(r.Desc)) got.Add("description");
                if (r.Games.Count > 0) got.Add(r.Games.Count + " games");
                if (task.Result.Value != null) got.Add("cover");
                if (mpGames.Count > 0) { got.RemoveAll(x => x.EndsWith(" games")); got.Add(mpGames.Count + " games from the Megapicker"); }
                string folderNote = tbExe.Text.Trim().Length > 0 ? " Its folder is filled in too." : " Pick its folder with BROWSE.";
                if (newPackPrefill != null) { singleFilled = false; Msg("Found " + newPackPrefill + ": filled in " + string.Join(", ", got.ToArray()) + "." + folderNote + " Then save.", true); newPackPrefill = null; }
                else if (singleFilled) { singleFilled = false; Msg("Got the " + (got.Count > 0 ? string.Join(" and ", got.ToArray()) : "page") + ". Added as a single game.", true); }
                else if (r.Games.Count == 0 && mpGames.Count == 0) Msg("Got the " + (got.Count > 0 ? string.Join(" and ", got.ToArray()) : "page") + ", but no game list. Type the games in.", true);
                else Msg("Filled in " + string.Join(", ", got.ToArray()) + ". Check it, then save.", true);
            }, ui);
        }

        string autoFolder, autoHeader;
        Bitmap previewRounded; Image previewRoundedSrc;
        Image PreviewCover()
        {
            string folder = tbFolder.Text.Trim();
            if (folder != autoFolder)
            {
                autoFolder = folder; autoHeader = null;
                try { if (folder.Length > 0 && Directory.Exists(folder)) autoHeader = Catalog.FindHeader(folder); } catch { }
            }
            string auto = autoHeader;
            string remembered = editingPack != null ? StoredCover(CoverKey(editingPack)) : null;
            string key = pendingCover ?? auto ?? remembered ?? (editingPack != null && !string.IsNullOrEmpty(editingPack.Res) ? "res:" + editingPack.Res : "gen:" + tbName.Text.Trim());
            if (key != previewKey)
            {
                previewKey = key;
                if (previewImg != null) previewImg.Dispose();
                previewImg = null;
                if (key.StartsWith("res:")) previewImg = Native.Res("cover_" + key.Substring(4) + ".png");
                else if (!key.StartsWith("gen:")) try { using (var tmp = Image.FromFile(key)) previewImg = new Bitmap(tmp); } catch { }
                if (previewImg == null) previewImg = GeneratedCover(tbName.Text.Trim().Length > 0 ? tbName.Text.Trim() : "New Pack");
            }
            return previewImg;
        }

        // a label with a small on/off switch at its right
        void SwitchBtn(Gfx g, string id, RectangleF r, string label, bool on, float a)
        {
            float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
            using (var p = Draw.RR(r, r.Height / 2))
            {
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, Color.FromArgb(64, 52, 108), h), a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Lerp(Color.FromArgb(90, 80, 130), C.Yellow, h), a), 1.2f)) g.DrawPath(pen, p);
            }
            var tr = new RectangleF(r.Right - 10 - 26, r.Y + r.Height / 2 - 7.5f, 26, 15);
            // the label never runs into the toggle
            Draw.Fit(g, fBadge, label, C.A(C.Lerp(C.Soft, Color.White, h), a), r.X + 12, r.Y + (r.Height - fBadge.LineH) / 2, tr.X - 8 - (r.X + 12));
            using (var tp = Draw.RR(tr, 7.5f)) using (var tb = new SolidBrush(C.A(on ? C.Yellow : Color.FromArgb(80, 70, 120), a))) g.FillPath(tb, tp);
            float kx = on ? tr.Right - 13 : tr.X + 2;
            using (var kb = new SolidBrush(C.A(on ? C.Ink : C.Soft, a))) g.FillEllipse(kb, kx, tr.Y + 2, 11, 11);
        }

        void Btn(Gfx g, string id, RectangleF r, string text, bool primary, float a)
        {
            float h; if (!btnHover.TryGetValue(id, out h)) btnHover[id] = h = 0;
            using (var p = Draw.RR(r, r.Height / 2))
            {
                if (primary)
                {
                    using (var sp = Draw.RR(new RectangleF(r.X, r.Y + 4, r.Width, r.Height), r.Height / 2))
                    using (var sb = new SolidBrush(C.A(Color.FromArgb(200, 150, 90, 0), a))) g.FillPath(sb, sp);
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Yellow, Color.FromArgb(255, 232, 120), h), a))) g.FillPath(b, p);
                    Draw.Center(g, fLabel, text, C.A(C.Ink, a), r);
                }
                else
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, Color.FromArgb(64, 52, 108), h), a))) g.FillPath(b, p);
                    using (var pen = new Pen(C.A(C.Lerp(C.Muted, C.Yellow, h), a), 1.5f)) g.DrawPath(pen, p);
                    Draw.Center(g, fLabel, text, C.A(C.Lerp(C.Soft, C.Yellow, h), a), r);
                }
            }
        }

        void Field(Gfx g, RectangleF r, TextBox tb, float a)
        {
            bool typing = oskOpen && tb != null && oskTarget == tb;
            bool focus = tb != null && (tb.Focused || typing);
            using (var p = Draw.RR(r, 10))
            {
                using (var b = new SolidBrush(C.A(C.Panel2, a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(focus ? C.Yellow : Color.FromArgb(90, 80, 130), a), focus ? 2f : 1.2f)) g.DrawPath(pen, p);
            }
            if (tb != null && tb.Multiline && tb.Visible && !snapping && !IsMono)
            {
                // slim scrollbar, only when the text does not fit
                try
                {
                    int lines = (int)Native.SendMessage(tb.Handle, 0x00BA /* EM_GETLINECOUNT */, IntPtr.Zero, IntPtr.Zero);
                    int first = (int)Native.SendMessage(tb.Handle, 0x00CE /* EM_GETFIRSTVISIBLELINE */, IntPtr.Zero, IntPtr.Zero);
                    int shown = Math.Max(1, (int)(tb.ClientSize.Height / (float)tb.Font.GetHeight()));
                    if (lines > shown)
                    {
                        float trackY = r.Y + 8, trackH = r.Height - 16;
                        float th = Math.Max(12, trackH * shown / lines), ty = trackY + (trackH - th) * Math.Min(1f, first / (float)Math.Max(1, lines - shown));
                        using (var p = Draw.RR(new RectangleF(r.Right - 8, trackY, 3, trackH), 1.5f)) using (var b = new SolidBrush(C.A(Color.FromArgb(60, 255, 255, 255), a))) g.FillPath(b, p);
                        using (var p = Draw.RR(new RectangleF(r.Right - 8, ty, 3, th), 1.5f)) using (var b = new SolidBrush(C.A(C.Soft, a))) g.FillPath(b, p);
                    }
                }
                catch { }
            }
            if (tb != null && (!tb.Visible || snapping) && (settingsAnim > 0.97f || snapping))
            {
                // the box itself is hidden (the keyboard is open): show what it holds, ending in a caret when typing
                string txt = tb.Text.Replace("\r\n", "  /  ");
                var tf = fSmall;
                float maxW = r.Width - 28;
                while (txt.Length > 1 && Draw.W(g, tf, txt + (typing ? "|" : "")) > maxW) txt = txt.Substring(1);
                if (tb.Text.Length == 0 && !typing) return;
                Draw.Txt(g, tf, txt + (typing ? "|" : ""), C.A(Color.White, a), r.X + 12, r.Y + Math.Min(7, (r.Height - tf.LineH) / 2));
            }
        }

        void SmallIconButton(Gfx g, string id, RectangleF r, bool plus, float a)
        {
            float h; btnHover.TryGetValue(id, out h);
            if (!btnHover.ContainsKey(id)) btnHover[id] = 0;
            using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, plus ? C.Teal : C.Pink, h), a))) g.FillEllipse(b, r);
            using (var pen = new Pen(C.A(Color.White, a), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float x0 = r.X + r.Width / 2, y0 = r.Y + r.Height / 2;
                if (plus) { g.DrawLine(pen, x0 - 5, y0, x0 + 5, y0); g.DrawLine(pen, x0, y0 - 5, x0, y0 + 5); }
                else { g.DrawLine(pen, x0 - 4, y0 - 4, x0 + 4, y0 + 4); g.DrawLine(pen, x0 + 4, y0 - 4, x0 - 4, y0 + 4); }
            }
        }

        // While Settings opens or closes, the panel is one finished picture that fades and scales as a whole.
        // (Fading every label, field and button on its own let the launcher show through each of them:
        // the see-through "remnants" of the panel while going back to the menu.)
        // see-through copies of the panel at a few strengths, made once each: a fading copy drawn with a color
        // matrix is one of the slowest things GDI+ does, and at full screen it was most of each Settings frame
        readonly Bitmap[] panelFades = new Bitmap[13];
        Bitmap PanelFade(float a)
        {
            int lv = (int)Math.Round(a * 12);
            if (lv >= 12) return panelSnap;
            if (lv <= 0) return null;
            if (panelFades[lv] == null)
            {
                var bm = new Bitmap(panelSnap.Width, panelSnap.Height, PixelFormat.Format32bppPArgb);
                using (var fg = Gfx.Open(bm))
                using (var ia = new ImageAttributes())
                {
                    fg.Clear(Color.Transparent);
                    Gfx.SetAlpha(ia, lv / 12f);
                    fg.DrawImage(panelSnap, new Rectangle(0, 0, bm.Width, bm.Height), 0, 0, bm.Width, bm.Height, GraphicsUnit.Pixel, ia);
                }
                panelFades[lv] = bm;
            }
            return panelFades[lv];
        }
        Bitmap panelSnap; bool snapping, panelSnapStale = true; double panelQuietSince; int panelSnapX, panelSnapY;
        void MakePanelSnap()
        {
            // only the panel and its shadow are kept (not the whole screen), and it fades and slides without
            // being resized: a plain see-through copy at whole pixels is the cheapest picture GDI+ can draw
            var pr = new RectangleF(ModalR.X - 14, ModalR.Y - 8, ModalR.Width + 28, ModalR.Height + 32);
            int rx = (int)Math.Floor(offX + pr.X * scale), ry = (int)Math.Floor(offY + pr.Y * scale);
            int rw = (int)Math.Ceiling(pr.Width * scale) + 2, rh = (int)Math.Ceiling(pr.Height * scale) + 2;
            if (panelSnap == null || panelSnap.Width != rw || panelSnap.Height != rh)
            {
                if (panelSnap != null) panelSnap.Dispose();
                panelSnap = new Bitmap(Math.Max(1, rw), Math.Max(1, rh), PixelFormat.Format32bppPArgb);
            }
            panelSnapX = rx; panelSnapY = ry;
            for (int k = 0; k < panelFades.Length; k++) if (panelFades[k] != null) { panelFades[k].Dispose(); panelFades[k] = null; }
            using (var pg = Gfx.Open(panelSnap))
            {
                pg.Clear(Color.Transparent);
                pg.SmoothingMode = SmoothingMode.AntiAlias;
                pg.TextRenderingHint = TextRenderingHint.AntiAlias;
                pg.InterpolationMode = InterpolationMode.Bilinear;
                pg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                pg.TranslateTransform(offX - rx, offY - ry); pg.ScaleTransform(scale, scale);
                snapping = true;
                try { DrawSettings(pg); } finally { snapping = false; }
            }
        }
        void DrawSettings(Gfx g)
        {
            float a = snapping ? 1f : Draw.EaseOut(settingsAnim);
            if (!snapping)
                using (var b = new SolidBrush(Color.FromArgb((int)(170 * a), 8, 4, 20))) g.FillRectangle(b, -ExtX - 2, -2, W + 2 * ExtX + 4, ClientSize.Height / scale + 4); // whole screen, also in full screen
            if (!snapping && settingsAnim < 0.999f)
            {
                if (panelSnap == null || panelSnapStale) { MakePanelSnap(); panelSnapStale = false; }
                int rx = panelSnapX, ry = panelSnapY;
                var st = g.Save();
                g.ResetTransform();
                var im0 = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                int sy = ry + (int)Math.Round((1 - a) * 18 * scale);
                var fade = PanelFade(a);
                if (fade != null) g.DrawImageUnscaled(fade, rx, sy);
                g.InterpolationMode = im0;
                g.Restore(st);
                return;
            }

            var state = g.Save();
            float s = 0.94f + 0.06f * a;
            float cx = ModalR.X + ModalR.Width / 2, cy = ModalR.Y + ModalR.Height / 2;
            g.TranslateTransform(cx, cy + (1 - a) * 16); g.ScaleTransform(s, s); g.TranslateTransform(-cx, -cy);

            var M = ModalR;
            for (int i = 6; i >= 1; i--)
                using (var sp = Draw.RR(new RectangleF(M.X - i, M.Y + 6 + i * 2, M.Width + i * 2, M.Height + i), 20))
                using (var sb = new SolidBrush(Color.FromArgb((int)(26 * a), 0, 0, 0))) g.FillPath(sb, sp);
            using (var p = Draw.RR(M, 18))
            {
                using (var b = new SolidBrush(C.A(Color.FromArgb(28, 21, 52), a))) g.FillPath(b, p);
                var clip = g.Clip;
                bool clipped = true;
                try { g.SetClip(p, CombineMode.Intersect); } catch { clipped = false; } // Mono's drawing library can refuse this
                if (clipped)
                    using (var gb = Gfx.Lin(new RectangleF(M.X, M.Y, M.Width, 6), C.Purple, C.Pink, LinearGradientMode.Horizontal))
                        g.FillRectangle(gb, M.X, M.Y, M.Width, 6);
                g.Clip = clip;
                using (var pen = new Pen(C.A(Color.FromArgb(70, 255, 255, 255), a), 1.2f)) g.DrawPath(pen, p);
            }

            Draw.Txt(g, fLabel, "SETTINGS", C.A(C.Yellow, a), M.X + 24, M.Y + 20);
            Draw.Txt(g, fDetailTitle, SettingsTitle, C.A(C.Text, a), M.X + 23, M.Y + 38);
            // the two pages of Settings
            Seg(g, "tab:1", TabR(0), "GENERAL", settingsTab == 1, a);
            Seg(g, "tab:0", TabR(1), "LIBRARY", settingsTab == 0, a);
            Seg(g, "tab:3", TabR(2), "STATS", settingsTab == 3, a);
            if (settingsMsg != null)
                {
                    // all the room between the page title and the right edge; a message too long for one line wraps onto two
                    float left = M.X + 29 + Draw.W(g, fDetailTitle, SettingsTitle) + 28, room = M.Right - 30 - left;
                    var mc = C.A(settingsMsgOk ? C.Teal : C.Pink, a);
                    if (Draw.W(g, fSmall, settingsMsg) <= room) Draw.Right(g, fSmall, settingsMsg, mc, M.Right - 30, M.Y + 61);
                    else
                    {
                        var words = settingsMsg.Split(' '); string l1 = "";
                        int wi = 0;
                        for (; wi < words.Length; wi++) { string tryL = l1.Length == 0 ? words[wi] : l1 + " " + words[wi]; if (Draw.W(g, fSmall, tryL) > room) break; l1 = tryL; }
                        string l2 = Draw.FitText(g, fSmall, string.Join(" ", words.Skip(wi)), room);
                        Draw.Right(g, fSmall, l1, mc, M.Right - 30, M.Y + 55 - fSmall.LineH * 0.5f);
                        Draw.Right(g, fSmall, l2, mc, M.Right - 30, M.Y + 55 + fSmall.LineH * 0.5f);
                    }
                }

            // close button
            {
                var r = new RectangleF(M.Right - 56, M.Y + 22, 32, 32);
                float h; if (!btnHover.TryGetValue("close", out h)) btnHover["close"] = 0;
                using (var b = new SolidBrush(C.A(C.Lerp(C.Panel2, C.Pink, h), a))) g.FillEllipse(b, r);
                using (var pen = new Pen(C.A(Color.White, a), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    float x0 = r.X + r.Width / 2, y0 = r.Y + r.Height / 2;
                    g.DrawLine(pen, x0 - 5, y0 - 5, x0 + 5, y0 + 5); g.DrawLine(pen, x0 + 5, y0 - 5, x0 - 5, y0 + 5);
                }
            }

            if (settingsTab == 1) { DrawGeneral(g, a); goto settingsEnd; }
            if (settingsTab == 2) { DrawGameEdit(g, a); goto settingsEnd; }
            if (settingsTab == 3) { DrawStats(g, a); goto settingsEnd; }
            // the catalog page in cards too: your packs, the cover, and the pack's details (the button sits below)
            foreach (var cr in new[] { new RectangleF(LX - 14, M.Y + 92, LW + 28, 240), new RectangleF(LX - 14, M.Y + 344, LW + 28, 148), new RectangleF(RX - 14, M.Y + 92, RWd + 28, 400) }) // same top as General and Edit Game, 12 apart
                using (var cp = Draw.RR(cr, 14))
                {
                    using (var cb = new SolidBrush(C.A(Color.FromArgb(36, 27, 68), a))) g.FillPath(cb, cp);
                    using (var cpen = new Pen(C.A(Color.FromArgb(58, 48, 98), a), 1.2f)) g.DrawPath(cpen, cp);
                }
            // ---- left: every pack, click to edit
            Draw.Txt(g, fLabel, "ALL PACKS", C.A(C.Yellow, a), LX, M.Y + 102);
            Draw.Txt(g, fCaption2, "click one to edit it", C.A(C.Muted, a), LX + Draw.W(g, fLabel, "ALL PACKS") + 8, M.Y + 104);
            var es = Entries();
            listScroll = Math.Max(0, Math.Min(MaxListScroll(es.Count), listScroll));
            var oldClip = g.Clip;
            g.SetClip(ListR, CombineMode.Intersect);
            for (int i = 0; i < es.Count; i++)
            {
                var e = es[i];
                var row = RowRect(i);
                if (row.Bottom < ListR.Y || row.Y > ListR.Bottom) continue;
                float hh; btnHover.TryGetValue("row:" + e.Key, out hh);
                if (!btnHover.ContainsKey("row:" + e.Key)) btnHover["row:" + e.Key] = 0;
                bool editing = e.Key == editKey;
                using (var p = Draw.RR(row, 10))
                {
                    using (var b = new SolidBrush(C.A(C.Lerp(C.Panel, C.Panel2, Math.Max(hh, editing ? 1 : 0)), a))) g.FillPath(b, p);
                    if (editing) using (var pen = new Pen(C.A(C.Yellow, a), 2)) g.DrawPath(pen, p);
                }
                var th = new RectangleF(row.X + 6, row.Y + 5, 73, 34);
                if (e.P != null) DrawTile(g, e.P, th, a);
                else using (var p = Draw.RR(th, 6)) using (var b = new SolidBrush(C.A(Color.FromArgb(60, 52, 90), a))) g.FillPath(b, p);
                float ta = e.Hidden ? 0.5f : 1f;
                Draw.Fit(g, fChip, e.Disp, C.A(C.Text, a * ta), row.X + 88, row.Y + 3, row.Width - 126);
                string sub; Color sc = C.Muted;
                if (e.Found >= 0) { sub = "Found: click to add it"; sc = C.Yellow; }
                else if (e.Hidden) sub = "Hidden from the grid";
                else if (e.P != null && !e.P.Installed) { sub = "Not installed"; sc = C.Pink; }
                else { sub = "Installed"; sc = C.Teal; }
                Draw.Fit(g, fCaption2, sub, C.A(sc, a * (e.Hidden ? 0.8f : 1f)), row.X + 88, row.Y + 25, row.Width - 126);
                SmallIconButton(g, (e.Hidden ? "rs:" : "rm:") + e.Key, new RectangleF(row.Right - 32, row.Y + 9, 26, 26), e.Hidden, a);
            }
            g.Clip = oldClip;
            float mls = MaxListScroll(es.Count);
            if (mls > 0)
            {
                float thumbH = Math.Max(30, ListR.Height * ListR.Height / (ListR.Height + mls));
                float thumbY = ListR.Y + (ListR.Height - thumbH) * (listScroll / mls);
                using (var p = Draw.RR(new RectangleF(ListR.Right - 4, thumbY, 4, thumbH), 2)) using (var b = new SolidBrush(C.A(C.Muted, 0.7f * a))) g.FillPath(b, p);
            }

            // ---- left: cover
            Draw.Txt(g, fLabel, "COVER", C.A(C.Yellow, a), LX, M.Y + 354); // same distance from its card top as ALL PACKS
            var thr = Thumb;
            var img = PreviewCover();
            if (previewRounded == null || previewRoundedSrc != img)
            {
                if (previewRounded != null) previewRounded.Dispose();
                previewRoundedSrc = img;
                int pw = (int)Math.Round(thr.Width * scale), ph = (int)Math.Round(thr.Height * scale);
                previewRounded = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb);
                using (var scaledImg = new Bitmap(pw, ph, PixelFormat.Format32bppPArgb))
                {
                    using (var sg = Gfx.Open(scaledImg)) { sg.InterpolationMode = InterpolationMode.HighQualityBicubic; sg.PixelOffsetMode = PixelOffsetMode.HighQuality; sg.DrawImage(img, new Rectangle(0, 0, pw, ph)); }
                    using (var rg = Gfx.Open(previewRounded))
                    using (var tb = new TextureBrush(scaledImg, WrapMode.Clamp))
                    using (var path = Draw.RR(new RectangleF(0, 0, pw, ph), 8 * scale))
                    { rg.SmoothingMode = SmoothingMode.AntiAlias; rg.FillPath(tb, path); }
                }
            }
            if (a >= 0.998f) g.DrawImage(previewRounded, thr);
            else using (var ia = new ImageAttributes())
            {
                Gfx.SetAlpha(ia, a);
                var pts = new[] { new PointF(thr.X, thr.Y), new PointF(thr.Right, thr.Y), new PointF(thr.X, thr.Bottom) };
                g.DrawImage(previewRounded, pts, new RectangleF(0, 0, previewRounded.Width, previewRounded.Height), GraphicsUnit.Pixel, ia);
            }
            using (var p = Draw.RR(thr, 8)) using (var pen = new Pen(C.A(Color.FromArgb(90, 255, 255, 255), a), 1)) g.DrawPath(pen, p);
            Btn(g, "img", new RectangleF(LX + 180, thr.Y, 112, 34), "CHOOSE", false, a);
            Btn(g, "imgauto", new RectangleF(LX + 180, thr.Y + 42, 112, 34), "AUTO", false, a);
            string coverNote = pendingCover != null ? "Using the image you picked"
                : previewKey != null && previewKey.StartsWith("res:") ? "Using the built-in cover"
                : previewKey != null && !previewKey.StartsWith("gen:") ? "Found header image in the folder"
                : "No header found, so one is made for you";
            Draw.Fit(g, fCaption2, coverNote, C.A(C.Muted, a), LX, thr.Bottom + 8, LW);

            // ---- right: form
            Draw.Txt(g, fLabel, editKey == null ? "PACK OR STANDALONE GAME NAME" : "PACK NAME", C.A(C.Yellow, a), RX, M.Y + 102); Field(g, FName, tbName, a);
            // a tip in the empty space beside the buttons
            if (editKey == null) Draw.Txt(g, fCaption2, PadPS || padNav ? "Tip: hold SELECT on any pack or game to edit it right there" : "Tip: right-click any pack or game to edit it right there", C.A(C.Muted, a), LX - 2, M.Y + 517);
            Draw.Txt(g, fLabel, "GAME", C.A(C.Yellow, a), RX, M.Y + 166);
            Draw.Txt(g, fCaption2, "only for packs or games the scanner did not find", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "GAME") + 8, M.Y + 168);
            Field(g, FExe, tbExe, a);
            Btn(g, "browse", new RectangleF(RX + RWd - 100, FExe.Y, 100, 34), "BROWSE", false, a);
            Draw.Txt(g, fLabel, "STEAM LINK", C.A(C.Yellow, a), RX, M.Y + 230);
            Draw.Txt(g, fCaption2, editKey == null ? "paste it to fill in the description, games and cover" : "FROM STEAM fills in the description and games again", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "STEAM LINK") + 8, M.Y + 232);
            Field(g, FSteam, tbSteam, a);
            Btn(g, "steam", new RectangleF(RX + RWd - 120, FSteam.Y, 120, 34), fetching ? "LOADING..." : "FROM STEAM", false, a);
            Draw.Txt(g, fLabel, "DESCRIPTION", C.A(C.Yellow, a), RX, M.Y + 294);
            Draw.Txt(g, fCaption2, "optional", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "DESCRIPTION") + 8, M.Y + 296);
            Field(g, FDesc, tbDesc, a);
            Draw.Txt(g, fLabel, "GAMES", C.A(C.Yellow, a), RX, M.Y + 372);
            Draw.Txt(g, fCaption2, "for packs, one per line. Leave empty for a single game", C.A(C.Muted, a), RX + Draw.W(g, fLabel, "GAMES") + 8, M.Y + 374);
            Field(g, FGames, tbGames, a);
            Btn(g, "save", SaveR, editKey == null ? "ADD TO LIBRARY" : "SAVE CHANGES", true, a);
            if (editKey != null)
            {
                Btn(g, "cancel", CancelR, "CANCEL", false, a);
                if (editKey.StartsWith("b:") && custom.Any(c => c.Replaces == editKey.Substring(2)))
                    Btn(g, "reset", ResetR, "RESET TO ORIGINAL", false, a);
            }

        settingsEnd:
            if (!snapping) DrawSettingsFocus(g);
            if (!snapping) DrawSettingTip(g);
            g.Restore(state);
            if (!snapping && oskOpen && oskTarget != null) DrawOsk(g);
        }

        // ---- what each General setting does, shown when the mouse rests on it for a moment
        double overBtnAt;
        static string SettingTip(string id)
        {
            switch (id)
            {
                case "g:scr:0": return "Opens in full screen or in a window, the way you left it last time.";
                case "g:scr:1": return "Always opens in full screen.";
                case "g:scr:2": return "Always opens in a window.";
                case "g:view:0": return "Opens on Packs or Games, whichever you were on last time.";
                case "g:view:1": return "Always opens on Packs: one tile for each pack.";
                case "g:view:2": return "Always opens on Games: every game from every pack.";
                case "g:filt:0": return "Starts on All, Favorites or Recent, whichever you were on last time.";
                case "g:filt:1": return "Starts by showing everything.";
                case "g:filt:2": return "Starts by showing only the packs and games you liked.";
                case "g:filt:3": return "Starts by showing what you played lately.";
                case "g:pl:-": case "g:pl:+": return "The player count the launcher starts with: the one from last time, any, or a set number. Games that do not fit are dimmed.";
                case "g:splash": return "Plays the box guy intro when the launcher starts. Turn it off to open straight away.";
                case "g:recs": return "Shows a row of five picks at the top of Games, chosen for your player count. New picks every time you open the launcher.";
                case "g:folder": return "Pick the folder your games are installed in, if they are not next to the launcher or in Steam.";
                case "g:folder0": return "Look for games next to the launcher again.";
                case "g:miss:0": return "Shows packs you do not have too, marked Not installed.";
                case "g:miss:1": return "Shows only packs and games that are installed.";
                case "g:sfx": return "How loud the clicks and other sound effects are.";
                case "g:mus": return "How loud the background music is.";
                case "g:music": return "Pick your own music to play in the background: MP3, M4A, WMA, WAV and other files Windows can play.";
                case "g:music0": return "Go back to the built-in music: the Fibbage 3 lobby music from The Jackbox Party Pack 4.";
                case "g:pad:0": return "Shows Xbox or PlayStation buttons to match the controller you use.";
                case "g:pad:1": return "Always shows Xbox buttons:";
                case "g:pad:2": return "Always shows PlayStation buttons:";
                case "jump": return "The box guy jumps out and blows a kiss when you close the launcher.";
                case "motion": return "Turns off the confetti, twinkles, chasing lights and the box guy's hops, and tiles and pages move almost at once. A few quick fades stay. Good for slower PCs.";
                case "g:fam": return "Hides the Naughty Pack and other adults-only games.";
                case "g:text": return "Makes captions, descriptions and notes bigger, for reading from a couch. Titles and buttons stay the same.";
                case "g:musicon": return "Plays the launcher music. The same as the music button at the top.";
                case "g:gpu": return "The graphics card draws the launcher: much smoother, most of all at full screen. On by itself when a graphics card is found; without one, the processor draws everything.";
                case "g:logo": return "Skips the Jackbox Games logo video when a pack starts. The video file is moved aside while the pack runs and put back when it closes.";
                case "g:backup": return "Saves your favorites, play history, stats, game edits, hidden games, added packs and settings into one file. Covers and music are not included.";
                case "g:restore": return "Loads a backup file. It replaces what the launcher has now (a copy of that is saved in the data folder first), then the launcher restarts.";
                case "g:reset": return "Clears your Recent list and play history (times played, last played, time spent, the charts). Press twice to confirm.";
                // Library
                case "browse": return "Pick the pack or game's exe (or its folder). Only needed for games the scanner did not find.";
                case "steam": return "Paste a Steam store link first: this fills in the description, the game list and the cover.";
                case "img": return "Pick your own cover picture (PNG or JPG).";
                case "imgauto": return "Use the automatic cover: the game's own header picture, Steam's cover, or a made-up one.";
                case "save": return "Adds the pack or game to the launcher, or saves your changes to it.";
                case "cancel": return "Stop editing without saving.";
                case "reset": return "Undo your changes to this built-in pack and go back to the original.";
                // Edit Game
                case "ge:pic": return "Pick a picture for this game. Without one, its pack's cover is used.";
                case "ge:nopic": return "Remove this game's picture and use its pack's cover again.";
                case "ge:pmin-": case "ge:pmin+": return "The fewest players this game needs.";
                case "ge:pmax-": case "ge:pmax+": return "The most players this game allows.";
                case "ge:min-": case "ge:min+": return "About how long the game takes. Small steps for short games, bigger ones for long games (up to 100 hours).";
                case "ge:orig": return "Undo all your changes to this game: name, picture, description, categories, players and length.";
                case "ge:hide": return "Keeps this game out of the Games view, search and picks. It still shows on its pack's page, where you can open it and show it again.";
                case "ge:save": return "Save your changes to this game.";
                case "ge:cancel": return "Close without saving.";
            }
            if (id.StartsWith("row:")) return "Click to edit this pack or game: name, cover, description and game list.";
            if (id.StartsWith("rm:")) return "Hide it or remove it from the launcher. The game itself is not uninstalled.";
            if (id.StartsWith("rs:")) return "Bring it back into the launcher.";
            if (id.StartsWith("ge:tag:")) return "Turn this category on or off for the game. The first one picked is its main category.";
            return null;
        }
        void DrawSettingTip(Gfx g)
        {
            if (overBtn == null || padNav || settingsAnim < 1f || quitAsk) return;
            string tip = SettingTip(overBtn); if (tip == null) return;
            double held = clock.Elapsed.TotalMilliseconds - overBtnAt;
            if (held < 450) { settingsDirty = true; return; } // a short rest first, so passing over buttons shows nothing
            float a = Draw.Clamp01((float)(held - 450) / 140f); if (a < 1f) settingsDirty = true;
            RectangleF b = RectangleF.Empty; foreach (var kv in SettingsButtons()) if (kv.Key == overBtn) { b = kv.Value; break; } if (b.IsEmpty) return;
            const float tw = 280, pad = 10;
            float th = Draw.MixedHeight(fCaption2, tip, tw - pad * 2, 200f) + pad * 2 - 2;
            bool padIcons = overBtn == "g:pad:1" || overBtn == "g:pad:2"; // the buttons themselves, under the words
            if (padIcons) th += 26;
            // the text boxes are real Windows controls and would cover a tip drawn under them, so the tip goes
            // where none of them is (below or above the button, centered or lined up with either edge)
            var boxes = new List<RectangleF>();
            foreach (var tb in AllBoxes) if (tb.Visible) { var bb = tb.Bounds; boxes.Add(new RectangleF((bb.X / rf - offX) / scale - 4, (bb.Y / rf - offY) / scale - 4, bb.Width / rf / scale + 8, bb.Height / rf / scale + 8)); }
            RectangleF r = RectangleF.Empty;
            foreach (var below in new[] { true, false })
                foreach (var xa in new[] { b.X + b.Width / 2 - tw / 2, b.Right - tw, b.X })
                {
                    float x = Math.Max(ModalR.X + 8, Math.Min(xa, ModalR.Right - 8 - tw));
                    float y = below ? b.Bottom + 8 : b.Y - 8 - th;
                    var c = new RectangleF(x, y, tw, th);
                    if (c.Y < ModalR.Y + 6 || c.Bottom > ModalR.Bottom - 6) continue;
                    if (boxes.Any(bx => bx.IntersectsWith(c))) continue;
                    r = c; goto found;
                }
            {
                // nowhere free beside it: along the bottom of the panel instead, one wide line
                float wide = Math.Min(560, ModalR.Width - 60);
                float h2 = Draw.MixedHeight(fCaption2, tip, wide - pad * 2, 200f) + pad * 2 - 2;
                r = new RectangleF(ModalR.X + 24, ModalR.Bottom - 20 - h2, wide, h2);
                using (var p = Draw.RR(r, 10))
                {
                    using (var sb = new SolidBrush(C.A(Color.FromArgb(250, 18, 12, 38), a))) g.FillPath(sb, p);
                    using (var pen = new Pen(C.A(C.Yellow, 0.6f * a), 1.2f)) g.DrawPath(pen, p);
                }
                Draw.MixedBlock(g, fCaption2, tip, C.A(C.Text, a), r.X + pad, r.Y + pad - 1, wide - pad * 2, 200f);
                return;
            }
        found:
            using (var p = Draw.RR(r, 10))
            {
                using (var sb = new SolidBrush(C.A(Color.FromArgb(240, 18, 12, 38), a))) g.FillPath(sb, p);
                using (var pen = new Pen(C.A(C.Yellow, 0.6f * a), 1.2f)) g.DrawPath(pen, p);
            }
            Draw.MixedBlock(g, fCaption2, tip, C.A(C.Text, a), r.X + pad, r.Y + pad - 1, tw - pad * 2, 200f);
            if (padIcons)
            {
                string[] marks = { "A", "B", "X", "Y" }; float d = 20;
                for (int k = 0; k < 4; k++) DrawPadMark(g, marks[k], new RectangleF(r.X + pad + k * (d + 6), r.Bottom - pad - d + 1, d, d), a, overBtn == "g:pad:2");
            }
        }

        void DrawGear(Gfx g, float a)
        {
            var r = Draw.Grow(GearR, 1 + 0.08f * gearHover);
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(r);
                using (var b = new SolidBrush(C.A(C.Yellow, (0.08f + 0.14f * gearHover) * a))) g.FillPath(b, p);
                using (var pen = new Pen(C.A(C.Yellow, (0.45f + 0.5f * gearHover) * a), 1.5f)) g.DrawPath(pen, p);
            }
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(GearAngle);
            using (var b = new SolidBrush(C.A(C.Yellow, a)))
            {
                using (var teeth = new GraphicsPath())
                {
                    for (int i = 0; i < 8; i++)
                    {
                        var m = new Matrix(); m.Rotate(i * 45);
                        var tp = new GraphicsPath(); tp.AddRectangle(new RectangleF(-2.3f, -10.5f, 4.6f, 5));
                        tp.Transform(m); teeth.AddPath(tp, false);
                    }
                    g.FillPath(b, teeth);
                }
                using (var body = new GraphicsPath(FillMode.Alternate))
                {
                    body.AddEllipse(-7f, -7f, 14f, 14f);
                    body.AddEllipse(-3f, -3f, 6f, 6f);
                    g.FillPath(b, body);
                }
            }
            g.Restore(state);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            loopDead = true; StopLoop();
            music.Close();
            base.OnFormClosed(e);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            // any error is written to data\crash.log; the launcher keeps going instead of closing
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Paths.Log(e.Exception, "ui");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Paths.Log(e.ExceptionObject as Exception ?? new Exception("unknown"), "fatal");

            Native.TryDpiAware();
            // Windows Forms keeps its drawing buffer only up to 225 x 96 pixels and makes a new one every frame
            // above that; at full screen that is megabytes per frame. Let it keep one as big as any screen.
            try
            {
                int mw = 0, mh = 0;
                foreach (var sc in Screen.AllScreens) { mw = Math.Max(mw, sc.Bounds.Width); mh = Math.Max(mh, sc.Bounds.Height); }
                BufferedGraphicsManager.Current.MaximumBuffer = new Size(Math.Max(mw, 1920) + 1, Math.Max(mh, 1080) + 1);
            }
            catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Paths.Migrate();

            Paths.Trace("start");
            GpuWarm.Start();
            // the first time a font is looked up by name, Windows' drawing library lists every installed font
            // (about a third of a second with many fonts). Done now on its own thread, while the launcher gets ready.
            try { new System.Threading.Thread(() => { var sw = Stopwatch.StartNew(); try { using (var f = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel)) { } } catch { } Paths.Trace("fonts listed early in " + sw.ElapsedMilliseconds + " ms"); }) { IsBackground = true, Name = "font warm" }.Start(); } catch { }
            // the game pictures are read from disk while the splash is on screen, so the first tiles do not wait for them
            try
            {
                var pre = new System.Threading.Thread(() =>
                {
                    var sw0 = Stopwatch.StartNew(); int n0 = 0;
                    try
                    {
                        foreach (var dir in new[] { Paths.GameArt, MegapickerArt.ArtDir })
                        {
                            if (!Directory.Exists(dir)) continue;
                            foreach (var f in Directory.GetFiles(dir))
                            {
                                string ext = Path.GetExtension(f).ToLowerInvariant();
                                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp") { Launcher.LoadArtSource(f); n0++; }
                            }
                        }
                    }
                    catch { }
                    Paths.Trace("pictures read early: " + n0 + " in " + sw0.ElapsedMilliseconds + " ms");
                }) { IsBackground = true, Name = "early pictures" };
                pre.Start();
            }
            catch { }
            // the splash plays on its own thread while the launcher loads behind it, so the launcher is ready
            // (loaded, its first frames drawn) the moment the splash ends: no gap with only the desktop showing
            bool skipIntro = false;
            try { skipIntro = Prefs.Load().SkipSplash; } catch { }
            if (Environment.GetEnvironmentVariable("JBPL_NO_SPLASH") != "1" && !skipIntro)
            {
                Launcher.SplashGate = new System.Threading.ManualResetEvent(false);
                var st = new System.Threading.Thread(() =>
                {
                    try { using (var s = new Splash()) Application.Run(s); Paths.Trace("splash done"); }
                    catch (Exception ex) { Paths.Log(ex, "splash"); Paths.Trace("splash failed: " + ex.Message); } // a splash problem never stops the launcher
                    finally { Launcher.SplashGate.Set(); }
                }) { IsBackground = true, Name = "splash" };
                st.SetApartmentState(System.Threading.ApartmentState.STA);
                st.Start();
            }
            try
            {
                Paths.Trace("creating launcher");
                var launcher = new Launcher();
                Paths.Trace("launcher created");
                Application.Run(launcher);
                Paths.Trace("launcher closed normally");
            }
            catch (Exception ex)
            {
                Paths.Log(ex, "launcher");
                Paths.Trace("launcher failed: " + ex.Message);
                MessageBox.Show("The launcher ran into a problem and has to close.\n\nDetails were saved to:\n" + Paths.CrashLog,
                    "Jackbox Party Pack Launcher", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
