using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace GravitasToolkit.Core
{
    /// <summary>In the order a feature's changes are listed.</summary>
    internal enum ChangeKind
    {
        New,
        Changed,
        Fixed,
        Removed,
    }

    /// <summary>One line of CHANGELOG.md.</summary>
    internal sealed class ReleaseNote
    {
        public Version Version;
        /// <summary>As shown: "24 Dec". The game's DateTime has no constructor for a date.</summary>
        public string Day;
        public ChangeKind Kind;

        /// <summary>A default changed: news only for a player whose value is another.</summary>
        public bool IsDefault;

        /// <summary>The option properties it is about; empty for the mod itself.</summary>
        public string[] Options;

        /// <summary>In English, as written for the Workshop.</summary>
        public string Text;
    }

    /// <summary>
    /// The mod's CHANGELOG.md, embedded in the DLL and read when first needed. The publisher ends each line with the options
    /// it is about, in a comment: "&lt;!-- PcHud+SteamDeck --&gt;", or "&lt;!-- Darkness default --&gt;" for a changed
    /// default (changes/README.md).
    /// </summary>
    internal static class ReleaseNotes
    {
        private const string Resource = "GravitasToolkit.CHANGELOG.md";

        private static readonly Regex Heading = new Regex(@"^## v(\d+\.\d+\.\d+) - \d{4}-(\d\d)-(\d\d)");
        private static readonly Regex Line = new Regex(@"^- (?<text>.+?)(?:\s*<!-- (?<ids>[\w+]+)(?<default> default)? -->)?\s*$");

        private static List<ReleaseNote> all;
        private static readonly List<Version> versions = new List<Version>();

        /// <summary>Every line, newest release first.</summary>
        public static IReadOnlyList<ReleaseNote> All
        {
            get
            {
                if (all == null)
                {
                    all = new List<ReleaseNote>();
                    try
                    {
                        using (Stream stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream(Resource))
                        using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            Read(reader);
                        }
                    }
                    catch (Exception e)
                    {
                        Log.Warn("release notes could not be read: " + e.Message);
                    }
                }
                return all;
            }
        }

        /// <summary>The newest release noted: this version, or in a development build the last release before it.</summary>
        public static Version Current => All.Count > 0 ? versions[0] : null;

        /// <summary>The release before <see cref="Current"/>.</summary>
        public static Version Previous => All.Count > 0 && versions.Count > 1 ? versions[1] : null;

        private static int Number(Match match, int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

        private static void Read(TextReader reader)
        {
            Version version = null;
            string day = null;
            ChangeKind? kind = null;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith("### ", StringComparison.Ordinal))
                {
                    kind = Enum.TryParse(line.Substring(4).Trim(), out ChangeKind known) ? known : (ChangeKind?)null;
                    continue;
                }
                Match heading = Heading.Match(line);
                if (heading.Success)
                {
                    version = Version.Parse(heading.Groups[1].Value);
                    day = Number(heading, 3) + " " + CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(Number(heading, 2));
                    kind = null;
                    versions.Add(version);
                    continue;
                }
                Match note = version != null && kind != null ? Line.Match(line) : Match.Empty;
                if (note.Success)
                {
                    all.Add(new ReleaseNote
                    {
                        Version = version,
                        Day = day,
                        Kind = kind.Value,
                        IsDefault = note.Groups["default"].Success,
                        Options = note.Groups["ids"].Success ? note.Groups["ids"].Value.Split('+') : Array.Empty<string>(),
                        Text = note.Groups["text"].Value,
                    });
                }
            }
        }
    }
}
