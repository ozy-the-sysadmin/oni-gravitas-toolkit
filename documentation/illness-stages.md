# Illness stages (part of option `GermsAbsorbed`)

An untreated illness caught through Germs Absorbed ([germs-absorbed.md](germs-absorbed.md)) gets worse in named stages,
can kill on Virulent, and leaves an after-effect once cured. Part of the `GermsAbsorbed` option: it needs no option of
its own because the colony's Germs level ([germ-difficulty.md](germ-difficulty.md)) already decides it, and Default
(also the level whenever `GermDifficulty` is off) never leaves stage 1, the game's own illness. Code:
`src/GravitasToolkit/Features/GermsAbsorbed/IllnessStages.cs` (data, effects), `AbsorbedGermsStages.cs` (the course on
each Duplicant), `GermsAbsorbed.cs` (patches), `SicknessDiagnostic.cs` (stage lines). Verified against the decompiled
U60 game (build 763796).

## The ladder

| # | Stage | From | Left |
|---|---|---|---|
| 1 | the game's illness, unchanged on every level | waking up past the threshold `T` | cured |
| 2 | per illness (generic "Severe") | absorbed `A >= 1.5 T` | `A < 1.5 T` |
| 3 | per illness (generic "Critical") | `A >= 2 T` | `A < 2 T` |
| 4 | per illness (generic "Dying") | 1 cycle at stage 3-4 untreated | doctored |
| - | death, the game's "Succumbed to Disease" (`Deaths.FatalDisease`) | 3 cycles at stage 3-4 untreated | |

| | Default | Hardy | Virulent |
|---|---|---|---|
| Highest stage | 1 | 2 | 4 (Food Poisoning 3, never lethal) |
| Growth while sick and not doctored, a share of `T` a cycle | none | 10 %, up to 1.5 `T` | 20 %, up to 2 `T` |
| Zombie Spores growth | none | half (5 %) | double (40 %) |

- **Treatment** is being doctored (`DoctoredLevel > 0`, the game's `IsDoctored`): growth stops, the clearance runs at x5
  (25 %/cycle, `A(t) = A0 e^(-0.25 t)`), the stage falls with `A`, the death count is back to 0 at once and every
  symptom stops. Medicine ends the illness (`A` = 0).
- **No natural recovery at stages 3-4 untreated**: the game's `percentRecovered` waits. A non-skipping prefix on
  `SicknessInstance.StatesInstance.UpdateProgress` records whether this tick is held, a postfix on the
  `TotalCureSpeedMultiplier` getter then answers 0; the time shown elsewhere is the game's own.
- **Death**: `DeathMonitor.Instance.Kill(Db.Get().Deaths.FatalDisease)`, what the game's own unused `fatality_pre`
  state does (`Klei.AI/SicknessInstance.cs`). The shared `Sickness.fatalityDuration` is not set: it would count from
  infection and add the game's death line to every case.
- **Saved** per germ id (`AbsorbedGerms`): the peak stage and the seconds untreated at stage 3-4. Not saved: stage
  effects, notifications, trances, coughs (applied again from the saved values after a load).

## Stages per illness

Values are the stage's own, on top of the game's illness (Slimelung Athletics -3, Zombie Spores -10 on 11 attributes).

| Illness | 2 | 3 | 4 | After the cure |
|---|---|---|---|---|
| Slimelung | **Clogged Lungs**: Athletics -1, Breath -0.25 x the breath rate (-1.36 %/s in all), an extra cough every 20 s (one every 10 s with the game's) | **Drowning in Slime**: Athletics -7 (-10 in all), Breath -0.75 x (-1.82 %/s), coughs as 2 | **Choking**: as 3 | **Scarred Lungs**: oxygen use +0.025 kg/s, Athletics -1 |
| Food Poisoning | **Dysentery**: Bladder +1/3 %/s (+400 %/cycle in all), vomits every 200 s | **Dehydrated**: as 2, Stamina -25 %/cycle, Athletics -10, vomits every 120 s | none | **Weak Stomach**: Food Poisoning at half the threshold |
| Zombie Spores | **Fungal Fog**: shambles, Athletics -5 | **Spore Trance**: as 2, a trance every 150-300 s | **Overgrown**: as 2, a trance every 120-180 s, a puff of 250 spores every 30 s | **Fungal Fatigue**: Stamina -25 %/cycle, Learning -2 |
| Another mod's germ | **Severe**: Athletics -4, Stamina -25 %/cycle | **Critical**: Athletics -10, the other 10 attributes -5 | **Dying**: as 3 | none |

After-effects last 10 cycles after peaking at stage 2, 20 after stage 3 or 4 (`Effects.Add(..., should_save: true)`,
then the instance's time). No stage refuses work (owner): penalties and symptoms only; the chore groups a Duplicant is
permitted are unchanged at every stage.

Stage effects are hidden `Effect`s (`show_in_ui` false), registered in the game's effects at database start whether the
option is on or not, added unsaved. Their modifiers read the stage's name when shown, so the attribute tooltips say
"Drowning in Slime: -7". After-effects are visible effects with the game's countdown.

### Symptoms

- **Coughs and puffs**: the game's cough emote (Zombie Spores: the small cough) as a reactable; when it ends the germs
  come out where the Duplicant stands: Slimelung as the game's cough (0.1 kg Polluted Oxygen, 1,000 germs, into an
  airtight suit when worn), Zombie Spores 250 spores into the cell's gas (`SimMessages.ModifyDiseaseOnCell`; an airtight
  suit keeps them in). Not while asleep or without air.
- **Vomits**: the game's `VomitChore` (Polluted Water, no germs), as Radiation Sickness's; not while asleep.
- **Shambling**: an anim override above the spore walk (priority 11 over the illness's 10), the zombie walk
  (`ZombieWalk.cs`; approved preview `_previews/art/zombie-walk/`, local): built at load from the game's own walk
  (`anim_loco_new_kanim` floor walk) with the arms held out rigid, the game's own glove (frame 1, open) carried by the
  straight forearm, turned 50 deg at the wrist to point straight along it (so every outfit glove, suit and
  bionic hand keeps its own drawing), a fixed zombie face, and at stage 4 an olive tint (skin symbols at 70 % of
  0.68/0.78/0.46; the game's spore head effect, a pale mask over the face, at 0.74/0.51/0.09, measured in game so a
  tan face reads as the preview's olive) with spots on the head. Mouth sets drawn with more than a mouth (mouth_008,
  Higby's mustache; mouth_006, a bionic's screen mouth) keep their own Zombie face mouth. A Duplicant whose textures
  leave none of the 13 slots for ours (many outfit pieces at once) shows its own Zombie face, without spots. While the
  arms rise and lower, each arm part blends relative to its parent (upper arm, forearm), so the glove and cuffs stay
  on the arm. The art (eyes, mouth, spots) is three embedded PNGs packed into one texture at first use and drawn
  through three symbol frames the mod appends to the Duplicant anim group (frames past the end of `snapto_mouth` and
  `snapto_headshape`), filled per Duplicant after the game's own symbol overrides. Start: the pre is the game's 4
  frames plus one loop (20 frames), the arms rising over 14; stop: the game never plays the walk's pst (it cuts to the
  idle), so a `Navigator.Stop` postfix plays ours (16 frames at 22.5 a second, arms lowering) before the idle; a
  chore that plays its own anim cuts it. Steps, ladders, poles, tubes and the jet suit's flight keep the game's anims.
  Nothing is saved; if the walk cannot be built, the base game's wounded walk is used.
- **Spore Trance**: the Narcolepsy trait's pieces (`Narcolepsy.cs`): a `SleepChore` on a sleep locator in the
  Duplicant's own cell, with the `Narcolepsy` urge. Its chore type is our own, `GravitasToolkitSporeTrance`, made at
  database start from the game's `Narcolepsy` (same urge, priorities, interrupt priority) under the name "Spore
  Trance", so the errand reads "Spore Trance"; its status item is null, so the chore sets no line of its own (a chore
  puts its type's status item in the Duplicant's main status slot when it starts, `StandardChoreBase.Begin`). The sleep
  effect is our hidden copy of the game's `NarcolepticSleep` ("Narcoleptic Nap", same modifiers, named "Spore Trance"
  in attribute tooltips). So the only status line naming it is the illness's own, "Zombie Spores: Spore Trance". The trait's `IsOkayTimeToSleep` precondition (it asks the trait's component) is taken off
  our chore. Not the `Narcolepsy` component itself: its timings are shared statics and it would touch a Duplicant with
  the trait. A trance lasts 30-60 s once asleep, the next comes 150-300 s (stage 4: 120-180 s) after the last ended.
  Guard rails, checked before and every second during a trance: on a floor, ladder or pole (not in a tube or flying),
  breathable air, no liquid at the feet or face, between the Duplicant's own scalding and freezing thresholds (the
  game's `ScaldingMonitor`, 345 K / 183 K without gear), not carrying a Duplicant, not doctored.

## What the player sees

| Place | Stage 2-3 | Stage 4 |
|---|---|---|
| Status line (the game's own illness line) | "Slimelung: Clogged Lungs" | "Slimelung: Choking, 1.4 cycles" |
| Its tooltip, above the game's | "Stage 2 of 4: Clogged Lungs", the stage's changes and symptoms, at stage 3-4 untreated "Fatal if untreated in" and "Sick Bay assignment required for recovery" (the game's texts; the frozen "Time to recovery" is left out), "After recovery: Scarred Lungs, 10 cycles" | same |
| Notification (left) | "Slimelung: Clogged Lungs", yellow (red for Zombie Spores); stage 3 red; both expire like the game's; tooltip "These Duplicants are getting sicker:" and one line per Duplicant (the time left at stage 3) | "Ada is dying of Slimelung", red, one per Duplicant, stays until treated, death or option off; in the last cycle before death it turns into "Ada will die of Slimelung within a cycle", the game's Duplicant-threatening alarm (its icon and sound); tooltip "Without a doctor at a Triage Cot or medicine, Ada dies of Slimelung in 0.8 cycles." Clicking selects the Duplicant |
| Sickness diagnostic | "• Slimelung: **1**, Drowning in Slime"; yellow at stages 1-2 of a minor illness, red at stage 3 or for Zombie Spores; lines by worst stage, then major before minor, then count | "• Slimelung: **1**, Choking, **1.4 cycles**", Duplicant threatening |
| Condition row tooltip | Virulent Slimelung: "Growing: +12,000/cycle", "Clogged Lungs at 90,000", "Drowning in Slime at 120,000" (only the stages the level reaches) | |
| Attribute tooltips | the stage's name on its modifiers | |

Stage 4 is the stage from which the next change is death, so its notification names the Duplicant and the illness and
says it is fatal; each warning is shown once per stage (the last-cycle one replaces the stage-4 one, never both) and goes
as soon as the Duplicant is doctored (the stage falls back to 3), cured or dead. Doctored, then left untreated again, the
ladder counts from 0 and warns again a cycle later. After a load the warning matching the saved count comes back (a
Duplicant in its last cycle gets only the alarm). What already warned before: the game's own illness notification (from
its status item, the illness's name), the stage notifications and the Sickness diagnostic (Duplicant threatening at
stage 4); none named the Duplicant or said it would die.

The status line is the game's: from stage 2 our callbacks replace its name and tooltip callbacks, and the game's are put
back at stage 1, on cure and when the option goes off. No icon over the head (owner).

## Option off, saves

- Turned off in a session: stage effects, notifications, status texts, coughs, vomits not yet started, shambling and
  trances end; the peak and the death count stay frozen in the save; the game's recovery runs again. After-effects
  already applied run out. Turned on again, the stage comes back from the amount.
- Off at load: nothing is applied; the saved values stay inert; after-effects keep running out (their effects are
  registered regardless).
- Without the mod: the component is skipped by the loader, after-effects are dropped by the game's own check
  (`Effects.OnSpawn`), nothing of a stage was saved by the game.

## Differences from the design (`absorbed.md` section 5 and the owner decisions)

| Design | As built | Why |
|---|---|---|
| Our own status item replaces the game's from stage 2 | the game's status item renamed through its callbacks | Same text and tooltip, no add/remove of the game's item (which its state machine owns); stage 1 untouched |
| Stage effects and refused chore groups (5.3) | penalties only, no refusal | Owner decision 6 |
| Drowning in Slime Athletics -6 in all | -10 in all; Dehydrated Athletics -10 | Owner decision 6 ("about -10 Athletics at stage 3") |
| Fungal Fog Athletics -5, Learning -10 | Athletics -5 only (the slower shamble) | Owner decision 8: zombie stages through behaviour, not raw penalties |
| Stage walks for every illness (section 6) | shamble for Zombie Spores only; Slimelung and Food Poisoning keep the game's walk | In this build's scope; the walk is data (`IllnessStage.Shamble`) |
| Vitals screen Disease column rewritten | not built | Not in this build's scope; the status line and diagnostic carry the stage |
| Spore Trance every 150-300 s at stages 3-4 | stage 3 150-300 s, stage 4 120-180 s | Owner decision 8: "more frequent trances" at stage 4, with at least 2 minutes between two |
| Overgrown: puffs of spores, "small enough that a Sick Bay with a sanitiser or chlorine keeps them in check" | 250 spores every 30 s (first build: 1,000 every 60 s) | Measured (below): 1,000 spores in a room at 1.8 kg a cell stay above the 250/kg Zombie Spores need in gas and barely decay (half-life 12,000 s), so puffs piled up in a normal Sick Bay; 250 die out in about 90 s there, and chlorine halves them every 10 s. A sanitiser cleans the Duplicant, not the air: it does nothing against puffs. Puffs stop while the Duplicant is doctored anyway |

Symptoms that wait on the game: coughs and spore puffs go through the game's reaction system (a Duplicant reacts while
moving, and not during a higher-priority errand such as a player's Move To), exactly as the game's own Slimelung cough;
measured, they keep pace with it. A vomit due while the last one still runs follows it 10 s later.

## Tests

Checked in game, with the diagnostic order and the loads with the option off and without the mod. Moono, 2026-11-29, `B5_E1_SO.sav` (Spaced Out, all DLCs),
9 launches, final build: all checks passed (168/168 in one run, the others in their own runs).
Polish of 2026-11-29 (trance errand, puffs, short rows): `lab;zombie;puffs` 33/33, `spores` measured, the regression
`lab;ladder;treat;effects;after;notes;diag;toggle` 159/159; base game below.

| Check | Got | Want |
|---|---|---|
| Stage at 1 / 1.49 / 1.5 / 1.99 / 2 / 2.5 `T`, 3 levels x 3 illnesses | Default 1 everywhere; Hardy 1 1 2 2 2 2; Virulent 1 1 2 2 3 3 | same |
| Growth over a cycle untreated, in `T`: Default / Hardy / Virulent | 0 / 0.1 / 0.2; Zombie Spores 0 / 0.05 / 0.4 | same |
| Hardy, 4,000 s from 1.45 `T` | stops at 1.500 `T`, stage 2, still 2 after 2 more cycles | cap 1.5, stage 2 |
| Virulent Slimelung at 2 `T` | stage 3 at 599 s, 4 at 600 s, then 1,200 s to death | same |
| Virulent Food Poisoning at 2 `T`, 2,000 s | stage 3, no death count, alive | never lethal |
| Timeline Virulent from `T` (cycles to stage 2 / 3 / 4) | Slimelung 2.50 / 5.00 / 6.00; Food Poisoning 2.50 / 5.00 / never; Zombie Spores 1.25 / 2.50 / 3.50 | design 7.2 |
| Timeline Hardy | stage 2 at 5.00 (Slimelung, Food Poisoning), 10.00 (Zombie Spores, half rate); never 3 | same |
| Death untreated, Virulent, from falling sick | Slimelung 8.00 cycles, Zombie Spores 5.50; the game's "Succumbed to Disease", then dying | 8.0 / 5.5 |
| Doctored from 2 `T` | below 1.5 `T` after 1.152 cycles, below `T` after 2.773; death count 0 at once; stage 4 left at once | 1.151 / 2.773 |
| The game's recovery over 30 s | stage 3 untreated +0; stage 2 untreated +0.0045; stage 3 doctored +0.0135 | held / runs / runs |
| Stage effects against stage 1 | Slimelung Athletics -1 / -7 / -7, Breath -0.227 / -0.682 / -0.682 %/s; Food Poisoning Bladder +0.333 %/s, stage 3 Stamina -0.0417 /s and Athletics -10; Zombie Spores Athletics -5 | table above |
| Chore groups permitted at every stage of every illness | unchanged (16 groups) | no refused work |
| Attribute tooltip at stage 3 | "Drowning in Slime: -7" under the game's "Slimelung: -3" | stage name |
| After-effect after peak 1 / 2 / 3, three illnesses | none / 6,000 s / 12,000 s; Scarred Lungs `AirConsumptionRate` +0.025, Athletics -1; Fungal Fatigue Stamina -0.04167/s, Learning -2; Weak Stomach: Food Poisoning threshold 18,000 -> 9,000, Slimelung unchanged | 0 / 10 / 20 cycles |
| Notifications, Slimelung stage 2 / 3 / 4 | "Slimelung: Clogged Lungs" BadMinor expiring; "Drowning in Slime" Bad expiring; "Choking" Bad, not expiring; cleared when doctored; Zombie Spores stage 2 Bad; gone on cure | same |
| Dying warnings, Virulent Slimelung from 2 `T` (Moono, 2026-12-10, `B5_E1_SO.sav`) | stage 3: "Slimelung: Drowning in Slime" only; stage 4: one note "Higby is dying of Slimelung", Bad, not expiring, tooltip "... dies of Slimelung in 2.0 cycles.", the same note 300 s later; at 600 s left one DuplicantThreatening "Higby will die of Slimelung within a cycle" in its place, the same 60 s later; clicking it selects Higby; doctored or cured (also from the last cycle): no note; saved with one Duplicant in the last cycle and one at stage 4, loaded: one alarm and one dying note, count runs on; 0 errors | each warning once, cleared on treatment |
| Status line and tooltip | "Slimelung: Choking, 2.0 cycles"; "Stage 4 of 4: Choking", the stage's changes, "Fatal if untreated in", "Sick Bay assignment required", "After recovery: Scarred Lungs, 20.0 cycles"; back to the game's own line at stage 1 | same |
| Diagnostic | Food Poisoning stage 1-2 Concern; Slimelung stage 3 Bad, red; lines "Slimelung: 1, Drowning in Slime" / "Zombie Spores: 1, Fungal Fog" / "Food Poisoning: 1, Dysentery"; stage 4 Duplicant threatening, "Choking, 2.0 cycles", the dying Duplicant first in the click order | same |
| Shamble | stage 2: the zombie walk at priority 11; off while doctored; back after; none at stage 1 or cured | same |
| Zombie walk (checked in game 2026-11-30) | pre 20 / loop 16 / pst 16 frames, stage-4 file one element more; both hands on glove frame 1 in every loop frame; added frames reached by no game anim; stage 4 skin tint 0.78/0.85/0.62; every worn hand (default, neutronium and gold gloves, Kai's body, Atmo, Lead, Jet suits, bionic) has its own frame 1 in its override; a real walk plays pre, loop, then our pst after the stop, then the game's next anim; jet suit flight the game's; option off: game walk and skin on all, on: back; 4-7 of 13 texture slots per Duplicant; mouth_008 / mouth_006 keep their own Zombie mouth; no slot left (11 + 2 of 13): own Zombie eyes and mouth, no spots | as designed |
| Spore Trance: status lines and errand | one line names it, the illness's "Zombie Spores: Spore Trance"; no "Narcoleptic Nap" (effect) or "Narcoleptic napping" (errand status) line; errand "Spore Trance" (type `GravitasToolkitSporeTrance`); the hidden sleep effect on, not the game's `NarcolepticSleep` | one line, errand "Spore Trance" |
| Spore Trance | asleep on the spot; 41.9 s and 58.6 s long; next one 158.6 s and 278.1 s later; a doctor ends it at once; 1 trance in a 280 s run (2.1 a cycle) | 30-60 s, 150-300 s, 2-4 a cycle |
| Guard rails | no trance in carbon dioxide, oxygen at 420 K or 130 K, water at the feet, carrying a Duplicant; a due trance waits | none |
| Spore puff | 250 spores where the Duplicant stands; 4 puffs in 130 s at stage 4 | 250, every 30 s |
| Spores in a sealed chamber of one gas only (every cell replaced), 300 K, 280 s watched | chlorine 1.8 kg a cell, 1,000 spores: half gone after 10.2 s, below 10 after 175 s; oxygen 1.8 kg, 1,000: 984 left at 280 s (never half); oxygen 10 kg, 1,000: half after 188 s, 253 left at 280 s; oxygen 1.8 kg, 250: half after 47 s, below 10 after 90 s | chlorine keeps puffs in check (the game's 10 s half-life); a puff in normal air fades |
| Coughs, Slimelung stage 2, 240 s | 10 extra, 7 of the game's own | keep pace |
| Vomits | stage 3: at 61 s and 182 s (every 120 s); stage 2: at 101 s (every 200 s) | design |
| Option off in the session (stage 3) | effect, notification and status hook gone, death count frozen, the game's recovery runs; back on: effect and notification back | same |
| Save at stage 3 (301 s untreated), Food Poisoning stage 2, Scarred Lungs; load on | peak 3 and 301 s kept, stage 3 effect, notification and stage 2 effect applied again, count runs on, Scarred Lungs kept (9,000 s) | same |
| Same save, option off at load | nothing applied, count frozen at 301, the game's recovery runs, Scarred Lungs runs out | same |
| Same save without the mod | no component, after-effects dropped, illnesses kept as the game's with its own status line, no warning in the log | loads clean |

Base game without Spaced Out (`-BaseGame`, a Sandstone colony generated in the launch; the test saves are Spaced Out
saves): `ladder` passes, `zombie` passes up to the carrying check (the colony has two standard Duplicants, the step
needs three), the wounded-walk shamble at stage 2 (priority 11), Spore Trance with its single status line, no
"Missing anims" warning and no error or exception in the log.

Screenshots (local, `_testshots/germs/stages/`): notifications, status line and diagnostic at 100 % and 135 % and
1280x800, a Duplicant in a trance (135 %), a shambling one; `_testshots/germs/polish/`: the errand "Spore Trance",
the short rows at 100 %, 135 % and 1280x800, a shambling Duplicant in the base game; `_testshots/germs/dying/`: the
stage-4 note with its tooltip beside the last-cycle alarm, the Duplicant selected by a click, both after a load.

## Only the original player can confirm

- The tooltips' look (status line and diagnostic): in the background a tooltip is drawn wherever the virtual mouse is.
- The zombie walk on a Duplicant walking through a real base (its pace, the arms rising and lowering, the face, stage 4's
  tint and spots at normal zoom), and the trance pose.
- A Virulent colony played for some cycles: whether the stages feel fair, especially Zombie Spores.
