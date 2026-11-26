namespace GravitasToolkit.Features.PerfMonitor
{
    /// <summary>Player-facing text of the frame rate badge and the Performance window (English, plain words).</summary>
    internal static class PerfText
    {
        public const string Fps = "fps";
        public const string Title = "PERFORMANCE";
        public const string TabColony = "COLONY";
        public const string TabFrame = "FRAME";
        public const string TabHitches = "HITCHES";
        public const string Close = "Close";

        // Frame tab.
        public const string BoxFrameRate = "Frame rate";
        public const string BoxAverageFrame = "Average frame";
        public const string BoxSpeed = "Game speed reached";
        public const string SpeedReached = "{0:F1}×";
        public const string WhereHeading = "Where each frame goes, last 10 s";
        public const string WhereHeadingFor = "Where each frame goes, last {0} s";
        public const string ColMs = "ms";
        public const string ColShare = "share";
        public static readonly string[] FrameRows =
        {
            "Game update",
            "Waiting for the simulation",
            "Late game update",
            "Animations and input",
            "Preparing the world picture",
            "Drawing and the rest",
            "This window's own timers",
        };
        public static readonly string[] FrameSubRows =
        {
            "Every 1/60 s of game time",
            "Every 1/30 s",
            "Every 0.2 s",
            "Every second",
            "Every 4 seconds",
            "Pipes, power and the rest",
        };
        public const string NotTimed = "not timed";
        public const string FrameNoColony = "Load a colony to see where each frame goes.";
        public const string FrameStarting = "Starting the timers…";
        public const string FrameMeasuring = "Measuring: {0} more seconds.";
        public const string FrameRestNote = "\"Drawing and the rest\" is what is left: drawing the picture, waiting for the screen, other scripts.";
        public const string FrameMcCore = "Not available while McCore runs: McCore has its own monitor.";
        public const string FrameNotAll = "Some parts are not timed here; their time is in \"Drawing and the rest\".";
        public const string SpreadHeading = "Frame time spread, last 2 min of play";
        public const string SpreadTypical = "Typical (median)";
        public const string SpreadNine = "9 frames in 10 under";
        public const string SpreadNinetyNine = "99 in 100 under";
        public const string SpreadLongest = "Longest";
        public const string MemoryHeading = "Memory";
        public const string MemoryInUse = "Managed memory in use";
        public const string MemoryCleanups = "Clean-ups in the last minute";
        public const string MemorySmallFull = "{0} small, {1} full";
        public const string MemoryLongest = "Longest clean-up pause, 2 min";
        public const string NotReported = "Not reported";
        public const string ProcessorHeading = "Processor";
        public const string ProcessorCores = "Logical cores";
        public const string ProcessorUse = "Game's use of all cores, 10 s";
        public const string VsyncLabel = "Vertical sync";
        public const string VsyncOn = "On";
        public const string VsyncOff = "Off";
        public const string VsyncTurnOff = "TURN OFF";
        public const string VsyncTurnOn = "TURN ON";
        public const string VsyncExplain = "On: frames wait for your screen. Off: more frames, the picture may tear.";
        public const string VsyncByMoono = "Set by Moono (its launch option or its Tweaks menu); change it there.";
        public const string VsyncMoonoValue = "{0}, set by Moono";
        public const string MoonoLine = "More speed: see the Moono card on the Colony tab.";
        public const string CopyReport = "COPY REPORT";
        public const string Copied = "COPIED";
        public const string Record = "RECORD 60 S";
        public const string Recording = "RECORDING {0} S";
        public const string Saved = "SAVED";
        public const string SavedIn = "Saved in {0}";
        public const string RecordStopped = "Recording stopped: the colony was closed.";
        public const string RecordFailed = "Could not save the recording: {0}";
        public const string CompareNone = "Record 60 s now to compare with later.";
        public const string CompareWaiting = "Last recording: {0}. Compared once this tab has measured.";
        public const string CompareNow = "Now against your recording of {0}: {1}.";
        public const string CompareRecorded = "This recording against the one of {0}: {1}.";
        public const string CompareSame = "no row moved by 0.05 ms or more";
        public const string CompareNoMatch = "Not compared: none of your recordings is of this colony with vertical sync {0}.";
        public const string CompareRecordedNone = "No earlier recording of this colony with vertical sync {0} to compare with.";
        public const string VsyncOnWord = "on";
        public const string VsyncOffWord = "off";
        public const string Fps2 = "{0} fps";
        public const string Ms1 = "{0:F1} ms";
        public const string Ms2 = "{0:F2} ms";
        public const string UnderHundredth = "<0.01 ms";
        public const string Percent = "{0}%";
        public const string Gb = "{0:F2} GB";
        public const string Mb = "{0:F0} MB";

        // Hitches tab.
        public const string HitchAverage = "Average";
        public const string HitchSlowest = "Slowest 1 frame in 100";
        public const string HitchWorst = "Longest frame";
        public const string Graph60 = "60 fps";
        public const string Graph100 = "0.1 s";
        public const string Ago2Min = "2 min ago";
        public const string Ago10Min = "10 min ago";
        public const string AgoLoaded = "Loaded";
        public const string Now = "Now";
        public const string LegendStutter = "Stutter";
        public const string LegendFreeze = "Freeze";
        public const string LegendOther = "Paused or loading";
        public const string Range2Min = "2 MIN";
        public const string Range10Min = "10 MIN";
        public const string RangeSession = "SINCE LOADING";
        public const string RecentFreezes = "Latest freezes";
        public const string NoFreezes = "No freezes since loading.";
        public const string SecondsAgo = "{0} s ago";
        public const string MinutesAgo = "{0} min ago";
        public const string WhilePaused = "{0}, while paused";
        public const string Autosave = "Autosave";
        public const string ByCause = "By cause, since loading";
        public const string ByCauseFor = "By cause, since loading ({0} min)";
        public const string CauseHead = "Cause";
        public const string TimesHead = "Times";
        public const string WorstHead = "Longest";
        public const string TotalHead = "Total";
        public static readonly string[] CauseNames =
        {
            "Loading",
            "First frames after loading",
            "Switching asteroid",
            "Saving",
            "Memory clean-up",
            "Waiting for simulation",
            "Settling after load",
            "Unknown",
        };
        public const string TimeLost = "Time lost";
        public const string LostFreezes = "Freezes (0.1 s or more)";
        public const string LostStutters = "Small stutters";
        public const string InSeconds = "in {0} s";
        public const string InMinutes = "in {0} min";
        public const string SinceLoading = "since loading";
        public const string InSecondsPlay = "in {0} s of play";
        public const string InMinutesPlay = "in {0} min of play";
        public const string LoadingHead = "Loading";
        public const string StartToMenu = "Game start to main menu";
        public const string LoadingColony = "Loading this colony";
        public const string FirstFrames = "First frames after loading";
        public const string FirstSave = "First save";
        public const string NotMeasured = "Not measured";
        public const string NoneYet = "None yet";
        public const string HitchNote = "A cause is named only when the game shows it. Counts start when this colony was loaded.";
        public const string HitchNoteTimed = "Counts start when this colony was loaded. Waiting for simulation is named only while this window is open.";
        public const string HitchNoteMenu = "A cause is named only when the game shows it.";
        public const string NoColonyFreezes = "Load a colony to see its freezes.";

        // Verdict titles.
        public const string RunningWell = "Running well";
        public const string Stuttering = "Stuttering";
        public const string NotKeepingUp = "Not keeping up";
        public const string Paused = "Paused";
        public const string Measuring = "Measuring…";
        public const string NoColony = "No colony loaded";

        // Verdict lines ({0} etc. filled in by the window).
        public const string WellLine = "{0} fps, and the game keeps up with speed {1}.";
        public const string WellScreenLine = "{0} fps, as fast as your {2} Hz screen can show, and the game keeps up with speed {1}.";
        public const string WellAdvice = "You don't need to change anything.";
        public const string StutterLineMinute = "{0} small stutters a minute: single frames that take much longer than the ones around them.";
        public const string StutterLineRecent = "{0} small stutters in the last 10 seconds: single frames that take much longer than the ones around them.";
        public const string StutterAdvice = "The game still keeps up with speed {0}.";
        public const string SlowLine = "The game runs at about {0}% of speed {1}: a game second takes longer than a real second.";
        public const string SlowRecoveringLine = "The game was running slower than speed {0} a moment ago and is catching up.";
        public const string Recovering = "Catching up";
        public const string SlowAdvice = "A lower speed or a smaller colony would let it keep up.";
        public const string PausedLine = "The game is paused. The numbers update while it runs.";
        public const string PausedAdvice = "Unpause to measure.";
        public const string MeasuringLine = "Just loaded: measuring for {0} more seconds of play.";
        public const string MeasuringAdvice = "The first seconds after loading are always slower.";
        public const string NoColonyLine = "Load a colony to see advice.";

        // Right now.
        public const string RightNow = "Right now";
        public const string FrameRate = "Frame rate";
        public const string KeepsUpWith = "Keeps up with speed {0}";
        public const string KeepsUp = "Keeps up with the speed";
        public const string Yes = "Yes";
        public const string AboutPercent = "About {0}%";
        public const string SmallStutters = "Small stutters";
        public const string PerMinute = "{0} a minute";
        public const string HeldBackBy = "Held back by";
        public const string HeldScreen = "Your screen ({0} Hz)";
        public const string HeldLimit = "Frame rate limit ({0} fps)";
        public const string HeldWork = "The game's own work";
        public const string Dash = "–";
        public const string MeasuringShort = "Measuring…";
        public const string PausedShort = "Paused";

        // Your colony.
        public const string YourColonyCycle = "Your colony, cycle {0}";
        public const string YourColony = "Your colony";
        public const string Duplicants = "Duplicants";
        public const string Critters = "Critters";
        public const string LooseItems = "Loose items";
        public const string Buildings = "Buildings";
        public const string Utilities = "Pipes, wires, rails";
        public const string Asteroids = "Asteroids discovered";

        // Footer.
        public const string Note = "Advice is shown only where the gain was measured.";
        public const string CountedAgo = "Counted {0} s ago";
        public const string CountedNever = "Not counted yet";
        public const string ScanAgain = "SCAN AGAIN";
        public const string Scanned = "SCANNED";

        // Colony tab: the measuring pass and the list.
        public const string Measure = "MEASURE (20 S)";
        public const string MeasureAgain = "MEASURE AGAIN";
        public const string MeasuringButton = "MEASURING…";
        public const string ScanNever = "Not measured yet.";
        public const string ScanPreparing = "Getting ready to measure…";
        public const string ScanCounting = "Measuring: {0} s of play left.";
        public const string ScanPausedNow = "Measuring stops while the game is paused: {0} s left.";
        public const string ScanDoneAgo = "Measured {0} ago at speed {1}, over {2:F0} s of play.";
        public const string ScanDoneAgoChanged = "Measured {0} ago (the speed changed while measuring), over {1:F0} s of play.";
        public const string AgoSeconds = "{0} s";
        public const string AgoMinutes = "{0} min";
        public const string ScanMcCore = "Not available while McCore runs: McCore has its own monitor.";
        public const string ScanFailed = "The measurement could not be completed.";
        public const string FindingsHeading = "What this colony's measurements show";
        public const string FindingsNone = "Nothing in this colony's measurements stands out.";
        public const string FindingsNoneYet = "Nothing stands out so far. Measure to see what costs the most.";
        public const string CostHeading = "What costs the most in this colony";
        public const string CostSub = "measured at speed {0}, {1:F1} ms a frame ({2:F0} fps)";
        public const string CostNever = "Press MEASURE: for 20 s of play, each part of the game's work is timed in this colony, then the timers come out again.";
        public const string CostPreparing = "Getting ready: putting the timers in…";
        public const string CostCounting = "Measuring… {0} s of play left. Keep the game running.";
        public const string ColGroup = "Part of the colony";
        public const string ColCount = "How many";
        public const string ColMsFrame = "ms a frame";
        public const string ColShareWord = "Share";
        public const string ColEach = "Each (avg.)";
        public const string ColGain = "If all gone";
        public const string GainAtMost = "≈ +{0:F0} fps";
        public const string GainUnderOne = "≈ +0 fps";
        public const string MicroEach = "{0:F1} µs";
        public const string MicroEach0 = "{0:F0} µs";
        public const string NanoEach = "{0:F0} ns";
        public const string TotalRow = "The whole frame";
        public const string CostNote = "Each (avg.): the time divided by how many there are; removing some can save more or less than that. If all gone: the frame rate without that part's own measured work, everything else the same (shown only while the game's own work, not your screen, sets the frame rate). Checked on a test colony: removing all critters gave +10 to +15 fps where this showed +12. Duplicants get no figure: removing half of them gave more than their own work, because their animations, drawing and path finding are in other rows.";
        public const string CostNotTimed = "Not timed here (another mod or a Moono tweak relies on them; their time is in \"Other game work\"): {0}.";
        public const string ModTag = "{0} (mod: {1})";
        public const string Expand = "+";
        public const string Collapse = "–";

        public static readonly string[] GroupNames =
        {
            "Duplicants",
            "Critters and robots",
            "Plants",
            "Loose items",
            "Storage and deliveries",
            "Pipes and vents",
            "Conveyor rails",
            "Power grid",
            "Automation",
            "Rockets and space",
            "Rooms and decor",
            "Doors",
            "Buildings (other)",
            "Path finding",
            "Gases, liquids and heat",
            "Animations and input",
            "Preparing the world picture",
            "Other game work",
            "Drawing and the rest",
            "This window's measuring",
        };

        /// <summary>The unit of each group's count (plural), or null when the count is not shown.</summary>
        public static readonly string[] GroupUnits =
        {
            "Duplicants", "critters", "plants", "items", "storage buildings", "pipe pieces", "rail pieces", "wire pieces",
            "automation wires", "rockets", "rooms", "doors", "buildings", "movers", null, null, null, null, null, null,
        };

        public const string PartPipeFlow = "Gas and liquid flow in pipes";
        public const string PartPipeRailGap = "Gas and liquid flow, and items moving on rails (one figure here)";
        public const string CostGapNote = "Under Moono, gas and liquid flow and items moving on rails are measured as one figure (in Pipes and vents), so a Moono tweak that relies on them keeps working.";
        public const string PartPipeHeat = "Heat of what is in pipes";
        public const string PartPipeGerms = "Germs in pipes";
        public const string PartPipeDraw = "Drawing pipe contents";
        public const string PartRailFlow = "Items moving on rails";
        public const string PartRailDraw = "Drawing items on rails";
        public const string PartPowerSim = "Circuits and batteries";
        public const string PartPowerFrame = "Circuit checks every frame";
        public const string PartLogic = "Automation signals";
        public const string PartNavGrid = "Updating where things can walk";
        public const string PartPathFrame = "Path map updates";
        public const string PartPathProbe = "Path searches (the game's own thread)";
        public const string PartMoveTrack = "Tracking moving objects";
        public const string PartSimApply = "Applying the simulation's results";
        public const string PartWait = "Waiting for the simulation step";
        public const string PartBrainDupe = "Choosing what to do next";
        public const string PartBrainCritter = "Critters choosing what to do next";
        public const string PartPlantAbsorb = "Plants taking in gases and liquids";
        public const string PartFetch = "Finding items to fetch";
        public const string PartAccum = "Flow and power meters";
        public const string PartGameUpdate = "Game update: other work";
        public const string PartLateUpdate = "Late game update: other work";
        public const string PartScheduler = "Update scheduler";
        public const string PartAnim = "Animations, input and animation events";
        public const string PartWorld = "Tiles, gas and liquid layers";
        public const string PartDrawing = "Drawing, waiting for the screen or graphics card, untimed scripts";
        public const string PartSelf = "Timers of this window";
        public const string PartUnnamed = "Other (game part: {0})";
        public const string PartUnnamedErrand = "Other errand (game part: {0})";

        // Findings (texts; what triggers each and its threshold are in PerfFindings.Rules).
        public const string FAutosaveTitle = "Each autosave freezes the game for {0:F1} s";
        public const string FAutosaveBody = "Measured {0} since loading (longest {1:F1} s). The game saves every {2}: at speed {3} that is about {4:F0} s frozen per hour of play. Options, Game, Autosave frequency sets how often it saves.";
        public const string FAutosaveOnce = "once";
        public const string FAutosaveTimes = "{0} times";
        public const string FCycle = "cycle";
        public const string FCycles = "{0} cycles";
        public const string FScreenTitle = "Your screen holds the game at {0} fps";
        public const string FScreenBody = "In the last measurement the game's own work took {0:F1} ms of each {1:F1} ms frame. On that work alone it could reach at most about {2:F0} fps (drawing the picture is not included in that). Vertical sync, on the Frame tab, is what makes frames wait for the screen.";
        public const string FSlowTitle = "The game does not keep up with speed {0}";
        public const string FSlowBody = "It reaches {0:F1}× game speed instead of {1}× ({2}%).";
        public const string FSlowBodyLower = "It reaches {0:F1}× game speed instead of {1}× ({2}%). Speed {3} asks for {3}×, which is less than it reaches now.";
        public const string FMemoryTitle = "Memory clean-ups paused the game {0} times";
        public const string FMemoryBody = "Since loading: the longest {0:F0} ms, {1:F1} s in all. The Hitches tab lists them under \"Memory clean-up\".";
        public const string FLoadingTitle = "Loading this colony took {0:F0} s";
        public const string FLoadingBody = "Measured from the start of the load until the colony was on screen.";
        public const string FGroupTitle = "{0} take {1}% of each frame";
        public const string FGroupBody = "{0:F1} ms of {1:F1} ms in the last measurement.";
        public const string FGroupBodyEach = "{0:F1} ms of {1:F1} ms in the last measurement: {2} {3}, about {4} each.";
        public const string FGroupGain = " Without that work, everything else the same: about {0:F0} fps more.";
        public const string FWaitTitle = "{0}% of each frame waits for the simulation";
        public const string FWaitBody = "{0:F1} ms a frame: gases, liquids and heat are worked out in steps, and the game cannot go on until each step is done. The row \"Gases, liquids and heat\" below shows this work (open it: \"Waiting for the simulation step\" is the wait), and the Hitches tab shows how often it makes the game stutter.";
        public const string FStutterTitle = "Most stutters come while {0}";
        public const string FStutterBody = "{0} of {1} stutters and freezes since loading ({2}%).";
        public const string FStutterBodyScan = "{0} of {1} stutters and freezes during the last measurement ({2}%).";
        public static readonly string[] StutterCauseWords =
        {
            "loading", "the game starts after loading", "switching asteroid", "saving", "memory is cleaned up", "waiting for the simulation (gases, liquids, heat)", "settling after load", "for unknown reasons",
        };
        public const string FSlowNextRows = " The rows below show which parts of this colony take the most time.";
        public const string FSlowNextMeasure = " Press MEASURE to see which parts of this colony take the most time.";
        public const string FGroupNext = " Click its row below to see its largest parts.";
        /// <summary>What the player can look at next, per stutter cause (same order as <see cref="StutterCauseWords"/>); empty when there is nothing true to add.</summary>
        public static readonly string[] StutterNext =
        {
            "",
            "",
            " Each switch to another asteroid causes some; the Hitches tab lists them under \"Switching asteroid\".",
            " The Hitches tab lists them under \"Saving\". Options, Game, Autosave frequency sets how often the game saves.",
            " The Hitches tab lists them under \"Memory clean-up\" with their length.",
            " In those frames the game waited for its gas, liquid and heat calculations before it could go on. The row \"Gases, liquids and heat\" below shows how long that work takes, and the Hitches tab lists the stutters under \"Waiting for simulation\".",
            "",
            "",
        };        public const string FModTitle = "The mod \"{0}\" takes {1}% of each frame";
        public const string FModBody = "{0:F2} ms a frame in its own objects' updates (work it adds inside the game's code is not counted here). Its parts are marked \"(mod: {1})\" in the rows below. Turning the mod off in the Mods menu removes this work, along with what the mod does.";
        public const string FSwitchTitle = "Switching asteroid froze the game {0} times";
        public const string FSwitchBody = "Since loading: the longest {0:F0} ms, {1:F1} s in all. Each switch to another asteroid causes one; the Hitches tab lists them under \"Switching asteroid\".";
        public const string FDrawTitle = "Drawing and the rest take {0}% of each frame";
        public const string FDrawBody = "{0:F1} ms: drawing the picture, waiting for the graphics card, and scripts that are not timed here.";
        public const string RunningWellFindings = "See what this colony's measurements show below.";
        public const string RunningWellNothing = "Nothing in this colony's measurements stands out.";
        public const string RunningWellUnmeasured = "Press MEASURE to see what costs the most in this colony.";
        public const string MoonoShort = "Moono, a replacement engine for this game made by other players. Measured on one test colony and PC: about 40 → 170 fps at speed 3, loading about 42 → 17 s.";

        // The Moono card (shown only when the game is not running on Moono).
        public const string MoonoTitle = "More speed: Moono";
        public const string MoonoBody = "Moono is a replacement engine for this game, made by other players. Measured on our test colony on one PC (Ryzen 7 7800X3D): about 40 fps became about 170 at speed 3, and loading went from about 42 s to about 17 s. Results differ per colony and PC.";
        public const string MoonoButton = "OPEN ITS WORKSHOP PAGE";
        public const string MoonoUrl = "https://steamcommunity.com/sharedfiles/filedetails/?id=3837112063";
    }
}
