# New colony (option `ClusterSetup`)

Code: `src/GravitasToolkit/Features/NewColony/` (model, service, generation patches) and `NewColony/Ui/` (the window).
`Features/ClusterSetup/` keeps the Demolior, Geothermal Heat Pump and Finding Minnow story traits and a small read-only facade
they use.
Feature id `ClusterSetup`, category World generation, `[RestartRequired]`, default on.

## Purpose

New Game opens one window that sets up the whole colony: cluster, seed, starmap, every asteroid, story traits, game
settings, content and remixes. Untouched, it generates exactly what the game would. The colony is an ordinary save that
loads without the mod.

## What the player sees

- **Toolbar**: undo/redo; the starting asteroid (its starmap picture and name: a click opens the choice of the game's
  clusters, one tile per starting asteroid; a pick sets that cluster and applies at once, keeping settings, stories,
  mixing and the Space sheet, the radius grown to the sun's minimum if needed); story traits (the icons of
  those on); content (the small logos of the packs on, the word "Content" when none is); Reroll (new seed, new outer
  asteroids and points of interest around the same start; radius, counts, settings, stories and content stay; disabled
  on a cluster with a fixed seed); a "⋯" More menu: Asteroid size (Spaced Out only), Settings, then "Use the game's
  setup screens". No seed field: seeds and codes travel through presets.
- **Count sliders** (`NcCounts`, Spaced Out only): a chip over the map's top-left corner with the game's starmap, asteroid
  and asteroid-field icons and the three counts. Under the pointer it unfolds into Starmap radius, Asteroids, Points of
  interest, Default and Apply; it folds 0.3 s after the pointer leaves, never during a drag. The sliders set values
  waiting for Apply (Esc over the open sliders drops them; folding applies them); Apply is one undo step for all three,
  radius first. Moving the radius scales the two counts per ring at the setup's own density (the game's clusters have
  about 0.75 asteroids per ring); a count tuned by hand sets that density. Caps: asteroids at the "New colony: most
  asteroids" option (default 30, 10-239), points of interest at 200. Default puts back the cluster's own sizes. Linear
  tracks; the tooltip gives the cluster's own count. Asteroids: added ones are random worlds on free hexes; removal
  takes unedited outer asteroids first, never the start, and moves their landmarks. Points of interest: the seed's removed
  ones come back first, then random harvestable types (no Tear, no artifact); removal keeps edited ones and the Tear to
  the last.
- **Starmap zoom** (bottom left of the map): − / zoom % / + / a target button, 100 % to 400 % in steps of ×1.25; the mouse
  wheel over the map zooms around the pointer; a left drag on empty space pans once zoomed. The target button zooms to 250 % on the
  starting asteroid. The start is always marked (gold hex ring, soft glow, "Start" tag); zoomed away from it, a gold
  arrow on the map's edge points to it (click: go there). Zoom redraws the map at the zoomed size.
- **Starmap** (honeycomb): drag asteroids and POIs; click an empty hex for "Add here" (asteroid, POI, Temporal Tear);
  right-click for the object menu. A one-line band at the top of the map, right of the chip, shows the first error or
  warning, or a message the player did not ask for (landmarks moved, a pack turned off removed things, last generation
  failed). Detail behind "?".
- **List**, two tabs with the game's icon, the words and the count. Asteroids: Starting / Nearby / Distant. Points of
  interest: Nearby (inner half of the rings) / Distant, nearest first, each row with what it gives ("Artifact", or the
  Tear's ring). Per row, reroll and remove on hover (no reroll on the Tear or a point of interest that becomes an
  artifact; the start asteroid cannot be removed); a point of interest row lights its type on the map. "+ Add" and "Add
  random" add to the tab shown. Clicking an object on the map shows its tab. The tab's point of interest count is the
  slider's (a point of interest that becomes an artifact is listed, not counted).
- **Asteroid card** (click a row or map object): asteroid, size, world traits, meteor showers, light & radiation, geysers,
  landmarks. Each opens a chooser with Back / Done / Reset.
- **Geysers & volcanoes** chooser: at the top the total and one bar segment per geyser (grey mandatory, pink forced,
  dim random); then three sections, each with a matching swatch. Mandatory: the asteroid's guaranteed geysers (and
  set-pieces placed when there is room), one locked tile each, "×n". Forced: the geysers the player adds, "n/max" where
  max is the asteroid's random places (its geyser Try pools and random geysers, Geoactive's included); each forced one
  takes a random place (pools first, then random geysers, `ColonyGeysers.Apply`), ✕ removes one, the dashed Add tile
  (search page by name or output) greys out at the limit. Random: "left/max" and small pictures of what a random place
  can become (the pools' types, plus every generic geyser when the asteroid has random geysers; "+n" lists the rest),
  named on hover. Total and Random stay in view; the tiles between them scroll. Forced geysers are placed before the
  pools (priority just above them).
- **Space** (toolbar star button after Content, Spaced Out with `SpaceSun` on): the star on the centre hex (a random
  one when the window opens; None takes it away), eclipses and solar flares, when they start; with a star the card gains a Solar flares row and its light chooser moves the asteroid.
  See [space.md](space.md).
- **Sheets**: asteroid size (the two kinds side by side with the game's category art and a "?"; a click switches at
  once), story traits (incl. Demolior time), point of interest chooser and card (capacity/refill), game settings
  (presets, "?" per row), content & mixing (modelled on the game's Mixing panel).
- **Footer**: the change count and Reset when something changed (Reset returns to the setup the window opened with, so
  it also removes the star); Presets (folder icon ▴), Cancel, Start. Start is
  disabled while any Error exists.
- **Presets** (`ColonyPresets`, `NcPresets`): a list opening upward from the footer; a click loads one (its seed too).
  Hover gives Copy (settings code to the clipboard), Rename, Delete (Undo in the band). Save this setup…, Import… (paste a
  code, see what it holds, name it) and Open folder. Each preset is a `.txt` file holding the settings code in
  `<game's Documents folder>\ColonyPresets\`, like blueprints, so files can be shared as they are.

## Model

- `ColonySetup` holds concrete values plus "chosen" flags. `Refresh` recomputes everything seed-derived (unpinned hexes,
  traits not chosen, remix slots, seeded POIs). The window calls it after each edit.
- Per-asteroid settings live on the asteroid (index = world index), so copies of one world are independent.
- "No change" = `ChangeCount == 0`. Seed and cluster are not changes. Generation is armed only when the setup differs
  from the game's own; settings, stories and mixing are always written to `CustomGameSettings`.
- Undo/redo: `ColonySetupHistory`, deep snapshots with labels. A sheet edits a clone; OK is one step.
- Settings code: `GT1z.` + base64url(deflate(JSON)) of the choices only (`GT1j.` uncompressed fallback). Preset import
  also accepts the game's own coordinate (`ColonyCode`). Hexes the seed does not give back are written too (every
  listed point of interest, asteroids outside their own rings; `n` marks such a hex as unpinned), so a code reloads the
  same map; older codes without them scatter their added points of interest over free hexes from the seed.

| Number | Value | Where |
|---|---|---|
| Starmap radius | 2 to 40 rings (the window's limit, not the game's) | `ColonyStarmap.MinRadius/MaxRadius` |
| Asteroids | at most 239 (the game's); slider up to the option, default 30 | `ColonyCatalog.MaxAsteroids`, `NcCounts.MostAsteroids` |
| Points of interest | slider up to 200 | `NcCounts.MostPois` |
| Size warning | below 80 % (90 % for worlds under 20,000 cells) | `ColonyValidation.SafeMinPercent*` |
| Size info | above 130 %: coarse biomes, slower colony | `CoarsePercent` |
| Story traits warning | more than 5 | `ColonyValidation` |
| Demolior time stops | 10-300 by 10, 325-500 by 25, 550-1000 by 50 cycles | `NcPanels.BuildStops` |
| Random-geyser room | one per 2,500 cells (estimate) | `ColonyGeysers.CellsPerGeyser` |

## How generation honours the setup

1. `WorldgenMixing.DoWorldMixing` prefix: returns a layout with the setup's placements (order, start, radius).
2. `WorldGen` constructor prefix: chosen world traits.
3. `Cluster` constructor postfixes: seasons, fixed traits (light, radiation), geysers, landmarks, sizes.
4. `Cluster.AssignClusterLocations` prefix: every asteroid and POI on its setup hex.
5. New colony: `WorldContainer.SetWorldDetails` (fixed traits are not saved by the game), `HarvestablePOIConfigurator.
   MakeConfiguration` (capacity/refill), `LargeImpactorEvent.GetImpactTime` (Demolior time),
   `LargeImpactorEvent.CreateSpacedOutImpactorInstance` (Demolior's target), `OfflineWorldGen.OnError` (failure reason for
   the band).

Demolior time is stored in the game's own `DemoliorDifficulty` setting as level `GravitasToolkit_Cycles_<n>`.

Demolior on the starmap: the game aims the impactor at world 0 and, until its course is set, at hex (0, 0). Both are the
starting asteroid only when the cluster lists the start first and places it at the centre. Elsewhere (a mini cluster, a
moved start) the impactor found no path, read no time left and landed at once, in the first seconds of the colony, on
world 0's columns; with world 0 hidden the load also showed the error screen. The new impactor is now aimed at its
event's asteroid, course included, before it spawns (`DemoliorStoryTrait.AimNew`). Colonies made before the fix already
had that landing and are left as they are.

## Decisions and why

- No balance limits; only technical ones, each explained.
  owner: "We don't want to restrict anything... we don't care about balance."
- Minimal first view; detail opens on click.
  owner: "I wanna click on something, it opens a modal and I select what I want in it"
  owner: "I'm still bombarded with information when opening the customizer."
- New Game opens only this window; the game's screens stay reachable from the More menu.
  owner: "is there no way to make our cluster manager replace all the initial setup with game settings, space out style and such?"
- The same asteroid may appear more than once (the game copes; the old limit was the model's).
- Landmarks (Tear opener, teleporter ends, gift shop, Experiment 52B) are movable; nothing locks an asteroid.
  owner: "i removed the asteroid with the tear opener and can't add the trait back"
- The teleporter far end prefers a world that places it by itself (a moved copy may not fit): a new set draws one, a
  reroll of its asteroid draws one, and a removal or a draw moves it to one already in the set.
  owner: "I'm often getting the warning 'Teleporter on Irradiated Forest Asteroid may not fit'"
- Simple sliders for starmap size, asteroid count and point of interest count; single asteroids and points of interest
  stay editable. owner: "i want simple sliders for the number of planetoids and POI"
- Presets saved as files in a folder, exported to the clipboard or a file, imported.
  owner: "i want to be able to save presets, export them to clipboard/file and import them" ... "same as blueprint"
- Loading a preset keeps the preset's seed. owner: "Yes keep the seed. Yes fine to move things around"
- The count sliders sit over the map's top-left corner, small until pointed at, and apply on one Apply button.
  owner: "they should be on the top left on top of the map" ... "smaller ... then it expands on hover" ... "there should
  just be one button to apply all the settings at the bottom of the sliders"
- No seed field: one Reroll for everything around the start, and Default beside the sliders for a vanilla-like cluster.
  owner: "we don't really care about seeds for real. Especially with presets. We should just have a button to reroll
  everything while keeping the slider values and one button next to the sliders to reset them to default"
- The starting asteroid is chosen in the toolbar and stays through rerolls; all imports go through presets.
  owner: "the starting asteroid should prob be something stable through rerolls, selected at the top bar. Yes, all
  imports should use presets now"
- The radius carries the counts at vanilla density, per ring. owner: "changing the radius should real time scale the
  number of planetoids and POI" ... "Density should stay the same as vanilla"
- Caps of 30 asteroids (a mod option) and 200 points of interest. owner: "We should avoid going past 30 asteroids, but
  maybe this could be a mod option" ... "30 and 200 as caps should be fine"
- The sliders are open only under the pointer; folding applies. owner: "window should only be open on hover"
- Points of interest are edited in the same list as asteroids; the separate points of interest window is gone.
  owner: "when we want to edit POI it should use that same panel"
- Asteroid size and settings in the ⋯ menu, which only opens windows; no copy/paste of settings codes (presets do it).
  Story traits and content came back to the toolbar as icons. owner: "i think we can put the story traits back next to
  that terrania button" ... "Yes I'd just show the dlc logos". Earlier: owner: "settings and story traits should probably be in the burger" ... "Spaced out classic
  should go to the burger as well. And we don't need the values inside the drop down"; "Space put or classic should be
  asteroid size. Game settings should just be settings"
- The game's own icons next to the words on the sliders and list tabs; "?" kept for help.
  owner: "I mean the sliders icons as well and you can do the same to the right side panel but text and icon"
- One source of truth per fact: the overview never shows what the settings will prevent.
  owner: "if I disable teleporters, will the ui show no teleporter landmark?"
- No floating toasts; messages go in the band.
  owner: "I don't like having windows appear on top of my UI. It should be better integrated, and showing only when necessary."
- Drag on the starmap; click an empty hex to add.
  owner: "a way to move things around by dragging directly on the starmap ... add more POI, edit them, move them around?"
- Per-asteroid size, as warn-and-try. owner: "can we have a way to edit each individual asteroid's size?"
- Story trait settings (Demolior time). owner: "some story traits, at least demolior, have settings."
- No grey qualifiers after untouched values; no DLC labels; no pink change markers; no ✕ where Cancel exists;
  "?" shows its content on hover. owner: "you can remove the grey words."
- Unowned DLC content is absent, not greyed.

## Impossible, and how it is handled

| Wish | Handling |
|---|---|
| Choose which asteroid gets a story trait | Not offered (the game places them; cannot be guaranteed). |
| Exact random geyser types before generation | The chooser shows what each random place can become. |
| Remove a geyser inside a biome set-piece | Shown as fixed. |
| Edit a POI field's elements | Change the POI type instead. |
| Polluted Brine Vent | No template: offered as unavailable. |
| Teleporter far end on a world without a start subworld | `Landmark` error. |
| Remove Ceres' Geothermal Heat Pump while the Geothermal story trait option is on | That feature adds it back; `GeothermalStays` info. |
| A mod segment in the game's coordinate | The game rejects extra parts; our own code carries the rest. |
| Asteroid too small | Warning; if generation fails, the game's error dialog shows, New Game reopens on the same setup and the band gives the reason. |
| Too many story traits | No warning; a trait that fits on no asteroid is left out with a notice (below), never a failed generation. |

## Set-piece story traits

Three set-pieces the game only generates in particular clusters are offered as story traits for any cluster
(`ScenarioStoryTrait`, run by `ScenarioTraitHost`: worldgen trait from YAML, Db story, never picked at random, placed
last and non-fatally, a "not placed" notice in the colony when it does not fit). Finding Minnow and the Geothermal Heat Pump
go on the starting asteroid, else on the teleporter's asteroid, else on the nearest asteroid with room
(`ScenarioStoryTrait.FromStartOutward`: the worlds are generated in that order, `ScenarioTraitHost.OutwardOrder`, and the
host offers them in `SetStoryTraitCandidates` to each world in turn). The teleporter's asteroid is the far end, the
non-start world whose starting base is a warp base (`ScenarioTraitHost.TeleporterWorld`). Nearest: by the planned starmap
when the generation comes from this window (every world on its setup hex), else by the middle of the rings the cluster
layout allows each world (`WorldPlacement.allowedRings`, capped at the cluster's last ring as the game does), list order
among equals. If no world takes one, the colony is generated without it. Demolior's blaster ruins
still go to the first asteroid with room (the impactor itself always targets the start): forced onto a crowded start
they often found no room, and then the Missile Launcher site was lost. On a cluster with several worlds the start-outward ones are offered
to each world before the game's own story traits (which then go to other worlds when it is full); on a single world they
stay after them.

The game's own story traits never fail a generation either while the option is on, through this window or the game's
own setup screens. The game fails the whole generation ("Story trait failure, unable to place on any world") when a
chosen trait fits on no world (`Cluster.GenerateClusterWorlds`, after the last world). The host's `Cluster` constructor
postfix moves them from `unplacedStoryTraits` to its own list, offers them to each world through the same
`SetStoryTraitCandidates` prefix (first, in the game's order, so placement is as the game's), drops each one a world
placed (`RenderOffline` postfix), and after the last world leaves the rest out: removed from `chosenStoryTraitIds` (only
logged), logged, and shown in the colony as "<story> not placed" ("No asteroid had room..."). Nothing else depends on
them: a colony's stories (`StoryManager.InitialSaveSetup`) come from each world's placed story trait ids
(`WorldContainer.StoryTraitIds`), so the colony is one generated without the trait and loads without the mod. The story
setting stays ticked in the colony's `CustomGameSettings` (only telemetry reads it), so the settings code still
reproduces the same colony. The window's rows come from one
table, `ColonyCatalog.SetPieces` (story id, content pack, "the cluster already brings it", victory tag, "left out" flag: the row is the same check box as any story, ticked when the cluster brings it and unticked to leave it out).

| Story | Content | Where the cluster brings it | Victory |
|---|---|---|---|
| Demolior `GravitasToolkit_Demolior` | Prehistoric | Keep/Off row (`RemoveDemolior`) | `DemoliorImperative` clusters only |
| Geothermal Heat Pump `GravitasToolkit_GeothermalHeatPump` | Frosty | Keep/Off row (`RemoveGeothermal`); forced back in Ceres clusters | `GeothermalImperative` clusters only |
| Finding Minnow `GravitasToolkit_Minnow` | Aquatic | Row unavailable ("This cluster already has Minnow.") | Better Together, in any colony with the story |

Finding Minnow places the Aquatic asteroids' three survivor sites (`dlc5::poi/imperative/minnowPOI_A`, `_B`,
`_C_small`) on the starting asteroid, in its Reef, Kelp Forest and Abyss biomes (relaxed filtering, out of the start
biome and its neighbours). The starting asteroid gets each of those biomes it lacks as an extra biome remix, whatever
the mixing settings: the host calls `MinnowStoryTrait` just before and after `WorldgenMixing.DoSubworldMixing`; before,
it notes which cell filters name each of the start world's remix slots (`subworldMixingRules`, the "(Mixing1)" names
the game removes afterwards); after, for each biome still missing (not in the world's own subworlds nor brought by the
player's remixes) it adds the Aquatic remix subworld (`ReefMixing`, `KelpForestMixing`, `AbyssMixing`) as the game adds
a remix: a copy of the remix's `WeightedSubworldName` with the slot's cell counts and its name added to that slot's
filters, but without the remix's template rules (geysers, clams: placed before the world's own templates, three
biomes' worth crowded out the Mini Flipped start's guaranteed teleporters and failed the generation). Slots are used in turn, beside the player's own remixes, which
keep theirs. Everything acts on the generation's own world copy (`MutatedWorldData` clones the world), never on the
cached world data. A starting asteroid without remix slots (TinyStart, The Rock, Helicona, the KleiFest asteroids) cannot
take them. While the sites are not placed, each later asteroid gets the biomes it lacks the same way just before it is
generated (slots recorded for every world before the remixes; biomes added from the `SetStoryTraitCandidates` prefix just
before that world's `GenerateOffline`, which reads the subworld lists when it makes the layout) and the sites are offered
there. A later asteroid takes them only with at least two remix slots and the size of a mini asteroid (128x153,
`MinnowStoryTrait.CanTakeBiomes`): three biomes in a moonlet's single slot could leave its own subworlds short, which fails
the whole generation; a smaller one is offered the sites as it is. An asteroid that got the biomes keeps them even if the
sites then did not fit there.
The worlds must be generated in that order: `Cluster.GenerateClusterWorlds` orders them by distance from the start, but no
world has a location before `AssignClusterLocations` (after the generation), so the order is the cluster's list, where the
mini clusters list the far end before the start. While a start-outward trait is pending, the host's `DoSubworldMixing`
prefix gives each world a stand-in location one more hex from the start per rank of `OutwardOrder` and puts their own back
at the first `SetStoryTraitCandidates`. With no such trait pending the game's order is untouched. If no asteroid takes
them, the colony is generated without Minnow ("Minnow not placed"); `MinnowNoRoom` warns when no asteroid of the setup
has the biomes or can get them. On the mini starts (the mini clusters, about
128x153) the sites still found no room in one of two test generations; the larger starts placed them every time. The change list shows
"Reef, Kelp Forest and Abyss Biomes for Minnow" (kind `Biomes`) on the starting asteroid for the biomes it lacks. The
victory "Better Together" is gated on the
cluster tag `MinnowRecruitedAchievement`; the game's tracker completes it in any colony, and the host makes
`ColonyAchievement.IsValidForSave` and the colony summary's `RetiredColonyInfoScreen.IsAchievementValidForDLCContext`
accept the tag where the colony has the story (`ScenarioStoryTrait.AchievementClusterTag`), so the Printing Pod and the
summary list it.

Validation codes (`ColonyValidation`): errors `NoCluster`, `NoStart`, `StartWorld`, `WorldMissing`, `WorldDlc`, `TooMany`,
`NoStarmap`, `TooFewHexes`, `OffMap`, `HexTaken`, `PoiOnAsteroid`, `PoiMissing`, `TraitMissing`, `SeasonMissing`,
`Landmark`, `NoTearDemolior`; warnings `SizeSmall`, `SizeFixed`, `NoTear`, `NoTearOpener`, `TeleporterMoved`,
`MixingShortfall`, `MinnowLost`, `MinnowNoRoom`, `GeothermalImperative`, `DemoliorImperative`; info `SizeLarge`,
`OutsideRings`, `ExtraTears`, `ManyTeleporters`, `TeleporterOff`, `LandmarkMoved`, `GeysersMayNotFit`, `StoryUnavailable`,
`GeothermalStays`.

## Biome remixes

Remixes from mods. The game reads every `worldgen/subworldMixing/*.yaml` (and `worldMixing/`) of the base content and
of each enabled DLC, mods' files included, and makes a `SubworldMixingSettingConfig` (or `WorldMixingSettingConfig`)
for each file a mod brought (`CustomGameSettings.OnPrefabInit`, `isModded`): id = worldgen path, no `dlcIdFrom`,
`required_content` from the file's `requiredDlcIds` (usually none). New colony lists them like the DLC remixes, after
them; a mod's remix without a name shows its file name, its icon falls back to the biome icon, and its tooltip ends
with the game's "modded setting" line. A remix whose file is not in the worldgen cache is left out (the game's label,
tooltip and icon getters throw without it) and is off in the generation. A settings code or preset naming a remix
that this game does not offer (a mod or option that is off) drops it when read.

New colony (`BiomeRemixes.cs`, part of `ClusterSetup`, so its restart) adds ten base-game biomes that way, without
files: `SettingsCache.LoadFiles(folder, prefix, errors)` postfix, after the base folder (Tundra, Forest, Jungle,
Marsh, Ocean, Oily) and after `expansion1::` (Radioactive, Moo, Swampy, Wasteland; read only with Spaced Out on, and
`requiredDlcIds` Spaced Out). Each remix subworld is a copy of the game's own subworld (`frozen/Frozen`,
`forest/Forest`, `jungle/Jungle`, `marsh/HotMarsh`, `ocean/Ocean`, `oil/OilPockets`, `radioactive/Radioactive`,
`moo/MooCaverns`, `swamp/Swamp`, `wasteland/WastelandBeetle`) under its own name (`<folder>/GravitasToolkit<Biome>Mix`),
tagged `Mixing`, border override cleared, `pdWeight` 1; the entry names it with the biome's own strings and icon
(`biomeIcon<Zone>`). Its `WeightedSubworldName` comes from the default constructor: the `(name, weight)` one leaves
`maxCount` 0, which no remix slot accepts. Ids `subworldMixing/GravitasToolkit<Biome>` (`expansion1::` before the
Spaced Out ones). Not added while Biome Remix Pack (`CGM_MixingPack`) is enabled, so the same biome is never
offered twice (New colony itself stays on).

Only worldgen uses them. A colony keeps its cells; its saved mixing levels name the ids, which a game without them
ignores (as for any mod's remix): checked in game, a colony with Jungle and Oily guaranteed loads and plays
with the option off and without the mod. Guaranteed remixes fail a generation as the DLC ones do when a world's
remix slot gets fewer cells than its count ("Could not guarantee minCount of Subworld ..."; Terrania seed 12345 fails
the same way with Garden, Feather and Wetlands); the game's "try another seed" applies.

Biome Remix Pack with this mod (2026-12-17, a crash was reported): under Moono, Spaced Out and base game, its ten
remixes list, generate through New colony and through the game's screens, and save, with no exception. The crash was
not reproduced; the robustness above (cache check, names, codes) was added for remixes from mods.

## Option off

Restart needed. Off at load: no patch is installed, New Game opens the game's screens (checked in game).
A colony made with a custom Demolior time then reads the game's Default time, as it does without the mod. Turned off
during a session: generation is disarmed at once.

## Known gaps

- Radius 40 works but the game's starmap then runs slower (32 fps against 59, measured under Moono).
- Russell's Teapot is listed as "Encrusted Teapot" (it becomes an artifact in its hex at start).
- Start worlds disable world traits: "roll other traits" gives none, but ticked traits are generated.
- Not built: keyboard focus (Del on a row, arrow keys on sliders).
- Geothermal story trait option off with Ceres replaced (checked in game 2026-11-26): the window warns
  `GeothermalImperative`, the colony generates without a heat pump; with the option on, no warning.
- Finding Minnow is not yet checked in game: placement on a remixed asteroid, the sites' quest, the victory listed and
  completed, the not-placed notice.
- The look after the 2026-11-23 alignment fixes, the cursors and real-mouse drags are not yet confirmed on the original
  player (unknown).

## Tests

| Check | Covers | Status |
|---|---|---|
| Entry and start | entry from New Game, Esc, game's screens, Start, failed generation | Moono 2026-12-03: entry, escape, gamescreens, start:123 pass |
| Generation | real generations (plain, mix, landmarks, classic, fail, radius), `verify` after embark, reload | Moono: plain 128/128, mix 144/144, radius 40 128/128; 2026-12-03 ui (toolbar start, Reroll, sliders, a story on, a pack off through their windows) 141/141, cap (30 asteroids, radius 20) 279/279 |
| Window controls | every control through the window's methods, screenshots | Moono: 202/202 (Spaced Out, 2026-12-03, Reroll and start button), 109/109 (base game, before the 2026-12-03 layout) |
| Pointer | in-process pointer events: count chip unfolds, three slider drags wait for Apply, Apply, folding applies a waiting value; starmap drag; capacity slider | Moono 2026-12-03: 102/102 |
| Layout | baselines, "?" hover, UI scale, sheet views for screenshots | Moono 2026-12-03: baselines at 2560x1440 (100 %, 135 %) and 1280x800 |
| Sliders and presets | asteroid and point of interest counts (landmarks, edited kept, undo), Apply of three waiting values as one step, per-ring scaling, caps, Default, folding applies, presets save/load/rename/delete/import in a temp folder, screenshots | Moono 2026-12-03: 84/84 |

Checked in game (Moono): untouched setup equals the game's generation (9/9 asteroids, 32/32 POIs; game's own screens
65/65), swapped/pinned/duplicated/resized asteroids, geysers, traits, showers, light, moved landmarks incl. teleporter
ends, POI capacity/refill, Demolior on a non-Prehistoric cluster, Classic and base game, save and reload, option off.
Original player: one first look by the owner (2026-11-23), which led to the alignment and "?" fixes above.
