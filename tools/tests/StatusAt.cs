// StatusAt: "<cell>[:<layer>]" status items and Operational flags of the building at cell.
using System.Linq;
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class StatusAt
    {
        public static string Run(string arg)
        {
            string[] p = arg.Split(':');
            GameObject go = p[0] == "prefab" ? Kit.Find(p[1]).FirstOrDefault(g => Grid.PosToCell(g) == int.Parse(p[2])) : Grid.Objects[int.Parse(p[0]), p.Length > 1 ? int.Parse(p[1]) : (int)ObjectLayer.Building];
            if (go == null) return "none\nRESULT FAIL 1/1";
            var sb = new StringBuilder(Kit.Describe(go)).Append('\n');
            foreach (string s in Kit.StatusItems(go)) sb.Append("  status ").Append(s).Append('\n');
            var op = go.GetComponent<Operational>();
            if (op != null) foreach (var kv in op.Flags) sb.Append("  flag ").Append(kv.Key.Name).Append('=').Append(kv.Value).Append('\n');
            var b = go.GetComponent<Battery>();
            if (b != null) sb.Append("  battery joules=").Append(b.JoulesAvailable).Append(" circuit=").Append(b.CircuitID).Append('\n');
            var c = go.GetComponent<EnergyConsumer>();
            if (c != null) sb.Append("  consumer circuit=").Append(c.CircuitID).Append(" powered=").Append(c.IsPowered).Append('\n');
            return sb.Append("RESULT PASS 1/1").ToString();
        }
    }
}

