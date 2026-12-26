param([switch]$Display,[string]$Ffmpeg,[string]$GamePath,[string]$Electron)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if ($PSBoundParameters.ContainsKey('GamePath')) {
    $program = (Resolve-Path -LiteralPath $GamePath).Path
    $working = Split-Path -Parent $program
    $sample = Join-Path $working 'ExampleMod'
    $shortSounds = Join-Path $working 'ShortSounds'
} else {
    $program = (Resolve-Path -LiteralPath (Join-Path $env:GODOT4_MONO_DIR 'Godot_v4.8-stable_mono_win64_console.exe')).Path
    $working = $root
    $sample = Join-Path $root 'Docs\ExampleMod'
    $shortSounds = Join-Path $root 'Sound'
}
# Use the documented example in a new directory. No installed mods or player saves are touched.
$work = Join-Path $root ('.local\extensions-' + [Guid]::NewGuid().ToString('N'))
$pack = Join-Path $work 'Mods\ExampleMod'
$tracks = Join-Path $work 'Soundtrack'
$art = Join-Path $pack 'assets\Art'
[System.IO.Directory]::CreateDirectory($art) | Out-Null
[System.IO.Directory]::CreateDirectory($tracks) | Out-Null
Copy-Item -LiteralPath (Join-Path $sample 'mod.manifest.json') -Destination $pack
Copy-Item -LiteralPath (Join-Path $sample 'config') -Destination $pack -Recurse
Copy-Item -LiteralPath (Join-Path $root 'Art\Ashford.png') -Destination (Join-Path $art 'Dawn.png')
$manifest = Join-Path $pack 'mod.manifest.json'
$example = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
$example.files += 'config/TownNarrative.json'
$example | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding utf8
'{"ashford":[{},{},{},{},{"text":"春天。<br/>雨停了。"}]}' | Set-Content -LiteralPath (Join-Path $pack 'config/TownNarrative.json') -Encoding utf8
# Exercise all three channels using only the game's four short effects, in the dummy driver.
$names = [ordered]@{
    bgm_title = 'Click.wav'
    bgm_town_ashford = 'Cut.wav'
    ashford_village = 'Treasure.wav'
    city = 'Click.wav'
    bgm_battle_normal = 'Impact.wav'
    sfx_title_start = 'Treasure.wav'
    sfx_ui_achievement = 'Treasure.wav'
    sfx_encounter = 'Impact.wav'
    sfx_defend = 'Treasure.wav'
    sfx_skill_whirlwind_slash = 'Cut.wav'
    sfx_status_buff = 'Impact.wav'
    voice_dragon = 'Treasure.wav'
    heartbeat = 'Click.wav'
    critical_alarm = 'Impact.wav'
}
foreach ($file in ($names.Values | Sort-Object -Unique)) {
    Copy-Item -LiteralPath (Join-Path $root "Sound\$file") -Destination $tracks
}
if ($PSBoundParameters.ContainsKey('Ffmpeg')) {
    # Exercise the two compressed decoders with existing effects in the isolated pack.
    foreach ($pair in @(@('bgm_town_ashford','Cut.ogg','libvorbis'),@('city','Click.mp3','libmp3lame'))) {
        $cue,$target,$codec = $pair
        & $Ffmpeg -v error -nostdin -i (Join-Path $tracks $names[$cue]) -c:a $codec (Join-Path $tracks $target)
        if ($LASTEXITCODE -ne 0) { throw "Cannot encode test fixture $target." }
        $names[$cue] = $target
    }
}
$names['sfx_ui_confirm'] = $names['bgm_town_ashford']
$names['sfx_ui_menu_open'] = $names['city']
$names | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $tracks 'manifest.json') -Encoding utf8
foreach ($marker in 'DRL_PACK_PASS','DRL_STARTUP_FAIL','DRL_SAFE_PASS') {
    if ($marker -eq 'DRL_STARTUP_FAIL') {
        # A declared but absent track must stop startup. Leave the broken manifest
        # in place to verify the explicit safe-mode switch on the next launch.
        $names['bgm_zone_peak'] = 'missing-track.ogg'
        $names | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $tracks 'manifest.json') -Encoding utf8
    }
    $log = Join-Path $work "$marker.log"
    $arguments = @('--audio-driver','Dummy','--verbose','--log-file',('"{0}"' -f $log),'--quit-after','4000')
    if (!$Display) { $arguments += '--headless' }
    $arguments += @('--','--forest-test',('"--test-pack={0}"' -f $work))
    if ($marker -eq 'DRL_SAFE_PASS') { $arguments += '--safe-mode' }
    elseif ($Display -and $marker -eq 'DRL_PACK_PASS') { $arguments += ('"--capture={0}"' -f $work) }
    $process = Start-Process -FilePath $program -WorkingDirectory $working -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    $events = Get-Content -LiteralPath $log
    if ($marker -eq 'DRL_STARTUP_FAIL') {
        if ($process.ExitCode -ne 1 -or !($events -match 'DRL_STARTUP_FAIL.*missing-track\.ogg') -or
            $events -match 'DRL_READY' -or @($events -match '^(ERROR|WARNING):').Count -ne 1) {
            throw "Missing track did not stop startup with a file diagnostic. See $log"
        }
        Write-Output 'DRL_REJECT_PASS missing audio path blocked startup'
        continue
    }
    $events | Select-String 'DRL_.*PASS|^ERROR:|^WARNING:' -CaseSensitive
    if ($process.ExitCode -ne 0 -or $events -match 'ERROR:|WARNING:' -or !($events -match $marker) -or !($events -match 'DRL_PASS')) {
        throw "Extension test failed. See $log"
    }
    if ($marker -eq 'DRL_PACK_PASS' -and !($events -match 'DRL_NARRATIVE_PASS')) {
        throw "Missing town narrative reload check in $log"
    }
    if ($marker -eq 'DRL_PACK_PASS' -and !($events -match 'DRL_OVERLAY_PASS')) {
        throw "Missing mixed native and external audition checks in $log"
    }
    if ($marker -eq 'DRL_PACK_PASS' -and !($events -match 'DRL_ALERT_PASS')) {
        throw "Missing low-health feedback checks in $log"
    }
    if ($Display -and $marker -eq 'DRL_PACK_PASS' -and !($events -match 'DRL_WINDOW_PASS')) {
        throw "Display test incomplete. See $log"
    }
}

# Same nine files as the Electron test, plus unbundled PNG overrides from
# the game art and the four optional short recordings in a separate profile.
$second = Join-Path $work 'original'
$shortPack = Join-Path $second 'Soundtrack'
[System.IO.Directory]::CreateDirectory($shortPack) | Out-Null
foreach ($file in 'manifest.json','Click.wav','Cut.wav','Impact.wav','Treasure.wav') {
    $path = Join-Path $shortSounds $file
    if ((Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath (Join-Path $root "Sound\$file")).Hash) {
        throw "ShortSounds content changed: $file"
    }
    Copy-Item -LiteralPath $path -Destination $shortPack
}
$mods = Join-Path $second 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'OriginalMod') -Destination $mods -Recurse
$images = Join-Path $mods 'OriginalMod\assets\images'
foreach ($pair in @(@('zones\woods','Wilds'),@('npc\npc_martha','Ashford'),@('weapons\ash','Blade'),@('enemies\ash_wolf','Voidling'),@('zones\ashford_card','Dawn'))) {
    $file = Join-Path $images ($pair[0]+'.png')
    [System.IO.Directory]::CreateDirectory((Split-Path -Parent $file)) | Out-Null
    Copy-Item -LiteralPath (Join-Path $root ('Art\'+$pair[1]+'.png')) -Destination $file
}
function Test-OriginalDataPack([string]$Directory, [string]$Scenario, [string]$Marker, [switch]$StoryArt, [switch]$English, [string]$ForgeDigest, [string]$AddonDigest, [string]$LensDigest, [string]$PageDigest) {
    $run = if ($English) { "$Scenario.en" } else { $Scenario }
    $log = Join-Path $Directory "$run.log"
    # Embedded audio advances in wall-clock time even under the dummy driver.
    $fpsSwitch = if ($Scenario -eq 'movies') { '--max-fps' } else { '--fixed-fps' }
    $arguments = @('--audio-driver','Dummy',$fpsSwitch,'60','--verbose','--log-file',('"{0}"' -f $log),'--quit-after','4000')
    if (!$Display) { $arguments += '--headless' }
    if ($Display) { $arguments += @('--windowed','--resolution','1280x720') }
    $arguments += @('--','--forest-test',"--$Scenario-test",('"--test-pack={0}"' -f $Directory))
    if ($ForgeDigest) { $arguments += "--test-forge-sha256=$ForgeDigest" }
    $runtime=@{}
    if ($AddonDigest) {
        $arguments += "--test-anvil-sha256=$AddonDigest"
        $runtime.Environment=@{ DRL_ELECTRON=$addonRuntime }
    }
    if ($LensDigest) {
        $arguments += @("--test-lens-sha256=$LensDigest","--test-page-sha256=$PageDigest")
        $runtime.Environment=@{ DRL_ELECTRON=$addonRuntime }
    }
    if ($StoryArt) { $arguments += '--beacon-art' }
    if ($English) { $arguments += '--english' }
    if ($Display) {
        $shots = if ($English) { Join-Path $Directory 'English' } else { $Directory }
        $arguments += ('"--capture={0}"' -f $shots)
    }
    $process = Start-Process -FilePath $program -WorkingDirectory $working -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait @runtime
    $events = Get-Content -LiteralPath $log
    $events | Select-String 'DRL_.*PASS|^ERROR:|^WARNING:' -CaseSensitive
    $errors = @($events -cmatch '^ERROR:')
    $expected = $Scenario -in 'tide-fault','cinder-fault','anvil-fault'
    if ($expected) {
        $diagnostic = if ($Scenario -eq 'tide-fault') { 'bell\.lua / onBossTurn.*second tide test fault' }
                      elseif ($Scenario -eq 'anvil-fault') { 'TestHook\.node / onBossTurn.*ABI 119.*anvil turn test fault' }
                      else { 'forge\.js / onBossTurn.*forge test fault' }
        if ($errors.Count -ne 1 -or $errors[0] -notmatch "^ERROR: DRL_SCRIPT_FAIL.*$diagnostic") {
            throw "Expected a single onBossTurn diagnostic. See $log"
        }
    }
    if ($process.ExitCode -ne 0 -or (!$expected -and $errors.Count -ne 0) -or
        $events -match 'WARNING:|Leaked instance|resources still in use' -or
        !($events -match $Marker) -or !($events -match 'DRL_PASS')) {
        throw "Original mod walkthrough failed. See $log"
    }
    if ($ForgeDigest -and (!($events -match 'DRL_PLUGIN_CONSENT_PASS') -or !($events -match 'native=True'))) {
        throw "Missing DLL approval evidence in $log"
    }
    if ($AddonDigest -and !($events -match 'DRL_PLUGIN_CONSENT_PASS Anvil(Plugin|Fault)/native/.*\.node')) {
        throw "Missing addon approval in $log"
    }
    if ($LensDigest -and (!($events -match '^DRL_PLUGIN_CONSENT_PASS LanternMod/native/Lens\.node') -or
        !($events -match '^DRL_PLUGIN_CONSENT_PASS LanternMod/web/lantern\.html'))) {
        throw "Missing LanternMod approval in $log"
    }
    if ($Scenario -eq 'beacon' -and (
        @($events -match 'DRL_CLIP skill_lantern ').Count -ne 1 -or
        !($events -match 'DRL_CLIP skill_lantern skip ') -or !($events -match 'DRL_CLIP skill_anchor finish '))) {
        throw "Missing or repeated skill cinematic in $log"
    }
    if ($English -and !($events -match 'DRL_ENGLISH_PASS')) { throw "Missing English check in $log" }
    Write-Output "Verified $run under $Directory"
}
Test-OriginalDataPack $second 'original-mod' 'DRL_ORIGINAL_MOD_PASS'
Test-OriginalDataPack $second 'original-mod' 'DRL_ORIGINAL_MOD_PASS' -English
$ranks = Join-Path $work 'ranks'
$mods = Join-Path $ranks 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'PatrolMod') -Destination $mods -Recurse
Test-OriginalDataPack $ranks 'ranks' 'DRL_RANKS_PASS'
Test-OriginalDataPack $ranks 'ranks' 'DRL_RANKS_PASS' -English
$inline = Join-Path $work 'inline'
$storyDir = Join-Path $inline 'Mods\Drift'
[System.IO.Directory]::CreateDirectory((Join-Path $storyDir 'config')) | Out-Null
[System.IO.File]::WriteAllText((Join-Path $storyDir 'mod.manifest.json'),'{"files":["Story_Drift.json"]}')
Copy-Item -LiteralPath (Join-Path $root 'Tests\Fixtures\Story_Drift.json') -Destination (Join-Path $storyDir 'config')
Test-OriginalDataPack $inline 'inline' 'DRL_INLINE_PASS' -English
$tide = Join-Path $work 'tide-shipped'
$mods = Join-Path $tide 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'TideMod') -Destination $mods -Recurse
Test-OriginalDataPack $tide 'tide' 'DRL_TIDE_PASS'
Test-OriginalDataPack $tide 'tide' 'DRL_TIDE_PASS' -English

# Only grant consent for the local build of the example. Never authorize a
# DLL based on a value supplied by the mod or the package under test.
$native=Join-Path $root '.local\native'
$samples=Split-Path -Parent $sample
$digest=(Get-FileHash -LiteralPath (Join-Path $native 'Forge.dll') -Algorithm SHA256).Hash
if ($PSBoundParameters.ContainsKey('GamePath')) {
    foreach ($name in 'Forge.dll','DragonRidge.PluginHost.exe') {
        $shipped=if ($name -eq 'Forge.dll') { Join-Path $working "ForgePlugin\native\$name" } else { Join-Path $working $name }
        if ((Get-FileHash -LiteralPath $shipped).Hash -ne (Get-FileHash -LiteralPath (Join-Path $native $name)).Hash) {
            throw "Exported $name does not match the locally built file."
        }
    }
}

# Only the binaries we just compiled are eligible for automated approval.
if ($PSBoundParameters.ContainsKey('Electron')) {
    $addonRuntime=(Resolve-Path -LiteralPath $Electron).Path
    $lantern=Join-Path $work 'lantern'
    $mods=Join-Path $lantern 'Mods'
    [IO.Directory]::CreateDirectory($mods)|Out-Null
    foreach ($packName in 'CinderMod','LanternMod') {
        Copy-Item -LiteralPath "$samples\$packName" -Destination $mods -Recurse
    }
    $lens=Join-Path $native 'Lens.node'
    if (!$PSBoundParameters.ContainsKey('GamePath')) {
        Copy-Item -LiteralPath $lens -Destination "$mods\LanternMod\native"
    }
    $lights=@{
        LensDigest=(Get-FileHash -LiteralPath $lens).Hash
        PageDigest=(Get-FileHash -LiteralPath "$root\Docs\LanternMod\web\lantern.html").Hash
    }
    if ((Get-FileHash -LiteralPath "$mods\LanternMod\native\Lens.node").Hash -ne $lights.LensDigest -or
        (Get-FileHash -LiteralPath "$mods\LanternMod\web\lantern.html").Hash -ne $lights.PageDigest) {
        throw 'Lantern files differ from the approved local build.'
    }
    Test-OriginalDataPack $lantern 'lantern' 'DRL_LANTERN_PASS bonus=8 energy=22 phases=3' @lights
    Test-OriginalDataPack $lantern 'lantern' 'DRL_LANTERN_PASS bonus=8 energy=22 phases=3' @lights -English
    $nodeFile=Join-Path $native 'Anvil.node'
    $addonHash=(Get-FileHash -LiteralPath $nodeFile).Hash
    foreach ($kind in 'single','both','fault') {
        $dir=Join-Path $work "anvil-$kind"
        $mods=Join-Path $dir 'Mods'
        [IO.Directory]::CreateDirectory($mods)|Out-Null
        Copy-Item -LiteralPath "$samples\CinderMod" -Destination $mods -Recurse
        if ($kind -eq 'fault') {
            $fixture=Join-Path $native 'TestHook.node'
            [IO.Directory]::CreateDirectory("$mods\AnvilFault\native")|Out-Null
            Copy-Item -LiteralPath $fixture -Destination "$mods\AnvilFault\native"
            [IO.File]::WriteAllText("$mods\AnvilFault\mod.manifest.json",'{"nativePlugins":["TestHook.node"],"priority":70}')
            Test-OriginalDataPack $dir 'anvil-fault' 'DRL_ADDON_FAULT_PASS' -AddonDigest (Get-FileHash -LiteralPath $fixture).Hash -English
        } else {
            Copy-Item -LiteralPath "$samples\AnvilPlugin" -Destination $mods -Recurse
            if (!$PSBoundParameters.ContainsKey('GamePath')) {
                Copy-Item -LiteralPath $nodeFile -Destination "$mods\AnvilPlugin\native"
            }
            if ((Get-FileHash -LiteralPath "$mods\AnvilPlugin\native\Anvil.node").Hash -ne $addonHash) {
                throw 'Exported Anvil.node does not match the local build.'
            }
            $auth=@{ AddonDigest=$addonHash }
            if ($kind -eq 'both') {
                Copy-Item -LiteralPath "$samples\ForgePlugin" -Destination $mods -Recurse
                if (!$PSBoundParameters.ContainsKey('GamePath')) {
                    Copy-Item -LiteralPath "$native\Forge.dll" -Destination "$mods\ForgePlugin\native"
                }
                $auth.ForgeDigest=$digest
            }
            Test-OriginalDataPack $dir 'anvil' 'DRL_ADDON_PASS' @auth
            Test-OriginalDataPack $dir 'anvil' 'DRL_ADDON_PASS' @auth -English
        }
    }
}

foreach ($mode in 'mixed','plain','fault') {
    $directory=Join-Path $work "forge-$mode"
    $mods=Join-Path $directory 'Mods'
    [IO.Directory]::CreateDirectory($mods)|Out-Null
    Copy-Item -LiteralPath "$samples\CinderMod" -Destination $mods -Recurse
    if ($mode -eq 'mixed') {
        Copy-Item -LiteralPath "$samples\ForgePlugin" -Destination $mods -Recurse
        if (!$PSBoundParameters.ContainsKey('GamePath')) {
            Copy-Item -LiteralPath "$native\Forge.dll" -Destination "$mods\ForgePlugin\native\Forge.dll"
        }
        foreach ($route in 'cinder','sentry') {
            Test-OriginalDataPack $directory $route 'DRL_FORGE_PASS' -ForgeDigest $digest
            Test-OriginalDataPack $directory $route 'DRL_FORGE_PASS' -ForgeDigest $digest -English
        }
    } elseif ($mode -eq 'plain') {
        Test-OriginalDataPack $directory 'furnace' 'DRL_FORGE_PASS'
        Test-OriginalDataPack $directory 'furnace' 'DRL_FORGE_PASS' -English
    } else {
        $source=Join-Path $mods 'CinderMod\js\forge.js'
        Add-Content -LiteralPath $source -Encoding UTF8 -Value 'drl.on("onBossTurn", c => { if (c.phaseTurn === 2) throw new Error("forge test fault"); });'
        Test-OriginalDataPack $directory 'cinder-fault' 'DRL_JS_FAULT_PASS' -English
    }
}

$fault = Join-Path $work 'tide-failure'
$mods = Join-Path $fault 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'TideMod') -Destination $mods -Recurse
@'

drl.on("onBossTurn",function(ctx)
    if ctx.phaseTurn == 2 then
        local lines = {"second tide test fault [b]literal[/b]"}
        for i = 1,18 do lines[#lines+1] = "detail " .. i end
        error(table.concat(lines,"\n"))
    end
end)
'@ | Add-Content -LiteralPath (Join-Path $mods 'TideMod/lua/bell.lua') -Encoding UTF8
Test-OriginalDataPack $fault 'tide-fault' 'DRL_SCRIPT_FAULT_PASS' -English
$plainBeacon = Join-Path $work 'beacon-shipped'
$mods = Join-Path $plainBeacon 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'BeaconMod') -Destination $mods -Recurse
Test-OriginalDataPack $plainBeacon 'beacon' 'DRL_BEACON_PASS'
$beacon = Join-Path $work 'beacon'
$mods = Join-Path $beacon 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'BeaconMod') -Destination $mods -Recurse
$book = Join-Path $mods 'BeaconMod\config\Story_Beacon.json'
$story = Get-Content -LiteralPath $book -Raw -Encoding UTF8 | ConvertFrom-Json
$story.story_beacon.art = 'story/river'
$story.story_beacon.nodes.river.duration = '650'
[System.IO.File]::WriteAllText($book,($story | ConvertTo-Json -Depth 18))
$backdrops = Join-Path $mods 'BeaconMod\assets\images\story'
[System.IO.Directory]::CreateDirectory($backdrops) | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'Art\Whisper.png') -Destination (Join-Path $backdrops 'river.png')
Test-OriginalDataPack $beacon 'beacon' 'DRL_BEACON_PASS' -StoryArt

# The shipped example uses built-in themes. Exercise separate image files in a
# second isolated copy, keeping both the sample folder and the first run intact.
$sites = Join-Path $work 'sites'
$mods = Join-Path $sites 'Mods'
[System.IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $sample) 'PatrolMod') -Destination $mods -Recurse
$layout = Join-Path $mods 'PatrolMod\config\TownConfig.json'
$towns = Get-Content -LiteralPath $layout -Raw -Encoding UTF8 | ConvertFrom-Json
$towns.pinepost.PSObject.Properties.Remove('backgroundKey')
$towns.pinepost.zones[0].PSObject.Properties.Remove('backgroundKey')
[System.IO.File]::WriteAllText($layout,($towns | ConvertTo-Json -Depth 15))
$images = Join-Path $mods 'PatrolMod\assets\images\zones'
[System.IO.Directory]::CreateDirectory($images) | Out-Null
foreach ($pair in @(@('pinepost','Boulder'),@('mist_road','Pass'),@('pinepost_card','Dawn'))) {
    Copy-Item -LiteralPath (Join-Path $root ('Art\'+$pair[1]+'.png')) -Destination (Join-Path $images ($pair[0]+'.png'))
}
Test-OriginalDataPack $sites 'site-art' 'DRL_SITE_ART_PASS'

$cinema = Join-Path $work 'movies'
$actor = Join-Path $cinema 'Mods\MoviePack'
$movieDir = Join-Path $actor 'assets\skillvfx'
[System.IO.Directory]::CreateDirectory($movieDir) | Out-Null
$config = Join-Path $actor 'config'
[System.IO.Directory]::CreateDirectory($config) | Out-Null
'{"files":["HeroConfig.json","GameParams.json","SkillConfig.json","SkillCinematicConfig.json","EnemyTemplateConfig.json","EnemyPoolConfig.json"]}' |
    Set-Content -LiteralPath (Join-Path $actor 'mod.manifest.json') -Encoding utf8
'{"6":{"value":"15"}}' | Set-Content -LiteralPath (Join-Path $config 'HeroConfig.json') -Encoding utf8
'{"36":{"value":"100"}}' | Set-Content -LiteralPath (Join-Path $config 'GameParams.json') -Encoding utf8
'{"skill_legend_strike":{"energyCost":"5"}}' | Set-Content -LiteralPath (Join-Path $config 'SkillConfig.json') -Encoding utf8
'{"shadow_slime":{"hp":5000,"atk":0}}' | Set-Content -LiteralPath (Join-Path $config 'EnemyTemplateConfig.json') -Encoding utf8
'{"woods":{"enemies":"shadow_slime|1"}}' | Set-Content -LiteralPath (Join-Path $config 'EnemyPoolConfig.json') -Encoding utf8
Copy-Item -LiteralPath (Join-Path $root 'Clips\skill_dragon_awakening.ogv') -Destination (Join-Path $movieDir 'wind.ogv')
$previousEncoder = $env:DRAGONRIDGE_FFMPEG
$withImport = $PSBoundParameters.ContainsKey('Ffmpeg')
try {
    if ($withImport) {
        $env:DRAGONRIDGE_FFMPEG = (Get-Command -Name $Ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
        $movie = 'forest cut.mp4'
        $originalMovie = Join-Path $root '..\DragonRidgeLegend_Data\StreamingAssets\assets\skillvfx\skill_last_stand.mp4'
    } else {
        $movie = 'forest cut.ogv'
        $originalMovie = Join-Path $root 'Clips\skill_last_stand.ogv'
    }
    Copy-Item -LiteralPath $originalMovie -Destination (Join-Path $movieDir $movie)
    @{skill_dragon_awakening=@{file=$movie;muted=$true}; skill_legend_strike=@{file='wind.ogv';muted=$false}} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $config 'SkillCinematicConfig.json') -Encoding utf8
    Test-OriginalDataPack $cinema 'movies' 'DRL_MOVIES_PASS'
    $log = Get-Content -LiteralPath (Join-Path $cinema 'movies.log')
    if (!($log -match 'DRL_CLIP Awaken finish') -or !($log -match 'DRL_CLIP Legend skip') -or
        ($withImport -and !($log -match 'DRL_MP4_PASS'))) { throw 'Missing movie playback checks' }
} finally {
    $env:DRAGONRIDGE_FFMPEG = $previousEncoder
}
