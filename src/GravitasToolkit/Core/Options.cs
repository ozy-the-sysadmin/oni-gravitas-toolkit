using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// User settings, through PLib Options, shown by GravitasToolkit's options screen (Core\OptionsScreen, from the Mods
    /// screen's Options button and the pause menu; PLib's own dialog if the screen cannot be built). Stored under
    /// mods\config\ so a Workshop update, which replaces the mod folder, does not wipe it.
    /// A change is applied to the running game on Apply; an option marked [RestartRequired] also asks for a restart.
    /// The screen groups options by feature: an option belongs to the feature whose id starts its name, or the one
    /// named by [FeatureOption]; category, icon and chips come from each feature's [FeatureInfo].
    /// </summary>
    [ConfigFile(IndentOutput: true, SharedConfigLocation: true)]
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Options : SingletonOptions<Options>, IOptions
    {
        private const string Camera = "Camera";
        private const string Automation = "Automation";
        private const string Buildings = "Buildings";
        private const string Interface = "Interface";
        private const string Sandbox = "Sandbox";
        private const string Duplicants = "Duplicants";

        [Option("Zoom out further", "Lets the camera zoom out past the normal limit.", Camera)]
        [JsonProperty]
        public bool ZoomOut { get; set; } = true;

        [Option("Zoom out limit", "How far the camera can zoom out. The game's own limit is 20. Very high limits cost frame rate.", Camera)]
        [Limit(20, 500)]
        [JsonProperty]
        public float ZoomOutMax { get; set; } = 100f;

        [Option("Higher sensor thresholds", "Lets a threshold typed into a sensor exceed the normal maximum. The slider keeps its normal range.", Automation)]
        [JsonProperty]
        public bool SensorLimits { get; set; } = true;

        [Option("Sensor threshold multiplier", "A typed threshold can go up to the normal maximum times this value.", Automation)]
        [Limit(1, 100000)]
        [JsonProperty]
        [FeatureOption("SensorLimits")]
        public float SensorLimitFactor { get; set; } = 100f;

        [Option("Supply buildings that are switched off", "While automation switches a building off or it has no power, Duplicants keep delivering fuel and supplies to hand-fed buildings (generators, terrariums, research stations...) and the ingredients of queued recipes to fabricators (grills, refineries, kilns...), but the building does not run and nobody operates it until it is back on. A building that is broken, entombed or disabled with its own Disable button still receives nothing.", Buildings)]
        [JsonProperty]
        public bool RefuelWhenDisabled { get; set; } = true;

        [Option("Buildable natural backwall", "Adds Natural Backwall to the Base menu, next to Drywall. Built from any solid material, it becomes the game's own natural backwall. It is researched with Drywall. Turning this on takes effect after a restart. Turned off, it leaves the build menu; orders already placed are still built.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildableBackwall { get; set; } = true;

        [Option("Automation-only deliveries", "Adds an Allow Manual Deliveries checkbox to buildings Duplicants supply by hand (generators, fabricators, farm plots, feeders). Unticked, only Auto-Sweepers bring the building its materials; Duplicants still operate it, empty it and plant in it. Turning this on takes effect after a restart. Turning it off takes effect at once: Duplicants deliver to every building again, and a colony saved while it is off forgets which boxes were unticked.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool NoManualDelivery { get; set; } = false;

        [Option("Queue for wash stations", "Adds an Enable Queue button to wash stations and Ore Scrubbers: at a station where it is on, a Duplicant passing while the station is in use waits for it instead of walking past. Turning it off stops the waiting at once; each station keeps its setting.", Buildings)]
        [JsonProperty]
        public bool QueueForSinks { get; set; } = true;

        [Option("Queue at new stations", "Wash stations built from now on start with Enable Queue on. Off, they start like in the base game, and you turn the queue on per station.", Buildings)]
        [JsonProperty]
        public bool QueueForSinksNewStations { get; set; } = false;

        [Option("Suit dock waste output", "Adds a conveyor output and a gas output to suit docks, and a liquid output to the Jet Suit Dock, so worn-out suits and what was left in them do not lie on the floor. Waste goes to the nearest dock within 10 cells that has a rail or pipe on its outputs. Worn suits leave on the rail. Leftover oxygen leaves through the gas pipe and leftover jet fuel through the liquid pipe; a dock without that pipe puts the canister or bottle on the rail instead. Takes effect after a restart; a colony loaded without it keeps its docks, waste lies on the floor again, and rails or pipes left on the outputs simply carry nothing.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool SuitTrashOutput { get; set; } = true;

        [Option("Deconstructable Mini-Pod", "Lets the Mini-Pod be deconstructed so it can be rebuilt somewhere else. A rebuilt Mini-Pod must be activated again.", Buildings)]
        [JsonProperty]
        public bool MiniPodDeconstruct { get; set; } = true;

        [Option("Drywall hides pipes", "Draws Drywall in front of pipes, conveyor rails and wires. Overlays still show them. Sticker Bombs, food splats, sleeping slugs plugged into a wire or pipe, and the launch pad tower are drawn in front of the Drywall. Turned off, everything goes back to the game's own depth.", Buildings)]
        [JsonProperty]
        public bool DrywallHidesPipes { get; set; } = true;

        [Option("Compact hover card", "Without an overlay, the hover card shows everything under the cursor in one window: one row per thing, saying what it is, with its values in columns; critters and debris of one kind share a row. The selected thing's full card appears beside it. Overlays keep the game's cards, with debris grouped by kind.", Interface)]
        [JsonProperty]
        public bool DebrisCard { get; set; } = true;

        [Option("Show building ranges", "Shows the area a selected or placed building acts on: pumps and other buildings that draw gas or liquid, the Liquid Tepidizer, cooling fans.", Interface)]
        [JsonProperty]
        public bool BuildingRanges { get; set; } = true;

        [Option("Pip planting overlay", "Adds an overlay showing where a Pip can plant a seed and why not elsewhere. The overlay button appears or disappears the next time a colony is loaded.", Interface)]
        [JsonProperty]
        public bool PipPlantOverlay { get; set; } = true;

        // [GeyserOverlay]
        [Option("Geysers overlay", "Adds an overlay showing every geyser, vent and volcano not under fog of war, even buried, in front of the rock, with its kind and an outline coloured by whether it is erupting, active or dormant. The overlay button appears or disappears the next time a colony is loaded.", Interface)]
        [JsonProperty]
        public bool GeyserOverlay { get; set; } = false;

        [Option("Settings in the automation overlay", "In the automation overlay, writes each sensor's or gate's setting on the building.", Interface)]
        [JsonProperty]
        public bool LogicLabels { get; set; } = true;

        // [PerfMonitor]
        [Option("Frame rate meter", "Shows the frame rate next to the colony's calories at the top of the screen. Click it for the Performance window: whether the game keeps up with the speed you chose, how often it stutters and what costs the most in your colony. Turning it off removes the meter at once.", Interface)]
        [JsonProperty]
        public bool PerfMonitor { get; set; } = true;

        /// <summary>The window's top left as fractions of the screen; null = below the meter. Edited by dragging.</summary>
        [JsonProperty]
        public float[] PerfMonitorWindowPlace { get; set; }

        // [RealTimeClock]
        [Option("Real-time clock", "Shows your computer's time at the end of the colony meters at the top of the screen, after the frame rate. Its tooltip gives the time played this session and in the colony. Turning it off removes the clock at once.", Interface)]
        [JsonProperty]
        public bool RealTimeClock { get; set; } = true;

        [Option("Clock format", "How the clock writes the time.", Interface)]
        [JsonProperty]
        public ClockFormat RealTimeClockFormat { get; set; } = ClockFormat.TwentyFourHour;

        // [DiscordStatus]
        [Option("Discord status", "Shows your colony in your Discord status, where your friends can see it: the colony's name and cycle, its Duplicants and the time played, as chosen below; \"In the main menu\" outside a colony. Needs the Discord app running on this computer. Turning it off clears the status at once.", Interface)]
        [JsonProperty]
        public bool DiscordStatus { get; set; } = false;

        [Option("Discord: colony and cycle", "Shows the colony's name and the cycle, e.g. \"Slushino colony\", \"Cycle 152\".", Interface)]
        [JsonProperty]
        public bool DiscordStatusColony { get; set; } = true;

        [Option("Discord: Duplicants", "Shows how many Duplicants the colony has.", Interface)]
        [JsonProperty]
        public bool DiscordStatusDuplicants { get; set; } = true;

        [Option("Discord: time played", "Shows how long you have been playing since the colony was loaded.", Interface)]
        [JsonProperty]
        public bool DiscordStatusTime { get; set; } = true;

        // [UnifiedRates]
        [Option("Rates per second and per cycle", "Every rate the game writes per second also shows per cycle, and the other way round: 1.2 kg/s (720 kg/cycle). Masses, units and rads; calories show per cycle only. Turning it off gives back the single rate at once.", Interface)]
        [JsonProperty]
        public bool UnifiedRates { get; set; } = true;

        // [Darkness]
        [Option("Darkness", "Darkens the world where no light falls, so lamps and sunlight matter. Shown only without an overlay; changes nothing in the game itself. A Duplicant's own light only shows the way: it gives no Lit Workspace bonus. Turning it off brings the normal view back at once.", Interface)]
        [JsonProperty]
        public bool Darkness { get; set; } = false;

        [Option("Darkness strength (%)", "How dark a cell with no light gets: 0 is the normal view, 100 is black. Lit cells brighten with their light up to 1000 lux.", Interface)]
        [Limit(0, 100)]
        [JsonProperty]
        public int DarknessStrength { get; set; } = 70;

        [Option("Darkness: Duplicant light range (%)", "Each Duplicant lights the darkness around its head, about 5 cells at 100 %. Walls stop the light. Only what you see: it gives no Lit Workspace bonus and lights nothing for plants or buildings. 0 turns it off.", Interface)]
        [Limit(0, 200)]
        [JsonProperty]
        public int DarknessDupeLightRange { get; set; } = 100;

        // [VsyncSetting]
        [Option("Vertical sync setting", "Adds a Vertical Sync toggle to the game's Graphics options. Until you use it, the game's own vertical sync is left as it is; once set, your choice is applied each time the game starts. Turning this off removes the toggle and gives back the game's own vertical sync.", Interface)]
        [JsonProperty]
        public bool VsyncSetting { get; set; } = true;

        /// <summary>Vertical sync as set with the toggle in the Graphics options; null (not written) until first used.
        /// A player setting, kept here rather than in the game's player prefs so removing the mod leaves the game's
        /// own files as they were.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? VsyncSettingOn { get; set; }

        [Option("Loading screen messages", "Replaces \"Loading...\" with lines about the Duplicants. On Windows the lines change during the load, with a progress bar that learns how long each colony takes.", Interface)]
        [JsonProperty]
        public bool LoadingScreen { get; set; } = true;

        /// <summary>Load times that feed the loading progress bar: per colony folder ("colony:"), seconds per MB of save past a fixed 5 s; per scene ("scene:"), seconds.</summary>
        [JsonProperty]
        public Dictionary<string, float> LoadSeconds { get; set; } = new Dictionary<string, float>();

        [Option("Autosave waits for drags", "An autosave waits until the mouse button is released instead of interrupting an area or a pipe being dragged.", Interface)]
        [JsonProperty]
        public bool AutosaveDragFix { get; set; } = true;

        // [ReplacementTileJoins]
        [Option("Tiles built over tiles join their row", "A tile being built over another tile (over a mesh, airflow or insulated tile) joins the tiles of its kind around it while it is built, instead of drawing as a lone block.", Interface)]
        [JsonProperty]
        public bool ReplacementTileJoins { get; set; } = true;

        // [RoomSeriesColours]
        [Option("Room colours by series", "In the Room Overlay, only a room and its upgrades (Mess Hall, Great Hall, Banquet Hall) share a colour; every other room gets its own shade of its family's colour, so a Kitchen no longer looks like a Mess Hall.", Interface)]
        [JsonProperty]
        public bool RoomSeriesColours { get; set; } = true;

        [Option("Geyser figures", "Adds per-eruption mass, average output while active, output per active period and the stock needed for a dormancy to a geyser's information.", Interface)]
        [JsonProperty]
        public bool GeyserCalculator { get; set; } = true;

        [Option("Auto-complete Vacillator and Teleporter", "The Neural Vacillator and the Teleporter finish by themselves instead of waiting for a button press. The view stays where it is: no camera move or switch to the destination asteroid, and the Vacillator's new trait is told in a notification instead of a window.", Buildings)]
        [JsonProperty]
        public bool AutoEject { get; set; } = true;

        [Option("Mute alerts by building type", "Adds a Mute Alerts button to buildings that show notifications, status icons or a damage bar. It hides them for every building of that type. Turning this off shows every hidden alert again at once; the muted types are kept for when it is turned back on.", Interface)]
        [JsonProperty]
        public bool MuteAlerts { get; set; } = true;

        /// <summary>Building types (prefab ids) whose alerts are muted. Edited in game with the Mute Alerts button, not in the dialog.</summary>
        [JsonProperty]
        public List<string> MutedBuildings { get; set; } = new List<string>();

        [Option("Instant tools in sandbox", "With sandbox mode and its Instant Build setting on, dig, deconstruct, mop, empty pipe and harvest act at once.", Sandbox)]
        [JsonProperty]
        public bool InstantSandbox { get; set; } = true;

        [Option("Sandbox tool additions", "Adds a choice of what the sandbox Destroy tool removes, and artifacts, geysers and more items to the Spawner. Takes effect the next time a colony is loaded.", Sandbox)]
        [JsonProperty]
        public bool SandboxTools { get; set; } = true;

        /// <summary>What the sandbox Destroy tool removes (SandboxTools.DestroyFilter as a number). Set with the tool's
        /// Destroy row and written at once.</summary>
        [JsonProperty]
        public int SandboxToolsDestroyFilter { get; set; }

        [Option("Sandbox can be locked again", "The sandbox button in the game options also turns sandbox back off for the colony.", Sandbox)]
        [JsonProperty]
        public bool SandboxUnlock { get; set; } = true;

        // [SandboxDebug]
        [Option("Debug button in sandbox", "With sandbox unlocked, a Debug button beside the Sandbox button turns the game's debug keys and developer tools on or off. It is off whenever a colony loads.", Sandbox)]
        [JsonProperty]
        public bool SandboxDebug { get; set; } = true;

        // [ClassicMagma]
        [Option("Classic magma", "Draws magma as it looked before U59: a smooth glowing liquid, orange at the surface and red below, instead of the cracked-crust texture. Only the look changes. Molten metals keep their texture. Takes effect the next time a colony is loaded. Off, magma looks as the game draws it again from the next load.", Interface)]
        [JsonProperty]
        public bool ClassicMagma { get; set; } = false;

        // [AllSkins]
        [Option("All skins", "Base game skins only: every base-game building, clothing and artwork skin can be picked without owning it. Skins from a DLC or cosmetic pack are not unlocked. Your Supply Closet, owned counts and drops are not changed. Off, skins already in use stay; new choices are limited to the ones you own again.", Interface)]
        [JsonProperty]
        public bool AllSkins { get; set; } = false;

        // [SweepByType]
        [Option("Sweep by type", "While the Sweep tool is selected, a panel lists the discovered kinds of items by category. A drag marks only the ticked kinds. Everything is ticked at first, so the tool works as usual until you narrow it. The choice lasts until the game is closed.", Interface)]
        [JsonProperty]
        public bool SweepByType { get; set; } = true;

        // [BetterAirFilters]
        [Option("Deodorizers on walls and ceilings", "Deodorizers can be rotated and built against a wall or a ceiling as well as on a floor. They work the same way in every position. Turning this on takes effect after a restart. Turning it off takes effect at once for new Deodorizers (floor only); ones on a wall or ceiling keep working until the restart, then need a floor.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BetterAirFilters { get; set; } = true;

        // [RotateBuildings]
        [Option("Rotate buildings", "Most buildings can be mirrored with the Rotate key while placing them, and single-cell ones such as sensors, switches and vents can be turned to any side. Ports move with the building. Turning this on takes effect after a restart. Turned off, the build tool places new buildings unturned (blueprints keep the orientation they were saved with); ones already mirrored or turned stay as they are.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool RotateBuildings { get; set; } = true;

        /// <summary>Set once Rotate Buildings has been on: from then on the defs stay rotatable, so mirrored buildings keep their side.</summary>
        [JsonProperty]
        public bool RotateBuildingsUsed { get; set; }

        // [InstantSwitchToggle]
        [Option("Instant switch toggle", "Shift-click a Switch, Signal Switch or Power Shutoff to flip it without selecting it. On a Steam Deck, hold A or a finger on it instead. While the game is paused, the flip is queued until you unpause; flip it again to cancel it.", Automation)]
        [JsonProperty]
        public bool InstantSwitchToggle { get; set; } = true;

        // [HideAlerts]
        [Option("Hide alerts", "Point at an alert in the list: the × dismisses it until the game raises it again, the crossed eye hides that kind of alert for good. A \"hidden\" line under the list shows them again. Turning this off shows every hidden alert again; the hidden kinds are kept for when it is turned back on.", Interface)]
        [JsonProperty]
        public bool HideAlerts { get; set; } = true;

        /// <summary>Alert titles hidden with Hide alerts, in the order they were hidden.</summary>
        [JsonProperty]
        public List<string> HiddenAlerts { get; set; } = new List<string>();

        /// <summary>Hide alerts has taken over <see cref="NoLongCommutes"/> (once).</summary>
        [JsonProperty]
        public bool HiddenAlertsSeeded { get; set; }

        /// <summary>The former "Hide the Long Commutes alert" option, read once: when on, Long Commutes starts hidden.</summary>
        [JsonProperty]
        public bool NoLongCommutes { get; set; } = true;

        // [MaterialProperties]
        [Option("Material properties when choosing a material", "Shows thermal conductivity, specific heat capacity and melting point wherever a building's material is chosen (the build menu, and the change-material panel of an existing building): in each material's tooltip and under the material buttons.", Interface)]
        [JsonProperty]
        public bool MaterialProperties { get; set; } = true;

        // [SkillQueue]
        [Option("Skill queue", "In the Skills screen, click a skill the Duplicant cannot learn yet to add it, with any prerequisites it is missing, to the Duplicant's queue; click a queued skill to remove it. Whenever the Duplicant has a skill point, the first queued skill it can learn is learned. A skill that can be learned now is learned at once, as usual; Shift+click queues or removes any skill. Queues are saved with the colony and kept, unused, while this option is off.", Duplicants)]
        [JsonProperty]
        public bool SkillQueue { get; set; } = true;

        [Option("Skill queue: wait for morale", "A queued skill is learned only when the Duplicant's morale still meets its morale need after learning it, so the queue never causes stress. Until then the skill stays queued; its tooltip in the Skills screen says it is waiting. Turning this off learns queued skills as soon as a skill point is free.", Duplicants)]
        [JsonProperty]
        public bool SkillQueueWaitForMorale { get; set; } = true;

        // [WrangleAndCarry]
        [Option("Wrangle and carry", "The Duplicant who wrangles a critter, by hand or at a Critter Pick-Up, carries it straight to a Critter Drop-Off that wants it, when one is reachable. Needs, emergencies and \"!\" errands still come first.", Duplicants)]
        [JsonProperty]
        public bool WrangleAndCarry { get; set; } = true;

        // [FilterableCompost]
        [Option("Filterable auto-compost", "Adds an Auto-Compost button to compostable items and a checklist to the Compost building. Items of the checked kinds (seeds, shells, foods...) are marked for compost whenever they are found lying on the floor. The choice is saved with each colony and kept while this is off; turning this off stops the marking and leaves marked items as they are.", Buildings)]
        [JsonProperty]
        public bool FilterableCompost { get; set; } = true;

        // [CritterInventory]
        [Option("Critter inventory", "Adds tame and wild critters of the current asteroid, by kind, to the All Resources window. Click a kind there to pin it to the resources panel; click it in the panel to select its critters one after another.", Interface)]
        [JsonProperty]
        public bool CritterInventory { get; set; } = true;

        // [PipedSuperComputer]
        [Option("Piped Super Computer", "Adds a liquid pipe input to the Super Computer (bottom left). When a pipe ends at the input, the Super Computer takes Water from it and Duplicants stop carrying water to it; without one, water is delivered by hand as before. A pipe that only passes through the input cell is left alone, and any other liquid blocks the input instead of being taken. Takes effect after a restart; a colony loaded without it keeps its Super Computers, Duplicants carry their water again, and a pipe left on the input simply carries nothing.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool PipedSuperComputer { get; set; } = true;

        // [PipedSodaFountain]
        [Option("Piped Soda Fountain", "Adds a gas pipe input to the Soda Fountain (top left, beside the water input). When a pipe ends at the input, the Soda Fountain takes Carbon Dioxide from it and Duplicants stop carrying Carbon Dioxide to it; without one, it is delivered by hand as before. It keeps the same 4 kg and uses the same 1 kg per drink. A pipe that only passes through the input cell is left alone, and any other gas blocks the input instead of being taken. Takes effect after a restart; a colony loaded without it keeps its Soda Fountains, Duplicants carry their Carbon Dioxide again, and a pipe left on the input simply carries nothing.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool PipedSodaFountain { get; set; } = true;

        // [AutoSuitDelivery]
        [Option("Automatic suit delivery", "A suit dock that has stayed empty for a while asks for a suit by itself, and a new dock asks at once. While it waits, a Duplicant can still return a suit to it. Leave Empty, Cancel Request or Undock Suit keeps a dock empty until Deliver Suit is pressed again. A dock that already stood empty when this was turned on is left empty until Deliver Suit is pressed on it. Docks at a checkpoint set to Clearance: Vacancy, and docks switched off, are left alone. Each checkpoint has a Stop Auto-Delivery button for the docks beside it. Turning this off cancels the automatic requests; the docks' choices are kept.", Buildings)]
        [JsonProperty]
        public bool AutoSuitDelivery { get; set; } = true;

        [Option("Empty dock wait (cycles)", "How long a suit dock stays empty before it asks for a suit. The wait gives the Duplicant who took the suit time to bring it back.", Buildings)]
        [Limit(0, 10)]
        [JsonProperty]
        public float AutoSuitDeliveryDelay { get; set; } = 1f;

        // [SpacePoiInfo]
        [Option("More space POI information", "Spaced Out: a space point of interest's information also shows its maximum mass, refill rate, time until full and the mass of each element, and how long an artifact takes to recharge.", Interface)]
        [JsonProperty]
        public bool SpacePoiInfo { get; set; } = true;

        // [FallingSand]
        [Option("Dig falling sand again", "When a Duplicant digs out a cell and sand, regolith, snow or another loose solid resting on it falls, the material is marked for digging where it lands, at the priority of the dig that made it fall. This also applies to each cell of a falling column, so digging the bottom of a sand column clears the whole column. Material that falls for any other reason (meteors, Robo-Miners, melting) is left alone, as is a cell with a build order or a tile. If you cancel such a dig, it is not placed again.", Duplicants)]
        [JsonProperty]
        public bool FallingSand { get; set; } = true;

        // [DupeGeneration]
        [Option("Duplicant editing", "Where Duplicant cards get a Customize button. It edits the Duplicant's name, interests, attribute levels, traits, reactions and outfit within the points its roll is worth: an untouched Duplicant is exactly as rolled, and every change is a trade. The game's rules still apply (traits that exclude each other or an interest, traits allowed at colony start). The printed Duplicant is an ordinary one: the colony does not need this mod to load.", Duplicants)]
        [JsonProperty]
        public GravitasToolkit.Features.DupeGeneration.DupeEditingMode DupeGeneration { get; set; } = GravitasToolkit.Features.DupeGeneration.DupeEditingMode.ColonyStart;

        [Option("Duplicant editing: change points", "Lets the Customize window change a Duplicant's points, up to 40 in all; with added points an attribute can reach 20 instead of 12. Off, each Duplicant keeps exactly the points its roll is worth.", Duplicants)]
        [JsonProperty]
        public bool DupeGenerationPoints { get; set; } = false;

        [Option("Starting Duplicant points", "Every starting Duplicant is worth this many points: 2 to 5 random traits, Basic Swimming included, the rest spent on their interests (up to 12). Also on rerolls; not Bionic Duplicants or the Printing Pod. Needs Duplicant editing at colony start. 0 keeps the game's rolls.", Duplicants)]
        [Limit(0, 40)]
        [JsonProperty]
        public int DupeGenerationStartPoints { get; set; } = 8;

        [Option("Printing Pod: choose care packages", "Care package cards get a chooser listing every package the Printing Pod could offer right now, by the game's own rules (cycle, discoveries, DLC). The quantity is the game's.", Duplicants)]
        [JsonProperty]
        public bool DupeGenerationCarePackages { get; set; } = false;

        [Option("Printing Pod: reroll", "Gives the Printing Pod's cards the reroll button and interest filter of the colony start screen (with the Bionic Booster Pack, the model filter too), and a reroll button on its care packages. Works whatever the Duplicant editing setting.", Duplicants)]
        [JsonProperty]
        public bool DupeGenerationPodReroll { get; set; } = false;

        [Option("Printing Pod: Duplicant choices", "How many Duplicants the Printing Pod offers each time. 0 keeps the game's rule: 4 choices in all, care packages included. With more than 4 choices the cards are drawn smaller. Applies from the next offer.", Duplicants)]
        [Limit(0, 6)]
        [JsonProperty]
        public int DupeGenerationPodDuplicants { get; set; } = 0;

        [Option("Printing Pod: care package choices", "How many care packages the Printing Pod offers each time. 0 keeps the game's rule (1 or 2). None are offered when care packages are turned off in the colony's settings, and Duplicants come first within the limit of 6 choices. Applies from the next offer.", Duplicants)]
        [Limit(0, 4)]
        [JsonProperty]
        public int DupeGenerationPodCarePackages { get; set; } = 0;

        // [TubeCrossings]
        [Option("Transit tubes cross ladders", "A Transit Tube can be built through a Ladder, Plastic Ladder or Fire Pole, and a ladder or pole through a tube, in either order. The tube is drawn behind the ladder. Duplicants riding the tube pass straight through and Duplicants climbing pass by; nobody can step from one to the other there. Deconstructing one part leaves the other. Nothing else can be built in such a cell. Turning this off keeps existing crossings working; new ones can no longer be built.", Buildings)]
        [JsonProperty]
        public bool TubeCrossings { get; set; } = true;

        // [WasteNot]
        [Option("Eat older food first", "When a Duplicant takes food from a storage or a pile, it takes the item closest to rotting instead of the freshest, choosing only among foods of the same quality in that same place. Which storage it goes to, and the quality it eats, are decided as usual, so nobody walks further or eats worse food for it. Stale food has no ill effect on the eater. Less food rots away.", Duplicants)]
        [JsonProperty]
        public bool WasteNotEatOldest { get; set; } = true;

        [Option("Minimum freshness for food storage", "Adds a Minimum Freshness slider to Refrigerators, Ration Boxes and Mini Fridges. Duplicants and Auto-Sweepers do not bring food under that freshness there; food already inside stays, and food that cannot rot is always accepted. At 0% (the default) a storage takes all food, as usual. Saved with each building and copied with Copy Settings. Turning this off hides the sliders and accepts all food again; the settings are kept.", Buildings)]
        [JsonProperty]
        public bool WasteNotFreshness { get; set; } = true;

        // [ClusterSetup]
        [Option("New colony", "New Game opens one window for the whole colony set-up instead of the game's setup screens. Untouched, it generates exactly what the game would. The colony is an ordinary save that loads without the mod. Adds three story traits for any cluster: Demolior (Prehistoric Planet Pack), the Geothermal Heat Pump (Frosty Planet Pack) and Finding Minnow (Aquatic Planet Pack), and ten base-game biomes as biome remixes: Tundra, Forest, Jungle, Marsh, Ocean and Oily, and with Spaced Out Radioactive, Moo, Swampy and Wasteland. Takes effect after a restart.", "World generation")]
        [JsonProperty]
        [RestartRequired]
        public bool ClusterSetup { get; set; } = true;

        [Option("New colony: most asteroids", "The highest number the New colony window's asteroid slider offers. Every asteroid is a whole world to generate and simulate: far above 30 the game may run out of memory or slow to a crawl. The game itself cannot place more than 239.", "World generation")]
        [Limit(10, 239)]
        [JsonProperty]
        [FeatureOption("ClusterSetup")]
        public int ClusterSetupMostAsteroids { get; set; } = 30;

        // [ExpandedStarmap]
        [Option("Expanded starmap", "Spaced Out only. Adds a sun to the starmap and everything that goes with it: eclipses and solar flares, Gravitas derelicts to discover, anomalies, a vault, space traits, new fields, comets, wormholes, probing the Tear, a seed ark and recovered Gravitas schematics, each with its own switch below. New colony picks a sun at random, and you can change it or choose none; a colony made without one is the game's own. Turning it on takes effect after a restart. Off: none of it is offered; a colony that used it keeps what it has and gets the rest back when it is on again.", "World generation")]
        [JsonProperty]
        [RestartRequired]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public bool ExpandedStarmap { get; set; }

        // [SpaceSun]
        [Option("The sun", "Spaced Out. New colony gets a Space sheet with a red, yellow or blue-white star on the starmap's centre hex, picked at random for each new colony. Every asteroid is then placed by its climate, the hottest nearest the sun, and takes its light and radiation from its distance; the values are written into the worlds, so the colony keeps them without the mod. Rockets fly around the sun, and each planetoid's starmap label shows its light and radiation. Set to None, the colony is the game's own. Off: no sun on the starmap and plain labels; worlds keep their light.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceSun { get; set; } = true;

        // [SkyEvents]
        [Option("Eclipses and solar flares", "Spaced Out, for colonies made with a sun. Each planetoid has eclipses on a schedule shown in its starmap panel: no sunlight while one lasts. Asteroids with solar flares (set on the asteroid's card in New colony) get more light and radiation for a quarter cycle now and then. Nothing breaks. By default they start after the first rocket launch. Off: no eclipses or flares; nothing else changes.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SkyEvents { get; set; } = true;

        // [SpaceDiscoveries]
        [Option("Space discoveries", "Spaced Out, for colonies made with a sun. Derelict Gravitas wrecks (ships, stations, drones) hide on empty hexes of the starmap. A revealed one shows as an unknown signal; any rocket that goes there identifies it, and so does a working telescope that reaches it. A rocket with a Duplicant aboard stopped there opens its event: it asks for one thing (bring some material, stay a while, or have someone with a skill aboard), says plainly what is missing, and can be left and finished later. Rewards: materials left in the hex for cargo bays, plus a flight log that marks other signals, a space trait, a colony bonus or a Vacillator Recharge. Nothing can be lost. They are placed the first time this runs in a colony. Off: the signals go away; what the colony got stays, and the rest comes back when it is on again.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveries { get; set; } = true;

        /// <summary>The starmap's discovery log is folded to its title bar (the player's choice, kept between colonies).</summary>
        [JsonProperty]
        public bool SpaceDiscoveriesLogFolded { get; set; }

        [Option("Number of discoveries", "How many discoveries a colony gets, on a starmap of radius 12 (scaled by the starmap's size): Few 4, Normal 7, Many 10. Read once, when they are placed in a colony.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public DiscoveryAmount SpaceDiscoveriesAmount { get; set; } = DiscoveryAmount.Normal;

        [Option("Cryo pods", "A colony also gets a drifting cryo pod (two with Many). A Duplicant who knows basic medicine wakes the sleeper, who joins the colony: a Duplicant the Printing Pod never offers, with better attributes, 3 skill points and a space trait. Without this mod he stays, as a Duplicant of the base game who keeps his name and skills. Off: the pods are hidden.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveriesCryoPod { get; set; } = true;

        [Option("Space anomalies", "A colony also gets space anomalies to study (2 to 4): a rocket carrying a research module parks there 3 to 8 cycles, over as many visits as you like, and a crewed stop then records the findings: a Gravitas schematic, a lost Gravitas record for the database, or a colony bonus. Placed the first time this is on in a colony. Off: the anomalies are hidden; study time is kept.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveriesAnomalies { get; set; } = true;

        [Option("Gravitas vault", "The game's Gravitas space stations each hold a code fragment, given on the first stop of a rocket with a Duplicant aboard (on a starmap with fewer than three stations, far derelicts give them). Three fragments reveal a hidden Gravitas vault. Opening it needs 10 Data Banks in the rocket and a Duplicant aboard who knows Astronomy; it holds a lost record, a colony bonus, Niobium and Fullerene. Placed the first time this is on in a colony. Off: no fragments, the vault is hidden; fragments found are kept.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveriesVault { get; set; } = true;

        // [SpaceTraits]
        [Option("Space traits and colony bonuses", "Spaced Out. Space discoveries can give a Duplicant one of six traits found nowhere else: Star Pilot (+5 Piloting), Steady Hands (drilling 20% faster from the rocket), Void Lungs (40% less oxygen in rockets), Lead-Lined (25% less radiation), Sun-Hardened (no sunburn) and Navigator (telescopes 50% faster, rockets see one more ring). Or a colony bonus: Star charts (10% less rocket fuel per hex), Harvest techniques (drilling 10% faster), Survey data (telescopes reach one hex farther), Field resonance (points of interest refill 10% faster). Off: discoveries give databanks instead; Steady Hands, Void Lungs, Sun-Hardened, Navigator and the bonuses stop working until it is on again. Without this mod the traits are gone.", Duplicants)]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceTraits { get; set; } = true;
        // [SpaceFields]
        [Option("Sky variety and new fields", "Spaced Out, for colonies made with a sun. New colony's Space sheet gets a Sky variety row. Varied adds, now and then, fields the cluster never has; Wild adds small slow fields of lime, fossil, peat and abyssalite, gas clouds for gases no asteroid has (they refill three times as fast during a comet pass or an eclipse of the nearest planetoid), and new mixed fields. Off: no row, new colonies get the cluster's own fields; fields already on a starmap stay.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceFields { get; set; } = true;

        // [SpaceComet]
        [Option("Comet pass", "Spaced Out, for colonies made with a sun. Every 60 to 100 cycles a comet stops on the outer starmap for 10 to 20 cycles: a field of ice, solid carbon dioxide and a little fullerene to drill before it leaves. It starts with the eclipses and flares (after the first launch by default) and is announced 2 cycles ahead. Off: no new comet; one on the starmap leaves once no rocket is on its hex.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceComet { get; set; } = true;

        // [SpaceForecasts]
        [Option("Telescope forecasts", "Spaced Out, for colonies made with a sun. With a telescope built, comets are announced 10 cycles ahead instead of 2, and each planetoid's starmap panel shows its next three eclipses and its next solar flare. Off: as without a telescope.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceForecasts { get; set; } = true;

        // [RocketSolarDistance]
        [Option("Rocket solar panels by distance", "Spaced Out, for colonies made with a sun. In flight, a rocket's solar panel module makes 15 W at the edge of the starmap and up to 75 W beside the sun, instead of 60 W everywhere. Landed panels are unchanged. Off: 60 W in flight.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool RocketSolarDistance { get; set; } = true;

        // [Wormholes]
        [Option("Wormholes", "Spaced Out, for colonies made with a sun. New colony's Space sheet sets how many wormholes the starmap gets (none, 1 or 2). A rocket that flies into a wormhole comes out at once at its white hole, farther out on the map, without using fuel; one way only, and nothing can fly into a white hole. They never close. Where a wormhole leads is unknown until a rocket goes through, so carry fuel for the way home. Off: the wormholes and white holes are hidden and rockets fly through those hexes; they come back when it is on again.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool Wormholes { get; set; } = true;

        // [ProbeTheTear]
        [Option("Probe the Tear", "Spaced Out, for colonies made with a sun. Once the Temporal Tear is open, a rocket stopped at it can be sent into the Tear for 5 cycles, once per colony. It stays on the Tear's hex, lost in time, and comes back with 200 kg of Fullerene and 50 Data Banks left in the hex, plus a space trait for each Duplicant aboard (up to 3) and a rare artifact in the cabin, or a colony bonus for a rocket without crew. The crew keeps eating and breathing: pack food and oxygen. It can be recalled at any time, without reward. The Tear's own Enter button is unchanged. Off: no offer, and a rocket in the Tear is released at once without reward.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool ProbeTheTear { get; set; } = true;

        // [SpaceArk]
        [Option("Colony ark", "Spaced Out, for colonies made with a sun and Space discoveries on. One far, rare discovery: a Gravitas seed and egg vault. A crewed rocket with a solid cargo bay that stays parked there 1 cycle gets 3 seeds each of up to 4 plants and 2 eggs each of up to 2 critters that no asteroid of the colony has, left in the hex for the cargo bay. Eggs do not hatch in a cargo bay but keep only about 10 cycles there. Placed the first time this runs in a colony. Off: the ark is hidden; it comes back when it is on again.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceArk { get; set; } = true;

        // [SpaceSchematics]
        [Option("Recovered schematics", "Spaced Out, with Space discoveries. Six anomalies and derelicts of each colony hold a Gravitas schematic, drawn from ten: Sealed Gravitas Container, Gravitas Fridge, UV Lab Light, Gravitas Chandelier, Star Globe, Xenology Bench, Shielded Sleep Pod, and three rocket parts (Gravitas Drillcone, Radiation Collector Module, Large Gravitas Habitat). Claiming the find unlocks its building at once; none of them is ever in the research tree. Turning this on takes effect after a restart. Off: no new schematics; found ones stay buildable and built ones keep working. Without this mod the buildings are lost with their materials; the rocket parts stay as the game's Drillcone, Solar Panel Module and Spacefarer Module (the habitat keeps its large cabin and its crew).", Buildings)]
        [JsonProperty]
        [RestartRequired]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceSchematics { get; set; } = true;

        // [MaterialFinder]
        [Option("Material finder", "Adds a material picker to the Materials overlay. Pick a material to light up, in pulsing gold, every building, tile, pipe and wire on the current asteroid built with it (as any of its ingredients); everything else is dimmed. The panel counts them and the mass of that material they hold, and Next moves the camera to each one in turn and selects it, ready for the Deconstruct tool. With no material picked, the overlay is unchanged.", Interface)]
        [JsonProperty]
        public bool MaterialFinder { get; set; } = true;

        [Option("Material finder: natural deposits", "The material finder also shows natural tiles of the picked material, in the material's own colour.", Interface)]
        [JsonProperty]
        public bool MaterialFinderNatural { get; set; } = false;

        [Option("Material finder: loose items", "The material finder also shows loose items of the picked material lying on the ground, in the material's own colour.", Interface)]
        [JsonProperty]
        public bool MaterialFinderLoose { get; set; } = false;

        // [BottlerAutoDrop]
        [Option("Auto-drop from Canister and Bottle Fillers", "Adds an Enable Auto-Drop button to the Canister Filler and the Bottle Filler. With it on, each canister or bottle is dropped on the floor as soon as it is full and the building starts the next one, instead of holding it until a Duplicant collects it. A partly filled one stays in the building. Off for each building until you press the button; saved with the building and copied with Copy Settings. Turning this option off hides the button and stops the dropping; each building's setting is kept.", Buildings)]
        [JsonProperty]
        public bool BottlerAutoDrop { get; set; } = true;

        // [DispenserDropGuard]
        [Option("Automatic Dispenser: Protect Drops", "Adds a Protect Drops button to the Automatic Dispenser. With it on, only storage with a higher priority than the dispenser collects the items it drops, so Duplicants and Auto-Sweepers stop carrying them straight back in to be dropped again. Errands that use the items, such as building and cooking, still take them. Off for each dispenser until you press the button; saved with the building and copied with Copy Settings. Turning this option off hides the button and lets any storage collect the drops again; each dispenser's setting is kept.", Buildings)]
        [JsonProperty]
        public bool DispenserDropGuard { get; set; } = true;

        // [BottleTransport]
        [Option("Auto-Sweepers carry bottles and canisters", "Auto-Sweepers also pick up loose bottles of liquid and canisters of gas (dropped by a filler with Auto-Drop, mopped up, or emptied out of a building) and deliver them like any material: to Conveyor Loaders, Canister and Bottle Emptiers, and buildings in reach that take that liquid or gas by delivery. Conveyor Loaders list liquids and gases in their filter; rails carry them in packets of up to 20 kg and a Conveyor Chute drops them as bottles. Sweepers never take a container out of a filler, a Pitcher Pump, an emptier or a Duplicant's hands, and loaders never ask for one held by a filler or pump. As for any material, Duplicants supply a Conveyor Loader only when its Allow Manual Use box is ticked. Turning this off stops the sweepers at once; the Conveyor Loader filter changes after a restart. A colony loaded without this option drops the bottles held in its Conveyor Loaders beside them.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BottleTransport { get; set; } = false;

        // [EfficientSupply]
        [Option("Fuller supply trips", "When a Duplicant sets off on a supply errand and the stack it goes for does not cover the request, it also picks up more stacks of the same material lying near that stack, nearest first, until the request (and any requests for the same material right next to the destination) is covered or it carries all it can. The base game only looks a few tiles around the first stack, so a crumb is often carried alone and the rest becomes another trip. Only material the destination accepts is taken. Emergency (!) errands go straight as before. Auto-Sweepers and Flydos are not affected.", Duplicants)]
        [JsonProperty]
        public bool EfficientSupply { get; set; } = true;

        [Option("Fuller supply trips: search distance", "How many tiles from the first stack a Duplicant may look for more of the same material. The base game looks about 3 tiles around it.", Duplicants)]
        [Limit(3, 40)]
        [JsonProperty]
        public int EfficientSupplyDetour { get; set; } = 12;

        [Option("Storage bins: minimum top-up (kg)", "A Storage Bin or Conveyor Loader asks for more only once it is short by at least this much (or by half its capacity, if that is less), instead of as soon as it is 0.5 kg short. This stops the stream of 2 kg deliveries to a loader or bin that is being drawn from. 0 keeps the game's behaviour. Smart Storage Bins, food storages and buildings that use what they are given are not affected. Needs Fuller supply trips on.", Duplicants)]
        [Limit(0, 1000)]
        [JsonProperty]
        public float EfficientSupplyBinTopUp { get; set; } = 100f;

        // [MoreRooms]
        [Option("More room types", "Adds room types that the room overlay, the room details and the codex show like the game's own (see the options below). A room the game already recognises is never turned into one of them, except a Washroom or Latrine that meets every Private Washroom requirement. A room that fully meets two of them becomes a Museum if it can, otherwise the one listed first below, and a Gallery only if nothing else fits. Turning a room off takes effect at once: it becomes a Miscellaneous Room and bonuses already received run out. A room type that was off when the game started, or all of them if this option was off, appears after a restart.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRooms { get; set; } = true;

        [Option("Room: Workshop", "Industrial room: two or more fabrication stations operated by Duplicants (refineries, Rock Crusher, Crafting Station, fabricators...; not cooking or medicine stations), 32 to 120 tiles. Duplicants operating those stations work 10% faster, like science buildings in a Laboratory.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsWorkshop { get; set; } = true;

        [Option("Room: Gallery", "Two or more finished sculptures or paintings, no industrial machinery, 12 to 64 tiles. Duplicants passing through get +3 Morale for 0.4 cycles, like a Park; it replaces a Park bonus rather than adding to it, and never replaces a Nature Reserve's.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsGallery { get; set; } = true;

        [Option("Room: Private Washroom", "Upgrade of the Washroom: exactly one toilet, a Lavatory or Gunk Extractor, a plumbed wash station, a decor building, backwall throughout, no industrial machinery, 12 to 64 tiles. Using its toilet gives +3 Morale instead of the Washroom's +2, like the Private Bedroom over the Luxury Barracks. Counts as a Washroom for the \"Get a Room\" achievement.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsPrivateWashroom { get; set; } = true;

        [Option("Room: Museum", "Upgrade of the Gallery: four or more finished artworks, two of them masterpieces (top quality), no industrial machinery, 32 to 120 tiles. Duplicants passing through get +5 Morale for 0.4 cycles. Like a Park bonus it replaces a Park or Gallery bonus; a Museum and a Nature Reserve (+6) replace each other.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsMuseum { get; set; } = true;

        [Option("Room: Pantry", "Two or more Refrigerators or Ration Boxes, no cooking stations, no industrial machinery, 12 to 64 tiles. Food stored in them spoils 15% slower. A room with a Spice Grinder stays a Kitchen.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsPantry { get; set; } = true;

        [Option("Room: Substation", "Two or more batteries (transformers do not count), no generators (Power Bank dischargers and transformers are allowed), 12 to 96 tiles. Its batteries lose half as much charge over time.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsSubstation { get; set; } = true;

        [Option("Room: Locker Room", "Two or more suit docks and a Checkpoint, 12 to 64 tiles: close the dock row off with doors. A suit taken off there loses 20% less durability for the time it was worn.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsLockerRoom { get; set; } = true;

        [Option("Room: Mud Room", "Two or more Wash Basins, Sinks, Hand Sanitizers or Decontamination Showers, no toilets, 12 to 64 tiles. Washing there and using its Ore Scrubbers is 25% faster; germs removed and water used per wash are unchanged.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsMudRoom { get; set; } = true;

        [Option("Room: Bathhouse", "Upgrade of the Mud Room: two or more Showers, a decor building, backwall throughout, no toilets, no industrial machinery, 12 to 64 tiles. Showering there gives +2 Morale for 0.9 cycles on top of the Shower's own +3. Its wash stations work as in a Mud Room.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsBathhouse { get; set; } = true;

        [Option("Room: Service Bay", "Bionic Booster Pack only. A Lubrication Station, a decor building, no industrial machinery, 12 to 64 tiles. A Bionic Duplicant lubricated there gets +2 Morale for 8 cycles (they never get a Mess Hall bonus). A Gunk Extractor may stand in it but gives no Washroom bonus there.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        [OptionDlc(FeatureDlc.BionicBooster)]
        public bool MoreRoomsServiceBay { get; set; } = true;

        [Option("Better Hospital", "In a Hospital, a patient on a Triage Cot heals about 25% faster, and doctors at a Sick Bay or Disease Clinic work 25% faster. Takes effect at once. Needs More room types on when the game started.", "Rooms")]
        [JsonProperty]
        public bool MoreRoomsHospitalBonus { get; set; } = false;

        [Option("Better Kitchen", "Cooking stations in a Kitchen work 10% faster, like science buildings in a Laboratory. Takes effect at once. Needs More room types on when the game started.", "Rooms")]
        [JsonProperty]
        public bool MoreRoomsKitchenBonus { get; set; } = false;

        [Option("Better Greenhouse", "Farm Station fertilizer given to a plant in a Greenhouse lasts 25% longer. Fertilizer already given keeps its time when turned off. Takes effect at once. Needs More room types on when the game started.", "Rooms")]
        [JsonProperty]
        public bool MoreRoomsGreenhouseBonus { get; set; } = false;

        // [BatchStyles]
        [Option("Apply blueprints in bulk", "Adds Apply to All and Apply to Room buttons under Copy Blueprint in a building's Blueprint tab. They give the building's current blueprint to every building of the same type on the asteroid, or in the same room, construction sites included. Only blueprints you own can be applied. The skins are saved by the game itself, so saves load without this mod.", Buildings)]
        [JsonProperty]
        public bool BatchStyles { get; set; } = true;

        // [RoverRecharge]
        [Option("Rovers take Power Banks", "Spaced Out with the Bionic Booster Pack. A Rover whose battery is low (20%) asks for a Power Bank, and a Duplicant or Flydo brings one on a Repair Supply errand. Its charge goes into the Rover's battery: one Power Bank is about 6.7 cycles of work (a full Rover battery is 10). A Rover that has shut down keeps asking and starts working again when a Power Bank arrives. An emptied Eco Power Bank is left on the floor for recharging; other Power Banks are used up. Atomic Power Banks are never taken. Each Rover has a Disable Delivery button. Rovers cannot fetch Power Banks themselves. Without the Bionic Booster Pack this does nothing. Turning this on takes effect after a restart; turning it off cancels the requests at once.", "Robots")]
        [JsonProperty]
        [RestartRequired]
        public bool RoverRecharge { get; set; } = false;

        // [RemoteWork]
        [Option("Remote work rework", "Bionic Booster Pack only. Makes the Remote Worker Dock and Remote Controller worth building (see the options below) and adds status lines: a dock lists what its Remote Worker can reach, or says that nothing is and why; a Remote Controller shows which dock it drives and what that costs. The role stays narrow: the Remote Worker operates machines and tends farms where Duplicants are not, with a Duplicant sitting at a controller for every robot at work. It never builds, digs, mops or carries anything, so outposts still need Duplicants to set them up and to haul. Only acts in a colony with the Bionic Booster Pack. Turning this on takes effect after a restart; turning it off takes effect at once.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool RemoteWork { get; set; } = false;

        [Option("Remote work: reach left and right (tiles)", "How far left and right of its dock the Remote Worker goes. The game's own reach is 12, on the dock's floor only. The dock's range display follows this value.", Buildings)]
        [Limit(12, 30)]
        [JsonProperty]
        public int RemoteWorkRange { get; set; } = 20;

        [Option("Remote work: climb ladders", "The Remote Worker walks and climbs ladders like a Duplicant (no fire poles, tubes or jets) within a box around its dock, instead of keeping to the dock's floor. A job counts only if the robot can actually get there. A move the robot has no animation for in this game version is left out (it then takes another way); if it could not climb at all, it keeps to its floor and the game log says so. Robots that already exist change their way of moving after the colony is reloaded.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkBoxReach { get; set; } = true;

        [Option("Remote work: reach up and down (tiles)", "With climbing on, how far above and below its dock the Remote Worker may work: 16 is four floors of 4-tile rooms each way.", Buildings)]
        [Limit(1, 16)]
        [JsonProperty]
        public int RemoteWorkHeight { get; set; } = 16;

        [Option("Remote work: pipes optional, light oil use", "The dock works without oil and gunk pipes. Without an oil pipe, Duplicants deliver Crude Oil or Phyto Oil in bottles (Phyto Oil comes from Slime at the Plant Pulverizer, so no Oil Well is needed). Gunk that no pipe takes is left at the dock as a bottle every 20 kg. The robot uses the oil below instead of 20 kg per cycle of work, and a robot out of oil works slower instead of not caring.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkLightUpkeep { get; set; } = true;

        [Option("Remote work: oil per cycle of work (kg)", "Lubricant the Remote Worker uses per cycle spent working; it becomes the same mass of gunk. At 4 kg, the 70 kg a dock and its robot hold last 17 cycles of continuous work, and 200 kg shipped to an outpost 50 cycles. No lubricant used means no gunk made. The game uses 20.", Buildings)]
        [Limit(0, 20)]
        [JsonProperty]
        public float RemoteWorkOilPerCycle { get; set; } = 4f;

        [Option("Remote work: speed without oil (%)", "How fast a Remote Worker that has run out of oil works, compared with a lubricated one.", Buildings)]
        [Limit(10, 100)]
        [JsonProperty]
        public int RemoteWorkDrySpeed { get; set; } = 50;

        [Option("Remote work: dock and controller use power", "The dock and the controller each draw their listed 120 W (and give off their heat) while a job runs, and nothing while idle; the game never switches them on. If the dock loses power during a job, the job ends and the robot walks home.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkRealPower { get; set; } = true;

        [Option("Remote work: off-world control", "Spaced Out only. A Remote Controller can be linked to a dock on another asteroid or in a rocket: the controller's list shows them under their asteroid's name. Working there costs databanks per cycle of work, taken from the controller while the job runs: the base below plus the amount per starmap hex between the two (a rocket counts from where it is). There is no distance limit. A job does not start without a databank in the controller and stops when they run out. Control on the same asteroid stays free. Controllers only follow work and link themselves on their own asteroid. A link to another asteroid is not part of the game's own save: with Remote work off at start-up, or without the mod, such a controller is unlinked; turned back on, it links again.", Buildings)]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public bool RemoteWorkOffWorld { get; set; } = true;

        [Option("Remote work: off-world databanks per cycle", "Base cost of off-world control, in databanks per cycle of work. One Data Miner makes about 3 per cycle at room temperature, more when kept cold.", Buildings)]
        [Limit(0, 20)]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public float RemoteWorkDatabankBase { get; set; } = 1f;

        [Option("Remote work: off-world databanks per hex", "Added to the cost for every starmap hex between the controller and the dock. With the defaults: 2 per cycle at 2 hexes, 3.5 at 5, 6 at 10.", Buildings)]
        [Limit(0, 10)]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public float RemoteWorkDatabankPerHex { get; set; } = 0.5f;

        [Option("Remote work: off-world cost cap", "Highest off-world cost in databanks per cycle of work, however far the dock. 0 means no cap.", Buildings)]
        [Limit(0, 100)]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public int RemoteWorkDatabankCap { get; set; } = 0;

        [Option("Remote work: farming", "The Remote Worker harvests plants in its reach that are ready and marked for harvest (the plant's own harvest setting decides), and uproots plants in planters and farm tiles that are marked for uprooting. The crop falls where the plant stands. It does not plant seeds, fertilise, tend or carry the crop: automate those, or send a Duplicant.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkFarming { get; set; } = true;

        [Option("Remote work: switches", "The Remote Worker flips switches and enables or disables buildings in its reach when such an errand is queued.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkSwitches { get; set; } = true;

        [Option("Remote work: controllers follow the work", "A Remote Controller that nobody is using, whose dock has no work waiting, switches to another dock on the same asteroid that has work and no operator, and returns to its home dock (the one you picked) afterwards. One controller can then serve several docks. A controller set to no dock, or whose home dock is on another asteroid, is left alone.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkFollowWork { get; set; } = true;

        [Option("Remote work: link controllers automatically", "A Remote Controller without a dock links itself to the nearest dock on its asteroid, preferring a dock no other controller uses: when either is built, or when its dock is deconstructed.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkAutoLink { get; set; } = true;

        [Option("Remote work: operator experience (%)", "The Duplicant at a Remote Controller learns from the work the Remote Worker does: this share of the skill and attribute experience a Duplicant would get doing that work on site. The game gives none. 0 keeps the game's behaviour.", Buildings)]
        [Limit(0, 100)]
        [JsonProperty]
        public int RemoteWorkExperience { get; set; } = 50;

        // [RobotBoosters]
        [Option("Boosters for robots", "Bionic Booster Pack: Rovers (Spaced Out), Biobots and Flydos take one Bionic booster each, chosen in their Config tab from the boosters that help that robot; a Duplicant brings it from storage. Rovers and Biobots take the Digging, Extreme Digging, Construction, Advanced Construction, Strength and Suit Training boosters (faster digging or building, harder materials, conveyor and advanced power construction, carrying, speed), Flydos the Strength booster. Unchecking it drops the booster beside the robot, as does the robot's death. Without the Bionic Booster Pack nothing is shown. Turning this on takes effect after a restart. Turning it off removes the bonuses and hides the list; installed boosters stay in their robots until it is turned back on. A colony loaded without this mod, or with this option off, finds each installed booster on the floor beside its robot.", "Robots")]
        [JsonProperty]
        [RestartRequired]
        public bool RobotBoosters { get; set; } = false;

        [Option("Boosters for robots: battery drain (%)", "How much faster a robot's battery runs down while it has a booster. Boosters cost Bionic Duplicants no power in this version of the game, so the default is 0. At 25 a Rover or Biobot lasts 8 cycles instead of 10, and a Flydo's Power Bank 20% less long. Rovers can be recharged only with the option Rovers take Power Banks; a Biobot cannot be recharged.", "Robots")]
        [Limit(0, 100)]
        [JsonProperty]
        public int RobotBoostersBatteryDrain { get; set; } = 0;

        // [NoDrop]
        [Option("Keep loads through short stops", "A Duplicant carrying a delivery who stops to catch their breath, cough, emote or similar keeps the load and then finishes the delivery, instead of dropping it where they stand (down the ladder shaft). Sleep, meals, emergencies, a cancelled errand or a player's move order still make them drop it.", Duplicants)]
        [JsonProperty]
        public bool NoDrop { get; set; } = true;

        // [IncubatorSignal]
        [Option("Incubator lullaby signal", "Adds an automation output to the Incubator: green while its egg is due a lullaby or while it waits for an egg delivery, red otherwise. The egg incubates and keeps its lullaby without power; the Incubator only needs power for the rancher to sing and for the egg to be delivered. Wire the output to the Incubator's own automation input (the cell beside it) or to a Power Shutoff to power it only then. Takes effect after a restart; a colony loaded without it keeps its Incubators, but a wire left on the output then stays red, so whatever it controls stays off until the wire is removed.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool IncubatorSignal { get; set; } = true;

        // [PrintRefund]
        [Option("Printing Pod: refund on Reject All", "Rejecting all Printables at the Printing Pod keeps part of its charge, so the next Printables come sooner. Accepting a Duplicant or care package is unchanged. The Reject All confirmation shows the time saved.", Duplicants)]
        [JsonProperty]
        public bool PrintRefund { get; set; } = false;

        // A modest refund: rejecting is no longer a pure loss but still costs more than half a wait. The cap of 50 keeps
        // a reject from ever being worth more than half an interval, so printing stays the better choice whenever an
        // offer is usable.
        [Option("Printing Pod: refund (%)", "Share of the wait given back on Reject All. At 30 the usual 3-cycle wait becomes 2.1 cycles. 0 keeps the game's behaviour.", Duplicants)]
        [Limit(0, 50)]
        [JsonProperty]
        public int PrintRefundPercent { get; set; } = 30;

        // [AthleticGenerator]
        [Option("Athletic Manual Generator", "A Duplicant running a Manual Generator makes a little more power the higher its Athletics: +1.25% per point, up to the cap below (the default +25%, reached at Athletics 20, gives 500 W instead of 400 W). Low or negative Athletics costs nothing. Remote Workers get no bonus. The generator's status shows the bonus while it is being run, and its wattage, the power overlay and the circuit totals include it.", Buildings)]
        [JsonProperty]
        public bool AthleticGenerator { get; set; } = false;

        [Option("Athletic Manual Generator: cap (%)", "The most Athletics can add to a Manual Generator's 400 W. 0 turns the bonus off.", Buildings)]
        [Limit(0, 50)]
        [JsonProperty]
        public int AthleticGeneratorCap { get; set; } = 25;

        // [ResearchQueue]
        [Option("Research queue", "In the Research screen, click a technology to research it, with any prerequisites it is missing, after everything already queued, even in another branch of the tree. Research then moves on to the next queued target by itself. Clicking a queued technology cancels it and any queued research that needs it; to research something else first, cancel the current target, then click it. Numbers on the technologies show the order, and a Queue box at the top of the side panel lists it (its preset filters then fold into a Presets button). The queue is saved with the colony and kept, unused, while this option is off; without this mod only the current target is kept.", Interface)]
        [JsonProperty]
        public bool ResearchQueue { get; set; } = true;

        // [StorageCapacity]
        // Up to 10: a 200 t Storage Bin or a 10 t Gas Reservoir is generous already. Material cost is not scaled: this
        // is a convenience choice, not a new tier.
        [Option("Storage capacity", "Multiplies how much storage buildings hold, with one multiplier per group below. At 1, the default, a building holds exactly what it does in the base game and nothing is changed. Larger storage means fewer buildings are needed. A change applies at once, to new and existing buildings: the limit slider, fill meter, automation signals and capacity shown follow it. A limit you set with a building's slider is kept, and capped at the capacity. Lowering a multiplier never removes anything: a building holding more than its new capacity keeps it and takes no more until it holds less. Rocket cargo bays, conveyor buildings, critter feeders, canister and bottle buildings and production buildings are not changed. The Codex shows the new figures after a restart.", Buildings)]
        [JsonProperty]
        public bool StorageCapacity { get; set; } = false;

        [Option("Storage capacity: solid storage", "Multiplier for the Storage Bin (20,000 kg), Smart Storage Bin (20,000 kg), Automatic Dispenser (20,000 kg) and Storage Tile (1,000 kg). 1 is the base game.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        public float StorageCapacitySolid { get; set; } = 1f;

        [Option("Storage capacity: food storage", "Multiplier for the Ration Box (150 kg), Refrigerator (100 kg) and, with its pack, the Mini Fridge (50 kg). 1 is the base game.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        public float StorageCapacityFood { get; set; } = 1f;

        [Option("Storage capacity: Liquid Reservoir", "Multiplier for the Liquid Reservoir (5,000 kg); its pipe intake follows. 1 is the base game.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        public float StorageCapacityLiquid { get; set; } = 1f;

        [Option("Storage capacity: Gas Reservoir", "Multiplier for the Gas Reservoir (1,000 kg); its pipe intake follows. 1 is the base game.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        public float StorageCapacityGas { get; set; } = 1f;

        // [FoodStorageDefaults]
        [Option("Sorted food storage filters", "A newly built Ration Box accepts only the discovered foods that never spoil (such as Nutrient Bars and Muckroot) and medicine; a newly built Refrigerator or Mini Fridge accepts only the foods that spoil. Food discovered later goes to the same side, as long as you have not changed that storage's filter. Only storages built after this option is on are set; existing ones, and ones given settings with Copy Settings or a blueprint, keep their own filter. Turning this off stops both; filters already set are kept.", Buildings)]
        [JsonProperty]
        public bool FoodStorageDefaults { get; set; } = true;

        // [RenameAsteroids]
        [Option("Rename asteroids", "Spaced Out: select an asteroid on the starmap and click the pencil beside its name to rename it, as for a rocket. The name is shown everywhere the asteroid is named. Clear the name to get the game's name back. Only asteroids whose real name is shown can be renamed; rocket interiors keep the game's naming. Names are saved with the colony; while this option is off, or without this mod, the game's names are shown, and they come back when it is on again.", Interface)]
        [JsonProperty]
        public bool RenameAsteroids { get; set; } = true;

        // [BuildableVacillator]
        [Option("Buildable Neural Vacillator", "Adds the Neural Vacillator to the Stations menu, next to the Skill Scrubber, researched with Micro-Targeted Medicine (Steel, Plastic and Diamond). It is built empty and needs a Vacillator Recharge before each use; recharges still come only from where the game gives them (Starmap missions, or the Artifact Analysis Station in Spaced Out). Each use gives the Duplicant one of four traits (Regenerative, Deep Diver's Lungs, Sunny Disposition, Beefsteak) they do not have yet; a Duplicant who has all four gains nothing and the charge is kept. Deconstructing a charged one drops its recharge. Vacillators found on the map are unchanged. Turning this on takes effect after a restart. Turned off, it leaves the build menu; ones already built keep working. A colony loaded without this mod loses its built Vacillators, with their materials and charges.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildableVacillator { get; set; } = false;

        // [GymSchedule]
        [Option("Exercise shifts", "Adds the Gym room: two or more Manual Generators, no other generators, a decor building, 12 to 64 tiles; Duplicants running its generators gain 25% more Athletics experience. Adds an Exercise shift to the Schedule screen, painted like Work or Downtime; nothing changes until you paint one. During it a Duplicant goes to the nearest free Manual Generator in a Gym and runs it until the shift ends, whatever the battery charge: power is made as usual (and lost if the batteries are full), and Athletics is gained as usual, with the Gym's bonus. A Duplicant who finds no Gym, no free generator, or none they can reach, works instead, as in a Work shift. Eating and bathroom breaks follow Work-shift rules, Exercise is not Downtime for Morale, and red alert and urgent errands come first. A colony loaded without this mod keeps Exercise hours as Work hours. Turning this on takes effect after a restart; turning it off at once makes Gyms ordinary rooms, Exercise shifts Work shifts, and hides the button.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool GymSchedule { get; set; } = true;

        // [AchievementTracker]
        [Option("Achievement tracker", "Adds a button under the colony name (top left) that opens this colony's achievements: which are earned, how far along the others are (each requirement's progress as the colony summary words it, with a bar where it has numbers), and which can no longer be earned in this colony. Tick Pin on the ones you are going for to keep their progress in a small list at the top centre of the screen; a pinned achievement that is earned shows it for a few seconds and leaves the list, one that becomes impossible stays marked until unpinned. It only reads the game's own achievement tracking and never changes it. Pins are saved with the colony and kept while this option is off.", Interface)]
        [JsonProperty]
        public bool AchievementTracker { get; set; } = true;

        // [PipPlantNotice]
        [Option("Pip planting notice", "When a Pip plants a seed, a notice appears at the top of the screen naming the new plant (and its asteroid). Clicking it moves the camera to the plant and selects it. Several plantings share one notice with a count, and each click goes to the next plant. A notice goes away once clicked, or after a minute of unpaused play. Plantings in unexplored areas are not reported.", Interface)]
        [JsonProperty]
        public bool PipPlantNotice { get; set; } = true;

        [Option("Pip planting notice: sound", "Plays the game's soft notification sound when a Pip planting notice appears.", Interface)]
        [JsonProperty]
        public bool PipPlantNoticeSound { get; set; } = true;

        // [RocketNotices]
        [Option("Rocket notices", "Spaced Out: when a rocket reaches a destination where it stays in space (a space POI or an empty hex), a notice appears at the top left. A second one says when nothing on the rocket can collect any more (Drillcone out of diamond, POI depleted, cargo bays full, nothing left in the hex) and goes away when it collects again or leaves. No sound. Clicking a notice selects the rocket. Rockets on a round trip get none. Turning this off removes the notices.", Interface)]
        [JsonProperty]
        public bool RocketNotices { get; set; } = true;

        // [SweepyDockPorts]
        [Option("Sweepy's Dock outputs", "Adds two outputs to Sweepy's Dock, on its top row: a conveyor output (right) for the debris Sweepy sweeps and a liquid output (left) for the liquid it mops. With a rail or pipe on an output, what it carries leaves the dock by itself while the dock has power, Duplicants no longer empty that part by hand, and Sweepy keeps working instead of waiting at a full dock. A blocked rail or pipe backs up into the dock, as for any building. With nothing on an output, Duplicants empty the dock as in the base game. Takes effect after a restart; a colony loaded without it keeps its docks, and rails or pipes left on the outputs simply carry nothing.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool SweepyDockPorts { get; set; } = true;

        // [HairstyleContent]
        [Option("Hairstyle and Duplicant mods without Dupery", "Lets the Workshop's hairstyle and custom Duplicant mods made for Dupery work without Dupery: their hairstyles are added to the game and their Duplicants can be printed and chosen for a new colony, with their own names, traits and looks. Only enabled mods are read, when the game starts; a mod with mistakes in its file is listed in the game log and its faulty entries are left out. Turned off, those Duplicants are no longer offered, but ones already in a colony keep their looks while the hairstyle mod stays enabled. If a hairstyle mod is removed, its Duplicants in a colony get a base-game look and personality when the colony loads instead of the game crashing. Does nothing while Dupery or Dupery Fixed is enabled, which load these mods themselves.", Duplicants)]
        [JsonProperty]
        public bool HairstyleContent { get; set; } = true;

        // [ExtraDuplicants]
        [Option("Extra Duplicants", "Adds 36 new Duplicants, each with their own new hairstyle, name and personality, to the ones the Printing Pod and a new colony can offer. Long hair falls behind the shoulders and over the back. Turned off, they are no longer offered, but ones already in a colony stay as they are.", Duplicants)]
        [JsonProperty]
        public bool ExtraDuplicants { get; set; } = true;

        // [StuckRecovery]
        [Option("Entombed Duplicants step back", "When a Duplicant is entombed (sand, debris or a new tile fills its cell), it is moved back to a spot it stood on moments ago, at most 4 tiles away, instead of to the nearest open cell, which can be a sealed pocket on the other side of a wall. A Duplicant whose floor disappears under it steps back the way it came, when that is one of the moves the game allows, instead of to whichever side the game tries first. Spots that are still open and connected to the rest of the colony come first; if none is left, the game's own rescue applies. Spots are remembered only while the game runs, so just after loading the game's own rescue applies until the Duplicant has moved. Rovers and Biobots are not affected.", Duplicants)]
        [JsonProperty]
        public bool StuckRecovery { get; set; } = true;

        // [UnburyItems]
        [Option("Free items stuck in Neutronium", "A loose item (debris, an egg, a seed, an artifact, a dead Duplicant) that ends up inside Neutronium, which can never be dug, is moved to the nearest cell that is not Neutronium, at most 4 tiles away on the same asteroid, preferring the cell it came from and then the cells above. If that cell is ordinary rock, the item is buried there as usual and can be dug out; it is never carried past diggable rock. Items already stuck are moved when a colony loads or this option is turned on. Items deeper than 4 tiles, stored or carried items, and living Duplicants, critters and robots are not affected. Nothing is saved.", Buildings)]
        [JsonProperty]
        public bool UnburyItems { get; set; } = true;

        // [Blueprints]
        [Option("Blueprints", "Save an area of your colony as a blueprint file: its tiles, buildings, pipes, rails, wires and automation, with their materials, rotation, building settings and skins. Blueprints are kept in Documents\\Klei\\OxygenNotIncluded\\BlueprintLibrary, in folders of your choice, and can be shared as files or as text. Nothing is added to the colony's save. Turned off, the Blueprints button and tools are gone and the files are left alone.", Buildings)]
        [JsonProperty]
        public bool Blueprints { get; set; } = true;

        [Option("Blueprints: put my name on blueprints", "New blueprints say who made them: the name below, or your platform (Steam) user name when it is empty. When saving, the name can still be changed or cleared for that blueprint. Off: blueprints are saved without a name.", Buildings)]
        [JsonProperty]
        public bool BlueprintsSignName { get; set; } = true;

        [Option("Blueprints: name on my blueprints", "The name shown as Created by on blueprints you save. Leave it empty to use your platform (Steam) user name.", Buildings)]
        [JsonProperty]
        public string BlueprintsCreatorName { get; set; } = string.Empty;

        /// <summary>The blueprint window's size, position and side bar, kept between sessions. Edited by using the window.</summary>
        [JsonProperty]
        public GravitasToolkit.Features.Blueprints.BlueprintsWindowState BlueprintsWindow { get; set; } = new GravitasToolkit.Features.Blueprints.BlueprintsWindowState();

        // [BionicStressReactions]
        [Option("Bionic stress and joy reactions", "New Bionic Duplicants get a random stress reaction (Stunner, Destructive or Vomiter) and Overjoyed response (Rainmaker, Flash Mobber, Super Productive or Sparkle Streaker). A Bionic's vomit, from stress or radiation sickness, is gunk taken from its own gunk tank; with the tank empty, nothing comes out. Duplicants already in the colony keep their reactions; a Bionic Banshee or Ugly Crier from an earlier version keeps working, crying gunk from its tank. Turned off, new Bionic Duplicants get the base game's reactions again; those already printed keep theirs, their vomit gunk as in the base game.", Duplicants)]
        [JsonProperty]
        public bool BionicStressReactions { get; set; } = false;

        // [PlanWithoutMaterials]
        [Option("Plan without materials", "Build orders can be placed with a material the colony does not have enough of yet: a material you have discovered can be picked even when it is short, and the order waits until Duplicants can bring it. Nothing is built for free. Materials you have not discovered stay hidden, and opening a building still picks one in stock first. Turned off, orders already placed stay and are built as usual.", Buildings)]
        [JsonProperty]
        public bool PlanWithoutMaterials { get; set; } = true;

        // [SafeRowDeconstruct]
        [Option("Deconstruct rows from the far end", "A row of tiles or ladders held at one end only is taken apart from its far end, and Duplicants never stand on the part still to go, so they keep their way back. Slower when several Duplicants share such a row.", Duplicants)]
        [JsonProperty]
        public bool SafeRowDeconstruct { get; set; } = true;

        // [GermOverlayFilter]
        [Option("Germ overlay filter", "In the germ overlay, click a germ type in the legend to hide it on cells, buildings, items and pipes; click again to show it. The choice lasts until you leave the colony. Turning this off shows every germ again.", Interface)]
        [JsonProperty]
        public bool GermOverlayFilter { get; set; } = true;

        // [GermSensorFilter]
        [Option("Germ sensor filter", "Adds a germ type list to the Germ Sensor and the pipe and conveyor germ sensors: an unticked type reads as no germs. Every type is ticked at first, including types added later. Saved with each sensor and copied with Copy Settings. Turning this off makes sensors read every germ again; their lists are kept for when it is back on.", Automation)]
        [JsonProperty]
        public bool GermSensorFilter { get; set; } = true;

        // [PollenMood]
        [Option("Floral Scent lifts morale", "Smelling flowers gives +1 morale for as long as the game's own \"Smelled Flowers\" effect lasts. Duplicants with Allergies still sneeze instead. Turning this off removes the bonus at once.", Duplicants)]
        [JsonProperty]
        public bool PollenMood { get; set; } = false;

        // [GermDifficulty]
        [Option("Germs world setting", "Adds a Germs setting after Disease to the game settings of a new colony, in the game's screen and the New colony window. Default plays as the base game. Hardy and Virulent make Slimelung live longer in oxygen and water, germs grow faster on warm food, untreated sicknesses last longer, Food Poisoning lasts longer and its patients carry its germs, germy irrigation reaches the harvest, and biomes start with more germs; Virulent also puts the germs of liquid on Duplicants who wade through it. Chosen when the colony is created and saved with it; a Default colony saves nothing. Takes effect after a restart. Turned off, a colony plays as the base game from the next time it is loaded, and a chosen level stays in its save until the option is back on.", "World generation")]
        [JsonProperty]
        [RestartRequired]
        public bool GermDifficulty { get; set; } = true;

        // [GermsAbsorbed]
        [Option("Germs Absorbed", "Each Duplicant absorbs the germs it breathes, eats and drinks, shown per germ in its vitals; the amount falls a little every cycle, faster asleep or with a doctor, and not at all while sick with that germ's illness and untreated. Past the illness's threshold, which varies a little from one Duplicant to another, the Duplicant wakes up sick. This replaces the game's hidden contraction roll, which picks a Duplicant at random from everyone exposed. At Default a Duplicant absorbs at most one heavy dose a cycle, so nobody falls sick sooner than with the game's odds. On Hardy and Virulent germs (the Germs world setting) there is no such limit, the thresholds are lower, germs on the body of illnesses caught by eating or contact are taken in until washed off, radiation germs are absorbed too (Internal Contamination, with Spaced Out), and an untreated illness gets worse in named stages (Hardy: one more stage; Virulent: up to death, except Food Poisoning); a doctor at a Triage Cot stops it, and a cure after a bad stage leaves an after-effect for some cycles. Adds a Sickness diagnostic. Turned off, the game's roll returns at once and stages stop; absorbed amounts stay in the save, unused, until it is back on.", Duplicants)]
        [JsonProperty]
        public bool GermsAbsorbed { get; set; } = false;

        // [SteamDeck]
        [Option("Steam Deck controls", "On a Steam Deck: hold Y for the Build wheel, X for the tools, R2 for the overlays and the D-pad for the management screens. A tap of Y takes the last building again; other taps do what the game does. L4 copies a building and L5 gives the Cancel tool. Lines and boxes take two presses instead of a hold. The cursor slows over buttons, and two fingers on the touchscreen zoom and move the camera. Only with the compact interface: L2 (or R5) opens the Actions of what is selected, the D-pad walks its settings, holding L4 copies settings, a tap of R2 swaps back to the last overlay, holding View speeds the game up, L3 opens the places overview, and the D-pad steps one cell with something in hand. L2, R2 and L3 come from the mod's own controller layout, which Steam takes at the next game start in place of the game's (a layout you edited yourself is replaced too). Turning it off gives back the game's controls and interface size at once; the game's controller layout comes back after the next restart of the Deck.", Interface)]
        [JsonProperty]
        public bool SteamDeck { get; set; } = true;

        [Option("Steam Deck: also with a controller on PC", "Turns the Steam Deck controls on whenever a controller is used, not only on a Steam Deck. The interface size and touch stay Deck only.", Interface)]
        [JsonProperty]
        public bool SteamDeckOnPc { get; set; }

        [Option("Steam Deck: wheels", "Holding Y, X, R2 or a D-pad direction opens a wheel of build categories, tools, overlays or management screens. A tap of Y takes the last building again; other taps do what they always did. L5 gives the Cancel tool.", Interface)]
        [JsonProperty]
        public bool SteamDeckWheels { get; set; } = true;

        [Option("Steam Deck: compact interface", "In a colony: one bar across the top (time and speed, the asteroid's meters, the screens, the alerts), the asteroid's diagnostics and your pinned resources in a column on the right (a touch opens all of them), and the build menu, the tools and the overlays as three buttons in the bottom corners. The game's own rows of buttons are hidden, not removed. The Controls page in the pause menu shows every button.", Interface)]
        [JsonProperty]
        public bool SteamDeckHud { get; set; } = true;

        [Option("Steam Deck: vibration", "A short pulse in the hand when a wheel moves to another slot, when a building cannot go where it is, and when a list or a hold of B reaches its end.", Interface)]
        [JsonProperty]
        public bool SteamDeckHaptics { get; set; } = true;

        [Option("Steam Deck: one-time tips", "Each shortcut tip shows once, the first time you take the long way (three B presses: hold B instead).", Interface)]
        [JsonProperty]
        public bool SteamDeckNudges { get; set; } = true;

        /// <summary>The one-time tips already shown, by id, comma-separated (the player's, not the colony's).</summary>
        [JsonProperty]
        public string SteamDeckNudgesSeen { get; set; } = string.Empty;

        /// <summary>The overlays wheel's favourites, overlay mode ids comma-separated (empty: the defaults).</summary>
        [JsonProperty]
        public string SteamDeckOverlayFavourites { get; set; } = string.Empty;

        /// <summary>The tools wheel's favourites, the game's tool names comma-separated (empty: the defaults).</summary>
        [JsonProperty]
        public string SteamDeckToolFavourites { get; set; } = string.Empty;

        [Option("Steam Deck: area tools by two presses", "Dig, mop, sweep and the other area tools: press to set a corner, move, press again to confirm, instead of holding the button.", Interface)]
        [JsonProperty]
        public bool SteamDeckTwoPress { get; set; } = true;

        [Option("Steam Deck: cursor help", "How the cursor behaves over buttons.", Interface)]
        [JsonProperty]
        public GravitasToolkit.Features.SteamDeck.CursorHelpMode SteamDeckCursor { get; set; } = GravitasToolkit.Features.SteamDeck.CursorHelpMode.Slow;

        [Option("Steam Deck: settings by the D-pad", "With something selected, the D-pad walks its settings and details: A ticks or presses, L1 / R1 move a slider by a tenth, B goes back. The camera stick also moves through the panel while the cursor is over it.", Interface)]
        [JsonProperty]
        public bool SteamDeckPanels { get; set; } = true;

        [Option("Steam Deck: interface size", "The interface size used on a Steam Deck in a colony; menus keep the game's size so they fit. The game's own size setting comes back when this is set to Game's or the controls are turned off.", Interface)]
        [JsonProperty]
        public GravitasToolkit.Features.SteamDeck.DeckUiSize SteamDeckUiSize { get; set; } = GravitasToolkit.Features.SteamDeck.DeckUiSize.Game;

        [Option("Steam Deck: touch", "On the Steam Deck's touchscreen: pinch to zoom and drag with two fingers to move the camera.", Interface)]
        [JsonProperty]
        public bool SteamDeckTouch { get; set; } = true;

        [Option("Steam Deck: main menu", "The main menu as large buttons for thumbs and the D-pad: Resume first, then New Game and Load Game, then small tiles; the news sits in the corner. Each button opens the game's own screen. Off, or with a mouse on a PC, it is the game's menu.", Interface)]
        [JsonProperty]
        public bool SteamDeckMainMenu { get; set; } = true;

        [Option("Steam Deck: input log", "For finding a problem: writes every press, touch and switch between controller and mouse to deck-input.log in the mod's config folder (mods/config/GravitasToolkit), up to 8 MB. Leave it off otherwise.", Interface)]
        [JsonProperty]
        public bool SteamDeckInputLog { get; set; }

        // [ModCleanup]
        [Option("Mod cleanup", "A Workshop mod you unsubscribe from always leaves the Mods screen, with its files. The game sometimes keeps it listed for good when its files could not be deleted; this removes it at the next start, or when the game quits if the mod was running. Only mods you are no longer subscribed to; nothing while Steam is not running. It also keeps a copy of every Workshop mod update waiting for the next start, so the game never switches a mod off because Steam or Mod Updater deleted that file, and ignores an update to the version a mod already has, which Mod Updater can repeat at every start and make the game restart for good. Turning it off gives back the game's own behaviour.", Interface)]
        [JsonProperty]
        public bool ModCleanup { get; set; } = true;

        // [SteelLadder]
        [Option("Steel Ladder", "Adds the Steel Ladder to the Base menu, after the Plastic Ladder, researched with it (Home Luxuries). Built from 50 kg of Steel, it looks like the ladders of the Gravitas ruins, climbs 1.5 times as fast as a Ladder (the Plastic Ladder: 1.2) and gives +5 decor around it. It can replace another ladder in place. Turning this on takes effect after a restart. Turned off, it leaves the build menu; ladders already built keep working. A colony loaded without this mod loses its Steel Ladders, with their steel.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool SteelLadder { get; set; }

        // [BuildableWoodPile]
        [Option("Buildable Wood Pile", "Frosty Planet: adds the Wood Pile to the Base menu, after the Storage Bin, researched with Refined Renovations. It is the game's own storage found on the map: built from 400 kg of Wood, it holds 20 t of Wood. Turning this on takes effect after a restart. Turned off, it leaves the build menu; piles already built stay and keep working.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildableWoodPile { get; set; } = true;

        // [HolidayDecorations]
        [Option("Holiday decorations", "Adds decorations to build and pick around real-world holidays, only in their season. Christmas (1 December to 6 January): the Holiday Tree (Furniture, after the Floor Lamp, researched with it), lit like a Floor Lamp when powered, where up to four Duplicants gather to chat in Downtime and get Festive Spirit (as good as the Water Cooler's Socialized); a gingerbread house Comfy Bed skin and a bauble Ceiling Light skin; snowman Ice Sculptures that artists may carve. Turning this on takes effect after a restart. Off, or off season, nothing new is offered; what was built, skinned or carved stays. A colony loaded without this mod loses its Holiday Trees with their materials, shows the skins in their usual look, and its snowmen become uncarved blocks again.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool HolidayDecorations { get; set; } = false;

        [Option("Christmas all year", "Offers the Christmas decorations every day of the year, not only from 1 December to 6 January.", Buildings)]
        [JsonProperty]
        [FeatureOption("HolidayDecorations")]
        public bool SeasonalChristmasAllYear { get; set; } = false;

        // [CrittersFallThroughOpenDoors]
        [Option("Critters fall through open doors", "A door set to Open is no longer ground for critters: a critter standing on it falls through, critters no longer walk onto it, and Dreckos and Pips no longer cling to it. Duplicants, and doors that are closed, on Auto or locked, are unchanged. Takes effect at once; turned off, open doors carry critters again.", Buildings)]
        [JsonProperty]
        public bool CrittersFallThroughOpenDoors { get; set; } = false;

        // [ReplacePowerBridges]
        [Option("Replace power bridges", "Build a wire bridge over another wire bridge, or a joint plate over another joint plate, to replace it, as with tiles and wires; a tile can replace a joint plate too. The new one must face the same way. With the Power overlay on, Deconstruct and Cancel also take joint plates, and act on a joint plate only in its own cell, not in its connector cells. Turning this on takes effect after a restart. Unfinished replacements are not kept in saves: after loading they are gone and what was delivered to them lies on the floor. Turned off, nothing new can be replaced; replacements already ordered still finish.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool ReplacePowerBridges { get; set; } = true;

        // [DupeLife]
        [Option("Dupe Life", "Duplicants make friends, partners and rivals, have a Social need, likes and a pet peeve, and follow two Fulfilment tracks with perks; a Life tab on each Duplicant, a Colony life screen with planned parties, dinners and memorials, a shared Comfy Bed and a Game Table. Never changes morale. Its parts have their own settings below. Takes effect after a restart. Turned off, nothing new happens; ties, records, plans, cakes and tables stay in the colony, unused, until it is back on.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLife { get; set; } = false;

        [Option("Ties between Duplicants", "Chats, shared meals, breaks and work build friendships, partnerships and rivalries, which Duplicants remember. Needed by the partner bed, the partner bedroom, seating near friends and the planned events. Turning this on takes effect after a restart. Turned off, ties stop changing; they are kept.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeSocial { get; set; } = true;

        [Option("Life tab", "A Life tab in a Duplicant's details: morale, Fulfilment, needs, likes and the people they know. Turning this on takes effect after a restart.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeLifeTab { get; set; } = true;

        [Option("Colony life screen", "A Colony life button in the top-right menu: the colony's figures, the coming cycles and their planned events, who to keep an eye on, the perk order and the chronicle. Turning this on takes effect after a restart.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeColonyLife { get; set; } = true;

        [Option("Shared Comfy Bed", "A Comfy Bed gets a second sleep spot for its owner's partner; a room with one shared bed is a Private Bedroom for both. Needs the ties. Turning this on takes effect after a restart. Turned off, the second sleeper loses the spot; who it was is kept.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeSharedBed { get; set; } = true;

        [Option("Seats near friends", "Friends and partners prefer to relax and eat near each other, rivals apart. Needs the ties. Turning this on takes effect after a restart.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeAffinity { get; set; } = true;

        [Option("Fulfilment", "Each Duplicant's days bring good and bad events, likes and a pet peeve, which feed the two Fulfilment tracks they follow (of six). Rewards: a perk at 33, 66 and 100 on each track while it holds the level, and Thriving (learns 10% faster, overjoyed more easily). Turning this on takes effect after a restart. Turned off, perks and Thriving stop applying; tracks and chosen perks are kept.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeFulfilment { get; set; } = true;

        [Option("Social need", "A Social need filled by time with others and drained each cycle; well socialised or lonely days feed the Company track. Turning this on takes effect after a restart.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeSocialNeed { get; set; } = true;

        [Option("Partner bedroom", "A room with exactly two Comfy Beds owned by two partners counts as a Private Bedroom. Needs the ties. Turning this on takes effect after a restart.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifePartnerBedroom { get; set; } = true;

        [Option("Planned events", "Parties and celebrations with a party cake, dinners and memorials, and their standing orders (print days, anniversaries, a regular party), planned from the Colony life screen. Parties need the Frosty Planet Pack. Needs the ties. Turning this on takes effect after a restart. Turned off, nothing is offered or run; plans and a cake already placed stay as they are.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeParties { get; set; } = true;

        [Option("Game Table", "A recreation building where two Duplicants play a board game: it fills their Social need and adds a calm day event. Turning this on takes effect after a restart. Turned off, it leaves the build menu; tables already built stay, unused.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeGameTable { get; set; } = true;

        [Option("Cycles in a year", "A Duplicant's print day and a partnership's anniversary come round once a year.", Duplicants)]
        [Limit(10, 500)]
        [JsonProperty]
        public int DupeLifeYearCycles { get; set; } = 50;

        /// <summary>Which features the options window lists: all, only those on, off or changed from their defaults. Set
        /// with the window's All / On / Off / Edited buttons and written at once, apart from Apply.</summary>
        [JsonProperty]
        public OptionsListFilter OptionsShowFilter { get; set; } = OptionsListFilter.All;

        public IEnumerable<IOptionsEntry> CreateOptions()
        {
            return new List<IOptionsEntry>();
        }

        /// <summary>Called by PLib after the dialog has written the file; this object holds the new values.</summary>
        public void OnOptionsChanged()
        {
            ClampLimits();
            Instance = this;
            FeatureRegistry.ApplyOptions();
        }

        private static List<KeyValuePair<PropertyInfo, LimitAttribute>> limitedProperties;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => ClampLimits();

        /// <summary>
        /// Brings every [Limit] number into its range, and a NaN or infinite one back to its default: PLib reads the
        /// file without checking, and a hand-edited file may hold anything.
        /// </summary>
        private void ClampLimits()
        {
            if (limitedProperties == null)
            {
                limitedProperties = new List<KeyValuePair<PropertyInfo, LimitAttribute>>();
                foreach (PropertyInfo property in typeof(Options).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    LimitAttribute limit = property.GetCustomAttribute<LimitAttribute>();
                    if (limit != null && property.CanWrite)
                    {
                        limitedProperties.Add(new KeyValuePair<PropertyInfo, LimitAttribute>(property, limit));
                    }
                }
            }
            Options defaults = null;
            foreach (KeyValuePair<PropertyInfo, LimitAttribute> entry in limitedProperties)
            {
                PropertyInfo property = entry.Key;
                double value = Convert.ToDouble(property.GetValue(this));
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    defaults = defaults ?? new Options();
                    property.SetValue(this, property.GetValue(defaults));
                    continue;
                }
                double clamped = Math.Max(entry.Value.Minimum, Math.Min(entry.Value.Maximum, value));
                if (clamped != value)
                {
                    property.SetValue(this, Convert.ChangeType(clamped, property.PropertyType));
                }
            }
        }
    }

    /// <summary>How the real-time clock writes the time.</summary>
    public enum ClockFormat
    {
        [Option("17:20")]
        TwentyFourHour,

        [Option("5:20 PM")]
        TwelveHour,

        [Option("17h20")]
        HourLetter,
    }

    /// <summary>Which features the options window lists. Values are saved as numbers: add new ones at the end.</summary>
    public enum OptionsListFilter
    {
        All,
        On,
        Off,
        Edited,
    }
}

namespace GravitasToolkit.Core
{
    /// <summary>How many Space discoveries a colony gets. Saved as numbers: add new ones at the end.</summary>
    public enum DiscoveryAmount
    {
        [Option("Few")]
        Few,

        [Option("Normal")]
        Normal,

        [Option("Many")]
        Many,
    }
}
