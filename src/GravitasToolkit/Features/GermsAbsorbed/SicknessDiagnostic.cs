using System;
using System.Collections.Generic;
using System.Text;
using GravitasToolkit.Core;
using Klei.AI;
using PeterHan.PLib.UI;
using UnityEngine;
using T = GravitasToolkit.Features.GermsAbsorbedText;

namespace GravitasToolkit.Features
{
    /// <summary>
    /// "Sickness" in the game's Diagnostics list: the number of Duplicants on the world sick with an illness that Germs
    /// Absorbed tracks or with Internal Contamination (not the game's own Radiation Sickness, which has its own diagnostic,
    /// nor Allergies or Sunburn). Opinion of the sickest: Concern (yellow) for a minor illness, Bad (red) for a major one or
    /// from stage 3, Duplicant threatening at stage 4; Internal Contamination by the game's radiation stage it is at
    /// (Concern, Bad from Extreme, threatening at Deadly), its line naming that stage. Tooltip: one line per illness, worst stage first (then major before minor, then by count), with its worst stage's name and, at stage 4, the shortest time
    /// left ("Slimelung: 1, Choking, 1.4 cycles"), then "Sick on waking" and "At risk" (from 75 % of a threshold; lines only, never an alert). A click selects
    /// the sick Duplicants in turn, worst first. Shown on alert only by default, as any new diagnostic.
    ///
    /// Evaluated with the game's diagnostics every 4 s in one pass over the world's Duplicants; the tooltip text is
    /// rebuilt only when a count, a worst stage or a countdown's tenth of a cycle changes. Added to every world while the
    /// feature is on (and taken off when it is turned off); the player's display choice stays in the save under
    /// <see cref="DiagnosticId"/>, unused without it.
    /// </summary>
    internal sealed class SicknessDiagnostic : ColonyDiagnostic
    {
        internal const string DiagnosticId = "GravitasToolkit.Sickness";
        private const string CriterionId = "CheckSick";
        private const string IconName = "GravitasToolkit_SicknessDiagnostic";
        private const string IconResource = "GravitasToolkit.Features.GermsAbsorbed.sickness_diagnostic.png";
        private const string FallbackIcon = "crew_state_sick";

        /// <summary>0 not tried, 1 loaded into the game's sprites, 2 failed.</summary>
        private static int iconState;

        private static readonly StringBuilder text = new StringBuilder();

        private readonly int[] counts;
        private readonly int[] worst;
        private readonly int[] shownCounts;
        private readonly int[] shownWorst;
        private readonly float[] countdown;
        private readonly int[] shownCountdown;
        private readonly int[] shownTenths;
        private int shownWaking = -1;
        private int shownAtRisk = -1;
        private int sick;
        private int shownValue = -1;
        private string valueText;
        private string message;
        private readonly List<AbsorbedGerm> lines = new List<AbsorbedGerm>();
        private readonly List<GameObject> clickThrough = new List<GameObject>();
        private readonly List<int> clickRank = new List<int>();

        public SicknessDiagnostic(int worldID)
            : base(worldID, T.DiagnosticName)
        {
            id = DiagnosticId;
            icon = Icon();
            presentationSetting = PresentationSetting.CurrentValue;
            int n = AbsorbedGermRules.All.Count;
            counts = new int[n];
            worst = new int[n];
            shownCounts = new int[n];
            shownWorst = new int[n];
            countdown = new float[n];
            shownCountdown = new int[n];
            shownTenths = new int[n];
            AddCriterion(CriterionId, new DiagnosticCriterion(T.DiagnosticCheckSick, CheckSick));
        }

        /// <summary>The number of sick Duplicants found by the last evaluation.</summary>
        internal int SickCount => sick;

        /// <summary>
        /// The row's value, set by <see cref="GermsAbsorbed"/> after the game's own row update: the game's value methods take
        /// its span-based string builder, which a mod built against .NET Framework 4.8 cannot override.
        /// </summary>
        internal string ValueText
        {
            get
            {
                if (valueText == null || shownValue != sick)
                {
                    shownValue = sick;
                    valueText = sick.ToString();
                }
                return valueText;
            }
        }

        private static DiagnosticResult.Opinion OpinionFor(AbsorbedGerm germ, int stage)
        {
            if (stage >= 4)
            {
                return DiagnosticResult.Opinion.DuplicantThreatening;
            }
            if (germ.Contaminant != null)
            {
                // Its stages are the game's radiation sickness: Bad from Extreme.
                return stage >= 3 ? DiagnosticResult.Opinion.Bad : DiagnosticResult.Opinion.Concern;
            }
            return stage >= 3 || germ.Severity > Sickness.Severity.Minor ? DiagnosticResult.Opinion.Bad : DiagnosticResult.Opinion.Concern;
        }

        private DiagnosticResult CheckSick()
        {
            DiagnosticResult result = new DiagnosticResult(DiagnosticResult.Opinion.Normal, "");
            List<MinionIdentity> minions = GetWorldMinions();
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            Array.Clear(counts, 0, counts.Length);
            Array.Clear(worst, 0, worst.Length);
            for (int i = 0; i < countdown.Length; i++)
            {
                countdown[i] = -1f;
            }
            clickThrough.Clear();
            clickRank.Clear();
            sick = 0;
            int waking = 0;
            int atRisk = 0;
            foreach (MinionIdentity minion in minions)
            {
                if (minion == null)
                {
                    continue;
                }
                Sicknesses sicknesses = minion.GetSicknesses();
                AbsorbedGerms absorbed = minion.GetComponent<AbsorbedGerms>();
                int rank = 0;
                bool wakesSick = false;
                bool risky = false;
                for (int i = 0; i < germs.Count; i++)
                {
                    AbsorbedGerm germ = germs[i];
                    if (germ.Contaminant != null)
                    {
                        if (absorbed != null && absorbed.Contaminated(germ))
                        {
                            int stage = absorbed.RadiationStage();
                            counts[i]++;
                            worst[i] = Math.Max(worst[i], stage);
                            DiagnosticResult.Opinion opinion = OpinionFor(germ, stage);
                            if (opinion < result.opinion)
                            {
                                result.opinion = opinion;
                            }
                            rank = Math.Max(rank, stage * 2 + 1);
                        }
                    }
                    else if (sicknesses != null && sicknesses.Has(germ.Sickness))
                    {
                        int stage = absorbed != null ? Math.Max(1, absorbed.Stage(germ)) : 1;
                        counts[i]++;
                        worst[i] = Math.Max(worst[i], stage);
                        float death = stage >= 4 ? absorbed.SecondsToDeath(germ) : -1f;
                        if (death >= 0f && (countdown[i] < 0f || death < countdown[i]))
                        {
                            countdown[i] = death;
                        }
                        // Stage 4 threatens the Duplicant only where the illness can kill.
                        DiagnosticResult.Opinion opinion = OpinionFor(germ, death >= 0f ? stage : Math.Min(stage, 3));
                        if (opinion < result.opinion)
                        {
                            result.opinion = opinion;
                        }
                        rank = Math.Max(rank, stage * 2 + (germ.Severity > Sickness.Severity.Minor ? 1 : 0));
                    }
                    else if (absorbed != null && absorbed.SickOnWaking(germ))
                    {
                        wakesSick = true;
                    }
                    else if (absorbed != null && absorbed.AtRisk(germ))
                    {
                        risky = true;
                    }
                }
                if (rank > 0)
                {
                    sick++;
                    int at = 0;
                    while (at < clickRank.Count && clickRank[at] >= rank)
                    {
                        at++;
                    }
                    clickRank.Insert(at, rank);
                    clickThrough.Insert(at, minion.gameObject);
                }
                if (wakesSick)
                {
                    waking++;
                }
                else if (risky && rank == 0)
                {
                    atRisk++;
                }
            }
            result.Message = minions.Count == 0 ? NO_MINIONS : Message(waking, atRisk);
            result.clickThroughObjects = clickThrough;
            return result;
        }

        /// <summary>The tooltip lines; rebuilt only when a count, a worst stage or a countdown changed.</summary>
        private string Message(int waking, int atRisk)
        {
            for (int i = 0; i < countdown.Length; i++)
            {
                shownTenths[i] = countdown[i] >= 0f ? Mathf.CeilToInt(countdown[i] / Constants.SECONDS_PER_CYCLE * 10f) : -1;
            }
            if (message != null && waking == shownWaking && atRisk == shownAtRisk && Same(counts, shownCounts) && Same(worst, shownWorst) && Same(shownTenths, shownCountdown))
            {
                return message;
            }
            Array.Copy(counts, shownCounts, counts.Length);
            Array.Copy(worst, shownWorst, worst.Length);
            Array.Copy(shownTenths, shownCountdown, shownTenths.Length);
            shownWaking = waking;
            shownAtRisk = atRisk;
            lines.Clear();
            List<AbsorbedGerm> germs = AbsorbedGermRules.All;
            for (int i = 0; i < germs.Count; i++)
            {
                if (counts[i] > 0)
                {
                    lines.Add(germs[i]);
                }
            }
            lines.Sort((a, b) => worst[a.Index] != worst[b.Index] ? worst[b.Index].CompareTo(worst[a.Index])
                : a.Severity != b.Severity ? b.Severity.CompareTo(a.Severity)
                : counts[a.Index] != counts[b.Index] ? counts[b.Index].CompareTo(counts[a.Index])
                : string.Compare(a.SicknessName, b.SicknessName, StringComparison.CurrentCulture));
            text.Clear();
            foreach (AbsorbedGerm germ in lines)
            {
                Line().AppendFormat(T.DiagnosticIllness, germ.SicknessName, counts[germ.Index]);
                string stage;
                if (germ.Contaminant != null)
                {
                    stage = AbsorbedGerms.RadiationStageName(worst[germ.Index]);
                }
                else
                {
                    IllnessStage illness = germ.Stages.Stage(worst[germ.Index]);
                    stage = illness != null ? (string)illness.Name : null;
                }
                if (stage != null)
                {
                    text.AppendFormat(T.DiagnosticStage, stage);
                }
                if (countdown[germ.Index] >= 0f)
                {
                    text.AppendFormat(T.DiagnosticCountdown, GameUtil.GetFormattedCycles(countdown[germ.Index]));
                }
            }
            if (waking > 0)
            {
                Line().AppendFormat(T.DiagnosticWaking, waking);
            }
            if (atRisk > 0)
            {
                Line().AppendFormat(T.DiagnosticAtRisk, atRisk);
            }
            if (text.Length == 0)
            {
                text.Append(T.DiagnosticNone);
            }
            message = text.ToString();
            return message;
        }

        private static StringBuilder Line() => text.Length > 0 ? text.Append('\n') : text;

        private static bool Same(int[] a, int[] b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>The shipped icon, put into the game's sprites once; the game's sick face if it cannot be loaded.</summary>
        private static string Icon()
        {
            if (iconState == 0)
            {
                iconState = 2;
                try
                {
                    Sprite sprite = PUIUtils.LoadSprite(typeof(SicknessDiagnostic).Assembly, IconResource);
                    sprite.name = IconName;
                    sprite.texture.name = IconName;
                    Assets.Sprites[new HashedString(IconName)] = sprite;
                    iconState = 1;
                }
                catch (Exception e)
                {
                    Log.WarnOnce("GermsAbsorbed.Icon", e);
                }
            }
            return iconState == 1 && Assets.GetSprite(IconName) != null ? IconName : FallbackIcon;
        }

        // ---- Registration ---------------------------------------------------------------------------

        /// <summary>Adds the diagnostic to a world, with the game's default display (alert only) when the save has none.</summary>
        internal static void AddTo(ColonyDiagnosticUtility utility, int worldID)
        {
            if (!utility.worldDiagnostics.TryGetValue(worldID, out List<ColonyDiagnostic> list))
            {
                return;
            }
            foreach (ColonyDiagnostic diagnostic in list)
            {
                if (diagnostic is SicknessDiagnostic)
                {
                    return;
                }
            }
            list.Add(new SicknessDiagnostic(worldID));
            if (utility.diagnosticDisplaySettings.TryGetValue(worldID, out Dictionary<string, ColonyDiagnosticUtility.DisplaySetting> display)
                && !display.ContainsKey(DiagnosticId))
            {
                display.Add(DiagnosticId, ColonyDiagnosticUtility.DisplaySetting.AlertOnly);
            }
            if (utility.diagnosticCriteriaDisabled.TryGetValue(worldID, out Dictionary<string, List<string>> criteria)
                && !criteria.ContainsKey(DiagnosticId))
            {
                criteria.Add(DiagnosticId, new List<string>());
            }
        }

        /// <summary>Turned on or off in a colony: every world gets or loses the diagnostic, and the sidebar and See All follow.</summary>
        internal static void SetInColony(bool on)
        {
            ColonyDiagnosticUtility utility = ColonyDiagnosticUtility.Instance;
            if (utility == null)
            {
                return;
            }
            if (on)
            {
                foreach (int worldID in new List<int>(utility.worldDiagnostics.Keys))
                {
                    AddTo(utility, worldID);
                }
            }
            else
            {
                foreach (List<ColonyDiagnostic> list in utility.worldDiagnostics.Values)
                {
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        if (list[i] is SicknessDiagnostic diagnostic)
                        {
                            diagnostic.OnCleanUp();
                            list.RemoveAt(i);
                        }
                    }
                }
                RemoveSeeAllRow();
            }
            ColonyDiagnosticScreen.Instance?.RefreshSingleWorld();
            AllDiagnosticsScreen.Instance?.Populate();
        }

        private static void RemoveSeeAllRow()
        {
            AllDiagnosticsScreen screen = AllDiagnosticsScreen.Instance;
            if (screen == null || !screen.diagnosticRows.TryGetValue(DiagnosticId, out GameObject row))
            {
                return;
            }
            screen.diagnosticRows.Remove(DiagnosticId);
            screen.criteriaRows.Remove(DiagnosticId);
            screen.currentlyDisplayedRows.Remove(DiagnosticId);
            screen.subrowContainerOpen.Remove(DiagnosticId);
            Util.KDestroyGameObject(row);
        }
    }
}
