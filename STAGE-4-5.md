# Windows stages 4A through 5B

[Launcher and physical pen workflows](LAUNCHER.md) · [Pinned Windows brief](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/stages.md)

## 1. What helped most

The reference-photo workflow ties together three distinct lifetimes. The brush and color follow the user, the view belongs to the document, and an unfinished transform belongs to a specific layer. Testing an odd-sized photo and a different-sized painting caught assumptions that a pair of 4000 × 3000 documents hides.

## 2. What is wrong or missing technically

The desktop needs explicit ownership of callbacks. A layer opacity control created once must look up the current document for each new gesture. Selection menu commands need the same treatment. A tab switch releases the display cache and fits a new page once. Canvas-only mode originally brought back an empty-window panel on top of the painting and suppressed keyboard input. The Bracket test caught it.

Track a saved history identity. A stack depth repeats after an undo and a new branch. An edit arriving after Save begins must remain dirty after the worker finishes. Recovery retains the prior complete file until the replacement has flushed. An instance lock excludes running writers.

## 3. Reading it as an agent with no background

Supply a tiny, versioned interoperability fixture alongside the prose. Include a tree, its premultiplied pixels, the exact mask representation, brush samples with pressure, the container and its expected fallback. Local round trips alone cannot establish compatibility with other writers.

## 4. Teaching and examples

Use a line from x=10 to 110 with reference crossings at 40 and 75. A centerline hit at 55 removes the span from 40 to 75 in intersection mode. With an 11-pixel eraser, Touched part leaves ends at 49.5 and 60.5. Repeat with reference scope disabled. Compare both the coordinates and the painted ends. The regression tests also connect all four combinations of endpoint directions.

## 5. The stages and steps

| Stage | Automated evidence | Physical pen check still pending |
| --- | --- | --- |
| 4A | History branching, shared clipboard stride, limits, active commands, view, close, timed tab switch | Make A4, open a photo, pick its color, paste a selection, transform it, switch, undo, cancel close |
| 4B | All 32,896 valid alpha/channel pairs, stacked save and reload, same bytes locally, injected write failure, conflicting file, open lock, isolated recovery, real child process killed during its second write | Save while painting, reopen, close with Cancel, recover a disposable painting |
| 5A | Centerline hit, intersections, scope, fractional cuts, eraser end, rasterize undo, editable merge, transform, locked fallback and vector round trip | Erase a loop up to a crossing with the tip and eraser end, compare trimmed ends at high zoom |
| 5B | Constrained and centered figures, copy/paste/delete, cubic handles, transformed width, all endpoint directions, fill boundaries including the path option | Move objects and anchors, rotate, connect reversed paths, simplify, fill under the paths and reopen |

See [the ten-stage timing report](SPEED.md#ten-stage-run) and [per-check timing data](FRAME-TIMINGS.csv). The final Release build passed 266 tests, including three geometry tests and two partial-repaint tests added after the original build. The runner includes all ten executables. The gallery checks both themes at four widths. The five new deliberate faults cover history identity, file conflict detection, eraser mode, endpoint direction and reference barriers. The six-scale arithmetic checks inherited from earlier stages do not demonstrate every vector interaction at six physical scales.

## 6. The specs and brief

Require separate evidence for stroke geometry, raster output and delivery timing. Retain raw per-frame distributions, report the work done on release, and benchmark a dense scene and a thick stroke independently. The timed tab check covers two ten-layer blank 12 MP canvases through tile upload. Presentation and heavily painted canvases require additional measurement.

## 7. Confidence

The apps use 8-bit sRGB. The OpenRaster path supports standard layers with offsets, groups, masks, clipping, opacity, locks, adjustments, blend modes, paper and a private vector payload. Paths are sampled at brush dabs. The file includes PNG fallbacks. Undo history, selection and viewport are session state. The test suite verifies local round trips. Web byte identity and third-party interoperability remain unverified. Unknown layer payloads are retained locked. Arbitrary unknown attributes on otherwise recognized layers have no general preservation guarantee.

This is an implementation through the last numbered stage, with acceptance gaps. Erasure intersects sampled segments. It previews a swipe, then calculates and paints the result on release. The current tests measure that cost separately against the pen-up limit. They do not establish the guide's continuous live eraser budget, exact cubic roots, or unchanged pixels for every scatter, taper and symmetry combination. Whole-stroke selection uses centerline samples. Local point edits preserve samples outside the adjacent spans in the regression case. Complex self-crossings and editing after multiple insertions need further comparison. Connect uses the first stroke's style. Reference fill samples marked layers and does not reproduce every nested adjustment combination. The budget counts layer storage and history, not transient encoders, display caches or all snapshot copies. A complete port of every guide fault ID remains open.

## 8. The five changes that would help most

1. Specify callback ownership, empty-window visibility and shortcuts in a multi-tab shell.
2. Include a saved-state timeline with branching, undo during encoding and close during recovery writes.
3. Publish interoperable fixtures for layered files and future layer types.
4. Give exact geometric and pixel expectations for eraser cuts, shape endpoints and fill walls.
5. Measure editing frames, release work and presentation independently with the same frame thresholds at every stage.

## 9. The Windows track

WinPenKit routes converted desktop samples through the view before editing. Avalonia owns focus, native file pickers, pen capture, compact controls, keyboard routing and overlay drawing. Core geometry, rasterization, history, PNG and OpenRaster run independently of the window. The Windows checks use file sharing, atomic replacement and a per-process lock in Local Application Data. Browser downloads, origin quotas, browser shortcut interception and page lifecycle events do not apply. Wintab and the separate tablet app are outside this Windows track. Physical pen checks are pending throughout.
