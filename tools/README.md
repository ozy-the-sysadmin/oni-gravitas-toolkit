# GravitasToolkit in-game test harness

Developer-only. Lets an agent run GravitasToolkit's features inside the real game without a human: launch and load a
test save, query and drive the game over a loopback HTTP server, take screenshots, simulate input, and run C# test
code inside the game. Nothing here is part of the shipped mod: separate project (`tools\ToolkitProbe`), separate DLL,
separate Dev mod folder (`mods\Dev\ToolkitProbe`). Do not reference it from `src\GravitasToolkit`.
The rules and the short version are in [documentation/testing.md](../documentation/testing.md).

| Path | What |
|---|---|
| `tools\probe.ps1` | Driver script: `start`, `send`, `test`, `log`, `os`, `stop`, `restore` |
| `tools\ToolkitProbe\` | The harness mod (staticID `ToolkitProbe`), HTTP server on `127.0.0.1:8770` (background: 8771) |
| `tools\tests\TestKit.cs` | Shared helpers compiled into every test (`Report`, `Kit`) |
| `tools\tests\TestLab.cs` | Lab helpers compiled into every test (carve, run, spawn, build, set an option, load a save) |
| `tools\tests\InstantSwitchToggleTest.cs` | Worked example test (passes) |
| `tools\tests\TestBuild.csproj` | Builds one test file into a uniquely named DLL (used by `probe.ps1 test`) |
| `tools\out\` | Default screenshot folder (`tools\out\bg\` in background mode) |
| `tools\.testbuild\`, `tools\.state\` | Build output / script state (disposable) |
| `tools\.runhome\` | Background mode: Moono run home (`home\`), script state (`state\`), ToolkitProbe state (`probe\`); git-ignored |

Run everything from PowerShell 5.1 in this `tools` folder, with the .NET 10 SDK the repository's `global.json` names
(the mod, ToolkitProbe and the test DLLs target .NET Framework 4.8; `tools\StringsTemplate` runs on .NET 10). Builds compile against `$(GameManaged)` (see
`Directory.Build.props`: a local reference copy in `_refs` if present, else the default Steam install; override with
`-p:GameManaged=` or a `GameManaged` environment variable).

## Rules

- Only load saves under `Documents\Klei\OxygenNotIncluded\save_files\ToolkitTest\` (`start` refuses others). A profile
  set up before the mod's rename keeps them under the old folder name; `probe.ps1` reads that folder (never renames it)
  while `ToolkitTest\` does not exist, and background runs copy it into the run home as `ToolkitTest\`. Without `-Save`
  the script loads `ToolkitTest.sav` (a large mid-game Spaced Out colony) when the folder has it, otherwise
  `B5_E1_SO.sav` (cycle 1 Ceres colony), otherwise the newest save there. Check the test saves are in the folder before
  a session. Copy a save there under a new name if you want a variant.
- Never call `Debug.LogError` in test code (the game opens its crash screen). Use `Debug.Log` / `Debug.LogWarning`.
- All test code runs on the Unity main thread; do not start threads that touch the game.
- Keep sessions short and always finish with `probe.ps1 stop` (and `probe.ps1 restore` when you are done for good).
- Never touch other mods' entries in `mods.json`; the script only edits the `GravitasToolkit` and `ToolkitProbe` Dev entries.

## Background mode (Moono, isolated run home)

The default for every session: the game runs under Moono (by default the newest
`%LOCALAPPDATA%\oni-moono\versioned\player\<version>\OniMoono.exe` the Workshop item installed, started directly rather
than through the `versioned\OniMoono.exe` launcher so one process is tracked; else `%LOCALAPPDATA%\oni-moono\player`) in
its own profile, takes no focus, and never writes the owner's profile. What Moono is: [moono.md](../documentation/moono.md).
Add `-Background` to every command of the session:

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
   - **mods**: GravitasToolkit and ToolkitProbe built and deployed with `-p:Deploy=true -p:OniUserDir=<run home's Klei folder>`
     into its `mods\Dev\`, and a fresh `mods.json` enabling exactly those two (ToolkitProbe first; `enabledForDlc` `""` and
     `EXPANSION1_ID`, GravitasToolkit's emptied with `-WithoutGravitasToolkit`). No other mod is loaded;
   - **`kplayerprefs.yaml`**, rewritten each start: no intro video (`PlayShortOnLaunch` read from the owner's file), no
     patch notes, all volumes 0, `ResolutionWidth/Height` = `-Width/-Height`, `EXPANSION1_ID.ENABLED` 1 (0 with `-BaseGame`),
     `FullScreen: 1` when that size does not fit the work area, `0` when it does. A windowed size larger than the work
     area makes Moono maximise the window when the game applies its resolution, which activates it;
   - **`toolkitprobe-background.cfg`** (`state=`, `port=`) in the run home's Klei folder: ToolkitProbe's background switch (below).
4. Launches `OniMoono.exe --run-home <home> --no-focus --game-tweak none --splash none --log-paths full --crash-dialog off
   --no-tweaks-menu -screen-width 2560 -screen-height 1440 -window-mode borderless --renderer vulkan --max-frame-rate 60`
   through WMI (`Win32_Process.Create`, `SW_SHOWMINNOACTIVE`), so it is not a child of the foreground terminal and has no
   foreground right (falls back to `Start-Process`). Moono finds the Steam install in the game's install folder and starts
   Steam silently if it is not running. `--game-tweak none`: the game's own code, none of Moono's tweaks. Options:
   `-MoonoExe <path>`, `-Width/-Height`, `-MaxFps 0` (uncapped), `-Headless` (`--headless`, no window, no screenshots),
   `-LockInput` (Moono's `--background`: desktop input never reaches the window; the game then counts as focused with the
   pointer at 0,0).
5. While loading: the game window is put **behind all other windows** (`SetWindowPos HWND_BOTTOM`, no activation) and
   **minimised** (`-KeepOnTop` skips both), checked every 250 ms (a window found in front is minimised again), the process
   gets `BelowNormal` priority (`-Priority`), and the foreground owner is sampled every 3 s (the ready line says in how
   many samples the game had the foreground; expect 0). `-NoMinimize` sends it behind all windows without minimising:
   Moono ignores window-size changes while minimised, so a small-window run needs
   `start -Background -Width 1280 -Height 800 -NoMinimize`.
6. Waits for `state=colony ready=True` on port **8771** (foreground uses 8770), default 420 s, then closes the mod-mismatch
   dialog as `start` does.

ToolkitProbe in background mode: at load it finds `toolkitprobe-background.cfg` in `Util.RootFolder()` (the run home's Klei folder;
the script never writes that file into the owner's profile, so a normal launch never sees it), takes its port and state
folder (`tools\.runhome\probe`: `autoload.txt`, test state files, screenshot scratch) from it, sets
`Application.runInBackground`, switches `GenericGameSettings.sleepWhenOutOfFocus` off **in memory** at load and keeps it off
every frame (the game writes `settings.yml`, in the game folder, only from `MainMenu` when its dev setting
`devAutoWorldGen` is on, which these runs never set). `status` shows `background=True`. A test that throws or times out
has its suspended iterators disposed, so its `finally` blocks run.

`stop -Background`: `quit`, waits up to 90 s, then closes the window; kills only a process started from the Moono player
folder after our launch **whose command line names our run home**. Then prints whether any game process is left, the
owner-profile difference count (expect 0; `tools\.runhome\state\owner-diff.txt`) and the Player.log path
(`tools\.runhome\home\AppData\LocalLow\Klei\Oxygen Not Included\Player.log`, the previous run's beside it as Moono keeps it).
`restore -Background` stops and reports; there is nothing of the owner's to put back. `os ... -Background` refuses.

Tests: `probe.ps1 test -Background` compiles against the DLLs deployed in the run home. Tests must not hard-code the owner's
profile: use `Kit.SaveDir` (the running profile's `save_files\ToolkitTest\`), `Kit.StateDir` (ToolkitProbe's state folder),
`Kit.GravitasToolkitConfig` (PLib's path of GravitasToolkit's `config.json`) and `Kit.PlayerLog` (`Application.consoleLogPath`).
Test DLLs need `GenerateAssemblyInfo=true` (Publicizer's `IgnoresAccessChecksTo` attributes are written there; without
them every test fails under CoreCLR with `MethodAccessException`); `TestBuild.csproj` sets it.

Limits:
- It is **Moono, not the original Unity player**: same game code (`--game-tweak none`), different engine (CoreCLR, Moono's
  uGUI/TMP, renderer, input). Logic results carry over; UI layout figures, rendering and timing may not (see
  [moono.md](../documentation/moono.md), known differences). Confirm UI and visual results on the original player in a
  short foreground block.
- Screenshots: Moono has no `ScreenCapture.CaptureScreenshotAsTexture`; ToolkitProbe uses `ScreenCapture.CaptureScreenshot`
  (Moono writes the frame to a PNG a few frames later), then crops and scales. Works minimised and behind other windows;
  none with `-Headless`.
- Input: test DLLs patched late are handled by Moono; test DLLs carry Publicizer's `IgnoresAccessChecksTo` attributes
  (CoreCLR checks access).
- `oscapture.ps1` and `os` input stay foreground-only (they act on the real desktop).
- Moono may show a message box once if several Steam installs of the game exist.

## Foreground mode

Without `-Background` the harness drives the original player in the owner's profile: only in a block the owner grants.

```powershell
.\probe.ps1 start                                   # build+deploy GravitasToolkit and ToolkitProbe, launch, load, wait for ready
.\probe.ps1 send status
.\probe.ps1 test tests\InstantSwitchToggleTest.cs   # compile and run a test in the game; exit code 0 = pass
.\probe.ps1 log                                     # new [GravitasToolkit]/[ToolkitProbe]/[ERROR]/Exception/Assert lines in Player.log
.\probe.ps1 stop                                    # App.Quit, falls back to killing the process
```

`.\probe.ps1 restore` removes `mods\Dev\ToolkitProbe` and its `mods.json` entry (GravitasToolkit stays installed and enabled). `start`
puts it back.

## probe.ps1

| Command | Notes |
|---|---|
| `start [-Save <path>] [-NoBuild] [-KeepDialogs] [-TimeoutSec 300]` | Refuses if the game is running. Builds GravitasToolkit (`-p:Deploy=true`) and ToolkitProbe into `mods\Dev`, adds/repairs both `mods.json` entries (ToolkitProbe is put first so it loads before the other mods), writes the save path to `%TEMP%\ToolkitProbe\autoload.txt` (ToolkitProbe sets `AutoResumeSaveFile` from it at load and deletes it), launches via `steam://rungameid/457140`, polls `status` until `state=colony ready=True`. If the game reset a Dev entry's `enabledForDlc` to `[]` it repairs it and relaunches (up to 3 launches). Stuck at the main menu for 40 s, process exit, or timeout: fails with the relevant Player.log lines. Then closes open modal dialogs (the save always shows the "mod footprint doesn't match" confirm dialog because ToolkitProbe is not in the save) unless `-KeepDialogs`. |
| `send "<command>" [-TimeoutSec n]` | One HTTP command (see below). Query values are URL-encoded by the script, so paths with spaces and `\` are fine. `screenshot` without `path=` writes to `tools\out\shot-HHmmss-fff.png`. Exit code 1 when the reply starts with `ERR`, 2 when there is no reply. |
| `test <file.cs> [Namespace.Type.Method] [arg] [-TimeoutSec 120]` | Compiles the file + `TestKit.cs` + `TestLab.cs` against the game refs, the deployed `GravitasToolkit.dll` and `ToolkitProbe.dll` (all publicized), into `tools\.testbuild\bin\TkTest_<name>_<time>.dll`, then `run`s it. Default type: the file's first `public static class` (with its namespace), method `Run`. Prints the reply; exit code 0 if it contains `RESULT PASS`, 1 on `RESULT FAIL`/`EXCEPTION`/`TIMEOUT`/`ERR`/build failure. Timeout max 320 s. |
| `log [-Since <text>] [-All]` | Player.log lines matching `[GravitasToolkit]`, `[ToolkitProbe]`, `[ERROR]`, `Exception`, `Assert`. Default: only lines added since the previous `log` call (position kept in `.state\log.pos`, reset by `start`). `-Since` prints from the last line containing the text (pair with `send "mark?text=..."`). |
| `start -WithoutGravitasToolkit [-Save <path>]` | Launches with GravitasToolkit's Dev entry disabled for this launch (its `enabledForDlc` emptied; the next plain `start` re-enables it, byte for byte). For "a colony made with the mod loads without it". Tests (`probe.ps1 test`) that reference GravitasToolkit cannot run then; tests that reference none of its types can. |
| `start -Background -ExtraMods <csproj>[,<csproj>]` | Also builds, deploys and enables other mods of ours (a separate repository's project; its file name is the mod's staticID and assembly name) in the run home. Remembered in the run home's state for the session: `test` then compiles against those DLLs, publicized like GravitasToolkit. A plain `start` enables none. |
| `start -MainMenu [-NoBuild]` | Same build/deploy/launch, but no save is loaded: ready once the main menu has answered for 6 s (for the Mods screen and the PLib options dialog: `send "ui/click?x=195&y=724"` opens MODS at 2560x1440). A main-menu "Resume game" click (`os click 195 243`) then loads the save the game last loaded, which is a ToolkitTest copy after any harness session. |
| `os wheel X Y [-Notches -3]` | Real mouse wheel at game pixel X,Y (negative = scroll down). For scroll views; the first notches right after the window takes focus may go to the camera. |
| `os drag X Y -To "X2,Y2" [-Mods alt] [-Button right]` | Real button drag from X,Y to X2,Y2 in 12 steps with the modifiers held throughout (e.g. DraggableUI's ALT+drag). |
| `os focus` / `os click X Y [-Mods shift,ctrl,alt] [-Button right]` / `os move X Y` / `os key K [-Mods ...]` | Real OS input (focuses the game window first; steals focus from whatever the user is doing). X/Y are game pixels, top-left origin. `K`: a letter, `F1`..`F12`, `escape`/`enter`/`space`/`tab`, or a VK code. Use only when the in-process route cannot do it. |
| `stop` | `quit` over HTTP, waits up to 30 s, then closes the window, then kills. |
| `restore` | Stops the game if needed, removes the ToolkitProbe entry and folder. |

## HTTP commands

`GET http://127.0.0.1:8770/<command>?k=v` (loopback only, replies `text/plain`; 8771 in background mode). `send help`
prints this list. **Screen coordinates everywhere are full-resolution game pixels with the origin at the top-left** (same
as a full-size screenshot; the game runs at 2560x1440). Commands that need a colony fail with `ERR ... no colony loaded`.

| Command | What |
|---|---|
| `status` | `state=main_menu|loading|colony ready=True/False`, frame, fps, focused, screen size; in a colony: paused, speed, cycle, game time, active world, overlay, camera, autosave/sleep settings, selected object; open dialogs; Player.log counters (`gravitastoolkit_lines`, `gravitastoolkit_warnings`, `errors`, `exceptions`, `asserts` since game start); virtual-input state |
| `pause`, `unpause`, `speed?v=1..3` | `unpause` unwinds the game's pause counter (up to 16) |
| `dialogs`, `dialogs/close` | Lists / closes shown `KModalScreen`s and the crash screen. Hidden-but-active screens (ResearchScreen etc.) are ignored. The open ManagementMenu screen (Skills, Research...) is closed with `ManagementMenu.CloseAll` (deactivating it destroys it and breaks later screens) |
| `quit` | `App.Quit()`; a running colony is paused first and quit 3 frames later, as the game's pause menu does (leaving an unpaused colony stalls for seconds under Moono) |
| `mark?text=` | Writes `[ToolkitProbe] MARK <text>` to Player.log |
| `screenshot?path=&maxw=1600&x=&y=&w=&h=` | PNG of the rendered frame including all UI. Optional crop (full-res px), then area-average downscale to `maxw` (0 = none). The reply gives the mapping back to screen px |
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

- `Report r = new Report("Name", output)`: `r.Check(cond, "what", detail)`, `r.Equal(expected, actual, "what")`
  (prints `got X, want Y`), `r.AtLeast(min, actual, "what")`, `r.AtMost(max, actual, "what")`, `r.Near(want, actual, tolerance, "what")`,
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
  them with `SetConnections` by hand: that breaks the conduit flow graph (exception in `ConduitFlow.BuildNetworkTask`).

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

Works while the game window is unfocused or covered (captured inside the game). Under Moono it also works minimised; on
the original player a minimised window is untested (Unity may stop rendering then).

## OS-level screen capture (`oscapture.ps1`)

Unity screenshots cannot see native windows (the GravitasToolkit loading overlay is a Win32 window on its own thread, drawn
while the game's main thread is blocked and the HTTP server cannot answer). `.\oscapture.ps1 -Count 90 -IntervalMs 1000
-Out out\os [-MaxW 1280] [-X -Y -W -H]` copies the screen at the game window's client area (`CopyFromScreen`, DPI aware,
handle looked up every shot because it changes during start-up). Run it in the background before `start` or before a
`Resume game` click. It captures whatever is on top: keep the game in front (`os focus`), or the shots show your
terminal and the overlay hides itself (it does while another process is in the foreground). During a load the
foreground window is not the game's main handle (Windows' ghost window), so the `fg=` column reads False then.
Verified: overlay text, bar, Duplicant and toys captured; real `mouse_event` drags grabbed and threw the Duplicant.

## Test files

Every test file documents its steps in its header comment. Per feature: the Tests column of
[features.md](../documentation/features.md); cross-cutting tests: [testing.md](../documentation/testing.md#test-list).
Groups worth knowing:

- **Batch labs** `B6Test.cs` - `B15Test.cs`: each carves a sealed lab into the loaded colony (corridor and rooms,
  backwalls, power) and drives several features through steps such as `es:*`, `mr:*`, `rw:*`, `gym:*`; `B*NoMod.cs`
  inspect the same saved lab in a `-WithoutGravitasToolkit` launch; `B10Dump.cs` writes a sorted dump for the all-off
  vs no-mod diff. `ToolkitTests.TestLab.Load <name>` (game paused first) loads another ToolkitTest
  save in the same session (`LoadScreen.DoLoad`, about 5-15 s instead of a relaunch); `LeftoversTest.Menu` quits to the
  main menu, paused first.
- **Lab helpers**: `Lab1.cs` (`carve:` open air with floor and walls, `powered:<Def>:x,y` with a DevGenerator and a
  dragged wire, `spawn:`, `cam:`, `scan:` temperatures, `cell:`, `tool:clear|select`, `unlock:` all research + discover
  elements), `ToggleHelper.cs` (`Prop=value`: set a GravitasToolkit option at run time, nothing written to disk),
  `SaveAs.cs` (save the colony to a ToolkitTest path).
- **All off**: `AllOff.cs` writes the running profile's GravitasToolkit `config.json` with every toggle off (`delete`
  removes it); `AllOff.Seed` builds the seeded buildings beside the Printing Pod; `ToolkitTests.AllOff.Audit ""` in
  the all-off launch checks nothing of GravitasToolkit is left (restart-required features unpatched, no GravitasToolkit
  component/storage on prefabs, live objects or SaveGame, no GravitasToolkit def, vanilla Deodorizer) and prints patch
  counts; `Audit live` turns the colony-data features on live and checks their components arrive, then off. Run it on
  a colony that never used GravitasToolkit: a save made with features on keeps their data by design.
  `KeepOffTest.cs` checks buildings and orders made with options on survive a restart with them off.
- **New colony and world generation**: `NewColonyUiTest.cs` (every control by method calls), `NewColonyPointerTest.cs`
  (in-process UGUI pointer drags), `ClusterSetupTest.cs`, `ColonyGenTest.cs` (`start:<scenario>`, `wait`,
  `embark:<name>`, `verify`, `verifycode:<code>`, `save:`/`load:`/`menu`, `gameflow` + `verifygame`, `newgame-off`).
  Generation takes about 10 s under Moono, so many fit in one launch.
- **Duplicant customiser**: `DupeModelTest.cs` (model vs the game's tables), `DupeUiTest.cs` (`all` at colony start,
  `podall` at the pod), `DupeLayoutTest.cs`, `DupeSpawnTest.cs`. Reach colony start with `ColonyGenTest menu`,
  `start:plain;wait`.
- **Other**: `UiShots.cs` (leaves windows open for `send screenshot`), `OptionsTextFieldTest.cs`, `PreviewShots.cs`
  (option previews), `OpenItems.cs` (release-checklist items), `PerfMonitorTest.cs` (uses real OS input from inside the
  game process on the original player; foreground block only).
- **Diagnostics** (no assertions): `UiDump.cs` (`name|depth`: UI hierarchy with rects and layout), `UiAt.cs` (`x:y`:
  every UI graphic under a point), `StatusAt.cs` (status items, Operational flags, power), `Comps.cs`, `PatchOverlap.cs`
  (Harmony owners per patched method), `PlibOptionsDiag.cs`, `PoiArtDiag.cs`, `B12Diag.cs` (quit-stall diagnostics),
  `Probe4.cs` and a few more. `StackOverflowProbe.cs` **kills the game** by design (see traps).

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
- `Input.GetMouseButton/Down/Up` are extern on the original player and cannot be patched (`status` shows `unpatchable`).
  Klei's input reads the mouse through `GetKeyDown(KeyCode.Mouse0)` (patched), so in-world clicks, drags and tools work,
  but UGUI's own pointer handling (hover highlights, tooltips on UI, clicking UI with the virtual mouse) does not see
  virtual buttons. Use `ui/click` for UI elements instead (it sends EventSystem pointer events directly and forces
  focus for the call), or drive UGUI pointer drags in-process with `ExecuteEvents` (`NewColonyPointerTest.cs`).
- `Input.GetAxis` (mouse wheel, mouse delta) is not simulated: no virtual zoom by wheel or camera pan by mouse drag; use
  `camera?zoom=`.
- Text entry into input fields is not simulated (set the field's `text` from a test, or `send "set?p=...inputField.text&v=..."`).
- `key?k=K` did not select the Sweep tool although `os key K` did; prefer `os key` for tool hotkeys.
- UGUI hover (tooltips on UI, the build menu's expanded material info) needs the real cursor: `os move X Y`.
- Code that reads `Input.inputString`, `Input.anyKey` or raw Win32 state is not covered.
- Click targets must be on screen and not covered by UI (the game ignores world clicks under UI, like for a player).

**OS-level input (`probe.ps1 os ...`, foreground only).** Focuses the game window (synthetic Alt + `SetForegroundWindow`),
moves the real cursor (`SetCursorPos`, DPI aware) and sends `keybd_event`/`mouse_event`. Verified: `os click X Y -Mods
shift` on a Signal Switch queued the toggle like a player's Shift+click. Caveats: it takes focus and the real mouse from
the user; the game's camera can move (edge scrolling, a human at the controls) between reading a screen position and
clicking, so read the position and click in one go; anything else on the desktop can intercept it.

## Timing (original player, foreground)

- `start`: build+deploy 1-2 s when nothing changed; Steam launch to `ready` 80-112 s with `ToolkitTest.sav` (the game is
  responsive before that; `ready` waits for `Game` to finish loading). Under Moono with `B5_E1_SO.sav`: 18-31 s.
- `test`: first build of a session ~7 s (restore + publicize), then 1-1.5 s; the InstantSwitchToggle test itself takes a few seconds.
- `screenshot`: about a second (full 2560x1440 + downscale, PNG 1-3 MB).
- `stop`: ~5 s (clean `App.Quit`).
- Right after load the game renders slowly for ~20 s (frame counter low, fps 1-30) while the colony settles.

## Known traps

Harness and session:
- Another program or person using the game at the same time moves the camera, opens menus and changes selection or
  pause under you. Check `status` before acting and re-focus the camera right before clicks.
- The save always opens a "mod footprint doesn't match" `ConfirmDialogScreen` (ToolkitProbe is not in it); `start` closes it.
- After a Dev mod's files change the game *may* reset its `enabledForDlc` to `[]`; `start` detects that and relaunches.
- `probe.ps1 start -WithoutGravitasToolkit` leaves GravitasToolkit's `enabledForDlc` empty until the next plain `start`;
  if the session ends there, put `EXPANSION1_ID` back yourself (same regex as `Enable-DevEntry`).
- `start` refuses a `mods.json` re-serialized by PowerShell's `ConvertTo-Json` (`"mods":  [` with two spaces). Normalise
  with `[regex]::Replace($t, '":\s{2,}', '": ')` (content unchanged) and retry.
- The game rewrites the `SaveFilenameKey/` resume entry in `kplayerprefs.yaml` to the loaded test save; the main
  menu's Resume button then points at the test copy.
- GravitasToolkit rewrites its `config.json` during a session (new option defaults, per-save load timings): in a
  foreground session restore it from the copy taken before when the owner's file must stay byte-identical.
- `log` without `-Since` only shows lines since the previous call; `start` resets it. `-Since` matches any line
  containing the text (seed codes contain `D3`, `V7`...): use unique marks.
- PowerShell: `send` exit code 1 on `ERR` replies; check `$LASTEXITCODE` in scripts. Pipe long `probe.ps1 test` output to
  a file (`*> file`): PowerShell cuts long replies short.
- ToolkitProbe's in-process log counters read Player.log (Klei's `Debug.Log/LogWarning` go to stdout, not to Unity's log
  callbacks).

Writing tests:
- Statics of a test class do not survive between `test` calls (each call loads a new assembly); find state again.
- Object ids saved in state files (`b9obj.txt` and the like) by an earlier launch point at other objects in the next one
  (the instance id counter restarts from the save): delete those files before a new launch.
- A lab step must check its origin was found before it builds or teleports anything (a failed search must not fall
  back to cell 0,0), and must reject places near hot biomes; a lab at the top of an asteroid is in a Space zone and
  vents its air unless every cell has a backwall; small sealed rooms run out of oxygen in minutes.
- A test that leaves the virtual mouse placed (`ToolkitProbe.VirtualInput.MoveTo` without `release`) keeps the game's
  cursor locked there; `send input/release` frees it.
- `WaitForSeconds` in a test hangs while the game is paused (scaled time).
- `ui/click` reaches buttons of a menu hidden behind its child dialog (KModalButtonMenu hides itself by scaling to 0):
  clicking the Options menu's DONE while Game Options is open throws NRE in `KModalButtonMenu.Unhide` later. Click by
  `path=` of the dialog you mean.
- `dialogs/close` right after an in-session load can throw NRE in `ResearchScreen.UpdateProgressBars`; retry a few
  seconds later.
- A `BuildTool` activated from test code (not through the build menu) throws NRE in `BuildTool.PostProcessBuild` for each
  non-instant placement (`PlanScreen` priority lookup); the construction site is placed first. These are harness
  artefacts, not mod errors. Switch it off with `PlayerController.Instance.ActivateTool(SelectTool.Instance)` (NRE every
  mouse move otherwise).
- After painting cells or changing a tube access's charge while paused, `Navigator.CanReach` stays stale until the game
  runs a moment; run a second or two before `reach:`/`goto:`.
- An `os click` on a text field while the game window is not focused may only focus the window; the keys typed next then
  reach the game's hotkeys. Click twice, or `os focus` first.
- An EmoteChore is only taken when a walk ends (force one mid-walk with `ChoreDriver.SetChore`). A Duplicant in the same
  room as a remote-work target works it himself (seal the operator in). Pick a non-Bionic Duplicant for delivery tests.
- `ready_for_s` does not reset on an in-session load.

Game behaviour that bites tests:
- **Never quit or load from a test while the game runs unpaused**: a saved object whose `Object.Destroy` is still pending
  (an ore chunk absorbed in `Game.Update`) is destroyed after `App.LoadScene`, skips OnCleanUp and stalls the game in
  "loading" for good. Pause first, or go through the pause menu (`ui/click?text=Main Menu`, then `QUIT WITHOUT SAVING`).
- New colonies save where `SaveLoader.GetActiveSaveFilePath()` points, a few seconds after Embark: the Duplicant screen's
  colony name sets it to `save_files\<name>` or, with cloud saves on, `cloud_save_files\<steam id>\<name>`.
  `ColonyGenTest embark:<name>` sets it to `ToolkitTest\<name>.sav` right before Embark. Saves a test colony writes also
  go into its `RetiredColonies\<name>`.
- Base game in a foreground run: `kplayerprefs.yaml` `EXPANSION1_ID.ENABLED: 0` with the game stopped, and add `""` to
  the `enabledForDlc` of the GravitasToolkit and ToolkitProbe entries only. Put both back afterwards (background: `-BaseGame`).
- Loading a save written by a test with `SaveLoader.Save` shortly after a load can log an [ERROR], after which the game's
  crash handler may disable a mod in `mods.json`: check `mods.json` after any foreground session that loads a
  test-written save.
- POI template objects only spawn when their cells are revealed (reveal first); a filter set on a just-spawned bin loses
  undiscovered elements; clearing a bin's filter drops its contents.
- Instant-built "plastic" buildings default to Solid Visco-Gel and melt at once (use Polypropylene).
- `Assignable.Assign` of a booster silently fails unless the Bionic is on the same world and has a free slot (or is
  selected).
- **Conveyor Loaders (and Receptacles) are automation-only by default** (`Automatable.automationOnly = true`, the
  "Allow Manual Use" box unticked): Duplicants never supply a spawned loader or take from a spawned receptacle; only
  Auto-Sweepers do. Call `GetComponent<Automatable>().SetAutomationOnly(false)` (then
  `filteredStorage.FilterChanged()`) for a Duplicant delivery test.
- A Conveyor Receptacle merges arriving packets into one stack: to drain at a fixed rate, `Take(20f)` from it.
- Food chilled in a fridge counts as refrigerated after it leaves.
- DrywallHidesPipes hides rails/pipes behind drywall; a lab with drywall everywhere shows no rail in screenshots: set
  `DrywallHidesPipes=false` at run time for pictures.
- An object spawned and saved in the same frame is not in the save (it joins the save manager's lists in OnSpawn);
  turning a live feature on in a session puts its component on the prefabs until the restart, so "kept on load" must be
  checked after a restart, not by an in-session load.
- Turn vsync off for timing measurements.

Native crashes:
- A caught `StackOverflowException` is not survivable in this game: the process dies natively a moment later (access
  violation in ntdll.dll, no Unity crash folder, Player.log just stops), before Player.log shows anything. Unbounded
  recursion anywhere on the main thread (a patch that re-enters itself, a helper that calls itself) looks like a native
  crash, not an exception.
- Crash dumps: Windows writes a minidump of every game crash to `%LOCALAPPDATA%\CrashDumps` when the WER `LocalDumps` key
  is set. Read them with `cdb -z <dmp> -c ".ecxr;.exr -1;kn 30;q"` (cdb from the `Microsoft.WinDbg` winget package);
  JIT-compiled managed frames show as bare addresses, native ones (UnityPlayer, mono, ntdll) get names from the Microsoft
  symbol server.
