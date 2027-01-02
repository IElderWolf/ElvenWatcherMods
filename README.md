# Elven Watcher Mods

A set of 10 mods for Elven Watcher with a Windows launcher: new skills, 24 outfits, hair colours and quality-of-life features. The mods are in English and Russian.

**[Download the launcher](https://github.com/IElderWolf/ElvenWatcherMods/releases/latest/download/ElvenWatcherLauncher.exe)** · [All releases](https://github.com/IElderWolf/ElvenWatcherMods/releases)

## Installation

1. Download and run the launcher. No token or GitHub account is needed.
2. Check the path to the game and close the game.
3. Press "Проверить обновления" (Check for updates).
4. Start the game from the launcher or through Steam.

The launcher itself is in Russian for now. The first installation downloads about 1.4 GB. BepInEx is included.

## Updating

The launcher looks for a new version when it starts and downloads only the mods and outfits that have changed. The game also tells you about updates in its main menu.

- Your settings are kept.
- Replaced files are copied to `ElvenWatcherMods-backup` in the game folder.
- You need launcher 1.2. Versions 1.0 and 1.1 cannot install v1.5.0 or later.

## Language

Since v1.6.0 the mods start in English. To switch to Russian, press F8 and then the button in the bottom right corner. No restart is needed.

## Balance

Since v1.6.0, all multipliers and other changes to the game's own numbers are off on a first installation. Turn on what you want in the F8 menu:

- experience, gold, resources, and attribute, skill and talent points
- number of monsters, chance of statuettes, traits of caught monsters
- range of the bow and the sword, taming cooldown, partner limit and upkeep
- free respec, and a stopped expedition timer

More monsters mean more load. If the game slows down in fights, lower their number in F8 → "Loot".

## What is inside

| Mod | What it does |
|---|---|
| ElvenWatcherTweaks | New skills, skill keys 1–5, F8 menu, multipliers, partner editor, creature tracker |
| HeroineOutfits | 24 outfits and hair colours |
| WardrobePages | Pages in the outfit window |
| MenuHeroine | The chosen outfit in the main menu, redrawn sprites |
| SceneOutfits | Outfit and hair colour in scenes |
| HeroineLowHealth, ExtraHeroineSprites, PortraitHairFix | Outfit and hair colour on the remaining sprites and portraits |
| SwordMouseAim | Sword strikes go toward the mouse |
| QueenQuizExport | Saves the quiz questions and answers to a text file |

## Controls

| Key | Action |
|---|---|
| F6 | Stop or start the expedition timer |
| F7 | Set AP |
| F8 | Mod menu |
| F9 | Partner editor |
| F10 | Sword strikes toward the mouse |
| F11 | Next outfit |
| Shift+F11 | Next hair colour |
| Left Alt | Companions: passive mode or fighting |
| 1–5 | Extra skills |

## Removal

To switch all mods off, delete `winhttp.dll` from the game folder. To remove them completely, also delete the `BepInEx` folder, `doorstop_config.ini` and `.doorstop_version`. Deleting `BepInEx` also removes any other mods you have put there.

## For developers

- `launcher/` is the source code of the launcher. Build it on Windows with .NET Framework 4.8: `launcher/build.ps1`.
- `mods-source/` holds the files and sources of the mods. Some DLLs were adjusted after compilation, so for playing use the ready files from a release.
- The latest mod files are in the [tweaks-1.29-sprites](https://github.com/IElderWolf/ElvenWatcherMods/tree/tweaks-1.29-sprites) branch.
- Mod texts are translated in `mods-source/ElvenWatcherTweaks/Lang.cs` of that branch.

### Making a release

1. Put the changed files into `mods-source/` of the mod branch. Release notes go to `tools/release/notes/<version>.md`.
2. Open Actions → "Собрать релиз" (Build a release) → Run workflow and enter the version, for example `v1.6.0`.
3. Check the draft on the releases page and press Publish release.

GitHub takes unchanged packages from the previous release and builds only the new ones. It publishes nothing by itself. If a build was interrupted, run it again with the same version.

A release consists of `mods-*.zip` packages, the list `ElvenWatcherMods-modules-<version>.json` with SHA-256 checksums, and `ElvenWatcherLauncher.exe`. Do not rename these files: the launcher and the link at the top of this page find them by name. Player settings are not part of a release.

Changes in each version are listed in the [releases](https://github.com/IElderWolf/ElvenWatcherMods/releases).
