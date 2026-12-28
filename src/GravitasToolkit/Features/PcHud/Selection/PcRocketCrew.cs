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

        /// <summary>Those who can be added are listed; so are those on other asteroids.</summary>
        private static bool choosing, far;

        private static PcTheme T => PcTheme.Current;

        public static void Reset() => choosing = far = false;

        public static bool Draw(PcPage page, SideScreenContent screen, System.Action redraw)
        {
            switch (screen)
            {
                case AssignPilotAndCrewSideScreen crew: DrawCrew(page, crew.craftModuleInterface, redraw); return true;
                case SummonCrewSideScreen summon: DrawAccess(page, summon, redraw); return true;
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
            page.Section(PcStarmapText.Crew);
            if (!robot && !pilot)
            {
                RectTransform row = PcSettingsRockets.Attention(page, members.Count == 0 ? PcRocketText.NobodyChosen : PcRocketText.NobodyPilots, T.Att);
                PcKit.Tip(row.gameObject, UI.UISIDESCREENS.SUMMON_CREW_SIDESCREEN.INFO_LABEL_TOOLTIP_NO_CREW_FOUND);
            }
            if (robot)
            {
                // Without a cabin nobody can be chosen, and the game says why.
                RectTransform row = page.Thing(Assets.GetSprite(AssignPilotAndCrewSideScreen.ROBOPILOT_SPRITE_NAME), null, PcRocketText.RoboPilot, null, () => Small(pilot ? PcRocketText.CoPilot : PcRocketText.Pilot), null, () => T.T2);
                PcKit.Tip(row.gameObject, cabin == null ? UI.UISIDESCREENS.PILOT_AND_CREW_SIDESCREEN.EDIT_CREW_BUTTON_DISABLED_TOOLTIP : UI.UISIDESCREENS.SUMMON_CREW_SIDESCREEN.INFO_LABEL_TOOLTIP_NO_CREW_NEEDED);
            }
            if (cabin == null)
            {
                return;
            }
            foreach (Person one in members)
            {
                DrawPerson(page, cabin, one, redraw);
            }
            PcSettingsRockets.Opener(page, PcRocketText.ChooseCrew, null, choosing, () =>
            {
                choosing = !choosing;
                redraw();
            });
            if (choosing)
            {
                DrawOthers(page, cabin, people.Where(one => !one.Member).ToList(), redraw);
            }
        }

        private static void DrawOthers(PcPage page, PassengerRocketModule cabin, List<Person> others, System.Action redraw)
        {
            string search = others.Count >= SearchFrom ? PcSettings.DrawSearch(page, PcSelectionText.FindDuplicant, 0f, redraw) : string.Empty;
            List<Person> shown = search.Length > 0 ? others.Where(one => DuplicantListSearch.Matches(one.Name, search)).ToList() : others;
            if (shown.Count == 0)
            {
                page.Paragraph(PcSelectionText.NoDuplicant, T.T2);
            }
            foreach (Person one in shown.Where(one => one.Near))
            {
                DrawPerson(page, cabin, one, redraw);
            }
            List<Person> away = shown.Where(one => !one.Near).ToList();
            if (away.Count == 0)
            {
                return;
            }
            if (search.Length == 0)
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
            }, choice: one.Member, several: true, dim: !one.Near, tip: one.Near ? tip : tip + "\n\n" + UI.UISIDESCREENS.ASSIGNMENTGROUPCONTROLLER.TOOLTIPS.DIFFERENT_WORLD);
        }

        private static string Note(PassengerRocketModule cabin, Person one)
        {
            GameObject body = one.Who != null && one.Who.target != null && !one.Who.target.IsNull() ? one.Who.GetTargetGameObject() : null;
            bool aboard = one.Member && body != null && cabin != null && cabin.TryGetComponent(out ClustercraftExteriorDoor door) && door.HasTargetWorld() && body.GetMyWorld() == door.GetTargetWorld();
            return one.Pilot ? aboard ? PcRocketText.PilotAboard : PcRocketText.Pilot : aboard ? PcRocketText.Aboard : one.Near ? string.Empty : (string)PcSelectionText.OtherAsteroid;
        }

        private static string Small(string text) => "<size=14.5>" + text + "</size>";

        /// <summary>Nothing to set without a crew: the part above says so.</summary>
        private static void DrawAccess(PcPage page, SummonCrewSideScreen screen, System.Action redraw)
        {
            PassengerRocketModule cabin = screen.craftModuleInterface.GetPassengerModule();
            if (cabin == null || cabin.GetCrewCount() == 0)
            {
                return;
            }
            // Writes the game's words and tooltips for the state it is in now.
            screen.Refresh();
            bool only = cabin.PassengersRequested == PassengerRocketModule.RequestCrewState.Request;
            RectTransform row = page.Row(PcRocketText.Access, () =>
            {
                if (!only || cabin == null)
                {
                    return PcRocketText.AccessAll;
                }
                Tuple<int, int> boarded = cabin.GetCrewBoardedFraction();
                return string.Format(PcRocketText.AccessCrew, boarded.first, boarded.second);
            });
            PcMirror.Tip(row.gameObject, screen.infoLabelTooltip);
            page.Space(4f);
            PcButton button = page.Button(only ? PcRocketText.LetEveryoneIn : PcRocketText.SummonCrew, null, screen.button.isInteractable, () =>
            {
                PcSettingsRockets.Press(screen.button);
                redraw();
            });
            PcMirror.Tip(button.gameObject, screen.buttonTooltip);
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
