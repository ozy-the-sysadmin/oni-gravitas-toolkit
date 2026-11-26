# GravitasToolkit in-game test harness

Developer-only. Lets an agent run GravitasToolkit's features inside the real game without a human: launch and load a
test save, query and drive the game over a loopback HTTP server, take screenshots, simulate input, and run C# test
code inside the game. Nothing here is part of the shipped mod: separate project (`tools\ToolkitProbe`), separate DLL,
separate Dev mod folder (`mods\Dev\ToolkitProbe`). Do not reference it from `src\GravitasToolkit`.

| Path | What |
|---|---|
| `tools\probe.ps1` | Driver script: `start`, `send`, `test`, `log`, `os`, `stop`, `restore` |
| `tools\ToolkitProbe\` | The harness mod (staticID `ToolkitProbe`), HTTP server on `127.0.0.1:8770` |
| `tools\tests\TestKit.cs` | Shared helpers compiled into every test |
| `tools\tests\InstantSwitchToggleTest.cs` | Worked example test (passes) |
| `tools\tests\TestBuild.csproj` | Builds one test file into a uniquely named DLL (used by `probe.ps1 test`) |
| `tools\out\` | Default screenshot folder (`tools\out\bg\` in background mode) |
| `tools\.testbuild\`, `tools\.state\` | Build output / script state (disposable) |
| `tools\.runhome\` | Background mode: Moono run home (`home\`), script state (`state\`), ToolkitProbe state (`probe\`); git-ignored |

Run everything from PowerShell 5.1 in this `tools` folder. Builds compile against `$(GameManaged)` (see `Directory.Build.props`: a reference copy in `%USERPROFILE%\oni-multicore\refs` if present, else the default Steam install; override with `-p:GameManaged=` or a `GameManaged` environment variable).

## Rules

- Only load saves under `Documents\Klei\OxygenNotIncluded\save_files\ToolkitTest\` (`start` refuses others). A profile set up
  before the rename keeps them under the old folder name; `probe.ps1` reads that folder (never renames it) while `ToolkitTest\`
  does not exist (found by a hash of its name, so the old name is not in the script), and background runs copy it into the
  run home as `ToolkitTest\`. Without `-Save` the script loads `ToolkitTest.sav`, a large mid-game Spaced Out colony
  (cycle 2182, 12 worlds), when the folder has it; otherwise `B5_E1_SO.sav` (cycle 1 Ceres colony), otherwise the newest
  save there. (2026-11-25: `ToolkitTest.sav` is not in the folder, see below, so the default is `B5_E1_SO.sav`.) Copy a
  save there under a new name if you want a variant.
- Never call `Debug.LogError` in test code (the game opens its crash screen). Use `Debug.Log` / `Debug.LogWarning`.
- All test code runs on the Unity main thread; do not start threads that touch the game.
- Keep sessions short and always finish with `probe.ps1 stop` (and `probe.ps1 restore` when you are done for good).
- Never touch other mods' entries in `mods.json`; the script only edits the `GravitasToolkit` and `ToolkitProbe` Dev entries.

## Session in five commands

```powershell
.\probe.ps1 start                                   # build+deploy GravitasToolkit and ToolkitProbe, launch, load, wait for ready
.\probe.ps1 send status
.\probe.ps1 test tests\InstantSwitchToggleTest.cs   # compile and run a test in the game; exit code 0 = pass
.\probe.ps1 log                                     # new [GravitasToolkit]/[ToolkitProbe]/[ERROR]/Exception/Assert lines in Player.log
.\probe.ps1 stop                                    # App.Quit, falls back to killing the process
```

`.\probe.ps1 restore` removes `mods\Dev\ToolkitProbe` and its `mods.json` entry (GravitasToolkit stays installed and enabled). `start`
puts it back.

## Background mode (Moono, isolated run home) [added 2026-11-20; first run 2026-11-22, test session 1]

Session 1 measured (details in `oni-modding-docs\testing-in-the-background.md` 5b): start to colony ready 18-31 s with
`B5_E1_SO.sav`, stop 1-2 s, owner profile 0 differences after every launch. Changes made then:
- `tests\TestBuild.csproj`: `GenerateAssemblyInfo` must be **true** (Publicizer's `IgnoresAccessChecksTo` attributes are
  written there; without them every test fails under CoreCLR with `MethodAccessException`).
- `start -Background` minimises the game window as soon as it exists and again when ready (`ShowWindow SW_MINIMIZE`, no
  input): `--no-focus` did not keep the window from taking the foreground while loading. Moono keeps rendering minimised;
  screenshots still work. The ready line prints the foreground pid after the minimise.
- `ToolkitProbe\Runner.cs`: a test that throws or times out now has its suspended iterators disposed, so its `finally` blocks
  run (restoring library roots, options, open windows).
- New helpers: `tests\Lab1.cs` (`carve:` open air with floor and walls, `powered:<Def>:x,y` with a DevGenerator and a dragged
  wire, `spawn:`, `cam:`, `scan:` temperatures, `cell:`, `tool:clear|select`, `unlock:` all research + discover elements),
  `tests\UiShots.cs` (leaves the Blueprints selector/viewer or the options screen open for `send screenshot`),
  `tests\AllOff.cs` (writes the running profile's GravitasToolkit `config.json` with every toggle off; `delete` removes it;
  `ToolkitTests.AllOff.Audit ""` in the all-off launch checks nothing of GravitasToolkit is left (restart-required features unpatched,
  no GravitasToolkit component/storage on prefabs, live objects or SaveGame, no GravitasToolkit def, vanilla Deodorizer) and prints patch
  counts; `Audit live` then turns the colony-data features on live and checks their components arrive, and turns them off).
  `tests\OptionsTextFieldTest.cs` types into the options screen's text field (screen open with `UiShots opt:open`).
- `ToolkitTest.sav` was found in the owner's `cloud_save_files\...\Ultra Orbit\` again (not in `save_files\ToolkitTest\`),
  so session 1 used `-Save B5_E1_SO.sav` (cycle 1 Ceres colony). Put `ToolkitTest.sav` back in `save_files\ToolkitTest\`
  (owner's decision) to test on the mature colony.

Changed in Duplicant test 1 (2026-11-23, 8 launches): the focus grab while loading is gone (0 of ~380 foreground samples
in launches 2-8, against ~3 s in front per launch before). Cause: `kplayerprefs.yaml` asked for a 2560x1440 *windowed*
game, larger than the work area, so the game's `SetResolutionFromPrefs` made Moono maximise the window
(`GlfwPlatform.SetResolution` -> `ShowWindow(SW_MAXIMIZE)`), which restores and activates it. Now:
- `Write-BgPlayerPrefs` writes `FullScreen: 1` (fullscreen window, moved without activation) when `-Width/-Height` do not fit the
  work area, `0` when they do (e.g. `-Width 1280 -Height 800`);
- the game is started through WMI (`Win32_Process.Create`, `SW_SHOWMINNOACTIVE`), so it is not a child of the foreground
  terminal and has no foreground right (falls back to `Start-Process`);
- window checks every 250 ms while loading (a window found in front is minimised again);
- `-NoMinimize`: sent behind all windows but not minimised. Moono ignores window-size changes while minimised (a 1280x800
  start came up 2560x1440), so a small-window run needs it: `start -Background -Width 1280 -Height 800 -NoMinimize`.
Screen is then 2560x1440 (was 2560x1369, the maximised client).

Duplicant customiser tests: `DupeModelTest.cs` (model vs the game's tables), `DupeUiTest.cs` (`all` at colony start, `podall`
at the pod; extra steps `renameesc:<i>` real Esc while renaming, `pointsoff`, `editoff`), `DupeLayoutTest.cs` (`all`),
`DupeSpawnTest.cs` (`edit` at colony start -> `ColonyGenTest embark:<name>` -> `verify`; `pod:<i>` edits, prints and records;
`cp` care-package pick + print + contents; `cpoff`). Reach colony start with `ColonyGenTest menu`, `start:plain;wait`.

The default for new sessions: the game runs under Moono (the engine replacement; by default the newest
`%LOCALAPPDATA%\oni-moono\versioned\player\<version>\OniMoono.exe` the Workshop item installed, started directly rather
than through the `versioned\OniMoono.exe` launcher so one process is tracked; else `%LOCALAPPDATA%\oni-moono\player`) in
its own profile, takes no focus, and never writes the owner's profile. Read
`oni-modding-docs\testing-in-the-background.md` (the owner's modding notes, outside this repository) first. Add `-Background` to every command of the session:

```powershell
.\probe.ps1 start -Background                       # [-Save B5_E1_SO.sav] [-MainMenu] [-NoBuild] [-FreshSaves] [-WithoutGravitasToolkit]
.\probe.ps1 send status -Background                 # "background=True" in the first line
.\probe.ps1 test tests\InstantSwitchToggleTest.cs -Background
.\probe.ps1 log -Background
.\probe.ps1 stop -Background                        # quit; no game process left?; owner-profile diff; Player.log path
```

What `start -Background` does:
1. **Refuses** (exit 3, nothing touched) when any `OxygenNotIncluded`, `OniMoono` or `Restarter` process exists, and prints
   each one (name, pid, start time, path, window title): the owner is playing or another agent holds the game.
2. Snapshots the owner's profile (`mods.json`, `kplayerprefs.yaml`, GravitasToolkit's `config.json` by hash; `save_files`,
   `cloud_save_files`, `RetiredColonies`, `mods\Dev`, LocalLow, `%TEMP%\ToolkitProbe`, `%TEMP%\Klei` by name/size/time) into
   `tools\.runhome\state\owner-before.txt`.
3. Run home `tools\.runhome\home` (git-ignored). Moono's `--run-home` maps Documents to `home\Documents`, LocalAppData to
   `home\AppData\Local` (also `Application.temporaryCachePath`), LocalLow to `home\AppData\LocalLow`, PlayerPrefs to the
   registry key `HKCU\Software\OniMoonoTests\<run home>`. Into it go:
   - **test saves**: `robocopy` of the owner's `save_files\ToolkitTest\` only (read from there, never written; `/E`, or
     `/MIR` with `-FreshSaves`) to `home\Documents\Klei\OxygenNotIncluded\save_files\ToolkitTest\`. `-Save` takes a file
     name in that folder;
   - **mods**: GravitasToolkit and ToolkitProbe built and deployed with `-p:Deploy=true -p:OniUserDir=<run home's Klei folder>` into
     its `mods\Dev\`, and a fresh `mods.json` enabling exactly those two (ToolkitProbe first; `enabledForDlc` `""` and
     `EXPANSION1_ID`, GravitasToolkit's emptied with `-WithoutGravitasToolkit`). McCore is **not** loaded;
   - **`kplayerprefs.yaml`**, rewritten each start: no intro video (`PlayShortOnLaunch` read from the owner's file), no
     patch notes, all volumes 0, `ResolutionWidth/Height` = `-Width/-Height`, `EXPANSION1_ID.ENABLED` 1 (0 with `-BaseGame`);
   - **`toolkitprobe-background.cfg`** (`state=`, `port=`) in the run home's Klei folder: ToolkitProbe's background switch (below).
4. Launches `OniMoono.exe --run-home <home> --no-focus --game-tweak none --splash none --log-paths full --crash-dialog off
   --no-tweaks-menu -screen-width 2560 -screen-height 1440 -window-mode borderless --renderer vulkan --max-frame-rate 60`
   (standalone: Moono finds the Steam install, `E:\Steam\steamapps\common\OxygenNotIncluded`, and starts Steam silently if
   it is not running). `--game-tweak none`: the game's own code, none of Moono's tweaks. Options: `-MoonoExe <path>`,
   `-Width/-Height`, `-MaxFps 0` (uncapped), `-Headless` (`--headless`, no window, no screenshots), `-LockInput` (Moono's
   `--background`: desktop input never reaches the window; the game then counts as focused with the pointer at 0,0).
5. While loading: the game window is put **behind all other windows** (`SetWindowPos HWND_BOTTOM`, no activation) and
   **minimised** (`-KeepOnTop` skips both), the process gets `BelowNormal` priority (`-Priority`), and the foreground owner is
   sampled every 3 s (the ready line says in how many samples the game had the foreground; session 1 saw 2-3 of 3-4 while
   loading, then the minimise handed it back).
6. Waits for `state=colony ready=True` on port **8771** (foreground uses 8770), default 420 s, then closes the mod-mismatch
   dialog as `start` does.

ToolkitProbe in background mode: at load it finds `toolkitprobe-background.cfg` in `Util.RootFolder()` (the run home's Klei folder;
the script never writes that file into the owner's profile, so a normal launch never sees it), takes its port and state
folder (`tools\.runhome\probe`: `autoload.txt`, test state files, screenshot scratch) from it, sets
`Application.runInBackground`, switches `GenericGameSettings.sleepWhenOutOfFocus` off **in memory** at load and keeps it off
every frame (reflection, as McDrive's `focussleep 0`; the game writes `settings.yml`, in the game folder, only from
`MainMenu` when its dev setting `devAutoWorldGen` is on, which these runs never set).
`status` shows `background=True`.

`stop -Background`: `quit`, waits up to 90 s, then closes the window; kills only a process started from the Moono player
folder after our launch **whose command line names our run home**. Then prints whether any game process is left, the
owner-profile difference count (expect 0; `tools\.runhome\state\owner-diff.txt`) and the Player.log path
(`tools\.runhome\home\AppData\LocalLow\Klei\Oxygen Not Included\Player.log`, the previous run's beside it as Moono keeps it).
`restore -Background` stops and reports; there is nothing of the owner's to put back. `os ... -Background` refuses.

Tests: `probe.ps1 test -Background` compiles against the DLLs deployed in the run home. Tests must not hard-code the owner's
profile: use `Kit.SaveDir` (the running profile's `save_files\ToolkitTest\`), `Kit.StateDir` (ToolkitProbe's state folder),
`Kit.GravitasToolkitConfig` (PLib's path of GravitasToolkit's `config.json`) and `Kit.PlayerLog` (`Application.consoleLogPath`). The B6-B15,
ClusterSetup and Leftovers tests were moved to these on 2026-11-20 (they wrote to the owner's `save_files\ToolkitTest\` and
read his `config.json` directly before).

Limits and unknowns (written before session 1; the screenshot fallback, VirtualInput keys/world clicks/drags, `ui/click`-free
EventSystem calls from tests and minimised rendering were all confirmed there):
- It is **Moono, not the original Unity player**: same game code (`--game-tweak none`), different engine (CoreCLR, Moono's
  uGUI/TMP, renderer, input). Logic results carry over; UI layout figures, rendering and timing may not (Moono's
  `docs\PARITY.md`, MOD_COMPATIBILITY notes such as Sweep By Type's nested canvas scale). Confirm UI/visual results on the
  original player in a short foreground block.
- Screenshots: Moono has no `ScreenCapture.CaptureScreenshotAsTexture`; ToolkitProbe falls back to `ScreenCapture.CaptureScreenshot`
  (Moono renders the frame to a PNG a few frames later), then crops/scales as before. Unverified behind other windows; none
  with `-Headless`.
- Input: Moono's `UnityEngine.Input` is managed code, so ToolkitProbe's postfixes should now also patch `GetMouseButton*`
  (UGUI virtual clicks may start to work); unverified. Harmony patches from test DLLs made late are handled by Moono's
  `PatchInliners` (ARCHITECTURE D34); test DLLs carry Publicizer's `IgnoresAccessChecksTo` attributes (CoreCLR checks access).
- The window is a borderless 2560x1440 window on the only monitor, behind the owner's windows; it shows in the taskbar and
  comes forward if clicked. Not minimised: whether Moono keeps rendering and keeps `Screen.width` when minimised is unknown.
- `oscapture.ps1` and `os` input stay foreground-only (they act on the real desktop).
- Moono may show a message box once if several Steam installs of the game exist (none here).

Foreground mode (no `-Background`) is unchanged.

## probe.ps1

| Command | Notes |
|---|---|
| `start [-Save <path>] [-NoBuild] [-KeepDialogs] [-TimeoutSec 300]` | Refuses if the game is running. Builds GravitasToolkit (`-p:Deploy=true`) and ToolkitProbe into `mods\Dev`, adds/repairs both `mods.json` entries (ToolkitProbe is put first so it loads before the other mods), writes the save path to `%TEMP%\ToolkitProbe\autoload.txt` (ToolkitProbe sets `AutoResumeSaveFile` from it at load and deletes it), launches via `steam://rungameid/457140`, polls `status` until `state=colony ready=True`. If the game reset a Dev entry's `enabledForDlc` to `[]` it repairs it and relaunches (up to 3 launches). Stuck at the main menu for 40 s, process exit, or timeout: fails with the relevant Player.log lines. Then closes open modal dialogs (the save always shows the "mod footprint doesn't match" confirm dialog because ToolkitProbe is not in the save) unless `-KeepDialogs`. |
| `send "<command>" [-TimeoutSec n]` | One HTTP command (see below). Query values are URL-encoded by the script, so paths with spaces and `\` are fine. `screenshot` without `path=` writes to `tools\out\shot-HHmmss-fff.png`. Exit code 1 when the reply starts with `ERR`, 2 when there is no reply. |
| `test <file.cs> [Namespace.Type.Method] [arg] [-TimeoutSec 120]` | Compiles the file + `TestKit.cs` against the game refs, the deployed `GravitasToolkit.dll` and `ToolkitProbe.dll` (all publicized), into `tools\.testbuild\bin\TkTest_<name>_<time>.dll`, then `run`s it. Default type: the file's first `public static class` (with its namespace), method `Run`. Prints the reply; exit code 0 if it contains `RESULT PASS`, 1 on `RESULT FAIL`/`EXCEPTION`/`TIMEOUT`/`ERR`/build failure. Timeout max 320 s. |
| `log [-Since <text>] [-All]` | Player.log lines matching `[GravitasToolkit]`, `[ToolkitProbe]`, `[ERROR]`, `Exception`, `Assert`. Default: only lines added since the previous `log` call (position kept in `.state\log.pos`, reset by `start`). `-Since` prints from the last line containing the text (pair with `send "mark?text=..."`). |
| `start -WithoutGravitasToolkit [-Save <path>]` | Launches with GravitasToolkit's Dev entry disabled for this launch (its `enabledForDlc` emptied; the next plain `start` re-enables it, byte for byte). For "a colony made with the mod loads without it". Tests (`probe.ps1 test`) cannot run then (they reference GravitasToolkit.dll); use HTTP commands. Added 2026-11-18 (batch 4). |
| `start -MainMenu [-NoBuild]` | Same build/deploy/launch, but no save is loaded: ready once the main menu has answered for 6 s (for the Mods screen and the PLib options dialog: `send "ui/click?x=195&y=724"` opens MODS at 2560x1440). A main-menu "Resume game" click (`os click 195 243`) then loads the save the game last loaded, which is a ToolkitTest copy after any harness session. |
| `os wheel X Y [-Notches -3]` | Real mouse wheel at game pixel X,Y (negative = scroll down). For scroll views; the first notches right after the window takes focus may go to the camera. |
| `os drag X Y -To "X2,Y2" [-Mods alt] [-Button right]` | Real button drag from X,Y to X2,Y2 in 12 steps with the modifiers held throughout (added for DraggableUI's ALT+drag, 2026-11-18). |
| `os focus` / `os click X Y [-Mods shift,ctrl,alt] [-Button right]` / `os move X Y` / `os key K [-Mods ...]` | Real OS input (focuses the game window first; steals focus from whatever the user is doing). X/Y are game pixels, top-left origin. `K`: a letter, `F1`..`F12`, `escape`/`enter`/`space`/`tab`, or a VK code. Use only when the in-process route cannot do it. |
| `stop` | `quit` over HTTP, waits up to 30 s, then closes the window, then kills. |
| `restore` | Stops the game if needed, removes the ToolkitProbe entry and folder. |

## HTTP commands

`GET http://127.0.0.1:8770/<command>?k=v` (loopback only, replies `text/plain`). `send help` prints this list.
**Screen coordinates everywhere are full-resolution game pixels with the origin at the top-left** (same as a
full-size screenshot; the game runs at 2560x1440). Commands that need a colony fail with `ERR ... no colony loaded`.

| Command | What |
|---|---|
| `status` | `state=main_menu|loading|colony ready=True/False`, frame, fps, focused, screen size; in a colony: paused, speed, cycle, game time, active world, overlay, camera, autosave/sleep settings, selected object; open dialogs; Player.log counters (`gravitastoolkit_lines`, `gravitastoolkit_warnings`, `errors`, `exceptions`, `asserts` since game start); virtual-input state |
| `pause`, `unpause`, `speed?v=1..3` | `unpause` unwinds the game's pause counter (up to 16) |
| `dialogs`, `dialogs/close` | Lists / closes shown `KModalScreen`s and the crash screen. Hidden-but-active screens (ResearchScreen etc.) are ignored. The open ManagementMenu screen (Skills, Research...) is closed with `ManagementMenu.CloseAll` (deactivating it destroyed it and broke later screens until 2026-11-18) |
| `quit` | `App.Quit()`; a running colony is paused first and quit 3 frames later, as the game's pause menu does (leaving an unpaused colony stalled for seconds under Moono) |
| `mark?text=` | Writes `[ToolkitProbe] MARK <text>` to Player.log |
| `screenshot?path=&maxw=1600&x=&y=&w=&h=` | PNG of the rendered frame including all UI, captured at end of frame from the back buffer. Optional crop (full-res px), then area-average downscale to `maxw` (0 = none). The reply gives the mapping back to screen px |
| `camera[?x=&y=][&cell=][&zoom=][&world=]` | Snap the camera (world units or a cell), `zoom` = orthographic size (8 close, 20 normal, 75+ far). No args: report |
| `worlds`, `world?id=` | List asteroids/rocket interiors, switch active world |
| `overlay?mode=` | `None`, `Power`, `Logic`, `Oxygen`, `GasConduit`, `LiquidConduit`, `SolidConveyor`, `Temperature`, `Light`, `Decor`, `Rooms`, ... (the overlay's HashedString id; unknown ids give `ERR`) |
| `find?id=<PrefabID>[&n=10][&world=]` | Live objects of a prefab, active world first, nearest the camera first, with cell, world, position, screen point |
| `select?id=<PrefabID>[&index=0]` / `select?cell=N[&layer=Building]` / `select?none=1` | Selects like a click (details panel and side screens open). `focus=1` (default) snaps the camera to it (switching world), `zoom=` sets the zoom |
| `selected` | Selected object and the active side screens (type and title) |
| `hover?x=&y=` / `hover?cell=` / `hover?wx=&wy=` `[&frames=8][&release=1]` | Moves the virtual mouse there, waits, returns the hover card text (`DescribeDrawnText`). `release=0` keeps the virtual mouse there (e.g. to screenshot the card) until `input/release` |
| `hovertext` | Current hover card text |
| `click?x=&y=|cell=|wx=&wy=[&button=left|right|middle][&mods=shift,ctrl,alt][&release=1]` | In-world click through virtual input (see below). Target must be on screen (`camera?cell=` first) |
| `key?k=<KeyCode>[&mods=shift,ctrl,alt][&frames=3]` | Key press through virtual input. Names are `UnityEngine.KeyCode` names: `F1`, `A`, `Alpha1`, `Escape`, `Return`, `Tab`, `LeftShift`, ... |
| `input?seq=step;step;...` | Raw virtual input script: `move:X:Y`, `cell:N`, `world:X:Y`, `down:Key`, `up:Key`, `tap:Key`, `click[:Mouse0]`, `wait:frames`, `waitms:ms`, `release` |
| `input/state`, `input/release` | Show / release all virtual keys and the virtual mouse |
| `ui/find?text=|name=[&n=20]` | Visible UI texts (or object names) with screen rect, centre, full path and the clickable handler above them |
| `ui/click?text=|name=|path=|x=&y=[&button=right]` | Clicks a UI element through EventSystem events (enter/down/up/click) without the mouse |
| `run?dll=&type=&method=Run&arg=&timeout=120` | Runs a static method from a test DLL (what `probe.ps1 test` uses) |
| `get?p=`, `set?p=&v=`, `call?p=&a=1,2` | Reflection by dotted path from a type name, e.g. `get?p=SpeedControlScreen.Instance.IsPaused`, `get?p=GravitasToolkit.Core.FeatureRegistry.All[24].Active`, `call?p=GameClock.Instance.GetCycle`, `set?p=Klei.GenericGameSettings.instance.disableAutosave&v=true`. `[i]` indexes lists/dictionaries |
| `features` | All GravitasToolkit features: active, wanted, broken, conflict |
| `log?n=40[&filter=]` | Recent interesting Player.log lines (GravitasToolkit warnings, errors, exceptions, asserts) as seen in-process |

On reaching the colony ToolkitProbe sets `Application.runInBackground = true`, `GenericGameSettings.sleepWhenOutOfFocus =
false` and `disableAutosave = true`. It does not change speed, pause state or any player setting; the save loads
paused (the mod-mismatch dialog pauses it).

## Writing a test

A test is one `.cs` file with a public static class and one of these methods:

```csharp
public static string Run(string arg)                                   // synchronous, returns the reply
public static IEnumerator Run(string arg, StringBuilder output)        // runs across frames; reply = output when it ends
```

The IEnumerator form is pumped by the harness: `yield return null` waits a frame; yielding another IEnumerator runs
it nested (exceptions in it are caught too); `WaitForEndOfFrame`, `WaitForSecondsRealtime`, `WaitUntil` work.
`WaitForSeconds` uses scaled game time and never ends while paused; prefer `Kit.RealSeconds` / `Kit.GameSeconds`.
An exception anywhere ends the test with `EXCEPTION <stack>` after the output so far. The timeout (default 120 s,
real time) ends it with `TIMEOUT`.

Tests can use anything in the game, GravitasToolkit (`GravitasToolkit.Core.FeatureRegistry`, feature classes, private fields) and
ToolkitProbe (`ToolkitProbe.VirtualInput`, `ToolkitProbe.Ui`, `ToolkitProbe.Coords`): all are publicized for the test build.

`TestKit.cs` (namespace `ToolkitTests`):

- `Report r = new Report("Name", output)`: `r.Check(cond, "what", detail)`, `r.Equal(expected, actual, "what")`,
  `r.Info(line)`, `r.Require(...)` (same as Check; use `if (!r.Require(...)) { r.Summary(); yield break; }`),
  `r.Summary()` appends `RESULT PASS n/n` or `RESULT FAIL k/n failed`. Always end with `r.Summary()`.
- Finding: `Kit.Find(prefabId, world)`, `Kit.FindOne`, `Kit.Dupes()`, `Kit.ActiveWorld`, `Kit.Cell(go)`, `Kit.Describe(go)`,
  `Kit.Feature("InstantSwitchToggle")` (the GravitasToolkit feature object: `Active`, `Wanted`, `Broken`, `ConflictWith`).
- Time: `Kit.Frames(n)`, `Kit.RealSeconds(s)`, `Kit.GameSeconds(s, maxReal)`, `Kit.Until(cond, maxReal, bool[] result)`,
  `Kit.Pause()`, `Kit.Unpause()`, `Kit.Paused`.
- UI: `Kit.Focus(go, zoom)`, `Kit.Select(go)`, `Kit.Deselect()`, `Kit.Selected`, `Kit.SideScreens()`, `Kit.SideScreen<T>()`,
  `Kit.OpenSideScreen(go, names)`, `Kit.Texts(uiRoot)`.
- Reading: `Kit.StatusItems(go)` (`"<id>: <name>"`), `Kit.Descriptors(go)`, `Kit.HoverText()`, `Kit.HoverAt(worldPos)`.
- Input: `Kit.ClickWorld(worldPos, "Mouse0", "LeftShift")`, `Kit.PressKey("F1", "LeftShift")`, `Kit.ScreenOf(worldPos)`.
- Spawning: `Kit.FindPlaceableCell(defId, nearCell)` (checks place and build location, so no "Missing Tile"),
  `Kit.SpawnBuilding(defId, cell, out fail)` (finished building via `BuildingDef.Build`, default materials),
  `Kit.CameraCell()`.
- Pipes, wires, rails: `yield return Kit.DragUtility("LiquidConduit", cells)` drags the game's utility build tool through
  the adjacent cells with virtual mouse input and instant build on, so the segments are finished and joined like a
  player's drag. Cells must be on screen (`Kit.Focus` first). Do not instant-build segments with `SpawnBuilding` and join
  them with `SetConnections` by hand: that broke the conduit flow graph (exception in `ConduitFlow.BuildNetworkTask`).

See `tests\InstantSwitchToggleTest.cs` for the full pattern (feature check, find-or-spawn, focus, input, asserts,
paused path, restore state). Run it with `.\probe.ps1 test tests\InstantSwitchToggleTest.cs`, or with the argument
`spawn` to build a fresh switch: `.\probe.ps1 test tests\InstantSwitchToggleTest.cs ToolkitTests.InstantSwitchToggleTest.Run spawn`.

Edit-and-rerun: change the file and run `probe.ps1 test` again; no restart. Each build gets a unique assembly name and
is loaded from bytes, so old copies stay loaded but unused (fine for a session; restart after a few hundred runs).
**Changing GravitasToolkit itself needs a game restart** (`stop`, then `start`, which rebuilds and redeploys it).

Leave the colony as you found it where you can (the save is never written: autosave is off and nothing saves), but
later tests in the same session see your changes (spawned buildings, toggled switches, speed, selection).

## Screenshots

`.\probe.ps1 send "screenshot"` gives a 1600-px-wide PNG of the whole view in `tools\out\`; open it with the Read tool.
For detail, crop at full resolution: `send "screenshot?x=2200&y=600&w=360&h=560&maxw=0"` (the details panel
lives roughly at x 2200-2540, y 750-1310 when something is selected). The reply line `image px * k + crop origin =
screen px` converts image positions back to screen pixels for `click`/`hover`/`ui/click`.

Works while the game window is unfocused or covered (captured inside the game from the back buffer); verified.
Not tested with the window minimized (Unity may stop rendering then).

## OS-level screen capture (`oscapture.ps1`)

Unity screenshots cannot see native windows (the GravitasToolkit loading overlay is a Win32 window on its own thread, drawn
while the game's main thread is blocked and the HTTP server cannot answer). `.\oscapture.ps1 -Count 90 -IntervalMs 1000
-Out out\os [-MaxW 1280] [-X -Y -W -H]` copies the screen at the game window's client area (`CopyFromScreen`, DPI aware,
handle looked up every shot because it changes during start-up). Run it in the background before `start` or before a
`Resume game` click. It captures whatever is on top: keep the game in front (`os focus`), or the shots show your
terminal and the overlay hides itself (it does while another process is in the foreground). During a load the
foreground window is not the game's main handle (Windows' ghost window), so the `fg=` column reads False then.
Verified: overlay text, bar, Duplicant and toys captured; real `mouse_event` drags grabbed and threw the Duplicant.

## Useful tests kept in `tests\`

2026-11-26: `PreviewShots.cs` (the options screen's preview pictures, one scene per feature id; see
[documentation/testing.md](../documentation/testing.md#preview-pictures)) and `OpenItems.cs` (the release checklist's open
test items: `pod` Printing Pod choice counts, `pips:*` notices from several Pips, `rocket[:new]` / `rename` /
`remote:setup|watch` RenameAsteroids and remote work with a landed rocket's interior, `flydo:*` a booster delivered to a
Flydo, `geo:setup|start|check` the Geothermal story trait with Ceres replaced (main menu; then `ColonyGenTest wait` and
`embark:<name>`), `base` a base-game colony's feature state, `bpnames` Blueprints names without link markup; steps in the
header). Neither writes into the owner's profile; `embark` saves land in the run home's test folder (delete them after).

`PlibOptionsDiag.cs` (who patches ModsScreen, PLib registry state), `ToggleHelper.cs` (`Prop=value`: set a GravitasToolkit option
at run time through Options.Instance + ApplyOptions, nothing written to disk), `UiDump.cs` (`name|depth`: UI hierarchy with
screen rects and layout settings), `FilterableCompostTest.cs`, `CompostDiscoverTest.cs`, `CompostToggleTest.cs`,
`SweepByTypeTest.cs`, `BackwallBuildTest.cs`, `BackwallIconPreview.cs`, `FpsDiag.cs`, `MatSelDiag.cs`, `MatPropToggle.cs`.

Batch 2 (2026-11-18), one or more per feature, each with its modes in the header comment: `SkillQueueTest.cs` (shift-click
through the real `SkillWidget` handlers, point gain, Skill Scrubber reset), `SkillQueueMulti.cs` (combined notification,
option toggle, `persist:<name>`), `CritterInvTest.cs` / `CritterInvDyn.cs` (rows vs a census, pin, cycle, births/deaths,
world switch), `WrangleTest.cs` (`setup`, `wrangle` by hand, `pickup` at a Critter Pick-Up with a SetWrangled probe),
`AutoSuitTest.cs` (dock state, empty a dock, wait for delivery, checkpoint buttons, copy settings, a returned suit),
`SuitTrashTest.cs` (worn suit + leftovers onto a rail into a receptacle; `gas:`/`liquid:` modes drag pipes from the dock's gas and Jet-dock liquid outputs into reservoirs), `PipedScTest.cs`, `AirFilterTest.cs`
(rotations, wiring, delivery, polluted-oxygen run), `RefuelFabTest.cs` (fabricator/generator state, queue, automation
flag, Disable button, timed runs), `NmdList.cs` / `NmdTest.cs` / `ArmKiln.cs` (NoManualDelivery building list, side
screen wording, planting, sweeper delivery), `SaveAs.cs` (save the colony to a ToolkitTest path), `OpFlags.cs`,
`Inv.cs`, `Pickups.cs`, `Kill.cs` (small diagnostics).

Batch 3 (2026-11-18): `SensorLimitsTest.cs` (`list`, `type:<Prefab>@<cell>:<value>` types into the real number field,
`read:`, `plus:`), `MiniPodTest.cs` (`state`, `wait:<cell>` until Duplicants deconstruct it, `rebuild:`, `spawn:`),
`DrywallTest.cs` (`z`, `list`, `free`, `make:<cell>` walls + dragged pipe/wire/rail/automation, `gas`), `DebrisTest.cs`
(`spawn:`, `spawnsep:`, `prefab:<cell>:<Prefab>:<n>`, `hover:`, `click:<cell>:<n>`), `MuteTest.cs` (`list`, `broken:`,
`state:<Prefab>` bars/icons/notifications), `AutoEjectTest.cs` (Neural Vacillator `run:<cell>`, `finish:` = the button),
`TeleporterTest.cs` (`setup:<sender world>:<receiver world>` places a WarpReceiver and WarpPortal, `run`),
`GeyserTest.cs` (`list`, `check:<i>` expected figures vs descriptors), `AutosaveDragTest.cs` (`pre_*`/`post_*`: a Dig
drag with an autosave requested around the press, the save indicator callback replaced so the timing is exact;
`cleanup`), `PipPlant`: none (overlay checked by screenshots), `LogicLabelsTest.cs` (`spawn:<cell>[:<i>]` one of each
labelled logic kind, `labels` lists drawn texts), `SinkQueueTest.cs` (`list`, `run:<sinkCell>` two germy Duplicants
teleported beside a wash station), `CommuteTest.cs` (`force`/`check`: raises travel time in the last three reports),
`SpacePoiTest.cs` (`list`, `select:<i>[:<kg drained>]` on the starmap, `close`), `InstantSandboxTest.cs` (`on`/`off`,
`dig`, `decon`, `mop`, `pipe`, `harvest` with real tool drags), `SandboxToolsTest.cs` (`destroyrow`, `paint:<filter>`,
`spawner`), `Diag3.cs` (`status:<cell>`, `cell:<cell>`, `build:<Def>` holds the build tool, `run:<s>`),
`ScreenStack.cs`, `CameraTour.cs` (crash hunt).

Batch 4 (2026-11-18), each with its steps in the header comment: `MaterialFinderTest.cs` (`open`, `pick:<Tag>`, `next`,
`search:`, `stats`, `list`, `build:<Def>:<Material>`, `decon:`, `drop:<Element>:<kg>:<cell>`, `opt:<Prop>=<bool>`, `world:`,
`menu:`/`find:` = the Find Material button, `tint`), `DupeGenTest.cs` (`cards` of the start/pod screen, `minions` after
embark, `blocker`, `click:x:y` raycast, `pod` opens the Printing Pod, `podcards`), `FallingSandTest.cs` (`paint:` cells,
`dig:` like the Dig tool with a priority, `watch:` logs dig errands appearing, `cancelon:` cancels each new one,
`fakedig:` (+`destroy` mid-fall), `sources:`, `comet:` a meteor flying straight down, `build:` a site, `filter:` Dig tool
filters), `WasteNotTest.cs` (`put:`/`drop:` food with a freshness, `hungry:`, `eat:` follows the eat chore, `forbid:`,
`slider:`, `copy:` = Copy Settings, `kill*`, `charge:` a battery, `wire:` drag), `TubeTest.cs` (`drag:`/`dragsite:` real
build-tool drags for any building, `check:` placement checks, `hold:` the tool over a cell for a screenshot, `cell:`
layers/flags/connections/z, `access:` fills a Transit Tube Access, `goto:` a Move To order traced cell by cell with the nav
type, `reach:`, `decon:<layer>`, `click:` selection cycling, `cutride:` removes a tube cell in front of a riding
Duplicant, `complete:`/`cancelsites:`, `option:`). Small diagnostics: `Probe4.cs` (`bc:<cell>` construction elements and
masses), `StatusAt.cs` (status items, Operational flags, power), `UiAt.cs` (`x:y`: every UI graphic under a point, also
non-raycast ones), `Comps.cs` (components of a UI object and its children), `PodLayout.cs`, `PodFit.cs`, `PodTip.cs`.

Batch 5 (2026-11-18, world generation): `ClusterSetupTest.cs` drives the new-game flow and inspects the result. Front
end: `info` (DLC owned/subscribed, mode, category, seed), `clusters`, `select:<cluster>[@seed]`, `screen` (what the
destination screen shows, button position), `set:<spec>` (stores a Customize Cluster state as the dialog's OK does; spec in
the header), `clear`, `state`, `fits` (exact replay of the starmap placement for the current seed), `stories`,
`story:<id>=Guaranteed`, `quality:<setting>=<level>`, `candidates[:<world>]`, `launch`, `waitgen[:s]` (Duplicant screen or
the worldgen error text), `bionic:<card>` / `bugs`, `embark:<name>`. Colony: `colony` (worlds, traits, seasons, fixed traits,
starmap), `objs:<ids>` (live objects and not-yet-spawned worldgen template objects), `events` (seasons, Demolior),
`discover` (Demolior reveal as when a Duplicant reaches space), `save:<name>`. Navigation from the main menu:
`ui/click?text=NEW GAME`, then `ui/click?x=1170&y=690` (Survival), then the style card (Spaced Out mode: Classic 1062,
Spaced Out 1278, The Lab 1494; base game: Standard 1170), all at y=690.
- **New colonies save where `SaveLoader.GetActiveSaveFilePath()` points at the initial save, a few seconds after embark**:
  the Duplicant screen's colony name sets it to `save_files\<name>` or, with cloud saves on (this install), to
  `cloud_save_files\<steam id>\<name>`. `embark:<name>` sets it to `ToolkitTest\<name>.sav` right before Embark. Batch 4
  left `cloud_save_files\...\The Hapless Moonbase` behind this way.
- Base game: `kplayerprefs.yaml` `EXPANSION1_ID.ENABLED: 0` with the game stopped, and add `""` to the `enabledForDlc` of the
  GravitasToolkit and ToolkitProbe entries only (mods are enabled per game mode; McCore stays off there). Put both back afterwards.
- `log -Since <text>` matches any line containing the text: seed codes contain `D3`, `V7`... use unique marks.

Leftovers batch (2026-11-18): `LeftoversTest.cs`, steps in the header: tube-crossing replacement sites built by Duplicants
(`crossings`, `xreplace:`, `xdrop:`, `xwait:`, `xcell:`, `tp:`), added-asteroid checks and a minimal rocket flown to it
(`wcheck`, `rocket:<world>`, `wdupe:`, `wsite:`), the Customize Cluster dialog (`dlg:open|page|texts|radius|click|close|scroll|top|wheel|catcher`),
and two extra entry points: `ToolkitTests.LeftoversTest.Load <save name>` loads another ToolkitTest save in the same session
(`LoadScreen.DoLoad`, about 5-15 s instead of a relaunch) and `ToolkitTests.LeftoversTest.Menu` quits to the main menu.

Batch 6 (2026-11-18): `B6Test.cs` (steps in the header) carves a 62x11 "lab" (corridor + five rooms) into the colony's
world (`find`/`find2`, `carve`; origin kept in `%TEMP%\ToolkitProbe\b6lab.txt`, `origin:x,y` switches), then `bad:*`
(Canister/Bottle Filler fed through a real pipe stub), `es:*` (delivery trips logged per FetchAreaChore, bin top-up,
`perf:<s>:<on|off>`), `mr:*` (Workshop/Gallery/Private Washroom, codex, legend), `count`/`recount` (rooms by type).
Traps found: POI template objects only spawn when their cells are revealed (use `find2`, which reveals first); a filter set
on a just-spawned bin loses undiscovered elements; pick a non-Bionic Duplicant for delivery tests (`pickdupe`).

Batch 7 (2026-11-18): `B7Test.cs` (steps in the header) carves a 64x12 lab (robot bay, EfficientSupply bay, remote-work
rooms) with drywall and air, then `rr:*` (Rover Power Banks, death/revival, button, save checks), `rb:*` (booster list,
delivery, dig timing, perks, rail, drain, assignment), `rw:*` (docks, controller, jobs, follow-the-work), `bs:*`
(Blueprint tab row, batches, confirm dialog), `rk:*` (Power Bank discharger in a rocket interior), `es:*`, `mr`.
`B7NoMod.cs` inspects the same colony loaded with `start -WithoutGravitasToolkit`: a test that references no GravitasToolkit type runs
fine then. Traps found: a lab at the top of an asteroid is in a Space zone and vents its air unless every cell has a
backwall (seven test Duplicants suffocated); small sealed rooms run out of oxygen in minutes; instant-built "plastic"
buildings default to Solid Visco-Gel and melt at once (use Polypropylene); `Assignable.Assign` of a booster silently
fails unless the Bionic is on the same world and has a free slot (or is selected).

Batch 8 (2026-11-18): `B8Test.cs` (steps in the header) carves a 64x12 lab with four sealed rooms: a gas line and a liquid
line (filler with Auto-Drop -> Auto-Sweeper -> Conveyor Loader -> rail -> Conveyor Chute / Receptacle -> Auto-Sweeper -> emptier),
a loader delivery bay and Duplicant parking; `j1:*` BottleTransport (`chain:<g|l>`, `railshot:`, `safety`, `off`, `dupe`, `stock`,
`state`), `j2:*` Conveyor Loader deliveries (`auto`, `loader:<s>:<topup>:<on|off>`). `B8NoMod.cs` inspects the saved lab loaded
with `start -WithoutGravitasToolkit`.

Batch 10 (2026-11-19): `B10Test.cs` (steps in the header) carves a 48x9 lab (Insulite outer ring; the search rejects
any place with a cell above 45 C within 3 cells and fails loudly, no fallback) for `nd:*` NoDrop (`nd:diag:<mode>` traces
SetChore/OnBeginChore/DropAll/DeliverFail), `inc:*` IncubatorSignal, `pr:*` PrintRefund, `ag:*` AthleticGenerator,
`nmd:run`, `rw:off`, `bw:*`, and `rq:*` ResearchQueue on a fresh colony (`rq:pos:<key>` prints an entry's screen point for a
real `os click -Mods shift`). `B10Dump.cs` (no GravitasToolkit types) writes a sorted dump for the all-off vs no-mod diff. B9Test
gained `rw:ladder`. Traps: an EmoteChore is only taken when a walk ends (force mid-walk with `ChoreDriver.SetChore`); a
lab next to magma killed three Duplicants; a step that teleports Duplicants must check the lab origin first.

Batch 11a (2026-11-19): `B11Test.cs` (steps in the header) carves a 60x9 lab (Gym with two Manual Generators, Crown
Moulding and battery behind a door; main room with Vacillators and the nine storage buildings) for `gym:*` GymSchedule
(test schedules "B11 Exercise"/"B11 Work", `gym:screen` prints the Exercise button and block screen points for a real
`os click` + `os drag`, `gym:mix` = vanilla Generate Power errand on a free wheel), `vac:*` BuildableVacillator, `sc:*`
StorageCapacity, `statics` (GravitasToolkit static collections holding destroyed objects after an in-session load), `assign:`,
`rwdock`, `offmenu`; `ToolkitTests.B11Test.Load <name>` loads a ToolkitTest save in the session. `B11NoMod.cs` (no GravitasToolkit
types): `dump:<tag>` storage prefabs, `check` of the saved lab without the mod. `B11Diag3.cs` traces a Remote Worker
frame by frame. B10Test gained `ndq:<on|off>:<topup>:<runs>` (queued emote, end reasons, FetchList2 identity) and `ndf`;
B9Test gained `rw:offtop`/`rw:offbot`. Traps: B9Test `find:<lab>` used to reuse an origin left in `b9labs.txt` without checking it (fixed: it always searches now); `BuildTool` activated from a test must be switched off with
`PlayerController.Instance.ActivateTool(SelectTool.Instance)` (NRE every mouse move otherwise); clearing a bin's filter
drops its contents; pipe `probe.ps1 test` output to a file (`*> file`), PowerShell cut long replies short.

Batch 11b (2026-11-19): `B11bPerf.cs` (PerfMonitor: `env`, `vsync:<n>`, `win:<s>:<CLR...>` alternating closed/live/recording
windows with mean/median/p95 frame ms and the Monitor row's claim, `hitch:<n>`, `rows`, `text`, `copy`, `rec:<s>:<at>:<for>`,
`recearly:`, `clean:`, `owners`, `fpsrect`, `menuquit`) and `B11bUi.cs` (`ach:*` AchievementTracker incl. `earn`/`fail`/`hud`
overlap scan, `ren:*` RenameAsteroids on the starmap, `pip:*` PipPlantNotice incl. `setup:<run>`/`post:<n>`; `Load <name>`).
Traps: quitting ToolkitTest.sav to the main menu with the monitor open stalls the game (PITFALLS #230); the owner's vSync
is on, so turn it off in memory (`vsync:0`) for timing; a test step from another file (`run:` is B11bUi's) is a FAIL.

Batch 12 (2026-11-19): `B12Test.cs` (PerfMonitor: `untimed` entries left untimed for other mods, `counts` building rule,
`cats:<label>`/`catcmp:a:b` chore categories across runs, `spike:<s>` per-frame monitor cost incl. the incremental rescan,
`report`, `record`, `menu`, `loadsave:<name>`), `B12Owners.cs` (other owners' patches on every monitor target, prefix bool/void),
`B12Diag.cs` (`arm`: App.LoadScene / OnPreLoadScene / KMonoBehaviour.OnDestroy / DeleteObject diagnostics for the quit stall,
keeps the last 48 SaveLoadRoot delete requests with stacks and **purges destroyed roots before Game.StopBE so a session survives
the race**; `scan`, `disarm`, `oldpath`), `B12Ui.cs` (`ren:screens:<name>`, `ren:clear`, `pip:post:<n>` on any plant, `rooms`,
`room:<prefab>`, `fridge:pantry`). Traps: **never quit or load from a test while the game runs unpaused** (`B11bPerf menuquit`,
`B12Test menu`, `LeftoversTest.Menu`): a saved object whose `Object.Destroy` is still pending (an ore chunk absorbed in
`Game.Update`) is destroyed after `App.LoadScene`, skips OnCleanUp and stalls the game in "loading" for good (PITFALLS #230);
pause first, or go through the pause menu (`ui/click?text=Main Menu`, then `QUIT WITHOUT SAVING`). Loading a save written by a
test with `SaveLoader.Save` 10 s after a load logged an [ERROR] (PuftAlpha ChoreDriver state restore) and the game's crash handler
then **disabled McCore in mods.json** (the stack named a McCore-patched method): check and restore `mods.json` after any session
that loads a test-written save.

Batch 13 (2026-11-19): B9Test's rw lab is now only the old L2 row (36x6, `rw:build2`; `R(x,y)` keeps the old y 11..14), because
no 64x21 place passed the safety checks; old steps using other floors (rw:build/status/follow/power/climb) no longer apply.
New steps: B9 `mr:diff` (room types with MoreRooms on/off/on), `mr:sbdefault`, `mr:fridge:<F1|FO>`, `mr:galbig`, `rw:toggles`,
`rw:dupeharvest`, `rw:relink`, `rw:mg`, `rw:suitdock`, `rw:nextharvest`, `ow:rows[:<asteroid name>]`, `ow:hand`; B11 `gym:breakall`/
`gym:fixall` (no Gym anywhere), `gym:xp[:gymonly]`, `gym:xpdirect`, `gym:toilet`, `vac:direct`, `vac:ruinuse`; B10 `ndc:<on|off>`
(wrangled Hatch to a Critter Drop-Off); `B13Diag.cs` (`mgo`, `anims`, `robot`). Traps: **B9's `dupes`/`rw:*`/`ow:*`/`mr:*` ran after a
failed `find`** and built and teleported at cell 0,0 (now refused); B9 `find:ow` tried one asteroid only (now all); **object ids in
`b9obj.txt`/`b10obj.txt`/`b11obj.txt` from an earlier launch point at new objects of the next launch** (the instance id counter restarts
from the save): delete those files before a new launch; `dialogs/close` right after an in-session load threw NRE in
`ResearchScreen.UpdateProgressBars` (retry a few seconds later); B11 `gym:xp`'s wire drag to the outside wheel built nothing (cause not found).

Batch 14 (2026-11-19): `B14Test.cs` (steps in the header) carves a 32x19 lab "rc" with four floors and a ladder shaft (sealed
operator room, dock, crushers one floor up and two floors down, planter) for Remote Worker climbing: `trace:<C>:<s>` (per-frame
robot trace into `%TEMP%\ToolkitProbe\b14trace.txt` with test-only Harmony prefixes on `FallerComponents.AddGravity`,
`Navigator.Stop`/`GoTo`), `job:`, `mid:`, `work:`, `decon:<dy,...>` (removes ladder cells at/near the robot), `after`, `reach`,
`farm`; `ToolkitTests.B14Test.Load <name>`. `B14Base.cs`: base-game checks at the main menu. Traps: a Duplicant in the same room
as a remote-work target works it himself (seal the operator in); `ready_for_s` does not reset on an in-session load.

Batch 15 (2026-11-19): **FpsCounter and PerfMonitor were removed from GravitasToolkit** (McCore owns the frame rate counter and
the performance monitor). Their tests `PerfMonitorTest.cs`, `B11bPerf.cs`, `FpsDiag.cs`, `B12Test.cs`, `B12Owners.cs` moved to
`tests\_retired\` (kept for reference; they no longer compile against GravitasToolkit.dll; tests are built one file at a time, so the
folder needs no exclusion). `B12Diag.cs` keeps its SaveLoadRoot tracing (`scan`, `arm`, `disarm`); its `oldpath` step is gone.
`B15Test.cs` (steps in the header): `pantry:*` builds a Pantry in an existing room (no carving; DevGenerator + 2 fridges + Ration Box,
wired) and checks rates/removal paths; `gym:*` schedule "B15 Exercise" (teleports Duplicants into the colony's unreachable Gym);
`rb:*` booster in a robot; `save:`, `auto:` (autosave watched per frame: swapped hours, game time, chores), `failsave`, `feat`, `opts`,
`patches`. `B15NoMod.cs` for `start -WithoutGravitasToolkit`. Traps: McCore takes autosaves only (manual saves use the game's path);
food chilled in a fridge counts as refrigerated after it leaves; ToolkitTest.sav/Batch4Tubes.sav were found moved into
`cloud_save_files` once (copied back): check the four test saves exist before a session.

New colony (2026-11-22, cluster test 1): `NewColonyUiTest.cs` (every control of the window by method calls, screenshots to
`<StateDir>\ncshots\`), `NewColonyPointerTest.cs` (in-process UGUI pointer drags of the radius and capacity sliders and of
a starmap object: values follow, one undo step, window size unchanged, pointing/grabbing cursor), `ClusterSetupTest.cs`
(`entry`, `escape`, `gamescreens`, `start`, `failed`), `ColonyGenTest.cs` (steps in the header: `start:<scenario>` builds a
set-up in code and presses the window's Start, `wait`, `embark:<name>` (waits for the game's initial save), `verify` against
the last started set-up, `verifycode:<code>` after a relaunch, `save:`/`load:`/`menu`, `gameflow` + `verifygame` for the
game's own screens, `newgame-off` for an all-off launch). Generation takes ~10 s under Moono, so many fit in one launch.

Keeping data when off + New colony polish (2026-11-22, test session 2): `KeepOffTest.cs` (`place:<x>,<y>` a Neural Vacillator,
a Vacillator site and a backwall order built with the options on, saved as `KeepOff.sav`; after a restart with them off and
`AllOff.Load KeepOff`: `check`, `use`, `decon`, `backwall`, `diag`), `PoiArtDiag.cs` (map-object pictures and anim/symbol names;
`aquatic` works with New colony off). `AllOff.Seed` now builds the six seeded buildings beside the Printing Pod when the colony has
none; `AllOff.Audit` ignores GravitasToolkit's own two (hidden) building prefabs. Run `AllOff.Audit ""` on a colony that never used
GravitasToolkit (e.g. `ColonyGenTest newgame-off;gameflow;wait`, `embark:<name>` in an all-off launch): a save made with features on
keeps their data by design. `ColonyGenTest` gained `start:radius#<n>` and checks every untouched field's capacity/refill against
the window's prediction. Traps: an object spawned and saved in the same frame is not in the save (it joins the save manager's
lists in OnSpawn); turning a live feature on in a session puts its component on the prefabs until the restart, so "kept on load"
must be checked after a restart, not by an in-session load.

PerfMonitor on the original player (2026-11-23): `tests\PerfMonitorTest.cs` (the new feature's test; steps in its header)
uses Moono's input feed when it exists and otherwise **real OS input from inside the game process** (`SetCursorPos`,
`mouse_event`, `keybd_event`, Escape/Space/F1 only). Every event first checks that the game's own window is in front and
stops the test otherwise; held buttons are released when the test ends. Run it on the original player only in a foreground
block the owner gave. New steps: `gcrate:<s>` (frames whose collection count changed), `fg` (foreground, vsync, camera),
`lag` (engine frame time against the Stopwatch around a 300 ms sleep: the original player reports a long frame one frame
late, Moono in the same frame), `foreign:on|off` (another mod's postfix on `Global.LateUpdate`), `recstart`, `recstate`.
`autosave` now waits for the save (up to 20 s). Saves a test colony writes still go into its `RetiredColonies\<name>`
(B5_E1_SO is "Doomed Fortress", McBenchU60 is "Ultra Orbit"): back that folder up for foreground sessions.

Crash investigation (2026-11-18): `PatchOverlap.cs` (Harmony owners per patched method; methods patched by both GravitasToolkit
and McCore), `StackOverflowProbe.cs` (`go` overflows the stack inside try/catch: **kills the game**, see traps).

## Input simulation: what works

**In-process virtual input (default, works unfocused).** At mod load ToolkitProbe adds pass-through postfixes to
`UnityEngine.Input.GetKey/GetKeyDown/GetKeyUp(KeyCode)` and `Input.mousePosition`, and sets
`KInputManager.isMousePosLocked/lockedMousePos` (the hook Klei's own profiling script uses) for the cursor. While a
virtual key is held, every reader sees it: Klei's `KInputController` (which turns keys into Actions such as
`ShiftMouseLeft`, overlay hotkeys, tool hotkeys) and game/mod code that reads `Input.GetKey(KeyCode.LeftShift)`
directly. Presses are frame-stamped (visible from the next frame, at least 2 frames per step), so they are not
missed. When the game is unfocused the harness tells `KInputManager` and the UGUI EventSystem they have focus for
the duration (they drop input otherwise) and puts the real state back after.

Verified in game: Shift+left-click on a Signal Switch toggles it (running) or queues "Pending Toggle on Unpause"
(paused) without selecting it; a plain click selects it and opens its side screen; F1 opens the Oxygen overlay;
hover over a cell returns the hover card text; all with the game window unfocused.

Limits:
- `Input.GetMouseButton/Down/Up` are extern on this Unity build and cannot be patched (`status` shows `unpatchable`).
  Klei's input reads the mouse through `GetKeyDown(KeyCode.Mouse0)` (patched), so in-world clicks, drags and tools work,
  but UGUI's own pointer handling (hover highlights, tooltips on UI, clicking UI with the virtual mouse) does not see
  virtual buttons. Use `ui/click` for UI elements instead (it sends EventSystem pointer events directly and forces
  focus for the call; verified on the VITALS toggle).
- `Input.GetAxis` (mouse wheel, mouse delta) is not simulated: no virtual zoom by wheel or camera pan by mouse drag; use
  `camera?zoom=`.
- Text entry into input fields is not simulated (set the field's `text` from a test, or `send "set?p=...inputField.text&v=..."`).
- `key?k=K` did not select the Sweep tool (2026-11-18) although `os key K` did; prefer `os key` for tool hotkeys.
- UGUI hover (tooltips on UI, the build menu's expanded material info) needs the real cursor: `os move X Y`.
- Code that reads `Input.inputString`, `Input.anyKey` or raw Win32 state is not covered.
- Click targets must be on screen and not covered by UI (the game ignores world clicks under UI, like for a player).

**OS-level input (`probe.ps1 os ...`).** Focuses the game window (synthetic Alt + `SetForegroundWindow`), moves the
real cursor (`SetCursorPos`, DPI aware) and sends `keybd_event`/`mouse_event`. Verified: `os click X Y -Mods shift` on a
Signal Switch queued the toggle like a player's Shift+click. Caveats: it takes focus and the real mouse from the user;
the game's camera can move (edge scrolling, a human at the controls) between reading a screen position and clicking,
so read the position and click in one go; anything else on the desktop can intercept it.

## Timing (this machine, 2026-11-18)

- `start`: build+deploy 1-2 s when nothing changed; Steam launch to `ready` 80-112 s with this save (the game is
  responsive before that; `ready` waits for `Game` to finish loading). First `start` after a GravitasToolkit change: add the build.
- `test`: first build of a session ~7 s (restore + publicize), then 1-1.5 s; the InstantSwitchToggle test itself takes a few seconds.
- `screenshot`: about a second (full 2560x1440 + downscale, PNG 1-3 MB).
- `stop`: ~5 s (clean `App.Quit`).
- Right after load the game renders slowly for ~20 s (frame counter low, fps 1-30) while the colony settles.

## Known traps

- Another program or person using the game at the same time will move the camera, open menus and change
  selection/pause under you (seen in the first sessions: the pause menu was opened, buildings were selected and built, and the game was relaunched 13 s after a `stop`, none of it by the harness).
  Check `status` before acting and re-focus the camera right before clicks.
- The save always opens a "mod footprint doesn't match" `ConfirmDialogScreen` (ToolkitProbe is not in it); `start` closes it.
- After a Dev mod's files change the game *may* reset its `enabledForDlc` to `[]` (seen on the owner's other project,
  not seen in these sessions); `start` detects that and relaunches.
- The game rewrites the `SaveFilenameKey/` resume entry in `kplayerprefs.yaml` to the loaded test save; the main
  menu's Resume button then points at the test copy.
- `log` without `-Since` only shows lines since the previous call; `start` resets it.
- PowerShell: `send` exit code 1 on `ERR` replies; check `$LASTEXITCODE` in scripts.
- A test that leaves the virtual mouse placed (`ToolkitProbe.VirtualInput.MoveTo` without `release`) keeps the game's
  cursor locked there; `send input/release` frees it.
- `WaitForSeconds` in a test hangs while the game is paused (scaled time).
- `ui/click` reaches buttons of a menu hidden behind its child dialog (KModalButtonMenu hides itself by scaling to 0):
  clicking the Options menu's DONE while Game Options was open threw NRE in `KModalButtonMenu.Unhide` later. Click by
  `path=` of the dialog you mean.
- Native crashes (2026-11-18, batch 3): the game died six times with an access violation in ntdll.dll (fault offset
  0x40672, no Unity crash folder, Player.log just stops; Windows Application log "Application Error"). **Cause: a harness
  bug.** `Driver.OnScreenTarget` called itself instead of `Target` (edit of 10:31), so every `hover?` and `click?` HTTP
  command recursed until the main thread's stack overflowed; `Driver.Update`'s `catch (Exception)` caught the
  `StackOverflowException`, and Mono's stack-guard restore after a caught overflow (`_resetstkoflw`, entered with a
  misaligned stack) faulted in ntdll (`movaps`, #GP reported as an access violation at address -1). All six dumps in
  `%LOCALAPPDATA%\CrashDumps` show that stack on the main thread; one `hover?cell=` on the old build reproduced it at
  once; fixed the same day. The overlay/LogicLabels timing was a coincidence of when hovers were sent.
- A caught `StackOverflowException` is not survivable in this game: the process dies natively a moment later with the
  signature above, before Player.log shows anything. Unbounded recursion anywhere on the main thread (a patch that
  re-enters itself, a helper that calls itself) looks like a native crash, not an exception.
- Crash dumps: Windows already writes a minidump of every game crash to `%LOCALAPPDATA%\CrashDumps` (machine-wide WER
  `LocalDumps` key). Read them with `cdb -z <dmp> -c ".ecxr;.exr -1;kn 30;q"` (cdb from the per-user `Microsoft.WinDbg`
  winget package, `C:\Program Files\WindowsApps\Microsoft.WinDbg_*\amd64\cdb.exe`); JIT-compiled managed frames show as
  bare addresses, native ones (UnityPlayer, mono, ntdll) get names from the Microsoft symbol server.
- A `BuildTool` activated from test code (not through the build menu) throws NRE in `BuildTool.PostProcessBuild` for each
  non-instant placement (`PlanScreen` priority lookup); the construction site is placed first. `TubeTest dragsite:` shows
  these in Player.log; they are harness artefacts, not mod errors (batch 4).
- After painting cells or changing a tube access's charge while paused, `Navigator.CanReach` stays stale until the game
  runs a moment; run a second or two before `reach:`/`goto:`.
- An `os click` on a text field while the game window is not focused may only focus the window; the keys typed next then
  reach the game's hotkeys (seen once in batch 4, not reproduced with the window focused). Click twice, or `os focus` first.
- `start` refuses a `mods.json` re-serialized by PowerShell's `ConvertTo-Json` (`"mods":  [` with two spaces): seen
  2026-11-18 after a restore. Normalise with `[regex]::Replace($t, '":\s{2,}', '": ')` (content unchanged) and retry.
- Statics of a test class do not survive between `test` calls (each call loads a new assembly); find state again.
- GravitasToolkit rewrites its `config.json` during a session (new option defaults, per-save load timings): restore it from the
  copy taken before the session when the owner's file must stay byte-identical.
- **Conveyor Loaders (and Receptacles) are automation-only by default** (`Automatable.automationOnly = true`, the
  "Allow Manual Use" box unticked): Duplicants never supply a spawned loader or take from a spawned receptacle; only
  Auto-Sweepers do. Batches 6-7 saw "no delivery" for this reason. Call `GetComponent<Automatable>().SetAutomationOnly(false)`
  (then `filteredStorage.FilterChanged()`) for a Duplicant delivery test (batch 8).
- A Conveyor Receptacle merges arriving packets into one stack: to drain at a fixed rate, `Take(20f)` from it.
- DrywallHidesPipes hides rails/pipes behind drywall; a lab with drywall everywhere shows no rail in screenshots: set
  `DrywallHidesPipes=false` at run time for pictures.
- `probe.ps1 start -WithoutGravitasToolkit` leaves GravitasToolkit's `enabledForDlc` empty until the next plain `start`; if the session ends
  there, put `EXPANSION1_ID` back yourself (same regex as `Enable-DevEntry`).
- McCore (the owner's other mod, enabled) replaces `Game.DelayedSave` for autosaves and logs `[McCore]` lines.
- ToolkitProbe's in-process log counters read Player.log (Klei's `Debug.Log/LogWarning` go to stdout, not to Unity's log
  callbacks).
