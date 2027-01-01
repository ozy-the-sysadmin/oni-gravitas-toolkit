# Changelog

What each Workshop release brought. Written by the release script from the notes in changes\.

## v0.52.1 - 2026-12-31

### Changed
- The PC interface names the ingredients of a recipe you have not discovered yet, instead of "No ingredients discovered". <!-- PcHud -->

## v0.52.0 - 2026-12-31

### New
- PC interface: click the morale in the Skills window or on a Duplicant's card to see everything that gives it and what needs it. <!-- PcHud -->
- Rad pills when needed: Duplicants can wait to take a rad pill until they have absorbed enough rads, instead of one every cycle. <!-- RadPills -->
- Triage Cots: the Severity Requirement sends hurt Duplicants there by themselves, and you can assign anyone else who is hurt. The list shows everyone's health. <!-- TriageCots -->

### Changed
- PC interface: in the list of who uses a bed or wears a suit, Duplicants who already have another one are greyed and come after the others. <!-- PcHud -->
- PC interface: the description of a material, item, plant or building site moved from the first page of its card to the Details tab. <!-- PcHud -->
- Consumables, Medicine: a line for each medicine with when it is taken. <!-- PcHud -->
- PC interface: the Skills window lists new skill points, unspent ones and Duplicants with none apart; only new points are yellow. <!-- PcHud -->

### Fixed
- PC interface: the Sweep tool's list of items shows again. <!-- PcHud -->
- PC interface: a Remote Controller's card lists the docks on other asteroids. <!-- PcHud -->
- PC interface: with a single asteroid, a mark beside its name shows its warnings. <!-- PcHud -->
- PC interface: a Duplicant's About tab shows their immune system. <!-- PcHud -->
- PC interface: a Gravitas Drillcone shows its methane. <!-- PcHud -->
- PC interface: High contrast and Gravitas themes: text that was hard to read on buttons and in the overlays' lists. <!-- PcHud -->
- PC interface: in the Database, a molt's "when happy" is no longer written over its name. <!-- PcHud -->

## v0.51.0 - 2026-12-30

### New
- Jorge: handy and charming (off by default): Jorge has the Mechatronics Engineering skill from the start, and chatting with Jorge can make Duplicants Overjoyed. <!-- JorgeEngineer -->
- Minnow: born diver (off by default): Minnow has both swimming skills from the start and breathes in any kind of water. <!-- MinnowDiver -->
- Better Breathing Stations (off by default): Duplicants low on breath prefer a nearby station to open air, which each station can turn off, and a station holds an amount of oxygen instead of 3 charges. <!-- PreferBreathingStations -->

### Changed
- Material values say "Heat conductivity" instead of only "Conductivity". <!-- PcHud -->

## v0.50.3 - 2026-12-30

### Changed
- Critter cards show what the critter eats and leaves with live amounts, its mood, comfortable temperatures, what a ranch gets from it and when the next egg comes. <!-- PcHud -->

## v0.50.2 - 2026-12-30

### Changed
- Compost: the Auto-Compost list has the same categories as a storage, with Polluted Dirt and Rot Piles in it, and you can untick them to keep them out of every Compost. <!-- FilterableCompost+PcHud -->

### Fixed
- Extra Duplicants: seen from behind, long hair and ponytails fall over the clothes instead of being cut off at the collar. <!-- ExtraDuplicants -->
- Extra Duplicants: wide hair tucks under a hat instead of sticking out at the brim. <!-- ExtraDuplicants -->

## v0.50.1 - 2026-12-30

### Changed
- PC interface: the first page of a building has it all: a plan of what goes in, what comes out and what is missing, its next errand, its settings, limits and material. Only buildings with a long list, such as recipes, keep a Details tab. <!-- PcHud -->
- PC interface: the card of a building site shows the building as a blueprint that colours in as it is built, with its materials, what was brought and what is in stock. <!-- PcHud -->

## v0.50.0 - 2026-12-29

### New
- Geyser awake notice: a new option tells you once when a geyser, vent or volcano comes out of dormancy. <!-- GeyserNotice -->

### Changed
- Compost: its card has a search, groups the items to auto-compost, and lists what it always takes, such as Polluted Dirt. <!-- PcHud+FilterableCompost -->
- PC interface: the card of what you click opens in the bottom right corner, above the tools, as in the base game. The resources stay above it. <!-- PcHud -->
- The window that opens after inspecting something has the look of the PC interface. <!-- PcHud -->
- PC interface: things are where the base game has them. The overlays are at the top right, under the screens; Skills opens from edge to edge, with the Duplicants at the far left. <!-- PcHud -->
- Building cards: the "Settings" tab is gone. The first tab says what is on it, such as Recipes, Storage or Plants, and is Overview otherwise. <!-- PcHud -->
- PC interface: what a tool works on (Cancel, Deconstruct, Dig...) is a list with pictures, one per line. <!-- PcHud -->

### Fixed
- Blueprint placement: the box with the order count stands beside the blueprint, not over it. <!-- Blueprints -->
- Blueprint window: a black line no longer runs down out of it. <!-- Blueprints -->
- Resources list: Polluted Dirt and Wood are shown as a mass instead of units, and the change per cycle no longer touches the amount. <!-- PcHud+SteamDeck -->
- Inspect and Rummage are on the first tab of Gravitas objects, instead of hidden under Settings. <!-- PcHud -->

## v0.49.0 - 2026-12-28

### New
- Building cards: doors, door access, valves, timers, switches, critter sensors and more are drawn in the new look. <!-- PcHud -->
- Building cards: storage, incubators, pedestals, filters, storage tiles and the like all choose from one kind of list, a tree with tick boxes and a search. <!-- PcHud -->
- Rockets: a short page on the card with what keeps the rocket from launching, then destination, crew and module. The checklist, the crew and the landing pads open beside the card. <!-- PcHud -->
- Errands tab: when no Duplicant can do an errand, it now says why. <!-- PcHud -->
- Production buildings: each material of a recipe has its own count and forever, so one can run forever while you order a few of another. <!-- PcHud -->
- Skills: morale is drawn as blocks, one per point; pointing at a skill shows the blocks it would take. <!-- PcHud -->
- A Duplicant card: an Equipment tab for suits, clothes, beds and boosters. A click opens the choices beside the card, and items of a kind are one line with their number. <!-- PcHud -->

### Changed
- Rock Crusher and the like: each recipe names what comes out, under what goes in. <!-- PcHud -->
- Tools: the filter of the Priority, Dig, Cancel and other tools is drawn in the new look, above the priority. <!-- PcHud -->

### Fixed
- Rockets: choosing "Any" landing pad works again after a pad was chosen. <!-- PcHud -->
- Priority tool: the game's own row of priorities no longer shows for a moment. <!-- PcHud -->
- Changing the priority on a card, for a tool or for a new building plays the sound of the level again. <!-- PcHud -->

## v0.48.0 - 2026-12-28

### New
- Vitals is redrawn: each asteroid shows who is in trouble with what, a click on a vital lists everyone worst first, and a click on a Duplicant shows what their values come from. <!-- PcHud -->

## v0.47.1 - 2026-12-28

### Changed
- PC interface: point at an asteroid to read why it has a warning mark, right click to hide those warnings. A hidden alert no longer marks it. <!-- PcHud+HideAlerts -->

### Fixed
- PC interface: a new Duplicant starts with the priorities the Priorities window shows for their asteroid, even if you never changed them there. <!-- PcHud -->

## v0.47.0 - 2026-12-28

### New
- PC interface: farms and planters show one list of plants you can search by name or by what they give, with what each needs and whether it is too cold or too warm there. <!-- PcHud -->
- PC interface: a refrigerator shows how fresh each food is and the germs on it. <!-- PcHud -->

## v0.46.0 - 2026-12-28

### New
- Clothes and suits lying together share one card: tick a Duplicant for each of them. <!-- PcHud -->

### Changed
- The card of a building in hand shows what it is built from, and how much, first under "Takes"; "Enough for" says how many your stock can build. <!-- PcHud -->

## v0.45.4 - 2026-12-28

### Changed
- Machines that take things apart (Sludge Press, Rock Crusher, Metal Refinery and the like) list what goes in, then pictures of what comes out. <!-- PcHud -->

### Fixed
- In the geysers overlay a click selects the geyser again, not the rock behind it. <!-- GeyserOverlay -->
- With the PC interface on, a click on a tile, gas or liquid no longer makes the card disappear (since 0.45.3). <!-- PcHud -->

## v0.45.3 - 2026-12-28

### Changed
- With the PC interface on, the Printing Pod's choice, the pause menu and the game's questions have its look: pick a card and print it by name, see when you last saved, and tell the safe answer from the one that loses something. <!-- PcHud -->

### Fixed
- The card of a relocate, dig or mop order shows that order's icon instead of a question mark. <!-- PcHud -->

## v0.45.2 - 2026-12-28

### Changed
- PC interface: suits, clothing, beds and the like list who can use them, with a search and what each Duplicant already has. For items the list is on the first tab. <!-- PcHud -->

## v0.45.1 - 2026-12-28

### Changed
- PC interface: the Details of a building show what it uses and makes now, why it gets too little, its limits and its material, which can be changed there. Click Power to see its circuit. <!-- PcHud -->
- PC interface: a loose material, natural tile, liquid or gas shows its facts on one short page. <!-- PcHud -->
- PC interface: the Overview of a vent or geyser is short: what it erupts, how long and how much on average. <!-- PcHud -->

### Fixed
- Hair no longer covers hats or sticks out above them, in lists and in the colony. <!-- ExtraDuplicants -->

## v0.45.0 - 2026-12-28

### New
- PC interface: selecting a building shows what is inside it, with anything it cannot use in red. <!-- PcHud -->

### Changed
- PC interface: Analyze is on the first tab of a vent or geyser. <!-- PcHud -->
- PC interface: recipes take one line each, so long lists are shorter. <!-- PcHud -->

### Fixed
- Mei, Tova, Wren, Lucien, Rufus, Corwin and Jinx no longer grow a beard while climbing or eating. Their skin tone changes slightly, also in existing colonies. <!-- ExtraDuplicants -->
- PC interface: Body Temperature and Absorbed Rad Dose no longer wrap on a Duplicant. <!-- PcHud -->

## v0.44.0 - 2026-12-28

### New
- PC interface: a Database window in its own look, with search, the other articles of the category beside the one you read, and recipes drawn as lines. <!-- PcHud -->

### Changed
- PC interface: in the Base game look the tabs and section titles of the selection card no longer stand on grey bars. <!-- PcHud -->
- PC interface: in the Skills window every skill a Duplicant is interested in carries the game's heart. <!-- PcHud -->
- PC interface: the Printing Pod offers its printables under its name on every tab, and the colony goals take one line each, with their steps on a click. <!-- PcHud -->

### Fixed
- PC interface: the Printing Pod and other buildings no longer list a personal errand such as Learn Skill while no Duplicant is coming for it. <!-- PcHud -->

## v0.43.0 - 2026-12-28

### New
- PC interface: Colony life has its own window. Who needs you is at the left, the next 14 cycles at the right; click a cycle to plan an event there. <!-- PcHud+DupeLifeColonyLife -->

## v0.42.1 - 2026-12-28

### Changed
- Base game theme: a dark backing behind the resources, critters and plants list, so it stays readable over bright backgrounds. <!-- PcHudTheme -->
- Base game theme: the panels, buttons and bars at the edges are lightly see-through, and follow the panels option. <!-- PcHudTheme -->

## v0.42.0 - 2026-12-27

### New
- PC interface: the game's own windows (Vitals, Database, Resources, Diagnostics) move by their title too. <!-- PcHud -->

### Changed
- PC interface: a Base game theme takes the place of Classic, with the game's white windows, coloured titles, tiles and tools. <!-- PcHudTheme -->

## v0.41.0 - 2026-12-27

### New
- PC interface: windows, the selection card and the Starmap panel move by their title and stay where you put them; a double click on the title puts them back. <!-- PcHud -->
- The windows of this mod (options, New colony, achievements, Colony life, dialogs) move by their title and stay where you put them; a double click on the title puts them back.

### Changed
- Blueprints: a double click on the viewer's title puts it back where it opens. <!-- Blueprints -->

### Fixed
- PC interface: the notice of an achievement no longer covers the message window. <!-- PcHud+AchievementTrackerToast -->

## v0.40.0 - 2026-12-27

### New
- PC interface: a small button at the top left opens the colony's diagnostics. <!-- PcHud -->
- PC interface: a notice shows what a finished research unlocks; click a building in it to build it. <!-- PcHud -->

### Changed
- PC interface: robot boosters, germ types and auto-compost are plain switches in the card. <!-- PcHud -->
- PC interface: messages and tutorials open in a window beside the alerts, which moves by its title; "Research Complete" opens Research on that technology. <!-- PcHud -->

## v0.39.0 - 2026-12-27

### New
- Every search field of the PC interface has an × to clear it. <!-- PcHud -->

### Changed
- PC interface: the selection card keeps the priority at the bottom on every tab and shows all problems in one place. <!-- PcHud -->
- PC interface: production buildings list their orders and recipes in the selection card; a click on a recipe opens it in place, and counts can be typed. <!-- PcHud -->

### Fixed
- PC interface: hints in the selection card open beside it instead of over its buttons. <!-- PcHud -->
- PC interface: text fields are readable in the Gravitas theme. <!-- PcHud -->

## v0.38.0 - 2026-12-27

### New
- PC interface: the Spaced Out starmap has one panel: rockets and places, search by name or resource, and how far a rocket can go. <!-- PcHud -->
- The options window works with the controller: the D-pad walks its controls, L1 and R1 change tab, B held closes it. <!-- SteamDeck -->
- The options window has a What's new tab: what each update added, changed, fixed or removed, on the features you use, with a click to the option.

### Fixed
- PC interface: the empty Copy button has rounded corners like the full one. <!-- PcHud -->
- PC interface: a Duplicant's Life tab (Dupe Life), absorbed germs, tabs from other mods and shifts from other mods show again. <!-- PcHud -->
- PC interface: a click on the frame rate opens the Performance window, and the small buttons at the top left light up while on. <!-- PcHud -->
- PC interface: Vitals, Database, Colony life, Blueprints, the Sweep by type list and the sandbox settings no longer overlap the resources column or the top bar. <!-- PcHud -->
- PC interface: sensors take the higher values that Sensor limits allows, and manual delivery is worded as in the game. <!-- PcHud -->
- PC interface: typing in "Find a material" writes text instead of setting off the game's shortcuts. <!-- PcHud -->

## v0.37.0 - 2026-12-27

### New
- PC interface: Consumables as a menu: allow foods for everyone, an asteroid or one Duplicant. <!-- PcHud -->
- PC interface: Priorities in one window: a level per asteroid, and Duplicants who differ from it. <!-- PcHud -->
- PC interface: Reports in one window: every value of a cycle, its curve over 30, 100 or all cycles, and what made and used it. <!-- PcHud -->
- PC interface: Research in one window: search by building or recipe, see what each research unlocks, reorder the queue. <!-- PcHud -->
- PC interface: Schedule in one window: paint the hours by dragging, drag Duplicants from one schedule to another. <!-- PcHud -->
- PC interface: what you select opens in one card beside the column, with its settings, errands and details. <!-- PcHud -->
- PC interface: Skills in one window: who has points first, the skills as a tree, hats and boosters. <!-- PcHud -->

## v0.36.0 - 2026-12-24

### New
- Open Printables from the alert (off by default): clicking "New Printables are available" opens the window where you pick one, without moving the camera. <!-- OpenPrintables -->

### Changed
- Material finder: also lists the materials found in the ground and lying loose, such as Algae. Pick one nothing is built with to light up where it lies; Next goes from patch to patch. <!-- MaterialFinder -->

### Fixed
- PC interface: materials you do not have enough of are greyed, with a red "No stock" or "Only 50 kg" band. You can still pick them with Plan without materials. <!-- PcHud -->
- With True Tiles, a tile built over a mesh or airflow tile now joins the tiles of the same material around it once it is finished. <!-- ReplacementTileJoins -->

## v0.35.0 - 2026-12-23

### New
- Blueprints: Edit opens the blueprint in a room of its own, where you can move, remove and build parts and change materials and settings while your colony waits. Without Spaced Out, Edit still only removes parts. <!-- Blueprints -->

## v0.34.0 - 2026-12-23

### New
- Blueprints: Edit a blueprint without touching your colony. Drag over the parts you don't want, undo, then save it or save a copy; a new capture opens there first, before you name it. <!-- Blueprints -->

### Fixed
- Blueprints: the Capture tool shows a blueprint on the cell under the mouse instead of the dig shovel. <!-- Blueprints -->
- Blueprints: a building that takes a kind of material, such as the Deodorizer, now names it instead of showing "Unknown material". <!-- Blueprints -->

## v0.33.1 - 2026-12-23

### Fixed
- Hide alerts: hiding a schedule's alert ("Downtime!", "Work!") now silences its chime too. <!-- HideAlerts -->
- Compact hover card: clicking the same spot again goes down the card row by row, then back to the top, instead of jumping between rows. <!-- DebrisCard -->
- Tiles built over other tiles: the tiles beside the order, and the old tile under it, no longer keep their end frames, so the whole row joins. <!-- ReplacementTileJoins -->

## v0.33.0 - 2026-12-23

### New
- Quiet daily report: no more "Cycle N report ready" alert every cycle, nor its mark on Reports (PC interface) and Screens (Deck). <!-- QuietDailyReport -->

### Changed
- PC interface: the Needs tab is gone from the right column; the alerts at the top left and the marks on the asteroids already warn of the same problems. <!-- PcHud -->
- PC interface: the window of an overlay opens at the top right, beside the resources, instead of in the middle of the screen. <!-- PcHud -->
- Schedule: the "i" of each shift button stands after its checkbox. <!-- GymSchedule -->

### Fixed
- PC interface: "show" beside the number of hidden alerts no longer touches the dot. <!-- PcHud -->
- PC interface: "Missing resources" names only the materials you are short of, not everything the building takes. <!-- PcHud -->
- PC interface: the Plants tab counts a tree once, no longer listing its branches as a second plant. <!-- PcHud -->

## v0.32.0 - 2026-12-23

### New
- Quiet skill points: opening a Duplicant's skill tree silences the notices about their unspent skill points (Printing Pod, Skills button, PC interface) until they earn another. <!-- QuietSkillPoints -->

## v0.31.0 - 2026-12-22

### New
- PC interface: pin the critters and plants you want to watch; pins are saved with the colony, per asteroid. <!-- PcHud -->

### Changed
- PC interface: an alert raised only once no longer shows a "1". <!-- PcHud -->
- PC interface: Blueprints is a button like the other tools, and the tools leave no empty space. <!-- PcHud -->
- PC interface: a category's buildings are sorted into the game's groups, such as Ladders, Tiles and Doors. <!-- PcHud -->
- PC interface: picking a building closes the building list and puts the building's card in its place; click the category to get the list back. <!-- PcHud -->
- PC interface: Resources, Critters and Plants are separate tabs that work the same way: each shows what you pinned, and "See all" opens the full list with a filter and a sort by name or amount. <!-- PcHud -->
- PC interface: the Copy button shows a tile in the material it was copied from, tile texture mods included. <!-- PcHud -->
- PC interface: the unexplained arrow before the last overlays and building categories is gone, with their Shift and Caps Lock keys; the tooltips still name them. <!-- PcHud -->
- PC interface: sort buttons, filters and the search field are rounded rectangles instead of ovals. <!-- PcHud -->
- The Randomise Looks tool is now stable: its option is in the Buildings tab instead of Alpha. <!-- RandomLooks -->
- Schedule: every shift button has an "i" that says what the shift is for, and the long Exercise tooltip is gone. <!-- GymSchedule -->

### Fixed
- Debug buildings such as the Dev Generator appear in the PC interface and the Steam Deck build wheel when sandbox and debug mode are on. <!-- PcHud+SteamDeck -->
- The Debug button beside Sandbox no longer appears twice in a colony loaded with sandbox unlocked. <!-- SandboxDebug -->
- Schedule: the Exercise button is purple, like its shifts in the timeline. <!-- GymSchedule -->
- PC interface: alerts have their hide and dismiss buttons again, shown when the mouse is over the row. <!-- PcHud -->
- PC interface: the details panel and its options stand above the tools instead of being covered by them. <!-- PcHud -->
- Turning the PC interface off during a game puts the game's build categories back in their places. <!-- PcHud -->
- PC interface: sandbox tools have their own row above the tools, and their settings, the tool filter and the All Resources window no longer end up under other panels. <!-- PcHud -->
- PC interface: tooltips of the buttons at the bottom of the screen open above them and are no longer cut. <!-- PcHud -->

## v0.30.0 - 2026-12-22

### New
- Dozens of new settings across the mod, all starting at what the mod did before: how strong each building rework is, room and Gym bonuses, how illness and ties between Duplicants work, comets and eclipses, rocket notices, label and name sizes, wheel timing and alerts on the Steam Deck, and more.

### Changed
- Building reworks is now a tab in the options, with one card per building, named after it, and no main switch. It also holds the options that change how one building works: Deodorizers on walls and ceilings, Remote work rework, Athletic Manual Generator, Piped Soda Fountain, Piped Super Computer, suit dock and Sweepy's Dock outputs, and the Incubator lullaby signal. What you had on or off stays as it was.
- Options window: settings are grouped in sections, one line each, and a setting that depends on another sits under it. Every card has its own Reset to defaults button, and a changed setting has a button that puts it back.

### Fixed
- Options window: sliders for whole numbers move in their intended steps.

## v0.29.0 - 2026-12-21

### New
- Building reworks (Alpha, off by default): nine rarely used buildings get a job of their own, each with its own switch: Algae Terrarium, Ice-E Fan, Algae Distiller, Hydrofan, Ore Scrubber, Incubator, and with Spaced Out the Sublimation Station, Steam Engine and Radiation Lamp. <!-- BuildingReworksTerrarium+BuildingReworksIceFan+BuildingReworksDistiller+BuildingReworksHydrofan+BuildingReworksOreScrubber+BuildingReworksIncubator+BuildingReworksSublimation+BuildingReworksSteamEngine+BuildingReworksRadiationLamp -->

## v0.28.1 - 2026-12-21

### Fixed
- Duplicant search (Beta) starts off for everyone, not only for new players. If you already started the game with v0.28.0, it may be on: turn it off in the Beta tab if you don't want it. <!-- DuplicantListSearch default -->

## v0.28.0 - 2026-12-21

### New
- Duplicant search (off by default for new players): a search field above the lists of Duplicants and robots in the door permission, building assignment and rocket crew screens. <!-- DuplicantListSearch -->
- Features still in testing are marked Beta or Alpha and listed in their own tabs of the options window; they start off for new players.
- Instant door control (off by default): door settings, and optionally the enable/disable button, take effect at once with no Duplicant errand. <!-- InstantDoorControl -->
- Each feature in the options window has a small "i" button showing what the base game does there, and sliders mark the base-game value.
- Rocket hatch access (Spaced Out, off by default): choose who may board or leave each rocket, from the door permissions screen on its habitat module or its inner door. <!-- RocketHatchAccess -->

### Changed
- Your option values no longer change when an update changes a default: the options file keeps every value you have.

### Fixed
- The Geysers and Pip planting overlays appear and go at once when their option is turned on or off in game, instead of at the next load. <!-- GeyserOverlay+PipPlantOverlay -->

## v0.27.0 - 2026-12-21

### New
- Achievement tracker: an option (off by default) to have a small panel drop from the top of the screen when the colony earns an achievement or can no longer earn one; click it to open the tracker on that achievement. <!-- AchievementTrackerToast -->
- A Randomise Looks tool (option, off by default): drag over an area and every building in it gets a random look you can use; connected drywall, mouldings, farm tiles and wires change as one, and the last drag can be undone. <!-- RandomLooks -->

### Changed
- PC interface: Copy (B) works right after loading a colony, with the last building you took this session. <!-- PcHud -->

## v0.26.0 - 2026-12-20

### New
- A new colony interface for mouse and keyboard (option "PC interface", off by default): glass panels in four themes with four tints each, a search-first build bar, a card for the building in hand with its materials and their stats, pinned resources with a per-cycle rate, and tame and wild critters and plants side by side. <!-- PcHud -->
- Research queue: drag rows in the Queue box, or use their up and to-the-top buttons, to change the research order; what a research needs moves along with it. <!-- ResearchQueue -->

### Changed
- Athletic Manual Generator, Buildable Neural Vacillator and Storage capacity are now on by default, and Darkness is lighter by default (50 %). <!-- AthleticGenerator+BuildableVacillator+StorageCapacity+DarknessStrength default -->

### Fixed
- Extra Duplicants: buns and updos (Isadora, Mei, Mochi, Ingmar, Lulu) no longer stick out above a hat seen from the front, in the colony and in story trait pictures. <!-- ExtraDuplicants -->
- Extra Duplicants hairstyles no longer show a thin line between the top of the hair and the rest of it. <!-- ExtraDuplicants -->
- Extra Duplicants with face 5 (such as Mei) no longer grow a beard while eating, and their hair now lights up with the rest of them when selected or hovered. <!-- ExtraDuplicants -->
- Research queue: a Duplicant no longer stands frozen at a research station when one queued research finishes and the next begins. <!-- ResearchQueue -->

## v0.25.0 - 2026-12-19

### New
- A Filter panel in the options screen lists features by label (On, Switched on, Changed, Changes balance...); each feature has a Reset to defaults for its settings.

### Changed
- Option descriptions are rewritten: one sentence, then a few points.
- Settings you left at their default now follow it when an update changes the default; values you chose yourself stay.
- The options screen labels a feature "Turned on by you" or "Turned off by you" when you changed its on/off from the default, and "Settings changed" only when one of its settings differs.

## v0.24.0 - 2026-12-19

### New
- The Room Overlay gives each room its own shade unless it is an upgrade of another: a Kitchen or Pantry no longer shares the Mess Hall's colour. <!-- RoomSeriesColours -->

### Changed
- The Research screen lists the research queue at the top of its side panel, in order, with points and the one being researched marked; click an entry to find it in the tree. The preset filters fold into a Presets button, and the zoom buttons match the top bar. <!-- ResearchQueue -->

### Fixed
- A Duplicant's hair no longer covers their hat on the first, paused frame after loading a colony. <!-- ExtraDuplicants -->
- The Holiday Tree has its picture in the build menu again, instead of a question mark. <!-- HolidayDecorations -->
- The top trim of tiles being built over other tiles now joins the tiles beside them too. <!-- ReplacementTileJoins -->

## v0.23.4 - 2026-12-18

### Fixed
- A tile being built over another tile (a mesh, airflow or insulated tile) now joins the tiles of its kind beside it while it is built, instead of drawing as a lone framed block. <!-- ReplacementTileJoins -->

## v0.23.3 - 2026-12-18

### Changed
- The hover card is now one compact window without an overlay: a row per thing under the cursor, saying what it is, with its values in columns, and the selected thing's full card beside it. Critters and debris of one kind share a row. <!-- DebrisCard -->

### Fixed
- Darkness now shows when the game starts with it on; before, it only appeared after turning the option off and on again. <!-- Darkness -->
- Extra Duplicants hairstyles show whole in event pictures, such as the first click on a teleporter. <!-- ExtraDuplicants -->
- Extra Duplicants: the skills screen (both portraits) and the assignment lists of beds and other buildings show the whole hairstyle too. <!-- ExtraDuplicants -->
- Hide alerts: on a message, the hide button sits before the game's ×, so the ×'s tooltip no longer covers it. <!-- HideAlerts -->

## v0.23.2 - 2026-12-18

### Changed
- Material finder: the Find Material button on buildings and loose materials is gone; the picker in the Materials overlay does the job. <!-- MaterialFinder -->

### Fixed
- Extra Duplicants: hairstyles stay whole while eating, sleeping and in other poses that use the always-shown hair (no more cut hair or stray "beard"), and Duplicant portraits (schedule, vitals) show the whole hairstyle. <!-- ExtraDuplicants -->
- Space: with a sun, the start's neighbouring asteroids keep to their own climate (a hot one no longer follows a cold start to the edge of the map); the "against its climate" warning is gone. <!-- SpaceSun -->

## v0.23.1 - 2026-12-17

### Changed
- New colony: the geysers card shows the total, then Mandatory, Forced and Random sections; each geyser you force takes a random one's place. <!-- ClusterSetup -->
- New colony: the plain mouse wheel over the starmap zooms it (Alt is no longer needed); dragging the zoomed map shows the closed hand; the start's gold hexagon is drawn under the asteroid. <!-- ClusterSetup -->

### Fixed
- New colony: with a large count, the Points of interest tab says "POIs" so the number stays inside it. <!-- ClusterSetup -->

## v0.23.0 - 2026-12-17

### New
- New colony: the starmap zooms (buttons bottom left, or Alt + mouse wheel; drag to pan), and the starting asteroid is always marked, with an arrow pointing to it when it is out of view. <!-- ClusterSetup -->

### Changed
- New colony: geysers you add are placed before the asteroid's likely and random geysers, so they get the room first. <!-- ClusterSetup -->

### Fixed
- New colony: with a sun, the starting asteroid's nearby asteroids (rocket and teleporter destinations) stay near it, also when its light moves it; no asteroid is placed right beside another. <!-- ClusterSetup -->

## v0.22.1 - 2026-12-17

### Fixed
- New colony: a starmap size set just before swapping the starting asteroid is no longer lost. <!-- ClusterSetup -->

## v0.22.0 - 2026-12-17

### New
- Duplicant customiser: a dice by the portrait gives the Duplicant a new look (another personality) and keeps its stats, traits and interests. <!-- DupeGeneration -->

### Changed
- New colony: the geysers page shows each geyser as a picture, in three parts: certain, likely (the pool the asteroid draws from) and any type. <!-- ClusterSetup -->
- New colony: swapping the starting asteroid keeps the starmap radius and the numbers of asteroids and points of interest, around a new random set. <!-- ClusterSetup -->

### Fixed
- New colony: the Polluted Brine Vent can be added to an asteroid like the other geysers. <!-- ClusterSetup -->
- New colony: the page that adds a geyser or volcano has a search box (name or what it puts out). <!-- ClusterSetup -->
- New hairstyles show whole again when a Duplicant is knocked out, drowning or out of reach, instead of a stray piece of hair. <!-- ExtraDuplicants -->
- New hairstyles no longer draw over a Duplicant standing in front. <!-- ExtraDuplicants -->
- Extra Duplicants: hovering a Duplicant with one of the new hairstyles highlights its whole hair, not only the head. <!-- ExtraDuplicants -->
- Expanded starmap: with a sun, the starmap opens on your asteroid (revealed around it) instead of on the sun. <!-- SpaceSun -->

## v0.21.1 - 2026-12-17

### Changed
- Expanded starmap: asteroids get a little less light and radiation from the sun, so with a yellow sun they average what the game's own asteroids get; distances from the sun are shown in whole hexes. <!-- SpaceSun -->
- New colony: the sun choices show their effect on both light and radiation, with the starmap's icons. <!-- ClusterSetup -->

## v0.21.0 - 2026-12-17

### New
- New colony: ten base-game biomes (Tundra, Forest, Jungle, Marsh, Ocean, Oily, and with Spaced Out Radioactive, Moo, Swampy, Wasteland) can be remixed into asteroids like the DLC biomes, in New colony and in the game's remix settings. <!-- ClusterSetup -->

### Fixed
- New colony: biome remixes added by other mods always show a name and an icon, and one whose files failed to load can no longer break the window. <!-- ClusterSetup -->
- New colony: clicking a saved preset loads it again, and a loaded or imported preset gives back the same starmap instead of piling its points of interest around the sun. <!-- ClusterSetup -->
- New colony: with Varied sky variety, the extra points of interest no longer come and go with each edit. <!-- ClusterSetup -->

## v0.20.5 - 2026-12-16

### Changed
- Starting Duplicants: every one is worth the same 8 points (a setting), with 2 to 5 traits in all, Basic Swimming included, and any mix of good and bad traits. <!-- DupeGenerationStartPoints -->

## v0.20.4 - 2026-12-16

### Changed
- New colony: no more warning for picking many story traits; any that do not fit on the starting asteroid go to another one. <!-- ClusterSetup -->

## v0.20.3 - 2026-12-16

### Changed
- New colony: the Geothermal Heat Pump, Demolior and Minnow rows use the same check box as the other story traits, also when the cluster already has them. <!-- ClusterSetup -->

## v0.20.2 - 2026-12-16

### Fixed
- Demolior no longer crashes into the colony at once, with an error screen, where the starting asteroid is not the cluster's first asteroid or not at its centre (mini clusters, a moved start): it now heads for the starting asteroid. <!-- ClusterSetup -->
- Too many story traits no longer fail a new colony: a story trait that fits on no asteroid is left out, with a notice. Finding Minnow and the Geothermal Heat Pump go to the teleporter's asteroid when the starting asteroid has no room, then to the nearest asteroid with room. <!-- ClusterSetup -->

## v0.20.1 - 2026-12-16

### Changed
- New colony: Finding Minnow can now always be added: its sites go on the starting asteroid, which gets Reef, Kelp Forest and Abyss biomes if it lacks them. <!-- ClusterSetup -->
- New colony: the Geothermal Heat Pump story trait is always placed on the starting asteroid. <!-- ClusterSetup -->

## v0.20.0 - 2026-12-16

### New
- New "Geysers" overlay (off by default): shows every known geyser, vent and volcano, even still buried, with its kind and whether it is erupting, active or dormant. <!-- GeyserOverlay -->
- New colony: Finding Minnow (Aquatic Planet Pack) can be added as a story trait to any cluster; it needs an asteroid with Reef, Kelp Forest and Abyss biomes. <!-- ClusterSetup -->
- Starting Duplicants are built from 10 points (a setting): 3 to 5 random traits, the rest on their interests, so every card is worth having. <!-- DupeGenerationStartPoints -->

### Changed
- New colony: with the expanded starmap on, a new colony starts with a random sun; pick None on the Space sheet for none. <!-- ClusterSetup -->

### Fixed
- New colony: the sun no longer disappears when you change cluster. <!-- ClusterSetup -->
- New colony: the lists of geysers, points of interest, asteroids and traits are now in alphabetical order. <!-- ClusterSetup -->

## v0.19.1 - 2026-12-15

### Changed
- Mod cleanup is now on by default for new installs. <!-- ModCleanup default -->

### Fixed
- Mod cleanup: the game no longer restarts again and again after a Workshop mod update when Mod Updater is installed. <!-- ModCleanup -->

## v0.19.0 - 2026-12-15

### New
- New colony: the starmap starts blurred and the points of interest unlisted, so the layout is not spoiled; Show starmap reveals it. <!-- ClusterSetup -->

### Changed
- New colony: an asteroid's card says how big it is, which biome it starts in and which biomes surround it. <!-- ClusterSetup -->
- New colony: the starmap shows where the Expanded starmap's derelicts, cryo pods, anomalies, vault, ark and wormholes will be, and the colony gets them there. <!-- ClusterSetup -->

### Fixed
- Turning More rooms off in game now also takes its room types out of the Rooms overlay legend. <!-- MoreRooms -->

## v0.18.1 - 2026-12-15

### Changed
- Dupe Life: bad events (and the pet peeve) now count only against a Duplicant's lifestyle track; their work track grows only from doing work they like. <!-- DupeLife -->
- Turning the Germs world setting off in a running colony now takes effect the next time the colony is loaded, so it can no longer crash the game. <!-- GermDifficulty -->

### Fixed
- Blueprints: the Materials tab shows material names instead of raw link tags. <!-- Blueprints -->
- Blueprints: in the Save dialog the layer chips wrap tidily under their label, and the suggested name is the room captured ("Barracks") or its most common building. <!-- Blueprints -->
- Turning Classic magma on or off in a running colony no longer can crash the game; the change now shows the next time a colony is loaded. <!-- ClassicMagma -->
- Dupe Life: the Colony life screen's Relationships page shows each tie next to the names, without a wide gap. <!-- DupeLife -->
- Dupe Life: Duplicants who spend their days together now become friends, and work in their interests feeds their work track, even when the work is never finished. <!-- DupeLife -->
- Dupe Life: the Game Table's progress bars sit over the two players. <!-- DupeLife -->
- Germs absorbed: the Condition rows show the share of the sickness threshold ("Absorbed Food Poisoning: 35%"), so they stay on one line at large UI scales; the amounts are in the tooltip. <!-- GermsAbsorbed -->
- Dupe Life: portraits in the Life tab no longer draw over the tabs when their row is scrolled out of view. <!-- DupeLife -->
- Dupe Life: the Life tab names a favourite pastime by its building ("Jukebot"), not by its effect. <!-- DupeLife -->
- Dupe Life: hats and helmets in the Life tab's relationship cards no longer cover the Friendship label. <!-- DupeLife -->
- Automation labels: the settings are written above the sensors and gates, no longer over their ports. <!-- LogicLabels -->
- New colony: Space rows that need a star fade out with star None, and say so in their tooltip and help. <!-- ClusterSetup -->
- Dupe Life: the three perk cards are the same width, and percentages read "5%" without a space. <!-- DupeLife -->
- Dupe Life: the perk choice window says plainly when the perk is lost, and counts "1 day" without a plural. <!-- DupeLife -->

## v0.18.0 - 2026-12-15

### New
- Dupe Life (off by default): Duplicants make friends, partners and rivals, follow two Fulfilment tracks with perks, and the colony plans parties and dinners; with a Life tab, a Colony life screen, a shared Comfy Bed and a Game Table. <!-- DupeLife -->
- Spaced Out: all the space additions (the sun, sky events, discoveries, comets, wormholes, schematics and the rest) sit behind one new option, Expanded starmap, off by default. <!-- ExpandedStarmap -->
- Spaced Out with a sun: anomalies to study with a research module, code fragments from the Gravitas space stations, and a hidden Gravitas vault they open. <!-- SpaceDiscoveriesAnomalies+SpaceDiscoveriesVault -->
- Spaced Out with a sun: a Gravitas colony ark on the outer rings holds seeds and eggs of species your cluster lacks. <!-- SpaceArk -->
- A comet now passes through the starmap every 60 to 100 cycles once sky events have started: drill it before it leaves. <!-- SpaceComet -->
- Spaced Out with a sun: derelict Gravitas wrecks of seven kinds and drifting cryo pods to find on the starmap (a working telescope names the signals in its reach), with events, rewards and a sleeper to wake. <!-- SpaceDiscoveries -->
- The starmap has a discovery log in its bottom-left corner: how many discoveries are explored, the nearest unread signal, what each found one still needs, and the bonuses and traits collected; a tap shows a discovery on the map. <!-- SpaceDiscoveries -->
- New small slow fields (lime, fossil, peat, abyssalite), gas anomalies and mixed fields in space, with a Sky variety choice (Vanilla, Varied, Wild) on the New colony Space sheet. <!-- SpaceFields -->
- A telescope now warns of comets ten cycles ahead and shows the coming eclipses and the next solar flare in the planetoid panel. <!-- SpaceForecasts -->
- Spaced Out with a sun: a rocket at the open Temporal Tear can probe it for 5 cycles and come back with Fullerene, Data Banks, space traits and a rare artifact. <!-- ProbeTheTear -->
- Rocket solar panels in flight now make more power near the sun and less at the edge of the starmap (15 to 75 W). <!-- RocketSolarDistance -->
- Spaced Out with a sun: derelicts can hold Gravitas schematics; a found one adds a Gravitas building or rocket module (drillcone, radiation collector, large habitat, Shielded Sleep Pod) to the build menu without research. <!-- SpaceSchematics -->
- Colonies made with a sun get eclipses on a published schedule and solar flares that raise light and radiation for a while. <!-- SkyEvents -->
- New colony (Spaced Out): put a sun on the starmap. Asteroids are placed by climate and get their light and radiation from their distance, and rockets fly around it. <!-- SpaceSun -->
- Spaced Out: six space traits and four colony bonuses, earned only from space discoveries. <!-- SpaceTraits -->
- Spaced Out with a sun: wormholes on the starmap (0-2 pairs on the Space sheet); a rocket flying in comes out at the white hole elsewhere. <!-- Wormholes -->

### Fixed
- A dead Duplicant with a new personality (grave or corpse) no longer breaks a save loaded without the mod. <!-- ExtraDuplicants -->
- Space POI info counts a Gravitas drillcone at its real mining rate. <!-- SpacePoiInfo -->
- Spaced Out: asteroid names on the starmap no longer overlap their light and radiation line, and old discovery pictures no longer stay on the map after a signal is identified. <!-- ExpandedStarmap -->

## v0.17.0 - 2026-12-14

### New
- Four new Duplicants with new hairstyles: Reggie, Petra, Augustin and Jinx. <!-- ExtraDuplicants -->
- The Extra Duplicants have their own faces in the Duplicant catalog and the Duplicant lists. <!-- ExtraDuplicants -->

## v0.16.0 - 2026-12-12

### New
- Germs Absorbed: the status line turns yellow from 75 % of a threshold and says "sick on waking" past it, the Sickness diagnostic counts the Duplicants at risk, and the germ overlay's "Inhaled" line says how soon a Duplicant breathing there would fall sick. <!-- GermsAbsorbed -->
- Research screen: a cross beside the zoom buttons cancels all queued research at once. <!-- ResearchQueue -->

### Changed
- Features standing in for a Workshop mod now step aside when that mod is enabled too, instead of both running at once.
- Steam Deck: hold A or a finger on a switch to flip it, and open Blueprints from the Tools wheel. <!-- SteamDeck -->
- Movable panels (ALT + drag) is gone: the option and its remembered panel positions are no longer used. <!-- DraggableUI -->
- Germs Absorbed: at Default a Duplicant absorbs at most one heavy dose of a germ a cycle, so nobody falls sick sooner than with the game's odds; Food Poisoning is calibrated on a Mush Bar again, so eating them every day makes a Duplicant sick in about 13 cycles; each Duplicant's thresholds vary a little, so a crew no longer falls sick on the same morning. <!-- GermsAbsorbed -->
- Steel Ladder is now off by default; Rotate Buildings needs a restart to turn on, and adds nothing to colonies of players who never turned it on. <!-- SteelLadder+RotateBuildings default -->
- In the Research screen, a click on a technology while research is under way adds it to the research queue: no Shift needed. To research something else first, cancel the current target. <!-- ResearchQueue -->
- In the Skills screen, a click on a skill a Duplicant cannot learn yet adds it to their skill queue, and a click on a queued skill removes it: no Shift needed. <!-- SkillQueue -->
- Rates per second and per cycle: calories now read per cycle only, such as "-1,000 kcal/cycle", without the kcal per second. <!-- UnifiedRates -->

### Fixed
- Auto-complete Vacillator and Teleporter no longer moves the camera or switches asteroid, and the Vacillator's new trait shows as a notification instead of a window. <!-- AutoEject -->
- Automatic suit delivery never fills a suit dock set to Leave Empty, including docks that already stood empty when the option was turned on. <!-- AutoSuitDelivery -->
- When a Duplicant content mod is removed, the affected Duplicants no longer all get the same face: each takes a game Duplicant of the same body type and gender. <!-- HairstyleContent -->
- Steam Deck: with the compact interface off, L3 returns the camera to the Printing Pod again. <!-- SteamDeck -->
- Extra Duplicants: a colony with a dead Extra Duplicant still lying in the world now loads without the mod. <!-- ExtraDuplicants -->
- Germs Absorbed: the dying notification names the Triage Cot, the skin line says germs stop once washed off, and the option's description mentions Internal Contamination and that recovery waits while untreated. <!-- GermsAbsorbed -->
- Replace Power Bridges: deconstructing with only the Wires filter no longer removes Heavi-Watt Joint Plates, so it cannot open holes in walls or floors. <!-- ReplacePowerBridges -->
- Clearer option descriptions: the Steam Deck controls list the current buttons and say which need the compact interface; New colony is shorter; Deconstructable Mini-Pod, Suit dock waste output, Darkness and the zoom-out limit say what they left out.
- Pip Planting Overlay: with a back-wall seed or an aquatic Pip selected, it now shows the back walls and back-wall plots where it can plant. <!-- PipPlantOverlay -->
- Remote work: a Remote Controller linked to a dock on another asteroid no longer keeps working it for free with the option off or the mod removed. <!-- RemoteWork -->
- Rocket Notices: a rocket with a Drillcone whose cargo bays are all full is now reported idle (cargo bays full). <!-- RocketNotices -->
- Small fixes: Rotate Buildings no longer mirrors the Telescope (its sky scan stayed put); Gym Schedule no longer turns hours repainted while it was off back into Exercise; Safe Row Deconstruct re-orders a row when a middle piece is finished first; on Virulent germs a Duplicant still soaked from deep water picks up germs from germy puddles; the loading bar learns each colony's load time, autosaves included. <!-- RotateBuildings+GymSchedule+SafeRowDeconstruct+GermsAbsorbed+LoadingScreen -->
- Suit Trash Output: worn suits and leftovers go to the nearest suit dock that has a rail or pipe, not to a nearer one with nothing connected. <!-- SuitTrashOutput -->

## v0.15.2 - 2026-12-11

### Changed
- Steam Deck: a building that lacks materials (with Plan without materials off) is refused with a sound instead of giving an empty square that places nothing. <!-- SteamDeck -->

## v0.15.1 - 2026-12-11

### Fixed
- Plan without materials: a building none of whose materials are in stock now opens with a discovered material picked and can be placed, instead of giving no build tool. <!-- PlanWithoutMaterials -->

## v0.15.0 - 2026-12-11

### New
- Steam Deck: a tap just beside a button (in the game's windows too) presses that button, for big fingers; the gear and the alerts' × take taps a little around them. <!-- SteamDeck -->

## v0.14.1 - 2026-12-11

### Changed
- Steam Deck: with the column enlarged by a tap, every alert shows its × to dismiss it. <!-- SteamDeck -->
- Steam Deck: tapping Overlays with an overlay on, or Tools with a tool in hand, turns it off as B does. <!-- SteamDeck -->

### Fixed
- Steam Deck: the All resources list scrolls by dragging a finger (or the mouse wheel). <!-- SteamDeck -->

## v0.14.0 - 2026-12-11

### New
- Steam Deck: an input log option, off by default, records presses, touches and controller or mouse switches to a file, to track down touch problems. <!-- SteamDeckInputLog -->

## v0.13.5 - 2026-12-11

### Changed
- Steam Deck: the first tap on the right-hand column enlarges the whole column, not only the alerts. <!-- SteamDeck -->
- Steam Deck: with a wheel open, tapping another corner button opens that one instead of only closing the wheel. <!-- SteamDeck -->
- The pause menu no longer has a Gravitas Toolkit row (the options stay on the Mods screen), and its Deck controls row has the menu's usual colour.

### Fixed
- Steam Deck: B no longer presses the corner buttons or the wheels; only A, a click or a tap does. <!-- SteamDeck -->
- Steam Deck: a touch reaches the button or list under the finger even right after the pad was used, drags included; before, it could be lost. <!-- SteamDeck -->

## v0.13.4 - 2026-12-10

### Changed
- Steam Deck: the top bar is one even dark shade, without lighter boxes behind the time, meters and battery. <!-- SteamDeck -->
- Steam Deck: the asteroid clock sits on a soft dark shade that blends it into the top bar. <!-- SteamDeck -->
- Steam Deck: the pinned resources in the side column are one list you scroll with a finger when they do not all fit. <!-- SteamDeck -->

### Fixed
- Steam Deck: A (or a click) on the top bar's gear, pause or speed buttons now works like a tap. <!-- SteamDeck -->
- Steam Deck: a finger tap works again after the pad was used; before, taps could stay ignored until the trackpad moved. <!-- SteamDeck -->
- Steam Deck: holding View speeds up from the current speed instead of dropping to speed 1 first. <!-- SteamDeck -->

## v0.13.3 - 2026-12-10

### Changed
- Steam Deck: the Menu marker at the top right has a bigger gear with the Menu button as a small key on its corner, and the View button is a small key on the pause button instead of a button of its own, like the corner tiles' buttons. <!-- SteamDeck -->
- Steam Deck: the three speed buttons in the top bar have matching icons. <!-- SteamDeck -->

## v0.13.2 - 2026-12-10

### Changed
- Steam Deck: the colony panel's content is now in the side column: diagnostics that need attention show under the alerts, every pin that fits is listed, and a "+ Pin resources" row opens the list to pin more; L2 with nothing selected no longer opens a panel. <!-- SteamDeck -->

### Fixed
- Steam Deck: the Pin entry of the Actions wheel shows its pin icon again. <!-- SteamDeck -->

## v0.13.1 - 2026-12-10

### Changed
- Steam Deck: R2 is now the overlays button (tap: last overlay, hold: overlays wheel) and R4 only rotates; Options left the Screens wheel, since Menu opens it, and a gear with the Menu button sits at the top right of the top bar. <!-- SteamDeck -->
- Queue for wash stations: the Enable Queue button is on every wash station, and the option now only sets whether newly built stations start with it on (off by default, as in the base game); the Manual/Always mode is gone. <!-- QueueForSinks+QueueForSinksMode -->

### Fixed
- Steam Deck: the enlarged alerts list goes back to its normal size as soon as you tap anywhere else. <!-- SteamDeck -->

## v0.13.0 - 2026-12-10

### New
- On Virulent germs, a notification names a Duplicant who is dying of an untreated illness, and turns into an alarm in its last cycle. <!-- GermsAbsorbed -->

### Changed
- All skins unlocks base game skins only; skins from DLCs and cosmetic packs are never unlocked by it. <!-- AllSkins -->
- Several features that change balance or add content now start off, and Plan without materials and Deconstruct rows from the far end start on; options already saved keep their values.
- Options screen: features and settings for a DLC the game or the colony does not use are greyed, the Prehistoric and Aquatic Planet Packs are named, and typing a chip's name in the search box lists the features that carry it.
- Options screen: a new "Adds content" chip, and the "Changes balance" chip on more features (Steel Ladder, Exercise shifts, Piped Soda Fountain, Holiday decorations, Auto-Sweepers carry bottles).
- The skill queue waits until a Duplicant's morale can take the next skill, so queued skills no longer cause stress (option "Skill queue: wait for morale"). <!-- SkillQueueWaitForMorale -->

### Fixed
- Duplicants queueing for a wash station now take turns in the order they arrived, and stop waiting at once when the station breaks or runs out of water. <!-- QueueForSinks -->
- The space point of interest panel now counts rockets drilling there: it shows what they take per cycle and the time until full, or until empty when they take more than comes back. <!-- SpacePoiInfo -->

## v0.12.0 - 2026-12-10

### New
- Steam Deck: L3 opens a places overview, a grid of your stored camera places with a picture of each: the stick or D-pad picks one, A goes there, Y stores the current view, X removes one. It replaces the places row of the colony panel. <!-- SteamDeck -->

## v0.11.0 - 2026-12-10

### New
- Steam Deck: the battery in the top bar has a hover window like the other meters: level, charging state, power drawn and time left or to full. <!-- SteamDeck -->

### Changed
- Steam Deck: a full battery on mains shows a plug instead of the charging bolt, without the percentage. <!-- SteamDeck -->
- Steam Deck: a tap in the world closes what is open (screens, tutorial windows, the selection) and selects nothing, as on touch screens; A works as before. <!-- SteamDeck -->

### Fixed
- Steam Deck: the first tap or click on the column's alerts enlarges them instead of opening the alert. <!-- SteamDeck -->
- Steam Deck: the thin diagonal line by the asteroid clock is gone for good (the turning disc is drawn inside a round window). <!-- SteamDeck -->

## v0.10.1 - 2026-12-10

### Fixed
- Steam Deck: a tap on the column's alerts enlarges them even when Steam passes the touch as a mouse click; a tap on the slim alert counts shows the alerts already enlarged. <!-- SteamDeck -->

## v0.10.0 - 2026-12-10

### New
- Steam Deck: a finger's first tap on the column's alerts enlarges them for a few seconds so the rows fit a finger; taps then act. Cursor clicks act at once. <!-- SteamDeck -->

### Changed
- Steam Deck: one × on a column alert takes it off as a swipe does (dismissed, or hidden when it would come straight back). <!-- SteamDeck -->
- Steam Deck: touching Build, Overlays or Tools does what the button does (tap: its tap, hold: its wheel), and the three buttons are bigger. <!-- SteamDeck -->
- Steam Deck: the Screens button moves from the top-right corner to the bottom-left, beside Build, at the same size as the other corner buttons. <!-- SteamDeck -->
- Steam Deck: the Screens wheel spaces its screens evenly, Duplicant screens side by side, with no empty stretch. <!-- SteamDeck -->
- Steam Deck: the top bar is taller, with bigger pause and speed buttons for a finger, and its background fades out toward the right. <!-- SteamDeck -->

### Fixed
- Steam Deck: after dismissing or hiding an alert with the cursor, the next alert moving into its place shows its icons at once, so you can click again without moving. <!-- SteamDeck -->
- Steam Deck: the thin diagonal line beside the asteroid clock is gone (the night shadow is kept inside the asteroid). <!-- SteamDeck -->

## v0.9.3 - 2026-12-10

### Changed
- Steam Deck: swipe an alert in the column to take it off (alerts that stay up while their cause lasts are hidden, the others dismissed); with the cursor over a row, bare hide and dismiss icons replace the long press. <!-- SteamDeck -->

## v0.9.2 - 2026-12-10

### Changed
- Steam Deck: no alerts menu any more. Long-press an alert in the column to hide or dismiss it; "+n more" lists every alert in place; "N hidden" lists the hidden kinds, long-press one to show it again. <!-- SteamDeck -->

## v0.9.1 - 2026-12-10

### Fixed
- Steam Deck: the Tools wheel ends with Sandbox mode and Debug mode switches, when the game allows them. <!-- SteamDeck -->

## v0.9.0 - 2026-12-09

### New
- Hide alerts: dismiss any alert, or hide a kind of alert for good and bring it back from the "hidden" list; on the Steam Deck, Y and hold Y in the Alerts list. Replaces "Hide the Long Commutes alert" (Long Commutes stays hidden). <!-- HideAlerts+NoLongCommutes -->

### Changed
- Steam Deck: View in the top bar is drawn like the speed buttons; with Hide alerts, the column always has an "All alerts" row. <!-- SteamDeck -->

### Fixed
- Steam Deck: the cycle on the asteroid clock no longer draws as a stray diagonal bar, and touching the clock no longer pauses the game. <!-- SteamDeck -->

## v0.8.10 - 2026-12-09

### Changed
- Steam Deck: the cycle number is written on the asteroid clock, as in the base game. <!-- SteamDeck -->
- Steam Deck: holding View climbs from speed 1 to 2 to 3 and stays there; the stick clicks no longer pause or change speed. <!-- SteamDeck -->

## v0.8.9 - 2026-12-09

### Changed
- Steam Deck: the battery sits next to the clock, drawn more cleanly, and turns green with a lightning bolt while plugged in. <!-- SteamDeck -->
- Steam Deck: with a building in hand, a tap of A places one; only A held while moving draws a line. <!-- SteamDeck -->
- Steam Deck: the column always shows the asteroid (with its warning dot), and hides the pins plate until something is pinned. <!-- SteamDeck -->

### Fixed
- Steam Deck: after moving through the colony panel with the D-pad, A acts on the highlighted row even when the cursor was left in the world. <!-- SteamDeck -->
- Steam Deck: in sandbox mode the Tools wheel lists the sandbox tools. <!-- SteamDeck -->

## v0.8.8 - 2026-12-09

### Fixed
- Workshop updates no longer install the previous version when Steam is still downloading the new one at that moment. <!-- ModCleanup -->

## v0.8.7 - 2026-12-09

### Changed
- Steam Deck: the right column now stays up. It shows every asteroid (tap one to go there), the most urgent alerts and the pins, and turns slim beside the details panel while something is selected. The alerts left the top bar, and the Screens button moved to its right end. <!-- SteamDeck -->
- Steam Deck: button glyphs are no longer underlined, and the D-pad is drawn as a plain cross. <!-- SteamDeck -->

## v0.8.6 - 2026-12-09

### Changed
- Steam Deck: selecting a building makes it the Build button's building; a Y tap then builds the same, with the same materials. <!-- SteamDeck -->

### Fixed
- Steam Deck: the clock's marker is centred over the disc. <!-- SteamDeck -->

## v0.8.5 - 2026-12-09

### Fixed
- Steam Deck: the clock's red marker sits on the rim again, and the Cycle label no longer overlaps the cycle number. <!-- SteamDeck -->
- Steam Deck: the sticks and buttons work again with the mod's controller layout (since 0.8.4 only the touch screen did). <!-- SteamDeck -->
- Workshop updates no longer switch the mod off when Steam briefly loses track of it. <!-- ModCleanup -->

## v0.8.4 - 2026-12-08

### Changed
- Steam Deck: the alerts list shows Red Alert only while it is on; Red Alert and the alerts list are also in the Screens wheel (hold the D-pad), and a touch on an alert goes to it at once. <!-- SteamDeck -->
- Steam Deck: holding L1 or R1 now keeps zooming until released; a tap is still one step (or the material or filter step while placing). <!-- SteamDeck -->
- Steam Deck: the top bar's cycle shows a bigger clock like the game's own, so day, night and the time of day read at a glance. <!-- SteamDeck -->
- Steam Deck: the material card shows every material the building can be made of, with its stock, like the game's own selector; touch one to pick it. Its ranks now count those materials. <!-- SteamDeck -->
- Steam Deck: after an L4 copy the Build button shows the copied building, and the material card says when it still needs research instead of a blank material. <!-- SteamDeck -->
- On the Steam Deck, L2 opens the Actions wheel and R2 copies a building: the mod now brings its own controller layout (L4 and R5 still work). <!-- SteamDeck -->
- Steam Deck: hold View to step the speed 1, 2, 3 (tap still pauses); the top bar draws the game's own speed icons and no longer names L3 or R3. <!-- SteamDeck -->
- Steam Deck: the small graphs beside stress and calories in the top bar are gone. <!-- SteamDeck -->
- Steam Deck: releasing a held wheel button (Y, X, R4, R5, D-pad) no longer picks; the wheel stays open, A picks and B closes. <!-- SteamDeck -->

### Fixed
- Steam Deck: the cursor no longer freezes while the alerts list, the colony panel or Settings focus is open; the stick and trackpad move it, A over a list acts on the row under it, and A elsewhere clicks there and closes the list. <!-- SteamDeck -->
- Steam Deck: B closes the game's tutorial and message windows. <!-- SteamDeck -->

## v0.8.3 - 2026-12-08

### Changed
- Steam Deck: the battery meter turns amber, then red, when low, and shows a bolt while charging. <!-- SteamDeck -->
- Steam Deck: Build, Overlays and Tools sit in the screen corners and show the last building, overlay and tool used; the game's floating Copy button is hidden. <!-- SteamDeck -->
- Steam Deck: the Diagnostics page lists what needs attention first, with the reason and the value; fine diagnostics are quiet grey and never visible ones fold away. Y (or a tap on its glyph) changes a display setting. <!-- SteamDeck -->
- Steam Deck: every wheel aims with either stick, and the camera no longer pans while a wheel is open. <!-- SteamDeck -->
- Steam Deck: the wheels are laid out evenly with clear names and no button marks on the slots, and they stay inside the screen. <!-- SteamDeck -->
- Steam Deck: the Tools and Overlays wheels take any number of favourites. <!-- SteamDeck -->
- Steam Deck: the Build wheel names every building and greys out those that cannot be built, saying why. <!-- SteamDeck -->
- Steam Deck: the Actions wheel leaves the cursor free: the left stick moves it and the wheel follows, the right stick aims. <!-- SteamDeck -->
- The Sweep filter panel is dark like the game's own filters, and on the Steam Deck it no longer covers the corner buttons or the priority bar. <!-- SweepByType -->
- Lists in the New colony, Duplicant customiser and Blueprints windows light up their rows on hover in the same colour. <!-- ClusterSetup+DupeGeneration+Blueprints -->
- Captions in the New colony and Blueprints windows are no longer all capitals; a Duplicant trait or interest filter that matches nothing says so; long texts cut short in New colony show in full on hover, and pinned achievement lines wrap instead of being cut. <!-- ClusterSetup+Blueprints+DupeGeneration+AchievementTracker -->

### Fixed
- Steam Deck: element names in the Actions wheel no longer show raw link tags. <!-- SteamDeck -->
- Steam Deck: the tool chip under the cursor stays readable over the asteroid column, and the corner buttons stay in the corners at any interface scale. <!-- SteamDeck -->
- Steam Deck: the colony panel no longer shows raw link code in diagnostic names, and long names and messages wrap instead of being cut short. <!-- SteamDeck -->
- The New colony window shows geyser temperatures, and the Steam Deck resource column shows masses, in the units chosen in the game options. <!-- ClusterSetup+SteamDeck -->

## v0.8.2 - 2026-12-08

### Changed
- Steam Deck: Build is on Y (tap: the last building, hold: the Build wheel, Y again in it: search) and the Cancel tool on L5. <!-- SteamDeck -->

### Fixed
- Steam Deck: text fields in the mod's windows (preset names, filters, searches) open the on-screen keyboard. <!-- SteamDeck -->
- Steam Deck: on the main menu, a notice another mod shows at start (such as "a mod was updated") now takes A and the D-pad, so its OK button works. <!-- SteamDeck -->
- Steam Deck: buttons no longer stop responding to A after some clicks with the sticks (it took a touch on the screen to get them back). <!-- SteamDeck -->
- The New colony geyser list no longer shows the Niobium Volcano twice. <!-- ClusterSetup -->
- Steam Deck: the wheels' highlight follows the stick at once instead of trailing it, and the aimed slot shows by its wedge alone, without a ring. <!-- SteamDeck -->

## v0.8.1 - 2026-12-08

### Fixed
- Steam Deck: in the New colony window the first D-pad press lands on the first button wherever the cursor is, and the button it lands on shows its tooltip (what a cluster is, in the starting asteroid picker). <!-- SteamDeck -->
- New colony: the whole Northern lights row switches it, not only the small switch, which was hard to hit on a Steam Deck. <!-- ClusterSetup -->
- New colony: the Northern lights switch's tooltip no longer reads as if the asteroid fixed it to off; it can be switched per asteroid. <!-- ClusterSetup -->

## v0.8.0 - 2026-12-08

### New
- Steam Deck: in the New colony window B goes back (hold to close), the D-pad moves between buttons, L1 / R1 switch asteroid cards or step sliders, Y rerolls and X undoes. <!-- SteamDeck -->

## v0.7.0 - 2026-12-08

### New
- Steam Deck: the right stick scrolls the list under the cursor in any window, the New colony window included. <!-- SteamDeck -->

## v0.6.1 - 2026-12-08

### Fixed
- New colony: the Skewed Asteroid's volcanoes and a few other geysers show their real name and icon in the geyser list. <!-- ClusterSetup -->

## v0.6.0 - 2026-12-07

### New
- Steam Deck: R5 opens the Actions of what is selected (priority, its buttons, Next, Rename, Codex, Pin), the D-pad walks its settings, and L4 copies a building (held: Copy Settings). <!-- SteamDeck -->
- Steam Deck: the Build wheel on L5 shows every category with its name and each category as a ring; Y searches buildings by name, L1 / R1 set the construction priority, and an L5 tap gives the last building at once. <!-- SteamDeck -->
- Steam Deck: a compact colony interface (one bar across the top, three corner buttons, a column of diagnostics and pins), a colony panel on R5, an alerts list on a View hold, and a Deck controls page in the pause menu. <!-- SteamDeck -->
- Steam Deck: with a building or a tool in hand the D-pad steps one cell, A then A draws a line or a box, L1 / R1 change the material or the tool's filter, and a chip under the ghost says why a spot is refused. <!-- SteamDeck -->
- Steam Deck: with a building in hand, a card shows the material's stock and the values that matter for that building, ranked among its materials, with a line's cost; L1 / R1 change the material. <!-- SteamDeck -->
- Steam Deck: the overlays and tools wheels show your favourites (Y marks one, "All" shows every one), name every slot, and do the last overlay or tool when released in the centre; L1 / R1 step Temperature's modes or the tools' priority up to Top Priority. <!-- SteamDeck -->

### Fixed
- Steam Deck: at the Deck interface size the Resources and Diagnostics "See all" windows end above the tool buttons instead of running under them. <!-- SteamDeck -->
- Steam Deck: holding a button no longer opens a wheel over the pause menu, a dialog or the mod's options; over a management screen only the D-pad's screens wheel opens. <!-- SteamDeck -->

## v0.5.0 - 2026-12-05

### New
- Steam Deck: a main menu for thumbs and the D-pad, with a big Resume card, large New Game and Load Game buttons and small tiles for the rest. <!-- SteamDeckMainMenu -->

### Fixed
- With the Bionic Booster Pack, the Database opens again with More Rooms on: its list was empty because the Service Bay's room category had no name. <!-- MoreRooms -->
- On a Steam Deck, Duplicant selection keeps the game's size so Embark shows, and wide windows (Priorities, Schedule, Consumables, Load) shrink to fit the screen. <!-- SteamDeck -->
- Mod cleanup no longer switches off a running Workshop mod when Steam briefly says you are not subscribed (it happened on the Steam Deck while the account was in use on another computer). <!-- ModCleanup -->
- Mod cleanup: a Workshop mod (any of them) no longer comes back switched off after an update, when Steam or Mod Updater deleted the update's file before the game restarted. <!-- ModCleanup -->
- The Gravitas Toolkit options window opened from the pause menu now shows in front of it instead of behind it.

## v0.4.2 - 2026-12-04

### Fixed
- Steam Deck: the button bar no longer covers the Duplicant pick, the pause menu or other dialogs, and shows each button's own glyph instead of A for all of them. <!-- SteamDeck -->
- The new Duplicants' faces match their gender the way the game's own do: women have the game's female eyes, and long-haired Rory, Ayo, Wren and Sunny are now women. <!-- ExtraDuplicants -->

## v0.4.1 - 2026-12-04

### Fixed
- Mod cleanup: a Workshop mod update no longer leaves the game asking for a restart at every start, or switching the mod off, when Steam renamed the mod's file. <!-- ModCleanup -->

## v0.4.0 - 2026-12-03

### New
- Critters fall through doors set to Open, no longer walk onto them, and no longer cling under them. <!-- CrittersFallThroughOpenDoors -->
- Discord status (off by default): show your colony, cycle, Duplicants and time played in Discord. <!-- DiscordStatus -->
- New Ration Boxes start with only the foods that never spoil ticked, and new Refrigerators with only the foods that spoil. <!-- FoodStorageDefaults -->
- The options window can show all features or only those on, off or edited, with a count on each button, and remembers your choice. The "Changed from default" tab is now the Edited button.
- Build a wire bridge or joint plate over another to replace it, and a tile over a joint plate. <!-- ReplacePowerBridges -->
- Spaced Out: a quiet notice when a rocket arrives in space and when it has nothing left to collect. <!-- RocketNotices -->
- Better Hospital, Kitchen and Greenhouse: Triage Cots in a Hospital heal faster and its doctors work faster, Kitchen cooking stations work faster, and Farm Station fertilizer lasts longer in a Greenhouse. <!-- MoreRoomsHospitalBonus+MoreRoomsKitchenBonus+MoreRoomsGreenhouseBonus -->

### Changed
- Drywall that hides pipes no longer hides Sticker Bombs, food splats, sleeping Plug Slugs or the launch pad tower. <!-- DrywallHidesPipes -->

### Fixed
- Buildable Wood Pile now steps aside when the Wood Pile Reconstructible mod is enabled. <!-- BuildableWoodPile -->

## v0.3.0 - 2026-12-03

### New
- New colony: sliders over the starmap for its size, the number of asteroids and the number of points of interest, with Default and one Apply; a larger starmap brings more asteroids and points of interest at the game's own density, up to 30 asteroids (a mod option) and 200 points of interest; the toolbar shows the starting asteroid, the story traits and the content packs that are on, and a Reroll for everything around the start; points of interest listed beside the asteroids; presets you can save, copy as a code, import and share as files. <!-- ClusterSetup -->

### Fixed
- New colony: a new set of asteroids, a reroll or a removal keeps the teleporter on an asteroid that has room for it, so "Teleporter may not fit" no longer appears for no reason. <!-- ClusterSetup -->

## v0.2.0 - 2026-12-03

### New
- Holiday decorations (option, on by default): from 1 December to 6 January, build a Holiday Tree where Duplicants gather to chat, give a Comfy Bed the gingerbread house skin and a Ceiling Light the bauble skin, and let artists carve snowmen in Ice Sculptures. <!-- HolidayDecorations -->

## v0.1.2 - 2026-12-02

### Fixed
- Extra Duplicants show their whole hairstyle on the Printing Pod and new-colony cards. <!-- ExtraDuplicants -->

## v0.1.1 - 2026-12-02

### Fixed
- The main menu no longer shows Extra Duplicants with half their hair. <!-- ExtraDuplicants -->

## v0.1.0 - 2026-12-02

First versioned test build on the Workshop (Private), from commit 2d76b2d.
