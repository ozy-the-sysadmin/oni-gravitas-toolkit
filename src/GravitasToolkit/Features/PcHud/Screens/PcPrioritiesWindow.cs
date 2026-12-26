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
    /// Priorities. On the left the asteroids and rockets, then the Duplicants of the chosen one, each with the errands
    /// they have at another level than the asteroid. On the right the errands in the game's order with their level: of
    /// the asteroid (a click picks a level for everyone there; small marks count who is at another) or of one Duplicant
    /// (left click raises, right click lowers, as in the game), with their skill. A click on an errand's name sorts the
    /// Duplicants by skill, with a box each to set it.
    /// </summary>
    internal sealed class PcPrioritiesWindow : PcWindow
    {
        private const float RailWidth = 366f;
        private const float PlaceRow = 56f;
        private const float DupeRow = 44f;
        private const float ErrandRow = 60f;
        private const float ColumnGap = 34f;
        private const float BoxWidth = 128f;
        private const int MaxMarks = 3;
        private const int GoodSkill = 10;

        /// <summary>Whom to open on, from the selection card's button.</summary>
        private static MinionIdentity asked;

        private int world = -1;
        private MinionIdentity chosen;
        private ChoreGroup sortedBy;
        private List<PcPlace> places = new List<PcPlace>();

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.jobsScreen : null;

        protected override string Title => PcScreensText.Priorities;

        protected override float Width => 1420f;

        protected override float MaxHeight => 1180f;

        private static List<ChoreGroup> Errands => PcPriorityLevels.Errands;

        private PcPlace Place => places.Find(p => p.World == world) ?? places[0];

        protected override void Opened()
        {
            sortedBy = null;
            chosen = asked;
            asked = null;
            world = ClusterManager.Instance.activeWorldId;
        }

        public static void OpenOn(MinionIdentity who)
        {
            asked = who;
            ManagementMenu.Instance.TogglePriorities();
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

        protected override Func<System.Action> Before()
        {
            System.Action back = PcPriorityLevels.Snapshot();
            return () => back;
        }

        private void ListPlaces()
        {
            places = PcPlaces.List(id => PcPriorityRules.Instance != null && PcPriorityRules.Instance.Knows(id));
        }

        protected override int State()
        {
            ListPlaces();
            int n = Game.Instance.advancedPersonalPriorities ? 1 : 0;
            foreach (PcPlace place in places)
            {
                n = n * 31 + place.World;
                n = n * 31 + place.Name.GetHashCode();
                foreach (MinionIdentity who in place.Crew)
                {
                    n = n * 31 + who.GetInstanceID();
                    foreach (ChoreGroup errand in Errands)
                    {
                        n = n * 31 + PcPriorityLevels.Level(who, errand) + 8 * PcPriorityLevels.Skill(who, errand);
                    }
                }
            }
            return n;
        }

        /// <summary>Changes levels: the asteroids' present levels are written down first.</summary>
        private void Set(System.Action change)
        {
            PcPriorityLevels.Keep(places);
            Change(change);
        }

        // ---- Drawing ----

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            Game game = Game.Instance;
            HeadSwitch(head, right, PcScreensText.Proximity, game.advancedPersonalPriorities,
                () => Show(() => game.advancedPersonalPriorities = !game.advancedPersonalPriorities), UI.JOBSSCREEN.TOGGLE_ADVANCED_MODE_TOOLTIP);
        }

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            ListPlaces();
            if (chosen != null && !places.Any(p => p.Crew.Contains(chosen)))
            {
                chosen = null;
            }
            if (chosen != null)
            {
                world = places.First(p => p.Crew.Contains(chosen)).World;
            }
            PcPlace place = Place;
            DrawRail(body, h, place);
            PcKit.Rule(body, "Rule", RailWidth - 1f, 0f, 1f, h);
            DrawPage(body, RailWidth + 22f, w - RailWidth - 22f, h, place);
        }

        private void DrawRail(RectTransform body, float h, PcPlace place)
        {
            List<MinionIdentity> crew = new List<MinionIdentity>(place.Crew);
            if (sortedBy != null)
            {
                crew = crew.OrderByDescending(who => PcPriorityLevels.Can(who, sortedBy)).ThenByDescending(who => PcPriorityLevels.Skill(who, sortedBy)).ToList();
            }
            float total = places.Count * (PlaceRow + 4f) + 53f + crew.Count * DupeRow;
            UiScroll scroll = Scroll(body, "Rail", 0f, 0f, RailWidth - RailGap, h);
            float w = RailWidth - RailGap - (total > h ? UiScroll.BarWidth + 4f : 0f);
            float y = 0f;
            foreach (PcPlace p in places)
            {
                DrawPlace(scroll.Content, p, y, w, chosen == null && p == place);
                y += PlaceRow + 4f;
            }
            y += 10f;
            if (sortedBy == null)
            {
                Caption(scroll.Content, crew.Count > 0 ? string.Format(PcScreensText.OnPlace, place.Name) : string.Empty, 0f, y + 8f, w);
            }
            else
            {
                PcKit.Icon(scroll.Content, "Errand", Assets.GetSprite(sortedBy.sprite), 0f, y + 4f, 24f, 24f);
                Caption(scroll.Content, UiText.Plain(sortedBy.Name), 34f, y + 7f, w - 80f).color = T.T0;
                PcButton back = PcKit.Button(scroll.Content, "Back", w - 34f, y, 34f, 30f, PcGlyphs.Cross, 14f, null, PcScreensText.BackToNames, () => Show(() => sortedBy = null));
                back.IconTint = T.T1;
                back.Refresh();
            }
            y += 39f;
            foreach (MinionIdentity who in crew)
            {
                DrawDuplicant(scroll.Content, who, place, y, w);
                y += DupeRow;
            }
            scroll.ContentHeight = y;
            Restore("Rail");
        }

        private void DrawPlace(Transform parent, PcPlace p, float y, float w, bool on)
        {
            RectTransform row = PcKit.Rect(parent, "Place " + p.Name, 0f, y, w, PlaceRow);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 11f, () => Show(() =>
            {
                world = p.World;
                chosen = null;
            }));
            if (on)
            {
                Chosen(row, button, 11f);
            }
            PcKit.Icon(row, "Icon", p.Icon, 10f, 8f, 40f, 40f);
            LocText name = PcKit.Label(row, "Name", string.Empty, 63f, 0f, w - 63f - 46f, PlaceRow, 17.5f, T.T1, true);
            PcKit.SetLines(name, p.Name);
            PcKit.Label(row, "Count", p.Crew.Count.ToString(), w - 48f, 0f, 36f, PlaceRow, 17f, T.T2, true, false, TextAlignmentOptions.Right);
        }

        private void DrawDuplicant(Transform parent, MinionIdentity who, PcPlace place, float y, float w)
        {
            RectTransform row = PcKit.Rect(parent, "Duplicant " + who.GetProperName(), 0f, y, w, DupeRow);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 10f, () => Show(() => chosen = who));
            if (who == chosen)
            {
                Chosen(row, button, 10f);
            }
            PcKit.Icon(row, "Face", PcPlaces.Face(who), 10f, 4f, 36f, 36f);
            float nameEnd;
            bool can = true;
            if (sortedBy != null)
            {
                can = PcPriorityLevels.Can(who, sortedBy);
                nameEnd = w - 104f;
                if (can)
                {
                    DrawSkill(row, who, sortedBy, w - 100f, 0f, 38f, DupeRow);
                    int level = PcPriorityLevels.Level(who, sortedBy);
                    LevelBox(row, level, w - 56f, 5f, 46f, 34f, false, () => Set(() => PcPriorityLevels.Set(who, sortedBy, Step(level, 1))),
                        () => Set(() => PcPriorityLevels.Set(who, sortedBy, Step(level, -1))));
                }
                else
                {
                    PcKit.Label(row, "Cant", PcScreensText.Cant, w - 70f, 0f, 60f, DupeRow, 15f, T.T3, false, false, TextAlignmentOptions.Right);
                }
            }
            else
            {
                nameEnd = DrawMarks(row, who, place, w - 10f);
            }
            LocText name = PcKit.Label(row, "Name", string.Empty, 57f, 0f, nameEnd - 61f, DupeRow, 17f, can ? T.T1 : T.T3, true);
            PcKit.SetLines(name, who.GetProperName());
        }

        /// <summary>The errands a Duplicant has at another level than their asteroid, highest first; returns where they start.</summary>
        private static float DrawMarks(RectTransform row, MinionIdentity who, PcPlace place, float right)
        {
            List<KeyValuePair<ChoreGroup, int>> own = new List<KeyValuePair<ChoreGroup, int>>();
            foreach (ChoreGroup errand in Errands)
            {
                if (Differs(who, place, errand))
                {
                    own.Add(new KeyValuePair<ChoreGroup, int>(errand, PcPriorityLevels.Level(who, errand)));
                }
            }
            own = own.OrderByDescending(o => o.Value).ToList();
            float x = right + 6f;
            if (own.Count > MaxMarks)
            {
                x -= 30f;
                LocText more = PcKit.Label(row, "More", string.Format(PcScreensText.More, own.Count - MaxMarks), x, 0f, 28f, DupeRow, 14.5f, T.T2, true);
                more.overflowMode = TextOverflowModes.Overflow;
                more.raycastTarget = true;
                PcKit.Tip(more.gameObject, string.Join("\n", own.Skip(MaxMarks).Select(o => string.Format(PcScreensText.LevelWho, UiText.Plain(o.Key.Name), LevelName(o.Value)))));
                own.RemoveRange(MaxMarks, own.Count - MaxMarks);
            }
            x -= own.Count * 30f;
            float start = x;
            foreach (KeyValuePair<ChoreGroup, int> o in own)
            {
                bool low = o.Value > 0 && o.Value < PcPriorityLevels.Standard;
                RectTransform mark = PcKit.Rect(row, "Mark", x, 10f, 24f, 24f);
                PcKit.Icon(mark, "Icon", Assets.GetSprite(o.Key.sprite), 0f, 0f, 24f, 24f, PcTheme.A(Color.white, low ? 0.45f : 1f)).raycastTarget = true;
                if (o.Value == 0)
                {
                    Slash(mark, 0f, 0f, 24f);
                }
                PcKit.Tip(mark.gameObject, string.Format(PcScreensText.LevelWho, UiText.Plain(o.Key.Name), LevelName(o.Value)));
                x += 30f;
            }
            return start;
        }

        private static bool Differs(MinionIdentity who, PcPlace place, ChoreGroup errand)
        {
            return PcPriorityLevels.Can(who, errand) && PcPriorityLevels.Level(who, errand) != PcPriorityLevels.Level(place, errand);
        }

        private void DrawPage(RectTransform body, float x, float w, float h, PcPlace place)
        {
            RectTransform head = PcKit.Rect(body, "PageHead", x, 0f, w, 40f);
            MinionIdentity who = chosen;
            float right = w;
            if (who != null)
            {
                right -= TextButton(head, PcScreensText.CopyTo, null, right, 2f, true, null, out PcButton copy) + 10f;
                PopupButton(copy, "copy");
                if (Errands.Any(errand => Differs(who, place, errand)))
                {
                    right -= TextButton(head, string.Format(PcScreensText.SameAs, place.Name), PcGlyphs.PutBack, right, 2f, true, () => Set(() =>
                    {
                        foreach (ChoreGroup errand in Errands)
                        {
                            PcPriorityLevels.Set(who, errand, PcPriorityLevels.Level(place, errand));
                        }
                    }), out _) + 10f;
                }
            }
            PageHead(head, who != null ? PcPlaces.Face(who) : place.Icon, who != null ? who.GetProperName() : place.Name, right);

            UiScroll scroll = Scroll(body, "Errands", x, 50f, w, h - 50f);
            int perColumn = (Errands.Count + 1) / 2;
            float inner = w - (perColumn * ErrandRow > h - 50f ? UiScroll.BarWidth + 4f : 0f);
            float column = (inner - ColumnGap) / 2f;
            for (int i = 0; i < Errands.Count; i++)
            {
                DrawErrand(scroll.Content, Errands[i], place, (i / perColumn) * (column + ColumnGap), (i % perColumn) * ErrandRow, column);
            }
            scroll.ContentHeight = perColumn * ErrandRow;
            Restore("Errands");
        }

        private void DrawErrand(Transform parent, ChoreGroup errand, PcPlace place, float x, float y, float w)
        {
            MinionIdentity who = chosen;
            bool can = who == null || PcPriorityLevels.Can(who, errand);
            bool sorted = sortedBy == errand;
            RectTransform row = PcKit.Rect(parent, "Errand " + errand.Id, x, y, w, ErrandRow);
            PcKit.Icon(row, "Icon", Assets.GetSprite(errand.sprite), 0f, 14f, 32f, 32f, PcTheme.A(Color.white, can ? 1f : 0.4f));
            float right = w - BoxWidth;
            if (!can)
            {
                PcKit.Label(row, "Cant", PcScreensText.Cant, right, 0f, BoxWidth, ErrandRow, 15f, T.T3, true, false, TextAlignmentOptions.Center);
            }
            else if (who != null)
            {
                int level = PcPriorityLevels.Level(who, errand);
                PcKit.Tip(LevelBox(row, level, right, 9f, BoxWidth, 42f, true, () => Set(() => PcPriorityLevels.Set(who, errand, Step(level, 1))),
                    () => Set(() => PcPriorityLevels.Set(who, errand, Step(level, -1)))).gameObject, PcScreensText.RaiseLower);
                right -= 12f;
                DrawSkill(row, who, errand, right - 50f, 0f, 50f, ErrandRow);
                right -= 50f;
            }
            else
            {
                PopupButton(LevelBox(row, PcPriorityLevels.Level(place, errand), right, 9f, BoxWidth, 42f, true, null, null), "level/" + errand.Id);
                right = DrawOthers(row, errand, place, right - 12f, 52f + UiText.Width(UiText.Plain(errand.Name), UiText.Body(18, T.T0, true)));
            }
            float nameW = right - 44f - 8f;
            RectTransform nameBox = PcKit.Rect(row, "NameBox", 40f, 4f, nameW + 8f, ErrandRow - 8f);
            Clickable(nameBox, Color.clear, PcTheme.A(T.Ink, 0.06f), 8f, () => Show(() => sortedBy = sorted ? null : errand));
            PcKit.Tip(nameBox.gameObject, PcScreensText.WhoIsBest);
            LocText name = PcKit.Label(nameBox, "Name", string.Empty, 4f, 0f, nameW, ErrandRow - 8f, 17.5f, sorted ? T.AccText : can ? T.T0 : PcTheme.A(T.T0, 0.4f), true);
            PcKit.SetLines(name, UiText.Plain(errand.Name));
            if (sorted)
            {
                PcKit.Plate(row, "Sorted", 0f, ErrandRow - 2f, w, 2f, T.Acc);
            }
            else
            {
                PcKit.Rule(row, "Line", 0f, ErrandRow - 1f, w, 1f);
            }
        }

        /// <summary>
        /// How many Duplicants are at another level than the asteroid, one mark per level; returns where they start. Where they
        /// would reach left of <paramref name="left"/>, over the errand's name, those of the fewest Duplicants become one "+n".
        /// </summary>
        private float DrawOthers(RectTransform row, ChoreGroup errand, PcPlace place, float right, float left)
        {
            int shown = PcPriorityLevels.Level(place, errand);
            List<KeyValuePair<int, List<string>>> marks = Enumerable.Range(0, PcPriorityLevels.Highest + 1).Where(level => level != shown)
                .Select(level => new KeyValuePair<int, List<string>>(level, place.Crew.Where(who => PcPriorityLevels.Can(who, errand) && PcPriorityLevels.Level(who, errand) == level)
                    .Select(who => who.GetProperName()).ToList())).Where(mark => mark.Value.Count > 0).ToList();
            List<KeyValuePair<int, List<string>>> rest = new List<KeyValuePair<int, List<string>>>();
            while (marks.Count > 1 && right - left < marks.Sum(mark => OthersWidth(mark.Value.Count.ToString(), true) + 4f) + (rest.Count > 0 ? OthersWidth("+99", false) + 4f : 0f))
            {
                KeyValuePair<int, List<string>> least = marks.OrderBy(mark => mark.Value.Count).First();
                marks.Remove(least);
                rest.Add(least);
            }
            foreach (KeyValuePair<int, List<string>> mark in marks)
            {
                right = DrawOther(row, errand, mark.Value.Count.ToString(), mark.Key, Who(mark), right);
            }
            return rest.Count == 0 ? right
                : DrawOther(row, errand, string.Format(PcScreensText.More, rest.Sum(mark => mark.Value.Count)), null, string.Join("\n", rest.OrderByDescending(mark => mark.Key).Select(Who)), right);
        }

        private static string Who(KeyValuePair<int, List<string>> mark) => string.Format(PcScreensText.LevelWho, LevelName(mark.Key), string.Join(", ", mark.Value));

        private static float OthersWidth(string count, bool glyph) => (glyph ? 31f : 14f) + UiText.Width(count, UiText.Body(17, T.T0, true));

        private float DrawOther(RectTransform row, ChoreGroup errand, string count, int? level, string tooltip, float right)
        {
            float w = OthersWidth(count, level != null);
            RectTransform mark = PcKit.Rect(row, "Others" + level, right - w, 14f, w, 32f);
            Clickable(mark, Color.clear, PcTheme.A(T.Ink, 0.1f), 8f, () => Show(() => sortedBy = errand));
            UiKit.Image(UiKit.Fill(mark, "Edge"), T.Line, PcShapes.Outline(8f, 0f, 1f));
            float x = 7f;
            if (level != null)
            {
                PcKit.Icon(mark, "Level", PcGlyphs.Level(level.Value), 5f, 8f, 16f, 16f, LevelColour(level.Value));
                x = 24f;
            }
            PcKit.Label(mark, "Count", count, x, 0f, w - x, 32f, 16.5f, T.T0, true).overflowMode = TextOverflowModes.Overflow;
            PcKit.Tip(mark.gameObject, tooltip);
            return right - w - 4f;
        }

        private static void DrawSkill(Transform parent, MinionIdentity who, ChoreGroup errand, float x, float y, float w, float h)
        {
            if (!PcPriorityLevels.HasSkill(errand))
            {
                return;
            }
            int skill = PcPriorityLevels.Skill(who, errand);
            LocText label = PcKit.Label(parent, "Skill", skill.ToString(), x, y, w, h, 19f, skill >= GoodSkill ? T.T0 : skill == 0 ? T.T3 : T.T2, true, false,
                TextAlignmentOptions.Right);
            label.raycastTarget = true;
            PcKit.Tip(label.gameObject, string.Format(PcScreensText.Skill, skill));
        }

        // ---- Levels ----

        /// <summary>As the game's boxes: past the highest comes the lowest.</summary>
        private static int Step(int level, int by) => (level + by + PcPriorityLevels.Highest + 1) % (PcPriorityLevels.Highest + 1);

        private static string LevelName(int level) => UiText.Plain(JobsTableScreen.priorityInfo[level].name);

        private static Color LevelColour(int level)
        {
            switch (level)
            {
                case 0: return T.Bad;
                case 1:
                case 2: return T.T0.grayscale > 0.5f ? new Color32(0x8f, 0xb2, 0xee, 0xff) : new Color32(0x2f, 0x62, 0xb8, 0xff);
                case 4: return T.AccText;
                case 5: return T.T0.grayscale > 0.5f ? T.AccText : T.Acc;
                default: return T.T2;
            }
        }

        private static PcButton LevelBox(Transform parent, int level, float x, float y, float w, float h, bool named, System.Action click, System.Action rightClick)
        {
            Color back = level == 5 ? T.Acc : level == 4 ? PcTheme.A(T.Acc, 0.36f) : level == 0 ? PcTheme.A(T.Danger, 0.13f) : PcTheme.A(T.Ink, 0.055f);
            Color front = level == 5 ? Color.white : LevelColour(level);
            RectTransform rt = PcKit.Rect(parent, "Level", x, y, w, h);
            PcButton button = Clickable(rt, back, Color.Lerp(back, PcTheme.A(T.Ink, Mathf.Max(back.a, 0.2f)), 0.25f), 9f, click, rightClick);
            string text = named ? LevelName(level) : null;
            float textW = named ? Mathf.Min(UiText.Width(text, UiText.Body(15, front, true)) + 2f, w - 18f - 9f - 12f) : 0f;
            float at = (w - 18f - (named ? 9f + textW : 0f)) / 2f;
            PcKit.Icon(rt, "Glyph", PcGlyphs.Level(level), at, (h - 18f) / 2f, 18f, 18f, front);
            if (named)
            {
                PcKit.SetFitted(PcKit.Label(rt, "Name", string.Empty, at + 27f, 0f, textW + 2f, h, 15f, front, true), text, textW + 2f, 15f, 12f, h);
            }
            return button;
        }

        // ---- Pop-ups ----

        protected override Vector2 DrawPopup(string key, RectTransform panel)
        {
            return key == "copy" ? DrawCopy(panel) : DrawLevels(panel, Errands.First(errand => key == "level/" + errand.Id));
        }

        private Vector2 DrawLevels(RectTransform panel, ChoreGroup errand)
        {
            PcPlace place = Place;
            const float w = 230f;
            PcKit.Label(panel, "Title", PcScreensText.SetEveryoneTo, 15f, 13f, w - 24f, 20f, 15f, T.T2, true);
            float y = 40f;
            for (int i = PcPriorityLevels.Highest; i >= 0; i--)
            {
                int level = i;
                RectTransform row = PcKit.Rect(panel, "Level" + level, 9f, y, w - 18f, 42f);
                Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () =>
                {
                    ClosePopup();
                    Set(() => PcPriorityLevels.Set(place, errand, level));
                });
                PcKit.Icon(row, "Glyph", PcGlyphs.Level(level), 10f, 12f, 18f, 18f, LevelColour(level));
                PcKit.Label(row, "Name", LevelName(level), 38f, 0f, w - 60f, 42f, 16f, T.T1, true);
                y += 42f;
            }
            return new Vector2(w, y + 9f);
        }

        /// <summary>Everyone else, with a check on those who have the same levels; stays open to copy to several.</summary>
        private Vector2 DrawCopy(RectTransform panel)
        {
            const int columns = 3;
            const float cellW = 206f;
            MinionIdentity from = chosen;
            List<MinionIdentity> others = places.SelectMany(p => p.Crew).Where(who => who != from)
                .OrderBy(who => who.GetProperName(), StringComparer.CurrentCulture).ToList();
            float listH = Mathf.Ceil(others.Count / (float)columns) * 42f;
            float viewH = Mathf.Min(listH, 440f);
            float w = 18f + columns * cellW + (listH > viewH ? UiScroll.BarWidth + 4f : 0f);
            UiScroll scroll = Scroll(panel, "Copy", 9f, 9f, w - 18f, viewH);
            for (int i = 0; i < others.Count; i++)
            {
                MinionIdentity to = others[i];
                RectTransform cell = PcKit.Rect(scroll.Content, "To " + to.GetProperName(), (i % columns) * cellW, (i / columns) * 42f, cellW, 42f);
                Clickable(cell, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () => Set(() => Copy(from, to)));
                PcKit.Icon(cell, "Face", PcPlaces.Face(to), 8f, 4f, 34f, 34f);
                PcKit.SetLines(PcKit.Label(cell, "Name", string.Empty, 50f, 0f, cellW - 78f, 42f, 16f, T.T1, true), to.GetProperName());
                if (Errands.All(errand => !Both(from, to, errand) || PcPriorityLevels.Level(from, errand) == PcPriorityLevels.Level(to, errand)))
                {
                    PcKit.Icon(cell, "Same", UiGlyphs.Check, cellW - 26f, 13f, 16f, 16f, T.Good);
                }
            }
            scroll.ContentHeight = listH;
            Restore("Copy");
            return new Vector2(w, viewH + 18f);
        }

        private static bool Both(MinionIdentity a, MinionIdentity b, ChoreGroup errand) => PcPriorityLevels.Can(a, errand) && PcPriorityLevels.Can(b, errand);

        private static void Copy(MinionIdentity from, MinionIdentity to)
        {
            foreach (ChoreGroup errand in Errands)
            {
                if (Both(from, to, errand))
                {
                    PcPriorityLevels.Set(to, errand, PcPriorityLevels.Level(from, errand));
                }
            }
        }

        public override void Forget()
        {
            base.Forget();
            places.Clear();
            chosen = null;
            sortedBy = null;
        }
    }
}
