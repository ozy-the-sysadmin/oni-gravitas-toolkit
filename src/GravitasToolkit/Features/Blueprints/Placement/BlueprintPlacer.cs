using System;
using System.Collections;
using System.Collections.Generic;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>What one confirmed placement made, for its result and for Undo.</summary>
    internal sealed class PlacementRecord
    {
        public readonly List<GameObject> Sites = new List<GameObject>();
        public readonly List<GameObject> Digs = new List<GameObject>();
        /// <summary>Existing utilities whose joins were extended, with their previous mask.</summary>
        public readonly List<KeyValuePair<KAnimGraphTileVisualizer, int>> Joins = new List<KeyValuePair<KAnimGraphTileVisualizer, int>>();
        public GameObject Outline;
        public byte Layers;
        public int Placed;
        public int Skipped;
        public int Blocked;
        public int ToDig;
        public int OnePerWorld;
        public bool Instant;
    }

    /// <summary>
    /// The placement session: prepares the plan, drives the ghost and the cursor card, creates the orders on click,
    /// keeps a short Undo stack and reports results.
    ///
    /// <see cref="Begin"/> hides nothing itself: the UI closes or parks its own windows before calling it (during
    /// placement only the ghost and a cursor card are shown); outside a loaded colony it raises <see cref="Finished"/>
    /// at once with Cancelled = true. Finished is raised exactly once per Begin (placement ended by the player, by
    /// Cancel, or after one confirmed placement without KeepPlacing), and again once per <see cref="UndoLast"/> with the
    /// undo's result (Undone = true).
    ///
    /// Every order is made by the game's own placement calls, exactly as its tools make them:
    /// <c>BuildingDef.TryPlace(null, pos, orientation, materials, facade, restrictToActiveWorld: true)</c> for new
    /// sites (BuildTool.TryBuild, BaseUtilityBuildTool.BuildPath), <c>TryReplaceTile</c> plus the ReplacementLayer
    /// slot for replacements (BuildTool.TryBuild), <c>KAnimGraphTileVisualizer.Connections</c> on new utility sites
    /// and <c>UpdateConnections</c> on kept ones (BuildPath), the priority on <c>Prioritizable.SetMasterPriority</c>,
    /// a "DigPlacer" for open-space digs (DigTool.PlaceDig), and under the game's own instant build
    /// (<see cref="BlueprintGame.InstantBuild"/>) <c>BuildingDef.Build</c> with BuildTool's checks and temperature.
    /// Undo sends the game's cancel event (2127324410), as CancelTool does. Main thread only.
    /// </summary>
    internal sealed class BlueprintPlacer
    {
        public static readonly BlueprintPlacer Instance = new BlueprintPlacer();

        /// <summary>Placements kept for Undo.</summary>
        private const int UndoDepth = 10;

        /// <summary>Instant build: frames between retries of parts whose foundation (a tile built in the same
        /// placement) is not solid yet, and how long to keep retrying. Tiles become solid when the sim answers.</summary>
        private const int RetryEveryFrames = 10;
        private const int RetryForFrames = 300;

        private const int MaxHoverLines = 10;

        private PlacementRequest request;
        private PlacementPlan plan;
        private PlacementPlan planPlain;
        private PlacementPlan planMirrored;
        private bool mirrorAllowed;
        private bool mirrored;
        private readonly PlacementGhost ghost = new PlacementGhost();
        private PlacementResult session;
        private bool placing;
        private int cursorCell = Grid.InvalidCell;
        private string rotateKey = "O";
        private readonly List<PlacementRecord> undo = new List<PlacementRecord>();
        private readonly List<GameObject> outlines = new List<GameObject>();
        private readonly HashSet<BuildingDef> uniqueThisPlacement = new HashSet<BuildingDef>();
        private GameObject[] made = Array.Empty<GameObject>();
        private int instantRunning;
        private int sessionOnePerWorld;
        private PlacementResult pendingFinish;

        internal string HoverTitle = PlacementText.ToolTitle;
        internal string HoverAction = PlacementText.ActionPlace;
        internal readonly string[] HoverText = new string[MaxHoverLines];
        internal readonly bool[] HoverWarn = new bool[MaxHoverLines];
        internal int HoverCount;

        // Explicit accessors over a differently named field: publicizing GravitasToolkit for the test harness makes a
        // field-like event's backing field public, and the compiler then sees two members of that name.
        private Action<PlacementResult> finishedHandlers;

        public event Action<PlacementResult> Finished
        {
            add => finishedHandlers += value;
            remove => finishedHandlers -= value;
        }

        public bool IsPlacing => placing;

        /// <summary>Where the ghost stands in the world; false when none is shown.</summary>
        public bool GhostBounds(out Bounds bounds) => ghost.WorldBounds(out bounds);

        public bool CanUndoLast => undo.Count > 0;

        public int OutlineCount
        {
            get
            {
                outlines.RemoveAll(o => o == null);
                return outlines.Count;
            }
        }

        public void Begin(PlacementRequest placementRequest)
        {
            if (placing)
            {
                EndPlacing();
            }
            PlacementResult result = new PlacementResult();
            try
            {
                if (placementRequest == null || placementRequest.Blueprint == null || !BlueprintsFeature.IsActive || !ColonyReady())
                {
                    result.Cancelled = true;
                    Raise(result);
                    return;
                }
                request = placementRequest;
                byte layers = request.Layers == 0 ? BlueprintLayers.All : request.Layers;
                BlueprintAnalysis analysis = BlueprintAnalysis.For(request.Blueprint);
                analysis.Recheck();
                mirrorAllowed = analysis.MirrorCheck(layers).Feasible;
                mirrored = request.Mirror && mirrorAllowed;
                planPlain = null;
                planMirrored = null;
                plan = PlanFor(mirrored);
                ghost.Build(plan);
                session = result;
                sessionOnePerWorld = 0;
                rotateKey = GameUtil.GetActionString(Action.RotateBuilding);
                BlueprintPlaceTool tool = BlueprintPlaceTool.Instance != null ? BlueprintPlaceTool.Instance
                    : BlueprintPlaceTool.Create(PlayerController.Instance);
                if (ToolMenu.Instance != null)
                {
                    ToolMenu.Instance.ClearSelection();
                }
                cursorCell = Grid.InvalidCell;
                tool.ResetCell();
                placing = true;
                ghost.Activate();
                PlayerController.Instance.ActivateTool(tool);
                if (request.Room == null)
                {
                    ToolMenu.Instance.PriorityScreen.Show();
                }
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("Begin", e);
                bool wasPlacing = placing;
                placing = false;
                ghost.Hide();
                if (wasPlacing && PlayerController.Instance != null && SelectTool.Instance != null)
                {
                    SelectTool.Instance.Activate();
                }
                result.Cancelled = true;
                Raise(result);
            }
        }

        public void Cancel()
        {
            if (placing)
            {
                EndPlacing();
            }
        }

        public void UndoLast()
        {
            if (undo.Count == 0)
            {
                return;
            }
            PlacementRecord record = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            PlacementResult result = new PlacementResult { Undone = true, LayersPlaced = record.Layers };
            try
            {
                if (record.Outline != null)
                {
                    outlines.Remove(record.Outline);
                    PlacementGhost.DestroyOutline(record.Outline);
                }
                foreach (GameObject site in record.Sites)
                {
                    // Only orders still waiting: a finished building is no longer a Constructable and stays.
                    if (site != null && site.GetComponent<Constructable>() != null)
                    {
                        site.Trigger((int)GameHashes.Cancel);
                        result.Placed++;
                    }
                }
                foreach (GameObject dig in record.Digs)
                {
                    if (dig != null)
                    {
                        dig.Trigger((int)GameHashes.Cancel);
                        result.ToDig++;
                    }
                }
                for (int i = record.Joins.Count - 1; i >= 0; i--)
                {
                    KAnimGraphTileVisualizer vis = record.Joins[i].Key;
                    if (vis != null)
                    {
                        vis.UpdateConnections((UtilityConnections)record.Joins[i].Value);
                        vis.Connections = (UtilityConnections)record.Joins[i].Value;
                    }
                }
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("Undo", e);
            }
            Raise(result);
            if (placing)
            {
                Refresh();
            }
        }

        // ---- Outlines (BlueprintPlacement.ClearOutlines) -------------------------------------------------

        public void ClearOutlines()
        {
            foreach (GameObject o in outlines)
            {
                PlacementGhost.DestroyOutline(o);
            }
            outlines.Clear();
            foreach (PlacementRecord r in undo)
            {
                r.Outline = null;
            }
        }

        // ---- Tool callbacks ------------------------------------------------------------------------------

        public void OnCursorCell(int cell)
        {
            if (!placing)
            {
                return;
            }
            cursorCell = cell;
            Refresh();
        }

        public void OnFocus(bool focus)
        {
            if (placing)
            {
                ghost.SetVisible(focus);
            }
        }

        public void ToggleMirror()
        {
            if (!placing)
            {
                return;
            }
            if (!mirrorAllowed)
            {
                KMonoBehaviour.PlaySound(GlobalAssets.GetSound("Negative"));
                return;
            }
            try
            {
                mirrored = !mirrored;
                plan = PlanFor(mirrored);
                ghost.Build(plan);
                KMonoBehaviour.PlaySound(GlobalAssets.GetSound("HUD_Rotate"));
                Refresh();
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("Mirror", e);
            }
        }

        public void UndoFromKey()
        {
            if (CanUndoLast && (!placing || request.Room == null))
            {
                UndoLast();
            }
        }

        /// <summary>PlayerController.DeactivateTool prefix: our tool is being left (another tool, Escape, right-click).</summary>
        public void OnToolDeactivating()
        {
            if (placing)
            {
                // The game is already switching tools: do not start another switch from inside it.
                EndPlacing(false);
            }
        }

        public void OnClick(int cell)
        {
            if (!placing || plan == null)
            {
                return;
            }
            try
            {
                plan.OriginFor(cell, out int ox, out int oy);
                plan.Evaluate(ox, oy);
                if (request.Room != null)
                {
                    if (plan.CountBlocked > 0)
                    {
                        KMonoBehaviour.PlaySound(GlobalAssets.GetSound("Negative"));
                        return;
                    }
                    request.Room.PutDown(plan);
                    KMonoBehaviour.PlaySound(GlobalAssets.GetSound("Tile_Confirm"));
                    EndPlacing();
                    return;
                }
                PlacementRecord record = plan.OutlineOnly ? MakeOutline() : Execute(ox, oy);
                undo.Add(record);
                if (undo.Count > UndoDepth)
                {
                    undo.RemoveAt(0);
                }
                session.Placements++;
                session.LayersPlaced |= record.Layers;
                session.Placed += record.Placed;
                session.SkippedAlreadyThere += record.Skipped;
                session.Blocked += record.Blocked;
                session.ToDig += record.ToDig;
                AddReasons(session, record);
                KMonoBehaviour.PlaySound(GlobalAssets.GetSound("Tile_Confirm"));
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("Place", e);
            }
            if (!request.KeepPlacing)
            {
                EndPlacing();
            }
            else
            {
                cursorCell = cell;
                Refresh();
            }
        }

        // ---- Lifetime ------------------------------------------------------------------------------------

        /// <summary>Feature turned off: stop, forget Undo (orders stay, as any player order), remove outlines.</summary>
        public void Shutdown()
        {
            Cancel();
            undo.Clear();
            ClearOutlines();
            ghost.Destroy();
            PendingSettings.Clear();
        }

        /// <summary>Before a scene load: everything here belongs to the colony being left.</summary>
        public void ForgetColony()
        {
            placing = false;
            session = null;
            pendingFinish = null;
            instantRunning = 0;
            plan = null;
            planPlain = null;
            planMirrored = null;
            request = null;
            undo.Clear();
            outlines.Clear();
            ghost.Destroy();
            PendingSettings.Clear();
            Array.Clear(made, 0, made.Length);
            BlueprintPlaceTool.Instance = null;
        }

        private static bool ColonyReady()
        {
            return Game.Instance != null && PlayerController.Instance != null && ToolMenu.Instance != null
                && ToolMenu.Instance.PriorityScreen != null && SelectTool.Instance != null && ClusterManager.Instance != null
                && ClusterManager.Instance.activeWorld != null;
        }

        private PlacementPlan PlanFor(bool mirror)
        {
            if (mirror)
            {
                return planMirrored ?? (planMirrored = PlacementPlan.Prepare(request.Blueprint, request, true));
            }
            return planPlain ?? (planPlain = PlacementPlan.Prepare(request.Blueprint, request, false));
        }

        private void EndPlacing(bool switchTool = true)
        {
            placing = false;
            ghost.Hide();
            try
            {
                if (ToolMenu.Instance != null && ToolMenu.Instance.PriorityScreen != null)
                {
                    ToolMenu.Instance.PriorityScreen.Show(false);
                }
                if (switchTool && PlayerController.Instance != null && BlueprintPlaceTool.Instance != null
                    && PlayerController.Instance.ActiveTool == BlueprintPlaceTool.Instance && SelectTool.Instance != null)
                {
                    SelectTool.Instance.Activate();
                }
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("End", e);
            }
            PlacementResult result = session;
            session = null;
            if (result == null)
            {
                return;
            }
            if (request.Room != null)
            {
                request.Room.PlacingEnded();
                return;
            }
            result.Cancelled = result.Placements == 0;
            if (instantRunning > 0)
            {
                pendingFinish = result;
            }
            else
            {
                Raise(result);
            }
        }

        private void Raise(PlacementResult result)
        {
            try
            {
                finishedHandlers?.Invoke(result);
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("Finished", e);
            }
        }

        // ---- Evaluation and the cursor card --------------------------------------------------------------

        private void Refresh()
        {
            if (!placing || plan == null || !Grid.IsValidCell(cursorCell))
            {
                return;
            }
            try
            {
                plan.OriginFor(cursorCell, out int ox, out int oy);
                plan.Evaluate(ox, oy);
                ghost.Show(plan);
                BuildHover();
            }
            catch (Exception e)
            {
                PlacementPlan.WarnOnce("Evaluate", e);
            }
        }

        private void BuildHover()
        {
            if (request.Room != null)
            {
                BuildRoomHover();
                return;
            }
            bool instant = BlueprintGame.InstantBuild;
            HoverTitle = plan.OutlineOnly ? PlacementText.OutlineTitle : instant ? PlacementText.ToolTitleInstant : PlacementText.ToolTitle;
            HoverAction = plan.OutlineOnly ? PlacementText.ActionOutline : PlacementText.ActionPlace;
            HoverCount = 0;
            if (plan.OutlineOnly)
            {
                AddLine(PlacementText.OutlineHint, false);
            }
            else
            {
                string orders = instant ? string.Format(PlacementText.InstantFormat, plan.CountPlace)
                    : plan.CountPlace == 1 ? PlacementText.OrderOne : string.Format(PlacementText.OrdersFormat, plan.CountPlace);
                if (plan.DigCells.Count > 0)
                {
                    orders += string.Format(PlacementText.DigFormat, plan.DigCells.Count);
                }
                AddLine(orders, false);
                if (plan.CountAlready > 0)
                {
                    AddLine(string.Format(PlacementText.SkippedFormat, plan.CountAlready), false);
                }
            }
            if (plan.CountBlocked > 0)
            {
                AddLine(string.Format(PlacementText.BlockedFormat, plan.CountBlocked), true);
            }
            if (plan.CountUnavailable > 0)
            {
                AddLine(string.Format(PlacementText.UnavailableFormat, plan.CountUnavailable), true);
            }
            PlanPart under = plan.PartAtWorldCell(cursorCell);
            if (under != null && under.Outcome == PartOutcome.Blocked && !string.IsNullOrEmpty(under.FailReason))
            {
                AddLine(under.FailReason, true);
            }
            AddLine(mirrorAllowed ? string.Format(PlacementText.MirrorHintFormat, rotateKey) : PlacementText.MirrorRefused, false);
            if (CanUndoLast)
            {
                AddLine(PlacementText.UndoHint, false);
            }
        }

        private void BuildRoomHover()
        {
            HoverTitle = PlacementText.MoveTitle;
            HoverAction = PlacementText.ActionPlace;
            HoverCount = 0;
            if (plan.CountBlocked > 0)
            {
                AddLine(string.Format(PlacementText.MoveBlockedFormat, plan.CountBlocked), true);
                PlanPart under = plan.PartAtWorldCell(cursorCell);
                if (under != null && under.Outcome == PartOutcome.Blocked)
                {
                    AddLine(under.FailReason, true);
                }
            }
            if (mirrorAllowed)
            {
                AddLine(string.Format(PlacementText.MirrorHintFormat, rotateKey), false);
            }
        }

        private void AddLine(string text, bool warning)
        {
            if (HoverCount < MaxHoverLines)
            {
                HoverText[HoverCount] = text;
                HoverWarn[HoverCount] = warning;
                HoverCount++;
            }
        }

        // ---- Placing -------------------------------------------------------------------------------------

        private PlacementRecord MakeOutline()
        {
            PlacementRecord record = new PlacementRecord { Layers = plan.LayersWith(PartOutcome.Place, PartOutcome.Place) };
            record.Outline = ghost.MakeOutline(plan);
            if (record.Outline != null)
            {
                outlines.Add(record.Outline);
            }
            record.Blocked = plan.CountBlocked;
            return record;
        }

        private PlacementRecord Execute(int ox, int oy)
        {
            PlacementRecord record = new PlacementRecord { Instant = BlueprintGame.InstantBuild };
            PrioritySetting priority = ToolMenu.Instance.PriorityScreen.GetLastSelectedPriority();
            int activeWorld = ClusterManager.Instance.activeWorldId;
            if (made.Length < plan.Parts.Count)
            {
                made = new GameObject[plan.Parts.Count];
            }
            uniqueThisPlacement.Clear();
            List<Deferred> deferred = null;
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                made[i] = null;
                PlacePart(i, record, priority, activeWorld, ref deferred);
            }
            ApplyJoins(record);
            Array.Clear(made, 0, plan.Parts.Count);
            PlaceDigs(record, priority);
            if (deferred != null)
            {
                Ticker.Run(RetryFoundations(deferred, record, session));
            }
            return record;
        }

        /// <summary>Orders (or under instant build, builds) part <paramref name="i"/> and counts it in the record; what
        /// it made goes in <see cref="made"/>.</summary>
        private void PlacePart(int i, PlacementRecord record, PrioritySetting priority, int activeWorld, ref List<Deferred> deferred)
        {
            PlanPart p = plan.Parts[i];
            switch (p.Outcome)
            {
                case PartOutcome.Already:
                case PartOutcome.Join:
                    record.Skipped++;
                    return;
                case PartOutcome.Blocked:
                    record.Blocked++;
                    return;
                case PartOutcome.Unavailable:
                    return;
            }
            if (p.UniquePerWorld && !UniqueAllowed(p.Def, activeWorld))
            {
                p.Outcome = PartOutcome.Blocked;
                record.Blocked++;
                record.OnePerWorld++;
                return;
            }
            GameObject go = null;
            try
            {
                if (record.Instant)
                {
                    if (p.Outcome == PartOutcome.Place && TryBuildInstant(p, ref deferred, out go))
                    {
                        return;
                    }
                }
                else
                {
                    go = PlaceOrder(p);
                }
            }
            catch (Exception e)
            {
                // One part's failure must not lose the record of the orders already made (Undo needs it).
                PlacementPlan.WarnOnce("PlacePart", e);
                go = null;
            }
            if (go == null)
            {
                p.Outcome = PartOutcome.Blocked;
                record.Blocked++;
                return;
            }
            made[i] = go;
            RecordMade(p, go, record, priority);
        }

        /// <summary>Instant build of a part: built now when its place and foundation are valid; true when it was deferred
        /// instead (valid place, missing foundation: it waits for the tiles of this placement to turn solid).</summary>
        private static bool TryBuildInstant(PlanPart p, ref List<Deferred> deferred, out GameObject go)
        {
            go = null;
            if (InstantValid(p, p.WorldCell, out bool placeOnly))
            {
                go = BuildInstant(p, p.WorldCell);
                return false;
            }
            if (!placeOnly)
            {
                return false;
            }
            (deferred ?? (deferred = new List<Deferred>())).Add(new Deferred { Part = p, Cell = p.WorldCell });
            return true;
        }

        /// <summary>A construction order for the part: a new site, or a replacement in the def's ReplacementLayer slot.</summary>
        private static GameObject PlaceOrder(PlanPart p)
        {
            Vector3 pos = Grid.CellToPosCBC(p.WorldCell, Grid.SceneLayer.Building);
            if (p.Outcome == PartOutcome.Place)
            {
                return p.Def.TryPlace(null, pos, p.Orientation, p.Materials, p.FacadeId, true);
            }
            GameObject go = p.Def.TryReplaceTile(null, pos, p.Orientation, p.Materials, p.FacadeId);
            if (go != null)
            {
                Grid.Objects[p.WorldCell, (int)p.Def.ReplacementLayer] = go;
            }
            return go;
        }

        /// <summary>Counts what a part made and gives it its settings (and, for an order, the chosen priority).</summary>
        private void RecordMade(PlanPart p, GameObject go, PlacementRecord record, PrioritySetting priority)
        {
            record.Placed++;
            record.Layers |= BlueprintLayers.Bit(p.Layer);
            if (p.UniquePerWorld)
            {
                uniqueThisPlacement.Add(p.Def);
            }
            if (record.Instant)
            {
                if (p.Settings != null)
                {
                    PendingSettings.ApplyWhenSpawned(go, p.Settings);
                }
                return;
            }
            Prioritizable prioritizable = go.GetComponent<Prioritizable>();
            if (prioritizable != null)
            {
                prioritizable.SetMasterPriority(priority);
            }
            PendingSettings.Store(go, p.Settings);
            record.Sites.Add(go);
        }

        /// <summary>
        /// Joins after every part is placed (all before the new sites spawn), so a pipe joins only toward neighbours that
        /// really exist, exactly as saved. Kept utilities whose joins grow are recorded with their old mask for Undo.
        /// </summary>
        private void ApplyJoins(PlacementRecord record)
        {
            for (int i = 0; i < plan.Parts.Count; i++)
            {
                PlanPart p = plan.Parts[i];
                if (!p.IsUtility)
                {
                    continue;
                }
                if (p.Outcome == PartOutcome.Place && made[i] != null)
                {
                    KAnimGraphTileVisualizer vis = made[i].GetComponent<KAnimGraphTileVisualizer>();
                    if (vis != null)
                    {
                        vis.Connections = (UtilityConnections)plan.FinalMask(p);
                    }
                }
                else if (p.Outcome == PartOutcome.Join && p.Existing != null)
                {
                    KAnimGraphTileVisualizer vis = p.Existing.GetComponent<KAnimGraphTileVisualizer>();
                    int add = plan.FinalMask(p);
                    if (vis != null && add != 0)
                    {
                        int old = (int)vis.Connections;
                        int now = old | add;
                        if (now != old)
                        {
                            record.Joins.Add(new KeyValuePair<KAnimGraphTileVisualizer, int>(vis, old));
                            vis.UpdateConnections((UtilityConnections)now);
                            vis.Connections = (UtilityConnections)now;
                        }
                    }
                }
            }
        }

        /// <summary>Dig orders for open-space cells; the other dig cells lie under new sites and count in ToDig unless built instantly.</summary>
        private void PlaceDigs(PlacementRecord record, PrioritySetting priority)
        {
            int siteDigs = plan.DigCells.Count - plan.OpenDigCells.Count;
            record.ToDig = record.Instant ? 0 : siteDigs;
            foreach (int cell in plan.OpenDigCells)
            {
                GameObject dig = PlaceDig(cell, priority);
                if (dig != null)
                {
                    record.Digs.Add(dig);
                    record.ToDig++;
                }
            }
        }

        private bool UniqueAllowed(BuildingDef def, int world)
        {
            if (uniqueThisPlacement.Contains(def))
            {
                return false;
            }
            return BuildingInventory.Instance == null || BuildingInventory.Instance.BuildingCountForWorld_BAD_PERF(def.Tag, world) == 0;
        }

        /// <summary>BuildTool.TryBuild's instant-build test: build location (foundation) and place location.</summary>
        private static bool InstantValid(PlanPart p, int cell, out bool placeOnly)
        {
            bool place = p.Def.IsValidPlaceLocation(null, cell, p.Orientation, false, out string _, true);
            bool build = p.Def.IsValidBuildLocation(null, cell, p.Orientation, false, out string _);
            placeOnly = place && !build;
            return place && build;
        }

        /// <summary>BuildTool.TryBuild under instant build: uproot plants (building layer) or dig the natural
        /// backwall (backwall layer), then BuildingDef.Build at min(def temperature, lowest melting point - 10).</summary>
        private static GameObject BuildInstant(PlanPart p, int cell)
        {
            BuildingDef def = p.Def;
            CellOffset[] offsets = def.PlacementOffsets;
            for (int i = 0; i < offsets.Length; i++)
            {
                int c = Grid.OffsetCell(cell, Rotatable.GetRotatedCellOffset(offsets[i], p.Orientation));
                if (!Grid.IsValidCell(c))
                {
                    continue;
                }
                if (def.ObjectLayer == ObjectLayer.Building)
                {
                    if (Uprootable.CanUproot(Grid.Objects[c, (int)def.ObjectLayer], out Uprootable uprootable))
                    {
                        uprootable.CompleteWork(null);
                    }
                }
                else if (def.ObjectLayer == ObjectLayer.Backwall && BackwallManager.HasBackwall(c))
                {
                    SimMessages.Dig(c, -1, true, true);
                }
            }
            float temperature = Mathf.Min(def.Temperature, ElementLoader.GetMinMeltingPointAmongElements(p.Materials) - 10f);
            return def.Build(cell, p.Orientation, null, p.Materials, temperature, p.FacadeId, false, GameClock.Instance.GetTime());
        }

        private struct Deferred
        {
            public PlanPart Part;
            public int Cell;
        }

        private IEnumerator RetryFoundations(List<Deferred> pending, PlacementRecord record, PlacementResult owner)
        {
            instantRunning++;
            int built = 0;
            for (int waited = 0; waited < RetryForFrames && pending.Count > 0; waited += RetryEveryFrames)
            {
                for (int f = 0; f < RetryEveryFrames; f++)
                {
                    yield return null;
                }
                if (!BlueprintsFeature.IsActive || Game.Instance == null)
                {
                    break;
                }
                for (int i = 0; i < pending.Count; i++)
                {
                    Deferred d = pending[i];
                    try
                    {
                        if (InstantValid(d.Part, d.Cell, out bool _))
                        {
                            GameObject go = BuildInstant(d.Part, d.Cell);
                            if (go != null)
                            {
                                built++;
                                record.Layers |= BlueprintLayers.Bit(d.Part.Layer);
                                if (d.Part.Settings != null)
                                {
                                    PendingSettings.ApplyWhenSpawned(go, d.Part.Settings);
                                }
                            }
                            pending.RemoveAt(i--);
                        }
                    }
                    catch (Exception e)
                    {
                        PlacementPlan.WarnOnce("InstantRetry", e);
                        pending.RemoveAt(i--);
                    }
                }
            }
            record.Placed += built;
            record.Blocked += pending.Count;
            if (owner != null)
            {
                owner.Placed += built;
                owner.Blocked += pending.Count;
                owner.LayersPlaced |= record.Layers;
            }
            instantRunning--;
            if (instantRunning == 0 && pendingFinish != null)
            {
                PlacementResult result = pendingFinish;
                pendingFinish = null;
                Raise(result);
            }
            if (placing)
            {
                Refresh();
            }
        }

        /// <summary>DigTool.PlaceDig with the Tiles filter on and the natural backwall filter off, without depending on
        /// the dig tool's current filter state; the priority as MarkCellDigAction sets it.</summary>
        private static GameObject PlaceDig(int cell, PrioritySetting priority)
        {
            if (Grid.Objects[cell, (int)ObjectLayer.DigPlacer] != null || !PlacementPlan.NaturalSolid(cell))
            {
                return null;
            }
            for (int i = 0; i < (int)ObjectLayer.NumLayers; i++)
            {
                GameObject o = Grid.Objects[cell, i];
                if (o != null && o.GetComponent<Constructable>() != null)
                {
                    return null;
                }
            }
            GameObject prefab = Assets.GetPrefab(new Tag("DigPlacer"));
            if (prefab == null)
            {
                return null;
            }
            GameObject go = Util.KInstantiate(prefab);
            Diggable diggable = go.GetComponent<Diggable>();
            if (diggable != null)
            {
                diggable.digTypeFlags = 1;
            }
            go.SetActive(true);
            Grid.Objects[cell, (int)ObjectLayer.DigPlacer] = go;
            Vector3 position = Grid.CellToPosCBC(cell, Grid.SceneLayer.Move);
            position.z += -0.15f;
            go.transform.SetPosition(position);
            EasingAnimations easing = go.GetComponentInChildren<EasingAnimations>();
            if (easing != null)
            {
                easing.PlayAnimation("ScaleUp", 0f);
            }
            Prioritizable prioritizable = go.GetComponent<Prioritizable>();
            if (prioritizable != null)
            {
                prioritizable.SetMasterPriority(priority);
            }
            return go;
        }

        /// <summary>Rebuilds the result's reason lines: the plan's fixed ones (once, whatever the number of
        /// placements) and the session's blocked and one-per-asteroid counts.</summary>
        private void AddReasons(PlacementResult result, PlacementRecord record)
        {
            result.Reasons.Clear();
            if (plan != null)
            {
                result.Reasons.AddRange(plan.FixedReasons);
            }
            sessionOnePerWorld += record.OnePerWorld;
            int onePerWorld = sessionOnePerWorld;
            int blocked = result.Blocked - onePerWorld;
            if (blocked > 0)
            {
                result.Reasons.Add(new PlacementReasonLine
                {
                    Reason = PlacementReason.Blocked,
                    Text = string.Format(PlacementText.ReasonBlockedFormat, blocked),
                    Parts = blocked,
                });
            }
            if (onePerWorld > 0)
            {
                result.Reasons.Add(new PlacementReasonLine { Reason = PlacementReason.OnePerWorld, Text = PlacementText.ReasonOnePerWorld, Parts = onePerWorld });
            }
        }
    }
}
