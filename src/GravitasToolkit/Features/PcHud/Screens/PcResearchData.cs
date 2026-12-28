using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The researches of this colony as the Research window shows them, from the game's own data: branches and places in the
    /// tree (Techs, TechTreeTitles), what each unlocks (TechItems) and what can then be made (ComplexRecipeManager). Built
    /// once per colony; the search reads names first, then the game's own search terms and descriptions.
    /// </summary>
    internal sealed class PcResearchData
    {
        /// <summary>A building, an item or a recipe that a research gives.</summary>
        public sealed class Unlock
        {
            public string Name;
            public Sprite Icon;
            /// <summary>Where the recipe is made, or null: not a recipe.</summary>
            public string Station;
            public readonly List<string> Makes = new List<string>();
            /// <summary>The game's item, or null for a recipe it does not list as one.</summary>
            public string Item;
        }

        public sealed class Entry
        {
            public Tech Tech;
            public string Name;
            public Branch Branch;
            public readonly List<Unlock> Unlocks = new List<Unlock>();
        }

        public sealed class Branch
        {
            public string Name;
            public Sprite Icon;
            public readonly List<Entry> Entries = new List<Entry>();
        }

        /// <summary>A line of the search: a thing a research gives, something made there, or the research itself.</summary>
        public sealed class Hit
        {
            public string Name;
            public Entry Entry;
            /// <summary>Null for the research itself.</summary>
            public Unlock Unlock;
            /// <summary>It is made at <see cref="Unlock"/>.</summary>
            public bool Made;

            public int Kind => Unlock == null ? 2 : Made ? 1 : 0;
        }

        private const int MaxHits = 40;

        /// <summary>With fewer lines than this by name, the game's own search adds what its terms and descriptions match.</summary>
        private const int FewHits = 8;
        private const int Alike = 5;

        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            { "_Food", "icon_category_food" }, { "_Power", "icon_category_electrical" }, { "_Solids", "icon_category_shipping" },
            { "_ColonyDevelopment", "icon_category_base" }, { "_RadiationTech", "icon_category_radiation" }, { "_Medicine", "icon_category_medical" },
            { "_Liquids", "icon_category_plumbing" }, { "_Gases", "icon_category_ventilation" }, { "_Suits", "overlay_suit" },
            { "_Decor", "icon_category_furniture" }, { "_Computers", "icon_category_automation" }, { "_Rockets", "icon_category_rocketry" },
        };

        public readonly List<Branch> Branches = new List<Branch>();
        private readonly Dictionary<Tech, Entry> entries = new Dictionary<Tech, Entry>();
        private readonly List<Hit> index = new List<Hit>();
        private Dictionary<string, SearchUtil.TechCache> terms;

        private static PcResearchData current;

        /// <summary>This colony's, built when first asked for.</summary>
        public static PcResearchData Current => current ?? (current = new PcResearchData());

        /// <summary>Colony left, or the interface goes.</summary>
        public static void Drop() => current = null;

        private PcResearchData()
        {
            List<ComplexRecipe> recipes = ComplexRecipeManager.Get().recipes
                .Where(recipe => Game.IsCorrectDlcActiveForCurrentSave(recipe) && !recipe.IsAnyProductDeprecated() && recipe.fabricators != null).ToList();
            // By where they stand in the game's tree: Tech.category is that of the research before it for some.
            List<TechTreeTitle> titles = Db.Get().TechTreeTitles.resources.OrderBy(title => title.center.y).ToList();
            foreach (IGrouping<TechTreeTitle, Tech> group in Db.Get().Techs.resources
                .GroupBy(tech => titles.Find(title => title.center.y >= tech.center.y) ?? titles[titles.Count - 1]).OrderByDescending(group => group.Key.center.y))
            {
                Branch branch = new Branch { Name = UiText.Plain(group.Key.Name) };
                foreach (Tech tech in group)
                {
                    Entry entry = new Entry { Tech = tech, Name = UiText.Plain(tech.Name), Branch = branch };
                    AddUnlocks(entry, recipes);
                    branch.Entries.Add(entry);
                    entries[tech] = entry;
                    AddHits(entry);
                }
                branch.Icon = Icons.TryGetValue(group.Key.Id, out string icon) ? Assets.GetSprite(icon) : PictureOf(branch.Entries[0]);
                Branches.Add(branch);
            }
        }

        public Entry Of(Tech tech) => entries.TryGetValue(tech, out Entry entry) ? entry : null;

        public static Sprite PictureOf(Entry entry) => entry.Unlocks.Count > 0 ? entry.Unlocks[0].Icon : Assets.GetSprite("research_type_alpha_icon");

        private static void AddUnlocks(Entry entry, List<ComplexRecipe> recipes)
        {
            foreach (TechItem item in entry.Tech.unlockedItems.Where(item => Game.IsCorrectDlcActiveForCurrentSave(item)))
            {
                Unlock unlock = new Unlock { Name = UiText.Plain(item.Name), Icon = item.UISprite(), Item = item.Id };
                foreach (ComplexRecipe recipe in recipes.Where(recipe => string.IsNullOrEmpty(recipe.requiredTech) && recipe.fabricators.Contains(item.Id)))
                {
                    foreach (string product in Products(recipe).Where(product => !unlock.Makes.Contains(product)))
                    {
                        unlock.Makes.Add(product);
                    }
                }
                // The game lists some recipes as items, under the id of what they make.
                ComplexRecipe own = unlock.Makes.Count > 0 || Assets.GetBuildingDef(item.Id) != null ? null : recipes.Find(recipe => IsOf(recipe, item.Id));
                if (own != null)
                {
                    unlock.Name = NameOf(own.FirstResult);
                    unlock.Station = StationOf(own);
                }
                entry.Unlocks.Add(unlock);
            }
            foreach (ComplexRecipe recipe in recipes.Where(recipe => recipe.requiredTech == entry.Tech.Id && recipe.fabricators.Count > 0))
            {
                string name = Products(recipe).FirstOrDefault();
                if (name == null)
                {
                    continue;
                }
                if (!entry.Unlocks.Exists(known => known.Name == name))
                {
                    entry.Unlocks.Add(new Unlock { Name = name, Icon = Def.GetUISprite(recipe.FirstResult).first, Station = StationOf(recipe) });
                }
            }
        }

        private static bool IsOf(ComplexRecipe recipe, string item)
        {
            return recipe.fabricators.Count > 0 && recipe.results.Length > 0
                && string.Equals(recipe.FirstResult.Name.Replace("_", string.Empty), item.Replace("_", string.Empty), StringComparison.OrdinalIgnoreCase);
        }

        private static string StationOf(ComplexRecipe recipe) => NameOf(recipe.fabricators[0]);

        private static string NameOf(Tag prefab) => UiText.Plain(Assets.TryGetPrefab(prefab)?.GetProperName() ?? prefab.ProperName());

        private static IEnumerable<string> Products(ComplexRecipe recipe)
        {
            return recipe.results.Where(result => result.material.IsValid && Assets.TryGetPrefab(result.material) != null).Select(result => NameOf(result.material));
        }

        private void AddHits(Entry entry)
        {
            foreach (Unlock unlock in entry.Unlocks)
            {
                index.Add(new Hit { Name = unlock.Name, Entry = entry, Unlock = unlock });
                foreach (string made in unlock.Makes)
                {
                    index.Add(new Hit { Name = made, Entry = entry, Unlock = unlock, Made = true });
                }
            }
            index.Add(new Hit { Name = entry.Name, Entry = entry });
        }

        /// <summary>What a typed text finds: names that begin with it, then names that hold it, then what the game's search finds.</summary>
        public List<Hit> Find(string query)
        {
            List<Hit> hits = index.Where(hit => At(hit, query) >= 0)
                .OrderBy(hit => At(hit, query) == 0 ? 0 : 1).ThenBy(hit => hit.Kind).ThenBy(hit => hit.Name.Length).Take(MaxHits).ToList();
            if (hits.Count < FewHits)
            {
                Bind(query);
                List<Hit> more = index.Where(hit => hit.Kind == 0 && hit.Unlock.Item != null && !hits.Exists(known => known.Unlock == hit.Unlock)
                    && Tagged(Terms(hit), query)).ToList();
                // Its terms also match words that are only alike ("tile" for "toilet"): those stay out when some match better.
                int best = more.Count > 0 ? more.Max(TermScore) : 0;
                hits.AddRange(more.Where(hit => TermScore(hit) >= best - Alike || At(Terms(hit).nameDescSearchTerms.nameDesc.desc.text, query) >= 0)
                    .OrderByDescending(TermScore).Take(FewHits));
            }
            return hits;
        }

        /// <summary>The game's search terms match, or its description holds the text: its loose matches on descriptions are left out.</summary>
        private static bool Tagged(SearchUtil.TechItemCache cache, string query)
        {
            return cache != null && (SearchUtil.IsPassingScore(cache.nameDescSearchTerms.SearchTermsScore.score)
                || query != null && cache.nameDescSearchTerms.nameDesc.desc.text is string text && At(text, query) >= 0);
        }

        private int TermScore(Hit hit) => Terms(hit).nameDescSearchTerms.SearchTermsScore.score;

        private static int At(Hit hit, string query) => At(hit.Name, query);

        private static int At(string text, string query) => text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);

        /// <summary>What one of the game's preset filters finds by name and by the game's search terms; what is still to research first.</summary>
        public List<Hit> FindPreset(string name, Func<Tech, int> missing)
        {
            Bind(name);
            return index.Where(hit => hit.Kind == 0 && hit.Unlock.Item != null && Terms(hit) is SearchUtil.TechItemCache cache
                    && (Tagged(cache, null) || cache.nameDescSearchTerms.nameDesc.name.IsPassingScore()))
                .OrderBy(hit => hit.Entry.Tech.IsComplete()).ThenBy(hit => missing(hit.Entry.Tech)).ToList();
        }

        private void Bind(string query)
        {
            terms = terms ?? SearchUtil.CacheTechs();
            string upper = query.ToUpper(CultureInfo.CurrentCulture).Trim();
            foreach (SearchUtil.TechCache cache in terms.Values)
            {
                cache.Bind(upper);
            }
        }

        private SearchUtil.TechItemCache Terms(Hit hit)
        {
            return terms.TryGetValue(hit.Entry.Tech.Id, out SearchUtil.TechCache cache) && cache.techItems.TryGetValue(hit.Unlock.Item, out SearchUtil.TechItemCache item) ? item : null;
        }
    }
}
