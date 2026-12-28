using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace StringsTemplate
{
    /// <summary>
    /// Loads GravitasToolkit.dll outside the game and asks it for its translation template
    /// (GravitasToolkit.Core.Translations.MakeTemplate). The file is written only when its content changes, so a build
    /// leaves the tree clean when no text changed. Exit 1 when the mod reports a problem (a readonly text, a key used
    /// twice, a static initialiser that needs the running game), or a release or change note names an option there is not
    /// (changes/README.md).
    /// Arguments: &lt;GravitasToolkit.dll&gt; &lt;game Managed folder&gt; &lt;output .pot&gt; &lt;repository root&gt;
    /// </summary>
    internal static class Program
    {
        /// <summary>Options retired before removals had notes of their own.</summary>
        private static readonly string[] Retired = { "DraggableUI", "QueueForSinksMode" };

        private static string managed;

        private static int Main(string[] args)
        {
            if (args.Length != 4)
            {
                Console.Error.WriteLine("usage: StringsTemplate <GravitasToolkit.dll> <game Managed folder> <output .pot> <repository root>");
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
            problems.AddRange(UnknownOptions(mod.GetType("GravitasToolkit.Core.Options", true), args[3]));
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

        /// <summary>Options the notes name that are neither an option (or the start of one: a feature with several) nor
        /// removed by a note.</summary>
        private static IEnumerable<string> UnknownOptions(Type options, string root)
        {
            HashSet<string> removed = new HashSet<string>(Retired);
            List<KeyValuePair<string, string>> named = new List<KeyValuePair<string, string>>();
            void Add(string ids, bool removal, string where)
            {
                foreach (string id in ids.Split('+'))
                {
                    named.Add(new KeyValuePair<string, string>(id, where));
                    if (removal)
                    {
                        removed.Add(id);
                    }
                }
            }

            string kind = string.Empty;
            int number = 0;
            foreach (string line in File.ReadLines(Path.Combine(root, "CHANGELOG.md")))
            {
                number++;
                if (line.StartsWith("### ", StringComparison.Ordinal))
                {
                    kind = line.Substring(4).Trim();
                }
                Match mark = Regex.Match(line, @"<!-- ([\w+]+)(?: default)? -->\s*$");
                if (mark.Success)
                {
                    Add(mark.Groups[1].Value, kind == "Removed", "CHANGELOG.md line " + number);
                }
            }
            string changes = Path.Combine(root, "changes");
            foreach (string file in Directory.Exists(changes) ? Directory.GetFiles(changes, "*.md") : Array.Empty<string>())
            {
                Match name = Regex.Match(Path.GetFileName(file), @"^([A-Z]\w*(?:\+[A-Z]\w*)*)\..+\.(\w+)\.md$");
                if (name.Success)
                {
                    Add(name.Groups[1].Value, name.Groups[2].Value == "removed", "changes/" + Path.GetFileName(file));
                }
            }
            PropertyInfo[] properties = options.GetProperties();
            foreach (KeyValuePair<string, string> id in named)
            {
                if (!removed.Contains(id.Key) && !Array.Exists(properties, property => property.Name.StartsWith(id.Key, StringComparison.Ordinal)))
                {
                    yield return id.Value + " names an option there is not: " + id.Key;
                }
            }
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
