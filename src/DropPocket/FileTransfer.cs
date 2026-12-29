using System.Collections.Specialized;
using System.IO;
using System.Windows;

namespace DropPocket;

internal static class FileTransfer
{
    internal static string[] ReadClipboard(IDataObject? data)
    {
        if (data is null || !data.GetDataPresent(DataFormats.FileDrop, false)) return [];
        const string preferred = "Preferred DropEffect";
        if (data.GetDataPresent(preferred, false))
        {
            if (data.GetData(preferred, false) is not MemoryStream info || info.Length < 4) return [];
            var mask = (DragDropEffects)BitConverter.ToUInt32(info.ToArray(), 0);
            if ((mask & DragDropEffects.Move) != 0 || (mask & Offered) == 0) return [];
        }
        return Read(data, Offered);
    }
    internal const DragDropEffects Offered = DragDropEffects.Copy;

    internal static bool Accepts(IDataObject data, DragDropEffects allowed) =>
        (allowed & DragDropEffects.Copy) != 0 && data.GetDataPresent(DataFormats.FileDrop, false);

    internal static string[] Read(IDataObject data, DragDropEffects allowed)
    {
        if (!Accepts(data, allowed)) return [];
        // Do not materialize virtual files or coerce text into filesystem paths.
        return data.GetData(DataFormats.FileDrop, false) is string[] paths ? paths : [];
    }

    internal static DataObject Pack(IReadOnlyList<string> paths)
    {
        var files = new StringCollection();
        files.AddRange(paths.ToArray());
        var data = new DataObject();
        data.SetFileDropList(files);
        // Explorer normally moves on the same drive. Declare copy as both the only
        // allowed effect and the preferred effect. Never act on the return value.
        data.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes((uint)Offered)), false);
        return data;
    }

    internal static DragAction Continue(bool escape, DragDropKeyStates keys)
    {
        if (escape || (keys & (DragDropKeyStates.ShiftKey | DragDropKeyStates.RightMouseButton |
                               DragDropKeyStates.AltKey)) != 0)
            return DragAction.Cancel;
        return (keys & DragDropKeyStates.LeftMouseButton) != 0 ? DragAction.Continue : DragAction.Drop;
    }
}
