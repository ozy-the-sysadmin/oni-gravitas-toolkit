# Handover: FPS counter and performance monitor, from GravitasToolkit to McCore

From the GravitasToolkit session, 2026-11-19. The owner is considering moving these two features into McCore. This note
says what exists, what was measured, what went wrong, and what McCore can do better than GravitasToolkit could. Everything
referenced is the owner's own code; take what is useful and make it yours. Once McCore has its own, tell the
GravitasToolkit session so the two features are removed there and do not exist twice.

**Update, same day:** the owner decided McCore owns both features. They have been REMOVED from GravitasToolkit (60
features now). The last GravitasToolkit version of the code is kept at
`removed-perf\` in that session's scratch folder
(a temp folder: copy it if you want it), and the retired tests at
`tools\tests\_retired\`. The `src\GravitasToolkit\Features\...` paths below no longer exist.

## Where the code is (read-only for you; do not edit GravitasToolkit from the McCore session)

- `src\GravitasToolkit\Features\FpsCounter.cs` — small HUD counter (FPS + frame time),
  optional click handler that opens the monitor.
- `src\GravitasToolkit\Features\PerfMonitor.cs` — feature shell: modes (closed / live /
  recording), entry points (pause-menu button, counter click), shutdown before scene changes.
- `...\Features\PerfMonitor\`
  - `PerfProbe.cs` — the timing stack: Enter/Exit with `Stopwatch.GetTimestamp()`, exclusive time (nested timed
    calls are subtracted), per-slot preallocated arrays, off-main-thread calls passed through untimed.
  - `PerfHooks.cs` — the Harmony targets (35 coarse methods) and the rule for skipping a target.
  - `PerfBuckets.cs` — wraps the scheduler's update buckets in place to get per-component-type cost, classifies
    each bucket by the majority owner of its entries, incremental rescan with a 0.15 ms per-frame budget.
  - `PerfEngine.cs` — Unity `ProfilerRecorder` readers for engine-side markers.
  - `PerfSession.cs` — frame boundary (a player-loop callback right after `Initialization.ProfilerStartFrame`),
    totals, calibration of the per-call cost, self-limit.
  - `PerfReport.cs`, `PerfPanel.cs`, `PerfCategories.cs` — categories, the panel, the plain-text report.
- Tests (harness is GravitasToolkit's own, in `tools\`): `tests\B11bPerf.cs` (closed /
  live / recording comparison), `tests\B12Test.cs`, `B12Diag.cs` (records SaveLoadRoot destroy requests with
  stacks), `B12Owners.cs` (who patches what).
- Notes: `oni-modding-docs\main-thread-time.md` §6 "measuring inside the game";
  `save-load-and-serialization.md` "Leaving a colony"; `PITFALLS-seen-in-game.md` #230–#234.

Dependencies on GravitasToolkit you would replace: its `Feature` base class (fail-soft patch helpers), `Ticker`
(per-frame event), `Log`, PLib options and PLib UI for the panel.

## What it shows

One row per player-facing category (simulation, Duplicant decisions, pathfinding, critters, plants, pipes and
rails, power, buildings, items, animation, rendering, interface, garbage collection, waiting for the display,
other scripts, other engine work, not attributed, monitor), ms per frame and % of frame, rows summing exactly to
the frame. Per category: top entries with ms per frame, longest single run and how often they run; colony counts;
worst frame. Header: game speed actually achieved, slowest frame and its cause, what limits the frame. A
"Record N s" mode hides the panel, measures, then shows a report; "Copy report" gives plain text.

## Measured in game (U60-763612, big colony, speed 3, McCore loaded)

- One timed call costs 51–52 ns on the game's Mono (prefix + finalizer pair, two timestamps).
- About 205–270 timed calls per frame, ~1,150 bucket wrappers installed.
- Closed 19.15 ms, recording 19.30 ms (+0.8%), live 20.00 ms (+4.4%, one outlier window); spread between repeats
  of "closed" alone ±1.9%. Second measurement after the changes below: all three within ±1 ms drift.
- The monitor's own claim: 0.11–0.18% of the frame. Its outside-measured frame time agreed within 0.2%.
- Installing the timers hitches one frame by ~0.10 s (first time 0.22 s with calibration); removing ~0.07 s.
- vSync must be off for a fair comparison (frame times otherwise snap to 33/50 ms steps).

## Things that were wrong and how they were fixed (so you do not repeat them)

1. **Engine rows all dropped.** On this build (a Unity development player) every engine marker reports except
   "PlayerLoop", which reads 0. The monitor required that marker. Fix: use the time between two frame boundaries
   as the frame total. On a release player the engine markers will not report at all: the code falls back to
   "Not attributed" and says so.
2. **Rescan spikes.** A once-a-second full rescan of buckets cost 3–18 ms in one frame. Now incremental.
3. **Counts.** "Buildings" counted tiles, wires and pipes (64,345 vs 10,136 real buildings).
4. **Unstable categories.** Chore state machines were classified by their target object and jumped between
   categories from run to run; they now go to Duplicants as "(errands)".
5. **Not a monitor bug, but found here:** quitting or loading a save while the game runs UNPAUSED can stall the
   game for good on a big colony (vanilla race: a Destroy requested in `Game.Update` executes after
   `App.LoadScene` set `isLoadingScene`, `OnCleanUp` is skipped, a stale `SaveLoadRoot` makes `Game.StopBE` throw
   every frame). Players quit from the paused menu so they rarely see it; test harnesses hit it. Details in the
   notes. If McCore wants to guard against it, a first-in-line `App.OnPreLoadScene` handler that drops destroyed
   SaveLoadRoots from the save manager prevents the stall.

## The conflict with McCore, and why the monitor belongs with you

When the monitor installed its timing patches, McCore's `PatchTargets.PatchedByOthers` saw a foreign owner
(`GravitasToolkit.PerfMonitor.Timing`) on methods it guards and stood down ConduitDiseasePar, SolidFlowPar and
AnimEventFast for the rest of the session. Opening the monitor therefore changed what it measured.

GravitasToolkit's workaround: skip any target that another owner prefixes or transpiles, and, while McCore's Harmony id has
patches, also skip McCore's guarded list (needed because `AnimEventManager.Update` is guarded without being
patched). Result with McCore loaded: no stand-down, rows still sum to the frame, but **17 entries are untimed**
(Game.Update, SimEveryTick, germs in pipes, gas/liquid pipe flow, conveyor rail flow, plants absorbing, finding
items to fetch, rail items per frame, tracking moving objects, the three scheduler slots, Duplicant decisions,
critter decisions, Game.LateUpdate, timed game events, AnimEventManager). Their time is counted under their
callers, so the fine breakdown is lost exactly where McCore is active.

Inside McCore none of that is a problem:
- You know which systems you replace, so you can time your own replacement code paths directly (and split
  main-thread time from worker time, which GravitasToolkit cannot see: it passes off-thread calls through untimed).
- Your own owner id does not trip your own guard, and you can time at the seams you already own instead of
  adding Harmony patches at all for those systems.
- You can show "vanilla path vs McCore path" per system, which is the number your users most want.
- Note McCore raises the Mono inline limit: small methods such as `Sim.HandleMessage` (44 IL bytes) may be inlined,
  so a patch on them never runs ("installed but never called" was observed). Time the caller instead.

Short of moving the feature, the minimal alternative is an allow-list in McCore's guard for the owner id
`GravitasToolkit.PerfMonitor.Timing` (timing-only prefix + finalizer pairs that never skip the original or change
results). Then GravitasToolkit's monitor could time all 35 targets again.

## Design rules that held up (keep them)

- Closed means zero: nothing installed, no per-frame work. Install on open, remove on close, and remove
  synchronously before any scene change (an `App.LoadScene` prefix; if a timed method is on the stack, turn the
  hooks into pass-throughs and unpatch on the next tick).
- Patch/unpatch from a normal Update tick, never inside a click handler or the player-loop callback.
- Prefix + finalizer pairs so exceptions pass through unchanged and another mod's skipping prefix does not
  unbalance the stack. Unpatch by own id only.
- Coarse, non-generic targets called a handful of times per frame; per-type detail via bucket wrappers in the
  slot lists, not a patch on the generic `Update`.
- Always show "Not attributed" and the monitor's own row so the bars sum to the real frame.
- Self-limit: if own cost passes 1.5% of the frame, drop per-type detail and say so.
- A recording mode with the panel hidden; the live panel rebuilds text twice a second only.

## Not done

- No per-mod row for time spent inside other mods' Harmony patches (sketch: enumerate
  `Harmony.GetAllPatchedMethods()`, wrap other owners' prefix/postfix/finalizer methods called ≤ ~50 times per
  frame; transpilers cannot be timed this way).
- No hotkey (would be per-frame polling while closed). Only tested at 2560x1440. Not tested on a release player.
