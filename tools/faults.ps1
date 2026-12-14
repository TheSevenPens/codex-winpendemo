$ErrorActionPreference = 'Stop'
$cases = @(
    'gap-blob|App|B4'
    'no-interpolation|Core|B3'
    'no-airbrush|Core|B10'
    'wide-gaps|App|B6'
    'flow-only|Core|B9'
    'ignore-eraser|App|I13'
    'commit-cancel|App|I6'
    'release-tail|App|I9'
    'keep-after-clear|App|I10'
    'accept-touch|App|I4'
    'steal-pen|App|I5'
    'no-grow|App|D5'
    'ignore-capture|App|I7'
    'ignore-leave|App|I11'
    'round-time|App|R1'
    'no-offset|Interaction|D3'
    'no-pressure|App|I8'
)
$oldFault = $env:PEN_FAULT
try {
    foreach ($suite in 'Core','Interaction','App') {
        dotnet build "tests/Pen.$suite.Tests" -c Faults
        if ($LASTEXITCODE) { throw "Fault build failed" }
    }
    foreach ($case in $cases) {
        $name,$suite,$id = $case.Split('|')
        $env:PEN_FAULT = $name
        $project = "Pen.$suite.Tests"
        $result = & dotnet "tests/$project/bin/Faults/net10.0-windows/$project.dll" -noColor 2>&1 | Out-String
        if ($LASTEXITCODE -eq 0 -or $result -notmatch "$id.*\[FAIL\]") {
            Write-Output $result
            throw "Uncaught fault $name ($id)"
        }
        Write-Output "CAUGHT $name by $id"
    }
}
finally { $env:PEN_FAULT = $oldFault }
