// Comps: "<GameObject.Find path>" lists the components of the object and of its direct children.
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class Comps
    {
        public static string Run(string arg)
        {
            var go = GameObject.Find(arg);
            if (go == null) return "not found\nRESULT FAIL 1/1";
            var sb = new StringBuilder();
            Append(sb, go.transform, "");
            foreach (Transform c in go.transform) Append(sb, c, "  ");
            return sb.Append("RESULT PASS 1/1").ToString();
        }

        private static void Append(StringBuilder sb, Transform t, string indent)
        {
            sb.Append(indent).Append(t.name).Append(':');
            foreach (var c in t.GetComponents<Component>()) sb.Append(' ').Append(c == null ? "null" : c.GetType().Name);
            sb.Append('\n');
        }
    }
}
