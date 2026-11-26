// Experiment on the sweep filter panel's look: list components of Content, apply candidate fixes.
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ToolkitTests
{
    public static class SweepPanelTry
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            GameObject panel = GravitasToolkit.Features.SweepByType.panel;
            var side = GravitasToolkit.Features.SweepByType.screen;
            Transform content = side.rowGroup.transform;
            sb.AppendLine("rowGroup=" + content.name + " parent=" + content.parent.name);
            foreach (var c in content.GetComponents<Component>()) sb.AppendLine(" comp " + c.GetType().Name + (c is ContentSizeFitter f ? " h=" + f.horizontalFit + " v=" + f.verticalFit : "") + (c is HorizontalOrVerticalLayoutGroup g ? " ctrlW=" + g.childControlWidth + " forceW=" + g.childForceExpandWidth : ""));
            Transform up = content;
            while (up != null && up != panel.transform) { sb.AppendLine(" up " + up.name + " " + string.Join(",", System.Array.ConvertAll(up.GetComponents<Component>(), x => x.GetType().Name))); up = up.parent; }
            var img = panel.GetComponent<Image>();
            sb.AppendLine("panel image sprite=" + (img.sprite == null ? "null" : img.sprite.name) + " color=" + img.color);
            if (arg.Contains("white"))
            {
                img.color = Color.white;
            }
            if (arg.Contains("width"))
            {
                var fit = content.GetComponent<ContentSizeFitter>();
                if (fit != null) fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                var rt = (RectTransform)content;
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(0f, rt.sizeDelta.y); rt.anchoredPosition = new Vector2(0f, rt.anchoredPosition.y);
            }
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
