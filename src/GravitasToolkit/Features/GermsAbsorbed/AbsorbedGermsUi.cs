using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The "Absorbed Slimelung: 74,000 / 120,000" rows of the Condition panel, one per tracked germ, after Absorbed Rad
    /// Dose (or the last amount when radiation is off). Made from the panel's own line prefab when the panel is built;
    /// hidden below 1 germ, while the feature is off and for anything but a Duplicant. Text set only when a shown figure
    /// changes; tooltip from <see cref="AbsorbedGerms.Tooltip"/>.
    /// </summary>
    internal sealed class AbsorbedVitalsRows : MonoBehaviour
    {
        private const string IconSprite = "ui_icon_immunelevel";
        private const float TrendFast = 50f;
        private const float TrendSlow = 0.5f;

        /// <summary>A long row first shrinks its text down to this share of the panel's size, then wraps.</summary>
        private const float MinFontShare = 0.85f;

        private sealed class Row
        {
            public GameObject Go;
            public LocText Text;
            public ValueTrendImageToggle Trend;
            public int ShownAmount = -1;
            public int ShownThreshold = -1;
            public Sprite ShownTrend;
            public float BaseSize;
            public bool NeedsFit;
        }

        private readonly List<Row> rows = new List<Row>();
        private AbsorbedGerms target;

        internal void Build(MinionVitalsPanel panel)
        {
            int sibling = panel.amountsLines.Count > 0 ? panel.amountsLines[panel.amountsLines.Count - 1].go.transform.GetSiblingIndex() + 1 : -1;
            Sprite icon = Assets.GetSprite(IconSprite);
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            for (int i = 0; i < germs.Count; i++)
            {
                AbsorbedGerm germ = germs[i];
                GameObject go = Util.KInstantiateUI(panel.LineItemPrefab, panel.Content.gameObject);
                go.name = "GermsAbsorbed_" + germ.Disease.Id;
                if (sibling >= 0)
                {
                    go.transform.SetSiblingIndex(sibling + i);
                }
                if (icon != null)
                {
                    go.GetComponentInChildren<Image>().sprite = icon;
                }
                ToolTip tip = go.GetComponent<ToolTip>();
                tip.refreshWhileHovering = true;
                tip.OnToolTip = () => target != null ? target.Tooltip(germ, withClick: false) : "";
                LocText text = go.GetComponentInChildren<LocText>();
                rows.Add(new Row
                {
                    Go = go,
                    Text = text,
                    Trend = go.GetComponentInChildren<ValueTrendImageToggle>(),
                    BaseSize = text.fontSize,
                });
                go.SetActive(false);
            }
        }

        /// <summary>Called with the panel's own refresh (every frame while the Details screen shows the target).</summary>
        internal void Refresh(GameObject selected)
        {
            target = GermsAbsorbed.On && selected != null ? selected.GetComponent<AbsorbedGerms>() : null;
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            GermLevel level = GermDifficulty.Level;
            for (int i = 0; i < rows.Count && i < germs.Count; i++)
            {
                Row row = rows[i];
                AbsorbedGerm germ = germs[i];
                float amount = target != null ? target.Amount(germ) : 0f;
                bool show = amount >= 1f;
                if (row.Go.activeSelf != show)
                {
                    row.Go.SetActive(show);
                }
                if (!show)
                {
                    continue;
                }
                int shown = AbsorbedGerms.Shown(amount);
                int threshold = (int)germ.Threshold(level);
                if (shown != row.ShownAmount || threshold != row.ShownThreshold)
                {
                    row.ShownAmount = shown;
                    row.ShownThreshold = threshold;
                    row.Text.SetText(string.Format(T.RowValue, target.RowName(germ), shown, threshold));
                    row.NeedsFit = true;
                }
                if (row.NeedsFit)
                {
                    Fit(row);
                }
                SetTrend(row, target.NetRate(germ));
            }
        }

        /// <summary>Text wider than the row shrinks (at most to <see cref="MinFontShare"/>) before it wraps; once the row has its width.</summary>
        private static void Fit(Row row)
        {
            LocText text = row.Text;
            float width = text.rectTransform.rect.width;
            if (width <= 0f)
            {
                return;
            }
            row.NeedsFit = false;
            text.fontSize = row.BaseSize;
            float needed = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x;
            if (needed > width)
            {
                text.fontSize = Mathf.Max(row.BaseSize * MinFontShare, row.BaseSize * width / needed);
            }
        }

        private static void SetTrend(Row row, float net)
        {
            ValueTrendImageToggle trend = row.Trend;
            if (trend == null)
            {
                return;
            }
            Sprite sprite = net > TrendFast ? trend.Up_Two : net > TrendSlow ? trend.Up_One : net < -TrendSlow ? trend.Down_One : null;
            if (sprite == row.ShownTrend && trend.targetImage.gameObject.activeSelf == (sprite != null))
            {
                return;
            }
            row.ShownTrend = sprite;
            trend.targetImage.gameObject.SetActive(sprite != null);
            trend.targetImage.sprite = sprite;
        }
    }

    /// <summary>The Details tab's immune system panel and the germ overlay's hover line.</summary>
    internal static class AbsorbedGermsUi
    {
        private static int hoverDisease = -1;
        private static int hoverRate = -1;
        private static string hoverText;

        /// <summary>
        /// Rewrites each tracked germ's line: its threshold instead of the game's contraction chance, under the title
        /// "Immune System" (the game's "Contraction Rates" no longer describes it); the game's title is back when off.
        /// </summary>
        internal static void RefreshImmunePanel(CollapsibleDetailContentPanel panel, GameObject target)
        {
            if (!GermsAbsorbed.On)
            {
                if (panel.HeaderLabel.text == T.ImmuneTitle)
                {
                    panel.SetTitle(STRINGS.UI.DETAILTABS.DISEASE.CONTRACTION_RATES);
                }
                return;
            }
            if (panel.HeaderLabel.text != T.ImmuneTitle)
            {
                panel.SetTitle(T.ImmuneTitle);
            }
            AbsorbedGerms germs = target != null ? target.GetComponent<AbsorbedGerms>() : null;
            if (germs == null)
            {
                return;
            }
            List<AbsorbedGerm> all = AbsorbedGermRules.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (!panel.labels.TryGetValue(all[i].ImmuneLabelKey, out var label))
                {
                    continue;
                }
                string text = germs.ImmuneText(all[i], out string tooltip);
                if (text.Length > 0)
                {
                    label.obj.label.text = text;
                    label.obj.toolTip.toolTip = tooltip;
                }
            }
        }

        /// <summary>
        /// Under the germ line of a breathable cell in the germ overlay: what a Duplicant breathing there absorbs a second
        /// at the colony's level, before Germ Resistance.
        /// </summary>
        internal static void DrawInhaled(SelectToolHoverTextCard card, int cell)
        {
            if (!GermsAbsorbed.On || !Grid.IsValidCell(cell) || SimDebugView.Instance.GetMode() != OverlayModes.Disease.ID)
            {
                return;
            }
            Element element = Grid.Element[cell];
            float mass = Grid.Mass[cell];
            if (element == null || !element.IsGas || !element.HasTag(GameTags.Breathable) || mass <= 0f)
            {
                return;
            }
            byte disease = Grid.DiseaseIdx[cell];
            AbsorbedGerm germ = AbsorbedGermRules.ForIndex(disease);
            if (germ == null || !germ.Inhaled)
            {
                return;
            }
            float perKg = Grid.DiseaseCount[cell] / mass - germ.FloorPerKg(GermDifficulty.Level);
            int rate = Mathf.RoundToInt(Mathf.Max(0f, perKg) * AbsorbedGermRules.BaseBreathPerSecond);
            if (disease != hoverDisease || rate != hoverRate || hoverText == null)
            {
                hoverDisease = disease;
                hoverRate = rate;
                hoverText = string.Format(T.Inhaled, rate);
            }
            HoverTextDrawer drawer = HoverTextScreen.Instance.drawer;
            drawer.NewLine();
            drawer.DrawIcon(card.iconDash);
            drawer.DrawText(hoverText, card.Styles_BodyText.Standard);
        }

        internal static void Forget()
        {
            hoverText = null;
        }
    }
}
