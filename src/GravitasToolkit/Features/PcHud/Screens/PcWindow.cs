using System;
using System.Collections.Generic;
using System.Globalization;
using GravitasToolkit.Core;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A management screen drawn by the PC interface: one window hanging from the screens bar, right-aligned, over the
    /// column. It opens and closes with the game's own screen (its button, key and rules stay the game's), which is kept
    /// from drawing (<see cref="PcWindows"/>). The whole window is drawn again after every change, its scroll areas where
    /// they were. Esc goes back one step (<see cref="Back"/>) before it closes; Ctrl+Z takes back the last change.
    /// </summary>
    internal abstract class PcWindow
    {
        protected const float HeadHeight = 80f;
        private const float BandHeight = 62f;
        private const float Side = 24f;
        private const float RefreshSeconds = 1f;
        private const int MaxUndo = 60;

        /// <summary>Right padding and border of the left list.</summary>
        protected const float RailGap = 15f;

        private readonly Dictionary<string, UiScroll> scrolls = new Dictionary<string, UiScroll>();
        private readonly Dictionary<string, float> offsets = new Dictionary<string, float>();
        private readonly List<System.Action> undo = new List<System.Action>();
        private RectTransform holder;
        private RectTransform window;
        private WindowMove move;
        private string popup;
        private RectTransform popupAnchor;
        private float nextRefresh;
        private int shownState;

        protected static PcTheme T => PcTheme.Current;

        /// <summary>The window is not drawn again by itself for now.</summary>
        protected bool Busy;

        protected RectTransform Root => window;

        /// <summary>The game's screen this window stands for.</summary>
        public abstract KScreen GameScreen { get; }

        protected abstract string Title { get; }

        protected abstract float Width { get; }

        /// <summary>Tallest the window gets; it always ends above the bottom bar.</summary>
        protected abstract float MaxHeight { get; }

        public bool IsOpen => window != null;

        /// <summary>Draws the title bar's controls, right to left from <paramref name="right"/>, or after the title from <paramref name="left"/>.</summary>
        protected virtual void DrawHead(RectTransform head, float left, float right)
        {
        }

        protected abstract void DrawBody(RectTransform body, float w, float h);

        /// <summary>Fills the open pop-up (<see cref="PopupButton"/>) and returns its size.</summary>
        protected virtual Vector2 DrawPopup(string key, RectTransform panel) => Vector2.zero;

        /// <summary>One step back inside the window; false when there is none and Esc should close it.</summary>
        protected virtual bool Back() => false;

        /// <summary>The game's Find key: true when the window has a search.</summary>
        internal virtual bool Find() => false;

        /// <summary>A number that changes when what is shown changed without a click here.</summary>
        protected abstract int State();

        /// <summary>The window opened: drop what no longer exists.</summary>
        protected virtual void Opened()
        {
        }

        /// <summary>
        /// Remembers the present state. Called after a change, what it returns gives the way to take that change back, or
        /// null when nothing changed.
        /// </summary>
        protected abstract Func<System.Action> Before();

        /// <summary>Ends a press and drag under way, if any; what it did until then stays.</summary>
        protected virtual bool EndDrag() => false;

        public void Open(RectTransform root)
        {
            holder = root;
            popup = null;
            offsets.Clear();
            Opened();
            Redraw();
        }

        public void Close()
        {
            EndDrag();
            Remember();
            UiKit.Destroy(window);
            window = null;
            holder = null;
            popup = null;
            popupAnchor = null;
            scrolls.Clear();
        }

        public virtual void Forget()
        {
            Close();
            undo.Clear();
        }

        public void Tick()
        {
            if (window == null || Busy || Time.unscaledTime < nextRefresh || PcHold.Holds(window))
            {
                return;
            }
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (State() != shownState)
            {
                Redraw();
            }
            else
            {
                EverySecond();
            }
        }

        /// <summary>Every frame while the window is open: keys of its own.</summary>
        internal virtual void Keys()
        {
        }

        /// <summary>What moves by itself in a window that is not drawn again.</summary>
        protected virtual void EverySecond()
        {
        }

        /// <summary>Draws the window again once the mouse is up: a click under way still reaches its button.</summary>
        protected void RedrawSoon() => shownState = ~shownState;

        /// <summary>Makes a change the player asked for: it can be taken back, and the window shows it.</summary>
        protected void Change(System.Action change)
        {
            Func<System.Action> changed = Before();
            change();
            Keep(changed());
            Redraw();
        }

        /// <summary>Remembers how to take back a change made here.</summary>
        protected void Keep(System.Action back)
        {
            if (back == null)
            {
                return;
            }
            undo.Add(back);
            if (undo.Count > MaxUndo)
            {
                undo.RemoveAt(0);
            }
        }

        /// <summary>Changes what is shown, not the colony.</summary>
        protected void Show(System.Action change)
        {
            change();
            popup = null;
            Redraw();
        }

        /// <summary>What was done so far cannot be taken back any more.</summary>
        protected void ForgetChanges() => undo.Clear();

        internal void Undo()
        {
            bool dragged = EndDrag();
            if (undo.Count == 0)
            {
                if (dragged)
                {
                    Redraw();
                }
                return;
            }
            System.Action last = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            last();
            popup = null;
            Redraw();
        }

        internal void Escape()
        {
            if (popup != null)
            {
                popup = null;
                Redraw();
            }
            else if (EndDrag() || Back())
            {
                Redraw();
            }
            else
            {
                ManagementMenu.Instance.CloseAll();
            }
        }

        /// <summary>A step of a drag failed: the window is drawn again without it.</summary>
        internal void DragFailed(Exception e)
        {
            Log.WarnOnce("PcHud.Drag", e);
            RedrawSoon();
        }

        private void Remember()
        {
            foreach (KeyValuePair<string, UiScroll> scroll in scrolls)
            {
                if (scroll.Value != null)
                {
                    offsets[scroll.Key] = scroll.Value.Offset;
                }
            }
        }

        /// <summary>It stands over the resources column, as it does until the player moves it away.</summary>
        internal bool OverColumn => window == null || !move.Moved
            || window.anchoredPosition.x < PcLayout.Right && window.anchoredPosition.x + window.sizeDelta.x > PcLayout.ColumnLeft;

        protected void Redraw()
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            EndDrag();
            Remember();
            scrolls.Clear();
            UiKit.Destroy(window);
            popupAnchor = null;
            float w = Mathf.Min(Width, PcLayout.Width - 28f);
            float h = Mathf.Min(MaxHeight, PcLayout.BarTop - 14f - PcColumn.Top);
            window = PcKit.Panel(holder, "Window", PcLayout.Right - w, PcColumn.Top, w, h, PcPanelKind.Solid);
            PcHoverCard.Cover(window);
            move = WindowMove.Title(window, HeadHeight, GetType().Name);
            PcWindowScreen screen = window.gameObject.AddComponent<PcWindowScreen>();
            screen.Window = this;
            screen.ConsumeMouseScroll = true;
            screen.Activate();

            // On a band the title bar's parts stand higher, in its middle.
            bool band = PcKit.Band(window, w, BandHeight) != null;
            RectTransform head = band ? PcKit.Rect(window, "Head", 0f, (BandHeight - 76f) / 2f, w, HeadHeight) : window;
            using (PcTheme.On(band ? PcSurface.Title : PcSurface.Page))
            {
                LocText title = PcKit.Label(head, "Title", Title, Side, 14f, w - 300f, 48f, band ? 30f : 34f, T.T0, false, true);
                PcButton close = PcKit.Button(head, "Close", w - 18f - 36f, 20f, 36f, 36f, PcGlyphs.Cross, 18f, null, null, () => ManagementMenu.Instance.CloseAll());
                close.IconTint = T.T2;
                close.Refresh();
                DrawHead(head, Side + PcKit.Width(title, Title) + 20f, w - 18f - 36f - 26f);
            }
            RectTransform body = PcKit.Rect(window, "Body", Side, HeadHeight, w - 2f * Side, h - HeadHeight - 20f);
            DrawBody(body, w - 2f * Side, h - HeadHeight - 20f);
            if (popup != null)
            {
                OpenPopup(w, h);
            }
            shownState = State();
            nextRefresh = Time.unscaledTime + RefreshSeconds;
        }

        private void OpenPopup(float w, float h)
        {
            if (popupAnchor == null)
            {
                popup = null;
                return;
            }
            // A click anywhere else closes it.
            RectTransform catcher = UiKit.Fill(window, "PopupCatcher");
            UiKit.Image(catcher, Color.clear, null, true);
            PcButton outside = catcher.gameObject.AddComponent<PcButton>();
            outside.Silent = true;
            outside.Clicked = outside.RightClicked = () => Show(() => { });
            RectTransform panel = PcKit.Panel(window, "Popup", 0f, 0f, 10f, 10f, PcPanelKind.Solid, out Image fill);
            fill.color = PcTheme.A(T.PanelBase, 1f);
            Vector2 size = DrawPopup(popup, panel);
            Vector3[] corners = new Vector3[4];
            popupAnchor.GetWorldCorners(corners);
            Vector2 bottomLeft = window.InverseTransformPoint(corners[0]);
            Vector2 topLeft = window.InverseTransformPoint(corners[1]);
            float x = Mathf.Min(bottomLeft.x, w - size.x - 12f);
            float y = -bottomLeft.y + 6f;
            if (y + size.y > h - 8f)
            {
                y = Mathf.Max(8f, Mathf.Min(-topLeft.y - size.y - 6f, h - size.y - 8f));
            }
            UiKit.Place(panel, Mathf.Max(8f, x), y, size.x, size.y);
        }

        // ---- Pieces the windows share ----

        /// <summary>A scroll area that keeps its place when the window is drawn again; set its ContentHeight, then <see cref="Restore"/>.</summary>
        protected UiScroll Scroll(Transform parent, string name, float x, float y, float w, float h)
        {
            UiScroll scroll = UiScroll.Create(parent, name, x, y, w, h);
            PcKit.ThemeScrollbar(scroll);
            scrolls[name] = scroll;
            return scroll;
        }

        protected void Restore(string name)
        {
            if (offsets.TryGetValue(name, out float offset))
            {
                scrolls[name].SetOffset(offset);
            }
        }

        /// <summary>A text button (optional icon before the text); returns its width.</summary>
        internal static float TextButton(Transform parent, string text, Sprite icon, float x, float y, bool rightAligned, System.Action click,
            out PcButton button, string tooltip = null)
        {
            const float size = 15.5f;
            float textW = UiText.Width(text, UiText.Body(16, T.T1, true));
            float w = 28f + textW + (icon != null ? 27f : 0f);
            RectTransform rt = PcKit.Rect(parent, "Button " + text, rightAligned ? x - w : x, y, w, 36f);
            button = Clickable(rt, T.Button, T.ButtonOver, 9f, click);
            float at = 14f;
            using (PcTheme.On(PcSurface.Button))
            {
                if (icon != null)
                {
                    PcKit.Icon(rt, "Icon", icon, at, 8.5f, 19f, 19f, T.T1);
                    at += 27f;
                }
                PcKit.Label(rt, "Text", text, at, 0f, textW + 4f, 36f, size, T.T1, true).overflowMode = TextOverflowModes.Overflow;
            }
            PcKit.Tip(rt.gameObject, tooltip);
            return w;
        }

        /// <summary>Makes a rectangle clickable with a rest and a hover colour.</summary>
        internal static PcButton Clickable(RectTransform rt, Color rest, Color over, float radius, System.Action click, System.Action rightClick = null)
        {
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, rest, PcShapes.Fill(radius, 0f), true);
            button.RestColour = rest;
            button.HoverColour = over;
            button.Clicked = click;
            button.RightClicked = rightClick;
            return button;
        }

        /// <summary>The window's colour with some of another over it, opaque: lines behind a box do not show through.</summary>
        protected static Color Mix(Color over, float alpha)
        {
            Color c = Color.Lerp(PcTheme.A(T.PanelBase, 1f), PcTheme.A(over, 1f), alpha);
            c.a = 1f;
            return c;
        }

        /// <summary>The accent fill and ring of what is chosen.</summary>
        protected static void Chosen(RectTransform rt, PcButton button, float radius)
        {
            button.RestColour = button.HoverColour = T.Chosen;
            button.Refresh();
            UiKit.Image(UiKit.Fill(rt, "Ring"), T.ChosenRing, PcShapes.Outline(radius, 0f, 1.5f));
        }

        /// <summary>A click on <paramref name="button"/> opens or closes a pop-up under it.</summary>
        protected void PopupButton(PcButton button, string key)
        {
            if (popup == key)
            {
                popupAnchor = (RectTransform)button.transform;
            }
            button.Clicked = () =>
            {
                popup = popup == key ? null : key;
                Redraw();
            };
        }

        protected void ClosePopup() => popup = null;

        /// <summary>A small capital heading.</summary>
        protected static LocText Caption(Transform parent, string text, float x, float y, float w)
        {
            return text.Length > 0 ? PcKit.Caption(parent, text, x, y, w) : null;
        }

        /// <summary>The on/off switch; returns its width.</summary>
        internal static float Switch(Transform parent, float right, float y, bool on, System.Action click, string tooltip)
        {
            RectTransform rt = PcKit.Rect(parent, "Switch", right - 46f, y, 46f, 26f);
            Color back = on ? T.SwitchOn : PcTheme.A(T.Ink, 0.16f);
            Clickable(rt, back, back, 13f, click);
            PcKit.Icon(rt, "Knob", PcGlyphs.Dot, on ? 23f : 3f, 3f, 20f, 20f, on ? T.KnobOn : T.T2);
            PcKit.Tip(rt.gameObject, tooltip);
            return 46f;
        }

        /// <summary>A switch with its name before it, right-aligned in the title bar.</summary>
        protected static void HeadSwitch(RectTransform head, float right, string name, bool on, System.Action click, string tooltip)
        {
            Switch(head, right, 25f, on, click, tooltip);
            float w = UiText.Width(name, UiText.Body(16, T.T2)) + 4f;
            LocText label = PcKit.Label(head, "SwitchName", name, right - 46f - 14f - w, 25f, w, 26f, 16f, T.T2);
            label.raycastTarget = true;
            PcKit.Tip(label.gameObject, tooltip);
        }

        /// <summary>The segments of a title bar, one lit.</summary>
        protected static void Segments(RectTransform head, float x, IList<string> names, int on, Action<int> pick) => SegmentsAt(head, x, 19f, names, on, pick);

        /// <summary>Segments anywhere, one lit; returns their width.</summary>
        protected static float SegmentsAt(Transform parent, float x, float y, IList<string> names, int on, Action<int> pick)
        {
            RectTransform back = PcKit.Rect(parent, "Segments", x, y, 10f, 38f);
            UiKit.Image(back, T.HollowOf(0.32f), PcShapes.Fill(T.RadiusS, 0f));
            float at = 3f;
            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                float textW = UiText.Width(names[i], UiText.Body(16, T.T0, true));
                RectTransform rt = PcKit.Rect(back, names[i], at, 3f, textW + 26f, 32f);
                PcButton button = Clickable(rt, Color.clear, PcTheme.A(T.Ink, 0.08f), 8f, () => pick(index));
                if (i == on && T.Pick.a > 0f)
                {
                    button.RestColour = button.HoverColour = T.Pick;
                    button.Refresh();
                }
                else if (i == on)
                {
                    Chosen(rt, button, 8f);
                }
                PcKit.Label(rt, "Text", names[i], 0f, 0f, textW + 26f, 32f, 15.5f, i == on ? T.PickText : T.T2, true, false, TextAlignmentOptions.Center);
                at += textW + 28f;
            }
            back.sizeDelta = new Vector2(at + 1f, 38f);
            return at + 1f;
        }

        /// <summary>The red stroke across an icon: not this one.</summary>
        protected static void Slash(Transform parent, float x, float y, float size)
        {
            PcKit.Icon(parent, "Slash", PcGlyphs.Slash, x, y, size, size, T.Danger);
        }

        protected const float PlaceRow = 56f;
        protected const float DupeRow = 44f;

        /// <summary>An asteroid or a rocket in the left list, with how many live there.</summary>
        protected static void DrawPlace(Transform parent, PcPlace place, float y, float w, bool on, System.Action click)
        {
            RectTransform row = PcKit.Rect(parent, "Place " + place.Name, 0f, y, w, PlaceRow);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 11f, click);
            if (on)
            {
                Chosen(row, button, 11f);
            }
            PcKit.Icon(row, "Icon", place.Icon, 10f, 8f, 40f, 40f);
            LocText name = PcKit.Label(row, "Name", string.Empty, 63f, 0f, w - 63f - 46f, PlaceRow, 17.5f, T.T1, true);
            PcKit.SetLines(name, place.Name);
            PcKit.Label(row, "Count", place.Crew.Count.ToString(), w - 48f, 0f, 36f, PlaceRow, 17f, T.T2, true, false, TextAlignmentOptions.Right);
        }

        /// <summary>A Duplicant's row in the left list, with their face; the name (<see cref="DupeName"/>) and the rest are the caller's.</summary>
        protected static RectTransform DupeLine(Transform parent, MinionIdentity who, float y, float w, bool on, System.Action click)
        {
            RectTransform row = PcKit.Rect(parent, "Duplicant " + who.GetProperName(), 0f, y, w, DupeRow);
            PcButton button = Clickable(row, Color.clear, PcTheme.A(T.Ink, 0.06f), 10f, click);
            if (on)
            {
                Chosen(row, button, 10f);
            }
            PcKit.Icon(row, "Face", PcPlaces.Face(who), 10f, 4f, 36f, 36f);
            return row;
        }

        protected static void DupeName(RectTransform row, string name, float right, Color colour)
        {
            PcKit.SetLines(PcKit.Label(row, "Name", string.Empty, 57f, 0f, right - 61f, DupeRow, 17f, colour, true), name);
        }

        /// <summary>The heading of a list sorted by something: its icon and name, and a cross back to the names.</summary>
        protected void SortedCaption(Transform parent, Sprite icon, string name, float y, float w, System.Action back)
        {
            PcKit.Icon(parent, "SortedBy", icon, 0f, y + 4f, 24f, 24f);
            Caption(parent, name, 34f, y + 7f, w - 80f).color = T.T0;
            PcButton cross = PcKit.Button(parent, "Back", w - 34f, y, 34f, 30f, PcGlyphs.Cross, 14f, null, PcScreensText.BackToNames, () => Show(back));
            cross.IconTint = T.T1;
            cross.Refresh();
        }

        /// <summary>Name and icon of the page on the right.</summary>
        protected static void PageHead(Transform parent, Sprite icon, string text, float w)
        {
            float x = 0f;
            if (icon != null)
            {
                PcKit.Icon(parent, "Icon", icon, 0f, 1f, 38f, 38f);
                x = 50f;
            }
            PcKit.Label(parent, "Heading", text, x, 0f, w - x, 40f, 27f, T.T0, false, true);
        }
    }

    /// <summary>The window's place in the screen stack: above the game's management menu, so Esc, a right click and Ctrl+Z reach it first.</summary>
    internal sealed class PcWindowScreen : KScreen
    {
        public PcWindow Window;

        public override float GetSortKey() => 30f;

        public override void OnKeyDown(KButtonEvent e)
        {
            try
            {
                if (Take(e))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                PcWindows.Fail(ex);
            }
            base.OnKeyDown(e);
        }

        private bool Take(KButtonEvent e)
        {
            if (!KInputManager.currentControllerIsGamepad && !e.Consumed && e.TryConsume(global::Action.Escape))
            {
                Window.Escape();
                return true;
            }
            // The game's hidden screen would put the keyboard in its own search.
            if (!e.Consumed && e.IsAction(global::Action.Find) && Window.Find())
            {
                e.TryConsume(global::Action.Find);
                return true;
            }
            return false;
        }

        public override void OnKeyUp(KButtonEvent e)
        {
            // A right click on the window lowers a level: it must not also close the screen, as one outside does.
            if (GetMouseOver)
            {
                e.TryConsume(global::Action.MouseRight);
            }
            base.OnKeyUp(e);
        }
    }

    /// <summary>
    /// Keeps the game's management screens that have a window of ours from drawing, and opens and closes ours with them. The
    /// game's tables are not even filled meanwhile (<see cref="Replaces"/>, the TableScreen.ScreenUpdate patch): with many
    /// Duplicants that is what makes them slow to open. They fill themselves again once ours are gone.
    /// </summary>
    internal sealed class PcWindows : PcPart
    {
        private static PcWindows shown;

        private static readonly PcResearchWindow research = new PcResearchWindow();
        private static readonly PcReportsWindow reports = new PcReportsWindow();
        private static readonly PcDatabaseWindow database = new PcDatabaseWindow();
        private readonly PcWindow[] windows = { new PcPrioritiesWindow(), new PcConsumablesWindow(), new PcSkillsWindow(), new PcScheduleWindow(), research, reports, database, new PcColonyLifeWindow(), new PcVitalsWindow() };
        private RectTransform root;
        private PcWindow open;

        /// <summary>Went wrong: the game's own screen shows in its place until that is closed.</summary>
        private PcWindow failed;

        public override string Name => "Windows";

        /// <summary>True when our window stands for this screen now.</summary>
        public static bool Replaces(KScreen screen)
        {
            return shown != null && !shown.Failed && PcHudLayer.Shown && shown.WindowOf(screen) is PcWindow window && window != shown.failed;
        }

        /// <summary>The game asked its Research screen to show a research.</summary>
        public static void ShowResearch(string id)
        {
            if (research.IsOpen && Db.Get().Techs.TryGet(id) is Tech tech)
            {
                research.Go(tech);
            }
        }

        /// <summary>The game asked its Reports screen, which it opens first, to show a cycle.</summary>
        public static void ShowReport(int day) => reports.Go(day);

        /// <summary>The game asked its Database screen, which it opens first, to show an article.</summary>
        public static void ShowArticle(string id) => database.Go(id);

        /// <summary>The game asked its Database screen to show this part of the article.</summary>
        public static void ShowPart(ContentContainer part) => database.Focus(part);

        /// <summary>The game's Database screen, back in its place, has not been filled while ours stood for it.</summary>
        public static void FillDatabase()
        {
            CodexScreen screen = ManagementMenu.Instance != null ? ManagementMenu.Instance.codexScreen : null;
            if (screen != null && ManagementMenu.Instance.activeScreen?.screen == screen && string.IsNullOrEmpty(screen.activeEntryID) && !Replaces(screen))
            {
                screen.ChangeArticle(database.At);
            }
        }

        private PcWindow WindowOf(KScreen screen)
        {
            foreach (PcWindow window in windows)
            {
                if (window.GameScreen == screen)
                {
                    return window;
                }
            }
            return null;
        }

        public override void HideGameParts(Action<Component> hide)
        {
            foreach (PcWindow window in windows)
            {
                if (window != failed)
                {
                    hide(window.GameScreen);
                }
            }
        }

        public override void Build(RectTransform holder)
        {
            root = holder;
            shown = this;
        }

        public override void Tick()
        {
            try
            {
                PcPriorityLevels.Tick();
                PcFood.Tick();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.Rules", e);
            }
            try
            {
                Follow();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>Opens and closes ours with the game's.</summary>
        private void Follow()
        {
            ManagementMenu.ScreenData active = ManagementMenu.Instance != null ? ManagementMenu.Instance.activeScreen : null;
            PcWindow wanted = active != null ? WindowOf(active.screen) : null;
            if (wanted == null || wanted != failed)
            {
                failed = null;
            }
            else
            {
                wanted = null;
            }
            // The game's own screens (another mod's) stand there too; the starmap has its own panel.
            PcLayout.WindowOpen = active != null && !PcLayout.StarmapOpen;
            Blueprints.Ui.BpHost.Selector?.StepAside(active != null);
            if (wanted != open)
            {
                PcWindow before = open;
                open = wanted;
                before?.Close();
                open?.Open(root);
            }
            PcLayout.WindowOverColumn = PcLayout.WindowOpen && (open != null ? open.OverColumn : PcGamePieces.OverColumn(active.screen));
            if (open == null)
            {
                return;
            }
            if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && !KeyInput.TextFieldFocused())
            {
                open.Undo();
            }
            open.Keys();
            open.Tick();
        }

        /// <summary>The open window threw: it closes, the others and the rest of the interface stay.</summary>
        internal static void Fail(Exception e)
        {
            PcWindow window = shown?.open;
            Log.WarnOnce("PcHud." + (window != null ? window.GetType().Name : "Windows"), e);
            PcLayout.WindowOpen = PcLayout.WindowOverColumn = false;
            if (window == null)
            {
                return;
            }
            shown.open = null;
            shown.failed = window;
            PcHudLayer.GiveBack(shown);
            FillDatabase();
            try
            {
                window.Forget();
            }
            catch (Exception again)
            {
                Log.WarnOnce("PcHud.CloseWindow", again);
            }
        }

        public override void Forget()
        {
            open = failed = null;
            PcLayout.WindowOpen = PcLayout.WindowOverColumn = false;
            Blueprints.Ui.BpHost.Selector?.StepAside(false);
            foreach (PcWindow window in windows)
            {
                window.Forget();
            }
            root = null;
            PcFood.Rest();
            shown = null;
        }
    }
}
