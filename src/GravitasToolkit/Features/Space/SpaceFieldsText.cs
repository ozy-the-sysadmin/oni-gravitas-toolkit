namespace GravitasToolkit.Features.Space
{
    /// <summary>Player-facing texts of the new starmap fields, the sky variety, the comet, telescope forecasts and rocket solar panels.</summary>
    internal static class SpaceFieldsText
    {
        // ---- Fields ---------------------------------------------------------------------------------
        public static LocString LimeName = "Lime Field";
        public static LocString LimeDesc = "A small, slow field of lime and sedimentary rock. It refills over a hundred cycles or more.";
        public static LocString FossilName = "Fossil Field";
        public static LocString FossilDesc = "Fragments of ancient shells drifting far from the sun: fossil, lime and sedimentary rock. Small and slow to refill.";
        public static LocString PeatName = "Peat Field";
        public static LocString PeatDesc = "Dried organic mass: peat and dirt. Small; it refills over fifty to a hundred cycles.";
        public static LocString AbyssaliteName = "Abyssalite Field";
        public static LocString AbyssaliteDesc = "Dense shards of abyssalite and granite at the edge of the system. Small and very slow to refill.";
        public static LocString HydrogenName = "Hydrogen Anomaly";
        public static LocString HydrogenDesc = "A thin hydrogen cloud. Densest during a comet pass or an eclipse of the nearest planetoid.";
        public static LocString ChlorineName = "Chlorine Anomaly";
        public static LocString ChlorineDesc = "A thin chlorine cloud. Densest during a comet pass or an eclipse of the nearest planetoid.";
        public static LocString MethaneName = "Natural Gas Anomaly";
        public static LocString MethaneDesc = "A thin natural gas cloud. Densest during a comet pass or an eclipse of the nearest planetoid.";
        public static LocString OxygenName = "Oxygen Anomaly";
        public static LocString OxygenDesc = "A thin oxygen cloud. Densest during a comet pass or an eclipse of the nearest planetoid.";
        public static LocString NickelIronName = "Nickel-Iron Shard";
        public static LocString NickelIronDesc = "The broken core of a small body: iron ore with a share of nickel.";
        public static LocString CometRemnantName = "Comet Remnant";
        public static LocString CometRemnantDesc = "What an old comet left behind: ice, dirty ice, solid carbon dioxide and a trace of fullerene.";
        public static LocString StellarAshName = "Stellar Ash";
        public static LocString StellarAshDesc = "Matter blown off a hot star: sulfur, rust and a little gold amalgam.";
        public static LocString FrozenNurseryName = "Frozen Nursery";
        public static LocString FrozenNurseryDesc = "Ice laced with dormant algae and dirt.";
        public static LocString CometName = "Comet";
        public static LocString CometDesc = "A comet passing through for a few cycles: ice, dirty ice, solid carbon dioxide and a little fullerene. It does not refill, and it leaves.";

        public static string Name(string type)
        {
            switch (type)
            {
                case SpaceFieldsConfig.Lime: return LimeName;
                case SpaceFieldsConfig.Fossil: return FossilName;
                case SpaceFieldsConfig.Peat: return PeatName;
                case SpaceFieldsConfig.Abyssalite: return AbyssaliteName;
                case SpaceFieldsConfig.Hydrogen: return HydrogenName;
                case SpaceFieldsConfig.Chlorine: return ChlorineName;
                case SpaceFieldsConfig.Methane: return MethaneName;
                case SpaceFieldsConfig.Oxygen: return OxygenName;
                case SpaceFieldsConfig.NickelIron: return NickelIronName;
                case SpaceFieldsConfig.CometRemnant: return CometRemnantName;
                case SpaceFieldsConfig.StellarAsh: return StellarAshName;
                case SpaceFieldsConfig.FrozenNursery: return FrozenNurseryName;
                default: return CometName;
            }
        }

        public static string Description(string type)
        {
            switch (type)
            {
                case SpaceFieldsConfig.Lime: return LimeDesc;
                case SpaceFieldsConfig.Fossil: return FossilDesc;
                case SpaceFieldsConfig.Peat: return PeatDesc;
                case SpaceFieldsConfig.Abyssalite: return AbyssaliteDesc;
                case SpaceFieldsConfig.Hydrogen: return HydrogenDesc;
                case SpaceFieldsConfig.Chlorine: return ChlorineDesc;
                case SpaceFieldsConfig.Methane: return MethaneDesc;
                case SpaceFieldsConfig.Oxygen: return OxygenDesc;
                case SpaceFieldsConfig.NickelIron: return NickelIronDesc;
                case SpaceFieldsConfig.CometRemnant: return CometRemnantDesc;
                case SpaceFieldsConfig.StellarAsh: return StellarAshDesc;
                case SpaceFieldsConfig.FrozenNursery: return FrozenNurseryDesc;
                default: return CometDesc;
            }
        }

        // ---- Space sheet: sky variety ---------------------------------------------------------------
        public static LocString SkyVariety = "Sky variety";
        public static LocString VarietyVanilla = "Vanilla";
        public static LocString VarietyVaried = "Varied";
        public static LocString VarietyWild = "Wild";
        public static LocString SkyVarietyHelp = "Which points of interest fill the starmap.";
        public static LocString VanillaHelp = "the cluster's own";
        public static LocString VariedHelp = "plus, now and then, fields this cluster never has";
        public static LocString WildHelp = "plus small slow fields of lime, fossil, peat and abyssalite, gas clouds the asteroids lack, and new mixed fields";
        /// <summary>Change list line. {0}: the sky variety.</summary>
        public static LocString ChangeFormat = "Sky variety: {0}";

        // ---- Validation -----------------------------------------------------------------------------
        public static LocString OuterRingEmpty = "Nothing rare at the edge of the starmap.";
        public static LocString OuterRingDetail = "The last two rings usually hold a gilded, radioactive or other rare field. Pinned fields keep their place, so none could move there.";

        // ---- Comet ----------------------------------------------------------------------------------
        public static LocString CometForecast = "Comet approaching";
        /// <summary>{0}: cycles until it arrives, {1}: hexes from the sun.</summary>
        public static LocString CometForecastTooltipFormat = "A comet will pass {1:0.#} hexes from the sun in about {0:0.#} cycles and stay a few cycles. Send a rocket with a drillcone. Click to see where.";
        public static LocString CometArrived = "Comet arrived";
        /// <summary>{0}: cycles it stays.</summary>
        public static LocString CometArrivedTooltipFormat = "A comet is on the starmap for about {0:0} cycles: ice, solid carbon dioxide and a little fullerene. It does not refill. Click to see it.";
        public static LocString CometLeft = "The comet left";
        public static LocString CometLeftTooltip = "The comet has left the system. What your rockets drilled stays in their cargo bays.";

        // ---- Telescope forecasts --------------------------------------------------------------------
        public static LocString InfoLaterEclipses = "Then";
        /// <summary>{0}, {1}: cycles until the second and third eclipses.</summary>
        public static LocString LaterEclipsesFormat = "In {0:0.0} and {1:0.0} cycles";
        public static LocString InfoNextFlare = "Next flare";
        /// <summary>{0}: cycles until it starts.</summary>
        public static LocString NextFlareFormat = "In {0:0.0} cycles";
        public static LocString TelescopeTooltip = "Forecast by your telescope.";
    }
}
