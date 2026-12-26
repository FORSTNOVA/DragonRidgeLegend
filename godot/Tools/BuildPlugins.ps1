param([switch]$TestFixtures)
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
function Build-PluginBinary([string]$source,[string]$name,[string[]]$flags) {
    $stem = [IO.Path]::GetFileNameWithoutExtension($name)
    & $compiler /nologo /W4 /WX /utf-8 /O2 /MT /Brepro @flags "/I$api" "/I$msvc\include" `
        "/I$sdk\Include\$kit\ucrt" "/I$sdk\Include\$kit\um" "/I$sdk\Include\$kit\shared" `
        "/Fo$out\$stem.obj" "/Fe$out\$name" $source /link /Brepro /INCREMENTAL:NO `
        "/LIBPATH:$msvc\lib\x64" "/LIBPATH:$sdk\Lib\$kit\ucrt\x64" "/LIBPATH:$sdk\Lib\$kit\um\x64"
    if ($LASTEXITCODE -ne 0) { throw "Native build failed for $source ($name)" }
}
Build-PluginBinary "$PSScriptRoot\Native\Host.c" 'DragonRidge.PluginHost.exe' @()
Build-PluginBinary "$api\Forge.c" 'Forge.dll' @('/LD')
if ($TestFixtures) {
    Build-PluginBinary "$root\Tests\PluginFixture.c" 'Fixture.dll' @('/LD')
    Build-PluginBinary "$root\Tests\PluginFixture.c" 'BadAbi.dll' @('/LD','/DWRONG_ABI')
}
