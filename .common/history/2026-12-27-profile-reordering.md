# 2026-12-27 — Custom Profile Ordering

## Input Summary
- User requested the ability to reorder Chrome profiles on the dock.

## Reasoning & Key Decisions
1. **Persistent Ordering (`DockSettings.ProfileOrder`):** Added `ProfileOrder` (`List<string>`) to `DockSettings` with case-insensitive deduplication and whitespace cleanup during `Normalize()`, keeping empty `ProfileOrder` backward-compatible with Chrome's default discovery order.
2. **Core Ordering Logic (`ChromeProfileOrderer`):** Implemented pure helpers for ordering profiles (listed IDs first, unlisted/newly discovered profiles appended in original relative order, synthetic fallback always last) and for moving a profile past hidden entries relative to its adjacent visible neighbor on the dock.
3. **Live Updates (`DockController`):** Included `ProfileOrder` comparison in `ApplySettings` so order changes refresh the dock immediately in place via `ObservableCollection.Move`, and exposed `CanMoveProfileOnDock` / `MoveProfileOnDock`.
4. **Dual UX (`SettingsWindow` + `DockWindow` Context Menu):**
   - Added drag-and-drop rows, ▲ / ▼ buttons, "Sắp xếp A–Z", and "Mặc định" reset in Settings Section 4 while tracking `_hasCustomProfileOrder` so changing unrelated settings does not lock in an unintended custom order.
   - Added orientation-aware quick move items ("Di chuyển sang trái/phải" or "Di chuyển lên trên/xuống dưới") in the dock profile right-click menu without interfering with whole-dock window dragging.

## Output Result
- Users can reorder profiles freely via Settings (drag-and-drop, up/down buttons, A–Z, reset) or directly from the Dock context menu, with immediate live updates and persistent saving in `data/settings.json`.
