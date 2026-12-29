using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OniKit.Ui;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// Launching a rocket on the card: the button, how far it is, and what the launch depends on, the unmet first (the
    /// game's LaunchButton side screen, and CommandModule for the base game's rockets).
    /// </summary>
    internal static class PcRocketLaunch
    {
        private struct Check
        {
            public ProcessCondition Condition;
            public ProcessCondition.Status Status;

            /// <summary>It keeps the rocket from being launched; boarding does not, the launch calls the crew.</summary>
            public bool Blocks;
        }

        private static readonly ProcessCondition.ProcessConditionType[] kinds =
        {
            ProcessCondition.ProcessConditionType.RocketFlight, ProcessCondition.ProcessConditionType.RocketPrep,
            ProcessCondition.ProcessConditionType.RocketStorage, ProcessCondition.ProcessConditionType.RocketBoard,
        };

        private static PcTheme T => PcTheme.Current;

        public static bool Draw(PcPage page, SideScreenContent screen, System.Action redraw)
        {
            switch (screen)
            {
                case LaunchButtonSideScreen launch: DrawLaunch(page, launch, redraw); return true;
                case CommandModuleSideScreen command: DrawCommand(page, command, redraw); return true;
                default: return false;
            }
        }

        public static int Shape(SideScreenContent screen)
        {
            switch (screen)
            {
                case LaunchButtonSideScreen launch:
                    return launch.rocketModule == null || launch.selectedPad == null ? 1
                        : ShapeOf(Checks(launch.rocketModule.CraftInterface)) * 31 + PcSettingsRockets.ButtonText(launch.launchButton).GetHashCode() + (launch.launchButton.isInteractable ? 1 : 0);
                case CommandModuleSideScreen command: return ShapeOf(Checks(command)) * 2 + (ManagementMenu.StarmapAvailable() ? 1 : 0);
                default: return 0;
            }
        }

        private static void DrawLaunch(PcPage page, LaunchButtonSideScreen screen, System.Action redraw)
        {
            if (screen.rocketModule == null || screen.selectedPad == null)
            {
                return;
            }
            // The game writes its button once a second only.
            screen.Refresh();
            CraftModuleInterface craft = screen.rocketModule.CraftInterface;
            page.Section(PcRocketText.Launch, () => State(screen));
            KButton game = screen.launchButton;
            PcButton button = page.Button(PcSettingsRockets.ButtonText(game), null, game.isInteractable, () =>
            {
                PcSettingsRockets.Press(game);
                redraw();
            }, !craft.IsLaunchRequested());
            PcMirror.Tip(button.gameObject, game.GetComponentInChildren<ToolTip>(true));
            DrawChecks(page, Checks(craft), redraw);
        }

        /// <summary>
        /// How far the launch is. The game's own line stays at "Launch Checklist Incomplete" for every rocket with a cabin
        /// and no Robo-Pilot.
        /// </summary>
        private static string State(LaunchButtonSideScreen screen)
        {
            if (screen.rocketModule == null || screen.selectedPad == null)
            {
                return string.Empty;
            }
            CraftModuleInterface craft = screen.rocketModule.CraftInterface;
            if (!(screen.selectedPad.IsLogicInputConnected() ? craft.CheckReadyForAutomatedLaunchCommand() : craft.CheckPreppedForLaunch()))
            {
                return PcRocketText.NotReady;
            }
            if (!craft.IsLaunchRequested())
            {
                return craft.HasLaunchWarnings() ? PcRocketText.ReadyWarnings : PcRocketText.ReadyToLaunch;
            }
            PassengerRocketModule cabin = craft.GetPassengerModule();
            if (cabin != null)
            {
                bool robot = craft.GetRobotPilotModule() != null;
                if (!cabin.CheckPassengersBoarded(!robot) && !(robot && !cabin.HasCrewAssigned()))
                {
                    return PcRocketText.CrewBoarding;
                }
                if (cabin.CheckExtraPassengers())
                {
                    return PcRocketText.OthersLeaving;
                }
                WorldContainer inside = craft.GetInteriorWorld();
                RocketControlStation station = inside != null ? Components.RocketControlStations.GetWorldItems(inside.id).FirstOrDefault() : null;
                if (!robot && (station == null || station.GetComponent<RocketControlStationLaunchWorkable>().worker == null))
                {
                    return PcRocketText.WaitingPilot;
                }
            }
            return craft.HasTag(GameTags.RocketNotOnGround) ? PcRocketText.TakingOff : PcRocketText.CountingDown;
        }

        /// <summary>What the launch depends on: as in the game one line of each kind, but the one that is worst off.</summary>
        private static List<Check> Checks(CraftModuleInterface craft)
        {
            List<Check> checks = new List<Check>();
            foreach (ProcessCondition.ProcessConditionType kind in kinds)
            {
                using (ProcessCondition.ListPool.Get(out List<ProcessCondition> conditions))
                {
                    craft.PopulateConditionSet(kind, conditions);
                    List<Check> own = Evaluate(conditions, kind != ProcessCondition.ProcessConditionType.RocketBoard);
                    checks.AddRange(own.Where((one, i) => one.Condition is RequireAttachedComponent || own.FindIndex(other => other.Condition.GetType() == one.Condition.GetType()) == i));
                }
            }
            return Sorted(checks);
        }

        /// <summary>The base game's rocket.</summary>
        private static List<Check> Checks(CommandModuleSideScreen screen)
        {
            return Evaluate(screen.target.GetLaunchConditionList().Where(one => one.GetParentCondition() == null || one.GetParentCondition().EvaluateCondition() != ProcessCondition.Status.Failure));
        }

        private static List<Check> Evaluate(IEnumerable<ProcessCondition> conditions, bool blocks = true)
        {
            return Sorted(conditions.Where(one => one.ShowInUI()).Select(one => new Check { Condition = one, Status = one.EvaluateCondition(), Blocks = blocks }));
        }

        private static List<Check> Sorted(IEnumerable<Check> checks) => checks.OrderBy(one => one.Status == ProcessCondition.Status.Ready ? 2 : one.Blocks && one.Status == ProcessCondition.Status.Failure ? 0 : 1).ToList();

        private static int ShapeOf(List<Check> checks)
        {
            int n = checks.Count;
            foreach (Check one in checks)
            {
                n = (n * 31 + (int)one.Status) * 31 + (one.Condition.GetStatusMessage(one.Status) ?? string.Empty).GetHashCode();
            }
            return n;
        }

        /// <summary>
        /// What keeps the rocket on the ground, but for what another line of the card already says; without that, what else
        /// is to be seen to. The whole list opens beside the card.
        /// </summary>
        private static void DrawChecks(PcPage page, List<Check> checks, System.Action redraw)
        {
            bool place = DlcManager.FeatureClusterSpaceEnabled() && PcSettings.Screens().Any(screen => screen is ClusterDestinationSideScreen);
            List<Check> unmet = Unmet(checks).ToList(), blocks = unmet.Where(one => one.Blocks && one.Status == ProcessCondition.Status.Failure).ToList();
            foreach (Check one in blocks.Count > 0 ? blocks.Where(one => !(place && one.Condition is ConditionDestinationReachable)) : unmet.Where(one => one.Blocks))
            {
                DrawUnmet(page, one);
            }
            string count = string.Format(PcSelectionText.OfTotal, checks.Count(one => one.Status == ProcessCondition.Status.Ready), checks.Count);
            PcSettingsRockets.Line(page, "checklist", UiGlyphs.Check, T.T2, PcRocketText.Checklist, null, () => count, redraw);
            PcSideCard.Offer("checklist", PcRocketText.Checklist, () => count, side => DrawAll(side, checks));
        }

        /// <summary>Two of the base game's conditions both say that no destination is selected.</summary>
        private static IEnumerable<Check> Unmet(List<Check> checks) => checks.Where(one => one.Status != ProcessCondition.Status.Ready).GroupBy(Unmet).Select(same => same.First());

        private static void DrawUnmet(PcPage page, Check one)
        {
            ConditionTip(PcSettingsRockets.Attention(page, Unmet(one), one.Blocks && one.Status == ProcessCondition.Status.Failure ? T.Bad : T.Att), one);
        }

        private static void DrawAll(PcPage page, List<Check> checks)
        {
            page.Space(8f);
            foreach (Check one in Unmet(checks))
            {
                DrawUnmet(page, one);
            }
            foreach (Check one in checks.Where(one => one.Status == ProcessCondition.Status.Ready))
            {
                RectTransform row = page.Row(UiText.Plain(one.Condition.GetStatusMessage(one.Status)), null, null, null, null, null, 22f, 0f, T.T2);
                PcKit.Icon(row, "Met", UiGlyphs.Check, -18f, (row.sizeDelta.y - 16f) / 2f, 16f, 16f, T.Good);
                ConditionTip(row, one);
            }
        }

        /// <summary>
        /// What is wrong. The game has one text for most conditions, met or not ("Nosecone", "Destination set"), beside a box
        /// that is ticked or not; without the box it needs its own.
        /// </summary>
        private static string Unmet(Check one)
        {
            string game = one.Condition.GetStatusMessage(one.Status);
            if (!(one.Condition is ConditionPilotOnBoard) && !(one.Condition is ConditionRobotPilotReady) && game != one.Condition.GetStatusMessage(ProcessCondition.Status.Ready))
            {
                return UiText.Plain(game);
            }
            switch (one.Condition)
            {
                case ConditionDestinationReachable destination:
                    return DlcManager.FeatureClusterSpaceEnabled() ? PcRocketText.DestinationNotSet
                        : destination.GetSpacecraftDestination() == null ? STRINGS.UI.STARMAP.LAUNCHCHECKLIST.NO_DESTINATION : PcRocketText.DestinationTooFar;
                case ConditionPilotOnBoard _: return one.Status == ProcessCondition.Status.Warning ? PcRocketText.CoPilotNotAboard : PcRocketText.PilotNotAboard;
                case ConditionRobotPilotReady _: return one.Status == ProcessCondition.Status.Warning ? PcRocketText.DataBanksOneWay : PcRocketText.DataBanksShort;
                case ConditionPassengersOnBoard _: return PcRocketText.CrewNotAboard;
                case ConditionNoExtraPassengers _: return PcRocketText.OthersAboard;
                case ConditionFlightPathIsClear _: return PcRocketText.PathBlocked;
                case ConditionAllModulesComplete _: return PcRocketText.UnderConstruction;
                case ConditionOnLaunchPad _: return PcRocketText.NoPlatform;
                case ConditionRocketHeight _: return PcRocketText.TooTall;
                case ConditionProperlyFueled _: return one.Status == ProcessCondition.Status.Warning ? PcRocketText.FuelOneWay : PcRocketText.FuelShort;
                case ConditionSufficientOxidizer _: return one.Status == ProcessCondition.Status.Warning ? PcRocketText.OxidizerOneWay : PcRocketText.OxidizerShort;
                case LoadingCompleteCondition _: return PcRocketText.CargoNotFull;
                case TransferCargoCompleteCondition _: return PcRocketText.CargoLoading;
                case InternalConstructionCompleteCondition _: return PcRocketText.LandersNotReady;
                case ConditionHasEngine _:
                case ConditionHasNosecone _:
                case ConditionHasControlStation _:
                case RequireAttachedComponent _: return string.Format(PcRocketText.PartMissing, UiText.Plain(game));
                default: return UiText.Plain(game);
            }
        }

        private static void ConditionTip(RectTransform row, Check one) => PcKit.Tip(row.gameObject, one.Condition.GetStatusTooltip(one.Status));

        private static void DrawCommand(PcPage page, CommandModuleSideScreen screen, System.Action redraw)
        {
            List<Check> checks = Checks(screen);
            page.Section(PcRocketText.Launch, () => checks.TrueForAll(one => one.Status == ProcessCondition.Status.Ready) ? PcRocketText.ReadyToLaunch : PcRocketText.NotReady);
            if (ManagementMenu.StarmapAvailable())
            {
                page.Button(PcStarmapText.Starmap, null, true, () => ManagementMenu.Instance.ToggleStarmap(), true);
            }
            DrawChecks(page, checks, redraw);
            if (screen.debugVictoryButton.gameObject.activeSelf)
            {
                page.Button(PcSettings.Calm(screen.debugVictoryButton.GetComponentInChildren<LocText>(true).text), null, true, () => screen.debugVictoryButton.onClick());
            }
        }
    }
}
