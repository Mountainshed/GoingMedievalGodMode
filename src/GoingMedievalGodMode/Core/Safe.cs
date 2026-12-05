using System;
using System.Collections.Generic;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// Defensive execution wrapper. A failure in one feature (e.g. after a game update) is logged once per key
    /// and never propagates into the game's call stack.
    /// </summary>
    internal static class Safe
    {
        private static readonly HashSet<string> Reported = new HashSet<string>();

        public static void Run(string key, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Report(key, e);
            }
        }

        public static T Run<T>(string key, Func<T> func, T fallback = default)
        {
            try
            {
                return func();
            }
            catch (Exception e)
            {
                Report(key, e);
                return fallback;
            }
        }

        public static void Report(string key, Exception e)
        {
            lock (Reported)
            {
                if (!Reported.Add(key))
                {
                    return;
                }
            }
            Plugin.Log?.LogError($"[{key}] {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
        }
    }
}
