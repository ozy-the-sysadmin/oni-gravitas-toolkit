# Moono

Moono (oni-moono) is a replacement engine for Oxygen Not Included: it runs the game's own code (Assembly-CSharp, mods,
Harmony) on CoreCLR with its own Unity API layer, uGUI/TextMeshPro, input and renderer. The tests use its released player (a private fork was used until 2026-11-25 and is retired).
For this mod it is a test bench, nothing more: Gravitas Toolkit targets the original game and never depends on Moono.

Why we test under it: it can run a game that never takes the focus and writes nothing outside a folder we choose, so
tests run while the owner uses the PC.

## How we use it

`dotnet oniprobe <action>` (see [testing.md](testing.md)) starts the installed player: the newest
`%LOCALAPPDATA%\oni-moono\versioned\player\<version>\OniMoono.exe` (the Steam Workshop install), started directly and
not through the launcher beside it, so one process in one folder is tracked; if there is none,
`%LOCALAPPDATA%\oni-moono\player\OniMoono.exe`. Override with `--moono`. Moono finds the Steam install itself and
starts Steam silently if needed.

Options passed (from `oniprobe`):

| Option | Why |
|---|---|
| `--run-home <.oniprobe/<instance>/home>` | Documents, LocalAppData, LocalLow and PlayerPrefs go into the run home: the owner's profile is never written |
| `--no-focus` | Open the window without taking the focus |
| `--game-tweak none` | The game's own code only, none of Moono's tweaks (default; `-GameTweak` changes it) |
| `--splash none`, `--crash-dialog off`, `--no-tweaks-menu` | No dialogs that wait for a human |
| `--log-paths full` | Full paths in the log |
| `-screen-width 2560 -screen-height 1440 -window-mode borderless` | `-Width`, `-Height`, `-WindowMode` |
| `--renderer vulkan` | Explicit: a killed start-up can leave a silent fallback to OpenGL. Replaced by `--headless` with `-Headless` |
| `--max-frame-rate 60` | `-MaxFps 0` for uncapped |
| `--background` | Only with `-LockInput`: desktop input never reaches the window |
| `--vsync-count 0` | Only with `-VSyncOff` |

Extra arguments: `-MoonoArgs @(...)`.

## Known differences from the original player

- Engine: CoreCLR instead of Mono. Logic results carry over; layout figures, rendering and timing may not.
- Access checks: CoreCLR enforces member access, so test DLLs need Publicizer's `IgnoresAccessChecksTo` attributes
  (`GenerateAssemblyInfo=true` in `<toolbox>/harness/tests/TestBuild.csproj`).
- Screenshots: no `ScreenCapture.CaptureScreenshotAsTexture`; only `CaptureScreenshot(path)` (a file a few frames later).
- Input: `Input.GetMouseButton*` are managed code here (patchable), unlike the original player.
- Window: minimised, Moono keeps rendering (~56 fps) but ignores window-size changes; small-window runs need
  `--no-minimize`. A windowed size larger than the work area is maximised (and activated) by Moono; `oniprobe` writes
  `FullScreen: 1` for such sizes.
- `--run-home` redirects `Application.temporaryCachePath` but not .NET's `Path.GetTempPath()`: `%TEMP%` files are
  shared with the owner's.
- Steam installs subscribed Workshop mods into the run home's `mods` folder; the main menu may then show a "MOD EVENTS"
  dialog (`send dialogs/close`).
- Seen only under Moono, to check on the original: a 1-px vertical line from the Blueprints viewer down through the world;
  text fields drawn as plain white boxes before our own field style.
- Look, fonts, tooltips, hover states and real mouse/keyboard behaviour must be confirmed on the original player.

## Version in use and known issues

Whoever updates Moono or finds a new difference keeps this section current. Keep it short and free of machine-specific
paths.

- **Fork retired (2026-11-25)**: the private fork is archived and no longer built. After release v2026.11.24.01 a
  measured check found nothing in it that the release does not do as well or better. Everything here now refers to the
  released player.
- **Player version in use**: release v2026.11.24.01, installed by the Steam Workshop item, which also installs each
  later update the next time Moono starts: the harness then picks up the new version by itself. An older
  v2026.11.20.03 may remain in the `player` folder as the fallback.
- **What v2026.11.24.01 changes for these tests** (from the release's commit messages): loads 5 to 7 s shorter and the menu 2.5 to 3 s sooner (compiled code is optimised sooner); with vertical
  sync forced off outside the game, game time no longer runs faster than real time (it could reach 2x); the DXGI swap
  chain uses the original's settings; a start-up that runs out of video memory falls back to OpenGL next time instead
  of crashing. Expect timings in older test notes to shift after the update.
- **Command-line options**: no change to the ones in the table above. `--background` must always be passed together
  with `--no-focus` in a scripted run: a driver that tries to bring the window forward sends key presses to the owner's foreground
  window.
- **Quitting**: leaving an unpaused colony for the menu or the desktop stalled for several seconds in 3 of 6 scripted
  quits on v2026.11.24.01; the game's own menu pauses first and did not stall (0 of 9). The probe's `quit` command and
  the tests' `menu` steps therefore pause first. Not proven to remove the stall: one clean quit seen so far.
- **Known differences** (additions):
  - Moono reports a 59.95 Hz screen as 59 Hz; the Performance monitor takes the rate from the frames themselves under
    vertical sync.
  - A long frame shows in the same frame's figures under Moono, and one frame late on the original player.
  - `QualitySettings.vSyncCount` can be decided by Moono's launch option or its settings; the Performance monitor then
    shows Moono's value.
  - Rows stay blank while a list scrolls when the list's content has its own `Canvas` (PLib's scroll pane, so our options
    window): Moono does not see the rows as moved and leaves them culled. A bare list shows it without this mod
    (2026-12-22, v2026.12.19.01).
  - Changing the resolution at run time throws in the game's `KCanvasScaler.OnResize` under Moono: one launch per
    resolution.
  - Moono's game tweaks **switch themselves off** when a mod patches a method they guard ("steps aside" in the log, the
    tweak listed "off"). With `--game-tweak none` (the harness default) this cannot be seen: run once with the tweaks on
    after adding a patch on save, load, path-finding, pipe/rail flow, animation or partitioner code. Moono's overlap
    list is only filled when its Tweaks menu is enabled; `--no-tweaks-menu` leaves it empty.
- **Known issues affecting these tests**:
  - `--no-focus` does not always hold while the game loads (the window took the foreground for up to about 10 s in
    several runs); the harness minimises the window.
  - A launch with under about 1 GB of free RAM failed at start-up with an out-of-memory error; check free memory before
    a launch (4 GB is a safe floor).
  - Steam rewrites `steam_autocloud.vdf` in the owner's cloud-save folder at every launch of the original player
    (timestamp only).
- **Engine badge**: the released player has no frame-rate badge of its own. The code that hid this mod's badge behind
  the fork's was removed on 2026-11-25.
- **Moono detection in this mod**: an `OniMoono*` assembly is loaded, or the `Mono.Runtime` type is missing
  (`PerfEnvironment`).
- **Last checked**: 2026-11-25, on v2026.11.24.01 in the background: the performance monitor (badge, window, cost) passed
  6 of 6, 0 errors in the log, the window never took the foreground. That run used `--game-tweak none`; the Colony
  tab's measuring pass and a run with the tweaks on have not been repeated on this version.
