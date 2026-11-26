// UiAt: "x:y" (top-left screen px) lists every active UI Graphic whose rect contains the point (topmost last),
// with its path, type and text. For finding stray UI fragments that raycasts miss (raycastTarget off).
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ToolkitTests
{
    public static class UiAt
    {
        public static string Run(string arg)
        {
            string[] p = arg.Split(':');
            Vector2 pt = new Vector2(float.Parse(p[0]), Screen.height - float.Parse(p[1]));
            var sb = new StringBuilder();
            foreach (var g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                if (!g.isActiveAndEnabled || g.canvas == null) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(g.rectTransform, pt, g.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : g.canvas.worldCamera)) continue;
                string text = g is TMPro.TMP_Text t ? " text=\"" + t.text + "\"" : "";
                sb.Append(ToolkitProbe.Ui.Path(g.transform)).Append(" [").Append(g.GetType().Name).Append("] alpha=").Append(g.color.a.ToString("F2")).Append(text).Append('\n');
            }
            return sb.Append("RESULT PASS 1/1").ToString();
        }
    }
}
