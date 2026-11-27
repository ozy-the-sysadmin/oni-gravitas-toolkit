# Testing in the game

The harness runs the mod inside the real game without a human: launch, load a test save, drive the game over a
loopback HTTP server, run C# tests inside the game, take screenshots. Full reference: [`tools/README.md`](../tools/README.md)
(commands, HTTP API, test files, known traps). This page is the short version and the rules.

| Part | What |
|---|---|
| `tools/probe.ps1` | Driver: `start`, `send`, `test`, `log`, `stop`, `restore`, `os` |
| `tools/ToolkitProbe/` | Harness mod (staticID `ToolkitProbe`), never shipped, never referenced from `src/` |
| `tools/tests/TestKit.cs` | Helpers compiled into every test (namespace `ToolkitTests`): `Report`, `Kit` |
| `tools/tests/TestLab.cs` | Lab helpers compiled into every test: carve, run, spawn, build, set an option, load a save |
| `tools/tests/TestBuild.csproj` | Builds one test file into a uniquely named DLL |
| `tools/.runhome/` | Background run home (git-ignored) |

## Rules

- Batch your checks; launch as few times as you can.
- Run the game only in the background under Moono with the isolated run home (`-Background`). Foreground runs on the
  original player only in a block the owner grants.
- Never touch the player's real profile, saves or other mods. Only saves from `save_files/ToolkitTest/` are loaded
  (copies, inside the run home).
- Before a launch: no game process may be running (`start -Background` refuses with exit 3 and lists them). If one
  runs, the owner is playing or another agent holds the game: do offline work and report.
- One agent uses the game at a time.
- End every session with `stop -Background`; it reports leftover processes and the owner-profile difference (expect 0).
- Moono is not the original player: looks and real-mouse behaviour must be confirmed there (below).

## A session

Run from PowerShell 5.1 in `tools/`:

```powershell
.\probe.ps1 start -Background                      # build + deploy into the run home, launch Moono, load the default test save
.\probe.ps1 send status -Background                # first line says background=True
.\probe.ps1 test tests\InstantSwitchToggleTest.cs -Background   # exit 0 = RESULT PASS
.\probe.ps1 log -Background                        # new [GravitasToolkit] / [ToolkitProbe] / [ERROR] / Exception lines
.\probe.ps1 stop -Background
```

Default save: `ToolkitTest.sav` when the test folder has it, else `B5_E1_SO.sav`, else the newest save there.
Useful switches on `start -Background`: `-Save <file in ToolkitTest>` (e.g. `B5_E1_SO.sav`, a cycle-1 Ceres colony),
`-MainMenu` (no save; for world generation and the Mods screen), `-NoBuild`, `-FreshSaves` (mirror the test saves again),
`-WithoutGravitasToolkit` (mod disabled for this launch: "loads without the mod" checks; tests that reference the mod
cannot run), `-BaseGame` (Spaced Out off), `-Width 1280 -Height 800 -NoMinimize` (small window; a minimised Moono
ignores size changes), `-Headless` (no window, no screenshots).

Changing the mod needs `stop` then `start` (which rebuilds). Changing a test does not: run `test` again.

## What background mode does

- Snapshots the owner's profile, then fills `tools/.runhome/home`: copies of the test saves, both Dev mods built with
  `-p:Deploy=true -p:OniUserDir=<run home's Klei folder>`, a `mods.json` enabling exactly those two, a
  `kplayerprefs.yaml` with no intro, no patch notes, volume 0.
- Starts Moono's player (`%LOCALAPPDATA%\oni-moono\player\OniMoono.exe`, or with the versioned install
  `versioned\player\<version named in versioned\state\current>\OniMoono.exe`) through WMI (no foreground right) with
  `--run-home --no-focus --game-tweak none --renderer vulkan --max-frame-rate 60 --crash-dialog off`, borderless
  2560x1440. Details and the full argument list: [moono.md](moono.md).
- Sends the window behind all others and minimises it; BelowNormal priority. Port 8771 (foreground uses 8770).
- ToolkitProbe sees `toolkitprobe-background.cfg` (written only inside the run home), turns the game's
  `sleepWhenOutOfFocus` off in memory every frame, sets `runInBackground`.
- Player.log: `tools/.runhome/home/AppData/LocalLow/Klei/Oxygen Not Included/Player.log`.

## Writing a test

One `.cs` file in `tools/tests/`, a `public static class` in namespace `ToolkitTests`, and either form:

```csharp
public static string Run(string arg)                                  // one frame
public static IEnumerator Run(string arg, StringBuilder output)       // across frames; yield null = one frame
```

```csharp
Report r = new Report("MyFeature", output);
r.Check(Kit.Feature("MyFeature").Active, "feature active");
// find or spawn, Kit.Focus, act (method calls or Kit.ClickWorld / Kit.PressKey), wait with Kit.GameSeconds / Kit.Until
r.Equal(expected, actual, "what");                    // FAIL what -- got 5, want 6
r.AtLeast(min, actual, "what"); r.Near(want, actual, tolerance, "what");
r.Summary();                                          // always last: RESULT PASS n/n or RESULT FAIL k/n
```

- A check that compares values uses `Equal`, `AtLeast`, `AtMost` or `Near`, so a failure prints got and want. Many older
  tests still pass a bare condition to `Check`; convert those when you touch the test.
- Lab helpers live in `TestLab.cs`: add `using static ToolkitTests.TestLab;` and call `Carve`, `RunFor`, `RunUntil`,
  `SetOpt("Prop=value", o)`, `Build`, `Spawn`, `SpawnKg`, `FillDupe`, `F`, `K`, `XY`. Keep in the test only what depends on
  its own lab (origin, layout, object keys). `ToolkitTests.TestLab.Load <name>` loads another ToolkitTest save in the
  same session (pause first).

- Steps go in the argument (`"setup;run;check"` style); document them in the file's header comment.
- Paths: `Kit.SaveDir`, `Kit.StateDir`, `Kit.GravitasToolkitConfig`, `Kit.PlayerLog`. Never hard-code a profile path.
- Pipes, wires, rails: `yield return Kit.DragUtility(defId, cells)` (a real tool drag); never join spawned segments by hand.
- Prefer method calls and `ui/click` to simulated input. UGUI pointer drags can be driven in-process with
  `ExecuteEvents` (see `NewColonyPointerTest.cs`).
- Restore what you change (options, windows, library roots) in `finally`.
- Never `Debug.LogError` (the game opens its crash screen). Never start threads that touch the game.
- Worked example: `tests/InstantSwitchToggleTest.cs`. Lab set-up steps from the command line: `tests/Lab1.cs`
  (`carve:`, `powered:`, `unlock:`); option toggles at run time: `tests/ToggleHelper.cs`; all-off checks: `tests/AllOff.cs`.

## Test list

Per feature: the Tests column of [features.md](features.md). Cross-cutting tests:

| Test | Covers |
|---|---|
| `AllOff.cs` | All options off = base game; keep-when-off across a restart ([options-and-saves.md](options-and-saves.md)) |
| `KeepOffTest.cs` | Hidden buildings and orders survive with their options off |
| `OptionsScreenTest.cs`, `OptionsTextFieldTest.cs` | The options screen |
| `TranslationTest.cs` | Pseudo-locale: no English text left in the options screen, New colony, Duplicant customiser, achievements, Blueprints, performance monitor; start-time texts; screenshots for overflow ([translations.md](translations.md)) |
| `UiShots.cs` | Leaves a window open for `send screenshot` (Blueprints, options) |
| `UiKitShots.cs` | Screenshots of every window drawn with the shared UI kit (`nc` at the main menu, `dupe` at colony start, `bp` and `perf` in a colony; `scale:<f>`), for before/after comparisons of a kit change |
| `PreviewShots.cs` | The options screen's preview pictures (below) |
| `OpenItems.cs` | Release-checklist items run on 2026-11-26: pod choice counts, several Pips, a rocket with RenameAsteroids and remote work into its interior, a booster to a Flydo, Geothermal story trait with Ceres replaced, a base-game colony (steps in the header) |
| `B6Test.cs` - `B15Test.cs`, `B*NoMod.cs` | Batch labs of 2026-11-18/19 (one lab per batch, steps in headers); `NoMod` variants run with `-WithoutGravitasToolkit` |
| `ColonyGenTest.cs` | World generation flows, embark, verify, save/load (see [new-colony.md](new-colony.md)) |
| `TileReplaceCheck.cs` | Base-game facts, no feature: a tile over a ladder / plastic ladder / fire pole; a tile built over an Airflow Tile in a row (render connections at chunk borders, instant and by a Duplicant, after save/load) |
| `Lab1.cs`, `ToggleHelper.cs`, `UiDump.cs`, `UiAt.cs`, `StatusAt.cs`, `PatchOverlap.cs` | Helpers and diagnostics |

## Preview pictures

The help pane of the options screen shows `src/GravitasToolkit/previews/<FeatureId>.png` (480x270). `tests/PreviewShots.cs`
builds one scene per feature in the loaded colony (its own carved stage, spawned buildings, the relevant side screen,
overlay or window), frames it and writes a 480x270 picture to `tools/.runhome/probe/previews/`. To regenerate after a
UI change:

```powershell
.\probe.ps1 start -Background                     # B5_E1_SO.sav (Spaced Out, all DLCs)
.\probe.ps1 test tests\PreviewShots.cs ToolkitTests.PreviewShots.Run "SensorLimits,GeyserCalculator" -Background -TimeoutSec 320
.\probe.ps1 stop -Background
python tools\previews.py tools\.runhome\probe\previews src\GravitasToolkit\previews SensorLimits GeyserCalculator
```

- The argument lists scene ids (`list` prints them); about 15 scenes fit in one call. Look at every picture before
  copying it.
- `ZoomOut` must be the first scene of a session (later scenes carve stages that would show); it was taken in a freshly
  generated colony. `ClusterSetup` and `GeothermalStoryTrait` run at the main menu (`start -MainMenu`).
- `NoManualDelivery` needs the option on at launch (set it in the run home's `config.json`); the other scenes turn it
  off for their own picture.
- `tools/previews.py` (Pillow) turns each picture into a 256-colour PNG without metadata, about a third of the size.
- No picture (pure behaviour, nothing to show in a still): AutoEject, AutosaveDragFix, BottleTransport, DraggableUI,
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
- **Screenshots through a file.** Moono has no `CaptureScreenshotAsTexture`; ToolkitProbe uses
  `ScreenCapture.CaptureScreenshot(path)` and reads the PNG back. Works minimised and behind other windows. Look at every
  screenshot you take with the Read tool; do not report a look you did not see.
- **UI scale.** Check windows at UI scale 100 % and 135 % and at 1280x800 (`-Width 1280 -Height 800 -NoMinimize`).
  `DupeLayoutTest.cs` asserts baselines, clipping, scrollbars, underlines and pill alignment at both scales;
  `NcLayoutTest.cs` sets the scale (`scale:1.35`) and checks shared baselines and the "?" hover.
- **Test DLLs under CoreCLR** need `GenerateAssemblyInfo=true` (Publicizer's access attributes), already set.
- **Young colonies** need set-up first: open air away from hot biomes, power, research, discovered materials (`Lab1.cs`).
- **Stale ids.** Object ids saved in state files by an earlier launch point at other objects in the next one: delete
  those files before a new launch.
- **Long replies**: pipe `probe.ps1 test` output to a file (`*> file`); PowerShell cuts long output.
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
Foreground commands (`probe.ps1` without `-Background`, `os ...`) act on the owner's profile and desktop: use them only
in that block.
