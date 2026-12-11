namespace GravitasToolkit.Features.Space
{
    /// <summary>Player-facing texts of Space discoveries (signals, derelicts, cryo pods, their events).</summary>
    internal static class SpaceDiscoveriesText
    {
        // ---- Starmap ----------------------------------------------------------------------------------
        public static LocString SignalName = "Unknown signal";
        public static LocString SignalDesc = "Something out here answers our scans. Send a rocket to see what it is.";
        public static LocString DerelictName = "Derelict Gravitas ship";
        public static LocString DerelictDesc = "A Gravitas ship, dark and drifting. Its hatch is shut.";
        public static LocString CryoPodName = "Drifting cryo pod";
        public static LocString CryoPodDesc = "A sealed cryo pod. Someone is asleep inside.";
        /// <summary>{0}: the discovery's name.</summary>
        public static LocString ExploredFormat = "{0} (explored)";
        public static LocString ExploredDesc = "Nothing more to find here.";
        public static LocString OpenEvent = "Open event";
        public static LocString OpenEventTooltip = "Needs a rocket with a Duplicant aboard, stopped at this hex.";

        // ---- Notices ----------------------------------------------------------------------------------
        public static LocString SignalNotice = "Unknown signal found";
        public static LocString SignalNoticeTooltip = "A rocket can go and see what it is. Click to show it on the starmap.";
        /// <summary>{0}: the discovery's name.</summary>
        public static LocString IdentifiedNoticeFormat = "Signal identified: {0}";
        public static LocString IdentifiedNoticeTooltip = "A crewed rocket stopped there can explore it. Click to show it on the starmap.";

        // ---- Events -----------------------------------------------------------------------------------
        public static LocString DerelictTitle = "Derelict Gravitas ship";
        public static LocString DerelictFlavour = "Gravitas markings, scorched hull plates and a hatch sealed from the inside. The crew is long gone, but the hold may not be empty.";
        public static LocString CryoTitle = "Drifting cryo pod";
        public static LocString CryoFlavour = "A Gravitas cryo pod, still powered after all this time. Through the frosted glass, a sleeper breathes very slowly.";
        public static LocString OpenHatch = "Open the hatch";
        public static LocString WakeSleeper = "Wake the sleeper";
        /// <summary>{0}: the trait, {1}: the Duplicant.</summary>
        public static LocString GiveTraitFormat = "{0} for {1}";
        public static LocString NoOneForTrait = "Open the hatch";
        /// <summary>A line of the event. {0}: what is needed.</summary>
        public static LocString NeedsFormat = "Needs: {0}";
        public static LocString Met = "ready";
        /// <summary>{0}: mass, {1}: material.</summary>
        public static LocString BringFormat = "{0} of {1} in a cargo bay";
        /// <summary>{0}: mass aboard.</summary>
        public static LocString AboardFormat = "aboard: {0}";
        /// <summary>{0}: the skill.</summary>
        public static LocString SkillFormat = "a Duplicant aboard who knows {0}";
        /// <summary>{0}: cycles.</summary>
        public static LocString ParkFormat = "a rocket parked here for {0} cycles";
        /// <summary>{0}: cycles so far.</summary>
        public static LocString ParkedSoFarFormat = "so far: {0:0.0}";
        /// <summary>Tooltip of an option that cannot be taken yet. {0}: mass missing, {1}: material.</summary>
        public static LocString MissingBringFormat = "Bring {0} more {1} in this rocket's cargo bays.";
        /// <summary>{0}: the skill.</summary>
        public static LocString MissingSkillFormat = "No one aboard knows {0}.";
        /// <summary>{0}: cycles.</summary>
        public static LocString MissingParkFormat = "Stay parked here {0:0.0} more cycles.";
        public static LocString LeaveHint = "You can leave and come back at any time.";
        /// <summary>The trait reward line. {0}: the trait, {1}: what it does.</summary>
        public static LocString TraitRewardFormat = "One Duplicant aboard can gain {0}: {1}";

        // ---- Rewards ----------------------------------------------------------------------------------
        public static LocString ExploredTitle = "Derelict explored";
        public static LocString WokenTitle = "The sleeper wakes";
        /// <summary>{0}: the items, {1}: the hex.</summary>
        public static LocString ItemsLeftFormat = "Left in this hex for the cargo bays: {0}.";
        public static LocString FlightLogFound = "A flight log: two more signals are marked on the starmap.";
        public static LocString FlightLogEmpty = "A flight log, but every place it names is known already.";
        /// <summary>{0}: the Duplicant, {1}: the trait.</summary>
        public static LocString TraitGainedFormat = "{0} gained {1}.";
        /// <summary>{0}: the bonus, {1}: what it does.</summary>
        public static LocString BonusGainedFormat = "Colony bonus: {0}. {1}";
        /// <summary>{0}: the waker, {1}: the newcomer.</summary>
        public static LocString WokenFormat = "{0} opens the pod. {1} blinks, shivers and asks what year it is. {1} joins the crew and the colony.";
        public static LocString ItemSeparator = ", ";
        /// <summary>{0}: count, {1}: item name.</summary>
        public static LocString CountFormat = "{0} {1}";
    }
}
