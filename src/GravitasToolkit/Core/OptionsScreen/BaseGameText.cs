using System.Collections.Generic;
using System.Reflection;

namespace GravitasToolkit.Core
{
    /// <summary>
    /// For each feature, one sentence on what the base game does where the feature changes it, shown behind the "i"
    /// button on its card (STRINGS.GRAVITASTOOLKIT.OPTIONS_SCREEN.BASE_GAME). One field per feature, named like its id;
    /// a feature without a field has no sentence. Base-game values of settings are [GameValue] on the options.
    /// </summary>
    internal static class BaseGameText
    {
        public static LocString MiniPodDeconstruct = "The Mini-Pod cannot be deconstructed.";
        public static LocString DrywallHidesPipes = "Pipes, conveyor rails and wires are drawn in front of Drywall.";
        public static LocString AutoEject = "The Neural Vacillator and the Teleporter wait for you to press their button.";
        public static LocString InstantDoorControl = "A Duplicant has to walk to a door to change its Open, Auto or Locked setting, and to a building to enable or disable it.";
        public static LocString DuplicantListSearch = "Doors, beds and rocket crews list every Duplicant, with no search field.";
        public static LocString BuildingReworksTerrarium = "The Algae Terrarium runs on clean Water only, and a Duplicant must empty its Polluted Water.";
        public static LocString BuildingReworksIceFan = "The Ice-E Fan cools only while a Duplicant cranks it, holds 50 kg of ice and can only be built from metal ore.";
        public static LocString BuildingReworksDistiller = "The Algae Distiller turns three parts of Slime into one part of Algae and two parts of Polluted Water.";
        public static LocString BuildingReworksHydrofan = "The Hydrofan cannot be built.";
        public static LocString BuildingReworksOreScrubber = "Every visit to the Ore Scrubber takes about 10 seconds, however few germs there are, and leaves the germs on the Duplicant.";
        public static LocString BuildingReworksIncubator = "Power alone does nothing for the egg; a lullaby speeds it up for one cycle.";
        public static LocString BuildingReworksSublimation = "The Sublimation Station takes Polluted Dirt only.";
        public static LocString BuildingReworksSteamEngine = "The Steam Engine's power is the same whatever the temperature of its steam.";
        public static LocString BuildingReworksRadiationLamp = "The Radiation Lamp burns Uranium Ore only and gives no light.";
        public static LocString RocketHatchAccess = "Any Duplicant may board or leave a landed rocket, except while its crew is called or a launch is pending.";
        public static LocString QueueForSinks = "A Duplicant passing a busy wash station or Ore Scrubber walks on without washing.";
        public static LocString SuitTrashOutput = "Worn-out suits, and the oxygen or jet fuel left in them are dropped on the floor where the Duplicant takes the suit off.";
        public static LocString BuildableBackwall = "Natural backwall comes only with the map; once dug away it cannot be built back.";
        public static LocString BetterAirFilters = "Deodorizers can only be built on a floor and cannot be rotated.";
        public static LocString QuietSkillPoints = "The skill point notices stay until every point is spent.";
        public static LocString SkillQueue = "Skills are learned one at a time by hand.";
        public static LocString WrangleAndCarry = "A wrangled critter lies bagged on the floor until a delivery errand takes care of it.";
        public static LocString PipedSuperComputer = "Duplicants carry water to the Super Computer by hand only.";
        public static LocString FallingSand = "Loose material like sand that falls after a dig is left in the ground.";
        public static LocString DupeGeneration = "Duplicants can only be rerolled at colony start; the Printing Pod offers four choices, one or two of them care packages.";
        public static LocString TubeCrossings = "A Transit Tube cannot share a cell with a ladder or Fire Pole.";
        public static LocString BatchStyles = "A blueprint is chosen per building in its Blueprint tab, or copied to others by dragging Copy Blueprint over them.";
        public static LocString NoDrop = "A Duplicant interrupted during a delivery, even briefly to catch their breath or emote, drops the load where they stand.";
        public static LocString PrintRefund = "Reject All gives nothing back: the next Printables come after the full 3-cycle wait.";
        public static LocString AthleticGenerator = "The Manual Generator makes 400 W whatever the runner's Athletics.";
        public static LocString BuildableVacillator = "Neural Vacillators cannot be built; they are found only in ruins on the map, recharged with Vacillator Recharges.";
        public static LocString PipedSodaFountain = "Duplicants carry Carbon Dioxide to the Soda Fountain by hand.";
        public static LocString HairstyleContent = "Hairstyle and Duplicant mods made for Dupery do nothing unless the Dupery mod is installed too.";
        public static LocString ExtraDuplicants = "Only the game's own Duplicants can be printed or chosen for a new colony.";
        public static LocString StuckRecovery = "An entombed Duplicant is moved to the first open neighbouring cell, which can be a pocket beyond a wall.";
        public static LocString Blueprints = "Layouts cannot be saved or shared; every build order is placed by hand.";
        public static LocString BionicStressReactions = "Every Bionic Duplicant is a Stunner under stress, and a Rainmaker or Flash Mobber when Overjoyed.";
        public static LocString PlanWithoutMaterials = "A build order can only be placed with a material you already have enough of.";
        public static LocString SafeRowDeconstruct = "Duplicants take apart the nearest pieces first, so a ledge or ladder over a drop can strand them or stay half-built.";
        public static LocString MinnowDiver = "Minnow starts with Basic Swimming and holds a long breath underwater, then has to come up for air.";
        public static LocString JorgeEngineer = "Jorge, the Mysterious Hermit, brings a rusty toolbox but no skill, only three skill points to spend.";
        public static LocString PreferBreathingStations = "A Duplicant low on breath goes to whichever is closer, open air or a Breathing Station.";
        public static LocString TriageCots = "Duplicants go to a Triage Cot by themselves only under 33 % health. Up to the Severity Requirement you can assign them; over it you cannot.";
        public static LocString RadPills = "A Duplicant who may have rad pills takes a new one as soon as the last wears off, even with no rads absorbed.";
        public static LocString PollenMood = "Breathing Floral Scent gives Duplicants without Allergies the Smelled Flowers effect, which adds no morale.";
        public static LocString GermsAbsorbed = "Germ exposure gives a hidden random chance of falling sick, depending on germ resistance; there is no visible germ amount.";
        public static LocString SteelLadder = "The fastest ladder is the Plastic Ladder, climbed 1.2 times as fast as a Ladder.";
        public static LocString BuildableWoodPile = "The Wood Pile cannot be built; it is found only on Frosty Planet maps.";
        public static LocString RotateBuildings = "Only some buildings can be flipped or rotated while placing; the rest keep one fixed orientation.";
        public static LocString HolidayDecorations = "There are no seasonal buildings; holiday looks come only as owned blueprints such as the Holiday Lamp.";
        public static LocString CrittersFallThroughOpenDoors = "Critters walk and climb on doors even when the doors are set to Open.";
        public static LocString ReplacePowerBridges = "A wire bridge or joint plate must be deconstructed before another can be built in its place.";
        public static LocString DupeLife = "Duplicants have no friendships, rivals, likes or fulfilment, and there are no planned parties or dinners.";
        public static LocString RandomLooks = "Each building's look is picked one by one in its Blueprint tab, or copied by dragging Copy Blueprint.";
        public static LocString SensorLimits = "Each sensor's threshold stops at a fixed maximum, whether you drag the slider or type the value.";
        public static LocString DebrisCard = "The hover card stacks one card per object under the cursor, so a pile of loose items makes a long column of cards.";
        public static LocString GeyserCalculator = "A geyser's panel lists its eruption rate and timings, plus its lifetime average once analysed.";
        public static LocString BuildingRanges = "Only a few buildings, such as the Auto-Sweeper, show their range; pumps, intakes, the Liquid Tepidizer and cooling fans show none.";
        public static LocString PipPlantOverlay = "There is no overlay for Pip planting; where a Pip can plant follows rules you cannot see.";
        public static LocString GeyserOverlay = "There is no geyser overlay.";
        public static LocString LogicLabels = "The automation overlay shows wires and signals only; you select a sensor or gate to see its setting.";
        public static LocString NoManualDelivery = "Only the Conveyor Loader and Conveyor Receptacle can refuse Duplicants; every other building is supplied by hand whenever Duplicants can reach it.";
        public static LocString RefuelWhenDisabled = "Duplicants stop refuelling or stocking a building while automation or a power cut keeps it off.";
        public static LocString InstantSwitchToggle = "To flip a switch you select it and press the button in its side panel.";
        public static LocString MaterialProperties = "When choosing a building's material you see its decor and overheat effects; conductivity, heat capacity and melting point are only in the database.";
        public static LocString FilterableCompost = "You mark each stack for compost with its Compost button; Polluted Dirt and Rot Piles are always composted.";
        public static LocString CritterInventory = "The All Resources window lists no living critters; only the daily report counts wild and tame critters.";
        public static LocString AutoSuitDelivery = "A dock whose suit was taken stays empty until that suit is returned or you press Deliver Suit again.";
        public static LocString SpacePoiInfo = "A space point of interest shows its remaining mass and each element's share, not its maximum, refill rate or time until full.";
        public static LocString WasteNot = "Duplicants eat the freshest food in a storage first, and food storages accept food however close to rotting it is.";
        public static LocString MaterialFinder = "The Materials overlay colours everything by material, but cannot pick out one material and find everything built from it.";
        public static LocString BottlerAutoDrop = "A full canister or bottle stays in its filler, which waits for a Duplicant to collect it before filling the next.";
        public static LocString BottleTransport = "Auto-Sweepers and conveyor rails never move bottles or canisters; Duplicants carry them by hand.";
        public static LocString EfficientSupply = "A supply trip adds only stacks within about 3 tiles of the first; Storage Bins ask for more once 0.5 kg short.";
        public static LocString MoreRooms = "There is no Workshop, Gallery, Pantry or similar room; the Hospital, Kitchen and Greenhouse give no speed or fertilizer bonus.";
        public static LocString RoverRecharge = "A Rover's battery lasts 10 cycles and cannot be recharged outside its module; when it runs out, the Rover shuts down for good.";
        public static LocString RemoteWork = "The Remote Worker works only on its dock's floor, 12 tiles each way, burns 20 kg of oil per cycle and needs both pipes.";
        public static LocString RobotBoosters = "Boosters fit Bionic Duplicants only; robots have no skills, so they cannot dig Very Firm material or build conveyor rails.";
        public static LocString IncubatorSignal = "The Incubator has an automation input but no output, and draws its full 240 W whenever it holds an egg.";
        public static LocString StorageCapacity = "Storage Bins hold 20,000 kg, Ration Boxes 150 kg, Refrigerators 100 kg, Liquid Reservoirs 5,000 kg, Gas Reservoirs 1,000 kg and Conveyor Loaders 1,000 kg.";
        public static LocString GymSchedule = "There is no Gym room or Exercise shift; Duplicants run Manual Generators only as work, while the batteries need charging.";
        public static LocString AchievementTracker = "The pause menu's Colony Summary lists achievements, earned or failed, with progress for only a few; nothing stays on screen.";
        public static LocString PipPlantNotice = "Pips plant seeds without any notice; you find new plants by spotting them.";
        public static LocString SweepyDockPorts = "Sweepy's Dock has no outputs; Duplicants carry away what Sweepy collects, and a full dock leaves Sweepy waiting.";
        public static LocString UnburyItems = "Items that end up inside Neutronium stay there for good, since Neutronium cannot be dug.";
        public static LocString GermOverlayFilter = "The germ overlay always shows every germ type at once.";
        public static LocString GermSensorFilter = "Germ sensors count germs of every type alike.";
        public static LocString UnifiedRates = "Each rate is shown either per second or per cycle, depending on where it appears.";
        public static LocString DispenserDropGuard = "Duplicants and Auto-Sweepers may carry what an Automatic Dispenser drops straight back into it.";
        public static LocString RocketNotices = "Rockets give no notice when they reach a space point of interest or empty hex, nor when nothing is left to collect there.";
        public static LocString GeyserNotice = "Geysers come out of dormancy without any notice.";
        public static LocString FoodStorageDefaults = "A new Ration Box, Refrigerator or Mini Fridge accepts nothing until you tick foods in its filter.";
        public static LocString ZoomOut = "The camera stops zooming out at a fixed limit of 20.";
        public static LocString SandboxUnlock = "Once sandbox is unlocked for a colony, its button greys out and the colony stays a sandbox colony for good.";
        public static LocString MuteAlerts = "Every building shows its notifications, status icons and damage bar; there is no way to silence one building type.";
        public static LocString AutosaveDragFix = "An autosave that starts while you press the mouse can cancel the drag, losing a dig area or cutting a pipe run short.";
        public static LocString InstantSandbox = "Sandbox Instant Build only places buildings at once; dig, deconstruct, mop, empty pipe and harvest still wait for Duplicants.";
        public static LocString SandboxTools = "The sandbox Destroy tool wipes everything in a cell, and the Spawner offers no artifacts or geysers.";
        public static LocString LoadingScreen = "Loading a colony shows a plain \"Loading...\" text.";
        public static LocString SweepByType = "The Sweep tool marks every loose item in the dragged area; you cannot pick which kinds.";
        public static LocString QuietDailyReport = "An alert says every cycle that the daily report is ready.";
        public static LocString OpenPrintables = "Clicking the alert moves the camera to the Printing Pod and selects it; you then open the window from its panel.";
        public static LocString HideAlerts = "Alerts stay listed until their cause is gone; only a few have a dismiss button, and no kind can be hidden.";
        public static LocString ResearchQueue = "Clicking a technology researches it and its missing prerequisites, but only one target at a time; clicking another replaces it.";
        public static LocString RenameAsteroids = "Asteroids keep the names given at world generation; only rockets can be renamed.";
        public static LocString PerfMonitor = "The game shows no frame rate or performance figures during play.";
        public static LocString RealTimeClock = "The game shows no clock with your computer's time.";
        public static LocString VsyncSetting = "The Graphics options have no Vertical Sync choice; the quality level decides it.";
        public static LocString GermDifficulty = "Germs have no world setting; the Disease setting only changes how easily Duplicants fall sick from germs.";
        public static LocString SteamDeck = "On a Steam Deck the game keeps its desktop interface and is played with a controller layout and an on-screen cursor.";
        public static LocString ModCleanup = "An unsubscribed mod whose files cannot be deleted stays in the Mods screen, and a Workshop update can switch a mod off.";
        public static LocString SandboxDebug = "The debug keys work only when a debug_enable.txt file sits in the game's folder.";
        public static LocString ClassicMagma = "Since U59, magma is drawn with a cracked-crust texture.";
        public static LocString AllSkins = "You can use only the building, clothing and artwork skins you own.";
        public static LocString Darkness = "Unlit cells look as bright as lit ones; light shows only in the Light Overlay.";
        public static LocString DiscordStatus = "The game shows nothing about your colony in your Discord status.";
        public static LocString ExpandedStarmap = "The starmap holds asteroids, resource fields, Gravitas stations and the Temporal Tear; there is no sun, eclipse, comet, wormhole or derelict.";
        public static LocString ReplacementTileJoins = "A tile ordered over another tile draws as a lone framed block until built, not joined to its row.";
        public static LocString RoomSeriesColours = "The Room Overlay colours rooms by category, so a Kitchen looks the same as a Mess Hall.";
        public static LocString PcHud = "The build menu and tools sit along the bottom of the screen, management screens and overlays along the top.";
        public static LocString ClusterSetup = "New Game goes through separate screens for cluster, settings and story traits; the asteroid count comes with the chosen cluster.";

        private static Dictionary<string, LocString> byId;

        /// <summary>The sentence for a feature id, or null.</summary>
        public static LocString Of(string featureId)
        {
            if (byId == null)
            {
                Dictionary<string, LocString> found = new Dictionary<string, LocString>();
                foreach (FieldInfo field in typeof(BaseGameText).GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    if (field.GetValue(null) is LocString text)
                    {
                        found[field.Name] = text;
                    }
                }
                byId = found;
            }
            return byId.TryGetValue(featureId, out LocString sentence) ? sentence : null;
        }
    }
}
