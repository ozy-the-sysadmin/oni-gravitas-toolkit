using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features.NewColony.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.DupeGeneration.Ui.DupeText;

namespace GravitasToolkit.Features.DupeGeneration.Ui
{
    /// <summary>
    /// An interest row of the right column: icon, interest, attribute, − level +, the traits' part (dim), ✕.
    /// The level is typed after a click; the ✕ hover tells what removing gives back and which levels rise.
    /// </summary>
    internal sealed class DupeInterestRow : MonoBehaviour
    {
        public const float Height = 30f;
        private DupeEditor ed;
        private DupeInterestInfo interest;
        private int attribute;
        private Image icon;
        private LocText nameText;
        private Image attrIcon;
        private LocText attrName;
        public UiButton Minus;
        public UiButton Plus;
        private RectTransform valueBox;
        private Image valueBorder;
        private LocText value;
        private DupeClickArea valueArea;
        private LocText bonus;
        private LocText shared;
        public UiInline Remove;
        public UiField Field;
        private Image hoverBack;
        private Image flash;

        public DupeInterestInfo Interest => interest;

        public int Attribute => attribute;

        public static DupeInterestRow Create(Transform parent, DupeEditor ed)
        {
            RectTransform rt = UiKit.Rect(parent, "InterestRow");
            DupeInterestRow row = rt.gameObject.AddComponent<DupeInterestRow>();
            row.ed = ed;
            row.hoverBack = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            UiPointer hover = rt.gameObject.AddComponent<UiPointer>();
            hover.Hovered = over => row.hoverBack.color = over ? UiPalette.FlatHover : Color.clear;
            row.flash = UiKit.Image(UiKit.Fill(rt, "Flash"), Color.clear, UiGlyphs.Rounded);
            row.flash.raycastTarget = false;
            row.icon = DupeUi.GameIcon(rt, "Icon", 4f, 4f, 22f);
            row.nameText = DupeUi.Styled(rt, "Name", "", DupeStyles.RowName);
            row.attrIcon = DupeUi.GameIcon(rt, "AttrIcon", 0f, 5f, 20f);
            row.attrName = DupeUi.Styled(rt, "AttrName", "", UiText.Body(13, UiPalette.Soft));
            row.Minus = UiStepper.Button(rt, "Minus", UiGlyphs.Minus, () => ed.Step(row.attribute, -1));
            row.Plus = UiStepper.Button(rt, "Plus", UiGlyphs.Plus, () => ed.Step(row.attribute, 1));
            row.valueBox = UiKit.Rect(rt, "Value");
            Image valueBack = UiKit.Image(row.valueBox, Color.clear, UiGlyphs.Rounded, true);
            row.valueBorder = UiKit.Image(UiKit.Fill(row.valueBox, "Border"), Color.clear, UiGlyphs.Outline);
            row.valueArea = DupeClickArea.Attach(row.valueBox, valueBack, row.valueBorder);
            row.valueArea.HoverColour = DupeColors.ValueHover;
            row.valueArea.Click = () => row.BeginTyping();
            row.valueBox.GetComponent<UiPointer>().Hovered += over => row.valueBorder.color = over ? DupeColors.DashLine : Color.clear;
            row.value = DupeUi.Styled(row.valueBox, "Text", "", UiText.Body(14, UiPalette.Text, true));
            row.bonus = DupeUi.Styled(rt, "Bonus", "", UiText.Body(13, UiPalette.Dim));
            row.shared = DupeUi.Styled(rt, "Shared", T.Shared, UiText.Body(12, UiPalette.Dim));
            row.Remove = DupeRow.Inline(rt, "Remove", UiGlyphs.Close, () => ed.RemoveInterest(row.interest), null, true);
            row.Field = UiField.Create(rt, "", UiText.Body(14, UiPalette.Text, true), 0f, 3f, 30f, 24f, true, 3, TextAlignmentOptions.Center);
            row.Field.Committed = text =>
            {
                if (int.TryParse(text, out int v))
                {
                    ed.TypeLevel(row.attribute, v);
                }
                else
                {
                    ed.Refresh();
                }
            };
            row.Field.Cancelled = ed.Refresh;
            return row;
        }

        public void BeginTyping()
        {
            ed.EndAllEdits();
            Field.Begin(ed.Session.Level(attribute).ToString());
            valueBox.gameObject.SetActive(false);
        }

        /// <summary>Binds one interest; <paramref name="first"/> = the first interest on its attribute (later ones are "shared").</summary>
        public void Bind(DupeInterestInfo info, bool first, DupeInterestInfo owner, float x, float y, float w, bool iconOnlyAttribute)
        {
            IDupeSession s = ed.Session;
            DupeCatalog catalog = s.Catalog;
            interest = info;
            attribute = info.MainAttribute;
            UiKit.Place((RectTransform)transform, x, y, w, Height);
            icon.sprite = DupeArt.Interest(info);
            UiKit.Tip(icon.gameObject, null);
            DupeUi.Restyle(nameText, DupeStyles.RowName);
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.lineSpacing = 0f;
            UiKit.SetText(nameText, info.Name);
            float baseline = DupeRow.Baseline(DupeStyles.RowName, 0f, Height);
            float nameW = DupeUi.At(nameText, 32f, baseline);
            float r = w - 2f;
            UiKit.Place((RectTransform)Remove.transform, r - 24f, 3f, 24f, 24f);
            DupePreview rm = s.PreviewRemoveInterest(info);
            Remove.Disabled = !rm.Allowed;
            UiKit.Tip(Remove.gameObject, rm.Allowed ? RemoveTip(info, rm.LeftChange) : rm.Reason.ToString());
            r -= 24f + 6f;
            // The traits' part of the level, dim ("Excavation 4 +3").
            int tb = s.TraitBonus(attribute);
            UiKit.SetText(bonus, first && tb != 0 ? DupeText.SignedNumber(tb) : string.Empty);
            DupeUi.At(bonus, r - 28f, baseline, 28f);
            UiKit.Tip(bonus.gameObject, first && tb != 0 ? BonusTip(s, attribute) : null);
            bonus.raycastTarget = first && tb != 0;
            r -= 28f + 6f;
            bool typing = Field.Active;
            DupeUi.Show(Minus, first);
            DupeUi.Show(Plus, first);
            DupeUi.Show(valueBox, first && !typing);
            DupeUi.Show(shared, !first);
            if (first)
            {
                UiKit.Place((RectTransform)Plus.transform, r - 24f, 3f, 24f, 24f);
                r -= 24f + 6f;
                UiKit.Place(valueBox, r - 30f, 3f, 30f, 24f);
                UiKit.Place((RectTransform)Field.Input.transform, r - 30f, 3f, 30f, 24f);
                int level = s.Level(attribute);
                if (ed.LevelChanged(attribute, level))
                {
                    UiFlash.Play(flash, Color.clear);
                }
                string v = level.ToString();
                UiKit.SetText(value, v);
                float vw = UiText.Width(v, UiText.Body(14, UiPalette.Text, true));
                DupeUi.At(value, (30f - vw) / 2f, baseline - 3f, vw);
                UiKit.Tip(valueBox.gameObject, T.ClickToType);
                r -= 30f + 6f;
                UiKit.Place((RectTransform)Minus.transform, r - 24f, 3f, 24f, 24f);
                r -= 24f + 6f;
                DupePreview down = s.PreviewStep(attribute, -1);
                DupePreview up = s.PreviewStep(attribute, 1);
                Minus.Disabled = !down.Allowed;
                Plus.Disabled = !up.Allowed;
                Minus.SetTooltip(down.Allowed ? T.OneLess : down.Reason.ToString());
                Plus.SetTooltip(up.Allowed ? T.OneMore : up.Reason.ToString());
            }
            else
            {
                float sw = 24f + 6f + 30f + 6f + 24f;
                float tw = UiText.Width(T.Shared, UiText.Body(12, UiPalette.Dim));
                DupeUi.At(shared, r - sw + (sw - tw) / 2f, baseline, tw);
                UiKit.Tip(shared.gameObject, string.Format(T.SharesWith, catalog.Attributes[attribute].Name, owner != null ? owner.Name : string.Empty));
                shared.raycastTarget = true;
                r -= sw + 6f;
            }
            string attr = catalog.Attributes[attribute].Name;
            attrIcon.sprite = DupeArt.Attribute(catalog, attribute);
            DupeUi.Show(attrName, !iconOnlyAttribute);
            float anW = iconOnlyAttribute ? 26f : 116f;
            UiKit.Place(attrIcon.rectTransform, r - anW, 5f, 20f, 20f);
            UiKit.Tip(attrIcon.gameObject, iconOnlyAttribute ? attr : null);
            attrIcon.raycastTarget = iconOnlyAttribute;
            if (!iconOnlyAttribute)
            {
                UiKit.SetText(attrName, attr);
                DupeUi.At(attrName, r - anW + 24f, baseline);
            }
            // Never cut: a name that meets the attribute column tightens (a smaller size, then two lines).
            float room = r - anW - 6f - 32f;
            if (nameW > room)
            {
                TextStyleSetting small = UiText.Body(12, UiPalette.Text, true);
                DupeUi.Restyle(nameText, small);
                if (UiText.Width(info.Name, small) <= room)
                {
                    DupeUi.At(nameText, 32f, baseline);
                }
                else
                {
                    nameText.textWrappingMode = TextWrappingModes.Normal;
                    nameText.alignment = TextAlignmentOptions.Left;
                    nameText.lineSpacing = -14f;
                    UiKit.Place(nameText.rectTransform, 32f, 0f, Mathf.Max(20f, room), Height);
                }
            }
        }

        private string RemoveTip(DupeInterestInfo info, int back)
        {
            IDupeSession s = ed.Session;
            var sb = new StringBuilder(back > 0 ? string.Format(T.RemoveBack, T.Points(back)) : T.Remove);
            var seen = new HashSet<int>();
            foreach (DupeInterestInfo other in s.State.Interests)
            {
                int a = other.MainAttribute;
                if (other == info || !seen.Add(a))
                {
                    continue;
                }
                int after = s.LevelAfterRemoving(info, a);
                if (after != s.Level(a))
                {
                    sb.AppendFormat(T.RemoveRaises, s.Catalog.Attributes[a].Name, after);
                }
            }
            return sb.ToString();
        }

        private static string BonusTip(IDupeSession s, int attribute)
        {
            var parts = new List<string>();
            foreach (DupeTraitInfo t in s.State.Traits)
            {
                int e = t.EffectOn(attribute);
                if (e != 0)
                {
                    parts.Add(string.Format(T.Signed, DupeText.SignedNumber(e), t.Name));
                }
            }
            return string.Join(", ", parts.ToArray());
        }
    }

    /// <summary>A trait row: icon, name, effect chips, its price pill, ✕ (or a lock for the personality's own).</summary>
    internal sealed class DupeTraitRow : MonoBehaviour
    {
        public const float Height = 30f;
        private DupeEditor ed;
        private DupeTraitInfo trait;
        private Image icon;
        private LocText nameText;
        private DupeChips chips;
        private DupePill pill;
        public UiInline Remove;
        private Image lockIcon;
        private Image hoverBack;

        public DupeTraitInfo Trait => trait;

        public string PillText => pill.Text;

        public static DupeTraitRow Create(Transform parent, DupeEditor ed)
        {
            RectTransform rt = UiKit.Rect(parent, "TraitRow");
            DupeTraitRow row = rt.gameObject.AddComponent<DupeTraitRow>();
            row.ed = ed;
            row.hoverBack = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            UiPointer hover = rt.gameObject.AddComponent<UiPointer>();
            hover.Hovered = over => row.hoverBack.color = over ? UiPalette.FlatHover : Color.clear;
            row.icon = DupeUi.GameIcon(rt, "Icon", 4f, 4f, 22f);
            row.nameText = DupeUi.Styled(rt, "Name", "", DupeStyles.RowName);
            row.chips = DupeChips.Create(rt);
            row.pill = DupePill.Create(rt);
            row.Remove = DupeRow.Inline(rt, "Remove", UiGlyphs.Close, () => ed.RemoveTrait(row.trait), null, true);
            row.lockIcon = UiKit.Icon(rt, "Lock", UiGlyphs.Lock, UiPalette.Dim, 0f, 8f, 14f);
            row.lockIcon.raycastTarget = true;
            return row;
        }

        public void Bind(DupeTraitInfo t, float x, float y, float w)
        {
            IDupeSession s = ed.Session;
            trait = t;
            UiKit.Place((RectTransform)transform, x, y, w, Height);
            icon.sprite = DupeArt.Trait(t);
            UiKit.SetText(nameText, t.Name);
            nameText.color = DupeUi.TraitColour(t);
            float baseline = DupeRow.Baseline(DupeStyles.RowName, 0f, Height);
            float nameW = DupeUi.At(nameText, 34f, baseline);
            DupePreview rm = s.PreviewRemoveTrait(t);
            bool locked = s.IsLocked(t);
            float r = w - 2f;
            DupeUi.Show(Remove, !locked);
            DupeUi.Show(lockIcon, locked);
            if (locked)
            {
                UiKit.Place(lockIcon.rectTransform, r - 19f, 8f, 14f, 14f);
                UiKit.Tip(lockIcon.gameObject, rm.Reason.ToString());
            }
            else
            {
                UiKit.Place((RectTransform)Remove.transform, r - 24f, 3f, 24f, 24f);
                Remove.Disabled = !rm.Allowed;
                UiKit.Tip(Remove.gameObject, rm.Allowed ? RemoveTip(rm.LeftChange) : rm.Reason.ToString());
            }
            r -= 24f + 8f;
            // A chosen trait shows its own price (the share of the surcharge past 4 included), which ✕ gives back.
            pill.Set(T.PillText(-rm.LeftChange));
            pill.PlaceRight(r, 0f, Height);
            r -= ((RectTransform)pill.transform).sizeDelta.x + 8f;
            float cx = 34f + nameW + 8f;
            Vector3 used = chips.Bind(DupeEffects.Of(t), Mathf.Max(0f, r - cx), Height, false, 8f, baseline);
            UiKit.Place((RectTransform)chips.transform, cx, 0f, used.x, Height);
            // What did not fit on the line is in the row's hover, never cut with "…".
            UiKit.Tip(nameText.gameObject, used.z < 0.5f ? DupeEffects.Summary(t) : null);
            nameText.raycastTarget = used.z < 0.5f;
        }

        private static string RemoveTip(int back)
        {
            return back > 0 ? string.Format(T.RemoveBack, T.Points(back)) : back < 0 ? string.Format(T.RemoveCosts, T.Points(-back)) : T.Remove;
        }
    }

    /// <summary>A chosen item inside a chooser's left column: icon, name (interests: "· Excavation +4"), pill, ✕ or lock.</summary>
    internal sealed class DupeChosenRow : MonoBehaviour
    {
        private DupeEditor ed;
        private DupeTraitInfo trait;
        private DupeInterestInfo interest;
        private Image icon;
        private LocText nameText;
        private LocText detail;
        private DupePill pill;
        public UiInline Remove;
        private Image lockIcon;

        public static DupeChosenRow Create(Transform parent, DupeEditor ed)
        {
            RectTransform rt = UiKit.Rect(parent, "Chosen");
            DupeChosenRow row = rt.gameObject.AddComponent<DupeChosenRow>();
            row.ed = ed;
            Image back = UiKit.Image(rt, Color.clear, UiGlyphs.Rounded, true);
            UiPointer hover = rt.gameObject.AddComponent<UiPointer>();
            hover.Hovered = over => back.color = over ? UiPalette.FlatHover : Color.clear;
            row.icon = DupeUi.GameIcon(rt, "Icon", 2f, 3f, 22f);
            row.nameText = DupeUi.Styled(rt, "Name", "", UiText.Body(13, UiPalette.Text, true));
            row.detail = DupeUi.Styled(rt, "Detail", "", UiText.Body(12, UiPalette.Dim));
            row.pill = DupePill.Create(rt);
            row.Remove = DupeRow.Inline(rt, "Remove", UiGlyphs.Close, () => row.Clicked(), null, true);
            row.lockIcon = UiKit.Icon(rt, "Lock", UiGlyphs.Lock, UiPalette.Dim, 0f, 7f, 14f);
            row.lockIcon.raycastTarget = true;
            return row;
        }

        private void Clicked()
        {
            if (trait != null)
            {
                ed.RemoveTrait(trait);
            }
            else if (interest != null)
            {
                ed.RemoveInterest(interest);
            }
        }

        public float BindTrait(DupeTraitInfo t, float x, float y, float w, float h)
        {
            IDupeSession s = ed.Session;
            trait = t;
            interest = null;
            UiKit.Place((RectTransform)transform, x, y, w, h);
            UiKit.Place(icon.rectTransform, 2f, (h - 22f) / 2f, 22f, 22f);
            icon.sprite = DupeArt.Trait(t);
            DupePreview rm = s.PreviewRemoveTrait(t);
            bool locked = s.IsLocked(t);
            float r = w;
            DupeUi.Show(Remove, !locked);
            DupeUi.Show(lockIcon, locked);
            if (locked)
            {
                UiKit.Place(lockIcon.rectTransform, r - 19f, (h - 14f) / 2f, 14f, 14f);
                UiKit.Tip(lockIcon.gameObject, rm.Reason.ToString());
            }
            else
            {
                UiKit.Place((RectTransform)Remove.transform, r - 24f, (h - 24f) / 2f, 24f, 24f);
                Remove.Disabled = !rm.Allowed;
                UiKit.Tip(Remove.gameObject, rm.Allowed ? (rm.LeftChange > 0 ? string.Format(T.RemoveBack, T.Points(rm.LeftChange))
                    : rm.LeftChange < 0 ? string.Format(T.RemoveCosts, T.Points(-rm.LeftChange)) : T.Remove) : rm.Reason.ToString());
            }
            r -= 24f + 6f;
            DupeUi.Show(pill, true);
            pill.Set(T.PillText(-rm.LeftChange));
            pill.PlaceRight(r, 0f, h);
            r -= ((RectTransform)pill.transform).sizeDelta.x + 6f;
            DupeUi.Show(detail, false);
            UiKit.SetText(nameText, t.Name);
            nameText.color = DupeUi.TraitColour(t);
            BindName(28f, r, h, t.Name);
            return h;
        }

        public float BindInterest(DupeInterestInfo info, float x, float y, float w, float h)
        {
            IDupeSession s = ed.Session;
            trait = null;
            interest = info;
            UiKit.Place((RectTransform)transform, x, y, w, h);
            UiKit.Place(icon.rectTransform, 2f, (h - 22f) / 2f, 22f, 22f);
            icon.sprite = DupeArt.Interest(info);
            DupeUi.Show(lockIcon, false);
            DupeUi.Show(Remove, true);
            DupeUi.Show(pill, false);
            DupePreview rm = s.PreviewRemoveInterest(info);
            UiKit.Place((RectTransform)Remove.transform, w - 24f, (h - 24f) / 2f, 24f, 24f);
            Remove.Disabled = !rm.Allowed;
            UiKit.Tip(Remove.gameObject, rm.Allowed ? (rm.LeftChange > 0 ? string.Format(T.RemoveBack, T.Points(rm.LeftChange)) : T.Remove) : rm.Reason.ToString());
            UiKit.SetText(nameText, info.Name);
            nameText.color = UiPalette.Text;
            float r = w - 30f;
            float nameW = BindName(28f, r, h, info.Name);
            int a = info.MainAttribute;
            string d = string.Format(T.ChosenDetail, s.Catalog.Attributes[a].Name, s.Level(a));
            UiKit.SetText(detail, d);
            float dx = 28f + nameW + 4f;
            float dw = UiText.Width(d, UiText.Body(12, UiPalette.Dim));
            bool fits = dx + dw <= r;
            DupeUi.Show(detail, fits);
            if (fits)
            {
                DupeUi.At(detail, dx, DupeRow.Baseline(UiText.Body(13, UiPalette.Text, true), 0f, h), dw);
            }
            UiKit.Tip(nameText.gameObject, fits ? null : info.Name + " " + d);
            nameText.raycastTarget = !fits;
            return h;
        }

        private float BindName(float x, float right, float h, string full)
        {
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.fontSize = 13f;
            float baseline = DupeRow.Baseline(UiText.Body(13, UiPalette.Text, true), 0f, h);
            float nw = DupeUi.At(nameText, x, baseline);
            bool cut = x + nw > right;
            if (cut)
            {
                // Two lines rather than an ellipsis.
                nameText.textWrappingMode = TextWrappingModes.Normal;
                UiKit.Place(nameText.rectTransform, x, 0f, Mathf.Max(20f, right - x), h);
                nameText.alignment = TextAlignmentOptions.Left;
                nameText.fontSize = 12f;
                return right - x;
            }
            return nw;
        }
    }

    /// <summary>Outfit / Stress Reaction / Overjoyed Response under the card: icon, label, value, ▾ and (where allowed) a reroll.</summary>
    internal sealed class DupeSlot : MonoBehaviour
    {
        public const float MinHeight = 42f;
        private Image icon;
        private LocText label;
        private LocText value;
        private Image caret;
        public UiInline Reroll;
        public DupeClickArea Area;
        private bool fixedChoice;

        public static DupeSlot Create(Transform parent, string labelText, System.Action click, System.Action reroll, string rerollTip)
        {
            RectTransform rt = DupeUi.Framed(parent, "Slot", 0f, 0f, 10f, 10f, DupeColors.SlotBorder, UiPalette.MenuBack);
            DupeSlot slot = rt.gameObject.AddComponent<DupeSlot>();
            Image back = rt.Find("Inner").GetComponent<Image>();
            Image border = rt.GetComponent<Image>();
            slot.Area = DupeClickArea.Attach(rt, back, border);
            slot.Area.Rest = UiPalette.MenuBack;
            slot.Area.HoverColour = DupeColors.SlotHover;
            slot.Area.RestBorder = DupeColors.SlotBorder;
            slot.Area.Click = click;
            slot.icon = DupeUi.GameIcon(rt, "Icon", 6f, 8f, 26f);
            slot.label = DupeUi.Styled(rt, "Label", labelText, UiText.Body(12, UiPalette.Dim));
            slot.value = DupeUi.Styled(rt, "Value", "", UiText.Body(13, UiPalette.Text, true));
            slot.caret = UiKit.Icon(rt, "Caret", UiGlyphs.ChevronDown, UiPalette.Dim, 0f, 0f, 10f);
            slot.Reroll = DupeRow.Inline(rt, "Reroll", UiGlyphs.Roll, reroll, rerollTip);
            return slot;
        }

        /// <summary>Binds and lays out; returns the slot's height (a long value wraps onto a second line).</summary>
        public float Bind(float x, float y, float w, Sprite sprite, string valueText, bool fixedOne, bool showReroll, bool open)
        {
            fixedChoice = fixedOne;
            icon.sprite = sprite;
            UiKit.SetText(value, valueText);
            float right = w - 4f;
            DupeUi.Show(Reroll, showReroll && !fixedOne);
            // The reroll's place is kept even where there is no reroll, so the ▾ of the three slots stay in one column
            // (Outfit always has its reroll; Stress / Overjoyed only where the card's Reroll exists).
            right -= 24f + 4f;
            DupeUi.Show(caret, !fixedOne);
            float caretX = right - 12f;
            if (!fixedOne)
            {
                right -= 12f + 6f;
            }
            float tx = 38f;
            float avail = right - tx;
            float vw = UiText.Width(valueText, UiText.Body(13, UiPalette.Text, true));
            bool twoLines = vw > avail;
            float h = twoLines ? MinHeight + 16f : MinHeight;
            UiKit.Place((RectTransform)transform, x, y, w, h);
            float labelBase = 3f + 13f;
            DupeUi.At(label, tx, labelBase);
            if (twoLines)
            {
                DupeUi.Wrapped(value, tx, labelBase + 17f, avail);
            }
            else
            {
                value.textWrappingMode = TextWrappingModes.NoWrap;
                DupeUi.At(value, tx, labelBase + 17f, vw);
            }
            UiKit.Place(icon.rectTransform, 6f, (h - 26f) / 2f, 26f, 26f);
            UiKit.Place(caret.rectTransform, caretX + 1f, (h - 10f) / 2f, 10f, 10f);
            if (Reroll.gameObject.activeSelf)
            {
                UiKit.Place((RectTransform)Reroll.transform, w - 4f - 24f, (h - 24f) / 2f, 24f, 24f);
            }
            Area.Disabled = fixedOne;
            Area.Open = open;
            UiKit.Tip(gameObject, fixedOne ? (string)T.OnlyOne : null);
            return h;
        }

        public bool Fixed => fixedChoice;
    }

    /// <summary>A Bionic system row: big icon, "Starting booster" / "Bionic bug", the name and what it does; ▾ and reroll where allowed.</summary>
    internal sealed class DupeBionicRow : MonoBehaviour
    {
        public const float MinHeight = 72f;
        private Image icon;
        private LocText label;
        private LocText nameText;
        private LocText line;
        private DupeChips chips;
        private Image caret;
        public UiInline Reroll;
        public DupeClickArea Area;
        private RectTransform rt;

        public static DupeBionicRow Create(Transform parent, string labelText, System.Action click, System.Action reroll, string rerollTip)
        {
            RectTransform rt = DupeUi.Framed(parent, "BionicRow", 0f, 0f, 10f, 10f, DupeColors.SlotBorder, UiPalette.MenuBack);
            DupeBionicRow row = rt.gameObject.AddComponent<DupeBionicRow>();
            row.rt = rt;
            row.Area = DupeClickArea.Attach(rt, rt.Find("Inner").GetComponent<Image>(), rt.GetComponent<Image>());
            row.Area.Rest = UiPalette.MenuBack;
            row.Area.HoverColour = DupeColors.SlotHover;
            row.Area.RestBorder = DupeColors.SlotBorder;
            row.Area.Click = click;
            row.icon = DupeUi.GameIcon(rt, "Icon", 8f, 8f, 40f);
            row.label = DupeUi.Styled(rt, "Label", labelText, UiText.Body(12, UiPalette.Dim));
            row.nameText = DupeUi.Styled(rt, "Name", "", DupeStyles.RowName);
            row.line = DupeUi.Styled(rt, "Line", "", DupeStyles.Fx);
            row.chips = DupeChips.Create(rt);
            row.caret = UiKit.Icon(rt, "Caret", UiGlyphs.ChevronDown, UiPalette.Dim, 0f, 0f, 10f);
            row.Reroll = DupeRow.Inline(rt, "Reroll", UiGlyphs.Roll, reroll, rerollTip);
            return row;
        }

        public float Bind(DupeTraitInfo t, float x, float y, float w, bool opener, bool open)
        {
            icon.sprite = DupeArt.Trait(t);
            UiKit.SetText(nameText, DupeEffects.ShortName(t));
            nameText.color = DupeUi.TraitColour(t);
            float right = w - 6f;
            DupeUi.Show(Reroll, opener);
            DupeUi.Show(caret, opener);
            if (opener)
            {
                right -= 24f + 4f + 12f + 6f;
            }
            float tx = 58f;
            float avail = right - tx;
            float top = 8f;
            DupeUi.At(label, tx, top + 12f);
            DupeUi.At(nameText, tx, top + 12f + 19f);
            float h;
            bool bug = t.Kind == DupeTraitKind.Bug;
            // The booster row is its name only; its one-line description is in the chooser's options.
            DupeUi.Show(line, false);
            DupeUi.Show(chips, bug);
            if (bug)
            {
                Vector3 used = chips.Bind(DupeEffects.Of(t), avail, 22f, true);
                UiKit.Place((RectTransform)chips.transform, tx, top + 12f + 19f + 6f, used.x, used.y);
                h = top + 12f + 19f + 6f + used.y + 8f;
            }
            else
            {
                h = 0f;
            }
            h = Mathf.Max(MinHeight, h);
            UiKit.Place(rt, x, y, w, h);
            UiKit.Place(icon.rectTransform, 8f, (h - 40f) / 2f, 40f, 40f);
            if (opener)
            {
                UiKit.Place((RectTransform)Reroll.transform, w - 6f - 24f, (h - 24f) / 2f, 24f, 24f);
                UiKit.Place(caret.rectTransform, w - 6f - 24f - 4f - 12f + 1f, (h - 10f) / 2f, 10f, 10f);
            }
            Area.Disabled = !opener;
            Area.Rest = opener ? UiPalette.MenuBack : Color.clear;
            Area.RestBorder = opener ? DupeColors.SlotBorder : Color.clear;
            Area.Open = open;
            return h;
        }
    }
}
