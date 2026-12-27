using System.Collections.Generic;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using GravitasToolkit.Features.PcHud;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.AchievementTrackerText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The compact list of pinned achievements at the top centre of the colony screen.
    ///
    /// It is the first child of the game's screen-space overlay canvas, so it takes the player's interface
    /// scale, hides with the rest of the interface in screenshot mode, and every game screen draws over it
    /// (management screens, the pause menu, dialogs). Top centre is free between the cycle figures and the
    /// management buttons; it starts below the slot a top-centre frame rate counter from another mod can use there. It takes no
    /// clicks. Text is only set when it changed, from the feature's once-a-second refresh.
    /// </summary>
    internal sealed class AchievementTrackerHud
    {
        /// <summary>
        /// Below the top edge, clear of a top-centre frame rate counter from another mod (about 26 px tall) and of the
        /// management buttons (Vitals, Consumables...), whose bottom edge is about 47 units down: at 40 a wide list
        /// ran under them (seen at 2560x1440).
        /// </summary>
        private const float TopOffset = 60f;
        /// <summary>Space between the achievement toast and the list while the toast is out.</summary>
        private const float CoverGap = 10f;
        private const int MaxEntries = 5;
        /// <summary>A progress line wider than this wraps onto more lines (the HUD takes no hover, so nothing is cut).</summary>
        private const float MaxTextWidth = 420f;
        private const float IconSize = 22f;
        private const float BarWidth = 80f;
        private const float BarHeight = 6f;
        private const int NameFontSize = 14;
        private const int LineFontSize = 13;
        private const int HeaderFontSize = 12;

        /// <summary>The dark blue-grey of the game's panels, partly transparent.</summary>
        private static readonly Color32 BackgroundColour = new Color32(31, 34, 43, 200);
        private static readonly Color HeaderColour = new Color(0.75f, 0.75f, 0.75f);

        private sealed class Entry
        {
            public GameObject Root;
            public Image Icon;
            public LocText Name;
            public GameObject Bar;
            public RectTransform Fill;
            public Image FillImage;
            public LocText Text;
            public LayoutElement TextSize;
            public string LastName;
            public string LastText;
        }

        private GameObject root;
        private LocText header;
        private LocText more;
        private string lastHeader;
        private string lastMore;
        private readonly List<Entry> entries = new List<Entry>();
        private bool failed;
        /// <summary>How far down the achievement toast reaches (canvas units, 0: none): the list moves under it.</summary>
        private float cover;

        public bool Visible => root != null && root.activeSelf;

        public void Hide()
        {
            if (root != null)
            {
                root.SetActive(false);
            }
        }

        /// <summary>Shows these achievements, or hides the list when there are none.</summary>
        public void Show(List<AchievementInfo> items, string platformBlock)
        {
            if (items.Count == 0)
            {
                Hide();
                return;
            }
            if (!EnsureBuilt())
            {
                return;
            }
            // Active before the lines are set: a label under an inactive parent measures as empty.
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }
            SetText(header, ref lastHeader, platformBlock != null ? T.HudHeaderBlocked : T.HudHeader);
            int shown = Mathf.Min(items.Count, MaxEntries);
            for (int i = 0; i < shown; i++)
            {
                if (i == entries.Count)
                {
                    entries.Add(BuildEntry(root.transform));
                }
                Entry entry = entries[i];
                entry.Root.SetActive(true);
                // Keep entries in pin order, under the header and above the "more" line.
                if (entry.Root.transform.GetSiblingIndex() != i + 1)
                {
                    entry.Root.transform.SetSiblingIndex(i + 1);
                }
                Fill(entry, items[i]);
            }
            for (int i = shown; i < entries.Count; i++)
            {
                entries[i].Root.SetActive(false);
            }
            int hidden = items.Count - shown;
            more.gameObject.SetActive(hidden > 0);
            if (hidden > 0)
            {
                SetText(more, ref lastMore, string.Format(T.HudMoreFormat, hidden));
                more.transform.SetAsLastSibling();
            }
            Position((RectTransform)root.transform);
        }

        /// <summary>The toast reaches this far down (canvas units; 0 when gone): the list rests under it meanwhile.</summary>
        public void SetCover(float bottom)
        {
            if (Mathf.Approximately(cover, bottom))
            {
                return;
            }
            cover = bottom;
            if (root != null)
            {
                Position((RectTransform)root.transform);
            }
        }

        private void Position(RectTransform rect)
        {
            float top = TopOffset;
            if (PcHud.PcHud.Serves && PcHudLayer.Shown)
            {
                // As the toast: level with the PC interface's top row, or under it.
                Vector2 canvas = ((RectTransform)rect.parent).rect.size;
                float k = PcLayout.CanvasUnitsPerDesign(canvas);
                float middle = PcLayout.Width / 2f, half = rect.rect.width * k / 2f;
                top = PcLayout.NoticeTop(middle - half, middle + half) / k;
            }
            rect.anchoredPosition = new Vector2(0f, -Mathf.Max(top, cover > 0f ? cover + CoverGap : 0f));
        }

        public void Destroy()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
            root = null;
            entries.Clear();
            lastHeader = null;
            lastMore = null;
        }

        private static void Fill(Entry entry, AchievementInfo info)
        {
            entry.Icon.sprite = info.Icon;
            entry.Icon.color = AchievementTrackerWindow.IconColour(info.State);
            string name = "<b>" + info.Achievement.Name + "</b>";
            ProgressLine line = info.MainLine();
            string text;
            bool bar = false;
            float fraction = 0f;
            switch (info.State)
            {
                case AchievementState.Earned:
                    name += "  <color=" + AchievementTrackerWindow.EarnedHex + ">" + T.StateEarnedHud + "</color>";
                    text = line != null ? OneLine(line.Text) : string.Empty;
                    bar = true;
                    fraction = 1f;
                    break;
                case AchievementState.Failed:
                    name += "  <color=" + AchievementTrackerWindow.FailedHex + ">" + T.StateFailed + "</color>";
                    text = line != null ? OneLine(line.Text) : T.FailedNoReason;
                    break;
                default:
                    text = line != null ? OneLine(line.Text) : string.Empty;
                    if (line != null && line.HasNumbers)
                    {
                        bar = true;
                        fraction = line.Fraction;
                    }
                    ProgressLine deadline = info.DeadlineLine();
                    if (deadline != null && line != deadline)
                    {
                        text += string.Format(T.HudDeadlineFormat, deadline.CyclesLeft);
                    }
                    break;
            }
            if (entry.LastName != name)
            {
                entry.LastName = name;
                entry.Name.SetText(name);
            }
            if (entry.LastText != text)
            {
                entry.LastText = text;
                SetLine(entry, text);
            }
            if (entry.Bar.activeSelf != bar)
            {
                entry.Bar.SetActive(bar);
            }
            if (bar && !Mathf.Approximately(entry.Fill.anchorMax.x, fraction))
            {
                entry.Fill.anchorMax = new Vector2(fraction, 1f);
            }
        }

        /// <summary>The last line of a multi-line progress text: the game puts the count there.</summary>
        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            int newline = text.LastIndexOf('\n');
            return newline >= 0 ? text.Substring(newline + 1) : text;
        }

        private static void SetLine(Entry entry, string text)
        {
            LocText label = entry.Text;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.SetText(text);
            float width = UiText.Width(label);
            bool wrap = width > MaxTextWidth;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            entry.TextSize.preferredWidth = wrap ? MaxTextWidth : width;
            entry.TextSize.preferredHeight = wrap ? UiText.WrappedHeight(label, MaxTextWidth) : -1f;
        }

        private static void SetText(LocText label, ref string last, string text)
        {
            if (last != text)
            {
                last = text;
                label.SetText(text);
            }
        }

        // ---- Building -------------------------------------------------------------------------------

        private bool EnsureBuilt()
        {
            if (root != null)
            {
                return true;
            }
            if (failed)
            {
                return false;
            }
            GameScreenManager screens = GameScreenManager.Instance;
            if (screens == null || screens.ssOverlayCanvas == null)
            {
                return false;
            }
            entries.Clear();
            lastHeader = null;
            lastMore = null;
            try
            {
                Build(screens.ssOverlayCanvas.transform);
                return true;
            }
            catch (System.Exception e)
            {
                failed = true;
                Log.WarnOnce("AchievementTracker.HudBuild", e);
                if (root != null)
                {
                    Object.Destroy(root);
                    root = null;
                }
                return false;
            }
        }

        private void Build(Transform canvas)
        {
            // Built inactive, so every component is configured before it wakes.
            root = new GameObject("GravitasToolkitAchievementHud", typeof(RectTransform));
            root.SetActive(false);
            root.layer = canvas.gameObject.layer;
            RectTransform rect = (RectTransform)root.transform;
            rect.SetParent(canvas, false);
            // First child: everything the game opens draws over it.
            rect.SetAsFirstSibling();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            Position(rect);

            CanvasGroup group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            Image background = root.AddComponent<Image>();
            background.color = BackgroundColour;
            background.raycastTarget = false;
            VerticalLayoutGroup layout = root.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 4, 6);
            layout.spacing = 3f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = root.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            header = Text(root.transform, "Header", HeaderFontSize);
            header.color = HeaderColour;
            more = Text(root.transform, "More", LineFontSize);
            more.color = HeaderColour;
            more.gameObject.SetActive(false);
        }

        private static Entry BuildEntry(Transform parent)
        {
            Entry entry = new Entry();
            entry.Root = Child(parent, "Entry");
            HorizontalLayoutGroup row = entry.Root.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 6f;
            row.childAlignment = TextAnchor.UpperLeft;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;

            GameObject icon = Child(entry.Root.transform, "Icon");
            Fixed(icon, IconSize, IconSize);
            entry.Icon = icon.AddComponent<Image>();
            entry.Icon.preserveAspect = true;
            entry.Icon.raycastTarget = false;

            GameObject column = Child(entry.Root.transform, "Column");
            VerticalLayoutGroup columnLayout = column.AddComponent<VerticalLayoutGroup>();
            columnLayout.spacing = 1f;
            columnLayout.childAlignment = TextAnchor.UpperLeft;
            columnLayout.childControlWidth = true;
            columnLayout.childControlHeight = true;
            columnLayout.childForceExpandWidth = false;
            columnLayout.childForceExpandHeight = false;
            entry.Name = Text(column.transform, "Name", NameFontSize);

            GameObject progress = Child(column.transform, "Progress");
            HorizontalLayoutGroup progressLayout = progress.AddComponent<HorizontalLayoutGroup>();
            progressLayout.spacing = 6f;
            progressLayout.childAlignment = TextAnchor.MiddleLeft;
            progressLayout.childControlWidth = true;
            progressLayout.childControlHeight = true;
            progressLayout.childForceExpandWidth = false;
            progressLayout.childForceExpandHeight = false;

            entry.Bar = Child(progress.transform, "Bar");
            Fixed(entry.Bar, BarWidth, BarHeight);
            Image back = entry.Bar.AddComponent<Image>();
            back.color = AchievementTrackerWindow.BarBackColour;
            back.raycastTarget = false;
            GameObject fill = Child(entry.Bar.transform, "Fill");
            entry.Fill = (RectTransform)fill.transform;
            entry.Fill.anchorMin = Vector2.zero;
            entry.Fill.anchorMax = new Vector2(0f, 1f);
            entry.Fill.offsetMin = Vector2.zero;
            entry.Fill.offsetMax = Vector2.zero;
            entry.FillImage = fill.AddComponent<Image>();
            entry.FillImage.color = AchievementTrackerWindow.BarColour;
            entry.FillImage.raycastTarget = false;

            entry.Text = Text(progress.transform, "Text", LineFontSize);
            entry.TextSize = entry.Text.gameObject.AddComponent<LayoutElement>();
            entry.TextSize.layoutPriority = 2;
            return entry;
        }

        private static GameObject Child(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Fixed(GameObject go, float width, float height)
        {
            LayoutElement element = go.AddComponent<LayoutElement>();
            element.minWidth = width;
            element.preferredWidth = width;
            element.minHeight = height;
            element.preferredHeight = height;
        }

        private static LocText Text(Transform parent, string name, int size)
        {
            GameObject go = Child(parent, name);
            LocText text = PUIElements.AddLocText(go, PUITuning.Fonts.UILightStyle);
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.richText = true;
            text.raycastTarget = false;
            text.SetText(" ");
            return text;
        }
    }
}
