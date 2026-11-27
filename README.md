# Boxguy: The Jackbox Party Pack Complete Collection Launcher (unofficial)

**Boxguy: an unofficial launcher for Jackbox Party Packs and standalone Jackbox games. Launch any game directly, filter by player count, controller support.**

Boxguy is a small fan-made launcher that puts every Jackbox Party Pack and standalone Jackbox game you have installed into one place, so you can jump straight into the game you want instead of opening a pack and scrolling its menu. Made for myself and as a .NET / C# learning project, so it is not trying to replace the official Megapicker (see [why this exists](#why-this-exists-when-the-megapicker-does)).

> **Fully portable.** One exe, no installer. Drop it next to your games (on your PC, an external drive or a USB stick) and run it. It finds the games around it and keeps its settings in a `data` folder beside itself.

> **Not affiliated with or endorsed by Jackbox Games.** This is a non-commercial hobby project made for fun. It contains no game files: you need your own installed copies of the games.

![The Games view with the Good for tonight row](docs/screenshots/hero.png)

## Features

- **One library for everything.** All your packs and standalone games (Drawful 2, Quiplash, Fibbage XL, Fakin It XL, Survey Scramble, Trivia Murder Party 3, the YOU DON'T KNOW JACK volumes and more) in one grid.
- **Launch straight into a game.** Pick Quiplash 3 and it starts Quiplash 3, not the Party Pack 7 menu.
- **Packs view and Games view.** Browse by pack, or see every single game at once.
- **Filters that matter on game night.**
  - Player count (only games that fit how many people are in the room)
  - Categories: drawing, trivia, deception, writing, sound and more
  - Sort by popularity, pack, category or name
  - Favorites and Recent
- **Good for tonight.** A row of five picks at the top of the Games view. The picks fit your player count, skip what you played lately, lean towards well-liked games and change every time you open the launcher. Turn it on in **Settings > General**.
- **Surprise me.** Cannot decide? Let it pick.
- **Finds your games by itself.** It scans Steam libraries and the folders next to the launcher, and notices new installs while it is open. Anything it is unsure about waits for you to confirm.
- **Works with or without Steam.** Steam installs are found on their own, and copies that do not use Steam work too: point it at the folder they are installed in.
- **Add anything.** Add a pack or game by hand, give it a cover, a description, categories, player count and length.
- **Controller support.** Xbox and PlayStation button prompts, full navigation, an on-screen keyboard.
- **Any screen.** Windowed or full screen, resizable, works on wide, ultrawide and portrait screens.
- **Portable, single file.** One exe, nothing to install. It runs on its own wherever your games are, and your settings travel with it in a `data` folder next to it.

## A quick tour

### Every game in one place
Switch between **Packs** (one tile per pack) and **Games** (every game from every pack). Standalone games sit right beside the packs.

| Packs view | Games view |
|---|---|
| ![Packs view](docs/screenshots/packs-view.png) | ![Games view](docs/screenshots/games-view.png) |

### Straight into the game
Open a pack and pick a game from its list. The launcher starts the pack right into that game, skipping the pack menu.

![A pack page with its game list](docs/screenshots/pack-page.png)

### Good for tonight
Five picks at the top of the Games view, chosen for your player count and changed every time you open the launcher. Off by default: turn it on in Settings.

![The Good for tonight row](docs/screenshots/good-for-tonight.png)

### Filters for game night
Set how many people are playing, pick categories, and sort by popularity, pack, category or name.

![Player count and category filters](docs/screenshots/filters.png)

### Surprise me
Cannot decide? It spins through the tiles and lands on one for you.

![Surprise me picking a game](docs/screenshots/surprise-me.gif)

### Make it yours
Right-click any pack or game to change its name, picture, description, categories, player count and length. Packs and games found by the scanner wait in the Library until you add them.

| Edit a game | Library |
|---|---|
| ![Editing a game](docs/screenshots/edit-game.png) | ![The Library in Settings](docs/screenshots/library.png) |

> **Fun fact:** it is called a Jackbox launcher, but it does not really care what you put in it. Add any game (or any program) in **Settings > Library**, give it a cover and some categories, and it sits right next to your Party Packs.

| Your own game on the shelf | With its own details |
|---|---|
| ![A non-Jackbox game added next to the Party Packs](docs/screenshots/any-game.png) | ![The hover card of an added game, with categories, players and length](docs/screenshots/any-game-card.png) |

### Made for the couch too
Full controller support with Xbox or PlayStation prompts, and a controls list a button press away.

![The controls list](docs/screenshots/controls.png)

### Any screen
Windowed or full screen, resizable, and laid out for wide, ultrawide and portrait screens.

| Ultrawide | Portrait |
|---|---|
| ![Ultrawide screen](docs/screenshots/ultrawide.png) | ![Portrait screen](docs/screenshots/portrait.png) |

## Requirements

- Windows 10 or 11 (64-bit recommended)
- .NET Framework 4.5 or newer (already included in Windows 10 and 11)
- Your own installed copies of the Jackbox games

## Getting started

1. Download `Boxguy Launcher for Jackbox.exe` from the [Releases](../../releases) page.
2. Put it anywhere you like. It works best in the same folder as your games, but it also finds Steam installs on its own.
3. Run it. Your packs should show up within a few seconds.
4. If something is missing, open **Settings > Library** and add it, or point **Games folder** in **Settings > General** at where your games live.

## Portable by design

Boxguy does not need to be installed and does not depend on Steam being installed.

- **Put it next to your games.** Place the exe in the folder that holds your Jackbox games (or any folder above them) and it finds them on its own, up to 7 folders deep.
- **Take it anywhere.** Copy that folder to an external drive or USB stick, plug it into another Windows PC and run it. Your favorites, edits, history and covers come along.
- **Everything stays in one place.** Settings, logs and downloaded covers are saved in a `data` folder beside the exe. Nothing is written to the registry.
- **Steam is a bonus, not a requirement.** If Steam is installed, it also finds games in your Steam libraries.

A few small exceptions: if the exe sits in a folder Windows does not let it write to (like Program Files), it saves its `data` folder in your user profile instead. The built-in music is unpacked to Windows' temp folder while it plays.

## Controls

| Action | Keyboard and mouse | Controller |
|---|---|---|
| Open or play | Enter | A |
| Back | Esc | B |
| Packs or games | Tab | LT / RT |
| Search | Just start typing | Click either stick |
| Settings | Ctrl + , | SELECT (tap) |
| Edit a pack or game | Right-click | SELECT (hold) |
| Surprise me | Ctrl + R | Y |
| Favorite | Click the heart | X |
| Next or previous pack | Page Up / Page Down | LB / RB |
| Full screen | F11 | START (tap) |
| Bigger or smaller tiles | Ctrl + / Ctrl - (Ctrl + 0 resets) | Hold LB, right stick up or down |
| All controls | F1 | START (hold) |

## How it finds games

- **Steam:** it reads Steam's own install records (`appmanifest` files) in every Steam library on the PC.
- **Folders:** it searches the games folder (up to 7 levels deep) for pack and game exes.
- **Known titles:** packs and standalone Jackbox games are recognised by their Steam ID or their name and added on their own. Anything else it finds is listed in **Settings > Library** for you to add or ignore.
- **Direct launch:** inside each pack it matches the game folders to game names (Jackbox uses code names like `AwShirt` for Tee K.O.) and starts the pack straight into that game.

## Building from source

### What is in this repository

```
src/Launcher.cs           the whole launcher (C#, Windows Forms, GDI+)
assets/                   icon, splash art, pack covers, fonts and music, all packed into the exe
Boxguy.csproj             project file for the .NET SDK
build.bat                 one-click build on Windows
build.sh                  build on Linux or macOS
```

### Build on Windows

1. Install the free **.NET SDK** (version 8 or newer) from https://dotnet.microsoft.com/download
2. Download or clone this repository.
3. Double-click `build.bat`, or run this in the repository folder:
   ```
   dotnet build Boxguy.csproj -c Release -o out
   ```
4. The exe is at `out\Boxguy Launcher for Jackbox.exe`. Copy it anywhere and run it.

The first build downloads a small reference package from NuGet, so it needs the internet once. Visual Studio is not needed.

### Build on Linux or macOS

Install Mono (it includes the `mcs` compiler), then run `./build.sh`. The exe it makes is a normal Windows exe.

### Changing the name

The title, the small line above it and the footer are three lines at the top of `src/Launcher.cs`, in `class Branding`.

## Troubleshooting

All logs are in the `data` folder next to the exe.

| Problem | What to try |
|---|---|
| A game opens its pack menu instead of the game | Check `data\games_found.txt` to see which game folders were matched |
| Animations feel slow | Turn on **Less motion** in Settings. The launcher also switches to lighter effects on its own on slow PCs |
| Something is drawn wrong | Start it with `set JBPL_OLDPAINT=1 && "Boxguy Launcher for Jackbox.exe"` and open an issue |
| Want timing details for a bug report | Start it with `set JBPL_PROFILE=1 && "Boxguy Launcher for Jackbox.exe"`, then attach `data\startup.log` |

## Why this exists when the Megapicker does

Honestly? It does not need to. Jackbox already has an official launcher, [The Jackbox Megapicker](https://jackboxgames.com/the-jackbox-megapicker), and it is free, made by the people who make the games, and better supported than this will ever be. If you have the games on Steam, use that.

This started as something I made for myself, and as a way to experiment with .NET and C#. I built it with help from Claude, while I handled the ideas, the testing and the decisions on what stayed. Along the way I learned how a custom-drawn interface works in Windows Forms and GDI+, plus frame pacing, controller input and finding installed games. It grew because it was fun to keep adding to.

A few things it does differently, simply because I wanted them for my own setup:

- It works with installs that are not from Steam
- It does not need an account or an internet connection
- It is one small exe instead of a full app
- It can launch other games you add yourself

Expect rough edges. It is a personal project, tested mostly on my own PC.

## Credits

- **Jackbox Games, Inc.** made every game this launcher opens. "Jackbox", "The Jackbox Party Pack", all game names, logos, pack cover art and descriptions of their games belong to Jackbox Games, Inc. They are used here only to identify the games, in a free, non-commercial fan project, which I believe falls under fair use. If you are from Jackbox Games and want anything changed or removed, please open an issue and I will do it.
- **Background music:** the Fibbage 3 lobby music from The Jackbox Party Pack 4, by Jackbox Games, Inc.
- **Supria Sans** is a typeface by Hoftype.
- Player rankings used for popularity come from community votes on unduel.com.

Please support Jackbox by buying their games: https://www.jackboxgames.com

## License

Code: MIT (see `LICENSE`).
Everything listed under Credits belongs to its owners and is not covered by this license.
