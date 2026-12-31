using System;
using System.Collections.Generic;
using System.Linq;
using Klei.AI;
using OniKit.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Shows what the game's own details panels say (Status, Properties, Bio...) in the card's look: the game fills its
    /// panels, out of sight, and each line is written again here. What the game or another mod adds to them shows too.
    /// </summary>
    internal static class PcGamePanel
    {
        public const string Info = "SIMPLEINFO";
        public const string Person = "PERSONALITY";
        public const string Chores = "BUILDINGCHORES";
        public const string Properties = "DETAILS";

        /// <summary>The coloured icons fill about half of their picture.</summary>
        private const float ColourIconSize = 42f;

        private static readonly Dictionary<string, Sprite> whites = new Dictionary<string, Sprite>();
        private static readonly List<string> kept = new List<string>();
        private static readonly string[] own = { Info, Person, Chores, Properties };
        private static readonly List<string> added = new List<string>();

        private static DetailTabHeader Header => DetailsScreen.Instance.tabHeader;

        public static bool Valid(string id, GameObject target) => Header.tabPanels.TryGetValue(id, out TargetPanel panel) && panel.IsValidForTarget(target);

        /// <summary>The tabs another feature or mod adds to the game's panel (Dupe Life's Life), in its order.</summary>
        public static List<string> Added
        {
            get
            {
                if (added.Count != Header.tabPanels.Count - own.Length || added.Any(id => !Header.tabPanels.ContainsKey(id)))
                {
                    added.Clear();
                    added.AddRange(Header.tabPanels.Keys.Where(id => !own.Contains(id)));
                }
                return added;
            }
        }

        public static string TabName(string id)
        {
            LocText label = Header.tabs[id].GetComponentInChildren<LocText>(true);
            return label != null ? UiText.Plain(label.text).Trim() : id;
        }

        public static Sprite TabIcon(string id) => PcMirror.SpriteOf(Header.tabs[id].transform);

        public static ToolTip TabTip(string id) => Header.tabs[id].GetComponent<ToolTip>();

        /// <summary>How wide the game lays its panels out.</summary>
        public static float Width => ((RectTransform)Header.panelContainer.transform).rect.width;

        /// <summary>Keeps these panels filled for the target; the game fills only the one of its open tab.</summary>
        public static void Keep(GameObject target, params string[] ids)
        {
            foreach (string id in kept)
            {
                if (!ids.Contains(id) && id != Header.selectedTabID)
                {
                    Set(id, null);
                }
            }
            kept.Clear();
            foreach (string id in ids)
            {
                if (Valid(id, target))
                {
                    kept.Add(id);
                    Set(id, target);
                }
            }
        }

        private static void Set(string id, GameObject target)
        {
            TargetPanel panel = Header.tabPanels[id];
            if (target != null && !panel.gameObject.activeSelf)
            {
                panel.gameObject.SetActive(true);
            }
            if (panel.selectedTarget != target)
            {
                panel.SetTarget(target);
            }
            if (target == null && panel.gameObject.activeSelf)
            {
                panel.gameObject.SetActive(false);
            }
        }

        /// <summary>The panels go back to showing the open tab only.</summary>
        public static void Release()
        {
            if (DetailsScreen.Instance != null)
            {
                foreach (string id in kept)
                {
                    if (id != Header.selectedTabID)
                    {
                        Set(id, null);
                    }
                }
            }
            kept.Clear();
        }

        /// <summary>The panel's sections that have something to say, in the game's order.</summary>
        public static List<CollapsibleDetailContentPanel> Sections(string id)
        {
            List<CollapsibleDetailContentPanel> sections = new List<CollapsibleDetailContentPanel>();
            if (Header.tabPanels.TryGetValue(id, out TargetPanel panel) && panel.gameObject.activeSelf)
            {
                foreach (Transform child in panel.transform)
                {
                    if (child.gameObject.activeSelf && child.TryGetComponent(out CollapsibleDetailContentPanel section))
                    {
                        sections.Add(section);
                    }
                }
            }
            return sections;
        }

        public static T Panel<T>(string id) where T : TargetPanel => Header.tabPanels[id] as T;

        /// <summary>A number that changes when lines come or go (not when a value changes).</summary>
        public static int Shape(string id)
        {
            int n = 17;
            foreach (CollapsibleDetailContentPanel section in Sections(id))
            {
                n = n * 31 + section.GetInstanceID();
                n = Shape(section.Content, n);
            }
            return n;
        }

        private static int Shape(Transform parent, int n)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.gameObject.activeSelf)
                {
                    n = n * 31 + child.GetInstanceID();
                    if (child.TryGetComponent(out DetailLabel label))
                    {
                        n = n * 31 + NameOf(UiText.Plain(label.label.text)).GetHashCode();
                    }
                }
            }
            return n;
        }

        public static void Draw(PcPage page, CollapsibleDetailContentPanel section)
        {
            page.Section(section.HeaderLabel != null ? section.HeaderLabel.text : null);
            for (int i = 0; i < section.Content.childCount; i++)
            {
                Transform child = section.Content.GetChild(i);
                if (child.gameObject.activeSelf)
                {
                    DrawLine(page, child);
                }
            }
        }

        /// <summary>One line of a section.</summary>
        public static void DrawLine(PcPage page, Transform line)
        {
            LocText[] texts = line.GetComponentsInChildren<LocText>(false).Where(text => !string.IsNullOrEmpty(text.text)).ToArray();
            if (texts.Length == 0)
            {
                return;
            }
            LocText first = texts[0];
            ToolTip tip = line.GetComponentInChildren<ToolTip>();
            KButton button = line.GetComponentInChildren<KButton>();
            KToggle toggle = line.GetComponentInChildren<KToggle>();
            System.Action click = button != null ? () => PcMirror.Press(button.gameObject) : toggle != null ? (System.Action)(() => PcMirror.Press(toggle.gameObject)) : null;
            Image image = line.GetComponentsInChildren<Image>(false).FirstOrDefault(i => i.enabled && i.sprite != null && i.transform != line && i.color.a > 0.1f);
            RectTransform row;
            if (texts.Length == 1)
            {
                row = TextRow(page, first.text, () => first != null ? first.text : string.Empty, click);
            }
            else if (texts.Length > 2 && button != null)
            {
                // A thing inside, with its temperature and mass.
                row = page.Row(UiText.Plain(first.text).Trim().TrimStart('•').Trim(), () => UiText.Plain(string.Join("  ", texts.Skip(1).Where(text => text != null).Select(text => text.text))), null, null, null, click);
            }
            else if (texts.Length > 2 || line.TryGetComponent(out DescriptorPanel _))
            {
                // A list with its heading (a critter's diet), or of effects.
                foreach (LocText text in texts)
                {
                    PcMirror.Tip(TextRow(page, text.text, () => text != null ? text.text : string.Empty, null).gameObject, text.GetComponentInParent<ToolTip>());
                }
                return;
            }
            else
            {
                row = page.Row(UiText.Plain(first.text).Trim(), () => UiText.Plain(string.Join("  ", texts.Skip(1).Where(text => text != null).Select(text => text.text))), null,
                    click != null ? null : image?.sprite, image?.color, click);
            }
            PcMirror.Tip(row.gameObject, tip);
        }

        /// <summary>A game text as a line: "Mass: 400 kg" as a name and a live value.</summary>
        public static RectTransform TextRow(PcPage page, string text, Func<string> now, System.Action click)
        {
            string plain = UiText.Plain(text);
            string name = NameOf(plain);
            return name.Length == plain.Length ? page.Row(plain.Trim(), null, null, null, null, click, Indent(plain))
                : page.Row(name.Trim(), () => ValueOf(now()), ValueColour(text), null, null, click, Indent(plain));
        }

        private static float Indent(string text)
        {
            int spaces = text.Length - text.TrimStart(' ').Length;
            return spaces > 1 || text.TrimStart().StartsWith("•", StringComparison.Ordinal) ? 14f : 0f;
        }

        /// <summary>"Mass" of "Mass: 400 kg"; the whole text when it is no such line.</summary>
        public static string NameOf(string text)
        {
            int at = text.IndexOf(": ", StringComparison.Ordinal);
            return at > 0 && text.IndexOf('\n') < 0 && text.Length - at < 60 ? text.Substring(0, at) : text;
        }

        public static string ValueOf(string text)
        {
            text = UiText.Plain(text);
            string name = NameOf(text);
            return name.Length < text.Length ? text.Substring(name.Length + 2).Trim() : string.Empty;
        }

        /// <summary>The game writes good and bad values in its green and red.</summary>
        private static Color? ValueColour(string text)
        {
            return text.Contains(UIConstants.ColorPrefixRed) ? PcTheme.Current.Bad : text.Contains(UIConstants.ColorPrefixGreen) ? PcTheme.Current.Good : (Color?)null;
        }

        // ---- Vitals ----

        /// <summary>The vitals as meters, and a plant's conditions as lines met or not.</summary>
        public static void DrawVitals(PcPage page, GameObject target, System.Action redraw)
        {
            MinionVitalsPanel vitals = Panel<SimpleInfoScreen>(Info).vitalsPanel;
            if (vitals == null || !vitals.gameObject.activeSelf)
            {
                return;
            }
            page.Section(null);
            Amounts amounts = target.GetAmounts();
            int n = 0;
            bool critter = PcCritter.Serves(target);
            foreach (Transform row in vitals.Content)
            {
                GameObject go = row.gameObject;
                if (!go.activeSelf)
                {
                    continue;
                }
                MinionVitalsPanel.AmountLine amountLine = vitals.amountsLines.Find(line => line.go == go);
                MinionVitalsPanel.AttributeLine attributeLine = vitals.attributesLines.Find(line => line.go == go);
                if (amountLine.go != null)
                {
                    Amount of = amountLine.amount;
                    bool warmth = critter && of == Db.Get().Amounts.CritterTemperature;
                    DrawMeter(page, n++, amountLine.locText, MeterName(of), of.deltaAttribute?.uiFullColourSprite, of.uiSprite, amountLine.toolTip, amounts?.Get(of),
                        warmth ? () => PcCritter.Comfort(target) : (Func<string>)null, warmth ? () => PcCritter.ComfortColour(target) : (Func<Color>)null);
                }
                else if (attributeLine.go != null)
                {
                    Klei.AI.Attribute of = attributeLine.attribute;
                    bool mood = critter && of == Db.Get().CritterAttributes.Happiness;
                    RectTransform meter = DrawMeter(page, n++, attributeLine.locText, of == Db.Get().CritterAttributes.Metabolism ? (string)PcSelectionText.Metabolism : of.Name, of.uiFullColourSprite, of.uiSprite, attributeLine.toolTip, null,
                        mood ? () => PcCritter.Mood(target) : (Func<string>)null, mood ? () => PcCritter.MoodColour(target) : (Func<Color>)null);
                    if (of == Db.Get().Attributes.QualityOfLife)
                    {
                        PcMorale.Opens(meter, target, redraw);
                    }
                }
                else if (!vitals.checkboxLines.Exists(line => line.go.transform.IsChildOf(row)))
                {
                    // A row that another feature or mod adds (Germs absorbed).
                    LocText text = row.GetComponentInChildren<LocText>();
                    if (text != null && UiText.Plain(text.text).Trim().Length > 0)
                    {
                        Image icon = row.GetComponentInChildren<Image>();
                        page.Meter(n++, NameOf(UiText.Plain(text.text)).Trim(), () => ShortValue(text), () => -1f, () => PcTheme.Current.T0, icon != null ? White(icon.sprite) : null,
                            row.GetComponentInChildren<ToolTip>(), PcTheme.Current.T2);
                    }
                }
            }
            page.EndMeters(n);
            foreach (MinionVitalsPanel.CheckboxLine line in vitals.checkboxLines)
            {
                if (line.go.activeInHierarchy)
                {
                    bool met = line.get_value(target);
                    RectTransform row = page.Row(UiText.Plain(line.locText.text).Trim(), null, null, met ? UiGlyphs.Check : PcGlyphs.Cross, met ? PcTheme.Current.Good : PcTheme.Current.Bad);
                    PcMirror.Tip(row.gameObject, line.go.GetComponent<ToolTip>());
                }
            }
        }

        /// <summary>A short name for the two whose own does not fit beside the value; the tooltip has the game's.</summary>
        private static string MeterName(Amount of)
        {
            Database.Amounts all = Db.Get().Amounts;
            return of == all.Temperature || of == all.CritterTemperature ? PcSelectionText.Temperature : of == all.RadiationBalance ? PcSelectionText.RadDose : of.Name;
        }

        private static RectTransform DrawMeter(PcPage page, int index, LocText text, string name, string colourIcon, string icon, ToolTip tip, AmountInstance amount, Func<string> under = null, Func<Color> colour = null)
        {
            bool coloured = !string.IsNullOrEmpty(colourIcon);
            Sprite sprite = coloured ? Assets.GetSprite(colourIcon) : string.IsNullOrEmpty(icon) ? null : White(Assets.GetSprite(icon));
            return page.Meter(index, UiText.Plain(name), () => ShortValue(text), () => Share(amount), colour ?? (() => Colour(amount)), sprite, tip,
                coloured ? Color.white : PcTheme.Current.T2, coloured ? ColourIconSize : 24f, under);
        }

        /// <summary>The game's vitals icons are black, which no tint can lighten: a white copy, made once.</summary>
        private static Sprite White(Sprite black)
        {
            if (black == null || whites.TryGetValue(black.name, out Sprite white) && white != null)
            {
                return black == null ? null : whites[black.name];
            }
            Texture source = black.texture;
            RenderTexture copy = RenderTexture.GetTemporary(source.width, source.height, 0);
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(source, copy);
            RenderTexture.active = copy;
            Rect at = black.textureRect;
            Texture2D texture = new Texture2D((int)at.width, (int)at.height, TextureFormat.RGBA32, false);
            texture.ReadPixels(at, 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(copy);
            Color32[] pixels = texture.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(255, 255, 255, pixels[i].a);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return whites[black.name] = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        /// <summary>The value without its maximum, which the bar shows.</summary>
        private static string ShortValue(LocText text)
        {
            if (text == null)
            {
                return string.Empty;
            }
            string value = ValueOf(text.text);
            int of = value.IndexOf(" / ", StringComparison.Ordinal);
            return of > 0 && value.Length > 9 ? value.Substring(0, of) : value;
        }

        private static float Share(AmountInstance amount)
        {
            float max = amount != null ? amount.GetMax() : 0f;
            return max > 0f && max < 1e8f && amount.amount != Db.Get().Amounts.Temperature && amount.amount != Db.Get().Amounts.CritterTemperature ? amount.value / max : -1f;
        }

        private static Color Colour(AmountInstance amount)
        {
            PcTheme t = PcTheme.Current;
            float share = Share(amount);
            if (share < 0f)
            {
                return t.T0;
            }
            Database.Amounts all = Db.Get().Amounts;
            if (amount.amount == all.Stress || amount.amount == all.Bladder || amount.amount == all.BionicGunk || amount.amount == all.RadiationBalance)
            {
                return share >= 0.8f ? t.Danger : share >= 0.6f ? t.Att : t.T0;
            }
            if (amount.amount == all.HitPoints || amount.amount == all.Calories || amount.amount == all.Breath || amount.amount == all.Stamina
                || amount.amount == all.BionicInternalBattery || amount.amount == all.BionicOxygenTank || amount.amount == all.BionicOil)
            {
                return share <= 0.2f ? t.Danger : share <= 0.35f ? t.Att : t.T0;
            }
            return t.T0;
        }
    }
}
