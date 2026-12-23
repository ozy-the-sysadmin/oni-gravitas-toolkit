using System;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// The hover card without an overlay: everything under the cursor in one window, one row per thing (its kind on the
    /// left, its name, one or two values in aligned columns), grouped by layer: what stands there, the building layers
    /// (tiles, backwalls, wires, pipes, rails, automation), what fills the cell, debris. Critters and debris of one kind
    /// share a row. The row of the selected object (or, with nothing selected there, of what a click picks first) is
    /// gold, and its full card (every status line) stands beside the window.
    ///
    /// The game's own cards (<see cref="SelectToolHoverTextCard.UpdateHoverElements"/>) still draw every overlay.
    /// </summary>
    internal sealed partial class DebrisCard
    {
        private static LocString KindDuplicant = "Duplicant";
        private static LocString KindCritter = "Critter";
        private static LocString KindRobot = "Robot";
        private static LocString KindPlant = "Plant";
        private static LocString KindBuilding = "Building";
        private static LocString KindConstruction = "Planned";
        private static LocString KindObject = "Object";
        private static LocString KindTile = "Tile";
        private static LocString KindBackwall = "Backwall";
        private static LocString KindWire = "Wire";
        private static LocString KindPipe = "Pipe";
        private static LocString KindGasPipe = "Gas pipe";
        private static LocString KindRail = "Rail";
        private static LocString KindAutomation = "Automation";
        private static LocString KindGas = "Gas";
        private static LocString KindLiquid = "Liquid";
        private static LocString KindSolid = "Solid";
        private static LocString KindVacuum = "Vacuum";
        private static LocString KindDebris = "Debris";
        private static LocString Empty = "empty";
        private static LocString SignalGreen = "Green";
        private static LocString SignalRed = "Red";
        private static LocString OneOfFormat = "{0} of {1}";

        private const float KindGap = 10f;
        private const float ValueGap = 12f;
        private const int RowHeight = 20;
        private const int SectionGap = 9;

        private static readonly Color Gold = new Color(0.89f, 0.70f, 0.31f);

        private enum Section
        {
            Things,
            Structure,
            Cell,
            Debris,
        }

        private enum RowKind
        {
            Object,
            Cell,
            Backwall,
            Debris,
        }

        private sealed class Row
        {
            public Section section;
            public RowKind kind;
            public int structureOrder;
            public string kindText;
            public string name;
            public bool nameIsTitle;
            public string value1;
            public string value2;
            public Color value2Color;
            public bool value2Colored;
            public TextStyleSetting value2Style;
            public KSelectable target;
            public Tag tag;
            public readonly List<KSelectable> members = new List<KSelectable>();
            public Group debris;

            public void Reset()
            {
                kindText = name = value1 = value2 = null;
                nameIsTitle = true;
                value2Colored = false;
                value2Style = null;
                target = null;
                tag = Tag.Invalid;
                members.Clear();
                debris = null;
                structureOrder = 0;
            }
        }

        private struct Placed
        {
            public int row;
            public int column;
            public RectTransform rect;
            public float width;
        }

        private readonly List<Row> rowPool = new List<Row>();
        private readonly List<Row> rows = new List<Row>();
        private readonly List<Placed> placed = new List<Placed>();
        private readonly List<RectTransform> separators = new List<RectTransform>();
        private TextStyleSetting kindStyle;
        private int rowsUsed;

        /// <summary>The frame <see cref="rows"/> were last on screen.</summary>
        private int rowsFrame = -10;

        private Row NewRow()
        {
            if (rowsUsed == rowPool.Count)
            {
                rowPool.Add(new Row());
            }
            Row row = rowPool[rowsUsed++];
            row.Reset();
            rows.Add(row);
            return row;
        }

        /// <summary>The whole card in the default view; false (nothing drawn) where the game's own cards are drawn.</summary>
        private bool DrawWindow(SelectToolHoverTextCard card, List<KSelectable> hoverObjects)
        {
            if (OverlayScreen.Instance == null || OverlayScreen.Instance.mode != OverlayModes.None.ID || SimDebugView.Instance == null
                || SimDebugView.Instance.GetMode() != OverlayModes.None.ID || Camera.main == null || ClusterManager.Instance == null
                || HoverTextScreen.Instance == null || SelectTool.Instance == null)
            {
                return false;
            }
            int cell = Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos()));
            if (!Grid.IsValidCell(cell) || !Grid.IsVisible(cell) || Grid.WorldIdx[cell] != ClusterManager.Instance.activeWorldId)
            {
                return false;
            }
            if (card.iconWarning == null)
            {
                card.ConfigureHoverScreen();
            }

            CollectRows(card, hoverObjects, cell);
            rowsFrame = Time.frameCount;
            HoverTextDrawer drawer = HoverTextScreen.Instance.BeginDrawing();
            card.overlayValidHoverObjects.Clear();
            SelectToolHoverTextCard.highlightedObjects.Clear();
            card.currentSelectedSelectableIndex = -1;

            KSelectable selected = SelectTool.Instance.selected;
            int markedRow = -1;
            for (int i = 0; i < rows.Count && markedRow < 0; i++)
            {
                if (IsSelected(rows[i], selected, cell))
                {
                    markedRow = i;
                    card.currentSelectedSelectableIndex = i;
                }
            }
            if (markedRow < 0)
            {
                // What a click picks first: the front one of the tool's own list, just filled for this frame.
                List<InterfaceTool.Intersection> front = SelectTool.Instance.intersections;
                KSelectable first = front.Count > 0 ? front[0].component as KSelectable : null;
                for (int i = 0; i < rows.Count && markedRow < 0 && first != null; i++)
                {
                    if (rows[i].target == first || rows[i].members.Contains(first)
                        || (rows[i].debris != null && rows[i].debris.members.Contains(first)))
                    {
                        markedRow = i;
                    }
                }
            }
            if (rows.Count > 0)
            {
                DrawList(drawer, card, markedRow);
                if (markedRow >= 0)
                {
                    DrawBeside(drawer, card, rows[markedRow], selected);
                }
            }
            card.recentNumberOfDisplayedSelectables = rows.Count + 1;
            drawer.EndDrawing();
            return true;
        }

        private bool IsSelected(Row row, KSelectable selected, int cell)
        {
            if (selected == null)
            {
                return false;
            }
            switch (row.kind)
            {
                case RowKind.Cell:
                    return selected.TryGetComponent(out CellSelectionObject cellObject) && cellObject.SelectedCell == cell;
                case RowKind.Backwall:
                    return selected.GetComponent<BackwallSelectionObject>() != null && BackwallSelectionObject.Instance != null
                        && BackwallSelectionObject.Instance.SelectedCell == cell;
                case RowKind.Debris:
                    return row.debris.members.Contains(selected);
                default:
                    return row.target == selected || row.members.Contains(selected);
            }
        }

        // ---- Rows ---------------------------------------------------------------------------------------------------

        private void CollectRows(SelectToolHoverTextCard card, List<KSelectable> hoverObjects, int cell)
        {
            rows.Clear();
            rowsUsed = 0;
            loose.Clear();
            KSelectable cellProxy = null;
            KSelectable backwallProxy = null;
            bool showElement = !(Grid.DupePassable[cell] && Grid.Solid[cell]);
            foreach (KSelectable selectable in hoverObjects)
            {
                if (selectable == null || !card.ShouldShowSelectableInCurrentOverlay(selectable))
                {
                    continue;
                }
                if (ICellSelectionProxy.IsSelectionProxy(selectable.gameObject))
                {
                    if (selectable.GetComponent<BackwallSelectionObject>() != null)
                    {
                        backwallProxy = selectable;
                    }
                    else
                    {
                        cellProxy = selectable;
                    }
                    continue;
                }
                if (IsLooseItem(selectable))
                {
                    loose.Add(selectable);
                    continue;
                }
                if (selectable.TryGetComponent(out BuildingComplete complete))
                {
                    if (complete.Def.IsFoundation && Grid.Element[cell].IsSolid)
                    {
                        showElement = false;
                    }
                    if (complete.gameObject.GetDef<MakeBaseSolid.Def>() != null && Grid.Foundation[cell])
                    {
                        showElement = false;
                    }
                }
                AddObjectRow(card, selectable, cell);
            }

            if (showElement)
            {
                Element element = Grid.Element[cell];
                Row row = NewRow();
                row.section = Section.Cell;
                row.kind = RowKind.Cell;
                row.target = cellProxy;
                row.kindText = element.IsVacuum ? KindVacuum : element.IsGas ? KindGas : element.IsLiquid ? KindLiquid : KindSolid;
                row.name = element.nameUpperCase;
                if (!element.IsVacuum)
                {
                    row.value1 = GameUtil.GetFormattedMass(Grid.Mass[cell]);
                    row.value2 = element.specificHeatCapacity == 0f ? "N/A" : GameUtil.GetFormattedTemperature(Grid.Temperature[cell]);
                }
                if (BackwallManager.HasBackwall(cell))
                {
                    BackwallManager.BackwallIndexer backwall = BackwallManager.At(cell);
                    Row wall = NewRow();
                    wall.section = Section.Structure;
                    wall.structureOrder = 9;
                    wall.kind = RowKind.Backwall;
                    wall.target = backwallProxy;
                    wall.kindText = KindBackwall;
                    wall.name = backwall.Element.nameUpperCase;
                    wall.value1 = GameUtil.GetFormattedMass(backwall.Mass);
                    wall.value2 = GameUtil.GetFormattedTemperature(backwall.Temperature);
                }
            }

            if (loose.Count > 0)
            {
                GroupLoose();
                bool first = true;
                foreach (Group group in groups)
                {
                    Row row = NewRow();
                    row.section = Section.Debris;
                    row.kind = RowKind.Debris;
                    row.debris = group;
                    row.target = group.members[0];
                    row.kindText = first ? (string)KindDebris : null;
                    row.nameIsTitle = false;
                    row.name = group.countable ? GameUtil.GetUnitFormattedName(group.name, group.units) : group.name;
                    row.value1 = GameUtil.GetFormattedMass(group.mass);
                    row.value2 = GameUtil.GetFormattedTemperature(group.minTemperature);
                    first = false;
                }
            }

            // Things in the order the game lists them, then the building layers in a fixed order, the cell, debris.
            StableOrder();
        }

        /// <summary>List.Sort is not stable: rows of one section and order keep the order they were added in.</summary>
        private void StableOrder()
        {
            for (int i = 1; i < rows.Count; i++)
            {
                Row row = rows[i];
                int j = i - 1;
                while (j >= 0 && Compare(rows[j], row) > 0)
                {
                    rows[j + 1] = rows[j];
                    j--;
                }
                rows[j + 1] = row;
            }
        }

        private int Compare(Row a, Row b)
        {
            int bySection = a.section.CompareTo(b.section);
            if (bySection != 0)
            {
                return bySection;
            }
            if (a.section == Section.Structure)
            {
                int byOrder = a.structureOrder.CompareTo(b.structureOrder);
                if (byOrder != 0)
                {
                    return byOrder;
                }
            }
            return rowPool.IndexOf(a).CompareTo(rowPool.IndexOf(b));
        }

        private void GroupLoose()
        {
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
        }

        /// <summary>Critters and robots of one kind share a row; Duplicants never do.</summary>
        private static bool Stacks(KSelectable selectable)
        {
            return selectable.GetComponent<MinionIdentity>() == null && selectable.GetComponent<CreatureBrain>() != null;
        }

        private void AddObjectRow(SelectToolHoverTextCard card, KSelectable selectable, int cell)
        {
            Tag tag = selectable.GetComponent<KPrefabID>() != null ? selectable.GetComponent<KPrefabID>().PrefabTag : Tag.Invalid;
            if (Stacks(selectable))
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    Row same = rows[i];
                    if (same.kind == RowKind.Object && same.members.Count > 0 && same.tag == tag)
                    {
                        same.members.Add(selectable);
                        same.name = StringFormatter.ToUpper(selectable.GetProperName()) + " ×" + same.members.Count;
                        return;
                    }
                }
            }
            Row row = NewRow();
            row.kind = RowKind.Object;
            row.target = selectable;
            row.tag = tag;
            row.section = Section.Things;
            if (Stacks(selectable))
            {
                row.members.Add(selectable);
            }
            row.name = StringFormatter.ToUpper(selectable.GetProperName());

            Building building = selectable.GetComponent<Building>();
            if (selectable.GetComponent<MinionIdentity>() != null)
            {
                row.kindText = KindDuplicant;
            }
            else if (selectable.HasTag(GameTags.Robot))
            {
                row.kindText = KindRobot;
            }
            else if (selectable.GetComponent<CreatureBrain>() != null)
            {
                row.kindText = KindCritter;
            }
            else if (selectable.HasTag(GameTags.Plant))
            {
                row.kindText = KindPlant;
            }
            else if (building != null)
            {
                BuildingDef def = building.Def;
                row.kindText = StructureKind(def, out int order);
                if (row.kindText != null)
                {
                    row.section = Section.Structure;
                    row.structureOrder = order;
                    if (UtilityValue(selectable, def, cell, row))
                    {
                        return;
                    }
                    PrimaryElement element = selectable.GetComponent<PrimaryElement>();
                    if (element != null && (def.IsFoundation || def.ObjectLayer == ObjectLayer.Backwall))
                    {
                        row.value1 = element.Element.name;
                        row.value2 = GameUtil.GetFormattedTemperature(element.Temperature);
                        return;
                    }
                }
                else
                {
                    row.kindText = selectable.GetComponent<Constructable>() != null ? (string)KindConstruction : (string)KindBuilding;
                }
            }
            else
            {
                row.kindText = KindObject;
            }
            StatusValue(card, selectable, row);
        }

        private static string StructureKind(BuildingDef def, out int order)
        {
            order = 0;
            if (def.IsFoundation)
            {
                return KindTile;
            }
            switch (def.ObjectLayer)
            {
                case ObjectLayer.Backwall:
                    order = 1;
                    return KindBackwall;
                case ObjectLayer.Wire:
                    order = 2;
                    return KindWire;
                case ObjectLayer.LiquidConduit:
                    order = 3;
                    return KindPipe;
                case ObjectLayer.GasConduit:
                    order = 4;
                    return KindGasPipe;
                case ObjectLayer.SolidConduit:
                    order = 5;
                    return KindRail;
                case ObjectLayer.LogicWire:
                    order = 6;
                    return KindAutomation;
                default:
                    return null;
            }
        }

        /// <summary>A pipe's contents and an automation wire's signal; false for anything else.</summary>
        private static bool UtilityValue(KSelectable selectable, BuildingDef def, int cell, Row row)
        {
            if (selectable.GetComponent<BuildingComplete>() == null)
            {
                return false;
            }
            if (def.ObjectLayer == ObjectLayer.LiquidConduit || def.ObjectLayer == ObjectLayer.GasConduit)
            {
                ConduitFlow flow = Conduit.GetFlowManager(def.ObjectLayer == ObjectLayer.LiquidConduit ? ConduitType.Liquid : ConduitType.Gas);
                if (flow == null)
                {
                    return false;
                }
                ConduitFlow.ConduitContents contents = flow.GetContents(cell);
                if (contents.mass > 0f && contents.element != SimHashes.Vacuum)
                {
                    Element element = ElementLoader.FindElementByHash(contents.element);
                    row.value1 = (element != null ? element.name + "  " : "") + GameUtil.GetFormattedMass(contents.mass);
                    row.value2 = GameUtil.GetFormattedTemperature(contents.temperature);
                }
                else
                {
                    row.value2 = Empty;
                }
                return true;
            }
            if (def.ObjectLayer == ObjectLayer.LogicWire && Game.Instance != null && Game.Instance.logicCircuitManager != null)
            {
                LogicCircuitNetwork network = Game.Instance.logicCircuitManager.GetNetworkForCell(cell);
                if (network == null)
                {
                    return false;
                }
                bool on = network.OutputValue > 0;
                row.value2 = on ? (string)SignalGreen : (string)SignalRed;
                row.value2Colored = true;
                Color color = on ? (Color)GlobalAssets.Instance.colorSet.logicOn : (Color)GlobalAssets.Instance.colorSet.logicOff;
                color.a = 1f;
                row.value2Color = color;
                return true;
            }
            return false;
        }

        /// <summary>One status line: the first warning, else the first main one, else the first shown.</summary>
        private static void StatusValue(SelectToolHoverTextCard card, KSelectable selectable, Row row)
        {
            StatusItemGroup items = selectable.GetStatusItemGroup();
            if (items == null)
            {
                return;
            }
            int warning = -1, main = -1, any = -1;
            for (int i = 0; i < items.Count; i++)
            {
                StatusItemGroup.Entry entry = items[i];
                if (entry.item == null || !card.ShowStatusItemInCurrentOverlay(entry.item))
                {
                    continue;
                }
                if (warning < 0 && card.IsStatusItemWarning(entry))
                {
                    warning = i;
                }
                if (main < 0 && entry.category != null && entry.category.Id == "Main")
                {
                    main = i;
                }
                if (any < 0)
                {
                    any = i;
                }
            }
            int pick = warning >= 0 ? warning : main >= 0 ? main : any;
            if (pick >= 0)
            {
                row.value2 = items[pick].GetName();
                row.value2Style = warning >= 0 ? card.HoverTextStyleSettings[1] : null;
            }
        }

        // ---- Drawing ------------------------------------------------------------------------------------------------

        private TextStyleSetting KindStyle(SelectToolHoverTextCard card)
        {
            if (kindStyle == null)
            {
                kindStyle = UnityEngine.Object.Instantiate(card.Styles_BodyText.Standard);
                kindStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(card.Styles_BodyText.Standard.fontSize * 0.72f));
                kindStyle.textColor = new Color(0.56f, 0.59f, 0.68f);
            }
            return kindStyle;
        }

        private void DrawList(HoverTextDrawer drawer, SelectToolHoverTextCard card, int markedRow)
        {
            TextStyleSetting body = card.Styles_BodyText.Standard;
            TextStyleSetting title = card.Styles_Title.Standard;
            TextStyleSetting kind = KindStyle(card);
            placed.Clear();
            separators.Clear();

            drawer.BeginShadowBar();
            float left = drawer.rootPos.x;
            int count = Mathf.Min(rows.Count, Options.Instance.DebrisCardMaxRows);
            for (int i = 0; i < count; i++)
            {
                // Keep the marked row visible when the list is cut short.
                int index = (i == count - 1 && markedRow >= count) ? markedRow : i;
                Row row = rows[index];
                if (i > 0)
                {
                    bool newSection = row.section != rows[i - 1].section;
                    drawer.NewLine(newSection ? RowHeight + SectionGap : RowHeight);
                    if (newSection)
                    {
                        HoverTextDrawer.Pool<UnityEngine.UI.Image>.Entry line = drawer.iconWidgets.Draw(
                            new Vector2(left, drawer.currentPos.y + SectionGap / 2f + 1f));
                        line.widget.sprite = null;
                        line.widget.color = new Color(1f, 1f, 1f, 0.13f);
                        separators.Add(line.rect);
                    }
                }
                bool marked = index == markedRow;
                if (!string.IsNullOrEmpty(row.kindText))
                {
                    Place(drawer, i, 0, row.kindText, kind, null);
                }
                Color? nameColor = marked ? Gold : (Color?)null;
                Place(drawer, i, 1, row.name, row.nameIsTitle ? title : body, nameColor);
                if (row.value1 != null)
                {
                    Place(drawer, i, 2, row.value1, body, null);
                }
                if (row.value2 != null)
                {
                    Place(drawer, i, 3, row.value2, row.value2Style ?? body, row.value2Colored ? row.value2Color : (Color?)null);
                }
            }
            if (rows.Count > count)
            {
                drawer.NewLine(RowHeight);
                Place(drawer, count, 1, string.Format(MoreRowsFormat, rows.Count - count), body, null);
            }

            // Columns: the kind, the name, then the values right-aligned; a row with one value lets it span both columns.
            float kindWidth = 0f, nameWidth = 0f, value1Width = 0f, value2Width = 0f, singleWidth = 0f;
            for (int i = 0; i < placed.Count; i++)
            {
                Placed p = placed[i];
                switch (p.column)
                {
                    case 0:
                        kindWidth = Mathf.Max(kindWidth, p.width);
                        break;
                    case 1:
                        nameWidth = Mathf.Max(nameWidth, p.width);
                        break;
                    case 2:
                        value1Width = Mathf.Max(value1Width, p.width);
                        break;
                    default:
                        if (HasColumn(p.row, 2))
                        {
                            value2Width = Mathf.Max(value2Width, p.width);
                        }
                        else
                        {
                            singleWidth = Mathf.Max(singleWidth, p.width);
                        }
                        break;
                }
            }
            float nameX = left + (kindWidth > 0f ? kindWidth + KindGap : 0f);
            float valuesWidth = Mathf.Max(value1Width + (value1Width > 0f ? ValueGap : 0f) + value2Width, singleWidth);
            float right = nameX + nameWidth + (valuesWidth > 0f ? ValueGap + valuesWidth : 0f);
            float value1Right = right - value2Width - ValueGap;
            for (int i = 0; i < placed.Count; i++)
            {
                Placed p = placed[i];
                Vector2 at = p.rect.anchoredPosition;
                switch (p.column)
                {
                    case 0:
                        at.x = left;
                        // Smaller text, set on the row's baseline.
                        at.y -= 3f;
                        break;
                    case 1:
                        at.x = nameX;
                        break;
                    case 2:
                        at.x = value1Right - p.width;
                        break;
                    default:
                        at.x = right - p.width;
                        break;
                }
                p.rect.anchoredPosition = at;
            }
            foreach (RectTransform line in separators)
            {
                line.sizeDelta = new Vector2(right - left, 1f);
            }
            drawer.maxShadowX = right;
            drawer.EndShadowBar();
        }

        private bool HasColumn(int row, int column)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                if (placed[i].row == row && placed[i].column == column)
                {
                    return true;
                }
            }
            return false;
        }

        private void Place(HoverTextDrawer drawer, int row, int column, string text, TextStyleSetting style, Color? color)
        {
            float x = drawer.currentPos.x;
            if (color.HasValue)
            {
                drawer.DrawText(text, style, color.Value);
            }
            else
            {
                drawer.DrawText(text, style);
            }
            int index = drawer.textWidgets.drawnWidgets - 1;
            placed.Add(new Placed
            {
                row = row,
                column = column,
                rect = drawer.textWidgets.entries[index].rect,
                width = drawer.currentPos.x - x,
            });
            drawer.AddIndent(8);
        }

        /// <summary>The marked row's full card, as a second column beside the window (the drawer only flows downwards).</summary>
        private void DrawBeside(HoverTextDrawer drawer, SelectToolHoverTextCard card, Row row, KSelectable selected)
        {
            Vector2 savedRoot = drawer.rootPos;
            Vector2 top = drawer.shadowStartPos;
            float bottom = drawer.currentPos.y;
            float x = drawer.maxShadowX + drawer.skin.shadowBarBorder.x * 2f + drawer.skin.selectBorder.x * 2f + ColumnGap;
            drawer.rootPos = new Vector2(x, savedRoot.y);
            drawer.currentPos = new Vector2(x, top.y);
            drawer.firstShadowBar = true;
            try
            {
                switch (row.kind)
                {
                    case RowKind.Debris:
                        DrawDetails(drawer, card, row.debris);
                        break;
                    case RowKind.Cell:
                        DrawCellCard(drawer, card);
                        break;
                    case RowKind.Backwall:
                        DrawBackwallCard(drawer, card);
                        break;
                    default:
                        KSelectable target = row.target;
                        int position = 0;
                        if (row.members.Count > 1)
                        {
                            int at = selected != null ? row.members.IndexOf(selected) : -1;
                            target = at >= 0 ? selected : row.members[0];
                            position = (at >= 0 ? at : 0) + 1;
                        }
                        DrawObjectCard(drawer, card, target, position, row.members.Count);
                        break;
                }
            }
            finally
            {
                drawer.rootPos = savedRoot;
                drawer.currentPos = new Vector2(savedRoot.x, Mathf.Min(bottom, drawer.currentPos.y));
                drawer.firstShadowBar = false;
            }
        }

        /// <summary>The game's card for one object: its name, its status lines, and a building's temperature.</summary>
        private static void DrawObjectCard(HoverTextDrawer drawer, SelectToolHoverTextCard card, KSelectable target, int position, int of)
        {
            if (target == null)
            {
                return;
            }
            TextStyleSetting body = card.Styles_BodyText.Standard;
            drawer.BeginShadowBar(selected: true);
            string name = GameUtil.GetUnitFormattedName(target.gameObject, upperName: true);
            PrimaryElement element = target.GetComponent<PrimaryElement>();
            if (element != null && target.GetComponent<Building>() != null)
            {
                name = StringFormatter.Replace(StringFormatter.Replace(global::STRINGS.UI.TOOLS.GENERIC.BUILDING_HOVER_NAME_FMT, "{Name}", name),
                    "{Element}", element.Element.nameUpperCase);
            }
            drawer.DrawText(name, card.Styles_Title.Standard);
            if (of > 1)
            {
                DrawLine(drawer, card.iconDash, string.Format(OneOfFormat, position, of), body);
            }
            StatusItemGroup items = target.GetStatusItemGroup();
            int lines = 0;
            for (int pass = 0; pass < 2 && items != null; pass++)
            {
                for (int i = 0; i < items.Count && lines < SelectToolHoverTextCard.maxNumberOfDisplayedSelectableWarnings; i++)
                {
                    StatusItemGroup.Entry entry = items[i];
                    bool isMain = entry.category != null && entry.category.Id == "Main";
                    if (entry.item == null || isMain != (pass == 0) || !card.ShowStatusItemInCurrentOverlay(entry.item))
                    {
                        continue;
                    }
                    bool warning = card.IsStatusItemWarning(entry);
                    TextStyleSetting style = warning ? card.HoverTextStyleSettings[1] : body;
                    drawer.NewLine();
                    drawer.DrawIcon(entry.item.sprite != null ? entry.item.sprite.sprite : card.iconWarning, style.textColor);
                    drawer.DrawText(entry.GetName(), style);
                    lines++;
                }
            }
            if (element != null && target.GetComponent<Building>() != null && target.GetComponent<Constructable>() == null)
            {
                DrawLine(drawer, card.iconDash, GameUtil.GetFormattedTemperature(element.Temperature), body);
            }
            drawer.EndShadowBar();
        }

        /// <summary>The game's card for the cell's element.</summary>
        private static void DrawCellCard(HoverTextDrawer drawer, SelectToolHoverTextCard card)
        {
            int cell = Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos()));
            Element element = Grid.Element[cell];
            TextStyleSetting body = card.Styles_BodyText.Standard;
            drawer.BeginShadowBar(selected: true);
            drawer.DrawText(element.nameUpperCase, card.Styles_Title.Standard);
            if (Grid.DiseaseCount[cell] > 0)
            {
                DrawLine(drawer, card.iconDash, GameUtil.GetFormattedDisease(Grid.DiseaseIdx[cell], Grid.DiseaseCount[cell], color: true),
                    card.Styles_Values.Property.Standard);
            }
            if (!element.IsVacuum)
            {
                DrawLine(drawer, card.iconDash, element.GetMaterialCategoryTag().ProperName(), body);
                DrawLine(drawer, card.iconDash, GameUtil.GetFormattedMass(Grid.Mass[cell]), body);
                DrawLine(drawer, card.iconDash,
                    element.specificHeatCapacity == 0f ? "N/A" : GameUtil.GetFormattedTemperature(Grid.Temperature[cell]), body);
            }
            if (CellSelectionObject.IsExposedToSpace(cell))
            {
                DrawLine(drawer, card.iconDash, global::STRINGS.MISC.STATUSITEMS.SPACE.NAME, body);
            }
            if (Game.Instance.GetComponent<EntombedItemVisualizer>().IsEntombedItem(cell))
            {
                DrawLine(drawer, card.iconDash, global::STRINGS.MISC.STATUSITEMS.BURIEDITEM.NAME, body);
            }
            drawer.EndShadowBar();
        }

        private static void DrawBackwallCard(HoverTextDrawer drawer, SelectToolHoverTextCard card)
        {
            int cell = Grid.PosToCell(Camera.main.ScreenToWorldPoint(KInputManager.GetMousePos()));
            if (!BackwallManager.HasBackwall(cell))
            {
                return;
            }
            BackwallManager.BackwallIndexer backwall = BackwallManager.At(cell);
            TextStyleSetting body = card.Styles_BodyText.Standard;
            drawer.BeginShadowBar(selected: true);
            drawer.DrawText(backwall.Element.nameUpperCase + " " + global::STRINGS.UI.TOOLS.GENERIC.NATURAL_BACKWALL_LABEL, card.Styles_Title.Standard);
            DrawLine(drawer, card.iconDash, GameUtil.GetFormattedMass(backwall.Mass), body);
            DrawLine(drawer, card.iconDash, GameUtil.GetFormattedTemperature(backwall.Temperature), body);
            drawer.EndShadowBar();
        }
    }
}
