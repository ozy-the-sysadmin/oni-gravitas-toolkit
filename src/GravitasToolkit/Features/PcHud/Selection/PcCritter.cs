using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Overview of a critter: what it eats and leaves on blueprint paper as a building's, its vitals, what a ranch gets from
    /// it, its eggs, then what else the game says. Its description is under Details.
    /// </summary>
    internal static class PcCritter
    {
        /// <summary>More kinds of droppings than this share one line.</summary>
        private const int MostFlows = 3;

        private const float SameRate = 0.03f;

        private static readonly HashSet<string> moods = new HashSet<string> { "Happy", "Neutral", "Glum", "Miserable" };

        private static PcTheme T => PcTheme.Current;

        public static bool Serves(GameObject target) => target.TryGetComponent(out CreatureBrain _) && !target.HasTag(GameTags.Robot);

        // ---- State ----

        /// <summary>The mood stands at the happiness, wild or tame under the name, what it does beside it.</summary>
        public static bool Tells(GameObject target, StatusItemGroup.Entry entry)
        {
            WildnessMonitor.Def wildness = target.GetDef<WildnessMonitor.Def>();
            return moods.Contains(entry.item.Id) || IsMain(entry) && !IsTrouble(entry.item.notificationType) || Extra(target)?.item == entry.item
                || wildness != null && (entry.item.Id == wildness.wildEffect.Id || entry.item.Id == wildness.tameEffect.Id);
        }

        private static bool IsTrouble(NotificationType type) => type == NotificationType.Bad || type == NotificationType.BadMinor || type == NotificationType.DuplicantThreatening;

        private static bool IsMain(StatusItemGroup.Entry entry) => entry.category != null && entry.category.Id == "Main";

        private static StatusItemGroup.Entry? Find(GameObject target, Func<StatusItemGroup.Entry, bool> which)
        {
            StatusItemGroup group = target != null && target.TryGetComponent(out KSelectable selectable) ? selectable.GetStatusItemGroup() : null;
            for (int i = 0; group != null && i < group.Count; i++)
            {
                if (which(group[i]))
                {
                    return group[i];
                }
            }
            return null;
        }

        public static string State(GameObject target, out Color colour)
        {
            colour = T.T2;
            StatusItemGroup.Entry? now = Find(target, IsMain);
            string text = UiText.Plain(now != null ? now.Value.GetName() : (string)CREATURES.STATUSITEMS.IDLE.NAME);
            StatusItemGroup.Entry? extra = target != null ? Extra(target) : null;
            return extra != null ? string.Format(PcSelectionText.Subtitle, text, UiText.Plain(extra.Value.GetName())) : text;
        }

        /// <summary>A single other state ("Looking for Food") stands beside what it does; more of them have their own section.</summary>
        private static StatusItemGroup.Entry? Extra(GameObject target)
        {
            WildnessMonitor.Def wildness = target.GetDef<WildnessMonitor.Def>();
            bool Other(StatusItemGroup.Entry entry) => !IsMain(entry) && !IsTrouble(entry.item.notificationType) && !entry.item.showInHoverCardOnly && entry.item.statusItemClickCallback == null
                && !moods.Contains(entry.item.Id) && (wildness == null || entry.item.Id != wildness.wildEffect.Id && entry.item.Id != wildness.tameEffect.Id);
            StatusItemGroup.Entry? one = Find(target, Other);
            return one != null && Find(target, entry => Other(entry) && entry.item != one.Value.item) == null ? one : null;
        }

        /// <summary>"Satisfied"; empty for one without moods.</summary>
        public static string Mood(GameObject target)
        {
            StatusItemGroup.Entry? mood = Find(target, entry => moods.Contains(entry.item.Id));
            return mood != null ? PcGamePanel.ValueOf(mood.Value.GetName()) : string.Empty;
        }

        public static Color MoodColour(GameObject target)
        {
            string id = Find(target, entry => moods.Contains(entry.item.Id))?.item.Id;
            return id == "Miserable" ? T.Danger : id == "Glum" ? T.Att : id == "Happy" ? T.Good : T.T0;
        }

        /// <summary>The temperatures it is comfortable at; empty where there is no such limit.</summary>
        public static string Comfort(GameObject target)
        {
            CritterTemperatureMonitor.Def limits = target.GetDef<CritterTemperatureMonitor.Def>();
            return limits == null || limits.temperatureColdUncomfortable < 0f || limits.temperatureHotUncomfortable > 1e5f ? string.Empty
                : string.Format(PcSelectionText.Comfortable, GameUtil.GetFormattedTemperature(limits.temperatureColdUncomfortable, displayUnits: false), GameUtil.GetFormattedTemperature(limits.temperatureHotUncomfortable));
        }

        public static Color ComfortColour(GameObject target)
        {
            CritterTemperatureMonitor.Def limits = target != null ? target.GetDef<CritterTemperatureMonitor.Def>() : null;
            AmountInstance now = target != null ? Db.Get().Amounts.CritterTemperature.Lookup(target) : null;
            return limits == null || now == null ? T.T0 : now.value < limits.temperatureColdDeadly || now.value > limits.temperatureHotDeadly ? T.Danger
                : now.value < limits.temperatureColdUncomfortable || now.value > limits.temperatureHotUncomfortable ? T.Att : T.T0;
        }

        // ---- The page ----

        public static void Draw(PcPage page, GameObject target)
        {
            DrawDiet(page, target);
            PcGamePanel.DrawVitals(page, target, null);
        }

        /// <summary>After the states: products, eggs, and the game's other lines.</summary>
        public static void DrawMore(PcPage page, GameObject target)
        {
            HashSet<string> told = new HashSet<string>();
            DrawProducts(page, target, told);
            DrawEggs(page, target);
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            DrawEffects(page, info, told);
            foreach (CollapsibleDetailContentPanel section in PcGamePanel.Sections(PcGamePanel.Info))
            {
                if (section != info.statusItemPanel && section != info.vitalsPanel && section != info.infoPanel && section != info.effectsPanel && section != info.requirementsPanel && section != info.fertilityPanel)
                {
                    PcGamePanel.Draw(page, section);
                }
            }
        }

        // ---- What it eats ----

        private static void DrawDiet(PcPage page, GameObject target)
        {
            Diet diet = DietManager.Instance.GetPrefabDiet(target);
            if (diet == null || diet.infos.Length == 0)
            {
                return;
            }
            AmountInstance calories = Db.Get().Amounts.Calories.Lookup(target);
            // Calories burnt each second, now: a wild or unhappy one eats less.
            Func<float> burns = () => calories != null ? Mathf.Max(0f, -calories.deltaAttribute.GetTotalValue()) : 0f;
            List<List<Diet.Info>> groups = diet.infos.GroupBy(info => info.producedElement).Select(group => group.ToList()).ToList();
            if (groups.Count > MostFlows)
            {
                groups = new List<List<Diet.Info>> { diet.infos.ToList() };
            }
            PcPlan plan = new PcPlan();
            foreach (List<Diet.Info> infos in groups)
            {
                List<KeyValuePair<Tag, Diet.Info>> foods = infos.SelectMany(info => info.consumedTags.Select(tag => new KeyValuePair<Tag, Diet.Info>(tag, info)))
                    .Where(food => Assets.TryGetPrefab(food.Key) != null)
                    .OrderByDescending(food => InStock(food.Key)).ThenByDescending(food => DiscoveredResources.Instance.IsDiscovered(food.Key)).ToList();
                if (foods.Count == 0)
                {
                    continue;
                }
                Diet.Info first = foods[0].Value;
                // The amounts are those of the food it names.
                plan.In.Add(FlowOf(foods.Select(food => food.Key).ToList(), () => Eats(foods[0].Key, first, burns()),
                    () => string.Join("\n", foods.Take(MostListed).Select(food => string.Format(PcSelectionText.FoodRate, Name(food.Key), Eats(food.Key, food.Value, burns()))))
                        + (foods.Count > MostListed ? "\n" + string.Format(PcSelectionText.MoreItems, foods.Count - MostListed) : string.Empty)));
                List<Tag> leaves = foods.Select(food => food.Value.producedElement).Where(tag => tag.IsValid).Distinct().ToList();
                if (leaves.Count > 0)
                {
                    bool oneYield = infos.All(info => Same(info.producedConversionRate / info.caloriesPerKg, first.producedConversionRate / first.caloriesPerKg));
                    plan.Out.Add(FlowOf(leaves, () => PcDetails.PerCycle(burns() / first.caloriesPerKg * first.producedConversionRate),
                        oneYield ? (Func<string>)null : () => PcSelectionText.DependsOnFood));
                }
            }
            plan.DrawShort(page);
        }

        private const int MostListed = 20;

        private static bool InStock(Tag tag) => ClusterManager.Instance.activeWorld.worldInventory.GetAmount(tag, false) > 0f;

        private static bool Same(float one, float other) => Mathf.Abs(one - other) <= SameRate * Mathf.Abs(other);

        private static string Name(Tag tag) => tag.ProperNameStripLink();

        private static PcPlan.Flow FlowOf(List<Tag> items, Func<string> value, Func<string> tip)
        {
            Tuple<Sprite, Color> picture = Def.GetUISprite(items[0]);
            string name = items.Count == 1 ? Name(items[0]) : string.Format(PcSelectionText.AndMore, Name(items[0]), items.Count - 1);
            return new PcPlan.Flow { Icon = picture?.first, Tint = picture?.second ?? Color.white, Name = name, Value = value, Tip = tip };
        }

        /// <summary>How much of a food it takes a cycle: a mass, a part of a living plant, or whole critters.</summary>
        private static string Eats(Tag food, Diet.Info info, float burns)
        {
            float rate = burns / info.caloriesPerKg;
            switch (info.foodType)
            {
                case Diet.Info.FoodType.EatPlantDirectly:
                case Diet.Info.FoodType.EatPlantStorage:
                    GameObject plant = Assets.GetPrefab(food);
                    IPlantConsumptionInstructions eaten = plant.GetComponent<IPlantConsumptionInstructions>() ?? plant.GetSMI<IPlantConsumptionInstructions>();
                    return eaten != null ? UiText.Plain(eaten.GetFormattedConsumptionPerCycle(rate)) : string.Empty;
                case Diet.Info.FoodType.EatPrey:
                case Diet.Info.FoodType.EatButcheredPrey:
                    return GameUtil.GetFormattedUnits(rate, GameUtil.TimeSlice.PerCycle);
                default:
                    return PcDetails.PerCycle(rate);
            }
        }

        // ---- What a ranch gets ----

        private static void DrawProducts(PcPage page, GameObject target, HashSet<string> told)
        {
            List<Descriptor> replaced = new List<Descriptor>();
            CreatureCalorieMonitor.Def eats = target.GetDef<CreatureCalorieMonitor.Def>();
            if (eats != null && target.GetSMI<CreatureCalorieMonitor.Instance>() != null)
            {
                eats.CollectDescriptors(target, replaced);
            }
            List<System.Action> rows = new List<System.Action>();
            void Add(Tag item, string mass, string how, string tip = null)
            {
                Tuple<Sprite, Color> picture = Def.GetUISprite(item);
                rows.Add(() => page.Thing(picture?.first, picture?.second, Name(item), () => how, () => mass, tip: tip));
            }
            void Replace(IGameObjectEffectDescriptor def, Tag item, string mass, string how)
            {
                int n = replaced.Count;
                def.CollectDescriptors(target, replaced);
                Add(item, mass, how, replaced.Count > n ? replaced[n].tooltipText : null);
            }
            string Every(float seconds) => string.Format(PcSelectionText.ShearedEvery, GameUtil.GetFormattedCycles(seconds));

            ScaleGrowthMonitor.Def scales = target.GetDef<ScaleGrowthMonitor.Def>();
            if (scales != null)
            {
                string every = Every(1f / scales.defaultGrowthRate);
                Replace(scales, scales.itemDroppedOnShear, GameUtil.GetFormattedMass(scales.dropMass), scales.targetAtmosphere == 0 ? every : string.Format(PcSelectionText.Subtitle, every, Name(scales.targetAtmosphere.CreateTag())));
            }
            WellFedShearable.Def fed = target.GetDef<WellFedShearable.Def>();
            if (fed != null)
            {
                Replace(fed, fed.itemDroppedOnShear, GameUtil.GetFormattedMass(fed.dropMass), Every(fed.growthDurationCycles * 600f));
            }
            ElementGrowthMonitor.Def warm = target.GetDef<ElementGrowthMonitor.Def>();
            if (warm != null)
            {
                Replace(warm, warm.itemDroppedOnShear, GameUtil.GetFormattedMass(warm.dropMass), string.Format(PcSelectionText.Subtitle, Every(1f / warm.defaultGrowthRate),
                    string.Format(PcSelectionText.FoodAt, GameUtil.GetFormattedTemperature(warm.minTemperature, displayUnits: false), GameUtil.GetFormattedTemperature(warm.maxTemperature))));
            }
            FertilityShearable.Def fertile = target.GetDef<FertilityShearable.Def>();
            if (fertile != null)
            {
                Replace(fertile, fertile.milkElement.CreateTag(), GameUtil.GetFormattedMass(fertile.dropMass),
                    string.Format(fertile.requiresHappy ? PcSelectionText.MilkedHappy : PcSelectionText.MilkedTame, GameUtil.GetFormattedPercent(fertile.minimumFertility)));
            }
            MilkProductionMonitor.Def milk = target.GetDef<MilkProductionMonitor.Def>();
            if (milk != null)
            {
                Add(milk.element.CreateTag(), GameUtil.GetFormattedMass(milk.Capacity), PcSelectionText.MilkedFull);
            }
            MoltDropperMonitor.Def molt = target.GetDef<MoltDropperMonitor.Def>();
            if (molt != null)
            {
                Replace(molt, molt.onGrowDropID, PcDetails.PerCycle(molt.massToDrop / 600f), PcSelectionText.WhileHappy);
            }
            foreach (Descriptor line in replaced)
            {
                told.Add(PcGamePanel.NameOf(UiText.Plain(line.text).Trim().TrimStart('•').Trim()));
            }
            if (rows.Count > 0)
            {
                page.Section(PcSelectionText.Products);
                rows.ForEach(row => row());
            }
        }

        // ---- Eggs ----

        private static void DrawEggs(PcPage page, GameObject target)
        {
            FertilityMonitor.Instance fertility = target.GetSMI<FertilityMonitor.Instance>();
            List<FertilityMonitor.BreedingChance> chances = fertility?.breedingChances?.Where(chance => Assets.TryGetPrefab(chance.egg) != null && Game.IsCorrectDlcActiveForCurrentSave(Assets.GetPrefab(chance.egg).GetComponent<KPrefabID>())).ToList();
            if (chances == null || chances.Count == 0)
            {
                return;
            }
            page.Section(UI.DETAILTABS.SIMPLEINFO.GROUPNAME_FERTILITY, () => NextEgg(fertility.fertility));
            Transform lines = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info).fertilityPanel.Content;
            for (int i = 0; i < chances.Count; i++)
            {
                FertilityMonitor.BreedingChance chance = chances[i];
                Tuple<Sprite, Color> picture = Def.GetUISprite(chance.egg);
                RectTransform row = page.Thing(picture?.first, picture?.second, Name(chance.egg), null, () => GameUtil.GetFormattedPercent(chance.weight * 100f), dim: chance.weight <= 0f);
                // The game's line has what raises the chance.
                Transform line = lines.Find("breeding_" + i);
                PcMirror.Tip(row.gameObject, line != null ? line.GetComponentInChildren<ToolTip>(true) : null);
            }
        }

        private static string NextEgg(AmountInstance fertility)
        {
            float rate = fertility.deltaAttribute.GetTotalValue();
            return rate <= 0f ? string.Empty : string.Format(PcSelectionText.NextEgg, GameUtil.GetFormattedCycles((fertility.GetMax() - fertility.value) / rate));
        }

        // ---- The rest ----

        private static void DrawEffects(PcPage page, SimpleInfoScreen info, HashSet<string> told)
        {
            string method = PcGamePanel.NameOf(UiText.Plain(UI.BUILDINGEFFECTS.CAPTURE_METHOD_WRANGLE));
            List<LocText> lines = PcDetails.Lines(info.requirementsPanel, told, new HashSet<string>()).Concat(PcDetails.Lines(info.effectsPanel, told, new HashSet<string>())).ToList();
            List<LocText> ways = lines.Where(line => PcGamePanel.NameOf(PcDetails.Bare(line)) == method).ToList();
            if (lines.Count == 0)
            {
                return;
            }
            page.Section(null);
            foreach (LocText line in lines.Except(ways))
            {
                PcDetails.Line(page, line);
            }
            if (ways.Count > 0)
            {
                string caught = string.Join(", ", ways.Select(line => PcGamePanel.ValueOf(PcDetails.Bare(line))));
                RectTransform row = page.Row(PcSelectionText.CaughtWith, () => caught);
                List<ToolTip> tips = ways.Select(line => line.GetComponentInParent<ToolTip>()).Where(tip => tip != null).ToList();
                PcMirror.Tip(row.gameObject, tips.FirstOrDefault());
            }
        }
    }
}
