using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// Applies each [HarmonyPatch] class independently so a missing/renamed game method disables only that patch.
    /// </summary>
    internal static class SafeHarmony
    {
        public enum PatchState { Applied, Skipped, Failed }

        private static readonly Dictionary<string, PatchState> States = new Dictionary<string, PatchState>();

        public static IReadOnlyDictionary<string, PatchState> Status => States;

        public static bool IsApplied(Type patchClass) =>
            States.TryGetValue(patchClass.Name, out var s) && s == PatchState.Applied;

        public static void PatchAll(Harmony harmony, Assembly assembly)
        {
            var patchClasses = AccessTools.GetTypesFromAssembly(assembly)
                .Where(t => t.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)
                .OrderBy(t => t.Name);

            foreach (var type in patchClasses)
            {
                try
                {
                    var replaced = harmony.CreateClassProcessor(type).Patch();
                    if (replaced == null || replaced.Count == 0)
                    {
                        States[type.Name] = PatchState.Skipped;
                        Plugin.Log.LogWarning($"[Harmony] {type.Name}: skipped (target not found or not applicable)");
                        continue;
                    }

                    States[type.Name] = PatchState.Applied;
                    var targets = string.Join(", ", harmony.GetPatchedMethods()
                        .Where(m => Harmony.GetPatchInfo(m)?.Owners.Contains(harmony.Id) == true)
                        .Where(m => PatchedBy(m, type))
                        .Select(m => $"{m.DeclaringType?.Name}.{m.Name}"));
                    Plugin.Log.LogInfo($"[Harmony] {type.Name}: applied -> {targets}");
                }
                catch (Exception e)
                {
                    States[type.Name] = PatchState.Failed;
                    var root = e.InnerException ?? e;
                    Plugin.Log.LogError($"[Harmony] {type.Name}: FAILED ({root.GetType().Name}: {root.Message}). This feature is disabled; the rest of the mod keeps working.");
                }
            }
        }

        private static bool PatchedBy(MethodBase target, Type patchClass)
        {
            var info = Harmony.GetPatchInfo(target);
            if (info == null)
            {
                return false;
            }
            return info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                .Any(p => p.PatchMethod.DeclaringType == patchClass);
        }
    }
}
