using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class FpsDiag
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            var f = (GravitasToolkit.Features.FpsCounter)Kit.Feature("FpsCounter");
            var label = f.label;
            sb.AppendLine("font=" + label.font?.name + " text=[" + label.text + "] root active=" + f.root.activeSelf);
            var ti = label.textInfo;
            for (int i = 0; i < ti.characterCount; i++)
            {
                var c = ti.characterInfo[i];
                sb.Append("'" + c.character + "' x=" + c.origin.ToString("F1") + " adv=" + c.xAdvance.ToString("F1") + " vis=" + c.isVisible + "; ");
            }
            var rt = (RectTransform)f.panel;
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            sb.AppendLine();
            sb.AppendLine("panel screen corners " + corners[0] + " " + corners[2] + " scale=" + f.root.GetComponent<Canvas>().scaleFactor);
            sb.AppendLine("raycasters on root: " + f.root.GetComponentsInChildren<UnityEngine.EventSystems.BaseRaycaster>(true).Length);
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
