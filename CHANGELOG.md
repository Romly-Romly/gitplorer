# Changelog

> 🌐 **[日本語 →](CHANGELOG.ja.md)**

## 0.10.0 — 2026/12/20

### Added

- Drives in the folder tree now show their volume labels.
- The file list search can now search subfolders. Press Enter while searching, or choose "Search subfolders too", to include everything below the current folder.

## 0.9.1 — 2026/12/07

### Changed

- In the thumbnail view of the file list, the selection indicator now outlines the selected item as for grid items, instead of using the vertical bar meant for list items.

## 0.9.0 — 2026/09/20

### Added

- Added a keyboard shortcut for "New folder" (Ctrl+Shift+N).
- Cut items are now shown with a dimmed icon until they are pasted.

## 0.8.0 — 2026/08/30

### Added

- Added a command palette. Open it with Ctrl+Shift+P to run favorites and various commands.
- Added "Copy commit ID" to the commit log context menu.

### Changed

- Other minor fixes.

## 0.7.0 — 2026/08/27

### Added

- When adding a tag, the tag author (user.name/user.email) is now shown. A warning is shown when they are not set.
- Added a "Type" column to the details view of the file list.
- Move or copy items by dragging and dropping them onto folders in the file list. Dragging within the same window moves them, dragging from other apps copies them. Hold Ctrl (copy) / Shift (move) to override.
- Copy tag and branch names shown in the commit log from their context menus.
- Added "Open", "Open in Explorer", "Copy path", and "Copy file name" to the changed files list context menu.

### Changed

- Dragging and dropping from the file list to Explorer now behaves the same as Explorer itself (move within the same drive, copy across drives) instead of always copying.

## 0.6.0 — 2026/08/21

### Added

- Added a "Split" tab that shows the commit log and the file list stacked one above the other. It cannot be selected for folders that are not git repositories.
- Added "About this app" to the title bar hamburger menu. It is a shortcut to About this app on the settings screen.
- Added a link to GitHub to "About this app".

### Changed

- Removed the ability to collapse and expand the sidebar on the settings screen.

## 0.5.0 — 2026/08/17

### Added

- Create a branch from the commit context menu (limited to creation without checkout).
- Switch branches from the branch context menu (limited to cases where no uncommitted changes would be overwritten).
- Added "Open in new window" to folder context menus.
- Added a "Folders first" toggle button.
- Exit the app, closing all windows, from the title bar hamburger menu. The windows are restored on the next launch.
- Added "Copy folder name" ("Copy file name" in the file list) to the context menus that have "Copy path". With multiple items selected in the file list, the names are copied separated by newlines.

### Changed

- The window title now shows the current folder name, so multiple windows can be told apart in the taskbar and the Alt+Tab list.
- "Open" in the file list context menu is now bold to show that it is the default action, the same as double-clicking.

### Fixed

- Fixed file operation shortcuts such as Ctrl+C/X/V/D triggering while a file name is being edited.
- Fixed rename failures looking as if nothing had happened, with no error shown. The reason for the failure is now shown in a dialog.
- Fixed renames that change only letter case being wrongly rejected as a duplicate name.
- Fixed favorites and history entries pointing to a renamed folder, or to anything under it, keeping the old path.
- Fixed nothing happening when the destination of a jump from favorites, history, the address bar, etc. is missing. A dialog now reports it, and favorites and history ask whether to remove the entry that lost its destination.
- Fixed the name edit box sometimes not receiving focus right after creating a folder with "New folder".
- Fixed icons for places such as Desktop, Documents, and the Recycle Bin staying missing until the app is restarted, once fetching them has failed.

## 0.1.0 — 2026/08/04

- Initial release.
