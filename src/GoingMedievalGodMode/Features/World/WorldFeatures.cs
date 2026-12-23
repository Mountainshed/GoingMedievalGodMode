using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Spawn;
using HarmonyLib;
using NSEipix.Repository;
using NSMedieval;
using NSMedieval.Controllers;
using NSMedieval.GameEventSystem;
using NSMedieval.Manager;
using NSMedieval.Repository;
using NSMedieval.State;
using NSMedieval.UI.Utils;
using NSMedieval.Weather;
using UnityEngine;

namespace GoingMedievalGodMode.Features.World
{
    internal sealed class EventEntry
    {
        public string Id;
        public string Name;
        public string Group;
    }

    /// <summary>World, time &amp; events. Time only ever moves forward (rewinding would break effector/crop timestamps).</summary>
    internal static class WorldFeatures
    {
        public static readonly float[] SpeedOptions = { 1f, 2f, 3f, 5f, 10f };
        private const int GrowPerFrame = 150;
        private const string SpeedsField = "speeds";

        /// <summary>Game-speed slots scaled by the multiplier: normal, fast, faster, all-asleep.</summary>
        private static readonly int[] ScaledSpeedSlots = { 1, 2, 3, 4 };

        private static readonly HashSet<string> HiddenEventClasses = new HashSet<string>
        {
            "InfoEvent", "GameOverEvent", "GameOverSecondMapEvent", "EndGameEvent", "AmbushEvent", "AttackCampEvent",
            "ShowTradeDealLocationEvent",
        };

        private static readonly Queue<PlantMapResourceInstance> GrowQueue = new Queue<PlantMapResourceInstance>();
        private static int grown;

        private static GameSpeedManager speedOwner;
        private static float[] baseSpeeds;
        private static float appliedMultiplier = 1f;

        public static float SpeedMultiplier = 1f;

        public static ICheat SpeedCheat { get; private set; }

        public static void Register()
        {
            SpeedCheat = CheatRegistry.Register(new DelegateCheat("world.speed", "Speed Boost",
                () => SpeedMultiplier > 1f, v => SpeedMultiplier = v ? Mathf.Max(SpeedMultiplier, 2f) : 1f));
        }

        public static void ResetRuntimeState()
        {
            // The speed manager can survive a scene change: write the original table back before forgetting it,
            // otherwise the boosted values would be captured as the new "originals" (observed in testing).
            RestoreSpeeds();
            SpeedMultiplier = 1f;
            appliedMultiplier = 1f;
            speedOwner = null;
            baseSpeeds = null;
            GrowQueue.Clear();
        }

        private static void RestoreSpeeds()
        {
            if (speedOwner == null || baseSpeeds == null)
            {
                return;
            }
            Safe.Run("World.SpeedRestore", () =>
            {
                var speeds = Traverse.Create(speedOwner).Field(SpeedsField).GetValue<float[]>();
                if (speeds != null && speeds.Length == baseSpeeds.Length)
                {
                    System.Array.Copy(baseSpeeds, speeds, speeds.Length);
                    Plugin.Log.LogInfo("[World] Game speed table restored to original values");
                }
            });
        }

        // ----- Plants -----

        /// <summary>Queues plants to jump to their harvest (crops) or mature/cut (trees) phase. Forward only.</summary>
        public static int QueueGrowAll(bool cropsOnly)
        {
            return Safe.Run("World.Grow", () =>
            {
                if (!Game.TryGet<PlantResourceManager>(out var plants))
                {
                    return 0;
                }
                GrowQueue.Clear();
                grown = 0;
                foreach (var plant in plants.InstanceView.Keys.ToList())
                {
                    if (plant != null && !plant.HasDisposed && (!cropsOnly || plant.Domestic))
                    {
                        GrowQueue.Enqueue(plant);
                    }
                }
                Plugin.Log.LogInfo($"[World] Growing {GrowQueue.Count} plant(s){(cropsOnly ? " (crops only)" : "")}");
                return GrowQueue.Count;
            }, 0);
        }

        public static bool Growing => GrowQueue.Count > 0;

        private static void GrowStep()
        {
            var processed = 0;
            while (GrowQueue.Count > 0 && processed++ < GrowPerFrame)
            {
                var plant = GrowQueue.Dequeue();
                Safe.Run("World.GrowPlant", () =>
                {
                    if (plant.HasDisposed || plant.CurrentPhase < 0)
                    {
                        return;
                    }
                    var t = Traverse.Create(plant);
                    var harvest = t.Field("harvestPhase").GetValue<int>();
                    var cut = t.Field("cutPhase").GetValue<int>();
                    if (harvest > 0 && plant.CurrentPhase < harvest)
                    {
                        plant.ForceHarvestPhase();
                        grown++;
                    }
                    else if (cut > 0 && plant.CurrentPhase < cut)
                    {
                        plant.ForceCutPhase();
                        grown++;
                    }
                });
            }
            if (GrowQueue.Count == 0)
            {
                Spawner.ReportExternal(true, $"Grew {grown} plant(s) to harvest / maturity.");
            }
        }

        // ----- Time & seasons -----

        public static List<string> SeasonNames()
        {
            return Safe.Run("World.Seasons", () => Repository<DateTimeSettingsData, DateTimeSettings>.Instance
                .GetData<DateTimeSettings>().Seasons.Select(s => s.Name).ToList(), new List<string>());
        }

        public static string CurrentSeasonName => Safe.Run("World.CurrentSeason", () => WorldDate.Current?.Season?.Name, null);

        /// <summary>
        /// Jumps forward to the first day of the next occurrence of the given season, using the game's own formula
        /// Season = Seasons[((StartSeasonOffset + days) / DaysInSeason) % count]. Never rewinds.
        /// </summary>
        public static bool JumpToSeason(int seasonIndex)
        {
            return Safe.Run("World.JumpSeason", () =>
            {
                var date = WorldDate.Current;
                var seasons = Repository<DateTimeSettingsData, DateTimeSettings>.Instance.GetData<DateTimeSettings>().Seasons;
                if (date == null || seasons == null || seasons.Count == 0 || seasonIndex < 0 || seasonIndex >= seasons.Count || date.DaysInSeason <= 0)
                {
                    return false;
                }
                var perSeason = date.DaysInSeason;
                var offset = date.StartSeasonOffset;
                var today = (long)date.DaysTotal;
                var seasonsTotal = (offset + today) / perSeason;
                // Next season boundary strictly after today whose season index matches the target.
                var next = seasonsTotal + 1;
                while (next % seasons.Count != seasonIndex)
                {
                    next++;
                }
                var targetDay = next * perSeason - offset;
                var prevDay = date.DaysTotal;
                var prevSeason = date.Season;
                date.DebugSeekSeason((int)targetDay, (int)(date.MinutesInDay * 0.3f)); // early morning
                NotifySeek(prevDay, prevSeason);
                Plugin.Log.LogInfo($"[World] Jumped from day {prevDay} to day {targetDay} ({date.Season?.Name})");
                return true;
            }, false);
        }

        /// <summary>Moves to the next occurrence of the given time of day (0..1); never rewinds.</summary>
        public static bool SkipToTimeOfDay(float dayPercent)
        {
            return Safe.Run("World.SkipTime", () =>
            {
                var date = WorldDate.Current;
                if (date == null)
                {
                    return false;
                }
                var prevDay = date.DaysTotal;
                var prevSeason = date.Season;
                var targetMinute = Mathf.Clamp((int)(dayPercent * date.MinutesInDay), 0, date.MinutesInDay - 1);
                var day = (int)date.DaysTotal;
                if (targetMinute <= date.MinutesSinceDay)
                {
                    day++;
                }
                date.DebugSeekSeason(day, targetMinute);
                NotifySeek(prevDay, prevSeason);
                Plugin.Log.LogInfo($"[World] Skipped forward to day {day}, minute {targetMinute} ({dayPercent:P0} of day)");
                return true;
            }, false);
        }

        private static void NotifySeek(uint prevDay, Season prevSeason)
        {
            if (Game.TryGet<WorldTimeManager>(out var time))
            {
                time.OnDebugSeekTime(prevDay, prevSeason);
            }
        }

        // ----- Weather -----

        public static List<string> WeatherEvents()
        {
            return Safe.Run("World.Weather", () => Repository<WeatherEventRepository, WeatherEvent>.Instance.GetAllItems()
                .Select(w => w.GetID()).Where(id => !string.IsNullOrEmpty(id)).Distinct().OrderBy(id => id).ToList(), new List<string>());
        }

        public static bool ForceWeather(string id)
        {
            return Safe.Run("World.ForceWeather", () =>
            {
                if (!Game.TryGet<WeatherManager>(out var weather))
                {
                    return false;
                }
                weather.DebugForceWeatherEvent(id);
                Plugin.Log.LogInfo($"[World] Weather forced: {id}");
                return true;
            }, false);
        }

        // ----- Game events -----

        public static List<EventEntry> GameEvents()
        {
            return Safe.Run("World.Events", () =>
            {
                LocalizationController loc = null;
                Game.TryGet(out loc);
                var entries = Repository<GameEventSettingsRepository, GameEvent>.Instance.GetAllItems()
                    .Where(e => e != null && !HiddenEventClasses.Contains(e.ClassName ?? string.Empty))
                    .Select(e =>
                    {
                        var key = e.LocKeys != null && e.LocKeys.Length > 0 ? LocKeyUtils.GetName(e.LocKeys) : null;
                        var name = Safe.Run("World.EventName", () => loc != null && key != null ? loc.GetText(key) : null, null);
                        if (string.IsNullOrWhiteSpace(name) || name == key)
                        {
                            name = EventLabel(e.GetID());
                        }
                        return new EventEntry { Id = e.GetID(), Name = name, Group = GroupOf(e) };
                    })
                    .ToList();

                // The game reuses one translated name for several events (three merchants are all "Merchant caravan").
                foreach (var entry in entries.GroupBy(e => e.Name).Where(g => g.Count() > 1).SelectMany(g => g).ToList())
                {
                    entry.Name = EventLabel(entry.Id);
                }
                return entries.OrderBy(e => e.Group).ThenBy(e => e.Name).ToList();
            }, new List<EventEntry>());
        }

        /// <summary>Readable names for events whose ID alone reads badly.</summary>
        private static readonly Dictionary<string, string> EventLabels = new Dictionary<string, string>
        {
            { "game_event_raid_new", "Raid" },
            { "game_event_general_goods_trader_small", "General Trader (Small)" },
            { "game_event_general_goods_trader_normal", "General Trader (Normal)" },
            { "game_event_general_goods_trader_large", "General Trader (Large)" },
            { "game_event_trader_weapons", "Weapons Trader" },
            { "game_event_trader_rare", "Rare Goods Trader" },
            { "game_event_trader_visitor", "Travelling Trader" },
            { "game_event_prisoner_merchant", "Prisoner Merchant" },
            { "game_event_trade_final", "Trade Finale" },
            { "game_event_new_worker_wounded_02", "New Worker Wounded (2)" },
            { "game_event_diplomacy_deliver_goods", "Diplomacy Gift" },
            { "game_event_rats_pest", "Rat Infestation" },
            { "game_single_polecat_event", "Polecat (Single)" },
            { "game_cow_domestic_event", "Cow Visit (Tame)" },
            { "game_sheep_domestic_event", "Sheep Visit (Tame)" },
        };

        private static string EventLabel(string id)
        {
            if (EventLabels.TryGetValue(id, out var label))
            {
                return label;
            }
            const string eventPrefix = "game_event_";
            const string animalPrefix = "game_";
            const string animalSuffix = "_event";
            if (id.StartsWith(eventPrefix))
            {
                return ItemCatalog.Prettify(id.Substring(eventPrefix.Length));
            }
            if (id.StartsWith(animalPrefix) && id.EndsWith(animalSuffix) && id.Length > animalPrefix.Length + animalSuffix.Length)
            {
                // "game_bear_event" -> "Bear Visit"; attacks are separate "game_event_bear_raid" entries.
                return ItemCatalog.Prettify(id.Substring(animalPrefix.Length, id.Length - animalPrefix.Length - animalSuffix.Length)) + " Visit";
            }
            return ItemCatalog.Prettify(id);
        }

        private static string GroupOf(GameEvent e)
        {
            var cls = e.ClassName ?? string.Empty;
            var id = e.GetID() ?? string.Empty;
            if (cls.Contains("Raid") || cls == "ShakedownEvent" || id.EndsWith("_raid"))
            {
                return "Raids";
            }
            if (cls.Contains("Trader"))
            {
                return "Merchants";
            }
            if (cls.Contains("Visitor") || cls.Contains("Worker") || cls.Contains("Beggar") || cls.Contains("Envoy") ||
                cls.Contains("Mercenar") || cls.Contains("Refuge") || cls.Contains("Runaway") || cls.Contains("Faction"))
            {
                return "Visitors";
            }
            return "Nature & Other";
        }

        public static bool TriggerEvent(EventEntry entry)
        {
            return Safe.Run("World.TriggerEvent", () =>
            {
                if (entry == null || !Game.TryGet<NSMedieval.GameEventSystem.GameEventSystem>(out var events))
                {
                    return false;
                }
                var ok = events.StartEvent(entry.Id);
                Plugin.Log.LogInfo($"[World] StartEvent({entry.Id}) -> {ok}");
                return ok;
            }, false);
        }

        /// <summary>Mirrors the native "killEnemies" command: removes every hostile NPC on the map.</summary>
        public static int ClearHostiles()
        {
            return Safe.Run("World.ClearHostiles", () =>
            {
                if (!Game.TryGet<NPCManager>(out var npcs) || !Game.TryGet<NPCController>(out var controller))
                {
                    return 0;
                }
                var enemies = npcs.IterateNPCs(n => n != null && !n.HasDisposed && n.IsEnemy()).ToList();
                foreach (var enemy in enemies)
                {
                    Safe.Run("World.ClearHostile", () =>
                    {
                        enemy.Stats.GetStat(NSMedieval.StatsSystem.StatType.Health).SetCurrent(0f);
                        controller.RemoveNPC(enemy);
                    });
                }
                Plugin.Log.LogInfo($"[World] Cleared {enemies.Count} hostile NPC(s)");
                return enemies.Count;
            }, 0);
        }

        // ----- Game speed -----

        /// <summary>
        /// Scales GameSpeedManager's private speed table (normal/fast/faster/asleep). The manager re-applies its table
        /// every tick, so this is the stable way to change speed; the original values are restored at 1x.
        /// </summary>
        private static void ApplySpeed()
        {
            if (!Game.TryGet<GameSpeedManager>(out var manager))
            {
                return;
            }
            if (manager == speedOwner && Mathf.Approximately(appliedMultiplier, SpeedMultiplier))
            {
                return;
            }
            Safe.Run("World.Speed", () =>
            {
                var speeds = Traverse.Create(manager).Field(SpeedsField).GetValue<float[]>();
                if (speeds == null)
                {
                    Plugin.Log.LogWarning("[World] GameSpeedManager speed table not found; speed multiplier unavailable.");
                    speedOwner = manager;
                    appliedMultiplier = SpeedMultiplier;
                    return;
                }
                if (manager != speedOwner || baseSpeeds == null)
                {
                    // A different manager: hand the previous one its originals back, then capture this one's.
                    RestoreSpeeds();
                    speedOwner = manager;
                    baseSpeeds = (float[])speeds.Clone();
                }
                foreach (var slot in ScaledSpeedSlots.Where(i => i < speeds.Length))
                {
                    speeds[slot] = baseSpeeds[slot] * SpeedMultiplier;
                }
                appliedMultiplier = SpeedMultiplier;
                Plugin.Log.LogInfo($"[World] Game speed multiplier x{SpeedMultiplier:0.#} (normal {speeds[1]:0.##}, fast {speeds[2]:0.##}, faster {speeds[3]:0.##})");
            });
        }

        public static void Tick()
        {
            ApplySpeed();
            if (GrowQueue.Count > 0)
            {
                GrowStep();
            }
        }
    }
}
