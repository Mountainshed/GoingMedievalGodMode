using NSEipix.Base;
using NSMedieval;
using NSMedieval.UI;
using NSMedieval.UI.PhotoMode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoingMedievalGodMode.Core
{
    /// <summary>
    /// Guarded access to game singletons. MonoSingleton&lt;T&gt;.Instance throws when no instance exists,
    /// so all mod code goes through TryGet.
    /// </summary>
    internal static class Game
    {
        private const string GameplaySceneName = "MainScene";

        public static bool TryGet<T>(out T instance) where T : MonoBehaviour
        {
            instance = null;
            try
            {
                if (!MonoSingleton<T>.IsInstantiated())
                {
                    return false;
                }
                instance = MonoSingleton<T>.Instance;
                return instance != null;
            }
            catch
            {
                instance = null;
                return false;
            }
        }

        /// <summary>The game's own name for its current language ("English", "Chinese", ...); null while it isn't known yet.</summary>
        public static string Language => TryGet<GlobalSaveController>(out var saves) ? saves.GlobalSettings?.LanguageName : null;

        public static bool InGameplayScene => SceneManager.GetActiveScene().name == GameplaySceneName;

        /// <summary>
        /// True while the player is on the colony map with the normal HUD visible
        /// (not main menu, not loading, not world map, not photo mode, not the ESC menu, not "hide UI").
        /// </summary>
        public static bool IsHudContext(out string reason)
        {
            reason = null;
            if (!InGameplayScene)
            {
                reason = "not in gameplay scene";
                return false;
            }
            if (!TryGet<UIController>(out var ui) || !ui.GameStarted)
            {
                reason = "game not started";
                return false;
            }
            if (ui.HideUI)
            {
                reason = "player hid UI";
                return false;
            }
            if (ui.InGameMenu != null && ui.InGameMenu.gameObject.activeInHierarchy)
            {
                reason = "in-game menu open";
                return false;
            }
            if (TryGet<NSMedieval.WorldMap.WorldMap>(out var worldMap) && worldMap.IsWorldMapVisible)
            {
                reason = "world map visible";
                return false;
            }
            if (TryGet<PhotoMode>(out var photo) && photo.IsPhotoModeActive)
            {
                reason = "photo mode";
                return false;
            }
            return true;
        }
    }
}
