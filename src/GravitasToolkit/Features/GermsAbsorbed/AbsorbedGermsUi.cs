using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The "Absorbed Slimelung: 74k / 120k" rows of the Condition panel, one per tracked germ, after Absorbed Rad Dose (or
    /// the last amount when radiation is off), in the panel's own text size: values are short, the tooltip has them in
    /// full. Made from the panel's own line prefab when the panel is built; hidden below 1 germ, while the feature is off
    /// and for anything but a Duplicant. Text set only when a shown figure changes; tooltip from
    /// <see cref="AbsorbedGerms.Tooltip"/>.
    /// </summary>
    internal sealed class AbsorbedVitalsRows : MonoBehaviour
    {
        private const string IconSprite = "ui_icon_immunelevel";
        private const float TrendFast = 50f;
        private const float TrendSlow = 0.5f;

        private sealed class Row
        {
            public GameObject Go;
            public LocText Text;
            public ValueTrendImageToggle Trend;
            public int ShownAmount = -1;
            public int ShownThreshold = -1;
            public Sprite ShownTrend;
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
                rows.Add(new Row
                {
                    Go = go,
                    Text = go.GetComponentInChildren<LocText>(),
                    Trend = go.GetComponentInChildren<ValueTrendImageToggle>(),
                });
                go.SetActive(false);
            }
        }

        /// <summary>Called with the panel's own refresh (every frame while the Details screen shows the target).</summary>
        internal void Refresh(GameObject selected)
        {
            target = GermsAbsorbed.On && selected != null ? selected.GetComponent<AbsorbedGerms>() : null;
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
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
                int threshold = (int)target.Threshold(germ);
                if (shown != row.ShownAmount || threshold != row.ShownThreshold)
                {
                    row.ShownAmount = shown;
                    row.ShownThreshold = threshold;
                    row.Text.SetText(threshold > 0
                        ? string.Format(T.RowValue, target.RowName(germ), AbsorbedGerms.Short(shown), AbsorbedGerms.Short(threshold))
                        : string.Format(T.RowValueNoThreshold, target.RowName(germ), AbsorbedGerms.Short(shown)));
                }
                SetTrend(row, target.NetRate(germ));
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
        private static GermLevel hoverLevel;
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
        /// at the colony's level, before Germ Resistance, and when a Duplicant starting from none who stays there would
        /// pass the level's threshold (not shown when clearance keeps it below).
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
            if (germ == null || !germ.Inhaled || !germ.TrackedAt(GermDifficulty.Level))
            {
                return;
            }
            float perKg = Grid.DiseaseCount[cell] / mass - germ.FloorPerKg(GermDifficulty.Level);
            int rate = Mathf.RoundToInt(Mathf.Max(0f, perKg) * AbsorbedGermRules.BaseBreathPerSecond);
            GermLevel level = GermDifficulty.Level;
            if (disease != hoverDisease || rate != hoverRate || level != hoverLevel || hoverText == null)
            {
                hoverDisease = disease;
                hoverRate = rate;
                hoverLevel = level;
                float seconds = SecondsToSick(germ, level, rate);
                hoverText = seconds > 0f ? string.Format(T.InhaledSick, rate, GameUtil.GetFormattedCycles(seconds)) : string.Format(T.Inhaled, rate);
            }
            HoverTextDrawer drawer = HoverTextScreen.Instance.drawer;
            drawer.NewLine();
            drawer.DrawIcon(card.iconDash);
            drawer.DrawText(hoverText, card.Styles_BodyText.Standard);
        }

        /// <summary>
        /// Seconds for a Duplicant at 0 to reach the threshold breathing <paramref name="rate"/> germs a second all the time,
        /// awake clearance included; 0 when it never does. At Default a cycle's intake stops at its limit, so the count is
        /// then in whole cycles.
        /// </summary>
        internal static float SecondsToSick(AbsorbedGerm germ, GermLevel level, float rate)
        {
            float threshold = germ.Threshold(level);
            if (rate <= 0f || threshold <= 0f || germ.Sickness == null)
            {
                return 0f;
            }
            float clearance = AbsorbedGermRules.ClearancePerCycle / Constants.SECONDS_PER_CYCLE;
            float limit = germ.CycleLimit(level);
            float perCycle = rate * Constants.SECONDS_PER_CYCLE;
            if (perCycle > limit && threshold > limit)
            {
                // Limited: the cycle's dose comes in, then the rest of the cycle only clears (about q a cycle).
                float q = 1f - Mathf.Exp(-AbsorbedGermRules.ClearancePerCycle);
                float left = 1f - threshold * q / limit;
                return left <= 0f ? 0f : Mathf.Ceil(Mathf.Log(left) / Mathf.Log(1f - q)) * Constants.SECONDS_PER_CYCLE;
            }
            float steady = 1f - threshold * clearance / rate;
            return steady <= 0f ? 0f : -Mathf.Log(steady) / clearance;
        }

        internal static void Forget()
        {
            hoverText = null;
        }
    }
}
