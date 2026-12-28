# DropPocket for Windows

[简体中文](../README.md) · [Portable ZIP](https://github.com/LXH060417/DropPocket/releases/download/v0.1.0/DropPocket-0.1.0-win-x64.zip) · [Release notes](https://github.com/LXH060417/DropPocket/releases/tag/v0.1.0)

Collect local files from several folders in a floating window and send the checked group to a Windows File Explorer folder. DropPocket stores path references in memory. It requests **copy only** and leaves the list available for reuse.

<p><img src="media/selected.png" width="340" alt="DropPocket on Windows 11"></p>

## Quick start

Extract the complete win-x64 ZIP and launch `DropPocket.exe`. It includes the .NET runtime and requires no installer. This Windows 11 x64 preview is unsigned. The current UI is in Simplified Chinese.

Drag files into the window or press Ctrl+O. Click a row to toggle it. Drag the blue grip or a checked row into a destination folder. Alternatively, press Ctrl+S to choose a folder. Check the destination in File Explorer. Windows handles collisions, permissions and progress. A returned drop effect is not proof of a completed copy.

Ctrl+A toggles all entries. Delete removes the checked references. Ctrl+Z undoes the most recent removal. F5 rechecks paths. Esc cancels dragging. Closing the window or explicitly clearing the list discards the list and undo state. Minimize to keep the current list.

Only ordinary local files are in scope. Network paths, folders, virtual attachments, offline placeholders and reparse points are not supported as source files. If one checked file is unavailable, the whole selection is paused until you relink, uncheck or remove that entry. Changed files are copied from their current locations. This tool is not a backup.

## Build

Use the .NET 10 SDK on Windows x64. Run `dotnet run --project src/DropPocket -c Release`. Run `dotnet run --project tests/DropPocket.Tests -c Release -- --shell` to include Windows Shell integration tests. With PowerShell 7, run `./tools/publish.ps1 -ShellTests` to package and launch-test a single-file build.

No account, application telemetry or persistent file history. Only the current list and one undo operation are kept during the session. Windows may maintain its own records. [MIT license](../LICENSE), LXH. This independent Windows project is not affiliated with similarly named apps.
