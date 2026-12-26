param([switch]$TestFixtures,[string]$ElectronHeaders)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$out = Join-Path $root '.local\native'
[IO.Directory]::CreateDirectory($out) | Out-Null
$finder = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $finder -latest -prerelease -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ($LASTEXITCODE -ne 0 -or !$vs) { throw 'Install Visual Studio C++ x64 build tools and the Windows SDK.' }
$version = (Get-Content -LiteralPath (Join-Path $vs 'VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt') -Raw).Trim()
$msvc = Join-Path $vs "VC\Tools\MSVC\$version"
$compiler = (Resolve-Path -LiteralPath (Join-Path $msvc 'bin\Hostx64\x64\cl.exe')).Path
$sdk = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$kit = Get-ChildItem -LiteralPath (Join-Path $sdk 'Lib') -Directory |
    Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'um\x64\kernel32.lib') } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty Name
if (!$kit) { throw 'Windows x64 SDK required.' }
$api = Join-Path $root 'Docs\ForgePlugin\native'
function Build-PluginBinary([string]$source,[string]$name,[string[]]$flags,[string[]]$linkFlags) {
    $stem = [IO.Path]::GetFileNameWithoutExtension($name)
    & $compiler /nologo /W4 /WX /utf-8 /O2 /MT /Brepro @flags "/I$api" "/I$msvc\include" `
        "/I$sdk\Include\$kit\ucrt" "/I$sdk\Include\$kit\um" "/I$sdk\Include\$kit\shared" `
        "/Fo$out\$stem.obj" "/Fe$out\$name" $source /link /Brepro /INCREMENTAL:NO `
        "/LIBPATH:$msvc\lib\x64" "/LIBPATH:$sdk\Lib\$kit\ucrt\x64" "/LIBPATH:$sdk\Lib\$kit\um\x64" @linkFlags
    if ($LASTEXITCODE -ne 0) { throw "Native build failed for $source ($name)" }
}
Build-PluginBinary "$PSScriptRoot\Native\Host.c" 'DragonRidge.PluginHost.exe' @()
Build-PluginBinary "$api\Forge.c" 'Forge.dll' @('/LD')
if ($TestFixtures) {
    Build-PluginBinary "$root\Tests\PluginFixture.c" 'Fixture.dll' @('/LD')
    Build-PluginBinary "$root\Tests\PluginFixture.c" 'BadAbi.dll' @('/LD','/DWRONG_ABI')
}
if ($PSBoundParameters.ContainsKey('ElectronHeaders')) {
    $include=(Resolve-Path -LiteralPath "$ElectronHeaders\include\node").Path
    $lib=(Resolve-Path -LiteralPath "$ElectronHeaders\win-x64\node.lib").Path
    $delay=Join-Path $out 'ElectronDelay.obj'
    & $compiler /nologo /c /W4 /WX /utf-8 /O2 /MT /Brepro "/Fo$delay" "/I$msvc\include" `
        "/I$sdk\Include\$kit\ucrt" "/I$sdk\Include\$kit\um" "/I$sdk\Include\$kit\shared" `
        "$PSScriptRoot\Native\ElectronDelay.cpp"
    if ($LASTEXITCODE -ne 0) { throw "Electron delay-load hook compilation failed" }
    $cpp=@('/LD','/std:c++17','/EHsc',"/external:I$include",'/external:W0')
    $link=@($delay,$lib,'delayimp.lib','/DELAYLOAD:node.exe')
    Build-PluginBinary "$root\Docs\AnvilPlugin\native\Anvil.cpp" 'Anvil.node' $cpp $link
    Build-PluginBinary "$root\Docs\LanternMod\native\Lens.cpp" 'Lens.node' $cpp $link
    if ($TestFixtures) {
        # Test an ABI-specific addon as well as the stable Node-API example.
        # These flags match the original Electron 28.3.3 x64 SDK's common.gypi.
        $v8=$cpp+@('/DNODE_GYP_MODULE_NAME=anvil_test','/DV8_COMPRESS_POINTERS',
            '/DV8_COMPRESS_POINTERS_IN_SHARED_CAGE','/DV8_31BIT_SMIS_ON_64BIT_ARCH','/DV8_ENABLE_SANDBOX')
        $fixture="$root\Tests\ElectronFixture.cpp"
        Build-PluginBinary $fixture 'TestHook.node' $v8 $link
        Build-PluginBinary $fixture 'Library.node' ($v8+'/DLIBRARY_ONLY') $link
        Build-PluginBinary $fixture 'WrongAbi.node' ($v8+'/DNODE_MODULE_VERSION=999') $link
    }
}
