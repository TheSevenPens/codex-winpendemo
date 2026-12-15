# Stage 3 review · Windows

[Build brief](https://github.com/TheSevenPens/devnotes/issues/115) · [Pinned guide](https://github.com/TheSevenPens/devnotes/tree/076c19ad1b408687e4e5c6b36b75b0215450fd8c) · [Performance log](SPEED.md) · [Launcher](LAUNCHER.md)

## 1. What helped most

The checks with a specific wrong result made the most useful tests. A twice-circled square distinguishes non-zero winding from even-odd. Flipping a 71 px box against reversed indices catches a one-pixel shift that two successive flips can hide. A three-pixel opening in a closed ring distinguishes boundary repair from a plain flood. The premultiplied color rule carried through blending in 3A, pickup in 3B and resampling in 3C.

## 2. What is wrong or missing technically

- **3A.** Define which backdrop Merge Down must preserve. A blend over a partially transparent lower layer can depend on the background. The same flattened pixels cannot guarantee the old blend on every future backdrop. Test the visible result and transparent export separately.
- **3B.** A canceled benchmark can report nearly free frames. Assert continuous input, one new revision and a completed lift. Use history revision because the byte budget can evict an entry during a successful edit.
- **3C.** Specify the interaction between the selection and fill connectivity. Here the bucket finds the connected component on the chosen reference, closes gaps and expands, then clips the write by the selection. A disconnected selected island can receive paint if connected through the reference. A different policy would use the selection as an extra flood barrier.
- Specify how the clipping warning counts partial edge pixels. This build measures the selected weight of source centers outside the document after transformation. A filter footprint can cross the boundary even when its center stays inside.

## 3. Reading it as an agent with no background

Give implementers one small worked example in document, viewport and desktop coordinates. Identify the location of the pixel center, where Windows scaling enters, and the single inverse view transform. Then ask them to use the same points for every brush, lasso, guide and transform handle. Testing just an unrotated view leaves transposed axes and duplicated scale conversions invisible.

## 4. Teaching and examples

Show state over time. A before-and-after picture cannot show whether the preview lost pixels while floating off the canvas, whether the eraser writes black or white on a mask, or whether a lifting stroke left stale tiles. Include a sequence with the expected byte values after a preview, a cancel, a second edit and an undo.

## 5. The stages and steps

The order worked. A single compositing path made mask painting and later selection clipping testable on small documents. Smudge required a separate edit path because a dab reads prior changes. Selection tests then had to cover both paths. Keep each app independently launchable and run the older windows after shared engine changes. Keep the manual checklists available for [3A](src/Pen.App.Stage3A/CHECKS.md), [3B](src/Pen.App.Stage3B/CHECKS.md) and [3C](src/Pen.App.Stage3C/CHECKS.md).

## 6. The specs and brief

Include a compact desktop layout budget and a control inventory in each brief. This build reuses the tool groups, numeric settings, dropdowns, layer rows and pressure editor. Selection options replace brush options without moving the canvas. The mode buttons work without a keyboard. Test controls by name as the list grows. A test that assumed Hardness was the last slider failed when we added spacing and texture.

## 7. Confidence

Automated evidence covers deterministic pixel behavior, six simulated scales, real Windows layouts, recorded inputs and guarded synthetic pen delivery. The real-pen checks remain pending. In particular, physical testing is needed for hover precision, the feel of the string, barrel twist, handle target sizes and small stylus movements on lift. A passing work-time test can still have visible frame gaps.

## 8. The five changes that would help most

1. Provide shared reference scenes with expected pixels for translucent blends, asymmetric tips, soft masks and odd-sized transforms.
2. Give the desktop shell measured layout constraints and require independently tested reusable controls.
3. Define a stroke lifecycle test that fails on cancellation, missed input or missing commit, even when timing looks excellent.
4. Require duplicate-path strokes, preview cancellation and a final sample that arrives after the last displayed frame. Record rebuild costs and cache memory alongside steady drawing.
5. Report five consecutive trials, a sustained hover/draw run and per-brush long intervals. Keep input work, callback intervals and actual presentation timestamps separate.

## 9. The Windows track

The document mask, non-zero scan conversion, premultiplied interpolation, scanline fill, transform math, brush response and undo are platform independent. Avalonia owns the overlay, image upload, window activation, shortcut routing and DPI conversion. Document the WinPenKit screen origin, pressure normalization, hover-to-contact transitions and cancellation on focus loss together. A guarded synthetic pen should verify foreground window, target and origin before every packet. Log renderer, GPU, driver, scale and refresh rate. A callback gap alone cannot identify the compositor or GPU as its cause.

This run uses Avalonia Pointer. Wintab and physical device behavior were outside the automated run.
