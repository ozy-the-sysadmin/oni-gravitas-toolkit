using System;
using System.Collections.Generic;
using Klei.CustomSettings;
using PeterHan.PLib.UI;
using ProcGen;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using T = GravitasToolkit.Features.NewColony.Ui.NcText;

namespace GravitasToolkit.Features.NewColony.Ui
{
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
    /// The New colony window: toolbar, starmap with its count sliders, the list (asteroids and points of interest), footer,
    /// message band.
    /// It edits its own <see cref="ColonySetup"/>; every edit is one undo step (<see cref="ColonySetupHistory"/>), then
    /// the service refreshes the setup and the window redraws what changed. Modals edit a draft and apply it as one step.
    /// Lives under the front end's canvas as a modal KScreen; destroyed when closed.
    /// </summary>
    internal sealed class NcWindow : KScreen, IDeckWindow
    {
        public const float WinW = 916f;
        public const float WinH = 616f;
        private const float ToolY = 28f;
        private const float ToolH = 44f;
        private const float ContentY = 80f;
        private const float FootH = 46f;
        private const float MapW = 578f;
        private const float CountsInset = 7f;

        /// <summary>The open window, or null.</summary>
        public static NcWindow Current { get; private set; }

        public ColonyService Service { get; private set; }
        public ColonySetup Setup { get; private set; }
        public NcView View { get; private set; }
        public readonly ColonySetupHistory History = new ColonySetupHistory();
        public readonly System.Random Random = new System.Random();
        public Camera Cam { get; private set; }
        public bool ObjectHovered { get; set; }

        /// <summary>
        /// The starmap is blurred and the points of interest are not listed, so the layout is not spoiled; every window
        /// opens so (Spaced Out only), and Show starmap reveals it until the window closes.
        /// </summary>
        public bool MapHidden { get; private set; }

        /// <summary>The starmap can be blurred (Spaced Out).</summary>
        public bool CanHideMap => spacedOut;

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
        public NcPresets Presets { get; private set; }
        public NcSpace SpaceSheet { get; private set; }

        /// <summary>The window's frame (the presets list is drawn in it).</summary>
        public RectTransform WindowRect => window;

        // Toolbar.
        public UiButton UndoButton { get; private set; }
        public UiButton RedoButton { get; private set; }
        public UiButton MoreButton { get; private set; }
        public UiButton StartAsteroidButton { get; private set; }
        public UiButton StoriesButton { get; private set; }
        public UiButton ContentButton { get; private set; }
        /// <summary>The Space sheet's button (the star), null when the sun feature is off or in the base game.</summary>
        public UiButton SpaceButton { get; private set; }
        public UiButton RerollButton { get; private set; }
        private RectTransform toolGroup;
        private float toolGroupX;
        private string toolGroupKey;

        /// <summary>The count sliders over the starmap (Spaced Out only; null in the base game).</summary>
        public NcCounts Counts { get; private set; }

        // Footer.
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

        /// <summary>Opens the window on <paramref name="setup"/> (a fresh model, or the last one started when its generation failed).</summary>
        public static void Show(ColonyService service, ColonySetup setup)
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

        private void Init(ColonyService service, ColonySetup setup, RectTransform root)
        {
            Service = service;
            Setup = setup;
            layerRoot = root;
            Canvas canvas = root.GetComponentInParent<Canvas>();
            canvas = canvas != null ? canvas.rootCanvas : null;
            Cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            spacedOut = DlcManager.FeatureClusterSpaceEnabled();
            MapHidden = spacedOut;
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
            if (spacedOut)
            {
                // Beside the map, not in it: over the chip the map's own hover (the empty-hex ring) stops.
                Counts = NcCounts.Create(this, inner, 8f + CountsInset, ContentY + CountsInset);
            }
            BuildFooter(inner);
            Cards = new NcCards(this);
            Panels = new NcPanels(this);
            Presets = new NcPresets(this);
            SpaceSheet = new NcSpace(this);
            WindowMove.On(inner.Find("Title").gameObject, window, "NewColony");
            WindowMove.On(Modal, true, "NewColonySheet");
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
            toolGroupX = ToolSeparator(bar, x + h);
            // The starting asteroid, story traits, content and Reroll: rebuilt when what they show changes (ShowToolGroup).
            toolGroup = UiKit.Rect(bar, "Colony");
            UiKit.Place(toolGroup, 0f, 0f, WinW - 2f - 8f - h - 8f, ToolH);
            MoreButton = UiButton.Create(bar, "More", null, UiGlyphs.More, WinW - 2f - 8f - h, y, h, h, MoreMenu, T.More);
        }

        /// <summary>A separator 8 px after <paramref name="x"/>; returns where the next group starts.</summary>
        private static float ToolSeparator(Transform bar, float x)
        {
            UiKit.Rule(bar, "Sep", x + 8f, 12f, 1f, 20f, UiPalette.Separator);
            return x + 17f;
        }
        private void BuildBand(RectTransform mapRt)
        {
            band = UiKit.Rect(mapRt, "Band");
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = new Vector2(1f, 1f);
            band.pivot = new Vector2(0f, 1f);
            // Right of the folded count chip (its numbers stay readable under a message).
            band.offsetMin = new Vector2(spacedOut ? CountsInset + 150f : 6f, -32f);
            band.offsetMax = new Vector2(-6f, -6f);
            UiKit.Image(band, NcColors.Band, UiGlyphs.Rounded, true);
            bandIcon = UiKit.Icon(band, "Icon", NcGlyphs.Alert, UiPalette.Bad, 8f, 8f, 10f);
            bandText = UiKit.Text(band, "Text", "", UiText.Body(12, UiPalette.Text));
            // A placeholder label: Button makes no label for an empty one, and the action's text is set per message.
            bandAction = UiButton.Create(band, "Action", " ", null, 0f, 3f, 80f, 20f, () => bandActionCallback?.Invoke(), null, UiButtonKind.Flat, 12, true);
            bandAction.Label.color = WindowColors.Link;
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
            // Both add to the tab shown.
            AddButton = UiButton.Create(panel, "Add", T.Add, null, 8f, h - 38f, bw, 30f, Add, null, UiButtonKind.Blue, 13);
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
        private UiButton cancelButton;

        private void BuildFooter(RectTransform inner)
        {
            RectTransform foot = UiKit.Rect(inner, "Footer");
            footer = foot;
            UiKit.Place(foot, 0f, WinH - 2f - FootH, WinW - 2f, FootH);
            UiKit.Image(foot, UiPalette.Footer);
            UiKit.Rule(foot, "Rule", 0f, 0f, WinW - 2f, 1f, UiPalette.Border);
            // Every control of the row is centred on the footer's middle and uses the body font at one size. The cluster's
            // style, settings, story traits and content are in the More menu.
            PresetsButton = UiButton.Create(foot, "Presets", null, null, 0f, 0f, PresetsW, FootButtonH, () => Presets.Toggle(), T.Presets, UiButtonKind.Blue);
            Image folder = UiKit.Icon(PresetsButton.transform, "Folder", UiArt.Named("icon_folder"), UiPalette.Text, 12f, (FootButtonH - 16f) / 2f, 16f);
            folder.preserveAspect = true;
            // The list opens upwards: the caret points up.
            UiKit.Icon(PresetsButton.transform, "Caret", NcGlyphs.ChevronUp, UiPalette.Soft, PresetsW - 21f, (FootButtonH - 9f) / 2f, 9f);
            StartButton = UiButton.Create(foot, "Start", T.Start, null, 0f, 0f, 10f, FootButtonH, StartColony, null, UiButtonKind.Pink, FootFont);
            cancelButton = UiButton.Create(foot, "Cancel", T.Cancel, null, 0f, 0f, 10f, FootButtonH, Close, null, UiButtonKind.Blue, FootFont);
            ResetButton = UiButton.Create(foot, "Reset", T.Reset, null, 0f, 0f, 10f, FootButtonH, ResetAll, T.ResetAllTooltip, UiButtonKind.Red, FootFont);
            changesText = NcUi.Label(foot, "", 0f, 0f, 10f, FootButtonH, FootFont, UiPalette.Dim, false, TextAlignmentOptions.Right);
            LayoutFooter();
        }

        public UiButton PresetsButton { get; private set; }
        private const float PresetsW = 58f;

        /// <summary>Places the footer's controls from the right (Reset and the change count come and go).</summary>
        private void LayoutFooter()
        {
            if (footer == null)
            {
                return;
            }
            float y = (FootH - FootButtonH) / 2f;
            float right = WinW - 2f - 10f;
            right = PlaceFromRight(StartButton, right, y) - 8f;
            right = PlaceFromRight(cancelButton, right, y) - 12f;
            UiKit.Place((RectTransform)PresetsButton.transform, right - PresetsW, y, PresetsW, FootButtonH);
            right -= PresetsW + 16f;
            if (ResetButton.gameObject.activeSelf)
            {
                right = PlaceFromRight(ResetButton, right, y) - 8f;
            }
            UiKit.Place(changesText.rectTransform, 10f, y, Mathf.Max(10f, right - 10f), FootButtonH);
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
            ShowToolGroup(cluster);
            Counts?.Show();
            Map.Show(Setup, Service);
            List.Show(View);
            ResetButton.gameObject.SetActive(View.Changes > 0);
            changesText.gameObject.SetActive(View.Changes > 0);
            UiKit.SetText(changesText, View.Changes == 1 ? T.ChangesOne : string.Format(T.ChangesFormat, View.Changes));
            LayoutFooter();
            SetupProblem error = View.Problems.Find(p => p.Severity == ProblemSeverity.Error);
            StartButton.Disabled = error != null;
            StartButton.SetTooltip(error != null ? error.Text : null);
            RefreshBand();
        }

        /// <summary>
        /// The toolbar after undo and redo: the starting asteroid (its picture and name), the story traits that are on (their
        /// icons), the packs that are on (their logos), then Reroll. Remade only when one of these changes.
        /// </summary>
        private void ShowToolGroup(ClusterInfo cluster)
        {
            AsteroidSetup start = Setup.StartIndex >= 0 ? Setup.Asteroids[Setup.StartIndex] : null;
            List<StoryInfo> stories = Service.Stories(Setup).FindAll(st => st.Unavailable == null && NcPanels.StoryOn(Setup, st));
            List<SettingInfo> packs = Service.MixingSettings(Setup).FindAll(m => m.Kind == SettingKind.ContentPack
                && (m.Unavailable != null || (Setup.Mixing.TryGetValue(m.Id, out string level) && level == ColonyCatalog.Enabled)));
            bool fixedSeed = cluster != null && cluster.FixedSeed != -1;
            string startName = start != null ? AsteroidName(Setup, Setup.StartIndex) : "";
            string key = startName + "|" + start?.World + "|" + string.Join(",", stories.ConvertAll(st => st.Id).ToArray()) + "|"
                + string.Join(",", packs.ConvertAll(m => m.Id).ToArray()) + "|" + fixedSeed + "|" + Space.SpaceSun.Offered + Setup.Space.Star;
            if (key == toolGroupKey)
            {
                return;
            }
            toolGroupKey = key;
            UiKit.DestroyChildren(toolGroup);
            const float y = 8f;
            const float h = 28f;
            const int font = 13;
            float x = toolGroupX;

            // Starting asteroid: picture and name; opens the choice of starting asteroids.
            Sprite art = start != null ? NcArt.World(Service, start.World) : null;
            float nameW = Mathf.Min(150f, UiText.Width(startName, UiButton.LabelStyle(font)));
            float w = 4f + 24f + 6f + nameW + 12f;
            StartAsteroidButton = UiButton.Create(toolGroup, "StartAsteroid", null, null, x, y, w, h, () => Cards.OpenStartPicker(), T.StartAsteroidTooltip);
            if (art != null)
            {
                StartAsteroidButton.IconImage = UiKit.Icon(StartAsteroidButton.transform, "Art", art, Color.white, 4f, 2f, 24f);
                StartAsteroidButton.IconImage.preserveAspect = true;
            }
            StartAsteroidButton.Label = UiKit.Text(StartAsteroidButton.transform, "Label", startName, UiButton.LabelStyle(font), TextAlignmentOptions.Left);
            UiKit.Place(StartAsteroidButton.Label.rectTransform, 34f, 0f, nameW + 4f, h);
            StartAsteroidButton.Refresh();
            x += w + 6f;

            // Story traits: the icons of those on (the story trait icon dimmed when none is).
            List<Sprite> storyIcons = stories.ConvertAll(st => UiArt.Named(st.Icon) ?? UiArt.Named("codexIconStoryTraits"));
            string storyNames = string.Join(", ", stories.ConvertAll(st => UiText.Plain(st.Name)).ToArray());
            StoriesButton = IconRow(x, y, h, "Stories", storyIcons, 20f, 3f, () => Panels.OpenStories(),
                stories.Count > 0 ? string.Format(T.StoriesOnFormat, storyNames) : (string)T.StoriesNone, UiArt.Named("StoryTraitsHeaderIcon"), out w);
            x += w + 6f;

            // Content: the logos of the packs that are on (the word Content when none is).
            List<Sprite> logos = new List<Sprite>();
            foreach (SettingInfo pack in packs)
            {
                Sprite logo = UiArt.Named(DlcManager.GetDlcSmallLogo(pack.Dlc));
                if (logo != null)
                {
                    logos.Add(logo);
                }
            }
            string packNames = string.Join(", ", packs.ConvertAll(m => UiText.Plain(m.Name)).ToArray());
            string contentTip = packs.Count > 0 ? string.Format(T.PacksOnFormat, packNames) : (string)T.PacksNone;
            if (logos.Count > 0)
            {
                ContentButton = IconRow(x, y, h, "Content", logos, 20f, 6f, () => Panels.OpenContent(), contentTip, null, out w);
            }
            else
            {
                w = UiButton.WidthFor(T.Content, font, 0f, true);
                ContentButton = UiButton.Create(toolGroup, "Content", T.Content, NcGlyphs.Box, x, y, w, h, () => Panels.OpenContent(), contentTip, UiButtonKind.Blue, font);
            }
            x += w;

            // Space: the star (a dimmed one when there is none); opens the Space sheet.
            SpaceButton = null;
            if (Space.SpaceSun.Offered)
            {
                bool star = Setup.Space.HasStar;
                List<Sprite> sun = new List<Sprite>();
                if (star)
                {
                    sun.Add(Space.SpaceArt.Sun(Setup.Space.Star, 32));
                }
                x += 6f;
                SpaceButton = IconRow(x, y, h, "Space", sun, 20f, 3f, () => SpaceSheet.Open(),
                    star ? string.Format(Space.SpaceText.ToolbarFormat, Space.SpaceArt.StarName(Setup.Space.Star)) : (string)Space.SpaceText.ToolbarNone,
                    Space.SpaceArt.Sun(StarClass.Yellow, 32), out w);
                x += w;
            }

            x = ToolSeparator(toolGroup, x);
            w = UiButton.WidthFor(T.Reroll, font, 0f, true);
            RerollButton = UiButton.Create(toolGroup, "Reroll", T.Reroll, UiGlyphs.Roll, x, y, w, h, RerollAll, fixedSeed ? (string)T.RollFixed : T.RerollAllTooltip, UiButtonKind.Blue, font);
            RerollButton.Disabled = fixedSeed;
        }

        /// <summary>A button showing a row of pictures (each <paramref name="size"/> high, its own width); <paramref name="empty"/> dimmed when there are none.</summary>
        private UiButton IconRow(float x, float y, float h, string name, List<Sprite> icons, float size, float gap, System.Action click, string tip, Sprite empty, out float w)
        {
            List<float> widths = new List<float>();
            foreach (Sprite icon in icons)
            {
                widths.Add(icon != null && icon.rect.height > 0f ? Mathf.Min(size * 3f, size * icon.rect.width / icon.rect.height) : size);
            }
            w = 14f;
            for (int i = 0; i < widths.Count; i++)
            {
                w += widths[i] + (i > 0 ? gap : 0f);
            }
            if (icons.Count == 0)
            {
                w = 14f + size;
            }
            UiButton button = UiButton.Create(toolGroup, name, null, null, x, y, w, h, click, tip);
            float ix = 7f;
            for (int i = 0; i < icons.Count; i++)
            {
                Image img = UiKit.Icon(button.transform, "Icon", icons[i], Color.white, ix, (h - size) / 2f, size);
                img.rectTransform.sizeDelta = new Vector2(widths[i], size);
                img.preserveAspect = true;
                ix += widths[i] + gap;
            }
            if (icons.Count == 0 && empty != null)
            {
                UiKit.Icon(button.transform, "Icon", empty, new Color(1f, 1f, 1f, 0.4f), 7f, (h - size) / 2f, size).preserveAspect = true;
            }
            return button;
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
                    string fix = shown[0].FixWorld;
                    if (fix != null)
                    {
                        actionLabel = string.Format(Space.SpaceText.AddWorldFormat, ColonyCatalog.WorldName(fix));
                        action = () => Edit(actionLabel, s => Service.AddAsteroid(s, fix, null));
                    }
                    text = shown[0].Text;
                    key = shown[0].Code + ":" + shown[0].Text;
                    iconColour = errors ? UiPalette.Bad : UiPalette.Warn;
                    detail = shown[0].Detail;
                    if (shown.Count > 1)
                    {
                        text = string.Format(T.ProblemAndMoreFormat, text, shown.Count - 1);
                        List<string> lines = new List<string>();
                        foreach (SetupProblem p in shown)
                        {
                            lines.Add(p.Detail != null ? string.Format(T.ProblemDetailFormat, p.Text, p.Detail) : p.Text);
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

        /// <summary>New asteroids and points of interest around the same start (Classic: the seed only); sizes, settings, stories and content stay.</summary>
        public void RerollAll()
        {
            ClusterInfo cluster = Service.Cluster(Setup.ClusterId);
            if (cluster != null && cluster.FixedSeed != -1)
            {
                return;
            }
            ColonySetup trial = Setup.Clone();
            try
            {
                Service.RerollAll(trial, Random);
            }
            catch (Exception e)
            {
                Log.WarnOnce("NewColony.Ui.Reroll", e);
                return;
            }
            Replace(T.StepRerollAll, trial);
        }

        /// <summary>
        /// The More menu: each item opens its window (asteroid size in Spaced Out only), then the game's own screens.
        /// Settings codes travel through presets.
        /// </summary>
        public List<UiMenuItem> MoreItems()
        {
            List<UiMenuItem> items = new List<UiMenuItem>();
            if (spacedOut)
            {
                items.Add(UiMenuItem.Of(T.AsteroidSize, () => Panels.OpenStyle(), UiArt.Named("icon_asteroid_type")));
            }
            items.Add(UiMenuItem.Of(T.Settings, () => Panels.OpenGameSettings(), UiArt.Named("icon_gear")));
            items.Add(UiMenuItem.Separator);
            items.Add(UiMenuItem.Of(T.GameScreens, UseGameScreens, NcGlyphs.Return));
            return items;
        }

        private void MoreMenu()
        {
            Menu.ShowBelow((RectTransform)MoreButton.transform, MoreItems());
        }

        public void UseGameScreens()
        {
            Close();
            Service.UseGameScreens();
        }

        // ------------------------------------------------------------------------------------------------
        // Footer actions
        // ------------------------------------------------------------------------------------------------

        /// <summary>Switches to the first cluster of a style (2 = Spaced Out, 1 = Classic).</summary>
        public void ChangeStyle(int category)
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
                List.ShowTab(false);
                Cards.OpenAsteroid(index);
            }
        }

        public void OpenPoi(int index)
        {
            if (index >= 0 && index < Setup.Pois.Count)
            {
                List.ShowTab(true);
                Panels.OpenPoiCard(index);
            }
        }

        /// <summary>The list's tab changed: "+ Add" and "Add random" add to it.</summary>
        /// <summary>Blurs or shows the starmap and the points of interest.</summary>
        public void SetMapHidden(bool hidden)
        {
            if (MapHidden == hidden || !spacedOut)
            {
                return;
            }
            MapHidden = hidden;
            Popover.Close();
            Map.Show(Setup, Service);
            List.Show(View);
        }

        internal void TabChanged()
        {
            Map.Highlight(null);
        }

        public void Add()
        {
            if (List.ShowsPois)
            {
                Panels.OpenPoiChooser(null);
            }
            else
            {
                Cards.OpenAdd(null);
            }
        }

        public void RerollPoi(int index)
        {
            if (index < 0 || index >= Setup.Pois.Count)
            {
                return;
            }
            string before = PoiName(Setup.Pois[index].Type);
            ColonySetup trial = Setup.Clone();
            if (!Service.RerollPoi(trial, index, Random))
            {
                Message(T.AddRandomPoiNone);
                return;
            }
            Replace(string.Format(T.StepRerollFormat, before), trial);
        }

        public void RemovePoi(int index)
        {
            if (index >= 0 && index < Setup.Pois.Count)
            {
                Edit(string.Format(T.StepRemoveFormat, PoiName(Setup.Pois[index].Type)), s => Service.RemovePoi(s, index), false);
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
            if (List.ShowsPois)
            {
                AddRandomPoi();
                return;
            }
            ColonySetup trial = Setup.Clone();
            int index = Service.AddRandomAsteroid(trial, Random);
            if (index < 0)
            {
                Message(T.AddRandomNone);
                return;
            }
            Replace(string.Format(T.StepAddFormat, AsteroidName(trial, index)), trial);
        }

        /// <summary>One more map point of interest: the seed's removed ones first, then a random type on a free hex.</summary>
        private void AddRandomPoi()
        {
            ColonySetup trial = Setup.Clone();
            Service.SetPoiCount(trial, Service.MapPoiCount(trial) + 1, Random);
            if (Service.MapPoiCount(trial) <= Service.MapPoiCount(Setup))
            {
                Message(T.AddRandomPoiNone);
                return;
            }
            Replace(string.Format(T.StepPoiCountFormat, Service.MapPoiCount(trial)), trial);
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
            if (!StepBack())
            {
                Close();
            }
        }

        /// <summary>Closes the innermost open thing; false when only the window itself is left.</summary>
        private bool StepBack()
        {
            if (Popover.IsOpen)
            {
                Popover.Close();
            }
            else if (Menu.IsOpen)
            {
                Menu.Close();
            }
            else if (Presets.IsOpen)
            {
                Presets.Close();
            }
            else if (Map.Dragging)
            {
                Map.CancelDrag();
            }
            else if (Modal.IsOpen)
            {
                Modal.Escape?.Invoke();
            }
            else if (Counts == null || !Counts.Expanded || !Counts.Revert())
            {
                // Esc over the open sliders first drops their values not applied yet, then closes.
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------------------------------------
        // Steam Deck buttons (IDeckWindow)
        // ------------------------------------------------------------------------------------------------

        Component IDeckWindow.DeckRoot => this;

        bool IDeckWindow.DeckBack() => StepBack();

        void IDeckWindow.DeckClose() => Close();

        /// <summary>On an asteroid's card: keeps its changes (as OK) and opens the previous or next asteroid's.</summary>
        bool IDeckWindow.DeckBumper(bool next)
        {
            if (Popover.IsOpen || Menu.IsOpen || !Modal.IsOpen || !Cards.BrowsesAsteroid)
            {
                return false;
            }
            int count = Setup.Asteroids.Count;
            int target = (Cards.Index + (next ? 1 : -1) + count) % count;
            Cards.Apply();
            OpenAsteroid(target);
            return true;
        }

        Component IDeckWindow.DeckBumperTarget => null;

        /// <summary>Y rerolls as the toolbar's Reroll, X undoes; only with nothing open over the window.</summary>
        bool IDeckWindow.DeckShortcut(bool y)
        {
            if (Popover.IsOpen || Menu.IsOpen || Presets.IsOpen || Modal.IsOpen)
            {
                return false;
            }
            if (y)
            {
                if (RerollButton.Disabled)
                {
                    return false;
                }
                RerollAll();
                return true;
            }
            if (!History.CanUndo)
            {
                return false;
            }
            Undo();
            return true;
        }

        private void Update()
        {
            if (!Input.anyKeyDown || Modal == null || Modal.IsOpen || Menu.IsOpen || Presets.IsOpen || KeyInput.TextFieldFocused())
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
