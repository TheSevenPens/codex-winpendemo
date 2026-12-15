# Windows pen apps

[Build brief](https://github.com/TheSevenPens/devnotes/issues/115) · [Guide commit](https://github.com/TheSevenPens/devnotes/tree/076c19ad1b408687e4e5c6b36b75b0215450fd8c) `076c19ad1b408687e4e5c6b36b75b0215450fd8c`

[WinPenKit](https://github.com/TheSevenPens/WinPenKit/tree/e5a7f61b78d64d6a77249b27bd76975af4d6cb4c) `e5a7f61b78d64d6a77249b27bd76975af4d6cb4c`. Windows x64, framework-dependent .NET 10. [Build instructions](README.md).

| App | Automated | Real pen | Checks | Tag |
| --- | --- | --- | --- | --- |
| [Stage 1 · Pen tester](src/Pen.App.Stage1) · [Spec](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-1-pen-tester.md) | Automated suite passed | Pending | [Self-test](src/Pen.App.Stage1/SelfChecks.cs) · [Checklist](src/Pen.App.Stage1/CHECKS.md) | `stage-1-done` |
| [Stage 2A · Painter engine](src/Pen.App.Stage2A) · [Spec](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-2a-painter-engine.md) | Automated suite passed | Pending | [Self-test](src/Pen.App.Stage2A/Checks.cs) · [Checklist](src/Pen.App.Stage2A/CHECKS.md) | `stage-2a-done` |
| [Stage 2B · Painting app](src/Pen.App.Stage2B) · [Spec](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-2b-painting-app.md) | See [report](STEP-12.md) | Pending | [Self-test](src/Pen.App.Stage2B/Checks.cs) · [Checklist](src/Pen.App.Stage2B/CHECKS.md) | `stage-2b-done` |
| [Stage 3A · Compositing](src/Pen.App.Stage3A) · [Spec](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-3a-compositing.md) | [Performance report](SPEED.md#stage-3a-compositing) | Pending | [Self-test](src/Pen.App.Stage3A/DepthChecks.cs) · [Checklist](src/Pen.App.Stage3A/CHECKS.md) | `stage-3a-done` |
| [Stage 3B · Moving paint](src/Pen.App.Stage3B) · [Spec](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-3b-brushes-that-move-paint.md) | [Performance report](SPEED.md#stage-3b-brushes) | Pending | [Brush tests](tests/Pen.Interaction.Tests/BrushDepthTests.cs) · [Checklist](src/Pen.App.Stage3B/CHECKS.md) | `stage-3b-done` |
| [Stage 3C · Selections and transforms](src/Pen.App.Stage3C) · [Spec](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-3c-selections-and-transforms.md) | [Performance report](SPEED.md#stage-3c-selections-and-transforms) | Pending | [Window checks](src/Pen.App.Stage3C/RegionChecks.cs) · [Checklist](src/Pen.App.Stage3C/CHECKS.md) | `stage-3c-done` |
| [Stage 4A · Documents and tabs](src/Pen.App.Stage4A) | [Test notes](STAGE-4-5.md) | Pending | [Regression tests](tests/Pen.Core.Tests/PagesTests.cs) | `stage-4a-done` |
| [Stage 4B · Saving and recovery](src/Pen.App.Stage4B) | [Test notes](STAGE-4-5.md) | Pending | [Regression tests](tests/Pen.Core.Tests/StorageTests.cs) | `stage-4b-done` |
| [Stage 5A · Vector layers](src/Pen.App.Stage5A) | [Test notes](STAGE-4-5.md) | Pending | [Regression tests](tests/Pen.Core.Tests/VectorTests.cs) | `stage-5a-done` |
| [Stage 5B · Vector editing](src/Pen.App.Stage5B) | [Test notes](STAGE-4-5.md) | Pending | [Regression tests](tests/Pen.Core.Tests/ObjectTests.cs) | `stage-5b-done` |

Run `dotnet run --project src/Pen.App.Stage1` or `dotnet run --project src/Pen.App.Stage2A`. Append `-- --selftest` for the live window checks.

Only Avalonia Pointer on Windows x64 is available. The tester displays samples and draws with five diagnostic brushes. Touch is ignored. The tester has no layers, undo, zoom, saving or color controls. The eraser end draws red.

2A uses plain controls, Round and Eraser, 8-bit normal layers, no locks, reordering, renaming, import, export or layered save. No touch, groups, masks, filters, selection, fill or smudge. Closing loses the work.

Run `dotnet run --project src/Pen.App.Stage2B -c Release` for the painting app. Press ? for shortcuts. File imports PNG and JPEG. Both PNG exports flatten the layers. There is no layered save or autosave. 8-bit normal layers only, no groups, masks, blend modes, smudge, selections, transforms, fill or touch. Very fine marks can disappear in sampled thumbnails. Check responsiveness on large tilted strokes. See the [performance log](SPEED.md), [recording credits](tests/recordings/README.md) and [guide review](STEP-13.md).

Run `dotnet run --project src/Pen.App.Stage3A -c Release` to try the [shading workflow](src/Pen.App.Stage3A/CHECKS.md). The separate executable shares the current 2B painter, including its compact controls and rendering fixes. PNG exports flatten groups, masks and adjustments. Closing loses the editable document.

Run `dotnet run --project src/Pen.App.Stage3B -c Release` to try [moving paint](src/Pen.App.Stage3B/CHECKS.md). Brush settings last for the session. PNG export still flattens the drawing. The Stage 3A window remains a separate application.

Run `dotnet run --project src/Pen.App.Stage3C -c Release` for [selections, transforms and fill](src/Pen.App.Stage3C/CHECKS.md). The clipboard is internal. Apply clips off-canvas pixels. Cancel or undo to recover them. The [Stage 3 review](STAGE-3.md) covers the three painter extensions.

## Reading log

1. [build-a-pen-windows-app/README](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/README.md)
2. [build-a-pen-windows-app/0-the-solution](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/0-the-solution.md)
3. [build-a-pen-windows-app/stages](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/stages.md) (platform rules and brief excerpts)
4. [build-a-pen-web-app/specs/README](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/README.md)
5. [build-a-pen-web-app/specs/stage-1-pen-tester](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-1-pen-tester.md)
6. [build-a-pen-web-app/using-with-an-ai-agent](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/using-with-an-ai-agent.md) (selected sections and Avalonia details)
7. [build-a-pen-web-app/architecture](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/architecture.md) (selected sections and Avalonia details)
8. [build-a-scribble-app/framework-deltas](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-scribble-app/framework-deltas.md) (selected sections and Avalonia details)
9. [pen-input-on-windows/pipeline/1-source](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pipeline/1-source.md) (selected sections and Avalonia details)
10. [pen-input-on-windows/pipeline/2-delivery](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pipeline/2-delivery.md) (selected sections and Avalonia details)
11. [pen-input-on-windows/pipeline/3-timing](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pipeline/3-timing.md) (selected sections and Avalonia details)
12. [pen-input-on-windows/pipeline/4-device-to-desktop](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pipeline/4-device-to-desktop.md) (selected sections and Avalonia details)
13. [pen-input-on-windows/pipeline/5-desktop-to-canvas](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pipeline/5-desktop-to-canvas.md) (selected sections and Avalonia details)
14. [pen-input-on-windows/pipeline/6-values](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pipeline/6-values.md) (selected sections and Avalonia details)
15. [build-a-pen-windows-app/2-live-input](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/2-live-input.md)
16. [build-a-pen-windows-app/5-testing](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/5-testing.md) (self-test and replay sections)

Also consulted the [pinned WinPenKit sources](https://github.com/TheSevenPens/WinPenKit/tree/e5a7f61b78d64d6a77249b27bd76975af4d6cb4c) for Scribble.Avalonia startup and gesture handling, AvaloniaPointerSession, PenPoint, PenButtonTracker, HOW_TO_USE excerpts, Diagnostics and PenTilt.

Skipped browser-specific Layers 0, 3 and 6 per the Windows track. Deferred surface, drawing, recordings, performance, later specs and the rest of testing until those steps. No guide reference implementations or earlier builds consulted.
 
### Step 2

[Report](STEP-02.md) · [Speed](SPEED.md)

[ build-a-pen-windows-app/1-surface-and-display.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/1-surface-and-display.md) · [ build-a-pen-windows-app/3-frames-and-speed.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/3-frames-and-speed.md) · [ build-a-pen-web-app/1-surface.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/1-surface.md) · [ build-a-pen-web-app/2-layers.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/2-layers.md) · [ build-a-pen-web-app/performance.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/performance.md) · [ build-a-pen-web-app/painter/1-view.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/1-view.md) · [ build-a-pen-web-app/reference/src/selftest.js ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/reference/src/selftest.js) · [ build-a-pen-web-app/5-brush-engine.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/5-brush-engine.md)

Read the Windows pages, then surface, compositing, performance and view excerpts, S/C test cases and brush sections. Used the test file for expected values.

### Step 3

[Report](STEP-03.md)

[ pen-input-on-windows/pointer-injection/wm-pointer.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/pen-input-on-windows/pointer-injection/wm-pointer.md) · [ build-a-pen-web-app/4-recordings.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/4-recordings.md) · [ build-a-pen-windows-app/5-testing.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/5-testing.md) · [ build-a-pen-web-app/5-brush-engine.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/5-brush-engine.md) · [ build-a-pen-web-app/6-live-input.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/6-live-input.md) · [ build-a-pen-web-app/7-verifying.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/7-verifying.md)

Read [Stroke Corpus FORMAT](https://github.com/TheSevenPens/StrokeCorpus/blob/80fc94d266694e9a35f3e14d1f1343b0be839155/FORMAT.md) first. Reviewed injection, recording and verification sections and I checks. See [fixtures](tests/recordings/README.md).

### Step 4

[Report](STEP-04.md)

[ build-a-pen-web-app/checklist.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/checklist.md) · [ build-a-pen-web-app/how-painting-apps-test-themselves.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/how-painting-apps-test-themselves.md) · [ build-a-pen-web-app/reference/check-faults.mjs ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/reference/check-faults.mjs)

Reviewed the evaluation items, testing themes and named fault cases. See [acceptance](src/Pen.App.Stage1/CHECKS.md).

### Step 5

[Report](STEP-05.md)

[ build-a-pen-web-app/specs/stage-2-painter.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-2-painter.md) · [ build-a-pen-web-app/specs/stage-2a-painter-engine.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-2a-painter-engine.md) · [ build-a-pen-web-app/painter/README.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/README.md) · [ build-a-pen-web-app/painter/1-view.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/1-view.md) · [ painting-app-ui/view-management.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/view-management.md) · [ build-a-pen-web-app/painter/2-layers-and-undo.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/2-layers-and-undo.md) · [ build-a-pen-web-app/painter/3-pressure-and-smoothing.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/3-pressure-and-smoothing.md) · [ processing-pen-data/pressure-curves/README.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/processing-pen-data/pressure-curves/README.md) · [ build-a-pen-web-app/painter/4-brushes-and-tools.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/4-brushes-and-tools.md) · [ painting-app-ui/app-shell.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/app-shell.md)

Reviewed the Part 2 reading table, transform and view rules, then checks and relevant sections of layers, pressure, brushes, performance, shell and architecture. Fit resets rotation and mirrors.

### Step 6

[Report](STEP-06.md)

[ build-a-pen-web-app/painter/2-layers-and-undo.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/2-layers-and-undo.md)

Reviewed the long-session workload and L1–L7 before the history tests.

### Step 7

[Report](STEP-07.md)

[ build-a-pen-web-app/painter/3-pressure-and-smoothing.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/3-pressure-and-smoothing.md) · [ painting-app-ui/app-shell.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/app-shell.md)

Read EMA, catch-up and selective redraw details, plus tap/hold and bracket rules.

### Step 8

[Report](STEP-08.md)

[ build-a-pen-web-app/reference-painter/check-faults.mjs ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/reference-painter/check-faults.mjs) · [ build-a-pen-web-app/painter/4-brushes-and-tools.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/4-brushes-and-tools.md)

Reviewed fault names, performance cases and the physical-pen checklist.

### Step 9

[Report](STEP-09.md)

[ build-a-pen-web-app/specs/stage-2b-painting-app.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/stage-2b-painting-app.md) · [ build-a-pen-web-app/painter/4-brushes-and-tools.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/painter/4-brushes-and-tools.md) · [ painting-app-ui/README.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/README.md) · [ painting-app-ui/view-management.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/view-management.md) · [ painting-app-ui/layer-management.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/layer-management.md) · [ painting-app-ui/colour-picker.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/colour-picker.md) · [ processing-pen-data/pressure-curves/editing-a-curve.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/processing-pen-data/pressure-curves/editing-a-curve.md) · [ build-a-pen-web-app/performance.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/performance.md) · [ painting-app-ui/app-shell.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/app-shell.md)

Reviewed tools, UI sections and checks, ring geometry, pressure editing and performance. The engine is shared with 2A.

### Step 10

[Report](STEP-10.md)

[ painting-app-ui/layer-management.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/layer-management.md) · [ build-a-pen-windows-app/4-files-and-autosave.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/4-files-and-autosave.md)

Read the layer and flat-file sections. Deferred layered saving and autosave.

### Step 11

[Report](STEP-11.md)

[ painting-app-ui/brush-settings.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/brush-settings.md) · [ processing-pen-data/pressure-curves/editing-a-curve.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/processing-pen-data/pressure-curves/editing-a-curve.md) · [ painting-app-ui/app-shell.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/painting-app-ui/app-shell.md)

Revisited shell and curve requirements in the 2B spec. Used the two-level editor and pinned preview section of Brush settings.

### Step 12

[Report](STEP-12.md)

[ build-a-pen-web-app/checklist.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/checklist.md) · [ build-a-pen-web-app/performance.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/performance.md) · [ build-a-pen-web-app/reference-painter/check-faults.mjs ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/reference-painter/check-faults.mjs) · [ build-a-pen-windows-app/5-testing.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/5-testing.md)

Rechecked the evaluation rows, PF8, painter fault descriptions and Windows-specific substitutions. See [2B acceptance](src/Pen.App.Stage2B/CHECKS.md).

### Step 13

[Report](STEP-13.md)

[ build-a-pen-web-app/specs/brief-template.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-web-app/specs/brief-template.md) · [ build-a-pen-windows-app/stages.md ](https://github.com/TheSevenPens/devnotes/blob/076c19ad1b408687e4e5c6b36b75b0215450fd8c/docs/build-a-pen-windows-app/stages.md)

Checked the review headings, test file locations, measurement and platform wording against the pinned tree. Later stages, browser implementation pages and other agents’ work were outside this run.

## Stage 4A · Documents and tabs

Run `dotnet run --project src/Pen.App.Stage4A -c Release`.

Use Ctrl+N for a custom canvas, Ctrl+O to open a reference, Ctrl+Shift+O to import a layer, Ctrl+Tab or Ctrl+Shift+Tab to switch and Ctrl+W to close. Copy a selection across tabs and apply or cancel its transform. Check the dirty mark through undo, redo and branching. Test dropping an image on the canvas and on Layers. Shared memory counts pixels, masks and history, excluding display caches. This stage exports flat images only.

## Stage 4B · Layered files and recovery

Run `dotnet run --project src/Pen.App.Stage4B -c Release`.

Use Ctrl+S or Ctrl+Shift+S for OpenRaster. Ctrl+O also reads image references. Layer pixels, groups, isolation, opacity, blend modes, masks, locks, clipping, adjustment settings, paper and active layer are stored. Selections and history are session-only. Autosave uses %LOCALAPPDATA%/SevenPensDemo/Recovery after a short pause or a minute of activity. Close and cancel a dirty tab, save while editing, then undo back to the saved mark. The automated crash check terminates only its own temporary probe process.

Other editors see a raster fallback. Noninterlaced 8-bit grayscale, grayscale-alpha, RGB and RGBA layers are supported. Palette, interlaced and 16-bit PNG layers are refused. External file conflicts are checked by size and modification time. No cross-application byte identity claim.

## Stage 5A · Vector layers and erasers

Run `dotnet run --project src/Pen.App.Stage5A -c Release`.

Use Layer → New vector layer or ◇+. The View menu controls the path overlay. Mark reference layers from Layer and use Whole line, Up to intersection or Touched part only. Drag across centerlines, then undo. A brush in erase mode and the eraser end also use vector erasure. The orange guide tracks the current swipe. Its cut commits on release. Transform whole strokes or rasterize for partial pixel edits. Save as .ora to keep the editable paths. Stage 4B treats vector payloads as locked fallbacks.

This implementation stores sampled centerlines and per-dab appearance, with linear intersection tests. It does not certify cubic root precision or live eraser frame budgets. Smudge and Blender require pixels.

## Stage 5B · Shapes and editable objects

Run `dotnet run --project src/Pen.App.Stage5B -c Release`.

Use Vector or the second tool row. Draw a line, rectangle or ellipse with Shift to constrain or Alt to center. Tap successive points for a polyline, then Finish line. Switch to Object and tap a path or drag a selection. Drag its centerline to move it, the lower-right handle to scale, or the upper handle to rotate. Use Ctrl+A, Ctrl+C, Ctrl+V or Delete in Object mode. Change width, brush, opacity or foreground color in the dock.

Use Control points to pick a path. Tap again to insert a point. Use Switch corner to expose tangent handles, then Move or insert to drag them. Select end points and choose Connect selected ends, or use Connect to drag between ends. Fill on a pixel layer with a reference vector layer, comparing Include path on and off. See [the review and test notes](STAGE-4-5.md).

Stage tags identify automated implementation checkpoints. The [combined performance report](SPEED.md) retains failures from the full run, including Stage 1 and the interrupted Stage 3A sustained test. Stages 4A and 4B share the build tested with future layer support. Stages 5A and 5B share the optimized eraser build. Physical pen acceptance and the remaining guide checks are separate.
