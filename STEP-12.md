## Step 12 of 13 · Stage 2B automated checkpoint

Windows 11 Pro 26200 x64, RTX 3060, 225%, 59 Hz reported. Release .NET 10 via SDK 11.0.100. Shared Core and Interaction changed for 2B. All three apps use WinPenKit via IPenSession, Avalonia Pointer only.

**Reproduction** — Local clone with git submodule update --init from GitHub. tools/run-checks.ps1 -Faults -Inject exited 0. 76 Release cases (26 Core, 29 Interaction, 21 App), 59 selected defects caught in the separate Faults configuration. Six arithmetic scales including 2.25. Screen and injection results only at the actual scale. Local stage-2b-done tag. Real pen pending for every stage.

| Stage | Real window with speed | Recorded replay | Guarded synthetic pen |
| --- | --- | --- | --- |
| 1 | 38/38 | 14/14 | 28/28 |
| 2A | 29/29 | 9/9 | 22/22 |
| 2B | 66/66 | 9/9 | 35/35 |

**Evidence** — The tester used 110 calibrated integer targets, worst error 0.00935 px. Arbitrary I1 targets remain outside 0.01 in some cases. Both painters used 110 packets at 250%, 30° and horizontal mirror. Both measured 0.0418 px worst screen error. Extra dotnet run and temp-directory launches passed 21/21 for 2A and 34/34 for 2B.. Scripted checks include import to transparent ink, edits on a reordered duplicate, independent width and curve pixels, Pencil erase, dedicated Eraser, menu centers, shortcut focus, promoted controls, theme-independent exports and picking, selection before layer deletion and panel dismissal. No physical pen or browser automation.

**PF8** — 4000 × 3000 at Fit, 300 px, 85% position smoothing, 450 px taper on moving runs. Held Airbrush ran four seconds. Work excludes asynchronous presentation. Gaps exceed 1.5 refresh intervals.

| Brush | Seconds 1–4 mean ms | p95 ms | Lift ms | Callbacks / long gaps | Redraw / touched tiles |
| --- | --- | --- | --- | --- | --- |
| Round | 2.00 / 2.12 / 2.56 / 2.89 | 5.95 | 38.61 | 188 / 51 | 86/1239 |
| Eraser | 1.89 / 2.54 / 2.51 / 2.75 | 6.59 | 32.41 | 181 / 58 | 86/1239 |
| Airbrush | 5.23 / 4.53 / 4.82 / 4.27 | 11.20 | 41.17 | 150 / 88 | 86/1239 |
| Held Airbrush | 1.30 / 1.56 / 2.18 / 1.30 | 4.45 | 0.85 | 172 / 69 | 0/30 |
| Pencil | 7.09 / 8.41 / 7.49 / 9.66 | 14.46 | 82.45 | 110 / 108 | 389/2171 |
| Upright Pencil | 3.26 / 4.41 / 4.13 / 3.96 | 7.08 | 43.90 | 106 / 104 | 389/1239 |

**Fast strokes** — p95 work, Fit / 200%, ms. Repeated with thumbnail updates disabled and over a full-size imported PNG.

| Brush | Thumbnails | Thumbnails off | Imported background |
| --- | --- | --- | --- |
| Round | 0.97 / 0.91 | 0.97 / 0.80 | 1.51 / 1.44 |
| Eraser | 0.97 / 1.05 | 0.71 / 1.09 | 1.41 / 1.27 |
| Airbrush | 1.94 / 2.57 | 1.60 / 2.59 | 2.90 / 3.73 |
| Pencil | 1.55 / 1.19 | 1.11 / 1.45 | 1.88 / 2.37 |

PF6 compose 1.495 ms and commit 1.982 ms. PF7 tile 0.676 ms and view invalidation 0.050 ms. About 3 min building and tuning, 7 min verifying and documenting, including the five-minute fresh-clone run. Some work overlapped.

**Guide feedback** — The first tilted Pencil failed at 23.23 / 25.86 / 24.75 / 24.60 ms with a 275.37 ms lift. I solved the inner ellipse per scanline, reused a grain table and vectorized maximum coverage. Independent tiles can composite and commit in parallel while Avalonia owns bitmap locks. PF8 now meets both work limits. Callback gaps are substantial even on some light Fit runs. Please require both work and actual delivery cadence in the results. A 100-callback run can take much longer than 100 refreshes.

**Limits** — Grouped ID checks and selected mutations do not prove every individual assertion by fault. Menu center probes cover the main tree and layer popup. The dismissal test drives the guard directly. File tests bypass native dialogs. Preference persistence after restart, multi-monitor movement, long press and exact thumbnail appearance still need hands-on checking. Sampled thumbnails can omit fine marks.

**Seven's real-pen checklist** — RP1 zoom anchoring and crisp squares, RP2 rotate and flip, RP3 lean Pencil before and after rotation, RP4 smoothing catch-up, RP5 10% threshold, RP6 stationary Airbrush off/on, RP7 eraser end over another color, RP8 ten undos and redos, RP9 fast strokes at Fit and 200% with every brush at default and 300 px including 65° Pencil, RP10 reopen both exports. Import a sketch, dim and lock it, ink above it and hide it before export. Try dismissing settings with a pen drag. Then use the 2A and tester lists in steps 8 and 4.

### Wintab: not in this run

No driver or switching checks, full-range pressure, three buttons, proximity, activation recovery or mapping refresh.
