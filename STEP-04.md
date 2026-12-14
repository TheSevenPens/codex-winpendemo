## Step 4 of 13 · Stage 1 automated checkpoint

Release on Windows 11 Pro 26200, RTX 3060, 225%, reported 59 Hz, Avalonia Pointer. The combined `tools/run-checks.ps1 -Faults -Inject` run exited 0. Local tag stage-1-done. Real pen pending.

- 40 xUnit cases, 17/17 applicable reference faults caught in a separate Faults build. No prediction or browser hover-ownership faults.
- Real windows 26/26, 38/38 with speed checks, 26/26 from another working directory. Replay 14/14. Guarded injection 28/28 including 110 contact packets on calibrated targets, maximum error 0.00935 px. Initial arbitrary targets missed tolerance as reported in step 3. Touch and mouse rejection were tested in code, not injected. No second-pen ID from IPenSession.
- PF2 0.279 ms, zero dirty tiles at commit. PF4 hover p95 0.064 ms. PF5 p95 in brush order 2.033, 1.386, 1.832, 1.181, 2.606 ms. Zero callback drops in the combined run. Earlier runs had intermittent 33 ms gaps. WP2 zero core bytes allocated on warmed sweeps, excluding UI work. Hardware replay 11.5 s median/p95/p99 0.489/0.911/1.948 ms, up 0.632 ms, no drops. Actual scale for frame timing, simulated 1×/3× for copies only.
- About 4 min building and 4.5 min testing and tuning. Restricting commit to dirty row spans within tiles cut PF2 from 4.38 ms. Low-latency DXGI, warming the real readouts and throttling text separately improved timing. Recommend specifying a UI warm-up and logging callback jitter separately from work. The Testing page gives both 1.75 and 2.25 in its scale lists. I used the brief's 2.25.

**Seven's checklist** — Try taps, flicks, slow diagonals, light starts, graph and stillness, five brushes, self-crossing opacity, tilt and twist where available, red eraser, barrel held before contact, dock exit and return, palm rejection, hover exit, gesture rings, switching away and back, nib alignment and lag. See src/Pen.App.Stage1/CHECKS.md for itemized evaluation.

### Wintab: not in this run

Driver range, three barrel buttons, proximity, activation recovery, refresh and WI5 not run.
