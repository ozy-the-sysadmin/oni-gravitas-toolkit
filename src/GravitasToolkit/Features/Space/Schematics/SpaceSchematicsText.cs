namespace GravitasToolkit.Features.Space
{
    /// <summary>Player-facing texts of recovered schematics: the buildings, the rocket parts, the find.</summary>
    internal static class SpaceSchematicsText
    {
        // ---- Buildings (name, description, effect) ----------------------------------------------------
        public static LocString ContainerName = "Sealed Gravitas Container";
        public static LocString ContainerDesc = "A Gravitas cargo crate with a vacuum seal.";
        public static LocString ContainerEffect = "Stores 2,000 kg of solid materials, sealed and insulated: nothing off-gasses, sublimates or exchanges heat.";

        public static LocString FridgeName = "Gravitas Fridge";
        public static LocString FridgeDesc = "A Gravitas field fridge, built to run on little power.";
        public static LocString FridgeEffect = "Stores 200 kg of food, always deep-frozen: food does not spoil. Uses 60 W.";

        public static LocString UvLightName = "UV Lab Light";
        public static LocString UvLightDesc = "A Gravitas lab lamp with a germicidal tube.";
        public static LocString UvLightEffect = "Lights the area below like a Ceiling Light. Germs in the lit cells die off quickly.";

        public static LocString ChandelierName = "Gravitas Chandelier";
        public static LocString ChandelierDesc = "The great hall's centrepiece, recovered piece by piece.";
        public static LocString ChandelierEffect = "Hangs from the ceiling. Lights a wide circle and gives a lot of decor.";

        public static LocString GlobeName = "Star Globe";
        public static LocString GlobeDesc = "A Gravitas globe of the stars around the asteroid.";
        public static LocString GlobeEffect = "Gives decor. Telescopes within 4 tiles reach one hex farther (not with Survey data).";

        public static LocString BenchName = "Xenology Bench";
        public static LocString BenchDesc = "A Gravitas lab table for studying what comes back from space.";
        /// <summary>{0}: orbital research points.</summary>
        public static LocString BenchEffectFormat = "A researcher studies a space artifact once: {0} Orbital research for the current research, when it needs Orbital research. The artifact is returned. Each kind of artifact can be studied once per colony.";

        public static LocString PodName = "Shielded Sleep Pod";
        public static LocString PodDesc = "A Gravitas crew bunk lined with lead.";
        public static LocString PodEffect = "A bed. A Duplicant asleep in it takes in no radiation and sheds some of what it has.";

        public static LocString TelescopeName = "Deep-Field Telescope";
        public static LocString TelescopeDesc = "A Gravitas survey telescope with a very long reach.";
        public static LocString TelescopeEffect = "Like the Enclosed Telescope, but reveals hexes up to 5 away. Unknown signals in its reach show what kind of find they are.";

        // ---- Rocket parts -----------------------------------------------------------------------------
        public static LocString NoseconeName = "Gravitas Drillcone";
        public static LocString NoseconeDesc = "A Gravitas drill head, harder and better balanced than ours.";
        public static LocString NoseconeEffect = "Like the Drillcone: harvests from space points of interest, 25% faster, using a fifth less diamond.";

        public static LocString CollectorName = "Radiation Collector Module";
        public static LocString CollectorDesc = "A Gravitas panel that catches stray particles in space.";
        public static LocString CollectorEffect = "In space, slowly turns the radiation around the rocket into radbolts for the rocket's Radbolt Engine: more near the sun and during a solar flare. Also makes power like a Solar Panel Module.";

        public static LocString HabitatName = "Large Gravitas Habitat";
        public static LocString HabitatDesc = "A Gravitas crew module with a roomy cabin.";
        public static LocString HabitatEffect = "Like the Spacefarer Module, with a 30 by 30 cabin that fills its whole space, open from the start, under a glass ceiling that lets sunlight in.";

        // ---- The vault's Stellar Collector ------------------------------------------------------------
        public static LocString ArrayName = "Stellar Collector Array";
        public static LocString ArrayDesc = "A Gravitas mirror array built to sit beside a star and beam its light home.";
        /// <summary>{0}: receivers per asteroid.</summary>
        public static LocString ArrayEffectFormat = "Parked within one hex of the sun, powers every Stellar Relay Receiver on the colony's other asteroids, up to {0} per asteroid. Also makes power like a Solar Panel Module.";

        public static LocString ReceiverName = "Stellar Relay Receiver";
        public static LocString ReceiverDesc = "A Gravitas mast that catches the array's beam.";
        /// <summary>{0}: watts; {1}: receivers per asteroid.</summary>
        public static LocString ReceiverEffectFormat = "Makes {0} day and night while a Stellar Collector Array is parked next to the sun (more around a blue-white star, less around a red dwarf). Works on outposts only, not on the starting asteroid. Up to {1} per asteroid.";

        /// <summary>{0}: watts.</summary>
        public static LocString ReceivingFormat = "Receiving {0}";
        public static LocString ReceiverNoLink = "No array next to the sun";
        public static LocString ReceiverHome = "The relay only reaches outposts";
        public static LocString ReceiverInRocket = "Does not work inside a rocket";
        /// <summary>{0}: receivers per asteroid.</summary>
        public static LocString ReceiverTooManyFormat = "Only {0} receivers per asteroid";
        public static LocString ReceiverTooltip = "Power comes from a Stellar Collector Array parked within one hex of the sun, on asteroids other than the starting one.";
        public static LocString ArrayRelaying = "Relaying starlight";
        public static LocString ArrayAway = "Relays only when parked next to the sun";
        public static LocString ArrayTooltip = "Park the rocket within one hex of the sun: Stellar Relay Receivers on the outposts then make power.";

        public static LocString GoalName = "Starlight Harvest";
        public static LocString GoalDesc = "Power three outposts with Stellar Relay Receivers at the same time, for 10 cycles in all.";
        /// <summary>{0}: cycles so far; {1}: cycles needed; {2}: outposts.</summary>
        public static LocString GoalProgressFormat = "{0} of {1} cycles with {2} outposts powered";

        // ---- Finding one ------------------------------------------------------------------------------
        /// <summary>A reward icon's tooltip. {0}: the building.</summary>
        public static LocString SchematicIconFormat = "Schematic: {0}";
        /// <summary>A line of the result. {0}: the building.</summary>
        public static LocString RecoveredBuildingFormat = "Schematic recovered: {0}. It is now in the build menu.";
        /// <summary>{0}: the rocket part.</summary>
        public static LocString RecoveredPartFormat = "Schematic recovered: {0}. It can now be added to rockets.";
        /// <summary>{0}: the building.</summary>
        public static LocString KnownAlreadyFormat = "A schematic for {0}, known already: its data banks are left in the hex.";
        /// <summary>The notice. {0}: the building.</summary>
        public static LocString NoticeFormat = "Schematic recovered: {0}";
        public static LocString NoticeTooltip = "A Gravitas building can now be built. Found in space only, never in the research tree.";
        public static LocString NotResearched = "Found only in space: a Gravitas schematic.";

        // ---- Status lines -----------------------------------------------------------------------------
        /// <summary>{0}: radbolts per cycle.</summary>
        public static LocString CollectingFormat = "Collecting {0} radbolts per cycle";
        public static LocString CollectingTooltip = "From the radiation around the rocket: more near the sun and during a solar flare. The radbolts go to the rocket's Radbolt Engine.";
        public static LocString CollectorIdle = "Collects radiation in space only";
        public static LocString CollectorNoStorage = "No Radbolt Engine on this rocket";
        public static LocString CollectorFull = "Radbolt storage full";
        public static LocString BenchNoOrbital = "No research needs Orbital research";
        public static LocString BenchNoOrbitalTooltip = "Pick a research that needs Orbital research: the bench waits until then.";
        public static LocString BenchStudied = "Studied artifact kinds: {0}";
        public static LocString ShieldedSleepName = "Shielded Sleep";
        public static LocString ShieldedSleepDesc = "Asleep in a Shielded Sleep Pod: no radiation taken in, some shed.";
    }
}
