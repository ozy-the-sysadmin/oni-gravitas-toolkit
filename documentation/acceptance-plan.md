# Acceptance plan

What the acceptance runs check for each option of the mod, and how deep. The tiers, the scenario format and the rules
for sharing a colony come from the toolbox's acceptance standard,
`<toolbox>/plugin/skills/oni-testing/reference/acceptance-standard.md`. How specs, steps and tags work:
`<toolbox>/harness/ACCEPTANCE.md`. The specs are in `tools/acceptance/`, the mod's steps in `tools/acceptance/steps/`,
the last results in `tools/acceptance/results/`.

How to run (by hand, above all after a game update, never per change):

```sh
dotnet oniprobe accept -i a                                   # every spec, plus the toolbox's generic ModHealth.feature
dotnet oniprobe accept --option AutoEject --option DupeLife -i a   # only the specs tagged with these options
dotnet oniprobe accept --health -i a                          # only the generic specs
```

Every option is covered by the generic specs (every option on at load, each turned off and on in game, a colony saved
with every option on loaded with every option off and without the mod). The tables below add what each option needs
on top of that.

`(R)` after an option: it carries `[RestartRequired]`. Its scenarios run in the one launch started with every option on.

## Base saves

Shared fixtures: nobody changes them; every scenario builds its own lab. Nothing pending in them (research,
construction, digs) and the whole map revealed (the game creates a world's ruins and items only when their cells are
first uncovered, so a lab carved into unexplored rock would make them appear mid-run). Base saves are kept in the
repository, `tools/acceptance/saves/` (`saves` in `oniprobe.json`, copied into every run home); the others sit in the
owner's test save folder (`testSaves`). "to record": the fact is not written down yet.

| Save | DLC | Game build | Contains | Used by |
|---|---|---|---|---|
| `AcceptanceBase.sav` (repository) | Spaced Out, every DLC | 766861 | `B5_E1_SO.sav` with every cell revealed (1,154 buildings once its ruins spawned), no pending orders, no research | Every spec (`acceptanceSave`) |
| `ToolkitTest.sav` | to record | to record | First default save in `oniprobe.json`; contents to record | `start` without `--save` |
| `B5_E1_SO.sav` | Spaced Out, every DLC | to record | Cycle-1 Ceres colony | Second default save; the source of `AcceptanceBase.sav` |
| `YT21_LateGame.sav` | to record | to record | Late-game colony (used once for a GermsAbsorbed review) | Candidate for the mid-game slot below, once checked: no research in progress |
| `AcceptanceHealth.sav` | as the launch | as the launch | Not a base save: written by the generic specs during a run | The generic specs' `@every-option-off` and `@without-mod` scenarios |
| `AcceptanceHealthBaseGame.sav` | Base game | as the launch | Not a base save: written by `ModHealthBaseGame.feature` during a run | Its `@every-option-off` and `@without-mod` scenarios |
| `AcceptanceBaseGame.sav` (repository) | Base game, no content pack | 766861 | A new Terra colony (seed 1, cycle 1) with every cell revealed (1,697 buildings once its templates spawned), no pending orders, no research; made as below | Every `@base-game` scenario (`acceptanceBaseGameSave`) |
| Mid-game, every DLC (to make) | Spaced Out, every DLC | — | Steel, power, plastics, a Recreation Room, rockets researched; Bionic and Frosty Planet content | Industry specs: RobotBoosters, RoverRecharge, BottleTransport, GymSchedule (RemoteWork, RocketNotices and SpacePoiInfo make their rocket, discovered asteroid or revealed POI in the base save instead) |
| `AcceptanceStarmap.sav` (repository) | Spaced Out | 766861 | A new colony on the game's default cluster (seed 1) made with New colony's Space sheet: a yellow sun, eclipses and flares at level 2 from cycle 1, 2 wormhole pairs, discoveries, anomalies and the vault placed; every cell revealed; made as below | The space family (`ExpandedStarmap` and its settings, `@save:AcceptanceStarmap.sav`) |

Making `AcceptanceBaseGame.sav` again (after a game update that breaks old saves, or to change it), in a harness run
home only:

1. `dotnet oniprobe start -i <instance> --base-game --main-menu` (the launch without Spaced Out).
2. New Game (the New colony window, `ClusterSetup` on): Terra, the game's default; Content: the four packs off; the seed
   set to 1 (`dotnet oniprobe send "set?p=GravitasToolkit.Features.NewColony.Ui.NcWindow.Current.Setup.Seed&v=1" -i <instance>`);
   Start, then Embark with the Duplicants offered.
3. Paused, from a test run in the game: `Grid.Reveal(cell, byte.MaxValue, true)` on every cell, about 2 s of frames for
   the revealed templates to spawn, then `SaveLoader.Instance.Save(<save folder>\AcceptanceBaseGame.sav, false, false)`.
4. Copy the file from the run home's save folder into `tools/acceptance/saves/`; check its header names
   `clusters/SandstoneDefault` and `"dlcIds":[""]`.

## Options

One row per on/off option. The option id is the property in `Core/Options.cs` and, except where noted, the feature's
`Id`. Status: `passes (build N)` = a spec exists and its record in `results/` passes on game build N; `written` = a spec
without a passing record; `none` = no spec.

| Option | Tier | Rules | Specs | Status | For the player |
|---|---|---|---|---|---|
| `ZoomOut` | A | The camera zooms out past the game's limit | `ZoomOut.feature` | passes (build 766861) | Frame rate at the widest zoom |
| `SensorLimits` | A | A sensor accepts a typed threshold above the game's maximum | `SensorLimits.feature` | passes (build 766861) | — |
| `MiniPodDeconstruct` | A | A Mini-Pod can be deconstructed (Spaced Out) | `MiniPodDeconstruct.feature` | passes (build 766861) | — |
| `SandboxUnlock` | A | The sandbox button turns sandbox off again | `SandboxUnlock.feature` | passes (build 766861) | — |
| `DrywallHidesPipes` | A | Drywall is drawn in front of the pipes and wires behind it | `DrywallHidesPipes.feature` | passes (build 766861) | Draw order and looks |
| `DebrisCard` | A | Pointing at loose items on a tile lists them in one Debris group; repeated clicks go down the rows | `DebrisCard.feature` | passes (build 766861) | Card layout |
| `MuteAlerts` | A | An alert of a muted building type makes no sound | `MuteAlerts.feature` | passes (build 766861) | — |
| `AutoEject` | A | The Neural Vacillator finishes on its own | `AutoEject.feature` | passes (build 766861) | — |
| `GeyserCalculator` | A | A geyser's panel shows the extra figures | `GeyserCalculator.feature` | passes (build 766861) | — |
| `AutosaveDragFix` | A | An autosave due during a drag waits for the drag to end | `AutosaveDragFix.feature` | passes (build 766861) | Real mouse drag |
| `BuildingRanges` | A | Selecting a pump, Tepidizer or fan shows the area it acts on | `BuildingRanges.feature` | passes (build 766861) | Looks of the area |
| `PipPlantOverlay` | A | The overlay marks the cells where a Pip can plant | `PipPlantOverlay.feature` | passes (build 766861) | Looks |
| `LogicLabels` | A | The automation overlay writes a sensor's setting on it | `LogicLabels.feature` | passes (build 766861) | Font and placement |
| `NoManualDelivery` (R) | B | A hand-supplied building has an "Allow Manual Deliveries" box; unticked, Duplicants stop delivering to it by hand; the box is kept through save and load | `NoManualDelivery.feature` | passes (build 766861) | — |
| `QueueForSinks` | B | A Duplicant waits for a busy wash station whose queue is on; a wait ends after 20 s (no spec yet: needs a station kept busy past 20 s); a new station starts with the "Queue at new stations" value; the queue setting is kept through save and load | `QueueForSinks.feature` | passes (build 766861) | — |
| `InstantSandbox` | A | Digging acts at once with Instant Build | `InstantSandbox.feature` | passes (build 766861) | — |
| `SandboxTools` | A | The Destroy tool with a filter removes only the chosen kind | `SandboxTools.feature` | passes (build 766861) | — |
| `SuitTrashOutput` (R) | A | A worn suit leaves the suit dock by its rail output | `SuitTrashOutput.feature` | passes (build 766861) | — |
| `RefuelWhenDisabled` | A | Duplicants keep supplying a building that is switched off | `RefuelWhenDisabled.feature` | passes (build 766861) | — |
| `BuildableBackwall` (R) | B | Natural Backwall is in the Base menu and gets built; a built backwall is kept through save and load; turned off, built backwalls stay | `BuildableBackwall.feature` | passes (build 766861) | Looks of the backwall |
| `LoadingScreen` | A | Loading a colony shows lines about its Duplicants | `LoadingScreen.feature` | passes (build 766861) | Looks, progress bar |
| `SweepByType` | A | A sweep with a kind filter marks only items of that kind | `SweepByType.feature` | passes (build 766861) | — |
| `BetterAirFilters` (R) | A | A Deodorizer can be built on a wall or a ceiling | `BetterAirFilters.feature` | passes (build 766861) | — |
| `InstantSwitchToggle` | A | Shift+click flips a switch without selecting it | `InstantSwitchToggle.feature` | passes (build 766861) | Real mouse; Deck long press |
| `QuietDailyReport` | A | A night passes without the daily report's notice | `QuietDailyReport.feature` | passes (build 766861) | Deck mark |
| `HideAlerts` | A | A hidden kind of alert no longer shows; a hidden schedule alert no longer chimes | `HideAlerts.feature` | passes (build 766861) | Hover icons; Deck swipe |
| `MaterialProperties` | A | A material's tooltip in the build menu shows conductivity, heat capacity and melting point | `MaterialProperties.feature` | passes (build 766861) | Tooltip layout |
| `SkillQueue` | B | A skill not learnable yet can be queued; a queued skill is learned once points allow; with "wait for morale" it waits for enough morale; the queue is kept through save and load | `SkillQueue.feature` | passes (build 766861) | — |
| `QuietSkillPoints` | B | Opening the skill tree silences the pod's status and the alert until another point is earned; so does a point earned after spending one; silence is kept through save and load; the PC interface's badge follows | `QuietSkillPoints.feature` | passes (build 766861) | — |
| `WrangleAndCarry` | A | A wrangled critter is carried straight to a Drop-Off that wants it | `WrangleAndCarry.feature` | passes (build 766861) | — |
| `FilterableCompost` | B | An Auto-Compost composts only the kinds ticked; Polluted Dirt can be refused; the choice is kept through save and load | `FilterableCompost.feature` | passes (build 766861) | — |
| `CritterInventory` | B | Critters are listed in All Resources; a pinned critter is kept through save and load | `CritterInventory.feature` | passes (build 766861) | — |
| `PipedSuperComputer` (R) | B | The Super Computer takes its Water by pipe; turned off, the port leaves existing computers and nothing is destroyed | `PipedSuperComputer.feature` | passes (build 766861) | — |
| `AutoSuitDelivery` | B | An empty suit dock asks for a suit after the delay; a dock set to Leave Empty never does; the wait is kept through save and load | `AutoSuitDelivery.feature` | passes (build 766861) | — |
| `SpacePoiInfo` | A | A space POI's panel shows its mass, refill and time until full (Spaced Out) | `SpacePoiInfo.feature` | passes (build 766861) | — |
| `FallingSand` | A | Sand that falls after a dig is marked for digging where it lands | `FallingSand.feature` | passes (build 766861) | — |
| `DupeGeneration` (a mode, not on/off) | C | [Rule map](#rule-map-dupegeneration) | `DupeGeneration.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | The colony start screen's Customize button looks; the Customize window, choosers, real mouse |
| `TubeCrossings` | A | A transit tube can be built across a ladder | `TubeCrossings.feature` | passes (build 766861) | — |
| `WasteNotEatOldest`, `WasteNotFreshness` (feature `WasteNot`) | B | Duplicants eat the oldest food first; a food storage with a minimum freshness takes no staler food; the freshness setting is kept through save and load | `WasteNot.feature` | passes (build 766861) | Slider feel |
| `ClusterSetup` (R) | C | [Rule map](#rule-map-clustersetup) | `ClusterSetup.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | The New colony window, real mouse, 1280x800 |
| `MaterialFinder` | A | Picking a material in the Materials overlay marks what is built with it, or where it lies when nothing is | `MaterialFinder.feature` | passes (build 766861) | Looks |
| `BottlerAutoDrop` | B | With Auto-Drop on, a filler drops its full canister; the setting is kept through save and load | `BottlerAutoDrop.feature` | passes (build 766861) | — |
| `BottleTransport` (R) | B | An Auto-Sweeper picks up a bottle; a Conveyor Loader sends a bottle along the rail; a bottle held in a loader is kept through save and load | `BottleTransport.feature` | passes (build 766861) | — |
| `EfficientSupply` | A | A supply trip picks up several nearby stacks of the same material | `EfficientSupply.feature` | passes (build 766861) | — |
| `MoreRooms` (R) | B | A room built to a new type's rules shows that type; its bonus applies inside; turned off, the room reads as the game's type again and nothing is destroyed | `MoreRooms.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | Room names and tooltips |
| `BatchStyles` | A | Apply to All gives every building of the type the chosen skin | `BatchStyles.feature` | passes (build 766861) | — |
| `RoverRecharge` (R) | B | A low Rover asks for a Power Bank; it recharges from it; its Power Bank is kept through save and load (Spaced Out and Bionic) | `RoverRecharge.feature` | passes (build 766861) | — |
| `RemoteWork` (R) | B | A Remote Worker Dock reaches farther; a controller works a dock on another world; the link is kept through save and load (Bionic) | `RemoteWork.feature` | passes (build 766861) | — |
| `RobotBoosters` (R) | B | A Rover, Biobot or Flydo takes one Bionic booster and gains its effect; the booster is kept through save and load | `RobotBoosters.feature` | passes (build 766861) | — |
| `NoDrop` | A | A Duplicant keeps its load through a short interruption | `NoDrop.feature` | passes (build 766861) | — |
| `IncubatorSignal` (R) | A | The Incubator's automation output is green while its egg wants a lullaby | `IncubatorSignal.feature` | passes (build 766861) | — |
| `PrintRefund` | B | Reject All at the Printing Pod brings the next print closer by the set share (30 %); printing a Duplicant refunds nothing (`@no-control`) | `PrintRefund.feature` | passes (build 766861) | — |
| `AthleticGenerator` | B | A Manual Generator makes more power with a more athletic runner; the gain stops at the cap | `AthleticGenerator.feature` | passes (build 766861) | — |
| `ResearchQueue` | B | A click on research while another runs queues it; queued research starts in order; "Cancel all" in the Queue box empties the whole queue; the queue is kept through save and load | `ResearchQueue.feature` | passes (build 766861) | Real mouse on the tree |
| `StorageCapacity` | B | A Storage Bin holds its capacity times the multiplier (typical value 2); back at 1 it holds the game's capacity | `StorageCapacity.feature` | passes (build 766861) | — |
| `RenameAsteroids` | B | An asteroid renamed on the starmap shows the new name; the name is kept through save and load (Spaced Out) | `RenameAsteroids.feature` | passes (build 766861) | — |
| `BuildableVacillator` (R) | B | The Neural Vacillator is in the Stations menu and gets built; a charged one gives a Duplicant a trait; a built one is kept through save and load | `BuildableVacillator.feature` | passes (build 766861) | Mirrored look |
| `GymSchedule` (R) | B | A room with a Manual Generator built to the Gym's rules is a Gym; Duplicants on an Exercise shift run its generators; the shift is kept through save and load | `GymSchedule.feature` | passes (build 766861) | Schedule screen |
| `AchievementTracker` | B | The trophy button opens the colony's achievements with their progress; a pinned achievement is kept through save and load | `AchievementTracker.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | Window looks, real mouse |
| `PipPlantNotice` | A | A notice appears when a Pip plants a seed | `PipPlantNotice.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | Sound |
| `PipedSodaFountain` (R) | B | The Soda Fountain takes its CO2 by pipe; turned off, the port leaves existing fountains and nothing is destroyed | `PipedSodaFountain.feature` | passes (build 766861) | — |
| `SweepyDockPorts` (R) | B | Sweepy's Dock sends what it collects out by conveyor and pipe; turned off, the ports leave existing docks and nothing is destroyed | `SweepyDockPorts.feature` | passes (build 766861) | — |
| `HairstyleContent` | A | With a Dupery-made content mod enabled at start (`@with-mod:HairstyleTestPack`: one Duplicant and one hairstyle, its anim written at launch by the fixture's `make.cs`, no art in the repository), the Printing Pod offers its Duplicant wearing its hairstyle; a printed one is drawn with that hairstyle (holds with the option off by design: no control). Needs a toolbox newer than 0.13.0 (content mods) | `HairstyleContent.feature` | passes (build 766861) | With a real content mod: its hairstyles' looks |
| `ExtraDuplicants` | B | The new Duplicants are among those printed; a colony with one loads without the mod (a game stand-in); its identity is kept through save and load | `ExtraDuplicants.feature` | passes (build 766861) | Faces, hair layers in 3 views |
| `StuckRecovery` | A | An entombed Duplicant steps back to a recent open spot | `StuckRecovery.feature` | passes (build 766861) | — |
| `UnburyItems` | A | Ore buried in Neutronium comes out | `UnburyItems.feature` | passes (build 766861) | — |
| `Blueprints` | C | [Rule map](#rule-map-blueprints) | `Blueprints.feature` | passes (build 766861) | Selector, viewer, placement ghost, real mouse |
| `BionicStressReactions` | B | A new Bionic rolls one of the added stress reactions; a Bionic's vomit is gunk (Bionic) | `BionicStressReactions.feature` | passes (build 766861) | — |
| `PlanWithoutMaterials` | A | A build order can be placed with a discovered material that is out of stock, and waits | `PlanWithoutMaterials.feature` | passes (build 766861) | — |
| `SafeRowDeconstruct` | A | A row of tiles held at one end is taken down from its far end | `SafeRowDeconstruct.feature` | passes (build 766861) | — |
| `PerfMonitor` | C | [Rule map](#rule-map-perfmonitor) | `PerfMonitor.feature` | passes (build 766861) | Meter placement at 100 % and 135 %; window looks |
| `RealTimeClock` | A | The computer's time shows after the frame rate meter | `RealTimeClock.feature` | passes (build 766861) | Looks |
| `VsyncSetting` | A | The Graphics options have a Vertical Sync row that applies at once | `VsyncSetting.feature` | passes (build 766861) | — |
| `GermOverlayFilter` | A | Clicking a germ type in the overlay legend hides it | `GermOverlayFilter.feature` | passes (build 766861) | — |
| `GermSensorFilter` | B | An unticked germ type reads as no germs on a Germ Sensor; the ticks are kept through save and load | `GermSensorFilter.feature` | passes (build 766861) | — |
| `PollenMood` | B | A Duplicant who smelled flowers gets +1 morale; turned off, it loses it at once | `PollenMood.feature` | passes (build 766861) | — |
| `GermDifficulty` (R) | B | New colony settings offer a Germs level; at Virulent, Slimelung lives longer in oxygen; the level is kept in the save | `GermDifficulty.feature` | passes (build 766861) | — |
| `GermsAbsorbed` | B | A Duplicant breathing Slimelung absorbs it, shown in its vitals; past its threshold it falls sick; absorbed germs clear over cycles; the amounts are kept through save and load | `GermsAbsorbed.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | Status line colours; zombie walk looks |
| `SteamDeck` | C | [Rule map](#rule-map-steamdeck) | `SteamDeck.feature` | passes (build 766861); base game: passes, see [Base game](#base-game) | Everything by controller and touch on a real Deck |
| `ModCleanup` | A | On the Steam stand-in's test Workshop, at the main menu: a Workshop mod still installed though no longer subscribed goes, with its files, when Steam next reports (an update of another item, which the game itself does not act on); an unsubscribe Steam announces for an item it still lists is ignored, the mod stays in the Mods screen. Not covered: the reinstall copy (shows only at the next start, which rewrites the mod list) and a running mod removed when the game quits. Needs a toolbox newer than 0.13.0 (test Workshop) | `ModCleanup.feature` | passes (build 766861) | A removed Workshop mod leaves the list on the real Steam |
| `SandboxDebug` | A | The DEBUG button turns debug mode on and off | `SandboxDebug.feature` | passes (build 766861) | — |
| `ClassicMagma` | A | Once the colony is loaded again, magma is drawn smooth, without the crust's seams (the drawn frame: brightness spread along each row of a pool) | `ClassicMagma.feature` | passes (build 766861) | Magma's looks on the original player |
| `AllSkins` | A | A base-game skin not owned can be chosen | `AllSkins.feature` | passes (build 766861) | — |
| `SteelLadder` (R) | B | The Steel Ladder is in the Base menu and gets built from Steel; Duplicants climb it faster than a ladder; a built one is kept through save and load | `SteelLadder.feature` | passes (build 766861) | Looks |
| `UnifiedRates` | A | A rate shows per second and per cycle | `UnifiedRates.feature` | passes (build 766861) | — |
| `Darkness` | A | The unlit end of a room is drawn darker than its lamp's end; a Duplicant's own light brightens the dark around it (the drawn frame, against the game's own lux per cell) | `Darkness.feature` | passes (build 766861) | Darkness and Duplicant light looks on the original player |
| `DispenserDropGuard` | B | With Protect Drops on, only higher-priority storage collects what the dispenser drops; the setting is kept through save and load | `DispenserDropGuard.feature` | passes (build 766861) | — |
| `BuildableWoodPile` (R) | B | The Wood Pile is in the Base menu once researched and gets built; a built one works as the game's (Frosty Planet) | `BuildableWoodPile.feature` | passes (build 766861) | — |
| `RotateBuildings` (R) | A | A building the game keeps one way can be mirrored | `RotateBuildings.feature` | passes (build 766861) | Looks of mirrored buildings |
| `HolidayDecorations` (R) | B | The Holiday Tree is offered all year with the setting (its season alone is not checked: the date cannot be set in game); it lights like a Lamp; a built one is kept through save and load | `HolidayDecorations.feature` | passes (build 766861) | Tree art |
| `CrittersFallThroughOpenDoors` | A | A critter on an open door falls through | `CrittersFallThroughOpenDoors.feature` | passes (build 766861) | — |
| `ReplacePowerBridges` (R) | A | A wire bridge built over another replaces it | `ReplacePowerBridges.feature` | passes (build 766861) | — |
| `RocketNotices` | A | A notice appears when a rocket reaches its destination (Spaced Out) | `RocketNotices.feature` | passes (build 766861) | — |
| `DiscordStatus` | A | Discord shows the colony's name, cycle and Duplicants, follows a new cycle, and shows "In the main menu" after leaving (a Discord stand-in on a local pipe; the harness game never reaches the real Discord app) | `DiscordStatus.feature` | passes (build 766861) | The status in the real Discord app |
| `FoodStorageDefaults` | B | A new Ration Box takes the food that keeps; a new Refrigerator takes the food that spoils; the default filter is kept through save and load | `FoodStorageDefaults.feature` | passes (build 766861) | — |
| `ExpandedStarmap` (R) | C | [Rule map](#rule-map-expandedstarmap) | `ExpandedStarmap.feature` | passes (build 766861) | Starmap looks |
| `SpaceSun` | B | A colony made with a star has it on the centre hex; asteroids take their light from their distance; the star is kept through save and load | `ExpandedStarmap.feature` | passes (build 766861) | Star art |
| `SkyEvents` | B | An eclipse stops sunlight on its planetoid while it lasts; a solar flare raises light and radiation; the schedule is kept through save and load | `ExpandedStarmap.feature` (eclipse only) | passes (build 766861) | — |
| `SpaceTraits` | B | A Duplicant given a space trait by a discovery has its effect; the trait is kept through save and load | — | none | — |
| `SpaceDiscoveries` | B | A revealed derelict shows "Unknown signal" until a rocket visits; a visit gives its reward; records are kept through save and load | `ExpandedStarmap.feature` (signal and reward) | passes (build 766861) | Discovery log looks |
| `SpaceFields` | B | Wild sky variety places the added fields; a rocket harvests one as a game field | — | none | — |
| `SpaceComet` | B | A comet stops on a free outer hex with a notice ahead; its schedule is kept through save and load | `ExpandedStarmap.feature` (notice and stop) | passes (build 766861) | Comet art |
| `SpaceForecasts` | A | With a built telescope, a comet is announced 10 cycles ahead | — | none | — |
| `RocketSolarDistance` | B | A rocket's solar panel in flight makes more power near the sun and less at the rim; landed, it makes the game's 60 W | `ExpandedStarmap.feature` (near the sun) | passes (build 766861) | — |
| `Wormholes` | B | A rocket flying into a found wormhole comes out at its white hole; known links are kept through save and load | `ExpandedStarmap.feature` (the jump) | passes (build 766861) | Wormhole art |
| `ProbeTheTear` | B | A rocket sent into the Temporal Tear comes back after 5 cycles with its reward; a recall brings it back with nothing; the probe is kept through save and load | — | none | — |
| `SpaceArk` | B | A crewed rocket at the seed vault brings back its seeds and eggs; the vault is kept through save and load | — | none | — |
| `SpaceSchematics` (R) | B | A claimed schematic adds its building to the build menu without research; a built one is kept through save and load; turned off, saved parts load as the game's modules | `ExpandedStarmap.feature` (unlock) | passes (build 766861) | Building art |
| `InstantDoorControl` | B | A door's Open/Auto/Locked setting applies at once, with no errand; a door errand already waiting gives way to the new setting; with "Also the enable/disable button", Disable Building applies at once (the door setting and enabled state are the game's own saved data: no save-and-load rule) | `InstantDoorControl.feature` | passes (build 766861) | — |
| `BuildingReworksTerrarium` (R) | B | The Algae Terrarium runs on piped or surrounding Polluted Water with nothing to empty; on Water it works as before; turned off, existing buildings and their settings stay | `BuildingReworksTerrarium.feature` | passes (build 766861) | Port icons while placing |
| `BuildingReworksIceFan` (R) | B | The Ice-E Fan cools the room with nobody cranking, holds 300 kg of ice, sends its meltwater down a pipe; turned off, existing buildings and their settings stay | `BuildingReworksIceFan.feature` | passes (build 766861) | — |
| `BuildingReworksDistiller` (R) | B | The Algae Distiller makes more Algae with piped Carbon Dioxide; without it, or with another gas, it works as before; turned off, existing buildings and their settings stay | `BuildingReworksDistiller.feature` | passes (build 766861) | Port icons while placing |
| `BuildingReworksHydrofan` (R) | B | The Hydrofan is in the build menu; cold liquid cools the room, hot liquid heats it to the set temperature; turned off, existing buildings and their settings stay | `BuildingReworksHydrofan.feature` | passes (build 766861) | — |
| `BuildingReworksOreScrubber` (R) | B | A lightly germy Duplicant and load leave clean within seconds; one with nothing germy in hand walks past | `BuildingReworksOreScrubber.feature` | passes (build 766861) | — |
| `BuildingReworksIncubator` (R) | B | Power alone doubles hatching; a lullaby lasts 3 cycles inside and 1 outside; a waiting critter costs no power | `BuildingReworksIncubator.feature` | passes (build 766861) | — |
| `BuildingReworksSublimation` (R) | B | The Sublimation Station takes Polluted Mud when the player chooses it; turned off, existing buildings and their settings stay | `BuildingReworksSublimation.feature` | passes (build 766861) | — |
| `BuildingReworksSteamEngine` (R) | B | Hotter steam gives more power, fixed at launch, slower than petroleum; turned off, existing buildings and their settings stay | `BuildingReworksSteamEngine.feature` | passes (build 766861) | — |
| `BuildingReworksRadiationLamp` (R) | B | The Radiation Lamp gives more radiation and light, and burns the fuel the player picks; turned off, existing buildings and their settings stay | `BuildingReworksRadiationLamp.feature` | passes (build 766861) | — |
| `GeyserOverlay` | A | The Geysers overlay shows a buried geyser with its kind and an outline in its state's colour | `GeyserOverlay.feature` | passes (build 766861) | Outline and label looks, label size at each zoom |
| `ReplacementTileJoins` | A | A tile ordered over another tile is drawn joined to the tiles of its kind beside it | `ReplacementTileJoins.feature` | passes (build 766861) | How the joined sketch looks |
| `RoomSeriesColours` | A | A room type outside a series (Stable) gets its own colour, apart from its category's (Greenhouse) | `RoomSeriesColours.feature` | passes (build 766861) | Whether the shades can be told apart |
| `RandomLooks` | A | A drag of the Randomise Looks tool gives each building in the area another usable look | `RandomLooks.feature` | passes (build 766861) | Tool icon and place, hover card counts, Undo, filter list |
| `PcHud` | C | [Rule map](#rule-map-pchud) | `PcHud.feature` | passes (build 766861) | Panel looks in every theme at 100 %, 135 % and 1280x800; mouse wheel; key caps |
| `OpenPrintables` | A | A click on the alert about new Printables opens the Printables window | `OpenPrintables.feature` | passes (build 766861) | — |
| `RocketHatchAccess` | B | A Duplicant forbidden to board or to leave cannot; the interior hatch and the crew module edit the same rules; a crew call overrides them; kept through save and load | `RocketHatchAccess.feature` | passes (build 766861) | — |
| `DuplicantListSearch` | B | The lists of Duplicants (doors, assignments, rocket crew) can be searched; typing never triggers a shortcut | `DuplicantListSearch.feature` | passes (build 766861) | — |
| `GeyserNotice` | A | A geyser out of dormancy is announced, and a click on the notice goes to it | `GeyserNotice.feature` | passes (build 766861) | — |
| `PreferBreathingStations` | B | A Duplicant short of breath prefers a Breathing Station to open air a little closer; a use takes only the oxygen needed; a station with 5 kg works; the checkbox is kept through save and load | `PreferBreathingStations.feature` | passes (build 766861) | — |
| `RadPills` | B | Where the player chose "when needed", in the game's table or the PC interface, a Duplicant takes a Basic Rad Pill only from 50 absorbed rads | `RadPills.feature` | passes (build 766861) | Looks in every theme |
| `TriageCots` | B | A Duplicant under the requirement goes to the cot by themselves; one over it can be chosen in both interfaces and stays until full health | `TriageCots.feature` | passes (build 766861) | — |
| `MinnowDiver` | B | Minnow joins knowing Divemaster; gets breath back under water, at the usual pace; in an Atmo Suit uses the suit's oxygen | `MinnowDiver.feature` | passes (build 766861) | — |
| `JorgeEngineer` | B | Jorge joins knowing Mechatronics Engineering; a conversation counts for Charismatic | `JorgeEngineer.feature` | passes (build 766861) | — |
| `DupeLife` (R) | C | [Rule map](#rule-map-dupelife) | `DupeLifeDays`, `DupeLifeTies`, `DupeLifeCompetition`, `DupeLifeGameTable`, `DupeLifeSharedBed`, `DupeLifeFulfilment`, `DupeLifeParties`, `DupeLifeSocialNeed`, `DupeLifeGrief` (`.feature`) | passes (build 766861) | Life tab, Colony life screen, perk and plan windows, Game Table and cake art |

Not an `@option` today: the acceptance hooks (`GravitasAcceptance.OptionIds`) take the bool property named after a
feature's `Id`. `DupeGeneration` is a mode and `WasteNot` has two options and no property of its own; their specs need
a step that sets the option, or a hook that maps the feature to its options. `DupeGeneration.feature` sets the mode and
the pod's numbers with Given steps (no control run for those scenarios) and tags its on/off sub-options.

## Base game

The mod also runs without Spaced Out. `@base-game` scenarios run in a launch without it, on `AcceptanceBaseGame.sav`
(no content pack either, so the packs' own differences show too). Each option below behaves differently there; its
base-game scenarios sit in its own spec, named "Base game: ...". `ModHealthBaseGame.feature` repeats the generic
checks (every option on at load, each turned off and on, saved and loaded, loaded with every option off and without
the mod) in that launch, since the toolbox's own copy runs only on the Spaced Out save.

| Option | What differs without Spaced Out (and without packs) | Base-game scenarios | Status |
|---|---|---|---|
| (every option) | Options for Spaced Out or a pack stand by; the rest load, toggle, save and load | `ModHealthBaseGame.feature`: all five | passes (build 766861, 2 runs) |
| `AchievementTracker` | The base game's achievements; those of packs the colony lacks are "needs <pack> in this colony" | The trophy button opens the colony's achievements; the achievements of a pack the colony lacks read as needing that pack | passes (build 766861, 3 runs) |
| `ClusterSetup` (R) | The window offers the base game's clusters only; Start makes a one-asteroid colony | A colony started from the window is a base-game colony with the start and story traits chosen; Demolior and the Geothermal Heat Pump can be ticked | passes (build 766861, 3 runs) |
| `DupeGeneration` | Rerolls must skip personalities of packs the colony lacks; the care package list is the base game's | Rerolled Printing Pod cards show no Duplicant of a pack the colony lacks; a care package can be chosen | passes (build 766861, 3 runs) |
| `GermsAbsorbed` | No radiation: the radiation harm is left out | A Duplicant breathing Slimelung absorbs it; past its threshold it wakes up sick | passes (build 766861, 3 runs) |
| `MoreRooms` (R) | The Service Bay (Bionic Booster Pack) is left out of the room overlay | Two batteries make a Substation; the room overlay lists the new rooms but not the Service Bay | passes (build 766861, 3 runs) |
| `PipPlantNotice` | One asteroid: the notice names the plant alone | A notice naming the new plant appears when a Pip plants a seed | passes (build 766861, 3 runs) |
| `SteamDeck` | One asteroid, the base game's build categories, for the colony panel, places and Build wheel | Deck mode replaces the game's HUD parts; Y opens the Build wheel and a building picked is in hand | passes (build 766861, 3 runs) |

Not given base-game scenarios: the options for Spaced Out only (`MiniPodDeconstruct`, `RenameAsteroids`,
`RocketNotices`, `SpacePoiInfo`, `RoverRecharge`) and for a pack only (`BionicStressReactions`, `RemoteWork`,
`RobotBoosters`, `BuildableWoodPile`): they stand by in the base game, which `ModHealthBaseGame` covers. The space
family (`ExpandedStarmap` and its members) has its own plan. Options that only read the active asteroid
(`CritterInventory`, `MaterialFinder`, `DebrisCard`, `PlanWithoutMaterials`, `BatchStyles`, `PipPlantOverlay`,
`Blueprints`) work on the base game's single asteroid the same way; the generic checks cover them there. `DupeLife`'s
pack-dependent parts (party cake art, the Bionic side of a shared bed) are not covered in the base game.

## Rule map: DupeLife

Design: [dupe-life.md](dupe-life.md). Sub-options are all on by default; a rule that depends on one names it.

| Rule | Sub-option | Scenarios |
|---|---|---|
| Every Duplicant closes its day when the cycle ends | `DupeLifeColonyLife` | `DupeLifeDays`: Every Duplicant closes its day when the cycle ends |
| A Duplicant's details have a Life tab | `DupeLifeLifeTab` | `DupeLifeDays`: The Life tab |
| A Duplicant's days are kept through save and load, and through a rocket trip | — | `DupeLifeDays`: kept when saved and loaded; come back from a rocket trip |
| Moments shared build ties | `DupeLifeSocial` | `DupeLifeTies`: A break spent together is remembered |
| Ties grow with hysteresis (friend, best friend, partner, rival) | `DupeLifeSocial` | `DupeLifeTies`: Close friends become best friends |
| Friends relax and eat near each other | `DupeLifeAffinity` | `DupeLifeTies`: relaxes beside a friend rather than on the nearest chair |
| Two Duplicants at the Arcade Cabinet play a match; rivals at the Water Cooler argue | `DupeLifeSocial` | `DupeLifeCompetition`: both scenarios |
| Two Duplicants on their break play at the Game Table | `DupeLifeGameTable` | `DupeLifeGameTable`: Two friends play a board game on their break |
| A Comfy Bed has a second spot for its owner's partner, and only for them | `DupeLifeSharedBed` | `DupeLifeSharedBed`: Partners share a Comfy Bed; Only the owner's partner may take the second sleeper spot |
| Two partners' Comfy Beds make a Private Bedroom | `DupeLifePartnerBedroom` | `DupeLifeSharedBed`: Two partners' Comfy Beds make a Private Bedroom |
| Each Duplicant follows two Fulfilment tracks; a track at 33 offers a perk the player picks | `DupeLifeFulfilment` | `DupeLifeFulfilment`: both scenarios |
| A party planned in the calendar is baked and held (Frosty Planet) | `DupeLifeParties` | `DupeLifeParties`: A party planned for today is baked and held |
| The Social need fills with company and drains each cycle; "Lonely" after three low cycles | `DupeLifeSocialNeed` | `DupeLifeSocialNeed`: A break spent together fills the Social need; The Social need drains when the cycle ends; A third cycle ending with the Social need low makes a Duplicant lonely |
| Grief when a friend or partner dies; a memorial is planned | `DupeLifeColonyLife` | `DupeLifeGrief`: A Duplicant grieves when a friend dies; A memorial is planned for a Duplicant who dies |
| Never changes morale | — | none (a check inside the scenarios above would do) |
| A save of the standalone Dupe Life mod loads with its data | — | none (no such save to load) |

## Rule map: SteamDeck

Design: [steam-deck.md](steam-deck.md). The harness drives the game's controller actions; what a finger or a real Deck
feels is for the player.

| Rule | Scenarios |
|---|---|
| With `SteamDeckOnPc`, the compact HUD replaces the game's HUD parts (scaled away, still running) | `SteamDeck.feature`: Deck mode on a PC replaces the game's HUD parts (passes) |
| Y opens the Build wheel; a building picked from it is in hand | `SteamDeck.feature`: Holding Y opens the Build wheel (passes) |
| X opens the Tools wheel; R2 opens the overlays wheel | `SteamDeck.feature`: Holding X opens the Tools wheel; Holding the overlays button (R4: R2 needs Steam Input) (passes) |
| A tap and a hold of the same button do different things (0.25 s) | `SteamDeck.feature`: A tap of X is still the game's Dig tool (passes) |
| View held raises the speed one step every 0.6 s, up to 3 | `SteamDeck.feature`: View held speeds the game up (passes) |
| B closes the game's message dialog | `SteamDeck.feature`: B closes the game's message window (passes) |
| A long press on a switch flips it (with `InstantSwitchToggle`) | `SteamDeck.feature`: A held on a Signal Switch flips it (passes; the finger's long press is for the player) |
| No wheel or panel opens over a modal screen | `SteamDeck.feature`: No wheel opens over the pause menu (passes) |
| The pause menu has a "Deck controls" page | `SteamDeck.feature`: The pause menu has a Deck controls page (passes) |
| Off, the game's own HUD and controls come back | `SteamDeck.feature`: Turned off in game, the game's own HUD comes back; a held button is the game's own press again (passes) |

## Rule map: PcHud

Design: [pc-hud.md](pc-hud.md). The steps click what is drawn, found by the name the player reads.

| Rule | Scenarios |
|---|---|
| The build search, the alerts list and the panel setting work | The first rule's three scenarios |
| Every management screen has its window, opened and closed by its button | The <screen> button opens the <screen> window (8 screens; Research once a research building stands) |
| A window stays where the player put it | A window the player moved opens where it was left |
| What is set in a window holds in the colony | Priorities (new arrivals too); Consumables; Schedule; Research |
| The card shows what is selected and sets it | Names the building and what is inside; priority; tree of materials; recipe |
| The pop-ups work: printing, pause | The printing window prints the Duplicant picked; Resume closes the pause menu |
| A finished research shows its notice | A research that is done shows its notice |
| Colony life, the starmap's panels, rockets, plants, critters, Duplicants' cards | none |

## Rule map: ClusterSetup

Design: [new-colony.md](new-colony.md).

| Rule | Scenarios |
|---|---|
| New Game opens one New colony window | New Game opens the New colony window and none of the game's setup screens |
| Start makes a colony with the setup chosen (start asteroid, counts, settings, story traits) | A colony started from the window has the starting asteroid, asteroid count and story traits chosen (game settings and point of interest counts not checked) |
| Reroll gives new outer asteroids and POIs around the same start | Reroll changes the outer asteroids and points of interest, not the start or the counts |
| Count sliders add or remove asteroids and POIs, never the start asteroid | The count sliders add asteroids and points of interest; The count sliders remove every asteroid but the starting one |
| Start is disabled while an error is shown | Demolior without a Temporal Tear shows an error and disables Start |
| A preset saved and loaded gives the same setup (and its settings code imports) | A saved preset loads the setup it was saved with; A preset's settings code imports as the same setup |
| The Demolior and Geothermal Heat Pump story traits can be chosen | Demolior and the Geothermal Heat Pump can be ticked on a cluster that has neither |
| Off at load, New Game opens the game's own screens | With the option off at load, New Game opens the game's own setup screens (`@every-option-off`) |

## Rule map: DupeGeneration

Design: [duplicant-customiser.md](duplicant-customiser.md). The option is a mode (`Never`, `ColonyStart`, ...) with
on/off sub-options.

| Rule | Scenarios |
|---|---|
| At colony start, a Duplicant card has a Customize button; at `Never` it has none | The colony start's Duplicant cards have a Customize button, and an edit comes into the new colony; With editing set to Never, the colony start's cards have no Customize button (both through New Game and New colony's Start); on the pod: A Printing Pod Duplicant card has a Customize button when editing covers the pod; With editing set to Never, no card has a Customize button |
| An untouched Duplicant is the game's; every change is a trade within the roll's points | An untouched Duplicant stays the game's roll; Every change is a trade within the roll's points |
| With `DupeGenerationPoints`, points can be added up to 40 and an attribute can reach 20 | With change points, a Duplicant takes up to 40 points and an attribute reaches 20 |
| The Printing Pod offers the set number of Duplicants and care packages (`DupeGenerationPodDuplicants`, `...PodCarePackages`) | The Printing Pod offers the set numbers of Duplicants and care packages |
| With `DupeGenerationPodReroll`, the pod's cards can be rerolled | A Printing Pod Duplicant card can be rerolled; A Printing Pod care package card can be rerolled |
| With `DupeGenerationCarePackages`, a care package can be chosen from the game's list | A care package can be chosen among those the pod could offer |
| A printed Duplicant loads without the mod | A customized Duplicant is printed as edited and kept through save and load; A colony with a customized Duplicant loads without the mod |

## Rule map: Blueprints

Design: [blueprints.md](blueprints.md).

| Rule | Scenarios |
|---|---|
| Capture saves an area as a blueprint file | A captured area is saved as a blueprint file |
| Parts can be removed from a blueprint without touching the colony | Parts dragged over in edit mode leave the blueprint |
| Placing a blueprint makes build orders for its parts | Placing a blueprint orders its parts |
| Placement mirrors with the rotate key | The rotate key mirrors a blueprint while it is placed |
| Blocked cells are not ordered; dig orders open space when asked | A part whose cells are taken is left out; Dig open space orders digs where the blueprint was open |
| Saved building settings are applied to the finished buildings | A Storage Bin built from a blueprint gets its saved capacity |
| Material swap places the blueprint with another material | A material swapped in the Materials tab is the one ordered |

## Rule map: PerfMonitor

Design: [performance-monitor.md](performance-monitor.md). Display only: it must never change what the game does.

| Rule | Scenarios |
|---|---|
| The colony meters show the frame rate | The frame rate shows in the colony meters |
| A click on the meter opens and closes the Performance window | A click on the frame rate meter opens the Performance window; ... closes the open Performance window |
| The window's tabs (Colony, Frame, Hitches) show readings after a short wait | The <tab> tab shows readings (outline: Colony, Frame, Hitches) |
| Nothing it does changes the colony (the runner's state check covers it) | none needed |

## Rule map: ExpandedStarmap

Design: [space.md](space.md). One switch over the space family: `SpaceSun`, `SkyEvents`, `SpaceTraits`,
`SpaceDiscoveries`, `SpaceFields`, `SpaceComet`, `SpaceForecasts`, `RocketSolarDistance`, `Wormholes`, `ProbeTheTear`,
`SpaceArk`, `SpaceSchematics`. Their own rules are in their rows above; they run on `AcceptanceStarmap.sav`. Not
specified yet: `SpaceTraits` (a trait choice inside an event), `SpaceFields` (needs a save made with Wild sky variety),
`SpaceForecasts` (a built telescope), `ProbeTheTear` (an opened Tear, 5 cycles), `SpaceArk` (a crewed rocket parked a
cycle), and the save-and-load rules other than the sun's.

Making `AcceptanceStarmap.sav` again, in a harness run home only: `ClusterSetup` and `ExpandedStarmap` on in the run
home's options file; `start --main-menu`; from a test run in the game, the default cluster chosen, New Game, the New
colony window's `Setup.Seed = 1`, then `SpaceSheet.Open()`, `SetStar(StarClass.Yellow)`, `SetEclipses(2)`,
`SetFlares(2)`, `SetHazardStart(1, 1)`, `SetWormholes(2)`, `Apply()`, Start; Embark with the Duplicants offered; paused,
`Grid.Reveal` on every cell and about 2 s of frames; check `SpaceColonyData.StarmapReady` and the `placed` /
`assigned` flags of `SpaceDiscoveriesData`, `WormholeData` and `SpaceSchematicsData`; `SaveLoader.Instance.Save(...)`;
copy into `tools/acceptance/saves/`.

| Rule | Scenarios |
|---|---|
| On (after a restart) and Spaced Out, New colony shows the Space sheet | New colony's Space button opens the Space sheet |
| A colony made without a sun is the game's own | none |
| Off, nothing of the family is offered; a colony that used it keeps what it has | none |
| Each family member works only while this switch is on | Every scenario's control run (the switch off in game) |

## Order of work

1. Base saves: record the facts of `ToolkitTest.sav` and `B5_E1_SO.sav`; make the mid-game and Expanded starmap saves
   (the base-game save is made).
2. `FoodStorageDefaults`: add the save-and-load scenario its tier needs (done: "The default filter is kept through save and load", passing).
3. Tier C with no spec, by risk: `ExpandedStarmap` and the space family (saved data, restart, a whole colony type),
   `ClusterSetup` (makes every colony), `SteamDeck`, `DupeGeneration`, `Blueprints`, `PerfMonitor`.
4. Tier B that add buildings or keep data, all restart options: `SpaceSchematics`, `BuildableVacillator`,
   `SteelLadder`, `BuildableBackwall`, `HolidayDecorations`, `BuildableWoodPile`, `RobotBoosters`, `RoverRecharge`,
   `RemoteWork`, `GymSchedule`, `MoreRooms`, `NoManualDelivery`, `BottleTransport`, the three port options.
5. Tier B that keep data without a restart: `GermsAbsorbed`, `ExtraDuplicants`, `GermDifficulty`, `SkillQueue`,
   `ResearchQueue`, `QueueForSinks`, `AutoSuitDelivery`, `WasteNot`, then the rest.
6. The `DupeLife` rules without a scenario (Social need, grief and memorials, the standalone save).
7. Tier A, one key example each, starting with features that change what Duplicants do (`NoDrop`, `StuckRecovery`,
   `FallingSand`, `SafeRowDeconstruct`, `WrangleAndCarry`, `EfficientSupply`).
8. The hooks for `DupeGeneration` and `WasteNot`, before their specs.
