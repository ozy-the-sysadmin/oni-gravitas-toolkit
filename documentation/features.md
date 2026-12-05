# Features

Every feature in `src/GravitasToolkit/Core/FeatureRegistry.cs` (94), grouped as the options screen groups them
(`[FeatureInfo]` category on each feature class). Option ids are the property names in `Core/Options.cs`; the
feature's on/off option has the same name as its `Id`, except where noted.

Columns:
- **Default**: of the on/off option. Sub-options are in `Options.cs`.
- **Restart**: `yes` = the on/off option carries `[RestartRequired]`: turning it on needs a restart; off at load,
  nothing of it is patched. Turning it off usually works at once (see the option text).
- **Saves**: what the colony's save holds because of the feature. "options file" = `mods/config/GravitasToolkit/config.json`.
  How data survives while the option is off: [options-and-saves.md](options-and-saves.md).
- **Status**: `orig` = run in game on the original Unity player (test batches 1-15, 2026-11-18/19, 2560x1440 only);
  `Moono` = run in game under Moono in the background (2026-11-22 on); `compile` = built, never run; `unknown`.
  A batch-era pass predates later code changes (the keep-when-off work of 2026-11-22 was re-checked under Moono with
  `AllOff.cs` / `KeepOffTest.cs`, not feature by feature).
- **Tests**: files in `tools/tests/`. `Bn` = `BnTest.cs` (labs carved in the test colony; steps in each file's header).

## Duplicants

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `GermsAbsorbed` | Each Duplicant absorbs the germs it breathes, eats, drinks and takes in from a tube ride (and, at Hardy and Virulent, from its skin), per germ type, shown as "Absorbed Slimelung: 74k / 120k" in its vitals, a status line and the immune system panel; clears 5 %/cycle (x3 asleep, x5 doctored); past the threshold it wakes up sick; untreated, an illness gets worse in named stages (Hardy up to 2, Virulent up to 4 and death, Food Poisoning never lethal) with penalties, coughs, vomits, a Zombie Spores zombie walk (arms out, the glove along the forearm, a zombie face, olive skin and spots at the last stage), trances and spore puffs, and leaves an after-effect once cured ([illness-stages.md](illness-stages.md)); with Spaced Out at Hardy and Virulent, radiation germs past a threshold give Internal Contamination, rads that bring the game's radiation sickness, and Irradiated Marrow after an Extreme episode ([internal-contamination.md](internal-contamination.md)). Replaces the game's pooled contraction roll for Food Poisoning, Slimelung, Zombie Spores (and any modded germ with a sickness); a "Sickness" colony diagnostic; "Inhaled" line on the germ overlay's hover card. Thresholds per Germs level. See [germs-absorbed.md](germs-absorbed.md). | **off** | no | `AbsorbedGerms` (amounts, peak stages, untreated seconds by germ id) on each Duplicant; after-effects as the game's effects; the diagnostic's display choice in the game's settings | GermsAbsorbedTest, GermsAbsorbedNoMod, GermStagesTest, GermStagesNoMod, ZombieWalkTest, InternalContaminationTest, InternalContaminationNoMod, AllOff `live` | Moono (2026-11-30) |
| `PollenMood` | Floral Scent's own "Smelled Flowers" effect (Duplicants without Allergies, 0.3 cycles, refreshed while near pollen) also gives +1 morale. Toggling applies to Duplicants under the effect at once. | **off** | no | nothing | PollenMoodTest, AllOff `live` | Moono (2026-11-30) |
| `BionicStressReactions` | New Bionics roll Stunner, Destructive or Vomiter, and one of four Overjoyed responses; Bionic vomit and tears are gunk from the tank. See [bionic-reactions.md](bionic-reactions.md). | on | no | traits only (game data) | BionicStressTest | Moono |
| `DupeGeneration` (mode `Never` / `ColonyStart` / …) + `DupeGenerationPoints`, `…CarePackages`, `…PodReroll`, `…PodDuplicants`, `…PodCarePackages` | Customize button on Duplicant cards; Printing Pod reroll, counts and care-package chooser. See [duplicant-customiser.md](duplicant-customiser.md). | ColonyStart; points on; pod options off / 0 | no | nothing (printed Duplicants are ordinary) | DupeModelTest, DupeUiTest, DupeLayoutTest, DupeSpawnTest, DupeGenTest, OpenItems `pod` | Moono (pod counts 2026-11-26) |
| `FallingSand` | Loose solid that falls after a Duplicant's dig is marked for digging where it lands. | on | no | nothing | FallingSandTest | orig |
| `HairstyleContent` | Hairstyle and Duplicant content mods made for Dupery work without it; stands down while Dupery is enabled. | on | no | nothing (repairs Duplicants whose content mod is gone) | HairstyleContentTest | Moono, repair paths only (no content mod installed) |
| `ExtraDuplicants` | 32 new Duplicants (personality, bio, face, skin) each with a new hairstyle; long hair on a second hair layer (behind the body from the front, frontmost when climbing, over the body in profile). Saves write base-game stand-ins, so a colony loads without the mod. See [extra-duplicants.md](extra-duplicants.md). | on | no | `ExtraDuplicantIdentity` on Duplicants (real identity; declared optional) | ExtraDuplicantsTest, AllOff | Moono (2026-11-30): registration, printing, layers in 3 views, save/reload, load without the mod (0 errors), paused load |
| `NoDrop` | A carrying Duplicant keeps its load through short interruptions (emotes, breath). | on | no | nothing | B10 `nd:*` | orig |
| `PrintRefund` + `PrintRefundPercent` (30) | Reject All at the Printing Pod refunds part of the wait. | on | no | nothing | B10 `pr:*` | orig |
| `QueueForSinks` + `QueueForSinksMode` (Manual / Always) | Duplicants wait for a busy wash station instead of walking past. Manual: only at stations whose Enable Queue button was pressed (off for each new station; "Queue Enabled" in its status; copied with Copy Settings); Always: at every station. | on, Manual | no | `SinkQueueSwitch` on wash stations, added only while on in Manual mode | SinkQueueTest (`make;mode;queue;ui;run;save;has`), AllOff | orig; modes: Moono (2026-12-02) |
| `SafeRowDeconstruct` | A horizontal row of tiles or ladders held at one end only, over open space, is deconstructed from its far end; Duplicants work it from the held side and never stand on the part still to go; one Duplicant at a time on such a row. Rows held at both ends or neither: base game. Building, vertical shafts, bends and digging not covered. | **off** | no | nothing (ranks rebuilt from the orders after a load) | SafeRowDeconstructTest | Moono |
| `SkillQueue` | Shift+click skills to queue them; learned when points allow. | on | no | `SkillQueueList` on Duplicants | SkillQueueTest, SkillQueueMulti | orig, Moono |
| `StuckRecovery` | An entombed Duplicant steps back to a recent spot (max 4 tiles) instead of a sealed pocket. | on | no | nothing (spots kept in memory) | StuckRecoveryTest | Moono |
| `WrangleAndCarry` | The wrangler carries the critter straight to a Drop-Off that wants it. | on | no | nothing | WrangleTest, B10 `ndc:` | orig |

## Buildings

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `AthleticGenerator` + `…Cap` (25 %) | Manual Generator output +1.25 % per Athletics point, capped. | on | no | nothing | B10 `ag:*` | orig |
| `AutoEject` | Neural Vacillator and Teleporter finish without the button press. | on | no | nothing | AutoEjectTest, TeleporterTest | orig |
| `BatchStyles` | Apply to All / Apply to Room for a building's blueprint (skin). | on | no | skins, saved by the game | B7 `bs:*` | orig |
| `BetterAirFilters` | Deodorizers on walls and ceilings. | on | yes | nothing (orientation is the game's rotation) | AirFilterTest | orig, Moono |
| `RotateBuildings` | Most buildings the game keeps in one orientation can be mirrored (FlipH); one-cell buildings placed anywhere (sensors, switches, vents) turn to any side (R360). Tiles, doors, utilities, backwall objects, rocket modules, ladders, fire poles, Printing Pods and chained buildings (launch pads and their ports) left alone, and about twenty whose code places things on a fixed side (list and reasons in the class). Offsets used without `Rotatable` (generator exhaust, element emitters and droppers, fabricator products, the Grooming Station critter spot) are mirrored when a mirrored building spawns. Defs always carry the rotation (a save keeps mirrored buildings with the option off); the option gates only the build tool. | on | no | orientation of mirrored or turned buildings (the game's `Rotatable`) | RotateBuildingsTest, AllOff | Moono (2026-12-02) |
| `Blueprints` + `BlueprintsSignName`, `BlueprintsCreatorName` | Save areas as blueprint files, browse them, place them as build orders. See [blueprints.md](blueprints.md). | on | no | nothing of its own; settings of unfinished sites ride in the game's `Constructable.reconstructableState`; files in `Documents/Klei/OxygenNotIncluded/BlueprintLibrary` | BlueprintsTest, BlueprintsPlacementTest, BlueprintsUiTest, UiShots | Moono |
| `BuildableBackwall` | Natural Backwall in the Base menu, next to Drywall. | on | yes | build orders of `GravitasToolkit_NaturalBackwall` | BackwallBuildTest, KeepOffTest | orig, Moono |
| `CrittersFallThroughOpenDoors` | A door set to Open is no longer a floor or ceiling for critters (critter nav grids only: `FloorValidator` with `isDupe` false, `CeilingValidator`), once the door is open in the sim: a critter on it falls through, critters do not walk onto it, Dreckos and Pips do not cling under it. Closed, Auto and locked doors, Duplicants and rovers unchanged; Sweepys (baby walker grid) fall like critters. Live toggle re-validates every door cell. | on | no | nothing | CrittersFallThroughOpenDoorsTest, AllOff | Moono (2026-12-03) |
| `BuildableVacillator` | Buildable Neural Vacillator (Stations menu). | on | yes | built `GravitasToolkit_GeneShuffler` buildings | B11 `vac:*`, KeepOffTest | orig, Moono |
| `SteelLadder` | Steel Ladder (Base menu, Home Luxuries): 50 kg Steel, climb ×1.5, decor +5 r1, Gravitas ruin look. | on | yes | built `GravitasToolkit_SteelLadder` buildings | SteelLadderTest (save: loads all-off and without the mod), AllOff | Moono |
| `BuildableWoodPile` | Frosty Planet's Wood Pile in the Base menu after the Storage Bin, researched with Refined Renovations; the game's building unchanged. | on | yes | none (vanilla prefab) | BuildableWoodPileTest | Moono |
| `HolidayDecorations` | Holiday decorations, offered only in their season (Christmas: 1 Dec - 6 Jan, or `SeasonalChristmasAllYear`). Holiday Tree (Furniture, after the Floor Lamp, Interior Decor): 2x3, 10 W, lights like a Floor Lamp (1000 lux, 4 tiles), twinkling bulbs; up to four Duplicants chat beside it in downtime and get Festive Spirit (a copy of Socialized). Skins and artworks (`SeasonalSkins` helper): Comfy Bed "Gingerbread House", Ceiling Light "Bauble Light", Ice Sculpture "Snowman" (okay) and "Snow Pile" (ugly), game permits registered whatever the option, `IsUnlocked` false off or off season (after All skins), hidden from the Supply Closet then. What was built, skinned or carved stays. | on | yes | built `GravitasToolkit_HolidayTree` buildings; Festive Spirit; the game's own facade and artwork ids (without the mod: default look, artworks back to unsculpted) | HolidayTreeTest (lab, chat), SeasonalSkinsTest (lab, sleep), AllOff | Moono (2026-12-03) |
| `DrywallHidesPipes` | Drywall drawn in front of pipes, rails and wires (between LogicWires and LogicGates). What Drywall would then hide is brought to GasFront: Sticker Bombs, food splats, plugged-in sleeping slugs (Plug Slug and the pipe slugs, so also in front of their wire or pipe), the launch pad tower; stickers and splats put back to their own depth while a save is written. Live toggle. Drywall in a tile's cell (Mesh, Airflow, any tile) is allowed by the base game already. | on | no | nothing | DrywallTest (show, tiles), AllOff | Moono (2026-12-03) |
| `ReplacePowerBridges` | Build a wire bridge (any of the three) over another, or a joint plate (either) over another, to replace it, as tiles and wires are; a tile (anything that replaces floor tiles) over a joint plate. Same connector cells only (same orientation or a half turn). The order sits in the centre cell; the old one works until it is replaced. Deconstruct and Cancel: joint plates count as wires when only the Wires filter is on (Power overlay), and act on a plate only in its own cell. Conflicts with `ReplaceWireBridges`. | on | yes | nothing: an unfinished bridge-over-bridge order is left out of the save, its delivered materials saved loose (the base game cannot load a wire bridge order); tile-over-plate orders are the game's own | ReplacePowerBridgesTest (setup, complete, load, after), ReplacePowerBridgesNoMod, AllOff | Moono (2026-12-03) |
| `MiniPodDeconstruct` | The Mini-Pod can be deconstructed (Spaced Out). | on | no | nothing | MiniPodTest | orig |
| `PipedSodaFountain` | Gas input for CO2 on the Soda Fountain. | on | yes | nothing | PipedSodaTest | Moono |
| `PipedSuperComputer` | Liquid input for Water on the Super Computer. | on | yes | nothing | PipedScTest | orig |
| `PlanWithoutMaterials` | Build orders with a discovered material that is short or out of stock; they wait until it exists. Undiscovered materials stay hidden; auto-select still prefers stock. | **off** | no | nothing (orders are the game's own) | PlanWithoutMaterialsTest | Moono (2026-11-25) |
| `SuitTrashOutput` | Suit docks get a rail output, a gas output and (Jet Suit Dock) a liquid output for worn suits and leftovers. | on | yes | nothing | SuitTrashTest | rail: orig; gas and liquid: Moono |
| `TubeCrossings` | Transit tubes cross ladders and fire poles. | on | no | nothing beyond the buildings | TubeTest, LeftoversTest | orig |

## Automation

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `IncubatorSignal` | Automation output on the Incubator: green while the egg wants a lullaby or a delivery. | on | yes | nothing | B10 `inc:*` | orig |
| `InstantSwitchToggle` | Shift+click flips a switch without selecting it. | on | no | nothing | InstantSwitchToggleTest (worked example) | orig, Moono |
| `LogicLabels` | Sensor and gate settings written on the building in the automation overlay. | on | no | nothing | LogicLabelsTest | orig |
| `GermSensorFilter` | Germ type list (ticked = counted) on the Germ Sensor and the liquid, gas and conveyor germ sensors; an unticked type reads as no germs. Types from the game's germ list when selected, so a germ added later is counted by default. Copied with Copy Settings. Off: sensors read every germ; lists kept. | on | no | `GermSensorExclusions` (ignored germ ids) on each sensor | GermSensorFilterTest, AllOff `live` | Moono (2026-11-30) |
| `SensorLimits` + `SensorLimitFactor` (100) | Typed sensor thresholds above the normal maximum. | on | no | nothing (thresholds are the game's fields) | SensorLimitsTest | orig |

## Rooms

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `GymSchedule` | The Gym room (Athletics bonus on Manual Generators) and an Exercise shift: Duplicants run Manual Generators in a Gym. | on | yes | `GymScheduleData` on the colony; Exercise hours are saved as Work | B11 `gym:*`, B15 `gym:*` | orig |
| `MoreRooms` + `MoreRoomsWorkshop`, `…Gallery`, `…PrivateWashroom`, `…Museum`, `…Pantry`, `…Substation`, `…LockerRoom`, `…MudRoom`, `…Bathhouse`, `…ServiceBay`, `…HospitalBonus`, `…KitchenBonus`, `…GreenhouseBonus` | Ten new room types with bonuses (the Gym is `GymSchedule`'s); small bonuses in the game's Hospital (Triage Cot healing, doctor speed), Kitchen (cooking speed) and Greenhouse (fertilizer time), live. | all on | yes (each room type; the three bonuses no) | nothing (room types are recomputed; longer fertilizer is a plain saved time) | B6 `mr:*`, B9 `mr:*`, B12Ui (`codex`: Database opens, Service Bay category named), B15 `pantry:*`, GameRoomBonusTest | orig |

## Robots & remote work

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `RemoteWork` + 16 `RemoteWork*` sub-options | Remote Worker Dock and Controller rework: reach, ladders, light oil, power, off-world control, farming, switches. Bionic Booster Pack. | on | yes | `TerminalLink` on controllers (off-world home dock) | B7 `rw:*`, B9, B13, B14, OpenItems `remote:*` | orig; rocket interior: Moono (2026-11-26) |
| `RobotBoosters` + `…BatteryDrain` (0) | Rovers, Biobots and Flydos take one Bionic booster. | on | yes | `RobotBoosterSlot` + an extra storage on robots | B7 `rb:*`, B15 `rb:*`, OpenItems `flydo:*` | orig; Flydo: Moono (2026-11-26) |
| `RoverRecharge` | Low Rovers ask for Power Banks (Spaced Out + Bionic). | on | yes | `RoverPowerBankUser` + an extra storage on Rovers | B7 `rr:*` | orig |
| `SweepyDockPorts` | Conveyor and liquid outputs on Sweepy's Dock. | on | yes | nothing | SweepyDockPortsTest | Moono |

## Storage & supply

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `AutoSuitDelivery` + `…Delay` (1 cycle) | An empty suit dock asks for a suit by itself after a wait. | on | no | `AutoSuitDock`, `AutoSuitCheckpoint` | AutoSuitTest | orig |
| `BottlerAutoDrop` | Enable Auto-Drop button on Canister and Bottle Fillers. | on | no | `BottlerAutoDropper` on fillers | B6 `bad:*` | orig |
| `DispenserDropGuard` | Protect Drops button on the Automatic Dispenser: only higher-priority storage (and Sweepys from a higher-priority dock) collect what it drops. | on | no | `DispenserDropGuardSetting` on dispensers | `DispenserDropGuardTest` | Moono |
| `FoodStorageDefaults` | New Ration Boxes accept only foods that never spoil (and medicine), new Refrigerators and Mini Fridges only foods that spoil; foods discovered later follow while the filter is untouched. | on | no | `FoodStorageDefaultFilter` marker on storages built with the default | FoodStorageDefaultsTest (`run`, `reload`) | Moono |
| `BottleTransport` | Auto-Sweepers and Conveyor Loaders carry bottles and canisters. | on | yes | bottles held in Conveyor Loaders (game storage) | B8 `j1:*` | orig |
| `EfficientSupply` + `…Detour` (12), `…BinTopUp` (100 kg) | Supply trips pick up more stacks nearby; bins top up in bigger steps. | on | no | nothing | B6/B7 `es:*`, B8 `j2:*` | orig |
| `FilterableCompost` | Auto-Compost by item kind. | on | no | `FilterableCompostData` on the colony | FilterableCompostTest, CompostDiscoverTest, CompostToggleTest | orig |
| `NoManualDelivery` | "Allow Manual Deliveries" checkbox on hand-supplied buildings. | **off** | yes | the game's `Automatable` box | NmdTest, NmdList, ArmKiln, B10 `nmd:run` | orig |
| `RefuelWhenDisabled` | Duplicants keep supplying buildings that are switched off. | on | no | nothing | RefuelFabTest | orig |
| `StorageCapacity` + `…Solid`, `…Food`, `…Liquid`, `…Gas` (1×) | Storage capacity multipliers; 1 = base game. | on | no | nothing | StorageCapacityTest, B11 `sc:*` | orig |
| `UnburyItems` | Items stuck in Neutronium move to the nearest free cell (max 4). | on | no | nothing | UnburyItemsTest | Moono |
| `WasteNotEatOldest`, `WasteNotFreshness` (feature `WasteNot`, "Food freshness") | Eat older food first; minimum-freshness slider on food storages. | both on | no | `FoodFreshnessFilter` on food storages | WasteNotTest | orig |

## Information & overlays

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `AchievementTracker` | Trophy button; movable achievement window with tabs (in progress, earned, lost, all, not available), earned and lost rows that open on click; pinned progress list. | on | no | `AchievementTrackerData` (pins) on the colony | AchievementTrackerTest, B11bUi `ach:*` | window redesign: Moono 2560x1440, 1280x800 at 100 % and 135 % (2026-12-02); looks and real mouse on orig pending |
| `BuildingRanges` | Shows the area a pump, Tepidizer or fan acts on. | on | no | nothing | none (seen by hand) | orig |
| `CritterInventory` | Critters in All Resources, pinnable. | on | no | `CritterInventoryPins` on the colony | CritterInvTest, CritterInvDyn | orig, Moono |
| `DebrisCard` | Loose items on a tile as one grouped list. | on | no | nothing | DebrisTest | orig |
| `GermOverlayFilter` | Click a germ type in the germ overlay legend to hide it on cells, buildings, items, storages, pipes and germ-source markers (hollow swatch, dimmed name); click again to show. Matched by germ type, not colour. Lasts until the colony is left. | on | no | nothing | GermOverlayFilterTest | Moono (2026-11-30) |
| `GeyserCalculator` | Extra geyser figures. | on | no | nothing | GeyserTest | orig |
| `MaterialFinder` + `…Natural`, `…Loose` (off) | Material picker in the Materials overlay. | on | no | nothing | MaterialFinderTest | orig, Moono |
| `MaterialProperties` | Conductivity, heat capacity, melting point where a material is chosen. | on | no | nothing | MatPropToggle, MatSelDiag | orig |
| `PipPlantNotice` + `…Sound` | Notice when a Pip plants a seed. | on | no | nothing | B11bUi `pip:*`, B12Ui, OpenItems `pips:*` | orig; several Pips: Moono (2026-11-26) |
| `PipPlantOverlay` | Overlay of where a Pip can plant. | on | no | nothing | screenshots only | orig |
| `RocketNotices` | Spaced Out: quiet notice (no sound, no slide-in, plain text) when a rocket reaches a destination in space (POI or empty hex), then "idle" when nothing on it can collect any more, with the reasons in the tooltip; the idle one clears when collecting resumes or the rocket leaves; click selects the rocket. None for round-trip rockets. | on | no | nothing (rebuilt on load) | RocketNoticesTest `run`, `after`, `save` + `loaded` | Moono (2026-12-03); sound and look on orig pending |
| `SpacePoiInfo` | More information on space POIs (Spaced Out). | on | no | nothing | SpacePoiTest | orig |

## Interface & controls

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `AutosaveDragFix` | Autosave waits for a drag to end. | on | no | nothing | AutosaveDragTest | orig |
| `DraggableUI` | ALT+drag moves interface panels. | on | no | panel offsets in the options file | `oniprobe.ps1 os drag` (no test file) | orig |
| `LoadingScreen` | Lines about the Duplicants while loading; on Windows they change during the load, with a progress bar. | on | no | load times in the options file | none (`oscapture.ps1`) | orig |
| `MuteAlerts` | Mute alerts by building type. | on | no | muted types in the options file | MuteTest | orig |
| `NoLongCommutes` | Hides the Long Commutes alert. | on | no | nothing | CommuteTest | orig |
| `PerfMonitor` | Frame rate meter in the game's colony meters; click for the Performance window. See [performance-monitor.md](performance-monitor.md). | on | no | window place in the options file; recordings in `mods/config/GravitasToolkit/PerfRecordings` | PerfMonitorTest, TranslationTest `perf` | orig (2026-11-23: Frame, Hitches, via the old badge), Moono; meter (2026-11-26) and Colony tab's measuring pass: Moono only |
| `RealTimeClock` + `RealTimeClockFormat` (17:20 / 5:20 PM / 17h20) | The computer's time after the frame rate meter in the colony meters (both in one group, `Features/ColonyMeters`, so they move to the row below together), with the frame rate meter's circle and two hands at the same time; tooltip: time, played this session, played in this colony (the game's own `GameClock` count, as in the cycle counter's hover). Live toggle and format. | on, 17:20 | no | nothing | RealTimeClockTest, PerfMonitorTest `meterrow`, AllOff | Moono (2026-12-02) |
| `DiscordStatus` + `DiscordStatusColony`, `…Duplicants`, `…Time` (all on) | The colony in the player's Discord status (Rich Presence), seen by their friends: "Slushino colony" / "Cycle 152 · 12 Duplicants" and the time since the colony was loaded; "In the main menu" outside a colony. Own client for Discord's local IPC (`Features/Discord`: named pipe `\\.\pipe\discord-ipc-N` on Windows through kernel32, Unix socket `discord-ipc-N` in XDG_RUNTIME_DIR / TMPDIR / TMP / TEMP / /tmp and Flatpak / Snap folders elsewhere), on a background thread; rebuilt only on colony load, new cycle, Duplicant count change, main menu and options; at most one SET_ACTIVITY per 5 s, the newest; no Discord: one log line, a retry every 45 s. Application id: `DiscordStatus.ApplicationId`. Off clears the status and closes the connection. | **off** | no | nothing | DiscordStatusTest (fake Discord pipe), AllOff | Moono (2026-12-03), fake Discord only |
| `RenameAsteroids` | Rename asteroids on the starmap (Spaced Out). | on | no | `AsteroidNameHolder` on asteroids | B11bUi `ren:*`, B12Ui, OpenItems `rename` | orig, Moono (with a rocket 2026-11-26) |
| `ResearchQueue` | Shift+click to queue research across the tree. | on | no | `ResearchQueueData` on the colony | B10 `rq:*` | orig |
| `SteamDeck` + 9 `SteamDeck*` sub-options | On a Steam Deck (or any controller with `SteamDeckOnPc`), on the game's own Steam Input layout: hold Copy Building / Dig / Rotate (not while placing; whichever buttons the layout sends them from) / a D-pad direction for a wheel of build categories (then a grid; R1 = the last 8 buildings) / tools (bumpers set priority) / overlays / management screens, a tap is replayed; area tools by two presses; a button bar with the layout's glyphs (drawn from a repaired copy of the game's sheet, whose sprites all show the first glyph; hidden while a modal screen is open); cursor slows (or snaps) over buttons; the camera stick walks the details panel; Deck interface size (125 %) in a started colony over the game's without writing it (menus and the new game's Duplicant selection keep the game's size; a main-menu column too long for the screen is shrunk to fit; a window that would run off the screen at the Deck size, such as Priorities, Schedule, Consumables or the Load screen, is shrunk about its pivot when shown, and gets its own scale back when the Deck size goes); two-finger zoom and pan; the main menu (`SteamDeckMainMenu`) as a launcher: a big Resume card (New Game when the game hides Resume) with the game's colony line and the save header's Duplicant count, New Game and Load Game, a row of small tiles for the game's other shown buttons, each pressing the game's own button; the game's column made invisible and its DLC banners hidden; one news tile at a time in the corner (under Moono, room right of it for the BRUTAL tile); the D-pad moves a focus frame and A presses it, cursor or touch movement hides it (`Features/SteamDeck/DeckMainMenu.cs`). See the class comment in `Features/SteamDeck/SteamDeck.cs`. | on | no | nothing (recent buildings per session) | SteamDeckTest, SteamDeckMenuTest, SteamDeckMainMenuTest, SteamDeckFitTest, AllOff | Moono with a simulated pad (2026-11-29); main menu at 1280x800, 1920x1080, 2560x1440 (2026-12-04); windows and Duplicant selection at 1280x800, 125 % and 140 % (2026-12-04); real Deck, glyphs, sticks, touch, the main menu's feel: owner |
| `ModCleanup` | A Workshop mod the player is no longer subscribed to (Steam signed in, and both its subscription list and the item state leave it out) always leaves the mod list with its `modsSteam<id>` folder: at each Steam subscription report and when the game quits. Not loaded: removed at once; loaded: never switched off here (Steam briefly says "not subscribed" while the account is busy elsewhere, which once removed this mod on the Deck), removed at quit only once the game itself marked it `UninstallPending`; a folder that cannot be deleted never keeps the entry (the orphan folder is retried). Nothing while Steam is not running or not signed in. The game keeps such entries `UninstallPending` for good when the folder deletion fails (seen on the Steam Deck). Each time the game writes `mods.json`, a pending reinstall whose file is an older upload's (`<handle>_legacy.bin`) is pointed at the current upload's file (seen on the Deck with Mod Updater: the next start switched the mod off or asked for a restart again), then at a copy kept in `mods/<id>.reinstall.gravitastoolkit.zip` (Mod Updater deletes its own download, `mods/<id>.zip`, as soon as Steam reports the item, and Steam replaces its file with each upload; a missing file makes the game switch the mod off); a copy no longer named is deleted. See `Features/ModCleanup.cs`. | on | no | nothing | ModCleanupTest, AllOff | Moono, fake entries + the account's 5 real subscriptions untouched (2026-11-29); reinstall paths on fake entries (2026-12-04; the Steam-details rule needs a real Workshop game); a real stuck entry on the Deck: owner |
| `SweepByType` | Sweep tool filtered by item kind. | on | no | nothing (lasts until the game closes) | SweepByTypeTest | orig, Moono |
| `VsyncSetting` | Vertical Sync toggle in the game's Graphics options, on its own row, a copy of the Low Resolution Textures row; applied at once and at each start once used. Off: no toggle, the game's own value back. | on | no | the choice (`VsyncSettingOn`) in the options file, nothing until first used | VsyncSettingTest, PerfMonitorTest `vsyncgame` | Moono (2026-11-26) |
| `UnifiedRates` | Rates both ways: "1.2 kg/s (720 kg/cycle)", "(1.2 kg/s) 720 kg/cycle" (per second first). Transpiler on the full AppendValue of the Mass, Units, Calories and Rads formatter structs, so every text reaches it (GameUtil and direct KleiStringBuilder uses: geysers, Ice Liquefier, building effects); KleiStringBuilder only by reflection (netstandard 2.1 ref struct). Units under 0.01/s get four decimals. Hard-coded texts (radiation overlay "Rads per cycle") unchanged. Live toggle. | on | no | nothing | UnifiedRatesTest | Moono (2026-12-02) |
| `Darkness` + `DarknessStrength` (0-100 %, 70) + `DarknessDupeLightRange` (0-200 %, 100) | Darkens cells by how little light they get: a black layer drawn by the world camera in front of the scene, alpha = strength x (1 - sqrt(lux / 1000)), one texel per cell, visible cells rewritten each frame. Each Duplicant carries a light seen only in the darkness (about 5 cells at 100 %, walls stop it; never in `Grid.LightCount`, so no gameplay effect). Lamps' glow, selection and placement stay bright; not drawn in overlays. Visual only. Live toggle, strength and range. | off, 70, 100 | no | nothing | DarknessTest | Moono (2026-12-02) |
| `ZoomOut` + `ZoomOutMax` (100) | Camera zooms out further. | on | no | nothing | none | orig |
| `ClassicMagma` | Magma drawn as before U59 (smooth glowing liquid, orange to red, no cracked-crust texture): magma's substance texture set to None before the sim element table is sent, the table re-sent on a live toggle. Molten metals unchanged. | **off** | no | nothing | ClassicMagmaTest, AllOff | Moono (2026-12-02) |
| `AllSkins` | Every skin (building, clothing, atmo/jet suit, artwork, joy response, monument) can be chosen without owning it: a postfix makes `PermitResource.IsUnlocked` true except for "coming soon" skins (`UniversalLocked`). Owned counts, Supply Closet, printing and drops untouched (`PermitItems.GetOwnedCount`). DLC and cosmetic-pack skins not owned never reach the database. Off: skins in use stay. | **off** | no | nothing | AllSkinsTest, AllOff | Moono (2026-12-02) |

## World generation

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `ClusterSetup` (feature id; code in `Features/NewColony/`) | New Game opens one window for the whole colony set-up; adds the Demolior and Geothermal Heat Pump story traits. See [new-colony.md](new-colony.md). | on | yes | an ordinary colony; story trait ids `GravitasToolkit_Demolior` / `GravitasToolkit_GeothermalHeatPump` / `GravitasToolkit_Cycles_<n>` when used | NewColonyUiTest, NewColonyPointerTest, NcSlidersPresetsTest, ClusterSetupTest, ColonyGenTest, ClusterModelTest, NcLayoutTest, OpenItems `geo:*` | Moono; first look on the original player 2026-11-23 |
| `GermDifficulty` | A "Germs" game setting for new colonies (game's settings screen after Disease, New colony World group): Default (base game), Hardy, Virulent change Slimelung's life in oxygen and liquids, food germ growth, untreated recovery, Food Poisoning length and stamina, germs grown by a Food Poisoning patient's body, germy irrigation on harvests, wading (Virulent) and biome germs at generation. See [germ-difficulty.md](germ-difficulty.md). | on | yes | the level in the game's settings dictionary when not Default; nothing at Default | GermDifficultyTest, GermDifficultyNoMod, AllOff | Moono (2026-11-30) |

## Sandbox

| Option id | What it does | Default | Restart | Saves | Tests | Status |
|---|---|---|---|---|---|---|
| `InstantSandbox` | Dig, deconstruct, mop and harvest act at once with Instant Build. | on | no | nothing | InstantSandboxTest | orig, Moono |
| `SandboxTools` | Destroy-tool filter and more Spawner items. | on | no | filter choice in the game's player prefs (`GravitasToolkit.SandboxDestroyFilter`) | SandboxToolsTest | orig, Moono |
| `SandboxUnlock` | The sandbox button also turns sandbox off again. | on | no | nothing | none | orig |
| `SandboxDebug` | A DEBUG button beside SANDBOX turns the game's debug mode (developer keys, Ctrl+` tools) on and off; off on every colony load, on sandbox lock and on leaving. | on | no | nothing | SandboxDebugTest, AllOff | Moono |

## Conflicts with other mods

`ConflictingMods` on a feature lists other mods' `staticID`s; when one of them is enabled the feature stands down
(log line `feature '<id>' stands down`). Thirty-one features declare one: AllSkins, AutoEject, AutosaveDragFix,
BuildableWoodPile, BuildingRanges, CritterInventory, CrittersFallThroughOpenDoors, Darkness, DebrisCard, DiscordStatus,
DispenserDropGuard, DraggableUI, DrywallHidesPipes, HairstyleContent, InstantSandbox, LogicLabels, MiniPodDeconstruct,
MuteAlerts, NoManualDelivery, PipPlantOverlay, PlanWithoutMaterials, QueueForSinks, ReplacePowerBridges, RocketNotices,
RotateBuildings, SandboxTools, SandboxUnlock, SensorLimits, SweepByType, UnifiedRates, ZoomOut.
Read the list in each feature's file.
