param(
    [switch]$Export,[switch]$StressExit,[switch]$CompareOriginal,
    [string]$Electron,[string]$ElectronHeaders,[string]$ElectronArchive
)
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
$addons=$PSBoundParameters.ContainsKey('Electron')
if ($addons -ne $PSBoundParameters.ContainsKey('ElectronHeaders')) {
    throw 'Supply -Electron and -ElectronHeaders together to test .node plugins.'
}
if ($PSBoundParameters.ContainsKey('ElectronArchive') -and !($Export -and $addons)) {
    throw '-ElectronArchive requires -Export, -Electron and -ElectronHeaders.'
}
$compilerArgs=@{}
$testArgs=@{}
if ($addons) {
    $compilerArgs.ElectronHeaders=(Resolve-Path -LiteralPath $ElectronHeaders).Path
    $testArgs.Electron=(Resolve-Path -LiteralPath $Electron).Path
}
if ($PSBoundParameters.ContainsKey('ElectronArchive')) {
    $archive=(Resolve-Path -LiteralPath $ElectronArchive).Path
}
Push-Location -LiteralPath $root
try {
    if ($CompareOriginal) {
        node Tests/Electron.cjs
        if ($LASTEXITCODE -ne 0) { throw 'Original save format changed' }
        node Tests/WebSave.cjs
        if ($LASTEXITCODE -ne 0) { throw 'Browser export failed' }
        node Tests/OriginalBoss.cjs
        if ($LASTEXITCODE -ne 0) { throw 'Original boss mechanics changed' }
        node Tests/OriginalMods.cjs
        if ($LASTEXITCODE -ne 0) { throw 'Original ModManager rejected included mod' }
        node Tools/Synth.cjs --check
        if ($LASTEXITCODE -ne 0) { throw 'Original audio events changed' }
        node Tests/Story.cjs
        if ($LASTEXITCODE -ne 0) { throw 'Original data or JavaScript reference results changed' }
        dotnet run --project Tests\Forest.Tests.csproj -c Release -- --mod-fields
        if ($LASTEXITCODE -ne 0) { throw 'Mod field comparison failed' }
    }
    & "$PSScriptRoot\BuildPlugins.ps1" -TestFixtures @compilerArgs
    dotnet run --project Tests\Forest.Tests.csproj -- --plugins "$root\.local\native"
    if ($LASTEXITCODE -ne 0) { throw 'Native plugin tests failed' }
    if ($addons) {
        dotnet run --project Tests\Forest.Tests.csproj -- --addons "$root\.local\native" $testArgs.Electron
        if ($LASTEXITCODE -ne 0) { throw 'Electron addon tests failed' }
        dotnet run --project Tests\Forest.Tests.csproj -- --lantern "$root\.local\native" $testArgs.Electron
        if ($LASTEXITCODE -ne 0) { throw 'Electron session tests failed' }
        if ($CompareOriginal) {
            dotnet run --project Tests\Forest.Tests.csproj -- --original-page "$root\..\src" $testArgs.Electron
            if ($LASTEXITCODE -ne 0) { throw 'Original Electron renderer comparison failed' }
        }
    }
    dotnet build DragonRidge.csproj --verbosity quiet
    if ($LASTEXITCODE -ne 0) { throw 'C# build failed' }
    dotnet run --project Tests\Forest.Tests.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Campaign logic tests failed' }
    & $godot --headless --language en --import
    if ($LASTEXITCODE -ne 0) { throw 'Resource import failed' }
    function Invoke-Playthrough([string]$Name, [string[]]$Flags, [string[]]$Markers, [string[]]$EngineArgs = @()) {
        $result = & $godot --headless --verbose --quit-after 14000 @EngineArgs -- --forest-test @Flags 2>&1
        $exitCode = $LASTEXITCODE
        $result | Select-String -Pattern 'DRL_.*PASS|DRL_CLIP |DRL_FAIL|ERROR:|WARNING:'
        if ($exitCode -ne 0 -or ($result -match 'ERROR:|WARNING:|DRL_FAIL|Leaked instance|resources still in use')) {
            $result | Select-String -Pattern 'DRL_FAIL|^ERROR:|^WARNING:' -Context 0,12
            throw "Godot $Name walkthrough failed"
        }
        foreach ($pass in @('DRL_PASS') + $Markers) {
            if (!($result -match $pass)) { throw "$Name walkthrough did not complete $pass" }
        }
    }
    Invoke-Playthrough 'Campaign' @() @(
        'DRL_FOREST_PASS','DRL_BADGE_PASS','DRL_RESUME_PASS','DRL_CAMPAIGN_PASS','DRL_TRIAL_PASS',
        'DRL_PAGES_PASS','DRL_TOWN_PASS','DRL_SHOWDOWN_PASS','DRL_PARTY_PASS','DRL_SQUAD_END_PASS','DRL_KEYS_PASS'
    )
    Invoke-Playthrough 'Story' @('--story-reel') @('DRL_REEL_END')
    Invoke-Playthrough 'Party' @('--party-reel') @(
        'DRL_WEEK_PASS','DRL_BOND_PASS','DRL_PARTY_PASS','DRL_SQUAD_END_PASS','DRL_REEL_END'
    )
    Invoke-Playthrough 'Legacy' @('--legacy-reel') @(
        'DRL_SLOTS_PASS','DRL_TACTICS_PASS','DRL_PRIZES_PASS','DRL_LEGACY_PASS','DRL_REEL_END',
        'DRL_CLIP Awaken finish','DRL_CLIP Legend finish','DRL_CLIP Counter finish'
    )
    Invoke-Playthrough 'Parity' @('--parity-reel') @(
        'DRL_AGENDA_PASS','DRL_COMMERCE_PASS','DRL_WEATHER_PASS','DRL_TARGETS_PASS','DRL_REEL_END'
    )
    Invoke-Playthrough 'Import' @("--transfer-test=$root\Tests\Fixtures\electron.json") @('DRL_IMPORT_PASS')
    Invoke-Playthrough 'Synthesis' @('--synth-test') @('DRL_SYNTH_PASS')
    Invoke-Playthrough 'TurnStatus' @('--status-test') @('DRL_STATUS_PASS')
    Invoke-Playthrough 'DevConsole' @('--devtools','--console-test') @('DRL_DEV_PASS','DRL_CLIP_PASS','DRL_CLIP Awaken skip')
    # English replays use separate profiles. Cover every built-in UI route and
    # require the in-game locale and text-fit checks as well as completion.
    $fixedClock = @('--fixed-fps','60','--audio-driver','Dummy')
    Invoke-Playthrough 'English campaign' @('--english') @('DRL_ENGLISH_PASS','DRL_PAGES_PASS','DRL_CAMPAIGN_PASS','DRL_KEYS_PASS') $fixedClock
    foreach ($route in 'story-reel','party-reel','parity-reel','legacy-reel','status-test') {
        Invoke-Playthrough "English $route" @('--english',"--$route") @('DRL_ENGLISH_PASS') $fixedClock
    }
    Invoke-Playthrough 'English import' @('--english',"--transfer-test=$root\Tests\Fixtures\electron.json") @('DRL_ENGLISH_PASS','DRL_IMPORT_PASS') $fixedClock
    Invoke-Playthrough 'English console' @('--english','--devtools','--console-test') @('DRL_ENGLISH_PASS','DRL_DEV_PASS') $fixedClock
    if ($StressExit) {
        # Force game time to outrun the dummy mixer. Each iteration has to
        # release the C# bindings cleanly after the in-game pass marker.
        foreach ($n in 1..3) {
            Invoke-Playthrough "Party exit $n" @('--party-reel') @('DRL_SQUAD_END_PASS','Unloading: Finished disposing tracked instances') $fixedClock
            Invoke-Playthrough "Legacy exit $n" @('--legacy-reel') @('DRL_LEGACY_PASS','Unloading: Finished disposing tracked instances') $fixedClock
        }
        # --quit-after bypasses the window close request. Use a separate
        # profile and verify that all three generator playbacks are released.
        $profileRoot = $env:APPDATA
        try {
            $env:APPDATA = Join-Path $root ('.local\exit-' + [Guid]::NewGuid().ToString('N'))
            [IO.Directory]::CreateDirectory($env:APPDATA) | Out-Null
            $forced = & $godot --headless --audio-driver Dummy --verbose --quit-after 80 -- --safe-mode 2>&1
            if ($LASTEXITCODE -ne 0 -or !($forced -match '^DRL_READY ') -or
                $forced -match 'ERROR:|WARNING:|Leaked instance|resources still in use') {
                $forced | Select-String 'DRL_|ERROR:|WARNING:|Leaked instance|resources still in use'
                throw 'Forced exit with active audio failed'
            }
        }
        finally { $env:APPDATA = $profileRoot }
        'DRL_EXIT_PASS 6 fast playthroughs and forced exit with active synthesis'
    }
    & "$PSScriptRoot\TestPacks.ps1" @testArgs
    if ($Export) {
        & $godot --headless --language en --export-release 'Windows Desktop' playtest/DragonRidge.exe
        if ($LASTEXITCODE -ne 0) { throw 'Windows export failed' }
        & "$PSScriptRoot\Bundle.ps1" -IncludeAddon:$addons
        if ($PSBoundParameters.ContainsKey('ElectronArchive')) {
            & "$PSScriptRoot\BundleElectron.ps1" -Distribution $archive -TestedRuntime $testArgs.Electron
        }
    }
}
finally { Pop-Location }
