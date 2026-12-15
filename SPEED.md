# Release measurements

2026-12-14 · Windows x64 · RTX 3060 · 225% · 59 Hz reported by Win32_VideoController · Avalonia Pointer

| Layer | Work measured | Result | Frame observations |
| --- | --- | --- | --- |
| 1 | PF1, 100 warmed round / elliptical stamps | 0.0125 / 0.0213 ms each | CPU only |
| 3 | PF3, 64 × 64 update | 0.3053 ms average, 262144 bytes | 0.059 ms last Render, no idle callbacks |
| 3 simulated | PF3, 1× and 3× | 0.2981 / 0.3255 ms | Offscreen, same machine |
| 4–6 | Replay, WM_POINTER | 2071 packets in 718 frames | 11.502 s source duration, exact pixels |
| 2 | PF2 commit | 0.279 ms | 2048 × 1536, no invalidation |
| Hover | PF4 | median 0.036 / p95 0.064 ms | 0 drops |
| Width | PF5 | 0.552 / 2.033 ms | up 0.518, 0 drops |
| Opacity | PF5 | 0.605 / 1.386 ms | up 4.700, 0 drops |
| Tilt direction | PF5 | 0.654 / 1.832 ms | up 0.744, 0 drops |
| Tilt amount | PF5 | 0.659 / 1.181 ms | up 0.687, 0 drops |
| Rotation | PF5 | 0.775 / 2.606 ms | up 0.673, 0 drops |
| Hardware 11.5 s | WA3 timing | 0.489 / 0.911 / 1.948 ms median / p95 / p99 | max 4.066, up 0.632, 0 drops |

Stage 1 times start at packet processing and end after presentation requests. No queue wait or photon latency included. Earlier runs saw intermittent 33 ms callback gaps.

| Work | Cases or size | Time or memory | Detail |
| --- | --- | --- | --- |
| 2A view | 6 scale cases | 14 interaction tests in 118 ms | V9 and sampling screen checks passed |
| 2A document | 200 strokes plus 3 changes | peak 52,828,120 / 25,151,224 bytes | 512 / 24 MiB budgets |
| 2A pressure | Q1–6 and T5 | interaction suite 173 ms | 32, 200 and 300 px tapers |

### Stage 1 callback investigation · 2026-12-14

Compared Release builds with identical timing instrumentation on the RTX 3060 at 225% scaling. Ran `--selftest --speed` five times per path, alternating paths for the last three pairs. Each run collected 199 hover intervals and 99 per brush, or 694 intervals. Counts include all six modes. The existing zero-drop requirement applies to hover, Width and Opacity. All limits and workloads stayed unchanged.

| Rendering preference | Drops by run | Drops in required modes | Longest callback interval | Runs passing 43/43 |
| --- | --- | ---: | ---: | ---: |
| Original ANGLE / DXGI | 6, 7, 6, 6, 5 | 18 | 33.14 ms | 0/5 |
| Native OpenGL (WGL) first | 0, 0, 0, 1, 1 | 0 | 28.16 ms | 5/5 |

The original animation timestamps and stopwatch both jumped about 33 ms, including hover frames with under 1 ms of measured work through canvas rendering and no generation-zero collection. Changing composition preference or batching chart lines did not resolve it. Preferring WGL reduced total gaps from 30 to 2 across 3,470 intervals per path. Both remaining gaps were in Rotation (26.16 and 28.16 ms). This comparison implicates the presentation path on this machine. It does not isolate a driver fault or measure physical display latency.

Stage 1 retains ANGLE and software fallbacks. Other stages are unchanged. Repeat on target hardware before generalizing. Check the recorded interval maximum and individual gaps even on passing runs. The average now divides by the number of measured intervals, excluding the first callback with no predecessor.

### Tracing callback gaps · 2026-12-14

The extended Release gate **failed** with the original drawing paths and unchanged limits. The 104 gallery layouts and 32 replay checks passed. The same RTX 3060 display ran the following five speed trials and one sustained minute per stage.

| Stage | Speed trials passed | Sustained hover gaps / max | Sustained drawing gaps / max |
| --- | ---: | --- | --- |
| 1 | 4/5 | 0 / 19.99 ms | 0 / 19.85 ms |
| 2A | 5/5 | 4 / 33.34 ms | 2 / 33.15 ms |
| 2B | 5/5 | 3 / 30.25 ms | 1 / 27.00 ms |

Stage 1 failed Width in trial 3 with a 29.79 ms gap after rendering ended at 2.86 ms. The painter speed requirements cover work and lift, so passing them can coexist with long intervals. For example, Stage 2A had 63 long stress intervals in trial 2 and 50 in trial 3.

At 200% in Stage 2B, the five trials recorded 7, 11, 12, 12 and 5 long intervals (47/5940). Fit recorded 24/5940. Of those 47 zoomed intervals, 41 were interval 48 or later. All 47 had zero generation-zero collections, work at most 3.74 ms and canvas render end at most 3.95 ms. The animation tick delta matched the wall interval within 0.05 ms. In contrast, the first Round interval at Fit in Stage 2A was long in all five runs, with render end at 30.43–35.09 ms. Keep the first interval in the results.

The gap trace stores the first 12 examples per workload or sustained phase. Counts and maxima cover all intervals. Work measures the prior input and flush. Render end measures time from that callback's start through the last canvas Render return, including any wait before Render. Neither measures GPU completion. The next investigation should correlate these timestamps with UI thread scheduling, compositor events and actual presents.

A tighter tile visibility check recorded 65/5940 gaps at 200% and 20/5940 at Fit. Skipping redraws outside the viewport yielded 42/99 for imported Round at 200%. A separate cursor overlay and a 1 ms timer request also failed to clear the sustained gate. None of these experiments shipped.

Stage 2A ended the minute with two new history entries despite three generated strokes and a final lift. The original trace cannot establish why. The follow-up check records whether each stroke started, whether the window deactivated during it, the history count at each lift and whether contact ended. Both painters recorded three consecutive entries and no deactivation on a separate rerun. Each still had six long intervals. The final automated suite passed 171/171.

### Windows scheduling and presentation trace · 2026-12-14

A [Windows Performance Recorder capture](tools/FrameTrace/README.md) of Stage 2B speed testing matched raw callback timestamps to context switches, ready-thread events, DWM scheduling and application DxgKrnl Present events. The GPU and DesktopComposition light profiles reported zero lost events. Eight intervals exceeded 25.42 ms. The trace reproduced Fit and stress pauses but **no 200% gaps**. It cannot explain every pause seen in other runs.

* During four stationary airbrush gaps (30.89–35.34 ms), no new canvas render followed the preceding callback. The thread issuing most Presents waited twice. The UI thread resumed within 0.02 ms of its final ready event. DWM kept scheduling frames.
* During upright Pencil and imported Fit Pencil, the Present thread was off CPU for about 16 ms. A vertical blank wait event occurred just before the next callback.
* During imported Fit Round and Eraser, the first app Present came 27.18 and 26.95 ms into the interval. Neither showed a long ready-to-running delay on the UI thread. These events do not establish GPU completion or a specific driver fault.

Turning off OpenGL swap synchronization still left gaps and changed callback cadence. That experiment was removed. The retained change redraws the existing canvas when spray is active but no tile is dirty. It costs an extra draw in those frames. It does not add a deposit, upload tiles or request animation after lift. The window checks hold the spray clock at zero to verify redraw, unchanged ink and idle behavior after release.

Five alternating pairs of Stage 2B stress runs with callback logging, without WPR, measured 239 intervals per held-airbrush trial.

| Build | Long intervals per run | Total / 1195 | Maximum |
| --- | --- | ---: | ---: |
| Original | 4, 5, 8, 4, 2 | 23 | 36.31 ms |
| Redraw while spraying | 0, 0, 1, 0, 0 | 1 | 26.87 ms |

All 23 original gaps followed callbacks without a canvas render. The one remaining gap had a canvas render ending at 6.94 ms. All ten stress runs passed the existing work and lift checks.

The separate release gate without tracing **failed**. All 15 speed trials, 172 automated tests, 104 gallery checks and 32 replays passed. In the full five Stage 2B speed runs, held spray recorded 1, 2, 0, 0 and 1 long intervals. Each followed a canvas render. At 200% the other workloads still recorded 50/5940. All three stages completed their sustained strokes. The painters used Round at Fit in the sustained test, separate from the held spray workload.

| Stage | Speed trials passed | Sustained hover gaps / max | Sustained drawing gaps / max |
| --- | ---: | --- | --- |
| 1 | 5/5 | 1 / 28.53 ms | 0 / 19.87 ms |
| 2A | 5/5 | 1 / 33.43 ms | 4 / 33.49 ms |
| 2B | 5/5 | 0 / 23.31 ms | 3 / 27.64 ms |

### Sustained drawing and the GPU cache · 2026-12-14

**The extended release gate passed** on the RTX 3060 at 225%. All 15 speed runs, 181 automated tests, 104 gallery layouts and 32 replay checks passed. The three 60-second runs recorded zero intervals over 25.42 ms out of 10,805. No threshold, workload or warmup changed.

| Stage | Hover max | Drawing max | Sustained gaps | Speed runs passed |
| --- | ---: | ---: | ---: | ---: |
| 1 | 20.90 ms | 20.83 ms | 0/3601 | 5/5 |
| 2A | 20.15 ms | 19.18 ms | 0/3602 | 5/5 |
| 2B | 19.88 ms | 20.84 ms | 0/3602 | 5/5 |

The separate speed runs still showed nine long intervals. Stage 1 had one in Tilt Direction. In Stage 2A the first Round interval at Fit was 31.81–40.52 ms in all five runs. Stage 2B had one imported Fit gap and two stress gaps. Its 200% cases improved from 50/5940 in the preceding suite to 0/5940.

#### How the change was isolated

Windows canceled the elevation prompt before WPR started. For these sustained runs temporary Avalonia draw operations bracketed the canvas commands on the render thread. They sampled the [desktop composition clock](https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmgetcompositiontiminginfo) and thread cycles alongside raw callback timestamps. These samples do not identify kernel waits, individual swap completion, GPU execution time or physical pen latency. The probes were removed before the paired comparison and release gate.

| Instrumented minute | Median canvas command time | p95 | Late callbacks |
| --- | ---: | ---: | ---: |
| Stage 1 default | 0.16 ms | 0.52 ms | 0 |
| Stage 2A default | 10.20 ms | 11.19 ms | 2 |
| Stage 2A 128 MiB | 0.31 ms | 0.54 ms | 0 |
| Stage 2B default | 3.65 ms | 6.24 ms | 5 |
| Stage 2B 128 MiB | 0.06 ms | 0.62 ms | 0 |

The installed Avalonia Skia backend defaults to a 29,491,200-byte resource cache. A 4000 × 3000 BGRA canvas can occupy 48,000,000 bytes before filtering levels, other display copies and window resources. Both painters now allow Skia to retain up to 128 MiB of cached GPU resources per context. This may increase graphics memory use. Stage 1 keeps its default. Changing sampling or borrowing the reduced Fit cache alone did not clear the sustained gate. Original filters, tile layouts and presentation settings remain in place.

In separate uninstrumented minutes Stage 2B recorded eight gaps with the default and zero with 128 MiB. Reversing the order for Stage 2A gave zero with 128 MiB and two with the default. This result supports cache pressure as a contributor on this machine. Repeat on target hardware before choosing a budget, especially with integrated graphics or several windows.

### Stage 2A first stroke after tool selection · 2026-12-14

The earlier suite recorded a long first interval in FastFit.Round in five consecutive runs. The shortcut checks immediately before that workload switch from Round to Eraser and back. Each selection used to recreate nine slider and value rows plus the taper checkbox, leaving layout work for the next frame. Stage 2A now retains these controls. It cancels outgoing previews before changing the selected tool, then refreshes values and constraints. Bracket resizing uses the same controls.

| Stage 2A Round at Fit | Long intervals / 495 | Maximum interval per run (ms) |
| --- | ---: | --- |
| Previous release gate | 5 | 31.81, 40.52, 33.38, 33.39, 35.89 |
| Reused controls | 0 | 17.74, 18.85, 20.05, 18.90, 20.33 |

The first callback interval remains measured. No delay, warmup or threshold change was added. One preliminary run saw a separate 27.00 ms Eraser gap at interval 39. In the final Stage 2A verification all five speed runs passed 40/40 with zero long intervals across the measured workloads. The sustained minute passed 36/36 with zero gaps across 3,601 intervals (hover maximum 21.86 ms, drawing maximum 19.39 ms). Replay passed 9/9 and all 181 solution tests passed. Stage 1 and 2B were unchanged and their performance runs were not repeated for this change.

### Reproducing the release gate

Run `pwsh -NoProfile -File tools/run-checks.ps1 -Performance` on an interactive Windows desktop. Keep the test windows visible and leave the machine idle. The extended run includes solution tests, gallery layouts, stage window checks and replays. It launches each stage in a fresh process for each of five consecutive `--selftest --speed` runs and one `--selftest --sustain` run. All five must pass. The runner retains failures and continues the remaining performance trials. The shorter default command still runs one speed trial per stage. Hardware injection and deliberate fault builds remain separate opt-ins.

Find each trial in `artifacts/performance-<timestamp>` with the adapter, driver and reported refresh rate in `display.json`. The Display line records scale and a renderer hint based on loaded modules. On multi-GPU machines, confirm the active adapter separately. Add `--renderer=angle` to a stage's arguments to compare the older path. Compare counts with the number of intervals, particularly on timed workloads where faster presentation permits more callbacks.

The sustained check alternates ten seconds of hover and ten seconds of drawing three times. It uses real animation callbacks and generated samples, Tilt Direction in Stage 1 and a 16 px Round brush at Fit in both painters. It checks the final lift and ink, counts gaps against the preceding phase and fails if any interval exceeds 1.5 periods at the original 59 Hz reference (25.42 ms). This new gate is independent of the existing per-brush work and lift thresholds. It measures callbacks, not physical input or display latency.

### Painter backend comparison · 2026-12-14

One matched pair of full speed runs per painter at 225% on the RTX 3060. Each row combines all speed workloads for that stage. The work column is the largest individual workload p95. Callback intervals exclude the first callback of each workload.

| Stage | Preference | Long intervals / intervals | Worst work p95 | Peak lift | Checks |
| --- | --- | ---: | ---: | ---: | ---: |
| 2A | ANGLE | 262 / 698 | 8.05 ms | 36.27 ms | 36/36 |
| 2A | WGL | 7 / 873 | 4.80 ms | 35.66 ms | 36/36 |
| 2B | ANGLE | 1673 / 3283 | 13.51 ms | 84.82 ms | 88/88 |
| 2B | WGL | 799 / 3683 | 5.92 ms | 83.66 ms | 88/88 |

The WGL preference helped both painters. Stage 2B's imported drawing at Fit still had 98 long intervals out of 99 per brush. Each matching 200% workload recorded one. Keep testing the fitted view, import and thumbnail variants separately. These results do not establish a performance improvement on every GPU.

### Extended release run · 2026-12-14

The new performance gate **failed**. All 15 speed runs passed their existing limits. The separate 60-second zero-gap requirement caught six long intervals across the painters. All three apps finished three strokes and released contact. The app tests passed 160/160, gallery 104/104 and replays 32/32.

| Stage | Speed trials passed | Long intervals per speed trial | Sustained hover gaps / max | Sustained drawing gaps / max |
| --- | ---: | --- | --- | --- |
| 1 | 5/5 | 0, 0, 0, 0, 0 | 0 / 18.27 ms | 0 / 19.24 ms |
| 2A | 5/5 | 3, 3, 4, 3, 3 | 2 / 37.95 ms | 1 / 33.41 ms |
| 2B | 5/5 | 801, 763, 811, 713, 721 | 0 / 25.19 ms | 3 / 33.34 ms |

In all five 2B trials, Round on the imported image recorded 98 long intervals at Fit and one at 200%. Treat this as a separate reproducible issue from occasional pauses in the sustained test.

### Stage 2B Fit display cache · 2026-12-14

The imported 4000 × 3000 document at Fit repeatedly produced 98 long intervals out of 99 per brush. A filter-only trial with HighQuality instead of MediumQuality still produced 98/99 for each brush. The final change keeps the original filter. It averages each 2 × 2 block of composited pixels and stores the result in a second set of display tiles. Up to 50% zoom, a complete page uses twelve tiles covering 3 million pixels instead of 192 tiles covering 12 million. Both copies receive each changed region, including clears. The extra pixel storage for a complete page is 12 MB before graphics backend overhead. The document, history and exports are unchanged.

Five Release trials before and five after, on the same 225% display with WGL. Each row combines four brushes × 99 callback intervals × five trials. The averages cover 100 callbacks per brush. Long intervals exceed the unchanged 25.42 ms threshold.

| Workload | Before / 1,980 | After / 1,980 | Mean duration before → after |
| --- | ---: | ---: | ---: |
| Fit, thumbnails on | 680 | 5 | 2.484 → 1.646 s |
| Fit, thumbnails off | 1,019 | 7 | 2.631 → 1.648 s |
| Fit, imported drawing | 1,960 | 5 | 3.337 → 1.648 s |
| 200%, thumbnails on | 1 | 22 | 1.647 → 1.647 s |
| 200%, thumbnails off | 1 | 21 | 1.648 → 1.649 s |
| 200%, imported drawing | 20 | 19 | 1.656 → 1.650 s |

All five speed trials passed 92/92. The 200% workloads had more isolated long intervals overall despite similar total time. These runs switch directly between zoom levels. They do not distinguish transition costs from steady-state frame pacing. The separate heavy brush workloads recorded 38 long intervals out of 7,169, down from 128 out of 6,557. Peak lift took 87.01 ms versus 84.82 ms before.

The separate Stage 2B sustained run failed the strict zero-gap check. Hover had 1/1,802 long intervals (maximum 29.31 ms) and drawing had 5/1,797 (maximum 31.49 ms). All three strokes committed. The solution tests passed 163/163 and Stage 2B replay passed 9/9. The Fit optimization addresses the repeatable slowdown on a large imported page. Intermittent callback stalls remain open.

## Stage 2A

| Workload | Averages by second (ms) | p95 / lift (ms) | Long callback gaps |
| --- | --- | --- | --- |
| Round Fit | 0.52 / 0.43 | 0.93 / 2.47 | 1 |
| Round 200% | 0.33 / 0.19 | 0.44 / 5.42 | 0 |
| Round 300 px | 3.77 / 6.09 / 7.30 / 6.22 | 12.79 / 58.61 | 71 |
| Eraser Fit | 0.23 / 0.26 / 0.17 | 0.50 / 2.35 | 33 |
| Eraser 200% | 0.36 / 0.26 | 0.86 / 5.37 | 1 |
| Eraser 300 px | 4.99 / 5.20 / 4.02 / 3.53 | 9.33 / 54.63 | 107 |

PF6 compose 1.546 ms, commit 4.099 ms. PF7 one tile 0.580 ms, view invalidation 0.019 ms, excluding asynchronous GPU work.

## Stage 2B

| Work | Cases or size | Time | Detail |
| --- | --- | --- | --- |
| 2B tools | 63 tests | 6.3 s detailed test command | K1–9 and brush cases |
| 2B PNG | 4000 × 3000, 225% | Light / Dark / System | 574 / 150 / 150 ms incl theme change, pick and compare |
| 2B editor | 225% window | 33/33 incl PNG and popup checks | 11 s incl build and waits |

### Fresh clone at fd308aa

Windows 11 Pro 26200, Release, 225%, 59 Hz, RTX 3060. 4000 × 3000. PF6 compose 1.495 ms and commit 1.982 ms. PF7 one tile 0.676 ms and view invalidation 0.050 ms.

The original 65° Pencil missed both PF8 limits with means 23.23 / 25.86 / 24.75 / 24.60 ms, p95 38.74 ms and lift 275.37 ms. Inner ellipse spans, SIMD grain and parallel tile work brought costs down. This table measures UI callback work including synchronous painting and upload requests. It excludes asynchronous presentation. Gaps above 1.5 refresh periods do occur. They are counted per callback interval and can cover several refreshes. A callback count below 240 in a four-second trial indicates slower delivery. The time-based PF8 batches catch up on late callbacks.

| Brush | Seconds 1–4 mean ms | p95 ms | Lift ms | Callbacks / long gaps | Redraw / touched tiles |
| --- | --- | --- | --- | --- | --- |
| Round | 2.00 / 2.12 / 2.56 / 2.89 | 5.95 | 38.61 | 188 / 51 | 86/1239 |
| Eraser | 1.89 / 2.54 / 2.51 / 2.75 | 6.59 | 32.41 | 181 / 58 | 86/1239 |
| Airbrush | 5.23 / 4.53 / 4.82 / 4.27 | 11.20 | 41.17 | 150 / 88 | 86/1239 |
| Held Airbrush | 1.30 / 1.56 / 2.18 / 1.30 | 4.45 | 0.85 | 172 / 69 | 0/30 |
| Pencil | 7.09 / 8.41 / 7.49 / 9.66 | 14.46 | 82.45 | 110 / 108 | 389/2171 |
| Upright Pencil | 3.26 / 4.41 / 4.13 / 3.96 | 7.08 | 43.90 | 106 / 104 | 389/1239 |

Pencil is leaning 65° unless marked upright. Moving trials use 300 px, 85% smoothing and a 450 px taper. Held Airbrush sprays for four seconds. Movement uses 720 packets over four seconds.

### Fast stroke

Fit / 200% p95 in ms with tool defaults. Each run uses 100 callbacks with three samples per callback. The elapsed times show where delivery fell short of 180 samples/s. Thumbnail work happens on lift. Differences between the two sequences include run-to-run noise and prior paint. Import uses a full-document, opaque PNG decoded into a background layer.

| Brush | Thumbnails | Thumbnails off | Imported background |
| --- | --- | --- | --- |
| Round | 0.97 / 0.91 | 0.97 / 0.80 | 1.51 / 1.44 |
| Eraser | 0.97 / 1.05 | 0.71 / 1.09 | 1.41 / 1.27 |
| Airbrush | 1.94 / 2.57 | 1.60 / 2.59 | 2.90 / 3.73 |
| Pencil | 1.55 / 1.19 | 1.11 / 1.45 | 1.88 / 2.37 |

| Run | Callbacks | Elapsed s | Mean ms by second | p95 ms | Lift ms | Gaps |
| --- | --- | --- | --- | --- | --- | --- |
| ThumbFit.Round | 100 | 3.99 | 0.53/0.42/0.56/0.42 | 0.97 | 1.92 | 98 |
| Thumb200.Round | 100 | 1.68 | 0.45/0.40 | 0.91 | 1.12 | 1 |
| ThumbFit.Eraser | 100 | 3.97 | 0.39/0.38/0.58/0.36 | 0.97 | 0.81 | 98 |
| Thumb200.Eraser | 100 | 1.67 | 0.39/0.36 | 1.05 | 1.35 | 1 |
| ThumbFit.Airbrush | 100 | 3.87 | 0.94/0.83/1.29/1.00 | 1.94 | 1.41 | 98 |
| Thumb200.Airbrush | 100 | 1.67 | 0.95/1.38 | 2.57 | 1.38 | 1 |
| ThumbFit.Pencil | 100 | 3.90 | 0.69/0.59/0.68/0.58 | 1.55 | 1.92 | 98 |
| Thumb200.Pencil | 100 | 1.66 | 0.62/0.67 | 1.19 | 2.65 | 1 |
| OffFit.Round | 100 | 3.68 | 0.46/0.37/0.46/0.46 | 0.97 | 0.88 | 98 |
| Off200.Round | 100 | 1.67 | 0.47/0.44 | 0.80 | 0.92 | 1 |
| OffFit.Eraser | 100 | 3.63 | 0.31/0.40/0.39/0.29 | 0.71 | 1.82 | 98 |
| Off200.Eraser | 100 | 1.66 | 0.43/0.39 | 1.09 | 0.91 | 1 |
| OffFit.Airbrush | 100 | 3.57 | 0.84/0.89/1.07/0.82 | 1.60 | 1.39 | 98 |
| Off200.Airbrush | 100 | 1.67 | 1.22/0.98 | 2.59 | 1.42 | 1 |
| OffFit.Pencil | 100 | 3.63 | 0.47/0.36/0.67/0.43 | 1.11 | 1.80 | 98 |
| Off200.Pencil | 100 | 1.66 | 0.68/0.76 | 1.45 | 0.93 | 1 |
| ImportFit.Round | 100 | 3.90 | 0.82/0.48/0.58/0.75 | 1.51 | 2.85 | 98 |
| Import200.Round | 100 | 1.68 | 0.72/0.65 | 1.44 | 1.62 | 1 |
| ImportFit.Eraser | 100 | 4.30 | 0.59/0.64/0.90/0.67 | 1.41 | 0.93 | 98 |
| Import200.Eraser | 100 | 1.67 | 0.54/0.65 | 1.27 | 0.88 | 1 |
| ImportFit.Airbrush | 100 | 4.25 | 1.58/1.52/2.03/1.51 | 2.90 | 3.32 | 98 |
| Import200.Airbrush | 100 | 1.66 | 1.65/1.92 | 3.73 | 2.69 | 1 |
| ImportFit.Pencil | 100 | 4.33 | 0.84/0.89/1.29/0.93 | 1.88 | 0.90 | 98 |
| Import200.Pencil | 100 | 1.67 | 1.17/0.70 | 2.37 | 1.09 | 1 |

The 2A rerun gave PF8 Round 3.69 / 6.10 / 8.06 / 7.03 ms and lift 42.69 ms. Eraser 4.29 / 4.92 / 2.92 / 4.75 ms and lift 33.87 ms. Stage 1 PF2 0.829 ms, zero extra dirty tiles.

## Stage 3A compositing

Windows x64, RTX 3060, 225%, 59 Hz reported, Release, December 14, 2026. Run `pwsh -NoProfile -File tools/run-checks.ps1 -Performance -Faults` on an idle desktop. See the [walkthrough](src/Pen.App.Stage3A/CHECKS.md). The depth workload uses a 4000 × 3000 document with twelve paint layers, two groups, a mask and an Invert adjustment above the active Multiply layer. It draws 100 callbacks per brush and zoom. The active path reuses 11 preceding root nodes across 2,961 tiles. The first stroke counts.

The combined run failed. Stage 1 PF5.Opacity dropped one frame in trial two. Stage 2A and 2B passed five trials each. Stage 3A initially missed the 5 ms p95 work limit in four trials on Round at Fit, peaking at 6.95 ms. Faster Multiply and Invert math alone still left two failed trials. The final version also skips untouched pixels inside dirty tiles, reusing committed display colors until a stroke changes the tile. Runtime defaults and thresholds are unchanged.

Stage 3A alone repeated five complete speed trials with 113/113 checks in each. The table gives the highest p95 application work in milliseconds across those five runs.

| Brush | Fit | 200% |
| --- | ---: | ---: |
| Round | 1.36 | 0.87 |
| Eraser | 1.30 | 1.73 |
| Airbrush | 1.73 | 1.70 |
| Pencil | 1.29 | 1.34 |

The final five speed runs logged six long intervals overall. One occurred in the 40 depth workloads, Round at Fit in trial three, 38.36 ms after 1.50 ms work and a render ending at 1.62 ms. The others were in PF8, thumbnail and import tests. Those checks gate work and record callback gaps separately. A callback interval does not establish the cause or the exact physical display time.

The separate 60-second hover/draw test passed 69/69 with no long intervals and maxima of 19.19/19.34 ms. Replay passed 9/9. Both dotnet run and a temporary working directory passed 64/64. Final Release tests passed 206/206. The full run caught 65 intentional faults and passed 104 gallery layouts. All six new faults were rechecked after optimization. The four-stage gate remains open. Physical pen and guarded injection were not exercised in this run.

## Stage 3B brushes

December 14, 2026 · Release · Windows x64 · RTX 3060 · 225% · 59 Hz reported

Reproduce with `pwsh -NoProfile -File tools/run-checks.ps1 -Performance -Faults` on an idle desktop. See the [test and pen walkthrough](src/Pen.App.Stage3B/CHECKS.md). Earlier windows were left available by using a separate verification build folder. All times below are milliseconds. Each column reports its worst value across five consecutive Stage 3B speed trials except the last, which totals long callback intervals.

| Workload | Highest one-second mean | Highest p95 | Slowest lift | Long intervals |
| --- | ---: | ---: | ---: | ---: |
| 300 px Smudge | 7.73 | 10.29 | 33.43 | 18 |
| 300 px Blender | 4.87 | 6.59 | 27.13 | 3 |
| 300 px textured round | 5.81 | 6.44 | 94.21 | 6 |
| 12 radial copies at 24 px | 2.37 | 3.11 | 4.72 | 1 |
| 12 radial copies at 64 px | 2.78 | 3.08 | 6.99 | 0 |

The first three workloads use a four-second figure eight at Fit with smoothing and a 450 px taper. Moving brushes start on a two-color checkerboard. The work limit is 16.7 ms for each second's mean, with a 150 ms lift limit. Radial painting dirtied at most 37 and 72 of the 2,961 tiles per frame. Callback pacing is reported independently. Across all 215 timed strokes there were 32 long intervals, including a 38.97 ms Smudge interval. The separate 60-second Round test recorded zero long intervals, with 20.11 ms maximum during hover and 19.02 ms while drawing.

An early Smudge trial reported 0.00 ms lift and almost no work after its first second. We discarded that result. The painter timing checks now require continuous active input, a completed lift, touched tiles and exactly one new document revision. Touched counts reset at stroke start. The next repeat exposed an inherited deep-document Airbrush miss at 5.02 and 5.60 ms p95. Reusing a rendered tile after lift when no later dab changed it brought the highest p95 across the final five runs to 1.25 ms at Fit and 0.96 ms at 200%. The limit stays at 5 ms.

The earlier five-stage run caught 72 deliberate faults, passed 104 gallery layouts and exercised all five apps. After strengthening stroke verification and revising tile handling, the final Release suite passed 227 tests. Stage 3B passed 123/123 five times, 72/72 sustained and 9/9 replay. Physical pen checks and guarded injection remain separate.

## Stage 3C selections and transforms

December 14, 2026 · Release · Windows x64 · RTX 3060 · driver 32.0.16.1088 · OpenGL indicated · 225% · 59 Hz reported. [Pen walkthrough](src/Pen.App.Stage3C/CHECKS.md) · [Stage 3 review](STAGE-3.md)

The six-stage run used an isolated build folder to leave the Stage 3A window available. Reproduce on an idle foreground desktop with `pwsh -NoProfile -File tools/run-checks.ps1 -Performance -Faults -Inject`. The Release suite passed 243 tests, the gallery passed 104 layouts and the fault suite detected 78 deliberate changes.

| App | Passing speed trials | Sustained | Replay | Guarded injection |
| --- | ---: | ---: | ---: | ---: |
| 1 | 4/5 | 36/36 | 14/14 | 33/33 |
| 2A | 5/5 | 36/36 | 9/9 | 32/32 |
| 2B | 5/5 | 66/66 | 9/9 | 62/62 |
| 3A | 5/5 | 69/69 | 9/9 | 65/65 |
| 3B | 5/5 | 72/72 | 9/9 | 68/68 |
| 3C before timer change | 5/5 | 77/78 | 9/9 | 75/75 |

**Combined gate failed.** In Stage 1 trial three, PF5.Width had one 30.04 ms gap after 2.13 ms of work. Stage 3C sustained hover recorded a 25.43 ms interval after 0.01 ms of work. The limit was 25.42 ms. Both failures remain in the results. The hover interval alone does not establish its cause.

The Stage 3C outline timer now runs only for a visible selection outside a transform. A regression check covers hide, clear, reselect and transform. A separate repeat on this revised Stage 3C build passed all five trials at 135/135 each. Sustained input passed 79/79, with zero long intervals and maximum hover/draw intervals of 24.43/19.59 ms. The five speed runs still logged 18 long intervals across 215 inherited timed brush strokes. The earlier six-stage result remains open. No thresholds changed.

| Stage 3C workload | Range across five revised trials |
| --- | ---: |
| Wand on 4000 × 3000 | 87.1–91.0 ms |
| Bucket including gap closing on 4000 × 3000 | 295.4–299.2 ms |
| Drag an 800 × 600 selection at Fit | 16.02–16.13 ms mean callback interval |
| Ink with animated outline | 0.18–0.25 ms p95 work, two dirty tiles at peak |

Wand and bucket timings measure the document operation, excluding the subsequent screen refresh. The drag check measures 60 animation callbacks including waits. It excludes creating the floating image and final exact resampling. The revised build passed 9/9 replay, 76/76 guarded input and 74/74 from each of dotnet run and a temporary working directory. The injected lasso selected 5,031 pixels at 250% zoom with a 30° turn and horizontal mirror. Six-scale simulations and synthetic Windows input do not establish physical pen feel.

<a id="ten-stage-run"></a>

## Ten-stage Windows run · December 14–15, 2026

The combined runner exited 1. All 50 Release speed trials, all ten replays and all ten guarded injection runs passed. The sustained test failed on two stages. No timing limits changed. [Per-check timings and long intervals](FRAME-TIMINGS.csv) include all rows that report drops. A speed trial can pass while logging individual long intervals because its acceptance criteria depend on the workload.

Windows x64, 225% scaling, NVIDIA GeForce RTX 3060, driver 32.0.16.1088, reported 59 Hz, observed OpenGL modules. The long-interval threshold was 25.42 ms. The run used a separate bin/verify output to preserve an existing Stage 3A window. Stage 5B was rebuilt before its first measured trial to include local anchor editing and the restyling check. The eraser tile optimization below followed the combined run.

| Stage | Speed checks per trial (5 trials) | 60 s sustained | Replay | Guarded pen | Long intervals, speed + sustained |
| --- | --- | --- | --- | --- | --- |
| 1 | 44/44 | 35/36 | 14/14 | 33/33 | 1 |
| 2A | 40/40 | 36/36 | 9/9 | 32/32 | 0 |
| 2B | 94/94 | 66/66 | 9/9 | 62/62 | 2 |
| 3A | 113/113 | 67/69 | 9/9 | 65/65 | 9 |
| 3B | 123/123 | 72/72 | 9/9 | 68/68 | 22 |
| 3C | 135/135 | 79/79 | 9/9 | 76/76 | 38 |
| 4A | 141/141 | 84/84 | 9/9 | 81/81 | 13 |
| 4B | 145/145 | 88/88 | 9/9 | 85/85 | 11 |
| 5A | 150/150 | 91/91 | 9/9 | 88/88 | 24 |
| 5B | 155/155 | 95/95 | 9/9 | 92/92 | 14 |

Stage 1 sustained drawing recorded a 26.31 ms callback interval after 0.93 ms of work. Stage 3A recorded 33.40 ms after 16.80 ms of work. Its third stroke lost activation and was canceled, leaving two history entries instead of three. A separate Stage 3A repeat passed 69/69. Three strokes committed and the longest hover and draw intervals were 17.99 and 18.79 ms. This does not replace the failed run. Callback timing alone cannot attribute a stall to the driver or compositor.

### Vector follow-up

The thick-line test uses a 180 px brush and 120 swipe samples. Restricting replay to the tiles covered by the removed dabs and cut ends, plus fast coverage for solid round dabs, reduced the release cost. The regression compares the result with a complete repaint at full and partial opacity and verifies undo and redo. These are CPU timings through the raster cache update. They exclude presentation. The preview displays the swipe and the cut is committed on release.

Five consecutive targeted window runs used `--selftest --speed --regions-only` per vector stage. An earlier overlapping launch was excluded because window focus was unreliable. These targeted runs did not repeat the full brush battery.

| Stage | Checks per run | Dense 2,000 strokes (ms) | Thick stroke (ms) | Restyle 500 (ms) |
| --- | --- | --- | --- | --- |
| 5A | 95/95 | 13.22–16.22 | 10.40–10.57 | — |
| 5B | 100/100 | 13.57–14.65 | 6.91–7.17 | 37.1–38.3 |
