## LaunchBoard 1.0.1

A Windows launcher with CLaunch's feature set, plus the three things he asked for.

**What changed in 1.0.1**
- Switching the interface language in Settings now mirrors the title bar and the footer straight away. Before this, both kept the layout direction they were built with, so going from Arabic to English left the title on the right and the footer controls on the left until the app restarted.

**His three additions**
- **Scale the items**: Ctrl+wheel over the window, the -/+ buttons in the footer, or the percentage button to reset. Buttons, icons and text grow together from 70% to 200%, and every item keeps its cell, so nothing reshuffles.
- **Search the shortcuts**: one box in the launcher. It survives Arabic letter variants (أ/ا, ة/ه, ى/ي, diacritics), Latin typos, Arabic-Indic digits, and it searches aliases and items inside submenus. Results show the page path and how often you used them.
- **Move several items at once**: Ctrl+click, Shift+click for a range, Ctrl+A, or drag a box on empty space. Drag the selection onto another cell or onto a page tab, or use Move to page. Ctrl+Z undoes any move, delete or rename exactly.

**From CLaunch**
Pages with tabs and wheel switching, submenus, folder/URL/program/file items, per-item shortcut letter, drag-and-drop registration, tooltips, two view modes, pinned window, hide when the cursor leaves, backup and restore, portable relative paths, Arabic and English UI, dark and light themes.

**Install**
Download `LaunchBoard-1.0.1-win-x64.exe` and run it. Nothing else to install: the .NET runtime is inside the file. Settings live in `%APPDATA%\LaunchBoard\launchboard.json`, with dated backups in `backups\`.

**Screens** are attached to this release, rendered by the app itself in the build.

**Not verified by the build**: the Windows-only shell integration (tray icon, global hotkey, screen-corner trigger, desktop double-click, start-with-Windows) compiles but cannot be exercised on a build runner, so it needs a human on Windows.
