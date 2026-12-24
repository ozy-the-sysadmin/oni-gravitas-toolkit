using System;
using System.Collections.Generic;
using HarmonyLib;
using PeterHan.PLib.UI;
using GravitasToolkit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A material picker in the Materials overlay. With a material picked, every building, tile, pipe,
    /// wire and bridge of the active asteroid that was built with it (as any of its ingredients) lights
    /// up, and everything else is dimmed; the panel counts them and the mass of that material in them,
    /// and Next moves the camera to each in turn. A material nothing there is built with (Algae, an ore not used yet)
    /// lights up where it lies instead: its natural tiles and loose pieces, in explored places only, and Next goes from
    /// one patch to the next. With no material picked the overlay is the game's own.
    ///
    /// How it sits in the game: OverlayModes.TileMode recolours its targets every frame through its
    /// ColorHighlightCondition array, with BringToFrontLayerSetting.Conditional: an object whose
    /// condition holds moves to the overlay layer with the returned colour, any other object goes back
    /// to layer 0, where the overlay shows it greyed. The feature wraps those conditions once (TileMode
    /// constructor), so the overlay's own code does all tinting and restores it; nothing is tinted
    /// outside it. The cells come from SimDebugView.GetTileColour (worker threads), which reads only a
    /// per-cell array filled on the main thread. The set of matches is built once when a material is
    /// picked or the overlay opens, and kept current through Components.BuildingCompletes' add and
    /// remove events while the overlay is open.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:overlay_materials", Summary = "Adds a material picker to the Materials overlay that lights up where the picked material is.")]
    internal sealed class MaterialFinder : Feature
    {
        private static LocString PanelTitle = "Find a material";
        private static LocString PanelTitleTooltip = "Pick a material to light up everything built with it on this asteroid, or, if nothing is, where it lies in the ground and loose. Everything else is dimmed.";
        private static LocString SearchPlaceholder = "Search materials";
        private static LocString SearchTooltip = "Type part of a material's name to narrow the list";
        private static LocString MaterialTooltipFormat = "{0}\n{1}, holding {2} of it\n\nClick to show where it is used, click again to show all materials";
        private static LocString SummaryAll = "Showing all materials";
        private static LocString FoundTooltipFormat = "{0}\n{1} in the ground, {2} loose\n\nClick to show where it lies, click again to show all materials";
        private static LocString SummaryFoundFormat = "{0}: {1} in the ground, {2} loose";
        private static LocString SummaryFormat = "{0}: {1}, {2}";
        private static LocString SummaryNoneLeft = "{0}: none found on this asteroid";
        private static LocString SummaryStepFormat = "\nShowing {0} of {1}";
        private static LocString OneBuilding = "1 building";
        private static LocString ManyBuildingsFormat = "{0} buildings";
        private static LocString NextText = "Next";
        private static LocString NextTooltip = "Moves the camera to the next building made with this material, or the next place it lies";
        private static LocString ShowAllText = "Show all";
        private static LocString ShowAllTooltip = "Back to the normal Materials overlay";

        private const int GridColumns = 6;
        private const float IconCell = 40f;
        private const float IconSize = 30f;
        private const float UiRefreshSeconds = 0.5f;
        private const float HaloRefreshSeconds = 0.25f;
        private const float FoundRefreshSeconds = 2f;
        private const int HaloMaxRadius = 6;
        /// <summary>Zoom (orthographic size) where the glow starts, and how much more zoom adds a cell of glow.</summary>
        private const float HaloZoomStart = 12f;
        private const float HaloZoomPerCell = 12f;

        private static readonly Color MatchBright = new Color(1f, 0.8f, 0.12f, 1f);
        private static readonly Color MatchCellDark = new Color(0.5f, 0.36f, 0.02f, 1f);
        private static readonly Color MatchCellLight = new Color(0.92f, 0.68f, 0.06f, 1f);
        private static readonly Color DimSolid = new Color(0.16f, 0.16f, 0.16f, 1f);
        private static readonly Color DimOpen = new Color(0.06f, 0.06f, 0.06f, 1f);
        private static readonly Color SummaryAllColour = new Color(0.8f, 0.8f, 0.8f, 1f);

        private static MaterialFinder instance;

        // ---- The choice: kept for the game session ------------------------------------------------

        private static Tag selected = Tag.Invalid;
        private static Element selectedElement;
        private static string searchText = "";
        private static bool showNatural;
        private static bool showLoose;
        private static bool steady;

        // ---- Read by the cell colour function on worker threads ------------------------------------

        private static volatile bool cellsActive;
        /// <summary>Per cell, how many matching buildings cover it.</summary>
        private static volatile byte[] cellMarks;
        /// <summary>The picked element when natural deposits are shown, else null.</summary>
        private static volatile Element naturalElement;
        private static Color cellPulse = MatchCellLight;
        /// <summary>
        /// Per cell, the distance in half cells to the nearest matching cell, capped. Zoomed out, a
        /// glow of haloRadius cells is drawn around each match so a single wire still shows as a spot.
        /// </summary>
        private static volatile byte[] haloDistance;
        private static volatile int haloRadius;

        // ---- The session: while the Materials overlay is open ---------------------------------------

        private sealed class Stat
        {
            public int count;
            public float mass;
        }

        private static bool sessionOpen;
        private static int sessionWorld = -1;
        private static readonly Dictionary<Tag, Stat> stats = new Dictionary<Tag, Stat>();
        private static readonly List<BuildingComplete> matches = new List<BuildingComplete>();
        /// <summary>Instance ids of the matching buildings' PrimaryElement, the object the overlay highlights.</summary>
        private static readonly HashSet<int> matchIds = new HashSet<int>();
        private static float matchMass;
        private static int stepIndex = -1;
        private static Color highlightPulse = MatchBright;
        private static float loosePulse;
        /// <summary>Kilograms of each solid element (by its index) in explored natural tiles, and loose, on the session asteroid.</summary>
        private static float[] groundMass = Array.Empty<float>();
        private static float[] looseMass = Array.Empty<float>();
        /// <summary>Elements listed because they were found. It only grows during a session: no button leaves under the mouse.</summary>
        private static readonly HashSet<Tag> foundTags = new HashSet<Tag>();
        /// <summary>The picked material is in no building: its tiles and loose pieces are the matches.</summary>
        private static bool foundMode;
        /// <summary>The middle of each patch of the picked material, top to bottom (found mode).</summary>
        private static readonly List<Vector3> spots = new List<Vector3>();
        private static readonly List<int> patch = new List<int>();
        private static float lastFoundScan;
        private static bool haloDirty;
        private static float lastHaloBuild;
        private static readonly Action<BuildingComplete> onBuildingAdded = OnBuildingAdded;
        private static readonly Action<BuildingComplete> onBuildingRemoved = OnBuildingRemoved;

        // ---- The panel in the overlay legend --------------------------------------------------------

        private static GameObject panel;
        private static GameObject gridGo;
        private static LocText summaryText;
        private static GameObject nextButton;
        private static GameObject showAllButton;
        private static TMP_InputField searchField;
        private static OverlayLegend panelFailedFor;
        private static readonly List<KeyValuePair<string, GameObject>> gridButtons = new List<KeyValuePair<string, GameObject>>();
        private static bool tagSetChanged = true;
        private static bool summaryDirty = true;
        private static float lastUiRefresh;
        private static string lastSummary;
        private static readonly UnityEngine.Events.UnityAction<string> onSearchChanged = OnSearchChanged;

        public MaterialFinder()
        {
            instance = this;
        }

        public override string Id => "MaterialFinder";

        public override bool IsWanted(Options options) => options.MaterialFinder;

        protected override void InstallPatches()
        {
            Type tile = typeof(OverlayModes.TileMode);
            Postfix(AccessTools.Constructor(tile, Type.EmptyTypes),
                nameof(TileMode_Ctor_Postfix), "OverlayModes.TileMode()");
            Postfix(AccessTools.Method(tile, nameof(OverlayModes.TileMode.Enable)),
                nameof(TileMode_Enable_Postfix), "OverlayModes.TileMode.Enable");
            Postfix(AccessTools.Method(tile, nameof(OverlayModes.TileMode.Disable)),
                nameof(TileMode_Disable_Postfix), "OverlayModes.TileMode.Disable");
            Prefix(AccessTools.Method(tile, nameof(OverlayModes.TileMode.Update)),
                nameof(TileMode_Update_Prefix), "OverlayModes.TileMode.Update");
            Prefix(AccessTools.Method(tile, nameof(OverlayModes.TileMode.AddPrimaryElement)),
                nameof(AddPrimaryElement_Prefix), "OverlayModes.TileMode.AddPrimaryElement");
            Prefix(AccessTools.Method(typeof(SimDebugView), nameof(SimDebugView.GetTileColour)),
                nameof(GetTileColour_Prefix), "SimDebugView.GetTileColour");
            Postfix(AccessTools.Method(typeof(OverlayLegend), nameof(OverlayLegend.SetLegend), new[] { typeof(OverlayModes.Mode), typeof(bool) }),
                nameof(SetLegend_Postfix), "OverlayLegend.SetLegend");
            ForgetOnSceneLoad(ForgetColony);
        }

        protected override void OnActiveChanged()
        {
            ReadOptions();
            if (Active)
            {
                if (IsTileModeOpen())
                {
                    OpenSession();
                    ShowPanel();
                }
            }
            else
            {
                CloseSession();
            }
        }

        public override void OnOptionsChanged()
        {
            ReadOptions();
            if (sessionOpen)
            {
                summaryDirty = true;
                ApplyCellState();
            }
        }

        private static void ReadOptions()
        {
            Options options = Options.Instance;
            if (options != null)
            {
                showNatural = options.MaterialFinderNatural;
                showLoose = options.MaterialFinderLoose;
                steady = options.MaterialFinderSteady;
            }
        }

        private static bool Selecting => sessionOpen && selected.IsValid && instance.Active;

        private static bool IsTileModeOpen()
        {
            OverlayScreen screen = OverlayScreen.Instance;
            return screen != null && screen.GetMode() == OverlayModes.TileMode.ID;
        }

        // ---- The overlay ----------------------------------------------------------------------------

        /// <summary>Wraps the overlay's own highlight rule, so its per-frame code applies and undoes the finder's look.</summary>
        private static void TileMode_Ctor_Postfix(OverlayModes.TileMode __instance)
        {
            try
            {
                OverlayModes.ColorHighlightCondition[] original = __instance.highlightConditions;
                if (original == null)
                {
                    return;
                }
                var wrapped = new OverlayModes.ColorHighlightCondition[original.Length];
                for (int i = 0; i < original.Length; i++)
                {
                    OverlayModes.ColorHighlightCondition vanilla = original[i];
                    wrapped[i] = new OverlayModes.ColorHighlightCondition(
                        obj => HighlightColour(vanilla, obj),
                        obj => HighlightCondition(vanilla, obj));
                }
                __instance.highlightConditions = wrapped;
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.TileMode", e);
            }
        }

        private static bool HighlightCondition(OverlayModes.ColorHighlightCondition vanilla, KMonoBehaviour obj)
        {
            bool shown = vanilla.highlight_condition(obj);
            if (!shown || !Selecting)
            {
                return shown;
            }
            try
            {
                return obj != null && (matchIds.Contains(obj.GetInstanceID()) || (LooseShown && IsLooseMatch(obj as PrimaryElement)));
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.HighlightCondition", e);
                return shown;
            }
        }

        private static Color HighlightColour(OverlayModes.ColorHighlightCondition vanilla, KMonoBehaviour obj)
        {
            if (Selecting && obj != null && (foundMode || matchIds.Contains(obj.GetInstanceID())))
            {
                return highlightPulse;
            }
            Color colour = vanilla.highlight_color(obj);
            // Loose items keep their element's colour, brightened in time with the pulse: a dull
            // colour such as steel's would hardly stand out from the dimmed rest otherwise.
            return Selecting && showLoose ? Color.Lerp(colour, Color.white, loosePulse) : colour;
        }

        private static bool LooseShown => showLoose || foundMode;

        /// <summary>A loose item of the picked material (an element chunk, or an item such as Reed Fiber).</summary>
        private static bool IsLooseMatch(PrimaryElement element)
        {
            return element != null && element.TryGetComponent(out KPrefabID id) && id.PrefabTag == selected
                && element.TryGetComponent(out Pickupable _);
        }

        private static void TileMode_Enable_Postfix()
        {
            try
            {
                if (instance.Active)
                {
                    OpenSession();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.Enable", e);
            }
        }

        private static void TileMode_Disable_Postfix()
        {
            try
            {
                CloseSession();
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.Disable", e);
            }
        }

        private static void TileMode_Update_Prefix()
        {
            try
            {
                if (!instance.Active)
                {
                    return;
                }
                if (!sessionOpen)
                {
                    OpenSession();
                }
                else if (ClusterManager.Instance != null && ClusterManager.Instance.activeWorldId != sessionWorld)
                {
                    Rescan();
                }
                else if (foundMode != (selected.IsValid && !stats.ContainsKey(selected)))
                {
                    // The first building of the picked material was built, or the last one went.
                    Rescan();
                }
                else if (Time.unscaledTime - lastFoundScan >= FoundRefreshSeconds)
                {
                    ScanFound();
                }
                if (selected.IsValid)
                {
                    // The overlays' own pulse (used when a pipe network is hovered), 0 to 1; steady: its bright end.
                    float pulse = steady ? 1f : (OverlayModes.ModeUtil.GetHighlightScale() - 0.5f) * 2f;
                    highlightPulse = Color.Lerp(MatchBright, Color.white, pulse * 0.6f);
                    cellPulse = Color.Lerp(MatchCellDark, MatchCellLight, pulse);
                    loosePulse = 0.25f + pulse * 0.5f;
                    UpdateHalo();
                }
                if (panel == null)
                {
                    // Covers the option being turned on while the overlay is open.
                    OverlayLegend legend = OverlayLegend.Instance;
                    if (legend != null && legend != panelFailedFor && legend.currentMode is OverlayModes.TileMode)
                    {
                        ShowPanel();
                    }
                }
                else if ((tagSetChanged || summaryDirty) && Time.unscaledTime - lastUiRefresh >= UiRefreshSeconds)
                {
                    RefreshPanel();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.Update", e);
            }
        }

        /// <summary>
        /// The overlay's AddPrimaryElement without its category filter, while a material is picked: the
        /// picked material must show whatever the category ticks are. Objects that do not match are not
        /// added, so they stay as the game draws them outside the overlay layer.
        /// </summary>
        private static bool AddPrimaryElement_Prefix(OverlayModes.TileMode __instance, PrimaryElement primaryElement,
            Extents viewExtents, bool isFogOfWarEnabled)
        {
            if (!Selecting)
            {
                return true;
            }
            try
            {
                if (primaryElement == null || __instance.layerTargets.Contains(primaryElement))
                {
                    return false;
                }
                if (!matchIds.Contains(primaryElement.GetInstanceID()) && !(LooseShown && IsLooseMatch(primaryElement)))
                {
                    return false;
                }
                Extents other = Extents.From(primaryElement);
                if (isFogOfWarEnabled)
                {
                    Extents visible = viewExtents.Intersect(other);
                    if (!visible.IsValid || !__instance.AnyCellsVisibleUnsafe(visible))
                    {
                        return false;
                    }
                }
                else if (!viewExtents.Overlaps(other))
                {
                    return false;
                }
                __instance.layerTargets.Add(primaryElement);
                if (primaryElement.TryGetComponent(out KBatchedAnimController controller))
                {
                    __instance.UpdateHighlight(primaryElement, controller, true, __instance.highlightConditions,
                        OverlayModes.BringToFrontLayerSetting.Conditional, __instance.targetLayer);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.AddPrimaryElement", e);
                return true;
            }
        }

        /// <summary>Called by the game on worker threads, once per visible cell per frame. Reads arrays only.</summary>
        private static bool GetTileColour_Prefix(int cell, ref Color __result)
        {
            if (!cellsActive)
            {
                return true;
            }
            try
            {
                byte[] marks = cellMarks;
                if (marks != null && (uint)cell < (uint)marks.Length && marks[cell] != 0)
                {
                    __result = cellPulse;
                    return false;
                }
                Element natural = naturalElement;
                if (natural != null && Grid.Element[cell] == natural && !Grid.Foundation[cell])
                {
                    __result = natural.substance.uiColour;
                    return false;
                }
                Color dim = Grid.Solid[cell] ? DimSolid : DimOpen;
                int radius = haloRadius;
                byte[] halo = haloDistance;
                // The distances are in half cells.
                if (radius > 0 && halo != null && (uint)cell < (uint)halo.Length && halo[cell] <= 2 * radius)
                {
                    // Strong next to the match, fading outwards.
                    float strength = 1f - (halo[cell] - 2) / (2f * radius);
                    __result = Color.Lerp(dim, cellPulse, 0.2f + 0.6f * strength);
                    return false;
                }
                __result = dim;
                return false;
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.GetTileColour", e);
                return true;
            }
        }

        // ---- The match set --------------------------------------------------------------------------

        private static void OpenSession()
        {
            ReadOptions();
            // Unsubscribing first: a colony load clears these events without telling anyone.
            Subscribe(false);
            Subscribe(true);
            sessionOpen = true;
            Rescan();
        }

        /// <summary>The events, not Cmps.Register, which would replay every existing building to every subscriber.</summary>
        private static void Subscribe(bool on)
        {
            if (on)
            {
                Components.BuildingCompletes.OnAdd += onBuildingAdded;
                Components.BuildingCompletes.OnRemove += onBuildingRemoved;
            }
            else
            {
                Components.BuildingCompletes.OnAdd -= onBuildingAdded;
                Components.BuildingCompletes.OnRemove -= onBuildingRemoved;
            }
        }

        private static void CloseSession()
        {
            if (sessionOpen)
            {
                Subscribe(false);
            }
            ClearSession();
            DestroyPanel();
        }

        /// <summary>The panel goes with the scene: only the references to it are dropped.</summary>
        private static void ForgetColony()
        {
            if (sessionOpen)
            {
                Subscribe(false);
            }
            ClearSession();
            ForgetPanel();
            panelFailedFor = null;
        }

        private static void ClearSession()
        {
            sessionOpen = false;
            sessionWorld = -1;
            stats.Clear();
            matches.Clear();
            matchIds.Clear();
            matchMass = 0f;
            stepIndex = -1;
            foundTags.Clear();
            spots.Clear();
            foundMode = false;
            ApplyCellState();
        }

        /// <summary>One pass over the buildings: material counts for the picker, and the matches of the picked material.</summary>
        private static void Rescan()
        {
            sessionWorld = ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : 0;
            stats.Clear();
            matches.Clear();
            matchIds.Clear();
            foundTags.Clear();
            matchMass = 0f;
            stepIndex = -1;
            selectedElement = selected.IsValid ? ElementLoader.GetElement(selected) : null;

            byte[] marks = null;
            if (selected.IsValid)
            {
                marks = cellMarks;
                if (marks == null || marks.Length != Grid.CellCount)
                {
                    marks = new byte[Grid.CellCount];
                }
                else
                {
                    Array.Clear(marks, 0, marks.Length);
                }
            }
            cellMarks = marks;
            haloDirty = true;

            List<BuildingComplete> buildings = Components.BuildingCompletes.Items;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingComplete building = buildings[i];
                if (building != null && building.GetMyWorldId() == sessionWorld)
                {
                    Count(building, 1);
                }
            }
            matches.Sort(CompareTopDown);
            foundMode = selected.IsValid && !stats.ContainsKey(selected);
            ScanFound();
            tagSetChanged = true;
            summaryDirty = true;
            ApplyCellState();
        }

        /// <summary>
        /// One pass over the asteroid's cells and loose items: how much of each solid lies there (only where the player
        /// has explored, so nothing hidden is given away) and, in found mode, the cells and patches of the picked one.
        /// </summary>
        private static void ScanFound()
        {
            lastFoundScan = Time.unscaledTime;
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(sessionWorld) : null;
            if (world == null)
            {
                return;
            }
            List<Element> elements = ElementLoader.elements;
            if (groundMass.Length != elements.Count)
            {
                groundMass = new float[elements.Count];
                looseMass = new float[elements.Count];
            }
            Array.Clear(groundMass, 0, groundMass.Length);
            Array.Clear(looseMass, 0, looseMass.Length);
            byte[] marks = foundMode ? cellMarks : null;
            if (marks != null)
            {
                Array.Clear(marks, 0, marks.Length);
                haloDirty = true;
            }
            int pickedIdx = marks != null && selectedElement != null ? selectedElement.idx : -1;
            int width = Grid.WidthInCells;
            Vector2I offset = world.WorldOffset;
            Vector2I size = world.WorldSize;
            for (int y = offset.y; y < offset.y + size.y; y++)
            {
                for (int x = offset.x; x < offset.x + size.x; x++)
                {
                    int cell = y * width + x;
                    if (!Grid.Solid[cell] || Grid.Foundation[cell] || Grid.HasDoor[cell] || !Grid.IsVisible(cell))
                    {
                        continue;
                    }
                    int idx = Grid.ElementIdx[cell];
                    groundMass[idx] += Grid.Mass[cell];
                    if (idx == pickedIdx)
                    {
                        marks[cell] = 1;
                    }
                }
            }
            List<Pickupable> items = Components.Pickupables.Items;
            for (int i = 0; i < items.Count; i++)
            {
                Pickupable item = items[i];
                if (item == null || item.storage != null || item.PrimaryElement == null)
                {
                    continue;
                }
                int cell = item.cachedCell;
                Element element = ElementLoader.GetElement(item.PrefabID());
                if (element == null || !element.IsSolid || !Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != sessionWorld || !Grid.IsVisible(cell))
                {
                    continue;
                }
                looseMass[element.idx] += item.PrimaryElement.Mass;
                if (element.idx == pickedIdx)
                {
                    marks[cell] = 1;
                }
            }
            for (int i = 0; i < elements.Count; i++)
            {
                // Neutronium can be neither dug nor used.
                if (groundMass[i] + looseMass[i] > 0f && elements[i].IsSolid && elements[i].id != SimHashes.Unobtanium && foundTags.Add(elements[i].tag))
                {
                    tagSetChanged = true;
                }
            }
            spots.Clear();
            if (marks != null)
            {
                for (int y = offset.y + size.y - 1; y >= offset.y; y--)
                {
                    for (int x = offset.x; x < offset.x + size.x; x++)
                    {
                        if (marks[y * width + x] == 1)
                        {
                            spots.Add(TakePatch(marks, y * width + x, width));
                        }
                    }
                }
                summaryDirty = true;
            }
        }

        /// <summary>The middle of the patch of marked cells touching this one (corners count); its cells are set to 2.</summary>
        private static Vector3 TakePatch(byte[] marks, int start, int width)
        {
            patch.Clear();
            patch.Add(start);
            marks[start] = 2;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < patch.Count; i++)
            {
                int cell = patch[i];
                sum += Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore);
                for (int dy = -width; dy <= width; dy += width)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int next = cell + dy + dx;
                        if ((uint)next < (uint)marks.Length && marks[next] == 1)
                        {
                            marks[next] = 2;
                            patch.Add(next);
                        }
                    }
                }
            }
            return sum / patch.Count;
        }

        private static float Ground(Tag tag) => MassOf(groundMass, tag);

        private static float Loose(Tag tag) => MassOf(looseMass, tag);

        private static float MassOf(float[] masses, Tag tag)
        {
            Element element = ElementLoader.GetElement(tag);
            return element != null && element.idx < masses.Length ? masses[element.idx] : 0f;
        }

        private static void ApplyCellState()
        {
            bool active = Selecting;
            naturalElement = active && showNatural && !foundMode && selectedElement != null && selectedElement.IsSolid ? selectedElement : null;
            cellsActive = active;
        }

        /// <summary>Top to bottom, then left to right, so Next sweeps the asteroid in reading order.</summary>
        private static int CompareTopDown(BuildingComplete a, BuildingComplete b)
        {
            int cellA = Grid.PosToCell(a);
            int cellB = Grid.PosToCell(b);
            int width = Grid.WidthInCells;
            int byRow = (cellB / width).CompareTo(cellA / width);
            return byRow != 0 ? byRow : (cellA % width).CompareTo(cellB % width);
        }

        /// <summary>Adds (sign 1) or removes (sign -1) one building's construction materials.</summary>
        private static void Count(BuildingComplete building, int sign)
        {
            Deconstructable deconstructable = building.GetComponent<Deconstructable>();
            Tag[] elements = deconstructable != null ? deconstructable.constructionElements : null;
            float pickedMass = 0f;
            bool picked = false;
            if (elements == null || elements.Length == 0)
            {
                PrimaryElement primary = building.primaryElement;
                if (primary == null || primary.Element == null)
                {
                    return;
                }
                Tag tag = primary.Element.tag;
                AddStat(tag, primary.Mass, sign);
                if (tag == selected)
                {
                    picked = true;
                    pickedMass = primary.Mass;
                }
            }
            else
            {
                float[] masses = building.Def != null ? building.Def.Mass : null;
                // Deconstruction returns only the ingredients the recipe has a mass for; buildings placed by
                // world generation can list more elements than that (a Bunker Tile of Steel and Sedimentary
                // Rock), and those extra ones are not really in it.
                int used = masses != null ? Math.Min(elements.Length, masses.Length) : elements.Length;
                for (int i = 0; i < used; i++)
                {
                    Tag tag = elements[i];
                    if (!tag.IsValid)
                    {
                        continue;
                    }
                    // The same material twice in one recipe counts once as a building, twice as mass.
                    float mass = masses != null ? masses[i] : 0f;
                    if (Array.IndexOf(elements, tag, 0, used) == i)
                    {
                        float total = mass;
                        for (int j = i + 1; j < used; j++)
                        {
                            if (elements[j] == tag && masses != null)
                            {
                                total += masses[j];
                            }
                        }
                        AddStat(tag, total, sign);
                        if (tag == selected)
                        {
                            picked = true;
                            pickedMass = total;
                        }
                    }
                }
            }
            if (picked)
            {
                if (sign > 0)
                {
                    AddMatch(building, pickedMass);
                }
                else
                {
                    RemoveMatch(building, pickedMass);
                }
            }
        }

        private static void AddStat(Tag tag, float mass, int sign)
        {
            if (!stats.TryGetValue(tag, out Stat stat))
            {
                if (sign < 0)
                {
                    return;
                }
                stat = new Stat();
                stats.Add(tag, stat);
                tagSetChanged = true;
            }
            stat.count += sign;
            stat.mass += sign * mass;
            if (stat.count <= 0)
            {
                stats.Remove(tag);
                tagSetChanged = true;
            }
        }

        private static void AddMatch(BuildingComplete building, float mass)
        {
            PrimaryElement primary = building.primaryElement;
            if (primary == null || !matchIds.Add(primary.GetInstanceID()))
            {
                return;
            }
            matches.Add(building);
            matchMass += mass;
            MarkCells(building, 1);
        }

        private static void RemoveMatch(BuildingComplete building, float mass)
        {
            PrimaryElement primary = building.primaryElement;
            if (primary == null || !matchIds.Remove(primary.GetInstanceID()))
            {
                return;
            }
            matches.Remove(building);
            matchMass = Mathf.Max(0f, matchMass - mass);
            MarkCells(building, -1);
        }

        /// <summary>Lights the building's footprint, so a single wire or tile shows even far zoomed out.</summary>
        private static void MarkCells(BuildingComplete building, int sign)
        {
            byte[] marks = cellMarks;
            int[] cells = building.PlacementCells;
            if (marks == null || cells == null)
            {
                return;
            }
            haloDirty = true;
            foreach (int cell in cells)
            {
                if ((uint)cell >= (uint)marks.Length)
                {
                    continue;
                }
                if (sign > 0 && marks[cell] < byte.MaxValue)
                {
                    marks[cell]++;
                }
                else if (sign < 0 && marks[cell] > 0)
                {
                    marks[cell]--;
                }
            }
        }

        /// <summary>Main thread, once a frame while a material is picked: the glow's size for the zoom, and its map when matches changed.</summary>
        private static void UpdateHalo()
        {
            CameraController camera = CameraController.Instance;
            float zoom = camera != null ? camera.OrthographicSize : 0f;
            haloRadius = Mathf.Clamp(Mathf.FloorToInt((zoom - HaloZoomStart) / HaloZoomPerCell), 0, HaloMaxRadius);
            if (haloRadius > 0 && (haloDirty || haloDistance == null) && Time.unscaledTime - lastHaloBuild >= HaloRefreshSeconds)
            {
                BuildHalo();
            }
        }

        /// <summary>
        /// Distance to the nearest marked cell over the session asteroid, in half cells (2 straight, 3
        /// diagonal, so the glow is round rather than square), in two raster passes (a chamfer transform):
        /// O(cells of the asteroid), no allocation after the first.
        /// </summary>
        private static void BuildHalo()
        {
            const int Straight = 2;
            const int Diagonal = 3;
            haloDirty = false;
            lastHaloBuild = Time.unscaledTime;
            byte[] marks = cellMarks;
            WorldContainer world = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(sessionWorld) : null;
            if (marks == null || world == null)
            {
                return;
            }
            byte[] dist = haloDistance;
            if (dist == null || dist.Length != marks.Length)
            {
                dist = new byte[marks.Length];
            }
            const byte Far = byte.MaxValue;
            int width = Grid.WidthInCells;
            Vector2I offset = world.WorldOffset;
            Vector2I size = world.WorldSize;
            int x0 = offset.x, y0 = offset.y, x1 = offset.x + size.x - 1, y1 = offset.y + size.y - 1;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int cell = y * width + x;
                    if (marks[cell] != 0)
                    {
                        dist[cell] = 0;
                        continue;
                    }
                    int best = Far;
                    if (x > x0) best = Math.Min(best, dist[cell - 1] + Straight);
                    if (y > y0)
                    {
                        int below = cell - width;
                        best = Math.Min(best, dist[below] + Straight);
                        if (x > x0) best = Math.Min(best, dist[below - 1] + Diagonal);
                        if (x < x1) best = Math.Min(best, dist[below + 1] + Diagonal);
                    }
                    dist[cell] = (byte)Math.Min(best, Far);
                }
            }
            for (int y = y1; y >= y0; y--)
            {
                for (int x = x1; x >= x0; x--)
                {
                    int cell = y * width + x;
                    int best = dist[cell];
                    if (best == 0)
                    {
                        continue;
                    }
                    if (x < x1) best = Math.Min(best, dist[cell + 1] + Straight);
                    if (y < y1)
                    {
                        int above = cell + width;
                        best = Math.Min(best, dist[above] + Straight);
                        if (x > x0) best = Math.Min(best, dist[above - 1] + Diagonal);
                        if (x < x1) best = Math.Min(best, dist[above + 1] + Diagonal);
                    }
                    dist[cell] = (byte)Math.Min(best, Far);
                }
            }
            haloDistance = dist;
        }

        private static void OnBuildingAdded(BuildingComplete building)
        {
            try
            {
                if (sessionOpen && instance.Active && building != null && building.GetMyWorldId() == sessionWorld)
                {
                    Count(building, 1);
                    summaryDirty = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.BuildingAdded", e);
            }
        }

        private static void OnBuildingRemoved(BuildingComplete building)
        {
            try
            {
                if (sessionOpen && instance.Active && building != null && building.GetMyWorldId() == sessionWorld)
                {
                    Count(building, -1);
                    summaryDirty = true;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.BuildingRemoved", e);
            }
        }

        // ---- Choosing -------------------------------------------------------------------------------

        private static void Pick(Tag tag)
        {
            selected = tag;
            if (sessionOpen)
            {
                Rescan();
                RefreshPanel();
            }
        }

        private static void OnMaterialClicked(Tag tag)
        {
            try
            {
                Pick(tag == selected ? Tag.Invalid : tag);
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.Pick", e);
            }
        }

        private static void GoToNext()
        {
            try
            {
                if (foundMode)
                {
                    if (spots.Count > 0)
                    {
                        stepIndex = (stepIndex + 1) % spots.Count;
                        CameraController.Instance?.CameraGoTo(spots[stepIndex], 2f, true);
                        summaryDirty = true;
                        RefreshPanel();
                    }
                    return;
                }
                matches.RemoveAll(building => building == null);
                if (matches.Count == 0)
                {
                    return;
                }
                stepIndex = (stepIndex + 1) % matches.Count;
                BuildingComplete target = matches[stepIndex];
                if (CameraController.Instance != null)
                {
                    CameraController.Instance.CameraGoTo(target.transform.GetPosition(), 2f, true);
                }
                KSelectable selectable = target.GetComponent<KSelectable>();
                if (selectable != null && SelectTool.Instance != null)
                {
                    SelectTool.Instance.Select(selectable, true);
                }
                summaryDirty = true;
                RefreshPanel();
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.Next", e);
            }
        }

        // ---- The panel ------------------------------------------------------------------------------

        private static void SetLegend_Postfix(OverlayLegend __instance, OverlayModes.Mode mode)
        {
            try
            {
                if (__instance != OverlayLegend.Instance)
                {
                    return;
                }
                if (instance.Active && mode is OverlayModes.TileMode)
                {
                    ShowPanel();
                }
                else
                {
                    DestroyPanel();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.SetLegend", e);
            }
        }

        private static void ShowPanel()
        {
            OverlayLegend legend = OverlayLegend.Instance;
            if (panel != null || legend == null)
            {
                return;
            }
            if (legend.diagramsParent == null || legend.diagramsParent.transform.parent == null)
            {
                panelFailedFor = legend;
                Log.Warn("MaterialFinder: the overlay legend has no content area; no material picker");
                return;
            }
            panelFailedFor = legend;

            var root = new PPanel("GravitasToolkitMaterialFinder")
            {
                Direction = PanelDirection.Vertical,
                Alignment = TextAnchor.UpperLeft,
                Spacing = 4,
                Margin = new RectOffset(6, 6, 4, 8),
                FlexSize = new Vector2(1f, 0f),
            };
            root.AddChild(new PLabel("Title")
            {
                Text = PanelTitle,
                ToolTip = PanelTitleTooltip,
                TextStyle = PUITuning.Fonts.UILightStyle,
                TextAlignment = TextAnchor.MiddleLeft,
                FlexSize = new Vector2(1f, 0f),
            });
            root.AddChild(new PTextField("Search")
            {
                Text = searchText,
                PlaceholderText = SearchPlaceholder,
                ToolTip = SearchTooltip,
                TextAlignment = TextAlignmentOptions.Left,
                MaxLength = 40,
                MinWidth = 200,
                FlexSize = new Vector2(1f, 0f),
            }.AddOnRealize(go => searchField = go.GetComponent<TMP_InputField>()));
            root.AddChild(new PPanel("Materials")
            {
                Alignment = TextAnchor.UpperLeft,
                FlexSize = new Vector2(1f, 0f),
            }.AddOnRealize(BuildGrid));
            root.AddChild(new PLabel("Summary")
            {
                Text = " ",
                DynamicSize = true,
                TextStyle = PUITuning.Fonts.UILightStyle,
                TextAlignment = TextAnchor.MiddleLeft,
                FlexSize = new Vector2(1f, 0f),
            }.AddOnRealize(go => summaryText = go.GetComponentInChildren<LocText>()));
            root.AddChild(new PPanel("Buttons")
            {
                Direction = PanelDirection.Horizontal,
                Alignment = TextAnchor.MiddleLeft,
                Spacing = 6,
                FlexSize = new Vector2(1f, 0f),
            }.AddChild(new PButton("Next")
            {
                Text = NextText,
                ToolTip = NextTooltip,
                OnClick = _ => GoToNext(),
            }.SetKleiBlueStyle().AddOnRealize(go => nextButton = go))
            .AddChild(new PButton("ShowAll")
            {
                Text = ShowAllText,
                ToolTip = ShowAllTooltip,
                OnClick = _ => OnMaterialClicked(Tag.Invalid),
            }.SetKleiBlueStyle().AddOnRealize(go => showAllButton = go)));

            GameObject built = root.Build();
            Transform parent = legend.diagramsParent.transform.parent;
            built.layer = parent.gameObject.layer;
            built.transform.SetParent(parent, false);
            built.transform.SetAsFirstSibling();
            panel = built;
            panelFailedFor = null;
            if (searchField != null)
            {
                searchField.onValueChanged.AddListener(onSearchChanged);
            }
            tagSetChanged = true;
            summaryDirty = true;
            RefreshPanel();
        }

        private static void BuildGrid(GameObject holder)
        {
            gridGo = PUIElements.CreateUI(holder, "Grid");
            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(IconCell, IconCell);
            grid.spacing = new Vector2(2f, 2f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        }

        private static void DestroyPanel()
        {
            if (panel == null)
            {
                panel = null;
                return;
            }
            // Hidden at once so the legend can be laid out again before Destroy takes effect.
            panel.SetActive(false);
            UnityEngine.Object.Destroy(panel);
            ForgetPanel();
            Relayout();
        }

        private static void ForgetPanel()
        {
            panel = null;
            gridGo = null;
            summaryText = null;
            nextButton = null;
            showAllButton = null;
            searchField = null;
            gridButtons.Clear();
            lastSummary = null;
        }

        private static void RefreshPanel()
        {
            if (panel == null)
            {
                return;
            }
            lastUiRefresh = Time.unscaledTime;
            bool layoutChanged = false;
            if (tagSetChanged)
            {
                tagSetChanged = false;
                RebuildGrid();
                layoutChanged = true;
            }
            if (summaryDirty)
            {
                summaryDirty = false;
                layoutChanged |= UpdateSummary();
            }
            if (layoutChanged)
            {
                Relayout();
            }
        }

        private static void RebuildGrid()
        {
            if (gridGo == null)
            {
                return;
            }
            for (int i = gridGo.transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = gridGo.transform.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
            gridButtons.Clear();

            var tags = new List<Tag>(stats.Keys);
            foreach (Tag tag in foundTags)
            {
                if (!stats.ContainsKey(tag))
                {
                    tags.Add(tag);
                }
            }
            if (selected.IsValid && !tags.Contains(selected))
            {
                tags.Add(selected);
            }
            tags.Sort(new TagNameComparer());
            foreach (Tag tag in tags)
            {
                Tag material = tag;
                string name = material.ProperNameStripLink();
                var sprite = Def.GetUISprite(material);
                var button = new PButton("Material")
                {
                    Sprite = sprite != null ? sprite.first : null,
                    SpriteTint = sprite != null ? sprite.second : Color.white,
                    SpriteSize = new Vector2(IconSize, IconSize),
                    MaintainSpriteAspect = true,
                    Margin = new RectOffset(2, 2, 2, 2),
                    ToolTip = name,
                    Color = material == selected ? PUITuning.Colors.ButtonPinkStyle : PUITuning.Colors.ButtonBlueStyle,
                    OnClick = _ => OnMaterialClicked(material),
                };
                GameObject go = button.Build();
                go.transform.SetParent(gridGo.transform, false);
                ToolTip tip = go.GetComponent<ToolTip>();
                if (tip != null)
                {
                    tip.OnToolTip = () => MaterialTooltip(material, name);
                }
                gridButtons.Add(new KeyValuePair<string, GameObject>(name, go));
            }
            ApplySearch();
        }

        private static string MaterialTooltip(Tag tag, string name)
        {
            return stats.TryGetValue(tag, out Stat stat)
                ? string.Format(MaterialTooltipFormat, name, Buildings(stat.count), GameUtil.GetFormattedMass(stat.mass))
                : string.Format(FoundTooltipFormat, name, GameUtil.GetFormattedMass(Ground(tag)), GameUtil.GetFormattedMass(Loose(tag)));
        }

        private static string Buildings(int count) => count == 1 ? OneBuilding : string.Format(ManyBuildingsFormat, count);

        /// <summary>Sets the summary line; true if its text changed (it may change height).</summary>
        private static bool UpdateSummary()
        {
            string text;
            bool picked = selected.IsValid;
            int places = 0;
            if (!picked)
            {
                text = SummaryAll;
            }
            else
            {
                matches.RemoveAll(building => building == null);
                places = foundMode ? spots.Count : matches.Count;
                string name = selected.ProperNameStripLink();
                text = places == 0
                    ? string.Format(SummaryNoneLeft, name)
                    : foundMode
                        ? string.Format(SummaryFoundFormat, name, GameUtil.GetFormattedMass(Ground(selected)), GameUtil.GetFormattedMass(Loose(selected)))
                        : string.Format(SummaryFormat, name, Buildings(places), GameUtil.GetFormattedMass(matchMass));
                if (stepIndex >= 0 && places > 0)
                {
                    text += string.Format(SummaryStepFormat, Mathf.Min(stepIndex, places - 1) + 1, places);
                }
            }
            PButton.SetButtonEnabled(nextButton, places > 0);
            PButton.SetButtonEnabled(showAllButton, picked);
            if (summaryText == null || text == lastSummary)
            {
                return false;
            }
            lastSummary = text;
            summaryText.color = picked ? MatchBright : SummaryAllColour;
            summaryText.SetText(text);
            return true;
        }

        private static void OnSearchChanged(string text)
        {
            try
            {
                searchText = text ?? "";
                ApplySearch();
                Relayout();
            }
            catch (Exception e)
            {
                Log.WarnOnce("MaterialFinder.Search", e);
            }
        }

        private static void ApplySearch()
        {
            string filter = searchText.Trim();
            foreach (KeyValuePair<string, GameObject> entry in gridButtons)
            {
                bool show = filter.Length == 0 || entry.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                if (entry.Value != null && entry.Value.activeSelf != show)
                {
                    entry.Value.SetActive(show);
                }
            }
        }

        /// <summary>The legend fixes its scroll height when filled; it must be measured again when the panel changes size.</summary>
        private static void Relayout()
        {
            OverlayLegend legend = OverlayLegend.Instance;
            if (legend != null && legend.scrollRectLayout != null)
            {
                legend.ConfigureUIHeight();
            }
        }
    }
}
