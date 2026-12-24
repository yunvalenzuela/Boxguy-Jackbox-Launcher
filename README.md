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
| **Vote from phones** | Players scan a QR code, join with a name, suggest what they want from every pack and game, then everyone votes on the list. One veto each per round. No app, no account. |
| **Phone remote** | Scan a QR code and drive the launcher from your phone, like a TV remote or, sideways, a controller. |
| **TV layout** | Controller hints and a slightly bigger full screen for the couch, on by itself when a controller is used. |
| **Game night queue** | Line up to 12 games, or load a ready-made or saved playlist in one click. When a game closes, the next one is offered right away. |
| **Who won?** | Tap the winners after each game, and the recap crowns the champion of the night. |
| **More like this** | After a game the room votes on it, then it suggests similar games that fit the same number of players. |
| **Tonight's recap** | Games played, time spent and the game of the night, as a poster ready to share. |
| **Themes** | 13 looks for the whole launcher, each with its own lettering, buttons, backdrop and sounds. |
| **Play stats** | Time played, most played games, what kinds of games you play, games you have never tried and a play time chart. |
| **Add anything** | Add any pack, game or program with its own cover, description, categories and player count, or let Steam fill them in with one click. |
| **Controller & screen ready** | Xbox and PlayStation button prompts, full navigation and an on-screen keyboard. Resizable for wide, ultrawide and portrait screens. |

## Getting started

**Requirements:**
- Windows 10 or 11, 64-bit
- Microsoft's free [.NET Desktop Runtime 10](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). No need to get it first: if the PC does not have it, the launcher says so when it opens and installs it for you (Microsoft's official installer, about 60 MB; Windows asks for permission).
- Your own installed copies of the Jackbox games
- For phone voting: phones on the same Wi-Fi as the PC

<img src="docs/dotnet-setup.png" width="420" alt="The launcher offering to install .NET 10 on a PC that does not have it">

1. Download `Boxguy-Launcher-for-Jackbox-v1.3.0.exe` from the [**Releases**](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases) page.
2. Put it anywhere you like. It works best in the same folder as your games, but it also finds Steam installs on its own. It is recommended to make a shortcut for your desktop for easy access.
3. Run it. A short welcome tour shows you around, and your packs should show up within a few seconds.
4. If something is missing, open **Settings > Library** and add it, or point **Games folder** in **Settings > General** at where your games live.

> [!TIP]
> **Already on an older version?** From v1.2.0 on, the launcher updates itself in one click. Updating from v1.2.0 to v1.3.0 works the same way: when v1.3.0 opens, it installs .NET 10 if the PC does not have it yet. If you are on v1.1.0 or older, download the newest version by hand this one time and replace the old exe. Your `data` folder stays as it is.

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

Each phone joins with a name, like in a Jackbox game, and the names show under the code on the big screen (click a name twice to remove that phone). The player count follows the phones that join. On the phone, the list can be sorted by most votes, and the game browser sorts by fit, name, pack or length, with a **Fits tonight only** filter.

Everyone gets one **veto** per round: a vetoed game is struck out, cannot win, and its votes go back to their owners. Tap your veto again to take it back.

When the votes are in, **End voting** opens the winner. Still cannot agree? **Pick for us** spins between the suggested games, and it settles ties too.

</div>

![Voting on the big screen](docs/vote.png)

![Voting on a phone](docs/vote-phone.png)

### Line up the night
<div align="justify">

Press <kbd>Ctrl</kbd> + <kbd>Q</kbd> on any game to add it to the queue (up to 12). When a game closes, an **Up next** card offers the next one, so the night keeps moving. Reorder or remove games any time from the queue list: the **QUEUE** button at the bottom left, <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>Q</kbd>, or on a controller, tap the View / Create button (or go down past the last row of tiles). On a controller, hold <kbd>X</kbd> to queue a game.

**Playlists** sit at the top of the queue card. Four are made fresh each time from your library and history: **Warm up** (three short games), **Mixed night** (about an hour and a half, never the same category twice in a row), **Forgotten favorites** (played a few times, but not in three weeks) and **Big group** (8 players or more). **Save this queue** keeps the current queue by name, so a favorite night is one click away next time.

</div>

![The queue and the Up next card](docs/queue.png)

### Who won?
<div align="justify">

After a game, if phones joined the vote with names, a small card at the bottom left asks who won. Tap one name, or several for a team or a tie, and **+ Round** for every extra match played in the same session. Each win is a point, and **Tonight's recap** crowns the champion of the night. The launcher cannot see inside a game, so results are only what you tap, and the card never gets in the way: skip it or let it fade.

</div>

![The Who won? card after a game, next to the Up next card](docs/who-won.png)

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

**TV layout** shows controller hints at the bottom and, at full screen, makes everything a touch bigger. On **Auto** (Settings, General) it turns on by itself as soon as a controller or the phone remote is used, and off again after a click or a key press. **Always** and **Never** are there too.

**Phone remote**: turn it on in Settings, General, and point at it for a QR code. A phone on the same Wi-Fi that scans it opens the remote and connects in one go; or open the address shown there (like `192.168.1.20/r`) and type the 4-digit code once. Upright, the phone is a TV remote: a ring to move around with **OK** in the middle, **Back**, **Favorite** and **Surprise**, **Packs** and **Games**, and **Queue**, **Settings**, **Recap** and **Controls**. Sideways, it is a controller, and its search box searches in the launcher. The voting and remote pages use port 80 when it is free, so the address needs no port number; otherwise they fall back to 8737. Two more tabs skip the moving around: **Games** lists every game with search and pack filters, and tapping one plays it right away or adds it to the queue; **Queue** shows the queue in order, to play, move up or down, remove or clear, plus the lobby music (on or off, volume, and the next track of your own mix).

**Your own music mix**: drop `.mp3` or `.m4a` tracks (or any other kind Windows plays) into the `data\music` folder, or pick several files at once with **Launcher music > Choose** in Settings, General, which copies them there. The launcher then plays them as its lobby music, shuffled, one after another. **Shuffle** turns the random order on or off, and **Next** skips a track; right-clicking the music button in the header or pressing **Ctrl+N** skips too. Empty the folder to get the built-in music back.

**Show on Discord** (Settings, General) shows on your Discord profile when you are picking a game or voting in the launcher, and the game and pack you are playing while a game runs. It is on from the start and can be turned off there. It needs the Discord app running on the same PC, and finds Discord within about 30 seconds if Discord is opened after the launcher.

</div>

![The controls list](docs/controls.png)

![The phone remote: the remote, the Games tab, a game picked, the Queue tab, and sideways as a controller](docs/phone-remote.png)

![Pointing at Phone remote in Settings shows a QR code to connect a phone](docs/remote-qr.png)

![The TV layout, with controller hints at the bottom](docs/tv-layout.png)

### Always up to date
<div align="justify">

Each time it opens, the launcher checks GitHub for a newer version. If a new version ever fails to start, the previous one is put back by itself. If there is one, it shows the highlights of what changed, then downloads it, checks it and restarts in one click. After updating, **What's new?** in **Help** shows those highlights again. Your settings and history stay. You can turn the check off in **Settings**.

New Jackbox packs can be recognized without a new version: the launcher also downloads a small, signed game list from this repository, and ignores any list that is not signed with the key of the launcher.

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
- **The first bullet points of the notes:** the first 7 lines that start with `- ` become the highlights. The update card shows the first 4, and **What's new?** shows all 7. Write them as `- **Name**: one short line`. **What's new?** shows the name in bold with the line under it. Keep each line short, so it fits on one line in the cards.
- **The attached exe:** the update downloads the `.exe` attached to the release (`out\Boxguy Launcher for Jackbox.exe` from `build.bat`, renamed to `Boxguy-Launcher-for-Jackbox-vX.Y.Z.exe`). Without one, the card points to the release page instead.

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
  PhoneVoting.cs          the QR code and the small web server phones talk to (voting and the phone remote)
  Discord.cs              Show on Discord, through the Discord app on the same PC
  GameList.cs             the signed game list downloaded from this repository
  SteamPlaytime.cs        reading Steam's own play time for the packs
  GameArt.cs, Native.cs, Windows.cs, Program.cs  Game artwork, Windows calls, small windows, start
assets/                   icon, splash art, pack covers, fonts and music, all packed into the exe
docs/                     the pictures used in this page
  Web.cs                  the shared web client for every download
Boxguy.csproj             project file for the .NET SDK
build.bat                 one-click build on Windows
gamelist.json, .sig       packs the launcher learns about without a new version, and their signature
tests/                    automated checks (run-tests.cmd)
tools/sign-gamelist.ps1   signs gamelist.json (the private key never goes in this repository)
tools/starter/            the starter: the exe that is released. It checks for .NET 10 (and installs it), then runs the launcher it carries
```

#### Show on Discord for your own build

Discord shows a program by the name of an application made in the [Discord Developer Portal](https://discord.com/developers/applications). Put its application id in `DefaultAppId` in `src/Discord.cs`, or in a file named `discord.txt` in the `data` folder, and upload an image called `boxguy` under Rich Presence, Art Assets, for the picture.

#### Publishing a game list

Add the new pack to `gamelist.json` in the same shape as the packs built into `Data.cs`, raise its `Version` (a date like `2026.12.20`), then sign it with `tools\sign-gamelist.ps1 -Key path\to\boxguy-gamelist-key.xml` and commit both `gamelist.json` and `gamelist.sig`. Every copy of the launcher from v1.3 on picks it up the next time it opens.

### Build on Windows

1. Install the free **.NET 10 SDK** (or newer) from [dotnet.microsoft.com/download](https://dotnet.microsoft.com/download).
2. Download or clone this repository:
   ```bash
   git clone https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher.git
   ```
3. Double-click `build.bat`, or run this in the repository folder:
   ```bash
   dotnet publish Boxguy.csproj -c Release -o out\app
   dotnet build tools\starter\Starter.csproj -c Release -o out
   ```
4. The exe is at `out\Boxguy Launcher for Jackbox.exe`. Copy it anywhere and run it.

**How the exe is put together.** The launcher is built for .NET 10 (`out\app`). A program for .NET 10 cannot start on a PC without .NET 10, so it could never check for it or install it by itself. So the released exe starts out as a small **starter** (`tools/starter`), made for the .NET Framework that every Windows 10 and 11 PC already has, with the .NET 10 launcher packed inside. On its first start (a new download, or the first start after an update), it checks for .NET 10 and offers to install it if missing, then steps aside: the launcher takes over its file name and opens. From then on the exe *is* the launcher, with nothing in between. (Only in a folder that cannot be changed does the starter stay, keeping the launcher in `data\app`.) Still one small file, about 5 MB, without the .NET runtime inside. The launcher also runs on newer .NET when 10 is missing.

**Screenshots.** Press **Ctrl+Shift+F12** in the launcher to save a picture of it to `data\shots`, exactly as it is on screen, with the box guy and a plain dark background. The pictures in `docs` are made this way.

*The first build downloads the needed packages from NuGet, so it needs the internet once. Visual Studio is not needed. The same command works on Linux and macOS too (the exe still runs on Windows only).*

</details>

<details>
<summary><strong>Troubleshooting</strong></summary>

All logs are in the `data` folder next to the exe.

| Problem | What to try |
| :--- | :--- |
| **A game opens its pack menu instead of the game** | Check `data\games_found.txt` to see which game folders were matched. |
| **Phones cannot open the voting page** | Make sure the phones are on the same Wi-Fi as the PC (not a guest network). If Windows asks whether to allow the launcher on the network, allow it on private networks. |
| **".NET 10 could not be installed"** | Click **Open the site**, get the free **.NET Desktop Runtime 10 (x64)** from Microsoft, install it, and open the launcher again. On a school or work PC, installing may need whoever runs that PC. |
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
- **Nunito**, the font of the phone pages, is by The Nunito Project Authors, under the SIL Open Font License (`assets/fonts/licenses/LICENSE-nunito.txt`).
- **Theme lettering:** Press Start 2P, Share Tech Mono, Monocraft, Inter, Josefin Sans and Bebas Neue, free fonts by their authors under the SIL Open Font License, and Schoolbell, under the Apache License 2.0. Each license, with its authors, is in `assets/fonts/licenses`. Inter (ExtraBold, named Boxguy Inter) and Josefin Sans (Bold, named Midnight Deco, since Josefin Sans is a Reserved Font Name) are included as fixed cuts of their variable fonts, and Monocraft as a subset of the letters the launcher uses. The XP theme letters in Franklin Gothic Medium and Tahoma, which come with Windows.
- Player rankings used for popularity come from community votes on [unduel.com](https://unduel.com).

Please support Jackbox by buying their games: https://www.jackboxgames.com
