using System;
using System.Collections.Generic;
using GravitasToolkit.Features.PcHud;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.AchievementTrackerText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The panel that drops from the top centre when the colony earns an achievement or can no longer earn one
    /// (mock _previews/achievement-toast). One at a time, the others queued with a "+n" count; in 0.3 s, holds 6 s
    /// (3 s while 4 or more wait), out 0.25 s, in real seconds. Hover stops the clock, a click opens the tracker on
    /// that achievement, × closes it. It waits while a full-screen management screen, the pause menu or the tracker
    /// window is open. It plays no sound: earned already has the game's chime from its own message.
    ///
    /// With the PC interface up it takes that interface's theme (glass and its tint); otherwise the tracker's own
    /// game look. It is built when shown and destroyed when it leaves, so a theme, scale or interface change never
    /// leaves a stale one. All sizes are design units (px at 2560x1440, 100 %; <see cref="PcLayout"/>).
    /// </summary>
    internal sealed class AchievementToast
    {
        private const float Width = 620f;
        private const float PadLeft = 14f;
        private const float PadTop = 14f;
        private const float PadRight = 52f;
        private const float PadBottom = 17f;
        private const float IconSize = 64f;
        private const float IconGap = 16f;
        private const float TextX = PadLeft + IconSize + IconGap;
        private const float TextWidth = Width - TextX - PadRight;
        private const float CloseSize = 28f;
        private const float BarHeight = 3f;
        private const float Gap = 12f;
        /// <summary>The tracker's pinned list's slot under the management buttons (its 60 canvas units at 1440p).</summary>
        private const float GameRest = 66f;

        private const float InSeconds = 0.32f;
        private const float OutSeconds = 0.24f;
        private const float HoldSeconds = 6f;
        private const float ShortHoldSeconds = 3f;
        private const int ShortHoldQueue = 4;
        private const float AfterHoverSeconds = 1.5f;

        private enum Phase
        {
            None,
            In,
            Hold,
            Out,
        }

        private struct Pending
        {
            public string Id;
            public bool Lost;
        }

        /// <summary>Colours of one look: the PC interface's theme, or the tracker's game look.</summary>
        private struct Look
        {
            public Color Back, BackHover, Edge, EdgeHover, Word, Name, Text, CloseBack, CloseBackHover, CloseText, Track, Fill, MoreBack, MoreText;
            public Sprite Shape, Outline;
            public bool Glass;
        }

        private readonly List<Pending> queue = new List<Pending>();
        private readonly Func<bool> held;
        private readonly Action<string, bool> opened;
        private readonly Action<float> covers;

        private RectTransform root;
        private RectTransform panel;
        private Image back;
        private Image edge;
        private Image closeBack;
        private RectTransform fill;
        private LocText more;
        private Look look;
        private UiPointer closePointer;
        private Pending shown;
        private Phase phase;
        private float phaseTime;
        private float holdLeft;
        private float holdTotal;
        private float rest;
        private float height;
        private float k = 1f;
        private int moreShown = -1;
        private bool hovered;
        private bool ticking;

        /// <param name="held">True while no toast may show (a full-screen screen, the tracker window...).</param>
        /// <param name="opened">A click on the toast: the achievement's id and whether it was lost.</param>
        /// <param name="covers">Each frame the toast moves: how far down it reaches, in canvas units (0: gone).</param>
        public AchievementToast(Func<bool> held, Action<string, bool> opened, Action<float> covers)
        {
            this.held = held;
            this.opened = opened;
            this.covers = covers;
        }

        public bool Busy => phase != Phase.None || queue.Count > 0;

        /// <summary>Queues an announcement (once per achievement and kind).</summary>
        public void Add(string id, bool lost)
        {
            if (string.IsNullOrEmpty(id) || (phase != Phase.None && shown.Id == id && shown.Lost == lost))
            {
                return;
            }
            foreach (Pending p in queue)
            {
                if (p.Id == id && p.Lost == lost)
                {
                    return;
                }
            }
            queue.Add(new Pending { Id = id, Lost = lost });
            SetTicking(true);
        }

        /// <summary>Drops the announcements still waiting of one kind; the one on screen stays.</summary>
        public void DropQueued(bool lost)
        {
            queue.RemoveAll(p => p.Lost == lost);
        }

        /// <summary>Drops the toast and the queue (colony left, option off).</summary>
        public void Clear()
        {
            queue.Clear();
            DestroyPanel();
            SetTicking(false);
        }

        private void SetTicking(bool want)
        {
            if (want == ticking)
            {
                return;
            }
            ticking = want;
            if (want)
            {
                Ticker.Update += Tick;
            }
            else
            {
                Ticker.Update -= Tick;
            }
        }

        private void Tick()
        {
            try
            {
                Step(Time.unscaledDeltaTime);
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Toast", e);
                Clear();
            }
        }

        private void Step(float dt)
        {
            if (phase != Phase.None && root == null)
            {
                // Its canvas went (colony left, interface rebuilt): the announcement is dropped.
                phase = Phase.None;
                covers(0f);
            }
            if (phase == Phase.None)
            {
                if (queue.Count == 0)
                {
                    SetTicking(false);
                    return;
                }
                if (held())
                {
                    return;
                }
                Pending next = queue[0];
                queue.RemoveAt(0);
                if (!Show(next))
                {
                    return;
                }
            }
            phaseTime += dt;
            switch (phase)
            {
                case Phase.In:
                    if (phaseTime >= InSeconds)
                    {
                        Enter(Phase.Hold);
                    }
                    break;
                case Phase.Hold:
                    bool over = UiKit.Contains(panel, KInputManager.GetMousePos());
                    if (over != hovered)
                    {
                        hovered = over;
                        back.color = over ? look.BackHover : look.Back;
                        edge.color = over ? look.EdgeHover : look.Edge;
                        if (!over)
                        {
                            holdLeft = Mathf.Max(holdLeft, AfterHoverSeconds);
                        }
                    }
                    if (!hovered)
                    {
                        holdLeft -= dt;
                    }
                    if (holdLeft <= 0f)
                    {
                        Enter(Phase.Out);
                    }
                    break;
                case Phase.Out:
                    if (phaseTime >= OutSeconds)
                    {
                        DestroyPanel();
                        return;
                    }
                    break;
            }
            UpdateMore();
            Place();
        }

        private void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }

        /// <summary>Slides it to where the clock says and reports how far down it reaches.</summary>
        private void Place()
        {
            float hidden = -(rest + height + 20f);
            float y;
            switch (phase)
            {
                case Phase.In:
                    float a = Mathf.Clamp01(phaseTime / InSeconds);
                    y = Mathf.Lerp(hidden, 0f, 1f - (1f - a) * (1f - a) * (1f - a));
                    break;
                case Phase.Out:
                    float b = Mathf.Clamp01(phaseTime / OutSeconds);
                    y = Mathf.Lerp(0f, hidden, b * b * b);
                    break;
                default:
                    y = 0f;
                    break;
            }
            panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, -(rest + y));
            float fraction = holdTotal > 0f ? Mathf.Clamp01(phase == Phase.In ? 1f : phase == Phase.Out ? 0f : holdLeft / holdTotal) : 0f;
            if (!Mathf.Approximately(fill.anchorMax.x, fraction))
            {
                fill.anchorMax = new Vector2(fraction, 1f);
            }
            covers(Mathf.Max(0f, rest + y + height) / k);
        }

        private void UpdateMore()
        {
            int n = queue.Count;
            if (n == moreShown)
            {
                return;
            }
            moreShown = n;
            more.transform.parent.gameObject.SetActive(n > 0);
            if (n > 0)
            {
                UiKit.SetText(more, string.Format(T.ToastMoreFormat, n));
                RectTransform pill = (RectTransform)more.transform.parent;
                float w = Mathf.Max(34f, PcKit.Width(more, more.text) + 16f);
                UiKit.Place(pill, Width - 12f - w, height - 15f - 26f, w, 26f);
                UiKit.Place((RectTransform)more.transform, 0f, 0f, w, 26f);
            }
        }

        // ---- Building ---------------------------------------------------------------------------------

        private bool Show(Pending next)
        {
            AchievementInfo info = AchievementProgress.Get(next.Id);
            GameScreenManager screens = GameScreenManager.Instance;
            if (info == null || screens == null || screens.ssOverlayCanvas == null)
            {
                return false;
            }
            shown = next;
            look = PcHud.PcHud.Serves && PcHudLayer.Shown ? GlassLook(next.Lost) : GameLook(next.Lost);
            Build((RectTransform)screens.ssOverlayCanvas.transform, info, next.Lost);
            holdTotal = holdLeft = queue.Count >= ShortHoldQueue ? ShortHoldSeconds : HoldSeconds;
            hovered = false;
            moreShown = -1;
            Enter(Phase.In);
            return true;
        }

        private void Build(RectTransform canvas, AchievementInfo info, bool lost)
        {
            DestroyPanel();
            Vector2 size = canvas.rect.size;
            k = PcLayout.CanvasUnitsPerDesign(size);
            root = UiKit.Rect(canvas, "GravitasToolkitAchievementToast");
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = size * k;
            root.localScale = Vector3.one / k;
            // In front of the HUD (the PC interface's layer, else the tracker's list), under the game's screens and dialogs.
            RectTransform pc = PcHudLayer.Root;
            root.SetSiblingIndex(pc != null && pc.parent == canvas ? pc.GetSiblingIndex() + 1 : Mathf.Min(1, canvas.childCount - 1));

            float screenW = size.x * k;
            float x = Mathf.Round((screenW - Width) / 2f);
            panel = PcKit.Rect(root, "Toast", x, 0f, Width, 100f);
            back = UiKit.Image(panel, look.Back, look.Shape, true);
            edge = UiKit.Image(UiKit.Fill(panel, "Edge"), look.Edge, look.Outline);
            UiPointer body = panel.gameObject.AddComponent<UiPointer>();
            body.Clicked = OnClicked;

            Image icon = PcKit.Icon(panel, "Icon", info.Icon, PadLeft, PadTop, IconSize, IconSize,
                AchievementTrackerWindow.IconColour(lost ? AchievementState.Failed : AchievementState.Earned));
            icon.raycastTarget = false;

            LocText word = PcKit.Label(panel, "Word", lost ? T.ToastLost : T.ToastEarned, TextX, PadTop, TextWidth, 16f, 13f, look.Word, true);
            word.fontStyle |= FontStyles.UpperCase;
            word.characterSpacing = 8f;
            float y = PadTop + 13f + 9f;
            LocText name = PcKit.Label(panel, "Name", string.Empty, TextX, y, TextWidth, 32f, 28f, look.Name, false, true);
            PcKit.SetFitted(name, UiText.Plain(info.Achievement.Name), TextWidth, 28f, 22f);
            float nameH = Mathf.Max(32f, name.GetPreferredValues(name.text, TextWidth, 0f).y);
            UiKit.Place(name.rectTransform, TextX, y, TextWidth, nameH);
            y += nameH + 4f;
            LocText text = PcKit.Label(panel, "Description", string.Empty, TextX, y, TextWidth, 22f, 16.5f, look.Text);
            PcKit.SetFitted(text, UiText.Plain(info.Achievement.description), TextWidth, 16.5f, 16.5f, 44f, false);
            float textH = text.GetPreferredValues(text.text, TextWidth, 0f).y;
            UiKit.Place(text.rectTransform, TextX, y, TextWidth, textH);
            height = Mathf.Ceil(Mathf.Max(PadTop + IconSize + PadBottom, y + textH + PadBottom));
            panel.sizeDelta = new Vector2(Width, height);

            RectTransform close = PcKit.Rect(panel, "Close", Width - 12f - CloseSize, 12f, CloseSize, CloseSize);
            closeBack = UiKit.Image(close, look.CloseBack, PcShapes.Fill(8f, 0f), true);
            PcKit.Label(close, "X", "×", 0f, 0f, CloseSize, CloseSize, 21f, look.CloseText, true, false, TextAlignmentOptions.Center);
            closePointer = close.gameObject.AddComponent<UiPointer>();
            closePointer.Clicked = OnClose;
            closePointer.Hovered = over => closeBack.color = over ? look.CloseBackHover : look.CloseBack;
            UiKit.Tip(close.gameObject, T.ToastClose);

            RectTransform pill = PcKit.Rect(panel, "More", Width - 46f, height - 41f, 34f, 26f);
            UiKit.Image(pill, look.MoreBack, PcShapes.Pill);
            more = PcKit.Label(pill, "Count", string.Empty, 0f, 0f, 34f, 26f, 14f, look.MoreText, true, false, TextAlignmentOptions.Center);
            pill.gameObject.SetActive(false);

            // The time line along the bottom, inside the corners.
            float inset = look.Glass ? Mathf.Max(PcKit.T.Radius, PcKit.T.Cut) : 6f;
            RectTransform track = PcKit.Rect(panel, "Time", inset, height - BarHeight - 1f, Width - 2f * inset, BarHeight);
            UiKit.Image(track, look.Track);
            fill = UiKit.Fill(track, "Left");
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            UiKit.Image(fill, look.Fill);

            rest = RestTop(x);
        }

        /// <summary>
        /// Where it rests: with the PC interface, level with the top row when it fits between the time panel and the
        /// screens bar, else under that row; in the game look, the pinned list's slot under the management buttons, or
        /// under the game's overlay row where that would touch it (small screens).
        /// </summary>
        private float RestTop(float x)
        {
            if (look.Glass)
            {
                bool fits = x >= PcLayout.TimeRight + Gap && x + Width <= PcLayout.ScreensLeft - Gap;
                return fits ? PcLayout.Margin : PcLayout.TopRowBottom + Gap;
            }
            float top = GameRest;
            // The management menu's own rect is far wider and taller than its buttons: each button counts instead
            // (once per toast, not per frame).
            if (ManagementMenu.Instance != null && ManagementMenu.Instance.gameObject.activeInHierarchy)
            {
                foreach (KToggle button in ManagementMenu.Instance.GetComponentsInChildren<KToggle>())
                {
                    top = Below(button.transform as RectTransform, x, top);
                }
            }
            if (OverlayMenu.Instance != null && OverlayMenu.Instance.gameObject.activeInHierarchy)
            {
                top = Below(OverlayMenu.Instance.transform as RectTransform, x, top);
            }
            return top;
        }

        private float Below(RectTransform rt, float x, float top)
        {
            if (rt == null)
            {
                return top;
            }
            rt.GetWorldCorners(corners);
            Vector2 min = root.InverseTransformPoint(corners[0]);
            Vector2 max = root.InverseTransformPoint(corners[2]);
            // Root-local, centre pivot: to top-left design units, y down.
            float left = min.x + root.rect.width / 2f;
            float right = max.x + root.rect.width / 2f;
            float upper = root.rect.height / 2f - max.y;
            float lower = root.rect.height / 2f - min.y;
            bool overlaps = right > x && left < x + Width && upper < top + height && lower > top && lower - upper < root.rect.height / 2f;
            return overlaps ? Mathf.Ceil(lower + Gap) : top;
        }

        private static readonly Vector3[] corners = new Vector3[4];

        private void DestroyPanel()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
            root = null;
            panel = null;
            closePointer = null;
            if (phase != Phase.None)
            {
                phase = Phase.None;
                covers(0f);
            }
        }

        private void OnClose()
        {
            if (phase == Phase.In || phase == Phase.Hold)
            {
                Enter(Phase.Out);
            }
        }

        private void OnClicked()
        {
            if (phase == Phase.None || phase == Phase.Out)
            {
                return;
            }
            Pending clicked = shown;
            DestroyPanel();
            opened(clicked.Id, clicked.Lost);
        }

        // ---- Looks ------------------------------------------------------------------------------------

        private static Look GlassLook(bool lost)
        {
            PcTheme t = PcKit.T;
            Color accent = lost ? t.Danger : t.Pos;
            return new Look
            {
                Glass = true,
                Back = t.Glass,
                BackHover = t.GlassSolid,
                Edge = t.Line,
                EdgeHover = t.Line2,
                Word = accent,
                Name = t.T1,
                Text = t.T2,
                CloseBack = PcTheme.A(t.Ink, 0.07f),
                CloseBackHover = PcTheme.A(t.Ink, 0.18f),
                CloseText = t.T2,
                Track = PcTheme.A(t.Ink, 0.06f),
                Fill = PcTheme.A(accent, 0.8f),
                MoreBack = PcTheme.A(t.Ink, 0.1f),
                MoreText = t.T1,
                Shape = PcShapes.Fill(t.Radius, t.Cut),
                Outline = PcShapes.Outline(t.Radius, t.Cut, t.Edge),
            };
        }

        /// <summary>The tracker's list colours: the game's dark panel, gold for earned, the game's red for lost.</summary>
        private static Look GameLook(bool lost)
        {
            Color accent = lost ? (Color)global::Constants.NEGATIVE_COLOR : AchievementTrackerWindow.EarnedColour;
            Color white = Color.white;
            return new Look
            {
                Glass = false,
                Back = new Color32(31, 34, 43, 235),
                BackHover = new Color32(43, 47, 59, 245),
                Edge = PcTheme.A(white, 0.12f),
                EdgeHover = PcTheme.A(white, 0.25f),
                Word = accent,
                Name = white,
                Text = new Color(0.75f, 0.75f, 0.75f),
                CloseBack = PcTheme.A(white, 0.07f),
                CloseBackHover = PcTheme.A(white, 0.18f),
                CloseText = new Color(0.75f, 0.75f, 0.75f),
                Track = PcTheme.A(white, 0.06f),
                Fill = accent,
                MoreBack = PcTheme.A(white, 0.1f),
                MoreText = white,
                Shape = PcShapes.Fill(6f, 0f),
                Outline = PcShapes.Outline(6f, 0f, 1f),
            };
        }
    }
}
