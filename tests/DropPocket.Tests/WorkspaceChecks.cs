using DropPocket.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace DropPocket.Tests;

internal static partial class Program
{
    private static T Control<T>(PocketWindow w, string name) where T : FrameworkElement =>
        w.FindName(name) as T ?? throw new InvalidOperationException(name + " not present");

    private static void WorkspaceChecks()
    {
        Check("New, rename, select, transfer, delete and cancel apply to the current pocket only", () =>
        {
            using var files = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(files.Sources);
            var original = w.Model;
            var newTab = Control<Button>(w, "NewTabButton");
            Click(newTab);
            var input = Control<TextBox>(w, "PocketName");
            var save = Control<Button>(w, "SaveTabButton");
            input.Text = "待发送";
            Click(save);
            Require(w.Model != original && w.Model.Items.Count == 0);
            var tabs = Control<StackPanel>(w, "TabStrip");
            Require(tabs.Children.Count == 2);
            Click((Button)tabs.Children[0]);
            Require(w.Model == original && w.Model.SelectedCount == 2);
            var manage = Control<Button>(w, "EditTabButton");
            Click(manage);
            var moves = Control<Panel>(w, "MoveTargets");
            Click(moves.Children.OfType<Button>().First());
            Require(original.Items.Count == 0);
            Click((Button)tabs.Children[1]);
            Require(w.Model.Items.Count == 2 && w.Model.SelectedCount == 2);
            Click(manage);
            input.Text = "已确认";
            Click(save);
            Require(w.BuildPayload()!.GetFileDropList().Count == 2);
            Click(manage);
            var remove = Control<Button>(w, "DeleteTabButton");
            Click(remove); Click(w.CancelDialog);
            Require(tabs.Children.Count == 2);
            Click(manage); Click(remove); Click(w.ConfirmDialog);
            Require(tabs.Children.Count == 1 && w.Model == original);
            w.Close(); files.AssertSources();
        });
        Check("ZIP settings, file size total, and cancel are reachable without an implicit write", () =>
        {
            using var files = new FileSample();
            var w = new PocketWindow();
            w.Model.Collect(files.Sources);
            var export = Control<Button>(w, "ZipButton");
            var total = Control<TextBlock>(w, "SizeSummary");
            Require(export.IsEnabled && total.Text.Contains("KB"));
            Click(export);
            Require(Control<Grid>(w, "ZipLayer").Visibility == Visibility.Visible);
            Require(w.BuildPayload() is null);
            Click(Control<Button>(w, "CancelZip"));
            Require(w.BuildPayload()!.GetFileDropList().Count == 2);
            w.Model.SelectAll(false);
            Require(!export.IsEnabled);
            files.AssertSources(); w.Close();
        });
        Check("A directory drop blocks while pending, then exports a single folder with correct size", () =>
        {
            using var files = new FileSample();
            var w = new PocketWindow();
            var dir = Path.GetDirectoryName(files.Sources[0])!;
            Require(w.Receive(FileTransfer.Pack([dir]), DragDropEffects.Copy) == DragDropEffects.Copy);
            Require(w.Model.Items[0].IsFolder);
            if (w.Model.Items[0].Pending) Require(w.BuildPayload() is null);
            var frame = new DispatcherFrame();
            var until = DateTime.UtcNow.AddSeconds(6);
            var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            tick.Tick += (_, _) => { if (!w.Model.Items[0].Pending || DateTime.UtcNow > until) frame.Continue = false; };
            tick.Start(); Dispatcher.PushFrame(frame); tick.Stop();
            Require(w.Model.TotalBytes == files.Originals[0].Length);
            Require(w.BuildPayload()!.GetFileDropList()[0] == dir);
            w.Close(); files.AssertSources();
        });
    }
}
