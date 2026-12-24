using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using GoingMedievalGodMode.Core;
using NSEipix.Repository;
using NSMedieval.Model;
using NSMedieval.Repository;
using NSMedieval.State;
using NSMedieval.Types;
using NSMedieval.UI.Utils;

namespace GoingMedievalGodMode.Features.Spawn
{
    internal enum ItemCategory { All, Raw, Food, Materials, Weapons, Armor, Clothing, Books, Misc }

    /// <summary>One spawnable entry. Quality equipment is grouped by ProtoId and resolved by (quality, material).</summary>
    internal sealed class CatalogEntry
    {
        public string Key;
        public string DisplayName;
        public string SearchText;
        public ItemCategory Category;
        public bool IsStructure;
        public Resource Single;
        public List<Resource> Variants;
        public List<ProductQuality> Qualities;
        public List<string> Materials;

        public bool HasVariants => Variants != null && Variants.Count > 0;

        public Resource Resolve(ProductQuality quality, string material)
        {
            if (!HasVariants)
            {
                return Single;
            }
            return Variants.FirstOrDefault(v => v.Quality == quality && v.Material == material)
                   ?? Variants.FirstOrDefault(v => v.Quality == quality)
                   ?? Variants.FirstOrDefault(v => v.Material == material)
                   ?? Variants[0];
        }
    }

    internal static class ItemCatalog
    {
        private static readonly HashSet<string> ExcludedIds = new HashSet<string> { "enemy_carcass", "human_carcass" };

        private const ResourceCategory FoodFlags = ResourceCategory.CtgVegetable | ResourceCategory.CtgFruit | ResourceCategory.CtgMeal |
                                                   ResourceCategory.CtgEdible | ResourceCategory.CtgMeat | ResourceCategory.CtgRawMeat |
                                                   ResourceCategory.CtgAlcohol | ResourceCategory.CtgFodder;

        private const ResourceCategory MaterialFlags = ResourceCategory.CtgBuildMat | ResourceCategory.CtgMetal | ResourceCategory.CtgClothMat |
                                                       ResourceCategory.CtgLeatherMat | ResourceCategory.CtgTextileMat | ResourceCategory.CtgFuel |
                                                       ResourceCategory.CtgGold | ResourceCategory.CtgCookingMat | ResourceCategory.CtgAlcoholMat;

        private static List<CatalogEntry> entries;

        public static IReadOnlyList<CatalogEntry> Entries => entries ?? (entries = Build());

        public static void Invalidate() => entries = null;

        private static List<CatalogEntry> Build()
        {
            return Safe.Run("Spawn.Catalog", () =>
            {
                var all = Repository<ResourceRepository, Resource>.Instance.GetAllItems()
                    .Where(r => r != null && !r.HideInGame && !r.Tainted && !IsExcluded(r))
                    .ToList();

                var result = new List<CatalogEntry>();

                foreach (var res in all.Where(r => !r.HasQuality))
                {
                    var isStructure = !string.IsNullOrEmpty(res.BuildingBlueprintID);
                    result.Add(Finish(new CatalogEntry
                    {
                        Key = res.GetID(),
                        DisplayName = NameOf(res),
                        Category = isStructure ? ItemCategory.Misc : Classify(res),
                        IsStructure = isStructure,
                        Single = res,
                    }));
                }

                foreach (var group in all.Where(r => r.HasQuality && !string.IsNullOrEmpty(r.ProtoId)).GroupBy(r => r.ProtoId))
                {
                    var variants = group.ToList();
                    var first = variants[0];
                    result.Add(Finish(new CatalogEntry
                    {
                        Key = group.Key,
                        DisplayName = NameOf(first),
                        Category = Classify(first),
                        Variants = variants,
                        Qualities = variants.Select(v => v.Quality).Where(q => q != ProductQuality.None).Distinct().OrderBy(q => q).ToList(),
                        Materials = variants.Select(v => v.Material).Distinct().OrderBy(m => m).ToList(),
                    }));
                }

                result.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
                Plugin.Log.LogInfo($"[Spawn] Catalog built: {result.Count} entries from {all.Count} spawnable resources " +
                                   $"({result.Count(e => e.HasVariants)} equipment groups, {result.Count(e => e.IsStructure)} structures)");
                return result;
            }, new List<CatalogEntry>());
        }

        private static CatalogEntry Finish(CatalogEntry entry)
        {
            entry.SearchText = (entry.DisplayName + " " + entry.Key).ToLowerInvariant();
            return entry;
        }

        private static bool IsExcluded(Resource r)
        {
            // Carcasses and trophies need a source creature (special ResourceInstance subclasses); skip them.
            if (ExcludedIds.Contains(r.GetID()))
            {
                return true;
            }
            if ((r.Category & (ResourceCategory.CtgCarcass | ResourceCategory.CtgHumanCarcass)) != 0)
            {
                return true;
            }
            var group = r.SortingGroup ?? string.Empty;
            return group.StartsWith("Carcass", StringComparison.Ordinal) || group == "Trophy";
        }

        private static ItemCategory Classify(Resource r)
        {
            var g = r.SortingGroup ?? string.Empty;
            if (g.StartsWith("Melee") || g.StartsWith("Weapon") || g.StartsWith("Ammo"))
            {
                return ItemCategory.Weapons;
            }
            if (g.StartsWith("Armor") || g.StartsWith("Warfare"))
            {
                return ItemCategory.Armor;
            }
            if (g.StartsWith("Apparel"))
            {
                return ItemCategory.Clothing;
            }
            if (g == "Books" || g == "Skillbooks" || g == "Grandbook" || (r.Category & ResourceCategory.CtgResearch) != 0)
            {
                return ItemCategory.Books;
            }
            if (g.StartsWith("Food") || g.StartsWith("Meal") || g == "Water" || g == "Fodder")
            {
                return ItemCategory.Food;
            }
            if (g == "MaterialUnrefined" || g == "Seeds")
            {
                return ItemCategory.Raw;
            }
            if (g == "MaterialManufactured" || g == "Textiles" || g == "Coin")
            {
                return ItemCategory.Materials;
            }

            // Unknown (e.g. modded) sorting groups: fall back to category flags.
            if ((r.Category & FoodFlags) != 0)
            {
                return ItemCategory.Food;
            }
            if ((r.Category & MaterialFlags) != 0)
            {
                return ItemCategory.Materials;
            }
            return ItemCategory.Misc;
        }

        /// <summary>The item's name for the screen, with an English one for the log.</summary>
        public static Phrase PhraseFor(Resource r)
        {
            var english = Prettify(r.GetID());
            return Phrase.Name(english, Lang.IsTranslated ? NameOf(r) : english);
        }

        private static string NameOf(Resource r)
        {
            var name = Safe.Run("Spawn.Name", () => ResourceUtils.GetLocalizedResourceName(r, false, false), null);
            if (!string.IsNullOrEmpty(name))
            {
                name = Regex.Replace(name, "<.*?>", string.Empty); // TMP rich-text/sprite tags
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                name = Prettify(r.HasQuality && !string.IsNullOrEmpty(r.ProtoId) ? r.ProtoId : r.GetID());
            }
            return name.Trim();
        }

        public static string Prettify(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "?";
            }
            // Split camelCase first ("AnimalHandling"): title-casing alone would flatten it to "Animalhandling".
            var text = Regex.Replace(id.Replace('_', ' '), "(?<=[a-z])(?=[A-Z])", " ");
            text = text.Replace("Intelectual", "Intellectual"); // the game's own spelling of the ID
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text);
        }
    }
}
