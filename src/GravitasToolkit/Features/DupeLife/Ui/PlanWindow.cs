using System.Collections.Generic;
using GravitasToolkit.Core;
using GravitasToolkit.Features.DupeLife.Events;
using GravitasToolkit.Features.DupeLife.Social;
using Klei.AI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.DupeLife.Ui
{
    /// <summary>
    /// "Plan an event", opened by clicking a cycle of the colony screen's calendar: what (party, dinner, celebration),
    /// when (one of the 14 cycles shown), where (a Recreation Room), who, the cake and the baker. Choices step with the
    /// arrows (or a click on the value). A cycle that already holds a player's event opens it to change or call off.
    /// Modal, like the game's own; Escape or Cancel closes it without a change.
    /// </summary>
    internal sealed class PlanWindow : KModalScreen
    {
        private const float Width = 440f;
        private const float LabelWidth = 70f;

        public static PlanWindow Current { get; private set; }

        private int firstCycle;
        private PlannedEvent editing;

        // The choice being made.
        internal EventKind kind = EventKind.Party;
        internal int cycle;
        internal int roomIndex;
        internal int whoIndex;
        internal int otherIndex;
        internal int bakerIndex;

        private readonly List<Room> rooms = new List<Room>();
        private readonly List<MinionIdentity> dupes = new List<MinionIdentity>();
        private readonly List<MinionIdentity> bakers = new List<MinionIdentity>();

        private readonly LocText[] kindLabels = new LocText[3];
        private readonly Image[] kindBoxes = new Image[3];
        private static readonly EventKind[] Kinds = { EventKind.Party, EventKind.Dinner, EventKind.Celebration };
        private Selector when, where, who, with, baker;
        private GameObject whoEveryoneRow, cakeRow;
        private LocText whoEveryone, effect, problem;
        private Image cakeArt;
        private Selector cakeChoice;
        private readonly List<CakeVariant> cakes = CakeVariants.Available();
        internal int cakeIndex;
        private LocText okLabel;
        private Image okBox;
        private GameObject callOff;

        public bool CanPlan { get; private set; }

        /// <summary>Opens the window for <paramref name="shownCycleIndex"/> (the game's cycle index); with an event of the player's on that cycle, opens it.</summary>
        public static PlanWindow Open(int cycleIndex)
        {
            LifePlanner planner = LifePlanner.Instance;
            if (!LifePlanner.Running || planner == null || GameScreenManager.Instance == null)
            {
                return null;
            }
            if (Current != null)
            {
                Current.Deactivate();
            }
            RectTransform rt = UiBits.Rect(GameScreenManager.Instance.ssOverlayCanvas.transform, "DupeLifePlanWindow");
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.gameObject.SetActive(false);
            PlanWindow w = rt.gameObject.AddComponent<PlanWindow>();
            w.firstCycle = SocialLedger.Cycle;
            w.cycle = Mathf.Clamp(cycleIndex, w.firstCycle, w.firstCycle + ColonyLifeScreen.CalendarDays - 1);
            bool cakes = LifePlanner.CakeArt;
            if (!cakes)
            {
                w.kind = EventKind.Dinner;
            }
            foreach (PlannedEvent p in planner.Plans)
            {
                if (!p.Standing && p.Cycle == w.cycle && p.Kind != EventKind.Memorial && (cakes || !p.NeedsCake))
                {
                    w.editing = p;
                    break;
                }
            }
            w.Gather();
            rt.gameObject.SetActive(true);
            Current = w;
            return w;
        }

        public override void OnPrefabInit()
        {
            base.OnPrefabInit();
            try
            {
                Build();
                Fill();
            }
            catch (System.Exception e)
            {
                Log.WarnOnce("PlanWindow.Build", e);
            }
        }

        protected override void OnCleanUp()
        {
            if (Current == this)
            {
                Current = null;
            }
            base.OnCleanUp();
        }

        private void Gather()
        {
            rooms.AddRange(LifePlanner.RecRooms());
            foreach (MinionIdentity m in Components.LiveMinionIdentities.Items)
            {
                if (m != null)
                {
                    dupes.Add(m);
                }
            }
            dupes.Sort((a, b) => string.CompareOrdinal(a.GetProperName(), b.GetProperName()));
            bakers.AddRange(dupes);
            bakers.Sort((a, b) => Cooking(b).CompareTo(Cooking(a)));
            whoIndex = 0;
            otherIndex = dupes.Count > 1 ? 1 : 0;
            // A dinner starts on the first partners, if there are any.
            SocialLedger ledger = SocialLedger.Instance;
            if (ledger != null)
            {
                foreach (PairData p in ledger.Pairs)
                {
                    int a = IndexOf(p.A), b = IndexOf(p.B);
                    if (p.Tie == Tie.Partner && a >= 0 && b >= 0)
                    {
                        whoIndex = a;
                        otherIndex = b;
                        break;
                    }
                }
            }
            if (editing != null)
            {
                kind = editing.Kind;
                Room room = LifePlanner.RecRoomAt(editing.Cell);
                roomIndex = room != null ? Mathf.Max(0, rooms.IndexOf(room)) : 0;
                if (editing.Who != 0 && IndexOf(editing.Who) >= 0)
                {
                    whoIndex = IndexOf(editing.Who);
                }
                if (editing.Other != 0 && IndexOf(editing.Other) >= 0)
                {
                    otherIndex = IndexOf(editing.Other);
                }
                cakeIndex = Mathf.Max(0, cakes.FindIndex(v => v.Id == editing.Cake) + 1);
                bakerIndex = 0;
                for (int i = 0; i < bakers.Count; i++)
                {
                    if (SocialLedger.IdOf(bakers[i]) == editing.Baker)
                    {
                        bakerIndex = i + 1;
                    }
                }
            }
        }

        private int IndexOf(int id)
        {
            for (int i = 0; i < dupes.Count; i++)
            {
                if (SocialLedger.IdOf(dupes[i]) == id)
                {
                    return i;
                }
            }
            return -1;
        }

        private static float Cooking(MinionIdentity m)
        {
            AttributeInstance a = m.GetAttributes()?.Get(Db.Get().Attributes.Cooking);
            return a != null ? a.GetTotalValue() : 0f;
        }

        // ---- Layout ----

        private void Build()
        {
            VerticalLayoutGroup win = UiBits.Column(transform, "Window", 0f);
            RectTransform wrt = win.rectTransform();
            wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 0.5f);
            wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(Width, 0f);
            win.gameObject.AddComponent<CanvasRenderer>();
            win.gameObject.AddComponent<Image>().color = UiBits.DarkBack;
            Outline outline = win.gameObject.AddComponent<Outline>();
            outline.effectColor = UiBits.Hex(0x1a1c23);
            win.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            HorizontalLayoutGroup title = UiBits.Row(win.transform, "Title", 8f);
            UiBits.Pad(title, 12, 12, 8, 8);
            title.gameObject.AddComponent<CanvasRenderer>();
            title.gameObject.AddComponent<Image>().color = UiBits.DarkHead;
            LocText head = UiBits.Label(title.transform, "Head", 1.05f, UiBits.DarkText, bold: true, head: true);
            UiBits.SetText(head, LifeText.PlanTitle);
            head.characterSpacing = 4f;

            HorizontalLayoutGroup what = Row(win.transform, "What", LifeText.PlanWhat);
            HorizontalLayoutGroup seg = UiBits.Row(what.transform, "Seg", 1f);
            string[] names = { LifeText.PlanParty, LifeText.PlanDinner, LifeText.PlanCelebration };
            for (int i = 0; i < Kinds.Length; i++)
            {
                EventKind k = Kinds[i];
                kindLabels[i] = UiBits.TextButton(seg.transform, names[i], UiBits.DarkSeg, UiBits.Hex(0xc8ccd6), 0.9f, () => SetKind(k), out kindBoxes[i]);
                // Parties and celebrations need the Frosty Planet Pack (LifePlanner.CakeArt).
                kindBoxes[i].gameObject.SetActive(k == EventKind.Dinner || LifePlanner.CakeArt);
            }

            when = new Selector(Row(win.transform, "When", LifeText.PlanWhen).transform, d => Step(ref cycle, d, firstCycle, firstCycle + ColonyLifeScreen.CalendarDays - 1));
            where = new Selector(Row(win.transform, "Where", LifeText.PlanWhere).transform, d => Cycle(ref roomIndex, d, rooms.Count));
            HorizontalLayoutGroup everyone = Row(win.transform, "WhoEveryone", LifeText.PlanWho);
            whoEveryoneRow = everyone.gameObject;
            whoEveryone = UiBits.Label(everyone.transform, "Value", 0.95f, UiBits.DarkText);
            UiBits.Size(whoEveryone, flexWidth: 1f);
            who = new Selector(Row(win.transform, "Who", LifeText.PlanWho).transform, d => Cycle(ref whoIndex, d, dupes.Count));
            with = new Selector(Row(win.transform, "With", LifeText.PlanWith).transform, d => Cycle(ref otherIndex, d, dupes.Count));

            HorizontalLayoutGroup cake = Row(win.transform, "Cake", LifeText.PlanCake);
            cakeRow = cake.gameObject;
            cakeArt = UiBits.Box(cake.transform, "Art", Color.white);
            cakeArt.preserveAspect = true;
            UiBits.Size(cakeArt, 30f, 30f);
            cakeChoice = new Selector(cake.transform, d => Cycle(ref cakeIndex, d, cakes.Count + 1));
            UiBits.Tip(cakeRow, () => LifeText.PlanCakeTooltip);
            baker = new Selector(Row(win.transform, "Baker", LifeText.PlanBaker).transform, d => Cycle(ref bakerIndex, d, bakers.Count + 1));

            HorizontalLayoutGroup eff = UiBits.Row(win.transform, "Effect", 0f);
            UiBits.Pad(eff, 12, 12, 6, 6);
            Rule(eff.transform);
            effect = UiBits.Label(eff.transform, "Text", 0.9f, UiBits.Hex(0xc3c7d2), wrap: true);
            UiBits.Size(effect, flexWidth: 1f);
            HorizontalLayoutGroup warn = UiBits.Row(win.transform, "Problem", 0f);
            UiBits.Pad(warn, 12, 12, 0, 6);
            problem = UiBits.Label(warn.transform, "Text", 0.9f, UiBits.Warn, wrap: true);
            UiBits.Size(problem, flexWidth: 1f);

            HorizontalLayoutGroup buttons = UiBits.Row(win.transform, "Buttons", 8f, TextAnchor.MiddleRight);
            UiBits.Pad(buttons, 12, 12, 8, 8);
            Rule(buttons.transform);
            UiBits.TextButton(buttons.transform, LifeText.PlanCallOff, UiBits.Hex(0x6a3a3a), Color.white, 0.95f, CallOff, out Image off);
            off.GetComponent<LayoutGroup>().padding = new RectOffset(14, 14, 4, 5);
            callOff = off.gameObject;
            Image space = UiBits.Box(buttons.transform, "Space", Color.clear);
            UiBits.Size(space, flexWidth: 1f);
            UiBits.TextButton(buttons.transform, LifeText.PlanCancel, UiBits.Hex(0x4a4f60), Color.white, 0.95f, Deactivate, out Image cancel);
            cancel.GetComponent<LayoutGroup>().padding = new RectOffset(14, 14, 4, 5);
            okLabel = UiBits.TextButton(buttons.transform, LifeText.PlanOk, UiBits.DarkTabOn, Color.white, 0.95f, Confirm, out okBox);
            okBox.GetComponent<LayoutGroup>().padding = new RectOffset(14, 14, 4, 5);
            WindowMove.On(title.gameObject, wrt, "Plan");
        }

        private static void Rule(Transform row)
        {
            Image rule = UiBits.Box(row, "Rule", UiBits.DarkLine);
            rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rule.rectTransform.anchorMin = new Vector2(0f, 1f);
            rule.rectTransform.anchorMax = Vector2.one;
            rule.rectTransform.offsetMin = new Vector2(0f, -1f);
            rule.rectTransform.offsetMax = Vector2.zero;
        }

        private static HorizontalLayoutGroup Row(Transform parent, string name, string label)
        {
            HorizontalLayoutGroup row = UiBits.Row(parent, name, 8f);
            UiBits.Pad(row, 12, 12, 5, 5);
            Rule(row.transform);
            LocText l = UiBits.Label(row.transform, "Label", 0.95f, UiBits.DarkDim);
            UiBits.SetText(l, label);
            UiBits.Size(l, LabelWidth);
            return row;
        }

        private void Step(ref int value, int delta, int min, int max)
        {
            value = Mathf.Clamp(value + delta, min, max);
            Fill();
        }

        private void Cycle(ref int value, int delta, int count)
        {
            if (count > 0)
            {
                value = ((value + delta) % count + count) % count;
            }
            Fill();
        }

        private void SetKind(EventKind k)
        {
            kind = k;
            Fill();
        }

        // ---- Content ----

        private int WorldId()
        {
            Room room = Room();
            if (room != null)
            {
                return Grid.WorldIdx[LifePlanner.CellIn(room)];
            }
            return ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : 0;
        }

        private Room Room() => roomIndex >= 0 && roomIndex < rooms.Count ? rooms[roomIndex] : null;

        private MinionIdentity Who() => whoIndex >= 0 && whoIndex < dupes.Count ? dupes[whoIndex] : null;

        private MinionIdentity Other() => otherIndex >= 0 && otherIndex < dupes.Count ? dupes[otherIndex] : null;

        private MinionIdentity Baker() => bakerIndex > 0 && bakerIndex <= bakers.Count ? bakers[bakerIndex - 1] : null;

        internal void Fill()
        {
            if (when == null)
            {
                return;
            }
            for (int i = 0; i < Kinds.Length; i++)
            {
                bool on = Kinds[i] == kind;
                kindBoxes[i].color = on ? UiBits.DarkSegOn : UiBits.DarkSeg;
                kindLabels[i].color = on ? Color.white : UiBits.Hex(0xc8ccd6);
            }
            bool party = kind == EventKind.Party, dinner = kind == EventKind.Dinner, cake = !dinner;
            int shown = cycle + 1;
            when.Set(dinner ? string.Format(LifeText.PlanWhenDinner, shown) : cycle == firstCycle ? string.Format(LifeText.PlanWhenToday, shown) : string.Format(LifeText.PlanWhenValue, shown),
                cycle > firstCycle, cycle < firstCycle + ColonyLifeScreen.CalendarDays - 1);

            Room room = Room();
            where.Root.SetActive(cake);
            where.Set(room != null ? string.Format(LifeText.PlanWhereValue, room.GetProperName(), RoomBuildings(room)) : (string)LifeText.PlanNoRoom,
                rooms.Count > 1, rooms.Count > 1, room == null ? UiBits.Warn : UiBits.DarkText);

            whoEveryoneRow.SetActive(party);
            int world = WorldId(), onWorld = 0;
            foreach (MinionIdentity m in dupes)
            {
                onWorld += m.GetMyWorldId() == world ? 1 : 0;
            }
            UiBits.SetText(whoEveryone, string.Format(LifeText.PlanWhoEveryone, onWorld));
            who.Root.SetActive(!party);
            MinionIdentity a = Who(), b = Other();
            who.Set(kind == EventKind.Celebration && a != null ? string.Format(LifeText.PlanWhoFriends, a.GetProperName(), 1 + FriendsOf(a)) : a != null ? a.GetProperName() : "",
                dupes.Count > 1, dupes.Count > 1);
            with.Root.SetActive(dinner);
            with.Set(b != null ? b.GetProperName() : "", dupes.Count > 1, dupes.Count > 1);

            cakeRow.SetActive(cake);
            CakeVariant variant = CakeVariants.Pick(cakeIndex > 0 ? cakes[cakeIndex - 1].Id : "", world);
            float stored = variant.Stored(world);
            string what = string.Format(LifeText.PlanCakeValue, variant.Name(), variant.Units, variant.IngredientName) + " "
                + UiBits.Coloured(string.Format(LifeText.PlanStored, Mathf.FloorToInt(stored)), stored >= variant.Units ? UiBits.DarkDim : UiBits.Warn);
            cakeChoice.Set(cakeIndex == 0 ? string.Format(LifeText.PlanCakeAny, what) : what, true, true);
            KAnimFile art = LifePlanner.CakeArt ? variant.AnimFile : null;
            cakeArt.sprite = art != null ? Def.GetUISpriteFromMultiObjectAnim(art) : null;
            cakeArt.enabled = art != null;
            baker.Root.SetActive(cake);
            MinionIdentity c = Baker();
            int bake = Mathf.Max(firstCycle, cycle - 1);
            string bakeWhen = (bake + 1).ToString();
            if (c == null)
            {
                baker.Set(bake == firstCycle ? (string)LifeText.PlanBakerAnyNow : string.Format(LifeText.PlanBakerAny, bakeWhen), true, true);
            }
            else
            {
                int skill = Mathf.RoundToInt(Cooking(c));
                baker.Set(bake == firstCycle ? string.Format(LifeText.PlanBakerNow, c.GetProperName(), skill) : string.Format(LifeText.PlanBakerValue, c.GetProperName(), skill, bakeWhen),
                    true, true);
            }

            string company = UiBits.Coloured(LifeText.PlanCompany, UiBits.Friend);
            switch (kind)
            {
                case EventKind.Party:
                    UiBits.SetText(effect, string.Format(LifeText.PlanEffectParty, company, LifePlanner.BonusCycles));
                    break;
                case EventKind.Celebration:
                    UiBits.SetText(effect, string.Format(LifeText.PlanEffectCelebration, a != null ? a.GetProperName() : "", company));
                    break;
                default:
                    UiBits.SetText(effect, string.Format(LifeText.PlanEffectDinner, company));
                    break;
            }

            string trouble = null;
            if (cake && room == null)
            {
                trouble = LifeText.PlanNoRoom;
            }
            else if (dinner && (a == null || b == null || a == b))
            {
                trouble = LifeText.PlanNeedTwo;
            }
            CanPlan = trouble == null && (!(kind == EventKind.Celebration) || a != null);
            UiBits.SetText(problem, trouble ?? "");
            UiBits.SetActive(problem.transform.parent, trouble != null);
            okBox.color = CanPlan ? UiBits.DarkTabOn : UiBits.Hex(0x4a4f60);
            okLabel.color = CanPlan ? Color.white : UiBits.DarkDim;
            UiBits.SetText(okLabel, editing != null ? LifeText.PlanSave : LifeText.PlanOk);
            callOff.SetActive(editing != null);
        }

        private static string RoomBuildings(Room room)
        {
            List<string> names = new List<string>();
            foreach (KPrefabID b in room.buildings)
            {
                if (b != null && b.HasTag(RoomConstraints.ConstraintTags.RecBuilding))
                {
                    string n = b.GetProperName();
                    if (!names.Contains(n))
                    {
                        names.Add(n);
                    }
                }
            }
            if (names.Count > 2)
            {
                names.RemoveRange(2, names.Count - 2);
                names.Add("…");
            }
            return string.Join(", ", names.ToArray());
        }

        private static int FriendsOf(MinionIdentity m)
        {
            SocialLedger ledger = SocialLedger.Instance;
            if (ledger == null)
            {
                return 0;
            }
            int id = SocialLedger.IdOf(m), count = 0;
            Dictionary<int, MinionIdentity> live = SocialLedger.LiveById();
            foreach (PairData p in ledger.Pairs)
            {
                if (p.Involves(id) && live.ContainsKey(p.Other(id)) && (p.Tie == Tie.Friend || p.Tie == Tie.BestFriend || p.Tie == Tie.Partner))
                {
                    count++;
                }
            }
            return count;
        }

        // ---- Buttons ----

        /// <summary>Plans the event (or saves the one being changed) and closes.</summary>
        public void Confirm()
        {
            LifePlanner planner = LifePlanner.Instance;
            if (!CanPlan || planner == null)
            {
                return;
            }
            PlannedEvent p = editing != null && planner.Find(editing.Id) != null ? editing : null;
            if (p != null && p.Kind != kind)
            {
                planner.Remove(p.Id);
                p = null;
            }
            if (p == null)
            {
                p = planner.Add(kind, cycle);
            }
            else if (p.Cycle != cycle && !p.Running)
            {
                // Moving an event takes back a cake already placed (its ingredients drop), so it is baked again in time.
                DupeLifeCake old = planner.CakeOf(p.Id);
                if (old != null && cycle > p.Cycle)
                {
                    old.Remove();
                }
                p.Cycle = cycle;
            }
            Room room = Room();
            if (kind != EventKind.Dinner && room != null && LifePlanner.RecRoomAt(p.Cell) != room)
            {
                planner.CakeOf(p.Id)?.Remove();
                p.Cell = LifePlanner.CellIn(room);
            }
            p.Who = kind == EventKind.Party ? 0 : SocialLedger.IdOf(Who());
            p.Other = kind == EventKind.Dinner ? SocialLedger.IdOf(Other()) : 0;
            p.Baker = kind == EventKind.Dinner ? 0 : SocialLedger.IdOf(Baker());
            string chosenCake = cakeIndex > 0 && kind != EventKind.Dinner ? cakes[cakeIndex - 1].Id : "";
            DupeLifeCake placed = planner.CakeOf(p.Id);
            if (placed != null && chosenCake.Length > 0 && placed.Variant != chosenCake && !p.Running)
            {
                // Another kind of cake: the one placed drops its ingredients and the new kind is baked.
                placed.Remove();
            }
            p.Cake = chosenCake;
            ColonyLifeScreen.Instance?.Refresh();
            Deactivate();
        }

        private void CallOff()
        {
            if (editing != null)
            {
                LifePlanner.Instance?.Remove(editing.Id);
            }
            ColonyLifeScreen.Instance?.Refresh();
            Deactivate();
        }

        /// <summary>A value between two arrows; the arrows (and a click on the value) step it.</summary>
        internal sealed class Selector
        {
            public readonly GameObject Root;
            public readonly LocText Value;
            private readonly LocText back;
            private readonly LocText next;

            public Selector(Transform row, System.Action<int> step)
            {
                HorizontalLayoutGroup box = UiBits.Row(row, "Select", 4f);
                UiBits.Pad(box, 4, 4, 2, 2);
                box.gameObject.AddComponent<CanvasRenderer>();
                Image back0 = box.gameObject.AddComponent<Image>();
                back0.color = UiBits.Hex(0x2a2d38);
                Outline line = box.gameObject.AddComponent<Outline>();
                line.effectColor = UiBits.Hex(0x4a4f60);
                line.effectDistance = new Vector2(1f, -1f);
                UiBits.Size(box, flexWidth: 1f);
                Root = row.gameObject;
                back = UiBits.TextButton(box.transform, "<", Color.clear, UiBits.DarkText, 1f, () => step(-1), out Image b1);
                UiBits.Tip(b1.gameObject, () => LifeText.PlanPrevious);
                Value = UiBits.Label(box.transform, "Value", 0.95f, UiBits.DarkText, align: TextAlignmentOptions.Center);
                UiBits.Size(Value, flexWidth: 1f);
                UiBits.Click(Value, () => step(1));
                next = UiBits.TextButton(box.transform, ">", Color.clear, UiBits.DarkText, 1f, () => step(1), out Image b2);
                UiBits.Tip(b2.gameObject, () => LifeText.PlanNext);
            }

            public void Set(string text, bool canBack, bool canNext, Color? colour = null)
            {
                UiBits.SetText(Value, text);
                Value.color = colour ?? UiBits.DarkText;
                back.color = canBack ? UiBits.DarkText : UiBits.Hex(0x5a5f70);
                next.color = canNext ? UiBits.DarkText : UiBits.Hex(0x5a5f70);
            }
        }
    }
}
