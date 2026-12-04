<div align="center">
  <img src="docs/boxguy.png" alt="Boxguy Logo" width="150" />
  <h1>Boxguy Launcher for The Jackbox Party Pack</h1>
  <p><strong>Every Jackbox game you own in one place. Your friends vote on their phones, the queue lines up the next game, and you jump straight in.</strong></p>

  <p>
    <a href="https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases"><img src="https://img.shields.io/github/v/release/yunvalenzuela/Boxguy-Jackbox-Launcher?label=Download&style=for-the-badge&color=2EA44F" alt="Download Latest Release" /></a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-0078D6?style=for-the-badge&logo=windows" alt="Platform: Windows 10/11" />
    <img src="https://img.shields.io/badge/Install-Portable%20Single%20EXE-F5A623?style=for-the-badge" alt="Portable Single EXE" />
  </p>

<p>
    <a href="#getting-started">Getting Started</a> &bull;
    <a href="#a-quick-tour">Quick Tour</a> &bull;
    <a href="#game-night-tools">Game Night Tools</a> &bull;
    <a href="#technical-details--building">Build from Source</a> &bull;
    <a href="#why-this-exists-when-the-megapicker-does">Why This Exists</a>
  </p>

  <br />

  <img src="docs/hero.gif" alt="The Games view with the Good for tonight row" />
</div>

<br />

<div align="justify">

Boxguy is a fan-made launcher that puts every Jackbox Party Pack and standalone Jackbox game you have installed into one place. Pick a game and it starts that game, not the pack menu. Cannot agree on what to play? Everyone votes from their phone. Planning a long night? Line up a queue and the next game is ready when the last one ends.

Made for myself and as a .NET / C# learning project, so it is not trying to replace the official Megapicker (see [why](#why-this-exists-when-the-megapicker-does)).

</div>

> [!TIP]
> **Fully portable.** One exe, no installer. Drop it next to your games (on your PC, an external drive or a USB stick) and run it. It finds the games around it and keeps its settings in a `data` folder beside itself.

> [!NOTE]
> **Not affiliated with or endorsed by Jackbox Games.** This is a non-commercial hobby project made for fun. It contains no game files: you need your own installed copies of the games.

## Highlights

| Feature | What it does |
| :--- | :--- |
| **One organized library for everything Jackbox and more** | All your packs and standalone games (*Drawful 2*, *Quiplash*, *Fibbage XL*, *Fakin It XL*, *Survey Scramble*, *Trivia Murder Party 3*, the *YOU DON'T KNOW JACK* volumes and more) in one grid, sorted and searchable, plus any other game you add. |
| **Launch straight into a game** | Pick *Quiplash 3* and it starts *Quiplash 3*, not the Party Pack 7 menu. |
| **Finds your games by itself** | Scans your Steam libraries and the folders around it automatically, notices new installs while open, and queues anything unsure for confirmation. |
| **Game night filters** | Filter by player count, categories (drawing, trivia, deception, writing, sound and more), Favorites or Recent, and sort by popularity, pack, category or name. |
| **Smart picks** | **Good for tonight** shows a row of fresh picks that fit your player count; **Surprise me** spins through the tiles and picks for you. |
| **Vote from phones** | Players scan a QR code, suggest what they want from every pack and game, then everyone votes on the list. No app, no account. |
| **Game night queue** | Line up to 12 games. When a game closes, the next one is offered right away. |
| **More like this** | After a game the room votes on it, then it suggests similar games that fit the same number of players. |
| **Tonight's recap** | Games played, time spent and the game of the night, as a poster ready to share. |
| **Themes** | 13 looks for the whole launcher, each with its own lettering, buttons, backdrop and sounds. |
| **Play stats** | Time played, most played games, what kinds of games you play, games you have never tried and a play time chart. |
| **Add anything** | Add any pack, game or program with its own cover, description, categories and player count, or let Steam fill them in with one click. |
| **Controller & screen ready** | Xbox and PlayStation button prompts, full navigation and an on-screen keyboard. Resizable for wide, ultrawide and portrait screens. |

## Getting started

**Requirements:**
- Windows 10 or 11 (64-bit recommended)
- Your own installed copies of the Jackbox games
- For phone voting: phones on the same Wi-Fi as the PC

1. Download `Boxguy-Launcher-for-Jackbox-v1.2.0.exe` from the [**Releases**](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases) page.
2. Put it anywhere you like. It works best in the same folder as your games, but it also finds Steam installs on its own. It is recommended to make a shortcut for your desktop for easy access.
3. Run it. A short welcome tour shows you around, and your packs should show up within a few seconds.
4. If something is missing, open **Settings > Library** and add it, or point **Games folder** in **Settings > General** at where your games live.

> [!TIP]
> **Already on an older version?** From v1.2.0 on, the launcher updates itself in one click. If you are on v1.1.0 or older, download v1.2.0 by hand this one time and replace the old exe. Your `data` folder stays as it is.

## A quick tour

> [!TIP]
> **Psst, Boxguy is interactive!** The guy peeking out of the box in the layout is not just there for decoration. Try interacting with him while you browse.

### Every game in one place
<div align="justify">

Switch between **Packs** (one tile per pack) and **Games** (every game from every pack). Standalone games sit right beside the packs. The main category of each game shows as a label, and the rest as small icons.

</div>

#### Packs view
![Packs view](docs/packs-view.png)

#### Games view
![Games view](docs/games-view.png)

### Find any game in seconds
<div align="justify">

No need to click into a search box. Start typing anywhere and the packs and games that match show up as you type.

</div>

![Searching for a game](docs/search.png)

### Straight into the game
<div align="justify">

Open a pack and every game is listed with its description, categories, player count and length. **Most played** marks the one you play the most, and **Fan favorite** marks the community favorite. Your history with the pack sits beside it, and the dice picks a random game from the pack. Pick one and the launcher starts the pack right into that game, skipping the pack menu.

</div>

![A pack page with its game list](docs/pack-page.png)

### Good for tonight
<div align="justify">

A row of five picks at the top of the Games view. The picks fit your player count, skip what you played lately, lean towards well-liked games and change every time you open the launcher. *(On by default: turn it off in **Settings > General > Your games**.)*

</div>

![The Good for tonight row](docs/good-for-tonight.png)

### Filters for game night
<div align="justify">

Set how many people are playing, pick categories, and sort by popularity, pack, category or name.

</div>

![Player count and category filters](docs/filters.png)

#### Recent
<div align="justify">

**Recent** lines up what you played last, with when you played it and for how long under each pack and game.

</div>

![The Recent view](docs/recent.png)

### Surprise me
<div align="justify">

Cannot decide? It spins through the tiles and lands on one for you.

</div>

![Surprise me picking a game](docs/surprise-me.png)

## Game night tools

### Let everyone vote
<div align="justify">

Press <kbd>Ctrl</kbd> + <kbd>P</kbd> and a QR code appears. Everyone scans it on the same Wi-Fi, no app or account needed. On their phone they can search every pack and game you have and suggest the one they want. The list fills with what people suggest, and everyone votes for any game on it, not only their own. Votes show up live on the big screen.

When the votes are in, **End voting** opens the winner. Still cannot agree? **Pick for us** spins between the suggested games, and it settles ties too.

</div>

![Voting on the big screen](docs/vote.png)

![Voting on a phone](docs/vote-phone.png)

### Line up the night
<div align="justify">

Press <kbd>Ctrl</kbd> + <kbd>Q</kbd> on any game to add it to the queue (up to 12). When a game closes, an **Up next** card offers the next one, so the night keeps moving. Reorder or remove games any time from the queue list: the **QUEUE** button at the bottom left, <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>Q</kbd>, or on a controller, tap the View / Create button (or go down past the last row of tiles). On a controller, hold <kbd>X</kbd> to queue a game.

</div>

![The queue and the Up next card](docs/queue.png)

### More like this
<div align="justify">

When a game ends and nothing is queued, tell the launcher you loved it and it suggests similar games that fit the same number of players.

</div>

![More like this suggestions](docs/more-like-this.png)

### Tonight's recap
<div align="justify">

Press <kbd>Ctrl</kbd> + <kbd>T</kbd> to see how the night went: games played, time spent, the game of the night and everything else you played, laid out as a poster with the box guy on top. **Copy & Save** saves it at 1080 x 1350, the size of a feed post, and copies it to the clipboard, ready to paste into the group chat or your story.

</div>

![Tonight's recap](docs/recap.png)

### Launcher size
<div align="justify">

Playing from the couch? Pick a **Launcher size** of **Tiny**, **Normal**, **Big** or **Chonky** in Settings or in the welcome tour. Text, buttons and pictures grow together. In a window, Big and Chonky make the window itself 10% and 20% bigger, so the layout stays exactly as it is at Normal, only larger. In full screen, where the launcher already fills the screen, only half of the size applies, so the layout keeps its own width.

</div>

![The launcher size options](docs/launcher-size.png)

## Make it yours

### Themes
<div align="justify">

**Settings > Themes** changes the look of the whole launcher, not just its colors. Each theme also letters its title and headings in its own font. Arcade has stepped pixel corners and scan lines, Cardboard has packing tape and box flutes, Minimal goes flat like a store app, Doodle turns the page into ruled notebook paper, Win XP brings a glossy title bar over a faint sky and green hills, Blocks builds everything out of stone and grass, Binge goes for a streaming night with a cinema red title, a blurred cover across the top that follows the pack you point at, and tiles that pop, and Blackout turns the lights off to a near black page. The PLAY button changes with the theme too, from a marquee sign to a stone block, a phosphor readout or a glossy green start button. Each theme plays its sounds on its own instrument, and phones that open the voting page see the same theme. Covers and game pictures keep their own colors.

The Themes page is a showroom: one theme at a time on a big stage, as a small launcher in that look with your own covers, its lettering and its own PLAY button, with its neighbors peeking in at the sides. Flip with the arrows, the side cards, the mouse wheel, the arrow keys or a controller, or jump to any theme from the strip of swatches, each drawn with the signature of its theme. Each one plays a note on its own instrument as it comes up, and **PUT IT ON** (or <kbd>Enter</kbd>) keeps it.

</div>

![The Themes page](docs/themes.png)

### Your games, your way

<div align="justify">

Right-click any pack or game to change its name, picture, description, categories, player count and length, or to hide it from the Games view. Packs and games found by the scanner wait in the Library until you add them.

In **Settings > Library**, each pack shows its games as a row: add one with **+**, click one to edit it, or remove it. **Source** points a game at the exact file it starts from (a game file inside the pack, or any `.exe`), which is the way to set up a pack the scanner cannot read. **CHECK** looks the game up on Steam by its name or its `.exe` and fills in the name, description and cover, letting you choose when there is more than one match.

</div>

![The Library in Settings](docs/library.png)

> [!TIP]
> **Fun fact:** It is called a Jackbox launcher, but it does not really care what you put in it. Add any game (or any program) in **Settings > Library**, give it a cover and some categories, and it sits right next to your Party Packs.

#### Your own game on the shelf
![A non-Jackbox game added next to the Party Packs](docs/any-game.gif)

#### With its own details
![The hover card of an added game, with categories, players and length](docs/any-game-card.gif)

### Play stats and backups
<div align="justify">

**Settings > Stats** shows how much you have played, your most played games, which categories you play the most, installed games you have never tried (the community favorites first) and a play time chart for the last 30 days, 12 weeks or 12 months. Everything stays on your PC.

**Back up** saves one small file with your favorites, history, stats, game edits, hidden games, added packs and settings. **Restore** loads it on another PC or after a reinstall. Before replacing anything, the launcher keeps a copy of what you have in its `data` folder, so a restore can always be undone.

</div>

![The Stats page with Back up and Restore](docs/stats.png)

### Made for the couch too
<div align="justify">

Full controller support with Xbox or PlayStation prompts, and a controls list a button press away.

</div>

![The controls list](docs/controls.png)

### Always up to date
<div align="justify">

Each time it opens, the launcher checks GitHub for a newer version. If there is one, it shows the highlights of what changed, then downloads it, checks it and restarts in one click. After updating, **What's new?** in **Help** shows those highlights again. Your settings and history stay. You can turn the check off in **Settings**.

</div>

## Portable by design

<div align="justify">

Boxguy does not need to be installed and does not depend on Steam being installed.

</div>

- **Put it next to your games.** Place the exe in the folder that holds your Jackbox games (or any folder above them) and it finds them on its own, up to 7 folders deep.
- **Take it anywhere.** Copy that folder to an external drive or USB stick, plug it into another Windows PC and run it. Your favorites, edits, history and covers come along.
- **Everything stays in one place.** Settings, logs and downloaded covers are saved in a `data` folder beside the exe. Nothing is written to the registry.
- **Steam and Epic are a bonus, not a requirement.** If they are installed, it also finds games in your Steam libraries and your Epic installs.

<div align="justify">

*A few small exceptions: if the exe sits in a folder Windows does not let it write to (like `Program Files`), it saves its `data` folder in your user profile instead, and it cannot update itself there. The built-in music is unpacked to the Windows temp folder while it plays. **Skip game intro** renames one video file inside a pack folder while that pack runs, then names it back. If the pack sits in a protected folder like `Program Files`, the intro plays as usual and the launcher tells you why.*

</div>

## Technical details & Building

<details>
<summary><strong>How it finds games</strong></summary>

- **Steam:** It reads Steam's own install records (`appmanifest` files) in every Steam library on the PC.
- **Epic Games Store:** It reads Epic's install records (`.item` files in `C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests`), so games are found wherever Epic installed them.
- **Folders:** It searches the games folder (up to 7 levels deep) for pack and game exes.
- **Known titles:** Packs and standalone Jackbox games are recognised by their Steam ID or their name and added on their own. Anything else it finds is listed in **Settings > Library** for you to add or ignore.
- **Direct launch:** Inside each pack it matches the game folders to game names (Jackbox uses code names like `AwShirt` for Tee K.O.) and starts the pack straight into that game.

</details>

<details>
<summary><strong>How phone voting works</strong></summary>

- The launcher runs a tiny web page on your own PC. Phones open it through the QR code over your Wi-Fi.
- The votes never leave your network.
- Phones and the PC must be on the same network. Guest Wi-Fi networks often keep devices apart, so use the main network.

</details>

<details>
<summary><strong>Publishing a release (for the in-app update check)</strong></summary>

The launcher reads the newest release from the GitHub API (`releases/latest`) and uses three parts of it:

- **Tag:** a version like `v1.2.0`. A tag newer than the running version offers the update.
- **Release title:** `v1.2.0: The Game Night & Themes Update`. The part after the colon is shown as the title of the update card and of **What's new?**.
- **The first bullet points of the notes:** the first 6 lines that start with `- ` become the highlights. The update card shows the first 4, and **What's new?** shows all 6. Write them as `- **Name**: one short line`. **What's new?** shows the name in bold with the line under it. Keep each line short, so it fits on one line in the cards.
- **The attached exe:** the update downloads the `.exe` attached to the release. Without one, the card points to the release page instead.

So start the release notes with the highlights, before any other list. The built-in list in the launcher (shown before the first update check) should match them.

</details>

<details>
<summary><strong>Building from source</strong></summary>

### What is in this repository

```text
src/                      the launcher (C#, Windows Forms, Direct2D with a GDI+ fallback), one file per area:
  Launcher.cs             the main window: its state, sizes, full screen, fitting any screen
  Launcher.*.cs           the rest of the main window, by feature (Grid, Library, Voting, GameNight,
                          Welcome, Recap, Background, Toolbar, Editing, Tiles, Input, Play, Settings, ...)
  Data.cs                 games, packs, what is known about them, settings and saved state
  Theme.cs                every theme and how its colors are worked out
  Drawing.cs, Rendering.cs  text and shape helpers; drawing with Direct2D or GDI+
  Sound.cs, Controller.cs   sound effects and music; controller input
  PhoneVoting.cs          the QR code and the small web server phones talk to
  GameArt.cs, Native.cs, Windows.cs, Program.cs  Game artwork, Windows calls, small windows, start
assets/                   icon, splash art, pack covers, fonts and music, all packed into the exe
docs/                     the pictures used in this page
Boxguy.csproj             project file for the .NET SDK
build.bat                 one-click build on Windows
build.sh                  build on Linux or macOS
```

### Build on Windows

1. Install the free **.NET SDK** (version 8 or newer) from [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download).
2. Download or clone this repository:
   ```bash
   git clone https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher.git
   ```
3. Double-click `build.bat`, or run this in the repository folder:
   ```bash
   dotnet build Boxguy.csproj -c Release -o out
   ```
4. The exe is at `out\Boxguy Launcher for Jackbox.exe`. Copy it anywhere and run it.

*The first build downloads a small reference package from NuGet, so it needs the internet once. Visual Studio is not needed.*

</details>

<details>
<summary><strong>Troubleshooting</strong></summary>

All logs are in the `data` folder next to the exe.

| Problem | What to try |
| :--- | :--- |
| **A game opens its pack menu instead of the game** | Check `data\games_found.txt` to see which game folders were matched. |
| **Phones cannot open the voting page** | Make sure the phones are on the same Wi-Fi as the PC (not a guest network). If Windows asks whether to allow the launcher on the network, allow it on private networks. |
| **The update does not install** | If the exe is in a protected folder like `Program Files`, move it somewhere else, or download the new version from the [Releases](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases) page. |
| **Animations feel slow** | Make sure **Hardware acceleration** is on in **Settings > General**. On a PC without a graphics card, turn on **Fewer animations**. The launcher also switches to lighter effects on its own on slow PCs. |
| **Something is drawn wrong** | Turn **Hardware acceleration** off (or press <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>G</kbd> to compare) and [open an issue](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/issues) with a screenshot of each. |
| **The intro still plays with Skip game intro on** | The pack is in a folder Windows protects, like `Program Files`. The launcher cannot rename the video there, so the intro plays as usual. |
| **A pack misbehaves with Skip game intro** | Turn **Skip game intro** off. The logo video is put back right away, and again on the next start if anything went wrong. |
| **Want timing details for a bug report** | Start it with `set JBPL_PROFILE=1 && "Boxguy Launcher for Jackbox.exe"`, then attach `data\startup.log`. |

</details>

## Why this exists when the Megapicker does

<div align="justify">

Honestly? It does not need to. Jackbox already has an official launcher, [The Jackbox Megapicker](https://jackboxgames.com/the-jackbox-megapicker), and it is free, made by the people who make the games, and better supported than this will ever be. If you have the games on Steam, use that.

This started as something I made for myself, and as a way to experiment with .NET and C#. I built it with help from Claude, while I handled the ideas, the testing and the decisions on what stayed. Along the way I learned how a custom-drawn interface works in Windows Forms and GDI+, then moved the drawing to the graphics card with Direct2D, plus frame pacing, controller input, finding installed games and running a small web page for phone voting. It grew because it was fun to keep adding to.

</div>

A few things it does differently, simply because I wanted them for my own setup:

- It works with installs that are not from Steam
- It does not need an account, and only uses the internet for updates and game covers
- Friends can vote and suggest games from their phones
- It is one small exe instead of a full app
- It can launch other games you add yourself

Expect rough edges. It is a personal project, tested mostly on my own PC.

## Credits

- **Jackbox Games, Inc.** made every game this launcher opens. "Jackbox", "The Jackbox Party Pack", all game names, logos, pack cover art and descriptions of their games belong to Jackbox Games, Inc. They are used here only to identify the games, in a free, non-commercial fan project, which I believe falls under fair use. If you are from Jackbox Games and want anything changed or removed, please [open an issue](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/issues) and I will do it.
- **Background music:** the Fibbage 3 lobby music from The Jackbox Party Pack 4, by Jackbox Games, Inc.
- **Supria Sans** is a typeface by Hoftype.
- **XP background:** a free-to-reuse sky and hills picture, shown faintly behind the Windows XP theme (`assets/bg_xp.jpg`).
- **Theme lettering:** Press Start 2P, Share Tech Mono, Monocraft, Inter, Josefin Sans and Bebas Neue, free fonts by their authors under the SIL Open Font License, and Schoolbell, under the Apache License 2.0. Each license, with its authors, is in `assets/fonts/licenses`. Inter (ExtraBold, named Boxguy Inter) and Josefin Sans (Bold, named Midnight Deco, since Josefin Sans is a Reserved Font Name) are included as fixed cuts of their variable fonts, and Monocraft as a subset of the letters the launcher uses. The XP theme letters in Franklin Gothic Medium and Tahoma, which come with Windows.
- Player rankings used for popularity come from community votes on [unduel.com](https://unduel.com).

Please support Jackbox by buying their games: https://www.jackboxgames.com
