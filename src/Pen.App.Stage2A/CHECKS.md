# Painter engine evaluation

Windows 11 Pro 26200 x64, Release, RTX 3060, 225%, 59 Hz reported, Avalonia Pointer. [Timing log](../../SPEED.md) and [earlier input checks](../Pen.App.Stage1/CHECKS.md).

| Checklist | Evidence |
| --- | --- |
| M0–M5 | Session, floating desktop subtraction, shared PenStream, screen patch and recorded replay. No claim of hardware precision. |
| M6–M12 | Touch filtered. Mouse has its own captured left-button path. Contact by tracker plus pressure, cancel on deactivation and timeout. No Clear in 2A. Cursor exits the board. Simultaneous physical devices pending. |
| M13–M16 | Gesture query tested. No browser CSS, Chromium twist version or sample-rate readout. |
| M17–M21 | Maximum coverage mask, distance spacing, sample-based EMA, shared transform and playback. No user recording save command. |
| M22–M28 | Fixed-size picture by design. Actual screen capture, fault build and timing. No browser context hints. Dirty tiles committed by swap. |
| M29 | One matrix and its inverse, constructed view marks and injected zigzag. |
| M30 | V4/V5/V9 compare real screen samples. |
| M31 | Tilt and twist transformed as vectors. Pencil rendering is in 2B. |
| M32 | L2 reveals the lower layer and zeros alpha. |
| M33 | L3 compares live and committed composite. |
| M34 | L4–7 and 203-edit history workload, 64 pixel tiles. |
| M35 | Q4 catch-up at the last contact. |
| M36 | Airbrush deferred. |
| M37–M39 | PF8, dirty tiles, Q5 selective taper redraw, real callback gaps logged separately from work. |
| M40–M48 | No advanced layers, dynamics, symmetry, selections or fill. |
| M49 | Dock columns stay fixed through section and theme changes. No exhaustive automated hit testing of popup surfaces. |
| M50 | Menu gestures, pen and brush keys. Registry deferred to 2B. |
| M51 | Individual tiles tracked and grouped into 256 pixel display bitmaps. |
| M52–M59 | No persistent documents, vectors, predictions or autosave. Undo uses in-memory swaps, no I/O. |

## Real pen pending

- RP1 and RP2. Zoom over a line and confirm cursor anchoring and 100% sharpness. Draw after rotating and mirroring.
- RP4 and RP5. Check catch-up at high smoothing and a 10% pressure dead zone.
- RP7 and RP8. Erase over a second layer with the pen end. Undo and redo ten strokes.
- RP9. Draw long strokes at Fit and 200%, both brushes at default and 300 px. Watch the moment of lift.
- Verify a dock crossing, hover exit, focus switch and gesture suppression.

### Wintab: not in this run

No driver tests, API switching, three-button input, proximity, mapping refresh or activation recovery.
