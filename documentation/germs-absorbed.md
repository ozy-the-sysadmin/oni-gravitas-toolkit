# Germs Absorbed (option `GermsAbsorbed`)

Each Duplicant absorbs the germs it takes in, per germ type, and falls sick when the amount passes a threshold: a
visible, dose-driven amount in place of the game's hidden contraction roll. Includes the "Sickness" colony diagnostic.
Code: `src/GravitasToolkit/Features/GermsAbsorbed.cs` (feature, patches), `Features/GermsAbsorbed/` (`AbsorbedGermRules`
numbers, `AbsorbedGerms` per-Duplicant component, `AbsorbedGermsUi` rows, immune panel and hover line,
`SicknessDiagnostic`, texts, the diagnostic's icon). Verified against the decompiled U60 game (build 763796). Illness
stages 2-4, death and after-effects: [illness-stages.md](illness-stages.md). Radiation germs (Spaced Out, Hardy and
Virulent): [internal-contamination.md](internal-contamination.md).

## What the game does (and what this replaces)

Every intake goes through `GermExposureMonitor.Instance.InjectDisease`: a breath (`OnAirConsumed`, one per
`OxygenBreather.Sim200ms`), a meal (`OnEatComplete`), a drink (Water Cooler, Espresso, Juicer, Soda Fountain) or a
Brackwax tube ride (Contact). An exposure above the entry's threshold moves the Duplicant to Contact, then Exposed in
tiers (10 + 10 + 15 s of breathing), and adds its contraction chance to a colony-wide accumulator per germ
(`GermExposureTracker`); each time it passes 1, an Exposed Duplicant picked at random becomes Contracted and falls sick
at the next wake-up (`OnSleepFinished`). So the game already pays out an expected value, pooled over the colony.

## The mechanic as built

| | Default | Hardy | Virulent |
|---|---|---|---|
| Threshold Slimelung / Food Poisoning / Zombie Spores | 120,000 / 8,300 / 47,000 | 80,000 / 5,500 / 31,000 | 60,000 / 4,200 / 24,000 |
| Thresholds per Duplicant | x its constitution, 0.85 to 1.15, two figures | same | same |
| Most absorbed in one cycle | the reference dose: Slimelung 17,500, Food Poisoning 900 | no limit | no limit |
| Floor of a meal, drink or tube ride (x the entry's exposure threshold) | x1 (100 Food Poisoning) | x0.5 | x0.25 |
| Floor of a breath, as a concentration | Slimelung 5,000/kg, Zombie Spores 50/kg | x0.5 | x0.25 |
| Germs on the body taken in a second (illnesses caught by eating or contact) | 0 | 0.01 % | 0.03 % |
| Clearance | 5 %/cycle, x3 asleep, x5 doctored | same | same |

- **Tracked germs**: every `TUNING.GERM_EXPOSURE.TYPES` entry with a sickness that does not infect at once, read from the
  database (base game: Food Poisoning, Slimelung, Zombie Spores; a modded germ with such an entry too). Allergies,
  Smelled Flowers and germs without a sickness keep the game's rules, except radiation germs at Hardy and Virulent,
  tracked as a contaminant ([internal-contamination.md](internal-contamination.md)).
- **Thresholds** come from the game's own odds: `T = dose x (1 - (1 - q) ^ (1 / chance)) / q`, `q` = 6.25 % (average
  clearance on the default schedule), two significant figures, then x2/3 (Hardy) and x1/2 (Virulent). Reference dose:
  inhaled 35 s at 10,000 germs/kg (17,500 Slimelung), eaten one Mush Bar (1,000 germs, the Microbe Musher's; 900 Food
  Poisoning above the floor). A modded germ gets its threshold from the same formula.
- **Constitution**: each Duplicant's thresholds are the level's times a factor drawn once between 0.85 and 1.15 (saved),
  rounded to two figures, so a crew on the same route does not fall sick on the same morning.
- **Cycle limit (Default only)**: a Duplicant absorbs at most the reference dose of a germ per cycle (the dose of the
  game's highest exposure tier, which the game's own odds never exceed in a cycle). So at Default no exposure makes
  anyone sick sooner than the game's mean: Slimelung in 9 cycles of heavy exposure, Food Poisoning in 13 cycles of one
  Mush Bar a day (the game: 8.4 and 13.2 on average). Hardy and Virulent have no limit: heavy exposure there is a
  matter of minutes.
- **Intake** per event: `(germs - floor) x share`, `share = c(r0 + R) / c(r0)` with the game's contraction curve `c`,
  `R` the Germ Resistance total, `r0` the entry's base resistance (+3 for an illness caught only by eating). Germ
  Resistance +1 absorbs x0.64 of Slimelung, Total Immunity nothing. The game's gates still apply (innate immunity,
  required and excluded traits such as Iron Gut, the recovery effects). Absorbed germs stop rising at 3 thresholds.
- **Breaths** are counted as standard breaths at the gas's concentration: `(germs/kg - floor/kg) x 0.1 kg/s x the
  breath's duration`. See the differences below.
- **Clearance** every second, `A x e^(-0.05 x mult x dt / 600)`: x5 while doctored (the game's `DoctoredLevel`), x3
  asleep, x1 awake, none while sick with that germ's illness and not doctored. A cure (time, medicine, doctor) sets the
  amount to 0; the game's recovery effect then blocks intake as usual.
- **Falling sick**: a non-skipping prefix on `GermExposureMonitor.Instance.OnSleepFinished` marks a tracked germ past
  its threshold as Contracted (with the last intake's source in the game's `lastDiseaseSources`); the game's own code
  then infects with its "Contracted by" text. A Duplicant who never sleeps is never infected, as in the game.
- **The game's roll** never sees a tracked germ: a postfix on `IsExposureValidForTraits` answers false for it (our code
  asks the real gate through a bypass flag), so no Contact, no Exposed, no accumulator. Turned on (at load or in game),
  Contact and Exposed states of tracked germs go back to None; a Contracted one from before still wakes up sick.

## UI as built

| Place | Content |
|---|---|
| Condition panel (Status tab) | "Absorbed Slimelung: 62%" (share of the threshold, as the status line) after Absorbed Rad Dose, one row per tracked germ at 1 germ or more, the game's germ icon (`ui_icon_immunelevel`) and trend arrow (net intake less clearance); the amount and threshold in full in the tooltip, so the row keeps the panel's own text size on one line, even at 160 % UI scale (owner decision 11); without a threshold, the short amount alone ("7.4k", "74k", "1.2M") |
| Row and status tooltip | name, value / threshold, then only what applies: Breathing +n/s, "Skin, until washed: +n/s", the last meal/drink/ride "Mush Bar: +900" (120 s), Clearing -5/-15/-25 %/cycle, "Germ Resistance +1: ×0.64", "No more absorbed this cycle" (Default's limit reached), "Sick on waking"; the status line adds "Click to jump to the last exposure location" |
| Status line | "Absorbed Slimelung: 62%" while germs came in during the last 10 s or from half the threshold, not while sick with it; yellow with the game's exclamation icon from 75 %, "Absorbed Slimelung: 104%, sick on waking" past the threshold; a click centres the camera on the last intake and opens the germ overlay (as the game's exposure lines) |
| Details tab | the panel titled "IMMUNE SYSTEM" (the game's "CONTRACTION RATES" while off): "• Slimelung: 120,000", with " · ×0.64" when Germ Resistance is not 0 (×0.00 when immune); tooltip "Sick at", "Share absorbed" |
| Germ overlay hover card | under the cell's germ line, breathable gas only: "Inhaled: +500/s, sick in 0.4 cycles" at the colony's level, before Germ Resistance (a Duplicant without a suit); the time for a Duplicant starting from none who stays there, awake clearance included (in whole cycles when Default's limit applies); "Inhaled: +20/s" alone when clearance keeps it below the threshold |
| Sickness diagnostic | right-hand sidebar, see below |

### Sickness diagnostic

`SicknessDiagnostic`, id `GravitasToolkit.Sickness`, name "Sickness", icon: the shipped art
(`Features/GermsAbsorbed/sickness_diagnostic.png`, 128 px, embedded in the DLL, loaded into the game's sprites as
`GravitasToolkit_SicknessDiagnostic`; the game's `crew_state_sick` if it cannot be loaded). Value: the number of
Duplicants on the world sick with a tracked illness (Radiation Sickness, Allergies and Sunburn are not counted).
Opinion of the sickest: Concern (yellow) for a minor illness at stage 1-2, Bad (red) for a major one (Zombie Spores) or
at stage 3, Duplicant threatening at stage 4. Tooltip: one line per illness, worst stage first, then by count
("• Slimelung: **2**", from stage 2 with the stage's name, at stage 4 with the shortest time left: see
[illness-stages.md](illness-stages.md)), then "• Sick on waking: **1**" and "• At risk: **2**" (Duplicants from 75 % of a threshold, not sick: lines only,
never an alert), or "• No sickness". One criterion, "Check sick". A click selects the sick Duplicants in turn, worst
first. Display: alert only (the game's default for a new diagnostic). Evaluated every 4 s with the game's diagnostics,
one pass over the world's Duplicants; the message is rebuilt only when a count, a stage or a countdown changes.

Registered by a postfix on `ColonyDiagnosticUtility.AddWorld` (diagnostic, display setting, criteria list) and a
non-skipping prefix on `ColonyDiagnosticScreen.SpawnTrackerLines` (the game's sort by name places the row). The value
is written by postfixes on the sidebar row's `Update` and on See All's `RefreshRows`: the game's value methods take its
span-based string builder, which an assembly built against .NET Framework 4.8 cannot override. Turned off in game, the
diagnostic leaves every world, the sidebar and See All rows go; the display choice stays in the save.

## Differences from the approved design, and why

| Design | As built | Why |
|---|---|---|
| Breath intake `count - floor` per breath | breath counted as a standard breath at its concentration; the floor of a breath is a concentration (5,000 Slimelung/kg at Default) | Measured in game: in Polluted Oxygen the game's "Yucky Lungs" effect raises air use to 0.13 kg/s, so the per-breath formula gave 27,450 in 35 s at 10,000/kg instead of the calibrated 17,500 (+57 %); the game's own exposure counts seconds in germy air, not air volume. The floor per breath also made intake depend on the sim step's length. As built: 17,044 measured with Yucky Lungs, 17,500 expected at exactly 10,000/kg. The design's numbers and thresholds are unchanged. |
| Contracted set when `A` passes `T`, a postfix on `RefreshStatusItems` removes the game's Exposure line | Contracted set right before the game's wake-up check (non-skipping prefix on `OnSleepFinished`) | Same result (sick on waking, the game's source text), no game status line to hide, no add/remove churn while breathing; the RefreshStatusItems patch is not needed. Turned off while asleep past the threshold: wakes up well (the game's roll resumes). |
| Intake through `InjectDisease` only | breaths through a postfix on `OnAirConsumed` (it has the breath's mass), meals, drinks and rides through `InjectDisease` | The mass is needed for the concentration above. |
| Rows "Absorbed Slimelung: 74,000 / 120,000" on one line (mock-up panel 360 px) | the share of the threshold, "62%", at the panel's own text size | The game's panel is narrower; owner decision 11 (no shrinking text). Short values ("2.6k / 7.5k") still wrapped onto two lines for Food Poisoning at 160 % UI scale (2026-12-15). |
| Status "62 %" | "62%" | The game's percent format in the same panel (Stress: 8%). |
| Immune panel "Immune System" | "IMMUNE SYSTEM" | The game writes its panel titles in capitals. |
| Germ names | plain in rows, status, tooltips and the diagnostic; with the game's codex link in the immune panel | The immune panel's other lines (Floral Scent) keep the game's link style. |

Built later in [illness-stages.md](illness-stages.md): stages 2-4, growth while sick, after-effects (Weak Stomach among
them), stage names in the diagnostic. Built later in [internal-contamination.md](internal-contamination.md): radiation
germs at Hardy and Virulent. Not built yet: the stage in the Vitals screen.

## Saves and options

- `AbsorbedGerms` (`[Serialize] Dictionary<HashedString, float>`, by germ id) on every Duplicant prefab while on
  (`PrefabComponents.AddOrKeep`, `Attach` when turned on in game), on the stored copy of a Duplicant in minion storage
  (`IStoredMinionExtension`). Off at load: kept only where saved, inert (no intake, no clearance). An id whose germ is
  not tracked stays in the save, unused.
- The diagnostic's display choice and criteria list live in the game's `ColonyDiagnosticUtility` dictionaries under
  `GravitasToolkit.Sickness`; without the mod every reader skips an id with no diagnostic.
- No `[RestartRequired]`. Off: the game's roll resumes at the next exposure, rows, status lines, the immune panel's text
  and the diagnostic go. Saves load without the mod: the component is skipped, the monitor states are the game's.

## Tests

Checked in game, with the loads with the option off and without the mod.
Moono, 2026-11-29,
`B5_E1_SO.sav` (Spaced Out, all DLCs), 8 launches, final build 138/138:

| Check | Got | Want |
|---|---|---|
| Thresholds Default / Hardy / Virulent, three germs | 120,000 / 80,000 / 60,000; 36,000 / 24,000 / 18,000; 47,000 / 31,000 / 24,000 | design table |
| One breath at 10,000 Slimelung/kg, Default / Hardy / Virulent | 100 / 150 / 175 | 100 / 150 / 175 |
| Breath at 5,000/kg (the Default floor) | 0 / 50 / 75 | 0 / 50 / 75 |
| Same breath with 30 % more air (Yucky Lungs) | 100 / 150 / 175 | unchanged |
| Meal of 4,000 Food Poisoning germs | 3,900 / 3,950 / 3,975 | 4,000 - floor |
| 10 breaths at Germ Resistance -1 / +1 / +200 | 1,530.4 / 636.4 / 0 | 1,530.4 / 636.4 / 0 |
| Recovery effect active, Slimelung eaten | 0 | 0 (the game's gates) |
| 35 s in Polluted Oxygen at 9,937/kg (Yucky Lungs on) | 17,044 | 17,295 ±2 % (design 17,500 at 10,000/kg) |
| Clearance over 600 s awake / asleep / doctored / sick | x0.9512 / x0.8607 / x0.7788 / x1 | x0.951 / x0.861 / x0.779 / x1 |
| 60 game seconds awake from 100,000 | 99,501.3 | 99,501.2 |
| Past the threshold, each level | not sick until the wake-up event, then sick, "Breathing germ-filled Polluted Oxygen"; cure resets to 0; just below: well | same |
| Cycles to pass the threshold at the reference dose (Default) | Slimelung 9, Food Poisoning 14, Zombie Spores 2 (formula 8.59 / 13.11 / 1.36) | game's mean 8.39 / 13.18 / 1.37 |
| Diagnostic: nobody / one Slimelung / plus Zombie Spores | Normal, 0, row hidden / Concern, yellow, 1, row shown / Bad, red, 2, Slimelung and Zombie lines then "Sick on waking: 1", click order sickest first; criterion off: Normal; See All value 2 | same |
| Toggle off / on in game | diagnostic, rows and status gone, amount inert, the game's Contact / back, Contact taken off | same |
| Save with Slimelung 50,000 and an unknown id; load (on) | both kept, unknown id inert | same |
| Load with the option off | amounts kept inert where saved, not on the Minion prefab, no diagnostic, the game's Contact path | same |
| Load without the mod, then save | no component, no diagnostic, See All without the row, the game's Contact path, no warning in the log | same |
| Condition rows, short values (2026-11-29) | "Absorbed Slimelung: 74k / 120k", "Absorbed Food Poisoning: 3.9k / 36k" at the panel's own text size; 0 / 999 / 1,000 / 7,449 / 9,960 / 74,000 / 999,400 / 1,240,000 / 12,000,000 shown 0 / 999 / 1k / 7.4k / 10k / 74k / 999k / 1.2M / 12M; tooltip "74,000 / 120,000" | game-style short values, full in the tooltip |

Review changes, Moono, 2026-12-11, `YT21_LateGame.sav`, 14/14 (the rows above predate them: Food Poisoning's
thresholds were then 36,000 / 24,000 / 18,000, calibrated on a 4,000-germ meal):

| Check | Got | Want |
|---|---|---|
| Thresholds Default / Hardy / Virulent | Food Poisoning 8,300 / 5,500 / 4,200; Slimelung and Zombie Spores unchanged | Mush Bar calibration |
| Cycle limit at Default | Slimelung 17,500, Food Poisoning 900, Zombie Spores 34,825; none on Hardy and Virulent | reference doses |
| Two Mush Bars in a cycle at Default | 900, "No more absorbed this cycle" in the tooltip | 900 |
| 2,000 heavy breaths, Default / Hardy | 17,500 / 255,000 | limit / none |
| Constitution | drawn once (1.059), Slimelung 130,000, Food Poisoning 8,800 for that Duplicant | 0.85-1.15, two figures |
| Status line at 59 % / 79 % / 104 % | neutral / yellow, at risk / yellow "104%, sick on waking" | same |
| Diagnostic, one Duplicant at 80 % | "• At risk: **1**" | same |
| Hover estimate, Slimelung 500/s Default / Hardy, 5/s Default | 9.0 cycles / 0.3 cycles / none | same |

Screenshots (local, `_testshots/germs/absorbed/`): Condition rows, immune panel, hover card and the diagnostic with its
tooltip at 100 %, 135 % and 1280x800; a row tooltip at 135 %.

## Only the original player can confirm

- The Condition rows' width (shrunk text) and the tooltips' look at 100 %, 135 % and 1280x800.
- The diagnostic's icon and row in the sidebar, its attention bounce and sound on a real mouse.
- A colony played for some cycles at Default: whether falling sick feels like the game's pace.
- The yellow status line from 75 % and the "At risk" line in the diagnostic's tooltip.
