using System;
using System.Collections.Generic;
using System.Linq;

namespace GoingMedievalGodMode.Core
{
    /// <summary>A persistent on/off god-mode effect that shows a badge in the status bar while active.</summary>
    internal interface ICheat
    {
        string Id { get; }
        string Badge { get; }
        bool IsActive { get; }
        void SetActive(bool active);
    }

    /// <summary>Toggle backed by getter/setter delegates (typically a native game flag), wrapped defensively.</summary>
    internal sealed class DelegateCheat : ICheat
    {
        private readonly Func<bool> getter;
        private readonly Action<bool> setter;

        public DelegateCheat(string id, string badge, Func<bool> getter, Action<bool> setter)
        {
            Id = id;
            Badge = badge;
            this.getter = getter;
            this.setter = setter;
        }

        public string Id { get; }
        public string Badge { get; }
        public bool IsActive => Safe.Run($"{Id}.get", getter, false);

        public void SetActive(bool active)
        {
            Safe.Run($"{Id}.set", () =>
            {
                setter(active);
                Plugin.Log.LogInfo($"[Cheat] {Id} -> {(active ? "ON" : "off")}");
            });
        }
    }

    internal static class CheatRegistry
    {
        private static readonly List<ICheat> Cheats = new List<ICheat>();

        public static IReadOnlyList<ICheat> All => Cheats;

        public static T Register<T>(T cheat) where T : ICheat
        {
            if (Cheats.Any(c => c.Id == cheat.Id))
            {
                throw new InvalidOperationException($"Duplicate cheat id '{cheat.Id}'");
            }
            Cheats.Add(cheat);
            return cheat;
        }

        public static IEnumerable<ICheat> Active => Cheats.Where(c => c.IsActive);

        public static int DisableAll()
        {
            var count = 0;
            foreach (var cheat in Cheats.Where(c => c.IsActive).ToList())
            {
                cheat.SetActive(false);
                count++;
            }
            if (count > 0)
            {
                Plugin.Log.LogInfo($"[Cheat] Disabled {count} active toggle(s)");
            }
            return count;
        }
    }
}
