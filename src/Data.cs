// The data the launcher works with: games and packs, what is known about them, settings and saved state.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace JackboxPartyLauncher
{
    // =====================================================================
    // Data
    // =====================================================================
    // what players changed about one game (anything left empty keeps the original)
    [DataContract]
    class GameEdit
    {
        [DataMember] public string Name, Desc;
        [DataMember] public string[] Tags;
        [DataMember] public int PMin, PMax, Minutes; // 0: unchanged
        [DataMember] public string Launch; // the game's file inside its pack, chosen by hand (games\<folder>\<file>.swf); null: found by the scan
    }

    class Game
    {
        public string Name, Desc, Norm, Genre, LaunchPath, Folder;
        public string Find;                       // what search matches: its own key, plus a new name if players renamed it
        public string OrigName, OrigDesc; public string[] OrigTags; public int OrigPMin, OrigPMax, OrigMinutes; // before any of their edits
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

        // a game from the downloaded game list (GameList.cs): known like the built-in ones from now on
        public static void AddInfo(string norm, string genre, int min, int max, int minutes) { if (!info.ContainsKey(norm)) info[norm] = new object[] { genre ?? "", min, max, minutes }; }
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
                    sb.AppendLine("# Default categories include each game's genres plus Solo Play and Team Play.");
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
        // On top of that the launcher adds what it knows about players: how often players started the game here, and their hearts.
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
        // Pro Game Guides ranks single games; its plain "Quiplash", "Fibbage" and "Players Don't Know Jack" are read as the pack versions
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
        [DataMember] public bool Hidden;       // hidden from the grid (built-in packs, and packs or games players added)
    }
    [DataContract] class CatalogFile { [DataMember] public List<CustomPack> Packs; }
    [DataContract] class WinRecord { [DataMember] public long T; [DataMember] public string K; [DataMember] public List<string> R; } // who won (v1.3): when (UTC ticks), the game, each round's winners joined by commas
    [DataContract] class SavedQueue { [DataMember] public string Name; [DataMember] public List<string> Keys = new List<string>(); } // a queue kept by name (v1.3)
    [DataContract] class PlaySession { [DataMember] public string K; [DataMember] public long T; [DataMember] public int S; } // game key, start (UTC ticks), seconds
    // one file with everything the launcher keeps about players (not covers or music): Back up and Restore in Stats
    [DataContract] class BackupFile
    {
        [DataMember] public string Kind; [DataMember] public int Version; [DataMember] public string Made;
        [DataMember] public Prefs Prefs; [DataMember] public List<CustomPack> Packs; [DataMember] public string Categories;
    }

    // Reads a pack's info from the public Steam store data feed
    static class SteamInfo
    {
        // the results of Steam's store search, in Steam's own order (most relevant first). Each result has exactly one
        // "id" and one "name", but not always in the same order inside it, so the two lists are read apart and paired
        public static List<KeyValuePair<string, string>> SearchResults(string json)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrEmpty(json)) return l;
            var ids = System.Text.RegularExpressions.Regex.Matches(json, "\"id\":(\\d+)");
            var names = System.Text.RegularExpressions.Regex.Matches(json, "\"name\":\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (ids.Count != names.Count) return l;
            for (int i = 0; i < ids.Count; i++)
            {
                string nm; try { nm = System.Text.RegularExpressions.Regex.Unescape(names[i].Groups[1].Value); } catch { nm = names[i].Groups[1].Value; }
                l.Add(new KeyValuePair<string, string>(ids[i].Groups[1].Value, nm));
            }
            return l;
        }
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

        // the exes in a game folder, looking one level down too when there are none (some packs keep the game in a
        // "game" subfolder), without installers, crash reporters and other helpers. Shared by FindExeSure and FindExe
        static readonly string[] NotTheGame = { "crashpad", "unins", "setup", "redist", "vc_", "dxsetup", "launcher", "dotnet", "ue4prereq" };
        static List<string> ExeCandidates(string folder)
        {
            Func<string, bool> ok = f => { var n = Path.GetFileName(f).ToLowerInvariant(); return !NotTheGame.Any(k => n.Contains(k)); };
            var files = Directory.GetFiles(folder, "*.exe").Where(ok).ToList();
            if (files.Count == 0)
                foreach (var d in Directory.GetDirectories(folder))
                    try { files.AddRange(Directory.GetFiles(d, "*.exe").Where(ok)); } catch { }
            return files;
        }
        static List<string> JackboxNamed(List<string> files) { return files.Where(f => Path.GetFileName(f).ToLowerInvariant().Contains("jackbox")).ToList(); }

        // the game exe when it is clear which one it is, otherwise null (several or none)
        public static string FindExeSure(string folder)
        {
            try
            {
                var files = ExeCandidates(folder);
                var jb = JackboxNamed(files);
                if (jb.Count == 1) return jb[0];
                if (jb.Count == 0 && files.Count == 1) return files[0];
                return null;
            }
            catch { return null; }
        }

        // the most likely game exe: one with "jackbox" in its name if there is any, the biggest of them
        public static string FindExe(string folder)
        {
            try
            {
                var files = ExeCandidates(folder);
                if (files.Count == 0) return null;
                var jb = JackboxNamed(files);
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
    // ---- the games' own settings (Family Friendly, Extended Timers, Subtitles...). Each pack keeps them in
    // %LOCALAPPDATA%\Jackbox Games\<pack name>\UserData.sav: a JSON object whose values are themselves JSON, stored as
    // text. Two layouts are known: older packs keep "SETTINGS_MANAGER_KEY" with one set per game, named after the game
    // ("quiplash3ExtendedTimers"); newer ones keep "SETTINGS", one set for the whole pack ("ExtendedTimers").
    // A setting only appears in the file once it was changed in the game, so only those are shown.
    // Only true/false settings are changed here, the rest of the file is left exactly as it was, and a copy of the
    // file is kept before every change.
    static class GameSettings
    {
        public sealed class Group { public string Key, Prefix, Title; public List<KeyValuePair<string, bool>> Items = new List<KeyValuePair<string, bool>>(); }
        // the settings shown, in this order, with their names as players see them
        public static readonly string[][] Known = {
            new[] { "FamilyFriendly", "Family friendly" }, new[] { "ExtendedTimers", "Extended timers" }, new[] { "Subtitles", "Subtitles" },
            new[] { "SkipTutorial", "Skip tutorial" }, new[] { "FilterUSCentricContent", "Filter US-centric content" }, new[] { "AudienceOn", "Audience" },
            new[] { "HideRoomCode", "Hide room code" }, new[] { "MotionSensitivity", "Motion sensitivity" }, new[] { "PostGameSharing", "Post-game sharing" } };
        public static string FileFor(string packName)
        {
            try
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(packName)) return null;
                string f = Path.Combine(root, "Jackbox Games", packName, "UserData.sav");
                return File.Exists(f) ? f : null;
            }
            catch { return null; }
        }
        // the value text of a top-level key: where it starts and ends in the file (the quotes not included), or -1
        static int Find(string raw, string key, out int end)
        {
            end = -1;
            string tag = "\"" + key + "\" : \"";
            int st = raw.IndexOf(tag, StringComparison.Ordinal); if (st < 0) return -1;
            st += tag.Length;
            for (int i = st; i < raw.Length; i++) { if (raw[i] == '\\') { i++; continue; } if (raw[i] == '"') { end = i; return st; } }
            return -1;
        }
        static string Unesc(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n) { case 'n': sb.Append('\n'); break; case 't': sb.Append('\t'); break; case 'r': sb.Append('\r'); break; case '"': sb.Append('"'); break; case '\\': sb.Append('\\'); break; case '/': sb.Append('/'); break; default: return null; } // anything else: not a file we understand
            }
            return sb.ToString();
        }
        static string Esc(string s) { return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t"); }
        // the inner set: one "Name" : value per line, as the games write it. Null when it does not look like that
        static List<KeyValuePair<string, string>> ParseSet(string inner)
        {
            if (inner == null) return null;
            var t = inner.Trim();
            if (t == "{}") return new List<KeyValuePair<string, string>>();
            if (!inner.StartsWith("{\n\t") || !inner.EndsWith("\n}")) return null;
            var l = new List<KeyValuePair<string, string>>();
            foreach (var line in inner.Substring(3, inner.Length - 5).Split(new[] { ",\n\t" }, StringSplitOptions.None))
            {
                var m = System.Text.RegularExpressions.Regex.Match(line, "^\"([^\"]+)\" : (true|false|-?[0-9.]+|\"[^\"]*\")$");
                if (!m.Success) return null;
                l.Add(new KeyValuePair<string, string>(m.Groups[1].Value, m.Groups[2].Value));
            }
            return l;
        }
        static string WriteSet(List<KeyValuePair<string, string>> l)
        {
            if (l.Count == 0) return "{}";
            return "{\n\t" + string.Join(",\n\t", l.Select(kv => "\"" + kv.Key + "\" : " + kv.Value)) + "\n}";
        }
        // what the file holds, as groups to show; empty when the pack has no settings saved yet; null when unreadable
        public static List<Group> Read(string file, Func<string, string> titleFor)
        {
            try
            {
                string raw = File.ReadAllText(file);
                var groups = new List<Group>();
                foreach (var key in new[] { "SETTINGS", "SETTINGS_MANAGER_KEY" })
                {
                    int end, st = Find(raw, key, out end); if (st < 0) continue;
                    var set = ParseSet(Unesc(raw.Substring(st, end - st)));
                    if (set == null) return null;
                    var vals = set.ToDictionary(kv => kv.Key, kv => kv.Value);
                    var prefixes = new List<string>();
                    if (key == "SETTINGS") prefixes.Add("");
                    else foreach (var kv in set) foreach (var k in Known) if (kv.Key.Length > k[0].Length && kv.Key.EndsWith(k[0], StringComparison.Ordinal)) { string p = kv.Key.Substring(0, kv.Key.Length - k[0].Length); if (!prefixes.Contains(p)) prefixes.Add(p); }
                    foreach (var p in prefixes)
                    {
                        var gp = new Group { Key = key, Prefix = p, Title = p.Length == 0 ? null : titleFor(p) };
                        foreach (var k in Known)
                        {
                            string v;
                            if (!vals.TryGetValue(p + k[0], out v)) continue; // only what the game itself wrote: names it never used are not guessed
                            if (v != "true" && v != "false") continue;
                            gp.Items.Add(new KeyValuePair<string, bool>(k[0], v == "true"));
                        }
                        if (gp.Items.Count > 0) groups.Add(gp);
                    }
                }
                return groups;
            }
            catch (Exception ex) { Paths.Log(ex, "game settings read"); return null; }
        }
        // one setting changed: a copy of the file first, then the file written again with only that value different
        public static string Set(string file, string packName, string key, string name, bool on)
        {
            try
            {
                string raw = File.ReadAllText(file);
                int end, st = Find(raw, key, out end); if (st < 0) return "This setting is not in the game's file.";
                string esc = raw.Substring(st, end - st), inner = Unesc(esc);
                var set = ParseSet(inner);
                if (set == null || WriteSet(set) != inner || Esc(inner) != esc) return "The game's file looks different than expected, so it was left alone."; // only a file it can write back exactly
                int i = set.FindIndex(kv => kv.Key == name);
                if (i < 0) return "This setting is not in the game's file.";
                set[i] = new KeyValuePair<string, string>(name, on ? "true" : "false");
                string bdir = Path.Combine(Paths.Data, "game-settings-backups", packName);
                Directory.CreateDirectory(bdir);
                File.Copy(file, Path.Combine(bdir, "UserData " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff") + ".sav"), true);
                foreach (var old in new DirectoryInfo(bdir).GetFiles("*.sav").OrderByDescending(f => f.LastWriteTimeUtc).Skip(20)) try { old.Delete(); } catch { } // the last 20 are kept
                string outRaw = raw.Substring(0, st) + Esc(WriteSet(set)) + raw.Substring(end);
                string tmp = file + ".boxguy-tmp";
                File.WriteAllText(tmp, outRaw, new UTF8Encoding(false));
                File.Copy(tmp, file, true); File.Delete(tmp);
                return null;
            }
            catch (Exception ex) { Paths.Log(ex, "game settings write"); return "Could not save it: " + ex.Message; }
        }
    }

    static class Paths
    {
        // the launcher's folder: where its exe sits. The exe people run is the starter (v1.3), which keeps the .NET 10
        // launcher in data\app and tells it the real folder; started from data\app by hand, it finds it too.
        public static readonly string Base = FindBase();
        static string FindBase()
        {
            string b = null;
            try { b = Environment.GetEnvironmentVariable("BOXGUY_HOME"); } catch { }
            if (string.IsNullOrEmpty(b) || !Directory.Exists(b))
            {
                b = AppDomain.CurrentDomain.BaseDirectory;
                var t = b.TrimEnd('\\', '/');
                if (t.EndsWith(Path.DirectorySeparatorChar + "data" + Path.DirectorySeparatorChar + "app", StringComparison.OrdinalIgnoreCase)) b = Path.GetDirectoryName(Path.GetDirectoryName(t));
            }
            return b.EndsWith(Path.DirectorySeparatorChar.ToString()) ? b : b + Path.DirectorySeparatorChar;
        }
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
        static bool traceStarted; static readonly object traceLock = new object();
        public static void Trace(string step)
        {
            lock (traceLock) try // threads can write at the same time (downloads run side by side)
            {
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + step + "\r\n";
                if (!traceStarted) { traceStarted = true; File.WriteAllText(Path.Combine(Data, "startup.log"), "Boxguy Launcher " + Assembly.GetExecutingAssembly().GetName().Version + " (.NET " + Environment.Version + "), " + Environment.OSVersion + ", " + (Environment.Is64BitProcess ? "64-bit" : "32-bit") + "\r\n" + line); }
                else File.AppendAllText(Path.Combine(Data, "startup.log"), line);
            }
            catch { }
        }

        static int logged;
        public static void Log(Exception ex, string where)
        {
            lock (traceLock) try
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
        [DataMember] public int Theme; // C.Themes: 0 Party (the original purple)
        [DataMember] public string ThemeName;
        [DataMember] public int StatsRange = -1; // play time chart: 0 days, 1 weeks, 2 months; -1 picked by how much there is // the same theme by name: the index can change when themes are added or moved
        [DataMember] public int TextSize; // 0 normal, 1 big, 2 chonky, 3 tiny: how far the whole launcher is zoomed (see ZoomK)
        [DataMember] public bool TourDone; // the first-start tour of the main screen was finished or skipped
        [DataMember] public bool WelcomeDone; [DataMember] public string SeenVersion; [IgnoreDataMember] public bool Fresh; // first run: no settings file yet
        [DataMember] public bool Discord = true; // show the launcher and the game being played on the player's Discord profile (v1.3, on unless turned off)
        [DataMember] public bool DiscordChosen; // the player turned Show on Discord on or off themselves; until then it is on
        [DataMember] public int TvMode; // controller layout (v1.3): 0 automatic when a controller is used, 1 always, 2 never
        [DataMember] public bool PhoneRemote; // the phone remote page stays open while the launcher runs (v1.3)
        [DataMember] public List<WinRecord> Wins = new List<WinRecord>();
        [DataMember] public List<SavedQueue> SavedQueues = new List<SavedQueue>(); // queues saved by name, loaded back in one click
        [DataMember] public List<string> Queue = new List<string>(); // game night queue: games lined up to play next, in order
        [DataMember] public bool NoUpdateCheck; // "A new version is out": checked on GitHub each time the launcher opens, unless turned off
        [DataMember] public long UpdateCheckedAt; [DataMember] public string UpdateSeen, UpdateUrl, UpdateExe, UpdateOffered, UpdateTitle, UpdateNotes; // UpdateTitle / UpdateNotes: the release's name and its first highlights; // UpdateExe: the release's exe to download; UpdateOffered: the version the update card last offered // when it last looked, the newest version it found, and its page
        [DataMember] public bool SkipLogo; // the Jackbox Games logo video is moved aside while a pack runs (try-out)
        [DataMember] public List<string> MovedIntros = new List<string>(); // videos moved aside right now (put back after the game, or on the next start)
        [DataMember] public bool NoCard;
        [DataMember] public int CardStrikes; // starts in a row that stopped while drawing on the graphics card (4 turn it off)
        [DataMember] public bool CardDefault11; // 1.1: hardware acceleration was turned back on once (test builds could leave it off) // draw on the processor (Ctrl+Shift+G, or after drawing on the graphics card crashed)
        [DataMember] public bool NoRecs; // the "Good for tonight" row on Games is on unless turned off in Settings
        public bool Recs { get { return !NoRecs; } set { NoRecs = !value; } }
        [DataMember] public bool SkipSplash; // open straight to the launcher, without the box guy's intro // never ask after a game
        [DataMember] public Dictionary<string, int> Votes = new Dictionary<string, int>(); // Loved it +1, Not for us -1 (after a game) // the one-time cleanup of the first scanner's mistakes has run // packs the scanner already added once (so a pack players remove stays removed)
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
        [DataMember] public bool HideMissing;  // packs players do not have are left out of the grid
        [DataMember] public bool FamilyFriendly; // the Naughty Pack and its games are left out
        [DataMember] public string GamesFolder; // where the pack folders are (empty: next to the launcher)
        [DataMember] public Dictionary<string, GameEdit> GameEdits = new Dictionary<string, GameEdit>(); // their changes to games
        [DataMember] public string MusicFile;   // the launcher's music (empty: data\music.mp3)
        [DataMember] public int GameCols; // tiles across in the games view (0 = automatic)
        [DataMember] public bool MusicOff;
        [DataMember] public bool MusicNoShuffle; // data\music plays in name order instead of shuffled (v1.3)

        public static Prefs Load()
        {
            try
            {
                if (File.Exists(Paths.PrefsFile))
                    using (var s = File.OpenRead(Paths.PrefsFile))
                    {
                        var p = (Prefs)Ser.ReadObject(s);
                        if (p != null)
                        {
                            p.StartSessions();
                            if (p.Favorites == null) p.Favorites = new List<string>();
                            if (p.Recent == null) p.Recent = new List<string>();
                            if (p.Categories == null) p.Categories = new List<string>();
                            if (p.NotifiedPacks == null) p.NotifiedPacks = new List<string>();
                            if (p.AutoSeen == null) p.AutoSeen = new List<string>();
                            p.Sort = Math.Max(0, Math.Min(3, p.Sort));
                            if (!p.SortDefaulted) { p.Sort = 2; p.SortDefaulted = true; } // Popular is the default now
                            if (!p.DiscordChosen) p.Discord = true; // on by default (a v1.2 settings file has no such setting)
                            p.Players = Math.Max(0, Math.Min(16, p.Players));
                            p.Filter = Math.Max(0, Math.Min(2, p.Filter));
                            return p;
                        }
                    }
            }
            catch (Exception ex) { Paths.Log(ex, "prefs load"); }
            var np = new Prefs { Fresh = !File.Exists(Paths.PrefsFile) }; np.StartSessions(); return np;
        }

        // The play history (every session, up to 3000) lives in its own file, data\sessions.json: it is most of the
        // data, and writing it with every small change made each save about 100 times slower. It is read on a
        // background thread at start (TakeSessions hands it over on the UI thread) and written only when it changed.
        static DataContractJsonSerializer ser, sessSer; // made once: building one is the slow part of the first save
        static DataContractJsonSerializer Ser { get { return ser ?? (ser = new DataContractJsonSerializer(typeof(Prefs))); } }
        static DataContractJsonSerializer SessSer { get { return sessSer ?? (sessSer = new DataContractJsonSerializer(typeof(List<PlaySession>))); } }
        static string SessionsFile { get { return Path.Combine(Paths.Data, "sessions.json"); } }
        [IgnoreDataMember] bool sessionsReady; [IgnoreDataMember] int savedCount = -1; [IgnoreDataMember] long savedLast = -1;
        [IgnoreDataMember] volatile List<PlaySession> loadedSessions;
        void StartSessions()
        {
            // sessions still inside prefs.json: from before 1.2, or added by 1.1 run again after 1.2 had moved the
            // history out (1.1 does not know the file). They are kept and joined with the file below, never lost
            if (Sessions == null) Sessions = new List<PlaySession>();
            if (SavedQueues == null) SavedQueues = new List<SavedQueue>();
            if (Wins == null) Wins = new List<WinRecord>();
            if (!File.Exists(SessionsFile)) { sessionsReady = true; return; }
            new System.Threading.Thread(() =>
            {
                List<PlaySession> l = null;
                try { using (var f = File.OpenRead(SessionsFile)) l = (List<PlaySession>)SessSer.ReadObject(f); } catch (Exception ex) { Paths.Log(ex, "sessions load"); }
                loadedSessions = l ?? new List<PlaySession>();
            }) { IsBackground = true, Name = "sessions load", Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
        }
        // on the UI thread, every frame until done: true the moment the history arrives (sessions from meanwhile are kept)
        public bool TakeSessions()
        {
            if (sessionsReady) return false;
            var l = loadedSessions; if (l == null) return false;
            int fromFile = l.Count; long fileLast = LastMark(l);
            var seen = new HashSet<string>(l.Select(x => x.K + "|" + x.T));
            l.AddRange(Sessions.Where(x => seen.Add(x.K + "|" + x.T))); // the ones from meanwhile (or from prefs.json), each once
            l.Sort((x, y) => x.T.CompareTo(y.T));
            Sessions = l; sessionsReady = true;
            savedCount = fromFile; savedLast = fileLast; // anything joined in gets written on the next save
            return true;
        }
        static long LastMark(List<PlaySession> l) { return l.Count == 0 ? 0 : l[l.Count - 1].T + l[l.Count - 1].S; }
        // written next to the old file, then swapped in, so a crash or power cut mid-save never leaves a broken file
        static void WriteSafely(string path, Action<Stream> write)
        {
            string tmp = path + ".tmp";
            using (var s = File.Create(tmp)) write(s);
            if (File.Exists(path)) { try { File.Replace(tmp, path, null); return; } catch { File.Delete(path); } }
            File.Move(tmp, path);
        }

        public void Save()
        {
            var sess = Sessions;
            try
            {
                Sessions = null; // kept out of prefs.json (see above)
                WriteSafely(Paths.PrefsFile, s => Ser.WriteObject(s, this));
            }
            catch (Exception ex) { Paths.Log(ex, "prefs save"); }
            finally { Sessions = sess; }
            try
            {
                if (sess == null) Sessions = sess = new List<PlaySession>();
                if (!sessionsReady && sess.Count == 0) return; // still loading: never write over the file with an empty list
                long last = LastMark(sess);
                if (sess.Count == savedCount && last == savedLast) return;
                WriteSafely(SessionsFile, s => SessSer.WriteObject(s, sess));
                savedCount = sess.Count; savedLast = last; sessionsReady = true;
            }
            catch (Exception ex) { Paths.Log(ex, "sessions save"); }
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
            var b = Builtin();
            if (GameList.Current == null) return b;
            var keys = new HashSet<string>(b.Select(x => x.BuiltinKey));
            return b.Concat(GameList.ExtraPacks(keys)).ToArray(); // packs from the downloaded game list (v1.3)
        }
        static Pack[] Builtin()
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
}
