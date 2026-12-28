using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Space;
using OniKit.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// The starmap's panel (Spaced Out), in the right column's place while the game's starmap is open: the rockets and
    /// places on it, a search by name or resource, and what is selected, with its settings. The map stays the game's
    /// (<see cref="ClusterMapScreen"/>): what is selected, the choice of a destination and its rules are read from it and done through it.
    /// The game's details panel stays open out of sight, and what this panel does not draw itself is borrowed from it. If anything
    /// here fails, the game's own panel, names and tooltips are back until the map is closed.
    /// </summary>
    internal sealed class PcStarmap : PcPart
    {
        private const float Width = PcColumn.Width;
        private const float RefreshSeconds = 0.25f;
        private const float ListSeconds = 1f;

        private static PcStarmap shown;

        /// <summary>The parts of the page the player opened (kept from one place to the next).</summary>
        private static bool detailsOpen, settingsOpen;

        private readonly PcEmbed borrowed = new PcEmbed();
        private readonly PcSecondCard second = new PcSecondCard();
        private readonly PcStarmapTip tip = new PcStarmapTip();
        private readonly List<PcSpot> spots = new List<PcSpot>();
        private readonly List<DiscoveryLog.RowSpec> log = new List<DiscoveryLog.RowSpec>();
        private readonly Dictionary<string, float> offsets = new Dictionary<string, float>();

        private RectTransform root;
        private RectTransform panel;
        private RectTransform popup;
        private UiScroll scroll;
        private PcPage head;
        private PcPage page;
        private RectTransform embedHolder;
        private TMP_InputField field;

        private string query = string.Empty;
        private bool discoveries;
        private DiscoveryLog.Open opened;
        private bool renaming;
        private string pageKey;

        private ClusterGridEntity selected;
        private ClusterDestinationSelector choosing;
        private bool drawn;
        private int shape;
        private float ownHeight;
        private float nextRefresh;
        private float nextList;

        private static PcTheme T => PcTheme.Current;

        private static ClusterMapScreen Map => ClusterMapScreen.Instance;

        public override string Name => "Starmap";

        public override PcSurface Surface => PcSurface.Page;

        /// <summary>This panel stands for the game's now: the map is open and nothing went wrong.</summary>
        public static bool Serves => shown != null && !shown.Failed && !Broken && PcLayout.StarmapOpen && PcHudLayer.Shown;

        /// <summary>Something failed: the game's own pieces show until the map is closed.</summary>
        public static bool Broken { get; private set; }

        /// <summary>What is selected on the map; null when nothing is, or when it is no more.</summary>
        public static ClusterGridEntity Selected => Map.m_selectedEntity != null ? Map.m_selectedEntity : null;

        /// <summary>What a destination is being chosen for, or null.</summary>
        public static ClusterDestinationSelector Choosing =>
            Map.GetMode() == ClusterMapScreen.Mode.SelectDestination && Map.m_destinationSelector != null ? Map.m_destinationSelector : null;

        /// <summary>The panel, x right and y down from the screen's top left; empty when it is not drawn.</summary>
        public static Rect PanelRect
        {
            get
            {
                RectTransform rt = shown?.panel;
                return rt != null ? new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y, rt.sizeDelta.x, rt.sizeDelta.y) : default;
            }
        }

        /// <summary>The mouse is over the panel or a card beside it.</summary>
        public static bool CoversMouse => shown != null && (Over(shown.panel) || Over(shown.second.Card));

        private static bool Over(RectTransform rt) => rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, KInputManager.GetMousePos(), null);

        public override void Build(RectTransform holder)
        {
            root = holder;
            tip.Build(holder);
            shown = this;
        }

        public override void Tick()
        {
            if (!PcLayout.StarmapOpen)
            {
                Broken = false;
            }
            if (!Serves)
            {
                if (drawn)
                {
                    Close();
                    query = string.Empty;
                    discoveries = false;
                    offsets.Clear();
                }
                return;
            }
            try
            {
                Follow();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        /// <summary>The game's own starmap from here on, until it is closed.</summary>
        internal static void Fail(Exception e)
        {
            Log.WarnOnce("PcHud.Starmap", e);
            Broken = true;
            PcHudLayer.GiveBackStarmap();
            try
            {
                shown?.Close();
            }
            catch (Exception again)
            {
                Log.WarnOnce("PcHud.StarmapClose", again);
            }
        }

        private void Close()
        {
            drawn = false;
            borrowed.GiveBack();
            second.Drop();
            PcGamePanel.Release();
            tip.Clear();
            UiKit.Destroy(panel);
            panel = popup = embedHolder = null;
            scroll = null;
            head = page = null;
            field = null;
            selected = null;
            choosing = null;
            renaming = false;
            spots.Clear();
            DiscoveryLog.Elsewhere = false;
        }

        public override void Forget()
        {
            Close();
            query = string.Empty;
            discoveries = false;
            offsets.Clear();
            Broken = false;
            root = null;
            shown = null;
        }

        // ---- Following the map ----

        private void Follow()
        {
            DiscoveryLog.Elsewhere = true;
            ClusterGridEntity now = Selected;
            ClusterDestinationSelector choice = Choosing;
            // The game's panel takes a frame to turn to a new object; its settings are not read before.
            bool other = !ReferenceEquals(now, selected) || !ReferenceEquals(choice, choosing);
            if (!drawn || other && (now == null || Ready(now)))
            {
                if (!ReferenceEquals(now, selected))
                {
                    renaming = false;
                    PcSettings.Reset();
                }
                selected = now;
                choosing = choice;
                drawn = true;
                Draw();
            }
            else if (selected == null && !ReferenceEquals(selected, null))
            {
                // Gone while selected (a rocket taken apart, a place used up).
                Deselect();
                selected = null;
                Draw();
            }
            else if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                if (Shape() != shape)
                {
                    if (!PcHold.Holds(panel) && !PcHold.Holds(second.Card) && popup == null)
                    {
                        Draw();
                    }
                }
                else
                {
                    head.Refresh();
                    page.Refresh();
                    Fit();
                    second.Fit();
                }
            }
            else
            {
                borrowed.Skin.Tick();
                second.Tick();
            }
            tip.Tick(Map);
        }

        private static bool Ready(ClusterGridEntity entity)
        {
            return DetailsScreen.Instance == null || !DetailsScreen.Instance.gameObject.activeInHierarchy || DetailsScreen.Instance.target == entity.gameObject;
        }

        /// <summary>The game's panel shows what is selected: its settings and details can be read.</summary>
        private bool HasDetails => selected != null && DetailsScreen.Instance != null && DetailsScreen.Instance.gameObject.activeInHierarchy && DetailsScreen.Instance.target == selected.gameObject;

        /// <summary>A number that changes when the panel must be drawn again (not when a value in it changes).</summary>
        private int Shape()
        {
            int n = Mathf.RoundToInt(PcLayout.Width + PcLayout.Height);
            if (choosing != null)
            {
                return n;
            }
            if (selected != null)
            {
                Prepare();
                n = n * 31 + PcStarmapData.NameOf(selected).GetHashCode();
                n = n * 31 + (HasDetails ? 1 : 0);
                if (selected is Clustercraft craft)
                {
                    n = (n * 31 + (int)craft.Status) * 31 + PcStarmapData.Status(craft).GetHashCode();
                    n = (n * 31 + PcStarmapData.Selector(craft).GetDestination().GetHashCode()) * 31 + (PcStarmapData.Arrival(craft).Length > 0 ? 1 : 0);
                    n = n * 31 + (Returning(craft) ? 1 : 0) + (PcStarmapData.Traveler(craft).RemainingTravelNodes() > craft.ModuleInterface.RangeInTiles ? 2 : 0);
                }
                else
                {
                    foreach (ClusterGridEntity here in Here(selected))
                    {
                        n = n * 31 + here.GetInstanceID();
                    }
                }
                if (HasDetails)
                {
                    foreach (SideScreenContent screen in PcSettings.Screens())
                    {
                        n = n * 31 + screen.GetInstanceID();
                    }
                    foreach (KIconButtonMenu.ButtonInfo action in PcSelection.Actions())
                    {
                        n = n * 31 + (action.text ?? string.Empty).GetHashCode() + (action.isInteractable ? 1 : 0);
                    }
                    foreach (StatusItemGroup.Entry entry in Warnings())
                    {
                        n = n * 31 + entry.item.Id.GetHashCode();
                    }
                    n = n * 31 + PcGamePanel.Shape(PcGamePanel.Info) + (detailsOpen ? PcGamePanel.Shape(PcGamePanel.Properties) : 0);
                    n = n * 31 + (DetailsScreen.Instance.sideScreen2.activeSelf ? 1 : 0);
                }
                return n;
            }
            if (discoveries)
            {
                if (!DiscoveryLog.HasRows)
                {
                    return ~n;
                }
                DiscoveryLog.Collect(log, opened);
                foreach (DiscoveryLog.RowSpec row in log)
                {
                    n = ((n * 31 + row.Name.GetHashCode()) * 31 + (row.Value ?? string.Empty).GetHashCode()) * 31 + (row.Line ?? string.Empty).GetHashCode();
                }
                return n;
            }
            if (Time.unscaledTime >= nextList)
            {
                nextList = Time.unscaledTime + ListSeconds;
                PcStarmapData.List(spots);
            }
            foreach (PcSpot spot in spots)
            {
                n = (n * 31 + spot.Entity.GetInstanceID()) * 31 + spot.Name.GetHashCode();
                // A time beside the name takes room from it.
                n = n * 31 + (spot.Entity is Clustercraft craft && PcStarmapData.Flying(craft) ? 1 : 0);
            }
            return n * 31 + (DiscoveryLog.HasRows ? 1 : 0);
        }

        // ---- What a click does ----

        private static void Select(ClusterGridEntity entity)
        {
            if (entity != null)
            {
                Map.SelectEntity(entity);
                PcStarmapMap.Show(entity.Location);
            }
        }

        private static void Deselect()
        {
            Map.SetSelectedEntity(null);
            Map.m_selectedHex = null;
            Map.UpdateVis();
        }

        private static void Cancel()
        {
            // Opened only to choose (a launcher's button): the map closes with the choice, as the game does.
            if (!Map.TryHandleCancel())
            {
                ManagementMenu.Instance.CloseAll();
            }
        }

        /// <summary>One step back for Esc: the choice of a destination, what is selected, the page or the search; false when the map should close.</summary>
        internal static bool Back()
        {
            if (shown == null || !Serves)
            {
                return false;
            }
            if (shown.popup != null)
            {
                shown.ClosePopup();
            }
            else if (Choosing != null)
            {
                return Map.TryHandleCancel();
            }
            else if (Selected != null)
            {
                Deselect();
            }
            else if (shown.discoveries || shown.query.Length > 0)
            {
                shown.discoveries = false;
                shown.query = string.Empty;
                shown.Draw();
            }
            else
            {
                return false;
            }
            return true;
        }

        internal static bool Find()
        {
            if (shown == null || shown.field == null)
            {
                return false;
            }
            shown.field.ActivateInputField();
            return true;
        }

        // ---- The panel ----

        private void Draw()
        {
            using PcTheme.Scope onPage = PcTheme.On(PcSurface.Page);
            if (scroll != null && pageKey != null)
            {
                offsets[pageKey] = scroll.Offset;
            }
            borrowed.GiveBack();
            second.Drop();
            PcStarmapMap.Point(null);
            UiKit.Destroy(panel);
            popup = embedHolder = null;
            field = null;
            bool list = choosing == null && selected == null && !discoveries;
            PcLayout.ColumnLeft = PcLayout.Right - Width;
            panel = PcKit.Panel(root, "Starmap", PcLayout.ColumnLeft, PcColumn.Top, Width, Room, PcPanelKind.Solid);
            PcStarmapScreen screen = panel.gameObject.AddComponent<PcStarmapScreen>();
            screen.ConsumeMouseScroll = true;
            screen.Activate();
            // Its title is the search field, so every part that is no control moves it.
            WindowMove.On(panel.gameObject, panel, "Starmap").Placed = second.Follow;
            if (choosing == null)
            {
                PcKit.Band(panel, Width, BandHeight);
            }
            head = new PcPage(panel, Width);
            pageKey = choosing != null ? "choosing" : selected != null ? selected.GetInstanceID().ToString(CultureInfo.InvariantCulture) : discoveries ? "discoveries" : "list";
            if (list)
            {
                DrawSearch();
            }
            else if (choosing != null)
            {
                DrawChoosing();
            }
            else
            {
                DrawBack();
                if (selected != null)
                {
                    DrawHeader();
                }
                else
                {
                    DrawDiscoveriesHeader();
                }
            }
            scroll = UiScroll.Create(panel, "Body", 0f, head.Y, Width, 10f);
            PcKit.ThemeScrollbar(scroll);
            FillBody();
            PcStarmapMap.Find(list && query.Trim().Length > 0 ? Hits().Select(hit => hit.Spot.Entity.Location) : null);
            if (HasDetails && choosing == null)
            {
                second.Draw(root, panel, page.Width - 20f, PcLayout.Height - PcLayout.Margin);
            }
            shape = Shape();
            nextRefresh = Time.unscaledTime + RefreshSeconds;
        }

        private static float Room => PcLayout.Height - PcLayout.Margin - PcColumn.Top;

        /// <summary>The part that scrolls; typing in the search draws only this again.</summary>
        private void FillBody()
        {
            foreach (Transform old in scroll.Content)
            {
                UiKit.Destroy((RectTransform)old);
            }
            Transform foot = panel.Find("Foot");
            if (foot != null)
            {
                UiKit.Destroy((RectTransform)foot);
            }
            page = new PcPage(scroll.Content, Width - UiScroll.BarWidth);
            float footH = 0f;
            if (choosing == null)
            {
                if (selected is Clustercraft craft)
                {
                    DrawRocket(craft);
                }
                else if (selected != null)
                {
                    footH = DrawPlace();
                }
                else if (discoveries)
                {
                    DrawDiscoveries();
                }
                else
                {
                    footH = DrawList();
                }
            }
            page.Space(choosing != null ? 0f : 10f);
            ownHeight = page.Y;
            footHeight = footH;
            Fit();
            if (offsets.TryGetValue(pageKey, out float offset))
            {
                scroll.SetOffset(offset);
            }
        }

        private float footHeight;

        /// <summary>As tall as what it says, up to the bottom of the screen; the whole list keeps the full height.</summary>
        private void Fit()
        {
            float embedded = 0f;
            if (embedHolder != null)
            {
                embedded = borrowed.Fit() + 12f;
                borrowed.Skin.Scan();
                borrowed.Skin.Tick();
                embedHolder.sizeDelta = new Vector2(embedHolder.sizeDelta.x, embedded);
            }
            float top = head.Y;
            float all = ownHeight + embedded;
            float room = Room - top - footHeight;
            bool full = choosing == null && selected == null && !discoveries && query.Trim().Length == 0;
            float h = full ? room : Mathf.Min(all, room);
            if (Mathf.Abs(scroll.ContentHeight - all) > 0.5f || Mathf.Abs(scroll.Viewport.sizeDelta.y - h) > 0.5f)
            {
                scroll.Resize(0f, top, Width, h);
                scroll.ContentHeight = all;
                panel.sizeDelta = new Vector2(Width, top + h + footHeight);
            }
            if (panel.Find("Foot") is RectTransform foot)
            {
                foot.anchoredPosition = new Vector2(0f, -(top + h));
            }
        }

        // ---- The list and the search ----

        /// <summary>The band behind the search or the way back, in a theme that has one.</summary>
        private const float BandHeight = 72f;

        /// <summary>From the top to what stands under them.</summary>
        private static float Below(float usual) => T.Band.a > 0f ? BandHeight + 14f : usual;

        private void DrawSearch()
        {
            RectTransform box = PcKit.Rect(panel, "Search", 14f, 14f, Width - 28f, 44f);
            UiKit.Image(box, T.FieldBack(0.35f), PcShapes.Fill(T.RadiusS, 0f), true);
            Image edge = UiKit.Image(UiKit.Fill(box, "Edge"), T.EdgeOf(T.Line2), PcShapes.Outline(T.RadiusS, 0f, 1.5f));
            PcKit.Icon(box, "Lens", PcGlyphs.Lens, 13f, 12f, 20f, 20f, T.T2);
            TMP_InputField made = field = PcPage.Field(box, query, PcStarmapText.Find, 40, 42f, Width - 28f - 54f, 44f, TextAlignmentOptions.Left);
            made.restoreOriginalTextOnEscape = false;
            made.onSelect.Listen(_ => edge.color = T.Focus);
            made.onDeselect.Listen(_ => edge.color = T.EdgeOf(T.Line2));
            made.onValueChanged.Listen(text => Guard(() => Typed(made, text)));
            made.onSubmit.Listen(_ => Guard(() =>
            {
                Hit first = query.Trim().Length > 0 ? Hits().FirstOrDefault() : null;
                if (first != null)
                {
                    Select(first.Spot.Entity);
                }
            }));
            PcStepKeys keys = made.gameObject.AddComponent<PcStepKeys>();
            keys.Field = made;
            keys.Step = _ => { };
            keys.Escape = () => Guard(() =>
            {
                made.text = string.Empty;
                made.DeactivateInputField();
            });
            PcKit.Clear(made);
            head.Space(Below(64f));
        }

        private void Typed(TMP_InputField from, string text)
        {
            if (from != field || text == query)
            {
                return;
            }
            query = text;
            offsets.Remove("list");
            FillBody();
            scroll.SetOffset(0f);
            PcStarmapMap.Find(query.Trim().Length > 0 ? Hits().Select(hit => hit.Spot.Entity.Location) : null);
        }

        /// <summary>What a control of the panel runs outside its <see cref="Tick"/>.</summary>
        private static void Guard(System.Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private sealed class Hit
        {
            public PcSpot Spot;

            /// <summary>The resource that was looked for; none when the name matches.</summary>
            public KeyValuePair<string, float>? Found;
        }

        /// <summary>Names first, then the places with the most of a resource.</summary>
        private IEnumerable<Hit> Hits()
        {
            string wanted = query.Trim();
            List<Hit> hits = new List<Hit>();
            foreach (PcSpot spot in spots)
            {
                if (spot.Entity == null)
                {
                    continue;
                }
                if (Matches(spot.Name, wanted))
                {
                    hits.Add(new Hit { Spot = spot });
                }
                else if (spot.Contents != null)
                {
                    foreach (KeyValuePair<string, float> content in spot.Contents)
                    {
                        if (Matches(content.Key, wanted))
                        {
                            hits.Add(new Hit { Spot = spot, Found = content });
                            break;
                        }
                    }
                }
            }
            return hits.OrderByDescending(hit => hit.Found != null ? hit.Found.Value.Value : 2f);
        }

        private static bool Matches(string text, string wanted) => CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, wanted, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

        /// <summary>Returns the height of the line under the list.</summary>
        private float DrawList()
        {
            if (spots.Count == 0 || Time.unscaledTime >= nextList)
            {
                nextList = Time.unscaledTime + ListSeconds;
                PcStarmapData.List(spots);
            }
            if (query.Trim().Length > 0)
            {
                bool any = false;
                foreach (Hit hit in Hits())
                {
                    PcSpot spot = hit.Spot;
                    bool resource = hit.Found != null;
                    string value = resource ? PcStarmapData.Share(hit.Found.Value) : spot.Kind == PcSpotKind.Rocket ? (string)PcStarmapText.Rocket : PcStarmapData.Hexes(spot.Hexes);
                    SpotRow(spot.Entity, spot.Name, spot.Beside ? () => PcStarmapData.PlaceOf(spot) : (Func<string>)null, () => value, resource ? T.T0 : T.T2);
                    any = true;
                }
                if (!any)
                {
                    page.Row(PcStarmapText.NothingFound, null, null, null, null, null, 0f, 0f, T.T2);
                }
                return 0f;
            }
            PcSpotKind? kind = null;
            foreach (PcSpot spot in spots)
            {
                if (spot.Entity == null || spot.Beside)
                {
                    continue;
                }
                if (kind != spot.Kind)
                {
                    Caption(spot.Kind == PcSpotKind.Rocket ? PcStarmapText.Rockets : spot.Kind == PcSpotKind.Asteroid ? PcStarmapText.Asteroids : PcStarmapText.Space, kind == null);
                    kind = spot.Kind;
                }
                ClusterGridEntity entity = spot.Entity;
                if (entity is Clustercraft craft)
                {
                    SpotRow(entity, spot.Name, () => PcStarmapData.Status(craft), () => PcStarmapData.Arrival(craft), T.T0);
                }
                else if (spot.Kind == PcSpotKind.Asteroid)
                {
                    SpotRow(entity, spot.Name, null, () => PcStarmapData.Duplicants(entity), T.T2);
                }
                else
                {
                    string hexes = PcStarmapData.Hexes(spot.Hexes);
                    ClusterDestinationSelector flying = entity.Layer == EntityLayer.Payload ? entity.GetComponent<ClusterDestinationSelector>() : null;
                    SpotRow(entity, spot.Name, flying != null ? () => flying != null ? string.Format(PcStarmapText.FlyingTo, PcStarmapData.DestinationName(flying)) : string.Empty : (Func<string>)null, () => hexes, T.T2);
                }
            }
            if (!DiscoveryLog.HasRows)
            {
                return 0f;
            }
            RectTransform foot = PcKit.Rect(panel, "Foot", 0f, 0f, Width, 58f);
            PcKit.Rule(foot, "Rule", 18f, 0f, Width - 36f, 1f);
            PcPage under = new PcPage(foot, Width);
            under.Space(6f);
            Line(under, Assets.GetSprite("OverviewUI_database_icon"), T.T1, PcStarmapText.Discoveries, null, () =>
            {
                if (!DiscoveryLog.HasRows)
                {
                    return string.Empty;
                }
                DiscoveryLog.Count(out int explored, out int all);
                return string.Format(SpaceDiscoveriesText.LogCountFormat, explored, all);
            }, T.T0, () =>
            {
                discoveries = true;
                Draw();
            });
            page.Every(under.Refresh);
            return 58f;
        }

        private void Caption(string text, bool first)
        {
            page.Space(first ? 6f : 16f);
            PcKit.Caption(page.Content, text, PcPage.Side + (T.Section.a > 0f ? 0f : 2f), page.Y, page.Inner);
            page.Space(T.Section.a > 0f ? 28f : 24f);
        }

        private void SpotRow(ClusterGridEntity entity, string name, Func<string> under, Func<string> value, Color colour)
        {
            Sprite picture = PcStarmapData.PictureOf(entity);
            PcButton button = Line(page, picture, PcStarmapData.TintOf(picture), name, under, value, colour, () => Select(entity), entity is not Clustercraft);
            button.Hovered = on => PcStarmapMap.Point(on ? entity : null);
        }

        /// <summary>A line of a list: picture, name (with a small line under it) and a value on the right.</summary>
        private static PcButton Line(PcPage on, Sprite icon, Color tint, string name, Func<string> under, Func<string> value, Color colour, System.Action click, bool space = false)
        {
            const float left = 12f, text = 60f;
            float w = on.Width - left - 10f;
            float valueW = Mathf.Min(UiText.Width(value(), UiText.Body(15, colour, true)) + 6f, w * 0.55f);
            float nameW = w - (text - left) - valueW - 14f;
            RectTransform row = PcKit.Rect(on.Content, "Line " + name, left, on.Y, w, 44f);
            LocText label = PcKit.Label(row, "Name", string.Empty, text - left, 0f, nameW, 22f, 16f, T.T1, true);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            UiKit.SetText(label, name);
            float nameH = Mathf.Ceil(label.GetPreferredValues(name, nameW, 0f).y);
            float h = Mathf.Max(under != null ? 52f : 44f, nameH + (under != null ? 20f : 0f) + 10f);
            row.sizeDelta = new Vector2(w, h);
            float y = (h - nameH - (under != null ? 20f : 0f)) / 2f;
            UiKit.Place(label.rectTransform, text - left, y, nameW, nameH);
            bool disc = space && T.Space.a > 0f;
            if (disc)
            {
                PcKit.Icon(row, "Space", PcGlyphs.Dot, 4f, (h - 36f) / 2f, 36f, 36f, T.Space);
            }
            float size = disc ? 28f : 34f;
            PcKit.Icon(row, "Picture", icon, 22f - size / 2f, (h - size) / 2f, size, size, tint);
            if (under != null)
            {
                LocText small = PcKit.Label(row, "Under", string.Empty, text - left, y + nameH, w - (text - left) - 8f, 20f, 15f, T.T2);
                small.overflowMode = TextOverflowModes.Overflow;
                on.Every(() => UiKit.SetText(small, under()));
            }
            LocText right = PcKit.Label(row, "Value", string.Empty, w - valueW - 8f, 0f, valueW, h, 15f, colour, colour == T.T0, false, TextAlignmentOptions.Right);
            right.overflowMode = TextOverflowModes.Overflow;
            on.Every(() => UiKit.SetText(right, value()));
            PcButton button = row.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(row, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
            button.RestColour = Color.clear;
            button.HoverColour = PcTheme.A(T.Ink, click != null ? 0.09f : 0f);
            button.Clicked = click;
            on.Space(h);
            return button;
        }

        // ---- What is selected ----

        private void DrawBack()
        {
            string to = query.Trim().Length > 0 ? query.Trim() : discoveries && selected != null ? PcStarmapText.Discoveries : PcStarmapText.Starmap;
            float w = Mathf.Min(UiText.Width(to, UiText.Body(16, T.T2, true)) + 50f, Width - 28f);
            bool band = T.Band.a > 0f;
            RectTransform rt = PcKit.Rect(panel, "Back", band ? 14f : 10f, band ? 18f : 12f, w, 36f);
            PcButton button = rt.gameObject.AddComponent<PcButton>();
            button.Back = UiKit.Image(rt, band ? T.Button : Color.clear, PcShapes.Fill(9f, 0f), true);
            button.RestColour = band ? T.Button : Color.clear;
            button.HoverColour = band ? T.ButtonOver : PcTheme.A(T.Ink, 0.1f);
            button.Clicked = () =>
            {
                if (selected != null)
                {
                    Deselect();
                }
                else
                {
                    discoveries = false;
                    Draw();
                }
            };
            using (PcTheme.On(PcSurface.Button))
            {
                PcKit.Icon(rt, "Arrow", PcGlyphs.Left, 9f, 10f, 16f, 16f, T.T2);
                PcKit.SetLines(PcKit.Label(rt, "Text", string.Empty, 33f, 0f, w - 40f, 36f, 15.5f, T.T2, true), to);
            }
            head.Space(Below(56f));
        }

        /// <summary>Picture, name and one line under it; returns nothing but the space it takes.</summary>
        private void Title(Sprite picture, float size, string name, Func<string> under, bool pen)
        {
            float y = head.Y;
            float x = 18f;
            if (picture != null)
            {
                PcKit.Icon(panel, "Picture", picture, x, y, size, size, PcStarmapData.TintOf(picture));
                x += size + 13f;
            }
            float w = Width - x - (pen ? 56f : 18f);
            LocText title = PcKit.Label(panel, "Name", string.Empty, x, y, w, 34f, 28f, T.T0, false, true);
            title.alignment = TextAlignmentOptions.TopLeft;
            PcKit.SetFitted(title, name, w, 28f, 24f, 60f);
            float h = Mathf.Ceil(title.GetPreferredValues(name, w, 0f).y);
            LocText sub = PcKit.Label(panel, "Subtitle", string.Empty, x, y, Width - x - 18f, 20f, 15.5f, T.T2);
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.overflowMode = TextOverflowModes.Overflow;
            sub.alignment = TextAlignmentOptions.TopLeft;
            string first = under();
            float subH = Mathf.Ceil(sub.GetPreferredValues(first, Width - x - 18f, 0f).y);
            float all = h + 4f + subH;
            float top = y + Mathf.Max(0f, (size - all) / 2f);
            UiKit.Place(title.rectTransform, x, top, w, h);
            UiKit.Place(sub.rectTransform, x, top + h + 4f, Width - x - 18f, subH);
            head.Every(() => UiKit.SetText(sub, under()));
            if (pen)
            {
                PcButton button = PcKit.Button(panel, "Rename", Width - 14f - 34f, top, 34f, 34f, PcGlyphs.Pen, 17f, null, PcSelectionText.Rename, () =>
                {
                    renaming = true;
                    Draw();
                });
                button.IconTint = T.T2;
                button.Refresh();
            }
            head.Space(Mathf.Max(size, top - y + all) + 14f);
        }

        private void DrawHeader()
        {
            ClusterGridEntity entity = selected;
            Func<string> under = () => Subtitle(entity);
            // Whether it can be renamed is the game's to say (and RenameAsteroids').
            bool nameable = HasDetails && DetailsScreen.Instance.TabTitle.userEditable;
            if (!renaming || !nameable)
            {
                Title(PcStarmapData.PictureOf(entity), 64f, PcStarmapData.NameOf(entity), under, nameable);
                return;
            }
            float top = head.Y;
            Title(PcStarmapData.PictureOf(entity), 64f, " ", under, false);
            RectTransform box = PcKit.Rect(panel, "RenameBox", 90f, top, Width - 90f - 14f, 38f);
            UiKit.Image(box, PcTheme.A(T.PanelBase, 1f), PcShapes.Fill(8f, 0f), true);
            UiKit.Image(UiKit.Fill(box, "Edge"), T.Acc, PcShapes.Outline(8f, 0f, 1.5f));
            TMP_InputField typed = PcPage.Field(box, PcStarmapData.NameOf(entity), string.Empty, entity is AsteroidGridEntity ? RenameAsteroids.MaxLength : 40, 8f, Width - 90f - 30f, 38f, TextAlignmentOptions.Left);
            typed.onEndEdit.Listen(text => Guard(() =>
            {
                if (renaming && entity != null)
                {
                    renaming = false;
                    if (!typed.wasCanceled)
                    {
                        Rename(entity, text.Trim());
                    }
                    shape = ~shape;
                }
            }));
            typed.ActivateInputField();
        }

        private static void Rename(ClusterGridEntity entity, string name)
        {
            if (name.Length == 0 && entity.TryGetComponent(out AsteroidNameHolder holder))
            {
                // Nothing typed gives an asteroid the game's name back.
                holder.SetCustomName(string.Empty);
            }
            else
            {
                DetailsScreen.Instance.OnNameChanged(name);
            }
        }

        private static string Subtitle(ClusterGridEntity entity)
        {
            if (entity == null)
            {
                return string.Empty;
            }
            if (entity is Clustercraft craft)
            {
                return PcStarmapData.Status(craft);
            }
            if (entity is AsteroidGridEntity)
            {
                string duplicants = PcStarmapData.Duplicants(entity);
                return duplicants.Length > 0 ? duplicants : (string)PcStarmapText.NoDuplicants;
            }
            if (entity.Layer == EntityLayer.Payload && entity.TryGetComponent(out ClusterDestinationSelector flying))
            {
                return string.Format(PcStarmapText.FlyingTo, PcStarmapData.DestinationName(flying));
            }
            ClusterGridEntity home = PcStarmapData.Home;
            return string.Format(PcStarmapText.From, PcStarmapData.Hexes(AxialUtil.GetDistance(entity.Location, home.Location)), PcStarmapData.NameOf(home));
        }

        /// <summary>The game fills its panels for what is selected.</summary>
        private void Prepare()
        {
            if (!HasDetails)
            {
                return;
            }
            if (detailsOpen)
            {
                PcGamePanel.Keep(selected.gameObject, PcGamePanel.Info, PcGamePanel.Properties);
            }
            else
            {
                PcGamePanel.Keep(selected.gameObject, PcGamePanel.Info);
            }
            if (DetailsScreen.Instance.selectedSidescreenTabID != DetailsScreen.SidescreenTabTypes.Config)
            {
                DetailsScreen.Instance.SelectSideScreenTab(DetailsScreen.SidescreenTabTypes.Config);
            }
        }

        private void Value(string name, Func<string> value, string tooltip = null)
        {
            RectTransform row = page.Row(name, value, null, null, null, null, 0f, 0f, T.T2);
            if (tooltip != null)
            {
                PcKit.Tip(row.gameObject, tooltip);
            }
        }

        // ---- A rocket ----

        private static bool Returning(Clustercraft craft)
        {
            return PcStarmapData.Selector(craft) is RocketClusterDestinationSelector selector && selector.IsAtDestination() && selector.Repeat && selector.PreviousDestination != AxialI.INVALID;
        }

        private void DrawRocket(Clustercraft craft)
        {
            Prepare();
            DrawWarnings();
            RocketClusterDestinationSelector selector = PcStarmapData.Selector(craft) as RocketClusterDestinationSelector;
            PassengerRocketModule cabin = craft.ModuleInterface.GetPassengerModule();
            if (cabin != null)
            {
                Value(PcStarmapText.Crew, () => cabin != null ? cabin.GetCrewCount().ToString(CultureInfo.CurrentCulture) : string.Empty);
            }
            Value(PcStarmapText.Range, () => craft != null ? PcStarmapData.Hexes(craft.ModuleInterface.RangeInTiles) : string.Empty,
                string.Format(PcStarmapText.FullRange, PcStarmapData.Hexes(craft.GetMaxRangeInTiles())));
            if (PcStarmapData.Arrival(craft).Length > 0)
            {
                Value(PcStarmapText.ArrivesIn, () => PcStarmapData.Arrival(craft));
            }
            page.Section(null);
            bool away = !selector.IsAtDestination();
            string to = away ? PcStarmapData.DestinationName(selector) : Returning(craft) ? PcStarmapData.Place(selector.PreviousDestination) : (string)PcStarmapText.NoDestination;
            Value(Returning(craft) ? PcStarmapText.ReturnsTo : PcStarmapText.Destination, () => to);
            if (away)
            {
                AxialI destination = selector.GetDestination();
                // The rocket keeps its way: nothing is searched for here.
                // Whether it reaches is part of the shape: the line is drawn again when that changes.
                Func<bool> far = () => craft != null && PcStarmapData.Traveler(craft).RemainingTravelNodes() > craft.ModuleInterface.RangeInTiles;
                RectTransform distance = page.Row(PcStarmapText.Distance, () =>
                {
                    ClusterTraveler traveler = craft != null ? PcStarmapData.Traveler(craft) : null;
                    if (traveler == null || traveler.CurrentPath == null)
                    {
                        return traveler == null ? string.Empty : (string)PcStarmapText.NoWay;
                    }
                    int left = traveler.RemainingTravelNodes();
                    return far() ? string.Format(PcStarmapText.TooFarBy, PcStarmapData.Hexes(left))
                        : PcStarmapData.Flying(craft) ? PcStarmapData.Hexes(left) : PcStarmapData.Trip(selector, destination, left);
                }, far() ? T.Bad : T.T0, null, null, null, 0f, 0f, T.T2);
                PcKit.Tip(distance.gameObject, far() ? (string)PcStarmapText.TooFarTip : null);
                List<LaunchPad> pads = LaunchPad.GetLaunchPadsForDestination(destination);
                if (pads.Count > 0)
                {
                    DrawPads(craft, selector, pads);
                }
            }
            page.Switch(PcStarmapText.RoundTrip, () => selector != null && selector.Repeat, on => selector.Repeat = on,
                STRINGS.UI.UISIDESCREENS.CLUSTERDESTINATIONSIDESCREEN.ROUNDTRIP_BUTTON_TOOLTIP_ROUNDTRIP);
            page.Space(6f);
            page.Button(away ? PcStarmapText.ChangeDestination : PcStarmapText.ChooseDestination, UiText.Plain(selector.changeTargetButtonTooltipString), selector.assignable,
                () => Map.ShowInSelectDestinationMode(selector), true);
            if (away)
            {
                page.Button(PcStarmapText.ClearDestination, UiText.Plain(selector.clearTargetButtonTooltipString), true, () => selector.SetDestination(selector.GetMyWorldLocation()));
            }
            if (Screen<RocketInteriorSectionSideScreen>() is RocketInteriorSectionSideScreen inside && cabin != null)
            {
                page.Section(null);
                Mirror(PcStarmapText.ViewInside, inside.button, inside.tooltip, false);
            }
            DrawRest();
        }

        private void DrawPads(Clustercraft craft, RocketClusterDestinationSelector selector, List<LaunchPad> pads)
        {
            RectTransform row = null;
            row = page.Row(PcStarmapText.LandingPad, () =>
            {
                LaunchPad pad = selector != null ? selector.GetDestinationPad() : null;
                return pad != null ? UiText.Plain(pad.GetProperName()) : (string)PcStarmapText.AnyPad;
            }, null, null, null, () =>
            {
                List<Choice> choices = new List<Choice>
                {
                    new Choice { Name = PcStarmapText.AnyPad, Icon = Assets.GetBuildingDef("LaunchPad").GetUISprite(), Take = () => selector.SetDestinationPad(null) },
                };
                foreach (LaunchPad pad in pads)
                {
                    if (pad == null)
                    {
                        continue;
                    }
                    bool never = craft.CanLandAtPad(pad, out string why) == Clustercraft.PadLandingStatus.CanNeverLand;
                    choices.Add(new Choice
                    {
                        Name = UiText.Plain(pad.GetProperName()),
                        Icon = pad.GetComponent<Building>().Def.GetUISprite(),
                        Faint = never,
                        Tip = never ? UiText.Plain(why) : null,
                        Take = never ? (System.Action)null : () => selector.SetDestinationPad(pad),
                    });
                }
                OpenPopup(row, choices);
            }, 0f, 18f, T.T2);
            Image chevron = PcKit.Icon(row, "Chevron", PcGlyphs.Chevron, row.sizeDelta.x - 19f, (row.sizeDelta.y - 13f) / 2f, 13f, 13f, T.T3);
            chevron.raycastTarget = false;
        }

        // ---- An asteroid or another place ----

        /// <summary>Returns the height of the button under the page.</summary>
        private float DrawPlace()
        {
            Prepare();
            DrawWarnings();
            SimpleInfoScreen info = HasDetails ? PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info) : null;
            float foot = 0f;
            if (selected is AsteroidGridEntity)
            {
                if (info != null && info.surfaceConditionRows.Count >= 2)
                {
                    // The game writes these lines anew now and then: they are looked up each time.
                    Value(STRINGS.UI.CLUSTERMAP.ASTEROIDS.SURFACE_CONDITIONS.LIGHT, () => Sky(info, 0));
                    Value(STRINGS.UI.CLUSTERMAP.ASTEROIDS.SURFACE_CONDITIONS.RADIATION, () => Sky(info, 1));
                }
                if (Screen<ClusterGridWorldSideScreen>() is ClusterGridWorldSideScreen world)
                {
                    page.Space(6f);
                    Mirror(PcStarmapText.GoThere, world.viewButton, world.viewButton.GetComponent<ToolTip>(), true);
                }
            }
            else
            {
                if (info != null)
                {
                    DrawContents(info);
                }
                foot = DrawSend();
            }
            List<ClusterGridEntity> here = Here(selected);
            if (here.Count > 0)
            {
                Caption(selected is AsteroidGridEntity ? PcStarmapText.LandedHere : PcStarmapText.AlsoHere, false);
                foreach (ClusterGridEntity one in here)
                {
                    SpotRow(one, PcStarmapData.NameOf(one), null, () => string.Empty, T.T2);
                }
            }
            DrawRest();
            return foot;
        }

        private static string Sky(SimpleInfoScreen info, int i)
        {
            return i < info.surfaceConditionRows.Count && info.surfaceConditionRows[i] != null
                ? UiText.Plain(info.surfaceConditionRows[i].GetComponent<HierarchyReferences>().GetReference<LocText>("ValueLabel").text) : string.Empty;
        }

        /// <summary>The rockets landed on an asteroid; at another place, everything else in its hex.</summary>
        private static List<ClusterGridEntity> Here(ClusterGridEntity place)
        {
            List<ClusterGridEntity> here = new List<ClusterGridEntity>();
            foreach (ClusterGridEntity entity in ClusterGrid.Instance.GetVisibleEntitiesAtCell(place.Location))
            {
                if (entity != place && PcStarmapData.Known(entity) && PcStarmapData.Listed(entity)
                    && (!(place is AsteroidGridEntity) || entity is Clustercraft craft && PcStarmapData.LandedOn(craft) == place))
                {
                    here.Add(entity);
                }
            }
            return here;
        }

        /// <summary>The game's lines for a point of interest or loose resources, SpacePoiInfo's included; the resources under a heading of their own.</summary>
        private void DrawContents(SimpleInfoScreen info)
        {
            Dictionary<Tag, GameObject>.ValueCollection elements = info.spaceSimpleInfoPOIPanel.elementRows.Values;
            foreach (CollapsibleDetailContentPanel section in new[] { info.spacePOIPanel, info.spaceHexCellStoragePanel })
            {
                if (section == null || !section.gameObject.activeSelf)
                {
                    continue;
                }
                bool loose = section == info.spaceHexCellStoragePanel;
                List<Transform> resources = new List<Transform>();
                foreach (Transform line in section.Content)
                {
                    if (!line.gameObject.activeSelf)
                    {
                        continue;
                    }
                    if (loose || elements.Contains(line.gameObject))
                    {
                        resources.Add(line);
                    }
                    else
                    {
                        // Not by the line's named references: asking for one that another line lacks is an error the game stops on.
                        LocText[] texts = line.GetComponentsInChildren<LocText>(false);
                        if (texts.Length > 0 && !string.IsNullOrEmpty(texts[0].text))
                        {
                            LocText name = texts[0], value = texts.Length > 1 ? texts[1] : null;
                            RectTransform row = page.Row(UiText.Plain(name.text), () => value != null ? UiText.Plain(value.text) : string.Empty, null, null, null, null, 0f, 0f, T.T2);
                            PcMirror.Tip(row.gameObject, line.GetComponentInChildren<ToolTip>());
                        }
                    }
                }
                if (resources.Count > 0)
                {
                    Caption(PcStarmapText.Contents, false);
                    foreach (Transform line in resources)
                    {
                        PcGamePanel.DrawLine(page, line);
                    }
                }
            }
        }

        /// <summary>"Set as destination" under the page: the rockets to send, and how far it is for each.</summary>
        private float DrawSend()
        {
            List<Clustercraft> crafts = Components.Clustercrafts.Items.Where(craft => craft != null && PcStarmapData.Known(craft) && PcStarmapData.Selector(craft).assignable).ToList();
            if (crafts.Count == 0 || selected.Layer == EntityLayer.Payload)
            {
                return 0f;
            }
            AxialI to = selected.Location;
            RectTransform foot = PcKit.Rect(panel, "Foot", 0f, 0f, Width, 60f);
            PcPage under = new PcPage(foot, Width);
            under.Space(6f);
            PcButton button = null;
            button = under.Button(PcStarmapText.SetDestination, null, true, () => OpenPopup((RectTransform)button.transform, crafts.Where(craft => craft != null)
                .OrderBy(PcStarmapData.NameOf, StringComparer.CurrentCulture).Select(craft => Send(craft, to)).ToList()), true);
            return 60f;
        }

        private static Choice Send(Clustercraft craft, AxialI to)
        {
            ClusterDestinationSelector selector = PcStarmapData.Selector(craft);
            int hexes = PcStarmapData.Way(selector, to, out string reason);
            int range = PcStarmapData.Range(selector);
            bool far = hexes >= 0 && range >= 0 && hexes > range;
            return new Choice
            {
                Name = PcStarmapData.NameOf(craft),
                Icon = PcStarmapData.PictureOf(craft),
                Value = hexes < 0 ? PcStarmapText.NoWay : far ? (string)PcStarmapText.TooFar : PcStarmapData.Hexes(hexes),
                Faint = hexes < 0 || far,
                Tip = hexes < 0 ? UiText.Plain(reason) : far ? (string)PcStarmapText.TooFarTip : null,
                Take = hexes < 0 ? (System.Action)null : () =>
                {
                    selector.SetDestination(to);
                    Select(craft);
                },
            };
        }

        // ---- The rest of the game's panel ----

        private static T Screen<T>() where T : SideScreenContent
        {
            return shown.HasDetails ? PcSettings.Screens().FirstOrDefault(screen => screen is T) as T : null;
        }

        /// <summary>A button of the game's panel, under our name for it: pressing it presses the game's.</summary>
        private void Mirror(string text, KButton game, ToolTip tooltip, bool main)
        {
            PcButton button = page.Button(text, null, game.isInteractable, () => PcMirror.Press(game.gameObject), main);
            button.Silent = true;
            PcMirror.Tip(button.gameObject, tooltip);
        }

        private static bool Ours(SideScreenContent screen) => screen is ClusterDestinationSideScreen || screen is ClusterGridWorldSideScreen || screen is RocketInteriorSectionSideScreen;

        /// <summary>
        /// What else the game offers for it: buttons at once (an event, a wormhole's other end, a rocket's actions), its other
        /// settings and its details each behind a line that opens.
        /// </summary>
        private void DrawRest()
        {
            if (!HasDetails)
            {
                return;
            }
            GameObject target = selected.gameObject;
            List<SideScreenContent> screens = PcSettings.Screens();
            List<SideScreenContent> done = screens.Where(Ours).ToList();
            foreach (SideScreenContent screen in screens)
            {
                if (screen is ButtonMenuSideScreen && PcSettings.Draw(page, screen, target, Draw))
                {
                    done.Add(screen);
                }
            }
            List<KIconButtonMenu.ButtonInfo> actions = PcSelection.Actions();
            if (actions.Count > 0)
            {
                page.Section(null);
                foreach (KIconButtonMenu.ButtonInfo action in actions)
                {
                    page.Button(UiText.Plain(action.text), action.onToolTip != null ? action.onToolTip() : action.GetTooltipText(), action.isInteractable, action.onClick);
                }
            }
            DrawDetails(screens.Count > done.Count);
            if (screens.Count == done.Count)
            {
                return;
            }
            page.Section(null);
            Opener(PcSelectionText.Settings, settingsOpen, () => settingsOpen = !settingsOpen);
            if (!settingsOpen)
            {
                return;
            }
            done.AddRange(screens.Except(done).Where(screen => PcSettings.Draw(page, screen, target, Draw)).ToList());
            if (screens.Count > done.Count)
            {
                page.Space(8f);
                embedHolder = PcKit.Rect(page.Content, "Borrowed", 10f, page.Y, page.Width - 20f, 10f);
                borrowed.Take((RectTransform)DetailsScreen.Instance.GetTabOfType(DetailsScreen.SidescreenTabTypes.Config).bodyInstance.transform, embedHolder, page.Width - 20f);
                foreach (SideScreenContent screen in done)
                {
                    borrowed.Hide(screen.transform);
                }
            }
        }

        private void DrawDetails(bool more)
        {
            SimpleInfoScreen info = PcGamePanel.Panel<SimpleInfoScreen>(PcGamePanel.Info);
            List<CollapsibleDetailContentPanel> sections = PcGamePanel.Sections(PcGamePanel.Info)
                .Where(section => section != info.spacePOIPanel && section != info.spaceHexCellStoragePanel && section != info.statusItemPanel).ToList();
            page.Section(null);
            Opener(PcSelectionText.Details, detailsOpen, () => detailsOpen = !detailsOpen);
            if (!detailsOpen)
            {
                return;
            }
            DrawStates();
            foreach (CollapsibleDetailContentPanel section in sections.Concat(PcGamePanel.Sections(PcGamePanel.Properties)))
            {
                PcGamePanel.Draw(page, section);
            }
        }

        private void Opener(string name, bool open, System.Action toggle)
        {
            page.Space(-6f);
            RectTransform row = page.Row(name, null, null, null, null, () =>
            {
                toggle();
                Draw();
            });
            Image chevron = PcKit.Icon(row, "Chevron", PcGlyphs.Chevron, row.sizeDelta.x - 21f, (row.sizeDelta.y - 13f) / 2f, 13f, 13f, T.T3);
            chevron.rectTransform.localEulerAngles = new Vector3(0f, 0f, open ? 0f : 90f);
        }

        private StatusItemGroup States => selected.TryGetComponent(out KSelectable selectable) ? selectable.GetStatusItemGroup() : null;

        private static bool IsWarning(StatusItemGroup.Entry entry)
        {
            NotificationType type = entry.item.notificationType;
            return type == NotificationType.Bad || type == NotificationType.BadMinor || type == NotificationType.DuplicantThreatening;
        }

        private IEnumerable<StatusItemGroup.Entry> Warnings()
        {
            StatusItemGroup states = States;
            for (int i = 0; states != null && i < states.Count; i++)
            {
                if (IsWarning(states[i]))
                {
                    yield return states[i];
                }
            }
        }

        private void DrawWarnings()
        {
            bool any = false;
            foreach (StatusItemGroup.Entry warning in Warnings())
            {
                StatusItemGroup.Entry entry = warning;
                RectTransform row = page.Row(UiText.Plain(entry.GetName()), null, null, null, null, entry.item.statusItemClickCallback != null ? entry.OnClick : (System.Action)null, 20f, 0f, T.T0);
                PcColumnMarks.Attention(row, -13f, (row.sizeDelta.y - 10f) / 2f, 10f);
                row.gameObject.AddOrGet<ToolTip>().OnToolTip = () => entry.item.GetTooltip(entry.data);
                any = true;
            }
            page.Space(any ? 6f : 0f);
        }

        /// <summary>The game's other states of it; not its "In Flight", which it keeps on a landed rocket and which the page says better.</summary>
        private void DrawStates()
        {
            StatusItemGroup states = States;
            for (int i = 0; states != null && i < states.Count; i++)
            {
                StatusItemGroup.Entry entry = states[i];
                if (!IsWarning(entry) && entry.item.Id != Db.Get().BuildingStatusItems.InFlight.Id && !string.IsNullOrEmpty(entry.GetName()))
                {
                    RectTransform row = PcGamePanel.TextRow(page, entry.GetName(), entry.GetName, null);
                    row.gameObject.AddOrGet<ToolTip>().OnToolTip = () => entry.item.GetTooltip(entry.data);
                }
            }
        }

        // ---- Choosing a destination ----

        private void DrawChoosing()
        {
            Clustercraft craft = choosing.GetComponent<Clustercraft>();
            Sprite picture = craft != null ? PcStarmapData.PictureOf(craft) : Def.GetUISprite(choosing.gameObject)?.first;
            string under = craft != null ? PcStarmapText.ClickDestination : PcStarmapText.ClickTarget;
            head.Space(18f);
            Title(picture, 48f, UiText.Plain(choosing.GetProperName()), () => under, false);
            ClusterDestinationSelector selector = choosing;
            if (PcStarmapData.Range(selector) >= 0)
            {
                head.Row(PcStarmapText.Range, () => selector != null ? PcStarmapData.Hexes(PcStarmapData.Range(selector)) : string.Empty, null, null, null, null, 0f, 0f, T.T2);
            }
            head.Space(6f);
            head.Button(PcStarmapText.Cancel, null, true, Cancel);
            head.Space(8f);
        }

        // ---- Discoveries ----

        private void DrawDiscoveriesHeader()
        {
            Title(null, 0f, PcStarmapText.Discoveries, () =>
            {
                if (!DiscoveryLog.HasRows)
                {
                    return string.Empty;
                }
                DiscoveryLog.Count(out int explored, out int all);
                return string.Format(PcSelectionText.OfTotal, explored, all);
            }, false);
        }

        private void DrawDiscoveries()
        {
            if (!DiscoveryLog.HasRows)
            {
                discoveries = false;
                shape = ~shape;
                return;
            }
            DiscoveryLog.Collect(log, opened);
            foreach (DiscoveryLog.RowSpec one in log)
            {
                DiscoveryLog.RowSpec row = one;
                bool list = row.Expander != DiscoveryLog.Open.None;
                string value = row.Value ?? string.Empty;
                PcButton button = Line(page, row.Icon, row.Tint, row.Name, row.Line != null ? () => row.Line : (Func<string>)null, () => value, T.T0,
                    list ? () =>
                    {
                        opened = opened == row.Expander ? DiscoveryLog.Open.None : row.Expander;
                        Draw();
                    }
                    : row.RecordId >= 0 ? () => Select(SpaceDiscoveries.Marker(row.RecordId)) : (System.Action)null);
                if (row.RecordId >= 0)
                {
                    button.Hovered = on => PcStarmapMap.Point(on ? SpaceDiscoveries.Marker(row.RecordId) : null);
                }
            }
        }

        // ---- A list that opens over the panel ----

        private sealed class Choice
        {
            public string Name;
            public Sprite Icon;
            public string Value;
            public string Tip;
            public bool Faint;

            /// <summary>Null: it cannot be taken.</summary>
            public System.Action Take;
        }

        private void ClosePopup()
        {
            UiKit.Destroy(popup);
            popup = null;
        }

        private void OpenPopup(RectTransform anchor, List<Choice> choices)
        {
            using PcTheme.Scope on = PcTheme.On(PcSurface.Page);
            ClosePopup();
            // A click anywhere else on the panel closes it.
            popup = UiKit.Fill(panel, "PopupCatcher");
            UiKit.Image(popup, Color.clear, null, true);
            PcButton outside = popup.gameObject.AddComponent<PcButton>();
            outside.Silent = true;
            outside.Clicked = outside.RightClicked = ClosePopup;
            const float rowH = 42f, pad = 8f;
            float w = Width - 28f;
            float wanted = choices.Count * rowH + 2f * pad;
            Vector3[] corners = new Vector3[4];
            anchor.GetWorldCorners(corners);
            float bottom = -panel.InverseTransformPoint(corners[0]).y, top = -panel.InverseTransformPoint(corners[1]).y;
            // Room above, for a button at the bottom, else under it.
            float at = -panel.anchoredPosition.y;
            float over = top + at - PcLayout.Margin, under = PcLayout.Height - PcLayout.Margin - at - bottom;
            bool up = under < wanted + 6f && over > under;
            float h = Mathf.Min(wanted, Mathf.Max(up ? over : under, rowH + 2f * pad) - 6f);
            RectTransform box = PcKit.Panel(popup, "Popup", 14f, up ? top - 6f - h : bottom + 6f, w, h, PcPanelKind.Solid, out Image fill);
            fill.color = PcTheme.A(T.PanelBase, 1f);
            UiScroll list = UiScroll.Create(box, "Choices", pad, pad, w - 2f * pad, h - 2f * pad);
            PcKit.ThemeScrollbar(list);
            float inner = w - 2f * pad - (wanted > h + 1f ? UiScroll.BarWidth : 0f);
            for (int i = 0; i < choices.Count; i++)
            {
                Choice choice = choices[i];
                RectTransform row = PcKit.Rect(list.Content, "Choice " + choice.Name, 0f, i * rowH, inner, rowH);
                float alpha = choice.Faint ? 0.45f : 1f;
                PcKit.Icon(row, "Icon", choice.Icon, 8f, 7f, 28f, 28f, PcTheme.A(PcStarmapData.TintOf(choice.Icon), alpha));
                float valueW = string.IsNullOrEmpty(choice.Value) ? 0f : UiText.Width(choice.Value, UiText.Body(15, T.T2)) + 8f;
                PcKit.SetFitted(PcKit.Label(row, "Name", string.Empty, 46f, 0f, inner - 60f - valueW, rowH, 16f, PcTheme.A(T.T1, alpha), true), choice.Name, inner - 60f - valueW, 16f, 14f, rowH);
                if (valueW > 0f)
                {
                    PcKit.Label(row, "Value", choice.Value, inner - 8f - valueW, 0f, valueW, rowH, 15f, PcTheme.A(T.T2, choice.Faint ? 0.7f : 1f), false, false, TextAlignmentOptions.Right);
                }
                PcButton button = row.gameObject.AddComponent<PcButton>();
                button.Back = UiKit.Image(row, Color.clear, PcShapes.Fill(T.RadiusS, 0f), true);
                button.RestColour = Color.clear;
                button.HoverColour = PcTheme.A(T.Ink, choice.Take != null ? 0.09f : 0f);
                if (choice.Take != null)
                {
                    button.Clicked = () =>
                    {
                        ClosePopup();
                        choice.Take();
                        nextRefresh = 0f;
                    };
                }
                PcKit.Tip(row.gameObject, choice.Tip);
            }
            list.ContentHeight = choices.Count * rowH;
        }
    }

    /// <summary>The panel's place in the screen stack, above the game's management menu: Esc goes back one step before the map closes, Find goes to the search.</summary>
    internal sealed class PcStarmapScreen : KScreen
    {
        public override float GetSortKey() => 30f;

        public override void OnKeyDown(KButtonEvent e)
        {
            try
            {
                if (!e.Consumed && !KInputManager.currentControllerIsGamepad && e.IsAction(global::Action.Escape) && PcStarmap.Back()
                    || !e.Consumed && e.IsAction(global::Action.Find) && PcStarmap.Find())
                {
                    e.Consumed = true;
                    return;
                }
            }
            catch (Exception ex)
            {
                PcStarmap.Fail(ex);
            }
            base.OnKeyDown(e);
        }

        public override void OnKeyUp(KButtonEvent e)
        {
            // A right click on the panel is not one on the map, which would close it.
            if (GetMouseOver)
            {
                e.TryConsume(global::Action.MouseRight);
            }
            base.OnKeyUp(e);
        }
    }
}
