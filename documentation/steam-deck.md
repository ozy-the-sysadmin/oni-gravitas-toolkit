# Steam Deck: compact interface and controls page

Design of the Steam Deck redesign (feature `SteamDeck`, `src/GravitasToolkit/Features/SteamDeck/`). Built in six steps
from an approved mock-up; built so far: step 1 (the compact interface), step 2 (cursor and lines), step 3 (the Build
wheel), the core of step 4 (the Actions wheel, Settings focus, L4) and step 5 (the shared wheel, overlay and tool
favourites, the screens wheel) and the card of step 6 (the material card). The rest of each step's spec is listed
under "not built" in its section; the specs are in the mock-up's review folder.

## Principles

- Everything rides on Klei's own Steam Input layout: A = MouseLeft, B = MouseRight, X = Dig, Y = BuildingCancel, D-pad =
  the four management screens, L1 / R1 = zoom, L4 = CopyBuilding, R4 = RotateBuilding, View = TogglePause, Menu =
  Escape. The mod's layout binds no stick click (L3 / R3: the owner does not want them; Klei's layout had L3 = pause, R3 = CycleSpeed). L5 / R5 send ManageResources / ManageDiagnostics once `BackButtons` adds them to the game's
  Steam lookup. A Steam rebind moves our glyphs with it. The D-pad is always drawn as a plain cross on a dark pill (the
  owner dislikes its layout glyph). No glyph is underlined for a hold: the controls page says what a hold does.
- On a Deck the mod brings its own layout (below): Klei's, plus R2 = Overlay1 (the Oxygen overlay's action, which the mod turns into the overlays button) and L2 = ManageDiagnostics
  (as R5, the Actions wheel). Klei's layout makes the triggers a second A and B, which nothing can tell apart.
- Build and Tools sit on the face buttons (owner, 2026-12-08): Y (BuildingCancel) is Build, X (Dig) Tools; the Cancel
  tool Y gave moves to L5.
- The compact interface keeps its size whatever the game's interface scale: its layers undo the scale (sized for the
  Deck's screen, Q21 a), and the game's meter row moved into the bar is corrected the same way. The game's own windows
  still follow the setting.
- A tap is under 0.25 s, a hold longer, the same for every button. `DeckInput` filters every controller event
  (`KInputController.QueueControllerEvent`); a tap the mod held back is replayed to the game.
- The game's HUD parts are scaled to 0 or faded through a `CanvasGroup`, never deactivated: their logic still runs.
- No wheel, panel or list over a modal screen (pause menu, dialogs, the mod's windows).
- Only a mode that aims with the stick holds the cursor (`IDeckMode.HoldsCursor`: the wheels, except the Actions
  wheel); lists, panels and Settings focus leave it free, so the stick, the trackpad and touch always move it.

## Parts (step 1)

| Part | Class | What |
|---|---|---|
| Top bar | `Hud/DeckTopBar` | The time plate: the game's asteroid clock rebuilt from its own images (the day disc with the night's slice turning under the fixed marker, hanging below the bar, 84 px; the turning images inside a round window that does not turn, 97 % of the clock, since on the Deck a turning square's edge drew a thin diagonal line), a soft disc of the bar's dark shade behind the clock so its lower half grows out of the bar, the cycle written on the disc as on the game's clock (its outlined lettering), pause drawn with the game's sprite, the three speeds drawn by the mod as 1, 2 and 3 filled triangles of one height and weight (the game's own three differ: its fastest is thinner), View's key as a small badge on the pause button's top-right corner, as on the corner tiles (tap pauses, hold climbs one speed from the current one, then on up to 3; drawn by the mod, the layout's glyph has a frame of its own). A touch on the clock does nothing, as in the game; the cycle's lettering takes the game's font with its outlined material (a material without its own font's atlas draws stray bars). The asteroid's meters (the game's own row moved in, the small graphs beside stress and calories shrunk out of its layout), the battery at the end of the meter plate, after the clock (Linux's `power_supply` files, read every 5 s, redrawn on change; amber at 25 %, red at 10 %, green with a bolt before it while on mains (ACAD online: near full the Deck reports "Not charging" while plugged in); hidden with no battery: the game's Unity strips `SystemInfo.batteryLevel`; from 99 % on mains a plug in place of the bolt and no number (the plate shrinks), the Deck stopping just short of 100; a hover window like the meters' (the game's ToolTip, placed as theirs): level, Charging / Plugged in, not charging / Full, plugged in / On battery, the watts drawn and the time left or to full, from `charge_now`, `charge_full`, `current_now` and `voltage_now` (or `energy_*` and `power_now`)). 52 px tall for a finger (pause and speed buttons 40 x 32 in 46 px slots); its background runs the whole width, solid to 60 % then fading out to the right edge. At the right end, a gear filling the plate with the Menu key (three lines) as a badge on its top-right corner: the options are on Menu, and a tap on it opens the pause menu too. Both keys are drawn on a 16-texel texture near the size they are shown at, strokes on the texel grid: a larger texture shrunk without mipmaps shows equal lines at unequal weights. The alerts are in the column, Screens is a corner button |
| Corner buttons | `Hud/DeckTiles` | Build and Screens (the screens grid, the D-pad on its corner, an amber dot when a screen has news; a tap or a hold opens the Screens wheel, the D-pad's taps each going to a different screen) in the bottom-left corner, Overlays (R4) and Tools (X) in the bottom-right, with their glyphs. Each shows the last used by its own icon and label (the building in hand, even one not researched yet that L4 copied, else the last building picked or selected in the world, the overlay on or the last one, the tool in hand or the last one), else Build / Overlays / Tools. 80 px, for a finger. A touch does what the button does: a tap its tap (DeckInput.Touched, the button's own Tapped), a hold of 0.35 s its wheel, left open for the finger to pick from. With a wheel or panel open, a tap on a button closes it and does the button's tap, unless that button opened it (then it only closes), also through a wheel's veil. A tap on Overlays with an overlay on, or on Tools with a tool in hand, turns it off as B does. Only the left button presses them: B reaches the interface as a right click. The game's floating Copy button is hidden (L4 copies) |
| Column | `Hud/DeckColumn` | Always up in the world: the asteroid in view (name, Duplicants), every asteroid and rocket in the planetoid list's order, a single one too (a dot when a diagnostic the game shows warns, red when one is bad; a touch goes there), the four most urgent alerts (Red Alert first while on, a touch turns it off; a touch on a row goes to the cause; "+n more" lists them all in place, up to 13 rows, then "Show less"; with Hide alerts on, a swipe left or right takes a row off: dismissed, or hidden when the game keeps the alert up while its cause lasts (a status alert, which never expires, such as Building lacks resources); the cursor over a row, or the column enlarged, shows a bare × at its end (the count moves left of it), for A or a tap, which takes it off the same way; "N hidden" lists the hidden kinds in place, greyed, a swipe or Show bringing one back; the first tap or click anywhere on the column only enlarges the whole column (1.6 times, growing left and down from its top-right corner, 6 alert rows at most when all are listed, the pins list as tall as the room left above the corner buttons, gone when not even one row fits) until 8 s after the last one or a tap anywhere else, then taps act (the Deck hands a tap over as a click, so every click counts as a finger's, A's too); the plate's edge flashes once when a new red alert comes). No alerts list or menu of its own. Under the alerts, the asteroid's diagnostics needing attention (the ones the game shows, worst first, three at most; a touch opens the colony panel on every diagnostic with that one's criteria open), then every pinned resource in a list as tall as the room above the corner buttons allows (more than fits scroll: a finger's drag, the wheel, a scrollbar shows), and a last row "+ Pin resources"; a touch on it or on a pin (not after a drag) opens the colony panel on every resource. Something selected: slim (asteroid icons, alert counts by colour, a touch on them lets go of the selection and shows the alerts already enlarged, pin amounts) and the game's details panel moved left of it, back when the selection ends. Hidden only while a screen or the colony panel is open. A building in hand changes nothing |
| Colony panel | `Hud/DeckColonyPanel` | Opened from the column, straight on one of its two lists: every resource (the pin button or a pin; A goes to the largest store, Y pins; a search row types a filter on Steam's keyboard) or every diagnostic (a diagnostic in the column, its criteria open; Needs attention with the game's message, Fine in grey, Never visible folded; A opens the criteria, Y or a tap on the Y glyph changes the display setting). B or L2 closes it |
| One-time tips | `Hud/DeckNudges` | Once per profile, at the cursor: three B presses within 1.5 s ("Hold B: back to the world"), an overlay picked from a held overlays wheel that a tap would have given ("Tap R2 to swap back", the overlays button's name), a tool picked from a held X wheel that its centre gives ("Hold X, A in the centre"). The ids shown are kept in the player's settings |
| Speed | `DeckInput` | View tap pauses or unpauses (on release). View held: one step up from the current speed once the hold is seen (0.25 s), then one more every 0.6 s while held, staying at 3, unpausing a paused game; the release does not pause |
| Game messages | `DeckInput` | B closes the game's message dialog (tutorials, videos' frames, story messages: it takes no right click of its own) by its close button, and stops a skippable tutorial video |
| Places overview | `Hud/DeckPlaces` | L3 (the left stick's click, bound by the mod's layout to the game's unused `camera_home`), L3 again or B closes; a desktop task view's grid over the dimmed world: the Printing Pod of the asteroid in view, then the game's ten camera bookmarks (every asteroid), then + while one is free, four to a row. Each bookmark shows a picture of the world there without the interface (taken when stored, as the game's screenshot mode hides its canvases for one frame; 320 x 200, raw RGB gzipped since the game's image encoder cannot be referenced, in `mods/config/GravitasToolkit/places/<colony id>/`, named by slot and spot so a moved bookmark shows no stale picture), its number, the room at its centre (the game's room types) and its asteroid; one stored before shows its asteroid's icon. Stick or D-pad move the magenta frame, A goes (the camera to it, switching asteroid as needed), Y stores the current view (on a bookmark: replaces it; on +: the first free slot), X removes the framed bookmark and its picture; a finger taps a tile to go, its X badge to remove, the veil to close. Replaces the colony panel's places row |
| World tap | `SteamDeck` (PlayerController.OnKeyDown / OnKeyUp) | A tap in the world (a left click from the mouse, which is how the Deck hands a tap over; A comes from the pad and is untouched) closes what is open, as on touch screens: the wheels and panels, the management screens, the tutorial or message window, the selection. It reaches nothing in the world: no selection, no tool use. Taps on the interface work as before |
| Touch in controller mode | `DeckTouch` | The game gives the pointer back to the mouse's module only when the mouse moves, and Unity's event system skips the frame it changes modules on: a touch landing then, or while the controller's module is still on, reached nothing (no tap, no drag). Such a press switches the game to mouse mode and is replayed to the mouse's module, through its input override, on the first frame it runs (dropped after 10 frames); a release that came first is replayed with it |
| Long press | `DeckLongPress` | What the keyboard does with Shift, for a Deck without one. With `InstantSwitchToggle` on and nothing in hand, A held 0.35 s on a Switch, Signal Switch or Power Shutoff (the cursor still within 16 px at 800 high), or a finger held as long on one, flips it as Shift+click does (queued while paused), with a light pulse. A's press still selects as usual, a finger's still only closes what is open. A and a finger in the world had no hold before, so no wheel is in the way. The Skills and Research screens need no Shift: a click on a skill that cannot be learned yet queues it, a click on a research while something is researched queues it (`SkillQueue`, `ResearchQueue`) |
| Near misses | `DeckTouch`, `DeckLook.Reach` | With touch on (Steam Deck: touch), a press on nothing a finger can press (the world, a window's background) goes to the nearest button within 30 px (at 800 px high), probed in rings of 8 to 30 px: the press, its drag and its release land on that button, and the world takes nothing. The input log notes each moved tap. Buttons alone in their spot (the gear, the alerts' ×) also have an invisible margin that counts as them |
| Input log | `DeckInputLog` (option `SteamDeckInputLog`, off) | For a problem seen on a real Deck: one line per event in `mods/config/GravitasToolkit/deck-input.log` (4 MB, then moved to `deck-input.old.log`): mouse and touch presses with the interface path under them, the first move after a still pointer, controller / mouse mode switches with the Steam Input actions active when the game switched, the event system's module, the cursor's visibility, the pad's actions as `DeckInput.Filter` gets them, the Deck mode opening and closing, the pointer events the corner buttons, presses and wheels receive (with their button), and the touch replay. On the Deck (the game runs natively) the folder is `~/.config/unity3d/Klei/Oxygen Not Included/mods/config/GravitasToolkit/`, read over SSH |
| Controls page | `Hud/DeckControls`, `Hud/DeckControlsTable` | The pause menu's "Deck controls" row, in the menu's own colours. A drawing of the Deck; every input named in nine situations, pink where it differs from In the world, grey for Steam's own inputs; sub-blocks for the material table and the alert jump. L1 / R1 tab, D-pad down / up the sub-block, B back, touch on tabs, block and Done |

## Cursor and lines (step 2)

`DeckPlacing`, with a building or an area tool in hand:

| Input | Does |
|---|---|
| D-pad | Steps the cursor one cell (held: again after 0.25 s, then 10 a second); the camera follows near the edges. A step puts the game in gamepad mode (its virtual cursor) |
| A … A | Two presses draw a path (pipes and wires) or a box (area tools). A building: a tap places one; A held while the cursor moves draws a line (the game's brush, a step across a started line of tiles is ignored). Held while the cursor moves, the release ends any of them, as with a mouse. A on a refused spot: a double pulse |
| L1 / R1 tap | Placing: the previous / next stocked material (a firm pulse when it wraps); the ghost keeps its turn and the overlay. Cancel, Deconstruct...: the previous / next filter, wrapping with a pulse; under a network overlay the overlay sets the filter and the bumpers zoom. Priority tool: its priority, 1 to Top Priority |
| L1 / R1 hold | Zooms on while held (from 0.25 s, one game zoom step every 0.15 s; the game eases the camera between them), as everywhere: in the world a tap is one step, given to the game at once |
| R4 tap | Rotates a building that turns (the overlays are on R2 in the mod's layout; in Klei's, R4 gives them when nothing turns) |

World pieces, redrawn only when the cell, tool, turn, line, material, filter, priority or camera changes: a white
bracket on the cursor's cell (round the footprint for a building), a gold dot on a line's or box's start, the line's
length or the box's size beside its end, and a chip under the ghost: red with the game's reason when the spot is refused,
else the temperatures under the footprint (and the priority when not 5); with a tool, its name, filter and priority.

Not built from the step 2 spec: the line's acceleration after 8 cells, shortening a brush line by stepping back (the
game's brush does not take plans back), the dig box's red marks, the R5 tool options ring, Y / X keeping a started box,
the camera gliding back on B.

## Something selected (step 4)

| Input | Does |
|---|---|
| R5 tap | `ActionsWheel` of what is selected (with nothing selected: nothing; an open colony panel closes). Settings (when it has a side screen), Priority (L1 / R1 set it at once), the buttons the game's user menu gives it in the game's order, Next (the nearest building of its type on the asteroid not yet shown; the camera goes there) and More: Rename (Steam's keyboard, else the game's name field), Random name for a Duplicant, Codex, the rare user-menu buttons (autorepair, disinfect, rocket restrictions: by the game's sort orders) and Pin. At most eight slots; what does not fit leads More. A release in the centre keeps it open. The cursor stays free: the left stick moves it and the wheel follows what is under it, the right stick (or the D-pad, or touch) aims; the wheel sits on the side away from the cursor (left by default, the details panel being on the right). A one-action ring (a bare cell: Codex) still opens, for its element, mass and temperature |
| R5 hold | The same wheel, held: it stays open on release, A picks. Nothing selected: the thing under the cursor is selected first; a bare cell gives the cell's ring (its element's Codex entry, Pin) |
| D-pad | `DeckFocus`, Settings focus: a white ring on the first control of the side screen (else the details); the D-pad walks to the nearest control that way (held: repeats), ← → move a slider by 5 %, L1 / R1 by 10 %; A clicks the control as the mouse does; B back to the selection; any other button leaves focus, then acts. The cursor stays free: moved away from where the ring left it, A is a click under the cursor and leaves focus |
| L4 tap | A copy of the building under the cursor, else of the one selected, in hand (nothing there: the game's own copy) |
| L4 hold | The game's Copy Settings from the building under the cursor, else the one selected |

Not built from the step 4 spec: the injected title, band and Actions button on the details column; the gold selection
bracket and the `k/n` chip; Y "only this one" and the tab and keyboard rules of Settings focus; our own Copy Settings mode
(the game's tool is used: its marks, box and D-pad jumps are not drawn); the alert and criterion jumps; the tool options
ring on R5; the mode stack (a wheel opened over focus replaces it).

## The material card (step 6)

`DeckMaterialCard`: while a building is in hand (and no wheel is open), a card right of the Build tile, its bottom
36 px above the screen's, 300 px wide, as tall as its content. The game's building grid and material panel
(`ProductInfoScreen`'s parent) are shrunk to nothing in Deck mode; the card and L1 / R1 replace them.

| Part | Shows |
|---|---|
| Header | The building's icon and name; `uses 120 W`, `+850 W max` (generators) or `max 1 kW` (wires); `P7` / `P!!` when the construction priority is not 5 |
| Material | Its icon and name; the stock on the asteroid net of planned orders (`WorldInventory.GetAmount(tag, true)`). None in stock: the category the building takes and "needs 200 kg" in red |
| Values | Machines that overheat: Overheat (the building's plus the element's modifier, with "243° to spare" / "12° too hot" over the hottest cell under the ghost), Melting Point, Specific Heat Capacity, Thermal Conductivity. Tiles, pipes, wires and Drywall: Conductivity, Heat Capacity, Melting Point. Others: Melting Point, Heat Capacity, Conductivity. Conductivity is the building's (element × factor), with "= 4.000 × 1/20" when the factor is not 1 |
| Ranks | Each value among the materials the game's selector offers (its visible toggles: discovered ones, all in sandbox), in stock or not: "3rd highest of 12" from the nearer end, a bar; no rank with one material only. Conductivity: lowest first when the factor is under 1, highest first above 1 or for a heat mover (Aquatuner, Tempshift Plate, Tepidizer, Ice-E Fan, Metal Tile), no bar otherwise |
| Overview | Right under the values (the second ingredient and the cost come below it): every material the game's selector offers for the first ingredient, in its order, five to a row: icon and stock (whole kg, tonnes from 1 t), the one in hand on magenta, those short of the amount greyed with the stock in red (as the game's selector). A touch picks one that may be chosen. At most three rows show, scrolled to the one in hand, with a thin scroll bar; L1 / R1 step through those that may be chosen. Under it L1 and the previous material, the next one and R1 |
| Second ingredient | A turbine's gaskets: name, amount, stock; red when short |
| Cost | During a line: "3 × 200 kg = 600 kg of 1,024.9 t left"; red when short |

Built again only when the building, a material, the priority or the offered materials change (one discovered, one
crossing the amount); the stock, the headroom and the cost follow the ghost's cell and the line, and the stocks are read
again once a second.

Not built from the step 6 spec: the material table (R5 while placing, with its rows, tabs and D-pad); the boiling point
and decor (open points); the column shrinking to the asteroid row while the card is up; an overview for the second
ingredient.

## Wheels (step 5)

| Part | Class | What |
|---|---|---|
| The look | DeckWheelView | A dark disc over a light veil, slots on one ring with their names under them (no button glyphs on slots), a magenta disc behind the aimed slot's icon and a magenta plate under its name, greyed icon and name for what cannot be built or used now, a faint gold ring round the hub when the centre does something, a hub inside the ring (icon, crumb, big name, one value line, a small hint line); L1 and R1 flank a stepped value, a single glyph goes before its line. Slots with an angle of their own stay there, the others share the gaps evenly. The ring grows until no two slots or names touch (the disc at most 768 px across), then long names wrap; the disc fits the names with room to its rim and stays inside the screen. Laid out at stage size like the compact interface |
| Common behaviour | WheelMode | Opens with nothing aimed. Either stick (whichever leans further: the right one aims while the left thumb holds the D-pad; the camera does not pan), D-pad, trackpad (or mouse) and touch aim (a stick or pad reaching the game as cursor movement aims by the direction of its latest movement, so the aim keeps up with the stick); the aimed slot shows by its wedge alone; A or a pad click picks, with nothing aimed the centre; releasing a held opener does not pick (unless `SteamDeckReleasePicks` is on and a slot is aimed at): the wheel stays open, and the opener pressed again closes it. B steps back from All, then closes. Y marks a favourite. L1 / R1 change the aimed slot's value. |
| Overlays | OverlayWheel | R2 hold (R4 in Klei's layout, `DeckInput.OverlayButton`). The favourites (any number; six by default) and All; centre: the last overlay, or the one on goes off. L1 / R1 on Temperature step its legend's modes through the game's own filters (clicked on the legend when Temperature is on) |
| Tools | ToolWheel | X hold. The favourites (any number; six by default) in the game's order and All; centre: the tool last picked here (Dig at first). A pick calls the tool menu's own ChooseTool. L1 / R1 step the shared priority 1 to 9, then Top Priority. In sandbox mode the sandbox tools follow the basic ones. Both rings end with Blueprints when that feature is on (it opens the Blueprints window as the button the game's hidden tool row carries; X held is the long press that reaches it, since every corner button's hold already opens a wheel), a Sandbox mode switch (when the colony allows sandbox) and a Debug mode switch (when the game runs with debug enabled), as the hidden top-left sandbox button and Backspace do; On or Off shows in the centre |
| Screens | ScreensWheel | D-pad hold. Every screen evenly round the ring, clockwise from the top: Skills, Vitals, Database, Research, Reports, Starmap, Red Alert (on / off for the asteroid in view: the game's own Red Alert button sits in the meter row's second line, which the compact interface hides), Priorities, Schedule, Consumables; the order keeps the D-pad's four near their arrows (108°, 180°, 252° with all ten); the options are Menu's (the top bar's gear) and the Duplicant screens together; an amber dot on a screen with news; a modded screen comes last. No centre |
| Favourites | DeckFavourites, DeckFavouriteList | Player settings (SteamDeckOverlayFavourites, SteamDeckToolFavourites), written when a wheel whose favourites changed closes. Y on the first ring dims a slot in place (Y again puts it back); in All it adds at the end. No limit: the wheel grows |

| Build | BuildWheel | Y hold, or a Y tap with a tool or a building in hand (with nothing in hand the tap takes the last building at once, with its skin; a building selected in the world becomes the last one, and while it exists the tap copies it as the game's Copy Building does, materials and rotation included: `DeckWheels.RememberSelected`, from a `SelectTool.Select` postfix). Every build category in its place, locked ones greyed; a category's ring holds up to eight buildings (seven and More). With a tool in hand the centre is the last building, while placing the one before (A takes it). Y in the open wheel searches by name (nothing typed: the last eight). L1 / R1 the construction priority, R4 tap the overlay swap with the wheel kept |

Search uses Steam's modal keyboard (DeckKeyboard) and shows the results once it closes; the mock-up's floating keyboard
with live results is not built (its buttons and dismissal must first be checked on a real Deck).

## Controls page

- Our own window, not a page of the game's Controls screen (adding one means patching `InputBindingsScreen`'s
  `CollectScreens` and `BuildDisplay`, fragile with other mods). It is laid out at 1280 x 800 and scaled to the screen,
  independent of the interface size, on its own canvas in front of the Deck HUD; the pause menu's panel is hidden under
  it and comes back when it closes.
- It opens on the situation the player was in when Menu was pressed. Menu first drops a tool or closes a panel (the
  game's Escape), so a second press within 3 s keeps what the first one saw.
- The labels come from one table: `Hud/DeckControlsTable.Rows.cs` and `Hud/DeckControlsText.cs` were generated from
  the build spec's tables (owner's answers). Edit them by hand now; the text fields stay `LocString`s.
- The situations that do not exist yet in the game (Settings focus, the material table, the alert jump) are described
  as designed; their behaviour comes with later steps.

## Layout (L2 / R2)

`DeckLayout`. The mod ships `steam_input\deck_actions.vdf` (an Input Action Manifest: the game's action set
`MainGameActionSet` with every action name the game asks for, plus a `configurations` block naming the Deck layout for
`controller_neptune`) and `steam_input\deck_layout.vdf` (the Deck configuration). With the option on, on a Deck, a prefix
on `SteamInputInterpreter.Precache` (right after the game's `SteamInput.Init`, before it reads its action handles) calls
`SteamInput.SetInputActionManifestFilePath` with the manifest's absolute path and logs `Steam Deck layout: ...`.

- **Handles read again**: Steam drops and reloads the game's configuration in the background after the new manifest,
  so the handles Precache asks for right after come back invalid (Steam's `logs/controller.txt`: "No cached sticky
  mapping in GetActionSetHandle"), and the game never asks again: every stick and button was dead in 0.8.4, only touch
  worked. A prefix on `SteamInputInterpreter.Update` runs `Precache` again twice a second while the action set or an
  analog handle is 0 (at most 60 s) and logs `Steam Deck layout: action handles read again after N attempt(s).`
- **Changing the triggers**: groups `1` (L2) and `2` (R2) at the top of `deck_layout.vdf`, one `game_action
  MainGameActionSet <action>` line each. The Controls page, the badges and the glyphs read what the triggers send from
  Steam, so nothing else changes.
- **Revision**: both files say `major_revision 3` (Klei's layout says 0; 2 since the stick clicks were dropped, 3 since R2 gives the overlays). Valve's rule: when a player's binding
  disagrees with the major revision of the official configuration, Steam moves the player to the new one. That is what
  puts the triggers in place without the player choosing a layout, and it also replaces a layout the player edited.
- **Steam's session**: Steam keeps the manifest until Steam itself restarts. Turning the option off (or removing the mod)
  gives Klei's layout back after the next restart of the Deck; until then L2 does nothing and R2 toggles the Oxygen overlay.
- **Proton**: the game passes its Windows path (`Z:\...` or `C:\users\steamuser\...`); Proton's `lsteamclient`
  converts it to the Linux path before Steam reads it (`steamclient_dos_to_unix_path`).
- Valve's references: `ISteamInput::SetInputActionManifestFilePath`, the Action Manifest file and the In-Game Actions
  file pages of the Steamworks documentation.

## Open points

- The page has no pager to the game's own Controls pages, and no Reset button (nothing is rebindable here).
- The third tip ("Hold X, A in the centre") waits for the tools wheel's centre slot (not built).
- To confirm on a real Deck (owner): fonts, glyphs for L5 / R5, contrast, vibration, the battery reading, trackpad feel.
- To confirm on a real Deck (owner): Steam takes the mod's layout at the first start (L2 opens the Actions wheel, R2
  gives the overlays and R4 only rotates, the glyphs say L2 / R2), and Klei's comes back after the option is turned off and the Deck restarted.
