# Correlate slow callbacks with Windows events

Run from the repository root on Windows. A capture is a diagnostic run. Run the release gate separately without recording. ETL files can contain information about other processes on the machine. Keep them local. A 75-second recording here used about 1.7 GB.

1. Build the stage in a normal PowerShell session and choose a fresh filename.

```powershell
dotnet build src/Pen.App.Stage2B -c Release
New-Item -ItemType Directory -Force artifacts | Out-Null
$base = Join-Path $PWD "artifacts/frames-$(Get-Date -Format yyyyMMdd-HHmmss)"
$base
```

2. In an administrator PowerShell session, start a named Windows Performance Recorder session. The GPU profile includes context switches and ready-thread events on this machine.

```powershell
wpr -start GPU.Light -start DesktopComposition.Light -filemode -instancename PenFrameTrace
```

3. In the normal session, run one stage once. All three stages support both `--speed` and `--sustain`. Use one CSV per process. Leave the window visible and focused.

```powershell
$env:PEN_CALLBACK_TRACE = "$base.csv"
try {
    & src/Pen.App.Stage2B/bin/Release/net10.0-windows/Pen.App.Stage2B.exe --selftest --speed 2>&1 |
        Tee-Object -FilePath "$base.log"
} finally {
    Remove-Item Env:PEN_CALLBACK_TRACE
}
```

4. Stop the capture in the administrator session even if the test failed. Use the absolute path printed by step 1 with the .etl extension.

```powershell
wpr -stop "C:\path\to\frames-YYYYMMDD-HHMMSS.etl" -instancename PenFrameTrace
```

5. In the normal session, correlate the two files.

```powershell
dotnet run -c Release --project tools/FrameTrace -- "$base.csv" "$base.etl"
```

The CSV stores process ID, Windows UI thread ID, stopwatch frequency, workload, zero-based callback index and raw performance counter timestamp. Each workload buffers its timestamps until measurement finishes. A new index zero begins a separate interval series. The analyzer uses the existing 1.5 periods at 59 Hz threshold. It reports gaps and does not alter the stage exit code.

For a sustained run, the analyzer labels each late interval with the preceding callback's elapsed time and phase. It counts application Present intervals and desktop-wide DWM scheduling intervals separately within the recorded minute. A single ETL can span sequential runs of all three apps. Use a fresh CSV for each and run the analyzer once per CSV against that ETL.

Each output row starts at the earlier callback. Completed UI and Present thread off-CPU spans of at least 0.5 ms show when the thread became ready, if recorded. The time from ready to running estimates scheduler delay. A long wait before ready needs further investigation. The Present thread is inferred from the most frequent application DxgKrnl Present events. DWM scheduling events are desktop-wide. A vertical blank wait event is a timestamp, not a duration. Neither Present nor DWM scheduling proves that a particular drawing reached the screen. For mixed-monitor and multi-window traces, inspect the individual swap chains and display targets separately.
