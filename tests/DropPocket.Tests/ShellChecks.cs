using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ComData = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace DropPocket.Tests;

/// <summary>
/// Integration with the native Windows folder drop handler, with no mouse automation.
/// All files belong to fresh test directories. The destination is always empty when
/// calling Drop so a real user's confirmation dialog is never answered by this test.
/// </summary>
internal static partial class Program
{
    private static partial void ShellChecks(string[] args)
    {
        Marshal.ThrowExceptionForHR(OleInitialize(0));
        try
        {
            using var sample = new FileSample();
            Check("Windows Shell: actual shell file object -> WPF -> pocket -> real destination", () =>
            {
                string source = sample.Sources[0];
                var iid = typeof(IShellFile).GUID;
                BindFile(source, 0, ref iid, out var file);
                var handler = new Guid("b8c0bd9f-ed24-455c-83e6-d5390c4fe8c4");
                var dataId = typeof(ComData).GUID;
                file.BindToHandler(0, ref handler, ref dataId, out var native);
                var data = new DataObject(native);
                var window = new PocketWindow();
                Require(FileTransfer.Accepts(data, DragDropEffects.Copy));
                Require(window.Receive(data, DragDropEffects.All) == DragDropEffects.Copy);
                Require(window.Model.Items.Single().FullPath == source);
                var exported = window.BuildPayload();
                Require(exported != null);
                var dest = sample.MakeFolder("native-source");
                var target = BindFolder(dest);
                uint effect = 1;
                target.DragEnter((ComData)(object)exported!, 1, 0, ref effect);
                Require(effect == 1);
                target.Drop((ComData)(object)exported!, 0, 0, ref effect);
                string copy = Path.Combine(dest, Path.GetFileName(source));
                Require(SpinWait.SpinUntil(() => File.Exists(copy), TimeSpan.FromSeconds(6)));
                Require(File.ReadAllBytes(copy).SequenceEqual(sample.Originals[0]));
                window.Close();
                sample.AssertSources();
            });
            Check("Windows Shell copies a directory tree exactly once", () => CopyTree(sample.MakeFolder("tree-target")));
            Check("Copy-to-folder option uses the system handler and keeps both files", () =>
                CopyToFolderCheck(sample, sample.MakeFolder("direct")));
            Check("Windows Shell: same volume, two folders, Unicode and spaces", () =>
            {
                VerifyShellCopy(sample, sample.MakeFolder("target"));
            });
            Check("Windows Shell: leave cancels a drop without changing the source", () =>
            {
                string dest = sample.MakeFolder("cancel");
                var data = FileTransfer.Pack(sample.Sources);
                var target = BindFolder(dest);
                uint effect = (uint)FileTransfer.Offered;
                target.DragEnter((ComData)(object)data!, 1, 0, ref effect);
                Require(effect == 1);
                Require(FileTransfer.Continue(true, DragDropKeyStates.LeftMouseButton) == DragAction.Cancel);
                target.DragLeave();
                Require(Directory.GetFileSystemEntries(dest).Length == 0);
                sample.AssertSources();
            });
            Check("Windows Shell: Shift cannot advertise Move", () =>
            {
                string dest = sample.MakeFolder("shift");
                var data = FileTransfer.Pack(sample.Sources);
                var target = BindFolder(dest);
                uint effect = (uint)FileTransfer.Offered;
                target.DragEnter((ComData)(object)data!, 1 | 4, 0, ref effect);
                target.DragLeave();
                Require((effect & 2u) == 0);
                Require(FileTransfer.Continue(false, DragDropKeyStates.ShiftKey) == DragAction.Cancel);
                Require(Directory.GetFileSystemEntries(dest).Length == 0);
                sample.AssertSources();
            });
            Check("Windows Shell: duplicate destination name can be abandoned", () =>
            {
                string dest = sample.MakeFolder("conflict");
                var existing = Path.Combine(dest, Path.GetFileName(sample.Sources[0]));
                File.WriteAllText(existing, "target content");
                var data = FileTransfer.Pack(sample.Sources);
                var target = BindFolder(dest);
                uint effect = (uint)FileTransfer.Offered;
                target.DragEnter((ComData)(object)data!, 1, 0, ref effect);
                target.DragLeave();
                Require(File.ReadAllText(existing) == "target content");
                Require(Directory.GetFileSystemEntries(dest).Length == 1);
                sample.AssertSources();
            });
            int cross = Array.IndexOf(args, "--cross-drive");
            if (cross >= 0)
                Check("Windows Shell: cross-volume copy preserves exact bytes", () =>
                {
                    var drive = new DriveInfo(args[cross + 1]);
                    Require(drive.DriveType == DriveType.Fixed && drive.IsReady);
                    Require(Path.GetPathRoot(sample.Root) != drive.RootDirectory.FullName);
                    using var separate = new Sandbox(drive.RootDirectory.FullName);
                    VerifyShellCopy(sample, separate.Root);
                    CopyToFolderCheck(sample, separate.MakeFolder("direct"));
                    CopyTree(separate.MakeFolder("cross-tree"));
                });
        }
        finally { OleUninitialize(); }
    }

    private static void VerifyShellCopy(FileSample sample, string dest)
    {
        Require(Directory.GetFileSystemEntries(dest).Length == 0);
        var pocket = new PocketWindow();
        var copy = DragDropEffects.Copy;
        foreach (string path in sample.Sources)
            Require(pocket.Receive(new DataObject(DataFormats.FileDrop, new[] { path }), copy) == copy);
        var data = pocket.BuildPayload()!;
        Require(data is not null);
        var target = BindFolder(dest);
        uint effect = (uint)FileTransfer.Offered;
        target.DragEnter((ComData)(object)data!, 1, 0, ref effect);
        Require(effect == 1);
        effect = (uint)FileTransfer.Offered;
        target.Drop((ComData)(object)data!, 0, 0, ref effect);
        string[] copies = sample.Sources.Select(path => Path.Combine(dest, Path.GetFileName(path))).ToArray();
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(8) && !copies.All(File.Exists))
            Thread.Sleep(50);
        Require(copies.All(File.Exists));
        sample.AssertSources();
        for (int i = 0; i < copies.Length; i++)
            Require(File.ReadAllBytes(copies[i]).SequenceEqual(sample.Originals[i]));
        Require(Directory.GetFiles(dest).Length == 2);
        Require(pocket.Model.SelectedCount == 2 && pocket.BuildPayload()!.GetFileDropList().Count == 2);
        pocket.Close();
        sample.AssertSources();
    }

    private static IDropTarget BindFolder(string path)
    {
        var iid = typeof(IShellItem).GUID;
        SHCreateItemFromParsingName(path, 0, ref iid, out var folder);
        var handler = new Guid("3981e226-f559-11d3-8e3a-00c04f6837d5"); // BHID_SFViewObject
        var target = typeof(IDropTarget).GUID;
        folder.BindToHandler(0, ref handler, ref target, out var result);
        return result;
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

    [DllImport("shell32.dll", EntryPoint = "SHCreateItemFromParsingName", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    private static extern void BindFile(string path, nint bindContext, ref Guid iid, out IShellFile item);

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellFile
    {
        void BindToHandler(nint bindContext, ref Guid handler, ref Guid iid, out ComData result);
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
