# Manual in-game test checklist

Back up or save your colony first. After each session, check the newest
`BepInEx\logs\GoingMedievalGodMode\GodMode-*.log` for `[Error` or `FAILED` lines.

## 1. Launch with BepInEx
- [ ] `BepInEx\LogOutput.log` shows `Loading [Going Medieval God Mode 1.0.0]` and every `[Harmony] …: applied` line
      (no `FAILED` or `skipped`).
- [ ] The main menu shows **no** God Mode button.

## 2. Options menu toggle
- [ ] Options → Game shows **God Mode Interface** and **God Mode HUD Button**.
- [ ] In a colony, turn **God Mode Interface** off: the HUD button and window disappear, and any active cheats switch off
      (when auto-disable is on). Turn it back on and they return.
- [ ] Press **F9** (or your rebound key): the interface toggles, with an on-screen message.
- [ ] **God Mode HUD Button** off hides only the button; **F8** still opens the window.
- [ ] Restart the game: both settings are kept.

## 3. HUD button and window
- [ ] Click the **God Mode** HUD button: the window opens. **F8** closes it, and **Esc** closes it without opening the game menu.
- [ ] Drag the header, resize from the `//` corner, scroll inside: the camera neither moves nor zooms, and nothing on the map
      is selected.
- [ ] Typing in a search box does not trigger game hotkeys (e.g. WASD camera movement).

## 4. Instant build and resource spawning
- [ ] Build tab: **Instant Build** on, then place a wall: it completes immediately.
- [ ] **Instant Deconstruct** (with Instant Build off): deconstruct a wall; it disappears and materials drop.
- [ ] **Complete All Active Blueprints** finishes pending blueprints.
- [ ] Spawn tab: search "wood", **Spawn at Cursor**, click the ground several times, then right-click to stop. Piles appear.
- [ ] Spawn a sword at **Fine** quality in steel; check its quality in the item info.
- [ ] **Disable All Active Toggles** clears every status-bar badge.

## 5. Settlers / Research / World (quick pass)
- [ ] Trigger a raid. With **Invincibility** on, settlers take no damage. **Heal** clears wounds while the game is unpaused.
- [ ] **Max Needs & Mood**, **Max All Skills**, spawn a settler and a tame animal.
- [ ] Research: unlock one node, then **Unlock All**, then **Revert Unlock-All**.
- [ ] World: speed 5x, then back to 1x (normal speed returns). **Jump to Winter**, **Skip to Dawn**, force rain, trigger a
      merchant, **Clear All Hostile Raiders**.

## 6. Save and reload
- [ ] Save, go back to the main menu, and reload: the save loads cleanly and all toggles start **off**.
- [ ] Spawned items, settlers and animals, plus unlocked research, are still there.
- [ ] Optional uninstall test: move `BepInEx\plugins\GoingMedievalGodMode` out of the game folder, load the same save, and
      confirm it loads normally. Then move it back.

## 7. Languages
Run `dotnet run -c Release --project tests\LanguageTests` first; it checks the texts without the game.
- [ ] Set the game to Chinese (main menu > Language): the Options > Game rows change at once. Load a colony: button, window, every
      tab, messages and status badges are Chinese, with no empty squares or cut-off text, also with the window at its smallest.
- [ ] Set it back to English, then to another language: the mod is English in both.
- [ ] Start the game in Chinese: Chinese from the start. The session log is English throughout.
