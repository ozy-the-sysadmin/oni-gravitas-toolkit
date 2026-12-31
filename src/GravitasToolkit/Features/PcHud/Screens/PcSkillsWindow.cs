using System;
using System.Collections.Generic;
using System.Linq;
using Database;
using Klei.AI;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Skills. On the left the Duplicants: with new skill points, with points already seen, with none; on the right the chosen one's skills as a tree,
    /// a row per kind of work, and a bionic's boosters. The game's Skills screen stays open behind (not drawn): whom it
    /// shows is whom this shows, and a click on a skill is a click on its box there, so its rules, <see cref="SkillQueue"/>
    /// and <see cref="QuietSkillPoints"/> work as on it.
    /// </summary>
    internal sealed class PcSkillsWindow : PcWindow
    {
        private const float TreeRow = 56f;
        private const float BoxHeight = 42f;
        private const float BoosterRow = 44f;
        private const int Tiers = 4;
        private const float IconRoom = 37f;
        private const float SkillLineSpacing = -22f;
        private const float DupeLineSpacing = -18f;

        /// <summary>One line of the tree.</summary>
        private sealed class Row
        {
            public SkillGroup Group;
            public bool First;
            public readonly Dictionary<int, Skill> Cells = new Dictionary<int, Skill>();
        }

        /// <summary>What a change here did to one Duplicant, to take it back.</summary>
        private sealed class Record
        {
            public MinionResume Who;
            public List<string> Learned;
            public List<string> Queue;
            public string Hat;
            public List<BionicUpgradeComponent> Boosters;

            public bool Same(Record other) => Learned.SequenceEqual(other.Learned) && SameList(Queue, other.Queue) && Hat == other.Hat && SameList(Boosters, other.Boosters);

            public static bool SameList<T>(List<T> a, List<T> b) => (a ?? new List<T>()).SequenceEqual(b ?? new List<T>());
        }

        private readonly Dictionary<string, RectTransform> boxes = new Dictionary<string, RectTransform>();
        private readonly HashSet<string> way = new HashSet<string>();
        private PcLines lines;
        private RectTransform gauge;
        private float moraleWidth;
        private const float PageHeadHeight = 56f, GaugeTop = 30f;

        private static SkillsScreen Game => ManagementMenu.Instance.skillsScreen;

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.skillsScreen : null;

        protected override string Title => PcScreensText.Skills;

        /// <summary>From edge to edge, as the game's: its Duplicants are at the far left.</summary>
        protected override float Width => PcLayout.Width;

        /// <summary>The widest the page beside the list gets, so that the tree stays together. The base game's tree is a column longer.</summary>
        private static float PageMax => LongTree ? 1800f : 1500f;

        private static bool LongTree => Db.Get().Skills.resources.Exists(skill => skill.tier >= Tiers && global::Game.IsCorrectDlcActiveForCurrentSave(skill));

        protected override float MaxHeight => PcLayout.Height;

        private static float RailWidth => PcLayout.Tight ? 290f : 330f;

        /// <summary>Learning cannot be taken back later than while the window is open.</summary>
        protected override void Opened() => ForgetChanges();

        public override void Forget()
        {
            base.Forget();
            boxes.Clear();
            lines = null;
        }

        // ---- Who ----

        private static MinionResume Resume(IAssignableIdentity who, out StoredMinionIdentity stored)
        {
            stored = null;
            if (who == null || who.IsNull() || who is MinionAssignablesProxy proxy && proxy.GetTargetGameObject() == null)
            {
                return null;
            }
            Game.GetMinionIdentity(who, out MinionIdentity live, out stored);
            return live != null ? live.GetComponent<MinionResume>() : null;
        }

        private static float Morale(MinionResume who) => Db.Get().Attributes.QualityOfLife.Lookup(who).GetTotalValue();

        private static float Need(MinionResume who) => Db.Get().Attributes.QualityOfLifeExpectation.Lookup(who).GetTotalValue();

        private static BionicUpgradesMonitor.Instance Bionic(MinionResume who) => who.GetSMI<BionicUpgradesMonitor.Instance>();

        protected override int State()
        {
            MinionResume shown = Resume(Game.CurrentlySelectedMinion, out StoredMinionIdentity stored);
            int n = shown != null ? shown.GetInstanceID() : stored != null ? stored.GetInstanceID() : 0;
            foreach (MinionResume who in Components.MinionResumes.Items)
            {
                n = n * 31 + who.GetInstanceID();
                n = n * 31 + who.AvailableSkillpoints * 8 + who.GetMyWorldId();
                n = n * 31 + QuietSkillPoints.NewPoints(who);
                n = n * 31 + SkillQueue.QueueLength(who.gameObject);
                n = n * 31 + (Need(who) > Morale(who) ? 1 : 0);
            }
            if (shown != null)
            {
                n = n * 31 + shown.SkillsMastered;
                n = n * 31 + PcMorale.State(shown.gameObject);
                BionicUpgradesMonitor.Instance bionic = Bionic(shown);
                if (bionic != null)
                {
                    n = n * 31 + bionic.AssignedSlotCount * 16 + bionic.UnlockedSlotCount;
                }
            }
            return n;
        }

        // ---- Changes ----

        protected override Func<System.Action> Before()
        {
            Record from = Take();
            return () =>
            {
                Record to = Take();
                return from == null || to == null || from.Same(to) ? (System.Action)null : () => PutBack(from, to);
            };
        }

        private static Record Take()
        {
            MinionResume who = Resume(Game.CurrentlySelectedMinion, out _);
            return who == null ? null : new Record
            {
                Who = who,
                Learned = who.MasteryBySkillID.Where(s => s.Value).Select(s => s.Key).ToList(),
                Queue = SkillQueue.Queued(who.gameObject),
                Hat = HatOf(who),
                Boosters = Bionic(who)?.upgradeComponentSlots.Select(slot => slot.assignedUpgradeComponent).Where(booster => booster != null).ToList(),
            };
        }

        /// <summary>Takes back what the click itself did: not what was learned since.</summary>
        private static void PutBack(Record from, Record to)
        {
            if (from.Who == null)
            {
                return;
            }
            foreach (string id in to.Learned.Except(from.Learned))
            {
                from.Who.UnmasterSkill(id);
            }
            if (!Record.SameList(from.Queue, to.Queue))
            {
                SkillQueue.SetQueue(from.Who.gameObject, from.Queue);
            }
            if (from.Boosters != null)
            {
                IAssignableIdentity owner = from.Who.GetIdentity.assignableProxy.Get();
                foreach (BionicUpgradeComponent added in to.Boosters.Except(from.Boosters).Where(b => b != null && IsOf(b, owner)))
                {
                    added.Unassign();
                }
                foreach (BionicUpgradeComponent removed in from.Boosters.Except(to.Boosters).Where(b => b != null && b.assignee == null))
                {
                    removed.Assign(owner);
                }
            }
            if (from.Hat != to.Hat && HatOf(from.Who) != from.Hat)
            {
                WearHat(from.Who, from.Hat);
            }
            Game.RefreshAll();
        }

        /// <summary>The game assigns a booster to the Duplicant or to their proxy, whichever its screen was opened with.</summary>
        private static bool IsOf(BionicUpgradeComponent booster, IAssignableIdentity owner)
        {
            return booster.assignee != null && !booster.assignee.IsNull() && booster.assignee.GetSoleOwner() == owner.GetSoleOwner();
        }

        private static string HatOf(MinionResume who) => string.IsNullOrEmpty(who.TargetHat) ? who.CurrentHat : who.TargetHat;

        private static void WearHat(MinionResume who, string hat)
        {
            IAssignableIdentity shown = Game.CurrentlySelectedMinion;
            Game.CurrentlySelectedMinion = who.GetIdentity.assignableProxy.Get();
            Game.OnHatDropEntryClick(string.IsNullOrEmpty(hat) ? null : new HatListable(string.Empty, hat), null);
            Game.CurrentlySelectedMinion = shown;
        }

        // ---- Drawing ----

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            boxes.Clear();
            lines = null;
            DrawRail(body, h);
            PcKit.Rule(body, "Rule", RailWidth - 1f, 0f, 1f, h);
            float pageW = Mathf.Min(PageMax, w - RailWidth - 22f);
            RectTransform page = PcKit.Rect(body, "Page", RailWidth + 22f, 0f, pageW, h);
            MinionResume who = Resume(Game.CurrentlySelectedMinion, out StoredMinionIdentity stored);
            if (who != null)
            {
                DrawPage(page, who, pageW, h);
            }
            else if (stored != null)
            {
                PageHead(page, null, stored.GetProperName(), pageW);
                PcKit.Label(page, "Away", string.Format(UiText.Plain(UI.TABLESCREENS.INFORMATION_NOT_AVAILABLE_TOOLTIP), stored.GetStorageReason(), stored.GetProperName()),
                    0f, 50f, pageW, 30f, 17f, T.T2);
            }
        }

        private void DrawRail(RectTransform body, float h)
        {
            List<PcPlace> places = PcPlaces.List(id => false);
            List<KeyValuePair<MinionResume, PcPlace>> crew = places.SelectMany(place => place.Crew.Select(who => new KeyValuePair<MinionResume, PcPlace>(who.GetComponent<MinionResume>(), place)))
                .Where(one => one.Key != null).OrderBy(one => one.Key.GetProperName(), StringComparer.CurrentCulture).ToList();
            List<StoredMinionIdentity> away = PcPlaces.Away();
            List<KeyValuePair<MinionResume, PcPlace>> news = crew.FindAll(one => QuietSkillPoints.On && QuietSkillPoints.NewPoints(one.Key) > 0);
            List<KeyValuePair<MinionResume, PcPlace>> unspent = crew.FindAll(one => one.Key.AvailableSkillpoints > 0 && !news.Contains(one));
            List<KeyValuePair<MinionResume, PcPlace>> spent = crew.FindAll(one => one.Key.AvailableSkillpoints <= 0);
            int captions = (news.Count > 0 ? 1 : 0) + (unspent.Count > 0 ? 1 : 0) + (spent.Count + away.Count > 0 ? 1 : 0);
            float total = captions * 40f + (crew.Count + away.Count) * DupeRow;
            UiScroll scroll = Scroll(body, "Rail", 0f, 0f, RailWidth - RailGap, h);
            float w = RailWidth - RailGap - (total > h ? UiScroll.BarWidth + 4f : 0f);
            float y = 4f;
            bool several = places.Count > 1;
            void Section(string title, List<KeyValuePair<MinionResume, PcPlace>> those)
            {
                if (those.Count == 0 && (those != spent || away.Count == 0))
                {
                    return;
                }
                y += y > 4f ? 14f : 0f;
                Caption(scroll.Content, title, 0f, y, w);
                y += 26f;
                foreach (KeyValuePair<MinionResume, PcPlace> one in those)
                {
                    DrawDuplicant(scroll.Content, one.Key, several ? one.Value : null, y, w);
                    y += DupeRow;
                }
            }
            Section(PcScreensText.NewPoints, news);
            Section(PcScreensText.UnspentPoints, unspent);
            Section(PcScreensText.AllSpent, spent);
            foreach (StoredMinionIdentity who in away)
            {
                RectTransform row = PersonRow(scroll.Content, who.GetProperName(), Db.Get().Personalities.TryGet(who.personalityResourceId)?.GetMiniIcon(), who.assignableProxy.Get(), y, w);
                NameOn(row, who.GetProperName(), w - 10f, T.T3);
                y += DupeRow;
            }
            scroll.ContentHeight = y;
            Restore("Rail");
        }

        private RectTransform PersonRow(Transform parent, string name, Sprite face, IAssignableIdentity who, float y, float w)
        {
            RectTransform row = PcKit.Rect(parent, "Duplicant " + name, 0f, y, w, DupeRow);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 10f, () => Show(() =>
            {
                Game.CurrentlySelectedMinion = who;
                if (Resume(who, out _) is MinionResume looked)
                {
                    QuietSkillPoints.Look(looked);
                }
            }));
            Game.GetMinionIdentity(Game.CurrentlySelectedMinion, out MinionIdentity live, out StoredMinionIdentity stored);
            MinionAssignablesProxy shown = live != null ? live.assignableProxy.Get() : stored != null ? stored.assignableProxy.Get() : null;
            if (ReferenceEquals(shown, who))
            {
                Chosen(row, button, 10f);
            }
            PcKit.Icon(row, "Face", face, 10f, 4f, 36f, 36f);
            return row;
        }

        private static void NameOn(RectTransform row, string name, float right, Color colour)
        {
            const float overlap = 2f;
            const float h = DupeRow + 2f * overlap;
            float w = right - 61f;
            // A long name takes two lines, and only then smaller letters.
            LocText label = PcKit.Label(row, "Name", string.Empty, 57f, -overlap, w, h, PcKit.SizeFor(row, new[] { (name, w, h) }, 17f, DupeLineSpacing), colour, true);
            label.lineSpacing = DupeLineSpacing;
            PcKit.SetLines(label, name);
        }

        private void DrawDuplicant(Transform parent, MinionResume who, PcPlace place, float y, float w)
        {
            RectTransform row = PersonRow(parent, who.GetProperName(), PcPlaces.Face(who.GetIdentity), who.GetIdentity.assignableProxy.Get(), y, w);
            float right = w - 10f;
            if (place != null)
            {
                right -= 24f;
                UnityEngine.UI.Image icon = PcKit.Icon(row, "Place", place.Icon, right, 10f, 24f, 24f, PcTheme.A(Color.white, 0.75f));
                icon.raycastTarget = true;
                PcKit.Tip(icon.gameObject, place.Name);
                right -= 9f;
            }
            int points = who.AvailableSkillpoints;
            if (points > 0)
            {
                right -= PointsChip(row, points.ToString(), QuietSkillPoints.NewPoints(who) > 0, right) + 9f;
            }
            else if (Need(who) > Morale(who))
            {
                float lowW = UiText.Width(PcScreensText.LowMorale, UiText.Body(15, T.Bad, true)) + 4f;
                right -= lowW;
                PcKit.Label(row, "LowMorale", PcScreensText.LowMorale, right, 0f, lowW, DupeRow, 15f, T.Bad, true).overflowMode = TextOverflowModes.Overflow;
                right -= 9f;
            }
            List<string> queue = SkillQueue.Queued(who.gameObject);
            if (queue != null && queue.Count > 0)
            {
                right -= 24f;
                RectTransform badge = Number(row, queue.Count, right, 10f);
                badge.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
                PcKit.Tip(badge.gameObject, string.Format(PcScreensText.Queued, string.Join("\n", queue.Select(NameOf))));
                right -= 9f;
            }
            NameOn(row, who.GetProperName(), right, T.T1);
        }

        /// <summary>Free skill points, in the badge's colour while there are new ones; returns its width.</summary>
        private static float PointsChip(Transform row, string points, bool fresh, float right)
        {
            Color ink = fresh ? T.Att : T.T1;
            float w = Mathf.Max(28f, 14f + UiText.Width(points, UiText.Body(17, ink, true)));
            RectTransform chip = PcKit.Rect(row, fresh ? "NewPoints" : "Points", right - w, 8f, w, 28f);
            UiKit.Image(chip, fresh ? PcTheme.A(T.Att, 0.14f) : PcTheme.A(T.Ink, 0.08f), PcShapes.Fill(8f, 0f));
            if (fresh)
            {
                UiKit.Image(UiKit.Fill(chip, "Ring"), T.Att, PcShapes.Outline(8f, 0f, 1.5f));
            }
            PcKit.Label(chip, "Count", points, 0f, 0f, w, 28f, 16.5f, ink, true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
            return w;
        }

        /// <summary>The round number of a queue.</summary>
        private static RectTransform Number(Transform parent, int number, float x, float y)
        {
            RectTransform badge = PcKit.Rect(parent, "Queued", x, y, 24f, 24f);
            UiKit.Image(badge, T.T1, PcShapes.Fill(12f, 0f));
            PcKit.Label(badge, "Number", number.ToString(), 0f, 0f, 24f, 24f, 14f, PcTheme.A(T.PanelBase, 1f), true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
            return badge;
        }

        private void DrawPage(RectTransform page, MinionResume who, float w, float h)
        {
            string name = who.GetProperName();
            Sprite face = PcPlaces.Face(who.GetIdentity);
            PageHead(page, face, name, w);
            float x = 50f + UiText.Width(name, UiText.Head(27, T.T0)) + 26f;
            int points = who.AvailableSkillpoints;
            float pointsW = Fact(page, x, string.Format(points == 1 ? PcScreensText.SkillPoint : PcScreensText.SkillPoints, Strong(points.ToString(), T.T0)), Game.experienceBarTooltip);
            DrawExperience(page, who, x, pointsW);
            x += pointsW + 30f;
            string hat = HatOf(who);
            float hatRoom = 60f + UiText.Width(PcScreensText.Hat, UiText.Body(17, T.T1, true)) + (string.IsNullOrEmpty(hat) ? 0f : 46f);
            gauge = PcKit.Rect(page, "Morale", x, 0f, w - x - hatRoom, PageHeadHeight);
            DrawMorale(who, null);
            RectTransform over = PcKit.Rect(page, "MoraleOpen", x - 8f, -4f, Mathf.Min(gauge.sizeDelta.x + 8f, moraleWidth + 16f), PageHeadHeight - 2f);
            PopupButton(Clickable(over, Color.clear, PcTheme.A(T.Ink, 0.08f), 8f, () => { }), PcMorale.Key);
            PcKit.Tip(over.gameObject, GetTip(Game.expectationsTooltip));
            TextButton(page, PcScreensText.Hat, null, w, 2f, true, null, out PcButton hatButton);
            PopupButton(hatButton, "hat");
            if (!string.IsNullOrEmpty(hat))
            {
                PcKit.Icon(page, "HatNow", Assets.GetSprite(hat), w - ((RectTransform)hatButton.transform).sizeDelta.x - 46f, 2f, 36f, 36f);
            }

            UiScroll scroll = Scroll(page, "Tree", 0f, PageHeadHeight, w, h - PageHeadHeight);
            List<Row> rows = Rows(who.GetIdentity.model);
            BionicUpgradesMonitor.Instance bionic = Bionic(who);
            List<Tag> boosters = bionic == null ? null : Assets.GetPrefabsWithTag(GameTags.BionicUpgrade).Select(prefab => prefab.PrefabID()).ToList();
            float total = rows.Count * TreeRow + (boosters != null ? 60f + boosters.Count * BoosterRow : 0f);
            w -= total > h - PageHeadHeight ? UiScroll.BarWidth + 6f : 2f;
            RectTransform tree = PcKit.Rect(scroll.Content, "Tree", 0f, 0f, w, rows.Count * TreeRow);
            DrawTree(tree, who, rows, w);
            float y = rows.Count * TreeRow;
            if (boosters != null)
            {
                y = DrawBoosters(scroll.Content, who, bionic, boosters, y + 24f, Mathf.Min(w, 620f));
            }
            scroll.ContentHeight = y;
            Restore("Tree");
        }

        /// <summary>How far the next skill point is, under how many there are.</summary>
        private static void DrawExperience(Transform page, MinionResume who, float x, float w)
        {
            float from = MinionResume.CalculatePreviousExperienceBar(who.TotalSkillPointsGained), to = MinionResume.CalculateNextExperienceBar(who.TotalSkillPointsGained);
            float share = Mathf.Clamp01((who.TotalExperienceGained - from) / Mathf.Max(to - from, 0.001f));
            RectTransform track = PcKit.Rect(page, "Experience", x, GaugeTop + 4f, w, 6f);
            UiKit.Image(track, PcTheme.A(T.Ink, 0.13f), PcShapes.Fill(3f, 0f));
            UiKit.Image(PcKit.Rect(track, "Fill", 0f, 0f, Mathf.Max(6f, share * w), 6f), T.Att, PcShapes.Fill(3f, 0f));
        }

        /// <summary>
        /// Morale, a block a point: full for what the skills need, empty for what is spare, red for what is missing. With
        /// <paramref name="skill"/> pointed at, also what it and those before it would take.
        /// </summary>
        private void DrawMorale(MinionResume who, Skill skill)
        {
            foreach (Transform old in gauge)
            {
                UiKit.Destroy(old);
            }
            HashSet<Skill> all = new HashSet<Skill>();
            if (skill != null)
            {
                Missing(who, skill, all);
            }
            float before = Need(who), need = before + all.Sum(one => one.GetMoraleExpectation());
            float had = Morale(who), morale = had + all.Count(who.HasSkillAptitude);
            float factW = Fact(gauge, 0f, string.Format(all.Count > 0 ? PcScreensText.MoraleWouldNeed : PcScreensText.MoraleNeeds, Strong(morale.ToString(), T.T0), Strong(need.ToString(), need > morale ? T.Bad : T.T0)),
                Game.expectationsTooltip);
            PcKit.Icon(gauge, "Opens", PcGlyphs.Chevron, factW + 6f, 7f, 13f, 13f, T.T2);
            int blocks = Mathf.Max(0, Mathf.RoundToInt(Mathf.Max(morale, need)));
            moraleWidth = Mathf.Max(factW + 20f, blocks > 0 ? Mathf.Min(20f, gauge.sizeDelta.x / blocks) * blocks : 0f);
            if (blocks == 0)
            {
                return;
            }
            float step = Mathf.Min(20f, gauge.sizeDelta.x / blocks), size = Mathf.Max(1.5f, step - Mathf.Min(3f, step * 0.3f));
            for (int i = 0; i < blocks; i++)
            {
                bool needed = i < need, there = i < morale, added = needed && i >= before;
                RectTransform block = PcKit.Rect(gauge, "Block", i * step, GaugeTop - 1f, size, 15f);
                float corner = Mathf.Min(3f, size / 2f);
                if (needed)
                {
                    UiKit.Image(block, !there ? T.Bad : added ? T.Acc : T.Good, PcShapes.Fill(corner, 0f));
                }
                else
                {
                    UiKit.Image(block, PcTheme.A(T.Good, i >= had ? 0.4f : 0.16f), PcShapes.Fill(corner, 0f));
                    UiKit.Image(UiKit.Fill(block, "Edge"), PcTheme.A(T.Good, 0.6f), PcShapes.Outline(corner, 0f, 1f));
                }
            }
        }

        private static string GetTip(ToolTip game) => game != null && game.multiStringToolTips.Count > 0 ? game.GetMultiString(0) : null;

        private static string Strong(string text, Color colour) => "<b><color=#" + ColorUtility.ToHtmlStringRGB(colour) + ">" + text + "</color></b>";

        /// <summary>A short text of the header with the tooltip the game made for it; returns its width.</summary>
        private static float Fact(Transform parent, float x, string text, ToolTip game)
        {
            LocText label = PcKit.Label(parent, "Fact", string.Empty, x, 0f, 400f, 26f, 16.5f, T.T2);
            label.richText = true;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = true;
            label.SetText(text);
            float w = label.GetPreferredValues(text).x;
            label.rectTransform.sizeDelta = new Vector2(w, 26f);
            if (game != null && game.multiStringToolTips.Count > 0)
            {
                PcKit.Tip(label.gameObject, game.GetMultiString(0));
            }
            return w;
        }

        // ---- The tree ----

        /// <summary>
        /// The skills of a kind of Duplicant, by the game's groups in its order. In a group a skill goes on the row of the one
        /// it needs, or on a new row where that place is taken.
        /// </summary>
        private static List<Row> Rows(Tag model)
        {
            List<Row> rows = new List<Row>();
            foreach (SkillGroup group in Db.Get().SkillGroups.resources)
            {
                List<Row> own = new List<Row>();
                foreach (Skill skill in Game.GetSkillsBySkillGroup(group.Id).Where(skill => global::Game.IsCorrectDlcActiveForCurrentSave(skill)
                    && (skill.requiredDuplicantModel == null || skill.requiredDuplicantModel == model.Name)).OrderBy(skill => skill.tier))
                {
                    Row row = own.Find(r => !r.Cells.ContainsKey(skill.tier) && r.Cells.Values.Any(cell => skill.priorSkills.Contains(cell.Id)));
                    if (row == null)
                    {
                        row = new Row { Group = group, First = own.Count == 0 };
                        own.Add(row);
                    }
                    row.Cells[skill.tier] = skill;
                }
                rows.AddRange(own);
            }
            return rows;
        }

        /// <summary>The bionic skills are one group without a name: their rows are named after what they give.</summary>
        private static string RowName(Row row)
        {
            if (!string.IsNullOrEmpty(row.Group.Name))
            {
                return row.First ? UiText.Plain(row.Group.Name) : string.Empty;
            }
            switch (row.Cells.OrderBy(cell => cell.Key).First().Value.Id)
            {
                case "BionicsA1": return PcScreensText.Boosters;
                case "BionicsB1": return PcScreensText.Gears;
                case "BionicsC1": return PcScreensText.Schematics;
                case "BionicsD1": return PcScreensText.Hardware;
                default: return string.Empty;
            }
        }

        private void DrawTree(RectTransform tree, MinionResume who, List<Row> rows, float w)
        {
            lines = PcLines.Add(tree);
            float nameW = PcLayout.Tight ? 150f : 158f;
            float gap = PcLayout.Tight ? 26f : 36f;
            int tiers = Mathf.Max(Tiers, rows.Count == 0 ? 0 : rows.Max(row => row.Cells.Keys.Max()) + 1);
            // The last column holds one skill: it gives the others some of its room.
            float last = PcLayout.Tight ? 1f : 0.89f;
            float boxW = (w - nameW - (tiers - 1) * gap) / (tiers - 1 + last);
            List<string> queue = SkillQueue.Queued(who.gameObject) ?? new List<string>();
            string waiting = SkillQueue.Waiting(who);
            // One edge for all the names, also in a row without a picture; a bionic's rows have none.
            float textW = nameW - (rows.Any(row => !string.IsNullOrEmpty(row.Group.choreGroupIcon)) ? IconRoom : 0f) - 6f;
            float rowSize = PcKit.SizeFor(tree, rows.Select(row => (RowName(row), textW, TreeRow)), 16.5f, 0f);
            float skillSize = PcKit.SizeFor(tree, rows.SelectMany(row => row.Cells).Select(cell => (NameOf(cell.Value.Id), SkillTextWidth(cell.Key == tiers - 1 ? boxW * last : boxW), BoxHeight - 2f)),
                PcLayout.Tight ? 13f : 14f, SkillLineSpacing);
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                float y = i * TreeRow;
                bool can = who.IsAbleToLearnSkill(row.Cells.First().Value.Id);
                DrawRowName(tree, row, y, nameW - 6f - textW, textW, rowSize, can);
                if (!can)
                {
                    if (row.First)
                    {
                        LocText cant = PcKit.Label(tree, "Cant", PcScreensText.Cant, nameW, y, boxW, TreeRow, 16f, T.T3);
                        who.GetComponent<Traits>().IsChoreGroupDisabled(row.Group.choreGroupID, out Trait trait);
                        cant.raycastTarget = true;
                        PcKit.Tip(cant.gameObject, trait != null ? UiText.Plain(trait.Name) : string.Empty);
                    }
                    continue;
                }
                foreach (KeyValuePair<int, Skill> cell in row.Cells)
                {
                    DrawSkill(tree, who, cell.Value, queue, waiting, nameW + cell.Key * (boxW + gap), y + (TreeRow - BoxHeight) / 2f, cell.Key == tiers - 1 ? boxW * last : boxW, skillSize);
                }
            }
            DrawLines(who, gap);
        }

        private static void DrawRowName(Transform tree, Row row, float y, float x, float nameW, float size, bool can)
        {
            string name = RowName(row);
            if (name.Length == 0)
            {
                return;
            }
            string icon = row.Group.choreGroupIcon;
            if (!string.IsNullOrEmpty(icon))
            {
                // The one of Building is a white status icon, the others are coloured pictures.
                Color tint = icon.StartsWith("status_item", StringComparison.Ordinal) ? T.T0 : Color.white;
                PcKit.Icon(tree, "GroupIcon", Assets.GetSprite(icon), 0f, y + 14f, 28f, 28f, PcTheme.A(tint, can ? 1f : 0.35f));
            }
            LocText label = PcKit.Label(tree, "Group", string.Empty, x, y, nameW, TreeRow, size, can ? T.T1 : T.T3, true);
            PcKit.SetLines(label, name);
        }

        /// <summary>Its number stays on the line of its last word.</summary>
        private static string NameOf(string id) => UiText.Plain(Db.Get().Skills.Get(id).Name).Replace(" I", "\u00A0I");

        private static float SkillIcon => PcLayout.Tight ? 27f : 32f;

        private static float SkillTextLeft => 6f + SkillIcon + 7f;

        /// <summary>The room of a skill's name. On a small screen its number or tick is on the box's corner.</summary>
        private static float SkillTextWidth(float w) => w - SkillTextLeft - (PcLayout.Tight ? 5f : 35f);

        private void DrawSkill(RectTransform tree, MinionResume who, Skill skill, List<string> queue, string waiting, float x, float y, float w, float size)
        {
            bool learned = who.HasMasteredSkill(skill.Id);
            bool can = !learned && who.CanMasterSkill(who.GetSkillMasteryConditions(skill.Id));
            int place = learned ? 0 : queue.IndexOf(skill.Id) + 1;
            bool lit = learned || can && place == 0;
            RectTransform box = PcKit.Rect(tree, "Skill " + skill.Id, x, y, w, BoxHeight);
            boxes[skill.Id] = box;
            bool full = T.FullBoxes;
            Color rest = learned ? Mix(T.Good, 0.16f) : lit ? Mix(T.Acc, full ? 0f : 0.24f) : Mix(T.Ink, full ? 0.07f : 0.04f);
            PcButton button = Clickable(box, rest, learned ? rest : lit ? Mix(T.Acc, full ? 0.16f : 0.45f) : Mix(T.Ink, 0.1f), 10f, () => Press(skill.Id));
            button.Silent = true;
            button.Hovered = over => Trace(over ? skill : null);
            UiKit.Image(UiKit.Fill(box, "Edge"), learned ? T.Good : lit ? T.Acc : place > 0 ? T.T2 : PcTheme.A(T.Ink, full ? 0.32f : 0.16f), PcShapes.Outline(10f, 0f, lit && !learned ? full ? 2.5f : 2f : 1.5f));
            float icon = SkillIcon;
            UnityEngine.UI.Image badge = PcKit.Icon(box, "Badge", Assets.GetSprite(skill.badge), 6f, (BoxHeight - icon) / 2f, icon, icon, PcTheme.A(Color.white, lit || place > 0 ? 1f : 0.5f));
            if (!lit && place == 0)
            {
                badge.material = GlobalResources.Instance().AnimMaterialUIDesaturated;
            }
            bool liked = who.HasSkillAptitude(skill) && !who.HasBeenGrantedSkill(skill);
            float markX = PcLayout.Tight ? w - 14f : w - 32f, markY = PcLayout.Tight ? -8f : liked ? 0f : 9f;
            if (learned)
            {
                if (PcLayout.Tight)
                {
                    UiKit.Image(PcKit.Rect(box, "LearnedBack", markX, markY, 20f, 20f), Mix(T.Good, 0.16f), PcShapes.Fill(10f, 0f));
                    PcKit.Icon(box, "Learned", UiGlyphs.Check, markX + 3f, markY + 3f, 14f, 14f, T.Good);
                }
                else
                {
                    PcKit.Icon(box, "Learned", UiGlyphs.Check, w - 26f, liked ? 3f : 12f, 18f, 18f, T.Good);
                }
            }
            else if (place > 0)
            {
                Number(box, place, markX, markY);
            }
            if (liked)
            {
                // As in the game, on every skill of an interest; a number or tick stands over it, on a small screen beside it.
                bool marked = learned || place > 0;
                float heart = marked && !PcLayout.Tight ? 17f : 20f;
                PcKit.Icon(box, "Interest", Heart(out Color colour), PcLayout.Tight ? marked ? w - 38f : w - 16f : w - 17f - heart / 2f, PcLayout.Tight ? -8f : marked ? BoxHeight - heart - 1f : (BoxHeight - heart) / 2f, heart, heart, colour);
            }
            LocText label = PcKit.Label(box, "Name", string.Empty, SkillTextLeft, 1f, SkillTextWidth(w), BoxHeight - 2f, size, lit || place > 0 ? T.T0 : T.T2, true);
            label.lineSpacing = SkillLineSpacing;
            PcKit.SetLines(label, NameOf(skill.Id), false);
            PcKit.Tip(box.gameObject, Tooltip(who, skill, learned, can, place, waiting));
        }

        /// <summary>The game's mark of an interest.</summary>
        private static Sprite Heart(out Color colour)
        {
            UnityEngine.UI.Image image = ManagementMenu.Instance.skillsScreen.Prefab_skillWidget.GetComponent<SkillWidget>().aptitudeBox.GetComponentsInChildren<UnityEngine.UI.Image>(true).Last(one => one.sprite != null);
            colour = image.color;
            return image.sprite;
        }

        private static string Tooltip(MinionResume who, Skill skill, bool learned, bool can, int place, string waiting)
        {
            List<string> text = new List<string> { "<b>" + NameOf(skill.Id) + "</b>", SkillWidget.SkillPerksString(skill) };
            if (learned)
            {
                if (who.HasBeenGrantedSkill(skill))
                {
                    text.Add(string.Format(UI.SKILLS_SCREEN.ASSIGNMENT_REQUIREMENTS.MASTERY.SKILL_GRANTED, who.GetProperName(), NameOf(skill.Id)));
                }
                return string.Join("\n\n", text);
            }
            List<string> missing = skill.priorSkills.Where(id => !who.HasMasteredSkill(id)).Select(NameOf).ToList();
            if (missing.Count > 0)
            {
                text.Add(string.Format(PcScreensText.After, string.Join(", ", missing)));
            }
            // With the skills it still needs before it.
            HashSet<Skill> all = new HashSet<Skill>();
            Missing(who, skill, all);
            float morale = Morale(who) + all.Count(who.HasSkillAptitude);
            float need = Need(who) + all.Sum(one => one.GetMoraleExpectation());
            text.Add(string.Format(PcScreensText.MoraleWouldNeed, morale, need > morale ? Strong(need.ToString(), T.Bad) : need.ToString()));
            if (skill.Id == waiting)
            {
                text.Add(SkillQueue.WaitingText(who));
            }
            LocString hint = can ? PcScreensText.ClickToLearn : place > 0 ? PcScreensText.ClickToUnqueue
                : SkillQueue.QueueLength(who.gameObject) >= 0 ? PcScreensText.ClickToQueue : null;
            if (hint != null)
            {
                text.Add(hint);
            }
            return string.Join("\n\n", text);
        }

        private static void Missing(MinionResume who, Skill skill, HashSet<Skill> into)
        {
            if (!who.HasMasteredSkill(skill.Id) && into.Add(skill))
            {
                foreach (string id in skill.priorSkills)
                {
                    Missing(who, Db.Get().Skills.Get(id), into);
                }
            }
        }

        /// <summary>A click on the game's own box: it learns, or <see cref="SkillQueue"/> queues, with their sounds.</summary>
        private void Press(string id)
        {
            SkillWidget widget = Game.GetSkillWidget(id);
            PointerEventData click = new PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = PointerEventData.InputButton.Left };
            Change(() =>
            {
                widget.OnPointerDown(click);
                widget.OnPointerClick(click);
            });
        }

        private void DrawLines(MinionResume who, float gap)
        {
            foreach (KeyValuePair<string, RectTransform> box in boxes)
            {
                Skill skill = Db.Get().Skills.Get(box.Key);
                foreach (string prior in skill.priorSkills)
                {
                    if (boxes.TryGetValue(prior, out RectTransform from))
                    {
                        Vector2 a = from.anchoredPosition, b = box.Value.anchoredPosition;
                        lines.Lines.Add(new PcLines.Line
                        {
                            From = prior,
                            To = skill.Id,
                            Start = new Vector2(a.x + from.sizeDelta.x, -a.y + BoxHeight / 2f),
                            End = new Vector2(b.x, -b.y + BoxHeight / 2f),
                            Bend = b.x - gap / 2f,
                        });
                    }
                }
            }
            Colour(who);
        }

        /// <summary>While the pointer is on a skill, the way to it is lit.</summary>
        private void Trace(Skill skill)
        {
            MinionResume who = Resume(Game.CurrentlySelectedMinion, out _);
            if (lines == null || who == null)
            {
                return;
            }
            way.Clear();
            if (skill != null)
            {
                Before(skill);
            }
            Colour(who);
            DrawMorale(who, skill != null && !who.HasMasteredSkill(skill.Id) ? skill : null);
        }

        private void Before(Skill skill)
        {
            if (way.Add(skill.Id))
            {
                foreach (string prior in skill.priorSkills)
                {
                    Before(Db.Get().Skills.Get(prior));
                }
            }
        }

        private void Colour(MinionResume who)
        {
            foreach (PcLines.Line line in lines.Lines)
            {
                bool lit = way.Contains(line.To);
                line.Width = lit ? 3.5f : 2.5f;
                line.Colour = lit ? T.T0 : who.HasMasteredSkill(line.To) ? T.Good
                    : who.HasMasteredSkill(line.From) && who.CanMasterSkill(who.GetSkillMasteryConditions(line.To)) ? T.Acc : Mix(T.Ink, 0.2f);
            }
            // The lit ones over the others where they share a way.
            lines.Lines.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            lines.SetVerticesDirty();
        }

        private int Rank(PcLines.Line line) => way.Contains(line.To) ? 3 : line.Colour == T.Good ? 2 : line.Colour == T.Acc ? 1 : 0;

        // ---- Boosters ----

        private float DrawBoosters(Transform parent, MinionResume who, BionicUpgradesMonitor.Instance bionic, List<Tag> boosters, float y, float w)
        {
            Caption(parent, string.Format(PcScreensText.BoostersOf, bionic.AssignedSlotCount, bionic.UnlockedSlotCount), 0f, y, w);
            y += 26f;
            WorldContainer world = ClusterManager.Instance.GetWorld(who.GetMyWorldId());
            foreach (Tag booster in boosters)
            {
                GameObject prefab = Assets.GetPrefab(booster);
                List<Pickupable> found = world.worldInventory.CreatePickupablesList(booster);
                int stock = found == null ? 0 : found.Count(one => one.GetComponent<Assignable>().assignee == null);
                int own = bionic.CountBoosterAssignments(booster);
                RectTransform row = PcKit.Rect(parent, "Booster " + booster.Name, 0f, y, w, BoosterRow);
                PcKit.Rule(row, "Rule", 0f, 0f, w, 1f);
                UiKit.Image(UiKit.Fill(row, "Hit"), Color.clear, null, true);
                PcKit.Tip(row.gameObject, "<b>" + prefab.GetProperName() + "</b>\n\n" + BionicUpgradeComponentConfig.UpgradesData[booster].stateMachineDescription
                    + "\n\n" + BionicUpgradeComponentConfig.GetColonyBoosterAssignmentString(booster.Name));
                bool idle = stock == 0 && own == 0;
                PcKit.Icon(row, "Icon", Def.GetUISprite(prefab).first, 0f, 6f, 32f, 32f, PcTheme.A(Color.white, idle ? 0.45f : 1f));
                PcKit.SetLines(PcKit.Label(row, "Name", string.Empty, 42f, 0f, w - 42f - 238f, BoosterRow, 16.5f, idle ? T.T3 : T.T1, true), UiText.Plain(prefab.GetProperName()));
                PcKit.Label(row, "Stock", string.Format(PcScreensText.InStock, stock), w - 232f, 0f, 110f, BoosterRow, 15f, stock > 0 ? T.T2 : T.T3, false, false, TextAlignmentOptions.Right);
                Step(row, "Less", UiGlyphs.Minus, w - 110f, own > 0, () => Change(() => Remove(bionic, booster)));
                PcKit.Label(row, "Own", own.ToString(), w - 76f, 0f, 40f, BoosterRow, 17f, own > 0 ? T.T0 : T.T3, true, false, TextAlignmentOptions.Center);
                Step(row, "More", UiGlyphs.Plus, w - 34f, stock > 0 && bionic.AssignedSlotCount < bionic.UnlockedSlotCount, () => Change(() => Game.IncrementBoosterAssignment(booster)));
                y += BoosterRow;
            }
            return y;
        }

        private static void Step(RectTransform row, string name, Sprite icon, float x, bool can, System.Action click)
        {
            PcButton button = PcKit.Button(row, name, x, 6f, 32f, 32f, icon, 15f, null, null, can ? click : null);
            button.IconTint = T.T1;
            button.RestColour = PcTheme.A(T.Ink, can ? 0.08f : 0.03f);
            button.HoverColour = PcTheme.A(T.Ink, can ? 0.18f : 0.03f);
            button.Dim = !can;
            button.Refresh();
        }

        /// <summary>Takes one off, one not installed yet first. The game's own minus button does nothing in this version.</summary>
        private static void Remove(BionicUpgradesMonitor.Instance bionic, Tag booster)
        {
            bionic.upgradeComponentSlots.Where(slot => slot.assignedUpgradeComponent != null && slot.assignedUpgradeComponent.PrefabID() == booster)
                .OrderBy(slot => slot.HasUpgradeInstalled).FirstOrDefault()?.GetAssignableSlotInstance().Unassign();
            Game.RefreshBoosters();
        }

        // ---- Hats ----

        protected override Vector2 DrawPopup(string key, RectTransform panel)
        {
            MinionResume who = Resume(Game.CurrentlySelectedMinion, out _);
            if (key == PcMorale.Key)
            {
                const float side = 380f;
                PcPage lists = new PcPage(panel, side);
                PcMorale.Draw(lists, who.gameObject);
                return new Vector2(side, lists.Y + 12f);
            }
            List<MinionResume.HatInfo> hats = who.GetAllHats();
            const float w = 300f, row = 42f;
            float h = Mathf.Min((hats.Count + 1) * row, 10f * row);
            UiScroll scroll = Scroll(panel, "Hats", 8f, 8f, w - 16f, h);
            string now = HatOf(who);
            DrawHat(scroll.Content, who, PcScreensText.NoHat, null, string.IsNullOrEmpty(now), 0f, w - 26f);
            for (int i = 0; i < hats.Count; i++)
            {
                DrawHat(scroll.Content, who, hats[i].Source, hats[i].Hat, hats[i].Hat == now, (i + 1) * row, w - 26f);
            }
            scroll.ContentHeight = (hats.Count + 1) * row;
            Restore("Hats");
            return new Vector2(w, h + 16f);
        }

        private void DrawHat(Transform parent, MinionResume who, string name, string hat, bool on, float y, float w)
        {
            RectTransform row = PcKit.Rect(parent, "Hat " + (hat ?? "none"), 0f, y, w, 42f);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.12f), 8f, () =>
            {
                ClosePopup();
                Change(() => WearHat(who, hat));
            });
            if (on)
            {
                Chosen(row, button, 8f);
            }
            PcKit.Icon(row, "Icon", Assets.GetSprite(hat ?? "hat_role_none"), 8f, 5f, 32f, 32f);
            PcKit.SetLines(PcKit.Label(row, "Name", string.Empty, 50f, 0f, w - 58f, 42f, 16f, T.T1, true), UiText.Plain(name));
        }
    }
}
