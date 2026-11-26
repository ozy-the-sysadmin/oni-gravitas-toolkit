// Lists KScreenManager.screenStack (type, active, the key DraggableUI would use) and whether WorldSelector/DetailsScreen are in it.
using System.Text;
using UnityEngine;

namespace ToolkitTests
{
    public static class ScreenStack
    {
        public static string Run(string arg)
        {
            var sb = new StringBuilder();
            var stack = KScreenManager.Instance.screenStack;
            sb.Append("stack count=" + stack.Count + "\n");
            foreach (KScreen s in stack)
            {
                if (s == null) continue;
                string key = null;
                bool ok = GravitasToolkit.Features.DraggableUI.TryGetPanel(s, out RectTransform panel, out key);
                sb.Append(s.GetType().Name + " active=" + s.isActiveAndEnabled + " key=" + (ok ? key : "-") + "\n");
            }
            foreach (KScreen s in Object.FindObjectsByType<KScreen>(FindObjectsSortMode.None))
            {
                if (s is WorldSelector || s is DetailsScreen)
                    sb.Append("found " + s.GetType().Name + " inStack=" + stack.Contains(s) + "\n");
            }
            sb.Append("RESULT PASS 1/1");
            return sb.ToString();
        }
    }
}
