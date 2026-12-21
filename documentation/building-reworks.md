# Building reworks

One option (`BuildingReworks`, alpha, off by default) with one switch per building, all on. Code:
`src/GravitasToolkit/Features/BuildingReworks/`, one `BuildingRework` per building. Everything is read at load, so every
switch needs a restart. A part that is off, or that fails on a game build, leaves its building as the game made it.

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
| Egg Incubator | Power alone does nothing for the egg; a song is ×5 for one cycle; 240 W all the time | Powered and not sung to: hatches at ×2. Never multiplied with the song. A song lasts 3 cycles while the egg stays inside (cut to 1 cycle at most when it is taken out). No power and no heat while a hatched critter waits inside |
| Sublimation Station | 1 kg/s Polluted Dirt → 0.66 kg/s Polluted Oxygen, 60 W | Same recipe, plus Polluted Mud, chosen in the side panel: 1 kg/s → 0.264 kg/s Polluted Oxygen + 0.6 kg/s Polluted Water spilled on the floor (the mud's own composition, 40 % Polluted Dirt and 60 % Polluted Water). Default stays Polluted Dirt |
| Steam Engine (Spaced Out) | Engine power 27 | +1 power per 25 °C of the steam above 150 °C, at most 45 (600 °C), read once at launch and kept, saved, for the flight. Before launch the panel shows what the steam aboard would give. Range unchanged. Always slower than the Petroleum Engine |
| Radiation Lamp (Spaced Out) | Uranium Ore 10 kg/cycle → 240 rads, 5 kg Depleted Uranium; no light | Uranium Ore 10 kg/cycle → 320 rads, 5 kg Depleted Uranium. Enriched Uranium, chosen in the side panel: 5 kg/cycle → 800 rads, 4 kg Depleted Uranium. Both also give 1,000 lux along the beam. Default stays Uranium Ore |

### Ice-E Fan

Works like an ice-cooled Tempshift Plate: the ice cools the fan's metal body and the body cools what is around it, so
the metal's conductivity sets the speed.

- Exchange area: its own 2x2 plus one tile on each side and above; never the floor below.
- Can be built from metal ore or refined metal.
- Alone: the ice cools the body, at most 16 kDTU/s, never below 3 °C.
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

## Measurements

