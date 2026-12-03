using System;
using HarmonyLib;
using GravitasToolkit.Core;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// A door set to Open is no longer a floor, ceiling or wall for critters: a critter standing on it falls through,
    /// critters no longer walk onto it, and wall-climbers (Dreckos, Pips) no longer cling to it.
    ///
    /// The top row of every door is a fake floor (Grid.FakeFloor), and GameNavGrids.FloorValidator treats a fake
    /// floor below a cell as ground whatever the door's state; CeilingValidator does the same for any door above.
    /// Postfixes on the UpdateCell of FloorValidator (critter grids only: its isDupe is false) and CeilingValidator
    /// clear the nav type when the anchor cell is a door open to critters. Such a cell has Grid.HasDoor, has no
    /// Grid.CritterImpassable (Door.SetPassableState clears it only for the Open control state) and is not
    /// Grid.Solid (a pressure door is solid until its opening animation ends, and the rocket interior door, which
    /// has no control state, always is). WallValidator needs nothing: it already takes only a solid or
    /// critter-impassable cell as a wall. Only grid flags are read: the game runs these validators on worker threads
    /// when it builds the nav grids.
    ///
    /// Door.SetPassableState and the sim's solid change dirty the door cells, and a dirty cell re-validates its
    /// neighbours, so the cells above, below and beside a door follow its state. A critter left on a cell that is
    /// no longer valid falls: CreatureFallMonitor checks the nav table under the critter and, for walkers, whether
    /// the cell under its feet is solid. A falling critter lands on a fake floor only where its nav table allows,
    /// so it drops into the open door. Duplicants (MinionNavGrid, FloorValidator with isDupe) and the robots that
    /// use their own grids are left as they are; Sweepys use the critters' baby walker grid and fall too.
    /// Toggling the option marks every door cell dirty, so critters re-evaluate at once.
    /// </summary>
    [FeatureInfo(FeatureCategory.Buildings, "building:Door|building:PressureDoor",
        Summary = "Critters fall through doors that are set to Open, and no longer walk or climb on them.",
        IdeaBy = "Sgt_Imalas", IdeaMod = "Critters fall through open doors")]
    internal sealed class CrittersFallThroughOpenDoors : Feature
    {
        private static CrittersFallThroughOpenDoors instance;

        public CrittersFallThroughOpenDoors()
        {
            instance = this;
        }

        public override string Id => "CrittersFallThroughOpenDoors";

        public override string[] ConflictingMods => new[] { "3816086407.Steam" };

        public override bool IsWanted(Options options) => options.CrittersFallThroughOpenDoors;

        protected override void InstallPatches()
        {
            Postfix(AccessTools.Method(typeof(GameNavGrids.FloorValidator), nameof(GameNavGrids.FloorValidator.UpdateCell)),
                nameof(FloorValidator_UpdateCell_Postfix), "GameNavGrids.FloorValidator.UpdateCell");
            Postfix(AccessTools.Method(typeof(GameNavGrids.CeilingValidator), nameof(GameNavGrids.CeilingValidator.UpdateCell)),
                nameof(CeilingValidator_UpdateCell_Postfix), "GameNavGrids.CeilingValidator.UpdateCell");
        }

        protected override void OnActiveChanged()
        {
            if (Pathfinding.Instance == null || Grid.BuildMasks == null)
            {
                return;
            }
            for (int cell = 0; cell < Grid.CellCount; cell++)
            {
                if (Grid.HasDoor[cell])
                {
                    Pathfinding.Instance.AddDirtyNavGridCell(cell);
                }
            }
        }

        /// <summary>A door cell critters may pass through and that is open in the sim.</summary>
        private static bool IsOpenDoor(int cell) =>
            Grid.IsValidCell(cell) && Grid.HasDoor[cell] && !Grid.CritterImpassable[cell] && !Grid.Solid[cell];

        private static void FloorValidator_UpdateCell_Postfix(int cell, NavTable nav_table, bool ___isDupe)
        {
            try
            {
                if (instance.Active && !___isDupe && nav_table.IsValid(cell, NavType.Floor) && IsOpenDoor(Grid.CellBelow(cell)))
                {
                    nav_table.SetValid(cell, NavType.Floor, false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("CrittersFallThroughOpenDoors.Floor", e);
            }
        }

        private static void CeilingValidator_UpdateCell_Postfix(int cell, NavTable nav_table)
        {
            try
            {
                if (instance.Active && nav_table.IsValid(cell, NavType.Ceiling) && IsOpenDoor(Grid.CellAbove(cell)))
                {
                    nav_table.SetValid(cell, NavType.Ceiling, false);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("CrittersFallThroughOpenDoors.Ceiling", e);
            }
        }
    }
}
