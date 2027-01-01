using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The production part of the Settings tab, in place of the game's list of recipes and its second window: the orders, then
    /// the recipes, each opening in place with what it uses, what it makes and how long it takes.
    /// In the game every choice of materials is a recipe with its own count, and the recipes with the same product are one
    /// category. A line of Recipes stands for a category: its count is the category's, and changes the chosen material's. A
    /// line of Orders stands for one recipe.
    /// </summary>
    internal static class PcProduction
    {
        private const float LineHeight = 54f;
        private const float RecipeHeight = 40f;
        private const float StepperWidth = 110f;
        private const int SearchFrom = 9;

        /// <summary>After a click on − or +, the card is not drawn again for this long while the pointer stays there: the button would leave it.</summary>
        private const float StepSeconds = 1f;

        /// <summary>The recipes of one line of Recipes.</summary>
        private sealed class Category
        {
            public string Id;
            public readonly List<ComplexRecipe> Recipes = new List<ComplexRecipe>();

            public ComplexRecipe First => Recipes[0];
        }

        private static readonly List<Category> categories = new List<Category>();
        private static readonly Dictionary<string, ComplexRecipe> chosen = new Dictionary<string, ComplexRecipe>();
        private static readonly Dictionary<Tag, float> stock = new Dictionary<Tag, float>();
        private static readonly Dictionary<string, float> tops = new Dictionary<string, float>();

        private static ComplexFabricator fab;

        /// <summary>The building whose own section went wrong: the game's stays for it.</summary>
        private static GameObject failed;
        private static float stockTime;

        /// <summary>The open line: "o" and a recipe's id, or "r" and a category's.</summary>
        private static string open;

        /// <summary>The order just taken down to 0 stays while the pointer is on it, so that the next click does not land on another.</summary>
        private static string emptied;
        private static RectTransform emptiedLine;
        private static RectTransform stepped;
        private static float steppedTime;

        /// <summary>The line clicked last, which stays under the pointer when the card is drawn again.</summary>
        private static string held;
        private static float heldTop;

        private static bool opening;
        private static float openTop, openBottom;

        private static PcTheme T => PcTheme.Current;

        // ---- For the card ----

        public static void Reset()
        {
            fab = null;
            failed = null;
            open = emptied = held = null;
            emptiedLine = stepped = null;
            categories.Clear();
            chosen.Clear();
            stock.Clear();
            tops.Clear();
        }

        /// <summary>The building's orders are drawn here (not the game's own section).</summary>
        public static bool Serves(GameObject target) => target != failed && target.TryGetComponent(out ComplexFabricator found) && found.enabled;

        /// <summary>Something here went wrong; true when the card can be drawn again without it.</summary>
        public static bool GiveUp(GameObject target)
        {
            if (target == null || !Serves(target))
            {
                return false;
            }
            Reset();
            failed = target;
            return true;
        }

        /// <summary>The pointer is still on the − or + it just clicked.</summary>
        public static bool Stepping => stepped != null && Time.unscaledTime - steppedTime < StepSeconds && UiKit.Contains(stepped, KInputManager.GetMousePos());

        /// <summary>How far the clicked line moved in the new drawing.</summary>
        public static float Shift()
        {
            float by = held != null && tops.TryGetValue(held, out float now) ? now - heldTop : 0f;
            held = null;
            return by;
        }

        /// <summary>A line just opened comes into view whole, or from its top when it is taller than the card.</summary>
        public static void Reveal(UiScroll scroll)
        {
            if (opening)
            {
                opening = false;
                scroll.Reveal(openTop, Mathf.Min(openBottom, openTop + scroll.ViewHeight));
            }
        }

        /// <summary>One word on what the building is at, and its colour.</summary>
        public static string State(GameObject target, out Color colour)
        {
            ComplexFabricator f = target.GetComponent<ComplexFabricator>();
            if (target.TryGetComponent(out Operational operational) && !operational.IsOperational)
            {
                colour = T.Bad;
                return target.TryGetComponent(out BuildingEnabledButton button) && !button.IsEnabled ? PcSelectionText.Disabled : PcSelectionText.Stopped;
            }
            if (f.CurrentWorkingOrder != null)
            {
                colour = f.HasWorker ? T.Good : T.T2;
                return f.HasWorker ? PcSelectionText.Working : PcSelectionText.WaitingWorker;
            }
            if (f.GetRecipes().Any(f.IsRecipeQueued))
            {
                Take(f);
                bool some = f.GetRecipes().Any(recipe => f.IsRecipeQueued(recipe) && Lacking(recipe) == null && LacksRadbolts(recipe) == 0);
                colour = some ? T.T2 : T.Att;
                return some ? PcSelectionText.WaitingDelivery : PcSelectionText.WaitingMaterials;
            }
            colour = T.T3;
            return PcSelectionText.NoOrders;
        }

        /// <summary>The state line and the orders already tell this status.</summary>
        public static bool Tells(GameObject target, StatusItemGroup.Entry entry)
        {
            ComplexFabricator f = target.GetComponent<ComplexFabricator>();
            if (entry.item is MaterialsStatusItem)
            {
                // The amounts missing for each queued recipe (FabricatorIngredientStatusManager), or a delivery of this building.
                return entry.data is Dictionary<Tag, float> || entry.data is FetchList2 list && f.DebugFetchLists.Contains(list);
            }
            return entry.item == f.workingStatusItem || entry.item == Db.Get().BuildingStatusItems.FabricatorLacksHEP
                || target.TryGetComponent(out ComplexFabricatorSM states) && (entry.item == states.idleQueue_StatusItem || entry.item == states.waitingForMaterial_StatusItem || entry.item == states.waitingForWorker_StatusItem);
        }

        /// <summary>A number that changes when the card must be drawn again.</summary>
        public static int Shape(GameObject target)
        {
            Take(target.GetComponent<ComplexFabricator>());
            int n = open != null ? open.GetHashCode() : 0;
            foreach (ComplexRecipe order in Orders())
            {
                n = n * 31 + order.id.GetHashCode() + (order == fab.CurrentWorkingOrder ? 1 : 0) + (Lacking(order) != null ? 2 : 0);
            }
            foreach (Category category in categories)
            {
                n = n * 31 + (Listed(category) ? 1 : 0) + (category.First.IsRequiredTechOrPOIUnlocked() ? 2 : 0) + category.Recipes.Count(Known) * 4
                    + (Stock(Chosen(category).ingredients[0].material) > 0f ? 1024 : 0) + (category.Recipes.Any(recipe => Lacking(recipe) == null) ? 2048 : 0);
            }
            return n;
        }

        // ---- The recipes and their counts ----

        /// <summary>The building whose recipes are asked about; what is in stock is looked up once a refresh.</summary>
        private static void Take(ComplexFabricator f)
        {
            if (Time.unscaledTime != stockTime)
            {
                stock.Clear();
                stockTime = Time.unscaledTime;
            }
            if (f == fab)
            {
                return;
            }
            fab = f;
            stock.Clear();
            categories.Clear();
            chosen.Clear();
            Dictionary<string, Category> byId = new Dictionary<string, Category>();
            foreach (ComplexRecipe recipe in f.GetRecipes())
            {
                if (!byId.TryGetValue(recipe.recipeCategoryID, out Category category))
                {
                    byId[recipe.recipeCategoryID] = category = new Category { Id = recipe.recipeCategoryID };
                    categories.Add(category);
                }
                category.Recipes.Add(recipe);
            }
        }

        /// <summary>What the building could use: on its asteroid and those it is linked to, and inside it already.</summary>
        private static float Stock(Tag tag)
        {
            if (!stock.TryGetValue(tag, out float amount))
            {
                stock[tag] = amount = fab.GetMyWorld().worldInventory.GetAmountWithoutTag(tag, true, fab.ForbiddenTags) + fab.inStorage.GetAmountAvailable(tag, fab.ForbiddenTags)
                    + fab.buildStorage.GetAmountAvailable(tag, fab.ForbiddenTags);
            }
            return amount;
        }

        private static bool Found(Tag material) => DebugHandler.InstantBuildMode || DiscoveredResources.Instance.IsDiscovered(material);

        private static bool Known(ComplexRecipe recipe) => recipe.ingredients.All(part => Found(part.material));

        /// <summary>The first ingredient there is not enough of, or null.</summary>
        private static ComplexRecipe.RecipeElement Lacking(ComplexRecipe recipe) => recipe.ingredients.FirstOrDefault(part => Stock(part.material) < part.amount);

        /// <summary>The radbolts still to come before this can start.</summary>
        private static int LacksRadbolts(ComplexRecipe recipe)
        {
            return recipe.consumedHEP > 0 && fab.CurrentWorkingOrder != recipe && Radbolts() < recipe.consumedHEP ? recipe.consumedHEP : 0;
        }

        private static float Radbolts() => fab.TryGetComponent(out HighEnergyParticleStorage storage) ? storage.Particles : 0f;

        /// <summary>The same rules as the game's list (ComplexFabricatorSideScreen.Initialize).</summary>
        private static bool Listed(Category category)
        {
            ComplexRecipe first = category.First;
            if (DebugHandler.InstantBuildMode)
            {
                return true;
            }
            if (first.RequiresTechUnlock())
            {
                return (first.IsRequiredTechOrPOIUnlocked() || Db.Get().Techs.Get(first.requiredTech).ArePrerequisitesComplete())
                    && (!first.RequiresAllIngredientsDiscovered || category.Recipes.Any(Known));
            }
            if (category.Recipes.Any(recipe => fab.GetRecipeQueueCount(recipe) != 0))
            {
                return true;
            }
            return first.RequiresAllIngredientsDiscovered ? category.Recipes.Any(Known)
                : category.Recipes.Any(recipe => recipe.ingredients.Any(part => Found(part.material) || Stock(part.material) >= part.amount));
        }

        private static List<ComplexRecipe> Orders()
        {
            if (emptied != null && !UiKit.Contains(emptiedLine, KInputManager.GetMousePos()))
            {
                emptied = null;
            }
            return fab.GetRecipes().Where(recipe => fab.GetRecipeQueueCount(recipe) != 0 || recipe.id == emptied).ToList();
        }

        /// <summary>
        /// The material a category's count changes, as the game picks it: the one used last at this building, else the most
        /// ordered, else what there is most of among the materials already discovered.
        /// </summary>
        private static ComplexRecipe Chosen(Category category)
        {
            if (chosen.TryGetValue(category.Id, out ComplexRecipe recipe))
            {
                return recipe;
            }
            if (fab.mostRecentRecipeSelectionByCategory.TryGetValue(category.Id, out string id) && id != null)
            {
                recipe = category.Recipes.Find(one => one.id == id);
            }
            if (recipe == null)
            {
                int most = category.Recipes.Max(Weight);
                List<ComplexRecipe> best = category.Recipes.Where(one => Weight(one) == most).ToList();
                Tag[] parts = Enumerable.Range(0, best[0].ingredients.Length).Select(i => best.Select(one => one.ingredients[i].material).OrderByDescending(Found).ThenByDescending(Stock).First()).ToArray();
                recipe = best.Find(one => Matches(one, parts)) ?? best[0];
            }
            chosen[category.Id] = recipe;
            return recipe;
        }

        private static int Weight(ComplexRecipe recipe)
        {
            int count = fab.GetRecipeQueueCount(recipe);
            return count == ComplexFabricator.QUEUE_INFINITE ? int.MaxValue : count;
        }

        private static bool Matches(ComplexRecipe recipe, Tag[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (recipe.ingredients[i].material != parts[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static void Choose(ComplexRecipe recipe)
        {
            chosen[recipe.recipeCategoryID] = recipe;
            fab.mostRecentRecipeSelectionByCategory[recipe.recipeCategoryID] = recipe.id;
        }

        /// <summary>The recipe with this material in that place, and otherwise as close to <paramref name="now"/> as there is.</summary>
        private static ComplexRecipe With(Category category, ComplexRecipe now, int place, Tag material)
        {
            return category.Recipes.Where(recipe => recipe.ingredients[place].material == material)
                .OrderByDescending(recipe => Enumerable.Range(0, recipe.ingredients.Length).Count(i => recipe.ingredients[i].material == now.ingredients[i].material)).First();
        }

        /// <summary>− or + (<paramref name="by"/> -1 or 1) as in the game: below 0 is forever, above 99 too, and forever goes back to 99 or 0.</summary>
        private static void Step(ComplexRecipe recipe, int by)
        {
            if (by > 0)
            {
                fab.IncrementRecipeQueueCount(recipe);
            }
            else
            {
                fab.DecrementRecipeQueueCount(recipe, false);
            }
        }

        /// <summary>
        /// − or + on a category. When the total is another material's (all of it, or the forever), that one is changed: "3" must
        /// not turn into forever because the chosen material has none ordered.
        /// </summary>
        private static void Step(Category category, int by)
        {
            ComplexRecipe recipe = Chosen(category);
            int own = fab.GetRecipeQueueCount(recipe);
            int all = fab.GetRecipeCategoryQueueCount(category.Id);
            if (all == ComplexFabricator.QUEUE_INFINITE && own != all || by < 0 && own == 0 && all != 0)
            {
                recipe = category.Recipes.OrderByDescending(Weight).First();
            }
            Choose(recipe);
            Step(recipe, by);
        }

        /// <summary>A number typed for a category is its new total, as far as the chosen material can make it.</summary>
        private static void Type(Category category, int typed)
        {
            ComplexRecipe recipe = Chosen(category);
            int others = category.Recipes.Where(one => one != recipe).Sum(one => Mathf.Max(0, fab.GetRecipeQueueCount(one)));
            Choose(recipe);
            fab.SetRecipeQueueCount(recipe, Mathf.Max(0, typed - others));
        }

        /// <summary>An order changes to another material: its count goes with it.</summary>
        private static void Swap(ComplexRecipe from, ComplexRecipe to)
        {
            if (from == to)
            {
                return;
            }
            int moved = fab.GetRecipeQueueCount(from);
            int there = fab.GetRecipeQueueCount(to);
            bool forever = moved == ComplexFabricator.QUEUE_INFINITE || there == ComplexFabricator.QUEUE_INFINITE;
            fab.SetRecipeQueueCount(to, forever ? ComplexFabricator.QUEUE_INFINITE : Mathf.Min(moved + there, ComplexFabricator.MAX_QUEUE_SIZE));
            fab.SetRecipeQueueCount(from, 0);
            Choose(to);
            open = "o" + to.id;
        }

        // ---- Drawing ----

        public static void Draw(PcPage page, GameObject target, System.Action redraw)
        {
            Take(target.GetComponent<ComplexFabricator>());
            tops.Clear();
            page.Section(PcSelectionText.Orders);
            List<ComplexRecipe> orders = Orders();
            foreach (ComplexRecipe order in orders)
            {
                DrawOrder(page, order, redraw);
            }
            if (orders.Count == 0)
            {
                page.Paragraph(PcSelectionText.NothingOrdered, T.T2);
            }

            List<Category> listed = categories.Where(Listed).ToList();
            string search = string.Empty;
            if (listed.Count >= SearchFrom)
            {
                page.Section(null);
                float left = page.Caption(fab.SideScreenSubtitleLabel, page.Y + 9f) + 14f;
                search = PcSettings.DrawSearch(page, PcSelectionText.FindRecipe, left, redraw);
            }
            else
            {
                page.Section(fab.SideScreenSubtitleLabel);
            }
            List<Category> shown = listed.Where(category => search.Length == 0 || Finds(category, search)).ToList();
            foreach (Category category in shown)
            {
                DrawRecipe(page, category, redraw);
            }
            if (listed.Count == 0)
            {
                page.Paragraph(UI.UISIDESCREENS.FABRICATORSIDESCREEN.NORECIPEDISCOVERED_BODY, T.T2);
            }
            else if (shown.Count == 0)
            {
                page.Paragraph(PcSelectionText.NoRecipeFound, T.T2);
            }
            DrawUnknown(page, categories.Except(listed).ToList());
        }

        private static bool Finds(Category category, string search)
        {
            return category.First.results.Any(part => Has(NameOf(part), search)) || Has(UiText.Plain(category.First.GetUIName(false)), search)
                || category.Recipes.Any(recipe => recipe.ingredients.Any(part => Found(part.material) && Has(NameOf(part), search)));
        }

        private static bool Has(string text, string search) => text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;

        private static string NameOf(ComplexRecipe.RecipeElement part)
        {
            return UiText.Plain(part.facadeID.IsNullOrWhiteSpace() ? part.material.ProperName() : GameTagExtensions.ProperName(part.facadeID));
        }

        /// <summary>The recipe's name without its ingredient, which stands under it ("Lime", not "Egg Shell to Lime").</summary>
        private static string TitleOf(ComplexRecipe recipe)
        {
            switch (recipe.nameDisplay)
            {
                case ComplexRecipe.RecipeNameDisplay.IngredientToResult:
                case ComplexRecipe.RecipeNameDisplay.ResultWithIngredient: return NameOf(recipe.results[0]);
                case ComplexRecipe.RecipeNameDisplay.Composite: return string.Format(PcSelectionText.And, NameOf(recipe.results[0]), NameOf(recipe.results[1]));
                default: return UiText.Plain(recipe.GetUIName(false));
            }
        }

        /// <summary>"100 kg", which stays on one line.</summary>
        private static string Amount(Tag material, float amount) => Whole(UiText.Plain(GameUtil.GetFormattedByTag(material, amount)));

        /// <summary>With spaces no line is broken at.</summary>
        private static string Whole(string text) => text.Replace(' ', '\u00A0');

        /// <summary>The recipes the game keeps to itself until something is found or researched.</summary>
        private static void DrawUnknown(PcPage page, List<Category> unknown)
        {
            if (unknown.Count == 0)
            {
                return;
            }
            RectTransform row = page.Row(string.Format(PcSelectionText.NotDiscovered, unknown.Count), null, null, null, null, null, 0f, 0f, T.T3);
            PcKit.Tip(row.gameObject, UI.UISIDESCREENS.FABRICATORSIDESCREEN.UNDISCOVERED_RECIPES + "\n\n    • "
                + string.Join("\n    • ", unknown.Select(category => category.First.GetUIName(false)).Distinct()));
        }

        private static void DrawOrder(PcPage page, ComplexRecipe order, System.Action redraw)
        {
            string key = "o" + order.id;
            Line line = DrawLine(page, key, order, TitleOf(order), () => OrderState(order), () => Lacking(order) != null || LacksRadbolts(order) > 0 ? T.Att : T.T2, order == fab.CurrentWorkingOrder, true, redraw);
            DrawStepper(page, line, key, () => fab.GetRecipeQueueCount(order), by =>
            {
                Step(order, by);
                if (fab.GetRecipeQueueCount(order) == 0)
                {
                    emptied = order.id;
                    emptiedLine = line.Row;
                }
            }, typed => fab.SetRecipeQueueCount(order, typed));
            if (line.Open)
            {
                Category category = categories.Find(one => one.Id == order.recipeCategoryID);
                DrawOpen(page, line, category, () => order, recipe => Swap(order, recipe), redraw, Varying(category));
            }
        }

        private static string OrderState(ComplexRecipe order)
        {
            ComplexRecipe.RecipeElement[] parts = order.ingredients;
            List<string> texts = parts.Where(part => Stock(part.material) < part.amount).Select(part => string.Format(PcSelectionText.Subtitle, NameOf(part), Of(part.material, Stock(part.material), part.amount))).ToList();
            if (LacksRadbolts(order) > 0)
            {
                texts.Add(string.Format(PcSelectionText.Subtitle, ITEMS.RADIATION.HIGHENERGYPARITCLE.NAME, string.Format(PcSelectionText.OfTotal, Mathf.FloorToInt(Radbolts()), order.consumedHEP)));
            }
            return texts.Count > 0 ? string.Join("\n", texts)
                : string.Format(PcSelectionText.Subtitle, string.Join(", ", parts.Select(NameOf)), order == fab.CurrentWorkingOrder ? PcSelectionText.BeingMade : PcSelectionText.Ready);
        }

        private static string Of(Tag material, float have, float need) => string.Format(PcSelectionText.OfTotal, Amount(material, have), Amount(material, need));

        private static void DrawRecipe(PcPage page, Category category, System.Action redraw)
        {
            string key = "r" + category.Id;
            ComplexRecipe now = Chosen(category);
            bool makeable = category.Recipes.Any(recipe => Lacking(recipe) == null);
            Line line = MaterialFirst() ? DrawMaterialLine(page, key, category, makeable, redraw)
                : DrawRecipeLine(page, key, now, TitleOf(category.First), () => Short(category), makeable, redraw);
            string tip = category.First.GetUIName(false) + "\n" + Cost(category) + "\n\n" + category.First.description;
            if (category.First.runTimeDescription != null)
            {
                tip += "\n\n" + category.First.runTimeDescription();
            }
            PcKit.Tip(line.Row.gameObject, tip);
            if (!category.First.IsRequiredTechOrPOIUnlocked() && fab.GetRecipeCategoryQueueCount(category.Id) == 0)
            {
                DrawResearch(page, line, category.First.requiredTech);
            }
            else if (Varying(category) >= 0 && (line.Open || category.Recipes.Count(recipe => fab.GetRecipeQueueCount(recipe) != 0) > 1))
            {
                // Each material has its own count, under the open line.
                DrawTotal(page, line, category);
            }
            else
            {
                DrawStepper(page, line, key, () => fab.GetRecipeCategoryQueueCount(category.Id), by => Step(category, by), typed => Type(category, typed));
            }
            if (line.Open)
            {
                DrawOpen(page, line, category, () => Chosen(category), Choose, redraw, Varying(category));
            }
        }

        /// <summary>The one ingredient of these recipes with a choice of materials, so that each material is one recipe; -1 for none, several or before research.</summary>
        private static int Varying(Category category)
        {
            if (!category.First.IsRequiredTechOrPOIUnlocked())
            {
                return -1;
            }
            int found = -1;
            for (int i = 0; i < category.First.ingredients.Length; i++)
            {
                Tag first = category.First.ingredients[i].material;
                if (category.Recipes.Any(recipe => recipe.ingredients[i].material != first))
                {
                    if (found >= 0)
                    {
                        return -1;
                    }
                    found = i;
                }
            }
            return found >= 0 && category.Recipes.Count(recipe => Found(recipe.ingredients[found].material) || fab.GetRecipeQueueCount(recipe) != 0) > 1 ? found : -1;
        }

        /// <summary>All that is ordered of a category whose materials are counted one by one: "∞ + 5".</summary>
        private static void DrawTotal(PcPage page, Line line, Category category)
        {
            string Text()
            {
                int sum = category.Recipes.Sum(recipe => Mathf.Max(0, fab.GetRecipeQueueCount(recipe)));
                bool forever = category.Recipes.Any(recipe => fab.GetRecipeQueueCount(recipe) == ComplexFabricator.QUEUE_INFINITE);
                return !forever ? sum > 0 ? sum.ToString(CultureInfo.InvariantCulture) : string.Empty : sum > 0 ? "∞ + " + sum.ToString(CultureInfo.InvariantCulture) : "∞";
            }
            LocText label = PcKit.Label(line.Row, "Total", Text(), line.Row.sizeDelta.x - 8f - StepperWidth, 0f, StepperWidth, line.Height, 17f, T.T0, true, false, TextAlignmentOptions.Center);
            page.Every(() => UiKit.SetText(label, Text()));
        }

        /// <summary>The chosen materials by name, and what of them is short; or the materials ordered when there are several.</summary>
        private static string Short(Category category)
        {
            int place = Varying(category);
            List<ComplexRecipe> ordered = place < 0 ? null : category.Recipes.Where(recipe => fab.GetRecipeQueueCount(recipe) != 0).ToList();
            if (ordered != null && ordered.Count > 1)
            {
                return string.Join(", ", ordered.Select(recipe => NameOf(recipe.ingredients[place])));
            }
            ComplexRecipe now = Chosen(category);
            string text = string.Join(", ", now.ingredients.Select(NameOf)), left = Left(now);
            return left == null ? text : string.Format(PcSelectionText.Subtitle, text, left);
        }

        /// <summary>What there is of the first material that is short; null when there is enough of all.</summary>
        private static string Left(ComplexRecipe recipe)
        {
            ComplexRecipe.RecipeElement lacking = Lacking(recipe);
            return lacking == null ? null : Stock(lacking.material) <= 0f ? PcSelectionText.None.text : string.Format(PcSelectionText.InStock, Amount(lacking.material, Stock(lacking.material)));
        }

        /// <summary>The building takes things apart: the game names its recipes "Iron Ore to Iron". All its lines then start with what goes in.</summary>
        private static bool MaterialFirst()
        {
            return Array.Exists(fab.GetRecipes(), recipe => recipe.nameDisplay == ComplexRecipe.RecipeNameDisplay.IngredientToResult
                || recipe.nameDisplay == ComplexRecipe.RecipeNameDisplay.Composite);
        }

        /// <summary>What the chosen material costs, and whether there is any.</summary>
        private static string Cost(Category category)
        {
            ComplexRecipe now = Chosen(category);
            string text = now.ingredients.Length == 1 ? string.Format(PcSelectionText.Subtitle, NameOf(now.ingredients[0]), Amount(now.ingredients[0].material, now.ingredients[0].amount))
                : string.Join(", ", now.ingredients.Select(part => NameOf(part) + " " + Amount(part.material, part.amount)));
            int choices = category.Recipes.Count(Known);
            if (choices > 1)
            {
                text = string.Format(PcSelectionText.Subtitle, text, Whole(string.Format(PcSelectionText.Choices, choices)));
            }
            ComplexRecipe.RecipeElement lacking = Lacking(now);
            if (lacking == null)
            {
                return text;
            }
            string missing = Stock(lacking.material) <= 0f ? PcSelectionText.NoneInStock : string.Format(PcSelectionText.InStock, Amount(lacking.material, Stock(lacking.material)));
            return string.Format(PcSelectionText.Subtitle, text, Whole(missing));
        }

        // ---- A line ----

        private struct Line
        {
            public RectTransform Row;
            public Image Back;
            public float Top;
            public float Height;
            public bool Open;
        }

        private static Line DrawLine(PcPage page, string key, ComplexRecipe recipe, string name, Func<string> small, Func<Color> smallColour, bool working, bool makeable, System.Action redraw)
        {
            const float x = PcPage.Side - 8f;
            float w = page.Inner + 16f;
            const float textX = 58f;
            float textW = w - textX - StepperWidth - 20f;
            Line line = new Line { Top = page.Y, Open = open == key };
            tops[key] = page.Y;
            line.Row = PcKit.Rect(page.Content, "Line " + name, x, page.Y, w, LineHeight);
            line.Back = UiKit.Image(line.Row, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            LocText title = PcKit.Label(line.Row, "Name", string.Empty, textX, 0f, textW, 24f, 17f, T.T0, true);
            LocText under = PcKit.Label(line.Row, "Small", string.Empty, textX, 0f, textW, 20f, 14.5f, T.T2);
            float nameH = Wrap(title, name, textW);
            float underH = Wrap(under, small(), textW);
            line.Height = Mathf.Max(LineHeight, nameH + underH + 10f + (working ? 11f : 0f));
            line.Row.sizeDelta = new Vector2(w, line.Height);
            float y = (line.Height - nameH - underH - 2f - (working ? 9f : 0f)) / 2f;
            UiKit.Place(title.rectTransform, textX, y, textW, nameH);
            UiKit.Place(under.rectTransform, textX, y + nameH + 2f, textW, underH);
            string shown = null;
            page.Every(() =>
            {
                string text = small();
                if (text != shown)
                {
                    shown = text;
                    UiKit.SetText(under, text);
                }
                under.color = smallColour();
            });
            DrawPicture(line.Row, recipe, 8f, (line.Height - 38f) / 2f, 38f, makeable ? 1f : 0.45f);
            if (working)
            {
                RectTransform track = PcKit.Rect(line.Row, "Progress", textX, y + nameH + underH + 7f, textW, 4f);
                UiKit.Image(track, PcTheme.A(T.Ink, 0.15f), PcShapes.Fill(2f, 0f));
                RectTransform fill = PcKit.Rect(track, "Fill", 0f, 0f, 4f, 4f);
                UiKit.Image(fill, T.Good, PcShapes.Fill(2f, 0f));
                page.Every(() => fill.sizeDelta = new Vector2(Mathf.Max(4f, Mathf.Clamp01(fab.GetPercentComplete()) * textW), 4f));
            }
            OpenOnClick(line, key, redraw);
            page.Space(line.Height);
            return line;
        }

        /// <summary>A recipe on one line: its name, then what it takes, cut short where there is no room. A long name takes a second line.</summary>
        private static Line DrawRecipeLine(PcPage page, string key, ComplexRecipe recipe, string name, Func<string> small, bool makeable, System.Action redraw)
        {
            const float x = PcPage.Side - 8f, textX = 48f;
            float w = page.Inner + 16f;
            float textW = w - textX - StepperWidth - 20f;
            Line line = new Line { Top = page.Y, Open = open == key };
            tops[key] = page.Y;
            line.Row = PcKit.Rect(page.Content, "Line " + name, x, page.Y, w, RecipeHeight);
            line.Back = UiKit.Image(line.Row, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            LocText title = PcKit.Label(line.Row, "Name", string.Empty, textX, 0f, textW, 24f, 16.5f, makeable ? T.T0 : T.T2, true);
            float nameH = Wrap(title, name, textW);
            line.Height = Mathf.Max(RecipeHeight, nameH + 12f);
            line.Row.sizeDelta = new Vector2(w, line.Height);
            UiKit.Place(title.rectTransform, textX, (line.Height - nameH) / 2f, textW, nameH);
            float nameW = Mathf.Ceil(PcKit.Width(title, name)) + 8f;
            float room = textW - nameW;
            if (room > 40f)
            {
                LocText under = PcKit.Label(line.Row, "Small", string.Empty, textX + nameW, 1f, room, line.Height, 14.5f, T.T2);
                under.overflowMode = TextOverflowModes.Ellipsis;
                string shown = null;
                page.Every(() =>
                {
                    string text = small();
                    if (text != shown)
                    {
                        shown = text;
                        UiKit.SetText(under, text);
                    }
                });
            }
            DrawPicture(line.Row, recipe, 10f, (line.Height - 28f) / 2f, 28f, makeable ? 1f : 0.45f);
            OpenOnClick(line, key, redraw);
            page.Space(line.Height);
            return line;
        }

        /// <summary>A recipe that takes something apart, on two lines: what goes in, then an arrow and all that comes out, each with its picture and name.</summary>
        private static Line DrawMaterialLine(PcPage page, string key, Category category, bool makeable, System.Action redraw)
        {
            const float x = PcPage.Side - 8f, textX = 48f, arrowW = 22f, picture = 30f, small = 20f, smallH = 21f;
            ComplexRecipe recipe = Chosen(category);
            string name = string.Join(", ", recipe.ingredients.Select(NameOf));
            float w = page.Inner + 16f, alpha = makeable ? 1f : 0.45f;
            float room = w - textX - StepperWidth - 20f;
            Line line = new Line { Top = page.Y, Open = open == key };
            tops[key] = page.Y;
            line.Row = PcKit.Rect(page.Content, "Line " + name, x, page.Y, w, RecipeHeight);
            line.Back = UiKit.Image(line.Row, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            LocText title = PcKit.Label(line.Row, "Name", string.Empty, textX, 0f, room, 24f, 16.5f, makeable ? T.T0 : T.T2, true);
            LocText left = PcKit.Label(line.Row, "Left", string.Empty, textX, 0f, 0f, 24f, 14.5f, T.Att, true);
            string stock = Left(recipe) ?? string.Empty;
            float stockW = stock.Length > 0 ? Mathf.Ceil(PcKit.Width(left, stock)) + 8f : 0f;
            float nameH = Wrap(title, name, room - stockW);

            RectTransform makes = PcKit.Rect(line.Row, "Makes", textX, 0f, room, smallH);
            PcKit.Label(makes, "Arrow", "→", 0f, 0f, arrowW, smallH, 15f, T.T2).overflowMode = TextOverflowModes.Overflow;
            float at = arrowW, down = 0f;
            foreach (ComplexRecipe.RecipeElement part in recipe.results)
            {
                string product = NameOf(part);
                LocText label = PcKit.Label(makes, "Result", string.Empty, 0f, 0f, room, smallH, 14.5f, T.T2);
                float productW = Mathf.Min(Mathf.Ceil(PcKit.Width(label, product)) + 2f, room - arrowW - small - 5f);
                if (at > arrowW && at + small + 5f + productW > room)
                {
                    at = arrowW;
                    down += smallH;
                }
                Tuple<Sprite, Color> made = Def.GetUISprite(part.material, part.facadeID);
                PcKit.Icon(makes, "ResultIcon", made?.first, at, down + (smallH - small) / 2f, small, small, PcTheme.A(made?.second ?? Color.white, alpha));
                PcKit.SetFitted(label, product, productW, 14.5f, 12f, smallH);
                UiKit.Place(label.rectTransform, at + small + 5f, down, productW, smallH);
                at += small + 5f + productW + 10f;
            }
            float makesH = down + smallH;
            line.Height = nameH + makesH + 11f;
            line.Row.sizeDelta = new Vector2(w, line.Height);
            UiKit.Place(makes, textX, 5f + nameH, room, makesH);
            Tuple<Sprite, Color> from = Def.GetUISprite(recipe.ingredients[0].material);
            PcKit.Icon(line.Row, "Icon", from?.first, 9f, (line.Height - picture) / 2f, picture, picture, PcTheme.A(from?.second ?? Color.white, alpha));
            string shown = null;
            page.Every(() =>
            {
                string text = Left(recipe) ?? string.Empty;
                if (text == shown)
                {
                    return;
                }
                shown = text;
                float textW = text.Length > 0 ? Mathf.Ceil(PcKit.Width(left, text)) + 8f : 0f;
                float nameW = Mathf.Min(room - textW, Mathf.Ceil(title.GetPreferredValues(name, room - textW, 0f).x) + 2f);
                UiKit.Place(title.rectTransform, textX, 4f, nameW, nameH);
                UiKit.SetText(left, text);
                UiKit.Place(left.rectTransform, textX + nameW + 6f, 5f, textW, nameH);
            });
            OpenOnClick(line, key, redraw);
            page.Space(line.Height);
            return line;
        }

        private static void OpenOnClick(Line line, string key, System.Action redraw)
        {
            PcButton button = line.Row.gameObject.AddComponent<PcButton>();
            button.Back = line.Back;
            button.RestColour = Color.clear;
            button.HoverColour = PcTheme.A(T.Ink, 0.05f);
            button.Clicked = () =>
            {
                Hold(key);
                open = open == key ? null : key;
                opening = open != null;
                redraw();
            };
        }

        private static void Hold(string key)
        {
            held = tops.TryGetValue(key, out heldTop) ? key : null;
        }

        private static float Wrap(LocText label, string text, float w)
        {
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetText(label, text);
            return Mathf.Ceil(label.GetPreferredValues(text, w, 0f).y);
        }

        /// <summary>The picture the game gives a recipe: its product, its ingredient, radbolts or one of its own.</summary>
        private static void DrawPicture(RectTransform row, ComplexRecipe recipe, float x, float y, float size, float alpha)
        {
            Sprite sprite;
            Color colour = Color.white;
            if (recipe.nameDisplay == ComplexRecipe.RecipeNameDisplay.HEP)
            {
                sprite = Assets.GetSprite("radbolt");
            }
            else if (recipe.nameDisplay == ComplexRecipe.RecipeNameDisplay.Custom)
            {
                sprite = recipe.GetUIIcon();
            }
            else
            {
                Tuple<Sprite, Color> picture = recipe.nameDisplay == ComplexRecipe.RecipeNameDisplay.Ingredient ? Def.GetUISprite(recipe.ingredients[0].material)
                    : Def.GetUISprite(recipe.results[0].material, recipe.results[0].facadeID);
                sprite = picture?.first;
                colour = picture?.second ?? Color.white;
            }
            PcKit.Icon(row, "Icon", sprite, x, y, size, size, PcTheme.A(colour, alpha));
        }

        private static void DrawResearch(PcPage page, Line line, string tech)
        {
            const float h = 34f;
            string name = PcSelectionText.Research;
            float w = Mathf.Min(UiText.Width(name, UiText.Body(15, T.T1, true)) + 24f, StepperWidth);
            RectTransform rt = PcKit.Rect(line.Row, "Research", line.Row.sizeDelta.x - 8f - w, (line.Height - h) / 2f, w, h);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(9f, 0f), true);
            button.RestColour = T.Button;
            button.HoverColour = T.ButtonOver;
            button.Clicked = () => ManagementMenu.Instance.OpenResearch(tech);
            button.Refresh();
            PcKit.SetFitted(PcKit.Label(rt, "Text", string.Empty, 4f, 0f, w - 8f, h, 15f, PcTheme.Of(PcSurface.Button).T1, true, false, TextAlignmentOptions.Center), name, w - 8f, 15f, 12f, h);
            PcKit.Tip(rt.gameObject, UI.UISIDESCREENS.FABRICATORSIDESCREEN.RECIPE_RESEARCH_REQUIRED + "\n" + Db.Get().Techs.Get(tech).Name);
        }

        /// <summary>−, the count in a field to type in, +.</summary>
        private static void DrawStepper(PcPage page, Line line, string key, Func<int> count, Action<int> step, Action<int> type)
        {
            const float side = 32f, fieldW = StepperWidth - 2f * side;
            float h = Mathf.Min(34f, line.Height - 8f);
            RectTransform box = PcKit.Rect(line.Row, "Stepper", line.Row.sizeDelta.x - 8f - StepperWidth, (line.Height - h) / 2f, StepperWidth, h);
            UiKit.Image(box, PcTheme.A(T.Ink, 0.055f), PcShapes.Fill(9f, 0f), true);
            for (int i = 0; i < 2; i++)
            {
                int by = i == 0 ? -1 : 1;
                RectTransform rt = PcKit.Rect(box, by < 0 ? "Less" : "More", i * (StepperWidth - side), 0f, side, h);
                PcButton button = rt.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(rt, Color.clear, PcShapes.Fill(9f, 0f), true);
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, 0.16f);
                PcKit.Label(rt, "Text", by < 0 ? "−" : "+", 0f, 0f, side, h, 20f, T.T1, true, false, TextAlignmentOptions.Center);
                button.Clicked = () =>
                {
                    Hold(key);
                    stepped = rt;
                    steppedTime = Time.unscaledTime;
                    step(by);
                    page.Refresh();
                };
            }
            RectTransform number = PcKit.Rect(box, "Count", side, 2f, fieldW, h - 4f);
            UiKit.Image(number, T.FieldBack(0.42f), PcShapes.Fill(7f, 0f), true);
            Image edge = UiKit.Image(UiKit.Fill(number, "Edge"), Color.clear, PcShapes.Outline(7f, 0f, 1.5f));
            string shown = CountText(count());
            TMP_InputField field = PcPage.Field(number, shown, string.Empty, 2, 3f, fieldW - 6f, h - 4f, TextAlignmentOptions.Center);
            field.textComponent.fontSize = 17f;
            field.textComponent.fontStyle = FontStyles.Bold;
            field.onValidateInput = (text, at, typed) => char.IsDigit(typed) ? typed : '\0';
            PcNumberLook look = field.gameObject.AddComponent<PcNumberLook>();
            look.Edge = edge;
            look.Field = field;
            look.Typing(false);
            field.onSelect.Listen(_ => look.Typing(true));
            field.onEndEdit.Listen(text =>
            {
                look.Typing(false);
                if (text != shown && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int typed))
                {
                    type(Mathf.Clamp(typed, 0, ComplexFabricator.MAX_QUEUE_SIZE));
                }
                shown = null;
                page.Refresh();
            });
            PcKit.Tip(field.gameObject, PcSelectionText.TypeNumber);
            page.Every(() =>
            {
                if (field.isFocused)
                {
                    return;
                }
                string text = CountText(count());
                if (text != shown)
                {
                    shown = text;
                    field.SetTextWithoutNotify(text);
                }
                field.textComponent.color = text == "0" ? T.T2 : T.T0;
            });
        }

        private static string CountText(int count) => count == ComplexFabricator.QUEUE_INFINITE ? "∞" : count.ToString(CultureInfo.InvariantCulture);

        // ---- An open line ----

        private static void DrawOpen(PcPage page, Line line, Category category, Func<ComplexRecipe> now, Action<ComplexRecipe> choose, System.Action redraw,
            int counted = -1)
        {
            ComplexRecipe recipe = now();
            // The box behind the line and what is under it, in one solid colour.
            RectTransform box = PcKit.Rect(page.Content, "Open", line.Row.anchoredPosition.x, line.Top, line.Row.sizeDelta.x, 10f);
            box.SetAsFirstSibling();
            UiKit.Image(box, Solid(), PcShapes.Fill(T.RadiusS, 0f), true);
            UiKit.Image(UiKit.Fill(box, "Edge"), PcTheme.A(T.Ink, 0.14f), PcShapes.Outline(T.RadiusS, 0f, 1f));

            Heading(page, PcSelectionText.Uses);
            for (int i = 0; i < recipe.ingredients.Length; i++)
            {
                if (i == counted)
                {
                    foreach (ComplexRecipe one in category.Recipes.Where(one => Found(one.ingredients[counted].material) || fab.GetRecipeQueueCount(one) != 0))
                    {
                        DrawCounted(page, one, one.ingredients[counted]);
                    }
                    DrawUnseen(page, category.Recipes.Where(one => !Found(one.ingredients[counted].material) && fab.GetRecipeQueueCount(one) == 0)
                        .Select(one => UiText.Plain(one.ingredients[counted].material.ProperName())).ToList());
                    continue;
                }
                DrawIngredient(page, line, category, recipe, i, choose, redraw);
            }
            if (recipe.consumedHEP > 0)
            {
                RectTransform row = Part(page, Assets.GetSprite("radbolt"), Color.white, ITEMS.RADIATION.HIGHENERGYPARITCLE.NAME,
                    () => string.Format(PcSelectionText.OfTotal, recipe.consumedHEP, Mathf.FloorToInt(Radbolts())), () => LacksRadbolts(recipe) > 0 ? T.Att : T.T2, -1, null);
                PcKit.Tip(row.gameObject, UI.UISIDESCREENS.FABRICATORSIDESCREEN.ADDITIONAL_REQUIREMENTS_TOOLTIP);
            }

            Heading(page, PcSelectionText.Makes);
            if (recipe.producedHEP > 0)
            {
                Part(page, Assets.GetSprite("radbolt"), Color.white, ITEMS.RADIATION.HIGHENERGYPARITCLE.NAME, () => recipe.producedHEP.ToString(CultureInfo.CurrentCulture), () => T.T2, -1, null);
            }
            foreach (ComplexRecipe.RecipeElement part in recipe.results)
            {
                Tuple<Sprite, Color> picture = Def.GetUISprite(part.material, part.facadeID);
                string amount = Amount(part.material, part.amount);
                Part(page, picture?.first, picture?.second ?? Color.white, NameOf(part), () => amount, () => T.T2, -1, null);
                foreach (Descriptor effect in Effects(part.material))
                {
                    DrawEffect(page, effect);
                }
            }
            foreach (Descriptor effect in fab.AdditionalEffectsForRecipe(recipe))
            {
                DrawEffect(page, effect);
            }
            DrawTime(page, recipe, counted >= 0 ? null : now);
            box.sizeDelta = new Vector2(box.sizeDelta.x, page.Y - line.Top);
            page.Space(6f);
            openTop = line.Top;
            openBottom = page.Y;
        }

        /// <summary>The panel's colour, one step lighter, with nothing showing through.</summary>
        public static Color Solid() => PcTheme.A(Color.Lerp(PcTheme.A(T.PanelBase, 1f), PcTheme.A(T.Ink, 1f), 0.075f), 1f);

        private static void Heading(PcPage page, string text)
        {
            page.Space(6f);
            PcKit.Label(page.Content, "Heading", text, PcPage.Side + 6f, page.Y, page.Inner - 12f, 20f, 14f, T.T2, true);
            page.Space(22f);
        }

        /// <summary>One material, or a choice of those that do; the ones never seen are counted.</summary>
        private static void DrawIngredient(PcPage page, Line line, Category category, ComplexRecipe recipe, int place, Action<ComplexRecipe> choose, System.Action redraw)
        {
            List<ComplexRecipe.RecipeElement> choices = category.Recipes.Select(one => one.ingredients[place]).GroupBy(part => part.material).Select(group => group.First()).ToList();
            List<ComplexRecipe.RecipeElement> found = choices.Where(part => Found(part.material)).ToList();
            List<string> unknown = choices.Except(found).Select(part => UiText.Plain(part.material.ProperName())).ToList();
            foreach (ComplexRecipe.RecipeElement part in found)
            {
                Tag material = part.material;
                float need = part.amount;
                Tuple<Sprite, Color> picture = Def.GetUISprite(material);
                bool choice = found.Count > 1 || recipe.ingredients[place].material != material;
                Func<string> amount = () =>
                {
                    int ordered = choice ? fab.GetIngredientQueueCount(category.Id, material) : 0;
                    string text = Of(material, need, Stock(material));
                    return ordered == 0 ? text : string.Format(PcSelectionText.Subtitle, string.Format(PcSelectionText.Ordered, ordered < 0 ? "∞" : ordered.ToString(CultureInfo.CurrentCulture)), text);
                };
                System.Action click = !choice ? (System.Action)null : () =>
                {
                    Hold(open);
                    choose(With(category, recipe, place, material));
                    // An order that changed its material is another line.
                    held = open;
                    redraw();
                };
                Part(page, picture?.first, picture?.second ?? Color.white, UiText.Plain(material.ProperName()), amount, () => Stock(material) < need ? T.Att : T.T2,
                    choice ? recipe.ingredients[place].material == material ? 1 : 0 : -1, click);
            }
            if (found.Count > 0)
            {
                DrawUnseen(page, unknown);
            }
            else
            {
                DrawMissing(page, choices[0], unknown);
            }
        }

        /// <summary>The line of an ingredient never seen: its name (or those that would do) and how much it takes, its picture dimmed.</summary>
        private static void DrawMissing(PcPage page, ComplexRecipe.RecipeElement part, List<string> names)
        {
            string name = names.Count == 1 ? names[0]
                : names.Count == 2 ? string.Format(PcSelectionText.EitherOf, names[0], names[1])
                : string.Format(PcSelectionText.OneOrOthers, names[0], names.Count - 1);
            string amount = string.Format(PcSelectionText.Subtitle, Amount(part.material, part.amount), PcSelectionText.Unseen);
            Tuple<Sprite, Color> picture = Def.GetUISprite(part.material);
            RectTransform row = Part(page, picture?.first, PcTheme.A(picture?.second ?? Color.white, 0.4f), name, () => amount, () => T.Att, -1, null);
            if (names.Count > 1)
            {
                TipUnseen(row, names);
            }
        }

        /// <summary>A material with its own count: how much there is under its name, forever, and − n +.</summary>
        private static void DrawCounted(PcPage page, ComplexRecipe recipe, ComplexRecipe.RecipeElement part)
        {
            const float x = PcPage.Side - 2f, textX = 46f, foreverW = 32f, h = 48f;
            string key = "m" + recipe.id;
            tops[key] = page.Y;
            float w = page.Inner + 4f;
            float textW = w - textX - StepperWidth - foreverW - 22f;
            RectTransform row = PcKit.Rect(page.Content, "Counted " + part.material.Name, x, page.Y, w, h);
            Tuple<Sprite, Color> picture = Def.GetUISprite(part.material);
            PcKit.Icon(row, "Icon", picture?.first, 8f, (h - 28f) / 2f, 28f, 28f, picture?.second ?? Color.white);
            string name = UiText.Plain(part.material.ProperName());
            PcKit.SetFitted(PcKit.Label(row, "Name", string.Empty, textX, 4f, textW, 22f, 16f, T.T1), name, textW, 16f, 13f, 22f);
            LocText left = PcKit.Label(row, "Stock", string.Empty, textX, 24f, textW, 20f, 14.5f, T.T2);
            page.Every(() =>
            {
                UiKit.SetText(left, Of(part.material, part.amount, Stock(part.material)));
                left.color = Stock(part.material) < part.amount ? T.Att : T.T2;
            });

            RectTransform always = PcKit.Rect(row, "Forever", w - 8f - StepperWidth - 6f - foreverW, 7f, foreverW, 34f);
            PcButton button = always.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(always, Color.clear, PcShapes.Fill(9f, 0f), true);
            LocText sign = PcKit.Label(always, "Sign", "∞", 0f, 0f, foreverW, 34f, 19f, T.T1, true, false, TextAlignmentOptions.Center);
            PcKit.Tip(always.gameObject, UI.UISIDESCREENS.FABRICATORSIDESCREEN.RECIPE_FOREVER);
            page.Every(() =>
            {
                bool on = fab.GetRecipeQueueCount(recipe) == ComplexFabricator.QUEUE_INFINITE;
                button.RestColour = on ? T.T1 : PcTheme.A(T.Ink, 0.055f);
                button.HoverColour = on ? T.T1 : PcTheme.A(T.Ink, 0.16f);
                button.Refresh();
                sign.color = on ? T.OnLight : T.T2;
            });
            button.Clicked = () =>
            {
                Hold(key);
                Choose(recipe);
                fab.SetRecipeQueueCount(recipe, fab.GetRecipeQueueCount(recipe) == ComplexFabricator.QUEUE_INFINITE ? 0 : ComplexFabricator.QUEUE_INFINITE);
                page.Refresh();
            };
            DrawStepper(page, new Line { Row = row, Height = h }, key, () => fab.GetRecipeQueueCount(recipe), by =>
            {
                Choose(recipe);
                Step(recipe, by);
            }, typed =>
            {
                Choose(recipe);
                fab.SetRecipeQueueCount(recipe, typed);
            });
            page.Space(h);
        }

        private static void DrawUnseen(PcPage page, List<string> unknown)
        {
            if (unknown.Count > 0)
            {
                TipUnseen(Part(page, null, Color.white, string.Format(PcSelectionText.OtherChoicesUnseen, unknown.Count), null, null, -1, null), unknown);
            }
        }

        private static void TipUnseen(RectTransform row, List<string> unknown) =>
            PcKit.Tip(row.gameObject, string.Format(UI.UISIDESCREENS.FABRICATORSIDESCREEN.UNDISCOVERED_INGREDIENTS_IN_CATEGORY, "    • " + string.Join("\n    • ", unknown)));

        /// <summary>A line of an open recipe; <paramref name="picked"/> 0 or 1 for one of several to choose from.</summary>
        private static RectTransform Part(PcPage page, Sprite icon, Color tint, string name, Func<string> value, Func<Color> colour, int picked, System.Action click)
        {
            const float x = PcPage.Side - 2f, minimum = 35f;
            float w = page.Inner + 4f;
            RectTransform row = PcKit.Rect(page.Content, "Part " + name, x, page.Y, w, minimum);
            Image back = UiKit.Image(row, Color.clear, PcShapes.Fill(8f, 0f), true);
            float textX = 8f;
            if (picked >= 0)
            {
                Image ring = PcKit.Icon(row, "Pick", PcGlyphs.Ring, textX, 0f, 20f, 20f, picked == 1 ? T.Acc : T.T3);
                if (picked == 1)
                {
                    PcKit.Icon(ring.transform, "Dot", PcGlyphs.Dot, 5f, 5f, 10f, 10f, T.Acc);
                }
                textX += 28f;
            }
            if (icon != null)
            {
                PcKit.Icon(row, "Icon", icon, textX, 0f, 28f, 28f, tint);
            }
            textX += icon != null || value != null ? 38f : 0f;
            string now = value != null ? value() : string.Empty;
            float valueW = now.Length > 0 ? Mathf.Min(UiText.Width(now, UiText.Body(15, T.T2)) + 14f, w * 0.55f) : 0f;
            float nameW = w - textX - valueW - 16f;
            LocText label = PcKit.Label(row, "Name", string.Empty, textX, 0f, nameW, minimum, 16f, value != null ? T.T1 : T.T3);
            float h = Mathf.Max(minimum, Wrap(label, name, nameW) + 8f);
            row.sizeDelta = new Vector2(w, h);
            UiKit.Place(label.rectTransform, textX, 0f, nameW, h);
            foreach (string piece in new[] { "Pick", "Icon" })
            {
                if (row.Find(piece) is RectTransform rt)
                {
                    rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -h / 2f);
                }
            }
            if (value != null)
            {
                LocText right = PcKit.Label(row, "Value", now, w - valueW - 8f, 0f, valueW, h, 15f, colour(), false, false, TextAlignmentOptions.Right);
                right.textWrappingMode = TextWrappingModes.Normal;
                right.overflowMode = TextOverflowModes.Overflow;
                page.Every(() =>
                {
                    string text = value();
                    if (text != now)
                    {
                        now = text;
                        UiKit.SetText(right, text);
                    }
                    right.color = colour();
                });
            }
            if (click != null)
            {
                PcButton button = row.gameObject.AddComponent<PcButton>();
                button.Back = back;
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, 0.08f);
                button.Clicked = click;
            }
            page.Space(h);
            return row;
        }

        /// <summary>What a product is good for, as the game lists it.</summary>
        private static List<Descriptor> Effects(Tag product)
        {
            List<Descriptor> effects = new List<Descriptor>();
            Element element = ElementLoader.GetElement(product);
            if (element != null)
            {
                GameUtil.CollectMaterialDescriptors(element, effects);
                return effects;
            }
            List<Descriptor> all = new List<Descriptor>();
            GameUtil.CollectAllDescriptors(Assets.GetPrefab(product), all);
            GameUtil.CollectEffectDescriptors(all, effects);
            return effects;
        }

        private static void DrawEffect(PcPage page, Descriptor effect)
        {
            const float x = PcPage.Side + 44f;
            float w = page.Inner - 44f - 6f;
            RectTransform row = PcKit.Rect(page.Content, "Effect", x, page.Y, w, 20f);
            UiKit.Image(row, Color.clear, null, true);
            LocText label = PcKit.Label(row, "Text", string.Empty, 0f, 0f, w, 20f, 14.5f, T.T2);
            float h = Wrap(label, UiText.Plain(effect.text).Trim().TrimStart('•', ' '), w) + 3f;
            row.sizeDelta = new Vector2(w, h);
            UiKit.Place(label.rectTransform, 0f, 0f, w, h);
            PcKit.Tip(row.gameObject, effect.tooltipText);
            page.Space(h);
        }

        /// <summary>The time for one, with what makes it shorter or longer, and the switch for "forever" (<paramref name="now"/> null: none here).</summary>
        private static void DrawTime(PcPage page, ComplexRecipe recipe, Func<ComplexRecipe> now)
        {
            page.Space(8f);
            const float x = PcPage.Side + 6f, h = 44f;
            float w = page.Inner - 12f;
            PcKit.Rule(page.Content, "TimeRule", x, page.Y, w, 1f);
            string seconds = " " + (string)UI.UNITSUFFIXES.SECONDS;
            string Text()
            {
                float time = recipe.time * fab.GetTotalSpeedModifier();
                string text = string.Format(PcSelectionText.TimeEach, time.ToString("0.#", CultureInfo.CurrentCulture));
                return time == recipe.time ? text : text + " " + (time < recipe.time ? UI.BUILDINGEFFECTS.COMPLEXFABRICATOR_SPEED_MODIFIER_GOOD : UI.BUILDINGEFFECTS.COMPLEXFABRICATOR_SPEED_MODIFIER_BAD);
            }
            RectTransform left = PcKit.Rect(page.Content, "Time", x, page.Y, w * 0.6f, h);
            UiKit.Image(left, Color.clear, null, true);
            LocText label = PcKit.Label(left, "Text", Text(), 0f, 0f, w * 0.6f, h, 15f, T.T2);
            page.Every(() =>
            {
                float speed = fab.GetTotalSpeedModifier();
                UiKit.SetText(label, Text());
                label.color = speed < 1f ? T.Good : speed > 1f ? T.Bad : T.T2;
            });
            ToolTip tip = left.gameObject.AddOrGet<ToolTip>();
            tip.OnToolTip = () =>
            {
                string text = string.Format(UI.UISIDESCREENS.FABRICATORSIDESCREEN.TOOLTIPS.RECIPE_WORKTIME, recipe.time * fab.GetTotalSpeedModifier() + seconds);
                return fab.GetTotalSpeedModifier() == 1f ? text
                    : text + "\n\n" + ((string)UI.BUILDINGEFFECTS.TOOLTIPS.COMPLEXFABRICATOR_SPEED_MODIFIER_TITLE).Replace("{BASE}", recipe.time + seconds) + fab.GetSpeedModifierProvidersList();
            };

            if (now == null || !recipe.IsRequiredTechOrPOIUnlocked() && fab.GetRecipeQueueCount(recipe) == 0)
            {
                // Each material has its own switch, or nothing can be ordered before its research.
                page.Space(h + 4f);
                return;
            }
            string forever = UI.UISIDESCREENS.FABRICATORSIDESCREEN.RECIPE_FOREVER;
            float nameW = UiText.Width(forever, UiText.Body(15, T.T1, true)) + 6f;
            RectTransform right = PcKit.Rect(page.Content, "Forever", x + w - nameW - 58f, page.Y + 5f, nameW + 58f, 36f);
            PcButton button = right.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(right, Color.clear, PcShapes.Fill(9f, 0f), true);
            button.RestColour = Color.clear;
            button.HoverColour = PcTheme.A(T.Ink, 0.06f);
            PcKit.Label(right, "Name", forever, 4f, 0f, nameW, 36f, 15f, T.T1, true);
            Image track = PcKit.Plate(right, "Track", nameW + 10f, 5f, 46f, 26f, Color.clear);
            track.sprite = PcShapes.Fill(13f, 0f);
            track.type = Image.Type.Sliced;
            Image knob = PcKit.Icon(track.transform, "Knob", PcGlyphs.Dot, 3f, 3f, 20f, 20f);
            page.Every(() =>
            {
                bool on = fab.GetRecipeQueueCount(now()) == ComplexFabricator.QUEUE_INFINITE;
                track.color = on ? T.SwitchOn : PcTheme.A(T.Ink, 0.16f);
                knob.color = on ? T.KnobOn : T.T2;
                knob.rectTransform.anchoredPosition = new Vector2(on ? 33f : 13f, knob.rectTransform.anchoredPosition.y);
            });
            button.Clicked = () =>
            {
                Hold(open);
                ComplexRecipe one = now();
                Choose(one);
                fab.SetRecipeQueueCount(one, fab.GetRecipeQueueCount(one) == ComplexFabricator.QUEUE_INFINITE ? 0 : ComplexFabricator.QUEUE_INFINITE);
                page.Refresh();
            };
            page.Space(h + 4f);
        }
    }

    /// <summary>
    /// A number to type over: its edge is stronger under the mouse and in the accent while typing, and the click that enters
    /// it selects the whole number, so that what is typed replaces it.
    /// </summary>
    internal sealed class PcNumberLook : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler,
        UnityEngine.EventSystems.IPointerClickHandler
    {
        private readonly PcSurface surface = PcTheme.Surface;
        public TMP_InputField Field;
        public Image Edge;
        private bool hover;
        private bool typing;
        private bool entering;

        public void Typing(bool now)
        {
            typing = entering = now;
            Refresh();
        }

        private void Refresh()
        {
            using PcTheme.Scope on = PcTheme.On(surface);
            PcTheme t = PcTheme.Current;
            Edge.color = typing ? t.Acc : PcTheme.A(t.Ink, hover ? 0.6f : 0.32f);
        }

        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (entering)
            {
                entering = false;
                UiKit.Focus(Field, true);
            }
        }

        public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
        {
            hover = true;
            Refresh();
        }

        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
        {
            hover = false;
            Refresh();
        }
    }
}
