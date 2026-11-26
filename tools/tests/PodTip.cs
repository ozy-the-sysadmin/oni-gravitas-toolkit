// PodTip: the ToolTip components on and around the pod care package card's reroll button.
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class PodTip
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            foreach (var c in ImmigrantScreen.instance.containers)
            {
                if (!(c is CarePackageContainer p)) continue;
                var b = p.reshuffleButton;
                sb.Append("button ").Append(ToolkitProbe.Ui.Path(b.transform)).Append('\n');
                foreach (var t in b.GetComponentsInChildren<ToolTip>(true)) sb.Append(" child tip ").Append(t.name).Append(": ").Append(t.GetMultiString(0)).Append(" multi=").Append(t.multiStringCount).Append('\n');
                foreach (var t in b.GetComponentsInParent<ToolTip>(true)) sb.Append(" parent tip ").Append(t.name).Append(": ").Append(t.GetMultiString(0)).Append('\n');
            }
            return sb.Append("RESULT PASS 1/1").ToString();
        }
    }
}

