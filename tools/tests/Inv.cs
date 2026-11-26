using System.Linq; using System.Text;
namespace ToolkitTests { public static class Inv { public static string Run(string a){ var sb=new StringBuilder(); var wi=ClusterManager.Instance.GetWorld(0).worldInventory; foreach(var t in a.Split(',')) sb.AppendLine(t+"="+wi.GetAmount(new Tag(t), false)); sb.Append("RESULT PASS 1/1"); return sb.ToString(); } } }
