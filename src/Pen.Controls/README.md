# Shared controls and layout

Build each reusable control in Pen.Controls. Define its input, output, cancellation and keyboard behavior before wiring it to a painter. Keep document changes, history and application shortcuts in the host or an adapter. Update existing controls in place so focus and pointer capture survive model refreshes.

## Required controls by stage

Use the same shared implementations in the gallery and the application. Before integrating each stage, exercise its controls at the narrowest supported width, with the longest supported content, in both themes. Verify geometry again in the assembled window.

| Stage | Controls to introduce | Reuse and integration checks |
| --- | --- | --- |
| 1 | CollapsibleSection, CompactSelector, StatusBar, ReadoutGrid, PressureChart | Fold sections without shifting the canvas. Retain every pressure sample up to the history limit while throttling text. |
| 2A | NumericSetting, ToolButton, ToolGroup, ColorValueEditor, LayerRow, LayerList, ViewControls | Reuse sections and status bar. Keep the selected tool, active layer and view state synchronized. Check preview, commit and cancel separately. |
| 2B | ColorWheel, ColorSwatchGrid, PressureCurveEditor, PromotionToggle, BrushPreview, SettingsPanel | Reuse the 2A controls. Exercise dock and settings edits in both directions, change brushes, then dismiss with a drag. Check that preferences and preview strokes stay out of undo history. |

## Gallery and test workflow

```powershell
dotnet run --project src/Pen.ControlGallery -c Release
dotnet run --project src/Pen.ControlGallery -c Release -- --selftest
dotnet test tests/Pen.App.Tests -c Release --filter "FullyQualifiedName~GalleryTests|FullyQualifiedName~SettingsPanelTests|FullyQualifiedName~BrushPreviewTests|FullyQualifiedName~PromotionToggleTests|FullyQualifiedName~PressureChartTests|FullyQualifiedName~ReadoutGridTests|FullyQualifiedName~PressureCurveEditorTests|FullyQualifiedName~ColorSwatchGridTests|FullyQualifiedName~ColorWheelTests|FullyQualifiedName~ViewControlsTests|FullyQualifiedName~StatusBarTests|FullyQualifiedName~CompactSelectorTests|FullyQualifiedName~LayerListTests|FullyQualifiedName~ColorValueEditorTests|FullyQualifiedName~ToolGroupTests|FullyQualifiedName~CollapsibleSectionTests|FullyQualifiedName~NumericSettingTests"
```

1. Add standalone headless tests in a small host. Cover endpoints, invalid input, focus changes, cancellation, disabled state, accessible names and silent external updates as applicable.
2. Add a gallery example using the production control. Show ordinary, boundary and disabled states. Try widths of 210, 260, 320 and 380 DIPs in both themes. Check for clipped text and overlapping hit areas, including the widest signed and fractional values.
3. Test with a pen. Drag slowly, release outside the track and edit by keyboard. Confirm the final value and event sequence. Check Windows display scales of 100%, 125%, 150%, 200% and 225% when available. Record which were actually tested.
4. Integrate with the applicable stages. Run the solution tests and the affected window self-tests. Check synchronization, shortcuts and document history in the assembled UI.

The gallery self-test selects every page at 210, 260, 320 and 380 DIPs in light and dark themes. It checks page width, theme propagation and horizontal bounds of visible inputs, actions and key preview controls at the current desktop scale. Allow one physical pixel for rounding. Slider and scrollbar track segments can legitimately shrink to zero at an endpoint. Test the enclosing control instead.

Run the same checks headlessly and in the Windows gallery. Font metrics can expose different failures. Reserve space for disclosure buttons when a header includes a readout, and let groups of actions wrap. The negative test deliberately widens Reset to ensure the check detects overflow. Keep manual checks for text legibility, clipping inside controls, overlap and physical pen behavior.

The gallery lists the latest 100 edit events, newest first. Reset assigns default values silently. Clear removes the log. The disabled example stays disabled when the other controls are re-enabled.

## Compact layout

Use [Compact.cs](Compact.cs) for common measurements and theme brushes. Select the palette on startup and when ActualThemeVariant changes. Keep the app in Fluent compact density.

| Element | Default in DIPs |
| --- | ---: |
| Body text | 12 |
| Diagnostic row minimum | 22 |
| Section title, semibold | 11.5 |
| Section header | 28 |
| Labeled selector | 27 |
| Status bar | 34 |
| Numeric row | 29 |
| Numeric text field height | 24 |
| Minimum numeric field width | 48 |
| Gap between rows | 5 |
| Painter sidebar inset | 10 |

Reserve enough width for the formatted range endpoints and padding. Give remaining width to the track. Keep pointer targets within their own row. Let toolbar actions wrap when text grows. Preserve the larger diagnostic panel inset in Stage 1.

## SettingsPanel

Keep the close button, title and preview above a separately scrollable body in [SettingsPanel](SettingsPanel.cs). Use a 264 DIP dock in Stage 2B and check long titles at 210 DIPs. Opening a different brush resets scrolling and reuses the preview. Escape should cancel an active field or curve edit first. Restore canvas focus on dismissal.

Route pen phases to Consume before painting. When a routed outside press dismisses the panel ahead of queued canvas packets, call Dismiss with consumeContact enabled. Suppress the whole contact through Up or Cancel, including drags back across the panel edge. Clear pending suppression on focus loss. Leave the next stroke available. Keep dock peer edits accessible while settings are open.

The gallery opens on Settings panel. Scroll the fields, dismiss with the blue area and verify blocked down and up in the log. Repeat to see an accepted contact, then reopen. Test both event orders in the real host with unchanged drawing history.

## BrushPreview

Use [BrushPreview](BrushPreview.cs) for the fixed preview above scrollable brush settings. Feed a repeatable stroke through the production painter in a fresh 220 × 80 scratch document. Keep the live drawing and its history untouched. Reuse the bitmap, respect the framebuffer row stride, scale down proportionally at narrow widths and dispose it when its owner closes.

Choose Brush preview in the gallery. Compare opacity zero, a solid stroke and the eraser on a contrasting background. Test exact channel order and background reset on the generated pixel buffer before upload. Verify display bounds separately. Stage 2B supplies a recorded pressure ramp. The gallery supplies a deterministic synthetic ramp.

## PromotionToggle

Place [PromotionToggle](PromotionToggle.cs) beside each eligible setting. Reserve a 29 DIP square and a 5 DIP gap. Use a named toggle so keyboard and assistive technology users can discover the setting and checked state. Only user activation requests a change. Refresh IsChecked silently when the host changes brushes or loads saved preferences.

Choose Promotions in the gallery. Toggle Bend, edit its dock value and switch between Round and Pencil. Verify that visibility and values are independent per brush. Keep preferences in the host, outside drawing history. Check that hiding a field keeps the settings editor and pressure curve attached.

## PressureChart

Pass the existing chronological telemetry history to [PressureChart](PressureChart.cs). Keep all 180 samples even when text updates are throttled or the section is folded. Invalidate the plot after a batch. Keep the newest sample on the right, full pressure at the top, 2 DIP insets and a fixed 84 DIP height. A single point must be visible. Skip nonfinite samples and break the trace at gaps.

Choose Pressure chart in the gallery. Ramp fills the history from zero to one. Reset clears it. Drag with a pen to replace older samples and verify that mouse input leaves the trace alone.

## ReadoutGrid

Choose Readouts in the gallery. Press and drag in the pad, then lift to keep the last sample. Mouse input should clear pen-only values. Try Long values at 210 DIPs, switch themes and reset. The pad measures local DIPs. Stage 1 reports desktop and canvas pixels.

Use one [ReadoutGrid](ReadoutGrid.cs) per diagnostic section. Supply distinct, nonblank labels in display order. Keep the grid alive and update the existing blocks through `grid.Fields["Pressure"].Text`, even when collapsed. The host owns units, precision, unavailable states and theme emphasis. Use an em dash before the first sample and distinguish an unavailable measurement from a measured zero.

Share an automatic label column capped at 104 DIPs, a 5 DIP gap and a right-aligned monospaced value column. Let either side wrap and grow the row above its 22 DIP minimum. Associate each value with its label for accessibility. Test changing values at all four gallery widths, including long button lists, and verify matching column edges in the real window.

## PressureCurveEditor

Choose Pressure curve in the Page dropdown. Change either endpoint or the Bend field and press on the test pad. The orange marker and readout show input pressure and the resulting brush response. A pen supplies pressure directly. A mouse simulates pressure through its horizontal position. The pad retains the last sample for comparison after edits.

- Pass the active brush Settings to the editor. Use Settings.Node to enforce the one percentage point gap and Settings.Curve for rendering and sampling. The graph stays square. A fine grid marks quarters and the dashed diagonal shows a linear response.
- Press in the lower half to move the low threshold or the upper half to move the high threshold. Capture the initiating pointer and keep the same endpoint throughout the drag. Escape or capture loss restores its starting value.
- With the editor focused, Down selects low and Up selects high. Left and Right step by one percentage point. Hold Shift for ten.
- Changed updates previews and peer fields during edits and rollback. Committed reports a completed change once. Canceled reports a canceled drag. SamplePressure changes only the marker. Invalidate the editor after changing Bend externally.
- Reset returns Low, High and Bend to 0%, 100% and 0. Keep controls, scroll position, unrelated brush settings and document history intact. Check the promoted Bend field in Stage 2B as well as the settings panel.

## ColorSwatchGrid

Choose Color swatches in the Page dropdown. The Stage 2B row and the two-row example share eight sample favorites. Reset restores those examples. Gallery edits never write the painter’s saved favorites.

- Construct ColorSwatchGrid with the host Palette. The default uses eight columns. Pass columns: 4 for two rows. Refresh after an external palette change or restore. A dot marks each swatch matching the foreground.
- Tap an empty slot to save the foreground. Tap a filled slot to pick it. Hold with a pen or right-click to save the current color over a slot or clear it. Arrow keys move focus and Enter activates the focused slot.
- Drag between slots to exchange their contents, including empty slots. Use the arranged bounds in both dimensions. A gap, an outside drop, lost capture or Escape must leave the palette unchanged.
- Handle Picked to update the brush, wheel, hex and RGB fields. Handle FavoritesChanged to persist an edit once. Preserve slot order when loading. Refresh is silent. Neither operation adds document undo history.
- Test cross-row drags and the last slot at the narrowest width. Verify a long press opens the menu without also activating the slot. Confirm physical pen behavior separately from headless pointer tests.

## ColorWheel

Choose Color wheel in the Page dropdown. It shares a Palette with the hex editor and the hue, saturation and value rows. Try Gray, rotate the hue ring, then raise saturation. The selected hue should survive the gray interval. The gallery scales the wheel up to 320 DIPs. Stage 2B keeps its 182 DIP wheel.

- Pass the host palette to ColorWheel. Use Changed to synchronize the brush and companion fields during a drag, including a rollback. Committed reports a completed change once. Canceled reports Escape or lost capture. Compare HSV state because a hue change can leave the RGB value unchanged.
- For external edits, update the palette and call InvalidateVisual on the wheel. Preserve hue when setting a neutral RGB color. Keep palette changes out of document history.
- Start on the ring for hue or inside the fixed triangle for saturation and value. The gap and corners ignore input. The starting region owns the drag until release. Escape restores the original HSV values.
- With the wheel focused, Left and Right step hue by one degree. Up and Down step value by one percentage point. Hold Shift with Up or Down to step saturation.
- Check the ring, triangle, capture loss and linked fields at multiple widths. Verify actual rendering after changing hue. The top of the ring stays yellow and the bottom stays blue while the triangle changes.

## ViewControls

Choose View controls in the Page dropdown. Zoom, rotate and mirror the sailboat. Fit restores the centered, upright image. The gallery uses the same View.Navigate method as the painters with smaller document dimensions. Changing the sample width refits the image.

- Put ViewControls in the StatusBar action slot. Keep its related commands together on one line in the painter. The standalone gallery lets the groups wrap at narrow widths.
- Route CommandRequested through the same commands as the View menu. The host owns the transform and the viewport center. Call Refresh after every view change, including shortcuts and wheel zoom. Refresh updates the readouts and mirror states silently.
- Use showPresets and doubleTapReset for Stage 2B. ZoomRequested gives a whole percentage. AngleCommitted gives degrees. Apply the new value in the host and return the normalized angle via Refresh.
- Enter or leaving the field commits a changed, finite angle once. Escape and invalid input restore the latest model angle. A view refresh during typing preserves the draft.
- Check all nine actions, the preset menu, both mirror indicators and the actual canvas mapping. Verify the 26 DIP control height inside the 34 DIP footer at the target display scale.

## StatusBar

Choose Status bar in the Page dropdown. Try a 210 DIP width, change the simulated input device, tap the zoom controls and tap a shortened message to read it in full. The example actions update only the gallery.

Use `new StatusBar(inline: true)` for the right-aligned readout in a header. For a footer, pass the existing action panel to `new StatusBar(actions)`. Put it in an auto-sized grid row so hiding the bar returns the space to the canvas. The host supplies the status text and handles the actions.

- Update Text in place. The readout stays on one line and gives space to the action panel first. Keep the action panel small enough for the minimum supported window width.
- Tapping a truncated readout opens the full message. Keep the expanded message current while it is open. Short messages and action taps should not open the flyout.
- Check a very long layer name, a blank message, both themes, and the actual view controls. Message length must not move the canvas or shift the action buttons. Confirm that canvas-only mode hides the footer and restores it on exit.

## CompactSelector

Use a labeled selector for one choice from a nonempty set of distinct values. Use the value itself to identify the choice. For example, Stage 1 passes BrushKind values and formats TiltDirection as “Tilt direction”. Its behavior stays independent of item order.

```csharp
var size = new CompactSelector<int>("Size", [10, 20, 30], 10,
    n => $"{n} px", labelWidth: 72);
size.Changed += n => brush.Size = n;
size.Value = 20; // silent model refresh
```

Use fieldWidth for a fixed toolbar field or labelWidth to align a stack of rows. The dropdown fills the available width by default. Long selections trim with an ellipsis and the tooltip gives the full label. Check dimensions within one physical pixel at fractional display scales.

Choose Selectors in the Page dropdown. Change Brush or Linked and check that both match with a single event. Reset restores defaults silently. Try the long preset at 210 DIPs, switch themes and press Escape with the dropdown open. The Page and Width controls stay available when examples are disabled.

## LayerRow and LayerList

Choose Layers in the Page dropdown. Stage 2A and Stage 2B examples share one small document. The colored thumbnail placeholders illustrate the space reserved for the painter’s bitmap previews. Choose Brush controls in the same dropdown to reach the earlier examples.

- Use a basic LayerList for selection, visibility, name and opacity. Use the advanced layout for drag handles, locks, alpha locks and double-tap rename. Pass a thumbnail factory for advanced previews. The host owns bitmap updates and disposal.
- Handle Requested in the host. Select only on a selection request. Visibility and lock actions target the specified layer even when another layer is selected. Attach context menus once in RowCreated.
- Handle MoveRequested with Document.Move. The list converts the visual drop destination to a bottom-first document index. Dropping outside the rows or on the source row does nothing.
- Call Refresh(document) after edits, selection changes, undo and redo. Rows are keyed by layer identity, never by name or position. A refresh is silent. Keep the opacity control attached and synchronize its value when the active layer changes.
- Test with a pen by toggling an unselected layer, dragging the top grip to the bottom row, then undoing. Check both views, the current name and the opacity. Try a long name at 210 DIPs. The full name should remain available via the tooltip while the percentage stays visible.

## ColorValueEditor

Use this foreground swatch and hex field for opaque RGB colors. Pass a companion control between them when the host supports a background swatch and a swap command. The host owns palette state, the wheel, RGB fields, favorites and shortcuts.

```csharp
var color = new ColorValueEditor(painter.Color);
color.Committed += rgb => painter.Color = rgb;
color.Value = painter.Color; // silent external update
```

- Accept #RGB and #RRGGBB, case insensitive. Use Pen.Core.ColorHex to convert the displayed red-first text to the painter’s packed RGB value (red in the low byte). For example, #F80 displays as #FF8800 and stores as 0x0088FF.
- While typing, only the swatch previews valid text. Enter or focus loss commits a changed color once. Escape or invalid input restores the previous value. External updates replace the draft silently.
- In the gallery, try #F80, then Escape. Repeat and press Enter. Verify that the RGB readout changes only on commit. Tap Swap to check external synchronization. Try invalid text and check for a single cancellation. In Stage 2B, verify that editing any RGB channel refreshes the hex field without adding document history.

## ToolButton and ToolGroup

Use a ToolButton for a compact command with a text label, glyph or PathIcon. Supply a stable id and a descriptive accessible name including the shortcut. ToolGroup takes one or more buttons with unique ids. Keep separate groups for independent choices such as brush type and paint mode.

```csharp
var modes = new ToolGroup(
    new ToolButton("paint", "Paint", "Paint", 108),
    new ToolButton("erase", "Erase with brush", "Erase", 108));
modes.Invoked += id => brush.Erase = id == "erase";
modes.SelectedId = brush.Erase ? "erase" : "paint";
```

- Subscribe to Invoked once. Each activation runs once, even when reselecting an active tool to leave another mode. Assigning SelectedId silently reflects the model, including shortcuts and temporary tools.
- Keep groups attached when a choice changes. Rebuild only the fields specific to the new brush. Hide the mode group for the dedicated eraser.
- Left and Right move focus and activate the next available button with wraparound. Enter activates a focused button. Space also activates it in the gallery. The painters reserve Space for panning.
- In the gallery, switch tips with 1, 2 and 3. Check the event log for one shortcut entry. Verify that switching tips leaves the paint mode unchanged and that the disabled diamond cannot be selected by pointer or arrow keys.

## CollapsibleSection

Use one section per sidebar group. Pass the body once and put any always-available button or readout in the accessory slot. The default spacing matches the painters. Use `dense: true` for diagnostic groups like Stage 1.

```csharp
var section = new CollapsibleSection("Brush", options, resetButton);
section.ExpansionChanged += open => SaveBrushPanelState(open);
```

The body’s visibility determines expansion. Set `IsExpanded` or call `Toggle()` to change it. The section keeps its children attached, reclaims their space when folded and updates the disclosure arrow when the host changes visibility. Only the title button toggles the section. Enter and Space activate it when focused.

In the gallery, change Size, collapse Brush and reopen it to check the value. Fold Brush again, tap Reset and verify that Brush stays folded. Reopen it and check that Size is 16. Expand Editing to check the dense layout and the independent readout. Watch for one event per expansion change.

## NumericSetting

Both painters use this Avalonia row for brush settings and layer opacity. The host chooses the label column width. The numeric editor reserves room for either endpoint, while the track fills the remaining space.

```csharp
var size = new NumericSetting("Size", 1, 300, brush.Size, unit: "px");
size.Preview += n => brush.Size = n;
size.Canceled += n => brush.Size = n;
size.Value = brush.Size; // silent model refresh
```

- Supply a step and decimal precision together for fractional settings. Units are included in the accessible name and tooltip. Use the label for visible units.
- `Preview` reports a changed, clamped value. `Committed` reports the final value once when the edit ends with a change. `Canceled` supplies the baseline for restoring a preview. An external assignment to `Value` silently replaces the baseline.
- Type a number and press Enter or move focus to commit. Escape or invalid input restores the previous value. Arrow keys step the value. Left and right move the caret while typing.
- `Constrain` can enforce a relationship to a second setting. Stage 2A uses this for the gap between pressure endpoints.
- For undoable changes, use preview events for display only. The LayerOpacity adapter updates the document and undo history on commit. Stage 2B mirrors promoted brush settings through silent writes to the other row.

Run the standalone headless checks from the repository root. They open small test hosts without either painter window.

```powershell
dotnet test tests/Pen.App.Tests -c Release --filter FullyQualifiedName~NumericSettingTests
```
