# Windows pen tester and painters

Stage 1 draws pressure, tilt and twist with five diagnostic brushes. Stage 2A adds a transformed canvas and layers. Stage 2B adds the painting tools, image import and flat PNG exports. [Stage 3A](src/Pen.App.Stage3A/CHECKS.md) adds blend modes, clipping, layer groups, masks, adjustments and Merge Down. [Stage 3B](src/Pen.App.Stage3B/CHECKS.md) adds Smudge, Blender, brush dynamics, textured tips, a stabilizer and symmetry. [Stage 3C](src/Pen.App.Stage3C/CHECKS.md) adds selections, transforms, an in-app clipboard and flood fill. Stage 4A adds document tabs and Stage 4B adds OpenRaster saving and recovery. Stage 5A adds vector layers and erasers. Stage 5B adds shapes, object and control-point editing, connecting, simplifying and reference fill. [Test notes and limitations](STAGE-4-5.md). Undo history is session-only. Earlier stages export flat images where available. See the [launcher](LAUNCHER.md) for scope and progress.

Build on Windows x64 with the .NET 10 SDK or a compatible newer SDK and .NET 10 runtime. The app is framework-dependent. Keep the executable with its build output. WinPenKit is pinned at `e5a7f61b78d64d6a77249b27bd76975af4d6cb4c`.

```powershell
git submodule update --init
dotnet build Pen.slnx -c Release
dotnet run --project src/Pen.ControlGallery -c Release
dotnet run --project src/Pen.App.Stage1 -c Release
dotnet run --project src/Pen.App.Stage2A -c Release
dotnet run --project src/Pen.App.Stage2B -c Release
dotnet run --project src/Pen.App.Stage3A -c Release
dotnet run --project src/Pen.App.Stage3B -c Release
dotnet run --project src/Pen.App.Stage3C -c Release
dotnet run --project src/Pen.App.Stage4A -c Release
dotnet run --project src/Pen.App.Stage4B -c Release
dotnet run --project src/Pen.App.Stage5A -c Release
dotnet run --project src/Pen.App.Stage5B -c Release
```

All stages prefer Windows native OpenGL and fall back to ANGLE and software. Add `--renderer=angle` to the app arguments to compare with ANGLE on the same system. Keep the monitor, zoom, driver, scale and refresh rate fixed when comparing.

Use `pwsh -NoProfile -File tools/run-checks.ps1 -Performance` for the [extended release gate](SPEED.md#reproducing-the-release-gate). Allow about an hour on an idle desktop. Each stage runs five consecutive speed trials plus a separate 60-second hover and drawing test. See `artifacts/performance-<timestamp>` for the display configuration, per-trial logs and any failures.

For UI development, follow the [shared control guide](src/Pen.Controls/README.md) and try the examples in Pen.ControlGallery before integrating a control into a stage.

Run `pwsh -File tools/run-checks.ps1` on an interactive desktop. Leave the test window in front while it settles. The runner builds Release, runs the tests, checks every control gallery page at four widths in both themes and launches the real stage windows. See `artifacts/checks.txt` and `selftest.json` next to the executable. A zero exit means the current step passed. Code 1 indicates failure and 2 indicates an incomplete window check. Add `-Faults` for a separate build that verifies the tests catch intentional defects. Use `-Inject` only on an idle desktop for synthetic pen checks. The foreground and target are checked before every injection. Use `--replay [file]` for Stroke Corpus JSON or WinPenKit CSV. PNGs and replay.json are saved next to the executable. See [recording credits](tests/recordings/README.md).
