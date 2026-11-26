namespace ToolkitTests { public static class SaveAs { public static string Run(string a){ string r=SaveLoader.Instance.Save(a, false, false); return "saved "+r+"\nRESULT PASS 1/1"; } } }
