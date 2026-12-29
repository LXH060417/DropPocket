using System.Runtime.InteropServices;

namespace DropPocket;

/// <summary>
/// Independent Windows common item dialog. No hidden WPF owner, so it can be
/// reached directly from the task switcher even when the pocket is unpinned.
/// This runs only in the short-lived picker process on its own STA.
/// </summary>
internal static class ShellPicker
{
    private static readonly Guid Open = new("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7");
    private static readonly Guid Save = new("C0B4E2F3-BA21-4773-8DBA-335EC946EB8B");
    private const int Cancelled = unchecked((int)0x800704C7);
    private const uint FileSystemPath = 0x80058000; // SIGDN_FILESYSPATH

    [Flags]
    private enum Options : uint
    {
        NoChangeDir = 0x8, PickFolders = 0x20, ForceFileSystem = 0x40,
        MultiSelect = 0x200, PathMustExist = 0x800, FileMustExist = 0x1000,
        NoTestFileCreate = 0x10000, NoDereferenceLinks = 0x100000, DontAddToRecent = 0x2000000
    }

    internal static string[] Choose(PickKind kind)
    {
        bool save = kind == PickKind.SaveZip;
        bool many = kind is PickKind.Files or PickKind.Folders;
        var type = Type.GetTypeFromCLSID(save ? Save : Open, throwOnError: true)!;
        var dialog = (IFileDialog)Activator.CreateInstance(type)!;
        var options = Options.NoChangeDir | Options.ForceFileSystem | Options.NoDereferenceLinks
                    | Options.DontAddToRecent | Options.PathMustExist;
        if (many) options |= Options.MultiSelect;
        if (kind is PickKind.Folders or PickKind.ReplaceFolder or PickKind.CopyTo)
            options |= Options.PickFolders;
        if (save)
        {
            options |= Options.NoTestFileCreate;
            dialog.SetFileTypes(1, [new Filter { Name = "ZIP 压缩包", Pattern = "*.zip" }]);
            dialog.SetDefaultExtension("zip");
            dialog.SetFileName($"DropPocket-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        }
        else options |= Options.FileMustExist;
        dialog.SetOptions(options);
        dialog.SetTitle(PickerProcess.Title(kind));
        int result = dialog.Show(0);
        if (result == Cancelled) return [];
        Marshal.ThrowExceptionForHR(result);
        if (!many)
        {
            dialog.GetResult(out var one);
            return [GetPath(one)];
        }
        ((IFileOpenDialog)dialog).GetResults(out var selection);
        selection.GetCount(out var count);
        var paths = new string[count];
        for (uint i = 0; i < count; i++)
        {
            selection.GetItemAt(i, out var item);
            paths[i] = GetPath(item);
        }
        return paths;
    }

    private static string GetPath(IItem item)
    {
        item.GetDisplayName(FileSystemPath, out var name);
        return name;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Filter
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        [MarshalAs(UnmanagedType.LPWStr)] public string Pattern;
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IItem
    {
        void BindToHandler(nint context, ref Guid handler, ref Guid iid, out nint result);
        void GetParent(out IItem parent);
        void GetDisplayName(uint format, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IItems
    {
        void BindToHandler(nint context, ref Guid handler, ref Guid iid, out nint result);
        void GetPropertyStore(int flags, ref Guid iid, out nint result);
        void GetPropertyDescriptionList(nint key, ref Guid iid, out nint result);
        void GetAttributes(uint kind, uint mask, out uint attributes);
        void GetCount(out uint count);
        void GetItemAt(uint index, out IItem item);
    }

    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig] int Show(nint owner);
        void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Filter[] filters);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(nint events, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(Options value);
        void GetOptions(out Options value);
        void SetDefaultFolder(IItem item);
        void SetFolder(IItem item);
        void GetFolder(out IItem item);
        void GetCurrentSelection(out IItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out IItem item);
        void AddPlace(IItem item, uint placement);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string suffix);
        void Close(int result);
        void SetClientGuid(ref Guid id);
        void ClearClientData();
        void SetFilter(nint filter);
    }

    // COM interop requires all base slots in declaration order before GetResults.
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig] int Show(nint owner);
        void SetFileTypes(uint count, [MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Filter[] filters);
        void SetFileTypeIndex(uint index);
        void GetFileTypeIndex(out uint index);
        void Advise(nint events, out uint cookie);
        void Unadvise(uint cookie);
        void SetOptions(Options value);
        void GetOptions(out Options value);
        void SetDefaultFolder(IItem item);
        void SetFolder(IItem item);
        void GetFolder(out IItem item);
        void GetCurrentSelection(out IItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
        void GetResult(out IItem item);
        void AddPlace(IItem item, uint placement);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string suffix);
        void Close(int result);
        void SetClientGuid(ref Guid id);
        void ClearClientData();
        void SetFilter(nint filter);
        void GetResults(out IItems items);
    }
}
