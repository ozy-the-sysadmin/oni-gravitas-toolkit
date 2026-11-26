using GravitasToolkit.Core;

namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>
    /// Player-facing text of the frame rate meter and the Performance window (plain words), keyed under
    /// STRINGS.GRAVITASTOOLKIT.PERF_MONITOR (documentation/translations.md). Read when shown: the window is built per scene,
    /// after the language is loaded, and its readings are formatted twice a second as before. Lists by index (rows,
    /// causes, groups) are methods over the fields, so a translation loaded later is still read.
    /// The report written by COPY REPORT and RECORD 60 S stays English (it is for comparing and for developers): it reads
    /// the English through <see cref="Translations.EnglishOf"/>.
    /// </summary>
    internal static class PerfText
    {
        /// <summary>Symbols and the Workshop link: not words, not translated.</summary>
        public const string Dash = "–";
        public const string Expand = "+";
        public const string Collapse = "–";
        public const string MoonoUrl = "https://steamcommunity.com/sharedfiles/filedetails/?id=3837112063";

        public static LocString MeterValue = "{0} FPS";
        public static LocString MeterTipTitle = "Frame rate: {0} FPS";
        public static LocString MeterTipFrame = "Average frame: {0:F1} ms";
        public static LocString MeterTipSlowest = "Slowest 1 frame in 100: {0} FPS";
        public static LocString MeterTipClick = "Click for the Performance window";
        public static LocString Title = "PERFORMANCE";
        public static LocString TabColony = "COLONY";
        public static LocString TabFrame = "FRAME";
        public static LocString TabHitches = "HITCHES";
        public static LocString Close = "Close";

        // Frame tab.
        public static LocString BoxFrameRate = "Frame rate";
        public static LocString BoxAverageFrame = "Average frame";
        public static LocString BoxSpeed = "Game speed reached";
        public static LocString SpeedReached = "{0:F1}×";
        public static LocString WhereHeading = "Where each frame goes, last 10 s";
        public static LocString ColMs = "ms";
        public static LocString ColShare = "share";
        public static LocString FrameRowGame = "Game update";
        public static LocString FrameRowWait = "Waiting for the simulation";
        public static LocString FrameRowLate = "Late game update";
        public static LocString FrameRowAnim = "Animations and input";
        public static LocString FrameRowWorld = "Preparing the world picture";
        public static LocString FrameRowDrawing = "Drawing and the rest";
        public static LocString FrameRowSelf = "This window's own timers";
        public static LocString FrameSubTick = "Every 1/60 s of game time";
        public static LocString FrameSub33 = "Every 1/30 s";
        public static LocString FrameSub200 = "Every 0.2 s";
        public static LocString FrameSub1000 = "Every second";
        public static LocString FrameSub4000 = "Every 4 seconds";
        public static LocString FrameSubRest = "Pipes, power and the rest";
        public static LocString NotTimed = "not timed";
        public static LocString FrameNoColony = "Load a colony to see where each frame goes.";
        public static LocString FrameStarting = "Starting the timers…";
        public static LocString FrameMeasuring = "Measuring: {0} more seconds.";
        public static LocString FrameRestNote = "\"Drawing and the rest\" is what is left: drawing the picture, waiting for the screen, other scripts.";
        public static LocString FrameMcCore = "Not available while McCore runs: McCore has its own monitor.";
        public static LocString FrameNotAll = "Some parts are not timed here; their time is in \"Drawing and the rest\".";
        public static LocString SpreadHeading = "Frame time spread, last 2 min of play";
        public static LocString SpreadTypical = "Typical (median)";
        public static LocString SpreadNine = "9 frames in 10 under";
        public static LocString SpreadNinetyNine = "99 in 100 under";
        public static LocString SpreadLongest = "Longest";
        public static LocString MemoryHeading = "Memory";
        public static LocString MemoryInUse = "Managed memory in use";
        public static LocString MemoryCleanups = "Clean-ups in the last minute";
        public static LocString MemorySmallFull = "{0} small, {1} full";
        public static LocString MemoryLongest = "Longest clean-up pause, 2 min";
        public static LocString NotReported = "Not reported";
        public static LocString ProcessorHeading = "Processor";
        public static LocString ProcessorCores = "Logical cores";
        public static LocString ProcessorUse = "Game's use of all cores, 10 s";
        public static LocString VsyncLabel = "Vertical sync";
        public static LocString VsyncOn = "On";
        public static LocString VsyncOff = "Off";
        public static LocString VsyncTurnOff = "TURN OFF";
        public static LocString VsyncTurnOn = "TURN ON";
        public static LocString VsyncExplain = "On: frames wait for your screen. Off: more frames, the picture may tear.";
        public static LocString VsyncByMoono = "Set by Moono (its launch option or its Tweaks menu); change it there.";
        public static LocString VsyncMoonoValue = "{0}, set by Moono";
        public static LocString MoonoLine = "More speed: see the Moono card on the Colony tab.";
        public static LocString CopyReport = "COPY REPORT";
        public static LocString Copied = "COPIED";
        public static LocString Record = "RECORD 60 S";
        public static LocString Recording = "RECORDING {0} S";
        public static LocString Saved = "SAVED";
        public static LocString SavedIn = "Saved in {0}";
        public static LocString RecordStopped = "Recording stopped: the colony was closed.";
        public static LocString RecordFailed = "Could not save the recording: {0}";
        public static LocString CompareNone = "Record 60 s now to compare with later.";
        public static LocString CompareWaiting = "Last recording: {0}. Compared once this tab has measured.";
        public static LocString CompareNow = "Now against your recording of {0}: {1}.";
        public static LocString CompareRecorded = "This recording against the one of {0}: {1}.";
        public static LocString CompareSame = "no row moved by 0.05 ms or more";
        /// <summary>One row's change: {0} the row, {1} "+" or "−", {2} the change in ms.</summary>
        public static LocString CompareDelta = "{0} {1}{2:F2} ms";
        /// <summary>The two rows that moved most.</summary>
        public static LocString CompareTwo = "{0}, {1}";
        public static LocString CompareNoMatch = "Not compared: none of your recordings is of this colony with vertical sync {0}.";
        public static LocString CompareRecordedNone = "No earlier recording of this colony with vertical sync {0} to compare with.";
        public static LocString VsyncOnWord = "on";
        public static LocString VsyncOffWord = "off";
        public static LocString Fps2 = "{0} fps";
        public static LocString Ms0 = "{0:F0} ms";
        public static LocString Ms1 = "{0:F1} ms";
        public static LocString Ms2 = "{0:F2} ms";
        public static LocString Seconds0 = "{0:F0} s";
        public static LocString Seconds1 = "{0:F1} s";
        public static LocString Seconds2 = "{0:F2} s";
        public static LocString UnderHundredth = "<0.01 ms";
        public static LocString Percent = "{0}%";
        public static LocString UnderOnePercent = "<1%";
        public static LocString Gb = "{0:F2} GB";
        public static LocString Mb = "{0:F0} MB";

        // Hitches tab.
        public static LocString HitchAverage = "Average";
        public static LocString HitchSlowest = "Slowest 1 frame in 100";
        public static LocString HitchWorst = "Longest frame";
        public static LocString Graph60 = "60 fps";
        public static LocString Graph100 = "0.1 s";
        public static LocString Ago2Min = "2 min ago";
        public static LocString Ago10Min = "10 min ago";
        public static LocString AgoLoaded = "Loaded";
        public static LocString Now = "Now";
        public static LocString LegendStutter = "Stutter";
        public static LocString LegendFreeze = "Freeze";
        public static LocString LegendOther = "Paused or loading";
        public static LocString Range2Min = "2 MIN";
        public static LocString Range10Min = "10 MIN";
        public static LocString RangeSession = "SINCE LOADING";
        public static LocString RecentFreezes = "Latest freezes";
        public static LocString NoFreezes = "No freezes since loading.";
        public static LocString SecondsAgo = "{0} s ago";
        public static LocString MinutesAgo = "{0} min ago";
        public static LocString WhilePaused = "{0}, while paused";
        public static LocString Autosave = "Autosave";
        public static LocString ByCause = "By cause, since loading";
        public static LocString ByCauseFor = "By cause, since loading ({0} min)";
        public static LocString CauseHead = "Cause";
        public static LocString TimesHead = "Times";
        public static LocString WorstHead = "Longest";
        public static LocString TotalHead = "Total";
        public static LocString CauseLoading = "Loading";
        public static LocString CauseFirstFrames = "First frames after loading";
        public static LocString CauseSwitching = "Switching asteroid";
        public static LocString CauseSaving = "Saving";
        public static LocString CauseMemory = "Memory clean-up";
        public static LocString CauseWaiting = "Waiting for simulation";
        public static LocString CauseSettling = "Settling after load";
        public static LocString CauseUnknown = "Unknown";
        public static LocString TimeLost = "Time lost";
        public static LocString LostFreezes = "Freezes (0.1 s or more)";
        public static LocString LostStutters = "Small stutters";
        /// <summary>Time lost to freezes: {0} the time ("2.40 s").</summary>
        public static LocString LostSinceLoading = "{0} since loading";
        /// <summary>Time lost to small stutters: {0} the time, {1} the seconds of play counted.</summary>
        public static LocString LostInSecondsPlay = "{0} in {1} s of play";
        public static LocString LostInMinutesPlay = "{0} in {1} min of play";
        public static LocString LoadingHead = "Loading";
        public static LocString StartToMenu = "Game start to main menu";
        public static LocString LoadingColony = "Loading this colony";
        public static LocString FirstFrames = "First frames after loading";
        public static LocString FirstSave = "First save";
        public static LocString NotMeasured = "Not measured";
        public static LocString NoneYet = "None yet";
        public static LocString HitchNote = "A cause is named only when the game shows it. Counts start when this colony was loaded.";
        public static LocString HitchNoteTimed = "Counts start when this colony was loaded. Waiting for simulation is named only while this window is open.";
        public static LocString HitchNoteMenu = "A cause is named only when the game shows it.";
        public static LocString NoColonyFreezes = "Load a colony to see its freezes.";

        // Verdict titles.
        public static LocString RunningWell = "Running well";
        public static LocString Stuttering = "Stuttering";
        public static LocString NotKeepingUp = "Not keeping up";
        public static LocString Paused = "Paused";
        public static LocString Measuring = "Measuring…";
        public static LocString NoColony = "No colony loaded";

        // Verdict lines ({0} etc. filled in by the window).
        public static LocString WellLine = "{0} fps, and the game keeps up with speed {1}.";
        public static LocString WellScreenLine = "{0} fps, as fast as your {2} Hz screen can show, and the game keeps up with speed {1}.";
        public static LocString StutterLineMinute = "{0} small stutters a minute: single frames that take much longer than the ones around them.";
        public static LocString StutterLineRecent = "{0} small stutters in the last 10 seconds: single frames that take much longer than the ones around them.";
        public static LocString StutterAdvice = "The game still keeps up with speed {0}.";
        public static LocString SlowLine = "The game runs at about {0}% of speed {1}: a game second takes longer than a real second.";
        public static LocString SlowRecoveringLine = "The game was running slower than speed {0} a moment ago and is catching up.";
        public static LocString Recovering = "Catching up";
        public static LocString SlowAdvice = "A lower speed or a smaller colony would let it keep up.";
        public static LocString PausedLine = "The game is paused. The numbers update while it runs.";
        public static LocString PausedAdvice = "Unpause to measure.";
        public static LocString MeasuringLine = "Just loaded: measuring for {0} more seconds of play.";
        public static LocString MeasuringAdvice = "The first seconds after loading are always slower.";
        public static LocString NoColonyLine = "Load a colony to see advice.";

        // Right now.
        public static LocString FrameRate = "Frame rate";
        public static LocString KeepsUpWith = "Keeps up with speed {0}";
        public static LocString KeepsUp = "Keeps up with the speed";
        public static LocString Yes = "Yes";
        public static LocString AboutPercent = "About {0}%";
        public static LocString SmallStutters = "Small stutters";
        public static LocString PerMinute = "{0} a minute";
        public static LocString HeldBackBy = "Held back by";
        public static LocString HeldScreen = "Your screen ({0} Hz)";
        public static LocString HeldLimit = "Frame rate limit ({0} fps)";
        public static LocString HeldWork = "The game's own work";
        public static LocString MeasuringShort = "Measuring…";
        public static LocString PausedShort = "Paused";

        // Colony tab: the measuring pass and the list.
        public static LocString Measure = "MEASURE (20 S)";
        public static LocString MeasureAgain = "MEASURE AGAIN";
        public static LocString MeasuringButton = "MEASURING…";
        public static LocString ScanNever = "Not measured yet.";
        public static LocString ScanPreparing = "Getting ready to measure…";
        public static LocString ScanCounting = "Measuring: {0} s of play left.";
        public static LocString ScanPausedNow = "Measuring stops while the game is paused: {0} s left.";
        public static LocString ScanDoneAgo = "Measured {0} ago at speed {1}, over {2:F0} s of play.";
        public static LocString ScanDoneAgoChanged = "Measured {0} ago (the speed changed while measuring), over {1:F0} s of play.";
        public static LocString AgoSeconds = "{0} s";
        public static LocString AgoMinutes = "{0} min";
        public static LocString ScanMcCore = "Not available while McCore runs: McCore has its own monitor.";
        public static LocString ScanFailed = "The measurement could not be completed.";
        public static LocString FindingsHeading = "What this colony's measurements show";
        public static LocString FindingsNone = "Nothing in this colony's measurements stands out.";
        public static LocString FindingsNoneYet = "Nothing stands out so far. Measure to see what costs the most.";
        public static LocString CostHeading = "What costs the most in this colony";
        public static LocString CostSub = "measured at speed {0}, {1:F1} ms a frame ({2:F0} fps)";
        public static LocString CostNever = "Press MEASURE: for 20 s of play, each part of the game's work is timed in this colony, then the timers come out again.";
        public static LocString CostPreparing = "Getting ready: putting the timers in…";
        public static LocString CostCounting = "Measuring… {0} s of play left. Keep the game running.";
        public static LocString ColGroup = "Part of the colony";
        public static LocString ColCount = "How many";
        public static LocString ColMsFrame = "ms a frame";
        public static LocString ColShareWord = "Share";
        public static LocString ColEach = "Each (avg.)";
        public static LocString ColGain = "If all gone";
        public static LocString GainAtMost = "≈ +{0:F0} fps";
        public static LocString GainUnderOne = "≈ +0 fps";
        public static LocString MicroEach = "{0:F1} µs";
        public static LocString MicroEach0 = "{0:F0} µs";
        public static LocString NanoEach = "{0:F0} ns";
        public static LocString TotalRow = "The whole frame";
        public static LocString CostNote = "Each (avg.): the time divided by how many there are; removing some can save more or less than that. If all gone: the frame rate without that part's own measured work, everything else the same (shown only while the game's own work, not your screen, sets the frame rate). Checked on a test colony: removing all critters gave +10 to +15 fps where this showed +12. Duplicants get no figure: removing half of them gave more than their own work, because their animations, drawing and path finding are in other rows.";
        public static LocString CostNotTimed = "Not timed here (another mod or a Moono tweak relies on them; their time is in \"Other game work\"): {0}.";
        public static LocString ModTag = "{0} (mod: {1})";

        public static LocString GroupDuplicants = "Duplicants";
        public static LocString GroupCritters = "Critters and robots";
        public static LocString GroupPlants = "Plants";
        public static LocString GroupLoose = "Loose items";
        public static LocString GroupStorage = "Storage and deliveries";
        public static LocString GroupPipes = "Pipes and vents";
        public static LocString GroupRails = "Conveyor rails";
        public static LocString GroupPower = "Power grid";
        public static LocString GroupAutomation = "Automation";
        public static LocString GroupRockets = "Rockets and space";
        public static LocString GroupRooms = "Rooms and decor";
        public static LocString GroupDoors = "Doors";
        public static LocString GroupBuildings = "Buildings (other)";
        public static LocString GroupPaths = "Path finding";
        public static LocString GroupSim = "Gases, liquids and heat";
        public static LocString GroupAnim = "Animations and input";
        public static LocString GroupWorld = "Preparing the world picture";
        public static LocString GroupOther = "Other game work";
        public static LocString GroupDrawing = "Drawing and the rest";
        public static LocString GroupSelf = "This window's measuring";

        // The unit of each group's count (plural), where the count is shown.
        public static LocString UnitDuplicants = "Duplicants";
        public static LocString UnitCritters = "critters";
        public static LocString UnitPlants = "plants";
        public static LocString UnitItems = "items";
        public static LocString UnitStorage = "storage buildings";
        public static LocString UnitPipes = "pipe pieces";
        public static LocString UnitRails = "rail pieces";
        public static LocString UnitWires = "wire pieces";
        public static LocString UnitAutomation = "automation wires";
        public static LocString UnitRockets = "rockets";
        public static LocString UnitRooms = "rooms";
        public static LocString UnitDoors = "doors";
        public static LocString UnitBuildings = "buildings";
        public static LocString UnitMovers = "movers";

        public static LocString PartPipeFlow = "Gas and liquid flow in pipes";
        public static LocString PartPipeRailGap = "Gas and liquid flow, and items moving on rails (one figure here)";
        public static LocString CostGapNote = "Under Moono, gas and liquid flow and items moving on rails are measured as one figure (in Pipes and vents), so a Moono tweak that relies on them keeps working.";
        public static LocString PartPipeHeat = "Heat of what is in pipes";
        public static LocString PartPipeGerms = "Germs in pipes";
        public static LocString PartPipeDraw = "Drawing pipe contents";
        public static LocString PartRailFlow = "Items moving on rails";
        public static LocString PartRailDraw = "Drawing items on rails";
        public static LocString PartPowerSim = "Circuits and batteries";
        public static LocString PartPowerFrame = "Circuit checks every frame";
        public static LocString PartLogic = "Automation signals";
        public static LocString PartNavGrid = "Updating where things can walk";
        public static LocString PartPathFrame = "Path map updates";
        public static LocString PartPathProbe = "Path searches (the game's own thread)";
        public static LocString PartMoveTrack = "Tracking moving objects";
        public static LocString PartSimApply = "Applying the simulation's results";
        public static LocString PartWait = "Waiting for the simulation step";
        public static LocString PartBrainDupe = "Choosing what to do next";
        public static LocString PartBrainCritter = "Critters choosing what to do next";
        public static LocString PartPlantAbsorb = "Plants taking in gases and liquids";
        public static LocString PartFetch = "Finding items to fetch";
        public static LocString PartAccum = "Flow and power meters";
        public static LocString PartGameUpdate = "Game update: other work";
        public static LocString PartLateUpdate = "Late game update: other work";
        public static LocString PartScheduler = "Update scheduler";
        public static LocString PartAnim = "Animations, input and animation events";
        public static LocString PartWorld = "Tiles, gas and liquid layers";
        public static LocString PartDrawing = "Drawing, waiting for the screen, untimed scripts";
        public static LocString PartSelf = "Timers of this window";
        public static LocString PartUnnamed = "Other (game part: {0})";
        public static LocString PartUnnamedErrand = "Other errand (game part: {0})";
        /// <summary>A part's plain name, or a mod's type, run as an errand.</summary>
        public static LocString PartErrand = "{0} (errand)";

        // Findings (texts; what triggers each and its threshold are in PerfFindings.Rules).
        public static LocString FAutosaveTitle = "Each autosave freezes the game for {0:F1} s";
        public static LocString FAutosaveBody = "Measured {0} since loading (longest {1:F1} s). The game saves every {2}: at speed {3} that is about {4:F0} s frozen per hour of play. Options, Game, Autosave frequency sets how often it saves.";
        public static LocString FAutosaveOnce = "once";
        public static LocString FAutosaveTimes = "{0} times";
        public static LocString FCycle = "cycle";
        public static LocString FCycles = "{0} cycles";
        public static LocString FScreenTitle = "Your screen holds the game at {0} fps";
        public static LocString FScreenBody = "In the last measurement the game's own work took {0:F1} ms of each {1:F1} ms frame. On that work alone it could reach at most about {2:F0} fps (drawing the picture is not included in that). Vertical sync, on the Frame tab, is what makes frames wait for the screen.";
        public static LocString FSlowTitle = "The game does not keep up with speed {0}";
        public static LocString FSlowBody = "It reaches {0:F1}× game speed instead of {1}× ({2}%).";
        public static LocString FSlowBodyLower = "It reaches {0:F1}× game speed instead of {1}× ({2}%). Speed {3} asks for {3}×, which is less than it reaches now.";
        public static LocString FMemoryTitle = "Memory clean-ups paused the game {0} times";
        public static LocString FMemoryBody = "Since loading: the longest {0:F0} ms, {1:F1} s in all. The Hitches tab lists them under \"Memory clean-up\".";
        public static LocString FLoadingTitle = "Loading this colony took {0:F0} s";
        public static LocString FLoadingBody = "Measured from the start of the load until the colony was on screen.";
        public static LocString FGroupTitle = "{0} take {1}% of each frame";
        public static LocString FGroupBody = "{0:F1} ms of {1:F1} ms in the last measurement.";
        public static LocString FGroupBodyEach = "{0:F1} ms of {1:F1} ms in the last measurement: {2} {3}, about {4} each.";
        public static LocString FGroupGain = " Without that work, everything else the same: about {0:F0} fps more.";
        public static LocString FWaitTitle = "{0}% of each frame waits for the simulation";
        public static LocString FWaitBody = "{0:F1} ms a frame: gases, liquids and heat are worked out in steps, and the game cannot go on until each step is done. The row \"Gases, liquids and heat\" below shows this work (open it: \"Waiting for the simulation step\" is the wait), and the Hitches tab shows how often it makes the game stutter.";
        public static LocString FStutterTitle = "Most stutters come while {0}";
        public static LocString FStutterBody = "{0} of {1} stutters and freezes since loading ({2}%).";
        public static LocString FStutterBodyScan = "{0} of {1} stutters and freezes during the last measurement ({2}%).";
        // What follows "Most stutters come while", per cause (HitchCause order).
        public static LocString StutterWordLoading = "loading";
        public static LocString StutterWordFirstFrames = "the game starts after loading";
        public static LocString StutterWordSwitching = "switching asteroid";
        public static LocString StutterWordSaving = "saving";
        public static LocString StutterWordMemory = "memory is cleaned up";
        public static LocString StutterWordWaiting = "waiting for the simulation (gases, liquids, heat)";
        public static LocString StutterWordSettling = "settling after load";
        public static LocString StutterWordUnknown = "for unknown reasons";
        public static LocString FSlowNextRows = " The rows below show which parts of this colony take the most time.";
        public static LocString FSlowNextMeasure = " Press MEASURE to see which parts of this colony take the most time.";
        public static LocString FGroupNext = " Click its row below to see its largest parts.";
        // What the player can look at next, per stutter cause (the others have nothing true to add).
        public static LocString StutterNextSwitching = " Each switch to another asteroid causes some; the Hitches tab lists them under \"Switching asteroid\".";
        public static LocString StutterNextSaving = " The Hitches tab lists them under \"Saving\". Options, Game, Autosave frequency sets how often the game saves.";
        public static LocString StutterNextMemory = " The Hitches tab lists them under \"Memory clean-up\" with their length.";
        public static LocString StutterNextWaiting = " In those frames the game waited for its gas, liquid and heat calculations before it could go on. The row \"Gases, liquids and heat\" below shows how long that work takes, and the Hitches tab lists the stutters under \"Waiting for simulation\".";
        public static LocString FModTitle = "The mod \"{0}\" takes {1}% of each frame";
        public static LocString FModBody = "{0:F2} ms a frame in its own objects' updates (work it adds inside the game's code is not counted here). Its parts are marked \"(mod: {1})\" in the rows below. Turning the mod off in the Mods menu removes this work, along with what the mod does.";
        public static LocString FSwitchTitle = "Switching asteroid froze the game {0} times";
        public static LocString FSwitchBody = "Since loading: the longest {0:F0} ms, {1:F1} s in all. Each switch to another asteroid causes one; the Hitches tab lists them under \"Switching asteroid\".";
        public static LocString FDrawTitle = "Drawing and the rest take {0}% of each frame";
        public static LocString FDrawBody = "{0:F1} ms: drawing the picture, waiting for the graphics card, and scripts that are not timed here.";
        public static LocString RunningWellFindings = "See what this colony's measurements show below.";
        public static LocString RunningWellNothing = "Nothing in this colony's measurements stands out.";
        public static LocString RunningWellUnmeasured = "Press MEASURE to see what costs the most in this colony.";
        public static LocString MoonoShort = "Moono, a replacement engine for this game made by other players. Measured on one test colony and PC: about 40 → 170 fps at speed 3, loading about 42 → 17 s.";
        public static LocString MoonoButton = "OPEN ITS WORKSHOP PAGE";

        // ---- Lists by index ----

        private static LocString FrameRowText(int row)
        {
            switch (row)
            {
                case 0: return FrameRowGame;
                case 1: return FrameRowWait;
                case 2: return FrameRowLate;
                case 3: return FrameRowAnim;
                case 4: return FrameRowWorld;
                case 5: return FrameRowDrawing;
                default: return FrameRowSelf;
            }
        }

        private static LocString FrameSubRowText(int sub)
        {
            switch (sub)
            {
                case 0: return FrameSubTick;
                case 1: return FrameSub33;
                case 2: return FrameSub200;
                case 3: return FrameSub1000;
                case 4: return FrameSub4000;
                default: return FrameSubRest;
            }
        }

        private static LocString CauseText(int cause)
        {
            switch ((HitchCause)cause)
            {
                case HitchCause.Loading: return CauseLoading;
                case HitchCause.FirstFrames: return CauseFirstFrames;
                case HitchCause.Switching: return CauseSwitching;
                case HitchCause.Saving: return CauseSaving;
                case HitchCause.Memory: return CauseMemory;
                case HitchCause.Waiting: return CauseWaiting;
                case HitchCause.Settling: return CauseSettling;
                default: return CauseUnknown;
            }
        }

        private static LocString GroupText(int g)
        {
            switch (g)
            {
                case PerfGroups.Duplicants: return GroupDuplicants;
                case PerfGroups.Critters: return GroupCritters;
                case PerfGroups.Plants: return GroupPlants;
                case PerfGroups.Loose: return GroupLoose;
                case PerfGroups.Storage: return GroupStorage;
                case PerfGroups.Pipes: return GroupPipes;
                case PerfGroups.Rails: return GroupRails;
                case PerfGroups.Power: return GroupPower;
                case PerfGroups.Automation: return GroupAutomation;
                case PerfGroups.Rockets: return GroupRockets;
                case PerfGroups.Rooms: return GroupRooms;
                case PerfGroups.Doors: return GroupDoors;
                case PerfGroups.Buildings: return GroupBuildings;
                case PerfGroups.Paths: return GroupPaths;
                case PerfGroups.Sim: return GroupSim;
                case PerfGroups.Anim: return GroupAnim;
                case PerfGroups.World: return GroupWorld;
                case PerfGroups.Other: return GroupOther;
                case PerfGroups.Drawing: return GroupDrawing;
                default: return GroupSelf;
            }
        }

        /// <summary>The Frame tab's row <paramref name="row"/> (PerfFrame.Row*).</summary>
        public static string FrameRow(int row) => FrameRowText(row);

        /// <summary>The sub-rows of "Game update", by update rate.</summary>
        public static string FrameSubRow(int sub) => FrameSubRowText(sub);

        /// <summary>A hitch cause's name (<see cref="HitchCause"/> order).</summary>
        public static string CauseName(int cause) => CauseText(cause);

        /// <summary>A group of the Colony tab's cost list (<see cref="PerfGroups"/>).</summary>
        public static string GroupName(int g) => GroupText(g);

        /// <summary>The unit of a group's count (plural), or null when the count is not shown.</summary>
        public static string GroupUnit(int g)
        {
            switch (g)
            {
                case PerfGroups.Duplicants: return UnitDuplicants;
                case PerfGroups.Critters: return UnitCritters;
                case PerfGroups.Plants: return UnitPlants;
                case PerfGroups.Loose: return UnitItems;
                case PerfGroups.Storage: return UnitStorage;
                case PerfGroups.Pipes: return UnitPipes;
                case PerfGroups.Rails: return UnitRails;
                case PerfGroups.Power: return UnitWires;
                case PerfGroups.Automation: return UnitAutomation;
                case PerfGroups.Rockets: return UnitRockets;
                case PerfGroups.Rooms: return UnitRooms;
                case PerfGroups.Doors: return UnitDoors;
                case PerfGroups.Buildings: return UnitBuildings;
                case PerfGroups.Paths: return UnitMovers;
                default: return null;
            }
        }

        /// <summary>What follows "Most stutters come while" for a cause.</summary>
        public static string StutterCauseWord(int cause)
        {
            switch ((HitchCause)cause)
            {
                case HitchCause.Loading: return StutterWordLoading;
                case HitchCause.FirstFrames: return StutterWordFirstFrames;
                case HitchCause.Switching: return StutterWordSwitching;
                case HitchCause.Saving: return StutterWordSaving;
                case HitchCause.Memory: return StutterWordMemory;
                case HitchCause.Waiting: return StutterWordWaiting;
                case HitchCause.Settling: return StutterWordSettling;
                default: return StutterWordUnknown;
            }
        }

        /// <summary>Where to look next for a stutter cause (with its leading space), or "" when there is nothing true to add.</summary>
        public static string StutterNext(int cause)
        {
            switch ((HitchCause)cause)
            {
                case HitchCause.Switching: return StutterNextSwitching;
                case HitchCause.Saving: return StutterNextSaving;
                case HitchCause.Memory: return StutterNextMemory;
                case HitchCause.Waiting: return StutterNextWaiting;
                default: return string.Empty;
            }
        }

        // ---- English, for the report and the log ----

        public static string FrameRowEnglish(int row) => Translations.EnglishOf(FrameRowText(row));

        public static string FrameSubRowEnglish(int sub) => Translations.EnglishOf(FrameSubRowText(sub));

        public static string CauseNameEnglish(int cause) => Translations.EnglishOf(CauseText(cause));

        public static string GroupNameEnglish(int g) => Translations.EnglishOf(GroupText(g));
    }
}
