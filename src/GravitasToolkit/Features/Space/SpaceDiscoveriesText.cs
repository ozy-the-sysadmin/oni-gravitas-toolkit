namespace GravitasToolkit.Features.Space
{
    /// <summary>Player-facing texts of Space discoveries (signals, derelicts, cryo pods, their events).</summary>
    internal static class SpaceDiscoveriesText
    {
        // ---- Starmap ----------------------------------------------------------------------------------
        public static LocString SignalName = "Unknown signal";
        public static LocString SignalDesc = "Something out here answers our scans. Send a rocket to see what it is.";
        public static LocString DerelictResearchShip = "Derelict research ship";
        public static LocString DerelictCargoTug = "Derelict cargo tug";
        public static LocString DerelictMiningDrone = "Derelict mining drone";
        public static LocString DerelictObservatory = "Derelict observatory";
        public static LocString DerelictCommsRelay = "Derelict comms relay";
        public static LocString DerelictFuelDepot = "Derelict fuel depot";
        public static LocString DerelictStationSection = "Derelict station section";
        public static LocString DerelictDesc = "Gravitas hardware, dark and drifting. Its hatch is shut.";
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
        public static LocString DerelictFlavour = "Gravitas markings, scorched hull plates and a hatch sealed tight. Whoever ran it is long gone, but its stores may not be empty.";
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
        /// <summary>{0}: a duration (<see cref="Cycles"/>).</summary>
        public static LocString ParkFormat = "a rocket parked here for {0}";
        /// <summary>{0}: cycles so far.</summary>
        public static LocString ParkedSoFarFormat = "so far: {0:0.0}";
        /// <summary>Tooltip of an option that cannot be taken yet. {0}: mass missing, {1}: material.</summary>
        public static LocString MissingBringFormat = "Bring {0} more {1} in this rocket's cargo bays.";
        /// <summary>{0}: the skill.</summary>
        public static LocString MissingSkillFormat = "No one aboard knows {0}.";
        /// <summary>{0}: a duration (<see cref="Cycles"/>).</summary>
        public static LocString MissingParkFormat = "Stay parked here for {0} more.";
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
        public static LocString CountFormat = "{1} x{0}";
        /// <summary>{0}: count, {1}: the item's name, singular or plural to match.</summary>
        public static LocString CountNameFormat = "{0} {1}";
        public static LocString OneCycle = "1 cycle";
        /// <summary>{0}: a number of cycles other than 1.</summary>
        public static LocString CyclesFormat = "{0} cycles";

        /// <summary>"1 cycle", "3 cycles", "0.4 cycles" (<paramref name="format"/> for the number).</summary>
        public static string Cycles(float cycles, string format = "0.#")
        {
            string number = cycles.ToString(format);
            return number == "1" ? (string)OneCycle : string.Format(CyclesFormat, number);
        }

        // ---- Anomalies, Gravitas stations and the vault ----------------------------------------------
        public static LocString AnomalyName = "Space anomaly";
        public static LocString AnomalyDesc = "Space folds strangely here. A rocket with a research module parked here can study it.";
        public static LocString VaultName = "Gravitas vault";
        public static LocString VaultDesc = "A sealed Gravitas vault, found with the stations' code fragments.";
        /// <summary>Study progress on the anomaly's panel. {0}: cycles so far, {1}: cycles needed.</summary>
        public static LocString StudiedFormat = "Studied: {0:0.0} / {1} cycles";
        /// <summary>{0}: a duration (<see cref="Cycles"/>).</summary>
        public static LocString StudyFormat = "a rocket with a research module parked here for {0}";
        /// <summary>{0}: a duration (<see cref="Cycles"/>).</summary>
        public static LocString MissingStudyFormat = "Bring a research module and stay parked here for {0} more.";
        /// <summary>{0}: the items ("10 Data Banks").</summary>
        public static LocString BringItemsFormat = "{0} in the rocket's modules";
        /// <summary>{0}: the items missing.</summary>
        public static LocString MissingBringItemsFormat = "Bring {0} more in this rocket's modules.";
        public static LocString AnomalyTitle = "Space anomaly";
        public static LocString AnomalyFlavour = "Starlight bends around nothing at all, and the instruments read numbers that make no sense yet. A research module, given time, could make sense of them.";
        public static LocString AnomalySchematic = "Studying it may recover a Gravitas schematic.";
        public static LocString AnomalyLore = "Studying it may recover a lost Gravitas record.";
        public static LocString AnomalyBonus = "Studying it may give the colony a lasting bonus.";
        public static LocString RecordFindings = "Record the findings";
        public static LocString AnomalyStudiedTitle = "Anomaly studied";
        public static LocString VaultTitle = "Gravitas vault";
        public static LocString VaultFlavour = "A Gravitas vault, its door keyed to the three code fragments. A researcher can read the lock; the data banks feed it.";
        public static LocString VaultContents = "Inside: a lost record, a colony bonus, Niobium and Fullerene.";
        public static LocString OpenVault = "Open the vault";
        public static LocString VaultOpenedTitle = "Vault opened";
        /// <summary>{0}: the building.</summary>
        public static LocString SchematicFoundFormat = "Schematic recovered: {0}.";
        public static LocString LoreFound = "A lost Gravitas record, now in the database.";
        public static LocString ReadLore = "Read it";
        /// <summary>Station event. {0}: fragments found, {1}: fragments needed.</summary>
        public static LocString FragmentTitleFormat = "Code fragment recovered ({0}/{1})";
        public static LocString FragmentFlavour = "Behind a panel of this old Gravitas station, a data chip still holds part of a code.";
        /// <summary>{0}: fragments still to find.</summary>
        public static LocString FragmentMoreFormat = "{0} more fragments to find: other Gravitas stations hold them.";
        public static LocString FragmentOneMore = "One more fragment to find: another Gravitas station holds it.";
        public static LocString FragmentLast = "The fragments fit together into coordinates: a Gravitas vault is now marked on the starmap.";
        /// <summary>A derelict's result line. {0}: fragments found, {1}: needed.</summary>
        public static LocString FragmentFromDerelictFormat = "A code fragment ({0}/{1}).";
        public static LocString VaultNotice = "Gravitas vault located";
        // ---- Discovery log (bottom-left corner of the starmap) ---------------------------------------
        /// <summary>{0}: discoveries explored, {1}: all the colony's discoveries.</summary>
        public static LocString LogTitleFormat = "Discoveries  {0} / {1}";
        public static LocString LogNearestSignal = "Nearest signal";
        /// <summary>{0}: signals not yet identified.</summary>
        public static LocString LogUnreadFormat = "{0} unread";
        /// <summary>Distance from the home asteroid. {0}: hexes.</summary>
        public static LocString LogHexesFormat = "{0} hexes";
        /// <summary>Time parked so far. {0}: cycles so far, {1}: cycles needed.</summary>
        public static LocString LogCyclesFormat = "{0:0.0} / {1} cycles";
        public static LocString LogExplored = "Explored";
        public static LocString LogBonusesAndTraits = "Bonuses and traits";
        public static LocString LogCodeFragments = "Code fragments";
        public static LocString LogSchematics = "Schematics";
        /// <summary>{0}: found, {1}: out of.</summary>
        public static LocString LogCountFormat = "{0} / {1}";
        /// <summary>Short needs under a discovery's name. {0}: the skill.</summary>
        public static LocString LogNeedSkillFormat = "{0} aboard";
        public static LocString LogNeedPark = "A rocket parked here";
        public static LocString LogNeedStudy = "A research module parked here";
        public static LocString LogNeedArk = "A solid cargo bay parked here";
        /// <summary>{0}: mass and material, or the items ("500 kg Steel", "10 Data Banks").</summary>
        public static LocString LogNeedBringFormat = "{0} in the rocket";
        public static LocString LogStarChartsEffect = "-10% fuel";
        public static LocString LogHarvestTechniquesEffect = "+10% drilling";
        public static LocString LogSurveyDataEffect = "+1 telescope hex";
        public static LocString LogFieldResonanceEffect = "+10% refill";

        public static LocString VaultNoticeTooltip = "The code fragments point to a sealed vault. Click to show it on the starmap.";
    }
}
