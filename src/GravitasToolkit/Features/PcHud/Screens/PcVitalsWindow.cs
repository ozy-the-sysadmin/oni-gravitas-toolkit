using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Vitals. On the left the asteroids and rockets, then the Duplicants of the chosen one, each with the vitals they are
    /// in trouble with. On the right one line per vital: who is in trouble there, or that nobody is; or, for one Duplicant,
    /// their values and what these come from. A click on a vital's name lists everyone on the left, worst first.
    /// </summary>
    internal sealed class PcVitalsWindow : PcWindow
    {
        private const float RailWidth = 366f;
        private const float ChipHeight = 40f;
        private const float LineHeight = 66f;
        private const float WhyHeight = 26f;
        private const float WhyLeft = 196f;
        private const int MaxChips = 8;
        private static readonly Vector3 besideCard = new Vector3(8f, 0f, 0f);

        private int world = -1;
        private MinionIdentity chosen;
        private PcVital sortedBy;
        private List<PcPlace> places = new List<PcPlace>();

        /// <summary>The values that change all the time, written again every second.</summary>
        private readonly List<KeyValuePair<LocText, Func<string>>> live = new List<KeyValuePair<LocText, Func<string>>>();

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.vitalsScreen : null;

        protected override string Title => PcScreensText.Vitals;

        protected override float Width => 1280f;

        protected override float MaxHeight => 1130f;

        private PcPlace Place => places.Find(p => p.World == world) ?? places[0];

        protected override void Opened()
        {
            sortedBy = null;
            chosen = null;
            world = ClusterManager.Instance.activeWorldId;
        }

        protected override bool Back()
        {
            if (sortedBy != null)
            {
                sortedBy = null;
                return true;
            }
            bool had = chosen != null;
            chosen = null;
            return had;
        }

        protected override Func<System.Action> Before() => () => null;

        public override void Forget()
        {
            base.Forget();
            chosen = null;
            places.Clear();
            live.Clear();
        }

        private void ListPlaces()
        {
            places = PcPlaces.List(id => false);
            PcPlace at = chosen != null ? places.Find(p => p.Crew.Contains(chosen)) : null;
            if (at != null)
            {
                world = at.World;
            }
            else
            {
                chosen = null;
            }
        }

        protected override int State()
        {
            ListPlaces();
            int n = 17;
            foreach (PcPlace place in places)
            {
                n = (n * 31 + place.World) * 31 + place.Name.GetHashCode();
                n = n * 31 + place.Crew.Count;
            }
            PcPlace shown = Place;
            foreach (MinionIdentity who in shown.Crew)
            {
                n = n * 31 + who.GetInstanceID();
            }
            foreach (PcVital vital in PcVital.All)
            {
                List<KeyValuePair<MinionIdentity, PcVitalValue>> values = Values(vital, shown.Crew);
                n = n * 31 + values.Count;
                int trouble = 0;
                foreach (KeyValuePair<MinionIdentity, PcVitalValue> one in InTrouble(values))
                {
                    // Whatever their order, which changes all the time. A chip has room for as many letters as it was drawn with.
                    trouble += (one.Key.GetInstanceID() * 31 + one.Value.Tone) * 486187739 + one.Value.Text.Length;
                }
                n = n * 31 + trouble;
            }
            foreach (StoredMinionIdentity who in PcPlaces.Away(shown.World))
            {
                n = n * 31 + who.GetInstanceID();
            }
            if (sortedBy != null)
            {
                foreach (MinionIdentity who in Sorted(shown))
                {
                    n = n * 31 + who.GetInstanceID();
                }
            }
            if (chosen != null)
            {
                foreach (PcVital vital in PcVital.All)
                {
                    if (vital.Value(chosen) != null)
                    {
                        foreach (KeyValuePair<string, string> part in vital.Why(chosen))
                        {
                            n = (n * 31 + part.Key.GetHashCode()) * 31 + part.Value.GetHashCode();
                        }
                    }
                }
            }
            return n;
        }

        protected override void EverySecond()
        {
            foreach (KeyValuePair<LocText, Func<string>> one in live)
            {
                if (one.Key != null)
                {
                    string text = one.Value();
                    if (one.Key.text != text)
                    {
                        one.Key.text = text;
                    }
                }
            }
        }

        /// <summary>Those who have the vital, worst first.</summary>
        private static List<KeyValuePair<MinionIdentity, PcVitalValue>> Values(PcVital vital, IEnumerable<MinionIdentity> crew)
        {
            return crew.Select(who => new KeyValuePair<MinionIdentity, PcVitalValue>(who, vital.Value(who))).Where(one => one.Value != null)
                .OrderByDescending(one => one.Value.Rank).ToList();
        }

        private static List<KeyValuePair<MinionIdentity, PcVitalValue>> InTrouble(List<KeyValuePair<MinionIdentity, PcVitalValue>> values)
        {
            return values.Where(one => one.Value.Tone > 0).OrderByDescending(one => one.Value.Tone).ToList();
        }

        /// <summary>Those who have the vital first, worst to best.</summary>
        private IEnumerable<MinionIdentity> Sorted(PcPlace place)
        {
            return place.Crew.Select(who => new KeyValuePair<MinionIdentity, PcVitalValue>(who, sortedBy.Value(who)))
                .OrderByDescending(one => one.Value != null ? one.Value.Rank : float.MinValue).Select(one => one.Key);
        }

        private static Color ToneColour(int tone, Color fine) => tone == 2 ? T.Bad : tone == 1 ? T.Att : fine;

        // ---- Drawing ----

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            live.Clear();
            ListPlaces();
            PcPlace place = Place;
            DrawRail(body, h, place);
            PcKit.Rule(body, "Rule", RailWidth - 1f, 0f, 1f, h);
            DrawPage(body, RailWidth + 22f, w - RailWidth - 22f, h, place);
        }

        private void DrawRail(RectTransform body, float h, PcPlace place)
        {
            List<MinionIdentity> crew = sortedBy != null ? Sorted(place).ToList() : place.Crew;
            List<StoredMinionIdentity> away = PcPlaces.Away(place.World);
            float total = places.Count * (PlaceRow + 4f) + 49f + (crew.Count + away.Count) * DupeRow;
            UiScroll scroll = Scroll(body, "Rail", 0f, 0f, RailWidth - RailGap, h);
            float w = RailWidth - RailGap - (total > h ? UiScroll.BarWidth + 4f : 0f);
            float y = 0f;
            foreach (PcPlace p in places)
            {
                DrawPlace(scroll.Content, p, y, w, chosen == null && p == place, () => Show(() =>
                {
                    world = p.World;
                    chosen = null;
                }));
                y += PlaceRow + 4f;
            }
            y += 10f;
            if (sortedBy != null)
            {
                SortedCaption(scroll.Content, sortedBy.Icon(), sortedBy.Name(), y, w, () => sortedBy = null);
            }
            else
            {
                Caption(scroll.Content, crew.Count + away.Count > 0 ? string.Format(PcScreensText.OnPlace, place.Name) : string.Empty, 0f, y + 8f, w);
            }
            y += 39f;
            foreach (MinionIdentity who in crew)
            {
                RectTransform row = DupeLine(scroll.Content, who, y, w, who == chosen, () => Show(() => chosen = who));
                DupeName(row, who.GetProperName(), sortedBy != null ? DrawValue(row, who, w - 10f) : DrawMarks(row, who, w - 10f), T.T1);
                y += DupeRow;
            }
            foreach (StoredMinionIdentity who in away)
            {
                RectTransform row = PcKit.Rect(scroll.Content, "Away " + who.GetProperName(), 0f, y, w, DupeRow);
                PcKit.Icon(row, "Face", PcPlaces.Face(who.personalityResourceId), 10f, 4f, 36f, 36f, PcTheme.A(Color.white, 0.5f)).raycastTarget = true;
                DupeName(row, who.GetProperName(), w - 10f, T.T3);
                PcKit.Tip(row.gameObject, string.Format(UiText.Plain(UI.TABLESCREENS.INFORMATION_NOT_AVAILABLE_TOOLTIP), who.GetStorageReason(), who.GetProperName()));
                y += DupeRow;
            }
            scroll.ContentHeight = y;
            Restore("Rail");
        }

        /// <summary>The Duplicant's value in the vital the list is sorted by; returns where it starts.</summary>
        private float DrawValue(RectTransform row, MinionIdentity who, float right)
        {
            PcVital vital = sortedBy;
            PcVitalValue value = vital.Value(who);
            if (value == null)
            {
                return right;
            }
            float w = Mathf.Min(150f, 14f + UiText.Width(value.Short ?? value.Text, UiText.Body(17, T.T1, true)));
            LocText label = PcKit.Label(row, "Value", value.Short ?? value.Text, right - w, 0f, w, DupeRow, 16f, ToneColour(value.Tone, T.T1), true, false, TextAlignmentOptions.Right);
            label.raycastTarget = true;
            PcKit.Tip(label.gameObject, value.Tooltip);
            Keep(label, () =>
            {
                PcVitalValue now = who != null ? vital.Value(who) : null;
                return now != null ? now.Short ?? now.Text : string.Empty;
            });
            return right - w - 4f;
        }

        private static string TextOf(PcVital vital, MinionIdentity who) => who != null ? vital.Value(who)?.Text ?? string.Empty : string.Empty;

        private void Keep(LocText label, Func<string> text) => live.Add(new KeyValuePair<LocText, Func<string>>(label, text));

        /// <summary>The vitals a Duplicant is in trouble with; returns where they start.</summary>
        private static float DrawMarks(RectTransform row, MinionIdentity who, float right)
        {
            float x = right;
            foreach (PcVital vital in PcVital.All.Reverse())
            {
                PcVitalValue value = vital.Value(who);
                if (value == null || value.Tone == 0)
                {
                    continue;
                }
                x -= 30f;
                RectTransform mark = PcKit.Rect(row, "Mark " + vital.Id, x, 7f, 30f, 30f);
                UiKit.Image(mark, value.Tone == 2 ? PcTheme.A(T.Danger, 0.32f) : PcTheme.A(T.Att, 0.2f), PcShapes.Fill(7f, 0f), true);
                DrawIcon(mark, vital, 15f, 15f, 24f);
                PcKit.Tip(mark.gameObject, string.Format(PcScreensText.LevelWho, vital.Name(), value.Text));
                x -= 6f;
            }
            return x;
        }

        /// <summary>The vital's icon round a point; the game's own have wide empty edges, made up for here.</summary>
        private static void DrawIcon(Transform parent, PcVital vital, float x, float y, float size)
        {
            Sprite icon = vital.Icon();
            float drawn = icon != null && icon.name.StartsWith("mod_", StringComparison.Ordinal) ? size * 1.45f : size;
            PcKit.Icon(parent, "Icon", icon, x - drawn / 2f, y - drawn / 2f, drawn, drawn);
        }

        private void DrawPage(RectTransform body, float x, float w, float h, PcPlace place)
        {
            RectTransform head = PcKit.Rect(body, "PageHead", x, 0f, w, 40f);
            MinionIdentity who = chosen;
            float inner = w - UiScroll.BarWidth - 4f;
            float right = inner;
            if (who != null)
            {
                right -= TextButton(head, PcScreensText.GoTo, null, right, 2f, true, () => GoTo(who), out _) + 10f;
            }
            PageHead(head, who != null ? PcPlaces.Face(who) : place.Icon, who != null ? who.GetProperName() : place.Name, right);
            if (place.Crew.Count == 0)
            {
                PcKit.Label(body, "Nobody", PcScreensText.NobodyHere, x, 50f, w, 30f, 17f, T.T2);
                return;
            }
            UiScroll scroll = Scroll(body, "Vitals", x, 50f, w, h - 50f);
            float y = DrawLines(scroll.Content, place, inner);
            scroll.ContentHeight = y;
            Restore("Vitals");
        }

        private float DrawLines(Transform parent, PcPlace place, float w)
        {
            float y = 0f;
            foreach (PcVital vital in PcVital.All)
            {
                List<KeyValuePair<MinionIdentity, PcVitalValue>> values = Values(vital, chosen != null ? new List<MinionIdentity> { chosen } : place.Crew);
                if (values.Count == 0)
                {
                    continue;
                }
                RectTransform row = PcKit.Rect(parent, "Vital " + vital.Id, 0f, y, w, LineHeight);
                float h = Mathf.Max(LineHeight, chosen != null ? DrawOne(row, vital, values[0].Value, w) : DrawAll(row, vital, values, w));
                row.sizeDelta = new Vector2(w, h);
                bool sorted = sortedBy == vital;
                DrawIcon(row, vital, 17f, 33f, 34f);
                RectTransform nameBox = PcKit.Rect(row, "NameBox", 42f, 10f, WhyLeft - 54f, 46f);
                Clickable(nameBox, Color.clear, PcTheme.A(T.Ink, 0.06f), 8f, () => Show(() => sortedBy = sorted ? null : vital));
                PcKit.Tip(nameBox.gameObject, PcScreensText.WorstFirst);
                PcKit.SetLines(PcKit.Label(nameBox, "Name", string.Empty, 4f, 0f, WhyLeft - 60f, 46f, 17.5f, sorted ? T.AccText : T.T0, true), UiText.Plain(vital.Name()), false);
                if (sorted)
                {
                    PcKit.Plate(row, "Sorted", 0f, h - 2f, w, 2f, T.Acc);
                }
                else
                {
                    PcKit.Rule(row, "Line", 0f, h - 1f, w, 1f);
                }
                y += h;
            }
            return y;
        }

        /// <summary>Who is in trouble with this vital, or that nobody is; returns the line's height.</summary>
        private float DrawAll(RectTransform row, PcVital vital, List<KeyValuePair<MinionIdentity, PcVitalValue>> values, float w)
        {
            List<KeyValuePair<MinionIdentity, PcVitalValue>> bad = InTrouble(values);
            if (bad.Count == 0)
            {
                LocText fine = PcKit.Label(row, "Fine", vital.Fine(values[0].Value), WhyLeft, 0f, w - WhyLeft, LineHeight, 16f, T.T3);
                List<MinionIdentity> crew = values.Select(one => one.Key).ToList();
                Keep(fine, () => Values(vital, crew.Where(who => who != null)).Select(one => vital.Fine(one.Value)).FirstOrDefault() ?? string.Empty);
                return LineHeight;
            }
            float x = WhyLeft;
            float y = 13f;
            int shown = bad.Count > MaxChips + 1 ? MaxChips : bad.Count;
            foreach (KeyValuePair<MinionIdentity, PcVitalValue> one in bad.Take(shown))
            {
                MinionIdentity who = one.Key;
                float nameW = UiText.Width(who.GetProperName(), UiText.Body(16, T.T1, true)) + 4f;
                float valueW = UiText.Width(one.Value.Text, UiText.Body(16, T.T1, true)) + 4f;
                RectTransform chip = Chip(row, who.GetProperName(), 48f + nameW + 5f + valueW + 10f, w, ref x, ref y, () => chosen = who);
                PcKit.Icon(chip, "Face", PcPlaces.Face(who), 10f, 4f, 32f, 32f);
                PcKit.Label(chip, "Name", who.GetProperName(), 48f, 0f, nameW, ChipHeight, 16f, T.T1, true).overflowMode = TextOverflowModes.Overflow;
                LocText value = PcKit.Label(chip, "Value", one.Value.Text, 53f + nameW, 0f, valueW, ChipHeight, 16f, ToneColour(one.Value.Tone, T.T1), true);
                value.overflowMode = TextOverflowModes.Overflow;
                Keep(value, () => TextOf(vital, who));
                PcKit.Tip(chip.gameObject, one.Value.Tooltip);
            }
            if (shown < bad.Count)
            {
                string more = string.Format(PcScreensText.AndMore, bad.Count - shown);
                float moreW = UiText.Width(more, UiText.Body(16, T.T1, true)) + 4f;
                RectTransform chip = Chip(row, "More", moreW + 28f, w, ref x, ref y, () => sortedBy = vital);
                PcKit.Label(chip, "Text", more, 0f, 0f, moreW + 28f, ChipHeight, 16f, T.T2, true, false, TextAlignmentOptions.Center);
            }
            return y + ChipHeight + 13f;
        }

        /// <summary>A chip at (x, y), or on the next line where it does not fit; x moves on.</summary>
        private RectTransform Chip(RectTransform row, string name, float chipW, float w, ref float x, ref float y, System.Action click)
        {
            chipW = Mathf.Min(chipW, w - WhyLeft);
            if (x > WhyLeft && x + chipW > w)
            {
                x = WhyLeft;
                y += ChipHeight + 8f;
            }
            RectTransform chip = PcKit.Rect(row, "Chip " + name, x, y, chipW, ChipHeight);
            Clickable(chip, PcTheme.A(T.Ink, 0.075f), PcTheme.A(T.Ink, 0.15f), ChipHeight / 2f, () => Show(click));
            x += chipW + 8f;
            return chip;
        }

        /// <summary>One Duplicant's value and what it comes from; returns the line's height.</summary>
        private float DrawOne(RectTransform row, PcVital vital, PcVitalValue value, float w)
        {
            MinionIdentity who = chosen;
            float valueW = UiText.Width(value.Text, UiText.Body(19, T.T0, true)) + 16f;
            LocText big = PcKit.Label(row, "Value", value.Text, w - valueW, 0f, valueW, LineHeight, 19f, ToneColour(value.Tone, T.T0), true, false, TextAlignmentOptions.Right);
            big.raycastTarget = value.Tooltip != null;
            PcKit.Tip(big.gameObject, value.Tooltip);
            Keep(big, () => TextOf(vital, who));

            float right = w - valueW - 16f;
            List<KeyValuePair<string, string>> why = vital.Why(who);
            List<Vector3> at = new List<Vector3>();
            float x = WhyLeft;
            int line = 0;
            foreach (KeyValuePair<string, string> part in why)
            {
                if (part.Key == PcVital.NewLine)
                {
                    at.Add(Vector3.zero);
                    x = WhyLeft;
                    line++;
                    continue;
                }
                float whatW = UiText.Width(part.Key, UiText.Body(16, T.T3)) + 4f;
                float partW = whatW + (part.Value.Length > 0 ? 3f + UiText.Width(part.Value, UiText.Body(16, T.T2, true)) + 4f : 0f);
                if (x > WhyLeft && x + partW > right)
                {
                    x = WhyLeft;
                    line++;
                }
                at.Add(new Vector3(x, line, whatW));
                x += partW + 18f;
            }
            float h = Mathf.Max(LineHeight, (line + 1) * WhyHeight + 26f);
            float top = line == 0 ? (LineHeight - WhyHeight) / 2f : 13f;
            for (int i = 0; i < why.Count; i++)
            {
                if (why[i].Key == PcVital.NewLine)
                {
                    continue;
                }
                float y = top + at[i].y * WhyHeight;
                PcKit.Label(row, "Part", why[i].Key, at[i].x, y, Mathf.Min(at[i].z, right - at[i].x), WhyHeight, 15.5f, T.T3);
                if (why[i].Value.Length > 0)
                {
                    PcKit.Label(row, "Amount", why[i].Value, at[i].x + at[i].z + 3f, y, Mathf.Max(10f, right - at[i].x - at[i].z), WhyHeight, 15.5f, T.T2, true);
                }
            }
            return h;
        }

        /// <summary>As a double click in the game's table does.</summary>
        private static void GoTo(MinionIdentity who)
        {
            ManagementMenu.Instance.CloseAll();
            SelectTool.Instance.SelectAndFocus(who.transform.GetPosition(), who.GetComponent<KSelectable>(), besideCard);
        }
    }
}
