using System.Collections.Generic;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.SteamDeck.Hud
{
    /// <summary>
    /// The column on the right, always up in the world: the asteroid in view (name, Duplicants), every asteroid and rocket
    /// (a dot when one of its diagnostics warns, red when one is bad; a touch goes there), the most urgent alerts
    /// (a touch goes to the cause, "+n more" lists them all in place; with Hide alerts, a swipe takes one off: dismissed,
    /// or hidden when the game keeps it up while its cause lasts; the cursor over a row shows a × that does the same; "n hidden"
    /// lists the hidden kinds, a swipe or Show bringing one back), the diagnostics needing attention and the pinned
    /// resources (a list a finger scrolls). A finger's first tap anywhere on the column only enlarges the whole column, for
    /// <see cref="BigSeconds"/> after the last touch (always, as an option), so its rows fit a finger (A counts as a tap: the Deck hands both over as a click). While something is selected it turns slim (asteroid icons,
    /// alert counts, pin amounts; a touch on the counts lets go of the selection) and the game's details panel moves left
    /// of it. Gone only while a screen or the colony panel is open. Read once a second, pins ranked at most every 30 s.
    /// </summary>
    internal static class DeckColumn
    {
        private const float Right = 6f;
        private const float Top = DeckTopBar.Height + 6f;
        private const float Width = 250f;
        private const float SlimWidth = 74f;
        private const float Gap = 8f;
        private const float NameHeight = 34f;
        private const float Cell = 40f;
        private const float SlimCell = 34f;
        private const int Columns = 6;
        private const int SlimColumns = 2;
        /// <summary>Rows at most with every alert listed: the plate stays on the screen.</summary>
        private const int MaxExpanded = 13;
        private const float ActionSize = 26f;
        private const float BigScale = 1.6f;
        private const float BigSeconds = 8f;
        /// <summary>Rows at most while enlarged with every alert listed: the plate stays on the screen.</summary>
        private const int MaxExpandedBig = 6;
        private const float AlertRow = 30f;
        private const float MoreRow = 26f;
        /// <summary>Pins in the slim column at most (the full column shows every pin that fits).</summary>
        private const int MaxPins = 5;
        /// <summary>Kept clear at the bottom of the screen for the corner buttons (DeckTiles' band: 112 px) and a gap.</summary>
        private const float BottomClear = 120f;
        /// <summary>Diagnostics needing attention listed at most.</summary>
        private const int MaxDiagnostics = 3;
        private const float DiagRow = 28f;
        private const float PinButton = 34f;
        private const float PinRow = 25f;
        private const float SlimRow = 28f;
        private const float RankSeconds = 30f;
        private static readonly Color CurrentFill = new Color(133f / 255f, 69f / 255f, 100f / 255f, 0.55f);
        private static readonly Color CurrentEdge = UiPalette.Hex(0xb0628a);
        private static readonly char[] DecimalMarks = { '.', ',' };
        private static readonly Color RedRowFill = new Color(1f, 106f / 255f, 85f / 255f, 0.10f);

        private static RectTransform layer;
        private static CanvasGroup group;
        private static RectTransform worldPlate, nameRow, alertPlate, pinPlate, slimAlerts, slimPins;
        private static LocText worldName, worldDupes;
        private static Image alertEdge;
        private static readonly List<WorldCell> cells = new List<WorldCell>();
        private static readonly List<AlertRowView> alertRows = new List<AlertRowView>();
        private static RectTransform alertMore, hiddenLine;
        private static LocText alertMoreText, hiddenText;
        private static bool expanded, listHidden, shownBig;
        /// <summary>The alerts plate is enlarged for a finger until then.</summary>
        private static float bigUntil;
        /// <summary>The canvas the column is drawn on, to test where a tap landed.</summary>
        private static Canvas canvas;
        private static readonly SlimRowView[] slimCounts = new SlimRowView[3];
        private static readonly SlimRowView[] slimPinRows = new SlimRowView[MaxPins];
        private static readonly List<PinRowView> pins = new List<PinRowView>();
        private static Image moreRule;
        private static RectTransform moreRow;
        /// <summary>The pins' list: every pin, scrolled by a finger's drag (or the wheel) when they do not all fit.</summary>
        private static UiScroll pinScroll;
        private static float pinDragOffset, pinDragY;
        private static RectTransform diagPlate;
        private static readonly DiagRowView[] diagRows = new DiagRowView[MaxDiagnostics];
        private static readonly List<ColonyDiagnostic> troubled = new List<ColonyDiagnostic>();

        private static float nextRefresh, nextRank, flashUntil;
        private static int shownWorld = -1, shownReds = -1;
        private static bool shownSlim, shownHidden;
        private static readonly List<int> worlds = new List<int>();
        private static readonly List<Tag> ranked = new List<Tag>();
        private static readonly List<NotificationScreen.Entry> entries = new List<NotificationScreen.Entry>();
        private static readonly Dictionary<Tag, ResourceTracker> trackers = new Dictionary<Tag, ResourceTracker>();

        /// <summary>Red alert titles the plate has flashed for: a red alert not among them makes it flash once.</summary>
        private static readonly HashSet<string> seenRed = new HashSet<string>();
        private static readonly List<string> redTitles = new List<string>();

        /// <summary>The game's details panel (and its side screen) while moved left of the slim column, with where it was.</summary>
        private static RectTransform movedDetails, movedSide;
        private static Vector2 detailsHome, sideHome;
        private static readonly Vector3[] corners = new Vector3[4];

        private sealed class WorldCell
        {
            public RectTransform Rect;
            public Image Back, Edge, Icon, Dot;
            public int World = -1;
        }

        private sealed class AlertRowView
        {
            public RectTransform Rect, Actions, Dismiss, Show;
            public Image Fill, Icon;
            public LocText Name, Count;
            public System.Action OnTap;
            /// <summary>The alert kind's title (null for Red Alert), whether it is a hidden kind, whether the game keeps it up.</summary>
            public string Title;
            public bool HiddenKind, Persistent, Hovered;
        }

        private sealed class SlimRowView
        {
            public RectTransform Rect;
            public Image Icon;
            public LocText Value;
        }

        private sealed class DiagRowView
        {
            public RectTransform Rect;
            public Image Bar, Icon;
            public LocText Name, Value;
            public string Id;
        }

        private sealed class PinRowView
        {
            public RectTransform Rect;
            public Image Icon;
            public LocText Name, Amount, Unit, Runway;
        }

        internal static void Build(RectTransform root)
        {
            layer = DeckLook.BoxRight(root, "Column", Right, Top, Width, 640f);
            canvas = root.GetComponentInParent<Canvas>();
            group = layer.gameObject.AddComponent<CanvasGroup>();

            worldPlate = DeckLook.Box(layer, "Asteroids", 0f, 0f, Width, NameHeight);
            DeckLook.Plate(worldPlate, DeckLook.ColumnPlate, true);
            nameRow = DeckLook.Box(worldPlate, "Name", 0f, 0f, Width, NameHeight);
            worldName = DeckLook.Text(DeckLook.Box(nameRow, "Name", 10f, 6f, Width - 120f, 22f), "", true, 17, Color.white, true);
            worldName.overflowMode = TextOverflowModes.Ellipsis;
            worldDupes = DeckLook.Text(DeckLook.Box(nameRow, "Duplicants", Width - 110f, 9f, 100f, 18f), "", false, 12, DeckLook.Grey,
                false, TextAlignmentOptions.Right);

            alertPlate = DeckLook.Box(layer, "Alerts", 0f, 0f, Width, 0f);
            DeckLook.Plate(alertPlate, DeckLook.ColumnPlate, true);
            alertEdge = UiKit.Image(UiKit.Fill(alertPlate, "Edge"), new Color(0f, 0f, 0f, 0f), UiGlyphs.Outline);
            alertEdge.type = Image.Type.Sliced;
            alertRows.Clear();
            alertMore = DeckLook.Box(alertPlate, "More", 0f, 0f, Width, MoreRow);
            UiKit.Image(DeckLook.Box(alertMore, "Rule", 0f, 0f, Width, 1f), DeckLook.RowRule);
            Tap(alertMore, ByFinger(() =>
            {
                expanded = !expanded;
                if (expanded && Options.Instance.SteamDeckColumnLarge)
                {
                    // Large, the column has no room for the full list: it shows at its normal size.
                    bigUntil = 0f;
                }
                nextRefresh = 0f;
            }));
            alertMoreText = DeckLook.Text(DeckLook.Box(alertMore, "Text", 10f, 3f, Width - 20f, 20f), "", false, 13, DeckLook.Grey, true);
            hiddenLine = DeckLook.Box(alertPlate, "Hidden", 0f, 0f, Width, MoreRow);
            UiKit.Image(DeckLook.Box(hiddenLine, "Rule", 0f, 0f, Width, 1f), DeckLook.RowRule);
            Tap(hiddenLine, ByFinger(() =>
            {
                listHidden = !listHidden;
                nextRefresh = 0f;
            }));
            hiddenText = DeckLook.Text(DeckLook.Box(hiddenLine, "Text", 10f, 3f, Width - 20f, 20f), "", false, 13, DeckLook.Grey, false);
            expanded = listHidden = shownBig = false;
            bigUntil = 0f;
            alertPlate.pivot = new Vector2(1f, 1f);
            // A touch on the plate between rows enlarges it too.
            Tap(alertPlate, ByFinger(() => { }));

            diagPlate = DeckLook.Box(layer, "Diagnostics", 0f, 0f, Width, 0f);
            DeckLook.Plate(diagPlate, DeckLook.ColumnPlate, true);
            for (int i = 0; i < MaxDiagnostics; i++)
            {
                DiagRowView row = diagRows[i] = new DiagRowView { Rect = DeckLook.Box(diagPlate, "Diagnostic" + i, 0f, 4f + DiagRow * i, Width, DiagRow) };
                row.Bar = UiKit.Image(DeckLook.Box(row.Rect, "Bar", 0f, 4f, 3f, DiagRow - 8f), Color.white);
                row.Icon = UiKit.Image(DeckLook.Box(row.Rect, "Icon", 10f, 5f, 18f, 18f), new Color(1f, 1f, 1f, 0.9f));
                row.Icon.preserveAspect = true;
                row.Name = DeckLook.Text(DeckLook.Box(row.Rect, "Name", 34f, 4f, Width - 110f, 20f), "", false, 14, DeckLook.Soft);
                row.Name.overflowMode = TextOverflowModes.Ellipsis;
                row.Value = DeckLook.Text(DeckLook.Box(row.Rect, "Value", Width - 74f, 4f, 64f, 20f), "", true, 14, Color.white, true,
                    TextAlignmentOptions.Right);
                DiagRowView tapped = row;
                Tap(row.Rect, ByFinger(() =>
                {
                    if (tapped.Id != null)
                    {
                        DeckColonyPanel.OpenDiagnostic(tapped.Id);
                    }
                }));
            }

            pinPlate = DeckLook.Box(layer, "Pins", 0f, 0f, Width, 180f);
            DeckLook.Plate(pinPlate, DeckLook.ColumnPlate, true);
            Tap(pinPlate, ByFinger(DeckColonyPanel.OpenResources));
            pins.Clear();
            pinScroll = UiScroll.Create(pinPlate, "PinScroll", 0f, 0f, Width, 0f);
            // A drag moves the list with the finger; a tap without a drag opens every resource, as the plate does.
            UiPointer pinDrag = pinScroll.Viewport.gameObject.AddComponent<UiPointer>();
            pinDrag.BeginDrag = e =>
            {
                pinDragOffset = pinScroll.Offset;
                pinDragY = e.position.y;
            };
            pinDrag.Dragging = e => pinScroll.SetOffset(pinDragOffset + (e.position.y - pinDragY) / Mathf.Max(0.01f, pinScroll.Viewport.lossyScale.y));
            pinDrag.EndDrag = e => { };
            System.Action openResources = ByFinger(DeckColonyPanel.OpenResources);
            pinDrag.Click = e =>
            {
                if (!e.dragging && e.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left)
                {
                    openResources();
                }
            };
            // The pin button: every resource, to pin more.
            moreRow = DeckLook.Box(pinPlate, "More", 0f, 0f, Width, PinButton);
            moreRule = UiKit.Image(DeckLook.Box(moreRow, "Rule", 0f, 0f, Width, 1f), new Color(1f, 1f, 1f, 0.08f));
            UiKit.Image(DeckLook.Box(moreRow, "Add", 12f, 9f, 16f, 16f), DeckLook.Soft, UiGlyphs.Plus).preserveAspect = true;
            DeckLook.Text(DeckLook.Box(moreRow, "Text", 36f, 7f, Width - 46f, 20f), DeckText.PIN_MORE, false, 14, DeckLook.Soft, false);

            slimAlerts = DeckLook.Box(layer, "SlimAlerts", Width - SlimWidth, 0f, SlimWidth, 0f);
            DeckLook.Plate(slimAlerts, DeckLook.ColumnPlate, true);
            Tap(slimAlerts, () =>
            {
                // The selection goes and the full alerts come back, already big for the finger that asked.
                bigUntil = Time.unscaledTime + BigSeconds;
                SelectTool.Instance?.Select(null);
                nextRefresh = 0f;
            });
            for (int i = 0; i < slimCounts.Length; i++)
            {
                slimCounts[i] = NewSlimRow(slimAlerts, "Count" + i, i);
            }
            slimPins = DeckLook.Box(layer, "SlimPins", Width - SlimWidth, 0f, SlimWidth, 4f + SlimRow * MaxPins + 4f);
            DeckLook.Plate(slimPins, DeckLook.ColumnPlate, true);
            Tap(slimPins, () => DeckColonyPanel.OpenResources());
            for (int i = 0; i < MaxPins; i++)
            {
                slimPinRows[i] = NewSlimRow(slimPins, "Pin" + i, i);
            }

            nextRefresh = nextRank = 0f;
            shownWorld = shownReds = -1;
            shownHidden = shownSlim = false;
        }

        private static SlimRowView NewSlimRow(RectTransform plate, string name, int i)
        {
            SlimRowView row = new SlimRowView { Rect = DeckLook.Box(plate, name, 0f, 4f + SlimRow * i, SlimWidth, SlimRow) };
            row.Icon = UiKit.Image(DeckLook.Box(row.Rect, "Icon", 8f, 6f, 16f, 16f), Color.white);
            row.Icon.preserveAspect = true;
            row.Value = DeckLook.Text(DeckLook.Box(row.Rect, "Value", 26f, 4f, SlimWidth - 32f, 20f), "", false, 14, Color.white, true,
                TextAlignmentOptions.Right);
            row.Value.richText = true;
            return row;
        }

        /// <summary>A touch on <paramref name="rt"/> runs <paramref name="click"/>; the rectangle needs a raycast target (a plate, a fill).</summary>
        private static void Tap(RectTransform rt, System.Action click)
        {
            if (rt.GetComponent<Graphic>() == null)
            {
                UiKit.Image(rt, new Color(0f, 0f, 0f, 0f), null, true);
            }
            Button button = rt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            string name = rt.name;
            button.onClick.AddListener(() =>
            {
                try
                {
                    click();
                }
                catch (System.Exception e)
                {
                    Log.WarnOnce("SteamDeck.ColumnTap." + name, e);
                }
            });
        }

        // ---- Each frame ----

        public static void Tick()
        {
            if (layer == null)
            {
                return;
            }
            bool hidden = DeckHud.ScreenOpen || DeckColonyPanel.IsOpen;
            if (hidden != shownHidden)
            {
                shownHidden = hidden;
                group.alpha = hidden ? 0f : 1f;
                group.blocksRaycasts = !hidden;
            }
            bool slim = !hidden && DeckHud.Selected;
            if (hidden)
            {
                PlaceDetails(false);
                return;
            }
            Flash();
            ShrinkOnTapElsewhere();
            int world = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : -1;
            float now = Time.unscaledTime;
            if (slim != shownSlim || world != shownWorld)
            {
                shownSlim = slim;
                if (world != shownWorld)
                {
                    shownWorld = world;
                    trackers.Clear();
                    nextRank = 0f;
                }
                nextRefresh = 0f;
            }
            if (Big != shownBig)
            {
                shownBig = Big;
                nextRefresh = 0f;
            }
            if (now >= nextRefresh)
            {
                nextRefresh = now + 1f;
                WorldContainer container = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(world) : null;
                if (container != null)
                {
                    Refresh(container, slim, now);
                }
            }
            PlaceDetails(slim);
        }

        private static void Refresh(WorldContainer container, bool slim, float now)
        {
            // Enlarged for a finger, the whole column grows from its top-right corner.
            float scale = Big && !slim ? BigScale : 1f;
            layer.localScale = new Vector3(scale, scale, 1f);
            float y = RefreshWorlds(container, slim) + Gap;
            alertPlate.gameObject.SetActive(!slim);
            pinPlate.gameObject.SetActive(!slim);
            slimAlerts.gameObject.SetActive(slim);
            slimPins.gameObject.SetActive(slim);
            if (slim)
            {
                y += RefreshSlimAlerts(y);
                slimPins.anchoredPosition = new Vector2(Width - SlimWidth, -y);
                RefreshSlimPins(container, now);
                return;
            }
            float alerts = RefreshAlerts(container);
            if (alerts > 0f)
            {
                alertPlate.anchoredPosition = new Vector2(Width, -y);
                y += alerts + Gap;
            }
            float diagnostics = RefreshDiagnostics(container);
            diagPlate.gameObject.SetActive(diagnostics > 0f);
            if (diagnostics > 0f)
            {
                diagPlate.anchoredPosition = new Vector2(0f, -y);
                y += diagnostics + Gap;
            }
            pinPlate.anchoredPosition = new Vector2(0f, -y);
            RefreshPins(container, now, y);
        }

        // ---- Asteroids ----

        /// <summary>The asteroids and rockets in the order of the game's own planetoid list.</summary>
        internal static void WorldsInOrder(List<int> into)
        {
            into.Clear();
            WorldSelector selector = WorldSelector.Instance;
            if (selector != null && selector.worldRows != null)
            {
                List<KeyValuePair<int, MultiToggle>> ordered = new List<KeyValuePair<int, MultiToggle>>();
                foreach (KeyValuePair<int, MultiToggle> pair in selector.worldRows)
                {
                    if (pair.Value != null && pair.Value.gameObject.activeSelf)
                    {
                        ordered.Add(pair);
                    }
                }
                ordered.Sort((a, b) => a.Value.transform.GetSiblingIndex().CompareTo(b.Value.transform.GetSiblingIndex()));
                foreach (KeyValuePair<int, MultiToggle> pair in ordered)
                {
                    into.Add(pair.Key);
                }
            }
            if (into.Count == 0 && ClusterManager.Instance != null)
            {
                into.Add(ClusterManager.Instance.activeWorldId);
            }
        }

        /// <summary>The plate's height. Slim: icons only, in two columns. One asteroid alone keeps its icon: it carries the diagnostics dot.</summary>
        private static float RefreshWorlds(WorldContainer current, bool slim)
        {
            WorldsInOrder(worlds);
            bool grid = worlds.Count > 0;
            float width = slim ? SlimWidth : Width;
            float cell = slim ? SlimCell : Cell;
            int columns = slim ? SlimColumns : Columns;
            float top = slim ? 3f : NameHeight;
            nameRow.gameObject.SetActive(!slim);
            if (!slim)
            {
                UiKit.SetText(worldName, current.GetProperName());
                int dupes = Components.LiveMinionIdentities.GetWorldItems(current.id).Count;
                UiKit.SetText(worldDupes, dupes == 0 ? string.Empty : dupes == 1 ? (string)DeckText.ONE_DUPLICANT : string.Format(DeckText.DUPLICANTS, dupes));
            }
            int shown = grid ? worlds.Count : 0;
            while (cells.Count < shown)
            {
                cells.Add(NewCell());
            }
            float x0 = (width - columns * cell) / 2f;
            for (int i = 0; i < cells.Count; i++)
            {
                WorldCell c = cells[i];
                if (i >= shown)
                {
                    c.Rect.gameObject.SetActive(false);
                    continue;
                }
                int id = worlds[i];
                WorldContainer w = ClusterManager.Instance.GetWorld(id);
                c.World = id;
                c.Rect.gameObject.SetActive(true);
                c.Rect.anchoredPosition = new Vector2(x0 + (i % columns) * cell + 1f, -(top + (i / columns) * cell + 1f));
                c.Rect.sizeDelta = new Vector2(cell - 2f, cell - 2f);
                float pad = slim ? 3f : 4f;
                RectTransform icon = c.Icon.rectTransform;
                icon.anchoredPosition = new Vector2(pad, -pad);
                icon.sizeDelta = new Vector2(cell - 2f - 2f * pad, cell - 2f - 2f * pad);
                ClusterGridEntity entity = w != null ? w.GetComponent<ClusterGridEntity>() : null;
                c.Icon.sprite = entity != null ? entity.GetUISprite() : null;
                bool here = id == current.id;
                c.Back.color = here ? CurrentFill : new Color(0f, 0f, 0f, 0f);
                c.Edge.color = here ? CurrentEdge : new Color(0f, 0f, 0f, 0f);
                ColonyDiagnostic.DiagnosticResult.Opinion worst = Worst(id);
                c.Dot.enabled = worst != ColonyDiagnostic.DiagnosticResult.Opinion.Normal;
                c.Dot.color = worst <= ColonyDiagnostic.DiagnosticResult.Opinion.Bad ? DeckLook.Red : DeckLook.Amber;
                RectTransform dot = c.Dot.rectTransform;
                float d = slim ? 7f : 9f;
                dot.anchoredPosition = new Vector2(cell - 2f - d - 1f, -1f);
                dot.sizeDelta = new Vector2(d, d);
            }
            int rows = (shown + columns - 1) / columns;
            float height = top + rows * cell + (shown > 0 ? 4f : 0f);
            if (slim && shown == 0)
            {
                height = 0f;
            }
            worldPlate.gameObject.SetActive(height > 0f);
            worldPlate.anchoredPosition = new Vector2(Width - width, 0f);
            worldPlate.sizeDelta = new Vector2(width, height);
            return height > 0f ? height : -Gap;
        }

        private static WorldCell NewCell()
        {
            WorldCell c = new WorldCell { Rect = DeckLook.Box(worldPlate, "World" + cells.Count, 0f, 0f, Cell - 2f, Cell - 2f) };
            c.Back = DeckLook.Plate(c.Rect, new Color(0f, 0f, 0f, 0f), true);
            c.Edge = UiKit.Image(UiKit.Fill(c.Rect, "Edge"), new Color(0f, 0f, 0f, 0f), UiGlyphs.Outline);
            c.Edge.type = Image.Type.Sliced;
            c.Icon = UiKit.Image(DeckLook.Box(c.Rect, "Icon", 4f, 4f, Cell - 10f, Cell - 10f), Color.white);
            c.Icon.preserveAspect = true;
            c.Dot = UiKit.Image(DeckLook.Box(c.Rect, "Dot", Cell - 12f, 1f, 9f, 9f), DeckLook.Amber, UiGlyphs.Dot);
            WorldCell tapped = c;
            Tap(c.Rect, ByFinger(() => GoTo(tapped.World)));
            return c;
        }

        private static void GoTo(int id)
        {
            if (id >= 0 && ClusterManager.Instance != null && id != ClusterManager.Instance.activeWorldId && ClusterManager.Instance.GetWorld(id) != null)
            {
                CameraController.Instance.ActiveWorldStarWipe(id);
            }
        }

        /// <summary>The worst opinion among the diagnostics the game shows for the asteroid (Normal when none warns).</summary>
        private static ColonyDiagnostic.DiagnosticResult.Opinion Worst(int world)
        {
            ColonyDiagnostic.DiagnosticResult.Opinion worst = ColonyDiagnostic.DiagnosticResult.Opinion.Normal;
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            if (utility == null || !utility.worldDiagnostics.TryGetValue(world, out List<ColonyDiagnostic> list))
            {
                return worst;
            }
            bool inhabited = Components.LiveMinionIdentities.GetWorldItems(world).Count > 0;
            foreach (ColonyDiagnostic d in list)
            {
                if ((inhabited || !ForDuplicants(d)) && Visible(utility, world, d) && Warns(d) && d.LatestResult.opinion < worst)
                {
                    worst = d.LatestResult.opinion;
                }
            }
            return worst;
        }

        // ---- Alerts ----

        /// <summary>The plate's height, 0 when there is nothing to show (the plate is then hidden).</summary>
        private static float RefreshAlerts(WorldContainer world)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            Sorted(screen, entries);
            CountReds();
            bool redAlert = world.AlertManager != null && world.AlertManager.IsRedAlertToggledOn();
            int folded = Options.Instance.SteamDeckAlertsShown;
            if (Big || Options.Instance.SteamDeckColumnLarge)
            {
                folded = Mathf.Min(folded, MaxExpandedBig);
            }
            int cap = !expanded ? folded : Big ? MaxExpandedBig : MaxExpanded;
            int used = 0;
            if (redAlert)
            {
                AlertRowView row = RowAt(used++);
                WorldContainer target = world;
                Show(row, null, DeckLook.Red, DeckText.RED_ALERT, DeckText.ON, true, new Color(190f / 255f, 52f / 255f, 44f / 255f, 0.9f));
                row.Name.color = Color.white;
                row.Title = null;
                row.HiddenKind = row.Persistent = false;
                row.OnTap = () =>
                {
                    target.AlertManager?.ToggleRedAlert(false);
                    nextRefresh = 0f;
                };
            }
            int listed = 0;
            for (; used < cap && listed < entries.Count; used++, listed++)
            {
                NotificationScreen.Entry entry = entries[listed];
                Notification n = entry.notifications[0];
                bool red = IsRed(n.Type);
                Color colour = red ? DeckLook.Red : n.Type == NotificationType.BadMinor ? DeckLook.Amber : DeckLook.Soft;
                AlertRowView row = RowAt(used);
                Show(row, screen.GetNotificationIcon(n.Type), colour, UiText.Plain(n.titleText),
                    entry.notifications.Count > 1 ? entry.notifications.Count.ToString() : string.Empty, red, red ? RedRowFill : new Color(0f, 0f, 0f, 0f));
                row.Title = n.titleText;
                row.HiddenKind = false;
                // A status alert (a building lacking resources) never expires: it would come straight back, so a swipe hides it.
                row.Persistent = !n.expires && n.Type != NotificationType.Messages;
                NotificationScreen.Entry chosen = entry;
                row.OnTap = () => NotificationScreen.Instance?.OnClick(chosen);
            }
            int more = entries.Count - listed;
            if (more == 0 && listed <= folded - (redAlert ? 1 : 0))
            {
                expanded = false;
            }
            float height = 4f + AlertRow * used;
            bool moreRow = more > 0 || expanded;
            alertMore.gameObject.SetActive(moreRow);
            if (moreRow)
            {
                alertMore.anchoredPosition = new Vector2(0f, -height);
                UiKit.SetText(alertMoreText, more > 0 ? string.Format(DeckText.PINS_MORE, more) : (string)DeckText.SHOW_LESS);
                height += MoreRow;
            }
            IReadOnlyList<string> hiddenKinds = Features.HideAlerts.On ? Features.HideAlerts.Hidden : null;
            int hiddenCount = hiddenKinds != null ? hiddenKinds.Count : 0;
            if (hiddenCount == 0)
            {
                listHidden = false;
            }
            hiddenLine.gameObject.SetActive(hiddenCount > 0);
            if (hiddenCount > 0)
            {
                hiddenLine.anchoredPosition = new Vector2(0f, -height);
                UiKit.SetText(hiddenText, Features.HideAlerts.HiddenCount(hiddenCount));
                height += MoreRow;
                if (listHidden)
                {
                    foreach (string title in hiddenKinds)
                    {
                        AlertRowView row = RowAt(used++);
                        row.Rect.anchoredPosition = new Vector2(0f, -height);
                        Show(row, Features.HideAlerts.EyeSlash, DeckLook.Grey, UiText.Plain(title), string.Empty, false, new Color(0f, 0f, 0f, 0f));
                        row.Name.color = DeckLook.Grey;
                        row.Title = title;
                        row.HiddenKind = true;
                        row.Persistent = false;
                        row.OnTap = null;
                        height += AlertRow;
                    }
                }
            }
            for (int i = used; i < alertRows.Count; i++)
            {
                alertRows[i].Rect.gameObject.SetActive(false);
                alertRows[i].OnTap = null;
                alertRows[i].Title = null;
                // A row turned off gets no pointer exit.
                alertRows[i].Hovered = false;
            }
            foreach (AlertRowView row in alertRows)
            {
                ShowActions(row);
            }
            height += 4f;
            bool any = used > 0 || hiddenCount > 0;
            alertPlate.gameObject.SetActive(any);
            alertPlate.sizeDelta = new Vector2(Width, height);
            alertEdge.color = redAlert ? new Color(1f, 140f / 255f, 120f / 255f, 0.6f)
                : redTitles.Count > 0 ? new Color(1f, 200f / 255f, 74f / 255f, 0.45f) : new Color(0f, 0f, 0f, 0f);
            return any ? height : 0f;
        }

        /// <summary>The alert row at <paramref name="index"/>, made when first needed, placed in the list's order.</summary>
        private static AlertRowView RowAt(int index)
        {
            while (alertRows.Count <= index)
            {
                alertRows.Add(NewAlertRow(alertRows.Count));
            }
            AlertRowView row = alertRows[index];
            row.Rect.anchoredPosition = new Vector2(0f, -(4f + AlertRow * index));
            return row;
        }

        private static AlertRowView NewAlertRow(int i)
        {
            AlertRowView row = new AlertRowView { Rect = DeckLook.Box(alertPlate, "Alert" + i, 0f, 4f + AlertRow * i, Width, AlertRow) };
            row.Fill = UiKit.Image(UiKit.Fill(row.Rect, "Fill"), new Color(0f, 0f, 0f, 0f), null, true);
            AlertRowView pressed = row;
            DeckPress press = row.Rect.gameObject.AddComponent<DeckPress>();
            press.OnTap = ByFinger(() => pressed.OnTap?.Invoke());
            press.OnHover = over =>
            {
                pressed.Hovered = over;
                ShowActions(pressed);
            };
            press.CanSwipe = () => pressed.Title != null && Features.HideAlerts.On;
            press.OnSwipe = () => ActByFinger(pressed, pressed.HiddenKind ? (System.Action<string>)HideAlerts.Show : TakeOff(pressed));
            row.Icon = UiKit.Image(DeckLook.Box(row.Rect, "Icon", 10f, 7f, 16f, 16f), Color.white);
            row.Icon.preserveAspect = true;
            row.Name = DeckLook.Text(DeckLook.Box(row.Rect, "Name", 33f, 5f, Width - 80f, 20f), "", false, 14, DeckLook.Soft);
            row.Name.overflowMode = TextOverflowModes.Ellipsis;
            row.Count = DeckLook.Text(DeckLook.Box(row.Rect, "Count", Width - 50f, 4f, 40f, 20f), "", false, 15, Color.white, true,
                TextAlignmentOptions.Right);
            if (i > 0)
            {
                UiKit.Image(DeckLook.Box(row.Rect, "Rule", 0f, 0f, Width, 1f), DeckLook.RowRule);
            }
            // One bare × at the row's end, which takes it off as a swipe does (Show on a hidden kind).
            float actionsWidth = ActionSize * 2f;
            row.Actions = DeckLook.Box(row.Rect, "Actions", Width - actionsWidth - 6f, 2f, actionsWidth, ActionSize);
            row.Dismiss = ActionButton(row.Actions, "Dismiss", UiGlyphs.Close, ActionSize, ByFinger(() => Act(pressed, TakeOff(pressed))));
            // To the column's edge and the row's full height.
            DeckLook.Reach(row.Dismiss, 4f, 2f, 6f, 2f);
            row.Show = DeckLook.Box(row.Actions, "Show", 0f, 0f, actionsWidth, ActionSize);
            DeckLook.Text(UiKit.Fill(row.Show, "Text"), HideAlerts.ShowText, true, 13, DeckLook.Soft, true, TextAlignmentOptions.Right);
            Tap(row.Show, ByFinger(() => Act(pressed, HideAlerts.Show)));
            row.Actions.gameObject.SetActive(false);
            return row;
        }

        /// <summary>
        /// The × (or Show on a hidden kind) on a row of an alert kind while the cursor is over it, and on every such row
        /// while the column is enlarged for a finger; the count moves left of it.
        /// </summary>
        private static void ShowActions(AlertRowView row)
        {
            bool open = (row.Hovered || Big) && row.Rect.gameObject.activeSelf && row.Title != null && Features.HideAlerts.On;
            row.Actions.gameObject.SetActive(open);
            float shift = open ? ActionSize - 4f : 0f;
            ((RectTransform)row.Count.transform.parent).anchoredPosition = new Vector2(Width - 50f - shift, -4f);
            ((RectTransform)row.Name.transform.parent).sizeDelta = new Vector2(Width - 80f - shift, 20f);
            if (open)
            {
                row.Dismiss.gameObject.SetActive(!row.HiddenKind);
                row.Show.gameObject.SetActive(row.HiddenKind);
            }
        }

        private static RectTransform ActionButton(RectTransform parent, string name, Sprite icon, float x, System.Action click)
        {
            RectTransform button = DeckLook.Box(parent, name, x, 0f, ActionSize, ActionSize);
            UiKit.Image(DeckLook.Box(button, "Icon", 6f, 6f, ActionSize - 12f, ActionSize - 12f), new Color(1f, 1f, 1f, 0.8f), icon).preserveAspect = true;
            Tap(button, click);
            return button;
        }

        private static bool Big => Time.unscaledTime < bigUntil || Options.Instance.SteamDeckColumnLarge && !expanded;

        /// <summary>A tap anywhere but on the enlarged column gives it back its normal size at once.</summary>
        private static void ShrinkOnTapElsewhere()
        {
            // Not while slim: a tap on the slim alerts deselects and brings the plate back already big.
            if (!Big || !Input.GetMouseButtonDown(0) || shownSlim)
            {
                return;
            }
            Camera camera = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            if (!On(worldPlate, camera) && !On(alertPlate, camera) && !On(diagPlate, camera) && !On(pinPlate, camera))
            {
                bigUntil = 0f;
            }
        }

        private static bool On(RectTransform plate, Camera camera)
        {
            return plate.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(plate, DeckTouch.Pointer, camera);
        }

        /// <summary>Taking an alert off: dismissed, or hidden when the game keeps it up while its cause lasts (it would come straight back).</summary>
        private static System.Action<string> TakeOff(AlertRowView row)
        {
            return row.Persistent ? (System.Action<string>)HideAlerts.Hide : HideAlerts.Dismiss;
        }

        /// <summary>
        /// Every click counts as a finger's (the Deck hands a tap over as a click): on the small plate it only enlarges it;
        /// on the enlarged one it acts and keeps it big.
        /// </summary>
        private static System.Action ByFinger(System.Action act)
        {
            return () =>
            {
                bool wasBig = Big;
                bigUntil = Time.unscaledTime + BigSeconds;
                if (wasBig)
                {
                    act();
                }
                nextRefresh = 0f;
            };
        }

        /// <summary>A swipe acts at either size and keeps the plate big.</summary>
        private static void ActByFinger(AlertRowView row, System.Action<string> action)
        {
            if (Big)
            {
                bigUntil = Time.unscaledTime + BigSeconds;
            }
            Act(row, action);
        }

        private static void Act(AlertRowView row, System.Action<string> action)
        {
            // The cursor stays over the row: the next alert moving up into it shows its icons too, for clicks in a row.
            string title = row.Title;
            if (title != null)
            {
                action(title);
            }
            nextRefresh = 0f;
        }

        private static void Show(AlertRowView row, Sprite icon, Color colour, string name, string count, bool bold, Color fill)
        {
            row.Rect.gameObject.SetActive(true);
            row.Icon.sprite = icon;
            row.Icon.enabled = icon != null;
            row.Icon.color = colour;
            UiKit.SetText(row.Name, name);
            row.Name.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            row.Name.color = DeckLook.Soft;
            UiKit.SetText(row.Count, count);
            row.Fill.color = fill;
        }

        /// <summary>The red alerts' titles; one the plate has not flashed for makes it flash when it comes.</summary>
        private static void CountReds()
        {
            redTitles.Clear();
            bool anyNew = false;
            foreach (NotificationScreen.Entry e in entries)
            {
                if (IsRed(e.notifications[0].Type))
                {
                    string title = e.notifications[0].titleText;
                    redTitles.Add(title);
                    anyNew |= !seenRed.Contains(title);
                }
            }
            seenRed.RemoveWhere(title => !redTitles.Contains(title));
            if (redTitles.Count > shownReds && shownReds >= 0 && anyNew)
            {
                flashUntil = Time.unscaledTime + 1.35f;
            }
            seenRed.UnionWith(redTitles);
            shownReds = redTitles.Count;
        }

        private static void Flash()
        {
            if (flashUntil <= Time.unscaledTime || alertEdge == null)
            {
                return;
            }
            float phase = Mathf.PingPong((flashUntil - Time.unscaledTime) / 0.225f, 1f);
            alertEdge.color = Color.Lerp(new Color(1f, 200f / 255f, 74f / 255f, 0.45f), new Color(1f, 90f / 255f, 70f / 255f, 1f), phase);
        }

        private static bool IsRed(NotificationType type) => type == NotificationType.Bad || type == NotificationType.DuplicantThreatening;

        private static int Rank(Notification n)
        {
            return IsRed(n.Type) ? 0 : n.Type == NotificationType.BadMinor ? 1 : 2;
        }

        /// <summary>The game's notification entries, red ones first, then the yellow ones, then the rest, newest first in each.</summary>
        private static void Sorted(NotificationScreen screen, List<NotificationScreen.Entry> into)
        {
            into.Clear();
            if (screen == null)
            {
                return;
            }
            foreach (NotificationScreen.Entry e in screen.entries)
            {
                if (e.notifications.Count > 0)
                {
                    into.Add(e);
                }
            }
            into.Sort((a, b) =>
            {
                int r = Rank(a.notifications[0]).CompareTo(Rank(b.notifications[0]));
                return r != 0 ? r : b.notifications[0].Time.CompareTo(a.notifications[0].Time);
            });
        }

        // ---- Slim ----

        /// <summary>One row per kind present (red, yellow, the rest), its count; the plate's height plus the gap, 0 when empty.</summary>
        private static float RefreshSlimAlerts(float y)
        {
            NotificationScreen screen = NotificationScreen.Instance;
            Sorted(screen, entries);
            CountReds();
            int reds = 0, yellows = 0, others = 0;
            foreach (NotificationScreen.Entry e in entries)
            {
                NotificationType type = e.notifications[0].Type;
                if (IsRed(type))
                {
                    reds++;
                }
                else if (type == NotificationType.BadMinor)
                {
                    yellows++;
                }
                else
                {
                    others++;
                }
            }
            int used = 0;
            used = SlimCount(used, reds, screen, NotificationType.Bad, DeckLook.Red);
            used = SlimCount(used, yellows, screen, NotificationType.BadMinor, DeckLook.Amber);
            used = SlimCount(used, others, screen, NotificationType.Messages, DeckLook.Soft);
            for (int i = used; i < slimCounts.Length; i++)
            {
                slimCounts[i].Rect.gameObject.SetActive(false);
            }
            slimAlerts.gameObject.SetActive(used > 0);
            if (used == 0)
            {
                return 0f;
            }
            float height = 4f + SlimRow * used + 4f;
            slimAlerts.anchoredPosition = new Vector2(Width - SlimWidth, -y);
            slimAlerts.sizeDelta = new Vector2(SlimWidth, height);
            return height + Gap;
        }

        private static int SlimCount(int used, int count, NotificationScreen screen, NotificationType type, Color colour)
        {
            if (count == 0)
            {
                return used;
            }
            SlimRowView row = slimCounts[used];
            row.Rect.gameObject.SetActive(true);
            row.Rect.anchoredPosition = new Vector2(0f, -(4f + SlimRow * used));
            row.Icon.sprite = screen != null ? screen.GetNotificationIcon(type) : null;
            row.Icon.color = colour;
            UiKit.SetText(row.Value, count.ToString());
            return used + 1;
        }

        private static void RefreshSlimPins(WorldContainer world, float now)
        {
            WorldInventory inventory = world.worldInventory;
            int shown = inventory != null ? Mathf.Min(MaxPins, RankIfDue(inventory, world.id, now)) : 0;
            for (int i = 0; i < MaxPins; i++)
            {
                SlimRowView row = slimPinRows[i];
                row.Rect.gameObject.SetActive(i < shown);
                if (i >= shown)
                {
                    continue;
                }
                Tag tag = ranked[i];
                float amount = inventory.GetAmount(tag, false);
                Tuple<Sprite, Color> icon = Def.GetUISprite(tag);
                row.Icon.sprite = icon?.first;
                row.Icon.color = icon != null ? icon.second : Color.white;
                Amount(tag, Assets.TryGetPrefab(tag), amount, out string number, out string unit);
                int dot = number.LastIndexOfAny(DecimalMarks);
                if (dot > 0 && number.Length - dot <= 2)
                {
                    number = number.Substring(0, dot);
                }
                UiKit.SetText(row.Value, number + "<size=70%><color=#aeb3c4>" + unit + "</color></size>");
                row.Value.color = amount > 0f ? Color.white : DeckLook.Grey4;
            }
            slimPins.gameObject.SetActive(shown > 0);
            slimPins.sizeDelta = new Vector2(SlimWidth, 4f + SlimRow * shown + 4f);
        }

        // ---- The game's details panel beside the slim column ----

        /// <summary>
        /// While slim, the details panel (and its side screen when it is not inside it) moves left until its right edge is a
        /// gap left of the column; otherwise, and when the column goes, it goes back where the game had it.
        /// </summary>
        private static void PlaceDetails(bool slim)
        {
            DetailsScreen details = DetailsScreen.Instance;
            if (!slim || details == null || !details.gameObject.activeInHierarchy)
            {
                if (movedDetails != null)
                {
                    movedDetails.anchoredPosition = detailsHome;
                    if (movedSide != null)
                    {
                        movedSide.anchoredPosition = sideHome;
                    }
                    movedDetails = movedSide = null;
                }
                return;
            }
            RectTransform rt = (RectTransform)details.transform;
            if (movedDetails == null)
            {
                movedDetails = rt;
                detailsHome = rt.anchoredPosition;
                RectTransform side = details.sideScreen != null ? details.sideScreen.transform as RectTransform : null;
                movedSide = side != null && !side.IsChildOf(rt) ? side : null;
                if (movedSide != null)
                {
                    sideHome = movedSide.anchoredPosition;
                }
            }
            layer.GetWorldCorners(corners);
            float limit = corners[2].x - (SlimWidth + Gap) * layer.lossyScale.x;
            rt.GetWorldCorners(corners);
            float dx = limit - corners[2].x;
            // Only ever leftwards: a panel the game drew further left already clears the column.
            if (dx > -0.5f * layer.lossyScale.x)
            {
                return;
            }
            Vector3 by = new Vector3(dx, 0f, 0f);
            rt.position += by;
            if (movedSide != null)
            {
                movedSide.position += by;
            }
        }

        /// <summary>The game shows it now (Always, or Alert only while it alerts), and it has not been muted.</summary>
        internal static bool Visible(ColonyDiagnosticUtility utility, int world, ColonyDiagnostic d)
        {
            if (utility.IsDiagnosticTutorialDisabled(d.id) || !utility.diagnosticDisplaySettings.TryGetValue(world, out Dictionary<string, ColonyDiagnosticUtility.DisplaySetting> settings)
                || !settings.TryGetValue(d.id, out ColonyDiagnosticUtility.DisplaySetting setting))
            {
                return false;
            }
            return setting == ColonyDiagnosticUtility.DisplaySetting.Always
                || setting == ColonyDiagnosticUtility.DisplaySetting.AlertOnly && Warns(d);
        }

        internal static bool Warns(ColonyDiagnostic d) => d.LatestResult.opinion < ColonyDiagnostic.DiagnosticResult.Opinion.Normal
            && d.LatestResult.opinion != ColonyDiagnostic.DiagnosticResult.Opinion.Unset;

        /// <summary>The diagnostic's name without the game's link markup (our labels draw rich text as written).</summary>
        internal static string Name(ColonyDiagnostic d) => UiText.Plain(d.name);

        /// <summary>A diagnostic or criterion message as plain text, without the game's leading indent and bullet.</summary>
        internal static string Message(string message) => UiText.Plain(message).Trim().TrimStart('•').Trim();

        /// <summary>Only meaningful with Duplicants on the asteroid.</summary>
        internal static bool ForDuplicants(ColonyDiagnostic d) => d is BreathabilityDiagnostic || d is FoodDiagnostic || d is StressDiagnostic || d is FarmDiagnostic;

        /// <summary>
        /// The value the game's diagnostics panel shows for <paramref name="d"/>, read from that panel's row (it keeps
        /// updating while shrunk), or empty when the row is not there (another asteroid).
        /// </summary>
        internal static string Value(ColonyDiagnostic d)
        {
            ColonyDiagnosticScreen screen = ColonyDiagnosticScreen.Instance;
            if (screen != null)
            {
                foreach (ColonyDiagnosticScreen.DiagnosticRow row in screen.diagnosticRows)
                {
                    if (row.diagnostic == d && row.valueLabel != null)
                    {
                        return UiText.Plain(row.valueLabel.text);
                    }
                }
            }
            return string.Empty;
        }

        // ---- Diagnostics ----

        /// <summary>The asteroid's diagnostics needing attention, the worst first; the plate's height, 0 when there are none.</summary>
        private static float RefreshDiagnostics(WorldContainer world)
        {
            troubled.Clear();
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            if (utility != null && utility.worldDiagnostics.TryGetValue(world.id, out List<ColonyDiagnostic> list))
            {
                bool inhabited = Components.LiveMinionIdentities.GetWorldItems(world.id).Count > 0;
                foreach (ColonyDiagnostic d in list)
                {
                    if ((inhabited || !ForDuplicants(d)) && Visible(utility, world.id, d) && Warns(d))
                    {
                        troubled.Add(d);
                    }
                }
                troubled.Sort((a, b) => a.LatestResult.opinion.CompareTo(b.LatestResult.opinion));
            }
            int shown = Mathf.Min(MaxDiagnostics, troubled.Count);
            for (int i = 0; i < MaxDiagnostics; i++)
            {
                DiagRowView row = diagRows[i];
                row.Rect.gameObject.SetActive(i < shown);
                if (i >= shown)
                {
                    row.Id = null;
                    continue;
                }
                ColonyDiagnostic d = troubled[i];
                row.Id = d.id;
                row.Bar.color = DeckColonyPanel.Severity(d);
                row.Icon.sprite = !string.IsNullOrEmpty(d.icon) ? Assets.GetSprite(d.icon) : null;
                row.Icon.enabled = row.Icon.sprite != null;
                UiKit.SetText(row.Name, Name(d));
                UiKit.SetText(row.Value, Value(d));
            }
            if (shown == 0)
            {
                return 0f;
            }
            float height = 8f + DiagRow * shown;
            diagPlate.sizeDelta = new Vector2(Width, height);
            return height;
        }

        // ---- Pins ----

        private static ResourceTracker Tracker(int world, Tag tag)
        {
            if (!trackers.TryGetValue(tag, out ResourceTracker tracker))
            {
                tracker = TrackerTool.Instance != null ? TrackerTool.Instance.GetResourceStatistic(world, tag) : null;
                trackers[tag] = tracker;
            }
            return tracker;
        }

        /// <summary>Change over the last cycle (negative: falling), or 0 without history.</summary>
        internal static float PerCycle(int world, Tag tag)
        {
            ResourceTracker tracker = Tracker(world, tag);
            return tracker != null ? tracker.GetDelta(600f) : 0f;
        }

        private static void Rank(WorldInventory inventory, int world)
        {
            ranked.Clear();
            ranked.AddRange(inventory.pinnedResources);
            // Stable: equal keys keep the order pinned.
            List<KeyValuePair<float, Tag>> keyed = new List<KeyValuePair<float, Tag>>(ranked.Count);
            for (int i = 0; i < ranked.Count; i++)
            {
                Tag tag = ranked[i];
                float amount = inventory.GetAmount(tag, false);
                float delta = PerCycle(world, tag);
                float key;
                if (amount <= 0f)
                {
                    key = 3e9f;
                }
                else if (delta < 0f)
                {
                    key = amount / -delta;
                }
                else if (delta > 0f)
                {
                    key = 1e9f;
                }
                else
                {
                    key = 2e9f;
                }
                keyed.Add(new KeyValuePair<float, Tag>(key + i * 1e-3f, tag));
            }
            keyed.Sort((a, b) => a.Key.CompareTo(b.Key));
            ranked.Clear();
            foreach (KeyValuePair<float, Tag> pair in keyed)
            {
                ranked.Add(pair.Value);
            }
        }

        /// <summary>Ranks the pins when due or changed; how many rows to show.</summary>
        private static int RankIfDue(WorldInventory inventory, int world, float now)
        {
            if (now >= nextRank || ranked.Count != inventory.pinnedResources.Count || !ranked.TrueForAll(inventory.pinnedResources.Contains))
            {
                nextRank = now + RankSeconds;
                Rank(inventory, world);
            }
            return ranked.Count;
        }

        /// <summary>
        /// Every pin, in a list as tall as the room between <paramref name="top"/> (the plate's top in the column) and the
        /// corner buttons allows; more than fits scroll. "+ Pin resources" follows.
        /// </summary>
        private static void RefreshPins(WorldContainer world, float now, float top)
        {
            WorldInventory inventory = world.worldInventory;
            if (inventory == null)
            {
                return;
            }
            int count = RankIfDue(inventory, world.id, now);
            for (int i = 0; i < Mathf.Max(count, pins.Count); i++)
            {
                PinRowView row = PinAt(i);
                if (i >= count)
                {
                    row.Rect.gameObject.SetActive(false);
                    continue;
                }
                row.Rect.gameObject.SetActive(true);
                Tag tag = ranked[i];
                float amount = inventory.GetAmount(tag, false);
                Fill(row, tag, amount, PerCycle(world.id, tag));
            }
            float screen = ((RectTransform)layer.parent).rect.height;
            float room = Mathf.Max(0f, (screen - Top - BottomClear) / layer.localScale.y - top - PinButton);
            float list = count > 0 ? 8f + PinRow * count : 0f;
            float view = Mathf.Min(list, Mathf.Max(PinRow, Mathf.Floor((room - 8f) / PinRow) * PinRow + 8f));
            if (!Mathf.Approximately(pinScroll.ViewHeight, view))
            {
                pinScroll.Resize(0f, 0f, Width, view);
            }
            if (!Mathf.Approximately(pinScroll.ContentHeight, list))
            {
                pinScroll.ContentHeight = list;
            }
            moreRow.anchoredPosition = new Vector2(0f, -view);
            moreRule.enabled = count > 0;
            pinPlate.sizeDelta = new Vector2(Width, view + PinButton);
            // Enlarged with a long alerts list, pins that would cover the corner buttons step aside.
            pinPlate.gameObject.SetActive(count == 0 || room >= PinRow + 8f);
        }

        /// <summary>The pin row at <paramref name="index"/>, made when first needed.</summary>
        private static PinRowView PinAt(int index)
        {
            while (pins.Count <= index)
            {
                int i = pins.Count;
                PinRowView row = new PinRowView { Rect = DeckLook.Box(pinScroll.Content, "Pin" + i, 10f, 4f + PinRow * i, Width - 20f, PinRow) };
                row.Icon = UiKit.Image(DeckLook.Box(row.Rect, "Icon", 0f, 3.5f, 18f, 18f), Color.white);
                row.Icon.preserveAspect = true;
                row.Name = DeckLook.Text(DeckLook.Box(row.Rect, "Name", 24f, 4f, 96f, 17f), "", false, 12, DeckLook.Grey3);
                row.Name.overflowMode = TextOverflowModes.Ellipsis;
                row.Amount = DeckLook.Text(DeckLook.Box(row.Rect, "Amount", 110f, 2f, 52f, 20f), "", false, 15, Color.white, true, TextAlignmentOptions.Right);
                row.Unit = DeckLook.Text(DeckLook.Box(row.Rect, "Unit", 166f, 5f, 16f, 16f), "", false, 12, DeckLook.Grey);
                row.Runway = DeckLook.Text(DeckLook.Box(row.Rect, "Runway", 182f, 4f, 48f, 17f), "", false, 13, DeckLook.Grey, false, TextAlignmentOptions.Right);
                pins.Add(row);
            }
            return pins[index];
        }

        private static void Fill(PinRowView row, Tag tag, float amount, float delta)
        {
            GameObject prefab = Assets.TryGetPrefab(tag);
            Tuple<Sprite, Color> icon = Def.GetUISprite(tag);
            row.Icon.sprite = icon?.first;
            row.Icon.color = icon != null ? icon.second : Color.white;
            UiKit.SetText(row.Name, tag.ProperNameStripLink());
            Amount(tag, prefab, amount, out string number, out string unit);
            UiKit.SetText(row.Amount, number);
            UiKit.SetText(row.Unit, unit);
            Color zero = new Color(DeckLook.Grey.r, DeckLook.Grey.g, DeckLook.Grey.b, 0.6f);
            row.Amount.color = amount > 0f ? Color.white : zero;
            row.Unit.color = amount > 0f ? DeckLook.Grey : zero;
            if (delta < 0f && amount > 0f)
            {
                float cycles = amount / -delta;
                UiKit.SetText(row.Runway, "▼ " + GameUtil.GetFormattedInt(Mathf.Floor(cycles)) + " " + (string)DeckText.CYCLES_SHORT);
                row.Runway.color = cycles < 5f ? DeckLook.Red : cycles < 20f ? DeckLook.Amber : DeckLook.Grey;
            }
            else
            {
                UiKit.SetText(row.Runway, delta > 0f ? "▲" : string.Empty);
                row.Runway.color = DeckLook.Grey;
            }
        }

        /// <summary>Units for counted items, pounds when the game is set to them, tonnes from 1,000 kg, else kilograms; food in the game's calories.</summary>
        internal static void Amount(Tag tag, GameObject prefab, float amount, out string number, out string unit)
        {
            KPrefabID id = prefab != null ? prefab.GetComponent<KPrefabID>() : null;
            if (HasAny(tag, id, GameTags.DisplayAsCalories))
            {
                number = GameUtil.GetFormattedCaloriesForItem(tag, amount, false);
                unit = string.Empty;
                return;
            }
            // A material is a mass even when it is in a counted category too: Polluted Dirt is compostable.
            if (HasAny(tag, id, GameTags.DisplayAsUnits) && ElementLoader.GetElement(tag) == null)
            {
                number = GameUtil.GetFormattedInt(amount);
                unit = DeckText.UNITS_SHORT;
                return;
            }
            if (GameUtil.massUnit == GameUtil.MassUnit.Pounds)
            {
                number = GameUtil.GetFormattedMass(amount, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Kilogram, false, "#,0");
                unit = DeckText.POUNDS_SHORT;
            }
            else if (amount >= 1000f)
            {
                number = GameUtil.GetFormattedMass(amount, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Tonne, false, "#,0.0");
                unit = DeckText.TONNES_SHORT;
            }
            else
            {
                number = GameUtil.GetFormattedMass(amount, GameUtil.TimeSlice.None, GameUtil.MetricMassFormat.Kilogram, false, "#,0.#");
                unit = DeckText.KG_SHORT;
            }
        }

        private static readonly Dictionary<KeyValuePair<Tag, TagSet>, bool> tagged = new Dictionary<KeyValuePair<Tag, TagSet>, bool>();

        /// <summary>The item, or one of its tags (its category), is in <paramref name="set"/> (cached per item).</summary>
        private static bool HasAny(Tag tag, KPrefabID id, TagSet set)
        {
            KeyValuePair<Tag, TagSet> key = new KeyValuePair<Tag, TagSet>(tag, set);
            if (!tagged.TryGetValue(key, out bool has))
            {
                has = set.Contains(tag);
                if (!has && id != null)
                {
                    foreach (Tag t in set)
                    {
                        if (id.HasTag(t))
                        {
                            has = true;
                            break;
                        }
                    }
                }
                tagged[key] = has;
            }
            return has;
        }

        public static void Pressed(global::Action action)
        {
        }

        public static void Forget()
        {
            PlaceDetails(false);
            layer = null;
            group = null;
            alertEdge = null;
            cells.Clear();
            ranked.Clear();
            entries.Clear();
            trackers.Clear();
            redTitles.Clear();
        }
    }
}
