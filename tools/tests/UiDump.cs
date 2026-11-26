// Dumps a UI hierarchy with screen rects (top-left origin). arg: "<GameObject.Find path or name>|depth"
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class UiDump
    {
        static readonly Vector3[] c = new Vector3[4];

        static void Dump(Transform t, int depth, int max, StringBuilder sb)
        {
            var rt = t as RectTransform;
            string r = "";
            if (rt != null)
            {
                rt.GetWorldCorners(c);
                r = string.Format("[{0:F0},{1:F0} {2:F0}x{3:F0}]", c[0].x, Screen.height - c[1].y, c[2].x - c[0].x, c[1].y - c[0].y);
            }
            var le = t.GetComponent<UnityEngine.UI.LayoutElement>();
            sb.AppendLine(new string(' ', depth * 2) + t.name + (t.gameObject.activeSelf ? "" : " (off)") + " " + r
                + (le != null ? string.Format(" LE(min {0},{1} pref {2},{3} flex {4},{5} ign {6})", le.minWidth, le.minHeight, le.preferredWidth, le.preferredHeight, le.flexibleWidth, le.flexibleHeight, le.ignoreLayout) : "")
                + (rt != null ? " anchor " + rt.anchorMin + "-" + rt.anchorMax + " pivot " + rt.pivot + " pos " + rt.anchoredPosition + " size " + rt.sizeDelta : ""));
            if (depth >= max) return;
            for (int i = 0; i < t.childCount; i++) Dump(t.GetChild(i), depth + 1, max, sb);
        }

        public static string Run(string arg)
        {
            string[] a = arg.Split('|');
            GameObject go = GameObject.Find(a[0]);
            if (go == null)
                foreach (var t in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (t.name == a[0]) { go = t.gameObject; break; }
            if (go == null) return "not found\nRESULT FAIL 1/1 failed";
            var sb = new StringBuilder();
            Dump(go.transform, 0, a.Length > 1 ? int.Parse(a[1]) : 4, sb);
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
