// WasteNot (batch 4). arg: ';'-separated steps. Cells as x,y.
//   foods:<id,id,...>                          quality and rot data of food prefabs
//   build:<x>,<y>:<Def>                        finished building (default materials)
//   put:<x>,<y>:<FoodId>:<units>:<fresh%>      spawns a food stack with that freshness and stores it in the building at x,y
//   drop:<x>,<y>:<FoodId>:<units>:<fresh%>     the same, left loose on the floor at x,y
//   contents:<x>,<y>                           items in the building's storage: id, units, freshness
//   loose:<x>,<y>                              loose pickupables on the cell
//   hungry:<name>:<kcal>                       sets the Duplicant's calories
//   edible:<name>                              what the Duplicant's food sensor would take now (forces a sensor update)
//   eat:<name>:<seconds>                       runs at speed 3 until the Duplicant starts eating (or time), logs what is eaten
//   forbid:<name>:<FoodId>:<on|off>            the Consumables permission
//   slider:<x>,<y>[:<percent>]                 reads (or sets) the building's Minimum Freshness
//   run:<seconds>
//   fetchable:<x>,<y>:<x2>,<y2>                for each loose item on cell x2,y2: would a delivery errand to the building at x,y take it
using System;
using System.Collections;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;

namespace ToolkitTests
{
    public static class WasteNotTest
    {
        public static IEnumerator Run(string arg, StringBuilder o)
        {
            foreach (string raw in arg.Split(';'))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                o.Append("> ").Append(step).Append('\n');
                string[] p = step.Split(':');
                switch (p[0])
                {
                    case "foods":
                        foreach (string id in p[1].Split(','))
                        {
                            GameObject pf = Assets.GetPrefab(new Tag(id));
                            if (pf == null) { o.Append("  ").Append(id).Append(" missing\n"); continue; }
                            var ed = pf.GetComponent<Edible>();
                            var rd = pf.GetDef<Rottable.Def>();
                            o.Append("  ").Append(id).Append(" q=").Append(ed != null ? ed.GetQuality().ToString() : "-")
                                .Append(" rots=").Append(rd != null).Append(rd != null ? " spoil=" + rd.spoilTime : "").Append('\n');
                        }
                        break;
                    case "build":
                    {
                        BuildingDef def = Assets.GetBuildingDef(p[2]);
                        GameObject go = def.Build(Cell(p[1]), Orientation.Neutral, null, def.DefaultElements().ToArray(), 293.15f, playsound: false, timeBuilt: GameClock.Instance.GetTime());
                        o.Append("  ").Append(go == null ? "failed" : Kit.Describe(go)).Append('\n');
                        yield return Kit.Frames(5);
                        break;
                    }
                    case "put":
                    case "drop":
                    {
                        int cell = Cell(p[1]);
                        GameObject food = Util.KInstantiate(Assets.GetPrefab(new Tag(p[2])), Grid.CellToPosCBC(cell, Grid.SceneLayer.Ore));
                        food.SetActive(true);
                        food.GetComponent<PrimaryElement>().Units = float.Parse(p[3]);
                        yield return Kit.Frames(2);
                        var rot = food.GetSMI<Rottable.Instance>();
                        if (rot != null) rot.RotValue = rot.def.spoilTime * float.Parse(p[4]) / 100f;
                        if (p[0] == "put")
                        {
                            Storage st = Building(cell).GetComponent<Storage>();
                            st.Store(food, true);
                        }
                        yield return Kit.Frames(2);
                        o.Append("  ").Append(Item(food)).Append('\n');
                        break;
                    }
                    case "contents":
                        foreach (GameObject it in Building(Cell(p[1])).GetComponent<Storage>().items)
                            o.Append("  ").Append(Item(it)).Append('\n');
                        break;
                    case "loose":
                    {
                        GameObject g = Grid.Objects[Cell(p[1]), (int)ObjectLayer.Pickupables];
                        var item = g == null ? null : g.GetComponent<Pickupable>().objectLayerListItem;
                        while (item != null) { o.Append("  ").Append(Item(item.gameObject)).Append('\n'); item = item.nextItem; }
                        break;
                    }
                    case "hungry":
                    {
                        var m = Dupe(p[1]);
                        Db.Get().Amounts.Calories.Lookup(m).value = float.Parse(p[2]) * 1000f;
                        o.Append("  ").Append(m.name).Append(" kcal=").Append(Db.Get().Amounts.Calories.Lookup(m).value / 1000f).Append('\n');
                        break;
                    }
                    case "edible":
                    {
                        var m = Dupe(p[1]);
                        var sensor = m.GetComponent<Sensors>().GetSensor<ClosestEdibleSensor>();
                        sensor.Update();
                        var e = sensor.GetEdible();
                        o.Append("  sensor picks ").Append(e == null ? "nothing" : Item(e.gameObject)).Append('\n');
                        break;
                    }
                    case "eat":
                    {
                        var m = Dupe(p[1]);
                        var consumer = m.GetComponent<ChoreConsumer>();
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        float t0 = GameClock.Instance.GetTime();
                        float deadline = Time.realtimeSinceStartup + 200f;
                        EatChore eat = null;
                        while (GameClock.Instance.GetTime() - t0 < float.Parse(p[2]) && Time.realtimeSinceStartup < deadline)
                        {
                            var c = consumer.choreDriver.GetCurrentChore();
                            if (c is EatChore ec) { eat = ec; break; }
                            yield return null;
                        }
                        if (eat == null) { Kit.Pause(); o.Append("  no eat chore started\n"); break; }
                        var target = eat.smi.sm.ediblesource.Get(eat.smi);
                        o.Append("  eat chore at t=").Append((GameClock.Instance.GetTime() - t0).ToString("F1")).Append(" target ").Append(target == null ? "null" : Item(target)).Append('\n');
                        // follow until the eat chore ends, logging the item actually held when eating
                        GameObject held = null;
                        while (consumer.choreDriver.GetCurrentChore() == eat && Time.realtimeSinceStartup < deadline)
                        {
                            var chunk = eat.smi.sm.ediblechunk.Get(eat.smi);
                            if (chunk != null && held != chunk) { held = chunk; o.Append("  holding ").Append(Item(chunk)).Append('\n'); }
                            yield return null;
                        }
                        Kit.Pause();
                        break;
                    }
                    case "forbid":
                    {
                        var m = Dupe(p[1]);
                        var cc = m.GetComponent<ConsumableConsumer>();
                        cc.SetPermitted(p[2], p[3] != "on");
                        o.Append("  permitted ").Append(p[2]).Append('=').Append(cc.IsPermitted(p[2])).Append('\n');
                        break;
                    }
                    case "slider":
                    {
                        var go = Building(Cell(p[1]));
                        var f = go.GetComponent<GravitasToolkit.Features.FoodFreshnessFilter>();
                        if (f == null) { o.Append("  no filter component\n"); break; }
                        var ctl = (ISingleSliderControl)f;
                        if (p.Length > 2) ctl.SetSliderValue(float.Parse(p[2]), 0);
                        o.Append("  value=").Append(ctl.GetSliderValue(0)).Append(" min=").Append(ctl.GetSliderMin(0)).Append(" max=").Append(ctl.GetSliderMax(0))
                            .Append(" title=").Append(ctl.SliderTitleKey).Append(" tooltip=").Append(ctl.GetSliderTooltip(0).Replace("\n", " ")).Append('\n');
                        break;
                    }
                    case "kill":
                    {
                        // kill:<x>,<y> deletes the building and what it stores
                        var go = Building(Cell(p[1]));
                        var st = go.GetComponent<Storage>();
                        if (st != null) foreach (var it in st.items.ToList()) Util.KDestroyGameObject(it);
                        Util.KDestroyGameObject(go);
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "killprefab":
                    {
                        // killprefab:<Prefab>:<x>,<y> deletes the objects of that prefab whose cell is x,y, with what they store
                        int cell = Cell(p[2]);
                        foreach (var go in Kit.Find(p[1]).Where(g => Grid.PosToCell(g) == cell))
                        {
                            var st = go.GetComponent<Storage>();
                            if (st != null) foreach (var it in st.items.ToList()) Util.KDestroyGameObject(it);
                            Util.KDestroyGameObject(go);
                            o.Append("  deleted ").Append(go.name).Append('\n');
                        }
                        yield return Kit.Frames(3);
                        break;
                    }
                    case "copy":
                    {
                        // copy:<from x,y>:<to x,y> what the Copy Settings tool sends to the target
                        Building(Cell(p[2])).Trigger((int)GameHashes.CopySettings, Building(Cell(p[1])));
                        yield return Kit.Frames(2);
                        break;
                    }
                    case "killfood":
                        // killfood:<FoodId> deletes every item of that food
                        foreach (var go in Kit.Find(p[1])) Util.KDestroyGameObject(go);
                        yield return Kit.Frames(3);
                        break;
                    case "charge":
                    {
                        var b = Building(Cell(p[1])).GetComponent<Battery>();
                        b.joulesAvailable = b.capacity;
                        o.Append("  battery ").Append(b.joulesAvailable).Append(" J\n");
                        break;
                    }
                    case "wire":
                    {
                        // wire:<x>,<y>;... no: wire:<x1>,<y1>-<x2>,<y2> an L-shaped wire drag (x first, then y)
                        string[] ab = p[1].Split('-');
                        string[] a = ab[0].Split(','); string[] b2 = ab[1].Split(',');
                        int x1 = int.Parse(a[0]), y1 = int.Parse(a[1]), x2 = int.Parse(b2[0]), y2 = int.Parse(b2[1]);
                        var cells = new System.Collections.Generic.List<int>();
                        for (int x = x1; x != x2; x += Math.Sign(x2 - x1)) cells.Add(Grid.XYToCell(x, y1));
                        for (int y = y1; y != y2; y += Math.Sign(y2 - y1)) cells.Add(Grid.XYToCell(x2, y));
                        cells.Add(Grid.XYToCell(x2, y2));
                        CameraController.Instance.SetPosition(new Vector3(x1, y1, CameraController.Instance.transform.position.z));
                        yield return Kit.Frames(5);
                        yield return Kit.DragUtility("Wire", cells);
                        break;
                    }
                    case "run":
                        SpeedControlScreen.Instance.SetSpeed(2);
                        Kit.Unpause();
                        yield return Kit.GameSeconds(float.Parse(p[1]), 200f);
                        Kit.Pause();
                        break;
                    default:
                        o.Append("  unknown\n");
                        break;
                }
            }
            o.Append("RESULT PASS 1/1\n");
        }

        private static int Cell(string xy)
        {
            string[] a = xy.Split(',');
            return Grid.XYToCell(int.Parse(a[0]), int.Parse(a[1]));
        }

        private static GameObject Building(int cell) => Grid.Objects[cell, (int)ObjectLayer.Building] ?? Grid.Objects[Grid.CellRight(cell), (int)ObjectLayer.Building] ?? Grid.Objects[Grid.CellLeft(cell), (int)ObjectLayer.Building];

        private static MinionIdentity Dupe(string name) => Components.LiveMinionIdentities.Items.First(m => m.GetProperName() == name);

        private static string Item(GameObject it)
        {
            var pe = it.GetComponent<PrimaryElement>();
            var rot = it.GetSMI<Rottable.Instance>();
            return it.PrefabID().Name + "#" + it.GetInstanceID() + " units=" + pe.Units.ToString("F2") + " fresh=" + (rot == null ? "n/a" : (rot.RotConstitutionPercentage * 100f).ToString("F0") + "%");
        }
    }
}


