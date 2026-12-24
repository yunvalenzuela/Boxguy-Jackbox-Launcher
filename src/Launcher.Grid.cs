// The grid: Good for tonight, filters, sorting and the tile layout.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JackboxPartyLauncher
{
    partial class Launcher
    {
        // ---- "Good for tonight": a few games picked for this session, first on the Games page.
        // Picked from installed games that fit the player count, skipping what was played in the last few sessions,
        // mostly by the players' ranking (and their own votes), favorites nudged up, with some chance mixed in so the
        // row is different each time the launcher opens (but stays the same while it is open). At most one per pack.
        // as many picks as fit in one row (a wide window gets more), so the row is never left half empty
        const int RecMax = 8; const string RecHead = "Good for tonight";
        int RecN { get { return Math.Max(1, Math.Min(RecMax, Cols)); } }
        int recBuiltFor, recRedo; // how many picks the row was made for, and how deep the passes that pick it again go (see UpdateFilter)
        readonly int recSeed = Environment.TickCount;
        double RecJitter(string key) { unchecked { int h = recSeed; foreach (char c in key) h = h * 31 + c; return new Random(h).NextDouble(); } }
        // played at least twice, but not in the last three weeks
        bool Forgotten(string key)
        {
            int n; long t;
            return prefs.Plays != null && prefs.Plays.TryGetValue(key, out n) && n >= 2 && prefs.LastPlayed != null && prefs.LastPlayed.TryGetValue(key, out t) && t < DateTime.UtcNow.AddDays(-21).Ticks;
        }
        void UpdateRecs()
        {
            var cands = new List<Item>(); var lately = new List<Item>();
            foreach (var it in items)
            {
                if (it.Rec || it.G == null || !it.P.Installed) continue;
                if (!Fits(it.G)) continue;
                if (prefs.FamilyFriendly && IsNaughty(it.P)) continue;
                int rr = RecentRank(it); if (rr >= 0 && rr < 6) { lately.Add(it); continue; } // played lately: let others have a turn
                cands.Add(it);
            }
            double maxPop = Math.Max(1, cands.Count > 0 ? cands.Max(c => PopScore(c)) : 1);
            // what players play the most (by time, from the play history) leans the row toward those categories
            var aff = TagAffinity();
            // v1.3: games the room played a few times but not for three weeks get a nudge back up (forgotten favorites)
            var ranked = cands.OrderByDescending(c => PopScore(c) / maxPop * 0.55 + (IsFav(c.FavKey) ? 0.25 : 0) + GameAffinity(aff, c.G) * 0.3 + RecJitter(c.FavKey) * 0.45 + (Forgotten(c.FavKey) ? 0.25 : 0)).ToList();
            var picks = new List<Item>(); var usedPacks = new HashSet<int>();
            var usedSeries = new HashSet<string>(); var catCount = new Dictionary<string, int>();
            Func<Item, string> cat = c => c.G.Tags.Length > 0 ? c.G.Tags[0] : "";
            Func<Item, int> catN = c => { int n; catCount.TryGetValue(cat(c), out n); return n; };
            Action<Item> take = c => { picks.Add(c); usedPacks.Add(c.PI); usedSeries.Add(Series(c.G.Name)); catCount[cat(c)] = catN(c) + 1; };
            // now and then (about two launches in three, once there is some history), one spot goes to a game
            // players have never played, so the row is not only their usual favorites
            Item fresh = null;
            if (aff.Count > 0 && RecJitter("fresh") < 0.67)
                fresh = ranked.FirstOrDefault(c => Played(c) == 0 && !IsFav(c.FavKey) && !recAvoid.Contains(c.FavKey) && !recAvoid.Contains("series:" + Series(c.G.Name)));
            recBuiltFor = RecN;
            int want = RecN - (fresh != null ? 1 : 0);
            if (fresh != null) { usedPacks.Add(fresh.PI); usedSeries.Add(Series(fresh.G.Name)); catCount[cat(fresh)] = 1; }
            // variety first, loosened step by step until the row is full: one game per series (one Fibbage, one
            // Quiplash), each category once before any repeats and at most twice, one game per pack, and not the games
            // shown right under the row (recAvoid, see UpdateFilter). Then the rest, and last the ones played lately.
            // The row is never left with gaps while there are games that fit.
            Func<Item, bool> avoid = c => recAvoid.Contains(c.FavKey) || recAvoid.Contains("series:" + Series(c.G.Name));
            var passes = new Func<Item, bool>[] {
                c => !avoid(c) && !usedSeries.Contains(Series(c.G.Name)) && catN(c) == 0 && !usedPacks.Contains(c.PI),
                c => !avoid(c) && !usedSeries.Contains(Series(c.G.Name)) && catN(c) == 0,
                c => !avoid(c) && !usedSeries.Contains(Series(c.G.Name)) && catN(c) < 2,
                c => !usedSeries.Contains(Series(c.G.Name)) && catN(c) < 2,
                c => !usedSeries.Contains(Series(c.G.Name)),
                c => true };
            foreach (var ok in passes)
                foreach (var c in ranked) { if (picks.Count >= want) break; if (c != fresh && !picks.Contains(c) && ok(c)) take(c); }
            foreach (var c in lately) { if (picks.Count >= want) break; take(c); }
            if (fresh != null) picks.Insert(Math.Min(picks.Count, 2 + (int)(RecJitter("freshspot") * 3)), fresh);
            // no two of the same category side by side, where the row allows it
            for (int i = 1; i < picks.Count; i++)
                if (cat(picks[i]) == cat(picks[i - 1]) && cat(picks[i]) != "")
                    for (int j = i + 1; j < picks.Count; j++)
                        if (cat(picks[j]) != cat(picks[i - 1])) { var tmp = picks[i]; picks[i] = picks[j]; picks[j] = tmp; break; }
            int k = 0;
            foreach (var it in items)
            {
                if (!it.Rec) continue;
                if (k < picks.Count) { var c = picks[k]; it.P = c.P; it.G = c.G; it.PI = c.PI; it.GI = c.GI; it.Key = c.Key; it.FavKey = c.FavKey; it.RecUsed = true; }
                else it.RecUsed = false;
                k++;
            }
        }

        int Played(Item it) { int n = 0; if (prefs.Plays != null) prefs.Plays.TryGetValue(it.FavKey, out n); return n; }

        // a game's series: the first word of its name, without "the" ("Fibbage 3" and "Fibbage XL" are both fibbage,
        // "Trivia Murder Party 2" is trivia, every "YOU DON'T KNOW JACK" is you), so Good for tonight shows one of each
        static string Series(string name)
        {
            foreach (var w in (name ?? "").ToLowerInvariant().Split(new[] { ' ', '-', ':', '.', ',', '!' }, StringSplitOptions.RemoveEmptyEntries))
                if (w != "the") return w;
            return name ?? "";
        }
        // the games shown first under Good for tonight (its first row), and their series, are not picked for the row above
        HashSet<string> recAvoid = new HashSet<string>();

        // how much of their play time went to each category, 0 to 1 (the most played one is 1); empty without history
        Dictionary<string, double> affCache; int affCount = -1;
        Dictionary<string, double> TagAffinity()
        {
            var sess = prefs.Sessions;
            int n = (sess != null ? sess.Count : 0) * 7919 + (prefs.Plays != null ? prefs.Plays.Values.Sum() : 0);
            if (affCache != null && n == affCount) return affCache;
            var byKey = new Dictionary<string, Game>();
            foreach (var p in packs) foreach (var gm in p.Games) byKey[FavKey(p, gm)] = gm;
            var t = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            Action<string, double> add = (key, w) => { Game gm; if (key == null || !byKey.TryGetValue(key, out gm) || gm.Tags.Length == 0) return; foreach (var tg in gm.Tags) { double v; t.TryGetValue(tg, out v); t[tg] = v + w / gm.Tags.Length; } };
            if (sess != null && sess.Count > 0) foreach (var se in sess) add(se.K, Math.Min(se.S, 3600) / 60.0 + 1); // minutes, a long session counts at most an hour
            else if (prefs.Plays != null) foreach (var kv in prefs.Plays) add(kv.Key, kv.Value * 15);
            double max = t.Count > 0 ? t.Values.Max() : 0;
            var res = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (max > 0) foreach (var kv in t) res[kv.Key] = kv.Value / max;
            affCache = res; affCount = n;
            return res;
        }
        static double GameAffinity(Dictionary<string, double> aff, Game g)
        {
            if (aff.Count == 0 || g.Tags.Length == 0) return 0;
            double best = 0; foreach (var tg in g.Tags) { double v; if (aff.TryGetValue(tg, out v) && v > best) best = v; }
            return best;
        }

        int RecentRank(Item it)
        {
            var rec = prefs.Recent;
            if (it.G != null) return rec.IndexOf(it.FavKey);
            string k = it.FavKey;
            for (int i = 0; i < rec.Count; i++) if (rec[i] == k || rec[i].StartsWith(k + "/")) return i;
            return -1;
        }

        // Packs view FAVORITES shows only packs players liked themselves (liking a game does not like its pack)
        bool PackHasFav(Item it) { return IsFav(it.FavKey); }

        bool catAll; // false: games with ANY picked category; true: games with ALL of them
        bool CatMatch(Game g)
        {
            if (catSel.Count == 0) return true;
            if (catAll) { foreach (var c in catSel) if (!g.HasTag(c)) return false; return true; }
            foreach (var c in catSel) if (g.HasTag(c)) return true;
            return false;
        }

        // the category a game is grouped under: its first one that players picked, otherwise its main one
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

        // Popular = the critics' lists, plus their own habits: every start here adds (up to 6 starts),
        // a heart adds more, and a game played in the last few sessions gets a small nudge
        int PopScore(Item it)
        {
            int score = GameInfo.Popularity(it.G.Norm);
            // what their room said after playing: the game's own votes, and half of the votes for its pack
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
            if (secs >= 60 && !string.IsNullOrEmpty(playingName) && !prefs.NoVotes) AskVote(playingKeys[0], playingName, secs / 60); // not after a game that was quit straight away
            if (prefs.PlaySeconds == null) prefs.PlaySeconds = new Dictionary<string, int>();
            foreach (var k in playingKeys) { int had; prefs.PlaySeconds.TryGetValue(k, out had); prefs.PlaySeconds[k] = had + secs; }
            if (prefs.Sessions == null) prefs.Sessions = new List<PlaySession>();
            prefs.Sessions.Add(new PlaySession { K = playingKeys[0], T = playStart.Ticks, S = secs });
            if (secs >= 60 && !string.IsNullOrEmpty(playingName)) OfferWinners(playingKeys[0], playingName);
            if (prefs.Sessions.Count > 3000) prefs.Sessions.RemoveRange(0, prefs.Sessions.Count - 3000);
            playingKeys = null;
            prefs.Save();
            OfferNext(); // something queued: offer it now that the game has closed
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
            if (prefs.Discord) try { presenceSig = null; var dg = g ?? (IsStandalone(p) && p.Games.Length > 0 ? p.Games[0] : null); DiscordPresence.Set(dg != null ? dg.Name : p.Name, dg == null ? "In the pack menu" : IsStandalone(p) ? "Jackbox Games" : ShortPack(p), DateTime.UtcNow); } catch { }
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
            if (layerSave != null) { InMain(UpdateFilter); return; } // asked from a card or Settings: laid out in the main view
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
            // the first row of the list below: anything in it is left out of Good for tonight (if the row can do without
            // it), so the same games do not show twice, one above the other. One more pass picks the row again
            if (recOn && recList.Count > 0 && recRedo < 2)
            {
                // the games in that row, and their series (no Quiplash 2 above a Quiplash 3)
                var below = new HashSet<string>(visible.Take(Math.Max(1, Cols)).SelectMany(i => new[] { items[i].FavKey, "series:" + Series(items[i].G.Name) }));
                if (recList.Any(ri => below.Contains(items[ri].FavKey) || below.Contains("series:" + Series(items[ri].G.Name))) && !below.SetEquals(recAvoid))
                {
                    recAvoid = below; recRedo++;
                    try { UpdateFilter(); } finally { recRedo--; }
                    return;
                }
            }
            if (recList.Count > 0 && visible.Count > 8)
            {
                // the picks go first, in a row of their own under their own heading
                if (groups.Count != visible.Count) groups = Enumerable.Repeat("All games", visible.Count).ToList();
                groups = Enumerable.Repeat(RecHead, recList.Count).Concat(groups).ToList();
                visible = recList.Concat(visible).ToList();
            }
            else foreach (int ri in recList) match[ri] = false;
            LayoutSlots(groups);
            // the picks were made for the column count of the layout before this one (on the first start often the
            // Packs view, or a filter showing a single tile: 1 column, so just 1 pick). Now that the columns for this
            // view are known, the row is picked again once for them. The picks are seeded per launch, so the same
            // games come back, only as many as fill the row
            if (recOn && RecN != recBuiltFor && recRedo < 2)
            {
                recRedo++;
                try { UpdateFilter(); } finally { recRedo--; }
                return;
            }
            if (focusTile >= 0 && (focusTile >= match.Length || !match[focusTile])) focusTile = visible.Count > 0 ? visible[0] : -1;
            scrollTarget = Math.Min(scrollTarget, MaxScroll());
        }

        // places every visible tile; with groups, each group starts a new row under its own heading
        void LayoutSlots(List<string> groups)
        {
            RebuildSlotIndex();
            // while players type a search the tiles keep their size (no jumping around); otherwise they fit what is showing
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
                // a short list (like the packs) spreads its rows out a little instead of leaving big bands above and below,
                // but only a little: rows far apart read as separate lists. The rest is shared above and below the grid
                if (query.Length == 0 && content < avail && rows > 1)
                {
                    float extra = Math.Min(12, (avail - content) / (rows + 1));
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
                    if (start > 0) y += 4;
                    groupHeads.Add(new KeyValuePair<string, float>(groups[start], y));
                    groupCounts.Add(groups[start] == RecHead ? (players > 0 ? "PICKED FOR " + players + (players == 1 ? " PLAYER" : " PLAYERS") : "NEW PICKS EVERY TIME YOU OPEN THE LAUNCHER")
                                    : (end - start) == 1 ? "1 GAME" : (end - start) + " GAMES");
                    y += 30;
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
                y += ((end - start + Cols - 1) / Cols) * pitch;
                start = end;
            }
            contentBottom = y;
        }

        static bool IsStandalone(Pack p) { return p != null && p.Games.Length == 1; }
        int[] slotOf;
        void RebuildSlotIndex()
        {
            int n = items != null ? items.Length : 0;
            if (slotOf == null || slotOf.Length != n) slotOf = new int[n];
            for (int i = 0; i < n; i++) slotOf[i] = -1;
            for (int s = 0; s < visible.Count; s++) { int idx = visible[s]; if (idx >= 0 && idx < n) slotOf[idx] = s; }
        }
        // on battery power (a laptop unplugged)? Asked of Windows every few seconds, not every frame
        bool onBattery; double batteryAt = -1e9;
        bool OnBattery(double now)
        {
            if (now - batteryAt > 5000) { batteryAt = now; try { onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; } catch { onBattery = false; } }
            return onBattery;
        }
        int SlotOf(int i) { return slotOf != null && i >= 0 && i < slotOf.Length ? slotOf[i] : visible.IndexOf(i); }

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
            float step = dt / 0.23f; // page in and out
            if (prefs.LessMotion) t = tTarget; // no motion: pages switch at once
            else if (t < tTarget) t = Math.Min(tTarget, t + step); else if (t > tTarget) t = Math.Max(tTarget, t - step);
            if (t != tTarget) moving = true;

            float k = Rate(dt, 14f), km = Rate(dt, 11f);
            Ease(ref curW, tgtW, km, 0.05f);
            scrollTarget = Math.Max(0, Math.Min(MaxScroll(), scrollTarget));
            Ease(ref scroll, scrollTarget, Rate(dt, 9.5f), 0.05f);
            bool wasSettingsMoving = Math.Abs((settingsOpen ? 1f : 0f) - settingsAnim) > 0.001f;
            if (packSlide != 0) { Ease(ref packSlide, 0f, Rate(dt, 14f), 0.002f); }
            Ease(ref settingsAnim, settingsOpen ? 1f : 0f, Rate(dt, settingsOpen ? 12f : 9.5f), 0.001f);
            float setLow = card != null ? 0.004f : 0.04f, setHigh = card != null ? 0.996f : 0.985f;
            if (!settingsOpen && settingsAnim < setLow) settingsAnim = 0f; else if (settingsOpen && settingsAnim > setHigh) settingsAnim = 1f; // smooth complete fade on GPU; trim tail on CPU
            // the whole window is redrawn for as long as Settings is still sliding away, and once more when it is gone:
            // the closing slide outlasted the short full redraw and left a strip of the panel's top on the main screen
            if (wasSettingsMoving && !settingsOpen) FullFor(150);
            if (wasSettingsMoving && !settingsOpen && settingsAnim == 0f) { DropSnapshot(); FullFor(250); Invalidate(); }
            gearSpin += dt * (40f + 260f * gearHover);
            { bool m0 = moving; moving = false; Ease(ref gearHover, overGear ? 1f : 0f, HoverK(k), 0.003f); moving = m0; }
            bool settingsMoving = false;
            if (btnKeys == null || btnKeys.Length != btnHover.Count) btnKeys = btnHover.Keys.ToArray(); // copied only when buttons are added, not every frame
            foreach (var key in btnKeys)
            {
                float v = btnHover[key], target = key == overBtn ? 1f : 0f;
                if (Math.Abs(target - v) > 0.003f) { settingsMoving = true; btnHover[key] = v + (target - v) * k; } else if (v != target) btnHover[key] = target;
            }
            if (UpdateThemeStage(dt)) settingsMoving = true;
            UpdateSettingsControls();
            if (OverlayUp && hoverTile >= 0) { hoverTile = -1; infoItem = -1; infoPending = -1; Cursor = Cursors.Default; }
            if (!settingsOpen && !helpOpen && !OverlayUp && tTarget < 0.5f && !closing && !spinning && !padNav && !catOpen && !oskOpen && !quitAsk) // with a controller in use, or a menu open, tiles ignore the mouse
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
            // the hand-drawn highlight redraws itself about eight times a second (Draw.Hug): ask for those frames
            if (C.Cur.Corner == 3)
            {
                int bt = Environment.TickCount / 125;
                if (bt != boilTick)
                {
                    boilTick = bt;
                    if (hoverTile >= 0 && hoverTile < items.Length) DirtyTile(hoverTile);
                    if (focusTile >= 0 && focusTile < items.Length) DirtyTile(focusTile);
                    if (uiFocus != null || Detail) FullFor(140);
                    if (settingsOpen) settingsDirty = true;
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
                int want = t < 0.01f && !spinning && !catOpen && !dragThumb && settingsAnim <= 0f && !oskOpen && !OverlayUp && SinceShown > 1100 && IntroP(Math.Max(0, hoverTile)) >= 1f
                    ? (padNav ? (uiFocus == null ? focusTile : -1) : hoverTile) : -1;
                if (want != infoPending) { infoPending = want; infoSince = now; }
                // with a controller it waits until players rest on a tile, so it does not pop up on every move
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
            { bool m0 = moving; moving = false; Ease(ref sfxHover, overSfx ? 1f : 0f, HoverK(k), 0.003f); Ease(ref pollHover, overPoll ? 1f : 0f, HoverK(k), 0.003f); moving = m0; }
            PollTick(now, dt); PackSpinTick(now);
            if (saveDue > 0 && now >= saveDue) { saveDue = 0; prefs.Save(); }
            if (prefs.TakeSessions()) { settingsDirty = true; Paths.Trace("play history loaded: " + prefs.Sessions.Count + " sessions"); }
            Ease(ref packSurpriseHover, overPackSurprise ? 1f : 0f, k, 0.003f);
            if (!welcomeChecked && SinceShown > 1300 && !closing) { welcomeChecked = true; MaybeWelcome(); }
            if (!updateStarted && SinceShown > 4000) { updateStarted = true; CheckForUpdate(); } // after the launcher has settled, so it never slows the start
            Ease(ref catAnim, catOpen ? 1f : 0f, Rate(dt, 18f), 0.002f);
            if (catOpen || catAnim > 0) FullFor(60);
            { bool m0 = moving; moving = false; Ease(ref thumbHover, dragThumb || overThumb ? 1f : 0f, k, 0.003f); if (moving) dirtyScrollbar = true; moving = m0; }
            {
                bool m0 = moving; moving = false;
                foreach (var key in ToolKeys)
                {
                    float v; toolHover.TryGetValue(key, out v);
                    float tv = key == overTool || key == uiFocus ? 1f : 0f;
                    if (v != tv) { Ease(ref v, tv, k, 0.003f); toolHover[key] = v; }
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
            UpdateHeroWall(dt, now);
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
                float sig = gearHover + sfxHover * 2 + musicHover * 4 + closeHover * 8 + minHover * 16 + fullHover * 32 + searchHover * 64 + pollHover * 128;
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
            // (drawn by the processor only: on the graphics card the panel fades by being drawn as it is, so this picture,
            // slow to make at full screen sizes, is never needed there and never holds up the animations behind)
            if (settingsOpen && settingsAnim >= 1f && panelSnapStale && now - panelQuietSince > 350 && !IsDisposed && card == null) { MakePanelSnap(); panelSnapStale = false; }
            bool guyCalm = (guyPerch <= 0.001f && guyJump < 0) || (guyPerch >= 0.999f && hopStart < 0 && trick == null);
            bool prewarmCalm = guyCalm && SinceShown > 1100 && appear >= 1f && !spinning && !dragThumb && !settingsMoving && !wasSettingsMoving && !settingsDirty
                               && Math.Abs(scroll - scrollTarget) < 0.5f && (t <= 0f || t >= 1f) && (settingsAnim <= 0f || settingsAnim >= 1f)
                               && (settingsOpen || !moving);
            PrewarmThemesTick(now, prewarmCalm);
            settingsDirty = false;
            // after anything players do (click, key, controller, scroll, filter) and while tiles play their
            // entrance, the whole window is redrawn; partial redraws are only for idle time and hovering
            bool introRunning = now - introBase < Math.Min(items.Length, 21) * introStep + 520;
            // the grid moved without an animation (dragging the scrollbar sets the scroll directly):
            // the whole grid has to be redrawn, not only the little confetti spots
            if (scroll != lastPaintScroll) { lastPaintScroll = scroll; FullFor(150); }
            bool partial = !busy && !forceFull && now >= fullUntil && !introRunning;
            forceFull = false;
            // On Direct2D (GPU) while active and not in Fewer animations, run every frame at native monitor refresh rate
            // (including live background animations behind Settings — bulbs, twinkles, confetti, gear, tags never freeze).
            if (card != null && !lite)
            {
                bool bgWin = Form.ActiveForm != this;
                if (!bgWin)
                {
                    // in front: the monitor's full refresh rate, so the bulbs and confetti stay smooth. Only on battery or
                    // with Fewer animations on does it drop to about 30 frames a second once just the decoration moves
                    // (nothing touched for 1.5 s), to spare a laptop's battery and fan. (Behind other windows it is slower anyway.)
                    bool calmNow = (OnBattery(now) || prefs.LessMotion) && partial && dirtyRects.Count == 0 && !headerChanged && !HeaderHoverMoving && !tileLookChanged && !dirtyToolbar
                                   && !dirtyScrollbar && !dirtyToast && !moving && !settingsMoving && guyCalm && now - lastBusyAt > 1500;
                    if (calmNow)
                    {
                        idleCalm = true;
                        if (now - lastIdlePaint < 33) return;
                        ClearDirty(); lastIdlePaint = now; Invalidate(); return;
                    }
                    idleCalm = false;
                    if (!partial || moving || settingsMoving || !guyCalm) lastBusyAt = now;
                    ClearDirty();
                    lastIdlePaint = now;
                    Invalidate();
                    return;
                }
                if (partial)
                {
                    bool decoOnly = dirtyRects.Count == 0 && !headerChanged && !HeaderHoverMoving && !tileLookChanged && !dirtyToolbar && !dirtyScrollbar
                                    && !dirtyToast && uiFocus == null && !(Detail && descRow >= 0) && !(Detail && detailFocus != null) && !settingsOpen && !helpOpen && !quitAsk && !voteAsk;
                    idleCalm = decoOnly && now - lastBusyAt > 600 && guyJump < 0;
                    if (decoOnly && now - lastIdlePaint < 33) return;
                }
                else { idleCalm = false; lastBusyAt = now; }
                ClearDirty();
                lastIdlePaint = now;
                Invalidate();
                return;
            }
            if (!partial)
            {
                idleCalm = false; lastBusyAt = now;
                ClearDirty();
                if (lite && !busy && !HeaderHoverMoving && !tileLookChanged && now - lastIdlePaint < 33) return;
                lastIdlePaint = now;
                Invalidate();
                return;
            }
            // CPU fallback (GDI+) or Fewer animations: only redraw dirty regions and pace idle decoration gently.
            if (lite && !HeaderHoverMoving && !headerChanged && !tileLookChanged && now - lastIdlePaint < 33) { idleCalm = now - lastBusyAt > 600; return; } // keep the dirty spots for the next frame, so nothing gets stuck
            {
                bool decoOnly = dirtyRects.Count == 0 && !headerChanged && !HeaderHoverMoving && !tileLookChanged && !dirtyToolbar && !dirtyScrollbar
                                && !dirtyToast && uiFocus == null && !(Detail && descRow >= 0) && !(Detail && detailFocus != null) && !settingsOpen && !helpOpen && !quitAsk && !voteAsk;
                bool bgWin = Form.ActiveForm != this;
                if (!decoOnly) { lastBusyAt = now; idleCalm = false; }
                else idleCalm = (lite || bgWin) && now - lastBusyAt > 600 && guyJump < 0;
                double gap = bgWin ? 66 : 33;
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
                if (Detail && detailFocus != null) { Dirty(new RectangleF(-EX, HeaderH, PkL + PkLeftW + 26 + EX, H - HeaderH)); Dirty(Draw.Grow(FavR, 1.6f)); } // the focus ring pulses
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
    }
}
