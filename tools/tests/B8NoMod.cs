// Batch 8: the B8 colony (bottles in loaders and on rails) loaded WITHOUT GravitasToolkit. References no GravitasToolkit type.
// arg: state | run:<gameS> (runs, then state again)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class B8NoMod
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string Dir => Kit.StateDir;
        private static int ox, oy;
        private static Dictionary<string, int> objs;

        private static string K(float v) => v.ToString("0.##", Inv);
        private static int L(int x, int y) => Grid.XYToCell(ox + x, oy + y);
        private static string XY(int cell) { Grid.CellToXY(cell, out int x, out int y); return (x - ox) + "," + (y - oy); }

        private static GameObject Obj(string k) =>
            objs.TryGetValue(k, out int id) && KPrefabIDTracker.Get().GetInstance(id) != null ? KPrefabIDTracker.Get().GetInstance(id).gameObject : null;

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("B8NoMod " + arg, o);
            string[] t = File.ReadAllText(Path.Combine(Dir, "b8lab.txt")).Split(',');
            ox = int.Parse(t[0]); oy = int.Parse(t[1]);
            objs = new Dictionary<string, int>();
            foreach (string line in File.ReadAllLines(Path.Combine(Dir, "b8obj.txt")))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) objs[line.Substring(0, eq)] = int.Parse(line.Substring(eq + 1));
            }
            o.Append("  GravitasToolkit loaded: ").Append(AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "GravitasToolkit")).Append('\n');
            o.Append("  Oxygen conveyable=").Append(Assets.IsTagSolidTransferArmConveyable(SimHashes.Oxygen.CreateTag())).Append(" Water=").Append(Assets.IsTagSolidTransferArmConveyable(SimHashes.Water.CreateTag())).Append('\n');
            if (arg.StartsWith("run:"))
            {
                float secs = float.Parse(arg.Substring(4), Inv);
                State(o);
                SpeedControlScreen.Instance.SetSpeed(2);
                for (int i = 0; i < 16 && SpeedControlScreen.Instance.IsPaused; i++) SpeedControlScreen.Instance.Unpause(false);
                yield return Kit.GameSeconds(secs, 200f);
                SpeedControlScreen.Instance.Pause(false);
                o.Append("  after ").Append(K(secs)).Append(" game s:\n");
            }
            State(o);
            r.Check(Obj("LDg") != null && Obj("LDl") != null, "both loaders present");
            r.Summary();
        }

        private static void State(StringBuilder o)
        {
            foreach (string k in new[] { "g", "l" })
            {
                int dy = k == "g" ? 0 : 5;
                GameObject ld = Obj("LD" + k);
                Storage st = ld != null ? ld.GetComponent<Storage>() : null;
                o.Append("  ").Append(k).Append(" loader ").Append(st == null ? "missing" : K(st.MassStored()) + " kg [" + string.Join(",", st.items.Where(i => i != null).Select(i => i.PrefabID().Name + " " + K(i.GetComponent<PrimaryElement>().Mass))) + "]")
                    .Append(" filters=").Append(ld == null ? "-" : string.Join(",", ld.GetComponent<TreeFilterable>().GetTags())).Append('\n');
                var rail = new List<string>();
                SolidConduitFlow f = Game.Instance.solidConduitFlow;
                for (int x = 9; x <= 20; x++)
                {
                    var cc = f.GetContents(L(x, 1 + dy));
                    if (!cc.pickupableHandle.IsValid()) continue;
                    Pickupable pk = f.GetPickupable(cc.pickupableHandle);
                    if (pk != null) rail.Add(pk.PrefabID().Name + " " + K(pk.PrimaryElement.Mass) + "@" + x);
                }
                o.Append("    rail: ").Append(string.Join(", ", rail)).Append('\n');
                var loose = Components.Pickupables.Items.Where(pk => pk != null && pk.storage == null && !pk.HasTag(GameTags.Stored) && pk.GetComponent<MinionIdentity>() == null)
                    .Where(pk => { Grid.CellToXY(Grid.PosToCell(pk), out int x, out int y); x -= ox; y -= oy; return x >= 1 && x <= 30 && y >= 1 + dy && y <= 4 + dy; })
                    .Select(pk => pk.PrefabID().Name + " " + K(pk.PrimaryElement.Mass) + "@" + XY(Grid.PosToCell(pk)));
                o.Append("    loose in room: ").Append(string.Join(", ", loose)).Append('\n');
                GameObject end = Obj("END" + k);
                o.Append("    end: ").Append(end == null ? "missing" : K(end.GetComponent<Storage>().MassStored()) + " kg").Append('\n');
            }
        }
    }
}
