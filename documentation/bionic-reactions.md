# Bionic stress and joy reactions

Option `BionicStressReactions` (default on, live toggle, Bionic Booster Pack only, chip "Changes balance").
Code: `src/GravitasToolkit/Features/BionicStressReactions.cs`. Test: `tools/tests/BionicStressTest.cs`.

## Purpose

In the base game every Bionic personality has the Stunner stress reaction and Rainmaker or Flash Mobber as Overjoyed
response. This gives new Bionics a little more variety while keeping them unlike standard Duplicants.

owner: "only add 2 overjoyed and 2 stress"

## What the player sees

- A newly rolled Bionic (colony start, Printing Pod, customiser reroll) gets one stress reaction and one Overjoyed
  response at random, each equally likely:

| Kind | Pool (trait ids) |
|---|---|
| Stress | Stunner (`StressShocker`), Destructive (`Aggressive`), Vomiter (`StressVomiter`) |
| Overjoyed | Rainmaker (`DataRainer`), Flash Mobber (`RoboDancer`), Super Productive (`SuperProductive`), Sparkle Streaker (`SparkleStreaker`) |

- What a Bionic vomits or cries is gunk from its own gunk tank (80 kg, filled by burnt oil), with the tank's germs.
  Same amounts as the game (0.9 kg spread over a vomit, 0.04 kg/s of tears). Tank empty: the animation plays, nothing
  comes out.
- Every Bionic vomit follows this rule while the option is on: stress, radiation sickness, Astronaut training. Only the
  source of the gunk changes; the chore and the 20 rads removed by radiation vomit are the game's.

## Model and patches

| Patch | Effect |
|---|---|
| Postfix `MinionStartingStats.GenerateTraits` | Bionic: `stressTrait` and `joyTrait` picked from the pools above. |
| Prefix `VomitChore.StatesInstance.SpawnVomitLiquid` | Option on, Bionic with a gunk tank: gunk taken from the tank instead of made from nothing. |
| Prefix `UglyCryChore.StatesInstance.ProduceTears` | Bionic: tears are tank gunk (whatever the toggle, see below). |

API for the Duplicant customiser: `StressReactionsFor(model)`, `JoyResponsesFor(model)` (null when the option is off or
the model is not Bionic), `TrySetStressReaction`, `TrySetJoyResponse`.

## Decisions and why

- Super Productive and Sparkle Streaker: animation and effects only, no symbol override or chore of their own; they suit
  a machine. Balloon Artist (replaces the body symbol, organic chore), Yodeler (singing) and Sticker Bomber (Bionic
  personalities have no sticker type) are left to standard Duplicants.
- Gunk from the tank, not water: a Bionic standing in water takes water damage, and gunk from nothing would be a gunk
  source. Moving gunk from tank to floor conserves mass: no gunk farm, no punishment.
- An earlier version also rolled Banshee and Ugly Crier. They are no longer rolled; Bionics that have them keep them and
  they still work (Banshee draws on the oxygen tank; Ugly Crier's tears are tank gunk).
- Equal odds kept; blue tear drops (the game's art) accepted.

## Option off, mod removed

- Off: new Bionics get the base game's reactions again. Those already printed keep theirs (traits are saved). Bionic
  vomit is the game's again (gunk from nothing). Tears stay tank gunk: only this option makes Bionic Ugly Criers, and
  water tears would damage them.
- Mod removed: traits stay; the game then makes water tears and gunk vomit from nothing.

## Known gaps

- Binge Eater is not offered (calories).
- The stress-vomit chore cannot be told from radiation vomit by chore type (`VomitChore` ignores its `chore_type`
  argument), hence "every Bionic vomit".

## Tests

`BionicStressTest.cs` (steps in its header; e.g. `info;roll:20`). Under Moono, 2026-11-23, five launches: 60 rolls
(3 stress / 4 joy distinct, standard Duplicants unchanged), each reaction forced on a Bionic, gunk mass = tank loss
(cry 0.717 kg, vomit 0.605 kg, radiation vomit 0.581 kg with rads 50 -> 30), empty tank 0 kg, option off. All passed.
Re-run at the rename: 14/14. Screenshots looked at under Moono only; not seen on the original player.
