using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What is inside a building: one line of pictures with amounts under its name, on every tab. What the building cannot use is red, with its name.</summary>
    internal static class PcInside
    {
        private const float Left = 14f, Height = 36f, Gap = 6f, Icon = 26f, IconX = 6f, TextX = 39f, TextSize = 15.5f;
        private const int MaxLines = 2;

        /// <summary>All of one kind inside.</summary>
        public sealed class Item
        {
            public Tag Tag;
            public string Name;
            public float Amount;
            public float Mass;
            public float Heat;
            public byte Germ = byte.MaxValue;
            public int Germs;
            public bool Unwanted;

            public float Temperature => Mass > 0f ? Heat / Mass : 0f;

            public string AmountText => UiText.Plain(GameUtil.GetFormattedByTag(Tag, Amount)).Replace(' ', '\u00A0');

            public string Tip
            {
                get
                {
                    string text = Name + "\n" + AmountText + "\n" + GameUtil.GetFormattedTemperature(Temperature);
                    return Germs > 0 ? text + "\n" + UiText.Plain(GameUtil.GetFormattedDisease(Germ, Germs)) : text;
                }
            }
        }

        private static PcTheme T => PcTheme.Current;

        /// <summary>Not for a storage with a limit to set: its Settings list what it holds.</summary>
        public static bool Serves(GameObject target) => target.TryGetComponent(out BuildingComplete _) && !PcSettings.Screens().Any(screen => screen is CapacityControlSideScreen);

        /// <summary>What is inside, what the building cannot use first.</summary>
        public static List<Item> Items(GameObject target)
        {
            List<Item> items = new List<Item>();
            foreach (IStorage storage in target.GetComponentsInChildren<IStorage>())
            {
                if (!storage.ShouldShowInUI())
                {
                    continue;
                }
                foreach (GameObject thing in storage.GetItems())
                {
                    if (thing == null || !thing.TryGetComponent(out PrimaryElement element) || element.Mass <= 0f)
                    {
                        continue;
                    }
                    Tag tag = thing.PrefabID();
                    Item item = items.Find(one => one.Tag == tag);
                    if (item == null)
                    {
                        item = new Item { Tag = tag, Name = UiText.Plain(thing.GetProperName()) };
                        items.Add(item);
                    }
                    item.Amount += thing.TryGetComponent(out Pickupable pickupable) ? pickupable.TotalAmount : element.Mass;
                    item.Mass += element.Mass;
                    item.Heat += element.Mass * element.Temperature;
                    if (element.DiseaseCount > 0)
                    {
                        item.Germ = element.DiseaseIdx;
                        item.Germs += element.DiseaseCount;
                    }
                    item.Unwanted |= Unwanted(target, storage, thing, element.Element);
                }
            }
            return items.OrderBy(item => item.Unwanted ? 0 : 1).ToList();
        }

        /// <summary>
        /// Whether it came in by a pipe and the building can do nothing with it: none of its conversions and recipes takes or
        /// makes it. False when that cannot be told.
        /// </summary>
        private static bool Unwanted(GameObject target, IStorage storage, GameObject thing, Element element)
        {
            ConduitConsumer pipe = null;
            foreach (ConduitConsumer one in target.GetComponents<ConduitConsumer>())
            {
                if (ReferenceEquals(one.storage, storage) && (one.conduitType == ConduitType.Gas ? element.IsGas : element.IsLiquid))
                {
                    pipe = one;
                }
            }
            if (pipe == null || pipe.capacityTag == GameTags.Any || !thing.TryGetComponent(out KPrefabID id))
            {
                return false;
            }
            if (target.TryGetComponent(out ComplexFabricator fabricator))
            {
                return !(fabricator is LiquidCooledRefinery cooled && id.HasTag(cooled.coolantTag)) && !(fabricator.keepAdditionalTag.IsValid && id.HasTag(fabricator.keepAdditionalTag))
                    && !fabricator.GetRecipes().Any(recipe => recipe.ingredients.Any(part => part.possibleMaterials != null ? part.possibleMaterials.Any(id.HasTag) : id.HasTag(part.material))
                        || recipe.results.Any(part => id.HasTag(part.material)));
            }
            ElementConverter[] converters = target.GetComponents<ElementConverter>();
            foreach (ElementConverter converter in converters)
            {
                if (converter.consumedElements != null && converter.consumedElements.Any(part => id.HasTag(part.Tag))
                    || converter.outputElements != null && converter.outputElements.Any(part => part.elementHash == element.id))
                {
                    return false;
                }
            }
            if (converters.Any(converter => converter.consumedElements != null && converter.consumedElements.Length > 0))
            {
                return true;
            }
            bool waste = target.TryGetComponent(out EnergyGenerator generator) && generator.formula.outputs != null && generator.formula.outputs.Any(part => part.element == element.id)
                || target.TryGetComponent(out FlushToilet _) || target.TryGetComponent(out HandSanitizer washer) && washer.outputElement == element.id;
            return !waste && !id.HasTag(pipe.capacityTag);
        }

        /// <summary>A number that changes when the card must be drawn again: other things inside, not other amounts.</summary>
        public static int Shape(GameObject target)
        {
            int n = 0;
            if (Serves(target))
            {
                foreach (Item item in Items(target))
                {
                    n += item.Tag.GetHash() * (item.Unwanted ? 7 : 3);
                }
            }
            return n;
        }

        /// <summary>Draws the line, on two when it is long; what has no room there is counted at the end.</summary>
        public static void Draw(RectTransform card, PcPage head, GameObject target, float width, System.Action redraw)
        {
            List<Item> items = Items(target);
            if (items.Count == 0)
            {
                return;
            }
            TextStyleSetting style = UiText.Body(16, T.T0, true);
            float right = width - Left, x = Left, y = head.Y;
            int line = 1, drawn = 0;
            foreach (Item item in items)
            {
                string text = Text(item);
                float w = TextX + Mathf.Ceil(UiText.Width(text, style)) + 12f;
                bool last = drawn == items.Count - 1;
                float needed = w + (last || line < MaxLines ? 0f : 56f);
                if (x > Left && x + needed > right)
                {
                    if (line == MaxLines)
                    {
                        break;
                    }
                    line++;
                    x = Left;
                    y += Height + Gap;
                }
                w = Mathf.Min(w, right - x);
                DrawItem(card, head, target, item, text, x, y, w, redraw);
                x += w + Gap;
                drawn++;
            }
            if (drawn < items.Count)
            {
                RectTransform more = PcKit.Rect(card, "Inside more", x, y, 50f, Height);
                UiKit.Image(more, PcTheme.A(T.Ink, 0.055f), PcShapes.Fill(Mathf.Min(8f, T.RadiusS), 0f), true);
                PcKit.Label(more, "Text", "+" + (items.Count - drawn), 0f, 0f, 50f, Height, TextSize, T.T1, true, false, TextAlignmentOptions.Center);
                PcKit.Tip(more.gameObject, string.Join("\n", items.Skip(drawn).Select(item => item.Name + " " + item.AmountText)));
            }
            head.Space(y + Height + 12f - head.Y);
        }

        private static string Text(Item item) => item.Unwanted ? string.Format(PcSelectionText.NotUsedHere, item.Name, item.AmountText) : item.AmountText;

        private static void DrawItem(RectTransform card, PcPage head, GameObject target, Item item, string text, float x, float y, float w, System.Action redraw)
        {
            RectTransform chip = PcKit.Rect(card, "Inside " + item.Tag.Name, x, y, w, Height);
            UiKit.Image(chip, item.Unwanted ? PcTheme.A(T.Danger, 0.2f) : PcTheme.A(T.Ink, 0.055f), PcShapes.Fill(Mathf.Min(8f, T.RadiusS), 0f), true);
            if (item.Unwanted)
            {
                PcKit.Plate(chip, "Edge", 0f, 0f, 3f, Height, T.Danger);
            }
            Tuple<Sprite, Color> picture = Def.GetUISprite(item.Tag);
            PcKit.Icon(chip, "Icon", picture?.first, IconX, (Height - Icon) / 2f, Icon, Icon, picture?.second);
            LocText label = PcKit.Label(chip, "Text", text, TextX, 0f, w - TextX - 4f, Height, TextSize, T.T0, true);
            Tag tag = item.Tag;
            string tip = item.Tip, shown = text;
            chip.gameObject.AddOrGet<ToolTip>().OnToolTip = () => tip;
            head.Every(() =>
            {
                Item now = target == null ? null : Items(target).Find(one => one.Tag == tag);
                if (now == null)
                {
                    return;
                }
                tip = now.Tip;
                string next = Text(now);
                if (next == shown)
                {
                    return;
                }
                bool longer = next.Length > shown.Length;
                shown = next;
                UiKit.SetText(label, next);
                if (longer && PcKit.Width(label, next) > w - TextX - 4f)
                {
                    redraw();
                }
            });
        }
    }
}
