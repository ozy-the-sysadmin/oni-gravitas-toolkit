using System;
using System.Collections.Generic;
using System.Linq;
using OniKit.Ui;
using STRINGS;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Research. On the left the queue and the branches; on the right the chosen branch as a tree, each research with what it
    /// unlocks; in the title bar a search over buildings, recipes and researches (<see cref="PcResearchSearch"/>). The game's
    /// Research screen stays open behind (not drawn): a click on a research is a click on its card there, so its rules and
    /// <see cref="ResearchQueue"/> work as on it; the queue is put in order through that feature, or is the game's own
    /// while it is off.
    /// </summary>
    internal sealed class PcResearchWindow : PcWindow
    {
        private const float Gap = 42f;
        private const float RowGapV = 14f;
        private const float MinPitch = 214f;
        private const float MaxPitch = 330f;
        /// <summary>Columns narrower than this show pictures in place of names.</summary>
        private const float NamesPitch = 250f;
        private const float ActionSize = 32f;
        private const float NoteSeconds = 4f;
        private const float EdgeZone = 22f;

        /// <summary>A drawn research.</summary>
        private sealed class Box
        {
            public PcResearchData.Entry Entry;
            public RectTransform Root;
            public Image Edge;
            public Color EdgeColour;
            public bool Done;
        }

        /// <summary>A drawn row of the queue.</summary>
        private sealed class Row
        {
            public Tech Tech;
            public RectTransform Root;
            public PcButton Button;
            public float Top, Height;
        }

        private static readonly Color Lit = Color.white;

        private readonly List<Tech> queue = new List<Tech>();
        private readonly Dictionary<Tech, Box> boxes = new Dictionary<Tech, Box>();
        private readonly List<Row> rows = new List<Row>();
        private readonly HashSet<Tech> way = new HashSet<Tech>();
        private readonly List<KeyValuePair<string, LocText>> progress = new List<KeyValuePair<string, LocText>>();
        private readonly PcResearchSearch search;
        private PcResearchData data;
        private PcResearchData.Branch branch;
        private PcLines lines;
        private UiScroll view;
        private RectTransform tree, acrossThumb;
        private float across, treeWidth, viewWidth;
        /// <summary>The research to bring to the middle when the tree is next drawn, and whether it blinks.</summary>
        private Tech aim;
        private bool blink;
        private string note;
        private bool noteBad;
        private float noteUntil;
        private LocText noteLabel;
        private RectTransform bar;
        private float barWidth;
        private LocText percent;

        // The row being dragged.
        private Row carried;
        private RectTransform dropLine;
        private int dropGap;

        public PcResearchWindow()
        {
            search = new PcResearchSearch(this);
        }

        public override KScreen GameScreen => ManagementMenu.Instance != null ? ManagementMenu.Instance.researchScreen : null;

        protected override string Title => PcScreensText.Research;

        protected override float Width => PcLayout.Width;

        protected override float MaxHeight => PcLayout.Height;

        private static float RailWidth => PcLayout.Tight ? 330f : 420f;

        internal PcResearchData Data => data;

        internal RectTransform Panel => Root;

        // ---- State ----

        protected override void Opened()
        {
            data = PcResearchData.Current;
            note = null;
            search.Reset();
            ResearchQueue.ListOrder(queue);
            Tech now = Research.Instance.GetActiveResearch()?.tech;
            branch = now != null ? data.Of(now)?.Branch : branch;
            if (branch == null || !data.Branches.Contains(branch))
            {
                branch = data.Branches.Find(one => one.Entries.Exists(entry => CanStart(entry.Tech))) ?? data.Branches[0];
            }
            AimAtNext();
        }

        public override void Forget()
        {
            base.Forget();
            data = null;
            PcResearchData.Drop();
            branch = null;
        }

        protected override int State()
        {
            int n = ResearchQueue.Serves ? 1 : 0;
            foreach (TechInstance tech in Research.Instance.techs)
            {
                n = n * 31 + (tech.IsComplete() ? 1 : 0);
            }
            ResearchQueue.ListOrder(queue);
            foreach (Tech tech in queue)
            {
                n = n * 31 + tech.IdHash.GetHashCode();
            }
            return n;
        }

        protected override Func<System.Action> Before()
        {
            System.Action back = ResearchQueue.Remember();
            return () => back;
        }

        /// <summary>The points of the research under way move without the window being drawn again.</summary>
        protected override void EverySecond()
        {
            if (noteLabel != null && Time.unscaledTime > noteUntil)
            {
                noteLabel.gameObject.SetActive(false);
                note = null;
            }
            TechInstance now = Research.Instance.GetActiveResearch();
            if (now == null || queue.Count == 0 || now.tech != queue[0])
            {
                return;
            }
            foreach (KeyValuePair<string, LocText> one in progress)
            {
                UiKit.SetText(one.Value, PointsOf(now, one.Key));
            }
            if (bar != null)
            {
                bar.sizeDelta = new Vector2(barWidth * now.GetTotalPercentageComplete(), bar.sizeDelta.y);
            }
            if (percent != null)
            {
                UiKit.SetText(percent, PercentOf(now));
            }
        }

        internal static bool CanStart(Tech tech) => !tech.IsComplete() && tech.ArePrerequisitesComplete();

        /// <summary>Its place in the queue from 1, or 0.</summary>
        internal int PlaceOf(Tech tech) => queue.IndexOf(tech) + 1;

        /// <summary>The researches still to do for this one and not queued, itself last.</summary>
        internal List<Tech> Missing(Tech tech)
        {
            List<Tech> missing = new List<Tech>();
            Collect(tech, missing);
            return missing;
        }

        private void Collect(Tech tech, List<Tech> into)
        {
            if (tech.IsComplete() || queue.Contains(tech) || into.Contains(tech))
            {
                return;
            }
            foreach (Tech need in tech.requiredTech)
            {
                Collect(need, into);
            }
            into.Add(tech);
        }

        private static string PointsOf(TechInstance tech, string type)
        {
            tech.progressInventory.PointsByTypeID.TryGetValue(type, out float done);
            return Mathf.FloorToInt(done) + "/" + Mathf.RoundToInt(tech.tech.costsByResearchTypeID[type]);
        }

        private static string PercentOf(TechInstance tech) => GameUtil.GetFormattedPercent(Mathf.Floor(tech.GetTotalPercentageComplete() * 100f));

        private static IEnumerable<ResearchType> Costs(Tech tech) => Research.Instance.researchTypes.Types.Where(type => tech.RequiresResearchType(type.id));

        // ---- Changes ----

        /// <summary>A click on the game's own card: it starts or queues the research with what it needs, or cancels it.</summary>
        internal void Press(Tech tech)
        {
            ResearchEntry card = ManagementMenu.Instance.researchScreen.GetEntry(tech);
            if (card == null || tech.IsComplete())
            {
                return;
            }
            bool queued = PlaceOf(tech) > 0;
            note = null;
            Change(() =>
            {
                if (queued)
                {
                    card.OnResearchCanceled();
                }
                else
                {
                    card.OnResearchClicked();
                }
            });
        }

        private void Raise(Tech tech, bool top)
        {
            System.Action back = ResearchQueue.Remember();
            Moved(ResearchQueue.Raise(tech, top, out string text, out bool refused), back, text, refused);
        }

        private void Moved(bool moved, System.Action back, string text, bool refused)
        {
            if (moved)
            {
                Keep(back);
            }
            Say(text, refused);
            Redraw();
        }

        private void Say(string text, bool bad)
        {
            note = text;
            noteBad = bad;
            noteUntil = Time.unscaledTime + NoteSeconds;
        }

        /// <summary>Shows a research in its branch, in the middle, and blinks it.</summary>
        internal void Go(Tech tech)
        {
            PcResearchData.Entry entry = data?.Of(tech);
            if (entry == null)
            {
                return;
            }
            search.Reset();
            branch = entry.Branch;
            aim = tech;
            blink = true;
            Show(() => { });
        }

        private void Pick(PcResearchData.Branch picked) => Show(() =>
        {
            branch = picked;
            AimAtNext();
        });

        /// <summary>A branch opens where there is something to do.</summary>
        private void AimAtNext()
        {
            blink = false;
            aim = queue.Find(tech => data.Of(tech)?.Branch == branch)
                ?? branch.Entries.Where(entry => CanStart(entry.Tech)).OrderBy(entry => entry.Tech.center.x).FirstOrDefault()?.Tech
                ?? branch.Entries.OrderBy(entry => entry.Tech.center.x).First().Tech;
        }

        internal override bool Find()
        {
            search.Focus();
            return true;
        }

        protected override bool Back() => search.Close();

        /// <summary>Holds the window as it is while the search is used, or lets it follow the colony again.</summary>
        internal void Hold(bool hold) => Busy = hold;

        internal void DrawAgain() => Redraw();

        // ---- Drawing ----

        protected override void DrawHead(RectTransform head, float left, float right)
        {
            Root.GetComponent<Image>().color = PcTheme.A(PcTheme.Of(PcSurface.Page).PanelBase, 1f);
            search.DrawField(head, left + 6f, 19f);
        }

        protected override void DrawBody(RectTransform body, float w, float h)
        {
            boxes.Clear();
            rows.Clear();
            progress.Clear();
            noteLabel = null;
            bar = null;
            percent = null;
            ResearchQueue.ListOrder(queue);
            float row = PcLayout.Tight ? 38f : 49f;
            float branches = 32f + data.Branches.Count * row;
            DrawQueue(body, RailWidth - RailGap, Mathf.Max(130f, h - branches - 22f), out float queueH);
            DrawBranches(PcKit.Rect(body, "Branches", 0f, queueH + 22f, RailWidth - RailGap, branches), RailWidth - RailGap, row);
            PcKit.Rule(body, "Rule", RailWidth - 1f, 0f, 1f, h);
            DrawTree(PcKit.Rect(body, "Page", RailWidth + 22f, 0f, w - RailWidth - 22f, h), w - RailWidth - 22f, h);
            search.DrawList();
        }

        // ---- The queue ----

        private void DrawQueue(RectTransform body, float w, float max, out float height)
        {
            float captionW = Caption(body, PcScreensText.Queue, 10f, 3f, w - 10f).preferredWidth;
            // On a section bar the way to empty the queue is a button of its own.
            bool bar = T.Section.a > 0f;
            float right = w - 4f;
            bool serves = ResearchQueue.Serves;
            if (queue.Count > 0 && serves)
            {
                float textW = UiText.Width(PcScreensText.CancelAll, UiText.Body(15, T.T2, true)) + 22f;
                RectTransform all = PcKit.Rect(body, "CancelAll", right - textW, -1f, textW, 26f);
                Clickable(all, bar ? T.Button : Color.clear, bar ? T.ButtonOver : PcTheme.A(T.Ink, 0.12f), 7f, () => Change(ResearchQueue.Empty));
                PcKit.Label(all, "Text", PcScreensText.CancelAll, 0f, 0f, textW, 26f, 14.5f, bar ? PcTheme.Of(PcSurface.Button).T1 : T.T2, true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
                right -= textW + 6f;
            }
            float noteX = 10f + captionW + 16f;
            noteLabel = PcKit.Label(body, "Note", string.Empty, noteX, 0f, right - noteX, 24f, 14f, T.T1);
            note = Time.unscaledTime < noteUntil ? note : null;
            ShowNote(note, noteBad);
            if (queue.Count == 0)
            {
                PcKit.Label(body, "Empty", PcScreensText.ClickToStart, 10f, 32f, w - 10f, 42f, 16f, T.T3);
                height = 74f;
                return;
            }
            float firstH = PcLayout.Tight ? 58f : 52f, otherH = PcLayout.Tight ? 38f : 42f;
            float total = firstH + (queue.Count - 1) * (otherH + 3f) + (queue.Count > 1 ? 6f : 0f);
            height = Mathf.Min(max, 32f + total);
            UiScroll scroll = Scroll(body, "Queue", 0f, 32f, w, height - 32f);
            float rowW = w - (total > height - 32f ? UiScroll.BarWidth + 4f : 0f);
            float y = 0f;
            for (int i = 0; i < queue.Count; i++)
            {
                float rowH = i == 0 ? firstH : otherH;
                DrawRow(scroll.Content, i, y, rowW, rowH, serves);
                y += rowH + (i == 0 ? 6f : 3f);
            }
            scroll.ContentHeight = total;
            Restore("Queue");
            dropLine = PcKit.Rect(scroll.Content, "DropLine", 0f, 0f, rowW, 3f);
            UiKit.Image(dropLine, T.Acc);
            dropLine.gameObject.SetActive(false);
        }

        private void ShowNote(string text, bool bad)
        {
            noteLabel.gameObject.SetActive(!string.IsNullOrEmpty(text));
            noteLabel.color = bad ? T.Bad : T.T1;
            PcKit.SetLines(noteLabel, text);
        }

        private void DrawRow(Transform parent, int index, float y, float w, float h, bool serves)
        {
            Tech tech = queue[index];
            bool first = index == 0;
            RectTransform rt = PcKit.Rect(parent, "Queued " + tech.Id, 0f, y, w, h);
            Row row = new Row { Tech = tech, Root = rt, Top = y, Height = h };
            rows.Add(row);
            Color rest = first ? PcTheme.A(T.Acc, 0.22f) : Color.clear;
            row.Button = Clickable(rt, rest, first ? PcTheme.A(T.Acc, 0.3f) : PcTheme.A(T.Ink, 0.07f), 10f, () => Go(tech));
            PcKit.Label(rt, "Number", (index + 1).ToString(), 6f, 0f, 36f, h, 16.5f, first ? T.T0 : T.AccText, true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;

            // A narrow list has the points of the first row under its name.
            bool under = first && PcLayout.Tight;
            float costsH = under ? 26f : h;
            RectTransform costs = PcKit.Rect(rt, "Costs", 0f, under ? 27f : 0f, w, costsH);
            float right = w - 10f;
            TechInstance now = Research.Instance.Get(tech);
            if (first || !PcLayout.Tight)
            {
                foreach (ResearchType type in Costs(tech).Reverse().Where(type => !first || now == null || now.PercentageCompleteResearchType(type.id) < 1f))
                {
                    string cost = Mathf.RoundToInt(tech.costsByResearchTypeID[type.id]).ToString();
                    bool counts = first && now != null;
                    // Room for all the points: they rise while the window is open.
                    LocText label = Cost(costs, type, counts ? PointsOf(now, type.id) : cost, counts ? cost + "/" + cost : cost, ref right, costsH, 17f, first ? T.T0 : T.T2);
                    if (counts)
                    {
                        progress.Add(new KeyValuePair<string, LocText>(type.id, label));
                    }
                }
            }

            int count = serves && !first ? 3 : 1;
            RectTransform actions = PcKit.Rect(rt, "Actions", w - 6f - count * (ActionSize + 2f), under ? 0f : (h - ActionSize) / 2f, count * (ActionSize + 2f), ActionSize);
            if (count == 3)
            {
                bool can = ResearchQueue.CanRise(index);
                Act(actions, "Up", 0, PcGlyphs.MoveUp, ResearchQueue.MoveUpText, can ? () => Raise(tech, false) : (System.Action)null);
                Act(actions, "Top", 1, PcGlyphs.MoveTop, ResearchQueue.MoveTopText, can ? () => Raise(tech, true) : (System.Action)null);
            }
            Act(actions, "Cancel", count - 1, PcGlyphs.Cross, serves ? ResearchQueue.CancelText : (string)PcScreensText.Cancel, () => Press(tech));
            actions.gameObject.SetActive(false);
            float restW = (under ? w - 10f : right) - 8f - 48f, overW = w - 6f - count * (ActionSize + 2f) - 8f - 48f;
            // Two tight lines fit: the box is a little taller than the row.
            LocText name = PcKit.Label(rt, "Name", string.Empty, 48f, under ? 2f : -3f, restW, under ? 30f : h + 6f, PcLayout.Tight ? 15.5f : 16.5f, first ? T.T0 : T.T1, true);
            name.lineSpacing = -22f;
            PcKit.SetLines(name, data.Of(tech).Name);
            row.Button.Hovered = over =>
            {
                bool show = over && carried == null;
                actions.gameObject.SetActive(show);
                costs.gameObject.SetActive(!show || under);
                name.rectTransform.sizeDelta = new Vector2(show ? overW : restW, name.rectTransform.sizeDelta.y);
                PcKit.SetLines(name, data.Of(tech).Name);
            };
            if (first)
            {
                barWidth = w - 12f;
                bar = PcKit.Rect(rt, "Progress", 6f, h - 3f, barWidth * (now?.GetTotalPercentageComplete() ?? 0f), 3f);
                UiKit.Image(bar, T.Acc);
            }
            if (serves && queue.Count > 1)
            {
                PcCarry carry = rt.gameObject.AddComponent<PcCarry>();
                carry.Window = this;
                carry.Started = at => StartCarry(row, at);
                carry.Moved = Carry;
                carry.Dropped = Drop;
            }
        }

        /// <summary>A cost with its icon, right-aligned; moves <paramref name="right"/> to its left.</summary>
        private static LocText Cost(Transform parent, ResearchType type, string text, string widest, ref float right, float h, float icon, Color colour)
        {
            LocText label = PcKit.Label(parent, "Cost " + type.id, text, 0f, 0f, 10f, h, 14.5f, colour, true);
            label.overflowMode = TextOverflowModes.Overflow;
            float textW = Mathf.Ceil(Mathf.Max(PcKit.Width(label, widest), PcKit.Width(label, text)));
            right -= textW;
            UiKit.Place(label.rectTransform, right, -label.rectTransform.anchoredPosition.y, textW, label.rectTransform.sizeDelta.y);
            right -= icon + 4f;
            CostIcon(parent, type, right, (h - icon) / 2f, icon);
            right -= 9f;
            return label;
        }

        private static void CostIcon(Transform parent, ResearchType type, float x, float y, float size)
        {
            Image image = PcKit.Icon(parent, "Type " + type.id, type.sprite, x, y, size, size);
            image.raycastTarget = true;
            PcKit.Tip(image.gameObject, UiText.Plain(type.name));
        }

        private static void Act(RectTransform parent, string name, int slot, Sprite icon, string tooltip, System.Action click)
        {
            RectTransform rt = PcKit.Rect(parent, name, slot * (ActionSize + 2f), 0f, ActionSize, ActionSize);
            // Nothing to do there: it still takes the click, which would show the research.
            PcButton button = Clickable(rt, Color.clear, PcTheme.A(T.Ink, click != null ? 0.16f : 0f), 8f, click ?? (() => { }));
            button.Silent = click == null;
            PcKit.Icon(rt, "Icon", icon, 8.5f, 8.5f, 15f, 15f, click != null ? T.T1 : PcTheme.A(T.T2, 0.35f));
            PcKit.Tip(rt.gameObject, tooltip);
        }

        // ---- Dragging a row ----

        private void StartCarry(Row row, PointerEventData at)
        {
            carried = row;
            row.Button.Hovered(false);
            row.Root.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;
            dropLine.SetAsLastSibling();
            Carry(at);
        }

        private void Carry(PointerEventData at)
        {
            if (carried == null)
            {
                return;
            }
            UiScroll scroll = dropLine.parent.parent.GetComponent<UiScroll>();
            float inView = -UiKit.Local(scroll.Viewport, at.position).y;
            if (inView < EdgeZone || inView > scroll.ViewHeight - EdgeZone)
            {
                scroll.SetOffset(scroll.Offset + (inView < EdgeZone ? -8f : 8f));
            }
            float y = inView + scroll.Offset;
            dropGap = rows.Count(row => row.Top + row.Height / 2f < y);
            int from = rows.IndexOf(carried);
            Tech blocker = ResearchQueue.BlockerOf(from, dropGap);
            float lineY = dropGap < rows.Count ? rows[dropGap].Top - 3f : rows[rows.Count - 1].Top + rows[rows.Count - 1].Height - 3f;
            UiKit.Place(dropLine, 0f, Mathf.Max(0f, lineY), dropLine.sizeDelta.x, 3f);
            dropLine.GetComponent<Image>().color = blocker != null ? T.Bad : T.Acc;
            dropLine.gameObject.SetActive(dropGap != from && dropGap != from + 1);
            string text = blocker != null ? ResearchQueue.NeedsIt(blocker) : null;
            if (text != note)
            {
                Say(text, blocker != null);
                ShowNote(text, blocker != null);
            }
        }

        private void Drop()
        {
            if (carried == null)
            {
                return;
            }
            Tech tech = carried.Tech;
            EndDrag();
            System.Action back = ResearchQueue.Remember();
            Moved(ResearchQueue.MoveTo(tech, dropGap, out string text, out bool refused), back, text, refused);
        }

        protected override bool EndDrag()
        {
            if (carried == null)
            {
                return false;
            }
            carried = null;
            note = null;
            return true;
        }

        // ---- The branches ----

        private void DrawBranches(RectTransform area, float w, float pitch)
        {
            Caption(area, PcScreensText.Branches, 10f, 3f, w - 10f);
            float h = pitch - (PcLayout.Tight ? 1f : 3f);
            float size = PcLayout.Tight ? 25f : 30f;
            for (int i = 0; i < data.Branches.Count; i++)
            {
                PcResearchData.Branch one = data.Branches[i];
                int open = one.Entries.Count(entry => CanStart(entry.Tech));
                RectTransform rt = PcKit.Rect(area, "Branch " + one.Name, 0f, 32f + i * pitch, w, h);
                bool on = one == branch;
                PcButton button = Clickable(rt, PcTheme.A(T.Ink, on ? 0.14f : 0f), PcTheme.A(T.Ink, on ? 0.14f : 0.07f), 10f, () => Pick(one));
                if (on)
                {
                    UiKit.Image(UiKit.Fill(rt, "Ring"), T.T2, PcShapes.Outline(10f, 0f, 1.5f));
                }
                PcKit.Icon(rt, "Icon", one.Icon, 11f, (h - size) / 2f, size, size, PcTheme.A(Color.white, open > 0 || on ? 1f : 0.6f));
                Color colour = on ? T.T0 : open > 0 ? T.T1 : T.T3;
                float right = w - 10f;
                if (open > 0)
                {
                    PcKit.Label(rt, "Open", open.ToString(), right - 30f, 0f, 30f, h, 16.5f, T.T0, true, false, TextAlignmentOptions.Right);
                    right -= UiText.Width(open.ToString(), UiText.Body(17, T.T0, true)) + 8f;
                }
                if (one.Entries.Exists(entry => queue.Contains(entry.Tech)))
                {
                    PcKit.Icon(rt, "HasQueued", PcGlyphs.Disc, right - 9f, (h - 9f) / 2f, 9f, 9f, T.Acc);
                    right -= 17f;
                }
                PcKit.SetLines(PcKit.Label(rt, "Name", string.Empty, 52f, 0f, right - 56f, h, PcLayout.Tight ? 15.5f : 16.5f, colour, true), one.Name);
            }
        }

        // ---- The tree ----

        private void DrawTree(RectTransform page, float w, float h)
        {
            List<float> columns = branch.Entries.Select(entry => Mathf.Round(entry.Tech.center.x)).Distinct().OrderBy(x => x).ToList();
            float room = w - UiScroll.BarWidth - 6f;
            float pitch = Mathf.Clamp(Mathf.Floor((room + Gap) / columns.Count), MinPitch, MaxPitch);
            treeWidth = columns.Count * pitch - Gap;
            bool wide = treeWidth > room;
            viewWidth = room;
            float viewH = wide ? h - 16f : h;
            view = Scroll(page, "Tree", 0f, 0f, w, viewH);
            tree = PcKit.Rect(view.Content, "Research", 0f, 0f, treeWidth, viewH);
            PcPan pan = view.gameObject.AddComponent<PcPan>();
            pan.Moved = by =>
            {
                view.SetOffset(view.Offset + by.y);
                Across(across - by.x);
            };
            pan.Turned = by =>
            {
                if (!view.Overflowing)
                {
                    Across(across - by);
                }
            };
            bool pictures = pitch < NamesPitch;
            float total = Fill(columns, pitch, pictures);
            if (!pictures && PcLayout.Tight && total > viewH)
            {
                foreach (Box box in boxes.Values)
                {
                    UiKit.Destroy(box.Root);
                }
                boxes.Clear();
                percent = null;
                total = Fill(columns, pitch, true);
            }
            tree.sizeDelta = new Vector2(treeWidth, total);
            DrawLines();
            view.ContentHeight = total;
            acrossThumb = null;
            if (wide)
            {
                DrawAcross(page, room, h);
            }
            if (aim != null && boxes.TryGetValue(aim, out Box target))
            {
                Vector2 at = target.Root.anchoredPosition, size = target.Root.sizeDelta;
                across = at.x + size.x / 2f - room / 2f;
                view.SetOffset(-at.y + size.y / 2f - viewH / 2f);
                if (blink)
                {
                    RowBlink.Play(target.Edge, target.EdgeColour, T.FullBoxes ? T.T0 : Lit, null, Color.clear, Color.clear);
                }
            }
            else
            {
                Restore("Tree");
            }
            aim = null;
            blink = false;
            Across(across);
        }

        /// <summary>Draws the boxes of the branch and puts them in place; returns the height of the whole.</summary>
        private float Fill(List<float> columns, float pitch, bool pictures)
        {
            foreach (PcResearchData.Entry entry in branch.Entries)
            {
                boxes[entry.Tech] = DrawBox(entry, pitch - Gap, pictures);
            }
            // As close as the boxes allow, in the game's order from top to bottom; researches level with one another stay so.
            Dictionary<float, float> bottoms = new Dictionary<float, float>();
            float last = 0f, height = 0f;
            float? level = null;
            foreach (PcResearchData.Entry entry in branch.Entries.OrderByDescending(entry => entry.Tech.center.y))
            {
                RectTransform rt = boxes[entry.Tech].Root;
                float half = rt.sizeDelta.y / 2f, column = Mathf.Round(entry.Tech.center.x);
                float centre = Mathf.Max(level == null ? half : last, half);
                if (bottoms.TryGetValue(column, out float bottom))
                {
                    centre = Mathf.Max(centre, bottom + RowGapV + half);
                }
                last = centre;
                level = entry.Tech.center.y;
                bottoms[column] = centre + half;
                height = Mathf.Max(height, centre + half);
                rt.anchoredPosition = new Vector2(columns.IndexOf(column) * pitch, half - centre);
            }
            return height;
        }

        private Box DrawBox(PcResearchData.Entry entry, float w, bool pictures)
        {
            Tech tech = entry.Tech;
            bool done = tech.IsComplete();
            int place = done ? 0 : PlaceOf(tech);
            bool can = !done && tech.ArePrerequisitesComplete();
            RectTransform rt = PcKit.Rect(tree, "Tech " + tech.Id, 0f, 0f, w, 40f);
            // In full colours: green for done, the accent alone for the one under way, white with its edge for what can start.
            bool full = T.FullBoxes;
            Color fill = done ? full ? Mix(T.Good, 0.14f) : Mix(T.Ink, 0.015f) : place == 1 ? Mix(T.Acc, full ? 1f : 0.42f) : place > 1 ? Mix(T.Acc, 0.16f)
                : can ? Mix(T.Ink, full ? 0f : 0.11f) : Mix(T.Ink, full ? 0.07f : 0.03f);
            Color over = done ? fill : place > 0 ? Mix(T.Acc, place == 1 ? full ? 0.9f : 0.5f : 0.24f) : Mix(T.Ink, can ? 0.17f : 0.07f);
            PcButton button = Clickable(rt, fill, over, 11f, () => Press(tech));
            button.Silent = done;
            button.Hovered = inside => Trace(inside ? tech : null);
            Box box = new Box { Entry = entry, Root = rt, Done = done };
            box.EdgeColour = done ? PcTheme.A(T.Good, full ? 1f : 0.25f) : place > 0 || full && can ? T.Acc : PcTheme.A(T.Ink, can ? 0.5f : full ? 0.32f : 0.13f);
            box.Edge = UiKit.Image(UiKit.Fill(rt, "Edge"), box.EdgeColour, PcShapes.Outline(11f, 0f, full && !done && (can || place > 0) ? 2.5f : place > 0 ? 2f : 1.5f));
            using PcTheme.Scope within = PcTheme.On(full && place == 1 ? PcSurface.Title : PcTheme.Surface);
            Color name = done || !can && place == 0 ? T.T2 : T.T0;
            Color image = PcTheme.A(Color.white, done || can || place > 0 ? 1f : 0.7f);

            float right = w - 12f;
            if (done)
            {
                PcKit.Icon(rt, "Done", UiGlyphs.Check, right - 16f, 11f, 16f, 16f, T.Good);
                right -= 21f;
            }
            else if (place == 1)
            {
                string text = PercentOf(Research.Instance.GetOrAdd(tech));
                float textW = UiText.Width("100 %", UiText.Body(16, T.T0, true));
                percent = PcKit.Label(rt, "Percent", text, right - textW, 9f, textW, 21f, 15.5f, T.T0, true, false, TextAlignmentOptions.Right);
                percent.overflowMode = TextOverflowModes.Overflow;
                right -= textW + 6f;
            }
            else if (place > 1)
            {
                Badge(rt, place, right, 9f);
                right -= 30f;
            }
            float y = 9f + Wrapped(rt, "Name", entry.Name, 12f, 9f, right - 12f, pictures ? 14.5f : done ? 15.5f : 16.5f, name, true);
            if (!done)
            {
                y = pictures ? DrawPictures(rt, entry, y + 6f, w, image) : DrawNames(rt, entry, y + 6f, w, name, image);
                y = DrawCosts(rt, tech, y + 7f, w, place == 1 ? T.T0 : can ? T.T1 : T.T2);
                foreach (Tech need in tech.requiredTech.Where(need => !need.IsComplete() && data.Of(need)?.Branch != entry.Branch))
                {
                    y += 6f;
                    RectTransform link = PcKit.Rect(rt, "Needs " + need.Id, 8f, y, w - 16f, 20f);
                    float needH = Wrapped(link, "Text", string.Format(PcScreensText.Needs, UiText.Plain(need.Name)), 4f, 0f, w - 24f, 14f, T.Att, true);
                    link.sizeDelta = new Vector2(w - 16f, needH);
                    Clickable(link, Color.clear, PcTheme.A(T.Att, 0.14f), 5f, () => Go(need));
                    y += needH;
                }
            }
            rt.sizeDelta = new Vector2(w, Mathf.Ceil(y + 9f));
            if (done || pictures || place > 0 || Missing(tech).Count > 1)
            {
                PcKit.Tip(rt.gameObject, Tooltip(entry, done, place));
            }
            return box;
        }

        /// <summary>A text on as many lines as it needs; returns its height.</summary>
        internal static float Wrapped(Transform parent, string name, string text, float x, float y, float w, float size, Color colour, bool bold)
        {
            LocText label = PcKit.Label(parent, name, string.Empty, x, y, w, 20f, size, colour, bold);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.lineSpacing = -18f;
            UiKit.SetText(label, text);
            float h = Mathf.Ceil(label.GetPreferredValues(text, w, 0f).y);
            UiKit.Place(label.rectTransform, x, y, w, h);
            return h;
        }

        internal static void Badge(Transform parent, int number, float right, float y)
        {
            RectTransform badge = PcKit.Rect(parent, "Queue number", right - 24f, y, 24f, 24f);
            UiKit.Image(badge, T.Acc, PcShapes.Fill(12f, 0f));
            PcKit.Label(badge, "Number", number.ToString(), 0f, 0f, 24f, 24f, 13.5f, Color.white, true, false, TextAlignmentOptions.Center).overflowMode = TextOverflowModes.Overflow;
        }

        private static float DrawNames(Transform box, PcResearchData.Entry entry, float y, float w, Color colour, Color image)
        {
            foreach (PcResearchData.Unlock unlock in entry.Unlocks)
            {
                RectTransform line = PcKit.Rect(box, "Unlock " + unlock.Name, 12f, y, w - 24f, 27f);
                float h = Wrapped(line, "Name", unlock.Name, 32f, 0f, w - 56f, 15f, colour, false);
                string more = Recipes(unlock, 2);
                if (more != null)
                {
                    h += Wrapped(line, "Recipes", more, 32f, h, w - 56f, 13f, T.T2, false);
                }
                float lineH = Mathf.Max(27f, h + 3f);
                if (lineH > h)
                {
                    foreach (Transform text in line)
                    {
                        ((RectTransform)text).anchoredPosition += new Vector2(0f, -(lineH - h) / 2f);
                    }
                }
                line.sizeDelta = new Vector2(w - 24f, lineH);
                PcKit.Icon(line, "Icon", unlock.Icon, 0f, (lineH - 24f) / 2f, 24f, 24f, image);
                y += lineH;
            }
            return y;
        }

        /// <summary>"Makes a, b +n" or "Recipe at the X", or null.</summary>
        private static string Recipes(PcResearchData.Unlock unlock, int most)
        {
            if (unlock.Station != null)
            {
                return string.Format(PcScreensText.RecipeAt, unlock.Station);
            }
            if (unlock.Makes.Count == 0)
            {
                return null;
            }
            string text = string.Format(PcScreensText.Makes, string.Join(", ", unlock.Makes.Take(most)));
            return unlock.Makes.Count > most ? text + " " + string.Format(PcScreensText.More, unlock.Makes.Count - most) : text;
        }

        private static float DrawPictures(Transform box, PcResearchData.Entry entry, float y, float w, Color image)
        {
            const float size = 28f, step = 32f;
            int perLine = Mathf.Max(1, Mathf.FloorToInt((w - 24f + step - size) / step));
            for (int i = 0; i < entry.Unlocks.Count; i++)
            {
                PcResearchData.Unlock unlock = entry.Unlocks[i];
                PcKit.Icon(box, "Unlock " + unlock.Name, unlock.Icon, 12f + i % perLine * step, y + i / perLine * step, size, size, image);
            }
            return y + (entry.Unlocks.Count + perLine - 1) / perLine * step - (entry.Unlocks.Count > 0 ? step - size : 0f);
        }

        private static float DrawCosts(Transform box, Tech tech, float y, float w, Color colour)
        {
            float x = 12f;
            foreach (ResearchType type in Costs(tech))
            {
                string text = Mathf.RoundToInt(tech.costsByResearchTypeID[type.id]).ToString();
                float textW = UiText.Width(text, UiText.Body(15, colour, true));
                if (x > 12f && x + 22f + textW > w - 12f)
                {
                    x = 12f;
                    y += 23f;
                }
                CostIcon(box, type, x, y, 18f);
                PcKit.Label(box, "Cost " + type.id, text, x + 22f, y, textW + 2f, 18f, 14.5f, colour, true).overflowMode = TextOverflowModes.Overflow;
                x += 22f + textW + 10f;
            }
            return y + 18f;
        }

        /// <summary>All it gives and all that can be made with it, what it costs, and what comes first.</summary>
        private string Tooltip(PcResearchData.Entry entry, bool done, int place)
        {
            List<string> text = new List<string> { "<b>" + entry.Name + "</b>" };
            text.Add(string.Join("\n", entry.Unlocks.Select(unlock => "• " + unlock.Name + (Recipes(unlock, int.MaxValue) is string more ? "\n    " + more : string.Empty))));
            if (!done)
            {
                text.Add(string.Join("\n", Costs(entry.Tech).Select(type => UiText.Plain(type.name) + ": " + Mathf.RoundToInt(entry.Tech.costsByResearchTypeID[type.id]))));
                List<Tech> missing = Missing(entry.Tech);
                if (missing.Count > 1)
                {
                    text.Add(string.Format(PcScreensText.First, string.Join(", ", missing.Take(missing.Count - 1).Select(tech => UiText.Plain(tech.Name)))));
                }
                if (place > 0 && ResearchQueue.Serves)
                {
                    text.Add(ResearchQueue.QueuedText(place, queue.Count));
                }
            }
            return string.Join("\n\n", text.Where(part => part.Length > 0));
        }

        private void DrawLines()
        {
            lines = PcLines.Add(tree);
            lines.transform.SetAsFirstSibling();
            foreach (Box box in boxes.Values)
            {
                foreach (Tech need in box.Entry.Tech.requiredTech)
                {
                    if (boxes.TryGetValue(need, out Box from))
                    {
                        Vector2 a = from.Root.anchoredPosition, b = box.Root.anchoredPosition;
                        lines.Lines.Add(new PcLines.Line
                        {
                            From = need.Id,
                            To = box.Entry.Tech.Id,
                            Start = new Vector2(a.x + from.Root.sizeDelta.x, -a.y + from.Root.sizeDelta.y / 2f),
                            End = new Vector2(b.x, -b.y + box.Root.sizeDelta.y / 2f),
                            Bend = b.x - Gap / 2f,
                        });
                    }
                }
            }
            Colour();
        }

        /// <summary>While the pointer is on a research, the way to it is lit, and its row in the queue.</summary>
        private void Trace(Tech tech)
        {
            way.Clear();
            if (tech != null)
            {
                AddWay(tech);
            }
            foreach (Box box in boxes.Values)
            {
                box.Edge.color = !box.Done && way.Contains(box.Entry.Tech) ? T.T0 : box.EdgeColour;
            }
            foreach (Row row in rows)
            {
                row.Button.Back.color = row.Tech == tech && row != rows[0] ? PcTheme.A(T.Ink, 0.12f) : row.Button.RestColour.Value;
            }
            Colour();
        }

        private void AddWay(Tech tech)
        {
            if (way.Add(tech))
            {
                foreach (Tech need in tech.requiredTech)
                {
                    AddWay(need);
                }
            }
        }

        private void Colour()
        {
            Database.Techs techs = Db.Get().Techs;
            foreach (PcLines.Line line in lines.Lines)
            {
                Tech to = techs.Get(line.To);
                bool lit = way.Contains(to) && way.Contains(techs.Get(line.From));
                line.Colour = lit ? T.T0 : to.IsComplete() ? PcTheme.A(T.Good, 0.4f) : PcTheme.A(T.Ink, 0.24f);
                line.Width = lit ? 3f : 2f;
            }
            // Lit lines over the others.
            lines.Lines.Sort((a, b) => a.Width.CompareTo(b.Width));
            lines.SetVerticesDirty();
        }

        // ---- Across ----

        private void DrawAcross(RectTransform page, float room, float h)
        {
            RectTransform track = PcKit.Rect(page, "Across", 0f, h - UiScroll.BarWidth, room, UiScroll.BarWidth);
            UiKit.Image(track, PcTheme.A(T.Ink, 0.1f), UiGlyphs.Pill, true);
            acrossThumb = PcKit.Rect(track, "Thumb", 0f, 0f, room * room / treeWidth, UiScroll.BarWidth);
            UiKit.Image(acrossThumb, PcTheme.A(T.Ink, 0.38f), UiGlyphs.Pill, true);
            PcPan pan = acrossThumb.gameObject.AddComponent<PcPan>();
            pan.Moved = by => Across(across + by.x * treeWidth / room);
        }

        private void Across(float to)
        {
            across = Mathf.Clamp(to, 0f, Mathf.Max(0f, treeWidth - viewWidth));
            tree.anchoredPosition = new Vector2(-across, 0f);
            if (acrossThumb != null)
            {
                acrossThumb.anchoredPosition = new Vector2(across * viewWidth / treeWidth, 0f);
            }
        }
    }

    /// <summary>Follows a drag, or the wheel, in design units (x to the right, y up).</summary>
    internal sealed class PcPan : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        private const float WheelStep = 60f;

        public Action<Vector2> Moved;
        public Action<float> Turned;

        public void OnBeginDrag(PointerEventData e) => e.eligibleForClick = false;

        public void OnDrag(PointerEventData e) => Moved(e.delta / Mathf.Max(0.01f, transform.lossyScale.y));

        public void OnScroll(PointerEventData e) => Turned?.Invoke(e.scrollDelta.y * WheelStep);
    }
}
