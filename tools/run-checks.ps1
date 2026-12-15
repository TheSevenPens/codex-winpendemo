param([switch]$Inject,[switch]$Faults,[switch]$Performance)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
$code = 1
try {
    New-Item -ItemType Directory -Force -Path artifacts | Out-Null
    $log = Join-Path $PWD 'artifacts/checks.txt'
    "Release checks $(Get-Date -Format o)" | Set-Content $log
    function Invoke-CheckedProcess([string]$program, [string[]]$arguments) {
        "[$PWD] $program $arguments" | Tee-Object -FilePath $log -Append
        & $program @arguments 2>&1 | Tee-Object -FilePath $log -Append
        if ($LASTEXITCODE -ne 0) {
            if ($LASTEXITCODE -eq 2) { $script:code = 2 }
            throw "$program exited with $LASTEXITCODE"
        }
    }
    $failures = [System.Collections.Generic.List[string]]::new()
    if ($Performance) {
        $reports = Join-Path $PWD ("artifacts/performance-" + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
        New-Item -ItemType Directory -Path $reports | Out-Null
        Get-CimInstance Win32_VideoController | Select-Object Name, DriverVersion, CurrentRefreshRate |
            ConvertTo-Json | Set-Content (Join-Path $reports 'display.json')
        "Performance reports in $reports" | Tee-Object -FilePath $log -Append
    }
    function Invoke-StagePerformance([string]$program) {
        if (!$Performance) {
            Invoke-CheckedProcess $program @('--selftest','--speed')
            return
        }
        # Always finish the five consecutive trials. A later pass cannot erase an earlier failure.
        $app = [IO.Path]::GetFileNameWithoutExtension($program)
        foreach ($trial in 'speed-1','speed-2','speed-3','speed-4','speed-5','sustain') {
            $mode = if ($trial -eq 'sustain') { '--sustain' } else { '--speed' }
            $id = "$app-$trial"
            $file = Join-Path $reports "$id.log"
            "Running $id" | Tee-Object -FilePath $log -Append
            & $program --selftest $mode 2>&1 | Tee-Object -FilePath $file | Tee-Object -FilePath $log -Append
            $result = $LASTEXITCODE
            $required = if ($mode -eq '--sustain') { 'Sustain.Ink' } elseif ($app -eq 'Pen.App.Stage1') { 'PF5.Rotation' } else { 'PF8.Round' }
            if (!(Test-Path $file) -or !(Select-String -Path $file -SimpleMatch $required -Quiet) -or
                ($app -match 'Stage[45]' -and $mode -eq '--speed' -and !(Select-String -Path $file -SimpleMatch 'DC.Switch' -Quiet)) -or
                ($app -match 'Stage(4B|5)' -and !(Select-String -Path $file -SimpleMatch 'ORA.Crash' -Quiet)) -or
                ($app -match 'Stage5' -and !(Select-String -Path $file -SimpleMatch 'Vec.Erase' -Quiet)) -or
                ($app -match 'Stage5B' -and !(Select-String -Path $file -SimpleMatch 'Vec.Objects' -Quiet)) -or
                ($app -in 'Pen.App.Stage3C','Pen.App.Stage4A','Pen.App.Stage4B','Pen.App.Stage5A','Pen.App.Stage5B' -and $mode -eq '--speed' -and !(Select-String -Path $file -SimpleMatch 'Fill.Full' -Quiet)) -or
                ($app -in 'Pen.App.Stage3B','Pen.App.Stage3C','Pen.App.Stage4A','Pen.App.Stage4B','Pen.App.Stage5A','Pen.App.Stage5B' -and $mode -eq '--speed' -and !(Select-String -Path $file -SimpleMatch 'PF9.Radial64.Round' -Quiet)) -or
                ($app -in 'Pen.App.Stage3A','Pen.App.Stage3B','Pen.App.Stage3C','Pen.App.Stage4A','Pen.App.Stage4B','Pen.App.Stage5A','Pen.App.Stage5B' -and $mode -eq '--speed' -and !(Select-String -Path $file -SimpleMatch 'Depth200.Pencil' -Quiet))) {
                $failures.Add("$id (exit $result, missing $required)")
            } elseif ($result -ne 0) {
                $failedChecks = Select-String -Path $file -Pattern '^\[FAIL\]\s+(\S+)' |
                    ForEach-Object { $_.Matches[0].Groups[1].Value }
                $failures.Add("$id (exit $result) $($failedChecks -join ', ')")
            }
        }
    }
    Invoke-CheckedProcess dotnet @('build','Pen.slnx','-c','Release')
    Invoke-CheckedProcess dotnet @('test','Pen.slnx','-c','Release','--no-build')
    Invoke-CheckedProcess dotnet @('run','--project','src/Pen.ControlGallery','-c','Release','--no-build','--','--selftest')
    if ($Faults) { Invoke-CheckedProcess pwsh @('-NoProfile','-File','tools/faults.ps1') }
    $project = 'src/Pen.App.Stage1'
    $exe = (Resolve-Path "$project/bin/Release/net10.0-windows/Pen.App.Stage1.exe").Path
    Invoke-CheckedProcess dotnet @('run','--project',$project,'-c','Release','--no-build','--','--selftest')
    Invoke-StagePerformance $exe
    Push-Location ([IO.Path]::GetTempPath())
    try { Invoke-CheckedProcess $exe @('--selftest') }
    finally { Pop-Location }
    Invoke-CheckedProcess $exe @('--replay')
    if ($Inject) {
        Write-Host "Starting guarded synthetic pen input. Leave the tester in front."
        Invoke-CheckedProcess $exe @('--selftest','--inject')
    }
    foreach ($stage in 'Stage2A','Stage2B','Stage3A','Stage3B','Stage3C','Stage4A','Stage4B','Stage5A','Stage5B') {
        $next = (Resolve-Path "src/Pen.App.$stage/bin/Release/net10.0-windows/Pen.App.$stage.exe").Path
        Invoke-StagePerformance $next
        Invoke-CheckedProcess $next @('--replay')
        if ($Inject) { Invoke-CheckedProcess $next @('--selftest','--inject') }
    }
    if ($failures.Count) {
        $failures | Set-Content (Join-Path $reports 'failures.txt')
        throw "Performance gate failed: $($failures -join ', ')"
    }
    $code = 0
}
catch {
    Write-Host $_
}
finally { Pop-Location }
exit $code
