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
    [JsonConverter(typeof(OptionsFileConverter))]
    public sealed class Options : SingletonOptions<Options>, IOptions
    {
        private const string Camera = "Camera";
        private const string Automation = "Automation";
        private const string Buildings = "Buildings";
        private const string Interface = "Interface";
        private const string Sandbox = "Sandbox";
        private const string Duplicants = "Duplicants";

        /// <summary>The initializers give each option's default; a beta or alpha feature's switch then starts off.</summary>
        public Options()
        {
            FeatureStages.ApplyDefaults(this);
        }

        [Option("Zoom out further", "Lets the camera zoom out past the game's limit.", Camera)]
        [JsonProperty]
        public bool ZoomOut { get; set; } = true;

        [Option("Zoom out limit", "How far the camera can zoom out (the game's limit is 20). Very high limits cost frame rate.", Camera)]
        [Limit(20, 500)]
        [JsonProperty]
        [GameValue(20f)]
        public float ZoomOutMax { get; set; } = 100f;

        [Option("Higher sensor thresholds", "Lets you type sensor thresholds above the normal maximum.\n• The slider keeps its normal range; type the value instead.", Automation)]
        [JsonProperty]
        public bool SensorLimits { get; set; } = true;

        [Option("Sensor threshold multiplier", "A typed threshold can go up to the normal maximum times this value.", Automation)]
        [Limit(1, 100000)]
        [JsonProperty]
        [FeatureOption("SensorLimits")]
        [GameValue(1f)]
        public float SensorLimitFactor { get; set; } = 100f;

        [Option("Supply buildings that are switched off", "Duplicants keep supplying buildings that automation or a power cut has switched off.\n• Fuel and supplies for hand-fed buildings: generators, terrariums, research stations...\n• The building stays off, and nobody operates it, until it is back on.", Buildings)]
        [JsonProperty]
        public bool RefuelWhenDisabled { get; set; } = true;

        [Option("Supply switched-off fabricators", "Ingredients of queued recipes are also brought to switched-off cookers, refineries and other recipe buildings.", Buildings)]
        [JsonProperty]
        public bool RefuelWhenDisabledFabricators { get; set; } = true;

        [Option("Buildable natural backwall", "Adds Natural Backwall to the Base menu, next to Drywall.\n• Built from any solid material, it becomes the game's own natural backwall. Researched with Drywall.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildableBackwall { get; set; } = true;

        [Option("Automation-only deliveries", "Adds an Allow Manual Deliveries checkbox to buildings Duplicants supply by hand.\n• Generators, fabricators, farm plots, feeders.\n• Unticked, only Auto-Sweepers bring the materials; Duplicants still operate, empty and plant.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool NoManualDelivery { get; set; } = false;

        [Option("Queue for wash stations", "Adds an Enable Queue button to wash stations and Ore Scrubbers.\n• Where it is on, a passing Duplicant waits for a busy station instead of walking past.", Buildings)]
        [JsonProperty]
        public bool QueueForSinks { get; set; } = true;

        [Option("Queue at new stations", "New wash stations start with Enable Queue on.", Buildings)]
        [JsonProperty]
        public bool QueueForSinksNewStations { get; set; } = false;

        [Option("Queue for wash stations: longest wait at a wash station (seconds)", "A Duplicant still waiting after this long walks on unwashed.", Buildings)]
        [Limit(5, 60, 5)]
        [JsonProperty]
        [GameValue(0f)]
        public float QueueForSinksMaxWait { get; set; } = 20f;

        [Option("Suit dock waste output", "Adds outputs to suit docks, so worn-out suits and what is left in them don't land on the floor.\n• A conveyor and a gas output on suit docks, a liquid output on the Jet Suit Dock.\n• Worn suits leave on the rail, leftover oxygen through the gas pipe, leftover jet fuel through the liquid pipe.\n• Waste goes to the nearest dock within reach that has a rail or pipe on its outputs.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool SuitTrashOutput { get; set; } = true;

        [Option("Suit dock waste output: dock collects waste within (tiles)", "How far from a dock a worn-out suit can come off and still be collected, counted across plus up.", Buildings)]
        [Limit(5, 30, 5)]
        [JsonProperty]
        public float SuitTrashOutputDistance { get; set; } = 10f;

        [Option("Deconstructable Mini-Pod", "Lets the Mini-Pod be deconstructed and rebuilt elsewhere.\n• A rebuilt Mini-Pod must be activated again.", Buildings)]
        [JsonProperty]
        public bool MiniPodDeconstruct { get; set; } = true;

        [Option("Drywall hides pipes", "Drywall is drawn in front of pipes and conveyor rails and, if you like, wires.\n• Overlays still show them.", Buildings)]
        [JsonProperty]
        public bool DrywallHidesPipes { get; set; } = true;

        [Option("Drywall hides pipes: hide behind Drywall", "What Drywall is drawn in front of.", Buildings)]
        [JsonProperty]
        public DrywallCover DrywallHidesPipesWhat { get; set; } = DrywallCover.Everything;

        [Option("Compact hover card", "The hover card lists everything under the cursor in one compact window.\n• One row per thing, values in columns; critters and debris of one kind share a row.\n• The selected thing's full card appears beside it.\n• Overlays keep the game's cards, with debris grouped by kind.", Interface)]
        [JsonProperty]
        public bool DebrisCard { get; set; } = true;

        [Option("Compact hover card: most rows in the card (rows)", "Longer lists end with \"+N more\". In overlays, the debris list holds 2 rows fewer.", Interface)]
        [Limit(6, 24, 1)]
        [JsonProperty]
        public int DebrisCardMaxRows { get; set; } = 16;

        [Option("Show building ranges", "Shows the area a selected or placed building acts on.\n• Pumps and other gas or liquid intakes, the Liquid Tepidizer, cooling fans.", Interface)]
        [JsonProperty]
        public bool BuildingRanges { get; set; } = true;

        [Option("Building ranges: show when selected", "Shows the area when you select a building, plant or critter, not only while placing a building.", Interface)]
        [JsonProperty]
        [GameValue(false)]
        public bool BuildingRangesSelected { get; set; } = true;

        [Option("Pip planting overlay", "Adds an overlay showing where a Pip can plant a seed, and why not elsewhere.", Interface)]
        [JsonProperty]
        public bool PipPlantOverlay { get; set; } = true;

        // [GeyserOverlay]
        [Option("Geysers overlay", "Adds an overlay showing every revealed geyser, vent and volcano, even buried ones.\n• Its kind, and an outline coloured by state: erupting, active or dormant.", Interface)]
        [JsonProperty]
        public bool GeyserOverlay { get; set; } = false;

        [Option("Geysers overlay: names under geysers", "Writes each geyser's kind under it. The hover card shows it too.", Interface)]
        [JsonProperty]
        public bool GeyserOverlayNames { get; set; } = true;

        [Option("Geysers overlay: name size (%)", "Size of the names. Larger names of close geysers can overlap.", Interface)]
        [OptionUnder(nameof(GeyserOverlayNames))]
        [Limit(100, 200, 10)]
        [JsonProperty]
        public int GeyserOverlayNameSize { get; set; } = 100;

        [Option("Settings in the automation overlay", "The automation overlay writes each sensor's or gate's setting on the building.", Interface)]
        [JsonProperty]
        public bool LogicLabels { get; set; } = true;

        [Option("Automation settings: label size (%)", "Smaller labels overlap less in a dense automation room; larger ones read better zoomed out.", Interface)]
        [Limit(70, 200, 10)]
        [JsonProperty]
        public int LogicLabelsSize { get; set; } = 100;

        // [PerfMonitor]
        [Option("Frame rate meter", "Shows the frame rate next to the colony's calories at the top of the screen.\n• Click it for the Performance window: whether the game keeps up with your speed, how often it stutters, what costs the most.", Interface)]
        [JsonProperty]
        public bool PerfMonitor { get; set; } = true;

        /// <summary>The window's top left as fractions of the screen; null = below the meter. Edited by dragging.</summary>
        [JsonProperty]
        public float[] PerfMonitorWindowPlace { get; set; }

        // [RealTimeClock]
        [Option("Real-time clock", "Shows your computer's time at the top of the screen, after the frame rate.\n• Its tooltip gives the time played this session and in the colony.", Interface)]
        [JsonProperty]
        public bool RealTimeClock { get; set; } = true;

        [Option("Clock format", "How the clock writes the time.", Interface)]
        [JsonProperty]
        public ClockFormat RealTimeClockFormat { get; set; } = ClockFormat.TwentyFourHour;

        // [DiscordStatus]
        [Option("Discord status", "Shows your colony in your Discord status, for your friends to see.\n• Colony name and cycle, Duplicants and time played, as chosen below.\n• Needs the Discord app running on this computer.", Interface)]
        [JsonProperty]
        public bool DiscordStatus { get; set; } = false;

        [Option("Discord: colony and cycle", "Shows the colony's name and the cycle, e.g. \"Slushino colony\", \"Cycle 152\".", Interface)]
        [JsonProperty]
        public bool DiscordStatusColony { get; set; } = true;

        [Option("Discord: Duplicants", "Shows how many Duplicants the colony has.", Interface)]
        [JsonProperty]
        public bool DiscordStatusDuplicants { get; set; } = true;

        [Option("Discord: time played", "Shows how long you have played since the colony was loaded.", Interface)]
        [JsonProperty]
        public bool DiscordStatusTime { get; set; } = true;

        // [UnifiedRates]
        [Option("Rates per second and per cycle", "Every rate shows both per second and per cycle.\n• e.g. 1.2 kg/s (720 kg/cycle), for masses, units and rads; calories per cycle only.", Interface)]
        [JsonProperty]
        public bool UnifiedRates { get; set; } = true;

        // [Darkness]
        [Option("Darkness", "Darkens the world where no light falls, so lamps and sunlight matter.\n• Only the view changes, and only without an overlay.", Interface)]
        [JsonProperty]
        public bool Darkness { get; set; } = false;

        [Option("Darkness strength (%)", "How dark an unlit cell gets: 0 is the normal view, 100 is black.", Interface)]
        [Limit(0, 100)]
        [JsonProperty]
        [GameValue(0)]
        public int DarknessStrength { get; set; } = 50;

        [Option("Darkness: light for full brightness (lux)", "How much light clears the darkness from a cell. Lower: a weak lamp is enough; higher: a room with one lamp stays dim.", Interface)]
        [Limit(200, 2000, 100)]
        [JsonProperty]
        public int DarknessFullLux { get; set; } = 1000;

        [Option("Darkness: Duplicant light range (%)", "Each Duplicant lights the darkness around its head, about 5 cells at 100 % (0: none). Only the view changes.", Interface)]
        [Limit(0, 200)]
        [JsonProperty]
        public int DarknessDupeLightRange { get; set; } = 100;

        // [VsyncSetting]
        [Option("Vertical sync setting", "Adds a Vertical Sync toggle to the game's Graphics options.\n• Once set, your choice is applied each time the game starts.", Interface)]
        [JsonProperty]
        public bool VsyncSetting { get; set; } = true;

        /// <summary>Vertical sync as set with the toggle in the Graphics options; null (not written) until first used.
        /// A player setting, kept here rather than in the game's player prefs so removing the mod leaves the game's
        /// own files as they were.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public bool? VsyncSettingOn { get; set; }

        [Option("Loading screen messages", "Replaces \"Loading...\" with lines about the Duplicants.\n• On Windows the lines change during the load, with a progress bar that learns how long each colony takes.", Interface)]
        [JsonProperty]
        public bool LoadingScreen { get; set; } = true;

        /// <summary>Load times that feed the loading progress bar: per colony folder ("colony:"), seconds per MB of save past a fixed 5 s; per scene ("scene:"), seconds.</summary>
        [JsonProperty]
        public Dictionary<string, float> LoadSeconds { get; set; } = new Dictionary<string, float>();

        /// <summary>Where the player put the windows that move (<see cref="WindowMove"/>), by name: the middle of the title across the screen and its top down it, as shares of the screen.</summary>
        [JsonProperty]
        public Dictionary<string, float[]> WindowPlaces { get; set; } = new Dictionary<string, float[]>();

        [Option("Autosave waits for drags", "An autosave waits until you release the mouse instead of interrupting a drag.", Interface)]
        [JsonProperty]
        public bool AutosaveDragFix { get; set; } = true;

        // [ReplacementTileJoins]
        [Option("Tiles built over tiles join their row", "A tile being built over another tile (mesh, airflow, insulated...) joins its neighbours of the same kind instead of drawing as a lone block.", Interface)]
        [JsonProperty]
        public bool ReplacementTileJoins { get; set; } = true;

        // [RoomSeriesColours]
        [Option("Room colours by series", "In the Room Overlay, every room type gets its own shade; only a room and its upgrades share a colour.\n• Mess Hall, Great Hall and Banquet Hall share one; a Kitchen no longer looks like a Mess Hall.", Interface)]
        [JsonProperty]
        public bool RoomSeriesColours { get; set; } = true;

        [Option("Geyser figures", "Adds more figures to a geyser's information.\n• Mass per eruption, average output while active, output per active period, stock needed for a dormancy.", Interface)]
        [JsonProperty]
        public bool GeyserCalculator { get; set; } = true;

        [Option("Auto-complete Vacillator and Teleporter", "The Neural Vacillator and the Teleporter finish by themselves, without a button press.\n• The camera stays where it is.", Buildings)]
        [JsonProperty]
        public bool AutoEject { get; set; } = true;

        [Option("Neural Vacillator finishes by itself", "The Duplicant leaves as soon as the treatment ends, and the new trait comes as a notification.", Buildings)]
        [JsonProperty]
        public bool AutoEjectVacillator { get; set; } = true;

        [Option("Teleporter sends by itself", "The Duplicant leaves as soon as they stand on the Teleporter.", Buildings)]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public bool AutoEjectTeleporter { get; set; } = true;

        [Option("Mute alerts by building type", "Adds a Mute Alerts button to buildings that show alerts.\n• It hides notifications, status icons and damage bars for every building of that type.", Interface)]
        [JsonProperty]
        public bool MuteAlerts { get; set; } = true;

        /// <summary>Building types (prefab ids) whose alerts are muted. Edited in game with the Mute Alerts button, not in the dialog.</summary>
        [JsonProperty]
        public List<string> MutedBuildings { get; set; } = new List<string>();

        [Option("Instant tools in sandbox", "With sandbox Instant Build on, dig, deconstruct, mop, empty pipe and harvest act at once.", Sandbox)]
        [JsonProperty]
        public bool InstantSandbox { get; set; } = true;

        [Option("Sandbox tool additions", "Adds a choice of what the sandbox Destroy tool removes, and artifacts, geysers and more items to the Spawner.", Sandbox)]
        [JsonProperty]
        public bool SandboxTools { get; set; } = true;

        /// <summary>What the sandbox Destroy tool removes (SandboxTools.DestroyFilter as a number). Set with the tool's
        /// Destroy row and written at once.</summary>
        [JsonProperty]
        public int SandboxToolsDestroyFilter { get; set; }

        [Option("Sandbox can be locked again", "The sandbox button in the game options can also turn sandbox back off for the colony.", Sandbox)]
        [JsonProperty]
        public bool SandboxUnlock { get; set; } = true;

        // [SandboxDebug]
        [Option("Debug button in sandbox", "A Debug button beside Sandbox turns the game's debug keys on and off.\n• Appears once sandbox is unlocked; also turns the developer tools on and off. Off whenever a colony loads.", Sandbox)]
        [JsonProperty]
        public bool SandboxDebug { get; set; } = true;

        // [ClassicMagma]
        [Option("Classic magma", "Draws magma as a smooth glowing liquid, as before U59, instead of the cracked-crust texture.\n• Only the look changes; molten metals keep their texture.", Interface)]
        [JsonProperty]
        public bool ClassicMagma { get; set; } = false;

        // [AllSkins]
        [Option("All skins", "Use every base-game skin without owning it.\n• Building, clothing and artwork skins of the base game; DLC and cosmetic pack skins stay locked.", Interface)]
        [JsonProperty]
        public bool AllSkins { get; set; } = false;

        // [SweepByType]
        [Option("Sweep by type", "While the Sweep tool is selected, a panel lets you pick which kinds of items a drag marks.\n• The choice lasts until the game is closed, unless the tool is set to open with a fresh one.", Interface)]
        [JsonProperty]
        public bool SweepByType { get; set; } = true;

        [Option("Sweep by type: filter when the tool opens", "Which kinds are ticked each time you pick the Sweep tool.", Interface)]
        [JsonProperty]
        [GameValue(SweepFilterStart.Everything)]
        public SweepFilterStart SweepByTypeStart { get; set; } = SweepFilterStart.AsLeft;

        // [BetterAirFilters]
        [Option("Deodorizers on walls and ceilings", "Deodorizers can be rotated and built on walls and ceilings as well as floors.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BetterAirFilters { get; set; } = true;

        // [RotateBuildings]
        [Option("Rotate buildings", "Mirror most buildings with the Rotate key while placing them, and turn single-cell ones (sensors, switches, vents) to any side.\n• Ports move with the building.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool RotateBuildings { get; set; } = true;

        /// <summary>Set once Rotate Buildings has been on: from then on the defs stay rotatable, so mirrored buildings keep their side.</summary>
        [JsonProperty]
        public bool RotateBuildingsUsed { get; set; }

        // [InstantDoorControl]
        [Option("Instant door control", "Setting a door to Open, Auto or Locked takes effect at once, with no Duplicant errand.", Buildings)]
        [JsonProperty]
        public bool InstantDoorControl { get; set; } = false;

        [Option("Also the enable/disable button", "Enabling or disabling a building takes effect at once too.", Buildings)]
        [JsonProperty]
        public bool InstantDoorControlBuildings { get; set; } = false;

        // [BuildingReworks*], one feature per building
        [Option("Algae Terrarium", "Runs on polluted water from a pipe or a pool, with nothing to empty.\n• Absorbs more Carbon Dioxide.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksTerrarium { get; set; } = false;

        [Option("Algae Terrarium: extra Carbon Dioxide absorbed (%)", "How much more Carbon Dioxide it absorbs than the base game's 0.33 g/s.", Buildings)]
        [Limit(0, 200, 25)]
        [JsonProperty]
        [GameValue(0f)]
        public float BuildingReworksTerrariumCarbonDioxide { get; set; } = 50f;

        [Option("Ice-E Fan", "Cools through its metal body without a Duplicant, faster the better the metal conducts.\n• Can be built from refined metal.\n• Holds more ice, and its meltwater can leave by pipe.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksIceFan { get; set; } = false;

        [Option("Ice-E Fan: cooling without a Duplicant (%)", "How fast the ice cools the fan's metal body by itself; at 0, it cools only when cranked.\n• At 100: up to 16 kDTU/s, or 32 kDTU/s if built from refined metal.", Buildings)]
        [Limit(0, 150, 25)]
        [JsonProperty]
        [GameValue(0f)]
        public float BuildingReworksIceFanCooling { get; set; } = 100f;

        [Option("Ice-E Fan: ice held (kg)", "How much ice Duplicants fill it with.\n• They bring more once a third of it is gone.", Buildings)]
        [Limit(50, 1000, 50)]
        [JsonProperty]
        [GameValue(50f)]
        public float BuildingReworksIceFanIce { get; set; } = 300f;

        [Option("Algae Distiller", "Adds an optional Carbon Dioxide pipe input: 20% more algae, and a bit more polluted water.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksDistiller { get; set; } = false;

        [Option("Hydrofan", "Brings the Hydrofan back as a radiator: the liquid piped through it cools or heats the room to the temperature you set.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksHydrofan { get; set; } = false;

        [Option("Hydrofan: heat exchange (%)", "How fast heat moves between the liquid and the room.\n• At 100: 0.5 kDTU/s per °C of difference, up to 10 kDTU/s.", Buildings)]
        [Limit(50, 200, 25)]
        [JsonProperty]
        public float BuildingReworksHydrofanExchange { get; set; } = 100f;

        [Option("Ore Scrubber", "Stops a Duplicant only as long as the cleaning takes.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksOreScrubber { get; set; } = false;

        [Option("Ore Scrubber: also cleans the Duplicant", "Once the carried items are clean, it removes the germs on the Duplicant too, as many as a Wash Basin.", Buildings)]
        [JsonProperty]
        [GameValue(false)]
        public bool BuildingReworksOreScrubberBody { get; set; } = true;

        [Option("Incubator: faster hatching", "Power alone speeds up hatching, and a song lasts longer.\n• Uses no power while a hatched critter waits.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksIncubator { get; set; } = false;

        [Option("Incubator: hatching speed with power alone (x)", "How fast an egg without a song hatches in a powered Incubator.\n• A song replaces this with its own speed, 5 times the normal one.", Buildings)]
        [Limit(1, 4, 0.5)]
        [JsonProperty]
        [GameValue(1f)]
        public float BuildingReworksIncubatorPowerSpeed { get; set; } = 2f;

        [Option("Incubator: a song lasts (cycles)", "How long a song counts while the egg stays in the Incubator.\n• Songs already sung keep their time.", Buildings)]
        [Limit(1, 8, 1)]
        [JsonProperty]
        [GameValue(1)]
        public int BuildingReworksIncubatorSongCycles { get; set; } = 3;

        [Option("Sublimation Station", "Can also process Polluted Mud into polluted oxygen and polluted water.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksSublimation { get; set; } = false;

        [Option("Steam Engine", "The hotter the steam at launch, the faster the rocket.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksSteamEngine { get; set; } = false;

        [Option("Steam Engine: steam heat for +1 power (°C)", "How much hotter than 150 °C the steam must be for each extra point of engine power, up to +13.\n• 25 °C of difference is 45 °F.", Buildings)]
        [Limit(10, 50, 5)]
        [JsonProperty]
        public float BuildingReworksSteamEngineDegrees { get; set; } = 25f;

        [Option("Radiation Lamp", "Shines brighter, gives light, and can burn Enriched Uranium for much stronger radiation.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildingReworksRadiationLamp { get; set; } = false;

        [Option("Radiation Lamp: radiation from Uranium Ore (rads)", "How strong the beam is with Uranium Ore; the lamp burns the same amount.", Buildings)]
        [Limit(240, 480, 20)]
        [JsonProperty]
        [GameValue(240f)]
        public float BuildingReworksRadiationLampOreRads { get; set; } = 320f;

        [Option("Radiation Lamp: radiation from Enriched Uranium (rads)", "How strong the beam is with Enriched Uranium; the lamp burns the same amount.", Buildings)]
        [Limit(500, 1200, 50)]
        [JsonProperty]
        public float BuildingReworksRadiationLampEnrichedRads { get; set; } = 800f;

        [Option("Radiation Lamp: gives light", "The lamp lights the tiles along its beam with 1,000 lux.", Buildings)]
        [JsonProperty]
        [GameValue(false)]
        public bool BuildingReworksRadiationLampLight { get; set; } = true;

        // [RocketHatchAccess]
        [Option("Rocket hatch access", "Choose who may board or leave each rocket, from the door permissions screen on its habitat module or its inner door.\n• Right arrow: may board. Left arrow: may leave.\n• During a launch or a crew call, the crew's orders come first.\n• A Duplicant forbidden to leave can get stuck inside.", Buildings)]
        [JsonProperty]
        public bool RocketHatchAccess { get; set; } = false;

        // [DuplicantListSearch]
        [Option("Duplicant search", "A search field above the lists of Duplicants and robots in the door permission, building assignment and rocket crew screens.\n• Type part of a name to show only the matching rows.", Interface)]
        [JsonProperty]
        public bool DuplicantListSearch { get; set; } = false;

        // [InstantSwitchToggle]
        [Option("Instant switch toggle", "Shift-click a Switch, Signal Switch or Power Shutoff to flip it without selecting it.\n• On a Steam Deck, hold A or a finger on it.\n• While paused, the flip waits for the unpause; flip it again to cancel.", Automation)]
        [JsonProperty]
        public bool InstantSwitchToggle { get; set; } = true;

        // [QuietDailyReport]
        [Option("Quiet daily report", "The daily report no longer announces itself every cycle.\n• Hides the \"report ready\" alert and its mark on the Reports button.", Interface)]
        [JsonProperty]
        public bool QuietDailyReport { get; set; } = true;

        // [OpenPrintables]
        [Option("Open Printables from the alert", "Clicking the \"New Printables are available\" alert opens the window where you pick one, without moving the camera.\n• The pick is printed at the Printing Pod of the asteroid on screen; if it has none, at your first pod.", Interface)]
        [JsonProperty]
        public bool OpenPrintables { get; set; } = false;

        // [HideAlerts]
        [Option("Hide alerts", "Dismiss alerts, or hide a kind of alert for good.\n• Point at an alert: the × dismisses it until the game raises it again, the crossed eye hides that kind.\n• A \"hidden\" line under the list shows them again.", Interface)]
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
        [Option("Material properties when choosing a material", "Shows thermal conductivity, specific heat capacity and melting point wherever you choose a building's material.\n• In each material's tooltip and under the material buttons, when building and when changing a building's material.", Interface)]
        [JsonProperty]
        public bool MaterialProperties { get; set; } = true;

        // [SkillQueue]
        [Option("Skill queue", "Queue skills in the Skills screen; Duplicants learn them as skill points come.\n• Click a skill not yet learnable to queue it with its missing prerequisites; click a queued one to remove it.\n• Shift+click queues or removes any skill.", Duplicants)]
        [JsonProperty]
        public bool SkillQueue { get; set; } = true;

        [Option("Skill queue: wait for morale", "A queued skill is learned only once the Duplicant's morale can afford it, so the queue never causes stress.", Duplicants)]
        [JsonProperty]
        public bool SkillQueueWaitForMorale { get; set; } = true;

        [Option("Skill queue: spare morale to keep (morale)", "A queued skill waits until learning it leaves this much morale above the Duplicant's need; Overjoyed takes 8.", Duplicants)]
        [OptionUnder(nameof(SkillQueueWaitForMorale))]
        [Limit(0, 10)]
        [JsonProperty]
        [GameValue(0)]
        public int SkillQueueSpareMorale { get; set; } = 0;

        // [QuietSkillPoints]
        [Option("Quiet skill points", "Opening a Duplicant's skill tree silences the notices about their unspent skill points until they earn another.\n• The Printing Pod's icon, the alert on the Skills button and the PC interface's badge.", Duplicants)]
        [JsonProperty]
        public bool QuietSkillPoints { get; set; } = true;

        // [WrangleAndCarry]
        [Option("Wrangle and carry", "The Duplicant who wrangles a critter carries it straight to a Critter Drop-Off that wants it.\n• By hand or at a Critter Pick-Up, when a Drop-Off is reachable.", Duplicants)]
        [JsonProperty]
        public bool WrangleAndCarry { get; set; } = true;

        // [FilterableCompost]
        [Option("Filterable auto-compost", "Choose kinds of items to be marked for compost whenever they lie on the floor.\n• An Auto-Compost button on compostable items, a checklist on the Compost (seeds, shells, foods...).\n• Untick Polluted Dirt or Rot Piles to keep them out of every Compost.", Buildings)]
        [JsonProperty]
        public bool FilterableCompost { get; set; } = true;

        // [CritterInventory]
        [Option("Critter inventory", "Adds the asteroid's tame and wild critters, by kind, to the All Resources window.\n• Pin a kind to the resources panel; click it there to select its critters one after another.", Interface)]
        [JsonProperty]
        public bool CritterInventory { get; set; } = true;

        // [PipedSuperComputer]
        [Option("Piped Super Computer", "Adds a Water pipe input to the Super Computer (bottom left).\n• With a pipe ending at the input, Duplicants stop carrying water to it.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool PipedSuperComputer { get; set; } = true;

        // [PipedSodaFountain]
        [Option("Piped Soda Fountain", "Adds a Carbon Dioxide pipe input to the Soda Fountain (top left, beside the water input).\n• With a pipe ending at the input, Duplicants stop carrying Carbon Dioxide to it.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool PipedSodaFountain { get; set; } = true;

        // [AutoSuitDelivery]
        [Option("Automatic suit delivery", "An empty suit dock asks for a suit by itself after a while.\n• A new dock asks at once; the wait is set below.\n• Leave Empty, Cancel Request or Undock Suit keeps a dock empty until Deliver Suit is pressed.\n• Each checkpoint has a Stop Auto-Delivery button for the docks beside it.", Buildings)]
        [JsonProperty]
        public bool AutoSuitDelivery { get; set; } = true;

        [Option("Empty dock wait (cycles)", "How long a suit dock stays empty before it asks for a suit, giving the Duplicant who took it time to bring it back.", Buildings)]
        [Limit(0, 10)]
        [JsonProperty]
        public float AutoSuitDeliveryDelay { get; set; } = 1f;

        // [SpacePoiInfo]
        [Option("More space POI information", "Shows more about space points of interest.\n• Maximum mass, refill rate, time until full, the mass of each element, and how long an artifact takes to recharge.", Interface)]
        [JsonProperty]
        public bool SpacePoiInfo { get; set; } = true;

        // [FallingSand]
        [Option("Dig falling sand again", "Sand, regolith or snow that falls when a Duplicant digs beneath it is marked for digging where it lands.\n• At the priority of the dig that made it fall: digging the bottom of a sand column clears the whole column.", Duplicants)]
        [JsonProperty]
        public bool FallingSand { get; set; } = true;

        // [DupeGeneration]
        [Option("Duplicant editing", "Customize Duplicants on their cards, and change what the Printing Pod offers.\n• <b>Customize:</b> name, interests, attributes, traits, reactions and outfit, within the points the roll is worth; every change is a trade.\n• <b>This setting:</b> which Duplicant cards get the Customize button.\n• <b>Printing Pod:</b> rerolls, chosen care packages and more choices, set below.", Duplicants)]
        [JsonProperty]
        [GameValue(GravitasToolkit.Features.DupeGeneration.DupeEditingMode.Never)]
        public GravitasToolkit.Features.DupeGeneration.DupeEditingMode DupeGeneration { get; set; } = GravitasToolkit.Features.DupeGeneration.DupeEditingMode.ColonyStart;

        [Option("Duplicant editing: change points", "Lets Customize change a Duplicant's points, up to 40; an attribute can then reach 20 instead of 12.", Duplicants)]
        [OptionSection("Customize")]
        [JsonProperty]
        public bool DupeGenerationPoints { get; set; } = false;

        [Option("Starting Duplicant points", "Points every starting Duplicant is worth, rerolls included (random traits, the rest on interests); 0 keeps the game's rolls. Needs Duplicant editing at colony start.", Duplicants)]
        [OptionSection("Colony start")]
        [Limit(0, 40)]
        [JsonProperty]
        public int DupeGenerationStartPoints { get; set; } = 8;

        [Option("Starting Duplicants: most traits (traits)", "The most random traits a starting Duplicant can have, from 2 up; each one past 4 costs extra points. Needs Starting Duplicant points above 0.", Duplicants)]
        [Limit(2, 8)]
        [JsonProperty]
        public int DupeGenerationStartTraits { get; set; } = 5;

        [Option("Printing Pod: choose care packages", "Care package cards get a chooser listing every package the Printing Pod could offer right now.", Duplicants)]
        [OptionSection("Printing Pod")]
        [JsonProperty]
        public bool DupeGenerationCarePackages { get; set; } = false;

        [Option("Printing Pod: reroll", "Printing Pod cards get the colony start screen's reroll button and interest filter, and care packages get a reroll button.", Duplicants)]
        [JsonProperty]
        public bool DupeGenerationPodReroll { get; set; } = false;

        [Option("Printing Pod: Duplicant choices", "How many Duplicants the Printing Pod offers each time; 0 keeps the game's rule (4 choices in all, care packages included).", Duplicants)]
        [Limit(0, 6)]
        [JsonProperty]
        public int DupeGenerationPodDuplicants { get; set; } = 0;

        [Option("Printing Pod: care package choices", "How many care packages the Printing Pod offers each time; 0 keeps the game's rule (1 or 2). At most 6 choices in all, Duplicants first.", Duplicants)]
        [Limit(0, 4)]
        [JsonProperty]
        public int DupeGenerationPodCarePackages { get; set; } = 0;

        // [TubeCrossings]
        [Option("Transit tubes cross ladders", "Transit Tubes can cross ladders and Fire Poles in the same cell.\n• Build either through the other, in any order; riders and climbers pass each other by.", Buildings)]
        [JsonProperty]
        public bool TubeCrossings { get; set; } = true;

        // [WasteNot]
        [Option("Eat older food first", "Duplicants take the food closest to rotting first, among foods of the same quality in the same place, so less food rots.", Duplicants)]
        [JsonProperty]
        public bool WasteNotEatOldest { get; set; } = true;

        [Option("Minimum freshness for food storage", "Adds a Minimum Freshness slider to Refrigerators, Ration Boxes and Mini Fridges: food below it is not brought there.", Buildings)]
        [JsonProperty]
        public bool WasteNotFreshness { get; set; } = true;

        [Option("Food freshness: minimum freshness of new food storage (%)", "Where the slider starts on a newly built food storage; at 0, all food is accepted.", Buildings, Format = "F0")]
        [Limit(0, 90, 5)]
        [OptionUnder(nameof(WasteNotFreshness))]
        [JsonProperty]
        [GameValue(0f)]
        public float WasteNotFreshnessStart { get; set; } = 0f;

        // [ClusterSetup]
        [Option("New colony", "New Game opens one window to set up the whole colony: cluster, seed, starmap, asteroids, story traits and settings.\n• Untouched, it generates exactly what the game would.\n• Story traits for any cluster: Demolior, Geothermal Heat Pump and Finding Minnow, each with its pack.\n• Biome remixes of base-game biomes: Tundra, Forest, Jungle, Marsh, Ocean, Oily; with Spaced Out also Radioactive, Moo, Swampy, Wasteland.", "World generation")]
        [JsonProperty]
        [RestartRequired]
        public bool ClusterSetup { get; set; } = true;

        [Option("New colony: most asteroids", "The highest asteroid count the New colony window offers. Far above 30 the game may run out of memory or slow to a crawl; it cannot place more than 239.", "World generation")]
        [Limit(10, 239)]
        [JsonProperty]
        [FeatureOption("ClusterSetup")]
        public int ClusterSetupMostAsteroids { get; set; } = 30;

        // [ExpandedStarmap]
        [Option("Expanded starmap", "Adds a sun to the starmap, with eclipses, Gravitas derelicts, anomalies, comets, wormholes and recovered schematics.\n• New colony picks a sun at random; you can change it or choose none.\n• Each part has its own switch below.", "World generation")]
        [JsonProperty]
        [RestartRequired]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public bool ExpandedStarmap { get; set; }

        // [SpaceSun]
        [Option("The sun", "Puts a star at the centre of the starmap, chosen in New colony.\n• Red, yellow or blue-white, picked at random for each new colony.\n• Asteroids are placed by climate, the hottest nearest; their light and radiation follow their distance.\n• Rockets fly around the sun; each planetoid's starmap label shows its light and radiation.", "World generation")]
        [OptionSection("Sun")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceSun { get; set; } = true;

        // [SkyEvents]
        [Option("Eclipses and solar flares", "Adds eclipses and solar flares to colonies with a sun.\n• <b>Eclipse:</b> no sunlight while it lasts; each planetoid's schedule is in its starmap panel.\n• <b>Solar flare:</b> more light and radiation for a quarter cycle, on asteroids set to have them in New colony.\n• They start after the first rocket launch by default.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SkyEvents { get; set; } = true;

        [Option("Eclipses", "Planetoids of a colony with a sun have eclipses.\n• The schedule carries on unseen while they are off, and each planetoid keeps its own.", "World generation")]
        [OptionUnder(nameof(SkyEvents))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        [GameValue(false)]
        public bool SkyEventsEclipses { get; set; } = true;

        [Option("Solar flares", "Asteroids set to have them in New colony get solar flares.\n• The schedule carries on unseen while they are off, and each asteroid keeps its own.", "World generation")]
        [OptionUnder(nameof(SkyEvents))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        [GameValue(false)]
        public bool SkyEventsFlares { get; set; } = true;

        [Option("Eclipse and flare notices", "A notice when an eclipse or a solar flare begins on a planetoid with Duplicants.", "World generation")]
        [OptionUnder(nameof(SkyEvents))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SkyEventsNotices { get; set; } = true;

        // [RocketSolarDistance]
        [Option("Rocket solar panels by distance", "In flight, rocket solar panels make more power near the sun and less far from it.\n• Up to 75 W beside the sun, falling with its light to the least set below, instead of 60 W everywhere.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool RocketSolarDistance { get; set; } = true;

        [Option("Least rocket solar power far from the sun (%)", "The least a rocket solar panel makes in flight, as a share of its 60 W, however far the sun is.", "World generation")]
        [OptionUnder(nameof(RocketSolarDistance))]
        [Limit(25, 100, 5)]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        [GameValue(100)]
        public int RocketSolarDistanceLeast { get; set; } = 25;

        // [SpaceDiscoveries]
        [Option("Space discoveries", "Derelict Gravitas wrecks hide on the starmap for crewed rockets to explore.\n• Found by any rocket that goes there, or a telescope that reaches them.\n• A crewed rocket stopped there gets a task: bring a material, stay a while, or have someone with a skill aboard.\n• Rewards: materials for cargo bays, plus a flight log, a space trait, a colony bonus or a Vacillator Recharge.", "World generation")]
        [OptionSection("Places to find")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveries { get; set; } = true;

        [Option("Number of discoveries", "How many discoveries a colony gets: Few 4, Normal 7, Many 10 (on a starmap of radius 12, scaled to its size).", "World generation")]
        [OptionUnder(nameof(SpaceDiscoveries))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public DiscoveryAmount SpaceDiscoveriesAmount { get; set; } = DiscoveryAmount.Normal;

        [Option("Cryo pods", "Adds a drifting cryo pod (two with Many) whose sleeper joins the colony.\n• Woken by a Duplicant who knows basic medicine: better attributes, 3 skill points and a space trait.", "World generation")]
        [OptionUnder(nameof(SpaceDiscoveries))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveriesCryoPod { get; set; } = true;

        [Option("Space anomalies", "Adds 2 to 4 space anomalies to study.\n• A rocket with a research module parks there 3 to 8 cycles in all, then a crewed stop records the findings.\n• Rewards: a Gravitas schematic, a lost Gravitas record or a colony bonus.", "World generation")]
        [OptionUnder(nameof(SpaceDiscoveries))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveriesAnomalies { get; set; } = true;

        [Option("Gravitas vault", "Adds a hidden Gravitas vault, revealed by three code fragments.\n• A fragment comes from the first crewed stop at each Gravitas space station.\n• Opening it needs 10 Data Banks in the rocket and a Duplicant aboard who knows Astronomy.\n• It holds a lost record, a colony bonus, Niobium and Fullerene.", "World generation")]
        [OptionUnder(nameof(SpaceDiscoveries))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceDiscoveriesVault { get; set; } = true;

        // [SpaceSchematics]
        [Option("Recovered schematics", "Space anomalies and derelicts hold Gravitas schematics for buildings found nowhere else.\n• Six per colony, drawn from ten: Sealed Gravitas Container, Gravitas Fridge, UV Lab Light, Gravitas Chandelier, Star Globe, Xenology Bench, Shielded Sleep Pod, Gravitas Drillcone, Radiation Collector Module, Large Gravitas Habitat.\n• Claiming one unlocks its building at once; none is in the research tree.\n• Needs Space discoveries.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceSchematics { get; set; } = true;

        // [SpaceTraits]
        [Option("Space traits and colony bonuses", "Space discoveries can give Duplicant traits and colony bonuses found nowhere else.\n• <b>Traits:</b> Star Pilot (+5 Piloting), Steady Hands (drilling 20% faster from the rocket), Void Lungs (40% less oxygen in rockets), Lead-Lined (25% less radiation), Sun-Hardened (no sunburn), Navigator (telescopes 50% faster, rockets see one more ring).\n• <b>Colony bonuses:</b> Star charts (10% less rocket fuel per hex), Harvest techniques (drilling 10% faster), Survey data (telescopes reach one hex farther), Field resonance (points of interest refill 10% faster).", Duplicants)]
        [OptionSection("Sky")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceTraits { get; set; } = true;

        // [SpaceFields]
        [Option("Sky variety and new fields", "Adds a Sky variety row to New colony's Space sheet, for new kinds of fields.\n• <b>Varied:</b> now and then, fields the cluster never has.\n• <b>Wild:</b> small slow fields of lime, fossil, peat and abyssalite, gas clouds of gases no asteroid has, and new mixed fields.\n• Gas clouds refill three times as fast during a comet pass or an eclipse of the nearest planetoid.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceFields { get; set; } = true;

        // [SpaceComet]
        [Option("Comet pass", "A comet passes now and then: a field to drill for a few cycles before it leaves.\n• It stops on the outer starmap: ice, solid carbon dioxide and a little fullerene.\n• Announced 2 cycles ahead; starts with the eclipses and flares (after the first launch by default).", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceComet { get; set; } = true;

        [Option("Time between comets", "How long after one comet the next arrives.\n• A change counts from the comet after the one already on its way.", "World generation")]
        [OptionUnder(nameof(SpaceComet))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public CometInterval SpaceCometInterval { get; set; } = CometInterval.Normal;

        [Option("Comet stays", "How long a comet stays before it leaves; it never leaves while a rocket is on its hex.\n• A change counts from the next comet to arrive.", "World generation")]
        [OptionUnder(nameof(SpaceComet))]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public CometStay SpaceCometStay { get; set; } = CometStay.Normal;

        // [SpaceForecasts]
        [Option("Telescope forecasts", "With a telescope built, comets are announced earlier and eclipses and flares are forecast.\n• Comets 10 cycles ahead instead of 2.\n• Each planetoid's starmap panel shows its next three eclipses and its next solar flare.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceForecasts { get; set; } = true;

        // [Wormholes]
        [Option("Wormholes", "Adds wormholes to the starmap: a rocket that flies in comes out at its white hole, without fuel.\n• None, 1 or 2, set in New colony's Space sheet.\n• One way only, to a white hole farther out; where it leads is unknown until a rocket goes through, so carry fuel for the way home.", "World generation")]
        [OptionSection("Late game")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool Wormholes { get; set; } = true;

        // [ProbeTheTear]
        [Option("Probe the Tear", "Once the Temporal Tear is open, send a rocket into it for 5 cycles, once per colony, for a reward.\n• Reward: 200 kg of Fullerene and 50 Data Banks in the hex, a space trait for each Duplicant aboard (up to 3) and a rare artifact; a colony bonus without crew.\n• The crew keeps eating and breathing: pack food and oxygen.\n• It can be recalled at any time, without reward.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool ProbeTheTear { get; set; } = true;

        // [SpaceArk]
        [Option("Colony ark", "A rare Gravitas seed and egg vault far out on the starmap, with species your asteroids do not have.\n• A crewed rocket with a solid cargo bay parked there 1 cycle gets 3 seeds each of up to 4 plants and 2 eggs each of up to 2 critters.\n• Eggs keep only about 10 cycles in a cargo bay.\n• Needs Space discoveries.", "World generation")]
        [JsonProperty]
        [FeatureOption("ExpandedStarmap")]
        public bool SpaceArk { get; set; } = true;

        /// <summary>The starmap's discovery log is folded to its title bar (the player's choice, kept between colonies).</summary>
        [JsonProperty]
        public bool SpaceDiscoveriesLogFolded { get; set; }

        // [MaterialFinder]
        [Option("Material finder", "Adds a material picker to the Materials overlay that lights up where the picked material is.\n• Buildings, tiles, pipes and wires made of it glow gold; everything else is dimmed.\n• A material nothing is built with, such as Algae, glows where it lies: in the ground and loose.\n• Next moves the camera to each place in turn.", Interface)]
        [JsonProperty]
        public bool MaterialFinder { get; set; } = true;

        [Option("Material finder: natural deposits", "For a material used in buildings, also shows its natural tiles, in the material's own colour.", Interface)]
        [JsonProperty]
        public bool MaterialFinderNatural { get; set; } = false;

        [Option("Material finder: loose items", "For a material used in buildings, also shows its loose items on the ground, in the material's own colour.", Interface)]
        [JsonProperty]
        public bool MaterialFinderLoose { get; set; } = false;

        [Option("Material finder: steady highlight", "The highlight stays at its brightest instead of pulsing.", Interface)]
        [JsonProperty]
        public bool MaterialFinderSteady { get; set; } = false;

        // [BottlerAutoDrop]
        [Option("Auto-drop from Canister and Bottle Fillers", "Adds an Enable Auto-Drop button to the Canister Filler and the Bottle Filler.\n• Each full canister or bottle is dropped on the floor and the next one started, without waiting for a Duplicant.", Buildings)]
        [JsonProperty]
        public bool BottlerAutoDrop { get; set; } = true;

        // [DispenserDropGuard]
        [Option("Automatic Dispenser: Protect Drops", "Adds a Protect Drops button to the Automatic Dispenser, so what it drops is not carried straight back in.\n• Only storage with a higher priority than the dispenser collects the drops; building, cooking and other uses still take them.", Buildings)]
        [JsonProperty]
        public bool DispenserDropGuard { get; set; } = true;

        // [BottleTransport]
        [Option("Auto-Sweepers carry bottles and canisters", "Auto-Sweepers also pick up loose bottles of liquid and canisters of gas and deliver them like any material.\n• To Conveyor Loaders, Canister and Bottle Emptiers, and buildings in reach that take that liquid or gas.\n• Conveyor Loaders can filter liquids and gases; rails carry them in packets of up to 20 kg, and a Conveyor Chute drops them as bottles.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BottleTransport { get; set; } = false;

        // [EfficientSupply]
        [Option("Fuller supply trips", "A Duplicant on a supply errand also picks up more of the same material lying near the first stack, so fewer trips carry crumbs.\n• Nearest first, until the request is covered or the Duplicant carries all it can.\n• Emergency (!) errands go straight.", Duplicants)]
        [JsonProperty]
        public bool EfficientSupply { get; set; } = true;

        [Option("Fuller supply trips: search distance", "How far from the first stack, in tiles, a Duplicant looks for more of the same material (the base game: about 3).", Duplicants)]
        [Limit(3, 40)]
        [JsonProperty]
        [GameValue(3)]
        public int EfficientSupplyDetour { get; set; } = 12;

        [Option("Storage bins: minimum top-up (kg)", "A Storage Bin or Conveyor Loader asks for more only once it is this much short (or half its capacity, if less), instead of 0.5 kg; 0 keeps the game's behaviour.", Duplicants)]
        [Limit(0, 1000)]
        [JsonProperty]
        [GameValue(0f)]
        public float EfficientSupplyBinTopUp { get; set; } = 100f;

        // [MoreRooms]
        [Option("More room types", "Adds ten new room types, each with its own bonus, and optional bonuses for the Hospital, Kitchen and Greenhouse.\n• Each room type and bonus has its own switch below.\n• A room the game already recognises keeps its type, except a Washroom that qualifies as a Private Washroom.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRooms { get; set; } = true;

        [Option("Room: Workshop", "Duplicants at a Workshop's fabrication stations work faster.\n• Industrial room: 2+ fabrication stations operated by Duplicants (refineries, Rock Crusher, Crafting Station...; not cooking or medicine), 32–120 tiles.", "Rooms")]
        [OptionSection("New rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsWorkshop { get; set; } = true;

        [Option("Room: Gallery", "Duplicants passing through a Gallery get Morale for 0.4 cycles, as from a Park.\n• 2+ finished sculptures or paintings, no industrial machinery, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsGallery { get; set; } = true;

        [Option("Room: Private Washroom", "Using a Private Washroom's toilet gives its own Morale bonus in place of the Washroom's +2.\n• Washroom upgrade: exactly one toilet (Lavatory or Gunk Extractor), a plumbed wash station, a decor item, backwall throughout, no industrial machinery, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsPrivateWashroom { get; set; } = true;

        [Option("Room: Museum", "Duplicants passing through a Museum get Morale for 0.4 cycles, more than from a Gallery.\n• Gallery upgrade: 4+ finished artworks, two of them masterpieces, no industrial machinery, 32–120 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsMuseum { get; set; } = true;

        [Option("Room: Pantry", "Food in a Pantry's Refrigerators and Ration Boxes spoils more slowly.\n• 2+ Refrigerators or Ration Boxes, no cooking stations, no industrial machinery, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsPantry { get; set; } = true;

        [Option("Room: Substation", "Batteries in a Substation lose less charge over time.\n• 2+ batteries, no generators (Power Bank dischargers and transformers allowed), 12–96 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsSubstation { get; set; } = true;

        [Option("Room: Locker Room", "A suit taken off in a Locker Room loses less durability.\n• 2+ suit docks and a Checkpoint, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsLockerRoom { get; set; } = true;

        [Option("Room: Mud Room", "Washing and Ore Scrubbers in a Mud Room are faster.\n• 2+ Wash Basins, Sinks, Hand Sanitizers or Decontamination Showers, no toilets, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsMudRoom { get; set; } = true;

        [Option("Room: Bathhouse", "Showering in a Bathhouse gives Morale for 0.9 cycles, on top of the Shower's +3.\n• Mud Room upgrade: 2+ Showers, a decor item, backwall throughout, no toilets, no industrial machinery, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        public bool MoreRoomsBathhouse { get; set; } = true;

        [Option("Room: Service Bay", "A Bionic Duplicant lubricated in a Service Bay gets Morale for 8 cycles.\n• A Lubrication Station, a decor item, no industrial machinery, 12–64 tiles.", "Rooms")]
        [JsonProperty]
        [RestartRequired]
        [OptionDlc(FeatureDlc.BionicBooster)]
        public bool MoreRoomsServiceBay { get; set; } = true;

        [Option("Better Hospital", "In a Hospital, Triage Cot patients heal faster, and doctors at a Sick Bay or Disease Clinic work faster.", "Rooms")]
        [OptionSection("Better base-game rooms")]
        [JsonProperty]
        public bool MoreRoomsHospitalBonus { get; set; } = false;

        [Option("Better Kitchen", "Cooking stations in a Kitchen work faster.", "Rooms")]
        [JsonProperty]
        public bool MoreRoomsKitchenBonus { get; set; } = false;

        [Option("Better Greenhouse", "Farm Station fertilizer given to a plant in a Greenhouse lasts longer.", "Rooms")]
        [JsonProperty]
        public bool MoreRoomsGreenhouseBonus { get; set; } = false;

        [Option("More room types: room morale (%)", "How much Morale the new rooms give, in whole points.\n• At 100%: Gallery 3, Private Washroom 3, Museum 5, Bathhouse 2, Service Bay 2.", "Rooms")]
        [OptionSection("Strength of the bonuses")]
        [Limit(50, 200, 50)]
        [JsonProperty]
        public float MoreRoomsMorale { get; set; } = 100f;

        [Option("More room types: room work bonuses (%)", "How strong the rooms' other bonuses are.\n• At 100%: Workshop and Kitchen 10%, Pantry 15%, Locker Room 20%, washing, Hospital and Greenhouse 25%, Substation 50% (never above 75%).", "Rooms")]
        [Limit(50, 200, 50)]
        [JsonProperty]
        public float MoreRoomsWorkBonus { get; set; } = 100f;

        // [BatchStyles]
        [Option("Apply blueprints in bulk", "Adds Apply to All and Apply to Room buttons under Copy Blueprint in a building's Blueprint tab.\n• They give its blueprint to every building of that type on the asteroid or in the room, construction sites included.", Buildings)]
        [JsonProperty]
        public bool BatchStyles { get; set; } = true;

        // [RandomLooks]
        [Option("Randomise Looks tool", "Adds a tool: drag over an area and every building in it gets a random look you can use.\n• Undo the last drag from the tool's panel.", Buildings)]
        [JsonProperty]
        public bool RandomLooks { get; set; } = false;

        [Option("Randomise Looks tool: include the default look", "The default look can be picked like any other.", Buildings)]
        [JsonProperty]
        public bool RandomLooksDefaultLook { get; set; } = true;

        [Option("Randomise Looks tool: connected pieces share one look", "Connected drywall, mouldings, farm tiles and wires get one look per group, even past the dragged area.", Buildings)]
        [JsonProperty]
        public bool RandomLooksConnected { get; set; } = true;

        // [RoverRecharge]
        [Option("Rovers take Power Banks", "A Rover whose battery runs low asks for a Power Bank, and a Duplicant or Flydo brings one.\n• One Power Bank is about 6.7 cycles of work (a full battery: 10).\n• A Rover that has shut down starts again when a Power Bank arrives.\n• An emptied Eco Power Bank is left for recharging; Atomic Power Banks are never taken.", "Robots")]
        [JsonProperty]
        [RestartRequired]
        public bool RoverRecharge { get; set; } = false;

        [Option("Rovers: ask for a Power Bank at (%)", "The battery level at which a Rover asks. A Power Bank fills two thirds of the battery: above 33% part of its charge is lost.", "Robots")]
        [Limit(5, 50, 5)]
        [JsonProperty]
        public float RoverRechargeLevel { get; set; } = 20f;

        // [RemoteWork]
        [Option("Remote work rework", "Makes the Remote Worker Dock and Remote Controller worth building: longer reach, ladders, light oil use, off-world control, farming and switches.\n• Each change has its own setting below.\n• A dock lists what its Remote Worker can reach; a controller shows which dock it drives and what that costs.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool RemoteWork { get; set; } = false;

        [Option("Remote work: left and right (tiles)", "How far left and right of its dock the Remote Worker goes (the game: 12).", Buildings)]
        [Limit(12, 30)]
        [OptionSection("Reach")]
        [JsonProperty]
        [GameValue(12)]
        public int RemoteWorkRange { get; set; } = 20;

        [Option("Remote work: climb ladders", "The Remote Worker walks and climbs ladders within a box around its dock, instead of keeping to the dock's floor.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkBoxReach { get; set; } = true;

        [Option("Remote work: up and down (tiles)", "With climbing on, how far above and below its dock the Remote Worker may work (16: four floors of 4-tile rooms each way).", Buildings)]
        [Limit(1, 16)]
        [OptionUnder(nameof(RemoteWorkBoxReach))]
        [JsonProperty]
        public int RemoteWorkHeight { get; set; } = 16;

        [Option("Remote work: pipes optional, light oil use", "The dock works without oil and gunk pipes, and the robot uses less oil.\n• Without an oil pipe, Duplicants bring Crude Oil or Phyto Oil in bottles.\n• Gunk that no pipe takes is left at the dock as a bottle every 20 kg.\n• Out of oil, the robot works slower.", Buildings)]
        [OptionSection("Upkeep")]
        [JsonProperty]
        public bool RemoteWorkLightUpkeep { get; set; } = true;

        [Option("Remote work: oil per cycle of work (kg)", "Oil the Remote Worker uses per cycle of work, turned into as much gunk (the game: 20). At 4 kg, the 70 kg a dock and its robot hold last 17 cycles of work.", Buildings)]
        [Limit(0, 20)]
        [OptionUnder(nameof(RemoteWorkLightUpkeep))]
        [JsonProperty]
        [GameValue(20f)]
        public float RemoteWorkOilPerCycle { get; set; } = 4f;

        [Option("Remote work: speed without oil (%)", "How fast a Remote Worker out of oil works, compared with a lubricated one.", Buildings)]
        [Limit(10, 100)]
        [OptionUnder(nameof(RemoteWorkLightUpkeep))]
        [JsonProperty]
        [GameValue(100)]
        public int RemoteWorkDrySpeed { get; set; } = 50;

        [Option("Remote work: power only while working", "The dock and the controller draw their 120 W, and give off their heat, only while a job runs.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkRealPower { get; set; } = true;

        [Option("Remote work: drive docks on other asteroids", "A Remote Controller can drive a dock on another asteroid or in a rocket, for databanks.\n• Per cycle of work: the base below plus an amount per starmap hex, taken from the controller.\n• No databank, no work. Control on the same asteroid stays free.", Buildings)]
        [OptionSection("Off-world control")]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public bool RemoteWorkOffWorld { get; set; } = true;

        [Option("Remote work: databanks per cycle", "Base cost of off-world control, in databanks per cycle of work. One Data Miner makes about 3 per cycle at room temperature.", Buildings)]
        [Limit(0, 20)]
        [OptionUnder(nameof(RemoteWorkOffWorld))]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public float RemoteWorkDatabankBase { get; set; } = 1f;

        [Option("Remote work: databanks per hex", "Databanks added per starmap hex between controller and dock. With the defaults: 2 per cycle at 2 hexes, 3.5 at 5, 6 at 10.", Buildings)]
        [Limit(0, 10)]
        [OptionUnder(nameof(RemoteWorkOffWorld))]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public float RemoteWorkDatabankPerHex { get; set; } = 0.5f;

        [Option("Remote work: highest cost, 0 for none", "Highest off-world cost in databanks per cycle of work, however far the dock; 0 means no cap.", Buildings)]
        [Limit(0, 100)]
        [OptionUnder(nameof(RemoteWorkOffWorld))]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public int RemoteWorkDatabankCap { get; set; } = 0;

        [Option("Remote work: farming", "The Remote Worker harvests plants in its reach that are marked for harvest, and uproots plants marked for uprooting; the crop falls where the plant stands.", Buildings)]
        [OptionSection("Jobs")]
        [JsonProperty]
        public bool RemoteWorkFarming { get; set; } = true;

        [Option("Remote work: switches", "The Remote Worker flips switches and enables or disables buildings in its reach.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkSwitches { get; set; } = true;

        [Option("Remote work: follow the work", "An idle Remote Controller switches to another dock on its asteroid that has work, then returns home, so one controller serves several docks.", Buildings)]
        [OptionSection("Controllers")]
        [JsonProperty]
        public bool RemoteWorkFollowWork { get; set; } = true;

        [Option("Remote work: link automatically", "A Remote Controller without a dock links itself to the nearest dock on its asteroid, preferring one no other controller uses.", Buildings)]
        [JsonProperty]
        public bool RemoteWorkAutoLink { get; set; } = true;

        [Option("Remote work: operator experience (%)", "Share of the on-site experience the Duplicant at a Remote Controller gets from the robot's work (the game: 0).", Buildings)]
        [Limit(0, 100)]
        [JsonProperty]
        [GameValue(0)]
        public int RemoteWorkExperience { get; set; } = 50;

        // [RobotBoosters]
        [Option("Boosters for robots", "Rovers, Biobots and Flydos take one Bionic booster each, chosen in their Config tab.\n• Rovers and Biobots: Digging, Extreme Digging, Construction, Advanced Construction, Strength and Suit Training boosters.\n• Flydos: the Strength booster.\n• A Duplicant brings it from storage; unchecking it drops it beside the robot.", "Robots")]
        [JsonProperty]
        [RestartRequired]
        public bool RobotBoosters { get; set; } = false;

        [Option("Boosters for robots: battery drain (%)", "How much faster a robot's battery runs down while it has a booster. At 25, a Rover or Biobot lasts 8 cycles instead of 10.", "Robots")]
        [Limit(0, 100)]
        [JsonProperty]
        public int RobotBoostersBatteryDrain { get; set; } = 0;

        // [NoDrop]
        [Option("Keep loads through short stops", "A Duplicant who stops briefly during a delivery (to catch their breath, cough, emote...) keeps the load and then finishes the delivery.", Duplicants)]
        [JsonProperty]
        public bool NoDrop { get; set; } = true;

        // [IncubatorSignal]
        [Option("Incubator: lullaby signal", "Adds an automation output to the Incubator: green while its egg is due a lullaby or it waits for an egg, red otherwise.\n• Wire it to the Incubator's own input, or a Power Shutoff, to power it only then.\n• The egg incubates and keeps its lullaby without power.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool IncubatorSignal { get; set; } = true;

        // [PrintRefund]
        [Option("Printing Pod: refund on Reject All", "Rejecting all Printables at the Printing Pod gives back part of the wait, so the next ones come sooner.", Duplicants)]
        [JsonProperty]
        public bool PrintRefund { get; set; } = false;

        // A modest refund: rejecting is no longer a pure loss but still costs more than half a wait. The cap of 50 keeps
        // a reject from ever being worth more than half an interval, so printing stays the better choice whenever an
        // offer is usable.
        [Option("Printing Pod: refund (%)", "Share of the wait given back on Reject All. At 30, the usual 3-cycle wait becomes 2.1 cycles.", Duplicants)]
        [Limit(0, 50)]
        [JsonProperty]
        [GameValue(0)]
        public int PrintRefundPercent { get; set; } = 30;

        // [AthleticGenerator]
        [Option("Athletic Manual Generator", "Duplicants with high Athletics make more power on a Manual Generator.\n• Each Athletics point adds power, up to a cap.", Buildings)]
        [JsonProperty]
        public bool AthleticGenerator { get; set; } = true;

        [Option("Athletic Manual Generator: power per Athletics point (%)", "How much each point of the runner's Athletics adds to a Manual Generator's 400 W, up to the cap.", Buildings)]
        [Limit(0.5, 5, 0.25)]
        [JsonProperty]
        [GameValue(0f)]
        public float AthleticGeneratorPerPoint { get; set; } = 1.25f;

        [Option("Athletic Manual Generator: cap (%)", "The most Athletics can add to a Manual Generator's 400 W; 0 turns the bonus off.", Buildings)]
        [Limit(0, 50)]
        [JsonProperty]
        public int AthleticGeneratorCap { get; set; } = 25;

        // [ResearchQueue]
        [Option("Research queue", "In the Research screen, click technologies to queue them, with their missing prerequisites, in any branch of the tree.\n• Research moves on to the next queued technology by itself.\n• Click a queued technology to cancel it and the queued research that needs it.\n• Numbers on the technologies and a Queue box in the side panel show the order.", Interface)]
        [JsonProperty]
        public bool ResearchQueue { get; set; } = true;

        // [StorageCapacity]
        // Up to 10: a 200 t Storage Bin or a 10 t Gas Reservoir is generous already. Material cost is not scaled: this
        // is a convenience choice, not a new tier.
        [Option("Storage capacity", "Multiplies how much storage buildings hold, with one multiplier per kind of storage.\n• Applies at once to new and existing buildings; sliders, meters and signals follow.\n• Lowering a multiplier never removes anything.", Buildings)]
        [JsonProperty]
        public bool StorageCapacity { get; set; } = true;

        [Option("Storage capacity: solid storage", "Multiplier for the Storage Bin, Smart Storage Bin, Automatic Dispenser (20,000 kg each) and Storage Tile (1,000 kg).", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        [GameValue(1f)]
        public float StorageCapacitySolid { get; set; } = 1f;

        [Option("Storage capacity: food storage", "Multiplier for the Ration Box (150 kg), Refrigerator (100 kg) and Mini Fridge (50 kg).", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        [GameValue(1f)]
        public float StorageCapacityFood { get; set; } = 1f;

        [Option("Storage capacity: Liquid Reservoir", "Multiplier for the Liquid Reservoir (5,000 kg); its pipe intake follows.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        [GameValue(1f)]
        public float StorageCapacityLiquid { get; set; } = 1f;

        [Option("Storage capacity: Gas Reservoir", "Multiplier for the Gas Reservoir (1,000 kg); its pipe intake follows.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        [GameValue(1f)]
        public float StorageCapacityGas { get; set; } = 1f;

        [Option("Storage capacity: Conveyor Loader", "Multiplier for the Conveyor Loader (1,000 kg); the rail carries no more at a time.", Buildings, Format = "F1")]
        [Limit(1, 10, 0.5)]
        [JsonProperty]
        [GameValue(1f)]
        public float StorageCapacityConveyorLoader { get; set; } = 1f;

        // [FoodStorageDefaults]
        [Option("Sorted food storage filters", "A new Ration Box takes only food that never spoils, a new Refrigerator only food that does.\n• Medicine goes to the Ration Box; Mini Fridges are set like Refrigerators.\n• Food discovered later goes to the same side, unless you changed that storage's filter.", Buildings)]
        [JsonProperty]
        public bool FoodStorageDefaults { get; set; } = true;

        // [RenameAsteroids]
        [Option("Rename asteroids", "Select an asteroid on the starmap and click the pencil beside its name to rename it.\n• Clear the name to get the game's name back.", Interface)]
        [JsonProperty]
        public bool RenameAsteroids { get; set; } = true;

        // [BuildableVacillator]
        [Option("Buildable Neural Vacillator", "Build the Neural Vacillator yourself, from the Stations menu.\n• Research: Micro-Targeted Medicine. Costs Steel, Plastic, Diamond.\n• Each use needs a Vacillator Recharge.\n• Gives a trait the Duplicant doesn't have yet: Regenerative, Deep Diver's Lungs, Sunny Disposition or Beefsteak.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildableVacillator { get; set; } = true;

        // [GymSchedule]
        [Option("Exercise shifts", "Adds a Gym room and an Exercise shift to the Schedule.\n• <b>Gym:</b> 2+ Manual Generators, no other generator, a decor item, 12–64 tiles. Extra Athletics experience.\n• <b>Exercise shift:</b> Duplicants run the Gym's generators until it ends, even with full batteries.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool GymSchedule { get; set; } = true;

        [Option("Exercise shifts: extra Athletics experience in a Gym (%)", "Added to the experience a Duplicant gets from running a Manual Generator in a Gym.", Duplicants)]
        [Limit(0, 200, 25)]
        [JsonProperty]
        [GameValue(0f)]
        public float GymScheduleAthletics { get; set; } = 25f;

        // [AchievementTracker]
        [Option("Achievement tracker", "Adds a button under the colony name that shows this colony's achievements and how far along each one is.\n• Also shows which can no longer be earned in this colony.\n• Pin the ones you are going for to keep their progress on screen.", Interface)]
        [JsonProperty]
        public bool AchievementTracker { get; set; } = true;

        [Option("Achievement tracker: announce achievements", "A small panel drops from the top of the screen when an achievement is earned or lost.", Interface)]
        [JsonProperty]
        public bool AchievementTrackerToast { get; set; } = false;

        [Option("Achievement tracker: announce", "Which achievements are announced.", Interface)]
        [OptionUnder(nameof(AchievementTrackerToast))]
        [JsonProperty]
        public AchievementNews AchievementTrackerToastKinds { get; set; } = AchievementNews.EarnedAndLost;

        // [PipPlantNotice]
        [Option("Pip planting notice", "A notice appears when a Pip plants a seed, naming the new plant.\n• Click it to go to the plant; several plantings share one notice.", Interface)]
        [JsonProperty]
        public bool PipPlantNotice { get; set; } = true;

        [Option("Pip planting notice: sound", "Plays the game's soft notification sound with each Pip planting notice.", Interface)]
        [JsonProperty]
        public bool PipPlantNoticeSound { get; set; } = true;

        [Option("Pip planting notice: stays for (s)", "How long each notice stays, in seconds of unpaused play at any speed.", Interface)]
        [Limit(10, 600, 10)]
        [JsonProperty]
        public int PipPlantNoticeSeconds { get; set; } = 60;

        // [RocketNotices]
        [Option("Rocket notices", "A quiet notice when a rocket arrives at a space destination, and when it has nothing left to collect there.\n• Nothing left to collect: Drillcone out of diamond, POI depleted, cargo bays full or the hex empty.", Interface)]
        [JsonProperty]
        public bool RocketNotices { get; set; } = true;

        [Option("Rocket notices: notice when a rocket arrives", "A rocket that reaches a point of interest or an empty hex is announced.", Interface)]
        [JsonProperty]
        [GameValue(false)]
        public bool RocketNoticesArrival { get; set; } = true;

        [Option("Rocket notices: notice when nothing is left to collect", "A rocket that can collect nothing more where it waits is announced, with the reasons.", Interface)]
        [JsonProperty]
        [GameValue(false)]
        public bool RocketNoticesIdle { get; set; } = true;

        [Option("Rocket notices: sound", "Plays the game's soft notification sound with each rocket notice.", Interface)]
        [JsonProperty]
        public bool RocketNoticesSound { get; set; } = false;

        // [GeyserNotice]
        [Option("Geyser awake notice", "A notice appears when a revealed geyser, vent or volcano comes out of dormancy.\n• Once per dormancy, on every asteroid. Click it to go there.", Interface)]
        [JsonProperty]
        public bool GeyserNotice { get; set; } = false;

        // [SweepyDockPorts]
        [Option("Sweepy's Dock outputs", "Adds a conveyor output and a liquid output to Sweepy's Dock, so what Sweepy sweeps and mops leaves by rail and pipe.\n• On the top row: a conveyor output (right) for debris, a liquid output (left) for mopped liquid.\n• With a rail or pipe on it, Duplicants no longer empty that part, and Sweepy never waits at a full dock.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool SweepyDockPorts { get; set; } = true;

        // [HairstyleContent]
        [Option("Hairstyle and Duplicant mods without Dupery", "Hairstyle and Duplicant mods made for Dupery work without Dupery.\n• Their hairstyles are added, and their Duplicants can be printed and chosen for a new colony.", Duplicants)]
        [JsonProperty]
        public bool HairstyleContent { get; set; } = true;

        // [ExtraDuplicants]
        [Option("Extra Duplicants", "Adds 36 new Duplicants, each with their own hairstyle, name and personality.\n• The Printing Pod and new colonies can offer them.", Duplicants)]
        [JsonProperty]
        public bool ExtraDuplicants { get; set; } = true;

        // [StuckRecovery]
        [Option("Entombed Duplicants step back", "An entombed Duplicant is moved back to a spot it stood on moments ago instead of into a nearby pocket.\n• At most 4 tiles away, preferring spots still connected to the colony.\n• A Duplicant whose floor disappears steps back the way it came.", Duplicants)]
        [JsonProperty]
        public bool StuckRecovery { get; set; } = true;

        // [UnburyItems]
        [Option("Free items stuck in Neutronium", "Items stuck inside Neutronium, where they could never be dug out, are moved to the nearest cell that is not Neutronium.\n• Loose items only (debris, eggs, seeds, artifacts...), moved at most 4 tiles.", Buildings)]
        [JsonProperty]
        public bool UnburyItems { get; set; } = true;

        // [Blueprints]
        [Option("Blueprints", "Save areas of your colony as blueprint files, organise and share them, and place them as build orders.\n• Tiles, buildings, pipes, rails, wires and automation, with their materials, rotation, settings and skins.\n• Kept in Documents\\Klei\\OxygenNotIncluded\\BlueprintLibrary, in folders; share them as files or as text.", Buildings)]
        [JsonProperty]
        public bool Blueprints { get; set; } = true;

        [Option("Blueprints: put my name on blueprints", "New blueprints say who made them: the name below, or your platform (Steam) user name if it is empty.", Buildings)]
        [JsonProperty]
        public bool BlueprintsSignName { get; set; } = true;

        [Option("Blueprints: name on my blueprints", "The name shown as Created by on blueprints you save; empty uses your platform (Steam) user name.", Buildings)]
        [JsonProperty]
        public string BlueprintsCreatorName { get; set; } = string.Empty;

        /// <summary>The blueprint window's size, position and side bar, kept between sessions. Edited by using the window.</summary>
        [JsonProperty]
        public GravitasToolkit.Features.Blueprints.BlueprintsWindowState BlueprintsWindow { get; set; } = new GravitasToolkit.Features.Blueprints.BlueprintsWindowState();

        // [BionicStressReactions]
        [Option("Bionic stress and joy reactions", "New Bionic Duplicants get a random stress reaction and Overjoyed response.\n• Stress: Stunner, Destructive or Vomiter. Overjoyed: Rainmaker, Flash Mobber, Super Productive or Sparkle Streaker.\n• A Bionic's vomit is gunk from its own gunk tank.", Duplicants)]
        [JsonProperty]
        public bool BionicStressReactions { get; set; } = false;

        [Option("Bionic reactions: which reactions change", "Which of a new Bionic Duplicant's reactions are random; the other is the game's.", Duplicants)]
        [JsonProperty]
        public BionicReactionChoice BionicStressReactionsWhich { get; set; } = BionicReactionChoice.Both;

        // [PlanWithoutMaterials]
        [Option("Plan without materials", "Place build orders before the material is in stock.\n• Any discovered material can be picked when short; the order waits until Duplicants can bring it.", Buildings)]
        [JsonProperty]
        public bool PlanWithoutMaterials { get; set; } = true;

        // [SafeRowDeconstruct]
        [Option("Deconstruct rows from the far end", "Rows held at one end are taken apart from the far end, so Duplicants keep their way back.\n• Rows of tiles or ladders; Duplicants never stand on the part still to go.", Duplicants)]
        [JsonProperty]
        public bool SafeRowDeconstruct { get; set; } = true;

        // [GermOverlayFilter]
        [Option("Germ overlay filter", "In the germ overlay, click a germ type in the legend to hide or show it.", Interface)]
        [JsonProperty]
        public bool GermOverlayFilter { get; set; } = true;

        // [GermSensorFilter]
        [Option("Germ sensor filter", "Adds a germ type list to germ sensors: an unticked type reads as no germs.\n• The Germ Sensor and the pipe and conveyor germ sensors; every type is ticked at first.", Automation)]
        [JsonProperty]
        public bool GermSensorFilter { get; set; } = true;

        // [MinnowDiver]
        [Option("Minnow: born diver", "Minnow has both swimming skills from the start, Basic Swimming and Divemaster, and breathes in water.\n• Any kind of water: polluted, salt, brine...\n• Not in an airtight suit, which keeps the water out.\n• A Minnow already in the colony gets all of it too.", Duplicants)]
        [JsonProperty]
        public bool MinnowDiver { get; set; } = false;

        // [JorgeEngineer]
        [Option("Jorge: handy and charming", "Jorge has the Mechatronics Engineering skill from the start, and chatting with Jorge can make Duplicants Overjoyed.\n• The base game counts only greetings in passing for the Charismatic trait, not conversations.\n• A Jorge already in the colony gets both too.", Duplicants)]
        [JsonProperty]
        public bool JorgeEngineer { get; set; } = false;

        // [PreferBreathingStations]
        [Option("Better Breathing Stations", "Duplicants low on breath in liquid go to a Breathing Station even if open air is closer: it fills their breath in about 7 seconds instead of 30.\n• Each station has a setting for it, on at first.\n• Only up to about 15 tiles farther than the air, and 30 tiles away at most.\n• A station holds an amount of oxygen instead of 3 charges: each Duplicant takes only what fills their own lungs.", Buildings)]
        [JsonProperty]
        public bool PreferBreathingStations { get; set; } = false;

        // [RadPills]
        [Option("Rad pills when needed", "Duplicants can wait to take a Basic Rad Pill until they have absorbed enough rads, instead of taking one every cycle.\n• In Consumables, click the pill's checkbox: every cycle, when needed, never.\n• Nothing changes until you choose \"when needed\".", Duplicants)]
        [JsonProperty]
        public bool RadPills { get; set; } = false;

        [Option("Rad pills: absorbed rads before a pill (%)", "Share of the rads that make a Duplicant sick: 50 % is 50 rads on the normal radiation setting.\n• Used when you choose \"when needed\".", Duplicants)]
        [Limit(10, 100)]
        [JsonProperty]
        public int RadPillsFrom { get; set; } = 50;

        // [TriageCots]
        [Option("Triage Cots: threshold and choice", "A Triage Cot's Severity Requirement sends hurt Duplicants there by themselves, and you can assign anyone else who is hurt.\n• The worst hurt go first.\n• They stay until full health, or until you unassign them.\n• The list shows everyone's health.", Duplicants)]
        [JsonProperty]
        public bool TriageCots { get; set; } = false;

        // [PollenMood]
        [Option("Floral Scent lifts morale", "Smelling flowers gives morale while the game's \"Smelled Flowers\" effect lasts.", Duplicants)]
        [JsonProperty]
        public bool PollenMood { get; set; } = false;

        [Option("Floral Scent: morale from Floral Scent (morale)", "Morale while the effect lasts.\n• Duplicants with Allergies get none.", Duplicants)]
        [Limit(1, 3)]
        [JsonProperty]
        [GameValue(0)]
        public int PollenMoodMorale { get; set; } = 1;

        // [GermDifficulty]
        [Option("Germs world setting", "Adds a Germs setting for new colonies: Default, Hardy or Virulent.\n• In the game's settings screen and the New colony window, after Disease.\n• <b>Hardy and Virulent:</b> Slimelung lives longer in oxygen and water, germs grow faster on warm food, untreated sicknesses last longer, Food Poisoning patients carry its germs, germy irrigation reaches the harvest, biomes start with more germs.\n• <b>Virulent</b> also puts a liquid's germs on Duplicants who wade through it.", "World generation")]
        [JsonProperty]
        [RestartRequired]
        public bool GermDifficulty { get; set; } = true;

        // [GermsAbsorbed]
        [Option("Germs Absorbed", "Duplicants fall sick from the germs they absorb, shown in their vitals, instead of from a hidden random roll.\n• Germs breathed, eaten and drunk add up; the amount falls each cycle, faster asleep or with a doctor.\n• Past the illness's threshold, a little different for each Duplicant, the Duplicant wakes up sick.\n• <b>Hardy and Virulent</b> (Germs world setting): lower thresholds, and an untreated illness gets worse in stages (Virulent: up to death); a doctor at a Triage Cot stops it.\n• Adds a Sickness diagnostic.", Duplicants)]
        [JsonProperty]
        public bool GermsAbsorbed { get; set; } = false;

        [Option("Germs Absorbed: germs needed to fall sick (%)", "Scales the amount of absorbed germs that makes a Duplicant sick.\n• Does not change Internal Contamination.\n• At the Default Germs level, a high value can leave some illnesses out of reach.", Duplicants)]
        [OptionSection("Falling sick")]
        [Limit(50, 300, 25)]
        [JsonProperty]
        public float GermsAbsorbedThreshold { get; set; } = 100f;

        [Option("Germs Absorbed: Internal Contamination", "Absorbed Radioactive Contaminants irradiate a Duplicant from the inside, at the Hardy and Virulent Germs levels.", Duplicants)]
        [JsonProperty]
        [OptionDlc(FeatureDlc.SpacedOut)]
        public bool GermsAbsorbedContamination { get; set; } = true;

        [Option("Germs Absorbed: untreated illness can kill", "At the Virulent Germs level, an illness left untreated too long kills.\n• Food Poisoning never does.", Duplicants)]
        [OptionSection("Untreated illness")]
        [JsonProperty]
        public bool GermsAbsorbedDeath { get; set; } = true;

        [Option("Germs Absorbed: cycles untreated before death (cycles)", "Counted from the illness's third stage.\n• Lowered in a colony, it leaves a Duplicant already counting down at least one cycle.", Duplicants)]
        [Limit(2, 10)]
        [OptionUnder(nameof(GermsAbsorbedDeath))]
        [JsonProperty]
        public int GermsAbsorbedDeathCycles { get; set; } = 3;

        [Option("Germs Absorbed: after-effects once cured", "An illness that got worse before its cure leaves a weakness for 10 or 20 cycles.\n• Turned off, those already there run out.", Duplicants)]
        [JsonProperty]
        public bool GermsAbsorbedAfterEffects { get; set; } = true;

        [Option("Germs Absorbed: illness alerts", "Which stages of an untreated illness raise an alert.\n• The Sickness diagnostic always shows every illness.", Duplicants)]
        [OptionSection("Alerts")]
        [JsonProperty]
        public IllnessAlerts GermsAbsorbedAlerts { get; set; } = IllnessAlerts.EveryStage;

        // [PcHud]
        [Option("PC interface", "A new colony interface for mouse and keyboard, in glass panels.\n• Time and alerts top left, screens and the asteroid's column top right, the build search, overlays and tools along the bottom.\n• A card for the building in hand: what it does, its materials and their stats, its look and priority.\n• Built from the game's own lists, so other mods' overlays, tools and categories join in.\n• The Steam Deck's compact interface takes over while it is on.", Interface)]
        [JsonProperty]
        public bool PcHud { get; set; } = false;

        [Option("PC interface: theme", "The look of the panels. Positions are the same in every theme.\n• Glass: dark see-through glass.\n• Gravitas: porcelain white with a gold edge.\n• Base game: the game's own look, white windows under a coloured title and no shortcut letters.\n• High contrast: black with white edges.", Interface)]
        [JsonProperty]
        public PcHudTheme PcHudTheme { get; set; } = PcHudTheme.Glass;

        [Option("PC interface: tint", "The colour of what is selected or in hand.\n• Glass: magenta, blue, teal, violet.\n• Gravitas: cyan, cobalt, jade, rose.\n• Base game: purple-red, violet, blue, green.\n• High contrast: cyan, lime, magenta, white.", Interface)]
        [JsonProperty]
        public PcHudTint PcHudTint { get; set; } = PcHudTint.First;

        [Option("PC interface: panels", "How much of the colony shows through the panels.", Interface)]
        [JsonProperty]
        public PcHudPanels PcHudPanels { get; set; } = PcHudPanels.Theme;

        [Option("PC interface: alerts listed (rows)", "How many alerts the list shows; a click on +n under it lists more.", Interface)]
        [Limit(4, 14, 1)]
        [JsonProperty]
        public int PcHudAlertRows { get; set; } = 10;

        // [SteamDeck]
        [Option("Steam Deck controls", "Wheels, two-press tools and a compact interface for playing on a Steam Deck.\n• <b>Wheels:</b> hold Y to build, X for tools, R2 for overlays, the D-pad for screens; a tap of Y repeats the last building.\n• <b>Shortcuts:</b> L4 copies a building, L5 gives the Cancel tool; area tools take two presses.\n• <b>Compact interface:</b> one bar across the top, buttons in the corners; L2 opens the selection's Actions, the D-pad walks its settings.\n• The mod's own controller layout, which adds L2, R2 and L3, replaces yours at the next game start.", Interface)]
        [JsonProperty]
        public bool SteamDeck { get; set; } = true;

        [Option("Steam Deck: wheels", "Holding Y, X, R2 or a D-pad direction opens a wheel of build categories, tools, overlays or management screens.", Interface)]
        [OptionSection("Controls")]
        [JsonProperty]
        public bool SteamDeckWheels { get; set; } = true;

        [Option("Steam Deck: letting go picks", "Letting go of the button that opened a wheel picks the slot aimed at.\n• With nothing aimed, the wheel stays open.\n• A slot that opens another ring opens it; A picks there.", Interface)]
        [OptionUnder(nameof(SteamDeckWheels))]
        [JsonProperty]
        public bool SteamDeckReleasePicks { get; set; }

        [Option("Steam Deck: hold time (s)", "How long a button is held before it counts as a hold: wheels, B back to the world, L1 / R1 zoom.", Interface)]
        [Limit(0.15, 0.6, 0.05)]
        [JsonProperty]
        public float SteamDeckHoldSeconds { get; set; } = 0.25f;

        [Option("Steam Deck: area tools by two presses", "Area tools (dig, mop, sweep...): press to set a corner, move, press again to confirm, instead of holding.", Interface)]
        [JsonProperty]
        public bool SteamDeckTwoPress { get; set; } = true;

        [Option("Steam Deck: settings by the D-pad", "With something selected, the D-pad walks its settings: A ticks or presses, L1 / R1 move a slider by a tenth, B goes back.", Interface)]
        [JsonProperty]
        public bool SteamDeckPanels { get; set; } = true;

        [Option("Steam Deck: touch", "On the touchscreen, pinch to zoom and drag with two fingers to move the camera.", Interface)]
        [JsonProperty]
        public bool SteamDeckTouch { get; set; } = true;

        [Option("Steam Deck: cursor help", "How the cursor behaves over buttons.", Interface)]
        [JsonProperty]
        public GravitasToolkit.Features.SteamDeck.CursorHelpMode SteamDeckCursor { get; set; } = GravitasToolkit.Features.SteamDeck.CursorHelpMode.Slow;

        [Option("Steam Deck: cursor speed (%)", "How fast the stick moves the cursor.", Interface)]
        [Limit(50, 200, 10)]
        [JsonProperty]
        [GameValue(100)]
        public int SteamDeckCursorSpeed { get; set; } = 100;

        [Option("Steam Deck: compact interface", "In a colony: one bar across the top, diagnostics and pinned resources in a column on the right, and the build menu, tools and overlays as buttons in the bottom corners.", Interface)]
        [OptionSection("Screen")]
        [JsonProperty]
        public bool SteamDeckHud { get; set; } = true;

        [Option("Steam Deck: always large column", "Keeps the right-hand column at the size a touch gives it, so the first tap acts at once.\n• The full list of alerts, opened from +n more, stays small so it fits.", Interface)]
        [OptionUnder(nameof(SteamDeckHud))]
        [JsonProperty]
        public bool SteamDeckColumnLarge { get; set; }

        [Option("Steam Deck: alerts shown (rows)", "How many alerts the column lists before +n more; at most 6 while it is large.", Interface)]
        [Limit(2, 8, 1)]
        [OptionUnder(nameof(SteamDeckHud))]
        [JsonProperty]
        public int SteamDeckAlertsShown { get; set; } = 4;

        [Option("Steam Deck: interface size", "The interface size on a Steam Deck in a colony; menus keep the game's size so they fit.", Interface)]
        [JsonProperty]
        public GravitasToolkit.Features.SteamDeck.DeckUiSize SteamDeckUiSize { get; set; } = GravitasToolkit.Features.SteamDeck.DeckUiSize.Game;

        [Option("Steam Deck: main menu", "The main menu as large buttons for thumbs and the D-pad, Resume first.", Interface)]
        [JsonProperty]
        public bool SteamDeckMainMenu { get; set; } = true;

        [Option("Steam Deck: one-time tips", "Each shortcut tip shows once, the first time you take the long way (three B presses: hold B instead).", Interface)]
        [JsonProperty]
        public bool SteamDeckNudges { get; set; } = true;

        [Option("Steam Deck: vibration", "A short pulse when a wheel moves to another slot, a building cannot be placed, or a list or a hold of B reaches its end.", Interface)]
        [OptionSection("Vibration")]
        [JsonProperty]
        public bool SteamDeckHaptics { get; set; } = true;

        [Option("Steam Deck: vibration strength", "How strong the pulses are.", Interface)]
        [OptionUnder(nameof(SteamDeckHaptics))]
        [JsonProperty]
        public GravitasToolkit.Features.SteamDeck.DeckVibration SteamDeckHapticsStrength { get; set; } = GravitasToolkit.Features.SteamDeck.DeckVibration.Normal;

        [Option("Steam Deck: also with a controller on PC", "Uses the Steam Deck controls with any controller, not only on a Steam Deck; interface size and touch stay Deck only.", Interface)]
        [OptionSection("Other")]
        [JsonProperty]
        public bool SteamDeckOnPc { get; set; }

        [Option("Steam Deck: input log", "For finding a problem: logs every press, touch and controller/mouse switch to deck-input.log in mods/config/GravitasToolkit (up to 8 MB).", Interface)]
        [JsonProperty]
        public bool SteamDeckInputLog { get; set; }

        /// <summary>The one-time tips already shown, by id, comma-separated (the player's, not the colony's).</summary>
        [JsonProperty]
        public string SteamDeckNudgesSeen { get; set; } = string.Empty;

        /// <summary>The overlays wheel's favourites, overlay mode ids comma-separated (empty: the defaults).</summary>
        [JsonProperty]
        public string SteamDeckOverlayFavourites { get; set; } = string.Empty;

        /// <summary>The tools wheel's favourites, the game's tool names comma-separated (empty: the defaults).</summary>
        [JsonProperty]
        public string SteamDeckToolFavourites { get; set; } = string.Empty;

        // [ModCleanup]
        [Option("Mod cleanup", "Workshop mods you unsubscribe from always leave the Mods screen.\n• Removes mods the game keeps listed because their files could not be deleted.\n• Keeps each Workshop mod update until the next start, so the game never switches a mod off because its file was deleted.\n• Ignores an update to the version a mod already has, which can make the game restart over and over.", Interface)]
        [JsonProperty]
        public bool ModCleanup { get; set; } = true;

        // [SteelLadder]
        [Option("Steel Ladder", "Adds a fast Steel Ladder in the look of the Gravitas ruins.\n• Base menu, after the Plastic Ladder; researched with it (Home Luxuries). 50 kg of Steel.\n• Climbed faster than a Ladder, +5 decor; it can replace another ladder in place.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool SteelLadder { get; set; }

        [Option("Steel Ladder: climbing speed (×)", "How many times as fast as a Ladder it is climbed (Plastic Ladder: 1.2).", Buildings, Format = "F1")]
        [Limit(1.2, 2, 0.1)]
        [JsonProperty]
        public float SteelLadderSpeed { get; set; } = 1.5f;

        // [BuildableWoodPile]
        [Option("Buildable Wood Pile", "Adds the Wood Pile to the Base menu, after the Storage Bin.\n• The game's own storage found on the map: built from 400 kg of Wood, holds 20 t of Wood. Researched with Refined Renovations.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool BuildableWoodPile { get; set; } = true;

        // [HolidayDecorations]
        [Option("Holiday decorations", "Adds holiday decorations to build, offered only in their season.\n• <b>Christmas</b> (1 December to 6 January): the Holiday Tree, a gingerbread house Comfy Bed skin, a bauble Ceiling Light skin and snowman Ice Sculptures.\n• <b>Holiday Tree:</b> Furniture menu, after the Floor Lamp, researched with it; lit when powered. Up to four Duplicants chat there in Downtime and get Festive Spirit (as good as Socialized).", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool HolidayDecorations { get; set; } = false;

        [Option("Christmas all year", "Offers the Christmas decorations all year, not only from 1 December to 6 January.", Buildings)]
        [JsonProperty]
        [FeatureOption("HolidayDecorations")]
        public bool SeasonalChristmasAllYear { get; set; } = false;

        // [CrittersFallThroughOpenDoors]
        [Option("Critters fall through open doors", "Critters fall through doors that are set to Open, and no longer walk or climb on them.", Buildings)]
        [JsonProperty]
        public bool CrittersFallThroughOpenDoors { get; set; } = false;

        // [ReplacePowerBridges]
        [Option("Replace power bridges", "Build a wire bridge or joint plate over another to replace it.\n• A tile can replace a joint plate too; the new one must face the same way.\n• In the Power overlay, Deconstruct and Cancel also take joint plates, in their own cell only.", Buildings)]
        [JsonProperty]
        [RestartRequired]
        public bool ReplacePowerBridges { get; set; } = true;

        // [DupeLife]
        [Option("Dupe Life", "Duplicants make friends, partners and rivals, have needs and likes, and follow two Fulfilment tracks; the colony plans parties and dinners.\n• A Life tab on each Duplicant and a Colony life screen for planned parties, dinners and memorials.\n• Adds a shared Comfy Bed and a Game Table.\n• Never changes morale. Each part has its own switch below.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLife { get; set; } = false;

        [Option("Ties between Duplicants", "Chats, shared meals, breaks and work build friendships, partnerships and rivalries. Needed by the shared bed, partner bedroom, seats near friends and planned events.", Duplicants)]
        [OptionSection("Ties")]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeSocial { get; set; } = true;

        [Option("How easily ties form", "How strong a bond two Duplicants need to become friends, best friends and partners.", Duplicants)]
        [OptionUnder(nameof(DupeLifeSocial))]
        [JsonProperty]
        public TiePace DupeLifeTiePace { get; set; } = TiePace.Normal;

        [Option("Arguments and rivals", "How often Duplicants argue at the Water Cooler or take a lost arcade match badly, which turns some pairs into rivals.", Duplicants)]
        [OptionUnder(nameof(DupeLifeSocial))]
        [JsonProperty]
        [GameValue(TieConflicts.None)]
        public TieConflicts DupeLifeConflicts { get; set; } = TieConflicts.Normal;

        [Option("Partners", "Best friends with a very strong bond become partners; without new partners, the shared Comfy Bed and the partner bedroom serve existing couples only.", Duplicants)]
        [OptionUnder(nameof(DupeLifeSocial))]
        [JsonProperty]
        public bool DupeLifePartners { get; set; } = true;

        [Option("Seats near friends", "Friends and partners prefer to relax and eat near each other, rivals apart. Needs the ties.", Duplicants)]
        [OptionUnder(nameof(DupeLifeSocial))]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeAffinity { get; set; } = true;

        [Option("Shared Comfy Bed", "A Comfy Bed gets a second sleep spot for its owner's partner; a room with one shared bed is a Private Bedroom for both. Needs the ties.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeSharedBed { get; set; } = true;

        [Option("Partner bedroom", "A room with exactly two Comfy Beds owned by two partners counts as a Private Bedroom. Needs the ties.", Duplicants)]
        [OptionUnder(nameof(DupeLifeSocial))]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifePartnerBedroom { get; set; } = true;

        [Option("Fulfilment", "Good and bad events, likes and a pet peeve feed each Duplicant's two Fulfilment tracks (of six).\n• A perk at 33, 66 and 100 on each track while it holds the level, and Thriving: learns 10% faster, overjoyed more easily.", Duplicants)]
        [OptionSection("Needs and fulfilment")]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeFulfilment { get; set; } = true;

        [Option("Social need", "A Social need, filled by time with others and drained each cycle; it feeds the Company track.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeSocialNeed { get; set; } = true;

        [Option("Social need lost per cycle (points)", "How much of the Social need, 100 when full, drains each cycle.", Duplicants)]
        [OptionUnder(nameof(DupeLifeSocialNeed))]
        [Limit(0, 70, 5)]
        [JsonProperty]
        public float DupeLifeSocialDrain { get; set; } = 35f;

        [Option("Planned events", "Plan parties with a party cake, dinners and memorials from the Colony life screen, once or as standing orders (print days, anniversaries, a regular party). Parties need the Frosty Planet Pack; all need the ties.", Duplicants)]
        [OptionSection("Events")]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeParties { get; set; } = true;

        [Option("Game Table", "A recreation building where two Duplicants play a board game, filling their Social need.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeGameTable { get; set; } = true;

        [Option("Cycles in a year", "How many cycles make a year, for print days and partnership anniversaries.", Duplicants)]
        [Limit(10, 500)]
        [JsonProperty]
        public int DupeLifeYearCycles { get; set; } = 50;

        [Option("Life tab", "A Life tab in a Duplicant's details: morale, Fulfilment, needs, likes and the people they know.", Duplicants)]
        [OptionSection("Windows")]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeLifeTab { get; set; } = true;

        [Option("Colony life screen", "A Colony life button in the top-right menu: the colony's figures, coming cycles and planned events, who to keep an eye on, the perk order and the chronicle.", Duplicants)]
        [JsonProperty]
        [RestartRequired]
        public bool DupeLifeColonyLife { get; set; } = true;

        /// <summary>The labels the options window filters by: it lists the features that carry them all. Set with the
        /// window's Filter panel and written at once, apart from Apply.</summary>
        [JsonProperty]
        public OptionsLabel OptionsFilterLabels { get; set; } = OptionsLabel.None;

        /// <summary>The release whose news the player has seen in the options window; null: not known.</summary>
        [JsonProperty]
        public string WhatsNewSeen { get; set; }

        /// <summary>Options an update added to this player's file, and the ones it took away (true: it was on), until the
        /// What's new tab is seen. Kept, because the file is soon written again with the first and without the second.</summary>
        [JsonProperty]
        public List<string> WhatsNewAdded { get; set; } = new List<string>();

        [JsonProperty]
        public Dictionary<string, bool> WhatsNewRemoved { get; set; } = new Dictionary<string, bool>();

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
        internal void ClampLimits()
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

    /// <summary>The PC interface's theme: one data file each (Features/PcHud/Themes). Saved as numbers: add new ones at the end.</summary>
    public enum PcHudTheme
    {
        [Option("Glass")]
        Glass,

        [Option("Gravitas")]
        Gravitas,

        [Option("Base game")]
        Classic,

        [Option("High contrast")]
        HighContrast,
    }

    /// <summary>One of the four tints of the chosen theme, in the order its data file lists them.</summary>
    public enum PcHudTint
    {
        [Option("1 (magenta, cyan, purple-red, cyan)")]
        First,

        [Option("2 (blue, cobalt, violet, lime)")]
        Second,

        [Option("3 (teal, jade, blue, magenta)")]
        Third,

        [Option("4 (violet, rose, green, white)")]
        Fourth,
    }

    /// <summary>How opaque the PC interface's panels are.</summary>
    public enum PcHudPanels
    {
        [Option("See-through", "The colony shows faintly behind the panels.")]
        SeeThrough,

        [Option("The theme's own", "As opaque as the theme makes them.")]
        Theme,

        [Option("Solid", "Nothing shows through.")]
        Solid,
    }

    /// <summary>The achievements the tracker's announcements cover.</summary>
    public enum AchievementNews
    {
        [Option("Earned and lost", "Achievements earned, and those that can no longer be earned.")]
        EarnedAndLost,

        [Option("Earned only", "Achievements earned.")]
        EarnedOnly,

        [Option("Lost only", "Achievements that can no longer be earned.")]
        LostOnly,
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

}

namespace GravitasToolkit.Core
{
    /// <summary>What Drywall hides. Saved as numbers: add new ones at the end.</summary>
    public enum DrywallCover
    {
        [Option("Everything", "Pipes, conveyor rails, power wires and automation wires.")]
        Everything,

        [Option("Pipes and rails only", "Pipes and conveyor rails; power and automation wires stay visible.")]
        PipesAndRails,
    }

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

    /// <summary>The stages of an untreated illness that raise an alert (Germs Absorbed). Saved as numbers: add new ones at the end.</summary>
    public enum IllnessAlerts
    {
        [Option("Every stage", "From stage 2.")]
        EveryStage,

        [Option("Serious", "From stage 3, which illnesses reach only at the Virulent Germs level, and Internal Contamination.")]
        Serious,

        [Option("Dying only", "Stage 4, reached only at the Virulent Germs level.")]
        DyingOnly,
    }

    /// <summary>Cycles between comets. Saved as numbers: add new ones at the end.</summary>
    public enum CometInterval
    {
        [Option("Rare", "Every 120 to 200 cycles.")]
        Rare,

        [Option("Normal", "Every 60 to 100 cycles.")]
        Normal,

        [Option("Often", "Every 40 to 60 cycles.")]
        Often,
    }

    /// <summary>How long a comet stays. Saved as numbers: add new ones at the end.</summary>
    public enum CometStay
    {
        [Option("Short", "5 to 10 cycles.")]
        Short,

        [Option("Normal", "10 to 20 cycles.")]
        Normal,

        [Option("Long", "20 to 30 cycles.")]
        Long,
    }

    /// <summary>How easily Dupe Life's ties form. Saved as numbers: add new ones at the end.</summary>
    public enum TiePace
    {
        [Option("Slow", "Only the strongest bonds become ties; the ties there are stay.")]
        Slow,

        [Option("Normal")]
        Normal,

        [Option("Fast", "Weaker bonds already make a tie. Going back to Normal can end the weakest ones.")]
        Fast,
    }

    /// <summary>How often Dupe Life's Duplicants fall out. Saved as numbers: add new ones at the end.</summary>
    public enum TieConflicts
    {
        [Option("None", "No arguments, no sore losers and no new rivals; rivals make up once their bond recovers.")]
        None,

        [Option("Rare", "Half as often as Normal.")]
        Rare,

        [Option("Normal")]
        Normal,

        [Option("Frequent", "Twice as often as Normal.")]
        Frequent,
    }

    /// <summary>Which reactions Bionic stress and joy reactions change. Saved as numbers: add new ones at the end.</summary>
    public enum BionicReactionChoice
    {
        [Option("Both")]
        Both,

        [Option("Stress only")]
        StressOnly,

        [Option("Overjoyed only")]
        OverjoyedOnly,
    }

    /// <summary>What the Sweep tool's filter has ticked when the tool opens. Saved as numbers: add new ones at the end.</summary>
    public enum SweepFilterStart
    {
        [Option("As last left", "The kinds you ticked last. Everything is ticked when the game starts.")]
        AsLeft,

        [Option("Everything ticked", "A drag marks every item until you untick a kind.")]
        Everything,

        [Option("Nothing ticked", "A drag marks nothing until you tick a kind.")]
        Nothing,
    }
}
