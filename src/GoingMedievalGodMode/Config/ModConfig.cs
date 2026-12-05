using BepInEx.Configuration;
using UnityEngine;

namespace GoingMedievalGodMode.Config
{
    /// <summary>
    /// All persisted mod state. Lives exclusively in BepInEx\config\goingmedieval.godmode.cfg — never in a save file.
    /// </summary>
    internal static class ModConfig
    {
        public static ConfigFile File { get; private set; }

        // General
        public static ConfigEntry<bool> EnableGodModeUI;
        public static ConfigEntry<KeyCode> TogglePanelKey;
        public static ConfigEntry<KeyCode> ToggleInterfaceKey;
        public static ConfigEntry<bool> AutoDisableCheatsWhenHidden;

        // Interface
        public static ConfigEntry<bool> ShowHudButton;
        public static ConfigEntry<float> UIScale;
        public static ConfigEntry<float> HudButtonX;
        public static ConfigEntry<float> HudButtonY;
        public static ConfigEntry<float> WindowX;
        public static ConfigEntry<float> WindowY;
        public static ConfigEntry<float> WindowWidth;
        public static ConfigEntry<float> WindowHeight;
        public static ConfigEntry<bool> RememberLastTab;
        public static ConfigEntry<int> LastTab;

        public static void Bind(ConfigFile cfg)
        {
            File = cfg;

            EnableGodModeUI = cfg.Bind("General", "EnableGodModeUI", true,
                "Master switch for the God Mode HUD button and window. Also exposed in-game under Options > Game > 'God Mode Interface'.");
            TogglePanelKey = cfg.Bind("General", "TogglePanelKey", KeyCode.F8,
                "Key that opens/closes the God Mode window during gameplay.");
            ToggleInterfaceKey = cfg.Bind("General", "ToggleInterfaceKey", KeyCode.F9,
                "Key that switches the whole God Mode Interface on/off (same as the Options menu toggle). Works anywhere, including the main menu.");
            AutoDisableCheatsWhenHidden = cfg.Bind("General", "AutoDisableCheatsWhenHidden", true,
                "When the God Mode Interface is switched off (Options menu or this file), also switch off every active god-mode toggle.");

            ShowHudButton = cfg.Bind("Interface", "ShowHudButton", true,
                "Show the on-screen 'God Mode' HUD button. When hidden, the window is still available via TogglePanelKey. " +
                "Also exposed in-game under Options > Game > 'God Mode HUD Button'.");
            UIScale = cfg.Bind("Interface", "UIScale", 1.0f,
                new ConfigDescription("Scale of the God Mode window and HUD button.", new AcceptableValueRange<float>(0.6f, 2.5f)));
            HudButtonX = cfg.Bind("Interface", "HudButtonX", 1.0f,
                new ConfigDescription("Horizontal HUD button position (0 = left edge, 1 = right edge).", new AcceptableValueRange<float>(0f, 1f)));
            HudButtonY = cfg.Bind("Interface", "HudButtonY", 0.30f,
                new ConfigDescription("Vertical HUD button position (0 = top edge, 1 = bottom edge).", new AcceptableValueRange<float>(0f, 1f)));
            WindowX = cfg.Bind("Interface", "WindowX", -1f, "Saved window X position (logical pixels). -1 = centered.");
            WindowY = cfg.Bind("Interface", "WindowY", -1f, "Saved window Y position (logical pixels). -1 = centered.");
            WindowWidth = cfg.Bind("Interface", "WindowWidth", 760f, "Saved window width (logical pixels). Drag the window's bottom-right corner to resize.");
            WindowHeight = cfg.Bind("Interface", "WindowHeight", 660f, "Saved window height (logical pixels).");
            RememberLastTab = cfg.Bind("Interface", "RememberLastTab", true, "Reopen the window on the last used tab.");
            LastTab = cfg.Bind("Interface", "LastTab", 0, "Index of the last used tab.");
        }
    }
}
