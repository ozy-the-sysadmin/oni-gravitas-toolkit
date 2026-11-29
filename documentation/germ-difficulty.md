# Germs world setting (option `GermDifficulty`)

A per-colony "Germs" game setting, Default / Hardy / Virulent, chosen with the other game settings when the colony is
created (the game's own settings screen, after Disease, and the New colony window's World group) and saved with them.
Default is the base game. Code: `src/GravitasToolkit/Features/GermDifficulty.cs` (feature, setting, load hooks, live
parts), `Features/GermDifficulty/` (`GermRules` level table and database edits, `SickBodyGrowth`, texts). Verified
against the decompiled U60 game (build 763796).

## Levels

Hardy is about one of Klei's steps of the Disease setting (Germ Susceptible), Virulent about two (Outbreak Prone).
Every counter (fridge, chlorine, heat, Bleach Stone, sanitisers, doctor, medicine, auto-disinfect) works at every level;
the level decides how much it is needed.

| Part | Default (base game) | Hardy | Virulent | Why |
|---|---|---|---|---|
| A Slimelung half-life in Oxygen (cells, items) | 1,200 s (2 cycles) | 3,000 s | 6,000 s | 3,000 s is Klei's own Slimelung value on solids and in an O2 breath: germy electrolysed water needs a kill step |
| A Slimelung half-life in liquids | 1,200 s | 2,000 s | 3,000 s | the sieve and electrolyser chain keeps its germs longer |
| A Slimelung on a Duplicant in Oxygen (exposure rule) | 3,000 s | 6,000 s | 12,000 s | 12,000 s is Klei's "slow" constant |
| A kill rules (chlorine, Bleach Stone, heat, cold, radiation) | | same | same | kill methods stay generic |
| B Food Poisoning length | 1,020 s (1.7 cycles) | 1,200 s | 1,500 s | 2.5 cycles = x1.5, Klei's Outbreak Prone factor |
| B Food Poisoning stamina | -30 /cycle | -40 | -50 | -50 is Klei's Major radiation step |
| B Iron Gut | immune | immune | immune | owner |
| C Food Poisoning growth on food (Edible rule) | doubles in 20 cycles | 10 cycles | 5 cycles | below 5 °C the germs still die: the fridge is the answer |
| D Untreated (not doctored) pathogen sickness, recovery speed | x1 | Minor x1/2, Major x3/4 | Minor x1/3, Major x2/3 | Triage Cot with a doctor, Sick Bay or medicine: usual speed |
| D Examples untreated (with B) | Food 1.7, Slimelung 3.7, Zombie 18 cycles | 4, 7.4, 24 | 7.5, 11.1, 27 | |
| F A sick body grows its sickness's germ, per kg (30 kg body) | none | 100 (3,000) | 400 (12,000) | spreads by the game's shares: a third per finished job, 5 % per item picked up |
| Irrigation: share of the germs a plant drank that its harvest carries | 0 | 0.1 % | 1 % | treat the irrigation or keep the crop cold |
| Wading picks up the liquid's germs | no | no | yes | Rubber Boots and suits block it (they block the Wet Feet effects) |
| Germs biomes are generated with | x1 | x2 | x3 | template cells (set pieces, the start area) keep theirs |

Not in any level: sickness symptoms (stage 1 of every illness stays exactly the game's on every level; owner,
2026-11-27), Iron Gut, germ strengths, Sunburn (an ailment, not a pathogen), a new germ type. Owner decisions applied:
F and irrigation are percentages of the game's own transfers and of the germs drunk.

The Disease setting and Germs stack: Disease is the Duplicants' bodies (resistance, recovery speed), Germs is the germs'
world. D multiplies the same recovery speed that Outbreak Prone lowers (Food Poisoning untreated at Virulent x Outbreak
Prone: 2.5 x 3 x 1.5 = 11 cycles, still cured at once by a Curative Tablet).

C in practice: an item's germ container takes its overpopulation count from the growth info at the *germ's* index,
not the item's element (`DiseaseContainers.EvaluateGrowthConstants`, a game quirk): for Food Poisoning that is 1,000
germs per kg of item. Above it the Edible rule's overpopulated half-life (never) applies, so food germs grow only while
under 1,000/kg, at every level as in the base game. C changes the speed of that growth, not the ceiling.

### F: a sick body grows its germ

Germs reach a body only through jobs (a third each way when work stops), toilets, the Gunk Emptier and items picked up
(5 % each way); eating and breathing take germs off food and air without putting any on the body. Germs on bodies,
buildings and items infect nobody by touch; infection comes from breathed cells, eaten food and Brackwax in a transit
tube. So F applies to every sickness caught by eating whose germ has an exposure entry (data, an open set; base game:
Food Poisoning). A body with fewer than 1,000 of the germ and no other type is seeded to 1,000 (Klei's cough amount),
then the count doubles every 300 s (Klei's Slimelung-in-Polluted-Oxygen value) up to the cap. A body holding another
germ type is left alone (mixing rule untouched). Implementation: a `Sickness.SicknessComponent` added at database init
with a `SIM_4000ms` update; nothing saved. Decision for the player: wash basins between the sick bay and the kitchen,
sick Duplicants off cooking and hauling, or a doctor so they are sick for less time.

### Irrigation

Plants drink by lowering the liquid's mass only, so its germs per kg rise until the germ's liquid rule trims them; the
harvest spawns clean. On each harvest (`Crop.SpawnAndGetSomeFruit` postfix) the produce gets share x germs per kg of
the irrigation liquid in the planter now x kg drunk over one growth (consumption rate x fertiliser use x growth time),
of that liquid's germ type, through `AddDisease` (mixing rule applies). Bristle Blossom: 120 kg a harvest; at 1,000
germs/kg, Hardy 120, Virulent 1,200 germs on the fruit.

## The setting

- A `ListSettingConfig` (`GravitasToolkitGerms`, levels `Default` / `Hardy` / `Virulent`, default and No Sweat default
  `Default`, `coordinate_range = -1`, `triggers_custom_game`), registered in a `CustomGameSettings.OnPrefabInit` postfix,
  the settings dictionary rebuilt so it follows Disease in the game's screen. Survival and No Sweat presets are Default;
  any other level makes the game Custom, as for any Klei setting. Fixed at creation like every Klei difficulty setting.
- Not coordinated: the game's coordinate string and its other settings' positions are unchanged, so codes work between
  modded and vanilla games; our New colony code (`QC1z.`) carries the level.
- New colony window: World group, after Radiation; its "?" shows a part x level table (values first, current level
  highlighted, "Survival" under Default) built from `GermRules` (`UiPopover.ToggleGrid`).
- **Default leaves no trace**: the save bracket takes the key out of the settings while the save body is written when
  its value is Default, and puts it back after; a postfix on `GetSettingsForMetrics` drops it from Klei's metrics.
- **Save without the mod, or with the option off**: one "Quality settings missing" warning, base-game play, the entry
  kept inert and saved again; the level returns with the mod and option back. Nothing else of the feature is saved.
- Option: `[RestartRequired]` (the setting is registered once, components are added at database init), default on (it
  only offers the row; Default is the base game). Off at load: nothing is patched, the row is absent, every colony plays
  the base game. Turned off in a session: the colony gets the base game's rules at once.

## Applying a level (load order)

- Rules are data on each germ: its rule objects (changed in place, so the codex shows the true values) folded into
  per-element arrays read live by items, buildings and pipes. `GermRules` snapshots the game's values the first time a
  level is applied (after every mod built the database), restores them, applies the level's changes and folds the rules
  again. Germs and sicknesses are matched by id; any other germ keeps its rules (open set).
- The native sim receives the arrays through `SimMessages.CreateDiseaseTable`, which `SaveLoader` sends before
  `Game.Load` reads the colony's settings, and the database outlives a colony. So a `Game.Load` postfix runs on every
  load, Default included: restore, apply the level, send the table again (the sim keeps every cell's germs and uses the
  new rules from the next tick), and re-read the growth constants each germ container cached when it was loaded
  (`DiseaseContainers.EvaluateGrowthConstants`: the Edible tag rule's growth rate). A new colony gets its level in a
  `SaveLoader.LoadFromWorldGen` prefix, before the game sends its first table. Leaving a colony restores the game's
  rules (scene load).
- Live parts (D, F, irrigation, wading) read `GermDifficulty.Level`, the colony's level while active and Default
  otherwise; Germs Absorbed ([germs-absorbed.md](germs-absorbed.md)) reads the same property.
- World generation: a prefix on `OfflineWorldGen.DoWorldGenInitialize` (main thread) reads the chosen level into a
  static multiplier; a postfix on `TerrainCell.GetElementOverride` (generation thread) multiplies the germ amount of
  biome bands that set one.

## Patches

Postfixes only, plus two non-skipping prefixes (`SaveLoader.LoadFromWorldGen`, `OfflineWorldGen.DoWorldGenInitialize`);
none on the core germ methods. `Db.Initialize`, `CustomGameSettings.OnPrefabInit`, `CustomGameSettings.GetSettingsForMetrics`,
`Game.Load`, `SicknessInstance.TotalCureSpeedMultiplier` (getter), `SteppedInMonitor.GetWetFeet` / `GetSoaked`,
`Crop.SpawnAndGetSomeFruit`, `TerrainCell.GetElementOverride`, and the shared save bracket.

## Not built here (later features)

The illness stages of Germs Absorbed (including Scarred Lungs, now an after-effect of Slimelung's stage 2), Internal
Contamination. They read `GermDifficulty.Level`.

## Tests

`tools/tests/GermDifficultyTest.cs` (steps in its header), `GermDifficultyNoMod.cs` (a `-WithoutGravitasToolkit` launch),
`AllOff.cs`. Moono, 2026-11-27, `B5_E1_SO.sav` (Spaced Out, all DLCs), 4 launches:

| Check | Default | Hardy | Virulent |
|---|---|---|---|
| Slimelung half-life measured in a sealed oxygen chamber (280 s) | 1,201.6 s (want 1,200) | 3,005.4 (3,000) | 6,014.3 (6,000) |
| Food Poisoning doubling on food spawned before the level was set | 12,143 s (12,000) | 6,017.7 (6,000) | 3,007.3 (3,000) |
| Untreated recovery factor Minor / Major; doctored | 1 / 1; 1 | 0.5 / 0.75; 1 | 0.333 / 0.667; 1 |
| Food Poisoning stamina on a patient per cycle | -30 | -40 | -50 |
| Patient's body: seed after 8 s; growth over 120 s from 2,000; cap | 0; none | 1,009; 2,622 (2,639); 3,000 | 1,009; 2,622; 12,000 |
| Item picked up by the patient at the cap | | 150 (5 %) | 600 |
| Harvest germs, Bristle Blossom, water at 950 germs/kg | 0 | 114 (114) | 1,140 (1,140) |
| Wading, 8 s in Polluted Water at 2,000 germs/kg | 0 | 0 | 18,004 (16,066 ± 20 %) |
| Slimelung on the start asteroid, same seed, against Default | | | x2.93 |

Also: database values at each level (40/40), Germs right after Disease in the game's screen and after Radiation in
the New colony window, not coordinated, not in metrics; saves: Default names nothing, Hardy and Virulent name the
setting; a vanilla save loaded after a Virulent one in the same session measures the game's rules (35/35); a Hardy
save loads at Hardy; with all options off (`AllOff Audit` 29/29, nothing patched) it plays the base game, keeps
"Hardy" inert (one "Quality settings missing" warning) and, saved again, comes back at Hardy with the option on; a
Virulent save loads without the mod with the game's rules and the entry kept (6/6). Screenshots at 100 %, 135 % and
1280x800 (local, `_testshots/germs/`).

## Only the original player can confirm

- The row and its tooltips in the game's settings screen and in the New colony window, the "?" table's look, at 100 %,
  135 % and 1280x800.
- A Hardy or Virulent colony played for some cycles: whether the pressure feels fair.
