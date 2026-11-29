<#
.SYNOPSIS
  OS-level screen capture of the game window's client area (what Unity cannot screenshot: native windows such as
  the GravitasToolkit loading overlay, which sit over the game while its main thread is busy). Developer only.
.EXAMPLE
  .\oscapture.ps1 -Count 40 -IntervalMs 2000 -Out out\load   # 40 captures, one every 2 s
  .\oscapture.ps1 -Count 1 -X 0 -Y 1100 -W 2560 -H 340      # one crop (client px)
  Run it in the background while 'oniprobe.ps1 start' loads a save. Captures show whatever is on screen at the
  game window's position (other windows on top are captured too). Waits up to -WaitSec for the game window.
#>
param([int]$Count = 30, [int]$IntervalMs = 2000, [string]$Out = "$PSScriptRoot\out\os", [int]$X = 0, [int]$Y = 0,
      [int]$W = 0, [int]$H = 0, [int]$MaxW = 1280, [int]$WaitSec = 120)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if (-not ('TkOsCap' -as [type])) {
  Add-Type -ReferencedAssemblies System.Drawing @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
public static class TkOsCap {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  public static void Grab(IntPtr h, int x, int y, int w, int hgt, int maxw, string path) {
    RECT r; GetClientRect(h, out r);
    if (w <= 0) w = r.R - x; if (hgt <= 0) hgt = r.B - y;
    POINT p = new POINT { X = x, Y = y }; ClientToScreen(h, ref p);
    using (Bitmap b = new Bitmap(w, hgt)) {
      using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(p.X, p.Y, 0, 0, new Size(w, hgt));
      if (maxw > 0 && w > maxw) {
        int nh = (int)((long)hgt * maxw / w);
        using (Bitmap s = new Bitmap(maxw, nh)) {
          using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, maxw, nh); }
          s.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
      } else b.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
  }
}
'@
}
[TkOsCap]::SetProcessDPIAware() | Out-Null
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path   # .NET resolves relative paths against the process directory, not PowerShell's
$deadline = (Get-Date).AddSeconds($WaitSec); $p = $null
while (-not $p -and (Get-Date) -lt $deadline) {
  $p = Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
  if (-not $p) { Start-Sleep -Milliseconds 500 }
}
if (-not $p) { throw 'game window not found' }
for ($i = 0; $i -lt $Count; $i++) {
  # The window handle changes during start-up (splash, then the game window): look it up every time.
  $p = Get-Process OxygenNotIncluded -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
  $hwnd = $(if ($p) { $p.MainWindowHandle } else { [IntPtr]::Zero })
  $r = New-Object TkOsCap+RECT
  if ($hwnd -eq [IntPtr]::Zero -or -not [TkOsCap]::GetClientRect($hwnd, [ref]$r) -or $r.R -le $X -or $r.B -le $Y) { "no usable game window"; Start-Sleep -Milliseconds $IntervalMs; continue }
  $f = "$Out\cap-$(Get-Date -Format 'HHmmss-fff').png"
  try { [TkOsCap]::Grab($hwnd, $X, $Y, $W, $H, $MaxW, $f); "$f client=$($r.R)x$($r.B) fg=$([TkOsCap]::GetForegroundWindow() -eq $hwnd)" } catch { "capture failed: $_" }
  if ($i -lt $Count - 1) { Start-Sleep -Milliseconds $IntervalMs }
}
