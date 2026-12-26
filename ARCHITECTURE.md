# Going Medieval God Mode — Architecture & Assembly Findings

Milestone 1 output. Everything below was verified against the installed game, not recalled from memory:

| Item | Value |
|---|---|
| Install | `C:\Program Files (x86)\Steam\steamapps\common\Going Medieval` |
| Engine | Unity **2022.3.62f2**, **Mono** scripting backend (`MonoBleedingEdge`, `Going Medieval_Data\Managed`) |
| Game build string | `1.2.20` (from `globalgamemanagers`); hooks re-checked against `1.2.30`; every game reference checked against the `1.3.01` test branch |
| Main assembly | `Assembly-CSharp.dll` (8.8 MB, 5,981 types; root namespace `NSMedieval`, base libs `NSEipix.*`) |
| Mod loader | BepInEx **5.4.23.6 win_x64** (installed into the game folder during Milestone 1) |
| Target framework | `net472` / netstandard2.1-compatible Mono profile; C# `latest` language version |

Inspection method: a reflection type dump (5,981 types), then a full ILSpy (`ilspycmd 9.1`) decompile into a scratch folder outside the repo. No game code or DLLs are committed.

---

## 1. Engine-level conventions (apply everywhere)

* **Singletons:** `NSEipix.Base.MonoSingleton<T>.Instance` **throws** (`"Singleton not instantiated…"`) when no instance exists. **Always guard with `MonoSingleton<T>.IsInstantiated()`** before touching `.Instance`. All mod services go through a `Game.TryGet<T>(out T)` helper for this reason.
* **Data repositories:** `NSEipix.Repository.Repository<TRepo, TModel>.Instance.GetByID(id)` / `.GetAllItems()`. These are populated from `StreamingAssets` JSON plus Workshop JSON mods at boot, so reading them at runtime picks up modded content automatically.
* **Active map:** `NSMedieval.Village.VillageManager.ActiveVillage.Map` (`VillageMap`), with `GetWorldObjectsList<T>(GridDataType)`.
* **Gameplay-active signal:** `NSMedieval.UI.UIController.Instance.GameStarted` (bool) plus `GameStartedEvent(bool)`. `UIController.HideUI` is the player's "hide UI" toggle. The HUD button is only shown when `GameStarted && !HideUI`.
* **Deferred work:** `MonoSingleton<TaskController>.Instance.WaitForUnscaled(sec).Then(...)` is used natively for staged operations.

## 2. Built-in developer tooling (reuse first)

`NSMedieval.DevConsole` contains about 130 `ConsoleCommand` subclasses. Their bodies show which native switches exist. **Several bodies are stubbed out in the release build**, so each one was checked:

| Native command | Underlying call | Release status |
|---|---|---|
| `CommandAutoconstruct` | `BuildingPlacementManager.AutoconstructToggle()` / `.Autoconstruct` | **Works.** Consumed by `BaseBuildingInstance`, `BaseBuildingViewComponent`, `BlueprintPlaceVisualsManager` |
| `CommandFinishAllBlueprints` | gathers `GridDataType.BuildingUnfinished/BuildingBlueprint/BeamUnfinished/BeamBlueprint` (+ Stairs/Roof in Blueprint/Foundation phase), orders by Y, calls `BaseBuildingInstance.AutoConstructSequence()` when `HasStabilityToBuild`, retries the rest every 0.1 s | **Works** (logic is in the command; we replicate it) |
| `CommandConstructWithoutResources` | `BuildingPlacementManager.ConstructWithoutResource = true` | **Works.** Consumed by `BaseBuildingInstance.HasConstructionMaterials()` and `ConstructionController` |
| `CommandInstantDig` | `GroundManager.InstantDig` (`NSMedieval.Terrain`) | **Works, with side effects:** also lifts the forbidden-map-edge and map-bounds checks inside `OrderDigVoxel*`. Documented in the UI tooltip |
| `CommandInstantCut` | `PlantResourceManager.InstantCutToggle()` / `.InstantCut` | **Works** for `OrderType.Chopping` and `CutAllVegetation` |
| `CommandForceCropHarvestPhase` | `PlantResourceManager.ForceHarvestPhaseToggle()` | Works (consumed in `CropfieldInstance`) |
| `CommandActivateAllResearch` | `ResearchController.ActivateAllResearch()` (toggle; `DebugAllUnlocked`) | **Works and is reversible:** nodes are tagged `UnlockedUsingDebug` and reverted when toggled off |
| `CommandSetProductionSpeed` | `ProductionManager.GlobalSpeedMultiplier` | **Works.** Used by `ProductionStepWorker`, `ProductionStepPassive`, `ProductionRepairBaseGoal` |
| `CommandSetSeason` | `WeatherManager.DebugSetSeasonTime(int season, float pct)` | Works |
| `CommandSetTimeInDay` | `WeatherManager.DebugSetDayTime(float pct)` | Works |
| `CommandSetWeatherEvent` | `WeatherManager.DebugForceWeatherEvent(string id)` (5-hour event) | Works; IDs from `StreamingAssets/Data/WeatherEvents.json` |
| `CommandKillEnemies` | `NPCManager.IterateNPCs(npc => npc.IsEnemy())`, set Health 0, `NPCController.RemoveNPC` | Works |
| `CommandSpawnResourcePile` | `ResourcePileManager.SpawnPile(new ResourceInstance(res, amt), worldPos)`; building piles via `SpawnPile(res, pos, res.GetID())` | Works |
| `CommandSetWorkerHealth`, `CommandSetWorkerSleep` | `Stats.GetStat(StatType.X).SetCurrent(v)` | Works |
| `CommandChangeWorkerMood` | `Stats.AddAttributeModifier(new MoodBasicModifierInstance(amt, "debug_mood_plus"))` | **Avoid:** adds a persistent modifier that gets saved |
| `CommandAddExperience` | `HumanoidInstance.AddExperience(SkillType, float)` | Works |
| `CommandToggleCreatureInvulnerability` | heals on `CombatController.DamageTakenEvent` | Weak (heal after damage), so we use our own patch instead |
| `CommandSetWorkerHunger`, `CommandSetWorkerStat`, `CommandConstructionSpeedMax`, `CommandAutoProductionWithout{Resource,Worker}` | — | **Stubbed (empty bodies), do not use** |

The native dev console UI (`DeveloperConsoleController`, `DeveloperToolsView`) is force-hidden in Options for release builds (`GameOptionsView.Show()` deactivates the `devToolsToggle` row). We **call the managers directly** and never route through the console.

## 3. System map by feature

### Build & Terraform
* `NSMedieval.BuildingComponents.BuildingPlacementManager` (MonoSingleton): `Autoconstruct`, `ConstructWithoutResource`, `SpawnBlueprint(...)`.
  * Note: while `Autoconstruct` is on, `BaseBuildingInstance.BuildingRemovedSpawnResources` skips refunds (native behaviour).
* `BaseBuildingInstance`: `ConstructionPhase` (`Blueprint/Foundation/.../Finished`), `HasStabilityToBuild`, `AutoConstructSequence()`, `BuildingDeconstructed(Vector3 pileSpawnPos)`, `GetRemainingBuildTimeRelativeToStartBuildTime()`.
* **Instant deconstruct:** `NSMedieval.Goap.Goals.DeconstructGoal` computes `totalTime = |GetRemainingBuildTimeRelativeToStartBuildTime()| * 0.3 / stat…`. Plan: Harmony hook on `BaseBuildingViewComponent.OnMarkedForDeconstruction()` that calls `BuildingDeconstructed(worldPos)` on the next frame while the toggle is on. Fallback: postfix the duration. To be confirmed in Milestone 3.
* **Structural stability:** `BuildingsManagerMain.HasStabilityToBuild(...)`, `BaseBuildingInstance.DestroyBuildingStabilityZero(...)`. **Risk:** stability is recomputed on load, so structures built while it is ignored may collapse after a reload without the mod. This ships as an opt-in, clearly warned toggle, or is skipped (decision pending).
* Digging: `GroundManager.InstantDig`, `OrderDigVoxel/OrderDigVoxelRange` (internal).
* Plants: `PlantResourceManager` — `InstantCut`, `IteratePlants(blueprintId, minPhase)`, `SpawnPlantMapResource(...)`; `PlantMapResourceInstance.StartNextPhaseDebug()`, `SetLastPhase()`, `ForceHarvestPhase()`; `CropfieldInstance.StartNextPhaseDebug()`.

### Resource & item spawning
* `NSMedieval.Repository.ResourceRepository : Repository<ResourceRepository, Resource>`. `GetAllItems()` returns regular items, runtime-generated quality variants and structure piles.
* `NSMedieval.Model.Resource`: `GetID()`, `Category` (`[Flags] NSMedieval.Types.ResourceCategory`: `CtgVegetable … CtgOilSource`), `SortingGroup`, `HasQuality`, `Quality` (`NSMedieval.State.ProductQuality`: `Flimsy, Sturdy, Good, Fine, Superior, Flawless`), `ProtoId`, `Material`/`Materials`, `ItemMaterialCategory`, `StackingLimit`, `BuildingBlueprintID`, `HideInGame`, `IconPath`, `LocKeys`.
* Equipment is **expanded at boot** by `ResourceRepository` from proto items (`hasQuality: true`, e.g. `longsword` with `materials: [iron, steel, gold, silver]`) into one `Resource` per quality × material (plus `_tainted`). So the spawner groups by `ProtoId` and picks a variant by (`Quality`, `Material`). No ID string guessing is needed.
* Spawn: `ResourcePileManager.Instance.SpawnPile(ResourceInstance, Vector3 worldPos, bool forbidOnInit=false, float tempDisableHaulingSeconds=0)`. Amounts above `StackingLimit` are split into several piles by our code.
* Category filters in the UI map onto `ResourceCategory` flags: Raw = `BuildMat|Metal|Fuel|ClothMat|LeatherMat|TextileMat|…`, Food = `Vegetable|Fruit|Meal|Edible|Meat|RawMeat|Alcohol|…`, Items = `CtgItem` split by `SortingGroup` (weapons / armor / clothing), Books = `CtgResearch`, Misc = everything else.
* Cursor placement: native code raycasts `Camera.main.ScreenPointToRay(Input.mousePosition)` against `CombatUtils.RaycastMask`. Camera-centre spawning uses `CameraManager.GameplayCamera`.

### Settlers & colony
* `NSMedieval.Manager.WorkerManager` statics: `LabourersHere` (`IEnumerable<HumanoidInstance>`), `WorkersHere`, `GetLabourerById(int)`.
* `NSMedieval.State.HumanoidInstance : CreatureBase`: `GetSkillLevel(SkillType)`, `SetSkillLevel(SkillType, int)`, `AddExperience(SkillType, float, bool isSilent)`, `TendWounds(float quality)`, `GetUntendedWounds()/GetTendedWounds()` (wounds are *effectors*: `Stats.EndEffector(id)`).
* Stats: `creature.Stats.GetStat(NSMedieval.StatsSystem.StatType.X).SetCurrent(v)`; `StatType` includes `Health, Sleep, Hunger, Mood, Blood, Consciousness, Pain, Faith, Entertaiment, Comfort, Social, Malnutrition…`. `SkillType`: `AnimalHandling, Botanical, Carpentry, Construction, Culinary, Intelectual, Marksman, Medicine, Melee, Smithing, Speechcraft, Tailoring, Mining, Art`.
* **Damage pipeline:** `NSMedieval.Manager.CombatHitManager` → `CombatCalculator.CalculateDamage(dealer, target, crit)` → `DealDamage(target, dmg, dealer)` → `CombatController.OnDamageTaken(...)`. Death: stat callback `CreatureBase.OnHealthDepleted(object)` → `protected virtual OnHealthDepleted(bool)`; `HumanoidInstance` overrides it and fires `BeforeDeathEvent`.
  * **God Stats plan:** (a) Harmony prefix on `CombatCalculator.CalculateDamage` returns 0 for player settlers; (b) prefix on `CreatureBase.OnHealthDepleted(object)` cancels death for player settlers and refills Health/Blood/Consciousness (covers bleeding, starvation, fire and falls). Both are runtime-only. Nothing is written to the save.
* Spawn settler / animal: `CommandSpawnWorker` / `CommandSpawnAnimal` exist. Bodies to be checked in Milestone 4. Alternative: `GameEventSystem.StartEvent("game_event_new_worker")`.

### Production / crafting
* `ProductionManager.GlobalSpeedMultiplier` (float). "Instant crafting" sets a very large multiplier and restores the previous value when toggled off. Runtime only, not saved.

### Research
* `ResearchController` (events / toggle) + `ResearchManager` (`GetInstanceById(id)`, private `dictionary` of `ResearchNodeInstance → View`, private `OnResearchActivated(node, afterLoading, forceUnlock)`).
* Unlock all: `ResearchController.ActivateAllResearch()` (reversible native toggle).
* Unlock one: invoke `ResearchManager.OnResearchActivated(node, false, true)` via reflection (the native forced-unlock path used by `OnResearchUnlocked`). This is a normal research state and saves like legitimate research.

### World, time & events
* `WeatherManager`: `DebugSetSeasonTime`, `DebugSetDayTime`, `DebugForceWeatherEvent`, `ForceStartEvent(id, start, duration, removeParallel)`.
* `GameSpeedManager`: private `float[] speeds` (indices = `GameSpeedIndex`: 0 pause, 1 normal, 2 fast, 3 faster, 4 sleeping, 5–7 slow, 8 dev), clamped 0–20 from `GameSettings`. **Re-applies `Time.timeScale` every tick** via `ChangeTimeScaleByIndex`. So a custom multiplier is a Harmony postfix on `ChangeTimeScaleByIndex` that scales `Time.timeScale` for non-pause indices. Note `IsFasterSpeedDisabled` while raids are active.
* `NSMedieval.GameEventSystem.GameEventSystem.StartEvent(string eventId)`: IDs come from `StreamingAssets/GameEventSystem/GameEventSettingsRepository.json` (98 entries, read at runtime via `Repository<GameEventSettingsRepository, GameEvent>`). Raids: `game_event_raid_new` (`RaidEvent`), `game_event_raid_infamy`, animal raids. Merchants: `game_event_general_goods_trader_{small,normal,large}`, `game_event_trader_weapons`, `game_event_trader_rare`, `game_event_prisoner_merchant` (`TraderEvent`). The UI lists these dynamically, filtered by `ClassName`.
* Clear raiders: the `CommandKillEnemies` logic.

## 4. UI integration

### Options menu
* `NSMedieval.UI.OptionsMainView` hosts `OptionsView` subclasses: `GameOptionsView`, `GraphicOptionsView`, `AudioOptionsView`, `CameraSettingsView`, `KeyboardConfigurationView`, `TwitchOptionsView`.
* `GameOptionsView` has private `[SerializeField] Toggle` fields: `showTutorialToggle`, `workerNamesToggle`, `devToolsToggle` (row hidden in release), `autoReportExceptionToggle`. `Show()` is `public override`.
* **Plan:** Harmony postfix on `GameOptionsView.Show()`. On first show, clone `workerNamesToggle.transform.parent` (a native label + toggle row) as a sibling, rename it `GodModeInterfaceRow`, remove any I2 `Localize` component on the label, set the label text to "God Mode Interface", and bind `onValueChanged` to `EnableGodModeUI`. On later shows, only resync `isOn`. The row is a runtime UI object only. The game's own `GlobalSettings` is never touched.

### HUD button & window
* HUD prefabs are Unity asset bundles; their hierarchy can't be inspected from code. **Decision:** the mod draws its own HUD button and window as a styled **IMGUI overlay** (`OnGUI` on a `DontDestroyOnLoad` host object that we create and that is never attached to world entities). Benefits: independent of prefab changes, resolution-safe through a `GUI.matrix` UI-scale, and no assets needed.
* **Pointer capture:** all world input goes through `NSMedieval.GuiInputListener.IsMouseOverGui()` (static; EventSystem raycast on the `UI` layer). It is called by `RtsCameraInputListener` (scroll zoom), `SpawnPointInputListener` and the selection listeners. **Harmony postfix:** `__result |= GodModeUI.IsPointerOverWindow`. Ctrl+scroll layer switching (`World.OnTick`) is also suppressed while hovering.
* **Keyboard capture:** while one of our text fields has focus, prefix-skip `KeybindingManager.ExecuteKeybindingEvent / ExecuteKeybindingIntervalEvent / ExecuteKeybindingUpEvent` and force `IsKeybindingKeyDown / IsKeybindingKeyPressed` to false, so typing "wasd" in search doesn't move the camera.
* Default hotkey **F8**: no `KeyCode.F8` usage found in game code.

## 5. Save-safety rules (enforced by design)

1. No `MonoBehaviour` or component is ever added to a game/world object. The only GameObject we create is our own `GodModeHost` (DontDestroyOnLoad), plus the cloned Options row, which lives inside the Options UI and is never serialized.
2. No new types enter the save graph. Everything we create is a vanilla `ResourceInstance`, vanilla pile, vanilla research state or vanilla event.
3. Runtime-only toggles (`Autoconstruct`, `ConstructWithoutResource`, `InstantDig`, `InstantCut`, `GlobalSpeedMultiplier`, invulnerability, speed multiplier) are plain fields on game singletons that are not serialized. They reset on game restart and are explicitly reset by "Disable All".
4. **Avoided:** persistent stat modifiers (`MoodBasicModifierInstance`), permanently freezing stats by modifier, and save-schema changes. "Max needs/mood" writes `StatInstance.SetCurrent` values, which are ordinary save data.
5. Mod settings live only in `BepInEx\config\GoingMedievalGodMode.cfg`.

## 6. Source layout (Milestone 2+)

```
src/GoingMedievalGodMode/
  Plugin.cs                 BepInEx entry ([BepInPlugin]), host object, Harmony bootstrap
  Config/ModConfig.cs       ConfigEntry bindings
  Core/Game.cs              guarded singleton/repository access, gameplay-state helpers
  Core/SafeHarmony.cs       per-patch try/catch registration + logging of missing targets
  Core/Reflect.cs           cached AccessTools field/method helpers
  Features/{Build,Spawn,Settlers,Research,World}/...
  Patches/                  Options, InputCapture, Combat, GameSpeed, Deconstruct
  UI/                       GodModeWindow, HudButton, tabs, styles
```

## 7. Milestone 3 implementation decisions (Build & Spawn)

| Toggle | Mechanism | Notes |
|---|---|---|
| Instant Build | native `BuildingPlacementManager.Autoconstruct` | Native side effect: deconstruction in `BaseBuildingViewComponent.HandleOrderDragSelection` is also instant, and `BuildingRemovedSpawnResources` skips refunds. Shown in the UI help text. |
| Free Building | native `ConstructWithoutResource` | `ConstructionController.BlueprintPlaced` jumps the blueprint to `Foundation`. |
| Instant Deconstruct | postfix `BaseBuildingInstance.SetMarkedForDestruction(true)` → queued → next frame `SetMarkedForDestruction(false)` + `BuildingDeconstructed(WorldPosition)` | Every deconstruct path (drag order, info button, keybind, context menu) funnels through this method; the native completion refunds materials. Not called on load (load sets the field directly). |
| Instant Mining / Instant Harvest & Chop | postfix `MapResourceActions.StartObtaining(target, OrderType, …)` adds an `OnPostInit` handler; for player labourers (`HumanoidInstance.IsLabourer()`) it sets the closure field `<>c__DisplayClass1_0.totalTime` (found via the `OnTickEvent` delegate target) to 0.05 s | Settlers still walk to the target; yield, XP and drops come from the normal `SpawnHarvestedResources`. Enemy plant cutting (`EnemyCutPlant`) and fishing are untouched. A getter patch on `HarvestParametars.HarvestDuration` was rejected because it would also speed up enemies. |
| Instant Terraform | native `GroundManager.InstantDig` | Removes voxels on order with no yield, and also lifts the forbidden-map-edge check. Warned in the UI. |
| Instant Clear | native `PlantResourceManager.InstantCut` → `PlantMapResourceInstance.SetLastPhase()` (`StartPhase(-1)`) | Removes plants with **no** yield. |
| Ignore Stability (experimental, off by default) | prefix `BuildingsManagerMain.HasStabilityToBuild` → true; prefix `BuildingsManagerMain.DestroyBuildingStabilityZero(int,int,int)` → skip (it only enqueues into the **saved** `villageSaveData.DestructionQueue`); postfix `StabilityManager.GetBlueprintStability(Vec3Int)` raises 0 to 1 only between `StabilityManager.PlaceBlueprints` and the first `BuildingPlacementManager.ObjectPlacedOnMap` of a placement. Never patch `MouseUpSpawnInitializeBuildings`: any Harmony rewrite of it makes walls, floors and fences get placed twice | The stability propagation math is never altered, because `GetBlueprintStability` feeds neighbour/roof calculations. Enemy siege placement (`SpawnEnemyBuilding`) keeps the real check. Save-risk warning shown. |
| Complete All Blueprints | replicates `CommandFinishAllBlueprints` (`AutoConstructSequence` on supported ones, bounded 0.1 s retries via `TaskController.WaitForUnscaled`) | Player-owned only. |

Mod-owned toggles reset on every scene change. Native ones die with their singletons. Nothing toggles itself on at load.

**Spawner.**
* The catalog comes from `ResourceRepository.GetAllItems()`, excluding `HideInGame`, `Tainted`, carcasses and trophies (they need special `ResourceInstance` subclasses).
* Quality items are grouped by `ProtoId` and resolved by (`Quality`, `Material`).
* Names come from `ResourceUtils.GetLocalizedResourceName(res, false, false)`, with TMP tags stripped.
* Spawning uses `ResourcePileManager.SpawnPile(new ResourceInstance(res, n), pos)`. Its flood fill splits stacks across nearby free tiles. Structure piles use `SpawnPile(res, pos, res.GetID())` and respect `GlobalSaveController.IsBuildingLocked`.
* Placement mode makes the `IsMouseOverGui` postfix claim left/right mouse activity, so scroll zoom and middle-mouse still reach the camera. The mod checks the real game-UI hit by setting `UIState.BypassCapture`.
* "Spawn at Selected" tracks `SelectableObjectController.OnSelectedEvent` / `OnDeSelectedEvent` / `DeselectAllEvent`, re-hooking whenever the controller instance changes.

**Persistent log:** `SessionLog` (an `ILogListener`) writes `BepInEx\logs\GoingMedievalGodMode\GodMode-<timestamp>.log`, one file per session, keeping the last 15. It records all mod messages plus any Error/Fatal from other sources.

## 8. Milestone 4 implementation decisions (Settlers, Research, World)

**Settlers**
* **Targets** come from `WorkerManager.WorkersHere`: alive, not disposed, current map. Actions apply to one settler or all; toggles are colony-wide.
* **Heal.** Wounds are effectors carrying `ActiveEffectorInfo.WoundInfo`. Both `StatsInstance.EndEffector` overloads refuse to end an effector before its duration, so Heal sets `WoundInfo.CurrentSeverity = 0`, `NeedTend = false` and `NeedRest = false`. The game's own `HandleEffectorTimers` → `WoundUtils.Tick` then ends each wound on the next unpaused tick. It also sets vitals to `stat.Max` (`Health, Blood, Consciousness, Pain, Stomach, Inebriated, Malnutrition, Breath, TemperatureCold/Hot`); in this game 100 means good for all of these, Pain included (per `StatsModelRepository.json`, model `worker`). Then it calls `UpdateBloodLoss()`.
* **Needs.** `Sleep, Hunger, Faith, Alcohol, Entertaiment(+Int/Ranged/Dex/Precision), Social, Comfort, Beauty, Dryness, FoodTypeA/B/C, Mood` are set via `StatInstance.SetCurrent(Max)`. No persistent `MoodBasicModifierInstance` is added (unlike the native command). "Freeze" re-applies this every 1.5 s.
* **Invincibility** has three layers:
  1. Prefix `CombatCalculator.CalculateDamage(dealer, target, crit)` → 0. The hit pipeline then exits before `HandleHitEffectors`, so no wounds are applied.
  2. Prefix `CombatHitManager.DealDamage(IDamageTakingAgent, float, IDamageDealAgent)` zeroes `damage`. This covers lightning and scripted damage.
  3. Prefixes on `CreatureBase.OnHealthDepleted(object)` and `OnBloodDepleted(object)` (the stat callbacks) cancel death and refill vitals.

  Scope is `HumanoidInstance.IsLabourer()`, plus a periodic heal.
* **Skills.** `HumanoidInstance.SetSkillLevel` → `WorkerSkill.SetLevel`, which syncs XP to the level and clamps to `SkillLevelsRepository.GetXpRequirements(skill).Length - 1`, so levels don't fall back.
* **Instant crafting** sets `ProductionManager.GlobalSpeedMultiplier` (an unsaved field) to 1000 and restores the previous value.
* **Spawn settler** mirrors `CommandSpawnWorker`: `WorkerGenerator.GenerateWorker()` → `UpdatePosition` → `WorkerController.CreateWorker`, then `GetGoapAgent().StartTicker()` after 0.5 s.
* **Spawn animal** mirrors `CommandSpawnAnimal`: `AnimalManager.SpawnAnimal(id, pos, sex, adultPhase, 0, false, Domestic|Wild)`, then start the ticker.
* All creature spawns reuse the generic cursor placement (`Spawner.BeginPlacement(label, Func<Vector3,bool>)`).

**Research**
* **Unlock All** is the native `ResearchController.ActivateAllResearch()` toggle. It's revertible this session through the native path (nodes are tagged `UnlockedUsingDebug`). The native revert also locks children of reverted nodes, so nodes the player already had are restored afterwards.
* **Single unlock** invokes private `ResearchManager.OnResearchActivated(node, false, forceUnlock: true)`, the game's own forced path, so it's permanent like normal research.
* Research is **not** a registered cheat, so "Disable All" and auto-disable never re-lock it.
* Nodes are read from `ResearchManager.instancesById`. Names come from `LocalizationController.GetText(LocKeyUtils.GetName(LocKeys))`.

**World**
* **Grow.** Iterates `PlantResourceManager.InstanceView.Keys` (crops = `Domestic`) and moves forward only: `ForceHarvestPhase()` when `harvestPhase > current`, else `ForceCutPhase()`. It processes 150 plants per frame.
* **Seasons.** `WeatherManager.DebugSetSeasonTime` seeks an *absolute* day (year 1), which would rewind time and give effectors and crops future timestamps. The mod computes the next season boundary instead, from `Season = Seasons[((StartSeasonOffset + days) / DaysInSeason) % count]`, then calls `WorldDate.DebugSeekSeason(day, minute)` and `WorldTimeManager.OnDebugSeekTime(prevDay, prevSeason)`. Skip-to-time-of-day is forward-only too.
* **Weather** lists `WeatherEventRepository` dynamically and calls `WeatherManager.DebugForceWeatherEvent(id)`.
* **Events** list `GameEventSettingsRepository` and call `GameEventSystem.StartEvent(id)`, the same call the scheduler and the native dev panel make. Info, game-over and world-map-only classes are hidden.
* **Clear hostiles** mirrors `CommandKillEnemies`.
* **Game speed** scales the private `GameSpeedManager.speeds` slots 1–4 (normal, fast, faster, asleep) from a cached copy. The manager re-applies its own table every tick, so this is stable, and 1x restores the originals.

## 9. Languages

* `GodModeHost.Update` compares `GlobalSaveController.GlobalSettings.LanguageName` with the last value, so a change in Options is
  followed without a Harmony patch. `Lang.Changed` then clears cached names and relabels the Options rows; the window gets fresh tabs.
* `Lang.T` looks up the English text and falls back to it. `Phrase` keeps English for the log next to the shown text.
* `GameNames` takes skills, qualities, seasons, weather, materials and key names from the game's own texts, only in a translated
  language. English output is the same as before. `EventNames` lists events the game has no name for.

## 10. Open items
* Exact runtime label component on the cloned Options row (TMP text vs I2 `Localize`), checked in game.
