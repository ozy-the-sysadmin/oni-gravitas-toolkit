# Steam Deck: compact interface and controls page

Design of the Steam Deck redesign (feature `SteamDeck`, `src/GravitasToolkit/Features/SteamDeck/`). Built in six steps
from an approved mock-up; this file covers step 1. Steps 2 to 6 (cursor and lines, Build wheel, building wheel and
bumpers, overlay favourites, material cards) are not built yet.

## Principles

- Everything rides on Klei's own Steam Input layout: A = MouseLeft, B = MouseRight, X = Dig, Y = BuildingCancel, D-pad =
  the four management screens, L1 / R1 = zoom, L4 = CopyBuilding, R4 = RotateBuilding, View = TogglePause, Menu =
  Escape, R3 = CycleSpeed. L5 / R5 send ManageResources / ManageDiagnostics once `BackButtons` adds them to the game's
  Steam lookup. A Steam rebind moves our glyphs with it.
- The compact interface keeps its size whatever the game's interface scale: its layers undo the scale (sized for the
  Deck's screen, Q21 a), and the game's meter row moved into the bar is corrected the same way. The game's own windows
  still follow the setting.
- A tap is under 0.25 s, a hold longer, the same for every button. `DeckInput` filters every controller event
  (`KInputController.QueueControllerEvent`); a tap the mod held back is replayed to the game.
- The game's HUD parts are scaled to 0 or faded through a `CanvasGroup`, never deactivated: their logic still runs.
- No wheel, panel or list over a modal screen (pause menu, dialogs, the mod's windows).

## Parts (step 1)

| Part | Class | What |
|---|---|---|
| Top bar | `Hud/DeckTopBar` | Time and speed, the asteroid's meters (the game's own row moved in), system plate, screens plate, alerts plate |
| Corner buttons | `Hud/DeckTiles` | Build, Overlays (R4), Tools (X), with their glyphs |
| Column | `Hud/DeckColumn` | The asteroid's diagnostics (up to four) and five pinned resources; shrinks to a chip while a building is in hand |
| Colony panel | `Hud/DeckColonyPanel` | R5 tap. Asteroid strip (L1 / R1 preview another, A goes), places (Printing Pod, the game's ten camera bookmarks, Y stores one), diagnostics with their criteria, pins; "See all" pages for every resource (Y pins; a search row types a filter on Steam's keyboard) and every diagnostic (A cycles its setting) |
| One-time tips | `Hud/DeckNudges` | Once per profile, at the cursor: three B presses within 1.5 s ("Hold B: back to the world"), an R4 hold released on the overlay a tap would have given ("Tap R4 to swap back"). The ids shown are kept in the player's settings |
| Alerts list | `Hud/DeckAlerts` | View hold. Red Alert first, then the game's notifications, red first; A goes to the cause, Y dismisses a message |
| Controls page | `Hud/DeckControls`, `Hud/DeckControlsTable` | The pause menu's "Deck controls" row. A drawing of the Deck; every input named in nine situations, pink where it differs from In the world, grey for Steam's own inputs; sub-blocks for the material table and the alert jump. L1 / R1 tab, D-pad down / up the sub-block, B back, touch on tabs, block and Done |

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

## Open points

- The page has no pager to the game's own Controls pages, and no Reset button (nothing is rebindable here).
- The third tip ("Hold X, release in the centre") waits for the tools wheel's centre slot (not built). The double
  vibration pulse exists in `DeckHaptics` and waits for the building ghost (step 2).
- To confirm on a real Deck (owner): fonts, glyphs for L5 / R5, contrast, vibration, the battery reading, trackpad feel.
