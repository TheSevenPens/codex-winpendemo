param([switch]$Inject,[switch]$Faults)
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
    Invoke-CheckedProcess dotnet @('build','Pen.slnx','-c','Release')
    Invoke-CheckedProcess dotnet @('test','Pen.slnx','-c','Release','--no-build')
    Invoke-CheckedProcess dotnet @('run','--project','src/Pen.ControlGallery','-c','Release','--no-build','--','--selftest')
    if ($Faults) { Invoke-CheckedProcess pwsh @('-NoProfile','-File','tools/faults.ps1') }
    $project = 'src/Pen.App.Stage1'
    $exe = (Resolve-Path "$project/bin/Release/net10.0-windows/Pen.App.Stage1.exe").Path
    Invoke-CheckedProcess dotnet @('run','--project',$project,'-c','Release','--no-build','--','--selftest')
    Invoke-CheckedProcess $exe @('--selftest','--speed')
    Push-Location ([IO.Path]::GetTempPath())
    try { Invoke-CheckedProcess $exe @('--selftest') }
    finally { Pop-Location }
    Invoke-CheckedProcess $exe @('--replay')
    if ($Inject) {
        Write-Host "Starting guarded synthetic pen input. Leave the tester in front."
        Invoke-CheckedProcess $exe @('--selftest','--inject')
    }
    foreach ($stage in 'Stage2A','Stage2B') {
        $next = (Resolve-Path "src/Pen.App.$stage/bin/Release/net10.0-windows/Pen.App.$stage.exe").Path
        Invoke-CheckedProcess $next @('--selftest','--speed')
        Invoke-CheckedProcess $next @('--replay')
        if ($Inject) { Invoke-CheckedProcess $next @('--selftest','--inject') }
    }
    $code = 0
}
catch {
    Write-Host $_
}
finally { Pop-Location }
exit $code
