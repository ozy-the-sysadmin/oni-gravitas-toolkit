using System;
using System.Collections.Generic;
using System.Text;
using PeterHan.PLib.Core;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using STRINGS;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.AchievementTrackerText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The achievement list: one row per achievement of this game, with its icon, name, state, each
    /// requirement's progress as the colony summary words it (with a bar where it has numbers), and a Pin box.
    /// In progress first (pinned ones on top, then the closest), then earned, then no longer possible, then
    /// the ones this colony cannot have. Rows are built once when the window opens and updated in place from
    /// the feature's once-a-second refresh; the order is redone only when a state, a pin or a filter changes,
    /// so rows do not jump while being read. The game keeps running while it is open.
    /// </summary>
    internal sealed class AchievementTrackerWindow
    {
        private static readonly Vector2 DialogSize = new Vector2(700f, 620f);
        private static readonly Vector2 DialogMaxSize = new Vector2(700f, 760f);
        private static readonly Vector2 IconSize = new Vector2(36f, 36f);
        private static readonly Vector2 StatusSize = new Vector2(14f, 14f);
        private const float BarWidth = 90f;
        private const float BarHeight = 8f;
        private const int WrapChars = 70;
        /// <summary>A running deadline at or under this many cycles is shown in the warning colour.</summary>
        private const int DeadlineWarnCycles = 10;

        // The colony summary's achievement colours (AchievementWidget): gold when earned, grey otherwise.
        internal static readonly Color EarnedColour = new Color(1f, 0.63529414f, 0.28627452f);
        internal static readonly Color NotEarnedColour = new Color(0.6901961f, 0.6901961f, 0.6901961f);
        internal static readonly Color BarColour = EarnedColour;
        internal static readonly Color BarBackColour = new Color(0f, 0f, 0f, 0.4f);
        internal static readonly string EarnedHex = "#" + ColorUtility.ToHtmlStringRGB(EarnedColour);
        internal static readonly string FailedHex = "#" + ColorUtility.ToHtmlStringRGB(global::Constants.NEGATIVE_COLOR);
        private static readonly string WarningHex = "#" + ColorUtility.ToHtmlStringRGB(global::Constants.WARNING_COLOR);
        private static readonly string GreyHex = "#" + ColorUtility.ToHtmlStringRGB(NotEarnedColour);
        private static readonly Color RowBackColour = new Color(0f, 0f, 0f, 0.18f);

        // Filters: kept for the session, a viewing convenience.
        private static bool hideEarned;
        private static bool pinnedOnly;
        private static bool showUnavailable;

        private static TextStyleSetting titleStyle;
        private static TextStyleSetting lineStyle;

        private sealed class LineUi
        {
            public GameObject Root;
            public Image Status;
            public Image BarBack;
            public RectTransform BarFill;
            public Image BarFillImage;
            public LocText Text;
            public string LastText;
        }

        private sealed class Row
        {
            public AchievementInfo Info;
            public GameObject Root;
            public Image Icon;
            public LocText Title;
            public GameObject LinesRoot;
            public GameObject Pin;
            public readonly List<LineUi> Lines = new List<LineUi>();
            public string LastTitle;
            public int ShownVersion = -1;
            public AchievementState ShownState;
            public bool ShownPinned;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<Row> sortScratch = new List<Row>();
        private readonly System.Action onClosed;
        private readonly System.Action onPinsChanged;
        private KScreen screen;
        private GameObject content;
        private LocText summary;
        private string lastSummary;
        private bool orderDirty = true;

        private AchievementTrackerWindow(System.Action onClosed, System.Action onPinsChanged)
        {
            this.onClosed = onClosed;
            this.onPinsChanged = onPinsChanged;
        }

        public bool IsOpen => screen != null;

        internal static Color IconColour(AchievementState state)
        {
            switch (state)
            {
                case AchievementState.Earned:
                    return EarnedColour;
                case AchievementState.InProgress:
                    return NotEarnedColour;
                default:
                    // The colony summary's failed look: grey at half strength.
                    return new Color(NotEarnedColour.r, NotEarnedColour.g, NotEarnedColour.b, 0.5f);
            }
        }

        /// <summary>Builds and shows the window, or returns null when it cannot be built.</summary>
        public static AchievementTrackerWindow Open(System.Action onClosed, System.Action onPinsChanged)
        {
            AchievementTrackerWindow window = new AchievementTrackerWindow(onClosed, onPinsChanged);
            try
            {
                window.Build();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.WindowBuild", e);
                window.Close();
                return null;
            }
            return window.IsOpen ? window : null;
        }

        public void Close()
        {
            KScreen open = screen;
            screen = null;
            if (open != null)
            {
                // Runs DialogClosed, which reports to the feature.
                open.Deactivate();
            }
        }

        /// <summary>Called by the feature's refresh: brings every row up to date.</summary>
        public void Refresh()
        {
            if (screen == null)
            {
                return;
            }
            if (content == null)
            {
                // The dialog went with its scene.
                Closed(PDialog.DIALOG_KEY_CLOSE);
                return;
            }
            UpdateRows();
        }

        /// <summary>Pins changed elsewhere (an earned pin dropped off).</summary>
        public void OnPinsChanged()
        {
            orderDirty = true;
        }

        // ---- Building ---------------------------------------------------------------------------------

        private void Build()
        {
            if (titleStyle == null)
            {
                titleStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 16);
                lineStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 14);
            }
            PDialog dialog = new PDialog("GravitasToolkitAchievementTracker")
            {
                Title = T.WindowTitle,
                Size = DialogSize,
                MaxSize = DialogMaxSize,
                // The game's management screens use 100; the dialog gets keys (Escape) before the HUD.
                SortKey = 100f,
                DialogBackColor = PUITuning.Colors.OptionsBackground,
                RoundToNearestEven = true,
                DialogClosed = Closed,
            };
            dialog.Body.Spacing = 6;
            dialog.Body.Alignment = TextAnchor.UpperLeft;
            string block = AchievementProgress.PlatformBlockReason();
            if (block != null)
            {
                dialog.Body.AddChild(Label("Platform", Wrap(string.Format(T.PlatformBlockedFormat, block)), null, WarningHex));
            }
            PPanel filters = new PPanel("Filters") { Direction = PanelDirection.Horizontal, Spacing = 16, Alignment = TextAnchor.MiddleLeft };
            filters.AddChild(Filter("HideEarned", T.FilterHideEarned, T.FilterHideEarnedTooltip, () => hideEarned, value => hideEarned = value));
            filters.AddChild(Filter("PinnedOnly", T.FilterPinnedOnly, T.FilterPinnedOnlyTooltip, () => pinnedOnly, value => pinnedOnly = value));
            filters.AddChild(Filter("ShowUnavailable", T.FilterShowUnavailable, T.FilterShowUnavailableTooltip, () => showUnavailable, value => showUnavailable = value));
            dialog.Body.AddChild(filters);
            dialog.Body.AddChild(new PLabel("Summary")
            {
                Text = " ",
                DynamicSize = true,
                TextAlignment = TextAnchor.MiddleLeft,
                TextStyle = PUITuning.Fonts.UILightStyle,
            }.AddOnRealize(go => summary = go.GetComponentInChildren<LocText>()));
            PPanel list = new PPanel("Achievements")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                FlexSize = Vector2.right,
                Margin = new RectOffset(2, 10, 2, 2),
            }.AddOnRealize(BuildRows);
            dialog.Body.AddChild(new PScrollPane("Scroll")
            {
                ScrollHorizontal = false,
                ScrollVertical = true,
                Child = list,
                FlexSize = Vector2.one,
                TrackSize = 8,
                AlwaysShowHorizontal = false,
                AlwaysShowVertical = false,
            });
            GameObject go = dialog.Build();
            if (go.TryGetComponent(out KScreen built))
            {
                screen = built;
                // The wheel scrolls the list, not the camera behind it.
                built.ConsumeMouseScroll = true;
                built.Activate();
            }
        }

        private void BuildRows(GameObject list)
        {
            content = list;
            AchievementProgress.BeginPass();
            foreach (AchievementInfo info in AchievementProgress.All())
            {
                AchievementProgress.Update(info);
                Row row = new Row { Info = info };
                RowSpec(row).Build().SetParent(list);
                rows.Add(row);
            }
            // Filled now, so the dialog measures real text.
            UpdateRows();
        }

        private PPanel RowSpec(Row row)
        {
            AchievementInfo info = row.Info;
            string tooltip = Tooltip(info);
            PPanel panel = new PPanel("Row")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 8,
                Margin = new RectOffset(6, 6, 4, 4),
                BackColor = RowBackColour,
                FlexSize = Vector2.right,
            };
            Sprite icon = info.Icon != null ? info.Icon : PUITuning.Images.Checked;
            panel.AddChild(new PLabel("Icon") { Sprite = icon, SpriteSize = IconSize, ToolTip = tooltip }
                .AddOnRealize(go => row.Icon = go.GetComponentInChildren<Image>()));
            PPanel column = new PPanel("Info") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 2, FlexSize = Vector2.right };
            column.AddChild(new PLabel("Title")
            {
                Text = " ",
                DynamicSize = true,
                TextAlignment = TextAnchor.MiddleLeft,
                TextStyle = titleStyle,
                ToolTip = tooltip,
            }.AddOnRealize(go => row.Title = LeftAligned(go)));
            column.AddChild(new PPanel("Lines") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 1 }
                .AddOnRealize(go => row.LinesRoot = go));
            panel.AddChild(column);
            panel.AddChild(new PCheckBox("Pin")
            {
                Text = T.Pin,
                ToolTip = T.PinTooltip,
                TextStyle = PUITuning.Fonts.UILightStyle,
                InitialState = IsPinned(info.Id) ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED,
                OnChecked = (source, state) => PinClicked(row, source, state),
            }.AddOnRealize(go => row.Pin = go));
            panel.AddOnRealize(go => row.Root = go);
            return panel;
        }

        private static string Tooltip(AchievementInfo info)
        {
            string tooltip = info.Achievement.description ?? string.Empty;
            if (DlcManager.IsDlcId(info.Achievement.dlcIdFrom))
            {
                tooltip += "\n" + string.Format(COLONY_ACHIEVEMENTS.DLC_ACHIEVEMENT, DlcManager.GetDlcTitle(info.Achievement.dlcIdFrom));
            }
            return tooltip;
        }

        private PCheckBox Filter(string name, string text, string tooltip, Func<bool> get, Action<bool> set)
        {
            return new PCheckBox(name)
            {
                Text = text,
                ToolTip = tooltip,
                TextStyle = PUITuning.Fonts.UILightStyle,
                InitialState = get() ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED,
                OnChecked = (source, state) =>
                {
                    bool now = state != PCheckBox.STATE_CHECKED;
                    set(now);
                    PCheckBox.SetCheckState(source, now ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED);
                    orderDirty = true;
                    UpdateRows();
                },
            };
        }

        private static PLabel Label(string name, string text, string tooltip, string colourHex)
        {
            return new PLabel(name)
            {
                Text = colourHex != null ? "<color=" + colourHex + ">" + text + "</color>" : text,
                ToolTip = tooltip,
                TextStyle = PUITuning.Fonts.UILightStyle,
                TextAlignment = TextAnchor.MiddleLeft,
            }.AddOnRealize(go => LeftAligned(go));
        }

        /// <summary>Every line of a label flush left, not centred under the first (PLib centres label text).</summary>
        private static LocText LeftAligned(GameObject label)
        {
            LocText locText = label.GetComponentInChildren<LocText>();
            if (locText != null)
            {
                locText.alignment = TMPro.TextAlignmentOptions.TopLeft;
            }
            return locText;
        }

        private LineUi BuildLine(GameObject parent)
        {
            LineUi ui = new LineUi();
            Sprite sprite = AchievementProgress.SuccessSprite != null ? AchievementProgress.SuccessSprite : PUITuning.Images.Checked;
            ui.Root = new PPanel("Line") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 6 }
                .AddChild(new PLabel("Status") { Sprite = sprite, SpriteSize = StatusSize }
                    .AddOnRealize(go => ui.Status = go.GetComponentInChildren<Image>()))
                .AddChild(new PLabel("Text") { Text = " ", DynamicSize = true, TextAlignment = TextAnchor.MiddleLeft, TextStyle = lineStyle }
                    .AddOnRealize(go => ui.Text = LeftAligned(go)))
                .Build();
            // The bar sits between the tick and the text, so texts line up whether or not a line has numbers.
            GameObject bar = new GameObject("Bar", typeof(RectTransform));
            bar.layer = ui.Root.layer;
            bar.transform.SetParent(ui.Root.transform, false);
            bar.transform.SetSiblingIndex(1);
            LayoutElement size = bar.AddComponent<LayoutElement>();
            size.minWidth = BarWidth;
            size.preferredWidth = BarWidth;
            size.minHeight = BarHeight;
            size.preferredHeight = BarHeight;
            ui.BarBack = bar.AddComponent<Image>();
            ui.BarBack.raycastTarget = false;
            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.layer = bar.layer;
            fill.transform.SetParent(bar.transform, false);
            ui.BarFill = (RectTransform)fill.transform;
            ui.BarFill.anchorMin = Vector2.zero;
            ui.BarFill.anchorMax = new Vector2(0f, 1f);
            ui.BarFill.offsetMin = Vector2.zero;
            ui.BarFill.offsetMax = Vector2.zero;
            ui.BarFillImage = fill.AddComponent<Image>();
            ui.BarFillImage.raycastTarget = false;
            ui.Root.SetParent(parent);
            return ui;
        }

        // ---- Updating ---------------------------------------------------------------------------------

        private static bool IsPinned(string id)
        {
            AchievementTrackerData data = AchievementTrackerData.Instance;
            return data != null && data.IsPinned(id);
        }

        private void PinClicked(Row row, GameObject source, int state)
        {
            try
            {
                AchievementTrackerData data = AchievementTrackerData.Instance;
                if (data == null)
                {
                    return;
                }
                bool pin = state != PCheckBox.STATE_CHECKED;
                data.SetPinned(row.Info.Id, pin);
                PCheckBox.SetCheckState(source, pin ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED);
                orderDirty = true;
                onPinsChanged?.Invoke();
                UpdateRows();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Pin", e);
            }
        }

        private void UpdateRows()
        {
            AchievementProgress.BeginPass();
            int earned = 0;
            int inProgress = 0;
            int failed = 0;
            int total = 0;
            bool layoutChanged = false;
            foreach (Row row in rows)
            {
                if (row.Root == null)
                {
                    continue;
                }
                AchievementInfo info = row.Info;
                AchievementProgress.Update(info);
                bool pinned = IsPinned(info.Id);
                if (info.State != row.ShownState || pinned != row.ShownPinned)
                {
                    orderDirty = true;
                }
                if (row.ShownVersion != info.Version || pinned != row.ShownPinned)
                {
                    layoutChanged |= UpdateRow(row, pinned);
                }
                switch (info.State)
                {
                    case AchievementState.Earned:
                        earned++;
                        total++;
                        break;
                    case AchievementState.InProgress:
                        inProgress++;
                        total++;
                        break;
                    case AchievementState.Failed:
                        failed++;
                        total++;
                        break;
                }
            }
            if (summary != null)
            {
                string text = string.Format(T.SummaryFormat, earned, total, inProgress, failed);
                if (text != lastSummary)
                {
                    lastSummary = text;
                    summary.SetText(text);
                }
            }
            if (orderDirty)
            {
                orderDirty = false;
                ApplyOrder();
                layoutChanged = true;
            }
            if (layoutChanged && content != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)content.transform);
            }
        }

        /// <summary>Redraws one row; true when lines were added or hidden.</summary>
        private bool UpdateRow(Row row, bool pinned)
        {
            AchievementInfo info = row.Info;
            row.ShownVersion = info.Version;
            row.ShownState = info.State;
            row.ShownPinned = pinned;
            bool layoutChanged = false;

            if (row.Icon != null)
            {
                row.Icon.color = IconColour(info.State);
            }
            string title = "<b>" + info.Achievement.Name + "</b>   " + StateText(info);
            if (row.Title != null && title != row.LastTitle)
            {
                row.LastTitle = title;
                row.Title.SetText(title);
            }

            int count = info.State == AchievementState.Unavailable ? 0 : info.LineCount;
            for (int i = 0; i < count; i++)
            {
                if (i == row.Lines.Count)
                {
                    if (row.LinesRoot == null)
                    {
                        break;
                    }
                    row.Lines.Add(BuildLine(row.LinesRoot));
                    layoutChanged = true;
                }
                LineUi ui = row.Lines[i];
                if (!ui.Root.activeSelf)
                {
                    ui.Root.SetActive(true);
                    layoutChanged = true;
                }
                FillLine(ui, info.Line(i), info.State);
            }
            for (int i = count; i < row.Lines.Count; i++)
            {
                if (row.Lines[i].Root.activeSelf)
                {
                    row.Lines[i].Root.SetActive(false);
                    layoutChanged = true;
                }
            }

            if (row.Pin != null)
            {
                // Pinning an earned or lost achievement has no use; a pinned one can always be unpinned.
                bool canPin = pinned || info.State == AchievementState.InProgress;
                if (row.Pin.activeSelf != canPin)
                {
                    row.Pin.SetActive(canPin);
                    layoutChanged = true;
                }
                PCheckBox.SetCheckState(row.Pin, pinned ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED);
            }
            return layoutChanged;
        }

        private static string StateText(AchievementInfo info)
        {
            string prefix = info.Achievement.isVictoryCondition ? string.Format(T.ImperativePrefixFormat, T.Imperative) : string.Empty;
            switch (info.State)
            {
                case AchievementState.Earned:
                    return "<color=" + EarnedHex + ">" + prefix + T.StateEarned + "</color>";
                case AchievementState.Failed:
                    return "<color=" + FailedHex + ">" + prefix + T.StateFailed + "</color>";
                case AchievementState.Unavailable:
                    return "<color=" + GreyHex + ">" + prefix + string.Format(T.StateUnavailableReasonFormat, info.UnavailableReason) + "</color>";
                default:
                    return prefix + string.Format(T.StateInProgressFormat, Mathf.FloorToInt(info.Fraction * 100f));
            }
        }

        private static void FillLine(LineUi ui, ProgressLine line, AchievementState state)
        {
            if (ui.Status != null)
            {
                switch (line.Status)
                {
                    // Pure green and red, as the game's own AchievementWidget tints these two icons.
                    case ProgressLine.StatusDone:
                        ui.Status.enabled = true;
                        ui.Status.sprite = AchievementProgress.SuccessSprite;
                        ui.Status.color = Color.green;
                        break;
                    case ProgressLine.StatusFailed:
                        ui.Status.enabled = true;
                        ui.Status.sprite = AchievementProgress.FailureSprite;
                        ui.Status.color = Color.red;
                        break;
                    default:
                        ui.Status.enabled = false;
                        break;
                }
            }
            bool bar = line.HasNumbers;
            ui.BarBack.color = bar ? BarBackColour : Color.clear;
            ui.BarFill.gameObject.SetActive(bar);
            if (bar)
            {
                ui.BarFill.anchorMax = new Vector2(line.Fraction, 1f);
                ui.BarFillImage.color = line.Status == ProgressLine.StatusFailed || state == AchievementState.Failed
                    ? global::Constants.NEGATIVE_COLOR
                    : BarColour;
            }
            string text = Wrap(line.Text);
            if (line.Detail)
            {
                text = "  " + text;
            }
            if (line.Deadline && line.Status != ProgressLine.StatusFailed && state == AchievementState.InProgress && line.CyclesLeft <= DeadlineWarnCycles)
            {
                text = "<color=" + WarningHex + ">" + text + "</color>";
            }
            if (ui.Text != null && text != ui.LastText)
            {
                ui.LastText = text;
                ui.Text.SetText(text);
            }
        }

        private void ApplyOrder()
        {
            sortScratch.Clear();
            foreach (Row row in rows)
            {
                if (row.Root != null)
                {
                    sortScratch.Add(row);
                }
            }
            sortScratch.Sort(Compare);
            for (int i = 0; i < sortScratch.Count; i++)
            {
                Row row = sortScratch[i];
                row.Root.transform.SetSiblingIndex(i);
                bool visible = IsVisible(row);
                if (row.Root.activeSelf != visible)
                {
                    row.Root.SetActive(visible);
                }
            }
            sortScratch.Clear();
        }

        private static bool IsVisible(Row row)
        {
            AchievementInfo info = row.Info;
            if (pinnedOnly && !row.ShownPinned)
            {
                return false;
            }
            if (hideEarned && info.State == AchievementState.Earned)
            {
                return false;
            }
            return showUnavailable || info.State != AchievementState.Unavailable;
        }

        private static int Rank(Row row)
        {
            switch (row.Info.State)
            {
                case AchievementState.InProgress:
                    return row.ShownPinned ? 0 : 1;
                case AchievementState.Earned:
                    return 2;
                case AchievementState.Failed:
                    return 3;
                default:
                    return 4;
            }
        }

        private static int Compare(Row a, Row b)
        {
            int rank = Rank(a).CompareTo(Rank(b));
            if (rank != 0)
            {
                return rank;
            }
            if (a.Info.State == AchievementState.InProgress)
            {
                // Closest first.
                int closer = b.Info.Fraction.CompareTo(a.Info.Fraction);
                if (closer != 0)
                {
                    return closer;
                }
            }
            // Victory conditions first, as in the colony summary; then the game's order.
            int victory = b.Info.Achievement.isVictoryCondition.CompareTo(a.Info.Achievement.isVictoryCondition);
            return victory != 0 ? victory : a.Info.DbIndex.CompareTo(b.Info.DbIndex);
        }

        private void Closed(string key)
        {
            screen = null;
            content = null;
            summary = null;
            rows.Clear();
            try
            {
                onClosed?.Invoke();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.WindowClosed", e);
            }
        }

        /// <summary>
        /// PLib labels do not wrap and the window has a fixed width: long texts get line breaks at word
        /// boundaries. Texts with markup are left alone.
        /// </summary>
        private static string Wrap(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return " ";
            }
            if (text.IndexOf('<') >= 0)
            {
                return text;
            }
            bool tooLong = false;
            int lineStart = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i == text.Length || text[i] == '\n')
                {
                    tooLong |= i - lineStart > WrapChars;
                    lineStart = i + 1;
                }
            }
            if (!tooLong)
            {
                return text;
            }
            StringBuilder result = new StringBuilder(text.Length + 8);
            foreach (string paragraph in text.Split('\n'))
            {
                if (result.Length > 0)
                {
                    result.Append('\n');
                }
                int start = result.Length;
                foreach (string word in paragraph.Split(' '))
                {
                    if (result.Length > start && result.Length - start + 1 + word.Length > WrapChars)
                    {
                        result.Append('\n');
                        start = result.Length;
                    }
                    else if (result.Length > start)
                    {
                        result.Append(' ');
                    }
                    result.Append(word);
                }
            }
            return result.ToString();
        }
    }
}
