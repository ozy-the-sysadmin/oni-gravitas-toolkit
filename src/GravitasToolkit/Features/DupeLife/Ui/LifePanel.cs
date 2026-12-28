using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Features.DupeLife.Life;
using Klei.AI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// The Life tab: five folding sections in the game's style. Morale &amp; Fulfilment (the game's morale, the two
    /// tracks with their level, trend, perks and waiting choice, today's gain and the last 20 cycles), Needs, Likes,
    /// Relationships and Lately. Each part shows only while its option is on; Dupe Life adds nothing to morale.
    /// Built once; a redraw only sets texts, bars and visibility. Tooltips are built when hovered.
    /// </summary>
    internal sealed partial class LifePanel : DupeTab
    {
        internal CollapsibleDetailContentPanel moraleSection;
        internal CollapsibleDetailContentPanel needsSection;
        internal CollapsibleDetailContentPanel likesSection;
        internal CollapsibleDetailContentPanel relSection;
        internal CollapsibleDetailContentPanel latelySection;

        /// <summary>The Duplicant shown (tooltips and buttons read it).</summary>
        internal MinionIdentity Shown { get; private set; }
        private LifeRecord record;

        // Morale & Fulfilment
        internal LocText moraleValue;
        private UiBar moraleBar;
        internal LocText moodLabel;
        internal GameObject fulfilmentBlock;
        internal LocText fulfilmentValue;
        internal GameObject thrivingTag;
        internal LocText noTracksLabel;
        internal readonly TrackView[] trackViews = new TrackView[2];
        internal GoldRow orphanGoldRow;
        internal LocText todayA;
        internal LocText todayB;
        private Image todayDotA;
        private Image todayDotB;
        internal GameObject historyRow;
        private LocText historyLabel;
        private UiLines spark;
        private int historyStamp = -1;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            moraleSection = CreateCollapsableSection(LifeText.SectionMoraleFulfilment);
            needsSection = CreateCollapsableSection(LifeText.SectionNeeds);
            likesSection = CreateCollapsableSection(LifeText.SectionLikes);
            relSection = CreateCollapsableSection(LifeText.SectionRelationships);
            latelySection = CreateCollapsableSection(LifeText.SectionLately);
            BuildMorale(Body(moraleSection));
            BuildNeeds(Body(needsSection));
            BuildLikes(Body(likesSection));
            BuildRelationships(Body(relSection));
            BuildLately(Body(latelySection));
        }

        /// <summary>The column our rows go in, inside a section's content (whose vanilla label rows stay unused).</summary>
        private static Transform Body(CollapsibleDetailContentPanel section)
        {
            if (section.Content.TryGetComponent(out VerticalLayoutGroup group))
            {
                group.childControlWidth = true;
                group.childForceExpandWidth = true;
            }
            VerticalLayoutGroup body = UiBits.Column(section.Content, "DupeLifeBody", 2f);
            UiBits.Pad(body, 2, 2, 2, 4);
            UiBits.Size(body, flexWidth: 1f);
            return body.transform;
        }

        protected override void Fill(MinionIdentity minion)
        {
            Shown = minion;
            record = LifeRecord.Of(minion);
            FillMorale(minion);
            FillNeeds(minion);
            FillLikes(minion);
            FillRelationships(minion);
            FillLately(minion);
        }

        // ---- Morale & Fulfilment ----

        private void BuildMorale(Transform body)
        {
            HorizontalLayoutGroup row = UiBits.Row(body, "Morale");
            LocText name = UiBits.Label(row.transform, "Name", 1f, UiBits.PanelText);
            UiBits.SetText(name, LifeText.Morale);
            UiBits.Size(name, flexWidth: 1f);
            moraleValue = UiBits.Label(row.transform, "Value", 1.25f, UiBits.Strong, bold: true, align: TextAlignmentOptions.Right);
            UiBits.Tip(row.gameObject, MoraleTooltip);
            moraleBar = new UiBar(body, "MoraleBar", 7f, UiBits.BarBack);
            moodLabel = UiBits.Label(body, "Mood", 1f, UiBits.PanelText);
            UiBits.Tip(moodLabel.gameObject, () => LifeText.MoodTooltip);

            VerticalLayoutGroup block = UiBits.Column(body, "Fulfilment", 2f);
            UiBits.Pad(block, 0, 0, 5, 0);
            fulfilmentBlock = block.gameObject;
            HorizontalLayoutGroup head = UiBits.Row(block.transform, "Head");
            LocText label = UiBits.Label(head.transform, "Name", 1f, UiBits.PanelText);
            UiBits.SetText(label, LifeText.Fulfilment);
            UiBits.Size(label, flexWidth: 1f);
            LocText tag = Tag(head.transform, "Thriving", LifeText.Thriving, UiBits.Hex(0xe5dcf3), UiBits.Hex(0x5b3f8c));
            thrivingTag = tag.transform.parent.gameObject;
            UiBits.Tip(thrivingTag, () => FulfilmentTooltip() + "\n\n" + LifeText.ThrivingTooltip);
            fulfilmentValue = UiBits.Label(head.transform, "Value", 1.25f, UiBits.Strong, bold: true, align: TextAlignmentOptions.Right);
            UiBits.Tip(fulfilmentValue.gameObject, FulfilmentTooltip);
            noTracksLabel = UiBits.Label(block.transform, "NoTracks", 0.9f, UiBits.Dim, wrap: true);
            for (int i = 0; i < trackViews.Length; i++)
            {
                bool first = i == 0;
                trackViews[i] = new TrackView(block.transform, "Track" + i, this,
                    () => record == null ? LifeTrack.None : first ? record.TrackA : record.TrackB);
            }
            orphanGoldRow = new GoldRow(block.transform, this);

            HorizontalLayoutGroup today = UiBits.Row(block.transform, "Today", 3f);
            LocText last = UiBits.Label(today.transform, "Last", 0.9f, UiBits.Dim);
            UiBits.SetText(last, string.Format(LifeText.LastCycles, LifeRecord.HistoryDays));
            UiBits.Size(last, flexWidth: 1f);
            LocText todayLabel = UiBits.Label(today.transform, "Label", 0.95f, UiBits.PanelText);
            UiBits.SetText(todayLabel, LifeText.Today);
            todayDotA = Dot(today.transform, "DotA");
            todayA = UiBits.Label(today.transform, "A", 0.95f, UiBits.PanelText, bold: true);
            todayDotB = Dot(today.transform, "DotB");
            todayB = UiBits.Label(today.transform, "B", 0.95f, UiBits.PanelText, bold: true);
            UiBits.Tip(today.gameObject, TodayTooltip);

            RectTransform chart = UiBits.Rect(block.transform, "History");
            UiBits.Size(chart, height: 30f, flexWidth: 1f);
            historyRow = chart.gameObject;
            chart.gameObject.AddComponent<CanvasRenderer>();
            spark = chart.gameObject.AddComponent<UiLines>();
            historyLabel = UiBits.Label(chart, "Empty", 0.85f, UiBits.Dim, align: TextAlignmentOptions.Center);
            UiBits.Span(historyLabel.rectTransform, 0f, 1f);
            UiBits.Tip(chart.gameObject, HistoryTooltip);
        }

        internal static Image Dot(Transform parent, string name)
        {
            Image dot = UiBits.Box(parent, name, UiBits.Dim);
            UiBits.Size(dot, 8f, 8f);
            return dot;
        }

        /// <summary>A small coloured tag: a box holding a label; the label is returned (its parent is the tag).</summary>
        internal static LocText Tag(Transform parent, string name, string text, Color back, Color colour)
        {
            HorizontalLayoutGroup tag = UiBits.Row(parent, name, 0f, TextAnchor.MiddleCenter);
            UiBits.Pad(tag, 5, 5, 0, 1);
            tag.gameObject.AddComponent<CanvasRenderer>();
            tag.gameObject.AddComponent<Image>().color = back;
            LocText label = UiBits.Label(tag.transform, "Label", 0.8f, colour, bold: true);
            UiBits.SetText(label, text);
            return label;
        }

        private void FillMorale(MinionIdentity minion)
        {
            Attributes attributes = minion.GetAttributes();
            AttributeInstance have = attributes.Get(Db.Get().Attributes.QualityOfLife);
            AttributeInstance want = attributes.Get(Db.Get().Attributes.QualityOfLifeExpectation);
            float h = have != null ? have.GetTotalValue() : 0f, w = want != null ? want.GetTotalValue() : 0f;
            UiBits.SetText(moraleValue, string.Format(LifeText.Slash, Mathf.RoundToInt(h), Mathf.RoundToInt(w)));
            float scale = Mathf.Max(10f, Mathf.Max(h, w) * 1.3f);
            moraleBar.Set(0f, h / scale, h >= w ? UiBits.Good : h >= w - 3f ? UiBits.Mid : UiBits.Bad);
            moraleBar.Mark(0, w / scale, UiBits.Tick, 2f, 3f);
            UiBits.SetText(moodLabel, string.Format(LifeText.MoodRow, LifeLook.Mood(minion)));
            moraleSection.SetActive(true);

            bool on = LifeOptions.Fulfilment && record != null;
            moraleSection.SetTitle(on ? LifeText.SectionMoraleFulfilment : LifeText.SectionMorale);
            UiBits.SetActive(fulfilmentBlock.transform, on);
            if (!on)
            {
                return;
            }
            LifeTrack a = record.TrackA, b = record.TrackB;
            bool tracks = LifeTracks.Valid(a) && LifeTracks.Valid(b);
            UiBits.SetActive(noTracksLabel, !tracks);
            UiBits.SetText(noTracksLabel, LifeText.NoTracksYet);
            UiBits.SetActive(thrivingTag.transform, record.Thriving);
            float average = tracks ? (record.TrackValue(a) + record.TrackValue(b)) / 2f : 0f;
            UiBits.SetText(fulfilmentValue, tracks ? Mathf.RoundToInt(average).ToString() : (string)LifeText.NeedNone);
            bool pendingShown = false;
            foreach (TrackView view in trackViews)
            {
                view.Fill(record, tracks);
                pendingShown |= view.ShowsPending;
            }
            LifeTrack pending = record.PendingTrack;
            orphanGoldRow.Fill(!pendingShown && pending != LifeTrack.None, pending, record.PendingMilestone);

            UiBits.SetActive(todayA.transform.parent, tracks);
            UiBits.SetActive(historyRow.transform, tracks);
            if (!tracks)
            {
                return;
            }
            todayDotA.color = LifeLook.TrackColour(a);
            todayDotB.color = LifeLook.TrackColour(b);
            SetGain(todayA, record.TodayGain(a));
            SetGain(todayB, record.TodayGain(b));
            FillHistory(a, b);
        }

        private static void SetGain(LocText label, float gain)
        {
            label.color = gain > 0f ? UiBits.GoodText : gain < 0f ? UiBits.BadText : UiBits.PanelText;
            UiBits.SetText(label, UiBits.Signed(gain, "0.#"));
        }

        private void FillHistory(LifeTrack a, LifeTrack b)
        {
            IReadOnlyList<float> log = record.TrackLog;
            int days = log.Count / LifeTracks.Count;
            UiBits.SetActive(historyLabel, days < 2);
            UiBits.SetText(historyLabel, days < 2 ? (string)LifeText.HistoryEmpty : "");
            int stamp = HistoryStamp(days, a, b);
            if (stamp == historyStamp)
            {
                return;
            }
            historyStamp = stamp;
            spark.Clear();
            spark.Add(new[] { new Vector2(0f, 0.5f), new Vector2(1f, 0.5f) }, UiBits.Guide);
            if (days < 2)
            {
                return;
            }
            spark.Add(Points(log, days, a, record.TrackValue(a)), LifeLook.TrackColour(a));
            spark.Add(Points(log, days, b, record.TrackValue(b)), LifeLook.TrackColour(b));
        }

        /// <summary>Changes when the chart would: another Duplicant, another day closed, other tracks.</summary>
        private int HistoryStamp(int days, LifeTrack a, LifeTrack b) =>
            ((((Shown.GetInstanceID() * 31) + record.Day) * 31 + days) * 64 + (int)a * 8 + (int)b) * 10201
            + Mathf.RoundToInt(record.TrackValue(a)) * 101 + Mathf.RoundToInt(record.TrackValue(b));

        /// <summary>The closed days of the log, then the value now as the last point.</summary>
        private static Vector2[] Points(IReadOnlyList<float> log, int days, LifeTrack t, float now)
        {
            Vector2[] pts = new Vector2[days + 1];
            for (int d = 0; d <= days; d++)
            {
                float v = d < days ? log[d * LifeTracks.Count + (int)t] : now;
                // A small margin top and bottom keeps a line at 0 or 100 visible.
                pts[d] = new Vector2(d / (float)days, 0.05f + 0.9f * v / LifeRecord.TrackMax);
            }
            return pts;
        }

        // ---- Tooltips (built when hovered) ----

        private string MoraleTooltip()
        {
            if (Shown == null)
            {
                return "";
            }
            Attributes attributes = Shown.GetAttributes();
            AttributeInstance have = attributes.Get(Db.Get().Attributes.QualityOfLife);
            AttributeInstance want = attributes.Get(Db.Get().Attributes.QualityOfLifeExpectation);
            if (have == null || want == null)
            {
                return "";
            }
            return string.Format(LifeText.MoraleTooltip, Mathf.RoundToInt(have.GetTotalValue()), Mathf.RoundToInt(want.GetTotalValue()))
                + "\n\n" + have.GetAttributeValueTooltip();
        }

        private string FulfilmentTooltip()
        {
            if (record == null || !LifeTracks.Valid(record.TrackA) || !LifeTracks.Valid(record.TrackB))
            {
                return LifeText.NoTracksYet;
            }
            float a = record.TrackValue(record.TrackA), b = record.TrackValue(record.TrackB);
            return string.Format(LifeText.FulfilmentTooltip, Mathf.RoundToInt(a), Mathf.RoundToInt(b), Mathf.RoundToInt((a + b) / 2f));
        }

        internal string TodayTooltip()
        {
            if (record == null)
            {
                return "";
            }
            LifeTrack a = record.TrackA, b = record.TrackB;
            StringBuilder sb = new StringBuilder(LifeText.TodayTooltipHead);
            LifeEvent? peeve = record.PetPeeve;
            bool fedA = false, fedB = false;
            foreach (int k in record.TodayRaw)
            {
                LifeEvent e = (LifeEvent)k;
                float v = LifeEvents.Value(e);
                string what = LifeEvents.Describe(e);
                sb.Append('\n');
                if (v < 0f)
                {
                    bool isPeeve = peeve.HasValue && peeve.Value == e;
                    string amount = STRINGS.UI.FormatAsNegativeModifier(UiBits.Signed(v * LifeRecord.BadShare * (isPeeve ? 2f : 1f), "0.#"));
                    sb.Append(string.Format(isPeeve ? LifeText.TodayPeeve : LifeText.TodayGood, what, LifeTracks.Name(b), amount));
                }
                else if (LifeEvents.IsLike(e))
                {
                    sb.Append(string.Format(LifeText.TodayBoth, what, STRINGS.UI.FormatAsPositiveModifier(UiBits.Signed(v * LifeRecord.LikeShare, "0.#"))));
                    fedA = fedB = true;
                }
                else
                {
                    LifeTrack t = record.TrackFed(e);
                    if (record.Follows(t))
                    {
                        sb.Append(string.Format(LifeText.TodayGood, what, LifeTracks.Name(t), STRINGS.UI.FormatAsPositiveModifier(UiBits.Signed(v, "0.#"))));
                        fedA |= t == a;
                        fedB |= t == b;
                    }
                    else
                    {
                        sb.Append(string.Format(LifeText.TodayOther, what, LifeTracks.Name(t)));
                    }
                }
            }
            if (record.TodayRaw.Count == 0)
            {
                sb.Append('\n').Append(LifeText.TodayEmpty);
            }
            if (!fedA && LifeTracks.Valid(a))
            {
                sb.Append('\n').Append(string.Format(LifeText.TodayNothing, LifeTracks.Name(a)));
            }
            if (!fedB && LifeTracks.Valid(b))
            {
                sb.Append('\n').Append(string.Format(LifeText.TodayNothing, LifeTracks.Name(b)));
            }
            return sb.ToString();
        }

        private string HistoryTooltip()
        {
            if (record == null)
            {
                return "";
            }
            int days = record.TrackLog.Count / LifeTracks.Count;
            if (days < 2)
            {
                return LifeText.HistoryEmpty;
            }
            LifeTrack a = record.TrackA, b = record.TrackB;
            LifeLook.Trend(record, a, out float a0, out float a1);
            LifeLook.Trend(record, b, out float b0, out float b1);
            int end = record.Day;
            return string.Format(LifeText.HistoryTooltip, end - days + 1, end,
                UiBits.Coloured(LifeTracks.Name(a), LifeLook.TrackColour(a)), Mathf.RoundToInt(a0), Mathf.RoundToInt(a1),
                UiBits.Coloured(LifeTracks.Name(b), LifeLook.TrackColour(b)), Mathf.RoundToInt(b0), Mathf.RoundToInt(b1));
        }

        internal void OpenChoice()
        {
            if (Shown != null && !PcHud.PcPerks.Toggle(Shown))
            {
                PerkWindow.Open(Shown);
            }
        }

        /// <summary>One followed track: name, trend, value, the meter with its three levels, a waiting choice, the perks.</summary>
        internal sealed class TrackView
        {
            private readonly LifePanel panel;
            private readonly System.Func<LifeTrack> which;
            public readonly GameObject Root;
            private readonly Image dot;
            public readonly LocText Name;
            public readonly LocText Arrow;
            public readonly LocText Value;
            private readonly UiBar meter;
            private readonly LocText[] levelLabels = new LocText[3];
            public readonly GoldRow Gold;
            private readonly Transform chips;
            public readonly List<LocText> ChipLabels = new List<LocText>();
            private LifeTrack track = LifeTrack.None;

            public bool ShowsPending => Gold.Shown;

            public LifeTrack Track => track;

            public TrackView(Transform parent, string name, LifePanel panel, System.Func<LifeTrack> which)
            {
                this.panel = panel;
                this.which = which;
                VerticalLayoutGroup col = UiBits.Column(parent, name, 1f);
                UiBits.Pad(col, 0, 0, 3, 0);
                Root = col.gameObject;
                HorizontalLayoutGroup head = UiBits.Row(col.transform, "Head", 3f);
                dot = Dot(head.transform, "Dot");
                Name = UiBits.Label(head.transform, "Name", 1f, UiBits.Strong, bold: true);
                UiBits.Size(Name, flexWidth: 1f);
                UiBits.Tip(Name.gameObject, () => LifeTracks.Valid(track) ? LifeLook.TrackTooltip(track) : "");
                Arrow = UiBits.Label(head.transform, "Arrow", 0.8f, UiBits.GoodText);
                UiBits.Tip(Arrow.gameObject, () => panel.record != null && LifeTracks.Valid(track) ? LifeLook.TrendTooltip(panel.record, track) : "");
                Value = UiBits.Label(head.transform, "Value", 1.25f, UiBits.Strong, bold: true, align: TextAlignmentOptions.Right);

                RectTransform meterBox = UiBits.Rect(col.transform, "Meter");
                UiBits.Size(meterBox, height: 20f, flexWidth: 1f);
                Image back = UiBits.Box(meterBox, "Back", UiBits.BarBack);
                RectTransform brt = back.rectTransform;
                brt.anchorMin = new Vector2(0f, 1f);
                brt.anchorMax = new Vector2(1f, 1f);
                brt.offsetMin = new Vector2(0f, -9f);
                brt.offsetMax = new Vector2(0f, -2f);
                meter = new UiBar(back);
                for (int i = 0; i < levelLabels.Length; i++)
                {
                    LocText l = UiBits.Label(meterBox, "Level" + i, 0.7f, UiBits.Dim, align: TextAlignmentOptions.Center);
                    RectTransform rt = l.rectTransform;
                    float at = LifeRecord.Milestones[i] / LifeRecord.TrackMax;
                    rt.anchorMin = new Vector2(at, 0f);
                    rt.anchorMax = new Vector2(at, 0f);
                    rt.pivot = new Vector2(i == levelLabels.Length - 1 ? 1f : 0.5f, 0f);
                    rt.sizeDelta = new Vector2(26f, 11f);
                    rt.anchoredPosition = Vector2.zero;
                    if (i == levelLabels.Length - 1)
                    {
                        l.alignment = TextAlignmentOptions.Right;
                    }
                    UiBits.SetText(l, LifeRecord.Milestones[i].ToString());
                    levelLabels[i] = l;
                }
                Gold = new GoldRow(col.transform, panel);
                HorizontalLayoutGroup chipRow = UiBits.Row(col.transform, "Perks", 3f);
                chips = chipRow.transform;
            }

            public void Fill(LifeRecord r, bool tracks)
            {
                track = which();
                bool on = tracks && LifeTracks.Valid(track);
                UiBits.SetActive(Root.transform, on);
                if (!on)
                {
                    Gold.Fill(false, LifeTrack.None, 0);
                    return;
                }
                Color colour = LifeLook.TrackColour(track);
                dot.color = colour;
                UiBits.SetText(Name, LifeTracks.Name(track));
                float value = r.TrackValue(track);
                UiBits.SetText(Value, Mathf.RoundToInt(value).ToString());
                LifeLook.Trend(r, track, out float first, out float last);
                int diff = Mathf.RoundToInt(last) - Mathf.RoundToInt(first);
                UiBits.SetText(Arrow, diff > 0 ? "▲" : diff < 0 ? "▼" : "");
                Arrow.color = diff >= 0 ? UiBits.GoodText : UiBits.BadText;
                meter.Set(0f, value / LifeRecord.TrackMax, colour);
                for (int i = 0; i < levelLabels.Length; i++)
                {
                    bool got = r.LevelHeld(track, i);
                    float at = LifeRecord.Milestones[i] / LifeRecord.TrackMax;
                    meter.Mark(i, i == levelLabels.Length - 1 ? 0.995f : at, got ? UiBits.Gold : UiBits.Tick, 2f, 2f);
                    levelLabels[i].color = got ? UiBits.Gold : UiBits.Dim;
                    levelLabels[i].fontStyle = got ? FontStyles.Bold : FontStyles.Normal;
                }
                Gold.Fill(r.PendingTrack == track, track, r.PendingMilestone);
                int shown = 0;
                for (int i = 0; i < LifeRecord.Milestones.Length; i++)
                {
                    LifePerks.Perk perk = LifePerks.Find(r.ChosenPerk(track, i));
                    if (perk == null)
                    {
                        continue;
                    }
                    LocText chip = Chip(shown++);
                    UiBits.SetText(chip, perk.Name());
                    bool held = r.HoldsPerk(track, i);
                    chip.transform.parent.GetComponent<Image>().color = held ? Color.Lerp(colour, Color.white, 0.82f) : UiBits.Hex(0xeeeeee);
                    chip.color = held ? Color.Lerp(colour, Color.black, 0.45f) : UiBits.Dim;
                    int level = i;
                    LifeTrack t = track;
                    chip.transform.parent.GetComponent<ToolTip>().OnToolTip = () => panel.record != null ? LifeLook.PerkTooltip(panel.record, t, level) : "";
                }
                UiBits.SetActive(chips, shown > 0);
                UiBits.HideFrom(chips, shown);
            }

            private LocText Chip(int index)
            {
                while (ChipLabels.Count <= index)
                {
                    LocText label = Tag(chips, "Perk" + ChipLabels.Count, "", Color.white, UiBits.Strong);
                    label.fontStyle = FontStyles.Normal;
                    UiBits.Tip(label.transform.parent.gameObject, () => "");
                    ChipLabels.Add(label);
                }
                UiBits.SetActive(ChipLabels[index].transform.parent, true);
                return ChipLabels[index];
            }
        }

        /// <summary>The gold "Craft 66: choose a perk" row with its Choose button.</summary>
        internal sealed class GoldRow
        {
            public readonly GameObject Root;
            public readonly LocText Label;
            public readonly Button Button;

            public bool Shown => Root.activeSelf;

            public GoldRow(Transform parent, LifePanel panel)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, "Choose", 4f);
                UiBits.Pad(row, 6, 3, 2, 2);
                row.gameObject.AddComponent<CanvasRenderer>();
                row.gameObject.AddComponent<Image>().color = UiBits.GoldBack;
                Outline line = row.gameObject.AddComponent<Outline>();
                line.effectColor = UiBits.GoldLine;
                line.effectDistance = new Vector2(1f, -1f);
                Root = row.gameObject;
                Label = UiBits.Label(row.transform, "Label", 0.95f, UiBits.GoldText);
                UiBits.Size(Label, flexWidth: 1f);
                UiBits.TextButton(row.transform, LifeText.ChooseButton, UiBits.Plum, Color.white, 0.9f, panel.OpenChoice, out Image box);
                Button = box.GetComponent<Button>();
                Root.SetActive(false);
            }

            public void Fill(bool on, LifeTrack track, int level)
            {
                UiBits.SetActive(Root.transform, on);
                if (on)
                {
                    UiBits.SetText(Label, string.Format(LifeText.ChooseRow, LifeTracks.Name(track), level));
                }
            }
        }
    }
}
