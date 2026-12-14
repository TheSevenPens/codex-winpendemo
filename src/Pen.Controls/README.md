# NumericSetting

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
