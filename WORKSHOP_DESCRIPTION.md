# Steam Workshop description

The Simplified Chinese page is in [WORKSHOP_DESCRIPTION.zh-CN.md](WORKSHOP_DESCRIPTION.zh-CN.md).

Draft line for the English page, to go below the "Ultra-Cheap Colony" line near the top once approved (not in the text below yet, which is
what is live):

> [b]简体中文 is built in.[/b] The mod is shown in Chinese when the game is set to Chinese. Please don't re-upload this mod or a translation of it.

Paste everything inside the code block below into the Workshop item's description. Steam uses BBCode, not Markdown.
The Workshop ID (3844536062) is already filled in below.


```
[h1]God Mode for Going Medieval[/h1]
A complete god-mode toolkit with its own in-game window: build instantly, spawn anything, keep your settlers immortal, unlock research, and control seasons, weather, events and game speed.

[i]Don't want to install BepInEx?[/i] Try the one-click lite version, [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3844617801]Ultra-Cheap Colony[/url].

[b][u]This is a BepInEx code plugin.[/u][/b] Going Medieval's built-in Workshop loader only loads JSON data, so this item delivers the plugin files and you install them with one click (see Installation). [b]BepInEx 5 (x64) is required.[/b]

[b]New to BepInEx?[/b] It's free, quick to set up, and much easier than it looks: just a zip file and a folder, with no coding. My [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3845083993]beginner's guide to BepInEx[/url] walks you through it step by step.

[h2]Features[/h2]
[b]Build & Terraform[/b]
[list]
[*]Instant Build (blueprints finish on placement) and Free Building (no materials)
[*]Instant Deconstruct with the normal material refund
[*]Instant Mining & Digging and Instant Harvest & Chop: settlers finish on arrival, yields and XP drop as normal
[*]Instant Terraform and Instant Clear (no-yield developer modes)
[*]Complete All Active Blueprints in one click
[*]Ignore Structural Stability (experimental, off by default, see Save Safety)
[/list]
[b]Spawn Resources & Items[/b]
[list]
[*]Every item in the game, including items added by other Workshop JSON mods, read live from the game's data
[*]Search, 9 categories, quantity presets (1/10/50/100/500)
[*]Quality and material pickers for weapons, armour and clothing
[*]Spawn at Cursor (click the map repeatedly; right-click or Esc to stop), at Camera Center, or at the selected object
[/list]
[b]Settlers & Colony[/b]
[list]
[*]Apply to one settler or all: Heal Wounds & Ailments, Max Needs & Mood, Max All Skills, per-skill editor
[*]God Stats / Invincibility, Freeze Needs & Mood, Instant Crafting
[*][b]Remove Daily XP Cap[/b]: normally a settler's XP drops to 10% once a skill hits its daily cap. With this on they keep earning full XP all day. Turn it off any time to go back to normal.
[*]Spawn new settlers and tame or wild animals
[/list]
[b]Research[/b]: Unlock All (revertible) or unlock individual nodes with search.
[b]World[/b]: grow all crops and trees, jump forward to any season or time of day, force weather, trigger merchants, raids, visitors and other events, clear all hostile raiders, game speed 1x to 10x.

[b]Interface[/b]: HUD button + hotkey (F8), tabbed draggable and resizable window, status bar with active-cheat badges and a "Disable All" safety button. Options > Game > "God Mode Interface" turns everything on or off (hotkey F9). Both hotkeys can be rebound in the Settings tab, which warns about keys the game already uses. Clicks and scrolling inside the window never reach the map.

[h2]God Mode vs. the lite version[/h2]
[table]
[tr][th]Feature[/th][th]God Mode[/th][th][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3844617801]Ultra-Cheap Colony[/url][/th][/tr]
[tr][td]Install[/td][td]Needs BepInEx 5 + one-click installer[/td][td]Subscribe only[/td][/tr]
[tr][td]Cheap / fast building, research, crafting, growth[/td][td]Toggle on and off in game[/td][td]Always on[/td][/tr]
[tr][td]No daily XP cap[/td][td]Toggle[/td][td]Always on[/td][/tr]
[tr][td]Item spawner, invincible settlers, skills editor[/td][td]Yes[/td][td]-[/td][/tr]
[tr][td]Seasons, weather, events, game speed[/td][td]Yes[/td][td]-[/td][/tr]
[tr][td]In-game window and hotkeys[/td][td]Yes[/td][td]-[/td][/tr]
[/table]

[h2]Installation[/h2]
[olist]
[*][b]Install BepInEx 5 (x64), once.[/b] Download [i]BepInEx_win_x64_5.4.x.zip[/i] from [url=https://github.com/BepInEx/BepInEx/releases]github.com/BepInEx/BepInEx/releases[/url] and extract it into your game folder, next to [i]Going Medieval.exe[/i] (usually [i]Steam\steamapps\common\Going Medieval[/i]). Start the game once and quit.
[*][b]Subscribe[/b] to this item and let Steam download it.
[*][b]Install the plugin:[/b] open [i]Steam\steamapps\workshop\content\1029780\3844536062\[/i] and double-click [b]Install-GodMode-Plugin.cmd[/b]. It finds your game, checks BepInEx, and copies the plugin.
[i]Manual alternative:[/i] copy the [b]BepInEx[/b] folder from that Workshop folder into [i]Steam\steamapps\common\Going Medieval[/i] and merge it.
[*]Start the game, load a colony, and press [b]F8[/b] or click the [b]God Mode[/b] button.
[/olist]
[b]After an update[/b], run Install-GodMode-Plugin.cmd again. Steam updates the Workshop folder, not your game folder.
[b]To uninstall[/b], delete [i]Going Medieval\BepInEx\plugins\GoingMedievalGodMode[/i], or run the installer with [i]-Uninstall[/i].
Turning this item on or off in the game's own Mods list does [b]not[/b] affect the plugin. Use Options > Game > "God Mode Interface" instead.

[h2]Save safety[/h2]
[list]
[*]No custom components, data types or save-schema changes. Everything the mod creates is a normal game object (piles, settlers, animals, research), and all mod settings live in [i]BepInEx\config\goingmedieval.godmode.cfg[/i].
[*]Saves keep loading normally after the plugin or BepInEx is removed.
[*]Every toggle is runtime-only and starts OFF when you load a save. Time controls only move [b]forward[/b], so nothing in your save gets a timestamp from the future.
[*][b]Ignore Structural Stability[/b] is the one exception to watch: anything built without support may collapse later, for example after you turn it off or reload without the mod. Save first.
[/list]

[h2]More of my Going Medieval mods[/h2]
[list]
[*][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3844617801][b]Ultra-Cheap Colony (no BepInEx Install Needed)[/b][/url]: the lite version of this mod. Buildings cost 1 of each material and build almost instantly, research needs 1 book, crafting and growth are fast, and there's no daily XP cap. Subscribe and play.
[*][url=https://steamcommunity.com/sharedfiles/filedetails/?id=3844609689][b]Sidearms - Multi-Weapon Loadouts (BepInEx plugin)[/b][/url]: give settlers a holstered sidearm next to their main weapon. Archers can auto-switch to melee when enemies close in and back to ranged when they retreat, with a Swap Loadout hotkey (F7).
[/list]

[h2]Compatibility[/h2]
Built and tested on Going Medieval 1.2.30 (Unity 2022.3, Windows x64) with BepInEx 5.4.23. Each feature fails independently: if a game update breaks one, it logs a warning and the rest keeps working. Logs are in [i]BepInEx\logs\GoingMedievalGodMode\[/i]. Please include the latest one with bug reports.
```
