param(
  [Parameter(Mandatory = $true)][string]$PackageDir,
  [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$shotDir = Join-Path $OutDir "screenshots"
New-Item -ItemType Directory -Force -Path $shotDir | Out-Null

function Fail([string]$message) {
  $crash = Join-Path $OutDir "crash.log"
  if ($script:localState -and (Test-Path (Join-Path $script:localState "crash.log"))) {
    Copy-Item (Join-Path $script:localState "crash.log") $crash -Force
  }
  if ($script:localState -and (Test-Path (Join-Path $script:localState "smoke-shots"))) {
    Copy-Item (Join-Path $script:localState "smoke-shots\*") $shotDir -Force -ErrorAction SilentlyContinue
  }
  throw $message
}

function Read-State {
  $path = Join-Path $script:localState "neo360-smoke.state"
  if (-not (Test-Path $path)) { return $null }
  $map = @{}
  Get-Content $path | ForEach-Object {
    $i = $_.IndexOf("=")
    if ($i -gt 0) { $map[$_.Substring(0, $i)] = $_.Substring($i + 1) }
  }
  return $map
}

function Assert-Alive {
  $proc = Get-Process -Name "Neo360" -ErrorAction SilentlyContinue
  if (-not $proc) { Fail "Neo360 closed during the smoke test." }
  $state = Read-State
  if ($state -and $state["detailTitle"] -eq "Neo360 error") { Fail "Neo360 showed an error dialog." }
  if ($script:localState -and (Test-Path (Join-Path $script:localState "crash.log"))) {
    Fail "crash.log was written during the smoke test."
  }
}

$seq = 0
function Send-Smoke([string]$command, [string]$arg = "") {
  $script:seq++
  $line = if ($arg) { "$($script:seq)|$command|$arg" } else { "$($script:seq)|$command" }
  $cmdPath = Join-Path $script:localState "neo360-smoke.cmd"
  $wrote = $false
  for ($w = 0; $w -lt 8; $w++) {
    try {
      [System.IO.File]::WriteAllText($cmdPath, $line)
      $wrote = $true
      break
    } catch {
      Start-Sleep -Milliseconds 80
    }
  }
  if (-not $wrote) { Fail "Could not write the smoke command." }
  $deadline = (Get-Date).AddSeconds(20)
  do {
    Start-Sleep -Milliseconds 200
    Assert-Alive
    $state = Read-State
    if ($state -and $state["seq"] -eq "$($script:seq)") {
      if ($state["last"] -like "error *") { Fail $state["last"] }
      return $state
    }
  } while ((Get-Date) -lt $deadline)
  Fail "Timed out waiting for $command"
}

function Wait-Ready {
  $deadline = (Get-Date).AddSeconds(40)
  do {
    Start-Sleep -Milliseconds 300
    Assert-Alive
    $state = Read-State
    Send-Smoke "PING" | Out-Null
    $state = Read-State
    if ($state -and $state["boot"] -eq "0" -and $state["scan"] -eq "0") { return $state }
  } while ((Get-Date) -lt $deadline)
  Fail "Neo360 did not finish boot and the startup scan."
}

function Shot([string]$name) {
  Send-Smoke "SHOT" $name | Out-Null
  $src = Join-Path $script:localState "smoke-shots\$name.png"
  if (-not (Test-Path $src)) { Fail "Screenshot $name was not written." }
  Copy-Item $src (Join-Path $shotDir "$name.png") -Force
}

# Trust and install
$cer = Join-Path (Split-Path $PackageDir -Parent) "Neo360.cer"
if (-not (Test-Path $cer)) { $cer = Get-ChildItem -Path (Split-Path $PackageDir -Parent) -Filter Neo360.cer -Recurse | Select-Object -First 1 -ExpandProperty FullName }
Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null

$msix = Get-ChildItem -Path $PackageDir -Recurse -Filter *.msix | Select-Object -First 1
if (-not $msix) { throw "No msix in $PackageDir" }
$deps = Get-ChildItem -Path $PackageDir -Recurse -Filter *.appx | Where-Object { $_.FullName -match "Dependencies\\x64" }
foreach ($dep in $deps) {
  try { Add-AppxPackage -Path $dep.FullName } catch { Write-Host "Dependency already present or skipped: $($dep.Name) $($_.Exception.Message)" }
}
Add-AppxPackage -Path $msix.FullName

$pkg = Get-AppxPackage -Name "Neo360.Frontend"
if (-not $pkg) { throw "Neo360.Frontend did not install." }
$script:localState = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState"
New-Item -ItemType Directory -Force -Path $script:localState | Out-Null

$roms = Join-Path $script:localState "smoke-roms"
New-Item -ItemType Directory -Force -Path (Join-Path $roms "nes") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $roms "ps2") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $roms "switch") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $roms "snes") | Out-Null
Set-Content (Join-Path $roms "nes\Alpha.nes") "fake"
Set-Content (Join-Path $roms "ps2\Game One.iso") "fake"
Set-Content (Join-Path $roms "switch\Title.nsp") "fake"
Set-Content (Join-Path $roms "snes\Quest.sfc") "fake"
$media = Join-Path $script:localState "smoke-media"
New-Item -ItemType Directory -Force -Path $media | Out-Null
Copy-Item (Join-Path $PSScriptRoot "fixtures\clip.mp4") (Join-Path $media "clip.mp4") -Force
Copy-Item (Join-Path $PSScriptRoot "fixtures\clip.srt") (Join-Path $media "clip.srt") -Force
Copy-Item (Join-Path $PSScriptRoot "fixtures\tone.mp3") (Join-Path $media "tone.mp3") -Force
Copy-Item (Join-Path $PSScriptRoot "fixtures\tone.mp3") (Join-Path $media "tone-two.mp3") -Force
$playlist = "#EXTM3U`n#EXTINF:-1 tvg-id=`"fix1`" group-title=`"Test`",Fixture Channel`n$media\clip.mp4`n"
Set-Content -Path (Join-Path $script:localState "playlist.m3u") -Value $playlist -Encoding ascii
$themeRoot = Join-Path $script:localState "smoke-themes"
New-Item -ItemType Directory -Force -Path $themeRoot | Out-Null
Copy-Item (Join-Path $PSScriptRoot "fixtures\themes\valid") (Join-Path $themeRoot "valid") -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot "fixtures\themes\broken") (Join-Path $themeRoot "broken") -Recurse -Force
Set-Content (Join-Path $script:localState "neo360-smoke.on") "1"
Remove-Item (Join-Path $script:localState "crash.log") -ErrorAction SilentlyContinue
Remove-Item (Join-Path $script:localState "neo360-smoke.state") -ErrorAction SilentlyContinue

$appId = (Get-AppxPackageManifest $pkg).Package.Applications.Application.Id
Start-Process "shell:AppsFolder\$($pkg.PackageFamilyName)!$appId"

$deadline = (Get-Date).AddSeconds(40)
do {
  Start-Sleep -Milliseconds 400
  if (Get-Process -Name "Neo360" -ErrorAction SilentlyContinue) { break }
} while ((Get-Date) -lt $deadline)
if (-not (Get-Process -Name "Neo360" -ErrorAction SilentlyContinue)) { Fail "Neo360 did not start." }

# Boot skip
$bootDeadline = (Get-Date).AddSeconds(25)
do {
  Start-Sleep -Milliseconds 300
  $state = Read-State
} while (-not $state -and (Get-Date) -lt $bootDeadline)
if (-not $state) { Fail "Smoke state file was not written." }
Shot "01-boot"
Send-Smoke "A" | Out-Null
$state = Wait-Ready
Shot "02-home"

# Tabs. Games opens My Games, where RB changes category, so leave with B.
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["mygames"] -ne "1") { Fail "Games tab did not open My Games." }
Shot "03-my-games"
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["mygames"] -eq "1") { Fail "B did not leave My Games." }
Send-Smoke "LB" | Out-Null
Send-Smoke "LB" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
Shot "04-apps"
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
Shot "05-settings"

# Settings pages and themes. Root focus starts on themes.
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 300
Shot "06-settings-themes"
Send-Smoke "DOWN" | Out-Null
Shot "07-theme-cycled"
Send-Smoke "B" | Out-Null
Send-Smoke "RIGHT" | Out-Null
Send-Smoke "A" | Out-Null
Shot "08-settings-boot"
Send-Smoke "B" | Out-Null
Send-Smoke "DOWN" | Out-Null
Send-Smoke "A" | Out-Null
Shot "09-settings-library"
Send-Smoke "B" | Out-Null
Send-Smoke "DOWN" | Out-Null
Send-Smoke "RIGHT" | Out-Null
Send-Smoke "A" | Out-Null
Shot "10-settings-emulators"
Send-Smoke "B" | Out-Null
Send-Smoke "DOWN" | Out-Null
Send-Smoke "DOWN" | Out-Null
Send-Smoke "A" | Out-Null
Shot "11-settings-controls"
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "PING" | Out-Null
Assert-Alive
Shot "12-home-after-settings"

# Empty library: the featured home tile opens the folder browser.
for ($i = 0; $i -lt 6; $i++) { Send-Smoke "LEFT" | Out-Null }
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["browse"] -ne "1") { Fail "Folder browser did not open." }
$rootDeadline = (Get-Date).AddSeconds(20)
do {
  Start-Sleep -Milliseconds 300
  Send-Smoke "PING" | Out-Null
  $state = Read-State
} while (-not $state["browseNames"] -and (Get-Date) -lt $rootDeadline)
if (-not $state["browseNames"]) { Fail "Folder browser listed no drives." }
Shot "13-browser-roots"

function Move-BrowseTo([string]$name) {
  for ($i = 0; $i -lt 40; $i++) {
    Send-Smoke "PING" | Out-Null
    $state = Read-State
    $names = @()
    if ($state["browseNames"]) { $names = $state["browseNames"].Split(";") }
    $focus = 0
    [int]::TryParse($state["browseFocus"], [ref]$focus) | Out-Null
    if ($focus -ge 0 -and $focus -lt $names.Count -and $names[$focus] -eq $name) { return }
    Send-Smoke "DOWN" | Out-Null
    Start-Sleep -Milliseconds 250
  }
  Fail "Could not focus browser row $name"
}

Move-BrowseTo "LocalState"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
Shot "14-browser-localstate"
Move-BrowseTo "smoke-roms"
Send-Smoke "X" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["selected"] -ne "1") { Fail "Multi-select did not tick the fixture folder." }
Shot "15-browser-selected"
Send-Smoke "START" | Out-Null
$scanDeadline = (Get-Date).AddSeconds(30)
do {
  Start-Sleep -Milliseconds 300
  Assert-Alive
  $state = Read-State
} while ($state["scan"] -eq "1" -and (Get-Date) -lt $scanDeadline)
Send-Smoke "PING" | Out-Null
$state = Read-State
if ([int]$state["games"] -lt 4) { Fail "Fixture scan found $($state['games']) games, expected at least 4." }
for ($i = 0; $i -lt 4; $i++) {
  Send-Smoke "PING" | Out-Null
  $state = Read-State
  if ($state["detail"] -ne "1") { break }
  Send-Smoke "B" | Out-Null
  Start-Sleep -Milliseconds 500
}
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["detail"] -eq "1") { Fail "B did not close the scan summary." }
Shot "16-after-scan"

# My Games navigation: categories move with down. LB and RB change tabs.
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["mygames"] -ne "1") { Fail "My Games did not open after the scan." }
$before = $state["categoryIndex"]
Send-Smoke "DOWN" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["categoryIndex"] -eq $before) { Fail "D-pad down did not change the My Games category." }
Shot "17-category-down"
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["tabName"] -ne "music") { Fail "RB from inside Games did not open the music tab." }
Shot "18-category-rb"
Send-Smoke "LB" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["mygames"] -ne "1") { Fail "LB did not return to the games tab." }
Send-Smoke "UP" | Out-Null
# Walk to a category that has games, then move the cover.
for ($i = 0; $i -lt 8; $i++) {
  Send-Smoke "PING" | Out-Null
  $state = Read-State
  if ($state["cover"]) { break }
  Send-Smoke "DOWN" | Out-Null
  Start-Sleep -Milliseconds 300
}
$coverBefore = (Read-State)["coverIndex"]
Send-Smoke "RIGHT" | Out-Null
Start-Sleep -Milliseconds 400
Shot "19-cover-right"
Send-Smoke "Y" | Out-Null
Shot "20-pinned"
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 500
Send-Smoke "PING" | Out-Null
Assert-Alive
$state = Read-State
if ($state["mygames"] -eq "1") { Fail "B did not leave My Games." }
if ($state["tab"] -ne "0") { Fail "B from My Games did not return home." }

# From inside every tab, LB/RB must visit the other tabs, and Up must reach the header.
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 400
$order = @("games", "music", "video", "settings", "home")
foreach ($name in $order) {
  Send-Smoke "PING" | Out-Null
  $state = Read-State
  if ($state["tabName"] -ne $name) { Fail "LB/RB tour expected $name but was $($state['tabName'])." }
  Send-Smoke "DOWN" | Out-Null
  Start-Sleep -Milliseconds 250
  for ($u = 0; $u -lt 24; $u++) {
    Send-Smoke "UP" | Out-Null
    Start-Sleep -Milliseconds 200
    Send-Smoke "PING" | Out-Null
    $state = Read-State
    if ($state["header"] -eq "1") { break }
  }
  if ((Read-State)["header"] -ne "1") { Fail "Up did not reach the tab header from $name." }
  Send-Smoke "RIGHT" | Out-Null
  Start-Sleep -Milliseconds 350
}
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["tabName"] -ne "games") { Fail "Header navigation did not walk every tab." }
Shot "32-tab-tour"
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450

# Video tab, local playback, and the user's own playlist.
Send-Smoke "LB" | Out-Null
Send-Smoke "LB" | Out-Null
Start-Sleep -Milliseconds 600
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["media"] -ne "1") { Fail "Video tab did not open." }
if ($state["mediaCategory"] -ne "Movies") { Fail "Video tab did not start on Movies." }
Shot "23-my-media"
Send-Smoke "X" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["browse"] -ne "1") { Fail "Media folder browser did not open." }
Move-BrowseTo "LocalState"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
Move-BrowseTo "smoke-media"
Send-Smoke "X" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
Send-Smoke "START" | Out-Null
$mediaDeadline = (Get-Date).AddSeconds(20)
do {
  Start-Sleep -Milliseconds 400
  Send-Smoke "PING" | Out-Null
  $state = Read-State
} while ([int]$state["mediaCount"] -lt 2 -and (Get-Date) -lt $mediaDeadline)
if ([int]$state["mediaCount"] -lt 2) { Fail "Media scan found $($state['mediaCount']) items." }
Shot "24-media-scanned"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 1500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["player"] -ne "1") { Fail "Media player did not open." }
Shot "25-player"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["paused"] -ne "1") { Fail "A did not pause playback." }
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 600
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["player"] -ne "1") { Fail "First B closed the player instead of the overlay." }
if ($state["overlay"] -eq "1") { Fail "First B did not hide the player overlay. bSeen=$($state['bSeen']) player=$($state['player']) playerB=$($state['playerB']) why=$($state['overlayWhy'])" }
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 600
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["player"] -eq "1") { Fail "Second B did not leave the player. overlay=$($state['overlay'])" }
Assert-Alive
for ($i = 0; $i -lt 6; $i++) {
  Send-Smoke "PING" | Out-Null
  $state = Read-State
  if ($state["mediaCategory"] -eq "IPTV") { break }
  Send-Smoke "DOWN" | Out-Null
  Start-Sleep -Milliseconds 300
}
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["mediaCategory"] -ne "IPTV") { Fail "Could not reach the IPTV category." }
if ([int]$state["iptvCount"] -lt 1) { Fail "Local playlist did not load." }
Shot "26-iptv"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 1500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["player"] -ne "1") { Fail "IPTV channel did not start." }
if ($state["playerTitle"] -ne "Fixture Channel") { Fail "IPTV player opened $($state['playerTitle']) instead of the playlist channel." }
if ($state["playerError"]) { Fail "IPTV playback failed: $($state['playerError'])" }
Shot "27-iptv-player"
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["player"] -eq "1") { Fail "B did not leave the IPTV player." }

Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "RB" | Out-Null
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["mediaCategory"] -ne "Songs") { Fail "Music tab did not open Songs. tab=$($state['tabName']) category=$($state['mediaCategory'])" }
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 1500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["nowPlaying"] -ne "1") { Fail "Now playing did not open for music." }
if (-not $state["smtc"]) { Fail "Guide media controls did not get a track title." }
Shot "28-now-playing"
Send-Smoke "RB" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "Y" | Out-Null
Send-Smoke "X" | Out-Null
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 600
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["nowPlaying"] -eq "1") { Fail "B did not leave now playing." }
if ($state["music"] -ne "1") { Fail "Music stopped when leaving now playing." }
if ($state["mini"] -ne "1") { Fail "Mini now-playing bar did not appear." }
Shot "29-mini-bar"
Send-Smoke "START" | Out-Null
Start-Sleep -Milliseconds 500
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["nowPlaying"] -ne "1") { Fail "Menu did not reopen now playing." }
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Send-Smoke "PING" | Out-Null
Assert-Alive

# Theme import, including a broken theme that must not crash the app.
Send-Smoke "LB" | Out-Null
Start-Sleep -Milliseconds 400
Send-Smoke "PING" | Out-Null
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 300
Send-Smoke "DOWN" | Out-Null
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["browse"] -ne "1") { Fail "Theme browser did not open." }
Move-BrowseTo "LocalState"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
Move-BrowseTo "smoke-themes"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
Move-BrowseTo "valid"
Send-Smoke "X" | Out-Null
Start-Sleep -Milliseconds 300
Send-Smoke "START" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["theme"] -ne "USB Green") { Fail "Valid theme did not apply. theme=$($state['theme'])" }
Shot "30-theme-applied"
Send-Smoke "DOWN" | Out-Null
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
Move-BrowseTo "LocalState"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 700
Send-Smoke "PING" | Out-Null
Move-BrowseTo "smoke-themes"
Send-Smoke "A" | Out-Null
Start-Sleep -Milliseconds 700
Send-Smoke "PING" | Out-Null
Move-BrowseTo "broken"
Send-Smoke "X" | Out-Null
Send-Smoke "START" | Out-Null
Start-Sleep -Milliseconds 800
Send-Smoke "PING" | Out-Null
$state = Read-State
if ($state["detail"] -ne "1") { Fail "Broken theme did not show an error." }
if ($state["theme"] -ne "USB Green") { Fail "Broken theme replaced the working theme." }
Shot "31-theme-error"
Send-Smoke "B" | Out-Null
Start-Sleep -Milliseconds 450
Assert-Alive

# B from every remaining screen must not close the app.
Send-Smoke "RB" | Out-Null
Send-Smoke "B" | Out-Null
Assert-Alive
Send-Smoke "RB" | Out-Null
Send-Smoke "RB" | Out-Null
Send-Smoke "B" | Out-Null
Assert-Alive
Send-Smoke "B" | Out-Null
Assert-Alive
Shot "21-home-b-does-nothing"

# Keyboard path as well as the in-app controller hook: Escape must not close the app.
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class NeoKeys {
  [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
}
"@
[NeoKeys]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero)
[NeoKeys]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 400
Assert-Alive
Shot "22-after-escape"

Get-Process -Name "Neo360" -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Host "Smoke test passed. Screenshots in $shotDir"
