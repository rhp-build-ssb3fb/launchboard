## LaunchBoard 1.0.4

A Windows launcher with CLaunch's feature set, plus the three things he asked for.

**What changed in 1.0.4**
- **Add by dropping**: files and folders dragged in from Explorer or the desktop become items on the page, landing in the cell under the pointer, keeping the order they were dropped in, with the real icon and the real name and target. The page marks the cell they will land in and shows the same ghost and count the grid uses when dragging out, and the empty part of a nearly empty page takes a drop too. A name already on the page is never overwritten: both stay and the newcomer becomes "name (2)".
- **Drop onto a folder tile**: what you drop goes inside that folder, which is the same list the folder menu shows. A plain drop moves, Ctrl copies, and a name already in the folder gets a free one instead of replacing it.
- **Pin on top**: the pin button in the title bar keeps the window above other windows and lights while it is on. A pinned window never hides itself when the pointer leaves, and neither does one while the pointer is inside it or the search box has the caret.
- **Resize from every edge**: the window is resized by dragging any of its four edges or four corners, with the grip lit while you drag.
- **Continuous zoom**: Ctrl+wheel over the window grows and shrinks the items smoothly, a step at a time, and the footer keeps the -/+/percentage buttons and the small, medium and large presets.
- **No limit on items per page**: a page takes as many items as you put on it. The grid scrolls inside the window instead of the items being pushed out, and the footer stays where it is.
- **Folders**: a new folder is made in the page it was made from and items move inside it. A folder opens in its own window with the same layout, tabs off, and its own name, accent colour, background picture, font and text colour, and it can be pinned in place like the main window.
- **Export and import**: settings and shortcuts each export to one file and import back from it, four buttons in Settings.
- **The + never leaves**: the add-page button sits beside the tab strip and stays visible however many pages there are.
- **Tabs wrap**: tabs wrap onto a second row by default, right to left in Arabic, and can be set to a single scrolling row. The + is there in both modes.
- **Keyboard**: arrows move the selection, Enter launches it, F2 renames, Delete removes, a letter launches the item that carries that letter, Alt+letter does the same, and Esc closes the window. F3 or Ctrl+F puts the caret in the search box; Enter there launches the first result and Esc clears the box and hands the keys back to the grid.
- **Search everywhere**: the box searches every page and every folder, not only the page in front, and each result says which page it is on.
- **Undo**: Ctrl+Z undoes a delete, a move or a rename exactly, and Ctrl+Y or Ctrl+Shift+Z redoes it.
- **Reorder**: items are dragged to a new cell inside a page or a folder, or onto another page's tab, with several selected items moving together.
- **Arabic counts in their bands**: every count in the interface comes from one function that knows the five bands - one item, two items, 3 to 10, 11 to 99 with the accusative, and 100 and up - so the footer, the selection count and the drop captions read correctly at any number, not only up to ten.
- **Window place remembered per monitor**: the window reopens where it was left on the monitor it was left on, and is pulled back inside the visible work area if that screen is gone or smaller now.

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
Download `LaunchBoard-1.0.4-win-x64.exe` and run it. Nothing else to install: the .NET runtime is inside the file. Settings live in `%APPDATA%\LaunchBoard\launchboard.json`, with dated backups in `backups\`.

**Screens** are attached to this release, rendered by the app itself in the build.

**Not verified by the build**: the Windows-only shell integration (tray icon, global hotkey, screen-corner trigger, desktop double-click, start-with-Windows) compiles but cannot be exercised on a build runner, so it needs a human on Windows.
