# Windows pen tester and painters

Stage 1 draws pressure, tilt and twist with five diagnostic brushes. Stage 2A adds a transformed canvas and layers. Stage 2B adds the painting tools, image import and flat PNG exports. Closing loses the layers and history. See the [launcher](LAUNCHER.md) for scope and progress.

Build on Windows x64 with the .NET 10 SDK or a compatible newer SDK and .NET 10 runtime. The app is framework-dependent. Keep the executable with its build output. WinPenKit is pinned at `e5a7f61b78d64d6a77249b27bd76975af4d6cb4c`.

```powershell
git submodule update --init
dotnet build Pen.slnx -c Release
dotnet run --project src/Pen.ControlGallery -c Release
dotnet run --project src/Pen.App.Stage1 -c Release
dotnet run --project src/Pen.App.Stage2A -c Release
dotnet run --project src/Pen.App.Stage2B -c Release
```

For UI development, follow the [shared control guide](src/Pen.Controls/README.md) and try the examples in Pen.ControlGallery before integrating a control into a stage.

Run `pwsh -File tools/run-checks.ps1` on an interactive desktop. Leave the test window in front while it settles. The runner builds Release, runs the tests, checks every control gallery page at four widths in both themes and launches the real stage windows. See `artifacts/checks.txt` and `selftest.json` next to the executable. A zero exit means the current step passed. Code 1 indicates failure and 2 indicates an incomplete window check. Add `-Faults` for a separate build that verifies the tests catch intentional defects. Use `-Inject` only on an idle desktop for synthetic pen checks. The foreground and target are checked before every injection. Use `--replay [file]` for Stroke Corpus JSON or WinPenKit CSV. PNGs and replay.json are saved next to the executable. See [recording credits](tests/recordings/README.md).
