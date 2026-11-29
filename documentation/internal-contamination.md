# Internal Contamination (part of option `GermsAbsorbed`, Spaced Out only)

Radiation germs (the game's "Radioactive Contaminants", germ id `RadiationSickness`) make no illness in the game: their
exposure entry names no sickness. With Germs Absorbed ([germs-absorbed.md](germs-absorbed.md)) a Duplicant absorbs
them like the other germs, and past a threshold it is contaminated: the absorbed germs irradiate it from the inside, so
the harm, the stages and death are the game's own radiation sickness. Design: `_previews/germs/absorbed.md` (sections
2, 4, 5.4; numbers proposed here where it had none). Code: `src/GravitasToolkit/Features/GermsAbsorbed/InternalContamination.cs`
(data, the per-Duplicant part), with `AbsorbedGermRules.cs` (the germ tracked as a contaminant), `SicknessDiagnostic.cs`,
`IllnessStages.cs` (the after-effect). Verified against the decompiled U60 game (build 763796).

## What the game does (verified)

| Fact | Code |
|---|---|
| Radiation germs exist only with radiation on (Spaced Out): the disease is added to the database only then | `Database/Diseases.cs` (`DlcManager.FeatureRadiationEnabled()`) |
| Their exposure entry has `sickness_id = null` (threshold 1, base resistance -2) | `TUNING/GERM_EXPOSURE.cs` |
| Sources: a radbolt leaves 5 germs in each cell it crosses, 50 germs per rad of payload on what it hits (a Duplicant's body included) and in the Fallout it makes; nuclear waste (reactor, Beetas, comets) carries them; half-life 600 s everywhere | `HighEnergyParticle.cs`, `Reactor.cs`, `Bee.cs`, `Klei.AI/RadiationPoisoning.cs` |
| Radiation sickness: `RadiationBalance` amount; Minor 100, Major 300, Extreme 600, Deadly 900 rads, each x the Radiation setting (0.33 Hardest to 100 Easiest); Deadly incapacitates; the game's effects `RadiationExposureMinor/Major/Extreme`; vomits 5 a cycle at Major, 10 at Extreme (20 rads each) | `RadiationMonitor.cs`, `VomitChore.cs` |
| Recovery: a toilet use takes up to 100 rads (x the setting); Basic Rad Pill -100 rads a cycle, Intermediate Rad Pill -400 (the `RadiationRecovery` attribute, measured); a Sick Bay cot brings a Deadly Duplicant back to Extreme | `ToiletWorkableUse.cs`, `Clinic.cs` |

## The mechanic as built

| Radioactive Contaminants | Default | Hardy | Virulent |
|---|---|---|---|
| Absorbed | not tracked (the game's rules) | yes | yes |
| Contaminated from (absorbed germs) | | 30,000 | 15,000 |
| Rads a cycle while contaminated | | 1 per 1,500 absorbed | 1 per 750 absorbed |
| At the threshold / at the cap | | 20 / 600 rads a cycle | 20 / 600 |
| Floor (germs of an event not absorbed) | | 0.5 | 0.25 |
| Germs on the body taken in a second | | 0.01 % | 0.03 % |

- **Intake**: breaths, meals, drinks, tube rides and germs on the body, through the same callbacks as the other germs
  (any way in counts: there is no illness with vectors). Germ Resistance does not cut it (it is not a pathogen);
  Radiation Resistance cuts the rads, as it does for the radiation of a cell (`RadiationMonitor.CheckRadiationLevel`).
- **Clearance** as for every absorbed germ: 5 % a cycle awake, x3 asleep, x5 doctored. It never stops: contamination is
  not a sickness the clearance waits on.
- **Contaminated** while absorbed >= the threshold (checked every second, no waking needed: it is not an infection).
  Every second the absorbed germs add `absorbed / rate x (1 - Radiation Resistance)` rads a cycle to `RadiationBalance`;
  the game's `RadiationMonitor` then does the rest (stages, effects, vomits, incapacitation, death by radiation).
- **Treatment**: a doctor (Sick Bay or Triage Cot, the game's `DoctoredLevel`) clears the germs five times as fast
  (25 % a cycle); Rad Pills do not touch the germs but their recovery outweighs the rads (a Basic Rad Pill offsets
  75,000 absorbed germs at Virulent, an Intermediate one 300,000); toilets and vomits take rads off as in the game.
- **After-effect, Irradiated Marrow**: max health -20 for 10 cycles, when a radiation sickness that reached Extreme
  while the Duplicant was contaminated (at any time of that episode) ends (rads below Minor). Saved per germ id: the
  episode's worst stage, from the moment of contamination until the radiation sickness ends.
- **The game's exposure entry** for radiation germs is taken over (our trait-gate postfix answers false) only where the
  level tracks them, so its Contact/Exposed states, which lead nowhere, stay off; at Default it is left to the game.
- **DLC**: without Spaced Out (or with radiation off) the germ is absent, nothing is tracked as a contaminant and
  Irradiated Marrow is not registered: nothing of it exists. A germ another mod gives an illness is tracked as an
  illness instead.

Why these numbers: the rate is the design's (a dose of D germs gives about D / 97 rads at Hardy, D / 48 at Virulent
with the clearance, against the radbolt's own 50 germs per rad: absorbing what a bolt leaves about doubles its harm).
The threshold is where that reaches 20 rads a cycle, a fifth of a toilet visit: below it the body copes. The cap (600
rads a cycle) is the game's Extreme line in one cycle: contamination alone can bring a Duplicant to Extreme in a cycle,
and to Deadly only if nobody treats it (vomits and toilets take 100-300 rads a cycle off). Hardy and Virulent differ by
Klei's x1/2 step; Default stays the game's.

| Example, Virulent | Contaminated | Rads a cycle | Untreated, below the threshold after | Doctored |
|---|---|---|---|---|
| 25,000 absorbed (a 500-rad bolt's germs, a fifth taken in) | yes | 33 | 8 cycles | 2 cycles |
| 100,000 | yes | 133 | 30 cycles (toilets take 100 a cycle) | 7.6 cycles |
| 450,000 (cap) | yes | 600 | | Extreme in about 1 cycle untreated |

## What the player sees

| Place | Content |
|---|---|
| Condition row | "Absorbed Radioactive Contaminants: 60k / 15k" (at Default, where not tracked, the amount alone if any is left) |
| Status line | "Internal Contamination: +80 rads/cycle" (red, exclamation), beside the game's "Major Radiation Sickness"; before contamination the usual "Absorbed Radioactive Contaminants: 62%" |
| Its tooltip | **Internal Contamination**, "Absorbed Radioactive Contaminants: 60,000 / 15,000", intake lines, "Clearing: -5%/cycle", "Irradiating: +80 rads/cycle", Radiation Resistance when not 0, the game's current stage name, "If it reaches Extreme: Irradiated Marrow, 10.0 cycles" |
| Notification | "Internal Contamination" (red, expires like the game's), when it starts |
| Sickness diagnostic | counted; line "• Internal Contamination: 1, Major Radiation Sickness" (the game's stage names); Concern, Bad from Extreme, Duplicant threatening at Deadly |
| Hover card, germ overlay | "Inhaled: +n/s" over breathable gas with radiation germs, at Hardy and Virulent |

## Option off, saves

- Turned off in a session: the status line and notification go, no rads are added, the absorbed amount and the
  episode's worst stage stay inert in the save. On again: back.
- Saved by germ id (`RadiationSickness`) in `AbsorbedGerms`; a save without Spaced Out cannot hold it.
- Without the mod: the component is skipped by the loader, Irradiated Marrow is dropped by the game's own check, the
  rads already given stay as the game's own radiation.

## Differences from the design

| Design | As built | Why |
|---|---|---|
| Rads from any amount (`A x rate`), no threshold | from a threshold (Hardy 30,000, Virulent 15,000) | Brief: "past the threshold the Duplicant gets Internal Contamination"; a trace from a radbolt path should not flag a Duplicant |
| Germ Resistance on intake for every tracked germ | not for radiation germs | Not a pathogen; Radiation Resistance acts on the rads instead (as the design says) |
| Irradiated Marrow when Internal Contamination "was above 0" during an Extreme episode | when the Duplicant was contaminated (past the threshold) during it | Same reason as the threshold |
| Cap 3 thresholds (the illnesses') | where it adds 600 rads a cycle | 3 thresholds would cap it at 60 rads a cycle, never reaching the game's stages |
| Status line "Absorbed Radioactive Contaminants: 12,000" with no threshold | "Internal Contamination: +n rads/cycle" when contaminated; the row shows the threshold | A named condition the player can read and act on |

## Tests

`tools/tests/InternalContaminationTest.cs` (steps in its header), `InternalContaminationNoMod.cs`, `AllOff.cs`.
Moono, 2026-11-29, `B5_E1_SO.sav` (Spaced Out, all DLCs, Radiation setting Default); final build: `rules;intake;rads;
treat;marrow;diag;toggle;stages` 78/78; save, load on, load with all options off, load without the mod in their own
launches; `base` in a base-game colony generated in a `-BaseGame` launch.

| Check | Got | Want |
|---|---|---|
| Tracked as a contaminant | germ `RadiationSickness`, no illness, thresholds 0 / 30,000 / 15,000, germs per rad 0 / 1,500 / 750, cap 0 / 900,000 / 450,000, the game's entry (no illness) taken over at Virulent, left at Default | same |
| A breath at 5,000/kg, Default / Hardy / Virulent | 0 / 99.50 / 99.75 | (5,000 - floor) x a standard breath |
| A meal of 5,000; the same at Germ Resistance +2 | 0 / 4,999.5 / 4,999.75; unchanged | not cut by Germ Resistance |
| 10 s with 100,000 on the body | 0 / 99.0 / 299.9 | 0 / 100 / 300 |
| 14,999 absorbed at Virulent; then a meal of 10 | not contaminated, no rads; contaminated (15,007.5), status line "Internal Contamination: +20 rads/cycle", no Absorbed % line, notification | threshold crossing |
| Rads over a cycle (our tick alone, clearance running) | Virulent 30,000 / 60,000: 39.01 / 78.03; Hardy 45,000 / 60,000: 29.26 / 39.01; Default 60,000: 0 | 39.02 / 78.03; 29.26 / 39.02; 0 |
| Radiation Resistance 50 %, Virulent 60,000 | 39.01 | half |
| From 15,100, one cycle | 14,364: contamination, status line and notification over | ends below the threshold |
| Clearance a cycle awake / doctored | x0.9512 / x0.7788 | x0.951 / x0.779 |
| Rad Pills (the game's recovery) | Basic -100 rads a cycle (offsets 75,000 absorbed at Virulent), Intermediate -400 (300,000) | lower than 0 |
| The game's stages at the cap (1 rad a second), from 10 rads below each | Minor 11.6 s, Major 11.0 s, Extreme 11.0 s, each with the game's effect; Extreme not incapacitated; Deadly read at 899.5 + 1 s (paused) | 10 ±3 s |
| Irradiated Marrow | Extreme while contaminated, then over: 6,000 s, max health -20; Extreme without contamination: none; Major while contaminated: none; contaminated at Minor, Extreme later in the episode: given | design 5.4 |
| Diagnostic | nobody: Normal; contaminated, no sickness: 1, Concern, "Internal Contamination: 1"; Major: "..., Major Radiation Sickness", Concern; Extreme: Bad; Deadly: Duplicant threatening; cleared: Normal | same |
| Option off in the session | status line and notification gone, no rads over 600 s, amount inert; on again: contaminated, rads | same |
| Save (40,000, the episode's worst stage Extreme, 250 rads); load on | amount and worst stage kept by germ id; contaminated, status line and notification back, rads | same |
| Same save, all options off at load | amount and stage kept inert, no status line, no notification | same |
| Same save without the mod | no component, no effect or status line of the mod, the game's 250 rads kept, alive, no error in the log | loads clean |
| `AllOff` `Audit ""` / `live` (B5_E1_SO, all off) | 29/29 / 48/48 | all pass |
| Base game without Spaced Out | no radiation germ, nothing tracked as a contaminant (3 germs), no Irradiated Marrow, Germs Absorbed and its diagnostic on | nothing of it exists |

Screenshots (local, `_testshots/germs/contamination/`): status line and tooltip, notification, diagnostic, Condition
row at 100 %, 135 % and 1280x800.

## Only the original player can confirm

- The look of the tooltip and the red status line with real fonts.
- A Spaced Out colony at Hardy or Virulent with radbolt work: whether real intake reaches the threshold at all, and
  how often (numbers to tune: threshold, rate, cap).
