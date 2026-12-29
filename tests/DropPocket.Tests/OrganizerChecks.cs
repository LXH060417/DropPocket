using DropPocket.Core;
using System.IO;
using System.Windows;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void OrganizerChecks()
    {
        Check("Pockets independently select, undo, rename, move and clear, preserving duplicate sources", () =>
        {
            using var s = new FileSample();
            var book = new PocketBook();
            var a = book.Active.Content;
            a.Collect(s.Sources);
            Require(book.Add(" 备份 ", 2));
            Require(book.Active.Name == "备份" && book.Active.Color == 2);
            var b = book.Active.Content;
            Require(b.Items.Count == 0 && !book.Rename("默认", 3));
            b.Collect([s.Sources[1]]);
            Require(book.Select(0) && book.MoveSelected(1) == 1);
            Require(b.Items.Count == 2 && a.Items.Single().FullPath == s.Sources[1]);
            Require(book.MoveSelected(1) == 0);
            Require(book.Select(1));
            b.RemoveSelected();
            Require(b.CanUndo);
            book.Select(0); a.Clear();
            Require(b.Undo() == 2 && a.Items.Count == 0);
            Require(book.Delete() && book.Active.Content == b);
            Require(!book.Delete());
            book.Reset();
            Require(b.Items.Count == 0 && !b.CanUndo);
            s.AssertSources();
        });
        Check("Names and colours are bounded and tab shortcuts point to a real pocket", () =>
        {
            var book = new PocketBook();
            Require(!book.Add(" ", 0));
            Require(!book.Add(new string('a', 30), 0));
            Require(!book.Add("bad", 50));
            Require(!book.Select(7));
            for (int n = 1; n <= 8; n++) Require(book.Add("项目" + n, n % 6));
            Require(!book.Add("extra", 0));
            Require(book.Rename(" New ", 3) && book.Active.Name == "New");
            Require(!book.Rename("项目1", 2));
            Require(book.Tabs.Count == 9);
        });
        Check("Reordering changes output order without moving source files or changing checks", () =>
        {
            using var files = new FileSample();
            var p = new Pocket();
            p.Collect(files.Sources);
            var original = p.Items[1];
            p.Items[0].Selected = false;
            Require(p.Move(original, 0));
            Require(!p.Move(original, -1));
            Require(ReferenceEquals(p.Items[0], original) && p.SelectedCount == 1);
            p.SelectAll(true);
            Require(p.Prepare().Paths.SequenceEqual(files.Sources.Reverse()));
            files.AssertSources();
        });
        Check("File size reflects a replacement, removal and selection", () =>
        {
            using var files = new FileSample();
            var p = new Pocket();
            p.Collect(files.Sources);
            long sum = files.Originals.Sum(b => b.Length);
            Require(p.TotalBytes == sum && p.SelectedBytes == sum);
            p.Items[1].Selected = false;
            Require(p.SelectedBytes == files.Originals[0].Length);
            File.WriteAllBytes(files.Sources[0], new byte[80]);
            p.Refresh();
            Require(p.SelectedBytes == 80);
            p.RemoveSelected();
            Require(p.SelectedBytes == 0 && p.TotalBytes == files.Originals[1].Length);
        });
        Check("A folder is one entry, derives its recursive size, excludes duplicate descendants and blocks self-copy", () =>
        {
            using var sample = new FileSample();
            var p = new Pocket();
            p.Collect([sample.Root + Path.DirectorySeparatorChar, sample.Root, sample.Sources[0]]);
            Require(p.Items.Count == 2 && p.Items[0].IsFolder);
            p.MeasureFoldersAsync(CancellationToken.None).GetAwaiter().GetResult();
            Require(p.TotalBytes == sample.Originals.Sum(a => a.Length));
            Require(p.Prepare().Paths.SequenceEqual(new[] { sample.Root }));
            Require(FolderCopy.Rejection(sample.Root, [sample.Root]) != null);
            Require(FolderCopy.Rejection(Path.GetDirectoryName(sample.Sources[0])!, [sample.Root]) != null);
            p.Items[0].Selected = false;
            Require(p.Prepare().Paths.SequenceEqual([sample.Sources[0]]));
            Require(p.SelectedBytes == sample.Originals[0].Length);
            sample.AssertSources();
        });
        Check("Roots are rejected, empty folders are valid, and folder replacement keeps its type", () =>
        {
            using var sample = new FileSample();
            var p = new Pocket();
            var root = Path.GetPathRoot(sample.Root)!;
            Require(p.Collect([root]).Added == 0);
            Require(p.Collect([sample.MakeFolder("empty")]).Added == 1);
            p.MeasureFoldersAsync(default).GetAwaiter().GetResult();
            Require(p.Items[0].IsFolder && p.Items[0].Size == 0 && p.Items[0].SizeText == "0 B");
            Require(p.Replace(p.Items[0], sample.Sources[0]) != Problem.None);
            string second = sample.MakeFolder("second");
            Require(p.Replace(p.Items[0], second) == Problem.None && p.Items[0].IsFolder);
        });
        Check("A checked folder cannot silently export an explicitly unchecked descendant", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            var parent = Path.GetDirectoryName(sample.Sources[0])!;
            w.Model.Collect([parent, sample.Sources[0], sample.Sources[1]]);
            Until(() => !w.Model.Items[0].Pending);
            Require(w.BuildPayload()!.GetFileDropList().Count == 2);
            w.Model.Items[1].Selected = false;
            Require(w.Model.Prepare().Paths.Length == 0);
            Require(w.BuildPayload() is null && w.StatusText.Text.Contains("未勾选"));
            Click(w.ZipButton);
            Require(w.ZipLayer.Visibility == Visibility.Collapsed);
            w.Model.Items[0].Selected = false;
            Require(w.BuildPayload()!.GetFileDropList()[0] == sample.Sources[1]);
            w.Close();
            sample.AssertSources();
        });
        Check("An unchecked sibling with a similar prefix does not block sending a folder", () =>
        {
            using var sample = new Sandbox();
            var p = new Pocket();
            var folder = sample.MakeFolder("work");
            var sibling = sample.MakeFolder("work-extra");
            p.Collect([folder, sibling]);
            p.MeasureFoldersAsync(default).GetAwaiter().GetResult();
            p.Items[1].Selected = false;
            Require(p.Prepare().Paths.SequenceEqual(new[] { folder }));
        });
        Check("Clipboard import reads only explicit file lists and ignores cut or plain text", () =>
        {
            using var s = new FileSample();
            var copied = FileTransfer.Pack(s.Sources);
            Require(FileTransfer.ReadClipboard(copied).SequenceEqual(s.Sources));
            var cut = new DataObject(DataFormats.FileDrop, s.Sources);
            cut.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(2)), false);
            Require(FileTransfer.ReadClipboard(cut).Length == 0);
            Require(FileTransfer.ReadClipboard(new DataObject(s.Sources[0])).Length == 0);
            Require(FileTransfer.ReadClipboard(null).Length == 0);
            s.AssertSources();
        });
    }
}
