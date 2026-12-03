// CrittersFallThroughOpenDoors: carves a sealed lab 60 cells left of a Duplicant, with
//   - a 1-wide shaft whose floor is a Pneumatic Door (lab 3,1-3,2) and a Pokeshell standing on it (3,3);
//   - a room whose floor is bridged by a Mechanical Airlock (16,3-16,4) and a Pneumatic Door in its ceiling (20,10-20,11).
// Then, with the option off, opens every door (Open control state) and checks the base game: the Pokeshell stays on
// its door, the cell over the airlock is a critter floor, the cell under the ceiling door a Drecko ceiling. Turns the
// option on (live): the Pokeshell falls into its door, a second Pokeshell cannot reach the cell over the open airlock,
// the Drecko ceiling is gone, Duplicants still walk over the airlock. A locked airlock is a floor again; with the option
// off again, the open airlock is a floor again. The option is put back as it was.
// arg: none
using System.Collections;
using System.Text;
using UnityEngine;

namespace OniTests
{
    public static class CrittersFallThroughOpenDoorsTest
    {
        private const string Opt = "CrittersFallThroughOpenDoors";

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            var r = new Report("CrittersFallThroughOpenDoors", o);
            bool wasOn = GravitasToolkit.Core.Options.Instance.CrittersFallThroughOpenDoors;
            bool wasInstant = DebugHandler.InstantBuildMode;
            try
            {
                IEnumerator e = Body(r, o);
                while (e.MoveNext()) yield return e.Current;
            }
            finally
            {
                DebugHandler.InstantBuildMode = wasInstant;
                TestLab.SetOpt(Opt + "=" + wasOn, o);
            }
            r.Summary();
        }

        private static IEnumerator Body(Report r, StringBuilder o)
        {
            if (!r.Require(Kit.Dupes().Count > 0, "a Duplicant to place the lab by")) yield break;
            Grid.CellToXY(Grid.PosToCell(Kit.Dupes()[0]), out int dx, out int dy);
            int x0 = dx - 60, y0 = dy - 2;
            if (!r.Require(x0 >= 10 && y0 >= 10, "lab origin inside the world", x0 + "," + y0)) yield break;
            System.Func<int, int, int> at = (x, y) => Grid.XYToCell(x0 + x, y0 + y);

            TestLab.SetOpt(Opt + "=False", o);
            int[] deleted = new int[1];
            IEnumerator carve = TestLab.Carve(x0, y0, 26, 13, new[]
            {
                new[] { 3, 1, 3, 7 },      // shaft
                new[] { 8, 5, 24, 9 },     // room
                new[] { 16, 3, 16, 4 },    // airlock pit in the room's floor
                new[] { 20, 10, 20, 11 },  // ceiling door
            }, deleted);
            while (carve.MoveNext()) yield return carve.Current;

            Door shaftDoor = Build("Door", at(3, 1), o, r);
            Door bridgeDoor = Build("PressureDoor", at(16, 3), o, r);
            Door ceilingDoor = Build("Door", at(20, 10), o, r);
            if (shaftDoor == null || bridgeDoor == null || ceilingDoor == null) yield break;
            yield return TestLab.RunFor(2f);

            GameObject crab = TestLab.Spawn("Crab", at(3, 3), Grid.SceneLayer.Creatures);
            yield return TestLab.RunFor(3f);
            NavGrid walker = crab.GetComponent<Navigator>().NavGrid;
            NavGrid drecko = Pathfinding.Instance.GetNavGrid("DreckoNavGrid");
            NavGrid minion = Pathfinding.Instance.GetNavGrid("MinionNavGrid");
            r.Info("crab grid " + walker.id + " at " + TestLab.XY(Grid.PosToCell(crab), x0, y0));
            r.Check(Grid.PosToCell(crab) == at(3, 3), "closed door: the Pokeshell stands on it", TestLab.XY(Grid.PosToCell(crab), x0, y0));
            r.Check(walker.NavTable.IsValid(at(16, 5), NavType.Floor), "closed airlock: critter floor over it");
            r.Check(drecko.NavTable.IsValid(at(20, 9), NavType.Ceiling), "closed door: Drecko ceiling under it");

            // Off: open every door, the base game keeps them as ground.
            DebugHandler.InstantBuildMode = true;
            foreach (Door d in new[] { shaftDoor, bridgeDoor, ceilingDoor }) d.QueueStateChange(Door.ControlState.Opened);
            yield return TestLab.RunFor(4f);
            r.Check(shaftDoor.CurrentState == Door.ControlState.Opened && shaftDoor.IsOpen(), "shaft door open");
            r.Check(bridgeDoor.IsOpen() && !Grid.Solid[at(16, 4)], "airlock open in the sim");
            r.Check(Grid.PosToCell(crab) == at(3, 3), "off: the Pokeshell stays on the open door", TestLab.XY(Grid.PosToCell(crab), x0, y0));
            r.Check(walker.NavTable.IsValid(at(16, 5), NavType.Floor), "off: critter floor over the open airlock");
            r.Check(drecko.NavTable.IsValid(at(20, 9), NavType.Ceiling), "off: Drecko ceiling under the open door");

            // On, live: the Pokeshell falls into the door, the open doors are no ground for critters.
            TestLab.SetOpt(Opt + "=True", o);
            r.Check(Kit.Feature(Opt).Active, "feature active");
            bool[] fell = new bool[1];
            yield return TestLab.RunUntil(() => crab != null && Grid.PosToCell(crab) == at(3, 1), 15f, fell);
            r.Check(fell[0], "on: the Pokeshell falls through the open door to the shaft floor", crab == null ? "gone" : TestLab.XY(Grid.PosToCell(crab), x0, y0));
            r.Check(!walker.NavTable.IsValid(at(16, 5), NavType.Floor), "on: no critter floor over the open airlock");
            r.Check(minion.NavTable.IsValid(at(16, 5), NavType.Floor), "on: Duplicants still walk over the open airlock");
            r.Check(!drecko.NavTable.IsValid(at(20, 9), NavType.Ceiling), "on: no Drecko ceiling under the open door");

            GameObject crab2 = TestLab.Spawn("Crab", at(10, 5), Grid.SceneLayer.Creatures);
            yield return TestLab.RunFor(3f);
            Navigator nav2 = crab2.GetComponent<Navigator>();
            r.Check(nav2.CanReach(at(12, 5)), "second Pokeshell reaches its own floor");
            r.Check(!nav2.CanReach(at(16, 5)), "on: the cell over the open airlock is not reachable for a critter");

            // A locked door is ground again.
            bridgeDoor.QueueStateChange(Door.ControlState.Locked);
            yield return TestLab.RunFor(4f);
            r.Check(bridgeDoor.CurrentState == Door.ControlState.Locked, "airlock locked");
            r.Check(walker.NavTable.IsValid(at(16, 5), NavType.Floor), "on, locked: critter floor over the airlock");

            // Off again, live: the open airlock is ground again.
            bridgeDoor.QueueStateChange(Door.ControlState.Opened);
            yield return TestLab.RunFor(4f);
            r.Check(!walker.NavTable.IsValid(at(16, 5), NavType.Floor), "on, reopened: no critter floor over the airlock");
            TestLab.SetOpt(Opt + "=False", o);
            yield return TestLab.RunFor(1f);
            r.Check(walker.NavTable.IsValid(at(16, 5), NavType.Floor), "off again: critter floor over the open airlock");
            r.Check(drecko.NavTable.IsValid(at(20, 9), NavType.Ceiling), "off again: Drecko ceiling under the open door");
        }

        private static Door Build(string id, int cell, StringBuilder o, Report r)
        {
            GameObject go = TestLab.Build(id, cell, o, id);
            Door door = go == null ? null : go.GetComponent<Door>();
            r.Require(door != null, id + " built");
            return door;
        }
    }
}
