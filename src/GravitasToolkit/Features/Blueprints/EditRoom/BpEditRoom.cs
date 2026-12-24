using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Blueprints.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.Blueprints
{
    /// <summary>
    /// The blueprint being edited in its room (<see cref="BpRoomWorld"/>): the real buildings, edited with the game's own
    /// build menu, overlays and details panel plus a box tool to move and remove (<see cref="BpRoomTool"/>).
    ///
    /// The room's state is a blueprint as large as the room. Every edit of ours works out another state and makes the room
    /// match it (<see cref="Sync"/>); what the game's own tools and side screens change is read back after each click or
    /// key. Undo is a stack of these states.
    ///
    /// The game stays paused and instant build is on. Nothing here may reach the colony: saving, achievements and material
    /// discoveries wait until the room is gone (the patches in BlueprintsFeature.Room.cs).
    /// </summary>
    internal sealed class BpEditRoom
    {
        private const float CheckDelay = 0.15f;
        private const int UndoDepth = 100;
        private const int DestroyFrames = 4;
        private const int SettleFrames = 6;

        private static readonly CaptureOptions readOptions = new CaptureOptions { IncludeContext = false, IncludeCarried = false };

        private readonly Blueprint source;
        private readonly System.Action<bool> hidden;
        private readonly BpHudCover hud = new BpHudCover();
        private readonly Stack<Blueprint> undo = new Stack<Blueprint>();
        private readonly Dictionary<string, BlueprintPart> untouched = new Dictionary<string, BlueprintPart>();
        private readonly List<BlueprintPart> unknown = new List<BlueprintPart>();
        private Blueprint framed;
        private BpRoomWorld world;
        private HashSet<string> stateKeys;
        private float checkAt = -1f;
        /// <summary>The room turned the game's instant building on.</summary>
        private bool instantOn;
        private bool paused;
        private bool working;
        private bool leaving;
        private Blueprint rest;
        private Blueprint lifted;

        public static BpEditRoom Current { get; private set; }

        /// <summary>From the moment the room is made until the last trace of it is gone.</summary>
        public static bool IsOpen => Current != null;

        /// <summary>The room is on screen and takes input.</summary>
        public static bool Ready => Current != null && Current.state != null && !Current.leaving;

        /// <summary>What stands in the room now, in the room's own cells.</summary>
        private Blueprint state;

        public Blueprint State => state;

        public string Title { get; }

        /// <summary>The room is changing: tools wait.</summary>
        public bool Working => working;

        public bool CanUndo => undo.Count > 0;

        public int UnknownParts => unknown.Count;

        public bool Holds(int cell) => world != null && Grid.IsValidCell(cell) && world.Inside(Grid.CellColumn(cell), Grid.CellRow(cell));

        /// <summary>True when the game's grid has space for a room (Spaced Out) and nothing else is going on.</summary>
        public static bool Possible(Blueprint bp)
        {
            return !IsOpen && BlueprintsFeature.IsActive && bp != null && Game.Instance != null && SelectTool.Instance != null && BpRoomTool.Instance != null
                && SaveGame.Instance != null && BpRoomWorld.FindSize(bp, out Vector2I _);
        }

        /// <summary>Opens the room on a copy of <paramref name="bp"/>. <paramref name="hidden"/> is told true when the room
        /// takes the screen and false when the colony has it back.</summary>
        public static bool Open(Blueprint bp, string title, System.Action<bool> hidden)
        {
            if (!Possible(bp))
            {
                return false;
            }
            Current = new BpEditRoom(bp, title, hidden);
            Ticker.Run(Current.Guarded(Current.Enter()));
            return true;
        }

        private BpEditRoom(Blueprint bp, string title, System.Action<bool> hidden)
        {
            source = bp.Clone();
            Title = title;
            this.hidden = hidden;
        }

        // ---- Coming and going ----------------------------------------------------------------------------

        private IEnumerator Enter()
        {
            working = true;
            BpRoomWorld.FindSize(source, out Vector2I size);
            ManagementMenu.Instance?.CloseAll();
            SelectTool.Instance.Select(null, true);
            SelectTool.Instance.Activate();
            OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID, false);
            SpeedControlScreen.Instance.Pause(false);
            paused = true;
            world = BpRoomWorld.Create(size);
            if (world == null)
            {
                throw new InvalidOperationException("no free space in the grid");
            }
            int left = (world.Width - source.Width) / 2;
            int bottom = (world.Height - source.Height) / 2;
            framed = BlueprintTransforms.Framed(source, left, bottom, world.Width, world.Height);
            yield return Wait(3);
            hidden(true);
            HideColony();
            world.Enter(source.Width, source.Height);
            instantOn = !DebugHandler.InstantBuildMode;
            SetInstantBuild(true);
            BpRoomBuilder.Build(framed.Parts, world.X, world.Y, unknown);
            yield return Wait(1);
            Join(framed);
            yield return Settle();
            SetState(Read());
            RememberUntouched();
            OverlayScreen.Instance.OnOverlayChanged += OverlayChanged;
            Ticker.Update += Tick;
            working = false;
            BpRoomBar.Show(this);
        }

        /// <summary>Leaves the room; what was not saved is gone. <paramref name="then"/> runs once the colony is back on screen.</summary>
        public void Leave(System.Action then = null)
        {
            if (!leaving)
            {
                leaving = true;
                Ticker.Run(Guarded(Exit(then)));
            }
        }

        private IEnumerator Exit(System.Action then)
        {
            BackToColony();
            then?.Invoke();
            if (world != null)
            {
                yield return Wait(2);
                world.DestroyContents();
                yield return Wait(3);
                world.DestroyRest();
                yield return Wait(5);
                world.Free();
                world = null;
            }
            // The trackers look again a few frames after the last building is gone.
            yield return Wait(3);
            Forget();
        }

        /// <summary>The colony's screen, tools and pause as they were. Each step stands alone, so one failing leaves the others done.</summary>
        private void BackToColony()
        {
            Ticker.Update -= Tick;
            Step(() =>
            {
                if (OverlayScreen.Instance != null)
                {
                    OverlayScreen.Instance.OnOverlayChanged -= OverlayChanged;
                    OverlayScreen.Instance.ToggleOverlay(OverlayModes.None.ID, false);
                }
            });
            Step(BpRoomBar.Hide);
            Step(() => BlueprintPlacer.Instance.Cancel());
            Step(() =>
            {
                SelectTool.Instance.Select(null, true);
                SelectTool.Instance.Activate();
                PlanScreen.Instance?.CloseCategoryPanel(false);
            });
            Step(() =>
            {
                if (instantOn)
                {
                    SetInstantBuild(false);
                }
            });
            Step(() => world?.Exit());
            Step(hud.Restore);
            Step(() =>
            {
                if (paused)
                {
                    paused = false;
                    SpeedControlScreen.Instance.Unpause(false);
                }
            });
            Step(() => hidden(false));
        }

        private static void Step(System.Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Room.Leave." + action.Method.Name, e);
            }
        }

        /// <summary>Runs a routine of the room; an error leaves the room instead of leaving the player in it.</summary>
        private IEnumerator Guarded(IEnumerator routine)
        {
            Stack<IEnumerator> stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0 && Current == this)
            {
                bool more;
                try
                {
                    more = stack.Peek().MoveNext();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("Blueprints.Room", e);
                    if (leaving)
                    {
                        Forget();
                    }
                    else
                    {
                        Leave();
                    }
                    yield break;
                }
                if (!more)
                {
                    stack.Pop();
                }
                else if (stack.Peek().Current is IEnumerator inner)
                {
                    stack.Push(inner);
                }
                else
                {
                    yield return stack.Peek().Current;
                }
            }
        }

        /// <summary>The colony is being left, or the room is gone.</summary>
        public static void Forget()
        {
            if (Current != null)
            {
                Ticker.Update -= Current.Tick;
                // Instant building is static: it would stay on in the next colony. The game's own toggle needs a colony.
                if (Current.instantOn && DebugHandler.InstantBuildMode)
                {
                    DebugHandler.InstantBuildMode = false;
                    InterfaceTool.ToggleConfig(Action.DebugInstantBuildMode);
                }
                Current = null;
            }
            BpRoomBar.Forget();
        }

        private static IEnumerator Wait(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return null;
            }
        }

        /// <summary>Saved settings are given to a building once it has spawned.</summary>
        private static IEnumerator Settle()
        {
            yield return Wait(SettleFrames);
            while (PendingSettings.Waiting)
            {
                yield return null;
            }
            yield return Wait(2);
        }

        private static void SetInstantBuild(bool on)
        {
            if (DebugHandler.InstantBuildMode != on)
            {
                DebugHandler.ToggleInstantBuildMode();
            }
        }

        /// <summary>Everything about running a colony goes; the build menu, the overlays and the details panel stay.</summary>
        private void HideColony()
        {
            hud.Hide(TopLeftControlScreen.Instance);
            hud.Hide(MeterScreen.Instance);
            hud.Hide(SpeedControlScreen.Instance);
            hud.Hide(NotificationScreen.Instance);
            hud.Hide(BuildWatermark.Instance);
            hud.Hide(ManagementMenu.Instance);
            hud.Hide(WorldSelector.Instance);
            hud.Hide(PinnedResourcesPanel.Instance);
            hud.Hide(ColonyDiagnosticScreen.Instance);
            hud.Hide(AllResourcesScreen.Instance);
            hud.Hide(AllDiagnosticsScreen.Instance);
            ToolMenu tools = ToolMenu.Instance;
            if (tools != null && tools.basicTools.Count > 0 && tools.basicTools[0].toggle != null)
            {
                hud.Hide(tools.basicTools[0].toggle.transform.parent.parent);
            }
        }

        // ---- State -----------------------------------------------------------------------------------------

        private Blueprint Read()
        {
            CaptureResult read = BlueprintCapture.Capture(world.Id, world.X, world.Y, world.X + world.Width - 1, world.Y + world.Height - 1, readOptions);
            return read?.Blueprint ?? new Blueprint { Width = world.Width, Height = world.Height };
        }

        private void SetState(Blueprint now)
        {
            state = now;
            stateKeys = Keys(now);
        }

        private static HashSet<string> Keys(Blueprint bp)
        {
            HashSet<string> keys = new HashSet<string>();
            foreach (BlueprintPart part in bp.Parts)
            {
                keys.Add(Key(part));
            }
            return keys;
        }

        private static string Key(BlueprintPart part) => BuildKey(part) + "/" + part.Connections;

        /// <summary>What makes two parts the same building, joins aside.</summary>
        private static string BuildKey(BlueprintPart part)
        {
            StringBuilder key = new StringBuilder(PlaceKey(part.PrefabId, part.X, part.Y));
            key.Append('/').Append((int)part.Orientation).Append('/').Append(part.Facade);
            foreach (string material in part.Materials)
            {
                key.Append('/').Append(material);
            }
            if (part.Settings != null)
            {
                List<string> names = new List<string>(part.Settings.Keys);
                names.Sort(StringComparer.Ordinal);
                foreach (string name in names)
                {
                    key.Append('/').Append(name).Append('=').Append(part.Settings[name]);
                }
            }
            return key.ToString();
        }

        private static string PlaceKey(string prefab, int x, int y) => prefab + "/" + x + "/" + y;

        /// <summary>The room's own reading of each saved part: one that still reads the same is saved again exactly as it was,
        /// with whatever this game could not apply (another mod's settings, a missing material).</summary>
        private void RememberUntouched()
        {
            Dictionary<string, BlueprintPart> saved = new Dictionary<string, BlueprintPart>();
            foreach (BlueprintPart part in framed.Parts)
            {
                saved[PlaceKey(part.PrefabId, part.X, part.Y)] = part;
            }
            foreach (BlueprintPart part in state.Parts)
            {
                if (saved.TryGetValue(PlaceKey(part.PrefabId, part.X, part.Y), out BlueprintPart original))
                {
                    untouched[Key(part)] = original;
                }
            }
        }

        /// <summary>The blueprint to save: what stands in the room, the edges without parts cut off.</summary>
        public Blueprint Result()
        {
            Check();
            Blueprint result = framed.Clone();
            result.Parts.Clear();
            foreach (BlueprintPart part in state.Parts)
            {
                result.Parts.Add((untouched.TryGetValue(Key(part), out BlueprintPart original) ? original : part).Clone());
            }
            foreach (BlueprintPart part in unknown)
            {
                result.Parts.Add(part.Clone());
            }
            result.Touch();
            return BlueprintTransforms.Without(result, Array.Empty<int>(), out BlueprintTrim _);
        }

        public bool Empty => state == null || state.Parts.Count + unknown.Count == 0;

        // ---- Changes made with the game's own tools --------------------------------------------------------

        /// <summary>A key or a mouse button was let go: whatever it changed is read shortly after.</summary>
        public void InputEnded()
        {
            checkAt = Time.unscaledTime + CheckDelay;
        }

        private void Tick()
        {
            try
            {
                if (checkAt >= 0f && Time.unscaledTime >= checkAt)
                {
                    checkAt = -1f;
                    Check();
                }
                if (Input.GetKeyDown(KeyCode.Z) && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && !BpHost.DialogOpen)
                {
                    Undo();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Blueprints.Room.Tick", e);
            }
        }

        /// <summary>Reads the room; a difference is one step to undo.</summary>
        private void Check()
        {
            if (working || leaving || state == null)
            {
                return;
            }
            world.DestroyItems();
            Blueprint now = Read();
            HashSet<string> keys = Keys(now);
            if (keys.SetEquals(stateKeys))
            {
                return;
            }
            Push(state);
            state = now;
            stateKeys = keys;
            BpRoomBar.Refresh();
        }

        private void Push(Blueprint before)
        {
            undo.Push(before);
            if (undo.Count > UndoDepth)
            {
                Blueprint[] steps = undo.ToArray();
                undo.Clear();
                for (int i = UndoDepth / 2; i >= 0; i--)
                {
                    undo.Push(steps[i]);
                }
            }
        }

        public void Undo()
        {
            Check();
            if (working || leaving || undo.Count == 0)
            {
                return;
            }
            Change(undo.Pop(), false);
        }

        // ---- Edits -----------------------------------------------------------------------------------------

        /// <summary>The parts of the chosen layers a box touches, as indices into the state. World cells.</summary>
        public HashSet<int> PartsIn(int x0, int y0, int x1, int y1, byte layers)
        {
            HashSet<int> found = new HashSet<int>();
            foreach (ResolvedPart part in BlueprintAnalysis.For(state).Parts)
            {
                if (!BlueprintLayers.Contains(layers, part.Layer))
                {
                    continue;
                }
                foreach (Vector2I cell in part.Cells)
                {
                    int x = world.X + cell.x;
                    int y = world.Y + cell.y;
                    if (x >= x0 && x <= x1 && y >= y0 && y <= y1)
                    {
                        found.Add(part.Index);
                        break;
                    }
                }
            }
            return found;
        }

        public void Remove(HashSet<int> parts)
        {
            if (!working && parts.Count > 0)
            {
                Change(BlueprintTransforms.Cut(state, parts), true);
            }
        }

        /// <summary>The details panel's Deconstruct.</summary>
        public void Remove(GameObject building)
        {
            Check();
            int index = IndexOf(building);
            if (index >= 0)
            {
                Remove(new HashSet<int> { index });
            }
        }

        /// <summary>The details panel's Change Material: the same building with its settings, joins and skin.</summary>
        public void ChangeMaterial(GameObject building, Tag material)
        {
            Check();
            int index = IndexOf(building);
            if (working || index < 0 || state.Parts[index].Materials.Length == 0 || state.Parts[index].Materials[0] == material.Name)
            {
                return;
            }
            Blueprint next = state.Clone();
            BlueprintPart part = next.Parts[index];
            part.Materials[0] = material.Name;
            Change(next, true, () => Select(part));
        }

        private void Select(BlueprintPart part)
        {
            if (Standing().TryGetValue(PlaceKey(part.PrefabId, part.X, part.Y), out GameObject building) && building.TryGetComponent(out KSelectable selectable))
            {
                SelectTool.Instance.Select(selectable);
            }
        }

        private int IndexOf(GameObject building)
        {
            if (building == null || !building.TryGetComponent(out BuildingComplete complete))
            {
                return -1;
            }
            Grid.CellToXY(complete.GetCell(), out int x, out int y);
            return state.Parts.FindIndex(p => p.X == x - world.X && p.Y == y - world.Y && p.PrefabId == complete.Def.PrefabID);
        }

        /// <summary>Takes parts off the room and hangs them on the cursor, where <paramref name="grabCell"/> was.</summary>
        public void Lift(HashSet<int> parts, int grabCell)
        {
            if (working || parts.Count == 0)
            {
                return;
            }
            HashSet<int> others = new HashSet<int>();
            for (int i = 0; i < state.Parts.Count; i++)
            {
                if (!parts.Contains(i))
                {
                    others.Add(i);
                }
            }
            lifted = BlueprintTransforms.Without(state, others, out BlueprintTrim trim);
            rest = BlueprintTransforms.Cut(state, parts);
            Grid.CellToXY(grabCell, out int x, out int y);
            Vector2I grab = new Vector2I(x - world.X - trim.Left, y - world.Y - trim.Bottom);
            working = true;
            Ticker.Run(Guarded(LiftThenPlace(grab)));
        }

        private IEnumerator LiftThenPlace(Vector2I grab)
        {
            yield return Sync(rest);
            // Working until the parts are down again: nothing in between is a state to undo to.
            BlueprintPlacer placer = BlueprintPlacer.Instance;
            placer.Begin(new PlacementRequest { Blueprint = lifted, Room = this, Grab = grab });
            if (!placer.IsPlacing)
            {
                PlacingEnded();
            }
        }

        /// <summary>The placer: the lifted parts are put down with their lower left corner at a world cell.</summary>
        public void PutDown(PlacementPlan plan)
        {
            Blueprint next = rest.Clone();
            foreach (PlanPart placed in plan.Parts)
            {
                BlueprintPart part = placed.Resolved.Part.Clone();
                part.X += plan.OriginX - world.X;
                part.Y += plan.OriginY - world.Y;
                next.Parts.Add(part);
            }
            next.Touch();
            rest = null;
            lifted = null;
            Change(next, true, BpRoomTool.Reactivate);
        }

        /// <summary>The placer ended. Parts still in the air go back where they were.</summary>
        public void PlacingEnded()
        {
            if (rest != null && !leaving)
            {
                rest = null;
                lifted = null;
                Change(state, false);
            }
        }

        // ---- Making the room match -------------------------------------------------------------------------

        private void Change(Blueprint next, bool undoable, System.Action then = null)
        {
            if (undoable)
            {
                Push(state);
            }
            working = true;
            BpRoomBar.Refresh();
            Ticker.Run(Guarded(ChangeThenRead(next, then)));
        }

        private IEnumerator ChangeThenRead(Blueprint next, System.Action then)
        {
            yield return Sync(next);
            SetState(Read());
            working = false;
            BpRoomBar.Refresh();
            then?.Invoke();
        }

        /// <summary>Destroys what the target does not have, builds what is missing and sets the joins; the rest is not touched.</summary>
        private IEnumerator Sync(Blueprint target)
        {
            HashSet<string> wanted = new HashSet<string>();
            foreach (BlueprintPart part in target.Parts)
            {
                wanted.Add(BuildKey(part));
            }
            Dictionary<string, GameObject> standing = Standing();
            HashSet<string> kept = new HashSet<string>();
            bool destroyed = false;
            foreach (BlueprintPart part in Read().Parts)
            {
                string key = BuildKey(part);
                if (wanted.Contains(key))
                {
                    kept.Add(key);
                }
                else if (standing.TryGetValue(PlaceKey(part.PrefabId, part.X, part.Y), out GameObject building))
                {
                    if (SelectTool.Instance.selected != null && SelectTool.Instance.selected.gameObject == building)
                    {
                        SelectTool.Instance.Select(null, true);
                    }
                    Util.KDestroyGameObject(building);
                    destroyed = true;
                }
            }
            if (destroyed)
            {
                yield return Wait(DestroyFrames);
            }
            List<BlueprintPart> missing = target.Parts.FindAll(p => !kept.Contains(BuildKey(p)));
            BpRoomBuilder.Build(missing, world.X, world.Y, null);
            yield return Wait(1);
            Join(target);
            if (missing.Count > 0)
            {
                yield return Settle();
            }
            world.DestroyItems();
        }

        /// <summary>Joins exactly as saved, whatever the pieces joined to when they were built or a neighbour went.</summary>
        private void Join(Blueprint target)
        {
            Dictionary<string, GameObject> standing = Standing();
            foreach (BlueprintPart part in target.Parts)
            {
                if (!standing.TryGetValue(PlaceKey(part.PrefabId, part.X, part.Y), out GameObject building)
                    || !building.TryGetComponent(out KAnimGraphTileVisualizer visualizer))
                {
                    continue;
                }
                UtilityConnections joins = (UtilityConnections)(part.Connections & 15);
                if (visualizer.Connections != joins)
                {
                    visualizer.UpdateConnections(joins);
                    visualizer.Connections = joins;
                }
            }
        }

        private Dictionary<string, GameObject> Standing()
        {
            Dictionary<string, GameObject> standing = new Dictionary<string, GameObject>();
            foreach (BuildingComplete building in Components.BuildingCompletes.Items)
            {
                int cell = building.GetCell();
                if (Holds(cell))
                {
                    Grid.CellToXY(cell, out int x, out int y);
                    standing[PlaceKey(building.Def.PrefabID, x - world.X, y - world.Y)] = building.gameObject;
                }
            }
            return standing;
        }

        private static void OverlayChanged(HashedString mode)
        {
            BpRoomTool.LayersFor(mode);
            BpRoomBar.Refresh();
        }
    }
}
