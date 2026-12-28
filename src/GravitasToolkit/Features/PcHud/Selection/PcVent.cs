using System;
using System.Collections.Generic;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>The Overview of a vent, geyser or volcano: what it erupts, how long, and what that makes on average. The game's lines are under Details.</summary>
    internal static class PcVent
    {
        /// <summary>Statuses the word under the name says.</summary>
        private static readonly HashSet<string> ownStates = new HashSet<string> { "SpoutDormant", "SpoutIdle", "SpoutPressureBuilding", "Studied" };

        private static PcTheme T => PcTheme.Current;

        public static bool Serves(GameObject target) => target.TryGetComponent(out Geyser geyser) && geyser.configuration != null;

        public static bool Tells(StatusItem item) => ownStates.Contains(item.Id);

        private static bool Studied(GameObject target) => !target.TryGetComponent(out Studyable study) || study.Studied;

        public static int Shape(GameObject target) => Studied(target) ? 1 : 0;

        public static string State(GameObject target, out Color colour)
        {
            colour = T.T2;
            if (target == null || !target.TryGetComponent(out Geyser geyser) || geyser.smi == null)
            {
                return string.Empty;
            }
            bool dormant = geyser.smi.IsInsideState(geyser.smi.sm.dormant), known = Studied(target);
            colour = dormant ? T.T2 : T.Good;
            if (!known)
            {
                return dormant ? PcSelectionText.Dormant : PcSelectionText.Active;
            }
            return string.Format(dormant ? PcSelectionText.DormantFor : PcSelectionText.ActiveFor, Cycles(dormant ? geyser.RemainingDormantTime() : geyser.RemainingActiveTime()));
        }

        public static void Draw(PcPage page, GameObject target)
        {
            Geyser geyser = target.GetComponent<Geyser>();
            GeyserConfigurator.GeyserInstanceConfiguration of = geyser.configuration;
            Element element = ElementLoader.FindElementByHash(of.GetElement());
            Tuple<Sprite, Color> picture = Def.GetUISprite(element);
            Sprite clock = PcDetails.Clock;
            byte germ = of.GetDiseaseIdx();

            page.Section(PcSelectionText.Erupts);
            page.Thing(picture?.first, picture?.second, UiText.Plain(element.name), () =>
            {
                string temperature = GameUtil.GetFormattedTemperature(of.GetTemperature());
                return germ == byte.MaxValue ? temperature : string.Format(PcSelectionText.Subtitle, temperature, UiText.Plain(Db.Get().Diseases[germ].Name));
            }, () => PcDetails.PerSecond(of.GetEmitRate()));
            page.Thing(clock, T.T0, PcSelectionText.Eruption, () => string.Format(PcSelectionText.EachTime, GameUtil.GetFormattedMass(of.GetEmitRate() * of.GetOnDuration())),
                () => Every(of.GetOnDuration().ToString("0"), of.GetIterationLength().ToString("0") + " " + STRINGS.UI.UNITSUFFIXES.SECOND.ToString().Trim()));

            page.Section(PcSelectionText.OnAverage);
            Func<string> active = () => PcDetails.PerCycle(of.GetEmitRate() * of.GetOnDuration() / of.GetIterationLength());
            if (Studied(target))
            {
                page.Thing(picture?.first, picture?.second, PcSelectionText.AllTheTime, () => string.Format(PcSelectionText.WhileActiveValue, active()), () => PcDetails.PerCycle(of.GetAverageEmission()));
                page.Thing(clock, T.T0, PcSelectionText.ActivePeriod, null, () => Every((of.GetYearOnDuration() / 600f).ToString("0"), Cycles(of.GetYearLength())));
            }
            else
            {
                page.Thing(picture?.first, picture?.second, PcSelectionText.WhileActive, null, active);
                page.Thing(clock, T.T0, PcSelectionText.ActivePeriod, null, () => PcSelectionText.AfterAnalysis, null, () => T.T2);
            }
        }

        private static string Cycles(float seconds)
        {
            int cycles = Mathf.Max(1, Mathf.RoundToInt(seconds / 600f));
            return cycles == 1 ? (string)PcSelectionText.OneCycle : string.Format(PcSelectionText.Cycles, cycles);
        }

        private static string Every(string part, string whole) => PcDetails.Dim(part, string.Format(PcSelectionText.EveryTime, whole));
    }
}
