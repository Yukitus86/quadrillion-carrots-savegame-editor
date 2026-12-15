<div align="center">

# 🥕 Quadrillion Carrots – Savegame Editor

**Release 1.2 · Windows & Linux / Steam Deck · English & Deutsch**

[![Latest release](https://badgen.net/github/tag/Yukitus86/quadrillion-carrots-savegame-editor?label=release&color=blue)](../../releases/latest)
[![Downloads](https://badgen.net/github/assets-dl/Yukitus86/quadrillion-carrots-savegame-editor/total)](../../releases)
![Windows x64](https://img.shields.io/badge/Windows-x64-0078D6)
![Linux x64](https://img.shields.io/badge/Linux-x64-FCC624)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

Edit money, upgrades, tools, robots, fields, mandrakes and more – on the game's **own in-game map**,
with the game's **own icons and texts**, in a dark futuristic HUD design.

[**⬇ Download (Releases)**](https://github.com/Yukitus86/quadrillion-carrots-savegame-editor/releases/latest) ·
[Deutsch ↓](#-kurzanleitung-deutsch)

![World & map](docs/screenshots/world.jpg)

</div>

---

## Contents

1. [Features](#features)
2. [Download & installation](#download--installation)
3. [First start](#first-start)
4. [Guide – every page explained](#guide--every-page-explained)
5. [Saving & backups](#saving--backups)
6. [Troubleshooting](#troubleshooting)
7. [FAQ](#faq)
8. [Changelog](#changelog)
9. [Building from source](#building-from-source)
10. [Kurzanleitung (Deutsch)](#-kurzanleitung-deutsch)

---

## Features

| | |
|---|---|
| 🗺️ **In-game map** | Every field, sell point, chest, coin pile, target, collectable, gate, teleport stone, robot and your own position – clickable, zoomable, with surface, cave and Forgotten Island layer and the game's fog of war. |
| ⬆️ **All 59 upgrades** | In 14 groups with the game's icons, names and descriptions, values and costs per level. One click sets a level. |
| 🔧 **Tools** | Unlock / equip all 9 tools (incl. the hidden Drone Swarm and the Golden Grenade Launcher) and edit tool statistics. |
| 🤖 **Robots** | Change type, wake up, repair broken robots, show on map, bring to you or teleport yourself next to them. |
| 🌱 **Fields** | Pulled / total / sold per field, grouped by zone, “harvest all” in one click. |
| 🥕 **Creatures & hazards** | Boss fight (Elden Mandrake: health, fight state), mandrakes (state, health, position) and explosive carrots on the map – tame or defuse them. |
| 📊 **Statistics, achievements, game settings** | Lifetime counters, local achievements and *all* values of `Settings.u.json`, even ones the game menu doesn't offer. |
| 🧬 **Expert mode** | The complete object tree of `World.bin` – every single value editable. |
| 💾 **Safe** | Lossless save format handling, automatic backup before every save (last 40 kept), one-click restore. |
| 🌍 **Languages** | English (default) and German, switchable at any time. |

> [!NOTE]
> **No game files are shipped.** Map, icons and texts are read **at runtime from your own installation** of
> Quadrillion Carrots and cached locally. If the game can't be found, the editor still works and shows its own
> generated map and icons.

---

## Download & installation

Go to **[Releases](https://github.com/Yukitus86/quadrillion-carrots-savegame-editor/releases/latest)** and pick your system:

| System | File | Size |
|---|---|---|
| **Windows 10 / 11** | `QuadrillionCarrotsEditor-v1.2-Windows.zip` (contains one `.exe`) | ~53 MB |
| **Linux / Steam Deck** | `QuadrillionCarrotsEditor-v1.2-Linux-x64.tar.gz` | ~40 MB |

Nothing else needs to be installed – .NET is included in the single file.

### Windows

1. Download the `.zip` and extract it anywhere (e.g. your Desktop).
2. Double-click **`QuadrillionCarrotsEditor.exe`**.
3. If Windows SmartScreen shows *“Windows protected your PC”*: click **More info → Run anyway**
   (the file is not code-signed – that is normal for free fan tools).

### Linux / Steam Deck

> [!WARNING]
> The Linux build is the same editor rebuilt with Avalonia. It was tested by running that build on Windows –
> **it has not been run on a real Linux PC or Steam Deck yet.** The automatic backups protect your save; please
> report whether it works.

1. Steam Deck: switch to **Desktop Mode** (Power button → *Switch to Desktop*).
2. Download `QuadrillionCarrotsEditor-v1.2-Linux-x64.tar.gz` and extract it (right-click → *Extract here*), or in a terminal:
   ```bash
   tar -xzf QuadrillionCarrotsEditor-v1.2-Linux-x64.tar.gz
   ./QuadrillionCarrotsEditor
   ```
3. If it doesn't start by double-click: right-click the file → *Properties → Permissions →* tick *Is executable*
   (or `chmod +x QuadrillionCarrotsEditor`).

The editor finds the save inside the game's Proton prefix automatically
(`steamapps/compatdata/5152560/…`) – also for Flatpak and Snap Steam and extra Steam libraries / SD cards.

---

## First start

1. **Close Quadrillion Carrots.** The game writes its save when it quits and would overwrite your edits.
2. Start the editor – it loads your save automatically.
3. The first start reads map, icons and texts from your game installation (a few seconds, only once per game version).

![Overview](docs/screenshots/overview.jpg)

**Top bar:** save folder (click to open it) · **Open** another save folder · **⟳ Reload** (F5) · **EN | DE** language · **Save** (Ctrl+S).
**Bottom bar:** shows whether the game is running and whether you have unsaved changes.

---

## Guide – every page explained

### Overview
Money (with quick buttons +1,000 … +1 billion), inventory (carrots, mandrakes, carrot souls, keys) and one-click
quick actions: *max all upgrades, all tools, all achievements, wake robots, reveal on map, get rich*.

### Upgrades
![Upgrades](docs/screenshots/upgrades.jpg)

- Every upgrade shows the game's icon, name and description, the current value → next value and the cost of the next level.
- **Click a segment** to set the level directly. Clicking the first segment again sets it to 0.
- **Max** per group, **Max everything** for all, filters for tools / player & world / robots.
- *Ultimate* upgrades (orange titles) are unlocked with one click.

### Tools
![Tools](docs/screenshots/tools.jpg)

Unlock tools with the switch, **Equip** chooses the tool you hold when the save loads. Statistics per tool are editable.
Special: the hidden *Golden Grenade Launcher* and the *Beacon* position.

### Robots
![Robots](docs/screenshots/robots.jpg)

Counts and statistics per robot type, and one card per robot: type, sleeping, on map, propeller, broken, position.
**Repair all** fixes every broken robot (new in game update of Dec 12, 2026).
**Bring to me** puts the robot next to you, **Teleport me** puts you next to the robot.

### World & map
![World & map](docs/screenshots/world.jpg)

- **Mouse wheel** zooms, **drag** pans, **Surface / Cave / Forgotten Island** switches the layer, the chips on top show or hide categories
  (with *done / total* counters).
- **Click a pin** → the panel on the right shows details and actions, for example:
  *Harvest fully* for a field, *Unlocked / Locked* for a sell point, *Opened* for a chest, *Collected* for a coin pile.
- **Teleport here** moves your player position next to the selected object (uses the object's height so you land on solid ground).
- **Click a zone name** to reveal or hide that part of the map (fog of war).
- Below the map: all **fields grouped by zone** – edit pulled / total / sold inline, the 📍 button jumps to the field on the map.

![Map close-up](docs/screenshots/map-closeup.jpg)

The *Forgotten Island* layer with boss arena, boss sell points and chests:

![Forgotten Island](docs/screenshots/island.jpg)

### Creatures & hazards
![Creatures](docs/screenshots/creatures.jpg)

Mandrakes and explosive carrots on the map. Colours: blue = sleeping, yellow = screaming, orange = running, pink = escaping, red = dead.
Compact table for state / health / map visibility, **Put all mandrakes to sleep**, **Defuse all explosives**.
Explosive carrot chips: left-click toggles armed/defused, right-click shows it on the map.

**Boss fights** (since the game update of Dec 12, 2026): health, partial damage and fight state of the *Elden Mandrake*.
**1 HP** leaves the boss one hit from defeat – finish it in-game so loot and achievements trigger. **Reset fight** restores full health.

### Statistics · Achievements · Game settings · Expert mode
| | |
|---|---|
| ![Statistics](docs/screenshots/stats.jpg) | ![Achievements](docs/screenshots/achievements.jpg) |
| ![Game settings](docs/screenshots/settings.jpg) | ![Expert mode](docs/screenshots/expert.jpg) |

- **Statistics:** all lifetime counters and the snapshot at the start of the run (New Game+).
- **Achievements:** click a badge to unlock/lock it (local progress file; Steam achievements are reported by the game itself).
- **Game settings:** audio, display, controls and graphics from `Settings.u.json`.
- **Expert mode:** the full `World.bin` object tree. Only change things you understand – backups have your back.

---

## Saving & backups

![Backups](docs/screenshots/backups.jpg)

- **Save** (or **Ctrl+S**) first makes a backup of all three save files, then writes your changes.
- Backups live in `EditorBackups` inside the save folder; the newest **40** are kept.
- **Backups & info → Restore** brings any backup back (your current state is backed up first).
- Unchanged parts of `World.bin` are written back **byte-identical**.

---

## Troubleshooting

<details open>
<summary><b>“Game folder not found – map and icons are generated”</b></summary>

![Game folder missing](docs/screenshots/game-folder-missing.jpg)

The editor looks in every Steam library it can find. If your game is somewhere unusual:
open **Backups & info → Choose game folder…** and select the folder `Quadrillion Carrots`
(the one containing `Quadrillion_Carrots_Data`). When it works, the card turns green:

![Game folder found](docs/screenshots/game-folder.jpg)

Until then the editor uses its own **generated map** (no game graphics) – every editing feature still works:

![Generated map](docs/screenshots/fallback-map.jpg)
</details>

<details>
<summary><b>“No savegame loaded yet”</b></summary>

Click **Open** and choose your save folder:

- **Windows:** `%USERPROFILE%\AppData\LocalLow\OWN IT SOLUTIONS\Quadrillion Carrots`
- **Linux / Steam Deck:** `~/.local/share/Steam/steamapps/compatdata/5152560/pfx/drive_c/users/steamuser/AppData/LocalLow/OWN IT SOLUTIONS/Quadrillion Carrots`

You can pick the folder itself, its `Game` sub folder or `World.bin` directly.
</details>

<details>
<summary><b>My changes are gone after playing</b></summary>

The game was still running while you saved – it overwrites the save when it quits. Close the game, edit, save, then start the game.
If Steam Cloud asks which save to keep, choose the **local** one.
</details>

<details>
<summary><b>Something went wrong – how do I undo?</b></summary>

**Backups & info → Restore** on the backup from before your edit. Or copy the files from `EditorBackups/<date>` back into the save folder by hand.
</details>

<details>
<summary><b>Advanced: environment variables, cache, settings</b></summary>

| What | Windows | Linux |
|---|---|---|
| Override save folder | `QC_SAVE_DIR` | `QC_SAVE_DIR` |
| Override game folder | `QC_GAME_DIR` | `QC_GAME_DIR` |
| Override Steam folder | `STEAM_DIR` | `STEAM_DIR` |
| Graphics cache (safe to delete) | `%LOCALAPPDATA%\QuadrillionCarrotsEditor\GameCache` | `~/.local/share/QuadrillionCarrotsEditor/GameCache` |
| Editor settings | `%APPDATA%\QuadrillionCarrotsEditor\prefs.json` | `~/.config/QuadrillionCarrotsEditor/prefs.json` |
</details>

---

## FAQ

**Is it safe?** The editor never touches anything but the three save files, and always makes a backup first.
**Does it work after a game update?** The save format is read generically; the graphics cache is rebuilt automatically for each game version. If an update changes the asset format, the editor falls back to its own map and icons.
**Achievements on Steam?** Steam achievements are reported by the game, not by this file – the editor only changes the local progress.
**Why does the Windows file have 59 MB?** The .NET runtime is included so you don't need to install anything.

---

## Changelog

**1.2** – Forgotten Island (free expansion of Dec 12, 2026, checked with the game build of Dec 13)
- World map: new *Forgotten Island* layer with the game's own map and fog, next to *Surface* and *Cave*.
- New map objects: boss arena field, 3 boss sell points, 3 chests, 3 coin piles, floating rafts and the boss itself.
- The boss field is now listed under *Forgotten Island* instead of *Without map position*.
- Saves with the new `BalloonBridges` field load and save losslessly.

**1.1** – support for the game update of Dec 12, 2026
- Boss fights (*Elden Mandrake*) on the Creatures page: health, partial damage, awakening / reward state, *1 HP* and *Reset fight*.
- Robots: new *Broken* flag per robot and *Repair all*.
- Map icon renamed by the update is picked up again.
- Saves written by the new game version (new `BossEncounters`, `FallingRafts`, `IsBroken` fields) load and save losslessly; older saves keep working.

**1.0** – first release.

---

## Building from source

Requires the .NET 10 SDK.

```powershell
.\publish.ps1 -Version 1.2
```

Creates `release\v1.2\Windows\…` and `release\v1.2\Linux\…`.
`src/QuadrillionCarrotsEditor` is the Windows (WPF) app; `src/QuadrillionCarrotsEditor.Linux` (Avalonia) shares the
save format code, game data and all pages with it.

---

## 🇩🇪 Kurzanleitung (Deutsch)

1. **Herunterladen:** Unter [Releases](https://github.com/Yukitus86/quadrillion-carrots-savegame-editor/releases/latest) die Windows-`.zip` oder für Linux / Steam Deck die `.tar.gz` laden und entpacken.
2. **Spiel schließen**, dann `QuadrillionCarrotsEditor.exe` starten (SmartScreen: *Weitere Informationen → Trotzdem ausführen*).
3. Oben rechts **EN | DE** auf **DE** stellen – der Editor merkt sich die Sprache.
4. Bearbeiten, mit **Speichern** (Strg+S) sichern – vorher wird automatisch ein Backup angelegt.
5. **Spielordner nicht gefunden?** Unter *Backups & Info → Spielordner wählen…* den Ordner `Quadrillion Carrots` auswählen. Ohne Spielordner läuft alles trotzdem, nur mit selbst generierter Karte.
6. **Rückgängig machen:** *Backups & Info → Wiederherstellen*.

---

<div align="center">

**Release 1.2** · Fan-made tool, not affiliated with OWN IT SOLUTIONS or TryMyGames.
No game files are included – map, icons and texts are read from your own installation at runtime.

</div>
