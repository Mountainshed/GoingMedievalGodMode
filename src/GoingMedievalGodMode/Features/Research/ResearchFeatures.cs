using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Spawn;
using HarmonyLib;
using NSMedieval.Controllers;
using NSMedieval.Research;
using NSMedieval.UI.Utils;

namespace GoingMedievalGodMode.Features.Research
{
    internal sealed class ResearchEntry
    {
        public ResearchNodeInstance Node;
        public string Name;
        public string Search;
    }

    /// <summary>
    /// Research unlocking through the game's own paths. Unlocked research is a normal research state and is saved
    /// like legitimately researched nodes. Deliberately NOT registered as a cheat toggle: "Disable All" must never
    /// silently re-lock a player's research.
    /// </summary>
    internal static class ResearchFeatures
    {
        private static readonly MethodInfo ActivateMethod = AccessTools.Method(typeof(ResearchManager), "OnResearchActivated",
            new[] { typeof(ResearchNodeInstance), typeof(bool), typeof(bool) });
        private static readonly MethodInfo DeactivateMethod = AccessTools.Method(typeof(ResearchManager), "OnResearchDeactivated",
            new[] { typeof(ResearchNodeInstance) });

        public static bool DebugAllUnlocked => Game.TryGet<ResearchController>(out var c) && c.DebugAllUnlocked;

        /// <summary>Native "activateAllResearch": activates every node (tagged as debug-unlocked, so it can be reverted).</summary>
        public static bool UnlockAll()
        {
            return Safe.Run("Research.UnlockAll", () =>
            {
                if (!Game.TryGet<ResearchController>(out var controller))
                {
                    return false;
                }
                if (!controller.DebugAllUnlocked)
                {
                    controller.ActivateAllResearch();
                    Plugin.Log.LogInfo("[Research] All research unlocked (native)");
                }
                return true;
            }, false);
        }

        /// <summary>Reverts only the nodes the native unlock-all activated (nodes researched normally stay).</summary>
        public static bool RevertUnlockAll()
        {
            return Safe.Run("Research.Revert", () =>
            {
                if (!Game.TryGet<ResearchController>(out var controller) || !controller.DebugAllUnlocked)
                {
                    return false;
                }
                var keep = Entries().Select(e => e.Node).Where(n => n.IsActivated && !n.UnlockedUsingDebug).ToList();
                controller.ActivateAllResearch();
                RestoreDropped(keep);
                Plugin.Log.LogInfo("[Research] Debug-unlocked research reverted (native)");
                return true;
            }, false);
        }

        /// <summary>
        /// The native revert also locks every child of a reverted node, including nodes the player already had (a single
        /// unlock whose parent was not researched). That lock keeps the node's research cost booked, so each dropped node
        /// is first deactivated (releases the cost) and then activated again (books it once).
        /// </summary>
        private static void RestoreDropped(List<ResearchNodeInstance> keep)
        {
            var dropped = keep.Where(n => !n.IsActivated).ToList();
            if (dropped.Count == 0)
            {
                return;
            }
            if (ActivateMethod == null || DeactivateMethod == null || !Game.TryGet<ResearchManager>(out var manager))
            {
                Plugin.Log.LogWarning($"[Research] Revert also locked {dropped.Count} earlier unlock(s); could not restore them.");
                return;
            }
            foreach (var node in dropped)
            {
                DeactivateMethod.Invoke(manager, new object[] { node });
            }
            foreach (var node in dropped)
            {
                ActivateMethod.Invoke(manager, new object[] { node, false, true });
            }
            Plugin.Log.LogInfo($"[Research] Kept {dropped.Count} earlier unlock(s) that the native revert had locked");
        }

        public static List<ResearchEntry> Entries()
        {
            return Safe.Run("Research.Entries", () =>
            {
                if (!Game.TryGet<ResearchManager>(out var manager))
                {
                    return new List<ResearchEntry>();
                }
                var dict = Traverse.Create(manager).Field("instancesById").GetValue<Dictionary<string, ResearchNodeInstance>>();
                if (dict == null)
                {
                    Plugin.Log.LogWarning("[Research] Could not read research nodes (field 'instancesById' missing).");
                    return new List<ResearchEntry>();
                }
                LocalizationController loc = null;
                Game.TryGet(out loc);
                return dict.Values.Where(n => n?.Blueprint != null).Select(n =>
                {
                    var name = Safe.Run("Research.Name", () => loc != null ? loc.GetText(LocKeyUtils.GetName(n.Blueprint.LocKeys)) : null, null);
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        name = ItemCatalog.Prettify(n.Blueprint.GetID());
                    }
                    return new ResearchEntry { Node = n, Name = name, Search = (name + " " + n.Blueprint.GetID()).ToLowerInvariant() };
                }).OrderBy(e => e.Name).ToList();
            }, new List<ResearchEntry>());
        }

        /// <summary>Activates one node via the game's forced-unlock path (resource cost waived, parents not required).</summary>
        public static bool Unlock(ResearchNodeInstance node)
        {
            return Safe.Run("Research.Unlock", () =>
            {
                if (node == null || node.IsActivated || ActivateMethod == null || !Game.TryGet<ResearchManager>(out var manager))
                {
                    if (ActivateMethod == null)
                    {
                        Plugin.Log.LogWarning("[Research] ResearchManager.OnResearchActivated not found; per-node unlock unavailable.");
                    }
                    return false;
                }
                ActivateMethod.Invoke(manager, new object[] { node, false, true });
                Plugin.Log.LogInfo($"[Research] Unlocked {node.Blueprint.GetID()} -> {node.ResearchState}");
                return node.IsActivated;
            }, false);
        }
    }
}
