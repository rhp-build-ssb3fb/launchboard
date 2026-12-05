## LaunchBoard 1.0.3

A Windows launcher with CLaunch's feature set, plus the three things he asked for.

**What changed in 1.0.3**
- **Folder icons come from Windows**: a folder button now draws the folder icon the shell itself draws, at the size the tile needs, so it carries the same colour and shape as the folder in Explorer instead of the flat orange glyph we painted. It is taken from the shell's largest image list and cached per size, so the grid does not pay for it on every paint. The drawn folder stays as the fallback when the shell gives nothing.
- **Arabic layout and checkbox rows**, from the 1.0.2 fix pass: every screen flows right to left, tiles included, and a checkbox row puts its box against the right edge beside the label, tinted with the theme accent.

**What changed in 1.0.2**
- **Arabic layout**: every screen flows right to left, tiles included, so the first item sits at the right edge and each row fills from there. Checkbox rows put the box against the right edge beside its label, tinted with the theme accent instead of the system blue.
- **Five themes**: Dark (the default on first launch), Light, Midnight, Sand and High contrast, switched from Settings or the tray menu, remembered between runs.
- **Item size per page**: small, medium or large, set from the footer button and stored with the page, on top of the existing zoom.
- **More of CLaunch**: a folder can open as a menu of its contents; special items (pin, options, exit, recent items, the power menu, and the usual special folders); chain launch; recent items; duplicate, sort, insert an empty button or row; launch every item in a page; per-item window state; `<clipboard>` in the arguments; focus the window of a program that is already running instead of opening a second copy; convert paths between relative and absolute for a portable folder; refresh icons; a copyable hotkey list; drop files onto a folder button to copy them in; loop page switching; the pinned state survives a restart; search can look inside tooltips and closes after a launch.

**What changed in 1.0.1**
- Switching the interface language in Settings now mirrors the title bar and the footer straight away. Before this, both kept the layout direction they were built with, so going from Arabic to English left the title on the right and the footer controls on the left until the app restarted.

**His three additions**
- **Scale the items**: Ctrl+wheel over the window, the -/+ buttons in the footer, or the percentage button to reset. Buttons, icons and text grow together from 70% to 200%, and every item keeps its cell, so nothing reshuffles.
- **Search the shortcuts**: one box in the launcher. It survives Arabic letter variants (أ/ا, ة/ه, ى/ي, diacritics), Latin typos, Arabic-Indic digits, and it searches aliases and items inside submenus. Results show the page path and how often you used them.
- **Move several items at once**: Ctrl+click, Shift+click for a range, Ctrl+A, or drag a box on empty space. Drag the selection onto another cell or onto a page tab, or use Move to page. Ctrl+Z undoes any move, delete or rename exactly.

**From CLaunch**
Pages with tabs and wheel switching, submenus, folder/URL/program/file items, per-item shortcut letter, drag-and-drop registration, tooltips, two view modes, pinned window, hide when the cursor leaves, backup and restore, portable relative paths, Arabic and English UI, dark and light themes.

**Install**
Download `LaunchBoard-1.0.3-win-x64.exe` and run it. Nothing else to install: the .NET runtime is inside the file. Settings live in `%APPDATA%\LaunchBoard\launchboard.json`, with dated backups in `backups\`.

**Screens** are attached to this release, rendered by the app itself in the build.

**Not verified by the build**: the Windows-only shell integration (tray icon, global hotkey, screen-corner trigger, desktop double-click, start-with-Windows) compiles but cannot be exercised on a build runner, so it needs a human on Windows.
