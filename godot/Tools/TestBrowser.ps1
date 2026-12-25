param([Parameter(Mandatory)][string]$Electron,[string]$GamePath)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$work=Join-Path $root ('.local\web-'+[Guid]::NewGuid().ToString('N'))
[System.IO.Directory]::CreateDirectory($work) | Out-Null
$console=Join-Path $work 'electron.log'
$err=Join-Path $work 'electron.err'
$runtime=(Resolve-Path -LiteralPath $Electron).Path
$job=Start-Process -FilePath $runtime -WorkingDirectory $root -WindowStyle Hidden -ArgumentList 'Tests/Browser.cjs' -PassThru -RedirectStandardOutput $console -RedirectStandardError $err
if (!$job.WaitForExit(42000)) { $job.Kill();throw "Browser integration timed out. See $work" }
$records=Get-Content -LiteralPath $console -Encoding utf8 | Where-Object { $_ -match '^PASS ' }
if ($job.ExitCode -ne 0 -or @($records).Count -ne 2) {
    Get-Content -LiteralPath $err
    throw "Electron export failed. See $work"
}
if ($PSBoundParameters.ContainsKey('GamePath')) {
    $program = (Resolve-Path -LiteralPath $GamePath).Path
    $working = Split-Path -Parent $program
    if ((Get-FileHash (Join-Path $working 'ExportWebSave.js')).Hash -ne (Get-FileHash (Join-Path $root 'Tools\ExportWebSave.js')).Hash) {
        throw 'Export script in the archive differs from tested script'
    }
} else {
    $program = (Resolve-Path -LiteralPath (Join-Path $env:GODOT4_MONO_DIR 'Godot_v4.8-stable_mono_win64_console.exe')).Path
    $working = $root
}
foreach ($entry in $records) {
    $save=(Resolve-Path -LiteralPath $entry.Substring(5)).Path
    $log=Join-Path $work ((Split-Path -Leaf $save)+'.log')
    $arguments=@('--headless','--audio-driver','Dummy','--fixed-fps','60','--verbose','--log-file',('"{0}"' -f $log),
        '--quit-after','2500','--','--forest-test',('"--transfer-test={0}"' -f $save))
    $process=Start-Process -FilePath $program -WorkingDirectory $working -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
    $events=Get-Content -LiteralPath $log
    $events | Select-String 'DRL_.*PASS|ERROR:|WARNING:'
    if ($process.ExitCode -ne 0 -or $events -match 'ERROR:|WARNING:|Leaked instance|resources still in use' -or
        !($events -match 'DRL_IMPORT_PASS') -or !($events -match 'DRL_PASS')) {
        throw "Browser import failed. See $log"
    }
}
