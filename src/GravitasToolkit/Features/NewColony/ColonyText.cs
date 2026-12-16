namespace GravitasToolkit.Features.NewColony
{
    /// <summary>Player-facing text of the New colony feature (STRINGS.GRAVITASTOOLKIT.NEW_COLONY.COLONY). Plain and short.</summary>
    internal static class ColonyText
    {
        // Availability reasons
        public static LocString Missing = "Not found in this game's content.";
        public static LocString NotInstalled = "Needs content that is not installed or not enabled.";
        public static LocString NeedsContentFormat = "Needs {0} content in this colony: turn it on in Content.";
        public static LocString NeedsSpacedOut = "Needs Spaced Out.";
        public static LocString NoGeyserTemplate = "The game has no template for this geyser.";
        public static LocString PackPartOfCluster = "This destination is made of this content: it cannot be turned off.";
        public static LocString RemixNotForCluster = "This destination does not allow this remix.";
        public static LocString NoStoriesInCluster = "This destination has no story traits.";
        public static LocString MinnowInCluster = "This cluster already has Minnow.";
        public static LocString GeyserInSetPiece = "Part of a larger set-piece of the asteroid: it goes only with the whole set-piece.";

        // Starmap
        public static LocString HexOffMap = "Outside the starmap.";
        public static LocString HexHasFormat = "{0} is there.";

        // Landmarks
        public static LocString LandmarkTearOpener = "Temporal Tear Opener";
        public static LocString LandmarkTearOpenerInfo = "The Gravitas lab that opens the Temporal Tear (the Spaced Out victory).";
        public static LocString LandmarkTeleporter = "Teleporter";
        public static LocString LandmarkTeleporterInfo = "The far end of the teleporter pair: Teleporter Transmitter and Receiver, and the Supply Teleporters. The other end is on the starting asteroid.";
        public static LocString LandmarkGiftShop = "Gravitas gift shop";
        public static LocString LandmarkGiftShopInfo = "A Gravitas shop with artifacts.";
        public static LocString LandmarkSapTree = "Experiment 52B";
        public static LocString LandmarkSapTreeInfo = "The resin-producing tree in its Gravitas room.";
        public static LocString LandmarkNoSource = "No asteroid of this game places it, so there is nothing to copy.";
        public static LocString TeleporterNotOnStart = "The starting asteroid holds the other end of the teleporter.";
        public static LocString TeleporterNeedsLanding = "This asteroid has no landing site for the teleporter (only starting and teleporter asteroids do).";
        public static LocString SapTreeNeedsLanding = "This asteroid has no place for Experiment 52B's room.";

        // Meteor showers
        public static LocString PeriodShortFormat = "{0:0}c";
        public static LocString PeriodFormat = "One shower every {0:0} cycles";

        /// <summary>Cut from the game's shower names ("Iron Meteor Shower" -> "Iron"), longest first. In the game's
        /// language: a translation gives the endings its shower names have (or leaves them, and names stay whole).</summary>
        public static LocString ShowerSuffixLong = " Meteor Shower";
        public static LocString ShowerSuffixShort = " Shower";

        /// <summary>Cut from the game's comet names ("Iron Meteor" -> "Iron").</summary>
        public static LocString CometSuffix = " Meteor";

        public static string[] ShowerSuffixes => new string[] { ShowerSuffixLong, ShowerSuffixShort };

        public static string[] CometSuffixes => new string[] { CometSuffix };

        // Validation: Text is one short line; Detail (behind "?") says what follows.
        public static LocString NoClusterFormat = "{0} is not available";
        public static LocString NoStart = "No starting asteroid";
        public static LocString StartNotStartWorldFormat = "{0} cannot be the start";
        public static LocString StartNotStartWorldDetail = "It has no Printing Pod start.";
        public static LocString WorldMissingFormat = "{0} is not available";
        public static LocString WorldDlcFormat = "{0}: {1}";
        public static LocString TooManyAsteroidsFormat = "At most {0} asteroids";
        public static LocString TooManyAsteroidsDetail = "The game numbers asteroids with one byte.";
        public static LocString TooFewHexesFormat = "Radius {0}: too few hexes";
        public static LocString TooFewHexesDetailFormat = "{0} hexes for {1} asteroids and points of interest.";
        public static LocString OffMapFormat = "{0} is off the starmap";
        public static LocString HexTakenFormat = "{0} and {1} share a hex";
        public static LocString PoiOnAsteroidFormat = "{0} is on {1}'s hex";
        public static LocString PoiOnAsteroidDetail = "It could never be harvested.";
        public static LocString OutsideRingsFormat = "{0}: outside its usual rings";
        public static LocString OutsideRingsDetail = "No place in its usual rings at this radius: it goes on the nearest free hex.";
        public static LocString SizeSmallFormat = "{0} at {1} %: may not generate";
        public static LocString SizeSmallDetail = "Generation may fail (\"not all seeds germinate\"). Your setup is kept if it does.";
        public static LocString SizeLargeFormat = "{0} at {1} %: coarse biomes";
        public static LocString SizeLargeDetail = "Biomes get coarser and the colony runs slower.";
        public static LocString SizeFixedFormat = "{0}: other sizes may not generate";
        public static LocString SizeFixedDetail = "This asteroid has set-pieces at fixed places.";
        public static LocString NoTear = "No Temporal Tear";
        public static LocString NoTearDetail = "The Spaced Out victory cannot be completed.";
        public static LocString NoTearDemolior = "Demolior needs a Temporal Tear";
        public static LocString NoTearDemoliorDetail = "Add one on the starmap.";
        public static LocString ExtraTears = "Several Temporal Tears";
        public static LocString ExtraTearsDetail = "Only one works; the others stay closed.";
        public static LocString NoTearOpener = "No Temporal Tear Opener";
        public static LocString NoTearOpenerDetail = "The Tear cannot be opened.";
        public static LocString ManyTeleporters = "Several teleporter far ends";
        public static LocString ManyTeleportersDetail = "Each Transmitter links to the first Receiver the game finds.";
        public static LocString TeleporterOff = "Teleporters are off";
        public static LocString TeleporterOffDetail = "A teleporter is placed but Teleporters are off in the game settings: it will not be built.";
        public static LocString LandmarkFormat = "{0} on {1}: {2}";
        public static LocString LandmarkMovedFormat = "{0} on {1}: may not fit";
        public static LocString LandmarkMovedDetail = "Placed only if the asteroid has room for it.";
        public static LocString TeleporterMovedFormat = "Teleporter on {1}: may not fit";
        public static LocString TeleporterMovedDetail = "If the asteroid has no room for it, generation fails. Your setup is kept.";
        public static LocString MixingShortfallFormat = "Too few remix slots for {0}";
        public static LocString MixingShortfallDetail = "Its Guaranteed level is treated as Likely.";
        public static LocString StoriesUnstable = "More than 5 story traits";
        public static LocString StoriesUnstableDetail = "Those that find no room on any asteroid are left out of the colony.";
        public static LocString StoryUnavailableFormat = "{0}: {1}";
        public static LocString MinnowLost = "No Minnow's sites on the start";
        public static LocString MinnowNoRoomFormat = "{0} has no room for Minnow";
        public static LocString MinnowNoRoomDetail = "This starting asteroid has no biome remix slots for Reef, Kelp Forest and Abyss, and no teleporter's asteroid can take them, so Minnow is left out.";
        public static LocString VictoryLost = "This cluster's victory cannot be completed.";
        public static LocString DemoliorImperativeLost = "Demolior is off";
        public static LocString GeothermalStaysFormat = "Geothermal Heat Pump stays";
        public static LocString GeothermalStaysDetail = "The Geothermal Heat Pump story trait puts it back in this cluster (its victory needs it).";
        public static LocString GeysersMayNotFitFormat = "{0}: some geysers may not fit";
        public static LocString GeysersMayNotFitDetail = "Those that find no room are left out.";
        public static LocString TraitMissingFormat = "{0}: trait {1} is missing";
        public static LocString SeasonMissingFormat = "{0}: meteor season {1} is missing";
        public static LocString PoiTypeMissingFormat = "{0} is not available";
        public static LocString NoSpacedOutStarmap = "Only the starting asteroid";
        public static LocString NoSpacedOutStarmapDetail = "The base game has no starmap: only the starting asteroid is generated.";

        // Change list
        public static LocString ChangeWorldFormat = "{0} instead of {1}";
        public static LocString ChangeAddedFormat = "Added {0}";
        public static LocString ChangeRemovedFormat = "Left out {0}";
        public static LocString ChangeRadiusFormat = "Starmap radius {0} (own {1})";
        public static LocString ChangeMovedFormat = "{0} placed by hand";
        public static LocString ChangeTraits = "World traits chosen";
        public static LocString ChangeSeasons = "Meteor showers chosen";
        public static LocString ChangeSunlight = "Sunlight";
        public static LocString ChangeRadiation = "Cosmic radiation";
        public static LocString ChangeNorthernLights = "Northern lights";
        public static LocString ChangeSizeFormat = "Size {0}%";
        public static LocString ChangeGeysers = "Geysers";
        public static LocString ChangeLandmarks = "Landmarks";
        public static LocString ChangePoisFormat = "Points of interest: {0} changed";
        public static LocString ChangeStories = "Story traits";
        public static LocString ChangeSettingFormat = "{0}: {1}";
        /// <summary>A Demolior impact time set by the mod, in place of a preset name.</summary>
        public static LocString DemoliorCyclesFormat = "{0} cycles";
        public static LocString ChangeGeothermal = "Geothermal Heat Pump left out";
        public static LocString ChangeDemolior = "Demolior left out";
        /// <summary>{0}: the biomes the starting asteroid gets for the Finding Minnow story trait ("Reef, Kelp Forest and Abyss Biomes").</summary>
        public static LocString ChangeMinnowBiomesFormat = "{0} for Minnow";

        // Codes
        public static LocString CodeEmpty = "Paste a settings code.";
        public static LocString CodeInvalid = "This is not a settings code.";
        public static LocString CodeVersionFormat = "This code was made by a newer version (v{0}).";
        public static LocString CodeClusterFormat = "The destination of this code is not available: {0}.";

        public static LocString GenerationFailedNoReason = "the game gave no reason";

        // Notices in the colony
        public static LocString TearOpenerNotPlacedTitle = "Temporal Tear Opener not placed";
        public static LocString TearOpenerNotPlacedTooltip = "The Temporal Tear Opener chosen in New colony found no room on its asteroid, so the colony was generated without it.";
    }
}
