using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Consumables: a menu. On the left who it is for (everyone, a place, a Duplicant who differs), each with what
    /// differs; on the right what they may eat, by quality. A click allows or forbids a food, a right click allows only
    /// it. Medicines have a line each, with when they are taken. What bionics use has its own tab.
    /// </summary>
    internal sealed class PcConsumablesWindow : PcWindow
    {
        private const float RailWidth = 318f;
        private const float ScopeRow = 60f;
        private const float ChipHeight = 44f;
        private const int MaxIcons = 5;
        private const int FewAllowed = 6;
        private const float KcalPerCycle = 1000f;

        private const float MedicineRow = 60f;

        private static readonly string[] NumberSpot = { "{0}" };

        private const int FoodTab = 0;
        private const int MedicineTab = 1;
        private const int BionicTab = 2;

        private int tab;
        private PcFoodScope scope;
        private List<PcPlace> places = new List<PcPlace>();
        private List<IConsumableUIItem> items = new List<IConsumableUIItem>();

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.consumablesScreen : null;

        protected override string Title => PcScreensText.Consumables;

        protected override float Width => PcLayout.Tight ? 1240f : 1330f;

        protected override float MaxHeight => 770f;

        protected override void Opened()
        {
            tab = FoodTab;
            scope = default(PcFoodScope);
        }

        protected override bool Back()
        {
            bool inside = !scope.IsEveryone;
            scope = default(PcFoodScope);
            return inside;
        }

        protected override Func<System.Action> Before()
        {
            System.Action back = PcFood.Snapshot(places);
            return () => back;
        }

        protected override int State()
        {
            Load();
            int n = PcFood.NewFoods ? 1 : 0;
            foreach (IConsumableUIItem item in items)
            {
                n = n * 31 + Mathf.RoundToInt(PcFood.Amount(item, scope));
                foreach (PcPlace place in places)
                {
                    foreach (MinionIdentity who in place.Crew)
                    {
                        PcFoodScope of = new PcFoodScope { Place = place, Who = who };
                        n = n * 31 + (PcFood.May(of, item.ConsumableId) ? 1 : 0);
                        n = tab == MedicineTab ? n * 31 + PcFood.Rads(of) : n;
                    }
                }
            }
            foreach (PcPlace place in places)
            {
                n = (n * 31 + place.World) * 31 + place.Crew.Count;
            }
            return n;
        }

        private void Load()
        {
            places = PcPlaces.List(world => PcFoodRules.Instance != null && PcFoodRules.Instance.Places.ContainsKey(world));
            PcFood.Read(places);
            if (scope.Who != null)
            {
                MinionIdentity who = scope.Who;
                scope = new PcFoodScope { Who = who, Place = places.Find(place => place.Crew.Contains(who)) };
            }
            else if (scope.Place != null)
            {
                int world = scope.Place.World;
                scope = new PcFoodScope { Place = places.Find(place => place.World == world) };
            }
            if (scope.Place == null)
            {
                scope = default(PcFoodScope);
            }
            if (tab == BionicTab && !PcFood.AnyBionic())
            {
                tab = FoodTab;
            }
            items = PcFood.Items(tab).Where(PcFood.Shown).ToList();
        }

        private void Set(System.Action change)
        {
            PcFood.Keep();
            Change(change);
        }

        private void Set(IEnumerable<IConsumableUIItem> which, Func<string, bool> may)
        {
            List<string> ids = which.Where(item => PcFood.Can(scope, item)).Select(item => item.ConsumableId).ToList();
            Set(() => PcFood.Set(scope, ids, may, places));
        }

        private void Reset(PcFoodScope of) => Set(() => PcFood.Reset(of, items.Select(item => item.ConsumableId), places));

        private List<IConsumableUIItem> Differences(PcFoodScope of) => items.Where(item => PcFood.Can(of, item) && PcFood.Differs(of, item.ConsumableId)).ToList();

        // ---- Drawing ----

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            Load();
            List<string> tabs = new List<string> { PcScreensText.Food, PcScreensText.Medicine };
            if (PcFood.AnyBionic())
            {
                tabs.Add(PcScreensText.Bionics);
            }
            Segments(head, left, tabs, tab, picked => Show(() => tab = picked));
            if (tab == FoodTab)
            {
                HeadSwitch(head, right, PcScreensText.NewFoods, PcFood.NewFoods, () => Set(() => PcFood.SetNewFoods(!PcFood.NewFoods)), PcScreensText.NewFoodsTip);
            }
        }

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            DrawRail(body, h);
            PcKit.Rule(body, "Rule", RailWidth - 1f, 0f, 1f, h);
            DrawPage(body, RailWidth + 22f, w - RailWidth - 22f, h);
        }

        private void DrawRail(RectTransform body, float h)
        {
            UiScroll scroll = Scroll(body, "Rail", 0f, 0f, RailWidth - RailGap, h);
            float w = RailWidth - RailGap - UiScroll.BarWidth - 2f;
            RectTransform content = scroll.Content;
            DrawScope(content, default(PcFoodScope), PcGlyphs.People, PcScreensText.Everyone, 0f, w);
            float y = ScopeRow + 4f;
            if (places.Count > 1)
            {
                Caption(content, PcScreensText.Asteroids, 0f, y + 14f, w);
                y += 41f;
                foreach (PcPlace place in places)
                {
                    DrawScope(content, new PcFoodScope { Place = place }, place.Icon, place.Name, y, w);
                    y += ScopeRow + 4f;
                }
            }
            Caption(content, PcScreensText.Duplicants, 0f, y + 18f, w - 40f);
            RectTransform plus = PcKit.Rect(content, "Add", w - 36f, y + 10f, 36f, 32f);
            PcButton add = Clickable(plus, T.Button, T.ButtonOver, 9f, null);
            PcKit.Icon(plus, "Icon", UiGlyphs.Plus, 10f, 8f, 16f, 16f, PcTheme.Of(PcSurface.Button).T1);
            PcKit.Tip(plus.gameObject, PcScreensText.AddDuplicant);
            PopupButton(add, "duplicants");
            y += 49f;
            foreach (PcPlace place in places)
            {
                foreach (MinionIdentity who in place.Crew)
                {
                    PcFoodScope of = new PcFoodScope { Place = place, Who = who };
                    if (of.Is(scope) || Differences(of).Count > 0)
                    {
                        DrawScope(content, of, PcPlaces.Face(who), who.GetProperName(), y, w);
                        y += ScopeRow + 4f;
                    }
                }
            }
            scroll.ContentHeight = y;
            Restore("Rail");
        }

        private void DrawScope(Transform parent, PcFoodScope of, Sprite icon, string name, float y, float w)
        {
            RectTransform row = PcKit.Rect(parent, "For " + name, 0f, y, w, ScopeRow);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 11f, () => Show(() => scope = of));
            if (of.Is(scope))
            {
                Chosen(row, button, 11f);
            }
            PcKit.Icon(row, "Icon", icon, 10f, 10f, 40f, 40f, of.IsEveryone ? T.T1 : (Color?)null);
            List<IConsumableUIItem> own = of.IsEveryone ? new List<IConsumableUIItem>() : Differences(of);
            float nameW = w - 63f - (own.Count > 0 ? 46f : 10f);
            float nameH = own.Count > 0 ? 28f : ScopeRow;
            float size = of.IsEveryone ? 20f : 17.5f;
            if (of.Place != null && of.Who == null)
            {
                nameW -= 34f;
                PcKit.Label(row, "Count", of.Place.Crew.Count.ToString(), 63f + nameW, own.Count > 0 ? 4f : 0f, 30f, nameH, 15f, T.T3, true, false, TextAlignmentOptions.Right);
            }
            LocText label = PcKit.Label(row, "Name", string.Empty, 63f, own.Count > 0 ? 4f : 0f, nameW, nameH, size, own.Count > 0 ? T.T0 : T.T1, true);
            PcKit.SetLines(label, name);
            if (own.Count == 0)
            {
                return;
            }
            DrawDifferences(row, of, own, 63f, 32f);
            RectTransform back = PcKit.Rect(row, "PutBack", w - 40f, 14f, 32f, 32f);
            Clickable(back, Color.clear, PcTheme.A(T.Ink, 0.14f), 8f, () => Reset(of));
            PcKit.Icon(back, "Icon", PcGlyphs.PutBack, 7f, 7f, 18f, 18f, T.T2);
            PcKit.Tip(back.gameObject, SameAsParent(of));
        }

        private static string SameAsParent(PcFoodScope of)
        {
            PcFoodScope parent = PcFood.Parent(of);
            return parent.IsEveryone ? (string)PcScreensText.SameAsEveryone : string.Format(PcScreensText.SameAs, parent.Place.Name);
        }

        /// <summary>What differs, as pictures: forbidden struck out, allowed with a plus; or the few allowed when most is forbidden.</summary>
        private void DrawDifferences(RectTransform row, PcFoodScope of, List<IConsumableUIItem> own, float x, float y)
        {
            List<IConsumableUIItem> allowed = items.Where(item => PcFood.Can(of, item) && PcFood.May(of, item.ConsumableId)).ToList();
            bool only = allowed.Count <= FewAllowed && own.Count > allowed.Count;
            if (only)
            {
                string text = allowed.Count > 0 ? PcScreensText.Only : PcScreensText.Nothing;
                float textW = UiText.Width(text, UiText.Body(14, T.T2, true)) + 4f;
                PcKit.Label(row, "Only", text, x, y, textW, 24f, 14f, T.T2, true);
                x += textW + 4f;
                own = allowed;
            }
            int shown = own.Count > MaxIcons ? MaxIcons - 1 : own.Count;
            foreach (IConsumableUIItem item in own.Take(shown))
            {
                bool may = PcFood.May(of, item.ConsumableId);
                if (may && !only && !PcFood.May(PcFood.Parent(of), item.ConsumableId))
                {
                    PcKit.Icon(row, "Plus", UiGlyphs.Plus, x, y + 7f, 10f, 10f, T.Good);
                    x += 11f;
                }
                Picture(row, item, x, y, 24f, 1f, false);
                if (!may)
                {
                    Slash(row, x, y, 24f);
                }
                x += 27f;
                if (may && item.ConsumableId == BasicRadPillConfig.ID && RadPills.On)
                {
                    string text = PcFood.Rads(of) > 0 ? string.Format(PcScreensText.FromRads, PcFood.Rads(of)) : PcScreensText.EveryCycle;
                    float textW = UiText.Width(text, UiText.Body(14, T.T2, true)) + 4f;
                    PcKit.Label(row, "Rads", text, x + 2f, y, textW, 24f, 14f, T.T2, true);
                    x += textW + 6f;
                }
            }
            if (own.Count > shown)
            {
                PcKit.Label(row, "More", string.Format(PcScreensText.More, own.Count - shown), x, y, 40f, 24f, 14f, T.T2, true);
            }
        }

        private static void Picture(Transform parent, IConsumableUIItem item, float x, float y, float size, float alpha, bool grey)
        {
            GameObject prefab = Assets.TryGetPrefab(item.ConsumableId.ToTag());
            Tuple<Sprite, Color> sprite = prefab != null ? Def.GetUISprite(prefab) : new Tuple<Sprite, Color>(Assets.GetSprite(item.OverrideSpriteName()), Color.white);
            UnityEngine.UI.Image image = PcKit.Icon(parent, "Picture", sprite.first, x, y, size, size, PcTheme.A(sprite.second, alpha));
            if (grey)
            {
                image.material = Assets.UIPrefabs.TableScreenWidgets.DesaturatedUIMaterial;
            }
        }

        private void DrawPage(RectTransform body, float x, float w, float h)
        {
            RectTransform head = PcKit.Rect(body, "PageHead", x, 0f, w, 40f);
            float right = w;
            if (tab != MedicineTab)
            {
                right -= TextButton(head, PcScreensText.None, null, right, 2f, true, () => Set(items, item => false), out _) + 10f;
                right -= TextButton(head, PcScreensText.All, null, right, 2f, true, () => Set(items, item => true), out _) + 10f;
            }
            if (!scope.IsEveryone && Differences(scope).Count > 0)
            {
                PcFoodScope of = scope;
                right -= TextButton(head, SameAsParent(of), PcGlyphs.PutBack, right, 2f, true, () => Reset(of), out _) + 10f;
            }
            PageHead(head, scope.IsEveryone ? null : scope.Who != null ? PcPlaces.Face(scope.Who) : scope.Place.Icon, Heading(), right);

            UiScroll scroll = Scroll(body, "Items", x, 56f, w, h - 56f);
            float inner = w - UiScroll.BarWidth - 4f;
            float y = 0f;
            if (tab == MedicineTab)
            {
                scroll.ContentHeight = DrawMedicines(scroll.Content, inner);
                Restore("Items");
                return;
            }
            foreach (IGrouping<int, IConsumableUIItem> group in items.Where(item => PcFood.Can(scope, item)).GroupBy(item => tab == FoodTab ? item.MajorOrder : 0)
                .OrderByDescending(group => group.Key))
            {
                float left = 0f;
                if (tab == FoodTab)
                {
                    DrawQuality(scroll.Content, group.Key, group.ToList(), y);
                    left = 56f;
                }
                y = DrawChips(scroll.Content, group, left, y, inner) + 12f;
            }
            scroll.ContentHeight = y;
            Restore("Items");
        }

        // ---- Medicines ----

        private static MedicineInfo Medicine(IConsumableUIItem item) => ((MedicinalPillWorkable)item).pill.info;

        /// <summary>What is taken whenever its effect is over, then what is taken against a sickness; returns where the last line ends.</summary>
        private float DrawMedicines(Transform parent, float w)
        {
            float y = 0f;
            foreach (IGrouping<bool, IConsumableUIItem> group in items.Where(item => PcFood.Can(scope, item))
                .GroupBy(item => Medicine(item).medicineType == MedicineInfo.MedicineType.Booster).OrderByDescending(group => group.Key))
            {
                Caption(parent, group.Key ? PcScreensText.Supplements : PcScreensText.Cures, 0f, y, w);
                y += 27f;
                foreach (IConsumableUIItem item in group.OrderByDescending(item => item.ConsumableId == BasicRadPillConfig.ID))
                {
                    DrawMedicine(PcKit.Rect(parent, item.ConsumableId, 0f, y, w, MedicineRow), item, group.Key, w);
                    y += MedicineRow + 7f;
                }
                y += 15f;
            }
            return y;
        }

        private void DrawMedicine(RectTransform row, IConsumableUIItem item, bool supplement, float w)
        {
            string id = item.ConsumableId;
            bool may = PcFood.May(scope, id);
            bool radPill = id == BasicRadPillConfig.ID;
            int from = radPill ? PcFood.Rads(scope) : 0;
            UiKit.Image(row, PcTheme.A(T.Ink, 0.055f), PcShapes.Fill(12f, 0f));
            if (PcFood.Differs(scope, id))
            {
                UiKit.Image(UiKit.Fill(row, "Edge"), T.Acc, PcShapes.Outline(12f, 0f, 2f));
            }
            float amount = PcFood.Amount(item, scope);
            Picture(row, item, 12f, 9f, 42f, may ? amount > 0f ? 1f : 0.5f : 0.4f, !may);
            string name = UiText.Plain(item.ConsumableName);
            float nameW = UiText.Width(name, UiText.Body(17, T.T0, true)) + 6f;
            PcKit.Label(row, "Name", name, 67f, 0f, nameW, MedicineRow, 17f, may ? T.T0 : T.T3, true).overflowMode = TextOverflowModes.Overflow;
            PcKit.Label(row, "Stock", Stock(amount), 67f + nameW + 5f, 0f, 60f, MedicineRow, 15f, T.T3);

            List<string> choices = new List<string> { PcScreensText.Never, supplement ? PcScreensText.EveryCycle : PcScreensText.WhenSick };
            if (radPill && RadPills.On)
            {
                choices.Add(PcScreensText.WhenNeeded);
            }
            int on = !may ? 0 : from > 0 ? 2 : 1;
            float choicesW = choices.Sum(choice => UiText.Width(choice, UiText.Body(16, T.T0, true)) + 28f) + 4f;
            float x = w - choicesW - 11f;
            SegmentsAt(row, x, 11f, choices, on, picked => Choose(item, picked));
            if (on == 2)
            {
                DrawRads(row, from, x - 14f);
            }
        }

        private void Choose(IConsumableUIItem item, int picked)
        {
            if (picked > 0 && item.ConsumableId == BasicRadPillConfig.ID && RadPills.On)
            {
                SetRads(picked == 1 ? 0 : RadPills.Usual);
            }
            else
            {
                Set(new[] { item }, any => picked > 0);
            }
        }

        private void SetRads(int from)
        {
            PcFoodScope of = scope;
            Set(() => PcFood.SetRads(of, from, places));
        }

        /// <summary>"from − 50 + rads", ending at <paramref name="right"/>; the words around the number come from one text.</summary>
        private void DrawRads(RectTransform row, int from, float right)
        {
            string[] words = ((string)PcScreensText.FromRads).Split(NumberSpot, StringSplitOptions.None);
            string after = words.Length > 1 ? words[1].Trim() : string.Empty;
            float afterW = UiText.Width(after, UiText.Body(15, T.T2, true)) + 4f;
            float x = right - afterW;
            PcKit.Label(row, "After", after, x, 0f, afterW, MedicineRow, 15f, T.T2, true);
            float numberW = Mathf.Max(40f, UiText.Width(from.ToString(), UiText.Body(17, T.T0, true)) + 12f);
            x -= 32f + 8f;
            RadButton(row, "More rads", UiGlyphs.Plus, x, from + RadPills.Step, from < RadPills.Sickness);
            x -= numberW;
            RectTransform number = PcKit.Rect(row, "Rads", x, 0f, numberW, MedicineRow);
            PcKit.Label(number, "Text", from.ToString(), 0f, 0f, numberW, MedicineRow, 17f, T.T0, true, false, TextAlignmentOptions.Center);
            PcKit.Tip(number.gameObject, string.Format(PcScreensText.FromRadsTip, RadPills.Sickness));
            x -= 32f;
            RadButton(row, "Fewer rads", UiGlyphs.Minus, x, from - RadPills.Step, from > RadPills.Step);
            string before = words[0].Trim();
            float beforeW = UiText.Width(before, UiText.Body(15, T.T2, true)) + 4f;
            PcKit.Label(row, "Before", before, x - 8f - beforeW, 0f, beforeW, MedicineRow, 15f, T.T2, true);
        }

        private void RadButton(RectTransform row, string name, Sprite icon, float x, int from, bool can)
        {
            PcButton button = PcKit.Button(row, name, x, 14f, 32f, 32f, icon, 15f, null, null, can ? () => SetRads(from) : (System.Action)null);
            button.IconTint = T.T1;
            button.RestColour = PcTheme.A(T.Ink, can ? 0.08f : 0.03f);
            button.HoverColour = PcTheme.A(T.Ink, can ? 0.18f : 0.03f);
            button.Dim = !can;
            button.Refresh();
        }

        private string Heading()
        {
            string everyone = tab == FoodTab ? PcScreensText.EveryoneEats : tab == MedicineTab ? PcScreensText.EveryoneTakes : PcScreensText.EveryoneUses;
            string one = tab == FoodTab ? PcScreensText.NameEats : tab == MedicineTab ? PcScreensText.NameTakes : PcScreensText.NameUses;
            return scope.IsEveryone ? everyone : string.Format(one, scope.Who != null ? scope.Who.GetProperName() : scope.Place.Name);
        }

        private void DrawQuality(Transform parent, int quality, List<IConsumableUIItem> foods, float y)
        {
            string text = (quality > 0 ? "+" : quality < 0 ? "−" : string.Empty) + Mathf.Abs(quality);
            RectTransform rt = PcKit.Rect(parent, "Quality", 0f, y, 44f, ChipHeight);
            bool allow = !foods.Any(food => PcFood.May(scope, food.ConsumableId));
            Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.1f), 9f, () => Set(foods, item => allow));
            PcKit.Label(rt, "Text", text, 0f, 0f, 44f, ChipHeight, 18f, quality > 2 ? T.Good : quality < 0 ? T.Bad : T.T2, true, false, TextAlignmentOptions.Center);
            PcKit.Tip(rt.gameObject, string.Format(PcScreensText.Quality, text));
        }

        /// <summary>Lays the items out in lines; returns where the last line ends.</summary>
        private float DrawChips(Transform parent, IEnumerable<IConsumableUIItem> group, float left, float y, float w)
        {
            float x = left;
            foreach (IConsumableUIItem item in group)
            {
                float amount = PcFood.Amount(item, scope);
                string name = UiText.Plain(item.ConsumableName);
                string stock = Stock(amount);
                float nameW = UiText.Width(name, UiText.Body(16, T.T0, true)) + 2f;
                float stockW = UiText.Width(stock, UiText.Body(14, T.T3)) + 3f;
                float chipW = 51f + nameW + 9f + stockW + 13f;
                if (x > left && x + chipW > w)
                {
                    x = left;
                    y += ChipHeight + 8f;
                }
                DrawChip(PcKit.Rect(parent, item.ConsumableId, x, y, chipW, ChipHeight), item, name, nameW, stock, stockW, amount);
                x += chipW + 8f;
            }
            return y + ChipHeight;
        }

        private void DrawChip(RectTransform rt, IConsumableUIItem item, string name, float nameW, string stock, float stockW, float amount)
        {
            string id = item.ConsumableId;
            bool may = PcFood.May(scope, id);
            Clickable(rt, may ? PcTheme.A(T.Ink, 0.075f) : Color.clear, PcTheme.A(T.Ink, 0.15f), 10f, () => Set(new[] { item }, any => !may),
                () => Set(items, any => any == id));
            bool own = PcFood.Differs(scope, id);
            if (own || !may)
            {
                UiKit.Image(UiKit.Fill(rt, "Edge"), own ? T.Acc : T.Line, PcShapes.Outline(10f, 0f, own ? 2f : 1f));
            }
            Picture(rt, item, 8f, 5f, 34f, may ? amount > 0f ? 1f : 0.5f : 0.4f, !may);
            LocText label = PcKit.Label(rt, "Name", name, 51f, 0f, nameW + 4f, ChipHeight, 16f, may ? amount > 0f ? T.T0 : T.T2 : T.T3, true);
            label.overflowMode = TextOverflowModes.Overflow;
            if (!may)
            {
                label.fontStyle |= FontStyles.Strikethrough;
            }
            PcKit.Label(rt, "Stock", stock, 51f + nameW + 9f, 0f, stockW + 4f, ChipHeight, 14f, may && Low(amount) ? T.Att : T.T3).overflowMode = TextOverflowModes.Overflow;
            PcKit.Tip(rt.gameObject, PcScreensText.RightClickOnly);
        }

        /// <summary>Less food than those who eat it need for one cycle.</summary>
        private bool Low(float amount)
        {
            int eaters = scope.Who != null ? 1 : scope.Place != null ? scope.Place.Crew.Count : places.Sum(place => place.Crew.Count);
            return tab == FoodTab && amount > 0f && amount < eaters * KcalPerCycle;
        }

        private static string Stock(float amount)
        {
            return amount >= 1000f ? Mathf.FloorToInt(amount / 1000f) + "k" : amount > 0f && amount < 1f ? "<1" : Mathf.FloorToInt(amount).ToString();
        }

        // ---- Pop-up ----

        protected override Vector2 DrawPopup(string key, RectTransform panel)
        {
            const int columns = 3;
            const float cellW = 190f;
            List<PcFoodScope> all = places.SelectMany(place => place.Crew.Select(who => new PcFoodScope { Place = place, Who = who }))
                .OrderBy(of => of.Who.GetProperName(), StringComparer.CurrentCulture).ToList();
            float listH = Mathf.Ceil(all.Count / (float)columns) * 42f;
            float viewH = Mathf.Min(listH, 420f);
            float w = 18f + columns * cellW + (listH > viewH ? UiScroll.BarWidth + 4f : 0f);
            UiScroll scroll = Scroll(panel, "Duplicants", 9f, 9f, w - 18f, viewH);
            for (int i = 0; i < all.Count; i++)
            {
                PcFoodScope of = all[i];
                RectTransform cell = PcKit.Rect(scroll.Content, "Pick " + of.Who.GetProperName(), (i % columns) * cellW, (i / columns) * 42f, cellW, 42f);
                Clickable(cell, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () => Show(() => scope = of));
                PcKit.Icon(cell, "Face", PcPlaces.Face(of.Who), 8f, 4f, 34f, 34f);
                PcKit.SetLines(PcKit.Label(cell, "Name", string.Empty, 50f, 0f, cellW - 58f, 42f, 16f, T.T1, true), of.Who.GetProperName());
            }
            scroll.ContentHeight = listH;
            Restore("Duplicants");
            return new Vector2(w, viewH + 18f);
        }

        public override void Forget()
        {
            base.Forget();
            places.Clear();
            items.Clear();
            scope = default(PcFoodScope);
        }
    }
}
