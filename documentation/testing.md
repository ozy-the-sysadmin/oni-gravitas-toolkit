# Testing in the game

The toolbox's harness runs the mod inside the real game without a human: launch, load a test save, drive the game
over a loopback HTTP server, run C# tests inside the game, take screenshots. It is part of this mod's toolbox version, `<toolbox>`
(see [CLAUDE.md](CLAUDE.md)): the probe mod, the driver `<toolbox>\harness\oniprobe.ps1` and the test kit. Full reference
(commands, HTTP API, writing tests, input simulation, known traps): `<toolbox>/harness/README.md`; the short version and the rules: the toolbox's
`oni-testing` skill. This page holds what is particular to Gravitas Toolkit.

| Part | What |
|---|---|
| `oniprobe.json` | The harness's view of this mod: id, project, test saves `ToolkitTest`, default saves, the feature registry, `tools/tests/ModKit.cs` |
| `.mcp.json` | Registers the `oniprobe` MCP server (tools `instances`, `start`, `test`, `accept`, `send`, `log`, `screenshot`, `stop`) |
| `tools/acceptance/` | Acceptance specs (Gherkin `.feature` files), this mod's steps and hooks (`steps/`), the last results (`results/`) |
| `tools/tests/` | Helpers kept between changes (namespace `OniTests`); `ModKit.cs`: `Kit.Feature(id)`, `Kit.GravitasToolkitConfig`, `TestLab.SetOpt("Prop=value", o)` |
| `.oniprobe/<instance>/` | Each instance's run home, state and screenshots (git-ignored) |

## Rules

- Batch your checks; launch as few times as you can.
- Do not keep or re-run whole test suites; pilot only the changed feature.
- Run the game only in the background under Moono, in an instance's isolated run home (`-Background`, or the MCP
  tools, which always are). Foreground runs on the original player only in a block the owner grants.
- Never touch the player's real profile, saves or other mods. Only saves from `save_files/ToolkitTest/` are loaded
  (copies, inside the run home). On a machine whose test saves sit in an older-named folder, set
  `ONIPROBE_TEST_SAVES` to that folder's name for the session.
- Several instances may run side by side (`-Instance a`, `b`, ...), one per agent or task, within the memory guard
  (each game takes 6-7 GB; a start needs 10 GB free). A start is refused while the owner's own game runs.
- End every session with `stop`; it reports leftover processes and the owner-profile difference (expect 0).
- Moono is not the original player: looks and real-mouse behaviour must be confirmed there (below).

## A session

With the MCP tools: `start` (instance `a`), `test` with `tools/tests/<Name>.cs`, `screenshot`, `stop`.
From PowerShell 5.1 at the repository root:

```powershell
<toolbox>\harness\oniprobe.ps1 start -Background -Instance a          # build + deploy into the run home, launch Moono, load the default test save
<toolbox>\harness\oniprobe.ps1 test tools\tests\<Name>.cs -Background -Instance a   # exit 0 = RESULT PASS
<toolbox>\harness\oniprobe.ps1 log -Background -Instance a            # new [GravitasToolkit] / [OniProbe] / [ERROR] / Exception lines
<toolbox>\harness\oniprobe.ps1 stop -Background -Instance a
<toolbox>\harness\oniprobe.ps1 list                                   # every harness game on the machine, free memory
```

Default save: `ToolkitTest.sav` when the test folder has it, else `B5_E1_SO.sav`, else the newest save there. Useful
switches on `start`: `-Save <file>` (e.g. `B5_E1_SO.sav`, a cycle-1 Ceres colony), `-MainMenu`, `-NoBuild`,
`-FreshSaves`, `-WithoutMod` ("loads without the mod" checks; tests that reference the mod cannot run), `-BaseGame`,
`-Width 1280 -Height 800 -NoMinimize` (a minimised Moono ignores size changes), `-Headless`, `-AllowOthers` (start
beside a game that is not one of the harness's instances, e.g. another agent's older harness).

Changing the mod needs `stop` then `start` (which rebuilds). Changing a test does not: run `test` again.

## What a test is

A test pilots the game the way a player does (builds, spawns, runs game time, clicks the interface) and asserts what a
player could observe. No micro tests, diagnostics or probes are kept in `tools/tests`: no checks of registrations, defs,
option models or internal fields, no step that only prints state. Tests are written per change as small scripts that
pilot the changed feature, run once, and are not kept as suites.

Some requirements are checked by running the game, not by a test file:

- Option off at load leaves no trace: set the option off in the run home's `config.json`
  (`.oniprobe/<instance>/home/Documents/Klei/OxygenNotIncluded/mods/config/GravitasToolkit/config.json`) and `start
  -NoBuild`, load a colony and play it.
- A save made with the feature on loads, and plays, with it off (same way) and without the mod (`start -WithoutMod
  -Save <file>`).

## Acceptance runs

Behaviour specs in Gherkin, run in the game by the toolbox's `accept` (MCP) or
`<toolbox>\harness\oniprobe.ps1 accept -Background -Instance a`: by hand, above all after a game update, never per
change. How specs, steps and tags work: `<toolbox>/harness/ACCEPTANCE.md`.

- `Health.feature` is the load sweep: every option on, saved and loaded, then that save without the mod.
- One `.feature` per feature worth one, named after the feature's Id, tagged `@option:<Id>`: its control run (the
  option off) must fail, which proves the spec observes the feature.
- This mod's steps and its hooks for options (`GravitasAcceptance`): `tools/acceptance/steps/`.
- Commit `results/` after a run: it records the game build and mod version each feature last passed on.
- On a machine whose test saves sit in an older-named folder, set `ONIPROBE_TEST_SAVES` for the run.

## Writing a test

As in `<toolbox>/harness/README.md` ("Writing a test"), with this mod's helpers from `ModKit.cs`:

```csharp
Report r = new Report("MyFeature", output);
r.Check(Kit.Feature("MyFeature").Active, "feature active");
SetOpt("MyFeatureOption=false", output);   // using static OniTests.TestLab; nothing is written to disk
r.Summary();
```

Lab set-up from the command line: `tools/tests/Lab1.cs`; option toggles at run time: `tools/tests/ToggleHelper.cs`.

## Kept files

| File | What |
|---|---|
| `ModKit.cs` | This mod's test helpers (listed under `testKit` in `oniprobe.json`) |
| `UiShots.cs` | Leaves a window open for `send screenshot` (Blueprints, options) |
| `UiKitShots.cs` | Screenshots of every window drawn with the shared UI kit (`nc` at the main menu, `dupe` at colony start, `bp` and `perf` in a colony; `scale:<f>`), for before/after comparisons of a kit change |
| `PreviewShots.cs` | The options screen's preview pictures (below) |
| `Lab1.cs`, `ToggleHelper.cs` | Helpers: lab set-up, option toggles |

## Preview pictures

The help pane of the options screen shows `src/GravitasToolkit/previews/<FeatureId>.png` (480x270). `tests/PreviewShots.cs`
builds one scene per feature in the loaded colony (its own carved stage, spawned buildings, the relevant side screen,
overlay or window), frames it and writes a 480x270 picture to `.oniprobe/<instance>/probe/previews/`. To regenerate after a
UI change:

```powershell
<toolbox>\harness\oniprobe.ps1 start -Background -Instance a -Save B5_E1_SO.sav     # Spaced Out, all DLCs
<toolbox>\harness\oniprobe.ps1 test tools\tests\PreviewShots.cs OniTests.PreviewShots.Run "SensorLimits,GeyserCalculator" -Background -Instance a -TimeoutSec 320
<toolbox>\harness\oniprobe.ps1 stop -Background -Instance a
python tools\previews.py .oniprobe\a\probe\previews src\GravitasToolkit\previews SensorLimits GeyserCalculator
```

- The argument lists scene ids (`list` prints them); about 15 scenes fit in one call. Look at every picture before
  copying it.
- `ZoomOut` must be the first scene of a session (later scenes carve stages that would show); it was taken in a freshly
  generated colony. `ClusterSetup` runs at the main menu (`start -MainMenu`).
- `NoManualDelivery` needs the option on at launch (set it in the run home's `config.json`); the other scenes turn it
  off for their own picture.
- `tools/previews.py` (Pillow) turns each picture into a 256-colour PNG without metadata, about a third of the size.
- No picture (pure behaviour, nothing to show in a still): AutoEject, AutosaveDragFix, BottleTransport,
  EfficientSupply, FallingSand, InstantSandbox, InstantSwitchToggle, NoDrop, NoLongCommutes, PollenMood, QueueForSinks,
  RefuelWhenDisabled, SafeRowDeconstruct, StuckRecovery, UnburyItems, WrangleAndCarry; LoadingScreen (a native window
  the in-game capture cannot see); HairstyleContent (needs a content mod).

## Lessons learnt

- **Focus stealing.** `--no-focus` alone did not hold while loading. Cause: a windowed resolution larger than the work
  area made Moono maximise (and activate) the window. Fixed by writing `FullScreen: 1` for sizes that do not fit and
  starting through WMI; since then 0 foreground samples per launch.
- **Saving too early.** A new colony saves itself a few seconds after Embark. Loading in that window killed the process
  natively. Wait ~10 s (or for the "Saved to" log line). Never quit or load from a test while the game runs unpaused:
  pause first.
- **Same-frame saves.** An object spawned and saved in the same frame is missing from the save. Wait a few frames.
- **Screenshots through a file.** Moono has no `CaptureScreenshotAsTexture`; OniProbe uses
  `ScreenCapture.CaptureScreenshot(path)` and reads the PNG back. Works minimised and behind other windows. Look at every
  screenshot you take with the Read tool; do not report a look you did not see.
- **UI scale.** Check windows at UI scale 100 % and 135 % and at 1280x800 (`-Width 1280 -Height 800 -NoMinimize`).
- **Test DLLs under CoreCLR** need `GenerateAssemblyInfo=true` (Publicizer's access attributes), already set.
- **Young colonies** need set-up first: open air away from hot biomes, power, research, discovered materials (`Lab1.cs`).
- **Stale ids.** Object ids saved in state files by an earlier launch point at other objects in the next one: delete
  those files before a new launch.
- **Long replies**: pipe `oniprobe.ps1 test` output to a file (`*> file`); PowerShell cuts long output.
- **Moono's logo box.** At the main menu Moono draws a "Legally Required!" logo box over the bottom right, above every
  window (it is not part of the game's interface; `ui/find` cannot see it). Crop it out of main-menu pictures.
- **Plastic buildings.** A building spawned with its def's first default material gets Visco-Gel for "plastic" (solid
  only below -30 C) and melts at once; tests pass Polypropylene instead.
- **Rocket interiors.** A habitat's interior world is larger than its room: place things relative to the interior
  door, not anywhere in the world's bounds.

## Only the original player can confirm

- The look of windows and fonts (Moono has its own uGUI/TextMeshPro and renderer).
- Tooltips and hover states, real mouse and keyboard (hold-to-repeat, TMP's own Esc in a text field).
- The native loading-screen overlay (`oscapture.ps1`, foreground only).
- Timing and frame rate as the player feels them.

Collect these into one short foreground block at the end of a piece of work and say how many minutes it needs.
Foreground commands (`oniprobe.ps1` without `-Background`, `os ...`) act on the owner's profile and desktop: use them only
in that block.
