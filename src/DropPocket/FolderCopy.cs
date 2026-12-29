using DropPocket.Core;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ComData = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace DropPocket;

/// <summary>Keyboard equivalent of dropping a CF_HDROP onto a local Shell folder.</summary>
internal static class FolderCopy
{
    internal static string? Rejection(string folder, IReadOnlyList<string> paths)
    {
        var entry = LocalFiles.Inspect(folder);
        if (entry.Problem != Problem.Directory) return "请选择可访问的本地普通文件夹。";
        string destination = Path.TrimEndingDirectorySeparator(entry.Path);
        if (paths.Any(p => string.Equals(p, destination, StringComparison.OrdinalIgnoreCase) ||
            destination.StartsWith(Path.TrimEndingDirectorySeparator(p) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
            return "不能把文件夹复制到它自己或其子目录。";
        if (paths.Count == 0) return "请先勾选文件。";
        if (paths.Any(path => string.Equals(Path.GetDirectoryName(path), destination, StringComparison.OrdinalIgnoreCase)))
            return "目标也是所选文件的来源，请换一个文件夹。";
        return null;
    }

    internal static DragDropEffects Send(string folder, DataObject data, DragDropEffects effects)
    {
        if (effects != DragDropEffects.Copy) throw new InvalidOperationException("Only copying is supported.");
        Marshal.ThrowExceptionForHR(OleInitialize(0));
        try
        {
            var iid = typeof(IShellItem).GUID;
            SHCreateItemFromParsingName(folder, 0, ref iid, out var item);
            var handler = new Guid("3981e226-f559-11d3-8e3a-00c04f6837d5"); // BHID_SFViewObject
            var targetId = typeof(IDropTarget).GUID;
            item.BindToHandler(0, ref handler, ref targetId, out var target);
            uint effect = (uint)effects;
            // Let Explorer coordinate permissions, duplicate handling and progress.
            // Never accept a move or infer copy success from the returned effect.
            var source = (ComData)(object)data;
            target.DragEnter(source, 1, 0, ref effect);
            if (effect != (uint)DragDropEffects.Copy)
            {
                target.DragLeave();
                return DragDropEffects.None;
            }
            effect = (uint)DragDropEffects.Copy;
            target.Drop(source, 0, 0, ref effect);
            return (DragDropEffects)effect;
        }
        finally { OleUninitialize(); }
    }

    [DllImport("ole32.dll")]
    private static extern int OleInitialize(nint reserved);
    [DllImport("ole32.dll")]
    private static extern void OleUninitialize();
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, nint bindContext, ref Guid iid, out IShellItem item);

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(nint bindContext, ref Guid handler, ref Guid iid, out IDropTarget result);
    }

    [ComImport, Guid("00000122-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDropTarget
    {
        void DragEnter(ComData data, uint keys, long point, ref uint effect);
        void DragOver(uint keys, long point, ref uint effect);
        void DragLeave();
        void Drop(ComData data, uint keys, long point, ref uint effect);
    }
}
