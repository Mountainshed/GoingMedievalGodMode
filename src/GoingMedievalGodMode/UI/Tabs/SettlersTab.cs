using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Features.Settlers;
using GoingMedievalGodMode.Features.Spawn;
using NSMedieval.Model;
using NSMedieval.State;
using UnityEngine;

namespace GoingMedievalGodMode.UI.Tabs
{
    internal sealed class SettlersTab : ITab
    {
        private const float RefreshSeconds = 1f;

        private List<HumanoidInstance> settlers = new List<HumanoidInstance>();
        private float nextRefresh;
        private int selectedId = -1; // -1 = all settlers
        private Vector2 settlerScroll;
        private string result;

        private List<Animal> animals;
        private Animal selectedAnimal;
        private string animalSearch = string.Empty;
        private Vector2 animalScroll;
        private int animalCount = 1;
        private bool animalTame = true;

        public string Title => "Settlers";

        public void Draw()
        {
            Refresh();
            DrawTargets();
            DrawActions();
            DrawToggles();
            DrawSkills();
            DrawSpawning();
        }

        private void Refresh()
        {
            if (Time.unscaledTime < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            settlers = SettlerFeatures.Settlers();
            if (selectedId != -1 && settlers.All(s => s.UniqueId != selectedId))
            {
                selectedId = -1;
            }
        }

        private List<HumanoidInstance> Targets()
        {
            var live = settlers.Where(s => s != null && !s.HasDisposed && !s.HasDied);
            return selectedId == -1 ? live.ToList() : live.Where(s => s.UniqueId == selectedId).ToList();
        }

        private string TargetLabel()
        {
            if (selectedId == -1)
            {
                return $"all {settlers.Count} settlers";
            }
            return settlers.FirstOrDefault(s => s.UniqueId == selectedId)?.GetFullName() ?? "selected settler";
        }

        private void DrawTargets()
        {
            GUILayout.Label("Apply to", Styles.SectionTitle);
            if (settlers.Count == 0)
            {
                GUILayout.Label("No settlers found on this map.", Styles.MutedLabel);
                return;
            }
            settlerScroll = GUILayout.BeginScrollView(settlerScroll, Styles.Box, GUILayout.Height(Mathf.Min(112f, 34f + 30f * Mathf.Ceil((settlers.Count + 1) / 4f))));
            var labels = new List<string> { $"All settlers ({settlers.Count})" };
            labels.AddRange(settlers.Select(s => s.GetFullName()));
            var index = selectedId == -1 ? 0 : 1 + settlers.FindIndex(s => s.UniqueId == selectedId);
            var picked = GUILayout.SelectionGrid(Mathf.Max(0, index), labels.ToArray(), 4, Styles.TabOff);
            if (picked != index)
            {
                selectedId = picked == 0 ? -1 : settlers[picked - 1].UniqueId;
            }
            GUILayout.EndScrollView();
        }

        private void DrawActions()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Heal Wounds & Ailments", Styles.Button, GUILayout.Height(28)))
            {
                var n = SettlerFeatures.Heal(Targets());
                result = $"Healed {n} settler(s). Wounds close on the next game tick (game must be unpaused).";
                Log(result);
            }
            if (GUILayout.Button("Max Needs & Mood", Styles.Button, GUILayout.Height(28)))
            {
                var n = SettlerFeatures.MaxNeeds(Targets());
                result = $"Refilled needs and mood for {n} settler(s).";
                Log(result);
            }
            if (GUILayout.Button("Max All Skills", Styles.Button, GUILayout.Height(28)))
            {
                var targets = Targets();
                SettlerFeatures.MaxAllSkills(targets);
                result = $"Maxed every skill for {targets.Count} settler(s).";
                Log(result);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label($"Buttons apply to: {TargetLabel()}", Styles.MutedLabel);
            if (!string.IsNullOrEmpty(result))
            {
                GUILayout.Label(result, Styles.MutedLabel);
            }
        }

        private static void DrawToggles()
        {
            GUILayout.Label("Colony-wide toggles", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            BuildTab.CheatToggle(SettlerFeatures.InvincibleCheat, "God Stats / Invincibility",
                "All your settlers take no combat damage, cannot die, and are healed continuously.");
            BuildTab.CheatToggle(SettlerFeatures.FreezeNeedsCheat, "Freeze Needs & Mood at Max",
                "Keeps sleep, food, faith, entertainment, comfort and mood topped up for every settler.");
            BuildTab.CheatToggle(SettlerFeatures.NoXpCapCheat, "Remove Daily XP Cap",
                "Settlers keep earning full XP all day. Normally XP drops to 10% once a skill's daily cap is reached.");
            BuildTab.CheatToggle(SettlerFeatures.InstantCraftCheat, "Instant Crafting / Production",
                "Workbench jobs complete almost instantly (production speed x1000). Settlers still fetch ingredients.");
            GUILayout.EndVertical();
        }

        private void DrawSkills()
        {
            GUILayout.Label($"Skills — {TargetLabel()}", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);
            var targets = Targets();
            var single = targets.Count == 1 ? targets[0] : null;
            foreach (var skill in SettlerFeatures.Skills)
            {
                GUILayout.BeginHorizontal();
                var max = SettlerFeatures.MaxSkillLevel(skill);
                var levelText = single != null ? $"{single.GetSkillLevel(skill)} / {max}" : $"max {max}";
                GUILayout.Label(ItemCatalog.Prettify(skill.ToString()), Styles.Label, GUILayout.Width(150));
                GUILayout.Label(levelText, Styles.MutedLabel, GUILayout.Width(80));
                if (GUILayout.Button("-5", Styles.Button, GUILayout.Width(40)))
                {
                    SettlerFeatures.SetSkill(targets, skill, l => l - 5);
                }
                if (GUILayout.Button("-1", Styles.Button, GUILayout.Width(40)))
                {
                    SettlerFeatures.SetSkill(targets, skill, l => l - 1);
                }
                if (GUILayout.Button("+1", Styles.Button, GUILayout.Width(40)))
                {
                    SettlerFeatures.SetSkill(targets, skill, l => l + 1);
                }
                if (GUILayout.Button("+5", Styles.Button, GUILayout.Width(40)))
                {
                    SettlerFeatures.SetSkill(targets, skill, l => l + 5);
                }
                if (GUILayout.Button("Max", Styles.Button, GUILayout.Width(50)))
                {
                    SettlerFeatures.SetSkill(targets, skill, _ => int.MaxValue);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawSpawning()
        {
            GUILayout.Label("Spawn creatures", Styles.SectionTitle);
            GUILayout.BeginVertical(Styles.Box);

            GUILayout.BeginHorizontal();
            GUILayout.Label("New settler (random traits)", Styles.Label, GUILayout.Width(200));
            if (GUILayout.Button("At Cursor", Styles.Button))
            {
                Spawner.BeginPlacement("New settler", SettlerFeatures.SpawnSettler);
            }
            if (GUILayout.Button("At Camera Center", Styles.Button))
            {
                Spawner.RunAtCameraCenter(SettlerFeatures.SpawnSettler);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            animals = animals ?? SettlerFeatures.Animals();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Animal", Styles.Label, GUILayout.Width(60));
            animalSearch = GUILayout.TextField(animalSearch ?? string.Empty, 32, Styles.TextField, GUILayout.Width(170));
            animalTame = GUILayout.Toggle(animalTame, " Tame (domestic)", Styles.Toggle, GUILayout.Width(150));
            GUILayout.Label("Count", Styles.Label, GUILayout.Width(45));
            if (GUILayout.Button("-", Styles.Button, GUILayout.Width(26)))
            {
                animalCount = Mathf.Max(1, animalCount - 1);
            }
            GUILayout.Label(animalCount.ToString(), Styles.Label, GUILayout.Width(24));
            if (GUILayout.Button("+", Styles.Button, GUILayout.Width(26)))
            {
                animalCount = Mathf.Min(20, animalCount + 1);
            }
            GUILayout.EndHorizontal();

            var term = (animalSearch ?? string.Empty).Trim().ToLowerInvariant();
            var shown = animals.Where(a => term.Length == 0 || SettlerFeatures.AnimalName(a).ToLowerInvariant().Contains(term) ||
                                           a.GetID().ToLowerInvariant().Contains(term)).ToList();
            animalScroll = GUILayout.BeginScrollView(animalScroll, GUILayout.Height(84));
            var names = shown.Select(SettlerFeatures.AnimalName).ToArray();
            var current = shown.IndexOf(selectedAnimal);
            var pick = names.Length == 0 ? -1 : GUILayout.SelectionGrid(current, names, 5, Styles.TabOff);
            if (pick >= 0 && pick != current)
            {
                selectedAnimal = shown[pick];
            }
            GUILayout.EndScrollView();

            GUI.enabled = selectedAnimal != null;
            GUILayout.BeginHorizontal();
            var animal = selectedAnimal;
            var count = animalCount;
            var tame = animalTame;
            if (GUILayout.Button(animal != null ? $"Spawn {SettlerFeatures.AnimalName(animal)} at Cursor" : "Pick an animal", Styles.Button))
            {
                Spawner.BeginPlacement($"{count} × {SettlerFeatures.AnimalName(animal)}", p => SettlerFeatures.SpawnAnimal(animal, count, tame, p), animal.GetID());
            }
            if (GUILayout.Button("At Camera Center", Styles.Button, GUILayout.Width(150)))
            {
                Spawner.RunAtCameraCenter(p => SettlerFeatures.SpawnAnimal(animal, count, tame, p));
            }
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(Spawner.LastMessage))
            {
                GUILayout.Label(Spawner.LastMessage, Styles.MutedLabel);
            }
            GUILayout.EndVertical();
        }

        private static void Log(string message) => Plugin.Log.LogInfo($"[Settlers] {message}");
    }
}
