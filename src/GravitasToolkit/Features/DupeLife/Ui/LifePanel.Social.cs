using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Life;
using GravitasToolkit.Features.DupeLife.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>The Relationships and Lately sections of the Life tab.</summary>
    internal sealed partial class LifePanel
    {
        internal enum Filter
        {
            Ties,
            All,
            Closest,
            Worst,
        }

        /// <summary>Cards shown before "Show all".</summary>
        private const int CardsFolded = 3;
        private const int StoryLines = 4;

        internal Filter filter = Filter.Ties;
        internal bool showAll;
        private readonly LocText[] filterLabels = new LocText[4];
        private readonly Image[] filterBoxes = new Image[4];
        internal GameObject bedLine;
        private LocText bedLabel;
        private Transform cardsParent;
        internal readonly List<RelCard> cards = new List<RelCard>();
        internal LocText moreLabel;
        internal LocText noOneLabel;
        private readonly List<PairData> listed = new List<PairData>();
        private Dictionary<int, MinionIdentity> live;

        // Lately
        internal readonly LocText[] factText = new LocText[4];
        private readonly LocText[] factWhen = new LocText[4];
        private Transform storyParent;
        internal readonly List<LocText> storyText = new List<LocText>();
        private readonly List<LocText> storyCycle = new List<LocText>();
        internal LocText latelyEmpty;

        private void BuildRelationships(Transform body)
        {
            HorizontalLayoutGroup filters = UiBits.Row(body, "Filters", 2f);
            string[] names = { LifeText.FilterTies, LifeText.FilterAll, LifeText.FilterClosest, LifeText.FilterWorst };
            for (int i = 0; i < names.Length; i++)
            {
                Filter f = (Filter)i;
                filterLabels[i] = UiBits.TextButton(filters.transform, names[i], UiBits.Hex(0xe4e4e4), UiBits.Hex(0x444444), 0.85f, () =>
                {
                    filter = f;
                    showAll = false;
                    if (Shown != null)
                    {
                        FillRelationships(Shown);
                    }
                }, out filterBoxes[i]);
                LayoutGroup g = filterBoxes[i].GetComponent<LayoutGroup>();
                g.padding = new RectOffset(6, 6, 0, 1);
            }

            HorizontalLayoutGroup bed = UiBits.Row(body, "Bed", 4f);
            bedLine = bed.gameObject;
            Sprite bedSprite = BedSprite();
            if (bedSprite != null)
            {
                Image icon = UiBits.Box(bed.transform, "Icon", Color.white);
                icon.sprite = bedSprite;
                icon.preserveAspect = true;
                UiBits.Size(icon, 16f, 12f);
            }
            bedLabel = UiBits.Label(bed.transform, "Label", 0.9f, UiBits.Hex(0x555555));
            UiBits.Size(bedLabel, flexWidth: 1f);
            UiBits.Tip(bed.gameObject, () => LifeText.SharesBedTooltip);

            VerticalLayoutGroup list = UiBits.Column(body, "Cards", 3f);
            cardsParent = list.transform;
            noOneLabel = UiBits.Label(body, "NoOne", 0.95f, UiBits.Dim);
            UiBits.SetText(noOneLabel, LifeText.NoOneKnown);
            UiBits.Tip(noOneLabel.gameObject, () => LifeText.NoOneKnownTooltip);
            moreLabel = UiBits.Label(body, "More", 0.95f, UiBits.Plum, align: TextAlignmentOptions.Center);
            moreLabel.raycastTarget = true;
            UiBits.Click(moreLabel, () =>
            {
                showAll = !showAll;
                if (Shown != null)
                {
                    FillRelationships(Shown);
                }
            });
        }

        private static Sprite BedSprite()
        {
            GameObject prefab = Assets.TryGetPrefab("LuxuryBed");
            return prefab != null ? Def.GetUISprite(prefab).first : null;
        }

        private void FillRelationships(MinionIdentity minion)
        {
            SocialLedger ledger = SocialLedger.Instance;
            bool on = SocialLedger.Running && ledger != null;
            relSection.SetActive(on);
            if (!on)
            {
                return;
            }
            int id = SocialLedger.IdOf(minion);
            live = SocialLedger.LiveById();
            List<PairData> mine = ledger.PairsOf(id);
            int known = 0;
            listed.Clear();
            foreach (PairData p in mine)
            {
                if (!live.ContainsKey(p.Other(id)))
                {
                    continue;
                }
                known++;
                bool take = filter == Filter.All || (filter == Filter.Ties && p.Tie != Tie.None)
                    || (filter == Filter.Closest && p.Bond > 0f) || (filter == Filter.Worst && p.Bond < 0f);
                if (take)
                {
                    listed.Add(p);
                }
            }
            switch (filter)
            {
                case Filter.Ties:
                    listed.Sort((x, y) => x.Tie != y.Tie ? LifeLook.TieOrder(x.Tie).CompareTo(LifeLook.TieOrder(y.Tie)) : Mathf.Abs(y.Bond).CompareTo(Mathf.Abs(x.Bond)));
                    break;
                case Filter.Closest:
                    listed.Sort((x, y) => y.Bond.CompareTo(x.Bond));
                    break;
                case Filter.Worst:
                    listed.Sort((x, y) => x.Bond.CompareTo(y.Bond));
                    break;
            }
            relSection.SetTitle(known > 0 ? LifeText.SectionRelationships + "  <size=75%>" + string.Format(LifeText.Known, known) + "</size>" : (string)LifeText.SectionRelationships);
            for (int i = 0; i < filterLabels.Length; i++)
            {
                bool sel = (int)filter == i;
                filterBoxes[i].color = sel ? UiBits.Plum : UiBits.Hex(0xe4e4e4);
                filterLabels[i].color = sel ? Color.white : UiBits.Hex(0x444444);
            }

            MinionIdentity bedPartner = LifeLook.BedPartner(minion);
            UiBits.SetActive(bedLine.transform, bedPartner != null);
            if (bedPartner != null)
            {
                UiBits.SetText(bedLabel, string.Format(LifeText.SharesBed, UiBits.Coloured("<b>" + bedPartner.GetProperName() + "</b>", UiBits.NameBlue)));
            }

            int count = showAll ? listed.Count : Mathf.Min(CardsFolded, listed.Count);
            for (int i = 0; i < count; i++)
            {
                Card(i).Fill(listed[i], minion, live[listed[i].Other(id)], live);
            }
            UiBits.HideFrom(cardsParent, count);
            UiBits.SetActive(noOneLabel, known == 0);
            bool more = listed.Count > CardsFolded;
            UiBits.SetActive(moreLabel, more);
            if (more)
            {
                UiBits.SetText(moreLabel, showAll ? (string)LifeText.ShowFewer : string.Format(LifeText.ShowAll, listed.Count));
            }
        }

        private RelCard Card(int index)
        {
            while (cards.Count <= index)
            {
                cards.Add(new RelCard(cardsParent, cards.Count, this));
            }
            UiBits.SetActive(cards[index].Root.transform, true);
            return cards[index];
        }

        /// <summary>One person this Duplicant knows: portrait, name, tie, friendship and the strongest memories.</summary>
        internal sealed class RelCard
        {
            public readonly GameObject Root;
            private readonly CrewPortrait portrait;
            public readonly LocText Name;
            public readonly LocText Tag;
            private readonly Image tagBox;
            private readonly UiBar bar;
            public readonly LocText Value;
            public readonly LocText Memories;
            private PairData pair;
            private MinionIdentity self;
            public MinionIdentity Other { get; private set; }

            public RelCard(Transform parent, int index, LifePanel panel)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, "Card" + index, 6f);
                UiBits.Pad(row, 4, 4, 3, 3);
                row.gameObject.AddComponent<CanvasRenderer>();
                row.gameObject.AddComponent<Image>().color = UiBits.CardBack;
                Root = row.gameObject;
                // Wider than the head: hats and helmets reach about a third of the head's width past each side.
                portrait = ColonyLifeScreen.Portrait(row.transform, null, 40f, 28f);
                VerticalLayoutGroup col = UiBits.Column(row.transform, "Text", 1f);
                UiBits.Size(col, flexWidth: 1f);
                HorizontalLayoutGroup top = UiBits.Row(col.transform, "Top", 4f);
                Name = UiBits.Label(top.transform, "Name", 1f, UiBits.NameBlue, bold: true);
                UiBits.Size(Name, flexWidth: 1f);
                Tag = LifePanel.Tag(top.transform, "Tag", "", Color.white, UiBits.Strong);
                tagBox = Tag.transform.parent.GetComponent<Image>();
                HorizontalLayoutGroup barRow = UiBits.Row(col.transform, "Friendship", 4f);
                LocText label = UiBits.Label(barRow.transform, "Label", 0.8f, UiBits.Hex(0x777777));
                UiBits.SetText(label, LifeText.Friendship);
                UiBits.Size(label, 50f);
                bar = new UiBar(barRow.transform, "Bar", 7f, UiBits.BarBack);
                bar.Mark(0, 0.5f, UiBits.Hex(0x8a8a8a), 1f, 1f);
                Value = UiBits.Label(barRow.transform, "Value", 0.8f, UiBits.Strong, bold: true, align: TextAlignmentOptions.Right);
                UiBits.Size(Value, 24f);
                Memories = UiBits.Label(col.transform, "Memories", 0.8f, UiBits.Hex(0x666666));
                UiBits.Tip(Root, () => pair != null && self != null && Other != null && panel.live != null ? LifeLook.PairTooltip(pair, self, Other, panel.live) : "");
            }

            public void Fill(PairData p, MinionIdentity self, MinionIdentity other, Dictionary<int, MinionIdentity> live)
            {
                pair = p;
                this.self = self;
                if (Other != other && portrait != null)
                {
                    portrait.SetIdentityObject(other, false);
                    portrait.ForceRefresh();
                }
                Other = other;
                UiBits.SetText(Name, other.GetProperName());
                bool tie = p.Tie != Tie.None;
                UiBits.SetActive(tagBox, tie);
                if (tie)
                {
                    UiBits.SetText(Tag, LifeLook.TagText(p.Tie));
                    switch (p.Tie)
                    {
                        case Tie.Partner:
                            tagBox.color = UiBits.Hex(0xcfe2f5);
                            Tag.color = UiBits.Hex(0x24527f);
                            break;
                        case Tie.BestFriend:
                            tagBox.color = UiBits.Hex(0xf6e7b4);
                            Tag.color = UiBits.Hex(0x6b5210);
                            break;
                        case Tie.Friend:
                            tagBox.color = UiBits.Hex(0xdcefd4);
                            Tag.color = UiBits.Hex(0x2f6a20);
                            break;
                        default:
                            tagBox.color = UiBits.Hex(0xf6d4c9);
                            Tag.color = UiBits.Hex(0x8e3518);
                            break;
                    }
                }
                float bond = Mathf.Clamp(p.Bond, -100f, 100f);
                float end = 0.5f + bond / 200f;
                bar.Set(Mathf.Min(0.5f, end), Mathf.Max(0.5f, end), bond >= 0f ? UiBits.Good : UiBits.Bad);
                UiBits.SetText(Value, Mathf.RoundToInt(bond).ToString());
                float now = SocialLedger.Now;
                List<MemoryData> memories = LifeLook.Memories(p);
                string line = "";
                for (int i = 0; i < memories.Count && i < 2; i++)
                {
                    float v = memories[i].Current(now);
                    string mark = v >= 0f ? UiBits.Coloured("▲", UiBits.GoodText) : UiBits.Coloured("▼", UiBits.BadText);
                    line += (i > 0 ? " · " : "") + mark + " " + LifeLook.MemoryText(memories[i], self, other, live);
                }
                UiBits.SetActive(Memories, line.Length > 0);
                UiBits.SetText(Memories, line);
            }
        }

        // ---- Lately ----

        private void BuildLately(Transform body)
        {
            for (int i = 0; i < factText.Length; i++)
            {
                HorizontalLayoutGroup row = UiBits.Row(body, "Fact" + i, 6f);
                factText[i] = UiBits.Label(row.transform, "Text", 0.9f, UiBits.PanelText);
                UiBits.Size(factText[i], flexWidth: 1f);
                factWhen[i] = UiBits.Label(row.transform, "When", 0.9f, UiBits.Hex(0x888888), align: TextAlignmentOptions.Right);
            }
            latelyEmpty = UiBits.Label(body, "Empty", 0.9f, UiBits.Dim);
            UiBits.SetText(latelyEmpty, LifeText.NothingYet);
            Image rule = UiBits.Box(body, "Rule", UiBits.Rule);
            UiBits.Size(rule, height: 1f, flexWidth: 1f);
            VerticalLayoutGroup story = UiBits.Column(body, "Story", 1f);
            storyParent = story.transform;
        }

        private void FillLately(MinionIdentity minion)
        {
            bool facts = LifeRecord.Running && record != null;
            bool story = SocialLedger.Running && SocialLedger.Instance != null;
            latelySection.SetActive(facts || story);
            int shown = 0;
            if (facts)
            {
                if (!string.IsNullOrEmpty(record.LastMeal))
                {
                    Fact(shown++, string.Format(LifeText.LatelyAte, LifeLook.PrefabName(record.LastMeal)), record.LastMealAt);
                }
                if (!string.IsNullOrEmpty(record.LastBed))
                {
                    MinionIdentity with = LifeLook.BedPartner(minion);
                    string bed = LifeLook.PrefabName(record.LastBed);
                    Fact(shown++, with != null ? string.Format(LifeText.LatelySleptWith, bed, Blue(with.GetProperName())) : string.Format(LifeText.LatelySlept, bed),
                        record.LastSleepAt);
                }
                if (!string.IsNullOrEmpty(record.LastToilet))
                {
                    Fact(shown++, string.Format(LifeText.LatelyToilet, LifeLook.PrefabName(record.LastToilet)), record.LastToiletAt);
                }
                if (!string.IsNullOrEmpty(record.LastFun))
                {
                    Fact(shown++, string.Format(LifeText.LatelyFun, LifeLook.EffectName(record.LastFun)), record.LastFunAt);
                }
            }
            for (int i = shown; i < factText.Length; i++)
            {
                UiBits.SetActive(factText[i].transform.parent, false);
            }
            int lines = 0;
            if (story)
            {
                string name = minion.GetProperName();
                IReadOnlyList<LogEntry> log = SocialLedger.Instance.Log;
                for (int i = log.Count - 1; i >= 0 && lines < StoryLines; i--)
                {
                    LogEntry e = log[i];
                    if (e.Kind == LogKind.Moment || (e.NameA != name && e.NameB != name))
                    {
                        continue;
                    }
                    StoryLine(lines++, string.Format(LifeText.StoryCycle, e.Cycle + 1), e.Describe());
                }
            }
            UiBits.HideFrom(storyParent, lines);
            UiBits.SetActive(latelyEmpty, shown == 0 && lines == 0);
            UiBits.SetActive(storyParent.parent.Find("Rule"), shown > 0 && lines > 0);
        }

        private static string Blue(string name) => UiBits.Coloured("<b>" + name + "</b>", UiBits.NameBlue);

        private void Fact(int i, string text, float at)
        {
            UiBits.SetActive(factText[i].transform.parent, true);
            UiBits.SetText(factText[i], text);
            UiBits.SetText(factWhen[i], at >= 0f ? LifeLook.When(at) : "");
        }

        private void StoryLine(int i, string cycle, string text)
        {
            while (storyText.Count <= i)
            {
                HorizontalLayoutGroup row = UiBits.Row(storyParent, "Line" + storyText.Count, 4f, TextAnchor.UpperLeft);
                LocText c = UiBits.Label(row.transform, "Cycle", 0.9f, UiBits.Hex(0x999999));
                UiBits.Size(c, 38f);
                LocText t = UiBits.Label(row.transform, "Text", 0.9f, UiBits.PanelText, wrap: true);
                UiBits.Size(t, flexWidth: 1f);
                storyCycle.Add(c);
                storyText.Add(t);
            }
            UiBits.SetActive(storyText[i].transform.parent, true);
            UiBits.SetText(storyCycle[i], cycle);
            UiBits.SetText(storyText[i], text);
        }
    }
}
