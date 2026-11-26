using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace StringsTemplate
{
    /// <summary>
    /// Loads GravitasToolkit.dll outside the game and asks it for its translation template
    /// (GravitasToolkit.Core.Translations.MakeTemplate). The file is written only when its content changes, so a build
    /// leaves the tree clean when no text changed. Exit 1 when the mod reports a problem (a readonly text, a key used
    /// twice, a static initialiser that needs the running game).
    /// Arguments: &lt;GravitasToolkit.dll&gt; &lt;game Managed folder&gt; &lt;output .pot&gt;
    /// </summary>
    internal static class Program
    {
        private static string managed;

        private static int Main(string[] args)
        {
            if (args.Length != 3)
            {
                Console.Error.WriteLine("usage: StringsTemplate <GravitasToolkit.dll> <game Managed folder> <output .pot>");
                return 2;
            }
            managed = args[1];
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            Assembly mod = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            Type translations = mod.GetType("GravitasToolkit.Core.Translations", true);
            MethodInfo make = translations.GetMethod("MakeTemplate", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            object[] parameters = { null };
            string text = (string)make.Invoke(null, parameters);
            List<string> problems = (List<string>)parameters[0];
            string output = Path.GetFullPath(args[2]);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            bool same = File.Exists(output) && Equal(File.ReadAllBytes(output), bytes);
            if (!same)
            {
                File.WriteAllBytes(output, bytes);
            }
            int entries = 0;
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("msgctxt ", StringComparison.Ordinal))
                {
                    entries++;
                }
            }
            Console.WriteLine("StringsTemplate: " + entries + " texts, " + (same ? "template unchanged" : "template written") + ": " + Path.GetFileName(output));
            foreach (string problem in problems)
            {
                Console.Error.WriteLine("StringsTemplate: error: " + problem);
            }
            return problems.Count > 0 ? 1 : 0;
        }

        private static bool Equal(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static Assembly Resolve(object sender, ResolveEventArgs e)
        {
            string path = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }
    }
}
