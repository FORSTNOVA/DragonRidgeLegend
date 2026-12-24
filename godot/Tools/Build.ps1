param([switch]$Export)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if ([string]::IsNullOrWhiteSpace($env:GODOT4_MONO_DIR)) {
    throw 'Set GODOT4_MONO_DIR to the extracted Godot 4.8 .NET Windows x64 directory. See godot/README.md.'
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$godot = (Resolve-Path -LiteralPath (Join-Path $env:GODOT4_MONO_DIR 'Godot_v4.8-stable_mono_win64_console.exe')).Path
if (!(Test-Path -LiteralPath (Join-Path $env:GODOT4_MONO_DIR 'GodotSharp\Tools\nupkgs\Godot.NET.Sdk.4.8.0.nupkg'))) {
    throw "Godot.NET.Sdk.4.8.0 is missing from $env:GODOT4_MONO_DIR\GodotSharp\Tools\nupkgs"
}
Push-Location -LiteralPath $root
try {
    dotnet build DragonRidge.csproj --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw 'C# build failed' }
    dotnet run --project Tests\Forest.Tests.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Campaign logic tests failed' }
    & $godot --headless --language en --import
    if ($LASTEXITCODE -ne 0) { throw 'Resource import failed' }
    $result = & $godot --headless --verbose --quit-after 14000 -- --forest-test 2>&1
    $exitCode = $LASTEXITCODE
    $result | Select-String -Pattern 'DRL_|ERROR:|WARNING:'
    if ($exitCode -ne 0 -or ($result -match 'ERROR:|WARNING:')) { throw 'Godot playthrough failed' }
    foreach ($pass in 'DRL_PASS','DRL_FOREST_PASS','DRL_RESUME_PASS','DRL_CAMPAIGN_PASS','DRL_TRIAL_PASS','DRL_PAGES_PASS','DRL_PARTY_PASS','DRL_SQUAD_END_PASS','DRL_KEYS_PASS') {
        if (!($result -match $pass)) { throw "Godot did not complete $pass" }
    }
    $party = & $godot --headless --verbose --quit-after 7000 -- --forest-test --party-reel 2>&1
    $exitCode = $LASTEXITCODE
    $party | Select-String -Pattern 'DRL_|ERROR:|WARNING:'
    if ($exitCode -ne 0 -or ($party -match 'ERROR:|WARNING:')) { throw 'Godot party walkthrough failed' }
    foreach ($pass in 'DRL_PASS','DRL_WEEK_PASS','DRL_BOND_PASS','DRL_PARTY_PASS','DRL_SQUAD_END_PASS') {
        if (!($party -match $pass)) { throw "Party walkthrough did not complete $pass" }
    }
    if ($Export) {
        & $godot --headless --language en --export-release 'Windows Desktop' playtest/DragonRidge.exe
        if ($LASTEXITCODE -ne 0) { throw 'Windows export failed' }
        & "$PSScriptRoot\Bundle.ps1"
    }
}
finally { Pop-Location }
