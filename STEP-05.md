## Step 5 of 13 · Painter shell and view

Started Pen.App.Stage2A from the Stage 1 checkpoint. Added fixed docks, folding sections, menu and tab rows, status controls, persisted System/Light/Dark, Space drag, wheel zoom about the pointer, zoom ladder, 15° rotations, editable angle and two mirror axes. Fit resets angle and mirroring. The same double-precision matrix drives rendering and pen position, tilt and twist conversion. This checkpoint uses diagnostic marks ahead of the layer stack.

**Checked** — 46 xUnit cases including six scale cases. 20/20 real-window checks at 225%. A 300 × 200 patterned patch had zero wrong pixels. The 64 × 64 checker rotated 90° was exact, 400% gave solid blocks and 25% gave grey (127). Constructed packets produced visible marks near the target through each control. Canvas bounds stayed fixed across theme changes and folding. Physical pen pending. No injection in this step.

**Time and feedback** — About 2.5 min building and 1 min verifying. Release interaction suite 118 ms for 14 cases. Stroke budgets follow with the document. The guide's explicit matrix order and rounding exception made the inverse straightforward. The Windows page could clarify that device-pixel coordinates can also be used directly in DrawImage when the entire matrix, including its linear part, is divided by RenderScaling. The .NET 11 CLI tried to re-add an existing submodule project when adding an app. Explicit slnx entries worked.

### Wintab: not in this run

No Wintab sessions or driver checks.
