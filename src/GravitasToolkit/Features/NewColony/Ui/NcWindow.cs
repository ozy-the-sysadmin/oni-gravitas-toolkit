using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using PeterHan.PLib.UI;
using ProcGen;
using GravitasToolkit.Core;
using GravitasToolkit.Core.Ui;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>Registered as <see cref="NewColonyFeature.Window"/>: opens the New colony window.</summary>
    internal sealed class NewColonyWindow : IColonySetupWindow
    {
        public void Open(IColonySetupService service, ColonySetup setup)
        {
            NcWindow.Show(service, setup);
        }
    }

    /// <summary>What the overview shows, computed once per change (never per frame).</summary>
    internal sealed class NcView
    {
        public ColonySetup Setup;
        public string[] Names;
        public int[] Group;
        public Sprite[] Meteors;
        public string[] MeteorTips;
        public string[] RemoveTips;
        public List<KeyValuePair<Sprite, string>>[] LandmarkIcons;
        public readonly Dictionary<string, TraitInfo> TraitInfos = new Dictionary<string, TraitInfo>();
        public readonly Dictionary<string, SeasonInfo> SeasonInfos = new Dictionary<string, SeasonInfo>();
        public readonly Dictionary<string, LandmarkInfo> LandmarkInfos = new Dictionary<string, LandmarkInfo>();
        public List<SetupProblem> Problems = new List<SetupProblem>();
        public int Changes;
        public bool HasError;
        public int TeleporterFar = -1;
        public bool TeleportersOn = true;
        public bool ShowersOff;
    }

    /// <summary>
    /// The New colony window: toolbar, starmap, asteroid list, footer, message band.
    /// It edits its own <see cref="ColonySetup"/>; every edit is one undo step (<see cref="ColonySetupHistory"/>), then
    /// the service refreshes the setup and the window redraws what changed. Modals edit a draft and apply it as one step.
    /// Lives under the front end's canvas as a modal KScreen; destroyed when closed.
    /// </summary>
    internal sealed class NcWindow : KScreen
    {
        public const float WinW = 916f;
        public const float WinH = 616f;
        private const float ToolY = 28f;
        private const float ToolH = 44f;
        private const float ContentY = 80f;
        private const float FootH = 46f;
        private const float MapW = 578f;

        /// <summary>The open window, or null.</summary>
        public static NcWindow Current { get; private set; }

        /// <summary>"Seed and asteroids" roll mode, kept for the session.</summary>
        public static bool RollAsteroids;

        public IColonySetupService Service { get; private set; }
        public ColonySetup Setup { get; private set; }
        public NcView View { get; private set; }
        public readonly ColonySetupHistory History = new ColonySetupHistory();
        public readonly System.Random Random = new System.Random();
        public Camera Cam { get; private set; }
        public bool ObjectHovered { get; set; }

        private RectTransform layerRoot;
        private RectTransform stage;
        private RectTransform window;
        private LocText titleSub;
        public NcStarmap Map { get; private set; }
        public NcList List { get; private set; }
        public UiSheet Modal { get; private set; }
        public UiMenu Menu { get; private set; }
        public UiPopover Popover { get; private set; }
        public NcCards Cards { get; private set; }
        public NcPanels Panels { get; private set; }

        // Toolbar.
        public UiButton UndoButton { get; private set; }
        public UiButton RedoButton { get; private set; }
        public TMP_InputField SeedField { get; private set; }
        private Image seedBorder;
        public UiButton RollButton { get; private set; }
        private UiButton rollCaret;
        private RectTransform radiusWell;
        public UiSlider RadiusSlider { get; private set; }
        private LocText radiusValue;
        private int radiusMin = -1;
        private int radiusMax = -1;
        private int radiusOwn = -1;
        private ColonySetup radiusBefore;
        public UiButton NewSetButton { get; private set; }
        public UiButton StoryButton { get; private set; }
        private LocText storyCount;
        public UiButton PoiButton { get; private set; }
        private LocText poiCount;
        public UiButton MoreButton { get; private set; }
        private RectTransform radiusGroup;

        // Footer.
        public UiSegments StyleSwitch { get; private set; }
        public UiButton SettingsButton { get; private set; }
        private LocText settingsValue;
        public UiButton ContentButton { get; private set; }
        private LocText contentValue;
        private LocText changesText;
        public UiButton ResetButton { get; private set; }
        public UiButton StartButton { get; private set; }
        public UiButton AddButton { get; private set; }
        public UiButton AddRandomButton { get; private set; }

        // Message band.
        private RectTransform band;
        private Image bandIcon;
        private LocText bandText;
        private UiButton bandAction;
        private System.Action bandActionCallback;
        private string transient;
        private string transientActionLabel;
        private System.Action transientAction;
        private string transientDetail;
        private UiInline bandHelp;
        private string bandDetail;
        private string dismissedKey;
        private string bandKey;

        /// <summary>0 default, 1 pointing hand, 2 grabbing hand.</summary>
        private int cursorState;

        /// <summary>The cursor the window has set (tests).</summary>
        public int CursorState => cursorState;
        private bool spacedOut;

        // ------------------------------------------------------------------------------------------------
        // Opening and closing
        // ------------------------------------------------------------------------------------------------

        public static void Show(IColonySetupService service, ColonySetup setup)
        {
            if (service == null || setup == null)
            {
                return;
            }
            Current?.Close();
            GameObject parent = PDialog.GetParentObject();
            if (parent == null)
            {
                return;
            }
            RectTransform root = UiKit.Fill(parent.transform, "GravitasToolkitNewColony");
            // Under the front end's manager as PLib's dialogs are (so tooltip canvases stay above); if that object has no
            // size of its own, cover the canvas explicitly.
            Canvas host = parent.GetComponentInParent<Canvas>();
            RectTransform parentRt = parent.transform as RectTransform;
            if (host != null && (parentRt == null || parentRt.rect.width < 10f || parentRt.rect.height < 10f))
            {
                Rect canvasRect = ((RectTransform)host.rootCanvas.transform).rect;
                root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = canvasRect.size;
                root.position = host.rootCanvas.transform.position;
            }
            UiKit.Image(root, UiPalette.Veil, null, true);
            NcWindow screen = root.gameObject.AddComponent<NcWindow>();
            Current = screen;
            try
            {
                screen.Init(service, setup, root);
                screen.ConsumeMouseScroll = true;
                screen.Activate();
            }
            catch (Exception e)
            {
                Log.Warn("NewColony: the window could not be built: " + e);
                Current = null;
                UnityEngine.Object.Destroy(root.gameObject);
                // The game's own screens, so New Game still works.
                service.UseGameScreens();
            }
        }

        public override float GetSortKey() => 100f;

        public override bool IsModal() => true;

        private void Init(IColonySetupService service, ColonySetup setup, RectTransform root)
        {
            Service = service;
            Setup = setup;
            layerRoot = root;
            Canvas canvas = root.GetComponentInParent<Canvas>();
            canvas = canvas != null ? canvas.rootCanvas : null;
            Cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            spacedOut = DlcManager.FeatureClusterSpaceEnabled();
            stage = UiStage.Create(root, "Stage");
            Modal = UiSheet.Create(root, "Modal", true);
            Menu = UiMenu.Create(root, true);
            Popover = UiPopover.Create(root, true);
            window = UiKit.Rect(stage, "Window");
            UiKit.Place(window, (UiStage.Width(stage) - WinW) / 2f, (UiStage.Height - WinH) / 2f, WinW, WinH);
            UiKit.Image(window, UiPalette.Border, UiGlyphs.Rounded, true);
            RectTransform inner = UiKit.Fill(window, "Inner", 1f, 1f, 1f, 1f);
            UiKit.Image(inner, UiPalette.Win, UiGlyphs.Rounded, true);
            BuildTitle(inner);
            BuildToolbar(inner);
            float contentH = WinH - ContentY - FootH - 8f;
            Map = NcStarmap.Create(this, inner, 8f, ContentY, MapW, contentH);
            BuildBand(Map.transform as RectTransform);
            BuildListPanel(inner, 8f + MapW + 4f, ContentY, WinW - MapW - 22f, contentH);
            BuildFooter(inner);
            Cards = new NcCards(this);
            Panels = new NcPanels(this);
            root.gameObject.AddComponent<UiResize>().Changed = Refit;
            // Only a generation that reported an error is a failure; a start left at Duplicant selection just reopens on its setup.
            if (service.LastStartFailed && service.LastFailure != null)
            {
                transient = T.LastStartFailed;
                transientDetail = service.LastFailure;
            }
            Redraw();
        }

        internal void Refit()
        {
            UiStage.Fit(stage);
            UiKit.Place(window, (UiStage.Width(stage) - WinW) / 2f, (UiStage.Height - WinH) / 2f, WinW, WinH);
            Modal?.Refit();
            Menu?.Refit();
            Popover?.Refit();
        }

        /// <summary>Closes without starting (Cancel, ✕, Esc).</summary>
        public void Close()
        {
            SetCursor(false);
            if (Current == this)
            {
                Current = null;
            }
            if (isActive)
            {
                Deactivate();
            }
            else if (this != null)
            {
                Destroy(gameObject);
            }
        }

        protected override void OnDeactivate()
        {
            SetCursor(false);
            if (Current == this)
            {
                Current = null;
            }
            base.OnDeactivate();
        }

        // ------------------------------------------------------------------------------------------------
        // Building
        // ------------------------------------------------------------------------------------------------

        private void BuildTitle(RectTransform inner)
        {
            RectTransform bar = UiKit.Rect(inner, "Title");
            UiKit.Place(bar, 0f, 0f, WinW - 2f, 28f);
            UiKit.Image(bar, UiPalette.Pink);
            LocText title = UiKit.Text(bar, "Text", ((string)T.Title).ToUpperInvariant(), UiText.Head(16, UiPalette.Text, true), TextAlignmentOptions.MidlineRight);
            titleSub = UiKit.Text(bar, "Sub", "", UiText.Body(12, UiPalette.Soft, true));
            float tw = UiText.Width(title);
            UiKit.Place(title.rectTransform, (WinW - tw) / 2f - 40f, 0f, tw, 28f);
            UiKit.Place(titleSub.rectTransform, (WinW - tw) / 2f - 40f + tw + 8f, 0f, 260f, 28f);
            // No ✕: the footer's Cancel (and Esc) close the window (a Cancel makes the cross redundant).
        }

        private static void Separator(Transform parent, float x)
        {
            UiKit.Rule(parent, "Sep", x, ToolY + 12f, 1f, 20f, UiPalette.Separator);
        }

        private void BuildToolbar(RectTransform inner)
        {
            RectTransform bar = UiKit.Rect(inner, "Toolbar");
            UiKit.Place(bar, 0f, ToolY, WinW - 2f, ToolH);
            UiKit.Image(bar, UiPalette.Toolbar);
            UiKit.Rule(bar, "Rule", 0f, ToolH - 1f, WinW - 2f, 1f, UiPalette.Border);
            // One row, left to right: every control 28 high on the same top, every label on the same line box (13 px body,
            // dim), 4 px inside a group, 8 px around each separator.
            const float y = 8f;
            const float h = 28f;
            const float inGroup = 4f;
            float x = 8f;
            UndoButton = UiButton.Create(bar, "Undo", null, UiGlyphs.Undo, x, y, h, h, Undo);
            x += h + inGroup;
            RedoButton = UiButton.Create(bar, "Redo", null, UiGlyphs.Redo, x, y, h, h, Redo);
            x = ToolSeparator(bar, x + h);
            x = ToolLabel(bar, T.Seed, x, y, h);
            float seedW = UiText.Width("0000000000", UiText.Body(13, UiPalette.Text)) + 14f;
            SeedField = UiField.Plain(bar, "", "", 200, x, y, seedW, h, T.SeedTooltip);
            seedBorder = SeedField.GetComponent<Image>();
            SeedField.onSubmit.AddListener(SeedSubmitted);
            SeedField.onDeselect.AddListener(_ => ShowSeed());
            SeedField.onValueChanged.AddListener(_ => SetSeedInvalid(false));
            x += seedW;
            RollButton = UiButton.Create(bar, "Roll", null, UiGlyphs.Roll, x, y, h, h, Roll);
            x += h;
            rollCaret = UiButton.Create(bar, "RollMode", null, UiGlyphs.ChevronDown, x, y, 14f, h, RollModeMenu, T.RollMode);
            x = ToolSeparator(bar, x + 14f);
            if (spacedOut)
            {
                radiusGroup = UiKit.Rect(bar, "RadiusGroup");
                float gx = ToolLabel(radiusGroup, T.Radius, 0f, y, h);
                radiusWell = UiKit.Rect(radiusGroup, "Well");
                UiKit.Place(radiusWell, gx, y, 136f, h);
                UiKit.Image(radiusWell, UiPalette.Well, UiGlyphs.Rounded, true);
                radiusValue = NcUi.Label(radiusWell, "", 104f, 0f, 28f, h, 13, UiPalette.Text, true, TextAlignmentOptions.Right);
                gx += 136f;
                NewSetButton = UiButton.Create(radiusGroup, "NewSet", null, UiGlyphs.RollSet, gx, y, h, h, NewSet, T.NewSet);
                gx += h;
                UiKit.Place(radiusGroup, x, 0f, gx, ToolH);
                x = ToolSeparator(bar, x + gx);
            }
            // The two count buttons take what is left before "More"; longer labels (translations) step down to 11 px.
            float room = WinW - 2f - 8f - h - 8f - x;
            int labelSize = 13;
            while (labelSize > 11 && CountButtonWidth(T.StoryTraits, labelSize) + (spacedOut ? inGroup + CountButtonWidth(T.Pois, labelSize) : 0f) > room)
            {
                labelSize--;
            }
            StoryButton = CountButton(bar, T.StoryTraits, x, y, h, () => Panels.OpenStories(), null, out storyCount, labelSize);
            x += ((RectTransform)StoryButton.transform).sizeDelta.x + inGroup;
            if (spacedOut)
            {
                PoiButton = CountButton(bar, T.Pois, x, y, h, () => Panels.OpenPoiList(), null, out poiCount, labelSize);
            }
            MoreButton = UiButton.Create(bar, "More", null, UiGlyphs.More, WinW - 2f - 8f - h, y, h, h, MoreMenu, T.More);
        }

        /// <summary>A toolbar label sized to its text; returns where the next control starts.</summary>
        private static float ToolLabel(Transform parent, string text, float x, float y, float h)
        {
            float w = UiText.Width(text, UiText.Body(13, UiPalette.Dim));
            NcUi.Label(parent, text, x, y, w, h, 13, UiPalette.Dim);
            return x + w + 6f;
        }

        /// <summary>A separator 8 px after <paramref name="x"/>; returns where the next group starts.</summary>
        private static float ToolSeparator(Transform bar, float x)
        {
            UiKit.Rule(bar, "Sep", x + 8f, 12f, 1f, 20f, UiPalette.Separator);
            return x + 17f;
        }
        private static float CountButtonWidth(string label, int fontSize) => UiText.Width(label, UiText.Body(fontSize, UiPalette.Dim)) + 16f + 30f;

        private UiButton CountButton(Transform parent, string label, float x, float y, float h, System.Action onClick, string tooltip, out LocText count, int fontSize = 13)
        {
            float lw = UiText.Width(label, UiText.Body(fontSize, UiPalette.Dim));
            const float pillH = 18f;
            float w = lw + 16f + 30f;
            UiButton button = UiButton.Create(parent, label, null, null, x, y, w, h, onClick, tooltip, UiButtonKind.Flat);
            NcUi.Label(button.transform, label, 8f, 0f, lw + 2f, h, fontSize, UiPalette.Dim);
            RectTransform pill = UiKit.Rect(button.transform, "Count");
            UiKit.Place(pill, lw + 14f, (h - pillH) / 2f, 24f, pillH);
            UiKit.Image(pill, UiPalette.Well, UiGlyphs.Pill);
            count = UiKit.Text(pill, "N", "", UiText.Body(11, UiPalette.Text, true), TextAlignmentOptions.Center);
            UiKit.Stretch(count.rectTransform);
            return button;
        }

        private void BuildBand(RectTransform mapRt)
        {
            band = UiKit.Rect(mapRt, "Band");
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = new Vector2(1f, 1f);
            band.pivot = new Vector2(0f, 1f);
            band.offsetMin = new Vector2(6f, -32f);
            band.offsetMax = new Vector2(-6f, -6f);
            UiKit.Image(band, NcColors.Band, UiGlyphs.Rounded, true);
            bandIcon = UiKit.Icon(band, "Icon", NcGlyphs.Alert, UiPalette.Bad, 8f, 8f, 10f);
            bandText = UiKit.Text(band, "Text", "", UiText.Body(12, UiPalette.Text));
            // A placeholder label: Button makes no label for an empty one, and the action's text is set per message.
            bandAction = UiButton.Create(band, "Action", " ", null, 0f, 3f, 80f, 20f, () => bandActionCallback?.Invoke(), null, UiButtonKind.Flat, 12, true);
            bandAction.Label.color = BpColors.Link;
            // Details of a message (what follows, the other problems) are behind "?", never in the line itself.
            bandHelp = Popover.HelpButton(band, 0f, 3f, b => Popover.Toggle(b, bandDetail ?? "", Array.Empty<string[]>()));
            UiInline close = UiInline.Create(band, "Dismiss", UiGlyphs.Close, 0f, 2f, DismissBand, T.Dismiss);
            RectTransform closeRt = (RectTransform)close.transform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-2f, -2f);
            band.gameObject.SetActive(false);
        }

        private void BuildListPanel(RectTransform inner, float x, float y, float w, float h)
        {
            RectTransform panel = UiKit.Rect(inner, "ListPanel");
            UiKit.Place(panel, x, y, w, h);
            UiKit.Image(panel, NcColors.ListBack, UiGlyphs.Rounded, true);
            List = NcList.Create(this, panel, 0f, 0f, w, h - 46f);
            float bw = (w - 24f) / 2f;
            AddButton = UiButton.Create(panel, "Add", T.Add, null, 8f, h - 38f, bw, 30f, () => Cards.OpenAdd(null), null, UiButtonKind.Blue, 13);
            AddRandomButton = UiButton.Create(panel, "AddRandom", T.AddRandom, UiGlyphs.RollSet, 16f + bw, h - 38f, bw, 30f, AddRandom, null, UiButtonKind.Blue, 13);
            if (!spacedOut)
            {
                AddButton.Disabled = true;
                AddRandomButton.Disabled = true;
                AddButton.SetTooltip(T.UnavailableInBaseGame);
                AddRandomButton.SetTooltip(T.UnavailableInBaseGame);
            }
        }

        private const float FootButtonH = 30f;
        private const int FootFont = 13;
        private RectTransform footer;
        private float footLeftX;
        private UiButton cancelButton;

        private void BuildFooter(RectTransform inner)
        {
            RectTransform foot = UiKit.Rect(inner, "Footer");
            footer = foot;
            UiKit.Place(foot, 0f, WinH - 2f - FootH, WinW - 2f, FootH);
            UiKit.Image(foot, UiPalette.Footer);
            UiKit.Rule(foot, "Rule", 0f, 0f, WinW - 2f, 1f, UiPalette.Border);
            // Every control of the row is centred on the footer's middle and uses the body font at one size.
            float x = 10f;
            float mid = FootH / 2f;
            if (spacedOut)
            {
                StyleSwitch = UiSegments.Create(foot, x, mid - 12f, 24f, new string[] { T.StyleSpacedOut, T.StyleClassic }, 0, null, FootFont);
                StyleSwitch.Changed = i => ChangeStyle(i == 0 ? 2 : 1);
                x += StyleSwitch.Width + 4f;
                Popover.HelpButton(foot, x, mid - 10f, b => Popover.Toggle(b, T.HelpStyleIntro, T.HelpStyle));
                x += 28f;
            }
            footLeftX = x;
            SettingsButton = ValueButton(foot, T.GameSettings, () => Panels.OpenGameSettings(), out settingsLabel, out settingsValue);
            ContentButton = ValueButton(foot, T.Content, () => Panels.OpenContent(), out contentLabel, out contentValue);
            StartButton = UiButton.Create(foot, "Start", T.Start, null, 0f, 0f, 10f, FootButtonH, StartColony, null, UiButtonKind.Pink, FootFont);
            cancelButton = UiButton.Create(foot, "Cancel", T.Cancel, null, 0f, 0f, 10f, FootButtonH, Close, null, UiButtonKind.Blue, FootFont);
            ResetButton = UiButton.Create(foot, "Reset", T.Reset, null, 0f, 0f, 10f, FootButtonH, ResetAll, T.ResetAllTooltip, UiButtonKind.Red, FootFont);
            changesText = NcUi.Label(foot, "", 0f, 0f, 10f, FootButtonH, FootFont, UiPalette.Dim, false, TextAlignmentOptions.Right);
            LayoutFooter();
        }

        private LocText settingsLabel;
        private LocText contentLabel;

        private UiButton ValueButton(Transform parent, string label, System.Action onClick, out LocText labelText, out LocText value)
        {
            UiButton button = UiButton.Create(parent, label, null, null, 0f, 0f, 10f, FootButtonH, onClick, null, UiButtonKind.Blue);
            labelText = NcUi.Label(button.transform, label, 0f, 0f, 10f, FootButtonH, FootFont, UiPalette.Dim);
            value = NcUi.Label(button.transform, "", 0f, 0f, 10f, FootButtonH, FootFont, UiPalette.Text, true);
            return button;
        }

        /// <summary>Sizes and places the footer's controls from their current texts (values change: Survival/Custom, pack counts).</summary>
        private void LayoutFooter()
        {
            if (footer == null)
            {
                return;
            }
            float y = (FootH - FootButtonH) / 2f;
            float x = footLeftX;
            x = PlaceValue(SettingsButton, settingsLabel, settingsValue, x, y) + 8f;
            x = PlaceValue(ContentButton, contentLabel, contentValue, x, y) + 12f;
            float right = WinW - 2f - 10f;
            right = PlaceFromRight(StartButton, right, y) - 8f;
            right = PlaceFromRight(cancelButton, right, y) - 16f;
            if (ResetButton.gameObject.activeSelf)
            {
                right = PlaceFromRight(ResetButton, right, y) - 8f;
            }
            UiKit.Place(changesText.rectTransform, x, y, Mathf.Max(10f, right - x), FootButtonH);
        }

        private static float PlaceValue(UiButton button, LocText label, LocText value, float x, float y)
        {
            float lw = UiText.Width(label);
            float vw = UiText.Width(value);
            UiKit.Place(label.rectTransform, 10f, 0f, lw, FootButtonH);
            UiKit.Place(value.rectTransform, 10f + lw + 6f, 0f, vw, FootButtonH);
            float w = 10f + lw + 6f + vw + 10f;
            UiKit.Place((RectTransform)button.transform, x, y, w, FootButtonH);
            return x + w;
        }

        private static float PlaceFromRight(UiButton button, float right, float y)
        {
            float w = Mathf.Max(72f, (button.Label != null ? UiText.Width(button.Label) : 0f) + 28f);
            UiKit.Place((RectTransform)button.transform, right - w, y, w, FootButtonH);
            return right - w;
        }
        // ------------------------------------------------------------------------------------------------
        // Redraw
        // ------------------------------------------------------------------------------------------------

        /// <summary>Recomputes the view and updates every part of the window (after any change).</summary>
        public void Redraw()
        {
            View = ComputeView(Setup);
            ClusterInfo cluster = Service.Cluster(Setup.ClusterId);
            UiKit.SetText(titleSub, cluster != null ? UiText.Plain(cluster.Name) : "");
            UndoButton.Disabled = !History.CanUndo;
            UndoButton.SetTooltip(History.CanUndo ? string.Format(T.UndoFormat, History.UndoLabel) : T.NothingToUndo);
            RedoButton.Disabled = !History.CanRedo;
            RedoButton.SetTooltip(History.CanRedo ? string.Format(T.RedoFormat, History.RedoLabel) : T.NothingToRedo);
            ShowSeed();
            bool fixedSeed = cluster != null && cluster.FixedSeed != -1;
            RollButton.Disabled = fixedSeed;
            rollCaret.Disabled = fixedSeed;
            RollButton.IconImage.sprite = RollAsteroids ? UiGlyphs.RollSet : UiGlyphs.Roll;
            RollButton.On = RollAsteroids && !fixedSeed;
            RollButton.SetTooltip(fixedSeed ? T.RollFixed : RollAsteroids ? T.RollAsteroids : T.Roll);
            if (spacedOut)
            {
                ShowRadius(cluster);
                UiKit.SetText(poiCount, MapPoiCount().ToString());
            }
            UiKit.SetText(storyCount, Setup.Stories.Count.ToString());
            Map.Show(Setup, Service);
            List.Show(View);
            if (StyleSwitch != null && cluster != null)
            {
                StyleSwitch.Select(cluster.Category == 1 ? 1 : cluster.Category == 2 ? 0 : -1);
            }
            UiKit.SetText(settingsValue, PresetName(Service.Preset(Setup)));
            UiKit.SetText(contentValue, ContentSummary());
            ResetButton.gameObject.SetActive(View.Changes > 0);
            changesText.gameObject.SetActive(View.Changes > 0);
            UiKit.SetText(changesText, View.Changes == 1 ? T.ChangesOne : string.Format(T.ChangesFormat, View.Changes));
            LayoutFooter();
            SetupProblem error = View.Problems.Find(p => p.Severity == ProblemSeverity.Error);
            StartButton.Disabled = error != null;
            StartButton.SetTooltip(error != null ? error.Text : null);
            RefreshBand();
        }

        public static string PresetName(string preset)
        {
            switch (preset)
            {
                case "Survival": return T.Survival;
                case "NoSweat": return T.NoSweat;
                default: return T.Custom;
            }
        }

        private string ContentSummary()
        {
            int packs = 0;
            int remixed = 0;
            foreach (SettingInfo info in Service.MixingSettings(Setup))
            {
                Setup.Mixing.TryGetValue(info.Id, out string level);
                if (info.Kind == SettingKind.ContentPack)
                {
                    if (level == ColonyCatalog.Enabled || info.Unavailable != null)
                    {
                        packs++;
                    }
                }
                else if (level != null && level != ColonyCatalog.Disabled && info.Unavailable == null)
                {
                    remixed++;
                }
            }
            string text = packs == 1 ? T.PacksOne : string.Format(T.PacksFormat, packs);
            return remixed > 0 ? text + " · " + string.Format(T.RemixedFormat, remixed) : text;
        }

        private void ShowSeed()
        {
            if (SeedField != null && !SeedField.isFocused)
            {
                SeedField.text = Setup.Seed.ToString();
                SetSeedInvalid(false);
            }
        }

        private void SetSeedInvalid(bool invalid)
        {
            if (seedBorder != null)
            {
                seedBorder.color = invalid ? UiPalette.Bad : UiPalette.FieldBorder;
            }
        }

        private void ShowRadius(ClusterInfo cluster)
        {
            Service.RadiusRange(Setup, out int min, out int max);
            max = Math.Max(max, Setup.Radius);
            min = Math.Min(min, Setup.Radius);
            int own = cluster != null ? cluster.Radius : -1;
            if (RadiusSlider == null || min != radiusMin || max != radiusMax || own != radiusOwn)
            {
                if (RadiusSlider != null)
                {
                    UiKit.Destroy(RadiusSlider.transform);
                }
                radiusMin = min;
                radiusMax = max;
                radiusOwn = own;
                // No notch on this small track (it read as a stray stub at the left): the cluster's own radius is in the tooltip.
                RadiusSlider = UiSlider.Create(radiusWell, 4f, 4f, 100f, max - min + 1, Setup.Radius - min, null, true);
                RadiusSlider.Changed = RadiusChanged;
                RadiusSlider.Committed = RadiusCommitted;
                UiKit.Tip(RadiusSlider.gameObject, own > 0 ? string.Format(T.RadiusOwnFormat, own) : null);
            }
            else
            {
                RadiusSlider.SetValue(Setup.Radius - min);
            }
            UiKit.SetText(radiusValue, Setup.Radius.ToString());
        }

        private void RadiusChanged(int value)
        {
            if (radiusBefore == null)
            {
                radiusBefore = Setup.Clone();
            }
            Setup.Radius = radiusMin + value;
            Service.Refresh(Setup);
            UiKit.SetText(radiusValue, Setup.Radius.ToString());
            View = ComputeView(Setup);
            Map.Show(Setup, Service);
            List.Show(View);
            RefreshBand();
        }

        private void RadiusCommitted(int before, int after)
        {
            ColonySetup snapshot = radiusBefore;
            radiusBefore = null;
            if (snapshot != null && snapshot.Radius != Setup.Radius)
            {
                transient = null;
                History.Push(string.Format(T.StepRadiusFormat, Setup.Radius), snapshot);
            }
            Redraw();
        }

        private NcView ComputeView(ColonySetup setup)
        {
            NcView view = new NcView { Setup = setup };
            int n = setup.Asteroids.Count;
            view.Names = new string[n];
            view.Group = new int[n];
            view.Meteors = new Sprite[n];
            view.MeteorTips = new string[n];
            view.RemoveTips = new string[n];
            view.LandmarkIcons = new List<KeyValuePair<Sprite, string>>[n];
            int startIndex = setup.StartIndex;
            foreach (TraitInfo trait in Service.Traits(setup, Math.Max(0, startIndex)))
            {
                view.TraitInfos[trait.Id] = trait;
            }
            foreach (SeasonInfo season in Service.Seasons(setup, Math.Max(0, startIndex)))
            {
                foreach (string id in season.Ids)
                {
                    view.SeasonInfos[id] = season;
                }
            }
            foreach (LandmarkInfo landmark in Service.Landmarks())
            {
                view.LandmarkInfos[landmark.Id] = landmark;
            }
            setup.GameSettings.TryGetValue(CustomGameSettingConfigs.Teleporters.id, out string tele);
            view.TeleportersOn = tele != ColonyCatalog.Disabled;
            setup.GameSettings.TryGetValue(CustomGameSettingConfigs.MeteorShowers.id, out string showers);
            view.ShowersOff = showers == "ClearSkies";
            List<WorldPlacement> placements = spacedOut ? ColonyStarmap.Placements(setup, setup.Radius) : null;
            List<string>[] landmarks = new List<string>[n];
            for (int i = 0; i < n; i++)
            {
                landmarks[i] = Service.LandmarksOf(setup, i);
                if (landmarks[i].Contains(ColonyLandmarks.Teleporter) && view.TeleporterFar < 0)
                {
                    view.TeleporterFar = i;
                }
            }
            for (int i = 0; i < n; i++)
            {
                AsteroidSetup asteroid = setup.Asteroids[i];
                view.Names[i] = AsteroidName(setup, i);
                view.Group[i] = asteroid.IsStart ? 0
                    : placements != null && i < placements.Count && placements[i].locationType == WorldPlacement.LocationType.InnerCluster ? 1 : 2;
                view.LandmarkIcons[i] = new List<KeyValuePair<Sprite, string>>();
                if (!view.ShowersOff)
                {
                    List<string> seasons = asteroid.Seasons ?? Service.World(asteroid.World)?.OwnSeasons ?? new List<string>();
                    List<string> names = new List<string>();
                    Sprite first = null;
                    foreach (string id in seasons)
                    {
                        if (view.SeasonInfos.TryGetValue(id, out SeasonInfo info) && info.Showers.Count > 0)
                        {
                            first = first ?? NcArt.Season(info);
                            foreach (string shower in info.Showers)
                            {
                                if (!names.Contains(shower))
                                {
                                    names.Add(shower);
                                }
                            }
                        }
                    }
                    if (names.Count > 0)
                    {
                        view.Meteors[i] = first ?? UiArt.Named("icon_category_morale");
                        view.MeteorTips[i] = string.Format(T.ShowersFormat, string.Join(", ", names.ToArray()));
                    }
                }
                foreach (string id in landmarks[i])
                {
                    if ((id == ColonyLandmarks.TearOpener || id == ColonyLandmarks.Teleporter) && view.LandmarkInfos.TryGetValue(id, out LandmarkInfo info))
                    {
                        if (id == ColonyLandmarks.Teleporter && !view.TeleportersOn)
                        {
                            continue;
                        }
                        string tip = id == ColonyLandmarks.Teleporter && startIndex >= 0
                            ? string.Format(T.TeleporterPairFormat, AsteroidName(setup, startIndex)) : info.Name;
                        view.LandmarkIcons[i].Add(new KeyValuePair<Sprite, string>(NcArt.Landmark(info), tip));
                    }
                }
                if (asteroid.IsStart && view.TeleporterFar >= 0 && view.TeleportersOn && view.LandmarkInfos.TryGetValue(ColonyLandmarks.Teleporter, out LandmarkInfo tp))
                {
                    view.LandmarkIcons[i].Add(new KeyValuePair<Sprite, string>(NcArt.Landmark(tp), string.Format(T.TeleporterPairFormat, AsteroidName(setup, view.TeleporterFar))));
                }
                List<string> carried = landmarks[i].FindAll(id => id != ColonyLandmarks.Teleporter || view.TeleportersOn);
                view.RemoveTips[i] = carried.Count > 0 ? string.Format(T.RemoveCarriesFormat, LandmarkNames(view, carried)) : T.RemoveTooltip;
            }
            view.Problems = Service.Validate(setup);
            view.HasError = view.Problems.Exists(p => p.Severity == ProblemSeverity.Error);
            view.Changes = Service.ChangeCount(setup);
            return view;
        }

        private static string LandmarkNames(NcView view, List<string> ids)
        {
            List<string> names = new List<string>();
            foreach (string id in ids)
            {
                names.Add(view.LandmarkInfos.TryGetValue(id, out LandmarkInfo info) ? info.Name : id);
            }
            return string.Join(", ", names.ToArray());
        }

        /// <summary>The asteroid's name; copies of one world get "(2)", "(3)" in setup order.</summary>
        public string AsteroidName(ColonySetup setup, int index)
        {
            if (index < 0 || index >= setup.Asteroids.Count)
            {
                return string.Empty;
            }
            string world = setup.Asteroids[index].World;
            string name = UiText.Plain(Service.World(world)?.Name ?? world);
            int copy = 0;
            for (int i = 0; i <= index; i++)
            {
                if (setup.Asteroids[i].World == world)
                {
                    copy++;
                }
            }
            return copy > 1 ? string.Format(T.CopyFormat, name, copy) : name;
        }

        // ------------------------------------------------------------------------------------------------
        // Message band (reserved space inside the map, no toasts)
        // ------------------------------------------------------------------------------------------------

        /// <summary>A message for something the player did not directly ask for; stays until the next action.</summary>
        public void Message(string text, string actionLabel = null, System.Action action = null, string detail = null)
        {
            transient = text;
            transientActionLabel = actionLabel;
            transientAction = action;
            transientDetail = detail;
            RefreshBand();
        }

        public string BandText => band != null && band.gameObject.activeSelf ? bandText.text : null;

        /// <summary>What the band's "?" shows, or null when it has none (tests).</summary>
        public string BandDetail => BandText != null && bandHelp.gameObject.activeSelf ? bandDetail : null;

        private void RefreshBand()
        {
            string text = null;
            Color iconColour = UiPalette.Dim;
            string key = null;
            string detail = null;
            string actionLabel = null;
            System.Action action = null;
            if (!string.IsNullOrEmpty(transient))
            {
                text = transient;
                detail = transientDetail;
                key = "msg:" + transient;
                actionLabel = transientActionLabel;
                action = transientAction;
                iconColour = UiPalette.Soft;
            }
            else if (View != null)
            {
                List<SetupProblem> shown = View.Problems.FindAll(p => p.Severity == ProblemSeverity.Error);
                bool errors = shown.Count > 0;
                if (!errors)
                {
                    shown = View.Problems.FindAll(p => p.Severity == ProblemSeverity.Warning);
                }
                if (shown.Count > 0)
                {
                    text = shown[0].Text;
                    key = shown[0].Code + ":" + shown[0].Text;
                    iconColour = errors ? UiPalette.Bad : UiPalette.Warn;
                    detail = shown[0].Detail;
                    if (shown.Count > 1)
                    {
                        text += "  " + string.Format(T.MoreProblemsFormat, shown.Count - 1);
                        List<string> lines = new List<string>();
                        foreach (SetupProblem p in shown)
                        {
                            lines.Add(p.Detail != null ? p.Text + ": " + p.Detail : p.Text);
                        }
                        detail = string.Join("\n", lines.ToArray());
                    }
                }
            }
            bandKey = key;
            bool show = text != null && key != dismissedKey;
            band.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }
            bandIcon.color = iconColour;
            UiKit.SetText(bandText, text);
            bandDetail = detail;
            bool help = !string.IsNullOrEmpty(detail);
            bandHelp.gameObject.SetActive(help);
            if (!help && Popover.Anchor == (RectTransform)bandHelp.transform)
            {
                Popover.Close();
            }
            float width = band.rect.width;
            bandActionCallback = action;
            bandAction.gameObject.SetActive(action != null);
            float actionW = 0f;
            if (action != null)
            {
                bandAction.SetLabel(actionLabel);
                actionW = UiText.Width(actionLabel, UiText.Body(12, UiPalette.Text)) + 14f;
                UiKit.Place((RectTransform)bandAction.transform, width - 28f - actionW, 3f, actionW, 20f);
            }
            float textW = Mathf.Min(UiText.Width(bandText), Mathf.Max(40f, width - 24f - 30f - actionW - (help ? 24f : 0f)));
            UiKit.Place(bandText.rectTransform, 24f, 0f, textW, 26f);
            UiKit.Place((RectTransform)bandHelp.transform, 24f + textW + 4f, 3f, 20f, 20f);
        }

        private void DismissBand()
        {
            dismissedKey = bandKey;
            transient = null;
            RefreshBand();
        }

        // ------------------------------------------------------------------------------------------------
        // Edits and undo
        // ------------------------------------------------------------------------------------------------

        /// <summary>One undo step: snapshot, change, refresh, redraw.</summary>
        public void Edit(string label, Action<ColonySetup> change, bool refresh = true)
        {
            ColonySetup before = Setup.Clone();
            transient = null;
            try
            {
                change(Setup);
                if (refresh)
                {
                    Service.Refresh(Setup);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.Edit", e);
                Setup = before;
            }
            History.Push(label, before);
            Redraw();
        }

        /// <summary>One undo step that replaces the whole setup (cluster change, reset, a modal's OK).</summary>
        public void Replace(string label, ColonySetup next)
        {
            if (next == null)
            {
                return;
            }
            transient = null;
            History.Push(label, Setup);
            Setup = next;
            Redraw();
        }

        public void Undo()
        {
            ColonySetup previous = History.Undo(Setup);
            if (previous != null)
            {
                transient = null;
                Setup = previous;
                Redraw();
            }
        }

        public void Redo()
        {
            ColonySetup next = History.Redo(Setup);
            if (next != null)
            {
                transient = null;
                Setup = next;
                Redraw();
            }
        }

        // ------------------------------------------------------------------------------------------------
        // Toolbar actions
        // ------------------------------------------------------------------------------------------------

        private void SeedSubmitted(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                ShowSeed();
                return;
            }
            if (int.TryParse(text, out int seed))
            {
                ClusterInfo cluster = Service.Cluster(Setup.ClusterId);
                if (seed != Setup.Seed && (cluster == null || cluster.FixedSeed == -1))
                {
                    Edit(string.Format(T.StepSeedFormat, seed), s => Service.SetSeed(s, seed), false);
                }
                ShowSeed();
                return;
            }
            if (Service.TryParseCode(text, out ColonySetup parsed, out string error))
            {
                Replace(T.StepCode, parsed);
                return;
            }
            SetSeedInvalid(true);
            UiKit.Tip(SeedField.gameObject, error ?? T.SeedInvalid);
        }

        /// <summary>Types a seed or code into the field and submits it (tests).</summary>
        public void SubmitSeed(string text) => SeedSubmitted(text);

        public void Roll()
        {
            bool asteroids = RollAsteroids;
            Edit(asteroids ? T.StepRollSet : T.StepRoll, s =>
            {
                Service.SetSeed(s, Service.RandomSeed(s));
                if (asteroids && spacedOut)
                {
                    Service.NewAsteroidSet(s, Random);
                }
            }, false);
        }

        private void RollModeMenu()
        {
            Menu.ShowBelow((RectTransform)rollCaret.transform, new List<UiMenuItem>
            {
                new UiMenuItem { Label = T.RollSeedOnly, Radio = !RollAsteroids, OnClick = () => SetRollMode(false) },
                new UiMenuItem { Label = T.RollSeedAndAsteroids, Radio = RollAsteroids, OnClick = () => SetRollMode(true), Disabled = !spacedOut, Tooltip = spacedOut ? null : (string)T.UnavailableInBaseGame },
            }, alignLeft: true);
        }

        public void SetRollMode(bool asteroids)
        {
            RollAsteroids = asteroids;
            Redraw();
        }

        public void NewSet()
        {
            Edit(T.StepNewSet, s => Service.NewAsteroidSet(s, Random), false);
        }

        private void MoreMenu()
        {
            List<UiMenuItem> items = new List<UiMenuItem>
            {
                new UiMenuItem { Label = T.CopyCode, Icon = NcGlyphs.Copy, Confirm = CopyCode, ConfirmLabel = T.Copied },
                UiMenuItem.Of(T.PasteCode, PasteCode, NcGlyphs.Paste),
                UiMenuItem.Of(T.GameScreens, UseGameScreens, NcGlyphs.Return),
            };
            Menu.ShowBelow((RectTransform)MoreButton.transform, items);
        }

        public bool CopyCode()
        {
            try
            {
                GUIUtility.systemCopyBuffer = Service.ToCode(Setup);
                return true;
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.Copy", e);
                return false;
            }
        }

        public void PasteCode()
        {
            string text = null;
            try
            {
                text = GUIUtility.systemCopyBuffer;
            }
            catch (Exception)
            {
                // No clipboard: same as empty.
            }
            if (string.IsNullOrEmpty(text))
            {
                Message(T.ClipboardEmpty);
                return;
            }
            if (Service.TryParseCode(text.Trim(), out ColonySetup parsed, out string error))
            {
                Replace(T.StepCode, parsed);
                Message(T.CodeApplied);
            }
            else
            {
                Message(error ?? T.ClipboardEmpty);
            }
        }

        public void UseGameScreens()
        {
            Close();
            Service.UseGameScreens();
        }

        // ------------------------------------------------------------------------------------------------
        // Footer actions
        // ------------------------------------------------------------------------------------------------

        private void ChangeStyle(int category)
        {
            ClusterInfo current = Service.Cluster(Setup.ClusterId);
            if (current != null && current.Category == category)
            {
                return;
            }
            foreach (ClusterInfo cluster in Service.Clusters())
            {
                if (cluster.Category == category)
                {
                    Replace(UiText.Plain(cluster.Name), Service.ChangeCluster(Setup, cluster.Id));
                    return;
                }
            }
            Redraw();
        }

        /// <summary>Switches to the style's first cluster (tests): 0 = Spaced Out, 1 = Classic.</summary>
        public void SetStyle(int index) => StyleSwitch?.Click(index);

        public void ResetAll()
        {
            Replace(T.StepReset, Service.Baseline(Setup));
        }

        public void StartColony()
        {
            if (Service.Validate(Setup).Exists(p => p.Severity == ProblemSeverity.Error))
            {
                Redraw();
                return;
            }
            ColonySetup setup = Setup;
            Close();
            Service.Start(setup);
        }

        // ------------------------------------------------------------------------------------------------
        // Asteroid and starmap actions
        // ------------------------------------------------------------------------------------------------

        public void OpenAsteroid(int index)
        {
            if (index >= 0 && index < Setup.Asteroids.Count)
            {
                Cards.OpenAsteroid(index);
            }
        }

        public void OpenPoi(int index)
        {
            if (index >= 0 && index < Setup.Pois.Count)
            {
                Panels.OpenPoiCard(index);
            }
        }

        public void RerollAsteroid(int index)
        {
            if (index < 0 || index >= Setup.Asteroids.Count)
            {
                return;
            }
            string before = AsteroidName(Setup, index);
            ColonySetup trial = Setup.Clone();
            if (!Service.RerollAsteroid(trial, index, Random))
            {
                Message(T.AddRandomNone);
                return;
            }
            Replace(string.Format(T.StepRerollFormat, before), trial);
        }

        public void RemoveAsteroid(int index)
        {
            if (index < 0 || index >= Setup.Asteroids.Count || Setup.Asteroids[index].IsStart)
            {
                return;
            }
            string name = AsteroidName(Setup, index);
            List<string> carried = Service.LandmarksOf(Setup, index);
            NcView view = View;
            carried.RemoveAll(id => id == ColonyLandmarks.Teleporter && !view.TeleportersOn);
            Edit(string.Format(T.StepRemoveFormat, name), s => Service.RemoveAsteroid(s, index, true), false);
            if (carried.Count == 0)
            {
                return;
            }
            // Say where they went: the player asked to remove an asteroid, not to move its landmarks.
            List<string> lost = new List<string>();
            string to = null;
            foreach (string id in carried)
            {
                int holder = -1;
                for (int i = 0; i < Setup.Asteroids.Count && holder < 0; i++)
                {
                    if (Service.LandmarksOf(Setup, i).Contains(id))
                    {
                        holder = i;
                    }
                }
                if (holder < 0)
                {
                    lost.Add(id);
                }
                else
                {
                    to = to ?? AsteroidName(Setup, holder);
                }
            }
            string moved = LandmarkNames(View, carried.FindAll(id => !lost.Contains(id)));
            Message(lost.Count > 0 && to == null
                ? string.Format(T.RemovedLostFormat, name, LandmarkNames(View, lost))
                : string.Format(T.RemovedCarriedFormat, name, moved, to));
        }

        public void AddRandom()
        {
            ColonySetup trial = Setup.Clone();
            int index = Service.AddRandomAsteroid(trial, Random);
            if (index < 0)
            {
                Message(T.AddRandomNone);
                return;
            }
            Replace(string.Format(T.StepAddFormat, AsteroidName(trial, index)), trial);
        }

        public void MoveObject(bool poi, int index, HexPos hex)
        {
            if (poi)
            {
                if (index < 0 || index >= Setup.Pois.Count)
                {
                    return;
                }
                Edit(string.Format(T.StepMoveFormat, PoiName(Setup.Pois[index].Type)), s =>
                {
                    s.Pois[index].Hex = hex;
                    s.Pois[index].Pinned = true;
                });
            }
            else
            {
                if (index < 0 || index >= Setup.Asteroids.Count)
                {
                    return;
                }
                Edit(string.Format(T.StepMoveFormat, AsteroidName(Setup, index)), s =>
                {
                    s.Asteroids[index].Hex = hex;
                    s.Asteroids[index].Pinned = true;
                });
            }
        }

        public void EmptyHexMenu(HexPos hex, Vector2 screen)
        {
            List<UiMenuItem> items = new List<UiMenuItem>
            {
                UiMenuItem.Title(T.AddHere),
                UiMenuItem.Of(T.AddAsteroid, () => Cards.OpenAdd(hex)),
                UiMenuItem.Of(T.AddPoi, () => Panels.OpenPoiChooser(hex)),
                UiMenuItem.Of(T.AddTear, () => AddPoiAt(ColonyCatalog.TearPrefab, hex)),
            };
            Menu.ShowAt(Menu.Point(screen, Cam), items);
        }

        public void AddPoiAt(string type, HexPos? hex)
        {
            Edit(string.Format(T.StepAddFormat, PoiName(type)), s => Service.AddPoi(s, type, hex), false);
        }

        public string PoiName(string type)
        {
            PoiTypeInfo info = Service.PoiType(type);
            return info != null ? NcPanels.PoiLabel(info) : type;
        }

        /// <summary>Points of interest that stay starmap objects (Russell's Teapot turns into its artifact at the start).</summary>
        private int MapPoiCount()
        {
            int n = 0;
            foreach (PoiSetup p in Setup.Pois)
            {
                if (Service.PoiType(p.Type)?.BecomesArtifact == null)
                {
                    n++;
                }
            }
            return n;
        }

        public void ObjectMenu(bool poi, int index, Vector2 screen)
        {
            List<UiMenuItem> items = new List<UiMenuItem>();
            if (poi)
            {
                if (index >= Setup.Pois.Count)
                {
                    return;
                }
                PoiSetup p = Setup.Pois[index];
                items.Add(UiMenuItem.Of(T.Open, () => OpenPoi(index)));
                if (p.Pinned)
                {
                    items.Add(UiMenuItem.Of(T.Unpin, () => Edit(string.Format(T.StepUnpinFormat, PoiName(p.Type)), s => s.Pois[index].Pinned = false)));
                }
                items.Add(UiMenuItem.Of(T.Remove, () => Edit(string.Format(T.StepRemoveFormat, PoiName(p.Type)), s => Service.RemovePoi(s, index), false), null, danger: true));
            }
            else
            {
                if (index >= Setup.Asteroids.Count)
                {
                    return;
                }
                AsteroidSetup a = Setup.Asteroids[index];
                items.Add(UiMenuItem.Of(T.Open, () => OpenAsteroid(index)));
                items.Add(UiMenuItem.Of(T.Reroll, () => RerollAsteroid(index), UiGlyphs.RollOne));
                if (a.Pinned)
                {
                    items.Add(UiMenuItem.Of(T.Unpin, () => Edit(string.Format(T.StepUnpinFormat, AsteroidName(Setup, index)), s => s.Asteroids[index].Pinned = false)));
                }
                if (!a.IsStart)
                {
                    items.Add(UiMenuItem.Of(T.Remove, () => RemoveAsteroid(index), UiGlyphs.Close, danger: true));
                }
            }
            Menu.ShowAt(Menu.Point(screen, Cam), items);
        }

        // ------------------------------------------------------------------------------------------------
        // Cursor and keys
        // ------------------------------------------------------------------------------------------------

        /// <summary>The game's pointing hand over things that act on click; our own grabbing hand while a starmap object is dragged.</summary>
        public void SetCursor(bool pointer, bool grabbing = false)
        {
            int state = grabbing ? 2 : pointer ? 1 : 0;
            if (state == cursorState)
            {
                return;
            }
            cursorState = state;
            try
            {
                Texture2D texture = state == 2 ? NcCursor.Grab : state == 1 ? Assets.GetTexture("cursor_hand") : null;
                if (state != 0 && texture == null)
                {
                    return;
                }
                Cursor.SetCursor(texture, state == 2 ? NcCursor.GrabHotspot : Vector2.zero, CursorMode.Auto);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.Cursor", e);
            }
        }

        public override void OnKeyDown(KButtonEvent e)
        {
            if (e.TryConsume(Action.Escape))
            {
                Escape();
                return;
            }
            // Modal: nothing reaches the main menu below.
            e.Consumed = true;
        }

        public void Escape()
        {
            if (Popover.IsOpen)
            {
                Popover.Close();
            }
            else if (Menu.IsOpen)
            {
                Menu.Close();
            }
            else if (Map.Dragging)
            {
                Map.CancelDrag();
            }
            else if (Modal.IsOpen)
            {
                Modal.Escape?.Invoke();
            }
            else if (SeedField != null && SeedField.isFocused)
            {
                SeedField.DeactivateInputField();
                ShowSeed();
            }
            else
            {
                Close();
            }
        }

        private void Update()
        {
            if (!Input.anyKeyDown || Modal == null || Modal.IsOpen || Menu.IsOpen || KeyInput.TextFieldFocused())
            {
                return;
            }
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!ctrl)
            {
                return;
            }
            bool shift = KeyInput.ShiftHeld();
            if (Input.GetKeyDown(KeyCode.Z))
            {
                if (shift)
                {
                    Redo();
                }
                else
                {
                    Undo();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Y))
            {
                Redo();
            }
        }
    }
}
