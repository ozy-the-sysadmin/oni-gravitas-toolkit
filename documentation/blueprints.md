# Blueprints

Option `Blueprints` (on by default), with `BlueprintsSignName` (on) and `BlueprintsCreatorName` (empty).
Code: `src/GravitasToolkit/Features/Blueprints/` (core), `Placement/` (placing), `Ui/` (windows, renderer, capture tool).
Category Buildings. Nothing is saved in the colony.

## Purpose

Four pillars, set at the start:

1. Capture an area of a colony into a blueprint.
2. A library of blueprint files, in nested folders, that can be shared.
3. Place a blueprint as normal build orders, all layers or chosen layers.
4. A viewer to build a blueprint by hand.

## What the player sees

- A **Blueprints button** at the end of the bottom-right tool row, after a thin separator. No hotkey.
- **Selector**: a sidebar docked at the right edge. Command bar: Capture (pink) | New folder, Import, Open in Explorer, Sort.
  Search box. Tree of folders and blueprints with a quiet `W×H` fact per row; `⋯` on hover. Row menus at the cursor.
  Drag and drop between folders. Keys F2, Del, arrows, Enter. The Resources and Diagnostics panels hide while it shows.
- **Capture tool**: a drag box with a hover card (`W × H · N parts · N cut by the edge`). Release opens the capture in
  the viewer's edit mode, not saved yet; its Save opens the Save dialog (name, Created by, folder, layer chips with
  counts; Back / Save). The suggested name is the room type that
  fills most of the box when rooms cover a third of it or more ("Barracks"), else the most numerous building ("Wash
  Basin setup").
- **Viewer** (opens on Details, 600×440 default, resizable, can be slid mostly off screen by its title; a double click
  on the title puts it back where it opens): layer bar (All + present layers), the drawing in the game's own art, zoom − + Fit, Place button.
  Side bar tabs: **Details** (part card, facts, what it needs and makes, circuits, Show in Explorer), **Steps** (build order
  per layer, session ticks), **Materials** (As saved / Most in stock, swap one material for another), **Place** (Mirror,
  dig open space, outline only, keep placing, apply settings; last-placement counts, Undo last placement, Remove outlines).
- **Edit room** (the viewer's Edit button; "Edit in a room" on a fresh capture): the blueprint stands finished in a
  temporary walled world, the colony paused and its interface hidden. There: the build menu (everything unlocked, built at
  once, no priorities), the overlays, building settings, and a bar top left with Move, Remove, Disconnect, Undo, the layers
  Move and Remove take (an overlay picks its own), Cancel, Save as copy, Save. Move lifts the parts dragged over onto the
  cursor; a click puts them down, Escape puts them back. Leaving with unsaved edits asks once.
- **Edit mode** (every fresh capture, and the Edit button where no room fits, as in the base game): a drag over the
  drawing, or a click, removes the parts it touches, in the picked layers only; the other mouse buttons pan. Pipes and
  wires that ran into a removed piece end there and the blueprint shrinks to fit. Undo (Ctrl+Z over the drawing), Save,
  Save as copy; closing with unsaved edits asks once. The colony is never touched.
- **Placement**: a ghost on the cursor; green = will be ordered or already there, red = blocked, grey = unavailable,
  yellow cross = dig order. Priority row shown. The rotate key (default O) mirrors.

## Model

| Item | Rule |
|---|---|
| File | `<name>.blueprint.json`, JSON, `"format":"oni-blueprint"`, `"version":1`. One part per line, settings keys sorted (deterministic). |
| Share text | `ONIBP1:` + compressed text; whitespace and line breaks ignored when pasted. |
| Library | `Documents\Klei\OxygenNotIncluded\BlueprintLibrary\` (the game's Documents folder), real folders on disk. Names ≤ 64 chars, depth ≤ 8, paths ≤ 259, ≤ 10,000 nodes scanned. |
| Delete | Moved to a hidden `.bp-trash\<session>` folder; Undo until the library closes; purged at the next start after a crash. |
| Header | Fields `name, notes, creator, startAsteroid, startAsteroidId, saved{game, cycle, utc, mod}, size{w,h}`. |
| Part | `id, x, y, rot?, el[], facade?, conn?, set?{}, name?, dlc?[], planned?, w?, h?, L?`; (0,0) = bottom-left. `w/h/L/name` are written for DLC or mod content so a reader without it can draw a placeholder. |
| Other blocks | `context` (natural rock/liquid cells, palette of up to 62 symbols), `carried` (what pipes held), `ports` (open ends cut by the box). |
| Layers | tile, back, bld, liq, gas, conv, pow, auto (build order). Transit tubes sit under Buildings, as in the game's filter. |
| Limits on read | file 4 MB; text 2,000,000 chars; inflated 8 MB; size 1-256 each way; 20,000 parts; strings 256 (notes, setting values 1,024); 32 settings per part; JSON depth 16; 8 materials; 8 DLC ids; 4,096 carried and ports. |
| Reading | Newer version refused; unknown fields ignored; a bad part is dropped and counted (the file still loads); missing defs, materials, facades are kept as data. |
| Capture | Box clamped to the world and to 256×256. Construction sites included, flagged `planned`. Replacement sites skipped. Pipe joins pointing out of the box cleared and recorded as ports. |
| Creator | `BlueprintsSignName` off: none. On: `BlueprintsCreatorName`, or the platform (Steam) user name when empty. Editable or clearable per blueprint in the Save dialog. |

### Settings

23 converters (`SettingsConvertersBuiltIn.cs`), each a copy of the game's own Copy Settings handler, clamped to the
target: Filterable, FlatTagFilterable, TreeFilterable, Threshold, ActivationRange, Capacity, Timer, TimeOfDay, Counter,
GateDelay, LogicSwitch, CircuitSwitch, Door, SweepOnly, Valve, LimitValve, CritterSensor, Automatable, Name, Fabricator,
Incubator, Direction (mirrorable), RibbonBit. Keys are `<Id>.<name>`.

On placement the settings go into the site's vanilla `Constructable.reconstructableState` (filtered: only registered
converter ids, ≤ 32 keys, a `Filterable` tag only if it is one of that building's own options). When the site finishes,
a `BuildingDef.Build` postfix queues the building and the converters apply once it has spawned (dropped after 600 frames).

### Placement

- Uses the game's own calls: `BuildingDef.TryPlace`, `TryReplaceTile`, utility masks set on `KAnimGraphTileVisualizer`.
- Order: tiles, background, buildings, liquid, gas, conveyor, power, automation; then y, then x.
- A utility gets its saved joins, reduced to neighbours placed now or already there. Existing pipes are joined only where
  the blueprint joins them. Nothing else auto-joins.
- Same building in the cell: "already there", even in another material. Other utility kind in the cell: blocked.
- One-per-asteroid buildings refused when the world has one.
- Undo stack of 10 placements; Undo cancels sites and digs still unfinished.
- Instant build (sandbox or debug): parts built finished; parts on a tile of the same placement retried every 10 frames
  for 300 frames.
- Mirror is offered only when every part in the chosen layers is mirror-safe (a mirrored orientation, or 1 cell wide, or
  unrotatable with no ports); otherwise the tooltip names the blocking buildings.

## Decisions and why

- owner: "The blueprint selector should be a sidebar with folders/files in list form, not full icons."
- owner: does not want to be "bombarded with information". The viewer is small, resizable, values first.
- owner: "it would be handy do be able to select multiple layers to place" — one layer selection drives the drawing,
  the button ("Place 3 layers") and the ghost.
- owner: "i'd rather the selector open on the right side" / "slide the window out of the screen" — sidebar on the right,
  parking.
- owner: "the bluepriont slector should disappear when we select a blueprint and only reappear when we close the mini
  window, not when we place it".
- owner: "in blueprint details, i would like the name of the starter asteroid and name of player that created it" —
  hence `startAsteroid` and `creator` in the file.
- owner: "clicking "place" in blueprint should close the window if "All" layers were selected. If only one layer was
  selected, we want to hide until it is placed" — and the dig/outline/settings switches live in the Place tab.
- owner: "in the materials tab we could have an option for swapping one material for another" — session only.
- owner: "there should be a way to open the folder in windows explorer to show the user the files if they want to share them".
- owner: "I don't like having windows appear on top of my UI. It should be better integrated, and showing only when
  necessary." — no toasts. Messages go in a reserved 24-unit status line at the bottom of the selector, inside dialogs,
  or in the Place tab. Only an All-layers placement with parts left out posts an entry in the game's notification list
  (click opens the blueprint on its Place tab).
- owner: "there are things around it that i did not want to capture. I should be able to remove those left side ladders
  from the tool without editing the colony for real" — edit mode. Then: "it just removes things. i want to be able to move
  things, remove some, sometimes only in one layer, change materials, change automation settings" and "only basic tools,
  not a real colony: building tools and overlays" — the edit room.
- Edit room: parts nobody touched are saved exactly as the blueprint had them, and parts of a missing DLC or mod stay in
  it. No sandbox brushes: a blueprint holds no gas, liquid or solid ground.
- Library in the game's Documents folder, not under the mod's config: players can find and share the files.
- Blocked parts: place what fits and report the rest, as the build tool does. No automatic deconstruct of what is in the way.
- Settings in `reconstructableState`: a vanilla field, so a save with unfinished blueprint sites loads and finishes without
  the mod (only the game's own `Filterable` and `Grave` read it; no `Grave.` key is ever written).
- No hotkey: Shift+B is the game's sandbox Brush key; a rebindable action was not added.
- Mirror uses the game's rotate key, not F (F opens Consumables).
- Parts of a DLC the player lacks: grey box "Unavailable building", never named or drawn. Missing-mod parts: box with "?"
  and the stored name. Undiscovered materials are never named.

## Impossible, and how it is handled

| Limit | Handling |
|---|---|
| Rotating a whole blueprint (floor/ceiling rules, most buildings cannot rotate) | Not offered. Mirror only. |
| Mirroring a building whose ports would land on the wrong side | Mirror refused; blocking buildings named. |
| Logic-port overlap needs a live preview object | Not tested; the game then flags the building with invalid ports. |
| Gantry and below-rocket-ceiling buildings (the game's checks need a preview object) | Refused at prepare as not buildable. |
| Instant-build replacement (tile over ladder) | Blocked under instant build; normal placement replaces as the game does. |
| Kanim that cannot be composed, tile with no atlas match | Dim box with the building's icon; one log line per anim. |
| The edit room needs free space in the game's grid, which only Spaced Out has (where rocket interiors go) | Edit removes parts from the drawing instead. |
| The edit room is a world, and worlds are saved | Saving is blocked while it is open (the game's own save blocker); leaving destroys it. |
| Option off | Button and windows gone, files untouched. The capture tool stays registered in the tool list (inert). Settings of unfinished sites other than the filter are lost if they finish while off. |

## Known gaps

- Original Blueprints mod importer: not done.
- Port label editing UI: data exists, no UI.
- Ghost uses build-menu icons and tinted cells, not the buildings' art.
- Viewer texture ≤ 2048 px a side: a 256-cell blueprint looks soft when zoomed in.
- Not drawn: tile decor strips, shine, lighting, material tints.
- Search matches blueprints only, not folder names.
- Under Moono a 1-px vertical line ran from the viewer down through the world; not checked on the original player.
- Big blueprints (200×100): click and cursor-move cost not measured.
- macOS/Linux: compressed share text and Reveal not checked.

## Tests

Checked in game:

| Check | Covers | Status |
|---|---|---|
| Selector and viewer | selector through the toolbar entry, library actions through the UI layer, viewer layers and tabs, geometry restored | Pass 31/31 under Moono |
| Edit mode | a capture cleaned up, saved, edited again with undo, copy, discard; real mouse drags | Pass 33/33 under Moono |
| Edit room | open, remove by layer, move, build, materials, settings, undo, save, copy, unsaved capture, Escape, keys, option off inside; the colony's figures before and after; 1280x800, Deck interface, base game | Pass under Moono |
| Placement | orders per layer, materials, rotation, joins, settings on sites, instant build, undo | Pass 151/151 under Moono (needs research done and Sandstone/Copper discovered: `Lab1 unlock:SandStone,Copper`) |
| Screenshots: `tools/tests/UiShots.cs` (`bp:setup`, `bp:view`, `bp:tab:*`, `bp:close`) | leaves the windows open for screenshots, temp library | Screenshots taken under Moono |

None of these writes into the real `BlueprintLibrary`.

Not yet confirmed anywhere: the look and real-mouse behaviour on the original player; save with unfinished blueprint
sites loaded without the mod (proved from code only); converters one by one against vanilla Copy Settings; drag and drop,
keyboard and the notification entry with real input.
