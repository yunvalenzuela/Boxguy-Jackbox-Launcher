// Colors and themes (C): every theme, and how its colors are worked out.

using System;
using System.Collections.Generic;
using System.Drawing;

namespace JackboxPartyLauncher
{
    // =====================================================================
    // Look
    // =====================================================================
    // Modular toggles for the BINGE (Netflix-inspired) theme upgrades & flourishes.
    // Set any flag to false to cleanly revert just that individual visual or audio flourish.
    static class BingeStyle
    {
        public static bool NeutralAndRedTitle   = true;  // #1: True #141414 charcoal, #E50914 red wordmark, silver overline
        public static bool FloatingHeader       = false; // #1b: (off) Transparent floating header without the red divider bar
        public static bool SplitFonts           = true; // #2: Bebas Neue wordmark + Boxguy Inter for UI headings, rows, and buttons
        public static bool ContinueBar          = true; // #3: 3px dark track + #E50914 red "Continue Watching" progress bar on played tiles
        public static bool CrispGeometryAndTabs = true; // #4: Tighter 4-6px corners, crisp white 2.5px TV focus frame, red underline toolbar tabs
        public static bool DynamicHero          = true; // #5: Blurred top hero art smoothly crossfades to follow hovered / opened pack
        public static bool Top10Badge           = false; // #6: (off) Sharp #E50914 "TOP 10" corner ribbon on top-10 community-ranked games
        public static bool NetflixModal         = true; // #7: "Are you still watching?" modal styling (#181818 card, white + translucent gray buttons)
        public static bool CinemaAudio          = true; // #8: Dedicated cinema sound style (subtle deep bass ticks + two-hit low boom on open/launch)
    }

    static class C
    {
        // ---- themes. Every color in the launcher was picked for the purple Party look. A theme moves each color by its
        // hue family: the purples of the backgrounds, panels and outlines turn to the theme's base hue, and the pink,
        // yellow and teal accents to its own accent hues, keeping their lightness. Hard-coded colors go through T(),
        // so one table of five numbers per theme recolors every screen. Grays, whites, shadows, the category colors,
        // the controller buttons and the pictures stay as they are.
        public sealed class Theme
        {
            public string Name; public float Base, BaseSat, BaseLight, Pink, PinkSat, Yellow, Teal, YellowSat = 1, TealSat = 1;
            // the look beyond colors (Decor): 0 the Marquee (stage light, chasing bulbs, glowing title), 1 a thin accent line,
            // 2 cardboard (a strip of packing tape), 3 bulbs in the theme's own colors (Bulbs), 4 a hand-drawn pen squiggle,
            // 7 nothing at all (store-app flat),
            // 8 a strip of grass over dirt (blocks), 9 an old Windows title bar (XP)
            public int Decor;
            public int Sound;          // Sfx.Style, the instrument the sounds are played on
            // 0 soft glows, 2 cardboard flutes, 3 glows and scan lines, 5 ruled notebook paper, 8 a soft light from the top (store-app),
            // 9 a phosphor screen, 10 a wall of stone blocks, 11 a faint picture of a sunny sky over green hills (XP),
            // 12 a featured cover, blurred and dim across the top, fading into black (streaming),
            public int Backdrop;
            public float Round = 1;    // corner roundness: 1 as drawn, 0 square corners
            // the shape of every rounded box and button: 0 round, 1 cut corners (angled, like a sci-fi readout),
            // 2 stepped pixel corners (8-bit), 3 hand drawn (slightly uneven sides and corners)
            public int Corner;
            public bool PlainTitle;    // the title without its glow and colored shadow
            public bool NoGlow;        // the title keeps its colored shadow but not the glow (like ink, not neon)
            public bool NoShadow;      // the title keeps a glow but not the colored shadow
            // the PLAY button: 0 a marquee sign with bulbs, 1 a flat store button, 2 a phosphor outline, 3 a beveled stone
            // block, 4 an arcade button with a hard drop shadow, 5 a kraft paper label with tape, 6 a highlighter swipe,
            // 10 a glossy green XP button, 12 a typewriter key on a dark desk (haunted), 16 a plain white streaming button
            public int Play;
            public Color TitleInk = Color.White; // the title's color (the store look uses a soft blue-white, not pure white)
            public bool Aero;          // glassy touches (XP): a shine on the picked pill and soft light beams over the page
            public bool HeadBold;      // use the bold of the heading font (system fonts like Tahoma come as regular and bold)
            public float TitleScale = 1f; // extra size multiplier for the big header title (e.g. compact display fonts like Franklin Gothic Medium)
            public Color BarA, BarB;   // Decor 9: the title bar's two colors (the same twice for a solid bar)
            public bool BarVertical;   // Decor 9: the title bar shades from top to bottom (XP) instead of left to right
            public bool TitleByInk;    // the title's letters are spaced by their ink (for a monospaced theme font)
            public bool Extrude;       // the title stands out as a solid block: a deep stepped side instead of a shadow
            public bool Pop;           // a hovered tile grows and lifts clearly, with a deeper shadow (streaming look)
            public bool WhiteAccent;   // the "yellow" of the launcher (picked pills, highlights, labels) is white instead (streaming look); the category colors keep their gold
            public float GlowK = 1;    // how strong that glow is
            // a one-color screen, like an old phosphor monitor: every color (text, grays, white and the category colors)
            // becomes a shade of MonoHue, keeping how light it was. Covers and game pictures keep their own colors
            public bool Mono; public float MonoHue;
            // what drifts behind the tiles: 0 confetti, 1 snow (falls), 2 embers, 4 pixels,
            // 6 pen sparkles, 7 packing peanuts, 8 twinkling stars, 9 glassy bubbles
            public int Bits;
            // how the bulbs light: 0 a chase, 1 every other bulb blinking (arcade), 2 random twinkles
            public int BulbMode;
            public Color[] Bulbs;      // Decor 3: the bulb colors, in order along the row
            // the lettering for the title and the headings (body text keeps Supria): one of the fonts embedded as
            // head_*.ttf, by family name. Names after a | are tried next (the same font can be listed under another
            // family name, like Lato Black under Lato). Null keeps Supria
            public string Blurb;       // a short, playful line shown when the theme is hovered in Settings > Themes
            public string HeadFont;
            public string TitleFont;   // the big title only, when it wants another face than the headings (same naming; "Supria" keeps the usual one)
            public bool FlatButtons { get { return Decor == 1 || Decor == 7 || Decor == 9; } } // plain window buttons instead of the cardboard tags
            public bool Calm { get { return (Decor == 1 || Decor == 7 || Decor == 9) && Bits == 0; } }        // no confetti and no twinkles: a quiet, flat look
            public Theme(string name, float bas, float baseSat, float baseLight, float pink, float pinkSat, float yellow, float teal)
            { Name = name; Base = bas; BaseSat = baseSat; BaseLight = baseLight; Pink = pink; PinkSat = pinkSat; Yellow = yellow; Teal = teal; }
        }
        // the order shown in Settings > Themes (a saved theme is found by name, so moving one keeps it picked)
        public static readonly Theme[] Themes =
        {
            new Theme("PARTY",     255, 1.00f, 1.00f, 334, 1.00f, 46, 175) { Blurb = "The original purple. Bulbs on, confetti out, everybody to the couch." },                                                    // the original purple
            new Theme("SUNSET",    335, 0.85f, 1.00f,  18, 1.00f, 42, 172) { Blurb = "Golden hour, warm sounds and one more game before dark.", Sound = 9, Bits = 2 },                                        // plum, orange and amber, warm sounds
            new Theme("MIDNIGHT",  232, 0.60f, 0.82f, 192, 0.90f, 52, 268) { HeadFont = "Midnight Deco", TitleFont = "Supria", Blurb = "Indigo sky, quiet stars and soft bells for the late shift.", YellowSat = 0.12f, NoShadow = true, GlowK = 0.5f, Sound = 5, Bits = 8 }, // indigo night, cyan and silver, bells; the title glows softly, like moonlight
            new Theme("FESTIVE",   150, 0.60f, 0.95f, 356, 0.95f, 46, 190) { Blurb = "String lights, falling snow and a party that runs past bedtime.", Decor = 3, Sound = 8, Bits = 1, BulbMode = 2,                                // pine, red and gold, string lights
                Bulbs = new[] { Color.FromArgb(255, 70, 70), Color.FromArgb(70, 220, 110), Color.FromArgb(255, 210, 63), Color.FromArgb(80, 160, 255) } },
            // blackout: Party with the lights off. The purples pushed down to near black, pink, gold and the bulbs keep their color
            new Theme("BLACKOUT",  255, 0.30f, 0.38f, 334, 1.00f, 46, 175) { Blurb = "Lights off, screen on. Nearly black, so the colors do the talking.", GlowK = 0.7f },
            // store-app dark: blue-gray, flat, nearly square, a blue for what is picked and a green for go, no decoration
            new Theme("MINIMAL",   212, 0.60f, 1.20f,  88, 0.62f, 207, 198) { Blurb = "Store mode on. Clean, calm and very serious about having fun.", Play = 1, HeadFont = "Boxguy Inter", TitleInk = Color.FromArgb(199, 213, 224), YellowSat = 0.95f, TealSat = 0.75f, Decor = 7, Backdrop = 8, Round = 0.2f, PlainTitle = true, Sound = 3 },
            // Windows XP: a glossy blue title bar, a faint sky over green hills behind the page with soft light beams and rising
            // glassy bubbles (a touch of the glossy look of that time), a green start button for PLAY, Franklin Gothic Medium
            // for the big logo (like the XP logo / Start button) and Tahoma Bold for the UI headings, rounded corners
            new Theme("WIN XP", 218, 1.00f, 1.70f, 110, 0.85f, 38, 200) { Blurb = "Blue sky, rolling hills and a big green button. A desktop you could stare at for hours.", HeadFont = "Tahoma|Trebuchet MS", TitleFont = "Franklin Gothic Medium|Tahoma", HeadBold = true, TitleScale = 1.24f, Aero = true, Bits = 9,
                Decor = 9, BarVertical = true, BarA = Color.FromArgb(61, 149, 255), BarB = Color.FromArgb(0, 64, 190), Backdrop = 11, Round = 0.55f, PlainTitle = true, Play = 10, Sound = 3 },
            new Theme("ARCADE",    255, 0.22f, 0.92f, 300, 1.00f, 54, 140) { Blurb = "Insert coin. Square pixels, scan lines and a high score to beat.", Play = 4, Corner = 2, HeadFont = "Press Start 2P", Round = 0, Backdrop = 3, Sound = 1, Bits = 4, BulbMode = 1 },               // charcoal and neon, square corners, scan lines, 8-bit
            // a one-color phosphor screen, like the wrist computers of retro-future games: everything green, pictures too, scan
            // lines, dark corners and a glowing title
            new Theme("TERMINAL",  140, 0.35f, 0.85f, 120, 0.80f, 100, 150) { Blurb = "A green glow from the future of the past. Please stand by.", Play = 2, Corner = 1, HeadFont = "Share Tech Mono", Mono = true, MonoHue = 132, Decor = 1, Backdrop = 9, Round = 0.3f, NoShadow = true, GlowK = 0.8f, Sound = 10 },
            // a world of blocks: dirt and stone, a strip of grass under the header, square corners, falling pixels, thuds
            new Theme("BLOCKS",     28, 0.45f, 1.05f, 100, 0.80f, 48, 188) { Blurb = "Punch a tree, place a block, start a party.", Play = 3, Corner = 2, HeadFont = "Monocraft|Monocraft Black", Extrude = true, TitleByInk = true, YellowSat = 0.9f, Decor = 8, Backdrop = 10, Round = 0, Sound = 2, Bits = 4, NoGlow = true },
            new Theme("CARDBOARD",  28, 0.50f, 1.12f,   4, 0.85f, 40, 196) { Blurb = "Fresh out of the box. Handle with care, this side up.", Play = 5, NoGlow = true, YellowSat = 0.85f, Decor = 2, Backdrop = 2, Round = 0.45f, Sound = 2, Bits = 7 }, // a brown box and tape
            new Theme("DOODLE",    222, 0.55f, 1.05f,   6, 0.90f, 52, 192) { Blurb = "Somebody drew the whole launcher in the margins during class.", Play = 6, Corner = 3, HeadFont = "Schoolbell", Decor = 4, Backdrop = 5, Round = 1.15f, NoGlow = true, Sound = 11, Bits = 6 },   // a notebook at night: ruled paper, red pen, highlighter
            // superdark: Party with the lights off. The purples are pushed down to near black (an OLED-friendly page),
            // pink, gold and the bulbs keep their color, so the accents carry the theme
            // streaming night: neutral #141414 charcoal, #E50914 cinema red wordmark (Bebas Neue) + geometric sans UI
            // (Boxguy Inter), floating header over dynamic blurred hero cover, crisp white TV focus frame, red underlines,
            // Continue Watching bar, TOP 10 badge, Netflix modal, and cinema audio (each toggleable in BingeStyle)
            new Theme("BINGE", 0, BingeStyle.NeutralAndRedTitle ? 0f : 0.10f, 0.42f, 357, 1.00f, 0, 205)
            {
                Blurb = "One more game? Sure. Just one more.",
                TitleFont = BingeStyle.SplitFonts ? "Bebas Neue" : null,
                HeadFont = BingeStyle.SplitFonts ? "Boxguy Inter" : "Bebas Neue",
                TitleScale = BingeStyle.SplitFonts ? 1.40f : 1f,
                TitleInk = BingeStyle.NeutralAndRedTitle ? Color.FromArgb(229, 9, 20) : Color.White,
                PlainTitle = true, WhiteAccent = true, Pop = true, Decor = 1, Backdrop = 12,
                Round = BingeStyle.CrispGeometryAndTabs ? 0.28f : 0.5f,
                Play = 16, Sound = BingeStyle.CinemaAudio ? 14 : 9, TealSat = 0.5f
            },
        };
        public static bool IsBinge { get { return Cur.Backdrop == 12; } }
        public static int Decor { get { return Cur.Decor; } }
        public static bool Marquee { get { int d = Cur.Decor; return d == 0 || d == 3; } } // (8, the grass strip, has no stage light) // the stage light and the sign-board dots
        public static Theme Cur = Themes[0];
        static readonly Dictionary<int, Color> mapped = new Dictionary<int, Color>();
        public static void Apply(int i)
        {
            Cur = Themes[Math.Max(0, Math.Min(Themes.Length - 1, i))];
            mapped.Clear(); Draw.RoundK = Cur.Round; Draw.Corner = Cur.Corner;
            // a one-color theme: every text color goes through the theme too (most text is drawn plain white)
            Draw.Tint = Cur.Mono ? (Func<Color, Color>)(c => T(c)) : null;
            Bg = T(Color.FromArgb(22, 16, 42)); Panel = T(Color.FromArgb(36, 28, 64)); Panel2 = T(Color.FromArgb(48, 38, 84));
            Pink = T(Color.FromArgb(255, 60, 142)); Purple = T(Color.FromArgb(120, 60, 220)); Yellow = T(Color.FromArgb(255, 210, 63));
            Teal = T(Color.FromArgb(40, 205, 190)); Orange = Cur.Mono ? T(Color.FromArgb(255, 128, 48)) : Color.FromArgb(255, 128, 48); // the phosphor screen turns orange green too
            Soft = T(Color.FromArgb(214, 206, 240)); Muted = T(Color.FromArgb(150, 140, 185)); Ink = T(Color.FromArgb(40, 22, 60));
            if (Cur != Themes[0])
            {
                // shifting hues moves how light a color looks, so the theme's grays and accents are brought back to a
                // readable contrast on the panels: secondary text to 4.5:1, the colored labels to 3:1 (they are bold)
                Muted = Lift(Muted, Panel, 4.5f); Soft = Lift(Soft, Panel, 7f);
                Pink = Lift(Pink, Panel, 3f); Yellow = Lift(Yellow, Panel, 3f); Teal = Lift(Teal, Panel, 3f);
            }
            // what goes on a pink fill (SURPRISE ME, badges): white where it reads, the dark ink where the theme's pink is
            // too light for white (lime, cyan, phosphor green)
            OnPink = Contrast(T(Color.White), Pink) >= 3f ? Color.White : Ink; // (white as this theme shows it)
            var chipGold = Yellow;
            if (Cur.WhiteAccent) Yellow = Color.FromArgb(242, 242, 242); // what is picked and highlighted turns white; the dark ink reads on it
            if (IsBinge && BingeStyle.NeutralAndRedTitle)
            {
                Bg = Color.FromArgb(20, 20, 20);      // pure neutral #141414 charcoal
                Panel = Color.FromArgb(28, 28, 28);   // #1C1C1C
                Panel2 = Color.FromArgb(42, 42, 42);  // #2A2A2A
                Pink = Color.FromArgb(229, 9, 20);    // Netflix Red #E50914
                OnPink = Color.White;
            }
            Chips = new[] { Pink, Purple, chipGold, Teal, Orange };
        }
        public static Color OnPink = Color.White;
        static float Lum(Color c)
        {
            Func<int, double> ch = v => { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return (float)(0.2126 * ch(c.R) + 0.7152 * ch(c.G) + 0.0722 * ch(c.B));
        }
        public static float Contrast(Color a, Color b) { float x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05f) / (Math.Min(x, y) + 0.05f); }
        // the color made lighter (toward white, or toward the theme's brightest shade on a one-color screen) until it reaches
        // the contrast asked for against bg
        static Color Lift(Color c, Color bg, float want)
        {
            var top = Cur.Mono ? T(Color.White) : Color.White;
            for (int i = 1; i <= 20 && Contrast(c, bg) < want; i++) c = Lerp(c, top, 0.05f * i > 1 ? 1 : 0.05f);
            return c;
        }
        // a Party color in any theme (the Themes page draws all of them at once)
        static readonly Dictionary<long, Color> mappedFor = new Dictionary<long, Color>();
        public static Color TFor(Theme t, Color c)
        {
            if (t == Themes[0]) return c;
            if (t.Mono) { var keep0 = Cur; Cur = t; var m0 = Map(c); Cur = keep0; return m0; }
            long key = ((long)Array.IndexOf(Themes, t) << 32) | (uint)c.ToArgb(); Color m;
            if (mappedFor.TryGetValue(key, out m)) return m;
            var keep = Cur; Cur = t; m = Map(c); Cur = keep;
            if (mappedFor.Count < 4096) mappedFor[key] = m; return m;
        }
        // a Party color as the current theme shows it (cached: the same few dozen colors are asked for every frame)
        public static Color T(Color c)
        {
            if (Cur == Themes[0]) return c;
            int key = c.ToArgb(); Color m;
            if (mapped.TryGetValue(key, out m)) return m;
            m = Map(c); if (mapped.Count < 4096) mapped[key] = m;
            return m;
        }
        static Color Map(Color c)
        {
            float r = c.R / 255f, g = c.G / 255f, b = c.B / 255f;
            float mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), l = (mx + mn) / 2, d = mx - mn;
            if (Cur.Mono) { float lum = 0.3f * r + 0.59f * g + 0.11f * b; return FromHsl(c.A, Cur.MonoHue, 0.95f, Math.Min(0.62f, lum < 0.3f ? lum * 0.62f : 0.186f + (lum - 0.3f) * 0.8f)); } // dark stays dark, text is lifted so it reads // brightest white: a bright phosphor green
            if (d < 0.04f) return c; // gray, white or black
            float s = l > 0.5f ? d / (2 - mx - mn) : d / (mx + mn);
            float h = mx == r ? (g - b) / d + (g < b ? 6 : 0) : mx == g ? (b - r) / d + 2 : (r - g) / d + 4; h *= 60;
            var t = Cur;
            if (h >= 225 && h <= 295) { h += t.Base - 255; s *= t.BaseSat; l *= t.BaseLight; }
            else if (h >= 300 && h <= 355) { h += t.Pink - 334; s *= t.PinkSat; }
            else if (h >= 35 && h <= 62) { h += t.Yellow - 46; s *= t.YellowSat; }
            else if (h >= 160 && h <= 195) { h += t.Teal - 175; s *= t.TealSat; }
            else return c;
            return FromHsl(c.A, h, Math.Min(1, s), Math.Min(1, l));
        }
        static Color FromHsl(int a, float h, float s, float l)
        {
            h = ((h % 360) + 360) % 360 / 360f;
            float q = l < 0.5f ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
            Func<float, float> f = tt => { if (tt < 0) tt += 1; if (tt > 1) tt -= 1; return tt < 1f / 6 ? p + (q - p) * 6 * tt : tt < 0.5f ? q : tt < 2f / 3 ? p + (q - p) * (2f / 3 - tt) * 6 : p; };
            return Color.FromArgb(a, (int)Math.Round(f(h + 1f / 3) * 255), (int)Math.Round(f(h) * 255), (int)Math.Round(f(h - 1f / 3) * 255));
        }

        public static Color Bg = Color.FromArgb(22, 16, 42);
        public static Color Panel = Color.FromArgb(36, 28, 64);
        public static Color Panel2 = Color.FromArgb(48, 38, 84);
        public static Color Pink = Color.FromArgb(255, 60, 142);
        public static Color Purple = Color.FromArgb(120, 60, 220);
        public static Color Yellow = Color.FromArgb(255, 210, 63);
        public static Color Teal = Color.FromArgb(40, 205, 190);
        public static Color Orange = Color.FromArgb(255, 128, 48);
        public static readonly Color Text = Color.White;
        public static Color Soft = Color.FromArgb(214, 206, 240);
        public static Color Muted = Color.FromArgb(150, 140, 185);
        public static Color Ink = Color.FromArgb(40, 22, 60);
        public static Color[] Chips = { Pink, Purple, Yellow, Teal, Orange };
        public static Color Lerp(Color a, Color b, float k)
        {
            k = k < 0 ? 0 : k > 1 ? 1 : k;
            return Color.FromArgb((int)(a.A + (b.A - a.A) * k), (int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }
        public static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * a))), c.R, c.G, c.B); }
    }
}
