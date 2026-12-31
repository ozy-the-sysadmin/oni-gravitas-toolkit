# PC interface (`PcHud`)

A new colony HUD for mouse and keyboard, built from the owner-approved mock-ups (local, git-ignored):
`_previews/pc-ui-rework/console-glass-v7/` (whole layout, five screen sizes, idle / building in hand / tool active,
themes and tints) and `_previews/pc-ui-rework/building-card/` (the final "card with picker"). The mock-ups are the spec;
this page says how the build follows them and where it differs.

Option `PcHud` (Interface), **off** by default until the owner is happy with it; sub-options `PcHudTheme` (Glass,
Gravitas, Base game, High contrast) and `PcHudTint` (the four tints of the chosen theme). All apply live, no restart.
Saved with the colony, each added at its first use: the critter and plant kinds the player pins, the errand levels per
asteroid (`PcPriorityRules`) and the food rules (`PcFoodRules`).

## Structure

`Features/PcHud/`:

| File | What |
|---|---|
| `PcHud.cs` | The feature: option, ticker, stands down while the Steam Deck's compact interface is up |
| `PcHudLayer.cs` | The layer on the game's overlay canvas, its parts, hiding and giving back the game's pieces, rebuilds |
| `PcLayout.cs` | Design units and the edges parts publish for one another |
| `PcTheme.cs`, `Themes/*.json` | Themes as data |
| `PcWhite.cs`, `PcOutline.cs` | Which game pictures are one-colour white (dark on a white page); the dark line around texts with no panel |
| `PcKit.cs`, `PcShapes.cs`, `PcGlyphs.cs`, `PcMirror.cs` | Panels, labels, buttons, key caps; panel shapes; the few glyphs we draw; mirrors of the game's widgets |
| `PcHold.cs` | When a window or the card waits before drawing itself again |
| `PcTimePanel.cs` | Top-left: clock, speeds, PAUSED, the game row's small buttons, meters, frame rate and time; the button for the game's All Diagnostics window |
| `PcAlerts*.cs` | Top-left under the time panel: the alerts list, the line of finished researches and the news line |
| `PcMessages.cs` | The message window beside the alerts, in place of the look of the game's `MessageDialogFrame` |
| `Popups/` | The game's pop-ups: the Printing Pod's choice (`PcPrintPopup`), the pause menu (`PcPausePopup`), the yes/no questions (`PcQuestionPopup`), what inspecting something says (`PcInfoPopup`). Each is drawn inside the game's own screen, whose panel a `CanvasGroup` hides, and presses the game's buttons, so its keys, pause, sounds and the rows other mods add stay. The pod borrows the game's moving pictures and gives them back before every redraw. One that throws gives the game's panel back until the colony is left (`PcPopups`) |
| `PcResearchNotice.cs` | The notice over the build bar when a research completes; its queue and clock are `Core/Notice.cs`, shared with the achievement toast |
| `PcScreensBar.cs` | Top-right: the management screens |
| `PcBuild*.cs` | Bottom-left: search (recent buildings inside it), categories, Copy; the category drawer |
| `PcOverlays.cs` | Top right, one row under the screens bar: the overlays |
| `PcTools.cs`, `PcPriorityRow.cs`, `PcToolFilter.cs` | Bottom-right: the tools in sections, Blueprints; while a tool is active its priority row and, over it, its filter |
| `PcCard*.cs` | The card of the building in hand |
| `PcColumn*.cs` | Right: asteroids, rockets, Resources / Critters / Plants (`PcColumnList` is the three pinnable lists, `PcColumnSources` what each lists, `PcPlantPins` the saved plant pins) |
| `Screens/PcWindow.cs` | The window that hangs from the screens bar in place of a management screen: title bar, pop-ups, Esc one step at a time, Ctrl+Z; `PcWindows` opens it with the game's screen |
| `Screens/PcPriorit*.cs` | Priorities: the window, the levels (`PcPriorityLevels`), what is saved (`PcPriorityRules`) |
| `Screens/PcConsumablesWindow.cs`, `PcFood*.cs` | Consumables: the window, the rules, what is saved (`PcFoodRules`) |
| `Screens/PcSkillsWindow.cs`, `PcLines.cs` | Skills: Duplicants with points first, the tree, hats, boosters; the lines between the boxes |
| `Screens/PcScheduleWindow.cs` | Schedule: the list, the days painted by dragging, Duplicants by place, dragged onto another schedule |
| `Screens/PcResearchWindow.cs`, `PcResearchSearch.cs`, `PcResearchData.cs` | Research: the queue, one branch of the tree at a time; the search; what each research unlocks |
| `Screens/PcReportsWindow.cs`, `PcReportsChart.cs`, `PcReportsData.cs` | Reports: the values of a cycle, the picked one with what made and used it; its curve; the game's reports, read only |
| `Screens/PcVitals*.cs` | Vitals: the window; each vital's value, limits and causes (`PcVital`) |
| `Screens/PcColonyLifeWindow.cs` | Colony life (`DupeLife`): who needs the player, the coming cycles, planning an event, the chronicle, relationships. Reads and changes everything through Dupe Life's `LifeBoard` and `EventPlan` |
| `Screens/PcDatabaseWindow.cs`, `PcDatabaseIndex.cs`, `PcDatabaseArticle.cs`, `PcDatabasePage.cs` | Database: the list and the search; what articles there are and where; one article of the game read into sections; the drawing of it. The game's `CodexScreen.ChangeArticle` leads here |
| `Selection/PcSelection*.cs` | The selection card: header, state, tabs, actions; the Errands tab |
| `Selection/PcPage.cs`, `PcSettings.cs`, `PcGamePanel.cs`, `PcEmbed.cs`, `PcSkin.cs` | The card's body: rows and controls; the settings it draws; the game's details panels written again in its look; the game's side screens it borrows, and the theme's colours on them |
| `Selection/PcInside.cs` | What is inside a building, under its problems; what it cannot use is in red |
| `Selection/PcPod.cs` | The Printing Pod: the printables under the header, the ways to Skills, Research and the summary, the colony goals |
| `Selection/PcSettingsDials.cs`, `PcAccess.cs` | Settings drawn in place of the game's side screens: doors, valves, timers, switches, sensors, stations; who may pass a door or a rocket's hatch |
| `Selection/PcSettingsPicks.cs`, `PcReceptacle.cs`, `PcFilterLists.cs`, `PcOwnables.cs`, `PcPerks.cs`, `PcCompost.cs`, `PcPickList.cs` | Settings that choose from a list: eggs, what a compost takes, displayed objects, filters, storage tiles, a Duplicant's suits, beds and boosters, perks; the list they share |
| `Selection/PcCritter.cs` | A critter's Overview: its diet on blueprint paper with the amounts of now, vitals, products, eggs, ways to catch it |
| `Selection/PcTree.cs`, `PcSideCard.cs` | The tree with tick boxes every storage and picker is drawn with; the list a line of the card opens beside it (crew, checklist, clothes, boosters) |
| `Selection/PcSettingsRockets.cs`, `PcRocketLaunch.cs`, `PcRocketCrew.cs`, `PcRocketCargo.cs` | A rocket's page: launch, platform, destination, crew, modules, cargo |
| `Selection/PcProduction.cs` | A production building's settings: orders, recipes, the open recipe, the counts |
| `Starmap/PcStarmap*.cs` | The starmap's panel (Spaced Out): list, search, what is selected, choosing a destination, Discoveries; its data and the tip under the mouse |
| `Starmap/PcStarmapMap.cs`, `PcStarmapNames.cs`, `PcStarmapVeil.cs` | On the map itself: the names, the outlines, the veil over what is out of reach or not found |
| `PcHoverCard.cs` | The game's hover card while a window or the selection card is open: not over them, never above them |
| `PcGamePieces.cs` | Places the game's own pieces among our blocks: raises its bottom-right stack, keeps its windows left of the column until the player moves them by their title |
| `PcTooltips.cs` | Opens our tooltips above the bottom blocks and keeps every tooltip whole on the screen |

### Windows that move

`Core/WindowMove.cs` moves every window of the mod by its title, with or without this interface: the windows in place of
the management screens, the message window, the selection card (its second card follows), the starmap's panel (by any part
that is no control: its title is the search), the options, achievements, Perk, Plan, New colony and its
sheets, the Blueprints dialogs, the Duplicant editor, care packages and the hidden alerts. A double click on the title puts
a window back.

- A place is the player's, not the save's: `Options.WindowPlaces`, by the window's name, as shares of the screen (the
  middle of the title, its top), so that it holds at another resolution or interface scale. Part of the title always
  stays on the screen.
- The owner places its window as if it never moved. `WindowMove` notices a new place, a new size or a new screen before
  the frame is drawn and applies the player's place again.
- A moved card leaves the resources column shown; so does a window dragged clear of the column.
- It takes no clicks (`IPointerClickHandler`), or the Deck's D-pad would stop on titles.
- The Performance window and the Blueprint viewer keep the places they already saved; a double click works there too.
- With this interface on, the game's own titled windows move too (`PcGamePieces`): another mod's
  management screen over the HUD, All Resources, All Diagnostics, the two debug tool windows. The two lists lie under
  our layer; once moved they are drawn over it. All of it goes back to the game when the interface goes.
- HUD parts stay fixed, and so does the blueprint list, which stands in the column's place.

### The layer

- A child of `GameScreenManager.ssOverlayCanvas`, just under `MiddleCenter - InFrontOfEverything` (the pause menu and
  dialogs stay above it). Screenshot mode hides it with the canvas.
- **Design units**: px at 2560x1440 at 100 %, the mock's units. The root is scaled by 1 / 1.11 (the game's canvas scale
  at 1440p), so one design unit follows the game's own `KCanvasScaler` (0.86 up to 720p, 1 at 1080p, 1.33 at 2160p,
  times the player's interface scale): 0.80 on a Deck screen, 0.90 at 1080p, 1.80 at 4K at 150 %.
- The root is a `KScreen` in the screen stack with `ConsumeMouseScroll`: the wheel over a panel does not zoom the
  camera, and the game's `KScrollRect`s inside get it. A text field sets it editing while focused, so hotkeys stop.
- **Parts** (`PcPart`): built in order (time, alerts, screens, build block, overlays, tools, card, column), each in
  its own container; ticked every frame (each refreshes on its own timer); a part that throws is dropped alone and
  the game's pieces it hid come back. Screen size, interface scale or theme change: everything is rebuilt. A part
  that sees the game's list change (a meter, a button, an overlay coming or going) asks for a rebuild.
- **The game's pieces** a part replaces are shrunk to scale 0 (as the Deck interface does), never deactivated or
  destroyed: their logic keeps running, other mods keep their hooks, and the parts mirror them. Checked twice a
  second (the game rebuilds some). Everything goes back when the interface goes.

## Themes are data

A theme is one JSON file in `Features/PcHud/Themes/` (embedded in the DLL): `tokens` (panel fills: glass, solid,
alerts, resting; edges `line` / `line2`; text `t0`-`t3`; attention, danger, good / bad, positive; key caps; icon frame;
shapes: `radius`, `radiusS`, `cut` for Gravitas's two cut corners, `edge` width) and four `tints` (accent and accent
text). Names follow the mock's CSS tokens (`states/tokens.css`). Every part reads `PcTheme.Current`, never a
constant colour. A new theme = a new file and an entry in `PcHudTheme`. Danger stays red and attention amber in every
tint; triangle and dot shapes carry the meaning too.

**Surfaces.** A theme may look different where it lies: `PcSurface` is `Edge` (the panels at the edges), `Open` (right
over the colony, no panel), `Page` (windows, cards, lists), `Title` (a page's title band) and `Button` (a text button).
The file's blocks `open`, `page`, `title` and `button` change tokens for each; a theme without them is the same
everywhere. `PcTheme.Current` is the theme on the surface being drawn: a part says where it lies (`PcPart.Surface`),
drawing code enters another with `using (PcTheme.On(PcSurface.Title))`. Whatever writes later (a button, a field, a page's
refresh, a pointer handler) keeps the surface it was made on; fields listen through `PcKit.Listen` for that reason.
Tokens such as `band`, `section`, `tabs`, `piece`, `strip`, `tileArt`, `toolArt`, `keys`, `outlined`, `fullBoxes` switch a
shape on; their defaults leave the other themes as they are. Parts ask for the token, never which theme it is.

**Base game** (`basegame.json`, mock-ups `states/*.html#t=base`, rules in `states/base.css`): white pages under a
coloured title, navy buttons, grey section bars; at the edges separate pieces in place of panels (only the top left
keeps one), the game's own tile and tool shapes, no shortcut letters (tooltips still name them). It took Classic's place:
the option keeps the name `Classic` and its number, so a player who had it gets this one. The lit colour is #66719e, not
the game's #808bb2: white on that is only 3.4 to 1. The game's title font has about one pixel of room for an outline at the column's
size, so its line is thin over a bright colony.

Not done: the CSS `backdrop-filter` blur (no cheap blur in the game's UI; the glass is plain translucency).

## How other mods' additions show up

Every list comes from the game's live objects, read when the interface is built:

- Meters: every active entry of the game's meter row (`MeterScreen`), icon and text read from it, its tooltip and
  click forwarded. The mod's own frame rate and clock entries go in the panel's corner.
- Small buttons: every active entry of the game's row under the colony name (red alert, sandbox, supply closet, the
  achievement tracker...), sprite read, click forwarded to the game's button.
- Screens: the game's management menu toggles. Overlays: the game's overlay toggles. Tools: the game's tool
  collections. Categories: the game's plan categories. A modded entry without an icon shows its first letter.
- A part that is off (the frame rate meter, Blueprints) leaves no hole: blocks are sized from what is present.
- Tabs added to the game's details panel (Dupe Life's Life, another mod's) follow the card's own, borrowed whole; rows
  added to a Duplicant's vitals (absorbed germs) stand in the game's order; shifts added to `Db.ScheduleGroups` end the list.
- Any screen of the game's management menu that has no window of ours makes the column and the card step aside, as ours do.
  The list of blueprints takes the column's place, and steps aside for a window itself.

## Text fields

`PcTyping` reads every frame whether a text field of the interface has the focus and keeps the game's keys away while one
does, plus two frames (the key that ends an edit). Fields report nothing themselves: one replaced by a redraw ends its
edit after the new one began. What is typed redraws the list under the field, never the field: the card's search moves
into the new card when the card is drawn again.

## Decisions

(Made while the owner was away; listed for review.)

- Tints are offered as "1" to "4" with the four names per theme in the option's text (the options screen cannot show
  a list that changes with the theme).
- The clock is the game's own asteroid clock widget (copied, it turns by itself), with "Cycle N" over it in white
  in every theme.
- The game's monochrome icons (meters, small buttons, screens) take the theme's text colour, so they stay visible on
  Gravitas's white panels; coloured icons (buildings, tools, overlays, materials) keep their colours.

- Key caps are the player's own bindings, written short (`PcKeys`): "." not "PERIOD KEY", "`1" not
  "BACKQUOTE + 1", "⇧F1". Overlays on Shift and categories on Caps Lock show no key: it would not fit, and the game's
  tooltip names it.
- Small screens: below the room of 1280x800 at 100 % (1652 x 1032 design units) the interface stops growing with
  the UI scale, so 1280x800 at 135 % looks like 100 %. The game's overlay legend and tool filter, which sit among our
  blocks, shrink by the same factor. This clamp stays (owner's decision, 2026-12-20).
- **No blur, so more opacity**: the glass theme's panels are near-opaque (card 0.96, alerts 0.90, glass 0.90) and
  the column's resting backing is 0.88, enough to read over magma, bright tiles and the bright overlays; it turns
  into the full panel on hover.
- **Straight to the point**: a card says what is chosen and what is wrong, in one line each. What to choose from opens
  beside the card (`PcSideCard`) when it is long or about something else than the building (crew, clothes, boosters,
  landing pads, the full launch checklist). Nothing of the base game is left out, only one click further.
- **Choosing is ticking**: every choice from a list has a tick box, unticking takes it back, and equal things are one
  line with their number.
- **No cut texts**: names (pinned resources, rockets, the copy slot, drawer tiles, search rows) never end in "…".
  A name too long for its line shrinks a step, then wraps at word boundaries; a single word too wide shrinks until
  it fits (`PcKit.SetFitted`) The card's description is the game text's first sentence, on one line or two; its
  stat labels and values shrink to their box.
- **One text size per list** (screens and selection card): a list's names keep one size, wrap when the row has two
  lines, and end in an ellipsis with the whole name in a tooltip only past that (`PcKit.SetLines`). Shrinking
  (`PcKit.SetFitted`) is for single texts.
- **Borrowed side screens** keep the game's objects and logic; `PcSkin` replaces each colour the game writes with the
  theme's for the same meaning and writes the game's back when the piece is returned.
- **Numbers follow the active asteroid**: meters, pinned resources and "In store" read the active world; an empty
  asteroid shows zeros. A rate reads "—" until the game's tracker has data (right after loading).
- **Alerts**: danger first, then attention, then the rest with a hollow ring; at most 10 rows, then "+n". When the
  card does not fit under them (small screens), the alerts keep their top 2 rows and the "+n", and the card goes
  compact only if that is not enough: the card never covers the alerts (owner's decision, 2026-12-20). The
  stepper reads "k / n ›". The news line lists message titles (the game has no clean source for the mock's
  "printables, 3 achievements, 3 log" summary). With Hide alerts on, a hovered row shows a crossed
  eye (hide always) and a × (dismiss) in place of its count, and a right click dismisses it; "show"
  opens the hidden list as a solid panel beside it.
- **Screens bar**: names in title case, shown only while the bar clears the time panel; icons only otherwise. The
  Menu key reads "Esc".
- **Build block**: the search key cap shows "/" as in the mock; the game's Find key (Ctrl+F) also opens it. Recent
  = the last 6 buildings taken this session. Search lists researched buildings (all in sandbox); the drawer shows
  unbuildable ones faint, in the game's own groups and order (Ladders, Tiles and Drywall, Doors...), and gives its place to the card while a building is in hand (its category's button brings
  it back). Copy shows a tile with the textures the world draws it with (`PcTileLook` reads the tile renderer's
  entry, so a mod's texture per material shows too); other buildings show the game's icon, skin included. With the game's hotkey-only build menu the part steps aside and the game's menu stays.
- **Overlays / tools**: lists and order are the game's; the four big tools are the ones the game draws large.
  Blueprints is the last small square; the last of an odd number is as tall as both rows. The overlays are one row under the screens bar, where the game has them; the column, the windows and the lists start below it. Everything opens where the game puts its own (owner's decision, 2026-12-29); Skills and Research go from edge to edge. The
  overlay legend stands at the top right, 12 left of the column, clear of the building card (left of a side screen that would cover it). The game's tool
  filter stands on the right stack.
- **Priority row (variant A)**: shown while the game's priority screen is up for a tool, no building in hand, and
  the tool is not Cancel. Cells 36 at pitch 40 (the mock's `sf.css`).
- **Card**: on solid glass (`.pk` in the mock). Several ingredients get a row of ingredient tabs. Lit stats: a
  building that overheats lights "Overheats at"; a heat mover lights conductivity and heat capacity; tiles and doors
  light "Blocks radiation" where radiation exists. Sort remembered per building for the session. Fold keeps only
  the header. A material short of the amount to build is grey with a red band ("No stock", "Only 50 kg") and its
  ingredient tab ends in a red triangle; it can still be picked with Plan without materials. An empty grid says
  "No material found yet." (a new colony has discovered nothing). Name and
  "Category · size" share one baseline.
- **Card effects** (`PcCardData.ReadFacts`): read from the building's components, not its effect texts. Takes =
  the picked materials with the amount to build (drawn again when the pick changes), then
  power, consumed elements (converters, generators), else one pipe line per pipe kind. Makes = products and
  generated power; Does = the building's own effect ("Cools liquid by 14 °C", "Sleeps 1 Duplicant", "Runspeed
  +25 %"). Around it = heat ("+585 kDTU/s"), decor with its reach, radiation. Another mod's building falls back to
  its requirement and effect texts that carry a number, at most 4 rows a column.
- **Overlay legend** (`PcLegendSkin`): the game's legend, re-dressed in the theme (solid glass with the cut corner
  and edge, theme text colours, quiet rows) and restored when the HUD turns off. Content stays the game's in every
  overlay, the diagrams and the temperature overlay's mode toggles and range included.
- **Column**: as tall as its content (the mock's), at most 942; tabs squeezed to fit. Resources, Critters and
  Plants are one list with three sources: folded, only what the player pinned, by name (owner's decision, 2026-12-22:
  no "top 5"); "See all" opens everything in the column under headings (the game's resource categories, tame / wild,
  farmed / wild), with a filter and a sort by name or amount. Rows keep their place when pinned. The pin at the row's
  end or a right click pins and unpins. Critter pins are the Critter Inventory feature's (`CritterInventoryPins`), plant
  pins are `PcPlantPins`; both are added to the colony at the first pin. The game's All Resources window stays one
  click away (charts, notifications). A tree is one plant, never its branches (tag `PlantBranch`); it wilts when it or
  one of its branches does. Critter notes show babies and eggs only (the census has no glum
  count).
- **Sandbox tools**: one row of the same squares above the tools while sandbox mode is on; the priority row goes above
  it. The Debug button is among the time panel's small buttons, beside the sandbox one.
- **Research notice**: follows `ResearchEntry.ResearchCompleted`, never a load. A building that can be built here is taken
  in hand by a click; anything else opens Research on that technology. Nothing outside Research queues or starts a
  research (owner's decision, 2026-12-27): with an empty queue it only offers Open Research, and not even that in a
  colony where the game keeps Research closed (no station). It waits behind windows, the drawer, a building in hand, the
  Starmap and the pause menu.
- **Messages**: the game's window stays the real one, scaled to 0 under ours, so `messageDialog`, its sounds, its video
  and `CloseTutorialMessageDialog` keep working. Another mod's own `MessageDialog`, or a failure, shows the game's
  window. Finished researches are not messages here: their line in the alerts opens Research on the technology and
  clears the message, and Next skips them. The Research Portal uses the game's story window, which stays the game's.
- **This mod's own lists in the card** (`TagListSideScreen`: boosters of a robot, germs of a sensor, what a compost
  takes) are drawn as switches; a click is the list's own.
- **The game's pieces among ours** (`PcGamePieces`): the game stacks its details panel, the sandbox tools' settings and
  the tool filter in one container, `BottomPanelRight`, over its own rows of tools. Our bars are taller, so the
  container is raised as a whole; the game's rows, shrunk, still hold their room in it. A new game piece in that corner
  follows by itself. All Resources, All Diagnostics (of the selection card too) and the debug tools are kept left of the column. Management
  screens and dialogs draw above our layer (their canvases sort at 10 and 20).
- **Windows**: the game's management screen stays the one that is open (its button, key and rules); it is kept from
  drawing, and its table is not filled (`TableScreen.ScreenUpdate`), until the interface goes. Without that patch the
  table of a large colony is built out of sight at every opening. A window that fails is closed and the game's own
  screen shows in its place until it is closed; the next opening tries again. The card does the same with the game's
  details panel, until something else is selected.
- **Drawing again**: windows and the card draw themselves again when what they show changes, but not while the mouse
  button is held or one of their text fields has the focus (`PcHold`): a click, a drag or half a name would be lost.
- **Priorities**: an errand level per asteroid or rocket, and per Duplicant (the game's own). Setting an asteroid's
  gives it to everyone there now; a new Duplicant starts with the levels of the asteroid they arrive on; moving later
  changes nothing. An asteroid never set shows what new Duplicants get in the game, or where that is Standard, what
  most Duplicants there have (Standard on a tie). New Duplicants get what is shown, set or not. The first
  change writes the shown levels of every inhabited asteroid down, so they stop following its Duplicants. "Enable Proximity" is the switch in the title bar.
- **Consumables**: the most specific rule wins: Duplicant, place, everyone. "Everyone" is the game's own list for new
  Duplicants. The result is written into each Duplicant's own permissions. Without saved rules they are read from
  the permissions: everyone's are the game's for new Duplicants, and who differs has a rule of their own, so a change to
  one food leaves every other as it was. The rules of a rocket or asteroid that is gone are dropped, as the game reuses its
  number (the same for priorities). Permissions changed while the interface was off become the Duplicant's own rules when it is back.
  Food a Duplicant cannot eat (bionics) is not listed for them. An amount is amber under one cycle of food for those
  it is listed for. "New foods" off forbids a food for everyone when it is discovered.
- **Skills, the list**: New points (not looked at yet, `QuietSkillPoints.NewPoints`; yellow), Unspent points (grey), All spent. A click on a Duplicant moves them out of the first. **Morale** (`PcMorale`): a click on it, there or among the vitals of a Duplicant's card, lists what gives it and what needs it.
- **Skills**: the game's screen stays open behind, its canvas off. A click on a skill is a click on its box there, so the
  learning rules, `SkillQueue` and `QuietSkillPoints` are the ones of that screen. Ctrl+Z takes back what was learned,
  queued, worn or fitted, only until the window closes. The game's own minus button for boosters does nothing in U60, so
  the window takes the booster off its slot itself. The base game's tree has a column more, and the window is wider there.
- **Schedule**: a schedule marked by the game as the bionic one takes only bionics, and a copy made here carries the mark
  (`Schedule.isDefaultForBionics`, which the game saves); copies made on the game's own screen do not. Deleting one moves
  its Duplicants only where they may go, and keeps an ordinary schedule first in the list, which is where the game puts
  new Duplicants. Ctrl+Z takes back only what the player's own change did: Duplicants who arrived or came out of storage
  since, the bionic schedule the game adds and the current day stay. The list is empty at each opening. The Exercise shift, its colour and its explanation come from `GymSchedule`.
- **Research**: a branch is what stands under the game's branch title in its tree (`Tech.category` is wrong for some).
  A click on a research is a click on the game's own card. Moving, cancelling all and the notes are `ResearchQueue`'s
  (`ResearchQueueWindow.cs`); with that option off a click replaces the queue, as in the game. The search finds names
  first, then adds the game's own search terms when few names match. Names of what a research unlocks give way to
  pictures (names on hover) where the columns are narrow or the screen small. The window is opaque.
- **Colony life** (with `DupeLife`): Overview has the perks to choose and who to keep an eye on at the left, the next 14
  cycles and the latest news at the right. A click on a cycle opens the plan form in the place of the news; with a new
  event being planned, a click on another cycle moves it there. The standing orders are behind a button. The game-look
  screen and its plan and perk windows stay for when the PC interface is off.
- **Vitals**: a line per column of the game's screen, naming only who is in trouble. Limits are the game's: stress at 60 %,
  morale below the need, starving, Health's states, a disease's severity, the bionic battery's own warnings. Two are ours,
  the amber ones of stress (40 %) and of fullness (twice the starving limit). Values are written in place every second; the
  window is drawn again only when who is in trouble changes. Duplicants away in a storage are listed greyed.
- **Reports**: opens on the last finished cycle, or on the one the game asks for (`ReportScreen.ShowReport`). The numbers,
  their format, the averaged times and which lines a cycle has are the game's. It never calls `DailyReport.GetEntry`,
  which adds what is missing to the report and to the save. A cycle without a report is a gap in the curve; today is not
  over, so it is a point only while picked or pointed at. Errands show those done; the Duplicants who breathed are one line, each in its tooltip; a Duplicant's
  tooltip says where their stress or time comes from.
- **Selection card**: in the bottom right corner above the tools, as the game's panel. From 2000 design units of width the column stays, shorter, above it; on a smaller screen a tall card takes its place. It grows upwards and does not shrink for the same target. The game's
  details panel stays open out of sight: it decides which tabs, settings and buttons apply. Its text panels are
  written again line by line, so other mods' lines show. The card draws storage filters, capacity, sliders,
  thresholds, tick boxes, "used by hand" and buttons itself; any other side screen and the Look tab
  are the game's own controls, borrowed and put back.
- **Card, fixed places**: the priority stands above the action buttons on every tab, where the target has one. All
  problems stand together in the coloured box; the other statuses are on the first page, or in Details where a list fills that one, and
  stay clickable. A status another part of the card already shows is left out (`PcProduction.Tells`).
- **Contents**: buildings with a capacity setting (storage bins) have none, their own settings show it. An item is "not used
  here" only when nothing in the building takes it, gives it or cools with it (`PcInside.Unwanted`).
- **One page for a building** (`PcSelection.OnePage`): its first page has the plan, the first errand waiting (a click opens Errands), its settings, limits and material, so no Details tab. Where a long list (recipes, plants, storage, who uses it, who may pass), a rocket or one of the game's own controls fills the page (`PcSettings.FillPage`), that comes first, under the flows alone (`PcPlan.DrawShort`), and Details has the rest.
- **Plan of a building** (`PcDetails`, drawn by `PcPlan`): the building on blueprint paper, with what it uses at its left and what it makes at its right (now, of what it can; what is inside, or in
  colour why it gets too little). A building nothing flows through has its requirements and effects there instead. Under it, tiles: its limits, uptime and the game's
  other requirements and effects, with an icon found by the game's own text, so in every language. Then the statuses and its material (`PcMaterialFacts`), with Change. A line
  of the game is left out only when the card says the same (`ownLines`, `ownStates`, `told`); an unknown one always shows. The state under the name says why it stopped when automation or the player did it. The game's description is the tooltip of the picture. Power opens the circuit in a second card (`PcCircuit`); its load is on the plan only when the wires carry too much or there is none. The second card stays open from building to building.
- **Vent** (`PcVent`): Overview is ours; Details keeps every line of the game, also Geyser Calculator's.
- **Material by itself** (`PcMatter`: loose piece, natural tile, liquid, gas): one page, so no tabs.
- **Text about a thing**: never on the first page. A building's is the tooltip of its picture; a material, a loose item, a building site, a plant and a critter have it under Details.
- **Building site** (`PcSite`): how far it is under the name, the building as a blueprint that colours in from the bottom as it is built (its size, the tiles to clear), each material with what was brought (its germs) or what is in stock, then the game's requirements and effects as tiles. The site's own properties and germs are a placeholder, so left out.
- **Medicine** (Consumables, `PcConsumablesWindow.DrawMedicines`): one line per medicine, supplements then cures: Never, Every cycle (When sick), and for the rad pill When needed with its rads while `RadPills` is on.
- **Who uses it** (`PcAssign`, the game's AssignableSideScreen): on Overview for items, among the settings of a building. Only Duplicants the game lets have it can be clicked; those who have another one are greyed and come after the others; a Triage Cot lists everyone's health; those on other asteroids are folded. The game's room rule is kept.
- **Farms and planters** (`PcPlanter`, the game's PlanterSideScreen): one searchable list of plants, by name, by what they
  give or use. Too cold or too warm ones come last, those without a seed or for another facing are folded. The game's
  hidden panel still holds the choice, and its own button plants, cancels and uproots. Facts are read from the plant's
  parts; needs it does not know are written as the game words them.
- **Other settings** (`PcSettingsDials`): one that fails to draw is remembered and the game's own control is borrowed for it.
- **Rockets** (`PcSettingsRockets`): the game words a launch condition the same whether met or not, so unmet ones have their own words. `SetDestinationPad(null)` keeps the chosen pad: "Any" clears it itself. Adding or changing a module still opens the game's picker.
- **Errands nobody takes**: "Waiting for someone free" when all are busy or the same is brought elsewhere first, else "Nobody
  can do it", with the reasons under it. The game's list leaves deliveries out for a Duplicant when the way is blocked or
  a better one brings the same, so those two are worked out (`PcSelectionErrands.WhyNot`).
- **Stored food**: each row says how fresh it is (a range when pieces differ) and its germs; amber when stale or germy.
- **No Settings tab**: a card with an Overview has its settings there; the first tab of the others is named after what it holds (`PcSettings.TabName`: Recipes, Storage, Plants, Filter, Accepts), Overview otherwise. Only a Duplicant's own is apart: Equipment. Inspect (lore) and the game's buttons (Rummage) come first; a vent's Analyze stands above the tabs.
- **Production** (every `ComplexFabricator`): the rules for what is listed, the default material and the counts are those
  of `ComplexFabricatorSideScreen` and `SelectedRecipeQueueScreen`. In the game each choice of material is a recipe of
  its own with its own count: a line of Recipes shows the total and changes the chosen material's; Orders has a line for
  each. Where one ingredient has a choice, the open recipe gives each material its own count and forever, and the line only
  shows the total ("∞ + 5"). Another material picked on an order moves the order to it. If this part fails for a building, the game's side
  screen is borrowed for it.
- **Starmap** (Spaced Out; the base game's stays the game's): the map is the game's `ClusterMapScreen`, one panel in the
  column's place serves it. A part says with `PcPart.Stands` whether it has its place on the screen: the build,
  overlay and tool bars and the card stand only while the map is closed, however it is closed. What is selected, the choice of a destination,
  its path and its limits are read from the game's screen and done through it. Places are those the map itself draws, and
  only what is revealed is named. A hex further than the rocket's range can still be set, as in the game: it
  reads "Too far". The lit hexes are asked of the game (`ClusterGrid.GetPath`) nearest first, 4 ms a frame.
- **Starmap page**: the game's details panel stays open out of sight, as for the card. A point of interest shows the game's own
  lines (`SpacePoiInfo`'s included), an asteroid the game's light and radiation; side screens the page does not replace are
  behind "Settings", the rest of the game's panel behind "Details". Discoveries are `DiscoveryLog.Collect`'s rows; its own panel stays away meanwhile.
- **Starmap failure**: the panel, the names and the tips fall back together to the game's own until the map is closed.

## Differences from the mock-ups

- No blur behind the glass; the panels are more opaque instead (see Decisions).
- The overlay legend keeps the game's layout and fonts inside the themed frame; the mock's own legend layout
  ("Plumbing F6" title with key cap, pill toggles) is not built.
- The card's text runs a little smaller than the mock's at 2560 (the fork drew from `card.css`); worth a look.
- 3440x1440 could not be checked: the test machine's monitor is 2560 wide and the game window cannot exceed it.
- Priorities, Consumables and the selection card (`_previews/pc-ui-rework/screens/`): the card has no "86 % of the last
  cycle" and no "Heats around it" line (the game's status lines and details stand there).

## Status

Built (branch `pc-hud`, not pushed, not released): every block of the mock, merged from five parallel parts and
piloted together in game. Off by default; live toggle.

Checked in game (Moono, background, 2026-12-20): ToolkitTest (cycle 1) and YT21_LateGame (Spaced Out, 9 asteroids)
saves; idle, Dig tool with the priority row, Thermo Aquatuner / Tile / Storage Bin / Cot in hand, plumbing overlay,
search typing, column tabs, hidden alerts list; 1280x800 at 100 % and 135 %, 1920x1080, 2560x1440; the four themes
and a tint switched live; Steam Deck stand-down and back; option off at load leaves the game's HUD; a save made with
it on loads with it off and without the mod. Screenshots: `_previews/pc-ui-rework/built/` (local).

Priorities, Consumables and the selection card, checked in game (Moono, background, 2026-12-26): YT21_LateGame (21
Duplicants) at 2560x1440 (100 %, 135 %) and 1280x800, B5_E1_SO (one asteroid) at 1920x1080. Turning the interface on and
opening both windows changes no level and no permission; an asteroid's level, a Duplicant's, "Same as", "Copy to",
Ctrl+Z, a Duplicant who arrives; food rules at the three ranks; the card on Duplicants, critters and about fifteen
buildings; levels and rules after a save and load; the game's screens back with the interface off; the save loads
without the mod. Not checked: a real mouse.

Production card, checked in game (Moono, background, 2026-12-27): YT21_LateGame and B5_E1_SO, a base game colony;
2560x1440 (100 %, 135 %) and 1280x800; the four themes. Rock Crusher, Metal Refinery, Electric Grill, Exosuit Forge,
Crafting Table, Soldering Station, Diamond Press (radbolts), Kiln at work and others; the counts are the same in the
game's own window and after a save and load; a forced failure borrows the game's side screen.

All windows and the card, checked again (2026-12-26) at the three sizes, in YT21_LateGame, B5_E1_SO and a base game
colony: a window made to fail; undo in Schedule after an arrival, a first bionic, a stored Duplicant's return and a new
day; Esc and Ctrl+Z during a drag; typing while the game runs; a selected building, critter and item that vanish; every
sensor's threshold; a cycle's end with Reports open; another save loaded with Skills open. Simulated input only.

Not done / next steps:

- Blur, the mock's own legend layout (see Differences).
- Popups in glass: the achievement toast takes the theme (Features/AchievementTracker/AchievementToast.cs, level with the
  top row between the time panel and the screens bar, under it when it does not fit); other popups are not restyled yet.
- Real mouse feel (hover, clicks through the hidden game pieces, wheel over panels, typing in the search and filter
  fields with real keys), looks at the owner's scale, 3440x1440, and the Deck handover: owner.
- Translations: the strings template is regenerated; no translations yet.
