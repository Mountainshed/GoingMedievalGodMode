using BepInEx;
using BepInEx.Logging;
using GoingMedievalGodMode.Config;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.UI;
using HarmonyLib;
using UnityEngine;

namespace GoingMedievalGodMode
{
    [BepInPlugin(Guid, Name, Version)]
    [BepInProcess("Going Medieval.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "goingmedieval.godmode";
        public const string Name = "Going Medieval God Mode";
        public const string Version = "1.0.1";

        internal static ManualLogSource Log { get; private set; }

        private Harmony harmony;

        private void Awake()
        {
            Log = Logger;
            var sessionLog = SessionLog.Start(Logger.SourceName, Version);
            Log.LogInfo($"{Name} {Version} initializing" + (sessionLog != null ? $" (session log: {sessionLog.FilePath})" : ""));

            ModConfig.Bind(Config);
            Hotkeys.Init();
            Features.Build.BuildFeatures.Register();
            Features.Settlers.SettlerFeatures.Register();
            Features.World.WorldFeatures.Register();

            harmony = new Harmony(Guid);
            SafeHarmony.PatchAll(harmony, typeof(Plugin).Assembly);

            // Our own host object. It is never attached to any game/world entity and is excluded from scene saving,
            // so nothing the mod creates can end up in a save file.
            var host = new GameObject("GoingMedievalGodMode_Host") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<GodModeHost>();

            Log.LogInfo($"{Name} ready. Window key: {ModConfig.TogglePanelKey.Value}, interface key: {ModConfig.ToggleInterfaceKey.Value}, " +
                        $"interface enabled: {ModConfig.EnableGodModeUI.Value}, HUD button shown: {ModConfig.ShowHudButton.Value}");
        }
    }
}
