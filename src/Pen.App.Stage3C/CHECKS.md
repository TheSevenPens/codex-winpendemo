# Stage 3C · Selections, transforms and fill

Launch `dotnet run --project src/Pen.App.Stage3C -c Release` on Windows. Start with a disposable drawing. The application shares the [Stage 3A](../Pen.App.Stage3A/CHECKS.md) and [Stage 3B](../Pen.App.Stage3B/CHECKS.md) painter sources. PNG export flattens the picture and closing discards editable data.

## Manual pen walkthrough

1. On an upper layer, ink a closed shape and another with a small break. Leave a paint layer below for flats. Rotate and mirror the view. Choose **Select** and lasso part of the ink. Lift to close. Trace a loop twice in the same direction and check that the center stays selected.
2. Try Rectangle and Ellipse with Equal sides and From center. Try Polygon by tapping corners and closing on the first point or double-tapping. Use all four mode buttons with the pen alone. Shift adds, Alt subtracts and Shift+Alt intersects. Hold Ctrl for equal sides or C for center drawing.
3. Try all, none, reselect and invert in **Select**. Ctrl+A selects all, Ctrl+D clears the selection, Ctrl+Shift+D restores it, Ctrl+Shift+I inverts, and Ctrl+H toggles the outline. Set Radius before Grow, Shrink or Feather. Feather px affects new shapes. The dashes should move without modifying the document.
4. Press Ctrl+T or choose Transform. Drag inside to move, use a corner to scale and use an edge to stretch. Set width to 90% with proportions locked, then rotate slightly using the outside circle. Try 15° snapping and each filter. Auto uses nearest for unit-scale integer moves and quarter turns, bilinear otherwise. X and Y are offsets in document pixels.
5. Drag half the selection outside. Confirm a clipping warning and an estimate on release. Bring the selection back and cancel. Repeat and apply. Only Apply discards pixels beyond the document. Undo should restore the paint and the old outline together. With no selection, flip the whole layer and flip back. Check handles at high scale.
6. Select inside the ink with Wand. Compare current-layer sampling with All visible layers. Switch to the lower paint layer. Choose Fill and sample all visible layers. Compare a 3 px break with Close gaps at 0 and 4. Try Expand at 0 and 1 under anti-aliased edges. Inspect for leaks and light halos.
7. Paint a shadow, use Smudge, erase, then clear. Repeat on a layer mask. Check that pixels outside the selection stay unchanged and feathered edges are partial. Ctrl+X, Ctrl+C and Ctrl+V use the in-app clipboard. Paste creates a new layer above the current one, at the original coordinates.

## Automated checks

Append `-- --selftest --speed --regions-only` for the focused real-window checks, including overlay painting, flood speed and drag timing. Omit `--regions-only` for inherited brush and compositor timings. Use `-- --selftest --inject` on an idle desktop with the window in front to check synthetic Windows pen delivery. The injected circle uses a 30° turn, horizontal mirror and 250% zoom.

- [Mask, flood and transform tests](../../tests/Pen.Core.Tests/RegionTests.cs)
- [Six-scale brush and view tests](../../tests/Pen.Interaction.Tests/SelectionWorkflowTests.cs)
- [Window, performance and guarded input checks](RegionChecks.cs)
- [Stage 3 review](../../STAGE-3.md)

## Limits

One paint layer or mask transforms at a time. Keep the original layer if you need to recover pixels after history eviction. The drag preview uses a floating bitmap, so blending, masks and resampling can look different while moving. Release recomputes the layer from the original pixels. The warning estimates loss from transformed source pixel centers. It can differ from the final anti-aliased edge. There is no system clipboard integration, saved selection, multi-layer transform or layered save.
