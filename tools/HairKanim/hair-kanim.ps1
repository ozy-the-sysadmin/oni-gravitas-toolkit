# Regenerates the Extra Duplicants hair kanims in src\GravitasToolkit\anim\gravitas\ from the fitted hair parts.
#   tools\HairKanim\hair-kanim.ps1 -Source <folder with layered\ and colors\>
# The parts come from the local art job (git-ignored, see documentation/extra-duplicants.md); the generated kanims
# are committed.
param([Parameter(Mandatory)][string]$Source)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing, System.Web.Extensions
if (-not ('HairKanim' -as [type])) {
  Add-Type -Path (Join-Path $PSScriptRoot 'HairKanim.cs') -ReferencedAssemblies System.Drawing, System.Web.Extensions, System.Core
}
$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..')
[HairKanim]::Build((Resolve-Path $Source).Path, (Join-Path $PSScriptRoot 'hairstyles.json'), (Join-Path $repo 'src\GravitasToolkit\anim\gravitas'))
