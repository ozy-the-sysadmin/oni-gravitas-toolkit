using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using OniKit.Ui;
using STRINGS;
using UnityEngine;
using ReportType = ReportManager.ReportType;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>What a value of the daily report is, which decides how it is shown.</summary>
    internal enum PcReportKind
    {
        /// <summary>An amount made and an amount used: the difference counts.</summary>
        Flow,
        /// <summary>Kept as negative amounts by the game.</summary>
        Lost,
        /// <summary>A sum of rises and falls.</summary>
        Change,
        /// <summary>Errands: the game counts one more when queued, one less when done.</summary>
        Done,
        Caught,
        Count,
        /// <summary>Seconds of a cycle, averaged over who spent them.</summary>
        Time,
    }

    /// <summary>One value of the daily report.</summary>
    internal sealed class PcReportValue
    {
        public ReportType Type;
        public PcReportKind Kind;
        public string Name;
        public Sprite Icon;
        /// <summary>The icon is a white shape: it takes the text's colour.</summary>
        public bool Shape;
        public ReportManager.ReportGroup Group;

        /// <summary>More is worse (stress), or less than nothing is (food, oxygen, power).</summary>
        public bool WrongWay(float value) => Kind == PcReportKind.Change ? value > 0f : Kind == PcReportKind.Flow && value < 0f;

        /// <summary>In the game's format.</summary>
        public string Text(float value) => Group.formatfn(value);

        /// <summary>The value of the list: signed when it is a difference.</summary>
        public string Total(float value)
        {
            return GameUtil.AddPositiveSign(Text(value), value > 0f && (Kind == PcReportKind.Flow || Kind == PcReportKind.Change));
        }
    }

    /// <summary>What made or used some of a value in a cycle.</summary>
    internal sealed class PcReportPart
    {
        public string Name;
        public Sprite Icon;
        public float Amount;
        public string Tip;
    }

    /// <summary>
    /// The game's daily reports, read without changing them: <c>DailyReport.GetEntry</c> adds what a report lacks to it, and
    /// so to the save. A cycle may have no report.
    /// </summary>
    internal static class PcReportsData
    {
        private const int TipLines = 20;

        private static readonly Regex Link = new Regex("<link=\"([^\"]+)\">");
        private static readonly List<ReportManager.ReportEntry.Note> notes = new List<ReportManager.ReportEntry.Note>();
        private static Dictionary<string, GameObject> byLink;

        private static ReportManager Manager => ReportManager.Instance;

        public static int Today => Manager.TodaysReport.day;

        public static int First => Manager.reports.Count > 0 ? Mathf.Min(Manager.reports[0].day, Today) : Today;

        /// <summary>The values by part of the list, in reading order; those of the game or of a mod that are not known here come with the colony's.</summary>
        public static List<KeyValuePair<string, List<PcReportValue>>> Values()
        {
            List<PcReportValue> colony = new List<PcReportValue>
            {
                Value(ReportType.CaloriesCreated, PcReportKind.Flow, PcScreensText.Food, "icon_category_food"),
                Value(ReportType.OxygenCreated, PcReportKind.Flow, PcScreensText.Oxygen, "icon_category_oxygen"),
                Value(ReportType.EnergyCreated, PcReportKind.Flow, PcScreensText.Power, "overlay_power"),
                Value(ReportType.EnergyWasted, PcReportKind.Lost, PcScreensText.PowerWasted, null, "Battery"),
                Value(ReportType.DomesticatedCritters, PcReportKind.Count, PcScreensText.TameCritters, null, "HatchBaby"),
                Value(ReportType.WildCritters, PcReportKind.Count, PcScreensText.WildCritters, null, "PuftBaby"),
                Value(ReportType.RocketsInFlight, PcReportKind.Count, PcScreensText.RocketsInFlight, "icon_category_rocketry"),
            };
            List<PcReportValue> duplicants = new List<PcReportValue>
            {
                Value(ReportType.StressDelta, PcReportKind.Change, PcScreensText.Stress, "crew_state_stress"),
                Value(ReportType.ChoreStatus, PcReportKind.Done, PcScreensText.ErrandsDone, "icon_action_prioritize"),
                Value(ReportType.LevelUp, PcReportKind.Count, PcScreensText.AttributesGained, "icon_display_screen_skills"),
                Value(ReportType.DiseaseAdded, PcReportKind.Caught, PcScreensText.DiseasesCaught, "crew_state_sick"),
                Value(ReportType.ToiletIncident, PcReportKind.Count, PcScreensText.ToiletAccidents, "icon_category_plumbing"),
                Value(ReportType.DiseaseStatus, PcReportKind.Count, PcScreensText.Germs, "overlay_disease"),
            };
            List<PcReportValue> time = new List<PcReportValue>
            {
                Value(ReportType.WorkTime, PcReportKind.Time, PcScreensText.Work, "icon_errand_dig"),
                Value(ReportType.TravelTime, PcReportKind.Time, PcScreensText.Travel, "icon_category_shipping"),
                Value(ReportType.PersonalTime, PcReportKind.Time, PcScreensText.Personal, null),
                Value(ReportType.IdleTime, PcReportKind.Time, PcScreensText.Idle, "icon_clock"),
            };
            time[2].Icon = PcGlyphs.People;
            time[2].Shape = time[3].Shape = true;
            foreach (KeyValuePair<ReportType, ReportManager.ReportGroup> other in Manager.ReportGroups)
            {
                bool Known(PcReportValue value) => value.Type == other.Key;
                if (!other.Value.isHeader && !colony.Exists(Known) && !duplicants.Exists(Known) && !time.Exists(Known))
                {
                    colony.Add(Value(other.Key, PcReportKind.Count, UI.StripLinkFormatting(other.Value.stringKey).Trim().TrimEnd(':'), null, "ContaminatedOxygen"));
                }
            }
            return new List<KeyValuePair<string, List<PcReportValue>>>
            {
                new KeyValuePair<string, List<PcReportValue>>(PcScreensText.Colony, colony),
                new KeyValuePair<string, List<PcReportValue>>(PcScreensText.Duplicants, duplicants),
                new KeyValuePair<string, List<PcReportValue>>(PcScreensText.AverageTime, time),
            };
        }

        private static PcReportValue Value(ReportType type, PcReportKind kind, string name, string sprite, string prefab = null)
        {
            return new PcReportValue
            {
                Type = type,
                Kind = kind,
                Name = name,
                Group = Manager.ReportGroups[type],
                Icon = sprite != null ? Assets.GetSprite(sprite) : prefab != null ? Def.GetUISprite(prefab.ToTag()).first : null,
            };
        }

        /// <summary>The report of a cycle; null when the save has none.</summary>
        public static ReportManager.DailyReport Report(int day) => day == Today ? Manager.TodaysReport : Manager.FindReport(day);

        public static ReportManager.ReportEntry Entry(ReportManager.DailyReport report, ReportType type)
        {
            if (report != null)
            {
                foreach (ReportManager.ReportEntry entry in report.reportEntries)
                {
                    if (entry.reportType == type)
                    {
                        return entry;
                    }
                }
            }
            return null;
        }

        /// <summary>The cycle with a report nearest to <paramref name="day"/>.</summary>
        public static int Nearest(int day)
        {
            int nearest = Today;
            foreach (ReportManager.DailyReport report in Manager.reports)
            {
                if (Mathf.Abs(report.day - day) < Mathf.Abs(nearest - day))
                {
                    nearest = report.day;
                }
            }
            return nearest;
        }

        /// <summary>The next cycle with a report that way; 0 when there is none.</summary>
        public static int Step(int day, int way)
        {
            for (int at = day + way; at >= First && at <= Today; at += way)
            {
                if (Report(at) != null)
                {
                    return at;
                }
            }
            return 0;
        }

        /// <summary>The value the list shows, and the curve.</summary>
        public static float Main(PcReportValue value, ReportManager.ReportEntry entry)
        {
            if (entry == null)
            {
                return 0f;
            }
            switch (value.Kind)
            {
                case PcReportKind.Lost:
                case PcReportKind.Done: return 0f - entry.Negative;
                case PcReportKind.Caught: return entry.Positive;
                case PcReportKind.Time: return entry.Net / Sharing(entry);
                default: return entry.Net;
            }
        }

        /// <summary>Over how many a time is averaged, as the game counts them.</summary>
        private static int Sharing(ReportManager.ReportEntry entry)
        {
            int count = entry.contextEntries.Count;
            if (count == 0)
            {
                Collect(entry);
                foreach (ReportManager.ReportEntry.Note note in notes)
                {
                    count += note.value != 0f ? 1 : 0;
                }
            }
            return Mathf.Max(1, count);
        }

        /// <summary>One curve from the first report to today, by cycle; NaN where there is no report. <paramref name="used"/>: the amounts used of a flow, else the amounts made.</summary>
        public static float[] Curve(PcReportValue value, bool used)
        {
            int first = First;
            float[] curve = new float[Today - first + 1];
            for (int i = 0; i < curve.Length; i++)
            {
                curve[i] = float.NaN;
            }
            void Put(ReportManager.DailyReport report)
            {
                ReportManager.ReportEntry entry = Entry(report, value.Type);
                int at = report.day - first;
                if (entry != null && at >= 0 && at < curve.Length)
                {
                    curve[at] = value.Kind != PcReportKind.Flow ? Main(value, entry) : used ? 0f - entry.Negative : entry.Positive;
                }
            }
            foreach (ReportManager.DailyReport report in Manager.reports)
            {
                Put(report);
            }
            Put(Manager.TodaysReport);
            return curve;
        }

        // ---- What made or used it ----

        private static void Collect(ReportManager.ReportEntry entry)
        {
            notes.Clear();
            entry.CollectNotes(notes);
        }

        /// <summary>The report's notes with a positive or a negative amount, the largest first. Duplicants among those who breathe are one line.</summary>
        public static List<PcReportPart> Notes(PcReportValue value, ReportManager.ReportEntry entry, bool negative)
        {
            List<PcReportPart> parts = new List<PcReportPart>();
            if (entry == null)
            {
                return parts;
            }
            List<PcReportPart> breathers = new List<PcReportPart>();
            Collect(entry);
            foreach (ReportManager.ReportEntry.Note note in notes)
            {
                if (note.value == 0f || note.value < 0f != negative)
                {
                    continue;
                }
                PcReportPart part = new PcReportPart { Name = UI.StripLinkFormatting(note.note), Icon = IconOf(note.note), Amount = Mathf.Abs(note.value) };
                (value.Type == ReportType.OxygenCreated && entry.FindEntry(note.note) != null ? breathers : parts).Add(part);
            }
            Sort(parts);
            Sort(breathers);
            if (breathers.Count > 0)
            {
                PcReportPart all = new PcReportPart { Name = PcScreensText.Duplicants, Icon = PcGlyphs.People, Tip = Lines(value, breathers) };
                foreach (PcReportPart one in breathers)
                {
                    all.Amount += one.Amount;
                }
                parts.Add(all);
                Sort(parts);
            }
            return parts;
        }

        /// <summary>The Duplicants (or critters) of a value, the highest first; each says in a tooltip where its own amount comes from.</summary>
        public static List<PcReportPart> Contexts(PcReportValue value, ReportManager.ReportEntry entry, bool negative = false)
        {
            if (entry == null || entry.contextEntries.Count == 0)
            {
                List<PcReportPart> named = Notes(value, entry, negative);
                foreach (PcReportPart part in named)
                {
                    part.Icon = part.Icon ?? FaceOf(0, part.Name);
                }
                return named;
            }
            List<PcReportPart> parts = new List<PcReportPart>();
            for (int i = 0; i < entry.contextEntries.Count; i++)
            {
                ReportManager.ReportEntry one = entry.contextEntries[i];
                float amount = value.Kind == PcReportKind.Caught ? negative ? 0f - one.Negative : one.Positive : one.Net;
                if (amount != 0f || value.Kind == PcReportKind.Time)
                {
                    parts.Add(new PcReportPart
                    {
                        Name = UI.StripLinkFormatting(one.context),
                        Icon = IconOf(one.context) ?? FaceOf(one.contextId, one.context),
                        Amount = amount,
                        Tip = value.Kind == PcReportKind.Time || value.Kind == PcReportKind.Change ? Reasons(value, one, 1) : null,
                    });
                }
            }
            Sort(parts);
            return parts;
        }

        /// <summary>Where the whole colony's amount comes from, line by line; averaged like the value itself.</summary>
        public static string Reasons(PcReportValue value, ReportManager.ReportEntry entry) =>
            entry == null ? null : Reasons(value, entry, value.Kind == PcReportKind.Time ? Sharing(entry) : 1);

        private static string Reasons(PcReportValue value, ReportManager.ReportEntry entry, int sharing)
        {
            Collect(entry);
            List<PcReportPart> parts = new List<PcReportPart>();
            foreach (ReportManager.ReportEntry.Note note in notes)
            {
                if (note.value != 0f)
                {
                    parts.Add(new PcReportPart { Name = UI.StripLinkFormatting(note.note), Amount = note.value / sharing });
                }
            }
            parts.Sort((a, b) => Mathf.Abs(b.Amount).CompareTo(Mathf.Abs(a.Amount)));
            return parts.Count > 0 ? Lines(value, parts) : null;
        }

        private static string Lines(PcReportValue value, List<PcReportPart> parts)
        {
            StringBuilder lines = new StringBuilder();
            for (int i = 0; i < parts.Count && i < TipLines; i++)
            {
                lines.Append(i > 0 ? "\n" : string.Empty)
                    .Append(string.Format(UI.ENDOFDAYREPORT.NOTES.NOTE_ENTRY_LINE_ITEM, parts[i].Name, value.Text(parts[i].Amount)));
            }
            return lines.ToString();
        }

        private static void Sort(List<PcReportPart> parts) => parts.Sort((a, b) => b.Amount.CompareTo(a.Amount));

        // ---- Pictures ----

        /// <summary>The picture of the first thing a note links to.</summary>
        private static Sprite IconOf(string text)
        {
            Match link = Link.Match(text);
            if (!link.Success)
            {
                return null;
            }
            if (byLink == null)
            {
                byLink = new Dictionary<string, GameObject>();
                foreach (KPrefabID prefab in Assets.Prefabs)
                {
                    string id = LinkId(prefab.PrefabTag.Name);
                    if (!byLink.ContainsKey(id))
                    {
                        byLink[id] = prefab.gameObject;
                    }
                }
            }
            return byLink.TryGetValue(LinkId(link.Groups[1].Value), out GameObject found) && found != null ? Def.GetUISprite(found).first : null;
        }

        private static string LinkId(string id) => id.Replace("_", string.Empty).ToUpperInvariant();

        private static Sprite FaceOf(int id, string name)
        {
            foreach (MinionIdentity who in Components.LiveMinionIdentities.Items)
            {
                if (who != null && (id != 0 ? who.GetComponent<KPrefabID>().InstanceID == id : who.GetProperName() == name))
                {
                    return PcPlaces.Face(who);
                }
            }
            return null;
        }

        public static void Forget() => byLink = null;
    }
}
