# Building reworks

Nine features, one per building (`BuildingReworksTerrarium`...), alpha, off by default. Code:
`src/GravitasToolkit/Features/BuildingReworks/`, one `BuildingRework` (a `Feature`) per building. Everything is read at
load, so every switch needs a restart. One that is off, or that fails on a game build, leaves its building as the game
made it. In the options they share the Building reworks tab with every other feature that changes how one building of
the base game works (`FeatureCategory.Reworks`; owner, 2026-12-21): a new one goes there, whatever its stage.

Version 0.29.0 had one switch over the nine; [options-and-saves.md](options-and-saves.md) says how its files are read.

Rules the owner set (2026-12-21): balance against the game's normal mechanics, not against player tricks; no conveyor
ports (Auto-Sweepers do that); keep the annoyances that are a puzzle; one or two changes per building.

## The buildings

| Building | Base game | Rework |
|---|---|---|
| Algae Terrarium | 30 g/s algae + 300 g/s Water, carried or from the pool it stands in → 40 g/s Oxygen + 290 g/s Polluted Water a Duplicant must empty; 0.333 g/s Carbon Dioxide | Also runs on Polluted Water, from a new liquid pipe input or from the pool its bottom tile stands in: 30 g/s algae + 10 g/s Polluted Water → 40 g/s Oxygen, nothing to empty. On Water it works as before. Absorbs 0.5 g/s Carbon Dioxide. Carbon Dioxide is taken at the top tile, so a tank wholly under liquid makes oxygen but absorbs none |
| Ice-E Fan | 32 kDTU/s only while a Duplicant cranks it; 50 kg of ice; deliveries stop meanwhile; metal ore only; stops at 5 °C; three quarters of the cooling goes straight into the air | See below |
| Algae Distiller | 600 g/s Slime → 200 g/s Algae + 400 g/s Polluted Water, 120 W | Optional Carbon Dioxide gas input. While it has gas: 600 g/s Slime + 100 g/s Carbon Dioxide → 240 g/s Algae + 460 g/s Polluted Water. Without: as before |
| Hydrofan | Deprecated, not buildable | See below |
| Ore Scrubber | Every pass takes 10.2 s and 70 g Chlorine; cleans carried non-food items only | The pass ends once everything is clean (2 s at least) and uses chlorine in proportion. Same cleaning speed and same most per pass. Also cleans the Duplicant's body, up to 120,000 germs a pass. A Duplicant with nothing germy carried still does not stop |
| Egg Incubator | Power alone does nothing for the egg; a song is ×5 for one cycle; 240 W, off once the egg hatches but on again, critter inside, after a load or a power cut | Powered and not sung to: hatches at ×2. Never multiplied with the song. A song lasts 3 cycles while the egg stays inside (cut to 1 cycle at most when it is taken out). No power and no heat while a hatched critter waits inside |
| Sublimation Station (Spaced Out) | 1 kg/s Polluted Dirt → 0.66 kg/s Polluted Oxygen, 60 W | Same recipe, plus Polluted Mud, chosen in the side panel: 1 kg/s → 0.264 kg/s Polluted Oxygen + 0.6 kg/s Polluted Water spilled on the floor (the mud's own composition, 40 % Polluted Dirt and 60 % Polluted Water). Default stays Polluted Dirt |
| Steam Engine (Spaced Out) | Engine power 27 | +1 power per 25 °C of the steam above 150 °C, at most 40 (475 °C), read once at launch and kept, saved, for the flight. Before launch the panel shows what the steam aboard would give. Range unchanged. Always slower than the Petroleum Engine |
| Radiation Lamp (Spaced Out) | Uranium Ore 10 kg/cycle → 240 rads, 5 kg Depleted Uranium; no light | Uranium Ore 10 kg/cycle → 320 rads, 5 kg Depleted Uranium. Enriched Uranium, chosen in the side panel: 5 kg/cycle → 800 rads, 4 kg Depleted Uranium. Both also give 1,000 lux along the beam. Default stays Uranium Ore |

### Ice-E Fan

Works like an ice-cooled Tempshift Plate: the ice cools the fan's metal body and the body cools what is around it, so
the metal's conductivity sets the speed.

- Exchange area: its own 2x2 plus one tile on each side and above; never the floor below.
- Can be built from metal ore or refined metal.
- Alone: the ice cools the body, at most 16 kDTU/s built from ore and 32 from refined metal, never below 3 °C.
- Cranked by a Duplicant: today's 32 kDTU/s into the air, plus the body's cooling.
- Holds 300 kg of ice, refilled once 100 kg is gone; deliveries go on while it runs.
- Meltwater leaves by a liquid output pipe, or falls on the floor when no pipe is connected.
- Heat is conserved: what the room loses, the ice gains (split across the stored pieces, not taken once per piece).

### Hydrofan

A radiator with a thermostat, unlocked by its old technology (Temperature Modulation).

- Liquid input and output, 60 W, no operator, nothing consumed. Any liquid.
- Moves 0.5 kDTU/s per degree between the liquid and the gas in its range, at most 10.
- Thermostat 0–40 °C (default 22 °C): cools above it, heats below it, only when the liquid can; otherwise the liquid
  passes through unchanged. Never brings the air past the liquid's temperature, nor the liquid within 3 °C of freezing
  or boiling.
- If it clearly beats 15 tiles of radiant pipe in the same closed room, the rate goes down to 0.3.

## Settings

The defaults are the numbers in the table above. All apply at once in game.

| Option | What | Range (default) |
|---|---|---|
| `BuildingReworksIncubatorPowerSpeed` | hatching speed with power alone | 1-4× (2) |
| `BuildingReworksIncubatorSongCycles` | cycles a song lasts | 1-8 (3) |
| `BuildingReworksIceFanCooling` | cooling with nobody cranking | 0-150 % (100) |
| `BuildingReworksIceFanIce` | ice held | 50-1000 kg (300) |
| `BuildingReworksHydrofanExchange` | heat exchange | 50-200 % (100) |
| `BuildingReworksSteamEngineDegrees` | steam heat for +1 power | 10-50 °C (25) |
| `BuildingReworksRadiationLampOreRads` | from Uranium Ore | 240-480 rads (320) |
| `BuildingReworksRadiationLampEnrichedRads` | from Enriched Uranium | 500-1200 rads (800) |
| `BuildingReworksRadiationLampLight` | gives light | on |
| `BuildingReworksOreScrubberBody` | a pass cleans the Duplicant too | on |
| `BuildingReworksTerrariumCarbonDioxide` | extra Carbon Dioxide absorbed | 0-200 % (50) |

## Measurements

2026-12-21, game build U60-766861, in the game under the test harness. Identical sealed rooms of 12x6 cells inside
Neutronium walls, 1.8 kg of oxygen a cell at 25 °C (the empty room shows what else takes heat). Fan, pipe and plate in the middle;
nobody cranks the fan, which holds 300 kg of ice at -20 °C; the Tempshift Plate is 800 kg of ice at -20 °C; the Hydrofan
(copper ore) and the pipes get 10 kg/s of water at 10 °C. Rates are the heat the room's gas loses, in kDTU/s.

**Closed room, left to cool.** Mean air temperature, °C. The Hydrofan is set to 0 °C, so its thermostat never stops it.

| | 30 s | 60 s | 120 s | 180 s | 300 s | 600 s |
|---|---|---|---|---|---|---|
| Fan, copper ore | 23.8 | 21.6 | 17.1 | 14.4 | 11.5 | 7.8 |
| Fan, aluminium ore | 23.6 | 21.8 | 17.8 | 13.9 | 10.1 | 6.6 |
| Fan, copper | 21.2 | 15.8 | 12.2 | 10.8 | 8.8 | 5.9 |
| Fan, aluminium | 22.0 | 18.5 | 13.0 | 11.1 | 8.9 | 5.9 |
| Tempshift Plate, ice | 21.2 | 18.3 | 14.0 | 10.7 | 6.2 | 0.1 |
| Hydrofan, 0.5 kDTU/s per degree | 23.5 | 22.4 | 20.5 | 19.0 | 16.7 | 13.7 |
| 15 radiant pipes, copper | 17.4 | 14.9 | 13.1 | 12.3 | 11.2 | 10.3 |
| 15 radiant pipes, aluminium | 17.4 | 14.9 | 13.2 | 12.3 | 11.3 | 10.5 |
| Empty room | 24.8 | 24.6 | 24.4 | 24.2 | 24.1 | 24.0 |

**Room kept warm** (the three columns at each end held at the temperature given): the rate in the
last minute, after 170 s at 25 °C and 340 s at 10 °C.

| | room at 25 °C | room at 10 °C |
|---|---|---|
| Fan, copper ore | 14 | 4.7 |
| Fan, aluminium ore | 16 | 10 |
| Fan, copper | 31–32 | 12 |
| Fan, aluminium | 31–32 | 13 |
| Tempshift Plate, ice | 11–14, falling | 7–9, falling |
| Hydrofan | 6 | 0 (as warm as its water) |
| 15 radiant pipes, copper | 52–54 | 0 |
| 15 radiant pipes, aluminium | 68–74 | 0 |

- No common factor on the metals: the weakest, copper ore, is far above 3 kDTU/s in a room worth cooling.
- The refined metal fans are measured with the 32 kDTU/s limit, set by the owner the same day: with 16 for all, every
  metal but copper ore sat at the limit in the 25 °C room. That room now melts a refined metal fan's 300 kg of ice in
  under 600 s when nobody refills it.
- Aluminium starts slower than copper: its body holds over twice the heat, which the ice has to take first. Once cold,
  the two are level.
- The Hydrofan stays at 0.5: at the same water it moves about a ninth of what 15 copper radiant pipes do.

**Heat balance**, 120 s, no backwalls, same room at 25 °C. Room is the gas, the building and its pipes.

| | heat the room lost | heat the ice or liquid took |
|---|---|---|
| Fan, copper, alone | 1,839 kJ | 1,840 kJ (33.5 kg of ice melted) |
| Fan, copper, cranked 58 s | 2,260 kJ, with a Duplicant's own heat and breath in the room | 2,370 kJ (43.2 kg of ice melted) |
| Hydrofan, water at 70 °C | -1,204 kJ | -1,205 kJ |
