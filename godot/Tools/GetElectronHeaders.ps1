# Optional developer SDK only. Running the game never downloads anything.
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference='Stop'
$base='https://artifacts.electronjs.org/headers/dist/v28.3.3'
# https://artifacts.electronjs.org/headers/dist/v28.3.3/SHASUMS256.txt
$dist=[ordered]@{
    'node-v28.3.3-headers.tar.gz'='fd12e36ec3278b99d80c422c2c1c593ccf6fabce2dea75c14d34a0e5cd3b80b4'
    'win-x64/node.lib'='532ca00ff225ccc265341dcb698ff24a413339cec0eca02e4e22c7641577ca53'
}
if (Test-Path -LiteralPath $Directory) { throw "Use a new directory for the Electron SDK: $Directory" }
$target=(New-Item -ItemType Directory -Path $Directory).FullName
[IO.Directory]::CreateDirectory("$target\win-x64")|Out-Null
foreach ($file in $dist.Keys) {
    $path=Join-Path $target $file
    Invoke-WebRequest -Uri "$base/$file" -OutFile $path
    if ((Get-FileHash -LiteralPath $path).Hash -ne $dist[$file]) { throw "SDK checksum mismatch for $file" }
}
tar -xzf "$target\node-v28.3.3-headers.tar.gz" -C $target --strip-components 1
if ($LASTEXITCODE -ne 0) { throw 'Cannot extract Electron headers' }
"Electron 28.3.3 Windows x64 SDK ready in $target"
