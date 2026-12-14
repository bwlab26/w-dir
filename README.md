# W-Dir

**English** | [한국어](README.ko.md)

A Windows file manager that keeps several folders open side by side on one screen, so you can move and find files quickly.

It is built for everyday office work: catch the files, screenshots and text you produce while working, then drag them where they belong.

![W-Dir main screen](docs/main.png)

> The interface is in Korean. Most actions follow standard Windows conventions (drag and drop, Ctrl+C/X/V, F2, Delete, right-click menu), so the tool is usable without reading the labels.

## Download

**[Download the latest W-Dir.exe](https://github.com/bwlab26/w-dir/releases/latest/download/W-Dir.exe)** · [All releases](https://github.com/bwlab26/w-dir/releases)

- No installation. Put `W-Dir.exe` in any folder and double-click it.
- Runs on Windows 10 and 11. It needs .NET Framework 4.8, which is built into Windows.
- The exe is not code-signed, so Windows may show "Windows protected your PC" the first time. Click **More info → Run anyway**.
- Settings are saved in a `데이터` (data) folder next to the exe, or in `%LOCALAPPDATA%\W-Dir` if that folder is not writable. To remove W-Dir, delete the exe and that folder. If you installed the whole-PC search service, remove it in Settings first.

## Features

**Many folders on one screen**
- Up to 9 panes in a grid, or any number in a horizontal row. Drag a pane header to rearrange.
- Each pane has its own tabs and view mode (details, four icon sizes, tiles, content).
- Save sets of panes as **workspaces** and **presets** and switch between them in one click.

**Move safely, undo anything**
- Drag files to another pane: move on the same drive, copy across drives (hold Ctrl to copy, Shift to move).
- Name conflicts never overwrite: the new file gets ` (2)`.
- Delete always goes to the Recycle Bin. Copy, move, rename, delete and zip can all be undone with **Ctrl+Z**.
- Right-clicking a file or folder shows the real Windows Explorer context menu.

**Search**
- In-pane search (Ctrl+F): searches the pane's folder, with or without subfolders.
- Whole-PC search (Ctrl+Shift+F): reads the NTFS file table directly for instant results across the PC. Needs a one-time approval to install its search service.
- Query syntax: `test*.hwp` (`*` any text), `?` (one character), `-(temp backup)` (exclude names containing any of these), `"words with spaces"`.
- Type in a list to jump to a name. Korean initial consonants (choseong) work too.

![In-pane search and drop-to-zip](docs/zip-and-find.png)

**Tidy up what work produces**
- **New files**: files that arrive in a watched folder (e.g. Downloads) are listed on the left. Drag them into a pane.
- **Recent documents**: documents you opened recently, in one list.
- **Clipboard**: copied text and images pile up at the bottom. Paste into a pane to save them as files.
- **Zip**: drop files on the zip area at the bottom of a pane to make a zip. Drop a zip file there to extract it into a folder of the same name.
- **Preview**: press Space to view text and images.

**Quick launch**
- Press Ctrl twice to open the launcher. Find programs, scripts, folders, files and presets by name.
- Pin py, bat and ps1 scripts to the quick-launch panel and run them with arguments.

## Keyboard shortcuts

| Key | Action |
|---|---|
| Ctrl+1 … 9 | Select that pane |
| Tab / Shift+Tab | Next / previous pane |
| Ctrl+F / Ctrl+Shift+F | Search in pane / search the whole PC |
| Ctrl+C, X, V | Copy, cut, paste |
| Ctrl+Z | Undo |
| F2 / Delete | Rename / move to Recycle Bin |
| Space | Preview |
| Ctrl+Shift+N | New folder |
| Ctrl+L | Edit address |
| Ctrl+H / Ctrl+Shift+H | Show hidden files / file extensions |
| Ctrl twice | Launcher |
| Alt+N / Alt+R | New files / recent documents |
| Alt+` | Hide or show W-Dir (works from any program) |
| F1 | All shortcuts |

Hold Alt to see shortcut hints on screen. Shortcuts can be changed in Settings.

## Build it yourself

Nothing to install. It is compiled with the .NET Framework compiler (csc) that ships with Windows.

1. Download this repository (Code → Download ZIP, or `git clone`).
2. Double-click `빌드.bat` (build). `W-Dir.exe` appears in the same folder.

Automated tests: `도구\build.ps1 -Test` builds `빌드\W-Dir-시험.exe`; run it.

| Path | Contents |
|---|---|
| `src\` | Application code (C#, WPF) |
| `engine\` | Whole-PC search engine |
| `시험\` | Automated tests |
| `도구\build.ps1` | Build script |
| `샘플\` | Sample scripts for quick launch |
| `기획.md`, `설계.md` | Design intent and structure (Korean) |
| `변경 기록.md` | Changelog (Korean) |

## License

[MIT](LICENSE). Free to use, modify and redistribute. Please keep the copyright notice.
