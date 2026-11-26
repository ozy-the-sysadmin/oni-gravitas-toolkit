# Performance monitor

Option `PerfMonitor` (default **off**, live toggle, category Interface). Code: `src/GravitasToolkit/Features/PerfMonitor/`.
Test: `tools/tests/PerfMonitorTest.cs`; texts: `tools/tests/TranslationTest.cs` step `perf[:measure]`.

This feature belongs to this mod and is maintained here like any other (owner's decision, 2026-11-25). It was first
built in a separate project and ported in; nothing of it lives elsewhere any more.

Last updated 2026-11-26. Tags: [orig] seen on the original player, [moono] seen under Moono only, [read] from code.

## What the player sees

- A small badge with a light and the frame rate, draggable anywhere; its place is kept as a fraction of the screen.
  Green: running well, paused, or still measuring (20 s after a load). Yellow: 6 or more small stutters in 10 s. Red: the
  game reaches less than 95 % of the chosen speed over 5 s. Dimmed and inert under the game's dialogs.
- Click: the Performance window (Escape closes it; it takes the wheel, drags and clicks over itself; it sits between the
  game's top bar and bottom toolbar and shrinks, down to 0.72, where it cannot fit).
- Option `PerfMonitorResetPosition`: tick and apply to put the badge back at its default place.

### Colony tab

- Verdict and "Right now" (frame rate, keeps up with the speed, small stutters, held back by). "Held back by: Your
  screen" needs vertical sync on and a frame rate of at least 90 % of what the screen allows.
- **MEASURE (20 s)**: a measuring pass the player starts. It times the game's update lists and about 20 further methods
  for 20 s of unpaused play, then removes every timer. Nothing of it exists before the button is pressed or after the
  pass ends.
- **What costs the most in this colony**: 20 rows (Duplicants, Critters and robots, Plants, Loose items, Storage and
  deliveries, Pipes and vents, Conveyor rails, Power grid, Automation, Rockets and space, Rooms and decor, Doors,
  Buildings (other), Path finding, Gases liquids and heat, Animations and input, Preparing the world picture, Other game
  work, Drawing and the rest, This window's measuring). Each: how many, ms a frame, share, average each, "if all gone".
  The rows add up to the measured frame. A row opens to its 8 largest parts, with plain names from one table
  (`PerfPartNames`); a part that belongs to another mod's assembly is shown under that mod's name.
- **What this colony's measurements show**: findings, each shown only when this colony's data passes its threshold and
  each quoting its numbers. 11 rules in one table, `PerfFindings.Rules`: slow, autosave, group, wait, stutters, memory,
  switching, mod, drawing, screen, loading. No always-on tips. A finding ends with where to look next when there is
  something true to say.
- A two-line entry about the Moono engine, only when the game is not running on it, with the figures measured on one
  test colony and one PC.
- Main menu: verdict and "Right now" only.

### Frame tab

- Where each frame goes, last 10 s: Game update (with a breakdown by update rate), Waiting for the simulation, Late game
  update, Animations and input, Preparing the world picture, Drawing and the rest (the remainder: a mod cannot split
  drawing, interface and waiting for the screen), This window's own timers. Rows add up to the frame.
- Frame-time spread, memory (managed memory, clean-ups, longest clean-up pause where the runtime reports one),
  processor (logical cores, the game's share of all cores).
- Vertical-sync switch, remembered in the options file (`PerfMonitorVsync`: -1 = never touched). Hidden, with the reason,
  when Moono's launch option or settings decide vertical sync.
- RECORD 60 S, COPY REPORT, and a comparison with the last recording of the same colony and the same vertical-sync
  state (otherwise the footer says why nothing is compared). Recordings go to
  `mods/config/GravitasToolkit/PerfRecordings`; reports name no person, colony or folder (a colony is identified by a
  hash).

### Hitches tab

- Headline boxes (loading left out), a graph (2 min, 10 min, since loading), the latest freezes, a by-cause table, time
  lost, loading times.
- Causes, first match wins: Loading, First frames after loading, Saving / Autosave, Switching asteroid, Memory clean-up,
  Waiting for simulation (only while the timers run), Settling after load, Unknown.

## Rules the code keeps

- **One stutter definition**: a frame of unpaused play, not loading, of at least 20 ms and at least twice the median,
  after a normal frame; under vertical sync, at least 1.75 screen refreshes (`PerfTrack`).
- **One source per number**: the badge and every tab read the same reading in the same frame.
- "Measuring…" instead of a figure extrapolated from a short window; nothing carries over between colonies.
- Display only. It reads game state; its Harmony patches only read the clock, never replace, skip or reorder game work,
  pass calls from other threads through untimed, and fail soft.

## How it works (from the code)

- One per-frame callback on `Ticker.Update`, subscribed only while the option is on.
- A prefix/postfix on `SaveLoader.Save(string, bool, bool)` (Harmony id `GravitasToolkit.PerfMonitor`), applied the first
  time the option is turned on.
- Frame timers (`PerfFrame`): on `Game.Update`, `Game.LateUpdate`, `Global.Update`, `Global.LateUpdate`,
  `World.LateUpdate`, `PropertyTextures.LateUpdate`, `Sim.HandleMessage` and
  `StateMachineUpdater.BucketGroup.AdvanceOneSubTick`. They go in only while the Frame or Hitches tab shows in a colony
  or a recording runs, stop timing at once when not needed and come out 20 s later.
- Measuring pass (`PerfScan`, `PerfBuckets`): wrappers on the scheduler's update lists, same order, removed at the end
  of the pass.
- A method another mod already patches is not timed; this is re-checked each time timers go in.
- The original player reports a long frame one frame late; save, clean-up and simulation wait are therefore matched
  against this frame and the one before.
- Its own cost is measured (`CostTicks`, `TotalCostTicks`) and shown.

## Text

- Every player-facing text is a `LocString` in `PerfText` (`STRINGS.GRAVITASTOOLKIT.PERF_MONITOR.*`) or, for the plain
  names of the game's update types, `PerfPartNames` (`PERF_MONITOR.PARTS.*`; each field is named after the type it names
  and is found by that name when a measuring pass sorts the buckets). Lists by index (frame rows, causes, groups, units)
  are methods over the fields, so nothing copies a text at load.
- Texts are read when shown; the window formats its readings twice a second as before, and the per-frame paths have no
  new string work (a `LocString` read as a string is a field read).
- Stay English, unkeyed: the report of COPY REPORT and RECORD 60 S (written to files and the clipboard, for comparing
  and for developers; its row, cause and group names come from `Translations.EnglishOf`), the `data.*` lines the
  comparison reads back, log lines, `PerfFindings.Rules` triggers (for the report and tests), Harmony ids and method
  names (the "Not timed here" note lists them as the game names them), and the symbols `–` and `+`.
- Layout for longer text: tab and button labels shrink to 70 % before they are cut (the shared button took its
  auto-size range from TMP's default 36 because the overlay is built inactive, which also cut HITCHES and MEASURE
  AGAIN in English); fixed labels in narrow columns shrink to 75 %; title-font lines get 5 units of room above and below,
  as accented letters come from a taller fallback font.

## Moono

Detail on the engine: [moono.md](moono.md).

- Detection (`PerfEnvironment`): an `OniMoono*` assembly is loaded, or the `Mono.Runtime` type is missing.
- Moono's vertical-sync override is read from the released player's `SwapIntervalOverride` fields.
- A timing patch on a method one of Moono's tweaks guards makes that tweak switch itself off. `PerfFrame` reads Moono's
  guard lists (its overlap list and each tweak's own list) and never times a guarded method; three methods are refused
  under Moono whatever the lists say. Gas, liquid and rail flow and automation are then measured as the gap between
  neighbouring timed calls, and the window says so. After any change to the timed methods, check a Moono log for
  "steps aside" and tweaks reported "off".

## Measured

| What | Original player | Moono |
|---|---|---|
| Feature on, window closed | about 7 µs a frame; frame rate on vs off within noise (47.7 vs 46.8 fps, 3 × 30 s each) | about 3 µs |
| Colony tab open | about 9 µs | about 4 µs |
| Frame tab open (timers in) | 14 to 20 µs | about 7 µs |
| During a measuring pass | not measured (estimate 20 to 40 µs) | 5 to 10 µs per frame; frame rate unchanged |

"If all gone" was checked by experiment on a late-game colony under Moono: all critters removed, predicted +12 fps,
measured +10 to +15. Half the critters and half the Duplicants were off by more than 30 %, so no "half" figures are
shown and Duplicants have no figure. **The figures of the other groups are not checked**: their effect is below the
noise between measurements.

## Status and open points

- Badge, Frame and Hitches tabs: run on the original player 2026-11-23 with real mouse input, and under Moono.
- Colony tab's measuring pass, cost list and findings (2026-11-23): **Moono only**. On the original player: not run.
  Test plan rows are in the session's report, not in this repository.
- Not run on the original player: the badge keeping its place after a restart.
- Text: in the string table since 2026-11-26 (see "Text" below). Checked under Moono with the pseudo-locale at 100 %,
  135 % and 1280x800; a real translation is not seen on the original player yet.
- The Frame and Hitches tabs show empty space at full window height (one height for all tabs so nothing jumps).
- A first version was removed on 2026-11-19 (moved to another project); this one was ported back later. `tools/README.md`
  still says "removed" in its Batch 15 paragraph and lists the old tests under `tools/tests/_retired/`; the code is the
  reference.

## Tests

`PerfMonitorTest.cs` (steps in its header) drives the feature with real input. Under Moono it runs in the background
through Moono's input feed. On the original player it needs a foreground block the owner grants: it sends real OS input
from inside the game and stops if the game window is not in front. The experiments behind "if all gone" remove things
in a copy of a test colony and measure again.
