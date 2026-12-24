using System;
using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Spawn;
using NSEipix;
using NSEipix.Base;
using NSEipix.Repository;
using NSMedieval;
using NSMedieval.Controllers;
using NSMedieval.Manager;
using NSMedieval.Model;
using NSMedieval.Repository;
using NSMedieval.State;
using NSMedieval.StatsSystem;
using NSMedieval.Types;
using NSMedieval.UI.Utils;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.Features.Settlers
{
    /// <summary>
    /// Settler &amp; colony features. All effects use the game's own stat / wound / skill APIs, so the resulting values
    /// are ordinary save data — no modifiers, components or custom types are added to any settler.
    /// </summary>
    internal static class SettlerFeatures
    {
        /// <summary>"Heal" restores these to their maximum (in this game 100 = good for every one of them).</summary>
        private static readonly StatType[] VitalStats =
        {
            StatType.Health, StatType.Blood, StatType.Consciousness, StatType.Pain, StatType.Stomach, StatType.Inebriated,
            StatType.Malnutrition, StatType.Breath, StatType.TemperatureCold, StatType.TemperatureHot,
        };

        /// <summary>"Max needs" fills these.</summary>
        private static readonly StatType[] NeedStats =
        {
            StatType.Sleep, StatType.Hunger, StatType.Faith, StatType.Alcohol, StatType.Entertaiment,
            StatType.EntertainmentInt, StatType.EntertainmentRanged, StatType.EntertainmentDex, StatType.EntertainmentPrecision,
            StatType.Social, StatType.Comfort, StatType.Beauty, StatType.Dryness,
            StatType.FoodTypeA, StatType.FoodTypeB, StatType.FoodTypeC, StatType.Mood,
        };

        private const float InstantCraftMultiplier = 1000f;
        private const float TickSeconds = 1.5f;

        public static readonly SkillType[] Skills =
            ((SkillType[])Enum.GetValues(typeof(SkillType))).Where(s => s != SkillType.None).ToArray();

        // Mod-owned runtime toggles.
        public static bool Invincible;
        public static bool FreezeNeeds;
        public static bool NoXpCap;

        private static float previousProductionMultiplier = 1f;
        private static float nextTick;

        public static ICheat InvincibleCheat { get; private set; }
        public static ICheat FreezeNeedsCheat { get; private set; }
        public static ICheat InstantCraftCheat { get; private set; }
        public static ICheat NoXpCapCheat { get; private set; }

        public static void Register()
        {
            InvincibleCheat = CheatRegistry.Register(new DelegateCheat("settlers.invincible", N("Invincible"),
                () => Invincible, v => Invincible = v));
            FreezeNeedsCheat = CheatRegistry.Register(new DelegateCheat("settlers.freeze", N("Needs Frozen"),
                () => FreezeNeeds, v => FreezeNeeds = v));
            NoXpCapCheat = CheatRegistry.Register(new DelegateCheat("settlers.xpcap", N("No XP Cap"),
                () => NoXpCap, v => NoXpCap = v));
            InstantCraftCheat = CheatRegistry.Register(new DelegateCheat("settlers.craft", N("Instant Craft"),
                () => Game.TryGet<ProductionManager>(out var p) && p.GlobalSpeedMultiplier >= InstantCraftMultiplier,
                v =>
                {
                    if (!Game.TryGet<ProductionManager>(out var p))
                    {
                        return;
                    }
                    if (v)
                    {
                        if (p.GlobalSpeedMultiplier < InstantCraftMultiplier)
                        {
                            previousProductionMultiplier = p.GlobalSpeedMultiplier;
                        }
                        p.GlobalSpeedMultiplier = InstantCraftMultiplier;
                    }
                    else
                    {
                        p.GlobalSpeedMultiplier = previousProductionMultiplier > 0f && previousProductionMultiplier < InstantCraftMultiplier
                            ? previousProductionMultiplier : 1f;
                    }
                }));
        }

        public static void ResetRuntimeState()
        {
            Invincible = false;
            FreezeNeeds = false;
            NoXpCap = false;
            previousProductionMultiplier = 1f;
        }

        // ----- Targets -----

        /// <summary>Player settlers on the current map (alive, not disposed).</summary>
        public static List<HumanoidInstance> Settlers()
        {
            return Safe.Run("Settlers.List", () =>
            {
                if (!MonoSingleton<WorkerManager>.IsInstantiated())
                {
                    return new List<HumanoidInstance>();
                }
                return WorkerManager.WorkersHere
                    .Where(h => h != null && !h.HasDisposed && !h.HasDied)
                    .OrderBy(h => h.GetFullName())
                    .ToList();
            }, new List<HumanoidInstance>());
        }

        public static bool IsProtected(object target) =>
            Invincible && target is HumanoidInstance h && !h.HasDisposed && h.IsLabourer();

        // ----- Actions -----

        public static int Heal(IEnumerable<HumanoidInstance> targets)
        {
            var count = 0;
            foreach (var h in targets)
            {
                Safe.Run("Settlers.Heal", () =>
                {
                    // Zero severity: the game's own effector tick (WoundUtils.Tick) then ends each wound naturally.
                    foreach (var effector in h.Stats.GetActiveEffectors())
                    {
                        var wound = effector.WoundInfo;
                        if (wound != null)
                        {
                            wound.CurrentSeverity = 0f;
                            wound.NeedTend = false;
                            wound.NeedRest = false;
                        }
                    }
                    FillStats(h, VitalStats);
                    h.UpdateBloodLoss();
                    count++;
                });
            }
            return count;
        }

        public static int MaxNeeds(IEnumerable<HumanoidInstance> targets)
        {
            var count = 0;
            foreach (var h in targets)
            {
                Safe.Run("Settlers.Needs", () =>
                {
                    FillStats(h, NeedStats);
                    count++;
                });
            }
            return count;
        }

        private static void FillStats(CreatureBase creature, IEnumerable<StatType> stats)
        {
            foreach (var type in stats)
            {
                var stat = creature.Stats?.GetStat(type);
                if (stat != null && stat.Current < stat.Max)
                {
                    stat.SetCurrent(stat.Max);
                }
            }
        }

        public static int MaxSkillLevel(SkillType skill) =>
            Safe.Run("Settlers.MaxLevel", () => Repository<SkillLevelsRepository, SkillLevels>.Instance.GetXpRequirements(skill).Length - 1, 20);

        public static void SetSkill(IEnumerable<HumanoidInstance> targets, SkillType skill, Func<int, int> newLevel)
        {
            var max = MaxSkillLevel(skill);
            foreach (var h in targets)
            {
                Safe.Run("Settlers.Skill", () =>
                {
                    var level = Mathf.Clamp(newLevel(h.GetSkillLevel(skill)), 0, max);
                    h.SetSkillLevel(skill, level);
                });
            }
        }

        public static void MaxAllSkills(IEnumerable<HumanoidInstance> targets)
        {
            var list = targets.ToList();
            foreach (var skill in Skills)
            {
                SetSkill(list, skill, _ => int.MaxValue);
            }
        }

        // ----- Spawning creatures -----

        public static bool SpawnSettler(Vector3 position)
        {
            return Safe.Run("Settlers.SpawnSettler", () =>
            {
                if (!Game.TryGet<WorkerGenerator>(out var generator) || !Game.TryGet<WorkerController>(out var controller))
                {
                    Spawner.ReportExternal(false, new Phrase("Settler spawning is not available right now."));
                    return false;
                }
                var humanoid = generator.GenerateWorker();
                humanoid.UpdatePosition(position);
                controller.CreateWorker(humanoid);
                StartAgentSoon(() => humanoid.GetGoapAgent()?.StartTicker());
                Spawner.ReportExternal(true, new Phrase("New settler {0} arrived at {1:0},{2:0},{3:0}", humanoid.GetFullName(), position.x, position.y, position.z));
                return true;
            }, false);
        }

        public static List<Animal> Animals()
        {
            return Safe.Run("Settlers.Animals", () => Repository<AnimalBaseRepository, Animal>.Instance.GetAllItems()
                .Where(a => a != null && a.LifePhases != null && a.LifePhases.Count > 0)
                .OrderBy(AnimalName)
                .ToList(), new List<Animal>());
        }

        public static string AnimalName(Animal animal)
        {
            var text = Safe.Run("Settlers.AnimalName", () =>
                Game.TryGet<LocalizationController>(out var loc) ? loc.GetText(LocKeyUtils.GetName(animal.GetLocKeys())) : null, null);
            return string.IsNullOrWhiteSpace(text) ? ItemCatalog.Prettify(animal.GetID()) : text;
        }

        /// <summary>The animal's name for the screen, with an English one for the log.</summary>
        public static Phrase AnimalPhrase(Animal animal)
        {
            var name = AnimalName(animal);
            return Phrase.Name(IsTranslated ? ItemCatalog.Prettify(animal.GetID()) : name, name);
        }

        public static bool SpawnAnimal(Animal animal, int count, bool domestic, Vector3 position)
        {
            return Safe.Run("Settlers.SpawnAnimal", () =>
            {
                if (animal == null || !Game.TryGet<AnimalManager>(out var animals))
                {
                    Spawner.ReportExternal(false, new Phrase("Pick an animal first."));
                    return false;
                }
                var adultPhase = animal.LifePhases.Count - 1;
                for (var i = 0; i < count; i++)
                {
                    var sex = UnityEngine.Random.value < 0.5f ? BodyType.Male : BodyType.Female;
                    var spawned = animals.SpawnAnimal(animal.GetID(), position, sex, adultPhase, 0f, false,
                        domestic ? AnimalType.Domestic : AnimalType.Wild);
                    StartAgentSoon(() => spawned?.GetGoapAgent()?.StartTicker());
                }
                Spawner.ReportExternal(true, new Phrase("Spawned {0} × {1} ({2})", count, AnimalPhrase(animal), new Phrase(domestic ? N("tame") : N("wild"))));
                return true;
            }, false);
        }

        /// <summary>Native spawn commands start the AI ticker half a second after creation; mirror that.</summary>
        private static void StartAgentSoon(Action start)
        {
            if (MonoSingleton<TaskController>.IsInstantiated())
            {
                MonoSingleton<TaskController>.Instance.WaitFor(0.5f).Then(() => Safe.Run("Settlers.StartAgent", start));
            }
            else
            {
                Safe.Run("Settlers.StartAgent", start);
            }
        }

        // ----- Per-frame -----

        public static void Tick()
        {
            if ((!Invincible && !FreezeNeeds) || Time.unscaledTime < nextTick)
            {
                return;
            }
            nextTick = Time.unscaledTime + TickSeconds;
            var settlers = Settlers();
            if (settlers.Count == 0)
            {
                return;
            }
            if (Invincible)
            {
                Heal(settlers.Where(h => h.IsLabourer()));
            }
            if (FreezeNeeds)
            {
                MaxNeeds(settlers);
            }
        }
    }
}
