using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Spawn;
using GoingMedievalGodMode.Features.World;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class WorldTab : ITab
    {
        private static readonly string[] SpeedLabels = WorldFeatures.SpeedOptions.Select(s => $"{s:0}x").ToArray();
        private static readonly (string label, float percent)[] TimesOfDay =
            { (N("Dawn"), 0.25f), (N("Midday"), 0.5f), (N("Dusk"), 0.75f), (N("Midnight"), 0.0f) };

        private List<string> seasons;
        private List<string> weather;
        private List<EventEntry> events;
        private Vector2 eventScroll;
        private Phrase result;

        public string Title => T("World");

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

            if (result != null)
            {
                GUILayout.Label(result.Shown, Styles.MutedLabel);
            }
        }

        private static void DrawSpeed()
        {
            GUILayout.Label(T("Game speed"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            var current = System.Array.FindIndex(WorldFeatures.SpeedOptions, s => Mathf.Approximately(s, WorldFeatures.SpeedMultiplier));
            var picked = GUILayout.SelectionGrid(Mathf.Max(0, current), SpeedLabels, SpeedLabels.Length, Styles.TabOff);
            if (picked != current)
            {
                WorldFeatures.SpeedMultiplier = WorldFeatures.SpeedOptions[picked];
            }
            GUILayout.Label(T("Multiplies the game's own Normal / Fast / Faster speeds (pause is unaffected). High multipliers are demanding on big colonies; the game still disables fast speeds during raids."), Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private void DrawGrowth()
        {
            GUILayout.Label(T("Plants"), Styles.SectionTitle);
            GUILayout.BeginHorizontal(Styles.Box);
            GUI.enabled = !WorldFeatures.Growing;
            if (GUILayout.Button(T("Instant Grow All Crops"), Styles.Button, GUILayout.Height(28)))
            {
                result = new Phrase("Growing {0} crop plant(s)…", WorldFeatures.QueueGrowAll(true));
            }
            if (GUILayout.Button(T("Instant Grow All Crops & Trees"), Styles.Button, GUILayout.Height(28)))
            {
                result = new Phrase("Growing {0} plant(s)…", WorldFeatures.QueueGrowAll(false));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void DrawTime()
        {
            GUILayout.Label(T("Season & time  (now: {0})", IsTranslated ? GameNames.Season(WorldFeatures.CurrentSeasonName) : WorldFeatures.CurrentSeasonName ?? "?"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Jump to"), Styles.Label, GUILayout.Width(70));
            for (var i = 0; i < seasons.Count; i++)
            {
                if (GUILayout.Button(GameNames.Season(seasons[i]), Styles.Button))
                {
                    result = WorldFeatures.JumpToSeason(i) ? new Phrase("Jumped forward to {0}.", GameNames.Season(seasons[i])) : new Phrase("Could not change season.");
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("Skip to"), Styles.Label, GUILayout.Width(70));
            foreach (var (label, percent) in TimesOfDay)
            {
                if (GUILayout.Button(T(label), Styles.Button))
                {
                    result = WorldFeatures.SkipToTimeOfDay(percent) ? new Phrase("Skipped forward to {0}.", T(label).ToLowerInvariant()) : new Phrase("Could not change the time.");
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(T("Time only moves forward, so nothing in your save gets a timestamp from the future."), Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private void DrawWeather()
        {
            GUILayout.Label(T("Weather"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            if (weather.Count == 0)
            {
                GUILayout.Label(T("Weather data not available yet."), Styles.MutedLabel);
            }
            else
            {
                var picked = GUILayout.SelectionGrid(-1, weather.Select(GameNames.Weather).ToArray(), 5, Styles.Button);
                if (picked >= 0)
                {
                    result = WorldFeatures.ForceWeather(weather[picked])
                        ? new Phrase("Forcing {0} for the next few hours.", GameNames.Weather(weather[picked]))
                        : new Phrase("Could not force weather.");
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawEvents()
        {
            GUILayout.Label(T("Events"), Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            if (GUILayout.Button(T("Clear All Hostile Raiders"), Styles.DangerButton, GUILayout.Height(28)))
            {
                var n = WorldFeatures.ClearHostiles();
                result = n > 0 ? new Phrase("Removed {0} hostile(s) from the map.", n) : new Phrase("No hostiles on the map.");
                Spawner.ReportExternal(true, result);
            }
            GUILayout.Label(T("Triggering an event runs the game's own event: raids attack, merchants arrive at the map edge."), Styles.MutedLabel);

            eventScroll = GUILayout.BeginScrollView(eventScroll, GUILayout.Height(Mathf.Max(160f, GodModeWindow.ContentHeight - 420f)));
            foreach (var group in events.GroupBy(e => e.Group))
            {
                GUILayout.Label(T(group.Key), Styles.MutedLabel);
                var list = group.ToList();
                var picked = GUILayout.SelectionGrid(-1, list.Select(e => e.Name).ToArray(), 3,
                    group.Key == WorldFeatures.RaidsGroup ? Styles.DangerButton : Styles.Button);
                if (picked >= 0)
                {
                    var entry = list[picked];
                    var ok = WorldFeatures.TriggerEvent(entry);
                    result = ok ? new Phrase("Started: {0}", entry.Phrase) : new Phrase("The game declined {0} right now (another event or an objective may block it).", entry.Phrase);
                    Spawner.ReportExternal(ok, result);
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }
    }
}
