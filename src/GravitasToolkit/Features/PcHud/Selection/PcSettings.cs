using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GravitasToolkit.Core;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The Settings tab: what is stored, what is made (<see cref="PcProduction"/>), and the common settings drawn in the card's look (capacity, accepted
    /// materials, sliders, thresholds, switches, buttons). Settings of any other kind stay the game's own controls.
    /// </summary>
    internal static class PcSettings
    {
        private static readonly HashSet<Tag> opened = new HashSet<Tag>();
        private const int MaxStored = 4;

        private static RectTransform searchBox;
        private static string search = string.Empty;

        /// <summary>The settings the game offers for the selected object, in its order.</summary>
        public static List<SideScreenContent> Screens()
        {
            return DetailsScreen.Instance.sortedSideScreens.Where(screen => screen.Key.tab == DetailsScreen.SidescreenTabTypes.Config && !(screen.Key.screenInstance is NoConfigSideScreen))
                .Select(screen => screen.Key.screenInstance).ToList();
        }

        /// <summary>The tab is named after the list it is about; "Overview" when it holds only settings.</summary>
        public static string TabName()
        {
            List<SideScreenContent> screens = Screens();
            return screens.Exists(screen => screen is ComplexFabricatorSideScreen) ? (string)PcSelectionText.RecipesTab
                : screens.Exists(screen => screen is PlanterSideScreen) ? (string)PcSelectionText.PlantsTab
                : screens.Exists(screen => screen is FilterableCompostSideScreen) ? (string)PcSelectionText.Accepts
                : screens.Exists(screen => screen is TreeFilterableSideScreen || screen is SingleItemSelectionSideScreen) ? (string)PcSelectionText.StorageTab
                : screens.Exists(screen => screen is FilterSideScreen) ? (string)PcSelectionText.FilterTab
                : (string)PcSelectionText.Overview;
        }

        /// <summary>Inspect and the capacity first, a rocket's page in its own order, then the long lists after the short settings, and last who may deliver; the long list of plants after that.</summary>
        public static float Order(SideScreenContent screen)
        {
            return PcSettingsRockets.Order(screen) ?? (screen is LoreBearerSideScreen ? -1 : screen is CapacityControlSideScreen ? 0 : screen is TreeFilterableSideScreen || screen is ComplexFabricatorSideScreen || screen is AssignableSideScreen || screen is SingleItemSelectionSideScreenBase ? 2 : screen is AutomatableSideScreen ? 3 : screen is PlanterSideScreen ? 4 : 1);
        }

        /// <summary>Kinds of settings only the game can show.</summary>
        private static readonly HashSet<Type> borrowed = new HashSet<Type>();

        public static void Borrows(IEnumerable<SideScreenContent> screens) => borrowed.UnionWith(screens.Select(screen => screen.GetType()));

        /// <summary>A list of any length, or the game's own controls, fill the first page: what else there is to know has a tab of its own.</summary>
        public static bool FillPage()
        {
            return Screens().Exists(screen => screen is ComplexFabricatorSideScreen || screen is PlanterSideScreen || screen is TreeFilterableSideScreen || screen is FlatTagFilterSideScreen || screen is SingleItemSelectionSideScreenBase
                || screen is FilterableCompostSideScreen || screen is AccessControlSideScreen || screen is AssignableSideScreen || screen is TelepadSideScreen || PcSettingsRockets.Order(screen) != null || borrowed.Contains(screen.GetType()));
        }

        /// <summary>Another object is selected.</summary>
        public static void Reset()
        {
            opened.Clear();
            PcProduction.Reset();
            PcAssign.Reset();
            PcCompost.Reset();
            PcPlanter.Reset();
            PcSettingsDials.Reset();
            PcSettingsPicks.Reset();
            PcSettingsRockets.Reset();
            PcSideCard.Close();
            search = string.Empty;
            searchBox = null;
        }

        public static bool Prioritised(GameObject target) => target.TryGetComponent(out Prioritizable p) && p.IsPrioritizable()
            && !(target.TryGetComponent(out Geyser _) && target.TryGetComponent(out Studyable study) && study.Studied);

        public static void DrawPriority(PcPage page, GameObject target)
        {
            Prioritizable priority = target.GetComponent<Prioritizable>();
            float left = Mathf.Ceil(UiText.Width(PcSelectionText.Priority, UiText.Body(16, PcTheme.Current.T2, true))) + 14f;
            PcKit.Label(page.Content, "Name", PcSelectionText.Priority, PcPage.Side, page.Y, left, 36f, 16f, PcTheme.Current.T2, true);
            List<string> names = Enumerable.Range(1, 9).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToList();
            names.Add(PcToolsText.TopPriorityMark);
            page.Choice(names, () =>
            {
                if (priority == null)
                {
                    return -1;
                }
                PrioritySetting now = priority.GetMasterPriority();
                return now.priority_class == PriorityScreen.PriorityClass.topPriority ? 9 : now.priority_value - 1;
            }, i =>
            {
                PrioritySetting picked = i == 9 ? new PrioritySetting(PriorityScreen.PriorityClass.topPriority, 1) : new PrioritySetting(PriorityScreen.PriorityClass.basic, i + 1);
                priority.SetMasterPriority(picked);
                // The game's sound, higher with the level.
                PriorityScreen.PlayPriorityConfirmSound(picked);
            }, 17f, null, left, true);
        }

        /// <summary>Kinds of settings whose drawing failed: the game's own controls stand in for them.</summary>
        private static readonly HashSet<Type> failed = new HashSet<Type>();

        /// <summary>Draws a setting; false when the game's own control must stay.</summary>
        public static bool Draw(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            if (failed.Contains(screen.GetType()))
            {
                return false;
            }
            try
            {
                return PcSettingsDials.Draw(page, screen, target, redraw) || PcSettingsPicks.Draw(page, screen, target, redraw) || PcSettingsRockets.Draw(page, screen, target, redraw)
                    || DrawCommon(page, screen, target, redraw);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud." + screen.GetType().Name, e);
                // Changes the shape, so the card is drawn again without what was begun here.
                failed.Add(screen.GetType());
                return false;
            }
        }

        /// <summary>A number that changes when the card must be drawn again for this setting.</summary>
        public static int Shape(SideScreenContent screen, GameObject target)
        {
            if (failed.Contains(screen.GetType()))
            {
                return -1;
            }
            try
            {
                return screen is AssignableSideScreen ? PcAssign.Shape(target) : screen is PlanterSideScreen planter ? PcPlanter.Shape(planter, target) : screen is FilterableCompostSideScreen ? PcCompost.Shape()
                    : TagShape(screen) + PcSettingsDials.Shape(screen, target) + PcSettingsPicks.Shape(screen, target) + PcSettingsRockets.Shape(screen, target);
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud." + screen.GetType().Name, e);
                failed.Add(screen.GetType());
                return -1;
            }
        }

        private static bool DrawCommon(PcPage page, SideScreenContent screen, GameObject target, System.Action redraw)
        {
            Type type = screen.GetType();
            if (type == typeof(TreeFilterableSideScreen))
            {
                DrawFilter(page, target, redraw);
            }
            else if (type == typeof(ComplexFabricatorSideScreen))
            {
                if (!PcProduction.Serves(target))
                {
                    return false;
                }
                PcProduction.Draw(page, target, redraw);
            }
            else if (type == typeof(AssignableSideScreen))
            {
                // An item has it on its first tab.
                if (!PcAssign.OnItem(target))
                {
                    PcAssign.Draw(page, target, redraw);
                }
            }
            else if (type == typeof(PlanterSideScreen))
            {
                return PcPlanter.Draw(page, (PlanterSideScreen)screen, target, redraw);
            }
            else if (type == typeof(TelepadSideScreen))
            {
                PcPod.Draw(page, redraw);
            }
            else if (type == typeof(CapacityControlSideScreen))
            {
                DrawCapacity(page, target.GetComponent<IUserControlledCapacity>() ?? target.GetSMI<IUserControlledCapacity>());
                DrawStored(page, target);
            }
            else if (type == typeof(SingleSliderSideScreen))
            {
                return DrawSlider(page, screen, target.GetComponent<ISingleSliderControl>() ?? target.GetSMI<ISingleSliderControl>());
            }
            else if (type == typeof(IntSliderSideScreen))
            {
                return DrawSlider(page, screen, target.GetComponent<IIntSliderControl>() ?? target.GetSMI<IIntSliderControl>());
            }
            else if (type == typeof(ThresholdSwitchSideScreen))
            {
                DrawThreshold(page, target.GetComponent<IThresholdSwitch>());
            }
            else if (type == typeof(SingleCheckboxSideScreen))
            {
                ICheckboxControl box = target.GetComponent<ICheckboxControl>() ?? target.GetSMI<ICheckboxControl>();
                page.Section(null);
                page.Switch(UiText.Plain(box.CheckboxLabel), box.GetCheckboxValue, box.SetCheckboxValue, box.CheckboxTooltip);
            }
            else if (type == typeof(AutomatableSideScreen))
            {
                Automatable automatable = target.GetComponent<Automatable>();
                // The game's row, whose words depend on the building (No manual delivery, or another mod).
                Transform row = ((AutomatableSideScreen)screen).allowManualToggle.transform.parent;
                page.Section(null);
                RectTransform line = page.Switch(UiText.Plain(row.GetComponentInChildren<LocText>(true).text), () => automatable != null && !automatable.GetAutomationOnly(),
                    on => automatable.SetAutomationOnly(!on));
                PcMirror.Tip(line.gameObject, row.GetComponent<ToolTip>());
            }
            else if (type == typeof(FilterableCompostSideScreen))
            {
                PcCompost.Draw(page, redraw);
            }
            else if (screen is TagListSideScreen)
            {
                return DrawTags(page, screen, redraw);
            }
            else if (type == typeof(LoreBearerSideScreen))
            {
                DrawLore(page, target, redraw);
            }
            else if (type == typeof(ButtonMenuSideScreen))
            {
                // On what is no building (a locker, a wreck) they are why one clicks it.
                DrawButtons(page, target, redraw, !target.TryGetComponent(out Building _));
            }
            else
            {
                return false;
            }
            return true;
        }

        // ---- This mod's own lists (boosters of a robot, germs of a sensor) ----

        /// <summary>The list's rows as switches, with their pictures; a click is the list's own.</summary>
        private static bool DrawTags(PcPage page, SideScreenContent screen, System.Action redraw)
        {
            List<HierarchyReferences> rows = TagRows(screen);
            if (rows.Count == 0)
            {
                return false;
            }
            page.Section(screen.GetTitle());
            string header = TagHeader(screen);
            if (header.Length > 0)
            {
                page.Paragraph(header, PcTheme.Current.T2, 15f);
                page.Space(4f);
            }
            foreach (HierarchyReferences row in rows)
            {
                MultiToggle toggle = row.GetReference<MultiToggle>("Toggle");
                LocText label = row.GetReference<LocText>("Label");
                Image icon = row.GetReference<Image>("Icon");
                RectTransform line = page.Switch(UiText.Plain(label.text), () => toggle != null && toggle.CurrentState == 1, _ =>
                {
                    toggle.onClick();
                    redraw();
                }, null, icon.sprite, icon.color);
                PcMirror.Tip(line.gameObject, toggle.GetComponent<ToolTip>());
            }
            return true;
        }

        private static List<HierarchyReferences> TagRows(SideScreenContent screen)
        {
            return screen.GetComponentsInChildren<HierarchyReferences>().Where(row => row.HasReference("Toggle") && row.HasReference("Label") && row.HasReference("Icon")).ToList();
        }

        private static string TagHeader(SideScreenContent screen)
        {
            Transform block = screen.transform.Find("Explanation");
            LocText text = block != null ? block.GetComponentInChildren<LocText>() : null;
            return text != null ? UiText.Plain(text.text) : string.Empty;
        }

        /// <summary>Changes with the words and the choice in this mod's own lists.</summary>
        private static int TagShape(SideScreenContent screen)
        {
            if (!(screen is TagListSideScreen))
            {
                return 0;
            }
            int n = TagHeader(screen).GetHashCode();
            foreach (HierarchyReferences row in TagRows(screen))
            {
                n = n * 31 + row.GetReference<LocText>("Label").text.GetHashCode();
            }
            return n;
        }

        // ---- Capacity ----

        private static void DrawCapacity(PcPage page, IUserControlledCapacity capacity)
        {
            string unit = UiText.Plain(capacity.CapacityUnits).Trim();
            float span = Mathf.Max(capacity.MaxCapacity - capacity.MinCapacity, 0.0001f);
            page.Section(PcSelectionText.Stored, () => Number(capacity.AmountStored) + " " + unit);
            page.Slider(PcSelectionText.Limit, () => capacity.UserMaxCapacity, value => capacity.UserMaxCapacity = Whole(Mathf.Clamp(value, capacity.MinCapacity, capacity.MaxCapacity), capacity.WholeValues),
                value => (value - capacity.MinCapacity) / span, share => capacity.MinCapacity + share * span, Plain, unit, null);
        }

        /// <summary>What there is most of inside, with its freshness and germs when it has some.</summary>
        private static void DrawStored(PcPage page, GameObject target)
        {
            foreach (Tag tag in Stored(target))
            {
                Tag item = tag;
                Tuple<Sprite, Color> icon = Def.GetUISprite(item);
                Func<string> amount = () => target != null && target.TryGetComponent(out Storage storage) ? GameUtil.GetFormattedMass(storage.GetMassAvailable(item)) : string.Empty;
                if (!HasCondition(target, item))
                {
                    page.Row(TagManager.GetProperName(item, true), amount, null, icon?.first, icon?.second);
                    continue;
                }
                RectTransform row = page.Thing(icon?.first, icon?.second, TagManager.GetProperName(item, true), () => Condition(target, item), amount);
                row.Find("Small").GetComponent<LocText>().richText = true;
                row.gameObject.AddOrGet<ToolTip>().OnToolTip = () => FoodTip(target, item);
            }
        }

        /// <summary>The pieces of one kind inside, by freshness: those that rot first come first.</summary>
        private static List<KeyValuePair<GameObject, Rottable.Instance>> Pieces(GameObject target, Tag tag)
        {
            return target != null && target.TryGetComponent(out Storage storage)
                ? storage.items.Where(item => item != null && item.PrefabID() == tag).Select(item => new KeyValuePair<GameObject, Rottable.Instance>(item, item.GetSMI<Rottable.Instance>()))
                    .OrderBy(piece => piece.Value?.RotConstitutionPercentage ?? 1f).ToList()
                : new List<KeyValuePair<GameObject, Rottable.Instance>>();
        }

        /// <summary>Whether it is food, can rot or carries germs.</summary>
        public static bool HasCondition(GameObject target, Tag tag)
        {
            return Pieces(target, tag).Any(piece => piece.Value != null || piece.Key.TryGetComponent(out Edible _) || piece.Key.TryGetComponent(out PrimaryElement element) && element.DiseaseCount > 0);
        }

        /// <summary>"92% fresh · No germs"; a range when the pieces differ. Stale food and germs are in the warning colour.</summary>
        private static string Condition(GameObject target, Tag tag)
        {
            List<KeyValuePair<GameObject, Rottable.Instance>> pieces = Pieces(target, tag);
            List<Rottable.Instance> rotting = pieces.Where(piece => piece.Value != null).Select(piece => piece.Value).ToList();
            string fresh = pieces.Exists(piece => piece.Key.TryGetComponent(out Edible _)) ? PcSelectionText.NeverSpoils : string.Empty;
            if (rotting.Count > 0)
            {
                int low = Percent(rotting[0]), high = Percent(rotting[rotting.Count - 1]);
                bool stale = rotting[0].RotValue < rotting[0].def.staleTime;
                fresh = string.Format(PcSelectionText.Fresh, low == high ? low + "%" : string.Format(PcSelectionText.FromTo, low, high + "%"));
                fresh = stale ? PcPage.Tint(fresh, PcTheme.Current.Att) : fresh;
            }
            string germs = Germs(pieces);
            germs = germs.Length > 0 ? PcPage.Tint(germs, PcTheme.Current.Att) : PcSelectionText.NoGerms;
            return fresh.Length > 0 ? string.Format(PcSelectionText.Subtitle, fresh, germs) : germs;
        }

        private static int Percent(Rottable.Instance food) => Mathf.RoundToInt(food.RotConstitutionPercentage * 100f);

        /// <summary>The germs of all the pieces, by kind; empty without any.</summary>
        private static string Germs(List<KeyValuePair<GameObject, Rottable.Instance>> pieces)
        {
            return string.Join(", ", pieces.Select(piece => piece.Key.GetComponent<PrimaryElement>()).Where(element => element != null && element.DiseaseCount > 0).GroupBy(element => element.DiseaseIdx)
                .Select(group => string.Format(PcSelectionText.GermsOf, UiText.Plain(GameUtil.GetFormattedDiseaseName(group.Key)), group.Sum(element => element.DiseaseCount).ToString("N0"))));
        }

        /// <summary>What the game says of the piece that rots first.</summary>
        private static string FoodTip(GameObject target, Tag tag)
        {
            Rottable.Instance first = Pieces(target, tag).Select(piece => piece.Value).FirstOrDefault(food => food != null);
            return first != null ? first.GetToolTip() : string.Empty;
        }

        public static List<Tag> Stored(GameObject target)
        {
            return target.TryGetComponent(out Storage storage)
                ? storage.items.Where(item => item != null).Select(item => item.PrefabID()).Distinct().OrderByDescending(tag => storage.GetMassAvailable(tag)).Take(MaxStored).ToList()
                : new List<Tag>();
        }

        private static float Whole(float value, bool whole) => whole || value >= 100f ? Mathf.Round(value) : value;

        private static string Number(float value) => value.ToString(value >= 100f ? "N0" : "0.##", CultureInfo.CurrentCulture);

        private static string Plain(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        // ---- Sliders and thresholds ----

        private static bool DrawSlider(PcPage page, SideScreenContent screen, ISliderControl slider)
        {
            if (slider == null)
            {
                return false;
            }
            page.Section(screen.GetTitle());
            Slide(page, slider, 0, null);
            return true;
        }

        /// <summary>One of the game's sliders, the <paramref name="index"/>th of its building.</summary>
        public static void Slide(PcPage page, ISliderControl slider, int index, string name)
        {
            float min = slider.GetSliderMin(index);
            float max = slider.GetSliderMax(index);
            int decimals = slider.SliderDecimalPlaces(index);
            string format = decimals > 0 ? "0." + new string('#', decimals) : "0";
            page.Slider(name, () => slider.GetSliderValue(index), value => slider.SetSliderValue((float)Math.Round(Mathf.Clamp(value, min, max), decimals), index),
                value => (value - min) / (max - min), share => min + share * (max - min), value => value.ToString(format, CultureInfo.InvariantCulture),
                slider.SliderUnits, slider.GetSliderTooltip(index));
        }

        private static void DrawThreshold(PcPage page, IThresholdSwitch sensor)
        {
            page.Section(sensor.Title, () => PcSelectionText.Now + " " + sensor.Format(sensor.CurrentValue, true));
            page.Choice(new string[] { PcSelectionText.Above, PcSelectionText.Below }, () => sensor.ActivateAboveThreshold ? 0 : 1, i => sensor.ActivateAboveThreshold = i == 0);
            page.Space(4f);
            NonLinearSlider.Range[] ranges = sensor.GetRanges;
            page.Slider(sensor.ThresholdValueName, () => sensor.Threshold, value => sensor.Threshold = Mathf.Clamp(value, sensor.RangeMin, SensorLimits.Highest(sensor)),
                value => Share(ranges, sensor.RangeMin, sensor.RangeMax, value), share => sensor.ProcessedSliderValue(ValueAt(ranges, sensor.RangeMin, sensor.RangeMax, share)),
                value => NumberOf(sensor, value), UnitOf(sensor), null, sensor.ProcessedInputValue);
        }

        /// <summary>The radiation sensor writes its unit, and a separator between thousands, even when told not to:
        /// its field shows the plain number, which can be typed back.</summary>
        private static string NumberOf(IThresholdSwitch sensor, float value)
        {
            string text = sensor.Format(value, false);
            return PcPage.Digits(text).Length == text.Length ? text : Plain(value);
        }

        private static string UnitOf(IThresholdSwitch sensor)
        {
            string unit = sensor.ThresholdValueUnits();
            string text = sensor.Format(sensor.Threshold, true);
            return string.IsNullOrEmpty(unit) ? text.Substring(PcPage.Digits(text).Length).Trim() : unit;
        }

        /// <summary>The game gives a setting's useful range more of the slider: each range has a share of its width.</summary>
        public static float Share(NonLinearSlider.Range[] ranges, float min, float max, float value)
        {
            if (ranges == null || ranges.Length == 0)
            {
                return Mathf.Clamp01((value - min) / Mathf.Max(max - min, 0.0001f));
            }
            float from = 0f;
            float low = 0f;
            foreach (NonLinearSlider.Range range in ranges)
            {
                if (value <= range.peakValue)
                {
                    return (from + range.width * (value - low) / Mathf.Max(range.peakValue - low, 0.0001f)) / 100f;
                }
                from += range.width;
                low = range.peakValue;
            }
            return 1f;
        }

        public static float ValueAt(NonLinearSlider.Range[] ranges, float min, float max, float share)
        {
            if (ranges == null || ranges.Length == 0)
            {
                return Mathf.Lerp(min, max, share);
            }
            float at = share * 100f;
            float low = 0f;
            foreach (NonLinearSlider.Range range in ranges)
            {
                if (at <= range.width)
                {
                    return Mathf.Lerp(low, range.peakValue, at / Mathf.Max(range.width, 0.0001f));
                }
                at -= range.width;
                low = range.peakValue;
            }
            return max;
        }

        // ---- Buttons ----

        /// <summary>Inspect, on what has something to read: most Gravitas objects.</summary>
        public static void DrawLore(PcPage page, GameObject target, System.Action redraw)
        {
            LoreBearer lore = target.GetComponent<LoreBearer>();
            bool unread = lore.SidescreenButtonInteractable();
            // On the pod, which has more to offer, only while there is something to read.
            if (!unread && PcPod.Serves(target))
            {
                return;
            }
            page.Section(null);
            page.Button(lore.SidescreenButtonText, lore.SidescreenButtonTooltip, unread, () =>
            {
                lore.OnSidescreenButtonPressed();
                redraw();
            }, unread);
        }

        /// <summary>Whether all there is to set, besides Inspect, are the game's buttons (Analyze on a vent): they then stand on the first tab, not under Settings.</summary>
        public static bool OnlyButtons()
        {
            List<SideScreenContent> screens = Screens().Where(screen => !(screen is LoreBearerSideScreen)).ToList();
            return screens.Count > 0 && screens.All(screen => screen.GetType() == typeof(ButtonMenuSideScreen));
        }

        private static List<ISidescreenButtonControl> Buttons(GameObject target)
        {
            List<ISidescreenButtonControl> buttons = target.GetAllSMI<ISidescreenButtonControl>();
            buttons.AddRange(target.GetComponents<ISidescreenButtonControl>());
            // Done for good (a studied vent): nothing left to press.
            buttons.RemoveAll(button => !button.SidescreenEnabled() || button is Studyable { Studied: true });
            return buttons;
        }

        /// <summary>A number that changes when a button says something else.</summary>
        public static int ButtonShape(GameObject target)
        {
            int n = 0;
            foreach (ISidescreenButtonControl button in Buttons(target))
            {
                n = n * 31 + (button.SidescreenButtonText ?? string.Empty).GetHashCode() + (button.SidescreenButtonInteractable() ? 1 : 0);
            }
            return n;
        }

        /// <param name="main">In the accent, for the first tab.</param>
        public static void DrawButtons(PcPage page, GameObject target, System.Action redraw, bool main = false)
        {
            List<ISidescreenButtonControl> buttons = Buttons(target);
            if (buttons.Count == 0)
            {
                return;
            }
            string title = buttons.Select(button => button.SidescreenTitle).FirstOrDefault(text => text != null);
            if (title != null || !Screens().Exists(screen => screen is LoreBearerSideScreen))
            {
                page.Section(title);
            }
            foreach (ISidescreenButtonControl button in buttons)
            {
                page.Button(Calm(button.SidescreenButtonText), button.SidescreenButtonTooltip, button.SidescreenButtonInteractable(), () =>
                {
                    button.OnSidescreenButtonPressed();
                    redraw();
                }, main);
            }
        }

        /// <summary>A text all in capitals like our own buttons: "Analyze".</summary>
        public static string Calm(string text)
        {
            string plain = UiText.Plain(text);
            return plain.Length > 1 && !plain.Any(char.IsLower) ? plain.Substring(0, 1) + plain.Substring(1).ToLower(CultureInfo.CurrentCulture) : text;
        }

        // ---- Accepted materials ----

        private static void DrawFilter(PcPage page, GameObject target, System.Action redraw)
        {
            TreeFilterable filter = target.GetComponent<TreeFilterable>();
            Storage storage = filter.GetFilterStorage();
            List<Tag> categories = storage.storageFilters.Where(tag => DiscoveredResources.Instance.IsDiscovered(tag)).OrderBy(tag => TagManager.GetProperName(tag, true)).ToList();
            List<Tag> all = categories.SelectMany(tag => Members(filter, tag)).Distinct().ToList();
            page.Section(PcSelectionText.Accepts, () => string.Format(PcSelectionText.OfTotal, all.Count(tag => filter.AcceptedTags.Contains(tag)), all.Count));
            if (all.Count == 0)
            {
                page.Paragraph(filter.noDiscoveredTagsString, PcTheme.Current.T2);
                return;
            }
            DrawSearch(page, all.TrueForAll(tag => Assets.TryGetPrefab(tag)?.HasTag(GameTags.Creature) == true) ? PcSelectionText.FindCritter : PcSelectionText.FindMaterial, 0f, redraw);
            Action<IEnumerable<Tag>, bool> set = (tags, on) =>
            {
                HashSet<Tag> accepted = new HashSet<Tag>(filter.AcceptedTags);
                if (on)
                {
                    accepted.UnionWith(tags);
                }
                else
                {
                    accepted.ExceptWith(tags);
                }
                filter.UpdateFilters(accepted);
                page.Refresh();
            };
            PcTree tree = new PcTree(page);
            if (search.Length == 0)
            {
                // As in the game, "everything" leaves the special categories (suits, medicine...) alone.
                List<Tag> common = categories.Where(tag => !TUNING.STORAGEFILTERS.SPECIAL_STORAGE.Contains(tag)).SelectMany(tag => Members(filter, tag)).Distinct().ToList();
                tree.Leaf(PcSelectionText.Everything, null, () => StateOf(filter.AcceptedTags.Contains, common), () => set(common, StateOf(filter.AcceptedTags.Contains, common) != 1), null, false);
            }
            DrawCategories(page, tree, categories.Select(tag => new KeyValuePair<Tag, List<Tag>>(tag, Members(filter, tag))), tag => filter.AcceptedTags.Contains(tag), set, null, redraw);
            page.Space(6f);
            FoodStorage food = storage.GetComponent<FoodStorage>();
            if (storage.allowSettingOnlyFetchMarkedItems || food != null)
            {
                page.Section(null);
            }
            if (storage.allowSettingOnlyFetchMarkedItems)
            {
                page.Switch(PcSelectionText.SweepOnly, () => storage != null && storage.GetOnlyFetchMarkedItems(), storage.SetOnlyFetchMarkedItems);
            }
            if (food != null)
            {
                page.Switch(PcSelectionText.SpicedOnly, () => food != null && food.SpicedFoodOnly, on => food.SpicedFoodOnly = on);
            }
        }

        /// <summary>Items under the game's categories, each category and item with its box. Returns whether the search found any.</summary>
        /// <param name="set">Ticks or unticks the items; a whole category at once from its own box.</param>
        /// <param name="tip">What hovering an item says; null for nothing.</param>
        public static bool DrawCategories(PcPage page, PcTree tree, IEnumerable<KeyValuePair<Tag, List<Tag>>> categories, Func<Tag, bool> on, Action<IEnumerable<Tag>, bool> set, Func<Tag, string> tip, System.Action redraw)
        {
            bool searching = search.Length > 0, any = false;
            foreach (KeyValuePair<Tag, List<Tag>> pair in categories)
            {
                Tag category = pair.Key;
                List<Tag> members = pair.Value;
                List<Tag> shown = searching ? members.Where(tag => Matches(tag) || Matches(category)).ToList() : members;
                if (shown.Count == 0)
                {
                    continue;
                }
                any = true;
                bool open = searching || opened.Contains(category);
                tree.Branch(TagManager.GetProperName(category, true), () => StateOf(on, members), () => set(members, StateOf(on, members) != 1),
                    () => string.Format(PcSelectionText.OfTotal, members.Count(on), members.Count), open, () =>
                    {
                        if (!opened.Remove(category))
                        {
                            opened.Add(category);
                        }
                        redraw();
                    });
                if (!open)
                {
                    continue;
                }
                foreach (Tag tag in shown)
                {
                    Tag item = tag;
                    tree.Leaf(TagManager.GetProperName(item, true), Def.GetUISprite(item), () => on(item) ? 1 : 0, () => set(new[] { item }, !on(item)), () => Amount(item), true, tip: tip?.Invoke(item));
                }
            }
            return any;
        }

        /// <summary>Unfolds these categories the next time they are drawn.</summary>
        public static void Unfold(IEnumerable<Tag> categories) => opened.UnionWith(categories);

        private static List<Tag> Members(TreeFilterable filter, Tag category)
        {
            return DiscoveredResources.Instance.GetDiscoveredResourcesFromTag(category).Where(tag => !filter.ForbiddenTags.Contains(tag))
                .OrderBy(tag => TagManager.GetProperName(tag, true)).ToList();
        }

        private static bool Matches(Tag tag) => TagManager.GetProperName(tag, true).IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;

        /// <summary>0 none ticked, 1 all, 2 some.</summary>
        private static int StateOf(Func<Tag, bool> ticked, List<Tag> tags)
        {
            int on = 0;
            foreach (Tag tag in tags)
            {
                if (ticked(tag))
                {
                    on++;
                }
            }
            return on == 0 ? 0 : on == tags.Count ? 1 : 2;
        }

        public static string Amount(Tag tag)
        {
            float amount = ClusterManager.Instance.activeWorld.worldInventory.GetAmount(tag, false);
            return AllResourcesScreen.Instance != null && AllResourcesScreen.Instance.units.TryGetValue(tag, out GameUtil.MeasureUnit unit) && unit != GameUtil.MeasureUnit.mass
                ? GameUtil.GetFormattedUnits(amount) : GameUtil.GetFormattedMass(amount);
        }

        /// <summary>The card is drawn again: the search the player types in is taken out first and goes into the new card.</summary>
        public static void HoldSearch(RectTransform holder)
        {
            if (searchBox != null)
            {
                searchBox.SetParent(holder, false);
            }
        }

        public static void DropHeldSearch(RectTransform holder)
        {
            if (searchBox != null && searchBox.parent == holder)
            {
                UiKit.Destroy(searchBox);
                searchBox = null;
            }
        }

        /// <summary>The list with the search is closed.</summary>
        public static void ClearSearch()
        {
            search = string.Empty;
            UiKit.Destroy(searchBox);
            searchBox = null;
        }

        /// <summary>The search of a long list, <paramref name="left"/> from the page's side; returns what is typed.</summary>
        public static string DrawSearch(PcPage page, string placeholder, float left, System.Action redraw)
        {
            float w = page.Inner - left;
            if (searchBox != null)
            {
                searchBox.SetParent(page.Content, false);
                UiKit.Place(searchBox, PcPage.Side + left, page.Y, w, 36f);
                page.Space(42f);
                return search;
            }
            PcTheme t = PcTheme.Current;
            RectTransform box = searchBox = PcKit.Rect(page.Content, "Search", PcPage.Side + left, page.Y, w, 36f);
            UiKit.Image(box, t.FieldBack(0.32f), PcShapes.Fill(t.PillOf(18f), 0f), true);
            UiKit.Image(UiKit.Fill(box, "Edge"), t.EdgeOf(t.Line), PcShapes.Outline(t.PillOf(18f), 0f, 1f));
            PcKit.Icon(box, "Lens", PcGlyphs.Lens, 13f, 9f, 18f, 18f, t.T3);
            TMP_InputField field = PcPage.Field(box, search, placeholder, 30, 40f, w - 56f, 36f, TextAlignmentOptions.Left);
            field.onValueChanged.Listen(text =>
            {
                search = text.Trim();
                redraw();
            });
            PcKit.Clear(field);
            page.Space(42f);
            return search;
        }
    }
}
