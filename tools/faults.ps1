$ErrorActionPreference = 'Stop'
$cases = @(
    'even-odd|Core|SE1'
    'ignore-conflict|Core|WF1'
    'wrong-ends|Core|ConnectDirections'
    'no-path-wall|Core|PathBoundary'
    'whole-vector|Core|VE2'
    'wrong-branch|Core|DC1'
    'selection-bypass|Core|SE4'
    'leaky-fill|Core|FL1'
    'ignore-turn|Core|TR2'
    'ignore-flip|Core|TR1'
    'static-selection|Core|TR2'
    'endless-carry|Interaction|SM1'
    'no-tint|Interaction|SM3'
    'local-pickup|Interaction|SM4'
    'no-driver-curve|Interaction|DY1'
    'speed-in-document|Interaction|DY2'
    'slack-string|Interaction|ST1'
    'unmirrored-tip|Interaction|SY1'
    'no-mask|Core|GM3'
    'no-clip|Core|GM2'
    'no-prefix|Core|GM5'
    'ignore-adjustment|Core|AJ2'
    'blank-merge|Core|MergeDownAndUndoEveryMode'
    'bad-multiply|Core|BM1'
    'bad-inverse|Interaction|V1'
    'lost-anchor|Interaction|V1'
    'fractional|Interaction|V1'
    'no-tilt|Interaction|V1'
    'no-view|Interaction|V1'
    'unbounded|Interaction|V1'
    'no-vertical|Interaction|V1'
    'no-pan|Interaction|V1'
    'no-zoom-rung|Interaction|V1'
    'no-layer-alpha|Core|L1'
    'paint-eraser|Core|L2'
    'double-alpha|Core|L3'
    'lost-undo|Core|L4'
    'whole-layer|Core|L5'
    'no-property-history|Core|L6'
    'free-delete|Core|L7'
    'redisplay|Core|PF6'
    'full-dirty|Core|PF7'
    'lose-hue|Interaction|K2'
    'short-hex|Interaction|K3'
    'flip-wheel|Interaction|K4'
    'gray|Interaction|K9'
    'forget|Interaction|K8'
    'cross|Interaction|T6'
    'no-clock|Interaction|T1'
    'always-spray|Interaction|T1'
    'upright|Interaction|T2'
    'no-pick|Interaction|T3'
    'stale-png|App|T4'
    'unlock|App|History'
    'no-deadzone|Interaction|Q1'
    'no-catchup|Interaction|Q4'
    'no-minimum|Interaction|Q5'
    'end-spacing|Interaction|Q5'
    'start-spacing|Interaction|Q5'
    'short-lift|Interaction|Q5'
    'lost-crossing|Interaction|Q5'
    'minimum-deadzone|Interaction|Q6'
    'shared-curve|Interaction|T5'
    'sticky-eraser|Interaction|T5'
    'no-pressure-ema|Interaction|Q2'
    'no-position-ema|Interaction|Q3'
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
    $missed = @()
    foreach ($case in $cases) {
        $name,$suite,$id = $case.Split('|')
        $env:PEN_FAULT = $name
        $project = "Pen.$suite.Tests"
        $result = & dotnet "tests/$project/bin/Faults/net10.0-windows/$project.dll" -noColor 2>&1 | Out-String
        if ($LASTEXITCODE -eq 0 -or $result -notmatch "$id.*\[FAIL\]") {
            Write-Output $result
            $missed += $name
            continue
        }
        Write-Output "CAUGHT $name by $id"
    }
    if ($missed.Count) { throw "Uncaught faults $missed" }
}
finally { $env:PEN_FAULT = $oldFault }
