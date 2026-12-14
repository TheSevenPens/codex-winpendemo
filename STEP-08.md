## Step 8 of 13 · Stage 2A automated checkpoint

Local stage-2a-done. Release Windows 11 Pro, 225%, 59 Hz, RTX 3060. 58 xUnit cases and 47/47 selected fault cases caught in a separate run. Combined checks with -Inject exited 0. Stage 1 real windows 26/26, 38/38, 26/26, replay 14/14, injection 28/28. Stage 2A 29/29 with speed, 9/9 with recorded replay, 22/22 with injection. All 110 injected points through 250% zoom, 30° and mirror landed within 0.0418 screen px. This is V7, separate from the tester's calibrated 0.01 target check.

Combined checks cover opacity and crossing through a rotated mirrored view, temporary erasing over a blue layer, history through structural and property edits, curves, brush keys, sections and themes. No exhaustive popup hit testing. Real pen pending.

**Speed** — PF6 compose 1.546 ms, commit 4.099 ms. PF7 one tile 0.580 ms, view invalidation 0.019 ms excluding asynchronous GPU work. Fast p95 Fit / 200% was 0.93 / 0.44 ms Round, 0.50 / 0.86 Eraser. PF8 at 300 px, four seconds, 85% smoothing and end taper, redraw 86/1239 tiles.

| Brush | Each second mean ms | p95 | Lift ms | Gaps >1.5 frames |
| --- | --- | --- | --- | --- |
| Round | 3.77 / 6.09 / 7.30 / 6.22 | 12.79 | 58.61 | 71 |
| Eraser | 4.99 / 5.20 / 4.02 / 3.53 | 9.33 | 54.63 | 107 |

**Feedback** — PF8 CPU and pen-up limits passed despite frequent callback stalls. This remains a responsiveness risk. Recommend a separate presentation budget. Changing 64 px display tiles to 256 px with 64 px dirty subregions improved delivery. A prior snapshot test concealed free deletion because other history already filled the budget. Isolate deletion on a fresh document. About 4 minutes building and 3.5 verifying.

**Seven's checklist** — RP1/2 zoom and transformed landing, RP4/5 smoothing and threshold, RP7/8 eraser and undo, RP9 sustained default and maximum brush speeds. See src/Pen.App.Stage2A/CHECKS.md.

### Wintab: not in this run

No driver range, three buttons, proximity, activation recovery or mapping tests.
