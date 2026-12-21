using System;
using System.Collections.Generic;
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
    /// The achievement list: tabs (in progress, earned, lost, all, and not available when there are any) over one
    /// row per achievement with its icon, name, percentage and pin, then each requirement as the colony summary
    /// words it with a tick, a ring or a cross and, where it has numbers, a bar in a right-hand column. Runs of
    /// short lines without numbers (critters to tame, mutants to analyse) are laid out in columns. Earned and lost
    /// rows are one line until clicked open. Rows are built once when the window opens and updated in place from
    /// the feature's once-a-second refresh; a row's lines are rebuilt only when their shape changes, and the order
    /// only when a state, a pin or the tab changes, so rows do not jump while being read. The window can be
    /// dragged by its title and reopens where it was left until the colony is left. The game keeps running.
    /// </summary>
    internal sealed class AchievementTrackerWindow
    {
        private static readonly Vector2 DialogSize = new Vector2(700f, 640f);
        private static readonly Vector2 DialogMaxSize = new Vector2(700f, 760f);
        private const float IconSize = 32f;
        private const float MarkSize = 14f;
        private const float CellSize = 22f;
        private const float ValueWidth = 44f;
        private const float AccentWidth = 3f;
        private const float ScreenMargin = 40f;
        /// <summary>Requirement text column: the row's width less icon, mark, bar and the pin column.</summary>
        private const float TextWidth = 420f;
        private const float BarWidth = 110f;
        private const float BarHeight = 6f;
        private const float BarGap = 10f;
        private const float DetailIndent = 20f;
        /// <summary>Width the columns of a laid-out list share (mark column to bar column's end).</summary>
        private const float GridWidth = MarkSize + 6f + TextWidth + BarGap + BarWidth;
        /// <summary>At least this many short lines in a row are laid out in columns.</summary>
        private const int GridMinLines = 4;
        /// <summary>A running deadline at or under this many cycles is shown in the warning colour.</summary>
        private const int DeadlineWarnCycles = 10;

        // The colony summary's achievement colours (AchievementWidget): gold when earned, grey otherwise.
        internal static readonly Color EarnedColour = new Color(1f, 0.63529414f, 0.28627452f);
        internal static readonly Color NotEarnedColour = new Color(0.6901961f, 0.6901961f, 0.6901961f);
        internal static readonly Color BarColour = EarnedColour;
        internal static readonly Color BarBackColour = new Color(0f, 0f, 0f, 0.4f);
        internal static readonly string EarnedHex = "#" + ColorUtility.ToHtmlStringRGB(EarnedColour);
        internal static readonly string FailedHex = "#" + ColorUtility.ToHtmlStringRGB(global::Constants.NEGATIVE_COLOR);
        private static readonly Color RowBackColour = new Color(1f, 1f, 1f, 0.04f);
        private static readonly Color PillColour = new Color(0.29f, 0.196f, 0.25f);
        private static readonly Color PillTextColour = new Color(0.906f, 0.765f, 0.835f);

        private enum Tab
        {
            InProgress,
            Earned,
            Lost,
            All,
            Unavailable,
        }

        // Kept for the session: a viewing convenience.
        private static Tab tab = Tab.InProgress;
        private static readonly HashSet<string> expanded = new HashSet<string>();
        /// <summary>An achievement the next refresh scrolls to (opened from the toast).</summary>
        private static string reveal;
        private static Vector2? lastPosition;

        private static TextStyleSetting nameStyle;
        private static TextStyleSetting lineStyle;
        private static TextStyleSetting valueStyle;
        private static TextStyleSetting pillStyle;

        private sealed class LineUi
        {
            public int Index;
            public bool Short;
            public Image Mark;
            public LocText Text;
            public LayoutElement TextSize;
            public float TextWidth;
            public Image BarBack;
            public RectTransform BarFill;
            public Image BarFillImage;
            public string LastRaw;
            public int LastStatus = -1;
            public Color LastColour;
        }

        private sealed class Row
        {
            public AchievementInfo Info;
            public GameObject Root;
            public Image Back;
            public GameObject Accent;
            public Image Icon;
            public LocText Name;
            public GameObject Pill;
            public LocText Value;
            public GameObject LinesRoot;
            public UiInline Pin;
            public UiInline Chevron;
            public bool Hovered;
            public readonly List<LineUi> Lines = new List<LineUi>();
            public string LastValue;
            public int ShownVersion = -1;
            public AchievementState ShownState;
            public bool ShownPinned;
            public bool ShownExpanded;
            public Tab ShownTab;
            public long ShownShape = -1;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<Row> sortScratch = new List<Row>();
        private readonly List<int> visibleScratch = new List<int>();
        private readonly System.Action onClosed;
        private readonly System.Action onPinsChanged;
        private KScreen screen;
        private RectTransform dialogRect;
        private GameObject content;
        private GameObject tabsHost;
        private UiSegments segments;
        private readonly List<Tab> segmentTabs = new List<Tab>();
        private string lastCounts;
        private GameObject empty;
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

        // Glyph outlines in the painter's 16-unit box, y down.
        private static readonly float[] TrophyCup = { 4f, 2f, 12f, 2f, 11.6f, 6.4f, 10.2f, 8.4f, 8f, 9.2f, 5.8f, 8.4f, 4.4f, 6.4f };
        private static readonly float[] PinHead = { 5.5f, 1.5f, 10.5f, 1.5f, 10f, 6.8f, 6f, 6.8f };
        private static readonly float[] PinCollar = { 6f, 6.8f, 10f, 6.8f, 12.2f, 9f, 3.8f, 9f };

        /// <summary>A trophy, drawn: the game has no sprite for one.</summary>
        internal static Sprite TrophyGlyph => UiGlyphs.Make("AchievementTrophy", p =>
        {
            p.Fill(TrophyCup);
            p.Arc(4.2f, 4.6f, 1.9f, 90f, 270f, 1.3f);
            p.Arc(11.8f, 4.6f, 1.9f, -90f, 90f, 1.3f);
            p.Box(7.2f, 9f, 8.8f, 12.2f);
            p.Box(5f, 12f, 11f, 13.3f);
            p.Box(4.3f, 13.2f, 11.7f, 14.8f);
        });

        internal static Sprite PinGlyph => UiGlyphs.Make("AchievementPin", p =>
        {
            p.Fill(PinHead);
            p.Fill(PinCollar);
            p.Box(7.4f, 9f, 8.6f, 14.8f);
        });

        /// <summary>An open requirement: a small ring (the game has a tick and a cross, nothing for "not yet").</summary>
        private static Sprite RingGlyph => UiGlyphs.Make("AchievementRing", p => p.Ring(8f, 8f, 4.2f, 1.8f));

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

        /// <summary>A new colony: the window opens centred again and earned rows closed.</summary>
        public static void ForgetColony()
        {
            lastPosition = null;
            expanded.Clear();
            reveal = null;
        }

        /// <summary>The next window opens on this achievement: its tab (Earned or Lost), its row opened and scrolled to.</summary>
        public static void FocusNext(string id, bool lost)
        {
            tab = lost ? Tab.Lost : Tab.Earned;
            expanded.Add(id);
            reveal = id;
        }

        public void Close()
        {
            KScreen open = screen;
            if (open != null)
            {
                RememberPosition();
                screen = null;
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
            if (reveal != null)
            {
                Reveal(reveal);
                reveal = null;
            }
        }

        /// <summary>Scrolls the list so the achievement's row is at the top of the view.</summary>
        private void Reveal(string id)
        {
            RectTransform list = (RectTransform)content.transform;
            ScrollRect scroll = list.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null)
            {
                return;
            }
            foreach (Row row in rows)
            {
                if (row.Root == null || row.Info.Id != id || !row.Root.activeInHierarchy)
                {
                    continue;
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                RectTransform target = (RectTransform)row.Root.transform;
                Vector3[] corners = new Vector3[4];
                target.GetWorldCorners(corners);
                float fromTop = scroll.content.rect.yMax - scroll.content.InverseTransformPoint(corners[1]).y;
                RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
                float room = scroll.content.rect.height - view.rect.height;
                if (room > 0f)
                {
                    scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((fromTop - 4f) / room);
                }
                return;
            }
        }

        /// <summary>Pins changed elsewhere (an earned pin dropped off).</summary>
        public void OnPinsChanged()
        {
            orderDirty = true;
        }

        // ---- Building ---------------------------------------------------------------------------------

        private void Build()
        {
            if (nameStyle == null)
            {
                nameStyle = UiText.Head(16, Color.white);
                lineStyle = UiText.Body(14, Color.white);
                valueStyle = UiText.Body(14, Color.white, true);
                pillStyle = UiText.Body(11, PillTextColour);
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
                Draggable = true,
                DialogClosed = Closed,
            };
            // Never taller than the screen (large UI scale on a small screen): the title bar must stay reachable.
            float room = dialog.Parent != null ? dialog.Parent.rectTransform().rect.height - ScreenMargin : DialogMaxSize.y;
            dialog.Size = new Vector2(DialogSize.x, Mathf.Min(DialogSize.y, room));
            dialog.MaxSize = new Vector2(DialogMaxSize.x, Mathf.Min(DialogMaxSize.y, room));
            dialog.Body.Spacing = 6;
            dialog.Body.Alignment = TextAnchor.UpperLeft;
            string block = AchievementProgress.PlatformBlockReason();
            if (block != null)
            {
                dialog.Body.AddChild(new PPanel("Platform").AddOnRealize(go =>
                {
                    LocText text = TextCell(go.transform, GridWidth + IconSize, out LayoutElement size);
                    text.color = global::Constants.WARNING_COLOR;
                    SetWrapped(text, size, GridWidth + IconSize, string.Format(T.PlatformBlockedFormat, block));
                }));
            }
            dialog.Body.AddChild(new PPanel("Tabs") { FlexSize = Vector2.right }.AddOnRealize(go =>
            {
                tabsHost = go;
                LayoutElement size = go.AddOrGet<LayoutElement>();
                size.minHeight = 26f;
                size.preferredHeight = 26f;
            }));
            PPanel list = new PPanel("Achievements")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                FlexSize = Vector2.right,
                Margin = new RectOffset(2, 10, 2, 2),
            }.AddOnRealize(BuildRows);
            list.AddChild(new PLabel("Empty")
            {
                Text = T.Empty,
                TextStyle = UiText.Body(14, UiPalette.Dim),
                Margin = new RectOffset(0, 0, 24, 0),
            }.AddOnRealize(go => empty = go));
            dialog.Body.AddChild(new PScrollPane("Scroll")
            {
                ScrollHorizontal = false,
                ScrollVertical = true,
                Child = list,
                FlexSize = Vector2.one,
                TrackSize = 8,
                AlwaysShowHorizontal = false,
                AlwaysShowVertical = true,
            });
            GameObject go = dialog.Build();
            dialogRect = go.rectTransform();
            if (go.TryGetComponent(out KScreen built))
            {
                screen = built;
                // The wheel scrolls the list, not the camera behind it.
                built.ConsumeMouseScroll = true;
                built.Activate();
                RestorePosition();
            }
        }

        private void RememberPosition()
        {
            if (dialogRect != null)
            {
                lastPosition = dialogRect.anchoredPosition;
            }
        }

        /// <summary>Back where it was left, kept inside the screen (the UI scale may have changed since).</summary>
        private void RestorePosition()
        {
            if (lastPosition == null || dialogRect == null || !(dialogRect.parent is RectTransform parent))
            {
                return;
            }
            dialogRect.anchoredPosition = lastPosition.Value;
            Vector3[] corners = new Vector3[4];
            dialogRect.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            Rect bounds = parent.rect;
            Vector2 shift = Vector2.zero;
            if (max.x - min.x <= bounds.width)
            {
                shift.x = Mathf.Clamp(0f, bounds.xMin - min.x, bounds.xMax - max.x);
            }
            if (max.y - min.y <= bounds.height)
            {
                shift.y = Mathf.Clamp(0f, bounds.yMin - min.y, bounds.yMax - max.y);
            }
            dialogRect.anchoredPosition += shift;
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
                FinishRow(row);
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
                Spacing = 10,
                Margin = new RectOffset(6, 4, 5, 6),
                BackColor = RowBackColour,
                FlexSize = Vector2.right,
            };
            Sprite icon = info.Icon != null ? info.Icon : PUITuning.Images.Checked;
            panel.AddChild(new PLabel("Icon") { Sprite = icon, SpriteSize = new Vector2(IconSize, IconSize), ToolTip = tooltip }
                .AddOnRealize(go => row.Icon = go.GetComponentInChildren<Image>()));
            PPanel column = new PPanel("Info") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 3, FlexSize = Vector2.right };
            PPanel head = new PPanel("Head") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 8, FlexSize = Vector2.right };
            PPanel title = new PPanel("Title") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 8, FlexSize = Vector2.right };
            title.AddChild(new PLabel("Name")
            {
                Text = info.Achievement.Name,
                TextStyle = nameStyle,
                TextAlignment = TextAnchor.MiddleLeft,
                ToolTip = tooltip,
            }.AddOnRealize(go => row.Name = go.GetComponentInChildren<LocText>()));
            if (info.Achievement.isVictoryCondition)
            {
                title.AddChild(new PLabel("Imperative")
                {
                    Text = T.Imperative,
                    TextStyle = pillStyle,
                    BackColor = PillColour,
                    Margin = new RectOffset(6, 6, 1, 1),
                }.AddOnRealize(go =>
                {
                    row.Pill = go;
                    if (go.TryGetComponent(out Image back))
                    {
                        back.sprite = UiGlyphs.Pill;
                        back.type = Image.Type.Sliced;
                    }
                }));
            }
            head.AddChild(title);
            head.AddChild(new PLabel("Value") { Text = " ", TextStyle = valueStyle, TextAlignment = TextAnchor.MiddleRight, DynamicSize = true }
                .AddOnRealize(go =>
                {
                    row.Value = go.GetComponentInChildren<LocText>();
                    // Percentages of every row end at the same x, before the pin.
                    go.AddOrGet<LayoutElement>().minWidth = ValueWidth;
                }));
            head.AddChild(new PPanel("Control").AddOnRealize(go =>
            {
                LayoutElement size = go.AddOrGet<LayoutElement>();
                size.minWidth = size.preferredWidth = CellSize;
                size.minHeight = size.preferredHeight = CellSize;
                row.Pin = UiInline.Create(go.transform, "Pin", PinGlyph, 0f, 0f, () => PinClicked(row), T.PinTooltip, CellSize, 15f);
                row.Chevron = UiInline.Create(go.transform, "Expand", UiGlyphs.ChevronRight, 0f, 0f, () => ToggleExpanded(row), T.ShowRequirements, CellSize, 13f);
                // Placed by hand inside the cell, not by the panel's layout.
                row.Pin.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                row.Chevron.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }));
            column.AddChild(head);
            column.AddChild(new PPanel("Lines") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 3 }
                .AddOnRealize(go => row.LinesRoot = go));
            panel.AddChild(column);
            panel.AddOnRealize(go => row.Root = go);
            return panel;
        }

        /// <summary>Row hover (shows the pin) and click (opens an earned or lost row).</summary>
        private void FinishRow(Row row)
        {
            if (row.Root == null)
            {
                return;
            }
            row.Root.TryGetComponent(out row.Back);
            // A pinned row is marked by a bar down its left edge.
            GameObject accent = new GameObject("Pinned", typeof(RectTransform));
            accent.layer = row.Root.layer;
            accent.transform.SetParent(row.Root.transform, false);
            accent.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform accentRect = (RectTransform)accent.transform;
            accentRect.anchorMin = Vector2.zero;
            accentRect.anchorMax = new Vector2(0f, 1f);
            accentRect.pivot = new Vector2(0f, 0.5f);
            accentRect.sizeDelta = new Vector2(AccentWidth, 0f);
            accentRect.anchoredPosition = Vector2.zero;
            Image accentImage = accent.AddComponent<Image>();
            accentImage.color = UiPalette.BlueActive;
            accentImage.raycastTarget = false;
            row.Accent = accent;
            accent.SetActive(false);
            UiPointer pointer = row.Root.AddComponent<UiPointer>();
            pointer.Hovered = over =>
            {
                row.Hovered = over;
                if (row.Back != null)
                {
                    row.Back.color = over ? UiPalette.InlineHover : RowBackColour;
                }
                UpdateControl(row);
            };
            pointer.Click = e =>
            {
                if (e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left && CanExpand(row.Info))
                {
                    ToggleExpanded(row);
                }
            };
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

        /// <summary>
        /// A label of fixed width whose text wraps inside it. Its height is set from the text (<see cref="SetWrapped"/>):
        /// a wrapping text's preferred height depends on a width the panels only give it after measuring it.
        /// </summary>
        private static LocText TextCell(Transform parent, float width, out LayoutElement size)
        {
            LocText text = UiKit.Text(parent, "Text", string.Empty, lineStyle, TMPro.TextAlignmentOptions.TopLeft, true);
            // The game's requirement texts carry links and colours.
            text.richText = true;
            size = text.gameObject.AddComponent<LayoutElement>();
            size.layoutPriority = 2;
            size.minWidth = size.preferredWidth = width;
            return text;
        }

        private static void SetWrapped(LocText text, LayoutElement size, float width, string value)
        {
            text.SetText(string.IsNullOrEmpty(value) ? " " : value);
            size.minHeight = size.preferredHeight = UiText.WrappedHeight(text, width);
        }

        // ---- Lines ------------------------------------------------------------------------------------

        private static bool CanExpand(AchievementInfo info)
        {
            return (info.State == AchievementState.Earned || info.State == AchievementState.Failed) && info.LineCount > 0;
        }

        /// <summary>Which of the achievement's lines this row shows now.</summary>
        private void VisibleLines(Row row, List<int> result)
        {
            result.Clear();
            AchievementInfo info = row.Info;
            bool open = row.ShownExpanded;
            switch (info.State)
            {
                case AchievementState.Unavailable:
                    return;
                case AchievementState.Earned:
                    if (!open)
                    {
                        return;
                    }
                    break;
                case AchievementState.Failed:
                    if (!open)
                    {
                        ProgressLine main = info.MainLine();
                        for (int i = 0; i < info.LineCount; i++)
                        {
                            if (info.Line(i) == main)
                            {
                                result.Add(i);
                            }
                        }
                        return;
                    }
                    break;
            }
            for (int i = 0; i < info.LineCount; i++)
            {
                result.Add(i);
            }
        }

        /// <summary>Columns for the run of lines starting at <paramref name="from"/> (0: not a laid-out list), and its length.</summary>
        private static int GridColumns(AchievementInfo info, List<int> visible, int from, out int length)
        {
            ProgressLine first = info.Line(visible[from]);
            length = 0;
            float widest = 0f;
            for (int k = from; k < visible.Count; k++)
            {
                ProgressLine line = info.Line(visible[k]);
                if (line.Detail != first.Detail || line.HasNumbers || line.Deadline || line.Text.IndexOf('\n') >= 0)
                {
                    break;
                }
                widest = Mathf.Max(widest, UiText.Width(UiText.Plain(ShortText(line)), lineStyle));
                length++;
            }
            if (length < GridMinLines)
            {
                return 0;
            }
            float room = GridWidth - (first.Detail ? DetailIndent : 0f);
            for (int columns = 3; columns >= 2; columns--)
            {
                if (MarkSize + 6f + widest + 12f <= room / columns)
                {
                    return columns;
                }
            }
            return 0;
        }

        private static string ShortText(ProgressLine line)
        {
            return string.IsNullOrEmpty(line.Short) ? line.Text : line.Short;
        }

        /// <summary>Rebuilds a row's lines for the lines it shows now.</summary>
        private void BuildLines(Row row, List<int> visible)
        {
            row.Lines.Clear();
            Transform root = row.LinesRoot.transform;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                // Out of the layout now; destroyed at the end of the frame.
                Transform child = root.GetChild(i);
                child.SetParent(null, false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            AchievementInfo info = row.Info;
            int at = 0;
            while (at < visible.Count)
            {
                int columns = GridColumns(info, visible, at, out int length);
                if (columns == 0)
                {
                    BuildLine(row, visible[at]);
                    at++;
                    continue;
                }
                BuildGrid(row, visible, at, length, columns);
                at += length;
            }
        }

        private void BuildLine(Row row, int index)
        {
            ProgressLine line = row.Info.Line(index);
            LineUi ui = new LineUi { Index = index };
            float indent = line.Detail ? DetailIndent : 0f;
            GameObject go = new PPanel("Line")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                Margin = new RectOffset((int)indent, (int)(BarGap + BarWidth), 0, 0),
            }
                .AddChild(Mark(ui))
                .Build();
            ui.TextWidth = TextWidth - indent;
            ui.Text = TextCell(go.transform, ui.TextWidth, out ui.TextSize);
            if (line.HasNumbers)
            {
                // At the line's bottom right, under the pin column's left edge: bars line up from row to row.
                GameObject bar = new GameObject("Bar", typeof(RectTransform));
                bar.layer = go.layer;
                bar.transform.SetParent(go.transform, false);
                bar.AddComponent<LayoutElement>().ignoreLayout = true;
                RectTransform rt = (RectTransform)bar.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
                rt.sizeDelta = new Vector2(BarWidth, BarHeight);
                rt.anchoredPosition = new Vector2(0f, 5f);
                ui.BarBack = bar.AddComponent<Image>();
                ui.BarBack.color = BarBackColour;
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
            }
            go.SetParent(row.LinesRoot);
            row.Lines.Add(ui);
        }

        private void BuildGrid(Row row, List<int> visible, int from, int length, int columns)
        {
            bool detail = row.Info.Line(visible[from]).Detail;
            float indent = detail ? DetailIndent : 0f;
            float width = (GridWidth - indent) / columns;
            PPanel grid = new PPanel("Grid")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 0,
                Margin = new RectOffset((int)indent, 0, 0, 0),
            };
            // Filled column by column, so the list reads downwards as before.
            int perColumn = (length + columns - 1) / columns;
            for (int c = 0; c < columns; c++)
            {
                PPanel column = new PPanel("Column") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 1 };
                for (int k = c * perColumn; k < Math.Min(length, (c + 1) * perColumn); k++)
                {
                    LineUi ui = new LineUi { Index = visible[from + k], Short = true };
                    column.AddChild(new PPanel("Item") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.UpperLeft, Spacing = 6 }
                        .AddChild(Mark(ui))
                        .AddOnRealize(item =>
                        {
                            ui.TextWidth = width - MarkSize - 6f;
                            ui.Text = TextCell(item.transform, ui.TextWidth, out ui.TextSize);
                        }));
                    row.Lines.Add(ui);
                }
                column.AddOnRealize(go =>
                {
                    LayoutElement size = go.AddOrGet<LayoutElement>();
                    size.minWidth = size.preferredWidth = width;
                });
                grid.AddChild(column);
            }
            grid.Build().SetParent(row.LinesRoot);
        }

        private static PLabel Mark(LineUi ui)
        {
            return new PLabel("Mark") { Sprite = RingGlyph, SpriteSize = new Vector2(MarkSize, MarkSize), Margin = new RectOffset(0, 0, 2, 0) }
                .AddOnRealize(go => ui.Mark = go.GetComponentInChildren<Image>());
        }

        // ---- Updating ---------------------------------------------------------------------------------

        private static bool IsPinned(string id)
        {
            AchievementTrackerData data = AchievementTrackerData.Instance;
            return data != null && data.IsPinned(id);
        }

        private void PinClicked(Row row)
        {
            try
            {
                AchievementTrackerData data = AchievementTrackerData.Instance;
                if (data == null)
                {
                    return;
                }
                data.SetPinned(row.Info.Id, !data.IsPinned(row.Info.Id));
                orderDirty = true;
                onPinsChanged?.Invoke();
                UpdateRows();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Pin", e);
            }
        }

        private void ToggleExpanded(Row row)
        {
            try
            {
                string id = row.Info.Id;
                if (!expanded.Remove(id))
                {
                    expanded.Add(id);
                }
                UpdateRows();
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Expand", e);
            }
        }

        private void OnTab(int index)
        {
            try
            {
                if (index >= 0 && index < segmentTabs.Count)
                {
                    tab = segmentTabs[index];
                    orderDirty = true;
                    UpdateRows();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("AchievementTracker.Tab", e);
            }
        }

        private void UpdateRows()
        {
            AchievementProgress.BeginPass();
            int earned = 0;
            int inProgress = 0;
            int failed = 0;
            int unavailable = 0;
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
                bool open = expanded.Contains(info.Id);
                if (info.State != row.ShownState || pinned != row.ShownPinned)
                {
                    orderDirty = true;
                }
                if (row.ShownVersion != info.Version || pinned != row.ShownPinned || open != row.ShownExpanded || tab != row.ShownTab)
                {
                    layoutChanged |= UpdateRow(row, pinned, open);
                }
                switch (info.State)
                {
                    case AchievementState.Earned:
                        earned++;
                        break;
                    case AchievementState.InProgress:
                        inProgress++;
                        break;
                    case AchievementState.Failed:
                        failed++;
                        break;
                    default:
                        unavailable++;
                        break;
                }
            }
            UpdateTabs(inProgress, earned, failed, unavailable);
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

        /// <summary>The tabs, rebuilt only when a count changes (labels carry the counts).</summary>
        private void UpdateTabs(int inProgress, int earned, int failed, int unavailable)
        {
            if (tabsHost == null)
            {
                return;
            }
            string counts = inProgress + "/" + earned + "/" + failed + "/" + unavailable;
            if (counts == lastCounts && segments != null)
            {
                return;
            }
            lastCounts = counts;
            if (tab == Tab.Unavailable && unavailable == 0)
            {
                tab = Tab.InProgress;
                orderDirty = true;
            }
            segmentTabs.Clear();
            segmentTabs.Add(Tab.InProgress);
            segmentTabs.Add(Tab.Earned);
            segmentTabs.Add(Tab.Lost);
            segmentTabs.Add(Tab.All);
            if (unavailable > 0)
            {
                segmentTabs.Add(Tab.Unavailable);
            }
            string[] labels = new string[segmentTabs.Count];
            for (int i = 0; i < labels.Length; i++)
            {
                switch (segmentTabs[i])
                {
                    case Tab.InProgress:
                        labels[i] = string.Format(T.TabFormat, T.TabInProgress, inProgress);
                        break;
                    case Tab.Earned:
                        labels[i] = string.Format(T.TabFormat, T.TabEarned, earned);
                        break;
                    case Tab.Lost:
                        labels[i] = string.Format(T.TabFormat, T.TabLost, failed);
                        break;
                    case Tab.All:
                        labels[i] = string.Format(T.TabFormat, T.TabAll, inProgress + earned + failed);
                        break;
                    default:
                        labels[i] = string.Format(T.TabFormat, T.TabUnavailable, unavailable);
                        break;
                }
            }
            if (segments != null)
            {
                UnityEngine.Object.Destroy(segments.gameObject);
            }
            segments = UiSegments.Create(tabsHost.transform, 0f, 0f, 26f, labels, segmentTabs.IndexOf(tab), null, 14);
            segments.Changed = OnTab;
            segments.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        /// <summary>Redraws one row; true when its size may have changed.</summary>
        private bool UpdateRow(Row row, bool pinned, bool open)
        {
            AchievementInfo info = row.Info;
            bool layoutChanged = info.State != row.ShownState || open != row.ShownExpanded;
            row.ShownVersion = info.Version;
            row.ShownState = info.State;
            row.ShownPinned = pinned;
            row.ShownExpanded = open;
            row.ShownTab = tab;

            if (row.Icon != null)
            {
                row.Icon.color = IconColour(info.State);
            }
            string value = ValueText(info);
            if (row.Value != null && value != row.LastValue)
            {
                row.LastValue = value;
                row.Value.SetText(value);
                layoutChanged = true;
            }
            UpdateControl(row);
            if (row.Accent != null && row.Accent.activeSelf != pinned)
            {
                row.Accent.SetActive(pinned);
            }

            if (row.LinesRoot != null)
            {
                VisibleLines(row, visibleScratch);
                long shape = Shape(row.Info, visibleScratch);
                if (shape != row.ShownShape)
                {
                    row.ShownShape = shape;
                    BuildLines(row, visibleScratch);
                    layoutChanged = true;
                }
                foreach (LineUi ui in row.Lines)
                {
                    layoutChanged |= FillLine(ui, info.Line(ui.Index), info.State);
                }
            }
            return layoutChanged;
        }

        /// <summary>What decides the lines' layout: which lines show, and for each whether it is detail and has a bar.</summary>
        private static long Shape(AchievementInfo info, List<int> visible)
        {
            long shape = visible.Count;
            foreach (int index in visible)
            {
                ProgressLine line = info.Line(index);
                shape = shape * 31 + index * 8 + (line.Detail ? 4 : 0) + (line.HasNumbers ? 2 : 0) + (line.Deadline ? 1 : 0);
            }
            return shape;
        }

        private static string ValueText(AchievementInfo info)
        {
            switch (info.State)
            {
                case AchievementState.InProgress:
                    return string.Format(T.PercentFormat, Mathf.FloorToInt(info.Fraction * 100f));
                case AchievementState.Earned:
                    return tab == Tab.All ? "<color=" + EarnedHex + ">" + T.StateEarned + "</color>" : " ";
                case AchievementState.Failed:
                    return tab == Tab.All ? "<color=" + FailedHex + ">" + T.StateLost + "</color>" : " ";
                default:
                    return "<color=#" + ColorUtility.ToHtmlStringRGB(UiPalette.Dim) + ">" + info.UnavailableReason + "</color>";
            }
        }

        /// <summary>Pin for an achievement in progress (shown on hover or when pinned), chevron for earned and lost ones.</summary>
        private static void UpdateControl(Row row)
        {
            AchievementInfo info = row.Info;
            if (row.Pin != null)
            {
                // A pinned achievement can always be unpinned, whatever its state.
                bool canPin = row.ShownPinned || info.State == AchievementState.InProgress;
                bool show = canPin && (row.Hovered || row.ShownPinned);
                if (row.Pin.gameObject.activeSelf != show)
                {
                    row.Pin.gameObject.SetActive(show);
                }
                row.Pin.Rest = row.ShownPinned ? Color.white : UiPalette.Faint;
                row.Pin.Refresh();
                UiKit.Tip(row.Pin.gameObject, row.ShownPinned ? T.UnpinTooltip : T.PinTooltip);
            }
            if (row.Chevron != null)
            {
                bool show = !(row.Pin != null && row.Pin.gameObject.activeSelf) && CanExpand(info);
                if (row.Chevron.gameObject.activeSelf != show)
                {
                    row.Chevron.gameObject.SetActive(show);
                }
                if (show && row.Chevron.IconImage != null)
                {
                    row.Chevron.IconImage.sprite = row.ShownExpanded ? UiGlyphs.ChevronDown : UiGlyphs.ChevronRight;
                    UiKit.Tip(row.Chevron.gameObject, row.ShownExpanded ? T.HideRequirements : T.ShowRequirements);
                }
            }
        }

        /// <summary>Fills one line; true when its text changed (its height may have).</summary>
        private static bool FillLine(LineUi ui, ProgressLine line, AchievementState state)
        {
            if (ui.Mark != null && line.Status != ui.LastStatus)
            {
                switch (line.Status)
                {
                    // Pure green and red, as the game's own AchievementWidget tints these two icons.
                    case ProgressLine.StatusDone:
                        ui.Mark.sprite = AchievementProgress.SuccessSprite;
                        ui.Mark.color = Color.green;
                        break;
                    case ProgressLine.StatusFailed:
                        ui.Mark.sprite = AchievementProgress.FailureSprite;
                        ui.Mark.color = Color.red;
                        break;
                    default:
                        ui.Mark.sprite = RingGlyph;
                        ui.Mark.color = UiPalette.Faint;
                        break;
                }
            }
            ui.LastStatus = line.Status;
            if (ui.BarFill != null)
            {
                ui.BarFill.anchorMax = new Vector2(line.Fraction, 1f);
                ui.BarFillImage.color = line.Status == ProgressLine.StatusFailed || state == AchievementState.Failed
                    ? global::Constants.NEGATIVE_COLOR
                    : BarColour;
            }
            Color colour;
            if (line.Status == ProgressLine.StatusFailed)
            {
                colour = global::Constants.NEGATIVE_COLOR;
            }
            else if (line.Deadline && state == AchievementState.InProgress && line.CyclesLeft <= DeadlineWarnCycles)
            {
                colour = global::Constants.WARNING_COLOR;
            }
            else if (line.Status == ProgressLine.StatusDone && state != AchievementState.Earned)
            {
                // Met requirements recede while the rest is still to do.
                colour = UiPalette.Dim;
            }
            else
            {
                colour = UiPalette.Soft;
            }
            if (ui.Text == null)
            {
                return false;
            }
            if (colour != ui.LastColour)
            {
                ui.LastColour = colour;
                ui.Text.color = colour;
            }
            string raw = ui.Short ? ShortText(line) : line.Text;
            if (raw == ui.LastRaw)
            {
                return false;
            }
            ui.LastRaw = raw;
            SetWrapped(ui.Text, ui.TextSize, ui.TextWidth, raw);
            return true;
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
            int shown = 0;
            for (int i = 0; i < sortScratch.Count; i++)
            {
                Row row = sortScratch[i];
                row.Root.transform.SetSiblingIndex(i);
                bool visible = IsVisible(row);
                if (visible)
                {
                    shown++;
                }
                if (row.Root.activeSelf != visible)
                {
                    row.Root.SetActive(visible);
                }
            }
            sortScratch.Clear();
            if (empty != null)
            {
                empty.SetActive(shown == 0);
                empty.transform.SetAsFirstSibling();
            }
        }

        private static bool IsVisible(Row row)
        {
            switch (tab)
            {
                case Tab.InProgress:
                    return row.Info.State == AchievementState.InProgress;
                case Tab.Earned:
                    return row.Info.State == AchievementState.Earned;
                case Tab.Lost:
                    return row.Info.State == AchievementState.Failed;
                case Tab.Unavailable:
                    return row.Info.State == AchievementState.Unavailable;
                default:
                    return row.Info.State != AchievementState.Unavailable;
            }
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
            RememberPosition();
            screen = null;
            dialogRect = null;
            content = null;
            tabsHost = null;
            segments = null;
            empty = null;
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
    }
}
