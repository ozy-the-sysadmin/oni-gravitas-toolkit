using System.Collections.Generic;
using GravitasToolkit.Features.DupeLife.Social;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>The Chronicle and Relationships pages of the colony screen, and the chronicle lines shared with Overview.</summary>
    internal sealed partial class ColonyLifeScreen
    {
        private Pool<ChronLine> chronicleLines;
        internal LocText chronicleEmpty;
        private Pool<TieLine> tieLines;
        internal LocText tiesEmpty;
        private readonly List<PairData> ties = new List<PairData>();

        private GameObject BuildChronicle(Transform parent)
        {
            VerticalLayoutGroup page = UiBits.Column(parent, "Chronicle", 2f);
            UiBits.Pad(page, 12, 12, 8, 12);
            VerticalLayoutGroup list = UiBits.Column(page.transform, "Lines", 1f);
            chronicleLines = new Pool<ChronLine>(list.transform, (p, i) => new ChronLine(p, i), l => l.Root);
            chronicleEmpty = UiBits.Label(page.transform, "Empty", 0.95f, UiBits.DarkDim);
            UiBits.SetText(chronicleEmpty, LifeText.NothingYet);
            return page.gameObject;
        }

        private void FillChronicle()
        {
            bool social = SocialLedger.Running && SocialLedger.Instance != null;
            int lines = social ? FillLog(chronicleLines, Tuning.MaxLogEntries * 2, int.MinValue) : 0;
            if (!social)
            {
                chronicleLines.HideFrom(0);
            }
            UiBits.SetActive(chronicleEmpty, lines == 0);
        }

        /// <summary>
        /// Fills <paramref name="pool"/> with the log, newest first, a heading before each cycle, from cycle
        /// <paramref name="fromCycle"/> on and at most <paramref name="max"/> lines. Returns the lines used.
        /// </summary>
        private static int FillLog(Pool<ChronLine> pool, int max, int fromCycle)
        {
            IReadOnlyList<LogEntry> log = SocialLedger.Instance.Log;
            int used = 0, cycle = int.MinValue;
            for (int i = log.Count - 1; i >= 0 && used < max; i--)
            {
                LogEntry e = log[i];
                if (e.Cycle < fromCycle)
                {
                    break;
                }
                if (e.Kind == LogKind.Moment && !Moments.IsHighlight((MomentKind)e.MomentValue))
                {
                    continue;
                }
                if (e.Cycle != cycle)
                {
                    if (used + 1 >= max)
                    {
                        break;
                    }
                    cycle = e.Cycle;
                    pool.Get(used++).Heading(string.Format(LifeText.ChronicleCycle, cycle + 1));
                }
                pool.Get(used++).Entry(e.Describe(), Border(e.Kind));
            }
            pool.HideFrom(used);
            return used;
        }

        private static Color Border(LogKind kind)
        {
            switch (kind)
            {
                case LogKind.BecamePartners:
                case LogKind.BecameBestFriends:
                case LogKind.PrintDay:
                case LogKind.Party:
                case LogKind.Celebration:
                case LogKind.Dinner:
                    return UiBits.DarkGold;
                case LogKind.Memorial:
                    return UiBits.Hex(0xa9aec0);
                case LogKind.BecameRivals:
                case LogKind.PartnersEnded:
                case LogKind.Grief:
                case LogKind.Argument:
                    return UiBits.Rival;
                default:
                    return Color.clear;
            }
        }

        private GameObject BuildRelationships(Transform parent)
        {
            VerticalLayoutGroup page = UiBits.Column(parent, "Relationships", 2f);
            UiBits.Pad(page, 12, 12, 8, 12);
            VerticalLayoutGroup list = UiBits.Column(page.transform, "Lines", 0f);
            tieLines = new Pool<TieLine>(list.transform, (p, i) => new TieLine(p, i), l => l.Root);
            tiesEmpty = UiBits.Label(page.transform, "Empty", 0.95f, UiBits.DarkDim);
            UiBits.SetText(tiesEmpty, LifeText.NoOneKnown);
            return page.gameObject;
        }

        private void FillRelationships()
        {
            ties.Clear();
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            if (SocialLedger.Running && SocialLedger.Instance != null)
            {
                foreach (PairData p in SocialLedger.Instance.Pairs)
                {
                    if (p.Tie != Tie.None && live.ContainsKey(p.A) && live.ContainsKey(p.B))
                    {
                        ties.Add(p);
                    }
                }
            }
            ties.Sort((x, y) => x.Tie != y.Tie ? LifeLook.TieOrder(x.Tie).CompareTo(LifeLook.TieOrder(y.Tie)) : Mathf.Abs(y.Bond).CompareTo(Mathf.Abs(x.Bond)));
            for (int i = 0; i < ties.Count; i++)
            {
                PairData p = ties[i];
                tieLines.Get(i).Fill(p, live[p.A], live[p.B], live);
            }
            tieLines.HideFrom(ties.Count);
            UiBits.SetActive(tiesEmpty, ties.Count == 0);
        }

        /// <summary>A chronicle line: a cycle heading, or an entry with a coloured left edge.</summary>
        internal sealed class ChronLine
        {
            public readonly GameObject Root;
            private readonly Image edge;
            public readonly LocText Cycle;
            public readonly LocText Text;

            public ChronLine(Transform parent, int index)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, "Line" + index, 5f);
                Root = row.gameObject;
                edge = UiBits.Box(row.transform, "Edge", Color.clear);
                UiBits.Size(edge, 3f, 16f);
                Cycle = UiBits.Label(row.transform, "Cycle", 0.8f, UiBits.DarkDim, bold: true);
                Cycle.characterSpacing = 6f;
                Text = UiBits.Label(row.transform, "Text", 0.95f, UiBits.DarkText, wrap: true);
                UiBits.Size(Text, flexWidth: 1f);
            }

            public void Heading(string text)
            {
                Root.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 0, 5, 1);
                UiBits.SetActive(edge, false);
                UiBits.SetActive(Text, false);
                UiBits.SetActive(Cycle, true);
                UiBits.SetText(Cycle, text);
            }

            public void Entry(string text, Color border)
            {
                Root.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(0, 0, 1, 1);
                UiBits.SetActive(edge, true);
                edge.color = border;
                UiBits.SetActive(Cycle, false);
                UiBits.SetActive(Text, true);
                UiBits.SetText(Text, text);
            }
        }

        /// <summary>A tie of the Relationships page: the two names, the tie and the friendship.</summary>
        internal sealed class TieLine
        {
            public readonly GameObject Root;
            public readonly LocText Names;
            public readonly LocText Tie;
            public readonly LocText Value;
            private PairData pair;
            private MinionIdentity a;
            private MinionIdentity b;
            private Dictionary<int, MinionIdentity> live;

            public TieLine(Transform parent, int index)
            {
                HorizontalLayoutGroup row = UiBits.Row(parent, "Tie" + index, 8f);
                UiBits.Pad(row, 0, 0, 3, 3);
                Root = row.gameObject;
                // Fixed columns from the left and the free width after them, so the tie stays next to the names on a wide screen.
                Names = UiBits.Label(row.transform, "Names", 0.95f, UiBits.DarkName);
                UiBits.Size(Names, 260f);
                Tie = UiBits.Label(row.transform, "Tie", 0.9f, UiBits.DarkDim);
                UiBits.Size(Tie, 110f);
                Value = UiBits.Label(row.transform, "Value", 0.95f, UiBits.DarkText, bold: true, align: TextAlignmentOptions.Right);
                UiBits.Size(Value, 40f);
                UiBits.Size(UiBits.Rect(row.transform, "Rest"), flexWidth: 1f);
                UiBits.Tip(Root, () => pair != null && a != null && b != null ? LifeLook.PairTooltip(pair, a, b, live) : "");
            }

            public void Fill(PairData p, MinionIdentity a, MinionIdentity b, Dictionary<int, MinionIdentity> live)
            {
                pair = p;
                this.a = a;
                this.b = b;
                this.live = live;
                UiBits.SetText(Names, string.Format(LifeText.WatchPair, a.GetProperName(), b.GetProperName()));
                UiBits.SetText(Tie, LifeLook.TieName(p.Tie));
                Tie.color = p.Tie == Social.Tie.Partner ? UiBits.Partner : p.Tie == Social.Tie.Rival ? UiBits.Rival : UiBits.Friend;
                UiBits.SetText(Value, Mathf.RoundToInt(p.Bond).ToString());
            }
        }
    }
}
