using System;
using System.Collections.Generic;
using System.Linq;
using GoingMedievalGodMode.Core;
using GoingMedievalGodMode.Features.Spawn;
using NSMedieval.Model;
using NSMedieval.State;
using UnityEngine;
using static GoingMedievalGodMode.Core.Lang;

namespace GoingMedievalGodMode.UI.Tabs
{
    /// <summary>
    /// Two-column spawner: searchable list on the left; details and the spawn buttons on the right, always visible
    /// without scrolling.
    /// </summary>
    internal sealed class SpawnTab : ITab
    {
        private const int MaxListed = 200;
        private const float ListColumnWidth = 310f;

        private static readonly ItemCategory[] Categories = (ItemCategory[])Enum.GetValues(typeof(ItemCategory));
        private static readonly string[] CategoryLabels =
            
        {
            N("All"), N("Raw"), N("Food & Drink"), N("Materials"), N("Weapons"), N("Armor"), N("Clothing"), N("Books"), N("Misc"),
        };
        private static readonly int[] Presets = { 1, 10, 50, 100, 500 };

        private string search = string.Empty;
        private int categoryIndex;
        private Vector2 listScroll;
        private CatalogEntry selected;
        private int qualityIndex;
        private int materialIndex;
        private string amountText = "10";

        private List<CatalogEntry> filtered;
        private string filteredSearch;
        private int filteredCategory = -1;
        private int filteredCatalogCount = -1;

        public string Title => T("Spawn");

        public void Draw()
        {
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(ListColumnWidth));
            DrawFilters();
            DrawList();
            GUILayout.EndVertical();

            GUILayout.Space(8);

            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            DrawDetails();
            DrawActions();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
        }

        // ----- Left column -----

        private void DrawFilters()
        {
            GUILayout.BeginHorizontal();
            search = GUILayout.TextField(search ?? string.Empty, 64, Styles.TextField, GUILayout.ExpandWidth(true));
            if (GUILayout.Button(T("Clear"), Styles.Button, GUILayout.Width(52)))
            {
                search = string.Empty;
                GUIUtility.keyboardControl = 0;
            }
            if (GUILayout.Button(T("Refresh"), Styles.Button, GUILayout.Width(64)))
            {
                ItemCatalog.Invalidate();
                filtered = null;
            }
            GUILayout.EndHorizontal();

            categoryIndex = GUILayout.SelectionGrid(categoryIndex, CategoryLabels.Select(T).ToArray(), 3, Styles.TabOff);
        }

        private List<CatalogEntry> Filtered()
        {
            var catalog = ItemCatalog.Entries;
            if (filtered != null && filteredSearch == search && filteredCategory == categoryIndex && filteredCatalogCount == catalog.Count)
            {
                return filtered;
            }
            var term = (search ?? string.Empty).Trim().ToLowerInvariant();
            var category = Categories[categoryIndex];
            filtered = catalog
                .Where(e => category == ItemCategory.All || e.Category == category)
                .Where(e => term.Length == 0 || e.SearchText.Contains(term))
                .ToList();
            filteredSearch = search;
            filteredCategory = categoryIndex;
            filteredCatalogCount = catalog.Count;
            return filtered;
        }

        private void DrawList()
        {
            var items = Filtered();
            GUILayout.Label(items.Count > MaxListed
                ? T("{0} matches (first {1} shown — refine search)", items.Count, MaxListed)
                : T("{0} matches", items.Count), Styles.MutedLabel);

            var listHeight = Mathf.Max(160f, GodModeWindow.ContentHeight - 150f);
            listScroll = GUILayout.BeginScrollView(listScroll, Styles.Box, GUILayout.Height(listHeight));
            if (items.Count == 0)
            {
                GUILayout.Label(ItemCatalog.Entries.Count == 0
                    ? T("Item data not available yet — load a colony, then press Refresh.")
                    : T("Nothing matches."), Styles.MutedLabel);
            }
            foreach (var entry in items.Take(MaxListed))
            {
                var suffix = entry.HasVariants ? "  ·  " + T("equipment") : entry.IsStructure ? "  ·  " + T("structure") : string.Empty;
                if (GUILayout.Button(entry.DisplayName + suffix, entry == selected ? Styles.TabOn : Styles.Button))
                {
                    Select(entry);
                }
            }
            GUILayout.EndScrollView();
        }

        private void Select(CatalogEntry entry)
        {
            if (entry == selected)
            {
                return;
            }
            selected = entry;
            qualityIndex = entry.HasVariants ? Math.Max(0, entry.Qualities.IndexOf(ProductQuality.Good)) : 0;
            materialIndex = 0;
            if (entry.HasVariants || entry.IsStructure)
            {
                amountText = "1";
            }
            if (Spawner.PlacementActive)
            {
                Spawner.CancelPlacement(new Phrase("Item changed — press Spawn at Cursor again."));
            }
        }

        // ----- Right column -----

        private void DrawDetails()
        {
            GUILayout.BeginVertical(Styles.Box);
            if (selected == null)
            {
                GUILayout.Label(T("1. Pick an item from the list."), Styles.Label);
                GUILayout.Label(T("2. Choose quantity (and quality / material for equipment)."), Styles.Label);
                GUILayout.Label(T("3. Use a spawn button below."), Styles.Label);
                GUILayout.EndVertical();
                return;
            }

            GUILayout.Label($"<b>{selected.DisplayName}</b>", Rich());
            GUILayout.Label($"{selected.Key}  ·  {T(CategoryLabels[(int)selected.Category])}", Styles.MutedLabel);

            if (selected.HasVariants)
            {
                if (selected.Qualities.Count > 0)
                {
                    GUILayout.Label(T("Quality"), Styles.MutedLabel);
                    qualityIndex = Mathf.Clamp(qualityIndex, 0, selected.Qualities.Count - 1);
                    qualityIndex = GUILayout.SelectionGrid(qualityIndex, selected.Qualities.Select(GameNames.Quality).ToArray(),
                        Math.Min(3, selected.Qualities.Count), Styles.TabOff);
                }
                if (selected.Materials.Count > 1 || (selected.Materials.Count == 1 && !string.IsNullOrEmpty(selected.Materials[0])))
                {
                    GUILayout.Label(T("Material"), Styles.MutedLabel);
                    materialIndex = Mathf.Clamp(materialIndex, 0, selected.Materials.Count - 1);
                    materialIndex = GUILayout.SelectionGrid(materialIndex,
                        selected.Materials.Select(GameNames.Material).ToArray(),
                        Math.Min(3, selected.Materials.Count), Styles.TabOff);
                }
            }

            if (selected.IsStructure)
            {
                GUILayout.Label(T("Structure piles spawn one at a time; install them like a moved building."), Styles.MutedLabel);
            }
            else
            {
                GUILayout.Label(T("Quantity"), Styles.MutedLabel);
                GUILayout.BeginHorizontal();
                amountText = GUILayout.TextField(amountText ?? "1", 5, Styles.TextField, GUILayout.Width(64));
                amountText = new string(amountText.Where(char.IsDigit).ToArray());
                foreach (var preset in Presets)
                {
                    if (GUILayout.Button(preset.ToString(), Styles.Button, GUILayout.Width(44)))
                    {
                        amountText = preset.ToString();
                        GUIUtility.keyboardControl = 0;
                    }
                }
                GUILayout.EndHorizontal();
                if (selected.HasVariants)
                {
                    GUILayout.Label(T("Equipment does not stack: up to {0} per spawn.", Spawner.MaxEquipmentAmount), Styles.MutedLabel);
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawActions()
        {
            var resource = Resolve();
            GUILayout.BeginVertical(Styles.Box);
            GUI.enabled = resource != null;

            if (Spawner.PlacementActive)
            {
                if (GUILayout.Button(T("Stop Placing  (Esc / right-click)"), Styles.DangerButton, GUILayout.Height(30)))
                {
                    Spawner.CancelPlacement();
                }
            }
            else if (GUILayout.Button(T("Spawn at Cursor  (then click the map)"), Styles.TabOn, GUILayout.Height(30)))
            {
                GUIUtility.keyboardControl = 0;
                Spawner.BeginPlacement(resource, Amount(resource), SelectedLabel());
            }

            if (GUILayout.Button(T("Spawn at Camera Center"), Styles.Button, GUILayout.Height(26)))
            {
                Spawner.SpawnAtCameraCenter(resource, Amount(resource));
            }

            GUI.enabled = resource != null && Spawner.HasSelection;
            if (GUILayout.Button(Spawner.HasSelection ? T("Spawn at Selected Object") : T("Spawn at Selected (select something on the map)"),
                    Styles.Button, GUILayout.Height(26)))
            {
                Spawner.SpawnAtSelection(resource, Amount(resource));
            }
            GUI.enabled = true;

            if (Spawner.LastMessage != null)
            {
                GUILayout.Label(Spawner.LastMessage.Shown, Styles.MutedLabel);
            }
            GUILayout.EndVertical();
        }

        private Resource Resolve()
        {
            if (selected == null)
            {
                return null;
            }
            if (!selected.HasVariants)
            {
                return selected.Single;
            }
            var quality = selected.Qualities.Count > 0 ? selected.Qualities[Mathf.Clamp(qualityIndex, 0, selected.Qualities.Count - 1)] : ProductQuality.None;
            var material = selected.Materials.Count > 0 ? selected.Materials[Mathf.Clamp(materialIndex, 0, selected.Materials.Count - 1)] : string.Empty;
            return selected.Resolve(quality, material);
        }

        private Phrase SelectedLabel()
        {
            if (selected == null || !selected.HasVariants)
            {
                return selected == null ? null : Phrase.Name(IsTranslated ? ItemCatalog.Prettify(selected.Key) : selected.DisplayName, selected.DisplayName);
            }
            var english = new List<string>();
            var parts = new List<string>();
            if (selected.Qualities.Count > 0)
            {
                var quality = selected.Qualities[Mathf.Clamp(qualityIndex, 0, selected.Qualities.Count - 1)];
                english.Add(quality.ToString());
                parts.Add(GameNames.Quality(quality));
            }
            var material = selected.Materials.Count > 0 ? selected.Materials[Mathf.Clamp(materialIndex, 0, selected.Materials.Count - 1)] : null;
            if (!string.IsNullOrEmpty(material))
            {
                english.Add(ItemCatalog.Prettify(material));
                parts.Add(GameNames.Material(material));
            }
            parts.Add(selected.DisplayName);
            english.Add(IsTranslated ? ItemCatalog.Prettify(selected.Key) : selected.DisplayName);
            return Phrase.Name(string.Join(" ", english), string.Join(" ", parts));
        }

        private int Amount(Resource resource)
        {
            if (selected != null && selected.IsStructure)
            {
                return 1;
            }
            int.TryParse(amountText, out var amount);
            var clamped = Spawner.ClampAmount(resource, amount);
            amountText = clamped.ToString();
            return clamped;
        }

        private static GUIStyle rich;

        private static GUIStyle Rich() => rich ?? (rich = new GUIStyle(Styles.Label) { richText = true, fontSize = 15 });
    }
}
