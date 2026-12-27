# 2026-12-26 — Restructure Project Directory

## Input Summary
- User requested restructuring the repository to match a standardized project directory template:
  - `.common/` (committed to Git for shared knowledge: `user_request.md` and `history/yyyy-MM-dd-<summary>.md`)
  - `External/` (gitignored internal folder: `.important/`, `Documents/Requirements/`, `Test/Test Cases/`, `Test/Playwright Test/`, `Review/`)
  - `Source_Code/` (cleanly organized maintainable source tree)
  - Root files: `AGENTS.md`, `CLAUDE.md`, `.gitignore`, `README.md`, `start.bat`, and optionally `start_server.bat` if the app has a server.

## Reasoning & Key Decisions
1. **Desktop App Adaptation (`Source_Code/`):** Because Chrome Profile Dock is a single-solution .NET 8 WPF desktop application (no separate BE/FE web services or HTTP port), `ChromeProfileDock.sln`, `src/`, `tests/`, `docs/`, and release archives (`releases/`) were moved cleanly under `Source_Code/` using `git mv` to preserve history, rather than creating empty `BE/` and `FE/` placeholders.
2. **Launcher Script (`start.bat` vs `start_server.bat`):** Replaced `run-dock.bat` with `start.bat`. On first launch (or `--setup`), `start.bat` runs `dotnet restore` and `dotnet publish` to `Source_Code/publish/`, then starts `ChromeProfileDock.exe` detached (`start ""`) and exits immediately so no CMD window remains open. Port information is documented as N/A (single-instance Mutex desktop app). `start_server.bat` was omitted because there is no backend server.
3. **Settings Path Backward Compatibility:** Moving `ChromeProfileDock.sln` into `Source_Code/` increased the relative depth from `bin/` to the repository root. Extracted and updated `JsonDockSettingsStore.ResolveUnifiedSettingsFilePath` to search up to 8 levels and anchor `data/settings.json` at the workspace root whether launched from `Source_Code/src/.../bin/`, `Source_Code/publish/`, or `publish/`, while still falling back to `AppContext.BaseDirectory/data/settings.json` for standalone portable ZIP deployments.
4. **Test Scratch Paths:** Updated relative scratch directory paths in `DockLayoutAndSettingsTests` and `ChromeLocalStateParserTests` to account for the extra `Source_Code/` nesting level and added unit tests covering all unified settings path layouts.

## Output Result
- Repository root matches the standardized layout cleanly, `External/` and `.important/` are ignored by Git, `.common/` tracks shared knowledge, and `dotnet build` + `dotnet test` pass with zero warnings.
