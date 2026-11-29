<#
.SYNOPSIS
    Builds Gravitas Toolkit from the committed tree and uploads it to the Steam Workshop with SteamCMD.

.DESCRIPTION
    The first upload creates the Workshop item as Private (only its owner can see or subscribe) and writes its id to
    tools\workshop\item-id.txt; commit that file. Later uploads update the same item and keep its visibility, title and
    description unless -Visibility or -UpdateDescription is given (changes made on the Workshop page are kept).

    Run it in a terminal you type into: SteamCMD asks for the Steam password and the Steam Guard code itself, and caches
    the login (in tools\.steamcmd, git-ignored) for later runs. Nothing about the account is written to the repository.

    Packaging reuses the build's own deploy step (-p:Deploy=true into a staging folder), so the upload holds exactly the
    files a local install gets: the DLL, mod.yaml, mod_info.yaml, LICENSE, THIRD-PARTY-NOTICES, previews, translations.

.EXAMPLE
    .\publish.ps1 -SteamUser myaccount                         # first upload: creates the item, Private
    .\publish.ps1 -SteamUser myaccount                         # update: new build, change note from the last commit
    .\publish.ps1 -SteamUser myaccount -Visibility Unlisted    # testers with the link can subscribe
    .\publish.ps1 -SteamUser myaccount -UpdateDescription      # push description.bbcode and the title again
    .\publish.ps1 -DryRun                                      # build and write the upload file, upload nothing
#>
param(
    [string]$SteamUser,
    [ValidateSet('Private', 'FriendsOnly', 'Unlisted', 'Public')]
    [string]$Visibility,
    [switch]$UpdateDescription,
    [string]$ChangeNote,
    [switch]$DryRun,
    [string]$GameManaged = $env:GameManaged
)

$ErrorActionPreference = 'Stop'
$AppId = '457140'
$here = $PSScriptRoot
$tools = Split-Path $here -Parent
$repo = Split-Path $tools -Parent
$work = Join-Path $tools '.workshop'
$content = Join-Path $work 'home\mods\Dev\GravitasToolkit'
$vdf = Join-Path $work 'item.vdf'
$idFile = Join-Path $here 'item-id.txt'
$steamCmdDir = Join-Path $tools '.steamcmd'
$steamCmd = Join-Path $steamCmdDir 'steamcmd.exe'

if (-not $DryRun -and -not $SteamUser) {
    throw 'Give -SteamUser <account name> (or -DryRun to only build and write the upload file).'
}

# The upload must match a commit: a change note names it and the build is reproducible from it.
$dirty = git -C $repo status --porcelain --untracked-files=no
if ($dirty -and -not $DryRun) {
    throw "Commit or stash these changes first:`n$dirty"
}
if ($dirty) {
    Write-Warning 'Uncommitted changes: this dry run does not match a commit.'
}
$commit = (git -C $repo log -1 --format='%h %s').Trim()

if (Test-Path $work) {
    Remove-Item -Recurse -Force $work
}
New-Item -ItemType Directory -Force (Join-Path $work 'home') | Out-Null

$buildArgs = @("$repo\src\GravitasToolkit\GravitasToolkit.csproj", '-c', 'Release', '-p:Deploy=true', "-p:OniUserDir=$work\home")
if ($GameManaged) {
    $buildArgs += "-p:GameManaged=$GameManaged"
}
dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) {
    throw 'Build failed.'
}
if (-not (Test-Path (Join-Path $content 'GravitasToolkit.dll'))) {
    throw "The build did not deploy into $content."
}
# The DLL must carry no local path (the build maps source paths away).
$dllText = [IO.File]::ReadAllText((Join-Path $content 'GravitasToolkit.dll'), [Text.Encoding]::Unicode) + [IO.File]::ReadAllText((Join-Path $content 'GravitasToolkit.dll'), [Text.Encoding]::ASCII)
if ($dllText -match 'Users\\') {
    throw 'The DLL contains a local path (Users\...): check PathMap before uploading.'
}

$itemId = '0'
if (Test-Path $idFile) {
    $itemId = (Get-Content $idFile -Raw).Trim()
}
$isNew = $itemId -eq '0'
if ($isNew -and -not $Visibility) {
    $Visibility = 'Private'
}
if (-not $ChangeNote) {
    $ChangeNote = $commit
}

function Format-VdfValue([string]$text) {
    # SteamCMD reads this file without escape sequences: a backslash is literal and \" would end the value, so a
    # double quote inside a value becomes a typographic one.
    $quoted = [regex]::Replace($text, '"([^"]*)"', ([char]0x201C + '$1' + [char]0x201D)).Replace('"', [string][char]0x201D)
    return '"' + $quoted + '"'
}

$visibilityCode = @{ Public = '0'; FriendsOnly = '1'; Private = '2'; Unlisted = '3' }
$lines = @(
    '"workshopitem"',
    '{',
    "`t""appid""`t`t""$AppId""",
    "`t""publishedfileid""`t`t""$itemId""",
    "`t""contentfolder""`t`t" + (Format-VdfValue $content),
    "`t""previewfile""`t`t" + (Format-VdfValue (Join-Path $here 'preview.png')),
    "`t""changenote""`t`t" + (Format-VdfValue $ChangeNote)
)
if ($isNew -or $UpdateDescription) {
    $title = (Select-String -Path "$repo\src\GravitasToolkit\mod.yaml" -Pattern '^title:\s*"?([^"]+)"?\s*$').Matches[0].Groups[1].Value
    $description = [IO.File]::ReadAllText((Join-Path $here 'description.bbcode'), [Text.Encoding]::UTF8)
    if ($description.Length -gt 8000) {
        throw "description.bbcode has $($description.Length) characters; the Workshop allows 8000."
    }
    $lines += "`t""title""`t`t" + (Format-VdfValue $title)
    $lines += "`t""description""`t`t" + (Format-VdfValue $description)
}
if ($Visibility) {
    $lines += "`t""visibility""`t`t""$($visibilityCode[$Visibility])"""
}
$lines += '}'
[IO.File]::WriteAllText($vdf, ($lines -join "`r`n") + "`r`n", (New-Object Text.UTF8Encoding $false))

Write-Host "Package: $content"
Write-Host "Upload file: $vdf"
Write-Host ("Item: " + $(if ($isNew) { 'new' } else { $itemId }) + "; visibility: " + $(if ($Visibility) { $Visibility } else { 'unchanged' }) + "; change note: $ChangeNote")
if ($DryRun) {
    Write-Host 'Dry run: nothing uploaded.'
    return
}

if (-not (Test-Path $steamCmd)) {
    Write-Host 'Getting SteamCMD (Valve) into tools\.steamcmd ...'
    New-Item -ItemType Directory -Force $steamCmdDir | Out-Null
    $zip = Join-Path $steamCmdDir 'steamcmd.zip'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile $zip
    Expand-Archive -Path $zip -DestinationPath $steamCmdDir -Force
    Remove-Item $zip
}

& $steamCmd +login $SteamUser +workshop_build_item $vdf +quit
if ($LASTEXITCODE -ne 0) {
    throw "SteamCMD failed (exit code $LASTEXITCODE). Nothing was recorded."
}

if ($isNew) {
    # SteamCMD writes the new item's id back into the upload file.
    $match = Select-String -Path $vdf -Pattern '"publishedfileid"\s+"(\d+)"'
    $newId = if ($match) { $match.Matches[0].Groups[1].Value } else { '0' }
    if ($newId -eq '0') {
        throw 'Uploaded, but the new item id was not found in the upload file: copy it from the Workshop page into tools\workshop\item-id.txt.'
    }
    Set-Content -Path $idFile -Value $newId -Encoding ascii
    $itemId = $newId
    Write-Host 'New item created; commit tools\workshop\item-id.txt.'
}
Write-Host "https://steamcommunity.com/sharedfiles/filedetails/?id=$itemId"
