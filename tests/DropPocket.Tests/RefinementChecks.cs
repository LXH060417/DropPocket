using DropPocket.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static void RefinementChecks()
    {
        Check("Undo restores original positions and checked states for a group", () =>
        {
            using var temp = new Sandbox();
            var inputs = Enumerable.Range(0, 6).Select(i => Path.Combine(temp.Root, $"{i}.txt")).ToArray();
            foreach (var path in inputs) File.WriteAllText(path, path);
            var p = new Pocket();
            p.Collect(inputs);
            p.Items[1].Selected = false;
            p.Items[3].Selected = false;
            p.RemoveSelected();
            Require(p.CanUndo && p.Items.Count == 2);
            Require(p.Undo() == 4);
            Require(p.Items.Select(e => e.FullPath).SequenceEqual(inputs));
            Require(p.SelectedCount == 4 && !p.Items[3].Selected);
            Require(!p.CanUndo && p.Undo() == 0);
            p.Remove(p.Items[1]);
            Require(p.Undo() == 1 && !p.Items[1].Selected);
            p.SelectAll(true);
            p.RemoveSelected();
            Require(p.Items.Count == 0 && p.Undo() == 6 && p.SelectedCount == 6);
            Require(inputs.All(File.Exists));
        });
        Check("Undo is session-only, avoids duplicates and rechecks missing paths", () =>
        {
            using var sample = new FileSample();
            var p = new Pocket();
            p.Collect(sample.Sources);
            p.RemoveSelected();
            p.Collect([sample.Sources[1]]);
            File.Delete(sample.Sources[0]);
            Require(p.Undo() == 1 && p.Items.Count == 2);
            Require(p.Items[0].IsBroken && p.Prepare().Blocked == 1);
            p.RemoveSelected();
            Require(p.CanUndo);
            p.Clear();
            Require(p.Undo() == 0 && !p.CanUndo);
            var w = new PocketWindow();
            w.Model.Collect([sample.Sources[1]]);
            w.Model.RemoveSelected();
            w.Close();
            Require(!w.Model.CanUndo);
        });
        Check("Destination must be a real local folder and not an original's parent", () =>
        {
            using var sample = new FileSample();
            string[] input = sample.Sources;
            Require(FolderCopy.Rejection(sample.MakeFolder("ok"), input) == null);
            Require(FolderCopy.Rejection(Path.GetDirectoryName(input[0])!, input) != null);
            Require(FolderCopy.Rejection(input[0], input) != null);
            Require(FolderCopy.Rejection(@"\\host\share", input) != null);
            Require(FolderCopy.Rejection(@"C:relative", input) != null);
            Require(FolderCopy.Rejection(Path.Combine(sample.Root, "missing"), input) != null);
            sample.AssertSources();
        });
        Check("No file picker transfer on an unavailable or unchecked source", () =>
        {
            using var sample = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(sample.Sources);
            var action = w.FindName("CopyButton") as Button;
            Require(action is { IsEnabled: true });
            var output = sample.MakeFolder("destination");
            w.Model.SelectAll(false);
            Require(!action!.IsEnabled);
            w.SendToFolder(output);
            w.Model.SelectAll(true);
            File.Move(sample.Sources[0], Path.Combine(sample.Root, "moved"));
            w.SendToFolder(output);
            Require(w.Model.UnavailableCount == 1 && Directory.GetFileSystemEntries(output).Length == 0);
            w.Close();
        });
    }

    private static void CopyToFolderCheck(FileSample sample, string destination)
    {
        var w = new PocketWindow();
        w.Model.Collect(sample.Sources);
        w.SendToFolder(destination);
        foreach (var source in sample.Sources)
        {
            string target = Path.Combine(destination, Path.GetFileName(source));
            Require(SpinWait.SpinUntil(() => File.Exists(target), TimeSpan.FromSeconds(5)));
            Require(File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(source)));
        }
        Require(w.Model.Items.Count == 2 && !w.StatusText.Text.Contains("复制成功"));
        w.Close();
        sample.AssertSources();
    }
}
