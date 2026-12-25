param([string]$Ffmpeg = 'ffmpeg.exe')
$ErrorActionPreference = 'Stop'
$encoder = (Get-Command -Name $Ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$source = Join-Path $root '..\DragonRidgeLegend_Data\StreamingAssets'
$entries = Get-Content -LiteralPath (Join-Path $source 'GeneratedData\SkillCinematicConfig.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$clips = Join-Path $root 'Clips'
[System.IO.Directory]::CreateDirectory($clips) | Out-Null

# Godot plays these cut-ins in-process. Keep the visual stream only. The existing
# mixer owns game effects, mute, and external audio packages.
foreach ($key in 'skill_dragon_awakening', 'skill_last_stand', 'skill_legend_strike') {
    $file = $entries.$key.file
    if ($file -notmatch '^skill_[a-z0-9_]+\.mp4$') { throw "Invalid cinematic file for $key" }
    $original = (Resolve-Path -LiteralPath (Join-Path $source "assets\skillvfx\$file")).Path
    $out = Join-Path $clips "$key.ogv"
    & $encoder -nostdin -hide_banner -loglevel error -xerror -y -i $original -map 0:v:0 -an -sn -dn -map_metadata -1 -vf 'scale=1280:720:flags=lanczos,setsar=1' -pix_fmt yuv420p -c:v libtheora -q:v 6 -g 48 -fflags +bitexact -flags:v +bitexact $out
    if ($LASTEXITCODE -ne 0) { throw "Cinematic encode failed for $file" }
    & $encoder -nostdin -hide_banner -loglevel error -xerror -i $out -map 0:v:0 -f null -
    if ($LASTEXITCODE -ne 0) { throw "Cinematic decode failed for $out" }
    Get-Item -LiteralPath $out | Select-Object Name,Length
}
