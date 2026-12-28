using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PeterHan.PLib.Core;
using PeterHan.PLib.Options;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Core.OptionsText;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// GravitasToolkit's options window: tabs by category on the left, a search box and bulk buttons on top, a Filter
    /// button over the list whose panel picks labels to filter by (saved at once in <see cref="Options.OptionsFilterLabels"/>),
    /// one card per feature (icon, name, one sentence, labels, on/off box) that opens to show its settings, a help pane on the right
    /// and Cancel / Apply below. Built from <see cref="OptionsModel"/> each time it opens and destroyed when it closes;
    /// nothing runs while it is closed. Built with PLib's UI classes (a PDialog is a KScreen), like PLib's own dialog.
    /// </summary>
    internal sealed partial class OptionsScreen : IDeckWindow
    {
        private const string DialogName = "GravitasToolkitOptions";
        private const string KeyApply = "apply";
        private const string KeyCancel = "cancel";
        /// <summary>Above KModalScreen (100) and the pause menu (30), as PLib's options dialog (150).</summary>
        private const float SortKey = 150f;

        // Sizes in canvas units. The window takes most of the canvas: 1488x837 units at 1280x720 (scale 0.86),
        // 2306x1297 at 2560x1440 (scale 1.11), less with a larger UI scale.
        private const float WidthShare = 0.92f;
        private const float HeightShare = 0.88f;
        private const float MaxWidth = 1400f;
        private const float MaxHeight = 900f;
        private const float MinWidth = 640f;
        private const float MinHeight = 400f;
        /// <summary>Below this window width the help pane is left out and each setting gets a tooltip instead.</summary>
        private const float HelpPaneMinWindowWidth = 1000f;
        private const float TabWidth = 250f;
        /// <summary>The tab count's own cell, wide enough for "88/88" at 12 pt.</summary>
        private const float TabCountWidth = 40f;
        private const float HelpWidth = 290f;
        private const float CardIconSize = 40f;
        /// <summary>The rounded plate behind a card icon: the icon plus 4 units each side.</summary>
        private const float CardPlateSize = CardIconSize + 8f;
        private const float TabIconSize = 22f;
        private const float SliderLength = 150f;
        private const float PreviewHeight = 160f;
        private const float MiddleMinHeight = 120f;
        /// <summary>Enum choices whose titles add up to more than this many characters are stacked, not in a row.</summary>
        private const int SegmentRowChars = 40;
        private const float GreyedAlpha = 0.45f;
        private const float RowHeight = 30f;
        private const int RowIndent = 24;
        /// <summary>Room for the longest unit ("kDTU/s", "seconds") and for a number's slider, field and unit.</summary>
        private const float UnitWidth = 58f;
        private const float NumberWidth = SliderLength + 64f + UnitWidth + 16f;
        /// <summary>The default and the content a setting needs, after its name.</summary>
        private const string AsideColour = "9EA2B3";
        /// <summary>Labels per row in the filter panel.</summary>
        private const int FilterRowLength = 3;
        /// <summary>Above the window's own canvas: the filter panel and the blocker that closes it.</summary>
        private const int FilterPanelSortOffset = 20;
        private static readonly Color ResetLinkColour = new Color32(233, 184, 201, 255);

        private static readonly Color CardColour = PUITuning.Colors.DialogDarkBackground;
        private static readonly Color GameMarkColour = new Color(1f, 1f, 1f, 0.7f);
        private static readonly Color BaseGameButtonColour = new Color32(92, 97, 122, 255);
        private static readonly Color CardHoverColour = new Color32(57, 62, 80, 255);
        /// <summary>Behind card icons: a step lighter than the card and its hover colour.</summary>
        private static readonly Color IconPlateColour = new Color32(78, 84, 106, 255);
        private static readonly Color RowColour = new Color(0f, 0f, 0f, 0.16f);
        private static readonly Color SummaryColour = new Color32(208, 210, 219, 255);

        private static OptionsScreen current;

        private static TextStyleSetting titleStyle;
        private static TextStyleSetting labelStyle;
        private static TextStyleSetting chipStyle;
        private static TextStyleSetting countStyle;
        private static TextStyleSetting wrapStyle;
        private static TextStyleSetting summaryStyle;
        private static TextStyleSetting dimWrapStyle;
        private static TextStyleSetting warnWrapStyle;
        private static TextStyleSetting helpTitleStyle;
        private static TextStyleSetting fieldStyle;
        private static TextStyleSetting placeholderStyle;
        private static TextStyleSetting stageHeadingStyle;
        private static TextStyleSetting unitStyle;
        private static TextStyleSetting baseGameStyle;

        private sealed class Tab
        {
            public string Name;
            public bool IsAll;
            /// <summary>The What's new tab, which lists news instead of cards (OptionsScreen.News.cs).</summary>
            public bool IsNews;
            public FeatureCategory Category;
            /// <summary>The Beta or Alpha tab: its stage's features from every category.</summary>
            public bool IsStage;
            public FeatureStage Stage;
            public readonly List<Card> Cards = new List<Card>();
            public GameObject Button;
            public LocText Count;
            public string LastText;
            /// <summary>On the tab of a card marked new or changed.</summary>
            public GameObject Dot;

            /// <summary>Building reworks lists every stage, so that all the switches for one building are together; the
            /// other categories and All list stable features.</summary>
            public bool Lists(FeatureEntry entry)
            {
                if (IsNews)
                {
                    return false;
                }
                if (IsStage)
                {
                    return entry.HasStage(Stage);
                }
                return (IsAll || entry.Category == Category) && (entry.Stage == FeatureStage.Stable || (!IsAll && Category == FeatureCategory.Reworks));
            }
        }

        private sealed class Card
        {
            public FeatureEntry Entry;
            public GameObject Root;
            public Image HeaderImage;
            /// <summary>Its titles and boxes: on the card, and wherever the news shows it.</summary>
            public readonly List<LocText> Titles = new List<LocText>();
            public readonly List<GameObject> Checks = new List<GameObject>();
            public Image Caret;
            /// <summary>"New", left out in the What's new tab, which says so above.</summary>
            public GameObject NewChip;
            public GameObject ChangedChip;
            public GameObject SwitchedOnChip;
            public GameObject SwitchedOffChip;
            /// <summary>Puts the whole card back to its defaults: on an open card always, on a closed one while something differs.</summary>
            public GameObject Reset;
            public LocText Summary;
            public GameObject Body;
            public CanvasGroup OptionsGroup;
            /// <summary>Its content cannot be used here: the card is greyed whole.</summary>
            public bool DlcMissing;
            public readonly List<Control> Controls = new List<Control>();
            public bool Expanded;
        }

        private sealed class Control
        {
            public OptionEntry Option;
            public Card Card;
            public GameObject Row;
            public LocText Label;
            public CanvasGroup Group;
            /// <summary>The coloured edge and the undo button of a setting that differs from its default.</summary>
            public Image Edge;
            public GameObject Undo;
            public GameObject Check;
            public KSlider Slider;
            public TMP_InputField Field;
            public readonly List<KeyValuePair<object, GameObject>> Segments = new List<KeyValuePair<object, GameObject>>();
            /// <summary>The content this setting alone needs, after its default; empty when none.</summary>
            public string DlcNote = string.Empty;
            /// <summary>The content it alone needs is missing: greyed, still editable.</summary>
            public bool DlcMissing;
        }

        private readonly OptionsModel model;
        private readonly bool inGame;
        /// <summary>Where the window and its restart prompt open: the pause menu's own parent when opened from it.</summary>
        private readonly GameObject parent;
        private readonly bool showHelpPane;
        private readonly Vector2 size;
        private readonly List<Tab> tabs = new List<Tab>();
        private readonly List<Card> cards = new List<Card>();
        private readonly List<FeatureEntry> restartScratch = new List<FeatureEntry>();
        private readonly Dictionary<string, Sprite> previews = new Dictionary<string, Sprite>();
        private readonly string previewDir;

        private KScreen screen;
        private GameObject cardList;
        private KScrollRect cardScroll;
        private GameObject emptyNote;
        private LocText emptyText;
        private LocText heading;
        private LocText status;
        private TMP_InputField search;
        private Tab currentTab;
        private string query = string.Empty;
        /// <summary>The labels picked: a card is listed when it carries them all.</summary>
        private OptionsLabel filter;
        private GameObject filterButton;
        private LocText filterButtonText;
        private GameObject clearButton;
        private GameObject filterPanel;
        private GameObject filterBlocker;
        private readonly Dictionary<OptionsLabel, GameObject> inUseChips = new Dictionary<OptionsLabel, GameObject>();
        private readonly Dictionary<OptionsLabel, GameObject> panelButtons = new Dictionary<OptionsLabel, GameObject>();
        private readonly Dictionary<OptionsLabel, LocText> panelTexts = new Dictionary<OptionsLabel, LocText>();
        private readonly Dictionary<OptionsLabel, int> labelCounts = new Dictionary<OptionsLabel, int>();
        private static readonly Dictionary<Color, ColorStyleSetting> labelStyles = new Dictionary<Color, ColorStyleSetting>();

        private GameObject helpContent;
        private KScrollRect helpScroll;
        private LocText helpTitle;
        private LocText helpSubtitle;
        private LocText helpBody;
        private LocText helpNote;
        private GameObject helpImageBox;
        private Image helpImage;
        private FeatureEntry selectedFeature;
        private object helpShown;

        private OptionsScreen(OptionsModel model, bool inGame, GameObject parent, Vector2 size)
        {
            this.model = model;
            news = new OptionsNews(model);
            this.inGame = inGame;
            this.parent = parent;
            this.size = size;
            showHelpPane = size.x >= HelpPaneMinWindowWidth;
            OptionsLabel known = OptionsLabel.None;
            foreach (OptionsLabel label in OptionsLabels.All)
            {
                known |= label;
            }
            filter = Options.Instance.OptionsFilterLabels & known;
            string modDir = PUtil.GetModPath(typeof(OptionsScreen).Assembly);
            previewDir = string.IsNullOrEmpty(modDir) ? null : Path.Combine(modDir, "previews");
        }

        public static bool IsOpen => current != null && current.screen != null;

        /// <summary>Builds and shows the window. False when it could not be built (the caller falls back to PLib's dialog).</summary>
        public static bool Show()
        {
            if (current != null)
            {
                if (current.screen != null)
                {
                    return true;
                }
                // Destroyed without closing (a scene change): forget it.
                current = null;
            }
            // Opened from the pause menu, the window goes where the game's own Options screen goes: beside the pause menu
            // (its parent canvas sorts above PDialog's default parent, so a window there draws under the pause menu whatever its
            // sort key), with the pause menu hidden until it closes.
            PauseScreen pause = PauseScreen.Instance;
            if (pause == null || !pause.gameObject.activeSelf || pause.transform.parent == null)
            {
                pause = null;
            }
            GameObject parent = pause != null ? pause.transform.parent.gameObject : PDialog.GetParentObject();
            OptionsScreen window = null;
            try
            {
                EnsureStyles();
                OptionsModel model = OptionsModel.Load();
                window = new OptionsScreen(model, Game.Instance != null, parent, WindowSize(parent));
                current = window;
                window.Build(parent);
                if (pause != null)
                {
                    window.OpenAsChildOf(pause);
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("options screen could not be built, showing the plain options dialog instead: " + e);
                current = null;
                window?.DestroyPartial(parent);
                return false;
            }
        }

        private static void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }
            EnsureNewsStyles();
            titleStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 16, style: FontStyles.Bold);
            labelStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 14);
            chipStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 11);
            countStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 12, newColor: UiPalette.Dim);
            helpTitleStyle = Wrapping(PUITuning.Fonts.UILightStyle.DeriveStyle(size: 16, style: FontStyles.Bold));
            wrapStyle = Wrapping(PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 13));
            summaryStyle = Wrapping(PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 13, newColor: SummaryColour));
            dimWrapStyle = Wrapping(PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 12, newColor: UiPalette.Dim));
            unitStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 13, newColor: SummaryColour);
            stageHeadingStyle = PUITuning.Fonts.UILightStyle.DeriveStyle(size: 11, newColor: UiPalette.Dim, style: FontStyles.Bold);
            baseGameStyle = PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 13, style: FontStyles.Bold);
            warnWrapStyle = Wrapping(PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 12, newColor: global::Constants.WARNING_COLOR));
            fieldStyle = PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 14);
            placeholderStyle = PUITuning.Fonts.TextLightStyle.DeriveStyle(size: 14, newColor: UiPalette.Dim, style: FontStyles.Italic);
        }

        private static TextStyleSetting Wrapping(TextStyleSetting style)
        {
            style.enableWordWrapping = true;
            return style;
        }

        /// <summary>Most of the canvas the window opens on, in canvas units (so the UI scale is already applied).</summary>
        private static Vector2 WindowSize(GameObject parent)
        {
            Vector2 canvas = new Vector2(Screen.width, Screen.height);
            Canvas found = parent != null ? parent.GetComponentInParent<Canvas>(true) : null;
            if (found != null)
            {
                Canvas root = found.rootCanvas;
                Rect rect = ((RectTransform)root.transform).rect;
                if (rect.width > 1f && rect.height > 1f)
                {
                    canvas = rect.size;
                }
                else if (root.scaleFactor > 0f)
                {
                    canvas /= root.scaleFactor;
                }
            }
            float width = Mathf.Min(Mathf.Clamp(canvas.x * WidthShare, MinWidth, MaxWidth), canvas.x);
            float height = Mathf.Min(Mathf.Clamp(canvas.y * HeightShare, MinHeight, MaxHeight), canvas.y);
            return new Vector2(Mathf.Floor(width), Mathf.Floor(height));
        }

        private void DestroyPartial(GameObject parent)
        {
            try
            {
                if (screen != null)
                {
                    UnityEngine.Object.Destroy(screen.gameObject);
                }
                else if (parent != null)
                {
                    Transform partial = parent.transform.Find(DialogName);
                    if (partial != null)
                    {
                        UnityEngine.Object.Destroy(partial.gameObject);
                    }
                }
                DestroyPreviews();
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreen.DestroyPartial", e);
            }
        }

        /// <summary>
        /// What <see cref="KModalButtonMenu.ActivateChildScreen"/> does for the pause menu's Options screen: the pause menu
        /// hides its panel and shows it again when the child triggers <see cref="GameHashes.Close"/> (see <see cref="Closed"/>).
        /// </summary>
        private void OpenAsChildOf(PauseScreen pause)
        {
            GameObject child = screen.gameObject;
            pause.childDialog = child;
            child.Subscribe((int)GameHashes.Close, pause.Unhide);
            pause.Hide();
        }

        // ---- Building -------------------------------------------------------------------------------------

        private void Build(GameObject parent)
        {
            BuildTabsAndCards();
            PDialog dialog = new PDialog(DialogName)
            {
                Title = T.WindowTitle,
                Parent = parent,
                Size = size,
                MaxSize = size,
                SortKey = SortKey,
                DialogBackColor = PUITuning.Colors.OptionsBackground,
                RoundToNearestEven = true,
                DialogClosed = Closed,
            };
            dialog.AddButton(KeyCancel, T.Cancel, T.CancelTooltip, PUITuning.Colors.ButtonBlueStyle);
            dialog.AddButton(KeyApply, T.Apply, T.ApplyTooltip, PUITuning.Colors.ButtonPinkStyle);
            PPanel body = dialog.Body;
            body.Direction = PanelDirection.Horizontal;
            body.Alignment = TextAnchor.UpperLeft;
            body.Spacing = 10;
            body.Margin = new RectOffset(2, 2, 2, 2);
            body.AddChild(TabColumn());
            body.AddChild(MainColumn());
            GameObject built = dialog.Build();
            if (!built.TryGetComponent(out KScreen kscreen))
            {
                throw new InvalidOperationException("the dialog has no KScreen");
            }
            screen = kscreen;
            // The wheel scrolls the lists, not the camera behind the window.
            screen.ConsumeMouseScroll = true;
            built.AddComponent<TypeToSearch>().Field = search;
            WindowMove.On(built.transform.Find("Title").gameObject, built.rectTransform(), "Options");
            foreach (Card card in cards)
            {
                RefreshCard(card);
            }
            SelectTab(tabs.Find(tab => tab.IsAll));
            RefreshCounts();
            RefreshStatus();
            ShowHelp(null, null);
            OptionsIcons.ReportMissing();
            screen.Activate();
        }

        private void BuildTabsAndCards()
        {
            List<FeatureEntry> sorted = new List<FeatureEntry>(model.Features);
            sorted.Sort((a, b) =>
            {
                int byCategory = a.Category.CompareTo(b.Category);
                return byCategory != 0 ? byCategory : string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            foreach (FeatureEntry entry in sorted)
            {
                cards.Add(new Card { Entry = entry });
            }
            tabs.Add(new Tab { Name = T.TabNews, IsNews = true });
            AddTab(new Tab { Name = T.TabAll, IsAll = true });
            foreach (FeatureCategory category in (FeatureCategory[])Enum.GetValues(typeof(FeatureCategory)))
            {
                AddTab(new Tab { Name = T.CategoryName(category), Category = category });
            }
            AddTab(new Tab { Name = T.TabBeta, IsStage = true, Stage = FeatureStage.Beta });
            AddTab(new Tab { Name = T.TabAlpha, IsStage = true, Stage = FeatureStage.Alpha });
        }

        private void AddTab(Tab tab)
        {
            foreach (Card card in cards)
            {
                if (tab.Lists(card.Entry))
                {
                    tab.Cards.Add(card);
                }
            }
            if (tab.Cards.Count > 0)
            {
                tabs.Add(tab);
            }
        }

        private static string TabIcon(Tab tab)
        {
            if (tab.IsNews)
            {
                return OptionsIcons.NewsTab;
            }
            if (tab.IsAll)
            {
                return OptionsIcons.AllTab;
            }
            if (tab.IsStage)
            {
                return tab.Stage == FeatureStage.Alpha ? OptionsIcons.AlphaTab : OptionsIcons.BetaTab;
            }
            return OptionsIcons.ForCategory(tab.Category);
        }

        private static string TabTooltip(Tab tab)
        {
            if (tab.IsStage)
            {
                return tab.Stage == FeatureStage.Alpha ? T.TabAlphaTooltip : T.TabBetaTooltip;
            }
            return tab.IsNews ? T.TabNewsTooltip : tab.IsAll ? T.TabAllTooltip : T.TabCountTooltip;
        }

        private IUIComponent TabColumn()
        {
            PPanel column = new PPanel("Tabs")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                FlexSize = Vector2.right,
                Margin = new RectOffset(0, 10, 0, 0),
            };
            column.AddChild(new PSpacer { PreferredSize = new Vector2(TabWidth, 0f), FlexSize = Vector2.zero });
            bool stageHeading = false;
            foreach (Tab tab in tabs)
            {
                Tab captured = tab;
                if (tab.IsStage && !stageHeading)
                {
                    stageHeading = true;
                    column.AddChild(new PLabel("StageHeading")
                    {
                        Text = T.StageHeading,
                        TextStyle = stageHeadingStyle,
                        Margin = new RectOffset(4, 0, 10, 0),
                    });
                }
                Sprite sprite = OptionsIcons.ForTab(TabIcon(tab), out Color tint);
                TabButton button = new TabButton
                {
                    Name = "Tab",
                    Text = tab.Name,
                    // The name in full, as a long one is cut short with an ellipsis.
                    ToolTip = tab.Name + "\n" + TabTooltip(tab),
                    Sprite = sprite,
                    // The research-type icons are white: the game tints them, as these take a light shade of their stage's colour.
                    SpriteTint = tab.IsStage ? OptionsLabels.IconColour(tab.Stage) : tint,
                    IconSize = TabIconSize,
                    CountWidth = TabCountWidth,
                    TextStyle = labelStyle,
                    CountStyle = tab.IsNews ? newsCountStyle : countStyle,
                    Pill = tab.IsNews ? NewsColour : (Color?)null,
                    Padding = new RectOffset(8, 8, 6, 6),
                    OnClick = () => Guard("Tab", () => SelectTab(captured)),
                };
                column.AddChild(button.AddOnRealize(go =>
                {
                    captured.Button = go;
                    captured.Count = button.Count;
                    MarkTab(captured);
                }));
            }
            return new PScrollPane("TabScroll")
            {
                Child = column,
                ScrollHorizontal = false,
                ScrollVertical = true,
                AlwaysShowVertical = false,
                TrackSize = 8,
                FlexSize = Vector2.up,
            }.AddOnRealize(AskLittleHeight);
        }

        private IUIComponent MainColumn()
        {
            PPanel main = new PPanel("Main")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = Vector2.one,
            };
            PPanel top = new PPanel("Top") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 6, FlexSize = Vector2.right };
            PTextField searchField = Field("Search", null, 160f, 60, TextAlignmentOptions.Left, null);
            searchField.PlaceholderText = T.SearchPlaceholder;
            searchField.ToolTip = T.SearchTooltip;
            searchField.FlexSize = Vector2.right;
            top.AddChild(searchField.AddOnRealize(go =>
            {
                search = go.GetComponent<TMP_InputField>();
                search.onFocusSelectAll = false;
                search.onValueChanged.AddListener(text => Guard("Search", () => OnSearch(text)));
            }));
            top.AddChild(SmallButton("AllOn", T.AllOn, T.AllOnTooltip, () => SetAllShown(true)).AddOnRealize(bulkButtons.Add));
            top.AddChild(SmallButton("AllOff", T.AllOff, T.AllOffTooltip, () => SetAllShown(false)).AddOnRealize(bulkButtons.Add));
            top.AddChild(SmallButton("Reset", T.Reset, T.ResetTooltip, ResetAll).AddOnRealize(bulkButtons.Add));
            main.AddChild(top);
            // The Filter button and the labels in use, then the heading and Clear right-aligned with the card list (the
            // help pane is HelpWidth wide, after the Middle row's 8 units of spacing).
            PPanel headingRow = new PPanel("HeadingRow") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 6, FlexSize = Vector2.right };
            NewsButtons(headingRow);
            FilterRow(headingRow);
            if (showHelpPane)
            {
                headingRow.AddChild(new PSpacer { PreferredSize = new Vector2(HelpWidth, 0f), FlexSize = Vector2.zero });
            }
            main.AddChild(headingRow);

            PPanel middle = new PPanel("Middle") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.UpperLeft, Spacing = 8, FlexSize = Vector2.one };
            PPanel list = new PPanel("Cards")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = Vector2.right,
                Margin = new RectOffset(0, 12, 0, 4),
            };
            list.AddChild(new WrappedText("Empty", " ", dimWrapStyle).AddOnRealize(go =>
            {
                emptyNote = go;
                emptyText = go.GetComponent<LocText>();
            }));
            foreach (Card card in cards)
            {
                list.AddChild(CardSpec(card));
            }
            list.AddOnRealize(go => cardList = go);
            middle.AddChild(new PScrollPane("CardScroll")
            {
                Child = list,
                ScrollHorizontal = false,
                ScrollVertical = true,
                AlwaysShowVertical = true,
                TrackSize = 8,
                FlexSize = Vector2.one,
            }.AddOnRealize(go => cardScroll = go.GetComponent<KScrollRect>()));
            if (showHelpPane)
            {
                middle.AddChild(HelpPane());
            }
            middle.AddOnRealize(AskLittleHeight);
            main.AddChild(middle);
            main.AddChild(new WrappedText("Status", " ", wrapStyle).AddOnRealize(go => status = go.GetComponent<LocText>()));
            return main;
        }

        /// <summary>
        /// A scroll pane reports its whole content as its preferred height. Left so, the dialog's columns would shrink
        /// every row in proportion (PLib's box layout gives each child min + share of preferred), squashing the
        /// heading and status lines; this override (priority 2 beats the layout group's 1) asks for little and flexes.
        /// </summary>
        private static void AskLittleHeight(GameObject go)
        {
            LayoutElement layout = go.AddComponent<LayoutElement>();
            layout.layoutPriority = 2;
            layout.minHeight = 0f;
            layout.preferredHeight = MiddleMinHeight;
            layout.flexibleHeight = 1f;
        }

        private static PButton SmallButton(string name, string text, string tooltip, System.Action onClick)
        {
            return new PButton(name)
            {
                Text = text,
                ToolTip = tooltip,
                TextStyle = labelStyle,
                Margin = new RectOffset(10, 10, 6, 6),
                Color = PUITuning.Colors.ButtonBlueStyle,
                OnClick = _ => Guard(name, onClick),
            };
        }

        /// <summary>The Filter button, a removable chip per label in use (hidden until picked), the heading and Clear.</summary>
        private void FilterRow(PPanel row)
        {
            row.AddChild(new PButton("Filter")
            {
                Text = T.Filter,
                ToolTip = T.FilterTooltip,
                TextStyle = labelStyle,
                Margin = new RectOffset(9, 9, 4, 4),
                Color = PUITuning.Colors.ButtonBlueStyle,
                DynamicSize = true,
                OnClick = _ => Guard("Filter", ToggleFilterPanel),
            }.AddOnRealize(go =>
            {
                filterButton = go;
                filterButtonText = go.GetComponentInChildren<LocText>();
            }));
            foreach (OptionsLabel label in OptionsLabels.All)
            {
                OptionsLabel captured = label;
                row.AddChild(new PButton("InUse" + label)
                {
                    Text = string.Format(T.FilterInUseFormat, OptionsLabels.Name(label)),
                    ToolTip = T.FilterInUseTooltip,
                    TextStyle = labelStyle,
                    Margin = new RectOffset(8, 8, 4, 4),
                    Color = LabelStyle(OptionsLabels.Colour(label)),
                    OnClick = _ => Guard("InUse", () => SetFilter(filter & ~captured)),
                }.AddOnRealize(go =>
                {
                    inUseChips[captured] = go;
                    go.SetActive(false);
                }));
            }
            row.AddChild(new PSpacer { PreferredSize = Vector2.zero, FlexSize = Vector2.right });
            row.AddChild(new WrappedText("Heading", " ", dimWrapStyle).AddOnRealize(go => heading = go.GetComponent<LocText>()));
            row.AddChild(new PButton("Clear")
            {
                Text = T.FilterClear,
                ToolTip = T.FilterClearTooltip,
                TextStyle = labelStyle,
                Margin = new RectOffset(9, 9, 4, 4),
                Color = PUITuning.Colors.ButtonPinkStyle,
                OnClick = _ => Guard("Clear", () => SetFilter(OptionsLabel.None)),
            }.AddOnRealize(go => clearButton = go));
        }

        /// <summary>A button style in a label's colour: lighter under the cursor.</summary>
        private static ColorStyleSetting LabelStyle(Color colour)
        {
            if (!labelStyles.TryGetValue(colour, out ColorStyleSetting style))
            {
                style = ScriptableObject.CreateInstance<ColorStyleSetting>();
                style.inactiveColor = colour;
                style.activeColor = Color.Lerp(colour, Color.white, 0.25f);
                style.hoverColor = Color.Lerp(colour, Color.white, 0.15f);
                style.disabledColor = colour;
                style.disabledActiveColor = colour;
                style.disabledhoverColor = colour;
                labelStyles[colour] = style;
            }
            return style;
        }

        /// <summary>A label not picked in the filter panel: its colour, dimmed.</summary>
        private static Color Unpicked(Color colour) => Color.Lerp(colour, CardColour, 0.6f);

        private void ToggleFilterPanel()
        {
            if (filterPanel != null && filterPanel.activeSelf)
            {
                CloseFilterPanel();
                return;
            }
            if (filterPanel == null)
            {
                BuildFilterPanel();
            }
            RefreshFilterCounts();
            filterBlocker.SetActive(true);
            filterPanel.SetActive(true);
            RectTransform rect = (RectTransform)filterPanel.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            rect.sizeDelta = new Vector2(LayoutUtility.GetPreferredWidth(rect), LayoutUtility.GetPreferredHeight(rect));
            Vector3[] corners = new Vector3[4];
            ((RectTransform)filterButton.transform).GetWorldCorners(corners);
            rect.position = corners[0] + new Vector3(0f, -4f * rect.lossyScale.y, 0f);
        }

        private void CloseFilterPanel()
        {
            SetActive(filterPanel, false);
            SetActive(filterBlocker, false);
        }

        /// <summary>The panel over the list (its own canvas, sorted above the window) and, behind it, a clear blocker over
        /// the whole window that closes it on a click elsewhere.</summary>
        private void BuildFilterPanel()
        {
            GameObject root = screen.gameObject;
            Canvas canvas = root.GetComponentInParent<Canvas>();
            int order = (canvas != null ? canvas.sortingOrder : 0) + FilterPanelSortOffset;

            filterBlocker = new GameObject("FilterBlocker", typeof(RectTransform));
            filterBlocker.transform.SetParent(root.transform, false);
            RectTransform blockRect = (RectTransform)filterBlocker.transform;
            blockRect.anchorMin = Vector2.zero;
            blockRect.anchorMax = Vector2.one;
            blockRect.offsetMin = blockRect.offsetMax = Vector2.zero;
            filterBlocker.AddComponent<LayoutElement>().ignoreLayout = true;
            OverlayCanvas(filterBlocker, order);
            filterBlocker.AddComponent<Image>().color = Color.clear;
            filterBlocker.AddComponent<PointerRelay>().Click = CloseFilterPanel;

            PPanel panel = new PPanel("FilterPanel")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                Margin = new RectOffset(12, 12, 8, 12),
                BackColor = CardHoverColour,
            };
            for (int group = 0; group < OptionsLabels.Groups.Length; group++)
            {
                panel.AddChild(new PLabel("Group") { Text = OptionsLabels.GroupName(group), TextStyle = countStyle, Margin = new RectOffset(0, 0, 4, 0) });
                OptionsLabel[] labels = OptionsLabels.Groups[group];
                for (int start = 0; start < labels.Length; start += FilterRowLength)
                {
                    PPanel line = new PPanel("Line") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 5 };
                    for (int i = start; i < labels.Length && i < start + FilterRowLength; i++)
                    {
                        OptionsLabel captured = labels[i];
                        line.AddChild(new PButton("Pick" + captured)
                        {
                            Text = OptionsLabels.Name(captured),
                            ToolTip = OptionsLabels.Tooltip(captured),
                            TextStyle = labelStyle,
                            Margin = new RectOffset(9, 9, 4, 4),
                            Color = LabelStyle(Unpicked(OptionsLabels.Colour(captured))),
                            DynamicSize = true,
                            OnClick = _ => Guard("Pick", () => SetFilter(filter ^ captured)),
                        }.AddOnRealize(go =>
                        {
                            Outline outline = go.AddComponent<Outline>();
                            outline.effectColor = Color.white;
                            outline.effectDistance = new Vector2(2f, -2f);
                            panelButtons[captured] = go;
                            panelTexts[captured] = go.GetComponentInChildren<LocText>();
                        }));
                    }
                    panel.AddChild(line);
                }
            }
            filterPanel = panel.Build();
            filterPanel.transform.SetParent(root.transform, false);
            RectTransform rect = (RectTransform)filterPanel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            filterPanel.AddComponent<LayoutElement>().ignoreLayout = true;
            OverlayCanvas(filterPanel, order + 1);
        }

        private static void OverlayCanvas(GameObject go, int order)
        {
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            go.AddComponent<GraphicRaycaster>();
        }

        private IUIComponent HelpPane()
        {
            PPanel pane = new PPanel("Help")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 8,
                FlexSize = Vector2.right,
                Margin = new RectOffset(10, 14, 10, 10),
            };
            pane.AddChild(new PSpacer { PreferredSize = new Vector2(HelpWidth - 24f, 0f), FlexSize = Vector2.zero });
            pane.AddChild(new WrappedText("Title", " ", helpTitleStyle).AddOnRealize(go => helpTitle = go.GetComponent<LocText>()));
            pane.AddChild(new WrappedText("Subtitle", " ", dimWrapStyle).AddOnRealize(go => helpSubtitle = go.GetComponent<LocText>()));
            pane.AddChild(new ImageBox("Preview", PreviewHeight).AddOnRealize(go =>
            {
                helpImageBox = go;
                helpImage = go.GetComponent<Image>();
                go.SetActive(false);
            }));
            pane.AddChild(new WrappedText("Body", " ", wrapStyle).AddOnRealize(go => helpBody = go.GetComponent<LocText>()));
            pane.AddChild(new WrappedText("Note", " ", dimWrapStyle).AddOnRealize(go => helpNote = go.GetComponent<LocText>()));
            pane.AddChild(HistorySpec().AddOnRealize(go => helpHistory = go));
            pane.AddOnRealize(go => helpContent = go);
            return new PScrollPane("HelpScroll")
            {
                Child = pane,
                BackColor = UiPalette.Well,
                ScrollHorizontal = false,
                ScrollVertical = true,
                AlwaysShowVertical = false,
                TrackSize = 6,
                FlexSize = Vector2.up,
            }.AddOnRealize(go =>
            {
                helpScroll = go.GetComponent<KScrollRect>();
                AskLittleHeight(go);
            });
        }

        private PPanel CardSpec(Card card)
        {
            FeatureEntry entry = card.Entry;
            Sprite icon = OptionsIcons.ForFeature(entry.Info?.Icon, entry.Category, out Color tint);
            PPanel header = new PPanel("Header")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 10,
                Margin = new RectOffset(8, 10, 8, 8),
                FlexSize = Vector2.right,
                BackColor = CardColour,
            };
            header.AddChild(new PLabel("Caret") { Sprite = PUITuning.Images.Expand, SpriteSize = new Vector2(12f, 12f), Margin = new RectOffset(0, 0, (int)(CardPlateSize - 12f) / 2, 0) }
                .AddOnRealize(go => card.Caret = go.GetComponentInChildren<Image>()));
            header.AddChild(new IconPlate("Icon", icon, tint, CardPlateSize, (CardPlateSize - CardIconSize) / 2f, IconPlateColour));
            PPanel info = new PPanel("Info") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, Spacing = 3, FlexSize = Vector2.right };
            PPanel titleRow = new PPanel("TitleRow") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 8 };
            titleRow.AddChild(new PLabel("Title") { Text = entry.Title, TextStyle = titleStyle, TextAlignment = TextAnchor.MiddleLeft }
                .AddOnRealize(go => card.Titles.Add(go.GetComponentInChildren<LocText>())));
            string baseGame = entry.BaseGameNote();
            if (baseGame != null)
            {
                titleRow.AddChild(BaseGameButton(entry, baseGame));
            }
            PLabel mark = MarkChip(news.MarkOf(entry));
            if (mark != null)
            {
                titleRow.AddChild(mark.AddOnRealize(go => card.NewChip = go));
            }
            titleRow.AddChild(LabelChip(OptionsLabel.SwitchedOn).AddOnRealize(go => card.SwitchedOnChip = go));
            titleRow.AddChild(LabelChip(OptionsLabel.SwitchedOff).AddOnRealize(go => card.SwitchedOffChip = go));
            titleRow.AddChild(LabelChip(OptionsLabel.Changed).AddOnRealize(go => card.ChangedChip = go));
            info.AddChild(titleRow);
            info.AddChild(new WrappedText("Summary", entry.HasSeveralChanges ? " " : entry.Summary, summaryStyle).AddOnRealize(go => card.Summary = go.GetComponent<LocText>()));
            PPanel chips = ChipRow(entry);
            if (chips != null)
            {
                info.AddChild(chips);
            }
            header.AddChild(info);
            header.AddChild(SmallButton("Reset", T.ResetSettings, T.ResetSettingsTooltip, () =>
            {
                entry.Reset(model.Working);
                OnValueChanged(card, null);
            }).AddOnRealize(go =>
            {
                card.Reset = go;
                go.AddComponent<CanvasGroup>();
            }));
            header.AddChild(MasterBox(card, () => ToggleExpanded(card)));
            header.AddOnRealize(go =>
            {
                card.HeaderImage = go.GetComponent<Image>();
                PointerRelay relay = go.AddComponent<PointerRelay>();
                relay.Enter = () => HeaderHover(card, true);
                relay.Exit = () => HeaderHover(card, false);
                relay.Click = () => ToggleExpanded(card);
            });
            return new PPanel("Card_" + entry.Id)
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                FlexSize = Vector2.right,
                BackColor = CardColour,
            }.AddChild(header).AddOnRealize(go =>
            {
                card.Root = go;
                // Content that cannot be used here: greyed whole, still editable (the options serve every colony).
                card.DlcMissing = !OptionsDlc.Usable(entry.Dlc);
                if (card.DlcMissing)
                {
                    go.AddComponent<CanvasGroup>().alpha = GreyedAlpha;
                }
            });
        }

        private static PLabel Chip(string name, string text, string tooltip, Color colour)
        {
            return new PLabel(name)
            {
                Text = text,
                ToolTip = tooltip,
                TextStyle = chipStyle,
                BackColor = colour,
                Margin = new RectOffset(5, 5, 1, 2),
            };
        }

        /// <summary>A label on a card; a click filters the list by it.</summary>
        /// <summary>The small "i" after a card's title: pointing at it shows the base-game note; a click (or a tap, where
        /// nothing can point) shows it in the help pane.</summary>
        private PLabel BaseGameButton(FeatureEntry entry, string note)
        {
            return new PLabel("BaseGame")
            {
                Text = "i",
                TextStyle = baseGameStyle,
                BackColor = BaseGameButtonColour,
                // About 20 units square at 100 %: a finger can hit it on the Deck.
                Margin = new RectOffset(8, 8, 2, 2),
                ToolTip = "<b>" + T.BaseGameHeading + "</b>\n" + note,
            }.AddOnRealize(go =>
            {
                if (go.TryGetComponent(out Image back))
                {
                    back.sprite = PUITuning.Images.ButtonBorder;
                    back.type = Image.Type.Sliced;
                }
                go.AddComponent<PointerRelay>().Click = () => Guard("BaseGame", () => ShowBaseGame(entry, note));
            });
        }

        private PLabel LabelChip(OptionsLabel label, string text = null, string tooltip = null)
        {
            PLabel chip = Chip(label.ToString(), text ?? OptionsLabels.Name(label), tooltip ?? OptionsLabels.Tooltip(label), OptionsLabels.Colour(label));
            if (label != OptionsLabel.Beta && label != OptionsLabel.Alpha)
            {
                chip.AddOnRealize(go => go.AddComponent<PointerRelay>().Click = () => SetFilter(filter | label));
            }
            return chip;
        }

        private PPanel ChipRow(FeatureEntry entry)
        {
            PPanel row = new PPanel("Chips") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 4 };
            int count = 0;
            OptionsLabel stage = OptionsLabels.ForStage(entry.Stage);
            if (stage != OptionsLabel.None)
            {
                row.AddChild(LabelChip(stage));
                count++;
            }
            if (entry.RestartRequired)
            {
                row.AddChild(LabelChip(OptionsLabel.Restart));
                count++;
            }
            if ((entry.Tags & FeatureTags.AddsBuildings) != 0)
            {
                row.AddChild(LabelChip(OptionsLabel.AddsBuildings));
                count++;
            }
            if ((entry.Tags & FeatureTags.ChangesBalance) != 0)
            {
                row.AddChild(LabelChip(OptionsLabel.ChangesBalance));
                count++;
            }
            if ((entry.Tags & FeatureTags.SavedWithColony) != 0)
            {
                row.AddChild(LabelChip(OptionsLabel.SavedWithColony));
                count++;
            }
            if ((entry.Tags & FeatureTags.AddsContent) != 0 && (entry.Tags & FeatureTags.AddsBuildings) == 0)
            {
                row.AddChild(LabelChip(OptionsLabel.AddsContent));
                count++;
            }
            if (entry.Dlc != FeatureDlc.None)
            {
                string tooltip = OptionsDlc.Usable(entry.Dlc) ? (string)T.ChipDlcTooltip : string.Format(T.ChipDlcMissingFormat, T.ChipDlcTooltip, OptionsDlc.Missing());
                row.AddChild(LabelChip(OptionsLabel.Dlc, string.Format(T.ChipDlcFormat, OptionsDlc.Names(entry.Dlc)), tooltip));
                count++;
            }
            return count > 0 ? row : null;
        }

        /// <param name="open">What the box of a card without a single switch does.</param>
        private IUIComponent MasterBox(Card card, System.Action open)
        {
            FeatureEntry entry = card.Entry;
            if (entry.Master != null)
            {
                OptionEntry master = entry.Master;
                return new PCheckBox("Master")
                {
                    CheckSize = new Vector2(20f, 20f),
                    InitialState = master.GetBool(model.Working) ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED,
                    ToolTip = master.Title,
                    Margin = new RectOffset(0, 0, 8, 0),
                    OnChecked = (source, state) => Guard("Master", () =>
                    {
                        master.Set(model.Working, state != PCheckBox.STATE_CHECKED);
                        OnValueChanged(card, master);
                    }),
                }.AddOnRealize(card.Checks.Add);
            }
            if (entry.HasSeveralChanges)
            {
                return new PCheckBox("Changes")
                {
                    CheckSize = new Vector2(20f, 20f),
                    InitialState = PCheckBox.STATE_UNCHECKED,
                    ToolTip = T.ChangesTooltip,
                    Margin = new RectOffset(0, 0, 8, 0),
                    OnChecked = (source, state) => Guard("Changes", () =>
                    {
                        SetSwitches(entry, entry.SwitchesOn(model.Working) < entry.Switches.Count);
                        OnValueChanged(card, null);
                    }),
                }.AddOnRealize(card.Checks.Add);
            }
            // No single switch: the box shows whether the feature does anything, and opens the card.
            return new PCheckBox("State")
            {
                CheckSize = new Vector2(20f, 20f),
                InitialState = PCheckBox.STATE_UNCHECKED,
                ToolTip = T.NoMasterTooltip,
                Margin = new RectOffset(0, 0, 8, 0),
                OnChecked = (source, state) => Guard("State", open),
            }.AddOnRealize(card.Checks.Add);
        }

        // ---- Card bodies (built the first time a card is opened) ---------------------------------------

        private void ToggleExpanded(Card card)
        {
            SetExpanded(card, !card.Expanded);
            selectedFeature = card.Entry;
            ShowHelp(card.Entry, null);
            KFMOD.PlayUISound(GlobalAssets.GetSound("HUD_Click"));
            Relayout();
        }

        private void SetExpanded(Card card, bool expanded)
        {
            card.Expanded = expanded;
            if (card.Expanded && card.Body == null)
            {
                card.Body = BodySpec(card).Build();
                card.Body.SetParent(card.Root);
            }
            RefreshCard(card);
            if (card.Body != null)
            {
                card.Body.SetActive(card.Expanded);
            }
            if (card.Caret != null)
            {
                card.Caret.sprite = card.Expanded ? PUITuning.Images.Contract : PUITuning.Images.Expand;
            }
        }

        private PPanel BodySpec(Card card)
        {
            PPanel body = SettingsSpec(card);
            if (!showHelpPane)
            {
                body.AddChild(HistorySpec().AddOnRealize(go => FillHistory(go, card.Entry)));
            }
            return body;
        }

        private PPanel SettingsSpec(Card card)
        {
            FeatureEntry entry = card.Entry;
            PPanel body = new PPanel("Body")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 6,
                FlexSize = Vector2.right,
                Margin = new RectOffset(32 + (int)CardPlateSize, 12, 0, 10),
            };
            if (!string.IsNullOrEmpty(entry.Details))
            {
                body.AddChild(new WrappedText("Help", entry.Details, wrapStyle));
            }
            if (!showHelpPane && Preview(entry.Id) != null)
            {
                body.AddChild(new ImageBox("Preview", PreviewHeight).AddOnRealize(go => go.GetComponent<Image>().sprite = Preview(entry.Id)));
            }
            if (entry.Options.Count == 0)
            {
                body.AddChild(new WrappedText("None", T.NoSettings, dimWrapStyle));
                return body;
            }
            PPanel options = new PPanel("Options") { Direction = PanelDirection.Vertical, Alignment = TextAnchor.UpperLeft, FlexSize = Vector2.right };
            bool shaded = false;
            foreach (OptionEntry option in entry.Options)
            {
                if (option.Section != null)
                {
                    options.AddChild(SectionSpec(option.Section));
                    shaded = false;
                }
                Control control = new Control { Option = option, Card = card };
                card.Controls.Add(control);
                options.AddChild(RowSpec(control, shaded));
                shaded = !shaded;
            }
            options.AddOnRealize(go => card.OptionsGroup = go.AddComponent<CanvasGroup>());
            body.AddChild(options);
            return body;
        }

        /// <summary>A heading over the settings that follow, with a line to the right edge.</summary>
        private static PPanel SectionSpec(string title, bool upper = true)
        {
            return new PPanel("Section") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleLeft, Spacing = 10, FlexSize = Vector2.right, Margin = new RectOffset(0, 10, 10, 3) }
                .AddChild(new PLabel("Title") { Text = upper ? title.ToUpper(CultureInfo.CurrentCulture) : title, TextStyle = upper ? stageHeadingStyle : countStyle })
                .AddChild(Block("Line", new Vector2(0f, 1f), Vector2.right, IconPlateColour, null));
        }

        /// <summary>A plain coloured rectangle.</summary>
        private static IUIComponent Block(string name, Vector2 size, Vector2 flex, Color colour, Action<Image> realized)
        {
            PSpacer block = new PSpacer { PreferredSize = size, FlexSize = flex };
            block.OnRealize += go =>
            {
                go.name = name;
                Image image = go.AddComponent<Image>();
                image.color = colour;
                image.raycastTarget = false;
                realized?.Invoke(image);
            };
            return block;
        }

        /// <summary>One line: the name, then its control in a column shared by every row. A setting that differs from its
        /// default gets a coloured edge, the default after its name and a button that puts it back.</summary>
        private PPanel RowSpec(Control control, bool shaded)
        {
            OptionEntry option = control.Option;
            PPanel row = new PPanel("Row_" + option.Property.Name)
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 8,
                Margin = new RectOffset(0, 8, 0, 0),
                FlexSize = Vector2.right,
                BackColor = shaded ? RowColour : Color.clear,
            };
            row.AddChild(Block("Edge", new Vector2(3f, RowHeight), Vector2.zero, UiPalette.PinkActive, image => control.Edge = image));
            PPanel labels = new PPanel("Labels")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 1,
                FlexSize = Vector2.right,
                Margin = new RectOffset((option.IsChange ? 0 : option.Depth) * RowIndent, 0, 4, 4),
            };
            labels.AddChild(new WrappedText("Label", option.Label, wrapStyle).AddOnRealize(go => control.Label = go.GetComponent<LocText>()));
            if (option.IsChange)
            {
                labels.AddChild(new WrappedText("Summary", UiText.FirstSentence(option.Help), dimWrapStyle));
            }
            OptionsLabel stage = option.IsChange ? OptionsLabels.ForStage(option.Stage) : OptionsLabel.None;
            row.AddChild(labels);
            if (stage != OptionsLabel.None)
            {
                row.AddChild(LabelChip(stage));
            }
            if (news.IsNew(option))
            {
                row.AddChild(MarkChip(OptionsNews.Mark.New));
            }
            row.AddChild(UndoButton(control));
            PPanel controls = new PPanel("Control") { Direction = PanelDirection.Horizontal, Alignment = TextAnchor.MiddleRight, Spacing = 8 };
            switch (option.Kind)
            {
                case OptionKind.Toggle:
                    controls.AddChild(new PCheckBox("Check")
                    {
                        CheckSize = new Vector2(18f, 18f),
                        InitialState = option.GetBool(model.Working) ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED,
                        OnChecked = (source, state) => Guard("Toggle", () => SetToggle(control, state != PCheckBox.STATE_CHECKED)),
                    }.AddOnRealize(go => control.Check = go));
                    break;
                case OptionKind.Number:
                    AddNumberControls(controls, control);
                    break;
                case OptionKind.Choice:
                    controls.AddChild(SegmentSpec(control));
                    break;
                case OptionKind.Text:
                    controls.AddChild(Field("Text", (string)option.Get(model.Working), 180f, OptionEntry.TextMaxLength, TextAlignmentOptions.Left,
                        text => Guard("Text", () =>
                        {
                            option.SetText(model.Working, text);
                            OnValueChanged(control.Card, option);
                        })).AddOnRealize(go => control.Field = go.GetComponent<TMP_InputField>()));
                    break;
                default:
                    labels.AddChild(new WrappedText("Unsupported", T.UnsupportedValue, dimWrapStyle));
                    break;
            }
            if (option.Kind == OptionKind.Number)
            {
                // Same width with and without a unit, so that the sliders of a card line up.
                controls.AddOnRealize(go => go.SetMinUISize(new Vector2(NumberWidth, 0f)));
            }
            row.AddChild(controls);
            row.AddOnRealize(go =>
            {
                PointerRelay relay = go.AddComponent<PointerRelay>();
                relay.Enter = () => ShowHelp(option.Owner, option);
                relay.Exit = () => ShowHelp(selectedFeature, null);
                if (option.Kind == OptionKind.Toggle)
                {
                    // A click on the label toggles too, as in the game's own option lists.
                    relay.Click = () => SetToggle(control, !option.GetBool(model.Working));
                }
                if (!showHelpPane)
                {
                    PUIElements.SetToolTip(go, option.Help);
                }
                control.Row = go;
                control.Group = go.AddComponent<CanvasGroup>();
                control.DlcMissing = !OptionsDlc.Usable(option.Dlc);
            });
            if (option.Dlc != FeatureDlc.None)
            {
                control.DlcNote = string.Format(T.RowDlcFormat, string.Format(T.ChipDlcFormat, OptionsDlc.Names(option.Dlc)));
            }
            return row;
        }

        private PLabel UndoButton(Control control)
        {
            return new PLabel("Undo")
            {
                Sprite = OptionsIcons.ForTab(OptionsIcons.Undo, out _),
                SpriteSize = new Vector2(16f, 16f),
                ToolTip = T.UndoTooltip,
                Margin = new RectOffset(6, 6, 6, 6),
            }.AddOnRealize(go =>
            {
                control.Undo = go;
                go.AddComponent<PointerRelay>().Click = () => Guard("Undo", () =>
                {
                    control.Option.Set(model.Working, control.Option.Default);
                    OnValueChanged(control.Card, control.Option);
                });
            });
        }

        private void AddNumberControls(PPanel row, Control control)
        {
            OptionEntry option = control.Option;
            if (option.HasLimit)
            {
                row.AddChild(new PSliderSingle("Slider")
                {
                    MinValue = 0f,
                    MaxValue = 1f,
                    InitialValue = option.ToSlider(option.GetNumber(model.Working)),
                    PreferredLength = SliderLength,
                    OnValueChanged = (source, position) => Guard("Slider", () => OnSlider(control, position)),
                }.AddOnRealize(go =>
                {
                    control.Slider = go.GetComponent<KSlider>();
                    if (option.GameValue != null)
                    {
                        AddGameMark(go, option.ToSlider(Convert.ToDouble(option.GameValue, CultureInfo.InvariantCulture)));
                    }
                }));
            }
            PTextField value = Field("Value", option.FormatNumber(option.GetNumber(model.Working)), 64f, 12, TextAlignmentOptions.Right,
                text => Guard("Value", () => OnTyped(control, text)));
            value.Type = option.IsInteger ? PTextField.FieldType.Integer : PTextField.FieldType.Float;
            row.AddChild(value.AddOnRealize(go => control.Field = go.GetComponent<TMP_InputField>()));
            row.AddChild(new PLabel("Unit") { Text = option.Unit, TextStyle = unitStyle, TextAlignment = TextAnchor.MiddleLeft }
                .AddOnRealize(go => go.SetMinUISize(new Vector2(UnitWidth, 0f))));
        }

        /// <summary>A thin mark across the slider at the base game's value, drawn under the handle.</summary>
        private static void AddGameMark(GameObject slider, float position)
        {
            GameObject mark = new GameObject("GameValue", typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)mark.transform;
            rect.SetParent(slider.transform, false);
            rect.anchorMin = new Vector2(position, 0f);
            rect.anchorMax = new Vector2(position, 1f);
            rect.sizeDelta = new Vector2(2f, 6f);
            mark.GetComponent<Image>().color = GameMarkColour;
            mark.GetComponent<Image>().raycastTarget = false;
            Transform handle = slider.transform.Find("Handle Slide Area");
            rect.SetSiblingIndex(handle != null ? handle.GetSiblingIndex() : slider.transform.childCount - 1);
        }

        /// <summary>
        /// A text field in the window's dark look: light text in a dark well with a quiet border, like the game's own
        /// search boxes, instead of PLib's default white box.
        /// </summary>
        private static PTextField Field(string name, string text, float minWidth, int maxLength, TextAlignmentOptions alignment, Action<string> changed)
        {
            return new PTextField(name)
            {
                Text = text,
                MinWidth = (int)minWidth,
                MaxLength = maxLength,
                TextAlignment = alignment,
                TextStyle = fieldStyle,
                PlaceholderStyle = placeholderStyle,
                BackColor = UiPalette.Well,
                OnTextChanged = changed == null ? null : (PUIDelegates.OnTextChanged)((source, typed) => changed(typed)),
            }.AddOnRealize(go =>
            {
                if (go.TryGetComponent(out Image border))
                {
                    border.color = IconPlateColour;
                }
                if (go.TryGetComponent(out TMP_InputField input))
                {
                    // TMP's default caret is dark grey, unseen on the dark well.
                    input.customCaretColor = true;
                    input.caretColor = Color.white;
                }
            });
        }

        private PPanel SegmentSpec(Control control)
        {
            OptionEntry option = control.Option;
            int chars = 0;
            foreach (ChoiceValue choice in option.Choices)
            {
                chars += choice.Title.Length;
            }
            PPanel segments = new PPanel("Choices")
            {
                Direction = chars > SegmentRowChars ? PanelDirection.Vertical : PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 3,
            };
            foreach (ChoiceValue choice in option.Choices)
            {
                ChoiceValue captured = choice;
                segments.AddChild(new PButton("Choice")
                {
                    Text = choice.Title,
                    ToolTip = choice.Tooltip,
                    TextStyle = labelStyle,
                    FlexSize = Vector2.right,
                    TextAlignment = TextAnchor.MiddleLeft,
                    Margin = new RectOffset(9, 9, 4, 4),
                    Color = PUITuning.Colors.ButtonBlueStyle,
                    OnClick = _ => Guard("Choice", () =>
                    {
                        option.Set(model.Working, captured.Value);
                        OnValueChanged(control.Card, option);
                    }),
                }.AddOnRealize(go => control.Segments.Add(new KeyValuePair<object, GameObject>(captured.Value, go))));
            }
            return segments;
        }

        // ---- Edits -------------------------------------------------------------------------------------

        private void SetToggle(Control control, bool on)
        {
            control.Option.Set(model.Working, on);
            OnValueChanged(control.Card, control.Option);
        }

        private void OnSlider(Control control, float position)
        {
            OptionEntry option = control.Option;
            option.SetNumber(model.Working, option.RoundSliderValue(option.FromSlider(position)));
            OnValueChanged(control.Card, option);
        }

        private void OnTyped(Control control, string text)
        {
            OptionEntry option = control.Option;
            if (double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                option.SetNumber(model.Working, value);
            }
            // Shows the stored value: clamped, rounded, or the old one after text that is not a number.
            OnValueChanged(control.Card, option);
        }

        /// <summary>After any edit: the card, the tab counts and the status line follow. Cards do not move between
        /// tabs until another tab is chosen, so nothing jumps under the cursor.</summary>
        private void OnValueChanged(Card card, OptionEntry option)
        {
            if (card != null)
            {
                RefreshCard(card);
            }
            RefreshCounts();
            RefreshStatus();
            if (option != null && helpShown == option)
            {
                ShowHelp(option.Owner, option);
            }
        }

        private void SetSwitches(FeatureEntry entry, bool on)
        {
            foreach (OptionEntry change in entry.Switches)
            {
                change.Set(model.Working, on);
            }
        }

        private void SetAllShown(bool on)
        {
            foreach (Card card in cards)
            {
                if (card.Root != null && card.Root.activeSelf && card.Entry.Switches.Count > 0)
                {
                    SetSwitches(card.Entry, on);
                    RefreshCard(card);
                }
            }
            RefreshCounts();
            RefreshStatus();
        }

        private void ResetAll()
        {
            model.ResetToDefaults();
            foreach (Card card in cards)
            {
                RefreshCard(card);
            }
            RefreshCounts();
            RefreshStatus();
        }

        // ---- Refreshing ----------------------------------------------------------------------------------

        private void RefreshCard(Card card)
        {
            FeatureEntry entry = card.Entry;
            Options working = model.Working;
            bool wanted = entry.IsWanted(working);
            bool layoutChanged = false;
            // Those of news that was listed again are gone.
            card.Titles.RemoveAll(title => title == null);
            card.Checks.RemoveAll(check => check == null);
            foreach (LocText title in card.Titles)
            {
                title.color = wanted ? Color.white : UiPalette.Dim;
            }
            bool all = entry.Switches.Count > 0 && entry.SwitchesOn(working) == entry.Switches.Count;
            foreach (GameObject check in card.Checks)
            {
                PCheckBox.SetCheckState(check, all ? PCheckBox.STATE_CHECKED : wanted ? PCheckBox.STATE_PARTIAL : PCheckBox.STATE_UNCHECKED);
            }
            bool changed = entry.IsChanged(working);
            layoutChanged |= SetActive(card.ChangedChip, changed);
            bool differs = entry.DiffersFromDefaults(working);
            layoutChanged |= SetActive(card.Reset, differs || card.Expanded);
            if (card.Reset != null && card.Reset.TryGetComponent(out CanvasGroup reset))
            {
                reset.alpha = differs ? 1f : GreyedAlpha;
                reset.interactable = differs;
            }
            if (entry.HasSeveralChanges && card.Summary != null)
            {
                card.Summary.SetText(string.Format(T.ChangesFormat, entry.Switches.Count, entry.SwitchesOn(working)));
            }
            layoutChanged |= SetActive(card.SwitchedOnChip, entry.IsSwitchedOn(working));
            layoutChanged |= SetActive(card.SwitchedOffChip, entry.IsSwitchedOff(working));
            bool enabled = entry.Master == null || entry.Master.GetBool(working);
            if (card.OptionsGroup != null)
            {
                // One grey only: a card greyed for its content is not greyed again for being off, and a row greyed
                // for its content not again inside a card that is off.
                card.OptionsGroup.alpha = enabled || card.DlcMissing ? 1f : GreyedAlpha;
                card.OptionsGroup.blocksRaycasts = enabled;
            }
            foreach (Control control in card.Controls)
            {
                bool inEffect = control.Option.InEffect(working);
                if (control.Group != null)
                {
                    control.Group.alpha = enabled && !card.DlcMissing && (!inEffect || control.DlcMissing) ? GreyedAlpha : 1f;
                    control.Group.blocksRaycasts = inEffect;
                }
                layoutChanged |= RefreshControl(control);
            }
            if (layoutChanged)
            {
                Relayout();
            }
        }

        /// <summary>Returns whether the row's layout changed.</summary>
        private bool RefreshControl(Control control)
        {
            OptionEntry option = control.Option;
            object value = option.Get(model.Working);
            bool changed = option.IsChanged(model.Working);
            if (control.Label != null)
            {
                string aside = (changed ? "  " + string.Format(T.ChangedDefaultFormat, option.FormatValue(option.Default)) : string.Empty) + control.DlcNote;
                control.Label.SetText(option.Label + (option.RestartRequired && !option.IsChange ? T.NeedsRestartMark : string.Empty)
                    + (aside.Length > 0 ? "<size=85%><color=#" + AsideColour + ">" + aside + "</color></size>" : string.Empty));
            }
            if (control.Edge != null)
            {
                control.Edge.enabled = changed;
            }
            bool layoutChanged = SetActive(control.Undo, changed);
            switch (option.Kind)
            {
                case OptionKind.Toggle:
                    if (control.Check != null)
                    {
                        PCheckBox.SetCheckState(control.Check, value is bool on && on ? PCheckBox.STATE_CHECKED : PCheckBox.STATE_UNCHECKED);
                    }
                    break;
                case OptionKind.Number:
                    double number = option.GetNumber(model.Working);
                    if (control.Slider != null)
                    {
                        control.Slider.SetValueWithoutNotify(option.ToSlider(number));
                    }
                    if (control.Field != null && !control.Field.isFocused)
                    {
                        control.Field.SetTextWithoutNotify(option.FormatNumber(number));
                    }
                    break;
                case OptionKind.Choice:
                    foreach (KeyValuePair<object, GameObject> segment in control.Segments)
                    {
                        SetButtonStyle(segment.Value, Equals(segment.Key, value));
                    }
                    break;
                case OptionKind.Text:
                    if (control.Field != null && !control.Field.isFocused)
                    {
                        control.Field.SetTextWithoutNotify(value as string ?? string.Empty);
                    }
                    break;
            }
            return layoutChanged;
        }

        private static bool SetActive(GameObject go, bool active)
        {
            if (go == null || go.activeSelf == active)
            {
                return false;
            }
            go.SetActive(active);
            return true;
        }

        private static void SetButtonStyle(GameObject button, bool selected)
        {
            if (button != null && button.TryGetComponent(out KImage image))
            {
                image.colorStyleSetting = selected ? PUITuning.Colors.ButtonPinkStyle : PUITuning.Colors.ButtonBlueStyle;
                image.ApplyColorStyleSetting();
            }
        }

        private void RefreshCounts()
        {
            Options working = model.Working;
            foreach (Tab tab in tabs)
            {
                if (tab.Button == null || tab.IsNews)
                {
                    continue;
                }
                int on = 0;
                foreach (Card card in tab.Cards)
                {
                    if (card.Entry.IsWanted(working))
                    {
                        on++;
                    }
                }
                string text = string.Format(T.TabCountFormat, on, tab.Cards.Count);
                if (text != tab.LastText && tab.Count != null)
                {
                    tab.LastText = text;
                    tab.Count.SetText(text);
                }
            }
            RefreshFilterCounts();
        }

        /// <summary>The Filter button and the labels in use, and in the open panel each label's count over the tab or the
        /// search, from the settings as they are now.</summary>
        private void RefreshFilterCounts()
        {
            int picked = 0;
            foreach (OptionsLabel label in OptionsLabels.All)
            {
                bool on = (filter & label) != 0;
                if (on)
                {
                    picked++;
                }
                if (inUseChips.TryGetValue(label, out GameObject chip))
                {
                    SetActive(chip, on && !NewsShown);
                }
            }
            SetActive(clearButton, picked > 0 && !NewsShown);
            SetActive(filterButton, !NewsShown);
            if (filterButtonText != null)
            {
                filterButtonText.SetText(picked > 0 ? string.Format(T.FilterCountFormat, T.Filter, picked) : (string)T.Filter);
            }
            if (filterPanel == null || !filterPanel.activeSelf)
            {
                return;
            }
            Options working = model.Working;
            labelCounts.Clear();
            foreach (Card card in cards)
            {
                if (!InScope(card))
                {
                    continue;
                }
                OptionsLabel labels = OptionsLabels.Of(card.Entry, working);
                foreach (OptionsLabel label in OptionsLabels.All)
                {
                    if ((labels & label) != 0)
                    {
                        labelCounts.TryGetValue(label, out int count);
                        labelCounts[label] = count + 1;
                    }
                }
            }
            foreach (OptionsLabel label in OptionsLabels.All)
            {
                if (!panelButtons.TryGetValue(label, out GameObject button))
                {
                    continue;
                }
                labelCounts.TryGetValue(label, out int count);
                panelTexts[label].SetText(string.Format(T.FilterCountFormat, OptionsLabels.Name(label), count));
                bool isPicked = (filter & label) != 0;
                if (button.TryGetComponent(out KImage image))
                {
                    Color colour = OptionsLabels.Colour(label);
                    image.colorStyleSetting = LabelStyle(isPicked ? colour : Unpicked(colour));
                    image.ApplyColorStyleSetting();
                }
                if (button.TryGetComponent(out Outline outline))
                {
                    outline.enabled = isPicked;
                }
            }
        }

        private void RefreshStatus()
        {
            if (status == null)
            {
                return;
            }
            int pending = model.PendingCount();
            if (pending == 0)
            {
                status.SetText(T.StatusNone);
                return;
            }
            StringBuilder text = new StringBuilder(pending == 1 ? T.StatusOneChange : string.Format(T.StatusChangesFormat, pending));
            model.PendingRestart(restartScratch);
            if (restartScratch.Count == 0)
            {
                text.Append(T.StatusNoRestart);
            }
            else
            {
                StringBuilder names = new StringBuilder();
                foreach (FeatureEntry entry in restartScratch)
                {
                    if (names.Length > 0)
                    {
                        names.Append(T.NameJoin);
                    }
                    names.Append(entry.Title);
                }
                text.AppendFormat(T.StatusRestartFormat, names);
            }
            status.SetText(text.ToString());
        }

        // ---- Tabs and search -----------------------------------------------------------------------------

        private void SelectTab(Tab tab)
        {
            currentTab = tab;
            // What is pointed at may read differently in another tab.
            helpShown = null;
            newsOf = null;
            if (tab.IsNews)
            {
                newsSeen = true;
                selectedFeature = null;
            }
            foreach (Tab other in tabs)
            {
                SetButtonStyle(other.Button, other == tab);
            }
            if (query.Length > 0 && search != null)
            {
                // Choosing a tab ends the search; the field's change event filters again.
                search.text = string.Empty;
            }
            ApplyFilter();
            if (selectedFeature == null)
            {
                ShowHelp(null, null);
            }
        }

        private void OnSearch(string text)
        {
            query = (text ?? string.Empty).Trim().ToLowerInvariant();
            ApplyFilter();
        }

        /// <summary>Saves the choice at once (a view setting, apart from Apply and Cancel) and lists again.</summary>
        private void SetFilter(OptionsLabel chosen)
        {
            filter = chosen;
            model.Working.OptionsFilterLabels = chosen;
            if (Options.Instance.OptionsFilterLabels != chosen)
            {
                Options.Instance.OptionsFilterLabels = chosen;
                POptions.WriteSettings(Options.Instance);
            }
            ApplyFilter();
        }

        /// <summary>Lists the cards of the tab or the search that carry every label picked, from the settings as they are
        /// now: an edit moves no card until the filter, the tab or the search changes.</summary>
        private void ApplyFilter()
        {
            RefreshNews();
            if (NewsShown)
            {
                RefreshFilterCounts();
                ScrollToTop();
                return;
            }
            Options working = model.Working;
            int found = 0;
            int shown = 0;
            foreach (Card card in cards)
            {
                bool inScope = InScope(card);
                bool visible = false;
                if (inScope)
                {
                    found++;
                    OptionsLabel labels = OptionsLabels.Of(card.Entry, working);
                    visible = (labels & filter) == filter;
                }
                SetActive(card.Root, visible);
                if (visible)
                {
                    shown++;
                }
            }
            if (heading != null)
            {
                heading.SetText(query.Length > 0
                    ? (shown < found ? string.Format(T.HeadingSearchFiltered, query, shown, found) : string.Format(T.HeadingSearch, query, shown))
                    : shown < found ? string.Format(T.ShownFormat, shown, found) : currentTab.Name);
            }
            SetActive(emptyNote, shown == 0);
            if (emptyText != null && shown == 0)
            {
                emptyText.SetText(found > 0 ? (string)T.EmptyFiltered : (string)T.EmptySearch);
            }
            RefreshFilterCounts();
            ScrollToTop();
        }

        private void ScrollToTop()
        {
            if (cardScroll != null)
            {
                cardScroll.verticalNormalizedPosition = 1f;
            }
            Relayout();
        }

        private bool InScope(Card card)
        {
            if (query.Length > 0)
            {
                return card.Entry.SearchText.Contains(query);
            }
            return currentTab.Lists(card.Entry);
        }

        private void HeaderHover(Card card, bool over)
        {
            if (card.HeaderImage != null)
            {
                card.HeaderImage.color = over ? CardHoverColour : CardColour;
            }
            ShowHelp(over ? card.Entry : selectedFeature, null);
        }

        private void Relayout()
        {
            if (cardList != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)cardList.transform);
            }
        }

        // ---- Help pane ------------------------------------------------------------------------------------

        /// <summary>Shows a setting, a feature, or (both null) the general help. Hovering shows what is under the
        /// cursor; leaving it goes back to the feature last clicked.</summary>
        private void ShowHelp(FeatureEntry entry, OptionEntry option)
        {
            if (helpContent == null)
            {
                return;
            }
            object target = (object)option ?? entry;
            if (target != null && target == helpShown && option == null)
            {
                return;
            }
            helpShown = target;
            Sprite picture = null;
            FillHistory(helpHistory, option == null && !NewsShown ? entry : null);
            if (entry == null && NewsShown)
            {
                helpTitle.SetText(currentTab.Name);
                helpSubtitle.SetText(" ");
                helpBody.SetText(news.Any ? T.HelpNewsText : T.HelpNewsIdleText);
                helpNote.SetText(" ");
            }
            else if (entry == null && currentTab != null && currentTab.IsStage)
            {
                helpTitle.SetText(currentTab.Name);
                helpSubtitle.SetText(" ");
                helpBody.SetText(currentTab.Stage == FeatureStage.Alpha ? T.HelpAlphaText : T.HelpBetaText);
                helpNote.SetText(" ");
            }
            else if (entry == null)
            {
                helpTitle.SetText(T.HelpIdleTitle);
                helpSubtitle.SetText(" ");
                helpBody.SetText(T.HelpIdleText);
                helpNote.SetText(" ");
            }
            else if (option == null)
            {
                helpTitle.SetText(entry.Title);
                helpSubtitle.SetText(T.CategoryName(entry.Category));
                helpBody.SetText(string.IsNullOrEmpty(entry.Help) ? entry.Summary : entry.Help);
                helpNote.SetText(FeatureNote(entry));
                picture = Preview(entry.Id);
            }
            else
            {
                helpTitle.SetText(option.Label);
                helpSubtitle.SetText(entry.Title);
                helpBody.SetText(string.IsNullOrEmpty(option.Help) ? option.Title : option.Help);
                helpNote.SetText(OptionNote(option));
            }
            helpImage.sprite = picture;
            helpImageBox.SetActive(picture != null);
            if (helpScroll != null)
            {
                helpScroll.verticalNormalizedPosition = 1f;
            }
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)helpContent.transform);
        }

        private void ShowBaseGame(FeatureEntry entry, string note)
        {
            if (helpContent == null)
            {
                return;
            }
            helpShown = null;
            FillHistory(helpHistory, null);
            helpTitle.SetText(entry.Title);
            helpSubtitle.SetText(T.BaseGameHeading);
            helpBody.SetText(note);
            helpNote.SetText(" ");
            helpImage.sprite = null;
            helpImageBox.SetActive(false);
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)helpContent.transform);
        }

        /// <summary>Under a feature's help: its stage when not stable, content it needs that is missing here, the restart
        /// note, and who had the idea when it comes from a Workshop mod.</summary>
        private static string FeatureNote(FeatureEntry entry)
        {
            StringBuilder note = new StringBuilder();
            if (entry.Stage != FeatureStage.Stable)
            {
                note.Append(entry.Stage == FeatureStage.Alpha ? T.HelpAlphaNote : T.HelpBetaNote);
            }
            if (!OptionsDlc.Usable(entry.Dlc))
            {
                AppendLine(note, string.Format(T.DlcNoteFormat, string.Format(T.ChipDlcFormat, OptionsDlc.Names(entry.Dlc)), OptionsDlc.Missing()));
            }
            if (entry.RestartRequired)
            {
                AppendLine(note, T.ChipRestartTooltip);
            }
            foreach (FeatureEntry change in entry.Changes)
            {
                if (!string.IsNullOrEmpty(change.Info?.IdeaBy))
                {
                    AppendLine(note, string.Format(T.HelpIdeaFrom, change.Info.IdeaBy, change.Info.IdeaMod));
                }
            }
            return note.Length > 0 ? note.ToString() : " ";
        }

        private static void AppendLine(StringBuilder note, string line)
        {
            if (note.Length > 0)
            {
                note.Append('\n');
            }
            note.Append(line);
        }

        private string OptionNote(OptionEntry option)
        {
            StringBuilder note = new StringBuilder(string.Format(T.DefaultFormat, option.FormatValue(option.Default)));
            note.Append('.');
            if (option.GameValue != null)
            {
                note.Append(' ').AppendFormat(T.BaseGameFormat, option.FormatValue(option.GameValue));
            }
            if (option.Kind == OptionKind.Number && option.HasLimit)
            {
                note.Append(' ').AppendFormat(T.RangeFormat, option.FormatNumber(option.Min), option.FormatNumber(option.Max));
                if (option.Logarithmic)
                {
                    note.Append(T.LogScaleNote);
                }
            }
            if (option.IsChange && option.Stage != FeatureStage.Stable)
            {
                note.Append(' ').Append(option.Stage == FeatureStage.Alpha ? T.HelpAlphaNote : T.HelpBetaNote);
            }
            if (option.RestartRequired)
            {
                note.Append(' ').Append(T.HelpNeedsRestart);
            }
            if (option.Dlc != FeatureDlc.None)
            {
                string only = string.Format(T.ChipDlcFormat, OptionsDlc.Names(option.Dlc));
                note.Append('\n').Append(OptionsDlc.Usable(option.Dlc) ? only : string.Format(T.DlcNoteFormat, only, OptionsDlc.Missing()));
            }
            return note.ToString();
        }

        /// <summary>previews\&lt;FeatureId&gt;.png next to the DLL, loaded once per window; none is no error.</summary>
        private Sprite Preview(string id)
        {
            if (previewDir == null)
            {
                return null;
            }
            if (previews.TryGetValue(id, out Sprite cached))
            {
                return cached;
            }
            Sprite sprite = null;
            try
            {
                string path = Path.Combine(previewDir, id + ".png");
                if (File.Exists(path))
                {
                    sprite = PUIUtils.LoadSpriteFile(path);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreen.Preview." + id, e);
            }
            previews[id] = sprite;
            return sprite;
        }

        private void DestroyPreviews()
        {
            foreach (Sprite sprite in previews.Values)
            {
                if (sprite != null)
                {
                    UnityEngine.Object.Destroy(sprite.texture);
                    UnityEngine.Object.Destroy(sprite);
                }
            }
            previews.Clear();
        }

        // ---- Steam Deck interface --------------------------------------------------------------------------

        /// <summary>The window as the Deck's buttons see it, when <paramref name="top"/> is its screen; else null.</summary>
        internal static IDeckWindow DeckWindow(KScreen top) => IsOpen && current.screen == top ? current : null;

        Component IDeckWindow.DeckRoot => screen;

        bool IDeckWindow.DeckBack()
        {
            if (query.Length > 0)
            {
                search.text = string.Empty;
                return true;
            }
            if (newsOf != null)
            {
                ShowNews(newsAll, null);
                return true;
            }
            return false;
        }

        void IDeckWindow.DeckClose() => screen.Deactivate();

        /// <summary>To the tab above or below.</summary>
        bool IDeckWindow.DeckBumper(bool next)
        {
            int index = tabs.IndexOf(currentTab) + (next ? 1 : -1);
            if (index < 0 || index >= tabs.Count)
            {
                return false;
            }
            SelectTab(tabs[index]);
            return true;
        }

        Component IDeckWindow.DeckBumperTarget => cardScroll;

        bool IDeckWindow.DeckShortcut(bool y) => false;

        // ---- Closing ---------------------------------------------------------------------------------------

        private void Closed(string key)
        {
            current = null;
            KScreen closing = screen;
            screen = null;
            if (closing != null)
            {
                // As a KModalScreen does when it closes: a pause menu that opened this window shows itself again.
                Guard("Close", () => closing.Trigger((int)GameHashes.Close));
            }
            Guard("News", ForgetNews);
            bool restart = false;
            try
            {
                if (key == KeyApply)
                {
                    restart = model.Apply();
                }
            }
            catch (Exception e)
            {
                Log.Warn("options screen: applying the options failed: " + e);
            }
            DestroyPreviews();
            Guard("ModsScreenDot", ModsScreenDot.Refresh);
            if (restart)
            {
                PromptForRestart(inGame, parent);
            }
        }

        /// <summary>The prompt PLib's options dialog shows; in a colony it also says that the colony is not saved.</summary>
        private static void PromptForRestart(bool inGame, GameObject parent)
        {
            string message = (string)PLibStrings.RESTART_REQUIRED + (inGame ? T.RestartInGameWarning : string.Empty);
            PUIElements.ShowConfirmDialog(parent, message, SaveAndRestart, null, PLibStrings.RESTART_OK, PLibStrings.RESTART_CANCEL);
        }

        private static void SaveAndRestart()
        {
            PGameUtils.SaveMods();
            App.instance.Restart();
        }

        private static void Guard(string what, System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.WarnOnce("OptionsScreen." + what, e);
            }
        }

        /// <summary>A picture that keeps its aspect inside a box of fixed height and the width it is given.</summary>
        private sealed class ImageBox : IUIComponent
        {
            private readonly float height;

            public ImageBox(string name, float height)
            {
                Name = name;
                this.height = height;
            }

            public string Name { get; }

            public event PUIDelegates.OnRealize OnRealize;

            public ImageBox AddOnRealize(PUIDelegates.OnRealize onRealize)
            {
                OnRealize += onRealize;
                return this;
            }

            public GameObject Build()
            {
                GameObject go = PUIElements.CreateUI(null, Name);
                Image image = go.AddComponent<Image>();
                image.preserveAspect = true;
                image.raycastTarget = false;
                LayoutElement layout = go.AddComponent<LayoutElement>();
                layout.minWidth = 0f;
                layout.preferredWidth = height;
                layout.flexibleWidth = 1f;
                layout.minHeight = height;
                layout.preferredHeight = height;
                OnRealize?.Invoke(go);
                return go;
            }
        }
    }
}
