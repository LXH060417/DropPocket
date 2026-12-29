using System.IO;
using DropPocket.Core;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void PocketChecks()
    {
        Check("Repeated intake keeps order, source folders and existing selection", () =>
        {
            using var files = new FileSample();
            Pocket pocket = new();
            var first = pocket.Collect([files.Sources[0]]);
            Require(first.Added == 1 && pocket.SelectedCount == 1);
            pocket.Items[0].Selected = false;
            var next = pocket.Collect([files.Sources[0].ToUpperInvariant(), files.Sources[1], files.Sources[1]]);
            Require(next.Added == 1 && next.Duplicates == 2 && next.Rejected.Length == 0);
            Require(pocket.Items.Count == 2 && pocket.SelectedCount == 1);
            Require(pocket.Items[0].Folder == Path.GetDirectoryName(files.Sources[0]));
            Require(pocket.Prepare().Paths.SequenceEqual(new[] { files.Sources[1] }));
            files.AssertSources();
        });
        Check("A normalized alias is a duplicate but identical basenames are distinct", () =>
        {
            using var sample = new Sandbox();
            string a = Path.Combine(sample.MakeFolder("A"), "a.txt");
            string b = Path.Combine(sample.MakeFolder("B"), "a.txt");
            File.WriteAllText(a, "alpha");
            File.WriteAllText(b, "beta");
            Pocket pocket = new();
            var result = pocket.Collect([a, b, Path.Combine(sample.Root, "B", "..", "A", "a.txt")]);
            Require(result.Added == 2 && result.Duplicates == 1);
            Require(pocket.Items.All(entry => entry.Name == "a.txt"));
            Require(pocket.Items[0].Folder != pocket.Items[1].Folder);
            Require(pocket.Prepare().Paths.SequenceEqual(new[] { a, b }));
            pocket.Clear();
            Require(File.ReadAllText(a) == "alpha" && File.ReadAllText(b) == "beta");
        });
        Check("Invalid entries stop a whole batch until deselected or relinked", () =>
        {
            using var sample = new FileSample();
            var p = new Pocket();
            p.Collect(sample.Sources);
            Require(p.Items.Count == 2);
            string renamed = Path.Combine(sample.Root, "换了位置.txt");
            File.Move(sample.Sources[0], renamed);
            var batch = p.Prepare();
            Require(batch.Blocked == 1 && batch.Paths.Length == 0);
            Require(p.Items[0].Problem == Problem.Missing);
            var bad = p.Items[0];
            bad.Selected = false;
            Require(p.Prepare().Paths.Single() == sample.Sources[1]);
            Require(p.Replace(bad, sample.Sources[1]) == Problem.Duplicate);
            Require(p.Replace(bad, sample.Root) == Problem.Directory);
            Require(p.Items[0].FullPath == sample.Sources[0]);
            Require(p.Replace(bad, renamed) == Problem.None);
            Require(!p.Items[0].Selected && p.Items[0].Problem == Problem.None);
            p.SelectAll(true);
            Require(p.Prepare().Paths.SequenceEqual(new[] { renamed, sample.Sources[1] }));
            Require(File.ReadAllBytes(renamed).SequenceEqual(sample.Originals[0]));
        });
        Check("Reappearing files can be refreshed, and paths refer to their current contents", () =>
        {
            using var files = new FileSample();
            var p = new Pocket();
            p.Collect(files.Sources);
            File.Delete(files.Sources[1]);
            p.Refresh();
            Require(p.Items.Count == 2 && p.Items[1].Problem == Problem.Missing);
            File.WriteAllText(files.Sources[1], "changed after collecting");
            p.Refresh();
            Require(p.Items[1].Problem == Problem.None);
            string current = p.Prepare().Paths[1];
            Require(File.ReadAllText(current) == "changed after collecting");
        });
        Check("Removing, clearing, and a new session only affect references", () =>
        {
            using var files = new FileSample();
            var p = new Pocket();
            p.Collect(files.Sources);
            Require(p.Items.Count == 2);
            p.SelectAll(false);
            Require(p.SelectedCount == 0 && p.Prepare().Paths.Length == 0);
            p.Items[1].Selected = true;
            Require(p.SelectedCount == 1);
            p.RemoveSelected();
            Require(p.Items.Single().FullPath == files.Sources[0]);
            p.Remove(p.Items[0]);
            Require(p.Items.Count == 0 && p.SelectedCount == 0);
            p.Collect(files.Sources);
            Require(new Pocket().Items.Count == 0);
            p.Clear();
            Require(p.Items.Count == 0);
            files.AssertSources();
        });
        Check("Mixed intake reports every rejected file without discarding valid files", () =>
        {
            using var sample = new FileSample();
            var p = new Pocket();
            var result = p.Collect([Path.GetPathRoot(sample.Root)!, sample.Sources[0], Path.Combine(sample.Root, "missing"), @"\\server\share\file", "relative.txt", ""]);
            Require(result.Added == 1 && result.Rejected.SequenceEqual(new[] { Problem.Directory, Problem.Missing, Problem.Network, Problem.Invalid, Problem.Invalid }));
            sample.AssertSources();
        });
        Check("Reject UNC, device names, drive-relative paths and alternate streams before disk access", () =>
        {
            Require(LocalFiles.Inspect(@"\\example.test\share\a.doc").Problem == Problem.Network);
            Require(LocalFiles.Inspect(@"//example.test/share/test").Problem == Problem.Network);
            foreach (var path in new[] { @"\\?\C:\logs\x", @"\\.\PhysicalDrive0", "file:///C:/a", @"C:letter.txt", @"C:\data\x:ads", @"C:\NUL.txt", @"C:\folder\COM4", "a\0b" })
                Require(LocalFiles.Inspect(path).Problem == Problem.Invalid, path);
        });
        Check("Do not hydrate cloud placeholders or traverse links", () =>
        {
            foreach (var flag in new[] { FileAttributes.Offline, (FileAttributes)0x00040000, (FileAttributes)0x00400000, FileAttributes.Offline | FileAttributes.ReparsePoint })
                Require(LocalFiles.Classify(flag) == Problem.Cloud);
            Require(LocalFiles.Classify(FileAttributes.Directory) == Problem.Directory);
            Require(LocalFiles.Classify(FileAttributes.ReparsePoint) == Problem.Link);
            Require(LocalFiles.Classify(FileAttributes.ReadOnly | FileAttributes.Archive) == Problem.None);
        });
        Check("Selecting all, clearing, and re-adding a group preserve folder order", () =>
        {
            using var sample = new Sandbox();
            string[] paths = Enumerable.Range(1, 128).Select(i => Path.Combine(sample.Root, "草稿 " + i + ".txt")).ToArray();
            foreach (var path in paths) File.WriteAllText(path, "sample");
            var p = new Pocket();
            Require(p.Collect(paths.Concat(paths)).Added == 128);
            p.SelectAll(false);
            p.SelectAll(true);
            Require(p.SelectedCount == 128);
            p.Clear();
            Require(p.Collect(paths.Reverse()).Added == 128);
            Require(p.Prepare().Paths.SequenceEqual(paths.Reverse()));
        });
    }
}
