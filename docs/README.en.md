# DropPocket for Windows

[简体中文](../README.md) · [Portable ZIP](https://github.com/LXH060417/DropPocket/releases/download/v0.5.0/DropPocket-0.5.0-win-x64.zip) · [Visual walkthrough](https://github.com/LXH060417/DropPocket/releases/download/v0.5.0/DropPocket-0.5.0-demo.mp4) · [Release notes and checksum](https://github.com/LXH060417/DropPocket/releases/tag/v0.5.0)

Collect local files and folders from several locations in a floating window. Pick a subset and copy it to Windows File Explorer, or save it as a ZIP. The originals stay in place.

![The empty pocket and a five-item selection with two identical file names](media/overview.png)

## Quick start

Extract the complete win-x64 archive and run `DropPocket.exe`. It bundles the runtime and needs no installer. This Windows 11 x64 preview is unsigned. The interface is in Simplified Chinese.

1. Drag files from Explorer into the pocket. `Ctrl+O` opens files, `Ctrl+Shift+O` opens folders and `Ctrl+V` imports a copied file list. Cut items and plain text are ignored.
2. Click rows to toggle selection. Hover over the row and drag the dots at the left to reorder. Right-click to show the source. `Ctrl+N` adds a pocket, `Ctrl+Tab` switches between pockets. Each of the nine possible pockets keeps its own selection and removal undo.
3. Drag a checked row or the blue handle into a destination folder, or press `Ctrl+S`. Only Copy is offered. Check the destination in Explorer. Windows handles collisions and permissions.
4. Press `Ctrl+Shift+Z` to create a ZIP. Duplicate names are numbered. Existing archives are preserved. The optional relative-path mode can reveal folder names. Review your archive before sharing.

## A smaller window in v0.5

The default list shows a single line per item. When names match, the trailing folder label distinguishes their sources. Long names keep their extension when space allows. Hover for the full path, or press `Ctrl+D` to toggle folder summaries, sizes and selected totals. Details are off at launch.

Click the empty area to choose files. The **+** menu adds files or folders and imports copied items. The top-left pocket icon opens the list of pockets. Press `F2` to edit the active pocket. Pinning, details, mini mode and settings are in **…**.

The lower-left counter shows the selection and total. Click it to toggle all. **Hold and drag** the blue **拖出** button to copy to a folder. **Click** it to open **复制到…** (choose destination) or **打包 ZIP…** (create an archive). `Ctrl+S` and `Ctrl+Shift+Z` remain direct shortcuts.

## Working with the window

Dock at either side of the desktop, or press `Ctrl+M` to fold the pocket. Hover or click to expand. `Ctrl+Alt+P` brings the running app back. `Ctrl+,` opens appearance, tray, docking and hotkey options. Minimize to keep working later in the same session. **Exiting discards every list.**

Use `Delete` to remove selected references and `Ctrl+Z` to undo the most recent removal. `F5` rechecks paths and folder sizes. An unavailable checked item pauses the batch. Relink, uncheck or remove it before continuing. Use Esc to cancel. If a system picker becomes unresponsive, switch back to DropPocket and choose **取消选择** to dismiss it without losing the list.

## Scope and privacy

- Checked folders include all contents, including hidden files. A checked parent and child are sent once. An explicitly unchecked child in the list blocks its checked parent. Uncheck the parent to send only selected files.
- References use the current content at each path. Keep independent backups. Drive roots, network locations, reparse points, cloud placeholders and virtual attachments are unsupported sources.
- The app needs no account, sync or telemetry. Only display and interaction preferences are saved locally. Lists, names, paths and undo data stay in memory for the current session. Windows may maintain its own history.

## Build

Use Windows x64, .NET 10 SDK and PowerShell 7.

```powershell
dotnet run --project src/DropPocket -c Release
dotnet run --project tests/DropPocket.Tests -c Release -- --shell
./tools/publish.ps1 -ShellTests
```

To package without opening the portable app, add `-NoLaunch` to the publishing command. The layout checks use a hidden rendering surface.

See [verification](verification.md) for integration and portable build checks. [MIT license](../LICENSE), LXH. Runtime notices ship in the `licenses` directory. This independent Windows project has no affiliation with similarly named apps.
