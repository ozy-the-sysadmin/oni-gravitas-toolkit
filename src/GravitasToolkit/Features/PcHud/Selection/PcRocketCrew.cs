using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GravitasToolkit.Features;
using OniKit.Ui;
using STRINGS;
using UnityEngine;

namespace GravitasToolkit.Features.PcHud
{
    /// <summary>
    /// A rocket's crew on the card: who is in it, the others to choose from behind a line, who may enter now, and whether the
    /// buildings inside work on the ground (the game's AssignPilotAndCrew, SummonCrew and RocketRestriction side screens).
    /// </summary>
    internal static class PcRocketCrew
    {
        private const int SearchFrom = 9;

        private struct Person
        {
            public MinionAssignablesProxy Who;
            public string Name;
            public bool Pilot, Near, Member;
        }

        /// <summary>Those on other asteroids are listed.</summary>
        private static bool far;

        private static PcTheme T => PcTheme.Current;

        public static void Reset() => far = false;

        public static bool Draw(PcPage page, SideScreenContent screen, System.Action redraw)
        {
            switch (screen)
            {
                case AssignPilotAndCrewSideScreen crew: DrawCrew(page, crew.craftModuleInterface, redraw); return true;
                case SummonCrewSideScreen _:
                    // Part of the crew's list.
                    return PcSettings.Screens().Any(one => one is AssignPilotAndCrewSideScreen);
                case RocketRestrictionSideScreen rules: DrawRestriction(page, rules); return true;
                default: return false;
            }
        }

        public static int Shape(SideScreenContent screen)
        {
            switch (screen)
            {
                case AssignPilotAndCrewSideScreen crew: return ShapeOf(crew.craftModuleInterface);
                case SummonCrewSideScreen summon:
                    PassengerRocketModule cabin = summon.craftModuleInterface.GetPassengerModule();
                    return cabin == null ? 0 : cabin.GetCrewCount() * 2 + (int)cabin.PassengersRequested;
                case RocketRestrictionSideScreen rules: return rules.controlStation != null && rules.controlStation.IsLogicInputConnected() ? 1 : 2;
                default: return 0;
            }
        }

        private static int ShapeOf(CraftModuleInterface craft)
        {
            int n = craft.GetRobotPilotModule() != null ? 1 : 0;
            PassengerRocketModule cabin = craft.GetPassengerModule();
            if (cabin == null)
            {
                return n;
            }
            foreach (Person one in People(cabin))
            {
                n = (n * 31 + one.Name.GetHashCode()) * 31 + (one.Pilot ? 1 : 0) + (one.Near ? 2 : 0) + (one.Member ? 4 : 0);
            }
            return n;
        }

        /// <summary>Everyone, those on the rocket's asteroid first, then the pilots.</summary>
        private static List<Person> People(PassengerRocketModule cabin)
        {
            AssignmentGroupController group = cabin.GetComponent<AssignmentGroupController>();
            ClustercraftInteriorDoor door = cabin.GetComponent<ClustercraftExteriorDoor>().GetInteriorDoor();
            WorldContainer inside = door != null ? door.GetMyWorld() : cabin.GetMyWorld();
            List<Person> people = new List<Person>();
            foreach (MinionAssignablesProxy who in Components.MinionAssignablesProxy.Items)
            {
                GameObject body = who != null && who.target != null && !who.target.IsNull() ? who.GetTargetGameObject() : null;
                WorldContainer world = body != null && !body.HasTag(GameTags.Dead) ? body.GetMyWorld() : null;
                if (world != null)
                {
                    people.Add(new Person
                    {
                        Who = who,
                        Name = who.GetProperName(),
                        Pilot = body.TryGetComponent(out MinionResume skills) && skills.HasPerk(Db.Get().SkillPerks.CanUseRocketControlStation),
                        Near = inside != null && world.ParentWorldId == inside.ParentWorldId,
                        Member = group.CheckMinionIsMember(who),
                    });
                }
            }
            return people.OrderByDescending(one => one.Near).ThenByDescending(one => one.Pilot).ThenBy(one => one.Name, StringComparer.CurrentCulture).ToList();
        }

        private static void DrawCrew(PcPage page, CraftModuleInterface craft, System.Action redraw)
        {
            PassengerRocketModule cabin = craft.GetPassengerModule();
            bool robot = craft.GetRobotPilotModule() != null;
            List<Person> people = cabin != null ? People(cabin) : new List<Person>();
            List<Person> members = people.Where(one => one.Member).ToList();
            bool pilot = members.Exists(one => one.Pilot);
            string warning = robot || pilot ? null : members.Count == 0 ? (string)PcRocketText.NobodyChosen : PcRocketText.NobodyPilots;
            string names = robot && members.Count == 0 ? PcRocketText.RoboPilot : string.Join(", ", members.Select(one => one.Name));
            string value = members.Count > 2 || names.Length > 24 ? string.Format(PcRocketText.CrewCount, members.Count) : names;
            Func<string> state = () => warning ?? Aboard(cabin);
            RectTransform row = PcSettingsRockets.Line(page, cabin != null ? "crew" : null, PcGlyphs.People, T.T2, PcStarmapText.Crew, state, () => value, redraw, warning != null ? T.Att : T.T2);
            PcKit.Tip(row.gameObject, warning != null ? (string)UI.UISIDESCREENS.SUMMON_CREW_SIDESCREEN.INFO_LABEL_TOOLTIP_NO_CREW_FOUND : cabin == null ? (string)UI.UISIDESCREENS.PILOT_AND_CREW_SIDESCREEN.EDIT_CREW_BUTTON_DISABLED_TOOLTIP : null);
            PcSideCard.Offer("crew", PcStarmapText.Crew, state, side =>
            {
                side.Space(8f);
                DrawSummon(side, redraw);
                if (robot)
                {
                    side.Thing(Assets.GetSprite(AssignPilotAndCrewSideScreen.ROBOPILOT_SPRITE_NAME), null, PcRocketText.RoboPilot, null, () => Small(pilot ? PcRocketText.CoPilot : PcRocketText.Pilot), null, () => T.T2);
                }
                DrawPeople(side, cabin, people, redraw);
            });
        }

        private static string Aboard(PassengerRocketModule cabin)
        {
            if (cabin == null || cabin.GetCrewCount() == 0)
            {
                return string.Empty;
            }
            Tuple<int, int> boarded = cabin.GetCrewBoardedFraction();
            return string.Format(cabin.PassengersRequested == PassengerRocketModule.RequestCrewState.Request ? PcRocketText.CrewOnly : PcRocketText.CrewAboard, boarded.first, boarded.second);
        }

        /// <summary>Everyone with a tick box, the crew first, those on other asteroids folded.</summary>
        private static void DrawPeople(PcPage page, PassengerRocketModule cabin, List<Person> people, System.Action redraw)
        {
            string search = people.Count >= SearchFrom ? PcSettings.DrawSearch(page, PcSelectionText.FindDuplicant, 0f, redraw) : string.Empty;
            List<Person> shown = search.Length > 0 ? people.Where(one => DuplicantListSearch.Matches(one.Name, search)).ToList() : people;
            if (shown.Count == 0)
            {
                page.Paragraph(PcSelectionText.NoDuplicant, T.T2);
            }
            foreach (Person one in shown.Where(one => one.Near || one.Member).OrderByDescending(one => one.Member))
            {
                DrawPerson(page, cabin, one, redraw);
            }
            List<Person> away = shown.Where(one => !one.Near && !one.Member).ToList();
            if (away.Count > 0 && search.Length == 0)
            {
                string count = away.Count.ToString(CultureInfo.CurrentCulture);
                PcSettingsRockets.Opener(page, PcSelectionText.OtherAsteroids, () => count, far, () =>
                {
                    far = !far;
                    redraw();
                });
            }
            foreach (Person one in away.Where(one => far || search.Length > 0))
            {
                DrawPerson(page, cabin, one, redraw);
            }
        }

        private static void DrawPerson(PcPage page, PassengerRocketModule cabin, Person one, System.Action redraw)
        {
            string tip = one.Member ? UI.UISIDESCREENS.ASSIGNMENTGROUPCONTROLLER.TOOLTIPS.UNASSIGN : UI.UISIDESCREENS.ASSIGNMENTGROUPCONTROLLER.TOOLTIPS.ASSIGN;
            page.Thing(PcAssign.Face(one.Who), null, one.Name, null, () => Small(Note(cabin, one)), null, () => T.T2, () =>
            {
                cabin.GetComponent<AssignmentGroupController>().SetMember(one.Who, !one.Member);
                redraw();
            }, choice: one.Member, dim: !one.Near, tip: one.Near ? tip : tip + "\n\n" + UI.UISIDESCREENS.ASSIGNMENTGROUPCONTROLLER.TOOLTIPS.DIFFERENT_WORLD);
        }

        private static string Note(PassengerRocketModule cabin, Person one)
        {
            GameObject body = one.Who != null && one.Who.target != null && !one.Who.target.IsNull() ? one.Who.GetTargetGameObject() : null;
            bool aboard = one.Member && body != null && cabin != null && cabin.TryGetComponent(out ClustercraftExteriorDoor door) && door.HasTargetWorld() && body.GetMyWorld() == door.GetTargetWorld();
            return one.Pilot ? aboard ? PcRocketText.PilotAboard : PcRocketText.Pilot : aboard ? PcRocketText.Aboard : one.Near ? string.Empty : (string)PcSelectionText.OtherAsteroid;
        }

        private static string Small(string text) => "<size=14.5>" + text + "</size>";

        /// <summary>Calls the crew aboard and keeps the others out, or lets everyone in again. Nothing without a crew.</summary>
        private static void DrawSummon(PcPage page, System.Action redraw)
        {
            SummonCrewSideScreen screen = PcSettings.Screens().OfType<SummonCrewSideScreen>().FirstOrDefault();
            PassengerRocketModule cabin = screen != null ? screen.craftModuleInterface.GetPassengerModule() : null;
            if (cabin == null || cabin.GetCrewCount() == 0)
            {
                return;
            }
            // Writes the game's words and tooltips for the state it is in now.
            screen.Refresh();
            bool only = cabin.PassengersRequested == PassengerRocketModule.RequestCrewState.Request;
            PcButton button = page.Button(only ? PcRocketText.LetEveryoneIn : PcRocketText.SummonCrew, null, screen.button.isInteractable, () =>
            {
                PcSettingsRockets.Press(screen.button);
                redraw();
            });
            PcMirror.Tip(button.gameObject, screen.buttonTooltip);
            page.Space(4f);
        }

        private static void DrawRestriction(PcPage page, RocketRestrictionSideScreen screen)
        {
            RocketControlStation station = screen.controlStation;
            page.Section(PcRocketText.BuildingsInside);
            if (station.IsLogicInputConnected())
            {
                PcKit.Tip(page.Row(UI.UISIDESCREENS.ROCKETRESTRICTIONSIDESCREEN.AUTOMATION, null).gameObject, UI.UISIDESCREENS.ROCKETRESTRICTIONSIDESCREEN.AUTOMATION_TOOLTIP);
                return;
            }
            page.Choice(new string[] { PcRocketText.WorkAlways, PcRocketText.WorkInFlight }, () => station != null && station.RestrictWhenGrounded ? 1 : 0, i =>
            {
                if (i == 0)
                {
                    screen.ClickNone();
                }
                else
                {
                    screen.ClickSpace();
                }
            }, 16f, new string[] { UI.UISIDESCREENS.ROCKETRESTRICTIONSIDESCREEN.NONE_RESTRICTION_BUTTON_TOOLTIP, UI.UISIDESCREENS.ROCKETRESTRICTIONSIDESCREEN.GROUNDED_RESTRICTION_BUTTON_TOOLTIP });
        }
    }
}
