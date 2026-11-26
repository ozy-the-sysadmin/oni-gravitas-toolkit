// Batch 9: the B9 save loaded with `probe.ps1 start -WithoutGravitasToolkit`. References no GravitasToolkit type.
//   look | job:<s> (off-world job at C4 through the off-world-linked controller, D4's pipes fed)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;

namespace ToolkitTests
{
    public static class B9NoMod
    {
        private static string Dir => Kit.StateDir;

        private static GameObject Obj(string key)
        {
            foreach (string line in File.ReadAllLines(Path.Combine(Dir, "b9obj.txt")))
            {
                int eq = line.IndexOf('=');
                if (eq > 0 && line.Substring(0, eq) == key)
                {
                    KPrefabID k = KPrefabIDTracker.Get().GetInstance(int.Parse(line.Substring(eq + 1)));
                    return k == null ? null : k.gameObject;
                }
            }
            return null;
        }

        private static string Flags(GameObject go)
        {
            Operational op = go.GetComponent<Operational>();
            return "operational=" + op.IsOperational + " active=" + op.IsActive + (op.IsOperational ? "" : " missing=[" + string.Join(",", op.Flags.Where(kv => !kv.Value).Select(kv => kv.Key.Name)) + "]");
        }

        private static string Status(GameObject go) => string.Join(" | ", Kit.StatusItems(go));

        private static void Feed()
        {
            GameObject d = Obj("D4");
            var flow = Game.Instance.liquidConduitFlow;
            int inCell = d.GetComponent<Building>().GetUtilityInputCell();
            if (flow.GetContents(inCell).mass < 5f) flow.AddElement(inCell, SimHashes.CrudeOil, 10f, 293f, byte.MaxValue, 0);
            int outCell = d.GetComponent<Building>().GetUtilityOutputCell();
            if (flow.GetContents(outCell).mass > 0f) flow.RemoveElement(outCell, flow.GetContents(outCell).mass);
        }

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B9NoMod " + arg, o);
            string[] p = arg.Split(':');
            var term = Obj("T").GetComponent<RemoteWorkTerminal>();
            if (p[0] == "look")
            {
                foreach (string k in new[] { "D1", "D2", "D4" })
                {
                    GameObject d = Obj(k);
                    var dock = d.GetComponent<RemoteWorkerDock>();
                    o.Append("  ").Append(k).Append(' ').Append(Flags(d)).Append(" providers=").Append(dock.providers.Count).Append(" robot=").Append(dock.RemoteWorker != null).Append(" status=[").Append(Status(d)).Append("] components=")
                        .Append(string.Join(",", d.GetComponents<Component>().Select(c => c.GetType().Name).Where(n => n.Contains("Info") || n.Contains("Delivery")))).Append('\n');
                }
                o.Append("  T dock=").Append(term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName() + " world " + term.CurrentDock.GetMyWorldId()).Append(' ').Append(Flags(term.gameObject)).Append(" status=[").Append(Status(term.gameObject)).Append("]\n");
                int mod = 0;
                foreach (Room room in Game.Instance.roomProber.rooms) if (room.roomType.Id.StartsWith("GravitasToolkit")) mod++;
                o.Append("  mod room types present: ").Append(mod).Append("; registered: ").Append(Db.Get().RoomTypes.resources.Count(t => t.Id.StartsWith("GravitasToolkit"))).Append('\n');
                foreach (string name in File.ReadAllLines(Path.Combine(Dir, "b9dupes.txt")).Select(l => l.Substring(l.IndexOf('=') + 1)))
                {
                    MinionIdentity m = Kit.Dupes().FirstOrDefault(x => x.GetProperName() == name);
                    if (m == null) continue;
                    Effects fx = m.GetComponent<Effects>();
                    o.Append("  ").Append(name).Append(" effects: ").Append(string.Join(",", fx.GetTimeLimitedEffects().Select(e => e.effect.Id))).Append('\n');
                    r.Check(!fx.GetTimeLimitedEffects().Any(e => e.effect.Id.StartsWith("GravitasToolkit")), name + ": no mod effect left");
                }
                r.Check(true, "save loaded without the mod");
            }
            else if (p[0] == "job")
            {
                GameObject c4 = Obj("C4");
                var fab = c4.GetComponent<ComplexFabricator>();
                ComplexRecipe rc = fab.GetRecipes().First(x => x.ingredients.Length == 1 && x.ingredients[0].material == SimHashes.SandStone.CreateTag());
                fab.SetRecipeQueueCount(rc, 1);
                float need = rc.ingredients[0].amount - fab.inStorage.GetAmountAvailable(SimHashes.SandStone.CreateTag());
                if (need > 0) fab.inStorage.Store(ElementLoader.FindElementByHash(SimHashes.SandStone).substance.SpawnResource(c4.transform.position, need, 293f, byte.MaxValue, 0, true), true);
                var d4 = Obj("D4").GetComponent<RemoteWorkerDock>();
                float bank0 = term.GetComponent<Storage>().GetAmountAvailable(DatabankHelper.TAG);
                float t0 = GameClock.Instance.GetTime();
                bool worked = false;
                SpeedControlScreen.Instance.SetSpeed(2); Kit.Unpause();
                float max = float.Parse(p[1]);
                while (GameClock.Instance.GetTime() - t0 < max)
                {
                    Feed();
                    if (d4.RemoteWorker != null && d4.RemoteWorker.ActivelyWorking) worked = true;
                    if (worked && fab.GetRecipeQueueCount(rc) == 0 && term.worker == null) break;
                    yield return null;
                }
                Kit.Pause();
                o.Append("  off-world job without the mod: worked=").Append(worked).Append(" queue=").Append(fab.GetRecipeQueueCount(rc)).Append(" after ").Append((GameClock.Instance.GetTime() - t0).ToString("0.#")).Append(" s; D4 ").Append(Flags(Obj("D4"))).Append("; databanks ").Append(bank0).Append(" -> ").Append(term.GetComponent<Storage>().GetAmountAvailable(DatabankHelper.TAG)).Append('\n');
                r.Check(true, "observed");
            }
            r.Summary();
        }
    }
}
