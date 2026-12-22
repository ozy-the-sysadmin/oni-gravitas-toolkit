using System;
using System.Collections.Generic;
using HarmonyLib;
using GravitasToolkit.Core;
using GravitasToolkit.Features.BuildingReworks;
using UnityEngine;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// Shows the cells a building acts on, when it is selected or being placed, for buildings where
    /// the base game shows nothing: everything that draws gas or liquid from its surroundings (pumps,
    /// Deodorizer, Carbon Skimmer, Algae Terrarium, plants and critters that breathe an element...),
    /// the Liquid Tepidizer, and the Ice-E / Hydrofan cooling area.
    ///
    /// The game already has a range display: a RangeVisualizer component on the selected object, or on
    /// the build tool's preview object, is drawn every frame by a camera effect
    /// (RangeVisualizerEffect), with no per-cell objects. The feature gives the selected or previewed
    /// object such a component for as long as it is selected, and removes it afterwards. With
    /// TestLineOfSight off, the component's BlockingCb is asked per cell whether to hide that cell,
    /// which lets any shape be drawn inside the bounding box.
    ///
    /// The area an element consumer draws from is decided inside the native simulation from a
    /// "radius"; it is shown here as the cells within that distance of the sample cell, which is an
    /// approximation.
    /// </summary>
    [FeatureInfo(FeatureCategory.Information, "sprite:ic_range|sprite:space_scanner_range", IdeaBy = "Peter Han", IdeaMod = "Show Building Ranges")]
    internal sealed class BuildingRanges : Feature
    {
        /// <summary>RangeVisualizer's occlusion texture is 64 cells wide; the box must fit in it.</summary>
        private const int MaxHalfSize = 31;

        private static BuildingRanges instance;

        /// <summary>The cells to light for one object, relative to the cell the object stands in.</summary>
        private sealed class Shape
        {
            public Transform target;
            public readonly HashSet<int> offsets = new HashSet<int>();
            public int halfSize;

            // Liquid Tepidizer: it heats its own cells, but whether it runs is decided by the liquid in the
            // non-solid cells connected to it within a box (SpaceHeater.MonitorHeating: enough liquid, not
            // too hot). Those cells are shown; they depend on the surroundings, so they are recomputed when looked at.
            public int floodRadius;
            public readonly List<int> floodCells = new List<int>();
            public readonly HashSet<int> floodSet = new HashSet<int>();

            private int frame = -1;
            private int originX;
            private int originY;

            public static int Key(int dx, int dy)
            {
                return (dx + 64) * 256 + (dy + 64);
            }

            public void Add(int dx, int dy)
            {
                offsets.Add(Key(dx, dy));
                halfSize = Mathf.Max(halfSize, Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)));
            }

            /// <summary>RangeVisualizer.BlockingCb: true hides the cell. Called for every cell of the box, every frame.</summary>
            public bool Hides(int cell)
            {
                if (target == null)
                {
                    return true;
                }
                int now = Time.frameCount;
                if (now != frame)
                {
                    frame = now;
                    int origin = Grid.PosToCell(target.GetPosition());
                    Grid.CellToXY(origin, out originX, out originY);
                    if (floodRadius > 0)
                    {
                        floodCells.Clear();
                        floodSet.Clear();
                        if (Grid.IsValidCell(origin))
                        {
                            GameUtil.GetNonSolidCells(origin, floodRadius, floodCells);
                            floodSet.UnionWith(floodCells);
                        }
                    }
                }
                if (Grid.Solid[cell])
                {
                    return true;
                }
                if (floodRadius > 0 && floodSet.Contains(cell))
                {
                    return false;
                }
                Grid.CellToXY(cell, out int x, out int y);
                return !offsets.Contains(Key(x - originX, y - originY));
            }
        }

        // The visualizers this feature added, so that only those are ever removed.
        private RangeVisualizer selectedVisualizer;
        private RangeVisualizer previewVisualizer;
        private readonly List<ElementConsumer> consumers = new List<ElementConsumer>();

        public BuildingRanges()
        {
            instance = this;
        }

        public override string Id => "BuildingRanges";

        public override string[] ConflictingMods => new[] { "PeterHan.ShowRange" };

        public override bool IsWanted(Options options) => options.BuildingRanges;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(SelectTool), nameof(SelectTool.Select)),
                nameof(Select_Postfix), "SelectTool.Select");
            Postfix(AccessTools.Method(typeof(BuildTool), nameof(BuildTool.OnActivateTool)),
                nameof(BuildTool_OnActivateTool_Postfix), "BuildTool.OnActivateTool");
        }

        protected override void OnActiveChanged()
        {
            if (Active)
            {
                OnOptionsChanged();
            }
            else
            {
                Remove(ref selectedVisualizer);
                Remove(ref previewVisualizer);
            }
        }

        public override void OnOptionsChanged()
        {
            if (SelectTool.Instance != null)
            {
                ShowForSelection(SelectTool.Instance);
            }
        }

        private static void Select_Postfix(SelectTool __instance)
        {
            try
            {
                instance.ShowForSelection(__instance);
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingRanges.Select", e);
            }
        }

        private static void BuildTool_OnActivateTool_Postfix(BuildTool __instance)
        {
            try
            {
                Remove(ref instance.previewVisualizer);
                BuildingDef def = __instance.def;
                GameObject preview = __instance.visualizer;
                if (instance.Active && def != null && preview != null && def.BuildingComplete != null)
                {
                    // The preview object carries none of the working components; read them from the finished building's prefab.
                    instance.previewVisualizer = instance.Attach(preview, def.BuildingComplete);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("BuildingRanges.BuildTool", e);
            }
        }

        private void ShowForSelection(SelectTool tool)
        {
            KSelectable selected = Active && Options.Instance.BuildingRangesSelected ? tool.selected : null;
            if (selectedVisualizer != null && selected != null && selectedVisualizer.gameObject == selected.gameObject)
            {
                return;
            }
            Remove(ref selectedVisualizer);
            if (selected != null)
            {
                selectedVisualizer = Attach(selected.gameObject, selected.gameObject);
            }
        }

        private static void Remove(ref RangeVisualizer visualizer)
        {
            if (visualizer != null)
            {
                UnityEngine.Object.Destroy(visualizer);
            }
            visualizer = null;
        }

        /// <summary>
        /// Adds a range display to <paramref name="target"/> describing the area that <paramref name="source"/>'s
        /// components act on. Returns null when there is nothing to show or the game already shows a range.
        /// </summary>
        private RangeVisualizer Attach(GameObject target, GameObject source)
        {
            if (target.GetComponent<RangeVisualizer>() != null)
            {
                return null;
            }
            Shape shape = new Shape { target = target.transform };

            consumers.Clear();
            source.GetComponents(consumers);
            foreach (ElementConsumer consumer in consumers)
            {
                int radius = consumer.consumptionRadius;
                int centerX = Mathf.RoundToInt(consumer.sampleCellOffset.x);
                int centerY = Mathf.RoundToInt(consumer.sampleCellOffset.y);
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (dx * dx + dy * dy <= radius * radius)
                        {
                            shape.Add(centerX + dx, centerY + dy);
                        }
                    }
                }
            }
            consumers.Clear();

            // Cooling fans: the game loops from min (inclusive) to max (exclusive).
            IceCooledFan iceFan = source.GetComponent<IceCooledFan>();
            if (iceFan != null)
            {
                AddBox(shape, iceFan.minCoolingRange, iceFan.maxCoolingRange);
            }
            LiquidCooledFan liquidFan = source.GetComponent<LiquidCooledFan>();
            if (liquidFan != null)
            {
                AddBox(shape, liquidFan.minCoolingRange, liquidFan.maxCoolingRange);
            }
            else if (HydrofanRework.IsOn && source.GetComponent<HydrofanRework.Radiator>() != null)
            {
                AddBox(shape, HydrofanRework.RangeMin, HydrofanRework.RangeMax + Vector2I.one);
            }

            // A heater without the game's own display (the Liquid Tepidizer): the cells it monitors.
            SpaceHeater heater = source.GetComponent<SpaceHeater>();
            if (heater != null && heater.radius > 0)
            {
                shape.floodRadius = heater.radius;
                shape.halfSize = Mathf.Max(shape.halfSize, heater.radius);
            }

            if (shape.offsets.Count == 0 && shape.floodRadius == 0)
            {
                return null;
            }
            // A square centred on the object: the display rotates the box with the building, and a
            // centred square is the same under every rotation, so the shape above needs no rotating.
            int half = Mathf.Min(shape.halfSize, MaxHalfSize);
            RangeVisualizer visualizer = target.AddComponent<RangeVisualizer>();
            visualizer.OriginOffset = Vector2I.zero;
            visualizer.RangeMin = new Vector2I(-half, -half);
            visualizer.RangeMax = new Vector2I(half, half);
            visualizer.TestLineOfSight = false;
            visualizer.BlockingCb = shape.Hides;
            return visualizer;
        }

        private static void AddBox(Shape shape, Vector2I min, Vector2I max)
        {
            for (int dx = min.x; dx < max.x; dx++)
            {
                for (int dy = min.y; dy < max.y; dy++)
                {
                    shape.Add(dx, dy);
                }
            }
        }
    }
}
