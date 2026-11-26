// PodLayout: the pod's card row layout figures (prefab preferred width, spacing, padding, canvas scale).
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ToolkitTests
{
    public static class PodLayout
    {
        public static string Run(string arg)
        {
            var s = ImmigrantScreen.instance;
            var sb = new StringBuilder();
            var prefab = s.containerPrefab.GetComponent<RectTransform>();
            var pkg = s.carePackageContainerPrefab.GetComponent<RectTransform>();
            sb.Append("prefab pref w=").Append(LayoutUtility.GetPreferredWidth(prefab)).Append(" rect w=").Append(prefab.rect.width)
              .Append(" pkg pref w=").Append(LayoutUtility.GetPreferredWidth(pkg)).Append('\n');
            var parent = s.containerParent;
            var h = parent.GetComponent<HorizontalOrVerticalLayoutGroup>();
            sb.Append("parent ").Append(parent.name).Append(" group=").Append(h == null ? "none" : h.GetType().Name + " spacing=" + h.spacing + " pad=" + h.padding.left + "," + h.padding.right)
              .Append(" rect w=").Append(((RectTransform)parent.transform).rect.width).Append('\n');
            var canvas = parent.GetComponentInParent<Canvas>();
            sb.Append("canvas ").Append(canvas.name).Append(" scaleFactor=").Append(canvas.scaleFactor).Append(" root=").Append(canvas.rootCanvas.scaleFactor).Append('\n');
            foreach (Transform c in parent.transform) sb.Append(" child ").Append(c.name).Append(" w=").Append(((RectTransform)c).rect.width).Append('\n');
            return sb.Append("RESULT PASS 1/1").ToString();
        }
    }
}
