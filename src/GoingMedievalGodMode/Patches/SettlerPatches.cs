using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Settlers;
using HarmonyLib;
using NSMedieval.Goap;
using NSMedieval.Manager;
using NSMedieval.State;
using NSMedieval.StatsSystem;

namespace GoingMedievalGodMode.Patches
{
    /// <summary>
    /// Invincibility, layer 1: melee / ranged / siege hits all compute damage here. Returning 0 makes the hit
    /// pipeline exit before any wound effectors are applied.
    /// </summary>
    [HarmonyPatch(typeof(CombatCalculator), nameof(CombatCalculator.CalculateDamage))]
    internal static class InvincibleCombatDamagePatch
    {
        private static bool Prefix(IDamageTakingAgent target, ref float __result)
        {
            if (!SettlerFeatures.IsProtected(target))
            {
                return true;
            }
            __result = 0f;
            return false;
        }
    }

    /// <summary>Invincibility, layer 2: direct damage (lightning, scripted damage) through the 3-argument overload.</summary>
    [HarmonyPatch(typeof(CombatHitManager), nameof(CombatHitManager.DealDamage),
        typeof(IDamageTakingAgent), typeof(float), typeof(IDamageDealAgent))]
    internal static class InvincibleDirectDamagePatch
    {
        private static void Prefix(IDamageTakingAgent target, ref float damage)
        {
            if (SettlerFeatures.IsProtected(target))
            {
                damage = 0f;
            }
        }
    }

    /// <summary>
    /// Invincibility, layer 3: any other cause (starvation, bleeding, fire, falls, drowning) ends in the Health
    /// stat-depleted callback. Cancel it and refill vitals instead of dying.
    /// </summary>
    [HarmonyPatch(typeof(CreatureBase), "OnHealthDepleted", typeof(object))]
    internal static class InvincibleDeathPatch
    {
        private static bool Prefix(CreatureBase __instance)
        {
            if (!SettlerFeatures.IsProtected(__instance))
            {
                return true;
            }
            Safe.Run("Patch.InvincibleDeath", () => Refill(__instance, StatType.Health, StatType.Blood, StatType.Consciousness));
            return false;
        }

        internal static void Refill(CreatureBase creature, params StatType[] stats)
        {
            foreach (var type in stats)
            {
                var stat = creature.Stats?.GetStat(type);
                stat?.SetCurrent(stat.Max);
            }
        }
    }

    /// <summary>
    /// No Daily XP Cap: HumanoidInstance.AddExperience multiplies XP by XpOverCapMultiplier (0.1) once
    /// IsXpCapReached is true. Reporting "not reached" removes that penalty (and the tooltip's cap warning).
    /// The per-day XP counter keeps running normally, so turning the toggle off restores vanilla behaviour at once.
    /// </summary>
    [HarmonyPatch(typeof(HumanoidInstance), nameof(HumanoidInstance.IsXpCapReached))]
    internal static class NoXpCapPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!SettlerFeatures.NoXpCap)
            {
                return true;
            }
            __result = false;
            return false;
        }
    }

    /// <summary>Blood depletion schedules Health = -999 next frame; cancel it for protected settlers.</summary>
    [HarmonyPatch(typeof(CreatureBase), "OnBloodDepleted", typeof(object))]
    internal static class InvincibleBloodPatch
    {
        private static bool Prefix(CreatureBase __instance)
        {
            if (!SettlerFeatures.IsProtected(__instance))
            {
                return true;
            }
            Safe.Run("Patch.InvincibleBlood", () => InvincibleDeathPatch.Refill(__instance, StatType.Blood, StatType.Health));
            return false;
        }
    }
}
