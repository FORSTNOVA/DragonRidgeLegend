param(
    [Parameter(Mandatory)][string]$Distribution,
    [Parameter(Mandatory)][string]$TestedRuntime
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..").Path
# This optional bundle targets the original project's Windows runtime.
# Accept only the official archive listed in electron@28.3.3/checksums.json.
$sha='254c86fa6446df752f651955aa3eaba222469759f24bb3e7fd1f522d83cddb4a'
if ((Get-FileHash -LiteralPath $Distribution).Hash -ne $sha) {
    throw 'Expected the official electron-v28.3.3-win32-x64.zip distribution.'
}

function Get-EntryDigest([IO.Compression.ZipArchiveEntry]$Entry) {
    $stream=$Entry.Open()
    try { (Get-FileHash -InputStream $stream).Hash }
    finally { $stream.Dispose() }
}

$base=(Resolve-Path -LiteralPath "$root\Docs\DragonRidge-Win64.zip").Path
$dest=Join-Path $root 'Docs\DragonRidge-Win64-Electron.zip'
$candidate=Join-Path $root ('.local\bundle-'+[Guid]::NewGuid().ToString('N')+'.zip')
$runtime=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Distribution).Path)
try {
    if ((Get-EntryDigest $runtime.GetEntry('electron.exe')) -ne (Get-FileHash -LiteralPath $TestedRuntime).Hash) {
        throw 'The tested Electron executable differs from the packaged runtime.'
    }
    $hashes=@{}
    Copy-Item -LiteralPath $base -Destination $candidate
    $archive=[IO.Compression.ZipFile]::Open($candidate,[IO.Compression.ZipArchiveMode]::Update)
    try {
        foreach($entry in $archive.Entries) {
            $hashes.Add($entry.FullName,(Get-EntryDigest $entry))
        }
        foreach ($file in 'AnvilPlugin/native/Anvil.node','Lantern.md','LanternMod/mod.manifest.json',
            'LanternMod/native/Lens.node','LanternMod/web/lantern.html','LanternMod/js/lantern.js') {
            if (!$hashes.ContainsKey($file)) { throw "Missing $file in the base package." }
        }
        foreach($entry in $runtime.Entries) {
            $name='Electron/'+$entry.FullName
            $hashes.Add($name,(Get-EntryDigest $entry))
            $new=$archive.CreateEntry($name,[IO.Compression.CompressionLevel]::Optimal)
            $new.LastWriteTime=$entry.LastWriteTime
            $inputStream=$entry.Open()
            try {
                $outputStream=$new.Open()
                try { $inputStream.CopyTo($outputStream) }
                finally { $outputStream.Dispose() }
            } finally { $inputStream.Dispose() }
        }
    } finally { $archive.Dispose() }
} finally { $runtime.Dispose() }

$check=[IO.Compression.ZipFile]::OpenRead($candidate)
try {
    if ($check.Entries.Count -ne $hashes.Count) { throw 'Combined release count mismatch.' }
    foreach($entry in $check.Entries) {
        if ((Get-EntryDigest $entry) -ne $hashes[$entry.FullName]) {
            throw "Combined release mismatch for $($entry.FullName)."
        }
    }
} finally { $check.Dispose() }
[IO.File]::Move($candidate,$dest,$true)
"Verified $($hashes.Count) files in $dest"
Get-FileHash -LiteralPath $dest
