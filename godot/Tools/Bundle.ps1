param([switch]$IncludeAddon)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$game = Join-Path $root 'playtest'
$runtime = Join-Path $game 'data_DragonRidge_windows_x86_64'
foreach ($library in 'KeraLua.dll','lua54.dll','Jint.dll','Acornima.dll') {
    if (!(Test-Path -LiteralPath (Join-Path $runtime $library) -PathType Leaf)) {
        throw "Missing script runtime in the Windows export: $library"
    }
}
$cfg = Get-Content -LiteralPath (Join-Path $runtime 'DragonRidge.runtimeconfig.json') -Raw | ConvertFrom-Json
$version = $cfg.runtimeOptions.includedFrameworks[0].version
$packages = dotnet nuget locals global-packages --list --force-english-output
if ($LASTEXITCODE -ne 0 -or $packages -notmatch '^global-packages:\s*(.+)$') {
    throw "Cannot resolve NuGet global package directory from: $packages"
}
$nuget = Join-Path $Matches[1] "microsoft.netcore.app.runtime.win-x64\$version"
$licenses = Join-Path $game 'Licenses'
[System.IO.Directory]::CreateDirectory($licenses) | Out-Null
foreach ($name in @('Attribution.txt','Godot.txt','OFL-Sans.txt','OFL-Serif.txt','Lua.txt','KeraLua.txt','Jint.txt','Acornima.txt')) {
    Copy-Item -LiteralPath (Join-Path $root "Docs\$name") -Destination $licenses
}
Copy-Item -LiteralPath (Join-Path $nuget 'LICENSE.TXT') -Destination (Join-Path $licenses 'DotNet-License.txt')
Copy-Item -LiteralPath (Join-Path $nuget 'THIRD-PARTY-NOTICES.TXT') -Destination (Join-Path $licenses 'DotNet-Notices.txt')
$guides=@('QuickStart.en.md','Extensions.md','StorySkills.md','TideMod.md','CinderMod.md','Anvil.md','Lantern.md','Parity.md')
$addons=@('AnvilPlugin','LanternMod')
Copy-Item -LiteralPath (Join-Path $root 'Docs\试玩说明.txt') -Destination $game
# Keep the source build instructions offline without copying the entire
# repository overview and its gallery into both Windows distributions.
$readme=[IO.File]::ReadAllText((Join-Path $root 'README.md'))
$build=[regex]::Match($readme,'(?ms)^## 从源码运行\r?\n.*?^## 可选的 Electron 扩展构建\r?\n.*?(?=^## )')
if (!$build.Success) { throw 'Missing build instructions in godot/README.md.' }
[IO.File]::WriteAllText((Join-Path $game 'Build.md'),$build.Value.Replace('](Docs/',']('))
foreach ($document in $guides) {
    $content=[IO.File]::ReadAllText((Join-Path $root "Docs\$document")).Replace('](../README.md#','](Build.md#')
    if (!$IncludeAddon) {
        foreach ($name in $addons) {
            $content=$content.Replace("]($name/","](PluginSources/$name/")
        }
    }
    [IO.File]::WriteAllText((Join-Path $game $document),$content)
}
$images=Join-Path $game 'screenshots'
[IO.Directory]::CreateDirectory($images) | Out-Null
$offlineFiles=@()
foreach ($image in 'Lantern.png','Lantern.en.png','PageConsent.png','PageConsent.en.png') {
    Copy-Item -LiteralPath (Join-Path $root "Docs\screenshots\$image") -Destination $images
    $offlineFiles+=Join-Path $images $image
}
# Keep the tutorial next to the executable, outside the auto-loaded Mods folder.
$example = Join-Path $game 'ExampleMod'
[System.IO.Directory]::CreateDirectory((Join-Path $example 'config')) | Out-Null
foreach ($sample in 'mod.manifest.json','config\EnemyTemplateConfig.json') {
    Copy-Item -LiteralPath (Join-Path $root "Docs\ExampleMod\$sample") -Destination (Join-Path $example $sample)
}
$examples=@('OriginalMod','PatrolMod','BeaconMod','TideMod','CinderMod','ForgePlugin')
# A build without Electron carries source files only, outside the
# ready-to-copy examples. A prior build's binaries must never cross over.
foreach ($name in $examples+$addons) {
    $folder=if (!$IncludeAddon -and $name -in $addons) { "PluginSources\$name" } else { $name }
    $original = Join-Path $root "Docs\$name"
    foreach ($file in Get-ChildItem -LiteralPath $original -File -Recurse | Where-Object { $_.Extension -in '.json','.lua','.js','.h','.c','.cpp','.html' }) {
        $target = Join-Path (Join-Path $game $folder) $file.FullName.Substring($original.Length + 1)
        [System.IO.Directory]::CreateDirectory((Split-Path -Parent $target)) | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target
        if (!$IncludeAddon -and $name -in $addons) { $offlineFiles+=$target }
    }
}
Copy-Item -LiteralPath (Join-Path $root '.local\native\DragonRidge.PluginHost.exe') -Destination $game
Copy-Item -LiteralPath (Join-Path $root '.local\native\Forge.dll') -Destination (Join-Path $game 'ForgePlugin\native')
if ($IncludeAddon) {
    Copy-Item -LiteralPath (Join-Path $root '.local\native\Anvil.node') -Destination (Join-Path $game 'AnvilPlugin\native')
    Copy-Item -LiteralPath (Join-Path $root '.local\native\Lens.node') -Destination (Join-Path $game 'LanternMod\native')
}
Copy-Item -LiteralPath (Join-Path $root 'Tools\ExportWebSave.js') -Destination $game
# Earlier Godot recordings are an opt-in overlay, not a second copy in the PCK.
$effects = Join-Path $game 'ShortSounds'
[System.IO.Directory]::CreateDirectory($effects) | Out-Null
foreach ($file in 'manifest.json','Click.wav','Cut.wav','Impact.wav','Treasure.wav') {
    Copy-Item -LiteralPath (Join-Path $root "Sound\$file") -Destination $effects
}
$inputs = @('DragonRidge.exe','DragonRidge.PluginHost.exe','DragonRidge.pck','data_DragonRidge_windows_x86_64','Licenses','试玩说明.txt','Build.md','screenshots','ExampleMod','ExportWebSave.js','ShortSounds') + $guides + $examples
$offlineFolders=@($images)
if ($IncludeAddon) { $inputs+=$addons } else {
    $inputs+='PluginSources'
    $offlineFolders+=Join-Path $game 'PluginSources'
}
# Never distribute extra local screenshots or stale plugin binaries.
foreach ($asset in Get-ChildItem -LiteralPath $offlineFolders -File -Recurse) {
    if ($asset.FullName -notin $offlineFiles) { throw "Unexpected portable documentation file: $($asset.FullName)" }
}
$inputs = $inputs |
    ForEach-Object { (Resolve-Path -LiteralPath (Join-Path $game $_)).Path }
$zip = Join-Path $root 'Docs\DragonRidge-Win64.zip'
Compress-Archive -LiteralPath $inputs -DestinationPath $zip -CompressionLevel Optimal -Force
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $expected = Get-ChildItem -LiteralPath $inputs -File -Recurse
    if ($archive.Entries.Count -ne $expected.Count) { throw 'File count mismatch in the portable release.' }
    foreach ($item in $archive.Entries) {
        $path = Join-Path $game $item.FullName
        $sourceHash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        $stream = $item.Open()
        try { $packagedHash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
        finally { $stream.Dispose() }
        if ($sourceHash -ne $packagedHash) { throw "Archive mismatch for $path" }
    }
    foreach ($name in $guides+'Build.md') {
        $guide=[IO.File]::ReadAllText((Join-Path $game $name))
        foreach ($link in [regex]::Matches($guide,'\]\((?!https?://|mailto:|#)([^)#]+)')) {
            $target=[Uri]::UnescapeDataString($link.Groups[1].Value)
            if (!$archive.GetEntry($target)) { throw "Broken portable link in $name to $target" }
        }
    }
    "Verified $($archive.Entries.Count) files in $zip"
}
finally { $archive.Dispose() }
Get-FileHash -Algorithm SHA256 -LiteralPath $zip
