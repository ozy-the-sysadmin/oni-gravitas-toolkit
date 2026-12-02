# Performance monitor

Option `PerfMonitor` "Frame rate meter" (default **on** since 2026-11-26, live toggle, category Interface). Code:
`src/GravitasToolkit/Features/PerfMonitor/`.
Test: `tools/tests/PerfMonitorTest.cs`; texts: `tools/tests/TranslationTest.cs` step `perf[:measure]`.

This feature belongs to this mod and is maintained here like any other (owner's decision, 2026-11-25). It was first
built in a separate project and ported in; nothing of it lives elsewhere any more.

Last updated 2026-11-26. Tags: [orig] seen on the original player, [moono] seen under Moono only, [read] from code.

## What the player sees

- **Meter** (`PerfMeter`), in a colony only: one more entry at the end of the game's colony meters (Duplicants, stress,
  sickness, calories, bionic batteries), e.g. "60 FPS" with a clock icon. It is a copy of the game's calories entry made
  at run time (icon slot, number, tooltip), so font, size, colour, baseline, spacing and interface scale are the game's;
  the sparkline is left out. Icon: the game's `icon_clock` sprite tinted like the meter icons (fallback
  `OverviewUI_reports_icon`, else no icon). No colour rule: the game colours the calories sparkline, not its number.
  The number changes with each reading (twice a second) and only when it differs; "– FPS" before the first reading.
- The meter is the first of the mod's entries in a group at the end of the row (`Features/ColonyMeters`: `MeterEntry`,
  `MeterGroup`); the real-time clock (`RealTimeClock`) follows it. Where the game's management buttons leave no room at
  the end of the row (1920x1080 at 135 %, where they already cover the calories; 1280x800 at 135 % with the bionic
  batteries entry), the group moves to the end of the row below (speed controls, red alert) and back when there is
  room; checked twice a second.
- Hover: the game's tooltip, as the calories entry's: "Frame rate: 60 FPS", "Average frame: 16.7 ms", "Slowest 1 frame
  in 100: n FPS" (last 2 min, once 20 s of play are counted), "Click for the Performance window".
- Click: opens or closes the Performance window, just below the top bar under the meter (Escape closes it; it takes the
  wheel, drags and clicks over itself; the title bar drags it and the place is remembered; it shrinks, down to 0.72,
  where the band between the top bar and the bottom toolbar is too small). No hotkey. The window's canvas is made at
  the first click; a player who never clicks gets only the meter.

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
- Height: the band between the top bar and the bottom toolbar once a measuring pass has run or runs (room for the
  list); before that, and on the Frame and Hitches tabs, the window's own height (530 units), so no tab shows empty
  space. The window's top stays where it is.

### Frame tab

- Where each frame goes, last 10 s: Game update (with a breakdown by update rate), Waiting for the simulation, Late game
  update, Animations and input, Preparing the world picture, Drawing and the rest (the remainder: a mod cannot split
  drawing, interface and waiting for the screen), This window's own timers. Rows add up to the frame.
- Frame-time spread, memory (managed memory, clean-ups, longest clean-up pause where the runtime reports one),
  processor (logical cores, the game's share of all cores).
- Vertical sync, read only: the game's `QualitySettings.vSyncCount` (or Moono's override, shown as "set by Moono"). The
  monitor offers no switch: it never changes the game's value and stores none. While the `VsyncSetting` feature is on
  (and Moono does not decide), the row ends with a muted "Set in Options > Graphics" (the game's own names for the two
  menus). It is in the row, not a tooltip: the game's tooltips are drawn on a canvas below this window's.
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
- **One source per number**: the meter and every tab read the same reading in the same frame.
- "Measuring…" instead of a figure extrapolated from a short window; nothing carries over between colonies.
- Display only. It reads game state; its Harmony patches only read the clock, never replace, skip or reorder game work,
  pass calls from other threads through untimed, and fail soft. It sets no game setting (vertical sync is only read).
- Colours: `PerfPalette` (the shared ones from `UiPalette`); buttons use the UI kit's own disabled look.

## How it works (from the code)

- One per-frame callback on `Ticker.Update`, subscribed only while the option is on. It feeds the readings
  (`PerfTrack`, `PerfHitches`), adds the meter to each colony's `MeterScreen` row once the colony runs, and hands the
  meter each new reading. No patch for the meter.
- A prefix/postfix on `SaveLoader.Save(string, bool, bool)` through `Feature.PatchPart` (the mod's own Harmony
  instance), applied the first time the option is turned on; if it fails, saves count as Unknown and the rest runs.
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
- Layout for longer text: tab and button labels shrink to 70 % before they are cut (`UiButton` takes the range from
  its font size, not from the label, which still has TMP's default 36 under an inactive canvas); fixed labels in narrow
  columns and the Colony tab's part names shrink to 75 %; title-font lines get 5 units of room above and below, as
  accented letters come from a taller fallback font.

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
| Feature on, window closed (badge, before 2026-11-26) | about 7 µs a frame; frame rate on vs off within noise (47.7 vs 46.8 fps, 3 × 30 s each) | about 3 µs |
| Feature on, meter only, window never opened (2026-11-26) | not measured | 1.9 to 2.7 µs a frame (`cost:10`, 1920x1080, 60 fps); the meter's text is set at most twice a second, only on change |
| After the standard review (2026-11-26, `cost:10`, 2560x1440, 60 fps, one run) | not measured | meter only 1.7 µs; Colony tab open 3.7 µs; Frame tab 10.6 µs; Hitches tab 9.2 µs (feature's own time a frame, timers excluded) |
| Colony tab open | about 9 µs | about 4 µs |
| Frame tab open (timers in) | 14 to 20 µs | about 7 µs |
| During a measuring pass | not measured (estimate 20 to 40 µs) | 5 to 10 µs per frame; frame rate unchanged |

"If all gone" was checked by experiment on a late-game colony under Moono: all critters removed, predicted +12 fps,
measured +10 to +15. Half the critters and half the Duplicants were off by more than 30 %, so no "half" figures are
shown and Duplicants have no figure. **The figures of the other groups are not checked**: their effect is below the
noise between measurements.

## Status and open points

- Frame and Hitches tabs: run on the original player 2026-11-23 with real mouse input (opened from the old badge), and
  under Moono.
- Meter (2026-11-26, replaces the badge): **Moono only**, at 1920x1080 100 % and 135 %, 1280x800 100 % and 135 %, with
  the bionic batteries entry shown and during red alert. Same font, size, colour, baseline, height and icon slot as the
  calories entry (asserted by `meterrow`). On the original player: look, tooltip and real-mouse click not seen yet.
- Colony tab's measuring pass, cost list and findings (2026-11-23): **Moono only**. On the original player: not run.
  Test plan rows are in the session's report, not in this repository.
- Text: in the string table since 2026-11-26 (see "Text" below). Checked under Moono with the pseudo-locale at 100 %,
  135 % and 1280x800; a real translation is not seen on the original player yet.

## Tests

`PerfMonitorTest.cs` (steps in its header) drives the feature with real input. The meter: `meterrow` (in the game's row
or the row below, last, the calories entry's font, size, colour, baseline and icon slot, nothing covering it), `meter`
(a real click opens and closes the window), `meterchange` (the number changes, at most twice a second), `off`/`on`
(live: nothing left in the row, no window, no timers). Launch with `-LockInput` so hover and clicks reach the game's
interface. Under Moono it runs in the background
through Moono's input feed. On the original player it needs a foreground block the owner grants: it sends real OS input
from inside the game and stops if the game window is not in front. The experiments behind "if all gone" remove things
in a copy of a test colony and measure again.
