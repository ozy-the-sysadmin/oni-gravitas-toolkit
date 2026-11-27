<#
.SYNOPSIS
  GravitasToolkit in-game test harness driver (developer only). See tools\README.md.

.EXAMPLE
  .\probe.ps1 start                                   # build+deploy GravitasToolkit and ToolkitProbe, launch, load the test save, wait until ready
  .\probe.ps1 start -NoBuild -Save "$env:USERPROFILE\Documents\Klei\OxygenNotIncluded\save_files\ToolkitTest\Other.sav"
  .\probe.ps1 send status
  .\probe.ps1 send "screenshot?maxw=1600"              # PNG lands in tools\out unless path= is given
  .\probe.ps1 send "select?id=LogicSwitch"
  .\probe.ps1 test tests\InstantSwitchToggleTest.cs    # compile one test file and run it in the game
  .\probe.ps1 test tests\MyTest.cs MyTest.Run "some arg" -TimeoutSec 200
  .\probe.ps1 log                                     # new [GravitasToolkit]/[ERROR]/Exception/Assert/[ToolkitProbe] lines since the last call
  .\probe.ps1 log -Since "MARK before-test"
  .\probe.ps1 os click 1280 720 -Mods shift           # OS-level input (focuses the game window; see README)
  .\probe.ps1 stop                                    # quit the game (App.Quit, then kill)
  .\probe.ps1 restore                                 # remove mods\Dev\ToolkitProbe and its mods.json entry

  Background mode (Moono, isolated run home in tools\.runhome, no focus taken, owner's profile never written):
  .\probe.ps1 start -Background                       # refuses if any game process runs; build into the run home, launch, load
  .\probe.ps1 test tests\InstantSwitchToggleTest.cs -Background
  .\probe.ps1 send status -Background ; .\probe.ps1 log -Background
  .\probe.ps1 stop -Background                        # quit, check no game process is left, owner-profile diff, Player.log path
#>
param(
  [Parameter(Mandatory = $true, Position = 0)][ValidateSet('start', 'send', 'test', 'log', 'stop', 'restore', 'os')][string]$Action,
  [Parameter(Position = 1)][string]$Arg1 = '',
  [Parameter(Position = 2)][string]$Arg2 = '',
  [Parameter(Position = 3)][string]$Arg3 = '',
  [string]$Save = '',
  [switch]$NoBuild,
  [switch]$KeepDialogs,
  [switch]$MainMenu,
  [switch]$WithoutGravitasToolkit,
  # Background only: other mods of ours to build, deploy and enable beside GravitasToolkit (paths to their .csproj; the
  # project's file name is the mod's staticID and assembly name). Remembered for later 'test' calls of the session.
  [string[]]$ExtraMods = @(),
  [int]$TimeoutSec = 0,
  [string]$Since = '',
  [switch]$All,
  [string]$Mods = '',
  [string]$Button = 'left',
  [int]$Notches = -3,
  [string]$To = '',
  [int]$Port = 8770,
  # ---- background mode (see README "Background mode") ----
  [switch]$Background,
  [string]$RunHome = '',
  [string]$MoonoExe = '',
  [int]$Width = 2560,
  [int]$Height = 1440,
  [int]$MaxFps = 60,
  [switch]$FreshSaves,
  [switch]$BaseGame,
  [switch]$KeepOnTop,
  [switch]$NoMinimize,   # behind all windows but not minimised (Moono ignores window-size changes while minimised: a 1280x800 run)
  [switch]$LockInput,
  [string]$GameTweak = 'none',
  [switch]$VSyncOff,
  [ValidateSet('borderless', 'windowed', 'exclusive')][string]$WindowMode = 'borderless',
  [string[]]$MoonoArgs = @(),
  [switch]$Headless,
  [ValidateSet('Idle', 'BelowNormal', 'Normal')][string]$Priority = 'BelowNormal'
)
$ErrorActionPreference = 'Stop'
$tools    = $PSScriptRoot
$root     = Split-Path -Parent $tools
$ownerDoc = "$env:USERPROFILE\Documents\Klei\OxygenNotIncluded"
$ownerLL  = "$env:USERPROFILE\AppData\LocalLow\Klei\Oxygen Not Included"
# The owner's test saves. A profile set up before the mod was renamed has them under the old folder name; that folder
# is used (read only, never renamed) while save_files\ToolkitTest does not exist. It is recognised by the FNV-1a 64 hash
# of its lower-case name (as Core\ConfigMigration.cs does for the options folder), so the old name is not written here.
function Get-Fnv64([string]$s) {
  $h = [Numerics.BigInteger]::Parse('14695981039346656037'); $p = [Numerics.BigInteger]::Parse('1099511628211'); $m = [Numerics.BigInteger]::Pow(2, 64)
  foreach ($c in $s.ToCharArray()) { $h = [Numerics.BigInteger]::Remainder([Numerics.BigInteger]::op_ExclusiveOr($h, [Numerics.BigInteger][int]$c) * $p, $m) }
  return $h.ToString('X').TrimStart('0')
}
$ownerTestDir = "$ownerDoc\save_files\ToolkitTest"
if (-not (Test-Path $ownerTestDir) -and (Test-Path "$ownerDoc\save_files")) {
  $old = Get-ChildItem "$ownerDoc\save_files" -Directory | Where-Object { (Get-Fnv64 $_.Name.ToLowerInvariant()) -eq '9A12333B4109E51A' } | Select-Object -First 1
  if ($old) { $ownerTestDir = $old.FullName }
}
# The save loaded when -Save is not given: ToolkitTest.sav if the folder has one, else the cycle-1 Spaced Out colony
# every test folder so far has had (B5_E1_SO.sav), else the newest save in the folder.
function Get-DefaultSave([string]$dir) {
  foreach ($n in 'ToolkitTest.sav', 'B5_E1_SO.sav') { if (Test-Path (Join-Path $dir $n)) { return $n } }
  $newest = Get-ChildItem $dir -Filter '*.sav' -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if ($newest) { return $newest.Name }
  return 'ToolkitTest.sav'
}
if ($Background) {
  # Everything the game writes lives under the run home (Moono's --run-home redirects Documents, LocalAppData and
  # LocalLow there); the owner's profile is only read (test saves, two kplayerprefs values) and snapshotted.
  $bgRoot   = $(if ($RunHome) { [IO.Path]::GetFullPath($RunHome) } else { "$tools\.runhome" })
  $rh       = "$bgRoot\home"
  $doc      = "$rh\Documents\Klei\OxygenNotIncluded"
  $log      = "$rh\AppData\LocalLow\Klei\Oxygen Not Included\Player.log"
  $state    = "$bgRoot\state"
  $probeDir = "$bgRoot\probe"            # ToolkitProbe's OutDir in this mode (autoload.txt, test state files)
  $outDir   = "$tools\out\bg"
  if (-not $PSBoundParameters.ContainsKey('Port')) { $Port = 8771 }   # never answers a foreground probe.ps1 by mistake
  # Default player: the newest version the Workshop item installed under oni-moono\versioned\player\<version>, started
  # directly (versioned\OniMoono.exe is a launcher that stays running beside a child and may update itself; one process
  # in one folder keeps Get-OurBgGames and Stop-Game exact). Else the older oni-moono\player install.
  $moonoExePath = $(if ($MoonoExe) { [IO.Path]::GetFullPath($MoonoExe) } else {
      $newest = Get-ChildItem "$env:LOCALAPPDATA\oni-moono\versioned\player" -Directory -ErrorAction SilentlyContinue |
        Where-Object { ($_.Name -as [version]) -and (Test-Path "$($_.FullName)\OniMoono.exe") } |
        Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
      if ($newest) { "$($newest.FullName)\OniMoono.exe" } else { "$env:LOCALAPPDATA\oni-moono\player\OniMoono.exe" } })
  $moonoDir = Split-Path -Parent $moonoExePath
} else {
  $doc      = $ownerDoc
  $log      = "$ownerLL\Player.log"
  $state    = "$tools\.state"
  $outDir   = "$tools\out"
}
$devDir  = "$doc\mods\Dev"
$mj      = "$doc\mods\mods.json"
$testDir = $(if ($Background) { "$doc\save_files\ToolkitTest" } else { $ownerTestDir })
$dlcKey  = 'EXPANSION1_ID'
$base    = "http://127.0.0.1:$Port"
New-Item -ItemType Directory -Force $state, $outDir | Out-Null

# ---------------------------------------------------------------- HTTP
Add-Type -AssemblyName System.Net.Http
function Encode-Command([string]$cmd) {
  $i = $cmd.IndexOf('?')
  if ($i -lt 0) { return $cmd }
  $parts = foreach ($pair in $cmd.Substring($i + 1).Split('&')) {
    if ($pair -eq '') { continue }
    $eq = $pair.IndexOf('=')
    if ($eq -lt 0) { [Uri]::EscapeDataString($pair) }
    else { [Uri]::EscapeDataString($pair.Substring(0, $eq)) + '=' + [Uri]::EscapeDataString($pair.Substring($eq + 1)) }
  }
  return $cmd.Substring(0, $i) + '?' + ($parts -join '&')
}
# Returns the reply text, or $null when the server cannot be reached / times out.
function Send([string]$cmd, [int]$timeout = 30) {
  $c = New-Object System.Net.Http.HttpClient
  $c.Timeout = [TimeSpan]::FromSeconds($timeout)
  try {
    $t = $c.GetStringAsync("$base/" + (Encode-Command $cmd))
    if ($t.Wait([TimeSpan]::FromSeconds($timeout + 1))) { return $t.Result } else { return $null }
  } catch { return $null } finally { $c.Dispose() }
}

# ---------------------------------------------------------------- mods.json
function Read-ModsJson { [IO.File]::ReadAllText($mj) }
function Write-ModsJson([string]$text) {
  $text | ConvertFrom-Json | Out-Null   # refuse to write invalid JSON
  [IO.File]::WriteAllText($mj, $text)
}
function Get-Entry([string]$id) {
  ((Read-ModsJson) | ConvertFrom-Json).mods | Where-Object { $_.label.distribution_platform -eq 4 -and $_.label.id -eq $id }
}
function Add-DevEntry([string]$id, [string]$title, [string]$staticId) {
  $t = Read-ModsJson
  if ($t -match ('"distribution_platform": 4,\s*"id": "' + [regex]::Escape($id) + '"')) { return }
  # Inserted first, so it loads before the other mods (ToolkitProbe then sees GravitasToolkit's install log lines).
  $entry = "`"mods`": [`n    {`n      `"label`": {`n        `"distribution_platform`": 4,`n        `"id`": `"$id`",`n        `"title`": `"$title`",`n        `"version`": 1`n      },`n      `"status`": 1,`n      `"enabled`": false,`n      `"enabledForDlc`": [`n        `"$dlcKey`"`n      ],`n      `"crash_count`": 0,`n      `"reinstall_path`": null,`n      `"staticID`": `"$staticId`"`n    },"
  $i = $t.IndexOf('"mods": [')
  if ($i -lt 0) { throw "unexpected mods.json layout (no `"mods`": [)" }
  Write-ModsJson ($t.Substring(0, $i) + $entry + $t.Substring($i + 9))
  Write-Host "mods.json: added $id"
}
# The game resets a Dev mod's enabledForDlc to [] when its files changed; put the DLC key back (only for our ids).
function Enable-DevEntry([string]$id) {
  $t = Read-ModsJson
  $rx = [regex]('(?s)("distribution_platform": 4,\s*"id": "' + [regex]::Escape($id) + '",[^{]*?"enabledForDlc": )\[([^\]]*)\]')
  $m = $rx.Match($t)
  if (-not $m.Success) { throw "mods.json has no Dev entry for $id" }
  if ($m.Groups[2].Value -match [regex]::Escape($dlcKey)) { return $false }
  Write-ModsJson ($rx.Replace($t, ('${1}[' + "`n        `"$dlcKey`"`n      ]"), 1))
  Write-Host "mods.json: re-enabled $id (enabledForDlc was [$($m.Groups[2].Value.Trim())])"
  return $true
}
# Disables one of our Dev entries for this launch (enabledForDlc emptied); the next plain start re-enables it.
function Disable-DevEntry([string]$id) {
  $t = Read-ModsJson
  $rx = [regex]('(?s)("distribution_platform": 4,\s*"id": "' + [regex]::Escape($id) + '",[^{]*?"enabledForDlc": )\[([^\]]*)\]')
  if (-not $rx.IsMatch($t)) { throw "mods.json has no Dev entry for $id" }
  Write-ModsJson ($rx.Replace($t, '${1}[]', 1))
  Write-Host "mods.json: disabled $id for this launch"
}
function Remove-DevEntry([string]$id) {
  $t = Read-ModsJson
  $rx = [regex]('(?s)\s*\{\s*"label": \{\s*"distribution_platform": 4,\s*"id": "' + [regex]::Escape($id) + '",.*?"staticID": "[^"]*"\s*\},?')
  if (-not $rx.IsMatch($t)) { return }
  $n = $rx.Replace($t, '', 1)
  $n = [regex]::Replace($n, ',(\s*\])', '$1')   # entry was the last one: drop the dangling comma
  Write-ModsJson $n
  Write-Host "mods.json: removed $id"
}

# ---------------------------------------------------------------- game process
# Every game-like process on this PC (original player, Moono, their restarters), whoever started it.
function Get-AnyGame { @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -match '^(OxygenNotIncluded|OniMoono|OniMoono\.Restarter|Restarter)$' }) }
function Describe-Proc($p) {
  $path = '?'; $start = '?'; $title = ''
  try { $path = $p.Path } catch { }
  try { $start = $p.StartTime.ToString('yyyy-MM-dd HH:mm:ss') } catch { }
  try { $title = $p.MainWindowTitle } catch { }
  "$($p.ProcessName)#$($p.Id) started $start from $path$(if ($title) { " window '$title'" })"
}
# Background mode: only a process started from the Moono player folder after our launch, whose command line names our
# run home, is ours (another agent may run its own OniMoono builds on this PC).
function Get-BgLaunch { if (Test-Path "$state\bg-launch.txt") { [datetime]::FromBinary([long](Get-Content "$state\bg-launch.txt" | Select-Object -First 1)) } else { $null } }
function Test-OurCommandLine([int]$id) {
  try { $c = (Get-CimInstance Win32_Process -Filter "ProcessId=$id" -ErrorAction Stop).CommandLine } catch { return $false }
  return ($c -and $c.IndexOf($rh, [StringComparison]::OrdinalIgnoreCase) -ge 0)
}
function Get-OurBgGames {
  $since = Get-BgLaunch
  if (-not $since) { return @() }
  @(Get-AnyGame | Where-Object {
      $pp = $null; $st = $null
      try { $pp = $_.Path; $st = $_.StartTime } catch { }
      $pp -and $st -and $pp.StartsWith($moonoDir, [StringComparison]::OrdinalIgnoreCase) -and $st -ge $since.AddSeconds(-2) })
}
function Get-Game {
  if ($Background) { return (Get-OurBgGames | Sort-Object { [int]($_.MainWindowHandle -ne [IntPtr]::Zero) } -Descending | Select-Object -First 1) }
  Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue | Select-Object -First 1
}
function Stop-Game {
  $p = Get-Game
  if (-not $p) { return 'not running' }
  $r = Send 'quit' 5
  $wait = $(if ($Background) { 90000 } else { 30000 })   # Moono's quit took up to ~60 s in earlier sessions
  if ($p.WaitForExit($wait)) { return "quit cleanly ($r)" }
  $p.CloseMainWindow() | Out-Null
  if ($p.WaitForExit(10000)) { return 'closed via window close' }
  if ($Background -and -not (Test-OurCommandLine $p.Id)) { return "NOT killed: $(Describe-Proc $p) does not name our run home" }
  $p | Stop-Process -Force; Start-Sleep 2
  return 'killed'
}

# ---------------------------------------------------------------- background mode helpers
if ($Background -and -not ('TkBgWin' -as [type])) {
  Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TkBgWin {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
  public static uint ForegroundPid() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
  // Behind every other window, without activating it or moving the focus (SWP_NOSIZE|SWP_NOMOVE|SWP_NOACTIVATE).
  public static bool SendToBack(IntPtr h) { return SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x13); }
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  // SW_MINIMIZE: Windows activates the next window, which undoes a focus grab without any input. Moono keeps rendering
  // minimised (measured 2026-11-22: 56 fps, screen size kept, in-process screenshots fine).
  public static bool Minimize(IntPtr h) { return ShowWindow(h, 6); }
}
'@
}
function FH([string]$p) { if (Test-Path -LiteralPath $p) { (Get-FileHash -LiteralPath $p).Hash } else { 'ABSENT' } }
function Listing([string]$tag, [string]$dir) {
  if (-not (Test-Path -LiteralPath $dir)) { return @("$tag ($dir absent)") }
  @(Get-ChildItem -LiteralPath $dir -File -Recurse -Force -ErrorAction SilentlyContinue | Sort-Object FullName |
      ForEach-Object { "$tag $($_.FullName.Substring($dir.Length))|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)" })
}
# The owner's profile as far as a GravitasToolkit session could touch it; compared before/after a background session.
function Get-OwnerState {
  $r = @()
  foreach ($f in "$ownerDoc\mods\mods.json", "$ownerDoc\kplayerprefs.yaml", "$ownerDoc\mods\config\GravitasToolkit\config.json") { $r += "FILE $f $(FH $f)" }
  $r += Listing 'CFG' "$ownerDoc\mods\config"
  $r += Listing 'SAVE' "$ownerDoc\save_files"
  $r += Listing 'CLOUD' "$ownerDoc\cloud_save_files"
  $r += Listing 'RC' "$ownerDoc\RetiredColonies"
  $r += Listing 'DEV' "$ownerDoc\mods\Dev"
  $r += Listing 'LL' $ownerLL
  $r += Listing 'TMPPROBE' (Join-Path ([IO.Path]::GetTempPath()) 'ToolkitProbe')
  $r += Listing 'TMPKLEI' (Join-Path ([IO.Path]::GetTempPath()) 'Klei')
  return $r
}
# Extra mods of this session (start -ExtraMods), from the state file: Name (staticID) and Dll.
function Get-ExtraMods {
  $f = "$state\extramods.txt"
  if (-not (Test-Path $f)) { return @() }
  return @(Get-Content $f | Where-Object { $_ -match '\|' } | ForEach-Object { $p = $_.Split('|'); [pscustomobject]@{ Name = $p[0]; Dll = $p[1] } })
}
function Write-BgModsJson {
  # Exactly our two Dev mods (ToolkitProbe first, so it loads before GravitasToolkit). Enabled in both game modes.
  $tkDlc = $(if ($WithoutGravitasToolkit) { '' } else { "`n        `"`",`n        `"$dlcKey`"`n      " })
  $entry = {
    param($id, $title, $static, $dlcs)
    "    {`n      `"label`": {`n        `"distribution_platform`": 4,`n        `"id`": `"$id`",`n        `"title`": `"$title`",`n        `"version`": 1`n      },`n      `"status`": 1,`n      `"enabled`": false,`n      `"enabledForDlc`": [$dlcs],`n      `"crash_count`": 0,`n      `"reinstall_path`": null,`n      `"staticID`": `"$static`"`n    }"
  }
  $t = "{`n  `"version`": 1,`n  `"mods`": [`n" + (& $entry 'ToolkitProbe' 'ToolkitProbe (test harness)' 'ToolkitProbe' "`n        `"`",`n        `"$dlcKey`"`n      ") +
       ",`n" + (& $entry 'GravitasToolkit' 'Gravitas Toolkit' 'GravitasToolkit' $tkDlc)
  foreach ($x in (Get-ExtraMods)) { $t += ",`n" + (& $entry $x.Name $x.Name $x.Name "`n        `"`",`n        `"$dlcKey`"`n      ") }
  $t += "`n  ]`n}"
  Write-ModsJson $t
}
# kplayerprefs.yaml of the run home: no intro video, no patch notes, sound off, window size, game mode.
function Write-BgPlayerPrefs {
  $short = 'intro\Spaced_Out_Intro'; $notes = '9'
  $own = "$ownerDoc\kplayerprefs.yaml"
  if (Test-Path $own) {
    $o = [IO.File]::ReadAllText($own)   # read only
    $m = [regex]::Match($o, '(?m)^\s*PlayShortOnLaunch:\s*(.+?)\s*$'); if ($m.Success) { $short = $m.Groups[1].Value }
    $m = [regex]::Match($o, '(?m)^\s*PatchNotesVersion:\s*(\d+)\s*$'); if ($m.Success) { $notes = $m.Groups[1].Value }
  }
  $so = $(if ($BaseGame) { 0 } else { 1 })
  # A windowed size larger than the work area makes Moono maximise the window when the game applies its resolution at
  # boot (GlfwPlatform.SetResolution -> ShowWindow(SW_MAXIMIZE)), which restores and activates it: a ~3 s
  # focus grab while loading. Such sizes run as a fullscreen window instead (moved without
  # activation); sizes that fit stay windowed.
  Add-Type -AssemblyName System.Windows.Forms
  $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
  $fs = $(if ($Width -ge $wa.Width -or $Height -ge $wa.Height - 40) { 1 } else { 0 })
  $y = "strings:`n  PlayShortOnLaunch: $short`nints:`n  EXPANSION1_ID.ENABLED: $so`n  PatchNotesVersion: $notes`n  ResolutionWidth: $Width`n  ResolutionHeight: $Height`n  FullScreen: $fs`n  LoadScreenCloudTutorialTimes: 5`n  MuteOnFocusLost: 1`nfloats:`n  Volume_Master: 0`n  Volume_SFX: 0`n  Volume_Music: 0`n  Volume_Ambience: 0`n  Volume_UI: 0`n"
  [IO.File]::WriteAllText("$doc\kplayerprefs.yaml", $y)
}
function Report-BgEnd {
  $left = Get-AnyGame
  if ($left.Count) { Write-Host "WARNING game processes still running:"; $left | ForEach-Object { Write-Host "  $(Describe-Proc $_)" } }
  else { Write-Host 'no game process left' }
  if (Test-Path "$state\owner-before.txt") {
    $c = @(Compare-Object (Get-Content "$state\owner-before.txt") (Get-OwnerState) | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" })
    Write-Host "owner profile before/after this session: $($c.Count) difference(s)$(if ($c.Count) { ' (if the owner played meanwhile, they may be his)' })"
    $c | Select-Object -First 20 | ForEach-Object { Write-Host "  $_" }
    $c | Set-Content "$state\owner-diff.txt" -Encoding utf8
  }
  if (Test-Path $log) {
    $e = @(Select-String -Path $log -Pattern 'Exception|\[ERROR\]|access violation' -ErrorAction SilentlyContinue)
    Write-Host "Player.log: $log ($((Get-Item $log).Length) B, $($e.Count) error/exception lines)"
  } else { Write-Host "Player.log not found at $log" }
}
function Show-LogTail([datetime]$after) {
  if (-not (Test-Path $log)) { Write-Host 'Player.log missing'; return }
  Write-Host '--- relevant Player.log lines ---'
  Select-String -Path $log -Pattern '\[ToolkitProbe\]|\[GravitasToolkit\].*(warn|fail|broken|error)|\[ERROR\]|Exception|Failed to load mod|crash|restart' |
    Select-Object -Last 40 | ForEach-Object { $_.Line }
}

# ---------------------------------------------------------------- log
function Read-NewLog([long]$from) {
  $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite')
  try {
    if ($from -gt $fs.Length) { $from = 0 }
    $fs.Seek($from, 'Begin') | Out-Null
    $sr = New-Object IO.StreamReader($fs)
    $text = $sr.ReadToEnd()
    return @{ text = $text; end = $fs.Length }
  } finally { $fs.Dispose() }
}
$logRx = '\[GravitasToolkit\]|\[ToolkitProbe\]|\[ERROR\]|Exception|Assert'

switch ($Action) {
  'send' {
    if (-not $Arg1) { throw 'usage: probe.ps1 send "<command>"' }
    $cmd = $Arg1
    if ($cmd -match '^screenshot' -and $cmd -notmatch '[?&]path=') {
      $p = "$outDir\shot-$(Get-Date -Format 'HHmmss-fff').png"
      if ($cmd.Contains('?')) { $cmd += "&path=$p" } else { $cmd += "?path=$p" }
    }
    $to = $TimeoutSec; if ($to -le 0) { $to = 60; if ($cmd -match '^(run|input|click|key|hover)') { $to = 330 } }
    $r = Send $cmd $to
    if ($null -eq $r) {
      if (-not (Get-Game)) { Write-Host 'ERR game is not running'; exit 2 }
      Write-Host "ERR no reply from $base within $to s (harness not loaded, or the main thread is busy)"; exit 2
    }
    $r
    if ($r -match '^ERR') { exit 1 }
    break
  }

  'start' {
    if ($Background) {
      # ---- background start: Moono, --no-focus, isolated run home; the owner's profile is never written ----
      $others = Get-AnyGame
      if ($others.Count) {
        Write-Host 'refusing: a game process is already running (the owner or another agent); nothing was started or changed:'
        $others | ForEach-Object { Write-Host "  $(Describe-Proc $_)" }
        exit 3
      }
      if (-not (Test-Path $moonoExePath)) { throw "Moono player not found: $moonoExePath (install it with oni-moono's setup, or pass -MoonoExe)" }
      $saveName = $(if ($Save) { [IO.Path]::GetFileName($Save) } else { '' })
      if ($Save -and [IO.Path]::IsPathRooted($Save)) {
        $full = [IO.Path]::GetFullPath($Save)
        if (-not ($full.StartsWith($ownerTestDir + '\', [StringComparison]::OrdinalIgnoreCase) -or $full.StartsWith($testDir + '\', [StringComparison]::OrdinalIgnoreCase))) {
          throw "refusing: only ToolkitTest saves may be loaded (got $full)"
        }
      }
      $t0 = Get-Date
      New-Item -ItemType Directory -Force $rh, $devDir, $testDir, $probeDir | Out-Null
      Get-OwnerState | Set-Content "$state\owner-before.txt" -Encoding utf8
      # Test saves: copies of the owner's test save folder only (read from there, never written). Saves a test wrote in the
      # run home stay unless -FreshSaves (mirror).
      if (Test-Path $ownerTestDir) {
        $rcArgs = @($ownerTestDir, $testDir, '/E', '/R:1', '/W:1', '/NFL', '/NDL', '/NJH', '/NJS'); if ($FreshSaves) { $rcArgs[2] = '/MIR' }
        robocopy @rcArgs | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "copying the test saves failed (robocopy $LASTEXITCODE)" }
      }
      if (-not $saveName) { $saveName = Get-DefaultSave $testDir }
      $savePath = Join-Path $testDir $saveName
      if (-not $MainMenu -and -not (Test-Path $savePath)) { throw "save not found in the run home: $savePath" }
      if (-not $NoBuild) {
        dotnet build "$root\src\GravitasToolkit\GravitasToolkit.csproj" -c Release -nologo -v q -p:Deploy=true "-p:OniUserDir=$doc" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'GravitasToolkit build failed' }
        dotnet build "$tools\ToolkitProbe\ToolkitProbe.csproj" -c Release -nologo -v q -p:Deploy=true "-p:OniUserDir=$doc" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'ToolkitProbe build failed' }
        Write-Host ("built and deployed into the run home in {0:F0} s" -f ((Get-Date) - $t0).TotalSeconds)
      }
      $extraLines = @()
      foreach ($proj in $ExtraMods) {
        $projPath = (Resolve-Path $proj).Path
        $name = [IO.Path]::GetFileNameWithoutExtension($projPath)
        if (-not $NoBuild) {
          dotnet build $projPath -c Release -nologo -v q -p:Deploy=true "-p:OniUserDir=$doc" | Out-Host
          if ($LASTEXITCODE -ne 0) { throw "$name build failed" }
        }
        if (-not (Test-Path "$devDir\$name\$name.dll")) { throw "$devDir\$name\$name.dll missing (run without -NoBuild)" }
        $extraLines += "$name|$devDir\$name\$name.dll"
      }
      Set-Content "$state\extramods.txt" $extraLines -Encoding utf8
      foreach ($m in 'GravitasToolkit', 'ToolkitProbe') { if (-not (Test-Path "$devDir\$m\$m.dll")) { throw "$devDir\$m\$m.dll missing (run without -NoBuild)" } }
      Write-BgModsJson
      Write-BgPlayerPrefs
      # The marker ToolkitProbe looks for in the game's user folder: only ever written inside the run home.
      $marker = "state=$probeDir`nport=$Port`n"
      if (-not (Test-Path "$doc\toolkitprobe-background.cfg") -or [IO.File]::ReadAllText("$doc\toolkitprobe-background.cfg") -ne $marker) { [IO.File]::WriteAllText("$doc\toolkitprobe-background.cfg", $marker) }
      '0' | Set-Content "$state\log.pos"
      $mArgs = @('--run-home', $rh, '--no-focus', '--splash', 'none', '--log-paths', 'full', '--crash-dialog', 'off',
        '--no-tweaks-menu', '-screen-width', "$Width", '-screen-height', "$Height", '-window-mode', $WindowMode)
      if ($Headless) { $mArgs += '--headless' } else { $mArgs += @('--renderer', 'vulkan') }
      if ($MaxFps -gt 0) { $mArgs += @('--max-frame-rate', "$MaxFps") }
      if ($LockInput) { $mArgs += '--background' }
      if ($GameTweak -ne 'default') { $mArgs += @('--game-tweak', $GameTweak) }
      if ($VSyncOff) { $mArgs += @('--vsync-count', '0') }
      if ($MoonoArgs.Count) { $mArgs += $MoonoArgs }
      $argStr = ($mArgs | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' '
      $ready = $false; $reply = ''; $launch = Get-Date
      for ($attempt = 1; $attempt -le 3 -and -not $ready; $attempt++) {
        if ($MainMenu) { Remove-Item "$probeDir\autoload.txt" -Force -ErrorAction SilentlyContinue }
        else { [IO.File]::WriteAllText("$probeDir\autoload.txt", $savePath.Replace('\', '/')) }
        $fgBefore = [TkBgWin]::ForegroundPid()
        $launch = Get-Date
        (Get-Date).ToBinary() | Set-Content "$state\bg-launch.txt"
        Write-Host "attempt ${attempt}: $moonoExePath $argStr"
        # Started through WMI, not as our child: Windows lets a process take the foreground when the foreground process
        # (our terminal) started it, and --no-focus alone did not hold while loading (sessions 1 and 2). A process whose
        # creator is WmiPrvSE has no such right, so any activation becomes a taskbar flash. SW_SHOWMINNOACTIVE as well.
        $launched = $false
        try {
          $si = New-CimInstance -ClassName Win32_ProcessStartup -ClientOnly -Property @{ ShowWindow = [uint16]7 }
          $cr = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{
            CommandLine = "`"$moonoExePath`" $argStr"; CurrentDirectory = $moonoDir; ProcessStartupInformation = $si }
          if ($cr.ReturnValue -eq 0) { $launched = $true; Write-Host "started through WMI (no foreground right), pid $($cr.ProcessId)" }
          else { Write-Host "WMI start failed ($($cr.ReturnValue)); falling back to Start-Process" }
        } catch { Write-Host "WMI start failed ($($_.Exception.Message)); falling back to Start-Process" }
        if (-not $launched) { Start-Process $moonoExePath -ArgumentList $argStr -WorkingDirectory $moonoDir | Out-Null }
        $limit = $TimeoutSec; if ($limit -le 0) { $limit = 420 }
        $deadline = $launch.AddSeconds($limit); $restart = $false; $menuSince = $null; $seenProc = $false
        $backed = @{}; $fgN = 0; $fgGame = 0
        while ((Get-Date) -lt $deadline) {
          # Window checks every 250 ms (status every 3 s): a new window is sent back and minimised at once, and a window
          # found in front is minimised again (Windows then activates the next one).
          for ($tick = 0; $tick -lt 12; $tick++) {
            Start-Sleep -Milliseconds 250
            $ps = Get-OurBgGames
            if ($ps.Count) { $seenProc = $true }
            elseif ($seenProc -or ((Get-Date) - $launch).TotalSeconds -gt 90) { Write-Host 'game process exited / never started'; Show-LogTail $launch; throw 'game exited before the colony was ready' }
            $fp = [TkBgWin]::ForegroundPid(); $front = [bool]($ps | Where-Object { $_.Id -eq $fp })
            $fgN++; if ($front) { $fgGame++ }
            foreach ($p in $ps) {
              try { if ($p.PriorityClass -ne $Priority) { $p.PriorityClass = $Priority } } catch { }
              $h = $p.MainWindowHandle
              if ($KeepOnTop -or $h -eq [IntPtr]::Zero) { continue }
              if (-not $backed.ContainsKey("$h")) { $backed["$h"] = [TkBgWin]::SendToBack($h); if (-not $NoMinimize) { [TkBgWin]::Minimize($h) | Out-Null } }
              elseif ($front -and $p.Id -eq $fp) { if ($NoMinimize) { [TkBgWin]::SendToBack($h) | Out-Null } else { [TkBgWin]::Minimize($h) | Out-Null } }
            }
          }
          $reply = Send 'status' 3
          if ($reply) {
            if ($reply -match 'state=colony ready=True') { $ready = $true; break }
            if ($reply -match 'state=main_menu') {
              if ($MainMenu) { if (-not $menuSince) { $menuSince = Get-Date } elseif (((Get-Date) - $menuSince).TotalSeconds -ge 6) { $ready = $true; break }; continue }
              if (-not $menuSince) { $menuSince = Get-Date }
              elseif (((Get-Date) - $menuSince).TotalSeconds -gt 60) {
                Write-Host "stuck at the main menu (auto-load did not happen):`n$reply"; Show-LogTail $launch
                throw 'colony did not load; game left running at the main menu (use probe.ps1 stop -Background)'
              }
            }
            continue
          }
          if (((Get-Date) - $launch).TotalSeconds -gt 40) {
            $need = $(if ($BaseGame) { '' } else { $dlcKey })
            $ours = @('ToolkitProbe'); if (-not $WithoutGravitasToolkit) { $ours += 'GravitasToolkit' }
            $ours += @(Get-ExtraMods | ForEach-Object { $_.Name })
            $reset = $ours | Where-Object { $e = Get-Entry $_; -not $e -or -not (@($e.enabledForDlc) -contains $need) }
            if ($reset) { Write-Host "game reset enabledForDlc of: $($reset -join ', '); restarting"; $restart = $true; break }
          }
        }
        if ($ready) { break }
        if (-not $restart) {
          Write-Host "not ready after $limit s. Last status:`n$reply"; Show-LogTail $launch
          throw 'colony not ready in time; game left running (use probe.ps1 stop -Background)'
        }
        Write-Host (Stop-Game)
        Write-BgModsJson
      }
      if (-not $ready) { throw 'gave up after 3 launches' }
      if (-not $KeepOnTop) {
        # --no-focus did not always hold (launch 2 of session 1: the window took the foreground while loading).
        foreach ($p in Get-OurBgGames) { if ($p.MainWindowHandle -ne [IntPtr]::Zero) { if ($NoMinimize) { [TkBgWin]::SendToBack($p.MainWindowHandle) | Out-Null } else { [TkBgWin]::Minimize($p.MainWindowHandle) | Out-Null } } }
        Start-Sleep -Milliseconds 500
        $fp = [TkBgWin]::ForegroundPid()
        Write-Host ("window minimised; foreground now pid {0}{1}" -f $fp, $(if (Get-OurBgGames | Where-Object { $_.Id -eq $fp }) { ' (STILL THE GAME)' } else { '' }))
      }
      Write-Host ("{2} ready {0:F0} s after launch ({1:F0} s including build); foreground was the game's in {3} of {4} checks (pid in front before launch: {5}); windows sent to the back: {6}" -f `
          ((Get-Date) - $launch).TotalSeconds, ((Get-Date) - $t0).TotalSeconds, $(if ($MainMenu) { 'main menu' } else { 'colony' }), $fgGame, $fgN, $fgBefore, $backed.Count)
      if (-not $KeepDialogs -and $reply -notmatch 'dialogs: none') { Write-Host (Send 'dialogs/close' 10) }
      Send 'status' 10
      break
    }
    if (Get-Game) { throw 'ONI is already running; run "probe.ps1 stop" first.' }
    if (-not $Save) { $Save = Join-Path $testDir (Get-DefaultSave $testDir) }
    $Save = [IO.Path]::GetFullPath($Save)
    if (-not $Save.StartsWith($testDir + '\', [StringComparison]::OrdinalIgnoreCase)) { throw "refusing: only saves under $testDir may be loaded (got $Save)" }
    if (-not (Test-Path $Save)) { throw "save not found: $Save" }
    $t0 = Get-Date
    if (-not $NoBuild) {
      dotnet build "$root\src\GravitasToolkit\GravitasToolkit.csproj" -c Release -nologo -v q -p:Deploy=true | Out-Host
      if ($LASTEXITCODE -ne 0) { throw 'GravitasToolkit build failed' }
      dotnet build "$tools\ToolkitProbe\ToolkitProbe.csproj" -c Release -nologo -v q -p:Deploy=true | Out-Host
      if ($LASTEXITCODE -ne 0) { throw 'ToolkitProbe build failed' }
      Write-Host ("built and deployed in {0:F0} s" -f ((Get-Date) - $t0).TotalSeconds)
    }
    foreach ($m in 'GravitasToolkit', 'ToolkitProbe') { if (-not (Test-Path "$devDir\$m\$m.dll")) { throw "$devDir\$m\$m.dll missing (run without -NoBuild)" } }
    if (-not (Get-Entry 'GravitasToolkit')) { Add-DevEntry 'GravitasToolkit' 'Gravitas Toolkit' 'GravitasToolkit' }
    Add-DevEntry 'ToolkitProbe' 'ToolkitProbe (test harness)' 'ToolkitProbe'
    if ($WithoutGravitasToolkit) { Disable-DevEntry 'GravitasToolkit' } else { Enable-DevEntry 'GravitasToolkit' | Out-Null }
    Enable-DevEntry 'ToolkitProbe' | Out-Null
    $ours = @('ToolkitProbe'); if (-not $WithoutGravitasToolkit) { $ours = @('GravitasToolkit', 'ToolkitProbe') }
    $autoDir = Join-Path ([IO.Path]::GetTempPath()) 'ToolkitProbe'
    New-Item -ItemType Directory -Force $autoDir | Out-Null
    '0' | Set-Content "$state\log.pos"
    $ready = $false; $reply = ''
    for ($attempt = 1; $attempt -le 3 -and -not $ready; $attempt++) {
      if ($MainMenu) { Remove-Item "$autoDir\autoload.txt" -Force -ErrorAction SilentlyContinue }
      else { [IO.File]::WriteAllText("$autoDir\autoload.txt", $Save.Replace('\', '/')) }
      $launch = Get-Date
      Start-Process 'steam://rungameid/457140'
      Write-Host "attempt ${attempt}: launched via Steam, waiting for the colony..."
      $limit = $TimeoutSec; if ($limit -le 0) { $limit = 300 }
      $deadline = $launch.AddSeconds($limit); $restart = $false; $menuSince = $null; $seenProc = $false
      while ((Get-Date) -lt $deadline) {
        Start-Sleep 3
        $p = Get-Game
        if ($p) { $seenProc = $true }
        elseif ($seenProc -or ((Get-Date) - $launch).TotalSeconds -gt 60) { Write-Host 'game process exited / never started'; Show-LogTail $launch; throw 'game exited before the colony was ready' }
        $reply = Send 'status' 3
        if ($reply) {
          if ($reply -match 'state=colony ready=True') { $ready = $true; break }
          if ($reply -match 'state=main_menu') {
            # -MainMenu: ready once the menu has answered for a few seconds (mods loaded, menu built).
            if ($MainMenu) { if (-not $menuSince) { $menuSince = Get-Date } elseif (((Get-Date) - $menuSince).TotalSeconds -ge 6) { $ready = $true; break }; continue }
            if (-not $menuSince) { $menuSince = Get-Date }
            elseif (((Get-Date) - $menuSince).TotalSeconds -gt 40) {
              Write-Host "stuck at the main menu (auto-load did not happen):`n$reply"; Show-LogTail $launch
              throw 'colony did not load; game left running at the main menu (use probe.ps1 stop)'
            }
          }
          continue
        }
        # No server yet. If the game reset a Dev mod's entry (files changed), ToolkitProbe/GravitasToolkit will not load this run.
        if (((Get-Date) - $launch).TotalSeconds -gt 25) {
          $reset = $ours | Where-Object { $e = Get-Entry $_; -not ($e.enabledForDlc -contains $dlcKey) }
          if ($reset) { Write-Host "game reset enabledForDlc of: $($reset -join ', '); restarting"; $restart = $true; break }
        }
      }
      if ($ready) { break }
      if (-not $restart) {
        Write-Host "not ready after $limit s. Last status:`n$reply"; Show-LogTail $launch
        throw 'colony not ready in time; game left running (use probe.ps1 stop)'
      }
      Write-Host (Stop-Game)
      foreach ($m in $ours) { Enable-DevEntry $m | Out-Null }
    }
    if (-not $ready) { throw 'gave up after 3 launches' }
    $secs = ((Get-Date) - $launch).TotalSeconds
    Write-Host ("{2} ready {0:F0} s after launch ({1:F0} s including build)" -f $secs, ((Get-Date) - $t0).TotalSeconds, $(if ($MainMenu) { 'main menu' } else { 'colony' }))
    if (-not $KeepDialogs -and $reply -notmatch 'dialogs: none') { Write-Host (Send 'dialogs/close' 10) }
    Send 'status' 10
    break
  }

  'test' {
    if (-not $Arg1) { throw 'usage: probe.ps1 test <file.cs> [Type.Method] [arg]' }
    $file = (Resolve-Path $Arg1).Path
    $src = [IO.File]::ReadAllText($file)
    $type = ''; $method = 'Run'
    if ($Arg2) {
      $k = $Arg2.LastIndexOf('.')
      if ($k -gt 0) { $type = $Arg2.Substring(0, $k); $method = $Arg2.Substring($k + 1) } else { $type = $Arg2 }
    } else {
      $mt = [regex]::Match($src, 'public\s+static\s+class\s+(\w+)')
      if (-not $mt.Success) { throw "no 'public static class' in $file; pass Type.Method" }
      $type = $mt.Groups[1].Value
      $ns = [regex]::Match($src, 'namespace\s+([\w\.]+)')
      if ($ns.Success) { $type = $ns.Groups[1].Value + '.' + $type }
    }
    $probeDll = "$devDir\ToolkitProbe\ToolkitProbe.dll"; $tkDll = "$devDir\GravitasToolkit\GravitasToolkit.dll"
    foreach ($d in $probeDll, $tkDll) { if (-not (Test-Path $d)) { throw "$d missing (run probe.ps1 start first)" } }
    $stem = [regex]::Replace([IO.Path]::GetFileNameWithoutExtension($file), '[^A-Za-z0-9_]', '_')
    $asm = "TkTest_${stem}_$(Get-Date -Format 'MMddHHmmssfff')"
    $tb = Get-Date
    $bArgs = @("$tools\tests\TestBuild.csproj", '-c', 'Release', '-nologo', '-v', 'q', "-p:TestFile=$file", "-p:TestAsm=$asm")
    if ($Background) { $bArgs += "-p:OniUserDir=$doc" }   # compile against the GravitasToolkit/ToolkitProbe deployed in the run home
    # and against the extra mods of this session, publicized like GravitasToolkit (%3B: a ';' would end the -p value)
    $extra = @(Get-ExtraMods)
    if ($extra.Count) { $bArgs += "-p:ExtraRefs=$(($extra | ForEach-Object { $_.Dll }) -join '%3B')"; $bArgs += "-p:ExtraNames=$(($extra | ForEach-Object { $_.Name }) -join '%3B')" }
    $out = dotnet build @bArgs 2>&1
    if ($LASTEXITCODE -ne 0) { $out | Where-Object { $_ -match 'error' } | Select-Object -Unique | Out-Host; Write-Host 'BUILD FAILED'; exit 1 }
    $dll = "$tools\.testbuild\bin\$asm.dll"
    if (-not (Test-Path $dll)) { throw "build produced no $dll" }
    Write-Host ("compiled $asm in {0:F1} s; running $type.$method" -f ((Get-Date) - $tb).TotalSeconds)
    # keep the 40 newest test DLLs
    Get-ChildItem "$tools\.testbuild\bin" -Filter 'TkTest_*' | Sort-Object LastWriteTime -Descending | Select-Object -Skip 40 | Remove-Item -Force -ErrorAction SilentlyContinue
    $to = $TimeoutSec; if ($to -le 0) { $to = 120 }
    if ($to -gt 320) { $to = 320 }
    $r = Send "run?dll=$dll&type=$type&method=$method&arg=$Arg3&timeout=$to" ($to + 15)
    if ($null -eq $r) { Write-Host "ERR no reply (game not running or main thread blocked)"; exit 2 }
    $r
    if ($r -match 'RESULT PASS' -and $r -notmatch 'RESULT FAIL') { exit 0 }
    if ($r -match 'RESULT FAIL|EXCEPTION|TIMEOUT|^ERR') { exit 1 }
    exit 0
  }

  'log' {
    if (-not (Test-Path $log)) { throw "no $log" }
    $text = ''
    if ($Since) {
      $whole = (Read-NewLog 0).text
      $k = $whole.LastIndexOf($Since)
      if ($k -lt 0) { Write-Host "marker '$Since' not found in Player.log"; exit 1 }
      $k = $whole.LastIndexOf("`n", $k) + 1   # from the start of the marker's line
      $text = $whole.Substring($k)
    } else {
      $pos = 0L
      if (-not $All -and (Test-Path "$state\log.pos")) { $pos = [long](Get-Content "$state\log.pos" | Select-Object -First 1) }
      $rd = Read-NewLog $pos
      $text = $rd.text
      "$($rd.end)" | Set-Content "$state\log.pos"
    }
    $lines = $text -split "`r?`n" | Where-Object { $_ -match $logRx }
    if (-not $lines) { '(no matching lines)' } else { $lines }
    break
  }

  'stop' {
    Stop-Game
    if ($Background) {
      $w = (Get-Date).AddSeconds(30); while ((Get-OurBgGames).Count -and (Get-Date) -lt $w) { Start-Sleep 1 }
      Remove-Item "$probeDir\autoload.txt" -Force -ErrorAction SilentlyContinue
      Report-BgEnd
      if ((Get-OurBgGames).Count) { throw 'our background game is still running' }
      break
    }
    if (Get-Game) { throw 'game still running' }
    break
  }

  'restore' {
    if ($Background) {
      # Nothing of the owner's to put back: the run home is ours. Stop, report; delete tools\.runhome by hand to start clean.
      if (Get-Game) { Write-Host (Stop-Game) }
      Report-BgEnd
      Write-Host "run home kept: $rh (delete it to start from nothing; -FreshSaves re-copies the test saves)"
      break
    }
    if (Get-Game) { Write-Host (Stop-Game) }
    Remove-DevEntry 'ToolkitProbe'
    if (Test-Path "$devDir\ToolkitProbe") { Remove-Item "$devDir\ToolkitProbe" -Recurse -Force; Write-Host "removed $devDir\ToolkitProbe" }
    $auto = Join-Path ([IO.Path]::GetTempPath()) 'ToolkitProbe\autoload.txt'
    if (Test-Path $auto) { Remove-Item $auto -Force }
    Write-Host 'restored (GravitasToolkit left installed and enabled)'
    break
  }

  'os' {
    # OS-level input for checks the in-process route cannot cover. Focuses the game window (steals focus).
    if ($Background) { throw 'os input takes the foreground and the real mouse: not available with -Background (use click/key/input/ui/click over HTTP, or keep the check for a foreground block)' }
    if (-not ('TkOsIn' -as [type])) {
      Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TkOsIn {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
  public static void Key(byte vk, bool down) { keybd_event(vk, (byte)MapVirtualKey(vk, 0), down ? 0u : 2u, UIntPtr.Zero); }
}
'@
    }
    [TkOsIn]::SetProcessDPIAware() | Out-Null
    $p = Get-Game; if (-not $p) { throw 'game not running' }
    $h = $p.MainWindowHandle
    function Focus-Game {
      if ([TkOsIn]::IsIconic($h)) { [TkOsIn]::ShowWindow($h, 9) | Out-Null }
      # A synthetic Alt press lets a background process take the foreground.
      [TkOsIn]::Key(0x12, $true); [TkOsIn]::Key(0x12, $false)
      [TkOsIn]::SetForegroundWindow($h) | Out-Null
      Start-Sleep -Milliseconds 300
      return ([TkOsIn]::GetForegroundWindow() -eq $h)
    }
    $vkMods = @{ shift = 0x10; ctrl = 0x11; alt = 0x12 }
    $modVks = @(); foreach ($m in ($Mods -split '[,+ ]' | Where-Object { $_ })) { $modVks += [byte]$vkMods[$m.ToLower()] }
    switch ($Arg1) {
      'focus' { "focused=$(Focus-Game)" }
      'wheel' {
        # Real mouse wheel at X Y: -Notches n (negative = down / towards the user). For scroll views and zoom.
        $f = Focus-Game
        $pt = New-Object TkOsIn+POINT; $pt.X = [int]$Arg2; $pt.Y = [int]$Arg3
        [TkOsIn]::ClientToScreen($h, [ref]$pt) | Out-Null
        [TkOsIn]::SetCursorPos($pt.X, $pt.Y) | Out-Null; Start-Sleep -Milliseconds 150
        $n = [Math]::Abs($Notches); $d = $(if ($Notches -lt 0) { -120 } else { 120 })
        for ($i = 0; $i -lt $n; $i++) { [TkOsIn]::mouse_event(0x0800, 0, 0, $d, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }
        "ok wheel $Notches at client $Arg2,$Arg3 focused=$f"
      }
      { $_ -in 'click', 'move' } {
        $f = Focus-Game
        $pt = New-Object TkOsIn+POINT; $pt.X = [int]$Arg2; $pt.Y = [int]$Arg3
        [TkOsIn]::ClientToScreen($h, [ref]$pt) | Out-Null
        [TkOsIn]::SetCursorPos($pt.X, $pt.Y) | Out-Null; Start-Sleep -Milliseconds 120
        if ($Arg1 -eq 'click') {
          foreach ($v in $modVks) { [TkOsIn]::Key($v, $true) }; Start-Sleep -Milliseconds 80
          $dn = 0x0002; $up = 0x0004; if ($Button -eq 'right') { $dn = 0x0008; $up = 0x0010 }
          [TkOsIn]::mouse_event($dn, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80
          [TkOsIn]::mouse_event($up, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80
          foreach ($v in $modVks) { [TkOsIn]::Key($v, $false) }
        }
        "ok $Arg1 at client $Arg2,$Arg3 (screen $($pt.X),$($pt.Y)) focused=$f"
      }
      'drag' {
        # Real left-button drag from X Y to -To "X2,Y2" in 12 steps, modifiers (-Mods alt) held throughout.
        $f = Focus-Game
        $toXY = $To.Split(','); if ($toXY.Count -ne 2) { throw 'os drag X Y -To "X2,Y2"' }
        $a = New-Object TkOsIn+POINT; $a.X = [int]$Arg2; $a.Y = [int]$Arg3
        $b = New-Object TkOsIn+POINT; $b.X = [int]$toXY[0]; $b.Y = [int]$toXY[1]
        [TkOsIn]::ClientToScreen($h, [ref]$a) | Out-Null; [TkOsIn]::ClientToScreen($h, [ref]$b) | Out-Null
        [TkOsIn]::SetCursorPos($a.X, $a.Y) | Out-Null; Start-Sleep -Milliseconds 150
        foreach ($v in $modVks) { [TkOsIn]::Key($v, $true) }; Start-Sleep -Milliseconds 120
        $dn = 0x0002; $up = 0x0004; if ($Button -eq 'right') { $dn = 0x0008; $up = 0x0010 }
        [TkOsIn]::mouse_event($dn, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 120
        for ($i = 1; $i -le 12; $i++) {
          [TkOsIn]::SetCursorPos([int]($a.X + ($b.X - $a.X) * $i / 12), [int]($a.Y + ($b.Y - $a.Y) * $i / 12)) | Out-Null
          Start-Sleep -Milliseconds 40
        }
        Start-Sleep -Milliseconds 120
        [TkOsIn]::mouse_event($up, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 100
        foreach ($v in $modVks) { [TkOsIn]::Key($v, $false) }
        "ok drag client $Arg2,$Arg3 -> $To mods=$Mods focused=$f"
      }
      'key' {
        $f = Focus-Game
        $vk = 0
        if ($Arg2 -match '^(0x[0-9a-fA-F]+|\d+)$') { $vk = [Convert]::ToInt32($Arg2, $(if ($Arg2 -like '0x*') { 16 } else { 10 })) }
        elseif ($Arg2.Length -eq 1) { $vk = [int][char]$Arg2.ToUpper() }
        elseif ($Arg2 -match '^F(\d+)$') { $vk = 0x6F + [int]$Matches[1] }
        else { $vk = @{ escape = 0x1B; enter = 0x0D; space = 0x20; tab = 0x09 }[$Arg2.ToLower()] }
        if (-not $vk) { throw "unknown key '$Arg2' (use a letter, F1..F12, escape/enter/space/tab or a VK code)" }
        foreach ($v in $modVks) { [TkOsIn]::Key($v, $true) }; Start-Sleep -Milliseconds 50
        [TkOsIn]::Key([byte]$vk, $true); Start-Sleep -Milliseconds 80; [TkOsIn]::Key([byte]$vk, $false)
        foreach ($v in $modVks) { [TkOsIn]::Key($v, $false) }
        "ok key $Arg2 (vk $vk) mods=$Mods focused=$f"
      }
      default { throw 'usage: probe.ps1 os focus | os click X Y [-Mods shift] [-Button right] | os move X Y | os drag X Y -To "X2,Y2" [-Mods alt] | os key K [-Mods ctrl]' }
    }
    break
  }
}
