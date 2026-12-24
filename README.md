# Going Medieval God Mode

A BepInEx 5 + HarmonyX plugin for Going Medieval (Steam App 1029780, Windows x64, Unity 2022.3 Mono) that adds a full
god-mode toolkit with its own in-game window, a HUD button, and an Options-menu toggle. It also ships as a
Steam Workshop package. This repo also holds **Ultra-Cheap Colony**, a data-only companion mod (see below).

Author: **Tarkan Rider**

> **Unofficial mod.** This project is not made, endorsed, or supported by Foxy Voxel or the publishers of Going
> Medieval, and is not affiliated with them or with the BepInEx project. None of the game's code or assets are
> included in this repository; the plugin builds against the files in your own game installation. The screenshots in
> `Images/` show the mod's window over the game.

* [ARCHITECTURE.md](ARCHITECTURE.md): assembly findings and every game hook, with the reasoning behind it
* [WORKSHOP_DESCRIPTION.md](WORKSHOP_DESCRIPTION.md): ready-to-paste Steam description (BBCode)
* [TESTING.md](TESTING.md): manual in-game test checklist
* [BEPINEX_GUIDE.md](BEPINEX_GUIDE.md): beginner's guide to installing BepInEx

## Installing (players)

Steam Workshop items: [God Mode](https://steamcommunity.com/sharedfiles/filedetails/?id=3844536062) and
[Ultra-Cheap Colony](https://steamcommunity.com/sharedfiles/filedetails/?id=3844617801).

1. Install BepInEx 5.4.x (x64) into the game folder once (see [BEPINEX_GUIDE.md](BEPINEX_GUIDE.md)).
2. Subscribe to God Mode, then run `Install-GodMode-Plugin.cmd` from its Workshop folder
   (`Steam\steamapps\workshop\content\1029780\3844536062\`). Run it again after every Workshop update.
3. Start the game, load a colony, and press F8 or click the **God Mode** button.

**Back up your saves before using any mod.** The plugin adds nothing custom to save files, and saves keep loading
without it, but cheats change your colony (spawned items, unlocked research, finished buildings) and those changes
are saved like normal play. "Ignore Structural Stability" is experimental: anything built unsupported may collapse
later.

## Removing

* **God Mode:** delete `Going Medieval\BepInEx\plugins\GoingMedievalGodMode\`, or run
  `Install-GodMode-Plugin.ps1 -Uninstall`. Optionally delete `BepInEx\config\goingmedieval.godmode.cfg` and
  `BepInEx\logs\GoingMedievalGodMode\`. Unsubscribing on Steam does not remove the installed plugin.
* **Ultra-Cheap Colony:** disable it in the game's Mods menu or unsubscribe; normal costs return.
* **BepInEx itself:** delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt` and the
  `BepInEx` folder from the game folder.

## Requirements (building)

* Going Medieval installed with **BepInEx 5.4.x (x64)** in the game folder (start the game once after installing it)
* .NET 8 SDK (`winget install Microsoft.DotNet.SDK.8`)

No game or BepInEx DLLs are committed. The project compiles against the files in your own game folder, including
the game's own Mono BCL (`mscorlib`, `netstandard` 2.1).

## Build

```powershell
Copy-Item Directory.Build.props.example Directory.Build.props   # then edit GameDir if needed
.\scripts\build-and-deploy.ps1 -Author "Your Name"
```

The script:

1. Builds the Release DLL (warnings are errors).
2. Copies it to `<GameDir>\BepInEx\plugins\GoingMedievalGodMode\`. This is skipped while the game is running.
3. Stages `dist\Workshop\GoingMedievalGodMode\` (ModInfo.json, Preview.png, empty `Data\`, the plugin under
   `BepInEx\plugins\…`, and the install helpers), validates it, and writes `dist\GoingMedievalGodMode-<version>.zip`.

Switches: `-SkipDeploy`, `-CopyToModsFolder` (copies the package to `Documents\Foxy Voxel\Going Medieval\Mods\` for
upload from the in-game Mods menu), `-GameDir`, `-GameVersion`.

`scripts\New-PreviewImage.ps1` regenerates `assets\Preview.png` (1280×720, under 1 MB).

## Publishing to the Workshop

1. `.\scripts\build-and-deploy.ps1 -Author "Your Name" -CopyToModsFolder`
2. In game: **Mods** menu → select *God Mode (BepInEx plugin)* → upload. The game writes `WorkshopId.json` into the
   Mods folder copy; the build script keeps that file on later runs, so updates go to the same Workshop item.
3. Paste the description from `WORKSHOP_DESCRIPTION.md` and fill in your Workshop ID.

## Layout

```
src/GoingMedievalGodMode/
  Plugin.cs            entry point, Harmony bootstrap, host object
  Config/              BepInEx ConfigEntry bindings (all persisted mod state)
  Core/                guarded singleton access, safe Harmony, hotkeys, cheat registry, session log, translation
  Core/Languages/      the translations (Simplified Chinese)
  Features/            Build, Spawn, Settlers, Research, World
  Patches/             Harmony patches (Options menu, input capture, build, settlers)
  UI/                  IMGUI window, HUD button, tabs, styles, toasts
packaging/             ModInfo template, end-user installer (.ps1/.cmd), install guides (English, Chinese)
scripts/               build-and-deploy.ps1, New-PreviewImage.ps1
assets/                Preview.png
tests/                 LanguageTests: checks the translations, no game needed
```

## Languages

The mod follows the game's language: Simplified Chinese when the game is set to Chinese, English for every other language.
The English text in the code is the key; the Chinese is in `src/GoingMedievalGodMode/Core/Languages/SimplifiedChinese.cs`.
Wrap new visible text in `T("...")` (or `N("...")` where it is stored and drawn later, `new Phrase("...")` where it is also
logged), add the translation, and run the tests:

```powershell
dotnet run -c Release --project tests\LanguageTests
```

## Ultra-Cheap Colony (data-only companion mod)

A second Workshop item that needs no BepInEx: subscribe and play. `cheap-colony\generate.py` reads your installed
game data and writes minimal override JSON (only `id` plus the changed fields; the game deep-merges mod files into
base data):

* Buildings: 1 of each material, `buildTime` 1.
* Research: 1 book of each type.
* Crafting: production steps take 1.
* Growth: only the phases before harvest/maturity take 0.05 days.
* XP: the daily XP cap multiplier is raised to 1000.

The generated JSON is not committed: it is derived from the game's data, so build it from your own install.

```powershell
.\scripts\build-cheap-colony.ps1 -CopyToModsFolder
```

Output: `dist\Workshop\CheapColony\` and `dist\CheapColony-<version>.zip`. Description: [CHEAP_COLONY_WORKSHOP.md](CHEAP_COLONY_WORKSHOP.md).

## License

The code and documentation in this repository are released under the [MIT License](LICENSE),
Copyright (c) 2026 Tarkan Rider. The license covers this project's own files only. It does not cover Going Medieval,
its code, data or assets, or BepInEx, HarmonyX and other tools, which belong to their respective owners and keep
their own licenses.

## Logs

* `BepInEx\LogOutput.log`: BepInEx's own log, overwritten on every launch
* `BepInEx\logs\GoingMedievalGodMode\GodMode-<timestamp>.log`: the mod's per-session log (the last 15 are kept),
  including game errors
