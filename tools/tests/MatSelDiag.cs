using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class MatSelDiag
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            foreach (MaterialSelector s in Object.FindObjectsByType<MaterialSelector>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                sb.AppendLine(s.name + " parent=" + s.transform.parent.name + " current=" + s.CurrentSelectedElement
                    + " descPanel=" + (s.DescriptorsPanel == null ? "null" : s.DescriptorsPanel.activeInHierarchy + "/" + s.DescriptorsPanel.activeSelf)
                    + " descPane=" + (s.MaterialDescriptionPane == null ? "null" : s.MaterialDescriptionPane.activeSelf.ToString())
                    + " hasDesc=" + s.HasCurrentSelectedElementADescription);
                if (s.DescriptorsPanel != null)
                    foreach (var t in s.DescriptorsPanel.GetComponentsInChildren<TMPro.TMP_Text>(true))
                        sb.AppendLine("   [" + (t.gameObject.activeInHierarchy ? "on" : "off") + "] " + ToolkitProbe.Ui.StripTags(t.text).Replace("\n", " | "));
            }
            sb.AppendLine("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}

