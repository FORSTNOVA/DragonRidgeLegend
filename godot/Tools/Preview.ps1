param([ValidateSet("1280x720","1440x810","960x540","1600x900")][string]$Resolution="1280x720",[switch]$ScreensOnly,[switch]$Intro,[switch]$Party,[switch]$Legacy,[switch]$Parity)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..")).Path
$program = Join-Path $root "playtest\DragonRidge.exe"
if ([int]$Intro.IsPresent + [int]$Party.IsPresent + [int]$Legacy.IsPresent + [int]$Parity.IsPresent -gt 1) { throw 'Choose one route per recording.' }
$chapter = if ($Intro) { "Forest" } elseif ($Party) { "Party" } elseif ($Legacy) { "Legacy" } elseif ($Parity) { "Parity" } else { "Story" }
$shots = Join-Path $root "Docs\Preview\$chapter-$Resolution"
$log = Join-Path $root ".local\preview-$chapter-$Resolution.log"
[System.IO.Directory]::CreateDirectory((Split-Path $log)) | Out-Null
[System.IO.Directory]::CreateDirectory($shots) | Out-Null
$arguments = @("--windowed","--resolution",$Resolution,"--audio-driver","Dummy","--verbose","--log-file",('"{0}"' -f $log))
if (!$ScreensOnly) {
    $movie = Join-Path $root ".local\$chapter-$Resolution.avi"
    $arguments += @("--write-movie",('"{0}"' -f $movie),"--fixed-fps","30")
}
$arguments += @("--","--forest-test",('"--capture={0}"' -f $shots))
if ($Party) { $arguments += "--party-reel" }
elseif ($Legacy) { $arguments += "--legacy-reel" }
elseif ($Parity) { $arguments += "--parity-reel" }
elseif (!$Intro) { $arguments += "--story-reel" }
if (!$ScreensOnly) { $arguments += "--record-route" }
$process = Start-Process -FilePath $program -ArgumentList $arguments -WorkingDirectory (Split-Path $program) -WindowStyle Hidden -PassThru
$maxPrivate = 0
while (!$process.WaitForExit(200)) {
    $process.Refresh()
    $maxPrivate = [Math]::Max($maxPrivate,$process.PrivateMemorySize64)
    if (([DateTime]::Now - $process.StartTime).TotalSeconds -gt 160) {
        $process.Kill()
        throw "$chapter test timed out. See $log"
    }
}
$events = Get-Content -LiteralPath $log
$events | Select-String -Pattern "OpenGL API|Renderer:|DRL_.*PASS|DRL_REEL_END|DRL_FAIL|ERROR:|WARNING:|Leaked instance|Resource still" | Select-Object -First 36 | ForEach-Object {$_.Line.Substring(0,[Math]::Min(220,$_.Line.Length))}
"Test peak private bytes (sampled every 200 ms): $maxPrivate"
if ($process.ExitCode -ne 0 -or !($events -match 'DRL_PASS') -or ($events -match 'ERROR:|WARNING:')) { throw "$chapter test failed. See $log" }
$required = if ($Party) { @('DRL_WEEK_PASS','DRL_BOND_PASS','DRL_PARTY_PASS','DRL_SQUAD_END_PASS') }
    elseif ($Legacy) { @('DRL_SLOTS_PASS','DRL_TACTICS_PASS','DRL_PRIZES_PASS','DRL_LEGACY_PASS') }
    elseif ($Parity) { @('DRL_AGENDA_PASS','DRL_COMMERCE_PASS','DRL_WEATHER_PASS','DRL_TARGETS_PASS','DRL_REEL_END') }
    elseif ($Intro) { 'DRL_FOREST_PASS' }
    else { 'DRL_REEL_END' }
foreach ($pass in $required) {
    if (!($events -match $pass)) { throw "$chapter did not complete $pass. See $log" }
}
Get-ChildItem -LiteralPath $shots -Filter "*.png" | Measure-Object -Property Length -Sum | Select-Object Count,Sum
