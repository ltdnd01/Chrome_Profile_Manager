# 2026-12-27 — Horizontal Dock Bottom Running Indicator

## Input Summary
- User requested moving the green/blue running-state pill indicator from the left side of each profile item to the bottom ("dưới chân") when the dock is in horizontal orientation (`DockEdge.Top` or `DockEdge.Bottom`).

## Reasoning & Key Decisions
1. **XAML Template Layout (`DockWindow.xaml`):** Named the indicator border `RunningIndicator`, added a third `Auto` row to the item card `Grid`, and updated the `IsHorizontalDock == True` `DataTrigger` to:
   - Center `ProfileIcon` across all 3 columns (`Grid.Column="0"`, `Grid.ColumnSpan="3"`) regardless of whether labels are shown or hidden.
   - Move `RunningIndicator` to `Grid.Row="2"`, `Grid.Column="0"`, `Grid.ColumnSpan="3"` as a horizontal pill (`Width="16"`, `Height="3"`, `Margin="0,2,0,0"`, `HorizontalAlignment="Center"`, `VerticalAlignment="Bottom"`).
   - Keep vertical/floating modes unchanged (vertical `3x16` pill on the left side).
2. **Dock Bounds Calculation (`DockLayoutCalculator.cs`):** Added `HorizontalIndicatorHeight = 5` (3px pill + 2px top margin) to horizontal expanded dock height so the bottom pill is never clipped (including at `Tiny` 18px icons and with labels enabled), and tightened icon-only horizontal slot width (`HorizontalIconItemInset = 8`) since the 6px left indicator no longer occupies horizontal space.
3. **Verification:** Added xUnit test cases in `DockLayoutAndSettingsTests` validating horizontal dock heights across `Top`/`Bottom`, icon sizes, and label states.

## Output Result
- Horizontal dock items display a centered horizontal indicator pill underneath the icon/label without clipping, while vertical/floating dock modes preserve the left vertical pill.
