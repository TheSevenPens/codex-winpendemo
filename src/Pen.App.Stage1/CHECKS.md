# Pen tester acceptance

Windows 11 Pro build 26200, RTX 3060, 59 Hz reported, 225%, Release, Avalonia Pointer. Scope is diagnostic drawing (All and Draw, plus the relevant Paint checks). Run `pwsh -File tools/run-checks.ps1 -Faults -Inject` on an idle desktop. [Measurements](../../SPEED.md) · [Injection detail](../../STEP-03.md)

## Evaluation

| Item | Assessment and evidence |
| --- | --- |
| M0 | Injected pen reached the real readouts. Physical device pending. |
| M1 | Pass. WS3, WS5, D1, D2 and D4 via V9. 300 × 200 pixels plus exact border. |
| M2 | Pass. Current window and layout positions in Accept. WI3 moves the window. |
| M3 | Pass. WI1 and WI2 bound coordinate and turn error. |
| M4 | Pass. Labels describe desktop and canvas pixels. Raw maximum is the session range. |
| M5 | Pass. WinPenKit retains intermediate points in order. I1 counts the delivered contact run. |
| M6 | PointerAllowed rejects touch, right mouse and mouse takeover. Headless I4/I5. Physical palm test pending. IPenSession has no pointer ID to distinguish two pens. |
| M7 | Pass. PenButtonTracker plus positive pressure per point. I8 restarts with barrel held. |
| M8 | Pass. I9 checks the gap after release. |
| M9 | Pass. Cancellation restores the committed surface without stamping a coordinate. |
| M10 | I6/I7 check rollback and a fresh stroke. Mouse capture loss, window deactivation and 500 ms timeout are separate. Physical interruption pending. |
| M11 | Pass. Clear drains queued state and abandons the stroke. I10 checks moves after Clear. |
| M12 | Pass for explicit leave, I11. Device proximity is unavailable. |
| M13 | WI6 checks the gesture answer over both canvas and dock. Hardware feedback pending. |
| M14, M16, M23, M25 | Inapplicable. CSS, Chromium twist versions, Playwright scaling and browser readback hints have no native equivalents here. |
| M15 | Pass. Counts received samples over the previous second. |
| M17 | Pass. C3, B8 and B9 distinguish maximum coverage from flow. |
| M18 | Pass. B1, B2, B3 and B7 exercise carried distance and interpolation. |
| M19 | Pass. B4 compares exact pixels after a timestamp change. B10 explicitly enables timed flow. |
| M20 | Pass. Replay feeds the same conversion and brush as live input. I2 compares against the direct path. |
| M21 | R1 verifies exact archival row round trips. Live file saving is outside this tester. Session clocks use integer microseconds. |
| M22 | D5 checks growth and drawing beyond the old edge. Shrinking discards out-of-bounds tester pixels. |
| M24 | 17 applicable reference faults caught. See tools/faults.ps1. I12 and I14 are excluded by the Windows track. The DPI failure is documented in step 2. |
| M26 | PF1–5 and WP1–3. See speed log for measured limits and observed variability. |
| M27 | Pass. Only affected tile row ranges are committed. PF2 verifies no extra dirty tiles. |
| M28 | DOM layout inapplicable. Pen readouts update after draining. |
| M29–M31 | No transformed view. WS5 and V9 cover actual-size rendering. |
| M32–M37 | No layer erasing, document stack, undo, smoothing, live airbrush or variable brush-size controls in this stage. The eraser deliberately draws red. |
| M38 | Pass. Frame-driven pen and upload loop. |
| M39–M50 | No taper, advanced compositing, dynamics, symmetry, selections, flood fill or painter shell yet. |
| M51 | Pass. Dirty tiles and row spans. |
| M52–M58 | No persistent documents or vector tools. |
| M59 | Neither predicted points nor undo available. |

S1–4 test coverage, including 12 line angles. C1–4 cover premultiplication, overlay separation, max opacity and recomposition. B5 tests the low-pressure floor and B6 flood-fills a real stroke. R2 normalizes WinPenKit hardware data. WI5 is unrun. E1–4 are replaced by three desktop launch paths. The brief's six scales include 2.25 in place of the checklist's 1.75. Only the actual monitor was screen tested. No system settings changed.

## Seven's real-pen checklist · pending

- Check hover, tap, light starts, slow diagonals, flicks, stillness and the pressure graph. Look for tails, missing starts, broken lines and lag.
- Try all five brushes. Cross one opacity stroke over itself, then draw another. Check both tilt axes, twist where supported, and the red eraser end.
- Hold the barrel before contact, lift and touch again, cross the dock and return. Try palm contact. Check that no hold ring, barrel circle or release wave appears.
- Leave the window and check the outline disappears. Switch away mid-stroke, switch back and draw immediately. Try another monitor if available.
- Check the cursor under the nib. Windows Ink can display an additional hover cursor. No Windows settings were changed.

### Wintab: not in this run

No Wintab driver checks, session switching, three-button test, full driver pressure, proximity exit, overlap recovery or mapping refresh.
