using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Threading;
using DropPocket.Core;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void Until(Func<bool> finished)
    {
        if (finished()) return;
        var loop = new DispatcherFrame();
        var due = DateTime.UtcNow.AddSeconds(12);
        var clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        clock.Tick += (_, _) => { if (finished() || DateTime.UtcNow > due) loop.Continue = false; };
        clock.Start();
        Dispatcher.PushFrame(loop);
        clock.Stop();
        Require(finished(), "Timed out waiting for local UI operation.");
    }

    private static void RegressionChecks()
    {
        Check("Folder move and replacement are rechecked, including kind changes", () =>
        {
            using var sample = new Sandbox();
            var folder = sample.MakeFolder("first");
            var p = new Pocket();
            p.Collect([folder]);
            Require(p.Prepare().Blocked == 1);
            p.MeasureFoldersAsync(default).GetAwaiter().GetResult();
            Require(p.Prepare().Paths.Length == 1);
            Directory.Move(folder, Path.Combine(sample.Root, "moved"));
            File.WriteAllText(folder, "ordinary file");
            Require(p.Prepare().Blocked == 1 && p.Items[0].Problem == Problem.ChangedKind);
            File.Delete(folder);
            Require(p.Prepare().Blocked == 1 && p.Items[0].Problem == Problem.Missing);
        });
        Check("Adding a file after planning prevents publishing an incomplete folder", () =>
        {
            using var sample = new Sandbox();
            string folder = sample.MakeFolder("资料");
            File.WriteAllText(Path.Combine(folder, "one"), "one");
            var dest = Path.Combine(sample.Root, "test.zip");
            bool done = false;
            var observer = new InlineProgress(_ =>
            {
                if (done) return; done = true;
                File.WriteAllText(Path.Combine(folder, "two"), "new file");
                Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow.AddMinutes(-30));
            });
            Expect<IOException>(() => ArchiveWriter.Create([folder], dest, false, observer));
            Require(!File.Exists(dest) && Directory.GetFiles(sample.Root).Length == 0);
        });
        Check("A racing destination is never overwritten, even at the end of the copy", () =>
        {
            using var sample = new FileSample();
            string dest = Path.Combine(sample.Root, "race.zip");
            var observer = new InlineProgress(info =>
            {
                if (info.Copied == info.Total && !File.Exists(dest)) File.WriteAllText(dest, "new occupant");
            });
            Expect<IOException>(() => ArchiveWriter.Create(sample.Sources, dest, false, observer));
            Require(File.ReadAllText(dest) == "new occupant");
            Require(Directory.GetFiles(sample.Root).Length == 1);
            sample.AssertSources();
        });
        Check("A directory and a file with the same basename cannot shadow one another in ZIP", () =>
        {
            using var sample = new Sandbox();
            string nested = sample.MakeFolder(@"documents\2026");
            string file = Path.Combine(sample.MakeFolder("manual"), "2026");
            File.WriteAllText(file, "contents");
            File.WriteAllText(Path.Combine(nested, "readme"), "nested");
            var result = ArchiveWriter.Create([file, nested], Path.Combine(sample.Root, "result.zip"), false);
            using var zipped = ZipFile.OpenRead(result.Destination);
            Require(zipped.GetEntry("2026") != null && zipped.GetEntry("2026 (2)/readme") != null);
        });
        Check("WPF runs a real ZIP in the background, updates state and keeps original references", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            Click(w.ZipButton);
            var dest = Path.Combine(sample.Root, "桌面压缩.zip");
            Task? operation = null;
            w.Dispatcher.Invoke(DispatcherPriority.Normal, new Action(() => operation = w.PackAsync(dest, true)));
            Until(() => operation!.IsCompleted);
            operation!.GetAwaiter().GetResult();
            Require(w.ZipLayer.Visibility == Visibility.Collapsed && w.FindArchive.Visibility == Visibility.Visible);
            using var archive = ZipFile.OpenRead(dest);
            Require(archive.Entries.Count == 2 && w.Model.SelectedCount == 2);
            Click(w.ZipButton);
            w.Dispatcher.Invoke(DispatcherPriority.Normal, new Action(() => operation = w.PackAsync(dest, true)));
            Until(() => operation!.IsCompleted);
            operation!.GetAwaiter().GetResult();
            Require(w.ZipLayer.Visibility == Visibility.Visible && w.SaveZip.IsEnabled && w.ZipHint.Text.Contains("已存在"));
            Click(w.CancelZip); w.Close(); sample.AssertSources();
        });
        Check("Cancelling an active WPF archive restores the main window and leaves the source intact", () =>
        {
            using var sample = new Sandbox();
            var source = Path.Combine(sample.Root, "input.dat");
            File.WriteAllBytes(source, new byte[8000000]);
            var dest = Path.Combine(sample.Root, "cancel.zip");
            var w = new PocketWindow(); w.Model.Collect([source]); Click(w.ZipButton);
            Task? operation = null;
            w.Dispatcher.Invoke(DispatcherPriority.Normal, new Action(() =>
            {
                operation = w.PackAsync(dest, false);
                Click(w.CancelZip);
            }));
            Until(() => operation!.IsCompleted);
            operation!.GetAwaiter().GetResult();
            Require(w.ZipLayer.Visibility == Visibility.Collapsed && w.ZipButton.IsEnabled);
            Require(!File.Exists(dest) && Directory.GetFiles(sample.Root).Length == 1);
            Require(new FileInfo(source).Length == 8000000);
            w.Close();
        });
        Check("Large clipboard candidates: duplicate paths and file count are stable", () =>
        {
            using var sample = new FileSample();
            var copied = FileTransfer.Pack(Enumerable.Repeat(sample.Sources[0], 300).ToArray());
            var p = new Pocket();
            var outcome = p.Collect(FileTransfer.ReadClipboard(copied));
            Require(outcome.Added == 1 && outcome.Duplicates == 299 && p.SelectedBytes == 5);
            sample.AssertSources();
        });
        Check("A folder containing an excluded reparse entry is not silently treated as empty", () =>
        {
            Require(LocalFiles.Classify(FileAttributes.Directory | FileAttributes.ReparsePoint) == Problem.Link);
            Require(LocalFiles.Classify(FileAttributes.Directory | FileAttributes.Offline) == Problem.Cloud);
        });
    }

    private static void CopyTree(string destination)
    {
        using var sample = new Sandbox();
        string source = sample.MakeFolder("素材文件夹");
        var folder = Directory.CreateDirectory(Path.Combine(source, "A 资料")).FullName;
        string file = Path.Combine(folder, "结果.txt");
        File.WriteAllText(file, "目录内的内容");
        var w = new PocketWindow();
        w.Receive(FileTransfer.Pack([source, file]), DragDropEffects.All);
        Until(() => w.Model.Items.All(e => !e.Pending));
        Require(w.BuildPayload()!.GetFileDropList().Count == 1);
        w.SendToFolder(destination);
        var clone = Path.Combine(destination, "素材文件夹", "A 资料", "结果.txt");
        Until(() => File.Exists(clone));
        Require(File.ReadAllText(file) == File.ReadAllText(clone));
        Require(Directory.GetFiles(destination).Length == 0 && Directory.GetDirectories(destination).Length == 1);
        w.Close();
    }
}
