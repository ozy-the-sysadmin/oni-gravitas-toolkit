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
