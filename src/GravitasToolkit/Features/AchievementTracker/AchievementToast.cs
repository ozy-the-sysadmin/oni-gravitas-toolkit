using System;
using GravitasToolkit.Core;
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
    /// (mock _previews/achievement-toast). The queue and the clock are those of every <see cref="Notice{T}"/>; "+n" counts
    /// those waiting. A click opens the tracker on that achievement, × closes it. It waits while a full-screen management
    /// screen, the pause menu or the tracker window is open. It plays no sound: earned already has the game's chime from its
    /// own message.
    ///
    /// With the PC interface up it takes that interface's theme (glass and its tint); otherwise the tracker's own
    /// game look. All sizes are design units (px at 2560x1440, 100 %; <see cref="PcLayout"/>).
    /// </summary>
    internal sealed class AchievementToast : Notice<AchievementToast.News>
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
        /// <summary>As high as the longest achievement makes it.</summary>
        private const float MostHeight = 160f;
        /// <summary>The tracker's pinned list's slot under the management buttons (its 60 canvas units at 1440p).</summary>
        private const float GameRest = 66f;

        internal struct News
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
        private float rest;
        private float height;
        private float k = 1f;
        private int moreShown = -1;

        /// <param name="held">True while no toast may show (a full-screen screen, the tracker window...).</param>
        /// <param name="opened">A click on the toast: the achievement's id and whether it was lost.</param>
        /// <param name="covers">Each frame the toast moves: how far down it reaches, in canvas units (0: gone).</param>
        public AchievementToast(Func<bool> held, Action<string, bool> opened, Action<float> covers)
        {
            this.held = held;
            this.opened = opened;
            this.covers = covers;
        }

        protected override string Name => "AchievementTracker.Toast";

        protected override float HoldSeconds => 6f;

        protected override RectTransform Panel => panel;

        protected override bool Held => held() || Themed && !FindPlace(out _);

        /// <summary>It would cover the PC interface's message window and its ×.</summary>
        protected override bool InTheWay => look.Glass && PcMessages.WindowRect.Overlaps(new Rect(panel.anchoredPosition.x, rest, Width, height));

        private static bool Themed => PcHud.PcHud.Serves && PcHudLayer.Shown;

        protected override bool Same(News a, News b) => a.Id == b.Id && a.Lost == b.Lost;

        /// <summary>Queues an announcement (once per achievement and kind).</summary>
        public void Add(string id, bool lost)
        {
            if (!string.IsNullOrEmpty(id))
            {
                Add(new News { Id = id, Lost = lost });
            }
        }

        /// <summary>Drops the announcements still waiting of one kind; the one on screen stays.</summary>
        public void DropQueued(bool lost) => DropQueued(news => news.Lost == lost);

        protected override void Hover(bool over)
        {
            back.color = over ? look.BackHover : look.Back;
            edge.color = over ? look.EdgeHover : look.Edge;
        }

        /// <summary>Slides it to where the clock says and reports how far down it reaches.</summary>
        protected override void Place(float shown, float left)
        {
            float y = Mathf.Lerp(-(rest + height + 20f), 0f, shown);
            panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, -(rest + y));
            if (!Mathf.Approximately(fill.anchorMax.x, left))
            {
                fill.anchorMax = new Vector2(left, 1f);
            }
            covers(Mathf.Max(0f, rest + y + height) / k);
        }

        protected override void Waiting(int n)
        {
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

        protected override bool Build(News next)
        {
            AchievementInfo info = AchievementProgress.Get(next.Id);
            GameScreenManager screens = GameScreenManager.Instance;
            if (info == null || screens == null || screens.ssOverlayCanvas == null)
            {
                return false;
            }
            look = Themed ? GlassLook(next.Lost) : GameLook(next.Lost);
            Build((RectTransform)screens.ssOverlayCanvas.transform, info, next.Lost);
            moreShown = -1;
            return true;
        }

        private void Build(RectTransform canvas, AchievementInfo info, bool lost)
        {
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
            if (look.Glass)
            {
                FindPlace(out x);
            }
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
            closePointer.Clicked = Dismiss;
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

        /// <summary>The middle of the PC interface's screen, else right or left of its message window; false: no room beside that.</summary>
        private static bool FindPlace(out float x)
        {
            Rect message = PcMessages.WindowRect;
            x = Mathf.Round((PcLayout.Width - Width) / 2f);
            if (Clear(message, x))
            {
                return true;
            }
            float right = message.xMax + Gap, left = message.xMin - Gap - Width;
            // Over the resources column only when nothing else is left.
            x = right + Width <= PcLayout.ColumnLeft || left < PcLayout.Margin ? right : left;
            return x + Width <= PcLayout.Right;
        }

        private static bool Clear(Rect message, float x) => !message.Overlaps(new Rect(x, PcLayout.NoticeTop(x, x + Width), Width, MostHeight));

        /// <summary>
        /// Where it rests: with the PC interface, level with the top row when it fits between the time panel and the
        /// screens bar, else under that row; in the game look, the pinned list's slot under the management buttons, or
        /// under the game's overlay row where that would touch it (small screens).
        /// </summary>
        private float RestTop(float x)
        {
            if (look.Glass)
            {
                return PcLayout.NoticeTop(x, x + Width);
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

        protected override void Destroy()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(root.gameObject);
            }
            root = null;
            panel = null;
            closePointer = null;
            covers(0f);
        }

        private void OnClicked()
        {
            if (Standing)
            {
                News clicked = Shown;
                Leave();
                opened(clicked.Id, clicked.Lost);
            }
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
