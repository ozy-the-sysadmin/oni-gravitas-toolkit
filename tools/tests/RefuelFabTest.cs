// RefuelWhenDisabled on fabricators and generators. args (cell = building origin cell):
//  "state:<cell>"            flags, queue, storage, fetches, chore, order
//  "queue:<cell>:<idx>:<n>"  set recipe idx queue count to n (idx -1 lists recipes)
//  "logic:<cell>:<0|1>"      set the automation flag (what a wire's signal sets)
//  "enable:<cell>:<0|1>"     the building's Disable/Enable button
//  "run:<cell>:<seconds>"    run at speed 3 for that many real seconds, priority 9 on the building, report every 10 s
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class RefuelFabTest
    {
        public static string State(GameObject go)
        {
            var op = go.GetComponent<Operational>();
            var sb = new StringBuilder();
            sb.Append("op=" + op.IsOperational + " func=" + op.IsFunctional + " flags[" + string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name).ToArray()) + "=false]");
            var fab = go.GetComponent<ComplexFabricator>();
            if (fab != null)
            {
                var recipes = fab.GetRecipes();
                sb.Append(" queue[" + string.Join(",", recipes.Select((rc, i) => fab.GetRecipeQueueCount(rc) != 0 ? i + "x" + fab.GetRecipeQueueCount(rc) : null).Where(s => s != null).ToArray()) + "]");
                sb.Append(" fetches=" + fab.fetchListList.Count + " openOrders=[" + string.Join(",", fab.openOrderCounts.Select(c => c.ToString()).ToArray()) + "]");
                sb.Append(" chore=" + (fab.chore != null) + " working=" + (fab.CurrentWorkingOrder != null ? fab.CurrentWorkingOrder.id : "-") + " progress=" + fab.OrderProgress.ToString("F2"));
                sb.Append(" in=[" + string.Join(", ", fab.inStorage.items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("F1")).ToArray()) + "]");
                sb.Append(" build=[" + string.Join(", ", fab.buildStorage.items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("F1")).ToArray()) + "]");
                sb.Append(" out=[" + string.Join(", ", fab.outStorage.items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("F1")).ToArray()) + "]");
            }
            var md = go.GetComponent<ManualDeliveryKG>();
            if (md != null) sb.Append(" md: paused=" + md.IsPaused + " fetch=" + (md.fetchList != null) + " req=" + md.operationalRequirement);
            var st = go.GetComponent<Storage>();
            if (fab == null && st != null) sb.Append(" storage=[" + string.Join(", ", st.items.Select(i => i.PrefabID() + " " + i.GetComponent<PrimaryElement>().Mass.ToString("F1")).ToArray()) + "]");
            var dropped = Object.FindObjectsByType<Pickupable>(FindObjectsSortMode.None).Count(p => p.storage == null && Grid.PosToCell(p) == Grid.PosToCell(go));
            sb.Append(" loose_at_cell=" + dropped);
            sb.Append(" status=[" + string.Join("; ", Kit.StatusItems(go).ToArray()) + "]");
            return sb.ToString();
        }

        public static IEnumerator Run(string arg, StringBuilder output)
        {
            var r = new Report("RefuelFab " + arg, output);
            string[] a = arg.Split(':');
            GameObject go = Grid.Objects[int.Parse(a[1]), (int)ObjectLayer.Building];
            var op = go != null ? go.GetComponent<Operational>() : null;
            var fab = go != null ? go.GetComponent<ComplexFabricator>() : null;
            switch (a[0])
            {
                case "queue":
                    int idx = int.Parse(a[2]);
                    if (idx < 0)
                    {
                        var rs = fab.GetRecipes();
                        for (int i = 0; i < rs.Length; i++) r.Info(i + " " + rs[i].id);
                    }
                    else fab.SetRecipeQueueCount(fab.GetRecipes()[idx], int.Parse(a[3]));
                    break;
                case "spawn":
                    {
                        // spawn:<cell>:<prefab>:<kg> drops an item two cells left of the building
                        var item = GameUtil.KInstantiate(Assets.GetPrefab(a[2]), Grid.CellToPosCBC(Grid.OffsetCell(Grid.PosToCell(go), -2, 0), Grid.SceneLayer.Ore), Grid.SceneLayer.Ore);
                        item.GetComponent<PrimaryElement>().Mass = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture);
                        item.SetActive(true);
                        break;
                    }
                case "build":
                    {
                        // build:<nearCell>:<defId> spawns a finished building near the cell
                        int c = Kit.FindPlaceableCell(a[2], int.Parse(a[1]), 25);
                        var b = Kit.SpawnBuilding(a[2], c, out string fail);
                        r.Check(b != null, "built " + a[2] + " at " + c, fail);
                        if (b != null) go = b;
                        yield return Kit.Frames(5);
                        break;
                    }
                case "logic":
                    op.SetFlag(LogicOperationalController.LogicOperationalFlag, a[2] == "1");
                    break;
                case "enable":
                    go.GetComponent<BuildingEnabledButton>().IsEnabled = a[2] == "1";
                    break;
                case "run":
                    go.GetComponent<Prioritizable>().SetMasterPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, 9));
                    Kit.Unpause();
                    SpeedControlScreen.Instance.SetSpeed(2);
                    float end = Time.realtimeSinceStartup + float.Parse(a[2]);
                    while (Time.realtimeSinceStartup < end)
                    {
                        yield return Kit.RealSeconds(10f);
                        r.Info("t " + State(go));
                    }
                    Kit.Pause();
                    break;
            }
            yield return Kit.Frames(3);
            r.Info(State(go));
            r.Summary();
        }
    }
}

