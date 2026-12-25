param([ValidateSet('1280x720','1440x810','960x540','1600x900')][string]$Resolution='1280x720',
    [switch]$Party,[switch]$Legacy,[switch]$Parity,[string]$Ffmpeg='ffmpeg.exe')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
if ([int]$Legacy.IsPresent + [int]$Party.IsPresent + [int]$Parity.IsPresent -gt 1) { throw 'Choose one route per recording.' }
$chapter = if ($Party) { 'Party' } elseif ($Legacy) { 'Legacy' } elseif ($Parity) { 'Parity' } else { 'Story' }
$encoder = (Get-Command -Name $Ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$log = Get-Content -Raw -LiteralPath (Join-Path $root ".local\preview-$chapter-$Resolution.log")
$video = (Resolve-Path -LiteralPath (Join-Path $root ".local\$chapter-$Resolution.avi")).Path
$output = Join-Path $root "Docs\DragonRidge-$chapter.mp4"
$cut = [regex]::Match($log, 'DRL_REEL_END (\d+)')
if (!$cut.Success -or $log -notmatch 'DRL_PASS' -or $log -notmatch 'Movie Maker mode enabled.+30 FPS') {
    throw "Record a complete 30 FPS $chapter reel via Tools\Preview.ps1 before encoding."
}
# Each route marks its own last frame. The legacy reel includes the endings and NG+.
$frames = [int]$cut.Groups[1].Value - 4
$duration = ($frames / 30.0).ToString('0.000',[cultureinfo]::InvariantCulture)
& $encoder -hide_banner -loglevel error -y -nostdin -i $video -t $duration -map 0:v:0 -map 0:a:0 -c:v libx264 -crf 16 -preset medium -pix_fmt yuv420p -vf 'scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p' -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:a aac -b:a 160k -movflags +faststart $output
if ($LASTEXITCODE -ne 0) { throw 'Preview encode failed' }
& $encoder -nostdin -v error -xerror -i $output -f null -
if ($LASTEXITCODE -ne 0) { throw 'Preview decode failed' }
"Verified $chapter preview at $duration seconds, $frames frames"
Get-Item -LiteralPath $output | Select-Object Name,Length
