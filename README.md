# Gitplorer

> 🌐 **[日本語 README →](README.ja.md)**

A desktop app that's something like a file manager + git client.
Browsing a folder in Explorer, then opening that same folder in a git client… I got tired of that back-and-forth, so I built this to instantly see the commit status of whatever folder I'm looking at.
That said, it's basically for browsing only — the actual work is meant to be done in your existing tools, so its features are quite weak. It's a Red Mage, if you will.

## Screenshots

TODO: add screenshots



## Features

- Explorer-style browsing — a collapsible sidebar with directory tree, favorites, history, and places. Breadcrumb address bar.
- Commit log — folders that are git repositories show their commit log right away.
- Diffs can be viewed in VSCode or WinMerge.
- A basic commit graph showing branches and stashes.
- For the very basics of committing, Gitplorer alone will do.
- The file manager side supports list and thumbnail views, with the basic file operations (cut, copy, paste, duplicate, rename, delete).
- The Recycle Bin can be browsed too.
- Open Explorer, a terminal, VSCode, GitKraken, or SourceTree from any folder.
- Light/Dark theme, English and Japanese UI



## Download

Grab it from the [latest release](https://github.com/Romly-Romly/gitplorer/releases/latest).

- **Installer** — `Gitplorer-x64-v*-setup.exe` (64-bit / x64)
- **Portable** — `Gitplorer-x64-v*.zip` (64-bit / x64)

No need to install the .NET runtime or anything else in advance (it is bundled with the app). The portable version just needs extracting; run `Gitplorer.App.exe`.

Because the app is not code-signed, Windows SmartScreen will warn you on first launch. Click "More info" and choose "Run anyway" to start it. Use at your own risk.



## How to Use

It's basically a file manager, so nothing should be too hard to figure out. In a git repository folder, choose "Commit Log" to display the commit log.



## Settings

### Where settings are stored

Settings (window placement, favorites, history, appearance, and so on) are saved as JSON files in **`%LOCALAPPDATA%\Gitplorer`**. The installer and portable versions share this location. To wipe your settings, simply delete that folder.



## System Requirements

| OS | Version |
|---|---|
| Windows | 10 version 1809 (build 17763) or later / 11, 64-bit (x64) |



## Changelog

See the **[CHANGELOG](CHANGELOG.md)**.



## License

[GNU General Public License version 3](LICENSE) (GPL-3.0)

Copyright (C) 2026 Romly

This program is free software. Under the GPL-3 you may redistribute and modify it. If you distribute a modified version, you must release its source code under the same GPL-3.0.

For the licenses of third-party software bundled with the app, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
