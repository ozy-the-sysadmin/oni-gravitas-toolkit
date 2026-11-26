// Batch 7: checks of the B7 colony loaded WITHOUT GravitasToolkit. References no GravitasToolkit type (GravitasToolkit is not loaded then).
// arg: state | skins
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Klei.AI;
using UnityEngine;

namespace ToolkitTests
{
    public static class B7NoMod
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static int ox, oy;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B7NoMod " + arg, o);
            string[] t = File.ReadAllText(Path.Combine(Dir, "b7lab.txt")).Split(',');
            ox = int.Parse(t[0]); oy = int.Parse(t[1]);
            var objs = new Dictionary<string, int>();
            foreach (string line in File.ReadAllLines(Path.Combine(Dir, "b7obj.txt")))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) objs[line.Substring(0, eq)] = int.Parse(line.Substring(eq + 1));
            }
            Func<string, GameObject> obj = k => objs.TryGetValue(k, out int id) && KPrefabIDTracker.Get().GetInstance(id) != null ? KPrefabIDTracker.Get().GetInstance(id).gameObject : null;
            o.Append("  GravitasToolkit loaded: ").Append(AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "GravitasToolkit")).Append('\n');
            if (arg == "state")
            {
                foreach (string k in new[] { "R1", "R2", "BB" })
                {
                    GameObject g = obj(k);
                    if (g == null) { o.Append("  ").Append(k).Append(" missing\n"); continue; }
                    AmountInstance bat = k == "BB" ? Db.Get().Amounts.InternalBioBattery.Lookup(g) : Db.Get().Amounts.InternalChemicalBattery.Lookup(g);
                    Storage[] sts = g.GetComponents<Storage>();
                    o.Append("  ").Append(k).Append(" @").Append(XY(Grid.PosToCell(g))).Append(" bat=").Append(bat == null ? "-" : bat.value.ToString("0", Inv)).Append(" dead=").Append(g.HasTag(GameTags.Dead))
                        .Append(" storages=").Append(sts.Length).Append(" items=").Append(string.Join(",", sts.SelectMany(s => s.items).Where(x => x != null).Select(x => x.PrefabID().Name)))
                        .Append(" components=").Append(string.Join(",", g.GetComponents<KMonoBehaviour>().Select(c => c.GetType().Name).Where(n => n.Contains("Rover") || n.Contains("Booster")))).Append('\n');
                }
                foreach (Pickupable pk in Components.Pickupables.Items.Where(p => p != null && p.GetComponent<BionicUpgradeComponent>() != null))
                {
                    int cell = Grid.PosToCell(pk);
                    Grid.CellToXY(cell, out int x, out int y);
                    if (x < ox || x >= ox + 64 || y < oy || y >= oy + 12) continue;
                    o.Append("  booster ").Append(pk.PrefabID().Name).Append(" @").Append(XY(cell)).Append(" stored=").Append(pk.storage == null ? "no" : pk.storage.gameObject.name).Append('\n');
                }
                foreach (string k in new[] { "T", "T2" })
                {
                    GameObject g = obj(k);
                    if (g == null) continue;
                    var term = g.GetComponent<RemoteWorkTerminal>();
                    o.Append("  ").Append(k).Append(" dock=").Append(term.CurrentDock == null ? "none" : term.CurrentDock.GetProperName()).Append('\n');
                }
                foreach (string k in new[] { "D1", "D2" })
                {
                    GameObject g = obj(k);
                    if (g == null) continue;
                    var dock = g.GetComponent<RemoteWorkerDock>();
                    o.Append("  ").Append(k).Append(" providers=").Append(dock.providers.Count).Append(" worker=").Append(dock.RemoteWorker != null).Append('\n');
                }
            }
            if (arg == "skins")
            {
                int same = 0, bad = 0;
                foreach (string line in File.ReadAllLines(Path.Combine(Dir, "b7skins.txt")))
                {
                    string[] a = line.Split(',');
                    BuildingDef def = Assets.GetBuildingDef(a[0]);
                    GameObject b = Grid.Objects[int.Parse(a[1]), (int)def.ObjectLayer];
                    BuildingFacade f = b == null ? null : b.GetComponent<BuildingFacade>();
                    string now = f == null ? "missing" : string.IsNullOrEmpty(f.CurrentFacade) ? "DEFAULT_FACADE" : f.CurrentFacade;
                    if (now == a[2]) same++; else { bad++; if (bad < 5) o.Append("  differs ").Append(line).Append(" now ").Append(now).Append('\n'); }
                }
                r.Check(bad == 0, "skins kept without the mod", same + " same, " + bad + " differ");
            }
            yield return null;
            r.Summary();
        }

        private static string XY(int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - ox) + "," + (y - oy); }
    }
}
