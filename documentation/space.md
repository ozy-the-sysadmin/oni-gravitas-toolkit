# Space: the Expanded starmap switch

Every feature in this file runs only while `ExpandedStarmap` is on (off by default, restart to turn on) and the game
runs Spaced Out: each one's `IsWanted` goes through `ExpandedStarmap.On`, which also needs the switch installed (on at
load), so turning it on takes effect for all of them at the restart and turning it off works at once. Their own switches and settings carry
`[FeatureOption("ExpandedStarmap")]`, so the options window shows them as settings of one Expanded starmap card and
drops their own cards. Off at load, `SpaceSchematics` installs only `KeepWhileOff` (saved parts come back as the
game's modules); the others install their patches inert. New colony's Space sheet shows only while the sun feature is
active, so it is hidden too. "More space POI information" (`SpacePoiInfo`) is separate.

Placement on New colony's map: the discoveries, anomalies, vault, ark and wormholes are rolled on a `SpaceMap`
(`Features/Space/SpaceMap.cs`), made from the live grid or from a New colony setup. New colony draws what
`SpacePreview` rolls on the setup's map (blurred with the rest until Show starmap); the colony keeps that map in
`SpaceColonyData` (`map*` fields), and the in-game placements use it, so they land on the hexes New colony showed
(checked in game 2026-12-15: 14 of 14). A colony made without New colony, or before the map was kept, rolls on the live
grid as before.

# Space: the sun, eclipses and solar flares

Spaced Out only. Two features, both off-effect free for a colony made without a star:

| Feature | Option | Code |
|---|---|---|
| The sun | `SpaceSun` | `Features/Space/SpaceSun.cs`, `SunEntity.cs`, `SpaceRules.cs`, `SpaceArt.cs`; New colony: `Ui/NcSpace.cs` and hooks in `Features/NewColony/` |
| Eclipses and solar flares | `SkyEvents` | `Features/Space/SkyEvents.cs`, schedules in `SpaceColonyData.cs` |

Texts: `SpaceText.cs` (string table key `SPACE`). Art: `src/GravitasToolkit/space/sun_<class>[_116|_32].png`, edits of
the game's own sun, shipped next to the DLL and loaded by `SpaceArt`.

## What the player sees

- **New colony, Space sheet** (toolbar star button after Content): four star tiles (None, Red dwarf ×0.75 light,
  Yellow ×1, Blue-white ×1.25); Eclipses and Solar flares (Off / Calm / Normal / Wild); Events start (After first launch,
  At once, At cycle n). OK is one undo step. Each new colony starts with a random star; None is the game's own colony.
- With a star: the sun on the centre hex of the New colony starmap (nothing can be placed there); asteroids re-placed by
  climate; the asteroid card shows lux, rads and the distance from the sun, and a Solar flares row (None / Mild / Strong,
  rolled from the distance unless chosen); the light chooser has one step slider each for light and radiation, and
  picking a step moves (and pins) the asteroid to the nearest hex at that distance.
- Warnings, never errors: a required world missing (band with "Add <name>"), a world placed against its climate (a frozen
  world near the sun, a hot one far away).
- In game: the sun on hex (0,0) of the starmap, revealed from the start; rockets path around it and cannot target it;
  every planetoid label carries a second line with its lux and rads (warm colour during a flare, "Eclipse" during one),
  and names stay visible zoomed out. The planetoid's panel (World traits) adds Eclipses (every n cycles), Next (in x
  cycles / Now / After the first launch) and Solar flares rows; light and radiation rows show the current values during
  an event. A notice stays up while an eclipse or a flare runs on a world with Duplicants.

## Rules

- **Distance share** `u` of a hex: the share of the map's area inside its distance from the sun, from 2 hexes (u = 0) to
  the rim (u = 1): `u = (d² − 2²) / (R² − 2²)`, `R` = radius − 1, `d` the hex distance in whole rings (`SpaceRules.AreaShare`).
- **Light and radiation**: geometric from 100,000 down to 10,000 lux and from 400 down to 62 rads over `u`, times the
  star class (red ×0.75, blue ×1.25). Calibrated so a yellow star's asteroids, spread evenly over `u` as placement
  spreads them, average what the Spaced Out worlds' own traits average: about 40,000 lux and 180 rads (a starting
  asteroid in the base game: mostly 125 rads, 20,000 to 40,000 lux). Then snapped (log scale) to the game's FIXEDTRAITS steps; radiation capped at 500.
  Written into each world at generation as its sunlight and cosmic radiation fixed traits, so the colony keeps them without the mod. The asteroid's
  own light setting is ignored while a star is on.
- **Placement** (`SpaceRules.Place`, run on every refresh of the setup): one random spot per equal-area distance band
  (the first and last bands a quarter wide; best of 16 candidates inside the band, far from those taken), sorted by
  distance; pinned asteroids take the spot of their own distance; the others, hottest first (`SpaceRules.HeatTable`, by
  world name), take the nearest spots. No exception for the start. Then points of interest over the free hexes by best
  candidate; the Temporal Tear where u ≥ 0.75.
- **Required worlds** with a star: Water, Superconductive (Niobium), Marshy and Tundra asteroids. A new random set keeps
  them; removing one gives the warning.
- **Radius**: at least 8 with 10 or more asteroids; turning a star on raises it and says so.

## Sky events

- Schedules follow from the colony's seed and each asteroid's hex (`SpaceColonyData`), so they are known in advance and
  shown in the panel. Nothing changes the worlds' stored values: `TimeOfDay.UpdateSunlightIntensity` is postfixed to
  multiply each world's current light and radiation by a factor (eclipse: light 0; flare: both × 1.5 or × 2 scaled by
  the level), and the sky tint of the world in view follows its light factor.
- Eclipses: every 36 / 24 / 15 cycles (Calm / Normal / Wild) ± 20 % per asteroid, lasting 0.12 / 0.2 / 0.3 cycle from
  30 % of the day. Light only; radiation stays.
- Flares: about every 40 (Mild) or 25 (Strong) cycles × 1.5 / 1 / 0.6, ± 15 %, a quarter cycle at a time of day drawn per
  flare. Nothing breaks.
- Start: after the first rocket leaves the ground (checked every 4 s), at once, or at a chosen cycle.

## Saves

- `SpaceColonyData` (a `KMonoBehaviour` on the SaveGame object, `PrefabComponents.KeepOnSaveGame`), added only when a
  colony is generated with a star: star, seed, settings, the cycle events started, asteroid hexes and flare levels.
- The sun entity is never saved: made on load, removed when the option goes off.
- Without the mod the colony loads and plays; the worlds keep their light and radiation; the centre hex is empty.

## Option off

- `SpaceSun` off: no Space sheet, no sun, plain labels, rockets may fly through the centre; worlds keep their light.
  On again: all of it comes back (live, no restart).
- `SkyEvents` off: every factor back to 1 within 4 s, notices removed. Turning `SpaceSun` off also stops the events.

## Art to request

The three sun pictures are the only new art. A starmap glow or corona around the sun, and a flare state of the sun
picture, would be Gemini edits of the same sun (none asked for yet; no rings around the sun, ever).

## Known gaps

- Rocket interiors keep the game's light (no events inside rockets).
- A solar flare does not show on a surface: the light doubles but a lit surface already looks fully lit (with or
  without the Darkness feature) and the sky tint only follows factors below 1. The flare is seen through its warm
  panel label and its notice. Checked in game (Moono, 2026-12-11): a normal day, a forced eclipse with Darkness off
  (the sky turns to its night look, the ground keeps the game's lighting), with Darkness on (the surface goes dark),
  and a flare at x2 (lux 38 000 to 76 000, no visible change). Darkness reads the world's current light every frame,
  so it always sees the factored value.

# Space: discoveries, space traits and the cryo pod

Spaced Out only, colonies made with a star.

| Feature | Option | Code |
|---|---|---|
| Discoveries | `SpaceDiscoveries`, `SpaceDiscoveriesAmount`, `SpaceDiscoveriesCryoPod` | `Features/Space/SpaceDiscoveries.cs`, `SpaceDiscoveriesData.cs`, `SpaceMarker.cs`, `DiscoveryPlacement.cs`, `DiscoveryEvents.cs`, `DiscoveryRewards.cs`, `SpaceCrew.cs`, `SpaceCryoPod.cs` |
| Space traits and colony bonuses | `SpaceTraits` | `Features/Space/SpaceTraits.cs`, `SpaceTraitPatches.cs`, `SpaceBonuses.cs` |

Texts: `SpaceDiscoveriesText.cs` (`SPACE.DISCOVERIES`), `SpaceTraitsText.cs` (`SPACE.TRAITS`), `SpaceCryoPod.cs`
(`SPACE.CRYO_POD`).

## What the player sees

- A discovery hex shows nothing until it is fully revealed; then "Unknown signal" (a question mark) and a notice.
- A rocket in the hex identifies it (derelict ship or cryo pod art, name, a notice). So does an operational telescope
  (either kind) whose reach covers the hex: radius 3 or 4, +1 with Survey data.
- A crewed rocket stopped there raises an event notice, again when its requirement becomes met; the starmap details
  panel has "Open event". The event says what it needs, how far along it is, and greys the option with the reason;
  "Let me think about it" leaves, nothing is ever lost.
- Requirements: bring 500 kg Steel in the cargo bays (used up), park 2 cycles, or a Duplicant aboard with a skill
  (Improved Construction II; Medicine Compounding for a cryo pod).
- Derelict rewards: a stash by tier (steel, metals, plastic, fullerene or niobium, data banks) left in the hex for the
  cargo bays, plus one of: a flight log (reveals the two farthest hidden discoveries), a space trait for a chosen crew
  member, a colony bonus, or a Vacillator recharge item.
- Cryo pod: wakes Orrin or Vesna (own looks, Ancient Knowledge, +5 every attribute, a space trait, 3 skill points),
  who joins the crew and the colony.

## Discovery log

A panel in the starmap's bottom-left corner (`Features/Space/DiscoveryLog.cs`), part of this option, shown only on the
starmap in a colony with discoveries. Built from the parts of the starmap's right-hand panels (`PinnedResourcesPanel`:
title bar, fold arrow, rows), with 44 px rows for touch.
- Title: explored / all discoveries of the kinds that are on, the hidden vault included, so the goal never moves. Its
  arrow folds the log to the bar; the choice is a player setting (`SpaceDiscoveriesLogFolded`).
- Rows: the nearest unread signal (distance from the home asteroid, in hexes, and the unread count), each identified
  discovery with its picture and need (`DiscoveryEvents.Need`) and parked time, then "Explored" and "Bonuses and
  traits" counts that open their list in place (one at a time), code fragments (vault on) and schematics (schematics on).
- A tap on a discovery row selects its marker and moves the starmap there (the notices' `ShowOnStarmap`).
- Rebuilt once per second while shown; the body stops at 55 % of the screen's height and scrolls.

## Rules

- Placement once per colony, seeded: empty hexes not next to an asteroid, at least 2 from the centre; count by amount
  (4 / 7 / 10 on a 12-ring map, scaled by area); thirds by distance from the start are tiers 1-3; cryo pods (1, 2 on
  Many) on tier 2 or more; Vacillator recharges (1, 2 on Many) on the highest tiers.
- Checked every second: reveal, identification, parked time, crew aboard.
- Space traits: Star pilot +5 Piloting (Space navigation); Steady hands +20 % space harvesting; Void lungs -40 % oxygen
  inside rockets (not with Deeper Diver's Lungs); Lead-lined +25 % radiation resistance; Sun-hardened never sunburnt;
  Navigator +50 % telescope speed and the rocket's sight radius 3. Never in the Printing Pod or Vacillator pools.
- Colony bonuses: Star charts -10 % fuel per hex; Harvest techniques +10 % space harvesting; Survey data +1 telescope
  radius; Field resonance +10 % space POI recharge.

## Saves

- `SpaceDiscoveriesData` on the SaveGame object (`PrefabComponents.KeepOnSaveGame`), added the first time discoveries
  run in a colony with a star: the records (as JSON) and the bonuses. Markers are never saved.
- Woken Duplicants use mod personalities (`Core/ModPersonalitySaves.cs`): saved under a base-game stand-in, so without
  the mod they load and play under their name.
- Without the mod: loads and plays; stashes stay in the hexes; space traits do nothing.

## Option off

- `SpaceDiscoveries` off: markers and notices go, nothing new is placed; records stay and come back when on again.
  `SpaceDiscoveriesCryoPod` off hides cryo pods only.
- `SpaceTraits` off: traits and bonuses stay recorded but do nothing (live, no restart).

## Art to request

Found derelicts, cryo pods, the vault and the ark have their own starmap pictures, one static kanim
(`anim/gravitas/gt_space_markers`, built by `tools/SpaceArt/space_markers.py` from the approved Gemini cut-outs; the
art job is local). Seven derelict pictures (research ship, cargo tug, mining drone, observatory, comms relay, fuel depot,
station section) are dealt from a shuffled deck at placement, so a map repeats one only past seven derelicts; the two
cryo pods have one each. A derelict's name follows its picture ("Derelict fuel depot"). Unknown signals keep the game's question mark. The events reuse the game's event pictures.

## Known gaps

- The amount is a mod option, not a Space-sheet setting.
- Cargo bays collect the stash only for the materials their filter allows (game behaviour).

# Space: anomalies, Gravitas stations and the vault

Spaced Out only, colonies made with a star; part of the discoveries (same saved data, same tick).

| Feature | Option | Code |
|---|---|---|
| Anomalies | `SpaceDiscoveriesAnomalies` | `Features/Space/SpaceAnomalies.cs` |
| Station fragments and the vault | `SpaceDiscoveriesVault` | `Features/Space/SpaceStations.cs` |
| Schematic rewards (hook) | none | `Features/Space/SpaceSchematicRewards.cs` |

## What the player sees

- Anomalies: 2 / 3 / 4 per colony (by amount, scaled by area), a glowing crack in space, "Unknown signal" first like any
  discovery. Requirement: a rocket with a research module parked there 3 / 5 / 8 cycles by tier (the time counts with
  or without crew, only with the module; the marker's panel shows "Studied: x / n cycles"). A crewed stop opens the
  event. Reward: tier 1 lore (50 %) or a colony bonus; tiers 2-3 a schematic (50 %), lore or a colony bonus.
- Lore: the next locked Gravitas journal, research note or e-mail, with "Read it" opening it in the database.
- Gravitas stations: the first crewed stop at each of the game's Gravitas space stations gives a code fragment (an
  event notice, "n of 3"). With fewer than 3 stations in the cluster, tier 2-3 derelicts give the missing fragments.
- Third fragment: the vault's hex is revealed with a gold marker and a notice. Opening it needs 10 Data Banks in the
  rocket's modules (used up) and a Duplicant aboard who knows Astronomy. Contents: 500 kg Niobium and 200 kg Fullerene
  left in the hex, a lore record and a colony bonus.

## Schematic hook

`SpaceSchematicRewards.Grant` is a `Func<DiscoveryRecord, string>` the schematics feature sets at start; it answers
null while that feature is off. It receives the anomaly's record and grants the schematic the colony's deal gave it
(anomalies with a schematic reward are dealt first, within the six; one placed after the deal draws from what is
left). It returns the unlocked building's name, or null when
nothing was granted (feature off, known already, six dealt): the reward is then 20 Data Banks left in the hex.

## Saves

- `SpaceDiscoveriesData` gains `anomaliesPlaced`, `vaultPlaced` and `fragments` (`station:r,q` or `derelict:id`);
  anomaly and vault records are ordinary records (`Anomaly` with requirement `Study` and extra `Schematic`, `Lore` or
  `Bonus`; `Vault` with requirement `Bring`). Lore unlocks are the game's own (profile-wide, as when a Duplicant reads a journal).
- Without the mod: loads and plays; items stay in their hexes.

## Option off

- `SpaceDiscoveriesAnomalies` / `SpaceDiscoveriesVault` off: their markers go and nothing new is placed or counted;
  records and fragments stay and come back when on again (live, no restart).

## Art to request

The anomaly marker has its own still picture, a glowing violet crack (`gt_anomaly`, built by
`tools/SpaceArt/anomaly.py` from the approved cut-out); the vault its own sealed-vault picture
(`gt_space_markers`); the events reuse `warpworldreveal_kanim` (anomaly) and `printerceptordiscovered_kanim` (vault,
fragments).

## Known gaps

- The sky darkening during an eclipse was not looked at on a surface in game yet.

## Fields, comets, forecasts and rocket solar panels

Four more options (Spaced Out only, "World generation" category, live toggles), in `Features/Space/`:

- **`SpaceFields`** (`SpaceFieldsConfig`, `SkyVariety`, `SpaceFields`): new harvestable points of interest, built as
  `HarvestablePOIConfigurator` types with their own prefabs (`GravitasToolkit_<Name>`), so they behave like the game's
  fields (drillcone, gas cargo, capacity and refill in the panel).
  - Small slow fields: Lime, Fossil, Peat, Abyssalite. 4-6 t, refill 100-150 cycles (Peat 50-100).
  - Gas anomalies: Hydrogen, Chlorine, Methane, Oxygen. 10-20 t, refill 50-100 cycles; they refill three times as fast
    while the nearest asteroid is in eclipse or a comet is in the sky.
  - Mixed fields: Nickel-Iron Shard (iron ore and nickel ore with the Prehistoric Planet Pack, rust instead
    without it), Comet Remnant, Stellar Ash (blue star only), Frozen Nursery. 15-40 t.
  - **Sky variety** on the New colony Space sheet (with a star only), saved in the colony code (`sv`):
    Vanilla (as the game), Varied (each missing vanilla extra field 30 % if its pack is in the colony, plus one slow
    field at 50 %), Wild (four slow fields, up to two gas anomalies for gases none of the worlds' biomes hold, mixed
    fields). Extras go to their distance band, at least three hexes from an asteroid, and respect removed and pinned
    points of interest. Varied and Wild: the rarest ranked field is moved to the outer two rings; a warning says when
    those rings hold none.
- **`SpaceComet`** (`SpaceComet`, `SpaceCometData` on the SaveGame object, kept with `KeepOnSaveGame`): once sky events
  have started, a comet comes every 60-100 cycles (first 30-60 cycles after the start), stays 10-20 cycles on a free
  outer hex (u ≥ 0.6, no asteroid beside it), comes full (15-25 t of ice, polluted ice, solid carbon dioxide and a
  little fullerene) and never refills. It waits while a rocket is on its hex. Notices on arrival and departure; the
  hex is revealed.
- **`SpaceForecasts`**: a telescope (either kind) gives ten cycles' warning of a comet instead of two, and adds two rows
  to the planetoid panel: the two eclipses after the next one, and the next solar flare.
- **`RocketSolarDistance`**: a rocket's solar panels in flight make 60 W × the light at their hex / 40,000 lux, between
  15 W at the rim and 75 W beside the sun (transpiler on `ModuleSolarPanel.EnergySim200ms`). On a pad: 60 W as before.

Saves: our field types are only on our own prefabs; no component of ours goes on a game prefab. Without the mod the
fields and the comet are dropped at load and the colony plays on (checked in game). With the options off the fields
stay and can still be harvested (inert data); no new comet comes, forecasts and the solar change stop.

Known gaps: no run-time placement of new fields in an existing colony; Frozen Nursery holds no seeds (harvested
matter is elements only); a rocket's solar panel output is not shown in the starmap panel (the player sees it in the
rocket interior's power).
# Space: wormholes, Probe the Tear and the colony ark

Spaced Out only, colonies made with a star.

| Feature | Option | Code |
|---|---|---|
| Wormholes | `Wormholes`; pairs on the New colony Space sheet | `Features/Space/Wormholes.cs`, `WormholeData.cs`, `WormholeMarker.cs`, `WormholeTeleport.cs`; `NewColony/Ui/NcSpace.cs` (row), `ColonySetup.cs`, `ColonyCode.cs` (`wh`) |
| Probe the Tear | `ProbeTheTear` | `Features/Space/ProbeTheTear.cs` (with `ProbeTheTearData`, `ProbeTheTearText`) |
| Colony ark | `SpaceArk` (needs `SpaceDiscoveries`) | `Features/Space/SpaceArk.cs`; hooks in `SpaceDiscoveries.cs`, `DiscoveryEvents.cs`, `SpaceMarker.cs` |

Texts: `WormholeText.cs` (`SPACE.WORMHOLES`), `SPACE.PROBE_THE_TEAR`, `SPACE.ARK`.

## What the player sees

- Space sheet: a "Wormholes" row (None / 1 / 2, default 1), only with a star; kept in colony codes.
- A wormhole shows as a silhouette when its hex is peeked, like a game POI, and in full once seen. Its panel says where
  it leads only after a rocket has gone through ("Leads to its white hole, 11 hexes from home"); until then
  "unknown" and how far home can be from the far side. Then a "Show white hole" button (and "Show wormhole" on the
  white hole) moves the starmap there.
- A rocket sent to a wormhole flies in like to any hex and comes out at once at the white hole; a notice "... came out
  of a white hole" selects it. A one-way trip stops there; a round trip flies home from there. Fuel is used only for
  the hexes flown.
- The white hole cannot be chosen as a destination ("Nothing can enter a white hole"); rockets path around both
  mouths. A rocket left at a white hole without fuel is stranded the game's normal way.
- Probe the Tear: once the Temporal Tear is open, a rocket stopped on it raises a notice; the event offers "Send it in
  (5 cycles)" or "Let me think about it" (the notice comes back). While held the rocket cannot move, shows "Lost in
  time: n cycles" and a notice that offers "Recall now" (nothing gained, may try again). After 5 cycles: 200 kg
  Fullerene and 50 Data Banks left in the hex for the cargo bays; each crew member (up to 3) gets a space trait they
  lack, else 20 Data Banks; a rare artifact (tier 4-5) appears in the cabin. Uncrewed: a missing colony bonus instead,
  else 50 Data Banks. Once per colony. The Tear's own "Enter" stays available.
- Colony ark: a discovery like a derelict, on the outer third of the map. Its event lists the seeds and eggs inside and
  needs a solid cargo bay aboard and the rocket parked 1 cycle; "Load the racks" leaves them in the hex for the cargo
  bays (their filter must allow seeds or eggs).

## Rules

- Wormholes: placed once per colony, seeded, on empty hexes not next to an asteroid, not on discoveries, at least the
  sun's inner distance from the centre. A wormhole is 3+ hexes from the start and 2+ from any other mouth; its white
  hole is at least half the radius from it, farther from the start than it, at most radius - 1 from the start, and 2+
  hexes from the rarest places (tier-3 discoveries, the Temporal Tear, radioactive and gilded fields).
- Every Clustercraft in flight that reaches a wormhole hex goes through (checked on location change and every second).
- Probe numbers (the balance pass the design asked for): 5 cycles away, crew must have food and oxygen for that time;
  rewards about one tier-3 derelict's worth, given once.
- Ark: up to 4 plant species (3 seeds each) and 2 critter species (2 eggs each), only species with no live plant,
  critter, seed or egg in the cluster at placement, only species of the colony's DLCs. If none are missing it holds
  50 Data Banks. Eggs in a cargo bay do not incubate and lose viability (about 10 cycles).

## Saves

- `WormholeData` and `ProbeTheTearData` on the SaveGame object (`PrefabComponents.KeepOnSaveGame`), added only in a
  colony that uses them; markers and the probe clock are never saved. The ark is a record in `SpaceDiscoveriesData`.
- Without the mod: loads and plays; a rocket at a white hole is an ordinary rocket in empty space; a held rocket is free.

## Option off

- `Wormholes` off: markers go, rockets no longer go through or path around; the pairs stay saved and return when on.
- `ProbeTheTear` off: a held rocket is released without reward; the offer is no longer made.
- `SpaceArk` off: the ark is hidden; its record stays.

## Art to request

Wormhole and white hole have their own still pictures (`gt_wormholes`, built by `tools/SpaceArt/wormholes.py` from
the approved cut-outs): a dark funnel in a gold rim, and its bright counterpart, centred and smaller than the hex. The
ark has its own seed-vault picture (`gt_space_markers`); the popups reuse `warpworldreveal_kanim` and
`cryofriend_kanim` (the frosted vault shares the cryo pod picture).

## Known gaps

- Cargo bays collect only when the hex's contents change while they are there, so set the filter before unloading
  the ark (game behaviour for every hex stash).
# Space: recovered schematics

Option `SpaceSchematics` (Spaced Out, restart). Code in `src/GravitasToolkit/Features/Space/Schematics/`. Design:
`space-schematics.md` and WP6-8 of the space build plan (both in the owner's local `_previews/plans/`).

## What the player sees

- Some anomalies and derelicts carry a Gravitas schematic. The event shows its icon among the rewards; claiming it adds
  the building to its build menu category (rocket parts: the rocket module list) at once, with a notice. No research,
  no restart. A schematic the colony already has gives 20 databanks instead.
- Buildings (tinted violet, the Gravitas props' art where the game has it):
  - Gravitas Container: smart storage locker, 2 t, insulated.
  - Gravitas Fridge: 2x2 refrigerator, 200 kg, keeps food at -23 C, full-signal port.
  - UV Lab Light: ceiling light that kills germs in a cone below it (10 % per second per cell, at least 100).
  - Gravitas Chandelier: big ceiling light, decor +30 over 8 tiles.
  - Star Globe: decor; a telescope within 4 tiles sees one hex farther.
  - Xenology Bench: a Duplicant who can study artifacts studies one (60 s): +100 orbital research points into the
    active research. Each artifact kind once per colony; deliveries pause unless the active research needs orbital
    points.
  - Shielded Sleep Pod: a bed in the Comfy Bed's footprint (4 by 2, plastic and lead, decor -5) that rests as a plain bed
  (its own "Shielded Sleep" effect, the Cot's values) and counts as a plain bed in rooms; its sleeper takes in no radiation and sheds radiation (as the Radiation Eater trait).
- Rocket parts:
  - Gravitas Drillcone: drills 25 % faster, on Liquid Methane instead of diamond (0.02 kg per kg drilled, 400 kg tank,
    20 t per load like the game's), fed through a liquid input in its bottom-left cell (`MethaneDrill`, added at spawn,
    so it works on the module saved as the game's Drillcone; without the mod it is a plain Drillcone).
  - Radiation Collector Module: in flight, turns the radiation around the rocket into radbolts for the rocket's
    Radbolt Engine (0.1 radbolt per rad per cycle: 50 per cycle next to a sun, about 6 at the rim, double in a
    flare); also a solar panel module. Its line shows on the rocket's panel, beside the drilling line.
    Its own art (`gt_collector_module`, built by `tools/SpaceArt/collector_module.py` from an approved Gemini picture):
    the Solar Panel Module's outline in Gravitas white with a lead frame and green collector cells, still apart from the
    game's glint across the glass; the anims keep the game module's names, and a module loaded as the Solar Panel
    Module gets the art back with its marker.
  - Large Gravitas Habitat: the medium habitat's frame with a 28 by 28 cabin filling the whole rocket interior under a glass ceiling (sunlight for solar panels and beach chairs), all usable from the start (no walls to
    dig), windows in both side walls, two liquid and two gas ports.

## Rules

- Dealt once per colony, when discoveries are first placed, from the colony seed: at most 6 schematics, at most 2
  rocket parts: first to the anomalies whose reward is a schematic, then tier 3 to the farthest derelicts. An anomaly
  placed later (its option turned on afterwards) draws from what is left while fewer than 6 are dealt.
- Our buildings are in no tech. `IsTechItemComplete` answers from the unlocked set; the build menu and the rocket
  module list hide them until found.

## Saves

- `SpaceSchematicsData` on the SaveGame object: the deal, what is unlocked, the artifact kinds studied.
- Our buildings are new prefabs: without the mod they are gone (their materials are lost).
- Rocket parts are written under their vanilla module (drillcone as the Drillcone, collector as the Solar Panel
  Module, habitat as the Spacefarer Module) with a `GravitasRocketPart` marker. With the mod they load as ours;
  without it as the vanilla module, so the rocket keeps all its modules and the crew a door. The large cabin keeps
  its size (the interior is saved with the world). A rocket part still under construction is not converted.

## Option off

Off at load: no deal, nothing new offered; built buildings and modules keep working (they are the colony's), saved
parts keep their identity.

## Art to request

The Shielded Sleep Pod (`gt_sleep_pod`, built by `tools/SpaceArt/sleep_pod.py`: a white capsule whose cushion meets
the Comfy Bed's sleep animation), the radiation collector module and the Gravitas Drillcone (`gt_drillcone`,
`tools/SpaceArt/drillcone.py`: still, with the game's own meter over it) have their own art; the other
buildings use the game's art. The Large Gravitas Habitat keeps the game habitat's kanim and anims (door, gas): its
hull, windows and base are overridden at run time with `gt_habitat` (`tools/SpaceArt/habitat.py`), and its icon
(build menu, module list, details) is taken from `gt_habitat`'s `ui` anim (`Def.GetUISprite` and
`BuildingDef.GetUISprite` postfixes).

## Tested (Moono, 2026-12-11)

Claim a derelict's schematic (icon and tooltip in the event, line in the result, building in its menu at once);
every building built and working (lights, globe +1 radius, deep-field naming a signal 4 hexes off, bench +100 orbital
points, pod effect); drill 9.37 kg/s against the game's 7.50 (on methane since 2026-12-14, below); collector 49/cycle beside
the sun, 6.3 at the rim, 12.2 in a flare at the rim; large cabin 192 open cells with crew aboard. A save with the
rocket in flight and two Duplicants in the cabin: with the mod the parts come back as ours; without it the rocket has
all four modules (Spacefarer, Solar Panel, Drillcone), the exterior door leads to the cabin, the crew breathe and
walk; with the option off the parts and buildings keep working and nothing is offered.


Gravitas Drillcone on methane (Moono, 2026-12-14): a pipe at the port fills the tank, the launch check asks for
400 kg, no diamond delivery; saved and reloaded as the game's Drillcone it gets its port back and keeps filling. A
robo-piloted rocket flown to an asteroid field drilled 1687.5 kg on 33.75 kg of methane (0.02 per kg), the drill
panel read "Liquid Methane: 388.7 kg", and after landing on another pad at home the port refilled the tank. The
habitat's icon comes from our art for its building, prefab and a loaded game habitat; the game's habitat keeps its own.
## Known gaps

- Ceiling arm, medical cabinet and clearance scanner from the design are not built (scanner: needs a mock-up).
- A new large cabin is vacuum, as the game's habitats are.

# Space: integration check (Moono, 2026-12-11)

One new colony with every Space feature on: yellow star, Wild sky, one wormhole pair, a dead Duplicant with one of the
mod's personalities (Tova).

- Layout: 12 records (6 derelicts, cryo pod, 3 anomalies, vault, ark), one wormhole pair, nothing sharing a hex, only
  the sun at the centre, no record on the sun's ring or beside an asteroid, the white hole at least 2 hexes from tier-3
  records and the vault, no wormhole on a record. Six schematics dealt, none twice, schematic anomalies first.
- 3 cycles at speed 3 with a crewed rocket flying and a second rocket parked beside the sun; saved at cycle 4.
- That save with every Space option off: loads and plays, dead Tova there, no sun, wormhole or markers, both rockets
  fly; 0 errors, 0 exceptions. Without the mod: loads and plays, Tova shown as a dead Duplicant, no crash screen; 0
  errors, 0 exceptions. With the options on again: layout as before; 0 errors, 0 exceptions.
- Frame rate: all Space options on against all off (switched in game), same colony, speed 3, Moono capped at 60:
  measured frame 16.67 ms both ways, game work about 0.7 ms a frame both ways (the monitor puts the mod's own parts at
  0.001 ms), process CPU 5.4 against 6.1 ms a frame with the starmap closed, 11.5 against 11.3 ms with it open (noise).
  Space has no per-frame callbacks; its ticks are Sim200ms (wormholes) to Sim4000ms. The 1-4 fps of an earlier run,
  even at the main menu, was not the mod: the harness minimises the game window and, with the game's default vertical
  sync (vSyncCount 1), Moono's Vulkan output then waits about 250 ms a frame (4.1 fps at 8 % of one core); vertical
  sync off in the same window gives 60 fps.
- Starmap labels (2026-12-14): the light and radiation line hangs under the asteroid's name text, so it no longer
  overlaps the name (it did on a fresh colony and after switching the options in game). Identifying a signal, or switching
  Space discoveries or Wormholes off, used to leave the old marker pictures drawn on an open starmap; markers now leave
  the grid before they are destroyed (`StarmapEntities.Destroy`). Checked in game: 0 left-over pictures after identifying
  12 signals and after both options off and on.
