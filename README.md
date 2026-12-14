# Windows pen tester

Stage 1 is at Layer 0. The window reports pen data without drawing. See the [launcher](LAUNCHER.md) for scope and progress.

Build on Windows x64 with the .NET 10 SDK or a compatible newer SDK and .NET 10 runtime. The app is framework-dependent. Keep the executable with its build output. WinPenKit is pinned at `e5a7f61b78d64d6a77249b27bd76975af4d6cb4c`.

```powershell
git submodule update --init
dotnet build Pen.slnx -c Release
dotnet run --project src/Pen.App.Stage1 -c Release
```

Run `pwsh -File tools/run-checks.ps1` on an interactive desktop. Leave the test window in front while it settles. The runner builds Release, runs the tests and launches the real window three ways. See `artifacts/checks.txt` and `selftest.json` next to the executable. A zero exit means the current step passed. Code 1 indicates failure and 2 indicates an incomplete window check. Recorded replay and injected input are scheduled for step 3.
