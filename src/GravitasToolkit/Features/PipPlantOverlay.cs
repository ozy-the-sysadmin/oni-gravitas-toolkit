using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// An overlay that shows where a Pip can plant a seed, and why not elsewhere.
    ///
    /// The rules are the game's own (PlantableCellQuery, used by the Pip's planting behaviour):
    /// a plant needs a free cell on solid ground (under a ceiling for hanging plants); the ground must
    /// be natural (not a built tile, unless it is a free farm plot of the right kind), softer than
    /// hardness 150 and of the kind the seed accepts; the plant must fit and survive there; and there
    /// may be at most two other plants in the 12 x 12 cells around the ground cell.
    ///
    /// Back walls (PlantableCellQuery.CheckValidBackWallPlotCell): a Pip whose planting def has canPlantBackWall (the
    /// aquatic Pip) also plants back-wall seeds (GameTags.BackwallSeed) in a free cell in front of a natural back wall,
    /// or in a free back-wall plot (a building in the Backwall layer); the 12 x 12 count is then around the plant's own
    /// cell. A cell is plantable when either the ground rules or the back-wall rules allow it. The back-wall rules are
    /// shown with a back-wall seed or such a Pip selected; without a seed, cells not under water count as unsuitable
    /// (every back-wall plant is aquatic).
    ///
    /// By default the overlay applies the rules common to every seed. Select a seed to apply that
    /// seed's own rules (the game's PlantableSeed.TestSuitableGround), and select a Pip to also mark
    /// the places that Pip cannot reach.
    ///
    /// Adding an overlay takes five registrations, all redone by the game on every colony load:
    /// the mode itself (OverlayScreen.RegisterModes), its per-cell colour function
    /// (SimDebugView.getColourFuncs), its menu button (OverlayMenu.InitializeToggles), its legend
    /// (OverlayLegend) and an entry in StatusItem's overlay table. The colour function is called from
    /// worker threads, so it only reads an array that the mode fills on the main thread. All five are made only
    /// when the option is on as the colony loads, so turning it on or off takes effect at the next load.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:overlay_farming", IdeaBy = "Peter Han", IdeaMod = "Pip Plant Overlay")]
    internal sealed class PipPlantOverlay : Feature
    {
        public static readonly HashedString ModeId = new HashedString("GravitasToolkitPipPlant");

        private const float RefreshSeconds = 0.5f;
        private const int PlantCountRadius = 6;
        private const int MaxNearbyPlants = 2;
        private const int MaxPlantableHardness = 150;

        // Player-visible text (STRINGS.GRAVITASTOOLKIT.PIP_PLANT_OVERLAY).
        private static LocString ButtonText = "Pip Planting Overlay";
        private static LocString ButtonTooltip = "Shows where a Pip can plant a seed. Select a seed for its own rules, or a Pip to see what it can reach.";

        private enum Reason : byte
        {
            None,
            CanPlant,
            Unreachable,
            Occupied,
            BuiltTile,
            TooHard,
            WrongGround,
            Crowded,
            Unsuitable,
        }

        private static readonly Color[] Palette =
        {
            new Color(0f, 0f, 0f, 0f),
            new Color(0.25f, 0.85f, 0.3f, 0.75f),
            new Color(0.95f, 0.85f, 0.2f, 0.75f),
            new Color(0.35f, 0.55f, 0.9f, 0.75f),
            new Color(0.55f, 0.55f, 0.55f, 0.75f),
            new Color(0.65f, 0.35f, 0.85f, 0.75f),
            new Color(0.6f, 0.4f, 0.2f, 0.75f),
            new Color(0.95f, 0.55f, 0.15f, 0.75f),
            new Color(0.9f, 0.2f, 0.2f, 0.75f),
        };

        // Legend: one name and tooltip per Reason after None.
        private static LocString LegendCanPlant = "Can be planted";
        private static LocString LegendUnreachable = "Out of the selected Pip's reach";
        private static LocString LegendOccupied = "Occupied";
        private static LocString LegendBuiltTile = "Built tile";
        private static LocString LegendTooHard = "Ground too hard";
        private static LocString LegendWrongGround = "Wrong kind of ground";
        private static LocString LegendCrowded = "Too many plants nearby";
        private static LocString LegendUnsuitable = "Plant would not survive";
        private static LocString LegendCanPlantTooltip = "A Pip can plant here.";
        private static LocString LegendUnreachableTooltip = "Plantable, but the selected Pip has no path to this cell.";
        private static LocString LegendOccupiedTooltip = "A plant or a building is already in this cell, or the farm plot below is in use.";
        private static LocString LegendBuiltTileTooltip = "Pips only plant in natural ground or in a free farm plot.";
        private static LocString LegendTooHardTooltip = "The ground is too hard (hardness 150 or more).";
        private static LocString LegendWrongGroundTooltip = "The selected seed does not grow in this kind of ground.";
        private static LocString LegendCrowdedTooltip = "More than two plants within the 12 x 12 cells around the ground cell.";
        private static LocString LegendUnsuitableTooltip = "The plant would be buried, flooded, at a lethal temperature, or has no room here.";

        /// <summary>Legend names by Reason, read when the legend is built.</summary>
        private static string[] LegendNames => new string[]
        {
            null, LegendCanPlant, LegendUnreachable, LegendOccupied, LegendBuiltTile, LegendTooHard, LegendWrongGround, LegendCrowded, LegendUnsuitable,
        };

        private static string[] LegendTooltips => new string[]
        {
            null, LegendCanPlantTooltip, LegendUnreachableTooltip, LegendOccupiedTooltip, LegendBuiltTileTooltip, LegendTooHardTooltip,
            LegendWrongGroundTooltip, LegendCrowdedTooltip, LegendUnsuitableTooltip,
        };

        private static PipPlantOverlay instance;

        /// <summary>What the colour function reads: one reason per cell. Replaced, never modified, once published.</summary>
        private static volatile byte[] published;

        private byte[] scratch;
        private float lastRefresh = float.MinValue;
        private KSelectable lastSelected;

        public PipPlantOverlay()
        {
            instance = this;
        }

        public override string Id => "PipPlantOverlay";

        public override string[] ConflictingMods => new[] { "PeterHan.PipPlantOverlay" };

        public override bool IsWanted(Options options) => options.PipPlantOverlay;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(OverlayScreen), nameof(OverlayScreen.RegisterModes)),
                nameof(RegisterModes_Postfix), "OverlayScreen.RegisterModes");
            Postfix(AccessTools.Method(typeof(SimDebugView), nameof(SimDebugView.OnPrefabInit)),
                nameof(SimDebugView_OnPrefabInit_Postfix), "SimDebugView.OnPrefabInit");
            Postfix(AccessTools.Method(typeof(OverlayMenu), nameof(OverlayMenu.InitializeToggles)),
                nameof(InitializeToggles_Postfix), "OverlayMenu.InitializeToggles");
            Postfix(AccessTools.Method(typeof(OverlayLegend), nameof(OverlayLegend.OnSpawn)),
                nameof(OverlayLegend_OnSpawn_Postfix), "OverlayLegend.OnSpawn");
        }

        // ---- Registration -----------------------------------------------------------------------

        private static void RegisterModes_Postfix(OverlayScreen __instance)
        {
            try
            {
                // Like the button, every registration is made per colony load and only with the option on then:
                // with it off the game's overlay tables are exactly the game's own.
                if (!instance.Active)
                {
                    return;
                }
                __instance.RegisterMode(new Mode());
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipPlantOverlay.RegisterModes", e);
            }
        }

        private static void SimDebugView_OnPrefabInit_Postfix(SimDebugView __instance)
        {
            try
            {
                if (!instance.Active)
                {
                    // The table is static: drop an entry left by an earlier colony loaded with the option on.
                    StatusItem.overlayBitfieldMap.Remove(ModeId);
                    return;
                }
                __instance.getColourFuncs[ModeId] = CellColour;
                // Without an entry the game logs a warning each time a hover card asks about this overlay.
                StatusItem.overlayBitfieldMap[ModeId] = StatusItem.StatusItemOverlays.None;
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipPlantOverlay.SimDebugView", e);
            }
        }

        private static void InitializeToggles_Postfix(OverlayMenu __instance)
        {
            try
            {
                // The button list is built once per colony load, so the toggle takes effect on the next load.
                if (instance.Active && __instance.overlayToggleInfos != null)
                {
                    __instance.overlayToggleInfos.Add(new OverlayMenu.OverlayToggleInfo(
                        ButtonText, "overlay_farming", ModeId, "", global::Action.NumActions, ButtonTooltip, ButtonText));
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipPlantOverlay.InitializeToggles", e);
            }
        }

        private static void OverlayLegend_OnSpawn_Postfix(OverlayLegend __instance)
        {
            try
            {
                List<OverlayLegend.OverlayInfo> infos = __instance.overlayInfoList;
                if (!instance.Active || __instance != OverlayLegend.Instance || infos == null || infos.Exists(info => info.mode == ModeId))
                {
                    return;
                }
                infos.Add(new OverlayLegend.OverlayInfo
                {
                    name = ButtonText,
                    mode = ModeId,
                    infoUnits = new List<OverlayLegend.OverlayInfoUnit>(),
                    isProgrammaticallyPopulated = true,
                });
            }
            catch (Exception e)
            {
                Log.WarnOnce("PipPlantOverlay.OverlayLegend", e);
            }
        }

        // ---- The mode ---------------------------------------------------------------------------

        private sealed class Mode : OverlayModes.Mode
        {
            public override HashedString ViewMode()
            {
                return ModeId;
            }

            public override string GetSoundName()
            {
                return "Harvest";
            }

            public override void Enable()
            {
                instance.lastRefresh = float.MinValue;
            }

            public override void Update()
            {
                try
                {
                    instance.Refresh();
                }
                catch (Exception e)
                {
                    Log.WarnOnce("PipPlantOverlay.Refresh", e);
                }
            }

            public override void Disable()
            {
                published = null;
            }

            public override List<LegendEntry> GetCustomLegendData()
            {
                string[] names = LegendNames;
                string[] tooltips = LegendTooltips;
                List<LegendEntry> entries = new List<LegendEntry>(names.Length);
                for (int i = 1; i < names.Length; i++)
                {
                    Color colour = Palette[i];
                    colour.a = 1f;
                    entries.Add(new LegendEntry(names[i], tooltips[i], colour));
                }
                return entries;
            }
        }

        /// <summary>Called by the game on worker threads, once per visible cell per frame.</summary>
        private static Color CellColour(SimDebugView view, int cell)
        {
            byte[] reasons = published;
            return reasons != null && (uint)cell < (uint)reasons.Length ? Palette[reasons[cell]] : Palette[0];
        }

        // ---- Working out the reasons (main thread) ----------------------------------------------

        private void Refresh()
        {
            KSelectable selected = SelectTool.Instance != null ? SelectTool.Instance.selected : null;
            float now = Time.unscaledTime;
            if (selected == lastSelected && now - lastRefresh < RefreshSeconds)
            {
                return;
            }
            lastSelected = selected;
            lastRefresh = now;

            // Fill the buffer that is not being read, then publish it.
            byte[] buffer = scratch;
            if (buffer == null || buffer.Length != Grid.CellCount)
            {
                buffer = new byte[Grid.CellCount];
            }
            else
            {
                Array.Clear(buffer, 0, buffer.Length);
            }
            scratch = published != null && published.Length == Grid.CellCount ? published : null;

            if (Active && ClusterManager.Instance != null)
            {
                PlantableSeed seed = selected != null ? selected.GetComponent<PlantableSeed>() : null;
                Navigator pip = selected != null && selected.gameObject.GetSMI<SeedPlantingMonitor.Instance>() != null
                    ? selected.GetComponent<Navigator>()
                    : null;
                bool hanging = seed != null && seed.Direction == SingleEntityReceptacle.ReceptacleDirection.Bottom;
                // Only a Pip that plants on back walls picks up back-wall seeds (SeedPlantingStates.FindSeed).
                bool backWall = seed != null ? seed.requireBackWallPlantable : pip != null && PlantsOnBackWalls(pip);
                byte activeWorld = (byte)ClusterManager.Instance.activeWorldId;

                Grid.GetVisibleExtents(out int minX, out int minY, out int maxX, out int maxY);
                minX = Mathf.Max(minX, 0);
                minY = Mathf.Max(minY, 0);
                maxX = Mathf.Min(maxX, Grid.WidthInCells - 1);
                maxY = Mathf.Min(maxY, Grid.HeightInCells - 1);
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        int cell = Grid.XYToCell(x, y);
                        if (Grid.WorldIdx[cell] == activeWorld && Grid.IsVisible(cell))
                        {
                            buffer[cell] = (byte)Classify(cell, seed, hanging, pip, backWall);
                        }
                    }
                }
            }
            published = buffer;
        }

        /// <summary>Whether this Pip's planting behaviour may use back walls (SeedPlantingStates.Def.canPlantBackWall).</summary>
        private static bool PlantsOnBackWalls(Navigator pip)
        {
            ChoreTable table = pip.TryGetComponent(out ChoreConsumer consumer) ? consumer.choreTable : null;
            return table != null && table.GetEntry<SeedPlantingStates.Def>().stateMachineDef is SeedPlantingStates.Def def && def.canPlantBackWall;
        }

        private static Reason Classify(int cell, PlantableSeed seed, bool hanging, Navigator pip, bool backWall)
        {
            Reason reason = ClassifyGround(cell, seed, hanging);
            if (backWall && reason != Reason.CanPlant)
            {
                Reason wall = ClassifyBackWall(cell, seed);
                if (wall == Reason.CanPlant || reason == Reason.None)
                {
                    reason = wall;
                }
            }
            if (reason == Reason.CanPlant && pip != null && pip.PathGrid != null && pip.PathGrid.GetCost(cell) == -1)
            {
                return Reason.Unreachable;
            }
            return reason;
        }

        /// <summary>PlantableCellQuery.CheckValidPlotCell: on the ground below (or the ceiling above).</summary>
        private static Reason ClassifyGround(int cell, PlantableSeed seed, bool hanging)
        {
            int ground = hanging ? Grid.CellAbove(cell) : Grid.CellBelow(cell);
            if (Grid.Solid[cell] || !Grid.IsValidCell(ground) || !Grid.Solid[ground])
            {
                return Reason.None;
            }
            if (Grid.Objects[cell, (int)ObjectLayer.Plants] != null || Grid.Objects[cell, (int)ObjectLayer.Building] != null)
            {
                return Reason.Occupied;
            }

            GameObject groundBuilding = Grid.Objects[ground, (int)ObjectLayer.Building];
            if (groundBuilding != null)
            {
                // A built tile: only a farm plot facing the right way will do, and then the ground rules do not apply.
                PlantablePlot plot = groundBuilding.GetComponent<PlantablePlot>();
                if (plot == null)
                {
                    return Reason.BuiltTile;
                }
                if (plot.Occupant != null)
                {
                    return Reason.Occupied;
                }
                SingleEntityReceptacle.ReceptacleDirection wanted = seed != null
                    ? seed.Direction
                    : SingleEntityReceptacle.ReceptacleDirection.Top;
                if (plot.Direction != wanted || (seed != null && !plot.IsValidEntity(seed.gameObject)))
                {
                    return Reason.Unsuitable;
                }
            }
            else if (seed != null && seed.requireBackWallPlantable)
            {
                // A back-wall seed's own test looks at the plant's cell, not at the ground (PlantableSeed.TestSuitableGround).
                if (!seed.TestSuitableGround(cell))
                {
                    return Reason.Unsuitable;
                }
                if (CountNearbyPlants(ground) > MaxNearbyPlants)
                {
                    return Reason.Crowded;
                }
            }
            else
            {
                if (Grid.Foundation[ground])
                {
                    return Reason.BuiltTile;
                }
                Element element = Grid.Element[ground];
                if (element.hardness >= MaxPlantableHardness)
                {
                    return Reason.TooHard;
                }
                if (seed != null)
                {
                    if (seed.replantGroundTag.IsValid && !element.HasTag(seed.replantGroundTag))
                    {
                        return Reason.WrongGround;
                    }
                    if (!seed.TestSuitableGround(cell))
                    {
                        return Reason.Unsuitable;
                    }
                }
                else if (Grid.IsNavigatableLiquid(cell))
                {
                    // Without a seed to ask: most plants drown.
                    return Reason.Unsuitable;
                }
                if (CountNearbyPlants(ground) > MaxNearbyPlants)
                {
                    return Reason.Crowded;
                }
            }
            return Reason.CanPlant;
        }

        /// <summary>PlantableCellQuery.CheckValidBackWallPlotCell: in front of a back wall or in a back-wall plot.</summary>
        private static Reason ClassifyBackWall(int cell, PlantableSeed seed)
        {
            if (Grid.Solid[cell])
            {
                return Reason.None;
            }
            GameObject plotBuilding = Grid.Objects[cell, (int)ObjectLayer.Backwall];
            bool natural = plotBuilding == null && BackwallManager.HasBackwall(cell);
            if (plotBuilding == null && !natural)
            {
                return Reason.None;
            }
            if (Grid.Objects[cell, (int)ObjectLayer.Plants] != null)
            {
                return Reason.Occupied;
            }
            if (plotBuilding != null)
            {
                // A back-wall building: only a free farm plot that takes the seed will do.
                PlantablePlot plot = plotBuilding.GetComponent<PlantablePlot>();
                if (plot == null)
                {
                    return Reason.BuiltTile;
                }
                if (plot.Occupant != null)
                {
                    return Reason.Occupied;
                }
                return seed != null && !plot.IsValidEntity(seed.gameObject) ? Reason.Unsuitable : Reason.CanPlant;
            }
            if (Grid.Foundation[cell])
            {
                return Reason.BuiltTile;
            }
            if (seed != null ? !seed.TestSuitableGround(cell) : !Grid.IsLiquid(cell))
            {
                return Reason.Unsuitable;
            }
            return CountNearbyPlants(cell) > MaxNearbyPlants ? Reason.Crowded : Reason.CanPlant;
        }

        /// <summary>The game's density test: plants (tree branches excepted) in the 12 x 12 cells around a cell.</summary>
        private static int CountNearbyPlants(int centre)
        {
            Grid.CellToXY(centre, out int x, out int y);
            ListPool<ScenePartitionerEntry, PipPlantOverlay>.PooledList entries = ListPool<ScenePartitionerEntry, PipPlantOverlay>.Allocate();
            GameScenePartitioner.Instance.GatherEntries(x - PlantCountRadius, y - PlantCountRadius,
                PlantCountRadius * 2, PlantCountRadius * 2, GameScenePartitioner.Instance.plants, entries);
            int count = 0;
            foreach (ScenePartitionerEntry entry in entries)
            {
                KPrefabID plant = entry.obj as KPrefabID;
                if (plant != null && plant.GetComponent<TreeBud>() == null)
                {
                    count++;
                }
            }
            entries.Recycle();
            return count;
        }
    }
}
