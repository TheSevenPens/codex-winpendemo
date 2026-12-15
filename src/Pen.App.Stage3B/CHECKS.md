# Stage 3B · Brushes that move paint

Launch with `dotnet run --project src/Pen.App.Stage3B -c Release`. This executable builds on the [Stage 3A checkpoint](https://github.com/TheSevenPens/codex-winpendemo/commit/35d95952b15de12a468e41c41a6528a0810025e5). The [Stage 3A walkthrough](../Pen.App.Stage3A/CHECKS.md) still applies. Use a disposable painting. Export saves flattened PNGs and closing loses the document.

## Pen walkthrough

1. In Round settings, set the tip to Chisel and angle to Tilt. Adjust Texture, Scale and Spacing. Draw two adjacent colors at different pressures. Rotate the view 90° and mirror it. The chisel should follow the pen on screen.
2. Choose Smudge, the fifth brush. Light pressure should move less paint than a firm stroke. Drag across the boundary. Raise Length for a longer trail. Try zero Strength, undo, redo and cancellation. Smudging a blank layer with current-layer sampling should leave it blank. Turn on **Sample all visible layers** to pick up the composite. Check that undo leaves the lower layers intact.
3. Try Blender with a contrasting foreground color. Raise Tint and watch the stroke pick up the new color. Test clipped paint, an isolated group and a mask. The mask uses greyscale. Check that lifting the pen preserves the live result with end taper off.
4. In Settings, choose **+ Dynamic**. Select an input and output, drag the two curve handles, and adjust Bend. Pressure drives dry brush size and moving brush strength by default. An explicit pairing for that destination replaces the default response. Other destinations remain independent. Multiple pairings for the same destination multiply their responses. Set Scatter above zero before testing a scatter pairing. Test Twist with a barrel-rotation pen. The preview uses recorded pressure with an added tilt, speed and twist sweep.
5. Under shared settings try a 20 px string with and without catch-up. Draw a long curve, change zoom and repeat. The lag is measured in screen pixels. Zero disables the string. Catch-up defaults to on.
6. Enable LeftRight, TopBottom, Both or Radial. Drag the center handle to move the axes. Turn and flip the view. Repeat with a tilted pencil, a bristle and Smudge. Check independent color pickup on each side. Change radial copies between 2 and 12.

## Automated evidence

- [Brush engine tests](../../tests/Pen.Interaction.Tests/BrushDepthTests.cs) include premultiplied mixing, undo, cancellation, a clipped mask, deterministic scatter, mirrored bristles, quarter turns, rotated input, screen speed and stabilizer behavior. The six scales are simulated. The window and performance checks use the active desktop scale.
- Append `-- --selftest --speed --brush-only` for the moving brushes, textured tip and 12-copy timing checks. Omit `--brush-only` for the complete Stage 3B measurements. The [full runner](../../tools/run-checks.ps1) also checks the earlier stages.
- The preview and live stroke use the same brush engine. Smudge saves each tile before its first mutation. Distance checkpoints retain pickup state and tile changes for replaying the tapered end. A full redraw on lift would make long strokes more expensive.
- Settings are per brush and last for the session. There is no layered save, user tip import, watercolor simulation, selection or fill.
