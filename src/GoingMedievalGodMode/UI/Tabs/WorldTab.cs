using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Features.Spawn;
using GoingMedievalGodMode.Features.World;
using UnityEngine;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class WorldTab : ITab
    {
        private static readonly string[] SpeedLabels = WorldFeatures.SpeedOptions.Select(s => $"{s:0}x").ToArray();
        private static readonly (string label, float percent)[] TimesOfDay =
            { ("Dawn", 0.25f), ("Midday", 0.5f), ("Dusk", 0.75f), ("Midnight", 0.0f) };

        private List<string> seasons;
        private List<string> weather;
        private List<EventEntry> events;
        private Vector2 eventScroll;
        private string result;

        public string Title => "World";

        public void Draw()
        {
            seasons = seasons != null && seasons.Count > 0 ? seasons : WorldFeatures.SeasonNames();
            weather = weather != null && weather.Count > 0 ? weather : WorldFeatures.WeatherEvents();
            events = events != null && events.Count > 0 ? events : WorldFeatures.GameEvents();

            DrawSpeed();
            DrawGrowth();
            DrawTime();
            DrawWeather();
            DrawEvents();

            if (!string.IsNullOrEmpty(result))
            {
                GUILayout.Label(result, Styles.MutedLabel);
            }
        }

        private static void DrawSpeed()
        {
            GUILayout.Label("Game speed", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            var current = System.Array.FindIndex(WorldFeatures.SpeedOptions, s => Mathf.Approximately(s, WorldFeatures.SpeedMultiplier));
            var picked = GUILayout.SelectionGrid(Mathf.Max(0, current), SpeedLabels, SpeedLabels.Length, Styles.TabOff);
            if (picked != current)
            {
                WorldFeatures.SpeedMultiplier = WorldFeatures.SpeedOptions[picked];
            }
            GUILayout.Label("Multiplies the game's own Normal / Fast / Faster speeds (pause is unaffected). " +
                            "High multipliers are demanding on big colonies; the game still disables fast speeds during raids.", Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private void DrawGrowth()
        {
            GUILayout.Label("Plants", Styles.SectionTitle);
            GUILayout.BeginHorizontal(Styles.Box);
            GUI.enabled = !WorldFeatures.Growing;
            if (GUILayout.Button("Instant Grow All Crops", Styles.Button, GUILayout.Height(28)))
            {
                result = $"Growing {WorldFeatures.QueueGrowAll(true)} crop plant(s)…";
            }
            if (GUILayout.Button("Instant Grow All Crops & Trees", Styles.Button, GUILayout.Height(28)))
            {
                result = $"Growing {WorldFeatures.QueueGrowAll(false)} plant(s)…";
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawTime()
        {
            GUILayout.Label($"Season & time  (now: {WorldFeatures.CurrentSeasonName ?? "?"})", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Jump to", Styles.Label, GUILayout.Width(70));
            for (var i = 0; i < seasons.Count; i++)
            {
                if (GUILayout.Button(ItemCatalog.Prettify(seasons[i]), Styles.Button))
                {
                    result = WorldFeatures.JumpToSeason(i) ? $"Jumped forward to {ItemCatalog.Prettify(seasons[i])}." : "Could not change season.";
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Skip to", Styles.Label, GUILayout.Width(70));
            foreach (var (label, percent) in TimesOfDay)
            {
                if (GUILayout.Button(label, Styles.Button))
                {
                    result = WorldFeatures.SkipToTimeOfDay(percent) ? $"Skipped forward to {label.ToLowerInvariant()}." : "Could not change the time.";
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Time only moves forward, so nothing in your save gets a timestamp from the future.", Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private void DrawWeather()
        {
            GUILayout.Label("Weather", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            if (weather.Count == 0)
            {
                GUILayout.Label("Weather data not available yet.", Styles.MutedLabel);
            }
            else
            {
                var picked = GUILayout.SelectionGrid(-1, weather.Select(ItemCatalog.Prettify).ToArray(), 5, Styles.Button);
                if (picked >= 0)
                {
                    result = WorldFeatures.ForceWeather(weather[picked])
                        ? $"Forcing {ItemCatalog.Prettify(weather[picked])} for the next few hours."
                        : "Could not force weather.";
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawEvents()
        {
            GUILayout.Label("Events", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            if (GUILayout.Button("Clear All Hostile Raiders", Styles.DangerButton, GUILayout.Height(28)))
            {
                var n = WorldFeatures.ClearHostiles();
                result = n > 0 ? $"Removed {n} hostile(s) from the map." : "No hostiles on the map.";
                Spawner.ReportExternal(true, result);
            }
            GUILayout.Label("Triggering an event runs the game's own event: raids attack, merchants arrive at the map edge.", Styles.MutedLabel);

            eventScroll = GUILayout.BeginScrollView(eventScroll, GUILayout.Height(Mathf.Max(160f, GodModeWindow.ContentHeight - 420f)));
            foreach (var group in events.GroupBy(e => e.Group))
            {
                GUILayout.Label(group.Key, Styles.MutedLabel);
                var list = group.ToList();
                var picked = GUILayout.SelectionGrid(-1, list.Select(e => e.Name).ToArray(), 3,
                    group.Key == "Raids" ? Styles.DangerButton : Styles.Button);
                if (picked >= 0)
                {
                    var entry = list[picked];
                    var ok = WorldFeatures.TriggerEvent(entry);
                    result = ok ? $"Started: {entry.Name}" : $"The game declined {entry.Name} right now (another event or an objective may block it).";
                    Spawner.ReportExternal(ok, result);
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }
    }
}
