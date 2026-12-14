## Step 13 of 13 · Guide review

I used [devnotes at 076c19a](https://github.com/TheSevenPens/devnotes/tree/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs) and [WinPenKit at e5a7f61](https://github.com/TheSevenPens/WinPenKit/tree/e5a7f61b78d64d6a77249b27bd76975af4d6cb4c). My strongest recommendation is to keep three measurements separate throughout the guide. Did the intended sample arrive? Was the correct pixel computed? When did the artist see it? In this run the answer to one repeatedly failed to predict the next.

### 1. What helped most

- **The view / The mapping.** “view = pan + R(angle) × zoom × F × doc” gives an implementation-independent contract. The same coefficients drove the board and inverse pen mapping. Add one worked example with a reflected vector next to a translated point. It would explain why a nib direction ignores pan.
- **Pressure and smoothing / The catch-up at the end of a stroke.** “last contact sample” is exactly the distinction a programmer needs. A release can be somewhere else. Q4 became a pixel check at a known endpoint. Keep pairing a processing rule with its visible failure.
- **Layers and undo / A real eraser** says to “scale all four channels”. Seeing a blue layer through the hole is an excellent observable result. Testing alpha as well catches an opaque blue replacement.
- **Performance / Two pen-up costs that grow with the stroke.** “under 150 ms” exposed a separate failure. The tilted Pencil initially took 275.37 ms at lift. The tile counts made it possible to distinguish excessive redraw from the remaining cost of committing a large mask.

### 2. What is wrong or missing (technical)

- **Windows, The surface and the display / Showing it.** The “96 × RenderScaling” recipe with natural sizing failed here on Avalonia 12.1.2. Layout and alignment passed while V9 found 30,749 mismatches. With 96 DPI bitmaps and an explicit destination scaled from pixels to DIPs the error count went to zero. This result applies to the tested overload and version.
- **Windows, Live input / Starting a session and Checks.** The example uses `new AvaloniaPointerSession(canvas)`. WI4 requires delivery across dock boundaries. Use the window as the receiver, filter only the start by canvas bounds and finish or cancel the captured contact. The two asymmetric WI4 cases belong beside that snippet.
- **Windows, Live input / I1.** “within 0.01 document pixel” combines OS injection rounding and app conversion. All 110 arbitrary integer targets arrived, yet some missed. A separate hover calibration located representable targets and gave 0.00935 px worst error. Replay subtraction alone was within 2.29 × 10⁻¹³ px. Publish the uncalibrated residual as well as the calibrated result. Require an in-place lift when testing coordinates.
- **Stage 2A / How it is checked, Brush keys.** “ten times from 3 px and from 300 px” cannot establish equal growth with a 300 px maximum and 1 px minimum increment. Compare two interior sizes over a range that stays below the cap. Test 3 and 300 separately for minimum step and saturation.
- **Layers and undo / A long-session test.** “50 recorded strokes four times” and “After 200 edits” differ by the intervening property changes. Specify 203 edits, checkpoints at 153 and 203 and whether the budget measures retained edit payload or live heap. Here a 24 MiB payload budget retained 100 edits and dropped 103. One faulty deletion test originally passed because earlier edits already filled the budget. Test the deletion charge on an empty history too.

### 3. Reading it as an agent with no background

In the order a newcomer would encounter them:

1. **The solution / Building and running.** “one exit code” is good, but a template can fail before that first run. The xUnit v2 template and Avalonia.Headless.XUnit 12.1.2 brought in duplicate FactAttribute definitions. Give a tested package set including xUnit v3, Avalonia.HarfBuzz and UseHarfBuzz, plus a one-window smoke test. I used the pinned Scribble example and .NET build diagnostics to resolve this.
2. **Stage 1 / Readouts panel.** “pointing right and turning clockwise” is clear. WinPenKit PenTilt gives 270° for right in its convention. Without reading the library I could easily have displayed the raw angle under the guide's label. Put a four-direction table and the upright special case next to the first readout.
3. **The surface and the display / Showing it.** Framework intuition suggests letting natural bitmap dimensions do the work. The physical screen check caught that mistake. Show 144 device pixels at 225% as a destination 64 DIPs wide, and draw a colored border at both edges.
4. **Layers and undo / How big is a document?** “8 bits per channel” arrived in time to discourage float document layers and whole-layer stroke snapshots. One 4000 × 3000 RGBA8 layer is 48,000,000 bytes. Show the cost of ten snapshots beside a 64 × 64 tile's 16,384 bytes.
5. **Stage 2B / Where the guide does not help yet.** “Convert to premultiplied alpha” leaves channel order, row stride and export rounding to the implementer. I used Windows image decoding into premultiplied BGRA, converted to the core layout and wrote straight RGBA PNGs. Add one half-transparent red pixel, stored as (128,0,0,128), exported as (255,0,0,128), and a ramp test. It exposes channel swaps and double multiplication.

### 4. Teaching: how the guide is written

**Stages and the brief / What changes in every stage** is the best navigation aid. The side-by-side translation from “Pointer Events” to session draining prevents wasted browser work. Add a third column with the first Windows acceptance ID. Place a little glossary before the solution diagram. DIP, desktop pixel, bitmap pixel and document pixel all appear as numbers, and differ even with a stationary window. A sketch of one point crossing those four spaces would teach more than another API list.

**Windows, Testing / The core checks, ported by ID** says “Each web reference has a `test.mjs`”. At this pin the first two relevant files are `reference/src/selftest.js` and `reference-painter/src/selftest.js`. Provide a machine-readable index of IDs, input fixtures, expected outputs and fault names separate from reference implementations. Distinguish an assertion from a test method. Some of my checks group multiple IDs under one method, so a method count cannot establish one-to-one coverage.

**Reading log.** LAUNCHER.md in the app contains the ordered pinned links and scope of each reading. In sequence:

- Step 1. Windows overview, solution, stages, web spec overview and tester, agent guidance, architecture, framework differences, Windows pipeline 1–6, live input, testing, then WinPenKit session, diagnostics and Scribble material.
- Steps 2–4. Windows display and frames, web surface, layers, performance, view and tester checks, brush engine, Stroke Corpus FORMAT before fixtures, injection, recording and verification sections, evaluation checklist, self-testing and fault descriptions.
- Steps 5–8. Stage 2 overview, 2A, painter overview and view, view management, undo, smoothing, pressure curves, brushes, shell. Revisited workload, catch-up, keys, fault descriptions and real-pen checks.
- Steps 9–13. 2B, brushes, UI overview, view management, layer management, color picker, curve editing, performance and shell. Revisited layers, Windows file handling, settings, checklist, fault descriptions, Windows testing and this review template.

I used relevant sections of longer pages. I skipped the browser setup, browser presentation and live browser implementation paths, later-stage features, previous runs and reference implementations. I used check definitions, expected values, fixtures and fault descriptions. Keep the reading lists, but mark each link as required now, replaced on Windows or useful later. A separate browser setup list would reduce repeated platform decisions.

### 5. The stages and steps

**Brief template / Stages 1, 2A and 2B.** Keep the split. Step 2 caught a presentation bug before brush work, and the plain 2A controls let the pressure tests run independently of the editor. Move a shortcut registry skeleton into step 5 so commands acquire IDs as soon as the first menus exist. Move a single tilted 300 px stress case to step 9, while the brush loop is still being designed.

Estimates from the reports, with some overlap between building and checking:

| Work | Build | Verify | Main cost |
| --- | --- | --- | --- |
| Step 4, tester finish | 4 min | 4.5 min | Warming real controls, jitter, faults |
| Step 6, document | 2 min | 1 min | Exact history and forced eviction |
| Step 7, pressure | 1.5 min | 45 s | Selective taper and spacing |
| Step 8, 2A finish | 4 min | 3.5 min | Integrated workload and reruns |
| Step 10, layers and PNG | 3 min | 1 min | Import conversion and independent decode |
| Step 12, 2B finish | 3 min | 7 min | Large tilt, all speed variants and clean clone |

Step 12 was the longest verification. Measuring real callbacks and replaying source time sets a lower bound. The fresh run alone took about five minutes. Keep a fast focused command alongside the complete runner.

### 6. The specs and this brief

- **Windows, Testing / The core checks, ported by ID** lists 1.75 while **Stage 2B / How it is checked** lists 2.25. I used 1, 1.25, 1.5, 2, 2.25 and 3. Define the set once and link to it. Distinguish arithmetic cases from rendered windows in the report template.
- **Windows, Live input / Cancelling** suggests “500 ms is generous”. **Stage 2B / Brush settings panel** offers “Spray while held still”. A quiet device can look exactly like a missed release. I exempted active spray from the timer and kept deactivation cancellation. Give an explicit recovery policy and a lost-release test with spray enabled. Without hardware confirmation that remains a tradeoff.
- **Stage 2B / How it is checked** asks for the “element at its own centre”. In Avalonia a hit can resolve to a label inside a MenuItem and the popup has its own visual root. Accept the item or a descendant in that root. Opening a layer popup programmatically also bypassed Opening in my test. Selecting on Opened fixed the wrong-layer delete. Retain that test.
- **Issue / How to work** asks for a report after each step. A table of fixed fields would save repeated prose. Keep the separate build and verification times and an explicit place for incomplete runs. Add one line specifying local tags versus publishing commits.

### 7. Your confidence

**Windows, Testing / What only a real pen shows.** Try RP9 first. On the fresh clone the leaning Pencil's worst second took 9.66 ms average work and lift took 82.45 ms. Only 110 callbacks arrived over 4.02 s, with 108 long intervals. I expect the stroke to finish in the right place but suspect visible lag at Fit. Compare 200% and repeat over a large image. Then check RP6 after holding perfectly still, switching away mid-spray and returning. Try slow, light starts, dock crossings, panel dismissal and the physical eraser. Finally reopen the exports and check the sketch-to-ink workflow.

Confidence is strongest in the known-pixel checks, transform arithmetic and history checkpoints. It is weaker for simultaneous hardware input, pressure feel, display transitions, native picker interaction and restart persistence. 76 Release cases and 59 caught mutations describe this suite. They do not certify every reference assertion, every popup or every hardware condition. See the exceptions in steps 4, 8 and 12.

### 8. The five changes that would help most

1. **Windows, The surface and the display / Showing it.** Replace the unqualified bitmap sizing recipe with “For the tested Avalonia version, declare a 96 DPI bitmap. Draw its full pixel rectangle into a destination measured in DIPs. Divide by RenderScaling exactly once. Verify the border and every pixel on the desktop.” Include the failing pattern and version.
2. **Windows, Frames and speed / Measuring, and Performance / PF8.** “Report work time, callback count, elapsed time and gaps longer than 1.5 refresh periods separately. Show the input backlog and the lift cost. A work-budget pass alone does not establish smooth presentation.” The Fit versus 200% difference is easy to miss otherwise.
3. **Windows, Live input / Checks I1 and WI1.** “Report intended desktop position, delivered desktop position and mapped position separately. Start with arbitrary targets. Label calibrated targets, report their residual and lift in place.” Also check the window under the target and current canvas origin before every injection.
4. **Windows, Testing / The core checks, ported by ID.** “Read the ID manifest at the pinned commit. For each row record the test name, assertion, applicable scales, associated fault and reason for exclusion if any.” Include the actual file paths, a common scale list and an example of a failure that escaped a weak test.
5. **Windows, Live input / Starting a session and Cancelling.** “Receive over the window. A contact starts on one surface and keeps its owner through release or cancellation. A dismissing tap owns the entire contact. Test dock-to-canvas, canvas-to-dock, panel dismissal and idle spray separately.” Include a small state diagram before the session snippet.

### 9. The Windows track

**The solution / The three layers as projects.** Coverage masks, spacing, pressure response, smoothing, the view matrix, premultiplied compositing, sparse tile history, palette geometry and straight-alpha PNG encoding carried over into ordinary .NET code. The long-session test and the comparison of full and selective taper redraw were particularly portable. Avalonia stays at the edge for the message loop, display, popups and dialogs. WinPenKit supplies input and replay conversion data. There was no need for a UI dependency in brush math.

**Live input / Draining, once per frame and Contact, hover, buttons and the eraser.** Put the minimum WinPenKit contract directly in the track. Show the IPenSession lifetime, how to drain until empty, where MaxPressure comes from, the units of DesktopX/Y and timestamp, PenButtonTracker updates for every point including release, the eraser flag and reset on interruption. State the angle convention explicitly. Show which information the selected backend cannot supply. I needed the pinned library types, PenTilt and Scribble.Avalonia to settle those details.

**Frames and speed / One frame loop.** “Ask for the next one” needs a replay qualification. An early implementation made 297,171 requests/callbacks during the hardware trace. Waiting for the next due packet before requesting a frame gave 718 frames over 11.5 seconds. Explain that the recording clock schedules availability and the UI callback batches what is ready.

**Stages and the brief / Stage 2B.** “Window.Closing” is a useful translation. Add a two-phase example that cancels the first close, asks once and allows a confirmed close. Flat PNG export cannot restore edits. A warning must survive export. For imports, add the BGRA ramp example and explain local paths versus storage-provider streams.

**Review work** — About 1.5 minutes drafting and 40 seconds cross-checking against the pinned sections, prior reports and fresh-run log. No application code changed in this step. Timing figures above are from the Release runs.

### Wintab: not in this run

No Wintab session was opened. Driver-specific pressure, three barrel buttons, proximity, activation recovery, mapping and backend switching remain untested. Real pen pending for all three stages.
