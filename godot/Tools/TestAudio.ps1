param([Parameter(Mandatory)][string]$Electron)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtime=(Resolve-Path -LiteralPath $Electron).Path
dotnet build (Join-Path $root 'Tests\Forest.Tests.csproj') --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw "Cannot build the native audio probe." }
$work=Join-Path $root ('.local\webaudio-'+[Guid]::NewGuid().ToString('N'))
[System.IO.Directory]::CreateDirectory($work) | Out-Null
$console=Join-Path $work 'comparison.log'
$err=Join-Path $work 'comparison.err'
$job=Start-Process -FilePath $runtime -WorkingDirectory $root -WindowStyle Hidden -ArgumentList 'Tests/WebAudio.cjs' -PassThru -RedirectStandardOutput $console -RedirectStandardError $err
if (!$job.WaitForExit(220000)) { $job.Kill();throw "Web Audio comparison timed out. See $work" }
$logs=Get-Content -LiteralPath $console -Encoding utf8
$logs
if ($job.ExitCode -ne 0 -or !($logs -match '^PASS Web Audio')) {
    Get-Content -LiteralPath $err -Encoding utf8
    throw "Web Audio reference failed. See $work"
}
