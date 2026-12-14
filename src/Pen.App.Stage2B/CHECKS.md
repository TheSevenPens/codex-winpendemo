# Stage 2B evaluation and hand test

Run `pwsh -File tools/run-checks.ps1 -Faults -Inject` from the repository on an idle Windows desktop. Keep the test windows unobstructed. Exit 2 means incomplete. [Release measurements](../../SPEED.md) · [Stage 1](../Pen.App.Stage1/CHECKS.md) · [2A](../Pen.App.Stage2A/CHECKS.md)

## Evidence and limits

| Item | Windows implementation or exclusion |
| --- | --- |
| M0 | Avalonia Pointer session, real HWND, synthetic contact and trace playback. |
| M1 | Board uses device pixels and 96 DPI bitmaps. WS3–5 in tester and V9 in painters. |
| M2 | Receive subtracts the current board origin for each point. |
| M3 | Double coordinates go through the inverse matrix. Only raster bounds and picked pixel indices are integral. |
| M4 | Desktop precision does not establish tablet resolution. |
| M5 | Batch drain through IPenSession. V7 counts the whole synthetic run. |
| M6 | Only the mouse takes the separate left-button canvas path. No palm or two-device hardware validation. |
| M7 | PenButtonTracker and positive pressure. |
| M8 | Up commits and catches up to last contact. |
| M9 | Cancel discards masks. No final dab at cancellation. |
| M10 | Deactivation and inactivity cancel. Intentional spray exempts inactivity. Capture interruption still needs real testing. |
| M11 | Clear cancels via document edit, Backspace adds one undo. |
| M12 | Cursor hidden on exit. No proximity report. |
| M13 | Tablet gesture query tested. Canvas has no layer context menu. |
| M14 | CSS touch action does not apply. |
| M15 | No report-rate UI in the painter. |
| M16 | Chromium twist versions do not apply. |
| M16b/c | Temporary eraser and independent tracked buttons. Physical end and barrel pending. |
| M17 | Max coverage except deliberate flow. L3 and Q tests. |
| M18 | Carried spacing and resampling across points. |
| M19 | Sample smoothing, explicit clock only for spray. |
| M20 | Same pen conversion for replay and live. Independent path comparison shares brush code. |
| M21 | Recording writer outside scope. Replay retains fractional positions. |
| M22 | Fixed 4000 × 3000 document. |
| M23 | Six arithmetic scales. Screen capture only at actual 225%. |
| M24 | Selected mutations in tools/faults.ps1. Grouped checks share IDs. Not a mutation per assertion. |
| M25 | No browser readback hint. |
| M26 | PF6–8 and earlier PF1–5, wall gaps separated from measured work. |
| M27 | Tile commits and end-region redraw. |
| M28 | No DOM layout. Desktop origin is read on delivery. |
| M29 | Board and sample mapping use View. V7 injected. |
| M30 | V4, V5, V9 inspect screen pixels. |
| M31 | T2 and V8 compare tilt orientation. |
| M32 | Removal leaves lower-layer pixels intact. |
| M33 | Live and final share Paint. Tile display rounds intermediate colors and can differ slightly from a full float composite. |
| M34 | Stroke tile swaps and a 203-edit budget test. Structural edits and clear can retain entire layers. |
| M35 | Q4 catch-up. |
| M36 | T1 and PF8 stationary spray. |
| M37 | PF8 includes 65° and upright Pencil, cached grain. |
| M38 | One drain and flush per requested frame. Delayed callbacks remain measurable. |
| M39 | Q5 inserts dabs along tapered ends. |
| M40 | Mask applied at target layer during compositing. |
| M41 | Normal blending only. |
| M42 | Only dirty tiles are recomposed, through all visible layers. No deep-stack optimization. |
| M43–48 | No smudge, velocity dynamics, symmetry, selections, transforms or flood fill. |
| M49 | Fixed docks, theme changes, Tab and main menu center hit tests. |
| M50 | Registry, clash check, focused slider, shortcut search and E. Modifier holds and editing remain event-specific. |
| M51 | 64 px dirty units in 256 px display tiles. |
| M52 | Revision-based close warning. Export never clears it, including after undo to blank. |
| M53–54 | Only flat PNG. No layered save or autosave. |
| M55–58 | Vector editing and background autosave outside scope. |
| M59 | No predictions or disk-backed undo. |

The web server, GitHub Pages, browser developer protocol and browser file URLs are replaced by Windows startup, replay, desktop screen capture and synthetic pen delivery. No Wintab session, mapping, driver pressure range, proximity, three-button or API-switch checks.

## Real pen pending for Seven

1. RP1. At actual size zoom over a line, inspect crisp 200% and 400% pixels and cursor anchoring.
2. RP2. Rotate 30°, mirror and draw under the nib.
3. RP3. Lean Pencil right and repeat with 90° rotation. Compare the screen direction.
4. RP4. High position smoothing should lag and catch up at lift.
5. RP5. Set the lower pressure node to 10%. Touch lightly and increase pressure.
6. RP6. Hold Airbrush for two seconds with spray disabled, then enabled. Only the second should build up.
7. RP7. Paint two layers and use the eraser end. Check the lower color and that the previous brush returns.
8. RP8. Undo and redo ten strokes individually.
9. RP9. Draw fast for several seconds at Fit and 200% with all four brushes at default and 300 px. Lean Pencil 65°. Look for lag during motion and a stall on lift.
10. RP10. Import a sketch, dim and lock it, ink above it, erase a mistake, hide the sketch and open both PNGs. Verify 4000 × 3000, opaque paper versus transparency and solid white ink. Keep the original sketch.
11. Dismiss settings with a small pen drag. Check no ink or undo. Try dock crossings, focus loss, long-press, close cancellation, favorites and promotion persistence after restart. Then run 2A and Stage 1 checklists.

[Fresh-clone run excerpts including all caught faults](verified.txt) · [counts and procedure](../../STEP-12.md)
