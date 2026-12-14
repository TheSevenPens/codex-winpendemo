## Step 1 of 13 · Solution and pen data

Built the Layer 0 tester in codex-winpendemo against devnotes `076c19ad1b408687e4e5c6b36b75b0215450fd8c` and WinPenKit `e5a7f61b78d64d6a77249b27bd76975af4d6cb4c`. The .NET 10 solution separates Core, Interaction, Replay and the Avalonia app. The window opens one IPenSession, offers only Avalonia Pointer, drains batches in order and shows 13 readouts plus a 180-sample pressure graph. No ink yet.

**Verification** — Release build with SDK 11.0.100 targeting .NET 10. All 10 xUnit cases passed, including WA1, WA2, angle conventions, repeated timestamps, sample expiry and a headless selector check. Each of three starts passed 7/7 real-window checks via `--selftest` (dotnet run, built exe, and exe from the temp directory). At 225% the client was 2160 × 1530, PerMonitorV2, with gesture answer 0x19. A constructed packet through the window conversion and readouts preserved (17.25, 22.75), displayed 512/1024 as 0.5000 and decoded tip plus barrel. This bypasses session delivery. No recorded replay or injection yet. Physical pen pending.

**Timing** — Approximately 4 minutes reading and building and 2 minutes verifying and correcting the harness. The last complete local check run took about 13 seconds. Drawing performance starts with the surface in step 2.

**Guide feedback** — The window-wide capture instruction is important. The Live input snippet constructs the session on the canvas, which misses events starting over a dock. I attached it to the window. The tester spec measures azimuth clockwise from right, but WinPenKit PenTilt uses a different zero (right gives 270°). I compute the screen angle from planar tilt and test five directions. Please state both conventions. The solution page could also specify Avalonia.HarfBuzz with UseHarfBuzz for the Win32/Skia setup and xUnit v3 for Avalonia.Headless.XUnit 12.1.2. Mixing the xUnit v2 template dependency with this package produced duplicate FactAttribute definitions.

### Wintab: not in this run

No Wintab session opened. Driver pressure range, three barrel buttons, proximity, activation recovery, mapping refresh and backend switching were not run.
