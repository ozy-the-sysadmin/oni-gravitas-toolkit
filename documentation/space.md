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
  At once, At cycle n). OK is one undo step. None (the default) is the game's own colony.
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
  the rim (u = 1): `u = (d² − 2²) / (R² − 2²)`, `R` = radius − 1, `d` the hex distance (`SpaceRules.AreaShare`).
- **Light and radiation**: geometric from 120,000 down to 10,000 lux and from 500 down to 62 rads over `u`, times the
  star class, snapped (log scale) to the game's FIXEDTRAITS steps; radiation capped at 500. Written into each world at
  generation as its sunlight and cosmic radiation fixed traits, so the colony keeps them without the mod. The asteroid's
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
- The sky darkening during an eclipse was not looked at on a surface in game yet.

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
- A rocket in the hex identifies it (derelict ship or cryo pod art, name, a notice).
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

Derelict and cryo pod markers reuse the game's space POI stations; the events reuse the game's event pictures. Own
art (a derelict Gravitas ship in three states of wear, a drifting cryo pod) would be Gemini edits of
`gravitas_space_poi_kanim` stations.

## Known gaps

- The discovery log window (WP3) is not built: it needs a mock-up first.
- The amount is a mod option, not a Space-sheet setting.
- Cargo bays collect the stash only for the materials their filter allows (game behaviour).

# Space: recovered schematics

Option `SpaceSchematics` (Spaced Out, restart). Code in `src/GravitasToolkit/Features/Space/Schematics/`. Design:
`space-schematics.md` and WP6-8 of the space build plan (both in the owner's local `_previews/plans/`).

## What the player sees

- Some derelicts carry a Gravitas schematic. The derelict's event shows its icon among the rewards; claiming it adds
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
  - Shielded Sleep Pod: a bed whose sleeper takes in no radiation and sheds radiation (as the Radiation Eater trait).
  - Deep-Field Telescope: enclosed telescope with radius 5 that also names unknown signals within 5 hexes.
- Rocket parts:
  - Gravitas Drillcone: drills 25 % faster on 20 % less diamond per kilogram.
  - Radiation Collector Module: in flight, turns the radiation around the rocket into radbolts for the rocket's
    Radbolt Engine (0.1 radbolt per rad per cycle: 50 per cycle next to a sun, about 6 at the rim, double in a
    flare); also a solar panel module. Its line shows on the rocket's panel, beside the drilling line.
  - Large Gravitas Habitat: the medium habitat's frame with a 16 by 12 cabin, all usable from the start (no walls to
    dig), windows in both side walls, two liquid and two gas ports.

## Rules

- Dealt once per colony, when discoveries are first placed, from the colony seed: at most 6 schematics, at most 2
  rocket parts, tier 3 to the farthest derelicts. Only derelicts carry them.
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

All placeholders use the game's art. Gemini edits worth asking for:

- Deep-Field Telescope: the enclosed telescope (`telescope_kanim`) reworked as a larger Gravitas instrument.
- Shielded Sleep Pod: the comfy bed (`bedlg_kanim`) as a lead-lined pod with a closed lid.
- Rocket parts: tinted vanilla modules; Gravitas versions of `rocket_nosecone_harvest`, `rocket_solar_panel_module`
  and `rocket_habitat_medium_module` would be the next requests.

## Tested (Moono, 2026-12-11)

Claim a derelict's schematic (icon and tooltip in the event, line in the result, building in its menu at once);
every building built and working (lights, globe +1 radius, deep-field naming a signal 4 hexes off, bench +100 orbital
points, pod effect); drill 9.37 kg/s at 0.040 diamond/kg against the game's 7.50 at 0.050; collector 49/cycle beside
the sun, 6.3 at the rim, 12.2 in a flare at the rim; large cabin 192 open cells with crew aboard. A save with the
rocket in flight and two Duplicants in the cabin: with the mod the parts come back as ours; without it the rocket has
all four modules (Spacefarer, Solar Panel, Drillcone), the exterior door leads to the cabin, the crew breathe and
walk; with the option off the parts and buildings keep working and nothing is offered.

## Known gaps

- Ceiling arm, medical cabinet and clearance scanner from the design are not built (scanner: needs a mock-up).
- A new large cabin is vacuum, as the game's habitats are.
- The Space POI info feature still counts a Gravitas drillcone at the game's rate.
