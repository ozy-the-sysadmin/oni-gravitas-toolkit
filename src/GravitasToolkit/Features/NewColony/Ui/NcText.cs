namespace GravitasToolkit.Features.NewColony.Ui
{
    /// <summary>
    /// Every player-facing string of the New colony window (STRINGS.GRAVITASTOOLKIT.NEW_COLONY.WINDOW). Concise: labels are
    /// values or names, tooltips one short line.
    /// </summary>
    internal static class NcText
    {
        // Window
        public static LocString Title = "New colony";
        public static LocString Undo = "Undo";
        public static LocString Redo = "Redo";
        public static LocString UndoFormat = "Undo {0} · Ctrl+Z";
        public static LocString RedoFormat = "Redo {0} · Ctrl+Y";
        public static LocString NothingToUndo = "Nothing to undo";
        public static LocString NothingToRedo = "Nothing to redo";
        public static LocString RollFixed = "This destination's seed cannot change.";
        public static LocString RerollAllTooltip = "New asteroids and points of interest around your starting asteroid. The starting asteroid and the sizes stay.";
        public static LocString StartAsteroidTooltip = "The asteroid your colony starts on. Choose another one; it stays through Reroll.";
        public static LocString StoriesOnFormat = "Story traits: {0}";
        public static LocString StoriesNone = "No story traits";
        public static LocString PacksOnFormat = "Packs: {0}";
        public static LocString PacksNone = "No packs";
        public static LocString StarmapRadius = "Starmap radius";
        public static LocString RadiusOwnFormat = "This cluster's own: {0}";
        public static LocString Apply = "Apply";
        public static LocString Default = "Default";
        public static LocString DefaultTooltipFormat = "Back to the cluster's own sizes: radius {0}, {1} asteroids, {2} points of interest";
        public static LocString StoryTraits = "Story traits";
        public static LocString Pois = "Points of interest";
        public static LocString PoisShort = "POIs";
        public static LocString AsteroidSize = "Asteroid size";
        public static LocString Settings = "Settings";

        // Presets
        public static LocString Presets = "Presets";
        public static LocString PresetsSaved = "Saved";
        public static LocString PresetSave = "Save this setup…";
        public static LocString PresetImport = "Import…";
        public static LocString PresetOpenFolder = "Open folder";
        public static LocString PresetOpenFolderTooltip = "Preset files put in this folder appear in the list";
        public static LocString PresetAsteroidsFormat = "{0} asteroids";
        public static LocString PresetUnreadable = "Not a settings code";
        public static LocString PresetCopyTooltip = "Copy its settings code";
        public static LocString PresetRenameTooltip = "Rename";
        public static LocString PresetDeleteTooltip = "Delete";
        public static LocString PresetSaveTitle = "Save preset";
        public static LocString PresetRenameTitle = "Rename preset";
        public static LocString PresetImportTitle = "Import preset";
        public static LocString PresetName = "Name";
        public static LocString PresetReplaces = "Replaces the preset with this name.";
        public static LocString PresetNameTaken = "A preset already has this name.";
        public static LocString PresetImportPlaceholder = "Paste a preset or a settings code";
        public static LocString PresetSummaryFormat = "{0} · {1} asteroids · {2} points of interest";
        public static LocString PresetImportedName = "Imported preset";
        public static LocString Save = "Save";
        public static LocString Rename = "Rename";
        public static LocString Import = "Import";
        public static LocString Paste = "Paste";
        public static LocString PresetSavedFormat = "Saved the preset {0}.";
        public static LocString PresetDeletedFormat = "Deleted the preset {0}.";
        public static LocString PresetFailed = "The preset file could not be written.";
        public static LocString More = "More";
        public static LocString Copied = "Copied";
        public static LocString GameScreens = "Use the game's setup screens";
        public static LocString Cancel = "Cancel";
        public static LocString Start = "Start";
        public static LocString ChangesOne = "1 change";
        public static LocString ChangesFormat = "{0} changes";
        public static LocString Reset = "Reset";
        public static LocString ResetAllTooltip = "Back to the game's own cluster for this seed";
        public static LocString StyleSpacedOut = "Spaced Out";
        public static LocString StyleClassic = "Classic";
        public static LocString GameSettings = "Game settings";
        public static LocString Content = "Content";
        public static LocString Survival = "Survival";
        public static LocString NoSweat = "No Sweat";
        public static LocString Custom = "Custom";
        /// <summary>{0}: the first problem, {1}: how many more.</summary>
        public static LocString ProblemAndMoreFormat = "{0}  +{1}";
        /// <summary>{0}: a problem, {1}: its detail.</summary>
        public static LocString ProblemDetailFormat = "{0}: {1}";
        public static LocString Dismiss = "Dismiss";
        public static LocString LastStartFailed = "The last generation failed";
        public static LocString UnavailableInBaseGame = "The base game has no starmap.";

        // Undo step names ("Undo <step>")
        public static LocString StepRerollAll = "reroll";
        public static LocString StepRadiusFormat = "radius {0}";
        public static LocString StepAsteroidsFormat = "{0} asteroids";
        public static LocString StepPoiCountFormat = "{0} points of interest";
        public static LocString StepPresetFormat = "preset {0}";
        public static LocString StepReset = "reset";
        public static LocString StepMoveFormat = "move {0}";
        public static LocString StepAddFormat = "add {0}";
        public static LocString StepRemoveFormat = "remove {0}";
        public static LocString StepRerollFormat = "reroll {0}";
        public static LocString StepUnpinFormat = "unpin {0}";
        public static LocString StepStories = "story traits";
        public static LocString StepSettings = "game settings";
        public static LocString StepContent = "content";
        public static LocString StepPois = "points of interest";

        // Starmap
        public static LocString AddHere = "Add here";
        public static LocString AddAsteroid = "Asteroid…";
        public static LocString AddPoi = "Point of interest…";
        public static LocString AddTear = "Temporal Tear";
        public static LocString Open = "Open";
        public static LocString Reroll = "Reroll";
        public static LocString Unpin = "Unpin";
        public static LocString Remove = "Remove";
        public static LocString PinnedTooltipFormat = "{0} · placed here by you";
        public static LocString Tear = "Temporal Tear";

        // Asteroid list
        public static LocString Starting = "Starting asteroid";
        public static LocString Nearby = "Nearby asteroids";
        public static LocString Distant = "Distant asteroids";
        public static LocString NoTraits = "No traits";
        public static LocString Add = "+ Add";
        public static LocString AddRandom = "Add random";
        public static LocString AddRandomNone = "No asteroid can be added.";
        public static LocString RerollTooltip = "Reroll asteroid";
        public static LocString RerollPoiTooltip = "Another point of interest";
        public static LocString OtherAsteroids = "Other asteroids";
        public static LocString ShowStarmap = "Show starmap";
        public static LocString ShowStarmapTooltip = "Shows where every asteroid and point of interest is.";
        public static LocString HideStarmap = "Hide";
        public static LocString StartMark = "Start";
        public static LocString ZoomFormat = "{0} %";
        public static LocString ZoomInTooltip = "Zoom in (mouse wheel)";
        public static LocString ZoomOutTooltip = "Zoom out (mouse wheel)";
        public static LocString FindStartTooltip = "Show the starting asteroid";
        public static LocString HideStarmapTooltip = "Blur the starmap again.";
        public static LocString PoisHidden = "Hidden with the starmap.";
        public static LocString PoiNearby = "Nearby";
        public static LocString PoiDistant = "Distant";
        public static LocString RingFormat = "Ring {0}";
        public static LocString AddRandomPoiNone = "No point of interest can be added.";
        public static LocString RemoveTooltip = "Remove";
        public static LocString RemoveCarriesFormat = "Remove · {0} moves to the nearest asteroid";
        public static LocString CopyFormat = "{0} ({1})";
        public static LocString ShowersFormat = "Meteors: {0}";
        public static LocString RemovedCarriedFormat = "Removed {0}. {1} moved to {2}.";
        public static LocString RemovedLostFormat = "Removed {0}. {1} left the cluster.";

        // Asteroid card
        public static LocString StartingAsteroid = "Starting asteroid";
        public static LocString AsteroidTitle = "Asteroid";
        public static LocString AddTitle = "Add asteroid";
        public static LocString RowAsteroid = "Asteroid";
        public static LocString RowSize = "Size";
        public static LocString RowTraits = "World traits";
        public static LocString RowShowers = "Meteor showers";
        public static LocString RowLight = "Light & radiation";
        public static LocString RowGeysers = "Geysers & volcanoes";
        public static LocString RowLandmarks = "Landmarks";
        public static LocString InsteadOfFormat = "instead of {0}";
        public static LocString None = "None";
        public static LocString NoMeteors = "No meteors";
        public static LocString ShowersOff = "off in game settings";
        public static LocString SizeFormat = "{0} × {1}";

        // Asteroid biomes ({0}: a size word; biome names are the game's)
        public static LocString BiomeSizeLarge = "large";
        public static LocString BiomeSizeMedium = "medium";
        public static LocString BiomeSizeSmall = "small";
        public static LocString BiomeSizeTiny = "tiny";
        /// <summary>{0}: size, {1}: the start's biome ("Sandstone Biome").</summary>
        public static LocString BiomesStartFormat = "A {0} starting asteroid with its start in the {1}.";
        /// <summary>{0}: the biome list ("Marsh, Jungle and Tundra Biomes").</summary>
        public static LocString BiomesAroundFormat = "The starting area is surrounded by {0}.";
        /// <summary>{0}: the biome list, {1}: "Magma Biome".</summary>
        public static LocString BiomesAroundMagmaFormat = "The starting area is surrounded by {0}, with the {1} at the bottom.";
        /// <summary>{0}: "Magma Biome".</summary>
        public static LocString BiomesMagmaFormat = "The {0} is at the bottom.";
        /// <summary>{0}: size, {1}: the biome list.</summary>
        public static LocString BiomesWorldFormat = "A {0} asteroid with {1}.";
        /// <summary>{0}: size, {1}: the biome list, {2}: "Magma Biome".</summary>
        public static LocString BiomesWorldMagmaFormat = "A {0} asteroid with {1}, and the {2} at the bottom.";
        public static LocString BiomesNoneFormat = "A {0} asteroid.";
        /// <summary>The end of the game's biome names, left out inside a list (with its leading space).</summary>
        public static LocString BiomeWord = " Biome";
        public static LocString BiomeOneFormat = "only the {0} Biome";
        public static LocString BiomesManyFormat = "{0} Biomes";
        public static LocString ListFormat = "{0}, {1}";
        public static LocString ListLastFormat = "{0} and {1}";
        public static LocString PercentFormat = "{0} %";
        public static LocString MoreFormat = "+{0}";
        public static LocString UsuallyFormat = "+ {0} usually";
        public static LocString RandomGeysersFormat = "+ {0} random";
        public static LocString ResetAsteroid = "Reset this asteroid";
        public static LocString Ok = "OK";
        public static LocString AddButton = "Add";
        public static LocString DontAdd = "Don't add it";
        public static LocString Back = "Back";
        public static LocString Done = "Done";
        public static LocString ResetSetting = "Reset";
        public static LocString ResetSettingTooltip = "Back to what the asteroid has by itself";
        public static LocString TeleporterPairFormat = "Teleporter ↔ {0}";

        // Pickers
        public static LocString TitleFormat = "{0} · {1}";
        public static LocString PickStart = "Starting asteroid";
        public static LocString PickSwap = "Swap";
        public static LocString Search = "Search";
        public static LocString AllContent = "All content";
        public static LocString BaseGame = "Base game";
        public static LocString Random = "Random";
        public static LocString InCluster = "In cluster";
        public static LocString InClusterTooltip = "Already in the cluster: this adds a separate copy.";
        public static LocString ClusterOwn = "this cluster's own";
        public static LocString StartVariant = " · start";
        public static LocString ClusterFactsFormat = "{0} asteroids · starts on {1}";
        public static LocString TraitsRandom = "Random from seed";
        public static LocString TraitsChosen = "Chosen";
        public static LocString TraitsNone = "No traits";
        public static LocString TraitsReroll = "Roll other traits";
        /// <summary>{0}: the traits it clashes with, {1}: the trait's description.</summary>
        public static LocString TraitNeverWithFormat = "The game never rolls it together with {0}. {1}";
        /// <summary>{0}: the trait's description.</summary>
        public static LocString TraitUnusualFormat = "Not one this asteroid normally rolls. {0}";
        public static LocString ShowersOwn = "Asteroid's own";
        public static LocString ShowersChosen = "Chosen";
        public static LocString OwnMark = "This asteroid's own";
        /// <summary>{0}: On or Off.</summary>
        public static LocString OwnValueFormat = "Switch it for this asteroid; its default is {0}.";
        public static LocString Sunlight = "Sunlight";
        public static LocString CosmicRadiation = "Cosmic radiation";
        public static LocString NorthernLights = "Northern lights";
        public static LocString On = "On";
        public static LocString Off = "Off";
        public static LocString LuxFormat = "{0} · {1:N0} lux";
        public static LocString RadsFormat = "{0} · {1:N0} rads/cycle";
        public static LocString SizeSmall = "May not generate this small";
        public static LocString SizeLarge = "Coarse biomes, slower colony";
        public static LocString SizeFixed = "Fixed set-pieces: may not generate";
        public static LocString Certain = "Certain";
        public static LocString CertainNote = "always on this asteroid";
        public static LocString Likely = "Likely";
        public static LocString LikelyNote = "placed when there is room";
        public static LocString AnyType = "Any type";
        public static LocString AnyTypeNote = "random geysers, any kind";
        public static LocString AddGeyserTitle = "Add a geyser or volcano";
        public static LocString NormallyFormat = "normally {0}";
        /// <summary>{0}: how many are placed, {1}: how many types the pool holds.</summary>
        public static LocString OfTheseFormat = "{0} of these {1}";
        public static LocString TimesFormat = "×{0}";
        /// <summary>{0}: a geyser's name, {1}: how many.</summary>
        public static LocString NameTimesFormat = "{0} × {1}";
        public static LocString GeyserDetailFormat = "{0} · {1}";
        public static LocString MayNotFit = "Some may not fit on an asteroid this small.";
        public static LocString RemoveOne = "One fewer";
        public static LocString AddOne = "One more";
        public static LocString RemoveAll = "Remove";
        public static LocString NoGeysers = "None for certain";
        public static LocString OnThisAsteroid = "On this asteroid";
        public static LocString AddLandmark = "+ Add a landmark";
        public static LocString AddLandmarkTitle = "Add a landmark";
        public static LocString LandmarkMovedFormat = "{0} moved from {1}.";
        public static LocString NoLandmarks = "None";

        // Story traits
        public static LocString ChosenFormat = "{0} chosen";
        public static LocString Shuffle = "Shuffle";
        public static LocString ShuffleTooltip = "Pick five story traits at random";
        public static LocString Keep = "Keep";
        public static LocString ImperativeNote = "Part of this cluster's victory.";
        public static LocString InThisCluster = "Already in this cluster.";
        public static LocString InThisClusterUntick = "Already in this cluster: untick to leave it out.";
        public static LocString TimeToImpact = "Time until impact";
        public static LocString CyclesFormat = "{0} cycles";
        public static LocString CyclesPresetFormat = "{0} cycles · {1}";
        public static LocString StoryWhere = "Placed while the world generates, on the first asteroid where it fits: the starting asteroid first, then by starmap distance.";

        // Points of interest
        public static LocString PoiTitle = "Point of interest";
        public static LocString AddPoiTitle = "Add a point of interest";
        public static LocString RingSeedFormat = "Ring {0} · placed by the seed";
        public static LocString RingPinnedFormat = "Ring {0} · placed here by you";
        public static LocString Gives = "Gives";
        public static LocString GivesArtifact = "An artifact";
        public static LocString Capacity = "Capacity";
        public static LocString RefillsIn = "Refills in";
        public static LocString KgFormat = "{0:N0} kg";
        public static LocString RolledKgFormat = "{0:N0}–{1:N0} kg";
        public static LocString RolledCyclesFormat = "{0:0}–{1:0} cycles";
        public static LocString ElementShareFormat = "{0} {1:0} %";
        public static LocString TearOpenedBy = "Opened by the Temporal Tear Opener.";
        public static LocString BecomesArtifactFormat = "Left in its hex by {0} when the colony starts; no point of interest remains.";
        public static LocString ArtifactNote = "Artifact";

        // Game settings and content
        public static LocString Duplicants = "Duplicants";
        public static LocString Colony = "Colony";
        public static LocString World = "World";
        public static LocString ContentTitle = "Content and mixing";
        public static LocString Packs = "Packs";
        public static LocString Asteroids = "Asteroids";
        public static LocString Biomes = "Biomes";
        public static LocString MixOff = "Off";
        public static LocString MixLikely = "Likely";
        public static LocString MixGuaranteed = "Guaranteed";
        public static LocString PackOffFormat = "{0} content off";
        public static LocString PackOffDetailFormat = "Removed with it: {0}.";
        public static LocString SurvivalMark = "Survival";

        // "?" popovers: (intro, rows of level -> effect)
        public static LocString HelpHungerIntro = "Scales the 1,000 kcal a Duplicant burns per cycle.";
        public static LocString HelpStressIntro = "Adds a constant stress drift every cycle.";
        public static LocString HelpMoraleIntro = "How hard a morale shortfall turns into stress; above expectation stress falls by 10 % per point (at most 20 %).";
        public static LocString HelpDiseaseIntro = "Changes germ resistance and how fast a sick Duplicant recovers.";
        public static LocString HelpDurabilityIntro = "Multiplies the wear on suits and oxygen masks while worn.";
        public static LocString HelpMeteorIntro = "Frequency and weight of meteor showers; Gassy Mooteors and the Tear's showers are not affected.";
        public static LocString HelpRadiationIntro = "Scales every radiation-sickness threshold and how many rads each toilet visit purges.";
        public static LocString HelpStressBreaksIntro = "Whether a Duplicant at 100 % stress has a stress reaction.";
        public static LocString HelpCareIntro = "What the Printing Pod offers every few cycles; the starting pick is always 3 Duplicants.";
        public static LocString HelpBionicIntro = "Power drawn by Bionic Duplicants.";
        public static LocString HelpSandboxIntro = "Sandbox tools from the start; a sandbox colony cannot earn achievements.";
        public static LocString HelpCloudIntro = "Where the save file goes; no effect on the game itself.";
        public static LocString HelpTeleportersIntro = "Whether the teleporter pair is placed (all four buildings at both ends).";
        public static LocString HelpMixingIntro = "How the game uses each level when it builds the cluster (no dice roll).";
        public static LocString HelpSizeIntro = "Both sides of the asteroid scale together.";
        public static LocString HelpGeysersIntro = "Random geysers are the asteroid's generic geyser rules.";
        public static LocString HelpDemoliorIntro = "Cycles until Demolior hits the starting asteroid.";
        public static LocString HelpCapacityIntro = "Capacity and refill time of this field.";
        public static LocString HelpStyleIntro = "Which kind of cluster you start in.";

        public static LocString HelpHungerDisabled = "no burn (calories stay full)";
        public static LocString HelpHungerEasy = "500 kcal per cycle";
        public static LocString HelpHungerDefault = "1,000 kcal per cycle";
        public static LocString HelpHungerHard = "1,500 kcal per cycle";
        public static LocString HelpHungerVeryHard = "2,000 kcal per cycle";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpHunger => new[]
        {
            new string[] { "Disabled", HelpHungerDisabled }, new string[] { "Easy", HelpHungerEasy }, new string[] { "Default", HelpHungerDefault }, new string[] { "Hard", HelpHungerHard }, new string[] { "VeryHard", HelpHungerVeryHard },
        };

        public static LocString HelpStressIndomitable = "stress stays at 0 %";
        public static LocString HelpStressOptimistic = "−10 % per cycle";
        public static LocString HelpStressDefault = "no drift";
        public static LocString HelpStressPessimistic = "+10 % per cycle";
        public static LocString HelpStressDoomed = "+20 % per cycle";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpStress => new[]
        {
            new string[] { "Indomitable", HelpStressIndomitable }, new string[] { "Optimistic", HelpStressOptimistic }, new string[] { "Default", HelpStressDefault }, new string[] { "Pessimistic", HelpStressPessimistic }, new string[] { "Doomed", HelpStressDoomed },
        };

        public static LocString HelpMoraleDisabled = "morale has no effect";
        public static LocString HelpMoraleEasy = "+2 % per missing point, at most 10 %";
        public static LocString HelpMoraleDefault = "+2.5 % per missing point, at most 25 %";
        public static LocString HelpMoraleHard = "+5 % per missing point, at most 30 %";
        public static LocString HelpMoraleVeryHard = "+10 % per missing point, at most 50 %";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpMorale => new[]
        {
            new string[] { "Disabled", HelpMoraleDisabled }, new string[] { "Easy", HelpMoraleEasy }, new string[] { "Default", HelpMoraleDefault }, new string[] { "Hard", HelpMoraleHard }, new string[] { "VeryHard", HelpMoraleVeryHard },
        };

        public static LocString HelpDiseaseInvincible = "recovery instant, germ resistance +200";
        public static LocString HelpDiseaseStrong = "recovery 3× faster, germ resistance +2";
        public static LocString HelpDiseaseDefault = "no change";
        public static LocString HelpDiseaseWeak = "germ resistance −1";
        public static LocString HelpDiseaseCompromised = "illness 1.5× longer, germ resistance −2";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpDisease => new[]
        {
            new string[] { "Invincible", HelpDiseaseInvincible }, new string[] { "Strong", HelpDiseaseStrong }, new string[] { "Default", HelpDiseaseDefault }, new string[] { "Weak", HelpDiseaseWeak }, new string[] { "Compromised", HelpDiseaseCompromised },
        };

        public static LocString HelpDurabilityIndestructible = "no wear";
        public static LocString HelpDurabilityReinforced = "suits 5 %, masks 10 % per cycle worn";
        public static LocString HelpDurabilityDefault = "suits 10 %, masks 20 % per cycle worn";
        public static LocString HelpDurabilityFlimsy = "suits 15 %, masks 30 % per cycle worn";
        public static LocString HelpDurabilityThreadbare = "suits 20 %, masks 40 % per cycle worn";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpDurability => new[]
        {
            new string[] { "Indestructible", HelpDurabilityIndestructible }, new string[] { "Reinforced", HelpDurabilityReinforced }, new string[] { "Default", HelpDurabilityDefault }, new string[] { "Flimsy", HelpDurabilityFlimsy }, new string[] { "Threadbare", HelpDurabilityThreadbare },
        };

        public static LocString HelpMeteorClearSkies = "no meteor showers";
        public static LocString HelpMeteorInfrequent = "seasons twice as long, meteors 1.5× further apart";
        public static LocString HelpMeteorDefault = "as designed";
        public static LocString HelpMeteorIntense = "meteors 1.25× as often, 0.8× the mass";
        public static LocString HelpMeteorDoomed = "meteors twice as often, half the pause, 0.5× the mass";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpMeteor => new[]
        {
            new string[] { "ClearSkies", HelpMeteorClearSkies }, new string[] { "Infrequent", HelpMeteorInfrequent }, new string[] { "Default", HelpMeteorDefault }, new string[] { "Intense", HelpMeteorIntense }, new string[] { "Doomed", HelpMeteorDoomed },
        };

        public static LocString HelpRadiationEasiest = "×100: sickness from 10,000 rads";
        public static LocString HelpRadiationEasier = "×2: sickness from 200 rads";
        public static LocString HelpRadiationDefault = "×1: minor 100, major 300, extreme 600, deadly 900 rads";
        public static LocString HelpRadiationHarder = "×0.66: sickness from 66 rads";
        public static LocString HelpRadiationHardest = "×0.33: sickness from 33 rads";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpRadiation => new[]
        {
            new string[] { "Easiest", HelpRadiationEasiest }, new string[] { "Easier", HelpRadiationEasier }, new string[] { "Default", HelpRadiationDefault }, new string[] { "Harder", HelpRadiationHarder }, new string[] { "Hardest", HelpRadiationHardest },
        };

        public static LocString HelpStressBreaksDefault = "stress reactions happen at 100 %";
        public static LocString HelpStressBreaksDisabled = "still Stressed from 60 %, never breaks down";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpStressBreaks => new[]
        {
            new string[] { "Default", HelpStressBreaksDefault }, new string[] { "Disabled", HelpStressBreaksDisabled },
        };

        public static LocString HelpCareEnabled = "about 70 %: 3 Duplicants and 1 care package, otherwise 2 and 2";
        public static LocString HelpCareDisabled = "always 3 Duplicants, no care packages";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpCare => new[]
        {
            new string[] { "Enabled", HelpCareEnabled }, new string[] { "Disabled", HelpCareDisabled },
        };

        public static LocString HelpBionicVeryEasy = "50 W (30 kJ per cycle)";
        public static LocString HelpBionicEasy = "100 W (60 kJ)";
        public static LocString HelpBionicDefault = "200 W (120 kJ)";
        public static LocString HelpBionicHard = "300 W (180 kJ)";
        public static LocString HelpBionicVeryHard = "400 W (240 kJ)";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpBionic => new[]
        {
            new string[] { "VeryEasy", HelpBionicVeryEasy }, new string[] { "Easy", HelpBionicEasy }, new string[] { "Default", HelpBionicDefault }, new string[] { "Hard", HelpBionicHard }, new string[] { "VeryHard", HelpBionicVeryHard },
        };

        public static LocString HelpSandboxDisabled = "normal game";
        public static LocString HelpSandboxEnabled = "sandbox tools available, achievements locked";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpSandbox => new[]
        {
            new string[] { "Disabled", HelpSandboxDisabled }, new string[] { "Enabled", HelpSandboxEnabled },
        };

        public static LocString HelpCloudEnabled = "Steam cloud save folder";
        public static LocString HelpCloudDisabled = "local save folder";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpCloud => new[]
        {
            new string[] { "Enabled", HelpCloudEnabled }, new string[] { "Disabled", HelpCloudDisabled },
        };

        public static LocString HelpTeleportersEnabled = "the pair is placed";
        public static LocString HelpTeleportersDisabled = "no teleporter pair";

        /// <summary>Rows of the "?" popover: level id (the game's own name is shown) and effect. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpTeleporters => new[]
        {
            new string[] { "Enabled", HelpTeleportersEnabled }, new string[] { "Disabled", HelpTeleportersDisabled },
        };

        public static LocString HelpMixing1Label = "Off";
        public static LocString HelpMixing1 = "not mixed in";
        public static LocString HelpMixing2Label = "Likely";
        public static LocString HelpMixing2 = "fills a free compatible slot, in seeded order after the Guaranteed ones";
        public static LocString HelpMixing3Label = "Guaranteed";
        public static LocString HelpMixing3 = "placed first; if it cannot fit, generation fails";

        /// <summary>Rows of the "?" popover: labels and effects. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpMixing => new[]
        {
            new string[] { HelpMixing1Label, HelpMixing1 }, new string[] { HelpMixing2Label, HelpMixing2 }, new string[] { HelpMixing3Label, HelpMixing3 },
        };

        public static LocString HelpSize1Label = "below about 80 % (90 % small)";
        public static LocString HelpSize1 = "may fail to generate; your setup is kept if it does";
        public static LocString HelpSize2Label = "80–130 %";
        public static LocString HelpSize2 = "generates as designed";
        public static LocString HelpSize3Label = "above about 130 %";
        public static LocString HelpSize3 = "biomes get coarse, the colony runs slower";
        public static LocString HelpSize4Label = "fixed set-pieces";
        public static LocString HelpSize4 = "asteroids with set-pieces at fixed places may fail at any other size";
        public static LocString HelpSize5Label = "unchanged";
        public static LocString HelpSize5 = "world traits and the starmap";
        public static LocString HelpSize6Label = "laid out anew";
        public static LocString HelpSize6 = "this asteroid's map; random geysers elsewhere may land differently";

        /// <summary>Rows of the "?" popover: labels and effects. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpSize => new[]
        {
            new string[] { HelpSize1Label, HelpSize1 }, new string[] { HelpSize2Label, HelpSize2 }, new string[] { HelpSize3Label, HelpSize3 }, new string[] { HelpSize4Label, HelpSize4 }, new string[] { HelpSize5Label, HelpSize5 }, new string[] { HelpSize6Label, HelpSize6 },
        };

        public static LocString HelpGeysers1Label = "each one";
        public static LocString HelpGeysers1 = "placed where there is room; its type is drawn where it lands";
        public static LocString HelpGeysers2Label = "more than fit";
        public static LocString HelpGeysers2 = "the extra ones are skipped";

        /// <summary>Rows of the "?" popover: labels and effects. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpGeysers => new[]
        {
            new string[] { HelpGeysers1Label, HelpGeysers1 }, new string[] { HelpGeysers2Label, HelpGeysers2 },
        };

        public static LocString HelpDemolior1Label = "Far-Off Forecast";
        public static LocString HelpDemolior1 = "500 cycles";
        public static LocString HelpDemolior2Label = "Slightly Delayed";
        public static LocString HelpDemolior2 = "300 cycles";
        public static LocString HelpDemolior3Label = "Default";
        public static LocString HelpDemolior3 = "200 cycles";
        public static LocString HelpDemolior4Label = "Early Arrival";
        public static LocString HelpDemolior4 = "150 cycles";
        public static LocString HelpDemolior5Label = "Imminent Extinction";
        public static LocString HelpDemolior5 = "100 cycles";
        public static LocString HelpDemolior6Label = "any other number";
        public static LocString HelpDemolior6 = "set by the mod; the game's screen shows the nearest preset";

        /// <summary>Rows of the "?" popover: labels and effects. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpDemolior => new[]
        {
            new string[] { HelpDemolior1Label, HelpDemolior1 }, new string[] { HelpDemolior2Label, HelpDemolior2 }, new string[] { HelpDemolior3Label, HelpDemolior3 }, new string[] { HelpDemolior4Label, HelpDemolior4 }, new string[] { HelpDemolior5Label, HelpDemolior5 }, new string[] { HelpDemolior6Label, HelpDemolior6 },
        };

        public static LocString HelpCapacity1Label = "value shown";
        public static LocString HelpCapacity1 = "what the game rolls for this hex and seed";
        public static LocString HelpCapacity2Label = "marks";
        public static LocString HelpCapacity2 = "this type's own range";
        public static LocString HelpCapacity3Label = "any value";
        public static LocString HelpCapacity3 = "kept on the field, so the save needs no mod";
        public static LocString HelpCapacity4Label = "elements";
        public static LocString HelpCapacity4 = "fixed by the type";

        /// <summary>Rows of the "?" popover: labels and effects. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpCapacity => new[]
        {
            new string[] { HelpCapacity1Label, HelpCapacity1 }, new string[] { HelpCapacity2Label, HelpCapacity2 }, new string[] { HelpCapacity3Label, HelpCapacity3 }, new string[] { HelpCapacity4Label, HelpCapacity4 },
        };

        public static LocString HelpStyle1Label = "Spaced Out";
        public static LocString HelpStyle1 = "a small starting asteroid; most resources are on other asteroids";
        public static LocString HelpStyle2Label = "Classic";
        public static LocString HelpStyle2 = "one large starting asteroid, smaller asteroids around it";

        /// <summary>Rows of the "?" popover: labels and effects. Built on each open, so a translation loaded at start shows.</summary>
        public static string[][] HelpStyle => new[]
        {
            new string[] { HelpStyle1Label, HelpStyle1 }, new string[] { HelpStyle2Label, HelpStyle2 },
        };
    }
}
