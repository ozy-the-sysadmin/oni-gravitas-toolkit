using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Without an overlay, the whole hover card is one window (DebrisCardWindow.cs). In overlays, the game's cards stay,
    /// and the stack a crowded tile produces (one card per loose item) becomes a single "Debris" card that lists the
    /// items by kind. Clicking steps through kinds of debris instead of every single item.
    ///
    /// How the base game works, and where the feature hooks in:
    ///  - SelectToolHoverTextCard.UpdateHoverElements draws one card per object under the cursor, then
    ///    the card of the tile itself, and finishes with HoverTextDrawer.EndDrawing. The feature takes
    ///    the loose items out of the list that method receives, and draws its own cards just before
    ///    EndDrawing, so they appear last, below the game's own cards.
    ///  - SelectTool.OnLeftClickDown selects the object after the current one among everything under
    ///    the cursor, front to back. In the window a click goes to the next row down; in overlays the
    ///    selection moves on to the first object that is not of the same kind, so one click is one kind.
    ///
    /// Items of the same prefab (same element or same item) form one group. The game can only select a
    /// real object, so selecting a group selects its first item; the hover card then shows a second
    /// card, to the right of the list, with the group's totals in the layout the game uses for a
    /// single item (mass, temperature, germs, status lines).
    ///
    /// With fewer than two loose items under the cursor nothing changes.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:icon_errand_tidy", IdeaBy = "Aze", IdeaMod = "Better Info Cards")]
    internal sealed partial class DebrisCard : Feature
    {
        /// <summary>How many rows fewer the debris list in overlays has: it sits below the game's own cards.</summary>
        private const int OverlayRowsLess = 2;
        private const int MaxStatusLines = 5;
        private const float ColumnGap = 6f;

        private static LocString TitleText = "DEBRIS";
        private static LocString MoreRowsFormat = "+{0} more";
        private static LocString PilesFormat = "Piles: {0}";

        private static DebrisCard instance;

        /// <summary>All loose items of one kind under the cursor.</summary>
        private sealed class Group
        {
            public Tag tag;
            public string name;
            public bool countable;
            public readonly List<KSelectable> members = new List<KSelectable>();
            public float mass;
            public float units;
            public float minTemperature;
            public float maxTemperature;
            public readonly List<KeyValuePair<byte, int>> germs = new List<KeyValuePair<byte, int>>();

            // The list row is rebuilt only when what it shows changes.
            public string rowText;
            private float rowMass = -1f;
            private float rowUnits = -1f;

            public void Clear()
            {
                members.Clear();
                germs.Clear();
                mass = 0f;
                units = 0f;
                minTemperature = float.MaxValue;
                maxTemperature = float.MinValue;
            }

            public void Add(KSelectable item, PrimaryElement element)
            {
                members.Add(item);
                mass += element.Mass;
                units += element.Units;
                float temperature = element.Temperature;
                minTemperature = Mathf.Min(minTemperature, temperature);
                maxTemperature = Mathf.Max(maxTemperature, temperature);
                byte disease = element.DiseaseIdx;
                int count = element.DiseaseCount;
                if (disease != byte.MaxValue && count > 0)
                {
                    for (int i = 0; i < germs.Count; i++)
                    {
                        if (germs[i].Key == disease)
                        {
                            germs[i] = new KeyValuePair<byte, int>(disease, germs[i].Value + count);
                            return;
                        }
                    }
                    germs.Add(new KeyValuePair<byte, int>(disease, count));
                }
            }

            public string RowText()
            {
                if (rowText == null || rowMass != mass || rowUnits != units)
                {
                    rowMass = mass;
                    rowUnits = units;
                    rowText = countable
                        ? GameUtil.GetUnitFormattedName(name, units)
                        : name + "  " + GameUtil.GetFormattedMass(mass);
                }
                return rowText;
            }
        }

        private struct StatusLine
        {
            public string text;
            public Sprite icon;
            public bool warning;
            public int count;
        }

        // Reused every frame; all of this runs on the main thread only.
        private readonly Dictionary<Tag, Group> groupCache = new Dictionary<Tag, Group>();
        private readonly List<Group> groups = new List<Group>();
        private readonly List<KSelectable> loose = new List<KSelectable>();
        private readonly List<KSelectable> remaining = new List<KSelectable>();
        private readonly List<StatusLine> statusLines = new List<StatusLine>();
        private readonly List<KSelectable> cycle = new List<KSelectable>();
        private readonly List<Tag> cycleTags = new List<Tag>();

        private SelectToolHoverTextCard pendingCard;
        private int pendingFrame = -1;

        public DebrisCard()
        {
            instance = this;
        }

        public override string Id => "DebrisCard";

        // Better Info Cards rewrites the same hover cards.
        public override string[] ConflictingMods => new[] { "Aze.BetterInfoCards" };

        public override bool IsWanted(Options options) => options.DebrisCard;

        protected override void InstallPatches()
        {
            var update = AccessTools.Method(typeof(SelectToolHoverTextCard), nameof(SelectToolHoverTextCard.UpdateHoverElements));
            Prefix(update, nameof(UpdateHoverElements_Prefix), "SelectToolHoverTextCard.UpdateHoverElements");
            Postfix(update, nameof(UpdateHoverElements_Postfix), "SelectToolHoverTextCard.UpdateHoverElements");
            Prefix(AccessTools.Method(typeof(HoverTextDrawer), nameof(HoverTextDrawer.EndDrawing)),
                nameof(EndDrawing_Prefix), "HoverTextDrawer.EndDrawing");
            var click = AccessTools.Method(typeof(SelectTool), nameof(SelectTool.OnLeftClickDown));
            Prefix(click, nameof(OnLeftClickDown_Prefix), "SelectTool.OnLeftClickDown");
            Postfix(click, nameof(OnLeftClickDown_Postfix), "SelectTool.OnLeftClickDown");
        }

        /// <summary>A loose item: something that can be picked up and does not move by itself (not a Duplicant, critter or robot).</summary>
        private static bool IsLooseItem(KSelectable selectable)
        {
            return selectable != null
                && selectable.GetComponent<Pickupable>() != null
                && selectable.GetComponent<Navigator>() == null
                && selectable.GetComponent<KPrefabID>() != null
                && selectable.GetComponent<PrimaryElement>() != null;
        }

        // ---- Hover card -------------------------------------------------------------------------

        private static bool UpdateHoverElements_Prefix(SelectToolHoverTextCard __instance, ref List<KSelectable> hoverObjects)
        {
            instance.pendingCard = null;
            if (!instance.Active || hoverObjects == null)
            {
                return true;
            }
            try
            {
                if (instance.DrawWindow(__instance, hoverObjects))
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DebrisCard.Window", e);
            }
            try
            {
                if (instance.CollectGroups(__instance, hoverObjects))
                {
                    hoverObjects = instance.remaining;
                    instance.pendingCard = __instance;
                    instance.pendingFrame = Time.frameCount;
                }
            }
            catch (Exception e)
            {
                instance.pendingCard = null;
                Log.WarnOnce("DebrisCard.UpdateHoverElements", e);
            }
            return true;
        }

        private static void UpdateHoverElements_Postfix()
        {
            // Normally already cleared by EndDrawing; this covers the paths where the original returns before drawing.
            instance.pendingCard = null;
        }

        /// <summary>
        /// Splits the hovered objects into loose items (grouped by kind) and everything else.
        /// Returns false, changing nothing, when the game's own cards should be used.
        /// </summary>
        private bool CollectGroups(SelectToolHoverTextCard card, List<KSelectable> hoverObjects)
        {
            // The same conditions under which the original draws object cards at all.
            if (OverlayScreen.Instance == null || Camera.main == null || ClusterManager.Instance == null)
            {
                return false;
            }
            int cell = Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos()));
            if (!Grid.IsValidCell(cell) || !Grid.IsVisible(cell) || Grid.WorldIdx[cell] != ClusterManager.Instance.activeWorldId)
            {
                return false;
            }
            bool overlayActive = OverlayScreen.Instance.mode != OverlayModes.None.ID;

            loose.Clear();
            remaining.Clear();
            foreach (KSelectable selectable in hoverObjects)
            {
                // An item the original would skip in the current overlay stays in its list, to be skipped there.
                bool shown = IsLooseItem(selectable)
                    && card.ShouldShowSelectableInCurrentOverlay(selectable)
                    && !(overlayActive && (selectable.gameObject.layer & card.maskOverlay) != 0);
                (shown ? loose : remaining).Add(selectable);
            }
            if (loose.Count < 2)
            {
                return false;
            }

            foreach (Group group in groups)
            {
                group.Clear();
            }
            groups.Clear();
            if (groupCache.Count > 256)
            {
                groupCache.Clear();
            }
            foreach (KSelectable item in loose)
            {
                Tag tag = item.GetComponent<KPrefabID>().PrefabTag;
                if (!groupCache.TryGetValue(tag, out Group group))
                {
                    group = new Group { tag = tag, name = item.GetProperName(), countable = Assets.IsTagCountable(tag) };
                    group.Clear();
                    groupCache.Add(tag, group);
                }
                if (group.members.Count == 0)
                {
                    groups.Add(group);
                }
                group.Add(item, item.GetComponent<PrimaryElement>());
            }
            return true;
        }

        private static void EndDrawing_Prefix(HoverTextDrawer __instance)
        {
            SelectToolHoverTextCard card = instance.pendingCard;
            if (card == null)
            {
                return;
            }
            instance.pendingCard = null;
            if (instance.pendingFrame != Time.frameCount)
            {
                return;
            }
            try
            {
                instance.Draw(__instance, card);
            }
            catch (Exception e)
            {
                Log.WarnOnce("DebrisCard.Draw", e);
            }
        }

        private void Draw(HoverTextDrawer drawer, SelectToolHoverTextCard card)
        {
            KSelectable selected = SelectTool.Instance != null ? SelectTool.Instance.selected : null;
            int selectedIndex = -1;
            if (selected != null)
            {
                for (int i = 0; i < groups.Count; i++)
                {
                    if (groups[i].members.Contains(selected))
                    {
                        selectedIndex = i;
                        break;
                    }
                }
            }

            // The click sound's pitch follows these two counters; keep them in step with what is on screen.
            if (selectedIndex >= 0)
            {
                card.currentSelectedSelectableIndex = Mathf.Max(0, card.recentNumberOfDisplayedSelectables - 1) + selectedIndex;
            }
            card.recentNumberOfDisplayedSelectables += groups.Count;

            TextStyleSetting bodyStyle = card.Styles_BodyText.Standard;
            TextStyleSetting selectedStyle = card.Styles_BodyText.Selected != null ? card.Styles_BodyText.Selected : bodyStyle;

            // The list: one row per kind.
            drawer.BeginShadowBar();
            drawer.DrawText(TitleText, card.Styles_Title.Standard);
            int rows = Mathf.Min(groups.Count, Options.Instance.DebrisCardMaxRows - OverlayRowsLess);
            for (int i = 0; i < rows; i++)
            {
                // Keep the selected kind visible when the list is cut short.
                Group group = (i == rows - 1 && selectedIndex >= rows) ? groups[selectedIndex] : groups[i];
                bool isSelected = selectedIndex >= 0 && group == groups[selectedIndex];
                drawer.NewLine();
                drawer.DrawIcon(isSelected ? card.iconHighlighted : card.iconDash);
                drawer.DrawText(group.RowText(), isSelected ? selectedStyle : bodyStyle);
            }
            if (groups.Count > rows)
            {
                drawer.NewLine();
                drawer.DrawIcon(card.iconDash);
                drawer.DrawText(string.Format(MoreRowsFormat, groups.Count - rows), bodyStyle);
            }
            Vector2 listTopLeft = drawer.shadowStartPos;
            float listRight = drawer.maxShadowX;
            drawer.EndShadowBar();

            if (selectedIndex < 0)
            {
                return;
            }

            // The selected kind, as a second column beside the list. The drawer only flows downwards,
            // so move its origin to the right of the list for one card and put it back afterwards.
            Vector2 savedRoot = drawer.rootPos;
            float listBottom = drawer.currentPos.y;
            float x = listRight + drawer.skin.shadowBarBorder.x * 2f + drawer.skin.selectBorder.x * 2f + ColumnGap;
            drawer.rootPos = new Vector2(x, savedRoot.y);
            drawer.currentPos = new Vector2(x, listTopLeft.y);
            drawer.firstShadowBar = true;
            try
            {
                DrawDetails(drawer, card, groups[selectedIndex]);
            }
            finally
            {
                float bottom = Mathf.Min(listBottom, drawer.currentPos.y);
                drawer.rootPos = savedRoot;
                drawer.currentPos = new Vector2(savedRoot.x, bottom);
                drawer.firstShadowBar = false;
            }
        }

        /// <summary>The card for one kind: the lines the game shows for a single item, with the group's totals.</summary>
        private void DrawDetails(HoverTextDrawer drawer, SelectToolHoverTextCard card, Group group)
        {
            TextStyleSetting bodyStyle = card.Styles_BodyText.Standard;

            drawer.BeginShadowBar(selected: true);
            string title = group.countable
                ? GameUtil.GetUnitFormattedName(group.name, group.units, upperName: true)
                : StringFormatter.ToUpper(group.name);
            drawer.DrawText(title, card.Styles_Title.Standard);

            // Mass and temperature, in the words of the game's own status lines for a loose item.
            string mass = ((string)global::STRINGS.MISC.STATUSITEMS.OREMASS.NAME)
                .Replace("{Mass}", GameUtil.GetFormattedMass(group.mass));
            DrawLine(drawer, card.iconDash, mass, bodyStyle);

            string low = GameUtil.GetFormattedTemperature(group.minTemperature);
            string high = GameUtil.GetFormattedTemperature(group.maxTemperature);
            string temperature = ((string)global::STRINGS.MISC.STATUSITEMS.ORETEMP.NAME)
                .Replace("{Temp}", low == high ? low : low + " – " + high);
            DrawLine(drawer, card.iconDash, temperature, bodyStyle);

            foreach (KeyValuePair<byte, int> germ in group.germs)
            {
                DrawLine(drawer, card.iconDash, GameUtil.GetFormattedDisease(germ.Key, germ.Value, color: true),
                    card.Styles_Values.Property.Standard);
            }

            if (group.members.Count > 1)
            {
                DrawLine(drawer, card.iconDash, string.Format(PilesFormat, group.members.Count), bodyStyle);
            }

            // Status lines (marked for sweeping, rotting, ...), each once, with how many items have it
            // when that is not all of them.
            CollectStatusLines(card, group);
            int lines = Mathf.Min(statusLines.Count, MaxStatusLines);
            for (int i = 0; i < lines; i++)
            {
                StatusLine line = statusLines[i];
                TextStyleSetting style = line.warning ? card.HoverTextStyleSettings[1] : bodyStyle;
                string text = line.count == group.members.Count ? line.text : line.text + " (" + line.count + ")";
                drawer.NewLine();
                drawer.DrawIcon(line.icon != null ? line.icon : card.iconDash, style.textColor);
                drawer.DrawText(text, style);
            }
            drawer.EndShadowBar();
        }

        private static void DrawLine(HoverTextDrawer drawer, Sprite icon, string text, TextStyleSetting style)
        {
            drawer.NewLine();
            drawer.DrawIcon(icon);
            drawer.DrawText(text, style);
        }

        private void CollectStatusLines(SelectToolHoverTextCard card, Group group)
        {
            statusLines.Clear();
            foreach (KSelectable member in group.members)
            {
                StatusItemGroup items = member.GetStatusItemGroup();
                if (items == null)
                {
                    continue;
                }
                for (int i = 0; i < items.Count; i++)
                {
                    StatusItemGroup.Entry entry = items[i];
                    StatusItem item = entry.item;
                    // Mass and temperature are already shown above as totals.
                    if (item == null || item.Id == "OreMass" || item.Id == "OreTemp" || !card.ShowStatusItemInCurrentOverlay(item))
                    {
                        continue;
                    }
                    string text = entry.GetName();
                    int found = -1;
                    for (int j = 0; j < statusLines.Count; j++)
                    {
                        if (statusLines[j].text == text)
                        {
                            found = j;
                            break;
                        }
                    }
                    if (found >= 0)
                    {
                        StatusLine line = statusLines[found];
                        line.count++;
                        statusLines[found] = line;
                    }
                    else
                    {
                        statusLines.Add(new StatusLine
                        {
                            text = text,
                            icon = item.sprite != null ? item.sprite.sprite : null,
                            warning = card.IsStatusItemWarning(entry),
                            count = 1,
                        });
                    }
                }
            }
        }

        // ---- Click cycling ----------------------------------------------------------------------

        private static void OnLeftClickDown_Prefix(SelectTool __instance, out KSelectable __state)
        {
            __state = __instance.selected;
        }

        // The original has selected the object after the previous selection, among everything under
        // the cursor (still listed, front to back, in the tool's intersections). In the window, move
        // the selection to the next row instead; in overlays, treat each kind of loose item as one
        // stop and move to the stop after the previous one.
        private static void OnLeftClickDown_Postfix(SelectTool __instance, KSelectable __state)
        {
            try
            {
                if (instance.Active)
                {
                    KSelectable target = instance.NextStop(__instance.intersections, __state);
                    if (target != null && target != __instance.selected)
                    {
                        __instance.Select(target, skipSound: true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("DebrisCard.OnLeftClickDown", e);
            }
        }

        /// <summary>Returns the object to select, or null to keep what the game selected.</summary>
        private KSelectable NextStop(List<InterfaceTool.Intersection> intersections, KSelectable previous)
        {
            if (intersections == null || intersections.Count < 2)
            {
                return null;
            }
            cycle.Clear();
            cycleTags.Clear();
            // Clicks come before the frame's card is drawn: the rows on screen are the last frame's.
            if (Time.frameCount - rowsFrame <= 1)
            {
                return NextRow(intersections, previous);
            }
            bool merged = false;
            int previousStop = -1;
            foreach (InterfaceTool.Intersection intersection in intersections)
            {
                KSelectable selectable = intersection.component as KSelectable;
                if (selectable == null)
                {
                    continue;
                }
                Tag tag = Tag.Invalid;
                int stop = -1;
                if (IsLooseItem(selectable))
                {
                    tag = selectable.GetComponent<KPrefabID>().PrefabTag;
                    stop = cycleTags.IndexOf(tag);
                    merged |= stop >= 0;
                }
                if (stop < 0)
                {
                    stop = cycle.Count;
                    cycle.Add(selectable);
                    cycleTags.Add(tag);
                }
                if (selectable == previous)
                {
                    previousStop = stop;
                }
            }
            // Nothing shared a stop: the game's own order stands.
            if (!merged || cycle.Count == 0)
            {
                return null;
            }
            return cycle[(previousStop + 1) % cycle.Count];
        }

        /// <summary>
        /// In the window, a click goes to the next row down, and from the last back to the top. The first click is the
        /// game's: what stands in front, the row already gold. Critters sharing a row are picked one by one, a kind of
        /// debris is one stop. What has no row (the element inside a tile) comes last, as it stays selectable.
        /// </summary>
        private KSelectable NextRow(List<InterfaceTool.Intersection> intersections, KSelectable previous)
        {
            int previousStop = -1;
            foreach (Row row in rows)
            {
                if (row.kind == RowKind.Debris)
                {
                    bool added = false;
                    foreach (KSelectable item in row.debris.members)
                    {
                        if (!UnderCursor(intersections, item))
                        {
                            continue;
                        }
                        if (!added)
                        {
                            cycle.Add(item);
                            added = true;
                        }
                        if (item == previous)
                        {
                            previousStop = cycle.Count - 1;
                        }
                    }
                }
                else if (row.members.Count > 0)
                {
                    foreach (KSelectable member in row.members)
                    {
                        AddStop(intersections, member, previous, ref previousStop);
                    }
                }
                else
                {
                    AddStop(intersections, row.target, previous, ref previousStop);
                }
            }
            foreach (InterfaceTool.Intersection intersection in intersections)
            {
                KSelectable selectable = intersection.component as KSelectable;
                if (selectable != null && !cycle.Contains(selectable) && !IsLooseItem(selectable) && !HasProxyRow(selectable))
                {
                    AddStop(intersections, selectable, previous, ref previousStop);
                }
            }
            return previousStop < 0 ? null : cycle[(previousStop + 1) % cycle.Count];
        }

        /// <summary>The game keeps two objects for the cell's element (backwall alike) under the cursor: one row, one stop.</summary>
        private bool HasProxyRow(KSelectable selectable)
        {
            if (!ICellSelectionProxy.IsSelectionProxy(selectable.gameObject))
            {
                return false;
            }
            RowKind kind = selectable.GetComponent<BackwallSelectionObject>() != null ? RowKind.Backwall : RowKind.Cell;
            foreach (Row row in rows)
            {
                if (row.kind == kind && row.target != null)
                {
                    return true;
                }
            }
            return false;
        }

        private void AddStop(List<InterfaceTool.Intersection> intersections, KSelectable selectable, KSelectable previous, ref int previousStop)
        {
            if (selectable == null || !UnderCursor(intersections, selectable))
            {
                return;
            }
            if (selectable == previous)
            {
                previousStop = cycle.Count;
            }
            cycle.Add(selectable);
        }

        private static bool UnderCursor(List<InterfaceTool.Intersection> intersections, KSelectable selectable)
        {
            foreach (InterfaceTool.Intersection intersection in intersections)
            {
                if (intersection.component == selectable)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
