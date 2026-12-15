# Stage 3A · Compositing

Run `dotnet run --project src/Pen.App.Stage3A -c Release` from the repository root. This Windows executable links the Stage 2B painter sources and compiles the compositing controls into Stage 3A only. It uses the current compact controls and rendering configuration. See the [launcher](../../LAUNCHER.md) and [Stage 2B checks](../Pen.App.Stage2B/CHECKS.md).

## Pen walkthrough

1. Ink a shape on Layer 3. Select Layer 2 and fill part of the shape with an opaque color using the Round brush. Use Group to wrap the flats. Select the flats inside the group.
2. Add a layer. Enable Clip. Open the blend menu, hover Multiply with the pen, then dismiss the menu. Confirm the previous mode returns. Choose Multiply and draw across the edge of the flats. The shadow should stop at that edge and stay the same on lift.
3. Add another clipped layer and choose Screen. Paint highlights. Select the group and lower opacity. Switch between Isolated and Pass to compare the overlapping strokes. Use the group badge to fold and unfold. Drag a row by its grip onto the right side of the group to put it inside. Use Layer → Move out of group to move it back.
4. Add a mask to the group. Check that Mask is selected. Black and the eraser hide, white restores, and grey hides partially. Shift-click the mask to disable or enable it. Delete the mask and verify the original paint returns. Undo. Backspace on the mask resets it to white. Apply Mask is available for paint layers.
5. With the group selected, choose Adjustment → Hue / Saturation / Lightness. Drag a slider and edit its number. Each committed adjustment should undo in one step. Try Invert and Levels too.
6. Compare the default eyedropper with current-layer picking. Test Ctrl+E over a paint layer and undo. A group or a locked or hidden pair should explain the refusal. Export both PNG variants and compare on white and transparent backgrounds. Undo the shading steps while they remain in history.

## Automated coverage

- [Core](../../tests/Pen.Core.Tests/CompositionTests.cs) covers the blend table, isolation, clipping, mask operations, nested moves, adjustments, live and committed tiles, previews, PNG bytes, merge and history.
- [Input](../../tests/Pen.Interaction.Tests/WorkflowTests.cs) uses viewport arithmetic at 100%, 125%, 150%, 200%, 225% and 300%. Physical display and pen checks require separate runs.
- [Window](DepthChecks.cs) exercises the shading workflow and mask target. Append `-- --selftest --speed --depth-only` to the launch command for the focused workload. Use [the complete runner](../../README.md) for inherited tests, replay, faults and repeated timing.
- The compositor uses 8-bit sRGB. The display caches the unchanged lower layers as floating-point tiles with clipping coverage. At 4000 × 3000 a fully populated root cache takes about 229 MiB for the backdrop and up to 46 MiB for committed screen pixels, plus array overhead. Structural edits invalidate it. The stroke tests measure the warm drawing path and do not bound the cost of rebuilding the whole canvas.

## Limits

No layered save, linear-light blending, selections or smudge. Flat exports cannot be reopened as editable groups. Merging bakes the current appearance. A changed backdrop, transparent export or a partially opaque pass-through ancestor can give different results after merging. Keep the layers separate when you need to retain those interactions.
