<div align="center">
  <img src="docs/screenshots/boxguy.png" alt="Boxguy Logo" width="150" />
  <h1>Boxguy Launcher for The Jackbox Party Pack</h1>
  <p><strong>Boxguy: an unofficial launcher for Jackbox Party Packs and standalone Jackbox games.<br>Launch any game directly, filter by player count, controller support.</strong></p>

  <p>
    <a href="https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases"><img src="https://img.shields.io/github/v/release/yunvalenzuela/Boxguy-Jackbox-Launcher?label=Download&style=for-the-badge&color=2EA44F" alt="Download Latest Release" /></a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20(Linux%2FmacOS%20untested)-0078D6?style=for-the-badge&logo=windows" alt="Platform: Windows 10/11" />
    <img src="https://img.shields.io/badge/Install-Portable%20Single%20EXE-F5A623?style=for-the-badge" alt="Portable Single EXE" />
  </p>

<p>
    <a href="#getting-started">Getting Started</a> &bull;
    <a href="#a-quick-tour">Quick Tour</a> &bull;
    <a href="#controls">Controls</a> &bull;
    <a href="#technical-details--building">Build from Source</a> &bull;
    <a href="#why-this-exists-when-the-megapicker-does">Why This Exists</a>
  </p>

  <br />

  <img src="docs/screenshots/hero.gif" alt="The Games view with the Good for tonight row" />
</div>

<br />

<div align="justify">

Boxguy is a small fan-made launcher that puts every Jackbox Party Pack and standalone Jackbox game you have installed into one place, so you can jump straight into the game you want instead of opening a pack and scrolling its menu.

Made for myself and as a .NET / C# learning project, so it is not trying to replace the official Megapicker (see [why this exists](#why-this-exists-when-the-megapicker-does)).

</div>

> [!TIP]
> **Fully portable.** One exe, no installer. Drop it next to your games (on your PC, an external drive or a USB stick) and run it. It finds the games around it and keeps its settings in a `data` folder beside itself.

> [!NOTE]
> **Not affiliated with or endorsed by Jackbox Games.** This is a non-commercial hobby project made for fun. It contains no game files: you need your own installed copies of the games.

## Highlights

| Feature | What it does |
| :--- | :--- |
| **One library for everything** | All your packs and standalone games (*Drawful 2*, *Quiplash*, *Fibbage XL*, *Fakin It XL*, *Survey Scramble*, *Trivia Murder Party 3*, the *YOU DON'T KNOW JACK* volumes and more) in one grid. |
| **Launch straight into a game** | Pick *Quiplash 3* and it starts *Quiplash 3*, not the Party Pack 7 menu. |
| **Game night filters** | Filter by player count, categories (drawing, trivia, deception, writing, sound and more), Favorites, Recent, or sort by popularity, pack, category or name. |
| **Smart picks** | **Good for tonight** curates five fresh picks on launch matching your player count; **Surprise me** spins through the tiles and picks for you. |
| **Finds your games by itself** | Scans Steam libraries and nearby folders automatically, notices new installs while open, and queues anything unsure for confirmation. |
| **Add anything** | Add any pack, game, or program by hand with a custom cover, description, categories, player count and length. |
| **Controller & screen ready** | Xbox and PlayStation button prompts, full navigation, and an on-screen keyboard. Resizable for wide, ultrawide and portrait screens. |
| **Smooth on the graphics card** | Everything is drawn with Direct2D on your GPU, so it runs at your monitor's full refresh rate, even in full screen. PCs without a graphics card use the processor instead. |
| **Play stats** | Time played, most played games, what kinds of games you play, games you have never tried and a 30 day chart. |
| **Back up and restore** | Your favorites, history, stats, edits and settings in one small file, ready for a new PC or a reinstall. |
| **Skip game intro** | Optionally skips the Jackbox Games logo video when a pack starts. |
| **Hide games** | Keep single games out of the Games view, search and picks without removing anything. |
| **Interactive Boxguy** | The Boxguy peeking over the top of the layout is not just static art: he is interactive. |
| **Portable, single file** | One exe, nothing to install, nothing written to the registry. Your settings travel with it in a `data` folder next to it. |

## Getting started

**Requirements:**
- Windows 10 or 11 (64-bit recommended) with .NET Framework 4.5 or newer (already included in Windows 10 and 11)
- Your own installed copies of the Jackbox games
- *(Linux and macOS executables can also be exported from the source code, though they are currently untested.)*

1. Download `Boxguy Launcher for Jackbox.exe` from the [**Releases**](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/releases) page.
2. Put it anywhere you like. It works best in the same folder as your games, but it also finds Steam installs on its own.
3. Run it. Your packs should show up within a few seconds.
4. If something is missing, open **Settings > Library** and add it, or point **Games folder** in **Settings > General** at where your games live.

## A quick tour

> [!TIP]
> **Psst, Boxguy is interactive!** The guy peeking out of the box in the layout is not just there for decoration. Try interacting with him while you browse.

### Every game in one place
<div align="justify">

Switch between **Packs** (one tile per pack) and **Games** (every game from every pack). Standalone games sit right beside the packs.

</div>

#### Packs view
![Packs view](docs/screenshots/packs-view.gif)

#### Games view
![Games view](docs/screenshots/games-view.gif)

### Straight into the game
<div align="justify">

Open a pack and pick a game from its list. The launcher starts the pack right into that game, skipping the pack menu.

</div>

![A pack page with its game list](docs/screenshots/pack-page.gif)

### Good for tonight
<div align="justify">

A row of five picks at the top of the Games view. The picks fit your player count, skip what you played lately, lean towards well-liked games and change every time you open the launcher. *(On by default: turn it off in **Settings > General > Your games**.)*

</div>

![The Good for tonight row](docs/screenshots/good-for-tonight.png)

### Filters for game night
<div align="justify">

Set how many people are playing, pick categories, and sort by popularity, pack, category or name.

</div>

![Player count and category filters](docs/screenshots/filters.gif)

#### Recent
<div align="justify">

**Recent** lines up what you played last, with when you played it and for how long under each pack and game.

</div>

![The Recent view](docs/screenshots/recent.png)

### Surprise me
<div align="justify">

Cannot decide? It spins through the tiles and lands on one for you.

</div>

![Surprise me picking a game](docs/screenshots/surprise-me.gif)

### Make it yours
<div align="justify">

Right-click any pack or game to change its name, picture, description, categories, player count and length, or to hide it from the Games view. Packs and games found by the scanner wait in the Library until you add them.

</div>

![The Library in Settings](docs/screenshots/library.gif)

> [!TIP]
> **Fun fact:** It is called a Jackbox launcher, but it does not really care what you put in it. Add any game (or any program) in **Settings > Library**, give it a cover and some categories, and it sits right next to your Party Packs.

#### Your own game on the shelf
![A non-Jackbox game added next to the Party Packs](docs/screenshots/any-game.gif)

#### With its own details
![The hover card of an added game, with categories, players and length](docs/screenshots/any-game-card.gif)

### Play stats and backups
<div align="justify">

**Settings > Stats** shows how much you have played, your most played games, which categories you play the most, installed games you have never tried (the community favorites first) and a chart of the last 30 days. Everything stays on your PC.

**Back up** saves one small file with your favorites, history, stats, game edits, hidden games, added packs and settings. **Restore** loads it on another PC or after a reinstall. Before replacing anything, the launcher keeps a copy of what you have in its `data` folder, so a restore can always be undone.

</div>

![The Stats page with Back up and Restore](docs/screenshots/stats.png)

### Skip the intro
<div align="justify">

Turn on **Skip game intro** in **Settings > General** and the Jackbox Games logo video no longer plays when a pack starts. The video file is only moved aside while the pack runs and is put back when it closes, so your game files stay as they are.

</div>

### Smooth at any size
<div align="justify">

With **Hardware acceleration** (on by itself when a graphics card is found) the launcher is drawn by your GPU, so it keeps up with your monitor's refresh rate even in full screen. Press <kbd>F11</kbd> for full screen, drag any edge to resize, or drag the window to the top of the screen for full screen and to a side to fill that half. The layout adapts to wide, ultrawide and portrait screens.

</div>

![Full screen and resizing the window](docs/screenshots/fullscreen-resize.gif)

### Made for the couch too
<div align="justify">

Full controller support with Xbox or PlayStation prompts, and a controls list a button press away.

</div>

![The controls list](docs/screenshots/controls.gif)

## Portable by design

<div align="justify">

Boxguy does not need to be installed and does not depend on Steam being installed.

</div>

- **Put it next to your games.** Place the exe in the folder that holds your Jackbox games (or any folder above them) and it finds them on its own, up to 7 folders deep.
- **Take it anywhere.** Copy that folder to an external drive or USB stick, plug it into another Windows PC and run it. Your favorites, edits, history and covers come along.
- **Everything stays in one place.** Settings, logs and downloaded covers are saved in a `data` folder beside the exe. Nothing is written to the registry.
- **Steam is a bonus, not a requirement.** If Steam is installed, it also finds games in your Steam libraries.

<div align="justify">

*A few small exceptions: if the exe sits in a folder Windows does not let it write to (like `Program Files`), it saves its `data` folder in your user profile instead. The built-in music is unpacked to the Windows temp folder while it plays. **Skip game intro** renames one video file inside a pack folder while that pack runs, then names it back.*

</div>

## Controls

| Action | Keyboard and mouse | Controller |
| :--- | :--- | :--- |
| **Open or play** | <kbd>Enter</kbd> | <kbd>A</kbd> |
| **Back** | <kbd>Esc</kbd> | <kbd>B</kbd> |
| **Favorite** | Click the heart | <kbd>X</kbd> |
| **Surprise me** | <kbd>Ctrl</kbd> + <kbd>R</kbd> | <kbd>Y</kbd> |
| **Packs or games** | <kbd>Tab</kbd> | <kbd>LT</kbd> / <kbd>RT</kbd> |
| **Next or previous pack** | <kbd>Page Up</kbd> / <kbd>Page Down</kbd> | <kbd>LB</kbd> / <kbd>RB</kbd> |
| **Search** | *Just start typing* | Click either stick |
| **Bigger or smaller tiles** | <kbd>Ctrl</kbd> + <kbd>+</kbd> / <kbd>-</kbd> (<kbd>Ctrl</kbd> + <kbd>0</kbd> resets) | Hold <kbd>LB</kbd>, right stick up or down |
| **Edit a pack or game** | Right-click | <kbd>SELECT</kbd> (hold) |
| **Settings** | <kbd>Ctrl</kbd> + <kbd>,</kbd> | <kbd>SELECT</kbd> (tap) |
| **Full screen** | <kbd>F11</kbd> | <kbd>START</kbd> (tap) |
| **All controls** | <kbd>F1</kbd> | <kbd>START</kbd> (hold) |

## Technical details & Building

<details>
<summary><strong>How it finds games</strong></summary>

- **Steam:** It reads Steam's own install records (`appmanifest` files) in every Steam library on the PC.
- **Folders:** It searches the games folder (up to 7 levels deep) for pack and game exes.
- **Known titles:** Packs and standalone Jackbox games are recognised by their Steam ID or their name and added on their own. Anything else it finds is listed in **Settings > Library** for you to add or ignore.
- **Direct launch:** Inside each pack it matches the game folders to game names (Jackbox uses code names like `AwShirt` for Tee K.O.) and starts the pack straight into that game.

</details>

<details>
<summary><strong>How it draws</strong></summary>

- **Graphics card first:** every shape, picture and piece of text is drawn with Direct2D on the GPU, called straight through its COM interfaces, so the exe needs no extra libraries. Text and tile pictures are made once and kept on the card.
- **Processor fallback:** on a PC without a graphics card (or with **Hardware acceleration** turned off) the same drawing code runs on GDI+ instead.
- **Only what changed:** when little is moving, only the changed parts of the window are redrawn, and frames are paced to the monitor's refresh rate.
- **Safety net:** if drawing on the card fails or crashes, the launcher switches back to the processor on its own.

</details>

<details>
<summary><strong>Building from source</strong></summary>

### What is in this repository

```text
src/Launcher.cs           the whole launcher (C#, Windows Forms, Direct2D with a GDI+ fallback)
assets/                   icon, splash art, pack covers, fonts and music, all packed into the exe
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

### Build on Linux or macOS

Install Mono (it includes the `mcs` compiler), then run `./build.sh`. The source code can also export an executable for Linux and macOS, though builds on those platforms are currently untested.

### Changing the name

The title, the small line above it and the footer are three lines at the top of `src/Launcher.cs`, in `class Branding`.

</details>

<details>
<summary><strong>Troubleshooting</strong></summary>

All logs are in the `data` folder next to the exe.

| Problem | What to try |
| :--- | :--- |
| **A game opens its pack menu instead of the game** | Check `data\games_found.txt` to see which game folders were matched. |
| **Animations feel slow** | Make sure **Hardware acceleration** is on in **Settings > General**. On a PC without a graphics card, turn on **Fewer animations**. The launcher also switches to lighter effects on its own on slow PCs. |
| **Something is drawn wrong** | Turn **Hardware acceleration** off (or press <kbd>Ctrl</kbd> + <kbd>Shift</kbd> + <kbd>G</kbd> to compare) and [open an issue](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/issues) with a screenshot of each. |
| **A pack misbehaves with Skip game intro** | Turn **Skip game intro** off. The logo video is put back right away, and again on the next start if anything went wrong. |
| **Want timing details for a bug report** | Start it with `set JBPL_PROFILE=1 && "Boxguy Launcher for Jackbox.exe"`, then attach `data\startup.log`. |

</details>

## Why this exists when the Megapicker does

<div align="justify">

Honestly? It does not need to. Jackbox already has an official launcher, [The Jackbox Megapicker](https://jackboxgames.com/the-jackbox-megapicker), and it is free, made by the people who make the games, and better supported than this will ever be. If you have the games on Steam, use that.

This started as something I made for myself, and as a way to experiment with .NET and C#. I built it with help from Claude, while I handled the ideas, the testing and the decisions on what stayed. Along the way I learned how a custom-drawn interface works in Windows Forms and GDI+, then moved the drawing to the graphics card with Direct2D, plus frame pacing, controller input and finding installed games. It grew because it was fun to keep adding to.

</div>

A few things it does differently, simply because I wanted them for my own setup:

- It works with installs that are not from Steam
- It does not need an account or an internet connection
- It is one small exe instead of a full app
- It can launch other games you add yourself

Expect rough edges. It is a personal project, tested mostly on my own PC.

## Credits

- **Jackbox Games, Inc.** made every game this launcher opens. "Jackbox", "The Jackbox Party Pack", all game names, logos, pack cover art and descriptions of their games belong to Jackbox Games, Inc. They are used here only to identify the games, in a free, non-commercial fan project, which I believe falls under fair use. If you are from Jackbox Games and want anything changed or removed, please [open an issue](https://github.com/yunvalenzuela/Boxguy-Jackbox-Launcher/issues) and I will do it.
- **Background music:** the Fibbage 3 lobby music from The Jackbox Party Pack 4, by Jackbox Games, Inc.
- **Supria Sans** is a typeface by Hoftype.
- Player rankings used for popularity come from community votes on [unduel.com](https://unduel.com).

Please support Jackbox by buying their games: https://www.jackboxgames.com
