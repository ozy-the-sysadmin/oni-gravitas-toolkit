using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The game's pop-ups in the interface's look: the Printing Pod's choice, the pause menu and the questions. Each is drawn
    /// inside the game's own screen, whose panel is made invisible: the game's keys, pause, sounds, veil and order on the
    /// screen stay, and every button here presses the game's. One that fails gives the game's panel back.
    /// </summary>
    internal sealed class PcPopups : PcPart
    {
        private static PcPopups part;
        private static readonly PcPopup print = new PcPrintPopup(), pause = new PcPausePopup();

        /// <summary>The questions open now: kept while the interface is drawn again.</summary>
        private static readonly List<PcPopup> questions = new List<PcPopup>();

        public override string Name => "Popups";

        public override PcSurface Surface => PcSurface.Page;

        public override void Build(RectTransform root) => part = this;

        public override void Tick()
        {
            print.Follow();
            pause.Follow();
            for (int i = questions.Count - 1; i >= 0; i--)
            {
                if (questions[i].Gone)
                {
                    questions[i].Close();
                    questions.RemoveAt(i);
                }
                else
                {
                    questions[i].Follow();
                }
            }
        }

        public override void Forget()
        {
            part = null;
            print.Close();
            pause.Close();
            questions.ForEach(question => question.Close());
        }

        /// <summary>One of the game's screens opened or closed: ours follows in the same frame.</summary>
        public static void Now()
        {
            if (part != null && !part.Failed)
            {
                using (PcTheme.On(PcSurface.Page))
                {
                    part.Tick();
                }
            }
        }

        public static void Ask(ConfirmDialogScreen dialog)
        {
            if (Add(dialog, () => new PcQuestionPopup(dialog)))
            {
                Now();
            }
        }

        /// <summary>Its texts and buttons are added after this: it is drawn at the end of the frame.</summary>
        public static void Tell(InfoDialogScreen dialog) => Add(dialog, () => new PcInfoPopup(dialog));

        private static bool Add(KScreen dialog, Func<PcPopup> make)
        {
            if (part == null || part.Failed || questions.Exists(question => question.Screen == dialog))
            {
                return false;
            }
            questions.Add(make());
            return true;
        }

        /// <summary>The colony is left: a pop-up that failed is tried again in the next one.</summary>
        public static void OnSceneLeft()
        {
            questions.Clear();
            print.Failed = pause.Failed = false;
        }
    }

    /// <summary>One of the game's pop-ups drawn our way (<see cref="PcPopups"/>).</summary>
    internal abstract class PcPopup
    {
        protected const float HeadHeight = 74f, Side = 22f, ButtonHeight = 46f;
        private const float BandHeight = 62f;

        private readonly List<CanvasGroup> cleared = new List<CanvasGroup>();
        private RectTransform holder;
        private int shown;

        /// <summary>To be drawn again at the next frame.</summary>
        protected bool redraw;

        /// <summary>It threw: the game's own shows until the colony is left.</summary>
        public bool Failed;

        protected static PcTheme T => PcTheme.Current;

        protected RectTransform Window { get; private set; }

        /// <summary>Room on the screen, in design units.</summary>
        protected Vector2 Room { get; private set; }

        /// <summary>The game's screen.</summary>
        public abstract KScreen Screen { get; }

        /// <summary>The game's screen no longer exists.</summary>
        public bool Gone => Screen == null;

        /// <summary>The game's screen shows its panel now.</summary>
        protected virtual bool Stands => Screen.gameObject.activeInHierarchy;

        /// <summary>The panels of the game's screen that ours replaces.</summary>
        protected abstract void Clear(Action<Component> clear);

        /// <summary>A number that changes when it must be drawn again.</summary>
        protected abstract int State();

        /// <summary>Makes the window (<see cref="Make"/>) and fills it.</summary>
        protected abstract void Fill();

        /// <summary>The window is about to be destroyed: what belongs to the game goes back.</summary>
        protected virtual void Emptied()
        {
        }

        public void Follow()
        {
            if (Failed)
            {
                return;
            }
            try
            {
                if (Gone || !Stands)
                {
                    Close();
                }
                else if (holder == null || redraw || State() != shown && !PcHold.Holds(Window))
                {
                    Draw();
                }
            }
            catch (Exception e)
            {
                Failed = true;
                Log.WarnOnce("PcHud." + GetType().Name, e);
                Close();
            }
        }

        public void Close()
        {
            try
            {
                Empty();
            }
            catch (Exception e)
            {
                Log.WarnOnce("PcHud.ClosePopup", e);
            }
            UiKit.Destroy(holder);
            holder = null;
            foreach (CanvasGroup group in cleared)
            {
                if (group != null)
                {
                    group.alpha = 1f;
                    group.blocksRaycasts = true;
                }
            }
            cleared.Clear();
        }

        private void Empty()
        {
            if (Window != null)
            {
                Emptied();
                UiKit.Destroy(Window);
            }
            Window = null;
        }

        protected void Draw()
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            if (holder == null)
            {
                Hang();
                Clear(piece =>
                {
                    if (piece != null)
                    {
                        // Left in place when ours closes: one being destroyed would block a new one in the same frame.
                        CanvasGroup group = piece.gameObject.AddOrGet<CanvasGroup>();
                        group.alpha = 0f;
                        group.blocksRaycasts = false;
                        cleared.Add(group);
                    }
                });
            }
            redraw = false;
            Empty();
            Fill();
            shown = State();
        }

        /// <summary>Our layer in the game's screen, over the whole canvas in design units as <see cref="PcHudLayer"/>'s is.</summary>
        private void Hang()
        {
            Transform parent = Screen.transform;
            RectTransform canvas = (RectTransform)parent.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            holder = UiKit.Rect(parent, "GravitasToolkitPopup");
            holder.gameObject.layer = parent.gameObject.layer;
            holder.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            float k = PcLayout.CanvasUnitsPerDesign(canvas.rect.size);
            Room = canvas.rect.size * k;
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = Room;
            holder.localScale = Vector3.one * (canvas.lossyScale.x / k / parent.lossyScale.x);
            holder.position = canvas.TransformPoint(canvas.rect.center);
        }

        /// <summary>
        /// The window, in the middle of the screen; its height is set by <see cref="Size"/>. With a <paramref name="title"/> it
        /// has a title bar the player can drag it by, and a × that runs <paramref name="close"/>.
        /// </summary>
        protected void Make(float w, string title, System.Action close, string closeTip)
        {
            Window = PcKit.Panel(holder, "Window", (Room.x - w) / 2f, 0f, w, 100f, PcPanelKind.Solid);
            if (title == null)
            {
                return;
            }
            bool band = PcKit.Band(Window, w, BandHeight) != null;
            RectTransform head = PcKit.Rect(Window, "Head", 0f, band ? (BandHeight - 76f) / 2f : -4f, w, HeadHeight);
            using (PcTheme.On(band ? PcSurface.Title : PcSurface.Page))
            {
                PcKit.Label(head, "Title", title, Side, 14f, w - 100f, 48f, band ? 30f : 33f, T.T0, false, true);
                PcButton cross = PcKit.Button(head, "Close", w - 18f - 36f, 20f, 36f, 36f, PcGlyphs.Cross, 18f, null, closeTip, close);
                cross.IconTint = T.T2;
                cross.Refresh();
            }
        }

        /// <summary>The window's height, once filled: it stands a little above the middle.</summary>
        protected void Size(float h)
        {
            Window.sizeDelta = new Vector2(Window.sizeDelta.x, h);
            Window.anchoredPosition = new Vector2(Window.anchoredPosition.x, -Mathf.Max(12f, Mathf.Round((Room.y - h) * 0.45f)));
        }

        /// <summary>The player can drag the window by its title. Once its size is set.</summary>
        protected void Movable()
        {
            WindowMove.Title(Window, HeadHeight - 8f, GetType().Name);
            Window.Find("Title band").SetAsFirstSibling();
            Transform band = Window.Find("Band");
            if (band != null)
            {
                band.SetAsFirstSibling();
            }
        }

        protected enum Look
        {
            Plain,
            /// <summary>What most want.</summary>
            Main,
            /// <summary>Something is lost.</summary>
            Loses,
            /// <summary>Nothing to do yet.</summary>
            Waits,
        }

        protected static float TextWidth(string text) => UiText.Width(text, UiText.Body(17, T.T0, true));

        /// <summary>A large button with a text.</summary>
        protected static PcButton Press(Transform parent, string text, float x, float y, float w, Look look, System.Action click)
        {
            RectTransform rt = PcKit.Rect(parent, "Button " + text, x, y, w, ButtonHeight);
            Color rest = look == Look.Main ? T.Main : look == Look.Loses ? T.DangerDeep : look == Look.Waits ? PcTheme.A(T.Ink, 0.06f) : T.Button;
            Color over = look == Look.Waits ? rest : look == Look.Plain ? T.ButtonOver : Color.Lerp(rest, Color.white, 0.14f);
            PcButton button = PcWindow.Clickable(rt, rest, over, T.RadiusS, click);
            button.Refresh();
            Color ink = look == Look.Main ? T.MainText : look == Look.Loses ? T.OnDangerDeep : look == Look.Waits ? T.T3 : PcTheme.Of(PcSurface.Button).T1;
            PcKit.SetFitted(PcKit.Label(rt, "Text", string.Empty, 10f, 0f, w - 20f, ButtonHeight, 16.5f, ink, true, false, TextAlignmentOptions.Center),
                text, w - 20f, 16.5f, 13f, ButtonHeight);
            return button;
        }

        /// <summary>A text on as many lines as it needs; returns its height.</summary>
        protected static float Wrapped(Transform parent, string name, string text, float x, float y, float w, float size, Color colour, out LocText label, bool bold = false)
        {
            label = PcKit.Label(parent, name, string.Empty, x, y, w, 20f, size, colour, bold, false, TextAlignmentOptions.TopLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.richText = true;
            label.lineSpacing = 6f;
            UiKit.SetText(label, text);
            float h = Mathf.Ceil(label.GetPreferredValues(label.text, w, 0f).y);
            UiKit.Place(label.rectTransform, x, y, w, h);
            return h;
        }

        /// <summary>What a pop-up says; more than <paramref name="room"/> scrolls. Returns its height.</summary>
        protected float Body(string text, float x, float y, float w, float room)
        {
            float h = Wrapped(Window, "Text", text, x, y, w, 17f, T.T1, out LocText label);
            label.AllowLinks = true;
            if (h <= room)
            {
                return h;
            }
            UiScroll scroll = UiScroll.Create(Window, "Scroll", x, y, w + 12f, room);
            PcKit.ThemeScrollbar(scroll);
            label.transform.SetParent(scroll.Content, false);
            h = Mathf.Ceil(label.GetPreferredValues(label.text, w - 8f, 0f).y);
            UiKit.Place(label.rectTransform, 0f, 0f, w - 8f, h);
            scroll.ContentHeight = h;
            return room;
        }

        /// <summary>The tooltip the game gave to a piece of its own.</summary>
        protected static string TipOf(Component piece) => piece.TryGetComponent(out ToolTip tip) && tip.multiStringCount > 0 ? tip.GetMultiString(0) : null;

        /// <summary>A text the game writes in capitals ("SAVE AND QUIT"), as the rest is written.</summary>
        protected static string Calm(string text)
        {
            text = UiText.Plain(text ?? string.Empty).Trim();
            System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.CurrentCulture;
            return text.Length > 3 && !System.Linq.Enumerable.Any(text, char.IsLower) ? text.Substring(0, 1) + text.Substring(1).ToLower(culture) : text;
        }
    }
}
